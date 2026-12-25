namespace Selfcraft.Core.Items;

/// <summary>
/// Was sich an einer Waffe mit Patronen nach dem Schuss bewegt, als reine Rechnung. Der Server wirft danach die Hülse aus, das Spiel zeichnet danach; so
/// fliegt sie genau dann, wenn der Verschluss offen steht. Alles vorläufig (Claude).
/// </summary>
public static class GunMotion
{
    /// <summary>Hebel, Kammerstängel und Vorderschaft: Anteil der Pause zwischen zwei Schüssen, bei dem sie losgehen, offen stehen und wieder zu sind.</summary>
    public const double StartShare = 0.14, EjectShare = 0.36, CloseShare = 0.46, ShutShare = 0.76;

    /// <summary>So lange (Sekunden) braucht ein Selbstlader für das Vor und Zurück, höchstens aber seine Pause; und die Trommel für eine Kammer.</summary>
    public const double SelfSeconds = 0.11, TurnSeconds = 0.17;

    /// <summary>Wie weit der Verschluss offen steht (0 bis 1) und wie weit die Trommel zur nächsten Kammer gedreht ist (0 bis 1), so lange nach dem Schuss.</summary>
    public static (double Open, double Turn) AfterShot(Gun gun, double age)
    {
        if (age < 0) return (0, 0);
        switch (gun.Action)
        {
            case GunAction.Cylinder: return (0, age < TurnSeconds ? age / TurnSeconds : 0);
            case GunAction.Self:
                double t = age / System.Math.Min(SelfSeconds, gun.Cooldown);
                return (t >= 1 ? 0 : t < 0.35 ? t / 0.35 : 1 - (t - 0.35) / 0.65, 0);
            case GunAction.Lever or GunAction.Bolt or GunAction.Pump:
                double share = age / gun.Cooldown;
                return (share < StartShare || share >= ShutShare ? 0 : share < EjectShare ? (share - StartShare) / (EjectShare - StartShare)
                    : share <= CloseShare ? 1 : 1 - (share - CloseShare) / (ShutShare - CloseShare), 0);
            default: return (0, 0);
        }
    }

    /// <summary>Steht die Waffe bei diesem Ladeschritt offen? Trommel und Läufe die ganze Zeit, ein Verschluss, solange lose Patronen hineinkommen.</summary>
    public static bool StandsOpen(Gun gun, LoadStep step) => gun.Load switch
    {
        LoadKind.Cylinder or LoadKind.Breech => step is LoadStep.Open or LoadStep.Round,
        LoadKind.Single => step == LoadStep.Round && gun.Action == GunAction.Bolt,
        LoadKind.Magazine => step == LoadStep.Round,
        _ => false,
    };
}
