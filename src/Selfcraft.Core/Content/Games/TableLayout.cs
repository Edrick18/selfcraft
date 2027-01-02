namespace Selfcraft.Core.Content;

/// <summary>
/// Wo auf einem Brett was liegt, in Pixeln des Blocks und für ein Brett nach Norden: Weiß sitzt vorn (+Z), dort steht, wer es hinlegt. Spiel und Modelle
/// fragen hier, darum liegt ein Stein immer dort, wohin man zeigt.
/// </summary>
public static class TableLayout
{
    /// <summary>Höhe der Spielfläche; dort trifft der Blick das Feld.</summary>
    public const float Top = 1.5f;

    /// <summary>Schach und Dame: linke Kante des Felds und Breite eines Quadrats.</summary>
    public const float Edge = 2, Square = 1.5f;

    /// <summary>Mühle: erste Linie und Abstand der Linien.</summary>
    public const float Line = 2.3f, Gap = (16 - 2 * Line) / 6;

    /// <summary>Backgammon: Rahmen, Breite einer Spitze, der Steg in der Mitte und die Ablage rechts.</summary>
    public const float Frame = 0.8f, Spike = 0.95f, BarWide = 1.3f, LeftEnd = Frame + 6 * Spike, RightFrom = LeftEnd + BarWide, RightEnd = RightFrom + 6 * Spike, TrayFrom = RightEnd + 0.3f,
        Disc = 0.44f, DiscHigh = 0.3f;

    public const float Stone = 0.62f, StoneHigh = 0.34f;

    /// <summary>Mitte und Höhe der Unterkante eines Steins.</summary>
    public static (float X, float Y, float Z) SpotOf(TableKind kind, GamePiece p) => kind switch
    {
        TableKind.Chess => p.Point < 64 ? (Edge + (p.Point % 8 + 0.5f) * Square, Top, 16 - Edge - (p.Point / 8 + 0.5f) * Square) : Beside(p, 0.92f, 1),
        TableKind.Draughts => p.Point < 64 ? (Edge + (p.Point % 8 + 0.5f) * Square, Top, 16 - Edge - (p.Point / 8 + 0.5f) * Square) : Beside(p, 1.5f, 2),
        TableKind.Morris => p.Point < MorrisGame.Points ? MorrisGame.Place(p.Point) is var (x, y) ? (Line + x * Gap, Top, 16 - Line - y * Gap) : default
            : p.Point == TableGame.Hand ? (2.6f + p.Index * 1.35f, Top, p.Side == 0 ? 15.05f : 0.95f) : Beside(p, 1.4f, 1),
        _ => Backgammon(p),
    };

    /// <summary>Geschlagenes liegt am Rand: Weiße links, Schwarze rechts, von dem aus, der sie schlug.</summary>
    private static (float X, float Y, float Z) Beside(GamePiece p, float step, int high)
    {
        float along = 1.55f + p.Index / high * step;
        return (p.Side == 0 ? 0.98f : 15.02f, Top + p.Index % high * StoneHigh, p.Side == 0 ? along : 16 - along);
    }

    private static (float X, float Y, float Z) Backgammon(GamePiece p)
    {
        if (p.Point == BackgammonGame.Off)
        {
            float far = 1.5f + p.Index / 3 * 1.05f;
            return ((TrayFrom + 16 - 0.5f) / 2, Top + p.Index % 3 * DiscHigh, p.Side == 0 ? 16 - far : far);
        }
        if (p.Point == BackgammonGame.Bar) return ((LeftEnd + RightFrom) / 2, Top + 0.5f + p.Index / 4 * DiscHigh, p.Side == 0 ? 6.9f - p.Index % 4 * 0.95f : 9.1f + p.Index % 4 * 0.95f);
        int layer = p.Index / 5;
        float reach = Frame + 0.1f + Disc + (p.Index % 5) * 2 * Disc * 1.02f;
        return (SpikeX(p.Point), Top + layer * DiscHigh, p.Point < 12 ? 16 - reach : reach);
    }

    /// <summary>Mitte einer Spitze: 0 vorn rechts, 11 vorn links, 12 hinten links, 23 hinten rechts.</summary>
    public static float SpikeX(int point)
    {
        int column = point < 12 ? 11 - point : point - 12;
        return column < 6 ? Frame + (column + 0.5f) * Spike : RightFrom + (column - 6 + 0.5f) * Spike;
    }

