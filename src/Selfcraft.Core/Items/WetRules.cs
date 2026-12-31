namespace Selfcraft.Core.Items;

/// <summary>
/// Nässe wie in Vintage Story: Regen unter freiem Himmel macht nass, Schwimmen sofort ganz. Getrocknet wird die ganze Zeit, auch im Regen: ganz nass in etwa
/// einer Spielstunde, am Feuer doppelt so schnell; Schnee (nässt zwanzigmal weniger) und Niesel machen darum nie nass. Wer nass ist, friert: bis zu
/// 13,5 °C. Hüte, Umhänge und Ponchos halten den Regen ab.
/// </summary>
public static class WetRules
{
    /// <summary>So viel nasser je Sekunde bei stärkstem Regen; bei Schnee mal <see cref="SnowFactor"/>.</summary>
    public const double RainPerSecond = 0.06, SnowFactor = 0.05;

    /// <summary>Von ganz nass bis trocken (Spielstunden); in Wolle dauert es länger (<see cref="Content.Wool.WoolClothes.DryFactor"/>).</summary>
    public const double DryHours = 1;

    /// <summary>Bis hierher spürt man nichts; darüber je ganzem Anteil so viele Grad kälter.</summary>
    public const double Damp = 0.1, ChillDegrees = 15;

    public static double Chill(double wetness) => System.Math.Max(0, wetness - Damp) * ChillDegrees;

    /// <summary>
    /// Anteil des Regens, den dieses Kleidungsstück abhält, wie in Vintage Story (rainProtectionPerc): Hüte 85 bis 90 %, sonstige
    /// Kopfbedeckung 50 %, Poncho 90 %, Umhänge 80 %. Der Grasumhang (dort gibt es ihn nicht) zur Hälfte.
    /// </summary>
    public static double RainProtection(ushort item) => item switch
    {
        ItemIds.StrawHat or ItemIds.BeeHat or Content.Forage.ForageIds.Conehat => 0.85,
        Content.Forage.ForageIds.LargeConehat or ItemIds.Poncho => 0.9,
        ItemIds.LinenCape or ItemIds.FurWrap => 0.8,
        ItemIds.FurHat or ItemIds.LinenHood or ItemIds.GrassCape => 0.5,
        _ => Content.Wardrobe.Rain(item),
    };

    /// <summary>Wie im Charakterfenster.</summary>
    public static string Word(double wetness) => wetness > 0.7 ? "durchnässt" : wetness > 0.4 ? "nass" : wetness > Damp ? "etwas nass" : "trocken";
}
