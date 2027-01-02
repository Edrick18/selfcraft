using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle des Pakets Handcraft: Schrankteile, Türen und Falltüren mit Fenster, Handmühlen, freie Stützbalken.</summary>
public static partial class Models
{
    /// <summary>Form eines Blocks; null bei allem, was gewöhnlich gezeichnet wird.</summary>
    internal static IReadOnlyList<ModelBox>? HandBlock(ushort id) =>
        Cabinets.Is(id) ? WoodVariants.Retile(FurnitureTurn(Cabinets.FacingOf(id), CabinetForm(Cabinets.PartOf(id), Cabinets.DoorsOf(id))), Cabinets.WoodOf(id))
        : HandIds.IsPaneDoor(id) ? WoodVariants.Retile(PaneDoorForm(id), HandIds.WoodOf(id))
        : HandIds.IsPaneHatch(id) ? WoodVariants.Retile(HatchModel(id), HandIds.WoodOf(id))
        : Querns.IsNew(id) ? QuernTiles(ProcMillBase, id) : null;

    /// <summary>Form in Hand, Fach und am Boden; null nimmt die des Blocks.</summary>
    internal static IReadOnlyList<ModelBox>? HandItem(ushort id)
    {
        if (EpochWindows.Is(id)) return Separate(WindowForm(EpochWindows.ItemOf(id), 0));
        if (Cabinets.Is(id) || HandIds.IsPaneDoor(id) || HandIds.IsPaneHatch(id)) id = HandIds.ItemOf(id); // offen, gedreht: nur Zustände in der Welt
        if (Cabinets.Is(id)) return Separate([.. HandBlock(id)!.Select(b => b with { Z0 = b.Z0 + 2.5f, Z1 = b.Z1 + 2.5f, Oz = b.Oz + 2.5f })]);
        var l = new List<ModelBox>();
        if (HandIds.IsPaneDoor(id))
        {
            Place(l, PaneDoorForm(id), 4, 0, 0.5f, 0.5f);
            Place(l, PaneDoorForm((ushort)(id + 8)), 4, 8, 0.5f, 0.5f);
        }
        else if (HandIds.IsPaneHatch(id)) Place(l, HatchModel(id), 0, 6.5f, 0, 1);
        else if (HandIds.IsCabinetDoor(id))
            foreach (bool other in (bool[])[false, true]) CabinetLeaf(l, id >= HandIds.GlassDoor, 1.4f, 14.6f, false, other, -4);
        else if (HandIds.IsBeamItem(id)) // ein Stück Kantholz, schräg über das Feld
        {
            const int dark = Shelves.TileDark, end = Shelves.TileEnd;
            l.Add(Timber(0.6f, 6.1f, 6.1f, 15.4f, 9.9f, 9.9f, dark, end, 0));
            l.Add(Timber(0.62f, 6.5f, 5.7f, 15.38f, 9.5f, 10.3f, dark, end, 0, 1)); // gebrochene Kanten
            l.Add(Timber(0.64f, 5.7f, 6.5f, 15.36f, 10.3f, 9.5f, dark, end, 0, 2));
        }
        else return HandGoods(id);
        return WoodVariants.Retile(Separate(l), HandIds.WoodOf(id));
    }

    // ---------------- Schrank ----------------

