using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Gruppe „Hof von allein“ (<see cref="Estate"/>): 0–39 Oberflächen; die Symbole ab 40 zeichnet das Spiel aus den Modellen.
/// Blech und Lack hängen nicht an einer Stelle der Kachel, damit sie auf jedem Teil und nach jeder Drehung stimmen.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? EstateTexel(int k, int x, int y) => k switch
    {
        Estate.TileSoil => PlantingSoilTexel(x, y, tilled: false),
        Estate.TileSoilField => PlantingSoilTexel(x, y, tilled: true),
        Estate.TileRail => EstateRailTexel(x, y),
        Estate.TileSleeper => EstateSleeperTexel(x, y),
        Estate.TilePaint => EstatePaintTexel(x, y),
        Estate.TilePaintEnd => EstateProfileTexel(x, y),
        Estate.TileSteel => EstateSteelTexel(x, y),
        Estate.TileHazard => EstateHazardTexel(x, y),
        Estate.TileCabinet => EstateSheetTexel(8361, x, y, (78, 96, 88)),
        Estate.TileCabinetDoor => EstateSheetTexel(8371, x, y, (104, 122, 110)),
        Estate.TileLampOff => EstateGlassTexel(8381, x, y, (74, 92, 74), 0),
        Estate.TileLampOn => EstateGlassTexel(8382, x, y, (150, 255, 140), 1),
        Estate.TileLampIdle => EstateGlassTexel(8383, x, y, (104, 108, 112), 0),
        Estate.TileLampCool => EstateGlassTexel(8384, x, y, (66, 160, 255), 1),
        Estate.TileLampHeat => EstateGlassTexel(8385, x, y, (255, 138, 36), 1),
        Estate.TileCasing => EstateCasingTexel(x, y),
        Estate.TileCasingSide => EstateBackTexel(x, y),
        Estate.TileLouver => EstateLouverTexel(x, y),
        Estate.TileBlade => EstateBladeTexel(x, y),
        Estate.TileDark => EstateDarkTexel(x, y),
        Estate.TileClaw => EstateClawTexel(x, y),
        Estate.TileContact => EstateContactTexel(x, y),
        Estate.TileCrate => EstateCrateTexel(x, y),
        Estate.TileTread => EstateTreadTexel(x, y),
        Estate.TileScale => EstateScaleTexel(x, y),
        _ => null,
    };

    /// <summary>
    /// Pflanzerde: fast schwarz und krümelig, darin Holzkohle, helle Splitter Knochenmehl und halb verrotteter Kompost. Als Acker in Reihen
    /// gehäufelt: Kämme fangen Licht, in den Furchen liegt Feuchte.
    /// </summary>
    private static Texel PlantingSoilTexel(int px, int py, bool tilled)
    {
        const int seed = 8301;
        double x = px + 0.5, y = py + 0.5;
        double wx = x + Fbm(seed + 8, x, y, 8) * 3, wy = y + Fbm(seed + 9, x, y, 8) * 3;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 4);
        double light = ((cx - wx) + (cy - wy)) * 4.6 * (1 - System.Math.Clamp(d1 / 3.2, 0, 1)) + (Hashing.Unit(seed, id, 0, 2) - 0.5) * 13
            + Fbm(seed + 5, x, y) * 10 + (d2 - d1 < 0.5 ? -10 : 0) + (Hashing.Unit(seed, px, py, 6) - 0.5) * 7;
        double ridge = 0;
        if (tilled)
        {
            double wave = System.Math.Sin((y + Value(seed + 11, x, y, 16) * 1.1) * System.Math.PI / 4);
            ridge = wave * 11 + (wave < -0.6 ? -7 : 0);
        }
        double speck = Hashing.Unit(seed, px, py, 7), chip = Hashing.Unit(seed, px / 2, py, 8);
        if (speck < 0.022) return Tone((142, 132, 114), ridge + light * 0.4);        // Knochenmehl
        if (chip < 0.03) return Tone((108, 92, 60), ridge + light * 0.6);           // Halme im Kompost
        if (chip > 0.985) return Tone((68, 76, 50), ridge + light * 0.6);            // ein Rest Grün
        if (Hashing.Unit(seed, px / 2, py / 2, 9) < 0.05) return Tone((26, 25, 28), light * 0.5 + (px % 2 == 0 ? 8 : 0)); // Holzkohle
        var c = tilled ? (R: 50, G: 36, B: 26) : (R: 60, G: 44, B: 32);
        return Rgb(c.R + light + ridge, c.G + (light + ridge) * 0.86, c.B + (light + ridge) * 0.72);
    }

    /// <summary>Kopf und Steg der Schiene: gewalzter Stahl, längs gezogen, mit braunem Rost in den Rändern und blanken Schleifspuren.</summary>
    private static Texel EstateRailTexel(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = (Hashing.Unit(8311, x / 6, y, 1) - 0.5) * 16 + (Hashing.Unit(8311, x, y, 2) - 0.5) * 7 + Value(8312, px, py, 16) * 7;
        if (Fbm(8313, px, py, 8) > 0.34) return Rgb(118 + v, 88 + v * 0.8, 66 + v * 0.6);
        return Rgb(132 + v, 134 + v, 139 + v);
    }

    /// <summary>Schwelle: geteertes Holz, rissig, die Fasern längs (quer zur Schiene).</summary>
    private static Texel EstateSleeperTexel(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double line = px + Value(8321, px, py, 16) * 1.5;
        int fibre = Wrap((int)System.Math.Floor(line * 1.2), 38);
        double v = (Hashing.Unit(8322, fibre, 0, 1) - 0.5) * 20 + (Hashing.Unit(8323, x, y, 1) - 0.5) * 8 + Value(8324, px, py, 8) * 6;
        if (Hashing.Unit(8325, fibre, y / 6, 2) < 0.07) v -= 18;
        return Rgb(70 + v, 57 + v * 0.9, 45 + v * 0.8);
    }

    /// <summary>Maschinengelb, vom Wetter matt, an Kanten und Kratzern bis auf den Stahl abgeplatzt.</summary>
    private static Texel EstatePaintTexel(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = Value(8331, px, py, 16) * 9 + (Hashing.Unit(8332, x, y, 1) - 0.5) * 7 + (Hashing.Unit(8333, x, y / 7, 1) - 0.5) * 5;
        double worn = Fbm(8334, px, py, 8);
        if (worn > 0.6) return Rgb(98 + v, 82 + v, 66 + v);
        if (worn > 0.53) return Rgb(148 + v, 98 + v * 0.8, 42 + v * 0.5);
        return Rgb(212 + v, 156 + v * 0.9, 40 + v * 0.4);
    }

    /// <summary>Stirn eines offenen Hohlprofils: Rand in Maschinengelb, innen dunkel.</summary>
    private static Texel EstateProfileTexel(int x, int y)
    {
        double v = (Hashing.Unit(8335, x, y, 1) - 0.5) * 8;
        return (x / 2 + y / 2) % 3 == 0 ? Rgb(176 + v, 128 + v, 36 + v * 0.4) : Rgb(62 + v, 52 + v, 38 + v);
    }

    /// <summary>Blanker Stahl: feine Schleifstriche, matte Wolken, einzelne helle Kratzer.</summary>
    private static Texel EstateSteelTexel(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = (Hashing.Unit(8341, y, x / 9, 1) - 0.5) * 14 + Value(8342, px, py, 16) * 9 + (Hashing.Unit(8343, x, y, 1) - 0.5) * 5;
        if (Hashing.Unit(8344, (x + y) / 3, y / 2, 1) < 0.03) v += 22;
        return Rgb(118 + v, 123 + v, 131 + v);
    }

    /// <summary>Warnstreifen, schwarz auf gelb, schräg und etwas verschrammt.</summary>
    private static Texel EstateHazardTexel(int x, int y)
    {
        double v = Value(8351, x + 0.5, y + 0.5, 8) * 8 + (Hashing.Unit(8352, x, y, 1) - 0.5) * 8;
        if (Fbm(8353, x + 0.5, y + 0.5, 8) > 0.55) return Rgb(112 + v, 104 + v, 92 + v);
        return Wrap(x + y, 8) < 4 ? Rgb(226 + v, 182 + v, 42 + v * 0.4) : Rgb(34 + v, 33 + v, 35 + v);
    }

    /// <summary>Lackiertes Blech des Schaltkastens: weiche Beulen, ein paar Laufspuren vom Regen.</summary>
    private static Texel EstateSheetTexel(int seed, int x, int y, (int R, int G, int B) c)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = Value(seed, px, py, 16) * 7 + (Hashing.Unit(seed + 1, x, y, 1) - 0.5) * 6;
        double streak = Hashing.Unit(seed + 2, x, 0, 1) < 0.16 ? -9 * (0.4 + 0.6 * Hashing.Unit(seed + 3, x, y / 5, 1)) : 0;
        if (Fbm(seed + 4, px, py, 8) > 0.63) return Rgb(116 + v, 92 + v, 72 + v);
        return Tone(c, v + streak);
    }

    /// <summary>Glas eines Lämpchens: aus trüb mit einem hellen Fleck, an strahlend, zur Mitte fast weiß.</summary>
    private static Texel EstateGlassTexel(int seed, int x, int y, (int R, int G, int B) c, double glow)
    {
        double dx = System.Math.Abs((x + 0.5) % 4 - 2), dy = System.Math.Abs((y + 0.5) % 4 - 2), v = (Hashing.Unit(seed, x, y, 1) - 0.5) * 8;
        double core = System.Math.Max(0, 1 - (dx + dy) / 3);
        if (glow > 0) return Rgb(c.R + (255 - c.R) * core * 0.45 + v, c.G + (255 - c.G) * core * 0.45 + v, c.B + (255 - c.B) * core * 0.45 + v);
        return Tone(c, core * 34 + v);
    }

    /// <summary>Gehäuse des Klimageräts: warmweißer Lack, feine Narbung, an den Kanten vergilbt.</summary>
    private static Texel EstateCasingTexel(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = Value(8391, px, py, 16) * 4 + (Hashing.Unit(8392, x, y, 1) - 0.5) * 7;
        double aged = System.Math.Max(0, Fbm(8393, px, py, 16)) * 16;
        return Rgb(214 + v, 212 + v - aged * 0.35, 200 + v - aged);
    }

    /// <summary>Rückwand und Rahmen des Klimageräts: verzinktes Blech mit den Blumen der Zinkschicht.</summary>
    private static Texel EstateBackTexel(int x, int y)
    {
        var (d1, d2, id, _, _) = Cells(8401, x + 0.5, y + 0.5, 4);
        double v = (Hashing.Unit(8402, id, 0, 1) - 0.5) * 20 + (d2 - d1 < 0.5 ? -5 : 0) + (Hashing.Unit(8403, x, y, 1) - 0.5) * 5;
        return Rgb(140 + v, 146 + v, 150 + v);
    }

    /// <summary>Lüftungsschlitze: je vier Bildpunkte eine Lippe mit Schatten darunter.</summary>
    private static Texel EstateLouverTexel(int x, int y)
    {
        double v = (y % 4) switch { 0 => 22, 1 => 4, 2 => -70, _ => -88 } + (Hashing.Unit(8411, x, y, 1) - 0.5) * 7 + Value(8412, x + 0.5, y + 0.5, 16) * 4;
        return Rgb(150 + v, 152 + v, 150 + v);
    }

    /// <summary>Flügel des Lüfters: gestanztes Aluminium, ein Bogen Licht darüber.</summary>
    private static Texel EstateBladeTexel(int x, int y)
    {
        double v = System.Math.Sin((x + y * 0.6) * System.Math.PI / 8) * 12 + (Hashing.Unit(8421, x, y, 1) - 0.5) * 6;
        return Rgb(126 + v, 142 + v, 158 + v);
    }

    /// <summary>Schwarz lackiert oder im Schatten: Kabel, Schächte, Dichtungen.</summary>
    private static Texel EstateDarkTexel(int x, int y)
    {
        double v = (Hashing.Unit(8431, x, y, 1) - 0.5) * 7 + Value(8432, x + 0.5, y + 0.5, 8) * 5;
        return Rgb(35 + v, 37 + v, 41 + v);
    }

    /// <summary>Greifer: gehärteter, blau angelaufener Stahl mit Schmutz und hell gescheuerten Stellen.</summary>
    private static Texel EstateClawTexel(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = (Hashing.Unit(8441, x, y, 1) - 0.5) * 8 + Value(8442, px, py, 8) * 9, wear = Fbm(8443, px, py, 8);
        if (wear > 0.35) return Rgb(158 + v, 160 + v, 164 + v);
        if (wear < -0.45) return Rgb(82 + v, 68 + v, 54 + v);
        return Rgb(76 + v, 82 + v, 98 + v);
    }

    /// <summary>Stromschiene: Kupfer, oben vom Schleifer blank, an den Rändern grün angelaufen.</summary>
    private static Texel EstateContactTexel(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = (Hashing.Unit(8451, x / 7, y, 1) - 0.5) * 18 + (Hashing.Unit(8452, x, y, 1) - 0.5) * 7;
        if (Fbm(8453, px, py, 8) > 0.42) return Rgb(104 + v * 0.5, 142 + v * 0.6, 118 + v * 0.6);
        return Rgb(196 + v, 118 + v * 0.8, 72 + v * 0.6);
    }

    /// <summary>Erntekiste an der Katze: helle Fichtenleisten mit Fugen und Nagelköpfen.</summary>
    private static Texel EstateCrateTexel(int x, int y)
    {
        int slat = y / 4;
        double v = (Hashing.Unit(8461, slat, 0, 1) - 0.5) * 22 + (Hashing.Unit(8462, x / 5, y, 1) - 0.5) * 12 + (Hashing.Unit(8463, x, y, 1) - 0.5) * 5;
        if (y % 4 == 3) return Rgb(92 + v * 0.4, 66 + v * 0.4, 38 + v * 0.3);
        if (x % 16 == 2 && y % 4 == 1) return Rgb(88, 86, 84);
        return Rgb(188 + v, 150 + v * 0.9, 96 + v * 0.7);
    }

    /// <summary>Lauffläche der Räder: Gusseisen mit blanker Rille und altem Fett.</summary>
    private static Texel EstateTreadTexel(int x, int y)
    {
        double v = (Hashing.Unit(8471, x, y, 1) - 0.5) * 9 + ((x + y) % 4 == 0 ? 16 : 0) + Value(8472, x + 0.5, y + 0.5, 8) * 8;
        return Rgb(70 + v, 71 + v, 76 + v);
    }

    /// <summary>Platte einer Anzeige: helle Emaille, leicht vergilbt; Striche und Zeiger sind Teile des Modells.</summary>
    private static Texel EstateScaleTexel(int x, int y)
    {
        double v = (Hashing.Unit(8481, x, y, 1) - 0.5) * 6 + Value(8482, x + 0.5, y + 0.5, 8) * 5;
        return Rgb(234 + v, 227 + v, 202 + v);
    }
}
