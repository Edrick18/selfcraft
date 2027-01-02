using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Gruppe „Glas und Gold“ (<see cref="Glazing"/>): in der Welt und als Gegenstand in der Hand. Glasflächen zeigen nur nach vorn und
/// hinten: Was an ein weiteres Glas stößt, wird nicht gezeichnet (<see cref="ModelBox.Hide"/>), sonst sähe man durch die Scheibe hindurch
/// lauter Trennwände. Nur dort, wo das Glas aufhört, sitzt ein heller Rand oder ein Rahmen.
/// </summary>
public static partial class Models
{
    /// <summary>Rand des blanken Glases, Rahmen, Sprossen (Pixel).</summary>
    private const float GlassRim = 0.8f, WindowBar = 0.5f;

    private static int GT(int k) => Glazing.Tile(k);

    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks. Was sich nach seinen Nachbarn richtet, steht hier für sich allein.</summary>
    private static IReadOnlyList<ModelBox>? GlazingBlock(ushort id) =>
        Glazing.IsCasement(id) ? CasementForm(Glazing.Facing(id), Glazing.IsOpen(id))
        : Glazing.IsVent(id) ? VentForm(Glazing.Facing(id), Glazing.IsOpenVent(id))
        : Glazing.IsGlazed(id) ? GlassForm(id, Glazing.Mask(id, (_, _, _) => BlockIds.Air)) : null;

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? GlazingItem(ushort id) => id switch
    {
        ItemIds.Glass => Separate(GlassSheets()),
        ItemIds.GoldIngot => Separate(MfFit(MfIngot(GT(Glazing.TileGold), GT(Glazing.TileGoldEdge)), 11.5f)),
        ItemIds.GlassBatch => Separate(BatchHeap()),
        ItemIds.RawPaneMold or ItemIds.PaneMold => Separate(WareInHand(id)!),
        ItemIds.GoldOre => Separate(GoldChunk()),
        _ => null,
    };

    /// <summary>Glas nach seinen Nachbarn (<see cref="Glazing.Mask"/>).</summary>
    private static List<ModelBox> GlassForm(ushort id, int mask)
    {
        if (id == Glazing.Block) return GlassCube(mask, GT(Glazing.TileGlass), GT(Glazing.TileRim));
        if (Content.GlazeIds.IsGlass(id)) return GlazeCube(id, mask); // farbiges Quarzglas (Models.Glaze.cs)
        if (Glazing.IsPane(id)) return PaneForm(mask);
        if (Content.EpochWindows.Is(id)) return WindowForm(id, mask); // Fenster je Epoche (Models.Windows.cs)
        if (LeadedGlass.Is(id)) return LeadedForm(id, mask);
        if (Glazing.IsLattice(id)) return LatticeForm(Glazing.AxisOf(id), mask);
        return Glazing.IsSkylight(id) ? SkylightForm(Glazing.IsHigh(id), mask) : SlopeForm(Glazing.Facing(id), mask);
    }

    /// <summary>Geht auf dieser Seite dasselbe Glas weiter?</summary>
    private static bool Joins(int mask, int dir) => (mask >> Glazing.JoinShift + dir & 1) != 0;

    /// <summary>Seiten (ein Bit je <see cref="PowerNet.Dirs"/>) in <see cref="ModelBox.Hide"/> übersetzen.</summary>
    private static int Hidden(int dirs)
    {
        ReadOnlySpan<int> face = [5, 4, 0, 1, 3, 2]; // Reihenfolge in Faces: +Y −Y −Z +Z −X +X
        int hide = 0;
        for (int s = 0; s < 6; s++)
            if ((dirs >> s & 1) != 0) hide |= 1 << face[s];
        return hide;
    }

    private const int SidesX = 0b11, SidesY = 0b1100, SidesZ = 0b110000;

    /// <summary>Nach Norden gebaute Teile um die Blockmitte in eine andere Richtung drehen.</summary>
    private static List<ModelBox> Swing(int facing, List<ModelBox> parts) =>
        (facing & 3) == 0 ? parts : [.. parts.Select(p => p with { RotY = -90 * (facing & 3), Ox = 8, Oy = 8, Oz = 8 })];

    // ---------------- Blankes Glas ----------------

