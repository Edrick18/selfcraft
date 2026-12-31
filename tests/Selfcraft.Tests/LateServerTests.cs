using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Zweite Ausführungen (Content/Late) am laufenden Server: Anna auf einem Steinboden, dazu bei Bedarf eine Batterie, Wasser oder ein Gegner.</summary>
public static class LateServerTests
{
    private sealed class Game : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly GameClient A;
        public readonly BlockPos Feet;
        public readonly List<ClientEvent> Events = [];

        public Game()
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            Server.NoShotBreakForTest = true;
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = A.StartPosition.ToBlockPos();
            Until(() => A.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = -6; dx <= 8; dx++)
            {
                bool wall = dz is -6 or 6 || dx is -6 or 8;
                blocks.Add((Feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), wall && dy < 2 ? BlockIds.Stone : BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Until(() => A.World.GetBlock(Feet.Offset(7, 0, 5)) == BlockIds.Air && Block(Feet.Offset(0, -1, 0)) == BlockIds.Stone, "Boden steht");
            Server.AirTemperatureForTest = 15;
            Server.ClearInventoryForTest("Anna");
        }

        public void Until(Func<bool> condition, string what, int ms = 20000) => Assert.Eventually(condition, () => A.Poll(Events.Add), what, ms);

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

        public (BlockPos Foot, BlockPos Head) Bed(BlockPos foot, ushort first)
        {
            ushort id = Facings.Make(first, 0);
            var head = Sleeping.Partner(foot, id)!.Value;
            Set((foot, id), (head.Pos, head.Id));
            return (foot, head.Pos);
        }

        public void Battery(BlockPos at)
        {
            Set((at, BlockIds.Battery));
            Server.SetBatteryForTest(at, 0.9);
        }

        public bool Asleep => Server.IsSleepingForTest("Anna");

        public void Wake()
        {
            A.WakeUp();
            Until(() => !Asleep, "steht auf");
        }

        public void Dispose()
        {
            A.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }

    // ---------------- Betten ----------------

    [Test]
    public static void TheMassageBedTakesYouInWhenYouAreOnlyALittleTired()
    {
        using var g = new Game();
        var (foot, head) = g.Bed(g.Feet.Offset(2, 0, 0), LateIds.MassageBed);
        float little = (float)(LateBlocks.NapTired + Sleeping.TiredEnough) / 2;
        g.Server.SetTirednessForTest("Anna", little);
        g.A.UseBlock(foot);
        g.Ticks(10);
        Assert.True(!g.Asleep && !Modern.IsOn(g.Block(foot)), "ohne Strom ist es ein Bett wie jedes andere");
        g.Battery(head.Offset(1, 0, 0));
        g.Until(() => Modern.IsOn(g.Block(foot)) && Modern.IsOn(g.Block(head)), "die Walzen laufen");
        g.Server.SetTirednessForTest("Anna", little);
        g.A.UseBlock(foot);
        g.Until(() => g.Asleep, "ein Nickerchen");
        g.Ticks(40);
        Assert.True(g.Asleep, "und zwar in Ruhe");
        g.Wake();
        g.Server.SetTirednessForTest("Anna", (float)LateBlocks.NapTired / 2);
        g.A.UseBlock(foot);
        g.Ticks(10);
        Assert.True(!g.Asleep, "ganz wach hilft auch die Massage nicht");
    }

    [Test]
    public static void TheCapsuleClosesAndKeepsMonstersAndFrostOut()
    {
        using var g = new Game();
        var (foot, head) = g.Bed(g.Feet.Offset(2, 0, 0), LateIds.Capsule);
        g.Battery(head.Offset(1, 0, 0));
        g.Until(() => Modern.IsOn(g.Block(foot)), "Strom");
        g.Server.AirTemperatureForTest = -25;
        g.Server.SetTirednessForTest("Anna", 12);
        int foe = g.Server.SpawnWildForTest(EntityKind.Mudwalker, new Vec3d(g.Feet.X - 3.5, g.Feet.Y, g.Feet.Z + 3.5));
        g.Until(() => g.A.Entities.ContainsKey(foe), "ein Schlickgänger");
        g.A.UseBlock(foot);
        g.Until(() => g.Asleep, "sie schläft trotz Frost und Monster ein");
        g.Until(() => LateBlocks.IsClosed(g.Block(foot)) && LateBlocks.IsClosed(g.Block(head)), "die Haube ist zu");
        float life = g.A.Stats!.Health;
        g.Ticks(120);
        Assert.True(g.Asleep && g.A.Stats!.Health >= life - 0.01f, $"nichts weckt oder verletzt sie: {life} → {g.A.Stats!.Health}");
        g.Wake();
        g.Until(() => !LateBlocks.IsClosed(g.Block(foot)), "sie steht auf, die Haube geht auf");
    }

    [Test]
    public static void TheMattressFloatsOnStillWater()
    {
        using var g = new Game();
        g.Set([.. from dx in new[] { 1, 2, 3 } from dz in new[] { -3, -2, -1, 0, 1 } select (g.Feet.Offset(dx, -1, dz), BlockIds.Water)]);
        g.Hold(new ItemStack(LateIds.AirMattress, 1));
        g.A.UseBlock(g.Feet.Offset(2, -1, 0)); // aufs Wasser gezielt
        g.Until(() => LateBlocks.IsBed(g.Block(g.Feet.Offset(2, 0, 0))) && g.A.Inventory[0].IsEmpty, "sie liegt auf dem Wasser");
        var foot = g.Feet.Offset(2, 0, 0);
        g.Server.SetTirednessForTest("Anna", 12);
        g.A.UseBlock(foot);
        g.Until(() => g.Asleep, "und trägt");
        g.Wake();
        Assert.Equal(BlockIds.Water, g.Block(g.Feet.Offset(2, -1, 0)), "das Wasser ist noch da");
        // ein gewöhnlicher Schlafsack hält auf Wasser nicht
        g.Hold(new ItemStack(LateIds.BivouacTent, 1));
        g.A.UseBlock(g.Feet.Offset(1, -1, 1));
        g.Ticks(10);
        Assert.True(!g.A.Inventory[0].IsEmpty && g.Block(g.Feet.Offset(1, 0, 1)) == BlockIds.Air, "das Zelt nicht");
    }

    // ---------------- Farbe und Leuchter ----------------

    [Test]
    public static void GlowPaintSticksToAnyFaceAndFallsWithItsWall()
    {
        using var g = new Game();
        var wall = g.Feet.Offset(2, 1, 0);
        g.Set((wall, BlockIds.Dirt), (wall.Offset(0, -1, 0), BlockIds.Stone));
        g.Hold(new ItemStack(LateIds.GlowPaint, 4));
        var spot = wall.Offset(-1, 0, 0);
        g.A.RequestPlace(spot, 1); // die Seite nach −X
        g.Until(() => LateIds.IsPaint(g.Block(spot)), "ein Fleck an der Wand");
        Assert.Equal(wall, LateBlocks.PaintedOn(spot, g.Block(spot)), "er sitzt an der angeklickten Wand");
        Assert.True(BlockRegistry.Get(g.Block(spot)).LightEmission > 0 && !BlockRegistry.IsSolid(g.Block(spot)), "leuchtet und hält niemanden auf");
        g.Until(() => g.A.Inventory[0].Count == 3, "eine Farbe verbraucht");
        g.Hold(ItemStack.Empty);
        g.A.RequestBreak(wall);
        g.Until(() => g.Block(wall) == BlockIds.Air, "die Wand ist weg", 40000);
        g.Until(() => g.Block(spot) == BlockIds.Air, "und die Farbe mit ihr");
    }

    [Test]
    public static void TheCandlestickIsLitAndSnuffedByHand()
    {
        using var g = new Game();
        var at = g.Feet.Offset(2, 0, 0);
        g.Set((at, LateIds.Candlestick));
        g.A.UseBlock(at);
        g.Until(() => g.Block(at) == LateIds.CandlestickLit, "brennt");
        Assert.True(BlockRegistry.Get(LateIds.CandlestickLit).LightEmission == LateBlocks.CandleLight && BlockRegistry.Get(LateIds.Candlestick).LightEmission == 0, "nur dann mit Licht");
        g.A.UseBlock(at);
        g.Until(() => g.Block(at) == LateIds.Candlestick, "und wieder aus");
    }

    // ---------------- Waffen ----------------

    [Test]
    public static void TheBatonStunsOnceAndThenOnlyHits()
    {
        using var g = new Game();
        g.Hold(new ItemStack(LateIds.StunBaton, 1));
        g.A.SendMove(new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z + 0.5), -MathF.PI / 2, 0);
        int foe = g.Server.SpawnWildForTest(EntityKind.Mudwalker, new Vec3d(g.Feet.X + 2.3, g.Feet.Y, g.Feet.Z + 0.5));
        g.Until(() => g.A.Entities.ContainsKey(foe), "ein Schlickgänger");
        float before = g.Server.CreatureStateForTest(foe)!.Value.Health;
        g.A.Attack(foe);
        g.Until(() => g.Server.StunForTest(foe) > 1, "er steht gelähmt da");
        Assert.True(g.Server.CreatureStateForTest(foe)!.Value.Health < before, "und hat auch etwas abbekommen");
        g.Until(() => g.A.Inventory[0].Data == 1, "ein Treffer Ladung");
        g.Until(() => g.Server.StunForTest(foe) <= 0.05, "nach einer Weile kommt er zu sich");
        g.A.SendMove(g.Server.CreatureStateForTest(foe) is { } st ? new Vec3d(st.Position.X - 1.5, g.Feet.Y, st.Position.Z) : default, -MathF.PI / 2, 0);
        g.Ticks(12);
        g.A.Attack(foe);
        g.Ticks(4);
        Assert.True(g.Server.StunForTest(foe) < 1, "so kurz danach lähmt der Strom nicht noch einmal");
    }

