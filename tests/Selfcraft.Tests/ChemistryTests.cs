using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Chemistry: Häute salzen und verderben, Borax und Alaun, Chemie im Kochtopf, robustes Leder und was man daraus näht.</summary>
public static class ChemistryTests
{
    private const int C = WorldConstants.WorldCenter;

    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    /// <summary>Ein 3×3-Raster mit <paramref name="stacks"/> der Reihe nach ab links oben.</summary>
    private static ItemStack[] Grid(params ItemStack[] stacks) => [.. stacks, .. Enumerable.Repeat(ItemStack.Empty, 9 - stacks.Length)];

    [Test]
    public static void EveryNewThingHasNameFormAndStack()
    {
        ushort[] items =
        [
            ChemistryItems.SturdyLeather, ChemistryItems.ChromeHide, ChemistryItems.SaltedHide, ChemistryItems.OiledHide, ChemistryItems.Pelt, ChemistryItems.SulfurPowder,
            ChemistryItems.CrushedChromite, ChemistryItems.Borax, ChemistryItems.BoraxPowder, ChemistryItems.Alum, ChemistryItems.CrushedAlum, ChemistryItems.SturdySaddlebags,
            ChemistryItems.BucketAcid, ChemistryItems.BucketChromium, ChemistryItems.BucketBorax, ChemistryItems.BucketAlum,
        ];
        foreach (ushort id in items)
        {
            Assert.True(ItemRegistry.Exists(id), $"{id} gibt es");
            Assert.True(Models.ItemForm(id) is { Count: > 0 }, $"{ItemRegistry.Get(id).Name}: ohne Form");
        }
        Assert.True(Models.ModernItem(ItemIds.SturdyOreBag).Count > 3, "die feste Erztasche hat eine Taschenform");
        Assert.Equal(1, ItemRegistry.MaxStack(ChemistryItems.BucketAcid), "Eimer stapeln sich nicht");
        Assert.Equal(1, ItemRegistry.MaxStack(ChemistryItems.SturdySaddlebags), "Satteltaschen auch nicht");
        for (int i = 0; i < ChemistryItems.FluidCount; i++)
        {
            ushort liquid = (ushort)(ChemistryItems.AcidLiquid + i), bucket = (ushort)(ChemistryItems.BucketAcid + i);
            var full = Barrels.Bucket(liquid, 7);
            Assert.True(full.Id == bucket && Barrels.LiquidIn(bucket) == liquid && Barrels.LitersIn(full) == 7, $"Eimer {Barrels.LiquidName(liquid)}");
        }
        foreach (ushort id in new[] { ChemistryBlocks.BoraxOre, ChemistryBlocks.AlumOre })
            Assert.True(BlockRegistry.Get(id) is { NeedsTool: true, Material: BlockMaterial.Stone } && BlockDrops.Roll(id, ItemRegistry.Tool(Metals.Tool(Metal.Bronze, MetalTool.Pickaxe)), new Random(1)).Count == 1, "Gestein gibt Brocken");
        Assert.True(BlockRegistry.IsLoose(ChemistryBlocks.LooseBorax) && BlockRegistry.Get(ChemistryBlocks.LooseAlum).Drop == ChemistryItems.Alum, "lose Brocken");
    }

    [Test]
    public static void HidesSpoilKeepSaltedAndDryToPelts()
    {
        Assert.Equal((120.0, 24.0, 1.0), Farming.Perish(ItemIds.Hide), "rohe Haut");
        Assert.Equal((2000.0, 592.0, 1.0), Farming.Perish(ChemistryItems.SaltedHide), "gesalzen");
        Assert.Equal((48.0, 0.0, 0.0), Farming.Perish(ChemistryItems.OiledHide), "gefettet");
        Assert.True(Farming.Spoiled(S(ItemIds.Hide, 4)) == S(ItemIds.Rot, 4), "rohe Haut verfault");
        Assert.True(Farming.Spoiled(S(ChemistryItems.OiledHide, 3)) == S(ChemistryItems.Pelt, 3), "gefettet wird Pelz");
        Assert.True(Farming.Perish(ChemistryItems.Pelt).FreshHours <= 0, "Pelz verdirbt nicht");
        Assert.True(Farming.FreshnessText(S(ChemistryItems.OiledHide, 1, 2880), 0) == "in 2 Tagen ein Pelz", "der Kurztext sagt, was daraus wird");
    }

