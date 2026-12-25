using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Gruppe „Pflanzen, Samen und lose Dinge“ statt ausgestanzter Bilder; die Verteilung auf die Gruppen und der Zwischenspeicher stehen in
/// <c>Models.ItemForms.cs</c>. Diese Datei hat die Pflanzen (Blumen, Farn, Gebüsch, Gras, Pilze, Blätter, Kristalle, Setzlinge, Ranken), dazu die Liste aller
/// Gegenstände der Gruppe; Samen, gemeißelte Stücke und lose Brocken stehen in <c>Models.FormsPlantSeeds.cs</c>, die Maschinenteile (Achse, Räder, Rotoren, Zahnräder)
/// in <c>Models.FormsPlantMachines.cs</c>, die Kacheln in <c>TextureAtlas.FormsPlant.cs</c>.
/// <para>Gebaut wird in Pixeln von der Blockecke (Mitte 8 | 8 | 8), die Vorderseite zeigt nach +Z. Eine Pflanze besteht aus mehreren Stängeln (oder Wedeln, Halmen), die
/// vom selben Fußpunkt aus ein Stück geneigt und um die Senkrechte gedreht sind (<see cref="PfLean"/>); Blüten und Hüte sitzen auf den berechneten Spitzen
/// (<see cref="PfTip"/>). Die Blätter mit durchsichtigem Rand (Farn, Großblatt, Bromelie, Kürbisblätter) sind dünne, waagerecht gebaute Plättchen (<see cref="PfLeaf"/>), deren Kachel
/// für eine feste Lage in X und Z gemalt ist; sie werden nie seitwärts verschoben, nur um ihren Fußpunkt gedreht und in der Höhe verschoben. Alles wird zuletzt in die Mitte des Blocks
/// gerückt (<see cref="PfCenter"/>), damit der Gegenstand am Boden nicht taumelt und in der Hand mittig sitzt.</para>
/// </summary>
public static partial class Models
{
    private static IReadOnlyList<ushort>? _plantFormIds;

    /// <summary>Die Gegenstände dieser Gruppe, die eine eigene Form haben (für Tests und den Probeschritt am Boden).</summary>
    public static IReadOnlyList<ushort> PlantFormIds => _plantFormIds ??= PfIds();

    /// <summary>Die Sorten Samen in der Reihenfolge ihrer Kacheln (<see cref="PlantParts.Seed0"/> plus die Stelle in dieser Liste).</summary>
    private static readonly ushort[] PfSeedIds =
    [
        ItemIds.WheatSeeds, ItemIds.FlaxSeeds, ItemIds.CarrotSeeds, ItemIds.OnionSeeds, ItemIds.TurnipSeeds, ItemIds.RyeSeeds, ItemIds.CabbageSeeds,
        ItemIds.ParsnipSeeds, ItemIds.SoybeanSeeds, ItemIds.PeanutSeeds, ItemIds.AmaranthSeeds, ItemIds.SunflowerSeeds, ItemIds.RiceSeeds, ItemIds.PumpkinSeeds,
        ItemIds.FennelSeeds, ItemIds.LicoriceSeeds,
    ];

    private static List<ushort> PfIds()
    {
        var ids = new List<ushort>();
        for (int i = 0; i < BlockIds.FlowerKinds; i++) ids.Add((ushort)(BlockIds.Flower0 + i));
        ids.AddRange([BlockIds.Fern, BlockIds.Shrub, BlockIds.Mushroom0, (ushort)(BlockIds.Mushroom0 + 1), BlockIds.BigLeaf, BlockIds.Bromeliad, BlockIds.Vine,
            BlockIds.Quartz, BlockIds.QuartzHanging, BlockIds.Amethyst, BlockIds.AmethystHanging, BlockIds.TallGrass, BlockIds.TallGrassCut,
            BlockIds.BerryBush, BlockIds.BerryBushRipe, BlockIds.Sapling, BlockIds.TreeSeedling]);
        for (int i = 0; i < 5; i++) ids.Add((ushort)(BlockIds.PumpkinVine0 + i));
        ids.AddRange(PfSeedIds);
        ids.AddRange([ItemIds.OakSeed, ItemIds.CassavaSeeds]);
        ids.AddRange(Chiseled.Materials.Except(LaidLogs.Blocks).Select(Chiseled.Of));
        ids.AddRange([BlockIds.LooseFlint, BlockIds.LooseStones, BlockIds.LooseCopper, BlockIds.LooseTin, BlockIds.LooseIron, BlockIds.LooseSticks,
            BlockIds.Axle, BlockIds.WaterWheel, BlockIds.Windmill, BlockIds.WindmillLarge, BlockIds.AngledGear, BlockIds.LargeGear,
            Minerals.LooseMalachite, Minerals.LooseLimonite, Minerals.LooseLignite, Minerals.LooseZinc, Minerals.LooseBismuth, Minerals.LooseMagnetite,
            Minerals.LoosePyrite, Minerals.LooseCerussite]);
        ids.AddRange(Rocks.All.Skip(1).Select(Rocks.LooseOf));
        ids.AddRange(TreeSeedItems.Ids);
        foreach (var kind in TreeSeeds.Kinds) ids.AddRange(((ushort[])[TreeSeeds.SaplingOf(kind), TreeSeeds.SeedlingOf(kind)]).Where(id => id != 0));
        return ids;
    }

