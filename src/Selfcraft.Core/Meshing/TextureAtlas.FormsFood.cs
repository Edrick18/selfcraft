using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Kacheln, aus denen die Körper der Nahrung gebaut sind (<c>Models.FormsFood*.cs</c>): Oberflächen für kleine Quader, keine Gegenstandssymbole. Sie liegen im Bereich
/// der Gruppe „Nahrung“ ab <see cref="BlockRegistry.TileFormFood0"/> (höchstens <see cref="BlockRegistry.FormFoodTiles"/>). Ein kleiner Quader zeigt nur einen Ausschnitt der Kachel
/// (Block-Pixel mal zwei ergibt den Bildpunkt, die Höhe läuft im Bild von unten nach oben), darum sind alle Oberflächen schlichte, in der Fläche gleichmäßige Muster; keine Kachel
/// hängt davon ab, wo genau ein Quader sitzt.
/// </summary>
public static class FoodParts
{
    public const int
        // Fleisch, Eier, Fett
        RawMeat = 0, RawFat = 1, Bone = 2, CookedMeat = 3, CookedInside = 4, RawPoultry = 5, CookedPoultry = 6, EggShell = 7, EggFertile = 8, FriedWhite = 9, FriedEdge = 10, EggYolk = 11, Tallow = 12,
        // Gemüse und Obst
        Berry = 13, LeafGreen = 14, Grape = 15, StemBrown = 16, Carrot = 17, Onion = 18, OnionPaper = 19, TurnipWhite = 20, TurnipPurple = 21, Cabbage = 22, CabbageDark = 23, Parsnip = 24,
        Bean = 25, PodGreen = 26, PeanutShell = 27, PineappleSkin = 28, PineappleLeaf = 29, PineappleFlesh = 30, PumpkinSkin = 31, PumpkinFlesh = 32,
        CassavaBark = 33, CassavaSoaked = 34, CassavaWhite = 35, FennelBulb = 36, Licorice = 37, LicoriceCut = 38,
        // Körner, Mehl, Teig
        GrainSpelt = 39, GrainRye = 40, GrainAmaranth = 41, GrainRoasted = 42, GrainRice = 43, GrainSunflower = 44, GrainFlax = 45, GrainSoaked = 46, GrainMalt = 47, Sprout = 48,
        Flour = 49, Sackcloth = 50, Dough = 51,
        // Brot und Belag
        CrustSide = 52, CrustFlat = 53, CrustLoaf = 54, CrumbBread = 55, Lettuce = 56, CheeseCut = 57, CheeseRind = 58, Ham = 59, Butter = 60,
        // roher Deckel (Pasteten und Kuchen baut sonst Models.Pies.cs aus den Kacheln vom Brett)
        PieRaw = 61,
        // Honig, Milch, Tuch
        CombFace = 62, CombEdge = 63, Curd = 64, CheeseFresh = 65, Twine = 66, HoneyDrip = 67,
        // Nachbesserung: Geflügel als ganzer Vogel (dunkle Kanten, tiefere Haut), Erdnuss mit Kernen
        PoultryCrisp = 68, PoultryDeep = 69, PeanutKernel = 70, PeanutInner = 71,
        // Mehl, Teig und Kruste je Getreide (Dinkel nimmt Flour, Dough und CrustLoaf), dazu verkohlte Kruste
        FlourRye = 72, FlourFlax = 73, FlourRice = 74, FlourCassava = 75, FlourAmaranth = 76, FlourSunflower = 77,
        DoughRye = 78, DoughFlax = 79, DoughRice = 80, DoughCassava = 81, DoughAmaranth = 82, DoughSunflower = 83,
        CrustRye = 84, CrustFlax = 85, CrustRice = 86, CrustCassava = 87, CrustAmaranth = 88, CrustSunflower = 89, CrustCharred = 90;

    /// <summary>So viele Kacheln werden gemalt (höchstens <see cref="BlockRegistry.FormFoodTiles"/>).</summary>
    public const int Count = 91;

    /// <summary>Die Kachel Nummer <paramref name="k"/> (0 bis <see cref="Count"/> − 1) im Atlas.</summary>
    public static int Tile(int k) => BlockRegistry.TileFormFood0 + k;
}

