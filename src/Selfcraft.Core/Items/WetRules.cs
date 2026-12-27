namespace Selfcraft.Core.Items;

/// <summary>
/// Nässe wie in Vintage Story: Regen unter freiem Himmel macht nass, Schwimmen sofort ganz. Getrocknet wird die ganze Zeit, auch im Regen: ganz nass in etwa
/// einer Spielstunde, am Feuer doppelt so schnell; Schnee (nässt zwanzigmal weniger) und Niesel machen darum nie nass. Wer nass ist, friert: bis zu
/// 13,5 °C. Manche Hüte halten den Regen ab.
/// </summary>
public static class WetRules
{
    /// <summary>So viel nasser je Sekunde bei stärkstem Regen; bei Schnee mal <see cref="SnowFactor"/>.</summary>
    public const double RainPerSecond = 0.06, SnowFactor = 0.05;

    /// <summary>Von ganz nass bis trocken (Spielstunden).</summary>
    public const double DryHours = 1;

    /// <summary>Bis hierher spürt man nichts; darüber je ganzem Anteil so viele Grad kälter.</summary>
    public const double Damp = 0.1, ChillDegrees = 15;

    public static double Chill(double wetness) => System.Math.Max(0, wetness - Damp) * ChillDegrees;

    /// <summary>Anteil des Regens, den diese Kopfbedeckung abhält.</summary>
    public static double HatProtection(ushort item) =>
        item == ItemIds.StrawHat || item == ItemIds.BeeHat || item == Content.Forage.ForageIds.Conehat ? 0.85
        : item == Content.Forage.ForageIds.LargeConehat ? 0.9 : item == ItemIds.FurHat ? 0.5 : 0;

    /// <summary>Wie im Charakterfenster.</summary>
    public static string Word(double wetness) => wetness > 0.7 ? "durchnässt" : wetness > 0.4 ? "nass" : wetness > Damp ? "etwas nass" : "trocken";
}
