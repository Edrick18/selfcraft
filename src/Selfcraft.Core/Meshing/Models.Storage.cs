using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Lagerblöcke als Modelle: Truhen mit gewölbtem, beschlagenem Deckel, Fass mit Dauben, Reifen und Zapfhahn, Vorratsgefäß aus Ton mit
/// Henkeln, Legenest aus Flechtwerk, Futtertrog, Lagerschränke mit Rahmentüren, Lagerbrett als Schautafel aus Holz und Messing,
/// Lagerzugang und Lagermelder. Maße in Pixeln (0–16) wie im Block, Kacheln in TextureAtlas.Storage.cs. Nur das Aussehen: Kollision,
/// Ausrichtung und Verhalten stehen woanders. Vorderseite ist +Z (Süden).
/// </summary>
public static partial class Models
{
    private static IReadOnlyList<ModelBox>? StorageBlock(ushort id)
    {
        int tier = BlockRegistry.TerminalTier(id);
        if (tier > 0) return Cabinet(tier);
        return id switch
        {
            BlockIds.Chest or BlockIds.InputChest or BlockIds.OutputChest => ChestModel(id),
            _ when RuinChests.Is(id) => RuinChestModel(id), // Alte Truhen (Models.RuinChests.cs)
            BlockIds.Barrel => BarrelModel(),
            BlockIds.Vessel => VesselModel(),
            BlockIds.ReedBasket => ReedBasketForm.Value, // Models.ReedBasket.cs
            BlockIds.Henbox => HenboxModel(),
            BlockIds.Trough => TroughModel(),
            BlockIds.StoragePort => PortBlock(),
            BlockIds.StorageAlarm or BlockIds.StorageAlarmOn => AlarmBlock(id),
            _ => null,
        };
    }

    /// <summary>
    /// Truhe: Bohlenkasten mit schmalen Eckwinkeln und Fußband aus Eisen, Band am Deckelrand, in Stufen gewölbter Deckel, zwei
    /// Bänder darüber, Scharniere hinten, Schloss mit Überfalle vorn, an den Seiten Traggriffe. Annahme und Ausgabe tragen ihr
    /// Pfeilschild (in der Seitenkachel).
    /// </summary>
    private static List<ModelBox> ChestModel(ushort id)
    {
        int side = BlockRegistry.Get(id).TileSide, lid = BlockRegistry.TileChestTop, iron = BlockRegistry.TileStoreIron,
            brass = BlockRegistry.TileBrass;
        var boxes = new List<ModelBox>
        {
            new(1.4f, 0.6f, 2.4f, 14.6f, 9, 13.6f, side, TopTile: BlockRegistry.TilePlanks), // Korpus
            new(1, 0, 2, 2.4f, 9.2f, 3.4f, iron), new(13.6f, 0, 2, 15, 9.2f, 3.4f, iron),     // Eckwinkel, zugleich die Füße
            new(1, 0, 12.6f, 2.4f, 9.2f, 14, iron), new(13.6f, 0, 12.6f, 15, 9.2f, 14, iron),
            new(1.1f, 0.2f, 2.1f, 14.9f, 1.3f, 13.9f, iron),                                  // Fußband
            new(1, 8.8f, 2, 15, 10, 14, iron),                                                // Band am Deckelrand
            new(1.3f, 10, 2.3f, 14.7f, 11.6f, 13.7f, side, TopTile: lid),                     // Deckel in drei Stufen
            new(1.3f, 11.6f, 3.2f, 14.7f, 12.8f, 12.8f, side, TopTile: lid),
            new(1.3f, 12.8f, 4.8f, 14.7f, 13.7f, 11.2f, side, TopTile: lid),
        };
        foreach (float x in new[] { 4.2f, 10.6f })
        {
            boxes.Add(new ModelBox(x, 1.3f, 2.1f, x + 1.2f, 8.8f, 13.9f, iron));  // Band am Kasten, vorn und hinten
            boxes.Add(new ModelBox(x, 10, 2, x + 1.2f, 11.9f, 14, iron));         // und über die Stufen des Deckels
            boxes.Add(new ModelBox(x, 11.9f, 2.9f, x + 1.2f, 13.1f, 13.1f, iron));
            boxes.Add(new ModelBox(x, 13.1f, 4.5f, x + 1.2f, 14, 11.5f, iron));
            boxes.Add(new ModelBox(x - 0.4f, 8.6f, 1.2f, x + 1.6f, 10.6f, 2.4f, iron)); // Scharnier hinten
        }
        boxes.Add(new ModelBox(6.3f, 5.8f, 13.5f, 9.7f, 9.4f, 14.4f, brass));    // Schlossblech
        boxes.Add(new ModelBox(7.3f, 8.2f, 14, 8.7f, 11.2f, 14.8f, iron));       // Überfalle
        boxes.Add(new ModelBox(7.6f, 6.4f, 14.2f, 8.4f, 7.6f, 14.7f, iron));     // Schlüsselloch
        boxes.Add(new ModelBox(0.9f, 5.2f, 5.2f, 15.1f, 7.2f, 6.2f, iron));      // Griffhalter (durch den Kasten: beide Seiten)
        boxes.Add(new ModelBox(0.9f, 5.2f, 9.8f, 15.1f, 7.2f, 10.8f, iron));
        boxes.Add(new ModelBox(0.3f, 5.6f, 5.6f, 15.7f, 6.6f, 10.4f, iron));     // Griffe
        return boxes;
    }

