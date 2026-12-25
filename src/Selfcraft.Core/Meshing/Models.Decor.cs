using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Bauen und Einrichten, Gruppe „Schmuck“ (<see cref="Decor"/>): Maße in Pixeln ab der Blockecke, Hängendes gebaut mit der Wand im Norden.</summary>
public static partial class Models
{
    private static int DT(int k) => Decor.Tile(k);

    /// <summary>Form eines Blocks der Gruppe; null nimmt den Notbehelf.</summary>
    private static IReadOnlyList<ModelBox>? DecorBlock(ushort id) => Decor.IsPicture(id)
        ? Swing(Modern.FacingOf(id), PictureShape(Decor.MotifOf(id), 1, Modern.IsOn(id) ? -16 : 0))
        : id switch { Decor.FlowerPot => PotShape(DT(Decor.TilePot), DT(Decor.TilePotPlain)), Decor.FlowerBowl => BowlShape(DT(Decor.TileBowl), DT(Decor.TileBowlPlain)),
            _ when Modern.ItemOf(id) == Decor.Antlers => TurnFront(Modern.FacingOf(id), MountedAntlers()),
            _ when Modern.ItemOf(id) == Decor.Wreath => TurnFront(Modern.FacingOf(id), WreathShape()),
            _ => null };

    /// <summary>Form eines Blocks, der sich nach seinen Nachbarn richtet (<see cref="Decor.Mask"/>).</summary>
    private static IReadOnlyList<ModelBox> DecorForm(ushort id, int mask) =>
        id == Decor.Planter ? TubForm(mask) : Decor.IsHanging(id) ? Swing(Modern.FacingOf(id), HangingShape(Decor.HangingDye(id), mask, 0)) : Decor.IsWoven(id) ? WovenRug(id, mask) : id == Decor.FurRug ? FurForm(mask) : MatForm(id, mask);

    /// <summary>Form in der Hand, am Boden und im Fach, wenn sie anders ist als der Block.</summary>
    private static IReadOnlyList<ModelBox>? DecorItem(ushort id) => id switch
    {
        _ when Decor.IsRug(id) => RugRoll(id),
        _ when Decor.IsWidePicture(id) => PictureShape(Decor.MotifOf(id), 0.52f, 0),
        _ when Decor.IsHanging(id) => HangingShape(Decor.HangingDye(id), 0, 7),
        Decor.Planter => TubForm(0),
        ItemIds.Antler => AntlerShape(5.5f),
        ItemIds.RawFlowerPot => PotShape(BlockRegistry.TileClay, BlockRegistry.TileClay),
        ItemIds.RawFlowerBowl => BowlShape(BlockRegistry.TileClay, BlockRegistry.TileClay),
        _ => null,
    };

    // ---------------- Bilder ----------------

    /// <summary>So groß ist ein Texel der Leinwand (Pixel): Bilder sind gut doppelt so fein wie andere Flächen.</summary>
    private const float Dot = 11f / Paintings.Width;

    /// <summary>
    /// Bild an der Nordwand: die Leinwand in Stücken, wie sie auf den Kacheln liegt, darum ein Rahmen aus vier Leisten mit einer schmaleren
    /// innen und Klötzchen in den Ecken. Die breiten sind zwei Blöcke lang; <paramref name="shift"/> schiebt die Hälfte zurecht, was außerhalb
    /// des Blocks läge, fällt weg. <paramref name="size"/> verkleinert für die Hand.
    /// </summary>
    private static List<ModelBox> PictureShape(int motif, float size, float shift)
    {
        bool wide = motif >= Decor.PictureCount, whole = size < 1 || !wide;
        int wood = DT(Decor.TileFrame), column = Paintings.Column(motif), last = column + Paintings.WidthOf(motif);
        float w = Paintings.WidthOf(motif) * Dot * size, h = Paintings.Height * Dot * size;
        float x0 = (wide && size == 1 ? 16 : 8) - w / 2 + shift, x1 = x0 + w, y0 = 8.3f - h / 2, y1 = y0 + h, back = size < 1 ? 7 : 0;
        float Z(float z) => back + z * size;
        var list = new List<ModelBox>();
        // eine Leiste oder ein Stück Leinwand; was über den Block ragt, zeichnet die andere Hälfte
        void Add(ModelBox b)
        {
            if (!whole) b = b with { X0 = System.Math.Max(b.X0, 0), X1 = System.Math.Min(b.X1, 16) };
            if (b.X1 - b.X0 > 0.01f) list.Add(b);
        }
        const float zoom = 16 / (TextureAtlas.TileSize * Dot);
        for (int c = column; c < last;)
        {
            int next = System.Math.Min(last, (c / TextureAtlas.TileSize + 1) * TextureAtlas.TileSize);
            float left = x0 + (c - column) * Dot * size, z = zoom / size;
            Add(new(left, y0, Z(0.2f), x0 + (next - column) * Dot * size, y1, Z(0.75f), DT(Decor.TilePictures + c / TextureAtlas.TileSize), Hide: 0b110111,
                Du: (c % TextureAtlas.TileSize) / (float)TextureAtlas.TileSize - left / 16 * z, Dv: -(1 - y1 / 16) * z, Zoom: z));
            c = next;
        }
        Add(new(x0, y0, Z(0), x1, y1, Z(0.2f), wood, Hide: 0b111011, Dv: 0.4f)); // hinten ein Brett: In der Hand und am Boden sieht man auch den Rücken
        float a = 0.45f * size, b = 1.45f * size; // innere und ganze Breite des Rahmens
        foreach (float y in (float[])[y0 - b, y1 + a]) Add(new(x0 - b, y, Z(0), x1 + b, y + b - a, Z(1.45f), wood, Dv: y / 16));
        foreach (float x in (float[])[x0 - b, x1 + a]) Add(new(x, y0 - a, Z(0), x + b - a, y1 + a, Z(1.45f), wood, Grain: 1, Dv: x / 16));
        foreach (float y in (float[])[y0 - a, y1]) Add(new(x0 - a, y, Z(0), x1 + a, y + a, Z(1.1f), wood, Dv: 0.25f));
        foreach (float x in (float[])[x0 - a, x1]) Add(new(x, y0, Z(0), x + a, y1, Z(1.1f), wood, Grain: 1, Dv: 0.25f));
        float corner = 1.3f * size;
        foreach (float y in (float[])[y0 - b - 0.12f * size, y1 + b + 0.12f * size - corner])
        foreach (float x in (float[])[x0 - b - 0.12f * size, x1 + b + 0.12f * size - corner])
            Add(new(x, y, Z(0), x + corner, y + corner, Z(1.8f), wood, Dv: 0.5f));
        return list;
    }

