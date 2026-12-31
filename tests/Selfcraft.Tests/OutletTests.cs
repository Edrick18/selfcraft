using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.HiveServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Greifer, Trichter und Wellen an Geräten, die früher nur die Hand bediente (GameServer.Outlets.cs): nur Fertiges geht heraus, nur Passendes hinein.</summary>
public static class OutletTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);

    private static int Count(ItemStack[] slots, ushort id) => slots.Where(s => s.Id == id && !s.IsEmpty).Sum(s => s.Count);

    [Test]
    public static void OutputSlotsHoldNoInput()
    {
        Assert.True(!ContainerRules.OutputSlots(ContainerKind.Oven).Contains(Baking.FuelSlot) && ContainerRules.OutputSlots(ContainerKind.Oven).Count() == Baking.Slots, "Backofen: das Holz bleibt");
        foreach (var kind in new[] { ContainerKind.Cementation, ContainerKind.Coffin })
            Assert.True(ContainerRules.OutputSlots(kind).Min() == ContainerRules.CementIronFirst, $"{kind}: Brennstoff und Packkohle bleiben");
        Assert.True(!ContainerRules.OutputSlots(ContainerKind.FishTrap).Contains(Angling.TrapBaitSlot), "der Köder bleibt");
        Assert.True(ContainerRules.OutputSlots(ContainerKind.Churn).SequenceEqual([Churning.ButterSlot]) && ContainerRules.OutputSlots(ContainerKind.FruitPress).SequenceEqual([Drinks.BucketSlot]), "Butter und Eimer");
        foreach (var kind in Enum.GetValues<ContainerKind>().Where(k => k != ContainerKind.None))
            Assert.True(ContainerRules.OutputSlots(kind).All(i => i < System.Math.Max(ContainerRules.SlotCount(kind), 0)), $"{kind}: nur vorhandene Felder");
    }

    /// <summary>Unter jedem Gerät ein Trichter: In seine Truhe kommt, was fertig ist, und nichts anderes.</summary>
    [Test]
    public static void HoppersTakeOnlyWhatIsDone()
    {
        using var g = new Game(flowers: 0);
        ushort smoked = Larder.SmokeJobs[0].Smoked, raw = Larder.SmokeJobs[0].Raw;
        ushort dryRaw = HerbBundles.Fresh(0), dried = Larder.DryJobFor(dryRaw)!.Dried;
        (ushort Block, (int Slot, ItemStack Stack)[] In, ushort Done, int Left)[] cases =
        [
            (BlockIds.ClayOven, [(1, S(Breads.Perfect[0], 1, 0, 7)), (2, S(Breads.PartBaked[0])), (3, S(Breads.Doughs[0]))], Breads.Perfect[0], 2),
            (BlockIds.CementationFurnace, [(2, S(ItemIds.BlisterSteel, 4)), (3, S(Metals.Ingot(Metal.Iron), 2)), (1, S(ItemIds.Charcoal, 5))], ItemIds.BlisterSteel, 7),
            (HouseIds.Make(HousePart.Washer), [(0, S(ItemIds.MordantLinen, 3))], ItemIds.MordantLinen, 0),
            (BlockIds.SmokeRack, [(0, S(smoked, 2)), (1, S(raw, 1))], smoked, 1),
            (BlockIds.DryRack, [(0, S(dried, 2)), (1, S(dryRaw, 1))], dried, 1),
            (BlockIds.Churn, [(Churning.ButterSlot, S(MeadowItems.Butter, 3)), (Churning.MilkSlot, S(ItemIds.MilkLiquid, 4))], MeadowItems.Butter, 4),
            (BlockIds.FishTrap, [(Angling.TrapBaitSlot, S(ItemIds.RawFillet, 2)), (1, S(ItemIds.RawCrab, 1))], ItemIds.RawCrab, 2),
        ];
        for (int i = 0; i < cases.Length; i++)
        {
            var at = g.P(-5 + i * 2, 2, 0);
            g.Server.SetBlocks((at.Offset(0, -2, 0), BlockIds.Chest), (at.Offset(0, -1, 0), BlockIds.Hopper), (at, cases[i].Block));
            foreach (var (slot, stack) in cases[i].In) g.Server.PutInContainerForTest(at, slot, stack);
        }
        for (int i = 0; i < cases.Length; i++)
        {
            var at = g.P(-5 + i * 2, 2, 0);
            var (block, input, done, left) = cases[i];
            int want = input.Where(x => x.Stack.Id == done).Sum(x => x.Stack.Count);
            string name = BlockRegistry.Get(block).Name;
            g.Wait(() => Count(g.Server.ContainerSlotsForTest(at.Offset(0, -2, 0)), done) == want, name + ": Fertiges in der Truhe", 25);
            Assert.True(g.Server.ContainerSlotsForTest(at.Offset(0, -2, 0)).Concat(g.Server.ContainerSlotsForTest(at.Offset(0, -1, 0))).All(s => s.IsEmpty || s.Id == done), name + ": sonst nichts");
            Assert.Equal(left, g.Server.ContainerSlotsForTest(at).Sum(s => s.IsEmpty ? 0 : s.Count), name + ": der Rest bleibt liegen");
        }
        Assert.True(g.Server.ContainerSlotsForTest(g.P(-5, 0, 0)).First(s => !s.IsEmpty).Extra == 0, "Brot verliert den angefangenen Backstand");
    }

    /// <summary>Der Steinsarg gibt nur ohne Deckel und nur Blasenstahl.</summary>
    [Test]
    public static void CoffinGivesSteelWhenOpen()
    {
        using var g = new Game(flowers: 0);
        var at = g.P(2, 2, 0);
        g.Set((at.Offset(0, -2, 0), BlockIds.Chest), (at.Offset(0, -1, 0), BlockIds.Hopper), (at, OreIds.StoneCoffin), (at.Offset(1, 0, 0), OreIds.StoneCoffin));
        g.Server.PutInContainerForTest(at, ContainerRules.CementIronFirst, S(ItemIds.BlisterSteel, 3));
        g.Server.PutInContainerForTest(at, ContainerRules.CementIronFirst + 1, S(Metals.Ingot(Metal.Iron), 2));
        g.Wait(() => Count(g.Server.ContainerSlotsForTest(at.Offset(0, -2, 0)), ItemIds.BlisterSteel) == 3, "Stahl ist unten");
        Assert.True(Count(g.Server.ContainerSlotsForTest(at), Metals.Ingot(Metal.Iron)) == 2, "Eisen bleibt");
    }

    /// <summary>Welle von oben: Die Presse arbeitet allein, ein Greifer bringt Eimer und Früchte, ein anderer holt den vollen Eimer.</summary>
    [Test]
    public static void PressRunsOnTheShaft()
    {
        using var g = new Game(flowers: 0);
        BlockPos press = g.P(2, 1, 0), grab1 = press.Offset(-1, 0, 0), from = press.Offset(-2, 0, 0), grab2 = press.Offset(1, 0, 0), to = press.Offset(2, 0, 0);
        ushort east = (ushort)(BlockIds.Grabber + 1);
        g.Set((press.Offset(0, -1, 0), BlockIds.Stone), (press, BlockIds.FruitPress), (from, BlockIds.Chest), (to, BlockIds.Chest), (grab1, east), (grab2, east),
            (press.Offset(0, 1, 0), BlockIds.Distributor), (grab1.Offset(0, 1, 0), BlockIds.Distributor), (grab2.Offset(0, 1, 0), BlockIds.Distributor),
            (grab1.Offset(0, 1, 1), Rotors.Make(RotorKind.WindLarge, 1, 2)));
        g.Wait(() => g.Server.PowerAt(press).Supply > 0, "Kraft an der Presse");
        double idle = g.Server.PowerAt(press).Demand;
        g.Server.PutInContainerForTest(from, 0, S(ItemIds.Bucket));
        int fruits = Barrels.BucketLiters / Drinks.LitersPerPress * Drinks.FruitPerPress;
        g.Server.PutInContainerForTest(from, 1, S(ItemIds.Grapes, 32));
        g.Server.PutInContainerForTest(from, 2, S(ItemIds.Stick, 1));
        g.Wait(() => g.Server.PowerAt(press).Demand > idle, "sie braucht Kraft, solange es etwas zu pressen gibt", 30);
        ushort juice = Drinks.ByFruit(ItemIds.Grapes)!.Bucket;
        g.Wait(() => g.Server.ContainerSlotsForTest(to).Any(s => s.Id == juice), "der volle Eimer steht in der Truhe", 120);
        Assert.True(Barrels.LitersIn(g.Server.ContainerSlotsForTest(to).First(s => s.Id == juice)) == Barrels.BucketLiters && fruits <= 32, "ganz voll");
        Assert.True(Count(g.Server.ContainerSlotsForTest(from), ItemIds.Stick) == 1, "Stöcke gehören nicht in die Presse");
        Assert.True(Drinks.ShaftPresses(S(ItemIds.Grapes, 15), S(ItemIds.Bucket)) == 0 && Drinks.CanPress(S(ItemIds.Grapes, 15), S(ItemIds.Bucket)) == 4 && Drinks.ShaftPresses(S(ItemIds.Grapes, 31), S(ItemIds.Bucket)) == Drinks.LitersPerPress,
            "an der Welle nur ganze Ladungen, von Hand auch der Rest");
    }

    /// <summary>Welle von der Seite: Das Butterfass stampft allein, auch die Kurbelscheibe hat genau den Hub des Stößels.</summary>
    [Test]
    public static void ChurnRunsOnTheShaft()
    {
        Assert.True(MathF.Abs(Models.ChurnCrank(0).Lift - Models.ChurnLift) < 1e-4 && MathF.Abs(Models.ChurnCrank(MathF.PI).Lift) < 1e-4, "oben und unten");
        using var g = new Game(flowers: 0);
        var at = g.P(2, 4, 0);
        g.Set((at.Offset(0, -1, 0), BlockIds.Stone), (at, BlockIds.Churn), (at.Offset(1, 0, 0), BlockIds.Axle), (at.Offset(2, 0, 0), Rotors.Make(RotorKind.WindSmall, 0, 2)));
        g.Wait(() => g.Server.PowerAt(at).Supply > 0, "die Welle dreht");
        Assert.Equal(0, PowerNet.ChurnShaft(g.Anna.World, at), "von Osten");
        g.Server.SetChurnForTest(at, Churning.Liters);
        g.Wait(() => g.Server.ContainerSlotsForTest(at)[Churning.ButterSlot].Count == Churning.ButterFrom(Churning.Liters, false), "Butter ohne Hand", 120);
    }

    /// <summary>Greifer hängen Rohes auf und bestücken die Reuse; was dort nicht hingehört, bleibt liegen.</summary>
    [Test]
    public static void HoppersFeedRacksAndTraps()
    {
        using var g = new Game(flowers: 0);
        BlockPos smoke = g.P(-2, 0, 0), dry = g.P(1, 0, 0), trap = g.P(4, 0, 0);
        ushort raw = Larder.SmokeJobs[0].Raw, herb = HerbBundles.Fresh(0);
        foreach (var (at, block) in new[] { (smoke, BlockIds.SmokeRack), (dry, BlockIds.DryRack), (trap, BlockIds.FishTrap) })
        {
            g.Server.SetBlocks((at, block), (at.Offset(0, 1, 0), BlockIds.Hopper));
            g.Server.PutInContainerForTest(at.Offset(0, 1, 0), 0, S(BlockIds.Dirt, 2));
        }
        g.Server.PutInContainerForTest(smoke.Offset(0, 1, 0), 1, S(raw, 2));
        g.Server.PutInContainerForTest(dry.Offset(0, 1, 0), 1, S(herb, 2));
        g.Server.PutInContainerForTest(trap.Offset(0, 1, 0), 1, S(ItemIds.RawFillet, 9));
        g.Wait(() => Count(g.Server.SmokeForTest(smoke)!.Value.Slots, raw) == 2, "am Räuchergestell");
        g.Wait(() => Count(g.Server.DryForTest(dry)!.Value.Slots, herb) == 2, "am Trockengestell");
        g.Wait(() => g.Server.TrapForTest(trap)[Angling.TrapBaitSlot].Count == Angling.TrapBait, "Köder, so viele wie hineinpassen");
        foreach (var at in new[] { smoke, dry, trap }) Assert.True(Count(g.Server.ContainerSlotsForTest(at), BlockIds.Dirt) == 0 && Count(g.Server.ContainerSlotsForTest(at.Offset(0, 1, 0)), BlockIds.Dirt) == 2, "Erde bleibt im Trichter");
    }

    /// <summary>Die Destille steht auch auf einem Kochherd und brennt, solange er heizt; auf einem Kamin nicht.</summary>
    [Test]
    public static void StillStandsOnACookStove()
    {
        ushort stove = Stoves.Kinds[0].First;
        Assert.True(StillStand.Carries(BlockIds.Still, stove) && StillStand.Carries(BlockIds.Still, BlockIds.Campfire) && !StillStand.Carries(Larder.CopperPan, stove) && !StillStand.Carries(BlockIds.Still, BlockIds.Stone), "worauf sie steht");
        Assert.True(Stoves.Hearths.All(h => !StillStand.IsRange(h.First)), "nicht auf dem offenen Kamin");
        Assert.True(StillStand.Heats(Stoves.Lit(stove)) && !StillStand.Heats(stove), "heizt nur brennend");
        foreach (var kind in Stoves.Kinds.Where(k => StillStand.IsRange(k.First)))
        {
            var form = Models.OvenContext(BlockIds.Still, (x, y, z) => (x, y, z) == (0, -1, 0) ? kind.First : BlockIds.Air)!;
            var stoveForm = Models.Block(kind.First)!;
            foreach (var foot in form.Where(b => b.Y1 - b.Y0 is > 0.7f and < 0.9f && b.X1 - b.X0 is > 1.7f and < 1.9f && b.Z1 - b.Z0 is > 1.7f and < 1.9f && b.X0 is < 0.1f or > 14 && b.Z0 is < 0.1f or > 14 && b.Y0 < -1))
                Assert.True(foot.Y0 < -15.9f || stoveForm.Any(b => MathF.Abs(b.Y1 - 16 - foot.Y0) < 0.1f && b.X0 < foot.X1 && b.X1 > foot.X0 && b.Z0 < foot.Z1 && b.Z1 > foot.Z0), $"{kind.Name}: jedes Bein endet auf dem Herd oder auf dem Boden");
        }

        using var g = new Game(flowers: 0);
        var at = g.P(2, 0, 0);
        var still = at.Offset(0, 1, 0);
        g.Set((at, stove));
        g.Hold(S(BlockIds.Still));
        g.Anna.RequestPlace(still);
        g.Wait(() => Facings.Base(g.Block(still)) == BlockIds.Still, "steht auf dem Herd");
        g.Server.PutInContainerForTest(still, Distilling.KettleSlot, S(ItemIds.BeerLiquid, 10));
        g.Server.PutInContainerForTest(still, Distilling.CoolSlot, S(ItemIds.WaterLiquid, 10));
        g.Server.PutInContainerForTest(at, Stoves.FuelSlot, S(BlockIds.Log, 8));
        g.Server.LightForTest(at);
        g.Wait(() => Stoves.IsLit(g.Block(at)), "der Herd brennt");
        g.Wait(() => Facings.Base(g.Block(still)) == BlockIds.StillBoiling, "sie brennt mit");
        g.Server.AdvanceStillForTest(still, Distilling.SecondsPerLiter * 10);
        g.Wait(() => g.Server.StillForTest(still)!.Value.Spirit.Count > 0, "Wodka");
    }
}
