using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Oberflächen von Lore und Grubenlok (<see cref="WagonTiles"/>, Kacheln 32–63 der Gruppe „Lorenbahn“).</summary>
public static partial class TextureAtlas
{
    /// <summary>Blech, das Jahre im Schacht stand: grau, stumpf, mit rotbraunen Nestern.</summary>
    private static readonly MetalLook TubLook = new((92, 92, 91), (70, 70, 70), (112, 76, 54), 0.13);
    private static readonly MetalLook ScouredLook = new((112, 109, 104), (86, 83, 79), (108, 78, 58), 0.08);
    private static readonly MetalLook BoilerLook = new((62, 68, 75), (47, 52, 57), (92, 72, 58), 0.05);
    private static readonly MetalLook SootLook = new((46, 45, 45), (36, 36, 37), (76, 60, 50), 0.05);
    private static readonly MetalLook GreaseLook = new((66, 65, 63), (48, 47, 45), (70, 58, 48), 0.06);
    private static readonly (int R, int G, int B) TankGreen = (66, 88, 68), BeamRed = (134, 60, 46);

    private static Texel? WagonsTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 23100 + k * 173;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case WagonTiles.Sheet: return Dented(seed, px, py, TubLook, 1);
            case WagonTiles.SheetIn: // Schrammen von oben nach unten, wo die Ladung hinausrutscht
                return Rolled(seed, py, px, ScouredLook, Value(seed + 3, x, y, 16) * 16, 0.9);
            case WagonTiles.Rim:
                return Rolled(seed, px, py, TubLook with { Crusted = 0.08 }, 16);
            case WagonTiles.Strip: return Rolled(seed, px, py, TubLook with { Crusted = 0.05 }, 9, 0.4);
            case WagonTiles.Beam:
                return BoatGrain(seed, x, y, px, py, n, (94, 74, 54), 22, 0.1);
            case WagonTiles.BeamEnd:
            {
                var c = BoatLogEnd(seed, x, y, n);
                return Rgb(c.R * 0.62, c.G * 0.6, c.B * 0.58);
            }
            case WagonTiles.Wheel: return Rolled(seed, px, py, CastLook with { Crust = (104, 76, 58), Crusted = 0.06 }, 12, 0.3);
            case WagonTiles.Tread: return Rolled(seed, px, py, SteelLook, -30, 0.6);
            case WagonTiles.Axle: return Rolled(seed, px, py, GreaseLook, 0, 0.8);
            case WagonTiles.Lagging: // Blech in Schüssen, alle vier Blockpixel eine Naht
            {
                int row = py & 15;
                return Rolled(seed + (py >> 4), px, py, BoilerLook, row == 0 ? -22 : row == 1 ? 12 : 0, 0.55);
            }
            case WagonTiles.Soot: return Rolled(seed, px, py, SootLook, 0, 0.5);
            case WagonTiles.Green: return Lacquer(seed, px, py, TankGreen, 0.42);
            case WagonTiles.GreenStrip: return Lacquer(seed, px, py, TankGreen, 0.3, -7);
            case WagonTiles.Red: return Lacquer(seed, px, py, BeamRed, 0.55);
            case WagonTiles.Brass: return Rolled(seed, px, py, BrassLook with { Crusted = 0.05 }, -12, 0.6);
            case WagonTiles.Rod: return Rolled(seed, px, py, SteelLook, -14, 0.5);
            case WagonTiles.Glow:
            {
                double heat = 0.62 + Value(seed, x, y, 8) * 0.34 + Value(seed + 1, x, y, 4) * 0.2 + n * 0.07;
                return heat < 0.36 ? Tone((92, 34, 20), n * 8) : Rgb(168 + heat * 96, 44 + heat * heat * 176, 12 + heat * heat * heat * 92);
            }
            case WagonTiles.Coal: // Brocken mit glänzenden Bruchflächen
            {
                var (d1, d2, id, cx, cy) = Cells(seed, x, y, 8);
                double facet = (Hashing.Unit(seed, id, 0, 2) - 0.5) * 30 + (cx - x + cy - y) * 3.2, gap = d2 - d1 < 0.8 ? -20 : 0;
                return Rgb(46 + facet + gap + n * 6, 46 + facet + gap + n * 6, 50 + facet + gap + n * 6);
            }
            case WagonTiles.Floor: // Bretter, von Kohle geschwärzt
            {
                int board = py >> 3, row = py & 7;
                var c = BoatGrain(seed + board * 5, x, y, px, py, n, (118, 96, 70), 22, 0.06);
                double light = (Hashing.Unit(seed + 21, board, 0, 3) - 0.5) * 20 + (row == 7 ? -52 : row == 0 ? 10 : 0) + System.Math.Min(0, Fbm(seed + 9, x, y, 16)) * 70;
                return Rgb(c.R + light, c.G + light, c.B + light);
            }
            case WagonTiles.Dial: return DialTexel(x - 16, y - 16, n);
            case WagonTiles.Lens: // brennender Docht hinter gewölbtem Glas
            {
                double r = System.Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16)) / 16;
                return Rgb(255 - r * 14 + n * 3, 226 - r * 52 + n * 3, 150 - r * 74 + n * 3);
            }
            case WagonTiles.LensOff:
            {
                double r = System.Math.Sqrt((x - 12) * (x - 12) + (y - 11) * (y - 11)) / 16;
                return Rgb(128 - r * 26 + n * 4, 134 - r * 24 + n * 4, 128 - r * 22 + n * 4);
            }
            case WagonTiles.Patch: return Dented(seed, px, py, new((118, 84, 62), (96, 72, 56), (84, 80, 76), 0.12), 0.8);
            case WagonTiles.Rubble:
            {
                var (d1, d2, id, cx, cy) = Cells(seed, x, y, 8);
                double facet = (Hashing.Unit(seed, id, 0, 2) - 0.5) * 34 + (cx - x + cy - y) * 3.4 + (d2 - d1 < 0.8 ? -26 : 0) + n * 7;
                return Rgb(120 + facet, 113 + facet, 102 + facet);
            }
            case WagonTiles.Water: return Rgb(86 + n * 4, 128 + n * 4, 140 + n * 4);
            case WagonTiles.Glass: return Rgb(58 + n * 4 + (px & 15) * 1.2, 66 + n * 4 + (px & 15) * 1.2, 66 + n * 4 + (px & 15) * 1.2);
            case WagonTiles.Needle: return Rgb(38 + n * 4, 30 + n * 4, 28 + n * 4);
            default: return null;
        }
    }

    /// <summary>
    /// Blech, das von innen Stöße abbekam: weite, weiche Beulen (oben links hell, unten rechts dunkel), dazu Rost in Nestern und Fahnen nach unten.
    /// </summary>
    private static Texel Dented(int seed, int px, int py, MetalLook m, double deep)
    {
        double x = px + 0.5, y = py + 0.5, wx = x + Value(seed + 10, x, y, 8) * 1.6, wy = y + Value(seed + 9, x, y, 8) * 1.6;
        var (d1, d2, id, cx, cy) = Cells(seed + 11, wx, wy, 16);
        double bowl = System.Math.Clamp((d2 - d1) / 5, 0, 1), light = deep * (wx - cx + (wy - cy)) * 2.2 * bowl + (Hashing.Unit(seed, id, 0, 5) - 0.5) * 9;
        light += (Hashing.Unit(seed, px, py, 1) - 0.5) * 9 + Value(seed + 12, x, y, 4) * 6;
        double scratch = Hashing.Unit(seed, Wrap(py + px / 4, 32), px / 8, 3);
        if (scratch < 0.025) light += 16; else if (scratch > 0.985) light -= 14;
        var c = Blend(m.Body, m.Dull, 0.4 + Fbm(seed + 13, x, y, 16) * 1.2);
        double run = Hashing.Unit(seed, px, 0, 6), streak = run < 0.14 ? 0.28 * (1 - Wrap(py - (int)(run * 220), 32) / 32.0) : 0;
        double rust = System.Math.Clamp((Fbm(seed + 14, x, y, 16) + Value(seed + 15, x, y, 4) * 0.16 - 0.34 + m.Crusted) * 3, 0, 0.7) + streak;
        return MetalLit(Blend(c, m.Crust, System.Math.Min(rust, 0.8)), light);
    }

    /// <summary>Druckmesser: helles Blatt mit Strichen über drei Viertel des Kreises, das letzte Stück rot.</summary>
    private static Texel DialTexel(double dx, double dy, double n)
    {
        double r = System.Math.Sqrt(dx * dx + dy * dy), angle = System.Math.Atan2(dx, -dy) * 180 / System.Math.PI; // 0 oben, nach rechts gezählt
        if (r > 14.5) return Rgb(70 + n * 4, 60 + n * 4, 40 + n * 4);
        bool scale = System.Math.Abs(angle) <= 136, tick = scale && r is > 9.5 and < 13 && System.Math.Abs(System.Math.IEEERemainder(angle, 27)) < 4.6;
        if (tick) return angle > 95 ? Rgb(150, 44, 34) : Rgb(48, 44, 40);
        return Rgb(214 + n * 4 - r * 1.4, 206 + n * 4 - r * 1.6, 180 + n * 4 - r * 2);
    }
}
