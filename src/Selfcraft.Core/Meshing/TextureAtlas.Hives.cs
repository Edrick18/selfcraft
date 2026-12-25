using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Bienenstöcke (<see cref="Hives"/>): Waben in ihren Zuständen, Wachs, Honig, rohes Brett, Deckelblech und der Kessel der Honigschleuder.</summary>
public static partial class TextureAtlas
{
    /// <summary>So viele Zellen hat eine Kachel quer und hoch: sechseckig, versetzt.</summary>
    private const int CombAcross = 8, CombUp = 8;

    /// <summary>Wo in seiner Zelle ein Bildpunkt liegt: 0 in der Mitte, 1 auf der Wand; dazu die Nummer der Zelle und wie hoch er darin sitzt (−1 oben, 1 unten).</summary>
    private static (double Wall, int Cell, double High) CombAt(double x, double y)
    {
        const double w = 32.0 / CombAcross, h = 32.0 / CombUp;
        double best = double.MaxValue, second = double.MaxValue, high = 0;
        int cell = 0;
        int row = (int)System.Math.Floor(y / h);
        for (int r = row - 1; r <= row + 1; r++)
        {
            double off = (Wrap(r, 2) == 0 ? 0 : 0.5) * w;
            int col = (int)System.Math.Floor((x - off) / w);
            for (int c = col - 1; c <= col + 1; c++)
            {
                double dx = (x - off - (c + 0.5) * w) / w, dy = (y - (r + 0.5) * h) / h, d = System.Math.Sqrt(dx * dx + dy * dy);
                if (d < best) (second, best, cell, high) = (best, d, Wrap(r, CombUp) * 16 + Wrap(c, CombAcross), dy * 2);
                else if (d < second) second = d;
            }
        }
        return (1 - System.Math.Clamp((second - best) / 0.62, 0, 1), cell, high);
    }

    private static Texel? HivesTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        switch (k)
        {
            case Hives.TileBoard: return RawWood(9701, x, y, (192, 160, 114));
            case Hives.TileHole:
            {
                double v = Fbm(9711, x, y, 8) * 5;
                return Rgb(30 + v, 22 + v, 16 + v * 0.8);
            }
            case Hives.TileFoundation:
            {
                // gewalztes Wachs mit eingeprägten Zellböden
                var (wall, cell, high) = CombAt(x, y);
                double v = wall * 20 - high * 9 + (Hashing.Unit(9721, cell, 0, 1) - 0.5) * 6 + Fbm(9722, x, y, 16) * 7;
                return Rgb(226 + v * 0.6, 184 + v * 0.8, 86 + v);
            }
            case Hives.TileDrawn:
            {
                // leere Zellen: helle Wände, dunkle Tiefe; alte Zellen sind brauner
                var (wall, cell, high) = CombAt(x, y);
                double edge = System.Math.Clamp((wall - 0.34) / 0.4, 0, 1), age = Hashing.Unit(9731, cell, 0, 1) * 0.5 + 0.25 + Fbm(9732, x, y, 16) * 0.3;
                double deep = 92 - high * 26;
                return Rgb(Mix2(deep * 1.02, 224 - age * 34, edge), Mix2(deep * 0.68, 184 - age * 44, edge), Mix2(deep * 0.3, 104 - age * 44, edge));
            }
            case Hives.TileHoney:
            {
                // offene Zellen voll Honig, hier und da schon ein Deckel
                var (wall, cell, high) = CombAt(x, y);
                double edge = System.Math.Clamp((wall - 0.4) / 0.4, 0, 1);
                if (Hashing.Unit(9741, cell, 0, 1) < 0.24) return CapTexel(9742, x, y, wall, cell, high);
                double glint = high is < -0.3 and > -0.75 ? 46 : -high * 14, own = (Hashing.Unit(9743, cell, 0, 2) - 0.5) * 22;
                return Rgb(Mix2(206 + glint * 0.8 + own, 232, edge), Mix2(122 + glint + own, 178, edge), Mix2(22 + glint * 0.8, 84, edge));
            }
            case Hives.TileCapped:
            {
                var (wall, cell, high) = CombAt(x, y);
                return CapTexel(9751, x, y, wall, cell, high);
            }
            case Hives.TileFrameEnd:
            {
                double v = Fbm(9761, x, y, 8) * 13 + (Hashing.Unit(9762, px, py, 1) - 0.5) * 9;
                return Rgb(240 + v * 0.5, 222 + v * 0.8, 174 + v);
            }
            case Hives.TileTin: return Rolled(9771, px, py, TinLook with { Body = (158, 162, 160), Dull = (128, 131, 129), Crusted = 0.05 });
            case Hives.TileBrass: return Beaten(9775, px, py, CopperLook with { Crusted = 0.05 }, 6, 0.6);
            case Hives.TileKettle: return Beaten(9781, px, py, CopperLook with { Crusted = 0.03 }, 4, 0.8);
            case Hives.TileKettleIn: return Beaten(9785, px, py, TinLook, 0, 0.5);
            case Hives.TileWire: return Rolled(9791, px, py, TinLook with { Body = (178, 180, 178), Dull = (138, 140, 138) }, 0, 0.5);
            case Hives.TileHoneyTop:
            {
                double v = Fbm(9801, x, y, 16) * 16, glint = System.Math.Max(0, Value(9802, x, y, 8) - 0.45) * 90;
                return Rgb(212 + v + glint * 0.6, 134 + v + glint, 28 + v * 0.7 + glint);
            }
            case Hives.TileIron: return Beaten(9811, px, py, IronLook, 0, 0.7);
            case Hives.TileGrip: return RawWood(9821, x, y, (146, 98, 58));
            case Hives.TileBee:
            {
                // gelbbraun, mit dunklen Ringen quer
                double ring = py % 8 < 4 ? 0 : 1, v = (Hashing.Unit(9831, px, py, 1) - 0.5) * 16;
                return Rgb(Mix2(196, 52, ring) + v, Mix2(136, 34, ring) + v, Mix2(44, 20, ring) + v * 0.6);
            }
            default: return null;
        }
    }

    /// <summary>Gehobeltes Holz ohne Fugen, waagerecht gemasert: für schmale Leisten.</summary>
    private static Texel RawWood(int seed, double x, double y, (int R, int G, int B) c)
    {
        double bend = Value(seed + 1, x, y, 16) * 2.2, v = Fbm(seed + 2, x, y, 16) * 12;
        int fibre = Wrap((int)System.Math.Floor((y + bend) * 1.5), 48);
        v += (Hashing.Unit(seed, fibre, 0, 1) - 0.5) * 24 + (Hashing.Unit(seed, (int)x, (int)y, 2) - 0.5) * 7;
        if (Hashing.Unit(seed, fibre, (int)x / 8, 3) < 0.07) v -= 18;
        return Rgb(c.R + v, c.G + v * 0.88, c.B + v * 0.7);
    }

    private static double Mix2(double a, double b, double t) => a + (b - a) * t;

    /// <summary>Verdeckelter Honig: über jeder Zelle ein heller, gewölbter Wachsdeckel, dazwischen feine Rinnen.</summary>
    private static Texel CapTexel(int seed, double x, double y, double wall, int cell, double high)
    {
        double groove = System.Math.Clamp((wall - 0.62) / 0.38, 0, 1), own = (Hashing.Unit(seed, cell, 0, 1) - 0.5) * 20;
        double v = -high * 9 + own + Fbm(seed + 1, x, y, 16) * 10 - groove * 40;
        return Rgb(236 + v * 0.7, 212 + v * 0.9, 156 + v);
    }
}