    /// <summary>Voller Glasblock: nur die freien Seiten, und an den Kanten, an denen das Glas aufhört, ein heller Rand.</summary>
    private static List<ModelBox> GlassCube(int mask, int glass, int rim)
    {
        int covered = mask & 63;
        var list = new List<ModelBox> { new(0, 0, 0, 16, 16, 16, glass, Hide: Hidden(covered)) };
        for (int a = 0; a < 4; a++)
        for (int b = (a / 2 + 1) * 2; b < 6; b++)
        {
            if (Joins(mask, a) || Joins(mask, b)) continue;
            // Kante zwischen den Seiten a und b, entlang der dritten Achse
            Span<float> lo = [0, 0, 0], hi = [16, 16, 16];
            foreach (int s in (int[])[a, b])
                if (s % 2 == 0) lo[s / 2] = 16 - GlassRim;
                else hi[s / 2] = GlassRim;
            int along = 3 - a / 2 - b / 2;
            list.Add(new(lo[0], lo[1], lo[2], hi[0], hi[1], hi[2], rim, Hide: Hidden(covered | 0b11 << along * 2)));
        }
        return list;
    }

    /// <summary>Dünne Scheibe: je Richtung ein Arm, zusammen eine Fläche, eine Ecke oder ein Kreuz.</summary>
    private static List<ModelBox> PaneForm(int mask)
    {
        var list = new List<ModelBox>();
        int glass = GT(Glazing.TileGlass), rim = GT(Glazing.TileRim);
        float low = Joins(mask, 3) ? 0 : GlassRim;
        const float g0 = 7.55f, g1 = 8.45f, r0 = 7.35f, r1 = 8.65f; // das Glas und sein etwas dickerer Rand
        void Arm(bool alongX, float from, float to)
        {
            ModelBox Box(float a0, float y0, float t0, float a1, float y1, float t1, int tile, int hide) =>
                alongX ? new(a0, y0, t0, a1, y1, t1, tile, Hide: Hidden(hide)) : new(t0, y0, a0, t1, y1, a1, tile, Hide: Hidden(hide));
            float high = Joins(mask, 2) || (mask & (alongX ? Glazing.GableOverX : Glazing.GableOverZ)) != 0 ? 16 : 16 - GlassRim;
            int ends = alongX ? SidesX : SidesZ, first = alongX ? 1 : 5, last = alongX ? 0 : 4;
            list.Add(Box(from, 0, g0, to, 16, g1, glass, ends | SidesY));
            if (low > 0) list.Add(Box(from, 0, r0, to, GlassRim, r1, rim, ends));
            if (high < 16) list.Add(Box(from, 16 - GlassRim, r0, to, 16, r1, rim, ends));
            if (from == 0 && !Joins(mask, first)) list.Add(Box(0, low, r0, GlassRim, high, r1, rim, SidesY));
            if (to == 16 && !Joins(mask, last)) list.Add(Box(16 - GlassRim, low, r0, 16, high, r1, rim, SidesY));
        }
        bool east = (mask & 1) != 0, west = (mask & 2) != 0, south = (mask & 16) != 0, north = (mask & 32) != 0, x = east || west;
        if (x) Arm(true, west ? 0 : g0, east ? 16 : g1);
        if (south && north && !x) Arm(false, 0, 16);
        else
        {
            if (north) Arm(false, 0, x ? g0 : g1);
            if (south) Arm(false, x ? g1 : g0, 16);
        }
        return list;
    }

    /// <summary>
    /// Bleiglasfenster: das Rautenglas, darum ein schmaler Holzrahmen nur am Rand der ganzen Fensterfläche, unten eine Sohlbank. Die Bleiruten
    /// laufen über die Fugen der Blöcke hinweg weiter.
    /// </summary>
    private static List<ModelBox> LeadedForm(ushort id, int mask)
    {
        int axis = LeadedGlass.AxisOf(id), wood = BuildBlocks.PlanksTile(LeadedGlass.WoodOf(id)), lead = BuildBlocks.Tile(BuildBlocks.TileLead);
        bool right = Joins(mask, axis == 0 ? 0 : 4), left = Joins(mask, axis == 0 ? 1 : 5), up = Joins(mask, 2), down = Joins(mask, 3);
        const float frame = 1.4f;
        float x0 = left ? 0 : frame, x1 = right ? 16 : 16 - frame, y0 = down ? 0 : frame, y1 = up ? 16 : 16 - frame;
        var list = new List<ModelBox> { new(x0, y0, 7.6f, x1, y1, 8.4f, lead, Hide: Hidden(SidesX | SidesY)) };
        if (!left) list.Add(new(0, 0, 6.6f, frame, 16, 9.4f, wood, Grain: 1));
        if (!right) list.Add(new(16 - frame, 0, 6.6f, 16, 16, 9.4f, wood, Grain: 1));
        if (!up) list.Add(new(x0, 16 - frame, 6.6f, x1, 16, 9.4f, wood, Grain: 0));
        if (!down)
        {
            list.Add(new(x0, 0, 6.6f, x1, frame, 9.4f, wood, Grain: 0));
            list.Add(new(0, 0, 5.6f, 16, 0.9f, 10.4f, wood, Grain: 0));
        }
        return Swing(axis, list);
    }