public static partial class TextureAtlas
{
    /// <summary>Bildpunkt (x, y) der Kachel; <c>null</c>, wenn die Kachel nicht in diesem Bereich liegt oder noch keiner sie malt.</summary>
    private static Texel? FoodFormTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileFormFood0 || tile >= BlockRegistry.TileFormFood0 + BlockRegistry.FormFoodTiles) return null;
        int k = tile - BlockRegistry.TileFormFood0;
        return k < FoodParts.Count ? FdPaint(k, x, y) : null;
    }

    private static Texel FdPaint(int k, int x, int y) => k switch
    {
        FoodParts.RawMeat => FdRawMeat(x, y),
        FoodParts.RawFat => FdRawFat(x, y),
        FoodParts.Bone => FdBone(x, y),
        FoodParts.CookedMeat => FdCookedMeat(x, y),
        FoodParts.CookedInside => FdCookedInside(x, y),
        FoodParts.RawPoultry => FdRawPoultry(x, y),
        FoodParts.CookedPoultry => FdCookedPoultry(x, y),
        FoodParts.EggShell => FdEggShell(x, y),
        FoodParts.EggFertile => FdEggFertile(x, y),
        FoodParts.FriedWhite => FdFriedWhite(x, y),
        FoodParts.FriedEdge => FdFriedEdge(x, y),
        FoodParts.EggYolk => FdEggYolk(x, y),
        FoodParts.Tallow => FdTallow(x, y),
        FoodParts.Berry => FdBerry(x, y),
        FoodParts.LeafGreen => FdLeaf(x, y),
        FoodParts.Grape => FdGrape(x, y),
        FoodParts.StemBrown => FdStem(x, y),
        FoodParts.Carrot => FdCarrot(x, y),
        FoodParts.Onion => FdOnion(x, y),
        FoodParts.OnionPaper => FdOnionPaper(x, y),
        FoodParts.TurnipWhite => FdTurnipWhite(x, y),
        FoodParts.TurnipPurple => FdTurnipPurple(x, y),
        FoodParts.Cabbage => FdCabbage(x, y, false),
        FoodParts.CabbageDark => FdCabbage(x, y, true),
        FoodParts.Parsnip => FdParsnip(x, y),
        FoodParts.Bean => FdBean(x, y),
        FoodParts.PodGreen => FdPod(x, y),
        FoodParts.PeanutShell => FdPeanut(x, y),
        FoodParts.PineappleSkin => FdPineappleSkin(x, y),
        FoodParts.PineappleLeaf => FdPineappleLeaf(x, y),
        FoodParts.PineappleFlesh => FdPineappleFlesh(x, y),
        FoodParts.PumpkinSkin => FdPumpkinSkin(x, y),
        FoodParts.PumpkinFlesh => FdPumpkinFlesh(x, y),
        FoodParts.CassavaBark => FdCassavaBark(x, y),
        FoodParts.CassavaSoaked => FdCassavaSoaked(x, y),
        FoodParts.CassavaWhite => FdCassavaWhite(x, y),
        FoodParts.FennelBulb => FdFennel(x, y),
        FoodParts.Licorice => FdLicorice(x, y),
        FoodParts.LicoriceCut => FdLicoriceCut(x, y),
        FoodParts.GrainSpelt => FdKernels(x, y, 8501, 4, (214, 176, 96), (150, 112, 50), (246, 222, 156), 2.1, 1.4, 1),
        FoodParts.GrainRye => FdKernels(x, y, 8511, 4, (152, 130, 78), (92, 74, 38), (200, 180, 122), 2.2, 1.2, 0.5, groove: true),
        FoodParts.GrainAmaranth => FdKernels(x, y, 8521, 2, (202, 150, 96), (122, 82, 50), (238, 206, 156), 0.95, 0.95, 0),
        FoodParts.GrainRoasted => FdKernels(x, y, 8531, 4, (112, 66, 30), (58, 30, 12), (166, 108, 56), 2.1, 1.4, 1),
        FoodParts.GrainRice => FdKernels(x, y, 8541, 4, (250, 246, 232), (230, 224, 206), (255, 255, 250), 2.3, 1.0, 0.6),
        FoodParts.GrainSunflower => FdSunflower(x, y),
        FoodParts.GrainFlax => FdKernels(x, y, 8561, 4, (156, 90, 36), (88, 42, 14), (230, 168, 88), 1.9, 1.2, 1),
        FoodParts.GrainSoaked => FdKernels(x, y, 8571, 4, (228, 208, 152), (160, 136, 84), (252, 242, 204), 2.1, 1.4, 1),
        FoodParts.GrainMalt => FdKernels(x, y, 8581, 4, (202, 122, 40), (128, 70, 20), (244, 176, 90), 2.1, 1.4, 1),
        FoodParts.Sprout => FdSprout(x, y),
        FoodParts.Flour => FdFlour(x, y),
        FoodParts.Sackcloth => FdSackcloth(x, y),
        FoodParts.Dough => FdDough(x, y),
        FoodParts.CrustSide => FdCrustSide(x, y),
        FoodParts.CrustFlat => FdCrustFlat(x, y),
        FoodParts.CrustLoaf => FdCrustLoaf(x, y),
        FoodParts.CrumbBread => FdCrumb(x, y),
        FoodParts.Lettuce => FdLettuce(x, y),
        FoodParts.CheeseCut => FdCheeseCut(x, y),
        FoodParts.CheeseRind => FdCheeseRind(x, y),
        FoodParts.Ham => FdHam(x, y),
        FoodParts.Butter => FdButter(x, y),
        FoodParts.PieRaw => FdPieRaw(x, y),
        FoodParts.CombFace => FdCombFace(x, y),
        FoodParts.CombEdge => FdCombEdge(x, y),
        FoodParts.Curd => FdCurd(x, y),
        FoodParts.CheeseFresh => FdCheeseFresh(x, y),
        FoodParts.Twine => FdTwine(x, y),
        FoodParts.HoneyDrip => FdHoneyDrip(x, y),
        FoodParts.PoultryCrisp => FdPoultryCrisp(x, y),
        FoodParts.PoultryDeep => FdPoultryDeep(x, y),
        FoodParts.PeanutKernel => FdPeanutKernel(x, y),
        FoodParts.PeanutInner => FdPeanutInner(x, y),
        // Mehl: Grundton und wie viele dunkle Kleiestückchen
        FoodParts.FlourRye => FdFlourOf(x, y, 8741, (214, 200, 172), (132, 112, 80), 0.07),
        FoodParts.FlourFlax => FdFlourOf(x, y, 8743, (196, 164, 122), (106, 62, 30), 0.12),
        FoodParts.FlourRice => FdFlourOf(x, y, 8745, (244, 247, 251), (214, 220, 232), 0.06),
        FoodParts.FlourCassava => FdFlourOf(x, y, 8747, (250, 236, 200), (224, 202, 150), 0.04),
        FoodParts.FlourAmaranth => FdFlourOf(x, y, 8749, (232, 204, 176), (160, 104, 80), 0.08),
        FoodParts.FlourSunflower => FdFlourOf(x, y, 8751, (212, 200, 174), (70, 62, 54), 0.09),
        FoodParts.DoughRye => FdDoughOf(x, y, 8761, (192, 168, 120), (120, 96, 60), 0.06),
        FoodParts.DoughFlax => FdDoughOf(x, y, 8765, (178, 142, 96), (96, 52, 24), 0.11),
        FoodParts.DoughRice => FdDoughOf(x, y, 8769, (240, 236, 224), (252, 251, 246), 0.07),
        FoodParts.DoughCassava => FdDoughOf(x, y, 8773, (240, 220, 168), (252, 240, 208), 0.04),
        FoodParts.DoughAmaranth => FdDoughOf(x, y, 8777, (216, 180, 138), (150, 92, 68), 0.07),
        FoodParts.DoughSunflower => FdDoughOf(x, y, 8781, (206, 188, 142), (80, 70, 56), 0.08),
        FoodParts.CrustRye => FdCrustOf(x, y, 8791, (126, 80, 42), (178, 132, 82), (232, 214, 184), 0.03),
        FoodParts.CrustFlax => FdCrustOf(x, y, 8795, (138, 82, 40), (188, 130, 70), (74, 36, 14), 0.10),
        FoodParts.CrustRice => FdCrustOf(x, y, 8799, (216, 174, 100), (244, 220, 164), (252, 244, 222), 0.03),
        FoodParts.CrustCassava => FdCrustOf(x, y, 8803, (206, 152, 74), (246, 208, 128), (250, 232, 186), 0.03),
        FoodParts.CrustAmaranth => FdCrustOf(x, y, 8807, (162, 92, 50), (214, 148, 96), (116, 56, 34), 0.07),
        FoodParts.CrustSunflower => FdCrustOf(x, y, 8811, (170, 114, 50), (216, 168, 92), (64, 54, 44), 0.08),
        FoodParts.CrustCharred => FdCharred(x, y),
        _ => Rgb(255, 0, 255),
    };

    // ---------------- Hilfen ----------------

    /// <summary>Rauschen von −0,5 bis 0,5 je Bildpunkt.</summary>
    private static double FdN(int seed, int x, int y) => Hashing.Unit(seed, x, y, 51) - 0.5;

    /// <summary>Wahrscheinlichkeit von 0 bis 1 je Bildpunkt (für Sprenkel).</summary>
    private static double FdU(int seed, int x, int y) => Hashing.Unit(seed, x, y, 53);

    private static Texel FdTone((int R, int G, int B) c, double k) => Rgb(c.R * k, c.G * k, c.B * k);

    // ---------------- Fleisch, Eier, Fett ----------------

    /// <summary>Rohes Fleisch: tiefrot mit waagerechten Fasern und hellen Fettadern, die rosa Säume haben.</summary>
    private static Texel FdRawMeat(int x, int y)
    {
        double fib = FdN(8101, x, y) * 0.16 + (y % 4 == 0 ? -0.06 : 0);
        double marble = Value(8102, x, y, 8) * 0.55 + Value(8103, x, y, 4) * 0.45;
        if (marble > 0.45) return Rgb(238 + fib * 30, 204 + fib * 30, 196 + fib * 30);
        double k = 1 + fib + Value(8104, x, y, 16) * 0.07;
        if (marble > 0.32) k *= 1.14;
        return Rgb(186 * k, 44 * k, 56 * k);
    }

    private static Texel FdRawFat(int x, int y)
    {
        double k = 1 + FdN(8111, x, y) * 0.06 + Value(8112, x, y, 8) * 0.04;
        if (Value(8113, x, y, 4) > 0.5) k *= 0.93;
        return Rgb(242 * k, 230 * k, 200 * k);
    }

    private static Texel FdBone(int x, int y)
    {
        double k = 1 + FdN(8121, x, y) * 0.07 + (x % 8 < 2 ? -0.10 : x % 8 == 4 ? 0.05 : 0) + Value(8122, x, y, 8) * 0.04;
        return Rgb(234 * k, 224 * k, 196 * k);
    }

    /// <summary>Gebratenes Fleisch: braune Kruste mit dunklen Röststreifen und glänzenden Stellen.</summary>
    private static Texel FdCookedMeat(int x, int y)
    {
        double n = FdN(8131, x, y), v = Value(8132, x, y, 8);
        if ((x + y) % 14 < 2) return Rgb(100 + n * 14, 56 + n * 10, 30 + n * 8);
        double k = 1 + n * 0.14 + v * 0.12;
        if (v > 0.4) return Rgb(184 * k, 126 * k, 72 * k);
        return Rgb(142 * k, 88 * k, 50 * k);
    }

    private static Texel FdCookedInside(int x, int y)
    {
        double k = 1 + FdN(8141, x, y) * 0.10 + (y % 4 == 0 ? -0.07 : 0) + Value(8142, x, y, 8) * 0.05;
        return Rgb(214 * k, 170 * k, 134 * k);
    }

    /// <summary>Rohes Geflügel: blassrosa Haut mit Gänsehaut-Pünktchen.</summary>
    private static Texel FdRawPoultry(int x, int y)
    {
        double k = 1 + FdN(8151, x, y) * 0.05 + Value(8152, x, y, 8) * 0.05;
        if (x % 3 == 1 && y % 3 == 1) return Rgb(252 * k, 222 * k, 208 * k);
        if (x % 3 == 2 && y % 3 == 2) k *= 0.92;
        return Rgb(238 * k, 186 * k, 172 * k);
    }

    private static Texel FdCookedPoultry(int x, int y)
    {
        double v = Value(8161, x, y, 8), k = 1 + FdN(8162, x, y) * 0.10;
        if (v > 0.30) return Rgb(150 * k, 78 * k, 28 * k);
        if (v < -0.35 || FdU(8163, x, y) < 0.04) return Rgb(240 * k, 182 * k, 90 * k);
        return Rgb(198 * k, 116 * k, 44 * k);
    }

    /// <summary>Gebratenes Geflügel, dunkle Kanten: Flügelspitzen, Bürzel und Hals sind knusprig braun bis fast schwarz.</summary>
    private static Texel FdPoultryCrisp(int x, int y)
    {
        double n = FdN(8301, x, y), v = Value(8302, x, y, 4);
        if (v > 0.35) return Rgb(76 + n * 14, 38 + n * 8, 16 + n * 6);
        if (FdU(8303, x, y) < 0.06) return Rgb(196, 118, 44);
        return Rgb(124 * (1 + n * 0.14), 62 * (1 + n * 0.14), 24 * (1 + n * 0.14));
    }

    /// <summary>Rohes Geflügel, Flügelspitzen und Hals: ein Ton tiefer und bläulicher rosa als die Brust, mit größeren Gänsehaut-Noppen.</summary>
    private static Texel FdPoultryDeep(int x, int y)
    {
        double k = 1 + FdN(8311, x, y) * 0.06 + Value(8312, x, y, 8) * 0.06;
        if (x % 4 == 1 && y % 4 == 2) return Rgb(240 * k, 190 * k, 186 * k);
        if (x % 4 == 3 && y % 4 == 0) k *= 0.86;
        return Rgb(214 * k, 144 * k, 140 * k);
    }

    private static Texel FdEggShell(int x, int y)
    {
        double k = 1 + FdN(8171, x, y) * 0.03 + Value(8172, x, y, 16) * 0.03;
        if (FdU(8173, x, y) < 0.04) return Rgb(196, 182, 152);
        return Rgb(242 * k, 230 * k, 204 * k);
    }

    /// <summary>Befruchtetes Ei: bräunliche Schale mit dunklen Sprenkeln und ein paar roten Flecken.</summary>
    private static Texel FdEggFertile(int x, int y)
    {
        double k = 1 + FdN(8181, x, y) * 0.05 + Value(8182, x, y, 16) * 0.05;
        double h = FdU(8183, x, y);
        if (h < 0.014) return Rgb(176, 48, 44);
        if (h < 0.10) return Rgb(146, 104, 66);
        return Rgb(218 * k, 176 * k, 130 * k);
    }

    private static Texel FdFriedWhite(int x, int y)
    {
        double k = 1 + FdN(8191, x, y) * 0.025 + Value(8192, x, y, 8) * 0.03;
        if (Value(8193, x, y, 4) > 0.55) return Rgb(238, 240, 238);
        if (x % 16 is 4 or 5 && y % 16 is 3 or 4) return Rgb(255, 255, 252);
        return Rgb(252 * k, 250 * k, 244 * k);
    }

    private static Texel FdFriedEdge(int x, int y)
    {
        double n = FdN(8201, x, y), k = 1 + n * 0.12;
        if (Value(8202, x, y, 4) > 0.25) return Rgb(172 + n * 20, 110 + n * 12, 42);
        return Rgb(230 * k, 182 * k, 88 * k);
    }

    /// <summary>Dotter: sattes Orange, links oben ein heller Glanzpunkt.</summary>
    private static Texel FdEggYolk(int x, int y)
    {
        if (x is 13 or 14 && y is 13 or 14 && !(x == 14 && y == 14)) return Rgb(255, 228, 120);
        double k = 1 + FdN(8211, x, y) * 0.05 - (x + y > 40 ? 0.10 : 0);
        return Rgb(250 * k, 180 * k, 28 * k);
    }

    private static Texel FdTallow(int x, int y)
    {
        double k = 1 + FdN(8221, x, y) * 0.04 + Value(8222, x, y, 8) * 0.05;
        if (Value(8223, x, y, 4) > 0.45) return Rgb(230 * k, 216 * k, 178 * k);
        return Rgb(246 * k, 240 * k, 222 * k);
    }
}
