using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bienenstöcke (<see cref="Hives"/>): Klotzbeute, Magazinbeute, Rähmchen und Honigschleuder. Alles ist nach Norden gebaut (die Vorderseite zeigt nach Süden,
/// zu dem, der es hinstellt) und wird mit dem Block gedreht. Im Chunk-Netz steht nur, was immer gleich ist; Holz, Rähmchen, Honig und Bienen kommen aus dem,
/// was der Server meldet (<see cref="HiveView"/>, <see cref="ExtractorView"/>).
/// </summary>
public static partial class Models
{
    private static int Hv(int k) => Hives.Tile(k);

    private static int HiveBoards(int wood) => BlockRegistry.Get(Hives.PlanksOf(wood)).TileSide;

    private static IReadOnlyList<ModelBox>? HivesBlock(ushort id)
    {
        if (Hives.IsTop(id)) return []; // zeichnet die untere Hälfte mit
        if (Hives.IsMagazine(id)) return Facing(Modern.FacingOf(id), HiveStand());
        if (Hives.IsLog(id)) return Facing(Modern.FacingOf(id), LogHiveFoot());
        return Hives.IsExtractor(id) ? Facing(Modern.FacingOf(id), ExtractorBody()) : null;
    }

    /// <summary>Form in der Hand, am Boden und im Fach; Holzart und Zustand kommen über <see cref="HiveLooks"/>.</summary>
    private static IReadOnlyList<ModelBox>? HivesItem(ushort id) =>
        Hives.IsExtractor(id) ? [.. ExtractorBody(), .. Shifted(ExtractorCage(default), 8, 0, 8), .. Shifted(ExtractorCrank(), 8, ExtractorCrankY, 8)]
        : HiveItemForm(Hives.Is(id) ? Modern.ItemOf(id) : id, 0);

    /// <summary>Was der Behälter meldet, am Block <paramref name="block"/>.</summary>
    private static void HiveContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (Hives.IsExtractor(block))
        {
            list.AddRange(Facing(Modern.FacingOf(block), ExtractorHoney(Extracting.View(items))));
            return;
        }
        var view = Hives.View(items);
        var parts = new List<ModelBox>();
        if (Hives.IsLog(block)) LogHiveBody(parts, view.Woods, Hives.IsOpen(block), c => Hives.LookAt(items, 0, c));
        else HiveBoxes(parts, Hives.Magazines(block), view.Woods, Hives.IsOpen(block), (m, c) => Hives.LookAt(items, m, c));
        HiveBees(parts, block, view.Resting ? 0 : view.Strength); // bei Kälte sitzt keine draußen
        list.AddRange(Facing(Modern.FacingOf(block), parts));
    }

    private static List<ModelBox> Shifted(IEnumerable<ModelBox> boxes, float x, float y, float z) => [.. boxes.Select(b => Shifted(b, x, y, z))];

    // ---------------- Magazinbeute ----------------

    /// <summary>Außenmaße des Magazins (Pixel) und Dicke seiner Wände.</summary>
    private const float MagX0 = 1.5f, MagX1 = 14.5f, MagZ0 = 2.6f, MagZ1 = 13.8f, MagWall = 1;

    /// <summary>Vier Füße, der Boden mit dem Flugbrett davor und darüber das dunkle Flugloch.</summary>
    private static List<ModelBox> HiveStand()
    {
        int board = Hv(Hives.TileBoard), hole = Hv(Hives.TileHole);
        var l = new List<ModelBox>();
        foreach (float x in new[] { 2.2f, 12.2f })
            foreach (float z in new[] { 3.4f, 11.6f }) l.Add(new(x, 0, z, x + 1.6f, 1.6f, z + 1.6f, board, Grain: 1));
        l.Add(new(MagX0 + 0.1f, 1.6f, MagZ0 + 0.1f, MagX1 - 0.1f, 2.5f, MagZ1, board, Grain: 0));
        l.Add(new(2.6f, 1.7f, MagZ1, 13.4f, 2.3f, 15.8f, board, Grain: 0)); // Flugbrett
        l.Add(new(MagX0 + 0.1f, 2.5f, MagZ0 + 0.1f, 4.4f, Hives.FloorHeight, MagZ1 - 0.1f, board, Grain: 2)); // Leisten, zwischen ihnen das Flugloch
        l.Add(new(11.6f, 2.5f, MagZ0 + 0.1f, MagX1 - 0.1f, Hives.FloorHeight, MagZ1 - 0.1f, board, Grain: 2));
        l.Add(new(4.4f, 2.5f, MagZ0 + 0.1f, 11.6f, Hives.FloorHeight, MagZ1 - 0.6f, hole));
        return l;
    }

    /// <summary>
    /// Die Magazine übereinander, jedes in seinem Holz, mit Griffleisten an drei Seiten. Zu liegt oben der Deckel mit seinem Blech; offen lehnt er hinten, und
    /// man sieht die Rähmchen hängen.
    /// </summary>
    private static void HiveBoxes(List<ModelBox> l, int magazines, int woods, bool open, Func<int, int, FrameLook> look)
    {
        int hole = Hv(Hives.TileHole);
        for (int m = 0; m < magazines; m++)
        {
            int wood = HiveBoards(Hives.WoodAt(woods, m));
            float y0 = Hives.FloorHeight + Hives.MagazineHeight * m, y1 = y0 + Hives.MagazineHeight - 0.15f;
            l.Add(new(MagX0, y0, MagZ1 - MagWall, MagX1, y1, MagZ1, wood, Grain: 0, Dv: m * 0.31f));
            l.Add(new(MagX0, y0, MagZ0, MagX1, y1, MagZ0 + MagWall, wood, Grain: 0, Dv: m * 0.31f + 0.2f));
            l.Add(new(MagX0, y0, MagZ0 + MagWall, MagX0 + MagWall, y1, MagZ1 - MagWall, wood, Grain: 2, Dv: m * 0.31f + 0.1f));
            l.Add(new(MagX1 - MagWall, y0, MagZ0 + MagWall, MagX1, y1, MagZ1 - MagWall, wood, Grain: 2, Dv: m * 0.31f + 0.4f));
            // Griffleisten, damit man das Magazin abheben kann
            l.Add(new(5.2f, y0 + 5, MagZ1, 10.8f, y0 + 6, MagZ1 + 0.6f, wood, Grain: 0, Dv: 0.5f));
            l.Add(new(MagX0 - 0.6f, y0 + 5, 5.6f, MagX0, y0 + 6, 10.8f, wood, Grain: 2, Dv: 0.5f));
            l.Add(new(MagX1, y0 + 5, 5.6f, MagX1 + 0.6f, y0 + 6, 10.8f, wood, Grain: 2, Dv: 0.5f));
            if (!open) l.Add(new(MagX0 + 0.4f, y0 + 0.2f, MagZ0 + 0.4f, MagX1 - 0.4f, Hives.FloorHeight + Hives.MagazineHeight * (m + 1), MagZ1 - 0.4f, hole)); // Schattenfuge
            else for (int c = 0; c < Hives.FramesPerMagazine; c++) HangingFrame(l, Hives.FramesFrom + (c + 0.5f) * Hives.FramePitch, y0, y1, look(m, c));
        }
        int lid = HiveBoards(Hives.WoodAt(woods, 0)), tin = Hv(Hives.TileTin);
        if (open)
        {
            l.Add(new(MagX0 + 0.4f, Hives.FloorHeight, MagZ0 + 0.4f, MagX1 - 0.4f, Hives.FloorHeight + 0.4f, MagZ1 - 0.4f, hole));
            l.Add(new(0.9f, 0.4f, 0.8f, 15.1f, 12.8f, 2.2f, lid, Grain: 0));
            l.Add(new(0.7f, 0.2f, 0.3f, 15.3f, 13, 0.8f, tin));
            return;
        }
        float top = Hives.FloorHeight + Hives.MagazineHeight * magazines;
        l.Add(new(0.9f, top, 2, 15.1f, top + 1.4f, 14.4f, lid, Grain: 0));
        l.Add(new(0.7f, top + 1.4f, 1.8f, 15.3f, top + Hives.LidHeight - 0.1f, 14.6f, tin));
        foreach (var (z0, z1) in new[] { (1.8f, 2f), (14.4f, 14.6f) }) l.Add(new(0.7f, top + 0.8f, z0, 15.3f, top + 1.4f, z1, tin)); // umgekantet
    }

    /// <summary>Halbe Dicke der Wabe im Rähmchen, je voller, desto dicker; ihre Kachel vorn und oben.</summary>
    private static (float Half, int Side, int Top) CombLook(FrameLook look) => look switch
    {
        FrameLook.Foundation => (0.14f, Hives.TileFoundation, Hives.TileFoundation),
        FrameLook.Building => (0.34f, Hives.TileDrawn, Hives.TileDrawn),
        FrameLook.Drawn => (0.48f, Hives.TileDrawn, Hives.TileDrawn),
        FrameLook.Half => (0.53f, Hives.TileHoney, Hives.TileHoney),
        FrameLook.Full => (0.58f, Hives.TileCapped, Hives.TileFrameEnd),
        _ => (0, 0, 0),
    };

    /// <summary>Ein Rähmchen im Magazin, die Kante zum Betrachter: obenauf die schmale Leiste, rechts und links davon sieht man die Wabe.</summary>
    private static void HangingFrame(List<ModelBox> l, float x, float y0, float y1, FrameLook look)
    {
        if (look == FrameLook.None) return;
        int board = Hv(Hives.TileBoard);
        l.Add(new(x - 0.22f, y1 - 0.3f, 3.1f, x + 0.22f, y1 + 0.45f, 13.3f, board, Grain: 2, Zoom: 2));
        l.Add(new(x - 0.24f, y0 + 0.6f, 4, x + 0.24f, y1 - 0.3f, 4.5f, board, Grain: 1, Zoom: 2));
        l.Add(new(x - 0.24f, y0 + 0.6f, 11.9f, x + 0.24f, y1 - 0.3f, 12.4f, board, Grain: 1, Zoom: 2));
        l.Add(new(x - 0.24f, y0 + 0.6f, 4.5f, x + 0.24f, y0 + 1, 11.9f, board, Grain: 2, Zoom: 2));
        var (half, side, top) = CombLook(look);
        if (half <= 0) return;
        bool building = look == FrameLook.Building; // sie bauen von oben her, in der Mitte zuerst
        l.Add(new(x - half, building ? y0 + 3.4f : y0 + 1, building ? 5.8f : 4.5f, x + half, y1 - 0.08f, building ? 10.6f : 11.9f, Hv(side), TopTile: Hv(top), Zoom: 2));
        if (building) l.Add(new(x - half * 0.8f, y0 + 2.4f, 7, x + half * 0.8f, y0 + 3.4f, 9.4f, Hv(side), Zoom: 2));
    }

    // ---------------- Klotzbeute ----------------

    private const float LogR = 6.4f, LogCut = 11.2f;

    private static (int Bark, int End) LogTiles(int wood)
    {
        var log = BlockRegistry.Get(Hives.TreeOf(wood).Log);
        return (log.TileSide, log.TileTop);
    }

    /// <summary>Ein flacher Stein unter dem Stamm hält ihn trocken.</summary>
    private static List<ModelBox> LogHiveFoot() =>
    [
        new(3.4f, 0, 3.2f, 12.6f, 1, 12.4f, BlockRegistry.Get(BlockIds.Stone).TileSide, RotY: 8, Ox: 8, Oz: 8),
    ];

    /// <summary>
    /// Ein ausgehöhltes Stück Stamm, vorn abgeflacht, mit zwei Klappen in Kupferangeln und einem Bretterdach. Offen stehen die Klappen auseinander, und die
    /// Waben hängen darin.
    /// </summary>
    private static void LogHiveBody(List<ModelBox> l, int woods, bool open, Func<int, FrameLook> look)
    {
        int wood = Hives.WoodAt(woods, 0), boards = HiveBoards(wood), hole = Hv(Hives.TileHole), metal = Hv(Hives.TileBrass), raw = Hv(Hives.TileBoard);
        var (bark, end) = LogTiles(wood);
        Octa(l, LogR, 1.3f, 3, bark, end);
        // Rücken und Seiten; die vordere Schräge fehlt, dort sitzen die Klappen
        var wall = new List<ModelBox>();
        Ring(wall, LogR, 1.5f, 3, 13, bark);
        l.AddRange(wall.Where((_, i) => i is 1 or 2 or 3 or 5 or 7)); // hinten, rechts, links und die beiden hinteren Schrägen (Reihenfolge von Ring)
        foreach (var (x0, x1) in new[] { (1.9f, 3f), (13f, 14.1f) }) l.Add(new(x0, 3, 10, x1, 13, 12, bark)); // die Wangen neben der Öffnung
        l.Add(new(3.1f, 3, 3, 12.9f, 13, 3.4f, open ? raw : hole, Grain: 1)); // innen ausgeschabt
        Octa(l, LogR, 13.2f, 14.1f, bark, end);
        // Dach: drei Bretter quer, das mittlere liegt auf den beiden anderen
        l.Add(new(0.9f, 14.05f, 0.8f, 15.1f, 14.6f, 6.2f, boards, Grain: 0));
        l.Add(new(0.7f, 14.05f, 9.8f, 15.3f, 14.6f, 15.3f, boards, Grain: 0, Dv: 0.4f));
        l.Add(new(0.5f, 14.6f, 5, 15.5f, Hives.LogHeight, 11, boards, Grain: 0, Dv: 0.7f));
        if (!open)
        {
            l.Add(new(2.8f, 3.1f, LogCut, 7.96f, 13, LogCut + 1, boards, Grain: 1));
            l.Add(new(8.04f, 3.1f, LogCut, 13.2f, 13, LogCut + 1, boards, Grain: 1, Du: 0.37f));
            l.Add(new(6.7f, 3.1f, LogCut + 1, 9.3f, 4, LogCut + 1.08f, hole)); // Flugloch am unteren Rand
            foreach (float y in new[] { 5, 10.4f })
            {
                l.Add(new(2.3f, y, LogCut + 0.8f, 4.6f, y + 0.8f, LogCut + 1.2f, metal));
                l.Add(new(11.4f, y, LogCut + 0.8f, 13.7f, y + 0.8f, LogCut + 1.2f, metal));
            }
            l.Add(new(6.2f, 7.8f, LogCut + 1, 9.8f, 8.7f, LogCut + 1.5f, raw, Grain: 0)); // Vorreiber
            return;
        }
        l.Add(MfR(2.2f, 3.1f, 12, 3.1f, 13, 17, boards, 0, -16, 0, 2.7f, 0, 12.1f) with { Grain = 1 });
        l.Add(MfR(12.9f, 3.1f, 12, 13.8f, 13, 17, boards, 0, 16, 0, 13.3f, 0, 12.1f) with { Grain = 1, Du = 0.37f });
        foreach (float y in new[] { 5, 10.4f })
        {
            l.Add(new(2.1f, y, LogCut + 0.4f, 3.3f, y + 0.8f, LogCut + 1.3f, metal));
            l.Add(new(12.7f, y, LogCut + 0.4f, 13.9f, y + 0.8f, LogCut + 1.3f, metal));
        }
        l.Add(new(3.1f, 12.4f, 3.4f, 12.9f, 13.1f, LogCut, raw, Grain: 0)); // die Decke, an der die Waben hängen
        for (int c = 0; c < Hives.LogCombs; c++) FreeComb(l, Hives.CombsFrom + (c + 0.5f) * Hives.CombPitch, look(c));
    }

    /// <summary>Eine frei gebaute Wabe, die Kante zum Betrachter: Sie wächst von der Decke nach unten, unten rund.</summary>
    private static void FreeComb(List<ModelBox> l, float x, FrameLook look)
    {
        var (half, side, _) = CombLook(look);
        if (half <= 0) return;
        float grown = look switch { FrameLook.Building => 0.42f, FrameLook.Drawn => 0.8f, FrameLook.Half => 0.92f, _ => 1 }, y = 12.4f - 8.4f * grown;
        half *= 1.35f;
        float front = Hives.CombFront - 0.5f - (1 - grown) * 2;
        l.Add(new(x - half, y + 1.6f, 4 + (1 - grown) * 2, x + half, 12.4f, front, Hv(side), Zoom: 2));
        l.Add(new(x - half * 0.86f, y, 5.4f, x + half * 0.86f, y + 1.6f, front - 1.4f, Hv(side), Zoom: 2));
    }

    // ---------------- Bienen am Stock ----------------

    /// <summary>Auf dem Flugbrett und um das Flugloch sitzen je nach Stärke ein paar Bienen; geflogen wird im Spiel (FireRenderer).</summary>
    private static void HiveBees(List<ModelBox> l, ushort block, int strength)
    {
        if (strength <= 0) return;
        bool log = Hives.IsLog(block);
        int n = strength * 2;
        for (int i = 0; i < n; i++)
        {
            float x = (log ? 5.4f : 3.8f) + (log ? 5 : 8.4f) * MfRand(91, i, 0), turn = 360 * MfRand(91, i, 1);
            if (i % 3 == 2) // sitzt an der Wand
            {
                float y = log ? 4.4f + 2 * MfRand(91, i, 2) : 3.3f + 2 * MfRand(91, i, 2), at = log ? LogCut + 1 : MagZ1;
                if (log && Hives.IsOpen(block)) continue;
                l.Add(new(x - 0.2f, y, at, x + 0.2f, y + 0.7f, at + 0.35f, Hv(Hives.TileBee)));
                continue;
            }
            float z = log ? 12.6f + 1.2f * MfRand(91, i, 2) : 14.2f + 1.1f * MfRand(91, i, 2), floor = log ? 3 : 2.3f;
            l.Add(new(x - 0.2f, floor, z - 0.38f, x + 0.2f, floor + 0.38f, z + 0.38f, Hv(Hives.TileBee), RotY: turn, Ox: x, Oz: z));
        }
    }

    // ---------------- Rähmchen ----------------

    /// <summary>
    /// Ein Rähmchen von vorn gesehen, um die Mitte (0 | 0) in x und z, unten bei <paramref name="y"/>: oben die Tragleiste mit ihren Ohren, darin die Wabe.
    /// </summary>
    private static List<ModelBox> FrameForm(FrameLook look, float width, float height, float y, float z, bool ears)
    {
        int board = Hv(Hives.TileBoard);
        float w = width / 2, bar = height * 0.09f, deep = 0.42f, over = ears ? width * 0.09f : 0;
        var l = new List<ModelBox>
        {
            new(-w - over, y + height - bar, z - deep, w + over, y + height, z + deep, board, Grain: 0, Zoom: 2),
            new(-w, y, z - deep, -w + bar, y + height - bar, z + deep, board, Grain: 1, Zoom: 2),
            new(w - bar, y, z - deep, w, y + height - bar, z + deep, board, Grain: 1, Zoom: 2),
            new(-w + bar, y, z - deep * 0.9f, w - bar, y + bar, z + deep * 0.9f, board, Grain: 0, Zoom: 2),
        };
        var (half, side, top) = CombLook(look);
        half *= 0.86f;
        if (half <= 0) // zwei Fäden halten später die Wabe
        {
            foreach (float at in new[] { 0.36f, 0.64f }) l.Add(new(-w + bar, y + height * at, z - 0.06f, w - bar, y + height * at + 0.12f, z + 0.06f, Hv(Hives.TileWire)));
            return l;
        }
        if (look != FrameLook.Building)
        {
            l.Add(new(-w + bar, y + bar, z - half, w - bar, y + height - bar, z + half, Hv(side), TopTile: Hv(top), Zoom: 2));
            return l;
        }
        float mid = y + height * 0.4f;
        l.Add(new(-w * 0.62f, mid, z - half, w * 0.62f, y + height - bar, z + half, Hv(side), Zoom: 2));
        l.Add(new(-w * 0.34f, y + height * 0.24f, z - half * 0.8f, w * 0.34f, mid, z + half * 0.8f, Hv(side), Zoom: 2));
        return l;
    }

    // ---------------- Honigschleuder ----------------

    /// <summary>Höhe der Kurbelwelle über dem Boden; die Kurbel dreht sich um sie, der Korb um die Senkrechte durch die Mitte.</summary>
    public const float ExtractorCrankY = 14.5f;

    private const float KettleR = 6.1f, KettleY0 = 5.6f, KettleY1 = 11.7f;

    /// <summary>Kupferkessel auf vier Beinen, innen verzinnt, vorn der Hahn; über ihm die Brücke mit dem Winkeltrieb.</summary>
    private static List<ModelBox> ExtractorBody()
    {
        int kettle = Hv(Hives.TileKettle), inside = Hv(Hives.TileKettleIn), iron = Hv(Hives.TileIron), brass = Hv(Hives.TileBrass);
        var l = new List<ModelBox>();
        foreach (float x in new[] { 3.2f, 12.8f })
            foreach (float z in new[] { 3.2f, 12.8f }) l.Add(new(x - 0.5f, 0, z - 0.5f, x + 0.5f, 7.6f, z + 0.5f, iron));
        Octa(l, KettleR - 0.35f, KettleY0, KettleY0 + 0.6f, kettle, inside);
        Ring(l, KettleR, 0.5f, KettleY0 + 0.3f, KettleY1, kettle);
        Ring(l, KettleR - 0.5f, 0.18f, KettleY0 + 0.6f, KettleY1 - 0.1f, inside);
        Ring(l, KettleR + 0.25f, 0.9f, KettleY1 - 0.2f, KettleY1 + 0.35f, kettle); // Wulst
        Ring(l, KettleR + 0.2f, 0.3f, 6.7f, 7.4f, iron);                         // Band, das die Beine hält
        // Hahn
        l.Add(new(7.3f, 6.1f, 13.9f, 8.7f, 7.4f, 15.1f, brass));
        l.Add(new(7.5f, 5.2f, 14.1f, 8.5f, 6.1f, 15, brass));
        l.Add(new(7.75f, 7.4f, 14.3f, 8.25f, 8.3f, 14.8f, iron));
        l.Add(new(6.9f, 8.3f, 14.3f, 9.1f, 8.7f, 14.8f, iron));
        // Brücke
        foreach (float x in new[] { 1.5f, 13.5f }) l.Add(new(x, 6.8f, 7.3f, x + 1, 13.9f, 8.7f, iron));
        l.Add(new(1.5f, 13.9f, 7.2f, 14.5f, 14.4f, 8.8f, iron));
        l.Add(new(6.6f, 13.5f, 6.6f, 9.4f, 15.2f, 9.4f, iron)); // Gehäuse des Winkeltriebs
        l.Add(new(9.4f, 14.4f, 7.7f, 13.6f, 14.8f, 8.3f, brass)); // Welle zur Kurbel
        l.Add(new(13.2f, 14.35f, 7.2f, 14.4f, 15.2f, 8.8f, iron));
        return l;
    }

    /// <summary>
    /// Was sich im Kessel dreht: die Achse, der Korb aus Draht und die Rähmchen darin. Um die Senkrechte durch die Mitte (x und z ab der Achse, y ab dem Boden).
    /// </summary>
    public static List<ModelBox> ExtractorCage(ExtractorView view)
    {
        int wire = Hv(Hives.TileWire), iron = Hv(Hives.TileIron);
        const float far = 3.95f, w = 3.7f, y0 = 6.7f, y1 = 13.1f;
        var l = new List<ModelBox> { new(-0.35f, y0 - 0.4f, -0.35f, 0.35f, 13.6f, 0.35f, iron) };
        foreach (float y in new[] { y0, y1 }) // zwei Kreuze tragen den Korb
        {
            l.Add(new(-far, y, -0.3f, far, y + 0.4f, 0.3f, iron));
            l.Add(new(-0.3f, y + 0.02f, -far, 0.3f, y + 0.42f, far, iron));
        }
        for (int s = 0; s < Extracting.FrameSlots; s++)
        {
            int from = l.Count;
            foreach (float x in new[] { -w, 0, w }) l.Add(new(x - 0.12f, y0, far - 0.1f, x + 0.12f, y1 + 0.4f, far + 0.14f, wire));
            foreach (float y in new[] { y0 + 0.05f, (y0 + y1) / 2, y1 + 0.1f }) l.Add(new(-w, y, far - 0.14f, w, y + 0.22f, far + 0.1f, wire));
            if (view.LookAt(s) != FrameLook.None) l.AddRange(FrameForm(view.LookAt(s), 6.7f, 6.7f, y0 + 0.45f, far - 0.85f, ears: false));
            for (int i = from; i < l.Count; i++) l[i] = l[i] with { RotY = s * 90 };
        }
        return l;
    }

    /// <summary>Die Kurbel, um ihre waagerechte Welle (x ab der Mitte des Blocks, y und z ab der Welle).</summary>
    public static List<ModelBox> ExtractorCrank() =>
    [
        new(6.2f, -0.35f, -0.35f, 7.3f, 0.35f, 0.35f, Hv(Hives.TileBrass)),
        new(6.8f, -3.5f, -0.4f, 7.3f, 0.5f, 0.4f, Hv(Hives.TileIron)),
        new(7.3f, -3.6f, -0.45f, 9.4f, -2.7f, 0.45f, Hv(Hives.TileGrip), Grain: 0),
    ];

    /// <summary>Oben greift eine Welle an.</summary>
    private static IReadOnlyList<SpinPart>? HivesSpin(ushort id) => !Hives.IsExtractor(id) ? null
        : [new SpinPart([new ModelBox(-1, -1, 7, 1, 1, 8, BlockRegistry.TileAxle, BlockRegistry.TileRotorTimberEnd, TopTile: BlockRegistry.TileRotorTimberEnd)], 2)];

    /// <summary>Der Honig im Kessel und der Eimer am Hahn.</summary>
    private static List<ModelBox> ExtractorHoney(ExtractorView v)
    {
        var l = new List<ModelBox>();
        int honey = Hv(Hives.TileHoneyTop);
        if (v.Tenths > 0) Octa(l, KettleR - 0.75f, KettleY0 + 0.5f, KettleY0 + 0.75f + 2.6f * v.Tenths / (Extracting.KettleLiters * 10), HoneyTile(v.Sort, honey));
        if (v.Bucket > 0) PressBucket(l, v.Bucket - 1, HoneyTile(v.Tapped, honey));
        return l;
    }
}