    private static List<ModelBox>? BuildPlant(ushort id)
    {
        List<ModelBox>? list = null;
        int centering = 0; // 0 in alle Richtungen in die Mitte rücken, 1 nur in der Höhe (Blätter, deren Kachel an der Lage in X und Z hängt)
        switch (id)
        {
            case >= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds: list = PfFlower(id - BlockIds.Flower0); break;
            case BlockIds.Fern: list = PfFern(); centering = 1; break;
            case BlockIds.Shrub: list = PfBush(false, false); break;
            case BlockIds.BerryBush: list = PfBush(true, false); break;
            case BlockIds.BerryBushRipe: list = PfBush(true, true); break;
            case BlockIds.Mushroom0: list = PfMushroom(false); break;
            case BlockIds.Mushroom0 + 1: list = PfMushroom(true); break;
            case BlockIds.BigLeaf: list = PfBigLeafPlant(); centering = 1; break;
            case BlockIds.Bromeliad: list = PfBromeliad(); centering = 1; break;
            case BlockIds.Vine: list = PfHangingVine(); break;
            case BlockIds.Quartz: list = PfCrystals(false, false); break;
            case BlockIds.QuartzHanging: list = PfCrystals(false, true); break;
            case BlockIds.Amethyst: list = PfCrystals(true, false); break;
            case BlockIds.AmethystHanging: list = PfCrystals(true, true); break;
            case BlockIds.TallGrass: list = PfTallGrass(); break;
            case BlockIds.TallGrassCut: list = PfCutGrass(); break;
            case BlockIds.Sapling: list = PfSapling(); break;
            case BlockIds.TreeSeedling: list = PfSeedling(); break;
            case >= BlockIds.PumpkinVine0 and <= BlockIds.PumpkinVine0 + 4: list = PfPumpkinVine(id - BlockIds.PumpkinVine0); centering = id == BlockIds.PumpkinVine0 ? 0 : 1; break;
            case ItemIds.OakSeed: list = PfAcorns(); break;
            case ItemIds.CassavaSeeds: list = PfCuttings(); break;
            case BlockIds.LooseStones: list = PfLooseStones(); break;
            case BlockIds.LooseCopper: list = PfLump(PlantParts.NuggetCopper); break;
            case BlockIds.LooseTin: list = PfLump(PlantParts.NuggetTin); break;
            case BlockIds.LooseIron: list = PfLump(PlantParts.NuggetIron); break;
            case Minerals.LooseMalachite: list = LumpOf(Minerals.Tile(Minerals.TileMalachiteLump)); break;
            case Minerals.LooseLimonite: list = LumpOf(Minerals.Tile(Minerals.TileLimoniteLump)); break;
            case Minerals.LooseLignite: list = LumpOf(Minerals.Tile(Minerals.TileLigniteLump)); break;
            case Minerals.LooseZinc: list = LumpOf(Minerals.Tile(Minerals.TileZincLump)); break;
            case Minerals.LooseBismuth: list = LumpOf(Minerals.Tile(Minerals.TileBismuthLump)); break;
            case Minerals.LooseMagnetite: list = LumpOf(Minerals.Tile(Minerals.TileMagnetiteLump)); break;
            case Minerals.LoosePyrite: list = LumpOf(Minerals.Tile2(Minerals.Tile2PyriteLump)); break;
            case Minerals.LooseCerussite: list = LumpOf(Minerals.Tile2(Minerals.Tile2CerussiteLump)); break;
            case BlockIds.LooseFlint: list = PfLooseFlint(); break;
            case BlockIds.LooseSticks: list = PfLooseSticks(); break;
            case BlockIds.Axle: list = PfAxle(); break;
            case BlockIds.WaterWheel: list = PfWaterWheel(); break;
            case BlockIds.Windmill: list = PfWindRotor(false); break;
            case BlockIds.WindmillLarge: list = PfWindRotor(true); break;
            case BlockIds.AngledGear: list = PfAngledGear(); break;
            case BlockIds.LargeGear: list = PfLargeGear(); break;
            default:
                if (Rocks.IsLoose(id)) list = PfLooseStones(BlockRegistry.Get(id).TileSide);
                else if (Chiseled.Is(id)) list = PfChiseled(id);
                else if (TreeSeeds.Is(id)) list = BuildTreeSprout(id);
                else if (PfSeedKind(id) is var kind and >= 0) list = PfSeedSack(kind);
                break;
        }
        if (list is null) return null;
        return PfCenter(list, centering == 0);
    }

    // ---------------- Bausteine ----------------

    private static int Pp(int part) => PlantParts.Tile(part);

    private static int PfStem => HealingParts.Tile(HealingParts.Stem);

    private static ModelBox PB(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, tile, end, TopTile: top);

    /// <summary>Quader, um (ox, oy, oz) gedreht: erst um X, dann um Y, dann um Z (Grad).</summary>
    private static ModelBox PR(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float rx, float ry, float rz, float ox, float oy, float oz,
        int end = -1, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, tile, end, rx, ry, rz, ox, oy, oz, TopTile: top);

    /// <summary>Quader um seine eigene Mitte (cx, cy, cz) mit den halben Maßen (hx, hy, hz), dort gedreht.</summary>
    private static ModelBox PC(float cx, float cy, float cz, float hx, float hy, float hz, int tile, float rx = 0, float ry = 0, float rz = 0, int end = -1, int top = -1) =>
        new(cx - hx, cy - hy, cz - hz, cx + hx, cy + hy, cz + hz, tile, end, rx, ry, rz, cx, cy, cz, TopTile: top);

    /// <summary>Hängt Quader ohne eigene Drehung an, zusammen um den Fußpunkt geneigt (nach +Z um <paramref name="tilt"/> Grad) und dann um die Senkrechte gedreht.</summary>
    private static void PfLean(List<ModelBox> into, IEnumerable<ModelBox> parts, float tilt, float yaw, float px, float py, float pz)
    {
        foreach (var p in parts) into.Add(p with { RotX = tilt, RotY = yaw, Ox = px, Oy = py, Oz = pz });
    }

