using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Weitere Anlagen unter der Erde (Paket Explore), jede mit bis zu drei Ebenen, Treppen, Gängen von ein bis drei Blöcken Breite und blinden Abzweigen: alte Bergwerke mit
/// Stempeln, Gleisen und Abbaukammern, Katakomben mit Grabnischen und Keller, deren unterste Ebene unter Wasser steht. Sie liegen im Raster der gemauerten Anlagen, weichen
/// ihnen und den Gewölben aus und haben immer einen Eingang. Eingerichtet werden sie in TerrainGenerator.Works.Rooms.cs, die Reste oben stehen in
/// TerrainGenerator.Works.Surface.cs.
/// </summary>
public sealed partial class TerrainGenerator
{
    public const double WorksChance = 0.7;

    /// <summary>Halbe Kantenlänge, Abstand vom Zellenrand, so tief unter dem niedrigsten Boden liegt die oberste Ebene mindestens, und so weit (Zellen) nennt eine Schatzkarte sie.</summary>
    private const int WorksHalf = 35, WorksMargin = 48, WorksDepth = 14, WorksRings = 3, WorksTries = 6;

    /// <summary>Abstand der Räume, Höhe einer Ebene, Zahl der Ebenen und der niedrigste Boden der untersten.</summary>
    private const int HallPitch = 14, LevelDrop = 4, Levels = 3, WorksLowest = 10;

    private const int WorksSalt = 0x47A0;

    private readonly ConcurrentDictionary<(int, int), Lazy<ExploreSite?>> _exploreWorks = new();

    /// <summary>Bergwerk, Katakomben oder Keller dieser Zelle (<see cref="SiteCell"/>) oder null.</summary>
    public ExploreSite? WorksOfCell(int cx, int cz) => _exploreWorks.GetOrAdd((cx, cz), c => new Lazy<ExploreSite?>(() => ComputeWorks(c.Item1, c.Item2))).Value;

    /// <summary>Ein Raum im Bau: Platz im Raster, Mitte, halbe Maße, Höhe und Ebene (0 oben).</summary>
    private sealed class WorkHall
    {
        public int I, J, X, Z, HX = 3, HZ = 3, High = 4, Level, Y;
        public SiteRoomKind Kind;
        /// <summary>Hier liegt die beste Beute der Anlage.</summary>
        public bool Rich;
        public readonly List<Passage> Links = [];
        /// <summary>Bodenzellen, die frei bleiben: von jeder Öffnung bis zur Mitte.</summary>
        public readonly HashSet<(int X, int Z)> Lanes = [];
        /// <summary>Was schon belegt ist, auch wo ein großes Stück nur hineinragt.</summary>
        public readonly HashSet<(int X, int Y, int Z)> Taken = [];

        public bool Inside(int x, int z) => System.Math.Abs(x - X) <= HX && System.Math.Abs(z - Z) <= HZ;
    }

    /// <summary>Ein Gang zwischen zwei Räumen; <see cref="A"/> liegt weiter westlich oder nördlich. Quer reicht er von <see cref="Lo"/> bis <see cref="Hi"/> um die Mitte.</summary>
    private sealed record Passage(WorkHall A, WorkHall B, int Width)
    {
        public bool AlongX => A.J == B.J;
        public int Lo => -(Width - 1) / 2;
        public int Hi => Width / 2;
        public bool Flat => A.Level == B.Level;
        public int From => (AlongX ? A.X + A.HX : A.Z + A.HZ) + 1;
        public int To => (AlongX ? B.X - B.HX : B.Z - B.HZ) - 1;
        public int Length => To - From + 1;

        /// <summary>Weltstelle des Gangs: <paramref name="t"/> Blöcke hinter dem ersten Raum, <paramref name="side"/> quer.</summary>
        public (int X, int Z) At(int t, int side) => AlongX ? (From + t, A.Z + side) : (A.X + side, From + t);

        public WorkHall Other(WorkHall h) => h == A ? B : A;
    }

    /// <summary>Ein blinder Abzweig: erste Zelle vor dem Raum, Richtung, Länge und Breite (quer von 0 an).</summary>
    private sealed record Blind(WorkHall From, int X, int Z, int DX, int DZ, int Length, int Width)
    {
        public (int X, int Z) At(int t, int side) => (X + DX * t + (DX == 0 ? side : 0), Z + DZ * t + (DZ == 0 ? side : 0));
    }

