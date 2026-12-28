using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Gruppe „Erze“: Malachit, Limonit, Magnetit, Zinkblende, Wismutglanz, Braunkohle und Anthrazit; Beute, Bronze ohne Zinn, Brennstoffe.</summary>
public static class MineralsTests
{
    private static readonly OreVariant[] Variants = [OreVariant.Malachite, OreVariant.Limonite, OreVariant.Magnetite];
    private static readonly OreGrade[] Grades = Enum.GetValues<OreGrade>();

    private static ToolInfo? Pick(Metal m) => ItemRegistry.Get(Metals.Tool(m, MetalTool.Pickaxe)).Tool;

    [Test]
    public static void VariantsMapBackAndForth()
    {
        foreach (var v in Variants)
            foreach (var g in Grades)
            {
                int kind = v == OreVariant.Malachite ? 0 : 2;
                ushort id = Minerals.Block(v, g);
                Assert.True(BlockRegistry.Get(id).Id == id && Ores.Block(kind, g, v) == id, $"{v} {g}: Block steht an seiner Stelle");
                Assert.True(Ores.Of(id) == (kind, g) && Minerals.VariantOf(id) == v, $"{v} {g}: hin und zurück");
                Assert.True(OreScan.KindOf(id) == kind && ElectricItems.Drills(id), $"{v} {g}: Scanner und Bohrhammer kennen es");
                Assert.Equal(Minerals.Block(v, OreGrade.Medium), Lexicon.ItemFor(id), $"{v} {g}: eine Seite im Lexikon je Gestalt");
            }
        foreach (int kind in new[] { 0, 1, 2 })
            Assert.True(Grades.All(g => Minerals.VariantOf(Ores.Block(kind, g)) == OreVariant.Common), $"altes Erz {kind} ist die gewöhnliche Gestalt");
        Assert.True(BlockRegistry.Get(Minerals.Block(OreVariant.Malachite, OreGrade.Poor)).Name == "Armer Malachit"
                    && BlockRegistry.Get(Minerals.Block(OreVariant.Magnetite, OreGrade.Bountiful)).Name == "Ergiebiger Magnetit", "der Name zeigt die Güte");
        foreach (ushort id in new[] { Minerals.ZincOre, Minerals.BismuthOre, Minerals.LigniteOre, Minerals.AnthraciteOre })
            Assert.True(Ores.Of(id) is null && Minerals.IsOre(id) && ElectricItems.Drills(id) && OreScan.KindOf(id) >= 0, $"{BlockRegistry.Get(id).Name}: ohne Güte, aber Erz");
        Assert.True(!Minerals.IsOre(BlockIds.Stone) && !Minerals.IsOre(Glazing.QuartzVein), "Stein und Quarzgang sind kein Erz");
    }

    [Test]
    public static void OresGiveTheirLumps()
    {
        var rng = new Random(5);
        int Count(ushort block, ushort item, ToolInfo? tool) => BlockDrops.Roll(block, tool, rng).Where(s => s.Id == item).Sum(s => s.Count);
        // Klumpen und Brocken je Güte: OreLumpTests
        foreach (var g in Grades)
        {
            ushort malachite = Minerals.Block(OreVariant.Malachite, g), limonite = Minerals.Block(OreVariant.Limonite, g), magnetite = Minerals.Block(OreVariant.Magnetite, g);
            Assert.True(Count(malachite, OreLumps.Of(malachite), Pick(Metal.Copper)) is 1 or 2 && Count(limonite, OreLumps.Of(limonite), Pick(Metal.Bronze)) is 1 or 2
                        && Count(magnetite, OreLumps.Of(magnetite), Pick(Metal.Bronze)) is 1 or 2, $"{g}: ein Klumpen, manchmal zwei, mit der passenden Spitzhacke");
            Assert.Equal(0, Count(limonite, OreLumps.Of(limonite), Pick(Metal.Copper)), $"Limonit {g} nicht mit Kupfer");
        }
        Assert.True(Count(Minerals.AnthraciteOre, ItemIds.Anthracite, Pick(Metal.Copper)) == 0 && Count(Minerals.LigniteOre, ItemIds.Lignite, Pick(Metal.Copper)) > 0,
            "Braunkohle mit der Kupferspitzhacke, Anthrazit erst mit Bronze");

        // Braunkohle und Anthrazit geben so viel wie Steinkohle
        double Mean(ushort block, ushort item) => Enumerable.Range(0, 3000).Average(_ => Count(block, item, Pick(Metal.Steel)));
        double coal = Mean(BlockIds.CoalOre, ItemIds.Coal), lignite = Mean(Minerals.LigniteOre, ItemIds.Lignite), anthracite = Mean(Minerals.AnthraciteOre, ItemIds.Anthracite);
        Assert.True(System.Math.Abs(lignite - coal) < 0.06 && System.Math.Abs(anthracite - coal) < 0.06, $"im Mittel gleich viel ({coal:0.00}, {lignite:0.00}, {anthracite:0.00})");

        // Kristalle: gleiche Chance wie beim alten Erz, in der Güte des Blocks
        var rich = Minerals.Block(OreVariant.Magnetite, OreGrade.Rich);
        int crystals = Enumerable.Range(0, 20000).Sum(_ => Count(rich, CrystalOres.Of(2, OreGrade.Rich), Pick(Metal.Bronze)));
        Assert.True(crystals is > 130 and < 270, $"etwa jeder hundertste Block hat einen Kristall ({crystals} von 20000)");
    }

