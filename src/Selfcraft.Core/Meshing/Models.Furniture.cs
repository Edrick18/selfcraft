using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Sitzmöbel und Tische. Gebaut wird mit der Vorderseite nach Norden (−Z), dann gedreht (<see cref="Facing"/>); Bank und Tisch liegen längs X.
/// Maße in Pixeln. Rundes ist ein Achteck aus vier Quadern (<see cref="Drum"/>), Gedrechseltes sind wenige übereinander (<see cref="Spindle"/>).
/// </summary>
public static partial class Models
{
    private static int Fu(int k) => Furniture.Tile(k);

    private static IReadOnlyList<ModelBox>? FurnitureBlock(ushort id) => Modern.ItemOf(id) switch
    {
        Furniture.Stump => StumpStool(id != Furniture.Stump),
        Furniture.Tripod => TripodStool(),
        Furniture.StoneTable => StoneTableShape(),
        Furniture.SideTable => SideTableShape(),
        Furniture.Chair => Facing(Modern.FacingOf(id), ChairShape(Modern.StateOf(id) / 4)),
        Furniture.Armchair => Facing(Modern.FacingOf(id), ArmchairShape()),
        Furniture.TubeChair => Facing(Modern.FacingOf(id), TubeChairShape()),
        Furniture.OfficeChair => Facing(Modern.FacingOf(id), OfficeChairShape()),
        Furniture.Desk => Facing(Modern.FacingOf(id), DeskShape()),
        _ when Furniture.IsJoining(id) => FurnitureForm(id, 0),
        _ => null,
    };

    /// <summary>In der Hand und im Fach: Sitze mit Lehne zeigen ihre Vorderseite.</summary>
    private static IReadOnlyList<ModelBox>? FurnitureItem(ushort id) => Modern.KindAt(id) is { Faced: true } ? Separate(FurnitureBlock((ushort)(Modern.FacingBase(id) + 2))!) : null;

    /// <summary>Bank und Tische je nach Nachbarn (<see cref="Furniture.Mask"/>).</summary>
    private static IReadOnlyList<ModelBox> FurnitureForm(ushort id, int mask)
    {
        int axis = Furniture.AxisOf(id);
        if (axis == 1) mask = AlongZ(mask);
        var parts = Modern.ItemOf(id) switch
        {
            Furniture.Bench => BenchShape(mask),
            Furniture.SteelTable => SteelTableShape(mask),
            _ => WoodTableShape(mask),
        };
        return axis == 1 ? Facing(1, parts) : parts;
    }

    /// <summary>Die Nachbarn eines Stücks längs Z, wie sie liegen, bevor es nach Osten gedreht wird: Osten wird aus Norden, Süden aus Osten.</summary>
    private static int AlongZ(int mask) =>
        ((mask & Furniture.JoinSouth) != 0 ? Furniture.JoinEast : 0) | ((mask & Furniture.JoinNorth) != 0 ? Furniture.JoinWest : 0)
        | ((mask & Furniture.JoinWest) != 0 ? Furniture.JoinSouth : 0) | ((mask & Furniture.JoinEast) != 0 ? Furniture.JoinNorth : 0);

    /// <summary>
    /// Nach Norden Gebautes drehen (0 Norden, 1 Osten, 2 Süden, 3 Westen). Anders als bei <see cref="TurnFront"/> dreht die Maserung mit. Teile, die um
    /// X und Z zugleich geneigt sind, stimmen nur bei kleinen Winkeln.
    /// </summary>
    private static ModelBox[] Facing(int facing, IReadOnlyList<ModelBox> parts) => [.. TurnFront(facing, parts).Select(p =>
        (facing & 1) == 1 && p.Grain is 0 or 2 ? p with { Grain = 2 - p.Grain } : p)];

    // ---------------- Bausteine ----------------

    /// <summary>Holzleiste: die Maserung läuft der Länge nach, an den Enden Stirnholz. <paramref name="shift"/> verschiebt die Kachel, damit keine zwei gleich aussehen.</summary>
    private static ModelBox Lath(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float shift = 0)
    {
        float dx = x1 - x0, dy = y1 - y0, dz = z1 - z0;
        int grain = dx >= dy && dx >= dz ? 0 : dy >= dz ? 1 : 2;
        return new(x0, y0, z0, x1, y1, z1, Fu(tile), Fu(tile + 1), Grain: grain, Du: shift * 0.37f % 1, Dv: shift * 0.61f % 1);
    }

    /// <summary>
    /// Stehende runde Scheibe: ein Achteck. Die vier Deckel liegen eine Spur untereinander, sonst flimmern sie; die Böden ebenso, bei dünnen Scheiben
    /// rückt dafür das ganze Stück tiefer.
    /// </summary>
    private static void Drum(List<ModelBox> l, float x, float z, float r, float y0, float y1, int tile, int top = -1, float turn = 0)
    {
        const float step = 0.08f;
        float s = r * 0.4142f, below = y1 - y0 > 0.6f ? step : -step;
        for (int k = 0; k < 4; k++)
            l.Add(new(x - r, y0 + k * below, z - s, x + r, y1 - k * step, z + s, tile, RotY: turn + k * 45, Ox: x, Oz: z, TopTile: top));
    }

    /// <summary>
    /// Gedrechselter Stab aus wenigen klaren Stücken, alle auf einer Achse: Höhe und Halbmesser von unten nach oben, <c>Square</c> bleibt vierkantig,
    /// sonst ist es ein sauberes Achteck.
    /// </summary>
    private static void Spindle(List<ModelBox> l, float x, float z, int tile, params (float Y0, float Y1, float R, bool Square)[] parts)
    {
        foreach (var (y0, y1, r, square) in parts)
        {
            float s = square ? r : r * 0.4142f;
            for (int k = 0; k < (square ? 1 : 4); k++)
                l.Add(new(x - r, y0 + k * 0.02f, z - s, x + r, y1 - k * 0.02f, z + s, Fu(tile), y1 - y0 > 2 * r ? Fu(tile + 1) : -1, RotY: k * 45, Ox: x, Oz: z, Grain: 1,
                    Du: (x + k) * 0.13f % 1, Dv: z * 0.17f % 1));
        }
    }

    // ---------------- Steinzeit ----------------