    /// <summary>Rundes Stück als zwei gekreuzte Kästen mit dem Halbmesser <paramref name="r"/>.</summary>
    private static void StoreRing(List<ModelBox> boxes, float r, float y0, float y1, int tile, int top = -1)
    {
        float s = r * 0.66f;
        boxes.Add(new ModelBox(8 - r, y0, 8 - s, 8 + r, y1, 8 + s, tile, TopTile: top));
        boxes.Add(new ModelBox(8 - s, y0, 8 - r, 8 + s, y1, 8 + r, tile, TopTile: top));
    }

    /// <summary>Wie <see cref="StoreRing"/>, dazu ein Mittelkasten für die Schrägen: runder, für die dicken Stellen.</summary>
    private static void StoreRingFull(List<ModelBox> boxes, float r, float y0, float y1, int tile, int top = -1)
    {
        float s = r * 0.52f, d = r * 0.82f;
        boxes.Add(new ModelBox(8 - r, y0, 8 - s, 8 + r, y1, 8 + s, tile, TopTile: top));
        boxes.Add(new ModelBox(8 - s, y0, 8 - r, 8 + s, y1, 8 + r, tile, TopTile: top));
        boxes.Add(new ModelBox(8 - d, y0, 8 - d, 8 + d, y1, 8 + d, tile, TopTile: top));
    }

    /// <summary>
    /// Fass: bauchige Dauben, vier Eisenreifen, oben offen (man sieht hinein, <see cref="BarrelContents"/>), vorn ein Messinghahn.
    /// </summary>
    private static List<ModelBox> BarrelModel()
    {
        var def = BlockRegistry.Get(BlockIds.Barrel);
        int side = def.TileSide, top = def.TileTop, iron = BlockRegistry.TileStoreIron, brass = BlockRegistry.TileBrass;
        var boxes = new List<ModelBox>();
        StoreRing(boxes, 5.4f, 0, 4, side, top);
        StoreRing(boxes, 6.4f, 4, TubFloor, side, LrTile(Larder.TileBarrelInside));
        StoreTube(boxes, 6.4f, TubFloor, 11, side, top);
        StoreTube(boxes, 5.4f, 11, 14, side, top);
        StoreRing(boxes, 5.75f, 0.8f, 2.2f, iron);
        StoreRing(boxes, 6.75f, 3.8f, 5, iron);
        StoreTube(boxes, 6.75f, 10, 11.2f, iron);
        StoreTube(boxes, 5.75f, 12.2f, 13.6f, iron);
        // Kimme: die Enden der Dauben, rundum in Stufen
        boxes.Add(new ModelBox(4.6f, 14, 2.6f, 11.4f, 14.7f, 3.6f, side));
        boxes.Add(new ModelBox(4.6f, 14, 12.4f, 11.4f, 14.7f, 13.4f, side));
        boxes.Add(new ModelBox(2.6f, 14, 4.6f, 3.6f, 14.7f, 11.4f, side));
        boxes.Add(new ModelBox(12.4f, 14, 4.6f, 13.4f, 14.7f, 11.4f, side));
        foreach (var (x, z) in new[] { (3.6f, 3.6f), (11.4f, 3.6f), (3.6f, 11.4f), (11.4f, 11.4f) })
            boxes.Add(new ModelBox(x, 14, z, x + 1, 14.7f, z + 1, side));
        boxes.Add(new ModelBox(7.4f, 5.6f, 14, 8.6f, 6.8f, 15.9f, brass));       // Zapfhahn: Rohr,
        boxes.Add(new ModelBox(7.5f, 4.2f, 14.9f, 8.5f, 5.6f, 15.9f, brass));     // Ausguss nach unten,
        boxes.Add(new ModelBox(7.7f, 6.8f, 15.1f, 8.3f, 7.8f, 15.7f, brass));     // Küken
        boxes.Add(new ModelBox(6.8f, 7.8f, 15.1f, 9.2f, 8.4f, 15.7f, brass));     // mit Griff
        return boxes;
    }

