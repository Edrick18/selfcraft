using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Paket Chests (11), Lager: Kennungen der großen Truhe, der Kiste, des Formenständers und des Krugs und die Fragen, die auch die gemeinsamen Dateien
/// stellen. Baulisten: items.md 9.1–9.4 (wie in Vintage Story, eigene Gestalt).
/// </summary>
public static class Stowage
{
    // ---------------- Blöcke (docs/BEREICHE.md: 17200–17399) ----------------

    /// <summary>Große Truhe: + Richtung (wohin man beim Setzen schaut); die rechte Hälfte von vorn gesehen +4. Die linke trägt den Inhalt.</summary>
    public const ushort LargeChest = 17200, LargeChestRight = LargeChest + 4;

    /// <summary>Kiste: zu und offen, je + Richtung.</summary>
    public const ushort Crate = LargeChest + 8, CrateOpen = Crate + 4;

    /// <summary>Formenständer: + Richtung (wohin seine Rückseite zeigt: die Wand).</summary>
    public const ushort MoldRack = CrateOpen + 4, End = MoldRack + 4;

    // ---------------- Gegenstände (22200–22399) ----------------

    public const ushort RawJug = 22200, Jug = 22201, JugFull = 22202, JugMilk = 22203;

    public const int LargeChestSlots = 36, CrateSlots = 20, RackSlots = 5, JugLiters = 3;

    // ---------------- Fragen an einen Block ----------------

    public static bool Is(ushort id) => WoodVariants.Oak(id) is >= LargeChest and < End; // die Kiste in jedem Holz

    public static bool IsLargeChest(ushort id) => id is >= LargeChest and < Crate;

    public static bool IsRight(ushort id) => id is >= LargeChestRight and < Crate;

    public static bool IsCrate(ushort id) => WoodVariants.Oak(id) is >= Crate and < MoldRack;

    public static bool IsCrateOpen(ushort id) => WoodVariants.Oak(id) is >= CrateOpen and < MoldRack;

    public static bool IsRack(ushort id) => id is >= MoldRack and < End;

    /// <summary>Entscheidet selbst, wohin er beim Setzen zeigt (große Truhe: zwei Blöcke, Formenständer: an die Wand).</summary>
    public static bool PlacesItself(ushort id) => IsLargeChest(id) || IsRack(id);

    public static int Facing(ushort id) => (WoodVariants.Oak(id) - LargeChest) & 3;

    /// <summary>Erste Kennung der Vierergruppe (Richtungen); 0, wenn es keiner von hier ist.</summary>
    public static ushort FacingBase(ushort id) => Is(id) ? (ushort)(id - Facing(id)) : (ushort)0;

    /// <summary>Der Gegenstand zu einem Block; 0, wenn es keiner von hier ist. Die offene Kiste bleibt offen.</summary>
    public static ushort ItemOf(ushort id) => !Is(id) ? (ushort)0 : IsLargeChest(id) ? LargeChest : IsCrate(id) ? WoodVariants.Like(id, IsCrateOpen(id) ? CrateOpen : Crate) : MoldRack;

    /// <summary>Steht der Block als eigener Eintrag im Katalog?</summary>
    public static bool Listed(ushort id) => id is LargeChest or Crate or MoldRack;

    public static ContainerKind KindOf(ushort id) =>
        IsLargeChest(id) ? ContainerKind.LargeChest : IsCrate(id) ? ContainerKind.Crate : IsRack(id) ? ContainerKind.MoldRack : ContainerKind.None;

    /// <summary>Höhe und Umriss beim Draufschauen.</summary>
    public static string Info(ushort id) =>
        IsRack(id) ? $"Wand im {Facings.Name(Facing(id))}" : $"Vorderseite nach {Facings.Name((Facing(id) + 2) & 3)}";

    // ---------------- Große Truhe ----------------

    public static ushort LargeBlock(int facing, bool right) => (ushort)((right ? LargeChestRight : LargeChest) + (facing & 3));

    /// <summary>Wo die andere Hälfte steht: rechts daneben, wenn man davorsteht, von der rechten aus links.</summary>
    public static BlockPos OtherHalf(BlockPos pos, ushort id)
    {
        var (x, z) = Facings.Dir(Facing(id) + (IsRight(id) ? 3 : 1));
        return pos.Offset(x, 0, z);
    }

    /// <summary>Die linke Hälfte, zu der dieser Block gehört: dort liegt der Inhalt.</summary>
    public static BlockPos MainHalf(BlockPos pos, ushort id) => IsRight(id) ? OtherHalf(pos, id) : pos;

    public static bool IsPair(ushort id, ushort other) => IsLargeChest(id) && IsLargeChest(other) && IsRight(id) != IsRight(other) && Facing(id) == Facing(other);

    // ---------------- Kiste ----------------

    /// <summary>Etikett im Behälter (zweite Einstellung) und im Gegenstand (Data): 0 keines, 1 leer, sonst das gezeichnete Ding.</summary>
    public const int BlankLabel = 1;

    /// <summary>Stückzahl in der Anzeige, die nur die Sorte einer geschlossenen Kiste nennt.</summary>
    public const int CrateClosed = 9;

    public static int Drawn(ushort item) => item << 1 | 1;

    public static ushort Symbol(int label) => (ushort)(label >> 1);

    /// <summary>In eine Kiste kommt nur eine Sorte (wie in Vintage Story) und keine Tasche.</summary>
    public static bool CrateTakes(IReadOnlyList<ItemStack> slots, int slot, ushort item, int? extra, byte? hue)
    {
        if (Bags.Is(item)) return false;
        for (int i = 0; i < slots.Count; i++)
            if (i != slot && !slots[i].IsEmpty && (slots[i].Id != item || extra is { } x && slots[i].Extra != x || hue is { } h && slots[i].Hue != h)) return false;
        return true;
    }

