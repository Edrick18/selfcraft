using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Zweite Seite der Erze (<see cref="Minerals.Tile2"/>): Pyrit, Bleiglanz, Weißbleierz und Schwefel, gezeichnet wie die anderen (TextureAtlas.Style.Ore.cs).
/// Pyrit sind blassgoldene Würfel mit feinen Streifen und scharfen, hellen Kanten; Kupferkies daneben ist wärmer, krumm und grün gerändert. Bleiglanz sind
/// bleigraue Würfel, die in Treppen spalten und in weißem Kalkspat sitzen. Weißbleierz sind weiße, seidige Stängel, zu Sternen verwachsen, in rostiger
/// Erde. Schwefel ist eine matte, zitronengelbe Kruste mit kleinen Kristallen, die nach außen dünn ausläuft wie der Salpeter.
/// </summary>
public static partial class TextureAtlas
{
    private const int LookPyrite = 14, LookGalena = 15, LookCerussite = 16, LookSulfur = 17;

    private static Texel? Minerals2Texel(int k, int x, int y) => k switch
    {
        < Minerals.Tile2Sulfur => OreRock(LookPyrite + k / 4, (OreGrade)(k % 4), x, y),
        Minerals.Tile2Sulfur => OreRock(LookSulfur, OreGrade.Medium, x, y),
        Minerals.Tile2PyriteLump => PyriteFace(x, y),
        Minerals.Tile2GalenaLump => MineralLump(LookGalena, x, y),
        Minerals.Tile2CerussiteLump => CerussiteFace(x, y),
        // Auflagen in der Reihenfolge von Minerals.AllOres, dieselbe wie bei den Kacheln oben
        >= Minerals.Tile2Cover0 and <= Minerals.Tile2Cover0 + Minerals.Tile2Sulfur => CoverTexel(k - Minerals.Tile2Cover0, x, y),
        >= Minerals.Tile2Graded1 and < Minerals.Tile2Graded1 + Minerals.Graded1Count => OreRock(GradedLook(k - Minerals.Tile2Graded1), GradedOres.OfSlot((k - Minerals.Tile2Graded1) % 3), x, y),
        > Minerals.Tile2Cover0 + Minerals.Tile2Sulfur and <= Minerals.Tile2Cover0 + Minerals.Tile2Sulfur + Minerals.Graded1Count => GradedCover(k - Minerals.Tile2Cover0 - Minerals.Tile2Sulfur - 1, x, y),
        Minerals.Tile2LeadGrain => Tone((112, 120, 142), (Hashing.Unit(9700, x, y, 1) * 2 - 1) * 34), // Bleiglanz in der Waschpfanne: blaugrau, manche Flächen spiegeln
        _ => null,
    };

    /// <summary>Bruchfläche des Pyrits für Brocken und Klumpen: Die Würfel sind dort Körper, die Fläche trägt nur ihre Streifen, Wachstumsstufen und etwas Rost.</summary>
    private static Texel PyriteFace(int x, int y)
    {
        int seed = OreSeed(LookPyrite) + 60;
        var (d1, d2, id, _, _) = Cells(seed, x + 0.5, y + 0.5, 8);
        double face = Hashing.Unit(seed, id, 0, 7), light = (Hashing.Unit(seed, x, y, 8) - 0.5) * 12 + (face - 0.5) * 30 + Value(seed + 3, x, y, 16) * 8;
        light += ((face < 0.5 ? x : y) >> 1 & 1) == 0 ? 6 : -9;
        if (d2 - d1 < 0.7) return Rgb(92 + light, 78 + light, 36 + light * 0.8);
        return Value(seed + 4, x, y, 4) > 0.55 ? Rgb(132 + light, 100 + light, 46 + light) : Rgb(188 + light, 168 + light, 88 + light * 0.9); // sattes Messing, sonst ginge er auf Sand unter
    }