/// <summary>
/// Bilder nach Zustand: Rähmchen nach dem, was darin ist, Beuten und Magazine nach ihrer Holzart, Honig nach seiner Sorte, das Wachstuch nach seinem Inhalt. Fach, Hand, Regal und was am
/// Boden liegt fragen mit dem ganzen Stapel (<see cref="Items.HeldLook"/>) und bekommen eine Bildnummer jenseits aller Gegenstände.
/// </summary>
public static class HiveLooks
{
    private const ushort From = 65000, PerItem = 64; // hinter allen Blöcken
    private static readonly ushort[] Items = [ItemIds.HiveFrame, BlockIds.LogHive, BlockIds.MagazineHive, ItemIds.HiveMagazine, ItemIds.Honeycomb, ItemIds.BucketHoney,
        ItemIds.HoneyLiquid, ItemIds.WrappedFood];

    public static bool Is(ushort id) => id >= From && id < From + Items.Length * PerItem;

    /// <summary>Unter welcher Nummer das Bild dieses Stapels steht: meist die seines Gegenstands.</summary>
    public static ushort IdOf(ItemStack s)
    {
        int at = s.IsEmpty ? -1 : System.Array.IndexOf(Items, s.Id);
        if (at < 0) return s.IsEmpty ? (ushort)0 : s.Id;
        int state = at == 0 ? s is { Data: 0, Extra: > 0 } ? s.Extra : (int)Frames.LookOf(s) - 1 : Honey.Is(s.Id) ? Honey.SortOf(s) : s.Id == ItemIds.WrappedFood ? Wrapping.LookOf(s) : s.Extra;
        return state is <= 0 or >= PerItem ? s.Id : (ushort)(From + at * PerItem + state);
    }

