using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Kacheln, aus denen die Körper der Rüstung und Kleidung gebaut sind (<c>Models.FormsArmor*.cs</c>): Oberflächen der Bauarten (Polster, Kette,
/// Platte, Schuppen, Lamellen, Brigantine, Leder) je Metall, Beschläge, Stoffe der Kleidung. Sie liegen im Bereich der Gruppe
/// (<see cref="BlockRegistry.TileFormArmor0"/>) und sind keine Gegenstandssymbole, sondern Oberflächen für kleine Quader: sie sehen überall gleich aus, weil ein Quader nur
/// einen Ausschnitt der Kachel zeigt (16 Pixel je Block, Ursprung an der Blockecke; die Kachel hat 32 × 32 Bildpunkte). Das Muster ist dasselbe wie das der Teile
/// an der Figur und der Symbole (Kettenringe, runde Schuppen, geschnürte Lamellen, Nietköpfe auf Leinen, gesteppte Leinwand), damit ein Teil am Boden so aussieht wie getragen.
/// <para>Die Metalle haben je fünf Kacheln in der Reihenfolge Kupfer, Bronze, Eisen, Stahl, Wismutbronze: <c>Plate + m</c> und so weiter.</para>
/// </summary>
public static class ArmorFormTiles
{
    // Stoffe, Leder, Beschläge: gesteppt, Fell, heller Pelz, gehärtetes Leder, Riemen, geglättete Kante, Messing, Dunkel (Öffnung, Schlitz), Zwirn, Knochen,
    // Helmzier aus Tuch und aus Fell, Leinen (Kleidung), Stroh, Gras, Bast, Sohle; ganz hinten (nach den Metallen) das Kapuzentuch, das dunkle Gras der Umhang-Innenseite,
    // Kante und Innenseite der Kapuze
    public const int PadLinen = 0, PadFur = 1, FurTrim = 2, Leather = 3, Strap = 4, Burnish = 5, Brass = 6, Dark = 7, Twine = 8, Bone = 9, CrestCloth = 10,
        CrestFur = 11, Linen = 12, Straw = 13, Grass = 14, Bast = 15, Sole = 16;

    // Metalle: je fünf Kacheln, Kupfer, Bronze, Eisen, Stahl, Wismutbronze (so viele und in der Folge von ArmorParts.AllMetals)
    public const int Metals = 5;
    public const int Plate = 17, Chain = 22, Scale = 27, Lamella = 32, Brigandine = 37, Bright = 42, Shadow = 47;

    /// <summary>So viele Kacheln werden gemalt; so viele reserviert <see cref="BlockRegistry.FormArmorTiles"/> höchstens.</summary>
    public const int Hood = 52, GrassInner = 53, HoodEdge = 54, HoodInner = 55;

    /// <summary>Imkerkleidung: helles, dicht gewebtes Leinen, der Schleier (ein Netz mit Löchern), weiches Handschuhleder.</summary>
    public const int Canvas = 56, Veil = 57, Glove = 58;

    /// <summary>Paket Kleidung (<c>Content/Clothing/TextureAtlas.Clothing.cs</c>): Parka, Poncho, Holz und Bärenfelle.</summary>
    public const int Parka = 59, Poncho = 60, MaskWood = 61, BrownPelt = 62, BlackPelt = 63, PolarPelt = 64, PeltSkin = 65, Wood = 66, WoodDark = 67;

    /// <summary>Panda- und Sonnenbär: weißes Fell (das Schwarze ist <see cref="BlackPelt"/>), fast schwarzes Fell und der helle Halsfleck.</summary>
    public const int PandaPelt = 68, SunPelt = 69, SunPatch = 70;

    public const int Count = 71;

    /// <summary>
    /// Die Metalle ab dem sechsten (Gruppe Metall) liegen mit demselben Abstand weiter hinten: Kachel der Bauart + <see cref="MetalAt"/>. Zwischen den Bauarten bleibt dort
    /// je eine Kachel frei, ebenso alles von <see cref="Count"/> bis <see cref="LaterFrom"/>.
    /// </summary>
    public const int LaterShift = 75, LaterMetals = 4, LaterFrom = Plate + LaterShift, LaterEnd = Shadow + LaterShift + LaterMetals;

    /// <summary>Geschneidertes Polster: gestepptes Tuch und Borte, je ungefärbt, in den zehn Farben und in Rosa.</summary>
    public const int Quilt0 = 128, QuiltTrim0 = Quilt0 + 12, QuiltEnd = QuiltTrim0 + 12;

    /// <summary>Was man zur ersten Kachel einer Bauart addiert, um die des Metalls an Stelle <paramref name="index"/> von <c>ArmorParts.AllMetals</c> zu bekommen.</summary>
    public static int MetalAt(int index) => index < Metals ? index : LaterShift + index - Metals;

    /// <summary>Die Stelle des Metalls zu dieser Kachel, oder −1 (keine Metallkachel).</summary>
    public static int MetalOf(int k) => k is >= Plate and < Hood ? (k - Plate) % Metals
        : k is >= LaterFrom and < LaterEnd && (k - LaterFrom) % Metals < LaterMetals ? Metals + (k - LaterFrom) % Metals : -1;

    /// <summary>Gibt es Schuppen, Lamellen und Brigantine aus diesem Metall?</summary>
    private static bool Made(int family, int metal) => family switch
    {
        Scale => ArmorParts.Exists(ArmorSpot.Chest, ArmorForm.Scale, ArmorParts.StuffOf(ArmorParts.AllMetals[metal])),
        Lamella => ArmorParts.Exists(ArmorSpot.Chest, ArmorForm.Lamellar, ArmorParts.StuffOf(ArmorParts.AllMetals[metal])),
        Brigandine => ArmorParts.Exists(ArmorSpot.Chest, ArmorForm.Brigandine, ArmorParts.StuffOf(ArmorParts.AllMetals[metal])),
        _ => true,
    };

    /// <summary>Alle Kacheln, die gemalt werden.</summary>
    public static IEnumerable<int> Painted => Enumerable.Range(0, Count).Concat(Enumerable.Range(LaterFrom, LaterEnd - LaterFrom).Where(k => MetalOf(k) is >= 0 and var m && Made(k - MetalAt(m), m))).Concat(Enumerable.Range(Quilt0, QuiltEnd - Quilt0));

    /// <summary>Die Kachel Nummer <paramref name="k"/> (0 bis <see cref="Count"/> − 1, dahinter die späteren Metalle) im Atlas.</summary>
    public static int Tile(int k) => BlockRegistry.TileFormArmor0 + k;
}

public static partial class TextureAtlas
{
    /// <summary>Bildpunkt (x, y) der Kachel; <c>null</c>, wenn die Kachel nicht in diesem Bereich liegt oder noch keiner sie malt.</summary>
    private static Texel? ArmorFormTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileFormArmor0 || tile >= BlockRegistry.TileFormArmor0 + BlockRegistry.FormArmorTiles) return null;
        int k = tile - BlockRegistry.TileFormArmor0;
        int m = ArmorFormTiles.MetalOf(k);
        if (k is >= ArmorFormTiles.Quilt0 and < ArmorFormTiles.QuiltEnd) return TailoredCloth((k - ArmorFormTiles.Quilt0) % 12, k >= ArmorFormTiles.QuiltTrim0, x, y);
        if (k >= ArmorFormTiles.Count && m < 0) return null;
        if (m >= 0)
        {
            var stuff = ArmorParts.StuffOf(ArmorParts.AllMetals[m]);
            return (k - ArmorFormTiles.MetalAt(m)) switch
            {
                ArmorFormTiles.Plate => ArmorPlate(stuff, x, y),
                ArmorFormTiles.Chain => ArmorMail(stuff, x, y),
                ArmorFormTiles.Scale => ScaleTexel(stuff, x, y, 4, 0),
                ArmorFormTiles.Lamella => LamellaTexel(stuff, x, y, 4, 0),
                ArmorFormTiles.Brigandine => ArmorBrigandine(stuff, x, y),
                ArmorFormTiles.Bright => ArmorBright(ArmorParts.AllMetals[m], x, y),
                _ => ArmorShadow(ArmorParts.AllMetals[m], x, y),
            };
        }
        return k switch
        {
            ArmorFormTiles.PadLinen => ArmorStuffPixel(ArmorLayer.Padding, ArmorStuff.Linen, x, y, 0, 0.45, 4),
            ArmorFormTiles.PadFur => ArmorStuffPixel(ArmorLayer.Padding, ArmorStuff.Fur, x, y, 0, 0.5, 4),
            ArmorFormTiles.FurTrim => ArmorStuffPixel(ArmorLayer.Padding, ArmorStuff.Fur, x, y, 0, 0.05, 4),
            ArmorFormTiles.Leather => LeatherGrain(HardLeather, x, y, 0),
            ArmorFormTiles.Strap => Strap(x, y),
            ArmorFormTiles.Burnish => LeatherGrain(LeatherLight, x, y, 0),
            ArmorFormTiles.Brass => ArmorBrass(x, y),
            ArmorFormTiles.Dark => ArmorDark(x, y),
            ArmorFormTiles.Twine => ArmorTwine(x, y),
            ArmorFormTiles.Bone => ArmorBone(x, y),
            ArmorFormTiles.CrestCloth => ArmorCrestCloth(x, y),
            ArmorFormTiles.CrestFur => ArmorCrestFur(x, y),
            ArmorFormTiles.Linen => ArmorLinenCloth(x, y),
            ArmorFormTiles.Straw => ArmorStraw(x, y),
            ArmorFormTiles.Grass => ArmorGrass(x, y),
            ArmorFormTiles.Bast => ArmorBast(x, y),
            ArmorFormTiles.Sole => ArmorSole(x, y),
            ArmorFormTiles.Hood => ArmorHoodCloth(x, y),
            ArmorFormTiles.GrassInner => ArmorGrassInner(x, y),
            ArmorFormTiles.HoodEdge => ArmorHoodShade(x, y, 0.76),
            ArmorFormTiles.HoodInner => ArmorHoodShade(x, y, 0.56),
            ArmorFormTiles.Canvas => ArmorCanvas(x, y),
            ArmorFormTiles.Veil => ArmorVeil(x, y),
            ArmorFormTiles.Glove => ArmorGlove(x, y),
            _ => ClothingTexel(k, x, y),
        };
    }

    /// <summary>
    /// Blech einer Platte: wie an den Teilen (Kupfer getrieben mit Grünspan, Bronze warm, Eisen matt mit Rost, Stahl blank mit Glanzstreifen), aber ohne die Wölbung
    /// des Symbols und etwas gedämpfter, denn ein kleiner Körper mit blankem Stahl ginge sonst im Licht unter (die Figur dunkelt ihn ebenso ab).
    /// </summary>
    private static Texel ArmorPlate(ArmorStuff stuff, int x, int y)
    {
        var p = ArmorStuffPixel(ArmorLayer.Outer, stuff, x, y, 0.3, 0.45, 4);
        return stuff == ArmorStuff.Steel ? Shaded(p, 0.8) : p;
    }

    /// <summary>Ringgeflecht der Kette, im Kontrast gemildert: das Muster aus Ring und Lücke ist bei kleinen Körpern sonst ein Schachbrett.</summary>
    private static Texel ArmorMail(ArmorStuff stuff, int x, int y)
    {
        var p = ArmorStuffPixel(ArmorLayer.Chain, stuff, x, y, 0, 0.5, 4);
        var c = ArmorTone(ArmorParts.MetalOf(stuff)!.Value);
        double k = stuff == ArmorStuff.Steel ? 0.62 : 0.66;
        return Rgb(p.R * 0.62 + c.R * k * 0.38, p.G * 0.62 + c.G * k * 0.38, p.B * 0.62 + c.B * k * 0.38);
    }

    /// <summary>Brigantine: kräftiges Leinen mit den Nietköpfen des Metalls in Reihen (vier Bildpunkte breit, fünf hoch), jeder mit Glanz oben links und kurzem Schatten.</summary>
    private static Texel ArmorBrigandine(ArmorStuff stuff, int x, int y)
    {
        double n = ArmorNoise(8711, x, y) * 5;
        double weave = x % 2 == 0 && y % 2 == 0 ? 8 : x % 2 == 1 && y % 2 == 1 ? -10 : 0;
        double tone = n + weave;
        int rx = x % 4, ry = y % 5;
        if (rx < 2 && ry < 2) return Worked(stuff, x, y, rx == 0 && ry == 0 ? 74 : rx == 1 && ry == 1 ? -14 : 28);
        if (rx is 1 or 2 && ry is 1 or 2 && !(rx == 1 && ry == 1) || rx == 0 && ry == 2) tone -= 36; // kurzer Schatten rechts und unten
        return Rgb(170 + tone, 152 + tone, 118 + tone * 0.9);
    }

    private static double ArmorNoise(int seed, int x, int y) => Hashing.Unit(seed, x, y, 51) * 2 - 1;

    /// <summary>Blankes Metall für Niete, Kanten und Zierleisten: heller als die Fläche, mit schrägem Glanzstreifen.</summary>
    private static Texel ArmorBright(Metal metal, int x, int y)
    {
        var c = ArmorTone(metal);
        double tone = (metal == Metal.Steel ? 30 : 48) + ArmorNoise(8901, x, y) * 5 + ((x + y) % 12 < 2 ? 22 : 0);
        return Rgb(c.R + tone, c.G + tone, c.B + tone);
    }

    /// <summary>Dunkles Metall für Fugen, Bänder und die Unterseite der Lamellen.</summary>
    private static Texel ArmorShadow(Metal metal, int x, int y)
    {
        var c = ArmorTone(metal);
        double n = ArmorNoise(8902, x, y) * 3, k = 0.4;
        return Rgb(c.R * k + n, c.G * k + n, c.B * k + n);
    }

    /// <summary>Stumpfes Messing der Schnallen und Beschläge, fein gebürstet.</summary>
    private static Texel ArmorBrass(int x, int y)
    {
        var c = ArmorTone(Metal.Bronze);
        double tone = (x * 3 + y) % 10 < 2 ? 26 : 0;
        return Rgb(c.R + tone + ArmorNoise(8903, x, y) * 6, c.G + tone + ArmorNoise(8903, x, y) * 6, c.B + tone * 0.6 + ArmorNoise(8903, x, y) * 4);
    }

    /// <summary>Dunkel: Öffnungen, Sehschlitze, das Innere einer Haube.</summary>
    private static Texel ArmorDark(int x, int y) => Rgb(30 + ArmorNoise(8904, x, y) * 3, 25 + ArmorNoise(8904, x, y) * 3, 28 + ArmorNoise(8904, x, y) * 3);

    /// <summary>Flachszwirn, schräg gedreht, braun.</summary>
    private static Texel ArmorTwine(int x, int y)
    {
        double k = (x * 2 + y) % 8 < 4 ? 1.1 : 0.82;
        double n = ArmorNoise(8905, x, y) * 0.05;
        return Rgb(178 * (k + n), 132 * (k + n), 80 * (k + n));
    }

    /// <summary>Knochen: elfenbeinfarben, feine Längsrillen.</summary>
    private static Texel ArmorBone(int x, int y)
    {
        double tone = (x * 5) % 7 == 0 ? -22 : (x * 5) % 7 == 3 ? 8 : 0;
        return Rgb(232 + tone + ArmorNoise(8906, x, y) * 5, 222 + tone + ArmorNoise(8906, x, y) * 5, 192 + tone * 0.9 + ArmorNoise(8906, x, y) * 5);
    }

    /// <summary>Helmzier aus Tuch: heller Leinenstoff mit Falten im Wind.</summary>
    private static Texel ArmorCrestCloth(int x, int y)
    {
        double fold = System.Math.Sin(x * 0.62 + y * 0.28) * 22;
        double tone = fold + (x % 2 == 0 && y % 2 == 0 ? 6 : x % 2 == 1 && y % 2 == 1 ? -10 : 0);
        return Rgb(212 + tone, 198 + tone, 162 + tone * 0.9);
    }

    /// <summary>Helmzier aus Fell: senkrechte Borsten in braunen und hellen Strähnen.</summary>
    private static Texel ArmorCrestFur(int x, int y)
    {
        double strand = Hashing.Unit(8731, x, y / 6, 18);
        double tone = (strand < 0.3 ? -30 : strand > 0.7 ? 24 : 0) + ArmorNoise(8732, x, y) * 8;
        return strand > 0.78 ? Rgb(206 + tone, 186 + tone, 148 + tone) : Rgb(142 + tone, 100 + tone * 0.85, 60 + tone * 0.7);
    }

    /// <summary>Gewebtes Leinen der Kleidung (die Farbe des Hemdes im Symbol), Kette und Schuss im Schachbrett.</summary>
    private static Texel ArmorLinenCloth(int x, int y)
    {
        bool warp = ((x >> 1) + (y >> 1) & 1) == 0;
        bool high = warp ? (x & 1) == 0 : (y & 1) == 0;
        double k = 1 + (high ? 0.045 : -0.05) + ArmorNoise(8907, x, y) * 0.03;
        return Rgb(222 * k, 212 * k, 186 * k);
    }

    /// <summary>Strohgeflecht: breite Zöpfe, jede Reihe um eine halbe versetzt, hell und dunkel, dazwischen dunkle Nähte.</summary>
    private static Texel ArmorStraw(int x, int y)
    {
        int row = y / 3, sx = x + row % 2 * 3;
        if (y % 3 == 2) return Rgb(142 + ArmorNoise(8908, x, y) * 6, 114 + ArmorNoise(8908, x, y) * 6, 54);
        bool light = sx / 6 % 2 == 0;
        double n = ArmorNoise(8909, x, y) * 7;
        return light ? Rgb(220 + n, 192 + n, 108 + n * 0.6) : Rgb(178 + n, 148 + n, 72 + n * 0.6);
    }

    /// <summary>Getrocknetes Gras: senkrechte Halme in drei Tönen, hier und da unterbrochen.</summary>
    private static Texel ArmorGrass(int x, int y)
    {
        double n = ArmorNoise(8910, x, y) * 10;
        double cut = Hashing.Unit(8911, x, y / 5, 21);
        double lift = cut > 0.8 ? 16 : cut < 0.12 ? -22 : 0;
        return (x % 3) switch
        {
            0 => Rgb(190 + n + lift, 170 + n + lift, 86 + n * 0.6),
            1 => Rgb(148 + n + lift, 142 + n + lift, 66 + n * 0.6),
            _ => Rgb(168 + n + lift, 154 + n + lift, 74 + n * 0.6),
        };
    }

    /// <summary>Bast: grobes Geflecht in zwei Tönen (Schachbrett), wie die Sandalen im Symbol.</summary>
    private static Texel ArmorBast(int x, int y)
    {
        double n = ArmorNoise(8912, x, y) * 7;
        return (x + y) % 2 == 0 ? Rgb(204 + n, 172 + n, 100 + n * 0.6) : Rgb(162 + n, 134 + n, 70 + n * 0.6);
    }

    /// <summary>
    /// Kapuzentuch: glattes Leinen im Ton von ungebleichtem Flachs, wie an der Figur. Nur weiche, senkrechte Falten und kaum sichtbare Fäden: ein deutliches Webmuster
    /// wirkt auf den kleinen Quadern wie Mauerwerk.
    /// </summary>
    private static Texel ArmorHoodCloth(int x, int y)
    {
        double fold = System.Math.Sin(x * System.Math.PI / 8 + System.Math.Sin(y * System.Math.PI / 16) * 0.7) * 0.035;
        double k = 1 + fold + ((x + y & 1) == 0 ? 0.012 : -0.012) + ArmorNoise(8915, x, y) * 0.018;
        return Rgb(174 * k, 157 * k, 120 * k);
    }

    /// <summary>Dasselbe Tuch dunkler: die Kante der Kapuze und ihre Innenseite im Schatten.</summary>
    private static Texel ArmorHoodShade(int x, int y, double shade)
    {
        var c = ArmorHoodCloth(x, y);
        return Rgb(c.R * shade, c.G * shade, c.B * shade);
    }

    /// <summary>Die Innenseite des Grasumhangs: dasselbe Gras, aber im Schatten (dunkel, bräunlich).</summary>
    private static Texel ArmorGrassInner(int x, int y)
    {
        var g = ArmorGrass(x, y);
        return Rgb(g.R * 0.42, g.G * 0.4, g.B * 0.36);
    }

    /// <summary>Imkerleinen: fast weiß, dicht gewebt, leichte senkrechte Falten.</summary>
    private static Texel ArmorCanvas(int x, int y)
    {
        double fold = System.Math.Sin(x * System.Math.PI / 8 + System.Math.Sin(y * System.Math.PI / 16) * 0.8) * 0.03;
        double k = 1 + fold + ((x + y & 1) == 0 ? 0.014 : -0.014) + ArmorNoise(8921, x, y) * 0.014;
        return Rgb(228 * k, 224 * k, 208 * k);
    }

    /// <summary>Schleier: dunkle Fäden im Raster von vier Bildpunkten, dazwischen sieht man hindurch.</summary>
    private static Texel ArmorVeil(int x, int y)
    {
        if (x % 3 != 0 && y % 3 != 0) return (0, 0, 0, 0);
        double n = ArmorNoise(8922, x, y) * 5;
        return Rgb(46 + n, 43 + n, 38 + n);
    }

    /// <summary>Weiches, helles Handschuhleder mit feiner Narbung.</summary>
    private static Texel ArmorGlove(int x, int y)
    {
        double n = ArmorNoise(8923, x, y) * 9 + ((x * 5 + y * 3) % 11 < 2 ? -8 : 0);
        return Rgb(172 + n, 130 + n * 0.9, 82 + n * 0.7);
    }

    /// <summary>Dunkle Ledersohle mit feinen Rillen.</summary>
    private static Texel ArmorSole(int x, int y)
    {
        double n = ArmorNoise(8913, x, y) * 6;
        double groove = y % 5 == 0 ? -14 : 0;
        return Rgb(70 + n + groove, 44 + n * 0.8 + groove * 0.7, 28 + n * 0.6 + groove * 0.5);
    }
}