    private static float PfRad(float degrees) => degrees * MathF.PI / 180;

    /// <summary>Wo die Spitze eines senkrechten Stücks der Länge h am Fußpunkt landet, wenn es mit <see cref="PfLean"/> geneigt wird.</summary>
    private static (float X, float Y, float Z) PfTip(float px, float py, float pz, float h, float tilt, float yaw)
    {
        float s = MathF.Sin(PfRad(tilt)), c = MathF.Cos(PfRad(tilt));
        return (px + h * s * MathF.Sin(PfRad(yaw)), py + h * c, pz + h * s * MathF.Cos(PfRad(yaw)));
    }

    /// <summary>Rückt alle Quader so, dass ihre Hülle in der Mitte des Blocks (8 | 8 | 8) liegt, Drehpunkte mit; ohne <paramref name="sideways"/> nur in der Höhe (die Kachel waagerechter Blätter hängt nicht von der Höhe ab).</summary>
    private static List<ModelBox> PfCenter(List<ModelBox> list, bool sideways = true)
    {
        var (x0, y0, z0, x1, y1, z1) = Bounds(list);
        float dx = sideways ? 8 - (x0 + x1) * 8 : 0, dy = 8 - (y0 + y1) * 8, dz = sideways ? 8 - (z0 + z1) * 8 : 0;
        return [.. list.Select(b => b with { X0 = b.X0 + dx, X1 = b.X1 + dx, Y0 = b.Y0 + dy, Y1 = b.Y1 + dy, Z0 = b.Z0 + dz, Z1 = b.Z1 + dz,
            Ox = b.Ox + dx, Oy = b.Oy + dy, Oz = b.Oz + dz })];
    }

    /// <summary>
    /// Ein Blatt mit durchsichtigem Rand: ein flacher Quader (0,5 Pixel dick), dessen breite Flächen oben und unten <paramref name="leaf"/> zeigen und dessen schmale Ränder die ganz
    /// durchsichtige Kachel tragen.
    /// </summary>
    private static ModelBox PfLeaf(float x0, float y, float z0, float x1, float z1, int leaf, float rx = 0, float ry = 0, float rz = 0, float ox = 0, float oy = 0, float oz = 0) =>
        new(x0, y, z0, x1, y + 0.5f, z1, Pp(PlantParts.Clear), -1, rx, ry, rz, ox, oy, oz, TopTile: leaf);

    /// <summary>Blütenblätter um eine Mitte: <paramref name="n"/> flache Blätter, die nach außen hochstehen (Schale) und reihum gedreht sind.</summary>
    private static void PfPetals(List<ModelBox> list, int tile, float tx, float ty, float tz, int n, float yaw0, float len, float width, float tiltUp)
    {
        for (int i = 0; i < n; i++)
            list.Add(PR(tx - width / 2, ty, tz + 0.2f, tx + width / 2, ty + 0.45f, tz + 0.2f + len, tile, -tiltUp, yaw0 + 360f * i / n, 0, tx, ty, tz));
    }

    // ---------------- Blumen ----------------

    /// <summary>
    /// Blume mit drei Stängeln aus einer Wurzel (zwei blühend, einer noch Knospe) und Blättern am Fuß. Art 0 Mohn (rote Schale mit dunkler Mitte), 1 Kornblume (blauer
    /// Stern), 2 Margerite (viele weiße Strahlen um Gold), 3 Hahnenfuß (kleine gelbe Schale), 4 Lavendel (Ähren), 5 Schafgarbe (flache Dolden).
    /// </summary>
    private static List<ModelBox> PfFlower(int kind)
    {
        if (kind == 4) return PfLavenderPlant();
        if (kind == 5) return PfYarrowPlant();
        var list = new List<ModelBox>();
        int[] petal = [Pp(PlantParts.PetalRed), Pp(PlantParts.PetalBlue), Pp(PlantParts.PetalWhite), Pp(PlantParts.PetalYellow)];
        int[] center = [Pp(PlantParts.CenterDark), Pp(PlantParts.CenterDark), Pp(PlantParts.CenterGold), Pp(PlantParts.CenterGold)];
        // Fußpunkt (x, z), Länge, Neigung, Drehung, groß?
        (float X, float Z, float H, float Tilt, float Yaw, bool Open)[] stems =
        [
            (8, 8, 10.5f, 0, 0, true),
            (7.4f, 8.5f, 8.2f, 18, 215, true),
            (8.7f, 7.6f, 6.6f, 20, 80, false),
        ];
        foreach (var (x, z, h, tilt, yaw, open) in stems)
        {
            PfLean(list, [PB(x - 0.4f, 2, z - 0.4f, x + 0.4f, 2 + h, z + 0.4f, PfStem)], tilt, yaw, x, 2, z);
            var (tx, ty, tz) = PfTip(x, 2, z, h, tilt, yaw);
            if (!open)
            {
                list.Add(PB(tx - 0.9f, ty - 0.4f, tz - 0.9f, tx + 0.9f, ty + 0.4f, tz + 0.9f, Pp(PlantParts.FoliageLight)));
                list.Add(PB(tx - 0.8f, ty + 0.4f, tz - 0.8f, tx + 0.8f, ty + 2.0f, tz + 0.8f, petal[kind]));
                continue;
            }
            float s = h > 9 ? 1 : 0.85f;
            switch (kind)
            {
                case 0: PfPetals(list, petal[0], tx, ty, tz, 4, 10, 3.0f * s, 3.4f * s, 38); break;
                case 1: PfPetals(list, petal[1], tx, ty, tz, 8, 0, 2.7f * s, 1.1f, 22); break;
                case 2: PfPetals(list, petal[2], tx, ty, tz, h > 9 ? 12 : 9, 5, 2.8f * s, 0.95f, 7); break;
                default: PfPetals(list, petal[3], tx, ty, tz, 5, 15, 2.1f * s, 2.2f * s, 42); break;
            }
            float c = kind == 0 ? 0.9f : kind == 1 ? 0.65f : kind == 2 ? 1.1f : 0.7f;
            list.Add(PB(tx - c, ty - 0.1f, tz - c, tx + c, ty + 0.85f, tz + c, center[kind]));
        }
        // Blätter am Fuß
        foreach (float yaw in new[] { 25f, 120f, 205f, 300f })
            list.Add(PR(7.55f, 2.0f, 7.75f, 8.45f, 6.6f, 8.25f, Pp(PlantParts.Grass), 52, yaw, 0, 8, 2, 8));
        return list;
    }

