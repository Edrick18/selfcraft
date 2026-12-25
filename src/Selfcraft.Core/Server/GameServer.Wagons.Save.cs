using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Was ein Fahrzeug der Lorenbahn über seine Lage hinaus ausmacht (animals.json).</summary>
public sealed class SavedWagon
{
    public byte Kind { get; set; }

    /// <summary>Zug (−1: Es steht neben dem Gleis) und Platz darin von hinten; Stelle auf seinem Weg.</summary>
    public int Train { get; set; } = -1;
    public int Order { get; set; }
    public double At { get; set; }
    public bool Backward { get; set; }

    /// <summary>Nur am hintersten Fahrzeug: der Weg (je Gleis X, Y, Z, Kennung, von, nach), wo er beginnt, und das Tempo.</summary>
    public int[]? Path { get; set; }
    public double Start { get; set; }
    public double Speed { get; set; }

    /// <summary>Lok.</summary>
    public int Lever { get; set; }
    public int LastLever { get; set; } = 1;
    public bool Lit { get; set; }
    public double BurnLeft { get; set; }
    public double BurnTotal { get; set; }
    public double Embers { get; set; }
    public double Pressure { get; set; }
    public double Water { get; set; }

    /// <summary>Haltegleise, an denen es zuletzt stand: je X, Y, Z, dazu wie weit und wie viele Umkehrungen das her ist.</summary>
    public List<double[]>? Served { get; set; }
}

public sealed partial class GameServer
{
    private SavedWagon? SaveWagon(ServerEntity e)
    {
        if (e.Wagon is not { } ride) return null;
        var car = ride.Car;
        var saved = new SavedWagon
        {
            Kind = (byte)ride.Def.Kind, Lever = car.Lever, LastLever = ride.LastLever, Lit = ride.Lit, BurnLeft = ride.BurnLeft, BurnTotal = ride.BurnTotal, Embers = ride.Embers,
            Pressure = ride.Pressure, Water = ride.Water,
        };
        if (car.Train is not { } t) return saved;
        saved.Train = t.Cars[0].Id;
        saved.Order = t.Cars.IndexOf(car);
        (saved.At, saved.Backward) = (car.At, car.Backward);
        saved.Served = car.Served.Count == 0 ? null : [.. car.Served.Select(p => (double[])[p.Key.X, p.Key.Y, p.Key.Z, car.Odo - p.Value.Odo, car.Turns - p.Value.Turns])];
        if (saved.Order == 0)
        {
            saved.Path = [.. t.Path.Cells.SelectMany(c => (int[])[c.Pos.X, c.Pos.Y, c.Pos.Z, c.Id, c.From, c.To])];
            (saved.Start, saved.Speed) = (t.Path.Start, t.Speed);
        }
        return saved;
    }

    /// <summary>Alle gespeicherten Fahrzeuge wieder aufstellen, Zug für Zug. Stimmt etwas nicht, steht das Fahrzeug mit seinem Inhalt da, wo es war.</summary>
    private void LoadWagons(IEnumerable<SavedAnimal> saved)
    {
        var trains = new Dictionary<int, List<(ServerEntity E, SavedWagon W)>>();
        foreach (var a in saved)
        {
            var w = a.Wagon ?? new SavedWagon { Kind = (byte)(a.Kind == (byte)Entities.EntityKind.MineLoco ? WagonKind.Loco : WagonKind.Cart) };
            var def = Wagons.Get((WagonKind)w.Kind);
            var e = _entities.SpawnWagon(def, new Vec3d(a.X, a.Y, a.Z), a.Yaw);
            var ride = e.Wagon!;
            e.Loot = new BlockContainer(default, LootKind(def));
            for (int i = 0; i < (a.Loot?.Count ?? 0) && i < e.Loot.Slots.Length; i++)
                if (a.Loot![i].Id != 0 && a.Loot[i].Count > 0 && ItemRegistry.Known(a.Loot[i].Id))
                    e.Loot.Slots[i] = new ItemStack(Stoves.UpgradeItem(a.Loot[i].Id), a.Loot[i].Count, a.Loot[i].Data, a.Loot[i].Extra);
            WeighWagon(e);
            (ride.Lit, ride.BurnLeft, ride.BurnTotal, ride.Embers) = (w.Lit, w.BurnLeft, w.BurnTotal, w.Embers);
            (ride.Pressure, ride.Water) = (System.Math.Clamp(w.Pressure, 0, 1), System.Math.Clamp(w.Water, 0, Wagons.TankLitres));
            (ride.Car.Lever, ride.LastLever) = (System.Math.Sign(w.Lever), w.LastLever < 0 ? -1 : 1);
            foreach (var p in w.Served ?? [])
                if (p is [var x, var y, var z, var odo, var turns]) ride.Car.Served[new BlockPos((int)x, (int)y, (int)z)] = (-odo, (int)-turns);
            if (w.Train < 0) continue;
            if (!trains.TryGetValue(w.Train, out var list)) trains[w.Train] = list = [];
            list.Add((e, w));
        }
        foreach (var list in trains.Values)
        {
            var cars = list.OrderBy(c => c.W.Order).ToList();
            if (PathOf(cars[0].W) is not { } path || cars.Exists(c => !(c.W.At >= path.Start - 0.01 && c.W.At <= path.End + 0.01))) continue; // steht daneben, bis es sich selbst aufs Gleis findet
            Tracks.Restore(path, cars.Select(c => (c.E.Wagon!.Car, c.W.At, c.W.Backward)), System.Math.Clamp(cars[0].W.Speed, 0, Wagons.MaxSpeed));
            foreach (var c in cars) PlaceBody(c.E);
        }
    }

