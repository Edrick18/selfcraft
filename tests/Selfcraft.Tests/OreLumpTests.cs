using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Erzklumpen (<see cref="OreLumps"/>): einer je Erzblock, je Güte größer, erst unter dem Hammer oder im Pochwerk Brocken, nirgends zu schmelzen.</summary>
public static class OreLumpTests
{
    private static readonly OreGrade[] Grades = Enum.GetValues<OreGrade>();

    /// <summary>Jeder Erzblock mit Klumpen: sein Brocken und wie viele er vor den Klumpen gab. Der Ertrag je Block darf sich nicht ändern.</summary>
    private static readonly (ushort Block, ushort Chunk, int Count)[] Blocks =
    [
        .. Rows(g => Ores.Block(0, g), ItemIds.CopperNugget, 3, 4, 5, 7), .. Rows(g => Ores.Block(1, g), ItemIds.Cassiterite, 1, 2, 3, 4), .. Rows(g => Ores.Block(2, g), ItemIds.IronOreChunk, 4, 5, 6, 8),
        .. Rows(g => Minerals.Block(OreVariant.Malachite, g), ItemIds.MalachiteChunk, 3, 4, 5, 7), .. Rows(g => Minerals.Block(OreVariant.Limonite, g), ItemIds.LimoniteChunk, 3, 4, 5, 7),
        .. Rows(g => Minerals.Block(OreVariant.Magnetite, g), ItemIds.MagnetiteChunk, 3, 4, 5, 7), // Vintage Story: wie Limonit
        (Minerals.ZincOre, ItemIds.Sphalerite, 4), (Minerals.BismuthOre, ItemIds.Bismuthinite, 4), (Minerals.ChromiteOre, ItemIds.Chromite, 4),
        .. Rows(g => Ores.Block(Ores.Pyrite, g), ItemIds.Pyrite, 2, 4, 6, 8), .. Rows(g => Ores.Block(Ores.Lead, g), ItemIds.Galena, 3, 4, 5, 7),
        .. Rows(g => Minerals.Block(OreVariant.Cerussite, g), ItemIds.Cerussite, 3, 4, 5, 7),
        .. Others(Minerals.ZincOre, ItemIds.Sphalerite), .. Others(Minerals.BismuthOre, ItemIds.Bismuthinite), .. Others(Minerals.ChromiteOre, ItemIds.Chromite),
        .. Deep(Core.Content.OreIds.SilverQuartz, Core.Content.OreIds.SilverNugget, 2, 3, 4, 5), // Vintage Story: Silber im Quarz 2 bis 5
        .. Deep(Core.Content.OreIds.SilverGalena, Core.Content.OreIds.SilverNugget, 3, 4), // nur arm und mittel
        .. Deep(Core.Content.OreIds.NickelOre, Core.Content.OreIds.NickelNugget, 3, 4, 5, 7), .. Deep(Core.Content.OreIds.IlmeniteOre, Core.Content.OreIds.Ilmenite, 3, 4, 5, 7),
        .. Deep(Core.Content.OreIds.RhodochrositeOre, Core.Content.OreIds.Rhodochrosite, 3, 4, 5, 7),
    ];

    /// <summary>Die Erze aus dem Paket Erze, arm bis ergiebig (so viele Güten, wie Zahlen da sind).</summary>
    private static IEnumerable<(ushort, ushort, int)> Deep(ushort ore, ushort chunk, params int[] counts) =>
        Grades.Take(counts.Length).Select(g => (Core.Content.GradedOres.Block(ore, g), chunk, counts[(int)g]));

    /// <summary>Arm, reich und ergiebig von Zinkblende, Wismutglanz und Chromit (mittel steht oben).</summary>
    private static IEnumerable<(ushort, ushort, int)> Others(ushort medium, ushort chunk) =>
        [(Core.Content.GradedOres.Block(medium, OreGrade.Poor), chunk, 3), (Core.Content.GradedOres.Block(medium, OreGrade.Rich), chunk, 5),
            (Core.Content.GradedOres.Block(medium, OreGrade.Bountiful), chunk, 7)];

    private static IEnumerable<(ushort, ushort, int)> Rows(Func<OreGrade, ushort> block, ushort chunk, params int[] counts) => Grades.Select(g => (block(g), chunk, counts[(int)g]));

