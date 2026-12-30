using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die zwölf Hölzer: am Ton und an der Maserung auseinanderzuhalten, als Bretter und als Möbel.</summary>
public static class WoodLookTests
{
    private static readonly int[] Furniture = [BlockRegistry.TileWoodDoor, BlockRegistry.TileGateBoard, BlockRegistry.TileGateBeam, Shelves.Tile(Shelves.TilePlank), Shelves.Tile(Shelves.TilePanel)];

    /// <summary>Mittlere Farbe einer Kachel in Lab, Streuung der Helligkeit und ihr hellster Punkt.</summary>
    private static (double L, double A, double B, double Spread, double Brightest) Look(int tile)
    {
        var d = TextureAtlas.BuildTileRgba(tile);
        int n = d.Length / 4;
        double r = 0, g = 0, b = 0, sum = 0, square = 0, brightest = 0;
        for (int i = 0; i < n; i++)
        {
            double l = Lightness(d[i * 4], d[i * 4 + 1], d[i * 4 + 2]);
            (r, g, b, sum, square, brightest) = (r + d[i * 4], g + d[i * 4 + 1], b + d[i * 4 + 2], sum + l, square + l * l, System.Math.Max(brightest, l));
        }
        var (cl, ca, cb) = Lab(r / n, g / n, b / n);
        return (cl, ca, cb, System.Math.Sqrt(square / n - sum / n * (sum / n)), brightest);
    }

    private static double Lightness(double r, double g, double b) => Lab(r, g, b).L;

    private static (double L, double A, double B) Lab(double r, double g, double b)
    {
        static double Linear(double v) => (v /= 255) <= 0.04045 ? v / 12.92 : System.Math.Pow((v + 0.055) / 1.055, 2.4);
        static double Root(double t) => t > 0.008856 ? System.Math.Cbrt(t) : 7.787 * t + 16 / 116.0;
        (r, g, b) = (Linear(r), Linear(g), Linear(b));
        double x = Root((0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047), y = Root(0.2126 * r + 0.7152 * g + 0.0722 * b), z = Root((0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883);
        return (116 * y - 16, 500 * (x - y), 200 * (y - z));
    }

    private static double Apart((double L, double A, double B, double, double) p, (double L, double A, double B, double, double) q) =>
        System.Math.Sqrt(System.Math.Pow(p.L - q.L, 2) + System.Math.Pow(p.A - q.A, 2) + System.Math.Pow(p.B - q.B, 2));

    [Test]
    public static void NoTwoWoodsLookAlike()
    {
        const int maple = 3, larch = 4;
        foreach (int oak in (int[])[BlockRegistry.TilePlanks, .. Furniture])
        {
            var looks = Enumerable.Range(0, WoodVariants.Woods).Select(w => Look(WoodVariants.Tile(oak, w))).ToArray();
            for (int i = 0; i < looks.Length; i++)
                for (int j = 0; j < i; j++)
                {
                    // Eiche, Ahorn und Lärche wurden verwechselt: Sie liegen besonders weit auseinander
                    double least = i is maple or larch && j is 0 or maple ? 9 : 6, apart = Apart(looks[i], looks[j]);
                    Assert.True(apart > least, $"Kachel {oak}: {WoodVariants.NameOfWood(j)} und {WoodVariants.NameOfWood(i)} liegen nur {apart:0.0} auseinander");
                }
        }
    }

    /// <summary>Möbel tragen die Maserung ihres Holzes, nicht nur seinen Ton: Im Verhältnis zur eigenen Helligkeit unterscheiden sich die Bilder.</summary>
    [Test]
    public static void EveryWoodHasItsOwnGrain()
    {
        foreach (int oak in Furniture)
        {
            var bodies = Enumerable.Range(0, WoodVariants.Woods).Select(w =>
            {
                var d = TextureAtlas.BuildTileRgba(WoodVariants.Tile(oak, w));
                var l = Enumerable.Range(0, d.Length / 4).Select(i => Lightness(d[i * 4], d[i * 4 + 1], d[i * 4 + 2])).ToArray();
                double mean = l.Average();
                return l.Select(v => v / mean).ToArray();
            }).ToArray();
            for (int i = 1; i < bodies.Length; i++)
                for (int j = 1; j < i; j++)
                {
                    double differ = bodies[i].Zip(bodies[j], (a, b) => System.Math.Abs(a - b)).Average();
                    Assert.True(differ > 0.03, $"Kachel {oak}: {WoodVariants.NameOfWood(j)} und {WoodVariants.NameOfWood(i)} haben fast dieselbe Zeichnung ({differ:0.000})");
                }
        }
    }

    [Test]
    public static void EbonyIsDarkButShowsItsGrain()
    {
        const int ebony = 10;
        Assert.Equal("Ebenholz", WoodVariants.NameOfWood(ebony), "Holzart");
        foreach (int oak in (int[])[BlockRegistry.TilePlanks, BlockRegistry.TileGateBoard, BlockRegistry.TileGateBeam])
        {
            var look = Look(WoodVariants.Tile(oak, ebony));
            var others = Enumerable.Range(0, WoodVariants.Woods).Where(w => w != ebony).Min(w => Look(WoodVariants.Tile(oak, w)).L);
            Assert.True(look.L < others && look.L > 15, $"Kachel {oak}: das dunkelste Holz, aber nicht schwarz ({look.L:0.0}, das nächste {others:0.0})");
            // vorher: Streuung 3,4 bis 5,5 und kein Punkt mehr als 12 heller als die Fläche
            Assert.True(look.Spread > 4.5 && look.Brightest - look.L > 14, $"Kachel {oak}: hellere Streifen sind zu sehen (Streuung {look.Spread:0.0}, hellster Punkt {look.Brightest:0.0} auf {look.L:0.0})");
        }
    }
}