    /// <summary>Die Seite vorn (Nummern wie im Klick: 0 +X, 1 −X, 4 +Z, 5 −Z).</summary>
    public static byte FrontFace(ushort id) => Facing(id) switch { 0 => 4, 1 => 1, 2 => 5, _ => 0 };

    // ---------------- Formenständer ----------------

    public static bool GoesInRack(ushort item) => Metals.MoldOf(item) is not null || Metals.IsRawMold(item) || ItemRegistry.Exists(item) && ItemRegistry.Shield(item) is not null;

    /// <summary>Wo die Wand steht, an der er hängt.</summary>
    public static BlockPos Wall(BlockPos pos, ushort id)
    {
        var (x, z) = Facings.Dir(Facing(id));
        return pos.Offset(x, 0, z);
    }

    /// <summary>Welchen Platz der Blickpunkt meint (0 links, vom Betrachter aus).</summary>
    public static int RackSlot(ushort id, PlaceSpot spot)
    {
        double x = spot.X + 0.5, z = spot.Z + 0.5;
        var (local, _) = Anvils.Turn((4 - Facing(id)) & 3, (float)x, (float)z);
        return System.Math.Clamp((int)(local * RackSlots / 16), 0, RackSlots - 1);
    }

    // ---------------- Krug ----------------

    public static bool IsJug(ushort item) => item is Jug or JugFull or JugMilk or ItemIds.JugJuice or ItemIds.JugWine;

    /// <summary>Krüge mit Verderblichem: in <see cref="ItemStack.Data"/> die Frist, darunter die Liter.</summary>
    private static bool Stale(ushort item) => item is JugMilk or ItemIds.JugJuice or ItemIds.JugWine;

    public static (int Spots, int PerSpot)? GroundLayout(ushort item) => item == RawJug || IsJug(item) ? (4, 1) : null;

    public static ushort Fired(ushort item) => item == RawJug ? Jug : (ushort)0;

    /// <summary>Gestalt aus dem Werkstück: für die Modelle wie anderes Tongeschirr.</summary>
    public static ushort RawWare(ushort item) => item == RawJug || IsJug(item) ? RawJug : (ushort)0;

    public static int CountBits(ushort item) => Stale(item) ? Barrels.MilkLiterBits : 0;

    public static ushort LeftWhenSpoiled(ushort item) => Stale(item) ? Jug : (ushort)0;

    public static ushort Liquid(ItemStack jug) => jug.Id == JugMilk ? ItemIds.MilkLiquid : jug.Id is JugFull or ItemIds.JugJuice or ItemIds.JugWine ? (ushort)jug.Extra : (ushort)0;

    public static int Liters(ItemStack jug) => Stale(jug.Id) ? jug.Data & Barrels.MilkLiterBits : jug.Id == JugFull ? jug.Data : 0;

    /// <summary>Der Krug als Eimer: so rechnen Fass und Wasser mit ihm (<see cref="Barrels.UseBucket"/>).</summary>
    public static ItemStack AsBucket(ItemStack jug) => jug.Id switch
    {
        JugMilk => new ItemStack(ItemIds.BucketMilk, 1, jug.Data, jug.Extra),
        JugFull => Barrels.Bucket((ushort)jug.Extra, jug.Data) with { Extra = jug.Extra >> 16 },
        ItemIds.JugJuice or ItemIds.JugWine => Barrels.Bucket((ushort)jug.Extra, Liters(jug)) with { Data = jug.Data, Extra = jug.Extra >> 16 },
        _ => new ItemStack(ItemIds.Bucket, 1),
    };

    /// <summary>Was aus dem Eimer wird: wieder ein Krug. Milch behält ihre Frist, Sorte und Meerwasser stehen über der Flüssigkeit.</summary>
    public static ItemStack FromBucket(ItemStack bucket)
    {
        ushort liquid = Barrels.LiquidIn(bucket.Id);
        if (liquid == 0) return new ItemStack(Jug, 1);
        if (liquid == ItemIds.MilkLiquid) return new ItemStack(JugMilk, 1, bucket.Data, bucket.Extra);
        if (Drinks.ByLiquid(liquid) is { } drink && Drinks.ShelfHours(drink) is > 0 and var hours) // Saft und Gegorenes nehmen ihre Frist mit
            return new ItemStack(hours > Drinks.JuiceHours ? ItemIds.JugWine : ItemIds.JugJuice, 1, bucket.Data, liquid | bucket.Extra << 16);
        return new ItemStack(JugFull, 1, Barrels.LitersIn(bucket), liquid | bucket.Extra << 16);
    }

    /// <summary>Name mit Inhalt, für Krug und Kiste; null für alles andere.</summary>
    public static string? Describe(ItemStack s, double? nowMinutes)
    {
        if (IsJug(s.Id) && s.Id != Jug)
        {
            string what = Larder.IsSeaWater(AsBucket(s)) ? "Meerwasser" : Barrels.LiquidName(Liquid(s));
            string fresh = Stale(s.Id) && nowMinutes is { } now ? Farming.FreshnessText(s, now) : "";
            return $"{ItemRegistry.Get(Jug).Name} ({what}, {Liters(s)} l{(fresh.Length > 0 ? ", " + fresh : "")})";
        }
        if (WoodVariants.Oak(s.Id) is Crate or CrateOpen && s.Data != 0)
        {
            ushort symbol = Symbol(s.Data);
            string label = symbol != 0 && ItemRegistry.Exists(symbol) ? $"Schild: {ItemRegistry.Get(symbol).Name}" : "leeres Schild";
            return $"{ItemRegistry.Get(s.Id).Name} ({label})";
        }
        return null;
    }
}
