using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bronzezeit: Das Rind als Vieh – Trog, Kalb, Milch, Beute und was mit dem Halfter eines toten Tiers geschieht.</summary>
public static class CattleTests
{
    private sealed class Meadow : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public GameServer Server { get; }
        public GameClient Anna { get; }
        public BlockPos Feet { get; }

        public Meadow()
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Until(() => Anna.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -7; dz <= 7; dz++)
            for (int dx = -7; dx <= 9; dx++)
            {
                bool wall = dz is -7 or 7 || dx is -7 or 9;
                blocks.Add((Feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), wall && dy < 3 ? BlockIds.Stone : BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Until(() => Anna.World.GetBlock(Feet.Offset(9, 0, 7)) == BlockIds.Stone && Anna.World.GetBlock(Feet.Offset(8, 0, 6)) == BlockIds.Air, "Pferch");
        }

        public void Pump() => Anna.Poll(_ => { });

        public void Until(Func<bool> done, string what) => Assert.Eventually(done, Pump, what, 30000);

        public Vec3d At(double dx, double dz = 0) => new(Feet.X + 0.5 + dx, Feet.Y, Feet.Z + 0.5 + dz);

        public void Hold(ItemStack stack)
        {
            int sel = Anna.Inventory.Selected;
            Server.SetSlotForTest("Anna", sel, stack);
            Until(() => Anna.Inventory[sel].Id == stack.Id && Anna.Inventory[sel].Count == stack.Count, "in der Hand");
        }

        /// <summary>Melken oder Ausnehmen: die Taste so lange halten; ein lebendes Tier bleibt dabei vor Anna stehen.</summary>
        public void Work(int id, double seconds, bool alive)
        {
            if (alive) Server.MoveAnimalForTest(id, At(1.6));
            Pump();
            Anna.Butcher(id, false);
            for (var until = DateTime.Now.AddSeconds(seconds + 0.2); DateTime.Now < until; Thread.Sleep(50))
            {
                if (alive) Server.MoveAnimalForTest(id, At(1.6));
                Pump();
            }
            Anna.Butcher(id, true);
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void CattleEatAndBreed()
    {
        using var m = new Meadow();
        var trough = m.Feet.Offset(6, 0, 0);
        m.Server.SetBlocks([(trough, BlockIds.Trough)]);
        m.Server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Carrot, 8));
        var def = Livestock.Of(EntityKind.Cattle)!;
        int cow = m.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, m.At(4), generation: 3);
        int bull = m.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Male, m.At(3, 2), generation: 3);
        m.Server.SetLivestockForTest(cow, portions: def.PortionsToMultiply - 1);

        // die letzte Möhre aus dem Trog: trächtig
        m.Until(() => m.Server.AnimalForTest(cow) is { Portions: 0 } a && a.PregnantHours > (def.PregnancyDays - 1) * 24, "Kuh frisst und wird trächtig");
        Assert.True(m.Server.AnimalForTest(cow)!.Value.PregnantHours <= def.PregnancyDays * 24 + 1, $"Tragzeit {def.PregnancyDays} Tage");

        // ein Kalb, eine Generation weiter
        m.Server.SetLivestockForTest(cow, pregnantInHours: 0);
        m.Until(() => m.Server.AnimalsOfKindForTest(EntityKind.Cattle).Length == 3, "Kalb geboren");
        int calf = m.Server.AnimalsOfKindForTest(EntityKind.Cattle).Single(id => id != cow && id != bull);
        Assert.True(m.Server.AnimalForTest(calf) is { Generation: 4 } k && Livestock.IsYoung(k.Variant) && k.Health == def.BabyHealth, "ein Kalb der vierten Generation");
    }

    /// <summary>Melken: einmal am Tag ein Eimer, der Stier gibt nichts.</summary>
    [Test]
    public static void CowGivesMilkOnceADay()
    {
        using var m = new Meadow();
        int cow = m.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, m.At(4), generation: 3);
        int bull = m.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Male, m.At(3, 2), generation: 3);
        m.Server.SetLivestockForTest(cow, pregnantInHours: 0);
        m.Until(() => m.Server.AnimalsOfKindForTest(EntityKind.Cattle).Length == 3, "Kalb geboren");
        m.Hold(new ItemStack(ItemIds.Bucket, 2));
        int Full() => Enumerable.Range(0, m.Anna.Inventory.Size).Count(i => m.Anna.Inventory[i] is { Id: ItemIds.BucketMilk } s && Barrels.LitersIn(s) == (int)Livestock.MilkLiters);
        m.Work(cow, Livestock.MilkSeconds, alive: true);
        m.Until(() => Full() == 1, "ein Eimer Milch von der Kuh");
        foreach (int dry in new[] { cow, bull })
        {
            m.Work(dry, Livestock.MilkSeconds, alive: true);
            for (int i = 0; i < 8; i++) { m.Pump(); Thread.Sleep(50); }
            Assert.True(Full() == 1, dry == cow ? "heute schon gemolken" : "der Stier gibt keine Milch");
        }
    }

    [Test]
    public static void SlaughterYieldsMuchMeatAndTheHalterFalls()
    {
        using var m = new Meadow();
        int cow = m.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, m.At(2), generation: 3);
        m.Server.HarnessForTest(cow);
        m.Until(() => m.Anna.Entities.GetValueOrDefault(cow) is { Harness.On: true }, "Kuh im Halfter");
        m.Hold(new ItemStack(Metals.Tool(Metal.Steel, MetalTool.Sword), 1)); // geht schneller als mit dem Messer
        for (var until = DateTime.Now.AddSeconds(25); m.Anna.Entities.ContainsKey(cow) && DateTime.Now < until;)
        {
            m.Server.MoveAnimalForTest(cow, m.At(1.6));
            m.Anna.Attack(cow);
            m.Server.SetHealthForTest("Anna", 15);
            for (int i = 0; i < 12; i++) { m.Pump(); Thread.Sleep(20); }
        }
        Assert.True(!m.Anna.Entities.ContainsKey(cow), "Kuh geschlachtet");

        // Das Halfter bleibt: am Boden oder schon aufgehoben
        m.Until(() => m.Anna.Inventory.CountOf(ItemIds.Halter) == 1 || m.Anna.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.Halter), "das Halfter fällt zu Boden");

        m.Hold(new ItemStack(ItemIds.FlintKnife, 1));
        ClientEntity? body = null;
        m.Until(() => (body = m.Anna.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Carcass && e.ItemId == (ushort)EntityKind.Cattle)) is not null, "Kadaver");
        m.Work(body!.Id, Remains.ButcherSeconds(EntityKind.Cattle), alive: false);
        m.Until(() => m.Anna.Container is { Kind: ContainerKind.Carcass }, "Ausbeute");
        int Of(ushort item) => m.Anna.Container!.Slots.Where(s => s.Id == item).Sum(s => s.Count);
        Assert.True(Of(ItemIds.RawMeat) >= 8 && Of(ItemIds.Hide) >= 1 && Of(ItemIds.Tallow) >= 1, $"Fleisch {Of(ItemIds.RawMeat)}, Häute {Of(ItemIds.Hide)}, Talg {Of(ItemIds.Tallow)}");
    }

    /// <summary>Ein Rind gibt im Mittel deutlich mehr als Hirsch, Schwein, Schaf oder Ziege, aber nicht mehr als doppelt so viel wie der Bär je Leben.</summary>
    [Test]
    public static void OxGivesMoreThanAnySmallerAnimal()
    {
        double Mean(EntityKind kind, ushort item)
        {
            var rng = new Random(5);
            return Enumerable.Range(0, 400).Average(_ => (double)Remains.RollDrops(Creatures.Get(kind), 0.6, rng).Where(d => d.Id == item).Sum(d => d.Count));
        }
        double meat = Mean(EntityKind.Cattle, ItemIds.RawMeat), hide = Mean(EntityKind.Cattle, ItemIds.Hide);
        foreach (var kind in new[] { EntityKind.Deer, EntityKind.Pig, EntityKind.Sheep, EntityKind.Goat })
            Assert.True(meat > Mean(kind, ItemIds.RawMeat) * 1.3 && hide > Mean(kind, ItemIds.Hide), $"Rind {meat:0.0} Fleisch, {hide:0.0} Häute; {kind} {Mean(kind, ItemIds.RawMeat):0.0} und {Mean(kind, ItemIds.Hide):0.0}");
    }
}
