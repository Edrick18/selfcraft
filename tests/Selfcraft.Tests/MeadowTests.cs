using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Gruppe Wiese: Kräuter, ihre Bündel und Tees, Würzen, Butter, Pemmikan und der Waldboden.</summary>
public static class MeadowTests
{
    private const long Seed = 4711;

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack[] Grid(params ushort[] ids) => [.. Enumerable.Range(0, 9).Select(i => i < ids.Length ? S(ids[i]) : ItemStack.Empty)];

    // ---------------- Kräuter ----------------

    [Test]
    public static void HerbsArePickedPlantedAndPotted()
    {
        Assert.Equal(55000, (int)Herbs.All[0].Id, "erster Block der Gruppe");
        Assert.Equal(19, Herbs.Count, "achtzehn Kräuter und die Glockenblume");
        var looks = new HashSet<string>();
        foreach (var f in Herbs.All)
        {
            var def = BlockRegistry.Get(f.Id);
            Assert.True(def.Name == f.Name && def.Render == RenderKind.Plant && def.NeedsSupport && def.Material == BlockMaterial.Plant, $"{f.Name}: Pflanze");
            Assert.True(BlockDrops.Roll(f.Id, null, new Random(1)) is [{ Count: 1 } one] && one.Id == f.Id, $"{f.Name}: gibt sich selbst");
            Assert.True(Decor.Pottable(f.Id) && WildFlowers.Is(f.Id) && Bees.IsFlower(f.Id) == f.Bees, $"{f.Name}: Topf und Bienen");
            Assert.True(MeadowItems.InHerbBag(f.Id), $"{f.Name}: Kräutertasche");
            Assert.True(looks.Add(Convert.ToHexString(TextureAtlas.BuildTileRgba(def.TileSide))), $"{f.Name}: eigenes Bild");
        }
    }

    [Test]
    public static void EveryThingHasABody()
    {
        foreach (var d in ItemRegistry.All.Where(d => Meadow.Is(d.Id) || MeadowItems.Is(d.Id)))
        {
            if (Meadow.IsFloor(d.Id)) continue;
            if (Crowbars.Is(d.Id))
            {
                Assert.True(Models.Tool(d.Id) is { Count: > 6 }, $"{d.Name}: Form des Werkzeugs");
                continue;
            }
            var form = Models.ItemForm(d.Id) ?? Models.MeadowForm(d.Id);
            Assert.True(form is { Count: > 3 and < 260 }, $"{d.Name}: Körper, {form?.Count} Quader");
            var (x0, y0, z0, x1, y1, z1) = Models.Bounds(form!);
            float most = Meadow.IsBundle(d.Id) ? 1.4f : 1.05f; // in der Hand ein Strauß, unter der Decke kleiner
            Assert.True(x1 - x0 <= most && y1 - y0 <= most && z1 - z0 <= most, $"{d.Name}: passt in den Block");
            Assert.True(ItemCatalog.Source(d.Id).Length > 10, $"{d.Name}: Kurztext");
        }
    }

    [Test]
    public static void BundlesAreTiedAndCrumbled()
    {
        Assert.Equal(21, HerbBundles.Count, "Bündel");
        for (int i = 0; i < HerbBundles.Count; i++)
        {
            var b = HerbBundles.All[i];
            Assert.True(Recipes.Match(Grid(b.Herb, b.Herb, b.Herb, b.Herb, ItemIds.Cordage)) is { } tie && tie.Output.Id == HerbBundles.Fresh(i), $"{b.Name}: binden");
            Assert.True(Recipes.Match(Grid(HerbBundles.Dried(i))) is { } rub && rub.Output is var o && o.Id == MeadowItems.DriedFrom(b.Herb) && o.Count == HerbBundles.Portions, $"{b.Name}: zerreiben");
            Assert.True(Larder.DryJobs.Any(j => j.Raw == HerbBundles.Fresh(i) && j.Dried == HerbBundles.Dried(i)), $"{b.Name}: am Trockengestell");
        }
        Recipes.CheckDistinct();
    }

