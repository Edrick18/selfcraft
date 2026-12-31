using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Garden = Selfcraft.Core.Content.GardenPack;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle des Pakets Garden. Bei Blickrichtung 0 gebaut: vorn ist +Z (zum Betrachter), die Wand steht bei −Z; dann gedreht. Maße in Pixeln.</summary>
public static partial class Models
{
    private static int Gd(int k) => Garden.Tile(k);

    private static int GdWood(int finish) => Gd(Garden.TileFinish + finish);

    /// <summary>Feste Form eines Blocks; null, wenn sie von den Nachbarn abhängt (<see cref="GardenForm"/>) oder ein voller Würfel ist.</summary>
    internal static IReadOnlyList<ModelBox>? GardenBlock(ushort id)
    {
        if (!GardenIds.Is(id) || GardenIds.Joins(id)) return null;
        if (GardenIds.IsDoor(id)) return GardenIds.IsSlider(id) ? SliderForm(id, Doors.IsOpen(id) ? 1 : 0) : GlassDoorForm(id);
        var shape = id == GardenIds.Formwork ? FormworkShape(0, 0)
            : GardenIds.IsPoured(id) ? FormworkShape(Gd(Garden.TileFresh + id - GardenIds.Poured), 14.6f)
            : GardenIds.IsCured(id) ? FormworkShape(Gd(Garden.TileSmooth + id - GardenIds.Cured), 15)
            : GardenIds.IsWell(id) ? id < GardenIds.WellTop ? WellShape() : WellRoof()
            : id == GardenIds.RainBarrel ? RainBarrelShape()
            : GardenIds.IsChair(id) ? GardenChair(GardenIds.FinishOf(id))
            : GardenIds.IsParasol(id) ? ParasolShape((id - GardenIds.Parasol) / 4, GardenIds.IsParasolOpen(id), GardenIds.IsParasolTop(id))
            : GardenIds.IsGrill(id) ? GrillShape(GardenIds.IsGrillLit(id))
            : GardenIds.IsMailbox(id) ? MailboxShape((id - GardenIds.Mailbox) / 8, GardenIds.HasMail(id)) : null;
        return shape is null ? null : WreckQuarter(shape, GardenIds.Facing(id));
    }

    /// <summary>Form nach den Nachbarn (<see cref="GardenShapes.Mask"/>).</summary>
    internal static IReadOnlyList<ModelBox> GardenForm(ushort id, int mask) =>
        GardenIds.IsHedge(id) ? HedgeShape(id, mask)
        : GardenIds.IsTable(id) ? GardenTable(GardenIds.FinishOf(id), mask)
        : GardenIds.IsPergolaPost(id) ? PergolaPostShape(GardenIds.FinishOf(id), GardenIds.GrowthOf(id), mask)
        : GardenIds.IsPergolaBeam(id) ? GardenIds.AlongZ(id) ? WreckQuarter(PergolaBeamShape(id, mask), 1) : PergolaBeamShape(id, mask)
        : WreckQuarter(GardenIds.IsBlind(id) ? BlindShape(GardenIds.BlindKind(id), GardenIds.BlindStateOf(id), mask)
            : GardenIds.IsTrellis(id) ? TrellisShape(GardenIds.FinishOf(id), GardenIds.GrowthOf(id), mask)
            : GardenIds.IsGutter(id) ? GutterShape((id - GardenIds.Gutter) / 4, mask)
            : GardenIds.IsDownpipe(id) ? DownpipeShape((id - GardenIds.Downpipe) / 4, mask)
            : GardenBench(GardenIds.FinishOf(id), mask), GardenIds.Facing(id));

    /// <summary>Form in Hand, Fach und am Boden; null nimmt die des Blocks.</summary>
    internal static IReadOnlyList<ModelBox>? GardenItem(ushort id)
    {
        var l = new List<ModelBox>();
        switch (id)
        {
            case GardenIds.Cement: SackForm(l); return l;
            case GardenIds.RawMeal: GardenHeap(l, Gd(Garden.TileMeal)); return l;
            case GardenIds.Clinker: Lumps(l, Gd(Garden.TileClinker)); return l;
            case GardenIds.WhiteRoadPaint or GardenIds.YellowRoadPaint: PaintPot(l, id == GardenIds.WhiteRoadPaint ? DT(Decor.TileHanging) : 0, id == GardenIds.WhiteRoadPaint); return l;
        }
        if (GardenIds.IsSeedling(id)) { SeedlingPot(l, id - GardenIds.Seedling); return l; }
        if (!GardenIds.Is(id)) return null;
        if (GardenIds.IsDoor(id)) // die ganze Tür, halb so groß
        {
            ushort first = GardenIds.DoorBase(id);
            Place(l, GardenBlock(Doors.Make(first, 0, false, false))!, 4, 0, 0.5f, 0.5f);
            Place(l, GardenBlock(Doors.Make(first, 0, false, true))!, 4, 8, 0.5f, 0.5f);
            return l;
        }
        if (GardenIds.IsWell(id))
        {
            Place(l, WellShape(), 4, 0, 4, 0.5f);
            Place(l, WellRoof(), 4, 8, 4, 0.5f);
            return l;
        }
        if (GardenIds.IsParasol(id))
        {
            int hue = (id - GardenIds.Parasol) / 4;
            Place(l, ParasolShape(hue, true, false), 5.3f, 0, 5.3f, 0.34f);
            Place(l, ParasolShape(hue, true, true), 5.3f, 5.4f, 5.3f, 0.34f);
            return l;
        }
        if (GardenIds.IsBlind(id)) Place(l, BlindShape(GardenIds.BlindKind(id), BlindState.Half, 0), 0, 0, 7, 1);
        else if (GardenIds.IsTrellis(id)) Place(l, TrellisShape(GardenIds.FinishOf(id), 0, 0), 0, 0, 7.2f, 1);
        else if (GardenIds.IsGutter(id)) Place(l, GutterShape((id - GardenIds.Gutter) / 4, 0), 0, -5, 5, 1);
        else if (GardenIds.IsDownpipe(id)) Place(l, DownpipeShape((id - GardenIds.Downpipe) / 4, 0), 0, 0, 5.6f, 1);
        else if (GardenIds.IsPergolaPost(id)) return PergolaPostShape(GardenIds.FinishOf(id), 0, 0);
        else if (GardenIds.IsBench(id)) return GardenBench(GardenIds.FinishOf(id), 0);
        else if (GardenIds.IsTable(id)) return GardenTable(GardenIds.FinishOf(id), 0);
        else return null;
        return l;
    }

    // ---------------- Schalung ----------------

    /// <summary>Vier Tafeln aus rauen Brettern mit Leisten und Keilen; darin steht der Beton bis <paramref name="level"/>.</summary>
    private static List<ModelBox> FormworkShape(int fill, float level)
    {
        int board = Gd(Garden.TileForm), lath = Ck(Clutter.TilePale), iron = Ck(Clutter.TileIron);
        const float t = 1.1f, d = 0.75f; // Tafel, davor die Leisten
        var l = new List<ModelBox>
        {
            new(d, 0, d, 16 - d, 16, d + t, board), new(d, 0, 16 - d - t, 16 - d, 16, 16 - d, board),
            new(d, 0, d + t, d + t, 16, 16 - d - t, board), new(16 - d - t, 0, d + t, 16 - d, 16, 16 - d - t, board),
        };
        for (int side = 0; side < 4; side++)
        {
            var part = new List<ModelBox>();
            foreach (float x in (float[])[2.2f, 12.2f]) part.Add(new(x, 0, 0, x + 1.6f, 16, d, lath, Grain: 1)); // stehende Leisten
            part.Add(new(0.3f, 7.1f, 0.12f, 15.7f, 8.9f, d + 0.02f, lath, Grain: 0));                              // Zwinge
            foreach (float x in (float[])[2.7f, 12.7f])
            foreach (float y in (float[])[2.5f, 13.2f]) part.Add(new(x, y, -0.02f + 0.04f, x + 0.6f, y + 0.6f, 0.3f, iron));
            l.AddRange(WreckQuarter(part, side));
        }
        if (level > 0) l.Add(new(d + t, 0.2f, d + t, 16 - d - t, level, 16 - d - t, fill, Hide: 0b111110));
        else l.Add(new(d + t, 0, d + t, 16 - d - t, 0.3f, 16 - d - t, Ck(Clutter.TileAsh), Hide: 0b111110));
        return l;
    }

    // ---------------- Türen ----------------

    /// <summary>Teile eines Türblatts längs seiner Breite, ab der Seite <paramref name="zero"/> gemessen, in der Tiefe ab der Außenkante.</summary>
    private static Action<float, float, float, float, float, float, int, int> GardenLeaf(List<ModelBox> l, bool alongX, bool zero, float t0, float shift) =>
        (a, b, ya, yb, d0, d1, tile, grain) =>
        {
            float l0 = (zero ? a : 16 - b) + shift, l1 = (zero ? b : 16 - a) + shift;
            l.Add(alongX ? new(l0, ya, t0 + d0, l1, yb, t0 + d1, tile, Grain: grain == 0 ? 0 : grain) : new(t0 + d0, ya, l0, t0 + d1, yb, l1, tile, Grain: grain == 0 ? 2 : grain));
        };

