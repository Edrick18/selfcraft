using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

// Schöpfrad und Pochwerk: 2820–2829 (nur Blöcke, noch keine Nummer vergeben), Rezepte 1800–1809. Mengen vorläufig.
public static partial class DraftItems
{
    private static ushort[] WorksIds => [];

    private static IEnumerable<ItemDef> WorksDefs() => [];

    private static IEnumerable<Recipe> WorksRecipes()
    {
        const ushort planks = Items.Recipes.AnyPlanks, log = Items.Recipes.AnyLog;
        ushort br = Metals.Ingot(Metal.Bronze), axle = BlockIds.Axle, bowl = ItemIds.Bowl, leather = ItemIds.Leather, fat = ItemIds.Tallow;
        // Ring aus Brettern, oben und unten die Schüsseln daran, mit Leder festgebunden, in der Mitte die Welle in Bronzelagern
        yield return new(1800, new ItemStack(BlockIds.ScoopWheel, 1), [planks, bowl, planks, leather, axle, br, planks, bowl, fat])
            { Shape = "###/###/###", Amounts = [2, 4, 2, 2, 1, 1, 2, 4, 1] };
        // Zwei Seitenwände und ein Boden, mit Talg gedichtet
        yield return new(1801, new ItemStack(BlockIds.Flume, 4), [planks, fat, planks, planks]) { Shape = "###/_#_" };
        // Oben der Rahmen mit den Daumen, darunter die Nockenwelle in Leder und Talg, unten bronzene Schuhe über dem Trog aus Stein
        yield return new(1802, new ItemStack(BlockIds.StampMill, 1), [log, planks, log, leather, axle, fat, br, ItemIds.StoneChunk, br])
            { Shape = "###/###/###", Amounts = [2, 4, 2, 1, 1, 1, 2, 6, 1] };
    }

    /// <summary>
    /// Was das Pochwerk zerstößt: Erzklumpen zu so vielen Brocken wie der Hammer, Erzkristalle zu mehr (<see cref="Draft.CrystalGain"/>), Knochen so
    /// ergiebig wie von Hand, dazu alles Harte, das auch die Mühle mahlt (<paramref name="mill"/>); nur das Mehl bleibt ihr.
    /// </summary>
    public static IEnumerable<MachineRecipe> StampRecipes(IEnumerable<MachineRecipe> mill)
    {
        foreach (var lump in OreLumps.StampRecipes()) yield return lump;
        for (int kind = 0; kind < Ores.Kinds; kind++)
            foreach (var grade in Enum.GetValues<OreGrade>())
                yield return new(ContainerKind.StampMill, CrystalOres.Of(kind, grade), CrystalOres.Nugget(kind),
                    (int)System.Math.Ceiling(CrystalOres.Nuggets(kind, grade) * Draft.CrystalGain), Draft.CrystalSeconds);
        yield return new(ContainerKind.StampMill, ItemIds.Bone, ItemIds.BoneMeal, 3, Draft.StampSeconds);
        foreach (var r in mill.Where(r => r.Machine == ContainerKind.Mill && r.Output is not (ItemIds.Flour or ItemIds.BoneMeal)))
            yield return r with { Machine = ContainerKind.StampMill, Seconds = Draft.StampSeconds };
    }

    private static string? WorksHelp(ushort id) => id switch
    {
        BlockIds.ScoopWheel => $"Hebt Wasser {Draft.ScoopLift} Blöcke hoch, bis zu {Draft.ScoopFlow:0} Liter je Minute, ganz ohne Eisen. 3 × 3 groß, unter der Nabe muss Wasser sein. "
                               + "Es gießt in eine Holzrinne, die vor dem Rad einen Block höher als die Nabe steht",
        BlockIds.Flume => $"Führt Wasser vom Schöpfrad weiter, waagerecht und nach unten, auch in Rohre. Mit Wasser hält sie Äcker im Umkreis von {Draft.FlumeRadius} Blöcken "
                          + $"feucht; je Rinne versickern {Draft.FlumeUse:0.#} Liter je Minute",
        BlockIds.StampMill => "Zwei Blöcke hoch, die Welle läuft quer hindurch. Zerstößt Erzklumpen, Erzkristalle (ein Viertel mehr Brocken als mit dem Hammer), Knochen, Kalkstein, "
                              + "gebrannten Feuerstein und Schlacke. Rechtsklick öffnet den Trog",
        _ => null,
    };
}
