using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Holzeimer, der am Boden steht. Als Gegenstand ist er wieder ein Eimer (<see cref="IceVessels.Pack"/>).</summary>
    public const ushort StandingBucket = IceFrom + 17; // +16 war der Eisbottich, die Nummer bleibt frei
}

/// <summary>
/// Fass und Eimer mit Eis (Wunsch des Nutzers): Eisklumpen und Schnee liegen im Wasser und kühlen den Raum (<see cref="RoomHeat"/>). Ein Stück braucht einen
/// Liter Platz. Ein Klumpen schmilzt zu einem Liter Wasser, Schnee nur zu einem Drittel davon, dafür dreimal so schnell. So geht nie mehr Eis hinein, als
/// später Wasser hineinpasst: Ein Gefäß voll Wasser nimmt keins mehr, bis man es leert.
///
/// <para>Es schmilzt immer nur ein Stück auf einmal, der Schnee zuerst. Alle Zahlen vorläufig (Claude).</para>
/// </summary>
public static class IceVessels
{
    /// <summary>
    /// Aufbau eines Gefäßes: so viele Liter fasst es, in welchem Feld die Flüssigkeit steht und in welchem die Eisklumpen liegen (der Schnee dahinter), und mit
    /// wie viel Watt es kühlt, solange Eis darin ist.
    /// </summary>
    public sealed record Vessel(ContainerKind Kind, int Size, int Liquid, int Ice, double Watts)
    {
        public int Snow => Ice + 1;
    }

    public static readonly Vessel Barrel = new(ContainerKind.Barrel, Barrels.Liters, Barrels.LiquidSlot, Barrels.IceSlot, RoomHeat.IceWatts);

    public static readonly Vessel Bucket = new(ContainerKind.Bucket, Barrels.BucketLiters, 0, 1, RoomHeat.BucketWatts);

    /// <summary>Felder des stehenden Eimers: Flüssigkeit, Eisklumpen, Schnee.</summary>
    public const int BucketSlots = 3;

    /// <summary>So viele Handvoll Schnee geben einen Liter Wasser, und so viel schneller als ein Eisklumpen schmilzt eine.</summary>
    public const int SnowPerLiter = 3;

    public static Vessel? Of(ContainerKind kind) => kind switch { ContainerKind.Barrel => Barrel, ContainerKind.Bucket => Bucket, _ => null };

    public static Vessel? Of(ushort block) => block switch { BlockIds.Barrel => Barrel, BlockIds.StandingBucket => Bucket, _ => null };

    // ---------------- Inhalt ----------------

    private static int Count(ItemStack s) => s.IsEmpty ? 0 : s.Count;

    /// <summary>Eisklumpen und Schnee darin.</summary>
    public static int Pieces(ItemStack[] slots, Vessel v) => slots.Length > v.Snow ? Count(slots[v.Ice]) + Count(slots[v.Snow]) : 0;

    public static bool HasIce(ItemStack[] slots, Vessel v) => Pieces(slots, v) > 0;

    public static int LitersIn(ItemStack[] slots, Vessel v) => Count(slots[v.Liquid]);

    /// <summary>So viele Liter oder Stück passen noch hinein.</summary>
    public static int Free(ItemStack[] slots, Vessel v) => System.Math.Max(0, v.Size - LitersIn(slots, v) - Pieces(slots, v));

    /// <summary>Darf Eis hinein, wenn Platz ist? Nur ins leere Gefäß oder in klares Wasser: keine andere Flüssigkeit, keine Zutat, nichts Fertiges.</summary>
    public static bool Clear(ItemStack[] slots, Vessel v)
    {
        for (int i = 0; i < slots.Length; i++)
            if (!slots[i].IsEmpty && i != v.Ice && i != v.Snow && (i != v.Liquid || slots[i].Id != ItemIds.WaterLiquid)) return false;
        return slots.Length > v.Snow;
    }

    /// <summary>So viele Stück Eis oder Schnee nimmt das Gefäß gerade noch.</summary>
    public static int RoomFor(ItemStack[] slots, Vessel v) => Clear(slots, v) ? Free(slots, v) : 0;