    // ---------------- Fenster ----------------

    /// <summary>
    /// Sprossenfenster: Holzrahmen nur am Rand der ganzen Fensterfläche, dazwischen Sprossen im Abstand eines halben Blocks. Unten eine
    /// Fensterbank, die auf beiden Seiten vorsteht.
    /// </summary>
    private static List<ModelBox> LatticeForm(int axis, int mask)
    {
        bool right = Joins(mask, axis == 0 ? 0 : 4), left = Joins(mask, axis == 0 ? 1 : 5), up = Joins(mask, 2), down = Joins(mask, 3);
        int post = GT(Glazing.TileFrame), rail = GT(Glazing.TileFrameLong), end = GT(Glazing.TileFrameEnd);
        float x0 = left ? WindowBar : Glazing.FrameWidth, x1 = 16 - (right ? WindowBar : Glazing.FrameWidth);
        float y0 = down ? WindowBar : Glazing.FrameWidth, y1 = 16 - (up ? WindowBar : Glazing.FrameWidth);
        static (float, float) Deep(bool joined) => joined ? (7.2f, 8.8f) : (6.5f, 9.5f);
        var list = new List<ModelBox> { new(x0, y0, 7.75f, x1, y1, 8.25f, GT(Glazing.TileGlass), Hide: Hidden(SidesX | SidesY)) };
        var (a, b) = Deep(left);
        list.Add(new(0, 0, a, x0, 16, b, post, end));
        (a, b) = Deep(right);
        list.Add(new(x1, 0, a, 16, 16, b, post, end));
        (a, b) = Deep(up);
        list.Add(new(x0, y1, a, x1, 16, b, rail, end));
        (a, b) = Deep(down);
        list.Add(new(x0, 0, a, x1, y0, b, rail, end));
        list.Add(new(7.5f, y0, 7.2f, 8.5f, y1, 8.8f, post, end));
        list.Add(new(x0, 7.5f, 7.3f, x1, 8.5f, 8.7f, rail, end));
        if (!down) list.Add(new(0, 0, 5.2f, 16, 1.1f, 10.8f, rail, end));
        return Swing(axis, list);
    }