    /// <summary>Vorratsgefäß: Tonbauch auf schmalem Fuß, Schulter, enger Hals mit umgebundener Schnur, Holzdeckel mit Knauf, zwei Henkel.</summary>
    private static List<ModelBox> VesselModel()
    {
        var def = BlockRegistry.Get(BlockIds.Vessel);
        int side = def.TileSide, top = def.TileTop, wood = BlockRegistry.TileStoreFrame;
        var boxes = new List<ModelBox>();
        StoreRing(boxes, 3.2f, 0, 1, side, top);
        StoreRing(boxes, 4.4f, 1, 2.8f, side, top);
        StoreRingFull(boxes, 5.5f, 2.8f, 7.4f, side, top);
        StoreRingFull(boxes, 4.5f, 7.4f, 8.8f, side, top);
        StoreRing(boxes, 3.2f, 8.8f, 9.8f, side, top);
        boxes.Add(new ModelBox(5.9f, 9.8f, 5.9f, 10.1f, 11, 10.1f, side, TopTile: top));    // Hals
        boxes.Add(new ModelBox(5.6f, 9.9f, 5.6f, 10.4f, 10.7f, 10.4f, BlockRegistry.TileRope));
        StoreRing(boxes, 3, 11, 11.8f, side, top);                                               // Rand
        boxes.Add(new ModelBox(5.7f, 11.8f, 5.7f, 10.3f, 12.4f, 10.3f, wood));              // Deckel
        boxes.Add(new ModelBox(7.1f, 12.4f, 7.1f, 8.9f, 13, 8.9f, wood));                   // Knauf
        boxes.Add(new ModelBox(2, 6.6f, 7.4f, 3, 10.8f, 8.6f, side, TopTile: top));         // Henkel links
        boxes.Add(new ModelBox(3, 9.8f, 7.4f, 5.9f, 10.8f, 8.6f, side, TopTile: top));
        boxes.Add(new ModelBox(13, 6.6f, 7.4f, 14, 10.8f, 8.6f, side, TopTile: top));       // Henkel rechts
        boxes.Add(new ModelBox(10.1f, 9.8f, 7.4f, 13, 10.8f, 8.6f, side, TopTile: top));
        return boxes;
    }

    /// <summary>
    /// Legenest: rundes Körbchen aus acht geflochtenen Wandstücken mit gedrehtem Rand, hinten höher als vorn, innen Stroh und lose Halme.
    /// </summary>
    private static List<ModelBox> HenboxModel()
    {
        int weave = BlockRegistry.Get(BlockIds.Henbox).TileSide, rim = BlockRegistry.TileWickerRim, straw = BlockRegistry.TileStraw;
        var boxes = new List<ModelBox> { new(3.4f, 0, 3.4f, 12.6f, 0.8f, 12.6f, weave) };
        boxes.Add(new ModelBox(3.4f, 0, 3.4f, 12.6f, 0.7f, 12.6f, weave, RotY: 45, Ox: 8, Oz: 8));
        for (int k = 0; k < 8; k++)
        {
            float turn = k * 45;                                             // 0 = vorn (Süden), 180 = hinten
            float h = k switch { 0 => 3, 1 or 7 => 3.4f, 2 or 6 => 4, 3 or 5 => 4.6f, _ => 5 };
            boxes.Add(new ModelBox(5.2f, 0.4f, 13.2f, 10.8f, h, 14.6f, weave, RotY: turn, Ox: 8, Oz: 8));
            boxes.Add(new ModelBox(5, h - 0.2f, 12.9f, 11, h + 0.9f, 14.9f, rim, RotY: turn, Ox: 8, Oz: 8));
        }
        boxes.Add(new ModelBox(3.2f, 0.8f, 3.2f, 12.8f, 2.2f, 12.8f, straw));               // Stroh
        boxes.Add(new ModelBox(3.6f, 0.8f, 3.6f, 12.4f, 2.4f, 12.4f, straw, RotY: 45, Ox: 8, Oz: 8));
        boxes.Add(new ModelBox(3, 2.4f, 5.4f, 13, 2.9f, 6, straw, RotY: 24, Ox: 8, Oz: 8));  // lose Halme
        boxes.Add(new ModelBox(3.5f, 2.6f, 8.6f, 12.5f, 3.1f, 9.2f, straw, RotY: -38, Ox: 8, Oz: 8));
        boxes.Add(new ModelBox(4.5f, 2.3f, 10.8f, 11.5f, 2.8f, 11.4f, straw, RotY: 12, Ox: 8, Oz: 8));
        boxes.Add(new ModelBox(7, 2.2f, 3.5f, 7.6f, 3.3f, 11.5f, straw, RotY: 52, Ox: 8, Oz: 8));
        return boxes;
    }