    /// <summary>
    /// Schrankteil mit dem Rücken nach Norden: zwei Rahmenseiten mit Füllung, Rückwand aus Brettern, zwei Böden auf Leisten, vorn ein Rahmen. Unten sitzt es auf
    /// einem Sockel mit geschweifter Blende, oben trägt es einen Kranz; dazwischen schließen die Teile bündig aneinander.
    /// </summary>
    private static List<ModelBox> CabinetForm(CabinetPart part, CabinetDoors doors)
    {
        const int wood = Shelves.TilePlank, dark = Shelves.TileDark, panel = Shelves.TilePanel, end = Shelves.TileEnd, inside = Shelves.TileInside, peg = Shelves.TilePeg;
        bool foot = part is CabinetPart.Bottom or CabinetPart.Whole, crown = part is CabinetPart.Top or CabinetPart.Whole;
        const float low = Cabinets.LowBoard, high = Cabinets.HighBoard, deep = Cabinets.Depth;
        float y0 = foot ? 1 : 0, y1 = crown ? 14.6f : 16;
        var l = new List<ModelBox>();
        void Both(float a, float y, float z, float b, float yy, float zz, int tile, int ends, int grain, int piece = 0)
        {
            l.Add(Timber(a, y, z, b, yy, zz, tile, ends, grain, piece));
            l.Add(Timber(16 - b, y, z, 16 - a, yy, zz, tile, ends, grain, piece + 1));
        }
        // Seiten: Pfosten hinten und vorn, Querhölzer, ein Mittelholz auf Höhe des Bodens, dazwischen Füllungen mit erhabenem Feld
        Both(0.05f, y0, 0, 1.05f, y1, 1.5f, dark, end, 1);
        Both(0.05f, y0, deep - 1.5f, 1.05f, y1, deep, dark, end, 1, 2);
        Both(0.12f, y0, 1.5f, 1, y0 + 1.2f, deep - 1.5f, dark, -1, 2, 4);
        Both(0.12f, y1 - 1.2f, 1.5f, 1, y1, deep - 1.5f, dark, -1, 2, 6);
        Both(0.12f, high - 1.1f, 1.5f, 1, high, deep - 1.5f, dark, -1, 2, 8);
        foreach (var (a, b) in ((float, float)[])[(y0 + 1.2f, high - 1.1f), (high, y1 - 1.2f)])
        {
            Both(0.45f, a, 1.5f, 0.9f, b, deep - 1.5f, panel, -1, 1, 10);
            Both(0.27f, a + 0.6f, 2.1f, 0.5f, b - 0.6f, deep - 2.1f, panel, -1, 1, 12);
        }
        // Rückwand aus vier Brettern, die Fugen sieht man innen
        for (int k = 0; k < 4; k++)
            l.Add(Timber(1.05f + k * 3.475f + 0.03f, y0, 0.12f + k % 2 * 0.06f, 1.05f + (k + 1) * 3.475f - 0.03f, y1, 0.62f + k % 2 * 0.06f, inside, -1, 1, k + 3));
        // zwei Böden, je zwei Bretter mit gerundeter Vorderkante, darunter Leisten an den Seiten
        foreach (var (top, z1, piece) in ((float, float, int)[])[(low, deep - 0.75f, 0), (high, deep - 1.1f, 4)])
        {
            l.Add(Timber(1.05f, top - 0.8f, 0.7f, 14.95f, top, 5.2f, wood, -1, 0, piece));
            l.Add(Timber(1.05f, top - 0.78f, 5.26f, 14.95f, top - 0.02f, z1, wood, -1, 0, piece + 1));
            l.Add(Timber(1.05f, top - 0.6f, z1, 14.95f, top - 0.2f, z1 + 0.16f, wood, -1, 0, piece + 1));
            if (top == high) Both(1, top - 1.35f, 0.9f, 1.5f, top - 0.8f, 8.6f, dark, end, 2, piece + 2);
        }
        l.Add(Timber(1.05f, y1 - 0.8f, 0.7f, 14.95f, y1, deep - 0.05f, inside, -1, 0, 7)); // Decke
        // Rahmen vorn: Pfosten sind da, dazu oben und unten je ein Holz mit Holznägeln
        l.Add(Timber(1.05f, y0, deep - 0.8f, 14.95f, low, deep - 0.04f, dark, -1, 0, 8));
        l.Add(Timber(1.05f, y1 - 1.1f, deep - 0.8f, 14.95f, y1 - 0.02f, deep - 0.04f, dark, -1, 0, 9));
        foreach (float y in foot ? (float[])[y1 - 0.55f] : [(y0 + low) / 2, y1 - 0.55f]) Both( // am Fuß liegt die Leiste davor
                0.35f, y - 0.16f, deep - 0.02f, 0.67f, y + 0.16f, deep + 0.13f, peg, -1, 0);

        if (foot)
        {
            Both(0, 0, 0, 1.3f, 1, 1.9f, dark, end, 1, 14); // Füße hinten
            Both(0, 0, deep - 2, 1.4f, 1, deep + 0.35f, dark, end, 1, 15);
            Both(0.08f, 0.4f, 1.9f, 1, 1, deep - 2, dark, -1, 2, 16);
            // Blende vorn, an den Füßen geschweift
            Both(1.4f, 0, deep - 0.55f, 2.4f, 1, deep + 0.28f, dark, end, 1, 17);
            Both(2.4f, 0.22f, deep - 0.53f, 3.2f, 1, deep + 0.26f, dark, end, 1, 18);
            Both(3.2f, 0.42f, deep - 0.52f, 4.4f, 1, deep + 0.25f, dark, end, 1, 19);
            l.Add(Timber(4.4f, 0.58f, deep - 0.51f, 11.6f, 1, deep + 0.24f, dark, -1, 0, 20));
            l.Add(Timber(0.02f, 1, deep - 0.3f, 15.98f, 1.22f, deep + 0.42f, wood, end, 0, 21)); // Leiste darüber
        }
        if (crown) // Kranz: Kehle, Platte, Deckleiste
        {
            l.Add(Timber(0.03f, 14.6f, 0, 15.97f, 14.9f, deep + 0.35f, dark, end, 0, 22));
            l.Add(Timber(0.02f, 14.9f, 0, 15.98f, 15.25f, deep + 0.75f, wood, end, 0, 23));
            l.Add(Timber(0.01f, 15.25f, 0, 15.99f, 15.62f, deep + 1.2f, dark, end, 0, 24));
            l.Add(Timber(0, 15.62f, 0, 16, 16, deep + 1.5f, dark, end, 0, 25));
        }
        if (doors != CabinetDoors.None)
            foreach (bool other in (bool[])[false, true])
                CabinetLeaf(l, doors is CabinetDoors.Glass or CabinetDoors.GlassOpen, foot ? 1.28f : 0.1f, crown ? 14.5f : 15.9f, doors is CabinetDoors.SolidOpen or CabinetDoors.GlassOpen, other, 0);
        return l;
    }

