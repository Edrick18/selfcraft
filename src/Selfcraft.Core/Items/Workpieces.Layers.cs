using Selfcraft.Core.Math;

namespace Selfcraft.Core.Items;

/// <summary>Rechteck aus Würfeln einer Schicht, beide Ecken eingeschlossen. Leer, wenn die zweite Ecke vor der ersten liegt.</summary>
public readonly record struct CellArea(int X0, int Y0, int X1, int Y1)
{
    public bool IsEmpty => X1 < X0 || Y1 < Y0;

    public bool Has(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;

    /// <summary>Was in beiden liegt.</summary>
    public CellArea Cut(CellArea o) => new(System.Math.Max(X0, o.X0), System.Math.Max(Y0, o.Y0), System.Math.Min(X1, o.X1), System.Math.Min(Y1, o.Y1));

    /// <summary>So groß, dass auch dieser Würfel darin liegt.</summary>
    public CellArea With(int x, int y) => new(System.Math.Min(X0, x), System.Math.Min(Y0, y), System.Math.Max(X1, x), System.Math.Max(Y1, y));

    public static readonly CellArea None = new(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
}

/// <summary>
/// Ton formen geht wie in Vintage Story immer nur in einer Schicht: der untersten, die noch nicht stimmt (<see cref="Workpiece.CurrentLayer"/>, dort
/// schimmert die Vorlage). Gesetzt wird höchstens im Rechteck um die Vorlage dieser Schicht, weggenommen überall in ihr. Hier steht, welchen Würfel
/// davon ein Blick und ein Pinsel meinen.
/// </summary>
public static partial class Workpieces
{
    /// <summary>Welche Würfel ein Pinsel dieser Breite trifft, wenn er auf (x, y) zeigt.</summary>
    public static CellArea Stroke(int x, int y, int brush)
    {
        brush = System.Math.Clamp(brush, 1, MaxBrush);
        int from = -(brush - 1) / 2;
        return new(x + from, y + from, x + from + brush - 1, y + from + brush - 1);
    }

    /// <summary>
    /// Welchen Würfel der Blick zum Bearbeiten meint. Beim Klopfen und Schnitzen den getroffenen (<see cref="Pick"/>), beim Ton immer einen der
    /// aktuellen Schicht: den ersten auf dem Weg durch sie, der schon steht oder in der Vorlage noch fehlt, sonst den letzten, über dem Boden oder vor
    /// der Wand dahinter. Streift der Blick die Schicht gar nicht, etwa außen an der Wand darunter, gilt die Stelle über dem getroffenen Würfel. Was in
    /// alten Stücken schon höher liegt, verdeckt nichts.
    /// </summary>
    public static WorkHit? Aim(Workpiece w, Vec3d origin, Vec3d dir)
    {
        if (!IsClay(w.Kind) || w.Template is not { } r) return Pick(w, origin, dir);
        int layer = w.CurrentLayer();
        WorkHit At(int x, int y) => new(x, y, layer, 0, 1, 0);
        var hit = Pick(w, origin, dir);
        bool below = origin.Y * Size < layer && hit is { } low && low.Layer < layer; // von unten heraufgeschaut: Die Wand steht davor
        if (!below)
        {
            var path = Through(layer, origin, dir);
            foreach (var (x, y) in path)
                if (w.At(x, y, layer) || r.At(x, y, layer)) return At(x, y);
            if (path.Count > 0) return At(path[^1].X, path[^1].Y);
        }
        return hit is { } h ? At(h.X, h.Y) : null;
    }

    /// <summary>Die Felder einer Schicht, durch die der Blick geht, vom Auge weg.</summary>
    private static List<(int X, int Y)> Through(int layer, Vec3d origin, Vec3d dir)
    {
        var path = new List<(int, int)>();
        double ox = origin.X * Size, oy = origin.Y * Size, oz = origin.Z * Size, from = 0, to = double.MaxValue;
        bool Clip(double o, double d, double low, double high)
        {
            if (System.Math.Abs(d) < 1e-12) return o >= low && o < high;
            double a = (low - o) / d, b = (high - o) / d;
            (from, to) = (System.Math.Max(from, System.Math.Min(a, b)), System.Math.Min(to, System.Math.Max(a, b)));
            return from < to;
        }
        if (!Clip(ox, dir.X, 0, Size) || !Clip(oy, dir.Y, layer, layer + 1) || !Clip(oz, dir.Z, 0, Size)) return path;
        // Von einer Feldgrenze zur nächsten; in der Mitte jedes Abschnitts steht fest, in welchem Feld er liegt
        while (from < to && path.Count < 3 * Size)
        {
            double next = to;
            foreach (var (o, d) in ((double, double)[])[(ox, dir.X), (oz, dir.Z)])
            {
                if (System.Math.Abs(d) < 1e-12) continue;
                double p = o + d * from, edge = d > 0 ? System.Math.Floor(p + 1e-9) + 1 : System.Math.Ceiling(p - 1e-9) - 1;
                next = System.Math.Min(next, (edge - o) / d);
            }
            double mid = (from + next) / 2;
            int x = (int)System.Math.Floor(ox + dir.X * mid), y = (int)System.Math.Floor(oz + dir.Z * mid);
            if ((uint)x < Size && (uint)y < Size) path.Add((x, y));
            from = next + 1e-9;
        }
        return path;
    }
}