    /// <summary>Futtertrog: V-förmige Bretterwanne mit Stirnbrettern und Eisenbändern auf einem Gestell mit Querhölzern.</summary>
    private static List<ModelBox> TroughModel()
    {
        var def = BlockRegistry.Get(BlockIds.Trough);
        int board = def.TileSide, inside = def.TileTop, wood = BlockRegistry.TileStoreFrame, iron = BlockRegistry.TileStoreIron;
        var boxes = new List<ModelBox>();
        foreach (float x in new[] { 1.4f, 12.8f })
        {
            boxes.Add(new ModelBox(x, 0, 4.4f, x + 1.8f, 3.2f, 6.2f, wood));       // Beine
            boxes.Add(new ModelBox(x, 0, 9.8f, x + 1.8f, 3.2f, 11.6f, wood));
            boxes.Add(new ModelBox(x + 0.2f, 1, 6.2f, x + 1.6f, 2.2f, 9.8f, wood)); // Querholz
        }
        boxes.Add(new ModelBox(3, 1.2f, 7.4f, 13, 2, 8.6f, wood));                  // Steg
        boxes.Add(new ModelBox(1.2f, 2.8f, 5.6f, 14.8f, 3.8f, 10.4f, board, TopTile: inside)); // Boden
        // schräge Seitenbretter (oben nach außen) mit zwei Eisenbändern
        boxes.Add(new ModelBox(0.6f, 2.8f, 9.8f, 15.4f, 7, 11, board, TopTile: inside, RotX: 18, Ox: 8, Oy: 2.8f, Oz: 9.8f));
        boxes.Add(new ModelBox(0.6f, 2.8f, 5, 15.4f, 7, 6.2f, board, TopTile: inside, RotX: -18, Ox: 8, Oy: 2.8f, Oz: 6.2f));
        foreach (float x in new[] { 3f, 11.8f })
        {
            boxes.Add(new ModelBox(x, 2.7f, 10.5f, x + 1.2f, 6.7f, 11.25f, iron, RotX: 18, Ox: 8, Oy: 2.8f, Oz: 9.8f));
            boxes.Add(new ModelBox(x, 2.7f, 4.75f, x + 1.2f, 6.7f, 5.5f, iron, RotX: -18, Ox: 8, Oy: 2.8f, Oz: 6.2f));
        }
        foreach (float x in new[] { 0.9f, 13.7f })
        {
            boxes.Add(new ModelBox(x, 2.4f, 5, x + 1.4f, 4.6f, 11, board));          // Stirnbretter, unten schmal, oben breit
            boxes.Add(new ModelBox(x, 4.6f, 4.2f, x + 1.4f, 6.4f, 11.8f, board));
        }
        return boxes;
    }

