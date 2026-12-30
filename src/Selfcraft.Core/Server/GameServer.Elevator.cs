using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Aufzug: Der Server führt jede Plattform an ihrer Schiene, prüft den Schacht, hält an, solange jemand darunter steht, und hebt Tiere und Gegenstände mit. Spieler
/// trägt ihr eigenes Spiel (<see cref="PlayerBody.Decks"/>): Es rechnet dieselbe Fahrt.
/// </summary>
public sealed partial class GameServer
{
    private sealed class Elevator(int id, ElevatorDeck deck, double y)
    {
        public readonly int Id = id;
        public readonly ElevatorDeck Deck = deck;
        public readonly MovingDeck Body = new() { X0 = deck.X0, Z0 = deck.Z0, X1 = deck.X0 + 2, Z1 = deck.Z0 + 2, Thick = Elevators.Thick, Top = y + Elevators.Thick };

        /// <summary>Wohin sie soll, und wohin es gerade frei ist.</summary>
        public double Y = y, V, Goal = y, Target = y, Speed = Elevators.HandSpeed;

        public double Scan, Tell, Stuck;
        public (double Low, double High) Free = (y, y);
        public BlockPos? Winch;

        /// <summary>Wissen die auf ihr schon, warum sie wartet?</summary>
        public bool Warned;

        /// <summary>Tiere und Gegenstände, die mitfahren.</summary>
        public readonly HashSet<int> Riders = [];

        public bool Travels => V != 0 || Goal != Y;
        public BlockPos Cell => new(Deck.X, (int)System.Math.Floor(Y + 1e-6), Deck.Z);
    }

    private readonly Dictionary<int, Elevator> _elevators = new();
    private int _nextElevator = 1;

    private const double ElevatorScan = 0.1, ElevatorIdleScan = 1, ElevatorTell = 0.5, ElevatorPatience = 4;

    /// <summary>Über und unter einem Kopf bleibt so viel Luft, wenn die Plattform wartet.</summary>
    private const double ElevatorGap = 0.06;

    // ---------------- Fahren ----------------

    internal void TickElevators()
    {
        foreach (var e in _elevators.Values.ToList())
        {
            if (!Loaded(e.Cell)) continue;
            if ((e.Scan -= Dt) <= 0 && !LookAtShaft(e)) continue; // die Schiene ist weg
            if (e.Travels) Travel(e);
            CarryOnElevator(e);
        }
    }

    /// <summary>Schacht, Schiene und Winde nachsehen. Falsch, wenn die Plattform keinen Halt mehr hat; dann fällt sie als Gegenstand.</summary>
    private bool LookAtShaft(Elevator e)
    {
        e.Scan = e.Travels ? ElevatorScan : ElevatorIdleScan;
        if (Elevators.Range(_world, e.Deck, e.Y) is not { } free)
        {
            RemoveElevator(e);
            SpawnDroppedItem(e.Deck.Center(e.Y + 0.3), new ItemStack(MeadowItems.ElevatorPlatform, 1), RandomToss(1), 0.5);
            return false;
        }
        e.Free = free;
        if (!e.Travels) return true;
        e.Winch = WinchOf(e);
        double speed = e.Winch is { } winch ? Elevators.SpeedAt(WorksRate(winch)) : Elevators.HandSpeed;
        if (System.Math.Abs(speed - e.Speed) > 0.02) (e.Speed, e.Tell) = (speed, 0);
        return true;
    }

    /// <summary>Eine Winde neben oder über irgendeiner Schiene dieser Säule; dreht sich keine, die erste.</summary>
    private BlockPos? WinchOf(Elevator e)
    {
        if (Elevators.Rails(_world, e.Deck, e.Y) is not { } rails) return null;
        BlockPos? first = null;
        for (int y = rails.Low; y <= rails.High + 1; y++)
            for (int k = 0; k < 5; k++)
            {
                if (k == 4 != (y == rails.High + 1)) continue; // über der obersten Schiene nur gerade darüber
                var (dx, dz) = k == 4 ? (0, 0) : Facings.Dir(k);
                var p = new BlockPos(e.Deck.X + dx, y, e.Deck.Z + dz);
                if (!Meadow.IsElevatorWinch(_world.GetBlock(p))) continue;
                if (_power.TryGetValue(p, out var net) && net.Supply > 0) return p;
                first ??= p;
            }
        return first;
    }

