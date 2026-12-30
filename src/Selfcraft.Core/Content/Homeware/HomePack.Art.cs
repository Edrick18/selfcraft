using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Canvas = Selfcraft.Core.Meshing.Paintings.Canvas;
using Rgb = (double R, double G, double B);

namespace Selfcraft.Core.Content;

/// <summary>Paket Homeware: eigene Kacheln. Sie liegen als ein Block am Ende des Atlas (<see cref="BlockRegistry.TileHome0"/>).</summary>
public sealed partial class HomePack
{
    /// <summary>Erst die Wandteppiche, dann Satteldecken, Bildteppiche, Rautenfelder, Läufer, bemalte Schilde, Vorhangtuch, Kissen.</summary>
    public static readonly int TileBlanket = Hangings.MoreTiles, TileCarpet = TileBlanket + DecoBlankets.More.Length, TileDiamond = TileCarpet + Carpets.Tiles,
        TileRunner = TileDiamond + Dyes.Count, TilePainted = TileRunner + Dyes.Count, TileCurtain = TilePainted + HomeShields.Designs.Length, TileCushion = TileCurtain + HomeIds.Cloths,
        AllTiles = TileCushion + HomeIds.Cloths;

    public static int Tile(int k) => BlockRegistry.TileHome0 + k;

