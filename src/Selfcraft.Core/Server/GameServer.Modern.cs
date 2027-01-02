using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Hier hängen die Gruppen der Moderne sowie Boote, Angeln, Fische und Hafen am Server, jede steht in ihrer eigenen Datei.</summary>
public sealed partial class GameServer
{
    private void TickModern()
    {
        TickGlazing();
        TickChips();
        TickControls();
        TickEstate();
        TickCells();
        TickOutfit();
        TickHammers();
        TickBoats();
        TickAngling();
        TickFishes();
        TickDrills();
        TickGins();
        TickSmoke(); // GameServer.Larder.Smoke.cs
        TickDrying(); // GameServer.Larder.Drying.cs
        TickMasonry();
        TickDecor();
        TickFurniture();
        TickShelves();
        TickRolling();
        TickQuench(); // Heißes im Wasser (GameServer.Quench.cs)
        TickSteam();
        TickRails(); // Gleise (GameServer.Rails.cs)
        TickWagons(); // Loren und Grubenlok (GameServer.Wagons.cs)
        TickLids(); // Deckel und Ofentüren (GameServer.Sound.cs)
        TickBenches(); // Waffenbank (GameServer.Bench.cs)
        TickGuns(); // Schusswaffen (GameServer.Guns.cs)
        TickStainless(); // Deckel der Gefriertruhen (GameServer.Stainless.cs)
        TickHives(); // Klotzbeute und Magazinbeute (GameServer.Hives.cs)
        TickVariants(); // Content/Variants: Schwengel der Pumpe
        TickIcebox(); // Deckel und Türen (GameServer.Icebox.cs)
    }

    private bool UseModern(PlayerSession s, BlockPos pos, ushort id, bool sneak) =>
        UseHandFed(s, pos, id)
        || UseGlazing(s, pos, id, sneak)
        || UseChips(s, pos, id, sneak)
        || UseControls(s, pos, id, sneak)
        || UseEstate(s, pos, id, sneak)
        || UseCells(s, pos, id, sneak)
        || UseOutfit(s, pos, id, sneak)
        || UseLate(s, pos, id, sneak) // Content/Late
        || UseVariant(s, pos, id, sneak) // Content/Variants
        || UseBoats(s, pos, id, sneak)
        || UseAngling(s, pos, id, sneak)
        || UseFishes(s, pos, id, sneak)
        || UseHarbor(s, pos, id, sneak)
        || UseDrill(s, pos, id)
        || UseGin(s, pos, id)
        || UseSmoke(s, pos, id, sneak)
        || UseDryRack(s, pos, id, sneak)
        || UseMasonry(s, pos, id, sneak)
        || UseEarthen(s, pos, id, sneak)
        || UseDecor(s, pos, id, sneak)
        || UseFurniture(s, pos, id, sneak)
        || UseShelves(s, pos, id, sneak)
        || UseRolling(s, pos, id, sneak)
        || UseSteam(s, pos, id, sneak)
        || UseWagons(s, pos, id, sneak)
        || UseRails(s, pos, id, sneak)
        || UseStainless(s, pos, id, sneak)
        || UseHive(s, pos, id, sneak)
        || UseAutoHive(s, pos, id)
        || UseSwarm(s, pos, id)
        || UseExtractor(s, pos, id)
        || UseChurn(s, pos, id) // GameServer.Churn.cs
        || UseBellows(s, pos, id) // GameServer.Bellows.cs
        || UseIcebox(s, pos, id)
        || UseBench(s, pos, id, sneak)
        || UseMachineTool(s, pos, id, sneak);