    [Test]
    public static void GridRecipes()
    {
        Assert.Equal(ChemistryItems.SaltedHide, Recipes.Match(Grid(S(ItemIds.Salt), S(ItemIds.Hide)))!.Output.Id, "salzen");
        // ein Fett für bis zu vier Häute, so viele wie daliegen
        foreach (var (have, made) in new[] { (1, 1), (2, 2), (3, 3), (4, 4), (9, 4) })
        foreach (ushort hide in new[] { ItemIds.Hide, ChemistryItems.SaltedHide })
        {
            var recipe = Recipes.Match(Grid(S(ItemIds.RenderedFat), S(hide, have)), out _, out var take);
            Assert.True(recipe?.Output == S(ChemistryItems.OiledHide, made) && take[0] == 1 && take[1] == made, $"{have} Häute mit Fett: {recipe?.Output.Count}");
        }
        // Pelz taugt wie ein Rohfell, aber nicht zum Salzen oder Fetten
        var pelt = S(ChemistryItems.Pelt, 2);
        var quiver = Recipes.Match([S(ItemIds.Cordage), pelt, default, S(ItemIds.Stick), pelt, default, default, default, default]);
        Assert.Equal(ItemIds.Quiver, quiver?.Output.Id ?? 0, "Köcher aus Pelz");
        Assert.True(Recipes.Match(Grid(S(ItemIds.Salt), S(ChemistryItems.Pelt))) is null, "Pelz salzt man nicht");
        Assert.True(Recipes.Match(Grid(S(ItemIds.RenderedFat), S(ChemistryItems.Pelt))) is null, "und fettet ihn nicht");
        Assert.True(Recipes.Match(Grid(S(ItemIds.Tallow), S(ItemIds.Hide))) is null, "roher Talg fettet nicht");
        // Talg allein im Kochtopf wird ausgelassen (Vintage Story), mit Flachsfasern gibt er Kerzen
        var rendered = Cooking.Evaluate([S(ItemIds.Tallow, 3)]);
        Assert.True(rendered.Product == S(ItemIds.RenderedFat, 3), $"Talg auslassen: {rendered.Product}");
        Assert.True(Cooking.Evaluate([S(ItemIds.Tallow, 3), S(ItemIds.FlaxFibers, 3)]).Product.Id != ItemIds.RenderedFat, "mit Flachs keine Auslassung");
        Assert.Equal(ItemIds.DyeOf(Dye.White), Recipes.Match(Grid(S(ChemistryItems.BoraxPowder), S(ChemistryItems.BoraxPowder), S(ItemIds.ClayBall)))!.Output.Id, "weiße Farbe");
        // robustes Leder
        var leather = S(ChemistryItems.SturdyLeather, 5);
        foreach (ushort nails in Nails.All)
            Assert.Equal(ChemistryItems.SturdySaddlebags, Recipes.Match([leather, S(nails, 5), leather, leather, leather, leather, leather, S(nails, 5), leather])!.Output.Id, "feste Satteltaschen");
        Assert.Equal(1, Recipes.All.Count(r => r.Output.Id == ChemistryItems.SturdySaddlebags), "ein Rezept für alle Nägel");
        var backpack = Recipes.Match([leather, ItemStack.Empty, ItemStack.Empty, leather, leather, ItemStack.Empty, leather, leather, ItemStack.Empty]);
        Assert.Equal(ItemIds.SturdyBackpack, backpack?.Output.Id ?? 0, "fester Rucksack");
        var oreBag = Recipes.Match([ItemStack.Empty, S(ItemIds.Cordage), ItemStack.Empty, S(ItemIds.IronPlate), S(ItemIds.Linen, 2), S(ItemIds.IronPlate), leather, leather, leather]);
        Assert.Equal(ItemIds.SturdyOreBag, oreBag?.Output.Id ?? 0, "feste Erztasche");
    }

    [Test]
    public static void MillsAndBarrels()
    {
        ushort Ground(ContainerKind kind, ushort input) => Mechanics.Recipes.First(r => r.Machine == kind && r.Input == input).Output;
        Assert.Equal(ChemistryItems.SulfurPowder, Ground(ContainerKind.Mill, ItemIds.Sulfur), "Schwefel mahlen");
        Assert.Equal(ChemistryItems.BoraxPowder, Ground(ContainerKind.Mill, ChemistryItems.Borax), "Borax mahlen");
        Assert.Equal(ChemistryItems.BoraxPowder, Ground(ContainerKind.StampMill, ChemistryItems.Borax), "auch im Pochwerk");
        Assert.Equal(ChemistryItems.CrushedAlum, Ground(ContainerKind.StampMill, ChemistryItems.Alum), "Alaun zerstoßen");
        Assert.Equal(ChemistryItems.CrushedChromite, Ground(ContainerKind.StampMill, ItemIds.Chromite), "Chromit zerstoßen");
        var barrel = ChemistryItems.BarrelRecipes().ToList();
        Assert.True(barrel.Count == 6 && barrel.All(r => Barrels.All.Contains(r)), "im Fass");
        Assert.True(barrel.Count(r => r.Output == ItemIds.SoakedHide) == 3, "Häute weichen in Borax, gesalzene auch in Kalk");
    }

