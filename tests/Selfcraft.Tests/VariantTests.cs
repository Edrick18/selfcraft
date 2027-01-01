using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Gruppe „Ausführungen“ (Content/Variants): Töpfe, Lager, Kannen, Taschen, Ruten, Möbel, Heizen und Pumpen. Die Ruten am Fisch prüft auch RodTests.</summary>
public static class VariantTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static readonly ushort[] Filled = [VariantIds.CopperCanFull, VariantIds.TinCanFull, VariantIds.SprayerFull];

    private static ushort[] Pieces => [.. VariantItems.Defs().Select(d => d.Id), .. VariantIds.Blocks];

    // ---------------- Alles da ----------------

    [Test]
    public static void EveryPieceCanBeMadeAndIsExplained()
    {
        var about = Lexicon.Guides.SelectMany(p => p.About).ToHashSet();
        Assert.Equal(32, Pieces.Length, "29 Stücke, drei Kannen davon auch gefüllt");
        foreach (ushort id in Pieces)
        {
            if (Filled.Contains(id)) continue;
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{Name(id)}: steht in der Liste");
            Assert.True(ItemCatalog.RecipesFor(id).Any() || Metals.CastResult(MoldShape.Pot, Metal.CastIron) == id, $"{Name(id)}: ein Weg dorthin");
            Assert.True(ItemCatalog.OtherUses(id).Length > 0 || VariantItems.Help(id).Length > 0 || ItemRegistry.Get(id).Tool is not null, $"{Name(id)}: wozu");
            Assert.True(VariantIds.EpochOf(id) is not null, $"{Name(id)}: gehört in eine Zeit");
            Assert.True(ContentPacks.Owner(id) == ContentPacks.Of(ContentId.Epochs), $"{Name(id)}: Paket");
        }
        foreach (ushort id in VariantPages.PotIds.Concat(VariantPages.StoreIds).Concat(VariantPages.SeatIds).Concat(VariantPages.TableIds)) Assert.True(about.Contains(id), $"{Name(id)}: auf einer Seite");
    }

    /// <summary>Jedes Stück hat ein eigenes Modell aus vielen Teilen, und nichts ragt weit aus seinem Block.</summary>
    [Test]
    public static void EveryBlockHasItsOwnFineModel()
    {
        foreach (ushort first in VariantIds.Blocks)
        {
            var kind = VariantBlocks.KindAt(first)!;
            for (int i = 0; i < kind.States; i++)
            {
                ushort id = (ushort)(first + i);
                var boxes = (Models.Block(id) ?? []).Concat(Models.VariantMoving(id).SelectMany(m => m.Boxes)).ToArray();
                Assert.True(boxes.Length >= 12, $"{kind.Name} ({id}): nur {boxes.Length} Teile");
            }
        }
    }

    // ---------------- Töpfe ----------------

    [Test]
    public static void AMealKeepsItsPot()
    {
        ushort stew = Cooking.PotMeal(MealKind.MeatStew);
        var meal = new ItemStack(stew, 1, 4);
        foreach (var pot in Cookware.All)
        {
            var cooked = Clays.Like(new ItemStack(pot.Id, 1), meal);
            Assert.True(cooked.Id == stew && Cookware.Of(cooked) == pot, $"{pot.Name}: die Mahlzeit steht darin");
            Assert.True(ItemRegistry.Describe(cooked).StartsWith(pot.Name + " ") || ItemRegistry.Describe(cooked).Contains(pot.Name), $"{pot.Name}: {ItemRegistry.Describe(cooked)}");
            Assert.Equal(pot.Id, Clays.Like(cooked, new ItemStack(ItemIds.CookingPot, 1)).Id, $"{pot.Name}: leer wieder er selbst");
            Assert.True(pot.Speed > 1 && Cookware.Speed(new ItemStack(pot.Id, 1)) == pot.Speed, $"{pot.Name}: schneller als Ton");
        }
        Assert.True(Cookware.Of(meal) is null && Cookware.Speed(new ItemStack(ItemIds.CookingPot, 1)) == 1 && Cookware.Keeps(meal) == 1, "der Topf aus Ton bleibt, wie er war");
    }

    // ---------------- Kannen ----------------

    [Test]
    public static void EachCanHoldsMoreAndReachesFarther()
    {
        int last = WaterCans.FullTenths;
        foreach (ushort can in VariantPages.CanIds)
        {
            var full = WaterCans.Filled(new ItemStack(can, 1));
            Assert.True(full.Id == can + 1 && full.Data == WaterCans.Capacity(can) && full.Data > last, $"{Name(can)}: {full.Data}");
            last = full.Data;
            Assert.True(!WaterCans.HasRoom(full) && WaterCans.HasRoom(full with { Data = full.Data - 1 }), $"{Name(can)}: voll ist voll");
            Assert.Equal(can, WaterCans.Poured(full, full.Data).Id, $"{Name(can)}: leer gegossen");
            Assert.True(ItemRegistry.Describe(full).Contains($"noch {last / 10} s"), ItemRegistry.Describe(full));
        }
        Assert.True(WaterCans.Spread(VariantIds.CopperCan).Corner == 0 && WaterCans.Spread(VariantIds.TinCan).Corner > 0 && WaterCans.Spread(VariantIds.Sprayer) == (1, 1), "die Brause wird breiter");
        Assert.True(WaterCans.Poured(WaterCans.Filled(new ItemStack(WaterCans.Empty, 1)), 320).Id == WaterCans.Empty, "die Kanne aus Ton wie bisher");
    }

    // ---------------- Lager und Taschen ----------------

    [Test]
    public static void StoresDifferInRoomAndFire()
    {
        (ushort Id, int Slots, bool Burns)[] want = [(VariantIds.Amphora, 8, false), (VariantIds.BoundChest, 24, false), (VariantIds.DrawerCabinet, 30, true), (VariantIds.Locker, 36, false)];
        foreach (var (id, slots, burns) in want)
            for (int f = 0; f < 4; f++)
            {
                var kind = ContainerRules.KindOf((ushort)(id + f));
                Assert.Equal(slots, ContainerRules.SlotCount(kind), Name(id));
                Assert.Equal(burns, Blazes.Burnable((ushort)(id + f)), $"{Name(id)}: brennt");
                Assert.True(ContainerRules.IsStorage(kind) && ContainerRules.IsPlain(kind) && BlockRegistry.IsStorageNode((ushort)(id + f)) && ContainerRules.OutputSlots(kind).Count() == slots, $"{Name(id)}: ein Lager");
                Assert.Equal(Name(id), ContainerRules.Title(kind), "Titel des Fensters");
            }
    }

    [Test]
    public static void TheNewBagsStandAndCarry()
    {
        for (int i = 0; i < Bags.More.Length; i++)
        {
            var bag = Bags.More[i];
            Assert.True(Bags.Of(bag.Id) == bag && Bags.OfBlock(bag.Block) == bag && Bags.OfBlock((ushort)(bag.Block + 3)) == bag, $"{bag.Name}: Gegenstand und Block gehören zusammen");
            Assert.True(Models.Block(bag.Block) is { Count: >= 10 }, $"{bag.Name}: ein eigenes Modell");
        }
        Assert.Equal(12, Bags.Old.Length, "die alten Taschen sind geblieben");
        foreach (var old in Bags.Old) Assert.True(Bags.Of(old.Id) == old && Bags.OfBlock(old.Block) == old, old.Name);
    }

    // ---------------- Möbel, Wärme, Wasser ----------------

    [Test]
    public static void SeatsAndTablesWork()
    {
        foreach (ushort id in VariantPages.SeatIds) Assert.True(Furniture.SeatOf((ushort)(id + 2)) is { Recovery: >= 1.2 }, $"{Name(id)}: ein Sitz");
        foreach (ushort id in VariantPages.TableIds) Assert.True(Furniture.IsTable((ushort)(id + 1)) && BlockRegistry.IsSolid(id), $"{Name(id)}: ein Tisch");
        Assert.True(Blazes.Burnable(VariantIds.RockingChair) && !Blazes.Burnable(VariantIds.TripodTable), "Holz brennt, Bronze nicht");
    }

    [Test]
    public static void HeatersAndPumpCalculate()
    {
        ushort lit = Stoves.Lit(VariantIds.Brazier);
        Assert.True(Stoves.IsLit(lit) && Stoves.Of(VariantIds.Brazier) is { Pots: 1, Closed: false, HeatsHouse: false } && RoomHeat.Watts(lit) > RoomHeat.Watts(VariantIds.Brazier), "das Becken heizt, wenn es brennt");
        Assert.True(RoomSmoke.IsSmoky(VariantIds.Brazier) && !RoomSmoke.IsSmoky(Modern.With(VariantIds.FanHeater, true)), "es raucht, der Heizlüfter nicht");
        Assert.Equal(VariantBlocks.HeaterHeat, RoomHeat.Watts(Modern.With(VariantIds.FanHeater, true)), "Heizlüfter an");
        Assert.True(RoomHeat.Watts(VariantIds.FanHeater) == 0 && RoomHeat.IsHeater(VariantIds.FanHeater), "aus wärmt er nicht, zählt aber zum Raum");
        Assert.Equal(120, VariantBlocks.PumpLevel(0, 0, 100), "die Pumpe läuft voll");
        Assert.Equal(34, VariantBlocks.PumpLevel(10, 5, 6), "24 Liter die Stunde");
        Assert.True(VariantBlocks.ColumnAt(-30) == 0 && VariantBlocks.ColumnAt(50) > VariantBlocks.ColumnAt(20) && VariantBlocks.ColumnAt(99) == VariantBlocks.ColumnAt(50), "die Säule steigt und bleibt im Glas");
    }

    /// <summary>Im Gepäck ist jeder Block ein Körper, auch der Schaukelstuhl, der nur aus Bewegtem besteht.</summary>
    [Test]
    public static void EveryBlockIsABodyInTheBag()
    {
        foreach (ushort id in VariantIds.Blocks) Assert.True(Models.LookOf(id) == ItemLook.Model && Models.Item(id).VertexCount > 24 * 6, BlockRegistry.Get(id).Name);
    }

    /// <summary>Kein Gegenstand der Gruppe flimmert, und die Ruten sind auch im Kleinen sauber.</summary>
    [Test]
    public static void ItemFormsDoNotFlicker()
    {
        var bad = new List<string>();
        foreach (ushort id in VariantItems.Defs().Select(d => d.Id).Concat(VariantIds.Blocks))
        {
            var hits = FlickerTests.Pairs(Models.Item(id), []).ToList();
            if (hits.Count > 0) bad.Add($"{Name(id)} {hits.Count}: {string.Join("; ", hits.Take(2))}");
        }
        Assert.True(bad.Count == 0, "flimmernde Flächen: " + string.Join(" | ", bad));
    }

    // ---------------- Am Server ----------------

    private sealed class Game : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly GameClient A;
        public readonly BlockPos Feet;
        public readonly List<string> Chats = [];

        public Game()
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = A.StartPosition.ToBlockPos();
            Until(() => A.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -5; dz <= 5; dz++)
            for (int dx = -5; dx <= 5; dx++)
            {
                for (int dy = -4; dy < 0; dy++) blocks.Add((Feet.Offset(dx, dy, dz), BlockIds.Dirt));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Until(() => Block(Feet.Offset(5, 4, 5)) == BlockIds.Air && Block(Feet.Offset(0, -1, 0)) == BlockIds.Dirt, "Boden steht");
            Server.AirTemperatureForTest = 15;
            Server.ClearInventoryForTest("Anna");
        }

        private void Take(ClientEvent e)
        {
            if (e is ClientEvent.Chat c) Chats.Add(c.Text);
        }

        public void Until(Func<bool> condition, string what, int ms = 30000) => Assert.Eventually(condition, () => A.Poll(Take), what, ms);

        public void Ticks(int count)
        {
            long end = Server.TickForTest + count;
            Until(() => Server.TickForTest >= end, $"{count} Takte", 60000);
        }

        public ushort Block(BlockPos p) => A.World.GetBlock(p);

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Until(() => blocks.All(b => Block(b.Pos) == b.Id), "Blöcke stehen");
        }

        public void Hold(ItemStack stack)
        {
            Server.SetSlotForTest("Anna", 0, stack);
            Until(() => Assert.Placed(A.Inventory[0], stack), "im Feld");
            A.SelectSlot(0);
        }

        public void Dispose()
        {
            A.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }

    [Test]
    public static void ThePumpGivesWaterAndMoves()
    {
        using var g = new Game();
        var at = g.Feet.Offset(2, 0, 0);
        g.Hold(new ItemStack(VariantIds.HandPump, 1));
        g.A.RequestPlace(at, 2);
        g.Until(() => VariantIds.IsPump(g.Block(at)), "sie steht");
        g.Hold(new ItemStack(ItemIds.Bucket, 1));
        bool swung = false;
        g.A.UseBlock(at);
        g.Until(() => (swung |= Modern.IsOn(g.Block(at))) && g.A.Inventory[0].Id == ItemIds.BucketWater, "der Schwengel geht, der Eimer ist voll");
        g.Until(() => g.Chats.Any(c => c.Contains("Im Rohr der Pumpe stehen")), "sagt, wie viel noch da ist");
        g.Until(() => !Modern.IsOn(g.Block(at)), "und ruht wieder");
        g.Hold(new ItemStack(VariantIds.TinCan, 1));
        g.A.UseBlock(at);
        g.Until(() => g.A.Inventory[0].Id == VariantIds.TinCanFull, "auch die Blechkanne");
        // über einem Loch hält sie nicht
        g.Set((g.Feet.Offset(2, -2, 2), BlockIds.Air));
        g.Hold(new ItemStack(VariantIds.HandPump, 1));
        g.A.RequestPlace(g.Feet.Offset(2, 0, 2), 2);
        g.Until(() => g.Chats.Any(c => c.Contains("drei Blöcke tief")), "sie sagt, was ihr fehlt");
        Assert.Equal(BlockIds.Air, g.Block(g.Feet.Offset(2, 0, 2)), "nicht gesetzt");
    }

    /// <summary>Der Heizlüfter läuft mit Strom in der Kälte und ruht in der Wärme.</summary>
    [Test]
    public static void TheFanHeaterMindsTheWarmth()
    {
        using var g = new Game();
        g.Server.AirTemperatureForTest = -5;
        var at = g.Feet.Offset(2, 0, 0);
        g.Set((at, VariantIds.FanHeater));
        g.Ticks(40);
        Assert.Equal(VariantIds.FanHeater, g.Block(at), "ohne Strom bleibt er aus");
        g.Set((at.Offset(1, 0, 0), BlockIds.Battery));
        g.Server.SetBatteryForTest(at.Offset(1, 0, 0), 0.9);
        g.Until(() => Modern.IsOn(g.Block(at)), "er springt an");
        g.Server.AirTemperatureForTest = 26;
        g.Until(() => !Modern.IsOn(g.Block(at)), "es ist warm, er schaltet ab", 90000); // die Luft wird alle 30 Sekunden neu gemessen
    }

    [Test]
    public static void TheThermometerReadsTheAir()
    {
        using var g = new Game();
        var at = g.Feet.Offset(2, 1, 0);
        g.Set((at.Offset(1, 0, 0), BlockIds.Stone), (at, (ushort)(VariantIds.Thermometer + 1)));
        g.A.UseBlock(at);
        g.Until(() => g.Chats.Any(c => c.Contains("15 °C")), "es zeigt die Luft");
    }

    /// <summary>Man sitzt im Schaukelstuhl, und er schaut zum Spieler, der ihn hinstellt.</summary>
    [Test]
    public static void TheRockingChairIsASeat()
    {
        using var g = new Game();
        var at = g.Feet.Offset(2, 0, 0);
        g.Hold(new ItemStack(VariantIds.RockingChair, 1));
        g.A.RequestPlace(at, 2);
        g.Until(() => Modern.ItemOf(g.Block(at)) == VariantIds.RockingChair && g.A.Inventory[0].IsEmpty, "er steht");
        g.A.UseBlock(at);
        g.Until(() => g.A.OwnSeat is { } seat && seat.At == at, "Anna sitzt");
    }

    [Test]
    public static void TheSprayerWetsThreeByThree()
    {
        using var g = new Game();
        var mid = g.Feet.Offset(2, -1, 0);
        BlockPos[] fields = [.. from dx in new[] { -1, 0, 1 } from dz in new[] { -1, 0, 1 } select mid.Offset(dx, 0, dz)];
        const ushort soil = BlockIds.Farmland;
        g.Set([.. fields.Select(f => (f, soil))]);
        foreach (var f in fields) g.Server.SetMoistureForTest(f, 0);
        g.Hold(WaterCans.Filled(new ItemStack(VariantIds.Sprayer, 1)));
        g.Until(() =>
        {
            g.A.UseBlock(mid);
            Thread.Sleep(60);
            return fields.All(f => g.Server.SoilDetailsAt(f) is { Moisture: > 0.9 });
        }, "alle neun Felder nass");
        Assert.True(g.A.Inventory[0] is { Id: VariantIds.SprayerFull } left && left.Data < WaterCans.Capacity(VariantIds.Sprayer), "und Wasser ist verbraucht");
    }

    /// <summary>In der Amphore altert Fleisch langsamer als in der Truhe.</summary>
    [Test]
    public static void FoodKeepsLongerInTheAmphora()
    {
        using var g = new Game();
        BlockPos jar = g.Feet.Offset(2, 0, 0), chest = g.Feet.Offset(2, 0, 2);
        g.Set((jar, VariantIds.Amphora), (chest, BlockIds.Chest));
        g.Server.PutInContainerForTest(jar, 0, new ItemStack(ItemIds.RawMeat, 4));
        g.Server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.RawMeat, 4));
        int Stamp(BlockPos p) => g.Server.ContainerSlotsForTest(p)[0].Data;
        g.Until(() => Farming.IsStamped(g.Server.ContainerSlotsForTest(jar)[0]) && Farming.IsStamped(g.Server.ContainerSlotsForTest(chest)[0]), "Fleisch mit Datum");
        int inJar = Stamp(jar), inChest = Stamp(chest);
        g.Server.PassDaysForTest(0.5);
        double rate = Farming.PerishRate(15), half = 0.5 * Farming.MinutesPerDay;
        g.Until(() => Stamp(jar) - inJar >= half * (1 - rate * VariantBlocks.AmphoraKeeps) - 5, "das Datum in der Amphore rückt nach hinten");
        double jarAged = half - (Stamp(jar) - inJar), chestAged = half - (Stamp(chest) - inChest);
        Assert.True(System.Math.Abs(jarAged / chestAged - VariantBlocks.AmphoraKeeps) < 0.05, $"in der Amphore altert es {jarAged / chestAged:0.00}-mal so schnell wie in der Truhe");
    }
}
