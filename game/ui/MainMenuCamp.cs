using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Der Lagerplatz am See, der hinter dem Hauptmenü steht: Gelände, Hütte, Feuer und Wald aus den Blöcken des Spiels, ohne Server und ohne Welterzeugung.
/// Nur Daten, läuft im Hintergrund. Die Stelle der Kamera ist der Ursprung; <see cref="Depth"/> zählt von dort in Blickrichtung, <see cref="Side"/>
/// nach rechts. So lässt sich das Bild wie eine Bühne einrichten. Nur was die Kamera sehen kann, gibt es wirklich.
/// </summary>
public sealed class MenuCamp
{
    /// <summary>Blickrichtung: so weit (Bogenmaß) südlich von Westen, damit das Abendrot über dem See in der Bildmitte liegt.</summary>
    public const double Heading = 20 * Math.PI / 180;

    /// <summary>Oberster fester Block des Lagerplatzes.</summary>
    public const int Ground = Sea + 2;

    private const int Sea = WorldConstants.SeaLevel, Reach = 160, Bottom = 3, Top = 5; // Bottom, Top: Chunks mit Gelände und Bäumen
    private const long Seed = 40417;

    private static readonly double Fx = -Math.Cos(Heading), Fz = Math.Sin(Heading);

    private readonly PerlinNoise _wide = new(Seed), _fine = new(Seed + 1);
    private readonly Dictionary<ChunkPos, byte[]> _tones = [], _litter = [];

    private MenuCamp() { }

    public ChunkMap World { get; } = new();

    /// <summary>Alle Chunks, die Flächen haben können, die nächsten zuerst.</summary>
    public List<ChunkPos> Shown { get; } = [];

    /// <summary>Alles, was brennt (Lagerfeuer, Fackeln).</summary>
    public List<BlockPos> Fires { get; } = [];

    /// <summary>Was an Gestellen hängt und am Boden steht.</summary>
    public List<(BlockPos At, ItemStack[] Items)> Goods { get; } = [];

    /// <summary>Das Lagerfeuer, der Sitz davor und die Richtung, in die man dort schaut (0–3).</summary>
    public BlockPos Fire { get; } = new(-11, Ground + 1, 4);
    public BlockPos Seat { get; } = new(-11, Ground + 1, 6);
    public int Facing => 0;

    /// <summary>Die Türöffnung der Hütte, die Stelle im First, an der ihr Rauch abzieht, und die Fenster (wahr: Scheibe längs X).</summary>
    public BlockPos Door { get; } = new(-18, Ground + 1, 13);
    public BlockPos Vent { get; } = new(-22, Ground + 7, 13);
    public List<(BlockPos At, bool AlongX)> Panes { get; } = [];

    /// <summary>Tiere der Hütte: Art, Stelle (steht auf dem Boden der Säule) und wohin sie schauen.</summary>
    public (EntityKind Kind, double X, double Z, double Yaw)[] Animals { get; } =
        [(EntityKind.Chicken, -10.2, 8.8, 0.6), (EntityKind.Chicken, -11.4, 10.3, 2.4), (EntityKind.Goat, -12.6, 14.4, -0.5)];

    public double FloorAt(double x, double z) => Surface((int)Math.Floor(x), (int)Math.Floor(z)) + 1;

    /// <summary>Wo das Boot liegt (Mitte) und wohin sein Bug zeigt.</summary>
    public (double X, double Z, double Yaw) Boat => (-39.0, 10.2, 1.15);

    public static double Depth(double x, double z) => x * Fx + z * Fz;
    public static double Side(double x, double z) => -x * Fz + z * Fx;

    public static MenuCamp Build()
    {
        var camp = new MenuCamp();
        camp.Land();
        camp.Woods();
        camp.Hut();
        camp.Yard();
        camp.Shore();
        camp.Meadow();
        foreach (var chunk in camp.World.All) chunk.Compact();
        return camp;
    }

    // ---------------- Gelände ----------------

    /// <summary>Kurve durch Stützstellen (Seite, Tiefe), dazwischen weich.</summary>
    private static double Curve((double S, double D)[] points, double s)
    {
        if (s <= points[0].S) return points[0].D;
        for (int i = 1; i < points.Length; i++)
        {
            if (s > points[i].S) continue;
            double t = (s - points[i - 1].S) / (points[i].S - points[i - 1].S);
            return points[i - 1].D + (points[i].D - points[i - 1].D) * t * t * (3 - 2 * t);
        }
        return points[^1].D;
    }

