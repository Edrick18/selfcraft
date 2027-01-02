using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Was kann man von der leeren Hand aus bekommen? Beginnt mit dem, was in der Welt wächst und liegt, und wendet so lange alle Wege an, bis nichts Neues mehr
/// dazukommt: abbauen (mit der Werkzeugstufe, die der Block verlangt), jagen, Raster, alle Verfahren des Nachschlagewerks samt ihrer Station, ihrem Brennstoff
/// und ihrer Kraft, und die Handgriffe in der Welt (<see cref="Deeds"/>). Wer Gegenstände sperrt, fragt, was ohne sie geht (ohne Bretter,
/// ohne Metall).
/// </summary>
internal sealed class Reach
{
    /// <summary>Ein Handgriff in der Welt, der in keinem Rezept steht: Aus diesen Dingen (von jeder Gruppe eines) wird das.</summary>
    public sealed record Deed(string How, ushort[] Gives, params ushort[][] Needs);

    private readonly Dictionary<ushort, string> _how = [];
    private readonly Func<ushort, bool> _without;

    private readonly IReadOnlyList<Recipe> _recipes;
    private readonly Deed[] _deeds;

    public Reach(Func<ushort, bool>? without = null, IReadOnlyList<Recipe>? recipes = null, params Deed[] more)
    {
        _without = without ?? (_ => false);
        _recipes = recipes ?? Recipes.All;
        _deeds = [.. Deeds, .. more];
        while (Dig() | Hunt() | Craft() | Work() | Act()) { }
    }

    public bool Has(ushort id) => _how.ContainsKey(id);

    /// <summary>Auf welchem Weg es zuerst da war, leer: gar nicht.</summary>
    public string How(ushort id) => _how.GetValueOrDefault(id, "");

    private bool Any(IEnumerable<ushort> ids) => ids.Any(Has);

    private bool Get(ushort id, string how) => id != 0 && !Has(id) && !_without(id) && _how.TryAdd(id, how);

    // ---------------- Abbauen ----------------

    /// <summary>Was ohne Zutun des Spielers in der Welt steht, liegt oder wächst; keine Bauwerke, denn wo sie stehen, ist Glückssache.</summary>
    public static bool Grows(ushort id) =>
        BlockIds.IsWild(id) || IceFloes.Is(id) || Rocks.All.Contains(id) || Rocks.IsWorldOnly(id) || BlockRegistry.IsLoose(id) || Minerals.IsLoose(id)
        || Minerals.IsOre(id) || Ores.Of(id) is not null || id is ChemistryBlocks.BoraxOre or ChemistryBlocks.AlumOre || Soil.IsDirt(id) && id != BlockIds.PlantingSoil || Soil.IsGrass(id) || Trees.IsLog(id) || Trees.IsLeaves(id) || Farming.CropOf(id) is not null || Modern.GroupOf(id) == ModernGroup.Waterlife
        || BlockIds.IsMushroom(id) || BlockIds.IsPeat(id) || BlockIds.IsCrystal(id) || Pumpkins.IsFruit(id) || WildStuffs.IsCutCattail(id) // die Stoppeln bleiben nach dem ersten Schnitt stehen
        || BerryBushes.Is(id) && BerryBushes.StageOf(id) is not (BushStage.Cutting or BushStage.Young) // Stecklinge schneidet man (Deeds)
        || id is Glazing.QuartzVein or Glazing.GoldVein or Larder.RockSalt or BlockIds.FlintVein or BlockIds.Sand or BlockIds.Gravel or BlockIds.Clay or BlockIds.RedClay or MoreEarth.MuddyGravel or MoreEarth.FireClay
            or BlockIds.TallGrass or BlockIds.GrapeVineRipe or BlockIds.Vine or BlockIds.SnowLayer or BlockIds.BigLeaf or BlockIds.Bromeliad
            or >= BlockIds.Fern and < BlockIds.Flower0 + BlockIds.FlowerKinds or >= BlockIds.WildHive and < BlockIds.WildHive + 4
        || MoreSands.Is(id) || MoreRocks.Is(id) || Core.Content.OreIds.IsRock(id) || Core.Content.OreIds.IsOreBlock(id) || id == Core.Content.OreIds.ObsidianRock // Paket Ores
        || Core.Content.Forage.ForageIds.IsRotten(id) || Core.Content.Forage.ForageIds.IsMound(id) || Core.Content.Forage.ForageIds.IsShoot(id) // Paket Forage
        || id is Core.Content.Modes.ModeBlocks.Sinter or Core.Content.Modes.ModeBlocks.Mat // Paket Modes: am Rand heißer Quellen
        || Core.Content.WildFlowers.Is(id) // Paket Water
        || SinkPlants.Is(id) // am Grund der Einsturztrichter
        || id == Core.Content.JoineryIds.Cobweb || Core.Content.JoineryIds.IsNewFern(id) // Paket Joinery: Netze in den Höhlen, Farne im Wald
        || Core.Content.FloraIds.Is(id) // Paket Flora: alles wächst, liegt oder steht in der Welt
        || Nature.Is(id) && !Nature.IsCarcass(id) && !Nature.IsHay(id) && id is not (BlockIds.CoralCobble or BlockIds.CoralFence); // Gruppe Natur: außer dem Gebauten und den Funden in Ruinen