    /// <summary>Alles, was die Einrichtung über eine Anlage im Bau weiß.</summary>
    private sealed class Works
    {
        public required SiteStyle Style;
        public required SiteBuilder B;
        public required Random Rng;
        public required Epoch Epoch;
        public required List<WorkHall> Halls;
        public required List<Passage> Passages;
        public readonly List<Blind> Blinds = [];
        /// <summary>Gestein der Mauern (Stelle in <see cref="Masonry.Rocks"/>) und Holz der Stempel.</summary>
        public int Rock;
        public ushort Timber;
    }

    // ---------------- Wo ----------------

    private static readonly SiteStyle[] StyleShares = [SiteStyle.Mine, SiteStyle.Mine, SiteStyle.Catacombs, SiteStyle.Cellar, SiteStyle.Mine, SiteStyle.Catacombs, SiteStyle.Cellar];

    /// <summary>Wo die Anlage dieser Zelle im <paramref name="attempt"/>-ten Versuch läge (Höhe der obersten Ebene), oder null.</summary>
    private (int X, int Floor, int Z)? FindWorksSpot(int cx, int cz, int attempt)
    {
        double Unit(int salt) => Hashing.Unit(Seed + WorksSalt, cx, salt, cz);
        if (Unit(0) >= WorksChance) return null;
        const int room = SiteCell - 2 * (WorksMargin + WorksHalf);
        int x = cx * SiteCell + WorksMargin + WorksHalf + (int)(Unit(10 + attempt) * room), z = cz * SiteCell + WorksMargin + WorksHalf + (int)(Unit(30 + attempt) * room);
        if (!InWorld(x - WorksHalf, z - WorksHalf) || !InWorld(x + WorksHalf, z + WorksHalf) || NearStart(x, z, WorksHalf + 48)) return null;
        const int apart = WorksHalf + SiteHalf + 4;
        if (FindSpot(cx, cz, out _) is { } site && System.Math.Abs(site.X - x) <= apart && System.Math.Abs(site.Z - z) <= apart) return null;
        int low = int.MaxValue; // enger als bei den gemauerten: die Anlage ist breiter, ein Tal dazwischen bliebe sonst unbemerkt
        for (int j = -4; j <= 4; j++)
        for (int i = -4; i <= 4; i++) low = System.Math.Min(low, GroundAt(x + i * WorksHalf / 4, z + j * WorksHalf / 4).Height);
        int floor = low - WorksDepth - (int)(Unit(50 + attempt) * 8);
        // tief gegründete Bauwerke (Brückenpfeiler, Aquädukte, Brunnen) dürfen nicht in die Räume reichen
        if (floor - (Levels - 1) * LevelDrop < WorksLowest || BuildingsIn(x - WorksHalf, z - WorksHalf, x + WorksHalf, z + WorksHalf).Any(p => p.MinY <= floor + 8)) return null;
        return (x, floor, z);
    }

    private ExploreSite? ComputeWorks(int cx, int cz)
    {
        var style = StyleShares[(int)(Hashing.Unit(Seed + WorksSalt, cx, 1, cz) * StyleShares.Length)];
        if (Hashing.Unit(Seed + WorksSalt, cx, 0, cz) >= WorksChance) return null;
        // erst prüfen, wenn ein Platz an der Reihe ist: Meist passt schon einer der ersten
        var spots = Enumerable.Range(0, WorksTries).Select(attempt => new Lazy<(int X, int Floor, int Z)?>(() =>
            FindWorksSpot(cx, cz, attempt) is var (sx, sy, sz) && !GroundAt(sx, sz).Flooded && !VaultIn(sx, sz) ? (sx, sy, sz) : null)).ToArray();
        // zuerst dort, wo der Eingang im Lichten liegt und etwas zu sehen ist; nur wenn es das nicht gibt, mitten im Wald
        foreach (bool clear in new[] { true, false })
        for (int attempt = 0; attempt < WorksTries; attempt++)
        {
            if (spots[attempt].Value is not var (x, floor, z)) continue;
            if (BuildWorks(style, x, floor, z, clear, new Random(unchecked((int)Hashing.Hash(Seed, cx, WorksSalt + 2 + attempt, cz)))) is { } site) return site;
        }
        return null;
    }

