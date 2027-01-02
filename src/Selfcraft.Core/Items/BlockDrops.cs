using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Was beim Abbauen eines Blocks zu Boden fällt und wie lange es dauert.
/// Gestein gibt nur mit einer Spitzhacke ab Kupfer etwas her, Stämme nur mit dem Beil. Seit Vintage-Treue 2 wie in Vintage Story:
/// Laub gibt selten Stöcke und Eichensamen (verzweigtes Laub öfter), hohes Gras nur mit dem Messer Trockengras, Kies nur Kies,
/// wilder Weizen und Flachs Samen (und reif Korn und Fasern). Mengen wie „im Mittel 1,3“ werden zufällig gerundet.
/// </summary>
public static class BlockDrops
{
    /// <summary>Stücke (bei Erz mit Güte: Klumpen) je Erzblock im Mittel, und Salpeter je Anflug, wie in Vintage Story.</summary>
    public const double OrePerBlock = 1.25, SaltpeterPerBlock = 0.5;

    /// <summary>Welches Werkzeug ein Material schneller abbaut.</summary>
    public static ToolKind BestTool(BlockMaterial m) => m switch
    {
        BlockMaterial.Stone => ToolKind.Pickaxe,
        BlockMaterial.Wood => ToolKind.Axe,
        BlockMaterial.Soil => ToolKind.Shovel,
        BlockMaterial.Plant => ToolKind.Knife,
        BlockMaterial.Leaves => ToolKind.Axe, // wie in Vintage Story: das Beil kommt durchs Laub, das Messer nicht
        _ => ToolKind.None,
    };

    /// <summary>Nutzt sich das Werkzeug beim Abbauen eines Blocks ab, ob es passt oder nicht (Vintage Story: „damagedby blockbreaking“)?</summary>
    public static bool WearsBreaking(ToolKind kind) =>
        kind is ToolKind.Pickaxe or ToolKind.Axe or ToolKind.Shovel or ToolKind.Knife or ToolKind.Hoe or ToolKind.Sword or ToolKind.Hammer
            or ToolKind.Scythe or ToolKind.Saw or ToolKind.GeoHammer || kind == Content.OreIds.ProspectingPick
        || kind == ToolItems.ShearsKind || kind == ToolItems.WrenchKind || kind == Crowbars.Kind || kind is Content.WeatherPack.ShovelKind or Content.WeatherPack.BroomKind;

    /// <summary>Passt das Werkzeug zum Block (schneller, und es nutzt sich ab)? Bei Erzen muss auch die Stufe reichen.</summary>
    public static bool Suits(BlockDef block, ToolInfo? tool) =>
        tool is not null && block.Material != BlockMaterial.None && tool.Tier >= block.MinTier
        && (BestTool(block.Material) == tool.Kind || tool.Kind == ToolKind.Scythe && block.Material == BlockMaterial.Plant
            || tool.Form == ToolForm.Mattock && block.Material == BlockMaterial.Soil
            || tool.Kind == ToolKind.Saw && block.Material == BlockMaterial.Wood
            || tool.Kind == Content.WeatherPack.ShovelKind && SnowLayers.Is(block.Id)
            || tool.Kind == Content.WeatherPack.BroomKind && Content.SkyIds.IsDrift(block.Id)
            || tool.Kind == ToolItems.ShearsKind && block.Material == BlockMaterial.Leaves
            || tool.Kind == Crowbars.Kind && Crowbars.Pries(block.Id)
            || tool.Form == ToolForm.Machete && block.Material is (BlockMaterial.Leaves or BlockMaterial.Plant)
            || tool.Form == ToolForm.Driver && Content.EpochTools.Unscrews(block.Id)
            || tool.Kind == Content.OreIds.ProspectingPick && block.Material == BlockMaterial.Stone); // Paket Erze: wie in Vintage Story eine Spitzhacke

