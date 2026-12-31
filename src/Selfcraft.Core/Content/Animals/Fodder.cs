using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Gewicht zahmer und eingesperrter Tiere. Gefressenes hält eine Woche vor (Vintage Story): So lange nimmt das Tier in der Wärme rasch zu und hält sein
/// Gewicht in der Kälte. Danach zehrt die Kälte. Vintage Story kennt im Winter nur die geringere Ausbeute an Fleisch; wie schnell ein Tier abmagert, ist
/// von uns gesetzt.
/// </summary>
public static class Fodder
{
    /// <summary>So viele Spielstunden hält eine Portion vor, und nach so vielen frisst auch ein sattes Tier wieder, wenn es friert oder nicht fett ist.</summary>
    public const double FedHours = 7 * 24, HungryHours = FedHours / 2;

    /// <summary>Unter dieser Lufttemperatur zehrt der Winter (es wächst kein Gras mehr), unter der zweiten setzt ein ungefüttertes Tier nichts mehr an (°C).</summary>
    public const double Cold = 5, Mild = 10;

    /// <summary>Zunahme des Ernährungszustands je Spielstunde: gefüttert in der Wärme, gefüttert in der Kälte, von allein in der Wärme.</summary>
    public const double FedGain = 0.102, FedColdGain = 0.01, IdleGain = 0.002;

    /// <summary>So viel verliert ein ungefüttertes Tier je Monat bei etwa zehn Grad Frost: Im gemäßigten Land wird aus einem fetten Tier in etwa drei Monaten ein mageres.</summary>
    public const double LossPerMonth = 0.3;

    /// <summary>In so langen Schritten (Spielstunden) wird nachgerechnet, was war, solange niemand da war, und höchstens ein Jahr zurück.</summary>
    public const double StepHours = 6;

    /// <summary>So oft wiegt der Server ein Tier (Spielstunden).</summary>
    public const double WeighEvery = 0.25;

    /// <summary>Änderung des Ernährungszustands je Spielstunde. <paramref name="kept"/>: zahm oder eingesperrt; freies Wild sucht sich sein Futter selbst.</summary>
    public static double PerHour(double temperature, bool fed, bool kept, bool harshWinters, int daysPerMonth)
    {
        fed &= kept;
        if (!harshWinters) return fed ? FedGain : IdleGain;
        if (fed) return temperature < Cold ? FedColdGain : FedGain;
        if (temperature >= Mild) return IdleGain;
        return temperature >= Cold || !kept ? 0 : -LossPerMonth / (daysPerMonth * 24) * Chill(temperature);
    }

    /// <summary>Wie stark die Kälte zehrt: über null 0,6-fach, bei zehn Grad Frost einfach, ab zwanzig 1,4-fach.</summary>
    public static double Chill(double temperature) => System.Math.Clamp(0.6 - 0.04 * temperature, 0.6, 1.4);

    /// <summary>Ab hier (<see cref="Remains.NutritionClass"/> 2, gut genährt) setzt ein Weibchen Junge an, und eine Henne brütet.</summary>
    public static bool Breeds(double nutrition) => Remains.NutritionClass(nutrition) >= 2;

    /// <summary>Liter je Melken: gut genährt der ganze Eimer, mager der halbe, abgemagert nichts.</summary>
    public static double MilkLiters(double nutrition) => Remains.NutritionClass(nutrition) switch { 0 => 0, 1 => Livestock.MilkLiters / 2, _ => Livestock.MilkLiters };

    /// <summary>Pause einer Henne nach dem Legen als Vielfaches der üblichen: mager 6; abgemagert legt sie gar nicht (null).</summary>
    public static double? LayRest(double nutrition) => Remains.NutritionClass(nutrition) switch { 0 => null, 1 => 6, _ => 1 };
}

/// <summary>Wild in harten Wintern: Es ist seltener und mager, im Herbst dagegen fett. Vintage Story nennt beides, aber keine Zahlen.</summary>
public static class WildWinter
{
    /// <summary>Nur wo das Tagesmittel unter diesem Wert liegt (°C), wird das Wild selten und mager; in warmen Ländern gibt es keinen Winter.</summary>
    public const double WinterBelow = 5;

    /// <summary>Anteil des Wilds, das dann unterwegs ist: Dezember bis Februar die Hälfte, im November und März drei Viertel.</summary>
    public static double Share(int month, double dayMean, bool harshWinters) => !harshWinters || dayMean >= WinterBelow ? 1 : month switch { 11 or 0 or 1 => 0.5, 10 or 2 => 0.75, _ => 1 };

    /// <summary>So viele Plätze bleiben von <paramref name="places"/>, mindestens einer.</summary>
    public static int Places(int places, double share) => places <= 0 ? places : System.Math.Max(1, (int)System.Math.Round(places * share, System.MidpointRounding.AwayFromZero));

    /// <summary>
    /// Gewicht (0,5 bis 1) eines wilden Tiers, das jetzt erscheint. Gewöhnlich <see cref="Remains.SpawnWeightMin"/> bis <see cref="Remains.SpawnWeightMax"/>
    /// (Vintage Story); im Herbst angefressen, im Winter ausgezehrt, im März noch nicht erholt.
    /// </summary>
    public static (double Min, double Max) Weight(int month, double dayMean, bool harshWinters) => !harshWinters ? (Remains.SpawnWeightMin, Remains.SpawnWeightMax) : month switch
    {
        8 or 9 or 10 => (0.88, 1),
        11 or 0 or 1 when dayMean < WinterBelow => (0.58, 0.72),
        2 when dayMean < WinterBelow => (0.62, 0.78),
        _ => (Remains.SpawnWeightMin, Remains.SpawnWeightMax),
    };
}