    /// <summary>Braucht diese Winde gerade Kraft?</summary>
    private bool WinchWorks(BlockPos winch)
    {
        foreach (var e in _elevators.Values)
            if (e.Winch == winch && e.Travels) return true;
        return false;
    }

    private void Travel(Elevator e)
    {
        double low = e.Free.Low, was = e.Target;
        bool held = false;
        if (e.Goal < e.Y || e.V < 0)
        {
            double head = HeadsUnder(e) + ElevatorGap;
            if (head > low) (low, held) = (System.Math.Min(e.Y, head), true);
        }
        e.Target = System.Math.Clamp(e.Goal, low, System.Math.Max(low, e.Free.High));
        if (e.V < 0 && e.Y <= low) e.V = 0;
        double before = e.Y;
        Elevators.Step(ref e.Y, ref e.V, e.Target, e.Speed, Dt);
        if (e.Y > before && !LiftsRiders(e, e.Y - before)) (e.Y, e.V, e.Target) = (before, 0, before); // ein großes Tier stößt oben an
        e.Body.Top = e.Y + Elevators.Thick;
        bool stands = e.V == 0;
        if (stands && e.Y == e.Goal)
        {
            EmitSound(Sound.ElevatorStop, e.Deck.Center(e.Y));
            e.Stuck = 0;
            TellElevator(e);
        }
        else if (stands && !held && (e.Stuck += Dt) > ElevatorPatience) // der Schacht bleibt zu: hier ist Schluss
        {
            e.Stuck = 0;
            e.Goal = e.Target = e.Y;
            TellRiders(e, "Der Schacht ist versperrt.");
            EmitSound(Sound.ElevatorStop, e.Deck.Center(e.Y));
            TellElevator(e);
        }
        else
        {
            if (!stands) (e.Stuck, e.Warned) = (0, false);
            else if (held && !e.Warned)
            {
                e.Warned = true;
                TellRiders(e, "Unter der Plattform steht jemand. Sie wartet.");
            }
            if (System.Math.Abs(was - e.Target) > 1e-6 || (e.Tell -= Dt) <= 0) TellElevator(e);
        }
    }

    private void TellRiders(Elevator e, string text)
    {
        foreach (var p in _players.Values)
            if (e.Body.Under(p.Position, PlayerBody.HalfWidth) && System.Math.Abs(p.Position.Y - e.Body.Top) < 0.7) Reply(p, text);
    }

    /// <summary>Wie hoch der höchste Kopf darunter reicht: Dorthin fährt sie nicht hinab.</summary>
    private double HeadsUnder(Elevator e)
    {
        double most = double.MinValue;
        foreach (var p in _players.Values)
            if (!p.Dead && !Spectating(p) && !p.Carried) Look(p.Position, PlayerBody.HalfWidth, PlayerBody.Height);
        foreach (var o in _entities.All)
            if (Weighs(o) && o.Kind != EntityKind.Item && !e.Riders.Contains(o.Id)) Look(o.Body.Position, o.Body.HalfWidth, o.Body.Height);
        return most;

        void Look(Vec3d feet, double half, double height)
        {
            // Wer mit den Füßen in der Plattform oder darüber ist, fährt mit
            if (e.Body.Under(feet, half) && feet.Y < e.Y - 0.3) most = System.Math.Max(most, feet.Y + height);
        }
    }