    /// <summary>Die Waren im Schrank, je Platz ein Ding wie im Regal; hinter geschlossenen Holztüren keine.</summary>
    private static void CabinetGoods(MeshData m, ushort block, IReadOnlyList<ItemStack> items, float sky, float light, GunBook? guns)
    {
        if (!Cabinets.Shows(block)) return;
        const int row = Shelves.PlacesPerBoard;
        for (int i = 0; i < items.Count && i < Shelves.ShelfPlaces; i++)
        {
            if (items[i].IsEmpty) continue;
            int per = Shelves.PerPlace(ContainerKind.Shelf, items[i].Id);
            var body = GoodsBody(items[i], guns);
            float fit = GrowBags.IsLive(items[i].Id) ? BagFit : 1;
            Pile(m, per > 1 ? Laid(body, GoodsBody(SizedLike(items[i].Id))) : body, System.Math.Clamp(items[i].Count, 1, per), per, i * 7 + items[i].Id, Cabinets.FacingOf(block),
                (Cabinets.GoodsAt[i % row], i < row ? Cabinets.HighBoard : Cabinets.LowBoard, Cabinets.GoodsDepth), (3.2f * fit, 5.4f * fit, 6.4f * fit), GoodsScale * fit, sky, light,
                SizeOf(items[i].Id, per > 1), stays: GrowBags.IsLive(items[i].Id));
        }
    }

