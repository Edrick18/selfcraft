using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Vintage-Treue 7, Teil 4b: Fass und Holzeimer wie in Vintage Story. Das Fass hat ein Feld für die Zutat, eines für das
/// Ergebnis und ein verstecktes für die Flüssigkeit (Stückzahl = Liter, höchstens <see cref="Liters"/>). Der Eimer fasst
/// <see cref="BucketLiters"/> Liter; ein gefüllter Eimer trägt die Liter in <see cref="ItemStack.Data"/>.
/// Gemischt wird sofort, sobald Flüssigkeit und Zutat passen (in Vintage Story sind diese Rezepte ohne Wartezeit).
/// </summary>
public static class Barrels
{
    public const int Liters = 50, BucketLiters = 10;
    public const int InputSlot = 0, OutputSlot = 1, LiquidSlot = 2, IceSlot = 4, SnowSlot = 5, Slots = 6; // 3 ist das Salz (Larder.BarrelSaltSlot), 4 und 5 das Eis (IceVessels)

    /// <summary>
    /// Ein Fassrezept: je Liter <paramref name="ItemsPerLiter"/> Zutaten. Entweder wird die Flüssigkeit zu einer anderen
    /// (ganz oder gar nicht, weil das Fass nur eine Flüssigkeit fasst; je Liter entstehen <paramref name="OutPerLiter"/> Liter, meist einer, bei der Tinktur zwei,
    /// siehe <see cref="CapacityOf"/>) oder es entsteht ein Gegenstand (Liter für Liter).
    /// Reicht eine Zutat für viele Liter (Farbe), zählt <paramref name="PerLiters"/>: so viele <paramref name="ItemsPerLiter"/> je angefangene so viele Liter.
    /// </summary>
    public sealed record Recipe(ushort Liquid, ushort Item, int ItemsPerLiter, ushort OutLiquid, ushort OutItem, int OutPerLiter, int PerLiters = 1)
    {
        /// <summary>So viele Zutaten brauchen <paramref name="liters"/> Liter.</summary>
        public int Need(int liters) => (liters + PerLiters - 1) / PerLiters * ItemsPerLiter;
    }

    /// <summary>
    /// Werte aus dem Vintage-Story-Wiki (Mörtel-Seite und Fass-Tabelle: 4 Branntkalk je Liter Wasser; ein Sand gibt seit 1.22.2
    /// zwei Mörtel). Die Wiki-Seiten widersprechen sich zum Teil, daher vorläufig.
    /// </summary>
    public static readonly Recipe[] All =
    [
        new(ItemIds.WaterLiquid, ItemIds.Quicklime, 4, ItemIds.SlakedLime, 0, 1), // Löschkalk
        new(ItemIds.SlakedLime, BlockIds.Sand, 4, 0, ItemIds.Mortar, 8),          // Mörtel
        new(ItemIds.WaterLiquid, ItemIds.CassavaRaw, 1, 0, ItemIds.CassavaSoaked, 1), // Vintage-Treue 8, Teil 3: Maniok einweichen, 1 l je Stück
        // Getränke, Teil 3: Körner keimen lassen (1 l je 4) und aus Malz die Würze ansetzen (1 Malz je Liter, ganz oder gar nicht)
        new(ItemIds.WaterLiquid, ItemIds.Wheat, 4, 0, ItemIds.SoakedGrain, 4),
        new(ItemIds.WaterLiquid, ItemIds.Rye, 4, 0, ItemIds.SoakedGrain, 4),
        new(ItemIds.WaterLiquid, ItemIds.Rice, 4, 0, ItemIds.SoakedGrain, 4),
        new(ItemIds.WaterLiquid, ItemIds.Amaranth, 4, 0, ItemIds.SoakedGrain, 4),
        new(ItemIds.WaterLiquid, ItemIds.Malt, 1, ItemIds.WortLiquid, 0, 1),
        // Gerben (Rüstungs-Baukasten, Schritt 3, siehe Tanning): erst Gerbbrühe aus Wasser und Eicheln, dann Rohfell darin zu Leder
        new(ItemIds.WaterLiquid, ItemIds.OakSeed, Tanning.AcornsPerLiter, ItemIds.TanLiquid, 0, 1),
        new(ItemIds.TanLiquid, ItemIds.Hide, Tanning.HidesPerLiter, 0, ItemIds.Leather, Tanning.HidesPerLiter),
        // Heilmittel (siehe HealingTinctures): Wodka mit Kräutern zur Tinktur, mit Honigwaben und Lavendel zum Heiltrank
        .. HealingTinctures.BarrelRecipes(),
        .. DyeItems.BarrelRecipes(), // Färben: Wasser und Farbe zum Bad, Leinen darin
        .. EarthItems.BarrelRecipes(), // Bauen mit Erde: gestampfte Erde in Löschkalk zu Kalkerde
    ];

