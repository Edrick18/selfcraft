using System;

namespace Selfcraft.Core.Items;

/// <summary>
/// Klopfen, Schmieden und Tonformen „von selbst“ (Wunsch des Nutzers, Dezember 2026): Wer es im Menü am Werkstück wählt, hält nur noch die Maustaste,
/// und jeder Schlag sitzt. Dafür geht es ruhig voran: langsamer als ein Hammerwerk und nicht schneller als eine geübte Hand. Material, Hitze und
/// Abnutzung kosten dasselbe wie von Hand. Der Server führt die Schläge aus und hält das Tempo ein.
/// </summary>
public static partial class AutoWork
{
    /// <summary>Klopfen: ein Schlag alle so viele Sekunden. Jeder löst einen Würfel und alles, was danach lose ist.</summary>
    public const double KnapSeconds = 0.3;

    /// <summary>Schmieden: ein Schlag alle so viele Sekunden, und so viele Züge des Planers (<see cref="SmithSolver"/>) schafft er.</summary>
    public const double SmithSeconds = 0.6;
    public const int SmithMoves = 3;

    /// <summary>In so viele Stücke zerlegt der Takt von selbst den Rand; jedes fällt ab, sobald es rundum los ist.</summary>
    private const int KnapSectors = 5;

    /// <summary>
    /// Welcher Würfel beim Klopfen als Nächstes abspringt, oder null. Der Schlag folgt der Form: vom Rand herein bis an die Vorlage, an ihr
    /// entlang und wieder hinaus, dann fällt das Stück dazwischen ab (<see cref="Workpiece.Apply"/>). Ein Würfel der Vorlage ist nie dabei.
    /// </summary>
    public static (int X, int Y)? NextChip(Workpiece w)
    {
        if (w.Template is not { } r || !Workpieces.IsKnapping(w.Kind)) return null;
        const int n = Workpieces.Size;
        double mx = 0, my = 0, turn = 2 * System.Math.PI;
        int kept = 0;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
            if (r.At(x, y, 0)) (mx, my, kept) = (mx + x, my + y, kept + 1);
        if (kept == 0) return null;
        (mx, my) = (mx / kept, my / kept);

        (int X, int Y)? best = null;
        double first = double.MaxValue;
        void Offer(int x, int y, double order)
        {
            if (order < first && w.At(x, y, 0) && !r.At(x, y, 0)) (best, first) = ((x, y), order);
        }
        // An der Vorlage entlang, reihum
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
            if (r.At(x - 1, y, 0) || r.At(x + 1, y, 0) || r.At(x, y - 1, 0) || r.At(x, y + 1, 0))
                Offer(x, y, (System.Math.Atan2(y - my, x - mx) + turn) % turn);
        // Vor jedem Abschnitt ein Schnitt vom Rand herein: Er kommt vor allem, was in seiner Richtung oder dahinter liegt
        for (int k = 0; k < KnapSectors; k++)
        {
            double a = turn * k / KnapSectors, step = 0;
            for (double d = n; d > 0; d -= 0.5)
            {
                int x = (int)System.Math.Round(mx + System.Math.Cos(a) * d), y = (int)System.Math.Round(my + System.Math.Sin(a) * d);
                if (r.At(x, y, 0)) break;
                Offer(x, y, a - 0.01 + 0.0001 * step++);
            }
        }
        if (best is not null) return best;
        // Was sonst noch an der Vorlage hängt (kommt nur bei Löchern in einer Vorlage vor)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
            Offer(x, y, 0);
        return best;
    }

    /// <summary>
    /// Muss dort, wohin man schaut, noch etwas weg? Sonst sucht sich der gehaltene Schlag auch von Hand die nächste Stelle (<see cref="NextChip"/>):
    /// Wer die Taste hält, kommt immer voran, ob er auf die fertige Mitte schaut oder neben den Stein.
    /// </summary>
    public static bool AimsAtWaste(Workpiece w, WorkHit? at) =>
        at is { Floor: false } hit && w.At(hit.X, hit.Y, hit.Layer) && w.Template is { } r && !r.At(hit.X, hit.Y, hit.Layer);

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