    /// <summary>Fläche des Weißbleierzes: seidige Fasern längs des Stängels, in den Ritzen Rost.</summary>
    private static Texel CerussiteFace(int x, int y)
    {
        int seed = OreSeed(LookCerussite) + 60;
        double fibre = Hashing.Unit(seed, x, y >> 3, 2) - 0.5, light = fibre * 30 + (Hashing.Unit(seed, x, y, 8) - 0.5) * 10 + Value(seed + 3, x, y, 8) * 10;
        return Value(seed + 4, x, y * 0.5, 4) > 0.72 ? Rgb(150 + light, 126 + light, 110 + light) : Rgb(204 + light, 214 + light, 232 + light); // kühles Weiß, das sich auch von Sand abhebt
    }

    private static int GradedLook(int n) => (n / 3) switch { 0 => LookZinc, 1 => LookBismuth, _ => LookChromite };

    private static Texel GradedCover(int n, int x, int y)
    {
        var (r, g, b, a) = OreCover(GradedLook(n), GradedOres.OfSlot(n % 3), x, y);
        return (Clamp(r), Clamp(g), Clamp(b), Clamp(a * 255));
    }

    private static Texel CoverTexel(int k, int x, int y)
    {
        var (r, g, b, a) = OreCover(LookPyrite + k / 4, k == Minerals.Tile2Sulfur ? OreGrade.Medium : (OreGrade)(k % 4), x, y);
        return (Clamp(r), Clamp(g), Clamp(b), Clamp(a * 255));
    }

    // ---------------- Gestalt ----------------

    /// <summary>Ein Würfel, dessen Kanten längs der Kachel laufen: Mitte, halbe Breite und Höhe, und welcher obenauf liegt.</summary>
    private readonly record struct CubeSpot(double X, double Y, double W, double H, double Rank);

    private static readonly System.Lazy<CubeSpot[]> PyriteCubes = new(() => CubeSpots(OreSeed(LookPyrite), 2, 1.7, 3.5));
    private static readonly System.Lazy<CubeSpot[]> GalenaCubes = new(() => CubeSpots(OreSeed(LookGalena), 2, 2.2, 4.4));

    /// <summary>
    /// Je Zelle von acht Bildpunkten einige Würfel; wo das Rauschen hoch ist, liegen die oberen, dort bleiben bei armem Erz die letzten stehen. Was über den
    /// Rand der Kachel ragt, kommt zuletzt an die Reihe: Dort schnitte der Nachbarblock den Würfel ab.
    /// </summary>
    private static CubeSpot[] CubeSpots(int seed, int perCell, double small, double large) => [.. Enumerable.Range(0, 16 * perCell).Select(i =>
    {
        double x = (i % 4 + Hashing.Unit(seed, i, 0, 31)) * 8, y = (i / 4 % 4 + Hashing.Unit(seed, i, 1, 31)) * 8, size = small + (large - small) * Hashing.Unit(seed, i, 2, 31);
        double w = size * (0.85 + Hashing.Unit(seed, i, 3, 31) * 0.3), h = size * (0.85 + Hashing.Unit(seed, i, 4, 31) * 0.3);
        return new CubeSpot(x, y, w, h, Hashing.Unit(seed, i, 5, 31) * 0.55 + Value(seed + 5, x, y, 16) * 0.55 - OverEdge(x, w, y, h) * 0.12);
    })];

    /// <summary>Wie weit etwas dieser halben Breite und Höhe über den Rand der Kachel ragt.</summary>
    private static double OverEdge(double x, double w, double y, double h) =>
        System.Math.Max(0, System.Math.Max(System.Math.Abs(x - TileSize / 2) + w, System.Math.Abs(y - TileSize / 2) + h) - TileSize / 2);

    /// <summary>Abstand über den Rand der Kachel hinweg, damit das Bild nahtlos weitergeht.</summary>
    private static double Around(double d) => d - TileSize * System.Math.Round(d / TileSize);

