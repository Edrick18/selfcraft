using Selfcraft.Core.Entities;
using Help = Selfcraft.Core.Help.Lexicon;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Anzeige oben in der Mitte: womit man das Angeschaute abbaut und ab welcher Stufe, und ob das Bild daneben stimmt.</summary>
public static class BlockInfoTests
{
    private static ToolNeed Need(ushort block, ushort held = 0) => BlockInfo.NeedOf(BlockRegistry.Get(block), held == 0 ? null : ItemRegistry.Tool(held));
    private static ushort Pick(Metal m) => Metals.Tool(m, MetalTool.Pickaxe);

    [Test]
    public static void TheLineNamesTheToolAndItsTier()
    {
        void Same(ushort block, ushort held, string text, ushort tool, ToolFit fit)
        {
            var need = Need(block, held);
            Assert.Equal(text, need.Text, BlockRegistry.Get(block).Name);
            Assert.True(need.Tool == tool && need.Fit == fit, $"{BlockRegistry.Get(block).Name}: Bild {need.Tool}, {need.Fit}");
        }
        Same(BlockIds.Stone, 0, "Mindestens Kupferspitzhacke (Stufe 2)", Pick(Metal.Copper), ToolFit.Missing);
        Same(BlockIds.Stone, Pick(Metal.Copper), "Mindestens Kupferspitzhacke (Stufe 2)", Pick(Metal.Copper), ToolFit.Ready);
        Same(BlockIds.IronOre, Pick(Metal.Copper), "Mindestens Bronzespitzhacke (Stufe 3)", Pick(Metal.Bronze), ToolFit.Missing);
        Same(BlockIds.IronOre, Pick(Metal.Steel), "Mindestens Bronzespitzhacke (Stufe 3)", Pick(Metal.Bronze), ToolFit.Ready);
        Same(Glazing.GoldVein, Pick(Metal.Bronze), "Mindestens Eisenspitzhacke (Stufe 4)", Pick(Metal.Iron), ToolFit.Missing);
        Same(BlockIds.Log, 0, "Mindestens Steinbeil (Stufe 1)", ItemIds.StoneAxe, ToolFit.Missing);
        Same(BlockIds.Log, ItemIds.FlintAxe, "Mindestens Steinbeil (Stufe 1)", ItemIds.StoneAxe, ToolFit.Ready); // Feuerstein ist dieselbe Stufe
        Same(BlockIds.Dirt, 0, "Von Hand · schneller mit Schaufel", ItemIds.StoneShovel, ToolFit.Free);
        Same(BlockIds.LooseStones, 0, "Von Hand", 0, ToolFit.Free);
        Same(BlockRegistry.All.First(b => b is not null && b.Name == "Kupferner Fackelhalter mit Fackel")!.Id, 0, "Von Hand", 0, ToolFit.Free); // für Metall und Glas gibt es kein Werkzeug
        Same(BlockIds.TallGrass, 0, "Von Hand · Trockengras nur mit Messer", ItemIds.StoneKnife, ToolFit.Free);
        Same(BlockIds.Bedrock, Pick(Metal.Steel), "Nicht abbaubar", 0, ToolFit.Free);
        var carcass = BlockInfo.ButcherNeed(0);
        Assert.True(carcass is { Text: "Mindestens Steinmesser (Stufe 1)", Fit: ToolFit.Missing } && BlockInfo.ButcherNeed(ItemIds.FlintKnife).Fit == ToolFit.Ready, carcass.Text);
        Assert.Equal("Bronzespitzhacke", ItemRegistry.Get(Pick(Metal.Bronze)).Name, "Name");
        Assert.True(ItemRegistry.Describe(new ItemStack(Pick(Metal.Bronze), 1)).EndsWith("Stufe 3)"), "dieselbe Stufe steht beim Werkzeug");
    }

