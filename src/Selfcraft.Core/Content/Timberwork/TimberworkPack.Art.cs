using Selfcraft.Core.Gen;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rgb = (int R, int G, int B);
using Px = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Bilder, 32 × 32. Die Holzfarben kommen aus den Kacheln der Bretter und der Rinde derselben Art, damit alles zueinander passt. Kräftige Farben
/// dämpft das Spiel wie alle Bilder selbst.
/// </summary>
public sealed partial class TimberworkPack
{
    public const int TileBeamSide = 0, TileBeamEnd = 12, TileBarkSide = 24, TileBarkEnd = 30, TileSmoothSide = 36, TileSmoothEnd = 42,
        TileRopeBand = 48, TileTip = 49, TileBanner = 51, TileCover = 63, TileMarble = 71, TilePinkCloth = 74, TilePinkPiping = 75;

    public override int TileCount => 76;

    public override Px Texel(int index, int x, int y)
    {
        if (index < TileBeamEnd) return Solid(Hewn(index - TileBeamSide, WoodColor(index - TileBeamSide), x, y));
        if (index < TileBarkSide) return Solid(EndGrain(index - TileBeamEnd, WoodColor(index - TileBeamEnd), x, y));
        if (index < TileBarkEnd) return Solid(QuarterBarkSide(TimberWoods[index - TileBarkSide], x, y));
        if (index < TileSmoothSide) return Solid(QuarterEnd(TimberWoods[index - TileBarkEnd], x, y, bark: true));
        if (index < TileSmoothEnd) return Solid(QuarterSmoothSide(TimberWoods[index - TileSmoothSide], x, y));
        if (index < TileRopeBand) return Solid(QuarterEnd(TimberWoods[index - TileSmoothEnd], x, y, bark: false));
        if (index == TileRopeBand) return Solid(Rope(x, y));
        if (index < TileBanner) return Solid(Tip(PalisadeWoods[index - TileTip], x, y));
        if (index < TileCover) return Banner((index - TileBanner) / 2, (index - TileBanner) % 2 == 1, x, y);
        if (index < TileMarble) return Solid(Cover_(index - TileCover, x, y));
        if (index < TilePinkCloth) return Solid(Marble(index - TileMarble, x, y));
        return Solid(Pink(index == TilePinkPiping, x, y));
    }

    // ---------------- Farben und Rauschen ----------------

    private static Px Solid(Rgb c) => ((byte)c.R, (byte)c.G, (byte)c.B, 255);

    private static Rgb Tone(Rgb c, double add) => (Clamp(c.R + add), Clamp(c.G + add), Clamp(c.B + add));

    private static Rgb Scale(Rgb c, double f) => (Clamp(c.R * f), Clamp(c.G * f), Clamp(c.B * f));

    private static Rgb Mix(Rgb a, Rgb b, double t) => (Clamp(a.R + (b.R - a.R) * t), Clamp(a.G + (b.G - a.G) * t), Clamp(a.B + (b.B - a.B) * t));

    private static int Clamp(double v) => (int)System.Math.Clamp(v, 0, 255);

    /// <summary>Zufall je Bildpunkt, −1 bis 1.</summary>
    private static double Speck(int seed, int x, int y) => Hashing.Unit(seed * 7919, x, y, 3) * 2 - 1;

    /// <summary>Weiches Rauschen in Zellen von <paramref name="cx"/> × <paramref name="cy"/> Punkten, das sich über die Kachel schließt, −1 bis 1.</summary>
    private static double Smooth(int seed, double x, double y, int cx, int cy)
    {
        double fx = x / cx, fy = y / cy;
        int ix = (int)System.Math.Floor(fx), iy = (int)System.Math.Floor(fy), nx = 32 / cx, ny = 32 / cy;
        double tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        double At(int a, int b) => Speck(seed, ((a % nx) + nx) % nx, ((b % ny) + ny) % ny);
        double top = At(ix, iy) * (1 - tx) + At(ix + 1, iy) * tx, bottom = At(ix, iy + 1) * (1 - tx) + At(ix + 1, iy + 1) * tx;
        return top * (1 - ty) + bottom * ty;
    }

