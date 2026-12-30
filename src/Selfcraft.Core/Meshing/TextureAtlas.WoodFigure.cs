using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Zeichnung der zwölf Hölzer: Jedes hat neben seinem Ton eine eigene Maserung, damit man es auch am Möbel und bei schwachem Licht erkennt. Die Bretter
/// (<see cref="WoodBoard"/>) und die umgefärbten Möbelkacheln (<see cref="InWood"/>) nehmen dieselbe.
/// </summary>
public static partial class TextureAtlas
{
    /// <param name="Tone">Grundton.</param>
    /// <param name="Vein">Farbe der Zeichnung: Spätholz, Kernstreifen.</param>
    /// <param name="Fibre">Wie rau die Fasern sind (1 wie Eiche).</param>
    /// <param name="Rings">Jahresringe quer über die Kachel; 0 ohne.</param>
    /// <param name="Ring">Wie kräftig sich das Spätholz abhebt (0–1).</param>
    /// <param name="Wave">Wie weit die Ringe schwingen, in Bildpunkten.</param>
    /// <param name="Streaks">Breite, unregelmäßige Kernstreifen (0–1).</param>
    /// <param name="Curl">Riegel: helle und dunkle Bänder quer zur Faser.</param>
    /// <param name="Pores">Anteil kurzer dunkler Poren.</param>
    /// <param name="Rays">Anteil heller Spiegel (Markstrahlen).</param>
    /// <param name="Knots">Wie oft ein Brett einen Ast hat.</param>
    private sealed record WoodFigure((int R, int G, int B) Tone, (int R, int G, int B) Vein, double Fibre, double Rings = 0, double Ring = 0, double Wave = 1, double Streaks = 0,
        double Curl = 0, double Pores = 0, double Rays = 0, double Knots = 0.35);

    /// <summary>Eiche (nur Zeichnung, ihr Ton steht bei <see cref="BlockRegistry.TilePlanks"/>), dann die Hölzer ab <see cref="BlockRegistry.TilePlanks1"/>.</summary>
    private static readonly WoodFigure[] WoodFigures =
    [
        new((155, 119, 73), (108, 78, 46), 0.8, Rings: 4, Ring: 0.25, Wave: 1.5, Pores: 0.1, Rays: 0.035),                  // Eiche: grobe Poren, helle Spiegel
        new((200, 183, 138), (164, 140, 94), 0.45, Rings: 3, Ring: 0.3, Wave: 2.5, Pores: 0.02, Knots: 0.15),               // Birke: fein und ruhig, blassgelb
        new((206, 158, 88), (150, 92, 40), 0.55, Rings: 8, Ring: 0.65, Wave: 1.6, Knots: 0.6),                              // Kiefer: goldgelb, klare Ringe, viele Äste
        new((214, 167, 134), (178, 126, 100), 0.3, Rings: 2, Ring: 0.2, Wave: 2, Curl: 17, Knots: 0.05),                     // Ahorn: glatt, rosig hell, geriegelt
        new((206, 124, 62), (126, 58, 28), 0.5, Rings: 10, Ring: 0.8, Wave: 1, Knots: 0.45),                                // Lärche: rotorange, dichte dunkle Ringe
        new((122, 90, 66), (66, 47, 37), 0.6, Rings: 3, Ring: 0.4, Wave: 3.4, Streaks: 0.6, Pores: 0.03, Knots: 0.2),      // Walnuss: schokoladenbraun, geschwungene Streifen
        new((150, 86, 64), (94, 44, 38), 0.7, Wave: 2, Streaks: 0.75, Pores: 0.06, Knots: 0.25),                                      // Akazie: rotbraun, breit gestreift
        new((152, 143, 106), (112, 100, 66), 0.6, Rings: 5, Ring: 0.55, Wave: 3.2, Knots: 0.2),                             // Sumpfzypresse: oliv, bogige Fladern
        new((126, 66, 52), (86, 38, 34), 0.55, Rings: 12, Ring: 0.45, Wave: 0.4, Knots: 0),                                 // Mammutbaum: tiefrot, schnurgerade
        new((212, 206, 186), (170, 164, 146), 0.7, Streaks: 0.3, Pores: 0.09, Knots: 0.1),                                  // Kapok: fast weiß, grobe Poren
        new((55, 48, 46), (146, 108, 74), 0.7, Rings: 3, Ring: 0.3, Wave: 1.8, Streaks: 0.7, Knots: 0),                     // Ebenholz: schwarzbraun, hellere Streifen
        new((118, 90, 106), (82, 56, 76), 0.55, Rings: 6, Ring: 0.35, Wave: 0.8, Streaks: 0.35, Knots: 0.1),                // Purpurherz: violett, gerade
    ];

