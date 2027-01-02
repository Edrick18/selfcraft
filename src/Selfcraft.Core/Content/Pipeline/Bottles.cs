using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Glasflasche als Gefäß: ein Liter, von Fass, Tank, Lager und Wasser. Gerechnet wird wie mit Eimer und Krug (<see cref="Stowage.AsBucket"/>): In
/// <see cref="ItemStack.Extra"/> steht die Flüssigkeit, in <see cref="ItemStack.Data"/> die Liter und bei Verderblichem die Frist, in <see cref="ItemStack.Hue"/> die Farbe des Glases.
/// </summary>
public static class Bottles
{
    public const int Liters = 1;

    public static bool IsFull(ushort id) => id is >= PipeIds.BottleFull and <= PipeIds.BottleWine;

    public static bool Is(ushort id) => id == KilnIds.Bottle || IsFull(id);

    /// <summary>Flaschen mit Verderblichem.</summary>
    private static bool Stale(ushort id) => id is PipeIds.BottleMilk or PipeIds.BottleJuice or PipeIds.BottleWine;

    public static ushort Liquid(ItemStack s) => s.Id == PipeIds.BottleMilk ? ItemIds.MilkLiquid : IsFull(s.Id) ? (ushort)s.Extra : (ushort)0;

    public static int CountBits(ushort id) => Stale(id) ? Barrels.MilkLiterBits : 0;

    public static ushort LeftWhenSpoiled(ushort id) => Stale(id) ? KilnIds.Bottle : (ushort)0;

    public static ItemStack AsBucket(ItemStack s) => s.Id switch
    {
        PipeIds.BottleMilk => new ItemStack(ItemIds.BucketMilk, 1, s.Data, s.Extra),
        PipeIds.BottleFull => Barrels.Bucket((ushort)s.Extra, s.Data) with { Extra = s.Extra >> 16 },
        PipeIds.BottleJuice or PipeIds.BottleWine => Barrels.Bucket((ushort)s.Extra, Liters) with { Data = s.Data, Extra = s.Extra >> 16 },
        _ => new ItemStack(ItemIds.Bucket, 1),
    };

    public static ItemStack FromBucket(ItemStack bucket, byte hue)
    {
        ushort liquid = Barrels.LiquidIn(bucket.Id);
        var s = liquid == 0 ? new ItemStack(KilnIds.Bottle, 1)
            : liquid == ItemIds.MilkLiquid ? new ItemStack(PipeIds.BottleMilk, 1, bucket.Data, bucket.Extra)
            : Drinks.ByLiquid(liquid) is { } drink && Drinks.ShelfHours(drink) is > 0 and var hours
                ? new ItemStack(hours > Drinks.JuiceHours ? PipeIds.BottleWine : PipeIds.BottleJuice, 1, bucket.Data, liquid | bucket.Extra << 16)
            : new ItemStack(PipeIds.BottleFull, 1, Barrels.LitersIn(bucket), liquid | bucket.Extra << 16);
        return s with { Hue = hue };
    }

    public static ItemStack Of(ushort liquid, int liters, byte hue) => FromBucket(Barrels.Bucket(liquid, liters), hue);

    /// <summary>Name mit Inhalt; null für alles andere.</summary>
    public static string? Describe(ItemStack s, double? nowMinutes)
    {
        if (!IsFull(s.Id)) return null;
        string what = Larder.IsSeaWater(AsBucket(s)) ? "Meerwasser" : Barrels.LiquidName(Liquid(s));
        string fresh = Stale(s.Id) && nowMinutes is { } now ? Farming.FreshnessText(s, now) : "", color = Glassworks.ColorName(s.Hue);
        return $"{ItemRegistry.Get(KilnIds.Bottle).Name} ({(color.Length > 0 ? color + ", " : "")}{what}, {Liters} l{(fresh.Length > 0 ? ", " + fresh : "")})";
    }
}

/// <summary>
/// Was man am Lager füllen und ausgießen kann: Eimer, Krug und Flasche. Alle drei rechnen als Eimer (<see cref="AsBucket"/>), fassen aber verschieden viel. Welche Flüssigkeit in
/// einen Eimer passt, sagt allein <see cref="Barrels"/>: Was dort neu dazukommt, geht hier von selbst mit.
/// </summary>
public static class Scoops
{
    /// <summary>So viele Liter fasst das Gefäß; 0: keines.</summary>
    public static int Liters(ushort id) => Barrels.IsBucket(id) ? Barrels.BucketLiters : Stowage.IsJug(id) ? Stowage.JugLiters : Bottles.Is(id) ? Bottles.Liters : 0;

    public static bool Is(ItemStack s) => !s.IsEmpty && Liters(s.Id) > 0 && !(s.Id == KilnIds.Bottle && s.Data > 0); // frisch geblasen kühlt sie noch

    public static ItemStack AsBucket(ItemStack s) => Barrels.IsBucket(s.Id) ? s.WithCount(1) : Stowage.IsJug(s.Id) ? Stowage.AsBucket(s) : Bottles.AsBucket(s);

    /// <summary>Aus dem Eimer wieder das Gefäß, das <paramref name="was"/> war, mit dessen Farbe.</summary>
    public static ItemStack Back(ItemStack was, ItemStack bucket) =>
        Barrels.IsBucket(was.Id) ? bucket : Stowage.IsJug(was.Id) ? Clays.Like(was, Stowage.FromBucket(bucket)) : Bottles.FromBucket(bucket, was.Hue);

    public static bool IsEmptyOne(ItemStack s) => Is(s) && Barrels.LiquidIn(AsBucket(s).Id) == 0;
}
