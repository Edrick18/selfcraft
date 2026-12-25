using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Wildnis, Gruppe Kleinformen: Kacheln ab BlockRegistry.TileDetail0
public static partial class TextureAtlas
{
    /// <summary>Kachel <paramref name="k"/> der Gruppe (0 bis <see cref="BlockRegistry.DetailTiles"/> − 1) an der Stelle (x, y) im 32er-Raster.</summary>
    private static Texel? DetailTexel(int k, int x, int y) => k switch
    {
        >= BlockRegistry.DetailMoss and < BlockRegistry.DetailMoss + BlockRegistry.DetailMosses => DtMoss(k - BlockRegistry.DetailMoss, x + 0.5, y + 0.5),
        BlockRegistry.DetailRot => DtRot(x + 0.5, y + 0.5),
        BlockRegistry.DetailRoots => DtRoots(x + 0.5, y + 0.5),
        BlockRegistry.DetailDrift => DtDrift(x + 0.5, y + 0.5),
        BlockRegistry.DetailDriftCut => LogCut(9370, x + 0.5, y + 0.5, (176, 164, 146), (150, 142, 130)),
        BlockRegistry.DetailShellLight => DtShell(x + 0.5, y + 0.5, (222, 206, 184), (178, 142, 116)),
        BlockRegistry.DetailShellDark => DtShell(x + 0.5, y + 0.5, (58, 62, 84), (112, 118, 140)),
        BlockRegistry.DetailLitter => DtLitter(x + 0.5, y + 0.5),
        BlockRegistry.DetailCrumbs => SoilHi(9380, x + 0.5, y + 0.5, (104, 77, 55), Soil.DefaultTier),
        BlockRegistry.DetailFungus => DtFungus(x + 0.5, y + 0.5),
        _ => null,
    };

    /// <summary>
    /// Moospolster auf Holz: kleine gewölbte Kissen in gedämpftem Grün. Modelle bekommen keine Klimafarbe, darum etwa der Ton, den das Moos der
    /// Felswände in gemäßigtem Klima hat. Dazwischen ist die Kachel durchsichtig. Alle Bilder haben am Rand denselben Bewuchs, darum laufen die Polster auf einem Stamm von
    /// Block zu Block weiter, gleich welches Bild dort liegt.
    /// </summary>
    private static Texel DtMoss(int look, double x, double y)
    {
        int seed = 9310 + 20 * look;
        double fromX = System.Math.Min(x, TileSize - x), fromY = System.Math.Min(y, TileSize - y);
        double rim = Value(9307, fromX < fromY ? y : x, 0, 8) * 0.8 + Value(9308, fromX < fromY ? y : x, 0, 4) * 0.4;
        double inside = System.Math.Clamp(System.Math.Min(fromX, fromY) / 8, 0, 1);
        double thick = rim + (Fbm(seed + 6, x, y, 16) * 1.5 + 0.22 - 0.2 * look - rim) * inside + Value(9309, x, y, 2) * 0.12;
        if (thick < 0) return Clear;
        var (d1, d2, id, cx, cy) = Cells(seed, x + Fbm(seed + 1, x, y, 8) * 2, y + Fbm(seed + 2, x, y, 8) * 2, 4);
        double light = ((cx - x) + (cy - y)) * 3 - d1 * 2.5 + Fbm(seed + 3, x, y, 16) * 14 + (Hashing.Unit(seed + 4, id, 0, 1) - 0.5) * 14
                       + (Hashing.Unit(seed + 5, (int)x, (int)y, 2) - 0.5) * 16 - (d2 - d1 < 0.5 ? 10 : 0) - (thick < 0.06 ? 22 : 0);
        return Rgb(66 + light * 0.8, 92 + light, 36 + light * 0.45);
    }

