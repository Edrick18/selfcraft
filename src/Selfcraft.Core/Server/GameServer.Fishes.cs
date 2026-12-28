using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Fische auf dem Server (<see cref="Fishes"/>): Sie erscheinen außer Sicht in Gewässern, die zu ihnen passen (<see cref="FishHabitat"/>),
/// schwimmen in Schwärmen umher, fliehen und verenden auf dem Trockenen. Wie wilde Tiere werden sie nicht gespeichert. Aufgerufen wird alles
/// aus GameServer.Modern.cs; das Schwimmen steht in GameServer.Fishes.Swim.cs. Alle Zahlen vorläufig.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Fische leben höchstens um einen Spieler (zählen nicht zu <see cref="AnimalsPerPlayer"/>).</summary>
    public const int FishPerPlayer = 76;

    /// <summary>So weit um einen Spieler werden sie gezählt; weiter als <see cref="FishDespawn"/> von allen verschwinden sie.</summary>
    private const double FishCountRange = 56, FishDespawn = 68;

    /// <summary>Ring um den Spieler, in dem sie erscheinen; näher als <see cref="FishUnseen"/> nur hinter seinem Rücken.</summary>
    private const double FishSpawnNear = 10, FishSpawnFar = 46, FishUnseen = 24;

    /// <summary>
    /// So viele von ihnen gehören in die Nähe (<see cref="FishCloseBy"/> Blöcke, etwas mehr als die Sicht unter Wasser): Solange dort weniger schwimmen,
    /// kommen die nächsten Schwärme dort, und so viele Plätze bleiben dafür frei. Der Rest zieht weiter draußen.
    /// </summary>
    private const double FishCloseBy = 24;
    private const int FishClose = 40;

    /// <summary>Versuche je Spieler und Sekunde, und so viele Schwärme kommen dabei höchstens.</summary>
    private const int FishTries = 6, FishShoalsAtOnce = 2;

    /// <summary>So weit über und unter dem Spieler wird Wasser gesucht, das die Welterzeugung nicht kennt (Teiche, Höhlenseen).</summary>
    private const int FishLookUp = 12, FishLookDown = 24;

    /// <summary>So viel seltener beißen Elritzen in Tümpeln und flachen Bächen: Dort war und bleibt kaum etwas zu angeln.</summary>
    private const double PuddleBite = 0.05;

    /// <summary>In diesem Umkreis zählen Fische als Nachbarn im selben Gewässer (<see cref="FishHabitat.Capacity"/>).</summary>
    private const double FishCrowd = 12;

    /// <summary>So nahe erschreckt ein Block, der verschwindet, und einer, der gesetzt wird.</summary>
    private const double FishBreakScare = 5, FishPlaceScare = 2.5;

    /// <summary>Annahme eines Köders, der genau passt, bei einem Fisch, der gleichmäßig gern beißt; gefragt wird er höchstens jede Sekunde.</summary>
    private const double FishTakes = 0.35;

    /// <summary>Anteil dieser Annahme bei Ködern, die die Art nicht mag, und beim blanken Haken.</summary>
    private const double FishDislikes = 0.25, FishBareHook = 0.05;

    /// <summary>So nahe an den Köder muss der Weg frei sein (dazu die halbe Länge): Das Maul reicht den Rest.</summary>
    private const double FishBaitGap = 0.35;

    private readonly List<ServerEntity> _fishes = [];
    private int _nextShoal = 1;

    /// <summary>Takte der Fische; eigener Zähler, damit Tests sie allein laufen lassen können.</summary>
    private long _fishClock;

    /// <summary>
    /// Ein ganzer Fisch auf dem Brotbrett: Man legt ihn darauf ab und nimmt ihn mit leerer Hand wieder, mit dem Messer wird er zerlegt. Falsch, wenn
    /// weder auf dem Brett noch in der Hand ein Fisch ist.
    /// </summary>
    private bool UseFishBoard(PlayerSession s, BlockContainer c, ItemStack held)
    {
        var fish = c.Slots[Pies.BaseSlot];
        if (fish.IsEmpty)
        {
            if (Fishes.OfItem(held.Id) is null) return false;
            PutOnBoard(s, c, Pies.BaseSlot, held);
            return true;
        }
        if (Fishes.OfItem(fish.Id) is null) return false;
        if (ItemRegistry.Tool(held.Id)?.Kind != ToolKind.Knife) return Reply(s, BoardHint);
        c.Slots[Pies.BaseSlot] = ItemStack.Empty;
        GiveOrDrop(s, FishItems.Cut(fish), s.Position, send: false);
        GiveOrDrop(s, FishItems.Leftover(fish), s.Position, send: false);
        WearSelected(s);
        SendInventory(s);
        return true;
    }

    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah.</summary>
    private bool UseFishes(PlayerSession s, BlockPos pos, ushort id, bool sneak) => false;

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceFishes(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal) => false;

    private void FishesPlaced(PlayerSession s, BlockPos pos, ushort id) { }

    private void FishesRemoved(BlockPos pos, ushort removed) { }

    /// <summary>In jedem Takt.</summary>
    private void TickFishes()
    {
        long from = System.Diagnostics.Stopwatch.GetTimestamp();
        _fishClock++;
        CollectFishes();
        if (_fishClock % TicksPerSecond == TicksPerSecond / 2)
        {
            DespawnFishes();
            if (_options.SpawnCreatures) SpawnFishes();
        }
        if (_fishes.Count > 0) SwimFishes();
        TimeFishes(from);
    }

    /// <summary>Alle Fische, auch die, die andere Teile des Servers erscheinen ließen.</summary>
    private void CollectFishes()
    {
        _fishes.Clear();
        foreach (var e in _entities.All)
            if (e.Fish is not null && !e.Removed) _fishes.Add(e);
    }

    // ---------------- Erscheinen und Verschwinden ----------------

    private void DespawnFishes()
    {
        for (int i = _fishes.Count - 1; i >= 0; i--)
        {
            var e = _fishes[i];
            if (e.Fish!.LuredBy is not null) continue;
            var p = e.Body.Position.ToBlockPos();
            bool near = false;
            foreach (var s in _players.Values)
                if (HorizontalDistance(s.Position, e.Body.Position) < FishDespawn) { near = true; break; }
            if (near && e.Body.Position.Y > 0 && _world.IsLoaded(p.X, p.Y, p.Z)) continue;
            _entities.Remove(e);
            _fishes.RemoveAt(i);
        }
    }

    private void SpawnFishes()
    {
        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            int count = 0, close = 0;
            foreach (var e in _fishes)
            {
                double far = HorizontalDistance(s.Position, e.Body.Position);
                if (far <= FishCountRange) count++;
                if (far <= FishCloseBy) close++;
            }
            for (int i = 0, shoals = 0; i < FishTries && shoals < FishShoalsAtOnce && count < FishPerPlayer; i++)
            {
                int missing = System.Math.Max(0, FishClose - close);
                bool here = missing > 0 && i % 3 != 2;
                // draußen bleibt so viel Platz frei, wie in der Nähe noch fehlt
                var (most, there) = here ? (System.Math.Min(FishClose, close + FishPerPlayer - count), close) : (FishPerPlayer - missing, count);
                if (there >= most || TrySpawnShoal(s, most, there, here ? FishSpawnNear : FishCloseBy, here ? FishCloseBy : FishSpawnFar) is not (> 0 and var came)) continue;
                count += came;
                if (here) close += came;
                shoals++;
            }
        }
    }

    /// <summary>
    /// Ein Versuch an einer zufälligen Stelle im Ring um den Spieler; gibt zurück, wie viele Fische erschienen sind. Von <paramref name="most"/> sind
    /// <paramref name="there"/> schon da; wo gefischt wurde, bleibt es im selben Maß leerer.
    /// </summary>
    private int TrySpawnShoal(PlayerSession s, int most, int there, double near, double reach)
    {
        double angle = _rng.NextDouble() * System.Math.Tau;
        double dist = near + _rng.NextDouble() * (reach - near);
        int x = (int)System.Math.Floor(s.Position.X + System.Math.Cos(angle) * dist);
        int z = (int)System.Math.Floor(s.Position.Z + System.Math.Sin(angle) * dist);
        if (FishWaterNear(s, x, z) is not { } y || !UnseenByAll(new Vec3d(x + 0.5, y + 0.5, z + 0.5))) return 0;

        int area = FishHabitat.Area(_world, x, y, z, FishHabitat.RoomArea);
        double stock = _fishStock.At(x, z, _calendar.TotalDays);
        int depth = FishHabitat.DepthBelow(_world, x, y, z);
        var water = FishHabitat.WaterAt(_world.Generator, _world, x, y, z);
        double temperature = _climate.MeanTemperature(x, z);
        bool puddle = area < FishHabitat.SmallestArea;
        if (puddle)
        {
            // Zu flach für alles andere: Elritzen, aber nur in gewachsenen Tümpeln und Bächen, nicht im Wassergraben und nicht am Ufer eines Sees voller Fische
            var minnow = Fishes.Get(FishKind.Minnow);
            if (there * 3 > most || !_world.Generator.GroundAt(x, z).Flooded || (minnow.Water & water) == 0 || temperature < minnow.MinTemp || temperature > minnow.MaxTemp) return 0;
            area = FishHabitat.Area(_world, x, y, z, FishHabitat.WideWater, shallow: true);
            if (water == FishWater.Lake && area >= FishHabitat.WideWater) return 0;
        }
        int room = (int)System.Math.Round((puddle ? FishHabitat.MinnowRoom(area) : FishHabitat.Capacity(area)) * stock);
        if (room == 0) return 0;
        foreach (var e in _fishes)
            if ((e.Body.Position - new Vec3d(x + 0.5, y, z + 0.5)).Length < FishCrowd) room--;
        room = System.Math.Min(room, (int)System.Math.Round(most * stock) - there);
        if (room <= 0) return 0;

        if (puddle) return SpawnShoal(Fishes.Get(FishKind.Minnow), new Vec3d(x + 0.5, y, z + 0.5), depth, System.Math.Min(room, 4 + _rng.Next(6)), puddle: true);
        if (FishHabitat.Pick(water, temperature, depth, area, _rng.NextDouble()) is not { } def) return 0;
        int count = System.Math.Min(room, def.Shoal <= 1 ? 1 : System.Math.Max(1, (int)System.Math.Round(def.Shoal * (0.6 + _rng.NextDouble() * 0.8))));
        if (FishWays.KeepsHome(def.Kind))
        {
            if (SpawnAtAnemone(def, new BlockPos(x, y - depth + 1, z), System.Math.Min(count, 3)) is > 0 and var came) return came;
            def = Fishes.Get(FishKind.Butterflyfish); // hier wächst keine Anemone
            count = System.Math.Min(room, def.Shoal);
        }
        return SpawnShoal(def, new Vec3d(x + 0.5, y, z + 0.5), depth, count);
    }

    /// <summary>
    /// Der oberste Wasserblock dieser Säule: zuerst dort, wo die Welterzeugung Wasser hat (auch unter Eis), sonst nahe der Höhe des Spielers.
    /// Wer unter Tage ist, bekommt nur Fische in der Höhle.
    /// </summary>
    private int? FishWaterNear(PlayerSession s, int x, int z)
    {
        var ground = _world.Generator.GroundAt(x, z);
        int feet = (int)System.Math.Floor(s.Position.Y);
        if (ground.Flooded && System.Math.Abs(ground.Water - feet) <= FishCountRange
            && FishHabitat.SurfaceBlock(_world, x, ground.Water, z, 0, 2) is { } natural) return natural;
        return FishHabitat.SurfaceBlock(_world, x, feet, z, FishLookUp, FishLookDown);
    }

    /// <summary>Sieht gerade niemand diese Stelle? Weit weg oder hinter dem Rücken aller Spieler, die näher sind.</summary>
    private bool UnseenByAll(Vec3d at, double unseen = FishUnseen)
    {
        foreach (var s in _players.Values)
        {
            var way = at - s.Position;
            double far = way.Length;
            if (far >= unseen) continue;
            if (far < FishSpawnNear * 0.8) return false;
            // vorn ist −Z bei Drehung 0
            double ahead = -System.Math.Sin(s.Yaw) * way.X - System.Math.Cos(s.Yaw) * way.Z;
            if (ahead > -0.35 * far) return false;
        }
        return true;
    }

    /// <summary>Hat er die Augen unter Wasser?</summary>
    private bool IsDiving(PlayerSession s) => Waters.Contains(_world, s.Position + new Vec3d(0, Physics.PlayerBody.EyeHeight, 0));

    /// <summary>
    /// Lässt einen Schwarm um diese Säule erscheinen; <paramref name="surface"/> ist die Unterseite des obersten Wasserblocks. Wer keinen freien
    /// Platz findet, kommt nicht.
    /// </summary>
    private int SpawnShoal(FishDef def, Vec3d surface, int depth, int count, bool puddle = false)
    {
        double size = FishSize();
        int shoal = count > 1 ? _nextShoal++ : 0, came = 0;
        double cruise = FishCruise(def, (int)System.Math.Floor(surface.X), (int)System.Math.Floor(surface.Y), (int)System.Math.Floor(surface.Z));
        for (int i = 0; i < count; i++)
        {
            double own = System.Math.Clamp(size + (_rng.NextDouble() - 0.5) * 0.2, SmallestFish, BiggestFish);
            var (half, high) = FishHabitat.Extent(def, own);
            for (int k = 0; k < 8; k++)
            {
                double spread = i == 0 ? 0.3 : 1.2 + def.Length;
                double below = (cruise > 0 ? System.Math.Min(cruise, depth * CruiseShare) : FishHabitat.Depth(def.Kind) * (depth - 0.4)) + (_rng.NextDouble() - 0.5) * 0.6;
                var at = surface + new Vec3d((_rng.NextDouble() - 0.5) * 2 * spread,
                    0.85 - System.Math.Clamp(below, high + 0.05, depth - high - FishWays.AboveGround(def.Kind)), (_rng.NextDouble() - 0.5) * 2 * spread);
                if (!FishHabitat.Fits(_world, at, half, high)) continue;
                var mind = AddFish(def, at, own, shoal).Fish!.Mind;
                (mind.Cruise, mind.Puddle) = (cruise, puddle);
                came++;
                break;
            }
        }
        return came;
    }

    private ServerEntity AddFish(FishDef def, Vec3d at, double size, int shoal)
    {
        var e = _entities.SpawnFish(def.Kind, at, (float)(_rng.NextDouble() * System.Math.Tau - System.Math.PI), size);
        e.Fish!.Shoal = shoal;
        double wide = 0.35 + def.Length;
        e.Fish.Mind.Place = new Vec3d((_rng.NextDouble() - 0.5) * 2 * wide, (_rng.NextDouble() - 0.8) * wide * 0.6, (_rng.NextDouble() - 0.5) * 2 * wide);
        _fishes.Add(e);
        return e;
    }

    private const double SmallestFish = 0.7, BiggestFish = 1.5;

    /// <summary>Größe eines Fischs: meist um 1, selten kapital.</summary>
    private double FishSize()
    {
        double size = 0.75 + (_rng.NextDouble() + _rng.NextDouble()) * 0.25;
        return _rng.NextDouble() < 0.08 ? size + 0.25 : size;
    }

    // ---------------- Schnittstelle zur Angel ----------------

    /// <summary>
    /// Ein freier Fisch in der Nähe, der diesen Köder jetzt annimmt und ihn erreichen kann, sonst null. Jeder Fisch überlegt es sich höchstens
    /// einmal je Sekunde: Die Angel darf in jedem Takt fragen, ohne dass öfter gebissen wird. Wer angenommen hat, ist noch frei; belegt wird er
    /// mit <see cref="FishState.LuredBy"/>.
    /// </summary>
    private ServerEntity? FishFor(Vec3d bait, double range, BaitKind kind)
    {
        ServerEntity? taker = null;
        double best = double.MaxValue, share = -1;
        foreach (var e in _fishes)
        {
            if (e.Removed || e.Fish is not { LuredBy: null, Mood: FishMood.Roam } f || f.Mind.Dry > 0 || _fishClock < f.Mind.NextLook) continue;
            double dist = (e.Body.Position - bait).Length;
            if (dist > range) continue;
            f.Mind.NextLook = _fishClock + TicksPerSecond;
            if (share < 0) share = FishShare(bait, range);
            if (dist >= best || _rng.NextDouble() >= FishAppetite(f.Def, kind) * share * (f.Mind.Puddle ? PuddleBite : 1)) continue;
            var (half, high) = FishHabitat.Extent(f.Def, f.Size);
            if (dist - FishHabitat.Reach(_world, e.Body.Position, bait, half, high) > half + FishBaitGap) continue;
            (taker, best) = (e, dist);
        }
        return taker;
    }

    /// <summary>
    /// Der Anteil der Fische um diesen Köder, die gerade fressen wollen (<see cref="FishHabitat.Hungry"/>): 1, solange wenige da sind; wo gefischt wurde,
    /// sinkt er mit dem Bestand.
    /// </summary>
    private double FishShare(Vec3d bait, double range)
    {
        int there = 0;
        foreach (var e in _fishes)
            if (!e.Removed && e.Fish is { Mood: FishMood.Roam, Mind.Dry: <= 0 } && (e.Body.Position - bait).Length <= range) there++;
        if (there <= 1) return 1;
        var p = bait.ToBlockPos();
        var cell = (p.X >> 3, p.Y >> 3, p.Z >> 3);
        if (!_baitWaters.TryGetValue(cell, out var water))
        {
            if (_baitWaters.Count > 256) _baitWaters.Clear();
            int top = p.Y;
            for (int i = 0; i < 40 && BlockRegistry.IsLiquid(_world.GetBlock(p.X, top + 1, p.Z)); i++) top++;
            _baitWaters[cell] = water = FishHabitat.WaterAt(_world.Generator, _world, p.X, top, p.Z);
        }
        return System.Math.Min(1, FishHabitat.Hungry(water, range) * _fishStock.At(bait.X, bait.Z, _calendar.TotalDays) / there);
    }

    /// <summary>Gewässerart je Würfel von acht Blöcken, in dem schon ein Köder lag: Sie zu bestimmen kostet, und die Angel fragt oft.</summary>
    private readonly Dictionary<(int, int, int), FishWater> _baitWaters = [];

    /// <summary>Wie wahrscheinlich ein Fisch den Köder annimmt, wenn er ihn sieht (0 bis 1), nach Vorliebe und Tageszeit.</summary>
    private double FishAppetite(FishDef def, BaitKind kind)
    {
        double taste = kind == BaitKind.None ? FishBareHook : !Angling.Likes(def, kind) ? FishDislikes : Angling.IsStink(kind) ? Angling.StinkPull : 1;
        return FishTakes * taste * FishHabitat.Bites(def, _calendar.HourOfDay);
    }

    /// <summary>Gibt einen Fisch wieder frei, den die Angel beschäftigt hat. Erschreckt flieht er, vom Angler weg, wenn der noch da ist.</summary>
    private void ReleaseFish(ServerEntity fish, bool scared)
    {
        if (fish.Fish is not { } f) return;
        var from = f.LuredBy is { } id && _players.TryGetValue(id, out var s) ? s.Position : fish.Body.Position + FishAhead(fish);
        f.LuredBy = null;
        f.Mood = FishMood.Roam;
        f.Mind.GoalTime = 0;
        f.Mind.NextLook = _fishClock + 5 * TicksPerSecond;
        if (scared && !fish.Removed) ScareFish(fish, from);
    }

    /// <summary>
    /// Nimmt den Fisch aus der Welt und gibt ihn als Gegenstand zurück. Die Größe steht als Klasse in <see cref="ItemStack.Extra"/>
    /// (<see cref="FishItems.SizeClass"/>), denn <see cref="ItemStack.Data"/> gehört dem Verderb.
    /// </summary>
    private ItemStack CatchFish(ServerEntity fish)
    {
        if (fish.Fish is not { } f || fish.Removed) return default;
        _entities.Remove(fish);
        FishedOut(fish.Body.Position, BoatNet.Weight(f.Def, f.Size));
        return FishItems.Caught(f.Def, f.Size);
    }
}