    private static ToolInfo? Pick(Metal m) => ItemRegistry.Get(Metals.Tool(m, MetalTool.Pickaxe)).Tool;

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    [Test]
    public static void EveryOreBlockGivesALumpSometimesTwo()
    {
        var rng = new Random(11);
        Assert.True(Blocks.Length == OreLumps.Count && Blocks.Select(b => OreLumps.Of(b.Block)).SequenceEqual(OreLumps.All), "jeder Klumpen gehört zu genau einem Erzblock");
        int lumps = 0, crystals = 0;
        foreach (var (block, _, _) in Blocks)
        {
            var def = BlockRegistry.Get(block);
            ushort lump = OreLumps.Of(block);
            Assert.True(OreLumps.Is(lump) && OreLumps.BlockOf(lump) == block, $"{def.Name}: hin und zurück");
            for (int i = 0; i < 400; i++)
            {
                var drops = BlockDrops.Roll(block, Pick(Metal.Steel), rng);
                Assert.True(drops[0].Id == lump && drops[0].Count is 1 or 2
                    && drops.Skip(1).Where(d => d.Id is not (ItemIds.Quartz or ItemIds.Galena)).All(d => d.Count == 1 && CrystalOres.KindOf(d.Id) == Ores.Of(block)),
                    $"{def.Name}: ein oder zwei Klumpen, höchstens ein Kristall dazu (bei Silber Quarz oder Bleiglanz)");
                lumps++;
                crystals += drops.Count(d => CrystalOres.KindOf(d.Id) is not null);
            }
            Assert.True(BlockDrops.Roll(block, null, rng).Count == 0 && (def.MinTier <= 2 || BlockDrops.Roll(block, Pick(Metal.Copper), rng).Count == 0), $"{def.Name}: ohne passende Spitzhacke nichts");
        }
        // Kristalle gibt es nur von Kupfer, Zinn und Eisen, das sind 24 der Blöcke
        Assert.True(crystals > lumps * 24 / Blocks.Length * CrystalOres.Chance * 0.6 && crystals < lumps * 24 / Blocks.Length * CrystalOres.Chance * 1.5, $"Kristallerz weiter bei 1 % ({crystals} von {lumps})");

        // Was keine Klumpen hat
        foreach (ushort id in new[] { BlockIds.CoalOre, Minerals.LigniteOre, Minerals.AnthraciteOre, BlockIds.SaltpeterOre, BlockIds.PhosphoriteOre, Glazing.QuartzVein, Larder.RockSalt, BlockIds.Stone, Minerals.SulfurCrust })
            Assert.True(OreLumps.Of(id) == 0 && BlockDrops.Roll(id, Pick(Metal.Steel), rng).All(d => !OreLumps.Is(d.Id)), $"{BlockRegistry.Get(id).Name}: kein Klumpen");
        // Lose Brocken bleiben Brocken
        foreach (var (loose, chunk) in new[] { (BlockIds.LooseCopper, ItemIds.CopperNugget), (BlockIds.LooseTin, ItemIds.Cassiterite), (BlockIds.LooseIron, ItemIds.IronOreChunk), (Minerals.LooseMalachite, ItemIds.MalachiteChunk), (Minerals.LoosePyrite, ItemIds.Pyrite), (Minerals.LooseCerussite, ItemIds.Cerussite) })
            Assert.True(BlockDrops.Roll(loose, null, rng) is [{ Count: 1 } one] && one.Id == chunk, $"{BlockRegistry.Get(loose).Name}: ein Brocken von Hand");
        Assert.True(Panning.Table.All(t => !OreLumps.Is(t.Item)), "Waschpfanne");
    }

    /// <summary>Auf hartem Boden mit diesem Hammer: was aus einem Klumpen wird, null, wenn nichts geschieht.</summary>
    private static ItemStack? Struck(ushort hammer, ItemStack what) =>
        GroundWork.Of(hammer == 0 ? ItemStack.Empty : new ItemStack(hammer, 1), what) is { } task ? GroundWork.Make(task, what).Single() : null;

