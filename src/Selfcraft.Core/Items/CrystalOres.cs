using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Vintage-Treue 8, Teil 5: kristallisiertes Erz. Jeder abgebaute Erzblock gibt wie in Vintage Story (<c>ore-graded.json</c>) mit
/// 1 % zusätzlich ein Stück kristallisiertes Erz seiner Art und Güte. Es enthält viel mehr Metall als ein Brocken
/// (<c>crystalizedore-graded.json</c>, <c>metalUnitsByType</c>): Kupfer und Eisen 30/40/50/70, Zinnstein 10/20/30/40 Einheiten.
/// Wie jeder Klumpen (<see cref="OreLumps"/>) schmilzt es nirgends; unter dem Hammer auf hartem Boden zerfällt es in Brocken zu je 5 Einheiten.
/// </summary>
public static class CrystalOres
{
    /// <summary>Chance je abgebautem Erzblock (Vintage Story: 0,01).</summary>
    public const double Chance = 0.01;

    public static ushort Of(int kind, OreGrade grade) => (ushort)(ItemIds.CrystalOre0 + kind * 4 + (int)grade);

    public static bool Is(ushort id) => id >= ItemIds.CrystalOre0 && id < ItemIds.CrystalOre0 + Ores.Kinds * 4;

    /// <summary>Art (0 Kupfer, 1 Zinn, 2 Eisen) und Güte, oder null.</summary>
    public static (int Kind, OreGrade Grade)? KindOf(ushort id) =>
        Is(id) ? ((id - ItemIds.CrystalOre0) / 4, (OreGrade)((id - ItemIds.CrystalOre0) % 4)) : null;

    /// <summary>Einheiten Metall wie in Vintage Story.</summary>
    public static int Units(int kind, OreGrade grade) => kind == 1
        ? 10 * ((int)grade + 1)
        : grade switch { OreGrade.Poor => 30, OreGrade.Medium => 40, OreGrade.Rich => 50, _ => 70 };

    /// <summary>Der Brocken dieser Erzart.</summary>
    public static ushort Nugget(int kind) => kind switch { 0 => ItemIds.CopperNugget, 1 => ItemIds.Cassiterite, _ => ItemIds.IronOreChunk };

    /// <summary>So viele Brocken gibt es, wenn man es mit dem Hammer zerschlägt (Einheiten / 5).</summary>
    public static int Nuggets(int kind, OreGrade grade) => Units(kind, grade) / Casting.UnitsPerNugget;

    public static IEnumerable<ushort> All => Enumerable.Range(ItemIds.CrystalOre0, Ores.Kinds * 4).Select(i => (ushort)i);

    /// <summary>Was der Hammer daraus macht.</summary>
    public static ItemStack Chunks(ushort id) => KindOf(id) is var (kind, grade) ? new ItemStack(Nugget(kind), Nuggets(kind, grade)) : ItemStack.Empty;

    /// <summary>Unter dieser Rezeptnummer (140–151) zerschlägt es ein Fertiger; der Spieler tut es am Boden (<see cref="GroundWork"/>).</summary>
    public static int RecipeOf(ushort id) => 140 + id - ItemIds.CrystalOre0;

    public static string Name(int kind, OreGrade grade) =>
        $"Kristallisiertes {kind switch { 0 => "Kupfererz", 1 => "Zinnerz", _ => "Eisenerz" }} ({Ores.GradeName(grade)})";

    internal static IEnumerable<ItemDef> Defs()
    {
        string[] keys = ["copper", "tin", "iron"];
        for (int kind = 0; kind < Ores.Kinds; kind++)
        for (int g = 0; g < 4; g++)
            yield return new ItemDef(Of(kind, (OreGrade)g), $"crystal_{keys[kind]}_ore_{((OreGrade)g).ToString().ToLowerInvariant()}",
                Name(kind, (OreGrade)g), BlockRegistry.TileCrystalOre0 + kind);
    }
}
