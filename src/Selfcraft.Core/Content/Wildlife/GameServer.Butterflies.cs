using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Schmetterlinge (Content/Wildlife): flattern um Blumen und hohes Gras, weichen Spielern aus und lassen sich mit dem Kescher fangen.
// Sie sind keine Tiere mit Werten und werden nicht gespeichert.

public sealed partial class GameServer
{
    /// <summary>Wohin ein Falter gerade will und wie lange er das noch versucht.</summary>
    private readonly Dictionary<int, (Vec3d To, double Left)> _flights = [];

    private double _butterflyWait;

    public void TickButterflies()
    {
        List<ServerEntity>? flying = null;
        foreach (var e in _entities.All)
            if (e.Kind == EntityKind.Butterfly && !e.Removed) (flying ??= []).Add(e);
        foreach (var e in flying ?? []) Flutter(e);
        if ((_butterflyWait -= Dt) > 0) return;
        _butterflyWait = 3;
        foreach (var p in _players.Values.ToList()) SpawnButterflies(p);
    }

    private void SpawnButterflies(PlayerSession p)
    {
        if (p.Dead || _calendar.Daylight <= 0.5) return;
        var at = p.Position;
        if (_entities.CountWhere(e => e.Kind == EntityKind.Butterfly && !e.Removed && HorizontalDistance(e.Body.Position, at) < Butterflies.Vanish) >= Butterflies.PerPlayer) return;
        for (int tries = 0; tries < 12; tries++)
        {
            double angle = _rng.NextDouble() * System.Math.PI * 2, far = Butterflies.SpawnNear + _rng.NextDouble() * (Butterflies.SpawnFar - Butterflies.SpawnNear);
            if (FlowersAt((int)System.Math.Floor(at.X + System.Math.Cos(angle) * far), (int)System.Math.Floor(at.Y), (int)System.Math.Floor(at.Z + System.Math.Sin(angle) * far)) is not { } spot) continue;
            var w = WeatherAt(spot.X, spot.Y, spot.Z);
            if (Butterflies.Pick(_climate.MeanTemperature(spot.X, spot.Z), _world.Generator.Rain(spot.X, spot.Z, spot.Y - 1) / 255.0, _world.Generator.Forest01(spot.X, spot.Z), spot.Y,
                    AirTemperature(spot.X, spot.Y, spot.Z), _calendar.Daylight, w.Precipitation, _rng.NextDouble()) is not { } species) return;
            _entities.SpawnButterfly(new Vec3d(spot.X + 0.5, spot.Y + 0.6, spot.Z + 0.5), (float)(_rng.NextDouble() * System.Math.PI * 2), (byte)species);
            return;
        }
    }

    /// <summary>Der oberste Blumen- oder Grasblock dieser Säule unter freiem Himmel, nah an der Höhe <paramref name="y"/>; null, wenn keiner.</summary>
    private BlockPos? FlowersAt(int x, int y, int z)
    {
        for (int dy = 8; dy >= -10; dy--)
        {
            int at = y + dy;
            if (!_world.IsLoaded(x, at, z)) continue;
            ushort block = _world.GetBlock(x, at, z);
            if (Butterflies.Feeds(block)) return Weather.UnderSky(_world, x, at, z) ? new BlockPos(x, at, z) : null;
            if (BlockRegistry.IsSolid(block)) return null;
        }
        return null;
    }