    private static readonly ushort[] Wild = [.. BlockRegistry.All.Where(b => b.Id != 0 && Grows(b.Id)).Select(b => b.Id)];

    /// <summary>Hat immer Glück: Jede Beute, die es nur manchmal gibt, fällt.</summary>
    private sealed class Lucky : Random
    {
        public override double NextDouble() => 0;
        public override int Next(int max) => Math.Max(0, max - 1);
        public override int Next(int min, int max) => Math.Max(min, max - 1);
    }

    private static readonly Dictionary<(ushort Block, ushort Tool), ushort[]> Fallen = [];

    /// <summary>Alles, was dieser Block mit diesem Werkzeug geben kann (0 = Hand).</summary>
    private static ushort[] Falls(ushort block, ushort tool)
    {
        if (Fallen.TryGetValue((block, tool), out var known)) return known;
        var info = tool == 0 ? null : ItemRegistry.Tool(tool);
        var rng = new Random(block);
        var falls = Enumerable.Range(0, 12).SelectMany(i => BlockDrops.Roll(block, info, i == 0 ? new Lucky() : rng)).Select(s => s.Id);
        // Im Schleichen bricht man Fels ganz heraus (GameServer.HandleBreak)
        if (BlockDrops.RockOf(block) is var whole and not 0 && BlockDrops.CanHarvest(BlockRegistry.Get(block), info)) falls = falls.Append(whole);
        return Fallen[(block, tool)] = [.. falls.Distinct()];
    }

    private static readonly Lazy<Dictionary<ushort, string>> World = new(() =>
    {
        var found = new Dictionary<ushort, string>();
        ushort[] tools = [.. Diggers(ItemRegistry.All.Select(d => d.Id))];
        foreach (ushort block in Wild)
            foreach (ushort tool in tools)
                foreach (ushort item in Falls(block, tool)) found.TryAdd(item, $"{Name(block)} abbauen{(tool == 0 ? "" : ", " + Name(tool))}");
        foreach (var c in Creatures.All)
            foreach (var d in c.Drops) found.TryAdd(d.Item, $"{c.Name} erlegen");
        foreach (var b in Breeds.All) // manche Rassen geben Eigenes (Schwarz- und Eisbärenpelz)
            foreach (var d in b.Drops ?? []) found.TryAdd(d.Item, $"{b.Name} erlegen");
        foreach (ushort antler in Core.Content.Animals.AntlerGrowth.Items) found.TryAdd(antler, "abgeworfen am Boden"); // GameServer.Care.cs
        return found;
    });

    /// <summary>Wie man es ohne Rezept und Verfahren fertig aus der Welt holt, gleich mit welchem Werkzeug; leer: gar nicht.</summary>
    public static string InWorld(ushort id) => World.Value.GetValueOrDefault(id, "");

    /// <summary>Hand und je Art und Stufe ein Werkzeug.</summary>
    private static IEnumerable<ushort> Diggers(IEnumerable<ushort> ids) =>
        ids.Select(id => (Id: id, Info: ItemRegistry.Tool(id))).Where(t => t.Info is { Kind: ToolKind.Pickaxe or ToolKind.Axe or ToolKind.Shovel or ToolKind.Knife or ToolKind.Scythe })
            .GroupBy(t => (t.Info!.Kind, t.Info.Tier)).Select(g => g.Min(t => t.Id)).Prepend((ushort)0);

    private readonly HashSet<ushort> _tried = [];

    private bool Dig()
    {
        bool more = false;
        var tools = Diggers(_how.Keys).Where(_tried.Add).ToArray();
        foreach (ushort tool in tools)
            foreach (ushort block in Wild)
                foreach (ushort item in Falls(block, tool)) more |= Get(item, $"{Name(block)} abbauen{(tool == 0 ? "" : ", " + Name(tool))}");
        return more;
    }

