using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Wildnis, Gruppe Ufer: Kacheln ab BlockRegistry.TileShore0
public static partial class TextureAtlas
{
    /// <summary>Kachel <paramref name="k"/> der Gruppe (0 bis <see cref="BlockRegistry.ShoreTiles"/> − 1) an der Stelle (x, y) im 32er-Raster.</summary>
    private static Texel? ShoreTexel(int k, int x, int y) => k switch
    {
        ShoreParts.Stalk => ShoreStalk(x, y),
        ShoreParts.CattailLeaf => ShoreBlade(k, x, y, (104, 132, 54), 0),
        ShoreParts.ReedLeaf => ShoreBlade(k, x, y, (116, 140, 66), 0.45),
        ShoreParts.Spike => ShoreSpike(x, y),
        ShoreParts.Plume => ShorePlume(x, y),
        >= ShoreParts.Pads0 and < ShoreParts.Pads0 + ShoreParts.PadLayouts => LilyPads(k - ShoreParts.Pads0, x, y),
        ShoreParts.PetalWhite => ShorePetal(x, y, (246, 244, 236), (236, 224, 214)),
        ShoreParts.PetalPink => ShorePetal(x, y, (240, 190, 206), (214, 118, 156)),
        ShoreParts.Stamen => ShoreGrain(k, x, y, (232, 184, 52), 26),
        ShoreParts.WeedPads => WeedPads(x, y),
        ShoreParts.WeedStems => WeedStems(x, y),
        _ => null,
    };

    private static Texel ShoreGrain(int k, int x, int y, (double R, double G, double B) c, double spread)
    {
        double v = (Hashing.Unit(5600 + k, x, y, 1) - 0.5) * spread;
        return Rgb(c.R + v, c.G + v, c.B + v * 0.7);
    }

    /// <summary>Halm: längs gestreift, jede Spalte in eigenem Grün oder schon strohig, mit schwachen Knoten.</summary>
    private static Texel ShoreStalk(int x, int y)
    {
        double dry = Hashing.Unit(5611, x, 0, 0), v = (Hashing.Unit(5612, x, y / 3, 0) - 0.5) * 16 - (y % 16 == 5 ? 12 : 0);
        double r = 118 + 62 * dry * dry, g = 140 + 14 * dry, b = 64 + 22 * dry;
        return Rgb(r + v, g + v, b + v * 0.7);
    }

    /// <summary>
    /// Schmales Blatt, füllt die ganze Kachel: oben spitz, in der Mitte am breitesten, mit heller Mittelrippe und strohiger Spitze.
    /// <paramref name="waist"/>: wie stark es sich zum Fuß hin wieder verjüngt.
    /// </summary>
    private static Texel ShoreBlade(int k, int x, int y, (double R, double G, double B) c, double waist)
    {
        double t = (y + 0.5) / TileSize, half = System.Math.Min(1, 0.1 + t * 1.7) * (1 - waist * System.Math.Max(0, t - 0.5) * 2), across = System.Math.Abs(x + 0.5 - TileSize / 2.0) / (TileSize / 2.0);
        if (across > half) return Clear;
        double tip = System.Math.Max(0, 1 - t * 4.5), v = (Hashing.Unit(5620 + k, x / 3, y / 5, 0) - 0.5) * 18 + (across < 0.12 ? 20 : 0) - (across > half - 0.16 ? 16 : 0);
        double r = c.R + (176 - c.R) * tip, g = c.G + (150 - c.G) * tip, b = c.B + (92 - c.B) * tip, pale = System.Math.Max(0, t - 0.75) * 90;
        return Rgb(r + v + pale, g + v + pale * 0.8, b + v * 0.7 + pale * 0.5);
    }

    /// <summary>Kolben: dichter brauner Samt.</summary>
    private static Texel ShoreSpike(int x, int y)
    {
        double v = (Hashing.Unit(5631, x, y, 0) - 0.5) * 24 + (Hashing.Unit(5632, x / 2, y / 6, 0) - 0.5) * 12;
        return Rgb(104 + v, 66 + v * 0.8, 38 + v * 0.55);
    }

    /// <summary>Rispe des Schilfs: ein Stiel, von dem lockere, bräunliche Fäden schräg nach oben abstehen; unten breit, oben spitz.</summary>
    private static Texel ShorePlume(int x, int y)
    {
        double dx = x + 0.5 - TileSize / 2.0, t = (y + 0.5) / TileSize, side = System.Math.Abs(dx);
        double wide = (t < 0.72 ? 2 + t * 17 : (1 - t) * 50) * (0.75 + 0.5 * Hashing.Unit(5641, y / 2, dx > 0 ? 1 : 0, 0));
        if (side > 1 && side > wide) return Clear;
        // Fäden: schräge Linien, dazwischen Lücken
        double strand = (y + side * 0.9) % 4.2;
        if (side > 1 && (strand > 2.4 || Hashing.Unit(5642, x, y, 0) < 0.14)) return Clear;
        double v = (Hashing.Unit(5643, x, y, 0) - 0.5) * 34;
        return Rgb(172 + v, 148 + v, 108 + v * 0.8);
    }

