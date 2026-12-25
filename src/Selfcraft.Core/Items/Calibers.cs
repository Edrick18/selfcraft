namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // ---------------- Gruppe Fernwaffen: Munition 3800–3839 (ModernGroup.GunAmmo); große Kugel, Schrot und große Papierpatrone liegen in 3560–3599 ----------------

    public const ushort SmallBall = GunAmmoFrom, SmallCartridge = GunAmmoFrom + 1;

    // Ab der Industrie je Kaliber drei hintereinander: leere Hülse, gewöhnliche Patrone, harte Patrone (Flinte: Hülse, Schrot, Kugel)
    public const ushort RevolverCase = GunAmmoFrom + 2, RevolverRound = GunAmmoFrom + 3, RevolverHard = GunAmmoFrom + 4;
    public const ushort HeavyCase = GunAmmoFrom + 5, HeavyRound = GunAmmoFrom + 6, HeavyHard = GunAmmoFrom + 7;
    public const ushort LeverCase = GunAmmoFrom + 8, LeverRound = GunAmmoFrom + 9, LeverHard = GunAmmoFrom + 10;
    public const ushort ShellCase = GunAmmoFrom + 11, ShotShell = GunAmmoFrom + 12, SlugShell = GunAmmoFrom + 13;
    public const ushort PistolCase = GunAmmoFrom + 14, PistolRound = GunAmmoFrom + 15, PistolHard = GunAmmoFrom + 16;
    public const ushort RifleCase = GunAmmoFrom + 17, RifleRound = GunAmmoFrom + 18, RifleHard = GunAmmoFrom + 19;
    public const ushort ShortCase = GunAmmoFrom + 20, ShortRound = GunAmmoFrom + 21, ShortHard = GunAmmoFrom + 22;
    // ab 3823 frei
}

/// <summary>Was in eine Waffe passt. Jede Waffe nimmt nur ihre Kaliber (<see cref="Gun.Calibers"/>). Neue nur hinten anfügen.</summary>
public enum Caliber : byte
{
    SmallBall, // Pistole
    LargeBall, // Handrohr, Luntenbüchse, Muskete, Büchse
    LooseShot, // Donnerbüchse, Muskete
    Revolver,
    HeavyRevolver,
    Lever,     // Büchsenpatrone der Unterhebelbüchse
    Shell,     // alle Flinten
    Pistol,    // Selbstladepistole, Maschinenpistole, moderne Pistole
    Rifle,     // Repetierbüchse, Selbstladebüchse, Präzisionsgewehr
    ShortRifle, // Sturmgewehr
}

/// <summary>
/// Eine Sorte Munition mit den Werten ihres Geschosses, ohne die Faktoren der Waffe (<see cref="GunStats.Shot"/>): Tempo und Fall in Blöcken je Sekunde
/// (je Sekunde²), <paramref name="Pierce"/> wie bei den Pfeilen (<see cref="Hunting.ShotInfo"/>). Alle Zahlen sind vorläufig (Entwurf von Claude).
/// </summary>
public sealed record Ammo(ushort Item, string Key, string Name, Caliber Caliber, Epoch Epoch, float Damage, double Speed, double Gravity, float Pierce)
{
    /// <summary>So viele fliegen aus einer Ladung, und so weit (Grad) streuen sie zusätzlich zur Waffe.</summary>
    public int Pellets { get; init; } = 1;
    public double Scatter { get; init; }

    /// <summary>Als was es im Lauf steckt, wenn es dort anders heißt: Aus der Papierpatrone kommt die Kugel.</summary>
    public ushort Holds { get; init; }

    /// <summary>Papierpatrone: Pulver und Kugel in einem Schritt.</summary>
    public bool Paper => Holds != 0;

    public ushort Loaded => Holds != 0 ? Holds : Item;

    /// <summary>Die leere Hülse, die nach dem Schuss übrig bleibt, 0 bei Kugeln und Papierpatronen.</summary>
    public ushort Case { get; init; }

    /// <summary>Harter Kern: weniger Schaden, dafür geht sie durch Rüstung.</summary>
    public bool Hard { get; init; }
}