    /// <summary>Diesseitiges und jenseitiges Ufer: in welcher Tiefe der See beginnt und endet.</summary>
    private static readonly (double, double)[] Near = [(-60, 96), (-30, 66), (-16, 50), (-8, 42), (-3, 36), (0, 31), (2.5, 21), (5, 16.5), (9, 15), (14, 13.5), (21, 15), (31, 24), (43, 40), (60, 60)];
    private static readonly (double, double)[] Far = [(-60, 90), (-30, 92), (-10, 104), (6, 110), (18, 98), (30, 70), (44, 52), (60, 44)];

    private static double Smooth(double from, double to, double v)
    {
        double t = Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Wie weit die Stelle im See liegt (über null: Wasser), gemessen am diesseitigen und am jenseitigen Ufer.</summary>
    private (double Near, double Far) Lake(int x, int z)
    {
        double d = Depth(x + 0.5, z + 0.5), s = Side(x + 0.5, z + 0.5);
        double wobble = _fine.Noise(x / 6.0, z / 6.0) * 1.1 + _wide.Noise(x / 17.0, z / 17.0) * 2.4;
        return (d - Curve(Near, s) + wobble * Smooth(4, 14, Math.Abs(s) + Math.Max(0, d - 14)) + _fine.Noise(x / 3.1, z / 3.1) * 0.5, Curve(Far, s) - d + wobble * 1.6);
    }

    /// <summary>Oberster fester Block einer Säule.</summary>
    private int HeightAt(int x, int z)
    {
        var (near, far) = Lake(x, z);
        double water = Math.Min(near, far), d = Depth(x + 0.5, z + 0.5), s = Side(x + 0.5, z + 0.5);
        if (water > 0) return Sea - 1 - (int)Math.Min(5, water * 0.4);
        double land = -water, rough = _fine.Fbm(x / 13.0, z / 13.0, 2);
        if (near <= far) // diesseits: flacher Strand, der ebene Lagerplatz, dahinter steigt der Wald an; die Kamera steht auf einer kleinen Kuppe
        {
            double camp = Math.Min(2, land * 0.55);
            double woods = 9 * Smooth(15, 46, -s + rough * 5) + 6 * Smooth(24, 60, s + rough * 5);
            return Sea + (int)Math.Round(camp + woods + (woods > 0.5 ? rough * 1.6 : 0) + 1.2 * Smooth(5.5, 1.5, d));
        }
        // jenseits: bewaldete Hügel, weiter hinten ein höherer Rücken im Dunst
        double aside = Smooth(0.08, 0.6, Math.Abs(s) / Math.Max(1, d));
        double hills = 3 * Smooth(2, 20, land) + (7 + 15 * aside + 8 * _wide.Noise(x / 41.0 + 5, z / 41.0)) * Smooth(14, 52, land) + rough * 1.8 * Smooth(3, 12, land);
        return Sea + (int)Math.Round(Math.Min(1.5, land * 0.5) + Math.Max(0, hills));
    }

    private readonly Dictionary<(int, int), int[]> _heights = [];

    private int Surface(int x, int z) =>
        _heights.TryGetValue((x >> WorldConstants.ChunkShift, z >> WorldConstants.ChunkShift), out var h)
            ? h[(z & WorldConstants.ChunkMask) * WorldConstants.ChunkSize + (x & WorldConstants.ChunkMask)] : int.MinValue;

    /// <summary>Liegt ein Teil der Chunksäule im Blick? Auch bei sehr breiten Bildern, mit etwas Luft für die Fahrt der Kamera.</summary>
    private static bool InSight(int cx, int cz)
    {
        const int n = WorldConstants.ChunkSize;
        for (int i = 0; i < 25; i++)
        {
            double x = (cx + i % 5 / 4.0) * n, z = (cz + i / 5 / 4.0) * n, d = Depth(x, z), s = Side(x, z);
            if (d > -3 && d * d + s * s < Reach * Reach && Math.Abs(s) < d * 1.12 + 9) return true;
        }
        return false;
    }

    private void Land()
    {
        const int n = WorldConstants.ChunkSize, range = Reach / n + 1;
        var seen = new HashSet<(int X, int Z)>();
        for (int cz = -range; cz <= range; cz++)
        for (int cx = -range; cx <= range; cx++)
            if (InSight(cx, cz)) seen.Add((cx, cz));
        // der Flächenbau braucht ringsum alle Nachbarn
        var all = seen.SelectMany(c => Enumerable.Range(0, 9).Select(i => (X: c.X + i % 3 - 1, Z: c.Z + i / 3 - 1))).Distinct().ToArray();
        var columns = new (int[] Heights, Chunk[] Chunks)[all.Length];
        Parallel.For(0, all.Length, i => columns[i] = Column(all[i].X, all[i].Z));
        for (int i = 0; i < all.Length; i++)
        {
            _heights[all[i]] = columns[i].Heights;
            foreach (var chunk in columns[i].Chunks) World.PutChunk(chunk);
        }
        foreach (var (cx, cz) in seen)
        for (int cy = Bottom; cy <= Top; cy++)
            Shown.Add(new ChunkPos(cx, cy, cz));
        Shown.Sort((a, b) => Away(a).CompareTo(Away(b)));

        static double Away(ChunkPos p) => Math.Pow(p.X + 0.5, 2) + Math.Pow(p.Z + 0.5, 2) + 0.1 * p.Y;
    }

    private (int[], Chunk[]) Column(int cx, int cz)
    {
        const int n = WorldConstants.ChunkSize;
        var heights = new int[n * n];
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
            heights[z * n + x] = HeightAt(cx * n + x, cz * n + z);
        var chunks = new List<Chunk> { new(new ChunkPos(cx, Bottom - 1, cz), BlockIds.Stone) };
        for (int cy = Bottom; cy <= Top + 1; cy++)
        {
            var chunk = new Chunk(new ChunkPos(cx, cy, cz));
            int y0 = cy * n;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int h = heights[z * n + x], top = Math.Max(h, Sea);
                for (int y = y0; y < y0 + n && y <= top; y++) chunk.Set(x, y - y0, z, Material(cx * n + x, y, cz * n + z, h));
            }
            chunks.Add(chunk);
        }
        // ein kühler, feuchter Sommer am See: sattes Gras, kein trockenes Gelb
        byte[] tones = new byte[n * n];
        chunks[1].Climate = ColumnClimate.Build(cx, cz, (_, _) => 10, (_, _) => 158, (x, z) => 0, tones);
        for (int i = 2; i < chunks.Count; i++) chunks[i].Climate = chunks[1].Climate;
        return (heights, [.. chunks]);
    }