    [Test]
    public static void BundlesHangDryAndFall() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        rig.Clear();
        ushort fresh = HerbBundles.Fresh(1), dried = HerbBundles.Dried(1);
        BlockPos roof = rig.Feet.Offset(2, 2, 0), hang = rig.Feet.Offset(2, 1, 0), open = rig.Feet.Offset(0, 1, 2);
        rig.Server.SetBlocks((roof, BlockIds.Planks), (rig.Feet.Offset(3, 1, 0), BlockIds.Stone), (rig.Feet.Offset(0, 0, 2), BlockIds.Stone));
        rig.Until(() => rig.Anna.World.GetBlock(roof) == BlockIds.Planks, "Decke");
        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.SetSlotForTest("Anna", 0, S(fresh, 5));
        rig.Until(() => rig.Anna.Inventory[0].Id == fresh, "Bündel in der Hand");
        rig.Anna.SelectSlot(0);
        rig.Anna.RequestPlace(open);
        HealingHerbsTests.CaughtUp(rig.Anna);
        Assert.Equal(BlockIds.Air, rig.Server.BlockForTest(open), "ohne Decke hält es nicht");
        rig.Anna.RequestPlace(hang);
        rig.Until(() => rig.Anna.World.GetBlock(hang) == fresh, "hängt unter dem Brett");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(hang) is > 10 and < 200, $"trocknet noch {rig.Server.BlockTimerHoursLeftForTest(hang)} Stunden");
        rig.Server.SetBlockTimerForTest(hang, 0);
        rig.Until(() => rig.Anna.World.GetBlock(hang) == dried, "getrocknet");
        rig.Anna.RequestBreak(roof);
        rig.Until(() => rig.Anna.World.GetBlock(hang) == BlockIds.Air, "ohne Decke fällt es");
    });

    // ---------------- Kochen ----------------

    private static Cooking.PotResult Pot(params ItemStack[] slots) => Cooking.Evaluate([.. slots, .. Enumerable.Repeat(ItemStack.Empty, 4 - slots.Length)]);

    [Test]
    public static void SeasoningMakesAStewRicher()
    {
        var plain = Pot(S(ItemIds.RawMeat), S(ItemIds.RawMeat), S(ItemIds.Carrot));
        var spiced = Pot(S(ItemIds.RawMeat), S(ItemIds.RawMeat), S(ItemIds.Carrot), S(Herbs.Thyme));
        Assert.True(plain.Cooks && spiced.Cooks && plain.Meal == spiced.Meal, "Würze ändert das Gericht nicht");
        float Of(Cooking.PotResult r) => Cooking.NourishmentOf(Cooking.Serve(Cooking.PackPot(r.Meal!.Value, 1, 0, r.Mix)).Bowl).Satiety;
        Assert.True(System.Math.Abs(Of(spiced) / Of(plain) - 1 - MeadowItems.SeasonBonus) < 0.02, $"um {MeadowItems.SeasonBonus:P0} nahrhafter ({Of(plain)} → {Of(spiced)})");
        Assert.True(!Pot(S(ItemIds.RawMeat), S(ItemIds.RawMeat), S(Herbs.Thyme), S(Herbs.Basil)).Cooks, "nur ein Feld Kräuter");
        Assert.True(!Pot(S(Herbs.Basil)).Cooks, "Kräuter allein sind kein Gericht");
    }

    [Test]
    public static void FoxglovePoisonsTheMeal()
    {
        var r = Pot(S(ItemIds.RawMeat), S(ItemIds.RawMeat), S(Herbs.Foxglove));
        Assert.True(r.Cooks, "er lässt sich mitkochen");
        var bowl = Cooking.Serve(Cooking.PackPot(r.Meal!.Value, 1, 0, r.Mix)).Bowl;
        Assert.True(Cooking.HasFoxglove(bowl) && Cooking.Effect(bowl, ShroomLore.None).Harm >= MeadowItems.FoxgloveHarm, "und kostet Leben");
        Assert.True(!Pot(S(ItemIds.BucketWater), S(Herbs.Foxglove, 2)).Cooks && !Pot(S(ItemIds.BucketWater), S(Herbs.Mint, 2), S(Herbs.Foxglove, 2)).Cooks, "in den Tee gehört er nicht");
    }

    [Test]
    public static void EveryTeaHasItsCup()
    {
        foreach (var (herb, cup) in ((ushort, ushort)[])[(Herbs.Chamomile, MeadowItems.ChamomileTea), (MeadowItems.DriedMint, MeadowItems.MintTea), (Herbs.Horehound, MeadowItems.CoughTea),
                     (MeadowItems.WoundHerbs, ItemIds.HerbTea), (ItemIds.HerbYarrow, ItemIds.HerbTea)])
        {
            var r = Pot(S(ItemIds.BucketWater), S(herb, 2));
            Assert.True(r.Cooks && r.Meal == MealKind.HerbTea, $"{ItemRegistry.Get(herb).Name}: gibt Tee");
            Assert.Equal(cup, Cooking.Serve(Cooking.PackPot(r.Meal!.Value, 1, 0, r.Mix)).Bowl.Id, $"{ItemRegistry.Get(herb).Name}: im Becher");
        }
        var mixed = Pot(Barrels.Bucket(ItemIds.WaterLiquid, 5), S(Herbs.Chamomile, 2), S(Herbs.Mint, 2));
        Assert.True(mixed.Cooks && Cooking.TeaIn(Cooking.PackPot(mixed.Meal!.Value, 1, 0, mixed.Mix)) == TeaKind.Healing, "gemischt: Heilkräutertee");
        foreach (ushort cup in (ushort[])[MeadowItems.ChamomileTea, MeadowItems.MintTea, MeadowItems.CoughTea])
            Assert.True(ItemRegistry.Get(cup) is { Heal.Leftover: ItemIds.Cup, MaxStack: 8 }, "der Becher bleibt übrig");
    }

    [Test]
    public static void ButterAndPemmican()
    {
        Assert.Equal(MeadowItems.SaltButter, Recipes.Match(Grid(MeadowItems.Butter, ItemIds.Salt))?.Output.Id ?? 0, "salzen");
        Assert.Equal(MeadowItems.HerbButter, Recipes.Match(Grid(MeadowItems.Butter, Herbs.Basil))?.Output.Id ?? 0, "Kräuterbutter");
        Assert.True(Farming.ShelfLifeDays(MeadowItems.SaltButter) > 1.9 * Farming.ShelfLifeDays(MeadowItems.Butter), "gesalzen hält sie doppelt so lang");
        ushort berry = BerryItems.Berries[0];
        ItemStack[] Bar(ushort meat, int corner) =>
            [S(berry, corner), S(berry), S(meat), S(berry), S(ItemIds.RenderedFat), S(berry), S(meat), S(berry), S(berry, corner)];
        Assert.Equal(MeadowItems.RawPemmican, Recipes.Match(Bar(ItemIds.CookedMeat, 2))?.Output.Id ?? 0, "Pemmikan aus Gebratenem");
        Assert.Equal(MeadowItems.RawSaltPemmican, Recipes.Match(Bar(ItemIds.CuredMeat, 2))?.Output.Id ?? 0, "aus Gepökeltem");
        Assert.True(Recipes.Match(Bar(ItemIds.RawMeat, 2)) is null, "nicht aus rohem Fleisch");
        Assert.True(ItemRegistry.Get(MeadowItems.RawPemmican).Food!.Satiety == 1000 && ItemRegistry.Get(MeadowItems.Pemmican).Food!.Satiety == 800, "Sättigung nach Vintage Story");
        Assert.True(Larder.DryJobs.Any(j => j.Raw == MeadowItems.RawPemmican && j.Dried == MeadowItems.Pemmican && j.Hours == 48), "zwei Tage am Gestell");
        Assert.True(ItemRegistry.Get(MeadowItems.Pemmican).MaxStack == 64 && ItemRegistry.Get(MeadowItems.Butter).MaxStack == 32, "Stapel nach Vintage Story");
    }

    // ---------------- Welt ----------------

    private static TerrainGenerator World(double temp) => new(Seed) { MeanTemperature = (_, _) => temp };

    [Test]
    public static void EveryHerbFindsAClimate()
    {
        var found = new HashSet<ushort>();
        for (double t = -10; t <= 30; t += 1)
            for (double rain = 0; rain <= 1; rain += 0.1)
                for (double wood = 0; wood <= 1; wood += 0.2)
                    foreach (int high in new[] { 5, 90 })
                        for (double pick = 0.02; pick < 1; pick += 0.04)
                            if (TerrainGenerator.HerbFor(t, rain, wood, high, pick) is { } f) found.Add(f.Id);
        foreach (var f in Herbs.All) Assert.True(found.Contains(f.Id), $"{f.Name}: wächst irgendwo");
    }

    [Test]
    public static void HerbsStandInPatchesOnGrass()
    {
        var gen = World(11);
        int herbs = 0, land = 0;
        for (int z = 0; z < 600; z += 1)
            for (int x = 0; x < 600; x += 2)
            {
                land++;
                if (gen.HerbAt(x, z, 130) != BlockIds.Air) herbs++;
            }
        Assert.True(herbs > land / 2000 && herbs < land / 40, $"{herbs} Kräuter auf {land} Säulen");
        Assert.Equal(gen.HerbAt(33, 71, 130), World(11).HerbAt(33, 71, 130), "immer dieselbe Welt");
        Assert.Equal(BlockIds.Air, new TerrainGenerator(Seed).HerbAt(33, 71, 130), "ohne Klima keine");
    }

    [Test]
    public static void ForestFloorLiesUnderTreesAndFadesToGrass()
    {
        var gen = World(9);
        int leaves = 0, needles = 0, bare = 0, meadow = 0;
        double sparse = 0, thick = 0;
        for (int z = 0; z < 2400; z += 7)
            for (int x = 0; x < 2400; x += 7)
            {
                double litter = gen.ForestFloor(x, z);
                ushort id = gen.ForestFloorAt(x, z, 130);
                if (id == BlockIds.Air) { bare++; continue; }
                Assert.True(Meadow.IsFloor(id), "nur Waldboden");
                if (litter <= 0) meadow++;
                if (Meadow.IsNeedleFloor(id)) needles++; else leaves++;
                int density = (id - BlockIds.ForestFloor0) % Meadow.FloorDensities;
                if (density == 0) sparse = System.Math.Max(sparse, litter);
                if (density == 3) thick = System.Math.Max(thick, litter);
            }
        Assert.True(leaves > 500 && needles > 100 && bare > 2000, $"Laub {leaves}, Nadeln {needles}, Gras {bare}");
        Assert.Equal(0, meadow, "auf der Wiese liegt keiner");
        Assert.True(thick > sparse, $"dichter, wo mehr Streu fällt ({sparse:0.00} / {thick:0.00})");
    }

    [Test]
    public static void ForestFloorIsPoorGroundLikeGrass()
    {
        for (int k = 0; k < 2 * Meadow.FloorDensities; k++)
        {
            ushort id = (ushort)(BlockIds.ForestFloor0 + k);
            Assert.True(BlockDrops.Roll(id, null, new Random(1)) is [{ Count: 1 } one] && one.Id == Soil.Dirt(Meadow.FloorTier), "gibt karge Erde");
            Assert.True(Soil.CanPlant(id) && Soil.CanTill(id) && Mushrooms.Feeds(id), "trägt Pflanzen, lässt sich hacken, nährt Pilze");
            Assert.True(BlockIds.IsTurf(id) && BlockIds.IsSward(id) && BlockIds.IsLandCover(id) && !Soil.IsGrass(id), "bewachsen, aber kein Gras");
        }
        Assert.True(!ItemCatalog.Listed.Any(d => Meadow.IsFloor(d.Id)), "nicht im Nachschlagewerk als Gegenstand");
    }

    // ---------------- Brechstange ----------------

    [Test]
    public static void CrowbarsPryButDoNotFell()
    {
        foreach (var m in Crowbars.Metals_)
        {
            ushort id = Crowbars.Of(m);
            var bar = ItemRegistry.Tool(id)!;
            Assert.True(Forging.All.Any(r => r.Output.Id == id), $"{m}: am Amboss zu schmieden");
            Assert.True(Models.Tool(id) is { Count: > 6 }, $"{m}: Körper");
            Assert.Equal(1, ItemRegistry.MaxStack(id), "einzeln");
            var planks = BlockRegistry.Get(BlockIds.Planks);
            ushort axe = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Axe } t && t.Tier == bar.Tier && System.Math.Abs(t.Speed * Crowbars.AgainstAxe - bar.Speed) < 0.01).Id;
            Assert.True(BlockDrops.BreakSeconds(planks, bar) < BlockDrops.BreakSeconds(planks, ItemRegistry.Tool(axe)), $"{m}: hebelt Bretter schneller los als das Beil");
            Assert.True(BlockDrops.BreakSeconds(BlockRegistry.Get(BlockIds.Log), bar) > BlockDrops.BreakSeconds(BlockRegistry.Get(BlockIds.Log), ItemRegistry.Tool(axe)), $"{m}: fällt keine Stämme");
        }
    }

    [Test]
    public static void CrowbarSavesBoardsFromRottenWoodButNoMetal()
    {
        int saved = 0;
        foreach (var d in BlockRegistry.All.Where(d => Clutter.IsBrittle(d.Id) || Wrecks.EntryOf(d.Id) is not null))
        {
            var got = Crowbars.Salvage(d.Id, new Random(3));
            Assert.True(got.All(s => s.Id == ItemIds.OldBoard0 && s.Count is >= 1 and <= 4), $"{d.Name}: nur alte Bretter");
            saved += got.Count;
        }
        Assert.True(saved > 10, $"{saved} Sorten geben Bretter");
        Assert.True(Crowbars.Salvage(BlockIds.Stone, new Random(3)).Count == 0, "Stein nicht");
    }

    [Test]
    public static void CrowbarTakesTheLastBeamFirst() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        rig.Clear();
        ushort beam = TimberworkPack.BeamId(0, TimberworkPack.Post), bar = Crowbars.Of(Metal.Iron);
        BlockPos post = rig.Feet.Offset(2, 1, 0), first = post.Offset(0, 1, 0), second = post.Offset(0, 0, 1);
        rig.Server.SetBlocks((rig.Feet.Offset(2, 0, 0), BlockIds.Stone), (post, BlockIds.Stone));
        rig.Until(() => rig.Anna.World.GetBlock(post) == BlockIds.Stone, "Pfeiler");
        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.SetSlotForTest("Anna", 0, S(TimberworkPack.ItemOf(beam), 2));
        rig.Until(() => !rig.Anna.Inventory[0].IsEmpty, "Balken in der Hand");
        rig.Anna.SelectSlot(0);
        rig.Anna.RequestPlace(second);
        rig.Until(() => TimberworkPack.IsBeam(rig.Anna.World.GetBlock(second)), "erster Balken");
        rig.Anna.RequestPlace(first);
        rig.Until(() => TimberworkPack.IsBeam(rig.Anna.World.GetBlock(first)), "zweiter Balken");
        rig.Server.SetSlotForTest("Anna", 1, S(bar));
        rig.Until(() => rig.Anna.Inventory[1].Id == bar, "Brechstange");
        rig.Anna.SelectSlot(1);
        rig.Anna.UseBlock(post);
        rig.Until(() => rig.Anna.World.GetBlock(first) == BlockIds.Air, "der zuletzt gesetzte zuerst");
        Assert.True(TimberworkPack.IsBeam(rig.Server.BlockForTest(second)), "der andere bleibt");
        rig.Until(() => rig.Anna.Inventory.CountOf(TimberworkPack.ItemOf(beam)) == 1, "heil im Gepäck");
        rig.Anna.UseBlock(post);
        rig.Until(() => rig.Anna.World.GetBlock(second) == BlockIds.Air, "dann der andere");
        rig.Until(() => rig.Anna.Inventory.CountOf(TimberworkPack.ItemOf(beam)) == 2 && rig.Anna.Inventory[1].Data > 0, "beide heil, die Stange nutzt sich ab");
    });

    [Test]
    public static void CrowbarStillKnowsTheLastBeamAfterARestart() => SmokeTests.In(dir =>
    {
        // Oben sucht die Brechstange zuerst: Dort steht darum der ältere Balken
        ushort beam = TimberworkPack.BeamId(0, TimberworkPack.Post), bar = Crowbars.Of(Metal.Iron);
        BlockPos post, first, second;
        using (var rig = new SmokeTests.Rig(dir))
        {
            rig.Clear();
            post = rig.Feet.Offset(2, 1, 0);
            (first, second) = (post.Offset(0, 1, 0), post.Offset(0, 0, 1));
            rig.Server.SetBlocks((rig.Feet.Offset(2, 0, 0), BlockIds.Stone), (post, BlockIds.Stone));
            rig.Until(() => rig.Anna.World.GetBlock(post) == BlockIds.Stone, "Pfeiler");
            rig.Server.ClearInventoryForTest("Anna");
            rig.Server.SetSlotForTest("Anna", 0, S(TimberworkPack.ItemOf(beam), 2));
            rig.Until(() => !rig.Anna.Inventory[0].IsEmpty, "Balken in der Hand");
            rig.Anna.SelectSlot(0);
            foreach (var at in (BlockPos[])[first, second])
            {
                rig.Anna.RequestPlace(at);
                rig.Until(() => TimberworkPack.IsBeam(rig.Anna.World.GetBlock(at)), "Balken steht");
            }
        }
        using (var rig = new SmokeTests.Rig(dir))
        {
            rig.Until(() => TimberworkPack.IsBeam(rig.Anna.World.GetBlock(first)) && TimberworkPack.IsBeam(rig.Anna.World.GetBlock(second)), "beide stehen noch");
            rig.Server.ClearInventoryForTest("Anna");
            rig.Server.SetSlotForTest("Anna", 1, S(bar));
            rig.Until(() => rig.Anna.Inventory[1].Id == bar, "Brechstange");
            rig.Anna.SelectSlot(1);
            rig.Anna.UseBlock(post);
            rig.Until(() => rig.Anna.World.GetBlock(second) == BlockIds.Air, "der zuletzt gesetzte zuerst, auch nach dem Neustart");
            Assert.True(TimberworkPack.IsBeam(rig.Server.BlockForTest(first)), "der ältere bleibt");
        }
    });

    // ---------------- Butterfass ----------------

    [Test]
    public static void ChurnTurnsMilkIntoButter() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        rig.Clear();
        var at = rig.Feet.Offset(2, 0, 0);
        rig.Server.SetBlocks((at, BlockIds.Churn));
        rig.Until(() => rig.Anna.World.GetBlock(at) == BlockIds.Churn, "Butterfass");
        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.SetSlotForTest("Anna", 0, Barrels.Bucket(ItemIds.MilkLiquid, 10));
        rig.Until(() => rig.Anna.Inventory[0].Id == ItemIds.BucketMilk, "Milch in der Hand");
        rig.Anna.SelectSlot(0);
        rig.Anna.UseBlock(at);
        rig.Until(() => rig.Anna.Inventory[0].Id == ItemIds.Bucket && Churning.View(rig.Anna.Displays.GetValueOrDefault(at)).Liters == 10, "eingegossen");
        rig.Server.ClearInventoryForTest("Anna");
        rig.Until(() => rig.Anna.Inventory[0].IsEmpty, "leere Hand");
        rig.Anna.Grind(at);
        rig.Until(() => Churning.View(rig.Anna.Displays.GetValueOrDefault(at)) is { Moving: true, Percent: > 0 }, "gestampft wird mit gehaltener Taste");
        var got = rig.Server.StampChurnForTest(at, Churning.SecondsFor(10, false));
        Assert.True(got[Churning.MilkSlot].IsEmpty && got[Churning.ButterSlot] == S(MeadowItems.Butter, 4), $"10 l geben 4 Butter ({got[Churning.ButterSlot]})");
        rig.Anna.UseBlock(at);
        rig.Until(() => rig.Anna.Inventory.CountOf(MeadowItems.Butter) == 4, "die leere Hand nimmt sie heraus");

        rig.Server.SetChurnForTest(at, 10, stoodHours: 13);
        got = rig.Server.StampChurnForTest(at, Churning.SecondsFor(10, true));
        Assert.Equal(5, got[Churning.ButterSlot].Count, "mit Rahm mehr und schneller");
        rig.Server.SetChurnForTest(at, 4);
        got = rig.Server.StampChurnForTest(at, 100);
        Assert.True(got[Churning.MilkSlot].Count == 4 && got[Churning.ButterSlot].IsEmpty, "zu wenig Milch gibt keine");
    });

    [Test]
    public static void ChurnRecipeAndLooks()
    {
        var r = Recipes.All.First(r => r.Output.Id == BlockIds.Churn);
        Assert.True(r.Inputs.Contains(BlockIds.Barrel) && r.Inputs.Contains(ItemIds.Leather) && r.Inputs.Contains(ItemIds.Resin), "aus Fass, Leder und Harz");
        foreach (var v in new[] { new ChurnView(10, 32, true, true, 99), new ChurnView(5, 0, false, false, 0) }) Assert.Equal(v, ChurnView.Unpack(v.Pack()), "Anzeige");
        Assert.Equal("10 l Milch mit Rahm · 40 % gestampft\n4 Butter", Churning.Line(new(10, 4, true, true, 40)), "Zeile");
        Assert.Equal("Leer", HandFed.ContentText(BlockIds.Churn, null) ?? "", "leer");
        Assert.True(Models.ChurnPlunger().Count >= 3 && Models.ChurnButter(4) is { Count: > 4 } && Models.ChurnButter(0) is null, "Stößel und Butter");
        Assert.True(Blazes.Burnable(BlockIds.Churn), "ein Holzgefäß brennt");
    }
}