    // ---------------- Wandbehänge ----------------

    /// <summary>
    /// Behang an der Nordwand: oben die Stange mit Schlaufen, an freien Enden ein Knauf; freie Seiten sind gesäumt, unten hängen Quasten.
    /// <paramref name="back"/> rückt ihn für die Hand von der Wand ab.
    /// </summary>
    private static List<ModelBox> HangingShape(Dye dye, int mask, float back)
    {
        int cloth = DT(Decor.TileHanging + (int)dye), wood = DT(Decor.TileFrame);
        bool Has(int bit) => (mask & bit) != 0;
        bool up = Has(Decor.HangUp), down = Has(Decor.HangDown), left = Has(Decor.HangLeft), right = Has(Decor.HangRight);
        float x0 = left ? 0 : 1.35f, x1 = right ? 16 : 14.65f, y0 = down ? 0 : 3.6f, y1 = up ? 16 : 14.8f;
        const float hem = 0.7f;
        var l = new List<ModelBox>
        {
            new(left ? 0 : x0 + hem, down ? 0 : y0 + hem, back + 0.75f, right ? 16 : x1 - hem, y1, back + 1.15f, cloth, Hide: (up ? 1 : 0) | (down ? 2 : 0) | 48),
        };
        // Saum, Schlaufen und Fäden in der dunklen Farbe
        void Dark(float ax, float ay, float az, float bx, float by, float bz) =>
            l.Add(Plain(new(ax, ay, back + az, bx, by, back + bz, DT(Decor.TileRugEdge + (int)dye / 2)), 0.1f, 0.3f, 0.76f + (int)dye % 2 * 0.125f));
        if (!left) Dark(x0, down ? 0 : y0 + hem, 0.62f, x0 + hem, y1, 1.28f);
        if (!right) Dark(x1 - hem, down ? 0 : y0 + hem, 0.62f, x1, y1, 1.28f);
        if (!down)
        {
            Dark(x0, y0, 0.55f, x1, y0 + hem, 1.35f);
            for (int i = 0; i < 5; i++) // Quasten: ein heller Knoten, darunter die Fäden
            {
                float x = 1.6f + i * 3.2f, y = i % 2 * 0.12f;
                l.Add(Plain(new(x - 0.45f, 2.8f, back + 0.5f, x + 0.45f, y0, back + 1.4f, DT(Decor.TileTrim)), 0.4f, 0.03f, 0.03f));
                Dark(x - 0.56f, 0.8f + y, 0.42f, x + 0.56f, 2.8f, 1.48f);
            }
        }
        if (up) return l;
        bool rodLeft = Has(Decor.RodLeft), rodRight = Has(Decor.RodRight);
        l.Add(new(rodLeft ? 0 : 1, 14.35f, back + 0.45f, rodRight ? 16 : 15, 15.45f, back + 1.55f, wood, Du: (int)dye * 0.17f, Dv: 0.3f));
        if (!rodLeft) l.Add(new(0.1f, 14, back + 0.1f, 1, 15.8f, back + 1.9f, wood, Dv: 0.55f));
        if (!rodRight) l.Add(new(15, 14, back + 0.1f, 15.9f, 15.8f, back + 1.9f, wood, Dv: 0.75f));
        for (int i = 0; i < 3; i++) Dark(8 + (i - 1) * 5.333f - 0.85f, 13.9f, 0.2f, 8 + (i - 1) * 5.333f + 0.85f, 15.7f, 1.8f); // Schlaufen um die Stange
        return l;
    }