    /// <summary>
    /// Zwei Flüssigkeiten, die sich mischen: Gießt man <paramref name="Pour"/> aus dem Eimer in ein Fass mit <paramref name="Tank"/>, wird die
    /// ganze Flüssigkeit im Fass zu <paramref name="Out"/>, je Liter braucht es <paramref name="PerLiter"/> Liter aus dem Eimer. Es muss für alles
    /// reichen (ein Eimer fasst <see cref="BucketLiters"/>), denn das Fass fasst nur eine Flüssigkeit.
    /// </summary>
    public sealed record Blend(ushort Tank, ushort Pour, ushort Out, int PerLiter);

    /// <summary>Alle Mischungen von Eimer und Fass (siehe <see cref="HealingTinctures"/>: Honig in Kräutertinktur).</summary>
    public static readonly Blend[] Blends = [.. HealingTinctures.Blends()];

    /// <summary>Wie viele Liter aus dem Eimer es braucht, um die Flüssigkeit im Fass mit <paramref name="carried"/> zu mischen; 0, wenn die beiden sich nicht mischen.</summary>
    public static int BlendNeed(ItemStack tank, ushort carried) =>
        tank.IsEmpty || Array.Find(Blends, b => b.Tank == tank.Id && b.Pour == carried) is not { } blend ? 0 : tank.Count * blend.PerLiter;

    public static Recipe? For(ushort liquid, ushort item) => All.FirstOrDefault(r => r.Liquid == liquid && r.Item == item);

    /// <summary>
    /// So viele Liter dieser Flüssigkeit fasst das Fass: im Allgemeinen <see cref="Liters"/>. Wird sie im Fass zu mehr Litern (Wodka wird mit Kräutern zu
    /// doppelt so viel Tinktur, <see cref="Recipe.OutPerLiter"/>), nur so viele, dass das Ergebnis noch hineinpasst: das Fass fasst nie mehr als <see cref="Liters"/>.
    /// </summary>
    public static int CapacityOf(ushort liquid)
    {
        int growth = 1;
        foreach (var r in All)
            if (r.Liquid == liquid && r.OutLiquid != 0) growth = System.Math.Max(growth, r.OutPerLiter);
        return Liters / growth;
    }

    public static bool IsIngredient(ushort item) => All.Any(r => r.Item == item);

    public static bool IsLiquid(ushort id) => id is ItemIds.WaterLiquid or ItemIds.SlakedLime or ItemIds.MilkLiquid or ItemIds.TanLiquid or ItemIds.BrineLiquid
                                              || Drinks.ByLiquid(id) is not null || HealingTinctures.ByLiquid(id) is not null || DyeItems.KindOf(id) == DyeItemKind.Bath;

    public static bool IsBucket(ushort id) => id is ItemIds.Bucket or ItemIds.BucketWater or ItemIds.BucketSlakedLime or ItemIds.BucketMilk
                                              or ItemIds.BucketTan or ItemIds.BucketBrine || Drinks.ByBucket(id) is not null || HealingTinctures.ByBucket(id) is not null
                                              || DyeItems.KindOf(id) == DyeItemKind.Bucket;

    /// <summary>Welche Flüssigkeit im Eimer ist (0 = leer).</summary>
    public static ushort LiquidIn(ushort bucket) => bucket switch
    {
        ItemIds.BucketWater => ItemIds.WaterLiquid,
        ItemIds.BucketSlakedLime => ItemIds.SlakedLime,
        ItemIds.BucketMilk => ItemIds.MilkLiquid,
        ItemIds.BucketTan => ItemIds.TanLiquid,
        ItemIds.BucketBrine => ItemIds.BrineLiquid,
        _ when DyeItems.KindOf(bucket) == DyeItemKind.Bucket => ItemIds.DyeBathOf(DyeItems.DyeIn(bucket)),
        _ => Drinks.ByBucket(bucket)?.Liquid ?? HealingTinctures.ByBucket(bucket)?.Liquid ?? 0,
    };

    public static int LitersIn(ItemStack bucket) => LiquidIn(bucket.Id) != 0 ? System.Math.Clamp(bucket.Data, 1, BucketLiters) : 0;

    /// <summary>Eimer mit so vielen Litern dieser Flüssigkeit (0 Liter = leerer Eimer).</summary>
    public static ItemStack Bucket(ushort liquid, int liters) => liters <= 0 || liquid == 0
        ? new ItemStack(ItemIds.Bucket, 1)
        : new ItemStack(liquid switch
        {
            ItemIds.SlakedLime => ItemIds.BucketSlakedLime,
            ItemIds.MilkLiquid => ItemIds.BucketMilk,
            ItemIds.TanLiquid => ItemIds.BucketTan,
            ItemIds.BrineLiquid => ItemIds.BucketBrine,
            _ when DyeItems.KindOf(liquid) == DyeItemKind.Bath => ItemIds.BucketDyeOf(DyeItems.DyeIn(liquid)),
            _ => Drinks.ByLiquid(liquid)?.Bucket ?? HealingTinctures.ByLiquid(liquid)?.Bucket ?? ItemIds.BucketWater,
        }, 1, System.Math.Min(liters, BucketLiters));

