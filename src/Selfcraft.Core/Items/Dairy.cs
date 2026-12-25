namespace Selfcraft.Core.Items;

/// <summary>
/// Milchprodukte (Koch-Plan, Schritt 1): Milch, die im Fass steht, wird zu Quark; Quark in Leinen wird zu Käse, der nur im Keller
/// reift. Werte vorläufig.
/// </summary>
public static class Dairy
{
    public const int LitersPerQuark = 2;

    /// <summary>So viele Spielstunden muss Milch im Fass stehen.</summary>
    public const double CurdHours = 24;

    /// <summary>So viele Spielminuten muss Käse im Tuch im Keller liegen (4 Tage).</summary>
    public const int RipenMinutes = 4 * 24 * 60;

    public const float MilkSatiety = 150, QuarkSatiety = 150, CheeseSatiety = 220;

    /// <summary>Wie reif ein Käse im Tuch ist (0 bis 1); die Reifeminuten stehen in <see cref="ItemStack.Data"/>.</summary>
    public static double Ripeness(ItemStack s) => System.Math.Clamp(s.Data / (double)RipenMinutes, 0, 1);
}
