using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Industrie, Gruppe „Walzwerk“ (<see cref="Rolling"/>): Gegenstände (3240–3279), Rezepte und Kurztexte. Rezeptnummern 2500–2549.</summary>
public static class RollingItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.RailProfile, ItemIds.BoilerPlate, ItemIds.SteelTube];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.RailProfile, "rail_profile", "Schienenprofil", Modern.IconTile(ItemIds.RailProfile)),
        new(ItemIds.BoilerPlate, "boiler_plate", "Kesselblech", Modern.IconTile(ItemIds.BoilerPlate)),
        new(ItemIds.SteelTube, "steel_tube", "Stahlrohr", Modern.IconTile(ItemIds.SteelTube)),
    ];

    /// <summary>Kommt das glühend aus dem Walzwerk (die Walzprodukte und Blech)? Es trägt dann seine Temperatur wie ein Barren.</summary>
    public static bool IsRolled(ushort id) =>
        id is ItemIds.RailProfile or ItemIds.BoilerPlate or ItemIds.SteelTube or ItemIds.StainlessSheet or ItemIds.BrassSheet or ItemIds.SteelRod || ToolMaterials.Of(id) is (var m, MaterialPart.Plate) && System.Array.IndexOf(Rolling.SheetMetals, m) >= 0;

    public delegate ref ItemStack SlotAt(int slot);

    /// <summary>
    /// Kalt gewordene Walzprodukte, die noch einzeln liegen, auf Stapel weiter vorn legen. <paramref name="limit"/>: wie viele Stück davon in ein Feld
    /// passen; das Feld <paramref name="keep"/> bleibt, wie es ist.
    /// </summary>
    public static void StackCooled(int slots, SlotAt at, Func<int, ushort, int> limit, int keep = -1)
    {
        for (int from = slots - 1; from > 0; from--)
        {
            ref var s = ref at(from);
            if (from == keep || s.IsEmpty || s.Data != 0 || !IsRolled(s.Id)) continue;
            for (int to = 0; to < from && !s.IsEmpty; to++)
            {
                ref var t = ref at(to);
                if (!t.SameKind(s)) continue;
                int move = System.Math.Min(s.Count, limit(to, s.Id) - t.Count);
                if (move <= 0) continue;
                t = t.WithCount(t.Count + move);
                s = s.WithCount(s.Count - move);
            }
        }
    }

    /// <summary>
    /// Das Walzwerk entsteht ganz aus dem, was Amboss, Gussform und Brenngrube hergeben, nichts davon ist gewalzt: oben die Ständer und das Handrad
    /// aus Eisen, in der Mitte zwei Walzen aus Stahl mit der Achse, unten der Ziegelsockel mit den Zahnrädern.
    /// </summary>
    public static IEnumerable<Recipe> Recipes()
    {
        ushort plate = Forging.Plate(Metal.Iron), iron = Metals.Ingot(Metal.Iron), steel = Metals.Ingot(Metal.Steel), gear = ItemIds.CastIronGear, brick = ItemIds.Brick;
        yield return new(2500, new ItemStack(Rolling.Mill, 1), [plate, iron, plate, steel, BlockIds.Axle, steel, brick, gear, brick])
            { Shape = "###/###/###", Amounts = [2, 4, 2, 3, 1, 3, 6, 2, 6] };
    }

    /// <summary>Die Programme im Nachschlagewerk, je Metall eines.</summary>
    public static IEnumerable<ProcessRecipe> Processes() => Rolling.Recipes.Select(r =>
        new ProcessRecipe(ContainerKind.RollingMill, r.Input, r.Output, r.InputCount, r.OutputCount,
            Note: $"Programm „{Rolling.Name(r.Program)}“, am Handrad gewählt. Der Barren muss mindestens {Forging.WorkableFrom(r.Metal):0} °C heiß sein. "
                  + $"Braucht {Rolling.Demand} Kraft über Achsen; {RollMotion.Seconds:0} s je Stück bei voller Kraft."));

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        Rolling.Mill => $"Walzt glühende Barren: ein Barren gibt ein Blech, {Rolling.RailsPerIngot} Schienenprofile, {Rolling.TubesPerIngot} Stahlrohre oder {Rolling.RodsPerIngot} Stahlstangen, "
                        + $"{Rolling.IngotsPerBoilerPlate} Barren geben ein Kesselblech. Zwei Blöcke hoch, die Welle geht quer hindurch, braucht {Rolling.Demand} Kraft. "
                        + "Leere Hand ans Handrad wechselt das Programm",
        ItemIds.RailProfile => $"Aus dem Walzwerk, Programm „{Rolling.Name(RollProgram.Rail)}“: {Rolling.RailsPerIngot} aus einem Eisen- oder Stahlbarren",
        ItemIds.BoilerPlate => $"Aus dem Walzwerk, Programm „{Rolling.Name(RollProgram.BoilerPlate)}“: eines aus {Rolling.IngotsPerBoilerPlate} Eisen- oder Stahlbarren",
        ItemIds.SteelTube => $"Aus dem Walzwerk, Programm „{Rolling.Name(RollProgram.Tube)}“: {Rolling.TubesPerIngot} aus einem Eisen- oder Stahlbarren",
        _ => "",
    };
}
