using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Heißluftballone auf dem Server: aufbauen, mitfahren, treiben lassen, Beitritt und Spielstand; dazu Steigfelle und Stürze auf Ski und Kufen. Ein Ballon gehört zu keinem
/// Chunk: Wo nichts geladen ist, steht er still. Er sucht die Nähe der Spieler nicht, die Mitfahrer laden das Land um sich selbst.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Was der Server je Ballon außer seinem Zustand weiß: zuletzt gemeldet und wann.</summary>
    private sealed class BalloonRun
    {
        public long SentAt;
        public (byte, byte, double, bool, bool) Sent;
        public bool Stale;
        public bool WasGrounded = true;
    }

    private readonly Dictionary<int, Balloon> _balloons = new();
    private readonly Dictionary<int, BalloonRun> _balloonRuns = new();

    /// <summary>Woran jeder Mitfahrer gerade zieht (<see cref="BalloonAct.Pull"/>).</summary>
    private readonly Dictionary<int, int> _pulls = new();
    private readonly Dictionary<int, long> _spilled = new();

    private int _nextBalloon = 1;

    /// <summary>Für Tests und den Probelauf: liest oder ändert die Ballone auf dem Takt des Servers.</summary>
    public T BalloonsForTest<T>(Func<IReadOnlyDictionary<int, Balloon>, T> read)
    {
        T result = default!;
        RunOnTick(() => result = read(_balloons));
        return result;
    }

    private void TellBalloon(Balloon b)
    {
        if (!_balloonRuns.TryGetValue(b.Id, out var run)) _balloonRuns[b.Id] = run = new BalloonRun();
        (run.SentAt, run.Sent, run.Stale) = (_tickCount, Look(b), false);
        SendToAll(BalloonMsg.Of(b));
    }

    /// <summary>Was sofort gemeldet wird, wenn es sich ändert.</summary>
    private static (byte, byte, double, bool, bool) Look(Balloon b) => (b.Bags, (byte)((b.Burning ? 1 : 0) | (b.Vented ? 2 : 0) | (b.Velocity.Length < 0.01 ? 4 : 0)), b.Yaw, b.Grounded, b.Moored is null);

    internal void BalloonAction(int player, BalloonActMsg m)
    {
        if (PlayerById(player) is not { Dead: false } s || Spectating(s) || s.SleepPos is not null) return;
        switch (m.Act)
        {
            case BalloonAct.Place: PlaceBalloon(s, m.At); return;
            case BalloonAct.Leave: LeaveBalloon(s, forced: false); return;
            case BalloonAct.Pull:
                if (s.Balloon is not null) _pulls[s.Id] = m.Value & 3;
                return;
            case BalloonAct.DropBag:
                if (s.Balloon is { Bags: > 0 } on)
                {
                    on.Bags--;
                    on.Velocity += new Vec3d(0, 0.35, 0); // ein Ruck nach oben
                    TellBalloon(on);
                    EmitSound(Sound.SandSlide, on.Position, 0.6f, 1.2f);
                }
                return;
        }
        if (!_balloons.TryGetValue(m.Id, out var b)) return;
        bool near = s.Balloon == b || SpanInReach(s, b.Position + new Vec3d(0, 0.8, 0), m.Act == BalloonAct.Board ? ClaimRight.Use : ClaimRight.All);
        if (!near) return;
        switch (m.Act)
        {
            case BalloonAct.Fit: FitBalloon(s, b, m.Value == 1); break;
            case BalloonAct.Take: TakeBalloon(s, b); break;
            case BalloonAct.Board: BoardBalloon(s, b); break;
            case BalloonAct.Moor: MoorBalloon(s, b); break;
            case BalloonAct.Pattern:
                if (b.Cloth == 0) break;
                b.Pattern = (EnvelopePattern)(((int)b.Pattern + 1) % Balloon.Patterns);
                TellBalloon(b);
                EmitSound(Sound.PlaceCloth, b.Position, 0.8f);
                break;
        }
    }

    // ---------------- Aufbauen ----------------

    private void PlaceBalloon(PlayerSession s, Vec3d at)
    {
        if (s.Inventory.SelectedStack.Id != TravelIds.Basket || s.Carried || !double.IsFinite(at.Length) || !SpanInReach(s, at)) return;
        if (Balloon.Blocked(_world, at) || !Balloon.Blocked(_world, at with { Y = at.Y - 0.1 }) || _balloons.Values.Any(o => (o.Position - at).Length < Balloon.Half * 2.2))
        {
            Reply(s, "Hier ist kein Platz für den Korb. Er braucht festen Boden, zwei Blöcke breit.");
            return;
        }
        if (!Creative(s)) s.Inventory.TakeOne(s.Inventory.Selected);
        SendInventory(s);
        var made = new Balloon(_nextBalloon++, at, System.Math.Round(s.Yaw / (System.Math.PI / 2)) * (System.Math.PI / 2));
        _balloons[made.Id] = made;
        TellBalloon(made);
        EmitSound(Sound.SpanCreak, at);
    }

    private void FitBalloon(PlayerSession s, Balloon b, bool trim)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty) return;
        string? no = null;
        var sound = Sound.PlaceCloth;
        switch (held.Id)
        {
            case TravelIds.Burner:
                if (b.Burner) no = "Der Brenner sitzt schon.";
                else (b.Burner, sound) = (true, Sound.SpanDock);
                break;
            case TravelIds.LinenEnvelope or TravelIds.SilkEnvelope:
                if (b.Cloth != 0) no = "Die Hülle hängt schon.";
                else if (!b.Burner) no = "Erst muss der Brenner auf den Korb.";
                else if (!b.Grounded) no = "Dafür muss der Korb am Boden stehen.";
                else
                {
                    b.Cloth = (byte)(held.Id == TravelIds.SilkEnvelope ? 2 : 1);
                    (b.Base, b.Trim, b.Pattern) = (held.Hue, (byte)(held.Extra >> 8 & 255), (EnvelopePattern)((held.Extra & 255) % Balloon.Patterns));
                    (b.Fill, b.Heat) = (0, 0);
                }
                break;
            case TravelIds.Sandbag:
                if (b.Bags >= Balloon.MostBags) no = "Mehr Sandsäcke trägt der Korb nicht.";
                else b.Bags++;
                break;
            case TravelIds.Anchor:
                if (b.Anchor) no = "Der Anker hängt schon.";
                else (b.Anchor, sound) = (true, Sound.SpanChain);
                break;
            case var id when DyeItems.IsPaint(id):
                if (b.Cloth == 0) return;
                byte hue = (byte)(1 + (int)DyeItems.DyeIn(id));
                if ((trim ? b.Trim : b.Base) == hue) return;
                if (trim) b.Trim = hue; else b.Base = hue;
                break;
            case var id when BoatEngine.FuelOf(id) > 0:
                if (!b.Burner) no = "Erst muss der Brenner auf den Korb.";
                else if (b.Fuel >= Balloon.MostFuel - 1) no = "Der Brenner ist voll.";
                else (b.Fuel, sound) = (System.Math.Min(Balloon.MostFuel, b.Fuel + BoatEngine.FuelOf(id) * Balloon.FuelShare), Sound.Ignite);
                break;
            default: return;
        }
        if (no is not null)
        {
            Reply(s, no);
            return;
        }
        if (!Creative(s)) s.Inventory.TakeOne(s.Inventory.Selected);
        SendInventory(s);
        TellBalloon(b);
        EmitSound(sound, b.Position + new Vec3d(0, 1, 0));
    }

    private static ItemStack EnvelopeOf(Balloon b) =>
        new(b.Cloth == 2 ? TravelIds.SilkEnvelope : TravelIds.LinenEnvelope, 1, 0, (byte)b.Pattern | b.Trim << 8) { Hue = b.Base };

    /// <summary>Abbauen in umgekehrter Reihenfolge; die Hülle erst, wenn sie schlaff ist.</summary>
    private void TakeBalloon(PlayerSession s, Balloon b)
    {
        if (!s.Inventory.SelectedStack.IsEmpty) return;
        string? no = b.Crew > 0 ? "Im Korb steht noch jemand." : !b.Grounded ? "Dafür muss der Korb am Boden stehen." : null;
        ItemStack part = default;
        if (no is null)
        {
            if (b.Bags > 0) (part, b.Bags) = (new ItemStack(TravelIds.Sandbag, 1), (byte)(b.Bags - 1));
            else if (b.Anchor) (part, b.Anchor, b.Moored) = (new ItemStack(TravelIds.Anchor, 1), false, null);
            else if (b.Cloth != 0 && b.Fill > 0.05) no = "Die Hülle ist noch nicht schlaff. Warte, bis sie abgekühlt am Boden liegt.";
            else if (b.Cloth != 0) (part, b.Cloth, b.Fill, b.Heat) = (EnvelopeOf(b), 0, 0, 0);
            else if (b.Burner) (part, b.Burner, b.Fuel) = (new ItemStack(TravelIds.Burner, 1), false, 0);
            else
            {
                RemoveBalloon(b);
                part = new ItemStack(TravelIds.Basket, 1);
            }
        }
        if (no is not null)
        {
            Reply(s, no);
            return;
        }
        GiveOrDrop(s, part, s.Position);
        SendInventory(s);
        if (_balloons.ContainsKey(b.Id)) TellBalloon(b);
        EmitPut(part.Id, b.Position + new Vec3d(0, 1, 0), taken: true);
    }

    private void RemoveBalloon(Balloon b)
    {
        foreach (var p in _players.Values.Where(p => p.Balloon == b).ToList()) LeaveBalloon(p, forced: true);
        _balloons.Remove(b.Id);
        _balloonRuns.Remove(b.Id);
        SendToAll(new BalloonGoneMsg(b.Id));
    }

    private void MoorBalloon(PlayerSession s, Balloon b)
    {
        if (!b.Anchor)
        {
            Reply(s, "An diesem Korb hängt kein Anker.");
            return;
        }
        if (b.Moored is not null) b.Moored = null;
        else
        {
            // senkrecht hinab, so weit das Seil reicht; im Wasser fasst er am Grund
            Vec3d? hold = null;
            for (double down = 0; down < Balloon.AnchorRope - 1 && hold is null; down += 0.5)
            {
                var cell = (b.Position - new Vec3d(0, down + 0.1, 0)).ToBlockPos();
                if (Loaded(cell) && BlockRegistry.IsSolid(_world.GetBlock(cell))) hold = new Vec3d(b.Position.X, cell.Y + 1, b.Position.Z);
            }
            if (hold is null)
            {
                Reply(s, $"Der Boden ist zu weit unten: Das Ankerseil ist {Balloon.AnchorRope:0} Blöcke lang.");
                return;
            }
            b.Moored = hold;
        }
        TellBalloon(b);
        EmitSound(Sound.SpanRope, b.Position);
    }

    // ---------------- Takt ----------------

    internal void TickBalloons()
    {
        if (_balloons.Count == 0) return;
        foreach (var b in _balloons.Values.ToList())
        {
            if (!_balloonRuns.TryGetValue(b.Id, out var run)) _balloonRuns[b.Id] = run = new BalloonRun();
            int pull = 0;
            foreach (int rider in b.Riders) if (rider != 0) pull |= _pulls.GetValueOrDefault(rider);
            b.Burning = (pull & 1) != 0 && b.Burner && b.Fuel > 0;
            // Ist niemand mehr im Korb, bleibt das Ventil offen, bis er sicher liegt: So treibt kein leerer Ballon davon
            b.Vented = (pull & 2) != 0 || b.Crew == 0 && b.Heat > b.FloatHeat - 15;
            bool idle = b.Grounded && b.Crew == 0 && b.Velocity == Vec3d.Zero && b.Fill == 0;
            if (!idle || (_tickCount + b.Id) % TicksPerSecond == 0)
            {
                var ground = WindHere(b.Position);
                double sink = b.Velocity.Y;
                b.Step(_world, HighWind.At(ground, b.Position.Y), Dt);
                if (BeyondEdge(b.Position + b.Velocity)) b.Velocity = b.Velocity with { X = 0, Z = 0 };
                if (b.Grounded && !run.WasGrounded && sink < -0.8) EmitSound(Sound.SpanCreak, b.Position, 1.3f, 0.85f);
                run.WasGrounded = b.Grounded;
            }
            bool moves = b.Velocity != Vec3d.Zero, warms = b.Cloth != 0 && b.Fill > 0;
            long since = _tickCount - run.SentAt;
            if (run.Sent != Look(b) || run.Stale || moves && since >= TicksPerSecond / 4 || warms && since >= TicksPerSecond / 2) TellBalloon(b);
            SeatAloft(b);
        }
    }

    private void SeatAloft(Balloon b)
    {
        for (int i = 0; i < b.Riders.Length; i++)
        {
            if (b.Riders[i] == 0) continue;
            if (!_players.TryGetValue(b.Riders[i], out var s) || s.Balloon != b) { b.Riders[i] = 0; TellBalloon(b); continue; }
            s.Position = s.LastTickPosition = b.SeatAt(i);
            s.FallStartY = null;
            if (_tickCount % 2 != 0) continue;
            var now = new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch);
            if (now == s.SeatSent) continue;
            s.SeatSent = now;
            foreach (var other in _players.Values)
                if (other.Id != s.Id) other.Conn.Send(now);
        }
    }

    // ---------------- Mitfahren ----------------

    private void BoardBalloon(PlayerSession s, Balloon b)
    {
        if (s.Balloon == b) return;
        int seat = Array.IndexOf(b.Riders, 0);
        if (seat < 0)
        {
            Reply(s, "Der Korb ist voll.");
            return;
        }
        var from = s.Position;
        QuitSeat(s);
        TakeSeat(s, b, seat, from);
        EmitSound(Sound.SpanCreak, b.Position, 0.8f);
    }

    private void TakeSeat(PlayerSession s, Balloon b, int seat, Vec3d from)
    {
        (s.Balloon, s.BalloonSeat, s.CarFrom, s.FallStartY) = (b, seat, from, null);
        b.Riders[seat] = s.Id;
        _pulls.Remove(s.Id);
        TellBalloon(b);
        SeatAloft(b);
    }

    /// <summary>
    /// Aussteigen auf festen Boden neben dem Korb. In der Luft bleibt man drin, außer man trägt Fallschirm oder Gleitschirm: Dann springt man ab.
    /// </summary>
    private void LeaveBalloon(PlayerSession s, bool forced)
    {
        if (s.Balloon is not { } b) return;
        var spot = BesideBalloon(s, b);
        if (spot is null && !forced && s.Armor[Garments.ShoulderSlot].Id is ExploreIds.Glider or DyeingIds.Parachute)
        {
            double a = s.Yaw;
            var out1 = b.Position + new Vec3d(-System.Math.Sin(a) * 1.5, 0.3, -System.Math.Cos(a) * 1.5);
            if (!PlayerBody.Collides(_world, out1)) spot = out1;
        }
        if (spot is null && !forced)
        {
            Reply(s, "Hier geht es hinunter. Lande erst, oder trag einen Fallschirm.");
            return;
        }
        var to = spot ?? GroundBelow(b.Position) ?? s.CarFrom;
        QuitBalloon(s);
        ShiftTo(s, to);
        s.Conn.Send(new TeleportMsg(to));
    }

    /// <summary>Den Platz frei machen, ohne ihn zu versetzen (Tod, Teleport).</summary>
    private void QuitBalloon(PlayerSession s)
    {
        if (s.Balloon is not { } b) return;
        s.Balloon = null;
        s.FallStartY = null;
        _pulls.Remove(s.Id);
        if (b.Riders[s.BalloonSeat] == s.Id) b.Riders[s.BalloonSeat] = 0;
        TellBalloon(b);
    }

    private Vec3d? BesideBalloon(PlayerSession s, Balloon b)
    {
        Vec3d? best = null;
        double score = double.MaxValue;
        for (int k = 0; k < 16; k++)
        {
            double a = s.Yaw + k * System.Math.PI / 8, x = -System.Math.Sin(a), z = -System.Math.Cos(a);
            foreach (double far in (double[])[1.25, 1.6, 2])
                foreach (double dy in (double[])[0, 0.5, 1, -0.5, -1, -1.5, -2])
                {
                    var feet = new Vec3d(b.Position.X + x * far, System.Math.Floor(b.Position.Y + 0.1) + dy, b.Position.Z + z * far);
                    double cost = System.Math.Min(k, 16 - k) + far + System.Math.Abs(dy) * 3;
                    if (cost >= score || PlayerBody.Collides(_world, feet) || !PlayerBody.Collides(_world, feet with { Y = feet.Y - 0.1 }) && !(b.Afloat && Waters.IsWet(_world, feet.ToBlockPos()))) continue;
                    (best, score) = (feet, cost);
                }
        }
        return best;
    }

    /// <summary>Ein sicherer Stand unter dieser Stelle: der erste freie Platz über festem Boden oder Wasser; null, wenn darunter nichts geladen ist.</summary>
    private Vec3d? GroundBelow(Vec3d from)
    {
        for (int y = (int)System.Math.Floor(from.Y); y > 1; y--)
        {
            var feet = new Vec3d(from.X, y, from.Z);
            var below = new BlockPos((int)System.Math.Floor(from.X), y - 1, (int)System.Math.Floor(from.Z));
            if (!Loaded(below)) return null;
            if (!PlayerBody.Collides(_world, feet) && (PlayerBody.Collides(_world, feet with { Y = y - 0.1 }) || Waters.IsWet(_world, below))) return feet;
        }
        return null;
    }

    // ---------------- Beitritt und Spielstand ----------------

    internal void BalloonsJoined(int player)
    {
        foreach (var b in _balloons.Values) SendContent(player, BalloonMsg.Of(b));
        if (PlayerById(player) is not { } s || s.AloftBack is not { } back) return;
        s.AloftBack = null;
        // Er fuhr mit, als er ging: wieder in den Korb, wenn es ihn noch gibt und ein Platz frei ist
        if (!_balloons.TryGetValue(back.Id, out var on)) return;
        int seat = back.Seat is >= 0 and < Balloon.Seats && on.Riders[back.Seat] == 0 ? back.Seat : Array.IndexOf(on.Riders, 0);
        if (seat >= 0) TakeSeat(s, on, seat, s.Position);
    }

    /// <summary>Wer geht, während er fährt, steht im Spielstand auf dem Boden darunter und kommt in den Korb zurück, solange der noch da ist.</summary>
    internal void BalloonsLeft(int player)
    {
        _spilled.Remove(player);
        if (PlayerById(player) is not { } s || s.Balloon is not { } b) return;
        s.AloftBack = (b.Id, s.BalloonSeat);
        var to = BesideBalloon(s, b) ?? GroundBelow(b.Position) ?? s.CarFrom;
        QuitBalloon(s);
        s.Position = s.LastTickPosition = to;
    }

    internal void BalloonsDied(int player)
    {
        if (PlayerById(player) is { } s) QuitBalloon(s);
    }

    internal JsonNode? SaveAloft(int player) =>
        PlayerById(player) is not { } s ? null
        : s.AloftBack is { } back ? new JsonArray(back.Id, back.Seat)
        : s.Balloon is { } b ? new JsonArray(b.Id, s.BalloonSeat) : null;

    internal void LoadAloft(int player, JsonElement data)
    {
        if (PlayerById(player) is { } s && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() == 2) s.AloftBack = (data[0].GetInt32(), data[1].GetInt32());
    }

    internal JsonNode? SaveBalloons()
    {
        if (_balloons.Count == 0) return null;
        var rows = new JsonArray();
        foreach (var b in _balloons.Values)
        {
            var row = new JsonArray();
            foreach (double n in (double[])[b.Id, b.Position.X, b.Position.Y, b.Position.Z, b.Yaw, b.Burner ? 1 : 0, b.Anchor ? 1 : 0, b.Bags, b.Cloth, b.Base, b.Trim, (int)b.Pattern, b.Fill, b.Heat, b.Fuel,
                .. b.Moored is { } m ? (double[])[m.X, m.Y, m.Z] : []]) row.Add(n);
            rows.Add(row);
        }
        return rows;
    }

    internal void LoadBalloons(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Array) return;
        foreach (var row in data.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array) continue;
            double[] n = [.. row.EnumerateArray().Select(v => v.GetDouble())];
            if (n.Length is not (15 or 18) || n.Any(v => !double.IsFinite(v))) continue;
            var b = new Balloon((int)n[0], new Vec3d(n[1], n[2], n[3]), n[4])
            {
                Burner = n[5] != 0, Anchor = n[6] != 0, Bags = (byte)System.Math.Clamp(n[7], 0, Balloon.MostBags), Cloth = (byte)System.Math.Clamp(n[8], 0, 2),
                Base = (byte)System.Math.Clamp(n[9], 0, Shades.Count), Trim = (byte)System.Math.Clamp(n[10], 0, Shades.Count), Pattern = (EnvelopePattern)System.Math.Clamp(n[11], 0, Balloon.Patterns - 1),
                Fill = System.Math.Clamp(n[12], 0, 1), Heat = System.Math.Clamp(n[13], 0, Balloon.MostHeat), Fuel = System.Math.Clamp(n[14], 0, Balloon.MostFuel),
                Moored = n.Length == 18 ? new Vec3d(n[15], n[16], n[17]) : null, Grounded = false,
            };
            _balloons[b.Id] = b;
            _nextBalloon = System.Math.Max(_nextBalloon, b.Id + 1);
        }
    }

    // ---------------- Ski und Kufen ----------------

    /// <summary>Felle aufziehen oder abnehmen; sie kommen aus dem Gepäck und gehen dorthin zurück.</summary>
    internal void SwapSkins(int player)
    {
        if (PlayerById(player) is not { Dead: false } s) return;
        var worn = s.Armor[TravelIds.FeetSlot];
        if (!TravelIds.IsSkis(worn.Id) || worn.IsEmpty) return;
        bool on = TravelIds.HasSkins(worn.Id);
        if (!on && !Creative(s) && Has(s, TravelIds.Skins) == 0)
        {
            Reply(s, "Dafür brauchst du Steigfelle im Gepäck.");
            return;
        }
        if (!on) PaySpan(s, TravelIds.Skins, 1);
        s.Armor[TravelIds.FeetSlot] = worn with { Id = TravelIds.Swapped(worn.Id) };
        if (on && !Creative(s)) GiveOrDrop(s, new ItemStack(TravelIds.Skins, 1), s.Position);
        SendInventory(s);
        EmitSound(Sound.PlaceCloth, s.Position, 0.9f, on ? 1.1f : 0.95f);
    }

    /// <summary>
    /// Ein Aufprall in Fahrt, vom Spiel gemeldet, denn das rechnet die Bewegung. Er zählt nur mit Ski oder Kufen an den Füßen, höchstens einmal je Sekunde und nie schneller,
    /// als das Gerät läuft; der Schaden folgt der Regel für Stürze aus der Höhe.
    /// </summary>
    internal void Spill(int player, float speed)
    {
        if (PlayerById(player) is not { Dead: false } s || s.Carried || !float.IsFinite(speed) || !TravelIds.IsGear(s.Armor[TravelIds.FeetSlot].Id)) return;
        if (_spilled.TryGetValue(s.Id, out long last) && _tickCount - last < TicksPerSecond) return;
        _spilled[s.Id] = _tickCount;
        double v = System.Math.Clamp(speed, 0, Skimming.TopSpeed(s.Armor[TravelIds.FeetSlot].Id) * 1.25);
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(new SpillMsg(s.Id, (float)v));
        EmitSound(Sound.SnowScoop, s.Position, 1.2f, 0.8f);
        if (Untouchable(s)) return;
        var damage = new List<(float Amount, DamageCause Cause)>();
        s.Vitals.Landed(Skimming.FallOf(v), false, damage, ArmorParts.FallShare(s.Armor, _armorBook));
        ApplyDamage(s, damage);
    }

    /// <summary>Hinab trägt der Hang, nicht die Kraft: Wer auf Ski oder Kufen saust, zehrt nicht wie ein Läufer bei diesem Tempo.</summary>
    private static double GearPace(PlayerSession s, double pace) => TravelIds.IsGear(s.Armor[TravelIds.FeetSlot].Id) ? System.Math.Min(pace, 1.3) : pace;
}