    [Test]
    public static void LooseLumpsLieOnTheGround()
    {
        var rng = new Random(7);
        foreach (var (loose, item, ore) in new[]
                 {
                     (Minerals.LooseMalachite, ItemIds.MalachiteChunk, Minerals.Block(OreVariant.Malachite, OreGrade.Medium)),
                     (Minerals.LooseLimonite, ItemIds.LimoniteChunk, Minerals.Block(OreVariant.Limonite, OreGrade.Medium)),
                     (Minerals.LooseMagnetite, ItemIds.MagnetiteChunk, Minerals.Block(OreVariant.Magnetite, OreGrade.Medium)),
                     (Minerals.LooseLignite, ItemIds.Lignite, Minerals.LigniteOre),
                     (Minerals.LooseZinc, ItemIds.Sphalerite, Minerals.ZincOre),
                     (Minerals.LooseBismuth, ItemIds.Bismuthinite, Minerals.BismuthOre),
                 })
        {
            var def = BlockRegistry.Get(loose);
            Assert.True(BlockRegistry.IsLoose(loose) && def is { Render: RenderKind.Pebble, Solid: false, NeedsSupport: true, NeedsTool: false }, $"{def.Name} liegt lose am Boden");
            Assert.True(BlockDrops.Roll(loose, null, rng) is [{ Count: 1 } only] && only.Id == item, $"{def.Name} mit der Hand");
            Assert.True(Minerals.OreOfLoose(loose) == ore && Lexicon.ItemFor(loose) == item, $"{def.Name} führt zu seinem Erz und seiner Seite");
            Assert.True(ItemCatalog.Listed.All(d => d.Id != loose), $"{def.Name} steht nicht in der Liste");
            Assert.True(MarkRules.OfBlock(loose) is { } mark && mark == MarkRules.OfBlock(ore) && mark.Icon == MarkIcon.Ore, $"{def.Name}: Marker wie das Lager darunter");
            Assert.True(Models.Loose(loose, 0).Count > 4 && !Models.Loose(loose, 0).SequenceEqual(Models.Loose(loose, 1)), $"{def.Name}: Form, je Stelle anders");
        }
        Assert.Equal("Malachit", MarkRules.OfBlock(Minerals.Block(OreVariant.Malachite, OreGrade.Rich))!.Value.Name, "Marker ohne Güte");
        Assert.Equal("Zinkblende", MarkRules.OfBlock(Minerals.ZincOre)!.Value.Name, "Marker ohne „(im Gestein)“");
        Assert.Equal("Kupferkies", MarkRules.OfBlock(BlockIds.LooseCopper)!.Value.Name, "alte Brocken wie bisher");
    }

    private static ItemStack Cu(int n) => new(ItemIds.CopperNugget, n);
    private static ItemStack Zn(int n) => new(ItemIds.Sphalerite, n);
    private static ItemStack Bi(int n) => new(ItemIds.Bismuthinite, n);

