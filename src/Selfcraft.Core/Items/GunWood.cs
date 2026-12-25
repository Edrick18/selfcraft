using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Die Holzart an der Waffenbank gebauter Dinge: Bit 24–28 von <see cref="ItemStack.Extra"/>, 0 = keine gemerkt, sonst <see cref="TreeKind"/> + 1. So trägt
/// sie jeder Schaft und jeder Bogen; sie bleibt beim Laden, Schießen, Lagern und Fallenlassen erhalten. Eine Schusswaffe hat sie von ihrem Schaft
/// (<see cref="GunBook"/>), nicht selbst.
/// </summary>
public static class GunWood
{
    public const int Shift = 24, Mask = 31, Bits = Mask << Shift;

    /// <summary>Merkt sich dieser Gegenstand seine Holzart? Alles, was auf der Waffenbank aus einem Stamm entsteht, dazu Bögen, Armbrüste und ihre Stäbe.</summary>
    public static bool Carries(ushort id) => !GunState.Has(id) && (Bowyer.CarriesWood(id) || WeaponBench.For(id) is { } plan && plan.Parts.Any(p => p.Item == Recipes.AnyLog));

    /// <summary>0 = keine gemerkt, sonst <see cref="TreeKind"/> + 1.</summary>
    public static int Of(ItemStack s) => s.Extra >> Shift & Mask;

    public static ItemStack With(ItemStack s, int wood) => s with { Extra = s.Extra & ~Bits | (wood & Mask) << Shift };

    /// <summary>Die Holzart eines Stamms (jeder Zustand) oder 0.</summary>
    public static int OfLog(ushort log) => Trees.IsAnyLog(log) && Trees.DefOf(log) is { } tree ? (int)tree.Kind + 1 : 0;

    /// <summary>Die Holzart, die dieses Teil in ein fertiges Stück mitbringt: ein Stamm seine eigene, ein Stab oder eine Säule die gemerkte, alles andere 0.</summary>
    public static int In(ItemStack part) => part.IsEmpty ? 0 : OfLog(part.Id) is > 0 and var log ? log : Carries(part.Id) ? Of(part) : 0;

    public static TreeKind? Kind(int wood) => wood > 0 && wood <= Trees.All.Count ? (TreeKind)(wood - 1) : null;
}
