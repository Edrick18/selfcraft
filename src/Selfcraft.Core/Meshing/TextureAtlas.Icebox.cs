using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kühlen ohne Strom (<see cref="Icebox"/>): rohes Holz, geflochtene Reifen, Eis, Schnee und Schmelzwasser. Dauben und Bretter stehen senkrecht.</summary>
public static partial class TextureAtlas
{
    private static Texel? IceboxTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        switch (k)
        {
            case Icebox.TileStave: return StaveHi(9101, px, py, (158, 124, 84), 0);
            case Icebox.TileStaveEnd: return Rings(9111, px, py, (182, 148, 104), (134, 102, 68));
            case Icebox.TileWet: return StaveHi(9121, px, py, (92, 68, 46), 1);
            case Icebox.TileHoop:
            {
                // gespaltene Weidenrute, schräg umeinander gewickelt
                double t = Wrap(px * 2 + py * 5, 32) / 32.0, round = System.Math.Sin(t * System.Math.PI);
                double v = (round - 0.6) * 46 + Value(9131, x, y, 8) * 9 + (Hashing.Unit(9132, px, py, 1) - 0.5) * 12;
                if (t < 0.07) v -= 26;
                return Rgb(126 + v, 92 + v * 0.86, 56 + v * 0.66);
            }
            case Icebox.TileIce: return LumpIce(9141, x, y, 0);
            case Icebox.TileIceBroken: return LumpIce(9151, x, y, 1);
            case Icebox.TileSnow:
            {
                double h(double a, double b) => Fbm(9161, a, b, 8);
                double v = Relief(h, x, y) * 11 + h(x, y) * 7, glint = Hashing.Unit(9162, px, py, 1) < 0.03 ? 10 : 0;
                double blue = System.Math.Max(0, -h(x, y)) * 16;
                return Rgb(226 + v - blue + glint, 233 + v - blue * 0.5 + glint, 243 + v * 0.7 + glint);
            }
            case Icebox.TileWater:
            {
                // so blau wie VesselForms.Water, aber ohne Glanzfleck: der sah zwischen den Klumpen aus wie ein letztes Stück Eis
                double t = System.Math.Clamp(0.62 + Fbm(9171, x, y, 16) * 0.9, 0, 1), n = (Hashing.Unit(9172, px, py, 1) - 0.5) * 6;
                return Rgb(52 + 22 * t + n, 98 + 28 * t + n, 192 + 20 * t + n);
            }
            case Icebox.TileStraw: return StrawHi(px, py);
            case Icebox.TileSheet:
            {
                // verzinntes Blech, von Hand gehämmert, in den Fugen angelaufen
                double h(double a, double b) => Fbm(9191, a, b, 8) * 0.8;
                double v = Relief(h, x, y) * 19 + Fbm(9192, x, y, 16) * 20 + (Hashing.Unit(9193, px, py, 1) - 0.5) * 5;
                double stain = System.Math.Max(0, Value(9194, x, y, 16) - 0.2) * 52;
                return Rgb(142 + v - stain * 0.5, 147 + v - stain * 0.8, 149 + v - stain * 1.2);
            }
            case Icebox.TileSheetEdge: return Metallic(9195, px, py, (120, 124, 126), 10);
            default: return null;
        }
    }

    /// <summary>
    /// Gespaltene Dauben oder Bretter, je acht Punkte breit und senkrecht gemasert: dunkle Fuge, helle Kante daneben, jedes Brett in seinem Ton. Nass
    /// (<paramref name="wet"/>) dunkler und mit herablaufenden Spuren.
    /// </summary>
    private static Texel StaveHi(int seed, int px, int py, (int R, int G, int B) c, double wet)
    {
        int stave = px / 8, at = px % 8;
        double x = px + 0.5, y = py + 0.5;
        double bend = Value(seed + 1, x, y, 16) * 1.6;
        int fibre = Wrap((int)System.Math.Floor((x + bend) * 1.4), 45);
        double v = (Hashing.Unit(seed, stave, 0, 3) - 0.5) * 26 + (Hashing.Unit(seed, fibre, stave, 4) - 0.5) * 20 + Value(seed + 2, x, y, 8) * 7
                   + (Hashing.Unit(seed, px, py, 5) - 0.5) * 7;
        if (Hashing.Unit(seed, fibre, py / 6, 6) < 0.05) v -= 20; // Riss längs
        if (at == 0) v -= 44; // Fuge
        else if (at == 1) v += 10;
        else if (at == 7) v -= 12;
        if (wet > 0) v += System.Math.Max(0, Value(seed + 7, x, y * 0.2, 4) - 0.3) * 34 * wet; // glänzende Bahnen
        double grey = System.Math.Clamp(Fbm(seed + 4, x, y, 16) * 0.4, 0, 0.35);
        double r = c.R + v, g = c.G + v * 0.88, b = c.B + v * 0.7, mean = (r + g + b) / 3;
        return Rgb(r + (mean - r) * grey, g + (mean - g) * grey, b + (mean - b) * grey);
    }

    /// <summary>Eis als Stück: klar und blau in der Tiefe, trübe Schleier, Luftblasen, helle Sprünge. <paramref name="broken"/>: Bruchfläche, muschelig und weißer.</summary>
    private static Texel LumpIce(int seed, double x, double y, double broken)
    {
        double wx = x + Fbm(seed + 1, x, y, 16) * 4, wy = y + Fbm(seed + 2, x, y, 16) * 4;
        var (d1, d2, id, _, _) = Cells(seed + 3, wx, wy, 8);
        double gap = d2 - d1, facet = (Hashing.Unit(seed, id, 0, 1) - 0.5) * (12 + broken * 26);
        double veil = System.Math.Max(0, Fbm(seed + 4, x, y, 16)) * (30 + broken * 18), crack = gap < 0.5 ? 34 : gap < 1.3 ? 12 : 0;
        double bubble = Hashing.Unit(seed, (int)x, (int)y, 2) < 0.035 ? 26 : 0, v = facet + veil + crack + bubble + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 5;
        return Rgb(164 + broken * 18 + v, 207 + broken * 9 + v * 0.8, 230 + broken * 5 + v * 0.55);
    }

    /// <summary>Gestopftes Stroh: kurze Halme kreuz und quer über dunklem Grund.</summary>
    private static Texel StrawHi(int px, int py)
    {
        double best = -40 + (Hashing.Unit(9180, px, py, 1) - 0.5) * 12;
        for (int layer = 0; layer < 3; layer++)
        {
            // drei Lagen Halme in verschiedenen Neigungen, jede kachelt für sich
            int slope = layer == 0 ? 1 : layer == 1 ? -1 : 0, across = Wrap(py * 2 + slope * px * 2 + layer * 11, 64), stalk = across / 5, along = Wrap(px + stalk * 9, 32);
            if (Hashing.Unit(9181 + layer, stalk, along / 11, 2) < 0.42) continue;
            int at = across % 5;
            best = (at == 0 ? -22 : at == 2 ? 20 : 4) + (Hashing.Unit(9184 + layer, stalk, 0, 3) - 0.5) * 30 + (Hashing.Unit(9187, px, py, 4) - 0.5) * 8;
        }
        return Rgb(186 + best, 158 + best * 0.92, 96 + best * 0.66);
    }
}
