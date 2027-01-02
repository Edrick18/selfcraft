using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Stage = Selfcraft.Core.Content.Silkworms.Stage;

namespace Selfcraft.Tests;

/// <summary>Paket Dyeing: Maulbeerbaum, Raupengestell, Haspel, Weben, Seidenkleider, Vorhänge, Kissen und der Fallschirm.</summary>
public static class SilkTests
{
    private static TrayView Tray(LampTests.Rig rig, BlockPos at) => DyeWorks.Tray(rig.Client.Displays.GetValueOrDefault(at));

    [Test]
    public static void MulberryIsAFruitTree()
    {
        Assert.True(FruitTrees.All.Any(v => v.Kind == FruitKind.Mulberry), "steht unter den Obstbäumen");
        foreach (var form in Enum.GetValues<FruitForm>())
        {
            ushort id = FruitTrees.Block(FruitKind.Mulberry, form);
            if (!BlockRegistry.Exists(id)) continue;
            Assert.True(DyeingIds.IsMulberry(id) && FruitTrees.KindOf(id) == FruitKind.Mulberry && FruitTrees.FormOf(id) == form, $"{form}: Kennung hin und zurück");
        }
        Assert.Equal(DyeingIds.MulberryFruit, OrchardItems.Fruit(FruitKind.Mulberry), "Frucht");
        Assert.Equal(DyeingIds.MulberryCutting, OrchardItems.Cutting(FruitKind.Mulberry), "Steckling");
    }

    [Test]
    public static void WormsEatSpinAndLeaveMoreEggs()
    {
        using var rig = DyeingTests.OnFloor();
        var at = rig.At(1, 0, 0);
        rig.Server.AirTemperatureForTest = 20;
        rig.Build([(at, DyeingIds.Tray)]);
        rig.UseDye(at, DyeingTests.S(DyeingIds.SilkEggs, 2));
        rig.Sees(() => Tray(rig, at) is { Stage: Stage.Eggs, Clutches: 2 }, "Eier liegen");
        rig.Server.AdvanceDyeingForTest(at, 0, Silkworms.Hours(Stage.Eggs) + 30);
        rig.Sees(() => Tray(rig, at) is { Stage: Stage.Worm1, Hungry: true }, "geschlüpft, ohne Laub warten sie");
        for (int i = 0; i < 1 + 2 * Silkworms.LeavesInAll / 16; i++)
        {
            int had = Tray(rig, at).Leaves;
            rig.UseDye(at, DyeingTests.S(DyeingIds.MulberryLeaves, 16));
            rig.Sees(() => Tray(rig, at).Leaves > had, "Laub gestreut");
            rig.Server.AdvanceDyeingForTest(at, 0, 40);
        }
        rig.Server.AdvanceDyeingForTest(at, 0, 80);
        rig.Sees(() => Tray(rig, at).Stage is Stage.Spinning or Stage.Cocoons, $"eingesponnen: {Tray(rig, at)}");
        rig.Server.AirTemperatureForTest = 4;
        rig.Server.DyeingForTest(at, c => (c.Setting, c.Progress) = ((int)Stage.Spinning, 0.5));
        rig.Server.DyeingForTest(at, c => c.Slots[Silkworms.WormSlot] = DyeingTests.S(DyeingIds.SilkEggs, 2));
        rig.Server.AdvanceDyeingForTest(at, 0, 48);
        rig.Sees(() => Tray(rig, at) is { Stage: Stage.Spinning, Cold: true }, "in der Kälte ruhen sie");
        rig.Server.AirTemperatureForTest = 20;
        rig.Server.AdvanceDyeingForTest(at, 0, 20);
        rig.Sees(() => Tray(rig, at) is { Stage: Stage.Cocoons, Cocoons: 2 * Silkworms.PerClutch }, "sechzehn Kokons");
        rig.Server.AdvanceDyeingForTest(at, 0, Silkworms.Hours(Stage.Cocoons) + 1);
        rig.Sees(() => Tray(rig, at) is { Stage: Stage.Eggs, Clutches: 3 }, "Falter legten drei Gelege");
    }