    /// <summary>Eine Stelle des Blocks (Pixel), wie man sie von vorn sieht, wenn er in dieser Richtung steht.</summary>
    public static (double X, double Z) FromFront(int facing, double x, double z) => (facing & 3) switch { 0 => (x, z), 1 => (z, 16 - x), 2 => (16 - x, 16 - z), _ => (16 - z, x) };

    /// <summary>Höhe einer Schachfigur, damit man sie auch am Kopf fassen kann.</summary>
    public static double HighOf(TableKind kind, int type) => kind != TableKind.Chess ? 0.36 : type switch { ChessGame.Pawn => 1.39, ChessGame.Knight => 1.85, ChessGame.Bishop => 2.18, ChessGame.Rook => 1.66, ChessGame.Queen => 2.3, _ => 2.8 };

    /// <summary>
    /// Worauf ein Blick zeigt, der bei (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) beginnt (Pixel, von vorn gesehen): erst die Figur, an der er hängen bleibt,
    /// sonst das Feld dahinter. Ist schon ein Stein gewählt und das Feld ein Ziel, zählt das Feld. Durch Figuren, mit denen man gerade nichts anfangen kann, geht der Blick
    /// hindurch, wenn dahinter eine steht, mit der es geht: Sonst verdeckte der König zu Anfang seinen Bauern.
    /// </summary>
    public static int Aim(TableGame game, int picked, (double X, double Y, double Z) eye, (double X, double Y, double Z) way)
    {
        if (way.Y > -1e-4) return -1;
        double end = (Top - eye.Y) / way.Y, from = (Top + 2.9 - eye.Y) / way.Y;
        if (end < 0) return -1;
        int field = PointAt(game.Kind, 0, eye.X + way.X * end, eye.Z + way.Z * end), piece = -1;
        bool Serves(int at) => game.Legal().Any(m => m.From == at || m.From == picked && m.To == at);
        if (game.Kind == TableKind.Chess)
        {
            var tall = game.Pieces().Where(p => p.Point < 64).ToDictionary(p => p.Point, p => HighOf(game.Kind, p.Type));
            double step = 0.12 / System.Math.Sqrt(way.X * way.X + way.Y * way.Y + way.Z * way.Z);
            for (double t = System.Math.Max(0, from); t < end && (piece < 0 || !Serves(piece)); t += step)
            {
                double x = eye.X + way.X * t, y = eye.Y + way.Y * t - Top, z = eye.Z + way.Z * t;
                int at = PointAt(game.Kind, 0, x, z);
                if (at < 0 || !tall.TryGetValue(at, out double high) || y > high) continue;
                var (cx, _, cz) = SpotOf(game.Kind, new GamePiece(at, 0, 0, 0));
                if ((x - cx) * (x - cx) + (z - cz) * (z - cz) < 0.5 * 0.5 && (piece < 0 || Serves(at))) piece = at;
            }
        }
        if (piece < 0 || piece == field) return field;
        var aims = TableHand.Targets(game, picked);
        return picked >= 0 && !aims.Contains(piece) && aims.Contains(field) || !Serves(piece) && Serves(field) ? field : piece;
    }

    /// <summary>Das Feld an dieser Stelle des Blocks (Pixel), für ein Brett in dieser Richtung; −1: keines.</summary>
    public static int PointAt(TableKind kind, int facing, double x, double z)
    {
        (x, z) = FromFront(facing, x, z);
        switch (kind)
        {
            case TableKind.Chess or TableKind.Draughts:
            {
                double file = (x - Edge) / Square, rank = (16 - Edge - z) / Square;
                return file is >= 0 and < 8 && rank is >= 0 and < 8 ? (int)rank * 8 + (int)file : -1;
            }
            case TableKind.Morris:
                for (int p = 0; p < MorrisGame.Points; p++)
                {
                    var (px, py) = MorrisGame.Place(p);
                    double dx = Line + px * Gap - x, dz = 16 - Line - py * Gap - z;
                    if (dx * dx + dz * dz < 0.95 * 0.95) return p;
                }
                return -1;
            default:
            {
                if (x < Frame || x > 16 - 0.3 || z < Frame || z > 16 - Frame) return -1;
                if (x > TrayFrom - 0.2) return BackgammonGame.Off;
                if (x > LeftEnd && x < RightFrom) return BackgammonGame.Bar;
                int column = x <= LeftEnd ? (int)((x - Frame) / Spike) : 6 + (int)((x - RightFrom) / Spike);
                if (column is < 0 or > 11) return -1;
                return z > 8 ? 11 - column : 12 + column;
            }
        }
    }
}