    [Test]
    public static void BismuthBronzeNeedsItsShares()
    {
        // Das Rezept aus dem Lexikon ergibt genau einen Barren
        var bar = Casting.Mix([Cu(Casting.BismuthBronzeCopper), Zn(Casting.BismuthBronzeZinc), Bi(Casting.BismuthBronzeBismuth)]);
        Assert.True(bar is { Ok: true, Metal: Metal.BismuthBronze, Units: Casting.UnitsPerIngot } && bar.MeltTemperature == Heat.MeltPoint(Metal.Copper), "ein Barren Wismutbronze, geschmolzen bei der Hitze des Kupfers");

        // Grenzen: je 20 Brocken sind 5 % einer
        foreach (var (cu, zn, bi, ok) in new[]
                 {
                     (14, 4, 2, true), (10, 6, 4, true), (12, 4, 4, true), (12, 6, 2, true), // 20/10, 30/20, 20/20, 30/10
                     (15, 3, 2, false), (11, 7, 2, false), (15, 4, 1, false), (11, 4, 5, false), // 15, 35 % Zink; 5, 25 % Wismut
                 })
        {
            var mix = Casting.Mix([Cu(cu), Zn(zn), Bi(bi)]);
            Assert.True(mix.Ok == ok && (ok ? mix.Metal == Metal.BismuthBronze : mix.Problem.Length > 0), $"{cu} Kupfer, {zn} Zink, {bi} Wismut: {(ok ? "Wismutbronze" : "keine")} ({mix.Problem})");
        }
        // Barren zählen wie Brocken: 3 Barren Kupfer, 25 Zinkblende, 15 Wismutglanz
        Assert.True(Casting.Mix([new ItemStack(Metals.Ingot(Metal.Copper), 3), Zn(25), Bi(15)]) is { Ok: true, Units: 500 }, "auch mit Kupferbarren");

        // Meldungen sagen, woran es liegt
        string Why(params ItemStack[] content) => Casting.Mix(content).Problem;
        Assert.True(Why(Cu(15), Zn(3), Bi(2)).Contains("Zu wenig Zink") && Why(Cu(11), Zn(7), Bi(2)).Contains("Zu viel Zink"), "Zink zu wenig und zu viel");
        Assert.True(Why(Cu(15), Zn(5)).Contains("Zu wenig Wismut") && Why(Cu(17), Bi(3)).Contains("Zu wenig Zink"), "eine Zutat fehlt ganz");
        Assert.True(Casting.Mix([Zn(4)]) is { Ok: true, Metal: Metal.Zinc, Units: 20 } && Casting.Mix([Bi(4)]) is { Ok: true, Metal: Metal.Bismuth }, "allein zu Barren");
        Assert.True(Casting.Mix([new ItemStack(Core.Content.OreIds.ZincIngot, 1), Cu(13)]) is { Metal: Metal.Brass } or { Metal: null }, "Zinkbarren zählt wie Zinkblende");
        Assert.True(Why(Zn(4), Bi(4)).StartsWith("Zink und Wismut lassen"), "beides ohne Kupfer: kein Guss");
        Assert.True(Why(Cu(12), Zn(5), Bi(3), new ItemStack(ItemIds.Cassiterite, 1)).Contains("Zinn nicht mit Zink"), "nicht mit Zinn");
        foreach (var other in new[] { new ItemStack(Metals.Ingot(Metal.Bronze), 1), new ItemStack(ItemIds.PigIron, 1), new ItemStack(ItemIds.GoldNugget, 1), new ItemStack(ItemIds.GlassBatch, 1) })
            Assert.True(!Casting.Mix([Zn(4), Bi(2), other]).Ok && !Casting.Mix([Cu(12), Zn(5), Bi(3), other]).Ok, $"nicht mit {ItemRegistry.Get(other.Id).Name}");
        Assert.True(Casting.Mix([Cu(18), new ItemStack(ItemIds.Cassiterite, 2)]) is { Ok: true, Metal: Metal.Bronze }, "Zinnbronze wie bisher");

        // In den Tiegel ja, in den alten Schmelzofen und in die Barrenform nicht
        foreach (ushort id in new[] { ItemIds.Sphalerite, ItemIds.Bismuthinite })
        {
            Assert.True(ContainerRules.Accepts(ContainerKind.Campfire, Casting.ContentFirst, id) && ContainerRules.Accepts(ContainerKind.Forge, Casting.ContentFirst, id), "Feuerstelle und Esse nehmen es");
            Assert.True(!ContainerRules.Accepts(ContainerKind.Smelter, ContainerRules.SmelterMoldSlot + 1, id) && Casting.Units(new ItemStack(id, 1), out _) == 0, "kein eigenes Metall");
            Assert.True(ItemCatalog.ProcessesUsing(id).Any(p => p.Output == Metals.Ingot(Metal.BismuthBronze) && p.Fuel == ItemIds.Charcoal), "die Liste erklärt den Weg zur Wismutbronze");
            Assert.True(ItemCatalog.OtherUses(id).Contains("Wismutbronze"), "und der Kurztext auch");
        }
    }