    /// <summary>
    /// Flügelfenster, gebaut mit Blick nach Norden: fester Rahmen mit Fensterbank, darin zwei Flügel an eisernen Bändern, in der Mitte der
    /// Griff. Offen stehen die Flügel links und rechts nach Norden.
    /// </summary>
    private static IReadOnlyList<ModelBox> CasementForm(int facing, bool open)
    {
        int post = GT(Glazing.TileFrame), rail = GT(Glazing.TileFrameLong), end = GT(Glazing.TileFrameEnd), iron = GT(Glazing.TileHinge), brass = GT(Glazing.TileBrass),
            glass = GT(Glazing.TileGlass);
        const float w = 1.5f, bottom = 1.6f, top = 14.4f, leaf = 6.4f, stile = 1.2f; // Rahmen, Höhe und Breite eines Flügels, sein Holz
        var list = new List<ModelBox>
        {
            new(0, 0, 6.5f, w, 16, 9.5f, post, end), new(16 - w, 0, 6.5f, 16, 16, 9.5f, post, end),
            new(w, 16 - w, 6.5f, 16 - w, 16, 9.5f, rail, end), new(w, 0, 6.5f, 16 - w, w, 9.5f, rail, end),
            new(0, 0, 5.2f, 16, 1.1f, 10.8f, rail, end),
        };
        foreach (bool right in (bool[])[false, true])
        {
            // Teile des Flügels: Abstand von der Angel (u), Höhe, Tiefe von vorn nach hinten (t: 0 = Außenseite, zur Aufschlagrichtung)
            void Part(float u0, float y0, float t0, float u1, float y1, float t1, int tile, int ends, int hide = 0)
            {
                float a0, a1, z0, z1;
                if (!open) (a0, a1, z0, z1) = (w + 0.1f + u0, w + 0.1f + u1, 7.2f + t0, 7.2f + t1);
                else (a0, a1, z0, z1) = (0.4f + t0, 0.4f + t1, 7.1f - u1, 7.1f - u0);
                if (right) (a0, a1) = (16 - a1, 16 - a0);
                list.Add(new(a0, y0, z0, a1, y1, z1, tile, ends, Hide: hide));
            }
            const float deep = 1.6f;
            Part(0, bottom, 0, stile, top, deep, post, end);
            Part(leaf - stile, bottom, 0, leaf, top, deep, post, end);
            Part(stile, bottom, 0, leaf - stile, bottom + stile, deep, rail, end);
            Part(stile, top - stile, 0, leaf - stile, top, deep, rail, end);
            Part(stile, 7.6f, 0.2f, leaf - stile, 8.4f, deep - 0.2f, rail, end);
            Part(stile, bottom + stile, 0.6f, leaf - stile, top - stile, 1f, glass, -1, Hidden((open ? SidesZ : SidesX) | SidesY));
            foreach (float y in (float[])[3.4f, 11.4f]) Part(-0.3f, y, -0.35f, 1.6f, y + 1.2f, 0.1f, iron, -1); // Bänder
            if (!right) continue;
            // Griff: zu steht er senkrecht, offen waagerecht
            Part(leaf - 0.9f, 7.2f, deep - 0.1f, leaf - 0.2f, 8.8f, deep + 0.4f, brass, -1);
            if (open) Part(leaf - 2.4f, 7.7f, deep + 0.4f, leaf - 0.2f, 8.3f, deep + 0.9f, brass, -1);
            else Part(leaf - 0.85f, 6.2f, deep + 0.4f, leaf - 0.25f, 8.4f, deep + 0.9f, brass, -1);
        }
        return Swing(facing, list);
    }

    /// <summary>Lüftungsklappe: Rahmen und vier Lamellen, zu stehen sie senkrecht und dicht, offen liegen sie waagerecht.</summary>
    private static IReadOnlyList<ModelBox> VentForm(int facing, bool open)
    {
        int post = GT(Glazing.TileFrame), rail = GT(Glazing.TileFrameLong), end = GT(Glazing.TileFrameEnd), iron = GT(Glazing.TileHinge), slat = GT(Glazing.TileBattenLong);
        const float w = 2;
        var list = new List<ModelBox>
        {
            new(0, 0, 6.5f, w, 16, 9.5f, post, end), new(16 - w, 0, 6.5f, 16, 16, 9.5f, post, end),
            new(w, 16 - w, 6.5f, 16 - w, 16, 9.5f, rail, end), new(w, 0, 6.5f, 16 - w, w, 9.5f, rail, end),
        };
        for (int k = 0; k < 4; k++)
        {
            float y = w + 1.5f + k * 3;
            list.Add(open ? new(w, y - 0.4f, 6.2f, 16 - w, y + 0.4f, 9.8f, slat, end) : new(w, y - 1.5f, 7.6f, 16 - w, y + 1.5f, 8.4f, slat, end));
        }
        list.Add(new(13.1f, 6.5f, open ? 9.8f : 8.4f, 13.9f, 9.5f, open ? 10.6f : 9.4f, iron, -1)); // Griff
        return Swing(facing, list);
    }

    // ---------------- Dach ----------------