    /// <summary>Unter jedem Hammer, auch dem Holzklöpfel, und im Pochwerk so viele Brocken, wie der Block früher gab.</summary>
    [Test]
    public static void TheHammerAndTheStampsGiveWhatTheBlockGaveBefore()
    {
        ushort[] hammers = [ItemIds.WoodMallet, ItemIds.StoneMallet, Metals.Tool(Metal.Copper, MetalTool.Hammer), Metals.Tool(Metal.Steel, MetalTool.Hammer)];
        foreach (var (block, chunk, count) in Blocks)
        {
            ushort lump = OreLumps.Of(block);
            foreach (ushort hammer in hammers)
                Assert.True(Struck(hammer, new ItemStack(lump, 5)) == new ItemStack(chunk, count), $"{Name(lump)} unter {Name(hammer)}: {count} × {Name(chunk)}");
            Assert.True(Struck(0, new ItemStack(lump, 1)) is null && Struck(ItemIds.FlintAxe, new ItemStack(lump, 1)) is null, $"{Name(lump)}: nicht ohne Hammer");
            Assert.True(Mechanics.RecipeFor(ContainerKind.StampMill, lump) is { InputCount: 1 } r && r.Output == chunk && r.OutputCount == count, $"{Name(lump)}: im Pochwerk ohne Zuschlag");
            Assert.True(ContainerRules.InputSlots(ContainerKind.StampMill).All(s => ContainerRules.Accepts(ContainerKind.StampMill, s, lump)) && Mechanics.RecipeFor(ContainerKind.Mill, lump) is null, "das Pochwerk nimmt ihn, die Mühle nicht");
        }
        Assert.True(OreLumps.All.Select(OreLumps.RecipeOf).Order().SequenceEqual(Enumerable.Range(2700, 36).Concat(Enumerable.Range(3250, 12))
            .Concat(Enumerable.Range(11250, 6)).Concat(Enumerable.Range(11258, 12))), "Rezepte 2700 bis 2735, 3250 bis 3261 und 11250 bis 11269 (ohne 11256, 11257)");
        Assert.Equal("", string.Join(", ", Recipes.All.Where(r => r.Inputs.Any(OreLumps.Is)).Select(r => $"{r.Id} {Name(r.Output.Id)}")), "im Raster zerschlägt man nichts mehr");
        Assert.True(Recipes.All.All(r => !OreLumps.Is(r.Output.Id)) && Mechanics.Recipes.All(r => !OreLumps.Is(r.Output)), "aus Brocken wird nie wieder ein Klumpen");
    }

    /// <summary>Kein Tiegel und kein Ofen nimmt Klumpen oder Kristallerz an.</summary>
    [Test]
    public static void NoFurnaceTakesLumpsOrCrystals()
    {
        ushort[] whole = [.. OreLumps.All, .. Enumerable.Range(0, Ores.Kinds).SelectMany(k => Grades.Select(g => CrystalOres.Of(k, g)))];
        ContainerKind[] furnaces =
        [
            ContainerKind.Campfire, ContainerKind.Forge, ContainerKind.Smelter, ContainerKind.Bloomery, ContainerKind.BlastFurnace, ContainerKind.ElectricFurnace, ContainerKind.Finery,
            ContainerKind.Cementation, ContainerKind.CokeOven, ContainerKind.Oven, ContainerKind.Stove,
        ];
        foreach (ushort id in whole)
        {
            Assert.True(!Casting.CanMelt(id) && Casting.Units(new ItemStack(id, 1), out _) == 0 && Metals.MeltUnits(id, out _) == 0, $"{Name(id)}: nicht in den Tiegel und den Schmelzofen");
            foreach (var kind in furnaces)
                for (int slot = 0; slot < ContainerRules.SlotCount(kind); slot++)
                    Assert.True(!ContainerRules.Accepts(kind, slot, id), $"{Name(id)}: {ContainerRules.Title(kind)}, Feld {slot}");
            Assert.True(ItemCatalog.ProcessesUsing(id).All(p => p.Station is ContainerKind.StampMill or ContainerKind.GroundStorage), $"{Name(id)}: nur Hammer und Pochwerk");
        }
        Assert.True(Casting.CanMelt(ItemIds.CopperNugget) && Casting.CanMelt(ItemIds.Sphalerite), "Brocken weiter schon");
    }

