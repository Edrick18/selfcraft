using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Industrie, Gruppe „Dampf“ (<see cref="Steam"/>): Gegenstände (3280–3319), Rezepte und Kurztexte. Rezeptnummern 2550–2599.</summary>
public static class SteamItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [];

    public static IEnumerable<ItemDef> Defs() => [];

    /// <summary>Mengen vorläufig (Claude).</summary>
    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort plate = ItemIds.BoilerPlate, tube = ItemIds.SteelTube, cu = ItemIds.CopperPlate, steel = Metals.Ingot(Metal.Steel);
        // Mantel aus Kesselblech, darin die Heizrohre, unten die gemauerte Feuerung, obenauf Kupfer für Manometer und Ventil
        yield return R(2550, BlockIds.SteamBoiler, 1, "###/###/###",
            (plate, 2), (cu, 2), (plate, 2), (plate, 1), (tube, 6), (plate, 1), (ItemIds.Brick, 4), (ItemIds.CastIronPipe, 2), (ItemIds.Brick, 4));
        // Rohr, mit Leinen und Trockengras gedämmt
        yield return R(2551, BlockIds.SteamMain, 6, "###", (ItemIds.Linen, 1), (tube, 2), (ItemIds.DryGrass, 4));
        // Oben der Zylinder aus Kesselblech am Rohr, dazwischen der Bär aus Stahl, unten die gusseisernen Ständer
        yield return R(2552, BlockIds.SteamHammer, 1, "###/_#_/#_#",
            (plate, 1), (tube, 2), (plate, 1), (steel, 6), (ItemIds.CastIronPipe, 4), (ItemIds.CastIronPipe, 4));
        yield return R(2553, BlockIds.Radiator, 1, "###", (ItemIds.CastIronPipe, 2), (tube, 1), (ItemIds.CastIronPipe, 2));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        BlockIds.SteamBoiler => $"Zwei Blöcke lang; macht aus Brennstoff und Wasser {Steam.BoilerSteam:0} Dampf und gibt ihn über Dampfleitungen ab. "
                                + "Rechtsklick öffnet die Feuerung, das Manometer zeigt den Druck",
        BlockIds.SteamMain => $"Verbindet den Dampfkessel mit Dampfmaschine, Dampfhammer, Dampfherd und Heizkörper; in jedem Stück gehen {Steam.PipeLoss:0.#} Dampf verloren",
        BlockIds.SteamHammer => $"Steht über einem Amboss und schmiedet dort jede Vorlage von allein; braucht beim Schlagen {Steam.HammerSteam:0} Dampf",
        BlockIds.Radiator => $"An der Wand oder am Boden; heizt einen geschlossenen Raum bis {Steam.RadiatorCells} Blöcke auf {Steam.RadiatorTarget:0} °C, braucht {Steam.RadiatorSteam:0} Dampf",
        _ => "",
    };
}
