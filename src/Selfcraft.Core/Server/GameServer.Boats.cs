using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Boote auf dem Server (<see cref="Boats"/>): setzen, bauen, zerlegen, Laderaum und wer darin sitzt. Wer fährt, rechnet sein Boot im Spiel
/// und meldet es; der Server prüft Tempo, Rumpf und Wasser (GameServer.Boats.Drive.cs). Leere Boote rechnet er selbst und lässt sie ruhen,
/// solange sich nichts tut. Aufgerufen wird alles aus GameServer.Modern.cs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So weit neben dem Boot steigt man noch ans Ufer aus.</summary>
    private const double ShoreReach = 2.2;

    // ---------------- Setzen ----------------

    /// <summary>
    /// Rechtsklick mit Floß oder Kiel aufs Wasser; <c>true</c>, wenn hier etwas geschah. Das Spiel meldet dafür den Wasserblock, auf den man zielt.
    /// </summary>
    private bool UseBoats(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!BlockRegistry.IsLiquid(id) || Boats.OfItem(s.Inventory.SelectedStack.Id) is not { } def) return false;
        ushort item = s.Inventory.SelectedStack.Id;
        if (BoatBerth(def, pos, s.Yaw) is not { } berth)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{ItemRegistry.Get(item).Name}: hier ist kein Platz."));
            return true;
        }
        s.Inventory.TakeOne(s.Inventory.Selected);
        SendInventory(s);
        var e = _entities.SpawnBoat(def.Kind, berth.At, (float)berth.Yaw);
        if (def.Storage > 0) e.Loot = new BlockContainer(def);
        EmitSound(Sound.Splash, berth.At);
        return true;
    }

    /// <summary>
    /// Wo ein Boot bei <paramref name="pos"/> frei schwimmt: in Blickrichtung, sonst quer oder schräg, und wenn das Ufer im Weg ist ein Stück
    /// weiter draußen. Null: nirgends.
    /// </summary>
    private (Vec3d At, double Yaw)? BoatBerth(BoatDef def, BlockPos pos, double yaw)
    {
        double ax = -System.Math.Sin(yaw), az = -System.Math.Cos(yaw);
        for (double out_ = 0; out_ <= def.HalfLength + 0.5; out_ += 0.5)
            foreach (double turn in (double[])[0, System.Math.PI / 2, System.Math.PI / 4, -System.Math.PI / 4])
            {
                double x = pos.X + 0.5 + ax * out_, z = pos.Z + 0.5 + az * out_;
                if (Waters.SurfaceAt(_world, x, pos.Y, z, 1, 0) is not { } top) continue;
                var at = new Vec3d(x, top - def.Draft, z);
                if (FreeWater(def, at, yaw + turn)) return (at, yaw + turn);
            }
        return null;
    }

    /// <summary>Schwimmt der Rumpf hier frei: rundherum Wasser in gleicher Höhe, nichts Festes und kein anderes Boot?</summary>
    private bool FreeWater(BoatDef def, Vec3d at, double yaw)
    {
        var hull = new BoatBody(def);
        if (hull.Collides(_world, at, yaw)) return false;
        for (int i = -1; i <= 1; i++)
        for (int k = -2; k <= 2; k++)
        {
            var p = Boats.ToWorld(at, yaw, new Vec3d(i * def.HalfWidth, def.Draft, k * 0.5 * def.HalfLength));
            if (Waters.SurfaceAt(_world, p.X, p.Y, p.Z, 1, 0) is not { } top || System.Math.Abs(top - at.Y - def.Draft) > 0.3) return false;
            foreach (var e in _entities.All)
                if (e is { Removed: false, Boat: { } other } && (e.Body.Position - at).Length < 12 && HullGap(other, p) < 0.1) return false;
        }
        return true;
    }

    /// <summary>Waagerechter Abstand eines Punkts vom Rumpf (0 darin).</summary>
    private static double HullGap(BoatRide ride, Vec3d p)
    {
        var local = Boats.ToBoat(ride.Hull.Position, ride.Hull.Yaw, p);
        double x = System.Math.Max(0, System.Math.Abs(local.X) - ride.Def.HalfWidth), z = System.Math.Max(0, System.Math.Abs(local.Z) - ride.Def.HalfLength);
        return System.Math.Sqrt(x * x + z * z);
    }

    /// <summary>Kommt der Spieler mit der Hand ans Boot?</summary>
    private static bool ReachesBoat(PlayerSession s, BoatRide ride)
    {
        if (System.Math.Abs(ride.Hull.Position.Y + ride.Def.Height / 2 - s.Position.Y - 1) > PlayerAttackReach + 1) return false;
        return HullGap(ride, s.Position) <= PlayerAttackReach + 0.8;
    }

    private bool PlaceBoats(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal) => false;

    private void BoatsPlaced(PlayerSession s, BlockPos pos, ushort id) { }

    private void BoatsRemoved(BlockPos pos, ushort removed) { }

    // ---------------- Bauen, einsteigen, Laderaum ----------------

    /// <summary>Rechtsklick auf ein Boot: Werkstoff anbringen, einsteigen, mit Umschalt den Laderaum öffnen.</summary>
    private void UseBoat(PlayerSession s, ServerEntity e, bool shift)
    {
        if (e.Boat is not { } ride || s.SleepPos is not null || !ReachesBoat(s, ride)) return;
        if (!ride.Finished) AddToBoat(s, e, ride);
        else if (shift) OpenHold(s, e);
        else if (UseOnBoat(s, e, ride)) { }
        else if (s.Boat is null) Board(s, e);
    }

    /// <summary>So viele Stücke aus der Hand anbringen, wie der laufende Schritt noch braucht.</summary>
    private void AddToBoat(PlayerSession s, ServerEntity e, BoatRide ride)
    {
        var step = ride.Def.Steps[ride.Step];
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || !Recipes.Accepts(step.Item, held.Id)) return;
        int n = System.Math.Min(held.Count, step.Count - ride.Added);
        s.Inventory.Take(s.Inventory.Selected, n);
        SendInventory(s);
        int known = ride.Parts.FindIndex(p => p.Id == held.Id);
        if (known >= 0) ride.Parts[known] = ride.Parts[known].WithCount(ride.Parts[known].Count + n);
        else ride.Parts.Add(new ItemStack(held.Id, n));
        ride.Added += n;
        if (ride.Added >= step.Count) (ride.Step, ride.Added) = (ride.Step + 1, 0);
        if (ride.Finished) { FirstFit(e); ShowFit(e); } // Content/Animals
        EmitSound(BoatNoise.Building(held.Id), e.Body.Position);
        SendToKnowing(e.Id, BoatStateOf(e));
    }

    /// <summary>Was in der Hand ist, am fertigen Boot benutzen, von außen oder vom Platz aus: heizen, anzünden, ein Gerät anbauen.</summary>
    private bool UseOnBoat(PlayerSession s, ServerEntity e, BoatRide ride) => UseEngine(s, e, ride) || FitSounder(s, e, ride) || FitThrownGear(s, e, ride) || FitFigurehead(s, e, ride)
        || FitLantern(s, e, ride);

    private void OpenHold(PlayerSession s, ServerEntity e)
    {
        if (e is not { Boat: { Finished: true } ride } || ride.Def.Storage == 0) return;
        e.Loot ??= new BlockContainer(ride.Def);
        OpenLoot(s, e);
    }

    // ---------------- Zerlegen ----------------

    /// <summary>
    /// Linksklick auf ein Boot. Das Floß und einen Kiel ohne Teile hebt man auf wie den Karren; alles andere zerlegt nur eine Säge.
    /// Alle Teile kommen zurück.
    /// </summary>
    private void TakeBoatApart(PlayerSession s, ServerEntity e)
    {
        if (e.Boat is not { } ride || s.Boat == e || !ReachesBoat(s, ride)) return;
        bool sawed = ride.Parts.Count > 0 || ride.Def.Steps.Length > 0 && ride.Step > 0;
        if (sawed && !Boards.IsSaw(s.Inventory.SelectedStack)) return;
        if (ride.Riders.Any(r => r != 0)) { s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Im {ride.Def.Name} sitzt noch jemand.")); return; }
        if (e.Loot is { IsEmpty: false }) { s.Conn.Send(new ChatMsg(ChatKind.Reply, "Der Laderaum ist nicht leer.")); return; }
        if (FitInTheWay(ride) is { } load) { s.Conn.Send(new ChatMsg(ChatKind.Reply, load)); return; } // Content/Animals
        HaulForGood(e, ride);
        s.AttackCooldown = ToolForms.AttackSeconds(ItemRegistry.Tool(s.Inventory.SelectedStack));
        var at = e.Body.Position + new Vec3d(0, ride.Def.Draft + 0.3, 0);
        if (sawed)
        {
            WearSelected(s);
            EmitSound(Sound.BreakWood, at);
        }
        foreach (var part in TakeFit(ride)) GiveOrDrop(s, part, at, send: false); // vor den Teilen: fehlende Bänke gehen von den Brettern ab
        RemoveBoat(e);
        GiveOrDrop(s, new ItemStack(ride.Def.Item, 1), at, send: false);
        foreach (var part in ride.Parts) GiveOrDrop(s, part, at, send: false);
        SendInventory(s);
    }

    /// <summary>Ein Boot aus der Welt nehmen. Wer noch darin sitzt, steigt vorher aus.</summary>
    private void RemoveBoat(ServerEntity e)
    {
        foreach (var p in _players.Values.Where(p => p.Boat == e).ToList()) LeaveBoat(p);
        CloseViewers(e.Id);
        SpillFit(e); // Content/Animals
        _entities.Remove(e);
    }

    // ---------------- Plätze ----------------

    private static BoatStateMsg BoatStateOf(ServerEntity e)
    {
        var ride = e.Boat!;
        return new BoatStateMsg(e.Id, ride.Flags, (byte)ride.Step, (ushort)ride.Added, (float)ride.Power, (float)FuelShare(ride), (float)ride.Load,
            (int[])ride.Riders.Clone()) { Cable = ride.Cable };
    }

    /// <summary>Auf den Fahrerplatz, sonst auf den nächsten freien. Ist alles besetzt, geschieht nichts.</summary>
    private void Board(PlayerSession s, ServerEntity e)
    {
        var ride = e.Boat!;
        int seat = OpenSeat(ride); // GameServer.BoatFit.cs
        if (seat < 0) return;
        if (s.KnownEntities.Add(e.Id)) // beim Beitreten weiß sein Spiel noch nichts von dem Boot
        {
            s.Conn.Send(SpawnMsgOf(e));
            s.Conn.Send(FitOf(e));
        }
        TakeSeat(s, e, seat);
    }

    private void TakeSeat(PlayerSession s, ServerEntity e, int seat)
    {
        var ride = e.Boat!;
        LeaveChair(s);
        if (s.Boat == e) ride.Riders[s.Seat] = 0;
        ride.Riders[seat] = s.Id;
        s.Boat = e;
        s.Seat = seat;
        if (seat == 0)
        {
            ride.Silent = 0;
            ride.Allowance = (BelievedTop(ride) + Waters.FastestCurrent) * AllowanceSeconds;
        }
        ride.Still = 0;
        s.FallStartY = null;
        s.Conn.Send(new BoatSeatMsg(e.Id, (byte)seat));
        SendToKnowing(e.Id, BoatStateOf(e));
        SeatPlayer(s);
    }

    /// <summary>Aussteigen: ans Ufer, wenn eines nahe ist, sonst ins Wasser neben das Boot.</summary>
    private void LeaveBoat(PlayerSession s)
    {
        if (s.Boat is not { } e) return;
        var spot = ShoreBeside(s, e) ?? WaterBeside(s, e);
        QuitSeat(s);
        s.Position = spot;
        s.LastTickPosition = spot;
        s.Conn.Send(new TeleportMsg(spot));
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch));
    }

    /// <summary>Den Platz frei machen, ohne den Spieler zu versetzen (Tod, Teleport, Abmelden).</summary>
    private void QuitSeat(PlayerSession s)
    {
        LeaveChair(s); // GameServer.Furniture.cs
        QuitWagon(s); // GameServer.Wagons.cs
        QuitMount(s); // Content/Riding
        QuitCar(s); // Content/Spans
        QuitBalloon(s); // Content/Travel
        if (s.Boat is not { } e) return;
        var ride = e.Boat!;
        s.Boat = null;
        ride.Riders[s.Seat] = 0;
        ride.Still = 0;
        ride.Effort = 0;
        ride.Rudder = 0;
        s.FallStartY = null;
        CloseLoot(s, e.Id);
        s.Conn.Send(new BoatSeatMsg(0, 0));
        SendToKnowing(e.Id, BoatStateOf(e));
    }

    /// <summary>Der Spieler geht aus der Welt: Ist ein Ufer nahe, steht er beim Wiederkommen dort, sonst sitzt er wieder im Boot (<see cref="ReturnAboard"/>).</summary>
    private void QuitBoatForSave(PlayerSession s)
    {
        if (s.Boat is not { } e) return;
        var shore = ShoreBeside(s, e);
        QuitSeat(s);
        s.Aboard = shore is null;
        if (shore is { } spot) s.Position = spot;
    }

    /// <summary>
    /// Beim Beitreten: Wer beim Abmelden im Boot saß, sitzt wieder darin, solange noch ein Platz frei ist. Ist es weg, steht er am nächsten Ufer,
    /// sonst schwimmt er an der Oberfläche.
    /// </summary>
    private void ReturnAboard(PlayerSession s)
    {
        var near = _entities.All.Where(e => e is { Removed: false, Boat: { Finished: true } ride } && OpenSeat(ride) >= 0 && HullGap(ride, s.Position) < 4)
            .MinBy(e => (e.Body.Position - s.Position).Length);
        if (near is not null) { Board(s, near); return; }
        var feet = s.Position.ToBlockPos();
        for (int dx = -1; dx <= 1; dx++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dy = -1; dy <= 1; dy++) _world.LoadNow(new ChunkPos(feet.Chunk.X + dx, feet.Chunk.Y + dy, feet.Chunk.Z + dz));
        if (Waters.SurfaceAt(_world, s.Position.X, s.Position.Y, s.Position.Z, 3, 3) is not { } top) return;
        s.Position = StandingNear(s.Position, s.Yaw, 0, 6, (_, _) => 0, top) ?? s.Position with { Y = top - SwimDepth };
        s.LastTickPosition = s.Position;
        s.Conn.Send(new TeleportMsg(s.Position));
    }

    /// <summary>Wer neben dem Boot im Wasser landet, hat den Kopf darüber.</summary>
    private const double SwimDepth = 1.1;

    private Vec3d? ShoreBeside(PlayerSession s, ServerEntity e)
    {
        var ride = e.Boat!;
        double top = ride.Hull.Position.Y + ride.Def.Draft;
        int r = (int)System.Math.Ceiling(ride.Def.HalfLength + ShoreReach);
        return StandingNear(s.Position, s.Yaw, PlayerBody.HalfWidth * 0.8, r, (x, z) => HullGap(ride, new Vec3d(x, 0, z)), top, ride.Hull.Position);
    }

    /// <summary>
    /// Fester Boden, auf dem man steht, nahe an <paramref name="from"/>, am liebsten dort, wohin man schaut. <paramref name="gap"/>: Abstand der Stelle
    /// vom Rumpf, er liegt zwischen <paramref name="least"/> und <see cref="ShoreReach"/>. <paramref name="surface"/>: Höhe der Wasserfläche.
    /// </summary>
    private Vec3d? StandingNear(Vec3d from, double yaw, double least, int radius, Func<double, double, double> gap, double surface, Vec3d? middle = null)
    {
        var center = (middle ?? from).ToBlockPos();
        double lx = -System.Math.Sin(yaw), lz = -System.Math.Cos(yaw), best = double.MaxValue;
        Vec3d? spot = null;
        int level = (int)System.Math.Floor(surface);
        for (int dx = -radius; dx <= radius; dx++)
        for (int dz = -radius; dz <= radius; dz++)
        {
            double x = center.X + dx + 0.5, z = center.Z + dz + 0.5, away = gap(x, z);
            if (away < least || away > ShoreReach) continue;
            double wx = x - from.X, wz = z - from.Z, far = System.Math.Sqrt(wx * wx + wz * wz);
            double cost = far - (far > 0.01 ? (wx * lx + wz * lz) / far : 0) * 0.9;
            if (cost >= best) continue;
            for (int y = level + 2; y >= level - 1; y--) // höher als einen Block über dem Wasser steigt niemand aus
            {
                var feet = new Vec3d(x, y, z);
                if (PlayerBody.Collides(_world, feet) || !PlayerBody.Collides(_world, feet with { Y = y - 0.1 })) continue;
                if (Waters.IsWet(_world, feet.ToBlockPos()) || !ClearWay(from, feet)) continue;
                (best, spot) = (cost, feet);
                break;
            }
        }
        return spot;
    }

    /// <summary>Steht keine Wand zwischen den beiden Stellen (in Kopfhöhe)?</summary>
    private bool ClearWay(Vec3d from, Vec3d to)
    {
        Vec3d a = from + new Vec3d(0, 1.2, 0), way = to + new Vec3d(0, 1.2, 0) - a;
        return way.Length < 0.01 || VoxelRaycast.Cast(_world, a, way, way.Length, BlockRegistry.IsSolid) is null;
    }

    /// <summary>Neben dem Boot im Wasser: zur Seite, in die man schaut, sonst zur anderen, sonst vor oder hinter dem Boot; zur Not bleibt man, wo man sitzt.</summary>
    private Vec3d WaterBeside(PlayerSession s, ServerEntity e)
    {
        var (hull, def) = (e.Boat!.Hull, e.Boat.Def);
        double out_ = def.HalfWidth + PlayerBody.HalfWidth + 0.15, seatZ = def.Place(s.Seat).Z;
        double side = System.Math.Sin(hull.Yaw - s.Yaw) >= 0 ? 1 : -1; // Blick nach rechts vom Bug: rechts aussteigen
        foreach (var local in (Vec3d[])
                 [
                     new(side * out_, 0, seatZ), new(-side * out_, 0, seatZ), new(side * out_, 0, 0), new(-side * out_, 0, 0),
                     new(0, 0, def.HalfLength + 0.5), new(0, 0, -def.HalfLength - 0.5),
                 ])
        {
            var p = Boats.ToWorld(hull.Position, hull.Yaw, local);
            double top = Waters.SurfaceAt(_world, p.X, hull.Position.Y + def.Draft, p.Z) ?? hull.Position.Y + def.Draft;
            foreach (double y in (double[])[top - SwimDepth, top - 0.5, top + 0.05])
                if (!PlayerBody.Collides(_world, p with { Y = y })) return p with { Y = y };
        }
        return s.Position;
    }
}
