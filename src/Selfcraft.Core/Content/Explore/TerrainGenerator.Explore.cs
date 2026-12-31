using System.Collections.Concurrent;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

// Paket Explore: verschüttete Anlagen mit Fallen und Maschinenraum, kleine Gewölbe und Krüge in Höhlen. Nur unter der Erde (und der Schacht hinauf auf
// trockenem, freiem Boden); sonst bleibt die Welt Block für Block, wie sie war.
public sealed partial class TerrainGenerator
{
    /// <summary>Für den Vergleich in Tests abschaltbar.</summary>
    public bool Exploring { get; init; } = true;

    /// <summary>Kantenlänge der Zellen für Anlagen und für Gewölbe, und so viele Anlagenzellen je Richtung bilden eine Gruppe der Versetzer.</summary>
    public const int SiteCell = 768, VaultCell = 320, PairCells = 6;

    public const double SiteChance = 0.75, VaultChance = 0.4, CacheChance = 0.03;

    /// <summary>Halbe Kantenlänge einer Anlage, so weit bleibt sie vom Zellenrand, und so tief unter dem Boden mindestens.</summary>
    private const int SiteHalf = 30, SiteMargin = 64, SiteDepth = 16, VaultDepth = 14, CacheDepth = 14;

    private const int SiteSalt = 0x4700, VaultSalt = 0x4720, CacheSalt = 0x4740, PairSalt = 0x4760, WallSalt = 0x4780;

    private const int Modules = 5, Pitch = 12;

    private readonly ConcurrentDictionary<(int, int), Lazy<ExploreSite?>> _exploreSites = new();
    private readonly ConcurrentDictionary<(int, int), Lazy<ExploreSite?>> _exploreVaults = new();
    private readonly ConcurrentDictionary<(int, int), Lazy<(int Cx, int Cz)[]>> _exploreGroups = new();

    /// <summary>Die Anlage dieser Zelle oder null.</summary>
    public ExploreSite? SiteOfCell(int cx, int cz) => _exploreSites.GetOrAdd((cx, cz), c => new Lazy<ExploreSite?>(() => ComputeSite(c.Item1, c.Item2))).Value;

    /// <summary>Das Gewölbe dieser Zelle oder null.</summary>
    public ExploreSite? VaultOfCell(int cx, int cz) => _exploreVaults.GetOrAdd((cx, cz), c => new Lazy<ExploreSite?>(() => ComputeVault(c.Item1, c.Item2))).Value;

    private bool ApplyExplore(Chunk chunk)
    {
        if (!Exploring || Distant || MeanTemperature is null) return false; // ohne Klima (Tests, Werkzeuge) bleibt die Welt wie sie ist
        var o = chunk.Pos.Origin;
        bool placed = ApplyCaches(chunk);
        for (int cz = FloorDiv(o.Z, VaultCell); cz <= FloorDiv(o.Z + S - 1, VaultCell); cz++)
        for (int cx = FloorDiv(o.X, VaultCell); cx <= FloorDiv(o.X + S - 1, VaultCell); cx++)
            if (VaultOfCell(cx, cz) is { } vault) placed |= vault.Apply(chunk);
        for (int cz = FloorDiv(o.Z, SiteCell); cz <= FloorDiv(o.Z + S - 1, SiteCell); cz++)
        for (int cx = FloorDiv(o.X, SiteCell); cx <= FloorDiv(o.X + S - 1, SiteCell); cx++)
        {
            if (SiteOfCell(cx, cz) is { } site) placed |= site.Apply(chunk);
            if (WorksOfCell(cx, cz) is { } works) placed |= works.Apply(chunk);
        }
        return placed;
    }

    // ---------------- Suchen ----------------

    /// <summary>So weit (Zellen) sucht eine Schatzkarte, und so nah liegt kein Ziel.</summary>
    private const int MapRings = 6, MapNearest = 120;

