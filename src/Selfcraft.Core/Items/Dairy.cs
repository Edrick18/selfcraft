namespace Selfcraft.Core.Items;

/// <summary>
/// Milchprodukte (Koch-Plan, Schritt 1): Milch, die im Fass steht, wird zu Quark; Quark, in Leinen ausgewrungen, wird zu frischem Käse, der nur im Keller
/// reift. Werte vorläufig.
/// </summary>
public static class Dairy
{
    /// <summary>So lange wringt man das Tuch mit dem Quark aus, in Sekunden.</summary>
    public const double WringSeconds = 4;

    public const int LitersPerQuark = 2;

    /// <summary>So viele Spielstunden muss Milch im Fass stehen (Vintage Story 72, dort mit etwas Eingelegtem; Rohmilch wird von selbst sauer).</summary>
    public const double CurdHours = 72;

    /// <summary>„Quark in 5 Spielstunden.“, am Fass und in seinem Fenster.</summary>
    public static string CurdText(double progress) => $"{(1 - progress) * CurdHours:0}" is var hours && hours == "1" ? "Quark in 1 Spielstunde." : $"Quark in {hours} Spielstunden.";

    /// <summary>So viele Spielminuten muss frischer Käse im Keller liegen (14 Tage wie in Vintage Story).</summary>
    public const int RipenMinutes = 14 * 24 * 60;

    public const float MilkSatiety = 150, QuarkSatiety = 150, CheeseSatiety = 240, CheesePotSatiety = 360;

    /// <summary>Wie reif ein frischer Käse ist (0 bis 1); die Reifeminuten stehen in <see cref="ItemStack.Data"/>.</summary>
    public static double Ripeness(ItemStack s) => System.Math.Clamp(s.Data / (double)RipenMinutes, 0, 1);
}