/// <summary>
/// Munition je Kaliber. Die Reihenfolge ist gespeichert: Eine geladene Waffe merkt sich den Platz ihrer Munition unter allen, die in sie passen
/// (<see cref="GunState"/>). Darum nur hinten anfügen und keiner Waffe nachträglich ein früheres Kaliber geben.
/// </summary>
public static class Calibers
{
    public static readonly IReadOnlyList<Ammo> All =
    [
        new(ItemIds.LeadBall, "lead_ball", "Große Bleikugel", Caliber.LargeBall, Epoch.Iron, 10, 90, 10, 0.5f),
        new(ItemIds.PaperCartridge, "paper_cartridge", "Große Papierpatrone", Caliber.LargeBall, Epoch.Mechanics, 10, 90, 10, 0.5f) { Holds = ItemIds.LeadBall },
        new(ItemIds.LeadShot, "lead_shot", "Loser Schrot", Caliber.LooseShot, Epoch.Mechanics, 1.6f, 72, 14, 0.15f) { Pellets = 8, Scatter = 4 },
        new(ItemIds.SmallBall, "small_ball", "Kleine Bleikugel", Caliber.SmallBall, Epoch.Mechanics, 7, 90, 10, 0.4f),
        new(ItemIds.SmallCartridge, "small_cartridge", "Kleine Papierpatrone", Caliber.SmallBall, Epoch.Mechanics, 7, 90, 10, 0.4f) { Holds = ItemIds.SmallBall },
        // Industrie
        .. Pair(Caliber.Revolver, ItemIds.RevolverCase, "revolver", "Revolverpatrone", "Harte Revolverpatrone", Epoch.Industry, 13, 130, 9, 0.35f),
        .. Pair(Caliber.HeavyRevolver, ItemIds.HeavyCase, "heavy_revolver", "Schwere Revolverpatrone", "Harte schwere Revolverpatrone", Epoch.Industry, 23, 135, 9, 0.45f),
        .. Pair(Caliber.Lever, ItemIds.LeverCase, "lever", "Büchsenpatrone", "Harte Büchsenpatrone", Epoch.Industry, 20, 160, 9, 0.45f),
        new(ItemIds.ShotShell, "shot_shell", "Flintenpatrone mit Schrot", Caliber.Shell, Epoch.Industry, 3.2f, 110, 13, 0.15f) { Pellets = 10, Scatter = 3.4, Case = ItemIds.ShellCase },
        new(ItemIds.SlugShell, "slug_shell", "Flintenpatrone mit Kugel", Caliber.Shell, Epoch.Industry, 26, 115, 11, 0.4f) { Case = ItemIds.ShellCase },
        // Strom und Moderne
        .. Pair(Caliber.Pistol, ItemIds.PistolCase, "pistol", "Pistolenpatrone", "Harte Pistolenpatrone", Epoch.Electric, 11, 150, 9, 0.35f),
        .. Pair(Caliber.Rifle, ItemIds.RifleCase, "rifle", "Gewehrpatrone", "Harte Gewehrpatrone", Epoch.Electric, 34, 230, 8, 0.55f),
        .. Pair(Caliber.ShortRifle, ItemIds.ShortCase, "short_rifle", "Kurze Gewehrpatrone", "Harte kurze Gewehrpatrone", Epoch.Modern, 14, 200, 8, 0.5f),
    ];

    /// <summary>Um so viel schwächer schlägt eine harte Patrone, und so viel mehr von einer Rüstung übergeht sie.</summary>
    public const float HardDamage = 0.78f, HardPierce = 0.38f, MaxPierce = 0.9f; // ein Zehntel hält jede Rüstung noch

    /// <summary>Die gewöhnliche und die harte Patrone eines Kalibers; ihre Kennungen folgen der leeren Hülse.</summary>
    private static Ammo[] Pair(Caliber c, ushort brass, string key, string name, string hard, Epoch epoch, float damage, double speed, double gravity, float pierce) =>
    [
        new((ushort)(brass + 1), key + "_round", name, c, epoch, damage, speed, gravity, pierce) { Case = brass },
        new((ushort)(brass + 2), key + "_hard_round", hard, c, epoch, damage * HardDamage, speed, gravity, System.Math.Min(pierce + HardPierce, MaxPierce)) { Case = brass, Hard = true },
    ];

    /// <summary>Alle leeren Hülsen, je Kaliber eine.</summary>
    public static readonly (ushort Item, string Key, string Name, Caliber Caliber)[] Cases =
    [
        (ItemIds.RevolverCase, "revolver_case", "Revolverhülse", Caliber.Revolver), (ItemIds.HeavyCase, "heavy_revolver_case", "Schwere Revolverhülse", Caliber.HeavyRevolver),
        (ItemIds.LeverCase, "lever_case", "Büchsenhülse", Caliber.Lever), (ItemIds.ShellCase, "shell_case", "Flintenhülse", Caliber.Shell),
        (ItemIds.PistolCase, "pistol_case", "Pistolenhülse", Caliber.Pistol), (ItemIds.RifleCase, "rifle_case", "Gewehrhülse", Caliber.Rifle),
        (ItemIds.ShortCase, "short_rifle_case", "Kurze Gewehrhülse", Caliber.ShortRifle),
    ];

    /// <summary>Die leere Hülse dieses Kalibers, 0 ohne.</summary>
    public static ushort CaseOf(Caliber c) => System.Array.Find(Cases, x => x.Caliber == c).Item;

    /// <summary>Zu welchem Kaliber diese leere Hülse gehört, null für alles andere.</summary>
    public static Caliber? OfCase(ushort item) => System.Array.Find(Cases, x => x.Item == item) is { Item: not 0 } c ? c.Caliber : null;

    private static readonly Dictionary<ushort, Ammo> ByItem = All.ToDictionary(a => a.Item);

    public static Ammo? Of(ushort item) => ByItem.GetValueOrDefault(item);

    public static string Name(Caliber c) => c switch
    {
        Caliber.SmallBall => "kleine Bleikugeln",
        Caliber.LargeBall => "große Bleikugeln",
        Caliber.LooseShot => "loser Schrot",
        Caliber.Revolver => "Revolverpatronen",
        Caliber.HeavyRevolver => "schwere Revolverpatronen",
        Caliber.Lever => "Büchsenpatronen",
        Caliber.Shell => "Flintenpatronen",
        Caliber.Pistol => "Pistolenpatronen",
        Caliber.Rifle => "Gewehrpatronen",
        Caliber.ShortRifle => "kurze Gewehrpatronen",
        _ => c.ToString(),
    };

    /// <summary>„große Bleikugeln oder loser Schrot“.</summary>
    public static string Names(IEnumerable<Caliber> calibers) => string.Join(" oder ", calibers.Select(Name));

    /// <summary>Alles, was in diese Waffe passt, in fester Reihenfolge.</summary>
    public static Ammo[] For(IReadOnlyList<Caliber> calibers) => [.. All.Where(a => calibers.Contains(a.Caliber))];
}