    /// <summary>
    /// Ein Türflügel: Rahmen mit Zapfen, darin zwei Füllungen oder vier kleine Scheiben mit Sprossen, zwei Messingbänder und ein gedrechselter Knopf.
    /// u zählt ab der Angel, t von innen nach außen; offen steht er gerade nach vorn.
    /// </summary>
    private static void CabinetLeaf(List<ModelBox> l, bool glass, float y0, float y1, bool open, bool other, float back)
    {
        const int dark = Shelves.TileDark, panel = Shelves.TilePanel, end = Shelves.TileEnd, iron = Shelves.TileIron, brass = Shelves.TileBrass, peg = Shelves.TilePeg;
        const float wide = 7.9f, thick = 0.85f, stile = 1.25f, rail = 1.25f, front = Cabinets.Depth + 0.08f;
        int clear = Glazing.Tile(Glazing.TileClear);
        (float A, float B, float Z, float Zz) At(float u0, float t0, float u1, float t1)
        {
            var (a, b, z, zz) = open ? (0.08f + thick - t1, 0.08f + thick - t0, front + u0, front + u1) : (0.06f + u0, 0.06f + u1, front + t0, front + t1);
            if (other) (a, b) = (16 - b, 16 - a);
            return (a, b, z + back, zz + back);
        }
        void Part(float u0, float y, float t0, float u1, float yy, float t1, int tile, int ends, int grain, int piece = 0)
        {
            var (a, b, z, zz) = At(u0, t0, u1, t1);
            l.Add(Timber(a, y, z, b, yy, zz, tile, ends, open && grain == 0 ? 2 : grain, piece + (other ? 5 : 0)));
        }
        float mid = (y0 + y1) / 2;
        Part(0, y0, 0, stile, y1, thick, dark, end, 1, 1);
        Part(wide - stile, y0, 0, wide, y1, thick, dark, end, 1, 2);
        Part(stile, y0, 0.03f, wide - stile, y0 + rail, thick - 0.03f, dark, -1, 0, 3);
        Part(stile, y1 - rail, 0.03f, wide - stile, y1, thick - 0.03f, dark, -1, 0, 4);
        if (glass)
        {
            const float bar = 0.24f;
            Part(stile, mid - bar, 0.12f, wide - stile, mid + bar, thick - 0.12f, dark, -1, 0, 5); // Sprossen
            Part(wide / 2 - bar, y0 + rail, 0.14f, wide / 2 + bar, y1 - rail, thick - 0.14f, dark, -1, 1, 6);
            foreach (var (a, b) in ((float, float)[])[(y0 + rail, mid - bar), (mid + bar, y1 - rail)])
                foreach (var (u, v) in ((float, float)[])[(stile, wide / 2 - bar), (wide / 2 + bar, wide - stile)])
                {
                    var (x0, x1, z0, z1) = At(u, 0.36f, v, 0.5f);
                    l.Add(new ModelBox(x0, a, z0, x1, b, z1, clear, Hide: Hidden(open ? SidesY | SidesZ : SidesX | SidesY)));
                    // Glasleisten rundum, innen im Falz
                    Part(u, a, 0.24f, v, a + 0.18f, 0.62f, panel, -1, 0, 7);
                    Part(u, b - 0.18f, 0.24f, v, b, 0.62f, panel, -1, 0, 8);
                }
        }
        else
        {
            Part(stile, mid - 0.6f, 0.03f, wide - stile, mid + 0.6f, thick - 0.03f, dark, -1, 0, 5);
            foreach (var (from, to) in ((float, float)[])[(y0 + rail, mid - 0.6f), (mid + 0.6f, y1 - rail)])
            {
                Part(stile, from, 0.29f, wide - stile, to, 0.48f, panel, -1, 1, 6);
                Part(stile + 0.45f, from + 0.45f, 0.2f, wide - stile - 0.45f, to - 0.45f, 0.6f, panel, -1, 1, 7); // abgeplattet: zwei Stufen
                Part(stile + 0.9f, from + 0.9f, 0.11f, wide - stile - 0.9f, to - 0.9f, 0.72f, panel, -1, 1, 7);
            }
        }
        foreach (float y in (float[])[y0 + 0.3f, y1 - 0.94f]) // Zapfen, mit Holznägeln gesichert
            foreach (float u in (float[])[stile / 2, wide - stile / 2]) Part(u - 0.15f, y + 0.17f, thick - 0.03f, u + 0.15f, y + 0.47f, thick + 0.12f, peg, -1, 1);
        foreach (float y in (float[])[y0 + 1.75f, y1 - 2.55f]) // Bänder: Lappen und Gelenk
        {
            Part(-0.06f, y, thick - 0.12f, 0.3f, y + 0.8f, thick + 0.24f, brass, -1, 1);
            Part(0.3f, y + 0.1f, thick - 0.02f, 1.05f, y + 0.7f, thick + 0.13f, brass, -1, 0);
        }
        Part(wide - 0.92f, mid - 0.6f, thick - 0.02f, wide - 0.32f, mid + 0.6f, thick + 0.13f, brass, -1, 1); // Schild, Knopf
        Part(wide - 0.76f, mid - 0.15f, thick + 0.07f, wide - 0.48f, mid + 0.15f, thick + 0.4f, iron, -1, 1);
        Part(wide - 0.9f, mid - 0.28f, thick + 0.4f, wide - 0.34f, mid + 0.28f, thick + 0.8f, brass, -1, 1);
        if (!other) Part(wide - 0.05f, y0, thick - 0.12f, wide + 0.26f, y1, thick + 0.1f, dark, end, 1, 9); // Schlagleiste
    }

    // ---------------- Tür mit Fenster ----------------

