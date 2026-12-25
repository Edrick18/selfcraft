namespace Selfcraft.Core.Entities;

/// <summary>
/// Monster sind Wesen der Dunkelheit: Sie erscheinen nur im Dunkeln, betreten kein Licht und lassen von jedem ab, der im Licht steht. Alle
/// Regeln dazu messen an derselben Grenze, damit man sich auf seine Fackeln verlassen kann. Nur wer sie angreift, kann das nicht: Ein
/// getroffenes Monster folgt seinem Angreifer eine Weile auch ins Licht und verbrennt dabei langsam.
/// </summary>
public static class Darkness
{
    /// <summary>Bis zu diesem Licht (von 15) ist es für Monster dunkel genug.</summary>
    public const int MaxLight = 7;

    /// <summary>Licht an einer Stelle: Himmel mal Tageshelligkeit (0 bis 1) oder Lampen und Feuer, was heller ist.</summary>
    public static double Light(double sky, double daylight, double block) => System.Math.Max(sky * daylight, block);

    /// <summary>Licht einer Fackel oder Lampe in der Hand in <paramref name="distance"/> Blöcken Abstand; es nimmt ab wie das einer hingestellten.</summary>
    public static double HandLight(int level, double distance) => level <= 0 ? 0 : System.Math.Max(0, level - distance);

    public static bool Is(double light) => light <= MaxLight;

    /// <summary>Wie sehr das Licht ein Monster quält: 0 im Dunkeln, ab drei Stufen über der Grenze ganz (1).</summary>
    public static float Pain(double light) => (float)System.Math.Clamp((light - MaxLight) / 3, 0, 1);

    /// <summary>So lange (Sekunden) geht ein getroffenes Monster trotz des Lichts auf seinen Angreifer los; jeder Treffer zählt neu.</summary>
    public const double FurySeconds = 20;

    /// <summary>So viel seines ganzen Lebens kostet es ein wütendes Monster je Sekunde, in vollem Licht (<see cref="Pain"/> 1) zu stehen.</summary>
    public const double BurnPerSecond = 0.02;
}