    /// <summary>
    /// Lagerschrank (Lagerbrett bis Lagerhaus): Sockel, unten Rahmentüren mit Knäufen ringsum, darüber die Ablage und ein offenes Fach
    /// mit Vorräten zwischen den Eckpfosten, Gesims. Das Lagerbuch trägt ein Buch, das Kontor eiserne Ecken, das Lagerhaus messingne.
    /// </summary>
    private static List<ModelBox> Cabinet(int tier)
    {
        int front = BlockRegistry.TileCupboard0 + tier - 1, frame = BlockRegistry.Get(StorageParts.Terminals[tier - 1]).TileTop;
        int iron = BlockRegistry.TileStoreIron, brass = BlockRegistry.TileBrass;
        int post = tier >= 3 ? iron : BlockRegistry.TileStoreFrame;
        var boxes = new List<ModelBox>
        {
            new(0.5f, 0, 0.5f, 15.5f, 1, 15.5f, frame),            // Sockel
            new(1.5f, 1, 1.5f, 14.5f, 9, 14.5f, front, TopTile: frame), // Türen
            new(0.4f, 9, 0.4f, 15.6f, 10.2f, 15.6f, frame),        // Ablage
            new(2.6f, 10.2f, 2.6f, 13.4f, 14, 13.4f, front),       // Fach
            new(0.3f, 14, 0.3f, 15.7f, 15.2f, 15.7f, frame),       // Gesims
        };
        foreach (var (x, z) in new[] { (0.8f, 0.8f), (13.4f, 0.8f), (0.8f, 13.4f), (13.4f, 13.4f) })
        {
            boxes.Add(new ModelBox(x, 1, z, x + 1.8f, 9, z + 1.8f, post));
            boxes.Add(new ModelBox(x, 10.2f, z, x + 1.8f, 14, z + 1.8f, post));
        }
        // Knäufe: ein Kasten quer durch gibt den Knauf vorn und hinten (bzw. links und rechts)
        foreach (float a in new[] { 6.2f, 8.8f })
        {
            boxes.Add(new ModelBox(a, 4.6f, 0.7f, a + 1, 5.8f, 15.3f, brass));
            boxes.Add(new ModelBox(0.7f, 4.6f, a, 15.3f, 5.8f, a + 1, brass));
        }
        switch (tier)
        {
            case 2:
                boxes.Add(new ModelBox(4.5f, 15.2f, 5, 11.5f, 16, 11, BlockRegistry.TileLedger));
                break;
            case >= 3:
                foreach (var (x, z) in new[] { (0.3f, 0.3f), (13.3f, 0.3f), (0.3f, 13.3f), (13.3f, 13.3f) })
                    boxes.Add(new ModelBox(x, 15.2f, z, x + 2.4f, 16, z + 2.4f, tier == 4 ? brass : iron));
                if (tier == 4) boxes.Add(new ModelBox(3.5f, 15.2f, 3.5f, 12.5f, 15.8f, 12.5f, frame));
                break;
        }
        return boxes;
    }

    /// <summary>Lagerzugang als Block: Bohlenkiste mit Pfeilen zwischen vier Eisenkanten, an jeder Seite ein Stutzen mit Messingring.</summary>
    private static List<ModelBox> PortBlock()
    {
        int box = BlockRegistry.Get(BlockIds.StoragePort).TileSide, mouth = BlockRegistry.TilePortMouth, iron = BlockRegistry.TileStoreIron;
        var boxes = new List<ModelBox>
        {
            new(2.2f, 2.2f, 2.2f, 13.8f, 13.8f, 13.8f, box),
            new(0, 5, 5, 2.2f, 11, 11, mouth), new(13.8f, 5, 5, 16, 11, 11, mouth),
            new(5, 0, 5, 11, 2.2f, 11, mouth), new(5, 13.8f, 5, 11, 16, 11, mouth),
            new(5, 5, 0, 11, 11, 2.2f, mouth), new(5, 5, 13.8f, 11, 11, 16, mouth),
        };
        foreach (var (x, z) in new[] { (1.8f, 1.8f), (12.4f, 1.8f), (1.8f, 12.4f), (12.4f, 12.4f) })
            boxes.Add(new ModelBox(x, 1.8f, z, x + 1.8f, 14.2f, z + 1.8f, iron));
        return boxes;
    }