    /// <summary>Was eine Plattform trägt: Gegenstände, Tiere und Karren, nichts, was schwimmt, fliegt oder auf Schienen fährt.</summary>
    private static bool Weighs(ServerEntity o) => !o.Removed && !o.InChute && o.Boat is null && o.Wagon is null && o.Fish is null && o.Bobber is null && o.Fall is null && o.Shot is null
        && o.Kind is not EntityKind.Butterfly;

    /// <summary>Passt alles, was mitfährt, noch unter die Decke?</summary>
    private bool LiftsRiders(Elevator e, double up)
    {
        foreach (int id in e.Riders)
            if (_entities.Get(id) is { Removed: false, Item.IsEmpty: true } o && o.Body.Height > PlayerBody.Height && o.Body.Collides(_world, o.Body.Position with { Y = o.Body.Position.Y + up + 0.02 }))
                return false;
        return true;
    }

    /// <summary>Setzt Tiere und Gegenstände auf die Oberkante; sie haben ihren eigenen Schritt schon getan.</summary>
    private void CarryOnElevator(Elevator e)
    {
        foreach (var o in _entities.All)
        {
            if (!Weighs(o)) continue;
            var body = o.Body;
            if (!e.Body.Under(body.Position, 0) || e.Body.Catch(body.Position, -body.Velocity.Y * Dt, e.Riders.Contains(o.Id)) is not { } on || body.Velocity.Y > 0.5)
            {
                if (e.Riders.Remove(o.Id)) body.LeaveDeck();
                continue;
            }
            if (body.Collides(_world, on with { Y = on.Y + 1e-4 })) on = e.Body.Inside(on, body.HalfWidth);
            body.Rest(on with { Y = on.Y + 1e-4 }, e.Body);
            e.Riders.Add(o.Id);
        }
        if (e.Riders.Count > 0 && _tickCount % TicksPerSecond == 0) e.Riders.RemoveWhere(id => _entities.Get(id) is not { Removed: false });
    }

    /// <summary>Steht dieser Spieler auf einer Plattform (seine Höhe kommt etwas verspätet)?</summary>
    private bool OnElevator(Vec3d feet)
    {
        foreach (var e in _elevators.Values)
            if (e.Body.Under(feet, PlayerBody.HalfWidth) && System.Math.Abs(feet.Y - e.Body.Top) < 0.1 + System.Math.Abs(e.V) * 0.3) return true;
        return false;
    }

    /// <summary>Käme ein Block hier in die Plattform?</summary>
    private bool ElevatorIn(BlockPos pos)
    {
        foreach (var e in _elevators.Values)
        {
            double ahead = System.Math.Abs(e.V) * 0.5;
            if (pos.X >= e.Deck.X0 && pos.X < e.Deck.X0 + 2 && pos.Z >= e.Deck.Z0 && pos.Z < e.Deck.Z0 + 2 && pos.Y < e.Body.Top + ahead && pos.Y + 1 > e.Y - ahead) return true;
        }
        return false;
    }

    // ---------------- Bedienen ----------------

    private void TellElevator(Elevator e)
    {
        e.Tell = ElevatorTell;
        SendToAll(StateOf(e));
    }

    private static ElevatorMsg StateOf(Elevator e) => new(e.Id, e.Deck, e.Y, e.V, e.Target, e.Speed);

    private void RemoveElevator(Elevator e)
    {
        _elevators.Remove(e.Id);
        foreach (int id in e.Riders) _entities.Get(id)?.Body.LeaveDeck();
        SendToAll(new ElevatorGoneMsg(e.Id));
    }

    /// <summary>Losschicken. Falsch, wenn sie dort schon steht.</summary>
    private bool SendElevator(Elevator e, double goal)
    {
        if (System.Math.Abs(goal - e.Y) < 0.05 && e.V == 0) return false;
        (e.Goal, e.Stuck, e.Scan) = (goal, 0, 0);
        return true;
    }

