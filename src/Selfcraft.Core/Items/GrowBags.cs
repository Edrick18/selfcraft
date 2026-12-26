using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Zuchtsack: gefüllt, keimfrei und beimpft, jeweils mit Holz und (eins weiter) mit Stroh. In <see cref="ItemStack.Extra"/> steht beim beimpften alles, was darin vorgeht (<see cref="GrowBags"/>).</summary>
    public const ushort GrowBagRaw = SpawnFrom + 4, GrowBag = SpawnFrom + 6, GrowBagLive = SpawnFrom + 8;
}

/// <summary>
/// Der Zuchtsack der Moderne: ein Beutel aus Kunstfaser mit Holz oder Stroh. Auf dem Dampfherd wird er keimfrei, im Regal kommt Brut hinein. Dort wächst er, solange die Luft
/// stimmt und ihn ein Beregner feucht hält. Die Zahlen stehen in <see cref="ShroomFarm"/>.
/// </summary>
public static class GrowBags
{
    /// <summary>Alle sechs, wie sie in <see cref="SpawnItems.Ids"/> stehen.</summary>
    public static readonly ushort[] Ids = [ItemIds.GrowBagRaw, ItemIds.GrowBagRaw + 1, ItemIds.GrowBag, ItemIds.GrowBag + 1, ItemIds.GrowBagLive, ItemIds.GrowBagLive + 1];

    public static bool Is(ushort id) => id is >= ItemIds.GrowBagRaw and <= ItemIds.GrowBagLive + 1;

    /// <summary>Gefüllt, aber noch nicht im Dampf gewesen.</summary>
    public static bool IsRaw(ushort id) => id is ItemIds.GrowBagRaw or ItemIds.GrowBagRaw + 1;

    /// <summary>Keimfrei: Er wartet auf Brut.</summary>
    public static bool IsSterile(ushort id) => id is ItemIds.GrowBag or ItemIds.GrowBag + 1;

    /// <summary>Beimpft.</summary>
    public static bool IsLive(ushort id) => id is ItemIds.GrowBagLive or ItemIds.GrowBagLive + 1;

    /// <summary>Mit Stroh gefüllt, sonst mit Holz.</summary>
    public static bool IsStraw(ushort id) => Is(id) && (id - ItemIds.GrowBagRaw & 1) == 1;

    public static IEnumerable<ItemDef> Defs()
    {
        for (int straw = 0; straw < 2; straw++)
        {
            string with = straw == 0 ? "Holz" : "Stroh", key = straw == 0 ? "wood" : "straw";
            int tile = ShroomTiles.Tile(ShroomTiles.Bag(straw == 1, 0));
            yield return new((ushort)(ItemIds.GrowBagRaw + straw), $"grow_bag_raw_{key}", $"Zuchtsack mit {with}", tile);
            yield return new((ushort)(ItemIds.GrowBag + straw), $"grow_bag_{key}", $"Keimfreier Zuchtsack mit {with}", tile);
            yield return new((ushort)(ItemIds.GrowBagLive + straw), $"grow_bag_live_{key}", $"Beimpfter Zuchtsack mit {with}", tile);
        }
    }

    public static IEnumerable<Recipe> Recipes() =>
    [
        new(3901, new ItemStack(ItemIds.GrowBagRaw, 1), [ItemIds.SyntheticFiber, ItemIds.Firewood]) { Shape = "#/#", Amounts = [ShroomFarm.FiberPerBag, ShroomFarm.WoodPerBag] },
        new(3902, new ItemStack(ItemIds.GrowBagRaw + 1, 1), [ItemIds.SyntheticFiber, ItemIds.DryGrass]) { Shape = "#/#", Amounts = [ShroomFarm.FiberPerBag, ShroomFarm.GrassPerBag] },
    ];

    /// <summary>Was der Dampf aus einem Sack macht, ab welcher Hitze und wie lange (<see cref="Cooking.Single"/>); null für alles andere. Es geht nur auf dem Dampfherd: Über Feuer schmilzt er.</summary>
    public static (ushort Output, double MeltPoint, double Seconds)? Steam(ushort id) =>
        IsRaw(id) ? ((ushort)(id + 2), ShroomFarm.SteamFrom, ShroomFarm.SteamSeconds) : null;

    /// <summary>Auf diesem Herd wird er keimfrei.</summary>
    public static bool Steams(StoveKind? stove) => stove is { Steam: true };

    // ---------------- Was darin vorgeht ----------------

