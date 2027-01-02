using Selfcraft.Core.Server;
using Selfcraft.Core.Time;

namespace Selfcraft.Core.World;

/// <summary>
/// Der Wasserstand des Meeres in diesem Augenblick: wie viele Blöcke unter Hochwasser (<paramref name="Drop"/>, nie über 0) und ab welchem Jahresmittel
/// das Meer gerade zufriert (<paramref name="Frost"/>); dort steht es still, sonst hinge das Eis in der Luft.
/// </summary>
public readonly record struct Tide(double Drop, double Frost)
{
    public static readonly Tide None = new(0, -100);

    /// <summary>Höhe der Meeresfläche in der Welt, wo die Gezeiten zu <paramref name="share"/> wirken und das Jahresmittel <paramref name="mean"/> ist.</summary>
    public double LevelAt(double share, double mean) => Tides.High + Drop * share * Tides.Thaw(mean, Frost);
}

/// <summary>
/// Ebbe und Flut. Das Meer der Welterzeugung ist der höchste Stand der Springflut; von dort sinkt es nur. So steht nie Wasser, wo heute keines ist, und kein
/// Keller, Hafen oder Feld läuft voll. Die Blöcke bleiben dabei, wie sie sind: Die Fläche wird gerechnet, im Spiel vom Shader
/// (<c>BlockMaterials</c>) und für alles, was schwimmt, watet oder taucht, von <see cref="Waters"/>. Kein Chunk wird neu gebaut oder gespeichert. Der Stand
/// folgt allein aus dem Kalender, darum haben Server und alle Spieler denselben. Wie stark die Gezeiten an einer Küste wirken, sagt die Welterzeugung
/// (<c>TerrainGenerator.Tides.cs</c>) je Chunk (<see cref="TideCorners"/>): Flüsse, Seen und Sümpfe bleiben, wie sie sind. Alle Zahlen vorläufig.
/// </summary>
public static class Tides
{
    /// <summary>Höchster Stand: die Meeresfläche der Welterzeugung.</summary>
    public const double High = WorldConstants.SeaLevel + 0.88;

    /// <summary>Mittlerer Stand unter dem höchsten und Ausschlag bei Nipptide und Springtide (Blöcke).</summary>
    public const double Mean = 1, Neap = 0.4, Spring = 1;

    /// <summary>Tiefster Wasserblock, den die Ebbe noch leeren kann.</summary>
    public const int Lowest = WorldConstants.SeaLevel - 2;

    /// <summary>So viel Jahresmittel (°C) über der Frostgrenze wirken die Gezeiten voll.</summary>
    public const double ThawWidth = 3;

    /// <summary>Stand in Blöcken unter dem höchsten (0 bis −2): zweimal am Tag Hochwasser, wenn der Mond oben oder gegenüber steht.</summary>
    public static double DropAt(double totalDays, double daysPerMonth)
    {
        double moon = Phase(totalDays, daysPerMonth);
        return -Mean + Swing(moon) * System.Math.Cos(4 * System.Math.PI * (totalDays - System.Math.Floor(totalDays) - moon));
    }

    /// <summary>So tief (Blöcke unter dem höchsten Stand, unter 0) fällt das Meer in diesen Stunden.</summary>
    public static double LowestAround(double totalDays, double daysPerMonth) => -Mean - Swing(Phase(totalDays, daysPerMonth));

    private static double Phase(double totalDays, double daysPerMonth) => totalDays / daysPerMonth - System.Math.Floor(totalDays / daysPerMonth);

    /// <summary>Ausschlag nach der Mondphase (0 und 1 Neumond, 0,5 Vollmond): dann Springtide, bei Halbmond Nipptide.</summary>
    public static double Swing(double moon) => Neap + (Spring - Neap) * (0.5 + 0.5 * System.Math.Cos(4 * System.Math.PI * moon));