    // ---------------- Mehrere Erze, dasselbe Metall ----------------

    /// <summary>Jede Sorte geht durch jeden Weg zum Metall und gibt je Brocken gleich viel; gemischt geht es genauso.</summary>
    [Test]
    public static void EveryChunkOfAMetalIsWorthTheSame()
    {
        Assert.True(Ores.CopperChunks.Length == 2 && Ores.IronChunks.Length == 3 && Ores.CopperChunks[0] == ItemIds.CopperNugget && Ores.IronChunks[0] == ItemIds.IronOreChunk, "zwei Kupfererze, drei Eisenerze");
        Assert.True(Ores.CopperChunks.All(Ores.IsCopperChunk) && Ores.IronChunks.All(Ores.IsIronChunk) && !Ores.IsSharedChunk(ItemIds.Cassiterite) && Ores.MainChunk(ItemIds.Cassiterite) == ItemIds.Cassiterite, "Zinnstein steht für sich");
        foreach (int kind in new[] { 0, 1, 2 })
            foreach (var g in Grades)
                Assert.Equal(kind switch { 0 => ItemIds.CopperNugget, 1 => ItemIds.Cassiterite, _ => ItemIds.IronOreChunk }, Ores.Chunk(Ores.Block(kind, g)), "die alten Erze geben ihre alten Brocken");

        // Kupfer: Tiegel und Schmelzofen; Eisen: Rennofen und Hochofen; beide: Elektroofen
        foreach (ushort id in Ores.CopperChunks)
        {
            string name = ItemRegistry.Get(id).Name;
            Assert.True(Casting.Units(new ItemStack(id, 1), out var m) == Casting.UnitsPerNugget && m == Metal.Copper, $"{name}: Tiegel");
            Assert.True(Metals.MeltUnits(id, out m) == 1 && m == Metal.Copper, $"{name}: Schmelzofen");
            Assert.True(ContainerRules.Accepts(ContainerKind.Campfire, Casting.ContentFirst, id) && ContainerRules.Accepts(ContainerKind.Forge, Casting.ContentFirst, id)
                        && ContainerRules.Accepts(ContainerKind.Smelter, ContainerRules.SmelterMeltFirst, id), $"{name}: Feuerstelle, Esse und Schmelzofen nehmen es");
            Assert.True(Casting.Mix([new ItemStack(id, 18), new ItemStack(ItemIds.Cassiterite, 2)]) is { Ok: true, Metal: Metal.Bronze, Units: 100 }, $"{name}: Bronze");
            Assert.True(Casting.Mix([new ItemStack(id, 12), Zn(5), Bi(3)]) is { Ok: true, Metal: Metal.BismuthBronze, Units: 100 }, $"{name}: Wismutbronze");
        }
        foreach (var kind in new[] { ContainerKind.Bloomery, ContainerKind.BlastFurnace })
            for (int slot = 0; slot < ContainerRules.SlotCount(kind); slot++)
                Assert.True(Ores.IronChunks.All(id => ContainerRules.Accepts(kind, slot, id) == ContainerRules.InputSlots(kind).Contains(slot)), $"{ContainerRules.Title(kind)}, Feld {slot}");
        foreach (ushort id in Ores.CopperChunks.Concat(Ores.IronChunks))
        {
            string name = ItemRegistry.Get(id).Name;
            Assert.True(ContainerRules.InputSlots(ContainerKind.ElectricFurnace).All(s => ContainerRules.Accepts(ContainerKind.ElectricFurnace, s, id)), $"{name}: Elektroofen");
            Assert.True(Mechanics.RecipeFor(ContainerKind.ElectricFurnace, id) is { } r && r == Mechanics.RecipeFor(ContainerKind.ElectricFurnace, Ores.MainChunk(id)), $"{name}: derselbe Ertrag im Elektroofen");
            Assert.True(ItemCatalog.ProcessesUsing(Ores.MainChunk(id)).All(ItemCatalog.ProcessesUsing(id).Contains), $"{name}: das Nachschlagewerk nennt jeden Weg");
            Assert.True(!ContainerRules.Accepts(ContainerKind.Campfire, Casting.ContentFirst, id) || Ores.IsCopperChunk(id), $"{name}: Eisen nicht in den Tiegel");
        }

        // Gemischt
        Assert.True(Casting.Mix([Cu(7), new ItemStack(ItemIds.MalachiteChunk, 11), new ItemStack(ItemIds.Cassiterite, 2)]) is { Ok: true, Metal: Metal.Bronze, Units: 100 }, "Kupferkies und Malachit im selben Tiegel");
        var oven = new BlockContainer(new BlockPos(0, 0, 0), ContainerKind.Bloomery);
        int[] at = ContainerRules.InputSlots(ContainerKind.Bloomery);
        (oven.Slots[at[0]], oven.Slots[at[1]], oven.Slots[at[2]]) = (new ItemStack(ItemIds.IronOreChunk, 14), new ItemStack(ItemIds.LimoniteChunk, 5), new ItemStack(ItemIds.MagnetiteChunk, 9));
        Assert.True(Ores.IronChunks.All(id => oven.InputOf(id) == 28) && oven.InputOf(ItemIds.CopperNugget) == 0 && !oven.InputEmpty, "alle Sorten zählen zusammen");
        oven.TakeInput(ItemIds.IronOreChunk, Smithing.OrePerBloom);
        Assert.True(oven.InputOf(ItemIds.IronOreChunk) == 8 && oven.Slots[at[0]] == new ItemStack(ItemIds.IronOreChunk, 8) && oven.Slots[at[1]].IsEmpty && oven.Slots[at[2]].IsEmpty, "die kleinen Stapel zuerst, die Felder werden frei");
    }

