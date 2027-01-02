using Selfcraft.Core.Content;
using T = Selfcraft.Core.Content.PreserveTiles;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Die Oberflächen des Pakets Preserves (<see cref="PreserveTiles"/>), 32 × 32. Auf den Modellen liegen sie doppelt fein: 4 Bildpunkte je Pixel.</summary>
public static partial class TextureAtlas
{
    /// <summary>Saft und Stück je Füllung.</summary>
    private static readonly ((double R, double G, double B) Juice, (double R, double G, double B) Piece)[] FillColors =
    [
        ((118, 16, 26), (186, 34, 42)), ((176, 92, 26), (226, 124, 38)), ((196, 156, 62), (232, 200, 104)), ((120, 132, 60), (126, 156, 64)), ((66, 24, 62), (104, 48, 104)), ((188, 180, 138), (228, 220, 186)),
        ((98, 66, 38), (150, 110, 70)), ((132, 80, 58), (168, 108, 84)), ((112, 62, 32), (150, 92, 54)), ((142, 110, 48), (126, 142, 62)), ((208, 188, 146), (226, 208, 168)), ((192, 142, 56), (214, 168, 84)),
        ((122, 14, 28), (150, 26, 38)), ((196, 124, 34), (216, 150, 54)), ((62, 18, 58), (88, 32, 80)),
    ];