    /// <summary>Gehört dieser Gegenstand in dieses Feld eines solchen Gefäßes?</summary>
    public static bool Fits(ContainerKind kind, int slot, ushort item) =>
        Of(kind) is { } v && (slot == v.Ice && item == ItemIds.IceLump || slot == v.Snow && item == ItemIds.Snow);

    /// <summary>Legt höchstens <paramref name="most"/> Stück hinein und gibt zurück, wie viele es waren.</summary>
    public static int Put(ItemStack[] slots, Vessel v, ItemStack ice, int most)
    {
        if (ice.IsEmpty || !Melting.Is(ice.Id)) return 0;
        int n = System.Math.Min(System.Math.Min(most, ice.Count), RoomFor(slots, v));
        if (n <= 0) return 0;
        ref var s = ref slots[ice.Id == ItemIds.Snow ? v.Snow : v.Ice];
        s = s.IsEmpty ? ice.WithCount(n) : s with { Count = s.Count + n, Data = Farming.MergedData(s, ice.WithCount(n)) };
        return n;
    }

    /// <summary>Nimmt bis zu einem Stapel Eis heraus, die Klumpen zuerst.</summary>
    public static ItemStack Grab(ItemStack[] slots, Vessel v)
    {
        if (!HasIce(slots, v)) return ItemStack.Empty;
        ref var s = ref slots[slots[v.Ice].IsEmpty ? v.Snow : v.Ice];
        var taken = s.WithCount(System.Math.Min(s.Count, ItemRegistry.MaxStack(s.Id)));
        s = s.Count > taken.Count ? s.WithCount(s.Count - taken.Count) : ItemStack.Empty;
        return taken;
    }

    // ---------------- Schmelzen ----------------

    /// <summary>
    /// Es vergehen <paramref name="hours"/> Spielstunden, ein Eisklumpen hält <paramref name="lump"/> davon. <paramref name="thirds"/> sind die Drittel Liter
    /// Schneewasser, die noch keinen ganzen ergeben; zurück kommt, wie viele es jetzt sind. Mit Schmelzwasser wird Meerwasser zu gewöhnlichem.
    /// </summary>
    public static int Melt(ItemStack[] slots, Vessel v, int thirds, double hours, double lump)
    {
        if (!HasIce(slots, v) || !(hours > 0)) return thirds;
        int lumps = Count(slots[v.Ice]), snow = Count(slots[v.Snow]);
        Melting.Drain(slots, v.Ice, 2, hours, id => id == ItemIds.Snow || id == Content.Thrown.ThrownItems.Snowball ? lump / SnowPerLiter : lump);
        thirds += snow - Count(slots[v.Snow]);
        int water = lumps - Count(slots[v.Ice]) + thirds / SnowPerLiter;
        if (water > 0) slots[v.Liquid] = new ItemStack(ItemIds.WaterLiquid, LitersIn(slots, v) + water);
        return thirds % SnowPerLiter;
    }

    /// <summary>So viele Spielstunden reicht das Eis noch, wenn ein Klumpen <paramref name="lump"/> Stunden hält.</summary>
    public static double HoursLeft(ItemStack[] slots, Vessel v, double lump) =>
        HasIce(slots, v) ? Melting.HoursLeft(slots, v.Ice, 2, id => id == ItemIds.Snow || id == Content.Thrown.ThrownItems.Snowball ? lump / SnowPerLiter : lump) : 0;

    /// <summary>So lange hält ein Klumpen darin an der freien Luft: je schwächer das Gefäß kühlt, desto länger.</summary>
    public static double OpenAirHours(Vessel v, double temperature) => Melting.HoursAt(Melting.IceHours * RoomHeat.IceWatts / v.Watts, temperature);

    /// <summary>
    /// So lange hält ein Klumpen in einem geschlossenen Raum mit so vielen freien Blöcken, der ohne Eis <paramref name="without"/> Grad hätte: je mehr das Gefäß
    /// kühlen muss, desto kürzer, und höchstens so lange wie an der freien Luft. <paramref name="all"/> ist die Leistung aller Gefäße mit Eis darin.
    /// </summary>
    public static double RoomHours(Vessel v, double without, int cells, double all) =>
        System.Math.Min(OpenAirHours(v, without), RoomHeat.MeltHours(RoomHeat.ChillGoal(without, all, cells), cells, v.Watts / all));

    // ---------------- Der Eimer als Gegenstand ----------------

