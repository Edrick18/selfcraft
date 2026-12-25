using static System.Math;

namespace Selfcraft.Core.World;

/// <summary>Bestand einer Gegend im Spielstand (fish_stock.json): Nummer der Gegend, Stand (0 bis 1) und der Spieltag, zu dem er galt.</summary>
public sealed class SavedFishStock
{
    public int X { get; set; }
    public int Z { get; set; }
    public double Level { get; set; }
    public double Day { get; set; }
}

/// <summary>
/// Fischbestand je Gegend (<see cref="Size"/> × <see cref="Size"/> Säulen), 1 ist unberührt. Jeder Fang nimmt davon, gemessen daran, wie viel Wasser die
/// Gegend hat; danach erholt er sich gleichmäßig. Gemerkt werden nur Gegenden, in denen gefischt wurde. Reine Rechnung, Zahlen vorläufig.
/// </summary>
public sealed class FishStock
{
    /// <summary>Kantenlänge einer Gegend in Blöcken.</summary>
    public const int Size = 32;

    /// <summary>So viele Spieltage braucht eine leergefischte Gegend, bis sie wieder voll ist.</summary>
    public const double RecoverDays = 8;

    /// <summary>So viel Fisch ernährt jede Wassersäule (<see cref="BoatNet.Weight"/>): Eine Gegend voll Wasser füllt das Netz gut viermal.</summary>
    public const double PerColumn = 0.16;

    /// <summary>Auch ein kleiner Teich zählt wie so viele Wassersäulen, sonst angelte ihn ein Einzelner an einem Nachmittag leer.</summary>
    public const int LeastWater = 256;

    /// <summary>Ab diesem Stand gilt eine Gegend als voll.</summary>
    private const double AsGoodAsFull = 0.999;

    private readonly Dictionary<(int X, int Z), (double Level, double Day)> _fished = [];

    /// <summary>Gegenden, in denen sich ein Fang noch auswirkt.</summary>
    public int Count => _fished.Count;

    public static int CellOf(double v) => (int)Floor(v / Size);

    /// <summary>Bestand an dieser Stelle zur Spielzeit <paramref name="day"/> (0 bis 1).</summary>
    public double At(double x, double z, double day) => _fished.TryGetValue((CellOf(x), CellOf(z)), out var f) ? Recovered(f, day) : 1;

    // Wird die Uhr zurückgestellt, bleibt der Bestand stehen, bis sie wieder so weit ist
    private static double Recovered((double Level, double Day) f, double day) => Min(1, f.Level + Max(0, day - f.Day) / RecoverDays);

    /// <summary>
    /// Hier wurde so viel Fisch gefangen (<see cref="BoatNet.Weight"/>). <paramref name="water"/>: Wassersäulen der Gegend; je mehr es sind, desto weniger
    /// macht ein Fang aus.
    /// </summary>
    public void Take(double x, double z, double weight, int water, double day)
    {
        if (weight <= 0) return;
        double level = At(x, z, day) - weight / (Max(water, LeastWater) * PerColumn);
        _fished[(CellOf(x), CellOf(z))] = (Max(0, level), day);
    }

    /// <summary>Für den Spielstand; was sich ganz erholt hat, fällt dabei heraus.</summary>
    public List<SavedFishStock> Save(double day)
    {
        foreach (var (cell, f) in _fished.ToArray())
            if (Recovered(f, day) >= AsGoodAsFull) _fished.Remove(cell);
        return [.. _fished.Select(f => new SavedFishStock { X = f.Key.X, Z = f.Key.Z, Level = f.Value.Level, Day = f.Value.Day })];
    }

    public void Load(IEnumerable<SavedFishStock> saved)
    {
        _fished.Clear();
        foreach (var s in saved)
            if (double.IsFinite(s.Level) && double.IsFinite(s.Day)) _fished[(s.X, s.Z)] = (Clamp(s.Level, 0, 1), s.Day);
    }
}
