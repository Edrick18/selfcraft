using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Wie viele Stück in ein Feld passen: die eine Tabelle für alles. Zahlen aus Vintage Story („maxstacksize“), wo es das Ding dort gibt, aber nie mehr als vorher;
/// Eigenes hat die Zahl des nächsten Verwandten nach Größe und Gewicht. Was sich abnutzt, geladen oder mehrfach benutzt wird, stapelt sich nie, dafür braucht es hier
/// keine Zeile (<see cref="ItemDef.MaxStack"/>). Blöcke ohne Zeile und Dinge in <see cref="Whole"/> bleiben bei <see cref="ItemStack.MaxStack"/>.
///
/// <para>Ein neuer Gegenstand kommt in die Zeile, zu der er gehört; <c>StackSizeTests</c> nennt jeden, der noch fehlt. Wie viele am Boden in einen Haufen passen,
/// ist eine andere Zahl (<see cref="GroundHeaps"/>).</para>
/// </summary>
public static class StackSizes
{
    /// <summary>Die Zeilen „so viele: diese Dinge“. Bei Blöcken genügt der Gegenstand, seine Richtungen und Zustände haben dieselbe Zahl.</summary>
    public static readonly IReadOnlyList<(int Size, ushort[] Items)> Rows =
    [
        // ---------------- Großes und Schweres: einzeln ----------------
        (1, [BlockIds.Millstone, BlockIds.Barrel, BlockIds.Tank, BlockIds.Anvil, BlockIds.CopperAnvil, BlockIds.BronzeAnvil, BlockIds.Bellows, BlockIds.SmallBellows, BlockIds.LargeBellows, BlockIds.Bloomery, BlockIds.BloomeryChimney,
            BlockIds.TripHammer, BlockIds.StampMill, BlockIds.LargeGear, BlockIds.Brake, BlockIds.Clutch, BlockIds.Transmission, BlockIds.ClayOven, BlockIds.ArmorStand,
            BlockIds.Skep, BlockIds.SkepBees, BlockIds.LogHive, BlockIds.MagazineHive, BlockIds.AutoHive]),
        (1, [BlockIds.CementationFurnace, BlockIds.BlastFurnace, BlockIds.BlastHearth, BlockIds.FineryForge, BlockIds.ElectricFurnace, .. Stoves.Kinds.Select(k => k.First), // Öfen und Herde
            BlockIds.Sawmill, BlockIds.WireDrawer, BlockIds.Pump, BlockIds.Extractor, BlockIds.Gin, BlockIds.CoreDrill, Rolling.Mill, // Maschinen an der Welle
            BlockIds.SteamEngine, BlockIds.SteamBoiler, BlockIds.SteamHammer, BlockIds.SteamGenerator, BlockIds.Radiator,
            BlockIds.Dynamo, BlockIds.Battery, BlockIds.DoorDrive, BlockIds.Transformer, BlockIds.Charger, BlockIds.ShorePost, BlockIds.Fridge, BlockIds.Freezer,
            BlockIds.ClimateUnit, BlockIds.FieldGantry, BlockIds.SolderRobot, Cells.Drive, Cells.Crafter,
            BlockIds.Lathe, BlockIds.CasePress, BlockIds.MillingMachine, BlockIds.MachiningCenter]),
        (1, [ItemIds.Cart, ItemIds.MineCart, ItemIds.MineLoco, .. Boats.All.Select(b => b.Item), Content.LateIds.RubberBoat, Content.LateIds.Hovercraft, ItemIds.TrawlNet, ItemIds.Sounder, ItemIds.StorageCell, ItemIds.DrillCore, ItemIds.BandLink,
            ItemIds.Paddle, ItemIds.Crock]), // Vintage Story: Paddel und gebrannter Steintopf einzeln

        // ---------------- Was seinen Inhalt mitträgt ----------------
        (1, [ItemIds.CrucibleMolten, Content.OreIds.IronAnvilBase, Content.OreIds.IronAnvilTop, .. Every(Forging.IsPiece), .. Every(id => Barrels.IsBucket(id) && id != ItemIds.Bucket), ItemIds.JugJuice, ItemIds.JugWine, ItemIds.IceBucket, ItemIds.HerbTeaPot, .. Every(Cooking.IsMeal),
            .. Bags.All.Select(b => b.Id), .. GunParts.All.Where(p => p.Capacity > 0).Select(p => p.Item), .. Every(Wrapping.Is),
            ItemIds.RawPie, ItemIds.Pie, ItemIds.RawCake, ItemIds.Cake, .. IceCream.Mixes, .. IceCream.Ices, .. SpawnItems.Ids.Where(id => SpawnItems.IsCrock(id) || GrowBags.IsLive(id))]),

        // ---------------- Betten, und der Elektromotor: Er ist auch ein Bauteil, die Werkbank macht zwei auf einmal, und große Maschinen brauchen zwei ----------------
        (2, [.. Sleeping.Spots.Where(s => !s.Upper).Select(s => s.Item), BlockIds.ElectricMotor]),

        // ---------------- Sperriges und Werkzeugköpfe ----------------
        (4, [.. Enum.GetValues<FlintHead>().Select(h => (ushort)(ItemIds.FlintHead0 + (int)h)), .. Enum.GetValues<FlintHead>().Select(ItemRegistry.StoneHead), .. Boards.SawMetals.Select(Boards.BladeOf), ItemIds.Bayonet]),
        (4, [ItemIds.Sail, ItemIds.LargeSail, BlockIds.Windmill, BlockIds.WindmillLarge, BlockIds.WaterWheel, BlockIds.ScoopWheel, ItemIds.Propeller, ItemIds.Halter, ItemIds.Antler]),
        (4, [BlockIds.Vessel, ItemIds.RawVessel, ItemIds.RawCrucible, ItemIds.Crucible, Larder.CopperPan, Larder.BronzePan, BlockIds.SmokePan, ItemIds.CheeseYoung]),
        (5, [ItemIds.Bucket]), // Vintage Story: fünf leere Eimer
        (8, [ItemIds.RawCookingPot, ItemIds.CookingPot, ItemIds.RawCrock]), // Vintage Story: je acht
        (4, [ItemIds.BarrelBlank, ItemIds.ShortBarrelBlank, ItemIds.Flintlock, ItemIds.MatchMechanism, ItemIds.CrossbowTiller, .. GunParts.All.Where(p => p.Capacity == 0).Select(p => p.Item), // Waffenteile
            ItemIds.SteelFrame, ItemIds.GunCylinder, ItemIds.BreakBreech, ItemIds.LeverWorks, ItemIds.TriggerGroup, ItemIds.BoltWorks, ItemIds.PumpWorks, ItemIds.GunReceiver, ItemIds.SelfBreech,
            ItemIds.PistolSlide, ItemIds.RotaryBolt, ItemIds.ModernReceiver]),

        // ---------------- Bleche, Zahnräder, kleines Tongeschirr ----------------
        (8, [ItemIds.CopperPlate, ItemIds.BronzePlate, ItemIds.IronPlate, ItemIds.SteelPlate, ItemIds.BrassSheet, ItemIds.StainlessSheet, ItemIds.BoilerPlate, BlockIds.SolarPanel,
            .. ArmorParts.AllMetals.Select(ArmorParts.ChainRings), .. ArmorParts.PlateletMetals.Select(ArmorParts.Platelets), ItemIds.Gear, ItemIds.CastIronGear, BlockIds.AngledGear, BlockIds.Distributor]),
        (8, [.. Every(Metals.IsRawMold), .. Every(id => Metals.MoldOf(id) is not null), ItemIds.RawBowl, ItemIds.Bowl, ItemIds.RawCup, ItemIds.Cup, ItemIds.RawWashPan, ItemIds.RawOilLamp, ItemIds.OilLampEmpty, BlockIds.OilLamp,
            ItemIds.RawFlowerPot, ItemIds.RawFlowerBowl, Decor.FlowerPot, Decor.FlowerBowl, Decor.Planter, .. TorchHolders.Kinds.Select(k => k.First)]),
        (8, [ItemIds.BowStave, ItemIds.ShapedStave, ItemIds.SeasonedStave, ItemIds.GreenFlatStave, ItemIds.FlatStave, ItemIds.GreenLongStave, ItemIds.LongStave, ItemIds.GluedLimbs, ItemIds.CuredLimbs,
            ItemIds.IronProd, ItemIds.SteelProd, ItemIds.Honeycomb, ItemIds.HiveMagazine, ItemIds.HiveFrame, .. GrowBags.Ids.Where(id => !GrowBags.IsLive(id))]),
        (8, [ItemIds.Pineapple, ItemIds.Pumpkin, ItemIds.Sandwich, ItemIds.OpenBread, ItemIds.PieSlice, ItemIds.CakeSlice, // Essen und Heilmittel
            .. Drinks.All.Select(d => d.Cup).Where(c => c != 0), .. HealingTinctures.All.Select(b => b.Cup).Where(c => c != 0), ItemIds.HerbTea, ItemIds.WoundSalve, ItemIds.SterileBandage, ItemIds.GelPad, ItemIds.CoolPad]),
        // Rohe Fische nach Größe wie in Vintage Story (fishraw.json); Elritze und die kleinen Rifffische stehen bei 64
        (8, [Fishes.ItemOf(FishKind.Pike), Fishes.ItemOf(FishKind.Catfish)]),

        // ---------------- Stämme, Barren, lange Stangen ----------------
        (16, [.. Every(id => Trees.IsLog(id) || LaidLogs.IsPeeled(id)), BlockIds.SunkenLog, BlockIds.Axle, BlockIds.PowerPole,
            .. Enum.GetValues<Metal>().Select(Metals.Ingot).Where(i => i != 0), ItemIds.BlisterSteel, ItemIds.PigIron, ItemIds.SteelRod, ItemIds.RailProfile, ItemIds.DrillRod,
            ItemIds.Rope, ItemIds.Harpoon, ItemIds.CopperSpinner, ItemIds.BronzeSpinner, ItemIds.BowCam, ItemIds.ControlBoard]),
        (16, [ItemIds.Spawn, ItemIds.Loaf, ItemIds.Cheese, ItemIds.SmokedCheese, ItemIds.Poultice, // Umschlag: Vintage Story 16
            .. new[] { FishKind.Carp, FishKind.Salmon, FishKind.Cod, FishKind.Eel, FishKind.Tuna, FishKind.Parrotfish }.Select(Fishes.ItemOf), .. Breads.Perfect.Skip(1)]),

        // ---------------- Halbe Stapel ----------------
        (32, [ItemIds.Firewood, ItemIds.PeatPiece, .. Every(Trees.IsPlanks), ItemIds.BambooStakes, BlockIds.StackedBamboo, .. Nails.NailMetals.Select(Nails.Of), ItemIds.Resin, Lamps.ByKey("candle").First]),
        (32, [ItemIds.Linen, .. Dyes.All.Select(ItemIds.LinenOf), ItemIds.MordantLinen, ItemIds.Sailcloth, ItemIds.Cordage, ItemIds.FlaxString, ItemIds.SinewString, ItemIds.MatchCord,
            ItemIds.Beeswax, ItemIds.WaxSheet, ItemIds.Hide, ItemIds.SoakedHide, ItemIds.ScrapedHide, ItemIds.TannedHide]),
        (32, [ItemIds.LinenBandage, ItemIds.HoneyBandage, ItemIds.WaxedBandage, // Verbände: Vintage Story 32
            .. new[] { FishKind.Perch, FishKind.Trout, FishKind.Herring, FishKind.CaveFish, FishKind.Roach, FishKind.Mackerel, FishKind.Flounder, FishKind.Surgeonfish,
                FishKind.Minnow, FishKind.Butterflyfish, FishKind.Anemonefish }.Select(Fishes.ItemOf)]),
        (32, [ItemIds.Egg, ItemIds.FertileEgg, ItemIds.CookedEgg, ItemIds.Dough, ItemIds.Bread, ItemIds.Quark, ItemIds.Grapes, ItemIds.Soybean, ItemIds.Peanut, ItemIds.HerbYarrow, ItemIds.HerbLavender,
            ItemIds.IceLump, ItemIds.Snow, .. Breads.Doughs.Skip(1), .. Breads.PartBaked, .. Breads.Charred.Skip(1)]),
        // Viertelstämme, Kanthölzer und Eckstämme wie die aus dem Paket Fachwerk
        (32, [.. ItemRegistry.All.Select(d => d.Id).Where(id => (TimberworkPack.IsNewTimber(id) || TimberworkPack.IsCorner(id)) && !TimberworkPack.IsVariant(id))]),
        (16, [MoreWoods.ThinCypress, .. Every(id => MoreWoods.IsColumn(id) && MoreWoods.Placed(id, 0) == id)]), // wie Stämme
        (32, [MoreWoods.OldAcacia, MoreWoods.OldEbony, MoreWoods.RottenEbony]), // wie Bretter
        .. ContentPacks.All.SelectMany(p => p.StackRows()), // Inhaltspakete
    ];