    /// <summary>
    /// Der Weg zum ersten Kupfer kommt ohne Metall aus: Für die erste Spitzhacke reichen lose Brocken vom Boden; mit ihr bricht jedes Kupfererz, und den
    /// Klumpen zerschlägt ein Holzklöpfel.
    /// </summary>
    [Test]
    public static void TheFirstCopperNeedsNoMetal()
    {
        var rng = new Random(3);
        var mallet = Recipes.All.Single(r => r.Output.Id == ItemIds.WoodMallet);
        Assert.True(mallet.Tool == ToolKind.None && mallet.Inputs.All(i => i is Recipes.AnyLog or ItemIds.Stick), "Klöpfel aus Stamm und Stock");
        ushort nugget = BlockDrops.Roll(BlockIds.LooseCopper, null, rng)[0].Id;
        int need = Casting.CastUnits(MoldShape.Pickaxe) / Casting.UnitsPerNugget;
        Assert.True(need <= ItemRegistry.MaxStack(nugget) && Casting.Mix([new ItemStack(nugget, need)]) is { Ok: true, Metal: Metal.Copper } first
                    && first.MeltTemperature < Heat.FuelTemperature(ItemIds.Charcoal), $"{need} lose Brocken über Holzkohle geben die erste Spitzhacke");
        foreach (var block in new[] { Ores.Block(0, OreGrade.Poor), Minerals.Block(OreVariant.Malachite, OreGrade.Poor), Ores.Block(1, OreGrade.Poor), Minerals.ZincOre, Minerals.BismuthOre })
        {
            var lump = BlockDrops.Roll(block, Pick(Metal.Copper), rng)[0];
            Assert.True(Struck(ItemIds.WoodMallet, lump) is { } chunk && Casting.CanMelt(chunk.Id), $"{BlockRegistry.Get(block).Name}: Kupferspitzhacke, Holzklöpfel, Tiegel");
        }
    }