    /// <summary>Glastür: ein schmaler Rahmen aus Holz oder Stahl, oben eine große Scheibe mit zwei Sprossen, unten eine mit Sockel, Bänder und Drücker.</summary>
    private static List<ModelBox> GlassDoorForm(ushort id)
    {
        int facing = Doors.Facing(id);
        bool upper = Doors.IsUpper(id), steel = Doors.Base(id) == GardenIds.SteelGlassDoor;
        var (x0, _, z0, x1, _, z1) = Doors.Box(facing, Doors.IsOpen(id));
        var (hx, hz) = Doors.Hinge(facing);
        bool alongX = x1 - x0 > z1 - z0;
        var l = new List<ModelBox>();
        var part = GardenLeaf(l, alongX, (alongX ? hx : hz) == 0, alongX ? z0 : x0, 0);
        int frame = steel ? Gd(Garden.TileBlack) : GdWood(0), glass = GT(Glazing.TileClear), metal = steel ? Gd(Garden.TileAlu) : Ck(Clutter.TileBrass);
        float w = steel ? 1.3f : 2.1f, e = 0.08f;
        part(e, w, 0, 16, 0.15f, 1.85f, frame, steel ? -1 : 1);
        part(16 - w, 16 - e, 0, 16, 0.15f, 1.85f, frame, steel ? -1 : 1);
        if (upper)
        {
            part(w, 16 - w, 16 - w, 15.92f, 0.15f, 1.85f, frame, steel ? -1 : 0);
            part(w, 16 - w, 0, 16 - w, 0.9f, 1.1f, glass, -1);
            if (!steel) { part(7.6f, 8.4f, 0, 16 - w, 0.6f, 1.4f, frame, 1); part(w, 16 - w, 5.6f, 6.4f, 0.55f, 1.45f, frame, 0); }
        }
        else
        {
            float foot = steel ? 1.6f : 4.4f;
            part(w, 16 - w, 0.1f, foot, 0.15f, 1.85f, frame, steel ? -1 : 0);
            part(w, 16 - w, foot, 16, 0.9f, 1.1f, glass, -1);
            if (!steel)
            {
                part(w + 1, 15 - w, 1, foot - 0.9f, 0.05f, 1.95f, frame, 0); // Füllung im Sockel
                part(7.6f, 8.4f, foot, 16, 0.6f, 1.4f, frame, 1);
                part(w, 16 - w, 10, 10.8f, 0.55f, 1.45f, frame, 0);
            }
        }
        float hinge = upper ? 11.5f : 3;
        part(0, 1.2f, hinge, hinge + 2, -0.15f, 2.15f, metal, -1); // Band
        if (upper) return Clamped(l, alongX, alongX ? z0 : x0);
        float at = 16 - w + (steel ? 0.25f : 0.55f), side = steel ? 0.8f : 1;
        if (steel) part(at - 0.1f, at + side - 0.1f, 7.5f, 15.6f, -0.75f, 2.75f, metal, -1); // langer Stoßgriff, durchgesteckt
        else
        {
            part(at, at + side, 11.6f, 15.2f, -0.2f, 2.2f, metal, -1);
            part(at - 2, at + side - 0.2f, DoorHandleY - 0.3f, DoorHandleY + 0.35f, -0.95f, -0.45f, metal, -1);
            part(at - 2, at + side - 0.2f, DoorHandleY - 0.3f, DoorHandleY + 0.35f, 2.45f, 2.95f, metal, -1);
            part(at + 0.1f, at + 0.7f, DoorHandleY - 0.3f, DoorHandleY + 0.35f, -0.5f, 2.5f, metal, -1);
        }
        return Clamped(l, alongX, alongX ? z0 : x0);
    }

    /// <summary>Was über den Blockrand hinausstünde, endet dort: Auf der Außenseite der Tür kann ein Block anliegen.</summary>
    private static List<ModelBox> Clamped(List<ModelBox> list, bool alongX, float t0)
    {
        bool low = t0 == 0;
        return [.. list.Select(b => alongX
            ? low ? b with { Z0 = System.Math.Max(b.Z0, 0.03f) } : b with { Z1 = System.Math.Min(b.Z1, 15.97f) }
            : low ? b with { X0 = System.Math.Max(b.X0, 0.03f) } : b with { X1 = System.Math.Min(b.X1, 15.97f) })];
    }

    /// <summary>
    /// Schiebetür: Das Blatt hängt mit zwei Rollen in einer Schiene. <paramref name="open"/> 0 bis 1; offen steckt es in der Wand daneben, nur der Griff schaut heraus.
    /// </summary>
    internal static IReadOnlyList<ModelBox> SliderForm(ushort id, float open, bool leafOnly = false, bool frameOnly = false)
    {
        int facing = Doors.Facing(id);
        bool upper = Doors.IsUpper(id), glazed = GardenIds.DoorItem(id) == GardenIds.GlassSlider, zero = GardenShapes.SlidesToZero(id);
        var (x0, _, z0, x1, _, z1) = Doors.Box(facing, false);
        bool alongX = x1 - x0 > z1 - z0;
        float t0 = alongX ? z0 : x0;
        var l = new List<ModelBox>();
        int metal = Gd(glazed ? Garden.TileAlu : Garden.TileBlack), dark = Gd(Garden.TileBlack);
        if (!leafOnly)
        {
            var still = GardenLeaf(l, alongX, zero, t0, 0);
            if (upper) still(0, 16, 14.9f, 15.95f, 0.1f, 1.9f, dark, -1); // Schiene
            else still(0, 16, 0, 0.28f, 0.7f, 1.3f, dark, -1);          // Führung im Boden
        }
        if (!frameOnly)
        {
            var part = GardenLeaf(l, alongX, zero, t0, (zero ? -1 : 1) * GardenShapes.SlideTravel * open);
            float low = upper ? 0 : 0.35f, high = upper ? 14.6f : 16, e = 0.06f;
            if (glazed)
            {
                const float w = 1.1f;
                part(e, w, low, high, 0.3f, 1.7f, metal, -1);
                part(16 - w, 16 - e, low, high, 0.3f, 1.7f, metal, -1);
                part(w, 16 - w, upper ? high - w : low, upper ? high : low + 1.6f, 0.3f, 1.7f, metal, -1);
                part(w, 16 - w, upper ? 0 : low + 1.6f, upper ? high - w : 16, 0.9f, 1.1f, GT(Glazing.TileClear), -1);
            }
            else
            {
                // senkrechte Bretter mit Rahmen und einer Strebe je Hälfte
                int plank = GdWood(0), frame = Ck(Clutter.TileDark);
                for (int k = 0; k < 5; k++) part(e + k * 3.18f, e + k * 3.18f + 3.08f, low, high, 0.75f, 1.45f, plank, 1);
                part(e, 1.9f, low, high, 0.3f, 1.8f, frame, 1);
                part(14.1f, 16 - e, low, high, 0.3f, 1.8f, frame, 1);
                part(1.9f, 14.1f, upper ? high - 1.9f : low, upper ? high : low + 1.9f, 0.3f, 1.8f, frame, 0);
                part(1.9f, 14.1f, upper ? 0 : 15, upper ? 1 : 16, 0.3f, 1.8f, frame, 0);
            }
            if (upper)
                foreach (float a in (float[])[3, 11.4f])
                {
                    part(a, a + 1.6f, 13.6f, 15.3f, -0.25f, 0.2f, metal, -1); // Laufwagen
                    part(a + 0.3f, a + 1.3f, 14.7f, 15.75f, -0.35f, 0.32f, dark, -1);
                }
            else
            {
                part(14.3f, 15, 9.5f, 15.4f, -0.35f, 2.35f, glazed ? dark : Ck(Clutter.TileIron), -1); // Griffstange, durchgesteckt
            }
        }
        return Clamped(l, alongX, t0);
    }

    // ---------------- Jalousie ----------------

    /// <summary>Kasten oben, Lamellen an zwei Schnüren, unten die Leiste; links hängt die Zugschnur. Hochgezogen liegt alles gebündelt unter dem Kasten.</summary>
    private static List<ModelBox> BlindShape(int kind, BlindState state, int mask)
    {
        bool left = (mask & GardenShapes.Left) == 0, right = (mask & GardenShapes.Right) == 0, top = (mask & GardenShapes.Above) == 0, bottom = (mask & GardenShapes.Below) == 0;
        int slat = Gd(Garden.TileSlat + kind), cord = Ck(kind < 2 ? Clutter.TileRope : Clutter.TileCanvas);
        float a = left ? 0.35f : 0, b = right ? 15.65f : 16;
        const float mid = 1.5f;
        var l = new List<ModelBox>();
        if (top) l.Add(new(a, 14.6f, 0.3f, b, 16, 2.7f, slat, Hide: (left ? 0 : 16) | (right ? 0 : 32)));
        float high = top ? 14.6f : 16;
        if (state == BlindState.Up)
        {
            if (!top) return l.Count == 0 ? [new(0.9f, 15.6f, 0.1f, 1.05f, 16, 0.25f, cord)] : l; // unter dem Bündel hängt nichts mehr
            for (int k = 0; k < 7; k++) l.Add(new(a + 0.1f, 14.6f - (k + 1) * 0.42f, 0.5f, b - 0.1f, 14.6f - k * 0.42f - 0.1f, 2.5f, slat, Dv: k * 0.19f, Hide: (left ? 0 : 16) | (right ? 0 : 32)));
            l.Add(new(a, 10.9f, 0.45f, b, 11.6f, 2.55f, slat, Hide: (left ? 0 : 16) | (right ? 0 : 32)));
        }
        else
        {
            float turn = state == BlindState.Shut ? 74 : 8;
            for (float y = 1; y < high - 0.4f; y += 2)
            {
                if (bottom && y < 1.5f) continue;
                l.Add(new(a, y - 0.1f, mid - 1.12f, b, y + 0.1f, mid + 1.12f, slat, RotX: turn, Oy: y, Oz: mid, Dv: y / 16, Hide: (left ? 0 : 16) | (right ? 0 : 32)));
            }
            if (bottom) l.Add(new(a, 0.3f, mid - 0.7f, b, 1.2f, mid + 0.7f, slat, Hide: (left ? 0 : 16) | (right ? 0 : 32)));
            foreach (float x in (float[])[3.4f, 12.4f])
            {
                l.Add(new(x, bottom ? 1 : 0, mid - 1.28f, x + 0.22f, high, mid - 1.14f, cord));
                l.Add(new(x, bottom ? 1 : 0, mid + 1.14f, x + 0.22f, high, mid + 1.28f, cord));
            }
        }
        if (top && right)
        {
            l.Add(new(14.3f, 5.6f, 2.75f, 14.5f, 14.8f, 2.95f, cord)); // Zugschnur mit Glocke
            l.Add(new(14.05f, 4.5f, 2.55f, 14.75f, 5.7f, 3.15f, Ck(Clutter.TileOak)));
        }
        return l;
    }

    // ---------------- Hecke ----------------

    private static readonly int[] HedgeTwig = [Clutter.TileDark, Clutter.TilePale, Clutter.TileDark, Clutter.TileDark, Clutter.TileDark, Clutter.TileDark];