    /// <summary>Ein Stück Stamm: Wurzelanläufe unten, oben die Ringe, ein Aststumpf. Mit Fell: es hängt in Zipfeln über den Rand, mit einem Riemen festgebunden.</summary>
    private static List<ModelBox> StumpStool(bool fur)
    {
        int bark = BlockRegistry.TileLogSide, top = Fu(Furniture.TileStumpTop), wood = Fu(Furniture.TileOak);
        var l = new List<ModelBox>();
        Drum(l, 8, 8, 5.4f, 1, 6.6f, bark, top, 11);
        Drum(l, 8, 8, 4.7f, 6.7f, 7, top, top, 11); // die gesägte Fläche steht über der Rinde
        Drum(l, 8, 8, 5.8f, 0, 1.3f, bark, bark, 34);
        foreach (var (turn, far, high) in ((float, float, float)[])[(20, 7.1f, 1.9f), (95, 6.7f, 1.4f), (160, 7.2f, 2.3f), (232, 6.8f, 1.5f), (300, 7.0f, 1.8f)])
        {
            l.Add(new(8 + 4, 0, 6.9f, 8 + far, high * 0.6f, 9.1f, bark, RotY: turn, Ox: 8, Oz: 8));
            l.Add(new(8 + 4, 0, 7.2f, 8 + far - 0.8f, high, 8.8f, bark, RotY: turn, Ox: 8, Oz: 8));
        }
        l.Add(new(12.6f, 3.4f, 7.3f, 14, 4.9f, 8.7f, bark, wood, RotY: 128, Ox: 8, Oz: 8)); // Aststumpf
        if (!fur) return l;

        int pelt = Fu(Furniture.TileFur), skin = Fu(Furniture.TileHideEdge);
        Drum(l, 8, 8, 5.9f, 6.9f, 7.7f, pelt, pelt, 11);
        Drum(l, 8, 8, 5.2f, 7.7f, 8.05f, pelt, pelt, 28);
        // Zipfel rundum, verschieden lang; innen schaut die helle Haut hervor
        foreach (var (turn, wide, down) in ((float, float, float)[])[(11, 2.3f, 2.4f), (56, 2.1f, 4.1f), (101, 2.3f, 1.8f), (146, 1.7f, 3.5f), (191, 2.3f, 2.9f), (236, 2.1f, 1.7f), (281, 2.3f, 4.4f), (326, 1.8f, 2.2f)])
        {
            l.Add(new(8 - wide, 7.6f - down, 8 + 5.65f, 8 + wide, 7.55f, 8 + 6.15f, pelt, RotY: turn, Ox: 8, Oz: 8));
            l.Add(new(8 - wide * 0.55f, 7.6f - down - 1, 8 + 5.6f, 8 + wide * 0.4f, 7.7f - down, 8 + 6, pelt, RotY: turn, Ox: 8, Oz: 8));
            l.Add(new(8 - wide * 0.85f, 7.5f - down - 0.2f, 8 + 5.45f, 8 + wide * 0.8f, 7, 8 + 5.66f, skin, RotY: turn, Ox: 8, Oz: 8));
        }
        return l;
    }

    /// <summary>Eine Steinplatte mit gebrochenen Kanten auf zwei Stammstücken, mit Steinen verkeilt.</summary>
    private static List<ModelBox> StoneTableShape()
    {
        int slab = Fu(Furniture.TileSlab), side = Fu(Furniture.TileSlabSide), bark = BlockRegistry.TileLogSide, end = Fu(Furniture.TileStumpTop);
        var l = new List<ModelBox>
        {
            // oben eben, die Ränder ungleich ausgebrochen
            new(0, 13.4f, 1.1f, 16, 16, 14.7f, side, TopTile: slab),
            new(1.2f, 13.6f, 0, 15.1f, 15.98f, 1.1f, side, TopTile: slab),
            new(0.8f, 13.5f, 14.7f, 12.9f, 15.97f, 16, side, TopTile: slab),
            new(12.9f, 14.1f, 14.7f, 15.4f, 15.9f, 15.6f, side, TopTile: slab),
            new(1.2f, 12.5f, 1.8f, 14.6f, 13.4f, 13.8f, side, TopTile: side),
            new(2.6f, 11.8f, 3, 12.8f, 12.5f, 12.4f, side, TopTile: side),
            new(4.4f, 0, 11.4f, 6.6f, 0.9f, 13, slab, RotY: 24, Ox: 5.5f, Oz: 12), // Keile am Boden
            new(9.2f, 0, 3.1f, 11, 1.1f, 4.6f, slab, RotY: -31, Ox: 10, Oz: 4),
        };
        Drum(l, 4.1f, 8, 2.9f, 0.5f, 11.9f, bark, end, 9);
        Drum(l, 4.1f, 8, 3.25f, 0, 0.9f, bark, bark, 30);
        Drum(l, 11.9f, 8, 2.7f, 0.5f, 11.85f, bark, end, 26);
        Drum(l, 11.9f, 8, 3.1f, 0, 1.1f, bark, bark, 3);
        l.Add(new(3.2f, 6.5f, 4.6f, 4.6f, 7.8f, 6, bark, Fu(Furniture.TileOak), RotY: 20, Ox: 4, Oz: 8)); // Aststümpfe
        l.Add(new(11.3f, 3.2f, 10, 12.5f, 4.4f, 11.3f, bark, Fu(Furniture.TileOak), RotY: -24, Ox: 12, Oz: 8));
        return l;
    }

    // ---------------- Kupfer ----------------

    /// <summary>Runder Sitz mit flacher Mulde, drei schräge Beine, die durch den Sitz gezapft und verkeilt sind, unten Sprossen.</summary>
    private static List<ModelBox> TripodStool()
    {
        int beech = Fu(Furniture.TileBeech), end = Fu(Furniture.TileBeechEnd), copper = Fu(Furniture.TileCopper);
        var l = new List<ModelBox>();
        Drum(l, 8, 8, 5.6f, 5.3f, 6.7f, beech, beech, 15);
        Drum(l, 8, 8, 5, 4.8f, 5.35f, beech, beech, 15);
        for (int k = 0; k < 16; k++) // ein Wulst als Rand, die Mitte liegt tiefer
            l.Add(new(6.85f, 6.5f, 2.35f, 9.15f, 7, 3.45f, beech, RotY: 15 + k * 22.5f, Ox: 8, Oz: 8, Grain: 0, Du: k * 0.21f));
        for (int k = 0; k < 3; k++)
        {
            float turn = 15 + k * 120;
            const float tilt = 13;
            ModelBox Leg(float r, float from, float to, float shift) => new(8 - r, from, 4.9f - r, 8 + r, to, 4.9f + r, beech, end,
                RotX: tilt, RotY: turn, Ox: 8, Oy: 6.5f, Oz: 8, Grain: 1, Du: k * 0.31f + shift);
            l.Add(Leg(0.95f, 1.6f, 4.6f, 0));
            l.Add(Leg(0.75f, -0.4f, 1.8f, 0.2f)); // unten dünner
            l.Add(Leg(0.62f, 4.5f, 6.98f, 0.4f) with { EndTile = Fu(Furniture.TileOakEnd) }); // der Zapfen geht durch den Sitz
            l.Add(Leg(1.06f, 1.35f, 1.75f, 0.6f) with { Tile = copper, EndTile = copper });
            // Sprosse von Bein zu Bein: sie liegt auf der Seite gegenüber der Ecke
            l.Add(new(3.7f, 2.35f, 10.35f, 12.3f, 3.15f, 11.15f, beech, end, RotY: turn, Ox: 8, Oz: 8, Grain: 0, Dv: k * 0.27f));
        }
        return l;
    }