    /// <summary>Dinge, die absichtlich bei <see cref="ItemStack.MaxStack"/> bleiben. Bei Blöcken gilt das ohne Eintrag, außer sie arbeiten oder fassen etwas.</summary>
    public static readonly IReadOnlyList<ushort> Whole =
    [
        Lanterns.SmallFirst, // wie die große; die übrigen Metalle folgen ihr
        .. Every(id => MoreCrystals.Is(id) && !MoreCrystals.Hangs(id)), // ganze Kristalle
        // Rohstoffe
        ItemIds.Stick, ItemIds.Flint, ItemIds.FlintPickaxe, ItemIds.FlintPowder, ItemIds.CalcinedFlint, ItemIds.StoneChunk, ItemIds.DryGrass, ItemIds.ReedStalk,
        ItemIds.PlantFiber, ItemIds.FlaxFibers, ItemIds.SyntheticFiber, ItemIds.VineStrand, ItemIds.OakBark, ItemIds.Feather, ItemIds.Bone, ItemIds.BoneMeal, ItemIds.FishBones,
        ItemIds.Leather, ItemIds.Tallow, ItemIds.RenderedFat, ItemIds.HideGlue, ItemIds.HornPlates, ItemIds.RawSinew, ItemIds.Pitch, ItemIds.LinseedOil, ItemIds.Thorn, ItemIds.ClayBall,
        ItemIds.RedClayBall, ItemIds.FireClay, ItemIds.Daub, ItemIds.WoodShingle, ItemIds.SlatePlate, .. Boards.All, ..
        Dyes.All.Select(ItemIds.DyeOf),
        // Erz, Brennstoff, Pulver, Ziegel
        ItemIds.CopperNugget, ItemIds.Cassiterite, ItemIds.IronOreChunk, ItemIds.MalachiteChunk, ItemIds.LimoniteChunk, ItemIds.MagnetiteChunk, ItemIds.Sphalerite,
        ItemIds.Bismuthinite, ItemIds.Chromite, ItemIds.Pyrite, ItemIds.Galena, ItemIds.Cerussite, ItemIds.GoldOre, ItemIds.GoldNugget, ItemIds.Quartz, ItemIds.Phosphorite,
        ItemIds.Sulfur, ItemIds.Saltpeter, ItemIds.Salt, ItemIds.SaltLump, ItemIds.Coal, ItemIds.Charcoal, ItemIds.Coke, ItemIds.Lignite, ItemIds.Anthracite, ItemIds.Lime,
        ItemIds.Quicklime, ItemIds.Mortar, ItemIds.WoodAsh, ItemIds.Potash, ItemIds.Fertilizer, ItemIds.ThomasMeal, ItemIds.Manure, ItemIds.Compost, ItemIds.Rot,
        ItemIds.GlassBatch, ItemIds.PowderMix, ItemIds.DampPowder, ItemIds.DryPowder, ItemIds.Gunpowder, ItemIds.PropellantDough, ItemIds.Propellant, ItemIds.RawBrick,
        ItemIds.Brick, ItemIds.RawFireBrick, ItemIds.FireBrick, Content.OreIds.RawRedBrick, .. Content.OreIds.ColoredBricks, Content.OreIds.KilnDoor, .. Content.OreIds.HelveMetals.Select(Content.OreIds.HelveHead), ItemIds.RawRoofTile, ItemIds.RoofTile, ItemIds.Slag, ItemIds.Bloom, ItemIds.Ferrochrome, .. Every(id =>
        OreLumps.Is(id) || CrystalOres.Is(id)), .. MachiningItems.Swarfs.Select(s => s.Swarf),
        // Saat, Feldfrüchte und Essen
        ItemIds.Wheat, ItemIds.Rye, ItemIds.Rice, ItemIds.Amaranth, ItemIds.FlaxGrain, ItemIds.Sunflower, ItemIds.SoakedGrain, ItemIds.RoastedGrain, ItemIds.Malt, .. Breads.Flours,
        ItemIds.BreadSlice, ItemIds.Carrot, ItemIds.Onion, ItemIds.Turnip, ItemIds.Cabbage, ItemIds.Parsnip, ItemIds.CassavaRaw, ItemIds.CassavaSoaked, ItemIds.Cassava,
        ItemIds.Fennel, ItemIds.Licorice, ItemIds.CattailRoot, ItemIds.CookedCattailRoot, ItemIds.PineappleSlice, ItemIds.PumpkinSlice, .. BerryItems.Berries, .. BerryItems.Cuttings, .. Mushrooms.All.Select(m => m.Id), ItemIds.RawMeat,
        ItemIds.CookedMeat, ItemIds.CuredMeat, ItemIds.SmokedMeat, ItemIds.SmokedHam, ItemIds.DriedMeat, ItemIds.RawPoultry, ItemIds.CookedPoultry, ItemIds.SmokedPoultry,
        ItemIds.RawFillet, ItemIds.FriedFillet, ItemIds.CuredFish, ItemIds.SmokedFish, ItemIds.DriedFish, ItemIds.RawCrab, ItemIds.CookedCrab, ItemIds.RawMussel,
        ItemIds.CookedMussel, ItemIds.FrogLegs, ItemIds.FriedFrogLegs, ItemIds.DriedKelp, ItemIds.Jelly, ItemIds.PickledVegetables, ItemIds.Sauerkraut, ItemIds.Worm, .. FareItems.Ids, .. Every(id
        => Farming.PlantedBy(id) is not null || TreeSeeds.IsSeed(id)), .. Every(Barrels.IsLiquid),
        // Kleinteile, Munition, Rohre und Kabel
        ItemIds.FlintArrowhead, ItemIds.StoneArrowhead, ItemIds.CopperArrowhead, ItemIds.BronzeArrowhead, ItemIds.IronArrowhead, ItemIds.SteelArrowhead, ItemIds.CopperBroadhead,
        ItemIds.BronzeBroadhead, ItemIds.IronBroadhead, ItemIds.SteelBroadhead, ItemIds.FlintArrow, ItemIds.StoneArrow, ItemIds.CopperArrow, ItemIds.BronzeArrow,
        ItemIds.IronArrow, ItemIds.SteelArrow, ItemIds.IronBolt, ItemIds.SteelBolt, ItemIds.SleepDart, ItemIds.LeadBall, ItemIds.LeadShot, ItemIds.PaperCartridge,
        ItemIds.LeadBullet, ItemIds.HardBullet, ItemIds.PrimerCap, ItemIds.LockParts, ItemIds.LockSpring, ItemIds.BoneNut, ItemIds.BronzeNut, ItemIds.GunLens, ItemIds.Screws,
        ItemIds.PrecisionPart, ItemIds.CopperWire, ItemIds.GoldWire, ItemIds.Coil, ItemIds.OverheadWire, ItemIds.CastIronPipe, ItemIds.SteelTube, ItemIds.Glass, ItemIds.Silicon,
        ItemIds.SiliconWafer, ItemIds.Chip, ItemIds.CircuitBoard, .. GunItems.AmmoIds,
        // Blöcke, die etwas fassen, leiten oder tun und trotzdem klein genug sind
        BlockIds.Chest, BlockIds.InputChest, BlockIds.OutputChest, BlockIds.IceChest, BlockIds.IceCabinet, BlockIds.BreadBoard, BlockIds.Henbox, BlockIds.Trough,
        BlockIds.FishTrap, BlockIds.FruitPress, BlockIds.Still, BlockIds.Forge, BlockIds.CokeOvenDoor, BlockIds.Hopper, BlockIds.Grabber, BlockIds.StoragePort,
        BlockIds.StorageAlarm, BlockIds.RadioBoard, BlockIds.ControlBox, BlockIds.Sprinkler, BlockIds.FieldRail, BlockIds.SmokeRack, BlockIds.DryRack, BlockIds.SolderTable,
        BlockIds.CableDuct, BlockIds.PowerSwitch, BlockIds.Insulator, BlockIds.ReedBasket, BlockIds.WeaponBench, BlockIds.CarvingHorse, BlockIds.ShroomBox, BlockIds.StrawBed0, Shelves.Branch, Shelves.Board, Shelves.ToolWall, Shelves.Showcase,
        Shelves.Cupboard, Shelves.Sign, Furniture.Desk, RuinChests.PageItem, .. Cables.Kinds.Select(k => k.First), .. ElectricLamps.Kinds.Select(k => k.First),
        // Ruinen-Zierat: wie in Vintage Story ein voller Stapel
        .. Clutter.Items,
        // Zäune und ihre Tore, große Holztore wie die Holztür
        .. Fences.All, .. Fences.AllGates, .. Every(BigGates.IsItem),
        // Bretterdächer wie die anderen Dächer
        .. Enumerable.Range(0, Roofs.Woods).SelectMany(w => new[] { Roofs.Slope(Roofs.Wooden(w)), Roofs.Ridge(Roofs.Wooden(w)) }),
        // Bleiglasfenster wie das übrige Fensterglas
        .. Enumerable.Range(0, LeadedGlass.Woods).Select(w => LeadedGlass.Block(w)),
        .. ContentPacks.All.SelectMany(p => p.WholeStacks()), // Inhaltspakete
    ];

