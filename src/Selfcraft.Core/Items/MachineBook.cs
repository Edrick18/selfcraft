using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Der Weg eines Rezepts über eine Maschine. <paramref name="Program"/>: Programm des Walzwerks oder der Werkzeugmaschine (<see cref="MachiningJob.Id"/>), sonst 0.
/// <paramref name="Hot"/>: Die Barren müssen vorher glühen; das macht ein Elektroofen am selben Lager.
/// </summary>
public sealed record MachineWay(ContainerKind Machine, int Program = 0, bool Hot = false);

/// <summary>
/// Denkendes Lager: was die Fertiger an Maschinen vergeben können. Es kommt aus denselben Listen, nach denen die Maschinen arbeiten (<see cref="Mechanics.Recipes"/>,
/// <see cref="Rolling.Recipes"/>, <see cref="Machining.All"/>), Neues ist also von selbst dabei. Das Raster (<see cref="CraftBook"/>) bleibt davon getrennt: Ein Weg zählt
/// nur, wenn seine Maschine am Lager hängt.
/// </summary>
public static class MachineBook
{
    /// <summary>Maschinen mit einem Eingang, einer zweiten Zutat und einem Ergebnisfeld.</summary>
    private static readonly ContainerKind[] Plain = [ContainerKind.Mill, ContainerKind.StampMill, ContainerKind.Sawmill, ContainerKind.WireDrawer, ContainerKind.ElectricFurnace];

    public static readonly IReadOnlyList<CraftRecipe> All = [.. PlainWays(), .. RollingWays(), .. ToolWays()];

    private static readonly Dictionary<ushort, CraftRecipe[]> ByOutput = All.GroupBy(r => r.Output).ToDictionary(g => g.Key, g => g.ToArray());

    public static CraftRecipe[] For(ushort item) => ByOutput.TryGetValue(item, out var list) ? list : [];

    public static bool CanMake(ushort item) => ByOutput.ContainsKey(item);

    /// <summary>Kann der Fertiger mit Maschinen arbeiten, die von dieser Art sind?</summary>
    public static bool Serves(ContainerKind kind) => System.Array.IndexOf(Plain, kind) >= 0 || kind == ContainerKind.RollingMill || MachineTools.ToolOf(kind) is not null;

    /// <summary>Steht alles am Lager, was dieser Weg braucht?</summary>
    public static bool Stands(MachineWay way, IReadOnlySet<ContainerKind> machines) =>
        machines.Contains(way.Machine) && (!way.Hot || machines.Contains(ContainerKind.ElectricFurnace));

    /// <summary>Was davon am Lager fehlt.</summary>
    public static IEnumerable<ContainerKind> Lacking(MachineWay way, IReadOnlySet<ContainerKind> machines)
    {
        if (!machines.Contains(way.Machine)) yield return way.Machine;
        if (way.Hot && !machines.Contains(ContainerKind.ElectricFurnace)) yield return ContainerKind.ElectricFurnace;
    }

    /// <summary>Name der Maschine, wie ihr Block heißt.</summary>
    public static string Name(ContainerKind kind) => BlockRegistry.Get(kind == ContainerKind.RollingMill ? Rolling.Mill
        : MachineTools.ToolOf(kind) is { } tool ? MachineTools.Block(tool) : Mechanics.MachineBlock(kind)).Name;

    /// <summary>Denselben Weg nach dem Laden wiederfinden.</summary>
    public static CraftRecipe? Find(ushort output, ContainerKind machine, int program, ushort input) =>
        For(output).FirstOrDefault(r => r.Way!.Machine == machine && r.Way.Program == program && r.Needs.Any(n => n.Variants.Contains(input)));

    /// <summary>
    /// Fertige Bretterblöcke zersägt niemand nebenbei zu Stöcken, und was sich abnutzt (Werkzeug, Rüstung), wird nicht eingeschmolzen, solange jemand nicht
    /// genau das bestellt: wie <see cref="CraftBook.Dismantles"/>.
    /// </summary>
    private static bool Wastes(MachineRecipe r) => Trees.AllPlanks.Contains(r.Input) || ItemRegistry.Get(r.Input).Durability > 0;

    private static IEnumerable<CraftRecipe> PlainWays() =>
        from r in Mechanics.Recipes
        where System.Array.IndexOf(Plain, r.Machine) >= 0 && r.Input != r.Output && !Wastes(r)
        select Way(new MachineWay(r.Machine), r.Output, r.OutputCount,
            r.ExtraCount > 0 ? [(r.Input, r.InputCount, Ores.ChunksLike(r.Input)), (r.Extra, r.ExtraCount, [r.Extra])] : [(r.Input, r.InputCount, Ores.ChunksLike(r.Input))]);

    private static IEnumerable<CraftRecipe> RollingWays() =>
        from r in Rolling.Recipes
        select Way(new MachineWay(ContainerKind.RollingMill, (int)r.Program, Hot: true), r.Output, r.OutputCount, [(Metals.Ingot(r.Metal), r.InputCount, [Metals.Ingot(r.Metal)])]);

    private static IEnumerable<CraftRecipe> ToolWays() =>
        from t in Machining.Tools
        from j in Machining.For(t.Tool)
        select Way(new MachineWay(MachineTools.KindOf(t.Tool), j.Id), j.Output, j.Count,
            [(j.Blank, j.BlankCount, Kinds(j.Blank)), .. j.Parts.Select(p => (p.Item, p.Count, Kinds(p.Item)))]);

    private static ushort[] Kinds(ushort want) => [.. Recipes.Variants(want).Distinct()];

    private static CraftRecipe Way(MachineWay way, ushort output, int count, (ushort Item, int Count, ushort[] Kinds)[] needs) =>
        new(new Recipe(0, new ItemStack(output, count), [.. needs.Select(n => n.Item)]) { Amounts = [.. needs.Select(n => n.Count)] }, output,
            [.. needs.Select((n, i) => new CraftNeed(i, n.Count, n.Item, n.Kinds))]) { Way = way };
}