    /// <summary>Der Würfel, der an dieser Stelle obenauf liegt: seine Nummer, wie hoch das Erzbild dort ist, die Lage darin (von der Mitte aus) und wie weit der Rand weg ist.</summary>
    private static (int Id, double Reach, double Dx, double Dy, double Inside) TopCube(CubeSpot[] cubes, double x, double y)
    {
        var best = (Id: 0, Reach: double.MinValue, Dx: 0.0, Dy: 0.0, Inside: 0.0);
        for (int i = 0; i < cubes.Length; i++)
        {
            var c = cubes[i];
            double dx = Around(x - c.X), dy = Around(y - c.Y), inside = System.Math.Min(c.W - System.Math.Abs(dx), c.H - System.Math.Abs(dy));
            double reach = c.Rank + System.Math.Clamp(inside * (inside < 0 ? 0.3 : 0.05), -4, 0.06);
            if (reach > best.Reach) best = (i, reach, dx, dy, inside);
        }
        return best;
    }

    /// <summary>Ein Stängel eines Sterns: Mitte des Sterns, Richtung, Länge, und welcher Stern obenauf liegt.</summary>
    private readonly record struct NeedleSpot(double X, double Y, double Cos, double Sin, double Long, double Rank);

    private const int StarRays = 7;

    private static readonly System.Lazy<NeedleSpot[]> CerussiteNeedles = new(() =>
    {
        int seed = OreSeed(LookCerussite);
        return [.. Enumerable.Range(0, 16 * StarRays).Select(n =>
        {
            int star = n / StarRays;
            double x = (star % 4 + 0.15 + 0.7 * Hashing.Unit(seed, star, 0, 31)) * 8, y = (star / 4 + 0.15 + 0.7 * Hashing.Unit(seed, star, 1, 31)) * 8;
            double turn = (n % StarRays + Hashing.Unit(seed, star, 2, 31) + (Hashing.Unit(seed, n, 3, 31) - 0.5) * 0.7) * System.Math.Tau / StarRays;
            return new NeedleSpot(x, y, System.Math.Cos(turn), System.Math.Sin(turn), 3 + 4.4 * Hashing.Unit(seed, n, 4, 31),
                Hashing.Unit(seed, star, 5, 31) * 0.5 + Value(seed + 5, x, y, 16) * 0.6 + Hashing.Unit(seed, n, 6, 31) * 0.05 - OverEdge(x, 3, y, 3) * 0.1);
        })];
    });

    /// <summary>Der oberste Stängel an dieser Stelle: Nummer, Höhe des Erzbilds, wie weit quer von seiner Mitte (unter 0 zum Licht) und wie weit außerhalb (0: darauf).</summary>
    private static (int Id, double Reach, double Across, double Outside) TopRay(double x, double y)
    {
        var rays = CerussiteNeedles.Value;
        var best = (Id: 0, Reach: double.MinValue, Across: 0.0, Outside: 0.0);
        for (int i = 0; i < rays.Length; i++)
        {
            var r = rays[i];
            double dx = Around(x - r.X), dy = Around(y - r.Y), along = System.Math.Clamp(dx * r.Cos + dy * r.Sin, 0, r.Long);
            double ox = dx - along * r.Cos, oy = dy - along * r.Sin, off = System.Math.Sqrt(ox * ox + oy * oy), outside = System.Math.Max(0, off - (0.95 - 0.5 * along / r.Long));
            double reach = r.Rank - outside * 0.26;
            if (reach > best.Reach) best = (i, reach, ox + oy < 0 ? -off : off, outside);
        }
        return best;
    }

    /// <summary>Das Erzbild dieser vier, siehe <see cref="OreField"/>.</summary>
    private static double LateField(int kind, int seed, double x, double y, double fine) => kind switch
    {
        LookPyrite => TopCube(PyriteCubes.Value, x, y).Reach + fine * 0.12,
        LookGalena => TopCube(GalenaCubes.Value, x, y).Reach + fine * 0.12,
        LookCerussite => TopRay(x, y).Reach + fine * 0.25,
        _ => Value(seed + 7, x + y, y - x, 8) * 0.5 + Value(seed + 3, x, y, 8) * 0.3 + fine * 1.4, // Schwefel: ausgefranste Krusten
    };

    // ---------------- Farbe ----------------