    /// <summary>
    /// Kennung, die dieser Block der Moderne beim Setzen bekommt; null, wenn er hier nicht hält. Hängendes sucht sich eine Wand (zuerst die
    /// angeklickte), sonst zeigt die Richtung vom Spieler weg.
    /// </summary>
    private ushort? ModernPlaceFor(PlayerSession s, BlockPos pos, ushort item, int look, byte face, out string refusal)
    {
        refusal = $"{BlockRegistry.Get(item).Name}: hier ist kein Platz.";
        ushort? id = item;
        if (PlaceSmokeRack(pos, item, look, ref id, ref refusal) || PlaceDryRack(pos, item, look, ref id)) return id;
        bool own = Modern.GroupOf(item) switch
        {
            ModernGroup.Glazing => PlaceGlazing(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Chips => PlaceChips(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Controls => PlaceControls(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Estate => PlaceEstate(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Cells => PlaceCells(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Outfit => PlaceOutfit(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Boats => PlaceBoats(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Angling => PlaceAngling(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Fishes => PlaceFishes(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Harbor => PlaceHarbor(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Prospect => PlaceDrill(pos, item, look, ref id, ref refusal),
            ModernGroup.Draft => PlaceGin(pos, item, ref id, ref refusal),
            ModernGroup.Masonry => PlaceMasonry(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Decor => PlaceDecor(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Furniture => PlaceFurniture(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Shelves => PlaceShelves(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Rolling => PlaceRolling(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Steam => PlaceSteam(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Rails => PlaceRails(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Stainless => PlaceStainless(s, pos, item, look, face, ref id, ref refusal),
            ModernGroup.Ice => PlaceIcebox(pos, item, look, ref id, ref refusal),
            ModernGroup.Waterlife => PlaceWaterlife(pos, item, look, ref id, ref refusal),
            ModernGroup.Earthen => PlaceEarthen(pos, item, face, ref id),
            ModernGroup.Machining => PlaceMachineTool(pos, item, look, ref id, ref refusal),
            ModernGroup.Late => PlaceLate(pos, item, face, ref id, ref refusal),
            ModernGroup.Variant => PlaceVariant(pos, item, look, ref id, ref refusal),
            _ => false,
        };
        if (own) return id;
        if (PlaceWorks(pos, item, look, ref id, ref refusal)) return id;
        if (Modern.KindAt(item) is not { Faced: true } k) return item;
        if (!k.Hangs) return Facings.Make(Modern.ItemOf(item), look); // im Holz des Gegenstands
        refusal = $"{k.Name}: braucht eine feste Wand.";
        int clicked = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };
        foreach (int f in (int[])[clicked, look, look + 1, look + 3, look + 2])
            if (f >= 0 && Cables.Carries(_world, PowerNet.Step(pos, PowerNet.FacingDir(f)), side: true, PowerNet.FacingDir(f))) return Facings.Make(Modern.ItemOf(item), f);
        return null;
    }

    private void ModernPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        StowagePlaced(pos, id); // Paket Chests
        FurnishPlaced(s, pos, id); // Paket Furnish
        HomePlaced(pos, id); // Paket Homeware
        HousePlaced(pos, id); // Paket House
        GardenPlaced(s, pos, id); // Paket Garden
        WoolPlaced(pos, id); // Paket Wool
        TrophyPlaced(s, pos, id); // Paket Deko: Galionsfigur merkt sich die Richtung
        StudioPlaced(pos, id); // Paket Writing: Kamera, Presse, Rahmen
        WritingPlaced(s, pos, id); // Paket Writing: der Wegweiser hat zwei Teile
        LootPlaced(pos, id); // Paket Wildlife: Lockurne (GameServer.MonsterLoot.cs)
        SmokePlaced(pos, id);
        DryPlaced(pos, id);
        switch (Modern.Is(id) ? Modern.GroupOf(id) : null)
        {
            case ModernGroup.Glazing: GlazingPlaced(s, pos, id); break;
            case ModernGroup.Chips: ChipsPlaced(s, pos, id); break;
            case ModernGroup.Controls: ControlsPlaced(s, pos, id); break;
            case ModernGroup.Estate: EstatePlaced(s, pos, id); break;
            case ModernGroup.Cells: CellsPlaced(s, pos, id); break;
            case ModernGroup.Outfit: OutfitPlaced(s, pos, id); break;
            case ModernGroup.Boats: BoatsPlaced(s, pos, id); break;
            case ModernGroup.Angling: AnglingPlaced(s, pos, id); break;
            case ModernGroup.Fishes: FishesPlaced(s, pos, id); break;
            case ModernGroup.Harbor: HarborPlaced(s, pos, id); break;
            case ModernGroup.Prospect: DrillPlaced(pos, id); break;
            case ModernGroup.Draft: GinPlaced(pos, id); break;
            case ModernGroup.Masonry: MasonryPlaced(s, pos, id); break;
            case ModernGroup.Decor: DecorPlaced(s, pos, id); break;
            case ModernGroup.Furniture: FurniturePlaced(s, pos, id); break;
            case ModernGroup.Shelves: ShelvesPlaced(s, pos, id); break;
            case ModernGroup.Rolling: RollingPlaced(s, pos, id); break;
            case ModernGroup.Steam: SteamPlaced(s, pos, id); break;
            case ModernGroup.Rails: RailsPlaced(s, pos, id); break;
            case ModernGroup.Stainless: StainlessPlaced(s, pos, id); break;
            case ModernGroup.Hives: HivesPlaced(pos, id); break;
            case ModernGroup.Apiary: AutoHivePlaced(pos, id); break;
            case ModernGroup.Ice: IceboxPlaced(pos, id); break;
            case ModernGroup.Machining: MachineToolPlaced(pos, id); break;
            case ModernGroup.Variant: VariantPlaced(pos, id); break;
        }
        WorksPlaced(pos, id);
    }

    private void ModernRemoved(BlockPos pos, ushort removed)
    {
        StowageRemoved(pos, removed); // Paket Chests
        DropFurnishFrom(pos); // Paket Furnish: Tafeln und Bilder an dieser Wand
        DropStarMapsFrom(pos); // Paket Weather: Sternkarten
        DropHomeFrom(pos); // Paket Homeware: Vorhänge, Läden, Blumenkästen
        HandcraftRemoved(pos, removed); // Paket Handcraft: Schrankteile
        DropHouseFrom(pos); // Paket House: Schränke, Spiegel und Lampen an diesem Block
        DropGardenFrom(pos); // Paket Garden: Jalousien, Rinnen, Balken, Hecken
        DropLeisureAround(pos); // Paket Leisure: Wasserspeier, Feuerrad, Windspiel
        TrophyRemoved(pos); // Paket Deko: Halterungen an dieser Wand
        DropRelicsFrom(pos); // Paket Relics: Fossilien an dieser Wand
        TimberRemoved(pos, removed); // Paket Timberwork: Banner und Tapeten an dieser Wand
        DropStudioFrom(pos); // Paket Writing: Rahmen und Blätter an dieser Wand
        WritingRemoved(pos, removed); // Paket Writing: Wegweiser
        DropPaintFrom(pos); // Content/Late: Leuchtfarbe an dieser Wand
        if (Larder.IsDryRack(removed)) JoinDryNeighbors(pos);
        switch (Modern.Is(removed) ? Modern.GroupOf(removed) : null)
        {
            case ModernGroup.Glazing: GlazingRemoved(pos, removed); break;
            case ModernGroup.Chips: ChipsRemoved(pos, removed); break;
            case ModernGroup.Controls: ControlsRemoved(pos, removed); break;
            case ModernGroup.Estate: EstateRemoved(pos, removed); break;
            case ModernGroup.Cells: CellsRemoved(pos, removed); break;
            case ModernGroup.Outfit: OutfitRemoved(pos, removed); break;
            case ModernGroup.Boats: BoatsRemoved(pos, removed); break;
            case ModernGroup.Angling: AnglingRemoved(pos, removed); break;
            case ModernGroup.Fishes: FishesRemoved(pos, removed); break;
            case ModernGroup.Harbor: HarborRemoved(pos, removed); break;
            case ModernGroup.Prospect: DrillRemoved(pos, removed); break;
            case ModernGroup.Draft: GinRemoved(pos, removed); break;
            case ModernGroup.Masonry: MasonryRemoved(pos, removed); break;
            case ModernGroup.Decor: DecorRemoved(pos, removed); break;
            case ModernGroup.Furniture: FurnitureRemoved(pos, removed); break;
            case ModernGroup.Shelves: ShelvesRemoved(pos, removed); break;
            case ModernGroup.Rolling: RollingRemoved(pos, removed); break;
            case ModernGroup.Steam: SteamRemoved(pos, removed); break;
            case ModernGroup.Rails: RailsRemoved(pos, removed); break;
            case ModernGroup.Stainless: StainlessRemoved(pos, removed); break;
            case ModernGroup.Hives: HivesRemoved(pos, removed); break;
            case ModernGroup.Ice: IceboxRemoved(pos, removed); break;
            case ModernGroup.Machining: MachineToolRemoved(pos, removed); break;
            case ModernGroup.Late: LateRemoved(pos, removed); break;
            case ModernGroup.Variant: VariantRemoved(pos, removed); break;
            case ModernGroup.Pasture: PastureRemoved(pos); break;
        }
        WorksRemoved(pos, removed);
    }

    private double ModernWatts(BlockPos p, ushort id) => Modern.GroupOf(id) switch
    {
        ModernGroup.Glazing => GlazingWatts(p, id),
        ModernGroup.Chips => ChipsWatts(p, id),
        ModernGroup.Controls => ControlsWatts(p, id),
        ModernGroup.Estate => EstateWatts(p, id),
        ModernGroup.Cells => CellsWatts(p, id),
        ModernGroup.Outfit => OutfitWatts(p, id),
        ModernGroup.Harbor => HarborWatts(p, id),
        ModernGroup.Stainless => StainlessWatts(p, id),
        ModernGroup.Machining => MachineToolWatts(p, id),
        ModernGroup.Apiary => ApiaryWatts(id),
        ModernGroup.Late => LateWatts(p, id),
        ModernGroup.Variant => VariantWatts(p, id),
        ModernGroup.Pasture => PastureWatts(p),
        _ => 0,
    };

    private void ServeModern(BlockPos p, ushort id, GridShare share, double dt)
    {
        switch (Modern.GroupOf(id))
        {
            case ModernGroup.Glazing: ServeGlazing(p, id, share, dt); break;
            case ModernGroup.Chips: ServeChips(p, id, share, dt); break;
            case ModernGroup.Controls: ServeControls(p, id, share, dt); break;
            case ModernGroup.Estate: ServeEstate(p, id, share, dt); break;
            case ModernGroup.Cells: ServeCells(p, id, share, dt); break;
            case ModernGroup.Outfit: ServeOutfit(p, id, share, dt); break;
            case ModernGroup.Harbor: ServeHarbor(p, id, share, dt); break;
            case ModernGroup.Stainless: ServeStainless(p, id, share, dt); break;
            case ModernGroup.Machining: ServeMachineTool(p, id, share, dt); break;
            case ModernGroup.Apiary: ServeApiary(p, id, share); break;
            case ModernGroup.Late: ServeLate(p, id, share); break;
            case ModernGroup.Variant: ServeVariant(p, id, share); break;
            case ModernGroup.Pasture: ServePasture(p, id, share); break;
        }
    }

    private string? ModernText(BlockPos p, ushort id, GridShare g) => Modern.GroupOf(id) switch
    {
        ModernGroup.Glazing => GlazingText(p, id, g),
        ModernGroup.Chips => ChipsText(p, id, g),
        ModernGroup.Controls => ControlsText(p, id, g),
        ModernGroup.Estate => EstateText(p, id, g),
        ModernGroup.Cells => CellsText(p, id, g),
        ModernGroup.Outfit => OutfitText(p, id, g),
        ModernGroup.Harbor => HarborText(p, id, g),
        ModernGroup.Stainless => StainlessText(p, id, g),
        ModernGroup.Variant => VariantText(p, id),
        ModernGroup.Machining => MachineToolText(p, id, g),
        _ => null,
    };
}