    /// <summary>
    /// Türblatt aus Rahmen und Füllungen: unten zwei hohe Füllungen, in Augenhöhe ein Fenster aus sechs Scheiben zwischen Sprossen. Lange Bänder, Drückergriff auf
    /// einem Schild. Vorn und hinten gleich, zu und offen um dieselbe Angel.
    /// </summary>
    private static IReadOnlyList<ModelBox> PaneDoorForm(ushort id)
    {
        const int dark = Shelves.TileDark, panel = Shelves.TilePanel, end = Shelves.TileEnd, iron = Shelves.TileIron, brass = Shelves.TileBrass, peg = Shelves.TilePeg;
        int facing = Doors.Facing(id), clear = Glazing.Tile(Glazing.TileClear);
        bool upper = Doors.IsUpper(id);
        var (x0, _, z0, x1, _, z1) = Doors.Box(facing, Doors.IsOpen(id));
        var (hx, hz) = Doors.Hinge(facing);
        bool alongX = x1 - x0 > z1 - z0;
        float t0 = alongX ? z0 : x0, hinge = alongX ? hx : hz;
        var l = new List<ModelBox>();
        // a und b ab der Angel, d durch das Blatt (0 bis 2); grain 0 längs des Blatts, 1 senkrecht
        void Part(float a, float b, float ya, float yb, float d0, float d1, int tile, int ends, int grain, int piece = 0)
        {
            float l0 = hinge == 0 ? a : 16 - b, l1 = hinge == 0 ? b : 16 - a;
            int axis = grain == 1 ? 1 : alongX ? 0 : 2;
            l.Add(alongX ? Timber(l0, ya, t0 + d0, l1, yb, t0 + d1, tile, ends, axis, piece) : Timber(t0 + d0, ya, l0, t0 + d1, yb, l1, tile, ends, axis, piece));
        }
        void Pane(float a, float b, float ya, float yb)
        {
            float l0 = hinge == 0 ? a : 16 - b, l1 = hinge == 0 ? b : 16 - a;
            l.Add(alongX ? new(l0, ya, t0 + 0.9f, l1, yb, t0 + 1.1f, clear, Hide: Hidden(SidesX | SidesY)) : new(t0 + 0.9f, ya, l0, t0 + 1.1f, yb, l1, clear, Hide: Hidden(SidesY | SidesZ)));
        }
        void Field(float a, float b, float ya, float yb, int piece) // Füllung, auf beiden Seiten in zwei Stufen erhaben
        {
            Part(a, b, ya, yb, 0.75f, 1.25f, panel, -1, 1, piece);
            Part(a + 0.5f, b - 0.5f, ya + 0.5f, yb - 0.5f, 0.6f, 1.4f, panel, -1, 1, piece);
            Part(a + 1, b - 1, ya + 1, yb - 1, 0.46f, 1.54f, panel, -1, 1, piece);
        }
        const float d = 0.25f, e = 1.75f, side = 2.4f, last = 15.95f;
        float low = upper ? 0 : 0.1f, high = upper ? 15.9f : 16;
        Part(0.05f, side, low, high, d, e, dark, end, 1, 1);
        Part(16 - side, last, low, high, d, e, dark, end, 1, 2);
        if (upper)
        {
            const float sill = 2.6f, head = 13.7f, bar = 0.32f;
            Part(side, 16 - side, 0, sill, d + 0.02f, e - 0.02f, dark, -1, 0, 3);
            Part(side, 16 - side, head, high, d + 0.02f, e - 0.02f, dark, -1, 0, 4);
            Part(side - 0.2f, 16.2f - side, sill - 0.1f, sill + 0.35f, d - 0.12f, e + 0.12f, dark, end, 0, 5); // Wetterschenkel unter dem Glas
            Part(8 - bar, 8 + bar, sill + 0.35f, head, 0.55f, 1.45f, dark, -1, 1, 6);
            float step = (head - sill - 0.35f) / 3;
            for (int k = 0; k < 3; k++)
            {
                float a = sill + 0.35f + k * step + (k > 0 ? bar : 0), b = sill + 0.35f + (k + 1) * step - (k < 2 ? bar : 0);
                if (k > 0) Part(side, 16 - side, a - 2 * bar, a, 0.53f, 1.47f, dark, -1, 0, 6 + k);
                foreach (var (u, v) in ((float, float)[])[(side, 8 - bar), (8 + bar, 16 - side)])
                {
                    Pane(u, v, a, b);
                    foreach (var (p, q) in ((float, float)[])[(0.62f, 0.9f), (1.1f, 1.38f)]) // Kitt und Leiste auf beiden Seiten
                    {
                        Part(u, v, a, a + 0.22f, p, q, panel, -1, 0, 9);
                        Part(u, v, b - 0.22f, b, p, q, panel, -1, 0, 10);
                        Part(u, u + 0.22f, a + 0.22f, b - 0.22f, p, q, panel, -1, 1, 11);
                        Part(v - 0.22f, v, a + 0.22f, b - 0.22f, p, q, panel, -1, 1, 12);
                    }
                }
            }
        }
        else
        {
            Part(side, 16 - side, low, 3.1f, d + 0.02f, e - 0.02f, dark, -1, 0, 3);
            Part(side, 16 - side, 13.6f, high, d + 0.02f, e - 0.02f, dark, -1, 0, 4);
            Part(7.1f, 8.9f, 3.1f, 13.6f, d + 0.04f, e - 0.04f, dark, -1, 1, 5);
            Field(side, 7.1f, 3.1f, 13.6f, 6);
            Field(8.9f, 16 - side, 3.1f, 13.6f, 7);
        }
        foreach (float y in upper ? (float[])[1.3f, 14.8f] : (float[])[1.6f, 14.8f]) // Holznägel in den Zapfen
            foreach (float a in (float[])[1.2f, 14.8f]) Part(a - 0.22f, a + 0.22f, y - 0.22f, y + 0.22f, d - 0.06f, e + 0.06f, peg, -1, 1);
        float band = upper ? 14.2f : 1.9f; // langes Band mit Spitze und Nieten
        Part(0, 0.9f, band - 0.75f, band + 0.75f, 0.02f, 1.98f, iron, -1, 1);
        Part(0.9f, 4.6f, band - 0.45f, band + 0.45f, 0.1f, 1.9f, iron, -1, 0);
        Part(4.6f, 5.6f, band - 0.24f, band + 0.24f, 0.12f, 1.88f, iron, -1, 0);
        foreach (float a in (float[])[1.6f, 3.6f]) Part(a - 0.16f, a + 0.16f, band - 0.16f, band + 0.16f, 0.03f, 1.97f, brass, -1, 0);
        if (!upper)
        {
            Part(14.05f, 15.25f, DoorHandleY - 1.9f, DoorHandleY + 1.3f, 0.14f, 1.86f, brass, -1, 1); // Schild
            Part(14.45f, 14.85f, DoorHandleY - 1.35f, DoorHandleY - 0.85f, 0.11f, 1.89f, iron, -1, 1); // Schlüsselloch
            foreach (var (p, q) in ((float, float)[])[(-0.75f, 0.14f), (1.86f, 2.75f)])
            {
                bool outer = p < 0;
                if (outer && t0 == 0 || !outer && t0 == 14) continue; // am Blockrand stünde der Griff im Nachbarn
                Part(14.4f, 14.9f, DoorHandleY + 0.1f, DoorHandleY + 0.6f, p, q, brass, -1, 1);
                Part(12.3f, 14.9f, DoorHandleY + 0.05f, DoorHandleY + 0.65f, outer ? p - 0.35f : q, outer ? p : q + 0.35f, brass, -1, 0);
            }
        }
        return l;
    }