    /// <summary>Alle Gegenstände, auf die das zutrifft.</summary>
    private static IEnumerable<ushort> Every(Func<ushort, bool> which) => ItemRegistry.All.Select(d => d.Id).Where(which);

    private static readonly int[] Sizes = Build();

    private static int[] Build()
    {
        var sizes = new int[ushort.MaxValue + 1];
        foreach (var (size, items) in Rows.Append((ItemStack.MaxStack, [.. Whole])))
            foreach (ushort id in items)
                sizes[id] = sizes[id] == 0 || sizes[id] == size ? size : throw new InvalidOperationException($"{ItemRegistry.Get(id).Name} steht zweimal in der Tabelle der Stapelgrößen: {sizes[id]} und {size}");
        for (int id = 1; id < sizes.Length; id++)
            if (sizes[id] == 0 && BlockRegistry.Exists((ushort)id)) sizes[id] = sizes[ItemOf((ushort)id)];
        for (int id = WoodVariants.First; id < WoodVariants.OldEnd; id = id + 1 == WoodVariants.End ? WoodVariants.OldFirst : id + 1)
            if (WoodVariants.Of((ushort)id) > 0) sizes[id] = sizes[WoodVariants.Oak((ushort)id)]; // jedes Holz stapelt wie Eiche
        for (ushort id = Clays.First; id < Clays.End; id++)
            if (Clays.Of(id) > 0) sizes[id] = sizes[Clays.Base(id)]; // jede Tonfarbe wie die bisherige
        for (ushort id = Lanterns.First; id < Lanterns.End; id++) sizes[id] = sizes[Lamps.ByKey(LampKind.Lantern).First]; // jede Laterne wie die eiserne
        for (ushort id = Lanterns.SmallFirst; id < Lanterns.SmallEnd; id++) sizes[id] = sizes[Lanterns.SmallFirst];
        for (int tier = 1; tier <= Content.OreIds.RefractoryTiers; tier++) sizes[Gratings.Of(tier)] = sizes[Content.OreIds.FireGrating];
        for (int i = 0; i < Content.SnuffedLamps.Count; i++) sizes[Content.HouseIds.Snuffed + i] = sizes[Content.SnuffedLamps.Lit((ushort)(Content.HouseIds.Snuffed + i))]; // gelöscht wie brennend
        return sizes;
    }