    private void Flutter(ServerEntity e)
    {
        var pos = e.Body.Position;
        var species = Butterflies.All[System.Math.Min((int)e.Breed, Butterflies.All.Length - 1)];
        PlayerSession? near = null;
        double nearest = double.MaxValue;
        foreach (var p in _players.Values)
        {
            double d = HorizontalDistance(p.Position, pos);
            if (d < nearest) (nearest, near) = (d, p);
        }
        e.Age += Dt;
        var cell = pos.ToBlockPos();
        bool resting = !_world.IsLoaded(cell.X, cell.Y, cell.Z) || e.Age > 30 && nearest > Butterflies.SpawnNear
            && !Butterflies.Awake(species, AirTemperature(cell.X, cell.Y, cell.Z), _calendar.Daylight, WeatherAt(cell.X, cell.Y, cell.Z).Precipitation);
        if (near is null || nearest > Butterflies.Vanish || resting || e.Age > 600)
        {
            RemoveButterfly(e);
            return;
        }
        bool scared = !Spectating(near) && nearest < (near.Sneaking ? Butterflies.ShySneaking : Butterflies.Shy) && System.Math.Abs(near.Position.Y + 1 - pos.Y) < 2.5;
        if (!_flights.TryGetValue(e.Id, out var flight) || flight.Left <= 0 || (flight.To - pos).Length < 0.2 || scared && flight.Left < 0.6)
        {
            double angle = scared ? System.Math.Atan2(pos.Z - near.Position.Z, pos.X - near.Position.X) + (_rng.NextDouble() - 0.5) : _rng.NextDouble() * System.Math.PI * 2;
            double far = scared ? 3 : 0.6 + _rng.NextDouble() * 1.8;
            var to = new Vec3d(pos.X + System.Math.Cos(angle) * far, 0, pos.Z + System.Math.Sin(angle) * far);
            flight = (to with { Y = FlightHeight(to.X, pos.Y, to.Z) + (scared ? 0.8 : 0) }, scared ? 1.2 : 1 + _rng.NextDouble() * 2);
        }
        var way = flight.To - pos;
        double length = way.Length, step = (scared ? Butterflies.FleeSpeed : Butterflies.Speed) * Dt;
        // Flattern: der Weg wippt, jeder Falter in seinem Takt
        var next = length < 0.01 ? pos : pos + way * (System.Math.Min(step, length) / length);
        next = next with { Y = next.Y + System.Math.Sin((e.Age + e.Id) * 9) * 0.012 };
        var into = next.ToBlockPos();
        ushort block = _world.GetBlock(into);
        if (BlockRegistry.IsSolid(block) || BlockRegistry.IsLiquid(block))
        {
            _flights[e.Id] = (pos with { Y = pos.Y + 0.6 }, 0.6);
            return;
        }
        if (way.X * way.X + way.Z * way.Z > 0.01) e.Yaw = (float)System.Math.Atan2(-way.X, -way.Z);
        e.Body.Position = next;
        _flights[e.Id] = (flight.To, flight.Left - Dt);
    }

    /// <summary>Flughöhe über dem, was unter dem Ziel liegt: knapp über den Blumen, selten höher.</summary>
    private double FlightHeight(double x, double y, double z)
    {
        int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z);
        for (int by = (int)System.Math.Floor(y); by > y - 6; by--)
        {
            ushort below = _world.GetBlock(bx, by - 1, bz);
            if (BlockRegistry.IsSolid(below) || BlockRegistry.IsLiquid(below)) return by + 0.35 + _rng.NextDouble() * 1.2;
        }
        return y;
    }

    private void RemoveButterfly(ServerEntity e)
    {
        _entities.Remove(e);
        _flights.Remove(e.Id);
    }

    /// <summary>Ein Schlag nach einem Falter: Nur mit dem Kescher in der Hand bleibt er darin, sonst flattert er davon.</summary>
    private void CatchButterfly(PlayerSession s, ServerEntity e)
    {
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        if (s.Inventory.SelectedStack.Id != ItemIds.ButterflyNet || (e.Body.Position - eye).Length > Butterflies.NetReach + Melee.Slack) return;
        if (!Melee.Sees(_world, eye, Hunting.Direction(s.Yaw, s.Pitch), e.Body.Position, Butterflies.HalfWidth, Butterflies.Height)) return;
        s.AttackCooldown = Butterflies.NetPause - AttackSlack;
        var at = e.Body.Position;
        ushort caught = Butterflies.ItemOf(System.Math.Min((int)e.Breed, Butterflies.All.Length - 1));
        RemoveButterfly(e);
        EmitSound(Audio.Sound.PlaceCloth, at);
        WearSelected(s);
        GiveOrDrop(s, caught, 1, at);
    }

    /// <summary>Für Tests und Probeläufe: setzt einen Falter an die Stelle.</summary>
    public int SpawnButterflyForTest(Vec3d at, int species)
    {
        int id = 0;
        RunOnTick(() => id = _entities.SpawnButterfly(at, 0, (byte)species).Id);
        return id;
    }
}