    [Test]
    public static void ThePotMakesAcidChromeAndSturdyLeather()
    {
        Cooking.PotResult Pot(params ItemStack[] inside) => Cooking.Evaluate(inside, Cooking.MaxServings);
        var acid = Pot(S(ItemIds.BucketWater, 1, 5), S(ItemIds.Saltpeter, 2), S(ChemistryItems.SulfurPowder, 4), S(ItemIds.Bucket));
        Assert.True(acid.Cooks && acid.Chemistry == ChemistryCook.Acid && acid.Product == Barrels.Bucket(ChemistryItems.AcidLiquid, 2), $"Säure: {acid.Problem}");
        Assert.True(!Pot(S(ItemIds.BucketWater, 1, 5), S(ItemIds.Saltpeter, 2), S(ChemistryItems.SulfurPowder, 4)).Cooks, "der Rest im Eimer braucht ein zweites Gefäß");
        Assert.True(Pot(S(ItemIds.BucketWater, 1, 2), S(ItemIds.Saltpeter, 2), S(ChemistryItems.SulfurPowder, 4)).Cooks, "genau leer: derselbe Eimer");
        Assert.True(!Pot(S(ItemIds.BucketWater, 1, 2), S(ItemIds.Saltpeter, 2), S(ChemistryItems.SulfurPowder, 3)).Cooks, "zu wenig Schwefel");
        var sulfate = Pot(S(ChemistryItems.BucketAcid, 1, 4), S(ChemistryItems.CrushedChromite, 4));
        Assert.True(sulfate.Cooks && sulfate.Product == Barrels.Bucket(ChemistryItems.ChromiumLiquid, 2), $"Sulfat: {sulfate.Problem}");
        var chrome = Pot(S(ChemistryItems.BucketChromium, 1, 3), S(ItemIds.ScrapedHide, 2));
        Assert.True(chrome.Cooks && chrome.Product == S(ChemistryItems.ChromeHide, 2), $"Chrombeize: {chrome.Problem}");
        var sturdy = Pot(S(ChemistryItems.ChromeHide, 3), S(ItemIds.Beeswax, 3));
        Assert.True(sturdy.Cooks && sturdy.Product == S(ChemistryItems.SturdyLeather, 3), $"robustes Leder: {sturdy.Problem}");
        Assert.True(!Pot(S(ChemistryItems.ChromeHide, 3), S(ItemIds.Beeswax, 2)).Cooks, "je Haut ein Wachs");
        Assert.True(!Pot(S(ItemIds.Bucket)).Cooks, "ein leerer Eimer allein kocht nichts");

        // was übrig bleibt
        ItemStack[] slots = [S(ItemIds.BucketWater, 1, 5), S(ItemIds.Saltpeter, 2), S(ChemistryItems.SulfurPowder, 4), S(ItemIds.Bucket)];
        ChemistryPot.Consume(slots, 0, 4, Pot(slots));
        Assert.True(slots[0] == Barrels.Bucket(BlockIds.Water, 3) && slots[1].IsEmpty && slots[2].IsEmpty && slots[3].IsEmpty, "3 l Wasser bleiben, der leere Eimer ist jetzt der mit Säure");
        ItemStack[] exact = [S(ChemistryItems.BucketAcid, 1, 2), S(ChemistryItems.CrushedChromite, 2), default, default];
        ChemistryPot.Consume(exact, 0, 4, Pot(exact));
        Assert.True(exact.All(s => s.IsEmpty), "der geleerte Eimer ist das Gefäß des Sulfats");
        ItemStack[] hides = [S(ChemistryItems.BucketChromium, 1, 3), S(ItemIds.ScrapedHide, 3), default, default];
        ChemistryPot.Consume(hides, 0, 4, Pot(hides));
        Assert.True(hides[0] == S(ItemIds.Bucket) && hides[1].IsEmpty, "der leere Eimer bleibt");
    }