    /// <summary>Läge ein Gewölbe im Weg?</summary>
    private bool VaultIn(int x, int z)
    {
        const int r = WorksHalf + 1;
        for (int vz = FloorDiv(z - r, VaultCell); vz <= FloorDiv(z + r, VaultCell); vz++)
        for (int vx = FloorDiv(x - r, VaultCell); vx <= FloorDiv(x + r, VaultCell); vx++)
            if (VaultOfCell(vx, vz) is { } v && v.X0 <= x + r && v.X0 + v.SizeX > x - r && v.Z0 <= z + r && v.Z0 + v.SizeZ > z - r) return true;
        return false;
    }

    // ---------------- Plan ----------------

    private static SiteRoomKind[] FirstRooms(SiteStyle style) => style switch
    {
        SiteStyle.Mine => [SiteRoomKind.Stope, SiteRoomKind.MinersRoom, SiteRoomKind.Forge, SiteRoomKind.Sump, SiteRoomKind.Stope, SiteRoomKind.Collapsed],
        SiteStyle.Catacombs => [SiteRoomKind.Chapel, SiteRoomKind.Ossuary, SiteRoomKind.Pillars, SiteRoomKind.Tomb, SiteRoomKind.Ossuary, SiteRoomKind.Collapsed],
        _ => [SiteRoomKind.WineCellar, SiteRoomKind.Warehouse, SiteRoomKind.Pantry, SiteRoomKind.Kitchen, SiteRoomKind.Library, SiteRoomKind.Workshop],
    };

    private static SiteRoomKind[] MoreRooms(SiteStyle style) => style switch
    {
        SiteStyle.Mine => [SiteRoomKind.Stope, SiteRoomKind.OreStore, SiteRoomKind.Collapsed],
        SiteStyle.Catacombs => [SiteRoomKind.Tomb, SiteRoomKind.Ossuary, SiteRoomKind.Pillars, SiteRoomKind.Cistern],
        _ => [SiteRoomKind.Pantry, SiteRoomKind.WineCellar, SiteRoomKind.Warehouse, SiteRoomKind.Quarters, SiteRoomKind.Storage],
    };

    /// <summary>Halbe Maße und Höhe eines Raums dieser Art; <paramref name="wide"/>: Hier ist Platz für die großen.</summary>
    private static (int HX, int HZ, int High) SizeOf(SiteRoomKind kind, bool wide, Random rng) => kind switch
    {
        SiteRoomKind.Entrance => (4, 4, 4),
        SiteRoomKind.Station => rng.Next(2) == 0 ? (wide ? 5 : 4, 4, 4) : (4, wide ? 5 : 4, 4),
        SiteRoomKind.Stope => (wide ? 5 : 4, 3 + rng.Next(2), 5 + rng.Next(2)),
        SiteRoomKind.Pillars or SiteRoomKind.Warehouse => (wide ? 5 : 4, wide ? 5 : 4, 6),
        SiteRoomKind.Chapel => rng.Next(2) == 0 ? (3, wide ? 5 : 4, 6) : (wide ? 5 : 4, 3, 6),
        SiteRoomKind.Flooded => (4, 4, 5),
        SiteRoomKind.Vault => (4, 4, 5),
        SiteRoomKind.Sump or SiteRoomKind.Cistern => (3, 3, 4),
        _ => (3 + rng.Next(2), 3 + rng.Next(2), 4),
    };

