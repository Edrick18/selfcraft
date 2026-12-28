using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Paket Kleidung: Oberflächen der neuen Stücke (Parka, Poncho, Holz der Schneemaske und der Holzrüstung, Bärenfelle und ihre Hautseite).
/// Sie liegen hinter den Formkacheln der Rüstung (<see cref="ArmorFormTiles.Parka"/> und folgende) und werden wie diese auf kleine Quader gelegt.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? ClothingTexel(int k, int x, int y) => k switch
    {
        ArmorFormTiles.Parka => ParkaShell(x, y),
        ArmorFormTiles.Poncho => PonchoWeave(x, y),
        ArmorFormTiles.MaskWood => BirchWood(x, y),
        ArmorFormTiles.BrownPelt => BearFur((104, 72, 45), x, y),
        ArmorFormTiles.BlackPelt => BearFur((50, 43, 40), x, y),
        ArmorFormTiles.PolarPelt => BearFur((226, 220, 203), x, y),
        ArmorFormTiles.PandaPelt => BearFur((236, 232, 218), x, y),
        ArmorFormTiles.SunPelt => BearFur((36, 30, 29), x, y),
        ArmorFormTiles.SunPatch => BearFur((212, 156, 88), x, y),
        ArmorFormTiles.PeltSkin => PeltInside(x, y),
        ArmorFormTiles.Wood => Slat((156, 108, 62), x, y),
        ArmorFormTiles.WoodDark => Slat((106, 72, 42), x, y),
        _ => null,
    };

    /// <summary>Symbole der Fell- und Holzteile: die Umrisse des Leders oder der Lamellen, umgefärbt.</summary>
    private static Texel ClothingPartTexel(ArmorPartInfo part, int px, int py)
    {
        if (part.Form == ArmorForm.Pelt)
        {
            var tone = BearTone(part.Stuff);
            // Panda: Schultern, Arme und Beine schwarz; der Sonnenbär trägt an Haube und Harnisch den hellen Halsfleck
            if (part.Stuff == ArmorStuff.PandaBear && (BlackLimb(part.Spot) || part.Spot == ArmorSpot.Chest && py < 11)) tone = (52, 46, 44);
            if (part.Stuff == ArmorStuff.SunBear && part.Spot == ArmorSpot.Chest && py is >= 9 and <= 13 && px is >= 10 and <= 21) tone = (206, 150, 84);
            return Tinted(LeatherPartTexel(part.Spot, px, py), tone, 95);
        }
        var wood = part.Form == ArmorForm.Makeshift ? Tinted(LeatherPartTexel(ArmorSpot.Chest, px, py), (156, 108, 62), 95)
            : Tinted(OuterFormTexel(part with { Stuff = ArmorStuff.Copper }, px, py), (156, 108, 62), 118);
        // der Behelfspanzer zeigt seine Scheite
        return part.Form == ArmorForm.Makeshift && wood.A > 0 && px % 6 == 0 ? Shaded(wood, 0.55) : wood;
    }

    /// <summary>Die Stellen, an denen der Panda schwarz ist.</summary>
    private static bool BlackLimb(ArmorSpot spot) => spot is not (ArmorSpot.Helm or ArmorSpot.Chest);

    private static (int R, int G, int B) BearTone(ArmorStuff hide) => hide switch
    {
        ArmorStuff.PolarBear => (222, 216, 198),
        ArmorStuff.BlackBear => (62, 54, 50),
        ArmorStuff.PandaBear => (236, 232, 218),
        ArmorStuff.SunBear => (48, 40, 36),
        _ => (112, 78, 50),
    };

    /// <summary>Ein Bildpunkt in einer anderen Farbe, Licht und Schatten bleiben; <paramref name="from"/> ist die Helligkeit der alten Fläche.</summary>
    private static Texel Tinted(Texel t, (int R, int G, int B) to, double from)
    {
        if (t.A == 0) return t;
        double light = System.Math.Clamp((t.R * 0.3 + t.G * 0.59 + t.B * 0.11) / from, 0.25, 1.6);
        return Rgb(to.R * light, to.G * light, to.B * light);
    }

    /// <summary>Außenleder des Parkas: matt, olivbraun, alle acht Zeilen eine Steppnaht mit hellem Garn.</summary>
    private static Texel ParkaShell(int x, int y)
    {
        double n = Hashing.Unit(8931, x / 2, y / 2, 51) * 10 - 5;
        if (y % 8 == 0) return x % 4 < 2 ? Rgb(176 + n, 152 + n, 110 + n) : Rgb(66 + n, 54 + n, 38 + n);
        double puff = y % 8 is 1 or 7 ? -10 : y % 8 is 3 or 4 ? 7 : 0;
        return Rgb(112 + n + puff, 92 + n + puff, 62 + n * 0.7 + puff * 0.7);
    }

    /// <summary>Gewebter Überwurf: ungefärbte Wolle mit Streifen in Rostrot und Dunkelbraun.</summary>
    private static Texel PonchoWeave(int x, int y)
    {
        double n = Hashing.Unit(8932, x, y, 51) * 8 - 4 + ((x + y) % 2 == 0 ? 4 : -4);
        int row = y % 16;
        if (row is 2 or 3 or 4) return Rgb(150 + n, 62 + n, 38 + n);
        if (row is 6 or 10) return Rgb(72 + n, 50 + n, 36 + n);
        if (row is 7 or 8 or 9) return Rgb(186 + n, 126 + n, 66 + n);
        return Rgb(196 + n, 180 + n, 146 + n);
    }

    /// <summary>Helles Birkenholz: feine Maserung quer, wenige dunkle Augen.</summary>
    private static Texel BirchWood(int x, int y)
    {
        double grain = System.Math.Sin(y * 1.9 + Hashing.Unit(8933, x / 6, y, 51) * 2.2) * 8;
        double knot = Hashing.Unit(8934, x / 3, y / 2, 51) > 0.94 ? -48 : 0;
        return Rgb(208 + grain + knot, 180 + grain + knot, 132 + grain * 0.7 + knot * 0.8);
    }

    /// <summary>Bärenfell: lange Strähnen von oben nach unten, helle Spitzen und dunkle Tiefen.</summary>
    private static Texel BearFur((int R, int G, int B) c, int x, int y)
    {
        double strand = Hashing.Unit(8935, x, (y + x % 3 * 2) / 6, 51);
        double tone = (strand < 0.28 ? -17 : strand > 0.76 ? 19 : 0) + (Hashing.Unit(8936, x, y, 51) - 0.5) * 12 + (y % 6 == 5 ? -8 : 0);
        return Rgb(c.R + tone, c.G + tone * 0.9, c.B + tone * 0.8);
    }

    /// <summary>Die Hautseite eines Pelzes: helles, ungleiches Leder.</summary>
    private static Texel PeltInside(int x, int y)
    {
        double n = Hashing.Unit(8937, x / 3, y / 3, 51) * 16 - 8 + Hashing.Unit(8938, x, y, 51) * 6 - 3;
        return Rgb(194 + n, 160 + n, 118 + n * 0.8);
    }

    /// <summary>Holzleiste: Maserung längs, dunkle Fuge am Rand jeder Leiste.</summary>
    private static Texel Slat((int R, int G, int B) c, int x, int y)
    {
        double grain = System.Math.Sin(x * 1.7 + Hashing.Unit(8939, x, y / 7, 51) * 1.8) * 9 + (Hashing.Unit(8940, x, y, 51) - 0.5) * 7;
        if (x % 8 == 0) grain -= 34;
        return Rgb(c.R + grain, c.G + grain * 0.8, c.B + grain * 0.55);
    }
}