    /// <summary>Mitte, Halbmesser und Richtung der Kerbe (Umdrehungen) der Seerosenblätter je Anordnung, in Bildpunkten.</summary>
    private static readonly (double X, double Y, double R, double Notch)[][] PadLayout =
    [
        [(11, 13, 7.2, 0.15), (23.5, 21, 5.6, 0.62), (11, 25, 3.8, 0.9)],
        [(20, 13, 7.8, 0.4), (8.5, 21.5, 5.2, 0.05), (22, 26, 3.6, 0.75), (8, 9, 2.7, 0.55)],
        [(15.5, 17.5, 8.6, 0.82), (26, 8.5, 3.4, 0.2)],
    ];

    /// <summary>Seerosenblätter von oben: fast kreisrund mit Kerbe bis zur Mitte, Adern wie Strahlen, dunkler, rötlicher Rand.</summary>
    private static Texel LilyPads(int layout, int x, int y)
    {
        for (int i = 0; i < PadLayout[layout].Length; i++)
        {
            var (cx, cy, radius, notch) = PadLayout[layout][i];
            double dx = x + 0.5 - cx, dy = y + 0.5 - cy, d = System.Math.Sqrt(dx * dx + dy * dy), turn = System.Math.Atan2(dy, dx) / System.Math.Tau + 0.5;
            double off = System.Math.Abs((turn - notch + 1.5) % 1 - 0.5);
            if (d > radius || off < 0.045 && d > 0.8) continue;
            double vein = System.Math.Abs(turn * 11 % 1 - 0.5), v = (Hashing.Unit(5650 + layout, x, y, i) - 0.5) * 14 + (vein < 0.1 && d > 1.5 ? 16 : 0) + (i * 37 % 3 - 1) * 9;
            bool rim = d > radius - 1.1;
            return rim ? Rgb(96 + v, 104 + v, 48 + v * 0.6) : Rgb(74 + v + d * 1.2, 122 + v + d, 48 + v * 0.6);
        }
        return Clear;
    }

    /// <summary>Blütenblatt: am Grund satter, zur Spitze heller, fein geädert.</summary>
    private static Texel ShorePetal(int x, int y, (double R, double G, double B) tip, (double R, double G, double B) root)
    {
        double t = System.Math.Clamp(System.Math.Abs(y + 0.5 - TileSize / 2.0) / 8, 0, 1), v = (Hashing.Unit(5661, x, y / 4, 0) - 0.5) * 10;
        return Rgb(root.R + (tip.R - root.R) * t + v, root.G + (tip.G - root.G) * t + v, root.B + (tip.B - root.B) * t + v);
    }

    /// <summary>Schwimmblätter des Laichkrauts: viele kleine Ovale, bräunlich grün, in lockeren Gruppen.</summary>
    private static Texel WeedPads(int x, int y)
    {
        for (int i = 0; i < 11; i++)
        {
            double cx = 5 + 22 * Hashing.Unit(5671, i, 0, 0), cy = 6 + 21 * Hashing.Unit(5671, i, 1, 0), a = Hashing.Unit(5671, i, 2, 0) * System.Math.Tau;
            double dx = x + 0.5 - cx, dy = y + 0.5 - cy, u = dx * System.Math.Cos(a) + dy * System.Math.Sin(a), w = dy * System.Math.Cos(a) - dx * System.Math.Sin(a);
            if (u * u / 10.5 + w * w / 2.6 > 1) continue;
            double v = (Hashing.Unit(5672, x, y, i) - 0.5) * 12 + (System.Math.Abs(w) < 0.45 ? 14 : 0) + i % 3 * 7;
            return Rgb(104 + v, 116 + v, 50 + v * 0.6);
        }
        return Clear;
    }

    /// <summary>Stängel des Laichkrauts unter Wasser: drei gewellte Fäden mit kleinen wechselständigen Blättern.</summary>
    private static Texel WeedStems(int x, int y)
    {
        for (int i = 0; i < 3; i++)
        {
            double cx = 7 + i * 9 + System.Math.Sin(y * 0.28 + i * 2.1) * 2.2, dx = x + 0.5 - cx;
            int step = (y + i * 3) % 7;
            bool right = (y + i * 3) / 7 % 2 == 0;
            bool leaf = step < 4 && (right ? dx > 0 : dx < 0) && System.Math.Abs(dx) < 5.2 - step * 0.6 && System.Math.Abs(dx) > step * 0.7;
            if (System.Math.Abs(dx) > 0.8 && !leaf) continue;
            double v = (Hashing.Unit(5681, x, y, i) - 0.5) * 18;
            return Rgb(66 + v, 96 + v, 42 + v * 0.6);
        }
        return Clear;
    }
}
