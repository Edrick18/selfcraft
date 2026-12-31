using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Animals: Halter und Bettrolle am Reittier, das gekaufte Reittier.</summary>
public static class MountGearTests
{
    private const Tack Ready = Tack.Saddle | Tack.Bridle | Tack.Tamed;

    private static ushort Bedroll => ItemRegistry.All.First(i => Holders.IsBedroll(i.Id)).Id;

    private static ushort Tool(ToolKind kind) => ItemRegistry.All.First(i => ItemRegistry.Tool(i.Id)?.Kind == kind && Holders.Takes(i.Id)).Id;

    private static int Wapiti(BagServerTests.Game game, int dx, int dz) =>
        game.Server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Male, game.Feet.Offset(dx, 0, dz).Center);

    private static void Hold(BagServerTests.Game game, int slot, ItemStack stack)
    {
        game.Set(slot, stack);
        game.A.SelectSlot(slot);
        game.Idle(150);
    }

    [Test]
    public static void TheHoldersTakeWeaponsToolsAndThePot()
    {
        foreach (var kind in new[] { ToolKind.Axe, ToolKind.Pickaxe, ToolKind.Spear, ToolKind.Sword, ToolKind.Bow, ToolKind.Shovel }) Assert.True(Tool(kind) != 0, $"{kind} passt");
        Assert.True(Holders.Takes(ItemIds.CookingPot), "der Kochtopf");
        foreach (ushort id in new ushort[] { ItemIds.Stick, ItemIds.Carrot, BlockIds.Chest, ItemIds.Rope, Bedroll }) Assert.True(!Holders.Takes(id), ItemRegistry.Get(id).Name);
        Assert.True(!Holders.IsBedroll(ItemIds.Rope) && !Holders.IsBedroll(0), "nur Schlafsäcke");
        Assert.True(Tacks.Fits(Mounts.PillionSlot, Bedroll) && Tacks.Fits(Mounts.PillionSlot, Tacks.Pillion) && !Tacks.Fits(Mounts.PillionSlot, Tool(ToolKind.Axe)), "hinten: Sitz oder Bettrolle");
        Assert.True(Tacks.Fits(Mounts.RightHolder, Tool(ToolKind.Axe)) && !Tacks.Fits(Mounts.LeftHolder, Bedroll), "vorn: Werkzeug");
        foreach (byte variant in new[] { Livestock.Female, Livestock.Male })
        {
            Assert.True(AnimalFigures.HolderFor(EntityKind.Wapiti, variant, AnimalFigures.HolderLoad.Tool, AnimalFigures.HolderLoad.Pot) is { Positions.Length: > 40 }, "Halter am Tier");
            Assert.True(AnimalFigures.BedrollFor(EntityKind.Wapiti, variant, Bedroll) is { Positions.Length: > 40 }, "Rolle am Tier");
        }
    }

    [Test]
    public static void GearHangsOnTheMountStaysThroughSavingAndIsNeverDoubled()
    {
        string dir = MechanicsTests.TempDir();
        ushort axe = Tool(ToolKind.Axe), spear = Tool(ToolKind.Spear), roll = Bedroll;
        try
        {
            int deer;
            using (var game = new BagServerTests.Game(dir))
            {
                var server = game.Server;
                game.B = game.Join("Bea");
                game.Wait(() => server.PositionForTest("Bea") is not null, "Bea ist da");
                deer = Wapiti(game, 2, 0);
                server.MakeMountForTest(deer, Tack.Tamed);
                game.Wait(() => game.A.Entities.ContainsKey(deer) && game.B.Entities.ContainsKey(deer), "beide sehen es");

                Hold(game, 0, new ItemStack(roll, 1));
                game.A.UseMount(deer, false);
                game.Idle();
                Assert.Equal(1, game.A.Inventory.CountOf(roll), "ohne Sattel hält keine Rolle");
                server.MakeMountForTest(deer, Ready);
                game.A.UseMount(deer, false);
                game.Wait(() => game.A.Inventory.CountOf(roll) == 0, "Rolle drauf");
                game.Wait(() => game.B.MountGear.GetValueOrDefault(deer).Bedroll == roll, "Bea sieht sie");

                Hold(game, 1, new ItemStack(axe, 1, 5));
                game.A.UseMount(deer, false);
                game.Idle();
                Assert.Equal(1, game.A.Inventory.CountOf(axe), "ohne Umschalt bleibt sie in der Hand");
                game.A.UseMount(deer, true);
                game.Wait(() => game.A.Inventory.CountOf(axe) == 0, "Axt im Halter");
                Hold(game, 2, new ItemStack(spear, 1));
                game.A.UseMount(deer, true);
                game.Wait(() => game.A.Inventory.CountOf(spear) == 0, "Speer im anderen");
                game.Wait(() => game.B.MountGear.GetValueOrDefault(deer) is var g && new[] { g.Left.Id, g.Right.Id }.Order().SequenceEqual(new[] { axe, spear }.Order()), "Bea sieht beide");
                Hold(game, 3, new ItemStack(axe, 1));
                game.A.UseMount(deer, true);
                game.Idle();
                Assert.Equal(1, game.A.Inventory.CountOf(axe), "beide besetzt: die zweite Axt bleibt");
                game.Set(3, ItemStack.Empty);

                // hinten ist jetzt kein Platz für einen Mitreiter
                game.A.SelectSlot(8);
                game.A.UseMount(deer, false);
                game.Wait(() => game.A.MountId == deer, "Anna reitet");
                game.B.SelectSlot(8);
                game.B.UseMount(deer, false);
                game.Idle();
                Assert.Equal(0, game.B.PillionId, "auf der Rolle sitzt niemand");
                game.A.LeaveMount();
                game.Wait(() => game.A.MountId == 0, "abgestiegen");
                server.SaveForTest();
            }
            using (var game = new BagServerTests.Game(dir))
            {
                var server = game.Server;
                deer = server.AnimalsOfKindForTest(EntityKind.Wapiti).Single();
                game.Wait(() => game.A.MountGear.GetValueOrDefault(deer).Bedroll == roll, "Rolle nach dem Laden");
                var gear = game.A.MountGear[deer];

                game.A.SelectSlot(8);
                game.A.UseMount(deer, true);
                game.Wait(() => game.A.Container is { Kind: ContainerKind.SaddleBags }, "Fenster");
                game.A.ClickSlot(SlotArea.Container, gear.Left.Id == axe ? Mounts.LeftHolder : Mounts.RightHolder, 2);
                game.Wait(() => game.A.Inventory.CountOf(axe) == 1, "Axt zurück");
                game.Idle();
                Assert.Equal(1, game.Everywhere(axe), "eine Axt");
                Assert.Equal(5, Enumerable.Range(0, 9).Select(i => game.A.Inventory[i]).Single(x => x.Id == axe).Data, "mit ihrer Abnutzung");

                server.KillForTest(deer);
                game.Idle(600);
                Assert.Equal(1, game.Everywhere(spear), "ein Speer");
                Assert.Equal(1, game.Everywhere(roll), "eine Rolle");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void TheTreasureHunterSellsATameMountThatWaitsOutside()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            Vec3d at;
            using (var game = new BagServerTests.Game(dir))
            {
                var server = game.Server;
                var camps = game.Server.Generator.TradeCampsWithin(game.Feet.X, game.Feet.Z, 6000).Where(c => c.Type != CampType.Water)
                    .OrderBy(c => System.Math.Abs(c.X - game.Feet.X) + System.Math.Abs(c.Z - game.Feet.Z)).ToList();
                var camp = camps.First(c => MountTrade.Sells(c.Kind));
                var other = camps.First(c => !MountTrade.Sells(c.Kind));
                server.ClearInventoryForTest("Anna");
                game.Set(0, new ItemStack(TradeIds.Coin, 60));
                game.Set(1, new ItemStack(TradeIds.Coin, 60));
                int Mounted() => server.AnimalsOfKindForTest(EntityKind.Wapiti).Count(id => server.MountForTest(id) is not null);
                void Refused(TradeCamp c, string why)
                {
                    game.A.SendContent(new MountBuyMsg(c.CellX, c.CellZ));
                    game.Idle();
                    Assert.Equal(120, game.A.Inventory.CountOf(TradeIds.Coin), why);
                    Assert.Equal(0, Mounted(), why);
                }
                Refused(camp, "aus der Ferne");
                Visit(game, other);
                Refused(other, "andere Händler haben keine");
                Visit(game, camp);
                Refused(camp, "ohne Sattel und Zaumzeug");
                game.Set(2, new ItemStack(Tacks.Saddle, 1));
                Refused(camp, "nur der Sattel");
                game.Set(3, new ItemStack(Tacks.Bridle, 1));
                game.Idle();
                game.A.SendContent(new MountBuyMsg(camp.CellX, camp.CellZ));
                at = default;
                game.Wait(() =>
                {
                    var ids = server.AnimalsOfKindForTest(EntityKind.Wapiti).Where(id => server.MountForTest(id) is not null).ToArray();
                    if (ids.Length != 1) return false;
                    at = server.AnimalPositionForTest(ids[0])!.Value; // gleich nach dem Kauf, später läuft es umher
                    return true;
                }, "gekauft");
                Assert.True(!camp.Contains(at.ToBlockPos()), "vor dem Lager");
                game.Wait(() => game.A.Inventory.CountOf(TradeIds.Coin) == 120 - MountTrade.Price, "bezahlt");
                Assert.True(game.A.Inventory.CountOf(Tacks.Saddle) == 1 && game.A.Inventory.CountOf(Tacks.Bridle) == 1, "das Sattelzeug bleibt beim Käufer");
                game.A.SendContent(new MountBuyMsg(camp.CellX, camp.CellZ));
                game.Idle();
                Assert.True(Mounted() == 1 && game.A.Inventory.CountOf(TradeIds.Coin) == 20, "für ein zweites reicht das Geld nicht");
                int deer = server.AnimalsOfKindForTest(EntityKind.Wapiti).Single(id => server.MountForTest(id) is not null);
                at = server.AnimalPositionForTest(deer)!.Value;
                Assert.True((server.MountForTest(deer)!.Value.Tack & Tack.Tamed) != 0, "zahm");
                game.A.SendChat(FormattableString.Invariant($"/tp {at.X + 1.5} {at.Y} {at.Z}"));
                game.Wait(() => game.A.Entities.ContainsKey(deer) && (server.PositionForTest("Anna")!.Value - at).Length < 3, "daneben");
                game.A.SelectSlot(2);
                game.Idle(150);
                game.A.UseMount(deer, false);
                game.A.SelectSlot(3);
                game.Idle(150);
                game.A.UseMount(deer, false);
                game.A.SelectSlot(8);
                game.Wait(() => server.MountForTest(deer)!.Value.Tack == Ready, "gesattelt");
                game.A.UseMount(deer, false);
                game.Wait(() => game.A.MountId == deer, "es lässt sich sofort reiten");
                game.A.LeaveMount();
                game.Wait(() => game.A.MountId == 0, "abgestiegen");
                server.SaveForTest();
            }
            using (var game = new BagServerTests.Game(dir))
                Assert.Equal(1, game.Server.AnimalsOfKindForTest(EntityKind.Wapiti).Count(id => game.Server.MountForTest(id)?.Tack == Ready), "nach dem Laden genau eines, gesattelt");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    private static void Visit(BagServerTests.Game game, TradeCamp camp)
    {
        var front = camp.World(0, camp.Floor, 4);
        game.A.SendChat(FormattableString.Invariant($"/tp {front.X + 0.5} {front.Y} {front.Z + 0.5}"));
        game.Wait(() => game.A.World.HasChunk(camp.Counter.Chunk) && game.Block(camp.Counter) == TradeIds.Counter, "Lager geladen", 60000);
    }
}