    [Test]
    public static void CocoonsAreTakenAndReeledInHotWater()
    {
        using var rig = DyeingTests.OnFloor();
        BlockPos kettle = rig.At(2, 1, 0), reel = rig.At(1, 1, 0);
        rig.Build([(rig.At(2, 0, 0), BlockIds.Campfire), (rig.At(1, 0, 0), BlockIds.Stone), (kettle, DyeingIds.Kettle)]);
        rig.Hold(DyeingTests.S(DyeingIds.Reel));
        rig.Client.RequestPlace(reel);
        rig.Sees(() => DyeingIds.IsReel(rig.Block(reel)), "Haspel steht");
        Assert.Equal(reel.Offset(1, 0, 0), reel.Offset(Facings.Dir(DyeingIds.Facing(rig.Block(reel))).X, 0, Facings.Dir(DyeingIds.Facing(rig.Block(reel))).Z), "sie dreht sich zum Kessel");
        ReelView View() => DyeWorks.Reel(rig.Client.Displays.GetValueOrDefault(reel));
        rig.Sees(() => View().Stop == ReelStop.NoWater, "ohne Wasser");
        rig.Server.DyeingForTest(kettle, c => c.Setting = new KettleState { Brew = KettleBrew.Water, Liters = 10 }.Pack());
        rig.Sees(() => View().Stop == ReelStop.NoCocoons, "ohne Kokons");
        rig.UseDye(kettle, DyeingTests.S(DyeingIds.Cocoon, 6));
        rig.Sees(() => View().Stop == ReelStop.Cold, "kaltes Wasser");
        rig.Hold(ItemStack.Empty);
        rig.Server.DyeingForTest(kettle, c => c.Temperature = 95);
        rig.Sees(() => View().Stop == ReelStop.None, "bereit");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        rig.Sees(() =>
        {
            if (clock.ElapsedMilliseconds > 200)
            {
                clock.Restart();
                rig.Client.Grind(reel);
                rig.Server.DyeingForTest(kettle, c => c.Temperature = 95);
            }
            return View().Silk is { Id: DyeingIds.RawSilk, Count: >= 1 };
        }, "ein Strang Rohseide");
        rig.Sees(() => DyeWorks.Kettle(rig.Client.Displays.GetValueOrDefault(kettle)).Matter.Count <= 6 - Silkworms.PerSkein, "die Kokons werden weniger");
        rig.TakesOut(reel, s => s.Id == DyeingIds.RawSilk, "Rohseide abgenommen");
    }

    [Test]
    public static void SilkIsSpunAndWovenOnTheWoolMachines()
    {
        foreach (var part in new[] { WoolPart.Wheel, WoolPart.SpinFrame })
            Assert.True(WoolWorks.Takes(part, DyeingIds.RawSilk), $"{part} zwirnt Rohseide");
        foreach (var part in new[] { WoolPart.WeightLoom, WoolPart.TreadleLoom, WoolPart.PowerLoom })
            Assert.True(WoolWorks.Takes(part, DyeingIds.SilkThread), $"{part} webt Seide");
        Assert.True(WoolWorks.NextByHand(WoolIds.Spindle, i => i == 0 ? DyeingTests.S(DyeingIds.RawSilk, 8) : ItemStack.Empty, 1) is { Step.Out: DyeingIds.SilkThread }, "auch mit der Handspindel");
    }

    [Test]
    public static void SilkClothesKeepTheColourOfTheirCloth()
    {
        ushort shirt = Wardrobe.Of("noble_shirt"), gloves = Wardrobe.Of("silk_gloves");
        foreach (ushort id in new[] { shirt, gloves, Wardrobe.Of("noble_gown"), Wardrobe.Of("noble_sash"), Wardrobe.Of("merchant_robe"), Wardrobe.Of("noble_beret"), Wardrobe.Of("noble_breeches"), Wardrobe.Of("noble_mantle") })
            Assert.True(Recipes.All.Any(r => r.Output.Id == id && r.Inputs.Contains(DyeingIds.SilkCloth)), $"{ItemRegistry.Get(id).Name} näht man aus Seide");
        ItemStack Sew(byte hue)
        {
            var recipe = Recipes.All.First(r => r.Output.Id == gloves);
            var grid = new ItemStack[9];
            foreach (var (place, i) in new[] { 0, 2, 3, 5 }.Select((p, i) => (p, i))) grid[place] = DyeingTests.S(i < 2 ? DyeingIds.SilkCloth : DyeingIds.SilkThread, 1, i < 2 ? hue : (byte)0);
            var found = Recipes.Match(grid, out _, out _);
            Assert.True(found is not null && found.Output.Id == recipe.Output.Id, "das Raster passt");
            return Wardrobe.Crafted(found!.Output, grid);
        }
        Assert.Equal(0, Sew(0).Hue, "ungefärbt bleibt weiß");
        byte blue = (byte)(1 + (int)Shades.DarkBlue);
        Assert.Equal(blue, Sew(blue).Hue, "dunkelblaue Seide, dunkelblaue Handschuhe");
        Assert.Equal(Shades.DarkBlue, Wardrobe.DyeOf(Sew(blue)), "die Farbe ist zu sehen");
        Assert.True(Wardrobe.LookOf(Sew(blue)) != Wardrobe.LookOf(Sew(0)), "anderes Aussehen");
    }

