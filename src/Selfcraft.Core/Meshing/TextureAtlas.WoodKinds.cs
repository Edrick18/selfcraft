using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Holzkacheln der Möbel in den anderen Hölzern (<see cref="WoodVariants"/>): die Eichenkachel, Bildpunkt für Bildpunkt im Ton der Bretter des Holzes,
/// mit ihrer Maserung (Helligkeit im Verhältnis zum Eichenbrett). Graues bleibt, wie es ist: Nägel, Knäufe und Beschläge.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly Lazy<(double R, double G, double B, double Light)[]> WoodTones = new(() =>
        [.. Enumerable.Range(0, WoodVariants.Woods).Select(w => MeanTone(w == 0 ? BlockRegistry.TilePlanks : BlockRegistry.TilePlanks1 + w - 1))]);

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

    private static Texel InWood(Texel c, int wood)
    {
        double max = System.Math.Max(c.R, System.Math.Max(c.G, c.B)), min = System.Math.Min(c.R, System.Math.Min(c.G, c.B));
        if (c.A == 0 || max - min < 0.2 * max || c.B > c.R) return c;
        var to = WoodTones.Value[wood];
        double k = Light(c.R, c.G, c.B) / WoodTones.Value[0].Light;
        if (to.Light > 150) k = 1 + (k - 1) * 0.75; // helles Holz: sonst brennt die Maserung aus
        static double Soft(double v) => v > 225 ? 225 + (v - 225) * 0.3 : v;
        var o = Rgb(Soft(to.R * k), Soft(to.G * k), Soft(to.B * k));
        return (o.R, o.G, o.B, c.A);
    }
}