    [Test]
    public static void TheMacheteClearsWhatStandsBeside()
    {
        using var g = new Game();
        var hit = g.Feet.Offset(2, 1, 0);
        BlockPos[] leaves = [.. from dx in new[] { 2, 3 } from dy in new[] { 0, 1 } from dz in new[] { -1, 0, 1 } select g.Feet.Offset(dx, dy, dz)];
        var stone = g.Feet.Offset(2, 2, 0);
        g.Set([.. leaves.Select(p => (p, BlockIds.Leaves)), (stone, BlockIds.Stone)]);
        g.Hold(new ItemStack(LateIds.Machete, 1));
        g.A.RequestBreak(hit);
        g.Until(() => leaves.Count(p => g.Block(p) == BlockIds.Air) == 1 + LateWeapons.MacheteSweep, "ein Hieb räumt sieben Laubblöcke", 30000);
        g.Ticks(10);
        Assert.Equal(1 + LateWeapons.MacheteSweep, leaves.Count(p => g.Block(p) == BlockIds.Air), "nicht mehr");
        Assert.Equal(BlockIds.Stone, g.Block(stone), "Stein bleibt stehen");
        g.Until(() => g.A.Inventory[0].Data == 1 + LateWeapons.MacheteSweep, "jeder Block nutzt sie ab");
    }

