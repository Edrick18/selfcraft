using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Straßenmarkierungen (Paket Garden): Auflagen aus dicker Farbe, oben im Bild ist vorn. Gezeichnet wie die Malerei mit <see cref="Ink"/>, 32 Pixel je Block.</summary>
public static partial class TextureAtlas
{
    private static Ink RoadMark(string key, int wide, int high)
    {
        var i = new Ink(wide, high);
        void Bar(double x0, double y0, double x1, double y1) => i.Fill([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], 1, 0);
        switch (key)
        {
            case "road_line": Bar(14, 0, 18, 32); break;
            case "road_dash": Bar(14, 6, 18, 26); break;
            case "road_double": Bar(10, 0, 13.5, 32); Bar(18.5, 0, 22, 32); break;
            case "road_edge": Bar(2, 0, 6, 32); break;
            case "road_edge_right": Bar(26, 0, 30, 32); break;
            case "road_curve": // von unten herauf und nach rechts weiter
                i.Fill([.. Arc(32, 32, 18, 180, 270), .. Arc(32, 32, 14, 270, 180)], 1, 0);
                break;
            case "road_tee": Bar(14, 0, 18, 32); Bar(18, 14, 32, 18); break;
            case "road_stop": Bar(0, 11, 32, 21); break;
            case "road_yield":
                for (int k = 0; k < 4; k++) i.Fill([(k * 8 + 0.8, 11), (k * 8 + 7.2, 11), (k * 8 + 4, 22)], 1, 0);
                break;
            case "road_zebra": // Streifen in Fahrtrichtung, man geht quer hinüber
                Bar(2, 0, 10, 32); Bar(18, 0, 26, 32);
                break;
            case "road_hatch":
                for (int k = -2; k < 3; k++) i.Fill([(k * 16, 32), (k * 16 + 6, 32), (k * 16 + 38, 0), (k * 16 + 32, 0)], 1, 0);
                break;
            case "road_arrow":
                Bar(14, 24, 18, 60);
                i.Fill([(16, 4), (24.5, 27), (7.5, 27)], 1, 0);
                break;
            case "road_arrow_left" or "road_arrow_right":
            {
                double M(double x) => key == "road_arrow_left" ? x : 32 - x;
                i.Fill([(M(20), 60), (M(24), 60), (M(24), 26), (M(20.5), 19.5), (M(14), 17), (M(14), 21.5), (M(17.6), 23), (M(20), 27.5)], 1, 0);
                i.Fill([(M(15), 9), (M(15), 29), (M(3), 19)], 1, 0);
                break;
            }
            case "road_bike":
            {
                foreach (double cx in (double[])[16, 48])
                    i.Fill([.. Arc(cx, 42, 12, 0, 360), .. Arc(cx, 42, 9, 360, 0)], 1, 0);
                i.Line("16,42 25,24 43,24 32,42 16,42", 2.8, 2.8).Line("25,24 32,42", 2.8, 2.8).Line("48,42 41,17 47,14", 2.8, 2.8).Line("25,24 23,18", 2.8, 2.8).Line("18,18 28,18", 3, 3);
                break;
            }
            default: // Parkplatz: ein großes P
                i.Fill([(9, 4), (13.5, 4), (13.5, 28), (9, 28)], 1, 0);
                i.Fill([(13, 4), .. Arc(17, 11, 7, 270, 450), (13, 18), (13, 14.2), .. Arc(17, 11, 3.2, 450, 270), (13, 7.8)], 1, 0);
                break;
        }
        return i;

        static (double, double)[] Arc(double cx, double cy, double r, double from, double to)
        {
            const int n = 24;
            return [.. Enumerable.Range(0, n + 1).Select(k =>
            {
                double a = (from + (to - from) * k / n) * System.Math.PI / 180;
                return (cx + r * System.Math.Cos(a), cy + r * System.Math.Sin(a));
            })];
        }
    }

    /// <summary>Straßenfarbe: deckt gut, nur auf den Körnern des Splitts ist sie abgefahren; die Kante ist nicht ganz scharf.</summary>
    private static Texel RoadPaint(Ink ink, int x, int y)
    {
        double a = ink[x, y];
        if (a <= 0) return (255, 255, 255, 0);
        double worn = Hashing.Unit(9917, x & 31, y & 31, 0), patch = Hashing.Unit(9918, x / 3, y / 3, 2);
        a *= worn < 0.07 ? 0.35 : patch < 0.05 ? 0.62 : 0.95;
        if (ink[x - 1, y] <= 0 || ink[x + 1, y] <= 0 || ink[x, y - 1] <= 0 && y % 32 != 0 || ink[x, y + 1] <= 0 && y % 32 != 31) a *= 0.72 + Hashing.Unit(9919, x, y, 1) * 0.28;
        double v = 255 - Hashing.Unit(9920, x, y, 3) * 18;
        return Over(v, v, v, a);
    }
}