    public static string LiquidName(ushort liquid) => liquid switch
    {
        ItemIds.WaterLiquid => "Wasser",
        ItemIds.SlakedLime => "Löschkalk",
        ItemIds.MilkLiquid => "Milch",
        ItemIds.TanLiquid => "Gerbbrühe",
        ItemIds.BrineLiquid => "Lake",
        _ when DyeItems.KindOf(liquid) == DyeItemKind.Bath => DyeItems.BathName(DyeItems.DyeIn(liquid)),
        _ => Drinks.ByLiquid(liquid)?.Name ?? HealingTinctures.ByLiquid(liquid)?.Name ?? "",
    };

    /// <summary>Mischt so viel wie möglich. Gibt zurück, ob sich etwas geändert hat. Solange Eis im Fass liegt, geschieht nichts.</summary>
    public static bool Mix(ItemStack[] slots)
    {
        if (IceVessels.HasIce(slots, IceVessels.Barrel)) return false;
        var liquid = slots[LiquidSlot];
        var input = slots[InputSlot];
        var output = slots[OutputSlot];
        if (liquid.IsEmpty || input.IsEmpty || For(liquid.Id, input.Id) is not { } r) return false;
        int n;
        if (r.OutLiquid != 0)
        {
            // Die ganze Flüssigkeit wird umgewandelt, oder gar nichts
            n = liquid.Count;
            if (input.Count < r.Need(n) || n * r.OutPerLiter > Liters) return false; // und das Ergebnis muss ins Fass passen (CapacityOf)
            slots[LiquidSlot] = new ItemStack(r.OutLiquid, n * r.OutPerLiter);
        }
        else
        {
            if (!output.IsEmpty && output.Id != r.OutItem) return false;
            int room = (ItemRegistry.MaxStack(r.OutItem) - output.Count) / r.OutPerLiter;
            n = System.Math.Min(System.Math.Min(liquid.Count, input.Count / r.ItemsPerLiter), room);
            if (n <= 0) return false;
            slots[LiquidSlot] = liquid.Count > n ? liquid.WithCount(liquid.Count - n) : ItemStack.Empty;
            slots[OutputSlot] = new ItemStack(r.OutItem, output.Count + n * r.OutPerLiter);
        }
        int rest = input.Count - r.Need(n);
        slots[InputSlot] = rest > 0 ? input.WithCount(rest) : ItemStack.Empty;
        return true;
    }

    /// <summary>Honig in Kräutertinktur und was sich sonst mischt: die ganze Flüssigkeit im Fass wechselt, der Rest bleibt im Eimer; null, wenn es nicht geht.</summary>
    private static ItemStack? Blended(ItemStack[] slots, ItemStack tank, ItemStack bucket, ushort carried)
    {
        int need = BlendNeed(tank, carried);
        if (need == 0 || LitersIn(bucket) < need) return null;
        var blend = Array.Find(Blends, b => b.Tank == tank.Id && b.Pour == carried)!;
        slots[LiquidSlot] = new ItemStack(blend.Out, tank.Count);
        return Honey.With(Bucket(carried, LitersIn(bucket) - need), Honey.SortOf(bucket));
    }

    /// <summary>
    /// Eimer am Fass: ein voller Eimer gießt hinein (gleiche Flüssigkeit oder leeres Fass, bis 50 Liter), ein leerer schöpft
    /// bis zu 10 Liter heraus. Liegt Eis darin, geht nur Wasser hinein, so viel, wie daneben Platz hat. Gibt den neuen Eimer zurück, oder null, wenn nichts geht.
    /// </summary>
    public static ItemStack? UseBucket(ItemStack[] slots, ItemStack bucket)
    {
        var tank = slots[LiquidSlot];
        ushort carried = LiquidIn(bucket.Id);
        if (carried != 0)
        {
            int ice = IceVessels.Pieces(slots, IceVessels.Barrel);
            if (ice > 0 && carried != ItemIds.WaterLiquid) return null;
            if (!tank.IsEmpty && tank.Id != carried) return Blended(slots, tank, bucket, carried);
            int pour = System.Math.Min(LitersIn(bucket), CapacityOf(carried) - tank.Count - ice);
            if (pour <= 0) return null;
            slots[LiquidSlot] = Honey.With(new ItemStack(carried, tank.Count + pour), Honey.Poured(tank, bucket));
            var rest = Bucket(carried, LitersIn(bucket) - pour);
            return LitersIn(rest) > 0 ? rest with { Extra = bucket.Extra } : rest; // ein Rest Meerwasser bleibt Meerwasser
        }
        if (bucket.Id != ItemIds.Bucket || tank.IsEmpty) return null;
        int take = System.Math.Min(BucketLiters, tank.Count);
        slots[LiquidSlot] = tank.Count > take ? tank.WithCount(tank.Count - take) : ItemStack.Empty;
        return Honey.With(Bucket(tank.Id, take), Honey.SortOf(tank));
    }
}