    /// <summary>Flaches Glasdach: eine Platte zwischen Leisten; wo sie weitergeht, liegt nur eine schmale Sprosse.</summary>
    private static List<ModelBox> SkylightForm(bool top, int mask)
    {
        int wood = GT(Glazing.TileBatten), across = GT(Glazing.TileBattenLong), end = GT(Glazing.TileFrameEnd);
        float y = top ? 16 - Glazing.RoofPlate : 0;
        (float W, float Y0, float Y1) Batten(int dir) => Joins(mask, dir) ? (WindowBar, y + 0.3f, y + 1.7f) : (1.5f, y, y + 2);
        var (e, w, s, n) = (Batten(0), Batten(1), Batten(4), Batten(5));
        return
        [
            new(w.W, y + 0.8f, n.W, 16 - e.W, y + 1.2f, 16 - s.W, GT(Glazing.TileGlass), Hide: Hidden(SidesX | SidesZ)),
            new(0, w.Y0, 0, w.W, w.Y1, 16, wood, end, TopTile: wood), new(16 - e.W, e.Y0, 0, 16, e.Y1, 16, wood, end, TopTile: wood),
            new(w.W, n.Y0, 0, 16 - e.W, n.Y1, n.W, across, end, TopTile: across), new(w.W, s.Y0, 16 - s.W, 16 - e.W, s.Y1, 16, across, end, TopTile: across),
        ];
    }

    /// <summary>
    /// Glasdach-Schräge, gebaut nach Norden ansteigend: die Scheibe unter 45° zwischen zwei Sparren, in der Mitte eine Pfette, an First und
    /// Traufe eine Bohle. Der Giebel (<see cref="Glazing.HasGable"/>) bekommt Schwelle und Pfosten, außer wo eine Scheibe ihn fortsetzt; sein
    /// dreieckiges Glas kommt aus <see cref="EmitGable"/>.
    /// </summary>
    private static List<ModelBox> SlopeForm(int facing, int mask)
    {
        int wood = GT(Glazing.TileBatten), across = GT(Glazing.TileBattenLong), end = GT(Glazing.TileFrameEnd);
        const float half = 11.3137f; // halbe Länge der Schräge
        var (west, east) = SlopeSides(facing);
        float x0 = Joins(mask, west) ? WindowBar : 1.2f, x1 = 16 - (Joins(mask, east) ? WindowBar : 1.2f);
        bool up = (mask & Glazing.SlopeUp) != 0, down = (mask & Glazing.SlopeDown) != 0;
        float z0 = 8 - half + (up ? 0 : 0.9f), z1 = 8 + half - (down ? 0 : 0.9f);
        ModelBox Tilted(float ax, float ay, float az, float bx, float by, float bz, int tile, int hide = 0) =>
            new(ax, ay, az, bx, by, bz, tile, tile == wood ? end : -1, RotX: 45, Ox: 8, Oy: 8, Oz: 8, TopTile: tile, Hide: hide);
        var list = new List<ModelBox>
        {
            Tilted(x0, 7.8f, z0, x1, 8.2f, z1, GT(Glazing.TileGlass), Hidden(SidesX | SidesZ)),
            Tilted(0, 7.2f, z0, x0, 8.8f, z1, wood), Tilted(x1, 7.2f, z0, 16, 8.8f, z1, wood),
            Tilted(x0, 7.35f, 7.5f, x1, 8.65f, 8.5f, across),
        };
        if (!up) list.Add(new(0, 14.4f, 0, 16, 16, 1.6f, across, end, TopTile: across));
        if (!down) list.Add(new(0, 0, 14.4f, 16, 1.6f, 16, across, end, TopTile: across));
        if (Glazing.HasGable((ushort)(Glazing.Slope + facing), mask))
        {
            bool sill = (mask & Glazing.GableBelow) == 0, post = (mask & Glazing.GableBehind) == 0;
            if (sill) list.Add(new(7.5f, 0, post ? 1 : 0, 8.5f, 1, 14.4f, across, end, TopTile: wood));
            if (post) list.Add(new(7.5f, 0, 0, 8.5f, 14.4f, 1, GT(Glazing.TileFrame), end));
        }
        return Swing(facing, list);
    }

    /// <summary>Welche Seiten bei einer Schräge in dieser Richtung links und rechts liegen (<see cref="PowerNet.Dirs"/>).</summary>
    private static (int West, int East) SlopeSides(int facing) => (facing & 3) switch { 0 => (1, 0), 1 => (5, 4), 2 => (0, 1), _ => (4, 5) };