    /// <summary>Ist das ein Eimer, den man hinstellen kann: leer, mit einer Flüssigkeit oder mit Eis?</summary>
    public static bool IsBucket(ushort item) => item == ItemIds.IceBucket || Barrels.IsBucket(item);

    /// <summary>Worauf man einen Eimer stellt und auskippt: was oben eben ist und nicht selbst auf einen Klick wartet; stellen auch auf Tische.</summary>
    public static bool CanStandOn(ushort block) =>
        Furniture.IsTable(block) || (BlockRegistry.IsOpaque(block) || Shapes.FaceFull(block, 2)) && !BlockRegistry.Get(block).Interactable;

    /// <summary>
    /// Der Eimer als Gegenstand, mit allem, was darin ist. Mit Eis ist er ein <see cref="ItemIds.IceBucket"/>, dessen Zahlen alles tragen: Liter, Klumpen,
    /// Schnee, die Drittel und wie weit die Stücke geschmolzen sind. Ohne Eis ist er einer der gewöhnlichen Eimer.
    /// </summary>
    public static ItemStack Pack(ItemStack[] slots, int thirds)
    {
        var liquid = slots[Bucket.Liquid];
        if (!HasIce(slots, Bucket)) return liquid.IsEmpty ? new ItemStack(ItemIds.Bucket, 1) : Barrels.Drawn(liquid, liquid.Count) with { Extra = liquid.Extra };
        int lump = Part(slots[Bucket.Ice]), snow = Part(slots[Bucket.Snow]);
        int data = Count(liquid) | Count(slots[Bucket.Ice]) << 4 | Count(slots[Bucket.Snow]) << 8 | thirds << 12 | (liquid.Extra != 0 ? 1 << 14 : 0) | snow >> LowBits << 15;
        return new ItemStack(ItemIds.IceBucket, 1, data, lump | (snow & (1 << LowBits) - 1) << PartBits);

        static int Part(ItemStack s) => s.IsEmpty ? 0 : (int)System.Math.Round(System.Math.Clamp(s.Data, 0, Melting.Whole) * (double)PartMost / Melting.Whole);
    }

    /// <summary>Der geschmolzene Anteil wird in so vielen Bits gemerkt; beim Schnee stehen die unteren acht neben dem der Klumpen.</summary>
    private const int PartBits = 23, PartMost = (1 << PartBits) - 1, LowBits = 8;

    /// <summary>Was in diesem Eimer ist, wie in den Feldern des stehenden, und die Drittel Schneewasser. Gegenstück zu <see cref="Pack"/>.</summary>
    public static (ItemStack[] Slots, int Thirds) Unpack(ItemStack bucket)
    {
        if (bucket.Id != ItemIds.IceBucket)
            return ([Barrels.LiquidIn(bucket.Id) is not 0 and var liquid ? new ItemStack(liquid, Barrels.LitersIn(bucket), Barrels.MilkStamp(bucket), bucket.Extra) : ItemStack.Empty, ItemStack.Empty, ItemStack.Empty], 0);
        int d = bucket.Data, x = bucket.Extra;
        return ([Some(ItemIds.WaterLiquid, d & 15) with { Extra = d >> 14 & 1 }, Some(ItemIds.IceLump, d >> 4 & 15, x & PartMost),
            Some(ItemIds.Snow, d >> 8 & 15, x >> PartBits & (1 << LowBits) - 1 | (d >> 15) << LowBits)], System.Math.Min(d >> 12 & 3, SnowPerLiter - 1));

        static ItemStack Some(ushort id, int count, int part = 0) =>
            count <= 0 ? ItemStack.Empty : new ItemStack(id, System.Math.Min(count, Barrels.BucketLiters), (int)System.Math.Round(part * (double)Melting.Whole / PartMost));
    }

    /// <summary>Ein getragener Eimer mit Eis nach so vielen Spielminuten; ist alles geschmolzen, ist es ein Eimer Wasser.</summary>
    public static ItemStack After(ItemStack bucket, double temperature, double minutes)
    {
        if (bucket.Id != ItemIds.IceBucket) return bucket;
        var (slots, thirds) = Unpack(bucket);
        thirds = Melt(slots, Bucket, thirds, minutes / 60, OpenAirHours(Bucket, temperature));
        return Pack(slots, thirds);
    }

