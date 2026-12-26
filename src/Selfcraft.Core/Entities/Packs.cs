namespace Selfcraft.Core.Entities;

/// <summary>
/// Wann neue Raubtiere kommen. Sie haben eigene Plätze (<see cref="Hunger.MostHunters"/>), also darf auch eine volle Weide sie nicht fernhalten; dafür
/// lassen sie sich Zeit. Zahlen vorläufig, von Claude; dass Räuber und Weidetiere getrennte Grenzen haben, ist wie in Vintage Story.
/// </summary>
public static class Packs
{
    /// <summary>
    /// So viele Spieltage bleibt es ruhig, wenn das letzte Raubtier fort ist oder eine Welt neu beginnt, und so lange dauert es danach im Mittel noch.
    /// </summary>
    public const double QuietDays = 0.5, MeanDays = 2;

    /// <summary>
    /// Zieht jetzt ein Rudel oder ein Bär zu? <paramref name="gone"/>: seit so vielen Tagen ist kein Raubtier mehr da, <paramref name="passed"/>: so viele sind
    /// seit der letzten Frage vergangen (eine verschlafene Nacht zählt mit). Stehen <paramref name="together"/> Spieler beieinander, fragt jeder für sich.
    /// </summary>
    public static bool Arrives(double gone, double passed, int together, double roll) =>
        gone > QuietDays && roll < 1 - System.Math.Exp(-System.Math.Min(passed, gone - QuietDays) / (MeanDays * System.Math.Max(1, together)));

    /// <summary>
    /// So weit weg von jedem Spieler taucht jedes von ihnen auf (Blöcke): immer weiter, als es einen Menschen bemerkt, damit man es kommen sieht, statt dass
    /// es erscheint und sofort angreift.
    /// </summary>
    public static double LeastDistance(EntityKind kind, byte breed, double air) =>
        System.Math.Max(kind == EntityKind.Bear ? 30 : 24, Temper.FarthestNotice(kind, breed, air) + Ahead);
    public const double Ahead = 8;

    /// <summary>So hell (Blocklicht) darf es dort von Lampen und Feuern höchstens sein.</summary>
    public const int MostLight = 7;
}
