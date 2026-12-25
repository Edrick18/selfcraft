namespace Selfcraft.Core.Items;

/// <summary>
/// Der Lauf eines Vorderladers: welcher Ladeschritt schon getan ist. Er steht im Gegenstand (<see cref="GunState"/>), also bleibt eine halb geladene Waffe
/// halb geladen, auch in der Truhe und im Spielstand.
/// </summary>
public static class Muzzle
{
    /// <summary>Leer, Pulver im Lauf, Kugel darauf (noch nicht festgestoßen).</summary>
    public const int Empty = 0, Powdered = 1, Balled = 2;

    private static bool Is(ItemStack gun) => GunItems.Of(gun.Id) is { Load: LoadKind.Muzzle };

    public static int Stage(ItemStack gun) => Is(gun) ? GunState.Stage(gun) : Empty;

    /// <summary>Dieselbe Waffe mit diesem Ladeschritt; <paramref name="ball"/> steckt schon darin (0 = noch keine).</summary>
    public static ItemStack WithStage(ItemStack gun, int stage, ushort ball = 0) => GunState.WithStage(gun, stage, ball);

    /// <summary>Der nächste Schritt; <paramref name="paper"/>: eine Papierpatrone statt losen Pulvers.</summary>
    public static LoadStep Next(ItemStack gun, bool paper) => Stage(gun) switch
    {
        Empty => paper ? LoadStep.Cartridge : LoadStep.Powder,
        Powdered => LoadStep.Ball,
        _ => LoadStep.Ram,
    };

    /// <summary>Was wieder herauskommt, wenn man sie entlädt: Bolzen, Patronen samt leeren Hülsen oder Kugel und Pulver.</summary>
    public static IEnumerable<ItemStack> Unloaded(ItemStack gun)
    {
        var (shot, count) = Hunting.Loaded(gun);
        int stage = Stage(gun);
        if (stage == Balled) count = 1;
        if (count > 0 && ItemRegistry.Exists(shot)) yield return new ItemStack(shot, count);
        if (Is(gun) && (stage != Empty || count > 0)) yield return new ItemStack(ItemIds.Gunpowder, 1);
        if (GunState.Spent(gun) is > 0 and var spent) yield return new ItemStack(GunItems.Of(gun.Id)!.Case, spent);
    }

    /// <summary>„Pulver im Lauf“ in der Beschreibung einer halb geladenen Waffe, sonst leer.</summary>
    public static string StageText(ItemStack gun) => Stage(gun) switch
    {
        Powdered => "Pulver im Lauf",
        Balled => "noch nicht festgestoßen",
        _ => "",
    };
}