    /// <summary>Rechtsklick auf Rufschalter und Schiene (mit Plattform oder weiterer Schiene in der Hand).</summary>
    internal bool UseElevator(int player, BlockPos pos, ushort block)
    {
        if (!Meadow.OnElevatorWall(block) || PlayerById(player) is not { } s) return false;
        if (s.Dead || !InReachUse(s, pos)) return true;
        if (Meadow.IsElevatorSwitch(block)) CallElevator(s, pos);
        else if (s.Inventory.SelectedStack.Id == MeadowItems.ElevatorPlatform) HangPlatform(s, pos, block);
        else if (s.Inventory.SelectedStack.Id == BlockIds.ElevatorRail) ExtendElevatorRail(s, pos, block);
        else return false;
        return true;
    }

    private void CallElevator(PlayerSession s, BlockPos pos)
    {
        EmitSound(Sound.WagonLever, pos.Center);
        var near = _elevators.Values.Select(e => (Lift: e, To: Elevators.CalledTo(_world, e.Deck, e.Y, pos))).Where(c => c.To is not null)
            .OrderBy(c => (c.Lift.Deck.Center(0) - pos.Center with { Y = 0 }).Length).ToList();
        if (near.Count == 0) Reply(s, "Zu diesem Rufschalter gehört keine Plattform. Er wirkt bis drei Blöcke neben ihr, irgendwo an ihrer Schiene.");
        else if (!SendElevator(near[0].Lift, near[0].To!.Value)) Reply(s, "Die Plattform steht schon hier.");
    }

    /// <summary>Hängt die Plattform an die Schiene: auf die Seite, auf der Platz ist, so tief wie möglich.</summary>
    private void HangPlatform(PlayerSession s, BlockPos pos, ushort rail)
    {
        if (_elevators.Values.Any(e => e.Deck.X == pos.X && e.Deck.Z == pos.Z && Elevators.Rails(_world, e.Deck, e.Y) is { } r && pos.Y >= r.Low && pos.Y <= r.High))
        {
            Reply(s, "An dieser Schiene hängt schon eine Plattform.");
            return;
        }
        foreach (int side in (int[])[1, -1])
        {
            var deck = new ElevatorDeck(pos.X, pos.Z, Meadow.ElevatorFacing(rail), side);
            if (!Elevators.Open(_world, deck, pos.Y) || Elevators.Range(_world, deck, pos.Y) is not { } free || !(free.High > pos.Y || Elevators.Open(_world, deck, pos.Y + 1))) continue;
            if (_elevators.Values.Any(e => System.Math.Abs(e.Deck.X0 - deck.X0) < 2 && System.Math.Abs(e.Deck.Z0 - deck.Z0) < 2)) continue;
            s.Inventory.TakeOne(s.Inventory.Selected);
            SendInventory(s);
            var made = new Elevator(_nextElevator++, deck, System.Math.Max(free.Low, pos.Y - 3));
            _elevators.Add(made.Id, made);
            TellElevator(made);
            EmitSound(Sound.ElevatorStop, deck.Center(made.Y));
            return;
        }
        Reply(s, "Die Plattform braucht vor und neben der Schiene zwei mal zwei freie Felder, zwei Blöcke hoch.");
    }

    /// <summary>Schiene an Schiene: oben ans Ende, sonst unten.</summary>
    private void ExtendElevatorRail(PlayerSession s, BlockPos pos, ushort rail)
    {
        foreach (int way in (int[])[1, -1])
        {
            var p = pos;
            for (int k = 0; k < Elevators.MostRails && _world.GetBlock(p) == rail; k++) p = p.Offset(0, way, 0);
            if (!Loaded(p) || !BlockRegistry.GivesWay(_world.GetBlock(p)) || BlockRegistry.IsLiquid(_world.GetBlock(p)) || !Elevators.Holds(_world, p, rail, Meadow.ElevatorFacing(rail))) continue;
            if (!InRange(s, p) || !MayTouch(s, p, ClaimRight.All, locks: false)) continue;
            s.Inventory.TakeOne(s.Inventory.Selected);
            SendInventory(s);
            _world.SetByPlayer(p, rail);
            BroadcastBlock(p, rail);
            EmitPlaced(p, rail);
            return;
        }
        Reply(s, "Hier geht die Schiene nicht weiter: Sie braucht Platz und alle vier Blöcke eine Wand dahinter.");
    }