    /// <summary>
    /// Kommt man damit überhaupt voran? Braucht der Block ein Werkzeug, prallt jedes falsche oder zu schwache ab, und er bleibt stehen
    /// (Entscheidung des Nutzers, wie in Vintage Story): Kein Erz geht mehr verloren, und durch Fels geht es erst mit Kupfer.
    /// </summary>
    public static bool CanHarvest(BlockDef block, ToolInfo? tool) =>
        !block.NeedsTool || Suits(block, tool);

    /// <summary>Geht von Hand weg, gibt aber nur geschnitten (Messer, Sense) etwas her: hohes Gras und die niedrigen Büschel der Wildnis.</summary>
    public static bool OnlyCut(ushort id) => id == BlockIds.TallGrass || ClimateDrops.OnlyCut(id);

    /// <summary>
    /// Sekunden zum Abbauen mit diesem Werkzeug (null = Hand), unendlich, wenn es abprallt (<see cref="CanHarvest"/>);
    /// <paramref name="speed"/> ist die Regel „Abbautempo“ der Welt.
    /// </summary>
    public static double BreakSeconds(BlockDef block, ToolInfo? tool, double speed = 1)
    {
        if (!CanHarvest(block, tool)) return double.PositiveInfinity;
        double t = Digging.Seconds(block);
        if (Suits(block, tool)) t /= Digging.Bite(block, tool!);
        return System.Math.Max(0.05, t / speed);
    }

    /// <summary>
    /// Vintage Story „NatFloat“: Mittelwert ± Streuung gleichverteilt, dann zufällig gerundet (0,7 heißt 70 % Chance auf eins).
    /// </summary>
    public static int Amount(Random rng, double avg, double var = 0)
    {
        double v = avg + (rng.NextDouble() * 2 - 1) * var;
        if (v <= 0) return 0;
        int whole = (int)v;
        return whole + (rng.NextDouble() < v - whole ? 1 : 0);
    }

    private static void Add(List<ItemStack> list, ushort id, int count)
    {
        if (count > 0) list.Add(new ItemStack(id, count));
    }

    /// <summary>
    /// Was fällt (zufällig, je nach Werkzeug). <paramref name="cropYield"/> mindert bei Feldfrüchten alles außer den Samen (wild ein Viertel,
    /// Kälte- und Hitzeschaden).
    /// </summary>
    /// <summary>
    /// Gestein, das beim Abbauen in Brocken zerfällt (Vintage Story: rock.json, 2,5 ± 0,5 Steine). Obsidian und Bauxit geben
    /// ihre eigenen Brocken (OreDrops).
    /// </summary>
    public static bool Crumbles(ushort block) => System.Array.IndexOf(World.Rocks.All, block) >= 0
        || Content.OreIds.IsRock(block) && block != Content.OreIds.BauxiteRock || MoreRocks.Is(block);

    /// <summary>Der ganze Felsblock, den ein Block im Schleichen hergibt (Findling und Gemeißeltes: ihr Gestein), sonst 0.</summary>
    public static ushort RockOf(ushort block)
    {
        if (Chiseled.Is(block) && block != BlockIds.Construct) block = Chiseled.MaterialOf(block);
        if (World.Rocks.IsErratic(block)) block = BlockRegistry.Get(block).Drop;
        return Crumbles(block) ? block : (ushort)0;
    }