    /// <summary>Zwei gleiche Eimer dürfen sich im Topf nicht stapeln, sonst verschwände beim Kochen einer.</summary>
    [Test]
    public static void BucketsNeverStackInThePot()
    {
        foreach (ushort liquid in new[] { ChemistryItems.AcidLiquid, ChemistryItems.ChromiumLiquid })
        {
            var fire = new BlockContainer(default, ContainerKind.Campfire);
            fire.Slots[ContainerRules.InputSlot] = S(ItemIds.CookingPot);
            var bucket = Barrels.Bucket(liquid, 4);
            Assert.True(fire.Insert(bucket).IsEmpty && fire.Insert(bucket).IsEmpty, "beide kommen hinein");
            Assert.Equal(2, fire.Slots.Count(s => s == bucket), $"{Barrels.LiquidName(liquid)}: je Feld ein Eimer");
        }
    }

    /// <summary>Gefettet wird die Haut in zwei Tagen zum Pelz: in der Truhe wie im Gepäck, auch wenn in dieser Welt nichts verdirbt (Vintage Story „Cure“).</summary>
    [Test]
    public static void OiledHidesCureByTheClock()
    {
        foreach (float speed in new[] { 0f, 1f })
        {
            using var game = new BagServerTests.Game(settings: new WorldSettings { FoodSpoilSpeed = speed });
            var server = game.Server;
            var chest = game.Feet.Offset(2, 0, -2);
            server.SetBlocks((chest, BlockIds.Chest));
            game.Wait(() => game.A.World.GetBlock(chest) == BlockIds.Chest, "Truhe");
            server.PutInContainerForTest(chest, 0, S(ChemistryItems.OiledHide, 3));
            game.Set(0, S(ChemistryItems.OiledHide, 2));
            game.Wait(() => server.ContainerSlotsForTest(chest)[0].Data != 0 && game.A.Inventory[0].Data != 0, $"Frist gesetzt (Verderben {speed})");
            server.PassDaysForTest(2.1);
            game.Wait(() => server.ContainerSlotsForTest(chest)[0] == S(ChemistryItems.Pelt, 3) && game.A.Inventory[0] == S(ChemistryItems.Pelt, 2),
                $"Pelz in Truhe und Gepäck (Verderben {speed})");
        }
    }

