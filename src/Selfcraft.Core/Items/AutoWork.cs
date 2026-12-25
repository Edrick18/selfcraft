using System;
using System.Collections.Generic;

namespace Selfcraft.Core.Items;

/// <summary>
/// Klopfen und Schmieden „von selbst“ (Wunsch des Nutzers, Dezember 2026): Wer die Einstellung wählt, hält nur noch die linke Maustaste, und
/// jeder Schlag sitzt. Dafür geht es ruhig voran: langsamer als ein Hammerwerk und nicht schneller als eine geübte Hand. Material, Hitze und
/// Abnutzung kosten dasselbe wie von Hand. Der Server führt die Schläge aus und hält das Tempo ein.
/// </summary>
public static class AutoWork
{
    /// <summary>Klopfen: ein Schlag alle so viele Sekunden, und so viele Würfel springen dabei ab.</summary>
    public const double KnapSeconds = 0.4;
    public const int KnapChips = 2;

    /// <summary>Schmieden: ein Schlag alle so viele Sekunden, und so viele Züge des Planers (<see cref="SmithSolver"/>) schafft er.</summary>
    public const double SmithSeconds = 0.6;
    public const int SmithMoves = 3;

    /// <summary>
    /// Welcher Würfel beim Klopfen als Nächstes abspringt, oder null: der am weitesten von der Vorlage entfernte, reihum. So schält sich das
    /// Stück von außen nach innen heraus. Ein Würfel der Vorlage ist nie dabei.
    /// </summary>
    public static (int X, int Y)? NextChip(Workpiece w)
    {
        if (w.Template is not { } r || !Workpieces.IsKnapping(w.Kind)) return null;
        var keep = new List<(int X, int Y)>();
        for (int y = 0; y < Workpieces.Size; y++)
        for (int x = 0; x < Workpieces.Size; x++)
            if (r.At(x, y, 0)) keep.Add((x, y));
        (int X, int Y)? best = null;
        int far = -1;
        double turn = 0;
        for (int y = 0; y < Workpieces.Size; y++)
        for (int x = 0; x < Workpieces.Size; x++)
        {
            if (!w.At(x, y, 0) || r.At(x, y, 0)) continue;
            int d = int.MaxValue;
            foreach (var (kx, ky) in keep) d = System.Math.Min(d, System.Math.Max(System.Math.Abs(kx - x), System.Math.Abs(ky - y)));
            double a = System.Math.Atan2(y - 7.5, x - 7.5);
            if (d < far || d == far && a >= turn) continue;
            (best, far, turn) = ((x, y), d, a);
        }
        return best;
    }

    /// <summary>
    /// Darf jetzt ein Schlag fallen? <paramref name="next"/> ist der Zeitpunkt, zu dem der nächste fällig ist, und rückt mit jedem Schlag weiter.
    /// Einer darf etwas zu früh kommen (das Netz bündelt Nachrichten), im Mittel bleibt es beim Takt.
    /// </summary>
    public static bool Beat(ref double next, double now, double seconds)
    {
        if (now < next - seconds / 2) return false;
        next = System.Math.Max(now, next) + seconds;
        return true;
    }
}