    /// <summary>Lavendel mit der Wurzel gezogen: drei graugrüne Stängel mit Ähren aus violetten Quirlen, am Fuß schmale Blätter; nicht gebunden.</summary>
    private static List<ModelBox> PfLavenderPlant()
    {
        var list = new List<ModelBox>();
        int leaf = HealingParts.Tile(HealingParts.Leaf), bud = HealingParts.Tile(HealingParts.LavenderBud);
        foreach (var (k, tilt, yaw) in new[] { (1.0f, 0f, 0f), (0.85f, 15f, 125f), (0.7f, 17f, 250f) })
        {
            float top = 2 + 7.6f * k;
            var unit = new List<ModelBox> { PB(7.7f, 2, 7.7f, 8.3f, top, 8.3f, leaf) };
            (float Half, float Y0, float Y1)[] whorls = [(0.95f, 0, 1.5f), (0.8f, 1.5f, 3.0f), (0.65f, 3.0f, 4.2f), (0.32f, 4.2f, 5.0f)];
            foreach (var (half, y0, y1) in whorls) unit.Add(PB(8 - half, top + y0 * k, 8 - half, 8 + half, top + y1 * k, 8 + half, bud));
            PfLean(list, unit, tilt, yaw, 8, 2, 8);
        }
        foreach (float yaw in new[] { 15f, 80f, 150f, 215f, 290f })
            list.Add(PR(7.7f, 2.0f, 7.8f, 8.3f, 6.2f, 8.2f, leaf, 58, yaw, 0, 8, 2, 8));
        return list;
    }

    /// <summary>Schafgarbe mit der Wurzel gezogen: drei Stängel mit flachen, cremeweißen Dolden und gefiederten Blättern am Fuß; nicht gebunden.</summary>
    private static List<ModelBox> PfYarrowPlant()
    {
        var list = new List<ModelBox>();
        int leaf = HealingParts.Tile(HealingParts.Leaf), head = HealingParts.Tile(HealingParts.YarrowHead), stem = PfStem;
        foreach (var (k, tilt, yaw) in new[] { (1.0f, 0f, 0f), (0.82f, 16f, 140f), (0.68f, 19f, 255f) })
        {
            float y = 2 + 9.0f * k;
            var unit = new List<ModelBox>
            {
                PB(7.65f, 2, 7.65f, 8.35f, y, 8.35f, stem),
                PB(5.9f, y, 5.9f, 10.1f, y + 1.1f, 10.1f, head),
                PB(6.5f, y + 1.1f, 6.7f, 8.1f, y + 1.7f, 8.3f, head),
                PB(8.2f, y + 1.1f, 8.6f, 9.8f, y + 1.7f, 10.0f, head),
            };
            PfLean(list, unit, tilt, yaw, 8, 2, 8);
        }
        foreach (float yaw in new[] { 10f, 75f, 140f, 210f, 280f })
        {
            list.Add(PR(7.4f, 2.0f, 7.7f, 8.6f, 5.8f, 8.3f, leaf, 55, yaw, 0, 8, 2, 8));
            list.Add(PR(7.0f, 3.0f, 7.7f, 9.0f, 3.5f, 8.3f, leaf, 55, yaw, 0, 8, 2, 8));
        }
        return list;
    }

    // ---------------- Farn, Gebüsch, Gras ----------------

    /// <summary>
    /// Farn: sieben gefiederte Wedel (flache Plättchen mit dem Umriss in der Kachel) wachsen aus einer Krone nach außen und oben, innen steiler, außen flacher, rundum
    /// verteilt. Die Plättchen liegen waagerecht und zeigen nach +Z; sie werden um ihren Fuß gehoben und gedreht, nie verschoben (die Kachel ist für diese Lage gemalt).
    /// </summary>
    private static List<ModelBox> PfFern()
    {
        var list = new List<ModelBox>();
        float[] yaw = [0, 52, 105, 158, 212, 262, 312], lift = [34, 58, 30, 50, 38, 62, 44];
        for (int i = 0; i < yaw.Length; i++)
            list.Add(PfLeaf(5.5f, 3.75f, 8, 10.5f, 15, Pp(PlantParts.Frond), -lift[i], yaw[i], 0, 8, 4.0f, 8));
        return list;
    }

    /// <summary>Ein Würfel Laub, um seine Mitte gedreht (<paramref name="rotY"/>, leicht gekippt).</summary>
    private static ModelBox PfCube(float cx, float cy, float cz, float size, float rotY, int tile, float rx = 0, float rz = 0) =>
        PC(cx, cy, cz, size / 2, size / 2, size / 2, tile, rx, rotY, rz);

