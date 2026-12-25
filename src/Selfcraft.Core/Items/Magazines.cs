namespace Selfcraft.Core.Items;

/// <summary>
/// Magazine der Selbstlader: Gegenstände, die ihre Patronen behalten. Außerhalb der Waffe steht der Inhalt im Magazin selbst (<see cref="ItemStack.Extra"/>:
/// Bit 0–6 Anzahl, Bit 7–10 Platz der Sorte unter allen Patronen des Kalibers + 1); steckt es in einer Waffe, steht er nur in der Waffe
/// (<see cref="GunState"/>), und die Bauart kennt allein die Art des Magazins. So gibt es ihn immer genau einmal: beim Abnehmen, Fallenlassen, Sterben, in
/// Truhe und Trichter.
/// </summary>
public static class Magazines
{
    private const int CountMask = 127, AmmoShift = 7, AmmoMask = 15;

    public static bool Is(ushort id) => GunParts.Of(id) is { Capacity: > 0 };

    /// <summary>So viele Patronen passen hinein, 0 bei allem anderen.</summary>
    public static int Capacity(ushort id) => GunParts.Of(id)?.Capacity ?? 0;

    /// <summary>Alles, was in dieses Magazin passt.</summary>
    public static Ammo[] Takes(ushort id) => GunParts.Of(id) is { Capacity: > 0 } p ? ByCaliber[(int)p.Caliber] : [];

    private static readonly Ammo[][] ByCaliber = [.. Enum.GetValues<Caliber>().Select(c => Calibers.For([c]))];

    /// <summary>Welche Patrone darin steckt (0 = leer) und wie viele; in einem Magazin liegt immer nur eine Sorte.</summary>
    public static (ushort Item, int Count) Loaded(ItemStack mag)
    {
        var ammo = Takes(mag.Id);
        int at = (mag.Extra >> AmmoShift & AmmoMask) - 1, count = System.Math.Min(mag.Extra & CountMask, Capacity(mag.Id));
        return at < 0 || at >= ammo.Length || count == 0 ? ((ushort)0, 0) : (ammo[at].Item, count);
    }

    /// <summary>Dasselbe Magazin mit diesem Inhalt. Was nicht hineinpasst, macht es leer.</summary>
    public static ItemStack With(ItemStack mag, ushort item, int count)
    {
        int at = count <= 0 ? -1 : Array.FindIndex(Takes(mag.Id), a => a.Item == item);
        return mag with { Extra = at < 0 ? 0 : System.Math.Min(count, Capacity(mag.Id)) | at + 1 << AmmoShift };
    }

    /// <summary>Was herauskommt, wenn man es leert.</summary>
    public static ItemStack Rounds(ItemStack mag) => Loaded(mag) is { Count: > 0 } x ? new ItemStack(x.Item, x.Count) : ItemStack.Empty;

    /// <summary>„12 von 30, Pistolenpatrone“ oder „leer, fasst 30“.</summary>
    public static string Text(ItemStack mag) => Loaded(mag) is { Count: > 0 } x ? $"{x.Count} von {Capacity(mag.Id)}, {ItemRegistry.Get(x.Item).Name}" : $"leer, fasst {Capacity(mag.Id)}";
}
