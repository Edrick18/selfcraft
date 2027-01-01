namespace Selfcraft.Core.Entities;

/// <summary>
/// Stürze der Tiere und Monster: ab derselben Höhe wie beim Spieler, gemildert je Art. Kletterer und leichte Vögel stecken mehr weg (Anteile aus
/// Vintage Story nachgelesen); Klüftling und Huscher leben am Fels und nehmen nie Schaden.
/// </summary>
public static class Falls
{
    /// <summary>Ab dieser Fallhöhe tut es weh, und so viel Leben kostet jeder Block darüber: dieselben Werte wie beim Spieler.</summary>
    public const double Safe = Server.Vitals.SafeFallDistance, PerBlock = Server.Vitals.FallDamagePerBlock;

    /// <summary>
    /// Ruhige Tiere gehen nur so tief hinunter, wie sie auch wieder hinaufkommen; wem der Verfolger auf den Fersen ist (<see cref="Heels"/>), der springt so
    /// tief, Kletterer noch tiefer (Blöcke).
    /// </summary>
    public const int CalmDrop = 1, HurriedDrop = 5, ClimberDrop = 8;

    /// <summary>So nah (Blöcke) muss der Verfolger dafür sein.</summary>
    public const double Heels = 6;

    /// <summary>So viele Spieltage sitzt ein wildes Tier höchstens auf einem Absatz fest, dann springt es (<see cref="Painless"/>).</summary>
    public const double PatienceDays = 0.5;

    /// <summary>Welcher Teil des Schadens ankommt.</summary>
    public static double Factor(EntityKind kind, byte breed = 0) => kind switch
    {
        EntityKind.Goat => 0.4,
        EntityKind.Deer when breed == Breeds.Moose => 0.65,
        EntityKind.Sheep or EntityKind.Deer or EntityKind.Wapiti => 0.5,
        EntityKind.Chicken => 0.75, // flattert
        EntityKind.Dog => 0.7,
        EntityKind.Cat => 0.25, // sie landet auf den Pfoten
        EntityKind.Crawler or EntityKind.Scurrier or EntityKind.Mouse => 0,
        _ when WaterCreatures.Is(kind) => 0, // sie schwimmen, hüpfen oder fliegen
        _ => 1,
    };

    /// <summary>Schaden nach einem Fall über so viele Blöcke.</summary>
    public static float Damage(EntityKind kind, double distance, byte breed = 0) => distance <= Safe ? 0 : (float)((distance - Safe) * PerBlock * Factor(kind, breed));

    /// <summary>
    /// So tief springt es höchstens, wenn ihm der Verfolger auf den Fersen ist. In den Tod springt keines: Mehr als die Hälfte des Lebens, das es noch hat,
    /// setzt es nie aufs Spiel.
    /// </summary>
    public static int MaxDrop(EntityKind kind, double health, byte breed = 0)
    {
        int drop = kind is EntityKind.Goat or EntityKind.Sheep ? ClimberDrop : HurriedDrop;
        while (drop > Safe && Damage(kind, drop + Hop, breed) > health / 2) drop--;
        return drop;
    }

    /// <summary>So viel höher als die Kante beginnt ein Sturz, wenn es gerade springt.</summary>
    private const double Hop = 0.5;

    /// <summary>So tief fällt niemand, ohne dass es weh tut; am steilen Hang rennt es nur so schnell, dass es dabei bleibt.</summary>
    public const int Painless = (int)Safe;
}