    /// <summary>
    /// Gebüsch (Beerenstrauch, wenn <paramref name="berry"/>): ein Haufen gegeneinander verdrehter Laubwürfel auf kahlen Zweigen; der Beerenstrauch ist heller, luftiger
    /// und trägt reif rote Beeren.
    /// </summary>
    private static List<ModelBox> PfBush(bool berry, bool ripe)
    {
        var list = new List<ModelBox>();
        int leaf = Pp(berry ? PlantParts.FoliageLight : PlantParts.Foliage), bark = BlockRegistry.TileLogSide;
        // Zweige unten
        list.Add(PR(6.9f, 2.0f, 7.0f, 7.7f, 6.0f, 7.8f, bark, 8, 20, -10, 7.3f, 2, 7.4f, BlockRegistry.TileLogTop));
        list.Add(PR(8.4f, 2.0f, 8.4f, 9.2f, 6.2f, 9.2f, bark, -6, 40, 12, 8.8f, 2, 8.8f, BlockRegistry.TileLogTop));
        list.Add(PR(7.6f, 2.0f, 6.0f, 8.4f, 5.4f, 6.8f, bark, 14, 70, 4, 8, 2, 6.4f, BlockRegistry.TileLogTop));
        if (berry)
        {
            (float X, float Y, float Z, float S, float R)[] cubes =
            [
                (8, 6.8f, 8, 5.0f, 20), (5.3f, 6.2f, 7.4f, 4.0f, 55), (10.8f, 6.4f, 8.4f, 4.2f, 10), (7.6f, 6.0f, 10.8f, 3.8f, 35), (8.6f, 6.2f, 5.4f, 3.8f, 70),
                (6.6f, 9.4f, 7.6f, 3.4f, 40), (9.6f, 9.2f, 8.8f, 3.4f, 15), (8.0f, 10.8f, 8.0f, 2.8f, 60),
            ];
            foreach (var (x, y, z, s, r) in cubes) list.Add(PfCube(x, y, z, s, r, leaf, 6, -5));
        }
        else
        {
            (float X, float Y, float Z, float S, float R)[] cubes =
            [
                (8, 6.4f, 8, 5.6f, 20), (5.2f, 5.6f, 7.2f, 4.4f, 55), (10.8f, 5.8f, 8.2f, 4.6f, 10), (7.6f, 5.4f, 11, 4.2f, 35), (8.6f, 5.6f, 5.2f, 4.4f, 70),
                (6.6f, 9.0f, 7.4f, 3.8f, 40), (9.6f, 8.8f, 8.6f, 3.8f, 15), (8, 10.4f, 8, 3.2f, 60), (7.8f, 8.6f, 9.8f, 3.2f, 25),
            ];
            foreach (var (x, y, z, s, r) in cubes) list.Add(PfCube(x, y, z, s, r, leaf, 6, -5));
        }
        if (ripe)
        {
            (float X, float Y, float Z)[] berries =
            [
                (3.4f, 6.2f, 7.4f), (12.8f, 6.6f, 8.8f), (7.8f, 5.6f, 12.7f), (9.0f, 6.4f, 3.4f), (5.0f, 9.4f, 6.2f), (11.4f, 9.2f, 9.2f), (8.0f, 12.0f, 7.4f),
                (6.0f, 7.8f, 10.4f), (10.4f, 8.0f, 6.4f), (8.4f, 8.2f, 11.3f),
            ];
            foreach (var (x, y, z) in berries) list.Add(PC(x, y, z, 0.8f, 0.8f, 0.8f, Pp(PlantParts.Berry)));
        }
        return list;
    }

    /// <summary>Hohes Gras: ein Büschel aus dreizehn Halmen (unten breiter, an der Spitze schmaler), die vom Fuß nach allen Seiten auseinanderfallen.</summary>
    private static List<ModelBox> PfTallGrass()
    {
        var list = new List<ModelBox>();
        int blade = Pp(PlantParts.Grass);
        for (int i = 0; i < 13; i++)
        {
            float ang = i * 137.5f, rad = 0.35f + (i % 4) * 0.4f;
            float bx = 8 + rad * MathF.Cos(PfRad(ang)), bz = 8 + rad * MathF.Sin(PfRad(ang));
            float len = 8.5f + (i * 7 % 5) * 0.9f, tilt = 6 + i * 11 % 20, yaw = 90 - ang;
            PfLean(list,
            [
                PB(bx - 0.55f, 2, bz - 0.25f, bx + 0.55f, 2 + len * 0.62f, bz + 0.25f, blade),
                PB(bx - 0.35f, 2 + len * 0.62f, bz - 0.25f, bx + 0.35f, 2 + len, bz + 0.25f, blade),
            ], tilt, yaw, bx, 2, bz);
        }
        return list;
    }

    /// <summary>Geschnittenes Gras: ein Rasenstück mit kurzen Stoppeln, deren Schnittflächen hell sind.</summary>
    private static List<ModelBox> PfCutGrass()
    {
        var list = new List<ModelBox> { PB(4.2f, 2.0f, 4.6f, 11.8f, 4.3f, 11.4f, BlockRegistry.TileDirt, top: BlockRegistry.TileGrassTop) };
        int blade = Pp(PlantParts.Grass), cut = Pp(PlantParts.Stalk);
        for (int i = 0; i < 11; i++)
        {
            float ang = i * 137.5f, rad = 0.6f + (i % 4) * 0.85f;
            float bx = 8 + rad * MathF.Cos(PfRad(ang)) * 1.2f, bz = 8 + rad * MathF.Sin(PfRad(ang));
            float len = 2.2f + (i * 3 % 4) * 0.6f, tilt = 3 + i * 5 % 12, yaw = 90 - ang;
            PfLean(list, [PB(bx - 0.5f, 4.3f, bz - 0.4f, bx + 0.5f, 4.3f + len, bz + 0.4f, blade, top: cut)], tilt, yaw, bx, 4.3f, bz);
        }
        return list;
    }

    // ---------------- Pilze ----------------

