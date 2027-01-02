using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Kacheln, aus denen die Körper der Gefäße und Flüssigkeiten gebaut sind (<c>Models.FormsVessel.cs</c>): je Flüssigkeit ein Spiegel (von oben gesehen, satt
/// gefärbt, mit einem Glanzfleck), die vier Mahlzeiten, das Innere von Ton und Holz, das Holz des Eimers mit Reifen und der Ton des Tiegels. Sie liegen im
/// Bereich <see cref="BlockRegistry.TileFormVessel0"/> und sind keine Gegenstandssymbole, sondern Oberflächen: ein kleiner Quader zeigt nur einen Ausschnitt der
/// Kachel (je Pixel des Blocks zwei Bildpunkte der Kachel, Seiten wie Blöcke: oben links im Bild ist oben). Die Spiegel liegen so, dass der Glanzfleck (Bildpunkte 13 bis 16
/// | 13 bis 15) in der Mitte eines Eimers oder Bechers sitzt; der Eimer hat seine Reifen auf den Zeilen für die Höhen 3 bis 4 und 8 bis 9 Pixel (Zeile = 32 − 2 × Höhe).
/// </summary>
public static class VesselForms
{
    public const int Water = 0, Lime = 1, Milk = 2, GrapeJuice = 3, BerryJuice = 4, PineappleJuice = 5, GrapeWine = 6, BerryWine = 7, PineappleWine = 8,
        Wort = 9, Beer = 10, Vodka = 11, Honey = 12, Mead = 13, Tan = 14, HoneyTincture = 15,
        MeatStew = 16, VegetableStew = 17, Porridge = 18, Eggs = 19,
        InsideRaw = 20, InsideFired = 21, InsideWood = 22, BucketWood = 23, BucketRim = 24, CrucibleClay = 25, LimeWater = 26, WeakTan = 27;

    /// <summary>So viele Kacheln malt die Gruppe; so viele sind es höchstens (<see cref="BlockRegistry.FormVesselTiles"/>).</summary>
    public const int Count = 28;

    /// <summary>Die Kachel Nummer <paramref name="k"/> (0 bis <see cref="Count"/> − 1) im Atlas.</summary>
    public static int Tile(int k) => BlockRegistry.TileFormVessel0 + k;

    /// <summary>Die Kachel mit dem Spiegel dieses Getränks: aus dieser Gruppe in der Reihenfolge von <see cref="Drinks.All"/>, die der Pakete aus ihrem eigenen Bereich.</summary>
    public static int DrinkSurface(Drinks.Drink d) => Content.PantryRules.IsLiquid(d.Liquid) ? Content.PantryTiles.Tile(Content.PantryTiles.Sap + d.Surface) : d.Work ? Content.HandcraftPack.Tile(Content.HandcraftPack.TileBrew + d.Surface) : d.Surface >= 0
        ? Content.ContentPacks.Of(Content.ContentId.Orchard).FirstTile + d.Surface
        : Tile(GrapeJuice + System.Array.IndexOf(Drinks.All, d));
}

public static partial class TextureAtlas
{
    /// <summary>Ob die Zelle (x, y) der 16er-Zeichnung der Gussform (<paramref name="shape"/>) Hohlraum ist: der Körper der Form (<c>Models.FormsVessel.cs</c>) schneidet ihn aus der Platte.</summary>
    public static bool MoldCell(MoldShape shape, int x, int y) => Items.Workpieces.MoldCavity(shape, x, y);

    /// <summary>Bildpunkt (x, y) der Kachel; <c>null</c>, wenn die Kachel nicht in diesem Bereich liegt oder noch keiner sie malt.</summary>
    private static Texel? VesselFormTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileFormVessel0 || tile >= BlockRegistry.TileFormVessel0 + BlockRegistry.FormVesselTiles) return null;
        return (tile - BlockRegistry.TileFormVessel0) switch
        {
            VesselForms.Water => PartLiquid(x, y, (74, 128, 214), (50, 96, 190), (206, 230, 255), 8900),
            VesselForms.Lime => VesselLime(x, y),
            VesselForms.Milk => VesselMilk(x, y),
            VesselForms.GrapeJuice => PartLiquid(x, y, (126, 52, 154), (94, 30, 120), (222, 172, 242), 8903),
            VesselForms.BerryJuice => PartLiquid(x, y, (204, 46, 88), (162, 28, 62), (255, 176, 186), 8906),
            VesselForms.PineappleJuice => PartLiquid(x, y, (240, 204, 66), (216, 170, 38), (255, 246, 176), 8909),
            VesselForms.GrapeWine => PartLiquid(x, y, (158, 28, 58), (112, 14, 38), (232, 126, 146), 8912),
            VesselForms.BerryWine => PartLiquid(x, y, (156, 38, 120), (118, 22, 92), (232, 146, 218), 8915),
            VesselForms.PineappleWine => PartLiquid(x, y, (232, 220, 152), (208, 194, 118), (255, 252, 218), 8918),
            VesselForms.Wort => PartLiquid(x, y, (152, 94, 44), (114, 68, 30), (232, 182, 112), 8921),
            VesselForms.Beer => VesselBeer(x, y),
            VesselForms.Vodka => PartLiquid(x, y, (176, 222, 244), (150, 202, 232), (255, 255, 255), 8924),
            VesselForms.Honey => VesselHoney(x, y),
            VesselForms.Mead => PartLiquid(x, y, (240, 192, 72), (212, 152, 38), (255, 242, 172), 8927),
            VesselForms.Tan => PartLiquid(x, y, (142, 72, 28), (102, 48, 18), (204, 134, 74), 8930),
            VesselForms.HoneyTincture => PartLiquid(x, y, (208, 114, 32), (162, 76, 20), (255, 210, 116), 8933),
            VesselForms.MeatStew => VesselMeal(x, y, 0),
            VesselForms.VegetableStew => VesselMeal(x, y, 1),
            VesselForms.Porridge => VesselMeal(x, y, 2),
            VesselForms.Eggs => VesselMeal(x, y, 3),
            VesselForms.InsideRaw => VesselInside(x, y, (96, 98, 114), 8940),
            VesselForms.InsideFired => VesselDepth(8942, x, y, (106, 68, 51)),
            VesselForms.InsideWood => VesselInside(x, y, (84, 58, 36), 8944),
            VesselForms.BucketWood => VesselBucketWood(x, y),
            VesselForms.BucketRim => VesselBucketRim(x, y),
            VesselForms.CrucibleClay => VesselCrucibleClay(x, y),
            VesselForms.LimeWater => PartLiquid(x, y, (206, 214, 208), (184, 196, 194), (244, 248, 246), 8950), // trübes Wasser, viel dünner als Löschkalk
            VesselForms.WeakTan => PartLiquid(x, y, (186, 128, 68), (158, 100, 48), (236, 192, 132), 8953), // wie dünner Tee
            _ => null,
        };
    }

    // ---------------- Flüssigkeiten ----------------

    /// <summary>
    /// Honig im Gefäß: dick und zäh, Gold mit breiten dunklen Bernsteinschlieren und einem schräg laufenden hellen Glanzband. Anders gemalt als die Honigkachel der Heilmittel
    /// (<c>HealingParts.Honey</c>, Honigtopf), damit keine zwei Kacheln des Spiels pixelgleich sind.
    /// </summary>
    private static Texel VesselHoney(int x, int y)
    {
        double swirl = Value(8936, x, y, 10), fine = Value(8937, x, y, 5), n = PartNoise(8938, x, y);
        int band = (x + y * 2) % 22;
        if (band is 0 or 1 && y < 14) return Rgb(255, 226, 132 + n * 20);                       // Glanzband
        if (Hashing.Unit(8939, x, y, 6) > 0.985) return Rgb(255, 238, 168);                      // ein Bläschen
        if (swirl > 0.45) return Rgb((190 + fine * 14) * (1 + n * 0.06), (96 + fine * 10) * (1 + n * 0.06), 12 * (1 + n * 0.06)); // dunkle Schliere
        return Rgb((226 + fine * 12) * (1 + n * 0.05), (146 + fine * 12) * (1 + n * 0.05), 30 * (1 + n * 0.05));
    }

    /// <summary>Löschkalk: milchiger Brei, hellgrau-weiß, mit trockenen Klümpchen und einem matten Glanz.</summary>
    private static Texel VesselLime(int x, int y)
    {
        double n = PartNoise(8950, x, y), v = Value(8951, x, y, 4);
        if (y is 13 or 14 && x is >= 13 and <= 16 || y == 15 && x is 14 or 15) return Rgb(255, 255, 248);
        if (Hashing.Unit(8952, x / 2, y / 2, 3) < 0.10) return Rgb(196 + n * 20, 198 + n * 20, 184 + n * 20); // ein Klümpchen
        return Rgb(232 + v * 8 + n * 12, 232 + v * 8 + n * 12, 220 + v * 8 + n * 12);
    }

    /// <summary>Milch: cremeweiß, glatt, ein Hauch Blau in den Mulden, ein heller Glanzfleck.</summary>
    private static Texel VesselMilk(int x, int y)
    {
        double n = PartNoise(8955, x, y), v = Value(8956, x, y, 8);
        if (y is 13 or 14 && x is >= 13 and <= 16 || y == 15 && x is 14 or 15) return Rgb(255, 255, 252);
        return Rgb(246 + v * 4 + n * 6, 243 + v * 4 + n * 6, 230 + v * 8 + n * 6);
    }

    /// <summary>Bierschaum von oben: dicke Blasen aus weißem Schaum, dazwischen schimmert das Gold des Biers durch.</summary>
    private static Texel VesselBeer(int x, int y)
    {
        double h = Hashing.Unit(8960, x / 2, y / 2, 3), n = PartNoise(8961, x, y);
        if (y is 13 or 14 && x is >= 13 and <= 16 || y == 15 && x is 14 or 15) return Rgb(255, 254, 244);
        if (h < 0.17) return Rgb(228 + n * 14, 172 + n * 14, 62 + n * 10); // Gold zwischen den Blasen
        if (h > 0.78) return Rgb(255, 252, 236);                           // eine Blase im Licht
        return BandageMul((244, 234, 208), 0.94 + n * 0.14);
    }

    // ---------------- Mahlzeiten ----------------

    /// <summary>
    /// Der Spiegel eines Eintopfs von oben, in Stücken aus 2 × 2 Bildpunkten: 0 Fleisch (braune Brühe, rotbraune Fleischstücke, Möhren, Kraut), 1 Gemüse (goldene Brühe, Möhren,
    /// Erbsen, helle Kartoffeln), 2 Brei (beige, wellig, Haferflocken), 3 Rührei (gelbe Flocken, weiße Stücke, ein bisschen Schnittlauch).
    /// </summary>
    private static Texel VesselMeal(int x, int y, int kind)
    {
        double h = Hashing.Unit(8970 + kind, x / 2, y / 2, 3), n = PartNoise(8980 + kind, x, y), w = Value(8990 + kind, x, y, 4);
        switch (kind)
        {
            case 0:
                if (h < 0.20) return BandageMul((178, 100, 72), 0.92 + n * 0.20);          // Fleischstück
                if (h < 0.29) return BandageMul((230, 130, 38), 0.96 + n * 0.14);          // Möhre
                if (h > 0.94) return Rgb(100, 144, 58);                                    // Kraut
                if (h > 0.89) return Rgb(214, 170, 96);                                    // Fettauge
                return BandageMul((130, 80, 42), 1 + w * 0.12 + n * 0.20);                // Brühe
            case 1:
                if (h < 0.17) return BandageMul((232, 132, 40), 0.96 + n * 0.14);          // Möhre
                if (h < 0.27) return BandageMul((238, 224, 168), 0.94 + n * 0.12);         // Kartoffel
                if (h < 0.34) return BandageMul((108, 164, 62), 0.96 + n * 0.16);          // Erbse und Lauch
                if (h > 0.93) return Rgb(255, 226, 140);                                   // Fettauge
                return BandageMul((186, 146, 62), 1 + w * 0.12 + n * 0.20);               // Brühe
            case 2:
                if (h < 0.10) return Rgb(246, 232, 190);                                   // Haferflocke
                if (w > 0.35) return BandageMul((228, 210, 160), 0.94 + n * 0.10);         // Hügel
                if (w < -0.30) return BandageMul((196, 172, 120), 0.96 + n * 0.10);        // Mulde
                return BandageMul((218, 198, 148), 1 + n * 0.14);
            default:
                if (h < 0.12) return Rgb(252, 246, 218);                                   // weißes Stück
                if (h > 0.95) return Rgb(98, 150, 62);                                     // Schnittlauch
                if (w > 0.30) return BandageMul((250, 212, 70), 1 + n * 0.12);             // eine helle Flocke
                return BandageMul((240, 196, 56), 0.94 + n * 0.20);                        // Rührei
        }
    }

    // ---------------- Inneres und Holz ----------------

    /// <summary>Das Innere eines leeren Gefäßes: dunkler, gleichmäßiger Ton oder dunkles Holz mit etwas Rauschen und einem Schatten am Rand.</summary>
    private static Texel VesselInside(int x, int y, (int R, int G, int B) tone, int seed)
    {
        double k = 1 + PartNoise(seed, x, y) * 0.16 + Value(seed + 1, x, y, 8) * 0.06;
        if (x < 3 || y < 3 || x > 28 || y > 28) k *= 0.78;
        return BandageMul(tone, k);
    }

    /// <summary>
    /// Holz der Dauben: senkrechte Bretter mit Fugen alle fünf Bildpunkte, Maserung; die Reifen aus dunklem Eisen auf den Zeilen für 3 bis 4 und 8 bis 9 Pixel Höhe, oben
    /// eine dunkle Lippe auf der Zeile für 10 bis 10,5 Pixel (so sitzen sie am Eimer von <c>Models.FormsVessel.cs</c> auf jeder Seite, auch auf den schrägen).
    /// </summary>
    private static Texel VesselBucketWood(int x, int y)
    {
        double n = PartNoise(8996, x, y);
        if (y is 24 or 25 or 14 or 15)
        {
            // Eisenreifen mit Nieten und einer hellen Kante oben
            bool rivet = x % 8 == 3 && y is 25 or 15;
            bool top = y is 24 or 14;
            if (rivet) return Rgb(176, 178, 186);
            return BandageMul((72, 74, 84), (top ? 1.28 : 0.92) + n * 0.12);
        }
        if (y == 11) return BandageMul((92, 62, 38), 1 + n * 0.10); // Lippe oben
        bool seam = x % 5 == 0;
        double plank = Hashing.Unit(8997, x / 5, 0, 4);              // jedes Brett etwas anders
        double grain = (x * 3 + (y >> 2)) % 7 == 0 ? -0.10 : 0;
        double k = 0.88 + plank * 0.24 + grain + n * 0.12 - (seam ? 0.30 : 0);
        return BandageMul((180, 134, 80), k);
    }

    /// <summary>Oberseite der Dauben und des Rands: helles Holz mit Jahresringen, ein dunkler Saum.</summary>
    private static Texel VesselBucketRim(int x, int y)
    {
        double dx = x - 15.5, dy = y - 15.5, r = System.Math.Sqrt(dx * dx + dy * dy);
        double k = 1.06 + (((int)(r * 0.7) & 1) == 0 ? 0.06 : -0.08) + PartNoise(8998, x, y) * 0.14;
        return BandageMul((196, 150, 94), k);
    }

    /// <summary>Tiegel: dunkelgrauer, rußiger Ton mit hellen Magerungskörnern und dunklen Brandflecken.</summary>
    private static Texel VesselCrucibleClay(int x, int y)
    {
        double h = Hashing.Unit(9001, x, y, 5), n = PartNoise(9002, x, y), w = Value(9003, x, y, 8);
        if (h < 0.025) return Rgb(168, 158, 146);       // Magerungskorn
        if (w > 0.40) return BandageMul((104, 86, 78), 1 + n * 0.14); // Ruß
        return BandageMul((136, 110, 94), 1 + w * 0.08 + n * 0.14);
    }
}