    internal static Texel PreserveTexel(int k, int x, int y)
    {
        int seed = 12250 + k * 23;
        double n = Speck(seed, x, y, 1), soft = Value(seed + 1, x + 0.5, y + 0.5, 8), wide = Value(seed + 2, x + 0.5, y + 0.5, 16);
        if (k < T.Cloudy) return Filling(k, x, y, 0);
        if (k < T.Label) return Filling(k - T.Cloudy, x, y, 1);
        if (k < T.Spoiled) return PrintedLabel(k - T.Label, x, y, n);
        switch (k)
        {
            case T.Spoiled: // grau und trüb, grünliche Schlieren, dunkle Nester
                return soft > 0.45 ? LsTone(74, 82, 54, 1 + n * 0.1) : LsTone(128 + wide * 16, 124 + wide * 12, 88, 1 + n * 0.06 + soft * 0.14);
            case T.Mold: // flaumige Inseln, in der Mitte blaugrün, am Rand weiß
            {
                double patch = soft * 0.75 + wide * 0.5;
                return patch > 0.28 ? LsTone(96, 128, 112, 1 + n * 0.14) : patch > 0.06 ? LsTone(202, 208, 190, 1 + n * 0.08) : LsTone(122, 120, 84, 1 + n * 0.08);
            }
            case T.Foam:
                return n > 0.3 ? LsTone(238, 234, 214, 1) : LsTone(208, 200, 170, 1 + n * 0.12 + soft * 0.1);
            case T.Gum: // roter Gummi, matt, mit dem feinen Grat der Form
                return LsTone(176, 62, 40, 1 + n * 0.04 + soft * 0.06 + (y % 8 == 0 ? 0.1 : 0));
            case T.Tin: // Weißblech: Zinnblumen, lange helle Schlieren quer zum Walzen
            {
                double bloom = Value(seed + 4, x * 0.6 + y * 0.35, y * 1.1, 6);
                return LsTone(186, 190, 194, 1 + bloom * 0.12 + n * 0.025 + (x % 16 == 15 ? -0.1 : 0));
            }
            case T.TinLid: // gedrückte Ringe um die Mitte
            {
                double r = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5)), ring = System.Math.Sin(r * 1.35);
                return LsTone(184, 188, 192, 1 + ring * 0.09 + n * 0.02);
            }
            case T.Rust:
                return soft > 0.2 ? LsTone(134, 74, 42, 1 + n * 0.16) : LsTone(162, 158, 152, 1 + n * 0.08);
            case T.Cork: // gepresste Rinde mit dunklen Poren
                return n > 0.42 ? LsTone(112, 74, 44, 1) : LsTone(194, 148, 98, 1 + n * 0.07 + soft * 0.09);
            case T.Wax: // Bienenwachs, in Läufern erstarrt
                return LsTone(222, 178, 84, 1 + n * 0.02 + Value(seed + 5, x + 0.5, y * 0.3, 5) * 0.1);
            case T.Copper: // poliertes Kupfer mit Hammerspuren
            {
                double hx = x % 8 - 3.5, hy = (y + x / 8 * 4) % 8 - 3.5;
                return LsTone(196, 112, 72, 1 + n * 0.03 + soft * 0.06 + (hx + hy < -2 ? 0.07 : hx + hy > 3 ? -0.08 : 0));
            }
            case T.Iron: // Guss, schwarz emailliert, mit Sprenkeln
                return n > 0.485 ? LsTone(96, 103, 114, 1) : LsTone(58, 64, 74, 1 + n * 0.06 + soft * 0.06);
            case T.Gauge: // Zifferblatt: weiß, Striche im Bogen, oben rechts rot
            {
                double dx = x - 15.5, dy = y - 15.5, r = System.Math.Sqrt(dx * dx + dy * dy), turn = System.Math.Atan2(dx, -dy) * 180 / System.Math.PI;
                if (r > 14) return LsTone(178, 142, 68, 1 + n * 0.06);
                bool tick = System.Math.Abs(turn) < 130 && r > 10.5 && System.Math.Abs(((turn + 360) % 20) - 10) > 7.4;
                if (r > 8.5 && turn is > 70 and < 130) return LsTone(196, 44, 36, 1);
                return tick ? LsTone(38, 36, 34, 1) : LsTone(238, 234, 220, 1 + n * 0.02);
            }
            case T.Water:
                return LsTone(92, 134, 146, 1 + soft * 0.1 + n * 0.03);
            case T.Boil: // wallt: helle Blasen in Ringen
            {
                double bubble = Blob(seed, x, y, 8, out double edge);
                return bubble > 0 ? LsTone(190, 214, 216, edge < 0.3 ? 1.12 : 0.94) : LsTone(128, 164, 172, 1 + soft * 0.14);
            }
            case T.Paper:
                return n > 0.47 ? LsTone(208, 194, 158, 1) : LsTone(232, 222, 194, 1 + n * 0.03 + soft * 0.04);
        }
        return LsTone(200, 200, 200, 1);
    }

    /// <summary>Runde Stücke in einem versetzten Raster: über null im Stück; <paramref name="edge"/> ist 0 am Rand und 1 in der Mitte.</summary>
    private static double Blob(int seed, int x, int y, int cell, out double edge)
    {
        double best = -1;
        for (int cy = y / cell - 1; cy <= y / cell + 1; cy++)
        for (int cx = x / cell - 1; cx <= x / cell + 1; cx++)
        {
            int wx = (cx + 64) % (32 / cell), wy = (cy + 64) % (32 / cell); // die Kachel setzt sich fort
            double mx = (cx + 0.5 + (wy % 2) * 0.5 - 0.25 + (Gen.Hashing.Unit(seed, wx, wy, 1) - 0.5) * 0.3) * cell, my = (cy + 0.5 + (Gen.Hashing.Unit(seed, wx, wy, 2) - 0.5) * 0.3) * cell;
            double r = cell * (0.44 + Gen.Hashing.Unit(seed, wx, wy, 3) * 0.1), d = System.Math.Sqrt((x + 0.5 - mx) * (x + 0.5 - mx) + (y + 0.5 - my) * (y + 0.5 - my));
            best = System.Math.Max(best, 1 - d / r);
        }
        edge = System.Math.Max(0, best);
        return best;
    }

    /// <summary>Eine Füllung hinter Glas: Stücke im Saft; Gerichte und Marmelade feiner gekörnt. <paramref name="cloudy"/> nimmt ihr die Farbe.</summary>
    private static Texel Filling(int fill, int x, int y, double cloudy)
    {
        int seed = 12300 + fill * 31;
        var ((jr, jg, jb), (pr, pg, pb)) = FillColors[fill];
        double n = Speck(seed, x, y, 1), soft = Value(seed + 1, x + 0.5, y + 0.5, 8);
        double part = Blob(seed, x, y, fill is T.Stew or T.Greens ? 8 : fill == T.Porridge ? 4 : 8, out double edge), k = 1 + n * 0.05 + soft * 0.06;
        bool inside = part > 0;
        switch (fill)
        {
            case T.Jam or T.JamGold or T.JamViolet: // dick und glänzend, mit Kernen
                inside = soft > 0.2;
                if (n > 0.47) (jr, jg, jb, inside) = (jr * 0.5 + 110, jg * 0.5 + 90, jb * 0.5 + 40, false);
                break;
            case T.Soup: // Brühe mit wenigen Fettaugen
                inside = part > 0.55;
                break;
            case T.Greens when Gen.Hashing.Unit(seed, x / 8, y / 8, 7) < 0.45: // Möhre zwischen Kraut
                (pr, pg, pb) = (216, 118, 44);
                break;
            case T.Green: // geschnittenes Kraut: lange Streifen
                inside = System.Math.Sin((y + System.Math.Sin(x * 0.4) * 2.2 + soft * 3) * 1.25) > -0.2;
                edge = 0.5;
                break;
            case T.Orange when inside && edge is > 0.45 and < 0.62: // das Mark der Scheibe
                k *= 0.88;
                break;
            case T.Meat or T.Stew when inside && System.Math.Abs(Value(seed + 3, x + y * 0.6, y, 5)) < 0.09: // Fettfasern
                (pr, pg, pb) = (pr * 0.6 + 86, pg * 0.6 + 78, pb * 0.6 + 66);
                break;
        }
        var (r, g, b) = inside ? (pr, pg, pb) : (jr, jg, jb);
        if (inside) k *= 0.86 + System.Math.Min(edge, 0.5) * 0.44 + (edge is > 0.35 and < 0.7 && (x + y) % 8 < 2 && fill is T.Red or T.Violet ? 0.16 : 0);
        if (cloudy > 0) // milchiger Saft, alles verwaschen
        {
            double milk = (inside ? 0.34 : 0.62) * cloudy;
            (r, g, b) = (r + (186 - r) * milk, g + (176 - g) * milk, b + (142 - b) * milk);
        }
        return LsTone(r, g, b, k);
    }

    /// <summary>Etikett: oben und unten ein Band in der Farbe des Inhalts, dazwischen Papier mit einem Bild davon und zwei Zeilen Schrift. Alle 16 Bildpunkte beginnt es neu.</summary>
    private static Texel PrintedLabel(int fill, int x, int y, double n)
    {
        var (_, (r, g, b)) = FillColors[fill];
        int row = y % 16, col = x % 16;
        if (row is 0 or 1 or 14 or 15) return LsTone(r, g, b, 0.94 + n * 0.05);
        if (row is 2 or 13) return LsTone(r * 0.5, g * 0.5, b * 0.5, 1);
        double dx = col - 4.5, dy = row - 7.5, d = dx * dx + dy * dy;
        if (d < 12) return LsTone(r, g, b, d < 3 ? 1.18 : d > 8 ? 0.8 : 1);
        if (row is 3 or 4 && col is 5 or 6) return LsTone(70, 104, 46, 1); // Stiel und Blatt
        if (row is 6 or 9 && col is > 9 and < 15) return LsTone(64, 54, 44, 1);
        return LsTone(236, 226, 198, 1 + n * 0.03);
    }
}