    /// <summary>Was die Zeile sagt, stimmt für jeden Block: Mit dem genannten Werkzeug gibt er etwas her, mit der Stufe darunter und mit der Hand nichts.</summary>
    [Test]
    public static void TheNamedToolIsReallyTheSimplestOne()
    {
        int needing = 0;
        foreach (var def in BlockRegistry.All)
        {
            if (def is null || def.Id == BlockIds.Air) continue;
            var need = BlockInfo.NeedOf(def, null);
            Assert.True(need.Text.Length > 0, $"{def.Name}: es steht immer etwas da");
            if (need.Fit == ToolFit.Free)
            {
                Assert.True(!def.Breakable || BlockDrops.CanHarvest(def, null), $"{def.Name}: geht nicht von Hand");
                Assert.True(!need.Text.Contains("mit Hand") && need.Text.Contains(" mit ") == (need.Tool != 0), $"{def.Name}: {need.Text}, Bild {need.Tool}");
                if (need.Text.Contains("schneller"))
                    Assert.True(BlockDrops.BreakSeconds(def, ItemRegistry.Tool(need.Tool)) < BlockDrops.BreakSeconds(def, null), $"{def.Name}: {need.Text}, stimmt aber nicht");
                continue;
            }
            needing++;
            var tool = ItemRegistry.Tool(need.Tool);
            Assert.True(tool is not null && BlockDrops.CanHarvest(def, tool) && !BlockDrops.CanHarvest(def, null), $"{def.Name}: {need.Text}");
            Assert.True(need.Text.Contains($"Stufe {tool!.Tier}") && need.Text.Contains(ItemRegistry.Get(need.Tool).Name), $"{def.Name}: {need.Text}, das Werkzeug hat Stufe {tool.Tier}");
            foreach (var other in ItemRegistry.All.Where(d => d.Tool is { } t && t.Kind == tool.Kind))
                Assert.Equal(other.Tool!.Tier >= tool.Tier, BlockInfo.NeedOf(def, other.Tool).Fit == ToolFit.Ready, $"{def.Name} mit {other.Name}");
        }
        Assert.True(needing > 150, $"{needing} Blöcke brauchen ein Werkzeug");
        // „nur mit Messer“ steht genau da, wo die Hand nichts bekommt und das Messer etwas
        var rng = new Random(5);
        foreach (var def in BlockRegistry.All.Where(b => b is not null && BlockDrops.OnlyCut(b.Id)))
        {
            Assert.True(Enumerable.Range(0, 40).All(_ => BlockDrops.Roll(def.Id, null, rng).Count == 0), $"{def.Name}: von Hand nichts");
            Assert.True(Enumerable.Range(0, 40).Any(_ => BlockDrops.Roll(def.Id, ItemRegistry.Tool(ItemIds.FlintKnife), rng).Any(d => d.Id == ItemIds.DryGrass)), $"{def.Name}: mit Messer Trockengras");
        }
    }

    /// <summary>Die Tabelle der Werkzeugstufen im Lexikon stimmt mit den Blöcken überein.</summary>
    [Test]
    public static void TheLexiconTableOfTiersIsTrue()
    {
        for (int tier = 1; tier <= 5; tier++)
        {
            string row = Help.ToolTiers[tier].Replace("Bleierze", "Bleiglanz, Weißbleierz");
            Assert.True(row.StartsWith($"{tier}|"), row);
            foreach (var def in BlockRegistry.All.Where(b => b is { NeedsTool: true, Breakable: true } && b.MinTier == tier && b.MinTier > 2))
                Assert.True(row.Split('|')[2].Split(", ").Any(name => def!.Name.Contains(name)), $"{def!.Name} (Stufe {tier}) fehlt: {row}");
        }
        Assert.True(BlockRegistry.All.Where(b => b is { NeedsTool: true, MinTier: >= 5 }).Select(b => b.Id).Where(id => Core.Content.GradedOres.BaseOf(id) == id).SequenceEqual([Minerals.ChromiteOre, Selfcraft.Core.Content.OreIds.IlmeniteOre]), "Stahl schaltet Chrom- und Ilmeniterz frei");
        Assert.Equal(1, BlockRegistry.Get(BlockIds.Log).MinTier, "Stamm");
        Assert.Equal(2, BlockRegistry.Get(BlockIds.Stone).MinTier, "Stein");
    }

    [Test]
    public static void ThingsOnTheGroundShowThemselves()
    {
        ItemStack bowl = new(ItemIds.Bowl, 1), jug = new(ItemIds.CookingPot, 1);
        Assert.True(BlockInfo.OnGround(null) is null && BlockInfo.OnGround([ItemStack.Empty]) is null, "nichts da");
        Assert.Equal((ItemRegistry.Get(bowl.Id).Name, bowl.Id, ""), BlockInfo.OnGround([bowl, ItemStack.Empty])!.Value, "ein Stück");
        Assert.Equal(("2 × " + ItemRegistry.Get(bowl.Id).Name, bowl.Id, ""), BlockInfo.OnGround([bowl, bowl])!.Value, "zwei gleiche");
        Assert.Equal(("Abgestelltes", bowl.Id, $"{ItemRegistry.Get(bowl.Id).Name}, {ItemRegistry.Get(jug.Id).Name}"), BlockInfo.OnGround([bowl, jug])!.Value, "Verschiedenes");
    }

    private const int N = BodyIcons.Size;