    /// <summary>Lagermelder als Block: Messingglocke mit Klöppel in einem Holzbock; meldet er, glüht die Glocke.</summary>
    private static List<ModelBox> AlarmBlock(ushort id)
    {
        int bell = BlockRegistry.Get(id).TileSide, wood = BlockRegistry.TileStoreFrame, iron = BlockRegistry.TileStoreIron;
        return
        [
            new(3, 0, 3, 13, 1.2f, 13, wood),                                           // Grundbrett
            new(3, 1.2f, 7, 4.4f, 9, 9, wood), new(11.6f, 1.2f, 7, 13, 9, 9, wood),     // Ständer
            new(3, 9, 6.6f, 13, 10, 9.4f, wood),                                        // Querholz
            new(7.2f, 8, 7.2f, 8.8f, 9, 8.8f, iron),                                    // Aufhängung
            new(6.4f, 7, 6.4f, 9.6f, 8, 9.6f, bell),                                    // Haube
            new(5.4f, 4.4f, 5.9f, 10.6f, 7, 10.1f, bell), new(5.9f, 4.4f, 5.4f, 10.1f, 7, 10.6f, bell),
            new(4.5f, 3.4f, 5.2f, 11.5f, 4.4f, 10.8f, bell), new(5.2f, 3.4f, 4.5f, 10.8f, 4.4f, 11.5f, bell), // Schlagring
            new(7.3f, 2, 7.3f, 8.7f, 3.6f, 8.7f, iron),                                 // Klöppel
        ];
    }

    /// <summary>
    /// Teil an der Leitung (<see cref="StorageParts.Parts"/>) an der Seite <paramref name="dir"/>: Lagerbrett-Tafel, Lagerzugang oder
    /// Lagermelder; <paramref name="shift"/> schiebt es längs der Seite (für den Gegenstand in die Mitte).
    /// </summary>
    public static IReadOnlyList<ModelBox> PartModel(ushort part, int dir, float shift = 0)
    {
        int tier = StorageParts.TierOfItem(part);
        if (tier > 0) return TerminalPanel(tier, dir, shift);
        int iron = BlockRegistry.TileStoreIron;
        var local = new List<ModelBox>
        {
            new(-2.2f, -2.2f, 1.5f, 2.2f, 2.2f, 4.5f, BlockRegistry.TilePipe),      // Stutzen zur Leitung
            new(-2.8f, -2.8f, 3.5f, 2.8f, 2.8f, 4.5f, iron),                        // Eisenband
        };
        if (part == BlockIds.StoragePort)
        {
            // Lagerzugang: Eisenplatte, Bohlenkiste mit den Pfeilen, Eisenecken, vorn die Öffnung mit Messingring, an der Trichter,
            // Bänder und Greifer abgeben
            int box = BlockRegistry.Get(BlockIds.StoragePort).TileSide;
            local.Add(new ModelBox(-7, -7, 4.5f, 7, 7, 5.5f, iron));
            local.Add(new ModelBox(-6, -6, 5.5f, 6, 6, 7.5f, box, TopTile: box));
            foreach (var (x, y) in new[] { (-6.5f, -6.5f), (4.7f, -6.5f), (-6.5f, 4.7f), (4.7f, 4.7f) })
                local.Add(new ModelBox(x, y, 5.3f, x + 1.8f, y + 1.8f, 7.8f, iron));
            local.Add(new ModelBox(-2.8f, -2.8f, 7.5f, 2.8f, 2.8f, 7.95f, BlockRegistry.TilePortMouth));
        }
        else if (dir is 2 or 3)
        {
            // Lagermelder oben oder unten an der Leitung: die Glocke zeigt mit der Öffnung nach außen
            int bell = BlockRegistry.Get(part).TileSide;
            local.Add(new ModelBox(-4.8f, -4.8f, 4.5f, 4.8f, 4.8f, 5.3f, BlockRegistry.TileStoreFrame));
            local.Add(new ModelBox(-2, -2, 5.3f, 2, 2, 6, bell, TopTile: bell));
            local.Add(new ModelBox(-3, -2.3f, 6, 3, 2.3f, 7.1f, bell, TopTile: bell));
            local.Add(new ModelBox(-2.3f, -3, 6, 2.3f, 3, 7.1f, bell, TopTile: bell));
            local.Add(new ModelBox(-4, -2.9f, 7.1f, 4, 2.9f, 7.7f, bell, TopTile: bell));
            local.Add(new ModelBox(-2.9f, -4, 7.1f, 2.9f, 4, 7.7f, bell, TopTile: bell));
            local.Add(new ModelBox(-0.8f, -0.8f, 7.7f, 0.8f, 0.8f, 7.95f, iron));
        }
        else
        {
            // Lagermelder an der Seite: Brett mit Ausleger, daran hängt die Glocke mit Klöppel; meldet er, glüht sie
            int bell = BlockRegistry.Get(part).TileSide;
            local.Add(new ModelBox(-4.6f, -4.6f, 4.5f, 4.6f, 5.2f, 5.3f, BlockRegistry.TileStoreFrame));
            local.Add(new ModelBox(-0.9f, 3.8f, 5.3f, 0.9f, 5, 7.2f, iron));                  // Ausleger
            local.Add(new ModelBox(-1.3f, 2.4f, 5.6f, 1.3f, 3.8f, 7.4f, bell, TopTile: bell)); // Haube
            local.Add(new ModelBox(-2.6f, -1, 5.3f, 2.6f, 2.4f, 7.7f, bell, TopTile: bell));   // Flanke
            local.Add(new ModelBox(-3.8f, -2.4f, 5.2f, 3.8f, -1, 7.95f, bell, TopTile: bell)); // Schlagring
            local.Add(new ModelBox(-0.8f, -4, 6, 0.8f, -2.4f, 7.4f, iron));                    // Klöppel
        }
        return local.Select(b => Lay(b with { Z0 = b.Z0 + shift, Z1 = b.Z1 + shift }, dir)).ToList();
    }

