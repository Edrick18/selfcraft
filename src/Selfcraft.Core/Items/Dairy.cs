namespace Selfcraft.Core.Items;

/// <summary>
/// Milchprodukte (Koch-Plan, Schritt 1): wie in Vintage Story werden 25 Liter Milch mit einem Stück Eingelegtem im Fass zu Quark, genug für einen Laib;
/// Quark, in Leinen mit Salz ausgewrungen, wird zu frischem Käse, der nur im Keller reift.
/// </summary>
public static class Dairy
{
    /// <summary>So lange wringt man das Tuch mit dem Quark aus, in Sekunden.</summary>
    public const double WringSeconds = 4;

    /// <summary>Eine Charge (Vintage Story: curdledmilk.json, 25 l und ein Stück Eingelegtes): so viel Milch gibt so viele Quark, gerade ein Laib.</summary>
    public const int CurdLiters = 25, QuarkPerBatch = 4;

    /// <summary>Womit die Milch dicklegt (Vintage Story: eingelegtes Gemüse).</summary>
    public static bool IsStarter(ushort id) => id is ItemIds.PickledVegetables or ItemIds.Sauerkraut;

    /// <summary>Warum aus der Milch im Fass kein Quark wird; leer: sie dickt gerade.</summary>
    public static string CurdLack(int liters, ItemStack input) =>
        liters < CurdLiters ? $"Für Quark braucht es {CurdLiters} l Milch." : !IsStarter(input.Id) ? "Für Quark ein Stück Eingelegtes ins Fass legen." : "";

    /// <summary>So viele Spielstunden muss Milch mit dem Eingelegten im Fass stehen (Vintage Story 72).</summary>
    public const double CurdHours = 72;

    /// <summary>„Quark in 5 Spielstunden.“, am Fass und in seinem Fenster.</summary>
    public static string CurdText(double progress) => $"{(1 - progress) * CurdHours:0}" is var hours && hours == "1" ? "Quark in 1 Spielstunde." : $"Quark in {hours} Spielstunden.";

    /// <summary>So viele Spielminuten muss frischer Käse im Keller liegen (14 Tage wie in Vintage Story).</summary>
    public const int RipenMinutes = 14 * 24 * 60;

    public const float MilkSatiety = 150, QuarkSatiety = 150, CheeseSatiety = 240, CheesePotSatiety = 360;

    /// <summary>Wie reif ein frischer Käse ist (0 bis 1); die Reifeminuten stehen in <see cref="ItemStack.Data"/>.</summary>
    public static double Ripeness(ItemStack s) => System.Math.Clamp(s.Data / (double)RipenMinutes, 0, 1);
}
