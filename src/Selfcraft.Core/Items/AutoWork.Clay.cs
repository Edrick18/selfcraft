using System;

namespace Selfcraft.Core.Items;

/// <summary>Ein Pinselstrich am Ton: setzen oder wegnehmen, wohin der Pinsel zeigt und wie breit er ist (<see cref="Workpieces.Stroke"/>).</summary>
public readonly record struct ClayStroke(bool Add, int X, int Y, int Layer, int Brush)
{
    public CellArea Area => Workpieces.Stroke(X, Y, Brush);
}

/// <summary>
/// Ton formen „von selbst“: Die gehaltene Taste setzt Strich für Strich, was in der aktuellen Schicht fehlt, jeweils mit dem Pinsel, der am meisten
/// schafft und nur Würfel der Vorlage trifft, reihum wie auf der Drehscheibe. Was falsch liegt, kommt vorher weg. Der Ton kommt wie von Hand aus der Hand.
/// </summary>
public static partial class AutoWork
{
    /// <summary>Formen: ein Pinselstrich alle so viele Sekunden. Wer selbst zielt, setzt schneller und kann gleiche Schichten auf einmal übernehmen.</summary>
    public const double ClaySeconds = 0.3;

    /// <summary>Der nächste Pinselstrich, oder null, wenn das Stück fertig ist oder kein Ton.</summary>
    public static ClayStroke? NextStroke(Workpiece w)
    {
        if (!Workpieces.IsClay(w.Kind) || w.Template is not { } r) return null;
        int layer = w.CurrentLayer();
        var around = r.Area(layer);
        double mx = (around.X0 + around.X1) / 2.0, my = (around.Y0 + around.Y1) / 2.0;
        // Reihum um die Mitte, bei gleicher Richtung von außen nach innen
        double Order(CellArea a)
        {
            double dx = (a.X0 + a.X1) / 2.0 - mx, dy = (a.Y0 + a.Y1) / 2.0 - my, turn = 2 * System.Math.PI;
            return (System.Math.Atan2(dy, dx) + turn) % turn - 0.02 * System.Math.Sqrt(dx * dx + dy * dy);
        }
        ClayStroke? best = null;
        foreach (bool add in (bool[])[false, true])
        {
            int most = 0;
            double first = 0;
            for (int brush = Workpieces.MaxBrush; brush >= 1; brush--)
            {
                if (most >= brush * brush) break; // ein schmalerer Pinsel schafft nicht mehr
                for (int y = 0; y < Workpieces.Size; y++)
                for (int x = 0; x < Workpieces.Size; x++)
                {
                    var stroke = new ClayStroke(add, x, y, layer, brush);
                    int gain = Gain(w, r, stroke);
                    if (gain == 0 || gain < most) continue;
                    double order = Order(stroke.Area);
                    if (gain > most || order < first - 1e-9) (best, most, first) = (stroke, gain, order);
                }
            }
            if (best is not null) return best;
        }
        return null;
    }

    /// <summary>Wie viele Würfel der Strich richtigstellt; 0, wenn er dabei einen falsch macht oder über das Feld hinausragt.</summary>
    private static int Gain(Workpiece w, WorkRecipe r, ClayStroke s)
    {
        var area = s.Area;
        if (area.X0 < 0 || area.Y0 < 0 || area.X1 >= Workpieces.Size || area.Y1 >= Workpieces.Size) return 0;
        int gain = 0;
        for (int y = area.Y0; y <= area.Y1; y++)
        for (int x = area.X0; x <= area.X1; x++)
        {
            bool want = r.At(x, y, s.Layer), there = w.At(x, y, s.Layer);
            if (want == there) { if (want != s.Add) return 0; } // stimmt schon, der Strich machte es falsch
            else if (want == s.Add) gain++;
        }
        return gain;
    }
}