    // ---------------- Bronze ----------------

    /// <summary>
    /// Bank längs X: zwei Bohlen auf Wangen, darunter ein Längsholz, das am Ende durch die Wange geht und mit einem Keil sitzt. In einer langen Reihe
    /// stehen Wangen an den Enden und unter jedem Stück dazwischen.
    /// </summary>
    private static List<ModelBox> BenchShape(int mask)
    {
        bool east = (mask & Furniture.JoinEast) != 0, west = (mask & Furniture.JoinWest) != 0;
        int oak = Furniture.TileOak, bronze = Fu(Furniture.TileBronze);
        float x0 = west ? 0 : 0.4f, x1 = east ? 16 : 15.6f;
        var l = new List<ModelBox>
        {
            Lath(x0, 5.5f, 4, x1, 7, 7.92f, oak, 1), Lath(x0, 5.5f, 8.08f, x1, 6.96f, 12, oak, 2.4f),
            Lath(west ? 0 : 1.9f, 5.1f, 5, east ? 16 : 14.1f, 5.52f, 11, oak, 3), // Leiste darunter, sonst sähe man durch die Fuge
        };
        void Wange(float x)
        {
            l.Add(Lath(x - 0.75f, 2, 5.4f, x + 0.75f, 5.3f, 10.6f, oak, x));
            l.Add(Lath(x - 0.75f, 0.9f, 4.7f, x + 0.75f, 2.05f, 11.3f, oak, x + 0.4f));
            l.Add(Lath(x - 0.8f, 0, 4.2f, x + 0.8f, 0.95f, 6.6f, oak, x + 0.7f)); // Füße
            l.Add(Lath(x - 0.8f, 0, 9.4f, x + 0.8f, 0.95f, 11.8f, oak, x + 0.9f));
            foreach (float z in (float[])[5.4f, 6.9f, 9.1f, 10.6f]) l.Add(new(x - 0.3f, 6.9f, z - 0.3f, x + 0.3f, 7.09f, z + 0.3f, bronze)); // Nägel
        }
        if (!west) Wange(2.7f);
        if (!east) Wange(13.3f);
        if (west && east) Wange(8);
        l.Add(Lath(west ? 0 : 1.1f, 3, 7.35f, east ? 16 : 14.9f, 4.2f, 8.65f, oak, 5));
        if (!west) l.Add(Lath(1.4f, 2.3f, 7.75f, 1.95f, 4.9f, 8.25f, oak, 6)); // Keile
        if (!east) l.Add(Lath(14.05f, 2.3f, 7.75f, 14.6f, 4.9f, 8.25f, oak, 7));
        return l;
    }

    /// <summary>
    /// Holztisch längs X: vier Bohlen, an freien Enden eine Hirnleiste quer davor, darunter die Zarge. Gedrechselte Beine nur an den Ecken der ganzen
    /// Tafel, über jedem zwei Holznägel.
    /// </summary>
    private static List<ModelBox> WoodTableShape(int mask)
    {
        bool east = (mask & Furniture.JoinEast) != 0, west = (mask & Furniture.JoinWest) != 0, south = (mask & Furniture.JoinSouth) != 0, north = (mask & Furniture.JoinNorth) != 0;
        int wood = Furniture.TileOldOak, dark = Fu(Furniture.TileShadow);
        float x0 = west ? 0 : 1.7f, x1 = east ? 16 : 14.3f;
        var l = new List<ModelBox>();
        for (int k = 0; k < 4; k++)
        {
            float a = k * 4 + (k == 0 && !north ? 0.12f : 0.07f), b = k * 4 + 4 - (k == 3 && !south ? 0.12f : 0.07f);
            l.Add(Lath(x0, 14.4f, a, x1, k % 2 == 0 ? 16 : 15.94f, b, wood, k * 1.7f + 0.3f));
        }
        l.Add(new(west ? 0 : 0.8f, 14.2f, north ? 0 : 0.7f, east ? 16 : 15.2f, 15.2f, south ? 16 : 15.3f, dark)); // Schatten in den Fugen
        if (!west) l.Add(Lath(0, 14.35f, north ? 0 : 0.05f, 1.62f, 16, south ? 16 : 15.95f, wood, 8));
        if (!east) l.Add(Lath(14.38f, 14.35f, north ? 0 : 0.05f, 16, 16, south ? 16 : 15.95f, wood, 9));

        // Zarge: ein Brett an jeder freien Seite, von Bein zu Bein
        if (!north) l.Add(Lath(west ? 0 : 1.5f, 12.1f, 1.5f, east ? 16 : 14.5f, 14.3f, 2.4f, wood, 10));
        if (!south) l.Add(Lath(west ? 0 : 1.5f, 12.1f, 13.6f, east ? 16 : 14.5f, 14.3f, 14.5f, wood, 11));
        if (!west) l.Add(Lath(1.5f, 12.12f, north ? 0 : 1.6f, 2.4f, 14.28f, south ? 16 : 14.4f, wood, 12));
        if (!east) l.Add(Lath(13.6f, 12.12f, north ? 0 : 1.6f, 14.5f, 14.28f, south ? 16 : 14.4f, wood, 13));

        int peg = Fu(Furniture.TileOldOakEnd);
        foreach (var (e, s) in Furniture.LegCorners(mask))
        {
            float x = e ? 13.9f : 2.1f, z = s ? 13.9f : 2.1f;
            l.Add(Lath(x - 1.1f, 10.4f, z - 1.1f, x + 1.1f, 14.35f, z + 1.1f, wood, x + z)); // der eckige Kopf
            Spindle(l, x, z, wood, (9.8f, 10.5f, 1.15f, false), (3.1f, 9.9f, 0.9f, false), (2.1f, 3.15f, 1.25f, false), (0, 2.15f, 0.85f, true));
            float outX = e ? 1 : -1, outZ = s ? 1 : -1;
            foreach (float y in (float[])[12.5f, 13.5f]) // Holznägel, von beiden freien Seiten
            {
                l.Add(new(x - 0.25f, y - 0.25f, z + outZ * 1.1f - 0.1f, x + 0.25f, y + 0.25f, z + outZ * 1.1f + 0.1f, peg));
                l.Add(new(x + outX * 1.1f - 0.1f, y - 0.65f, z - 0.25f, x + outX * 1.1f + 0.1f, y - 0.15f, z + 0.25f, peg));
            }
        }
        return l;
    }