    // ---------------- Falltür mit Fenster ----------------

    /// <summary>Falltür mit Fenster (Angel bei z = 0, zu, unten): fester Rahmen auf zwei Riegeln, in der Mitte vier Scheiben zwischen Sprossen, dazu Bänder, Ring und Riegel.</summary>
    private static List<GatePart> PaneHatchParts()
    {
        const float a = 3.4f, b = 12.6f, top = 2.5f;
        var parts = new List<GatePart>
        {
            new(GateStuff.Board, 0.12f, 0.7f, 0.12f, a, top, 15.88f), // Rahmen: seitlich durchgehend
            new(GateStuff.Board, b, 0.7f, 0.12f, 15.88f, top, 15.88f),
            new(GateStuff.Board, a, 0.72f, 0.12f, b, top - 0.05f, a),
            new(GateStuff.Board, a, 0.72f, b, b, top - 0.05f, 15.88f),
            new(GateStuff.Beam, 0.7f, 0, 1, 15.3f, 0.7f, 2.8f), // Riegel darunter
            new(GateStuff.Beam, 0.7f, 0, 13.2f, 15.3f, 0.7f, 15),
            new(GateStuff.Beam, 7.6f, 0.95f, a, 8.4f, 2.25f, b), // Sprossen
            new(GateStuff.Beam, a, 0.98f, 7.6f, b, 2.22f, 8.4f),
        };
        foreach (var (x0, x1) in ((float, float)[])[(a, 7.6f), (8.4f, b)])
            foreach (var (z0, z1) in ((float, float)[])[(a, 7.6f), (8.4f, b)])
                parts.Add(new(GateStuff.Pane, x0, 1.5f, z0, x1, 1.7f, z1));
        foreach (var (y0, y1) in ((float, float)[])[(1.1f, 1.48f), (1.72f, 2.1f)]) // Glasleisten oben und unten
        {
            parts.Add(new(GateStuff.Beam, a, y0, a, b, y1, a + 0.35f));
            parts.Add(new(GateStuff.Beam, a, y0, b - 0.35f, b, y1, b));
            parts.Add(new(GateStuff.Beam, a, y0, a + 0.35f, a + 0.35f, y1, b - 0.35f));
            parts.Add(new(GateStuff.Beam, b - 0.35f, y0, a + 0.35f, b, y1, b - 0.35f));
        }
        foreach (float x in (float[])[1.9f, 14.1f])
        {
            parts.Add(new(GateStuff.Iron, x - 0.5f, 2.3f, 0.2f, x + 0.5f, 2.74f, 9.6f)); // Band
            parts.Add(new(GateStuff.Iron, x - 0.28f, 2.3f, 9.6f, x + 0.28f, 2.7f, 10.8f));
            parts.Add(new(GateStuff.Iron, x - 0.9f, 1.6f, 0, x + 0.9f, 2.95f, 0.9f)); // Angel
            foreach (float z in (float[])[2.2f, 5.2f, 8.4f]) parts.Add(new(GateStuff.Iron, x - 0.24f, 2.74f, z - 0.24f, x + 0.24f, 2.94f, z + 0.24f)); // Nieten
        }
        parts.Add(new(GateStuff.Iron, 7, 2.3f, 13, 9, 2.62f, 13.8f)); // Ring auf seiner Platte
        parts.Add(new(GateStuff.Iron, 6.8f, 2.62f, 13.2f, 7.2f, 2.94f, 15.3f));
        parts.Add(new(GateStuff.Iron, 8.8f, 2.62f, 13.2f, 9.2f, 2.94f, 15.3f));
        parts.Add(new(GateStuff.Iron, 7.2f, 2.62f, 13.2f, 8.8f, 2.94f, 13.6f));
        parts.Add(new(GateStuff.Iron, 7.2f, 2.62f, 14.9f, 8.8f, 2.94f, 15.3f));
        return parts;
    }