    // Extra: Art (wie bei jeder Brut), Schübe, die noch kommen, Pilze, Minuten, die das Wasser noch reicht, und warum es steht. Data: gute Minuten seit dem Beimpfen oder Pflücken
    private const int LeftShift = 8, LeftBits = 7, FruitShift = 11, FruitBits = 15, WetShift = 15, WetBits = (1 << 13) - 1, StopShift = 28, StopBits = 3;

    private const int WetMinutes = (int)(ShroomFarm.BagWetDays * 24 * 60);

    private static ItemStack Set(ItemStack bag, int shift, int bits, int value) => bag with { Extra = bag.Extra & ~(bits << shift) | (value & bits) << shift };

    /// <summary>Passt die Art zur Füllung? Null, wenn ja; sonst, wo sie wächst.</summary>
    public static string? WhyNot(ushort bag, Mushroom kind)
    {
        bool Fits(bool straw) => kind.Diet.HasFlag(straw ? ShroomDiet.Straw : ShroomDiet.DeadWood);
        return Fits(IsStraw(bag)) ? null : Fits(!IsStraw(bag)) ? $"wächst nur im Zuchtsack mit {(IsStraw(bag) ? "Holz" : "Stroh")}" : ShroomFarm.Where(kind);
    }

    /// <summary>Brut kommt hinein. Trocken ist er noch: Das Wasser bringt der Beregner.</summary>
    public static ItemStack Plant(ushort sterile, Mushroom kind) =>
        Set(new ItemStack((ushort)(IsStraw(sterile) ? ItemIds.GrowBagLive + 1 : ItemIds.GrowBagLive), 1, 0, kind.Index + 1), LeftShift, LeftBits, ShroomFarm.BagRhythm.Flushes);

    /// <summary>Schübe, die noch kommen; der stehende zählt nicht mehr mit.</summary>
    public static int Left(ItemStack bag) => IsLive(bag.Id) ? bag.Extra >> LeftShift & LeftBits : 0;

    /// <summary>Pilze, die gerade daran stehen.</summary>
    public static int FruitsIn(ItemStack bag) => IsLive(bag.Id) ? bag.Extra >> FruitShift & FruitBits : 0;

    /// <summary>Wie nass er ist, 0 bis 1.</summary>
    public static double Moisture(ItemStack bag) => IsLive(bag.Id) ? (bag.Extra >> WetShift & WetBits) / (double)WetMinutes : 0;

    private static bool IsSpreading(ItemStack bag) => Left(bag) == ShroomFarm.BagRhythm.Flushes;

    private static int Needs(ItemStack bag) => (int)((IsSpreading(bag) ? ShroomFarm.BagRhythm.RunUp : ShroomFarm.BagRhythm.Rest) * 24 * 60);

    /// <summary>Wasser aus dem Beregner, als Anteil dessen, was hineingeht.</summary>
    public static ItemStack Water(ItemStack bag, double share) =>
        IsLive(bag.Id) ? Set(bag, WetShift, WetBits, System.Math.Min(WetMinutes, (bag.Extra >> WetShift & WetBits) + (int)System.Math.Ceiling(share * WetMinutes))) : bag;

    /// <summary>
    /// Lässt ihn so viele Minuten im Regal stehen. Es zählt nur Zeit, in der die Luft stimmt und Wasser darin ist. Dann bricht der Schub hervor und bleibt, bis ihn jemand pflückt.
    /// </summary>
    /// <param name="kept">Niemand ist in der Nähe: Was feucht war, hält der Beregner feucht.</param>
    /// <param name="luck">Wie groß der nächste Schub wird, 0 bis 1.</param>
    public static ItemStack Grow(ItemStack bag, int minutes, double temperature, bool kept, double luck)
    {
        if (!IsLive(bag.Id)) return bag;
        var air = temperature < ShroomFarm.BagColdest ? 1 : temperature > ShroomFarm.BagWarmest ? 2 : 0;
        int wet = bag.Extra >> WetShift & WetBits, good = air != 0 || FruitsIn(bag) > 0 ? 0 : kept && wet > 0 ? minutes : System.Math.Min(minutes, wet);
        bag = Set(Set(bag, StopShift, StopBits, air), WetShift, WetBits, kept ? wet : System.Math.Max(0, wet - minutes));
        if (bag.Data + good < Needs(bag)) return bag with { Data = bag.Data + good };
        var (least, most) = (ShroomFarm.BagRhythm.Least, ShroomFarm.BagRhythm.Most);
        int left = Left(bag) - 1, fruits = System.Math.Min(most, least + (int)(luck * (most - least + 1)));
        return Set(Set(bag with { Data = 0 }, LeftShift, LeftBits, left), FruitShift, FruitBits, fruits);
    }

