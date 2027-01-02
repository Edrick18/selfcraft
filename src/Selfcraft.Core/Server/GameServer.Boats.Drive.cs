using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Fahren: Meldungen des Fahrers prüfen, leere Boote rechnen, alle Insassen auf ihren Platz setzen, speichern und laden.</summary>
public sealed partial class GameServer
{
    /// <summary>So viele Sekunden Fahrt darf ein Fahrer auf einmal nachmelden, wenn Meldungen gestaut waren.</summary>
    private const double AllowanceSeconds = 1.5;

    /// <summary>Kommt so lange nichts vom Fahrer (Takte), treibt der Server das Boot aus.</summary>
    private const int DriverSilent = TicksPerSecond * 3;

    /// <summary>Ein leeres Boot ruht nach so vielen Takten Stillstand; danach sieht der Server nur noch in diesem Abstand nach dem Wasser.</summary>
    private const int BoatRestTicks = TicksPerSecond, BoatLookTicks = TicksPerSecond;

    /// <summary>So viel höher als seine Schwimmlage darf ein gemeldetes Boot liegen (es taucht in Wellen und auf Stufen).</summary>
    private const double BoatLiftSlack = 0.7;

    /// <summary>In jedem Takt.</summary>
    private void TickBoats()
    {
        foreach (var e in _entities.All.Where(x => x.Kind == EntityKind.Boat).ToList())
        {
            var ride = e.Boat!;
            if (ride.Finished)
            {
                TickEngine(e, ride);
                TickNet(e, ride);
            }
            if (ride.Driven && ride.Silent < DriverSilent)
            {
                double top = BelievedTop(ride) + Waters.FastestCurrent; // die Strömung trägt mit
                ride.Allowance = System.Math.Min(ride.Allowance + top * Dt, top * AllowanceSeconds);
                ride.Silent++;
            }
            else Coast(e, ride);
            e.Body.Position = ride.Hull.Position;
            e.Yaw = (float)ride.Hull.Yaw;
            if (ride.Def.BreaksIce) BreakIce(e, ride);
            CarryFit(e, ride); // Content/Animals
            ShowBoat(e, ride);
        }
        foreach (var s in _players.Values)
            if (s.Boat is not null) SeatPlayer(s);
    }

    /// <summary>Ohne Fahrer: austreiben, schwimmen, sinken. Liegt es still, kostet es nichts mehr.</summary>
    private void Coast(ServerEntity e, BoatRide ride)
    {
        if (ride.Still >= BoatRestTicks && (_tickCount + e.Id) % BoatLookTicks != 0) return;
        var hull = ride.Hull;
        var (at, yaw) = (hull.Position, hull.Yaw);
        hull.Cushion = false; // ohne jemanden am Steuer steht das Gebläse
        hull.Step(_world, default(BoatInput) with { Drag = ride.Def.Trawls ? BoatNet.Drag(ride.Flags, ride.Load) : 0 }, Dt);
        if ((ride.Flags & BoatFlags.Anchor) != 0 && ride.Riders[0] == 0) // der Anker hält: Es wiegt sich nur noch auf und ab
        {
            hull.Position = hull.Position with { X = at.X, Z = at.Z };
            (hull.Yaw, hull.Speed, hull.Slide, hull.Spin) = (yaw, 0, 0, 0);
        }
        ride.Effort = 0;
        bool moved = (hull.Position - at).Length > 0.0005 || System.Math.Abs(hull.Yaw - yaw) > 0.0005 || hull.Speed != 0;
        ride.Still = moved ? 0 : ride.Still + 1;
    }

    /// <summary>Lage an alle, die das Boot kennen, außer dem Fahrer (er rechnet es selbst); nur wenn sich etwas geändert hat.</summary>
    private void ShowBoat(ServerEntity e, BoatRide ride)
    {
        var hull = ride.Hull;
        var now = new BoatMoveMsg(e.Id, hull.Position, (float)hull.Yaw, (float)hull.Speed, (float)hull.Slide, (float)hull.Spin, ride.Stroke, ride.Rudder);
        if (now == ride.Sent) return;
        ride.Sent = now;
        foreach (var p in _players.Values)
            if (p.KnownEntities.Contains(e.Id) && !(ride.Driven && ride.Riders[0] == p.Id)) p.Conn.Send(now);
    }