    /// <summary>Morsches Holz: würfelig gebrochen (Braunfäule), rotbraun mit dunklen Rissen und hellen, faserigen Stellen.</summary>
    private static Texel DtRot(double x, double y)
    {
        var (d1, d2, id, cx, cy) = Cells(9320, x, y + Fbm(9321, x, y, 8) * 1.5, 4);
        double light = ((cx - x) + (cy - y)) * 2.5 + (Hashing.Unit(9322, id, 0, 1) - 0.5) * 30 + Fbm(9323, x, y, 16) * 14 + Value(9324, x * 2, y * 0.5, 2) * 6;
        if (d2 - d1 < 0.7) light -= 34;
        return Rgb(108 + light, 74 + light * 0.8, 46 + light * 0.6);
    }

    /// <summary>Unterseite eines Wurzelballens: dunkle Erde, durchzogen von einzelnen feinen Wurzeln.</summary>
    private static Texel DtRoots(double x, double y)
    {
        double a = System.Math.Abs(Value(9331, x, y, 16) + Value(9332, x, y, 8) * 0.35);
        if (a < 0.045)
        {
            double tone = (Hashing.Unit(9336, (int)x, (int)y, 1) - 0.5) * 10;
            return Rgb(104 + tone, 80 + tone, 57 + tone * 0.8);
        }
        var soil = SoilHi(9330, x, y, (98, 73, 54), Soil.DefaultTier);
        double k = a < 0.11 ? 0.82 : 1; // Schatten neben den Wurzeln
        return Rgb(soil.Item1 * k, soil.Item2 * k, soil.Item3 * k);
    }

    /// <summary>Treibholz: von Salz und Sonne silbergrau gebleicht, glatt geschliffen, mit langen feinen Rissen in Faserrichtung.</summary>
    private static Texel DtDrift(double x, double y)
    {
        double warp = x + Fbm(9340, x * 0.5, y, 16) * 3;
        double grain = System.Math.Sin(warp * System.Math.PI / 1.6) * 5 + Value(9341, warp * 4, y, 16) * 5;
        // Risse folgen der Faser von Kachel zu Kachel und setzen hier und da aus
        double crack = Value(9342, warp * 4, 0, 8) > 0.6 && Value(9344, x, y, 16) > -0.35 ? -20 : 0;
        return Tone((166, 156, 142), grain + crack + Fbm(9343, x, y, 16) * 16);
    }

    /// <summary>Muschelschale: helle Grundfarbe mit Wachstumsringen und einem Hauch der zweiten Farbe.</summary>
    private static Texel DtShell(double x, double y, (int R, int G, int B) c, (int R, int G, int B) band)
    {
        double ring = 0.5 + 0.5 * System.Math.Sin((y + Fbm(9350, x, y, 16) * 2) * System.Math.PI / 3.2);
        double t = ring * ring * 0.55, light = Fbm(9351, x, y, 8) * 12;
        return Rgb(c.R + (band.R - c.R) * t + light, c.G + (band.G - c.G) * t + light, c.B + (band.B - c.B) * t + light);
    }

    /// <summary>Altes Laub: übereinander liegende braune Blätter, einzelne noch gelblich, dazwischen dunkler Schatten.</summary>
    private static Texel DtLitter(double x, double y)
    {
        double wx = x + Fbm(9361, x, y, 8) * 2.5, wy = y + Fbm(9362, x, y, 8) * 2.5;
        var (d1, d2, id, cx, cy) = Cells(9360, wx, wy, 4);
        if (d2 - d1 < 0.4) return Rgb(52, 38, 26);
        double k = Hashing.Unit(9363, id, 0, 1), light = ((cx - wx) + (cy - wy)) * 4 + (Hashing.Unit(9364, id, 0, 2) - 0.5) * 20 + (d1 < 0.5 ? 8 : 0);
        (int R, int G, int B) c = k < 0.5 ? (116, 80, 46) : k < 0.8 ? (92, 62, 40) : (146, 112, 58);
        return Tone(c, light);
    }

    /// <summary>Baumpilz (Konsole): Bänder von dunklem Braun nach hellem Rand.</summary>
    private static Texel DtFungus(double x, double y)
    {
        double band = 0.5 + 0.5 * System.Math.Sin((x + y + Fbm(9391, x, y, 16) * 5) * System.Math.PI / 5);
        double light = Fbm(9392, x, y, 8) * 14;
        return Rgb(132 + band * 78 + light, 92 + band * 86 + light, 58 + band * 84 + light);
    }
}
