using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Vintage-Treue 7, Teil 4b: Fass und Holzeimer wie in Vintage Story. Das Fass hat ein Feld für die Zutat, eines für das
/// Ergebnis und ein verstecktes für die Flüssigkeit (Stückzahl = Liter, höchstens <see cref="Liters"/>). Der Eimer fasst
/// <see cref="BucketLiters"/> Liter; ein gefüllter Eimer trägt die Liter in <see cref="ItemStack.Data"/>.
/// Löschkalk, Mörtel und Lake mischen sich sofort, alles andere braucht Zeit (<see cref="Recipe.Hours"/>), wie in Vintage Story. Die Zeit zählt nach
/// dem Kalender, also auch im Schlaf und wenn niemand in der Nähe ist (<c>GameServer.Barrel.cs</c>).
/// </summary>
public static partial class Barrels
{
    public const int Liters = 50, BucketLiters = 10;

    /// <summary>
    /// Spielstunden: Maniok wässert einen Tag (Vintage Story ebenso; roh ist er giftig). Keimen und Maischen gibt es dort nicht: Korn braucht wirklich
    /// etwa zwei Tage, bis es keimt, die Maische zwei Stunden (vorläufig, Claude).
    /// </summary>
    public const double SoakHours = 24, SproutHours = 48, MashHours = 2;

    public const int InputSlot = 0, OutputSlot = 1, LiquidSlot = 2, IceSlot = 4, SnowSlot = 5, Slots = 6; // 3 ist das Salz (Larder.BarrelSaltSlot), 4 und 5 das Eis (IceVessels)

    /// <summary>
    /// Ein Fassrezept: je Liter <paramref name="ItemsPerLiter"/> Zutaten. Entweder wird die Flüssigkeit zu einer anderen
    /// (ganz oder gar nicht, weil das Fass nur eine Flüssigkeit fasst; je Liter entstehen <paramref name="OutPerLiter"/> Liter, meist einer, bei der Tinktur zwei,
    /// siehe <see cref="CapacityOf"/>) oder es entsteht ein Gegenstand (Liter für Liter).
    /// Gelten die Mengen nicht je Liter, sondern je mehrere, zählt <paramref name="PerLiters"/>: Wird die Flüssigkeit verwandelt, reichen
    /// <paramref name="ItemsPerLiter"/> Zutaten für je angefangene so viele Liter; entsteht ein Gegenstand, verbraucht jeder Ansatz so viele Liter.
    /// <paramref name="Liquid"/> 0 heißt: im trockenen Fass. <paramref name="Hours"/> sind Spielstunden, 0 = sofort.
    /// </summary>
    public sealed record Recipe(ushort Liquid, ushort Item, int ItemsPerLiter, ushort OutLiquid, ushort OutItem, int OutPerLiter, int PerLiters = 1, double Hours = 0)
    {
        /// <summary>Was entsteht, Gegenstand oder Flüssigkeit.</summary>
        public ushort Output => OutItem != 0 ? OutItem : OutLiquid;

        /// <summary>So viele Zutaten brauchen <paramref name="liters"/> Liter.</summary>
        public int Need(int liters) => (liters + PerLiters - 1) / PerLiters * ItemsPerLiter;
    }