    /// <summary>
    /// Lagerbrett als Schautafel an der Leitung: Rückwand mit den Fächern (dieselbe Kachel wie am Schrank), vorspringende Rahmenleisten
    /// und Fachböden, oben ein Messingstreifen mit Zifferblatt und zwei Knöpfen, Eckkappen aus Messing (ab dem Lagerkontor Eisen), dahinter ein
    /// Stutzen mit Eisenband zur Leitung. Im lokalen Rahmen (+Z zur Seite <paramref name="dir"/>) gebaut und hineingedreht;
    /// <paramref name="shift"/> schiebt längs +Z (für den Gegenstand in die Mitte).
    /// </summary>
    public static IReadOnlyList<ModelBox> TerminalPanel(int tier, int dir, float shift = 0)
    {
        var def = BlockRegistry.Get(StorageParts.Terminals[tier - 1]);
        int screen = def.TileSide, frame = def.TileTop, iron = BlockRegistry.TileStoreIron, brass = BlockRegistry.TileBrass;
        var local = new List<ModelBox>
        {
            new(-7, -7, 4.5f, 7, 7, 7.1f, frame),                                   // Rückwand
            new(-6, -6, 7.1f, 6, 6, 7.5f, screen, TopTile: screen),                 // Fächer
            new(-7.3f, 6, 6.6f, 7.3f, 7.3f, 7.8f, frame),                           // Rahmen
            new(-7.3f, -7.3f, 6.6f, 7.3f, -6, 7.8f, frame),
            new(-7.3f, -6, 6.6f, -6, 6, 7.8f, frame),
            new(6, -6, 6.6f, 7.3f, 6, 7.8f, frame),
            new(-6, -0.6f, 7.5f, 6, -0.05f, 7.75f, frame),                          // Fachböden
            new(-6, -5.1f, 7.5f, 6, -4.55f, 7.75f, frame),
            new(-6, 3.2f, 7.5f, 6, 5.8f, 7.7f, BlockRegistry.TileGauge),            // Messingstreifen mit Zifferblatt
            new(-2.2f, -2.2f, 1.5f, 2.2f, 2.2f, 4.5f, BlockRegistry.TilePipe),      // Stutzen zur Leitung
            new(-2.8f, -2.8f, 3.5f, 2.8f, 2.8f, 4.5f, iron),                        // Eisenband
        };
        foreach (var (x, y) in new[] { (-7.6f, -7.6f), (5.6f, -7.6f), (-7.6f, 5.6f), (5.6f, 5.6f) })
            local.Add(new ModelBox(x, y, 6.3f, x + 2, y + 2, 8, tier >= 3 ? iron : brass));
        if (tier == 2) local.Add(new ModelBox(-3, 7.3f, 4.6f, 3, 8, 7.4f, BlockRegistry.TileLedger)); // Lagerbuch obenauf
        if (tier == 4) local.Add(new ModelBox(-4.5f, 7.3f, 6.8f, 4.5f, 8, 7.6f, brass));              // Messingleiste
        return local.Select(b => Lay(b with { Z0 = b.Z0 + shift, Z1 = b.Z1 + shift }, dir)).ToList();
    }
}