    internal void PullElevator(int player, ElevatorUseMsg use)
    {
        if (PlayerById(player) is not { Dead: false } s || !_elevators.TryGetValue(use.Id, out var e) || !Loaded(e.Cell)) return;
        if (!e.Deck.Over(s.Position.X, s.Position.Z, ReachDistance) || System.Math.Abs(s.Position.Y - e.Y) > ReachDistance + 1) return;
        if (!MayTouch(s, e.Cell, use.Take ? ClaimRight.All : ClaimRight.Use, locks: false)) return;
        if (use.Take)
        {
            if (e.Travels) { Reply(s, "In Fahrt lässt sich die Plattform nicht abnehmen."); return; }
            if (!s.Inventory.SelectedStack.IsEmpty) return;
            RemoveElevator(e);
            GiveOrDrop(s, MeadowItems.ElevatorPlatform, 1, e.Deck.Center(e.Y + 0.3));
            SendInventory(s);
            return;
        }
        if (use.Part == ElevatorPart.Deck) return;
        EmitSound(Sound.WagonLever, e.Deck.Center(e.Y + 1));
        var stops = Elevators.Stops(_world, e.Deck, e.Y);
        bool up = use.Part == ElevatorPart.Up;
        double? to = up ? stops.Where(y => y > e.Y + 0.1).Select(y => (double?)y).FirstOrDefault() : stops.Where(y => y < e.Y - 0.1).Select(y => (double?)y).LastOrDefault();
        if (to is not { } goal) Reply(s, up ? "Höher geht es nicht." : "Tiefer geht es nicht.");
        else SendElevator(e, goal);
    }

    // ---------------- Schienen und Schalter ----------------

    /// <summary>An welche Wand ein Teil hier kommt; null mit Begründung, wo es nicht hält. Die Winde zeigt mit der Welle vom Spieler weg.</summary>
    private ushort? ElevatorPlaceFor(BlockPos pos, ushort item, int look, out string refusal)
    {
        refusal = "";
        if (Meadow.IsElevatorWinch(item))
        {
            for (int i = 0; i < 4; i++) // zum ersten Nachbarn, der Kraft geben kann
            {
                int d = PowerNet.FacingDir(look + i);
                if (PowerNet.HasPort(_world.GetBlock(PowerNet.Step(pos, d)), PowerNet.Opposite(d))) return (ushort)(BlockIds.ElevatorWinch + (look + i & 3));
            }
            return (ushort)(BlockIds.ElevatorWinch + (look & 3));
        }
        if (!BlockRegistry.IsLiquid(_world.GetBlock(pos)))
        {
            foreach (int dy in (int[])[-1, 1])
                if (Meadow.IsElevatorRail(item) && _world.GetBlock(pos.Offset(0, dy, 0)) is var next && Meadow.IsElevatorRail(next) && Elevators.Holds(_world, pos, item, Meadow.ElevatorFacing(next))) return next;
            foreach (int turn in (int[])[0, 1, 3, 2])
                if (Elevators.Holds(_world, pos, item, look + turn)) return (ushort)(Meadow.ElevatorItem(item) + (look + turn & 3));
        }
        refusal = $"{BlockRegistry.Get(item).Name}: braucht eine feste Wand dahinter.";
        return null;
    }

    /// <summary>Ein Block ist weg: Schienen und Schalter daran, die keinen Halt mehr haben, fallen ab.</summary>
    private void DropElevatorParts(BlockPos pos)
    {
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            Check(pos.Offset(-dx, 0, -dz), f);
        }
        foreach (int way in (int[])[-1, 1]) // war es selbst eine Schiene, tragen sich die daneben vielleicht nicht mehr
            Check(pos.Offset(0, way, 0), null);