    /// <summary>
    /// Löschkalk und Mörtel kosten so viel wie in Vintage Story 1.22: ein Branntkalk je Liter Löschkalk, daraus mit einem Sand vier Mörtel.
    /// Dort quillt ein Liter Wasser dabei auf vier; hier gießt man das Wasser gleich ganz hinein, sonst passten nur 12 l ins Fass.
    /// </summary>
    public static readonly Recipe[] All =
    [
        new(ItemIds.WaterLiquid, ItemIds.Quicklime, 1, ItemIds.SlakedLime, 0, 1), // Löschkalk
        new(ItemIds.SlakedLime, BlockIds.Sand, 1, 0, ItemIds.Mortar, 4),          // Mörtel
        new(ItemIds.WaterLiquid, ItemIds.CassavaRaw, 1, 0, ItemIds.CassavaSoaked, 1, Hours: SoakHours), // Vintage-Treue 8, Teil 3: Maniok einweichen, 1 l je Stück
        // Getränke, Teil 3: Körner keimen lassen (1 l je 4) und aus Malz die Würze ansetzen (1 Malz je Liter, ganz oder gar nicht)
        new(ItemIds.WaterLiquid, ItemIds.Wheat, 4, 0, ItemIds.SoakedGrain, 4, Hours: SproutHours),
        new(ItemIds.WaterLiquid, ItemIds.Rye, 4, 0, ItemIds.SoakedGrain, 4, Hours: SproutHours),
        new(ItemIds.WaterLiquid, ItemIds.Rice, 4, 0, ItemIds.SoakedGrain, 4, Hours: SproutHours),
        new(ItemIds.WaterLiquid, ItemIds.Amaranth, 4, 0, ItemIds.SoakedGrain, 4, Hours: SproutHours),
        new(ItemIds.WaterLiquid, ItemIds.Malt, 1, ItemIds.WortLiquid, 0, 1, Hours: MashHours),
        .. Tanning.BarrelRecipes(), // Gerben: Kalkwasser, schwache und starke Brühe
        // Heilmittel (siehe HealingTinctures): Wodka mit Kräutern zur Tinktur, mit Honigwaben und Lavendel zum Heiltrank
        .. HealingTinctures.BarrelRecipes(),
        .. DyeItems.BarrelRecipes(), // Färben: Beize, Wasser und Farbe zum Bad, Leinen darin
        .. EarthItems.BarrelRecipes(), // Bauen mit Erde: gestampfte Erde in Löschkalk zu Kalkerde
        .. StuffItems.BarrelRecipes(), // Stoffe aus der Natur: Kompost im trockenen Fass
        .. Content.WritingPack.BarrelRecipes(), // Paket Writing: Leinenbrei
        .. Content.StudioContent.BarrelRecipes(), // ebenso: Silbersalz, Firnis
        .. Content.Chemistry.ChemistryItems.BarrelRecipes(), .. Content.GlazeIds.BarrelRecipes(), // Paket Chemistry: Borax- und Alaunlösung
        .. Content.TrophyIds.BarrelRecipes(), // Paket Deko: ausgestopfte Fische
        .. Content.DecoRoofIds.BarrelRecipes(), .. Content.DecoDaubIds.BarrelRecipes(), // Paket Deko: Strohdach verwittern lassen
        .. Content.GrainBrews.BarrelRecipes(), // Paket Handcraft: Maische aus Mehl
        .. Content.EpochPack.BarrelRecipes(), // Paket Epochs: Rohkautschuk
        .. Content.Wool.WoolRecipes.BarrelRecipes(), // Paket Wool: Wolle waschen, Filz walken
        .. Content.Herdbook.Trophies.BarrelRecipes(), // Paket Herdbook: Trophäen haltbar machen
        .. Content.LateItems.BarrelRecipes(), // Zweite Ausführungen: Titanweiß
        .. Content.PantryRules.BarrelRecipes(), // Paket Pantry: Kaffee waschen, Essiggemüse, kandierte Früchte
        .. Content.SoapWorks.BarrelRecipes(), // Paket Dyeing: Lauge aus Asche und Soda
    ];

    /// <summary>
    /// Zwei Flüssigkeiten, die sich mischen: Gießt man <paramref name="Pour"/> aus dem Eimer in ein Fass mit <paramref name="Tank"/>, wird die
    /// ganze Flüssigkeit im Fass zu <paramref name="Out"/>, je Liter braucht es <paramref name="PerLiter"/> Liter aus dem Eimer, und es entstehen
    /// <paramref name="OutPerLiter"/>. Es muss für alles reichen (ein Eimer fasst <see cref="BucketLiters"/>), denn das Fass fasst nur eine Flüssigkeit.
    /// </summary>
    public sealed record Blend(ushort Tank, ushort Pour, ushort Out, int PerLiter, int OutPerLiter = 1);

    /// <summary>Alle Mischungen von Eimer und Fass (Honig in Kräutertinktur, Wasser und Löschkalk zu Kalkwasser).</summary>
    public static readonly Blend[] Blends = [.. HealingTinctures.Blends(), .. Tanning.Blends()];

    /// <summary>Wie viele Liter aus dem Eimer es braucht, um die Flüssigkeit im Fass mit <paramref name="carried"/> zu mischen; 0, wenn die beiden sich nicht mischen.</summary>
    public static int BlendNeed(ItemStack tank, ushort carried) =>
        tank.IsEmpty || Array.Find(Blends, b => b.Tank == tank.Id && b.Pour == carried) is not { } blend ? 0 : tank.Count * blend.PerLiter;