    private static Rgb Average(int tile)
    {
        long r = 0, g = 0, b = 0;
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
        {
            var p = TextureAtlas.Pixel(tile, x, y);
            r += p.R;
            g += p.G;
            b += p.B;
        }
        return ((int)(r / 256), (int)(g / 256), (int)(b / 256));
    }

    private static Rgb WoodColor(int wood) => Average(Woods[wood].Planks);

    // ---------------- Balken ----------------

    /// <summary>Behauenes Holz: lange Fasern, dunkle Linien, flache Beilschläge quer dazu, zwei Äste.</summary>
    private static Rgb Hewn(int wood, Rgb c, int x, int y)
    {
        int seed = 40 + wood;
        double v = Smooth(seed, x, y, 2, 16) * 11 + Smooth(seed + 1, x, y, 1, 8) * 5 + Speck(seed + 2, x, y) * 3;
        int wave = (int)System.Math.Round(Smooth(seed + 3, 0, y, 32, 8) * 1.6);
        int column = ((x + wave) % 32 + 32) % 32;
        if (Hashing.Unit(seed * 31, column, 0, 5) < 0.17) v -= 17;
        // Beilschläge: je Streifen von 8 Punkten eigene Höhen, die Kante unten schattig, darunter hell
        int strip = x / 8, shift = (int)(Hashing.Unit(seed * 13, strip, 0, 6) * 9);
        int row = (y + shift) % 9, facet = (y + shift) / 9 % 4;
        v += (Hashing.Unit(seed * 17, strip, facet, 7) * 2 - 1) * 6;
        if (row == 0) v -= 11;
        if (row == 1) v += 8;
        foreach (var (kx, ky, rx, ry) in ((double, double, double, double)[])[(14, 7, 2.4, 3.4), (19, 23, 1.8, 2.6)])
        {
            double d = System.Math.Pow((x + 0.5 - kx) / rx, 2) + System.Math.Pow((y + 0.5 - ky) / ry, 2);
            if (d < 1) v -= 34 - 14 * System.Math.Abs(System.Math.Sin(d * 5));
            else if (d < 2.2) v -= 9;
        }
        return Tone(c, v - 4);
    }