    /// <summary>
    /// Zwei Pilze, ein großer und ein kleiner: Stiel (unten dicker), Lamellen unter dem Hut und ein Hut aus drei Stufen, am Rand am breitesten. Der Steinpilz hat einen
    /// braunen, der Fliegenpilz einen roten Hut mit weißen Warzen und einem weißen Ring am Stiel.
    /// </summary>
    private static List<ModelBox> PfMushroom(bool red)
    {
        var list = new List<ModelBox>();
        int cap = Pp(red ? PlantParts.CapRed : PlantParts.CapBrown), capTop = red ? Pp(PlantParts.CapRedDots) : cap;
        int stalk = Pp(PlantParts.Stalk), gills = Pp(PlantParts.Gills);
        void One(float cx, float cz, float s, float y0)
        {
            float h = (red ? 5.0f : 5.4f) * s;
            list.Add(PB(cx - 1.5f * s, y0, cz - 1.5f * s, cx + 1.5f * s, y0 + 2 * s, cz + 1.5f * s, stalk));
            list.Add(PB(cx - 1.1f * s, y0 + 2 * s, cz - 1.1f * s, cx + 1.1f * s, y0 + h, cz + 1.1f * s, stalk));
            float layer = MathF.Max(0.45f, 0.6f * s); // dünner als 0,4 Pixel flimmert
            if (red) list.Add(PB(cx - 1.7f * s, y0 + h - 1.6f * s, cz - 1.7f * s, cx + 1.7f * s, y0 + h - 1.6f * s + layer, cz + 1.7f * s, stalk)); // Ring
            float g = y0 + h;
            list.Add(PB(cx - 4.0f * s, g, cz - 4.0f * s, cx + 4.0f * s, g + 0.5f, cz + 4.0f * s, gills));
            float y = g + 0.5f;
            list.Add(PB(cx - 4.4f * s, y, cz - 4.4f * s, cx + 4.4f * s, y + 1.0f * s, cz + 4.4f * s, cap, top: capTop));
            list.Add(PB(cx - 3.5f * s, y + 1.0f * s, cz - 3.5f * s, cx + 3.5f * s, y + 2.0f * s, cz + 3.5f * s, cap, top: capTop));
            list.Add(PB(cx - 2.3f * s, y + 2.0f * s, cz - 2.3f * s, cx + 2.3f * s, y + 2.0f * s + layer, cz + 2.3f * s, cap, top: capTop));
        }
        One(6.8f, 7.4f, 1.0f, 3.4f);
        One(12.2f, 11.6f, 0.55f, 3.4f);
        return list;
    }

    // ---------------- Blätter ----------------

    /// <summary>
    /// Großblatt: drei Stängel, die oben je ein großes, flaches Herzblatt tragen; Stängel und Blatt sind ein Stück und werden zusammen um den Fuß geneigt und gedreht
    /// (das Blatt ist ein Plättchen mit dem Umriss in der Kachel, es steht an seiner Stelle).
    /// </summary>
    private static List<ModelBox> PfBigLeafPlant()
    {
        var list = new List<ModelBox>();
        foreach (var (h, tilt, yaw) in new[] { (7.6f, 24f, 20f), (9.6f, 16f, 150f), (6.0f, 30f, 262f) })
            PfLean(list,
            [
                PB(7.55f, 2, 7.55f, 8.45f, h, 8.45f, PfStem),
                PfLeaf(4.2f, h, 4.2f, 11.8f, 11.8f, Pp(PlantParts.BigLeaf)),
            ], tilt, yaw, 8, 2, 8);
        return list;
    }

    /// <summary>Bromelie: acht lange, spitze Blätter in einer Rosette, abwechselnd steil und flach, in der Mitte rote Hochblätter mit einer gelben Spitze.</summary>
    private static List<ModelBox> PfBromeliad()
    {
        var list = new List<ModelBox>();
        float[] yaw = [0, 47, 92, 139, 181, 228, 271, 316], lift = [62, 40, 58, 42, 64, 38, 56, 44];
        for (int i = 0; i < yaw.Length; i++)
            list.Add(PfLeaf(5.9f, 3.75f, 8, 10.1f, 15.6f, Pp(PlantParts.BromLeaf), -lift[i], yaw[i], 0, 8, 4, 8));
        list.Add(PB(7.1f, 4.0f, 7.1f, 8.9f, 7.6f, 8.9f, Pp(PlantParts.PetalRed)));
        list.Add(PB(7.4f, 7.6f, 7.4f, 8.6f, 9.6f, 8.6f, Pp(PlantParts.PetalRed)));
        list.Add(PB(7.6f, 9.6f, 7.6f, 8.4f, 10.6f, 8.4f, Pp(PlantParts.CenterGold)));
        return list;
    }

    /// <summary>Liane: ein dünner, leicht geknickter Strang mit abwechselnd links und rechts herabhängenden Blättern und einer kleinen Ranke am unteren Ende.</summary>
    private static List<ModelBox> PfHangingVine()
    {
        var list = new List<ModelBox>();
        int stem = PfStem, leaf = Pp(PlantParts.FoliageLight);
        list.Add(PR(7.7f, 9.0f, 7.7f, 8.3f, 15.0f, 8.3f, stem, 0, 0, 5, 8, 9, 8));
        list.Add(PR(7.8f, 4.0f, 7.7f, 8.4f, 9.4f, 8.3f, stem, 0, 0, -6, 8, 9, 8));
        list.Add(PR(8.0f, 1.0f, 7.7f, 8.6f, 4.4f, 8.3f, stem, 0, 0, 10, 8.2f, 4, 8));
        for (int i = 0; i < 7; i++)
        {
            float y = 3.4f + i * 1.85f, side = i % 2 == 0 ? 1 : -1, x = 8 + (y - 8) * (y > 9 ? -0.1f : 0.1f);
            float z = 8 + (i % 3 - 1) * 0.5f;
            list.Add(PR(x + (side > 0 ? 0.2f : -2.4f), y, z - 1.0f, x + (side > 0 ? 2.4f : -0.2f), y + 0.45f, z + 1.0f, leaf, 0, 0, -side * 38,
                x, y + 0.2f, z));
        }
        list.Add(PB(8.4f, 1.0f, 8.2f, 9.2f, 1.6f, 8.8f, stem));
        list.Add(PB(8.9f, 0.6f, 8.2f, 9.5f, 1.2f, 8.8f, stem));
        return list;
    }

