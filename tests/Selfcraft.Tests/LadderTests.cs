using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Leitern: Halt-Regeln, Klettern mit der echten Körperphysik, Setzen, Verlängern und Herunterfallen auf dem Server.</summary>
public static class LadderTests
{
    private const int East = 1;
    private const double Dt = 1.0 / 60;
    private const float LookEast = -MathF.PI / 2;

    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
        public void Set(int x, int y, int z, ushort id) => Map[new BlockPos(x, y, z)] = id;
    }

    /// <summary>Boden (Oberkante y = 0); mit <paramref name="wall"/> Blöcken Höhe eine Terrasse ab x = 3 nach Osten.</summary>
    private static Blocks World(int wall)
    {
        var w = new Blocks();
        for (int x = -6; x <= 12; x++)
        for (int z = -4; z <= 4; z++)
        {
            for (int y = -3; y <= -1; y++) w.Set(x, y, z, BlockIds.Stone);
            if (x >= 3)
                for (int y = 0; y < wall; y++) w.Set(x, y, z, BlockIds.Stone);
        }
        return w;
    }

    private static void Column(Blocks w, LadderKind kind, int from, int to)
    {
        for (int y = from; y <= to; y++) w.Set(2, y, 0, Ladders.Make(kind, East));
    }

    private static PlayerBody Body(double x, double y, float yaw = LookEast) => new() { Position = new Vec3d(x, y, 0.5), Yaw = yaw };

    private static void Run(Blocks w, PlayerBody body, MoveInput input, double seconds)
    {
        for (int i = 0; i < seconds / Dt; i++) body.Step(w, input, Dt);
    }

    private static readonly MoveInput Forward = new(1, 0, false, false, false);
    private static readonly MoveInput Back = new(-1, 0, false, false, false);
    private static readonly MoveInput Idle = new(0, 0, false, false, false);
    private static readonly MoveInput Sneaking = new(0, 0, false, false, true);
    private static readonly MoveInput Jumping = new(0, 0, true, false, false);

    private static LadderKind[] AllKinds => [LadderKind.Stick, LadderKind.Wood, LadderKind.Rope, LadderKind.Iron];

    [Test]
    public static void EveryLadderIsAnItemWithModelRecipeAndIcon()
    {
        foreach (var kind in AllKinds)
        {
            ushort item = Ladders.ItemOf(kind);
            var def = BlockRegistry.Get(item);
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == item), $"{def.Name} steht im Katalog");
            Assert.True(Recipes.All.Count(r => r.Output.Id == item) == 1 && Recipes.All.First(r => r.Output.Id == item).Output.Count == 3, $"{def.Name}: ein Rezept, drei Stück");
            for (int facing = 0; facing < 4; facing++)
            {
                ushort id = Ladders.Make(kind, facing);
                var d = BlockRegistry.Get(id);
                Assert.True(!d.Solid && d.Drop == item && d.Name == def.Name, $"{def.Name}: nicht fest, gibt sich selbst her");
                Assert.True(Facings.Has(id) && Facings.Base(id) == item && Facings.Of(id) == facing, $"{def.Name}: Richtung {facing}");
                var (x0, y0, z0, x1, y1, z1) = Ladders.Box(facing);
                foreach (var b in Models.Block(id)!)
                    Assert.True(b.X0 >= x0 - 0.01 && b.X1 <= x1 + 0.01 && b.Y0 >= y0 - 0.8 && b.Y1 <= y1 + 0.01 && b.Z0 >= z0 - 0.01 && b.Z1 <= z1 + 0.01,
                        $"{def.Name} Richtung {facing}: Modell passt in den Kasten ({b.X0},{b.Y0},{b.Z0})–({b.X1},{b.Y1},{b.Z1})");
            }
            var recipe = Recipes.All.First(r => r.Output.Id == item);
            Assert.True(recipe.Cells.Length == recipe.Inputs.Length, $"{def.Name}: Form des Rezepts passt");
            foreach (var b in Models.Block(item)!) // Flächen der Leiter sind deckend, keine Gegenstandsbilder mit Löchern
            {
                var face = TextureAtlas.BuildGridRgba(b.Tile);
                for (int i = 3; i < face.Length; i += 4) Assert.True(face[i] == 255, $"{def.Name}: Kachel {b.Tile} hat durchsichtige Punkte");
            }
            var held = Models.Item(item);
            var min = new[] { 9f, 9f, 9f };
            var max = new[] { -9f, -9f, -9f };
            for (int i = 0; i < held.VertexCount * 3; i++)
            {
                min[i % 3] = MathF.Min(min[i % 3], held.Positions[i]);
                max[i % 3] = MathF.Max(max[i % 3], held.Positions[i]);
            }
            Assert.True(min.All(v => v >= -0.6f) && max.All(v => v <= 0.6f) && max[2] - min[2] < 0.25f && System.Math.Abs(max[2] + min[2]) < 0.2f,
                $"{def.Name} in der Hand: flach in der Mitte, ({string.Join(" ", min)})–({string.Join(" ", max)})");
            var icon = TextureAtlas.BuildGridRgba(def.ItemTile);
            int covered = 0;
            for (int i = 3; i < icon.Length; i += 4)
                if (icon[i] >= 128) covered++;
            Assert.True(covered > 40 && covered < 220, $"{def.Name}: Symbol ist eine Leiter mit Lücken ({covered} Punkte)");
        }
        Assert.Equal((ushort)677, BlockIds.StickLadder, "erste Leiterkennung");
        Assert.True(Ladders.Speed(LadderKind.Stick) < Ladders.Speed(LadderKind.Rope) && Ladders.Speed(LadderKind.Rope) < Ladders.Speed(LadderKind.Wood)
                    && Ladders.Speed(LadderKind.Wood) < Ladders.Speed(LadderKind.Iron), "bessere Leitern sind schneller");
    }

    [Test]
    public static void SupportDependsOnTheKind()
    {
        var w = World(0);
        foreach (var kind in AllKinds)
        {
            Assert.True(Ladders.Holds(w, new BlockPos(2, 0, 0), kind, East) == Ladders.Stands(kind), $"{kind} auf dem Boden ohne Wand");
            Assert.True(!Ladders.Holds(w, new BlockPos(2, 3, 0), kind, East), $"{kind} frei in der Luft");
        }
        w.Set(2, 6, 0, BlockIds.Stone); // Decke
        foreach (var kind in AllKinds) Assert.True(Ladders.Holds(w, new BlockPos(2, 5, 0), kind, East) == Ladders.Hangs(kind), $"{kind} unter der Decke");
        w.Set(3, 3, 0, BlockIds.Stone); // ein Block Wand in Höhe 3
        foreach (var kind in AllKinds) Assert.True(Ladders.Holds(w, new BlockPos(2, 3, 0), kind, East), $"{kind} an der Wand");
        // Sprossen tragen weiter: stehende nach oben, hängende nach unten, nicht andersherum
        w.Set(2, 3, 0, Ladders.Make(LadderKind.Wood, East));
        Assert.True(Ladders.Holds(w, new BlockPos(2, 4, 0), LadderKind.Wood, East), "Holzleiter steht auf der Sprosse an der Wand");
        Assert.True(!Ladders.Holds(w, new BlockPos(2, 2, 0), LadderKind.Wood, East), "Holzleiter hängt nicht darunter");
        w.Set(2, 3, 0, Ladders.Make(LadderKind.Rope, East));
        Assert.True(Ladders.Holds(w, new BlockPos(2, 2, 0), LadderKind.Rope, East), "Seilleiter hängt darunter");
        Assert.True(!Ladders.Holds(w, new BlockPos(2, 4, 0), LadderKind.Rope, East), "Seilleiter steht nicht darauf");
        Assert.True(!Ladders.Holds(w, new BlockPos(2, 2, 0), LadderKind.Rope, 3), "andere Richtung trägt nicht");
    }

    [Test]
    public static void WalkingIntoTheLadderClimbsOntoTheWall()
    {
        foreach (var kind in AllKinds)
        {
            var w = World(5);
            Column(w, kind, 0, 4);
            var body = Body(0.5, 0);
            double? at1 = null, at4 = null;
            double t = 0;
            for (int i = 0; i < 60 * 8 && !(body.Position.Y > 4.99 && body.Position.X > 3.2 && body.OnGround); i++, t += Dt)
            {
                body.Step(w, Forward, Dt);
                if (at1 is null && body.Position.Y >= 1) at1 = t;
                if (at4 is null && body.Position.Y >= 4) at4 = t;
            }
            Assert.True(body.Position.X > 3.2 && System.Math.Abs(body.Position.Y - 5) < 0.02 && body.OnGround,
                $"{kind}: oben auf der Terrasse ({body.Position.X:0.00} / {body.Position.Y:0.00})");
            double speed = 3 / (at4!.Value - at1!.Value);
            Assert.True(System.Math.Abs(speed - Ladders.Speed(kind)) < 0.12, $"{kind}: steigt mit {speed:0.00} Blöcken je Sekunde");
        }
    }

    [Test]
    public static void TheLadderHasAThinBody()
    {
        var w = World(5);
        Column(w, LadderKind.Wood, 0, 4);
        var body = Body(0.5, 0);
        Run(w, body, Forward, 0.6);
        // Vintage Story: 3 Sechzehntel dick an der Wand, davor steigt man
        Assert.True(body.Position.X <= 3 - Ladders.Depth / 16.0 - PlayerBody.HalfWidth + 1e-6, $"nicht in die Sprossen ({body.Position.X:0.000})");
        var above = Body(2.69, 6);
        above.Yaw = LookEast;
        Run(w, above, Idle, 1);
        Assert.True(above.OnGround && System.Math.Abs(above.Position.Y - 5) < 0.01, $"oben auf der Leiter steht man ({above.Position.Y:0.00})");
        Assert.True(PlayerBody.InWayOf(new Vec3d(2.75, 0, 0.5), new BlockPos(2, 0, 0), Ladders.Make(LadderKind.Wood, East))
                    && !PlayerBody.InWayOf(new Vec3d(2.4, 0, 0.5), new BlockPos(2, 0, 0), Ladders.Make(LadderKind.Wood, East)), "setzen darf man sie auch ins eigene Feld");
    }

    [Test]
    public static void HoldingSneakingAndJumping()
    {
        var w = World(6);
        Column(w, LadderKind.Wood, 0, 5);
        var body = Body(2.6, 3);
        Run(w, body, Idle, 2);
        Assert.True(System.Math.Abs(body.Position.Y - 3) < 0.05 && body.OnLadder, $"ohne Eingabe hält man sich fest ({body.Position.Y:0.00})");
        Run(w, body, Sneaking, 0.5);
        Assert.True(System.Math.Abs(body.Position.Y - (3 - 0.5 * Ladders.Speed(LadderKind.Wood))) < 0.1, $"schleichen klettert hinab ({body.Position.Y:0.00})");
        Run(w, body, Sneaking, 2);
        Assert.True(body.OnGround && System.Math.Abs(body.Position.Y) < 0.01, "unten angekommen");
        Run(w, body, Jumping, 0.5);
        Assert.True(System.Math.Abs(body.Position.Y - 0.5 * 1.15 * Ladders.Speed(LadderKind.Wood)) < 0.15, $"springen steigt etwas schneller ({body.Position.Y:0.00})");
    }

    [Test]
    public static void ComingFromAboveIsSafeAndSlow()
    {
        foreach (bool sneak in new[] { true, false })
        {
            var w = World(5);
            Column(w, LadderKind.Wood, 0, 4);
            var body = Body(3.6, 5);
            Run(w, body, Idle, 0.3);
            var back = sneak ? Back with { Sneak = true } : Back;
            double fastest = 0;
            for (int i = 0; i < 90; i++)
            {
                body.Step(w, body.Position.X > 2.6 ? back : sneak ? Sneaking : Idle, Dt);
                fastest = System.Math.Min(fastest, body.Velocity.Y);
            }
            Assert.True(body.Position.X < 3 && body.OnLadder, $"über die Kante auf die Leiter ({body.Position.X:0.00})");
            Assert.True(fastest > -Ladders.Speed(LadderKind.Wood) - 1.5, $"kein freier Fall ({fastest:0.00})");
            Run(w, body, Sneaking, 4);
            Assert.True(body.OnGround && body.Position.Y < 0.01, "hinabgeklettert");
        }
    }

    [Test]
    public static void HangingRopeLadderStopsYouAndCanBeClimbed()
    {
        var w = World(0);
        w.Set(2, 7, 0, BlockIds.Stone);
        Column(w, LadderKind.Rope, 0, 6);
        var body = Body(0.5, 0);
        Run(w, body, Forward, 1.2);
        Assert.True(body.Position.X < 2.71 && body.Position.Y > 0.5, $"man geht nicht hindurch, sondern steigt ({body.Position.X:0.00} / {body.Position.Y:0.00})");
        Run(w, body, Forward, 6);
        Assert.True(body.Position.X < 2.71 && body.Position.Y > 5, $"bis unter die Decke ({body.Position.Y:0.00})");
        // zur anderen Seite hinausgehen: nichts hält, man fällt
        body.Yaw = System.Math.PI / 2;
        Run(w, body, Forward, 3);
        Assert.True(body.OnGround && body.Position.Y < 0.01 && body.Position.X < 2, "heruntergefallen");
    }

    [Test]
    public static void ALadderCatchesAFall()
    {
        var w = World(12);
        Column(w, LadderKind.Stick, 0, 11);
        var body = Body(2.6, 9);
        body.Velocity = new Vec3d(0, -14, 0);
        Run(w, body, Idle, 0.5);
        Assert.True(body.Position.Y > 8.9 && body.Velocity.Y == 0, $"gefangen ({body.Position.Y:0.00})");
    }

    /// <summary>Wie das Spiel bei 10 Bildern je Sekunde rechnet: 0,1 s in Scheiben zu höchstens 1/60 s. Der Rest von rund 2e-17 s darf den Boden nicht wegnehmen.</summary>
    [Test]
    public static void SlowFramesKeepYouOnTheGround()
    {
        var w = World(0);
        var body = Body(0.5, 0);
        for (int frame = 0; frame < 5; frame++)
            for (double dt = 0.1; dt > 0;)
            {
                double step = System.Math.Min(dt, Dt);
                body.Step(w, Idle, step);
                dt -= step;
            }
        Assert.True(body.OnGround, "steht nach dem Bild noch auf dem Boden");
    }

    // ---------------- Auf dem Server ----------------

    private sealed class Rig : IDisposable
    {
        public readonly string Dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly GameClient Client;
        public readonly BlockPos O;
        public readonly List<string> Chats = new();

        public Rig()
        {
            Server = new GameServer(MechanicsTests.Options(Dir));
            Server.Start();
            Client = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            O = MechanicsTests.Area(Client, Pump).Offset(0, 0, 2);
        }

        public void Pump() => Client.Poll(e => { if (e is ClientEvent.Chat c) Chats.Add(c.Text); });

        public void Build(params (BlockPos Pos, ushort Id)[] parts)
        {
            Assert.Eventually(() => parts.All(p => Client.World.HasChunk(p.Pos.Chunk)), Pump, "Chunks geladen");
            Server.SetBlocks(parts);
            Assert.Eventually(() => parts.All(p => Client.World.GetBlock(p.Pos) == p.Id), Pump, "Bauteile stehen beim Spieler");
        }

        /// <summary>Anna steht bei <paramref name="at"/>, blickt nach Osten und hält <paramref name="count"/> Leitern der Art.</summary>
        public void Equip(Vec3d at, LadderKind kind, int count)
        {
            Server.ClearInventoryForTest("Anna");
            Server.SetSlotForTest("Anna", 0, new ItemStack(Ladders.ItemOf(kind), count));
            Client.SelectSlot(0);
            Client.SendMove(at, LookEast, 0);
            Assert.Eventually(() => Client.Inventory[0].Id == Ladders.ItemOf(kind) && Client.Inventory[0].Count == count, Pump, "Leitern in der Hand");
        }

        public void Wait(double seconds)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds) { Pump(); Thread.Sleep(10); }
        }

        public void Dispose()
        {
            Client.Dispose();
            Server.Dispose();
            try { Directory.Delete(Dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static Vec3d At(BlockPos p) => new(p.X + 0.5, p.Y, p.Z + 0.5);

    [Test]
    public static void PlacingExtendingAndBreakingTheWall()
    {
        using var rig = new Rig();
        var o = rig.O;
        var parts = new List<(BlockPos, ushort)>();
        for (int x = 0; x <= 3; x++) parts.Add((o.Offset(x, -1, 0), BlockIds.Stone));
        for (int y = 0; y <= 2; y++) parts.Add((o.Offset(3, y, 0), BlockIds.Stone));
        rig.Build([.. parts]);
        rig.Equip(At(o), LadderKind.Wood, 6);

        ushort east = Ladders.Make(LadderKind.Wood, East);
        rig.Client.RequestPlace(o.Offset(2, 0, 0));
        Assert.Eventually(() => rig.Client.World.GetBlock(o.Offset(2, 0, 0)) == east && rig.Client.Inventory[0].Count == 5, rig.Pump, "Leiter an der Wand");
        // Leiter auf Leiter: wächst nach oben, auch über die Wand hinaus
        for (int y = 1; y <= 4; y++)
        {
            rig.Client.UseBlock(o.Offset(2, 0, 0));
            int height = y;
            Assert.Eventually(() => rig.Client.World.GetBlock(o.Offset(2, height, 0)) == east && rig.Client.Inventory[0].Count == 5 - height, rig.Pump, $"Sprosse in Höhe {height}");
        }

        // Wand weg: die Leiter steht noch auf dem Boden
        rig.Server.SetBlocks((o.Offset(3, 0, 0), BlockIds.Air), (o.Offset(3, 1, 0), BlockIds.Air), (o.Offset(3, 2, 0), BlockIds.Air));
        rig.Wait(0.5);
        Assert.True(Enumerable.Range(0, 5).All(y => rig.Client.World.GetBlock(o.Offset(2, y, 0)) == east), "steht auf sich selbst");
        // Boden weg: alles fällt herunter und liegt als fünf Gegenstände da
        rig.Server.SetBlocks((o.Offset(2, -1, 0), BlockIds.Air));
        Assert.Eventually(() => Enumerable.Range(0, 5).All(y => rig.Client.World.GetBlock(o.Offset(2, y, 0)) == BlockIds.Air), rig.Pump, "ohne Halt heruntergefallen");
        Assert.Eventually(() => rig.Server.LooseItemCount(BlockIds.WoodLadder) + rig.Client.Inventory.CountOf(BlockIds.WoodLadder) == 6, rig.Pump, "keine Leiter geht verloren");
    }

    [Test]
    public static void RopeLadderHangsDownAndFallsWithItsCeiling()
    {
        using var rig = new Rig();
        var o = rig.O;
        rig.Build((o.Offset(0, -1, 0), BlockIds.Stone), (o.Offset(1, -1, 0), BlockIds.Stone), (o.Offset(2, -1, 0), BlockIds.Stone), (o.Offset(2, 4, 0), BlockIds.Stone));
        rig.Equip(At(o), LadderKind.Rope, 8);

        // auf dem Boden ohne Wand und Decke: nein
        rig.Client.RequestPlace(o.Offset(1, 0, 0));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Seilleiter")), rig.Pump, "der Server sagt, warum nicht");
        Assert.True(rig.Client.World.GetBlock(o.Offset(1, 0, 0)) == BlockIds.Air && rig.Client.Inventory[0].Count == 8, "nichts gesetzt, nichts verbraucht");

        rig.Client.RequestPlace(o.Offset(2, 3, 0));
        Assert.Eventually(() => Ladders.Is(rig.Client.World.GetBlock(o.Offset(2, 3, 0))), rig.Pump, "hängt unter der Decke");
        ushort rope = rig.Client.World.GetBlock(o.Offset(2, 3, 0));
        for (int y = 2; y >= 0; y--)
        {
            rig.Client.UseBlock(o.Offset(2, 3, 0));
            int level = y;
            Assert.Eventually(() => rig.Client.World.GetBlock(o.Offset(2, level, 0)) == rope, rig.Pump, $"rollt sich aus bis Höhe {level}");
        }
        rig.Client.UseBlock(o.Offset(2, 3, 0));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("nicht weiter")), rig.Pump, "unten ist Boden, oben die Decke");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 4, rig.Pump, "vier verbraucht");

        rig.Client.SendMove(At(o), LookEast, 0);
        rig.Server.SetBlocks((o.Offset(2, 4, 0), BlockIds.Air));
        Assert.Eventually(() => Enumerable.Range(0, 4).All(y => rig.Client.World.GetBlock(o.Offset(2, y, 0)) == BlockIds.Air), rig.Pump, "ohne Decke fällt alles");
        Assert.Eventually(() => rig.Server.LooseItemCount(BlockIds.RopeLadder) + rig.Client.Inventory.CountOf(BlockIds.RopeLadder) == 8, rig.Pump, "keine Leiter geht verloren");
    }

    [Test]
    public static void NoFallDamageWhenCaughtOnALadder()
    {
        using var rig = new Rig();
        var o = rig.O;
        var parts = new List<(BlockPos, ushort)> { (o.Offset(0, -1, 0), BlockIds.Stone), (o.Offset(1, -1, 0), BlockIds.Stone) };
        for (int y = 0; y <= 9; y++)
        {
            parts.Add((o.Offset(1, y, 0), BlockIds.Stone));
            parts.Add((o.Offset(0, y, 0), Ladders.Make(LadderKind.Wood, East)));
        }
        rig.Build([.. parts]);
        Assert.Eventually(() => rig.Client.Stats is not null, rig.Pump, "Lebenswerte");
        float before = rig.Client.Stats!.Health;
        // in kleinen Schritten von oben nach unten, wie beim Klettern: zehn Blöcke ohne Schaden
        for (double y = 10; y >= 0; y -= 0.25)
        {
            rig.Client.SendMove(At(o) with { Y = o.Y + y }, LookEast, 0);
            rig.Wait(0.02);
        }
        rig.Wait(1);
        Assert.Equal(before, rig.Client.Stats!.Health, "an der Leiter kein Sturzschaden");
        // dieselbe Strecke neben der Leiter tut weh
        for (double y = 10; y >= 0; y -= 1)
        {
            rig.Client.SendMove(At(o.Offset(-1, 0, 0)) with { Y = o.Y + y }, LookEast, 0);
            rig.Wait(0.02);
        }
        rig.Server.SetBlocks((o.Offset(-1, -1, 0), BlockIds.Stone));
        rig.Client.SendMove(At(o.Offset(-1, 0, 0)), LookEast, 0);
        Assert.Eventually(() => rig.Client.Stats!.Health < before, rig.Pump, "daneben Sturzschaden");
    }
}
