using Selfcraft.Core.Entities;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Wie etwas entsteht, außer im Herstellraster: Feuerstelle, Brenngrube, Schmelzofen, Rennofen, Esse oder Amboss.
/// <paramref name="Needs"/> ist, was zusätzlich gebraucht wird (Gussform, Blasebalg, Hammer), <paramref name="Note"/> ein Hinweis.
/// <paramref name="Extra"/> ist eine zweite Zutat, die mit verbraucht wird (Koks zum Quarz im Elektroofen). <paramref name="Place"/> und <paramref name="Deed"/>
/// nennen Ort und Tätigkeit, wenn etwas ohne Gerät dort bearbeitet wird, wo es liegt (<see cref="LogWork"/>).
/// </summary>
public sealed record ProcessRecipe(ContainerKind Station, ushort Input, ushort Output, int InputCount = 1, int OutputCount = 1,
    ushort Needs = 0, string Note = "", ushort Extra = 0, int ExtraCount = 0, string Place = "", string Deed = "")
{
    public string StationName => Place.Length > 0 ? Place : ContainerRules.Title(Station);

    public string Verb => Station switch
    {
        _ when Deed.Length > 0 => Deed,
        ContainerKind.PitKiln or ContainerKind.BeehiveKiln => "brennen",
        ContainerKind.FruitPress => "pressen",
        ContainerKind.Churn => "stampfen",
        ContainerKind.SpinningWheel => "spinnen",
        ContainerKind.Loom or ContainerKind.TextileMachine => "weben", // die übrigen Maschinen nennen ihre Arbeit selbst (Deed)
        ContainerKind.Thresher => "dreschen",
        ContainerKind.Still => "brennen",
        ContainerKind.SaltPan => "sieden",
        ContainerKind.Smelter => "schmelzen und gießen",
        ContainerKind.Bloomery => "verhütten",
        ContainerKind.Forge => "aufkohlen",
        ContainerKind.Cementation or ContainerKind.Coffin => "zementieren",
        ContainerKind.CokeOven => "verkoken",
        ContainerKind.Finery => "frischen",
        ContainerKind.Anvil => "schmieden",
        ContainerKind.Mill => "mahlen",
        ContainerKind.Sawmill => "sägen",
        ContainerKind.TripHammer => "hämmern",
        ContainerKind.WireDrawer => "ziehen",
        ContainerKind.StampMill => "zerstoßen",
        ContainerKind.RollingMill => "walzen",
        ContainerKind.ElectricFurnace => "schmelzen",
        ContainerKind.SolderTable or ContainerKind.SolderRobot => "löten",
        ContainerKind.WeaponBench => "bauen",
        ContainerKind.Lathe => "drehen",
        ContainerKind.CasePress => "pressen",
        ContainerKind.MillingMachine or ContainerKind.MachiningCenter => "fräsen",
        ContainerKind.BlastFurnace => "verhütten",
        ContainerKind.Knapping => "klopfen",
        ContainerKind.ClayForming => "formen",
        ContainerKind.Casting => "schmelzen und gießen",
        ContainerKind.Oven => "backen",
        ContainerKind.FirewoodPile => "verkohlen",
        ContainerKind.SmokeRack => "räuchern",
        ContainerKind.DryRack => "trocknen",
        ContainerKind.Freezer => "gefrieren",
        ContainerKind.GroundStorage => "versiegeln", // Steintopf
        ContainerKind.Barrel => Output switch
        {
            ItemIds.SoakedGrain or ItemIds.CassavaSoaked => "einweichen",
            ItemIds.SlakedLime => "löschen",
            ItemIds.Mortar => "anrühren",
            Earthen.LimeEarth => "tränken",
            ItemIds.WortLiquid or ItemIds.TanLiquid or ItemIds.WeakTan or ItemIds.LimeWater => "ansetzen",
            Content.DyeingIds.Lye => "ansetzen",
            _ when Content.Chemistry.ChemistryItems.IsLiquid(Output) || Content.GrainBrews.IsMash(Output) => "ansetzen",
            ItemIds.SoakedHide => "einweichen",
            ItemIds.TannedHide => "angerben",
            ItemIds.Tincture or ItemIds.HealingDraught or ItemIds.TinctureLiquid or ItemIds.HoneyTinctureLiquid or ItemIds.DraughtLiquid => "ansetzen",
            ItemIds.Leather => "gerben",
            ItemIds.MordantLinen => "beizen",
            _ when DyeItems.KindOf(Output) == DyeItemKind.Bath || Output == Content.GlazeIds.PinkBath => "ansetzen",
            _ when DyeItems.KindOf(Output) == DyeItemKind.Linen || Output == Content.GlazeIds.PinkLinen || Content.GlazeIds.IsDyedLeather(Output) => "färben",
            ItemIds.BrineLiquid => "ansetzen",
            ItemIds.CuredMeat or ItemIds.CuredFish or ItemIds.CuredPoultry or ItemIds.CuredBushmeat => "pökeln",
            ItemIds.PickledVegetables or ItemIds.Sauerkraut or ItemIds.PickledSoybeans => "einlegen",
            ItemIds.Compost => "kompostieren",
            Content.PantryIds.WashedBeans => "waschen",
            Content.PantryIds.VinegarPickles => "einlegen",
            Content.PantryIds.CandiedFruit => "kandieren",
            BlockIds.OilLamp => "füllen",
            _ => "vergären",
        },
        _ => Input switch // Feuerstelle
        {
            ItemIds.CookingPot => "kochen",
            _ when Needs is ItemIds.Bowl or ItemIds.Cup => "schöpfen",
            _ when Needs == ItemIds.Crock => "umfüllen",
            _ when Needs == ItemIds.CookingPot => "kochen", // Hautleim, Pech
            _ when Breads.IsDough(Input) || Breads.IsBread(Input) => "backen",
            ItemIds.Wheat => "rösten",
            ItemIds.Pyrite => "im Tiegel erhitzen",
            ItemIds.Lime or ItemIds.Flint => "brennen",
            _ => "braten",
        },
    };

    /// <summary>
    /// Brennstoff, den man außer <see cref="Needs"/> eigens braucht (0: keiner, oder es tut jeder): Feuerholz für den Backofen,
    /// Holzkohle für Esse, Rennofen, Frischherd, zum Erhitzen fürs Schmieden und zum Schmelzen von allem, wofür Holz nicht heiß genug ist.
    /// </summary>
    public ushort Fuel => Station switch
    {
        ContainerKind.Oven or ContainerKind.SmokeRack => ItemIds.Firewood,
        ContainerKind.Forge or ContainerKind.Bloomery or ContainerKind.Finery or ContainerKind.Anvil => ItemIds.Charcoal,
        ContainerKind.Casting when Casting.AlloyUnits(Input) > 0 && Output is not (Content.OreIds.ZincIngot or Content.OreIds.BismuthIngot) || Casting.Units(new ItemStack(Input, 1), out var metal) > 0
                                   && Heat.MeltPoint(metal) > Heat.FuelTemperature(ItemIds.Firewood) => ItemIds.Charcoal,
        _ => 0,
    };

    /// <summary>Wie viel von <see cref="Fuel"/> man mindestens braucht (der Backofen wird erst mit zwei Scheiten heiß genug).</summary>
    public int FuelCount => Fuel == 0 ? 0 : Station == ContainerKind.Oven ? 2 : 1;

    /// <summary>Der Block, in dem es passiert.</summary>
    public ushort StationBlock => Station switch
    {
        ContainerKind.PitKiln => BlockIds.PitKiln,
        ContainerKind.BeehiveKiln => Content.OreIds.KilnDoor,
        ContainerKind.Smelter => BlockIds.Smelter,
        ContainerKind.Bloomery => BlockIds.Bloomery,
        ContainerKind.Forge => BlockIds.Forge,
        ContainerKind.Cementation => BlockIds.CementationFurnace,
        ContainerKind.Coffin => Content.OreIds.StoneCoffin,
        ContainerKind.CokeOven => BlockIds.CokeOvenDoor,
        ContainerKind.Finery => BlockIds.FineryForge,
        ContainerKind.Anvil => BlockIds.Anvil,
        ContainerKind.Oven => BlockIds.ClayOven,
        ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.TripHammer or ContainerKind.WireDrawer or ContainerKind.StampMill or ContainerKind.BlastFurnace
            or ContainerKind.ElectricFurnace => Mechanics.MachineBlock(Station),
        ContainerKind.Knapping or ContainerKind.ClayForming or ContainerKind.GroundStorage => BlockIds.Air,
        ContainerKind.Barrel => BlockIds.Barrel,
        ContainerKind.FruitPress => BlockIds.FruitPress,
        ContainerKind.Churn => BlockIds.Churn,
        ContainerKind.SpinningWheel or ContainerKind.Loom or ContainerKind.TextileMachine => Content.Wool.WoolPack.StationOf(this), // Paket Wool
        ContainerKind.Thresher => BlockIds.Thresher,
        Content.KilnIds.WheelKind => Content.KilnIds.Item(Content.KilnPart.BronzeWheel), // Paket Kiln
        Content.KilnIds.LehrKind => Content.KilnIds.Item(Content.KilnPart.Lehr),
        ContainerKind.Still => BlockIds.Still, // steht auf einer brennenden Feuerstelle
        ContainerKind.SaltPan => Larder.CopperPan, // ebenso
        ContainerKind.FirewoodPile => BlockIds.FirewoodPile,
        ContainerKind.Casting => BlockIds.Campfire,
        ContainerKind.SolderTable => BlockIds.SolderTable,
        ContainerKind.SolderRobot => BlockIds.SolderRobot,
        ContainerKind.SmokeRack => BlockIds.SmokeRack, // darunter schwelt die Räucherpfanne
        ContainerKind.DryRack => BlockIds.DryRack,
        ContainerKind.RollingMill => Rolling.Mill,
        ContainerKind.Freezer => BlockIds.Freezer,
        ContainerKind.WeaponBench => BlockIds.WeaponBench,
        _ when MachineTools.ToolOf(Station) is { } tool => MachineTools.Block(tool),
        Content.PantryIds.Kind => Content.PantryPack.StationOf(this), // Paket Pantry
        _ => BlockIds.Campfire,
    };

    /// <summary>Wird mit dem Feuerbohrer angezündet?</summary>
    public bool NeedsFire => Station is not (ContainerKind.Anvil or ContainerKind.Knapping or ContainerKind.ClayForming or ContainerKind.GroundStorage
        or ContainerKind.Barrel or ContainerKind.FruitPress or ContainerKind.Churn or ContainerKind.Thresher or ContainerKind.SolderTable or ContainerKind.SolderRobot or ContainerKind.RollingMill or ContainerKind.Freezer or ContainerKind.WeaponBench) && !ContainerRules.IsMachine(Station)
        && MachineTools.ToolOf(Station) is null && !Content.Wool.WoolIds.IsKind(Station) && Station != Content.KilnIds.WheelKind && Station != Content.PantryIds.Kind;
}