    /// <summary>Das dreieckige Glas im Giebel einer Glasdach-Schräge (Quader können es nicht), von beiden Seiten zu sehen, ohne eigenen Rand.</summary>
    public static void EmitGable(MeshData m, ushort id, int mask, float ox, float oy, float oz, LightAt light)
    {
        if (!Glazing.HasGable(id, mask)) return;
        int facing = Glazing.Facing(id), tile = GT(Glazing.TileGlass);
        var turn = new ModelBox(0, 0, 0, 0, 0, 0, 0, RotY: -90 * facing, Ox: 8, Oy: 8, Oz: 8);
        ReadOnlySpan<(float Y, float Z)> corners = [(0, 0), (0, 16), (16, 0)];
        foreach (float side in (float[])[-1, 1])
        {
            var n = Rotate(turn, side, 0, 0, normal: true);
            int b = m.VertexCount;
            for (int c = 0; c < 4; c++) // vier Ecken wie jede andere Fläche, die letzte doppelt
            {
                var (y, z) = corners[System.Math.Min(c, 2)];
                var r = Rotate(turn, 8 + side * 0.45f, y, z, normal: false); // so dick wie eine Scheibe
                var (sky, block) = light(r.X * Px, r.Y * Px, r.Z * Px, n.X, n.Y, n.Z);
                Vertex(m, ox + r.X * Px, oy + r.Y * Px, oz + r.Z * Px, n, z / 16, 1 - y / 16, tile, Shade(n.X, n.Y, n.Z), sky, block);
            }
            m.Indices.Add(b);
            m.Indices.Add(side < 0 ? b + 2 : b + 1);
            m.Indices.Add(side < 0 ? b + 1 : b + 2);
        }
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Glas als Werkstoff: zwei gegossene Scheiben, die hintere etwas verdreht.</summary>
    private static List<ModelBox> GlassSheets()
    {
        int glass = GT(Glazing.TileGlass), rim = GT(Glazing.TileRim);
        var list = new List<ModelBox>();
        void Sheet(float x0, float y0, float x1, float y1, float z, float turn)
        {
            ModelBox B(float a0, float b0, float c0, float a1, float b1, float c1, int tile) => new(a0, b0, c0, a1, b1, c1, tile, RotZ: turn, Ox: 8, Oy: 8, Oz: 8);
            const float r = 0.9f;
            list.Add(B(x0, y0, z + 0.1f, x1, y1, z + 0.9f, glass));
            list.Add(B(x0, y0, z, x1, y0 + r, z + 1, rim));
            list.Add(B(x0, y1 - r, z, x1, y1, z + 1, rim));
            list.Add(B(x0, y0 + r, z, x0 + r, y1 - r, z + 1, rim));
            list.Add(B(x1 - r, y0 + r, z, x1, y1 - r, z + 1, rim));
        }
        Sheet(3.4f, 2.8f, 12.6f, 13.2f, 6.2f, 13);
        Sheet(2.8f, 2.4f, 12, 12.6f, 8.2f, 0);
        return list;
    }

    /// <summary>Glasgemenge: ein Häufchen aus hellem Sand und grauer Asche.</summary>
    private static List<ModelBox> BatchHeap()
    {
        var list = new List<ModelBox>();
        MfHeap(list, 613, 0, 0, 0, 4.8f, 5, GT(Glazing.TileBatch));
        return MfFit(list, 10);
    }

    /// <summary>Golderzbrocken: ein kantiges Stück Quarz mit goldenen Adern, daneben ein kleiner Splitter.</summary>
    private static List<ModelBox> GoldChunk()
    {
        int tile = GT(Glazing.TileGoldChunk), gold = GT(Glazing.TileGold);
        return
        [
            new(3.6f, 4, 4.6f, 11, 10, 11, tile, RotX: 8, RotY: 24, RotZ: -6, Ox: 7.4f, Oy: 7, Oz: 7.8f),
            new(5, 6, 5.4f, 12, 11.4f, 10.2f, tile, RotX: -14, RotY: -18, RotZ: 16, Ox: 8.4f, Oy: 8.6f, Oz: 7.8f),
            new(6.4f, 9.6f, 6.2f, 9.4f, 11.9f, 9, gold, RotX: 18, RotY: 30, Ox: 7.8f, Oy: 10.6f, Oz: 7.6f),
            new(9.8f, 5.2f, 9, 11.8f, 7, 11.4f, gold, RotY: 38, RotZ: 12, Ox: 10.8f, Oy: 6, Oz: 10.2f),
            new(10.6f, 4, 11, 13.2f, 6, 13.2f, tile, RotY: -32, Ox: 12, Oy: 5, Oz: 12),
        ];
    }
}