    private ushort Material(int x, int y, int z, int h)
    {
        if (y > h) return BlockIds.Water;
        if (h >= Sea + 1) return y == h ? Soil.Grass(3) : y > h - 3 ? Soil.Dirt(2) : BlockIds.Stone;
        double r = _fine.Noise(x / 4.0 + 9, z / 4.0);
        return y < h - 2 ? BlockIds.Stone : r > 0.12 ? BlockIds.Gravel : BlockIds.Sand;
    }

    // ---------------- Wald ----------------

    private static double Dice(int x, int k, int z) => Hashing.Unit(Seed, x, k, z);

    /// <summary>Ein paar Bäume je Art, danach nur noch abgesetzt: Aus dieser Entfernung fällt es nicht auf, und es spart fast die ganze Zeit.</summary>
    private static List<(int Dx, int Dy, int Dz, ushort Id)>[] Nursery(TreeKind kind, double from, double to, int count)
    {
        var trees = new List<(int, int, int, ushort)>[count];
        Parallel.For(0, count, i => trees[i] = Trees.Shape(new TreePlan(kind, from + (to - from) * i / Math.Max(1, count - 1), Hashing.Hash(Seed, i, (int)kind, 7)),
            (x, y, z) => Hashing.Unit(Seed + i, x, y, z)));
        return trees;
    }