    private static string Picture(ushort id) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BodyIcons.Image(BodyIcons.Subject(id))));

    /// <summary>Alles, was man anschauen kann: Das Bild ist nicht leer und kein flaches Quadrat, und Brennendes sieht anders aus als Erloschenes.</summary>
    [Test]
    public static void EveryPictureShowsTheThing()
    {
        Parallel.ForEach(BlockRegistry.All.Where(b => b is not null).Select(b => BodyIcons.Subject(b!.Id)).Where(s => s != 0).Distinct(), new ParallelOptions { MaxDegreeOfParallelism = 4 }, s => BodyIcons.Image(s));
        foreach (var def in BlockRegistry.All)
        {
            if (def is null || def.Id == BlockIds.Air || def.Render is RenderKind.Liquid or RenderKind.Lava or RenderKind.Invisible) continue;
            ushort subject = BodyIcons.Subject(def.Id);
            var d = subject != 0 ? BodyIcons.Image(subject) : TextureAtlas.BuildTileRgba(ItemRegistry.Get(def.Id).Tile);
            int all = d.Length / 4, filled = Enumerable.Range(0, all).Count(i => d[i * 4 + 3] > 128);
            Assert.True(filled > all / 100, $"{def.Id} {def.Name}: das Bild ist fast leer ({filled} von {all} Bildpunkten)");
            Assert.True(filled < all, $"{def.Id} {def.Name}: nur eine flache Kachel");
        }
        foreach (var (off, on) in new (ushort, ushort)[]
                 {
                     (BlockIds.Campfire, BlockIds.CampfireLit), (BlockIds.Bloomery, BlockIds.BloomeryLit), (BlockIds.Smelter, BlockIds.SmelterLit), (BlockIds.Forge, BlockIds.ForgeLit),
                     (BlockIds.PitKiln, BlockIds.PitKilnLit), (BlockIds.ClayOven, BlockIds.ClayOvenLit), (BlockIds.Lever, BlockIds.LeverOn), (BlockIds.Irrigator, BlockIds.IrrigatorWet),
                 })
            Assert.True(Picture(off) != Picture(on), $"{BlockRegistry.Get(on).Name} sieht aus wie {BlockRegistry.Get(off).Name}");
        // Flammen sind hell und orange, nicht verkohlt
        var fire = BodyIcons.Image(BodyIcons.Subject((ushort)(BlockIds.Blaze + 3)));
        Assert.True(Enumerable.Range(0, N * N).Count(i => fire[i * 4 + 3] > 128 && fire[i * 4] > 200 && fire[i * 4 + 2] < 170) > N * N / 6, "Feuer leuchtet");
        Assert.Equal(BlockIds.Stone, BodyIcons.Subject(BlockRegistry.All.First(b => b is not null && Chiseled.Is(b.Id) && b.Id != BlockIds.Construct && Chiseled.MaterialOf(b.Id) == BlockIds.Stone)!.Id), "Gemeißeltes zeigt seinen Baustoff");
    }

    /// <summary>Halter mit und ohne Fackel, in jeder Richtung; der bemooste Findling ist oben grün, der kahle nicht.</summary>
    [Test]
    public static void StatesOfTheSameThingLookDifferent()
    {
        foreach (var group in BlockRegistry.All.Where(b => b is not null && TorchHolders.Is(b.Id)).GroupBy(b => b!.Name))
            Assert.Equal(1, group.Select(b => Picture(b!.Id)).Distinct().Count(), $"{group.Key}: in jeder Richtung dasselbe Bild");
        var holder = BlockRegistry.All.Where(b => b is not null && TorchHolders.Is(b.Id) && b.Name.StartsWith("Kupferner")).GroupBy(b => b!.Name).Select(g => Picture(g.First()!.Id)).ToArray();
        Assert.True(holder.Length == 3 && holder.Distinct().Count() == 3, "leer, brennend und erloschen: drei Bilder");
        double Green(ushort id)
        {
            var d = BodyIcons.Image(BodyIcons.Subject(id));
            return Enumerable.Range(0, N * N / 2).Count(i => d[i * 4 + 3] > 128 && d[i * 4 + 1] > d[i * 4] * 1.25 && d[i * 4 + 1] > d[i * 4 + 2] * 1.25) / (double)(N * N / 2);
        }
        foreach (var b in BlockRegistry.All.Where(b => b is not null && BlockIds.IsErratic(b.Id)))
            Assert.True(BlockIds.IsMossyErratic(b!.Id) ? Green(b.Id) > 0.08 : Green(b.Id) < 0.01, $"{b.Name}: {Green(b.Id):0.000} grün");
    }
}