    private ExploreSite? BuildWorks(SiteStyle style, int x, int y, int z, bool clear, Random rng)
    {
        var halls = PlanHalls(style, x, y, z, rng);
        if (halls is null) return null;
        var passages = halls.SelectMany(h => h.Links.Where(l => l.A == h)).ToList();

        int x0 = x - WorksHalf, z0 = z - WorksHalf, y0 = y - (Levels - 1) * LevelDrop - 7;
        const int size = 2 * WorksHalf + 1;
        int high = y + 8 - y0;
        var works = new Works
        {
            Style = style, Rng = rng, Epoch = ExploreEpoch(x, z), Halls = halls, Passages = passages, B = new SiteBuilder(x0, y0, z0, size, high, size),
            Rock = style == SiteStyle.Catacombs ? 2 + rng.Next(3) : new[] { 0, 4, 5 }[rng.Next(3)], Timber = new[] { BlockIds.Log, BlockIds.PineLog, BlockIds.LarchLog }[rng.Next(3)],
        };

        // Der Eingang entscheidet, ob hier überhaupt gebaut wird: Darum sucht er zuerst seinen Platz
        if (FindWay(works, halls[0], clear) is not { } way) return null;

        foreach (var h in halls) works.B.Carve(h.X - h.HX, h.Y, h.Z - h.HZ, h.X + h.HX, h.Y + h.High - 1, h.Z + h.HZ);
        foreach (var p in passages) Dig(works.B, p);
        PlanBlinds(works, x, z);
        var niches = style == SiteStyle.Catacombs ? DigNiches(works) : [];
        var pit = style == SiteStyle.Catacombs ? DigTrap(works) : null;
        DigPools(works);
        works.B.Shell(ShellOf(works));
        Rough(works); // im Fels sind Ecken keine Ecken

        foreach (var p in passages) LaySteps(works, p);
        if (pit is var (px, py, pz, facing)) SetPit(works.B, px, py, pz, facing, true, works.Rock);
        FillPools(works);
        foreach (var h in halls) KeepLanes(works, h);
        var shaft = way.Build();
        foreach (var h in halls) FurnishHall(works, h);
        foreach (var p in passages) FurnishPassage(works, p);
        foreach (var blind in works.Blinds) FurnishBlind(works, blind);
        foreach (var (nx, ny, nz, facing2) in niches) FurnishNiche(works, nx, ny, nz, facing2);

        var hosts = new ConcurrentDictionary<(int, int, int), ushort>();
        return new ExploreSite
        {
            Style = style, X = x, Z = z, Floor = y, X0 = x0, Y0 = y0, Z0 = z0, SizeX = size, SizeY = high, SizeZ = size, Blocks = works.B.Blocks,
            Rooms = [.. halls.Select(h => new SiteRoom(h.Kind, h.X - h.HX, h.Z - h.HZ, h.X + h.HX, h.Z + h.HZ, h.High, h.Y))],
            Shaft = shaft, Entrance = way.Top, Host = (hx, hy, hz) => hosts.GetOrAdd((hx, hy, hz), p => HostRock(p.Item1, p.Item2, p.Item3)),
        };
    }

