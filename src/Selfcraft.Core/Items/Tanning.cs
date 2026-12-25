using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Zwischenstufen der Verarbeitung (<see cref="Tanning"/>): 2572–2599, die freien Nummern hinter den Booten. Sie gehören nicht zur Moderne.</summary>
    public const ushort StageFrom = BoatItemsFrom + 12, StageTo = AnglingItemsFrom;

    public const ushort SoakedHide = StageFrom, TannedHide = StageFrom + 1, LimeWater = StageFrom + 2, BucketLimeWater = StageFrom + 3, WeakTan = StageFrom + 4,
        BucketWeakTan = StageFrom + 5, OakBark = StageFrom + 6;

    /// <summary>Die Haut nach dem Schaben am Boden.</summary>
    public const ushort ScrapedHide = 2920;
}

/// <summary>
/// Gerben wie in Vintage Story: Rohfell liegt in Kalkwasser, bis die Haare lose sind, wird am Boden geschabt, kommt erst in schwache, dann in starke Gerbbrühe
/// und ist nach gut acht Spieltagen Leder. Mengen und Zeiten der Schritte sind die des Vorbilds (Fassung 1.22.7, <c>recipes/barrel/leather</c>). Anders sind
/// zwei Zutaten, die es dort nur vereinfacht gibt: Kalkwasser kommt aus Löschkalk (gemahlener Kalkstein löst keine Haare), und statt eines ganzen Stamms gerben
/// dessen Rinde oder Eicheln. Alle Fassrezepte stehen in <see cref="Barrels.All"/>.
/// </summary>
public static class Tanning
{
    /// <summary>So viele Liter braucht eine Haut in jedem Bad: Kalkwasser, schwache und starke Brühe.</summary>
    public const int LitersPerHide = 2;

    /// <summary>Eicheln je Liter Brühe; oder ein Stück Rinde je so viele Liter. Ein Stamm gibt zwei Rinden, also zehn Liter wie im Vorbild.</summary>
    public const int AcornsPerLiter = 1, LitersPerBark = 5, BarkPerLog = 2;

    /// <summary>Spielstunden je Schritt.</summary>
    public const double LimeHours = 20, BrewHours = 24, WeakHours = 72, StrongHours = 108;

    /// <summary>So lange schabt man eine Haut am Boden mit dem Messer, in Sekunden.</summary>
    public const double ScrapeSeconds = 4;

