using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Rgb = (double R, double G, double B);
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Content;

/// <summary>Paket Garden: eigene Kacheln (32 × 32). Sie liegen als ein Block am Ende des Atlas (<see cref="BlockRegistry.TileGarden0"/>).</summary>
public sealed partial class GardenPack
{
    /// <summary>Beton glatt, geschalt, frisch (je Farbe), Asphalt, Schalbretter, Zementsack, Rohmehl, Klinkerbruch.</summary>
    public const int TileSmooth = 0, TileBoarded = GardenIds.Hues, TileFresh = 2 * GardenIds.Hues, TileAsphalt = 3 * GardenIds.Hues, TileForm = TileAsphalt + 1, TileSack = TileForm + 1,
        TileMeal = TileSack + 1, TileClinker = TileMeal + 1;

    /// <summary>Gartenholz je Anstrich (längs gemasert), Lamellen der Jalousien, Schirmtuch je Farbe, Lack der Briefkästen, Rinnenblech je Metall.</summary>
    public const int TileFinish = TileClinker + 1, TileSlat = TileFinish + GardenIds.Finishes, TileShade = TileSlat + GardenIds.Blinds, TileEnamel = TileShade + GardenIds.Hues,
        TileSheet = TileEnamel + GardenIds.MailboxColors;

    /// <summary>Laub und Blüten der Kletterpflanzen, Schnittfläche einer Hecke (dichtes Laub je Art), gebürstetes Aluminium, schwarzer Grill-Lack, Brunnenkranz.</summary>
    public const int TileClimber = TileSheet + GardenIds.GutterMetals, TileBloom = TileClimber + GardenIds.Climbers, TileAlu = TileBloom + GardenIds.Climbers, TileBlack = TileAlu + 1,
        TileRim = TileBlack + 1, TileLetter = TileRim + 1, AllTiles = TileLetter + 1;

    public static int Tile(int k) => BlockRegistry.TileGarden0 + k;

