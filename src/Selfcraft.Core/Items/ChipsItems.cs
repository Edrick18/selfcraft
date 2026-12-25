using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Gegenstände, Rezepte (1340–1379) und Kurztexte der Gruppe „Chips und Sonne“ (<see cref="Chips"/>).</summary>
public static class ChipsItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.Silicon, ItemIds.SiliconWafer, ItemIds.GoldWire, ItemIds.Chip, ItemIds.CircuitBoard, ItemIds.ControlBoard];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.Silicon, "silicon", "Silizium", Modern.IconTile(ItemIds.Silicon)),
        new(ItemIds.SiliconWafer, "silicon_wafer", "Siliziumscheibe", Modern.IconTile(ItemIds.SiliconWafer)),
        new(ItemIds.GoldWire, "gold_wire", "Golddraht", Modern.IconTile(ItemIds.GoldWire)),
        new(ItemIds.Chip, "chip", "Chip", Modern.IconTile(ItemIds.Chip)),
        new(ItemIds.CircuitBoard, "circuit_board", "Platine", Modern.IconTile(ItemIds.CircuitBoard)),
        new(ItemIds.ControlBoard, "control_board", "Steuerplatine", Modern.IconTile(ItemIds.ControlBoard)),
    ];

    /// <summary>Elektroofen: ein Stück Quarz mit einem Stück Koks; Sägewerk: so viele Scheiben je Stück; Drahtzieherei: so viel Draht je Barren.</summary>
    public const double SiliconSeconds = 30, WaferSeconds = 6, GoldWireSeconds = 4;
    public const int WafersPerSilicon = 4, WirePerGold = 8, BoardsPerPlate = 2;

    /// <summary>Was die Maschinen aus den Werkstoffen der Chips machen; Teil von <see cref="Mechanics.Recipes"/>.</summary>
    public static IEnumerable<MachineRecipe> MachineRecipes()
    {
        yield return new(ContainerKind.ElectricFurnace, ItemIds.Quartz, ItemIds.Silicon, 1, SiliconSeconds, Extra: ItemIds.Coke, ExtraCount: 1);
        yield return new(ContainerKind.Sawmill, ItemIds.Silicon, ItemIds.SiliconWafer, WafersPerSilicon, WaferSeconds);
        yield return new(ContainerKind.WireDrawer, ItemIds.GoldIngot, ItemIds.GoldWire, WirePerGold, GoldWireSeconds);
    }

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort wire = ItemIds.CopperWire;
        yield return R(1340, ItemIds.Chip, 1, "##", (ItemIds.SiliconWafer, 1), (ItemIds.GoldWire, 1));
        // Träger aus Leinen, mit Fett getränkt; das Blech wird zu den Bahnen, der Draht zu den Lötstellen
        yield return R(1341, ItemIds.CircuitBoard, BoardsPerPlate, "##/##", (ItemIds.CopperPlate, 1), (wire, 2), (ItemIds.Linen, 2), (ItemIds.Tallow, 1));
        yield return R(1342, BlockIds.SolderTable, 1, "##/##", (ItemIds.IronPlate, 1), (ItemIds.Coil, 1), (Items.Recipes.AnyPlanks, 4), (wire, 2));
        // den Automaten gibt es erst nach dem ersten Löten von Hand
        yield return R(1343, BlockIds.SolderRobot, 1, "#_#/###/_#_", (ItemIds.ControlBoard, 1), (ItemIds.ControlBoard, 1), (ItemIds.SteelPlate, 2), (BlockIds.ElectricMotor, 1), (ItemIds.SteelPlate, 2), (ItemIds.Coil, 1));
        yield return R(1344, BlockIds.SolarPanel, 1, "##/##", (ItemIds.Glass, 2), (ItemIds.SiliconWafer, 6), (wire, 3), (ItemIds.IronPlate, 2));
        yield return R(1345, BlockIds.Transformer, 1, "###/###", (BlockIds.Insulator, 1), (ItemIds.Tallow, 2), (BlockIds.Insulator, 1), (ItemIds.Coil, 2), (ItemIds.IronPlate, 4), (ItemIds.Coil, 2));
    }

    /// <summary>Was Lötplatz und Lötautomat machen, fürs Nachschlagen.</summary>
    public static IEnumerable<ProcessRecipe> Processes()
    {
        ushort tin = Metals.Ingot(Metal.Tin);
        string barren = $"Ein Zinnbarren reicht für {Soldering.PointsPerIngot / Soldering.PointsPerBoard} Platinen.";
        yield return new ProcessRecipe(ContainerKind.SolderTable, ItemIds.CircuitBoard, ItemIds.ControlBoard, Needs: tin,
            Note: $"Von Hand: Platine, Chips und Zinn auflegen, dann mit Linksklick alle {Soldering.Pads.Length} Lötstellen setzen. {barren} Braucht {Chips.SolderTableWatts:0} W Strom.",
            Extra: ItemIds.Chip, ExtraCount: Soldering.ChipsPerBoard);
        yield return new ProcessRecipe(ContainerKind.SolderRobot, ItemIds.CircuitBoard, ItemIds.ControlBoard, Needs: tin,
            Note: $"Von allein, {Chips.RobotSeconds:0} s je Platine bei vollem Strom ({Chips.SolderRobotWatts:0} W). {barren}",
            Extra: ItemIds.Chip, ExtraCount: Soldering.ChipsPerBoard);
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.Silicon => "Im Elektroofen aus Quarz und Koks geschmolzen, für Siliziumscheiben",
        ItemIds.SiliconWafer => $"Silizium, im Sägewerk in {WafersPerSilicon} Scheiben geschnitten, für Chips und Solarzellen",
        ItemIds.GoldWire => "Goldbarren, in der Drahtzieherei gezogen, für Chips",
        ItemIds.Chip => "Siliziumscheibe mit Beinchen aus Golddraht, wird auf eine Platine gelötet",
        ItemIds.CircuitBoard => "Leinen mit Leiterbahnen aus Kupfer; am Lötplatz werden Chips aufgelötet",
        ItemIds.ControlBoard => "Platine mit aufgelöteten Chips, vom Lötplatz oder aus dem Lötautomaten; steckt in jedem Gerät der Moderne",
        BlockIds.SolderTable => "Tisch mit Lötkolben: Platine, Chips und Zinn auflegen und die Lötstellen von Hand setzen, braucht Strom",
        BlockIds.SolderRobot => "Lötet Steuerplatinen von allein aus Platinen, Chips und Zinn, braucht Strom",
        BlockIds.SolarPanel => $"Macht aus Sonnenlicht bis {Chips.SolarMaxWatts:0} W Strom, unter freiem Himmel",
        BlockIds.Transformer => $"An beide Enden einer Freileitung gestellt, trägt sie {Overheads.HighWatts:0} W ohne Verlust",
        _ => "",
    };
}