    /// <summary>
    /// Die nächste Anlage um (x, z), deren Ziel nicht in <paramref name="known"/> steht, oder null. Geordnet wird nach der Mitte der Anlage: Gebaut wird
    /// so nur, was auch genannt wird, statt aller Anlagen im Umkreis (das hielte den Server beim Lesen eine Sekunde an).
    /// </summary>
    public ExploreSite? SiteNear(int x, int z, IReadOnlySet<BlockPos> known)
    {
        int cx = FloorDiv(x, SiteCell), cz = FloorDiv(z, SiteCell);
        var spots = new List<(long Far, int Cx, int Cz, bool Works)>();
        long Far(int sx, int sz) => (long)(sx - x) * (sx - x) + (long)(sz - z) * (sz - z);
        for (int j = -MapRings; j <= MapRings; j++)
        for (int i = -MapRings; i <= MapRings; i++)
        {
            if (FindSpot(cx + i, cz + j, out _) is { } spot) spots.Add((Far(spot.X, spot.Z), cx + i, cz + j, false));
            if (System.Math.Max(System.Math.Abs(i), System.Math.Abs(j)) <= WorksRings && FindWorksSpot(cx + i, cz + j, 0) is { } dug) spots.Add((Far(dug.X, dug.Z), cx + i, cz + j, true));
        }
        foreach (var (_, sx, sz, works) in spots.OrderBy(s => s.Far))
        {
            if ((works ? WorksOfCell(sx, sz) : SiteOfCell(sx, sz)) is not { } site || known.Contains(site.Mark)) continue;
            long dx = site.Mark.X - x, dz = site.Mark.Z - z;
            if (dx * dx + dz * dz >= (long)MapNearest * MapNearest) return site;
        }
        return null;
    }

    /// <summary>
    /// Die Zellen mit Anlage in der Gruppe (gx, gz), in der Reihenfolge, in der sie sich paaren: die erste mit der zweiten, die dritte mit der vierten.
    /// </summary>
    private (int Cx, int Cz)[] PairGroup(int gx, int gz) => _exploreGroups.GetOrAdd((gx, gz), g => new Lazy<(int, int)[]>(() =>
    {
        var cells = new List<(ulong Order, int Cx, int Cz)>();
        for (int j = 0; j < PairCells; j++)
        for (int i = 0; i < PairCells; i++)
        {
            int cx = g.Item1 * PairCells + i, cz = g.Item2 * PairCells + j;
            if (FindSpot(cx, cz, out _) is not null) cells.Add((Hashing.Hash(Seed, cx, PairSalt, cz), cx, cz));
        }
        return cells.OrderBy(c => c.Order).Select(c => (c.Cx, c.Cz)).ToArray();
    })).Value;

    /// <summary>Steht in der Anlage dieser Zelle ein Versetzer? Nur bei ungerader Zahl bleibt je Gruppe eine Anlage ohne: Ihr fehlte das Gegenstück.</summary>
    private bool HasVersetzer(int cx, int cz)
    {
        var group = PairGroup(FloorDiv(cx, PairCells), FloorDiv(cz, PairCells));
        int at = Array.IndexOf(group, (cx, cz));
        return at >= 0 && at < (group.Length & ~1);
    }

    /// <summary>
    /// Das Gegenstück eines Versetzers: die Anlagen einer Gruppe von <see cref="PairCells"/> mal <see cref="PairCells"/> Zellen sind fest gepaart, jeder
    /// Weg führt auch zurück. Null, wenn hier kein Versetzer einer Anlage steht.
    /// </summary>
    public BlockPos? PartnerOf(BlockPos device)
    {
        int cx = FloorDiv(device.X, SiteCell), cz = FloorDiv(device.Z, SiteCell);
        if (SiteOfCell(cx, cz)?.Device != device) return null;
        var group = PairGroup(FloorDiv(cx, PairCells), FloorDiv(cz, PairCells));
        var (px, pz) = group[Array.IndexOf(group, (cx, cz)) ^ 1];
        return SiteOfCell(px, pz)?.Device;
    }

    /// <summary>Gehört die Stelle zu einer Anlage oder einem Gewölbe?</summary>
    public bool InSite(int x, int y, int z) =>
        SiteOfCell(FloorDiv(x, SiteCell), FloorDiv(z, SiteCell))?.Holds(x, y, z) == true
        || WorksOfCell(FloorDiv(x, SiteCell), FloorDiv(z, SiteCell))?.Holds(x, y, z) == true
        || VaultOfCell(FloorDiv(x, VaultCell), FloorDiv(z, VaultCell))?.Holds(x, y, z) == true;

