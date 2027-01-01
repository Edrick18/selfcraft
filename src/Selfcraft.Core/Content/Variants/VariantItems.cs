using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;
using T = Selfcraft.Core.Content.VariantTiles;

namespace Selfcraft.Core.Content;

/// <summary>Gegenstände, Rezepte und Kurztexte der Gruppe „Ausführungen“ (<see cref="VariantIds"/>). Mengen und Werte vorläufig (Entwurf von Claude).</summary>
public static class VariantItems
{
    public static IEnumerable<ItemDef> Defs() =>
    [
        new(VariantIds.CopperPot, "copper_pot", "Kupfertopf", T.Tile(T.Copper)),
        new(VariantIds.IronPot, "iron_pot", "Gusseisentopf", T.Tile(T.CastIron)),
        new(VariantIds.PressurePot, "pressure_pot", "Schnellkochtopf", T.Tile(T.Steel)),
        .. Bags.More.Select(b => new ItemDef(b.Id, b.Key, b.Name, T.Tile(VariantBags.TileOf(b.Id)))),
        new(VariantIds.CopperCan, "copper_can", "Kupferkanne", T.Tile(T.Copper)),
        new(VariantIds.CopperCanFull, "copper_can_full", "Gefüllte Kupferkanne", T.Tile(T.Copper)),
        new(VariantIds.TinCan, "tin_can", "Blechkanne", T.Tile(T.Zinc)),
        new(VariantIds.TinCanFull, "tin_can_full", "Gefüllte Blechkanne", T.Tile(T.Zinc)),
        new(VariantIds.Sprayer, "garden_sprayer", "Drucksprüher", T.Tile(T.Spray)),
        new(VariantIds.SprayerFull, "garden_sprayer_full", "Gefüllter Drucksprüher", T.Tile(T.Spray)),
        Rod(VariantIds.PoleRod, "pole_rod", T.Bronze),
        Rod(VariantIds.WinchRod, "winch_rod", T.CastIron),
        Rod(VariantIds.PowerRod, "power_rod", T.Glassfibre),
        Rod(VariantIds.CarbonRod, "carbon_rod", T.Carbon),
    ];

    private static ItemDef Rod(ushort id, string key, int tile) =>
        new(id, key, Angling.RodOf(id)!.Name, T.Tile(tile), Tool: new(ToolKind.None, 1, Angling.RodOf(id)!.Uses, ItemRegistry.FistDamage));

    // ---------------- Stapel ----------------

