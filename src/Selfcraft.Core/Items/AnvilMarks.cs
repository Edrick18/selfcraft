using System;
using System.Collections.Generic;

namespace Selfcraft.Core.Items;

/// <summary>
/// Was der nächste Hammerschlag trifft: ein Quader aus Würfeln des Stücks (x zum Horn, y quer, Schicht nach oben; Breite
/// <see cref="SizeX"/> × <see cref="SizeY"/>), beim Stauchen dazu der Platz, auf dem der Würfel landet. <see cref="Works"/> ist falsch,
/// wenn der Schlag nichts ändern würde.
/// </summary>
public readonly record struct StrikeMark(int X, int Y, int Layer, int SizeX, int SizeY, (int X, int Y, int Layer)? Target, bool Works);

/// <summary>Anzeigehilfen für das Stück auf dem Amboss (ohne Grafik, damit sie prüfbar sind).</summary>
public static class AnvilMarks
{
    private const int S = AnvilWork.Size, L = AnvilWork.Layers;

    /// <summary>
    /// Vorschau auf den Schlag auf den Würfel (x, y, <paramref name="layer"/>; −1 = der oberste): Der schwere Schlag trifft die neun Würfel
    /// ringsum, Stauchen schiebt den Würfel in Richtung <paramref name="dir"/>, Trennen nimmt ihn weg, bei Schlacke samt der Schlacke
    /// ringsum. Null, wo kein Würfel ist.
    /// </summary>
    public static StrikeMark? Strike(byte[] voxels, SmithMode mode, int x, int y, int layer, int dir)
    {
        var piece = new SmithPiece(-1, voxels);
        if (layer < 0) layer = piece.Height(x, y) - 1;
        byte hit = piece.At(x, y, layer);
        if (hit == AnvilWork.Empty) return null;
        StrikeMark Around(bool works)
        {
            int x0 = System.Math.Max(0, x - 1), y0 = System.Math.Max(0, y - 1), x1 = System.Math.Min(S - 1, x + 1), y1 = System.Math.Min(S - 1, y + 1);
            return new StrikeMark(x0, y0, layer, x1 - x0 + 1, y1 - y0 + 1, null, works);
        }
        switch (mode)
        {
            case SmithMode.Split:
                return hit == AnvilWork.Slag ? Around(true) : new StrikeMark(x, y, layer, 1, 1, null, true);
            case SmithMode.Upset:
            {
                int to = piece.UpsetTarget(x, y, layer, dir);
                return new StrikeMark(x, y, layer, 1, 1, to < 0 ? null : (to % S, to / S % S, to / (S * S)), to >= 0);
            }
            default:
                return Around(piece.Copy().Apply(SmithMode.Hit, x, y, 0, layer));
        }
    }

    /// <summary>
    /// Umriss eines Würfelhaufens als Kantenstücke von je einem Würfel Länge: Anfangsecke und Achse (0 = x, 1 = Schicht, 2 = y).
    /// Gezeichnet werden nur Außenkanten und Knicke, keine Linien mitten auf ebenen Flächen.
    /// </summary>
    public static List<(int X, int Y, int Layer, int Axis)> Outline(Func<int, int, int, bool> filled)
    {
        var edges = new List<(int, int, int, int)>();
        bool At(int x, int y, int l) => x >= 0 && x < S && y >= 0 && y < S && l >= 0 && l < L && filled(x, y, l);
        void Check(bool a, bool b, bool c, bool d, int x, int y, int l, int axis)
        {
            // a und d sowie b und c liegen über Eck
            int n = (a ? 1 : 0) + (b ? 1 : 0) + (c ? 1 : 0) + (d ? 1 : 0);
            if (n % 2 == 1 || n == 2 && a == d) edges.Add((x, y, l, axis));
        }
        for (int l = 0; l <= L; l++)
        for (int y = 0; y <= S; y++)
        for (int x = 0; x <= S; x++)
        {
            if (x < S) Check(At(x, y - 1, l - 1), At(x, y, l - 1), At(x, y - 1, l), At(x, y, l), x, y, l, 0);
            if (l < L) Check(At(x - 1, y - 1, l), At(x, y - 1, l), At(x - 1, y, l), At(x, y, l), x, y, l, 1);
            if (y < S) Check(At(x - 1, y, l - 1), At(x, y, l - 1), At(x - 1, y, l), At(x, y, l), x, y, l, 2);
        }
        return edges;
    }

    /// <summary>
    /// Wie viel wärmer oder kälter (°C) glühendes Metall an einer Würfelecke aussieht: innen heißer, an Kanten und Spitzen kühler,
    /// dazu eine leichte Fleckung wie von Zunder.
    /// </summary>
    public static int HeatOffset(byte[] voxels, int x, int y, int layer)
    {
        int n = 0;
        for (int dl = -1; dl <= 0; dl++)
        for (int dy = -1; dy <= 0; dy++)
        for (int dx = -1; dx <= 0; dx++)
        {
            int cx = x + dx, cy = y + dy, cl = layer + dl;
            if (cx >= 0 && cx < S && cy >= 0 && cy < S && cl >= 0 && cl < L && voxels[AnvilWork.Index(cx, cy, cl)] != AnvilWork.Empty) n++;
        }
        int fleck = (int)(Gen.Hashing.Unit(31, x, y, layer) * 50) - 25;
        return (n - 3) * 60 + fleck;
    }
}