    /// <summary>Farbe eines Pixels (32 × 32), wenn die Kachel zu diesem Paket gehört.</summary>
    public static (byte R, byte G, byte B, byte A)? OwnTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileHome0;
        if (k < 0 || k >= AllTiles) return null;
        if (k < TileBlanket) return HangingArt.Texel(Hangings.Tiles + k, x, y);
        if (k < TileCarpet) return ShelfArt.MoreCloth(DecoBlankets.More[k - TileBlanket], x, y);
        if (k < TileDiamond) return CarpetArt.Texel(k - TileCarpet, x, y);
        if (k < TileRunner) return CarpetArt.Diamond((Dye)(k - TileDiamond), x, y);
        if (k < TilePainted) return CarpetArt.Runner((Dye)(k - TileRunner), x, y);
        if (k < TileCurtain) return Painted(k - TilePainted, x, y);
        return k < TileCushion ? Drape(k - TileCurtain, x, y) : Pillow(k - TileCushion, x, y);
    }

    /// <summary>Alle Kacheln des Pakets behalten ihre gemalten Farben.</summary>
    public static bool KeepsColor(int tile) => tile >= BlockRegistry.TileHome0 && tile < BlockRegistry.TileHome0 + AllTiles;

    private static byte Byte(double v) => (byte)System.Math.Clamp(v, 0, 255);

    private static (byte, byte, byte, byte) Solid(Rgb c, double k) => (Byte(c.R * k), Byte(c.G * k), Byte(c.B * k), 255);

    private static Rgb Mix(Rgb a, Rgb b, double t) => (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    /// <summary>Helles oder, auf hellem Grund, dunkles Garn für Muster auf einem Tuch.</summary>
    private static Rgb Thread(int cloth) => cloth is (int)Dye.White or (int)Dye.Yellow or HomeIds.Pink ? Mix(HomeIds.ClothRgb(cloth), (92, 52, 44), 0.6) : Mix(HomeIds.ClothRgb(cloth), (232, 214, 170), 0.62);

    private static double Linen(int seed, int x, int y) =>
        (((x ^ y) & 1) == 0 ? 1.025 : 0.965) * (1 + (Hashing.Unit(seed, x, y / 4, 1) - 0.5) * 0.06 + (Hashing.Unit(seed, x / 4, y, 2) - 0.5) * 0.05 + (Hashing.Unit(seed, x, y, 3) - 0.5) * 0.04);

    /// <summary>
    /// Vorhangtuch: Reihen 0–25 glatt gewebt mit eingestreuten Rautchen, darunter der Saum mit einem gestickten Band (der liegt am Modell nur ganz unten).
    /// </summary>
    private static (byte, byte, byte, byte) Drape(int cloth, int x, int y)
    {
        Rgb ground = HomeIds.ClothRgb(cloth), thread = Thread(cloth);
        var c = ground;
        if (y < 26)
        {
            int cx = (x + (y / 13 % 2) * 8) % 16 - 8, cy = y % 13 - 6;
            if (System.Math.Abs(cx) + System.Math.Abs(cy) == 2) c = Mix(ground, thread, 0.7);
            else if (cx == 0 && cy == 0) c = thread;
        }
        else c = y is 26 or 31 ? Mix(ground, (30, 24, 26), 0.35) : y is 27 or 30 ? thread : (x + (y - 28)) % 4 < 2 ? thread : Mix(ground, (30, 24, 26), 0.25);
        return Solid(c, Linen(9800 + cloth, x, y));
    }

    /// <summary>Kissen: ein gesticktes Kreuz aus Rauten in der Mitte (Spalten und Reihen 0–31 über die ganze Fläche), am Rand die Kordel.</summary>
    private static (byte, byte, byte, byte) Pillow(int cloth, int x, int y)
    {
        Rgb ground = HomeIds.ClothRgb(cloth), thread = Thread(cloth);
        int dx = System.Math.Abs(2 * x - 31) / 2, dy = System.Math.Abs(2 * y - 31) / 2, r = dx + dy, edge = System.Math.Max(dx, dy);
        var c = ground;
        if (edge >= 14) c = (x + y) % 4 < 2 ? thread : Mix(ground, (30, 24, 26), 0.3); // gedrehte Kordel
        else if (edge == 11) c = Mix(ground, thread, 0.8);
        else if (r <= 1) c = Mix(ground, (30, 24, 26), 0.35);
        else if (r <= 3) c = thread;
        else if (r is 6 or 7 && dx != dy) c = Mix(ground, thread, 0.85);
        else if (dx == dy && r is >= 10 and <= 14) c = Mix(ground, thread, 0.6);
        double puff = 1.05 - r * 0.006; // in der Mitte gewölbt
        return Solid(c, puff * Linen(9830 + cloth, x, y));
    }

    // ---------------- Bemalte Schilde ----------------

    private static readonly Lazy<Rgb[]>[] Faces = [.. Enumerable.Range(0, HomeShields.Designs.Length).Select(i => new Lazy<Rgb[]>(() => Face(i)))];

    /// <summary>Farbe auf Holz: Die Fugen der Bretter scheinen durch, an den Kanten ist sie abgestoßen.</summary>
    private static (byte, byte, byte, byte) Painted(int design, int x, int y)
    {
        var c = Faces[design].Value[y * 32 + x];
        double k = 1 + (Hashing.Unit(9860 + design, x / 5, y, 1) - 0.5) * 0.06 + (Hashing.Unit(9860 + design, x, y / 6, 2) - 0.5) * 0.07;
        if (x % 7 == 5) k *= 0.8; // Fuge
        else if (Hashing.Unit(9860 + design, x, y, 4) < 0.035) return Solid((146, 108, 70), k); // abgeplatzt
        return Solid(c, k);
    }

    private static Rgb[] Face(int no)
    {
        var c = new Canvas(32, 9860 + no, 32);
        Rgb red = (156, 50, 42), white = (226, 214, 184), blue = (54, 78, 122), gold = (214, 166, 70), black = (44, 40, 44), green = (72, 98, 58), brown = (92, 62, 44), purple = (104, 64, 106);
        void Ground(Rgb col) => c.Fade(0, 32, col, col);
        double Sin(double a) => System.Math.Sin(a);
        double Cos(double a) => System.Math.Cos(a);
        switch (no)
        {
            case 0: // geteilt
                Ground(red);
                c.Area(white, 16, 0, 32, 0, 32, 32, 16, 32);
                break;
            case 1: // geviert
                Ground(blue);
                c.Area(gold, 16, 0, 32, 0, 32, 16, 16, 16);
                c.Area(gold, 0, 16, 16, 16, 16, 32, 0, 32);
                break;
            case 2: // Sparren
                Ground(green);
                foreach (double y in (double[])[2, 13, 24]) c.Area(white, 0, y + 11, 16, y, 32, y + 11, 32, y + 16, 16, y + 5, 0, y + 16);
                break;
            case 3: // Sonne
                Ground(blue);
                for (int i = 0; i < 12; i++) { double a = i * 0.5236; c.Area(gold, 16 + Cos(a) * 12.6, 16 + Sin(a) * 12.6, 16 + Cos(a + 0.22) * 6.4, 16 + Sin(a + 0.22) * 6.4, 16 + Cos(a - 0.22) * 6.4, 16 + Sin(a - 0.22) * 6.4); }
                c.Oval(gold, 16, 16, 7, 7);
                c.Oval(red, 16, 16, 5.4, 5.4);
                break;
            case 4: // Stern
                Ground(black);
                c.Area(white, [.. Enumerable.Range(0, 16).SelectMany(i => new[] { 16 + Cos(i * 0.3927) * (i % 2 == 0 ? 12.6 : 5.6), 16 + Sin(i * 0.3927) * (i % 2 == 0 ? 12.6 : 5.6) })]);
                c.Area(red, [.. Enumerable.Range(0, 16).SelectMany(i => new[] { 16 + Cos(i * 0.3927) * (i % 2 == 0 ? 9 : 4.4), 16 + Sin(i * 0.3927) * (i % 2 == 0 ? 9 : 4.4) })]);
                break;
            case 5: // zwei Wölfe, die einander jagen
                Ground(red);
                foreach (int s in (int[])[-1, 1])
                {
                    double X(double x) => 16 + s * (x - 16);
                    double Y(double y) => 16 + s * (y - 16);
                    c.Area(black, X(4.6), Y(13), X(8), Y(6), X(14), Y(3.6), X(20), Y(4.4), X(22.6), Y(7.4), X(16), Y(8), X(11), Y(10.6), X(8), Y(15));
                    c.Area(black, X(19), Y(7), X(19.4), Y(2.6), X(22), Y(5), X(28), Y(8.6), X(26.6), Y(10.6), X(22.6), Y(9.8), X(24.6), Y(12.4), X(20), Y(10));
                    c.Oval(gold, X(22.6), Y(7.2), 0.8, 0.8);
                    c.Line(black, 1.6, X(10), Y(10), X(12), Y(13.6), X(10.4), Y(14.4));
                    c.Line(black, 1.5, X(5), Y(12), X(3.6), Y(18), X(5.6), Y(21));
                }
                break;
            case 6: // Rabe
                Ground(gold);
                c.Area(black, 5, 9, 13, 12, 16, 9, 19, 12, 27, 9, 25.6, 17, 20, 19.4, 19, 24, 22, 28.6, 16, 26.6, 10, 28.6, 13, 24, 12, 19.4, 6.4, 17);
                foreach (int s in (int[])[-1, 1]) for (int i = 0; i < 3; i++) c.Line(gold, 0.6, 16 + s * (6 + i * 1.8), 12.6, 16 + s * (5.6 + i * 1.6), 17.6);
                c.Oval(black, 16, 8, 2.8, 2.6);
                c.Area(black, 17, 6.4, 22.6, 8.4, 17.6, 9.6);
                c.Oval(red, 16.8, 7.6, 0.7, 0.7);
                break;
            case 7: // Eber
                Ground(white);
                c.Oval(brown, 15, 17, 8.6, 4.8);
                c.Area(brown, 20, 13, 27.6, 17.6, 26.6, 20.6, 19, 21.4);
                c.Area(brown, 20, 13.6, 21, 9.6, 23, 13.8);
                for (int i = 0; i < 6; i++) c.Area(red, 8.4 + i * 2, 13.4 - i % 3 * 0.4, 9.6 + i * 2, 9.6, 10.8 + i * 2, 13);
                foreach (double x in (double[])[9, 12, 17.6, 20]) c.Line(brown, 1.6, x, 20, x, 25);
                c.Line(white, 1.1, 24, 19.6, 25.8, 16.6);
                c.Oval(gold, 22.6, 16.4, 0.7, 0.7);
                break;
            case 8: // Wellen
                Ground(blue);
                for (int row = 0; row < 4; row++)
                    for (double x = 0; x < 32; x += 0.5) c.Oval(white, x, 5.6 + row * 7 + Sin(x * 0.785 + row) * 1.9, 0.9, 1.4);
                break;
            case 9: // Wirbelrad
                Ground(white);
                for (int i = 0; i < 6; i++)
                    c.Area(i % 2 == 0 ? purple : black, [16, 16, .. Enumerable.Range(0, 9).SelectMany(k => new[] { 16 + Cos(i * 1.0472 + k * 0.115) * k * 2, 16 + Sin(i * 1.0472 + k * 0.115) * k * 2 }),
                        .. Enumerable.Range(0, 9).Reverse().SelectMany(k => new[] { 16 + Cos(i * 1.0472 + 0.62 + k * 0.115) * k * 2, 16 + Sin(i * 1.0472 + 0.62 + k * 0.115) * k * 2 })]);
                break;
            default: // Baum
                Ground((196, 172, 118));
                c.Area(black, 14.6, 28, 15, 15, 17, 15, 17.4, 28);
                foreach (int s in (int[])[-1, 1])
                {
                    c.Line(black, 1.4, 16, 19, 16 + s * 5, 14.6, 16 + s * 8.6, 14);
                    c.Line(black, 1.2, 16, 16, 16 + s * 4, 10.6, 16 + s * 4.6, 7);
                    c.Line(black, 1.4, 16, 27, 16 + s * 4, 29, 16 + s * 7, 28);
                    foreach (var (x, y) in new[] { (9.0, 12.6), (6, 15.6), (10.4, 15.6), (5.4, 7), (2.6, 9.6), (7.4, 9.4), (2, 5.4) }) c.Oval(green, 16 + s * x, y, 1.9, 1.5, s * 30);
                }
                break;
        }
        return c.Finish();
    }
}