    /// <summary>
    /// Räume auf einem Raster aus 5 × 5 Plätzen: Vom Eingang aus wächst ein Baum, der gern tiefer geht, ein paar Querwege schließen Runden. Nachbarn liegen höchstens eine
    /// Ebene auseinander, dazwischen ist Platz für eine Treppe.
    /// </summary>
    private static List<WorkHall>? PlanHalls(SiteStyle style, int x, int y, int z, Random rng)
    {
        var grid = new WorkHall?[Modules, Modules];
        var halls = new List<WorkHall>();
        void Add(int i, int j, int level)
        {
            var h = new WorkHall { I = i, J = j, X = x + (i - Modules / 2) * HallPitch, Z = z + (j - Modules / 2) * HallPitch, Level = level, Y = y - level * LevelDrop };
            grid[i, j] = h;
            halls.Add(h);
        }
        void Join(WorkHall a, WorkHall b)
        {
            bool first = a.I < b.I || a.J < b.J;
            int width = style switch
            {
                SiteStyle.Mine => rng.Next(6) switch { 0 => 1, < 4 => 3, _ => 2 },
                SiteStyle.Catacombs => rng.Next(6) switch { < 2 => 1, < 4 => 2, _ => 3 },
                _ => rng.Next(6) switch { 0 => 1, 1 or 2 => 2, _ => 3 },
            };
            var p = first ? new Passage(a, b, width) : new Passage(b, a, width);
            a.Links.Add(p);
            b.Links.Add(p);
        }
        Add(rng.Next(Modules), rng.Next(Modules), 0);
        int want = 9 + rng.Next(4);
        (int I, int J)[] steps = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        for (int tries = 0; halls.Count < want && tries < 600; tries++)
        {
            var from = halls[System.Math.Max(rng.Next(halls.Count), rng.Next(halls.Count))]; // lieber an den jüngeren weiter: längere Wege
            var (di, dj) = steps[rng.Next(4)];
            int i = from.I + di, j = from.J + dj;
            if (i < 0 || j < 0 || i >= Modules || j >= Modules || grid[i, j] is not null) continue;
            int level = System.Math.Clamp(from.Level + rng.Next(10) switch { < 5 => 1, 5 => -1, _ => 0 }, 0, Levels - 1);
            Add(i, j, level);
            Join(from, grid[i, j]!);
        }
        if (halls.Max(h => h.Level) < Levels - 1) return null; // zu flach geworden: der nächste Versuch
        foreach (var h in halls.ToList())
            foreach (var (di, dj) in new[] { (1, 0), (0, 1) })
            {
                int i = h.I + di, j = h.J + dj;
                if (i >= Modules || j >= Modules || grid[i, j] is not { } other || h.Links.Any(l => l.Other(h) == other)) continue;
                if (System.Math.Abs(h.Level - other.Level) > 1 || rng.NextDouble() >= 0.35) continue;
                Join(h, other);
            }

        // die beste Beute liegt am weitesten vom Eingang
        var far = new Dictionary<WorkHall, int> { [halls[0]] = 0 };
        var queue = new Queue<WorkHall>([halls[0]]);
        while (queue.Count > 0)
        {
            var h = queue.Dequeue();
            foreach (var l in h.Links)
                if (far.TryAdd(l.Other(h), far[h] + 1)) queue.Enqueue(l.Other(h));
        }
        var open = halls.Skip(1).OrderByDescending(h => far[h]).ThenByDescending(h => h.Level).ThenBy(h => h.I * Modules + h.J).ToList();
        halls[0].Kind = SiteRoomKind.Entrance;
        open[0].Kind = style switch { SiteStyle.Mine => SiteRoomKind.OreStore, SiteStyle.Catacombs => SiteRoomKind.Tomb, _ => SiteRoomKind.Vault };
        open[0].Rich = true;
        open.RemoveAt(0);
        void Give(WorkHall? h, SiteRoomKind kind)
        {
            if (h is null) return;
            h.Kind = kind;
            open.Remove(h);
        }
        if (style == SiteStyle.Mine) Give(open.OrderBy(h => far[h]).ThenBy(h => h.Level).First(), SiteRoomKind.Station); // das Füllort am Schacht
        if (style == SiteStyle.Cellar) Give(open.OrderBy(h => h.Level).ThenBy(h => far[h]).First(h => h.Level > 0), SiteRoomKind.Flooded);
        var rest = open.OrderBy(_ => rng.Next()).ToList();
        SiteRoomKind[] firsts = FirstRooms(style), more = MoreRooms(style);
        for (int k = 0; k < rest.Count; k++) rest[k].Kind = k < firsts.Length ? firsts[k] : more[rng.Next(more.Length)];

        foreach (var h in halls) (h.HX, h.HZ, h.High) = SizeOf(h.Kind, (h.I + h.J) % 2 == 0, rng);
        return halls;
    }

    // ---------------- Graben ----------------

    /// <summary>Höhe, auf der man im Gang steht: eben, oder erst ein Absatz auf der oberen Ebene und dann vier Stufen hinab.</summary>
    private static (int Y, int Step) PassageFloor(Passage p, int t)
    {
        if (p.Flat) return (p.A.Y, 0);
        bool down = p.A.Y > p.B.Y;
        int top = System.Math.Max(p.A.Y, p.B.Y), k = (down ? t : p.Length - 1 - t) - (p.Length - LevelDrop) + 1;
        return k <= 0 ? (top, 0) : (top - k, k);
    }

    private static void Dig(SiteBuilder b, Passage p)
    {
        for (int t = 0; t < p.Length; t++)
        {
            var (y, step) = PassageFloor(p, t);
            var (ax, az) = p.At(t, p.Lo);
            var (bx, bz) = p.At(t, p.Hi);
            b.Carve(ax, y, az, bx, y + (step > 0 ? 3 : 2), bz);
        }
    }