    public static IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [VariantIds.CopperCan, VariantIds.CopperCanFull, VariantIds.TinCan, VariantIds.TinCanFull, VariantIds.Sprayer, VariantIds.SprayerFull]), // wie die Kanne aus Ton
        (4, [VariantIds.Amphora, VariantIds.HandPump]), // wie Vorratsgefäß und Brunnen
        (8, [VariantIds.CopperPot, VariantIds.IronPot, VariantIds.PressurePot]), // wie der Kochtopf
        (16, [VariantIds.Brazier, VariantIds.FanHeater, VariantIds.Thermometer, VariantIds.WeatherVane]),
    ];

    public static IEnumerable<ushort> WholeStacks() =>
    [
        VariantIds.BoundChest, VariantIds.DrawerCabinet, VariantIds.Locker, // wie Truhe und Schrank
        VariantIds.FoldingStool, VariantIds.RockingChair, VariantIds.BarStool, VariantIds.BeanBag, VariantIds.TripodTable, VariantIds.GlassTable, // wie die anderen Möbel
    ];

    // ---------------- Rezepte ----------------

    private static Recipe R(int id, ushort output, string shape, params (ushort Item, int Count)[] parts) => R(id, output, ToolKind.None, shape, parts);

    private static Recipe R(int id, ushort output, ToolKind tool, string shape, params (ushort Item, int Count)[] parts) => tool == ToolKind.None
        ? new(VariantIds.FirstRecipe + id, new ItemStack(output, 1), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] }
        : new(VariantIds.FirstRecipe + id, new ItemStack(output, 1), [.. parts.Select(p => p.Item)], tool) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

    public static IEnumerable<Recipe> Recipes()
    {
        const ToolKind hammer = ToolKind.Hammer;
        const ushort board = Grid.AnyBoard, stick = ItemIds.Stick, reed = ItemIds.ReedStalk, leather = ItemIds.Leather, linen = ItemIds.Linen, cord = ItemIds.Cordage, resin = ItemIds.Resin,
            copper = ItemIds.CopperPlate, bronze = ItemIds.BronzePlate, iron = ItemIds.IronPlate, steel = ItemIds.SteelPlate, sheet = ItemIds.StainlessSheet, rubber = EpochIds.Rubber,
            glass = ItemIds.Glass, fiber = ItemIds.SyntheticFiber, motor = BlockIds.ElectricMotor, nails = Grid.AnyNails;
        ushort bar = Metals.Ingot(Metal.Bronze), tin = Metals.Ingot(Metal.Tin), ironBar = Metals.Ingot(Metal.Iron);

        // Kochen und Gießen. Den Gusseisentopf gießt man in der Topfform
        yield return R(0, VariantIds.CopperPot, hammer, "#T#/_#_", (copper, 1), (copper, 1), (copper, 1));
        yield return R(1, VariantIds.PressurePot, hammer, "_#_/#T#/###", (LateIds.Fitting, 1), (sheet, 1), (sheet, 1), (sheet, 1), (rubber, 1), (sheet, 1));
        yield return R(4, VariantIds.CopperCan, hammer, "__#/#T#/_#_", (copper, 1), (copper, 1), (copper, 1), (copper, 1));
        yield return R(5, VariantIds.TinCan, hammer, "__#/#T#/_#_", (tin, 1), (iron, 1), (iron, 1), (iron, 1));
        yield return R(6, VariantIds.Sprayer, "_#_/###", (LateIds.Fitting, 1), (fiber, 2), (rubber, 1), (fiber, 2));

        // Taschen
        yield return R(10, VariantIds.PackBasket, "###/###/_#_", (stick, 1), (bronze, 1), (stick, 1), (reed, 4), (reed, 4), (reed, 4), (leather, 2));
        yield return R(11, VariantIds.CourierBag, "#_#/###/_#_", (leather, 1), (leather, 1), (leather, 2), (linen, 2), (leather, 2), (iron, 1));
        yield return R(12, VariantIds.TravelBag, "_#_/###/#_#", (leather, 2), (linen, 3), (linen, 3), (linen, 3), (steel, 1), (rubber, 1));
        yield return R(13, VariantIds.ToolBag, "_#_/#_#/###", (ItemIds.SteelTube, 1), (leather, 1), (leather, 1), (linen, 2), (steel, 1), (linen, 2));

        // Angeln: schräg wie in der Hand, unten links der Griff
        yield return R(16, VariantIds.PoleRod, "__#/_##/##_", (stick, 2), (stick, 2), (bronze, 1), (stick, 2), (cord, 3));
        yield return R(17, VariantIds.WinchRod, "__#/_##/###", (stick, 2), (stick, 2), (iron, 1), (stick, 2), (ironBar, 1), (cord, 4));
        yield return R(18, VariantIds.PowerRod, "_##/_##/###", (glass, 2), (resin, 2), (glass, 2), (motor, 1), (rubber, 1), (ItemIds.CopperWire, 2), (cord, 6));
        yield return R(19, VariantIds.CarbonRod, "_##/_##/##_", (fiber, 3), (resin, 2), (fiber, 3), (sheet, 1), (fiber, 2), (cord, 6)); // Kunstfaser, in Harz gebacken

        // Lager
        yield return R(22, VariantIds.Amphora, "_#_/###", (bronze, 1), (ItemIds.Rope, 1), (BlockIds.Vessel, 1), (resin, 2));
        yield return R(23, VariantIds.BoundChest, hammer, "#T#/###", (iron, 1), (iron, 1), (board, 3), (BlockIds.Chest, 1), (board, 3));
        yield return R(24, VariantIds.DrawerCabinet, ToolKind.Chisel, "#T#/###/###", (board, 3), (board, 3), (board, 3), (nails, 1), (board, 3), (board, 3), (bronze, 1), (board, 3));
        yield return R(25, VariantIds.Locker, hammer, "#T#/#_#/#_#", (steel, 1), (steel, 1), (steel, 1), (steel, 1), (steel, 1), (steel, 1));

        // Heizen und messen
        yield return R(28, VariantIds.Brazier, hammer, "#T#/_#_/#_#", (bronze, 1), (bronze, 1), (bronze, 1), (bar, 1), (bar, 1));
        yield return R(29, VariantIds.FanHeater, "###/_#_", (steel, 1), (ItemIds.Coil, 2), (steel, 1), (motor, 1));
        yield return R(30, VariantIds.Thermometer, "#/#/#", (glass, 1), (ItemIds.DyeOf(Dye.Red), 1), (board, 1)); // gefärbter Weingeist
        yield return R(31, VariantIds.WeatherVane, hammer, "##/_T/_#", (copper, 1), (iron, 1), (ironBar, 1));

        // Möbel
        yield return R(34, VariantIds.FoldingStool, "_#_/###/#_#", (leather, 1), (stick, 1), (bronze, 1), (stick, 1), (stick, 2), (stick, 2));
        yield return R(35, VariantIds.RockingChair, "#__/###/#_#", (board, 2), (board, 2), (reed, 4), (nails, 1), (stick, 3), (stick, 3));
        yield return R(36, VariantIds.BarStool, "#/#/#", (leather, 1), (ItemIds.SteelTube, 1), (steel, 1));
        yield return R(37, VariantIds.BeanBag, "_#_/###", (linen, 2), (linen, 2), (fiber, 4), (linen, 2));
        yield return R(38, VariantIds.TripodTable, hammer, "###/_T_/#_#", (bronze, 1), (bronze, 1), (bronze, 1), (bar, 1), (bar, 1));
        yield return R(39, VariantIds.GlassTable, "###/#_#", (glass, 2), (glass, 2), (glass, 2), (sheet, 1), (sheet, 1));

        // Wasser
        yield return R(42, VariantIds.HandPump, hammer, "##/#T/#_", (ItemIds.PigIron, 2), (iron, 1), (ItemIds.CastIronPipe, 2), (leather, 1));
    }

    // ---------------- Texte ----------------

    private static string Percent(double times) => $"{(times - 1) * 100:0} %";

    /// <summary>Kurztext der Blöcke im Nachschlagewerk.</summary>
    public static string Help(ushort id) => id switch
    {
        VariantIds.Amphora => $"Mit Pech gedichtet und mit Bronzedeckel verschlossen: Darin verdirbt alles um {(1 - VariantBlocks.AmphoraKeeps) * 100:0} % langsamer, nicht nur Korn. {VariantBlocks.AmphoraSlots} Fächer.",
        VariantIds.BoundChest => $"Truhe mit Eisenbändern und {VariantBlocks.BoundSlots} Fächern. Sie brennt nicht.",
        VariantIds.DrawerCabinet => $"Viele flache Schubladen mit zusammen {VariantBlocks.DrawerSlots} Fächern auf einem Block. Aus Holz, er brennt.",
        VariantIds.Locker => $"Spind aus Stahlblech mit {VariantBlocks.LockerSlots} Fächern, so viel wie eine große Truhe auf einem Block. Er brennt nicht.",
        VariantIds.Brazier => "Becken voller Glut auf drei Füßen: heizt ein Zimmer und trägt einen Topf. Es ist leicht, du stellst es dorthin, wo es kalt ist. Der Rauch muss hinaus können.",
        VariantIds.FanHeater => $"Heizt ein Zimmer ohne Rauch und ohne Brennstoff. Er zieht {VariantBlocks.HeaterWatts:0} W und schaltet sich ab, sobald es warm genug ist.",
        VariantIds.FoldingStool => "Zwei gekreuzte Rahmen und ein Sitz aus Leder.",
        VariantIds.RockingChair => "Er wippt, solange du darin sitzt, und schwingt nach, wenn du aufstehst.",
        VariantIds.BarStool => "Hoher Hocker mit Fußring. Du sitzt so hoch, dass du über die Theke siehst.",
        VariantIds.BeanBag => "Ein Sack voller weicher Flocken. Auf keinem anderen Möbel dieser Art erholst du dich so schnell.",
        VariantIds.TripodTable => "Runde Platte aus Bronze auf drei geschwungenen Beinen. Er brennt nicht.",
        VariantIds.GlassTable => "Glasplatte auf einem Gestell aus Edelstahl. Er lässt das Licht durch und brennt nicht.",
        VariantIds.HandPump => $"Holt Wasser aus dem Boden wie ein Brunnen, hat aber {VariantBlocks.PumpHolds:0} l im Rohr, und je Stunde laufen {VariantBlocks.PumpRefill:0} l nach. "
                               + "Rechtsklick mit Eimer oder Gießkanne bewegt den Schwengel. Sie braucht gewachsenen Boden, drei Blöcke tief.",
        VariantIds.Thermometer => "Die rote Säule zeigt die Luft, in der es hängt. Rechtsklick liest die Grade ab.",
        VariantIds.WeatherVane => "Der Hahn dreht sich in den Wind. Das Kreuz darunter zeigt die Himmelsrichtungen.",
        _ => "",
    };

    public static string? Source(ushort id) => id switch
    {
        VariantIds.IronPot => "Gusseisen in die Topfform gießen",
        VariantIds.CopperCan or VariantIds.TinCan or VariantIds.Sprayer => $"Am Wasser, am Brunnen oder am Hahn mit Rechtsklick füllen. Eine Füllung reicht {WaterCans.Capacity(id) / 10} Sekunden",
        VariantIds.CopperCanFull or VariantIds.TinCanFull or VariantIds.SprayerFull => "Rechte Taste halten gießt das Feld unter dem Blick und die Felder daneben. Löscht auch Feuer.",
        _ => null,
    };

    public static string? Uses(ushort id) => id switch
    {
        VariantIds.CopperPot => $"Kocht {Percent(Cookware.All[0].Speed)} schneller als der Topf aus Ton",
        VariantIds.IronPot => $"Kocht {Percent(Cookware.All[1].Speed)} schneller als der Topf aus Ton. Unter dem schweren Deckel hält sich das Essen {Percent(Cookware.All[1].Keeps)} länger",
        VariantIds.PressurePot => $"Unter Druck gart alles in der halben Zeit, und es hält sich {Percent(Cookware.All[2].Keeps)} länger",
        VariantIds.CopperCan or VariantIds.CopperCanFull => "Rechte Taste halten gießt. Die vier Felder daneben werden schneller nass als mit der Kanne aus Ton",
        VariantIds.TinCan or VariantIds.TinCanFull => "Rechte Taste halten gießt. Die breite Brause macht auch die vier Ecken ringsum nass",
        VariantIds.Sprayer or VariantIds.SprayerFull => "Rechte Taste halten sprüht: Drei mal drei Felder werden zugleich ganz nass",
        _ => VariantIds.IsRod(id) ? RodUse(id) : null,
    };

    private static string RodUse(ushort id)
    {
        var rod = Angling.RodOf(id)!;
        string how = id switch
        {
            VariantIds.PoleRod => "Lang und steif: Sie hebt kleine Fische schnell heraus, wirft aber nicht weit. Für Blinker hat sie keine Ringe",
            VariantIds.WinchRod => "Die Haspel aus Eisen fasst mehr Schnur, und sie hält mehr aus. Ohne Bremse: Zieht der Fisch zu stark, lass los",
            VariantIds.PowerRod => "Ein Motor an der Rolle holt die Schnur schneller ein als jede Hand. Mit Bremse",
            _ => "Leicht und zäh: Sie wirft am weitesten und holt schneller ein als die Rollenrute. Mit Bremse",
        };
        return $"{how}. {rod.Line:0} Blöcke Schnur";
    }
}
