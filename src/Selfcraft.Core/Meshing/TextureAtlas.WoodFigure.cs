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
        new((56, 49, 46), (140, 104, 72), 0.7, Rings: 3, Ring: 0.3, Wave: 1.8, Streaks: 0.7, Knots: 0),                     // Ebenholz: schwarzbraun, hellere Streifen
        new((118, 90, 106), (82, 56, 76), 0.55, Rings: 6, Ring: 0.35, Wave: 0.8, Streaks: 0.35, Knots: 0.1),                // Purpurherz: violett, gerade
    ];

    /// <summary>
    /// Die Zeichnung an einer Stelle: <paramref name="Light"/> hellt auf und dunkelt ab, <paramref name="Vein"/> (0–1) mischt die Farbe der Zeichnung bei.
    /// <paramref name="along"/> läuft mit der Faser, <paramref name="bend"/> biegt sie um einen Ast. Wiederholt sich erst am Rand der Fläche.
    /// </summary>
    private static (double Light, double Vein) FigureAt(WoodFigure f, int seed, int along, int across, double bend = 0)
    {
        double x = along + 0.5, y = across + 0.5, light = 0, vein = 0;
        if (f.Rings > 0)
        {
            double at = (y + bend * 1.6 + Value(seed + 40, x, y, 16) * f.Wave + Streak(seed + 41, x, y, 8, 8) * f.Wave * 0.35) * f.Rings / TileSize;
            int ring = (int)System.Math.Floor(at);
            double t = at - ring, own = 0.45 + 0.75 * Hashing.Unit(seed, Wrap(ring, (int)f.Rings * (1 + _moreY)), 0, 42); // zum Spätholz hin dunkler, dann harte Kante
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
        int shift = (int)(Hashing.Unit(seed, across, 0, 49) * SpanX);
        if (f.Pores > 0 && Hashing.Unit(seed, Wrap(along + shift, SpanX) / 4, across, 50) < f.Pores * 1.6) light -= 19;
        if (f.Rays > 0 && Hashing.Unit(seed, Wrap(along + shift, SpanX) / 5, across, 51) < f.Rays * 1.6) light += 21;
        return (light, System.Math.Min(vein, 1));
    }

    private static (int R, int G, int B) Veined((int R, int G, int B) tone, (int R, int G, int B) vein, double k) =>
        ((int)(tone.R + (vein.R - tone.R) * k), (int)(tone.G + (vein.G - tone.G) * k), (int)(tone.B + (vein.B - tone.B) * k));

    /// <summary>
    /// Bretter im Ton und mit der Zeichnung ihres Holzes, jedes <c>8</c> Bildpunkte breit und aus einem anderen Stamm: lange Fasern, die Kanten gerundet und hier und da
    /// ausgebrochen, dazwischen tiefe Fugen, an den Stößen Nägel und manchmal ein Riss, der ins Brett läuft.
    /// </summary>
    private static Texel WoodBoard(int seed, int along, int across, WoodFigure f, (int R, int G, int B) tone)
    {
        const int board = 8;
        int plank = across / board, iy = across % board;
        var (at, length, piece) = Butts(seed, plank, Hashing.Unit(seed, plank, 0, 8), along);
        int own = seed + plank * 101 + piece * 1511;
        double x = along + 0.5, y = across + 0.5;
        bool knotty = Hashing.Unit(own, 7, 0, 3) < f.Knots;
        double dx = at + 0.5 - (4 + Hashing.Unit(own, 7, 0, 1) * (length - 8)), dy = iy + 0.5 - board * (0.35 + 0.25 * Hashing.Unit(own, 7, 0, 2));
        double knot = knotty ? System.Math.Sqrt(dx * dx * 0.5 + dy * dy * 1.8) : 99, bend = knotty ? dy / (1 + knot * knot * 0.35) * 1.3 : 0;

        var (light, vein) = FigureAt(f, own, along, across, bend);
        // Fasern: lange, feine Striche, dazu kurze; kaum Korn, sonst sieht Holz aus wie Stein
        light += (Streak(own + 2, x, y + bend, 16, 1) * 12 + Streak(own + 3, x, y + bend, 4, 1) * 8 + (Hashing.Unit(own, along / 2, across, 5) - 0.5) * 10) * (0.45 + f.Fibre * 0.65);
        if (Hashing.Unit(own, along / 7, across, 6) < 0.035 * f.Fibre) light -= 22; // ausgerissene Faser
        light += BoardTone(seed, plank, piece) * 17 + Streak(own + 4, x, y, 16, 8) * 7;
        if (knot < 1.4) (light, vein) = (light - 30, 1); else if (knot < 2.3) (light, vein) = (light - 10, System.Math.Max(vein, 0.6));

        // Riss vom Ende her längs der Faser, darunter eine helle Kante
        int end = at * 2 < length ? 0 : 1, from = end == 0 ? at : length - 1 - at;
        int split = 2 + (int)(Hashing.Unit(own, end, 1, 9) * 3), run = Hashing.Unit(own, end, 0, 9) < 0.4 ? 4 + (int)(Hashing.Unit(own, end, 2, 9) * 9) : 0;
        if (from > 0 && from < run && iy == split) light -= 40;
        else if (from > 0 && from < run && iy == split + 1) light += 8;

        double worn = Value(own + 9, x, 0.5, 4), dust = (Hashing.Unit(seed, along, across, 10) - 0.5) * 14;
        bool open = iy == board - 1 || iy == board - 2 && worn > 0.52;
        if (open) light = (iy == board - 1 ? -76 : -50) + dust; // Fuge, an ausgebrochenen Kanten breiter
        else if (at == 0) light = -62 + dust; // Stoß
        else
        {
            light += iy switch { 0 => worn < -0.5 ? -8 : 13, 1 => 5, board - 3 => -4, board - 2 => -15, _ => 0 };
            if (at == 1) light += 7; else if (at == length - 1) light -= 14;
            if (from == (end == 0 ? 3 : 2) && iy is 1 or board - 3 && from is 2 or 3) return Lit((74, 64, 56), dust); // Nagelköpfe
        }
        double warm = (Hashing.Unit(own, 8, 0, 3) - 0.5) * 0.045; // ein Brett rötlicher, eins grauer
        var c = Veined(tone, f.Vein, open ? vein * 0.5 : vein);
        return Lit(((int)(c.R * (1 + warm)), c.G, (int)(c.B * (1 - warm))), light + 5);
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