    /// <summary>Der Gegenstand zu einem Block: ohne Richtung und Zustand.</summary>
    private static ushort ItemOf(ushort id) =>
        Content.KilnIds.Is(id) ? Content.KilnIds.ItemOf(id) : // Paket Kiln
        Content.HearthIds.Is(id) ? Content.HearthIds.ItemOf(id) : // Paket Hearth
        Content.PipeIds.Is(id) ? Content.PipeIds.ItemOf(id) : // Paket Pipeline
        Content.MusicIds.Is(id) ? Content.MusicIds.ItemOf(id) : // Paket Music
        Electrics.Is(id) ? Electrics.ItemOf(id)
        : Modern.Is(id) ? Modern.ItemOf(id)
        : Rotors.Is(id) ? Rotors.ItemOf(id)
        : Stowage.Is(id) ? Stowage.ItemOf(id) // Paket Chests
        : Content.FurnishIds.Is(id) ? Content.FurnishIds.ItemOf(id) // Paket Furnish
        : Content.HomeIds.Is(id) ? Content.HomeIds.ItemOf(id) // Paket Homeware
        : Content.HandIds.ItemOf(id) is var hand and not 0 ? hand // Paket Handcraft
        : Content.HouseIds.Is(id) ? Content.HouseIds.ItemOf(id) // Paket House
        : Content.Wool.WoolIds.Is(id) ? Content.Wool.WoolIds.ItemOf(id) // Paket Wool
        : Content.GardenIds.ItemOf(id) is var garden and not 0 ? garden // Paket Garden
        : Content.EpochIds.Is(id) ? Content.EpochIds.ItemOf(id) // Paket Epochs
        : Content.SteelIds.Is(id) ? Content.SteelIds.ItemOf(id) // Paket Steel
        : Content.SpanIds.Is(id) ? Content.SpanIds.ItemOf(id) // Paket Spans
        : Content.LeisureIds.Is(id) ? Content.LeisureIds.ItemOf(id) // Paket Leisure
        : Content.PantryIds.Is(id) ? Content.PantryIds.ItemOf(id) // Paket Pantry
        : Content.DyeingIds.IsWork(id) ? Content.DyeingIds.ItemOf(id) // Paket Dyeing
        : Content.PreserveIds.Is(id) ? Content.PreserveIds.ItemOf(id) // Paket Preserves
        : Content.GameIds.Is(id) ? Content.GameIds.ItemOf(id) // Paket Games
        : Content.RelicIds.Is(id) ? Content.RelicIds.ItemOf(id) // Paket Relics
        : Content.StudioIds.ItemOf(id) is not 0 and var studio ? studio // Paket Writing
        : Content.Animals.PetIds.Is(id) ? Content.Animals.PetIds.ItemOf(id) // Paket Animals
        : Content.Animals.PastureIds.IsSigned(id) ? Content.Animals.PastureIds.WithSign(id, false)
        : Content.SkyIds.IsBlock(id) ? Content.SkyIds.ItemOf(id) // Paket Weather: Himmel
        : Anvils.Is(id) ? Anvils.Base(id)
        : TorchHolders.Of(id) is { } holder ? holder.First
        : Lamps.Of(id) is { } lamp ? lamp.First
        : Stoves.Of(id) is { } stove ? stove.First
        : Sleeping.Of(id) is { } bed ? bed.Item
        : TimberworkPack.IsNewTimber(id) || TimberworkPack.IsCorner(id) ? TimberworkPack.ItemOf(id)
        : LeadedGlass.Is(id) ? LeadedGlass.ItemOf(id)
        : Trees.IsPlacedLog(id) || LaidLogs.IsPeeled(id) ? LaidLogs.ItemOf(id)
        : PowerNet.IsAxle(id) ? BlockIds.Axle
        : PowerNet.IsGear(id) ? BlockIds.AngledGear
        : PowerNet.IsBrake(id) ? BlockIds.Brake
        : PowerNet.IsTransmission(id) ? BlockIds.Transmission
        : PowerNet.IsClutch(id) ? BlockIds.Clutch
        : ArmorStands.Is(id) ? BlockIds.ArmorStand
        : Yields(Facings.Has(id) ? Facings.Base(id) : id);

    /// <summary>Was der Block beim Abbauen gibt, wenn es genauso heißt (ein reifer Kürbis, das Gebläse aus alten Welten), sonst er selbst.</summary>
    private static ushort Yields(ushort id) =>
        BlockRegistry.Get(id).Drop is var drop and not 0 && ItemRegistry.Exists(drop) && ItemRegistry.Get(drop).Name == BlockRegistry.Get(id).Name ? drop : id;

    /// <summary>Steht der Gegenstand in der Tabelle?</summary>
    public static bool Lists(ushort id) => Sizes[id] != 0;

    /// <summary>So viele davon passen nach der Tabelle in ein Feld; gefragt wird über <see cref="ItemDef.MaxStack"/>.</summary>
    public static int Of(ushort id) => Sizes[id] is > 0 and var size ? size : ItemStack.MaxStack;
}