    /// <summary>Hat dieser Gegenstand Bilder nach Zustand?</summary>
    public static bool Has(ushort id) => System.Array.IndexOf(Items, id) >= 0;

    /// <summary>Der Zustand als <see cref="ItemStack.Extra"/> eines Stapels ohne alles Weitere, für das <see cref="IdOf"/> dasselbe Bild nennt.</summary>
    /// <remarks>Ein Bündel ohne Angabe gilt als Brot (<see cref="Wrapping.Inside"/>); rundum eingeschlagen steht deshalb für etwas, das nicht herausschaut.</remarks>
    public static int Seen(ItemStack s) => s.Id == ItemIds.WrappedFood ? Wrapping.LookOf(s) > 0 ? Wrapping.Inside(s).Id : ItemIds.Soybean : IdOf(s) is var id && !Is(id) ? 0 : (id - From) % PerItem;

    /// <summary>Der Gegenstand, um den es geht.</summary>
    public static ushort ItemOf(ushort id) => Is(id) ? Items[(id - From) / PerItem] : id;

    /// <summary>Seine Form in diesem Zustand, null für alles andere.</summary>
    public static IReadOnlyList<ModelBox>? Form(ushort id) => Is(id) ? Models.HiveItemForm(ItemOf(id), (id - From) % PerItem) : null;
}