    /// <summary>Die Bauwerke in diesem Ausschnitt (für Tests: keine Anlage greift in sie hinein).</summary>
    public IReadOnlyList<StructurePlan> BuildingsIn(int x0, int z0, int x1, int z1) => _structures.PlansIn(x0, z0, x1, z1);

    // ---------------- Anlagen ----------------

    /// <summary>Niedrigster Boden auf einem Raster von 5 × 5 Stellen im Kasten um (x, z).</summary>
    private int LowestGround(int x, int z, int half)
    {
        int low = int.MaxValue;
        for (int j = -2; j <= 2; j++)
        for (int i = -2; i <= 2; i++) low = System.Math.Min(low, GroundAt(x + i * half / 2, z + j * half / 2).Height);
        return low;
    }

    /// <summary>Epoche der Beute nach der Entfernung vom Mittelpunkt der Welt, wie bei den Ruinen an der Oberfläche.</summary>
    public static Epoch ExploreEpoch(int x, int z)
    {
        double mid = WorldConstants.WorldCenter, dx = x - mid, dz = z - mid;
        return (Epoch)System.Math.Clamp((int)StructureGrid.EpochPosition(System.Math.Sqrt(dx * dx + dz * dz)), 0, (int)Epoch.Electric);
    }

    /// <summary>Wo die Anlage dieser Zelle liegt, oder null; <paramref name="rng"/> würfelt danach ihre Räume.</summary>
    private (int X, int Floor, int Z)? FindSpot(int cx, int cz, out Random rng)
    {
        rng = new Random(unchecked((int)Hashing.Hash(Seed, cx, SiteSalt, cz)));
        if (rng.NextDouble() >= SiteChance) return null;
        const int room = SiteCell - 2 * (SiteMargin + SiteHalf);
        for (int attempt = 0; attempt < 4; attempt++)
        {
            int x = cx * SiteCell + SiteMargin + SiteHalf + rng.Next(room), z = cz * SiteCell + SiteMargin + SiteHalf + rng.Next(room);
            int extra = rng.Next(12);
            if (NearStart(x, z, SiteHalf + 48)) continue;
            int floor = LowestGround(x, z, SiteHalf) - SiteDepth - extra;
            if (floor < 14) continue;
            return (x, floor, z);
        }
        return null;
    }

    private ExploreSite? ComputeSite(int cx, int cz) =>
        FindSpot(cx, cz, out var rng) is { } spot ? BuildComplex(spot.X, spot.Floor, spot.Z, rng, HasVersetzer(cx, cz)) : null;

    private sealed class Module
    {
        public int I, J, X, Z, HalfX = 2, HalfZ = 2, Height = 4;
        public SiteRoomKind Kind;
        public readonly List<Module> Links = [];
    }