    private void Woods()
    {
        var pines = Nursery(TreeKind.Pine, 0.3, 0.75, 8);
        var saplings = Nursery(TreeKind.Pine, 0.02, 0.32, 8);
        var birches = Nursery(TreeKind.Birch, 0.05, 0.5, 6);
        var oaks = Nursery(TreeKind.Oak, 0.1, 0.55, 5);

        // von Hand gesetzt: was das Bild links und rechts rahmt
        Plant(saplings[7], -33, 17);
        Plant(saplings[5], -30, 20);
        Plant(saplings[6], -27, 22);
        Plant(pines[4], -17, 25); // ganz links nur Nadelbäume: Helles Laub sähe im Feuerschein gelb aus
        Plant(pines[7], -23, 31);
        Plant(saplings[7], -9, 19);

        const int cell = 5;
        for (int j = -Reach / cell; j <= Reach / cell; j++)
        for (int i = -Reach / cell; i <= Reach / cell; i++)
        {
            int x = i * cell + (int)(Dice(i, 1, j) * cell), z = j * cell + (int)(Dice(i, 2, j) * cell);
            int h = Surface(x, z);
            if (h < Sea + 1) continue;
            double d = Depth(x, z), s = Side(x, z), thick = 0.66 + 0.6 * _wide.Noise(x / 19.0, z / 19.0);
            if (d < 28 && s < 26 && s > -26 || d < 52 && s > -14 - Math.Max(0, d - 26) * 0.2 && s < 20) continue; // Lagerplatz, Wiese und Ufer bleiben frei
            if (Dice(i, 3, j) > thick) continue;
            double kind = Dice(i, 4, j), size = Dice(i, 5, j);
            bool small = d > 50 || s > 0; // drüben und rechts niedrig, damit der Himmel frei bleibt
            var kinds = kind < 0.74 ? small ? saplings : pines : kind < 0.88 ? birches : oaks;
            Plant(kinds[(int)(size * kinds.Length * (small ? 0.75 : 1))], x, z);
        }
    }

    private void Plant(List<(int Dx, int Dy, int Dz, ushort Id)> tree, int x, int z)
    {
        int h = Surface(x, z);
        if (h == int.MinValue) return;
        foreach (var (dx, dy, dz, id) in tree)
        {
            var at = new BlockPos(x + dx, h + 1 + dy, z + dz);
            if (World.GetBlock(at) is BlockIds.Air) World.SetBlock(at, id);
        }
        byte tone = (byte)(1 + (int)(Dice(x, 6, z) * 30.9));
        for (int j = -5; j <= 5; j++)
        for (int i = -5; i <= 5; i++)
        {
            if (i * i + j * j > 30) continue;
            Climate(x + i, z + j, 3, tone);
            Climate(x + i, z + j, 2, (byte)(200 - 5 * (i * i + j * j)));
        }
    }

    /// <summary>Ein Wert der Säule in den Klimadaten: 2 Laubstreu, 3 Ton des Baums (<see cref="ColumnClimate"/>).</summary>
    private void Climate(int x, int z, int layer, byte value)
    {
        const int n = WorldConstants.ChunkSize, m = WorldConstants.ChunkMask;
        if (World.GetChunk(new BlockPos(x, Sea, z).Chunk)?.Climate is { } data) data[layer * n * n + (z & m) * n + (x & m)] = value;
    }

    // ---------------- Hütte ----------------

    private void Set(int x, int y, int z, ushort id) => World.SetBlock(new BlockPos(x, Ground + 1 + y, z), id);

