using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle der Moderne: verteilt auf die Gruppen (<see cref="Modern"/>).</summary>
public static partial class Models
{
    private static IReadOnlyList<ModelBox> ModernModel(ushort id) => ModernBlockForm(id) ?? ElectricStub(id);

    private static IReadOnlyList<ModelBox>? ModernBlockForm(ushort id) => Modern.GroupOf(id) switch
    {
        ModernGroup.Glazing => GlazingBlock(id),
        ModernGroup.Chips => ChipsBlock(id),
        ModernGroup.Controls => ControlsBlock(id),
        ModernGroup.Estate => EstateBlock(id),
        ModernGroup.Cells => CellsBlock(id),
        ModernGroup.Outfit => OutfitBlock(id),
        ModernGroup.Boats => BoatsBlock(id),
        ModernGroup.Angling => AnglingBlock(id),
        ModernGroup.Fishes => FishesBlock(id),
        ModernGroup.Harbor => HarborBlock(id),
        ModernGroup.Prospect => ProspectBlock(id),
        ModernGroup.Draft => DraftBlock(id),
        ModernGroup.Larder => LarderBlock(id),
        ModernGroup.Charring => CharringBlock(id),
        ModernGroup.Masonry => MasonryBlock(id),
        ModernGroup.Decor => DecorBlock(id),
        ModernGroup.Furniture => FurnitureBlock(id),
        ModernGroup.Shelves => ShelvesBlock(id),
        ModernGroup.Rolling => RollingBlock(id),
        ModernGroup.Machining => MachiningBlock(id),
        ModernGroup.Steam => SteamWorksBlock(id),
        ModernGroup.Rails => RailsBlock(id),
        ModernGroup.Stainless => StainlessBlock(id),
        ModernGroup.Ice => IceboxBlock(id),
        ModernGroup.Waterlife => WaterlifeBlock(id),
        ModernGroup.GunParts => WeaponBenchBlock(id),
        ModernGroup.Hives => HivesBlock(id),
        ModernGroup.Apiary => ApiaryBlock(id),
        ModernGroup.Bags => BagsBlock(id),
        ModernGroup.Late => LateBlock(id),
        ModernGroup.Variant => VariantBlock(id),
        ModernGroup.Pasture => EnergizerForm(id, 0),
        ModernGroup.Rocks => Rocks.IsRubble(id) ? Rubble(id, 0) : null,
        ModernGroup.Guns => BowyerBlock(id), // Schnitzbock (Models.Bowyer.cs)
        _ => null,
    };

    /// <summary>Form eines Blocks oder Gegenstands der Moderne in der Hand, am Boden und im Symbol.</summary>
    public static IReadOnlyList<ModelBox> ModernItem(ushort id) => ModernItemForm(id)
        ?? (World.Fishes.OfItem(id) is not null ? FishesItem(id) : null) // die späteren Fische, ihre Gegenstände hat das Paket Water
        ?? (Modern.Is(id) ? ModernModel(id) : [new ModelBox(3, 3, 3, 13, 13, 13, Modern.Tile(Modern.GroupOf(id) ?? ModernGroup.Glazing, (id - ItemIds.ModernItemsFrom) % ItemIds.ModernGroupItems))]);

    private static IReadOnlyList<ModelBox>? ModernItemForm(ushort id) => Modern.GroupOf(id) switch
    {
        ModernGroup.Glazing => GlazingItem(id),
        ModernGroup.Chips => ChipsItem(id),
        ModernGroup.Controls => ControlsItem(id),
        ModernGroup.Estate => EstateItem(id),
        ModernGroup.Cells => CellsItem(id),
        ModernGroup.Outfit => OutfitItem(id),
        ModernGroup.Boats => BoatsItem(id),
        ModernGroup.Angling => AnglingItem(id),
        ModernGroup.Fishes => FishesItem(id),
        ModernGroup.Harbor => HarborItem(id),
        ModernGroup.Works => WorksItem(id),
        ModernGroup.Prospect => ProspectItem(id),
        ModernGroup.Draft => DraftItem(id),
        ModernGroup.Larder => LarderItem(id),
        ModernGroup.Meals => MealForm(id),
        ModernGroup.Monsters => MonsterItem(id),
        ModernGroup.Masonry => MasonryItem(id),
        ModernGroup.Dyes => DyesItem(id),
        ModernGroup.Roofing => RoofingItem(id),
        ModernGroup.Decor => DecorItem(id),
        ModernGroup.Furniture => FurnitureItem(id),
        ModernGroup.Shelves => ShelvesItem(id),
        ModernGroup.Rolling => RollingItem(id),
        ModernGroup.Machining => MachiningItem(id),
        ModernGroup.Steam => SteamWorksItem(id),
        ModernGroup.Rails => RailsItem(id),
        ModernGroup.Minerals => MineralsItem(id),
        ModernGroup.Stainless => StainlessItem(id),
        ModernGroup.Ice => IceboxItem(id),
        ModernGroup.Waterlife => WaterlifeItem(id),
        ModernGroup.Earthen => EarthenItem(id),
        ModernGroup.GunParts or ModernGroup.GunFits or ModernGroup.GunMods or ModernGroup.GunAmmo => GunGroupItem(id),
        ModernGroup.Hives => HivesItem(id),
        ModernGroup.Apiary => ApiaryItem(id),
        ModernGroup.Bags => BagsItem(id),
        ModernGroup.Late => LateBlockItem(id),
        ModernGroup.Variant => VariantBlockItem(id),
        ModernGroup.Pasture => EnergizerForm(id, 0),
        ModernGroup.Rocks => Rocks.IsLoose(id) || id == ItemIds.PeatPiece || TreeSeeds.IsSeed(id) ? ItemForm(id) : Rocks.IsRubble(id) ? Shrunk(Rubble(id, 0)) : null,
        ModernGroup.Guns => BowyerItem(id) ?? GunGroupItem(id), // Teile für Bogen und Armbrust (Models.Bowyer.cs), sonst Schusswaffen
        _ => null,
    };
}