    /// <summary>
    /// Wie viel Leder das Lederteil an dieser Stelle braucht. Ein voller Satz sind 40 wie in Vintage Story: Kopf 7, Körper 22, Beine 11.
    /// </summary>
    public static int LeatherFor(ArmorSpot spot) => spot switch
    {
        ArmorSpot.Helm => 7,
        ArmorSpot.Chest => 12,
        ArmorSpot.Shoulders => 4,
        ArmorSpot.UpperArms => 3,
        ArmorSpot.Forearms => 3,
        ArmorSpot.Thighs => 6,
        ArmorSpot.Knees => 2,
        ArmorSpot.Shins => 3,
        _ => 0, // Visier und Zier gibt es nicht aus Leder
    };

    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.LimeWater, ItemIds.Hide, 1, 0, ItemIds.SoakedHide, 1, LitersPerHide, LimeHours),
        new(ItemIds.WaterLiquid, ItemIds.OakSeed, AcornsPerLiter, ItemIds.WeakTan, 0, 1, Hours: BrewHours),
        new(ItemIds.WaterLiquid, ItemIds.OakBark, 1, ItemIds.WeakTan, 0, 1, LitersPerBark, BrewHours),
        new(ItemIds.WeakTan, ItemIds.ScrapedHide, 1, 0, ItemIds.TannedHide, 1, LitersPerHide, WeakHours),
        new(ItemIds.WeakTan, ItemIds.OakSeed, AcornsPerLiter, ItemIds.TanLiquid, 0, 1, Hours: BrewHours),
        new(ItemIds.WeakTan, ItemIds.OakBark, 1, ItemIds.TanLiquid, 0, 1, LitersPerBark, BrewHours),
        new(ItemIds.TanLiquid, ItemIds.TannedHide, 1, 0, ItemIds.Leather, 1, LitersPerHide, StrongHours),
    ];

    /// <summary>Löschkalk und Wasser geben Kalkwasser, gleich viel von beidem, egal, was zuerst im Fass ist: je Liter Löschkalk zwei Liter, also ein Kalk je Liter.</summary>
    public static IEnumerable<Barrels.Blend> Blends() =>
    [
        new(ItemIds.SlakedLime, ItemIds.WaterLiquid, ItemIds.LimeWater, 1, 2),
        new(ItemIds.WaterLiquid, ItemIds.SlakedLime, ItemIds.LimeWater, 1, 2),
    ];

    /// <summary>Wege für das Nachschlagewerk, die kein Fassrezept sind: Kalkwasser aus zwei Flüssigkeiten.</summary>
    public static IEnumerable<ProcessRecipe> Processes() =>
    [
        new ProcessRecipe(ContainerKind.Barrel, ItemIds.BucketSlakedLime, ItemIds.LimeWater, 1, 2, ItemIds.Bucket,
            $"Löschkalk aus dem Eimer in ein Fass mit gleich viel Wasser gießen, oder umgekehrt: Aus beidem zusammen wird sofort Kalkwasser. Es muss für alles im Fass reichen, auf einmal also höchstens {Barrels.BucketLiters} l und {Barrels.BucketLiters} l."),
    ];

    public static bool Is(ushort id) => id is >= ItemIds.StageFrom and < ItemIds.StageTo or ItemIds.ScrapedHide;

    /// <summary>Flüssigkeiten und Eimer, die nicht im Nachschlagewerk stehen.</summary>
    public static bool IsLiquid(ushort id) => id is ItemIds.LimeWater or ItemIds.BucketLimeWater or ItemIds.WeakTan or ItemIds.BucketWeakTan;

    /// <summary>Die Häute und die Rinde, mit eigenem Körper (<c>Models.Tannery.cs</c>).</summary>
    public static readonly ushort[] BodyIds = [ItemIds.SoakedHide, ItemIds.ScrapedHide, ItemIds.TannedHide, ItemIds.OakBark];

    /// <summary>Leder, seine Vorstufen, die Brühen und die Eimer damit.</summary>
    internal static IEnumerable<ItemDef> Defs()
    {
        yield return new ItemDef(ItemIds.Leather, "leather", "Leder", BlockRegistry.TileLeather);
        yield return new ItemDef(ItemIds.TanLiquid, "tan_liquid", "Starke Gerbbrühe (Liter)", BlockRegistry.TileTanLiquid);
        yield return new ItemDef(ItemIds.BucketTan, "bucket_tan", "Eimer mit starker Gerbbrühe", BlockRegistry.TileBucketTan, Stack: 1);
        yield return new ItemDef(ItemIds.SoakedHide, "soaked_hide", "Eingeweichte Haut", TanneryParts.Tile(TanneryParts.WetHair));
        yield return new ItemDef(ItemIds.ScrapedHide, "scraped_hide", "Geschabte Haut", TanneryParts.Tile(TanneryParts.Bare));
        yield return new ItemDef(ItemIds.TannedHide, "tanned_hide", "Angegerbte Haut", TanneryParts.Tile(TanneryParts.HalfTanned));
        yield return new ItemDef(ItemIds.OakBark, "oak_bark", "Eichenrinde", TanneryParts.Tile(TanneryParts.BarkInside));
        yield return new ItemDef(ItemIds.LimeWater, "lime_water", "Kalkwasser (Liter)", Meshing.VesselForms.Tile(Meshing.VesselForms.LimeWater));
        yield return new ItemDef(ItemIds.BucketLimeWater, "bucket_lime_water", "Eimer mit Kalkwasser", Meshing.VesselForms.Tile(Meshing.VesselForms.LimeWater), Stack: 1);
        yield return new ItemDef(ItemIds.WeakTan, "weak_tan", "Schwache Gerbbrühe (Liter)", Meshing.VesselForms.Tile(Meshing.VesselForms.WeakTan));
        yield return new ItemDef(ItemIds.BucketWeakTan, "bucket_weak_tan", "Eimer mit schwacher Gerbbrühe", Meshing.VesselForms.Tile(Meshing.VesselForms.WeakTan), Stack: 1);
    }

    /// <summary>Wozu man es braucht (<see cref="ItemCatalog.OtherUses"/>), null für alles andere.</summary>
    public static string? Use(ushort id) => id switch
    {
        ItemIds.SoakedHide => "Auf den Boden legen und mit dem Messer schaben, dann gehen Haare und Fett ab",
        _ => null,
    };

    /// <summary>Wo man es findet oder wie man es macht (<see cref="ItemCatalog.Source"/>), null für alles andere.</summary>
    public static string? Source(ushort id) => id switch
    {
        ItemIds.Leather => $"Rohfell gerben, gut acht Spieltage lang: im Fass in Kalkwasser einweichen, am Boden mit dem Messer schaben, dann erst in schwache, danach in starke Gerbbrühe legen. Die Brühe ziehst du aus Eichenrinde oder Eicheln",
        ItemIds.SoakedHide => $"Rohfell {LimeHours:0} Spielstunden in Kalkwasser legen",
        ItemIds.ScrapedHide => "Eine eingeweichte Haut auf den Boden legen und mit dem Messer schaben",
        ItemIds.TannedHide => $"Eine geschabte Haut {WeakHours / 24:0} Spieltage in schwache Gerbbrühe legen",
        ItemIds.OakBark => $"Einen Eichen- oder Akazienstamm am Boden mit dem Messer schälen: {BarkPerLog} Stück je Stamm, der Stamm bleibt liegen",
        _ => null,
    };
}
