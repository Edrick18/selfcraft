using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

/// <summary>
/// Frost und Tauwetter an einem Tag des Jahres, wie Eis und Firn sie spüren: das Tagesmittel ohne Tagesgang. Hängt nur vom Datum ab, nie von
/// Wetter oder Zufall. So hat jede Säule an einem Tag genau einen Zustand, egal wann sie geladen wurde und ob jemand in der Nähe ist.
/// <paramref name="Wave"/> ist der Stand im Jahr: −1 im tiefsten Winter, 1 im Hochsommer. Alle Zahlen sind vorläufig, von Claude nach einer
/// Tabelle über Jahresmittel und Monate eingestellt.
/// </summary>
public readonly record struct SeasonFrost(double Wave, bool HarshWinters)
{
    /// <summary>
    /// So weit (Anteil des Jahres, gut zwei Wochen) hinken Eis und Schnee der Luft hinterher: Wasser und Schnee speichern Kälte und Wärme. Bei
    /// einem Jahresgang aus einer Welle wirkt das fast genau wie ein Mittel über die vergangenen vier Wochen.
    /// </summary>
    public const double Lag = 0.04;

    /// <summary>Anteil des Sommers (°C über dem Jahresmittel), um den die Schneegrenze steigt: gut zehn Blöcke im Milden, zwanzig in der Kälte.</summary>
    public const double MeltShare = 0.3;

    /// <summary>Stand im Jahr zum Anteil <paramref name="yearFraction"/>: am kältesten Mitte Januar, am wärmsten Mitte Juli.</summary>
    public static double WaveAt(double yearFraction) => -System.Math.Cos((yearFraction - 0.04) * System.Math.PI * 2);

    /// <summary>Frost am Tag <paramref name="day"/> (gezählt seit Beginn des ersten Jahres), für den ganzen Tag gleich.</summary>
    public static SeasonFrost Of(int day, int daysPerYear, bool harshWinters) =>
        new(WaveAt((day % daysPerYear + 0.5) / daysPerYear - Lag), harshWinters);

    /// <summary>Abweichung vom Jahresmittel durch die Jahreszeit in °C; milde Winter sind nur gut halb so kalt.</summary>
    public static double Offset(double mean, double wave, bool harshWinters)
    {
        double seasonal = wave * Climate.SeasonalAmplitude(mean);
        return seasonal < 0 && !harshWinters ? seasonal * 0.6 : seasonal;
    }

    /// <summary>Tagesmittel der Luft in °C am Boden der Gegend.</summary>
    public double Air(double mean) => mean + Offset(mean, Wave, HarshWinters);

    /// <summary>
    /// Ersatz für das Jahresmittel in der Regel für Eis (<see cref="TerrainGenerator.FreezesBelow"/>): Diese lässt Wasser ab
    /// <see cref="TerrainGenerator.IceFrom"/> im Jahresmittel frieren, hier soll es ab 0 °C im Tagesmittel sein.
    /// </summary>
    public double Ice(double mean, int y) => Air(mean) - Climate.HeightCooling(y) + TerrainGenerator.IceFrom;

    /// <summary>
    /// Ersatz für das Jahresmittel in der Regel für Firn (<see cref="TerrainGenerator.SnowLine"/>): im Winter das Jahresmittel selbst, dann liegt
    /// der Firn genau wie in der Welterzeugung. Im Sommer steigt er mit der Wärme, aber nur, soweit es überhaupt über 0 °C geht: im ewigen
    /// Eis taut nichts.
    /// </summary>
    public double Firn(double mean) =>
        mean + System.Math.Max(0, System.Math.Min(MeltShare * Wave * Climate.SeasonalAmplitude(mean), Air(mean)));
}