/// <summary>
/// Nachschlagewerk für die Gegenstandsliste im Inventar: was es alles gibt, wie man es herstellt, wofür man es braucht
/// und wo man es findet.
/// </summary>
public static partial class ItemCatalog
{
    /// <summary>Blöcke, die es nur in der Welt gibt und die man nicht bekommt (Wasser, brennende Feuer, Pflanzenstufen …).</summary>
    private static bool Hidden(ushort id)
    {
        if (Lanterns.Has(id)) return id != Lanterns.EntryOf(id); // alle Laternen stehen bei der eisernen, die kleinen bei der kleinen
        if (Clays.Of(id) > 0) return true; // farbige Töpferware steht beim Eintrag der bisherigen
        if (WoodVariants.Of(id) > 0) return true; // Möbel in anderen Hölzern stehen beim Eintrag der Eiche (Family)
        if (id == ItemIds.FlintPickaxe) return true; // gibt es nicht mehr; alte Spielstände machen Feuerstein daraus
        if (Content.Blasting.Bombs.IsLit(id)) return true; // Sprengen: brennende Bomben gibt es nur in der Welt
        if (Content.Riding.Traps.Of(id) is { State: not Content.Riding.TrapState.Empty }) return true; // Fallen: beködert, kaputt und voll nur in der Welt und in der Hand
        if (Content.Forage.ForageIds.IsMound(id) || Content.Forage.ForageIds.IsRotten(id)) return true; // Termitenhügel und morsche Stämme stehen nur in der Welt
        if (Content.Modes.ModeBlocks.OnlyInWorld(id)) return true; // Lava und Thermalwasser
        if (id == Content.MusicIds.OwnDisc) return true; // Paket Music: bespielt wird eine Wachsplatte erst auf dem Plattenspieler
        if (id == Content.KilnIds.LoadedPipe) return true; // Paket Kiln: Glas an der Pfeife gibt es nur heiß aus dem Ofen, kalt spränge es sofort
        // Vintage-Treue 2: Pflanzenfaser und Setzling gibt es nur noch in alten Spielständen (jetzt Flachszwirn und Eichensamen);
        // Zwischenstufen und Weltblöcke bekommt man nicht als Gegenstand
        if (id is ItemIds.PlantFiber or BlockIds.Sapling or BlockIds.TreeSeedling or BlockIds.TallGrassCut or BlockIds.BranchyLeaves
            or BlockIds.TorchBurnedOut or BlockIds.DaubWattleRaw or BlockIds.DaubWattleCracked or BlockIds.FlintVein
            or BlockIds.DeadCrop or BlockIds.SnowLayer) return true;
        if (SnowLayers.Is(id) || Paths.IsTurned(id)) return true; // Paket Weather: höhere Schichten und gedrehte Holzwege nur in der Welt
        if (id == BlockIds.Fern) return false; // Vintage Story: Farn nimmt man mit
        if (id is >= BlockIds.Fern and < BlockIds.Flower0 + BlockIds.FlowerKinds) return !DyeItems.IsPicked(id); // Mohn, Kornblume, Margerite, Hahnenfuß pflückt man
        if (TreeSeeds.IsSeedling(id) || TreeSeeds.IsSapling(id) && TreeSeeds.SeedOf(TreeSeeds.KindOf(id)!.Value) != id) return true; // man bekommt den Samen, nur beim Bambus den Setzling
        if (BerryBushes.Is(id)) return true; // den Strauch selbst bekommt man nie, nur Beeren und Stecklinge
        if (Content.Orchard.FruitTrees.Is(id)) return true; // Obstbäume: man bekommt Früchte und Stecklinge
        if (Wrecks.Is(id)) return true; // Trümmer stehen nur in den Ruinen
        if (Clutter.Is(id)) return id != Clutter.EntryOf(id); // Ruinen-Zierat: je Sorte ein Eintrag, die übrigen stehen bei ihm (Family)
        if (id == BlockIds.Shells) return false; // Vintage Story: die Muschel hebt man auf, gemahlen gibt sie Kalk
        if (BlockIds.IsWildOnly(id) && !BlockIds.IsTakenAlong(id)) return true; // Wildnis: Tropfsteine, Säulenkakteen … (Blocks.Wilds*.cs)
        if (id is BlockIds.Vine || BlockIds.IsCrystal(id) && !MoreCrystals.Is(id) || MoreCrystals.Hangs(id)) return true; // Grafik-Plan, Teil 31 und 33 (Kristalle): nur in der Welt // Teil 11: Unterwuchs nur in der Welt // Grafik-Plan, Teil 9: Schnee liegt nur in der Welt
        if (id == ItemIds.RawWashPan) return true; // seit Vintage-Treue 7, Teil 2 ist die Pfanne aus Holz
        if (id is ItemIds.WaterLiquid or ItemIds.BucketWater or ItemIds.BucketSlakedLime) return true; // Teil 4b: Wasser gibt es nur im Eimer und Fass
        if (id is ItemIds.IceBucket or BlockIds.StandingBucket) return true; // Eis im Eimer, und der Eimer am Boden: man hat immer nur den Eimer
        if (Bags.OfBlock(id) is not null || GroundPiles.IsPlace(id)) return true; // die Tasche am Boden ist dieselbe wie in der Hand
        if (id is ItemIds.MilkLiquid or ItemIds.BucketMilk) return true; // Vintage-Treue 8, Teil 2: Milch nur aus dem Eimer beim Melken
        if (id is ItemIds.BrineLiquid or ItemIds.BucketBrine) return true; // Vorrat: Lake ebenso
        if (id is ItemIds.TanLiquid or ItemIds.BucketTan || Tanning.IsLiquid(id)) return true; // Schritt 3: Kalkwasser und Gerbbrühe gibt es nur im Eimer und Fass
        if (Content.Chemistry.ChemistryItems.FluidOf(id) >= 0) return true; // Paket Chemistry: Säure, Sulfat und Lösungen ebenso
        if (DyeItems.KindOf(id) is DyeItemKind.Bath or DyeItemKind.Bucket || Content.GlazeIds.IsPinkFluid(id)) return true; // Färbebad ebenso
        if (id is Content.DyeingIds.Lye or Content.DyeingIds.SoapMass) return true; // Paket Dyeing: der Eimer steht für beides
        if (id is ItemIds.BucketLinseedOil or Content.Orchard.OrchardItems.BucketOliveOil) return false; // Öle haben keinen Becher: Der Eimer steht für alles
        if (Content.PantryRules.IsBucket(id)) return false; // Paket Pantry: ebenso Zuckersaft, Sirup, Melasse und Essig
        if (Drinks.ByLiquid(id) is not null || Drinks.ByBucket(id) is not null) return true; // Getränke: Saft gibt es aus der Presse, im Eimer und Fass
        if (HealingTinctures.ByLiquid(id) is not null || HealingTinctures.ByBucket(id) is not null) return true; // Heilmittel: Tinkturen gibt es nur im Eimer und Fass
        if (Pumpkins.IsVine(id) || Pumpkins.IsFruit(id)) return true; // Vintage-Treue 8, Teil 3: Ranken und Kürbisse am Boden gibt es nur in der Welt
        if (OreLumps.IsOtherGrade(id)) return true; // Klumpen und Kristallerz: wie beim Erz steht die mittlere Güte für alle
        if (id >= GradedOres.First && id < GradedOres.End) return true;
        // Vintage-Treue 8, Teil 5: Metallstiefel gibt es nicht mehr (alte werden zu Blechen); seit dem Rüstungs-Baukasten auch keine
        // Metallrüstung aus einem Stück mehr (alte Helme, Brustpanzer und Beinschienen kann man noch tragen)
        if (ArmorRules.IsOldMetalArmor(id)) return true;
        if (CarvedLogs.Is(id)) return id != CarvedLogs.ItemOf(id); // geschnitzte Stämme: liegend nur in der Welt
        if (LaidLogs.IsPeeled(id)) return id != LaidLogs.ItemOf(id); // geschälte Stämme sind ein eigener Gegenstand, liegend nur in der Welt
        if (id is BlockIds.CementationFurnace or BlockIds.FurnaceHatch) return true; // alte Zementierkiste: nicht mehr zu bauen, stehende arbeiten weiter
        if (ShroomBeds.IsBed(id)) return true; // Pilzzucht: Das Strohbeet legt man aus Trockengras aus
        if (WildStuffs.Is(id)) return true; // Stoffe aus der Natur: Harz am Stamm gibt es nur in der Welt
        if (Mushrooms.Side(id) > 0) return true; // Baumpilze: jede Seite des Stamms ist derselbe Pilz
        if (Trees.IsPlacedLog(id) && id != DeadWood.DryLog) return true; // gesetzte Stämme sind wieder Stämme, sobald man sie abbaut
        // Vintage-Treue 8, Teil 1: Bambusrohr und Zypressenstamm geben Bambusstangen und Feuerholz, nie sich selbst
        if (id is BlockIds.GreenBamboo or BlockIds.BrownBamboo or BlockIds.MedCypressLog) return true;
        if (Ores.Of(id) is { Grade: not OreGrade.Medium }) return true; // Erzgüten: im Katalog steht das mittlere Erz für alle
        if (id is BlockIds.Smelter or BlockIds.CastingMold or BlockIds.CastingMoldHot or BlockIds.WorkSpot) return true; // Schmelzofen seit Schritt 2 ersetzt durch den Tiegel
        if (Forging.IsPiece(id)) return true; // angefangene Schmiedestücke gibt es nur vom Amboss
        if (!ItemRegistry.IsBlockId(id)) return false;
        if (Stowage.Is(id)) return !Stowage.Listed(id); // Paket Chests: Richtungen, rechte Hälfte, offene Kiste
        if (Content.FurnishIds.Is(id)) return id != Content.FurnishIds.ItemOf(id); // Paket Furnish: Richtungen, Hälften und Zustände
        if (Content.HomeIds.Is(id)) return id != Content.HomeIds.ItemOf(id); // Paket Homeware ebenso
        if (Content.HandIds.ItemOf(id) is var hand and not 0) return id != hand; // Paket Handcraft ebenso
        if (Content.Wool.WoolIds.Is(id)) return id != Content.Wool.WoolIds.ItemOf(id); // Paket Wool ebenso
        if (Content.KilnIds.Is(id)) return id != Content.KilnIds.ItemOf(id); // Paket Kiln ebenso
        if (Content.HearthIds.Is(id)) return id != Content.HearthIds.ItemOf(id); // Paket Hearth ebenso
        if (Content.PipeIds.Is(id)) return id != Content.PipeIds.ItemOf(id); // Paket Pipeline ebenso
        if (Content.MusicIds.Is(id)) return id != Content.MusicIds.ItemOf(id); // Paket Music ebenso
        if (Content.HouseIds.Is(id)) return id != Content.HouseIds.ItemOf(id) || Content.SnuffedLamps.Is(id); // Paket House ebenso
        if (Content.SnuffedLamps.Is(id) || ElectricLamps.IsSwitchedOff(id)) return true; // von Hand gelöschte Lampen stehen nur in der Welt
        if (Content.GardenIds.ItemOf(id) is var garden and not 0) return id != garden; // Paket Garden ebenso
        if (Content.Animals.PastureIds.IsDevice(id)) return id != Modern.ItemOf(id); // Weidezaungeräte ebenso
        if (Content.Animals.PastureIds.IsSigned(id)) return true; // mit Warnschild nur in der Welt
        if (Content.VariantIds.Is(id)) return id != Modern.ItemOf(id); // Gruppe „Ausführungen“: Richtungen und was läuft oder brennt
        if (Content.EpochIds.Is(id)) return id != Content.EpochIds.ItemOf(id); // Paket Epochs ebenso
        if (Content.SteelIds.Is(id)) return id != Content.SteelIds.ItemOf(id); // Paket Steel ebenso
        if (Content.SpanIds.Is(id)) return id != Content.SpanIds.ItemOf(id); // Paket Spans ebenso
        if (Content.LeisureIds.Is(id)) return id != Content.LeisureIds.ItemOf(id) || Content.LeisureIds.IsSnowman(id); // Paket Leisure ebenso; den Schneemann baut man nur in der Welt
        if (Content.PantryIds.Is(id)) return !Content.PantryIds.IsGear(id) || id != Content.PantryIds.ItemOf(id) || Content.PantryIds.IsFullMold(id); // Paket Pantry: Pflanzen und gefüllte Formen nur in der Welt
        if (Content.DyeingIds.IsWork(id)) return id != Content.DyeingIds.ItemOf(id); // Paket Dyeing ebenso
        if (Content.PreserveIds.Is(id)) return id != Content.PreserveIds.ItemOf(id); // Paket Preserves ebenso
        if (Content.GameIds.Is(id)) return id != Content.GameIds.ItemOf(id); // Paket Games ebenso
        if (Content.RelicIds.Is(id)) return id != Content.RelicIds.ItemOf(id); // Paket Relics ebenso
        if (Content.StudioIds.WorldOnly(id)) return true; // Paket Writing ebenso
        if (Content.Animals.PetIds.Is(id)) return id != Content.Animals.PetIds.ItemOf(id); // Paket Animals ebenso
        if (Content.SkyIds.IsBlock(id)) return id != Content.SkyIds.ItemOf(id) || Content.SkyIds.IsDrift(id) || Content.SkyIds.IsFlotsam(id); // Paket Weather: Sand und Funde im Watt nur in der Welt
        if (Content.TrophyIds.IsLaidHay(id)) return true; // Paket Deko: liegende Heuballen nur in der Welt
        if (DeadWood.WorldOnly(id)) return true; // abgestorbene Bäume: Im Gepäck liegt nur der trockene Stamm
        if (Meadow.WorldOnly(id)) return true; // Gruppe Wiese: Waldboden
        if (Nature.WorldOnly(id)) return true; // Gruppe Natur: im Wasser, geschnitten, gedreht, verzweigtes Laub
        if (Content.FloraIds.WorldOnly(id)) return true; // Paket Flora: Baumfarn, Saguaro, Gerippe, Stoppeln
        if (Content.WritingIds.IsSignpost(id)) return id != Content.WritingIds.Signpost; // Paket Writing: Teile mit Brettern nur in der Welt
        if (Content.ToolItems.IsWheel(id)) return id != Content.ToolItems.Wheel; // Paket Tools: die zweite Richtung
        if (TorchHolders.Of(id) is { } holder) return id != holder.First; // mit Fackel und in andere Richtungen nur in der Welt
        if (Electrics.Is(id)) return id != Electrics.ItemOf(id); // Strom: Richtungen, Befestigung, an und Ladestand nur in der Welt
        if (RuinChests.Is(id)) return id != RuinChests.PageItem; // zwölf alte Truhen, eine Seite im Nachschlagewerk
        if (BlockRegistry.IsLoose(id) || id == BlockIds.OldBogIron) return true;
        if (Waterlife.Is(id)) return id != Modern.ItemOf(id); // steht im Wasser und zählt selbst als solches
        if (BlockRegistry.IsLiquid(id) || Farming.CropOf(id) is not null || Soil.IsFarmland(id) || Soil.IsGrass(id)) return true;
        if (Doors.IsDoor(id)) return id != Doors.Base(id);
        if (BigGates.Is(id)) return !BigGates.IsItem(id); // große Tore: ein Eintrag je Holz und Größe
        if (Fences.IsPart(id)) return id != EntryOf(id); // Zäune und Zauntore: ein Eintrag für alle Hölzer
        if (Gates.Is(id)) return id != Gates.ItemOf(id);
        if (Modern.GroupOf(id) == ModernGroup.Charring) return true; // Holzkohlehaufen, Feuer auf dem Meiler und übergreifendes Feuer gibt es nur in der Welt
        if (id == BlockIds.BeeSwarm) return true; // hängt nur in der Welt, im Korb gefangen ist er ein Bienenkorb mit Volk
        if (MoreWoods.IsTurnedPlanks(id) || MoreWoods.CanLay(id) && MoreWoods.Placed(id, 0) != id || id is MoreWoods.AcaciaResin or MoreWoods.AcaciaResinPicked) return true; // Richtungen; der Stamm am Baum
        if (MoreSands.Is(id)) return true; // Sand und Kies: ein Eintrag für alle Gesteine
        if (Rocks.IsWorldOnly(id)) return true; // Gestein: Findlinge, Geröll und lose Steine liegen nur in der Welt
        if (Modern.Is(id)) return id != Modern.ItemOf(id);
        if (Built.Is(id)) return id != EntryOf(id); // Richtungen nur in der Welt; Treppen, Halbblöcke und Schornsteine: ein Eintrag für alle Baustoffe
        if (ArmorStands.Is(id)) return id != BlockIds.ArmorStand; // oberer Teil und Richtungen
        if (Rotors.Is(id)) return id != Rotors.ItemOf(id); // Varianten (Achse, Segel, Ausbau) gibt es nur in der Welt
        if (Firepits.IsBuild(id) || Piles.Is(id)) return true;
        if (id is BlockIds.AxleY or BlockIds.AxleZ) return true; // Achsrichtung ergibt sich beim Setzen
        if (PowerNet.IsGear(id)) return id != BlockIds.AngledGear;
        if (PowerNet.IsBrake(id) || PowerNet.IsTransmission(id)) return id is not (BlockIds.Brake or BlockIds.Transmission); // Richtung und Stellung
        if (id == BlockIds.ClutchEngaged) return true;
        if (StorageParts.Is(id)) return !StorageParts.Attachable(id); // Leitung mit Lagerbrett gibt es nur in der Welt
        if (Chiseled.Is(id)) return id != BlockIds.Construct; // gemeißelte Blöcke entstehen nur in der Welt
        if (Belt.IsSlope(id)) return true; // Schrägen zieht der Bandverbinder, sie gibt es nicht als Gegenstand (abgebaut: ein Förderband)
        if (Facings.Has(id) && id != Facings.Base(id) || Content.TimberworkPack.IsVariant(id) || BuildBlocks.IsVariant(id)) return true; // Richtungen; die Grundkennung entscheidet unten (brennend: nicht)
        if (Sleeping.IsHead(id) || Sleeping.Of(id) is { Upper: true }) return true; // das Kopfteil und die obere Liege entstehen mit dem Bett
        if (Lamps.IsWallTorch(id) || Lamps.IsOilMounted(id)) return true;
        if (Lamps.Of(id) is { } lamp) return id != lamp.First; // an der Wand, an der Decke, der Kopf der Straßenlampe
        if (Stoves.Of(id) is { } stove) return id != stove.First; // brennende Herde gibt es nur in der Welt
        if (Anvils.Is(id)) return id != Anvils.Base(id);
        // Feuerstelle, Brenngrube und Meiler baut man am Boden zusammen; es gibt sie nicht als Gegenstand
        if (id is >= BlockIds.FirepitBuild and <= BlockIds.CharcoalPile or BlockIds.Campfire or BlockIds.PitKiln) return true;
        return id is BlockIds.Air or BlockIds.Bedrock or BlockIds.CampfireLit or BlockIds.PitKilnLit
            or BlockIds.TallGrass or BlockIds.BerryBush or BlockIds.BerryBushRipe or BlockIds.Clay or BlockIds.RedClay or MoreEarth.FireClay
            or BlockIds.Peat or BlockIds.SparsePeat
            or BlockIds.SmelterLit or BlockIds.BloomeryLit or BlockIds.ForgeLit or BlockIds.CementationFurnaceLit or BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatchLit or Content.OreIds.OpenHatch
            or BlockIds.BlastFurnaceLit or BlockIds.BlastHearthLit or BlockIds.FineryForgeLit or BlockIds.SteamEngineLit or BlockIds.ClayOvenLit or BlockIds.ClayOvenHot or BlockIds.LeverOn or BlockIds.IrrigatorWet or BlockIds.StorageAlarmOn
            or BlockIds.GrapeVineRipe or BlockIds.FruitPressHalf or BlockIds.FruitPressDown or BlockIds.StillBoiling
            or BlockIds.WildHive or BlockIds.SkepFull or Content.OreIds.StoneCoffinLit; // Getränke, Teil 5: nur in der Welt
    }

    /// <summary>Alles für die Liste, Blöcke zuerst, dann Gegenstände.</summary>
    public static IReadOnlyList<ItemDef> Listed { get; } = ItemRegistry.All.Where(d => !Hidden(d.Id)).ToList();

    // ---------------- Ein Eintrag für viele Baustoffe ----------------

    /// <summary>
    /// Der Eintrag in Liste und Lexikon, unter dem ein Gegenstand steht: er selbst, bei Treppen, Halbblöcken und Schornsteinen der erste
    /// Baustoff, bei Zäunen und Zauntoren aus Holz das erste Holz. Sonst stünden dort dreißigmal fast gleiche Einträge.
    /// </summary>
    public static ushort EntryOf(ushort id) => Clutter.Is(id) ? Clutter.EntryOf(id) : Lanterns.Has(id) ? Lanterns.EntryOf(id) : Clays.Of(id) > 0 ? EntryOf(Clays.Base(id)) : WoodVariants.Of(id) > 0 ? EntryOf(WoodVariants.Oak(id)) : Shapes.IsStair(id) ? Shapes.Stair(0) : Shapes.IsSlab(id) ? Shapes.Slab(0)
        : Shapes.IsChimney(id) ? Shapes.Chimney(Shapes.ChimneyMaterials[0]) : Built.Is(id) ? Built.ItemOf(id) : Fences.IsPart(id) ? FenceEntry(id)
        : MoreSands.Is(id) ? MoreSands.IsSand(id) ? BlockIds.Sand : BlockIds.Gravel : id;

    /// <summary>Alle Gegenstände, die sich einen Eintrag teilen, nach Baustoff geordnet; leer, wenn er nur für sich selbst steht.</summary>
    public static IEnumerable<ushort> Family(ushort id) =>
        Clutter.PieceOf(id) is { } clutter ? Clutter.Members(clutter.Group)
        : Lanterns.IsSmall(id) ? Lanterns.SmallItems.Contains(id) ? Lanterns.SmallItems : []
        : Lamps.Is(id) && Lanterns.Items.Contains(id) ? Lanterns.Items
        : Clays.Kin(id).Any() && !Lamps.IsOilMounted(id) ? Clays.Kin(id)
        : WoodVariants.HasVariants(WoodVariants.Oak(id)) ? WoodVariants.Kin(id)
        : Fences.IsPart(id) ? FenceFamily(id)
        : MoreSands.IsSand(id) ? MoreSands.Sands : MoreSands.IsCleanGravel(id) ? MoreSands.Gravels
        : Shapes.IsChimney(id) ? Shapes.ChimneyMaterials.Select(Shapes.Chimney)
        : Shapes.Is(id) ? Enumerable.Range(0, Shapes.Materials.Length).Where(m => !Shapes.IsStair(id) || Shapes.HasStairs(Shapes.Materials[m].Block))
            .Select(m => Shapes.IsStair(id) ? Shapes.Stair(m) : Shapes.Slab(m)) : [];

    /// <summary>So heißt der Eintrag: „Treppe“ statt „Treppe aus Eichenholz“.</summary>
    public static string EntryName(ushort id) => Clutter.PieceOf(id) is { } clutter ? Clutter.GroupName(clutter.Group) : Lanterns.IsSmall(id) ? "Kleine Laterne" : Lanterns.Is(id) ? "Laterne" : Shapes.IsStair(id) ? "Treppe" : Shapes.IsSlab(id) ? "Halbblock" : Shapes.IsChimney(id) ? "Schornstein" : Fences.IsPart(id) ? FenceEntryName(id) : ItemRegistry.Get(id).Name;