public static partial class Models
{
    internal static IReadOnlyList<ModelBox>? HiveItemForm(ushort item, int state)
    {
        var l = new List<ModelBox>();
        switch (item)
        {
            case ItemIds.Honeycomb or ItemIds.BucketHoney or ItemIds.HoneyLiquid: return HoneyForm(item, System.Math.Clamp(state, 1, Honey.Kinds - 1));
            case ItemIds.WrappedFood: return WrappedForm(item, state);
            case ItemIds.HiveFrame:
                return MfFit(FrameForm((FrameLook)(state + 1), 13, 8.6f, 0, 0, ears: true), 15);
            case ItemIds.WaxSheet:
                l.Add(new(0, 0, 0, 12, 8, 0.5f, Hv(Hives.TileFoundation), Zoom: 2));
                l.Add(MfR(0.6f, -0.4f, 0.8f, 12.6f, 7.6f, 1.3f, Hv(Hives.TileFoundation), 0, 4, 2, 6, 4, 1) with { Zoom = 2 });
                return MfFit(l, 13);
            case ItemIds.HiveMagazine:
                HiveBoxes(l, 1, state, true, (_, _) => FrameLook.None);
                return MfFit([.. l.Where(b => b.Z0 >= MagZ0 && b.Tile != Hv(Hives.TileHole))], 14); // ohne Boden und Deckel
            case BlockIds.LogHive:
                l.AddRange(LogHiveFoot());
                LogHiveBody(l, state, false, _ => FrameLook.None);
                return l;
            case BlockIds.MagazineHive:
                l.AddRange(HiveStand());
                HiveBoxes(l, 1, state, false, (_, _) => FrameLook.None);
                return l;
            default: return null;
        }
    }
}