    /// <summary>
    /// Die Zeichnung an einer Stelle: <paramref name="Light"/> hellt auf und dunkelt ab, <paramref name="Vein"/> (0–1) mischt die Farbe der Zeichnung bei.
    /// <paramref name="along"/> läuft mit der Faser, <paramref name="bend"/> biegt sie um einen Ast. Wiederholt sich alle 32 Bildpunkte.
    /// </summary>
    private static (double Light, double Vein) FigureAt(WoodFigure f, int seed, int along, int across, double bend = 0)
    {
        double x = along + 0.5, y = across + 0.5, light = 0, vein = 0;
        if (f.Rings > 0)
        {
            double at = (y + bend * 1.6 + Value(seed + 40, x, y, 16) * f.Wave + Streak(seed + 41, x, y, 8, 8) * f.Wave * 0.35) * f.Rings / TileSize;
            int ring = (int)System.Math.Floor(at);
            double t = at - ring, own = 0.45 + 0.75 * Hashing.Unit(seed, Wrap(ring, (int)f.Rings), 0, 42); // zum Spätholz hin dunkler, dann harte Kante
            vein += t * t * t * own * f.Ring * 1.25;
        }
        if (f.Streaks > 0)
        {
            // laufen die ganze Länge durch, schwingen nur leicht und werden stellenweise blasser
            double at = y + bend + Value(seed + 44, x, y, 16) * f.Wave * 0.8, s = Streak(seed + 43, 0, at, 32, 4) * 0.75 + Streak(seed + 45, 0, at, 32, 2) * 0.55;
            vein += System.Math.Clamp((s + 0.05) * 1.7, 0, 1) * f.Streaks * (0.72 + 0.28 * Streak(seed + 52, x, y, 16, 2));
            light += s < -0.3 ? 6 * f.Streaks : 0;
        }
        if (f.Curl > 0)
        {
            double phase = (x + Value(seed + 46, x, y, 8) * 2.6 + Value(seed + 47, x, y, 16) * 4) * System.Math.PI * 2 * 4 / TileSize;
            light += System.Math.Sin(phase) * f.Curl * (0.45 + 0.55 * Value(seed + 48, x, y, 8));
        }
        int shift = (int)(Hashing.Unit(seed, across, 0, 49) * TileSize);
        if (f.Pores > 0 && Hashing.Unit(seed, Wrap(along + shift, TileSize) / 4, across, 50) < f.Pores * 1.6) light -= 19;
        if (f.Rays > 0 && Hashing.Unit(seed, Wrap(along + shift, TileSize) / 5, across, 51) < f.Rays * 1.6) light += 21;
        return (light, System.Math.Min(vein, 1));
    }

    private static (int R, int G, int B) Veined((int R, int G, int B) tone, (int R, int G, int B) vein, double k) =>
        ((int)(tone.R + (vein.R - tone.R) * k), (int)(tone.G + (vein.G - tone.G) * k), (int)(tone.B + (vein.B - tone.B) * k));

