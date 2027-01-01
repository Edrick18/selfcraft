using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.EpochTiles;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Epochs (27): füllt Industrie, Strom und Moderne auf. Gummi und Gummiförderband, Induktionsherd, sechs Akkugeräte, je eine Rüstung mit eigenen
/// Vorteilen, moderne Kleidung und die Werkstoffe dazu aus Korund, Diamant, Graphit, Flussspat, Rhodochrosit und Peridot. Kennungen in <see cref="EpochIds"/>.
/// </summary>
public sealed partial class EpochPack : ContentPack
{
    public override ContentId Id => ContentId.Epochs;

    // eigene Bereiche hinter denen der anderen Pakete
    public override ushort FirstItem => EpochIds.FirstItem;
    public override ushort FirstBlock => EpochIds.First;
    public override int FirstRecipe => EpochIds.FirstRecipe;
    public override int FirstProbe => EpochIds.FirstProbe;
    public override int ItemSpan => EpochIds.EndItem - EpochIds.FirstItem;
    public override int BlockSpan => EpochIds.End - EpochIds.First;
    public override int RecipeSpan => EpochIds.Recipes;

    // ---------------- Gegenstände ----------------

    /// <summary>Die Werkstoffe in der Reihenfolge ihrer Kennungen.</summary>
    private static readonly (string Key, string Name)[] MaterialNames =
    [
        ("raw_rubber", "Rohkautschuk"), ("rubber_compound", "Kautschukmischung"), ("rubber", "Gummi"), ("corundum_grit", "Schleifkorn"), ("diamond_dust", "Diamantstaub"),
        ("flux", "Flussmittel"), ("grinding_disc", "Schleifscheibe"), ("diamond_disc", "Diamanttrennscheibe"), ("diamond_crown", "Diamantbohrkrone"),
        ("raw_graphite_crucible", "Ungebrannter Graphittiegel"), ("graphite_crucible", "Graphittiegel"), ("filled_graphite_crucible", "Beschickter Graphittiegel"),
        ("cast_graphite_crucible", "Graphittiegel mit Manganstahl"), ("manganese_steel_plate", "Manganstahlblech"), ("raw_ceramic_plate", "Rohe Keramikplatte"),
        ("ceramic_plate", "Keramikplatte"), ("welder_glass", "Schweißglas"), ("aramid", "Schutzgewebe"), ("membrane_fabric", "Funktionsstoff"), ("battery_pack", "Akkublock"),
    ];

    public override IEnumerable<ItemDef> Items() =>
    [
        .. MaterialNames.Select((m, i) => new ItemDef((ushort)(EpochIds.RawRubber + i), m.Key, m.Name, T.Icon((ushort)(EpochIds.RawRubber + i)))),
        .. EpochTools.Defs(),
        .. ArmorParts.PartDefs(i => EpochIds.IsItem(ArmorParts.IdAt(i))),
        .. Wardrobe.Defs(EpochClothes.Ids),
        .. VariantItems.Defs(),
    ];

