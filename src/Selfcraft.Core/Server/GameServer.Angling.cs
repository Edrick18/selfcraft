using Selfcraft.Core.Audio;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Angeln auf dem Server (<see cref="Angling"/>): auswerfen, der Schwimmer fliegt und schwimmt, einholen und abbrechen. Biss, Kampf und Landung
/// stehen in GameServer.Angling.Bite.cs, Blinker und Senkblei in GameServer.Angling.Sunk.cs, die Reuse in GameServer.Angling.Trap.cs. Aufgerufen wird alles aus GameServer.Modern.cs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Eine Schnur im Wasser oder in der Luft, höchstens eine je Spieler.</summary>
    private sealed class FishingLine(PlayerSession owner, RodDef rod, ItemStack bait, ServerEntity bobber)
    {
        public PlayerSession Owner { get; } = owner;
        public RodDef Rod { get; } = rod;
        public ServerEntity Bobber { get; } = bobber;
        public BobberState Float => Bobber.Bobber!;

        /// <summary>Was an der Schnur hängt; ohne Schwimmer ist <see cref="Bobber"/> der Blinker oder das Senkblei.</summary>
        public AnglingRig Rig { get; } = Angling.RigOf(rod, Angling.BaitOf(bait.Id));

        /// <summary>Was am Haken hängt; leer ist der blanke Haken.</summary>
        public ItemStack Bait { get; set; } = bait;
        public FishingPhase Phase { get; set; } = FishingPhase.Flying;

        /// <summary>Seit welchem Takt diese Phase gilt, und wann als Nächstes etwas geschieht.</summary>
        public long Since { get; set; }
        public long Next { get; set; }

        /// <summary>Der Schwimmer kommt durch die Luft zurück zum Angler.</summary>
        public bool Returning { get; set; }

        /// <summary>So weit wurde der Schwimmer am Ende der Schnur schon mitgeschleift (Blöcke).</summary>
        public double Towed { get; set; }
        public ReelInput Input { get; set; }

        /// <summary>
        /// Der Fisch, den der Köder beschäftigt; <see cref="Tasting"/>: er ist da und zupft, so oft noch, wie <see cref="Nibbles"/> sagt. Beim Blinker
        /// schießt er dann darauf zu, und <see cref="Nibbles"/> zählt, wie oft man vorher noch innehalten muss.
        /// </summary>
        public ServerEntity? Fish { get; set; }
        public bool Tasting { get; set; }
        public int Nibbles { get; set; }
        public LineFight? Fight { get; set; }

        /// <summary>So lange steht der Blinker schon still (Sekunden).</summary>
        public double Still { get; set; }

        /// <summary>An Land: der Fisch an der Schnur, und von wo er kommt.</summary>
        public ItemStack Catch { get; set; }
        public Vec3d From { get; set; }

        /// <summary>Zug an der Schnur, 0 schlaff bis 1 am Reißen, und was zuletzt gemeldet wurde.</summary>
        public float Tension { get; set; }
        public (FishingPhase Phase, float Tension, long Tick) Sent { get; set; } = (FishingPhase.None, 0, -1000);
    }

    private readonly Dictionary<int, FishingLine> _lines = new();

    /// <summary>Seit wann die Schnur eines Spielers wieder drin ist: So lange kann er höchstens ausgeholt haben.</summary>
    private readonly Dictionary<int, long> _linesIn = new();

    /// <summary>So schnell kommt der Schwimmer durch die Luft zurück (Blöcke je Sekunde), und so lange bleibt er vorher liegen, wo er an Land fiel.</summary>
    private const double LineReturnSpeed = 10, LineLiesSeconds = 0.45;

    /// <summary>Länger fliegt kein Schwimmer; hängt er dann noch in der Luft, wird eingeholt.</summary>
    private const double BobberFlightSeconds = 5;

    /// <summary>So schnell trägt ihn fließendes Wasser (Blöcke je Sekunde).</summary>
    private const double BobberDrift = 0.8;

    /// <summary>So nah am Angler (waagerecht) nimmt man den Schwimmer aus dem Wasser.</summary>
    private const double BobberPickUp = 2.4;

    /// <summary>Wer weitergeht oder wegfährt, schleift den Schwimmer am Ende der Schnur höchstens so weit mit (Blöcke); dann ist sie eingeholt.</summary>
    private const double TowMost = 2.5;

    /// <summary>So viel Platz bleibt zwischen einem Rumpf und dem Schwimmer.</summary>
    private const double HullRim = 0.2;

    /// <summary>So weit weg vom Angler sehen andere Spieler Rute, Schnur und Schwimmer.</summary>
    private const double LineViewDistance = 64;

    // ---------------- Haken der Gruppe (Modern) ----------------

    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah.</summary>
    private bool UseAngling(PlayerSession s, BlockPos pos, ushort id, bool sneak) => UseTrap(s, pos, id, sneak);

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceAngling(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal) =>
        PlaceTrap(pos, item, look, ref id, ref refusal);

    private void AnglingPlaced(PlayerSession s, BlockPos pos, ushort id) => TrapPlaced(pos, id);

    private void AnglingRemoved(BlockPos pos, ushort removed) { }

    /// <summary>In jedem Takt.</summary>
    private void TickAngling()
    {
        if (_lines.Count > 0)
            foreach (var l in _lines.Values.ToList()) TickLine(l);
        TickTraps();
    }

    // ---------------- Auswerfen, einholen, aufhören ----------------

    private void HandleCast(PlayerSession s, CastMsg m)
    {
        if (s.Dead || s.SleepPos is not null || _lines.ContainsKey(s.Id)) return;
        if (Angling.RodOf(s.Inventory.SelectedStack.Id) is not { } rod) return;
        // Weiter als die Zeit seit dem letzten Einholen erlaubt, kann niemand ausgeholt haben (zwei Takte Spiel für die Laufzeit)
        double held = (_tickCount - _linesIn.GetValueOrDefault(s.Id) + 2) * Dt;
        double power = System.Math.Min(System.Math.Clamp(m.Power, 0, 1), held / Angling.CastSeconds);
        double pitch = System.Math.Clamp(m.Pitch, -System.Math.PI / 2, System.Math.PI / 2);

        // Der Köder aus der Nebenhand kommt an den Haken
        var bait = ItemStack.Empty;
        if (!s.OffHand.IsEmpty && Angling.BaitFor(rod, s.OffHand.Id) != BaitKind.None)
        {
            bait = s.OffHand.WithCount(1);
            s.OffHand = s.OffHand.WithCount(s.OffHand.Count - 1);
            SendInventory(s);
        }

        // von der Rutenspitze aus, aber nicht durch eine Wand hindurch
        var eye = AnglerEye(s);
        var ahead = Hunting.Direction(m.Yaw, 0) * Angling.TipAhead + new Vec3d(0, Angling.TipUp, 0);
        double way = ahead.Length;
        var wall = VoxelRaycast.Cast(_world, eye, ahead * (1 / way), way, BlockRegistry.IsSolid);
        var start = eye + ahead * (System.Math.Max(0, (wall?.Distance ?? way) - 0.1) / way);
        var bobber = _entities.SpawnBobber(start, Stray(rod, m.Yaw, pitch, power), new BobberState(s.Id, rod, Angling.BaitOf(bait.Id)) { InAir = true });
        var line = new FishingLine(s, rod, bait, bobber) { Since = _tickCount };
        _lines[s.Id] = line;
        EmitToOthers(s, Sound.LineWhir, eye);
        SendLine(line);
    }

    /// <summary>Der Wurf; mit einer steifen Rute geht er etwas daneben (<see cref="RodDef.Stray"/>).</summary>
    private Vec3d Stray(RodDef rod, double yaw, double pitch, double power)
    {
        if (rod.Stray <= 0) return Angling.Throw(rod, yaw, pitch, power);
        double Off() => (_rng.NextDouble() * 2 - 1) * rod.Stray;
        return Angling.Throw(rod, yaw + Off(), pitch, power) * (1 + Off() / 2); // die Weite wächst mit dem Quadrat des Schwungs
    }

    private void HandleReel(PlayerSession s, ReelInput input)
    {
        if (input > ReelInput.Stop || !_lines.TryGetValue(s.Id, out var l)) return;
        bool pressed = input == ReelInput.Pull && l.Input != ReelInput.Pull;
        l.Input = input;
        if (l.Phase is FishingPhase.Flying or FishingPhase.Landed) return;
        if (input == ReelInput.Stop)
        {
            LoseFish(l, scared: false);
            Return(l);
        }
        else if (pressed) Strike(l);
    }

    /// <summary>Beim Verlassen und beim Beenden: Köder oder Fisch zurück ins Gepäck, bevor gespeichert wird.</summary>
    private void StopAngling(PlayerSession s)
    {
        if (_lines.TryGetValue(s.Id, out var l)) EndLine(l);
        _linesIn.Remove(s.Id);
    }

    // ---------------- Takt ----------------

    private void TickLine(FishingLine l)
    {
        var s = l.Owner;
        bool holds = !s.Dead && s.SleepPos is null && s.Inventory.SelectedStack.Id == l.Rod.Item;
        if (!holds || l.Bobber.Removed || (l.Bobber.Body.Position - s.Position).Length > l.Rod.Line * 2.5)
        {
            EndLine(l);
            return;
        }
        if (l.Phase == FishingPhase.Landed) TickLanding(l);
        else if (l.Returning) TickReturn(l);
        else if (l.Phase == FishingPhase.Flying) TickFlight(l);
        else if (l.Phase == FishingPhase.Fight) TickFight(l);
        else if (l.Rig == AnglingRig.Float ? TickFloat(l) : TickSunk(l))
        {
            if (l.Rig == AnglingRig.Spinner) TickSpin(l);
            else TickBite(l);
        }
        if (_lines.ContainsKey(s.Id)) SendLine(l);
    }

    private void SetPhase(FishingLine l, FishingPhase phase)
    {
        l.Phase = phase;
        l.Since = _tickCount;
        l.Float.InAir = phase is FishingPhase.Flying or FishingPhase.Landed;
    }

    /// <summary>Die Augen des Anglers; im Boot sitzt er, dort sind sie tiefer.</summary>
    private static Vec3d AnglerEye(PlayerSession s) => s.Position + new Vec3d(0, PlayerBody.EyeHeight - (s.Carried ? BoatMotion.SeatDrop : 0), 0);

    /// <summary>Das Boot, dessen Rumpf (mit so viel Rand) über dieser Stelle liegt, oder null.</summary>
    private BoatRide? HullOver(Vec3d p, double rim)
    {
        foreach (var e in _entities.All)
            if (e is { Removed: false, Boat: { } ride } && System.Math.Abs(p.Y - ride.Hull.Position.Y) < 3 && HullGap(ride, p) < rim) return ride;
        return null;
    }

    /// <summary>Die nächste Stelle neben der Bordwand.</summary>
    private static Vec3d BesideHull(BoatRide ride, Vec3d p)
    {
        var at = Boats.ToBoat(ride.Hull.Position, ride.Hull.Yaw, p);
        double wide = ride.Def.HalfWidth + HullRim, far = ride.Def.HalfLength + HullRim;
        at = wide - System.Math.Abs(at.X) < far - System.Math.Abs(at.Z) ? at with { X = at.X < 0 ? -wide : wide } : at with { Z = at.Z < 0 ? -far : far };
        return Boats.ToWorld(ride.Hull.Position, ride.Hull.Yaw, at);
    }

    /// <summary>Wo die Rutenspitze ist, wenn der Angler zu <paramref name="target"/> hin steht. Seine Drehung zählt nicht: Umsehen reißt keine Schnur.</summary>
    private static Vec3d RodTip(PlayerSession s, Vec3d target)
    {
        var eye = AnglerEye(s) + new Vec3d(0, Angling.TipUp, 0);
        var way = (target - eye) with { Y = 0 };
        double far = way.Length;
        return far < 0.05 ? eye : eye + way * (System.Math.Min(Angling.TipAhead, far) / far);
    }

    private void TickFlight(FishingLine l)
    {
        var b = l.Bobber.Body;
        if (l.Next > 0) // liegt an Land
        {
            if (_tickCount >= l.Next) Return(l);
            return;
        }
        var from = b.Position;
        var v = b.Velocity with { Y = b.Velocity.Y - Angling.BobberGravity * Dt };
        var to = from + v * Dt;

        // Am Ende der Schnur schwingt er nicht weiter hinaus
        var tip = RodTip(l.Owner, to);
        var span = to - tip;
        if (span.Length > l.Rod.Line)
        {
            var taut = span.Normalized();
            to = tip + taut * l.Rod.Line;
            double outward = v.X * taut.X + v.Y * taut.Y + v.Z * taut.Z;
            if (outward > 0) v -= taut * outward;
        }

        var step = to - from;
        double length = step.Length;
        if (length > 1e-6 && VoxelRaycast.Cast(_world, from, step * (1 / length), length, BlockRegistry.IsSolid) is { } hit
            && !BlockRegistry.IsLiquid(_world.GetBlock(hit.Block)))
        {
            b.Position = from + step * (System.Math.Max(0, hit.Distance - 0.06) / length);
            b.Velocity = Vec3d.Zero;
            l.Next = _tickCount + (long)(LineLiesSeconds * TicksPerSecond);
            return;
        }
        if (HullOver(to, 0.05) is { } deck && to.Y < deck.Hull.Position.Y + deck.Def.Height) // in ein Boot gefallen: wie an Land
        {
            if (l.Rod.Rings && deck == l.Owner.Boat?.Boat) // durch die Ringe läuft Schnur nach: über die eigene Bordwand kommt er immer
            {
                b.Position = BesideHull(deck, to) with { Y = to.Y };
                b.Velocity = v;
                return;
            }
            b.Position = to with { Y = System.Math.Max(to.Y, deck.Hull.Position.Y + deck.Def.Draft + 0.1) };
            b.Velocity = Vec3d.Zero;
            l.Next = _tickCount + (long)(LineLiesSeconds * TicksPerSecond);
            return;
        }
        b.Position = to;
        b.Velocity = v;
        if (Waters.SurfaceAt(_world, to.X, to.Y, to.Z, 0, 0) is { } top && to.Y <= top)
        {
            b.Position = to with { Y = top };
            b.Velocity = Vec3d.Zero;
            SetPhase(l, FishingPhase.Waiting);
            EmitSound(Sound.BobberPlop, b.Position, pitch: l.Rig == AnglingRig.Ground ? 0.82f : 1);
        }
        else if ((_tickCount - l.Since) * Dt > BobberFlightSeconds) Return(l);
    }

    /// <summary>
    /// Der Schwimmer auf dem Wasser: treibt mit der Strömung, kommt beim Einholen näher und wird von der straffen Schnur mitgezogen. <c>false</c>,
    /// wenn da kein Wasser mehr ist und eingeholt wird.
    /// </summary>
    private bool TickFloat(FishingLine l)
    {
        var b = l.Bobber.Body;
        var p = b.Position;
        if (Waters.SurfaceAt(_world, p.X, p.Y, p.Z) is null)
        {
            LoseFish(l, scared: false);
            Return(l);
            return false;
        }
        var flow = Waters.CurrentAt(_world, p) * BobberDrift;
        var to = p + flow * Dt;
        if (Waters.SurfaceAt(_world, to.X, to.Y, to.Z) is null) to = p; // am Ufer bleibt er liegen

        var tip = RodTip(l.Owner, to);
        var toward = (tip - to) with { Y = 0 };
        double level = toward.Length, height = tip.Y - to.Y;
        bool pulled = false;
        if (l.Input == ReelInput.Pull && level > 1e-3)
        {
            to += toward * (System.Math.Min(level, l.Rod.Reel * Dt) / level);
            pulled = true;
        }
        // Weiter als die Schnur reicht, kommt er nicht weg: Wer geht oder fährt, zieht ihn ein Stück hinter sich her
        double reach = System.Math.Sqrt(System.Math.Max(0.25, l.Rod.Line * l.Rod.Line - height * height));
        if (level > reach)
        {
            to += toward * ((level - reach) / level);
            pulled = true;
        }
        l.Towed = System.Math.Max(0, l.Towed + System.Math.Max(0, level - reach) - System.Math.Max(BobberDrift, flow.Length) * Dt); // was die Strömung treibt, zählt nicht
        bool aboard = false;
        if (HullOver(to, HullRim) is { } hull)
        {
            // Am eigenen Boot nimmt man ihn aus dem Wasser, an jedem anderen gleitet er entlang
            aboard = pulled && hull == l.Owner.Boat?.Boat;
            to = BesideHull(hull, to);
        }
        if (Waters.SurfaceAt(_world, to.X, to.Y, to.Z) is { } top) b.Position = to with { Y = top };
        else if (pulled)
        {
            LoseFish(l, scared: false);
            Return(l);
            return false;
        }
        if (aboard || l.Towed > TowMost || pulled && ((l.Owner.Position - b.Position) with { Y = 0 }).Length < BobberPickUp)
        {
            LoseFish(l, scared: false);
            Return(l);
            return false;
        }
        l.Tension = pulled ? 0.16f : 0;
        return true;
    }

    /// <summary>Schwimmer einholen: er kommt durch die Luft zurück.</summary>
    private void Return(FishingLine l)
    {
        l.Returning = true;
        l.Tension = 0;
        l.Next = 0;
        SetPhase(l, FishingPhase.Flying);
    }

    private void TickReturn(FishingLine l)
    {
        var b = l.Bobber.Body;
        var tip = RodTip(l.Owner, b.Position);
        var way = tip - b.Position;
        double left = way.Length, step = (LineReturnSpeed + System.Math.Abs(l.Owner.Boat?.Boat?.Hull.Speed ?? 0)) * Dt; // auch einem fahrenden Boot nach
        if (left <= step + 0.3)
        {
            EndLine(l);
            return;
        }
        // im Bogen: zu Beginn etwas nach oben
        b.Position += way * (step / left) + new Vec3d(0, System.Math.Min(0.09, left * 0.02), 0);
    }

    /// <summary>Die Schnur ist drin (oder weg): Fisch freilassen, Köder oder Fang zurückgeben, Schwimmer weg, allen Bescheid sagen.</summary>
    private void EndLine(FishingLine l, FishingPhase last = FishingPhase.None)
    {
        var s = l.Owner;
        LoseFish(l, scared: false);
        if (!l.Bait.IsEmpty) PutBaitBack(s, l.Bait);
        if (!l.Catch.IsEmpty) GiveOrDrop(s, l.Catch, s.Position + new Vec3d(0, 1, 0));
        l.Bait = l.Catch = ItemStack.Empty;
        _entities.Remove(l.Bobber);
        _lines.Remove(s.Id);
        _linesIn[s.Id] = _tickCount;
        l.Phase = last;
        l.Tension = 0;
        SendLine(l);
    }

    private void PutBaitBack(PlayerSession s, ItemStack bait)
    {
        if (s.Dead)
        {
            SpawnDroppedItem(s.Position + new Vec3d(0, 0.5, 0), bait, RandomToss(1), 0.5);
            return;
        }
        if (s.OffHand.IsEmpty) s.OffHand = bait;
        else if (s.OffHand.SameKind(bait) && s.OffHand.Count < ItemRegistry.MaxStack(bait.Id))
            s.OffHand = s.OffHand.WithCount(s.OffHand.Count + 1) with { Data = Farming.MergedData(s.OffHand, bait) };
        else
        {
            GiveOrDrop(s, bait, s.Position + new Vec3d(0, 1, 0));
            return;
        }
        SendInventory(s);
    }

    // ---------------- Melden ----------------

    /// <summary>Meldet den Stand an alle in der Nähe, sobald er sich ändert, und jede Sekunde einmal für die, die dazukommen.</summary>
    private void SendLine(FishingLine l)
    {
        var (phase, tension, tick) = l.Sent;
        if (phase == l.Phase && System.Math.Abs(tension - l.Tension) < 0.012f && _tickCount - tick < TicksPerSecond) return;
        l.Sent = (l.Phase, l.Tension, _tickCount);
        var msg = new FishingStateMsg(l.Owner.Id, l.Phase, l.Bobber.Id, l.Tension);
        foreach (var p in _players.Values)
            if (p == l.Owner || (p.Position - l.Owner.Position).Length <= LineViewDistance) p.Conn.Send(msg);
    }

    /// <summary>Ein Klang für alle außer dem, der ihn schon selbst gehört hat.</summary>
    private void EmitToOthers(PlayerSession s, Sound sound, Vec3d at)
    {
        foreach (var p in _players.Values)
            if (p != s && (p.Position - at).Length <= Sounds.Info(sound).Range) EmitSound(sound, at, only: p);
    }

    // ---------------- Regenwürmer ----------------

    /// <summary>Beim Graben kommt ab und zu ein Regenwurm zum Vorschein, am ehesten in feuchtem, dunklem Boden.</summary>
    private void DigWorm(BlockPos pos, ushort broken)
    {
        int tier = Soil.GroundTier(broken);
        if (tier < 0) return;
        double chance = Angling.WormChance(tier, RainAt(pos.X, pos.Z), true, 1);
        if (_rng.NextDouble() >= chance) return; // erst billig würfeln, dann nach Wasser und Frost sehen
        double real = Angling.WormChance(tier, RainAt(pos.X, pos.Z), IsDamp(pos), AirTemperature(pos.X, pos.Y, pos.Z));
        if (_rng.NextDouble() * chance < real) DropFromBlock(pos, new ItemStack(ItemIds.Worm, 1));
    }

    /// <summary>Ist der Boden hier feucht: Wasser nahebei, oder es regnet gerade?</summary>
    private bool IsDamp(BlockPos pos)
    {
        const int Near = 3;
        for (int dy = -1; dy <= 0; dy++)
        for (int dz = -Near; dz <= Near; dz++)
        for (int dx = -Near; dx <= Near; dx++)
            if (BlockRegistry.IsLiquid(_world.GetBlock(pos.Offset(dx, dy, dz)))) return true;
        return WeatherAt(pos.X, pos.Y, pos.Z).Raining;
    }
}