    /// <summary>
    /// Hecke: dunkler Kern, darüber zwei Lagen Laub, so entsteht Tiefe. Geschnitten glatt mit scharfen Kanten, ausgetrieben mit Büscheln, die überstehen. Jung ein
    /// Strauch mit sichtbaren Ruten.
    /// </summary>
    private static List<ModelBox> HedgeShape(ushort id, int mask)
    {
        int kind = GardenIds.HedgeKind(id), leaf = Garden.HedgeLeaf(kind), twig = Ck(HedgeTwig[kind]);
        var form = GardenIds.FormOf(id);
        var l = new List<ModelBox>();
        if (form == HedgeForm.Young)
        {
            foreach (var (x, z, h, turn) in ((float, float, float, float)[])[(4.4f, 5, 9, 12), (11.4f, 6.2f, 10.5f, -10), (7.6f, 11.2f, 9.6f, 6)])
            {
                l.Add(new(x - 0.35f, 0, z - 0.35f, x + 0.35f, h - 1.5f, z + 0.35f, twig, RotZ: turn * 0.6f, Ox: x, Oz: z));
                for (int k = 0; k < 3; k++)
                    l.Add(new(x - 2.6f + k * 0.4f, 1.8f + k * 2.7f, z - 2.6f + k * 0.4f, x + 2.6f - k * 0.4f, 4.6f + k * 2.7f, z + 2.6f - k * 0.4f, leaf, RotY: turn * 3 + k * 31, Ox: x, Oz: z, Du: k * 0.3f, Dv: k * 0.2f));
            }
            return l;
        }
        bool wild = form is HedgeForm.Wild or HedgeForm.LowWild, up = (mask & GardenShapes.Up) != 0;
        float h1 = form is HedgeForm.LowTrimmed or HedgeForm.LowWild ? 9 : up ? 16 : 15.4f, h0 = 0;
        (int Bit, float X, float Z)[] ways = [(GardenShapes.East, 1, 0), (GardenShapes.West, -1, 0), (GardenShapes.South, 0, 1), (GardenShapes.North, 0, -1)];
        bool e = (mask & GardenShapes.East) != 0, w = (mask & GardenShapes.West) != 0, s = (mask & GardenShapes.South) != 0, n = (mask & GardenShapes.North) != 0;
        if (form == HedgeForm.Arch) h0 = 13;
        // Eine Lage Laub: das Kreuz aus Mitte und Armen; eingerückt um inset
        void Layer(float inset, float y0, float y1, int tile, float du)
        {
            float a = 2 + inset, b = 14 - inset, west = w ? 0 : a, east = e ? 16 : b, north = n ? 0 : a, south = s ? 16 : b;
            bool alongX = w || e, alongZ = n || s;
            int hide = (up && y1 >= 16 ? 1 : 0) | ((mask & GardenShapes.Down) != 0 && y0 <= 0 ? 2 : 0);
            if (!alongZ || alongX) l.Add(new(west, y0, a, east, y1, b, tile, Du: du, Dv: du * 0.7f, Hide: hide | (n ? 0 : 0) | (w ? 16 : 0) | (e ? 32 : 0)));
            if (alongZ)
            {
                if (!alongX) l.Add(new(a, y0, north, b, y1, south, tile, Du: du, Dv: du * 0.7f, Hide: hide | (n ? 4 : 0) | (s ? 8 : 0)));
                else
                {
                    if (n) l.Add(new(a, y0, 0, b, y1, a, tile, Du: du, Dv: du * 0.7f, Hide: hide | 12));
                    if (s) l.Add(new(a, y0, b, b, y1, 16, tile, Du: du, Dv: du * 0.7f, Hide: hide | 12));
                }
            }
        }
        Layer(1.9f, h0 + (h0 > 0 ? 0.9f : 0), h1 - (up ? 0 : 1.4f), Ck(Clutter.TileGreens), 0.15f); // Kern: durch die Lücken sieht man Grün, nicht hindurch
        Layer(0.8f, h0 + (h0 > 0 ? 0.4f : 0), h1 - (up ? 0 : 0.7f), leaf, 0.37f);
        Layer(0, h0, h1, leaf, 0);
        if (h0 == 0 && (mask & GardenShapes.Down) == 0)
            foreach (float x in (float[])[5.2f, 9.8f]) l.Add(new(x, 0, 7.4f, x + 0.9f, 3, 8.3f, twig, Grain: 1));
        if (form == HedgeForm.Arch) // Bogen: an den Seiten, wo die Hecke weitergeht, gerundet
            foreach (var (bit, dx, dz) in ways)
            {
                if ((mask & bit) == 0) continue;
                for (int k = 0; k < 3; k++)
                {
                    float deep = 4.6f - k * 1.5f, y0 = 13 - (k + 1) * 2.1f, y1 = y0 + 2.3f;
                    l.Add(dx > 0 ? new(16 - deep, y0, 2, 16, y1, 14, leaf, Hide: 32) : dx < 0 ? new(0, y0, 2, deep, y1, 14, leaf, Hide: 16)
                        : dz > 0 ? new(2, y0, 16 - deep, 14, y1, 16, leaf, Hide: 8) : new(2, y0, 0, 14, y1, deep, leaf, Hide: 4));
                }
            }
        if (wild) // Austriebe: schräge Büschel an Seiten und Kante
        {
            for (int k = 0; k < 9; k++)
            {
                float x = 2.4f + k * 5.3f % 11, z = k % 2 == 0 ? 1.1f + k % 3 * 0.4f : 14.9f - k % 3 * 0.4f, y = 2 + k * 3.7f % (h1 - 4);
                if (w || e || !n && !s) l.Add(new(x, y, z - 1.2f, x + 3, y + 2.8f, z + 1.2f, leaf, RotY: k * 37, RotX: k % 2 == 0 ? 18 : -18, Ox: x + 1.5f, Oy: y, Oz: z, Du: k * 0.21f));
                else l.Add(new(z - 1.2f, y, x, z + 1.2f, y + 2.8f, x + 3, leaf, RotY: k * 37, Ox: z, Oy: y, Oz: x + 1.5f, Du: k * 0.21f));
            }
            if (!up) for (int k = 0; k < 5; k++)
            {
                float x = 3.6f + k * 4.1f % 9, z = 4 + k * 3.3f % 8;
                l.Add(new(x - 1.5f, h1 - 1, z - 1.5f, x + 1.5f, h1 + 1.6f + k % 3 * 0.8f, z + 1.5f, leaf, RotY: k * 49, Ox: x, Oz: z, Du: k * 0.3f));
                l.Add(new(x - 0.15f, h1 - 1, z - 0.15f, x + 0.15f, h1 + 2.4f + k % 3 * 0.8f, z + 0.15f, twig));
            }
        }
        return l;
    }

    // ---------------- Rankgitter, Pergola ----------------

    private static int ClimberTile(int climber) => Gd(Garden.TileClimber + climber);

    /// <summary>Eine einzelne Blüte oder Traube, dem Betrachter zugewandt: ein dünner Quader mit einem Viertel der Kachel.</summary>
    private static ModelBox Bloom(int climber, int quarter, float x, float y, float z, float size, float turn, float tilt = 0)
    {
        float h = size / 2, zoom = 8 / size; // das Viertel der Kachel füllt die Fläche
        // auf der Seite +Z liegt die Kachel nach x und 16 − y
        float du = (quarter & 1) * 0.5f - (x - h) / 16 * zoom, dv = (quarter >> 1) * 0.5f - (16 - y - h) / 16 * zoom;
        return new(x - h, y - h, z - 0.04f, x + h, y + h, z + 0.04f, Gd(Garden.TileBloom + climber), RotY: turn, RotX: tilt, Ox: x, Oy: y, Oz: z, Zoom: zoom, Du: du, Dv: dv, Hide: 0b110011);
    }