    /// <summary>Erz und lose Brocken stehen nach dem Speichern und Laden wieder da.</summary>
    [Test]
    public static void BoraxAndAlumSurviveReload()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos ore, loose;
            using (var g = new BagServerTests.Game(dir))
            {
                (ore, loose) = (g.Feet.Offset(2, 0, -2), g.Feet.Offset(3, 0, -2));
                g.Server.SetBlocks((ore, ChemistryBlocks.BoraxOre), (loose, ChemistryBlocks.LooseAlum));
                g.Wait(() => g.Block(ore) == ChemistryBlocks.BoraxOre && g.Block(loose) == ChemistryBlocks.LooseAlum, "gesetzt");
            }
            using (var g = new BagServerTests.Game(dir))
                g.Wait(() => g.Block(ore) == ChemistryBlocks.BoraxOre && g.Block(loose) == ChemistryBlocks.LooseAlum, "nach dem Laden noch da");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void ACampfireBoilsAcidIntoABucket()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var fire = game.Feet.Offset(2, 0, -2);
        server.SetBlocks((fire, BlockIds.Campfire));
        game.Wait(() => game.A.World.GetBlock(fire) == BlockIds.Campfire, "Feuerstelle");
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Firewood, 20));
        server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.CookingPot));
        ItemStack[] inside = [S(ItemIds.BucketWater, 1, 5), S(ItemIds.Saltpeter, 2), S(ChemistryItems.SulfurPowder, 4), S(ItemIds.Bucket)];
        for (int i = 0; i < inside.Length; i++) server.PutInContainerForTest(fire, Casting.ContentFirst + i, inside[i]);
        server.LightForTest(fire);
        Assert.Eventually(() => server.ContainerSlotsForTest(fire)[ContainerRules.OutputSlot] == Barrels.Bucket(ChemistryItems.AcidLiquid, 2), () =>
        {
            game.Pump();
            server.SetFireTemperatureForTest(fire, 300);
            server.SetProgressForTest(fire, 0.9999);
            Thread.Sleep(50);
        }, "2 l Schwefelsäure");
        var slots = server.ContainerSlotsForTest(fire);
        Assert.True(slots[ContainerRules.InputSlot].Id == ItemIds.CookingPot && slots[Casting.ContentFirst] == Barrels.Bucket(BlockIds.Water, 3)
                    && slots.Skip(Casting.ContentFirst + 1).Take(3).All(s => s.IsEmpty), "der Topf steht noch, drei Liter Wasser bleiben");
    }

    [Test]
    public static void SturdySaddlebagsCarryTwenty()
    {
        Assert.Equal(20, Tacks.Capacity(S(ChemistryItems.SturdySaddlebags)), "fest");
        Assert.Equal(16, Tacks.Capacity(S(Tacks.Saddlebags)), "einfach");
        Assert.True(Tacks.Fits(Mounts.BagsSlot, ChemistryItems.SturdySaddlebags) && Tacks.Is(ChemistryItems.SturdySaddlebags), "passen ans Tier");
        var slots = new ItemStack[Mounts.Slots];
        var window = new BlockContainer(default, ContainerKind.SaddleBags, slots);
        slots[Mounts.SaddleSlot] = S(Tacks.Saddle);
        slots[Mounts.BagsSlot] = S(Tacks.Saddlebags);
        Assert.True(!Tacks.Locked(window, Mounts.FirstLoad + 15) && Tacks.Locked(window, Mounts.FirstLoad + 16), "einfache: 16 Felder");
        slots[Mounts.BagsSlot] = S(ChemistryItems.SturdySaddlebags);
        Assert.True(!Tacks.Locked(window, Mounts.FirstLoad + 19), "feste: 20 Felder");

        using var game = new BagServerTests.Game();
        var server = game.Server;
        int deer = server.SpawnAnimalForTest(Selfcraft.Core.Entities.EntityKind.Deer, Selfcraft.Core.Entities.Livestock.Male, game.Feet.Offset(3, 0, 0).Center,
            breed: Selfcraft.Core.Entities.Breeds.RedDeer);
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Bags | Tack.SturdyBags);
        Assert.True(server.MountForTest(deer)!.Value.Tack == (Tack.Saddle | Tack.Bags | Tack.SturdyBags), "man sieht, welche Taschen es sind");
    }

    /// <summary>Borax liegt nur im Schichtgestein, Alaun nur in trockenem Land dicht unter dem Boden; sonst bleibt die Welt, wie sie war.</summary>
    [Test]
    public static void BoraxAndAlumReplaceOnlySedimentaryRock()
    {
        foreach (bool hot in new[] { false, true })
        {
            TerrainGenerator Gen(bool beds) => hot ? new(4711) { MeanTemperature = (_, _) => 26, ChemistryBeds = beds } : new(4711) { ChemistryBeds = beds };
            TerrainGenerator gen = Gen(true), plain = Gen(false);
            var beds = gen.ChemistryBedsNear(C, C, 1500).Where(b => b.Alum == hot).Take(10).ToList();
            Assert.True(beds.Count == 10, $"{(hot ? "Alaun" : "Borax")}lager: {beds.Count}");
            int ore = 0, loose = 0;
            foreach (var column in beds.Select(b => new BlockPos(b.X, 0, b.Z).Chunk))
                for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
                {
                    var pos = new ChunkPos(column.X, cy, column.Z);
                    Chunk with = gen.Generate(pos), without = plain.Generate(pos);
                    for (int y = 0; y < 32; y++)
                    for (int z = 0; z < 32; z++)
                    for (int x = 0; x < 32; x++)
                    {
                        ushort now = with.Get(x, y, z), before = without.Get(x, y, z);
                        if (now == before) continue;
                        if (now is ChemistryBlocks.BoraxOre or ChemistryBlocks.AlumOre)
                        {
                            ore++;
                            Assert.True(TerrainGenerator.HoldsChemistry(before) || before == MoreRocks.Shale, $"{BlockRegistry.Get(before).Name} wurde Erz"); // Schieferton: Linsen im Schiefer, die später kommen und das Lager stehen lassen
                            continue;
                        }
                        loose++;
                        Assert.True(ChemistryBlocks.IsLoose(now) && before is BlockIds.Air or BlockIds.TallGrass, $"{BlockRegistry.Get(before).Name} wurde {BlockRegistry.Get(now).Name}");
                    }
                }
            Console.WriteLine($"    {(hot ? "trocken" : "gemäßigt")}: {ore} Blöcke, {loose} lose Brocken in zehn Säulen, {gen.ChemistryBedsNear(C, C, 1500).Count(b => b.Alum == hot) / 9.0:0.0} Lager je km²");
            Assert.True(ore > 150 && loose > 0, $"{ore} Blöcke, {loose} lose Brocken");
        }
        Assert.True(!new TerrainGenerator(4711).ChemistryBedsNear(C, C, 1500).Any(b => b.Alum), "ohne Klima kein Alaun");
    }
}