    // ---------------- Handmühlen ----------------

    private static ModelBox[] QuernTiles(IReadOnlyList<ModelBox> parts, ushort id) => [.. parts.Select(b => b with
    {
        Tile = Querns.Tile(id, b.Tile), EndTile = Querns.Tile(id, b.EndTile), TopTile = Querns.Tile(id, b.TopTile),
    })];

    // ---------------- Freie Stützbalken ----------------

    /// <summary>
    /// Kantholz von Punkt zu Punkt, die Kanten gebrochen, die Maserung läuft längs, an den Enden Stirnholz. Rot, wenn <paramref name="far"/>. Punkte relativ zu
    /// <paramref name="origin"/>.
    /// </summary>
    public static void EmitBeam(MeshData m, Vec3d from, Vec3d to, BlockPos origin, Func<Vec3d, (float Sky, float Block)> light, int wood, int seed = 0, bool far = false)
    {
        int tile = far ? BlockRegistry.TileRedClay : Beam.Tile(wood), end = far ? tile : Beam.EndTile(wood);
        var d = to - from;
        double length = d.Length;
        if (length < 1e-6) return;
        var along = d * (1 / length);
        double run = System.Math.Sqrt(along.X * along.X + along.Z * along.Z);
        var side = run < 1e-3 ? new Vec3d(1, 0, 0) : new Vec3d(-along.Z / run, 0, along.X / run);
        var up = new Vec3d(side.Y * along.Z - side.Z * along.Y, side.Z * along.X - side.X * along.Z, side.X * along.Y - side.Y * along.X);
        if (run >= 1e-3 && up.Y < 0) (up, side) = (up * -1, side * -1);
        const double cut = 0.42 / 16; // gebrochene Kante
        double h = Beam.Half - (seed & 3) * 0.004; // halbe Dicke; jeder einen Hauch anders, sonst flimmert es, wo zwei bündig aneinanderstoßen
        (double S, double U)[] ring = [(-h + cut, h), (h - cut, h), (h, h - cut), (h, -h + cut), (h - cut, -h), (-h + cut, -h), (-h, -h + cut), (-h, h - cut)];
        int steps = System.Math.Max(1, (int)System.Math.Ceiling(length));
        float du = seed * 0.37f % 1;

        // Die Enden stecken in Blöcken, dort ist es dunkel: Es zählt das Licht ein Stück davor
        (float Sky, float Block) Lit(double t) => light(from + along * (length < 0.8 ? length / 2 : System.Math.Clamp(t, 0.4, length - 0.4)));

        for (int i = 0; i < steps; i++)
        {
            double t0 = length * i / steps, t1 = length * (i + 1) / steps;
            var p = from + along * t0;
            var q = from + along * t1;
            var (sky0, block0) = Lit(t0);
            var (sky1, block1) = Lit(t1);
            float around = 0;
            for (int k = 0; k < ring.Length; k++)
            {
                var (a, b) = (ring[k], ring[(k + 1) % ring.Length]);
                double wide = System.Math.Sqrt((b.S - a.S) * (b.S - a.S) + (b.U - a.U) * (b.U - a.U));
                var normal = (side * (b.U - a.U) * -1 + up * (b.S - a.S)).Normalized(); // nach außen, der Ring läuft im Uhrzeigersinn
                var n = ((float)normal.X, (float)normal.Y, (float)normal.Z);
                float shade = Shade(n.Item1, n.Item2, n.Item3), v0 = around % 1, v1 = v0 + (float)wide;
                around += (float)wide;
                int at = m.VertexCount;
                foreach (var (c, r, u, v, sky, block) in ((Vec3d, (double S, double U), double, float, float, float)[])
                         [(p, a, t0, v0, sky0, block0), (p, b, t0, v1, sky0, block0), (q, b, t1, v1, sky1, block1), (q, a, t1, v0, sky1, block1)])
                {
                    var w = c + side * r.S + up * r.U;
                    Vertex(m, (float)(w.X - origin.X), (float)(w.Y - origin.Y), (float)(w.Z - origin.Z), n, du + (float)(u - System.Math.Floor(t0)), v, tile, shade, sky, block);
                }
                BeamQuad(m, at, normal);
            }
        }
        foreach (var (c, dir) in ((Vec3d, double)[])[(from, -1), (to, 1)]) // Stirnseiten
        {
            var (sky, block) = Lit(dir < 0 ? 0 : length);
            var normal = along * dir;
            var n = ((float)normal.X, (float)normal.Y, (float)normal.Z);
            foreach (var (s0, s1, u) in ((double, double, double)[])[(-h, -h + cut, h - cut), (-h + cut, h - cut, h), (h - cut, h, h - cut)])
            {
                int at = m.VertexCount;
                foreach (var (s, r) in ((double, double)[])[(s0, -u), (s1, -u), (s1, u), (s0, u)])
                {
                    var w = c + side * s + up * r;
                    Vertex(m, (float)(w.X - origin.X), (float)(w.Y - origin.Y), (float)(w.Z - origin.Z), n, 0.5f + (float)s, 0.5f - (float)r, end, Shade(n.Item1, n.Item2, n.Item3), sky, block);
                }
                BeamQuad(m, at, normal);
            }
        }
    }

    /// <summary>Zwei Dreiecke, so herum, dass die Vorderseite nach außen zeigt.</summary>
    private static void BeamQuad(MeshData m, int at, Vec3d normal)
    {
        Vec3d P(int i) => new(m.Positions[(at + i) * 3], m.Positions[(at + i) * 3 + 1], m.Positions[(at + i) * 3 + 2]);
        var (a, b) = (P(1) - P(0), P(2) - P(0));
        double facing = (a.Y * b.Z - a.Z * b.Y) * normal.X + (a.Z * b.X - a.X * b.Z) * normal.Y + (a.X * b.Y - a.Y * b.X) * normal.Z;
        foreach (int k in facing > 0 ? (int[])[0, 2, 1, 0, 3, 2] : (int[])[0, 1, 2, 0, 2, 3]) m.Indices.Add(at + k);
    }

}
