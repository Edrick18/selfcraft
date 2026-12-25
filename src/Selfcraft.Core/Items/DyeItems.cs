using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Farbe zum Färben (3040–3049).</summary>
    public static ushort DyeOf(Dye d) => (ushort)(DyeItemsFrom + (int)d);

    /// <summary>Gefärbtes Leinen (3050–3059).</summary>
    public static ushort LinenOf(Dye d) => (ushort)(DyeItemsFrom + 10 + (int)d);

    /// <summary>Ein Liter Färbebad im Fass (3060–3069).</summary>
    public static ushort DyeBathOf(Dye d) => (ushort)(DyeItemsFrom + 20 + (int)d);

    /// <summary>Holzeimer mit Färbebad (3070–3079).</summary>
    public static ushort BucketDyeOf(Dye d) => (ushort)(DyeItemsFrom + 30 + (int)d);
}

/// <summary>Was ein Gegenstand der Gruppe „Farben“ ist, in der Reihenfolge der Kennungen.</summary>
public enum DyeItemKind : sbyte { None = -1, Paint, Linen, Bath, Bucket }

/// <summary>
/// Bauen und Einrichten, Gruppe „Farben“ (<see cref="Dyes"/>): je Farbe die Farbe selbst, damit gefärbtes Leinen, das Färbebad im Fass und der Eimer damit, Rezepte und
/// Kurztexte. Rezeptnummern 2300–2349. Eine Farbe besteht aus zwei Farbstoffen (Blüten, Beeren, Eicheln, Kohle, Asche, Kalk) und einem Klumpen Ton für die Schälchen; aus
/// zwei Farben mischt man andere. Gefärbt wird im Fass wie in Vintage Story: Wasser und Farbe geben ein Bad, darin färbt sich das Leinen. Alle Zahlen vorläufig, von Claude.
/// </summary>
public static class DyeItems
{
    /// <summary>So viele Schälchen gibt ein Rezept aus Farbstoffen, so viele eine Mischung aus zwei Farben.</summary>
    public const int PerPigment = 4, PerMix = 2;

    /// <summary>So viele Liter Wasser färbt eine Farbe (ein Eimer), und so viele Leinen färbt ein Liter.</summary>
    public const int LitersPerDye = Barrels.BucketLiters, LinenPerLiter = 1;

    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [.. Dyes.All.Select(ItemIds.DyeOf), .. Dyes.All.Select(ItemIds.LinenOf), .. Dyes.All.Select(ItemIds.DyeBathOf), .. Dyes.All.Select(ItemIds.BucketDyeOf)];

    public static DyeItemKind KindOf(ushort id) => id >= ItemIds.DyeItemsFrom && id < ItemIds.DyeItemsFrom + 4 * Dyes.Count ? (DyeItemKind)((id - ItemIds.DyeItemsFrom) / Dyes.Count) : DyeItemKind.None;

    /// <summary>Welche Farbe der Gegenstand der Gruppe hat.</summary>
    public static Dye DyeIn(ushort id) => (Dye)((id - ItemIds.DyeItemsFrom) % Dyes.Count);

    public static bool IsPaint(ushort id) => KindOf(id) == DyeItemKind.Paint;

    public static IEnumerable<ItemDef> Defs() =>
    [
        .. Dyes.All.Select(d => new ItemDef(ItemIds.DyeOf(d), "dye_" + Dyes.Key(d), Dyes.Adjective(d) + "e Farbe", Modern.IconTile(ItemIds.DyeOf(d)))),
        .. Dyes.All.Select(d => new ItemDef(ItemIds.LinenOf(d), "linen_" + Dyes.Key(d), Dyes.Adjective(d) + "es Leinen", Modern.IconTile(ItemIds.LinenOf(d)))),
        .. Dyes.All.Select(d => new ItemDef(ItemIds.DyeBathOf(d), "dye_bath_" + Dyes.Key(d), BathName(d) + " (Liter)", Modern.IconTile(ItemIds.DyeBathOf(d)))),
        .. Dyes.All.Select(d => new ItemDef(ItemIds.BucketDyeOf(d), "bucket_dye_" + Dyes.Key(d), "Eimer mit " + BathName(d), Modern.IconTile(ItemIds.BucketDyeOf(d)), Stack: 1)),
    ];

    /// <summary>„Färbebad in Rot“: passt in jeden Satz, ohne gebeugt zu werden.</summary>
    public static string BathName(Dye d) => "Färbebad in " + Dyes.Noun(d);

    // ---------------- Blumen ----------------

    public const ushort Poppy = BlockIds.Flower0, Cornflower = BlockIds.Flower0 + 1, Daisy = BlockIds.Flower0 + 2, Buttercup = BlockIds.Flower0 + 3;