    /// <summary>Die vier Erze selbst, siehe <see cref="OreTexel"/>.</summary>
    private static Texel LateTexel(int kind, int seed, double depth, int px, int py, double light)
    {
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 8) - 0.5;
        switch (kind)
        {
            case LookPyrite:
            {
                // Eisenkies: blasses, kühles Messing, jede Fläche quer oder längs gestreift, oben und links eine blanke Kante, unten und rechts eine dunkle
                var (id, _, dx, dy, inside) = TopCube(PyriteCubes.Value, x, y);
                double face = Hashing.Unit(seed, id, 0, 7), stripes = face < 0.5 ? dx : dy;
                light = light * 0.4 + grit * 10 + (face - 0.5) * 34;
                if (inside < 0) return Rgb(86 + light * 0.5, 72 + light * 0.5, 50 + light * 0.4); // zwischen den Würfeln
                if (inside < 1) return dx + dy < 0 ? Rgb(226 + light * 0.4, 214 + light * 0.4, 170 + light * 0.4) : Rgb(112 + light * 0.6, 94 + light * 0.6, 58 + light * 0.5);
                light += ((int)System.Math.Floor(stripes + 40) & 1) == 0 ? 7 : -8;
                return Rgb(190 + light, 172 + light, 116 + light * 0.9);
            }
            case LookGalena:
            {
                // Bleiglanz: Der Würfel spaltet nach allen drei Seiten, darum liegen auf jeder Fläche Treppen; einzelne Stufen spiegeln, andere sind fast schwarz
                var (id, _, dx, dy, inside) = TopCube(GalenaCubes.Value, x, y);
                double face = Hashing.Unit(seed, id, 0, 7);
                light = light * 0.4 + grit * 9;
                if (inside < 0) return Rgb(62 + light * 0.5, 66 + light * 0.5, 76 + light * 0.5);
                bool left = Hashing.Unit(seed, id, 1, 7) < 0.5, up = Hashing.Unit(seed, id, 2, 7) < 0.5; // die Treppe steigt zu einer Ecke hin
                int stair = (int)System.Math.Floor(System.Math.Max(left ? dx : -dx, up ? dy : -dy) / 1.7 + 8);
                double step = Hashing.Unit(seed, id, stair, 9);
                if (inside < 1 && dx + dy > 0) return Rgb(74 + light, 79 + light, 92 + light);
                light += (face - 0.5) * 18;
                return step > 0.7 ? Rgb(196 + light * 0.6, 204 + light * 0.6, 218 + light * 0.6) : step > 0.3 ? Rgb(124 + light, 132 + light, 152 + light) : Rgb(92 + light, 98 + light, 116 + light);
            }
            case LookCerussite:
            {
                // Weißbleierz: Stängel mit Seidenglanz, eine Seite hell, die andere im Schatten; dazwischen rostige Erde, der Rest des verwitterten Bleiglanzes
                var (id, _, across, outside) = TopRay(x, y);
                double face = Hashing.Unit(seed, id, 0, 7);
                light = light * 0.5 + grit * 10;
                if (outside > 0.35)
                    return Value(seed + 44, x, y, 4) > 0.1 ? Rgb(150 + light, 108 + light * 0.9, 68 + light * 0.8) : Rgb(116 + light, 82 + light * 0.9, 56 + light * 0.8);
                light += (face - 0.5) * 16 - System.Math.Clamp(across, -1, 1) * 18;
                return Rgb(222 + light, 219 + light, 208 + light);
            }
            default:
            {
                // Schwefel: matt zitronengelb, mehlig am Rand, in der Mitte kleine, durchscheinende Kristalle, stellenweise honigfarben
                var (d1, d2, id, cx, cy) = Cells(seed + 40, x, y, 4);
                double face = Hashing.Unit(seed, id, 0, 7), tilt = System.Math.Clamp((cx - x + (cy - y)) * 6, -14, 16);
                light = light * 0.8 + grit * 13 + Value(seed + 44, x, y, 4) * 8;
                if (depth < 0.55) return Rgb(214 + light, 204 + light, 112 + light); // Mehl
                light += (face - 0.5) * 20 + tilt - (d2 - d1 < 0.5 ? 18 : 0);
                return Value(seed + 46, x, y, 8) > 0.34 ? Rgb(212 + light, 172 + light, 50 + light * 0.6) : Rgb(222 + light, 206 + light, 58 + light * 0.7);
            }
        }
    }
}