    private bool Hunt()
    {
        bool more = false, knife = Any(Tools(ToolKind.Knife));
        foreach (var c in Creatures.All)
            if (knife || !Remains.LeavesCarcass(c))
                foreach (var d in c.Drops) more |= Get(d.Item, $"{c.Name} erlegen");
        foreach (var b in Breeds.All)
            if (knife || !Remains.LeavesCarcass(Creatures.All.First(c => c.Kind == b.Kind)))
                foreach (var d in b.Drops ?? []) more |= Get(d.Item, $"{b.Name} erlegen");
        return more;
    }

    // ---------------- Herstellen ----------------

    private static readonly ILookup<ToolKind, ushort> ByKind = ItemRegistry.All.Where(d => d.Tool is not null).ToLookup(d => d.Tool!.Kind, d => d.Id);

    public static IEnumerable<ushort> Tools(ToolKind kind) => ByKind[kind];

    private bool Craft()
    {
        bool more = false;
        foreach (var r in _recipes)
        {
            if (r.Tool != ToolKind.None && !Any(Tools(r.Tool)) || !r.Inputs.All(i => Any(Recipes.Variants(i, r.Exact)))) continue;
            if (r.Output.Id == Recipes.AnyPlanks && r.Inputs.Contains(Recipes.AnyLog))
                foreach (var t in Trees.All.Where(t => Has(t.Log))) more |= Get(Trees.PlanksOf(t.Log), $"Raster {r.Id}");
            else more |= Get(r.Output.Id, $"Raster {r.Id}");
        }
        return more;
    }

    /// <summary>Was ein Verfahren außer Zutat und Gefäß noch braucht.</summary>
    private bool Runs(ProcessRecipe p)
    {
        if (p.StationBlock is var block && block is not (BlockIds.Air or BlockIds.Campfire or BlockIds.PitKiln or BlockIds.FirewoodPile) && !Any(Same(block))) return false;
        if (block is BlockIds.Campfire or BlockIds.PitKiln or BlockIds.FirewoodPile && !(Has(ItemIds.Firewood) && Has(ItemIds.DryGrass))) return false;
        if (p.NeedsFire && !Any(Tools(ToolKind.FireStarter))) return false;
        if (p.Fuel != 0 && !Has(p.Fuel)) return false;
        return p.Station switch
        {
            ContainerKind.Anvil => Any(Tools(ToolKind.Hammer)) && Any(Tools(ToolKind.Tongs)) && Has(BlockIds.Forge),
            ContainerKind.ElectricFurnace or ContainerKind.Freezer or ContainerKind.SolderRobot => Electricity,
            _ when ContainerRules.IsMachine(p.Station) || p.Station is ContainerKind.RollingMill => Power,
            _ => true,
        };
    }

    /// <summary>Dreht sich etwas, von Wasser, Wind, Tier oder Dampf?</summary>
    private bool Power => Any(BlockRegistry.All.Where(b => Mechanics.IsSource(b.Id)).Select(b => b.Id)) && Any([BlockIds.Axle]);

    private bool Electricity => Any(ItemRegistry.All.Where(d => ItemRegistry.IsBlockId(d.Id) && Electrics.PartOf(d.Id) is ElectricPart.Dynamo).Select(d => d.Id));

    /// <summary>Der Block oder ein gleichwertiger (Ambosse und Herde gibt es in mehreren Stufen).</summary>
    private static IEnumerable<ushort> Same(ushort block) => Anvils.Is(block) ? ItemRegistry.All.Where(d => Anvils.Is(d.Id)).Select(d => d.Id) : [block];

    private bool Work()
    {
        bool more = false;
        foreach (var p in ItemCatalog.Processes())
            if (!Has(p.Output) && Any(Recipes.Variants(p.Input)) && (p.Needs == 0 || Has(p.Needs)) && (p.Extra == 0 || Any(Recipes.Variants(p.Extra))) && Runs(p))
                more |= Get(p.Output, $"{p.StationName} ({p.Verb})");
        return more;
    }

    // ---------------- Handgriffe in der Welt ----------------

    private static ushort[] Kind(ToolKind kind) => [.. Tools(kind)];
    private static ushort[] Each(Func<ItemDef, bool> of) => [.. ItemRegistry.All.Where(of).Select(d => d.Id)];