    /// <summary>
    /// Blume, die man als sich selbst pflückt: zum Färben und zum Wiedereinpflanzen. Lavendel und Schafgarbe geben stattdessen ihr Heilkraut (<see cref="HealingHerbs"/>),
    /// auch das färbt.
    /// </summary>
    public static bool IsPicked(ushort block) => block is >= Poppy and <= Buttercup;

    private static string PickedColor(ushort block) => block switch { Poppy => "rote", Cornflower => "blaue", Daisy => "weiße", _ => "gelbe" };

    // ---------------- Rezepte ----------------

    /// <summary>Woraus man eine Farbe anrührt, das Früheste und Einfachste zuerst.</summary>
    private static readonly (Dye Dye, ushort Pigment)[] Pigments =
    [
        (Dye.Red, Poppy), (Dye.Red, ItemIds.RedClayBall), // Roter Ton: Ocker
        (Dye.Blue, Cornflower),
        (Dye.Yellow, Buttercup), (Dye.Yellow, ItemIds.HerbYarrow), (Dye.Yellow, ItemIds.Sunflower),
        (Dye.Purple, ItemIds.Berries), (Dye.Purple, ItemIds.HerbLavender),
        (Dye.Brown, ItemIds.OakSeed),
        (Dye.Black, ItemIds.Charcoal),
        (Dye.White, Daisy), (Dye.White, ItemIds.BoneMeal), (Dye.White, ItemIds.Lime),
        (Dye.Gray, ItemIds.WoodAsh),
    ];

    /// <summary>Die Farbstoffe zu einer Farbe; leer, wenn man sie nur mischen kann.</summary>
    public static IReadOnlyList<ushort> PigmentsOf(Dye d) => [.. Pigments.Where(p => p.Dye == d).Select(p => p.Pigment)];

    /// <summary>Was zwei Farben miteinander ergeben.</summary>
    public static readonly (Dye Dye, Dye A, Dye B)[] MixList =
    [
        (Dye.Green, Dye.Blue, Dye.Yellow), (Dye.Orange, Dye.Red, Dye.Yellow), (Dye.Purple, Dye.Red, Dye.Blue), (Dye.Gray, Dye.Black, Dye.White), (Dye.Brown, Dye.Orange, Dye.Black),
    ];

    public static IEnumerable<Recipe> Recipes() =>
    [
        .. Pigments.Select((p, i) => new Recipe(2300 + i, new ItemStack(ItemIds.DyeOf(p.Dye), PerPigment), [p.Pigment, p.Pigment, Items.Recipes.AnyClay])
        {
            // Ocker ist selbst Ton: Ohne feste Form zählte jeder Ton als roter
            Shape = p.Pigment == ItemIds.RedClayBall ? "###" : null,
        }),
        .. MixList.Select((m, i) => new Recipe(2320 + i, new ItemStack(ItemIds.DyeOf(m.Dye), PerMix), [ItemIds.DyeOf(m.A), ItemIds.DyeOf(m.B)])),
    ];

    /// <summary>Im Fass: Wasser und Farbe zum Bad, Bad und Leinen zu gefärbtem Leinen.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        .. Dyes.All.Select(d => new Barrels.Recipe(ItemIds.WaterLiquid, ItemIds.DyeOf(d), 1, ItemIds.DyeBathOf(d), 0, 1, LitersPerDye)),
        .. Dyes.All.Select(d => new Barrels.Recipe(ItemIds.DyeBathOf(d), ItemIds.Linen, LinenPerLiter, 0, ItemIds.LinenOf(d), LinenPerLiter)),
    ];

    // ---------------- Kurztexte ----------------

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id)
    {
        if (IsPicked(id)) return $"Auf Wiesen und am Waldrand pflücken, mit der Hand oder dem Messer; zwei geben mit Ton {PerPigment} Schälchen {PickedColor(id)} Farbe. Auf Erde oder Gras kann man sie wieder einpflanzen";
        return KindOf(id) switch
        {
            DyeItemKind.Paint => $"Zwei Farbstoffe und ein Klumpen Ton für die Schälchen, oder zwei Farben gemischt. Färbt im Fass Leinen, im Raster weißen Kalkputz und streicht mit Rechtsklick Putz und Fachwerk",
            DyeItemKind.Linen => $"Leinen im Fass färben: eine Farbe auf {LitersPerDye} l Wasser, dann das Leinen ins Feld „Zutat“, je Liter {LinenPerLiter}. Für alles, was bunt bezogen wird",
            _ => "",
        };
    }
}