    /// <summary>Das Rezept für diese Flüssigkeit (0 = trockenes Fass) und Zutat, oder null.</summary>
    public static Recipe? For(ushort liquid, ushort item) => item == 0 ? null : Array.Find(All, r => r.Liquid == liquid && Takes(r, item)) ?? Content.Wardrobe.Bath(liquid, item); // zuletzt: Leinenkleider färben

    /// <summary>Ist das die Zutat? Mörtel nimmt Sand jeder Sorte.</summary>
    private static bool Takes(Recipe r, ushort item) => r.Item == item || r.Item == BlockIds.Sand && MoreSands.IsSand(item);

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

    public static bool IsIngredient(ushort item) => item != 0 && (All.Any(r => Takes(r, item)) || Content.Wardrobe.Carries(item));

    /// <summary>
    /// So viele Stück dieser Zutat fasst das Fass: einen Stapel. Reichte der nicht einmal für einen Eimer voll (Honigwaben in der Honigtinktur), so viele, wie ein volles
    /// Fass braucht, höchstens <see cref="ItemStack.MaxStack"/>. Denn eine Flüssigkeit wird nur ganz verwandelt.
    /// </summary>
    public static int InputRoom(ushort item)
    {
        int stack = ItemRegistry.MaxStack(item), room = stack;
        foreach (var r in All)
            if (Takes(r, item) && r.OutLiquid != 0 && r.Need(BucketLiters) > stack) room = System.Math.Max(room, System.Math.Min(ItemStack.MaxStack, r.Need(Liters)));
        return room;
    }

    public static bool IsLiquid(ushort id) => id is ItemIds.WaterLiquid or ItemIds.SlakedLime or ItemIds.MilkLiquid or ItemIds.TanLiquid or ItemIds.BrineLiquid
                                              or ItemIds.LimeWater or ItemIds.WeakTan
                                              || Drinks.ByLiquid(id) is not null || HealingTinctures.ByLiquid(id) is not null || DyeItems.KindOf(id) == DyeItemKind.Bath
                                              || Content.Chemistry.ChemistryItems.IsLiquid(id) || id is Content.GlazeIds.PinkBath or Content.DyeingIds.Lye or Content.DyeingIds.SoapMass;

    public static bool IsBucket(ushort id) => id is ItemIds.Bucket or ItemIds.BucketWater or ItemIds.BucketSlakedLime or ItemIds.BucketMilk
                                              or ItemIds.BucketTan or ItemIds.BucketBrine or ItemIds.BucketLimeWater or ItemIds.BucketWeakTan || Drinks.ByBucket(id) is not null || HealingTinctures.ByBucket(id) is not null
                                              || DyeItems.KindOf(id) == DyeItemKind.Bucket || Content.Chemistry.ChemistryItems.IsBucket(id) || id is Content.GlazeIds.PinkBucket or Content.DyeingIds.BucketLye or Content.DyeingIds.BucketSoap;

    /// <summary>Welche Flüssigkeit im Eimer ist (0 = leer).</summary>
    public static ushort LiquidIn(ushort bucket) => bucket switch
    {
        ItemIds.BucketWater => ItemIds.WaterLiquid,
        ItemIds.BucketSlakedLime => ItemIds.SlakedLime,
        ItemIds.BucketMilk => ItemIds.MilkLiquid,
        ItemIds.BucketTan => ItemIds.TanLiquid,
        ItemIds.BucketBrine => ItemIds.BrineLiquid,
        ItemIds.BucketLimeWater => ItemIds.LimeWater,
        ItemIds.BucketWeakTan => ItemIds.WeakTan,
        Content.GlazeIds.PinkBucket => Content.GlazeIds.PinkBath,
        Content.DyeingIds.BucketLye => Content.DyeingIds.Lye,
        Content.DyeingIds.BucketSoap => Content.DyeingIds.SoapMass,
        _ when DyeItems.KindOf(bucket) == DyeItemKind.Bucket => ItemIds.DyeBathOf(DyeItems.DyeIn(bucket)),
        _ when Content.Chemistry.ChemistryItems.IsBucket(bucket) => Content.Chemistry.ChemistryItems.LiquidOf(bucket),
        _ => Drinks.ByBucket(bucket)?.Liquid ?? HealingTinctures.ByBucket(bucket)?.Liquid ?? 0,
    };

    public static int LitersIn(ItemStack bucket) => LiquidIn(bucket.Id) != 0 ? System.Math.Clamp(SpoilsInBucket(bucket.Id) ? bucket.Data & MilkLiterBits : bucket.Data, 1, BucketLiters) : 0;