    private ExploreSite BuildComplex(int x, int y, int z, Random rng, bool versetzer)
    {
        // Räume auf einem Raster aus 5 × 5 Plätzen: von einem Startplatz aus wächst ein Baum, ein paar Querwege schließen Runden
        var grid = new Module?[Modules, Modules];
        var rooms = new List<Module>();
        void Add(int i, int j)
        {
            var m = new Module { I = i, J = j, X = x + (i - Modules / 2) * Pitch, Z = z + (j - Modules / 2) * Pitch };
            grid[i, j] = m;
            rooms.Add(m);
        }
        Add(rng.Next(Modules), rng.Next(Modules));
        int want = 7 + rng.Next(4);
        (int I, int J)[] steps = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        for (int tries = 0; rooms.Count < want && tries < 400; tries++)
        {
            var from = rooms[rng.Next(rooms.Count)];
            var (di, dj) = steps[rng.Next(4)];
            int i = from.I + di, j = from.J + dj;
            if (i < 0 || j < 0 || i >= Modules || j >= Modules || grid[i, j] is not null) continue;
            Add(i, j);
            from.Links.Add(grid[i, j]!);
            grid[i, j]!.Links.Add(from);
        }
        foreach (var m in rooms)
            foreach (var (di, dj) in new[] { (1, 0), (0, 1) })
            {
                int i = m.I + di, j = m.J + dj;
                if (i >= Modules || j >= Modules || grid[i, j] is not { } other || m.Links.Contains(other) || rng.NextDouble() >= 0.2) continue;
                m.Links.Add(other);
                other.Links.Add(m);
            }

        // der Eingang liegt am ersten Platz, der Maschinenraum und die Kammer am weitesten weg
        var far = new Dictionary<Module, int> { [rooms[0]] = 0 };
        var queue = new Queue<Module>([rooms[0]]);
        while (queue.Count > 0)
        {
            var m = queue.Dequeue();
            foreach (var n in m.Links)
                if (far.TryAdd(n, far[m] + 1)) queue.Enqueue(n);
        }
        var deep = rooms.Skip(1).OrderByDescending(m => far[m]).ThenBy(m => m.I * Modules + m.J).ToList();
        rooms[0].Kind = SiteRoomKind.Entrance;
        deep[0].Kind = SiteRoomKind.Machines;
        deep[1].Kind = SiteRoomKind.Vault;
        SiteRoomKind[] first = [SiteRoomKind.Storage, SiteRoomKind.Workshop, SiteRoomKind.Quarters, SiteRoomKind.Cistern, SiteRoomKind.Collapsed];
        SiteRoomKind[] more = [SiteRoomKind.Storage, SiteRoomKind.Quarters, SiteRoomKind.Collapsed];
        var others = deep.Skip(2).OrderBy(_ => rng.Next()).ToList();
        for (int k = 0; k < others.Count; k++) others[k].Kind = k < first.Length ? first[k] : more[rng.Next(more.Length)];

        foreach (var m in rooms)
        {
            (m.HalfX, m.HalfZ) = (2 + rng.Next(3), 2 + rng.Next(3));
            if (m.Kind == SiteRoomKind.Entrance) (m.HalfX, m.HalfZ) = (System.Math.Max(3, m.HalfX), System.Math.Max(3, m.HalfZ));
            if (m.Kind is SiteRoomKind.Vault or SiteRoomKind.Machines) (m.HalfX, m.HalfZ, m.Height) = (4, 4, 5);
        }

        int x0 = x - SiteHalf, z0 = z - SiteHalf, y0 = y - 7;
        const int size = 2 * SiteHalf + 1, high = 14;
        var b = new SiteBuilder(x0, y0, z0, size, high, size);
        var links = new List<(Module A, Module B)>();
        foreach (var m in rooms)
        {
            b.Carve(m.X - m.HalfX, y, m.Z - m.HalfZ, m.X + m.HalfX, y + m.Height - 1, m.Z + m.HalfZ);
            foreach (var n in m.Links)
                if (m.I < n.I || m.J < n.J)
                {
                    links.Add((m, n));
                    if (m.J == n.J) b.Carve(System.Math.Min(m.X, n.X), y, m.Z - 1, System.Math.Max(m.X, n.X), y + 2, m.Z + 1);
                    else b.Carve(m.X - 1, y, System.Math.Min(m.Z, n.Z), m.X + 1, y + 2, System.Math.Max(m.Z, n.Z));
                }
        }

        // Fallgruben: eine in einem Gang (nicht am Eingang) und eine mitten in der Kammer
        var pits = new List<(int X, int Z, int Facing, bool InCorridor)>();
        var trapped = links.Where(l => l.A.Kind != SiteRoomKind.Entrance && l.B.Kind != SiteRoomKind.Entrance).ToList();
        if (trapped.Count > 0)
        {
            var (a, c) = trapped[rng.Next(trapped.Count)];
            pits.Add(a.J == c.J ? ((a.X + c.X) / 2, a.Z, 0, true) : (a.X, (a.Z + c.Z) / 2, 3, true));
        }
        pits.Add((deep[1].X, deep[1].Z, 3, false));
        foreach (var pit in pits) b.Carve(pit.X - 1, y - 5, pit.Z - 1, pit.X + 1, y - 1, pit.Z + 1);

        ushort rock = (ushort)new[] { 0, 4, 5 }[rng.Next(3)];
        // Alt, wie es ist: zwischen den Quadern Flickwerk aus Trockenmauer, rissige und verwitterte Steine, im Boden stumpf gewordene Platten (Paket Masonry)
        ushort Wall(int wx, int wy, int wz) => Hashing.Unit(Seed, wx, WallSalt + wy, wz) switch
        {
            < 0.13 => BlockIds.DryStoneWall,
            < 0.24 => Content.StoneWalls.Cracked(rock),
            < 0.4 => Content.StoneWalls.Aged(rock),
            > 0.985 when System.Array.IndexOf(MoreEarth.SkullRocks, rock) is var skull and >= 0 => MoreEarth.Skull(skull), // Schädel in der Wand
            _ => Masonry.Ashlar(rock),
        };
        b.Shell((wx, wy, wz, floor, _) => floor && Hashing.Unit(Seed, wx, WallSalt + wy, wz) is var h and >= 0.08
            ? h < 0.78 ? Masonry.Polished(rock) : Content.StoneWalls.AgedPolished(rock)
            : Wall(wx, wy, wz));

        foreach (var (px, pz, facing, inCorridor) in pits) SetPit(b, px, y, pz, facing, inCorridor, rock);

        var epoch = ExploreEpoch(x, z);
        var (entrance, shaft) = FindShaft(rooms[0], y, b, Wall);
        BlockPos? device = null;
        foreach (var m in rooms) Furnish(b, m, y, epoch, rng, entrance, versetzer, ref device);
        Columns(b, deep[1], y);

        return new ExploreSite
        {
            X = x, Z = z, Floor = y, X0 = x0, Y0 = y0, Z0 = z0, SizeX = size, SizeY = high, SizeZ = size, Blocks = b.Blocks,
            Rooms = [.. rooms.Select(m => new SiteRoom(m.Kind, m.X - m.HalfX, m.Z - m.HalfZ, m.X + m.HalfX, m.Z + m.HalfZ, m.Height, y))],
            Shaft = shaft, Entrance = entrance, Device = device,
        };
    }