    /// <summary>
    /// Was man an Blöcken, Tieren und Geräten von Hand macht. Neues gehört hierher, wenn es weder Rezept noch Verfahren (<see cref="ItemCatalog.Processes"/>) hat,
    /// mit allem, was man dafür wirklich braucht.
    /// </summary>
    public static readonly Deed[] Deeds =
    [
        new("Fackel am Feuer anzünden", [BlockIds.Torch], [BlockIds.TorchUnlit], [ItemIds.Firewood], Kind(ToolKind.FireStarter)),
        new("Harz am Kiefernstamm absammeln", [ItemIds.Resin]),
        new("Zierat in einer Ruine mit Pechleim wiederherstellen und abbauen", [.. Clutter.Items], [ItemIds.Pitch]),
        new("bei Ebbe im Watt aufheben", [Core.Content.SkyIds.Lugworm]),
        new("nachts unter klarem Himmel zeichnen", [Core.Content.SkyIds.StarMap], [Core.Content.SkyIds.BlankChart]),
        // Gruppe Natur: steht als Kram in den Ruinen; das Korallenstück bleicht von selbst aus
        new("altes Heu und Kadaver in einer Ruine abbauen", [BlockIds.OldHay, .. Enumerable.Range(0, Nature.Carcasses.Length).Select(k => Nature.Carcass(k, 0))]),
        new("Korallenstück außerhalb des Wassers absterben lassen", [NatureItems.DeadPiece], [.. Enumerable.Range(0, NatureItems.DeadPiece - NatureItems.Piece0).Select(c => (ushort)(NatureItems.Piece0 + c))]),
        // Paket Furnish: Funde in Ruinen ab der Eisenzeit
        new("Schrotthaufen in einer Ruine abbauen", [Core.Content.FurnishIds.MetalScrap, Core.Content.FurnishIds.MetalParts]),
        new("Schatztruhe aus einer Ruine mitnehmen", [.. from kind in Enumerable.Range(0, Core.Content.FurnishIds.TreasureKinds) from aged in new[] { false, true } select Core.Content.FurnishIds.TreasureId(kind, aged)]),
        // Paket Explore: nur aus den Krügen verschütteter Anlagen
        new("Krug in einer verschütteten Anlage zerschlagen", [Core.Content.Explore.ExploreIds.GliderPlan, Core.Content.Explore.ExploreIds.TreasureMap, Core.Content.Explore.ExploreIds.ResonanceCore,
            .. Core.Content.DecoJewels.TreasureLoot.Concat(Core.Content.DecoJewels.SupplyLoot).Select(l => l.Item)]),
        new("morschen Kleiderschrank einer Ruine zerlegen", [.. Core.Content.Wardrobe.ClosetItems.Where(id => !Core.Content.Wardrobe.IsSewn(id))]),
        // Paket Trade: nur, was man nirgends selbst macht; alles andere muss seinen eigenen Weg haben
        new("beim Händler kaufen", [.. Core.Content.Trade.TraderLists.All.SelectMany(t => t.Selling).Select(w => w.Item).Distinct()
            // Farbglas vom Händler hat nur das Rezept zurück aus seinen Halbblöcken; das ist kein eigener Weg
            .Where(id => !ItemCatalog.RecipesFor(id).Any() && !ItemCatalog.ProcessesFor(id).Any() || Core.Content.GlazeIds.TraderGlasses.Contains(id)
                || Core.Content.JoineryIds.IsOldPlanks(id) && !ItemCatalog.Source(id).Contains("Ruine"))], // verbrannte Bretter ebenso
            [Core.Content.Trade.TradeIds.Coin]),
        // Paket Wildlife
        new("mit dem Kescher fangen", [.. Butterflies.All.Select((_, i) => Butterflies.ItemOf(i))], [ItemIds.ButterflyNet]),
        // Paket Orchard: an wilden Obstbäumen
        new("Obst vom Baum pflücken", [.. Enum.GetValues<Core.Content.Orchard.FruitKind>().Select(Core.Content.Orchard.OrchardItems.Fruit)]),
        new("Stecklinge vom Obstbaum schneiden", [.. Enum.GetValues<Core.Content.Orchard.FruitKind>().Select(Core.Content.Orchard.OrchardItems.Cutting)], Kind(ToolKind.Knife)),
        new("Oliven in der Obstpresse pressen", [Core.Content.Orchard.OrchardItems.BucketOliveOil], [Core.Content.Orchard.OrchardItems.Fruit(Core.Content.Orchard.FruitKind.Olive)],
            [ItemIds.Bucket], [BlockIds.FruitPress]),
        new("Trauben in der Obstpresse pressen", [ItemIds.BucketGrapeJuice], [ItemIds.Grapes], [ItemIds.Bucket], [BlockIds.FruitPress]),
        new("Traubensaft im Fass zu Wein gären lassen", [ItemIds.BucketGrapeWine], [ItemIds.BucketGrapeJuice], [ItemIds.Bucket], [BlockIds.Barrel]),
        new("Stecklinge von Beerensträuchern schneiden", BerryItems.Cuttings, Kind(ToolKind.Knife)),
        new("Pilzbrut im Steintopf ansetzen", [ItemIds.SpawnCrock, ItemIds.SpawnCrockSealed, ItemIds.SpawnCrockGrown, ItemIds.Spawn], [ItemIds.Crock], [.. Mushrooms.All.Select(m => m.Id)],
            [ItemIds.DryGrass], [ItemIds.BucketWater], [ItemIds.Beeswax, ItemIds.Tallow]),
        new("Zuchtsack mit Holz beimpfen", [ItemIds.GrowBagLive], [ItemIds.GrowBag], [ItemIds.Spawn]),
        new("Zuchtsack mit Stroh beimpfen", [ItemIds.GrowBagLive + 1], [ItemIds.GrowBag + 1], [ItemIds.Spawn]),
        new("Strohbeet auslegen", [BlockIds.StrawBed0], [ItemIds.DryGrass], [BlockIds.Dirt]),
        new("Asche aus der Feuerstelle", [ItemIds.WoodAsh], [ItemIds.Firewood], Kind(ToolKind.FireStarter)),
        new("Flechtzaun mit Lehmputz bestreichen", [BlockIds.WattleDaub], [BlockIds.WattleFence], [ItemIds.Daub]),
        new("Volk zieht in den Bienenkorb", [BlockIds.SkepBees], [BlockIds.Skep]),
        new("liegen lassen, bis es verdirbt", [ItemIds.Rot], [ItemIds.Berries]),
        new("gefettetes Rohfell liegen lassen", [ChemistryItems.Pelt], [ChemistryItems.OiledHide]),
        new("Tiere füttern", [ItemIds.Manure, ItemIds.Egg, ItemIds.FertileEgg], [ItemIds.Wheat], [BlockIds.Henbox]),
        new("Eimer am Wasser füllen", [ItemIds.WaterLiquid, ItemIds.BucketWater], [ItemIds.Bucket]),
        new("Gießkanne am Wasser füllen", [Core.Content.WaterCans.Full], [Core.Content.WaterCans.Empty]),
        new("Kupferkanne am Wasser füllen", [Core.Content.VariantIds.CopperCanFull], [Core.Content.VariantIds.CopperCan]),
        new("Blechkanne am Wasser füllen", [Core.Content.VariantIds.TinCanFull], [Core.Content.VariantIds.TinCan]),
        new("Drucksprüher am Wasser füllen", [Core.Content.VariantIds.SprayerFull], [Core.Content.VariantIds.Sprayer]),
        new("Schnee mit der Schneeschaufel zusammenschieben", [SnowLayers.SnowBlock], [Core.Content.WeatherPack.Shovel], [ItemIds.Snow]),
        new("Bienen aus dem Korb in die Bienengranate fangen", [Core.Content.Thrown.ThrownItems.Beenade], [Core.Content.Thrown.ThrownItems.BeenadeOpen], [BlockIds.SkepBees]),
        new("melken", [ItemIds.MilkLiquid, ItemIds.BucketMilk], [ItemIds.Bucket]),
        new("Milch im Fass stehen lassen", [ItemIds.Quark], [ItemIds.BucketMilk], [ItemIds.PickledVegetables, ItemIds.Sauerkraut], [BlockIds.Barrel]),
        new("Milch im Butterfass stampfen", [MeadowItems.Butter], [ItemIds.BucketMilk], [BlockIds.Churn]),
        new("im Keller reifen lassen", [ItemIds.Cheese], [ItemIds.CheeseYoung]),
        new("Käse räuchern", [ItemIds.SmokedCheese], [ItemIds.Cheese], [BlockIds.SmokeRack], [ItemIds.Firewood]),
        // Paket Forage: wie der Käse in Keller und Höhle reift
        new("gewachsten Käse im Keller reifen lassen", [Core.Content.Forage.ForageIds.WaxedCheese], [Core.Content.Forage.ForageIds.WaxedRawCheese]),
        new("Käse in der dunklen Höhle schimmeln lassen", [Core.Content.Forage.ForageIds.BlueCheese], [ItemIds.CheeseYoung]),
        new("in Wachstuch einschlagen", [.. Enumerable.Range(ItemIds.WrappedFood, ItemIds.WrappedCakeSlice - ItemIds.WrappedFood + 1).Select(i => (ushort)i)], [ItemIds.WaxCloth], [ItemIds.CakeSlice]),
        new("Brotbrett: belegen", [ItemIds.OpenBread, ItemIds.Sandwich], [BlockIds.BreadBoard], [ItemIds.BreadSlice], [ItemIds.CookedMeat]),
        new("Brotbrett: Pastete legen", [ItemIds.RawPie], [BlockIds.BreadBoard], [ItemIds.Dough], [ItemIds.Berries]),
        new("Brotbrett: Rührkuchen anrühren", [ItemIds.RawCake], [BlockIds.BreadBoard], [ItemIds.Flour], [ItemIds.Egg], [ItemIds.Berries], [ItemIds.BucketMilk]),
        new("Brotbrett: Pastete anschneiden", [ItemIds.PieSlice], [BlockIds.BreadBoard], [ItemIds.Pie], Kind(ToolKind.Knife)),
        new("Brotbrett: Kuchen anschneiden", [ItemIds.CakeSlice], [BlockIds.BreadBoard], [ItemIds.Cake], Kind(ToolKind.Knife)),
        new("Sand und Kies auswaschen", [ItemIds.WashPanSand, ItemIds.WashPanGravel, ItemIds.GoldNugget, Core.Content.Trade.TradeIds.Coin], [ItemIds.WashPan], [BlockIds.Sand]),
        new("Knochenerde in die Pfanne füllen", [ItemIds.WashPanBones], [ItemIds.WashPan], [MoreEarth.BonySoil]),
        new("beim Schatzsucher kaufen", [Core.Content.Trade.TradeIds.TreasureSketch], [Core.Content.Trade.TradeIds.Coin]),
        new("Krug am Wasser füllen", [Stowage.JugFull], [Stowage.Jug]),
        new("Krug am Fass mit Milch füllen", [Stowage.JugMilk], [Stowage.Jug], [ItemIds.BucketMilk], [BlockIds.Barrel]),
        new("Krug am Fass mit Saft füllen", [ItemIds.JugJuice], [Stowage.Jug], [ItemIds.BucketGrapeJuice], [BlockIds.Barrel]),
        new("Krug am Fass mit Wein füllen", [ItemIds.JugWine], [Stowage.Jug], [ItemIds.BucketGrapeWine], [BlockIds.Barrel]),
        new("im Tiegel schmelzen", [ItemIds.CrucibleMolten], [ItemIds.Crucible], [ItemIds.CopperNugget], [ItemIds.Charcoal]),
        new("Hochofen: läuft mit dem Roheisen ab", [ItemIds.Slag], [BlockIds.BlastFurnace], [ItemIds.PigIron]),
        new("abgeworfen am Boden", [.. Core.Content.Animals.AntlerGrowth.Items]),
        new("Kadaver ausnehmen: Hirsch", [ItemIds.Antler, ItemIds.RawSinew], Kind(ToolKind.Knife)),
        new("Kadaver im Schleichen ausnehmen: Trophäe", [Core.Content.Herdbook.Trophies.Raw], Kind(ToolKind.Knife)),
        new("in Erde graben", [ItemIds.Worm], Kind(ToolKind.Shovel)),
        new("angeln", [.. Fishes.All.Select(f => f.Item)], [ItemIds.StickRod], [ItemIds.Worm]),
        new("Fisch zerlegen", [ItemIds.FishBones], [.. Fishes.All.Select(f => f.Item)], Kind(ToolKind.Knife)),
        new("mit dem Handbohrer bohren", [ItemIds.DrillCore], [BlockIds.CoreDrill], [ItemIds.IronDrillBit, ItemIds.SteelDrillBit]),
        new("im Kühlschrank abkühlen", [ItemIds.CoolPad], [BlockIds.Fridge], [ItemIds.GelPad]),
        new("am Rüstungsständer zusammenbauen", Each(d => ArmorParts.IsAssembled(d.Id)), [BlockIds.ArmorStand], Kind(ToolKind.Needle), Each(d => ArmorParts.Info(d.Id) is not null)),
        .. Trees.All.Where(t => Boards.OfLog(t.Log) != 0).Select(t => new Deed("am liegenden Stamm Bretter sägen", [Boards.OfLog(t.Log)], [t.Log], Kind(ToolKind.Saw))),
        new("am liegenden Stamm Feuerholz hacken", [ItemIds.Firewood], [.. Trees.All.Select(t => t.Log)], Kind(ToolKind.Axe)),
        .. Trees.All.Where(t => LaidLogs.Peeled(t.Log) != 0).Select(t => new Deed("liegenden Stamm schälen", LaidLogs.HasBark(t.Log) ? [ItemIds.OakBark, LaidLogs.Peeled(t.Log)] : [LaidLogs.Peeled(t.Log)], [t.Log], Kind(ToolKind.Knife))),
        new("geschälten Stamm beschnitzen", [.. CarvedLogs.Items], LaidLogs.PeeledItems, Kind(ToolKind.Knife)),
        .. GroundWork.All.Select(t => new Deed($"am Boden {t.Verb}", [t.Output.Id], [t.Input], t.Held != 0 ? [t.Held] : Kind(t.Tool))), // Käse, Klumpen und Kristallerz, Fisch, Brot, Haut
        .. ToolMaterials.All.Select(m => m.Metal).Select(m => new Deed("ein angefangenes Schmiedestück vom Amboss nehmen", [Forging.PieceItem(m)], [Metals.Ingot(m)],
            Each(d => Anvils.Is(d.Id)), Kind(ToolKind.Hammer), Kind(ToolKind.Tongs), [BlockIds.Forge])),
        new("mit der Mähmaschine mähen", [.. FieldItems.Sheaves], [FieldItems.Reaper]),
        new("flüssiges Roheisen am Hochofen abstechen", [Core.Content.SteelIds.FullLadle], [Core.Content.SteelIds.EmptyLadle], [BlockIds.BlastFurnace], [ItemIds.PigIron]),
        new("Späne aus der Drehbank", [.. MachiningItems.Swarfs.Select(s => s.Swarf)], [BlockIds.Lathe]),
        new("mit der Glasmacherpfeife Glas aufnehmen", [Core.Content.KilnIds.LoadedPipe], [Core.Content.KilnIds.Pipe], [Core.Content.KilnIds.Item(Core.Content.KilnPart.GlassFurnace)], [ItemIds.GlassBatch], [ItemIds.Charcoal]),
        new("Glas an der Pfeife kalt werden lassen", [Core.Content.KilnIds.Cullet], [Core.Content.KilnIds.LoadedPipe]),
        .. Enumerable.Range(0, Core.Content.GardenIds.Hedges).Select(k => new Deed("Hecke schneiden", [Trees.Def(Core.Content.GardenIds.HedgeTrees[k]).Leaves], [Core.Content.GardenIds.HedgeId(k)],
            [.. ItemRegistry.All.Where(d => Core.Content.ToolItems.IsShears(d.Id)).Select(d => d.Id)])),
        .. Enumerable.Range(0, Core.Content.GardenIds.Hues).Select(k => new Deed("Beton gießen und fest werden lassen", // glatt, wie er liegt, und aus der Schalung
            [(ushort)(Core.Content.GardenIds.Smooth + k), (ushort)(Core.Content.GardenIds.Boarded + k)], [(ushort)(Core.Content.GardenIds.Fresh + k)], [Core.Content.GardenIds.Formwork])),
        new("eine Wachsplatte auf dem Plattenspieler bespielen", [Core.Content.MusicIds.OwnDisc], [Core.Content.MusicIds.BlankDisc], [Core.Content.MusicIds.Block(Core.Content.MusicPart.Gramophone)], [Core.Content.MusicIds.Ocarina]), // Paket Music
        // Paket Pantry: Presse, zu lange geröstet, in der Hitze geschmolzen
        new("Zuckerrohr oder Zuckerrübe in der Obstpresse pressen", [Core.Content.PantryIds.BucketSap], [Core.Content.PantryIds.CaneStalk, Core.Content.PantryIds.SugarBeet], [ItemIds.Bucket], [BlockIds.FruitPress]),
        new("Kaffee zu lange rösten", [Core.Content.PantryIds.Burnt], [Core.Content.PantryIds.GreenCoffee], [Core.Content.PantryIds.RoastPan], [ItemIds.Firewood], Kind(ToolKind.FireStarter)),
        new("Zartbitterschokolade in der Hitze schmelzen lassen", [Core.Content.PantryIds.MoltenDark], [Core.Content.PantryIds.BarDark]),
        new("Vollmilchschokolade in der Hitze schmelzen lassen", [Core.Content.PantryIds.MoltenMilk], [Core.Content.PantryIds.BarMilk]),
        new("eine Schneekugel rollen und hochheben", [.. Enumerable.Range(0, Core.Content.LeisureIds.BallSizes).Select(k => (ushort)(Core.Content.LeisureIds.Ball + k))], [Core.Content.Thrown.ThrownItems.Snowball]),
        new("Glasflasche am Wasser füllen", [Core.Content.PipeIds.BottleFull], [Core.Content.KilnIds.Bottle]),
        new("Glasflasche am Fass mit Milch füllen", [Core.Content.PipeIds.BottleMilk], [Core.Content.KilnIds.Bottle], [BlockIds.Barrel], [ItemIds.BucketMilk]),
        new("Glasflasche am Fass mit Saft füllen", [Core.Content.PipeIds.BottleJuice], [Core.Content.KilnIds.Bottle], [BlockIds.Barrel], [ItemIds.BucketGrapeJuice]),
        new("Glasflasche am Fass mit Gegorenem füllen", [Core.Content.PipeIds.BottleWine], [Core.Content.KilnIds.Bottle], [BlockIds.Barrel], [ItemIds.BucketGrapeJuice]),
        new("Kleintiere mit dem Kescher fangen", [Core.Content.LeisureIds.LiveFrog, Core.Content.LeisureIds.LiveCrayfish, Core.Content.LeisureIds.LiveCrab], [ItemIds.ButterflyNet]),
        // Paket Relics
        new("ein Fossil mit Meißel und Pinsel freilegen", [.. Enumerable.Range(0, Core.Content.RelicIds.WallKinds).Select(Core.Content.RelicIds.WallOf), .. Enumerable.Range(0, Core.Content.RelicIds.Parts).Select(k => Core.Content.RelicIds.PartId(k))],
            Kind(ToolKind.Chisel), Kind(ToolKind.Hammer), [Core.Content.RelicIds.Brush]),
        new("ein Fossil zerschlagen", [Core.Content.RelicIds.Shard], Kind(ToolKind.Pickaxe)),
        // Paket Dyeing
        new("Laub vom wilden Maulbeerbaum pflücken, manchmal mit einem Gelege", [Core.Content.DyeingIds.MulberryLeaves, Core.Content.DyeingIds.SilkEggs]),
        new("Lauge aus dem Fass schöpfen", [Core.Content.DyeingIds.BucketLye], [Core.Content.DyeingIds.Lye], [ItemIds.Bucket], [BlockIds.Barrel]),
        new("Lauge und Talg im Färbekessel sieden", [Core.Content.DyeingIds.BucketSoap], [Core.Content.DyeingIds.BucketLye], [ItemIds.Tallow], [Core.Content.DyeingIds.Kettle]),
        new("Leinen kürzer im Sud lassen", [.. Enumerable.Range(0, Core.Content.DyeingIds.ShadeLinens).Select(k => (ushort)(Core.Content.DyeingIds.ShadeLinen + k))],
            [ItemIds.Linen], [Core.Content.DyeingIds.Kettle], [Core.Content.DyeingIds.Madder], [Core.Content.DyeingIds.Weld], [Core.Content.DyeingIds.WoadBall], [Core.Content.DyeingIds.Vat]),
        new("Vorhang aus gefärbter Seide nähen", [.. Enumerable.Range(1, Core.Content.DyeingIds.Hues - 1).Select(h => (ushort)(Core.Content.DyeingIds.Curtain + h * 8))], [Core.Content.DyeingIds.Curtain], [Core.Content.DyeingIds.Kettle]),
        new("Kissen aus gefärbter Seide nähen", [.. Enumerable.Range(1, Core.Content.DyeingIds.Hues - 1).Select(h => (ushort)(Core.Content.DyeingIds.Cushion + h))], [Core.Content.DyeingIds.Cushion], [Core.Content.DyeingIds.Kettle]),
        new("Einmachglas füllen", [Core.Content.PreserveIds.JarOpen], [Core.Content.PreserveIds.Jar], [ItemIds.Berries, ItemIds.Carrot]),
        new("Einmachglas mit Gummiring und Deckel schließen", [Core.Content.PreserveIds.JarRing, Core.Content.PreserveIds.JarClosed, Core.Content.PreserveIds.JarLoose], [Core.Content.PreserveIds.JarOpen], [Core.Content.PreserveIds.Ring], [Core.Content.PreserveIds.Lid]),
        new("Einmachglas verkorken", [Core.Content.PreserveIds.JarCork], [Core.Content.PreserveIds.JarOpen], [Core.Content.PreserveIds.Cork]),
        new("eingekochtes Glas mit Wachs bestreichen", [Core.Content.PreserveIds.JarWaxed], [Core.Content.PreserveIds.JarCork], [Core.Content.PreserveIds.Bath, Core.Content.PreserveIds.Cooker], [ItemIds.Beeswax]),
        new("Konservendose füllen", [Core.Content.PreserveIds.CanOpen], [Core.Content.PreserveIds.Can], [ItemIds.Berries, ItemIds.Carrot]),
        new("Dosendeckel auflegen", [Core.Content.PreserveIds.CanLidded], [Core.Content.PreserveIds.CanOpen], [Core.Content.PreserveIds.CanLid]),
        new("Konservendose falzen", [Core.Content.PreserveIds.CanSealed], [Core.Content.PreserveIds.CanLidded], Kind(ToolKind.Hammer)),
        new("Konservendose öffnen und leer essen", [Core.Content.PreserveIds.CanUsed], [Core.Content.PreserveIds.CanSealed], [Core.Content.PreserveIds.Cooker], [Core.Content.PreserveIds.Opener, .. Kind(ToolKind.Knife)]),
    ];

    private bool Act()
    {
        bool more = false;
        foreach (var d in _deeds)
            if (d.Needs.All(Any)) foreach (ushort id in d.Gives) more |= Get(id, d.How);
        return more;
    }

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;
}
