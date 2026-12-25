using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Ausrüstung (Outfit): 2520–2559
    public const ushort OreScanner = OutfitItemsFrom, Headlamp = OutfitItemsFrom + 1, AirHarpoon = OutfitItemsFrom + 2, Harpoon = OutfitItemsFrom + 3,
        DartRifle = OutfitItemsFrom + 4, SleepDart = OutfitItemsFrom + 5, GelPad = OutfitItemsFrom + 6, CoolPad = OutfitItemsFrom + 7,
        SprayBandage = OutfitItemsFrom + 8;

    /// <summary>
    /// Kein Gegenstand, nur ein Zeichen für andere Spieler: So steht die leuchtende Stirnlampe in dem, was sie von einer Figur sehen
    /// (<see cref="Outfit.WornId"/>).
    /// </summary>
    public const ushort HeadlampLit = OutfitItemsFrom + 39;
}

/// <summary>Gegenstände, Rezepte (1500–1539) und Kurztexte der Gruppe „Ausrüstung“ (<see cref="Outfit"/>). Mengen und Werte vorläufig.</summary>
public static class OutfitItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids =
    [
        ItemIds.OreScanner, ItemIds.Headlamp, ItemIds.AirHarpoon, ItemIds.Harpoon, ItemIds.DartRifle, ItemIds.SleepDart, ItemIds.GelPad, ItemIds.CoolPad,
        ItemIds.SprayBandage,
    ];

    /// <summary>Die Geräte der Gruppe mit Akku; geladen werden sie in der Ladestation wie die Elektrowerkzeuge.</summary>
    public static bool IsPowered(ushort id) => id is ItemIds.OreScanner or ItemIds.Headlamp or ItemIds.AirHarpoon or ItemIds.DartRifle;

    /// <summary>Wofür eine volle Ladung reicht, für die Wertetabelle; null bei den Elektrowerkzeugen (sie zählen Schläge).</summary>
    public static string? ChargeText(ushort id) => id switch
    {
        ItemIds.OreScanner => $"{Outfit.ScannerCharge - 1} Pings",
        ItemIds.Headlamp => $"{(Outfit.HeadlampCharge - 1) / Outfit.HeadlampDrain / 60:0} Minuten Licht",
        _ => Hunting.LauncherOf(id) is { Powered: true } l ? $"{(l.Durability - 1) / l.ShotCharge} Schüsse" : null,
    };

    private static int Icon(ushort id) => Modern.IconTile(id);

    private static ItemDef Gun(ushort id, string key, string name) =>
        new(id, key, name, Icon(id), Tool: new(ToolKind.Crossbow, 1f, Hunting.LauncherOf(id)!.Durability, 1));

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.OreScanner, "ore_scanner", "Erzscanner", Icon(ItemIds.OreScanner)) { Charge = Outfit.ScannerCharge },
        new(ItemIds.Headlamp, "headlamp", "Stirnlampe", Icon(ItemIds.Headlamp)) { Charge = Outfit.HeadlampCharge },
        Gun(ItemIds.AirHarpoon, "air_harpoon", "Druckluftharpune"),
        new(ItemIds.Harpoon, "harpoon", "Harpune", Icon(ItemIds.Harpoon), Stack: 16),
        Gun(ItemIds.DartRifle, "dart_rifle", "Betäubungsgewehr"),
        new(ItemIds.SleepDart, "sleep_dart", "Betäubungspfeil", Icon(ItemIds.SleepDart)),
        // Strom: Die Kompresse ist erst etwas wert, wenn sie im Kühlschrank durchgekühlt ist, und draußen verdirbt sie schnell (docs/Heilmittel-Zahlen.md)
        new(ItemIds.GelPad, "gel_pad", "Gelkompresse", Icon(ItemIds.GelPad), Stack: 8),
        new(ItemIds.CoolPad, "cool_poultice", "Kühlkompresse", Icon(ItemIds.CoolPad), Stack: 8,
            Heal: new HealInfo(Instant: 6.3f, Over: 7.5f, Seconds: 14, UseSeconds: 2.1f, Epoch: Epoch.Electric)),
        // Moderne: heilt nicht mehr als die Kompresse (mehr als das Grundleben soll nichts heilen), aber sie hält, und ihr Nebel hilft allen, die nahe stehen
        new(ItemIds.SprayBandage, "spray_bandage", "Sprühverband", Icon(ItemIds.SprayBandage),
            Heal: new HealInfo(Instant: 7, Over: 7.5f, Seconds: 14, UseSeconds: 2.3f, Uses: Outfit.SprayUses, Epoch: Epoch.Modern)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort st = ItemIds.SteelPlate, wire = ItemIds.CopperWire, coil = ItemIds.Coil, glass = ItemIds.Glass, board = ItemIds.ControlBoard,
            tin = Metals.Ingot(Metal.Tin), planks = Items.Recipes.AnyPlanks, linen = ItemIds.Linen, feather = ItemIds.Feather, bulb = ElectricLamps.Kinds[0].First;
        yield return R(1500, ItemIds.OreScanner, 1, "###/_#_", (glass, 1), (board, 1), (coil, 2), (st, 2));
        yield return R(1501, ItemIds.Headlamp, 1, "#/#/#", (ItemIds.Leather, 1), (board, 1), (glass, 1));
        // 1502 und 1504 (Druckluftharpune, Betäubungsgewehr) entstehen jetzt auf der Waffenbank (Bowyer.Plans)
        yield return R(1503, ItemIds.Harpoon, 1, "##", (st, 1), (ItemIds.Stick, 1));
        yield return R(1505, ItemIds.SleepDart, 4, "#/#/#", (feather, 2), (ItemIds.HerbLavender, 4), (glass, 1));
        // Verbände, in ein Gelee aus Honig und Kräutern gelegt; fertig werden sie im Kühlschrank
        yield return R(1506, ItemIds.GelPad, 2, "###/_#_", (ItemIds.HerbYarrow, 6), (ItemIds.Honeycomb, 2), (ItemIds.HerbLavender, 2), (ItemIds.SterileBandage, 2));
        // die Dose, darin Verbandstoff für sechs Anwendungen
        yield return R(1507, ItemIds.SprayBandage, 1, "#_/##/#_", (glass, 1), (st, 1), (ItemIds.Beeswax, 4), (ItemIds.SterileBandage, Outfit.SprayUses));
        yield return R(1508, BlockIds.HeatBed, 1, "##/##", (linen, 6), (wire, 6), (planks, 4), (coil, 1));
        yield return R(1509, BlockIds.ComfortBed, 1, "###/###", (linen, 6), (board, 1), (bulb, 1), (st, 4), (BlockIds.ElectricMotor, 1), (planks, 3));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.OreScanner => $"Rechtsklick schickt einen Ping in Blickrichtung. Der Schirm zeigt ungefähr, wo im Umkreis von {OreScan.Range} Blöcken Erz liegt. "
                              + "Wie weit oben oder unten, sagt er nicht. Lädt in der Ladestation.",
        ItemIds.Headlamp => "Kommt ins eigene Feld „Stirn“, auch zu Mütze oder Helm. Leuchtet dorthin, wohin du schaust, und hält Monster ab wie eine Lampe in der Hand. "
                            + "F schaltet sie ein und aus. Lädt in der Ladestation.",
        ItemIds.AirHarpoon => "Schießt eine Harpune an der Leine und holt das getroffene Tier heran. Die Harpune kommt immer zurück. Rechte Maustaste halten: laden, Rechtsklick: schießen. "
                              + "Lädt in der Ladestation.",
        ItemIds.Harpoon => "Für die Druckluftharpune. Eine genügt: Sie hängt an der Leine und kommt zurück.",
        ItemIds.DartRifle => "Lässt Tiere einschlafen, statt sie zu töten. Ein schlafendes Tier nimmst du mit Rechtsklick an das Seil und ziehst es nach Hause. Lädt in der Ladestation.",
        ItemIds.SleepDart => "Für das Betäubungsgewehr. Monster schlafen davon nicht ein.",
        ItemIds.GelPad => $"Muss im Kühlschrank mit Strom {Outfit.GelHours:0} Stunden durchkühlen, dann ist sie eine Kühlkompresse; in der Gefriertruhe geht es schneller. So hilft sie noch nicht.",
        ItemIds.CoolPad => "Eine Gelkompresse, die im Kühlschrank kalt geworden ist. Im Kühlschrank hält sie wochenlang, draußen gut einen Tag.",
        ItemIds.SprayBandage => $"Hält {Outfit.SprayUses} Anwendungen und verdirbt nie. Der Nebel hilft dir und allen Mitspielern, die höchstens {Outfit.SprayRange:0} Blöcke entfernt stehen.",
        BlockIds.HeatBed => $"Mit Strom ({Outfit.HeatBedWatts:0} W, nur in der Nacht) wärmt die Decke um {Outfit.HeatedWarmth:0} °C: Darin schläfst du auch durchgefroren und im Winter ein. "
                            + "Ohne Strom ist es ein gewöhnliches Bett.",
        BlockIds.ComfortBed => $"Mit Strom liegt es nachts flach und die Leselampe brennt. In der Dämmerung klingelt der Wecker für alle Schläfer im Umkreis von {Outfit.AlarmRange:0} Blöcken, und die Lehne fährt hoch.",
        _ => "",
    };
}