    /// <summary>
    /// Fachwerk mit Lehm unter einem Strohdach, das ringsum übersteht. Der Giebel mit der offenen Tür zeigt zur Kamera, drinnen brennt Licht. Der Boden
    /// liegt auf Höhe des Lagers (y = 0 ist der erste Block darüber).
    /// </summary>
    private void Hut()
    {
        const int x0 = -24, x1 = -18, z0 = 11, z1 = 15, high = 3, door = 13;
        ushort Wall(TimberPattern p) => Masonry.Timber(null, p);
        for (int x = x0 - 2; x <= x1 + 2; x++)
        for (int z = z0 - 2; z <= z1 + 2; z++)
        {
            for (int y = 0; y < 12; y++) Set(x, y, z, BlockIds.Air);
            bool inside = x >= x0 && x <= x1 && z >= z0 && z <= z1;
            Set(x, -1, z, inside ? BlockIds.Planks : Soil.Grass(3));
            Set(x, -2, z, Soil.Dirt(2));
            if (!inside) continue;
            bool ex = x == x0 || x == x1, ez = z == z0 || z == z1;
            if (!ex && !ez) continue;
            for (int y = 0; y < high; y++)
            {
                int along = ex ? z - z0 : x - x0, last = ex ? z1 - z0 : x1 - x0;
                Set(x, y, z, ex && ez ? BlockIds.LogPlaced : y == 0 ? BlockIds.DryStoneWall
                    : Wall(y == 1 && along == 1 ? TimberPattern.BraceRight : y == 1 && along == last - 1 ? TimberPattern.BraceLeft : TimberPattern.Frame));
            }
        }
        // Satteldach: First längs X, an den Traufen und an den Giebeln ein Block Überstand
        int a = z0 - 1, b = z1 + 1;
        for (int y = high - 1; a <= b; a++, b--, y++)
        {
            for (int x = x0 - 1; x <= x1 + 1; x++)
                if (a == b) Set(x, y, a, Roofs.Ridge(RoofKind.Thatch, 0));
                else
                {
                    Set(x, y, a, Roofs.Slope(RoofKind.Thatch, 2));
                    Set(x, y, b, Roofs.Slope(RoofKind.Thatch, 0));
                }
            if (y < high) continue;
            for (int z = a + 1; z < b; z++)
            {
                var brace = b - a == 2 ? TimberPattern.Cross : z == a + 1 ? TimberPattern.BraceRight : z == b - 1 ? TimberPattern.BraceLeft : TimberPattern.Frame;
                Set(x0, y, z, Wall(brace));
                Set(x1, y, z, Wall(brace));
            }
        }
        Set(x1, 0, door, Doors.Make(BlockIds.CrudeDoor, 1, true, false));
        Set(x1, 1, door, Doors.Make(BlockIds.CrudeDoor, 1, true, true));
        Pane(x1, 12, false);
        Pane(-20, z0, true);
        Pane(-22, z0, true);
        Light(-19, 1, 12, Lamps.WallTorch(BlockIds.Torch, 0));
        Light(-22, 1, 13, Lamps.WallTorch(BlockIds.Torch, 3));
        Set(-21, 0, 12, Furniture.WoodTable);
        Set(-22, 0, 14, BlockIds.StrawBag);
        // draußen: Fackel neben der Tür, Feuerholz an der Wand zum See, Gefäße
        Light(x1 + 1, 1, 14, Lamps.WallTorch(BlockIds.Torch, 3));
        for (int x = -23; x <= -21; x++) Set(x, 0, z0 - 1, x == -21 ? Piles.Block(20) : BlockIds.FirewoodPile);
        Set(-23, 1, z0 - 1, Piles.Block(16));
        Set(x1 + 1, 0, 15, BlockIds.Vessel);
        Set(x1 + 1, 0, 11, BlockIds.Vessel);
    }

    private void Pane(int x, int z, bool alongX)
    {
        Set(x, 1, z, (ushort)(Glazing.Lattice + (alongX ? 0 : 1)));
        Panes.Add((new BlockPos(x, Ground + 2, z), alongX));
    }

    private void Light(int x, int y, int z, ushort id)
    {
        Set(x, y, z, id);
        Fires.Add(new BlockPos(x, Ground + 1 + y, z));
    }

    // ---------------- Lager ----------------

    private void Yard()
    {
        // ausgetretener Boden ums Feuer und zur Tür
        for (int z = -4; z <= 14; z++)
        for (int x = -20; x <= -4; x++)
        {
            if (Surface(x, z) != Ground) continue;
            double fire = Math.Sqrt(Math.Pow(x - Fire.X, 2) + Math.Pow((z - Fire.Z - 0.6) * 0.85, 2)), path = z > 5 && z < 14 && x > -18 ? Math.Abs(x - (-11 - (z - 5) * 0.75)) * 1.5 + 0.9 : 99;
            double near = Math.Min(fire, path);
            if (near + Dice(x, 11, z) * 1.5 < 2.1) Set(x, -1, z, Soil.Dirt(1));
            else if (near < 3.6) Climate(x, z, 2, (byte)(210 - 80 * Math.Max(0, near - 1.6))); // ringsum welkes Gras und Streu, damit die Erde nicht mit einer Kante aufhört
        }
        Light(Fire.X, 0, Fire.Z, BlockIds.CampfireLit);
        Set(Seat.X, 0, Seat.Z, Furniture.Stump);
        Set(Fire.X, 0, Fire.Z - 2, Furniture.Bench);
        // Trockengestell mit Fisch am Ufer
        for (int i = 0; i < 2; i++)
        {
            Set(-15, 0, 2 + i, Larder.DryRack(1, i > 0, i < 1));
            Goods.Add((new BlockPos(-15, Ground + 1, 2 + i), i == 0
                ? [new(Fishes.Get(FishKind.Trout).Item, 1), new(ItemIds.RawMeat, 2), new(ItemIds.RawFillet, 2), new(Fishes.Get(FishKind.Trout).Item, 1)]
                : [new(ItemIds.RawFillet, 2), new(Fishes.Get(FishKind.Trout).Item, 1), new(ItemIds.RawPoultry, 2), new(ItemIds.RawFillet, 1)]));
        }
    }