    /// <summary>
    /// Die Liste zu einem Suchtext. Steht ein Eintrag für viele Baustoffe, zeigt er den, nach dem gesucht wird.
    /// </summary>
    public static IEnumerable<ItemDef> Find(string search) => Listed
        .Select(d => Matches(d, search) ? d : Family(d.Id).Select(ItemRegistry.Get).FirstOrDefault(m => Matches(m, search))).OfType<ItemDef>();

    /// <summary>
    /// Was die Rezeptanzeige beim Klick auf einen Eintrag zuerst zeigt: den ersten Baustoff, für den die Zutaten da sind, sonst den
    /// Eintrag selbst.
    /// </summary>
    public static ushort Shown(ushort id, Inventory have) => EntryOf(id) != id ? id
        : Family(id).OrderBy(m => WoodVariants.Of(m) == 0) // erst das Holz, dessen Bretter wirklich da sind; Eiche nimmt auch gemischte
            .FirstOrDefault(m => RecipesFor(m).Any(r => Recipes.CanMake(r, have)), id);

    /// <summary>
    /// Passt der Gegenstand zur Suche (gezeigter Name, Kennwort oder ein anderes Wort dafür, Groß- und Kleinschreibung egal)? Bei Pilzen nur der Name: Das Kennwort („shiitake“) nennt die Art, die anderswo so heißt.
    /// </summary>
    public static bool Matches(ItemDef d, string search)
    {
        search = search.Trim();
        return search.Length == 0
               || Language.Lang.Say(d.Name).Contains(search, StringComparison.OrdinalIgnoreCase)
               || !Mushrooms.Is(d.Id) && d.Key.Contains(search, StringComparison.OrdinalIgnoreCase)
               || Language.Lang.Say(FenceWords(d.Id)).Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private static readonly ProcessRecipe[] Processes_ = BuildProcesses().ToArray();

    public static IReadOnlyList<ProcessRecipe> Processes() => Processes_;

    private static IEnumerable<ProcessRecipe> BuildProcesses()
    {
        // Außerhalb des Rasters: Feuerstein klopfen, Ton formen
        foreach (var w in Workpieces.All)
            yield return Workpieces.IsCarving(w.Kind)
                ? new ProcessRecipe(ContainerKind.Knapping, ItemIds.BowStave, w.Output.Id, w.Cost, w.Output.Count,
                    Note: "Bogenholz in die Hand, Rechtsklick auf festen Boden, Vorlage wählen und mit dem Messer alles Überzählige wegschnitzen. Wer die Vorlage trifft, zerbricht den Stab.")
                : Workpieces.IsKnapping(w.Kind)
                ? new ProcessRecipe(ContainerKind.Knapping, Workpieces.Material(w.Kind), w.Output.Id, w.Cost, w.Output.Count,
                    Note: $"{ItemRegistry.Get(Workpieces.Material(w.Kind)).Name} in die Hand, Rechtsklick auf festen Boden, Vorlage wählen und alles Überzählige wegschlagen. Wer die Vorlage trifft, zerbricht den Stein.")
                : new ProcessRecipe(ContainerKind.ClayForming, Workpieces.Material(w.Kind), w.Output.Id, w.Cost, w.Output.Count,
                    Note: $"{ItemRegistry.Get(Workpieces.Material(w.Kind)).Name} in die Hand, Rechtsklick auf festen Boden, Vorlage wählen und Schicht für Schicht formen ({w.Layers} Schicht{(w.Layers > 1 ? "en" : "")}).");

        foreach (var d in ItemRegistry.All)
        {
            if (Cooking.Single(d.Id) is { Output: not 0 } c && !GrowBags.IsRaw(d.Id)) // Zuchtsäcke nur auf dem Dampfherd
                yield return new ProcessRecipe(ContainerKind.Campfire, d.Id, c.Output, Cooking.InputPer(d.Id), 1,
                    Note: $"Umschalt + Rechtsklick in die brennende Feuerstelle; ab {c.MeltPoint:0} °C gart ein Stapel Stück für Stück, je {c.Seconds:0} Sekunden, bei doppelter Hitze halb so lang.");
            if (FireRules.Fired(d.Id) is var f and not 0 && d.Id != ItemIds.RawWashPan) // die Tonpfanne gibt es nur noch in alten Spielständen
                yield return new ProcessRecipe(ContainerKind.PitKiln, d.Id, f,
                    Note: $"Mit Umschalt + Rechtsklick in eine Grube stellen, {FireRules.KilnGrass} Trockengras, {FireRules.KilnSticks} Stöcke und "
                          + $"{(d.Id == ItemIds.RawVessel ? FireRules.KilnFuelLarge : FireRules.KilnFuel)} Stück Brennstoff (Feuerholz, Torf, Holzkohle, Koks, Braun- oder Steinkohle) darauf, anzünden.");
        }
        for (int k = 0; k < Breads.Kinds; k++) // jede Backstufe eines jeden Getreides
        {
            yield return new ProcessRecipe(ContainerKind.Oven, Breads.Doughs[k], Breads.PartBaked[k],
                Note: "Backofen mit 2 bis 6 Feuerholz heizen (Feuerbohrer oder Fackel); ist das Feuer aus, backt die Nachhitze bis zu vier Teige, zuerst halbgebacken.");
            yield return new ProcessRecipe(ContainerKind.Oven, Breads.PartBaked[k], Breads.Perfect[k], Note: "Noch einmal so lange in der Nachhitze, dann ist das Brot fertig.");
            yield return new ProcessRecipe(ContainerKind.Oven, Breads.Perfect[k], Breads.Charred[k], Note: "Bleibt das Brot im heißen Ofen liegen, verkohlt es.");
        }
        yield return new ProcessRecipe(ContainerKind.Oven, ItemIds.SoakedGrain, ItemIds.Malt,
            Note: $"Keimkorn im heißen Lehmbackofen darren, bis zu {Baking.GrainPerSpot} je Backplatz.");
        yield return new ProcessRecipe(ContainerKind.Oven, ItemIds.RawFillet, ItemIds.FriedFillet,
            Note: $"Wie Brot in der Nachhitze garen, bis zu {Baking.FilletsPerSpot} Filets je Backplatz.");
        yield return new ProcessRecipe(ContainerKind.Oven, ItemIds.RawPie, ItemIds.Pie,
            Note: "Wie Brot in der Nachhitze backen; danach aufs Brotbrett legen und mit dem Messer in vier Stücke schneiden.");
        yield return new ProcessRecipe(ContainerKind.Oven, ItemIds.RawCake, ItemIds.Cake,
            Note: "Wie Brot in der Nachhitze backen; danach aufs Brotbrett legen und mit dem Messer in vier Stücke schneiden.");
        yield return new ProcessRecipe(ContainerKind.FirewoodPile, ItemIds.Firewood, ItemIds.Charcoal, FireRules.PileMax, FireRules.CharcoalMin,
            Note: $"Meiler: Feuerholz mit Umschalt + Rechtsklick stapeln, oben eine Feuerstelle bauen und anzünden, binnen {FireRules.CoverSeconds:0} Sekunden alles mit Erde abdecken; nach {FireRules.CharcoalHours:0} Spielstunden {FireRules.CharcoalMin}–{FireRules.CharcoalMax} Lagen Holzkohle je Stapel zum Abschaufeln.");
        foreach (var k in Enum.GetValues<MealKind>().Where(k => k != MealKind.HerbTea)) // der Tee hat eigene Wege (HealingHerbs.Processes)
        {
            yield return new ProcessRecipe(ContainerKind.Campfire, ItemIds.CookingPot, Cooking.PotMeal(k),
                Note: "Kochtopf in die Feuerstelle, Zutaten in die vier Felder darunter (gleich viele je Feld = Portionen). " + (k switch
                {
                    MealKind.Soup => "Suppe: ein Eimer mit einem Liter Wasser je Portion und mindestens ein Feld Gemüse, dazu mehr Gemüse und höchstens ein Feld Fleisch, Fisch oder Ei. Meerwasser ist zu salzig.",
                    MealKind.Jam => "Marmelade: ein Eimer Honig, Zuckersirup oder Melasse (0,4 Liter je Portion) oder ein Zucker je Portion, dazu zwei oder drei Felder Obst.",
                    MealKind.Compote => "Kompott: ein Eimer mit einem Liter Wasser je Portion, ein Feld Zucker, Sirup oder Honig und ein oder zwei Felder Obst.",
                    _ => "Eintopf: 2 Fleisch oder 2 Gemüse; Brei: 2 Getreide; Rührei: 2 Eier; dazu weitere Zutaten. Honig aus dem Eimer kommt auf Brei und Fleischeintopf.",
                }) + " Jede Zutat bringt ihre eigene Nährstoffgruppe mit.");
            yield return new ProcessRecipe(ContainerKind.Campfire, Cooking.PotMeal(k), Cooking.BowlMeal(k), Needs: ItemIds.Bowl,
                Note: "Mit einer leeren Schüssel in der Hand auf den Kochtopf (in der Feuerstelle oder abgestellt) rechtsklicken: eine Portion. Gegessen wird aus der Schüssel, bis du satt bist; ein Rest bleibt darin, die leere Schüssel auch.");
        }
        foreach (var p in LogWork.Processes()) yield return p; // Stamm spalten, wo er liegt
        foreach (var p in GroundWork.Processes()) yield return p; // Klumpen, Fisch, Brot und Haut am Boden bearbeiten
        foreach (var p in MealItems.Processes()) yield return p; // Steintopf füllen und versiegeln

        foreach (var tea in HealingHerbs.Processes()) yield return tea; // Heilkräutertee im Kochtopf

        // Tiegel auf Feuerstelle oder Esse: Erz, Barren oder alte Werkzeuge schmelzen, in die Gussform am Boden gießen.
        const string how = "Tiegel in die Feuerstelle (oder Esse), den Inhalt in die Felder „Im Tiegel“; Kupfer braucht Holzkohle (über 1084 °C). "
                           + "Die Gussform auf den Boden stellen, den heißen Tiegel in die Hand nehmen und Rechtsklick auf die Form.";
        foreach (MoldShape shape in Enum.GetValues<MoldShape>())
        {
            int cost = Casting.CastUnits(shape);
            int nuggets = (cost + Casting.UnitsPerNugget - 1) / Casting.UnitsPerNugget;
            ushort mold = Metals.Mold(shape);
            int made = Casting.ResultCount(shape);
            if (Metals.CastResult(shape, Metal.Copper) is var cu and not 0)
                yield return new ProcessRecipe(ContainerKind.Casting, ItemIds.CopperNugget, cu, nuggets, made, mold,
                    $"{cost} Einheiten Kupfer (ein Brocken {Casting.UnitsPerNugget}, ein Barren {Casting.UnitsPerIngot}). " + how);
            if (Metals.CastResult(shape, Metal.Tin) is var sn and not 0)
                yield return new ProcessRecipe(ContainerKind.Casting, ItemIds.Cassiterite, sn, nuggets, made, mold,
                    $"{cost} Einheiten Zinn (ein Zinnstein {Casting.UnitsPerNugget}); Zinn schmilzt schon bei 232 °C. " + how);
            if (Metals.CastResult(shape, Metal.Bronze) is var bz and not 0)
                yield return shape == MoldShape.Ingot
                    ? new ProcessRecipe(ContainerKind.Casting, ItemIds.CopperNugget, bz, 18, made, mold,
                        "Bronze: Kupfer und Zinn zusammen in den Tiegel, 18 Kupferbrocken auf 2 Zinnsteine (8 bis 12 % Zinn). " + how)
                    : new ProcessRecipe(ContainerKind.Casting, Metals.Ingot(Metal.Bronze), bz, (cost + Casting.UnitsPerIngot - 1) / Casting.UnitsPerIngot, made, mold,
                        $"{cost} Einheiten Bronze (ein Barren {Casting.UnitsPerIngot}). " + how);
            if (shape == MoldShape.Ingot) // Wismutbronze; steht bei allen drei Zutaten
                foreach (var (part, count) in new[] { (ItemIds.CopperNugget, Casting.BismuthBronzeCopper), (ItemIds.Sphalerite, Casting.BismuthBronzeZinc), (ItemIds.Bismuthinite, Casting.BismuthBronzeBismuth) })
                    yield return new ProcessRecipe(ContainerKind.Casting, part, Metals.Ingot(Metal.BismuthBronze), count, 1, mold, MineralItems.BronzeNote + how);
            foreach (var m in ToolMaterials.Added) // Barren aus Brocken stehen beim Paket Erze (Processes), nicht Barren aus Barren
                if (m.Castable && shape != MoldShape.Ingot && Metals.CastResult(shape, m.Metal) is var own and not 0)
                    yield return new ProcessRecipe(ContainerKind.Casting, Metals.Ingot(m.Metal), own, (cost + Casting.UnitsPerIngot - 1) / Casting.UnitsPerIngot,
                        made, mold, $"{cost} Einheiten {m.Name} (ein Barren {Casting.UnitsPerIngot}), nicht mit anderen Metallen mischen. " + how);
            if (Metals.CastResult(shape, Metal.CastIron) is var ci and not 0)
                yield return new ProcessRecipe(ContainerKind.Casting, ItemIds.PigIron, ci, (cost + Casting.UnitsPerIngot - 1) / Casting.UnitsPerIngot, 1, mold,
                    $"Gusseisen: Roheisen in den Tiegel ({Casting.UnitsPerIngot} Einheiten je Stück, nicht mit anderen Metallen mischen), "
                    + $"schmilzt ab {Heat.MeltPoint(Metal.CastIron):0} °C, also mit Holzkohle. {cost} Einheiten je Form. " + how);
            foreach (var p in GlazingItems.CastProcesses(shape)) yield return p; // Moderne: Glas und Gold
            foreach (var p in GunItems.CastProcesses(shape)) yield return p; // Fernwaffen: Kugeln aus Blei
            foreach (var p in MineralItems.CastProcesses(shape)) yield return p; // Bleibarren aus Bleierz
        }

        // Getränke: Obstpresse
        foreach (var d in Drinks.All.Where(d => d.Fruit != 0 && d.Cup != 0))
            yield return new ProcessRecipe(ContainerKind.FruitPress, d.Fruit, d.Cup, d.FruitCount, d.FruitLiters, ItemIds.Cup,
                $"In der Obstpresse ({d.FruitCount} Früchte geben {d.FruitLiters} Liter): Früchte in den Korb, einen Holzeimer darunter, mit leerer Hand die rechte Maustaste halten. "
                + "Mit dem Tonbecher aus dem Eimer darunter oder aus einem Fass schöpfen (1 Becher = 1 l).");

        // Teil 5: aus Waben presst man Honig in den Eimer, dabei bleibt das Wachs
        yield return new ProcessRecipe(ContainerKind.FruitPress, ItemIds.Honeycomb, ItemIds.Beeswax, 1, 1, ItemIds.Bucket,
            $"In der Obstpresse ({Drinks.CombsPerLiter} Waben je Liter Honig): Waben in den Korb, einen Holzeimer darunter, mit leerer Hand "
            + "die rechte Maustaste halten. Der Honig läuft in den Eimer, je Wabe bleibt ein Stück Bienenwachs.");

        foreach (var p in StuffItems.Processes()) yield return p; // Leinöl
        foreach (var p in SpawnItems.Processes()) yield return p; // Pilzbrut

        // Getränke, Teil 2: Saft wird im Fass zu Wein
        foreach (var d in Drinks.All.Where(d => d.Ferments != 0 && d.Fruit != 0))
        {
            var wine = Drinks.ByLiquid(d.Ferments)!;
            yield return new ProcessRecipe(ContainerKind.Barrel, d.Fruit, wine.Cup, d.FruitCount, d.FruitLiters, ItemIds.Cup,
                $"{d.Name} aus der Obstpresse ins Fass gießen und {d.Hours / 24:0} Spieltage stehen lassen, dann mit dem Tonbecher "
                + $"schöpfen: {wine.Name}. Er steigt leicht zu Kopf.");
        }

        yield return new ProcessRecipe(ContainerKind.Barrel, ItemIds.Malt, ItemIds.CupBeer, Drinks.AleLiters, 1, ItemIds.Cup,
            $"Würze (Wasser und Malz im Fass) {Drinks.AleHours / 24:0} Spieltage stehen lassen: je {Drinks.AleLiters} l wird 1 l Bier. "
            + "Mit dem Tonbecher schöpfen. Es steigt leicht zu Kopf.");

        foreach (var p in Content.GrainBrews.Processes()) yield return p;

        // Getränke, Teil 4: Bier wird in der Destille zu Wodka
        yield return new ProcessRecipe(ContainerKind.Still, ItemIds.CupBeer, ItemIds.CupVodka, Distilling.BeerPerSpirit, 1, ItemIds.Cup,
            $"Destille auf eine brennende Feuerstelle setzen, Bier in den Kessel und Wasser ins Kühlfass gießen: je {Distilling.BeerPerSpirit} l "
            + "Bier tropft 1 l Wodka in die Vorlage (ohne Wasser doppelt so viel Bier). Mit dem Tonbecher Rechtsklick auf die Destille.");

        // Obstbrände: ebenso wird jeder Obstwein in der Destille zu seinem Brand
        foreach (var d in Drinks.All.Where(d => d.Distils != 0 && d.Liquid != ItemIds.BeerLiquid))
        {
            var brandy = Drinks.ByLiquid(d.Distils)!;
            yield return new ProcessRecipe(ContainerKind.Still, d.Cup, brandy.Cup, Distilling.BeerPerSpirit, 1, ItemIds.Cup,
                $"{d.Name} in den Kessel und Wasser ins Kühlfass gießen: je {Distilling.BeerPerSpirit} l tropft 1 l {brandy.Name} in die Vorlage "
                + "(ohne Wasser doppelt so viel). Mit dem Tonbecher Rechtsklick auf die Destille.");
        }

        // Heilmittel: Kräutertinktur und Heiltrank, Schritt für Schritt im Fass und dann mit dem Tonbecher geschöpft
        foreach (var p in HealingTinctures.Processes()) yield return p;

        foreach (var p in Tanning.Processes()) yield return p; // Kalkwasser zum Gerben
        foreach (var p in Content.Chemistry.ChemistryItems.Processes()) yield return p; // Paket Chemistry: Säure, Chromgerbung, robustes Leder
        foreach (var p in LarderItems.SaltProcesses()) yield return p; // Vorrat: Salz sieden, Lake, Pökeln und Einlegen

        // Vintage-Treue 7, Teil 4b: Fass
        foreach (var r in Barrels.All)
            yield return new ProcessRecipe(ContainerKind.Barrel, r.Item, r.Output, r.ItemsPerLiter, r.OutPerLiter, r.Liquid == 0 ? (ushort)0 : ItemIds.Bucket, Barrels.Note(r));
        yield return new ProcessRecipe(ContainerKind.Bloomery, ItemIds.IronOreChunk, ItemIds.Bloom, Smithing.OrePerBloom, 1, BlockIds.BloomeryChimney,
            $"Der Rennofen (8 Feuerziegel) braucht einen Rennofen-Kamin (4 Feuerziegel) auf sich. Je Luppe {Smithing.OrePerBloom} Brocken und ein Stück Holzkohle, Koks, Steinkohle oder Anthrazit, "
            + $"höchstens {Smithing.MaxBlooms} je Brand; ein Brand dauert {Smithing.BloomHours:0} Spielstunden.");
        yield return new ProcessRecipe(ContainerKind.Coffin, Metals.Ingot(Metal.Iron), ItemIds.BlisterSteel, 1, 1, ItemIds.Charcoal,
            $"Zementationsofen: zwei Steinsärge nebeneinander auf sechs Feuerziegelrosten, darauf zwei Deckel, in einer Kammer aus {CoffinFurnace.WallCount} Feuerziegelmauern mit Eisentür und Schornstein "
            + "(den Plan zeigt die Seite „Rennofen, Zementationsofen und Koksofen“). Eisenbarren in Holzkohle oder Koks einpacken (5 je 2 Barren), zwei Blöcke unter jeder Sarghälfte "
            + $"einen Kohlehaufen anzünden und die Tür schließen; ab {Smithing.CementMinTemperature:0} °C werden die Barren in {Smithing.CementHours:0} Spielstunden zu Blasenstahl. "
            + "Ein voller Haufen reicht rund einen Tag, dann nachlegen und wieder anzünden. Den Blasenstahl am Amboss zu Stahl ausschmieden.");
        foreach (ushort coal in new[] { ItemIds.Coal, ItemIds.Lignite })
            yield return new ProcessRecipe(ContainerKind.CokeOven, coal, ItemIds.Coke, Smithing.CokeCoalPerBatch, Smithing.CokePerBatch(coal), BlockIds.FireBrickWall,
            "Koksofen: ein Würfel aus 3 × 3 × 3 Feuerziegelmauern (26), die Mitte bleibt leer, die Koksofentür sitzt mitten in einer Seite. "
            + $"{ItemRegistry.Get(coal).Name} in die Tür legen und anzünden; ab {Smithing.CokeMinTemperature:0} °C wird sie in {Smithing.CokeHours:0} Spielstunden zu Koks "
            + $"(64 Kohle geben {64 / Smithing.CokeCoalPerBatch * Smithing.CokePerBatch(coal)}). Liegt danach noch genug Kohle darin, brennt er gleich weiter. Koks brennt mit {Heat.FuelTemperature(ItemIds.Coke):0} °C.");
        const string finery = "Frischherd: ein Gebläse daneben, die Düse zum Herd, an einem Kraftnetz. Holzkohle, Koks oder Anthrazit und Roheisen "
                              + "hineinlegen, anzünden und im Fenster das Ziel wählen. ";
        yield return new ProcessRecipe(ContainerKind.Finery, ItemIds.PigIron, ItemIds.Bloom, 1, 1, BlockIds.BlastFurnace,
            finery + $"Ziel Schmiedeeisen: ab {Mechanics.FineryWorkTemperature:0} °C je Roheisen {Mechanics.FineryIronSeconds:0} s bei voller Kraft, heraus kommt eine Luppe "
            + "(am Amboss oder im Hammerwerk zum Eisenbarren).");
        yield return new ProcessRecipe(ContainerKind.Finery, ItemIds.PigIron, ItemIds.BlisterSteel, 1, 1, BlockIds.BlastFurnace,
            finery + $"Ziel Stahl: ab {Mechanics.FineryWorkTemperature:0} °C je Roheisen {Mechanics.FinerySteelSeconds:0} s bei voller Kraft, heraus kommt Blasenstahl "
            + "(am Amboss zum Stahlbarren ausschmieden).");
        foreach (var r in Forging.All)
            yield return new ProcessRecipe(ContainerKind.Anvil, r.Input, Content.ToolHeads.HeadOf(r.Output.Id), System.Math.Max(1, r.Ingots), r.Output.Count, Metals.Tool(Metal.Copper, MetalTool.Hammer),
                (r.FromBloom || r.FromBlister
                    ? $"{(r.FromBloom ? "Die Luppe" : "Den Blasenstahl")} in der Esse (Feld „Erhitzen“) glühend machen, auf den Amboss legen und die Schlacke abschlagen, bis ein Barren bleibt. "
                    : $"{r.Volume} Würfel ({r.Ingots} Barren). Den Barren in der Esse (Feld „Erhitzen“) glühend machen, mit Rechtsklick auf den Amboss legen, Vorlage wählen und mit dem Hammer formen. ")
                + $"Schmiedbar ab {Forging.WorkableFrom(r.Metal):0} °C."
                + (Forging.NeedsHandle(r.Output.Id) ? " Am Amboss entsteht nur der Kopf; den Stock als Stiel setzt du im Raster an." : ""));

        // Meilenstein 5: Maschinen mit Kraft aus Wasserrad, Windrad oder Dampfmaschine
        foreach (var m in Mechanics.Recipes)
            yield return new ProcessRecipe(m.Machine, m.Input, m.Output, m.InputCount, m.OutputCount,
                Note: m.Machine == ContainerKind.ElectricFurnace ? $"Braucht {Electrics.FurnaceWatts:0} W Strom; {m.Seconds:0} s {(m.OutputCount > 1 ? $"für {m.OutputCount} Stück" : "je Stück")} bei vollem Strom, mit weniger entsprechend länger."
                    : $"Braucht Kraft über Achsen ({Mechanics.Demand(Mechanics.MachineBlock(m.Machine))}); {m.Seconds:0} s je Stück bei voller Kraft.", Extra: m.Extra, ExtraCount: m.ExtraCount);
        foreach (var p in ChipsItems.Processes()) yield return p;
        foreach (var p in LarderItems.SmokeProcesses()) yield return p; // Räuchern
        foreach (var p in LarderItems.DryProcesses()) yield return p; // Trocknen
        foreach (var p in RollingItems.Processes()) yield return p; // Walzwerk
        foreach (var p in StainlessItems.Processes()) yield return p; // Speiseeis
        foreach (var p in WeaponBench.Processes()) yield return p; // Waffenbank
        foreach (var p in MachiningItems.Processes()) yield return p; // Werkzeugmaschinen, Messing
        foreach (var p in CombPress.Processes()) yield return p;
        foreach (var p in Cooking.CandleProcesses()) yield return p;
        yield return new ProcessRecipe(ContainerKind.Campfire, ItemIds.Tallow, ItemIds.RenderedFat, 1, 1, ItemIds.CookingPot,
            $"Kochtopf ins Feld „Garen“ stellen und nur Talg hineinlegen: Jedes Stück wird zu ausgelassenem Fett. Kocht ab {Cooking.PotMinTemperature:0} °C, der Topf bleibt.");
        yield return new ProcessRecipe(ContainerKind.Campfire, ItemIds.Hide, ItemIds.HideGlue, 1, Bowyer.GluePerHide, ItemIds.CookingPot,
            $"Kochtopf ins Feld „Garen“ stellen, Rohfell und einen Eimer Wasser dazu: je Fell ein Liter. Kocht ab {Cooking.PotMinTemperature:0} °C, der Topf bleibt.");
        yield return new ProcessRecipe(ContainerKind.Campfire, ItemIds.Pyrite, ItemIds.Sulfur, Casting.PyritePerSulfur, 1, ItemIds.Crucible,
            $"Tiegel ins Feld „Garen“ stellen und nur Pyritbrocken hineinlegen. Ab {Casting.SulfurFrom:0} °C schmilzt der Schwefel heraus, ein Holzfeuer reicht; der Tiegel bleibt.");
        yield return new ProcessRecipe(ContainerKind.Campfire, ItemIds.Resin, ItemIds.Pitch, StuffItems.ResinPerPitch, StuffItems.PitchPerLiter, ItemIds.CookingPot,
            $"Kochtopf ins Feld „Garen“ stellen, Harz und ebenso viel Holzkohle dazu. Kocht ab {Cooking.PotMinTemperature:0} °C, der Topf bleibt.", ItemIds.Charcoal, StuffItems.CharcoalPerPitch);
        yield return new ProcessRecipe(ContainerKind.BlastFurnace, ItemIds.IronOreChunk, ItemIds.PigIron, Mechanics.OrePerBlastIngot, 1, ItemIds.Coke,
            $"Hochofen: Herd in der Mitte, ringsum Feuerziegelmauer mit Abstich und Gebläse (Düse zum Herd, Kraft {Mechanics.Demand(BlockIds.BlastFurnace)} hinten), "
            + $"darüber zwei Lagen Schacht. Brennstoff ist Koks oder Anthrazit. Mit Koks {Heat.FuelTemperature(ItemIds.Coke):0} °C, mit Wind bis {Heat.FuelTemperature(ItemIds.Coke) + Mechanics.BlowerHeat:0} °C; "
            + $"ab {Mechanics.BlastWorkTemperature:0} °C geben {Mechanics.OrePerBlastIngot} Erzbrocken ein Roheisen und eine Schlacke, ein Zuschlag (Kalkstein, Kreide, Marmor, Kalk, Branntkalk) reicht für {Mechanics.OrePerFlux}. "
            + "Ein volles Schlackenfeld hält ihn nicht an.");
        foreach (var pack in ContentPacks.All)
            foreach (var p in pack.Processes()) yield return p; // Inhaltspakete
    }

    /// <summary>Rezepte im Raster, die das Ding herstellen. Ganz hinten steht, wie ein Baustoff aus seinen Halbblöcken und Schornsteinen zurückkommt.</summary>
    public static IEnumerable<Recipe> RecipesFor(ushort id) => Recipes.All.Where(r => r.Output.Id == id).OrderBy(r => !World.Shapes.Is(id) && r.Inputs.All(World.Shapes.Is));

    /// <summary>Rezepte im Raster, die das Ding als Zutat oder als Werkzeug brauchen (dort Treppen und Halbblöcke nur mit einem Baustoff).</summary>
    public static IEnumerable<Recipe> RecipesUsing(ushort id)
    {
        var tool = ItemRegistry.Tool(id);
        return Recipes.All.Where(r => Enumerable.Range(0, r.Inputs.Length).Any(i => r.Takes(i, id))
            || r.Tools.Any(t => Recipes.Serves(tool, t)) && ShapeItems.StandsForTool(r) && !OreLumps.IsOtherGrade(r.Inputs[0]));
    }

    public static IEnumerable<ProcessRecipe> ProcessesFor(ushort id) => Processes().Where(p => p.Output == id);

    /// <summary>Verfahren, die das Ding als Ausgangsstoff oder Hilfsmittel brauchen (am Amboss jeder Hammer, der schmieden kann).</summary>
    public static IEnumerable<ProcessRecipe> ProcessesUsing(ushort id)
    {
        bool hammer = ToolForms.CanForge(ItemRegistry.Tool(id));
        ushort main = Ores.MainChunk(id); // Verfahren nennen nur die Hauptsorte eines Brockens
        return Processes().Where(p => p.Input == main || p.Input == id || LogWork.Means(p, id) || SpawnItems.Means(p, id) || p.Needs == id || LogWork.WorksWith(p, id) || p.Extra == id || hammer && p.Station == ContainerKind.Anvil);
    }

    private static string Celsius(double t) => t < 0 ? "−" + (-t).ToString("0") : t.ToString("0");

    /// <summary>Wo man es findet, falls es nicht (nur) hergestellt wird. Leer, wenn es nichts zu sagen gibt.</summary>
    public static string Source(ushort id)
    {
        string found = Found(id), monsters = string.Join(", ", Creatures.All.Where(c => c.Category == CreatureCategory.Monster)
            .SelectMany(c => c.Drops.Where(d => d.Item == id).Select(d => $"{c.Name} ({d.Often})")));
        string small = string.Join(" oder ", Creatures.All.Where(c => WaterCreatures.DropsWhole(c.Kind) && c.Drops.Any(d => d.Item == id)).Select(c => c.Name));
        bool sentences = found.EndsWith('.'); // ganze Sätze: Was dazukommt, ist ein eigener
        if (small.Length > 0) return $"{small} erlegen{(found.Length == 0 ? "" : sentences ? ". " + found : "; auch " + found)}";
        return monsters.Length == 0 ? found : $"{(found.Length == 0 ? "" : sentences ? found + " Auch " : found + "; auch ")}Beute von Monstern: {monsters}";
    }

    private static string Found(ushort id)
    {
        if (Clays.IsGlazed(id))
            return "Glasiertes und Bemaltes macht niemand selbst: Handwerkshändler und Luxushändler verkaufen es, und in Ruinen steht manchmal ein Stück";
        id = Clays.Base(WoodVariants.Oak(id));
        if (ContentPacks.Owner(id)?.Source(id) is { } own) return own; // Inhaltspakete
        if (id == OreIds.ObsidianChunk) return ContentPacks.Of(ContentId.Ores).Source(id)!; // Kennung der Steinzeit-Werkstoffe, der Text steht im Paket Ores
        if (Clutter.Is(id))
            return Clutter.PieceOf(id)!.In == ClutterPlace.Beach
                ? "Liegt angeschwemmt am Meeresstrand, selten; herstellen kann man ihn nicht. Was man findet, "
                   + "ist morsch und zerfällt beim Abbauen: erst mit Pechleim wiederherstellen (Rechtsklick), dann abbauen"
                : Clutter.PieceOf(id)!.In == ClutterPlace.Under
                ? "Steht in verschütteten Anlagen unter der Erde, und manche Händler verkaufen ihn; herstellen kann man ihn nicht. Was man findet, "
                   + "ist morsch und zerfällt beim Abbauen: erst mit Pechleim wiederherstellen (Rechtsklick), dann abbauen"
                : "Steht in Ruinen und verlassenen Bauwerken der Welt, und manche Händler verkaufen ihn; herstellen kann man ihn nicht. Was man findet, "
                   + "ist morsch und zerfällt beim Abbauen: erst mit Pechleim wiederherstellen (Rechtsklick), dann abbauen";
        if (Healing.Source(id) is { } healing) return healing;
        if (IceItems.Source(id) is { } frozen) return frozen;
        if (BuildBlocks.Source(id) is { } ruin) return ruin;
        if (MoreBlocks.Source(id) is { } more) return more;
        if (GunItems.Source(id) is { } powder) return powder;
        if (BagItems.Source(id) is { } reed) return reed;
        if (Boards.Source(id) is { } sawn) return sawn;
        if (StuffItems.Source(id) is { } wild) return wild;
        if (BerryItems.Source(id) is { } berry) return berry;
        if (SpawnItems.Source(id) is { } grown) return grown;
        if (id == TorchHolders.Old.First) return "Hängt in den Mauern alter Wachtürme, Kapellen und Burgen der Welt und liegt in alten Truhen der Eisenzeit; herstellen kann man ihn nicht";
        if (RuinChests.Is(id))
            return "Steht in Bauwerken der Welt (Lager, Ruinen, Türme, Burgen), je weiter vom Start, desto jünger ihre Zeit; Rechtsklick öffnet sie, füllt sie "
                   + "mit Beute und macht sie zur gewöhnlichen Truhe; zerschlagen gibt sie eine Truhe, die Beute fällt heraus";
        if (CrystalOres.KindOf(id) is var (crystalKind, _))
            return $"Selten beim Abbau von {(crystalKind switch { 0 => "Kupfererz", 1 => "Zinnerz", _ => "Eisenerz" })} (1 % je Block, Güte wie das Erz); " +
                   "enthält viel mehr Metall als ein Klumpen; Hammer, Klöpfel oder Schlägel zerschlagen es auf hartem Boden in Brocken";
        if (Soil.IsDirt(id) && id != BlockIds.PlantingSoil)
            return Soil.Tier(id) switch
            {
                0 => $"Erde oder Grasboden in trockenen Gegenden abbauen (sehr arm, {Soil.Percent(0)} %: ohne Dünger wächst darauf fast nichts)",
                4 => "Selten: kleine Flecken sehr dunkler Erde, verstreut in nicht zu trockenem Land",
                3 => "Erde oder Grasboden in feuchten Gegenden und nah am Wasser abbauen",
                _ => "Erde oder Grasboden abbauen; die Fruchtbarkeit hängt von der Feuchtigkeit der Gegend ab",
            };
        string fromAnimals = string.Join(", ", Creatures.All.Where(c => Remains.LeavesCarcass(c) && c.Drops.Any(d => d.Item == id))
            .Select(c => c.Armor > 0 ? $"{c.Name} ({Combat.ArmorText(c.Armor)})" : c.Name));
        if (fromAnimals.Length > 0) return $"Kadaver mit dem Messer ausnehmen: {fromAnimals}";
        return id switch
        {
            ItemIds.Antler => "Einen Rehbock mit fertigem Gehörn erlegen und den Kadaver mit dem Messer ausnehmen, oder im März sein abgeworfenes aufheben",
            ItemIds.Quark => $"Milch ins Fass gießen und ein Stück Eingelegtes hineinlegen: nach {Dairy.CurdHours:0} Spielstunden geben {Dairy.CurdLiters} l {Dairy.QuarkPerBatch} Quark",
            ItemIds.Cheese => $"Frischen Käse im Keller reifen lassen ({Dairy.RipenMinutes / 1440} Tage)",
            ItemIds.Slag => $"Fällt im Hochofen mit dem Roheisen an: je {Mechanics.OrePerBlastIngot} Erzbrocken eine Schlacke (Feld „Schlacke“ am Abstich). Ist das Feld voll, läuft sie ab und ist weg",
            BlockIds.Stone => "Gewöhnlichen grauen Stein gibt es nur in alten Ruinen, dort abbauen; braucht eine Kupferspitzhacke; ganz bleibt der Block nur, wenn man beim Abbauen schleicht",
            BlockIds.Granite => "Granit abbauen: im Schild und im Hochgebirge bis obenhin, sonst tief unter allen Schichten; braucht eine Kupferspitzhacke; ganz bleibt der Block nur, wenn man beim Abbauen schleicht",
            BlockIds.Sandstone => "Sandstein abbauen: in den Schichten der Tafel und der Becken; braucht eine Kupferspitzhacke; ganz bleibt der Block nur, wenn man beim Abbauen schleicht",
            BlockIds.Slate => "Schiefer abbauen: dunkle Schichten in Tafel und Becken, viel davon im Faltengürtel; braucht eine Kupferspitzhacke; ganz bleibt der Block nur, wenn man beim Abbauen schleicht",
            BlockIds.Basalt => "Basalt abbauen: im Vulkanland gleich unter der Erde; braucht eine Kupferspitzhacke; ganz bleibt der Block nur, wenn man beim Abbauen schleicht",
            ItemIds.StoneChunk => "Lose Steine vom Boden aufheben (im Gebirge häufiger); sie zeigen, welches Gestein darunter liegt",
            ItemIds.WashPanSand => "Mit der leeren Waschpfanne Rechtsklick auf Sand; reicht für 8 Durchgänge, je Durchgang im Wasser stehend die rechte Maustaste halten",
            ItemIds.CrucibleMolten => "Tiegel mit Erz, Barren oder alten Werkzeugen in der Feuerstelle oder Esse schmelzen; abgekühlt erstarrt das Metall, zurück im Feuer wird es wieder flüssig",
            ItemIds.WashPanGravel => "Mit der leeren Waschpfanne Rechtsklick auf Kies; reicht für 8 Durchgänge, je Durchgang im Wasser stehend die rechte Maustaste halten",
            BlockIds.Sand => "Sand am Strand, an Ufern und in der Wüste abbauen; er hat die Farbe des Gesteins, das dort liegt, und jede Sorte taugt gleich",
            BlockIds.Fern => "In Wäldern abbauen, mehr wo es feucht ist; setzen oder in Topf und Kübel stellen",
            BlockIds.PricklyPear => "In Wüsten und trockenen Gegenden; mit dem Messer geschnitten kommt die ganze Pflanze mit, von Hand gibt sie nur ihre Feigen",
            BlockIds.OrganCactus => "In Wüsten und trockenen Gegenden; mit dem Messer am Fuß geschnitten kommt er ganz mit, sonst bleiben nur Stöcke",
            BlockIds.WaterLily => "Auf Seen und Teichen (ab 4 °C im Jahresmittel) mit der Hand pflücken; schwimmt auf jedem ruhigen Wasser",
            BlockIds.WaterLilyBloom => "Auf Seen und Teichen, etwa jede fünfte Seerose blüht; schwimmt auf jedem ruhigen Wasser",
            BlockIds.Pondweed => "Auf Seen und Teichen (ab 4 °C im Jahresmittel) mit der Hand pflücken; seine Blätter schwimmen auf jedem ruhigen Wasser",
            BlockIds.GlowShroom => Content.LateItems.Source(id)!,
            BlockIds.BigLeaf => "Im Unterholz warmer, feuchter Wälder mit der Hand abbauen; Zierde",
            BlockIds.Bromeliad => "Am Boden warmer, feuchter Wälder mit der Hand abbauen; Zierde",
            BlockIds.BarrelCactus => "In Wüsten und trockenen Gegenden mit der Hand abbauen (mit dem Messer geschnitten gibt er Trockengras); setzen oder in Topf und Kübel stellen",
            BlockIds.Shells => "Am Meeresstrand vom Boden aufheben; in der Mühle gemahlen wird jede zu 2 Kalk",
            BlockIds.Gravel => "Kies in Flüssen, Seen, Höhlen und in der Tundra abbauen; er hat die Farbe des Gesteins, das dort liegt, und jede Sorte taugt gleich",
            BlockIds.Log => "Baum mit dem Beil fällen: Er fällt ab dem getroffenen Stamm ganz, jeder Stamm kostet einen Punkt Haltbarkeit (ohne Beil gibt es kein Holz)",
            BlockIds.Leaves => "Nur mit dem Befehl /gib, Laub gibt beim Abbauen und Fällen manchmal Stöcke und Eichensamen; ohne Stamm in der Nähe verschwindet es",
            ItemIds.OakSeed => "Laub abbauen (selten), verzweigtes Laub etwas öfter; Umschalt + Rechtsklick auf Erde pflanzt ihn: keimt nach 1 bis 2 Tagen, wird nach 10 bis 18 Tagen ein Baum; wächst nur, solange es mindestens 5 °C warm ist",
            ItemIds.Stick => "Lose Stöcke im Wald vom Boden aufheben, verzweigtes Laub (innen in der Krone) abbauen, oder Laub (selten)",
            ItemIds.Firewood => "Baumstümpfe im Wald (keine morschen), angeschwemmte Stämme am Meeresstrand oder eine Mittelmeerzypresse mit dem Beil abbauen; versunkene Stämme am Grund von Seen und Meer gehen auch von Hand",
            ItemIds.Lime => $"Muscheln vom Meeresstrand in der Mühle mahlen oder Riesenmuscheln im warmen Meer abbauen (je ein Kalk); auch Miesmuscheln, Flussmuscheln, Wasserschnecken und Seepocken ({WaterlifeItems.ShellChance * 100:0} %)",
            ItemIds.Flint => "Loser Feuerstein am Boden: liegt über Feuersteinadern in Sandstein, Schiefer, Kalkstein und Kreide (4 bis 5 Blöcke tief); die Ader lässt sich von Hand abbauen. Auswaschen mit der Pfanne aus Kies (manchmal)",
            ItemIds.DryGrass => "Hohes Gras mit dem Messer schneiden: der Stummel wächst in 200 Stunden nach; für Feuerstelle, Brenngrube, Fackel, Lehmputz, Stampflehm und Graskleidung",
            ItemIds.FlaxSeeds => "Wilden Flachs abbauen (feuchte Wiesen, nicht im Wald), reif mehr; auf dem Acker säen",
            ItemIds.FlaxFibers => "Reifen Flachs ernten (3,5 bis 4,5 Fasern je Pflanze); vier im Quadrat ergeben Flachszwirn",
            ItemIds.FlaxGrain => "Reifen Flachs ernten (Leinsamenkörner, essbar); in der Mühle zu Leinmehl",
            BlockIds.WattleDaub => "Flechtzaun mit Lehmputz bestreichen (Rechtsklick): erst 6, dann zweimal je 1",
            BlockIds.TorchUnlit => "Zwei Trockengras über einem Stock; brennende Feuerstelle oder Fackel 2 s anhalten zündet den ganzen Stapel an",
            BlockIds.Torch => "Unangezündete Fackel an einer brennenden Feuerstelle oder Fackel anzünden; gesetzt brennt sie 48 Stunden, dann ist sie aus. Steht auf dem Boden oder steckt an einer Wand",
            ItemIds.ClayBall => "Blauen Ton am Ufer und unter dem Meeresspiegel abbauen (4–5 Klumpen je Block); selten in der Waschpfanne",
            ItemIds.FireClay => "Feuertonerde abbauen: helle Nester in Sand und Kies aus Bauxit (4–5 Klumpen je Block)",
            ItemIds.RedClayBall => "Roten Ton abbauen: Flecken unter der Grasnarbe im Land, nicht in Wüste und Kälte (4–5 Klumpen je Block); formt sich wie blauer Ton",
            ItemIds.Quartz => "Quarzgänge tief im Gestein und Kristalle in Höhlen abbauen; selten beim Auswaschen von Sand oder Kies in der Waschpfanne (3 %)",
            ItemIds.GoldNugget => $"Sehr selten beim Auswaschen von Sand oder Kies in der Waschpfanne (0,4 %); {GlazingItems.NuggetsPerIngot} geben im Tiegel einen Goldbarren",
            BlockIds.SkepBees => "Entsteht, wenn ein Volk in einen leeren Bienenkorb zieht; abgebaut nimmt man ihn mit dem Volk mit",
            BlockIds.StrawBag => "Braucht zwei freie Blöcke hintereinander auf festem Boden; müde Rechtsklick: schlafen, die Zeit läuft schneller, bis man ausgeschlafen ist. Wärmt etwas, zehrt weniger; zerfällt nach einer Nacht",
            BlockIds.FurBag => "Braucht zwei freie Blöcke hintereinander auf festem Boden; müde Rechtsklick: schlafen. Wärmer als Stroh, zehrt deutlich weniger; mit Linksklick nimmt man ihn wieder mit",
            BlockIds.DownBag => "Braucht zwei freie Blöcke hintereinander auf festem Boden; müde Rechtsklick: schlafen. Der wärmste Schlafsack, zehrt am wenigsten; mit Linksklick nimmt man ihn wieder mit",
            BlockIds.StrawBed => "Müde Rechtsklick: schlafen, wie im Fellschlafsack. Wer darin geschlafen hat, steht nach dem Tod wieder an diesem Bett auf",
            BlockIds.FeatherBed => "Das beste Bett: wärmer als jeder Schlafsack, zehrt am wenigsten. Wer darin geschlafen hat, steht nach dem Tod wieder hier auf",
            ItemIds.Honeycomb => $"Einen vollen Bienenkorb abbauen ({Bees.CombsPerSkep} Waben) oder einen wilden Bienenstock an einem Stamm ({Bees.CombsPerHive} Waben); mit dem Messer aus "
                                 + "Klotzbeute oder vollem Rähmchen schneiden; Bienen stechen",
            ItemIds.Beeswax => "Beim Auspressen von Honigwaben, mit der Hand über einem Eimer oder in der Obstpresse; füllt die Öllampe wie Talg, wird zu Kerzen und Wachsplatten und versiegelt den Steintopf",
            ItemIds.CupMead => "Honig aus der Presse im Fass gären lassen, dann mit dem Tonbecher Rechtsklick auf das Fass",
            BlockIds.GrapeVine => "Wilde Weinreben wachsen am Waldrand in mildem Klima; abbauen und auf Erde oder Gras setzen, von Juni bis Oktober wachsen Trauben",
            ItemIds.Grapes => "Eine Weinrebe mit Trauben mit Rechtsklick ernten (3 bis 6 Stück); essbar (Obst), in der Obstpresse zu Saft",
            ItemIds.CupGrapeWine => "Traubensaft im Fass gären lassen, dann mit dem Tonbecher Rechtsklick auf das Fass",
            ItemIds.SoakedGrain => "Körner (Dinkel, Roggen, Reis, Amaranth) ins Feld „Zutat“ eines Fasses mit Wasser legen: 1 l für 4 Körner",
            ItemIds.Malt => "Keimkorn im heißen Lehmbackofen darren (Rechtsklick legt es hinein)",
            ItemIds.CupBeer => "Malz und Wasser im Fass als Würze gären lassen, dann mit dem Tonbecher Rechtsklick auf das Fass",
            ItemIds.CupVodka => "Bier in der Destille auf einer brennenden Feuerstelle brennen, dann mit dem Tonbecher Rechtsklick auf die Destille",
            ItemIds.CupBerryWine => "Beerensaft im Fass gären lassen, dann mit dem Tonbecher Rechtsklick auf das Fass",
            ItemIds.CupPineappleWine => "Ananassaft im Fass gären lassen, dann mit dem Tonbecher Rechtsklick auf das Fass",
            ItemIds.CupGrapeJuice => "Mit dem Tonbecher Rechtsklick auf die Obstpresse oder ein Fass mit Traubensaft",
            ItemIds.JugJuice or ItemIds.JugWine => "Mit dem Tonkrug Rechtsklick auf ein Fass mit Saft, Bier, Met oder Wein; er nimmt die Frist mit und lässt sich wieder ins Fass gießen",
            ItemIds.CupBerryJuice => "Mit dem Tonbecher Rechtsklick auf die Obstpresse oder ein Fass mit Beerensaft",
            ItemIds.CupPineappleJuice => "Mit dem Tonbecher Rechtsklick auf die Obstpresse oder ein Fass mit Ananassaft",
            ItemIds.WheatSeeds => "Wilden Dinkel abbauen (Wiesen, nicht im Wald), oder Dinkel ernten; auf dem Acker säen, reif nach etwa 16 Tagen",
            ItemIds.Wheat => "Reifen Dinkel ernten (6 ± 1 Körner, wild nur ein Viertel); Hühnerfutter",
            ItemIds.Carrot => "Wilde Möhren abbauen (Wiesen, nicht im Wald), oder reife Möhren ernten (11 ± 2)",
            ItemIds.CarrotSeeds => "Möhren abbauen (wild oder vom Acker); auf dem Acker säen, reif nach etwa 9 Tagen",
            ItemIds.Onion => "Wilde Zwiebeln abbauen (Wiesen, nicht im Wald), oder reife Zwiebeln ernten (12 ± 2); braucht Phosphor, verträgt keinen Frost",
            ItemIds.OnionSeeds => "Zwiebeln abbauen (wild oder vom Acker); auf dem Acker säen, reif nach etwa 17 Tagen",
            ItemIds.Turnip => "Wilde Rüben abbauen (Wiesen, nicht im Wald), oder reife Rüben ernten (7 ± 1); wächst schnell, mag keine Hitze über 27 °C",
            ItemIds.TurnipSeeds => "Rüben abbauen (wild oder vom Acker); auf dem Acker säen, reif nach etwa 9 Tagen",
            ItemIds.Rye => "Reifen Roggen ernten (4 bis 7 Körner, wild nur ein Viertel); hält Kälte bis −12 °C aus; in der Mühle zu Roggenmehl; Hühnerfutter",
            ItemIds.RyeSeeds => "Wilden Roggen abbauen (Wiesen, nicht im Wald), oder Roggen ernten; auf dem Acker säen, reif nach etwa 16 Tagen",
            _ when LaidLogs.IsPeeled(id) => LaidLogs.HasBark(LaidLogs.LogOf(id)) ? $"{Trees.DefOf(id)!.Name}: den Stamm am Boden mit dem Messer schälen, dabei fallen {Tanning.BarkPerLog} Stück Rinde ab"
                : $"{Trees.DefOf(id)!.Name}: den Stamm am Boden mit dem Messer schälen und abbauen; Rinde zum Gerben gibt er nicht",
            _ when id != BlockIds.Log && Trees.IsLog(id) && Trees.DefOf(id) is { } tree =>
                $"{tree.Name} mit dem Beil fällen: wächst bei einem Jahresmittel von {Celsius(tree.Min)} bis {Celsius(tree.Max)} °C und Regen {tree.RainMin:0} bis {tree.RainMax:0} (von 255); zählt als Stamm wie Eiche",
            ItemIds.BambooStakes => "Bambus mit dem Beil fällen: jedes Rohrstück gibt ein Bündel; wächst bei 25 bis 40 °C, wo es nass ist; vier Bündel im Quadrat geben gestapelten Bambus",
            _ when !Nature.IsBranchy(id) && id != BlockIds.Leaves && Trees.IsLeaves(id) =>
                "Nur mit dem Befehl /gib; gibt beim Abbauen und Fällen manchmal einen Stock, ohne Stamm in der Nähe verschwindet es",
            ItemIds.Cabbage => "Wilden Kohl abbauen (selten, gemäßigte Wiesen), oder reifen Kohl ernten (2 Köpfe); zehrt Stickstoff, −5 bis 35 °C",
            ItemIds.CabbageSeeds => "Kohl abbauen (wild oder vom Acker); auf dem Acker säen, reif nach etwa 14 Tagen",
            ItemIds.Parsnip => "Wilde Pastinaken abbauen (1 bis 22 °C), oder reife ernten (12 ± 2); zehrt Phosphor, hält Kälte bis −10 °C aus",
            ItemIds.ParsnipSeeds => "Pastinaken abbauen (wild oder vom Acker); auf dem Acker säen, reif nach etwa 18 Tagen",
            ItemIds.Soybean => "Wilde Sojabohnen abbauen (warm, 20 bis 40 °C), oder reife ernten (6 ± 1); roh nicht essbar, im Kochtopf; hält sehr lange",
            ItemIds.SoybeanSeeds => "Sojabohnen abbauen (wild oder vom Acker); auf dem Acker säen, reif nach etwa 11 Tagen",
            ItemIds.Peanut => "Wilde Erdnüsse abbauen (heiß, 25 bis 40 °C), oder reife ernten (10 ± 2); zehrt Phosphor, braucht über 10 °C; hält sehr lange",
            ItemIds.PeanutSeeds => "Erdnüsse abbauen (wild oder vom Acker); auf dem Acker säen, reif nach etwa 23 Tagen",
            ItemIds.Amaranth => "Reifen Amaranth ernten (2 bis 4 Körner); warm (17 bis 42 °C), braucht über 6 °C; in der Mühle zu Amaranthmehl; Hühnerfutter",
            ItemIds.AmaranthSeeds => "Wilden Amaranth abbauen (warme Wiesen), oder Amaranth ernten; auf dem Acker säen, reif nach etwa 18 Tagen",
            ItemIds.Sunflower => "Reife Sonnenblumen ernten (5 bis 8 Kerne); 15 bis 36 °C, trockenere Wiesen; im Kochtopf, in der Mühle zu Sonnenblumenmehl; Hühnerfutter",
            ItemIds.SunflowerSeeds => "Wilde Sonnenblumen abbauen, oder Sonnenblumen ernten; auf dem Acker säen, reif nach etwa 17 Tagen",
            // Vintage-Treue 8, Teil 3
            ItemIds.Rice => "Reifen Reis ernten (5 bis 8 Körner); heiß und nass (22 bis 40 °C), braucht über 8 °C; in der Mühle zu Reismehl; Hühnerfutter",
            ItemIds.RiceSeeds => "Wilden Reis abbauen (heiße, nasse Wiesen), oder Reis ernten; auf dem Acker säen, reif nach etwa 20 Tagen",
            ItemIds.CassavaRaw => "Reifen Maniok ernten (14 bis 18), kurz vor reif 4 bis 6; roh giftig: im Fass mit 1 Liter Wasser je Stück einweichen",
            ItemIds.CassavaSoaked => "Rohen Maniok im Fass mit Wasser einweichen (1 Liter je Stück); das Messer darüber schält ihn",
            ItemIds.Cassava => "Eingeweichten Maniok mit dem Messer darüber schälen; essbar, im Kochtopf als Gemüse, in der Mühle zu Maniokmehl",
            ItemIds.CassavaSeeds => "Wilden Maniok abbauen (heiß, eher trocken, am Waldrand), oder Maniok ernten; auf dem Acker säen, reif nach etwa 45 Tagen",
            ItemIds.Pineapple => "Reife Ananas ernten (eine je Pflanze); heiß und sehr nass (26 bis 45 °C, im Wald); das Messer darüber gibt 12 Scheiben",
            _ when Breads.IsPerfect(id) => $"Teig dieses Getreides im heißen Lehmbackofen backen (bis zu vier auf einmal); am Boden oder auf dem Tisch mit dem Messer geschnitten gibt das Brot {Breads.Slices(Breads.KindOf(id))} Scheiben",
            _ when Breads.IsPartBaked(id) => "Entsteht im Lehmbackofen auf halbem Weg vom Teig zum Brot; wieder hineingelegt backt es fertig",
            _ when Breads.IsCharred(id) => "Entsteht, wenn Brot im heißen Ofen liegen bleibt, oder gleich an der Feuerstelle aus Teig oder Brot",
            ItemIds.BreadSlice => "Ein fertiges Brot auf den Boden oder einen Tisch legen und mit dem Messer schneiden: 2 bis 4 Scheiben",
            ItemIds.RenderedFat => "Talg im Kochtopf auslassen; hält sich und fettet rohe und gesalzene Häute ein",
            ItemIds.RawPie => "Aufs Brotbrett 2 Teig, dann 4 Schichten Füllung zu je 2 Stück, Deckel aus 1 Teig wahlweise; mit leerer Hand nehmen",
            ItemIds.Pie => "Eine rohe Pastete im Lehmbackofen backen",
            ItemIds.PieSlice => "Eine gebackene Pastete aufs Brotbrett legen und mit dem Messer anschneiden: 4 Stücke",
            ItemIds.RawCake => "Aufs Brotbrett 2 Mehl, dann ein Ei, zweimal Obst, wer mag, einen Zucker, und zuletzt Milch aus dem Eimer; mit leerer Hand nehmen",
            ItemIds.Cake => "Einen rohen Rührkuchen im Lehmbackofen backen",
            ItemIds.CakeSlice => "Einen Rührkuchen aufs Brotbrett legen und mit dem Messer anschneiden: 4 Stücke",
            ItemIds.OpenBread => "Aufs Brotbrett eine Brotscheibe legen, bis zu drei Beläge dazu und mit leerer Hand nehmen",
            ItemIds.Sandwich => "Aufs Brotbrett eine Brotscheibe, bis zu drei Beläge oder das Rührei aus der Schüssel, eine zweite Scheibe; mit leerer Hand nehmen",
            ItemIds.PineappleSlice => "Das Messer über einer Ananas gibt 12 Scheiben; essbar (Obst), hält nur zwei Tage",
            ItemIds.PineappleSeeds => "Wilde Ananas abbauen, oder Ananas ab Stufe 11 ernten; auf dem Acker säen, reif nach etwa 54 Tagen",
            ItemIds.Pumpkin => "Reife Kürbisse an den Ranken abbauen (der Acker treibt sie aus der Kürbispflanze), oder wilde Kürbisse; das Messer darüber gibt 4 Stücke",
            ItemIds.PumpkinSlice => "Das Messer über einem Kürbis gibt 4 Stücke; essbar, im Kochtopf als Gemüse",
            ItemIds.PumpkinSeeds => "Einen Kürbis allein ins Raster legen; auf dem Acker säen: ab Stufe 3 treibt die Pflanze Ranken, an blühenden Ranken wachsen Kürbisse",
            ItemIds.Fennel => "Reifen Fenchel ernten (9 bis 13), kurz vor reif 2 bis 4; kühl (−10 bis 18 °C), hält Kälte bis −8 °C aus; im Kochtopf",
            ItemIds.FennelSeeds => "Wilden Fenchel abbauen (kühle Wiesen), oder Fenchel ernten; auf dem Acker säen, reif nach etwa 24 Tagen",
            ItemIds.Licorice => "Reifes Süßholz ernten (9 bis 13), kurz vor reif 2 bis 4; warm (18 bis 36 °C), eher trocken; nicht essbar, aber ein Heilkraut für den Tee",
            ItemIds.LicoriceSeeds => "Wildes Süßholz abbauen (warme, trockene Wiesen), oder Süßholz ernten; auf dem Acker säen, reif nach etwa 24 Tagen",
            ItemIds.Egg => "Hennen legen mit genug Futter Eier ins Legenest, ohne Nest manchmal auf den Boden",
            ItemIds.FertileEgg => "Hennen legen es ins Legenest, wenn ein Hahn höchstens 12 Blöcke entfernt ist; ein volles Nest brütet eine Henne in 5 Tagen aus",
            BlockIds.Henbox => "Bretter mit Trockengras in der Mitte (3 × 2); Hennen legen bis zu 3 Eier hinein, im Nest verderben sie nicht. Rechtsklick nimmt sie heraus",
            BlockIds.Trough => $"Bretter als Trog (3 × 2); Futter mit Rechtsklick hinein, Tiere bis {Chickens.TroughRange:0} Blöcke weit fressen daraus: Hühner Körner, Wildschweine Getreide, Obst und Gemüse, Wildschafe, Ziegen und Rinder Getreide, Gemüse und Trockengras (keine Pastinaken, kein Reis). Fleisch nimmt der Trog nicht auf",
            ItemIds.Rot => "Essen, das zu lange liegt, verdirbt dazu",
            ItemIds.SmokedHam => "Gepökeltes Fleisch an ein Räuchergestell hängen",
            ItemIds.CuredPoultry => "Rohes Geflügel mit Salz im Fass pökeln. Hält viele Jahre und schmeckt ohne Feuer",
            ItemIds.CuredBushmeat => "Rohes Raubtierfleisch mit Salz im Fass pökeln. Hält viele Jahre und schmeckt ohne Feuer",
            ItemIds.PickledSoybeans => "Sojabohnen in Lake einlegen; eiweißreich, hält ein gutes halbes Jahr",
            ItemIds.Bone => "Knochen erlegter Tiere aufsammeln: bleiben nach dem Ausnehmen liegen oder wenn ein Kadaver verwest ist",
            ItemIds.Manure => "Gefütterte und gezüchtete Tiere lassen ihn ab und zu fallen",
            ItemIds.WoodAsh => "Bleibt manchmal zurück, wenn in Feuerstelle, Lehmbackofen oder Kochherd Brennstoff ausbrennt (je länger er brennt, desto eher)",
            ItemIds.CopperNugget => "Lose Brocken am Boden (liegen über Kupferlagerstätten), Sand oder Kies mit der Waschpfanne auswaschen, oder Kupferkies abbauen (Kupferspitzhacke) und den Klumpen mit dem Hammer zerschlagen. Malachitbrocken geben genauso viel Kupfer",
            ItemIds.Cassiterite => "Loser Zinnstein am Boden, sehr selten in der Waschpfanne (1 zu 5000), oder Zinnerz abbauen (Kupferspitzhacke) und den Klumpen mit dem Hammer zerschlagen; etwa ein Fünftel so häufig wie Kupfer, am ehesten in Granitgegenden",
            ItemIds.IronOreChunk => "Lose Brocken am Boden, in der Waschpfanne, oder Hämatit abbauen (Bronzespitzhacke) und den Klumpen mit dem Hammer zerschlagen. Limonit- und Magnetitbrocken geben genauso viel Eisen",
            ItemIds.Saltpeter => "Salpetergestein abbauen (weiße Krusten an Höhlenwänden, vor allem in Kalkstein, Kreide und Sandstein); braucht eine Kupferspitzhacke",
            ItemIds.Phosphorite => "Phosphoritgestein abbauen (dünne Lagen im Schichtgestein, 10 bis 45 Blöcke tief); braucht eine Kupferspitzhacke",
            BlockIds.Limestone => "Kalkstein abbauen: helle Schichten in Tafel, Becken und Karst; braucht eine Kupferspitzhacke; ganz bleibt der Block nur, wenn man beim Abbauen schleicht",
            BlockIds.CopperOre or BlockIds.TinOre or BlockIds.IronOre
                => "Nur mit dem Befehl /gib, Erz gibt beim Abbauen einen Klumpen. Es gibt es arm, mittel, reich und ergiebig (je Lagerstätte eine Güte, in der Tiefe oft eine bessere); "
                   + $"der Hammer macht aus dem Klumpen {MineralItems.Yields(id)} Brocken",
            BlockIds.SaltpeterOre or BlockIds.PhosphoriteOre => "Nur mit dem Befehl /gib, beim Abbauen gibt es Brocken",
            ItemIds.Tallow => "Kadaver von Wolf, Bär, Wildschwein und Wildschaf mit dem Messer ausnehmen (schwere Tiere geben mehr); essbar, für Öllampe und Kerzen",
            _ when Tanning.Source(id) is { } tanned => tanned,
            ItemIds.Coal => "Kohleflöze abbauen: flache, weite Lagen im Schichtgestein unter Ebenen; braucht eine Bronzespitzhacke",
            BlockIds.CoalOre => "Nur mit dem Befehl /gib, Kohle gibt beim Abbauen Steinkohle",
            _ when Sleeping.Of(id) is { Epoch: > 0 } bed => SleepHelp(bed),
            _ when Gratings.Help(id) is { } grating => grating,
            _ when Lamps.Of(id) is { Shape: LampKind.Lantern or LampKind.SmallLantern } lantern => LanternHelp(lantern),
            _ when Lamps.Of(id) is { } lamp => LampHelp(lamp),
            _ when Stoves.Of(id) is { } stove => StoveHelp(stove),
            _ when ElectricHelp(id) is { Length: > 0 } electric => electric, // Strom (ItemCatalog.Electric.cs)
            _ when DyeItems.IsPicked(id) || id == ItemIds.MordantLinen => DyeItems.Help(id), // Blumen zum Färben, gebeiztes Leinen
            _ when TreeSeedItems.Help(id) is { Length: > 0 } sprout => sprout, // Samen und Setzlinge der Baumarten
            _ when Modern.Help(id) is { Length: > 0 } modern => modern, // Moderne (je Gruppe in <Gruppe>Items.cs)
            _ when Built.Help(id) is { Length: > 0 } part => part, // Treppen, Halbblöcke, Dächer
            _ when Fences.IsPart(id) => FenceHelp(id), // Zäune und Zauntore (ItemCatalog.Fences.cs)
            _ when Gates.Is(id) => GateHelp(id), // Falltüren und Tore (ItemCatalog.Gates.cs)
            _ when BigGates.Is(id) => BigGateHelp(id), // große Holztore (ItemCatalog.Gates.cs)
            _ when ArmorParts.Info(id) is { } part => PartHelp(part),
            _ when ArmorParts.IsAssembled(id) => "Am Rüstungsständer aus Teilen zusammengebaut. Schutz, Wärme, Gewicht und Haltbarkeit kommen von den "
                + "Teilen darin; kaputte Teile bleiben im Stück und schützen nicht mehr",
            _ when ArmorParts.IsChainRings(id) => $"Am Amboss aus {Forging.IngotsPerChainRings} Barren dieses Metalls geschmiedet (ein Bund), "
                + "auch im Hammerwerk. Im Raster werden daraus mit Leder die Kettenteile: je Feld ein Bund, in der Form des Teils",
            _ when ArmorParts.IsPlatelets(id) => $"Am Amboss aus einem Barren dieses Metalls geschmiedet ({Forging.PlateletsPerIngot} Bund), "
                + "auch im Hammerwerk. Im Raster werden daraus Schuppen und Lamellen",
            ItemIds.SewingKit => "Nadel aus Knochen mit vier Flachszwirn. Am Rüstungsständer verbindet es die Teile einer Zone "
                + "(Kopf, Körper, Beine) zu einem Stück zum Anziehen und nutzt sich dabei ab; auch zum Flicken braucht man es. Am Mauszeiger auf "
                + "abgenutzte Kleidung geklickt, flickt es sie einmal und ist dann verbraucht",
            BlockIds.ArmorStand => "Braucht festen Boden und zwei Blöcke Höhe. Rechtsklick mit einem Rüstungsteil steckt es auf, sonst öffnet er "
                + "das Fenster: je Stelle Polster, Kette und eine äußere Bauart, am Kopf dazu Visier und Zier, und das Feld zum Zerlegen",
            _ => "",
        };
    }

    /// <summary>Sagt <see cref="Source"/> hier vor allem, was das Ding tut, statt wo man es findet?</summary>
    public static bool Explains(ushort id) => Clays.Of(id) > 0 ? Explains(Clays.Base(id)) : WoodVariants.Of(id) > 0 ? Explains(WoodVariants.Oak(id)) : Sleeping.Of(id) is not null || Lamps.Of(id) is not null || Gratings.TierOf(id) > 0 || Stoves.Of(id) is not null
                                              || ArmorParts.IsPart(id) || ArmorParts.IsAssembled(id) || ArmorParts.IsChainRings(id)
                                              || ArmorParts.IsPlatelets(id) || ElectricHelp(id).Length > 0
                                              || Gates.Is(id) || BigGates.Is(id) || Fences.Is(id) || Modern.Help(id).Length > 0 || Built.Help(id).Length > 0
                                              || id is BlockIds.Henbox or BlockIds.Trough or ItemIds.SewingKit or BlockIds.ArmorStand
                                              || MoreBlocks.Explains(id) || ContentPacks.Owner(id)?.Explains(id) == true;

    /// <summary>
    /// Gibt es das Ding, das man auch herstellen kann, fertig in der Welt (auflesen, abbauen, ernten, erbeuten), und nennt <see cref="Source"/> die Stelle?
    /// CraftingTests rechnet es für alle Dinge nach.
    /// </summary>
    public static bool AlsoFound(ushort id) => id is ItemIds.Stick or ItemIds.Firewood or ItemIds.ReedStalk or ItemIds.DryGrass or ItemIds.Honeycomb or ItemIds.Sulfur or ItemIds.Lime
                                                   or ItemIds.CopperNugget or ItemIds.MalachiteChunk or ItemIds.Cassiterite
                                                   or ItemIds.IronOreChunk or ItemIds.LimoniteChunk or ItemIds.MagnetiteChunk
                                                   or ItemIds.Sphalerite or ItemIds.Bismuthinite or ItemIds.Pyrite or ItemIds.Cerussite
                                                   or ItemIds.FireClay
                                                   or ItemIds.Galena // auch aus silberhaltigem Bleiglanz (Paket Ores)
                                                   or Content.DyeingIds.WalnutHusk or Content.DyeingIds.OnionSkin // Paket Dyeing
                                               || id == Soil.Dirt(Soil.Tiers - 1) // reiche Erde: selbst gemischt, aber auch als Flecken in der Welt
                                               || FieldItems.Sheaves.Any(s => FieldMachines.ThreshedFrom(FieldItems.CropOf(s)!).Contains(id)) // gedroschen, aber auch von Hand geerntet
                                               || Creatures.All.Any(c => c.Drops.Any(d => d.Item == id));

    /// <summary>
    /// Entsteht das Ding, das kein Rezept hat, erst durch einen Handgriff, ein Tier oder mit der Zeit, oder gibt es den Block nur mit dem Befehl? Dann sagt
    /// <see cref="Source"/> wie, nennt aber keinen Ort in der Welt. Auch das rechnet CraftingTests nach.
    /// </summary>
    private static bool HasNoPlace(ushort id) => Trees.IsLeaves(id) || LaidLogs.IsPeeled(id) || GrowBags.IsLive(id)
        || id is BlockIds.CopperOre or BlockIds.TinOre or BlockIds.IronOre or BlockIds.SaltpeterOre or BlockIds.PhosphoriteOre or BlockIds.CoalOre
            or BlockIds.Torch or BlockIds.WattleDaub or BlockIds.SkepBees
            or ItemIds.WashPanSand or ItemIds.WashPanGravel or ItemIds.WashPanBones or ItemIds.CrucibleMolten or ItemIds.Slag or ItemIds.WoodAsh or ItemIds.Rot
            or ItemIds.Egg or ItemIds.FertileEgg or ItemIds.Manure or ItemIds.Quark or ItemIds.Cheese or ItemIds.JugJuice or ItemIds.JugWine
            or ItemIds.OpenBread or ItemIds.Sandwich or ItemIds.RawPie or ItemIds.PieSlice or ItemIds.RawCake or ItemIds.CakeSlice
            or ItemIds.SpawnCrock or ItemIds.SpawnCrockSealed or ItemIds.SpawnCrockGrown || Content.Bottles.IsFull(id);

    /// <summary>
    /// <see cref="Source"/> für das Gepäck, mit Vorwort nur dort, wo der Text einen Ort in der Welt nennt. Sagt er, was das Ding tut oder wie man es
    /// herstellt, steht er für sich. Leer, wenn es nichts zu sagen gibt.
    /// </summary>
    public static string SourceNote(ushort id)
    {
        string text = Source(id);
        if (text.Length == 0) return "";
        if (RecipesFor(id).Any() || ProcessesFor(id).Any()) return AlsoFound(id) ? "Auch zu finden: " + text : text;
        return Explains(id) || HasNoPlace(id) ? text : "Fundort: " + text;
    }

    /// <summary>Rüstungs-Baukasten: wo das Teil sitzt, was darunter liegen muss und was seine Bauart ausmacht.</summary>
    private static string PartHelp(ArmorPartInfo part)
    {
        string text = PartKindHelp(part);
        return part.Form is ArmorForm.Crest ? text : $"{text}. {ResistText(part.Form)}";
    }

    /// <summary>Wogegen eine Bauart gut und wogegen sie schwach ist, aus <see cref="ArmorParts.Resist"/> (die Werte stehen auf der Seite des Teils).</summary>
    private static string ResistText(ArmorForm form)
    {
        static string Plural(DamageType t) => t switch { DamageType.Slash => "Hiebe", DamageType.Pierce => "Stiche", _ => "Wucht" };
        var good = DamageTypes.All.Where(t => ArmorParts.Resist(form, t) >= 1.1f).Select(Plural).ToArray();
        var weak = DamageTypes.All.Where(t => ArmorParts.Resist(form, t) <= 0.75f).Select(Plural).ToArray();
        if (good.Length == 0 && weak.Length == 0) return "Hält alle drei Schadensarten (Hieb, Stich, Wucht) ähnlich gut aus";
        string text = good.Length > 0 ? $"Hält {string.Join(" und ", good)} gut aus" : "Hält nichts besonders gut aus";
        return weak.Length > 0 ? $"{text}, gegen {string.Join(" und ", weak)} schwach" : text;
    }

    private static string PartKindHelp(ArmorPartInfo part)
    {
        string spot = ArmorParts.SpotName(part.Spot);
        bool onPadding = ArmorParts.PlateOnPadding(part.Spot);
        string Outer() => $"{ArmorParts.FormName(part.Form)} für die Stelle „{spot}“, die äußere Schicht: "
            + (ArmorParts.OverMail(part.Form, part.Spot) ? "braucht Polster und Kette darunter"
                : "braucht darunter nur das Polster, eine Kette dazwischen ist möglich, aber nicht nötig");
        return part.Form switch
        {
            ArmorForm.Pelt => $"Bärenfell für die Stelle „{spot}“: braucht nichts darunter, wärmt, schützt ordentlich und bremst etwas",
            ArmorForm.Splinter => $"Splitterschutz der Industrie für die Stelle „{spot}“: Manganstahl auf Drillich, braucht darunter nur das Polster und keine Kette. "
                + $"Ein ganzer Satz nimmt Sprengungen und Steinschlag {ArmorParts.SplinterHolds * 100:0} % ihrer Kraft",
            ArmorForm.Welding => $"Schweißerschutz für die Stelle „{spot}“: Spaltleder, kommt ohne Polster über die Kleidung und bremst kaum. "
                + $"Ein ganzer Satz hält {ArmorParts.WeldingHolds * 100:0} % von Feuer, Lava, glühendem Metall, kochendem Wasser und Blitz ab",
            ArmorForm.Ballistic => $"Schutzweste der Moderne für die Stelle „{spot}“: Gewebe und Keramik, kommt ohne Polster über die Kleidung, bremst wenig und stört beim Zielen nicht. "
                + $"Mit einem ganzen Satz richten Kugeln nur {(1 - ArmorParts.CeramicHolds) * 100:0} % aus",
            ArmorForm.Diving or ArmorForm.Titan => ArmorParts.SecondHelp(part, spot),
            ArmorForm.Makeshift => "Behelfspanzer aus Holzscheiten, Gras und Zwirn: nur für den Körper, braucht nichts darunter, schützt wenig und bremst nicht",
            ArmorForm.Lamellar when part.Stuff == ArmorStuff.Wood => Outer() + ". Aus Holzscheiten statt Metall: schon am ersten Tag zu haben, nutzt sich aber schnell ab",
            ArmorForm.Padding => $"Polster für die Stelle „{spot}“, die unterste Schicht: wärmt, bremst nicht und schützt ein wenig. "
                + (onPadding ? "Kette und jede äußere Bauart liegen darauf"
                    : "Kette, Lamellen, Brigantine und Leder liegen darauf, Platte und Schuppen brauchen noch die Kette dazwischen"),
            ArmorForm.Chain => $"Kette für die Stelle „{spot}“, die mittlere Schicht: braucht das Polster darunter. "
                + (onPadding ? "Platte und Schuppen kommen an dieser Stelle auch ohne sie aus" : "Erst auf ihr halten Platte und Schuppen"),
            ArmorForm.Plate => Outer() + ". Sie schützt am meisten, bremst aber auch am meisten",
            ArmorForm.Scale => Outer() + ". Braucht selbst das wenigste Metall und hält am längsten, ist aber schwer",
            ArmorForm.Lamellar => Outer() + ". Die leichteste äußere Bauart aus Metall, hält aber am wenigsten ab",
            ArmorForm.Brigandine => Outer() + ". Bleche zwischen zwei Lagen Leder, nutzt sich am schnellsten ab",
            ArmorForm.Leather => Outer() + ". Aus gegerbtem Leder und ohne Metall: die leichteste äußere Bauart, schützt aber am wenigsten",
            ArmorForm.Visor => "Visier: kommt vorn an einen Helm (jede äußere Bauart) und deckt das Gesicht: Von jedem "
                + $"Treffer am Kopf kommt {ArmorParts.VisorHolds * 100:0} % weniger durch. Ohne Visier trifft ein Schlag aufs Gesicht den Helm",
            _ => "Helmzier: Schmuck für einen Helm (jede äußere Bauart): schützt nicht, wiegt nichts und nutzt sich nicht ab",
        };
    }

    /// <summary>Lampen: wo sie hinkommt und wie weit sie Monster fernhält, aus ihren Werten.</summary>
    private static string LampHelp(LampKind lamp)
    {
        var places = new List<string>(3);
        if (lamp.Floor) places.Add(lamp.Tall ? "steht zwei Blöcke hoch auf dem Boden" : "steht auf dem Boden");
        if (lamp.Wall) places.Add("hängt an der Wand");
        if (lamp.Ceiling) places.Add("hängt von der Decke");
        string text = string.Join(" oder ", places);
        if (lamp.Key == "chandelier")
            return $"Hängt von der Decke; leer dunkel. Rechtsklick mit Kerzen in der Hand steckt eine ein, bis {Lamps.MaxCandles}: eine gibt Licht {Lamps.LightWith(1)}, mit jeder heller bis Licht {Lamps.LightWith(Lamps.MaxCandles)} von 15. Brennt ewig";
        return $"{char.ToUpperInvariant(text[0])}{text[1..]}; Licht {lamp.Light} von 15{(lamp.SafeRadius > 0 ? $", hält Monster im Umkreis von {lamp.SafeRadius} {(lamp.SafeRadius == 1 ? "Block" : "Blöcken")} fern" : "")}. Brennt ewig{(lamp.Tall ? "" : ", auch in der Hand")}"
            + (lamp.Key == "candle" ? $". Rechtsklick mit einer Kerze auf eine stehende stellt eine dazu, bis {Lamps.MaxBunch} beisammen: jede mehr eine Stufe heller, bis Licht {Lamps.BunchLight(Lamps.MaxBunch)}" : "");
    }

    private static string LanternHelp(LampKind lantern) => lantern.Lining == Lining.None
        ? $"Steht auf dem Boden oder hängt an der Wand oder von der Decke; Licht {System.Math.Min((int)lantern.Light, LightRegion.MaxLight)} von 15, hält Monster im Umkreis von {lantern.SafeRadius} Blöcken fern. Brennt ewig, auch in der Hand. "
          + "Rechtsklick mit einem Blech aus Silber oder Gold oder mit zwei Barren Elektrum legt die gesetzte Laterne aus: Dann reicht ihr Licht einen Block weiter"
        : $"Steht auf dem Boden oder hängt an der Wand oder von der Decke; Licht {System.Math.Min((int)lantern.Light, LightRegion.MaxLight)} von 15, hält Monster im Umkreis von {lantern.SafeRadius} Blöcken fern. Brennt ewig, auch in der Hand. "
          + "Das Futterblech wirft das Licht zurück, es reicht einen Block weiter";

    /// <summary>Kochherde je Epoche: was der Herd kann, aus seinen Werten.</summary>
    private static string StoveHelp(StoveKind stove)
    {
        string pots = stove.Pots == 1 ? $"Ein Topf mit bis zu {stove.Servings} Portionen"
            : $"Zwei Töpfe nebeneinander mit je bis zu {stove.Servings} Portionen";
        string text = "Auf festen Boden setzen, Rechtsklick öffnet ihn; " + (stove.Electric
            ? $"kein Feuer: Er heizt mit Strom, {stove.WattsPerPot:0} W je Topf, und nur, solange etwas zu kochen darauf steht."
            : stove.Steam
            ? "kein eigenes Feuer: Hitze und Antrieb kommen als Dampf. Die Rückseite direkt oder über Wasserrohre an den Rohrstutzen einer "
              + "brennenden Dampfmaschine mit Wasser anschließen."
            : $"anzünden wie die Feuerstelle. Der Brennstoff hält {stove.FuelLasts:0.##}-mal so lange wie dort, die Glut "
              + $"{stove.EmberHours:0} Spielstunden.");
        text += $" {pots}.";
        if (stove.HasFire && stove.Closed) text += " Geschlossen: Regen löscht ihn nicht, und die Glut hält das Essen warm.";
        if (stove.Induction) text += $" Sofort heiß und {stove.CookSpeed:0}-mal so schnell. Fertiges hält er warm und frisch, solange Strom anliegt. Für zwei Töpfe braucht er ein isoliertes Kabel, durch blankes Kupfer geht zu wenig.";
        if (stove.HeatsHouse)
            text += $" Heizt das Haus: Solange er {(stove.Electric ? "heizt" : stove.Steam ? "unter Dampf steht" : "brennt oder glimmt")}, ist es im ganzen geschlossenen Raum warm.";
        if (stove.NeedsShaft)
            text += $" An einer Welle (Rückseite oder Seiten, Kraft {Mechanics.Demand(stove.First)}) kocht er von allein, ohne Kraft bedient man ihn von Hand.";
        if (stove.Steam) text += " Unter Dampf kocht er von allein.";
        if (stove.Electric)
            text += $" Mit Strom kocht er von allein, ohne Leitung aus allen Truhen, Gefäßen und Kühlschränken bis {stove.PantryReach} Blöcke weit: Er stellt "
                    + "die fertige Mahlzeit in den nächsten Behälter mit Platz und holt Kochtopf, Zutaten oder Bratgut"
                    + ", so wie man zuletzt selbst gekocht hat. Nimmt man Topf oder Bratgut aus „Garen“, vergisst er es.";
        else if (stove.Automatic)
            text += " Von allein heißt: Er stellt die fertige Mahlzeit in eine Kiste direkt daneben und holt daraus Kochtopf, Zutaten oder "
                    + (stove.HasFire ? "Bratgut und Brennstoff" : "Bratgut")
                    + ", so wie man zuletzt selbst gekocht hat. Nimmt man Topf oder Bratgut aus „Garen“, vergisst er es.";
        return text + " Gebacken wird im Lehmbackofen.";
    }

    /// <summary>Betten je Epoche: was der Schlafplatz bietet, aus seinen Werten.</summary>
    private static string SleepHelp(SleepSpot spot)
    {
        string where = spot.Hanging ? "Hängt zwischen zwei festen Blöcken, an Kopf- und Fußende je einer, auch über Wasser oder einer Senke"
            : spot.OtherLevel != 0 ? "Zwei Liegen übereinander, für zwei Schläfer; braucht zwei Blöcke Länge und zwei Höhe"
            : "Braucht zwei freie Blöcke hintereinander auf festem Boden";
        string extra = spot.Storage > 0 ? $" Am Fußende eine Truhe mit {spot.Storage} Feldern." : spot.Key == "folding_bed" ? " Schnell wieder eingepackt." : "";
        string keep = spot.SetsSpawn ? " Wer darin schläft, steht nach dem Tod hier wieder auf." : " Mit Linksklick wieder mitnehmen.";
        return $"{where}; müde Rechtsklick: schlafen. Wärmt um {spot.Warmth:0} °C, Hunger im Schlaf {spot.Hunger * 100:0} %, heilt {spot.Recovery:0.0}-mal so schnell.{extra}{keep}";
    }

    /// <summary>Wofür es sonst gut ist (Brennstoff, Futter, Pflanzen). Leer, wenn nichts.</summary>
    public static string OtherUses(ushort id)
    {
        var parts = new List<string>();
        if (Cooking.Value(id) is { } inPot)
            parts.Add($"Zutat im Kochtopf: je Portion +{inPot.Satiety:0} Sättigung ({ItemRegistry.FoodGroupNames[(int)inPot.Group]})");
        if (HealingHerbs.Use(id) is { } herbUse) parts.Add(herbUse);
        if (Tanning.Use(id) is { } hideUse) parts.Add(hideUse);
        if (IceItems.Use(id) is { } cools) parts.Add(cools);
        if (BagItems.Use(id) is { } carries) parts.Add(carries);
        if (Boards.Use(id) is { } wood) parts.Add(wood);
        if (Nails.Use(id) is { } holds) parts.Add(holds);
        if (StuffItems.Use(id) is { } stuff) parts.Add(stuff);
        if (BerryItems.Use(id) is { } berry) parts.Add(berry);
        if (SpawnItems.Use(id) is { } spawn) parts.Add(spawn);
        foreach (var pack in ContentPacks.All) if (pack.Uses(id) is { } use) parts.Add(use); // Inhaltspakete, auch für fremde Dinge
        if (Sandwiches.Value(id) is { } onBread)
            parts.Add($"Belag auf dem Brotbrett: +{onBread.Satiety:0} Sättigung ({ItemRegistry.FoodGroupNames[(int)onBread.Group]})");
        if (Pies.Value(id) is { } inPie)
            parts.Add($"Füllung für Pasteten: je Schicht {Pies.PerLayer} Stück, je Stück +{inPie.Satiety:0} Sättigung ({ItemRegistry.FoodGroupNames[(int)inPie.Group]})");
        if (Breads.IsDough(id))
            parts.Add("2 Teig auf dem Brotbrett sind der Boden einer Pastete, ein dritter ihr Deckel");
        if (id == ItemIds.BreadSlice)
            parts.Add("Auf das Brotbrett legen und belegen; zu Eintopf oder Suppe in der Schüssel dazulegen gibt +90 Getreide");
        if (id == ItemIds.CheeseYoung)
            parts.Add($"In eine Truhe oder ein Vorratsgefäß im Keller legen: reift dort in {Dairy.RipenMinutes / 1440} Tagen zu Käse, anderswo nicht");
        if (id == ItemIds.Charcoal) parts.Add("Brennstoff für Rennofen, Esse, Frischherd, Zementationsofen und Dampfmaschine; in der Feuerstelle heiß genug für Kupfer");
        if (id == ItemIds.Coal) parts.Add("Brennstoff für Zementationsofen und Dampfmaschine; im Koksofen werden drei Viertel davon Koks");
        if (id == ItemIds.Coke) parts.Add("Brennstoff für Hochofen (nur Koks und Anthrazit werden dort heiß genug), Frischherd, Zementationsofen und Dampfmaschine");
        if (id == ItemIds.Lignite) parts.Add("Brennstoff für Herd, Brenngrube, Kessel und Dampfmaschine; zu kühl für Hochofen und Zementationsofen. Im Koksofen wird die Hälfte davon Koks");
        if (id == ItemIds.Anthracite) parts.Add("Der heißeste und längste Brennstoff: für Hochofen (statt Koks), Frischherd, Zementationsofen, Kessel und Dampfmaschine. In die Brenngrube und den Koksofen gehört er nicht");
        if (id == ItemIds.Cassiterite) parts.Add($"Zusammen mit Kupfer im Tiegel schmelzen ergibt Bronze ({Metals.BronzeTinMin * 100:0} bis {Metals.BronzeTinMax * 100:0} % Zinn)");
        if (Casting.AlloyUnits(id) > 0) parts.Add(MineralItems.BronzeUse(id));
        if (id == ItemIds.WashPan)
            parts.Add($"Rechtsklick auf Sand, Kies oder Knochenerde füllt die Pfanne für {Panning.Passes} Durchgänge; je Durchgang im Wasser die rechte Maustaste {Panning.Seconds:0} s halten "
                + $"(kostet {Panning.SatietyPerPass:0} Sättigung). Überall zu finden: {string.Join(", ", Panning.Table.Where(t => t.Chance >= 0.01).OrderByDescending(t => t.Chance).Select(t => $"{ItemRegistry.Get(t.Item).Name} {t.Chance * 100:0} %"))}. "
                + "Je näher ein Lager liegt, desto mehr Erz ist im Sand. Danach zeigen farbige Körner am Boden der Pfanne, was es dort gibt, wo der Sand herkam. Nutzt sich nicht ab.");
        if (Workpieces.KindFor(id) is var work and not WorkKind.None)
            parts.Add($"{Workpieces.Title(work)}: in die Hand nehmen und Rechtsklick auf festen Boden");
        if (Mechanics.IsSource(id) && !Electrics.Is(id) && !Draft.IsGin(id)) // Göpel: DraftItems.Gin.cs
            parts.Add(id switch
            {
                BlockIds.WaterWheel => $"Kraftquelle (3 × 3): Nabe setzen und das Rad in {Rotors.SmallStages.Length} Stufen darauf bauen (Rechtsklick mit Brettern oder Nägeln und Bändern, Harz aus dem Gepäck). " +
                                       $"Fertig dreht es nur, wenn Schaufeln in fließendem Wasser stehen, {Rotors.WaterPowerPerCell} Kraft je Schaufelfeld, " +
                                       $"bis {Rotors.SmallWaterMax}. Rechtsklick mit Brettern baut es dann zum großen Rad aus (5 × 5, bis {Rotors.LargeWaterMax}). " +
                                       "Was das Rad überstreicht, muss frei bleiben",
                BlockIds.Windmill => $"Windrotor: Rechtsklick mit {Rotors.SailsPerSet} Segeln setzt einen Segelsatz an (bis {Rotors.SmallSailSets}, dann {2 * Rotors.SmallSailSets + 1} × {2 * Rotors.SmallSailSets + 1}), " +
                                     $"je Satz bis {Rotors.SmallPowerPerSet} Kraft bei vollem Wind; braucht freien Himmel und Platz, sonst brechen die Segel",
                BlockIds.WindmillLarge => $"Großer Windrotor: Rechtsklick mit {Rotors.SailsPerSet} großen Segeln setzt einen Satz an (bis {Rotors.LargeSailSets}, dann {2 * Rotors.LargeSailSets + 1} × {2 * Rotors.LargeSailSets + 1}), " +
                                          $"je Satz bis {Rotors.LargePowerPerSet} Kraft bei vollem Wind; braucht freien Himmel und Platz, sonst brechen die Segel",
                _ => $"Kraftquelle: {Mechanics.SteamEnginePower}, solange Feuer brennt und Wasser da ist (daneben oder über Rohre von einer Pumpe)",
            });
        else if (Mechanics.Demand(id) is var need and > 0 && Stoves.Of(id) is null) // beim Herd steht es in seinem Text
            parts.Add(Content.Querns.Is(id)
                ? $"Mahlt von Hand (rechte Maustaste oben auf dem Läuferstein halten) oder mit Kraft {need} über eine Achse von oben oder unten; Rechtsklick an der Seite öffnet sie"
                : $"Braucht Kraft: {need} (über Achsen von Wasserrad, Windrad oder Dampfmaschine)");
        if (id == BlockIds.Axle)
            parts.Add("Liegt in Blickrichtung (steil nach oben oder unten: senkrecht) und leitet Kraft nur an ihren beiden Enden weiter; um die Ecke mit dem Winkelgetriebe");
        if (id == BlockIds.AngledGear)
            parts.Add("Lenkt die Kraft um die Ecke: verbindet zwei Seiten im rechten Winkel und greift dabei in die Achsen und Maschinen daneben");
        if (id == BlockIds.LargeGear)
            parts.Add($"Liegt waagerecht (3 × 3): Welle oben und unten, Rand an den vier Seiten. Was am Rand hängt, dreht {PowerNet.LargeGearRatio:0.#}-mal so schnell wie die Welle " +
                      "und braucht entsprechend mehr Kraft; umgekehrt langsamer und sparsamer");
        if (id == BlockIds.Distributor)
            parts.Add("Verteilt die Kraft ohne Übersetzung auf alle sechs Seiten: das Tellerrad oben greift in vier Räder an den Seiten, die Welle läuft oben und unten durch. " +
                      "So treibt eine Dampfmaschine mehrere Maschinen, die nur hinten oder oben Kraft annehmen");
        if (id == BlockIds.Brake)
            parts.Add("Liegt in Blickrichtung wie eine Achse; Rechtsklick zieht sie an: das ganze Netz steht still. Noch einmal: gelöst");
        if (id == BlockIds.Transmission)
            parts.Add("Liegt in Blickrichtung wie eine Achse und trennt den Strang, solange daneben keine eingerückte Kupplung steht");
        if (id == BlockIds.Clutch)
            parts.Add("Neben eine Übertragung stellen; Rechtsklick rückt sie ein (die Übertragung verbindet) oder aus (getrennt)");
        if (FireRules.FuelSeconds(id) is var s and > 0) parts.Add($"Brennstoff für die Feuerstelle ({s:0} s, bis {Heat.FuelTemperature(id):0} °C)");
        if (Casting.Units(new ItemStack(id, 1), out var metal) is var units and > 0)
            parts.Add($"Im Tiegel: {units} Einheiten {Metals.Name(metal)}, schmilzt bei {Heat.MeltPoint(metal):0} °C");
        if (Metals.MoldOf(id) is { } shape)
            parts.Add($"Rechtsklick auf festen Boden stellt die Form ab; braucht {Casting.CastUnits(shape)} Einheiten flüssiges Metall{(shape == MoldShape.Anvil ? ", hält nur einen Guss" : "")}");
        if (Forging.SmithMetal(id) is { } smith && !Forging.IsPiece(id))
            parts.Add($"Schmieden: in der Esse (Feld „Erhitzen“) auf mindestens {Forging.WorkableFrom(smith):0} °C bringen und mit Rechtsklick auf den Amboss legen");
        if (Forging.HeatMetal(id) is { } rolled && Forging.SmithMetal(id) is null)
            parts.Add($"Walzen: in der Esse (Feld „Erhitzen“) auf mindestens {Forging.WorkableFrom(rolled):0} °C bringen und ins Walzwerk legen");
        if (Anvils.Is(id) && id == Anvils.Base(id))
            parts.Add(Anvils.Of(id) switch
            {
                { Tier: Anvils.Copper } => $"Schmiedet Kupfer und Bronze; für Eisen braucht es einen Bronze-, für Stahl einen Eisenamboss. Gegossen in der Ambossform aus {Casting.AnvilUnits} Einheiten Kupfer",
                { Tier: Anvils.Bronze } bronze => $"Schmiedet Kupfer, Bronze und Eisen; für Stahl braucht es einen Eisenamboss. Gegossen in der Ambossform aus {Casting.AnvilUnits} Einheiten {Metals.Name(bronze.Metal)}",
                { Metal: Metal.MeteoricIron or Metal.Steel } forged => $"Schmiedet alle Metalle, auch Stahl und Blasenstahl. Unter- und Oberteil aus {Metals.Name(forged.Metal)} am Eisenamboss schmieden und verschweißen",
                _ => "Schmiedet alle Metalle, auch Stahl und Blasenstahl",
            });
        if (Anvils.Is(id) && id == Anvils.Base(id))
            parts.Add($"Glühendes Metall mit Rechtsklick auflegen, Vorlage wählen und mit dem Hammer Würfel für Würfel formen: Der schwere Schlag treibt das Metall auseinander, Stauchen schiebt, Trennen schlägt ab. Ein Barren sind {Forging.VoxelsPerIngot} Würfel.");
        if (id == BlockIds.TripHammer)
            parts.Add("Neben einen Amboss setzen (der Kopf am langen Stiel dreht sich zum Amboss) und quer über die Nockenwelle mit einer Achse antreiben; " +
                      "vier Schläge je Umdrehung, also schneller, je schneller die Welle dreht. Mehrere Hammerwerke können an einer Welle hängen. Schlägt eine glühende Luppe zum Eisenbarren, Blasenstahl zum Stahlbarren, Blech (Vorlage „Blech“ wählen, zwei Barren), Kettenringe und Metallplättchen (je ein Barren). Das Ergebnis bleibt glühend auf dem Amboss");
        if (ToolForms.Note(id) is { Length: > 0 } form) parts.Add(form);
        parts.AddRange(Combat.Uses(id));
        if (Tongs.Is(id))
            parts.Add($"In die Hand oder Nebenhand (Taste X tauscht beide): Mit ihr trägt man, was heißer als {Tongs.HotFrom:0} °C ist, ohne sich zu verbrennen und es fallen zu lassen. Rechtsklick auf die Esse holt das erhitzte Stück heraus");
        if (Hardening.Quenchable(id))
            parts.Add($"Härten: orange glühend (ab {Hardening.QuenchFrom:0} °C) in Wasser abschrecken, mit Feuerton hält es länger, ohne Ton wird es schärfer");
        if (Chisels.Is(id))
            parts.Add("In die Hand, einen Hammer in die Nebenhand (Taste X): Linksklick schlägt Würfel aus Gestein, Holz, Brettern und Ziegeln; " +
                      "F wählt die Breite (1, 2, 4 oder 8 Würfel). Herausgeschlagenes kommt nicht zurück");
        if (id == ItemIds.Crucible)
            parts.Add($"Kommt in das Feld „Tiegel“ von Feuerstelle oder Esse und fasst {Casting.CrucibleCapacity} Einheiten Metall; heiß in die Hand nehmen und auf eine Gussform am Boden gießen");
        if (ItemRegistry.Shield(id) is { } shield)
            parts.Add($"Fängt von vorn {shield.Flat:0.#} Schaden je Schlag ab (Umschalt halten), von einem Geschoss {shield.FlatShot:0.#}, hält {WearRules.Lasts(shield.Durability)} Treffer. Kommt in die Nebenhand (Taste X tauscht mit dem "
                + "gewählten Feld); mit Waffen, die beide Hände brauchen, blockt er nicht"
                + (shield.Walk < 1 ? $". Beim Blocken schleicht man nur mit {shield.Walk * 100:0} % des Tempos" : ""));
        if (ArmorParts.Info(id) is { } attach)
            parts.Add("Anbringen: in die Hand nehmen und Rechtsklick auf den Rüstungsständer, "
                + (ArmorParts.OnHelm(attach.Spot) ? "sobald dort ein Helm steckt" : "von innen nach außen (Polster, Kette, außen)")
                + ". Anziehen lässt sich erst das mit Nähzeug verbundene Stück");
        var mends = Enumerable.Range(0, ArmorParts.Count).Select(i => ArmorParts.Info(ArmorParts.IdAt(i))!)
            .Where(p => ArmorParts.RepairItem(p) == id).Select(p => p.Form switch
            {
                ArmorForm.Leather => "Lederteile",
                ArmorForm.Pelt => "Fellteile",
                ArmorForm.Makeshift => "den Behelfspanzer",
                _ => p.Stuff == ArmorStuff.Wood ? "Holzlamellen" : ArmorParts.FormName(p.Form),
            }).Distinct().ToList();
        if (mends.Count > 0)
            parts.Add($"Flicken am Rüstungsständer (Knopf „Flicken“, mit Nähzeug): bessert {string.Join(", ", mends)} aus diesem Material; "
                + "jedes Stück gibt die halbe Haltbarkeit zurück");
        if (ArmorParts.AssembledZone(id) is { } zone)
            parts.Add($"Anziehen: Umschalt+Klick oder ins Rüstungsfeld ({ArmorRules.SlotName((int)zone)}). Zum Tauschen von Teilen am "
                + "Rüstungsständer ins Feld „Zerlegen“ legen");
        else if (ItemRegistry.Get(id).Armor is { } armor && ArmorRules.SlotOf(id) is var wearSlot && wearSlot >= 0)
            parts.Add(ArmorRules.IsClothing(armor)
                ? $"Anziehen: Umschalt+Klick oder ins Kleidungsfeld ({ArmorRules.SlotName(wearSlot)}){(wearSlot < ArmorRules.ClothingFirst + 4 ? ", unter der Rüstung" : "")}; wärmt um {armor.Warmth:0.#} °C"
                    + (armor.Cooling > 0 ? $", gegen Hitze {armor.Cooling:0.#} °C" : "")
                  + (Garments.Is(id) ? ". Wird beim Tragen fadenscheinig und lässt sich mit Nähzeug, Leinen oder Flachszwirn flicken" : "")
                : $"Anziehen: Umschalt+Klick oder ins Rüstungsfeld ({ArmorRules.SlotName(wearSlot)}), schützt {armor.Protection * 100:0} %");
        // Rehe fressen nichts (sie vermehren sich nicht); Getränke und Gerichte zählen hier nicht als Futter
        var feeds = Creatures.All.Where(c => Farming.IsFeedFor(c.Kind, id)
                || Drinks.ByCup(id) is null && !Cooking.IsMeal(id) && !Sandwiches.IsBreadFood(id)
                && Livestock.Of(c.Kind) is { Breeds: true } && Livestock.Eats(c.Kind, id))
            .Select(c => c.Name).ToList();
        if (feeds.Count > 0) parts.Add($"Futter für: {string.Join(", ", feeds)}");
        if (Farming.PlantedBy(id) is { } crop) parts.Add($"Auf Ackerboden pflanzen ({crop.Name}, zehrt von {Nutrients.Names[(int)crop.Main]})");
        if (Nutrients.EffectText(id) is { Length: > 0 } effect) parts.Add($"Rechtsklick auf den Acker: {effect}");
        // bei belegtem Brot und Pastete hängt die Menge an den Zutaten im Stück selbst
        if (Sandwiches.IsBreadFood(id) || Cooking.IsBowlMeal(id) || id == ItemIds.PieSlice) parts.Add("Essbar; wie viel es bringt, hängt von den Zutaten ab");
        else if (ItemRegistry.Get(id).Food is { } food) parts.Add(food.Satiety > 0 ? $"Essbar (+{food.Satiety:0} Sättigung)" : "Roh nicht essbar: erst garen oder in den Kochtopf");
        return string.Join("\n", parts);
    }

    /// <summary>
    /// Welche Zutaten eines Rezepts fehlen: je Platz in <see cref="Recipe.Inputs"/> wahr, wenn das Stück nicht da ist.
    /// Gleiche Zutaten werden der Reihe nach abgezählt (2 × Feuerstein und nur einer da: der zweite fehlt).
    /// </summary>
    public static bool[] Missing(Recipe r, Inventory have)
    {
        var left = new Dictionary<ushort, int>();
        var result = new bool[r.Inputs.Length];
        for (int i = 0; i < r.Inputs.Length; i++)
        {
            ushort id = r.Inputs[i];
            if (!left.TryGetValue(id, out int n)) n = Recipes.CountFor(have, id, r.Strict(id));
            result[i] = n < r.Amount(i);
            left[id] = n - r.Amount(i);
        }
        return result;
    }
}