    private static TrackPath? PathOf(SavedWagon w)
    {
        if (w.Path is not { Length: >= 6 } p || p.Length % 6 != 0 || !double.IsFinite(w.Start)) return null;
        var cells = new List<RailCell>();
        for (int i = 0; i < p.Length; i += 6)
        {
            if (!Rails.Is((ushort)p[i + 3]) || p[i + 4] is < Track.End or > 3 || p[i + 5] is < Track.End or > 3) return null;
            cells.Add(new RailCell(new BlockPos(p[i], p[i + 1], p[i + 2]), (ushort)p[i + 3], p[i + 4], p[i + 5]));
        }
        return new TrackPath(cells, w.Start);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Alle Fahrzeuge der Lorenbahn, wie der Server sie kennt.</summary>
    public WagonInfo[] WagonsForTest()
    {
        WagonInfo[] result = [];
        RunOnTick(() => result = [.. _entities.All.Where(e => e.Wagon is not null).Select(e => e.Wagon!).Select(r => new WagonInfo(r.Car.Id, r.Def.Kind, _entities.Get(r.Car.Id)!.Body.Position,
            _entities.Get(r.Car.Id)!.Yaw, r.Pitch, r.Car.Speed, r.Car.Train is { } t ? t.Cars[0].Id : -1, r.Car.Train?.Mood ?? TrainMood.Free, r.Car.Lever, r.Rider, r.Lit, r.Pressure, r.Water,
            r.BurnLeft, [.. _entities.Get(r.Car.Id)!.Loot!.Slots]))]);
        return result;
    }

    /// <summary>Ein Fahrzeug aufs Gleis setzen, die Lok auf Wunsch gleich unter Dampf und mit vollem Tank. 0: kein Platz.</summary>
    public int SpawnWagonForTest(WagonKind kind, BlockPos rail, int facing, bool steam = true, double? at = null)
    {
        int id = 0;
        RunOnTick(() =>
        {
            if (Track.Middle(_world, rail, facing) is not { } spot) return;
            var def = Wagons.Get(kind);
            var e = _entities.SpawnWagon(def, rail.Center, 0);
            if (!Tracks.Place(e.Wagon!.Car, at is { } d ? spot with { At = d } : spot)) { _entities.Remove(e); return; }
            e.Loot = new BlockContainer(default, LootKind(def));
            if (kind == WagonKind.Loco && steam) SteamUp(e, ItemIds.Coal, 32);
            PlaceBody(e);
            id = e.Id;
        });
        return id;
    }

    /// <summary>Ein Fahrzeug samt Inhalt wegnehmen.</summary>
    public void RemoveWagonForTest(int id) => RunOnTick(() => { if (_entities.Get(id) is { Wagon: not null } e) RemoveWagon(e); });

    private static void SteamUp(ServerEntity e, ushort fuel, int count)
    {
        var ride = e.Wagon!;
        e.Loot!.Slots[0] = new ItemStack(fuel, count);
        (ride.Lit, ride.Pressure, ride.Water, ride.BurnLeft, ride.BurnTotal, ride.Embers) = (true, 1, Wagons.TankLitres, 60, 60, Wagons.EmberSeconds);
    }

    /// <summary>Kuppeln wie von Hand; true, wenn danach etwas hängt.</summary>
    public bool CoupleForTest(int id, int end)
    {
        bool done = false;
        RunOnTick(() => done = _entities.Get(id)?.Wagon is { } r && Tracks.Couple(r.Car, end) == CoupleResult.Coupled);
        return done;
    }

    public void SetLeverForTest(int id, int lever) => RunOnTick(() => { if (_entities.Get(id) is { Wagon: { } r } e) SetLever(e, r, lever); });

    public void LoadWagonForTest(int id, params ItemStack[] stacks) => RunOnTick(() =>
    {
        if (_entities.Get(id) is not { Loot: { } loot } e) return;
        for (int i = 0; i < loot.Slots.Length; i++) loot.Slots[i] = i < stacks.Length ? stacks[i] : ItemStack.Empty;
        LootChanged(e);
    });
}

/// <summary>Ein Fahrzeug der Lorenbahn auf dem Server, für Tests und den Probelauf. <paramref name="Train"/>: Kennung des hintersten Fahrzeugs im Zug, −1 neben dem Gleis.</summary>
public sealed record WagonInfo(int Id, WagonKind Kind, Vec3d Position, double Yaw, double Pitch, double Speed, int Train, TrainMood Mood, int Lever, int Rider, bool Lit, double Pressure,
    double Water, double BurnLeft, ItemStack[] Slots);