        void Check(BlockPos p, int? wall)
        {
            ushort id = _world.GetBlock(p);
            if (!Meadow.OnElevatorWall(id) || wall is { } f && Meadow.ElevatorFacing(id) != f || Elevators.Holds(_world, p, id, Meadow.ElevatorFacing(id))) return;
            _world.SetByPlayer(p, BlockIds.Air);
            BroadcastBlock(p, BlockIds.Air);
            DropFromBlock(p, new ItemStack(Meadow.ElevatorItem(id), 1));
            Check(p.Offset(0, 1, 0), null);
            Check(p.Offset(0, -1, 0), null);
        }
    }

    // ---------------- Kommen, Gehen, Spielstand ----------------

    internal void ElevatorsFor(int player)
    {
        if (PlayerById(player) is not { } s) return;
        foreach (var e in _elevators.Values) s.Conn.Send(StateOf(e));
        // Wer beim Abmelden darauf stand, steht wieder darauf, auch wenn sie inzwischen woanders ist
        if (!s.RodeElevator) return;
        s.RodeElevator = false;
        if (_elevators.Values.Where(e => e.Deck.Over(s.Position.X, s.Position.Z, 0.2)).MinBy(e => System.Math.Abs(e.Y - s.Position.Y)) is not { } on) return;
        s.Position = on.Body.Inside(s.Position with { Y = on.Body.Top + 0.02 }, PlayerBody.HalfWidth);
        s.LastTickPosition = s.Position;
        s.Conn.Send(new TeleportMsg(s.Position));
    }

    internal JsonNode? SaveElevatorRider(int player) => PlayerById(player) is { } s && !s.Dead && OnElevator(s.Position) ? new JsonObject { ["elevator"] = true } : null;

    internal void LoadElevatorRider(int player, JsonElement data)
    {
        if (PlayerById(player) is { } s) s.RodeElevator = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("elevator", out var on) && on.ValueKind == JsonValueKind.True;
    }

    internal JsonNode? SaveElevators()
    {
        if (_elevators.Count == 0) return null;
        var list = new JsonArray();
        foreach (var e in _elevators.Values)
            list.Add(new JsonObject { ["x"] = e.Deck.X, ["z"] = e.Deck.Z, ["f"] = e.Deck.Facing, ["s"] = e.Deck.Side, ["y"] = e.Y, ["to"] = e.Goal });
        return new JsonObject { ["elevators"] = list };
    }

    internal void LoadElevators(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("elevators", out var list) || list.ValueKind != JsonValueKind.Array) return;
        foreach (var d in list.EnumerateArray())
        {
            var deck = new ElevatorDeck(d.GetProperty("x").GetInt32(), d.GetProperty("z").GetInt32(), d.GetProperty("f").GetInt32() & 3, d.GetProperty("s").GetInt32() < 0 ? -1 : 1);
            var e = new Elevator(_nextElevator++, deck, d.GetProperty("y").GetDouble()) { Goal = d.GetProperty("to").GetDouble() };
            _elevators.Add(e.Id, e);
        }
    }

    // ---------------- Für Tests ----------------

    /// <summary>Unterkante, Tempo und Ziel der Plattform an dieser Säule, oder null.</summary>
    public (double Y, double V, double Goal)? ElevatorForTest(int x, int z)
    {
        (double, double, double)? found = null;
        RunOnTick(() =>
        {
            if (_elevators.Values.FirstOrDefault(e => e.Deck.X == x && e.Deck.Z == z) is { } e) found = (e.Y, e.V, e.Goal);
        });
        return found;
    }

    /// <summary>Wie viele Tiere und Gegenstände auf der Plattform an dieser Säule mitfahren.</summary>
    public int ElevatorRidersForTest(int x, int z)
    {
        int found = 0;
        RunOnTick(() => found = _elevators.Values.FirstOrDefault(e => e.Deck.X == x && e.Deck.Z == z)?.Riders.Count ?? 0);
        return found;
    }
}