    /// <summary>Morsche Platten über einer ausgehobenen Grube, Spitzen am Grund und eine Leiter; <paramref name="y"/> ist die Höhe, auf der man steht.</summary>
    private void SetPit(SiteBuilder b, int px, int y, int pz, int facing, bool inCorridor, int rock)
    {
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            b.Set(px + dx, y - 1, pz + dz, ExploreIds.BrittleFloor);
            b.Set(px + dx, y - 5, pz + dz, ExploreIds.Spikes);
        }
        // eine Leiter an der Grubenwand: wer überlebt, kommt wieder hinauf
        var (lx, lz) = facing == 0 ? (px, pz - 1) : (px - 1, pz);
        for (int wy = y - 5; wy <= y - 1; wy++) b.Set(lx, wy, lz, RuinDecay.OldWood(Ladders.Make(LadderKind.Wood, facing), Seed, lx, lz));
        // im Gang bleibt neben der Leiter ein Steg stehen: Sonst käme man oben nur mit einem Sprung aus dem Stand weg und fiele zurück in die Spitzen
        if (!inCorridor) return;
        var (ax, az) = facing == 0 ? (1, 0) : (0, 1);
        for (int wy = y - 5; wy <= y - 1; wy++)
        {
            ushort pier = wy == y - 1 ? Masonry.Polished(rock) : Masonry.Ashlar(rock);
            b.Set(lx - ax, wy, lz - az, pier);
            b.Set(lx + ax, wy, lz + az, pier);
        }
    }

    /// <summary>Vier geschnitzte Säulen aus Akazie tragen die Decke der Kammer, manche Stücke verziert (Vintage Story: carvedlog, nur in unterirdischen Schatzruinen).</summary>
    private void Columns(SiteBuilder b, Module m, int y)
    {
        foreach (var (dx, dz) in new[] { (-2, -2), (2, -2), (-2, 2), (2, 2) })
        {
            int x = m.X + dx, z = m.Z + dz;
            if (Enumerable.Range(0, m.Height).Any(k => b.Get(x, y + k, z) != BlockIds.Air)) continue;
            for (int k = 0; k < m.Height; k++)
                b.Set(x, y + k, z, MoreWoods.Column(k == 0 ? MoreWoods.Foot : k == m.Height - 1 ? MoreWoods.Head : MoreWoods.Shaft, Hashing.Unit(Seed + 993, x, y + k, z) < 0.4));
        }
    }

    /// <summary>
    /// Darf hier ein Schacht an die Oberfläche? Trocken, flach, frei von Bauwerken, Lagern, Bäumen, Höhlen und Wasser. Gibt die Höhe des Bodens.
    /// </summary>
    private int? ShaftGround(int x, int z)
    {
        var g = GroundAt(x, z);
        int h = g.Height;
        if (h <= Sea + 2 || g.Flooded || g.Water > h || NearStart(x, z, StartClear + 32) || IsSwamp(x, z, h)) return null;
        if (FinishedGroundAt(x, z).Height != h || DropAt(x, z, h) > 1 || IsCaveMouth(x, z) || RiverAt(x, z).Edge < 6) return null;
        if (LakesNear(x, z, 6).Count > 0 || _structures.PlansNear(x, z, 4).Count > 0 || TradeCampNear(x, z, 4) is not null || OverhangNear(x, z, 3) || DeadWoodAt(x, z)) return null;
        if (TreeAtShaft(x, z)) return null;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var n = GroundAt(x + dx, z + dz);
            if (System.Math.Abs(n.Height - h) > 1 || n.Flooded || n.Water > n.Height) return null;
        }
        return h;
    }

    /// <summary>
    /// Steht ein Baum im Schacht oder gleich daneben? Er würde unten abgeschnitten, und sein Stamm hinge in der Luft. Dicke Stämme reichen von ihrem
    /// Fuß aus nach +x und +z, darum geht die Suche nach −x und −z weiter.
    /// </summary>
    private bool TreeAtShaft(int x, int z)
    {
        if (TreesIn(x - 3, z - 3, x + 2, z + 2).Any()) return true;
        for (int cz = FloorDiv(z - 2, OrchardCell); cz <= FloorDiv(z + 2, OrchardCell); cz++)
        for (int cx = FloorDiv(x - 2, OrchardCell); cx <= FloorDiv(x + 2, OrchardCell); cx++)
            foreach (var tree in FruitTreesIn(cx, cz))
                if (System.Math.Abs(tree.X - x) <= 2 && System.Math.Abs(tree.Z - z) <= 2) return true;
        return false;
    }

    private (BlockPos?, List<(BlockPos, ushort)>) FindShaft(Module start, int y, SiteBuilder b, Func<int, int, int, ushort> wall)
    {
        var shaft = new List<(BlockPos, ushort)>();
        // erst die vier Ecken, dann daneben an der Wand (im Wald steht oft gerade dort ein Baum)
        foreach (var (inset, sx, sz, facing) in new[] { 0, 1 }.SelectMany(i => new[] { (i, 1, -1, 0), (i, -1, -1, 0), (i, 1, 1, 2), (i, -1, 1, 2) }))
        {
            int x = start.X + sx * (start.HalfX - inset), z = start.Z + sz * start.HalfZ;
            if (ShaftGround(x, z) is not { } top) continue;
            int back = facing == 0 ? -1 : 1; // die Seite der Wand
            ushort ladder = RuinDecay.OldWood(Ladders.Make(LadderKind.Wood, facing), Seed, x, z);
            for (int wy = y; wy < y + start.Height; wy++) b.Set(x, wy, z, ladder);
            for (int wy = y + start.Height; wy <= top; wy++)
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    shaft.Add((new BlockPos(x + dx, wy, z + dz), dx == 0 && dz == 0 ? ladder : wall(x + dx, wy, z + dz)));
            // oben die Reste eines Häuschens: Rückwand höher, vorne offen; Laub und Stämme darüber sind weg
            for (int up = 1; up <= 5; up++)
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    bool stone = dx != 0 || dz != 0
                        ? dz == back && up <= 2 || dz == 0 && up == 1 && Hashing.Unit(Seed, x + dx, WallSalt, z + dz) < 0.75
                        : false;
                    shaft.Add((new BlockPos(x + dx, top + up, z + dz), stone ? BlockIds.DryStoneWall : BlockIds.Air));
                }
            return (new BlockPos(x, top + 1, z), shaft);
        }
        return (null, shaft);
    }

    private void Furnish(SiteBuilder b, Module m, int y, Epoch epoch, Random rng, BlockPos? entrance, bool versetzer, ref BlockPos? device)
    {
        // Plätze in den Ecken, wo kein Gang mündet; die Leiterecke des Eingangs bleibt frei
        var spots = new List<(int X, int Z)>();
        for (int dz = -m.HalfZ; dz <= m.HalfZ; dz++)
        for (int dx = -m.HalfX; dx <= m.HalfX; dx++)
        {
            if (System.Math.Abs(dx) != m.HalfX && System.Math.Abs(dz) != m.HalfZ) continue;
            if (System.Math.Abs(dx) < 2 || System.Math.Abs(dz) < 2) continue;
            if (m.Kind == SiteRoomKind.Entrance && System.Math.Abs(dx) == m.HalfX && System.Math.Abs(dz) == m.HalfZ) continue;
            spots.Add((m.X + dx, m.Z + dz));
        }
        for (int i = spots.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (spots[i], spots[j]) = (spots[j], spots[i]);
        }
        int next = 0;
        void Put(ushort block)
        {
            while (next < spots.Count)
            {
                var (sx, sz) = spots[next++];
                if (b.Get(sx, y, sz) != BlockIds.Air) continue; // Leiter oder schon belegt
                b.Set(sx, y, sz, block);
                return;
            }
        }
        void Jars(JarKind kind, int count)
        {
            for (int i = 0; i < count; i++) Put(ExploreIds.Jar(kind));
        }
        JarKind Mixed() => rng.Next(7) switch { 0 => JarKind.Craft, 1 => JarKind.Ore, 2 => JarKind.Tool, 3 => JarKind.Farm, _ => JarKind.Supply };

        switch (m.Kind)
        {
            case SiteRoomKind.Entrance:
                Jars(JarKind.Supply, rng.Next(2));
                break;
            case SiteRoomKind.Storage:
                for (int i = 3 + rng.Next(4); i > 0; i--) Put(ExploreIds.Jar(Mixed()));
                break;
            case SiteRoomKind.Workshop:
                Put(RuinChests.Id(epoch, false));
                Jars(JarKind.Craft, 1);
                Jars(JarKind.Tool, 1 + rng.Next(2));
                break;
            case SiteRoomKind.Quarters:
                Jars(JarKind.Supply, 1);
                Jars(rng.Next(2) == 0 ? JarKind.Craft : JarKind.Farm, 1);
                Put(BlockIds.LooseSticks);
                Put(BlockIds.LooseSticks);
                break;
            case SiteRoomKind.Cistern:
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    b.Set(m.X + dx, y - 1, m.Z + dz, BlockIds.Water);
                    b.Set(m.X + dx, y - 2, m.Z + dz, BlockIds.BrickWall); // sonst hinge das Wasser über einer Höhle
                }
                Jars(JarKind.Supply, 1);
                break;
            case SiteRoomKind.Collapsed:
                Jars(rng.Next(2) == 0 ? JarKind.Ore : JarKind.Craft, 1 + rng.Next(2));
                for (int dz = -m.HalfZ; dz <= m.HalfZ; dz++)
                for (int dx = -m.HalfX; dx <= m.HalfX; dx++)
                {
                    if (System.Math.Abs(dx) < 2 || System.Math.Abs(dz) < 2 || b.Get(m.X + dx, y, m.Z + dz) != BlockIds.Air) continue; // die Gänge bleiben frei
                    double roll = rng.NextDouble();
                    if (roll < 0.14) b.Set(m.X + dx, y, m.Z + dz, BlockIds.Gravel);
                    else if (roll < 0.3) b.Set(m.X + dx, y, m.Z + dz, BlockIds.LooseStones);
                }
                break;
            case SiteRoomKind.Machines:
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++) b.Set(m.X + dx, y - 1, m.Z + dz, BlockIds.BrickWall);
                if (versetzer) // sonst steht nur noch der Sockel
                {
                    b.Set(m.X, y, m.Z, ExploreIds.Versetzer(VersetzerState.Broken));
                    device = new BlockPos(m.X, y, m.Z);
                }
                Jars(JarKind.Tech, 2);
                break;
            case SiteRoomKind.Vault:
                Put(RuinChests.Id(epoch, true));
                Jars(JarKind.Treasure, 2);
                break;
        }
    }

    // ---------------- Gewölbe ----------------

    private ExploreSite? ComputeVault(int cx, int cz)
    {
        var rng = new Random(unchecked((int)Hashing.Hash(Seed, cx, VaultSalt, cz)));
        if (rng.NextDouble() >= VaultChance) return null;
        int hx = 2 + rng.Next(2), hz = 2 + rng.Next(2), height = 3 + rng.Next(2);
        int x = cx * VaultCell + 8 + rng.Next(VaultCell - 16), z = cz * VaultCell + 8 + rng.Next(VaultCell - 16);
        int extra = rng.Next(16);
        if (NearStart(x, z, 32)) return null;
        int low = System.Math.Min(LowestGround(x, z, 6), GroundAt(x, z).Height), floor = low - VaultDepth - extra;
        if (floor < 14) return null;
        // nicht in eine Anlage hinein
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int sx = x + dx * (hx + 2), sz = z + dz * (hz + 2);
            if (SiteOfCell(FloorDiv(sx, SiteCell), FloorDiv(sz, SiteCell)) is { } site && sx >= site.X0 && sx < site.X0 + site.SizeX && sz >= site.Z0 && sz < site.Z0 + site.SizeZ)
                return null;
        }
        int x0 = x - hx - 1, z0 = z - hz - 1, y0 = floor - 1;
        var b = new SiteBuilder(x0, y0, z0, 2 * hx + 3, height + 2, 2 * hz + 3);
        b.Carve(x - hx, floor, z - hz, x + hx, floor + height - 1, z + hz);
        b.Shell((wx, wy, wz, isFloor, _) => Hashing.Unit(Seed, wx, WallSalt + wy, wz) < 0.3 ? BlockIds.DryStoneWall
            : isFloor ? BlockIds.Gravel : BlockIds.DryStoneWall);
        (int X, int Z)[] corners = [(x - hx, z - hz), (x + hx, z - hz), (x - hx, z + hz), (x + hx, z + hz)];
        for (int i = 3; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (corners[i], corners[j]) = (corners[j], corners[i]);
        }
        int jars = 2 + rng.Next(3);
        for (int i = 0; i < jars; i++)
        {
            var kind = rng.Next(12) switch { 0 => JarKind.Treasure, < 3 => JarKind.Craft, < 5 => JarKind.Ore, 5 or 6 => JarKind.Tool, 7 or 8 => JarKind.Farm, _ => JarKind.Supply };
            b.Set(corners[i].X, floor, corners[i].Z, ExploreIds.Jar(kind));
        }
        if (jars < 4 && rng.NextDouble() < 0.35) b.Set(corners[jars].X, floor, corners[jars].Z, RuinChests.Id(ExploreEpoch(x, z), false));
        return new ExploreSite
        {
            X = x, Z = z, Floor = floor, X0 = x0, Y0 = y0, Z0 = z0, SizeX = 2 * hx + 3, SizeY = height + 2, SizeZ = 2 * hz + 3, Blocks = b.Blocks,
            Rooms = [new SiteRoom(SiteRoomKind.Niche, x - hx, z - hz, x + hx, z + hz, height, floor)],
        };
    }

    // ---------------- Krüge in Höhlen ----------------

    /// <summary>Selten stehen auf dem Boden einer Höhle ein oder zwei Krüge.</summary>
    private bool ApplyCaches(Chunk chunk)
    {
        var o = chunk.Pos.Origin;
        var rng = new Random(unchecked((int)Hashing.Hash(Seed, chunk.Pos.X, CacheSalt + chunk.Pos.Y, chunk.Pos.Z)));
        if (rng.NextDouble() >= CacheChance) return false;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            int lx = rng.Next(S), lz = rng.Next(S), from = rng.Next(S - 1) + 1;
            var top = GroundAt(o.X + lx, o.Z + lz).Height - CacheDepth;
            for (int ly = from; ly >= 1; ly--)
            {
                if (o.Y + ly >= top || chunk.Get(lx, ly, lz) != BlockIds.Air) continue;
                ushort below = chunk.Get(lx, ly - 1, lz);
                if (!BlockRegistry.IsSolid(below) || BlockRegistry.Get(below).Material != BlockMaterial.Stone || InSite(o.X + lx, o.Y + ly, o.Z + lz)) continue;
                var kind = rng.Next(8) switch { 0 => JarKind.Craft, < 3 => JarKind.Ore, 3 => JarKind.Tool, 4 => JarKind.Farm, _ => JarKind.Supply };
                chunk.Set(lx, ly, lz, ExploreIds.Jar(kind));
                if (lx + 1 < S && rng.Next(3) == 0 && chunk.Get(lx + 1, ly, lz) == BlockIds.Air && BlockRegistry.IsSolid(chunk.Get(lx + 1, ly - 1, lz)))
                    chunk.Set(lx + 1, ly, lz, ExploreIds.Jar(JarKind.Supply));
                return true;
            }
        }
        return false;
    }
}