    /// <summary>Wo ein Rezept Kupfer- oder Eisenbrocken will, nimmt es jede Sorte.</summary>
    [Test]
    public static void RecipesTakeAnyChunk()
    {
        Assert.True(Recipes.IsGroup(ItemIds.CopperNugget) && Recipes.Accepts(ItemIds.CopperNugget, ItemIds.MalachiteChunk) && Recipes.Accepts(ItemIds.IronOreChunk, ItemIds.LimoniteChunk),
            "jede Sorte desselben Metalls");
        Assert.True(!Recipes.Accepts(ItemIds.CopperNugget, ItemIds.IronOreChunk) && !Recipes.Accepts(ItemIds.CopperNugget, ItemIds.Cassiterite), "kein anderes Metall");
        Assert.Equal("Kupferbrocken (beliebig)", Recipes.IngredientName(ItemIds.CopperNugget), "Name der Zutat");
        var inv = new Inventory();
        inv.Add(new ItemStack(ItemIds.MalachiteChunk, 1));
        inv.Add(new ItemStack(ItemIds.CopperNugget, 1));
        Assert.True(Recipes.CountFor(inv, ItemIds.CopperNugget) == 2 && Recipes.TakeFor(inv, ItemIds.CopperNugget, 1).Id == ItemIds.CopperNugget
                    && Recipes.TakeFor(inv, ItemIds.CopperNugget, 1).Id == ItemIds.MalachiteChunk, "beide Sorten zählen und werden genommen");
    }