    // ---------------- Boote ----------------

    [Test]
    public static void TheHovercraftDrivesFromTheShoreOntoTheLake()
    {
        using var g = new BoatServerTests.Game();
        int id = g.Server.SpawnBoatForTest(BoatKind.Hover, g.On(0, 0) with { Y = g.Feet.Y + 0.15 }, 0);
        g.Until(() => g.A.Boats.ContainsKey(id), "es steht am Ufer");
        g.Server.SetBoatFuelForTest(id, 0.9);
        g.Until(() => g.A.Boats[id].Power > 0, "geladen");
        g.Stand(x: 2, z: 0);
        var boat = g.Board(id);
        g.Until(() => boat.Hovering && g.Boat().Position.Y > g.Feet.Y + 0.08, "das Gebläse hebt es vom Stein");
        double fuel = g.Server.BoatEngineForTest(id)!.Fuel;
        g.Ticks(40);
        Assert.True(g.Server.BoatEngineForTest(id)!.Fuel < fuel, "auch im Stand kostet das Schweben Strom");
        g.WishA = new HelmWish(1, 0);
        g.Until(() => g.Boat().Position.Z < g.Feet.Z - 14, "vom Ufer aufs Wasser");
        double y = g.Boat().Position.Y;
        Assert.True(System.Math.Abs(y - g.Surface - BoatBody.CushionRise) < 0.15, $"und schwebt dort weiter ({y - g.Surface:0.00} über der Fläche)");
        g.WishA = default;
        g.Server.SetBoatFuelForTest(id, 0);
        g.Until(() => g.Boat().Position.Y < g.Surface, "leer sinkt es aufs Wasser und schwimmt");
    }

    [Test]
    public static void TheRubberBoatIsReadyAtOnceAndGoesBackIntoTheBag()
    {
        using var g = new BoatServerTests.Game();
        g.Stand();
        g.Hold(new ItemStack(LateIds.RubberBoat, 1));
        g.A.UseBlock(g.Feet.Offset(0, -1, -4));
        g.Until(() => g.A.Boats.Count == 1 && g.A.Inventory[0].IsEmpty, "es liegt auf dem Wasser");
        Assert.True(g.A.Boats.Values.Single().Finished, "ohne Bauen fertig");
        g.A.Attack(g.Boat().Id);
        g.Until(() => g.A.Boats.Count == 0 && g.Count(LateIds.RubberBoat) == 1, "und lässt sich wieder einpacken");
    }
}