    /// <summary>Abgepflückt: Die Ruhe beginnt, nach dem letzten Schub ist nur noch Kompost übrig.</summary>
    public static ItemStack Picked(ItemStack bag) =>
        Left(bag) == 0 ? new ItemStack(ItemIds.Compost, ShroomFarm.BagRhythm.Compost) : Set(bag with { Data = 0 }, FruitShift, FruitBits, 0);

    /// <summary>Wie dicht das Geflecht durch die Folie zu sehen ist: 0 (nichts) bis 3 (alles weiß).</summary>
    public static int WebOf(ItemStack bag) => !IsLive(bag.Id) ? 0 : bag.Extra == 0 ? 2 /* das Bild im Fach, ohne Art */ : !IsSpreading(bag) ? 3 : 1 + System.Math.Min(2, bag.Data * 3 / System.Math.Max(1, Needs(bag)));

    /// <summary>Was an ihm zu sehen ist oder im Infofeld steht, in Schritten (<see cref="SpawnItems.Look"/>).</summary>
    public static int Look(ItemStack bag) => !IsLive(bag.Id) ? 0
        : bag.Data * 20 / System.Math.Max(1, Needs(bag)) | FruitsIn(bag) << 5 | Left(bag) << 9 | (Moisture(bag) > 0 ? 1 : 0) << 12 | (bag.Extra >> StopShift & StopBits) << 13;

    /// <summary>Wie es um ihn steht, für das Infofeld (<see cref="ShroomFarm.Text"/>).</summary>
    public static ShroomInfo InfoOf(ItemStack bag)
    {
        if (!IsLive(bag.Id) || SpawnItems.KindOf(bag) is not { } kind) return default;
        if (FruitsIn(bag) is > 0 and var fruits) return new(kind.Id, ShroomStage.Bearing, 0, ShroomStop.None, (sbyte)Left(bag), (byte)fruits);
        var stops = (bag.Extra >> StopShift & StopBits) switch { 1 => ShroomStop.Cold, 2 => ShroomStop.Hot, _ => ShroomStop.None } | (Moisture(bag) > 0 ? 0 : ShroomStop.Dry);
        return new(kind.Id, IsSpreading(bag) ? ShroomStage.Spreading : ShroomStage.Resting, (Needs(bag) - bag.Data) / 1440f, stops, (sbyte)Left(bag), 0);
    }

    // ---------------- Texte ----------------

    /// <summary>Stand für den Namen im Fach, etwa „zu 40 % durchwachsen“ oder „6 Pilze, noch 2 Schübe“.</summary>
    public static IEnumerable<string> State(ItemStack bag)
    {
        if (!IsLive(bag.Id)) yield break;
        if (FruitsIn(bag) is > 0 and var fruits) yield return fruits == 1 ? "ein Pilz" : $"{fruits} Pilze";
        else if (IsSpreading(bag)) yield return $"zu {System.Math.Min(99, bag.Data * 100 / Needs(bag))} % durchwachsen";
        if (!IsSpreading(bag) && Left(bag) is > 0 and var left) yield return left == 1 ? "noch ein Schub" : $"noch {left} Schübe";
    }

    public static string? Use(ushort id) =>
        IsRaw(id) ? "Auf den Dampfherd legen: Im heißen Dampf wird er keimfrei"
        : IsSterile(id) ? $"Ins Regal stellen und eine Portion Pilzbrut hineingeben, von einer Art, die {(IsStraw(id) ? "auf Stroh" : "auf totem Holz")} wächst"
        : IsLive(id) ? $"Wächst im Regal bei {ShroomFarm.BagColdest:0} bis {ShroomFarm.BagWarmest:0} °C, solange ihn ein Beregner feucht hält. Die Pilze nimmt man mit der leeren Hand ab" : null;

    public static string? Source(ushort id) =>
        IsSterile(id) ? $"Aus dem Dampfherd: {ItemRegistry.Get((ushort)(id - 2)).Name}" : IsLive(id) ? "Entsteht im Regal: Pilzbrut in den keimfreien Zuchtsack" : null;

    public static IEnumerable<ProcessRecipe> Processes()
    {
        for (int straw = 0; straw < 2; straw++)
            yield return new ProcessRecipe(ContainerKind.Stove, (ushort)(ItemIds.GrowBagRaw + straw), (ushort)(ItemIds.GrowBag + straw), 1, 1,
                Note: $"Nur auf dem Dampfherd: je Sack {ShroomFarm.SteamSeconds:0} Sekunden im Dampf.", Place: Stoves.Kinds.First(k => k.Steam).Name, Deed: "dämpfen");
    }
}