    /// <summary>Drei Eisenerze im selben Rennofen: vierzig Brocken zusammen, zwei Luppen.</summary>
    [Test]
    public static void MixedOresShareABloomery() => Run((server, a, pump, feet) =>
    {
        var bloomery = feet.Offset(2, 0, 0);
        server.SetBlocks((bloomery.Offset(0, -1, 0), BlockIds.Granite), (bloomery, BlockIds.Bloomery), (bloomery.Offset(0, 1, 0), BlockIds.BloomeryChimney));
        Assert.Eventually(() => a.World.GetBlock(bloomery) == BlockIds.Bloomery && server.ContainerSlotsForTest(bloomery).Length == 5, pump, "Rennofen steht");
        int[] at = ContainerRules.InputSlots(ContainerKind.Bloomery);
        foreach (var (slot, id, n) in new[] { (at[0], ItemIds.IronOreChunk, 6), (at[1], ItemIds.LimoniteChunk, 7), (at[2], ItemIds.MagnetiteChunk, 6) })
            server.PutInContainerForTest(bloomery, slot, new ItemStack(id, n));
        server.PutInContainerForTest(bloomery, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 9));
        server.LightForTest(bloomery);
        Thread.Sleep(200);
        pump();
        Assert.True(a.World.GetBlock(bloomery) == BlockIds.Bloomery, "neunzehn Brocken reichen nicht");
        server.PutInContainerForTest(bloomery, at[0], new ItemStack(ItemIds.IronOreChunk, 30));
        server.LightForTest(bloomery);
        Assert.Eventually(() => a.World.GetBlock(bloomery) == BlockIds.BloomeryLit, pump, "dreiundvierzig schon");
        var slots = server.ContainerSlotsForTest(bloomery);
        Assert.True(at.Sum(i => slots[i].Count) == 3 && slots[ContainerRules.FuelSlot].Count == 7, "vierzig Brocken und zwei Holzkohle für zwei Luppen");
        Assert.Eventually(() => server.ContainerSlotsForTest(bloomery)[ContainerRules.OutputSlot] is { Id: ItemIds.Bloom, Count: 2 }, pump, "zwei Luppen", timeoutMs: 30000);
    });

    /// <summary>Welcher Ofen welchen Brennstoff nimmt. Reihenfolge der Spalten: Braunkohle, Steinkohle, Anthrazit, Koks, Holzkohle, Feuerholz.</summary>
    [Test]
    public static void EveryCoalHasItsFurnace()
    {
        ushort[] fuels = [ItemIds.Lignite, ItemIds.Coal, ItemIds.Anthracite, ItemIds.Coke, ItemIds.Charcoal, ItemIds.Firewood];
        foreach (var (kind, takes) in new[]
                 {
                     (ContainerKind.Campfire, "111111"), (ContainerKind.Stove, "111111"), (ContainerKind.SteamEngine, "111111"), (ContainerKind.SteamBoiler, "111111"),
                     (ContainerKind.MineLoco, "111111"), (ContainerKind.Cementation, "011110"), (ContainerKind.Finery, "001110"), (ContainerKind.BlastFurnace, "001100"),
                     (ContainerKind.CokeOven, "110000"), (ContainerKind.Bloomery, "011110"), (ContainerKind.Forge, "111110"),
                 })
            for (int i = 0; i < fuels.Length; i++)
                Assert.Equal(takes[i] == '1', ContainerRules.Accepts(kind, ContainerRules.FuelSlot, fuels[i]), $"{ContainerRules.Title(kind)}: {ItemRegistry.Get(fuels[i]).Name}");
        foreach (ushort f in fuels) Assert.True(FireRules.IsKilnFuel(f) == (f != ItemIds.Anthracite) && BoatEngine.FuelOf(f) == FireRules.FuelSeconds(f), $"Brenngrube und Dampfboot: {ItemRegistry.Get(f).Name}");

        // Braunkohle kühler und kürzer als Steinkohle, Anthrazit am heißesten und längsten
        double T(ushort id) => Heat.FuelTemperature(id);
        double S(ushort id) => FireRules.FuelSeconds(id);
        Assert.True(T(ItemIds.Lignite) < T(ItemIds.Coal) && S(ItemIds.Lignite) < S(ItemIds.Coal) && T(ItemIds.Lignite) > T(BlockIds.Log), "Braunkohle zwischen Holz und Steinkohle");
        Assert.True(fuels.All(f => f == ItemIds.Anthracite || T(f) < T(ItemIds.Anthracite) && S(f) < S(ItemIds.Anthracite)), "Anthrazit über allen");
        Assert.True(FireRules.KilnHours(ItemIds.Coal) < FireRules.KilnHours(ItemIds.Lignite) && FireRules.KilnHours(ItemIds.Lignite) < FireRules.KilnHours(ItemIds.Firewood), "Brenngrube ebenso");
        // Was sie erreichen: Braunkohle Kalk, Feuerstein und gerade noch Kupfer; Anthrazit mit Wind Roheisen, offen aber kein Glas
        Assert.True(T(ItemIds.Lignite) > Cooking.Single(ItemIds.Flint).MeltPoint && T(ItemIds.Lignite) > Heat.MeltPoint(Metal.Copper) && T(ItemIds.Lignite) < Heat.MeltPoint(Metal.CastIron), "Braunkohle");
        Assert.True(T(ItemIds.Anthracite) < GlazingItems.GlassMelts && T(ItemIds.Anthracite) < Mechanics.BlastWorkTemperature
                    && T(ItemIds.Anthracite) + Mechanics.BlowerHeat > Mechanics.BlastWorkTemperature, "Anthrazit");
        Assert.True(!FireRules.IsKilnFuel(BlockIds.Planks) && !FireRules.IsCoal(ItemIds.Firewood), "Bretter nicht in die Grube, Holz ist keine Kohle");
    }

    /// <summary>Wismutbronze auf der offenen Feuerstelle, nur mit Braunkohle: Es dauert, aber es wird ein Tiegel Bronze, und die Zutaten sind weg.</summary>
    [Test]
    public static void BismuthBronzeMeltsOverLignite() => Run((server, a, pump, feet) =>
    {
        var fire = feet.Offset(2, 0, 0);
        server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.Campfire), (fire.Offset(0, 1, 0), BlockIds.Air));
        int vessel = ContainerRules.VesselSlot(ContainerKind.Campfire);
        Assert.Eventually(() => server.ContainerSlotsForTest(fire).Length > Casting.ContentFirst, pump, "Feuerstelle steht");
        server.PutInContainerForTest(fire, vessel, new ItemStack(ItemIds.Crucible, 1));
        server.PutInContainerForTest(fire, Casting.ContentFirst, Cu(14));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 1, Zn(10));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 2, Bi(6));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 3, new ItemStack(ItemIds.MalachiteChunk, 10)); // beide Kupfererze im selben Tiegel
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Lignite, 20));
        server.LightForTest(fire);
        Assert.Eventually(() => server.ContainerSlotsForTest(fire)[vessel].Id == ItemIds.CrucibleMolten, pump, "über Braunkohle geschmolzen", timeoutMs: 60000);
        var slots = server.ContainerSlotsForTest(fire);
        Assert.True(Casting.Unpack(slots[vessel].Data) is { Metal: Metal.BismuthBronze, Units: 200 }, "zwei Barren Wismutbronze im Tiegel");
        Assert.True(slots.Skip(Casting.ContentFirst).Take(Casting.ContentSlots).All(s => s.IsEmpty), "Kupfer, Zinkblende und Wismutglanz sind verbraucht");
        int burnt = 20 - slots[ContainerRules.FuelSlot].Count;
        Console.WriteLine($"    {burnt} Braunkohle für 200 Einheiten");
        Assert.True(burnt is >= 2 and <= 8, $"ein paar Stück Braunkohle ({burnt})");
    });

    /// <summary>Pyrit allein im Tiegel: Über Feuerholz kommt der Schwefel ins Feld „Fertig“, der Tiegel bleibt, und zu wenig Pyrit bleibt liegen.</summary>
    [Test]
    public static void PyriteGivesSulfurInTheCrucible() => Run((server, a, pump, feet) =>
    {
        var fire = feet.Offset(2, 0, 0);
        server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.Campfire), (fire.Offset(0, 1, 0), BlockIds.Air));
        int vessel = ContainerRules.VesselSlot(ContainerKind.Campfire);
        ItemStack[] In() => server.ContainerSlotsForTest(fire);
        Assert.Eventually(() => In().Length > Casting.ContentFirst, pump, "Feuerstelle steht");
        server.PutInContainerForTest(fire, vessel, new ItemStack(ItemIds.Crucible, 1));
        server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(ItemIds.Pyrite, 7));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 2, new ItemStack(ItemIds.Pyrite, 3));
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 20));
        server.LightForTest(fire);
        Assert.Eventually(() => In()[ContainerRules.OutputSlot] == new ItemStack(ItemIds.Sulfur, 2), pump, "acht von zehn Pyrit geben zwei Schwefel", timeoutMs: 60000);
        Assert.True(In()[vessel].Id == ItemIds.Crucible && In().Skip(Casting.ContentFirst).Take(Casting.ContentSlots).Sum(s => s.Count) == 2, "der Tiegel bleibt, zwei Pyrit ebenso");
    });

    internal static void Run(Action<GameServer, GameClient, Action, BlockPos> body)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 40,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Offset(2, 0, 0).Chunk), Pump, "Chunk");
            body(server, a, Pump, feet);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
