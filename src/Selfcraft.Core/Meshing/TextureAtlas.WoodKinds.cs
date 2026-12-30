using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Holzkacheln der Möbel in den anderen Hölzern (<see cref="WoodVariants"/>): die Eichenkachel, Bildpunkt für Bildpunkt im Ton der Bretter des Holzes.
/// Fugen, Kanten und Risse bleiben (Helligkeit im Verhältnis zum Eichenbrett), darüber liegt die eigene Zeichnung des Holzes (<see cref="WoodFigures"/>).
/// Graues bleibt, wie es ist: Nägel, Knäufe und Beschläge.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly Lazy<(double R, double G, double B, double Light)[]> WoodTones = new(() =>
        [.. Enumerable.Range(0, WoodVariants.AllWoods).Select(w => MeanTone(BuildBlocks.PlanksTile(w)))]);

    private static (double R, double G, double B, double Light) MeanTone(int tile)
    {
        double r = 0, g = 0, b = 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var p = Drawn(tile, x, y);
            r += p.R; g += p.G; b += p.B;
        }
        const double n = TileSize * TileSize;
        return (r / n, g / n, b / n, Light(r / n, g / n, b / n));
    }

    private static double Light(double r, double g, double b) => r * 0.299 + g * 0.587 + b * 0.114;

    /// <param name="grain">Wohin die Faser läuft (<see cref="GrainOf"/>).</param>
    private static Texel InWood(Texel c, int wood, int x, int y, int grain)
    {
        double max = System.Math.Max(c.R, System.Math.Max(c.G, c.B)), min = System.Math.Min(c.R, System.Math.Min(c.G, c.B));
        if (c.A == 0 || max - min < 0.2 * max || c.B > c.R) return c;
        var to = WoodTones.Value[wood];
        double k = Light(c.R, c.G, c.B) / WoodTones.Value[0].Light;
        if (wood is > 0 and < WoodVariants.Aged)
        {
            var figure = WoodFigures[wood];
            var ware = WareTones.Value[wood];
            // die feinen Fasern der Eiche zurücknehmen, Fugen und Schatten nicht
            double fine = System.Math.Clamp(k - 1, -0.16, 0.16);
            k -= fine * (1 - figure.Fibre) * 0.7;
            if (to.Light < 70 && k < 1) k = 1 + (k - 1) * 0.6; // Ebenholz: dunkle Teile würden sonst schwarz, und die Zeichnung verschwände
            var (light, vein) = grain == 0 ? (0, 0.25) : grain == 1 ? FigureAt(figure, FigureSeed(wood), x, y) : FigureAt(figure, FigureSeed(wood), y, x);
            var p = Lit(Veined(ware.Tone, ware.Vein, vein), light);
            return (Capped(p.R * k), Capped(p.G * k), Capped(p.B * k), c.A);
        }
        if (to.Light > 150) k = 1 + (k - 1) * 0.75; // helles Holz: sonst brennt die Maserung aus
        static double Soft(double v) => v > 225 ? 225 + (v - 225) * 0.3 : v;
        static byte Capped(double v) => (byte)System.Math.Clamp(Soft(v), 0, 255);
        var o = Rgb(Soft(to.R * k), Soft(to.G * k), Soft(to.B * k));
        if (wood >= WoodVariants.Aged) o = Weathered(o, wood - WoodVariants.Aged, x, y);
        return (o.R, o.G, o.B, c.A);
    }

    /// <summary>Altes Holz: ausgebleichte Stellen und Wurmlöcher; uraltes (<paramref name="age"/> 1) hat mehr davon, dazu Stockflecken und Moos.</summary>
    private static Texel Weathered(Texel c, int age, int x, int y)
    {
        int seed = 9990 + age;
        double light = System.Math.Max(-0.4, Fbm(seed, x, y, 16)) * 40;
        if (Gen.Hashing.Unit(seed, x / 2, y, 1) < 0.025 + age * 0.045) light -= 40;
        double k = System.Math.Max(0.3, 1 + light / 140), r = c.R * k, g = c.G * k, b = c.B * k;
        if (age > 0 && Fbm(seed + 20, x, y, 8) > 0.3 && Gen.Hashing.Unit(seed, x, y, 2) < 0.7) (r, g, b) = (r * 0.82 + 4, g * 0.95 + 8, b * 0.72);
        return Rgb(r, g, b);
    }
}