    public static List<ItemStack> Roll(ushort blockId, ToolInfo? tool, Random rng, double cropYield = 1)
    {
        // Umbau Schritt 7, Teil 4: gemeißelt gibt es, was der volle Block des Materials gäbe; die Form geht verloren,
        // herausgeschlagene Würfel geben nichts (vorläufig von Claude)
        if (LaidLogs.IsWorked(blockId)) return []; // was noch in ihm steckt, sagt seine Form (LogWork.Rest)
        if (ShroomLogs.Is(blockId)) return []; // Stamm oder Feuerholz, je nachdem, ob Brut darin wächst (ShroomLogs.Rest)
        if (Lamps.IsBunch(blockId)) return [new ItemStack(Lamps.Candle, Lamps.BunchCount(blockId))]; // Kerzenbund: alle Kerzen
        if (Content.JoineryIds.IsStickLayer(blockId)) return [new ItemStack(ItemIds.Stick, 9)]; // Stocklage: die neun Stöcke (Vintage Story)
        if (Chiseled.Is(blockId) && blockId != BlockIds.Construct) return Roll(Chiseled.MaterialOf(blockId), tool, rng, cropYield);
        var list = new List<ItemStack>();
        var def = BlockRegistry.Get(blockId);
        if (!CanHarvest(def, tool)) return list;
        if (Content.Forage.ForageRules.Drops(blockId, rng) is { } forage) return forage; // Larven und Termiten
        if (DeadWood.Roll(blockId, rng) is { } dead) return dead; // Äste und Stümpfe toter Bäume
        if (Content.FloraDrops.Roll(blockId, rng) is { } flora) return flora; // Paket Flora
        if (Content.GardenRules.Drops(blockId) is { } garden) return garden; // Paket Garden
        if (NatureItems.Roll(blockId, rng) is { } natural) return natural; // Natur: Korallenfels, Teichbinse, verzweigtes Laub
        if (tool?.Kind == Crowbars.Kind && Crowbars.Salvage(blockId, rng) is { Count: > 0 } pried) return [.. pried, .. Clutter.Is(blockId) ? Content.Wardrobe.ClosetDrops(blockId, rng) : []]; // Brechstange: Bretter aus morschem Holz
        if (Clutter.Is(blockId)) return [.. Clutter.Drops(blockId), .. Content.Wardrobe.ClosetDrops(blockId, rng)]; // Ruinen-Zierat: morsch zerfällt er, im Kleiderschrank hängt noch etwas
        if (blockId == BlockIds.MossGround && tool?.Kind is ToolKind.Knife or ToolKind.Shovel) return [new ItemStack(def.Drop, 1), new ItemStack(OverlayItems.Moss, OverlayItems.MossPerBlock)]; // das Moos liegt obenauf
        if (Content.HomeIds.IsRailing(blockId)) return [new ItemStack(def.Drop, System.Numerics.BitOperations.PopCount((uint)Content.HomeIds.RailingSides(blockId)))]; // jede Seite war ein Stück
        if (Content.FurnishIds.IsScrap(blockId)) // Schrotthaufen: je größer, desto mehr Schrott, dazu ein Metallteil
            return [new ItemStack(Content.FurnishIds.MetalScrap, Content.FurnishIds.ScrapKind(blockId) + 1), new ItemStack(Content.FurnishIds.MetalParts, 1)];
        if (Wrecks.Is(blockId)) return Wrecks.Drops(blockId, tool?.Kind == ToolKind.Axe, rng); // Trümmer: Feuerholz, lose Steine oder nichts
        if (TorchHolders.TorchIn(blockId) is var held and not 0) Add(list, held, 1); // die Fackel aus dem Halter; der Halter folgt unten
        if (Furniture.CoverOf(blockId) is var cover and not 0) Add(list, cover, 1); // Bezug des Stuhls, Fell vom Hocker; das Möbel folgt unten
        if (RockOf(blockId) != 0)
        {
            Add(list, ItemIds.StoneChunk, Amount(rng, 2.5, 0.5));
            if (blockId == Content.OreIds.Chert && rng.NextDouble() < 0.35) list.Add(new ItemStack(ItemIds.Flint, 1));
            return list;
        }
        if (Content.Animals.PastureIds.IsSigned(blockId)) Add(list, Content.Animals.PastureIds.Sign, 1); // das Warnschild; der Zaun folgt unten
        bool knife = tool?.Kind == ToolKind.Knife;
        switch (blockId)
        {
            case BlockIds.Leaves:
                // Vintage Story (leaves/normal.json): Stock 0,02, Eichensamen 0,02
                Add(list, ItemIds.Stick, Amount(rng, 0.02));
                Add(list, ItemIds.OakSeed, Amount(rng, 0.02));
                break;
            case BlockIds.BranchyLeaves:
                // Vintage Story (leaves/branchy.json): ein Stock, Eichensamen 0,05
                Add(list, ItemIds.Stick, Amount(rng, 1));
                Add(list, ItemIds.OakSeed, Amount(rng, 0.05));
                break;
            case BlockIds.TallGrass:
                // Vintage Story: nur mit Messer (oder Sense) gibt es ein Trockengras, mit der Hand nichts; Samen und Fasern nie
                if (knife || tool?.Kind == ToolKind.Scythe) list.Add(new ItemStack(ItemIds.DryGrass, ToolForms.DryGrass(tool)));
                break;
            case >= BlockIds.Cattail and <= BlockIds.ReedInWater: // Vintage Story (reedpapyrus.json): je Pflanze ein Halm, mit der Hand wie mit dem Messer
                list.Add(new ItemStack(ItemIds.ReedStalk, 1)); // zum Flechten (BagItems)
                break;
            case BlockIds.CattailCut or BlockIds.CattailCutInWater: // Vintage Story: die Stoppeln geben eine Wurzel, auch mit der Hand
                list.Add(new ItemStack(ItemIds.CattailRoot, 1));
                break;
            case var _ when Mushrooms.Of(blockId) is { } shroom: // Pilze pflückt man mit der Hand, einen je Stelle; am Stamm ist jede Seite derselbe
                list.Add(new ItemStack(shroom.Id, 1));
                break;
            case BlockIds.Vine: // Vintage Story: jedes Stück gibt sich selbst, auch mit der Hand
                list.Add(new ItemStack(ItemIds.VineStrand, 1));
                break;
            case >= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds:
                // Heilkräuter: Schafgarbe und Lavendel geben ein bis zwei Kräuter (mit der Hand wie mit dem Messer); die anderen Blumen pflückt man zum Färben
                if (HealingHerbs.Harvest(blockId, rng) is { } herb) list.Add(herb);
                else if (DyeItems.IsPicked(blockId)) list.Add(new ItemStack(blockId, 1));
                break;
            case >= BlockIds.WildHive and < BlockIds.WildHive + 4: // Getränke, Teil 5: der Stock ist dahin
                list.Add(new ItemStack(ItemIds.Honeycomb, Bees.CombsPerHive));
                break;
            case >= BlockIds.SkepFull and < BlockIds.SkepFull + 4: // Vintage Story: die Ernte kostet den Korb, ein Teil des Schilfs bleibt
                list.Add(new ItemStack(ItemIds.Honeycomb, Bees.CombsPerSkep));
                Add(list, ItemIds.ReedStalk, rng.Next(Bees.ReedBackMin, Bees.ReedBackMax + 1));
                break;
            case >= BlockIds.CharcoalLayer and < BlockIds.CharcoalLayer + Charring.Layers: // im Ganzen: je Lage ein Stück (einzeln: GameServer.Charring.cs)
                list.Add(new ItemStack(ItemIds.Charcoal, Charring.LayersOf(blockId)));
                break;
            case BlockIds.LooseFlint:
                Add(list, ItemIds.Flint, Amount(rng, 1.3));
                break;
            case Glazing.QuartzVein or >= BlockIds.Quartz and <= BlockIds.AmethystHanging: // Quarzgang und Kristalle in Höhlen
                Add(list, ItemIds.Quartz, GlazingItems.QuartzFrom(blockId, rng));
                if (blockId is BlockIds.Amethyst or BlockIds.AmethystHanging) // der Amethyst selbst, für violettes Glas
                    Add(list, Content.GlazeIds.Amethyst, Amount(rng, GlazingItems.AmethystPerCluster));
                break;
            case >= Content.GlazeIds.RoseCrystal and <= Content.GlazeIds.SmokyCrystalHanging: // Rosen- und Rauchquarz
                Add(list, Content.GlazeIds.QuartzOf(blockId), Amount(rng, GlazingItems.QuartzPerCluster));
                break;
            case Glazing.GoldVein:
                Add(list, ItemIds.GoldOre, Amount(rng, GlazingItems.GoldOrePerBlock));
                Add(list, ItemIds.Quartz, Amount(rng, GlazingItems.QuartzPerGoldBlock));
                break;
            case BlockIds.FlintVein:
                Add(list, ItemIds.Flint, Amount(rng, 1.5));
                break;
            case BlockIds.MudBrick:
            case BlockIds.MudBrickDark:
                // Vintage Story: Lehmziegel bröckeln beim Abbauen, im Mittel kommen 85 % zurück
                Add(list, blockId, Amount(rng, 0.85));
                break;
            case BlockIds.BerryBushRipe:
                list.Add(new ItemStack(ItemIds.Berries, rng.Next(1, 3)));
                break;
            case >= BlockIds.BerryBushFrom and < BlockIds.BerryBushEnd: // ohne den Server: ohne Eigenschaften und Bienen
                list.AddRange(BerryBushes.Drops(blockId, BushTraits.None, 1, rng));
                break;
            case BlockIds.GrapeVineRipe: // Getränke: die Rebe zum Umpflanzen und ein paar Trauben
                list.Add(new ItemStack(BlockIds.GrapeVine, 1));
                list.Add(new ItemStack(ItemIds.Grapes, rng.Next(2, 5)));
                break;
            case BlockIds.Clay:
            case BlockIds.RedClay:
            case MoreEarth.FireClay:
                // Vintage-Treue 8, Teil 5: 4,5 ± 1 Klumpen wie in Vintage Story (rawclay.json), blauer oder roter Ton, Feuerton
                Add(list, blockId switch { BlockIds.RedClay => ItemIds.RedClayBall, MoreEarth.FireClay => ItemIds.FireClay, _ => ItemIds.ClayBall }, Amount(rng, 4.5, 1));
                break;
            case BlockIds.Peat:
            case BlockIds.SparsePeat:
                Add(list, ItemIds.PeatPiece, Amount(rng, Peat.PiecesPerBlock, Peat.PiecesSpread));
                break;
            case BlockIds.LooseStones or > Rocks.Loose0 and < Rocks.Loose0 + Rocks.Grouped or >= StoneRocks.Loose0 and < StoneRocks.Ashlar0:
            case var _ when MoreRocks.IsLoose(blockId):
                list.Add(new ItemStack(ItemIds.StoneChunk, 1)); // Vintage Story (loosestones.json): einer
                break;
            case >= BlockIds.DetailFrom and < BlockIds.DetailFrom + BlockIds.DetailCount when DetailDrops.Roll(blockId, rng) is { } found: // Wildnis, kleine Formen
                list.AddRange(found);
                break;
            case >= Rocks.Rubble0 and < Rocks.Rubble0 + Rocks.Grouped - Rocks.Old or >= StoneRocks.Rubble0 and < StoneRocks.Loose0 or >= BlockIds.MoreFrom and < BlockIds.MoreEnd when DetailDrops.Roll(blockId, rng) is { } rubble: // Geröll der neuen Gesteine
                list.AddRange(rubble);
                break;
            case BlockIds.Ice:
            case BlockIds.SnowyIce:
                list.Add(new ItemStack(ItemIds.IceLump, IceItems.LumpsPerBlock));
                break;
            case >= BlockIds.IceFloe and < BlockIds.IceFloeEnd:
                list.Add(new ItemStack(ItemIds.IceLump, rng.Next(IceItems.LumpsPerFloe, IceItems.LumpsPerFloeMost + 1)));
                break;
            case BlockIds.SnowLayer:
            case >= SnowLayers.From and < SnowLayers.SnowBlock:
            case BlockIds.Firn: // mit der Hand zerstiebt er, wie hohes Gras ohne Messer
                if (tool?.Kind == ToolKind.Shovel)
                    list.Add(new ItemStack(ItemIds.Snow, blockId == BlockIds.Firn ? IceItems.SnowPerFirn : SnowLayers.Of(blockId) * IceItems.SnowPerLayer));
                break;
            case SnowLayers.SnowBlock when tool?.Kind == ToolKind.Shovel: // sonst bleibt er ein Block
                list.Add(new ItemStack(ItemIds.Snow, SnowLayers.Full * IceItems.SnowPerLayer));
                break;
            case BlockIds.SaltpeterOre: // Vintage Story (saltpeter.json): im Mittel ein halber je Anflug
                Add(list, ItemIds.Saltpeter, Amount(rng, SaltpeterPerBlock));
                break;
            case Minerals.SulfurCrust:
                Add(list, ItemIds.Sulfur, Amount(rng, OrePerBlock));
                break;
            case Content.Chemistry.ChemistryBlocks.BoraxOre: // Paket Chemistry: im Mittel 1,25 wie in Vintage Story
                list.Add(new ItemStack(Content.Chemistry.ChemistryItems.Borax, rng.Next(4) == 0 ? 2 : 1));
                break;
            case Content.Chemistry.ChemistryBlocks.AlumOre:
                list.Add(new ItemStack(Content.Chemistry.ChemistryItems.Alum, rng.Next(4) == 0 ? 2 : 1));
                break;
            case BlockIds.PhosphoriteOre:
                Add(list, ItemIds.Phosphorite, Amount(rng, OrePerBlock));
                break;
            case Larder.RockSalt:
                Add(list, ItemIds.SaltLump, Amount(rng, Larder.LumpsPerBlock, Larder.LumpsSpread));
                break;
            case BlockIds.CoalOre: // Vintage Story (ore-ungraded.json): alle drei Kohlen im Mittel 1,25
                Add(list, ItemIds.Coal, Amount(rng, OrePerBlock));
                break;
            case Minerals.LigniteOre:
            case Minerals.AnthraciteOre:
                Add(list, blockId == Minerals.LigniteOre ? ItemIds.Lignite : ItemIds.Anthracite, Amount(rng, OrePerBlock));
                break;
            case >= Content.OreIds.Chert and <= Content.OreIds.Wall0 - 1 when Content.OreDrops.Roll(list, blockId, rng): // Paket Erze
                break;
            case >= Content.GradedOres.First and < Content.GradedOres.End when Content.OreDrops.Roll(list, blockId, rng): // seine Erze in anderer Güte
                break;
            case Minerals.ZincOre:
            case Minerals.BismuthOre:
            case Minerals.ChromiteOre:
            case >= Content.GradedOres.First and < Content.GradedOres.First + Content.GradedOres.Lumped * 3: // arme, reiche und ergiebige davon
                Add(list, OreLumps.Of(blockId), Amount(rng, OrePerBlock));
                break;
            case >= Content.SkyIds.LugCast and <= Content.SkyIds.Wrack: // Funde im Watt (Paket Weather)
                list.AddRange(Content.WeatherPack.Roll(blockId, rng)!);
                break;
            case >= BlockIds.WaterlifeFrom and < BlockIds.WaterlifeFrom + BlockIds.ModernGroupSize when WaterlifeItems.Roll(blockId, rng) is { } washed: // Wasserwelt
                list.AddRange(washed);
                break;
            default:
                if (ClimateDrops.Has(blockId)) ClimateDrops.Roll(list, blockId, tool, rng); // Wildnis: Kakteen, Heide, Tundra
                else if (Ores.Of(blockId) is var (oreKind, grade))
                {
                    // Vintage Story (ore-graded.json): im Mittel 1,25 Klumpen, darin je Güte die feste Brockenzahl (Ores.Nuggets); Pyrit gibt es dort nicht
                    Add(list, OreLumps.Of(blockId), oreKind == Ores.Pyrite ? 1 : Amount(rng, OrePerBlock));
                    if (oreKind < Ores.Kinds && rng.NextDouble() < CrystalOres.Chance) list.Add(new ItemStack(CrystalOres.Of(oreKind, grade), 1)); // Vintage-Treue 8, Teil 5
                }
                else if (Trees.IsLeaves(blockId))
                {
                    // Vintage Story (leaves/normal.json): Stock 0,02, dazu selten ein Samen der Art; mehr gibt das verzweigte Laub (NatureItems.Roll).
                    // Bambuslaub gibt nur Setzlinge (Wiki „Bamboo“)
                    if (blockId is not (BlockIds.GreenBambooLeaves or BlockIds.BrownBambooLeaves))
                        Add(list, ItemIds.Stick, Amount(rng, 0.02));
                    if (Trees.DefOf(blockId) is { } tree) Add(list, TreeSeeds.SeedOf(tree.Kind), Amount(rng, TreeSeeds.PerLeaf(tree.Kind)));
                    if (Trees.DefOf(blockId)?.Kind == TreeKind.Walnut) Add(list, Content.DyeingIds.WalnutHusk, Amount(rng, 0.12)); // Paket Dyeing
                }
                else if (Farming.CropOf(blockId) is { } crop)
                {
                    bool ripe = blockId == crop.RipeStage;
                    double y = cropYield;
                    if (crop == Farming.Wheat)
                    {
                        // Vintage Story (Dinkel): unreif 0,7 Samen, reif 1,2 Samen und 6 ± 1 Korn
                        Add(list, ItemIds.WheatSeeds, Amount(rng, ripe ? 1.2 : 0.7));
                        if (ripe) Add(list, ItemIds.Wheat, Amount(rng, 6 * y, 1 * y));
                    }
                    else if (crop == Farming.Flax)
                    {
                        // Vintage Story (Flachs): unreif 0,7 Samen, reif 1,2 Samen, 3 ± 0,5 Leinsamen und 4 ± 0,5 Fasern
                        Add(list, ItemIds.FlaxSeeds, Amount(rng, ripe ? 1.2 : 0.7));
                        if (ripe)
                        {
                            Add(list, ItemIds.FlaxGrain, Amount(rng, 3 * y, 0.5 * y));
                            Add(list, ItemIds.FlaxFibers, Amount(rng, 4 * y, 0.5 * y));
                        }
                    }
                    else if (crop == Farming.Pumpkin)
                    {
                        // Vintage Story: die Mutterpflanze gibt nichts; Kürbisse wachsen an den Ranken, Kerne aus dem Kürbis
                    }
                    else
                    {
                        // Vintage Story (Möhren, Zwiebeln, Rüben, Roggen): reif 1,2 Samen und die Ernte, bei Gemüse eine Stufe davor
                        // 0,99 Samen und etwas Ernte (Möhren 3 ± 1), sonst 0,7 Samen; die Ananas ab Stufe 11 0,99 Samen
                        bool almost = blockId == crop.RipeStage - 1 && crop.AlmostAvg > 0;
                        bool late = almost || crop.SeedsFrom > 0 && blockId - crop.FirstStage + 1 >= crop.SeedsFrom;
                        Add(list, crop.Seed, Amount(rng, ripe ? 1.2 : late ? 0.99 : 0.7));
                        if (ripe) Add(list, crop.Produce, Amount(rng, crop.RipeAvg * y, crop.RipeVar * y));
                        if (ripe && crop == Farming.Onion) Add(list, Content.DyeingIds.OnionSkin, Amount(rng, 3 * y, 1 * y)); // Paket Dyeing
                        else if (almost) Add(list, crop.Produce, Amount(rng, crop.AlmostAvg * y, crop.AlmostVar * y));
                    }
                }
                else if (def.Drop != BlockIds.Air) list.Add(new ItemStack(def.Drop, 1));
                break;
        }
        return list;
    }
}