    /// <summary>Wie weit die Gezeiten bei diesem Jahresmittel gehen: 0, wo das Meer gerade zufriert, sonst 1.</summary>
    public static double Thaw(double mean, double frost)
    {
        double t = System.Math.Clamp((mean - frost) / ThawWidth, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Der Stand jetzt nach Kalender und Regeln der Welt.</summary>
    public static Tide Now(GameCalendar calendar, WorldSettings rules) =>
        rules.Tides ? new(DropAt(calendar.TotalDays, calendar.DaysPerMonth), FrostLine(calendar, rules)) : Tide.None;

    /// <summary>
    /// Jahresmittel, bei dem heute noch Eis auf dem Meer liegen kann (<see cref="SeasonFrost"/>). Flache Ufer frieren schon bis 1 °C im Tagesmittel zu
    /// (<c>TerrainGenerator.FreezesBelow</c>), dazu etwas Spielraum für den Tageswechsel und die Rundung im Chunk.
    /// </summary>
    private static double FrostLine(GameCalendar calendar, WorldSettings rules)
    {
        double year = rules.Seasons ? calendar.YearFraction : (rules.HeldMonth + 0.5) / GameCalendar.MonthsPerYear;
        var frost = new SeasonFrost(SeasonFrost.WaveAt(year - SeasonFrost.Lag), rules.HarshWinters);
        double low = -40, high = 40; // die Luft steigt mit dem Jahresmittel
        for (int i = 0; i < 16; i++)
        {
            double middle = (low + high) / 2;
            if (frost.Air(middle) < 1.3) low = middle; else high = middle;
        }
        return high;
    }

    /// <summary>
    /// Die Sichel der Zeit bis zum nächsten Wechsel: steigt das Wasser gerade, und wie viele Stunden sind es bis zum nächsten höchsten oder tiefsten Stand?
    /// </summary>
    public static (bool Rising, double Hours) Turning(double totalDays, double daysPerMonth)
    {
        double moon = Phase(totalDays, daysPerMonth), turn = 2 * (totalDays - System.Math.Floor(totalDays) - moon);
        turn -= System.Math.Floor(turn); // 0 Hochwasser, 0,5 Niedrigwasser
        double left = turn < 0.5 ? 0.5 - turn : 1 - turn;
        return (turn >= 0.5, left * 12 / (1 - 1 / daysPerMonth)); // der Mond läuft hinterher, darum dauert eine Tide etwas länger als zwölf Stunden
    }

    // ---------------- Kennung an den Ecken der Netze ----------------

    /// <summary>
    /// Im Fach „Färbung“ steht an Ecken, die mit dem Meer gehen, <c>−(Code + Anteil · 63 + 64 · Mittel)</c>, das Jahresmittel auf 0 bis 1023. Ab
    /// <see cref="FilmCode"/> ist es der nasse Grund, den die Ebbe freilegt. Der Shader liest dieselben Zahlen.
    /// </summary>
    public const float Code = 200, FilmCode = 100000;

    public const int ShareSteps = 63, MeanSteps = 1023;

    public static float CodeOf(double share, double mean, bool film = false)
    {
        double m = (mean - ColumnClimate.MinTemperature) / (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature);
        return -((film ? FilmCode : Code) + (float)System.Math.Round(System.Math.Clamp(share, 0, 1) * ShareSteps)
            + (ShareSteps + 1) * (float)System.Math.Round(System.Math.Clamp(m, 0, 1) * MeanSteps));
    }
}

/// <summary>
/// Wie stark die Gezeiten in einem Chunk wirken, an neun Punkten im Abstand von <see cref="Step"/> Blöcken, und wie warm es an seinen vier Ecken im
/// Jahresmittel ist; dazwischen gleitend, an der Grenze zweier Chunks auf beiden Seiten gleich. Steht hinter dem Klima der Säulen (<see cref="ColumnClimate"/>).
/// </summary>
public readonly struct TideCorners
{
    /// <summary>Abstand der Punkte, Punkte je Seite und Bytes im Ganzen: erst die Anteile, dann die Jahresmittel, Zeile für Zeile nach z.</summary>
    public const int Step = WorldConstants.ChunkSize / 2, Side = 3, Size = Side * Side + 4;

    public static readonly TideCorners None = default;

    private readonly byte[]? _data;
    private readonly int _at;

    public TideCorners(byte[] data, int at = 0) => (_data, _at) = (data, at);

    /// <summary>Überall 0: Hier bewegt sich nichts.</summary>
    public bool Still => _data is null || _data.AsSpan(_at, Side * Side).IndexOfAnyExcept((byte)0) < 0;

    public void WriteTo(Span<byte> to)
    {
        if (_data is null) to[..Size].Clear(); else _data.AsSpan(_at, Size).CopyTo(to);
    }

    public static TideCorners In(byte[]? climate) => climate is { Length: ColumnClimate.Size } ? new(climate, ColumnClimate.Size - Size) : None;

    /// <summary>Anteil 0 bis 1 und Jahresmittel in °C an einer Stelle im Chunk, 0 bis <see cref="WorldConstants.ChunkSize"/>.</summary>
    public (double Share, double Mean) At(double x, double z)
    {
        if (_data is null) return (0, 0);
        int cx = System.Math.Clamp((int)(x / Step), 0, Side - 2), cz = System.Math.Clamp((int)(z / Step), 0, Side - 2);
        double share = Blend(_at + cz * Side + cx, Side, x / Step - cx, z / Step - cz) / 255;
        double mean = Blend(_at + Side * Side, 2, x / WorldConstants.ChunkSize, z / WorldConstants.ChunkSize) / 255;
        return (share, ColumnClimate.MinTemperature + mean * (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature));
    }

    private double Blend(int at, int row, double tx, double tz)
    {
        double north = _data![at] + (_data[at + 1] - _data[at]) * tx, south = _data[at + row] + (_data[at + row + 1] - _data[at + row]) * tx;
        return north * (1 - tz) + south * tz;
    }
}