    [Test]
    public static void CurtainsAndCushionsTakeTheColourOfTheSilk()
    {
        for (int h = 0; h < DyeingIds.Hues; h++)
        {
            ItemStack[] grid = [DyeingTests.S(DyeingIds.SilkCloth, 1, (byte)h), ItemStack.Empty];
            ushort curtain = DyeingPack.Tinted(new ItemStack(DyeingIds.Curtain, 4), grid)!.Value.Id, cushion = DyeingPack.Tinted(new ItemStack(DyeingIds.Cushion, 2), grid)!.Value.Id;
            Assert.Equal((DyeingIds.Curtain + h * 8, DyeingIds.Cushion + h), ((int)curtain, (int)cushion), $"Ton {h}");
            Assert.True(HomeIds.IsCurtain(curtain) && HomeIds.IsCushion(cushion), $"Ton {h}: wie die aus Leinen");
            Assert.True(ContentPacks.Of(ContentId.Dyeing).BlockModel(cushion) is { Count: > 8 }, $"Ton {h}: das Kissen hat in der Welt seine Form");
            Assert.Equal(curtain, BlockRegistry.Get((ushort)(curtain + 5)).Drop, "offen und gedreht gibt dasselbe Stück");
        }
        using var rig = DyeingTests.OnFloor();
        rig.Build([(rig.At(2, 0, 0), BlockIds.Stone), (rig.At(2, 1, 0), BlockIds.Stone)]);
        rig.Hold(DyeingTests.S(DyeingIds.Curtain + 8, 2));
        rig.Client.RequestPlace(rig.At(1, 1, 0), 1);
        rig.Sees(() => HomeIds.IsCurtain(rig.Block(rig.At(1, 1, 0))), "der Vorhang hängt");
        ushort shut = rig.Block(rig.At(1, 1, 0));
        rig.UseDye(rig.At(1, 1, 0), ItemStack.Empty);
        rig.Sees(() => rig.Block(rig.At(1, 1, 0)) is var now && now != shut && DyeingIds.ItemOf(now) == DyeingIds.ItemOf(shut), "auf und zu");
    }

    // ---------------- Fallschirm ----------------

    [Test]
    public static void TheParachuteLandsSoftlyAndHardlyTravels()
    {
        Assert.Equal(Garments.ShoulderSlot, ArmorRules.SlotOf(DyeingIds.Parachute), "auf der Schulter getragen");
        Vec3d v = new(0, -35, 0), way = default;
        double fell = 0;
        for (int i = 0; i < 60; i++)
        {
            var (x, y, z) = ParachuteFlight.Step(v, 4.3, 0, 1 / 60.0);
            v = new Vec3d(x, y, z);
            fell -= y / 60;
        }
        Assert.True(fell < 15 && v.Y > -GliderFlight.SoftSink, $"nach einer Sekunde gebremst: {v.Y}, gefallen {fell}");
        for (int i = 0; i < 600; i++)
        {
            var (x, y, z) = ParachuteFlight.Step(v, 4.3, 0, 1 / 60.0);
            v = new Vec3d(x, y, z);
            way += v * (1 / 60.0);
        }
        Assert.True(System.Math.Abs(v.Y + ParachuteFlight.Sink) < 0.05 && v.X <= ParachuteFlight.Steer + 0.01, $"schwebt gleichmäßig: {v}");
        Assert.True(way.X / -way.Y < 1.1, "der Gleitschirm trägt viel weiter");
        var body = new PlayerBody { Gliding = true, Parachute = true };
        Assert.True(body.Parachute, "der Körper kennt den Fallschirm");
    }

    [Test]
    public static void TheServerLetsItOpenOnlyWhenWorn()
    {
        using var rig = DyeingTests.OnFloor();
        rig.Hold(new ItemStack(BlockIds.Stone, 1));
        rig.Client.SendContent(new GlideMsg(true));
        rig.Client.RequestPlace(rig.At(1, 0, 0), 1); // kommt nach der Bitte an: Steht der Stein, hat der Server sie gelesen
        rig.Sees(() => rig.Block(rig.At(1, 0, 0)) == BlockIds.Stone, "der Stein steht");
        rig.Server.SetArmorForTest("Anna", Garments.ShoulderSlot, DyeingIds.Parachute);
        rig.Sees(() => rig.Client.Armor[Garments.ShoulderSlot].Id == DyeingIds.Parachute, "angelegt");
        Assert.True(!rig.Server.IsGliding(rig.Client.PlayerId), "ohne ihn ging es nicht");
        rig.Client.SendContent(new GlideMsg(true));
        rig.Sees(() => rig.Server.IsGliding(rig.Client.PlayerId), "offen");
        rig.Client.SendContent(new GlideMsg(false));
        rig.Sees(() => !rig.Server.IsGliding(rig.Client.PlayerId), "zu");
    }
}
