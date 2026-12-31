namespace Selfcraft.Core.Figures;

/// <summary>
/// Verteilt die Bilder der Figuren im Sammelbild der Tiere. Sie kommen in beliebiger Reihenfolge und in sehr verschiedenen Höhen: Jedes Bild geht in die
/// niedrigste Reihe, in die es passt, ohne mehr als ein Drittel ihrer Höhe zu verschenken, sonst beginnt eine neue.
/// </summary>
public sealed class FigureSheet
{
    /// <summary>Größe des Sammelbilds in Bildpunkten: Platz für alle Tiere mit jedem Vlies, Geweih und Geschirr, dazu die Fische.</summary>
    public const int Width = 2048, Height = 5120;

    private readonly List<(int Y, int High, int Used)> _rows = [];

    /// <summary>So viele Zeilen sind vergeben.</summary>
    public int Bottom { get; private set; }

    /// <summary>Ein Platz für ein Bild dieser Größe; null, wenn keiner mehr frei ist.</summary>
    public (int X, int Y)? Place(int width, int height)
    {
        if (width > Width) return null;
        int best = Row(height * 3 / 2);
        if (best < 0 && Bottom + height <= Height)
        {
            best = _rows.Count;
            _rows.Add((Bottom, height, 0));
            Bottom += height;
        }
        if (best < 0) best = Row(int.MaxValue); // voll: dann eben mit Verschnitt
        if (best < 0) return null;
        var row = _rows[best];
        _rows[best] = row with { Used = row.Used + width };
        return (row.Used, row.Y);

        int Row(int most)
        {
            int found = -1;
            for (int i = 0; i < _rows.Count; i++)
                if (_rows[i].High >= height && _rows[i].High <= most && _rows[i].Used + width <= Width && (found < 0 || _rows[i].High < _rows[found].High)) found = i;
            return found;
        }
    }
}
