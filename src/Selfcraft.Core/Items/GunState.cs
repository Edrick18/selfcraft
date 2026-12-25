namespace Selfcraft.Core.Items;

/// <summary>
/// Der Zustand einer Schusswaffe in <see cref="ItemStack.Extra"/>: Bauart (Bit 0–15, <see cref="GunBook"/>), Munition (Bit 16–19, Platz in
/// <see cref="Gun.Ammo"/> + 1, 0 = keine), Schusszahl (Bit 20–26), Stellung (Bit 27–29) und ob ihre Lampe brennt (Bit 30). Die Stellung heißt je nach Waffe
/// etwas anderes: beim Vorderlader der Ladeschritt (<see cref="Muzzle"/>), bei Trommel und Kipplauf die leeren Hülsen, die noch darin stecken, bei einer Waffe mit
/// Dauerfeuer, ob es eingeschaltet ist. Das Vorzeichen bleibt frei. Armbrüste und die Geräte mit Akku haben ihre eigene Kodierung (<see cref="Hunting.Loaded"/>).
/// </summary>
public static class GunState
{
    private const int BuildBits = 0xFFFF, AmmoShift = 16, AmmoMask = 15, CountShift = 20, CountMask = 127, StageShift = 27, StageMask = 7, LampBit = 1 << 30;

    public static bool Has(ushort id) => GunItems.Of(id) is not null;

    public static int Build(ItemStack gun) => gun.Extra & BuildBits;

    public static ItemStack WithBuild(ItemStack gun, int number) => gun with { Extra = gun.Extra & ~BuildBits | number & BuildBits };

    /// <summary>Was darin liegt (0 = nichts oder unbekannt) und wie viele Schuss.</summary>
    public static (ushort Item, int Count) Loaded(ItemStack gun)
    {
        int at = (gun.Extra >> AmmoShift & AmmoMask) - 1;
        var ammo = GunItems.Of(gun.Id)?.Ammo ?? [];
        return at < 0 || at >= ammo.Length ? ((ushort)0, 0) : (ammo[at].Item, gun.Extra >> CountShift & CountMask);
    }

    /// <summary>
    /// Dieselbe Waffe mit dieser Ladung, ohne angefangenen Ladeschritt. Was nicht hineinpasst, lädt nichts. Leere Hülsen bleiben, soweit neben den Patronen noch
    /// Kammern frei sind, und das Dauerfeuer bleibt, wie es stand.
    /// </summary>
    public static ItemStack WithLoad(ItemStack gun, ushort item, int count) => Set(gun, count > 0 ? item : (ushort)0, count,
        GunItems.Of(gun.Id) is not { } g ? 0 : g.KeepsCases ? System.Math.Min(Spent(gun), System.Math.Max(0, g.Rounds - count)) : g.Automatic ? Stage(gun) & 1 : 0);

    // ---------------- Leere Hülsen, Dauerfeuer, Lampe ----------------

    /// <summary>So viele leere Hülsen stecken noch in Trommel oder Kipplauf.</summary>
    public static int Spent(ItemStack gun) => GunItems.Of(gun.Id) is { KeepsCases: true } g ? System.Math.Min(Stage(gun), g.Rounds) : 0;

    /// <summary>Dieselbe Waffe mit so vielen leeren Hülsen; die Patronen bleiben.</summary>
    public static ItemStack WithSpent(ItemStack gun, int spent) => WithStageBits(gun, spent);

    /// <summary>Ein Schuss ist gefallen: eine Patrone weniger, in Trommel und Kipplauf eine leere Hülse mehr.</summary>
    public static ItemStack Fired(ItemStack gun)
    {
        var (item, count) = Loaded(gun);
        int spent = Spent(gun);
        var after = WithLoad(gun, item, count - 1);
        return GunItems.Of(gun.Id) is { KeepsCases: true } && count > 0 ? WithSpent(after, spent + 1) : after;
    }

    /// <summary>Steht der Hebel auf Dauerfeuer?</summary>
    public static bool Auto(ItemStack gun) => GunItems.Of(gun.Id) is { Automatic: true } && (Stage(gun) & 1) != 0;

    public static ItemStack WithAuto(ItemStack gun, bool on) => GunItems.Of(gun.Id) is { Automatic: true } ? WithStageBits(gun, on ? 1 : 0) : gun;

    /// <summary>Brennt die angebaute Lampe? Ob überhaupt eine daran ist, sagt die Bauart (<see cref="GunStats.Lamp"/>).</summary>
    public static bool LampOn(ItemStack gun) => Has(gun.Id) && (gun.Extra & LampBit) != 0;

    public static ItemStack WithLamp(ItemStack gun, bool on) => Has(gun.Id) ? gun with { Extra = on ? gun.Extra | LampBit : gun.Extra & ~LampBit } : gun;

    /// <summary>Was andere daran sehen (<see cref="HeldLook"/>): die Bauart und das Licht.</summary>
    public static int Look(ItemStack gun) => gun.Extra & (BuildBits | LampBit);

    private static ItemStack WithStageBits(ItemStack gun, int stage) => gun with { Extra = gun.Extra & ~(StageMask << StageShift) | System.Math.Clamp(stage, 0, StageMask) << StageShift };

    public static int Stage(ItemStack gun) => gun.Extra >> StageShift & StageMask;

    /// <summary>Dieselbe Waffe mitten im Laden; <paramref name="item"/> steckt schon im Lauf (0 = noch nichts).</summary>
    public static ItemStack WithStage(ItemStack gun, int stage, ushort item = 0) => Set(gun, item, 0, stage);

    private static ItemStack Set(ItemStack gun, ushort item, int count, int stage)
    {
        int at = item == 0 ? 0 : Array.FindIndex(GunItems.Of(gun.Id)?.Ammo ?? [], a => a.Item == item) + 1;
        if (at == 0) count = 0;
        return gun with { Extra = gun.Extra & (BuildBits | LampBit) | at << AmmoShift | System.Math.Clamp(count, 0, CountMask) << CountShift | (stage & StageMask) << StageShift };
    }
}