    /// <summary>Stufen: Sie steigen zur oberen Ebene hin an.</summary>
    private static void LaySteps(Works w, Passage p)
    {
        if (p.Flat) return;
        int up = p.A.Y > p.B.Y ? (p.AlongX ? 3 : 0) : p.AlongX ? 1 : 2; // Blickrichtung zum höheren Raum
        for (int t = 0; t < p.Length; t++)
        {
            var (y, step) = PassageFloor(p, t);
            if (step == 0) continue;
            for (int side = p.Lo; side <= p.Hi; side++)
            {
                var (x, z) = p.At(t, side);
                w.B.Set(x, y, z, StairOf(StepStuff(w), up));
            }
        }
    }

    private static ushort StairOf(ushort block, int facing, bool upsideDown = false) => Shapes.Of(Shapes.Stair(0, facing, upsideDown), block);

    private static ushort StepStuff(Works w) => w.Style switch { SiteStyle.Mine => JoineryIds.VeryAgedPlanks, SiteStyle.Cellar => BlockIds.BrickWall, _ => Masonry.Ashlar(w.Rock) };

    /// <summary>Abzweige, die nirgends hinführen: an Seiten ohne Gang, in leere Plätze des Rasters oder zum Rand hin.</summary>
    private static void PlanBlinds(Works w, int x, int z)
    {
        double chance = w.Style switch { SiteStyle.Mine => 0.7, SiteStyle.Catacombs => 0.4, _ => 0.3 };
        foreach (var h in w.Halls)
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                if (w.Halls.Any(o => o.I == h.I + dx && o.J == h.J + dz) || h.Kind == SiteRoomKind.Entrance || w.Rng.NextDouble() >= chance) continue;
                int width = w.Style == SiteStyle.Mine ? 1 + w.Rng.Next(2) : 1, edge = dx != 0 ? dx * (h.X - x) + h.HX : dz * (h.Z - z) + h.HZ;
                int most = System.Math.Min(WorksHalf - 1 - edge, HallPitch - 1 - (dx != 0 ? h.HX : h.HZ) - 1);
                if (most < 3) continue;
                var blind = new Blind(h, h.X + dx * (h.HX + 1), h.Z + dz * (h.HZ + 1), dx, dz, 3 + w.Rng.Next(most - 2), width);
                w.Blinds.Add(blind);
                var (ax, az) = blind.At(0, 0);
                var (bx, bz) = blind.At(blind.Length - 1, width - 1);
                w.B.Carve(System.Math.Min(ax, bx), h.Y, System.Math.Min(az, bz), System.Math.Max(ax, bx), h.Y + 2, System.Math.Max(az, bz));
            }
    }

    /// <summary>Grabnischen in den Wänden der Gänge, einen Block über dem Boden, hier und da eine zweite darüber.</summary>
    private static List<(int X, int Y, int Z, int Facing)> DigNiches(Works w)
    {
        var niches = new List<(int, int, int, int)>();
        foreach (var p in w.Passages)
        {
            if (!p.Flat) continue;
            for (int t = 1; t < p.Length - 1; t += 2)
                foreach (bool low in new[] { true, false })
                {
                    if (w.Rng.NextDouble() < 0.2) continue;
                    var (x, z) = p.At(t, low ? p.Lo - 1 : p.Hi + 1);
                    int facing = p.AlongX ? low ? 0 : 2 : low ? 3 : 1; // der Rücken zur Wand
                    w.B.Carve(x, p.A.Y + 1, z, x, p.A.Y + 1, z);
                    niches.Add((x, p.A.Y + 1, z, facing));
                }
        }
        return niches;
    }

    /// <summary>Höchstens eine Fallgrube, in einem breiten, ebenen Gang abseits des Eingangs.</summary>
    private static (int X, int Y, int Z, int Facing)? DigTrap(Works w)
    {
        var spots = w.Passages.Where(p => p is { Flat: true, Width: 3, Length: >= 5 } && p.A.Kind != SiteRoomKind.Entrance && p.B.Kind != SiteRoomKind.Entrance).ToList();
        if (spots.Count == 0) return null;
        var p = spots[w.Rng.Next(spots.Count)];
        var (x, z) = p.At(p.Length / 2, 0);
        w.B.Carve(x - 1, p.A.Y - 5, z - 1, x + 1, p.A.Y - 1, z + 1);
        return (x, p.A.Y, z, p.AlongX ? 0 : 3);
    }

    // ---------------- Wände ----------------

    private Func<int, int, int, bool, bool, ushort> ShellOf(Works w)
    {
        int rock = w.Rock;
        double Roll(int x, int y, int z) => Hashing.Unit(Seed, x, WallSalt + y, z);
        double Patch(int x, int z) // zusammenhängende Flecken, etwa fünf Blöcke groß
        {
            const int cell = 5;
            int cx = FloorDiv(x, cell), cz = FloorDiv(z, cell);
            double fx = (x - cx * cell) / (double)cell, fz = (z - cz * cell) / (double)cell;
            (fx, fz) = (fx * fx * (3 - 2 * fx), fz * fz * (3 - 2 * fz));
            double Corner(int i, int j) => Hashing.Unit(Seed, cx + i, WallSalt - 1, cz + j);
            return (Corner(0, 0) * (1 - fx) + Corner(1, 0) * fx) * (1 - fz) + (Corner(0, 1) * (1 - fx) + Corner(1, 1) * fx) * fz;
        }
        switch (w.Style)
        {
            case SiteStyle.Mine:
                return (x, y, z, floor, _) => floor && Patch(x, z) + Roll(x, y, z) * 0.16 > 0.62 ? MoreEarth.TrampledEarth : ExploreSite.Rock;
            case SiteStyle.Catacombs:
                int skull = System.Array.IndexOf(MoreEarth.SkullRocks, rock);
                var bones = w.Halls.Where(h => h.Kind == SiteRoomKind.Ossuary).ToList();
                return (x, y, z, floor, roof) =>
                {
                    double h = Roll(x, y, z);
                    if (floor) return Patch(x, z) + h * 0.12 > 0.8 ? MoreEarth.BonySoil : h < 0.18 ? StoneWalls.Cracked(rock) : h < 0.7 ? StoneWalls.AgedPolished(rock) : Masonry.Polished(rock);
                    // im Beinhaus stecken die Schädel dicht an dicht in den Wänden, sonst nur hier und da
                    bool among = !roof && bones.Any(o => System.Math.Abs(x - o.X) <= o.HX + 1 && System.Math.Abs(z - o.Z) <= o.HZ + 1 && y >= o.Y && y < o.Y + 3);
                    if (skull >= 0 && h > (among ? 0.45 : 0.985)) return MoreEarth.Skull(skull);
                    return h < 0.16 ? BlockIds.DryStoneWall : h < 0.3 ? StoneWalls.Cracked(rock) : h < 0.62 ? StoneWalls.Aged(rock) : Masonry.Ashlar(rock);
                };
            default:
                return (x, y, z, floor, roof) =>
                {
                    double h = Roll(x, y, z);
                    if (floor) return h < 0.25 ? StoneWalls.AgedPolished(rock) : h < 0.35 ? StoneWalls.Cracked(rock) : Masonry.Polished(rock);
                    return h < 0.1 ? StoneWalls.Cracked(rock) : h < 0.17 ? BlockIds.DryStoneWall : BlockIds.BrickWall;
                };
        }
    }

    /// <summary>Abbaukammern sind keine Kästen: In den Ecken und an der Decke steht noch Fels.</summary>
    private static void Rough(Works w)
    {
        if (w.Style != SiteStyle.Mine) return;
        foreach (var h in w.Halls)
        {
            if (h.Kind is not (SiteRoomKind.Stope or SiteRoomKind.Collapsed or SiteRoomKind.Sump)) continue;
            foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                int cut = w.Rng.Next(3); // so weit reicht der Fels an dieser Ecke in den Raum
                for (int k = 0; k < cut; k++)
                for (int i = 0; i + k < cut; i++)
                    w.B.Fill(h.X + sx * (h.HX - i), h.Y, h.Z + sz * (h.HZ - k), h.High, ExploreSite.Rock);
            }
            for (int dz = -h.HZ; dz <= h.HZ; dz++)
            for (int dx = -h.HX; dx <= h.HX; dx++)
                if ((System.Math.Abs(dx) == h.HX || System.Math.Abs(dz) == h.HZ || w.Rng.Next(5) == 0) && h.High > 4 && w.Rng.Next(3) > 0)
                    w.B.Fill(h.X + dx, h.Y + h.High - 1, h.Z + dz, 1, ExploreSite.Rock);
        }
    }

    // ---------------- Wasser ----------------

    /// <summary>Beckenmaß eines Raums: halbe Breite und Tiefe unter dem Boden; 0: keins.</summary>
    private static (int HX, int HZ, int Deep) PoolOf(WorkHall h) => h.Kind switch
    {
        SiteRoomKind.Flooded => (h.HX - 1, h.HZ - 1, 2),
        SiteRoomKind.Sump => (h.HX - 2, h.HZ - 2, 3),
        SiteRoomKind.Cistern => (1, 1, 2),
        _ => (0, 0, 0),
    };

    /// <summary>Steht diese Ebene unter Wasser? In Kellern die unterste, einen Block hoch.</summary>
    private static bool Wet(Works w, WorkHall h) => w.Style == SiteStyle.Cellar && h.Level == Levels - 1;

    private static void DigPools(Works w)
    {
        foreach (var h in w.Halls)
            if (PoolOf(h) is var (hx, hz, deep) && deep > 0) w.B.Carve(h.X - hx, h.Y - deep, h.Z - hz, h.X + hx, h.Y - 1, h.Z + hz);
    }

    private static void FillPools(Works w)
    {
        foreach (var h in w.Halls)
        {
            if (PoolOf(h) is var (hx, hz, deep) && deep > 0)
            {
                bool walk = h.Kind != SiteRoomKind.Cistern;
                for (int dz = -hz; dz <= hz; dz++)
                for (int dx = -hx; dx <= hx; dx++)
                {
                    for (int d = 1; d <= deep; d++) w.B.Set(h.X + dx, h.Y - d, h.Z + dz, BlockIds.Water);
                    // ein Steg aus alten Bohlen führt mitten hindurch, sonst schwömme man
                    if (walk && (dx == 0 || dz == 0)) w.B.Set(h.X + dx, h.Y - 1, h.Z + dz, Hashing.Unit(h.X + dx, h.Y, h.Z + dz, 71) < 0.5 ? JoineryIds.VeryAgedPlanks : JoineryIds.AgedPlanks);
                }
            }
            if (!Wet(w, h)) continue;
            for (int dz = -h.HZ; dz <= h.HZ; dz++)
            for (int dx = -h.HX; dx <= h.HX; dx++) Flood(h.X + dx, h.Y, h.Z + dz);
        }
        foreach (var p in w.Passages)
            if (Wet(w, p.A) && Wet(w, p.B))
                for (int t = 0; t < p.Length; t++)
                for (int side = p.Lo; side <= p.Hi; side++)
                {
                    var (x, z) = p.At(t, side);
                    Flood(x, p.A.Y, z);
                }
        foreach (var blind in w.Blinds)
            if (Wet(w, blind.From))
                for (int t = 0; t < blind.Length; t++)
                for (int side = 0; side < blind.Width; side++)
                {
                    var (x, z) = blind.At(t, side);
                    Flood(x, blind.From.Y, z);
                }

        void Flood(int x, int y, int z)
        {
            if (w.B.Get(x, y, z) == BlockIds.Air) w.B.Set(x, y, z, BlockIds.Water);
        }
    }

    /// <summary>Merkt sich, was in einem Raum frei bleiben muss: von jeder Öffnung in deren Breite bis über die Mitte.</summary>
    private static void KeepLanes(Works w, WorkHall h)
    {
        void Lane(int dx, int dz, int lo, int hi)
        {
            for (int t = -1; t <= (dx != 0 ? h.HX : h.HZ); t++)
            for (int side = lo; side <= hi; side++) h.Lanes.Add((h.X + dx * t + (dx == 0 ? side : 0), h.Z + dz * t + (dz == 0 ? side : 0)));
        }
        h.Lanes.Add((h.X, h.Z));
        foreach (var p in h.Links)
        {
            int away = p.A == h ? 1 : -1;
            Lane(p.AlongX ? away : 0, p.AlongX ? 0 : away, p.Lo, p.Hi);
        }
        foreach (var blind in w.Blinds.Where(b => b.From == h)) Lane(blind.DX, blind.DZ, 0, blind.Width - 1);
    }
}