    /// <summary>Hirnholz eines Kantholzes: Jahresringe um die Mitte, ein Trockenriss, die Kanten dunkler.</summary>
    private static Rgb EndGrain(int wood, Rgb c, int x, int y)
    {
        int seed = 60 + wood;
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16;
        double r = System.Math.Sqrt(dx * dx + dy * dy) + Smooth(seed, x, y, 8, 8) * 1.2;
        double v = System.Math.Sin(r * System.Math.PI / 1.5) * 13 - r * 0.5 + Speck(seed + 1, x, y) * 4 + 6;
        if (System.Math.Abs(System.Math.Atan2(dy, dx) - 0.9 - wood * 0.5 % 3) < 0.11 && r > 1.5) v -= 38;
        if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) > 14.5) v -= 16;
        return Tone(c, v);
    }

    // ---------------- Viertelstämme ----------------

    /// <summary>Rinde: bei Birken weiß mit dunklen Querrissen, sonst Borkenrippen.</summary>
    private static double BarkRib(int wood, int x, int y)
    {
        int seed = 80 + wood;
        if (wood == 1)
        {
            int cell = (x + (y / 3 % 2) * 3) / 5;
            double v0 = Smooth(seed, x, y, 4, 8) * 8 + Speck(seed + 1, x, y) * 5;
            if (y % 4 == 1 && Hashing.Unit(seed * 11, cell, y / 4, 2) < 0.34 && (x + (y / 3 % 2) * 3) % 5 < 4) v0 -= 105;
            if (Smooth(seed + 2, x, y, 8, 4) > 0.55) v0 -= 45;
            return v0;
        }
        double warp = x + Smooth(seed, x, y, 4, 16) * 3.2;
        double rib = System.Math.Abs(System.Math.Sin(warp * System.Math.PI / 4));
        double v = (rib - 0.55) * 46 + Smooth(seed + 1, x, y, 2, 8) * 11 + Speck(seed + 2, x, y) * 5;
        if (Smooth(seed + 3, x, y, 8, 4) > 0.6) v -= 14;
        return v;
    }

    /// <summary>Zwei runde Rindenstämme nebeneinander, dazwischen die dunkle Fuge.</summary>
    private static Rgb QuarterBarkSide(int wood, int x, int y)
    {
        var c = Average(Woods[wood].Bark);
        double across = (x % 16 + 0.5 - 8) / 8;
        double round = (System.Math.Sqrt(System.Math.Max(0, 1 - across * across * 0.85)) - 0.72) * 62;
        var p = Tone(c, BarkRib(wood, x, y) + round);
        return x == 15 ? Scale(c, 0.4) : x == 16 ? Scale(c, 0.58) : p;
    }

    /// <summary>Zwei behauene Kanthölzer nebeneinander mit Fase an der Fuge.</summary>
    private static Rgb QuarterSmoothSide(int wood, int x, int y)
    {
        var c = WoodColor(wood);
        var p = Hewn(wood, c, (x + 16 * (x / 16 % 2) * 1 + 5 * (x / 16)) % 32, (y + 11 * (x / 16)) % 32);
        int edge = System.Math.Min(x % 16, 15 - x % 16);
        if (edge == 0) return Scale(c, x < 16 ? 0.52 : 0.7);
        return edge == 1 ? Tone(p, x % 16 < 8 ? 14 : -14) : p;
    }

    /// <summary>Vier Viertel eines Stamms zum Würfel gefügt: Jahresringe um die Mitte, die Fugen als Kreuz; mit Rinde im Bogen außen.</summary>
    private static Rgb QuarterEnd(int wood, int x, int y, bool bark)
    {
        int seed = 100 + wood, quarter = (x < 16 ? 0 : 1) + (y < 16 ? 0 : 2);
        var woodColor = WoodColor(wood);
        var barkColor = Average(Woods[wood].Bark);
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16, adx = System.Math.Abs(dx), ady = System.Math.Abs(dy);
        if (adx < 1 || ady < 1) return Scale(bark ? barkColor : woodColor, (adx < 1 ? dx < 0 : dy < 0) ? 0.48 : 0.66);
        double r = System.Math.Sqrt(dx * dx + dy * dy) + Smooth(seed + quarter, x, y, 8, 8) * 0.9;
        double v = System.Math.Sin(r * System.Math.PI / 1.6 + quarter * 1.7) * 11 + Speck(seed + 4, x, y) * 4 + (quarter switch { 0 => 8, 1 => -2, 2 => -5, _ => 3 });
        double angle = System.Math.Atan2(ady, adx);
        if (System.Math.Abs(angle - (0.45 + 0.22 * quarter)) < 0.05 && r > 4) v -= 32;
        if (System.Math.Min(adx, ady) < 2) v -= 14; // Schatten an der Fuge
        if (bark)
        {
            if (r > 16.4) return Tone(Scale(barkColor, 0.55), Speck(seed + 5, x, y) * 8);
            if (r > 13.6) return Tone(barkColor, BarkRib(wood, (int)(angle * 24), (int)r * 2) * 0.6 + (r > 15.6 ? -8 : 0));
            if (r > 12.8) return Tone(woodColor, v + 22); // heller Splint unter der Rinde
            return Tone(woodColor, v);
        }
        if (System.Math.Max(adx, ady) > 14.5) v -= 20;
        else if (System.Math.Max(adx, ady) > 13.5) v += 10;
        return Tone(woodColor, v);
    }

    /// <summary>
    /// Bilder der Viertelstämme für die Baublöcke (World/BuildBlocks.cs): 0 die Seite (senkrecht gemasert), 1 dieselbe liegend, 2 das Stirnholz.
    /// </summary>
    internal static Px QuarterTile(int wood, bool bare, int kind, int x, int y)
    {
        if (kind == 2) return Solid(QuarterEnd(wood, x, y, bark: !bare));
        var (u, v) = kind == 1 ? (y, x) : (x, y);
        return Solid(bare ? QuarterSmoothSide(wood, u, v) : QuarterBarkSide(wood, u, v));
    }

    // ---------------- Palisade ----------------

    private static Rgb Rope(int x, int y)
    {
        var c = (R: 168, G: 136, B: 86);
        int twist = (x + y * 2) % 6;
        double v = twist switch { 0 => -38, 1 => -6, 2 => 18, 3 => 24, 4 => 6, _ => -18 };
        return Tone(c, v + Speck(120, x, y) * 7);
    }

    /// <summary>Frisch angespitztes Holz: helle Flächen mit den Zügen des Beils.</summary>
    private static Rgb Tip(int wood, int x, int y)
    {
        var c = Tone(WoodColor(wood), 16);
        double v = Smooth(130 + wood, x, y, 2, 16) * 12 + Speck(131, x, y) * 4 + Smooth(132, x, y, 8, 4) * 8;
        if ((x + (int)(Smooth(133, 0, y, 32, 8) * 2) + 32) % 7 == 0) v -= 14;
        return Tone(c, v);
    }

    // ---------------- Banner ----------------

    /// <summary>
    /// Das Tuch ist 12 × 24 Bildpunkte groß, gezeichnet wird es als 24 × 48: die obere Hälfte steht in den Zeilen 8–31 der ersten Kachel, die
    /// untere in den Zeilen 0–23 der zweiten, je in den Spalten 4–27.
    /// </summary>
    private static Px Banner(int design, bool lower, int x, int y)
    {
        int cx = System.Math.Clamp(x - 4, 0, 23), cy = System.Math.Clamp(lower ? y + 24 : y - 8, 0, 47);
        if (Cut(design, cx, cy)) return default;
        var c = Motif(design, cx, cy);
        double fold = System.Math.Sin(cx * 0.55 + System.Math.Sin(cy * 0.09) * 1.3) * 9;
        double weave = ((cx + cy) % 2 == 0 ? 3 : -3) + Speck(140 + design, cx, cy) * 4;
        if (cy is 1 or 2) weave -= 24; // Saum, durch den die Stange geht
        return Solid(Tone(c, fold + weave));
    }

    private static bool Cut(int design, int cx, int cy)
    {
        double off = System.Math.Abs(cx - 11.5);
        return design switch
        {
            0 or 5 => cy >= 38 && off < (cy - 37) * 0.95,            // Schwalbenschwanz
            1 => cy >= 43 && cx % 3 == 2,                             // Fransen
            2 => cy >= 37 && off > (47.5 - cy) * 1.05 + 0.5,          // Spitze
            4 => cy >= 40 && System.Math.Abs(cx % 8 - 3.5) > (48 - cy) * 0.5, // drei Zacken
            _ => false,
        };
    }

    private static readonly Rgb Red = (178, 46, 40), Gold = (230, 186, 62), Blue = (42, 76, 148), White = (234, 230, 216), Green = (56, 112, 56),
        Black = (38, 34, 38), Purple = (112, 52, 136), Shade = (40, 36, 40);

    private static double Dist(int x, int y, double cx, double cy) => System.Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

    private static Rgb Motif(int design, int x, int y)
    {
        bool side = x is 1 or 2 or 21 or 22;
        switch (design)
        {
            case 0: // Sonne
            {
                if (side || y is 4 or 5) return Gold;
                double d = Dist(x, y, 11.5, 19), a = System.Math.Atan2(y - 19, x - 11.5);
                if (d < 2.8) return Tone(Gold, 24);
                if (d < 5.4) return d > 4.3 ? Tone(Gold, -36) : Gold;
                if (d > 6.3 && d < (System.Math.Cos(a * 4) > 0 ? 9.8 : 8.6) && System.Math.Abs(System.Math.Sin(a * 4)) < 0.55) return Gold;
                return Red;
            }
            case 1: // Turm
            {
                if (y >= 41 && y <= 42) return White;
                bool merlon = y is >= 9 and < 13 && x is >= 5 and <= 7 or >= 10 and <= 13 or >= 16 and <= 18;
                bool top = y is >= 13 and < 17 && x is >= 5 and <= 18;
                bool body = y is >= 17 and < 36 && x is >= 7 and <= 16;
                if (x is >= 11 and <= 12 && y is >= 20 and < 25) return Shade;
                if (y is >= 28 and < 36 && x is >= 10 and <= 13 && !(y == 28 && x is 10 or 13)) return Shade;
                if (merlon || top || body)
                {
                    bool joint = y % 4 == 0 || (x + (y / 4 % 2) * 3) % 6 == 0;
                    return joint ? Tone(White, -38) : White;
                }
                if (y is >= 36 and < 39 && x is >= 4 and <= 19 && !(y == 36 && x is 4 or 19)) return Green;
                return Blue;
            }
            case 2: // Baum
            {
                if (x is 1 or 22) return White;
                if (x is >= 10 and <= 13 && y is >= 22 and < 36) return x == 10 ? Tone(White, -34) : White;
                if (y is >= 35 and < 38 && System.Math.Abs(x - 11.5) <= (y - 33) * 1.9) return White;
                bool crown = Dist(x, y, 11.5, 17) < 7.2 || Dist(x, y, 6.5, 20.5) < 4.2 || Dist(x, y, 16.5, 20.5) < 4.2 || Dist(x, y, 11.5, 11) < 4.8;
                if (crown) return Hashing.Unit(881, x / 2, y / 2, 1) < 0.28 ? Tone(White, -46) : White;
                return Green;
            }
            case 3: // Mond und Sterne
            {
                if (x is 2 or 21 || y is 43 or 44) return Tone(White, -70);
                if (Dist(x, y, 11.5, 17) < 8.2 && Dist(x, y, 15.6, 14) >= 7.2) return White;
                foreach (var (sx, sy) in ((int, int)[])[(6, 31), (17, 28), (13, 37)])
                {
                    int dx = System.Math.Abs(x - sx), dy = System.Math.Abs(y - sy);
                    if (dx + dy <= 1 || dx == 0 && dy <= 3 || dy == 0 && dx <= 3) return White;
                }
                return Black;
            }
            case 4: // Rauten
            {
                if (y < 9) return y is 7 ? Gold : Blue;
                int u = (int)System.Math.Floor((x + (y - 9) * 0.66) / 6), v = (int)System.Math.Floor((x - (y - 9) * 0.66 + 48) / 6);
                return (u + v) % 2 == 0 ? Blue : White;
            }
            default: // Krone
            {
                if (side || y is 4 or 5) return Gold;
                if (y is >= 22 and < 27 && x is >= 5 and <= 18)
                {
                    if (y is 23 or 24 && x is 7 or 8 or 15 or 16) return Red;
                    if (y is 23 or 24 && x is 11 or 12) return Blue;
                    return y == 26 ? Tone(Gold, -40) : Gold;
                }
                foreach (var (tx, ty) in ((double, int)[])[(6.5, 13), (11.5, 11), (16.5, 13)])
                {
                    if (y is >= 10 and < 22 && y >= ty && System.Math.Abs(x - tx) <= (y - ty) * 0.3 + 0.6) return Gold;
                    if (Dist(x, y, tx, ty - 0.5) < 1.7) return Tone(Gold, 18);
                }
                if (System.Math.Abs(x - 11.5) + System.Math.Abs(y - 33) <= 4.5) return System.Math.Abs(x - 11.5) + System.Math.Abs(y - 33) <= 2 ? Purple : Gold;
                return Purple;
            }
        }
    }

    // ---------------- Tapeten und Leinen ----------------

    private static Rgb Cover_(int pattern, int x, int y)
    {
        double paper = Speck(150 + pattern, x, y) * 4 + Smooth(160 + pattern, x, y, 8, 8) * 3;
        switch (pattern)
        {
            case 0: // Streifen mit goldenem Faden
            {
                int k = x % 8;
                Rgb c = k < 4 ? (108, 148, 112) : (224, 216, 190);
                if (k is 0 or 3) c = Tone(c, -10);
                if (k == 6) c = (188, 156, 88);
                return Tone(c, paper);
            }
            case 1: // Damast
            {
                Rgb c = (130, 42, 44);
                int row = y / 16;
                double lx = System.Math.Abs((x + row * 8) % 16 + 0.5 - 8), ly = System.Math.Abs(y % 16 + 0.5 - 8);
                if (lx + ly <= 2.2) c = (206, 154, 74);
                else if (Sq(lx) + Sq(ly - 4.6) < 4.2 || Sq(lx - 3.6) + Sq(ly) < 2.6) c = (176, 96, 66);
                else if (lx + ly > 5.6 && lx + ly <= 7 && lx > 1.5) c = (166, 70, 58);
                return Tone(c, paper);
            }
            case 2: // Blümchen
            {
                Rgb c = (232, 220, 194);
                foreach (var (fx, fy) in ((int, int)[])[(4, 4), (20, 8), (12, 20), (28, 26)])
                {
                    int dx = ((x - fx + 48) % 32) - 16, dy = ((y - fy + 48) % 32) - 16;
                    if (dx == 0 && dy == 0) return Tone((220, 178, 70), paper);
                    if (System.Math.Abs(dx) + System.Math.Abs(dy) <= 2) return Tone((178, 62, 74), paper);
                    if (dx is -1 or 1 && dy is -2 or 2 || dx is -2 or 2 && dy is -1 or 1) return Tone((198, 100, 108), paper);
                    if (dy is 3 or 4 && dx == dy - 1 || dy is 2 or 3 && dx == -dy) return Tone((96, 128, 80), paper);
                }
                if ((x * 3 + y * 5) % 17 == 0 && (x + y) % 4 == 0) return Tone((176, 160, 128), paper);
                return Tone(c, paper);
            }
            case 3: // Karo
            {
                Rgb ground = (228, 228, 222), blue = (58, 88, 150);
                bool v = x % 16 < 5, h = y % 16 < 5;
                var c = v && h ? blue : v || h ? Mix(ground, blue, 0.52) : ground;
                if (x % 16 == 10 || y % 16 == 10) c = Mix(c, blue, 0.6);
                return Tone(c, paper + ((x + y) % 2 == 0 ? 3 : -3));
            }
            case 4: // Sterne
            {
                Rgb c = (38, 50, 98);
                foreach (var (sx, sy, big) in ((int, int, bool)[])[(8, 7, true), (24, 23, true), (24, 6, false), (6, 23, false), (16, 15, false)])
                {
                    int dx = System.Math.Abs(x - sx), dy = System.Math.Abs(y - sy);
                    if (big && (dx + dy <= 1 || dx == 0 && dy <= 4 || dy == 0 && dx <= 4)) return Tone((222, 184, 84), dx + dy == 0 ? 25 : 0);
                    if (!big && dx + dy <= 1) return (176, 166, 120);
                }
                return Tone(c, paper);
            }
            case 5: // Ranken
            {
                Rgb c = (216, 198, 162), stem = (112, 80, 48);
                for (int k = 0; k < 2; k++)
                {
                    double vine = 8 + 16 * k + System.Math.Sin(y * System.Math.PI / 16 + k * System.Math.PI) * 4;
                    if (System.Math.Abs(x + 0.5 - vine) < 1.1) return Tone(stem, paper);
                    foreach (int ly in (int[])[4, 12, 20, 28])
                    {
                        double on = 8 + 16 * k + System.Math.Sin(ly * System.Math.PI / 16 + k * System.Math.PI) * 4;
                        int way = (ly / 8 + k) % 2 == 0 ? 1 : -1;
                        double dx = x + 0.5 - (on + way * 3.4), dy = y + 0.5 - (ly - 1);
                        double along = (dx * way + dy * -0.7) / 1.22, across = (dx * 0.7 * way + dy) / 1.22;
                        if (Sq(along / 3.2) + Sq(across / 1.7) < 1)
                            return Tone(ly % 16 == 4 ? (198, 112, 48) : (128, 126, 66), paper + (System.Math.Abs(across) < 0.5 ? 22 : 0));
                    }
                }
                return Tone(c, paper);
            }
            default: // Leinen, glatt oder gesteppt
            {
                Rgb c = (206, 190, 156);
                double v = (x % 3 == 0 ? -11 : 0) + (y % 3 == 0 ? 9 : 0) + Speck(170, x, y) * 6 + Smooth(171, x, y, 16, 1) * 8 + Smooth(172, x, y, 1, 16) * 5;
                if (pattern == 7)
                {
                    int a = (x + y) % 16, b = (x - y + 32) % 16;
                    double near = System.Math.Min(System.Math.Min(a, 16 - a), System.Math.Min(b, 16 - b));
                    v += near * 4 - 16; // die Felder wölben sich
                    if ((a == 0 || b == 0) && x % 4 != 3) v -= 34;
                }
                return Tone(c, v);
            }
        }
    }

    private static double Sq(double v) => v * v;

    // ---------------- Marmor und rosa Stoff ----------------

    private static Rgb Marble(int kind, int x, int y)
    {
        var (ground, vein, light) = kind switch
        {
            0 => ((Rgb)(230, 227, 220), (Rgb)(132, 132, 138), (Rgb)(246, 244, 238)),
            1 => ((Rgb)(146, 56, 50), (Rgb)(226, 204, 196), (Rgb)(180, 88, 72)),
            _ => ((Rgb)(58, 108, 82), (Rgb)(190, 214, 188), (Rgb)(90, 142, 108)),
        };
        int seed = 180 + kind * 5;
        double cloud = Smooth(seed, x, y, 8, 8) * 0.6 + Smooth(seed + 1, x, y, 4, 4) * 0.4;
        var c = Mix(ground, light, System.Math.Max(0, cloud));
        double warp = Smooth(seed + 2, x, y, 8, 8) * 5 + Smooth(seed + 3, x, y, 4, 4) * 2;
        double a = System.Math.Abs(System.Math.Sin((x + y + warp * 2.2) * System.Math.PI / 32 * 2));
        double b = System.Math.Abs(System.Math.Sin((x * 2 - y + warp * 3) * System.Math.PI / 32));
        if (a < 0.1) c = Mix(c, vein, 0.85);
        else if (a < 0.22) c = Mix(c, vein, 0.3);
        if (b < 0.06 && cloud > -0.2) c = Mix(c, vein, 0.55);
        return Tone(c, Speck(seed + 4, x, y) * 4);
    }

    private static Rgb Pink(bool piping, int x, int y)
    {
        Rgb c = piping ? (172, 76, 116) : (224, 132, 168);
        return Tone(c, ((x + y) % 2 == 0 ? 6 : -6) + Speck(190, x, y) * 6 + Smooth(191, x, y, 8, 8) * 6);
    }
}
