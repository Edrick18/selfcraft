using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Gegenstände, Rezepte (1420–1459) und Kurztexte der Gruppe „Hof von allein“ (<see cref="Estate"/>).</summary>
public static class EstateItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [];

    public static IEnumerable<ItemDef> Defs() =>
    [
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort wire = ItemIds.CopperWire, cu = ItemIds.CopperPlate, fe = ItemIds.IronPlate, st = ItemIds.SteelPlate, board = ItemIds.ControlBoard, motor = BlockIds.ElectricMotor;
        // Schienen für einen ganzen Acker sollen nicht mehr kosten als das Portal
        yield return R(1420, BlockIds.FieldRail, 16, "###", (fe, 2), (Items.Recipes.AnyBoard, 8), (wire, 1));
        yield return R(1421, BlockIds.FieldGantry, 1, "###/###", (board, 1), (motor, 2), (wire, 6), (st, 8), (ItemIds.CastIronGear, 2), (ItemIds.CastIronPipe, 2));
        yield return R(1422, BlockIds.ClimateUnit, 1, "###/##", (board, 1), (motor, 1), (cu, 4), (st, 4), (ItemIds.CastIronPipe, 2));
        yield return R(1423, BlockIds.PlantingSoil, 2, "##/##", (Soil.Dirt(Soil.Tiers - 1), 2), (ItemIds.Fertilizer, 2), (ItemIds.Charcoal, 2), (ItemIds.BoneMeal, 1));
        // wie in Vintage Story: aus Kompost, Holzkohle und Knochenmehl wird ein Block reiche Erde (80 %)
        yield return R(4117, Soil.Dirt(Soil.Tiers - 1), 1, "###/###/###", (ItemIds.Compost, 4), (ItemIds.BoneMeal, 2), (ItemIds.Compost, 4),
            (ItemIds.BoneMeal, 2), (ItemIds.Charcoal, 8), (ItemIds.BoneMeal, 2), (ItemIds.Compost, 4), (ItemIds.BoneMeal, 2), (ItemIds.Compost, 4));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        BlockIds.PlantingSoil => $"Aus der besten Erde ({Soil.Percent(Soil.Tiers - 1)} %), Kompost, Holzkohle und Knochenmehl gemischt; mit der Hacke wird sie zu Acker, der mit Dünger bis {Nutrients.MadeMax:0} % trägt",
        BlockIds.FieldRail => "Liegt links und rechts vom Acker und trägt das Ernte-Portal; leitet Strom",
        BlockIds.FieldGantry => $"Gehört auf eine Feldschiene; erntet, sät und düngt allein, braucht {Estate.DriveWatts:0} W beim Fahren",
        BlockIds.ClimateUnit => $"An der Wand oder am Boden; hält einen geschlossenen Raum auf {Estate.MinTarget} bis {Estate.MaxTarget} °C, braucht bis {Estate.ClimateMaxWatts:0} W",
        _ => "",
    };
}