    /// <summary>Verdirbt diese Flüssigkeit: Milch, Säfte und Gegorenes (Vintage Story)?</summary>
    public static bool Spoils(ushort liquid) => liquid == ItemIds.MilkLiquid || Drinks.ByLiquid(liquid) is { } d && Drinks.ShelfHours(d) > 0;

    /// <summary>Der Eimer mit so einer Flüssigkeit.</summary>
    public static bool SpoilsInBucket(ushort bucket) => bucket == ItemIds.BucketMilk || Drinks.ByBucket(bucket) is { } d && Drinks.ShelfHours(d) > 0;

    /// <summary>Beim Eimer mit Verderblichem stehen die Liter in den unteren Bits, darüber, ab wann es verdorben ist (<see cref="Farming.CountBits"/>).</summary>
    public const int MilkLiterBits = 15;

    /// <summary>Derselbe Eimer mit so vielen Litern: Der Inhalt wird dabei nicht frischer, ohne einen einzigen bleibt der leere Eimer.</summary>
    public static ItemStack Left(ItemStack bucket, int liters) =>
        SpoilsInBucket(bucket.Id) && liters > 0 ? bucket with { Data = bucket.Data & ~MilkLiterBits | liters } : Bucket(LiquidIn(bucket.Id), liters);

    /// <summary>Ab wann das hier verdorben ist, im Eimer wie im Gefäß; 0 bei Unverderblichem und bei gerade Gemolkenem oder Gepresstem.</summary>
    public static int SpoilStamp(ItemStack s) => Spoils(s.Id) || SpoilsInBucket(s.Id) ? s.Data & ~MilkLiterBits : 0;

    /// <summary>So viele Liter aus diesem Gefäß in einen Eimer: Verderbliches nimmt seine Frist mit.</summary>
    public static ItemStack Drawn(ItemStack tank, int liters) => Bucket(tank.Id, liters) is var b && SpoilsInBucket(b.Id) ? b with { Data = SpoilStamp(tank) | b.Data } : b;

    /// <summary>Was im Gefäß steht, wenn aus dem Eimer so viele Liter dazukommen: Bei Verderblichem zählt das Mittel der Fristen nach Litern.</summary>
    public static ItemStack Filled(ItemStack tank, ItemStack bucket, int liters)
    {
        int had = tank.IsEmpty ? 0 : tank.Count;
        int stamp = !SpoilsInBucket(bucket.Id) ? 0 : had == 0 ? SpoilStamp(bucket)
            : Farming.MergedData(bucket with { Count = had, Data = SpoilStamp(tank) }, bucket with { Count = liters, Data = SpoilStamp(bucket) }) & ~MilkLiterBits;
        return Honey.With(new ItemStack(LiquidIn(bucket.Id), had + liters, stamp), Honey.Poured(tank, bucket));
    }

    /// <summary>Eimer mit so vielen Litern dieser Flüssigkeit (0 Liter = leerer Eimer).</summary>
    public static ItemStack Bucket(ushort liquid, int liters) => liters <= 0 || liquid == 0
        ? new ItemStack(ItemIds.Bucket, 1)
        : new ItemStack(liquid switch
        {
            ItemIds.SlakedLime => ItemIds.BucketSlakedLime,
            ItemIds.MilkLiquid => ItemIds.BucketMilk,
            ItemIds.TanLiquid => ItemIds.BucketTan,
            ItemIds.BrineLiquid => ItemIds.BucketBrine,
            ItemIds.LimeWater => ItemIds.BucketLimeWater,
            ItemIds.WeakTan => ItemIds.BucketWeakTan,
            Content.GlazeIds.PinkBath => Content.GlazeIds.PinkBucket,
            Content.DyeingIds.Lye => Content.DyeingIds.BucketLye,
            Content.DyeingIds.SoapMass => Content.DyeingIds.BucketSoap,
            _ when DyeItems.KindOf(liquid) == DyeItemKind.Bath => ItemIds.BucketDyeOf(DyeItems.DyeIn(liquid)),
            _ when Content.Chemistry.ChemistryItems.IsLiquid(liquid) => Content.Chemistry.ChemistryItems.BucketOf(liquid),
            _ => Drinks.ByLiquid(liquid)?.Bucket ?? HealingTinctures.ByLiquid(liquid)?.Bucket ?? ItemIds.BucketWater,
        }, 1, System.Math.Min(liters, BucketLiters));

