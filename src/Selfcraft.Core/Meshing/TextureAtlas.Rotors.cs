using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Flächen der Wasserräder, Lagerböcke und Windrotoren in voller Feinheit (32 × 32, nahtlos): Eichenholz mit Maserung, Ästen und
/// Trockenrissen, dasselbe nass und dunkel für Schaufeln und Boden, Hirnholz mit Jahresringen, geschmiedetes Eisen mit
/// Hammerschlägen und Nieten, behauener Stein und gewebtes, genähtes Segeltuch.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Die fein gezeichnete Fassung einer Kachel an Rädern und Rotoren, oder null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? RotorTexel(int tile, int x, int y) => tile switch
    {
        BlockRegistry.TileRotorTimber => Timber32(5101, x, y, (178, 136, 87)),
        BlockRegistry.TileRotorTimberUp => Timber32(5101, y, x, (153, 113, 71)),
        BlockRegistry.TileRotorTimberEnd => TimberEnd32(x, y),
        BlockRegistry.TileRotorWet => Timber32(5121, x, y, (78, 55, 37)),
        BlockRegistry.TileRotorWetUp => Timber32(5121, y, x, (78, 55, 37)),
        BlockRegistry.TileRotorWrought => Wrought32(x, y),
        BlockRegistry.TileRotorFooting => Footing32(x, y),
        BlockRegistry.TileSailCloth => Canvas32(x, y),
        _ => null,
    };

    /// <summary>
    /// Kantholz, die Maserung läuft in x: etwa alle drei Bildpunkte eine dunkle Faser (auch schmale Teile zeigen so ihre Richtung),
    /// sanft gewellt, dazu offene Poren, einzelne Äste und Trockenrisse.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) Timber32(int seed, int along, int across, (int R, int G, int B) c)
    {
        double x = along + 0.5, y = across + 0.5;
        double warp = y + Value(seed, x, y, 16) * 1.6 + Value(seed + 1, x, y, 8) * 0.5;
        int fibre = Wrap((int)System.Math.Floor(warp / 1.0), 32);
        // Faserfolge über 8 Zeilen: dunkel, mittel, hell
        double tone = (fibre % 8) switch { 0 => -20, 1 => 4, 2 => 10, 3 => -12, 4 => 2, 5 => 14, 6 => -6, _ => 6 };
        tone += (Hashing.Unit(seed, fibre, 0, 2) - 0.5) * 8 + Value(seed + 2, x, y, 8) * 7 + (Hashing.Unit(seed, along, across, 3) - 0.5) * 8;
        if (Hashing.Unit(seed, along / 3, across, 4) < 0.06) tone -= 22; // Poren als kurze Striche
        double kx = (along - 22) / 3.2, ky = (across - 11) / 1.8, knot = kx * kx + ky * ky;
        if (knot < 1) tone = knot < 0.35 ? -46 : -20;
        if (across == 26 && along is > 3 and < 17 || across == 27 && along is > 15 and < 22) tone = -38; // Trockenriss
        return Rgb(c.R + tone, c.G + tone * 0.82, c.B + tone * 0.6);
    }

    /// <summary>Hirnholz eines Kantholzes: Jahresringe um die Kachelecke (dort liegt die Mitte), Markstrahlen.</summary>
    private static (byte R, byte G, byte B, byte A) TimberEnd32(int x, int y)
    {
        double dx = x + 0.5, dy = y + 0.5;
        dx -= 32 * System.Math.Round(dx / 32);
        dy -= 32 * System.Math.Round(dy / 32);
        double d = System.Math.Sqrt(dx * dx + dy * dy) + Value(5111, x + 0.5, y + 0.5, 8) * 0.7;
        double v = (Hashing.Unit(5112, x, y, 1) - 0.5) * 10;
        if (System.Math.Abs(dx - dy * 0.4) < 0.6 && d > 2) v -= 26; // Kernriss
        if (d < 1.2) return Rgb(84 + v, 56 + v, 32 + v);
        return d % 2.8 < 1.1 ? Rgb(120 + v, 84 + v, 50 + v) : Rgb(166 + v, 126 + v, 80 + v);
    }

    /// <summary>Geschmiedetes Eisen: dunkel blaugrau, flache Hammerschläge, etwas Flugrost, Nietköpfe im Abstand von 8 Bildpunkten.</summary>
    private static (byte R, byte G, byte B, byte A) Wrought32(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, _, _) = Cells(5131, px, py, 8);
        double v = (Hashing.Unit(5132, id, 0, 1) - 0.5) * 16 + (d2 - d1 < 1 ? -7 : 0) + (Hashing.Unit(5133, x, y, 1) - 0.5) * 8;
        // Niete: heller Kopf mit Schatten darunter, in der Mitte der Beschläge (Spalte 0)
        int rx = x % 8, ry = y % 8;
        if (rx is 0 or 7 && ry is 2 or 3) return ry == 2 ? Rgb(112 + v, 114 + v, 122 + v) : Rgb(90 + v, 90 + v, 98 + v);
        if (rx is 0 or 7 && ry == 4) return Rgb(40, 39, 43);
        if (Fbm(5134, px, py, 8) > 0.52) return Rgb(100 + v, 66 + v * 0.7, 48 + v * 0.5);
        return Rgb(66 + v, 68 + v, 76 + v);
    }

    /// <summary>Behauener Stein für die Fundamente: hell graubraun, schräge Spitzeisenhiebe, Körner.</summary>
    private static (byte R, byte G, byte B, byte A) Footing32(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double h(double a, double b) => Fbm(5141, a, b, 8) * 0.7 + Fbm(5142, a, b, 4) * 0.3;
        double v = Relief(h, px, py) * 30 + Value(5143, px, py, 16) * 9 + (Hashing.Unit(5144, x, y, 1) - 0.5) * 14;
        if ((x + y * 2) % 11 == 0 && Hashing.Unit(5145, x / 4, y / 4, 2) < 0.6) v -= 20;
        if (y % 16 == 0) v += 14; // behauene Kante
        return Rgb(150 + v, 142 + v, 126 + v);
    }

    /// <summary>Segeltuch: grobes Leinen aus Kett- und Schussfäden, genähte Bahnen, Wetterflecken und ein Flicken.</summary>
    private static (byte R, byte G, byte B, byte A) Canvas32(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = (((x + y) & 1) == 0 ? 5 : -4) + (Hashing.Unit(5151, x, 0, 1) - 0.5) * 7 + (Hashing.Unit(5152, 0, y, 1) - 0.5) * 7;
        v += Value(5153, px, py, 16) * 9 - System.Math.Max(0, Fbm(5154, px, py, 16) - 0.2) * 28;
        if (x % 16 == 7) v -= 26;                      // Naht zwischen zwei Bahnen
        else if (x % 16 == 8) v += 10;
        else if (x % 16 is 6 or 9 && y % 3 == 0) v -= 24; // Stiche
        if (x is >= 19 and <= 26 && y is >= 18 and <= 24)  // Flicken
            v += x is 19 or 26 || y is 18 or 24 ? ((x + y) % 2 == 0 ? -34 : -6) : -10;
        return Rgb(224 + v * 1.4, 214 + v * 1.4, 188 + v * 1.25);
    }
}