    /// <summary>Sieht man dem Eimer an, dass sich etwas getan hat?</summary>
    public static bool Shows(ItemStack before, ItemStack after) => before.Id != after.Id || (before.Data & 0xFFF) != (after.Data & 0xFFF);

    /// <summary>
    /// Kippt den Eimer mit Eis ins Fass: erst das Wasser, dann Klumpen und Schnee, so viel, wie passt. Gibt den Eimer mit dem Rest zurück, null, wenn nichts
    /// hineingeht.
    /// </summary>
    public static ItemStack? PourInto(ItemStack[] barrel, ItemStack bucket)
    {
        var (slots, thirds) = Unpack(bucket);
        var tank = barrel[Barrel.Liquid];
        if (!tank.IsEmpty && tank.Id != ItemIds.WaterLiquid) return null;
        int pour = System.Math.Min(LitersIn(slots, Bucket), Free(barrel, Barrel)), moved = pour;
        if (pour > 0)
        {
            barrel[Barrel.Liquid] = new ItemStack(ItemIds.WaterLiquid, Count(tank) + pour);
            slots[Bucket.Liquid] = slots[Bucket.Liquid].WithCount(slots[Bucket.Liquid].Count - pour);
        }
        foreach (int i in new[] { Bucket.Ice, Bucket.Snow })
        {
            int n = Put(barrel, Barrel, slots[i], Barrels.BucketLiters);
            if (n > 0) slots[i] = slots[i].WithCount(slots[i].Count - n);
            moved += n;
        }
        return moved > 0 ? Pack(slots, HasIce(slots, Bucket) ? thirds : 0) : null;
    }

    // ---------------- Anzeige ----------------

    /// <summary>„12 Eis · 5 Schnee · 30 l Wasser“, leer ohne Inhalt.</summary>
    public static string ContentLine(ItemStack lumps, ItemStack snow, ItemStack liquid)
    {
        var parts = new List<string>();
        if (!lumps.IsEmpty) parts.Add($"{lumps.Count} Eis");
        if (!snow.IsEmpty) parts.Add($"{snow.Count} Schnee");
        if (!liquid.IsEmpty) parts.Add($"{liquid.Count} l {Barrels.LiquidName(liquid.Id)}");
        return string.Join(" · ", parts);
    }

    /// <summary>
    /// Was der Server von einem Gefäß mit Eis zeigt: Klumpen, Schnee und dahinter, als <see cref="ItemStack.Extra"/>, wie viele Spielstunden es noch reicht
    /// (<see cref="Icebox.Shown"/>).
    /// </summary>
    public static ItemStack[] Shown(ItemStack[] slots, Vessel v, double lump) =>
        [slots[v.Ice], slots[v.Snow], new ItemStack(ItemIds.IceLump, 1, 0, Icebox.Shown(HoursLeft(slots, v, lump)))];

    /// <summary>Zeile dazu: „12 Eis · 30 l Wasser · reicht noch 3 Tage“; <paramref name="ice"/> ist, was <see cref="Shown"/> gab.</summary>
    public static string IceLine(ItemStack liquid, IReadOnlyList<ItemStack> ice) => $"{ContentLine(ice[0], ice[1], liquid)} · {Icebox.LastsText(ice[2].Extra)}";

    /// <summary>Zeile des stehenden Eimers; <paramref name="shown"/> ist, was der Server meldet.</summary>
    public static string BucketLine(IReadOnlyList<ItemStack>? shown) => shown switch
    {
        { Count: > BucketSlots } => IceLine(shown[0], [.. shown.Skip(1)]),
        { Count: > 0 } when !shown[0].IsEmpty => ContentLine(ItemStack.Empty, ItemStack.Empty, shown[0]),
        _ => "Leer",
    };

    /// <summary>Name des Eimers mit Eis im Inventar: „Eimer mit Eis (6 Eis · 3 l Wasser)“.</summary>
    public static string Describe(ItemStack bucket)
    {
        var (slots, _) = Unpack(bucket);
        return $"{ItemRegistry.Get(bucket.Id).Name} ({ContentLine(slots[Bucket.Ice], slots[Bucket.Snow], slots[Bucket.Liquid])})";
    }
}