    /// <summary>Name mitten im Satz („10 l schwache Gerbbrühe“).</summary>
    public static string LiquidName(ushort liquid) => liquid switch
    {
        ItemIds.WaterLiquid => "Wasser",
        ItemIds.SlakedLime => "Löschkalk",
        ItemIds.MilkLiquid => "Milch",
        ItemIds.TanLiquid => "starke Gerbbrühe",
        ItemIds.WeakTan => "schwache Gerbbrühe",
        ItemIds.LimeWater => "Kalkwasser",
        ItemIds.BrineLiquid => "Lake",
        Content.GlazeIds.PinkBath => "Färbebad in Rosa",
        Content.DyeingIds.Lye => "Lauge",
        Content.DyeingIds.SoapMass => "Seifenmasse",
        _ when DyeItems.KindOf(liquid) == DyeItemKind.Bath => DyeItems.BathName(DyeItems.DyeIn(liquid)),
        _ when Content.Chemistry.ChemistryItems.IsLiquid(liquid) => Content.Chemistry.ChemistryItems.LiquidName(liquid)!,
        _ => Drinks.ByLiquid(liquid)?.Name ?? HealingTinctures.ByLiquid(liquid)?.Name ?? "",
    };

    /// <summary>
    /// Mischt, was ohne Wartezeit geht, so viel wie möglich. Gibt zurück, ob sich etwas geändert hat. Solange Eis im Fass liegt, geschieht nichts.
    /// Was Zeit braucht (<see cref="Recipe.Hours"/>), wandelt am Ende <see cref="Convert"/> um.
    /// </summary>
    public static bool Mix(ItemStack[] slots) =>
        !IceVessels.HasIce(slots, IceVessels.Barrel) && For(slots[LiquidSlot].Id, slots[InputSlot].Id) is { Hours: 0 } && Convert(slots);

    /// <summary>Honig in Kräutertinktur, Wasser in Löschkalk und was sich sonst mischt: die ganze Flüssigkeit im Fass wechselt, der Rest bleibt im Eimer; null, wenn es nicht geht.</summary>
    private static ItemStack? Blended(ItemStack[] slots, ItemStack tank, ItemStack bucket, ushort carried)
    {
        int need = BlendNeed(tank, carried);
        if (need == 0 || LitersIn(bucket) < need) return null;
        var blend = Array.Find(Blends, b => b.Tank == tank.Id && b.Pour == carried)!;
        if (tank.Count * blend.OutPerLiter > Liters) return null;
        slots[LiquidSlot] = new ItemStack(blend.Out, tank.Count * blend.OutPerLiter);
        return Honey.With(Bucket(carried, LitersIn(bucket) - need), Honey.SortOf(bucket));
    }

    /// <summary>
    /// Eimer am Fass: ein voller Eimer gießt hinein (gleiche Flüssigkeit oder leeres Fass, bis 50 Liter), ein leerer schöpft
    /// bis zu 10 Liter heraus, beides höchstens <paramref name="most"/> Liter (mit Strg einen). Liegt Eis darin, geht nur Wasser hinein, so viel, wie daneben
    /// Platz hat. Gibt den neuen Eimer zurück, oder null, wenn nichts geht.
    /// </summary>
    public static ItemStack? UseBucket(ItemStack[] slots, ItemStack bucket, int most = BucketLiters)
    {
        var tank = slots[LiquidSlot];
        ushort carried = LiquidIn(bucket.Id);
        if (carried != 0)
        {
            int ice = IceVessels.Pieces(slots, IceVessels.Barrel);
            if (ice > 0 && carried != ItemIds.WaterLiquid) return null;
            if (!tank.IsEmpty && tank.Id != carried) return Blended(slots, tank, bucket, carried);
            int pour = System.Math.Min(System.Math.Min(most, LitersIn(bucket)), CapacityOf(carried) - tank.Count - ice);
            if (pour <= 0) return null;
            slots[LiquidSlot] = Filled(tank, bucket, pour);
            var rest = Left(bucket, LitersIn(bucket) - pour);
            return LitersIn(rest) > 0 ? rest with { Extra = bucket.Extra } : rest; // ein Rest Meerwasser bleibt Meerwasser
        }
        if (bucket.Id != ItemIds.Bucket || tank.IsEmpty) return null;
        int take = System.Math.Min(most, tank.Count);
        slots[LiquidSlot] = tank.Count > take ? tank.WithCount(tank.Count - take) : ItemStack.Empty;
        return Honey.With(Drawn(tank, take), Honey.SortOf(tank));
    }
}