    /// <summary>
    /// Für kleine Teile, die nur eine Farbe haben sollen: Alle sechs Seiten zeigen dasselbe Stückchen der Kachel, <paramref name="size"/> groß
    /// ab (<paramref name="u"/>, <paramref name="v"/>). Der Quader liegt dafür im Block.
    /// </summary>
    private static ModelBox Plain(ModelBox b, float size, float u, float v) => b with { Zoom = size, Du = u, Dv = v };

    // ---------------- Geweih und Kranz ----------------

    /// <summary>
    /// Zwei Stangen eines Hirschgeweihs, wie sie aus dem Stirnknochen wachsen: nach außen, dann nach oben und an der Spitze wieder zueinander,
    /// vorn daran die Enden. <paramref name="z"/>: Tiefe des Stirnknochens.
    /// </summary>
    private static List<ModelBox> AntlerShape(float z)
    {
        int horn = DT(Decor.TileAntler);
        var l = new List<ModelBox>
        {
            Plain(new(6.5f, 5.8f, z, 9.5f, 7.5f, z + 1.3f, horn), 0.35f, 0.1f, 0.02f), Plain(new(7, 4.7f, z, 9, 5.8f, z + 1.05f, horn), 0.35f, 0.4f, 0.04f),
        };
        for (int side = -1; side <= 1; side += 2)
        {
            // ein Stück der Stange von einem Punkt aus, um den Winkel nach außen geneigt
            (float X, float Y, float Z) Grow((float X, float Y, float Z) from, float lean, float length, float thick, float forward)
            {
                float t = thick / 2, x = 8 + side * from.X;
                l.Add(new(x - t, from.Y - t * 0.6f, from.Z - t, x + t, from.Y + length, from.Z + t, horn, RotZ: -side * lean, Ox: x, Oy: from.Y, Oz: from.Z, Du: (l.Count * 5 % 8) / 8f));
                float a = lean * System.MathF.PI / 180;
                return (from.X + System.MathF.Sin(a) * length, from.Y + System.MathF.Cos(a) * length, from.Z + forward);
            }
            (float, float, float) root = (1.2f, 7, z + 0.9f);
            l.Add(new(8 + side * 1.35f - 0.8f, 6.7f, z + 0.1f, 8 + side * 1.35f + 0.8f, 7.7f, z + 1.7f, horn, Dv: 0.25f)); // Rose
            var a1 = Grow(root, 58, 3, 1.15f, 0.35f);
            var a2 = Grow(a1, 38, 2.6f, 1.05f, 0.35f);
            var a3 = Grow(a2, 8, 2.5f, 0.92f, 0.1f);
            Grow(a3, -24, 2.7f, 0.75f, 0);
            Grow((root.Item1 + 0.7f, 7.5f, z + 1.2f), 6, 2.6f, 0.66f, 0); // Augsprosse
            Grow(a1, -4, 2.9f, 0.66f, 0);
            Grow(a2, -34, 2.6f, 0.62f, 0);
            Grow(a3, 26, 1.9f, 0.6f, 0);
        }
        return l;
    }

    /// <summary>Das Geweih auf einem Brett in Form eines Schilds.</summary>
    private static List<ModelBox> MountedAntlers()
    {
        int wood = DT(Decor.TileFrame), light = DT(Decor.TileTub);
        return
        [
            new(4.6f, 4.6f, 0, 11.4f, 9.6f, 0.9f, wood, Grain: 1), new(5.4f, 3.1f, 0, 10.6f, 4.7f, 0.86f, wood, Grain: 1, Du: 0.2f),
            new(6.6f, 2.1f, 0, 9.4f, 3.2f, 0.82f, wood, Grain: 1, Du: 0.4f), new(5.3f, 9.5f, 0, 10.7f, 10.3f, 0.86f, wood, Grain: 1, Du: 0.6f),
            new(5.4f, 5, 0.8f, 10.6f, 9.2f, 1.25f, light, Grain: 1), new(6.2f, 3.6f, 0.8f, 9.8f, 5.1f, 1.21f, light, Grain: 1, Du: 0.3f),
            .. AntlerShape(1.2f),
        ];
    }