    public override bool Explains(ushort id) => VariantIds.IsItem(id) && WaterCans.IsFull(id); // erklärt das Gießen, kein Fundort

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => VariantIds.IsItem(id) ? Models.VariantForm(id) : LateIds.IsItem(id) ? Models.LateForm(id) : Models.EpochForm(id);

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (4, [EpochIds.RawCrucible, EpochIds.Crucible, EpochIds.FilledCrucible, EpochIds.CastCrucible]),
        (16, [EpochIds.GrindingDisc, EpochIds.DiamondDisc, EpochIds.DiamondCrown, EpochIds.Ceramic, EpochIds.RawCeramic, EpochIds.WelderGlass, EpochIds.BatteryPack]),
        .. LateItems.StackRows(),
        .. VariantItems.StackRows(),
    ];

    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id == LateIds.DriedJelly ? (2160, 224, 0.25) : null; // wie Tang

    public override IEnumerable<ushort> WholeStacks() =>
    [
        EpochIds.RawRubber, EpochIds.RubberMix, EpochIds.Rubber, EpochIds.Grit, EpochIds.DiamondDust, EpochIds.Flux, EpochIds.ManganesePlate, EpochIds.Aramid, EpochIds.Membrane,
        EpochIds.RubberBelt, EpochIds.RubberRoller, .. LateItems.WholeStacks(), .. VariantItems.WholeStacks(),
    ];

    // ---------------- Rezepte ----------------

    private static Recipe R(int id, ushort output, int count, string? shape, params (ushort Item, int Count)[] parts) =>
        new(EpochIds.FirstRecipe + id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

    public override IEnumerable<Recipe> Recipes() => [.. MaterialRecipes(), .. DeviceRecipes(), .. ArmorRecipes(), .. EpochClothes.Recipes()];

    private static IEnumerable<Recipe> MaterialRecipes()
    {
        ushort steel = Metals.Ingot(Metal.Steel);
        yield return R(0, EpochIds.RubberMix, 4, "##/#_", (EpochIds.RawRubber, 4), (Chemistry.ChemistryItems.SulfurPowder, 1), (ItemIds.Charcoal, 1));
        yield return R(1, EpochIds.RawCrucible, 1, "#/#", (OreIds.Graphite, 4), (ItemIds.FireClay, 2));
        yield return R(2, EpochIds.FilledCrucible, 1, "#_#/_#_/_#_", (OreIds.Rhodochrosite, 2), (EpochIds.Flux, 1), (steel, PlatesPerCrucible), (EpochIds.Crucible, 1));
        yield return new Recipe(EpochIds.FirstRecipe + 3, new ItemStack(EpochIds.ManganesePlate, PlatesPerCrucible), [EpochIds.CastCrucible], ToolKind.Hammer) { Shape = "T/#" };
        yield return R(4, EpochIds.GrindingDisc, 2, "#/#/#", (EpochIds.Grit, 4), (ItemIds.Linen, 1), (ItemIds.Resin, 1));
        yield return R(5, EpochIds.DiamondDisc, 1, "##/##", (EpochIds.DiamondDust, 2), (OreIds.SilverSolder, 1), (ItemIds.SteelPlate, 1), (EpochIds.Flux, 1));
        yield return R(6, EpochIds.DiamondCrown, 1, "_#_/###/_#_", (ItemIds.SteelTube, 1), (OreIds.SilverSolder, 1), (OreIds.Diamond, 1), (EpochIds.Flux, 1), (EpochIds.DiamondDust, 2));
        yield return R(7, EpochIds.RawCeramic, 2, "#/#", (EpochIds.Grit, 4), (ItemIds.FireClay, 1));
        yield return R(8, EpochIds.Aramid, 2, "##", (ItemIds.SyntheticFiber, 4), (EpochIds.Rubber, 1));
        yield return R(9, EpochIds.Membrane, 2, "#/#/#", (ItemIds.SyntheticFiber, 2), (EpochIds.Rubber, 1), (ItemIds.Linen, 2));
        yield return R(10, EpochIds.BatteryPack, 1, "#_#/_#_/_#_", (OreIds.NickelIngot, 1), (ItemIds.CopperWire, 2), (ItemIds.IronPlate, 1), (EpochIds.Rubber, 1));
    }

    /// <summary>So viele Stahlbarren kommen in einen Graphittiegel und als Bleche wieder heraus.</summary>
    public const int PlatesPerCrucible = 3;

    /// <summary>Kautschuk aus Lianen: so viele Stränge je Stück, so viele Spielstunden im Wasserfass.</summary>
    public const int VinesPerRubber = 3;
    public const double RubberHours = 24;

    /// <summary>Was das Fass kann (<see cref="Barrels.All"/>): Aus angeritzten Lianen tritt Milchsaft aus und gerinnt.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
        [new(ItemIds.WaterLiquid, ItemIds.VineStrand, VinesPerRubber, 0, EpochIds.RawRubber, 1, Hours: RubberHours)];

    /// <summary>Was Mühle, Pochwerk und Elektroofen machen (<see cref="Mechanics.Recipes"/>).</summary>
    public static IEnumerable<MachineRecipe> MachineRecipes() =>
    [
        new(ContainerKind.Mill, OreIds.Fluorite, EpochIds.Flux, 2, 4), // das Pochwerk übernimmt es
        new(ContainerKind.StampMill, OreIds.Corundum, EpochIds.Grit, 2, Draft.StampSeconds), // zu hart für Mühlsteine
        new(ContainerKind.StampMill, OreIds.Diamond, EpochIds.DiamondDust, 4, Draft.StampSeconds),
        new(ContainerKind.ElectricFurnace, EpochIds.RubberMix, EpochIds.Rubber, 1, 4),
        new(ContainerKind.ElectricFurnace, EpochIds.FilledCrucible, EpochIds.CastCrucible, 1, 30),
        new(ContainerKind.ElectricFurnace, EpochIds.RawCeramic, EpochIds.Ceramic, 1, 30),
        new(ContainerKind.ElectricFurnace, ItemIds.Glass, EpochIds.WelderGlass, 1, 12, Extra: OreIds.Peridot, ExtraCount: 1),
        new(ContainerKind.ElectricFurnace, ItemIds.Anthracite, EpochIds.RawRubber, 3, 30, 2, Extra: ItemIds.Lime, ExtraCount: 1), // Kunstkautschuk
    ];

    /// <summary>Was über dem Feuer gar wird (<see cref="Cooking.Single"/>): Gummi vulkanisiert, Tiegelstahl braucht die Hitze von Holzkohle oder Koks.</summary>
    public static (ushort Output, double MeltPoint, double Seconds)? Fire(ushort id) => id switch
    {
        EpochIds.RubberMix => (EpochIds.Rubber, 150, 20),
        EpochIds.FilledCrucible => (EpochIds.CastCrucible, 1300, 90),
        _ => null,
    };

    /// <summary>Brenngrube (<see cref="FireRules.Fired"/>).</summary>
    public static ushort Fired(ushort id) => id == EpochIds.RawCrucible ? EpochIds.Crucible : (ushort)0;
}