    // ---------------- Ufer ----------------

    private void Shore()
    {
        // Steg aus Planken auf Pfählen, am Ende eine Laterne
        for (int x = -24; x <= -14; x++)
        for (int z = -4; z <= -3; z++)
        {
            int h = Surface(x, z);
            if (h >= Ground) continue;
            World.SetBlock(new BlockPos(x, Sea + 1, z), Shapes.Slab(0));
            if (x % 4 != 0) continue;
            for (int y = h + 1; y <= Sea; y++) World.SetBlock(new BlockPos(x, y, z), BlockIds.LogPlaced);
        }
        for (int z = -40; z <= 40; z++)
        for (int x = -60; x <= 4; x++)
        {
            double s = Side(x, z), d = Depth(x, z), dice = Dice(x, 8, z);
            if (d > 48 || s > -9 && s < 7 && d < 34) continue; // vor dem Feuer bleibt der See frei
            int h = Surface(x, z);
            double bed = _wide.Noise(x / 7.0, z / 7.0 + 3);
            if (h == Sea - 1 && bed > -0.05 && dice < 0.7) World.SetBlock(new BlockPos(x, Sea + 1, z), bed > 0.2 ? BlockIds.CattailInWater : BlockIds.ReedInWater);
            else if (h == Sea && bed > 0.05 && dice < 0.4) World.SetBlock(new BlockPos(x, Sea + 1, z), bed > 0.2 ? BlockIds.Cattail : BlockIds.Reed);
            else if (h is < Sea - 1 and > Sea - 4 && bed > 0.12 && dice < 0.3) World.SetBlock(new BlockPos(x, Sea + 1, z), dice < 0.05 ? BlockIds.WaterLilyBloom : BlockIds.WaterLily);
        }
    }

    // ---------------- Wiese ----------------

    private void Meadow()
    {
        for (int z = -70; z <= 70; z++)
        for (int x = -90; x <= 6; x++)
        {
            int h = Surface(x, z);
            double d = Depth(x, z), s = Side(x, z);
            if (h < Sea || d < -2 || d > 80) continue;
            var at = new BlockPos(x, h + 1, z);
            if (World.GetBlock(at) != BlockIds.Air) continue;
            if (d > 19 && s > -1 && s < 6 || Animals.Any(a => Math.Abs(a.X - x - 0.5) < 1.1 && Math.Abs(a.Z - z - 0.5) < 1.1)) continue; // Blick auf das Boot und die Tiere
            double dice = Dice(x, 9, z), lush = _fine.Noise(x / 5.0, z / 5.0 + 20), near = Smooth(7.5, 4.5, d);
            if (!Soil.IsGrass(World.GetBlock(at.Offset(0, -1, 0))))
            {
                if (dice < 0.05) World.SetBlock(at, dice < 0.03 ? BlockIds.LooseStones : BlockIds.Driftwood);
                continue;
            }
            double fire = Math.Pow(x - Fire.X, 2) + Math.Pow(z - Fire.Z, 2);
            if (fire < 5 || fire < 14 && x > Fire.X - 1) continue; // zur Kamera hin bleibt der Blick auf das Feuer frei
            double grass = 0.34 + 0.45 * lush + 0.3 * near;
            if (dice < grass * 0.8) World.SetBlock(at, BlockIds.TallGrass);
            else if (dice < grass * 0.8 + 0.05 + 0.08 * near) World.SetBlock(at, d < 5 ? BlockIds.TallGrass : lush > 0 ? BlockIds.Fern : BlockIds.Shrub); // dicht vor der Kamera nur Halme
            else if (dice > 0.965) World.SetBlock(at, (ushort)(BlockIds.Flower0 + (int)(Dice(x, 10, z) * 6)));
        }
    }
}
