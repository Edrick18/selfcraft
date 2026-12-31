using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Wool: Vlies und Schur, waschen, färben, kämmen, spinnen, weben, walken, Kleider aus Wolle und die Decke auf dem Bett.</summary>
public static class WoolTests
{
    private static ItemStack S(ushort id, int count = 1, Dye? dye = null) => new(id, count) { Hue = dye is { } d ? (byte)(1 + (int)d) : (byte)0 };

    private static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        rig.Build([.. from x in Enumerable.Range(-2, 12) from z in Enumerable.Range(-4, 9) select (rig.At(x, -1, z), BlockIds.Stone),
            .. from x in Enumerable.Range(-1, 10) from y in Enumerable.Range(0, 4) from z in Enumerable.Range(-3, 7) select (rig.At(x, y, z), BlockIds.Air)]);
        return rig;
    }

    private static bool Said(Rig rig, string part) => rig.Chats.Any(c => c.Contains(part));

    private static ItemStack[] Laid(Recipe r, Func<ushort, ItemStack> good)
    {
        var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = good(r.Inputs[i]) with { Count = r.Amount(i) };
        for (int k = 0; k < r.Tools.Length; k++) grid[r.ToolCellOf(k)] = new ItemStack(Recipes.ExampleTool(r.Tools[k]), 1);
        return grid;
    }

    private static ItemStack Plain(ushort id) => new(Recipes.Variants(id, false).Append(id).First(), 1);

    // ---------------- Vlies ----------------

    [Test]
    public static void TheFleeceGrowsForWeeksAndDependsOnBreedWeightAndGeneration()
    {
        double day = 24, full = Fleece.GrowDays;
        Assert.Equal(1.0, Fleece.Length(null, 5), "nie geschoren: voll");
        Assert.True(Fleece.Length(100, 100) == 0 && Math.Abs(Fleece.Length(0, day * full / 2) - 0.5) < 1e-9 && Fleece.Length(0, day * full * 3) == 1, "wächst gleichmäßig und bleibt dann voll");
        Assert.True(Fleece.DaysLeft(0) == full / 2 && Fleece.DaysLeft(0.6) == 0, "ab der Hälfte schert man wieder");
        var stages = Enumerable.Range(0, 22).Select(d => Fleece.StageOf(d / full)).ToArray();
        Assert.True(stages.Distinct().Count() == 5 && stages.SequenceEqual(stages.Order()) && stages[0] == Fleece.Shorn && stages[^1] == Fleece.Full, "fünf Stufen der Reihe nach");

        const double fat = 1, thin = 0;
        int Of(double weight, int generation, double length = 1, byte breed = Breeds.Mouflon) => Fleece.Yield(breed, weight, generation, length);
        Assert.True(Of(fat, 0) > Of(thin, 0) && Of(fat, 3) > Of(fat, 0) && Of(fat, 5) > Of(fat, 3) && Of(fat, 9) == Of(fat, 5), "schwerer und je Generation mehr, bis zur fünften");
        Assert.True(Of(fat, 3, 0.5) < Of(fat, 3) && Of(thin, 0, 0.5) >= 1, "kurzes Vlies gibt weniger, nie nichts");
        Assert.True(Of(fat, 0, 1, Breeds.Bighorn) > Of(fat, 0), "das Dickhornschaf hat mehr");
        Assert.True(Fleece.FromPelt(Breeds.Mouflon, fat, Fleece.Full) is > 0 and var pelt && pelt < Of(fat, 0) && Fleece.FromPelt(Breeds.Mouflon, fat, Fleece.Shorn) == 0, "vom Fell weniger, vom geschorenen nichts");

        Assert.True(Fleece.HueOf(Breeds.Mouflon, false) == Fleece.Brown && Fleece.HueOf(Breeds.Mouflon, true) == Fleece.White && Fleece.HueOf(Breeds.Bighorn, true) == Fleece.Gray, "Farbe je Rasse");
        Assert.True(!Fleece.Grows(EntityKind.Goat, Livestock.Female) && Fleece.Grows(EntityKind.Sheep, Livestock.Female) && Fleece.Grows(EntityKind.Sheep, Livestock.Male), "nur Schafe");
    }

    [Test]
    public static void ShearingNeedsTimeAndLeavesABareSheep()
    {
        using var rig = OnFloor();
        ushort shears = ToolItems.ShearsOf(ToolItems.ToolMetals[0]);
        rig.Hold(shears, 1);
        int ewe = rig.Server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, Vec(rig, 1.6), generation: 5);
        void Shear(double seconds)
        {
            rig.Server.MoveAnimalForTest(ewe, Vec(rig, 1.6));
            rig.Client.Butcher(ewe, false);
            for (var until = DateTime.Now.AddSeconds(seconds); DateTime.Now < until; Thread.Sleep(40))
            {
                rig.Server.MoveAnimalForTest(ewe, Vec(rig, 1.6));
                rig.Pump();
            }
            rig.Client.Butcher(ewe, true);
        }
        Assert.Eventually(() => rig.Client.Entities.ContainsKey(ewe), rig.Pump, "Schaf da");
        Assert.Equal(1.0, rig.Server.FleeceForTest(ewe)!.Value.Length, "volles Vlies");
        Assert.True(Fleece.IsWoolly(rig.Server.FleeceForTest(ewe)!.Value.Look), "gezüchtet: Wollkleid");

        Shear(1);
        Assert.Equal(0, rig.Settled(WoolIds.RawWool), "zu kurz gehalten");
        Shear(Fleece.Seconds + 0.3);
        Assert.Eventually(() => rig.Total(WoolIds.RawWool) > 0, rig.Pump, "Rohwolle");
        int wool = rig.Settled(WoolIds.RawWool);
        Assert.True(wool >= 5, $"eine Schur der fünften Generation gibt ordentlich Wolle ({wool})");
        Assert.True(rig.Server.FleeceForTest(ewe) is { Length: < 0.05 } bare && (bare.Look & 7) == Fleece.Shorn, "danach kahl");
        Assert.Eventually(() => rig.Client.Inventory[0] is { Id: var held } s && held == shears && s.Data > 0, rig.Pump, "die Schere nutzt sich ab");

        Shear(Fleece.Seconds + 0.3);
        Assert.Eventually(() => Said(rig, "Zu kurz"), rig.Pump, "gleich noch einmal geht nicht");
        Assert.Equal(wool, rig.Settled(WoolIds.RawWool), "und gibt nichts");
        rig.Server.SetShornForTest(ewe, Fleece.GrowDays * 0.6);
        Shear(Fleece.Seconds + 0.3);
        Assert.Eventually(() => rig.Total(WoolIds.RawWool) > wool, rig.Pump, "nach zwei Wochen wieder");
    }

    private static Vec3d Vec(Rig rig, double dx) => new(rig.O.X + 0.5 + dx, rig.O.Y, rig.O.Z + 0.5);

    // ---------------- Fass ----------------

    [Test]
    public static void TheBarrelWashesFeltsAndDyes()
    {
        ItemStack[] Slots(ushort liquid, int liters, ItemStack input)
        {
            var slots = Enumerable.Repeat(ItemStack.Empty, 3).ToArray();
            (slots[Barrels.LiquidSlot], slots[Barrels.InputSlot]) = (new ItemStack(liquid, liters), input);
            return slots;
        }
        var wash = Slots(ItemIds.WaterLiquid, 5, S(WoolIds.RawWool, 8, Dye.Brown));
        Assert.True(Barrels.Convert(wash), "waschen");
        Assert.True(wash.Any(s => s.Id == WoolIds.Washed && s.Count == 8 && s.Hue == Fleece.Brown), "saubere Wolle, die Farbe des Schafs bleibt: " + string.Join(", ", wash.Select(s => $"{s.Id}x{s.Count}/{s.Hue}")));

        var felt = Slots(ItemIds.WaterLiquid, 4, S(WoolIds.Roving, 6, Dye.Blue));
        Assert.True(Barrels.Convert(felt) && felt.Any(s => s.Id == WoolIds.Felt && s.Count == 2 && s.Hue == 1 + (int)Dye.Blue), "von Hand gefilzt: " + string.Join(", ", felt.Select(s => $"{s.Id}x{s.Count}/{s.Hue}")));

        ushort Bath(Dye d) => ItemRegistry.All.First(i => DyeItems.KindOf(i.Id) == DyeItemKind.Bath && DyeItems.DyeIn(i.Id) == d).Id;
        foreach (ushort id in new[] { WoolIds.Washed, WoolIds.Roving, WoolIds.Yarn, WoolIds.Cloth, WoolIds.Felt, WoolIds.Blanket, Wardrobe.Of("knit_pullover") })
        {
            var bath = Slots(Bath(Dye.Green), 10, S(id, WoolRecipes.PerBath(id)));
            Assert.True(Barrels.Convert(bath) && bath.Any(s => s.Id == id && s.Hue == 1 + (int)Dye.Green), ItemRegistry.Get(id).Name + " grün");
        }
        Assert.True(!Barrels.Convert(Slots(Bath(Dye.Green), 10, S(WoolIds.RawWool, 4))), "Rohwolle nimmt keine Farbe an");
    }

    // ---------------- Arbeitsgänge ----------------

    [Test]
    public static void EveryStepIsFasterOrThriftierThanTheOneBefore()
    {
        double PerSecond(WoolPart part, ushort input) => WoolWorks.StepFor(part, input) is { } s ? s.Gives / s.Seconds : 0;
        double PerPiece(WoolPart part, ushort input) => WoolWorks.StepFor(part, input) is { } s ? s.Gives / (double)s.Need : 0;
        foreach (var (material, tool) in new[] { (WoolIds.Roving, WoolIds.Spindle), (ItemIds.FlaxFibers, WoolIds.Spindle) })
        {
            var hand = WoolWorks.ByHand.Single(h => h.Tool == tool && h.In == material);
            Assert.True(PerSecond(WoolPart.Wheel, material) > 1 / hand.Seconds && PerSecond(WoolPart.SpinFrame, material) > PerSecond(WoolPart.Wheel, material), $"spinnen wird schneller: {material}");
            Assert.True(PerPiece(WoolPart.Wheel, material) > 1.0 / hand.Need && PerPiece(WoolPart.SpinFrame, material) > PerPiece(WoolPart.Wheel, material), $"und sparsamer: {material}");
        }
        foreach (ushort yarn in new[] { WoolIds.Yarn, ItemIds.Cordage })
            Assert.True(PerSecond(WoolPart.WeightLoom, yarn) < PerSecond(WoolPart.TreadleLoom, yarn) && PerSecond(WoolPart.TreadleLoom, yarn) < PerSecond(WoolPart.PowerLoom, yarn)
                && PerPiece(WoolPart.PowerLoom, yarn) > PerPiece(WoolPart.TreadleLoom, yarn), $"weben ebenso: {yarn}");
        // jeder Gang nimmt und gibt Bekanntes, und nichts lässt sich hin und her drehen
        foreach (var s in WoolWorks.Steps) Assert.True(ItemRegistry.Exists(s.In) && ItemRegistry.Exists(s.Out) && WoolWorks.Steps.All(o => o.In != s.Out || o.Out != s.In), $"{s}");

        var full = new ItemStack(WoolIds.Cloth, WoolWorks.MostOut);
        Assert.True(WoolWorks.Running(WoolPart.TreadleLoom, S(WoolIds.Yarn, 4), default) is not null && WoolWorks.Running(WoolPart.TreadleLoom, S(WoolIds.Yarn, 3), default) is null
            && WoolWorks.Running(WoolPart.TreadleLoom, S(WoolIds.Yarn, 8), full) is null && WoolWorks.Running(WoolPart.TreadleLoom, S(WoolIds.Yarn, 8, Dye.Red), S(WoolIds.Cloth)) is null,
            "zu wenig Garn, volle Ablage und andere Farbe halten an");
    }

    [Test]
    public static void HandToolsWorkFromTheInventory()
    {
        using var rig = OnFloor();
        rig.Hold(WoolIds.Cards, 1);
        void Work(double seconds)
        {
            rig.Client.SendContent(new WoolHandMsg(false));
            for (var until = DateTime.Now.AddSeconds(seconds); DateTime.Now < until; Thread.Sleep(20)) rig.Pump();
            rig.Client.SendContent(new WoolHandMsg(true));
        }
        Work(0.2);
        Assert.Eventually(() => Said(rig, "gewaschene Wolle"), rig.Pump, "ohne Wolle ein Hinweis");
        rig.Server.SetSlotForTest("Anna", 3, S(WoolIds.Washed, 2, Dye.Red));
        Assert.Eventually(() => rig.Client.Inventory[3].Count == 2, rig.Pump, "Wolle im Inventar");
        Work(0.3);
        Assert.Equal(0, rig.Settled(WoolIds.Roving), "zu kurz gehalten");
        Work(WoolWorks.ByHand[0].Seconds + 0.2);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(WoolIds.Roving) == 1 && rig.Client.Inventory.CountOf(WoolIds.Washed) == 1, rig.Pump, "ein Stück kardiert");
        Assert.True(Enumerable.Range(0, rig.Client.Inventory.Size).Any(i => rig.Client.Inventory[i] is { Id: WoolIds.Roving, Hue: 1 + (int)Dye.Red }), "die Farbe bleibt");
    }

    [Test]
    public static void ALoomIsPlacedWholeWeavesAndFallsApartAtOnce()
    {
        using var rig = OnFloor();
        ushort item = WoolIds.Item(WoolPart.TreadleLoom);
        rig.Hold(item, 1);
        var spot = rig.At(3);
        rig.Client.RequestPlace(spot, 2);
        BlockPos[] cells = [];
        Assert.Eventually(() => WoolIds.Is(rig.Block(spot)), rig.Pump, "steht");
        var main = WoolIds.Main(spot, rig.Block(spot));
        cells = [.. WoolIds.Group(main, rig.Block(main)).Select(g => g.Pos)];
        Assert.Eventually(() => cells.Length == 4 && cells.All(c => WoolIds.Is(rig.Block(c)) && WoolIds.Main(c, rig.Block(c)) == main), rig.Pump, "alle vier Felder");

        // an jedem Feld bedient man dasselbe Gerät
        rig.Hold(WoolIds.Yarn, 9);
        rig.Client.UseBlock(cells[3]);
        Assert.Eventually(() => rig.Server.WoolForTest(main) is { In: { Id: WoolIds.Yarn, Count: 9 } } && rig.Client.Inventory[0].IsEmpty, rig.Pump, "Garn aufgespannt");
        rig.Server.RunWoolForTest(main, 9 * 1.5);
        var after = rig.Server.WoolForTest(main)!.Value;
        Assert.True(after.In.Count == 5 && after.Out is { Id: WoolIds.Cloth, Count: 1 } && Math.Abs(after.Progress - 0.5) < 0.01, $"ein Tuch, das zweite halb fertig ({after})");
        Assert.Eventually(() => WoolWorks.View(rig.Client.Displays.TryGetValue(main, out var shown) ? shown : null) is { Percent: 50 }, rig.Pump, "Fortschritt beim Spieler");

        // von Hand: gemeldet wird, solange die Taste gehalten wird
        Assert.Eventually(() => { rig.Client.Grind(cells[1]); return rig.Server.WoolForTest(main) is { In.Count: 1, Out.Count: 2 }; }, rig.Pump, "von Hand wird das zweite Tuch fertig, dann reicht das Garn nicht mehr");

        rig.Client.UseBlock(main);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(WoolIds.Cloth) == 2, rig.Pump, "Tuch abgenommen");
        rig.Client.RequestBreak(cells[2]);
        Assert.Eventually(() => cells.All(c => rig.Block(c) == BlockIds.Air), rig.Pump, "alles weg");
        Assert.Equal(1, rig.Settled(WoolIds.Yarn), "das Garn fällt heraus");
        Assert.Equal(1, rig.Total(item), "und genau ein Webstuhl");
    }

    [Test]
    public static void MachinesNeedAShaft()
    {
        using var rig = OnFloor();
        var main = rig.At(3, 3);
        foreach (var part in new[] { WoolPart.Carder, WoolPart.SpinFrame, WoolPart.PowerLoom, WoolPart.FullingMill })
        {
            rig.Build((rig.At(3, 2), BlockIds.Stone), (rig.At(4, 2), BlockIds.Stone), (rig.At(3, 3), BlockIds.Air), (rig.At(4, 3), BlockIds.Air), (rig.At(2, 3), BlockIds.Air));
            rig.Server.BuildWoolForTest(main, part, 0);
            var step = WoolWorks.Steps.First(s => s.Part == part);
            rig.Server.SetWoolForTest(main, S(step.In, step.Need * 2, Dye.Yellow));
            for (var until = DateTime.Now.AddSeconds(0.6); DateTime.Now < until; Thread.Sleep(50)) { rig.Client.Grind(main); rig.Pump(); }
            Assert.Equal(0.0, rig.Server.WoolForTest(main)!.Value.Progress, $"{part}: von Hand dreht sich nichts");
            ushort wind = Rotors.Make(RotorKind.WindSmall, 0, 2);
            rig.Build((rig.At(2, 3), wind));
            Assert.Eventually(() => rig.Server.PowerAt(main) is { Supply: > 0 }, rig.Pump, $"{part}: die Welle treibt an");
            Assert.Eventually(() => rig.Server.WoolForTest(main) is { } w && (w.Progress > 0 || w.Out.Count > 0), rig.Pump, $"{part} arbeitet");
            Assert.True(rig.Server.PowerAt(rig.At(4, 3)).Supply > 0, $"{part}: die Welle geht durch");
        }
    }

    // ---------------- Kleider ----------------

    [Test]
    public static void WoolIsSewnInItsColorWarmsAndDriesSlowly()
    {
        ItemStack Sewn(ushort output, Dye? dye)
        {
            var r = Recipes.All.First(r => r.Output.Id == output && r.Id >= WoolIds.FirstRecipe && r.Id < WoolIds.FirstRecipe + WoolIds.Recipes);
            var grid = Laid(r, id => id is WoolIds.Yarn or WoolIds.Cloth or WoolIds.Felt ? S(id, 1, dye) : Plain(id));
            Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? -1, ItemRegistry.Get(output).Name);
            return Wardrobe.Crafted(r.Output, grid);
        }
        foreach (ushort id in WoolClothes.Ids.Append(WoolIds.Blanket))
        {
            Assert.Equal((byte)(1 + (int)Dye.Purple), Sewn(id, Dye.Purple).Hue, ItemRegistry.Get(id).Name + " in der Farbe des Garns");
            Assert.Equal((byte)0, Sewn(id, null).Hue, ItemRegistry.Get(id).Name + " ungefärbt");
        }
        foreach (string key in WoolClothes.SewnKeys) Assert.True(Sewn(Wardrobe.Of(key), null).Id == Wardrobe.Of(key), key);
        Assert.Equal(Decor.RugOf(Dye.Red), Sewn(Decor.RugOf(Dye.White), Dye.Red).Id, "roter Teppich aus rotem Tuch");
        Assert.Equal(Decor.HangingOf(Dye.Blue), Sewn(Decor.HangingOf(Dye.White), Dye.Blue).Id, "blauer Wandbehang");
        Assert.Equal((ushort)(HomeIds.Cushion + (int)Dye.Green), Sewn(HomeIds.Cushion, Dye.Green).Id, "grünes Kissen");

        ushort pullover = Wardrobe.Of("knit_pullover"), linen = Wardrobe.Of("linen_dress");
        Assert.True(ItemRegistry.Get(pullover).Armor is { Warmth: > 0 } && WoolClothes.IsWoollen(pullover) && !WoolClothes.IsWoollen(linen), "wollen oder nicht");
        Assert.Equal(1.0, WoolClothes.DryFactor([S(linen)]), "Leinen trocknet wie bisher");
        double one = WoolClothes.DryFactor([S(pullover)]), all = WoolClothes.DryFactor(WoolClothes.Ids.Select(i => S(i)).Append(S(Wardrobe.Of("wool_trousers"))));
        Assert.True(one > 1 && all > one && all <= 2.5, $"je mehr Wolle, desto länger ({one}, {all})");
    }

    // ---------------- Decke ----------------

    [Test]
    public static void ABlanketLiesOnTheBedAndComesBack()
    {
        using var rig = OnFloor();
        ushort bed = Sleeping.Spots.First(b => b is { SetsSpawn: true, HeadFirst: not 0 }).First;
        rig.Hold(bed, 1);
        rig.Client.RequestPlace(rig.At(2), 2);
        Assert.Eventually(() => Sleeping.Is(rig.Block(rig.At(2))), rig.Pump, "Bett steht");
        var at = rig.At(2);
        var foot = Sleeping.IsFoot(rig.Block(at)) ? at : Sleeping.Partner(at, rig.Block(at))!.Value.Pos;
        var head = Sleeping.Partner(foot, rig.Block(foot))!.Value.Pos;
        Assert.Eventually(() => Sleeping.IsHead(rig.Block(head)), rig.Pump, "auch das Kopfteil");

        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.SetSlotForTest("Anna", 0, S(WoolIds.Blanket, 1, Dye.Red));
        Assert.Eventually(() => rig.Client.Inventory[0].Id == WoolIds.Blanket, rig.Pump, "Decke in der Hand");
        rig.Client.UseBlock(head);
        Assert.Eventually(() => rig.Client.BedBlankets.TryGetValue(foot, out byte hue) && hue == 1 + (int)Dye.Red && rig.Client.Inventory[0].IsEmpty, rig.Pump, "liegt, auch über das Kopfteil gelegt");
        rig.Client.UseBlock(foot, sneak: true);
        Assert.Eventually(() => !rig.Client.BedBlankets.ContainsKey(foot) && rig.Client.Inventory.CountOf(WoolIds.Blanket) == 1, rig.Pump, "wieder in der Hand");
        rig.Client.UseBlock(foot);
        Assert.Eventually(() => rig.Client.BedBlankets.ContainsKey(foot), rig.Pump, "liegt wieder");
        rig.Server.SetBlocks((foot, BlockIds.Air), (head, BlockIds.Air));
        Assert.Eventually(() => !rig.Client.BedBlankets.ContainsKey(foot) && rig.Total(WoolIds.Blanket) == 1, rig.Pump, "ohne Bett fällt sie herunter");
    }

    // ---------------- Listen und Formen ----------------

    [Test]
    public static void EveryThingHasAWayALookAndAName()
    {
        foreach (var d in ContentPacks.All.Single(p => p.Id == ContentId.Wool).Items())
        {
            Assert.True(Recipes.All.Any(r => r.Output.Id == d.Id) || ItemCatalog.Processes().Any(p => p.Output == d.Id) || d.Id == WoolIds.RawWool, d.Name + ": Weg dorthin");
            Assert.True(Models.WoolItem(d.Id) is { Count: > 3 }, d.Name + ": eigene Form");
        }
        foreach (var k in WoolIds.Kinds)
        {
            Assert.True(Recipes.All.Any(r => r.Output.Id == k.First), k.Name + ": Rezept");
            foreach (int facing in new[] { 0, 1, 2, 3 })
                foreach (var (_, id) in WoolIds.Group(default, WoolIds.Make(k, 0, 0, facing)))
                {
                    Assert.True(WoolIds.Of(id) is { } s && s.Kind == k && s.Facing == facing && WoolIds.ItemOf(id) == k.First && BlockRegistry.Get(id).Breakable, $"{k.Name} {id}");
                    var box = BlockRegistry.Get(id).Box;
                    Assert.True(Models.WoolBlock(id) is { Count: > 0 }, $"{k.Name} {id}: steht als Modell");
                }
            // Bewegtes: die Teile einer leeren und einer arbeitenden Maschine gehen an jeder Stelle des Takts
            var look = WoolLook.Of(new WoolView(S(WoolWorks.Steps.First(s => s.Part == k.Part).In, 8), S(WoolWorks.Steps.First(s => s.Part == k.Part).Out, 4), 40, true));
            var moves = Models.WoolMoving(k.Part, look).ToArray();
            Assert.True(moves.Length > 1 && moves.Any(m => m.Gait != WoolGait.Still), k.Name + " bewegt sich");
            foreach (var m in moves)
                for (double t = 0; t < 4; t += 0.1) Assert.True(m.At(t) is var (angle, way) && double.IsFinite(angle) && Math.Abs(way) < 40, $"{k.Name}: Takt {t}");
        }
    }
}