    /// <summary>Kleiner Tisch mit abgeschrägten Ecken auf einer gedrechselten Säule, unten drei geschwungene Füße.</summary>
    private static List<ModelBox> SideTableShape()
    {
        int beech = Fu(Furniture.TileBeech), end = Fu(Furniture.TileBeechEnd), bronze = Fu(Furniture.TileBronze);
        var l = new List<ModelBox>
        {
            Lath(0, 14.7f, 2.6f, 16, 16, 7.95f, Furniture.TileBeech, 1), Lath(0, 14.7f, 8.05f, 16, 15.97f, 13.4f, Furniture.TileBeech, 2.2f),
            Lath(1.2f, 14.7f, 1.2f, 14.8f, 15.98f, 2.55f, Furniture.TileBeech, 3.1f), Lath(2.6f, 14.7f, 0, 13.4f, 15.96f, 1.16f, Furniture.TileBeech, 3.9f),
            Lath(1.2f, 14.7f, 13.45f, 14.8f, 15.98f, 14.8f, Furniture.TileBeech, 5), Lath(2.6f, 14.7f, 14.84f, 13.4f, 15.96f, 16, Furniture.TileBeech, 6),
            new(1.6f, 14, 3.2f, 14.4f, 14.75f, 12.8f, beech, end, Grain: 0), new(3.2f, 14.02f, 1.6f, 12.8f, 14.73f, 14.4f, beech, end, Grain: 0),
            new(4, 13.2f, 7, 12, 14.05f, 9, beech, end, Grain: 0), new(7, 13.22f, 4, 9, 14.03f, 12, beech, end, Grain: 2), // Kreuz unter der Platte
        };
        Spindle(l, 8, 8, Furniture.TileBeech, (12.1f, 13.3f, 2, false), (7.9f, 12.15f, 1.15f, false), (5.4f, 7.95f, 1.9f, false), (4.3f, 5.45f, 1.2f, false), (1.7f, 4.35f, 1.7f, false));
        Drum(l, 8, 8, 1.35f, 11.2f, 11.75f, bronze, bronze);
        for (int k = 0; k < 3; k++)
        {
            ModelBox Foot(float from, float y, float to, float high, float wide) => new(8 - wide, y, 8 - to, 8 + wide, y + high, 8 - from, beech, end, RotY: k * 120, Ox: 8, Oz: 8, Grain: 2, Du: k * 0.3f);
            l.Add(Foot(1, 2.6f, 3.4f, 1.3f, 0.7f));
            l.Add(Foot(2.6f, 1.7f, 5, 1.3f, 0.68f));
            l.Add(Foot(4.2f, 0.8f, 6.3f, 1.2f, 0.66f));
            l.Add(Foot(5.4f, 0, 7.4f, 0.95f, 0.8f));
        }
        return l;
    }

    // ---------------- Eisen ----------------

    /// <summary>
    /// Stuhl mit Sprossenlehne: schräge Hinterbeine, die in die Lehne auslaufen, vorn gedrechselte Beine, ringsum Stege. Auf dem Sitz ein Kissen mit Keder
    /// und Knöpfen, an den Pfosten festgebunden.
    /// </summary>
    private static List<ModelBox> ChairShape(int cover)
    {
        int wood = Furniture.TileOak, cloth = Fu(Furniture.TileCloth + cover), piping = Fu(Furniture.TilePiping + cover), iron = Fu(Furniture.TileIron);
        const float lean = 7, footOut = -8;
        var l = new List<ModelBox>();
        ModelBox Back(float x0, float y0, float z0, float x1, float y1, float z1, float shift) => Lath(x0, y0, z0, x1, y1, z1, wood, shift) with { RotX = lean, Ox = 8, Oy = 6, Oz = 12.8f };

        foreach (float x in (float[])[3, 13])
        {
            // vorn: gedrechselt
            Spindle(l, x, 3, wood, (3.5f, 5.75f, 0.9f, true), (0.9f, 3.55f, 0.75f, false), (0, 0.95f, 0.95f, false));
            // hinten: unten schräg nach außen, oben die Lehne
            l.Add(Lath(x - 0.8f, -0.15f, 12, x + 0.8f, 6.1f, 13.6f, wood, x) with { RotX = footOut, Ox = 8, Oy = 6, Oz = 12.8f });
            l.Add(Back(x - 0.75f, 5.9f, 12.05f, x + 0.75f, 14.9f, 13.55f, x + 1));
            l.Add(Back(x - 0.5f, 14.9f, 12.3f, x + 0.5f, 15.35f, 13.3f, x + 2)); // Knauf auf dem Pfosten
            l.Add(Back(x - 0.8f, 15.3f, 12, x + 0.8f, 16.2f, 13.6f, x + 3));
            // Stege an den Seiten
            l.Add(Lath(x - 0.4f, 2, 3, x + 0.4f, 2.8f, 13, wood, x + 4));
        }
        l.Add(Lath(3, 2.3f, 7.3f, 13, 3.05f, 8.1f, wood, 1)); // Quersteg
        l.Add(Lath(3, 2.9f, 12.9f, 13, 3.6f, 13.6f, wood, 2));
        // Zarge und Sitzbrett
        l.Add(Lath(3, 4.4f, 2.5f, 13, 5.7f, 3.4f, wood, 3));
        l.Add(Lath(2.6f, 4.45f, 3, 3.4f, 5.72f, 12.6f, wood, 4));
        l.Add(Lath(12.6f, 4.45f, 3, 13.4f, 5.72f, 12.6f, wood, 5));
        l.Add(Lath(3, 4.4f, 12.2f, 13, 5.7f, 13, wood, 6));
        l.Add(Lath(2, 5.7f, 1.9f, 14, 6.3f, 12.4f, wood, 7) with { Grain = 2 });
        l.Add(Lath(2.4f, 5.72f, 1.6f, 13.6f, 6.28f, 1.95f, wood, 8));

        // Kissen: ein Keder rundum, vier Knöpfe
        l.Add(new(2.75f, 6.25f, 2.55f, 13.25f, 7.25f, 11.75f, cloth));
        l.Add(new(3.4f, 7.2f, 3.2f, 12.6f, 7.6f, 11.1f, cloth, Du: 0.3f, Dv: 0.1f));
        l.Add(new(2.6f, 6.6f, 2.4f, 13.4f, 6.92f, 2.72f, piping));
        l.Add(new(2.6f, 6.6f, 11.58f, 13.4f, 6.92f, 11.9f, piping));
        l.Add(new(2.6f, 6.6f, 2.7f, 2.92f, 6.92f, 11.6f, piping));
        l.Add(new(13.08f, 6.6f, 2.7f, 13.4f, 6.92f, 11.6f, piping));
        foreach (float x in (float[])[6, 10])
        foreach (float z in (float[])[5.6f, 8.8f])
            l.Add(new(x - 0.4f, 7.5f, z - 0.4f, x + 0.4f, 7.72f, z + 0.4f, piping));
        foreach (float x in (float[])[3, 13]) l.Add(new(x - 0.95f, 6.5f, 11.7f, x + 0.95f, 7, 13.75f, piping)); // Bänder um die Pfosten

        // Lehne: Querholz, drei Sprossen, oben ein geschwungenes Kopfholz
        l.Add(Back(3.6f, 8.4f, 12.45f, 12.4f, 9.3f, 13.2f, 9));
        foreach (float x in (float[])[5.4f, 8, 10.6f])
        {
            l.Add(Back(x - 0.45f, 9.2f, 12.5f, x + 0.45f, 13.6f, 13.15f, x + 5));
            l.Add(Back(x - 0.7f, 10.7f, 12.4f, x + 0.7f, 12.1f, 13.25f, x + 6));
        }
        l.Add(Back(3.5f, 13.3f, 12.3f, 12.5f, 14.8f, 13.3f, 10));
        l.Add(Back(5, 14.75f, 12.35f, 11, 15.4f, 13.25f, 11));
        l.Add(Back(6.6f, 15.35f, 12.4f, 9.4f, 15.8f, 13.2f, 12));
        foreach (float x in (float[])[2.25f, 13.75f]) // geschmiedete Nägel an den Zapfen
        foreach (float y in (float[])[5.1f, 14])
            l.Add(new(x - 0.2f, y - 0.2f, y > 6 ? 13.6f : 12.5f, x + 0.2f, y + 0.2f, y > 6 ? 14 : 12.9f, iron));
        return l;
    }

