using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bilder aus Vintage-Treue 8, Teil 3: Reis, Maniok, Ananas, Kürbis, Fenchel und Süßholz in jeder ihrer Stufen (gezeichnet nach dem
/// Anteil des Wachstums), Kürbisranken, der Kürbis am Boden und die neuen Gegenstände. Farben nach dem Aussehen in Vintage Story.
/// </summary>
public static partial class TextureAtlas
{
    private static (byte R, byte G, byte B, byte A) CropsPixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            case >= BlockRegistry.TileRice0 and < BlockRegistry.TileRice0 + 10:
                return RicePixel(tile - BlockRegistry.TileRice0, 10, x, y, n);
            case >= BlockRegistry.TileCassava0 and < BlockRegistry.TileCassava0 + 9:
                return CassavaPixel(tile - BlockRegistry.TileCassava0, 9, x, y, n);
            case >= BlockRegistry.TilePineapple0 and < BlockRegistry.TilePineapple0 + 16:
                return PineapplePixel(tile - BlockRegistry.TilePineapple0, x, y, n);
            case >= BlockRegistry.TilePumpkin0 and < BlockRegistry.TilePumpkin0 + 8:
                return PumpkinPlantPixel(tile - BlockRegistry.TilePumpkin0, 8, x, y, n);
            case >= BlockRegistry.TileFennel0 and < BlockRegistry.TileFennel0 + 9:
                return FennelPixel(tile - BlockRegistry.TileFennel0, 9, x, y, n);
            case >= BlockRegistry.TileLicorice0 and < BlockRegistry.TileLicorice0 + 9:
                return LicoricePixel(tile - BlockRegistry.TileLicorice0, 9, x, y, n);
            case >= BlockRegistry.TilePumpkinVine0 and < BlockRegistry.TilePumpkinVine0 + 5:
                return VinePixel(tile - BlockRegistry.TilePumpkinVine0, x, y, n);
            case BlockRegistry.TilePumpkinSide:
            {
                // orange mit senkrechten Rippen, oben und unten etwas dunkler
                int rib = x % 4;
                double edge = y is 0 or 15 ? -26 : y is 1 or 14 ? -12 : 0;
                return Shade(228, 128, 34, n * 8 + edge + (rib == 0 ? -34 : rib == 2 ? 10 : 0));
            }
            case BlockRegistry.TilePumpkinTop:
            {
                // von oben: Rippen zur Mitte, in der Mitte der Stiel
                double dx = x - 7.5, dy = y - 7.5, r = System.Math.Sqrt(dx * dx + dy * dy);
                if (r < 1.6) return Shade(92, 104, 46, n * 8);
                double a = System.Math.Atan2(dy, dx) * 8 / System.Math.PI;
                bool rib = System.Math.Abs(a - System.Math.Round(a)) < 0.12 && r > 2;
                return Shade(222, 124, 32, n * 8 + (rib ? -30 : 0) - r * 1.5);
            }

            // ---------------- Gegenstände ----------------
            case BlockRegistry.TileRiceItem:
                return Pile(tile, x, y, n, (236, 230, 212), (210, 200, 176), 0.3);
            case BlockRegistry.TileRiceSeeds:
                return Pile(tile, x, y, n, (196, 160, 92), (150, 118, 64), 0.3);
            case BlockRegistry.TileCassavaItem:
            case BlockRegistry.TileCassavaSoaked:
            case BlockRegistry.TileCassavaPeeled:
            {
                // zwei längliche Wurzeln, roh braun, eingeweicht dunkel, geschält weiß
                double a = Seg(x, y, 2, 5, 13, 10), b = Seg(x, y, 4, 11, 12, 13);
                double width = 2.2 - System.Math.Abs(x - 7.5) * 0.12;
                if (a > width && b > width * 0.85) return Clear;
                return tile switch
                {
                    BlockRegistry.TileCassavaItem => Shade(132, 88, 52, n * 12 + ((x + y) % 3 == 0 ? -16 : 0)),
                    BlockRegistry.TileCassavaSoaked => Shade(104, 74, 50, n * 10 + ((x + y) % 3 == 0 ? -12 : 0)),
                    _ => Shade(238, 232, 214, n * 8 + (x % 4 == 0 ? -10 : 0)),
                };
            }
            case BlockRegistry.TileCassavaSeeds:
                // Stecklinge: drei kurze Stängelstücke mit Knoten
                if (Seg(x, y, 3, 12, 11, 4) <= 1.1 || Seg(x, y, 5, 14, 13, 6) <= 1.1 || Seg(x, y, 2, 8, 8, 2) <= 1.0)
                    return Shade(150, 104, 70, n * 10 + ((x + y) % 4 == 0 ? -26 : 0));
                return Clear;
            case BlockRegistry.TilePineappleItem:
            {
                // goldene Frucht mit Rautenmuster, oben die grüne Krone
                double dx = (x - 7.5) / 4.6, dy = (y - 10) / 5.4;
                if (dx * dx + dy * dy <= 1) return Shade(214, 164, 52, n * 8 + ((x + y) % 3 == 0 || (x - y + 32) % 3 == 0 ? -30 : 0));
                if (y <= 5 && (Seg(x, y, 7.5, 5, 4, 0) <= 0.7 || Seg(x, y, 8, 5, 8, 0) <= 0.7 || Seg(x, y, 8.5, 5, 12, 0.5) <= 0.7))
                    return Shade(80, 136, 70, n * 10);
                return Clear;
            }
            case BlockRegistry.TilePineappleSlice:
            {
                // Ring: gelbes Fruchtfleisch, harte Mitte, goldbrauner Rand
                double r = System.Math.Sqrt((x - 7.5) * (x - 7.5) + (y - 7.5) * (y - 7.5));
                if (r > 6.8) return Clear;
                if (r > 5.8) return Shade(176, 124, 44, n * 8);
                if (r < 1.6) return Shade(232, 216, 150, n * 6);
                return Shade(246, 214, 86, n * 8 + ((int)(System.Math.Atan2(y - 7.5, x - 7.5) * 4) % 2 == 0 ? 6 : -6));
            }
            case BlockRegistry.TilePineappleSeeds:
                // Krone: spitze, graugrüne Blätter
                if (Seg(x, y, 8, 14, 3, 3) <= 0.8 || Seg(x, y, 8, 14, 8, 1) <= 0.8 || Seg(x, y, 8, 14, 13, 3) <= 0.8
                    || Seg(x, y, 8, 14, 1, 9) <= 0.7 || Seg(x, y, 8, 14, 15, 9) <= 0.7)
                    return Shade(96, 140, 88, n * 10);
                return y >= 13 && System.Math.Abs(x - 8) <= 2 ? Shade(170, 130, 60, n * 8) : Clear;
            case BlockRegistry.TilePumpkinItem:
            {
                double dx = (x - 7.5) / 6.8, dy = (y - 9.5) / 5.4;
                if (dx * dx + dy * dy <= 1) return Shade(228, 128, 34, n * 8 + (System.Math.Abs(x - 7.5) % 3 < 0.6 ? -28 : 0) - (y - 9.5) * 1.5);
                return x is 7 or 8 && y is >= 2 and <= 4 ? Shade(96, 104, 48, n * 8) : Clear;
            }
            case BlockRegistry.TilePumpkinSlice:
            {
                // Spalte: orange Schale außen, gelbes Fleisch, Kerne innen
                double r = System.Math.Sqrt((x - 7.5) * (x - 7.5) + (y - 14) * (y - 14));
                if (y > 14 || r > 11 || System.Math.Abs(x - 7.5) > (14 - y) * 0.55 + 0.5) return Clear;
                if (r > 9.5) return Shade(214, 112, 30, n * 8);
                if (r < 4 && (x + y) % 3 == 0) return Shade(236, 222, 170, 0);
                return Shade(244, 168, 60, n * 8);
            }
            case BlockRegistry.TilePumpkinSeeds:
                if (Hashing.Unit(881, x / 2, y / 3, 0) > 0.32) return Clear;
                return (x + y) % 2 == 0 ? Shade(236, 226, 182, n * 6) : Shade(214, 202, 156, n * 6);
            case BlockRegistry.TileFennelItem:
            {
                // weiße Knolle, oben grüne Stängel mit Fiederblatt
                double dx = (x - 7.5) / 5.0, dy = (y - 11.5) / 3.8;
                if (dx * dx + dy * dy <= 1) return Shade(226, 234, 200, n * 8 + (x % 3 == 0 ? -12 : 0));
                if (y < 9 && (Seg(x, y, 6, 9, 4, 1) <= 0.7 || Seg(x, y, 8, 9, 8, 0) <= 0.7 || Seg(x, y, 10, 9, 12, 1) <= 0.7))
                    return Shade(120, 176, 80, n * 10);
                if (y < 5 && Hashing.Unit(882, x, y, 0) < 0.35) return Shade(110, 168, 74, n * 10);
                return Clear;
            }
            case BlockRegistry.TileFennelSeeds:
                return Pile(tile, x, y, n, (132, 138, 84), (98, 104, 62), 0.35);
            case BlockRegistry.TileLicoriceItem:
                // gelbbraune Wurzelstücke
                if (Seg(x, y, 2, 12, 13, 3) <= 1.2 || Seg(x, y, 3, 6, 14, 11) <= 1.0)
                    return Shade(176, 132, 72, n * 10 + ((x + y) % 4 == 0 ? -22 : 0));
                return Clear;
            case BlockRegistry.TileLicoriceSeeds:
                return Pile(tile, x, y, n, (96, 70, 46), (70, 50, 34), 0.3);
            default:
                return FindsPixel(tile, x, y, n, n2); // Vintage-Treue 8, Teil 5
        }
    }

    /// <summary>Reis: schmale Halme, ab der Mitte überhängende Rispen, reif goldgelb.</summary>
    private static (byte R, byte G, byte B, byte A) RicePixel(int stage, int stages, int x, int y, double n)
    {
        double t = stage / (stages - 1.0);
        bool ripe = stage == stages - 1;
        foreach (var (cx, lean) in new[] { (3, -1.0), (5, 0.5), (7, -0.5), (8, 1.0), (10, 0.0), (12, 1.5) })
        {
            double h = 3 + t * 10 + (cx % 3) * 0.6;
            if (Seg(x, y, cx, 16, cx + lean, 16 - h) <= 0.55)
                return ripe ? Shade(176, 164, 84, n * 10) : t > 0.7 ? Shade(124, 160, 70, n * 10) : Shade(86, 150, 62, n * 10);
            if (t >= 0.55 && Seg(x, y, cx + lean, 16 - h, cx + lean + 2, 16 - h + 2 + t * 2) <= 0.75)
                return ripe ? Shade(222, 188, 92, n * 10) : Shade(164, 176, 92, n * 10);
        }
        return Clear;
    }

    /// <summary>Maniok: dünner, rötlicher Stängel mit gefingerten Blättern, wächst über einen Block hinaus (hier bis an den Rand).</summary>
    private static (byte R, byte G, byte B, byte A) CassavaPixel(int stage, int stages, int x, int y, double n)
    {
        double t = stage / (stages - 1.0);
        double h = 3 + t * 12.5;
        double top = 16 - h;
        // Blattbüschel an den Knoten: Finger strahlen schräg nach oben und zur Seite
        for (int k = 0; k < 1 + (int)(t * 3); k++)
        {
            double ny = top + k * 3.2, nx = 7.5 + (k % 2 == 0 ? 0 : (k % 4 == 1 ? 1.5 : -1.5));
            double len = 2.5 + t * 2.5 - k * 0.4;
            for (int f = 0; f < 5; f++)
            {
                double a = (-150 + f * 30) * System.Math.PI / 180;
                if (Seg(x, y, nx, ny, nx + System.Math.Cos(a) * len, ny + System.Math.Sin(a) * len * 0.8 + 1) <= 0.6)
                    return Shade(58, 124, 52, n * 12 + (f % 2 == 0 ? 6 : -6));
            }
        }
        if (Seg(x, y, 7.5, 16, 7.5, top) <= 0.6) return Shade(150, 84, 70, n * 8);
        return Clear;
    }

    /// <summary>Ananas: Rosette aus spitzen Blättern; ab Stufe 11 eine rote Blüte, dann die grüne und reif die goldene Frucht.</summary>
    private static (byte R, byte G, byte B, byte A) PineapplePixel(int stage, int x, int y, double n)
    {
        double t = stage / 15.0;
        double len = 2.5 + System.Math.Min(1, t * 1.6) * 6;
        double fruitTop = 16 - len * 0.55 - 5;
        if (stage >= 10)
        {
            // Frucht auf dem Stiel in der Mitte
            double size = stage == 10 ? 1.4 : 1.6 + (stage - 11) * 0.45;
            double cy = fruitTop + 3, dx = (x - 7.5) / (size * 0.8), dy = (y - cy) / size;
            if (dx * dx + dy * dy <= 1)
                return stage == 15 ? Shade(214, 164, 52, n * 8 + ((x + y) % 3 == 0 ? -28 : 0))
                    : stage <= 11 ? Shade(206, 70, 96, n * 10) : Shade(112, 146, 70, n * 8 + ((x + y) % 3 == 0 ? -18 : 0));
            if (stage >= 13 && y < cy - size && y >= cy - size - 3 && System.Math.Abs(x - 7.5) <= (cy - size - y) * 0.7 + 0.6)
                return Shade(86, 140, 78, n * 10);
            if (x is 7 or 8 && y > cy && y <= 16 - len * 0.4) return Shade(96, 130, 70, n * 8);
        }
        foreach (double deg in new[] { -170.0, -145, -120, -100, -80, -60, -35, -10 })
        {
            double a = deg * System.Math.PI / 180, l = len * (0.75 + 0.25 * System.Math.Abs(System.Math.Sin(a)));
            if (Seg(x, y, 7.5, 15.5, 7.5 + System.Math.Cos(a) * l, 15.5 + System.Math.Sin(a) * l) <= 0.62)
                return Shade(96, 140, 92, n * 10 + ((int)deg % 20 == 0 ? 8 : -6));
        }
        return Clear;
    }

    /// <summary>Kürbis-Mutterpflanze: breite, gelappte Blätter dicht am Boden, in der Mitte der Stufen gelbe Blüten.</summary>
    private static (byte R, byte G, byte B, byte A) PumpkinPlantPixel(int stage, int stages, int x, int y, double n)
    {
        double t = stage / (stages - 1.0);
        double spread = 2 + t * 5.5, h = 2 + t * 6;
        if (stage is >= 2 and <= 6 && (x == 4 && y == (int)(16 - h * 0.6) || x == 11 && y == (int)(16 - h * 0.8)))
            return Shade(246, 196, 40, 0);
        foreach (var (lx, ly) in new[] { (-0.6, 0.35), (0.6, 0.45), (0.0, 0.9), (-0.9, 0.0), (0.9, 0.1) })
        {
            double cx = 7.5 + lx * spread, cy = 16 - ly * h - 1.5, r = 1.6 + t * 1.8;
            double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
            if (dx * dx + dy * dy <= r * r) return Shade(stage == stages - 1 ? 92 : 66, stage == stages - 1 ? 116 : 128, 48, n * 12 + ((x + y) % 4 == 0 ? 10 : 0));
        }
        if (Seg(x, y, 7.5, 16, 7.5, 16 - h * 0.9) <= 0.5) return Shade(96, 136, 60, n * 8);
        return Clear;
    }

    /// <summary>Fenchel: fein gefiederte, hellgrüne Wedel, ab der Mitte eine weiße Knolle, reif gelbe Dolden.</summary>
    private static (byte R, byte G, byte B, byte A) FennelPixel(int stage, int stages, int x, int y, double n)
    {
        double t = stage / (stages - 1.0);
        double h = 3 + t * 11;
        if (t >= 0.45)
        {
            double size = 1.5 + (t - 0.45) * 4;
            double dx = (x - 7.5) / size, dy = (y - (15.5 - size * 0.6)) / (size * 0.7);
            if (dx * dx + dy * dy <= 1) return Shade(224, 234, 196, n * 8 + (x % 2 == 0 ? -8 : 0));
        }
        if (stage == stages - 1 && y <= 16 - h + 2 && System.Math.Abs(x - 7.5) <= 4 && Hashing.Unit(891, x, y, 0) < 0.45)
            return Shade(232, 210, 70, n * 8);
        foreach (double end in new[] { 3.0, 6, 9.5, 12.5 })
            if (Seg(x, y, 7.5, 15, end, 16 - h) <= 0.5) return Shade(120, 176, 84, n * 8);
        // feine Fiedern neben den Stängeln
        if (16 - y <= h && System.Math.Abs(x - 7.5) <= 1 + (16 - y) * 0.45 && (x + y) % 2 == 0 && Hashing.Unit(892, x, y, stage) < 0.55)
            return Shade(132, 190, 92, n * 10);
        return Clear;
    }

    /// <summary>Süßholz: Busch mit gefiederten Blättern, ab zwei Dritteln blauviolette Blütenähren, reif braune Hülsen.</summary>
    private static (byte R, byte G, byte B, byte A) LicoricePixel(int stage, int stages, int x, int y, double n)
    {
        double t = stage / (stages - 1.0);
        double h = 3 + t * 10;
        bool ripe = stage == stages - 1;
        foreach (var (ex, lean) in new[] { (3.5, -1.0), (7.5, 0.0), (11.5, 1.0) })
        {
            double topY = 16 - h * (ex == 7.5 ? 1 : 0.8), topX = ex + lean;
            if (Seg(x, y, 7.5, 16, topX, topY) <= 0.5) return Shade(96, 120, 60, n * 8);
            // Fiederblättchen paarweise links und rechts entlang des Stängels
            double f = (16 - y) / h;
            if (f > 0.25 && f <= 1 && y >= topY)
            {
                double sx = 7.5 + (topX - 7.5) * ((16 - y) / (16 - topY));
                if (System.Math.Abs(System.Math.Abs(x - sx) - 1.3) < 0.6 && y % 2 == 0) return Shade(84, 138, 66, n * 10);
            }
            if (t >= 0.65 && Seg(x, y, topX, topY, topX, topY + 2.5) <= 0.8)
                return ripe ? Shade(118, 82, 52, n * 8) : Shade(130, 110, 196, n * 10);
        }
        return Clear;
    }

    /// <summary>Kürbisranke am Boden: jung klein, dann breiter; blühend mit gelben Blüten, verwelkt braun.</summary>
    private static (byte R, byte G, byte B, byte A) VinePixel(int stage, int x, int y, double n)
    {
        double size = stage switch { 0 => 0.45, 1 => 0.7, _ => 1 };
        bool withered = stage == 4;
        if (stage == 3 && (x, y) is (4, 10) or (11, 11) or (8, 9) or (5, 11) or (12, 10)) return Shade(250, 196, 36, 0);
        foreach (var (cx, cy, r) in new[] { (5.0, 12.5, 2.6), (10.5, 12.0, 2.8), (8.0, 10.5, 2.2), (3.0, 14.5, 1.8), (13.0, 14.0, 1.8) })
        {
            double dx = x + 0.5 - (7.5 + (cx - 7.5) * size), dy = y + 0.5 - (16 - (16 - cy) * size), rr = r * size;
            if (dx * dx + dy * dy <= rr * rr)
                return withered ? Shade(132, 104, 58, n * 10) : Shade(70, 132, 50, n * 12 + ((x + y) % 3 == 0 ? 8 : 0));
        }
        if (Seg(x, y, 1, 15, 14, 14.5) <= 0.5 * size + 0.1) return withered ? Shade(120, 96, 56, n * 6) : Shade(98, 140, 62, n * 6);
        return Clear;
    }
}