    // ---------------- Kristalle ----------------

    /// <summary>
    /// Kristallgruppe auf einem Stück Gestein: eine lange, fast gerade Säule in der Mitte und kürzere, nach außen geneigte ringsum, jede mit schmalerer Spitze.
    /// Die stehenden Gruppen sind groß (sechs Säulen), die hängenden klein (vier), je aus Quarz oder Amethyst.
    /// </summary>
    private static List<ModelBox> PfCrystals(bool amethyst, bool small)
    {
        var list = new List<ModelBox>();
        int tile = amethyst ? BlockRegistry.TileCrystalAmethyst : BlockRegistry.TileCrystalQuartz, rock = BlockRegistry.TileStone;
        (float X, float Z, float Len, float W, float Tilt, float Yaw)[] crystals = small
            ?
            [
                (8.0f, 8.0f, 5.4f, 2.2f, 5, 30),
                (6.0f, 7.0f, 3.4f, 1.6f, 26, 250),
                (10.0f, 8.8f, 3.8f, 1.7f, 24, 60),
                (7.6f, 10.2f, 2.8f, 1.5f, 30, 10),
            ]
            :
            [
                (8.0f, 8.0f, 7.4f, 2.8f, 4, 40),
                (5.4f, 7.0f, 4.8f, 2.0f, 24, 250),
                (10.6f, 8.4f, 5.6f, 2.1f, 22, 60),
                (7.2f, 10.6f, 4.0f, 1.8f, 28, 10),
                (9.8f, 5.6f, 4.4f, 1.7f, 26, 150),
                (6.0f, 5.4f, 3.2f, 1.5f, 30, 200),
            ];
        float baseY = small ? 3.4f : 4.4f;
        if (small)
        {
            list.Add(PB(4.6f, 2.0f, 5.4f, 11.8f, baseY, 11.2f, rock));
        }
        else
        {
            list.Add(PB(3.2f, 2.0f, 4.4f, 12.6f, baseY, 11.8f, rock));
            list.Add(PB(4.6f, baseY, 5.6f, 11.0f, baseY + 0.8f, 10.6f, rock));
            list.Add(PC(12.2f, 3.0f, 10.8f, 1.3f, 1.0f, 1.1f, rock, 0, 35, 10));
        }
        float foot = baseY + (small ? 0 : 0.5f) - 0.4f;
        foreach (var (x, z, len, w, tilt, yaw) in crystals)
        {
            float tw = w * 0.55f, th = w * 0.9f;
            PfLean(list,
            [
                PB(x - w / 2, foot, z - w / 2, x + w / 2, foot + len, z + w / 2, tile),
                PB(x - tw / 2, foot + len, z - tw / 2, x + tw / 2, foot + len + th, z + tw / 2, tile),
            ], tilt, yaw, x, foot, z);
        }
        return list;
    }

    // ---------------- Setzlinge ----------------

    /// <summary>Ein Stück Rasen mit Erde darunter, in das Setzling und Samen gepflanzt sind.</summary>
    private static ModelBox PfSod() => PB(4.2f, 2.0f, 4.6f, 11.8f, 4.6f, 11.4f, BlockRegistry.TileDirt, top: BlockRegistry.TileGrassTop);

    /// <summary>Eichensetzling: ein Stück Rasen, ein dünner Stamm und eine Krone aus Laubwürfeln.</summary>
    private static List<ModelBox> PfSapling()
    {
        int leaf = BlockRegistry.TileLeaves;
        var list = new List<ModelBox>
        {
            PfSod(),
            PB(7.4f, 4.6f, 7.4f, 8.6f, 9.6f, 8.6f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop),
            PR(8.4f, 6.4f, 7.7f, 10.6f, 6.9f, 8.3f, BlockRegistry.TileLogSide, 0, 0, 38, 8.4f, 6.4f, 8),
            PfCube(8.0f, 11.6f, 8.0f, 5.0f, 22, leaf, 4, -3),
            PfCube(5.8f, 10.0f, 8.4f, 3.4f, 55, leaf),
            PfCube(10.4f, 10.2f, 7.6f, 3.4f, 12, leaf),
            PfCube(8.2f, 9.8f, 10.4f, 3.0f, 38, leaf),
            PfCube(7.6f, 13.8f, 7.8f, 2.8f, 64, leaf),
            PfCube(10.6f, 7.0f, 8.0f, 2.2f, 30, leaf),
        };
        return list;
    }

    /// <summary>Gepflanzter Eichensamen: ein Stück Rasen, die halb eingegrabene Eichel mit aufgeplatzter Schale und ein Keim mit zwei ersten Blättern.</summary>
    private static List<ModelBox> PfSeedling()
    {
        var list = new List<ModelBox> { PfSod() };
        PfAcorn(list, 7.2f, 5.6f, 8.2f, 1.0f, 0, 0, true);
        list.Add(PB(7.9f, 6.8f, 7.9f, 8.6f, 10.4f, 8.6f, PfStem));
        list.Add(PR(8.2f, 10.0f, 7.5f, 11.4f, 10.45f, 8.9f, Pp(PlantParts.FoliageLight), 0, 0, 22, 8.2f, 10, 8.2f));
        list.Add(PR(5.0f, 10.0f, 7.5f, 8.2f, 10.45f, 8.9f, Pp(PlantParts.FoliageLight), 0, 0, -22, 8.2f, 10, 8.2f));
        list.Add(PB(8.0f, 10.2f, 7.7f, 8.5f, 11.4f, 8.2f, Pp(PlantParts.FoliageLight)));
        return list;
    }

