using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Gruppe „Ausführungen“ im Lexikon: je Bereich eine kurze Übersicht, worin sich die Ausführungen unterscheiden. Sie steht auf der Seite, die der Bereich schon hat
/// (Kochtopf, Lager, Gießkanne, Sitzen und Tische, Räume heizen, Brunnen). Taschen und Ruten stehen dort von selbst in den Tabellen. Zahlen aus dem Code.
/// </summary>
public static class VariantPages
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static string Faster(double speed) => speed <= 1 ? "wie üblich" : $"{(speed - 1) * 100:0} % schneller";

    private static string Longer(double keeps) => keeps <= 1 ? "wie üblich" : $"{(keeps - 1) * 100:0} % länger";

    public static readonly ushort[] PotIds = [VariantIds.CopperPot, VariantIds.IronPot, VariantIds.PressurePot];

    public static LexiconPart[] Pots() =>
    [
        LexiconPart.Heading("Töpfe aus Metall"),
        LexiconPart.Table(["Topf|Zeit|kocht|das Essen hält", Row("Kochtopf", "Steinzeit", Faster(1), Longer(1)),
            .. Cookware.All.Select(p => Row(p.Name, EpochName(p.Id), Faster(p.Speed), Longer(p.Keeps)))]),
        LexiconPart.Text("Sie passen überall hin, wo ein Kochtopf hinpasst. Die fertige Mahlzeit steht weiter in ihrem Topf, und ist er leer, bekommst du ihn zurück. Den Gusseisentopf gießt du in der Topfform."),
        LexiconPart.Recipes(PotIds),
    ];

    /// <summary>Eine Zeile aus einzelnen Feldern: So wird jedes Feld für sich übersetzt, und kein Satzmuster fängt Zeilen anderer Tabellen.</summary>
    private static string Row(params string[] cells) => string.Join("|", cells);

    private static string Store(ushort id, string epoch, int slots, string special) => Row(Name(id), epoch, $"{slots}", special);

    public static readonly ushort[] StoreIds = [VariantIds.Amphora, VariantIds.BoundChest, VariantIds.DrawerCabinet, VariantIds.Locker];

    public static LexiconPart[] Stores() =>
    [
        LexiconPart.Heading("Welcher Behälter wofür"),
        LexiconPart.Table(
            "Behälter|Zeit|Fächer|besonders",
            Store(BlockIds.ReedBasket, "Steinzeit", ReedBaskets.Slots, "aus Schilf, brennt"),
            Store(BlockIds.Vessel, "Steinzeit", ContainerRules.SlotCount(ContainerKind.Vessel), "Korn hält länger"),
            Store(BlockIds.Chest, "Kupfer", ContainerRules.ChestSlots, "brennt"),
            Store(VariantIds.Amphora, EpochName(VariantIds.Amphora), VariantBlocks.AmphoraSlots, $"alles Essen verdirbt um {(1 - VariantBlocks.AmphoraKeeps) * 100:0} % langsamer"),
            Store(VariantIds.BoundChest, EpochName(VariantIds.BoundChest), VariantBlocks.BoundSlots, "brennt nicht"),
            Store(VariantIds.DrawerCabinet, EpochName(VariantIds.DrawerCabinet), VariantBlocks.DrawerSlots, "brennt"),
            Store(VariantIds.Locker, EpochName(VariantIds.Locker), VariantBlocks.LockerSlots, "brennt nicht")),
        LexiconPart.Text("Alle stehen auf einem Block und verbinden sich mit Lagerleitungen. Beschlagene Truhe, Schubladenschrank und Stahlschrank haben eine Regel wie die Truhe."),
        LexiconPart.Recipes(StoreIds),
    ];

    public static readonly ushort[] CanIds = [VariantIds.CopperCan, VariantIds.TinCan, VariantIds.Sprayer];

    public static LexiconPart CanTable() => LexiconPart.Table(
        ["Kanne|Zeit|eine Füllung reicht|die vier Felder daneben|die vier Ecken",
            .. new[] { WaterCans.Empty }.Concat(CanIds).Select(id => Row(Name(id), id == WaterCans.Empty ? "Steinzeit" : EpochName(id), $"{WaterCans.Capacity(id) / 10} Sekunden", Wet(WaterCans.Spread(id).Beside), Wet(WaterCans.Spread(id).Corner)))]);

    private static string Wet(double share) => share switch { <= 0 => "bleiben trocken", >= 1 => "sofort mit", >= 0.5 => "halb so schnell", _ => "ein Drittel so schnell" };

    public static readonly ushort[] SeatIds = [VariantIds.FoldingStool, VariantIds.RockingChair, VariantIds.BarStool, VariantIds.BeanBag];

    public static readonly ushort[] TableIds = [VariantIds.TripodTable, VariantIds.GlassTable];

    public static LexiconPart[] Seats(Func<ushort, string> rest) =>
    [
        LexiconPart.Heading("Weitere Sitzmöbel"),
        LexiconPart.Table(["Möbel|Zeit|du erholst dich|besonders",
            .. SeatIds.Select(id => Row(Name(id), EpochName(id), rest(id), id switch { VariantIds.RockingChair => "er wippt", VariantIds.BarStool => "du sitzt hoch und drehst dich frei", _ => "du drehst dich frei" }))]),
        LexiconPart.Recipes(SeatIds),
    ];

    public static LexiconPart[] Heaters() =>
    [
        LexiconPart.Heading("Wärme für ein einzelnes Zimmer"),
        LexiconPart.List(
            $"{Name(VariantIds.Brazier)} (Bronze): ein Becken voller Glut, das du dorthin stellst, wo es kalt ist. Es trägt auch einen Topf. Der Rauch muss hinaus können.",
            $"{Name(VariantIds.FanHeater)} (Strom): heizt ohne Rauch und zieht {VariantBlocks.HeaterWatts:0} W. Unter {VariantBlocks.HeaterCold:0} °C springt er an, ab {VariantBlocks.HeaterWarm:0.#} °C ruht er.",
            $"{Name(VariantIds.Thermometer)}: hängt an der Wand und zeigt die Luft im Raum. Rechtsklick liest die Grade ab."),
        LexiconPart.Recipes(VariantIds.Brazier, VariantIds.FanHeater, VariantIds.Thermometer),
    ];

    public static LexiconPart PumpText() => LexiconPart.List(
        $"Die {Name(VariantIds.HandPump)} (Industrie) steht auf demselben Boden wie ein Brunnen, braucht aber nur einen Block Platz.",
        $"Im Rohr stehen {VariantBlocks.PumpHolds:0} l, je Stunde laufen {VariantBlocks.PumpRefill:0} l nach. Rechtsklick mit Eimer oder Gießkanne bewegt den Schwengel.");

    private static string EpochName(ushort id) => VariantIds.EpochOf(id) switch
    {
        Epoch.Copper => "Kupfer", Epoch.Bronze => "Bronze", Epoch.Iron => "Eisen", Epoch.Mechanics => "Mechanik", Epoch.Industry => "Industrie", Epoch.Electric => "Strom", Epoch.Modern => "Moderne", _ => "Steinzeit",
    };
}