    /// <summary>Wo ein Insasse ist, bestimmt sein Platz. Die anderen erfahren es mit jedem zweiten Takt (seine Figur sitzt dort ohnehin auf dem Boot).</summary>
    private void SeatPlayer(PlayerSession s)
    {
        var ride = s.Boat!.Boat!;
        s.Position = Boats.SeatAt(ride.Def, s.Seat, ride.Hull.Position, ride.Hull.Yaw);
        s.LastTickPosition = s.Position;
        if (_tickCount % 2 != 0) return;
        var now = new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch);
        if (now == s.SeatSent) return;
        s.SeatSent = now;
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(now);
    }

    /// <summary>Wie sehr sich ein Insasse anstrengt, als Tempo zu Fuß gerechnet (<see cref="Vitals"/>): still sitzen, ruhig rudern wie Gehen, kräftig wie Rennen.</summary>
    private static double RowingPace(PlayerSession s) =>
        s.Seat != 0 || s.Boat!.Boat!.Effort is var effort && effort < 0.3 ? 0 : effort < (1 + BoatHelm.HardPace) / 2 ? PlayerBody.WalkSpeed : PlayerBody.SprintSpeed;

    // ---------------- Meldungen des Fahrers ----------------

    private void HandleBoatMove(PlayerSession s, BoatMoveMsg m)
    {
        if (s.Boat is not { Boat: { } ride } e || e.Id != m.BoatId || s.Seat != 0 || !ride.Finished) return;
        if (BeyondEdge(m.Position) || !Believable(s, ride, m)) // unendliche Zahlen weist schon das Lesen der Nachricht ab
        {
            var h = ride.Hull;
            (h.Speed, h.Slide, h.Spin) = (0, 0, 0);
            s.Conn.Send(new BoatPushMsg(e.Id, h.Position, (float)h.Yaw, 0));
            return;
        }
        var hull = ride.Hull;
        ride.Allowance -= Flat(m.Position - hull.Position);
        hull.Position = m.Position;
        hull.Yaw = m.Yaw;
        (hull.Speed, hull.Slide, hull.Spin) = (m.Speed, m.Slide, m.Spin);
        // Anstrengung: wie rasch die Züge aufeinander folgen
        double pulled = (m.Stroke - ride.Stroke + 1) % 1;
        if (pulled > 0.5) pulled = 0;
        ride.Effort += (pulled * BoatBody.StrokeSeconds / System.Math.Max(1, ride.Silent) / Dt - ride.Effort) * 0.2;
        ride.Stroke = System.Math.Clamp(m.Stroke, 0, 1);
        ride.Rudder = System.Math.Clamp(m.Rudder, -1, 1);
        ride.Silent = 0;
        ride.Still = 0;
    }

    private static double Flat(Vec3d v) => System.Math.Sqrt(v.X * v.X + v.Z * v.Z);

    /// <summary>Kann das Boot dorthin gekommen sein: nicht zu schnell, durch nichts Festes hindurch, und es liegt im Wasser?</summary>
    private bool Believable(PlayerSession s, BoatRide ride, BoatMoveMsg m)
    {
        var hull = ride.Hull;
        bool hovers = hull.Cushion = ride.Def.Hovers && ride.Power > 0; // Content/Late
        double top = BelievedTop(ride), way = Flat(m.Position - hull.Position);
        if (System.Math.Abs(m.Speed) > top || System.Math.Abs(m.Slide) > top || way > ride.Allowance) return false;
        // Ohne Paddel wird ein Floß nur langsamer
        if (ride.Def.Drive == BoatDrive.Paddle && !BoatHelm.HasPaddle(s.Inventory.SelectedStack, s.OffHand)
            && System.Math.Abs(m.Speed) > System.Math.Abs(hull.Speed) + 0.3) return false;
        // Der Rumpf darf unterwegs nirgends stecken; ein Boot, das schon klemmt (jemand hat dort gebaut), darf sich lösen
        if (!hull.Collides(_world, hull.Position, hull.Yaw))
        {
            int steps = System.Math.Max(1, (int)System.Math.Ceiling(way / 0.5));
            for (int i = 1; i <= steps; i++)
            {
                double t = (double)i / steps;
                var on = hull.Position + (m.Position - hull.Position) * t;
                if (hovers) on = on with { Y = System.Math.Max(hull.Position.Y, m.Position.Y) }; // eine Stufe hinauf hebt er sich, bevor er darüber ist
                if (hull.Collides(_world, on, hull.Yaw + System.Math.IEEERemainder(m.Yaw - hull.Yaw, 2 * System.Math.PI) * t)) return false;
            }
        }
        // Es schwimmt oder fällt, aber es steigt nicht aus dem Wasser
        if (m.Position.Y <= hull.Position.Y + 0.02) return m.Position.Y > -8;
        if (hovers) return hull.CushionAt(_world, m.Position, m.Yaw) is { } floor && m.Position.Y <= floor + BoatLiftSlack;
        return hull.WaterAt(_world, m.Position, m.Yaw) is { } water && m.Position.Y <= water - ride.Def.Draft + BoatLiftSlack;
    }

    private void HandleBoatAct(PlayerSession s, BoatAct act)
    {
        if (s.Dead || s.Boat is not { Boat: { } ride } e) return;
        switch (act)
        {
            case BoatAct.Leave:
                LeaveBoat(s);
                break;
            case BoatAct.NextSeat:
                for (int i = 1; i < ride.Riders.Length; i++)
                {
                    int seat = (s.Seat + i) % ride.Riders.Length;
                    if (!SeatOpen(ride, seat)) continue; // GameServer.BoatFit.cs
                    TakeSeat(s, e, seat);
                    break;
                }
                break;
            case BoatAct.Sail when s.Seat == 0 && ride.Def.Drive == BoatDrive.Sail:
                ride.Flags ^= BoatFlags.Sail;
                EmitSound(Sound.SailSet, e.Body.Position, 1, (ride.Flags & BoatFlags.Sail) != 0 ? 1 : 0.86f);
                SendToKnowing(e.Id, BoatStateOf(e));
                break;
            case BoatAct.Hold:
                OpenHold(s, e);
                break;
            case BoatAct.Net when ride.Def.Trawls:
                SwitchNet(s, e, ride);
                break;
            case BoatAct.Lamp when ride.Def.Lamp:
                SwitchLamp(e, ride);
                break;
            case BoatAct.Use when ride.Finished:
                UseOnBoat(s, e, ride);
                break;
        }
    }

    // ---------------- Eis ----------------

    /// <summary>Um den Rumpf bleibt so viel Wasser offen, dass er sich noch drehen kann.</summary>
    private const double IceGap = 1.5;

    /// <summary>Liegt ein Boot in diesem Wasserblock oder höchstens <paramref name="gap"/> daneben? Dort friert nichts zu.</summary>
    private bool BoatAt(BlockPos pos, double gap)
    {
        foreach (var e in _entities.All)
        {
            if (e is not { Removed: false, Boat: { } ride }) continue;
            var at = ride.Hull.Position;
            double reach = ride.Def.HalfLength + gap + 1.5;
            if (System.Math.Abs(at.X - pos.X) > reach || System.Math.Abs(at.Z - pos.Z) > reach || System.Math.Abs(at.Y - pos.Y) > 2.5) continue;
            if (HullGap(ride, pos.Center) < gap + 0.5) return true;
        }
        return false;
    }

    // ---------------- Spielstand ----------------

    private static SavedBoat? SaveBoat(ServerEntity e) => e.Boat is not { } ride ? null : new SavedBoat
    {
        Fit = SaveFit(e),
        Kind = (byte)ride.Def.Kind, Step = ride.Step, Added = ride.Added, Flags = (byte)ride.Flags, Fuel = ride.Fuel, Pressure = ride.Pressure,
        Parts = [.. ride.Parts.Select(p => new SavedContainer.SavedStack { Id = p.Id, Count = p.Count })],
        Catch = ride.Catch.Count == 0 ? null : [.. ride.Catch.Select(c => new SavedContainer.SavedStack { Id = c.Id, Count = c.Count, Data = c.Data, Extra = c.Extra, Hue = c.Hue })],
    };

    private void LoadBoat(SavedAnimal a)
    {
        if (a.Boat is not { } saved || saved.Kind >= Boats.All.Length) return;
        var e = _entities.SpawnBoat((BoatKind)saved.Kind, new Vec3d(a.X, a.Y, a.Z), a.Yaw);
        var ride = e.Boat!;
        ride.Step = System.Math.Clamp(saved.Step, 0, ride.Def.Steps.Length);
        ride.Added = ride.Finished ? 0 : System.Math.Clamp(saved.Added, 0, ride.Def.Steps[ride.Step].Count - 1);
        ride.Flags = (BoatFlags)saved.Flags;
        ride.Fuel = saved.Fuel;
        ride.Pressure = System.Math.Clamp(saved.Pressure, 0, 1);
        foreach (var p in saved.Parts ?? [])
            if (p.Count > 0 && ItemRegistry.Known(p.Id)) ride.Parts.Add(new ItemStack(Stoves.UpgradeItem(p.Id), p.Count));
        foreach (var c in saved.Catch ?? [])
            if (c.Count > 0 && ItemRegistry.Known(c.Id)) ride.Catch.Add(new ItemStack(Stoves.UpgradeItem(c.Id), c.Count, c.Data, c.Extra) { Hue = c.Hue });
        ride.Load = BoatNet.Load(ride.Catch);
        LoadFit(e, saved.Fit); // Content/Animals
        if (ride.Def.Storage == 0) return;
        e.Loot = new BlockContainer(ride.Def);
        LoadHold(e.Loot, a.Loot);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Alle Boote, wie der Server sie kennt.</summary>
    public BoatInfo[] BoatsForTest()
    {
        BoatInfo[] result = [];
        RunOnTick(() => result = [.. _entities.All.Where(e => e.Boat is not null).Select(e => new BoatInfo(e.Id, e.Boat!.Def.Kind, e.Boat.Hull.Position, e.Boat.Hull.Yaw,
            e.Boat.Hull.Speed, e.Boat.Step, e.Boat.Added, e.Boat.Flags, (int[])e.Boat.Riders.Clone(), e.Boat.Still >= BoatRestTicks, e.Boat.Effort))]);
        return result;
    }

    /// <summary>Ein fertiges Boot an eine Stelle setzen (Höhe: Wasserfläche), mit vollem Vorrat und unter Dampf.</summary>
    public int SpawnBoatForTest(BoatKind kind, Vec3d at, double yaw)
    {
        int id = 0;
        RunOnTick(() =>
        {
            var def = Boats.Get(kind);
            var e = _entities.SpawnBoat(kind, at with { Y = (Waters.SurfaceAt(_world, at.X, at.Y, at.Z) ?? at.Y) - def.Draft }, (float)yaw);
            foreach (var step in def.Steps) e.Boat!.Parts.Add(new ItemStack(step.Item, step.Count));
            e.Boat!.Step = def.Steps.Length;
            FirstFit(e);
            if (def.Storage > 0) e.Loot = new BlockContainer(def);
            Supply(e.Boat, 1, 1);
            id = e.Id;
        });
        return id;
    }

    public void AnchorBoatForTest(int id) => RunOnTick(() => { if (_entities.Get(id)?.Boat is { } ride) ride.Flags |= BoatFlags.Anchor; });

    public void RemoveBoatForTest(int id) => RunOnTick(() => { if (_entities.Get(id) is { Boat: not null } e) RemoveBoat(e); });
}

/// <summary>Ein Boot auf dem Server, für Tests und den Probelauf.</summary>
public sealed record BoatInfo(int Id, BoatKind Kind, Vec3d Position, double Yaw, double Speed, int Step, int Added, BoatFlags Flags, int[] Riders, bool Resting, double Effort);