    // ---------------- Kürbisranken ----------------

    /// <summary>
    /// Kürbisranke in fünf Stufen (jung, wachsend, ausgewachsen, blühend, verwelkt): ein Trieb am Boden, daneben gestielte Blätter (die Plättchen der Kachel für
    /// drei Blätter; die junge Ranke hat nur drei kleine Blätter aus Laub), bei der blühenden eine gelbe Blüte, bei der verwelkten dürrer Trieb und braune, hängende Blätter.
    /// </summary>
    private static List<ModelBox> PfPumpkinVine(int stage)
    {
        var list = new List<ModelBox>();
        bool dry = stage == 4;
        int stem = dry ? Pp(PlantParts.DryStem) : PfStem, leaves = Pp(dry ? PlantParts.PumpkinLeavesDry : PlantParts.PumpkinLeaves);
        if (stage == 0)
        {
            // die junge Ranke: ein kurzer Trieb mit einem Haken und drei kleinen Blättern auf Stielen (ohne die Kachel der großen Blätter, sie wird ganz in die Mitte gerückt)
            list.Add(PC(6.4f, 2.8f, 8.0f, 1.7f, 0.5f, 0.5f, stem, 0, 14, 0));
            list.Add(PC(9.6f, 2.8f, 8.3f, 1.7f, 0.5f, 0.5f, stem, 0, -14, 0));
            list.Add(PB(11.3f, 2.4f, 8.0f, 11.9f, 4.0f, 8.6f, stem));
            list.Add(PB(10.7f, 3.8f, 8.0f, 11.9f, 4.4f, 8.6f, stem));
            foreach (var (cx, cy, cz, rx, rz) in new[] { (5.4f, 4.2f, 6.2f, -12f, 6f), (10.2f, 4.5f, 6.4f, 8f, -10f), (7.8f, 4.3f, 10.4f, 12f, 4f) })
            {
                list.Add(PB(cx - 0.25f, 3.0f, cz - 0.25f, cx + 0.25f, cy - 0.15f, cz + 0.25f, stem));
                list.Add(PC(cx, cy, cz, 1.2f, 0.25f, 1.05f, Pp(PlantParts.FoliageLight), rx, 20, rz));
            }
            return list;
        }
        // der Trieb am Boden, als geknickte Folge von Stücken quer durch das Bild
        int segments = stage switch { 1 => 3, _ => 4 };
        float x0 = 8 - segments * 1.7f;
        for (int i = 0; i < segments; i++)
        {
            float cx = x0 + 1.7f + i * 3.4f, sway = i % 2 == 0 ? 14 : -14;
            list.Add(PC(cx, 2.8f, 8.0f + (i % 2 == 0 ? 0.3f : -0.3f), 2.0f, 0.5f, 0.5f, stem, 0, sway, 0));
        }
        // Blätter: (Mitte x, z, Neigung nach hinten/vorn, zur Seite); welk hängen sie schlaffer
        float droop = dry ? 24 : 0;
        (float Cx, float Cz, float Rx, float Rz)[] spots = [(4.75f, 5.75f, -8 + droop, 6), (11.25f, 6.75f, 7 + droop, -9), (8, 11.75f, 9 + droop, 4)];
        int[] used = stage switch { 1 => [0, 2], _ => [0, 1, 2] };
        foreach (int i in used)
        {
            var (cx, cz, rx, rz) = spots[i];
            float top = 4.5f + i * 0.2f;
            list.Add(PB(cx - 0.3f, 3.2f, cz - 0.3f, cx + 0.3f, top, cz + 0.3f, stem));
            list.Add(PfLeaf(i == 2 ? 5.0f : i == 0 ? 2.0f : 8.5f, top, i == 2 ? 9.0f : i == 0 ? 3.0f : 4.0f,
                i == 2 ? 11.0f : i == 0 ? 7.5f : 14.0f, i == 2 ? 14.5f : i == 0 ? 8.5f : 9.5f, leaves, rx, 0, rz, cx, top, cz));
        }
        if (stage == 3)
        {
            list.Add(PB(11.9f, 3.0f, 8.0f, 12.7f, 5.4f, 8.8f, PfStem));
            PfPetals(list, Pp(PlantParts.PetalYellow), 12.3f, 5.5f, 8.4f, 5, 15, 1.9f, 1.9f, 42);
            list.Add(PB(11.7f, 5.4f, 8.0f, 12.9f, 6.3f, 9.0f, Pp(PlantParts.CenterGold)));
        }
        if (!dry && stage >= 1)
        {
            // Ranke: ein kleiner Haken
            list.Add(PB(13.6f, 2.6f, 7.4f, 14.2f, 4.2f, 8.0f, stem));
            list.Add(PB(13.0f, 4.0f, 7.4f, 14.2f, 4.6f, 8.0f, stem));
        }
        if (dry)
        {
            list.Add(PR(1.6f, 2.5f, 7.6f, 3.4f, 3.1f, 8.2f, stem, 0, 0, 16, 3, 2.8f, 8));
            list.Add(PB(13.4f, 2.6f, 7.5f, 14.4f, 3.3f, 8.3f, stem));
        }
        return list;
    }
}