    [Test]
    public static void NamesInfoAndPagesFollowTheOre()
    {
        foreach (var (block, chunk, count) in Blocks)
        {
            ushort lump = OreLumps.Of(block);
            string ore = BlockRegistry.Get(block).Name, name = Name(lump);
            foreach (string grade in new[] { "Arme", "Reiche", "Ergiebige" }) Assert.Equal(ore.StartsWith(grade), name.StartsWith(grade), $"{name}: Güte geschrieben wie bei {ore}");
            string metal = chunk switch
            {
                ItemIds.CopperNugget or ItemIds.MalachiteChunk => "Kupfer", ItemIds.Cassiterite => "Zinn", ItemIds.Sphalerite => "Zink", ItemIds.Bismuthinite => "Wismut",
                ItemIds.Chromite => "Chrom", ItemIds.Galena or ItemIds.Cerussite => "Blei",
                Core.Content.OreIds.SilverNugget => "Silber", Core.Content.OreIds.NickelNugget => "Nickel", _ => "Eisen",
            };
            // aus Pyrit wird kein Metall, dort steht der Schwefel
            string described = chunk == ItemIds.Pyrite ? $"{name} ({count / 4.0:0.#} Schwefel)"
                : chunk is Core.Content.OreIds.Ilmenite or Core.Content.OreIds.Rhodochrosite ? name : $"{name} ({count * 5} Einheiten {metal})"; // aus ihnen wird nichts gegossen
            Assert.Equal(described, ItemRegistry.Describe(new ItemStack(lump, 3)), "Kurzinfo");
            ushort page = OreLumps.InGrade(lump, OreGrade.Medium);
            Assert.True(Lexicon.ItemFor(lump) == page && ItemCatalog.Listed.Any(d => d.Id == page), $"{name}: die mittlere Güte steht für alle");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == lump) == (lump == page), $"{name}: steht nur einmal in der Liste");
            Assert.True(ItemCatalog.Source(page).Contains("Hammer") && ItemCatalog.Source(page).Contains(count.ToString()) && ItemCatalog.Source(chunk).Contains("Klumpen"), $"{name}: der Text nennt Hammer und Zahl");
        }
        Assert.True(Name(ItemIds.OreLump0) == "Armer Kupferkiesklumpen" && Name(ItemIds.OreLump0 + 5) == "Zinnsteinklumpen" && Name(ItemIds.OreLump0 + 15) == "Ergiebiger Malachitklumpen"
                    && Name(ItemIds.ZincLump) == "Zinkblendeklumpen" && Name(ItemIds.OreLump1) == "Armer Pyritklumpen" && Name(ItemIds.OreLump1 + 6) == "Reicher Bleiglanzklumpen"
                    && Name(ItemIds.OreLump1 + 9) == "Weißbleierzklumpen", "Namen");
        Assert.Equal("Kristallisiertes Eisenerz (reich, 50 Einheiten Eisen)", ItemRegistry.Describe(new ItemStack(CrystalOres.Of(2, OreGrade.Rich), 1)), "Kristallerz ebenso");
        Assert.Equal(17, ItemCatalog.Listed.Count(d => OreLumps.Is(d.Id)), "siebzehn Einträge");
        Assert.Equal(17, ItemCatalog.ProcessesUsing(ItemIds.WoodMallet).Count(r => OreLumps.Is(r.Input) && r.Station == ContainerKind.GroundStorage), "beim Hammer steht jede Sorte einmal");
    }

    /// <summary>Arm klein, ergiebig groß: als Körper, im Fach und auf dem Regal, dort immer im selben Maßstab.</summary>
    [Test]
    public static void BetterOreIsABiggerLumpEverywhere()
    {
        float Longest(MeshData m, int from = 0)
        {
            float most = 0;
            for (int axis = 0; axis < 3; axis++)
            {
                float low = float.MaxValue, high = float.MinValue;
                for (int i = from * 3 + axis; i < m.Positions.Count; i += 3) (low, high) = (MathF.Min(low, m.Positions[i]), MathF.Max(high, m.Positions[i]));
                most = MathF.Max(most, high - low);
            }
            return most;
        }
        int Filled(ushort id) => BodyIcons.Image(id).Where((_, i) => i % 4 == 3).Count(a => a > 127);
        float Shelved(ushort id)
        {
            var m = new MeshData();
            Models.EmitShelved(m, Shelves.Board, [new ItemStack(id, 1), .. Enumerable.Repeat(ItemStack.Empty, Shelves.ShelfPlaces - 1)], 1, 0);
            return Longest(m);
        }
        for (int sort = 0; sort < OreLumps.AllSorts; sort++)
        {
            ushort[] ids = [.. Grades.Select(g => OreLumps.Of(sort, g)).Distinct()]; // silberhaltiger Bleiglanz: nur arm und mittel
            for (int g = 1; g < ids.Length; g++)
            {
                Assert.True(Longest(Models.Item(ids[g])) > Longest(Models.Item(ids[g - 1])) * 1.2f, $"{Name(ids[g])}: größer in der Hand und am Boden");
                Assert.True(Filled(ids[g]) > Filled(ids[g - 1]) * 1.25f, $"{Name(ids[g])}: größer im Fach ({Filled(ids[g - 1])}, {Filled(ids[g])})");
                Assert.True(Shelved(ids[g]) > Shelved(ids[g - 1]) * 1.15f, $"{Name(ids[g])}: größer im Regal ({Shelved(ids[g - 1]) * 16:0.0}, {Shelved(ids[g]) * 16:0.0})");
            }
            Assert.True((ids.Length < 4 || Filled(ids[^1]) > 1500) && Filled(ids[0]) > 250, $"{Name(ids[^1])} füllt das Fach, der arme bleibt gut zu sehen");
        }
        Assert.True(OreLumps.All.All(BodyIcons.Is), "das Symbol ist der Körper");
        Assert.Equal(OreLumps.Count, OreLumps.All.Select(id => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BodyIcons.Image(id)))).Distinct().Count(), "lauter verschiedene Bilder");
    }

    /// <summary>Der Fertiger im denkenden Lager zerschlägt Klumpen von selbst, wenn ein Hammer da ist, und nimmt jede Sorte.</summary>
    [Test]
    public static void TheCrafterBreaksLumps()
    {
        CraftPlanner Stock(bool hammer, params (ushort Id, long Count)[] have) =>
            new([.. have.Select(h => new KeyValuePair<ushort, long>(h.Id, h.Count)), new(BlockIds.Planks, 9), new(ItemIds.Cordage, 9)], hammer ? new HashSet<ToolKind> { ToolKind.Hammer } : []);
        foreach (var block in new[] { Ores.Block(0, OreGrade.Rich), Minerals.Block(OreVariant.Malachite, OreGrade.Poor) })
        {
            ushort lump = OreLumps.Of(block), chunk = Ores.Chunk(block);
            Assert.True(Stock(true, (lump, 2)).Fits(chunk, Ores.Nuggets(block) * 2) && !Stock(true, (lump, 2)).Fits(chunk, Ores.Nuggets(block) * 2 + 1), $"{Name(lump)}: zwei Klumpen, zweimal so viele Brocken");
            Assert.True(!Stock(false, (lump, 2)).Fits(chunk, 1), $"{Name(lump)}: nicht ohne Hammer");
        }
    }
}