    /// <summary>
    /// Laub in kleinen Büscheln über eine Fläche verteilt (x0 bis x1, y0 bis y1, vor z): dünne Platten, jede etwas anders groß, tief und gekippt, damit der Umriss
    /// ausfranst und Schatten dazwischen fallen.
    /// </summary>
    private static IEnumerable<ModelBox> Tufts(int leaf, float x0, float x1, float y0, float y1, float z, float deep, int across, int rows, int seed)
    {
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < across; c++)
        {
            float U(int k) => (float)Hashing.Unit(9990 + seed, r * 8 + c, k, 5);
            float w = (x1 - x0) / across, h = (y1 - y0) / rows, half = w * (0.56f + U(0) * 0.24f), tall = h * (0.56f + U(1) * 0.26f);
            float edge = System.Math.Min(half * 0.8f, (x1 - x0) / 2);
            float x = System.Math.Clamp(x0 + w * (c + 0.5f + (r % 2 == 0 ? 0.18f : -0.18f) + (U(2) - 0.5f) * 0.4f), x0 + edge, x1 - edge), y = System.Math.Max(y0 + tall * 0.95f, y0 + h * (r + 0.5f + (U(3) - 0.5f) * 0.4f)), at = z + deep * U(4);
            yield return new(x - half, y - tall, at, x + half, y + tall, at + 0.35f, leaf, RotX: (U(5) - 0.3f) * 34, RotY: (U(6) - 0.5f) * 40, RotZ: (U(7) - 0.5f) * 24, Ox: x, Oy: y, Oz: at, Du: U(8), Dv: U(9));
        }
    }

    /// <summary>Rankgitter: Rahmen und schräge Latten, davor die Pflanze: erst Triebe unten, dann halb, dann ganz bewachsen und blühend.</summary>
    private static List<ModelBox> TrellisShape(int finish, int growth, int mask)
    {
        int wood = GdWood(finish), nail = Ck(Clutter.TileIron);
        bool left = (mask & GardenShapes.Left) == 0, right = (mask & GardenShapes.Right) == 0, top = (mask & GardenShapes.Above) == 0, bottom = (mask & GardenShapes.Below) == 0;
        var l = new List<ModelBox>();
        if (left) l.Add(new(0.1f, 0, 0.3f, 1.3f, 16, 1.7f, wood, Grain: 1));
        if (right) l.Add(new(14.7f, 0, 0.3f, 15.9f, 16, 1.7f, wood, Grain: 1));
        float a = left ? 1.3f : 0, b = right ? 14.7f : 16;
        if (top) l.Add(new(a, 14.6f, 0.35f, b, 15.8f, 1.65f, wood, Grain: 0));
        if (bottom) l.Add(new(a, 0.6f, 0.35f, b, 1.8f, 1.65f, wood, Grain: 0));
        for (int k = 0; k < 4; k++) l.Add(new(k * 4 + 1.55f, bottom ? 1.8f : 0, 0.55f, k * 4 + 2.45f, top ? 14.6f : 16, 0.95f, wood, Grain: 1, Du: k * 0.2f));
        for (int k = 0; k < 4; k++) if (!(bottom && k == 0) && !(top && k == 3)) l.Add(new(a, k * 4 + 1.55f, 0.95f, b, k * 4 + 2.45f, 1.35f, wood, Grain: 0, Dv: k * 0.2f));
        for (int k = 0; k < 16; k += 3) l.Add(new(k % 4 * 4 + 1.8f, k / 4 * 4 + 1.8f, 1.35f, k % 4 * 4 + 2.2f, k / 4 * 4 + 2.2f, 1.42f, nail));
        if (growth > 0) TrellisPlant(l, GardenIds.ClimberOf(growth), GardenIds.StageOf(growth), left, right, top, bottom);
        return l;
    }

    private static void TrellisPlant(List<ModelBox> l, int climber, int stage, bool left, bool right, bool top, bool bottom)
    {
        int leaf = ClimberTile(climber), stem = Ck(Clutter.TileDark);
        float high = stage == 1 ? 8 : 16;
        // Haupttriebe, die sich durch das Gitter winden
        foreach (var (x, lean) in ((float, float)[])[(4.6f, 5), (10.6f, -6)])
        {
            l.Add(new(x - 0.3f, 0, 1.35f, x + 0.3f, high * 0.55f, 1.95f, stem, RotZ: lean, Ox: x, Oz: 1.6f, Grain: 1));
            l.Add(new(x - 0.22f, high * 0.5f, 1.35f, x + 0.22f, high, 1.8f, stem, RotZ: -lean, Ox: x, Oy: high * 0.5f, Oz: 1.6f, Grain: 1));
        }
        // hinten eine lichte Lage gegen die Latten, davor Büschel; der Umriss franst aus
        if (stage > 1) l.Add(new(left ? 0.6f : 0, bottom ? 0.3f : 0, 1.75f, right ? 15.4f : 16, stage == 2 ? 11 : 16, 2, leaf));
        l.AddRange(stage switch
        {
            1 => Tufts(leaf, 1.5f, 14.5f, 0, 8, 1.9f, 0.6f, 3, 2, climber),
            2 => Tufts(leaf, 0.6f, 15.4f, 0, 14, 2.1f, 0.9f, 3, 4, climber),
            _ => Tufts(leaf, left ? 0.2f : -0.6f, right ? 15.8f : 16.6f, 0, 16, 2.2f, 1.3f, 4, 4, climber),
        });
        if (stage == 3 && top) // über die Oberkante
            l.AddRange(Tufts(leaf, 0.6f, 15.4f, 14.6f, 17.4f, 0.8f, 0.8f, 4, 1, climber + 7));
        if (stage < 3) return;
        bool hangs = climber is 2 or 4;
        (float X, float Y)[] at = [(3.6f, 12.6f), (8.3f, 9.4f), (12.6f, 12.9f), (4.9f, 5.6f), (11.8f, 5.2f), (8.1f, 14.2f), (13.6f, 8.8f), (2.6f, 8.9f), (8, 2.4f)];
        for (int k = 0; k < (hangs ? 6 : at.Length); k++)
            l.Add(Bloom(climber, k % 4, at[k].X, at[k].Y - (hangs ? 1 : 0), 3.9f + k % 3 * 0.12f, hangs ? 4.6f : climber == 0 ? 2.4f : 3.6f + k % 2 * 0.5f, (k * 29 % 40) - 20, hangs ? 0 : -10));
    }

    /// <summary>Pfosten mit Fuß und Kopfband; bewachsen winden sich Triebe herum.</summary>
    private static List<ModelBox> PergolaPostShape(int finish, int growth, int mask)
    {
        int wood = GdWood(finish), iron = Gd(Garden.TileBlack);
        bool foot = (mask & GardenShapes.Below) == 0, head = (mask & GardenShapes.Above) == 0;
        var l = new List<ModelBox> { new(6.2f, foot ? 0.9f : 0, 6.2f, 9.8f, head ? 15.2f : 16, 9.8f, wood, Grain: 1) };
        if (foot)
        {
            l.Add(new(5.9f, 0.25f, 5.9f, 10.1f, 2.9f, 10.1f, iron));  // Schuh
            l.Add(new(5.1f, 0, 5.1f, 10.9f, 0.5f, 10.9f, iron));
            foreach (float x in (float[])[5.4f, 10]) foreach (float z in (float[])[5.4f, 10]) l.Add(new(x, 0.5f, z, x + 0.6f, 0.8f, z + 0.6f, Gd(Garden.TileAlu)));
        }
        if (head) { l.Add(new(5.7f, 15.2f, 5.7f, 10.3f, 15.8f, 10.3f, wood)); l.Add(new(6.6f, 15.8f, 6.6f, 9.4f, 16, 9.4f, wood)); }
        if (growth == 0) return l;
        int climber = GardenIds.ClimberOf(growth), stage = GardenIds.StageOf(growth), leaf = ClimberTile(climber), stem = Ck(Clutter.TileDark);
        int turns = stage == 1 ? 4 : 8;
        for (int k = 0; k < turns; k++) // die Ranke windet sich um den Pfosten
        {
            float y = k * 2;
            var piece = new List<ModelBox> { new(5.9f, y, 9.8f, 10.1f, y + 0.6f, 10.4f, stem, RotZ: 26, Ox: 8, Oy: y + 0.3f, Oz: 10.1f, Grain: 0) };
            l.AddRange(WreckQuarter(piece, k));
        }
        for (int side = 0; side < 4; side++)
        {
            float top = stage == 1 ? 7 + side % 2 * 2 : 16;
            var pads = new List<ModelBox>();
            if (stage == 1) pads.AddRange(Tufts(leaf, 5.4f, 10.6f, 0, top, 10.2f, 0.5f, 1, 2, climber * 4 + side));
            else
            {
                float wide = stage == 2 ? 0.2f : 1.1f;
                pads.Add(new(6.2f - wide, 0, 10, 9.8f + wide, 16, 10.25f, leaf, Du: side * 0.27f, Dv: side * 0.19f));
                pads.AddRange(Tufts(leaf, 5.6f - wide, 10.4f + wide, 0, 16, 10.3f, stage == 2 ? 0.5f : 1.1f, stage == 2 ? 1 : 2, 4, climber * 4 + side));
                if (stage == 3)
                    for (int k = 0; k < 2; k++)
                        pads.Add(Bloom(climber, (side + k) % 4, 6 + (side * 3 + k * 5) % 5, 4.2f + k * 6.6f + side * 0.9f, 12.1f, climber is 2 or 4 ? 4 : climber == 0 ? 2.2f : 3.4f, k == 0 ? 12 : -14));
            }
            l.AddRange(WreckQuarter(pads, side));
        }
        return l;
    }

    /// <summary>
    /// Balken längs X mit profilierten Köpfen; darauf liegen zwei Latten quer, die sich mit denen der Nachbarn zu Reihen verbinden. Darüber und darunter das Laub.
    /// </summary>
    private static List<ModelBox> PergolaBeamShape(ushort id, int mask)
    {
        int finish = GardenIds.FinishOf(id), growth = GardenIds.GrowthOf(id), wood = GdWood(finish);
        bool start = (mask & GardenShapes.Start) != 0, end = (mask & GardenShapes.End) != 0, crossed = (mask & GardenShapes.Crossed) != 0;
        var l = new List<ModelBox>();
        const float y0 = 9.4f, y1 = 13.4f;
        foreach (float z in (float[])[5.1f, 9.3f]) // zwei Zangen, dazwischen der Pfosten
        {
            l.Add(new(start ? 0 : 2.4f, y0, z, end ? 16 : 13.6f, y1, z + 1.6f, wood, Grain: 0, Hide: (start ? 16 : 0) | (end ? 32 : 0)));
            if (!start) { l.Add(new(0.9f, y0 + 1.3f, z, 2.4f, y1, z + 1.6f, wood, Grain: 0)); l.Add(new(0, y0 + 2.5f, z, 0.9f, y1, z + 1.6f, wood, Grain: 0)); } // Kopf in Stufen geschweift
            if (!end) { l.Add(new(13.6f, y0 + 1.3f, z, 15.1f, y1, z + 1.6f, wood, Grain: 0)); l.Add(new(15.1f, y0 + 2.5f, z, 16, y1, z + 1.6f, wood, Grain: 0)); }
        }
        if ((mask & GardenShapes.OnPost) != 0)
        {
            l.Add(new(6.2f, 0, 6.7f, 9.8f, y1 - 0.2f, 9.3f, wood, Grain: 1)); // der Pfosten steckt dazwischen
            l.Add(new(6.2f, 0, 6.2f, 9.8f, y0, 9.8f, wood, Grain: 1));
            l.Add(new(7.6f, 11, 4.8f, 8.4f, 11.8f, 11.2f, Gd(Garden.TileAlu)));       // Bolzen
            foreach (int way in (int[])[-1, 1]) // Kopfbänder
                l.Add(new(7.3f, 1.2f, 7.2f, 8.7f, 11, 8.8f, wood, RotZ: way * -45, Ox: 8, Oy: 3.2f, Oz: 8, Grain: 1));
        }
        foreach (float x in (float[])[3.2f, 11.2f]) l.Add(new(x, y1, crossed ? 0 : -3, x + 1.5f, y1 + 2.3f, crossed ? 16 : 19, wood, Grain: 2)); // Querlatten
        if (growth == 0) return l;
        int climber = GardenIds.ClimberOf(growth), stage = GardenIds.StageOf(growth), leaf = ClimberTile(climber);
        float wide = stage == 1 ? 3 : stage == 2 ? 6 : 8;
        l.Add(new(0, y1 + 0.9f, 8 - wide, 16, y1 + 1.2f, 8 + wide, leaf, Hide: 48));
        for (int k = 0; k < (stage == 1 ? 4 : stage == 2 ? 6 : 9); k++) // Büschel obenauf, flach und gekippt
        {
            float x = 2.4f + k * 5.6f % 11.4f, z = 8 - wide + 2 + k * 3.7f % (2 * wide - 4 + 0.1f), half = 2.3f + k % 3 * 0.4f;
            l.Add(new(x - half, y1 + 1.6f, z - half, x + half, y1 + 1.95f, z + half, leaf, RotX: k * 17 % 40 - 20, RotZ: k * 23 % 40 - 20, RotY: k * 41, Ox: x, Oy: y1 + 1.8f, Oz: z, Du: k * 0.31f, Dv: k * 0.17f));
        }
        if (stage == 3)
        {
            l.AddRange(Tufts(leaf, 0, 16, y0 - 0.6f, y1 + 1, 11, 0.8f, 4, 2, climber));
            var behind = new List<ModelBox>();
            behind.AddRange(Tufts(leaf, 0, 16, y0 - 0.6f, y1 + 1, 11, 0.8f, 4, 2, climber + 9));
            l.AddRange(WreckQuarter(behind, 2));
            bool hangs = climber is 2 or 4;
            (float X, float Z)[] at = [(3, 12.4f), (8.4f, 3.4f), (12.6f, 12.7f), (5.6f, 8), (13.5f, 5.4f), (1.8f, 4.6f)];
            for (int k = 0; k < at.Length; k++)
            {
                float size = hangs ? 5.4f - k % 3 * 0.5f : climber == 0 ? 2.2f : 3.6f, y = hangs ? y0 - 1.6f - k % 2 * 0.8f : y1 - k % 3 * 1.7f, turn = k * 57;
                l.Add(Bloom(climber, k % 4, at[k].X, y, at[k].Z, size, turn));
                l.Add(Bloom(climber, (k + 1) % 4, at[k].X, y, at[k].Z, size, turn + 90));
            }
            if (!hangs) for (int k = 0; k < 4; k++) l.Add(Bloom(climber, k, 2.4f + k * 3.9f, y1 + 2.9f, 5 + k * 5 % 8, 3.6f, k * 31, -70));
        }
        return l;
    }

    // ---------------- Brunnen, Regenwasser ----------------

    /// <summary>Achteck als Rohr: acht Wandstücke mit der Dicke <paramref name="thick"/> innerhalb des Halbmessers <paramref name="r"/>.</summary>
    private static void Ring8(List<ModelBox> l, float r, float thick, float y0, float y1, int tile, int top = -1, float du = 0)
    {
        float half = 0.4142f * r;
        for (int k = 0; k < 8; k++)
            l.Add(new(8 - half - 0.02f * (k % 2), y0 + 0.01f * (k % 2), 8 + r - thick, 8 + half + 0.02f * (k % 2), y1 - 0.01f * (k % 2), 8 + r, tile, RotY: k * 45, Ox: 8, Oz: 8, TopTile: top, Du: du + k * 0.27f));
    }

    /// <summary>Ein Achteck als Scheibe.</summary>
    private static void Disc8(List<ModelBox> l, float r, float y0, float y1, int tile)
    {
        float half = 0.4142f * r;
        for (int k = 0; k < 4; k++) l.Add(new(8 - half, y0, 8 - r, 8 + half, y1 - k * 0.004f, 8 + r, tile, RotY: k * 45, Ox: 8, Oz: 8));
    }

    /// <summary>Wasser im Achteck: Streifen nebeneinander statt übereinander, damit keine Kante zu sehen ist; die Stufen an den Schrägen verschwinden in der Wand.</summary>
    private static void Pool8(List<ModelBox> l, float r, float y0, float y1, int tile)
    {
        float half = 0.4142f * r, step = (r - half) / 4;
        l.Add(new(8 - r, y0, 8 - half, 8 + r, y1, 8 + half, tile));
        for (int k = 0; k < 4; k++)
        {
            float near = half + k * step, wide = 1.4142f * r - near;
            l.Add(new(8 - wide, y0, 8 + near, 8 + wide, y1, 8 + near + step, tile));
            l.Add(new(8 - wide, y0, 8 - near - step, 8 + wide, y1, 8 - near, tile));
        }
    }

    /// <summary>Gemauerter Brunnenring mit einem Kranz aus behauenen Steinen, unten im Dunkeln steht das Wasser.</summary>
    private static List<ModelBox> WellShape()
    {
        int stone = Ck(Clutter.TileRubble), rim = Gd(Garden.TileRim), wood = Ck(Clutter.TileDark);
        var l = new List<ModelBox>();
        Ring8(l, 7.6f, 2.1f, 0, 11.4f, stone);
        Ring8(l, 8, 2.9f, 11.4f, 13.6f, rim, rim);
        Disc8(l, 5.6f, 0.2f, 1.4f, Ck(Clutter.TileAsh));
        Pool8(l, 5.5f, 4.2f, 5, Icebox.Tile(Icebox.TileWater));
        foreach (float x in (float[])[0, 14.2f]) l.Add(new(x, 0, 7.1f, x + 1.8f, 16, 8.9f, wood, Grain: 1)); // die beiden Pfosten des Dachs
        return l;
    }

    /// <summary>Haspel mit Kurbel, Seil und Eimer unter einem kleinen Satteldach aus Schindeln.</summary>
    private static List<ModelBox> WellRoof()
    {
        int wood = Ck(Clutter.TileDark), pale = Ck(Clutter.TilePale), iron = Ck(Clutter.TileIron), rope = Ck(Clutter.TileRope), shingle = Ck(Clutter.TileOak);
        var l = new List<ModelBox>();
        foreach (float x in (float[])[0, 14.2f])
        {
            l.Add(new(x, 0, 7.1f, x + 1.8f, 11.6f, 8.9f, wood, Grain: 1));
            foreach (int way in (int[])[-1, 1]) l.Add(new(x + 0.4f, 6.4f, 7.5f, x + 1.4f, 12.4f, 8.5f, wood, RotX: way * 44, Ox: x + 0.9f, Oy: 6.6f, Oz: 8, Grain: 1)); // Kopfband
        }
        SteamRound(l, 0, 1.8f, 14.2f, 4.6f, 8, 1.15f, pale, Ck(Clutter.TileButt));
        for (int k = 0; k < 7; k++) SteamRound(l, 0, 6.2f + k * 0.62f, 6.75f + k * 0.62f, 4.6f, 8, 1.5f, rope); // aufgewickeltes Seil
        l.Add(new(7.8f, -3.4f, 9.1f, 8.2f, 4.8f, 9.5f, rope));
        l.Add(new(15.9f, 4.2f, 7.6f, 16.8f, 5, 8.4f, iron)); // Kurbel
        l.Add(new(16.4f, 4.3f, 7.7f, 16.9f, 4.9f, 11.3f, iron));
        l.Add(new(16.4f, 4.15f, 10.6f, 18.6f, 5.05f, 11.5f, pale));
        // Eimer
        l.Add(new(6.4f, -7.2f, 7.7f, 9.6f, -4, 10.9f, pale, Grain: 1));
        l.Add(new(6.7f, -4.1f, 8, 9.3f, -3.95f, 10.6f, Icebox.Tile(Icebox.TileWater)));
        foreach (float y in (float[])[-6.7f, -4.9f]) l.Add(new(6.3f, y, 7.6f, 9.7f, y + 0.4f, 11, iron));
        l.Add(new(6.5f, -4, 9.15f, 6.8f, -3.2f, 9.45f, iron)); l.Add(new(9.2f, -4, 9.15f, 9.5f, -3.2f, 9.45f, iron)); l.Add(new(6.5f, -3.4f, 9.15f, 9.5f, -3.1f, 9.45f, iron));
        // Dach: je Seite vier Reihen Schindeln, die sich überdecken
        foreach (int way in (int[])[-1, 1])
            for (int row = 0; row < 4; row++)
            {
                float down = row * 2.55f, z = 8 + way * (0.4f + down * 0.77f), y = 15.2f - down * 0.64f;
                for (int k = 0; k < 5; k++)
                    l.Add(new(-1.2f + k * 3.7f + row % 2 * 0.5f, y - 0.25f, z - 1.75f, 2.3f + k * 3.7f + row % 2 * 0.5f, y + 0.25f, z + 1.75f, shingle, RotX: way * 40, Ox: 8, Oy: y, Oz: z, Grain: 2, Du: k * 0.2f, Dv: row * 0.3f));
            }
        l.Add(new(-1.4f, 15.2f, 7.2f, 17.4f, 16.1f, 8.8f, wood, Grain: 0)); // Firstbohle
        return l;
    }

    /// <summary>Regentonne: Dauben mit drei Reifen, oben offen mit einem Sieb, unten ein Hahn. Das Wasser zeichnet <see cref="GardenShown"/>.</summary>
    private static List<ModelBox> RainBarrelShape()
    {
        int stave = Icebox.Tile(Icebox.TileStave), inside = Icebox.Tile(Icebox.TileWet), hoop = Gd(Garden.TileBlack), brass = Ck(Clutter.TileBrass);
        var l = new List<ModelBox>();
        Disc8(l, 5.9f, 0.6f, 1.6f, inside);
        Ring8(l, 6.2f, 0.9f, 0, 4, stave);
        Ring8(l, 6.9f, 1, 4, 11, stave, inside);
        Ring8(l, 6.2f, 0.9f, 11, 15, stave, Icebox.Tile(Icebox.TileStaveEnd));
        Ring8(l, 6.38f, 0.4f, 1, 2.1f, hoop);
        Ring8(l, 7.08f, 0.4f, 4.6f, 5.7f, hoop);
        Ring8(l, 7.08f, 0.4f, 9.3f, 10.4f, hoop);
        Ring8(l, 6.38f, 0.4f, 12.9f, 14, hoop);
        l.Add(new(7.5f, 2.6f, 14, 8.5f, 3.5f, 15.8f, brass));
        l.Add(new(7.6f, 1.6f, 15, 8.4f, 2.6f, 15.8f, brass));
        l.Add(new(6.8f, 3.9f, 14.9f, 9.2f, 4.4f, 15.5f, brass));
        l.Add(new(7.75f, 3.5f, 15, 8.25f, 3.95f, 15.4f, brass));
        return l;
    }

    /// <summary>Dachrinne: halbrund aus fünf Blechen, vorn der umgebördelte Rand, Halter aus Bandeisen; an den Enden ein Deckel, über dem Fallrohr der Trichter.</summary>
    private static List<ModelBox> GutterShape(int metal, int mask)
    {
        int sheet = Gd(Garden.TileSheet + metal), iron = Gd(Garden.TileBlack);
        bool left = (mask & GardenShapes.Left) == 0, right = (mask & GardenShapes.Right) == 0;
        const float y = 14.6f, z = 3.1f, r = 2.7f; // Mitte des Halbrunds
        int ends = (left ? 0 : 16) | (right ? 0 : 32);
        var l = new List<ModelBox>();
        for (int k = 0; k < 5; k++)
        {
            float turn = -72 + k * 36, half = r * 0.34f;
            l.Add(new(0, y - r, z - half, 16, y - r + 0.35f, z + half, sheet, RotX: turn, Oy: y, Oz: z, Grain: 0, Hide: ends, Dv: k * 0.13f));
        }
        l.Add(new(0, y - 0.1f, z + r - 0.35f, 16, y + 0.55f, z + r + 0.35f, sheet, Grain: 0, Hide: ends)); // Wulst
        l.Add(new(0, y - 0.1f, z - r - 0.1f, 16, y + 1.1f, z - r + 0.25f, sheet, Grain: 0, Hide: ends));
        foreach (var (on, x) in ((bool, float)[])[(left, 0.05f), (right, 15.6f)])
            if (on) { l.Add(new(x, y - r * 0.92f, z - r * 0.62f, x + 0.35f, y, z + r * 0.62f, sheet)); l.Add(new(x, y - r * 0.6f, z - r * 0.95f, x + 0.35f, y - 0.02f, z + r * 0.95f, sheet)); }
        foreach (float x in (float[])[3.6f, 11.6f]) // Halter
        {
            l.Add(new(x, y + 0.7f, 0, x + 0.8f, y + 1.15f, z + r + 0.2f, iron));
            l.Add(new(x, y - 1.4f, 0, x + 0.8f, y + 0.8f, 0.4f, iron));
        }
        if ((mask & GardenShapes.Outlet) != 0)
        {
            l.Add(new(6.2f, 9.4f, 1.3f, 9.8f, y - r + 0.4f, 4.9f, sheet)); // Einlaufkasten
            l.Add(new(5.7f, 11, 0.8f, 10.3f, 11.7f, 5.4f, sheet));
            SteamRound(l, 1, 0, 9.6f, 8, 3.1f, 1.35f, sheet);
        }
        return l;
    }

    /// <summary>Fallrohr mit Muffe und Schellen; ist es das letzte, biegt es unten nach vorn aus, über einer Regentonne läuft es in sie hinein.</summary>
    private static List<ModelBox> DownpipeShape(int metal, int mask)
    {
        int sheet = Gd(Garden.TileSheet + metal), iron = Gd(Garden.TileBlack);
        bool below = (mask & GardenShapes.Below) != 0, barrel = (mask & GardenShapes.Outlet) != 0;
        var l = new List<ModelBox>();
        float foot = below ? 0 : barrel ? 3.4f : 2.8f;
        SteamRound(l, 1, foot, 16, 8, 3.1f, 1.35f, sheet);
        SteamRound(l, 1, 12.6f, 13.9f, 8, 3.1f, 1.62f, sheet);
        l.Add(new(6.2f, 10.4f, 0, 9.8f, 11.2f, 4.9f, iron)); // Schelle
        l.Add(new(7.6f, 10.5f, 4.9f, 8.4f, 11.1f, 5.5f, Gd(Garden.TileAlu)));
        if (below) return l;
        if (barrel) // bis über die Mitte der Tonne
        {
            l.Add(new(6.75f, 2.2f, 2, 9.25f, 4.7f, 7.6f, sheet, RotX: 14, Ox: 8, Oy: 3.4f, Oz: 3));
            l.Add(new(6.8f, -1.6f, 6.2f, 9.2f, 2.9f, 8.6f, sheet));
        }
        else
        {
            l.Add(new(6.8f, 1.1f, 2.4f, 9.2f, 3.5f, 6.4f, sheet, RotX: 28, Ox: 8, Oy: 2.6f, Oz: 3.1f));
            l.Add(new(6.6f, -0.05f + 0.1f, 5.6f, 9.4f, 1.9f, 7.4f, sheet));
        }
        return l;
    }

    // ---------------- Gartenmöbel ----------------

    /// <summary>Bank: geschwungene Seiten aus Holz, Sitz und Lehne aus Latten; mehrere nebeneinander haben nur außen Armlehnen.</summary>
    private static List<ModelBox> GardenBench(int finish, int mask)
    {
        int wood = GdWood(finish), iron = Gd(Garden.TileBlack);
        bool left = (mask & GardenShapes.Left) == 0, right = (mask & GardenShapes.Right) == 0;
        var l = new List<ModelBox>();
        for (int k = 0; k < 4; k++) l.Add(new(0, 6.2f, 4 + k * 2.6f, 16, 7, 6.2f + k * 2.6f, wood, Grain: 0, Dv: k * 0.17f, Hide: (left ? 0 : 16) | (right ? 0 : 32)));  // Sitz
        for (int k = 0; k < 3; k++) l.Add(new(0, 8.6f + k * 2.5f, 2, 16, 10.5f + k * 2.5f + (k == 2 ? 0.5f : 0), 2.8f, wood, RotX: -9, Oy: 7, Oz: 2.4f, Grain: 0, Dv: k * 0.23f, Hide: (left ? 0 : 16) | (right ? 0 : 32)));
        foreach (var (outer, x) in ((bool, float)[])[(left, 0.8f), (right, 13.8f)])
        {
            if (!outer) { l.Add(new(x < 8 ? 0 : 15.2f, 5.2f, 3.8f, x < 8 ? 0.8f : 16, 6.2f, 14, iron)); continue; }
            foreach (float dx in (float[])[0]) // gusseiserne Wangen
            {
                float a = x + dx, b = a + 1.4f;
                l.Add(new(a, 0, 12.4f, b, 10.4f, 13.8f, iron));                               // vorderes Bein bis zur Armlehne
                l.Add(new(a, 0, 2.2f, b, 6.6f, 3.6f, iron, RotX: 10, Oy: 6.6f, Oz: 3));         // hinteres Bein
                l.Add(new(a, 6.2f, 1.5f, b, 16, 2.4f, iron, RotX: -9, Oy: 7, Oz: 2.4f));          // Lehne
                l.Add(new(a, 5.2f, 2.6f, b, 6.2f, 13.6f, iron));                              // Zarge
                l.Add(new(a, 2.2f, 3.4f, b, 2.9f, 12.6f, iron));                              // Steg
                foreach (int way in (int[])[-1, 1]) l.Add(new(a + 0.3f, 2.4f, 7.7f, b - 0.3f, 5.6f, 8.3f, iron, RotX: way * 38, Oy: 4, Oz: 8)); // Zierkreuz
                l.Add(new(a - 0.3f, 10.4f, 2.4f, b + 0.3f, 11.3f, 14.6f, wood, Grain: 2));      // Armlehne
            }
        }
        return l;
    }

    /// <summary>Stuhl: Lattensitz, schräge Lehne mit senkrechten Stäben, flache Armlehnen.</summary>
    private static List<ModelBox> GardenChair(int finish)
    {
        int wood = GdWood(finish), brass = Ck(Clutter.TileBrass);
        var l = new List<ModelBox>();
        for (int k = 0; k < 4; k++) l.Add(new(2.4f, 6.3f, 3.6f + k * 2.5f, 13.6f, 7, 5.7f + k * 2.5f, wood, Grain: 0, Dv: k * 0.2f));
        l.Add(new(2, 5.2f, 12.6f, 14, 6.3f, 13.5f, wood, Grain: 0)); // Zarge
        for (int k = 0; k < 5; k++) l.Add(new(3 + k * 2.08f, 7.2f, 2.2f, 4.6f + k * 2.08f, 15.2f - System.Math.Abs(k - 2) * 0.35f, 2.8f, wood, RotX: -12, Oy: 7, Oz: 2.6f, Grain: 1, Du: k * 0.2f));
        l.Add(new(2.2f, 13.2f, 1.75f, 13.8f, 14.4f, 2.3f, wood, RotX: -12, Oy: 7, Oz: 2.6f, Grain: 0));
        l.Add(new(2.2f, 7.8f, 1.75f, 13.8f, 8.8f, 2.3f, wood, RotX: -12, Oy: 7, Oz: 2.6f, Grain: 0));
        foreach (float x in (float[])[1, 13.6f])
        {
            l.Add(new(x, 0, 12.2f, x + 1.4f, 10.2f, 13.8f, wood, Grain: 1));
            l.Add(new(x, 0, 1.6f, x + 1.4f, 10.2f, 3.2f, wood, Grain: 1));
            l.Add(new(x, 5.3f, 3.2f, x + 1.4f, 6.4f, 12.2f, wood, Grain: 2));
            l.Add(new(x, 2.4f, 3.2f, x + 1.1f, 3.2f, 12.2f, wood, Grain: 2));
            l.Add(new(x - 0.5f, 10.2f, 1.4f, x + 1.9f, 11, 14.8f, wood, Grain: 2)); // Armlehne
            foreach (float z in (float[])[2.2f, 12.8f]) l.Add(new(x + 0.45f, 11, z, x + 0.95f, 11.08f, z + 0.5f, brass));
        }
        return l;
    }

    /// <summary>Tisch mit Lattenplatte; mehrere aneinander werden einer, Beine stehen nur an den äußeren Ecken.</summary>
    private static List<ModelBox> GardenTable(int finish, int mask)
    {
        int wood = GdWood(finish);
        bool e = (mask & GardenShapes.East) != 0, w = (mask & GardenShapes.West) != 0, s = (mask & GardenShapes.South) != 0, n = (mask & GardenShapes.North) != 0;
        float x0 = w ? 0 : 0.5f, x1 = e ? 16 : 15.5f, z0 = n ? 0 : 0.5f, z1 = s ? 16 : 15.5f;
        var l = new List<ModelBox>();
        for (int k = 0; k < 5; k++)
        {
            float a = k * 3.2f + 0.15f, b = k * 3.2f + 3.05f;
            if (k == 0) a = System.Math.Max(a, z0);
            if (k == 4) b = System.Math.Min(b, z1);
            l.Add(new(x0, 14.8f, a, x1, 16, b, wood, Grain: 0, Dv: k * 0.21f, Du: k * 0.37f, Hide: (w ? 16 : 0) | (e ? 32 : 0)));
        }
        if (!n) l.Add(new(w ? 0 : 1.6f, 12.4f, 1.6f, e ? 16 : 14.4f, 14.8f, 2.6f, wood, Grain: 0));
        if (!s) l.Add(new(w ? 0 : 1.6f, 12.4f, 13.4f, e ? 16 : 14.4f, 14.8f, 14.4f, wood, Grain: 0));
        if (!w) l.Add(new(1.6f, 12.4f, n ? 0 : 2.6f, 2.6f, 14.8f, s ? 16 : 13.4f, wood, Grain: 2));
        if (!e) l.Add(new(13.4f, 12.4f, n ? 0 : 2.6f, 14.4f, 14.8f, s ? 16 : 13.4f, wood, Grain: 2));
        foreach (var (on, x, z) in ((bool, float, float)[])[(!w && !n, 1.2f, 1.2f), (!e && !n, 12.6f, 1.2f), (!w && !s, 1.2f, 12.6f), (!e && !s, 12.6f, 12.6f)])
        {
            if (!on) continue;
            l.Add(new(x, 2, z, x + 2.2f, 14.8f, z + 2.2f, wood, Grain: 1));
            l.Add(new(x + 0.3f, 0, z + 0.3f, x + 1.9f, 2, z + 1.9f, wood, Grain: 1));
        }
        return l;
    }

    /// <summary>
    /// Sonnenschirm über zwei Blöcke: unten der Steinfuß und der Stock, oben das Tuch. Offen reicht es rundum in die Nachbarblöcke: acht schräge Bahnen auf Streben,
    /// geschlossen hängt es in Falten am Stock und ist mit einem Band gebunden.
    /// </summary>
    private static List<ModelBox> ParasolShape(int hue, bool open, bool upper)
    {
        int cloth = Gd(Garden.TileShade + hue), wood = Ck(Clutter.TilePale), brass = Ck(Clutter.TileBrass), stone = Gd(Garden.TileRim);
        var l = new List<ModelBox>();
        if (!upper)
        {
            Disc8(l, 5.4f, 0, 1.6f, stone);
            Disc8(l, 3.6f, 1.6f, 2.5f, stone);
            SteamRound(l, 1, 2.5f, 4.8f, 8, 8, 1.2f, brass);
            l.Add(new(9, 3.2f, 7.6f, 10.4f, 4, 8.4f, brass)); // Klemmschraube
            SteamRound(l, 1, 4.8f, 16, 8, 8, 0.75f, wood);
            if (!open) for (int k = 0; k < 8; k++) l.Add(new(7.2f, 11.6f + k % 2 * 0.9f, 8.4f, 8.8f, 16, 9.9f, cloth, RotY: k * 45, Ox: 8, Oz: 8, Dv: 0.75f)); // Zipfel des Tuchs
            return l;
        }
        SteamRound(l, 1, 0, 14.6f, 8, 8, 0.75f, wood);
        SteamRound(l, 1, 14.4f, 15.9f, 8, 8, 0.8f, brass); // Knauf
        if (!open)
        {
            for (int k = 0; k < 8; k++)
            {
                l.Add(new(6.9f, 0, 8.3f, 9.1f, 5, 10.2f, cloth, RotY: k * 45, Ox: 8, Oz: 8, Du: k * 0.1f));
                l.Add(new(7, 5, 8.3f, 9, 9.5f, 9.8f - k % 2 * 0.2f, cloth, RotY: k * 45, Ox: 8, Oz: 8, Du: k * 0.1f));
                l.Add(new(7.2f, 9.5f, 8.2f, 8.8f, 14.4f, 9.2f, cloth, RotY: k * 45, Ox: 8, Oz: 8, Du: k * 0.1f));
            }
            Ring8(l, 2.5f, 0.5f, 3.4f, 4.3f, Ck(Clutter.TileCanvas)); // Band
            return l;
        }
        const float slope = 20;
        for (int k = 0; k < 8; k++)
        {
            float turn = k * 45;
            // eine Bahn aus acht Streifen, nach außen breiter; erst schräg gestellt, dann um den Stock gedreht. Nur der äußerste zeigt das Band am Saum.
            for (int strip = 0; strip < 8; strip++)
            {
                float a = 0.4f + strip * 2.875f, b = a + 2.875f, half = (a + b) / 2 * 0.4142f, from = strip == 7 ? 0.815f : strip * 0.18f % 0.68f;
                l.Add(Moved(new(8 - half, 14.2f, 8 + a, 8 + half, 14.45f, 8 + b, cloth, Du: k * 0.5f, Dv: from - (8 + a) / 16f, Hide: 0b1100), slope, 0, 0, 8, 14.3f, 8, 0, 0, 0).Turn8(turn));
            }
            // Naht über der Strebe: ein Streifen Tuch, der die Kanten der Bahnen deckt
            l.Add(Moved(new(7.35f, 14.24f, 8.5f, 8.65f, 14.66f, 8 + 25.2f, cloth, Dv: 0.02f, Zoom: 0.5f), 18.6f, 0, 0, 8, 14.3f, 8, 0, 0, 0).Turn8(turn + 22.5f));
            float rim = 23.4f * MathF.Cos(slope * MathF.PI / 180), drop = 14.3f - 23.4f * MathF.Sin(slope * MathF.PI / 180);
            float edge = rim * 0.4142f;
            l.Add(new(8 - edge, drop - 1.9f, 8 + rim - 0.35f, 8 + edge, drop + 0.15f, 8 + rim - 0.1f, cloth, RotY: turn, Ox: 8, Oz: 8, Dv: (drop + 0.1f) / 16 - 0.13f)); // Volant mit Band
            // Strebe von der Hülse bis unter das Tuch
            l.Add(Moved(new(7.75f, 4.4f, 8, 8.25f, 4.9f, 22, wood, Grain: 2), -14, 0, 0, 8, 4.6f, 8, 0, 0, 0).Turn8(turn + 22.5f));
        }
        SteamRound(l, 1, 4, 5.4f, 8, 8, 1.3f, brass); // Hülse
        return l;
    }

    /// <summary>Zusätzlich um die senkrechte Achse durch die Blockmitte gedreht.</summary>
    private static ModelBox Turn8(this ModelBox b, float turn) => Moved(b, 0, turn, 0, 8, 8, 8);

    /// <summary>Kugelgrill auf drei Beinen: Kessel, Rost, Ablage aus Holz, der Deckel hängt an der Seite; brennend glüht die Kohle unter dem Rost.</summary>
    private static List<ModelBox> GrillShape(bool lit)
    {
        int black = Gd(Garden.TileBlack), alu = Gd(Garden.TileAlu), wood = GdWood(0), coal = Ck(lit ? Clutter.TileEmber : Clutter.TileAsh);
        var l = new List<ModelBox>();
        Disc8(l, 3.6f, 5.4f, 6.3f, black);
        Ring8(l, 5.2f, 1.7f, 6.1f, 7.6f, black);
        Ring8(l, 6.2f, 1.3f, 7.4f, 10.2f, black);
        Ring8(l, 6.45f, 0.5f, 10, 10.7f, alu);
        Disc8(l, 5, 7.2f, 8.5f, coal);
        for (int k = 0; k < 9; k++) // Kohlestücke
        {
            float a = k * 2.4f, r = 1 + k % 4 * 1.05f, x = 8 + MathF.Cos(a) * r, z = 8 + MathF.Sin(a) * r;
            l.Add(new(x - 0.8f, 8.3f, z - 0.7f, x + 0.8f, 9.1f + k % 3 * 0.15f, z + 0.7f, k % 3 == 0 && lit ? Ck(Clutter.TileAsh) : coal, RotY: k * 40, Ox: x, Oz: z, Du: k * 0.2f));
        }
        for (int k = 0; k < 9; k++) // Rost
        {
            float x = 2.9f + k * 1.27f, half = MathF.Sqrt(System.Math.Max(0, 5.4f * 5.4f - (x - 8) * (x - 8)));
            l.Add(new(x - 0.14f, 9.9f, 8 - half, x + 0.14f, 10.2f, 8 + half, alu));
        }
        l.Add(new(2.7f, 9.75f, 7.8f, 13.3f, 9.95f, 8.2f, alu));
        for (int k = 0; k < 3; k++) // Beine
        {
            float turn = 60 + k * 120;
            l.Add(Moved(new(7.6f, 0.2f, 11, 8.4f, 7.4f, 11.8f, alu), -14, 0, 0, 8, 7, 11.4f, 0, 0, 0).Turn8(turn));
        }
        Disc8(l, 3.1f, 2.4f, 3.05f, alu); // Ascheteller; unter einem halben Pixel flimmert eine Scheibe
        l.Add(new(14.3f, 9.6f, 5, 16.4f, 10.2f, 11, wood, Grain: 2)); // Ablage rechts
        l.Add(new(13.6f, 9.2f, 5.8f, 15.8f, 9.6f, 6.4f, alu)); l.Add(new(13.6f, 9.2f, 9.6f, 15.8f, 9.6f, 10.2f, alu));
        for (int k = 0; k < 3; k++) l.Add(new(15 + k * 0.01f, 5.6f, 5.8f + k * 1.8f, 15.3f, 9.6f, 6.1f + k * 1.8f, alu)); // Zange, Gabel, Bürste
        l.Add(new(14.9f, 5, 5.5f, 15.4f, 5.9f, 6.4f, alu)); l.Add(new(14.8f, 4.6f, 9.1f, 15.5f, 5.8f, 10, wood));
        // Deckel, links angelehnt
        var lid = new List<ModelBox>();
        Ring8(lid, 5.6f, 0.7f, 0, 1.8f, black);
        Disc8(lid, 5, 1.8f, 2.9f, black);
        Disc8(lid, 3.2f, 2.9f, 3.6f, black);
        lid.Add(new(6.6f, 3.6f, 7.6f, 9.4f, 4.5f, 8.4f, wood));
        Place(l, lid.Select(b => Moved(b, 0, 0, 78, 8, 0, 8)), -4.6f, 7.4f, 0, 1);
        return l;
    }

    /// <summary>Briefkasten auf einem Pfosten: gewölbter Blechkasten mit Klappe, Schlitz und Schild, an der Seite das Fähnchen, das bei Post hochklappt.</summary>
    private static List<ModelBox> MailboxShape(int color, bool mail)
    {
        int enamel = Gd(Garden.TileEnamel + color), wood = GdWood(0), black = Gd(Garden.TileBlack), brass = Ck(Clutter.TileBrass), flag = Gd(Garden.TileEnamel + (color == 1 ? 0 : 1));
        var l = new List<ModelBox>
        {
            new(6.9f, 0, 6.3f, 9.1f, 7.4f, 8.5f, wood, Grain: 1), new(6.3f, 0, 5.7f, 9.7f, 0.8f, 9.1f, black), new(5.2f, 6.8f, 3, 10.8f, 7.6f, 12.8f, wood, Grain: 2),
            new(4.4f, 7.6f, 2, 11.6f, 10.2f, 13.4f, enamel),       // Kasten
            new(4.2f, 7.5f, 13.2f, 11.8f, 10.2f, 13.8f, enamel, Du: 0.4f), // Klappe
            new(4.3f, 7.5f, 1.4f, 11.7f, 10.2f, 2.1f, enamel, Du: 0.7f),   // Rückwand mit Falz
            new(7.6f, 13.7f, 12.7f, 8.4f, 14.1f, 13.7f, brass),            // Scharnier der Klappe
            new(5.6f, 11.2f, 13.8f, 10.4f, 11.8f, 13.86f, black),    // Schlitz
            new(5.3f, 11.8f, 12.95f, 10.7f, 12.3f, 14.4f, enamel, Du: 0.4f), // Regenleiste darüber
            new(7.5f, 9.8f, 13.8f, 8.5f, 10.7f, 14.3f, brass),       // Knauf
            new(5.2f, 7.8f, 13.8f, 10.8f, 9.4f, 13.92f, brass),       // Namensschild
        };
        // die Wölbung: Bleche im Halbkreis, vorn und hinten steht der Falz über
        void Vault(float r, float z0, float z1, float du, byte hide = 0)
        {
            float half = 0.268f * r;
            for (int k = 0; k < 6; k++) // jedes Blech ein Haar kürzer als das daneben, von der Mitte nach außen, sonst flimmern die Enden
            {
                float back = (k < 3 ? 5 - 2 * k : 2 * k - 6) * 0.08f;
                l.Add(new(8 - half, 10.2f, z0 + back, 8 + half, 10.2f + r, z1 - back, enamel, RotZ: k * 30 - 75, Ox: 8, Oy: 10.2f, Du: du, Hide: hide));
            }
        }
        Vault(3.6f, 2.05f, 13.3f, 0, 0b1100); // beide Enden stecken im Falz
        Vault(3.8f, 12.3f, 13.75f, 0.4f);
        Vault(3.7f, 1, 2.75f, 0.7f); // unter einem halben Pixel flimmert der Falz
        // Fähnchen an der rechten Seite, um seinen Bolzen drehbar
        l.Add(new(11.6f, 9.2f, 10, 12.1f, 10, 10.8f, brass));
        if (mail)
        {
            l.Add(new(12.1f, 9.4f, 10.1f, 12.4f, 14.6f, 10.7f, flag));
            l.Add(new(12.1f, 12.8f, 7.6f, 12.4f, 14.8f, 10.2f, flag));
            l.Add(new(6, 11.38f, 13.2f, 10, 11.5f, 15.7f, Gd(Garden.TileLetter), RotX: 12, Oy: 11.45f, Oz: 13.8f, Zoom: 4)); // ein Brief schaut heraus
        }
        else
        {
            l.Add(new(12.1f, 9.3f, 5.6f, 12.4f, 9.9f, 10.7f, flag));
            l.Add(new(12.1f, 9.3f, 5.4f, 12.4f, 11.9f, 7.4f, flag));
        }
        return l;
    }

    // ---------------- Gegenstände ----------------

    private static void SackForm(List<ModelBox> l)
    {
        int sack = Gd(Garden.TileSack), cord = Ck(Clutter.TileRope), pale = Ck(Clutter.TilePaper);
        l.Add(new(3.6f, 0.4f, 5.2f, 12.4f, 11.4f, 10.8f, sack));
        l.Add(new(3, 1.4f, 5.7f, 13, 10.4f, 10.3f, sack));
        l.Add(new(4.2f, 1.6f, 4.7f, 11.8f, 10.2f, 11.3f, sack));
        l.Add(new(4.4f, 11.4f, 6.6f, 11.6f, 12.9f, 9.4f, sack, Dv: 0.4f)); // Falz
        l.Add(new(4.2f, 12.2f, 6.4f, 11.8f, 12.6f, 9.6f, cord, Grain: 0));
        l.Add(new(6.4f, 12.9f, 7.4f, 9.6f, 13.2f, 8.6f, pale));
    }

    private static void GardenHeap(List<ModelBox> l, int tile)
    {
        int dish = BlockRegistry.TilePlanks;
        Disc8(l, 5.6f, 2.2f, 2.9f, dish);
        Ring8(l, 6, 0.8f, 2.6f, 5, dish);
        Disc8(l, 5.2f, 3, 5.4f, tile);
        Disc8(l, 3.9f, 5.4f, 6.5f, tile);
        Disc8(l, 2.4f, 6.5f, 7.4f, tile);
        l.Add(new(7.2f, 7.4f, 7.2f, 8.8f, 7.9f, 8.8f, tile));
    }

    private static void Lumps(List<ModelBox> l, int tile)
    {
        foreach (var (x, y, z, r, turn) in ((float, float, float, float, float)[])[(5.4f, 2.4f, 6.4f, 2.4f, 20), (10.4f, 2.6f, 7, 2.6f, 50), (7.8f, 2.2f, 10.6f, 2.2f, 75), (8, 6.2f, 7.8f, 2.4f, 33), (4.4f, 1.4f, 10.4f, 1.3f, 10), (12, 1.3f, 11, 1.2f, 60)])
        {
            l.Add(new(x - r, y - r, z - r * 0.8f, x + r, y + r * 0.8f, z + r * 0.8f, tile, RotY: turn, RotX: turn * 0.4f, Ox: x, Oy: y, Oz: z, Du: x / 16));
            l.Add(new(x - r * 0.8f, y - r * 0.85f, z - r, x + r * 0.85f, y + r * 0.9f, z + r, tile, RotY: turn + 30, RotZ: 18, Ox: x, Oy: y, Oz: z, Du: z / 16));
        }
    }

    /// <summary>Ein Topf Straßenfarbe mit Pinsel.</summary>
    private static void PaintPot(List<ModelBox> l, int unused, bool white)
    {
        int tin = Gd(Garden.TileAlu), paint = Gd(white ? Garden.TileFinish + 1 : Garden.TileEnamel), wood = Ck(Clutter.TileOak), bristle = Ck(Clutter.TileFur), wire = Ck(Clutter.TileIron);
        Ring8(l, 4.6f, 0.6f, 1, 9.4f, tin);
        Ring8(l, 4.75f, 0.4f, 3.2f, 6.8f, paint); // farbiger Streifen
        Ring8(l, 4.9f, 0.8f, 9, 9.8f, tin);
        Disc8(l, 4.2f, 1.2f, 8.6f, paint);
        l.Add(new(8.2f, 3, 11.9f, 9.4f, 8.8f, 12.7f, paint, Dv: 0.3f)); // ein Läufer an der Seite
        foreach (float x in (float[])[3, 12.6f]) l.Add(new(x, 8.6f, 7.7f, x + 0.4f, 13.2f, 8.3f, wire));
        l.Add(new(3, 13, 7.7f, 13, 13.4f, 8.3f, wire));
        l.Add(new(7.2f, 7.8f, 6.4f, 9.2f, 11, 7.4f, bristle, RotZ: -24, Ox: 8, Oy: 8, Oz: 7));
        l.Add(new(7, 11, 6.2f, 9.4f, 12.2f, 7.6f, wire, RotZ: -24, Ox: 8, Oy: 8, Oz: 7));
        l.Add(new(7.6f, 12.2f, 6.5f, 8.8f, 16.6f, 7.3f, wood, RotZ: -24, Ox: 8, Oy: 8, Oz: 7, Grain: 1));
    }

    /// <summary>Jungpflanze im Tontopf an einem Stab.</summary>
    private static void SeedlingPot(List<ModelBox> l, int climber)
    {
        int pot = Ck(Clutter.TileTerra), soil = DT(Decor.TileSoil), stick = Ck(Clutter.TilePale), leaf = ClimberTile(climber);
        l.Add(new(5.4f, 0, 5.4f, 10.6f, 4.4f, 10.6f, pot));
        l.Add(new(5.7f, 0.01f, 5.7f, 10.3f, 4.39f, 10.3f, pot, RotY: 45, Ox: 8, Oz: 8));
        l.Add(new(4.9f, 4.4f, 4.9f, 11.1f, 5.8f, 11.1f, pot));
        l.Add(new(5.5f, 5.4f, 5.5f, 10.5f, 5.9f, 10.5f, soil));
        l.Add(new(7.75f, 5.6f, 7.75f, 8.25f, 15.6f, 8.25f, stick, Grain: 1));
        for (int k = 0; k < 4; k++) l.Add(new(5.8f + k * 0.35f, 6 + k * 2.2f, 5.8f + k * 0.35f, 10.2f - k * 0.35f, 8.2f + k * 2.2f, 10.2f - k * 0.35f, leaf, RotY: k * 34, Ox: 8, Oz: 8, Du: k * 0.27f, Dv: k * 0.19f));
        for (int k = 0; k < 3; k++) l.Add(Bloom(climber, k, 8 + (k - 1) * 1.7f, 8.6f + k * 2, 10.6f - k * 0.3f, climber is 2 or 4 ? 3.4f : climber == 0 ? 2 : 3, (k - 1) * 24));
    }

    // ---------------- Inhalt ----------------

    /// <summary>Oberkante des Rosts.</summary>
    private const float GrillTop = 10.2f;

    /// <summary>Was auf dem Grill liegt, wie hoch das Wasser in Tonne und Brunnen steht.</summary>
    internal static List<ModelBox> GardenShown(ushort block, IReadOnlyList<ItemStack> items)
    {
        var l = new List<ModelBox>();
        if (GardenIds.IsGrill(block))
        {
            for (int i = 0; i < GardenRules.GrillPlaces && i < items.Count; i++)
            {
                if (items[i].IsEmpty) continue;
                var (x, z) = GardenRules.GrillPlace(i);
                if (ItemForm(items[i].Id) is { Count: > 0 }) Lay(l, items[i].Id, x, GrillTop, z, 4.6f, 2.8f, i * 37); // liegt da wie in der Hand
                else Place(l, Piece(items[i].Id), x, GrillTop, z, 0.62f);
            }
            return WreckQuarter(l, GardenIds.Facing(block));
        }
        if (block == GardenIds.RainBarrel && items.Count > 0 && items[0].Count > 0)
        {
            float top = 1.6f + 12.2f * System.Math.Min(1, items[0].Count / (float)GardenRules.BarrelLiters);
            Pool8(l, top is > 4.1f and < 10.9f ? 5.95f : 5.35f, 1.6f, top, Icebox.Tile(Icebox.TileWater)); // im Bauch der Tonne reicht das Wasser weiter
        }
        return l;
    }
}