    /// <summary>Vier Bretter im Ton und mit der Zeichnung ihres Holzes; Fugen, Stöße und Nägel wie bei <see cref="Board"/>.</summary>
    private static Texel WoodBoard(int seed, int along, int across, WoodFigure f, (int R, int G, int B) tone)
    {
        const int board = 8;
        int plank = across / board, iy = across % board;
        double x = along + 0.5, y = across + 0.5;
        double kx = Hashing.Unit(seed, plank, 7, 1) * 32, ky = plank * board + board * (0.35 + 0.3 * Hashing.Unit(seed, plank, 7, 2)), dx = x - kx, dy = y - ky;
        dx -= 32 * System.Math.Round(dx / 32);
        bool knotty = Hashing.Unit(seed, plank, 7, 3) < f.Knots;
        double knot = knotty ? System.Math.Sqrt(dx * dx * 0.5 + dy * dy * 1.8) : 99, bend = knotty ? dy / (1 + knot * knot * 0.35) * 1.3 : 0;
        int fibre = Wrap((int)System.Math.Floor((y + Value(seed + 1, x, y, 16) * 0.9 + bend) * 1.6), 52);
        double run = Hashing.Unit(seed, Wrap(along + (int)(Hashing.Unit(seed, fibre, plank, 8) * 32), 32) / 11, fibre + plank * 60, 9) - 0.5;
        double light = (Hashing.Unit(seed, plank, 0, 3) - 0.5) * 26
            + ((Hashing.Unit(seed, fibre, plank, 4) - 0.5) * 36 + run * 34 + Value(seed + 2, x, y, 8) * 8 + (Hashing.Unit(seed, along / 2, across, 5) - 0.5) * 16) * f.Fibre;
        if (Hashing.Unit(seed, along / 6, fibre + plank * 60, 6) < 0.025 * f.Fibre) light -= 20; // Riss
        var (own, vein) = FigureAt(f, seed + plank * 101, along, across, bend); // jedes Brett aus einem anderen Stamm
        light += own;
        if (knot < 1.4) (light, vein) = (light - 26, 1); else if (knot < 2.3) (light, vein) = (light - 8, System.Math.Max(vein, 0.6));
        if (iy == board - 1) light -= 46 + (Hashing.Unit(seed, along, plank, 10) - 0.5) * 16; // Fuge
        else if (iy == board - 2) light -= 9;
        else if (iy == 0) light += 11;
        int joint = Wrap(along - (int)(Hashing.Unit(seed, plank, 0, 8) * 32), 32);
        if (joint == 0 && iy < board - 1) light -= 38;
        else if (joint == 1) light += 6;
        if (joint is 2 or 30 && iy is 1 or board - 3) light -= 24; // Nägel
        return Lit(Veined(tone, f.Vein, vein), light);
    }

    // ---------------- umgefärbte Möbel ----------------

    /// <summary>
    /// Wohin die Faser auf einer Eichenkachel läuft: 1 längs x, 2 längs y, 0 ohne Richtung (Stirnholz, Symbole). Längs der Faser ändert sich ein Holzbild
    /// langsamer als quer dazu.
    /// </summary>
    private static int GrainOf(int oakTile) => Grains.GetOrAdd(oakTile, static tile =>
    {
        double byX = 0, byY = 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            Texel c = Drawn(tile, x, y), right = Drawn(tile, (x + 1) % TileSize, y), down = Drawn(tile, x, (y + 1) % TileSize);
            if (c.A == 0) return 0; // ein Symbol
            double l = Light(c.R, c.G, c.B);
            byX += System.Math.Abs(Light(right.R, right.G, right.B) - l);
            byY += System.Math.Abs(Light(down.R, down.G, down.B) - l);
        }
        return byY > byX * 1.15 ? 1 : byX > byY * 1.15 ? 2 : 0;
    });

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> Grains = new();

    /// <summary>
    /// Ton und Zeichnung eines Holzes für die Möbel, beide so hell, dass eine ganze Fläche im Mittel so aussieht wie seine Bretter
    /// (deren Fugen dunkeln sie etwas ab).
    /// </summary>
    private static readonly Lazy<((int R, int G, int B) Tone, (int R, int G, int B) Vein)[]> WareTones = new(PaintWareTones);

    private static ((int R, int G, int B) Tone, (int R, int G, int B) Vein)[] PaintWareTones() => [.. Enumerable.Range(0, WoodFigures.Length).Select(w =>
    {
        var f = WoodFigures[w];
        double sum = 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var (light, vein) = FigureAt(f, FigureSeed(w), x, y);
            var c = Lit(Veined(f.Tone, f.Vein, vein), light);
            sum += Light(c.R, c.G, c.B);
        }
        double k = WoodTones.Value[w].Light / (sum / (TileSize * TileSize));
        (int, int, int) Scaled((int R, int G, int B) c) => ((int)(c.R * k), (int)(c.G * k), (int)(c.B * k));
        return (Scaled(f.Tone), Scaled(f.Vein));
    })];

    private static int FigureSeed(int wood) => 14500 + wood * 10;
}