    // ---------------- Stahl und Dampf ----------------

    /// <summary>
    /// Ledersessel: geheftete Lehne mit Wulst oben, gerollte Armlehnen, dickes Sitzkissen mit Keder, Messingnägel an den Kanten und gedrechselte Füße mit
    /// Messingkappen.
    /// </summary>
    private static List<ModelBox> ArmchairShape()
    {
        int leather = Fu(Furniture.TileLeather), dark = Fu(Furniture.TileLeatherDark), tufted = Fu(Furniture.TileTufted), brass = Fu(Furniture.TileBrass);
        const int walnut = Furniture.TileWalnut;
        const float lean = 9;
        var l = new List<ModelBox>();
        foreach (float x in (float[])[2.6f, 13.4f])
        foreach (float z in (float[])[2.9f, 13.2f])
        {
            Spindle(l, x, z, walnut, (0.6f, 1.75f, 1, false));
            Drum(l, x, z, 0.75f, 0, 0.7f, brass); // Messingkappe
        }
        l.Add(Lath(1.3f, 1.6f, 1.9f, 14.7f, 2.45f, 14.3f, walnut, 1)); // Rahmen
        l.Add(new(1.5f, 2.4f, 2.2f, 14.5f, 4.4f, 14, leather));

        // Sitzkissen, vorn etwas über den Rahmen hinaus
        l.Add(new(4.05f, 4.45f, 1.5f, 11.95f, 6.6f, 11.4f, leather, Du: 0.4f));
        l.Add(new(4.5f, 6.55f, 1.95f, 11.5f, 7, 11, leather, Du: 0.1f, Dv: 0.3f));
        foreach (float y in (float[])[4.55f, 6.3f]) l.Add(new(3.98f, y, 1.38f, 12.02f, y + 0.25f, 1.62f, dark));

        // Armlehnen: Wange und darauf die Rolle
        foreach (int side in (int[])[-1, 1])
        {
            float x = 8 + side * 5.4f;
            l.Add(new(x - 1.3f, 2.42f, 2.1f, x + 1.3f, 9.2f, 13.6f, leather, Du: 0.25f * side));
            RollZ(l, x + side * 0.1f, 9.3f, 1.6f, 1.75f, 13.2f, leather, dark);
            l.Add(new(x + side * 0.1f - 0.4f, 8.9f, 1.55f, x + side * 0.1f + 0.4f, 9.7f, 1.8f, brass)); // Knopf in der Schnecke
            for (float y = 3; y < 7.6f; y += 0.95f) // Nägel an der Vorderkante der Wange
                foreach (float e in (float[])[-0.95f, 0.95f]) l.Add(new(x + e - 0.15f, y - 0.15f, 1.98f, x + e + 0.15f, y + 0.15f, 2.15f, brass));
        }
        for (float x = 4.9f; x < 11.3f; x += 0.88f) l.Add(new(x - 0.15f, 3.25f, 2.08f, x + 0.15f, 3.55f, 2.25f, brass));

        // Lehne: geheftet, oben ein Wulst, an den Seiten Ohren
        ModelBox Back(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => new(x0, y0, z0, x1, y1, z1, tile, RotX: lean, Ox: 8, Oy: 6, Oz: 12.5f);
        l.Add(Back(3.4f, 5.2f, 11.3f, 12.6f, 14.4f, 13.4f, tufted));
        l.Add(Back(2, 5.2f, 12, 14, 14.3f, 13.9f, dark));
        foreach (int side in (int[])[-1, 1])
        {
            float x = 8 + side * 5.3f;
            l.Add(Back(x - 1, 9.2f, 10.9f, x + 1, 14.2f, 13.6f, leather) with { Du = 0.3f });
            l.Add(Back(x - 0.8f, 10, 10.55f, x + 0.8f, 13.6f, 11, leather) with { Du = 0.6f });
        }
        for (int k = 0; k < 4; k++) // der Wulst liegt mit in der Neigung: um X gedreht bleibt er rund
        {
            const float r = 1.45f, s = r * 0.4142f, y = 14.3f, z = 13.9f;
            l.Add(new(1.7f + k * 0.03f, y - r, z - s, 14.3f - k * 0.03f, y + r, z + s, leather, dark, RotX: k * 45 + lean, Ox: 8, Oy: y, Oz: z, Grain: 0));
        }
        for (float x = 3; x < 13.4f; x += 1) l.Add(Back(x - 0.15f, 5.85f, 13.8f, x + 0.15f, 6.15f, 14, brass)); // hinten eine Reihe Nägel
        return l;
    }

    /// <summary>
    /// Schreibtisch, vorn sitzt man: ein Rahmen aus Nussbaum mit grünem Leder darin, links vom Platz ein Schrank mit drei Schubladen, in der Mitte eine flache,
    /// gegenüber gedrechselte Beine, hinten eine Blende.
    /// </summary>
    private static List<ModelBox> DeskShape()
    {
        const int walnut = Furniture.TileWalnut;
        int baize = Fu(Furniture.TileBaize), brass = Fu(Furniture.TileBrass), dark = Fu(Furniture.TileShadow);
        var l = new List<ModelBox>
        {
            Lath(0, 14.6f, 0, 16, 16, 2, walnut, 1), Lath(0, 14.6f, 14, 16, 16, 16, walnut, 2),
            Lath(0, 14.62f, 2.03f, 2, 15.98f, 13.97f, walnut, 3), Lath(14, 14.62f, 2.03f, 16, 15.98f, 13.97f, walnut, 4),
            new(2, 14.6f, 2, 14, 15.88f, 14, baize),
            new(2.5f, 15.8f, 2.5f, 13.5f, 15.92f, 2.68f, brass), new(2.5f, 15.8f, 13.32f, 13.5f, 15.92f, 13.5f, brass), // goldene Linie auf dem Leder
            new(2.5f, 15.8f, 2.68f, 2.68f, 15.92f, 13.32f, brass), new(13.32f, 15.8f, 2.68f, 13.5f, 15.92f, 13.32f, brass),
            Lath(0.45f, 14.05f, 0.45f, 15.55f, 14.65f, 15.55f, walnut, 5),
            // Schrank
            Lath(9.2f, 0.95f, 1.5f, 15.4f, 14.1f, 14.7f, walnut, 6) with { Grain = 1 },
            Lath(8.95f, 0, 1.1f, 15.65f, 1, 15, walnut, 7),
            Lath(8.85f, 13.3f, 1.05f, 15.75f, 14.08f, 14.95f, walnut, 8),
        };
        void Drawer(float x0, float x1, float y0, float y1, float z, float shift, bool key)
        {
            l.Add(new(x0 - 0.12f, y0 - 0.12f, z + 0.28f, x1 + 0.12f, y1 + 0.12f, z + 0.5f, dark)); // Fuge ringsum
            l.Add(Lath(x0, y0, z, x1, y1, z + 0.45f, walnut, shift));
            l.Add(Lath(x0 + 0.45f, y0 + 0.4f, z - 0.2f, x1 - 0.45f, y1 - 0.4f, z + 0.1f, walnut, shift + 1.3f));
            float x = (x0 + x1) / 2, y = (y0 + y1) / 2;
            l.Add(new(x - 0.4f, y - 0.4f, z - 0.28f, x + 0.4f, y + 0.4f, z - 0.15f, brass));
            l.Add(new(x - 0.15f, y - 0.15f, z - 0.55f, x + 0.15f, y + 0.15f, z - 0.25f, brass));
            l.Add(new(x - 0.29f, y - 0.29f, z - 0.9f, x + 0.29f, y + 0.29f, z - 0.5f, brass));
            if (key) l.Add(new(x - 0.14f, y1 - 0.35f, z - 0.08f, x + 0.14f, y1 - 0.02f, z + 0.1f, brass));
        }
        Drawer(9.85f, 14.75f, 1.6f, 5.2f, 1.1f, 1, false);
        Drawer(9.85f, 14.75f, 5.65f, 9.05f, 1.1f, 2, false);
        Drawer(9.85f, 14.75f, 9.5f, 12.8f, 1.1f, 3, true);
        l.Add(Lath(2.4f, 11.5f, 1.7f, 9.3f, 14.1f, 14.2f, walnut, 9));
        Drawer(3.4f, 8.6f, 11.85f, 13.7f, 1.3f, 4, true);

        foreach (float z in (float[])[2.3f, 13.7f])
        {
            l.Add(Lath(0.9f, 10.8f, z - 1.1f, 3.1f, 14.12f, z + 1.1f, walnut, z));
            Spindle(l, 2, z, walnut, (10.2f, 10.9f, 1.15f, false), (3.1f, 10.3f, 0.85f, false), (2.1f, 3.15f, 1.2f, false), (0, 2.15f, 0.8f, true));
        }
        l.Add(Lath(1.4f, 11.52f, 2.3f, 2.5f, 14.08f, 13.7f, walnut, 10));
        // Blende hinten mit aufgesetztem Rahmen
        l.Add(Lath(2.6f, 4.2f, 13.5f, 9.3f, 14.05f, 14.1f, walnut, 11));
        l.Add(Lath(3, 4.6f, 14, 9, 5.8f, 14.4f, walnut, 12));
        l.Add(Lath(3, 10.4f, 14, 9, 11.6f, 14.4f, walnut, 13));
        l.Add(Lath(3, 5.8f, 14.02f, 4.1f, 10.4f, 14.38f, walnut, 14));
        l.Add(Lath(7.9f, 5.8f, 14.02f, 9, 10.4f, 14.38f, walnut, 15));
        l.Add(Lath(10, 1.8f, 14.6f, 14.6f, 12.6f, 14.95f, walnut, 16)); // Rückseite des Schranks
        return l;
    }

    // ---------------- Strom und Moderne ----------------

    /// <summary>Freischwinger aus verchromtem Stahlrohr: Kufen am Boden, vorn hinauf, ohne Hinterbeine; Sitz und Lehne aus Geflecht in dunklen Holzrahmen.</summary>
    private static List<ModelBox> TubeChairShape()
    {
        int chrome = Fu(Furniture.TileChrome), cane = Fu(Furniture.TileCane), rubber = Fu(Furniture.TilePlastic);
        const int wood = Furniture.TileWalnut;
        const float r = 0.5f, lean = 8;
        var l = new List<ModelBox>();
        foreach (float x in (float[])[2.7f, 13.3f])
        {
            float inside = x < 8 ? 0.35f : -0.35f;
            Rod(l, x, r, 3, x, r, 13.4f, r, chrome);                          // Kufe
            Rod(l, x, 1.1f, 2.3f, x, 5.6f, 2.3f, r, chrome);                  // vorn hinauf
            Bend(l, x, 0.75f, 2.6f, r, chrome);
            Bend(l, x, 5.85f, 2.6f, r, chrome);
            Rod(l, x, 6.1f, 3, x, 6.1f, 12.6f, r, chrome);                    // unter dem Sitz nach hinten
            Bend(l, x, 6.4f, 12.9f, r, chrome);
            l.Add(new(x - r, 6.6f, 12.6f, x + r, 14.6f, 12.6f + 2 * r, chrome, RotX: lean, Ox: 8, Oy: 6.5f, Oz: 13)); // Lehne
            Bend(l, x + inside, 0.75f, 13.5f, r, chrome);
            foreach (float z in (float[])[3.4f, 12.6f]) l.Add(new(x - 0.6f, 0, z - 0.7f, x + 0.6f, 0.5f, z + 0.7f, rubber)); // Gleiter
        }
        Rod(l, 3.4f, r, 13.9f, 12.6f, r, 13.9f, r, chrome);
        l.Add(new(3, 14.4f, 12.6f, 13, 14.4f + 2 * r, 12.6f + 2 * r, chrome, RotX: lean, Ox: 8, Oy: 6.5f, Oz: 13)); // oberer Bogen

        // Sitz
        l.Add(Lath(3, 5.95f, 1.9f, 13, 6.9f, 3.5f, wood, 1));
        l.Add(Lath(3.2f, 5.7f, 1.6f, 12.8f, 6.5f, 2, wood, 1.6f)); // die Vorderkante fällt ab
        l.Add(Lath(3, 5.95f, 10.9f, 13, 6.9f, 12.3f, wood, 2));
        l.Add(Lath(3.02f, 5.97f, 3.5f, 4.4f, 6.88f, 10.9f, wood, 3));
        l.Add(Lath(11.6f, 5.97f, 3.5f, 12.98f, 6.88f, 10.9f, wood, 4));
        l.Add(new(4.35f, 6.3f, 3.45f, 11.65f, 6.72f, 10.95f, cane));
        // Lehne
        ModelBox Back(float x0, float y0, float x1, float y1, float shift) =>
            Lath(x0, y0, 12.35f, x1, y1, 13.15f, wood, shift) with { RotX = lean, Ox = 8, Oy = 6.5f, Oz = 13 };
        l.Add(Back(3.3f, 9.2f, 12.7f, 10.4f, 5));
        l.Add(Back(3.3f, 13, 12.7f, 14.2f, 6));
        l.Add(Back(3.3f, 10.4f, 4.5f, 13, 7));
        l.Add(Back(11.5f, 10.4f, 12.7f, 13, 8));
        l.Add(new(4.4f, 10.3f, 12.55f, 11.6f, 13.1f, 12.95f, cane, RotX: lean, Ox: 8, Oy: 6.5f, Oz: 13));
        foreach (float x in (float[])[2.7f, 13.3f])
        foreach (float y in (float[])[9.8f, 13.6f])
            l.Add(new(x - 0.65f, y - 0.25f, 12.3f, x + 0.65f, y + 0.25f, 12.7f, chrome, RotX: lean, Ox: 8, Oy: 6.5f, Oz: 13)); // Schellen
        return l;
    }

    /// <summary>Drehstuhl: Fußkreuz mit fünf Rollen, Gasfeder, Sitz mit runder Vorderkante, gewölbte Lehne aus Netzstoff, Armlehnen.</summary>
    private static List<ModelBox> OfficeChairShape()
    {
        int plastic = Fu(Furniture.TilePlastic), mesh = Fu(Furniture.TileMesh), chrome = Fu(Furniture.TileChrome), wheel = Fu(Furniture.TileShadow);
        var l = new List<ModelBox>();
        for (int k = 0; k < 5; k++)
        {
            float turn = k * 72 + 18;
            ModelBox Arm(float from, float y, float to, float high, float wide, int tile) => new(8 - wide, y, 8 - to, 8 + wide, y + high, 8 - from, tile, RotY: turn, Ox: 8, Oz: 8, Grain: 2);
            l.Add(Arm(0.6f, 1.75f, 3, 1.05f, 0.75f, chrome));
            l.Add(Arm(2.8f, 1.5f, 4.8f, 0.95f, 0.62f, chrome));
            l.Add(Arm(4.6f, 1.3f, 6.2f, 0.75f, 0.5f, chrome));
            l.Add(Arm(5.55f, 1, 5.95f, 0.5f, 0.2f, plastic)); // Zapfen
            foreach (float side in (float[])[-0.45f, 0.45f])
            {
                l.Add(new(8 + side - 0.24f, 0, 8 - 6.5f, 8 + side + 0.24f, 1.2f, 8 - 5.3f, wheel, RotY: turn, Ox: 8, Oz: 8));
                l.Add(new(8 + side - 0.28f, 0.2f, 8 - 6.3f, 8 + side + 0.28f, 1, 8 - 5.5f, plastic, RotY: turn, Ox: 8, Oz: 8));
            }
        }
        Drum(l, 8, 8, 1.25f, 1.3f, 3, plastic);
        Drum(l, 8, 8, 0.7f, 2.9f, 5, chrome);
        l.Add(new(6.2f, 4.7f, 5.6f, 9.8f, 5.5f, 11.4f, plastic));
        Rod(l, 9.8f, 5.05f, 7, 13.6f, 5.05f, 7, 0.22f, chrome); // Hebel
        l.Add(new(13.2f, 4.7f, 6.6f, 14.4f, 5.4f, 7.4f, plastic));

        // Sitz: Schale und Polster mit runden Kanten
        l.Add(new(3, 5.4f, 2.6f, 13, 6, 12.2f, plastic));
        l.Add(new(2.6f, 5.95f, 2.8f, 13.4f, 7, 12.2f, mesh));
        l.Add(new(3.1f, 5.85f, 2.1f, 12.9f, 6.75f, 2.85f, mesh, Du: 0.2f));
        l.Add(new(3.2f, 6.95f, 3.2f, 12.8f, 7.35f, 11.8f, mesh, Du: 0.1f));

        // Lehne: drei Stücke, die sich nach hinten wölben, in einem Rahmen
        ModelBox Panel(float x0, float y0, float x1, float y1, float z0, float z1, float tilt, float oy, int tile) => new(x0, y0, z0, x1, y1, z1, tile, RotX: tilt, Ox: 8, Oy: oy, Oz: z0);
        foreach (var (y0, y1, z, tilt, inset) in ((float, float, float, float, float)[])[(8, 10.7f, 12.3f, -7, 0.5f), (10.5f, 13.3f, 12.05f, 5, 0), (13.1f, 15.7f, 12.3f, 14, 0.6f)])
        {
            l.Add(Panel(3.5f + inset, y0, 12.5f - inset, y1, z, z + 0.4f, tilt, y0, mesh));
            l.Add(Panel(3 + inset, y0 - 0.05f, 3.7f + inset, y1 + 0.05f, z - 0.15f, z + 0.65f, tilt, y0, plastic));
            l.Add(Panel(12.3f - inset, y0 - 0.05f, 13 - inset, y1 + 0.05f, z - 0.15f, z + 0.65f, tilt, y0, plastic));
        }
        l.Add(Panel(3.6f, 15.2f, 12.4f, 15.95f, 12.75f, 13.5f, 14, 15.2f, plastic));
        l.Add(Panel(3.5f, 7.8f, 12.5f, 8.45f, 12.15f, 12.95f, -7, 8, plastic));
        // Rückgrat
        l.Add(new(7.2f, 4.9f, 11.2f, 8.8f, 5.6f, 13.9f, plastic));
        l.Add(new(7.3f, 5.2f, 13.1f, 8.7f, 12.2f, 13.9f, plastic));
        l.Add(new(5, 11.2f, 12.5f, 11, 12.1f, 13.6f, plastic));
        // Armlehnen
        foreach (int side in (int[])[-1, 1])
        {
            float x = 8 + side * 6.1f;
            l.Add(new(x - 0.3f, 5.6f, 7.2f, x + 0.3f, 10.1f, 8.6f, plastic));
            l.Add(new(MathF.Min(x, 8 + side * 4.6f), 5.45f, 7.2f, MathF.Max(x, 8 + side * 4.6f), 5.95f, 8.6f, plastic));
            l.Add(new(x - 0.75f, 10, 4.9f, x + 0.75f, 10.6f, 11, plastic));
            l.Add(new(x - 0.6f, 10.55f, 5.2f, x + 0.6f, 10.75f, 10.7f, mesh));
        }
        return l;
    }

    /// <summary>Stahltisch längs X: gebürstete Platte mit dunkler Kante, darunter ein Rahmen mit Schrauben, Vierkantbeine auf Stellfüßen, an den Enden ein Steg.</summary>
    private static List<ModelBox> SteelTableShape(int mask)
    {
        bool east = (mask & Furniture.JoinEast) != 0, west = (mask & Furniture.JoinWest) != 0, south = (mask & Furniture.JoinSouth) != 0, north = (mask & Furniture.JoinNorth) != 0;
        int steel = Fu(Furniture.TileSteel), edge = Fu(Furniture.TilePlastic);
        float X(float end) => west ? 0 : end;
        float X1(float end) => east ? 16 : 16 - end;
        float Z(float end) => north ? 0 : end;
        float Z1(float end) => south ? 16 : 16 - end;
        var l = new List<ModelBox>
        {
            new(X(0), 15.15f, Z(0), X1(0), 16, Z1(0), steel, Grain: 0),
            new(X(0.3f), 14.5f, Z(0.3f), X1(0.3f), 15.2f, Z1(0.3f), edge),
        };
        if (!north) l.Add(new(X(1.3f), 12.7f, 1.3f, X1(1.3f), 14.55f, 2.3f, steel, Grain: 0));
        if (!south) l.Add(new(X(1.3f), 12.7f, 13.7f, X1(1.3f), 14.55f, 14.7f, steel, Grain: 0));
        if (!west) l.Add(new(1.3f, 12.72f, Z(1.4f), 2.3f, 14.53f, Z1(1.4f), steel, Grain: 2));
        if (!east) l.Add(new(13.7f, 12.72f, Z(1.4f), 14.7f, 14.53f, Z1(1.4f), steel, Grain: 2));
        // Steg zwischen den Beinen eines Endes
        if (!west) l.Add(new(1.55f, 2.6f, Z(2), 2.45f, 3.5f, Z1(2), steel, Grain: 2));
        if (!east) l.Add(new(13.55f, 2.6f, Z(2), 14.45f, 3.5f, Z1(2), steel, Grain: 2));
        foreach (var (e, s) in Furniture.LegCorners(mask))
        {
            float x = e ? 14 : 2, z = s ? 14 : 2, outX = e ? 1 : -1, outZ = s ? 1 : -1;
            l.Add(new(x - 0.85f, 0.7f, z - 0.85f, x + 0.85f, 14.6f, z + 0.85f, steel, Grain: 1, Du: x * 0.1f, Dv: z * 0.07f));
            l.Add(new(x - 0.3f, 0.3f, z - 0.3f, x + 0.3f, 0.8f, z + 0.3f, steel));
            Drum(l, x, z, 1.05f, 0, 0.65f, edge);
            foreach (float y in (float[])[13.15f, 14.1f]) // Schrauben, von beiden freien Seiten
            {
                l.Add(new(x - 0.25f, y - 0.25f, z + outZ * 0.85f - 0.12f, x + 0.25f, y + 0.25f, z + outZ * 0.85f + 0.12f, edge));
                l.Add(new(x + outX * 0.85f - 0.12f, y - 0.25f, z - 0.25f, x + outX * 0.85f + 0.12f, y + 0.25f, z + 0.25f, edge));
            }
        }
        return l;
    }

    /// <summary>Liegende runde Rolle längs Z, an den Enden <paramref name="end"/>.</summary>
    private static void RollZ(List<ModelBox> l, float x, float y, float r, float z0, float z1, int tile, int end)
    {
        float s = r * 0.4142f;
        for (int k = 0; k < 4; k++)
            l.Add(new(x - r, y - s, z0 + k * 0.03f, x + r, y + s, z1 - k * 0.03f, tile, end, RotZ: k * 45, Ox: x, Oy: y, Oz: 8, Grain: 2));
    }

    /// <summary>Rundes Rohr längs einer Achse: zwei Vierkante, einer um 45° gedreht.</summary>
    private static void Rod(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, float r, int tile)
    {
        int axis = x1 != x0 ? 0 : y1 != y0 ? 1 : 2;
        float h = r * 0.92f, x = axis == 0 ? 0 : h, y = axis == 1 ? 0 : h, z = axis == 2 ? 0 : h;
        var rod = new ModelBox(x0 - x, y0 - y, z0 - z, x1 + x, y1 + y, z1 + z, tile, Ox: x0, Oy: y0, Oz: z0, Grain: axis);
        l.Add(rod);
        l.Add(axis switch { 0 => rod with { RotX = 45 }, 1 => rod with { RotY = 45 }, _ => rod with { RotZ = 45 } });
    }

    /// <summary>Knie im Rohr: ein Klötzchen schräg in der Ecke.</summary>
    private static void Bend(List<ModelBox> l, float x, float y, float z, float r, int tile)
    {
        l.Add(new(x - r * 0.96f, y - r, z - r, x + r * 0.96f, y + r, z + r, tile, RotX: 45, Ox: x, Oy: y, Oz: z));
        l.Add(new(x - r * 0.9f, y - r * 1.05f, z - r * 1.05f, x + r * 0.9f, y + r * 1.05f, z + r * 1.05f, tile, Ox: x, Oy: y, Oz: z));
    }
}
