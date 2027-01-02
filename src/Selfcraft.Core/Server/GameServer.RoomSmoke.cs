using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Rauch in geschlossenen Räumen (<see cref="RoomSmoke"/>), auf dem Raumklima von GameServer.Estate.Climate.cs. Nachgeführt wird er, solange jemand im Raum
/// ist; ein Raum, den der Server neu kennenlernt, ist rauchfrei, und mit der ersten offenen Tür zieht aller Rauch hinaus.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Was im Raum raucht und wodurch der Rauch abzieht. Steht ein Schornstein genau über einem Feuer, nimmt er dessen Rauch ganz mit.</summary>
    private void FindSmokers(ClimateRoom room, HashSet<BlockPos> smoky, ClimateRoom? before)
    {
        (room.Top, room.Levels) = RoomSmoke.LevelsOf(room.Cells);
        room.Smokers = [.. smoky.Where(p => Flues.LowestOver(_world, p) is null)];
        if (before is not { IsRoom: true }) return;
        room.Smoke = System.Math.Min(before.Smoke, room.Cells.Count);
        room.Smoked = before.Smoked;
    }

    /// <summary>Den Rauch im Raum nachführen, höchstens einmal je Takt.</summary>
    private void SmokeRoom(ClimateRoom room)
    {
        if (!room.IsRoom || room.Smoked == _tickCount) return;
        double seconds = room.Smoked < 0 ? 0 : (_tickCount - room.Smoked) * _options.FireSpeed / TicksPerSecond;
        room.Smoked = _tickCount;
        if (room.Open) // eine offene Tür, ein offenes Fenster oder ein Loch im Dach: Der Rauch zieht hinaus
        {
            room.Smoke = 0;
            return;
        }
        double rate = 0;
        foreach (var p in room.Smokers)
        {
            ushort id = _world.GetBlock(p);
            double own = Facings.Base(id) == BlockIds.SteamEngineLit && OnPipedSteam(p) ? 0 : RoomSmoke.Rate(id); // an der Dampfleitung brennt in ihr nichts
            if (own <= 0 && Stoves.Of(id) is { HasFire: true } && EmbersAt(p)) own = RoomSmoke.HearthRate * RoomSmoke.EmberShare;
            if (own <= 0 && Content.HearthIds.IsFirebox(id) && TileEmbersAt(p)) own = RoomSmoke.HearthRate * RoomSmoke.EmberShare;
            if (own > 0 && _containers.TryGetValue(p, out var fire)) own *= RoomSmoke.FuelTimes(fire.BurningFuel);
            rate += own;
        }
        room.Smoke = RoomSmoke.After(room.Smoke, rate, room.Flues.Count, room.Cells.Count, seconds, FacesOf(room).Leaks * DraftAt(room) * Content.EpochWindows.LeakSmoke);
    }

    /// <summary>Einmal je Sekunde: Hängt der Rauch bis vor die Augen des Spielers? Wer schläft, liegt tiefer und wacht hustend auf.</summary>
    private void UpdateSmoke(PlayerSession s)
    {
        bool choked = s.InSmoke;
        (s.InSmoke, s.SmokeBottom) = (false, 0);
        double eye = s.SleepPos is { } bed ? bed.Y + 0.6 : s.Position.Y + PlayerBody.EyeHeight;
        var at = new Vec3d(s.Position.X, eye, s.Position.Z).ToBlockPos();
        if (Rooms.IsWall(_world.GetBlock(at)) || ClimateRoomAt(at) is not { IsRoom: true } room) return;
        SmokeRoom(room);
        if (room.Smoke < RoomSmoke.Least) return;
        s.SmokeBottom = RoomSmoke.Bottom(room.Top, room.Levels, room.Smoke);
        s.InSmoke = eye > s.SmokeBottom;
        if (!s.InSmoke) return;
        if (s.SleepPos is not null) WakePlayer(s, "Rauch! Du wachst hustend auf.");
        s.CoughTimer = choked ? s.CoughTimer - 1 : 1.5;
        if (s.CoughTimer > 0) return;
        s.CoughTimer = 3.5 + _rng.NextDouble() * 2.5;
        EmitSound(Sound.Cough, new Vec3d(s.Position.X, eye, s.Position.Z), 0.8f, 0.94f + (float)_rng.NextDouble() * 0.12f);
    }

    /// <summary>Für Tests und den Probelauf: Blöcke voller Rauch im Raum, Höhe seiner Unterseite, Schornsteine, Feuer ohne eigenen; null ohne Raum.</summary>
    public (double Smoke, double Bottom, int Flues, int Smokers)? RoomSmokeForTest(BlockPos p)
    {
        (double, double, int, int)? result = null;
        RunOnTick(() =>
        {
            if (ClimateRoomAt(p) is not { IsRoom: true } room) return;
            SmokeRoom(room);
            result = (room.Smoke, RoomSmoke.Bottom(room.Top, room.Levels, room.Smoke), room.Flues.Count, room.Smokers.Count);
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: so viele Blöcke Rauch stehen jetzt im Raum.</summary>
    public void SetRoomSmokeForTest(BlockPos p, double smoke) => RunOnTick(() =>
    {
        if (ClimateRoomAt(p) is { IsRoom: true } room) (room.Smoke, room.Smoked) = (smoke, _tickCount);
    });

    /// <summary>Für Tests: Steckt der Kopf im Rauch, und wie viel Atemluft ist noch da?</summary>
    public (bool InSmoke, float Air)? BreathForTest(string name) =>
        _players.Values.FirstOrDefault(p => p.Name == name) is { } s ? (s.InSmoke, s.Vitals.Air) : null;
}