    /// <summary>Farbe eines Pixels (32 × 32), wenn die Kachel zu diesem Paket gehört.</summary>
    public static Texel? OwnTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileGarden0;
        if (k < 0 || k >= AllTiles) return null;
        return k switch
        {
            < TileBoarded => Concrete(k, x, y),
            < TileFresh => FormworkConcrete(k - TileBoarded, x, y),
            < TileAsphalt => WetConcrete(k - TileFresh, x, y),
            TileAsphalt => AsphaltAt(x, y),
            TileForm => FormBoard(x, y),
            TileSack => SackAt(x, y),
            TileMeal => Speckled(9970, (196, 184, 160), 0.13, x, y),
            TileClinker => Speckled(9971, (74, 72, 70), 0.34, x, y),
            < TileSlat => FinishAt(k - TileFinish, x, y),
            < TileShade => SlatAt(k - TileSlat, x, y),
            < TileEnamel => ShadeAt(k - TileShade, x, y),
            < TileSheet => Enamel(MailboxRgb[k - TileEnamel], 9930 + k, x, y),
            < TileClimber => SheetAt(k - TileSheet, x, y),
            < TileBloom => ClimberLeaf(k - TileClimber, x, y),
            < TileAlu => BloomAt(k - TileBloom, x, y),
            TileAlu => Brushed((176, 180, 184), 9950, x, y),
            TileBlack => Enamel((44, 44, 48), 9951, x, y),
            TileRim => RimStone(x, y),
            _ => LetterAt(x, y),
        };
    }

    /// <summary>Alle Kacheln des Pakets behalten ihre gemalten Farben.</summary>
    public static bool KeepsColor(int tile) => tile >= BlockRegistry.TileGarden0 && tile < BlockRegistry.TileGarden0 + AllTiles;

    // ---------------- Werkzeug ----------------

    private static byte Byte(double v) => (byte)System.Math.Clamp(v, 0, 255);
    private static Texel Solid(Rgb c, double k) => (Byte(c.R * k), Byte(c.G * k), Byte(c.B * k), 255);
    private static Rgb Mix(Rgb a, Rgb b, double t) => (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    private static double U(int seed, int x, int y, int k = 0) => Hashing.Unit(seed, x, y, k);

    /// <summary>Weiches Rauschen (0–1), das an den Kachelrändern weitergeht; <paramref name="cell"/> teilt 32.</summary>
    private static double Soft(int seed, int x, int y, int cell)
    {
        int n = 32 / cell;
        double fx = (double)x / cell, fy = (double)y / cell;
        int ix = (int)fx, iy = (int)fy;
        double tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        double At(int a, int b) => U(seed, a % n, b % n, 7);
        double top = At(ix, iy) + (At(ix + 1, iy) - At(ix, iy)) * tx, low = At(ix, iy + 1) + (At(ix + 1, iy + 1) - At(ix, iy + 1)) * tx;
        return top + (low - top) * ty;
    }

    /// <summary>Abstand auf der Kachel über den Rand hinweg.</summary>
    private static double Gap(double a, double b)
    {
        double d = System.Math.Abs(a - b) % 32;
        return System.Math.Min(d, 32 - d);
    }

    private static Texel Speckled(int seed, Rgb c, double rough, int x, int y) => Solid(c, 1 + (U(seed, x, y) - 0.5) * rough + (U(seed, x / 2, y / 2, 1) - 0.5) * rough + (Soft(seed, x, y, 8) - 0.5) * rough);

    // ---------------- Beton und Asphalt ----------------

    /// <summary>Glatt abgezogen: wolkig, ein paar Luftporen, kaum Körnung.</summary>
    private static Texel Concrete(int hue, int x, int y)
    {
        double k = 1 + (Soft(9900, x, y, 16) - 0.5) * 0.09 + (Soft(9901, x, y, 8) - 0.5) * 0.06 + (U(9902, x, y) - 0.5) * 0.035;
        double pore = U(9903, x, y);
        if (pore < 0.003) k *= 0.9;
        else if (U(9903, x, (y + 31) % 32) < 0.003) k *= 1.03; // Licht an der Unterkante der Pore
        return Solid(GardenIds.HueRgb(hue), k);
    }

    /// <summary>Sichtbeton: vier Bretter hoch, jedes mit seiner Maserung, die Grate dazwischen hell mit Schatten, versetzte Stöße und Nagelköpfe.</summary>
    private static Texel FormworkConcrete(int hue, int x, int y)
    {
        int board = y / 8, row = y % 8, joint = (board * 13 + 5) % 32;
        double k = 0.965 + U(9905, board, 0) * 0.07 + (Soft(9900, x, y, 16) - 0.5) * 0.07;
        // Maserung des Schalbretts: lange, waagerechte Schlieren, um einen Ast herum gebogen
        int knot = (board * 11 + 9) % 32;
        double bend = System.Math.Max(0, 1 - Gap(x, knot) / 6) * 1.6 * (row < 4 ? -1 : 1);
        int line = (int)(row + bend + 16);
        k *= 1 + (U(9906 + board, line, x / 9) - 0.5) * 0.085 + (U(9907, x, y) - 0.5) * 0.03;
        if (Gap(x, knot) < 1.6 && row is 3 or 4 && Gap(x, knot) < 1.6) k *= 0.94;
        if (row == 0) k *= 1.11; // Grat, wo Zementleim in die Fuge lief
        else if (row == 1) k *= 0.86;
        if (x == joint) k *= 0.84;
        else if (x == (joint + 31) % 32) k *= 1.06;
        if ((x == (joint + 3) % 32 || x == (joint + 28) % 32) && row is 2 or 6 && (x == (joint + 3) % 32 || x == (joint + 28) % 32)) k *= 0.87; // Nagelkopf
        if (U(9908, x, y) < 0.008) k *= 0.8;
        return Solid(GardenIds.HueRgb(hue), k);
    }

    /// <summary>Frisch: dunkler, die Kiesel schimmern durch, wo Wasser steht, glänzt es.</summary>
    private static Texel WetConcrete(int hue, int x, int y)
    {
        double lump = Soft(9910, x, y, 4), k = 0.7 + (lump - 0.5) * 0.24 + (U(9911, x, y) - 0.5) * 0.06, wet = Soft(9912, x, y, 8);
        if (wet > 0.66) k += 0.13 * System.Math.Min(1, (wet - 0.66) * 6);
        return Solid(Mix(GardenIds.HueRgb(hue), (96, 98, 100), 0.22), k);
    }

    /// <summary>Asphalt: dunkle Decke mit feinem Splitt, einzelne helle Körner, leicht glänzend gefahren.</summary>
    private static Texel AsphaltAt(int x, int y)
    {
        Rgb c = (62, 63, 66);
        double k = 1 + (Soft(9915, x, y, 16) - 0.5) * 0.08 + (U(9916, x, y) - 0.5) * 0.2;
        double grit = U(9917, x, y);
        if (grit < 0.016) c = (104, 102, 99);
        else if (grit < 0.07) c = (80, 79, 80);
        else if (grit > 0.93) k *= 0.72;
        return Solid(c, k);
    }

    // ---------------- Holz ----------------

    /// <summary>Schalbretter, waagerecht: rau gesägt, grau vom Zement.</summary>
    private static Texel FormBoard(int x, int y)
    {
        int board = y / 8, row = y % 8;
        double k = 0.94 + U(9920, board, 1) * 0.12 + (U(9921 + board, row, x / 7) - 0.5) * 0.14 + (U(9922, x, y) - 0.5) * 0.05;
        double cement = Soft(9923, x, y, 8);
        if (row == 7) k *= 0.6;
        else if (row == 0) k *= 1.08;
        return Solid(Mix((160, 134, 98), (156, 154, 147), System.Math.Clamp(cement * 1.5 - 0.45, 0, 0.7)), k);
    }

    /// <summary>Gartenholz längs gemasert: geölte Lärche, weißer und grüner Lack, durch den die Maserung noch leicht zu sehen ist.</summary>
    private static Texel FinishAt(int finish, int x, int y)
    {
        Rgb c = finish switch { 0 => (134, 104, 76), 1 => (224, 221, 210), _ => (66, 96, 70) };
        double strength = finish == 0 ? 0.24 : 0.055;
        double wave = System.Math.Sin((x + Soft(9925, x, y, 16) * 10) * System.Math.PI / 16) * 0.8;
        int line = (int)(y + wave + 32);
        double k = 1 + (U(9926 + finish, line % 32, x / 11) - 0.5) * strength + (U(9927, line % 32, 0) - 0.5) * strength + (U(9928, x, y) - 0.5) * strength * 0.3;
        if (finish == 0 && U(9929, line % 32, x / 16) < 0.08) k *= 0.84;
        if (finish > 0 && U(9929, x / 2, y) < 0.006) c = Mix(c, (150, 116, 78), 0.55); // kleine Abplatzer
        return Solid(c, k);
    }

    // ---------------- Jalousie, Schirm, Blech ----------------

    private static readonly Rgb[] SlatRgb = [(166, 130, 90), (86, 62, 48), (186, 190, 194), (232, 230, 222)];

    /// <summary>Eine Lamelle: vier Pixel hoch, oben hell, unten Schatten; Holz mit Maserung, Metall glatt.</summary>
    private static Texel SlatAt(int kind, int x, int y)
    {
        int row = y % 4;
        double k = row switch { 0 => 1.08, 1 => 1.0, 2 => 0.95, _ => 0.86 } * (1 + (U(9935 + kind, x / (kind < 2 ? 6 : 32), y) - 0.5) * (kind < 2 ? 0.16 : 0.03));
        return Solid(SlatRgb[kind], k);
    }

    /// <summary>Schirmtuch: festes Leinen in Bahnen, hell und dunkel gewebt, unten ein weißes Band.</summary>
    private static Texel ShadeAt(int hue, int x, int y)
    {
        Rgb c = hue == 0 ? (222, 204, 164) : Dyes.Rgb((Dye)(hue - 1));
        double weave = (((x ^ y) & 1) == 0 ? 1.02 : 0.965) * (1 + (U(9940, x, y / 4) - 0.5) * 0.05 + (U(9941, x / 4, y) - 0.5) * 0.04);
        if (y >= 28) c = Mix(c, hue is 1 or 0 ? (150, 118, 80) : (238, 232, 216), y is 28 or 31 ? 0.35 : 0.85); // das Band an der Kante
        return Solid(c, weave);
    }

    /// <summary>Gelb, Rot, Grün, Blau.</summary>
    private static readonly Rgb[] MailboxRgb = [(222, 172, 44), (166, 44, 38), (52, 92, 62), (52, 78, 122)];

    private static Texel Enamel(Rgb c, int seed, int x, int y)
    {
        double k = 1 + (Soft(seed, x, y, 16) - 0.5) * 0.08 + (U(seed, x, y) - 0.5) * 0.03;
        double scratch = U(seed, x / 5, y, 3);
        if (scratch < 0.012) k *= 1.14;
        return Solid(c, k);
    }

    private static readonly Rgb[] SheetRgb = [(184, 108, 70), (150, 156, 162), (98, 100, 104)];

    /// <summary>Rinnenblech: Kupfer mit einem Hauch Grünspan, Zinkgrau, dunkles Eisen.</summary>
    private static Texel SheetAt(int metal, int x, int y)
    {
        var c = SheetRgb[metal];
        double stain = Soft(9945 + metal, x, y, 8);
        if (metal == 0 && stain > 0.62) c = Mix(c, (92, 142, 122), System.Math.Min(0.6, (stain - 0.62) * 2.4));
        if (metal == 2 && stain > 0.7) c = Mix(c, (120, 80, 56), System.Math.Min(0.45, (stain - 0.7) * 2));
        return Brushed(c, 9948 + metal, x, y);
    }

    private static Texel Brushed(Rgb c, int seed, int x, int y) => Solid(c, 1 + (U(seed, x / 12, y) - 0.5) * 0.09 + (U(seed, x, y, 1) - 0.5) * 0.03 + (Soft(seed, x, y, 16) - 0.5) * 0.06);

    // ---------------- Kletterpflanzen ----------------

    private readonly record struct Leaf(double X, double Y, double Turn, double Size, double Light);

    /// <summary>Blätter einer Kachel, die hintersten zuerst; gleichmäßig gestreut, über den Rand hinweg.</summary>
    private static Leaf[] Scatter(int seed, int count, double small, double big)
    {
        var list = new Leaf[count];
        for (int i = 0; i < count; i++)
        {
            double x = 0, y = 0, best = -1;
            for (int t = 0; t < 8; t++) // von acht Stellen die mit dem meisten Platz
            {
                double cx = U(seed, i, t, 1) * 32, cy = U(seed, i, t, 2) * 32, near = 99;
                for (int j = 0; j < i; j++) near = System.Math.Min(near, Gap(cx, list[j].X) + Gap(cy, list[j].Y));
                if (near > best) (best, x, y) = (near, cx, cy);
            }
            list[i] = new(x, y, U(seed, i, 0, 3) * System.Math.PI * 2, small + U(seed, i, 0, 4) * (big - small), 0.56 + 0.62 * i / count);
        }
        return list;
    }

    private sealed record ClimberLook(Rgb Green, Rgb Stem, int Leaves, double Small, double Big, System.Func<double, double, double> Edge);

    /// <summary>Umriss eines Blatts: 1 am Rand; u längs (−1 Stiel, 1 Spitze), v quer.</summary>
    private static double Oval(double u, double v) => System.Math.Sqrt(u * u + v * v * System.Math.Max(1.6, 2.6 + u * 1.5));

    /// <summary>Handförmiges Blatt mit <paramref name="lobes"/> Zipfeln.</summary>
    private static double Lobed(double u, double v, int lobes, double deep)
    {
        double r = System.Math.Sqrt(u * u + v * v), a = System.Math.Atan2(v, u);
        return r / (1 - deep + deep * System.Math.Abs(System.Math.Cos(a * lobes / 2)));
    }

    private static readonly ClimberLook[] Looks =
    [
        new((52, 88, 46), (96, 78, 56), 52, 2.3, 3.5, (u, v) => Lobed(u, v, 5, 0.42)),   // Efeu
        new((72, 108, 52), (92, 84, 52), 66, 2.1, 3.2, Oval),                            // Kletterrose
        new((104, 138, 66), (112, 92, 66), 74, 2.3, 3.3, (u, v) => Oval(u, v * 1.5)),    // Blauregen
        new((82, 122, 60), (110, 86, 62), 56, 2.0, 3.0, (u, v) => Oval(u, v * 0.95)),    // Klematis
        new((110, 142, 62), (104, 80, 54), 34, 3.0, 4.4, (u, v) => Lobed(u, v, 5, 0.3)), // Weinrebe
        new((88, 130, 74), (124, 100, 70), 62, 1.9, 2.8, (u, v) => Oval(u, v * 0.85)),   // Geißblatt
    ];

    private static readonly Lazy<Leaf[]>[] Leaves = [.. Looks.Select((l, i) => new Lazy<Leaf[]>(() => Scatter(9955 + i * 3, l.Leaves, l.Small, l.Big)))];

    /// <summary>Laub mit Lücken und Trieben dahinter.</summary>
    private static Texel ClimberLeaf(int k, int x, int y)
    {
        var look = Looks[k];
        Rgb? found = null;
        // Triebe: zwei schräge, leicht geschlängelte Linien
        for (int i = 0; i < 2; i++)
        {
            double line = i * 16 + 6 + 3 * System.Math.Sin((y + i * 9) * System.Math.PI / 16);
            if (Gap(x, line) < 0.9) found = Mix(look.Stem, (30, 24, 18), U(9954, x, y) * 0.3);
        }
        foreach (var leaf in Leaves[k].Value)
        {
            double dx = x + 0.5 - leaf.X, dy = y + 0.5 - leaf.Y;
            dx -= 32 * System.Math.Round(dx / 32);
            dy -= 32 * System.Math.Round(dy / 32);
            double c = System.Math.Cos(leaf.Turn), s = System.Math.Sin(leaf.Turn), u = (dx * c + dy * s) / leaf.Size, v = (dy * c - dx * s) / leaf.Size;
            double e = look.Edge(u, v);
            if (e > 1) continue;
            double light = leaf.Light * (e > 0.72 ? 0.8 : 1) * (System.Math.Abs(v) < 0.1 && u < 0.75 ? 1.16 : v < 0 ? 1.05 : 0.95);
            found = (look.Green.R * light, look.Green.G * light, look.Green.B * light);
        }
        return found is { } f ? Solid(f, 1 + (U(9953, x, y) - 0.5) * 0.05) : (Byte(look.Green.R * 0.7), Byte(look.Green.G * 0.7), Byte(look.Green.B * 0.7), (byte)0);
    }

    /// <summary>
    /// Blüten (bei Blauregen hängende Trauben, beim Wein Traubenbündel, beim Efeu Beeren) mit durchsichtigem Grund: vier Büschel je Kachel, jedes füllt ein Viertel.
    /// </summary>
    private static Texel BloomAt(int k, int x, int y)
    {
        int cx = x / 16, cy = y / 16, seed = 9980 + k * 5 + cx * 2 + cy;
        double dx = x % 16 + 0.5 - 8, dy = y % 16 + 0.5 - 8, r = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dy, dx) + cx + cy * 2.1;
        Rgb none = k switch { 0 => (40, 38, 48), 1 => (206, 72, 96), 2 => (150, 128, 200), 3 => (112, 80, 168), 4 => (92, 52, 98), _ => (236, 210, 140) };
        Texel Clear() => (Byte(none.R), Byte(none.G), Byte(none.B), (byte)0);
        double grain = 1 + (U(seed, x, y) - 0.5) * 0.07;
        switch (k)
        {
            case 1: // gefüllte Rosenblüte: Blütenblätter in Ringen
            {
                double rim = 6.6 + 0.8 * System.Math.Sin(a * 5);
                if (r > rim) return Clear();
                double ring = (r + 0.7 * System.Math.Sin(a * 5 + (int)(r / 2) * 1.9)) % 2.2;
                return Solid(Mix((224, 104, 122), (150, 32, 58), r < 2 ? 0.8 : 0.35 - r * 0.03 + (ring < 0.6 ? 0.45 : 0)), grain);
            }
            case 3: // Klematis: sechs breite Blütenblätter mit hellem Streifen, gelbe Mitte
            {
                double petal = System.Math.Abs(System.Math.Cos(a * 3)), rim = 3.4 + 4.2 * System.Math.Pow(petal, 0.6);
                if (r < 1.6) return Solid((232, 214, 120), grain);
                if (r > rim) return Clear();
                return Solid(Mix((118, 82, 178), (196, 160, 222), petal > 0.96 ? 0.75 : petal < 0.5 ? 0 : 0.18), grain * (1.06 - r * 0.02));
            }
            case 5: // Geißblatt: schmale Röhren im Kranz
            {
                double spoke = (a / (System.Math.PI * 2) * 9 + 18) % 1, at = System.Math.Abs(spoke - 0.5) * r * 0.7;
                if (r < 1.4) return Solid((150, 160, 90), grain);
                if (r > 7.2 || at < r * 0.35 - 1.15 || at > r * 0.35 + 0.1 && r > 2) return Clear();
                return Solid(r > 5.4 ? (250, 236, 188) : r > 3 ? (240, 204, 128) : (226, 142, 108), grain);
            }
            default: // hängende Traube aus einzelnen Beeren oder Blüten
            {
                bool ivy = k == 0, grape = k == 4;
                double best = 9, light = 1;
                int rows = ivy ? 3 : grape ? 6 : 8;
                double ball = ivy ? 1.7 : grape ? 1.75 : 1.5;
                for (int row = 0; row < rows; row++)
                {
                    double wide = ivy ? 2.6 : (grape ? 5.2 : 4.6) * (1 - row / (double)rows * 0.85), py = -7 + ball + row * (ivy ? 2.6 : grape ? 2.05 : 1.72);
                    int balls = System.Math.Max(1, (int)(wide / ball + 0.7));
                    for (int b = 0; b < balls; b++)
                    {
                        double px = balls == 1 ? 0 : -wide + 2 * wide * b / (balls - 1) + (row % 2) * 0.5, dd = System.Math.Sqrt((dx - px) * (dx - px) + (dy - py) * (dy - py));
                        if (dd < ball && dd < best) (best, light) = (dd, 0.8 + U(seed, row, b, 5) * 0.35 + (dx - px + dy - py < -0.8 ? 0.3 : 0));
                    }
                }
                if (best > 8) return System.Math.Abs(dx) < 0.6 && dy < -6 ? Solid((104, 116, 62), grain) : Clear();
                Rgb c = ivy ? (52, 50, 66) : grape ? (104, 52, 112) : dy < -2 ? (162, 140, 214) : dy < 3 ? (136, 112, 200) : (116, 92, 184);
                return Solid(c, light * grain);
            }
        }
    }

    // ---------------- Einzelnes ----------------

    /// <summary>Papiersack: Falten, ein grauer Streifen, darauf eine angedeutete Schaufel.</summary>
    private static Texel SackAt(int x, int y)
    {
        Rgb c = (190, 162, 118);
        double k = 1 + (Soft(9960, x, y, 8) - 0.5) * 0.16 + (U(9961, x, y) - 0.5) * 0.05;
        if (y is >= 10 and <= 22)
        {
            c = y is 10 or 22 ? (74, 78, 84) : (112, 118, 124);
            if (x is >= 14 and <= 17 && y is >= 12 and <= 16 || x is >= 11 and <= 20 && y is 17 or 18 && x is >= 11 and <= 20 || x is >= 12 and <= 19 && y is 19 || x is >= 14 and <= 17 && y == 20) c = (218, 208, 184);
        }
        return Solid(c, k);
    }

    /// <summary>Behauener Kranzstein eines Brunnens.</summary>
    private static Texel RimStone(int x, int y)
    {
        double k = 1 + (Soft(9965, x, y, 4) - 0.5) * 0.2 + (U(9966, x, y) - 0.5) * 0.1;
        if (x % 16 == 0 || y % 16 == 0) k *= 0.74;
        else if (x % 16 == 1 || y % 16 == 1) k *= 1.08;
        return Solid((146, 142, 132), k);
    }

    /// <summary>Ein Brief: helles Papier, die Klappe, rotes Siegel.</summary>
    private static Texel LetterAt(int x, int y)
    {
        double k = 1 + (U(9968, x, y) - 0.5) * 0.04;
        double d = System.Math.Abs(x - 15.5);
        if ((x - 15.5) * (x - 15.5) + (y - 15) * (y - 15) < 10) return Solid((158, 40, 36), k);
        return Solid((232, 222, 196), y < 16 && System.Math.Abs(y - 15 + d) < 1.1 ? 0.8 * k : k);
    }
}
