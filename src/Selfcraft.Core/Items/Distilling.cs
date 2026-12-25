namespace Selfcraft.Core.Items;

/// <summary>
/// Getränke, Teil 4: die Destille auf der Feuerstelle. Vintage Story brennt in Kessel und Kühler über dem Feuer: 20 Sekunden je Liter,
/// Obst und Brotfruchtbier 10 zu 1 (dort „Wodka“), Getreide 20 zu 1, ohne Kühlwasser geht die Hälfte verloren. Hier Bier 10 zu 1.
/// </summary>
public static class Distilling
{
    /// <summary>Plätze: Bier im Kessel, Wasser im Kühlfass, Wodka in der Vorlage.</summary>
    public const int KettleSlot = 0, CoolSlot = 1, SpiritSlot = 2, Slots = 3;

    public const int KettleLiters = 30, CoolLiters = 10, SpiritLiters = 10;

    /// <summary>Sekunden, bis ein Liter aus dem Kessel durchgelaufen ist.</summary>
    public const double SecondsPerLiter = 20;

    /// <summary>So viele Liter Bier geben mit Kühlwasser einen Liter Wodka; je Liter Wodka verbraucht das Kühlfass einen Liter Wasser.</summary>
    public const int BeerPerSpirit = 10;

    /// <summary>Was ein Liter aus dem Kessel zum nächsten Liter Wodka beiträgt: mit Kühlwasser 1, ohne nur die Hälfte.</summary>
    public static double Share(bool cooled) => cooled ? 1 : 0.5;

    /// <summary>Wie viele Liter noch durch den Kessel müssen, bis der nächste Liter Wodka da ist.</summary>
    public static int LitersToNext(double progress, bool cooled) => (int)System.Math.Ceiling((BeerPerSpirit - progress) / Share(cooled) - 1e-9);
}