    /// <summary>Kranz: Bündel aus Stroh im Kreis, die Halme stehen etwas über; Bast hält sie, unten stecken Blätter und Beeren.</summary>
    private static List<ModelBox> WreathShape()
    {
        int straw = DT(Decor.TileStraw), trim = DT(Decor.TileTrim);
        var l = new List<ModelBox>();
        void Around(float turn, float along, float r0, float r1, float z0, float z1, int tile, float du, float dv, float tilt = 0) =>
            l.Add(new(8 - along, 8 + r0, z0, 8 + along, 8 + r1, z1, tile, RotZ: turn + tilt, Ox: 8, Oy: 8, Oz: 8, Du: du, Dv: dv));
        for (int i = 0; i < 12; i++)
        {
            Around(i * 30, 1.75f, 4, 6.1f, 0.2f, 2.1f + i % 2 * 0.12f, straw, i * 0.21f, i * 0.13f);
            Around(i * 30 + 15, 1.5f, 3.6f, 6.5f, 0.12f, 1.7f + i % 3 * 0.08f, straw, i * 0.33f, i * 0.27f, i % 2 * 3);
        }
        int from = l.Count;
        for (int i = 0; i < 6; i++) Around(i * 60 + 38, 0.32f, 3.5f, 6.65f, 0.05f, 2.42f, trim, 0.55f, 0.55f);
        foreach (var (x, y, turn, up) in ((float, float, float, float)[])[(4.9f, 3.5f, 32, 0.2f), (5.5f, 4.7f, 2, 0), (6.6f, 2.5f, 62, 0.4f)]) // Blätter beiderseits der Beeren
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = 8 + side * (8 - x), z = 2.1f + up;
                l.Add(new(cx - 1.5f, y - 0.42f, z, cx + 1.5f, y + 0.42f, z + 0.5f, trim, RotZ: side * turn, Ox: cx, Oy: y, Oz: z, Du: 0.05f, Dv: 0.55f));
                l.Add(new(cx - 1, y - 0.68f, z + 0.1f, cx + 1, y + 0.68f, z + 0.4f, trim, RotZ: side * turn, Ox: cx, Oy: y, Oz: z, Du: 0.05f, Dv: 0.55f));
            }
        foreach (var (turn, r) in ((float, float)[])[(180, 5.9f), (171, 4.9f), (190, 4.8f), (165, 6.1f), (195, 6)]) Around(turn, 0.55f, r - 0.55f, r + 0.55f, 2.2f, 3.2f + r % 0.3f, trim, 0.55f, 0.05f);
        for (int i = from; i < l.Count; i++) l[i] = l[i] with { Zoom = 0.4f };
        return l;
    }

    // ---------------- Töpfe und Pflanzen ----------------

    /// <summary>Achteckige Scheibe um die Blockmitte: vier gedrehte Balken, jeder eine Spur niedriger als der vorige.</summary>
    private static void OctoDisc(List<ModelBox> l, float r, float y0, float y1, int tile, int top = -1)
    {
        for (int k = 0; k < 4; k++) l.Add(new(8 - r * 0.4142f, y0, 8 - r, 8 + r * 0.4142f, y1 - k * 0.02f, 8 + r, tile, RotY: k * 45, Ox: 8, Oz: 8, TopTile: top));
    }

    /// <summary>
    /// Achteckiger Ring, außen <paramref name="r"/> weit und <paramref name="thick"/> dick: außen auf jeder Seite dasselbe Stück der bemalten
    /// Kachel, innen ein Futter aus blankem Ton. Ringe übereinander stecken ein Stück ineinander, damit nirgends ein Spalt klafft.
    /// </summary>
    private static void OctoRing(List<ModelBox> l, float r, float thick, float y0, float y1, int tile, int plain)
    {
        float mid = r - thick * 0.5f;
        for (int k = 0; k < 8; k++)
        {
            float down = (k & 1) * 0.09f; // Nachbarn sind verschieden hoch: Wo sie sich an den Ecken überdecken, flimmert nichts
            l.Add(new(8 - r * 0.4142f, y0 + down, 8 + mid, 8 + r * 0.4142f, y1 - down, 8 + r, tile, RotY: k * 45, Ox: 8, Oz: 8, TopTile: plain));
            l.Add(new(8 - mid * 0.4142f, y0 + 0.18f + down, 8 + r - thick, 8 + mid * 0.4142f, y1 - 0.18f - down, 8 + mid, plain, RotY: k * 45, Ox: 8, Oz: 8));
        }
    }

    /// <summary>Blumentopf: nach oben weiter, mit breitem Rand; innen hohl.</summary>
    private static List<ModelBox> PotShape(int clay, int plain)
    {
        var l = new List<ModelBox>();
        OctoDisc(l, 2.5f, 0, 0.7f, clay, plain);
        OctoDisc(l, 2.9f, 0.6f, 2.2f, clay, plain);
        OctoRing(l, 3.3f, 0.9f, 1.8f, 4.3f, clay, plain);
        OctoRing(l, 3.65f, 0.9f, 3.8f, 5.9f, clay, plain);
        OctoRing(l, 4.1f, 1.2f, 5.45f, 7, clay, plain);
        return l;
    }

    /// <summary>Blumenschale: breit und flach.</summary>
    private static List<ModelBox> BowlShape(int clay, int plain)
    {
        var l = new List<ModelBox>();
        OctoDisc(l, 3.8f, 0, 0.7f, clay, plain);
        OctoDisc(l, 4.8f, 0.6f, 1.9f, clay, plain);
        OctoRing(l, 5.5f, 1.0f, 1.6f, 4.1f, clay, plain);
        OctoRing(l, 5.95f, 1.2f, 3.65f, 5, clay, plain);
        return l;
    }

    /// <summary>
    /// Pflanzkübel: Bretter an den freien Seiten, darauf eine Leiste, Pfosten an den freien Ecken und dort, wo zwei Ränder nach innen
    /// aufeinandertreffen. Die Erde läuft in den nächsten Kübel weiter.
    /// </summary>
    private static List<ModelBox> TubForm(int mask)
    {
        int wood = DT(Decor.TileTub), end = BlockRegistry.TileLogTop, soil = DT(Decor.TileSoil);
        var l = new List<ModelBox>();
        bool west = Runs(mask, -1, 0), east = Runs(mask, 1, 0), north = Runs(mask, 0, -1), south = Runs(mask, 0, 1);
        float x0 = west ? 0 : 1.6f, x1 = east ? 16 : 14.4f, z0 = north ? 0 : 1.6f, z1 = south ? 16 : 14.4f;
        l.Add(new(x0, 0.8f, z0, x1, 8, z1, soil, Hide: (north ? 4 : 0) | (south ? 8 : 0) | (west ? 16 : 0) | (east ? 32 : 0)));
        // drei Bretter übereinander, dazwischen dunkle Fugen; das mittlere steht etwas zurück
        for (int i = 0; i < 3; i++)
        {
            float a = 0.8f + i * 2.75f, b = a + 2.6f, back = i == 1 ? 0.95f : 0.8f, dv = i * 0.29f, du = i * 0.4f;
            if (!north) l.Add(new(x0, a, back, x1, b, 1.6f, wood, Du: du, Dv: dv));
            if (!south) l.Add(new(x0, a, 14.4f, x1, b, 16 - back, wood, Du: du + 0.3f, Dv: dv + 0.1f));
            if (!west) l.Add(new(back, a, z0, 1.6f, b, z1, wood, Du: du + 0.6f, Dv: dv + 0.2f));
            if (!east) l.Add(new(14.4f, a, z0, 16 - back, b, z1, wood, Du: du + 0.1f, Dv: dv + 0.3f));
        }
        // Leiste obenauf
        if (!north) l.Add(new(x0, 9, 0.4f, x1, 9.8f, 2.2f, wood, Dv: 0.05f));
        if (!south) l.Add(new(x0, 9, 13.8f, x1, 9.8f, 15.6f, wood, Dv: 0.55f));
        if (!west) l.Add(new(0.4f, 9, z0, 2.2f, 9.78f, z1, wood, Grain: 2, Dv: 0.3f));
        if (!east) l.Add(new(13.8f, 9, z0, 15.6f, 9.78f, z1, wood, Grain: 2, Dv: 0.8f));
        foreach (int sx in (int[])[-1, 1])
        foreach (int sz in (int[])[-1, 1])
        {
            bool runX = Runs(mask, sx, 0), runZ = Runs(mask, 0, sz);
            if (runX != runZ || runX && Runs(mask, sx, sz)) continue;
            float inner = runX ? 0 : 0.3f, size = runX ? 2.2f : 2.4f; // nach innen steht der Pfosten genau in der Ecke
            float px = sx < 0 ? inner : 16 - inner - size, pz = sz < 0 ? inner : 16 - inner - size;
            l.Add(new(px, 0, pz, px + size, 10, pz + size, wood, Grain: 1, Dv: 0.4f + sx * 0.1f, TopTile: end));
        }
        return l;
    }

    /// <summary>Ein Topf für ein Viertel des Bodens oder der Brenngrube, null für alles andere.</summary>
    private static List<ModelBox>? PotPiece(ushort id)
    {
        bool pot = id is ItemIds.RawFlowerPot or Decor.FlowerPot;
        if (!pot && id is not (ItemIds.RawFlowerBowl or Decor.FlowerBowl)) return null;
        var list = new List<ModelBox>();
        float s = pot ? 0.8f : 0.58f;
        Place(list, DecorItem(id) ?? DecorBlock(id)!, -8 * s, 0, -8 * s, s);
        return list;
    }

    /// <summary>Was in Topf, Schale oder Kübel steht: Erde und die Pflanzen, mehrere locker verteilt.</summary>
    private static void PotContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var plants = items.Where(i => !i.IsEmpty).Select(i => i.Id).ToList();
        if (plants.Count == 0) return;
        int soil = DT(Decor.TileSoil);
        float ground = block switch { Decor.FlowerPot => 6.2f, Decor.FlowerBowl => 4.3f, _ => 8 };
        if (block == Decor.FlowerPot) OctoDisc(list, 3.1f, 4, ground, soil);
        else if (block == Decor.FlowerBowl) OctoDisc(list, 5, 2, ground, soil);
        bool alone = plants.Count == 1, tub = block == Decor.Planter;
        float wide = alone ? tub ? 13 : 10 : tub ? 8 : 6.6f, high = tub ? alone ? 13 : 11 : alone ? 9.6f : 7.6f, apart = tub ? 1.3f : 1;
        ReadOnlySpan<(float X, float Z)> spots = alone ? [(0, 0)] : plants.Count == 2 ? [(-2.6f, -1.1f), (2.6f, 1.1f)] : [(-2.7f, 1.5f), (2.8f, 1.1f), (0.1f, -2.6f)];
        for (int i = 0; i < plants.Count; i++)
            if (PlantShape(plants[i]) is { } shape) Stand(list, shape, 8 + spots[i].X * apart, ground, 8 + spots[i].Z * apart, wide * Spread(plants[i]), high);
    }

    /// <summary>Wedel hängen über den Rand, Pilze und Kugelkaktus bleiben darin.</summary>
    private static float Spread(ushort plant) => plant is BlockIds.Fern or BlockIds.BigLeaf or BlockIds.Bromeliad ? 1.3f : plant == BlockIds.BarrelCactus || BlockIds.IsMushroom(plant) ? 0.74f : 1;

    /// <summary>Die Pflanze, wie sie im Topf steht: die Form aus der Hand (der Setzling ohne sein Stück Rasen) oder die aus der Wildnis.</summary>
    private static IReadOnlyList<ModelBox>? PlantShape(ushort item) => item switch
    {
        ItemIds.OakSeed => PfSapling()[1..],
        _ when TreeSeeds.KindOf(item) is { } kind => TsSapling(kind)[1..],
        BlockIds.Fern => PfFern(),
        BlockIds.BigLeaf => PfBigLeafPlant(),
        BlockIds.Bromeliad => PfBromeliad(),
        >= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds => PfFlower(item - BlockIds.Flower0),
        _ when BlockIds.IsMushroom(item) => PfMushroom(item != BlockIds.Mushroom0),
        _ => Wild(item, 0),
    };

    /// <summary>
    /// Stellt eine Form mit der Mitte auf (x, y, z), höchstens so breit und so hoch. Die Kacheln wandern mit: Blätter mit durchsichtigem Rand
    /// sehen verkleinert genauso aus wie groß.
    /// </summary>
    private static void Stand(List<ModelBox> into, IReadOnlyList<ModelBox> parts, float x, float y, float z, float wide, float high)
    {
        var (x0, y0, z0, x1, y1, z1) = Bounds(parts);
        float w = 16 * System.MathF.Max(x1 - x0, z1 - z0), s = System.MathF.Min(1.15f, System.MathF.Min(wide / w, high / (16 * (y1 - y0))));
        var moved = new List<ModelBox>();
        Place(moved, parts, x - (x0 + x1) * 8 * s, y - 0.2f - y0 * 16 * s, z - (z0 + z1) * 8 * s, s);
        for (int i = 0; i < parts.Count; i++)
        {
            ModelBox was = parts[i], now = moved[i] with { Zoom = parts[i].Zoom / s, Du = 0, Dv = 0 };
            float dx = was.X1 - was.X0, dy = was.Y1 - was.Y0, dz = was.Z1 - was.Z0;
            int face = dy <= dx && dy <= dz ? 1 : dx <= dz ? 0 : 2; // die breite Seite des Blatts
            var (u, v) = FaceUv(was, face, was.X0, was.Y0, was.Z0);
            var (nu, nv) = FaceUv(now, face, now.X0, now.Y0, now.Z0);
            into.Add(now with { Du = u - nu, Dv = v - nv });
        }
    }

    // ---------------- Teppiche ----------------

    /// <summary>Nur die Oberseite zeichnen (Bits von <see cref="ModelBox.Hide"/>): Fransen und Haarspitzen haben keine Kanten.</summary>
    private const int TopOnly = 0b111110;

    /// <summary>Geht der Teppich auf der Seite (sx, sz) weiter? Eine der beiden Zahlen ist 0, oder beide ±1 für die Ecke.</summary>
    private static bool Runs(int mask, int sx, int sz) => (mask & (sx, sz) switch
    {
        (1, 0) => 1, (-1, 0) => 2, (0, 1) => 16, (0, -1) => 32,
        (1, 1) => Decor.EastSouth, (-1, 1) => Decor.WestSouth, (1, -1) => Decor.EastNorth, _ => Decor.WestNorth,
    }) != 0;

    /// <summary>
    /// Gewebter Teppich: in der Mitte das Feld, an jedem freien Rand die Bordüre, an freien Ecken ein Eckstück (auch dort, wo zwei Ränder nach
    /// innen aufeinandertreffen) und an den beiden Enden Fransen.
    /// </summary>
    private static List<ModelBox> WovenRug(ushort id, int mask)
    {
        const float border = 4, fringe = 1.5f;
        var dye = Decor.DyeOf(id);
        bool ends = (id - Decor.Rug0) % 2 == 0; // Fransen im Norden und Süden, sonst im Westen und Osten
        int field = DT(Decor.TileRug + (int)dye), edge = DT(Decor.TileRugEdge + (int)dye / 2), tassels = DT(Decor.TileFringe);
        float strip = (int)dye % 2 * 0.25f; // Reihe der Bordüre in der Kachel, ebenso Spalte der Ecke
        var list = new List<ModelBox>();

        // Grenzen je Achse: außen, Ende der Bordüre, Anfang der gegenüberliegenden, außen
        float[] Cuts(int axis)
        {
            bool hairy = ends == (axis == 1);
            bool low = axis == 0 ? Runs(mask, -1, 0) : Runs(mask, 0, -1), high = axis == 0 ? Runs(mask, 1, 0) : Runs(mask, 0, 1);
            float a = low || !hairy ? 0 : fringe, b = high || !hairy ? 16 : 16 - fringe;
            return [a, a + border, b - border, b];
        }
        float[] xs = Cuts(0), zs = Cuts(1);
        if ((mask & 0b110011) == 0b110011 && Runs(mask, 1, 1) && Runs(mask, -1, 1) && Runs(mask, 1, -1) && Runs(mask, -1, -1))
            return [new(0, 0, 0, 16, 1, 16, field, Hide: TopOnly)];
        // der Körper in der dunklen Farbe; darauf liegen die Muster und haben selbst keine Kanten
        list.Add(new(xs[0], 0, zs[0], xs[3], 0.92f, zs[3], edge, Hide: 0b000001 | (Runs(mask, 0, -1) ? 4 : 0) | (Runs(mask, 0, 1) ? 8 : 0) | (Runs(mask, -1, 0) ? 16 : 0) | (Runs(mask, 1, 0) ? 32 : 0),
            Dv: (int)dye % 2 == 0 ? -0.125f : 0));
        for (int iz = 0; iz < 3; iz++)
        for (int ix = 0; ix < 3; ix++)
        {
            int sx = ix - 1, sz = iz - 1;
            bool runX = sx == 0 || Runs(mask, sx, 0), runZ = sz == 0 || Runs(mask, 0, sz);
            float x0 = xs[ix], x1 = xs[ix + 1], z0 = zs[iz], z1 = zs[iz + 1];
            var box = new ModelBox(x0, 0.92f, z0, x1, 1, z1, field, Hide: TopOnly);
            if (sx != 0 && sz != 0 && (!runX && !runZ || runX && runZ && !Runs(mask, sx, sz)))
                box = box with { Tile = edge, Du = strip - x0 / 16, Dv = 0.5f - z0 / 16 }; // Eckstück
            else if (!runZ)
                box = box with { Tile = edge, Dv = strip - z0 / 16 };
            else if (!runX)
                box = box with { Tile = edge, Grain = 2, Dv = strip - x0 / 16 };
            list.Add(box);
        }
        foreach (int side in (int[])[-1, 1])
        {
            if (ends ? Runs(mask, 0, side) : Runs(mask, side, 0)) continue;
            float a = side < 0 ? 0 : 16 - fringe, b = a + fringe;
            list.Add(ends ? new(0, 0, a, 16, 0.55f, b, tassels, Hide: TopOnly) : new(a, 0, 0, b, 0.55f, 16, tassels, Hide: TopOnly, Grain: 2));
        }
        return list;
    }

    /// <summary>Schilf- und Strohmatte: das Schilf hat an den Enden ungleich lange Halme, das Stroh ringsum einen geflochtenen Wulst.</summary>
    private static List<ModelBox> MatForm(ushort id, int mask)
    {
        bool west = Runs(mask, -1, 0), east = Runs(mask, 1, 0), north = Runs(mask, 0, -1), south = Runs(mask, 0, 1);
        var list = new List<ModelBox>();
        if (id == Decor.ReedMat)
        {
            int reed = DT(Decor.TileReed);
            float a = west ? 0 : 2, b = east ? 16 : 14;
            list.Add(new(a, 0, 0, b, 0.9f, 16, reed));
            for (int i = 0; i < 8; i++) // je Halm ein Ende
            {
                float left = 1.6f * (float)Hashing.Unit(791, i, 0, 1), right = 1.6f * (float)Hashing.Unit(791, i, 1, 1), high = 0.7f + 0.3f * (i % 2);
                if (!west) list.Add(new(left, 0, i * 2 + 0.1f, 2, high, i * 2 + 1.9f, reed));
                if (!east) list.Add(new(14, 0, i * 2 + 0.1f, 16 - right, high, i * 2 + 1.9f, reed));
            }
            return list;
        }
        int straw = DT(Decor.TileStraw);
        const float rim = 1.6f;
        float x0 = west ? 0 : rim, x1 = east ? 16 : 16 - rim, z0 = north ? 0 : rim, z1 = south ? 16 : 16 - rim;
        list.Add(new(x0, 0, z0, x1, 0.9f, z1, straw));
        if (!north) list.Add(new(0, 0, 0, 16, 1.25f, rim, straw, Dv: 0.06f));
        if (!south) list.Add(new(0, 0, 16 - rim, 16, 1.25f, 16, straw, Dv: 0.04f));
        if (!west) list.Add(new(0, 0, z0, rim, 1.25f, z1, straw, Du: 0.06f));
        if (!east) list.Add(new(16 - rim, 0, z0, 16, 1.25f, z1, straw, Du: 0.04f));
        return list;
    }

    /// <summary>Fell: allein eine ganze Haut mit Beinen, Nacken und Schwanz; neben anderen Fellen ein Stück eines großen, mit Zotteln am Außenrand.</summary>
    private static List<ModelBox> FurForm(int mask)
    {
        int fur = DT(Decor.TileFur), tips = DT(Decor.TileFurEdge);
        bool west = Runs(mask, -1, 0), east = Runs(mask, 1, 0), north = Runs(mask, 0, -1), south = Runs(mask, 0, 1), alone = (mask & 0b110011) == 0;
        float x0 = west ? 0 : 3, x1 = east ? 16 : 13, z0 = north ? 0 : 2.5f, z1 = south ? 16 : 13.5f;
        var list = new List<ModelBox> { new(x0, 0, z0, x1, 1, z1, fur) };
        // Schultern und Keulen stehen über die Seiten hinaus
        if (!west)
        {
            list.Add(new(1.9f, 0, 3.6f, 3, 0.9f, 7, fur));
            list.Add(new(2.2f, 0, 9.2f, 3, 0.9f, 12.6f, fur));
        }
        if (!east)
        {
            list.Add(new(13, 0, 3.6f, 14.1f, 0.9f, 7, fur));
            list.Add(new(13, 0, 9.2f, 13.8f, 0.9f, 12.6f, fur));
        }
        // Haarspitzen an jedem freien Rand; Reihe 0 der Kachel liegt außen
        if (!north) list.Add(new(x0, 0, z0 - 1.6f, x1, 0.5f, z0 + 2, tips, Hide: TopOnly, Dv: (1.6f - z0) / 16));
        if (!south) list.Add(new(16 - x1, 0, 16 - z1 - 1.6f, 16 - x0, 0.5f, 16 - z1 + 2, tips, RotY: 180, Ox: 8, Oz: 8, Hide: TopOnly, Dv: (1.6f - (16 - z1)) / 16));
        if (!west) list.Add(new(0.6f, 0, z0, 5, 0.45f, z1, tips, Hide: TopOnly, Grain: 2, Dv: -0.6f / 16));
        if (!east) list.Add(new(0.6f, 0, 16 - z1, 5, 0.45f, 16 - z0, tips, RotY: 180, Ox: 8, Oz: 8, Hide: TopOnly, Grain: 2, Dv: -0.6f / 16));
        foreach (int sx in (int[])[-1, 1])
        foreach (int sz in (int[])[-1, 1]) // Beine an den freien Ecken, schräg nach außen
        {
            if (Runs(mask, sx, 0) || Runs(mask, 0, sz)) continue;
            float cx = 8 + sx * 4.6f, cz = 8 + sz * 5.2f;
            list.Add(new(cx - 1.2f, 0, cz - 0.6f, cx + 1.2f, 0.8f, cz + 3.6f, fur, RotY: sz > 0 ? sx * 48 : 180 - sx * 48, Ox: cx, Oz: cz));
        }
        if (alone)
        {
            list.Add(new(6.2f, 0, 0.9f, 9.8f, 0.85f, 2.5f, fur));                 // Nacken
            list.Add(new(6.9f, 0, 0.1f, 9.1f, 0.7f, 0.9f, fur));
            list.Add(new(7.3f, 0, 13.5f, 8.7f, 0.7f, 15.8f, fur, RotY: 9, Ox: 8, Oz: 13.5f)); // Schwanz
        }
        return list;
    }

    /// <summary>In der Hand und im Fach: zusammengerollt, ein Stück liegt noch offen davor und zeigt den Rand.</summary>
    private static List<ModelBox> RugRoll(ushort id)
    {
        bool woven = Decor.IsWoven(id);
        int side = Modern.Tile(ModernGroup.Decor, Modern.KindAt(id)!.Tile), back = woven ? DT(Decor.TileFringe) : id == Decor.FurRug ? DT(Decor.TileFurEdge) : side;
        var list = new List<ModelBox>();
        const float y = 8.2f, z = 5.6f, r = 2.9f; // Mitte und Halbmesser der Rolle, längs X
        float flat = r * 0.4142f;
        for (int i = 0; i < 4; i++) // Achteck aus vier gedrehten Balken, außen das Muster
            list.Add(new(1 + i * 0.03f, y - r, z - flat, 15 - i * 0.03f, y + r, z + flat, side, RotX: i * 45, Oy: y, Oz: z, Dv: i * 0.25f));
        for (int i = 0; i < 2; i++) // die Wicklung an den Enden: hell die Rückseite, dunkel der Kern
        {
            list.Add(new(0.9f + i * 0.04f, y - 1.9f, z - 1.9f, 15.1f - i * 0.04f, y + 1.9f, z + 1.9f, back, RotX: i * 45, Oy: y, Oz: z, Dv: 0.3f));
            list.Add(new(0.78f + i * 0.04f, y - 1.05f, z - 1.05f, 15.22f - i * 0.04f, y + 1.05f, z + 1.05f, side, RotX: i * 45, Oy: y, Oz: z));
        }
        float floor = y - r;
        if (woven)
        {
            var dye = Decor.DyeOf(id);
            int edge = DT(Decor.TileRugEdge + (int)dye / 2);
            float strip = (int)dye % 2 * 0.25f;
            list.Add(new(1, floor, z, 15, floor + 0.8f, 10.4f, side));
            list.Add(new(1, floor, 10.4f, 15, floor + 0.8f, 14.4f, edge, Dv: strip - 10.4f / 16));
            list.Add(new(1, floor, 14.4f, 15, floor + 0.4f, 15.9f, back, Hide: 0b111100, Dv: 0.1f / 16));
        }
        else
        {
            list.Add(new(1, floor, z, 15, floor + 0.8f, 13.6f, side));
            if (id == Decor.FurRug) list.Add(new(1, floor, 0.8f, 15, floor + 0.5f, 5, back, RotY: 180, Ox: 8, Oz: 8, Hide: 0b111100, Dv: -0.8f / 16));
        }
        return list;
    }
}
