using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Lorenbahn im Spiel: Lore und Grubenlok auf dem Server, im Netz und im Spielstand. Die reine Rechnung prüft <see cref="WagonTests"/>.</summary>
public static class WagonServerTests
{
    private const ushort X = WagonTests.X, Z = WagonTests.Z;

    /// <summary>Ein ebener Hof aus Stein, 28 Blöcke lang; die Gleise liegen auf Höhe der Füße.</summary>
    internal sealed class Game : IDisposable
    {
        public readonly string Dir;
        public readonly GameServer Server;
        public GameClient A;
        public GameClient? B;
        public readonly BlockPos Feet;
        public readonly List<ClientEvent> Events = [], EventsB = [];
        private readonly bool _keep;
        private long _tick;

        public Game(bool second = false, string? dir = null, bool keep = false, BlockPos? feet = null)
        {
            (Dir, _keep) = (dir ?? MechanicsTests.TempDir(), keep);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            A = Join("Anna");
            if (second) B = Join("Bernd");
            Feet = feet ?? A.StartPosition.ToBlockPos();
            _tick = Server.TickForTest;
            Until(() => A.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            if (dir is not null) return;
            TestSite.Clear(Server, A, Feet.Offset(-6, 6, -11), Feet.Offset(26, 36, 11), Pump); // Kronen über dem Hof hielten den Windrädern den Wind ab
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = -4; x <= 24; x++)
            for (int z = -9; z <= 9; z++)
            for (int y = -4; y <= 5; y++)
                blocks.Add((Feet.Offset(x, y, z), y >= 0 ? BlockIds.Air : BlockIds.Stone));
            Server.SetBlocks([.. blocks]);
            Server.AirTemperatureForTest = 15;
            Until(() => A.World.GetBlock(Feet.Offset(24, -1, 9)) == BlockIds.Stone && A.World.GetBlock(Feet.Offset(24, 5, 9)) == BlockIds.Air, "der Hof steht");
        }

        public GameClient Join(string name) => GameClient.Connect("127.0.0.1", Server.Port, name, TimeSpan.FromSeconds(10));

        public BlockPos At(int x, int z = 0, int y = 0) => Feet.Offset(x, y, z);

        /// <summary>Ein kleines Windrad auf einer Welle, das den Block bei <paramref name="p"/> von oben treibt.</summary>
        public static (BlockPos, ushort)[] Mill(BlockPos p) =>
            [(p.Offset(0, 1, 0), BlockIds.AxleY), (p.Offset(0, 2, 0), BlockIds.AxleY), (p.Offset(0, 3, 0), PowerNet.Gear(3, 4)), (p.Offset(0, 3, 1), Rotors.Make(RotorKind.WindSmall, 1, 1))];

        /// <summary>Gerades Gleis nach Osten mit Prellböcken an beiden Enden; dazu weitere Blöcke.</summary>
        public void Line(int from, int to, int z = 0, params (BlockPos, ushort)[] more)
        {
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = from; x <= to; x++) blocks.Add((At(x, z), x == from ? (ushort)(Rails.Buffer + 1) : x == to ? (ushort)(Rails.Buffer + 3) : X));
            Server.SetBlocks([.. blocks, .. more]);
            Until(() => A.World.GetBlock(At(to, z)) == Rails.Buffer + 3, "das Gleis liegt");
        }

        public void Pump()
        {
            long now = Server.TickForTest;
            double dt = System.Math.Clamp((now - _tick) / (double)GameServer.TicksPerSecond, 0, 1);
            _tick = now;
            A.Poll(Events.Add);
            B?.Poll(EventsB.Add);
            A.GlideWagons(dt);
            B?.GlideWagons(dt);
        }

        public void Until(Func<bool> condition, string what, int ms = 20000) => Assert.Eventually(condition, Pump, what, ms);

        public void Ticks(int count, Action? look = null)
        {
            long end = Server.TickForTest + count;
            Until(() => { look?.Invoke(); return Server.TickForTest >= end; }, $"{count} Takte", 60000);
        }

        public void Hold(ItemStack stack, int slot = 0)
        {
            Server.SetSlotForTest("Anna", slot, stack);
            Until(() => Assert.Placed(A.Inventory[slot], stack), "im Feld");
            A.SelectSlot(slot);
        }

        /// <summary>Sich an eine Stelle stellen (Blöcke ab dem Ursprung des Hofs), Blick nach Osten.</summary>
        public void Stand(double x, double z, GameClient? who = null, string name = "Anna")
        {
            var at = new Vec3d(Feet.X + x, Feet.Y, Feet.Z + z);
            (who ?? A).SendMove(at, -MathF.PI / 2, 0);
            Until(() => (Server.PositionForTest(name)!.Value - at).Length < 0.01, "steht dort");
        }

        public int Put(WagonKind kind, int x, int z = 0, bool steam = true, double? at = null)
        {
            int id = Server.SpawnWagonForTest(kind, At(x, z), 1, steam, at);
            Assert.True(id != 0, $"{Wagons.Get(kind).Name} findet bei {x} Platz");
            Until(() => A.Wagons.ContainsKey(id) && (B is null || B.Wagons.ContainsKey(id)), "das Fahrzeug ist bekannt");
            return id;
        }

        /// <summary>Lok nach Osten bei <paramref name="x"/>, dahinter gekuppelte Loren; Kennungen von vorn nach hinten.</summary>
        public List<int> Train(int x, int carts, int z = 0)
        {
            List<int> ids = [Put(WagonKind.Loco, x, z)];
            double at = x + 0.5 - Wagons.Loco.Reach - Wagons.Cart.Reach;
            for (int i = 0; i < carts; i++, at -= 2 * Wagons.Cart.Reach)
            {
                ids.Add(Put(WagonKind.Cart, (int)System.Math.Floor(at), z, at: at - System.Math.Floor(at)));
                Assert.True(Server.CoupleForTest(ids[^1], 1), $"Lore {i} hängt");
            }
            return ids;
        }

        public WagonInfo Info(int id) => Server.WagonsForTest().Single(w => w.Id == id);
        public bool Heard(string text) => Events.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains(text));
        public int Count(ushort item) => Enumerable.Range(0, A.Inventory.Size).Sum(i => A.Inventory[i].Id == item ? A.Inventory[i].Count : 0);
        public int InBox(BlockPos pos, ushort item) => Server.ContainerSlotsForTest(pos).Where(s => s.Id == item).Sum(s => s.Count);
        public int InWagon(int id, ushort item) => Info(id).Slots.Where(s => s.Id == item).Sum(s => s.Count);

        public void Dispose()
        {
            A.Dispose();
            B?.Dispose();
            Server.Dispose();
            if (_keep) return;
            try { Directory.Delete(Dir, true); } catch (IOException) { }
        }
    }

    // ---------------- Hand anlegen ----------------

    [Test]
    public static void ACartIsPlacedOpenedAndPickedUpAgain()
    {
        using var g = new Game();
        g.Line(0, 12);
        g.Stand(5.5, 1.6);
        g.Hold(new ItemStack(ItemIds.MineCart, 1));
        g.A.UseBlock(g.At(6, 2, -1));
        g.Ticks(5);
        Assert.True(g.A.Wagons.Count == 0 && g.Count(ItemIds.MineCart) == 1, "neben dem Gleis steht keine Lore");
        g.A.UseBlock(g.At(6));
        g.Until(() => g.A.Wagons.Count == 1 && g.Count(ItemIds.MineCart) == 0, "die Lore steht auf dem Gleis, das Stück ist weg");
        int id = g.A.Wagons.Keys.Single();
        Assert.True((g.Info(id).Position - new Vec3d(g.Feet.X + 6.5, g.Feet.Y, g.Feet.Z + 0.5)).Length < 0.01, "mitten im Gleis");
        g.Hold(new ItemStack(ItemIds.MineCart, 1));
        g.A.UseBlock(g.At(6));
        g.Until(() => g.Heard("kein Platz"), "eine zweite passt dort nicht hin");
        Assert.Equal(1, g.Server.WagonsForTest().Length, "es bleibt bei einer");

        g.Hold(new ItemStack(ItemIds.IronOreChunk, 7));
        g.A.UseEntity(id);
        g.Until(() => g.A.Container is { Kind: ContainerKind.MineCart, Slots.Length: ContainerRules.CartSlots }, "Ladung offen");
        g.A.ClickSlot(SlotArea.Inventory, 0, 2);
        g.Until(() => g.InWagon(id, ItemIds.IronOreChunk) == 7, "Erz hineingelegt");
        g.Until(() => g.A.Wagons[id] is { Fill: > 0, Cargo: ItemIds.IronOreChunk }, "man sieht, was darin liegt");
        g.A.CloseInventory();
        g.A.Attack(id);
        g.Until(() => g.Heard("nicht leer"), "eine volle Lore lässt sich nicht aufheben");
        Assert.Equal(1, g.Server.WagonsForTest().Length, "sie steht noch");
        g.Server.LoadWagonForTest(id);
        g.Hold(ItemStack.Empty);
        g.A.Attack(id);
        g.Until(() => g.A.Wagons.Count == 0 && g.Count(ItemIds.MineCart) == 1, "leer kommt sie zurück ins Inventar");

        g.Stand(5.5, 8);
        int far = g.Put(WagonKind.Cart, 6);
        g.A.Attack(far);
        g.A.UseEntity(far);
        g.Ticks(5);
        Assert.True(g.Server.WagonsForTest().Length == 1 && g.A.Container is not { Kind: ContainerKind.MineCart }, "von weitem geht nichts");
    }

    [Test]
    public static void PlayersRideAndPushAndNobodyIsHurt()
    {
        using var g = new Game(second: true);
        g.Line(0, 20);
        int id = g.Put(WagonKind.Cart, 4);
        g.Stand(4.5, 1.5);
        g.Hold(ItemStack.Empty);
        g.A.UseEntity(id, shift: true);
        g.Until(() => g.A.Riding?.Id == id && g.B!.Wagons[id].Rider == g.A.PlayerId, "Anna sitzt in der Lore, Bernd sieht es");
        Assert.True((g.Server.PositionForTest("Anna")!.Value - g.A.Wagons[id].Seat).Length < 0.05, "sie ist, wo der Sitz ist");
        g.B!.UseEntity(id, shift: true);
        g.Ticks(5);
        Assert.True(g.B.Riding is null, "ein zweiter passt nicht hinein");

        // Bernd schiebt sie an: Er läuft gegen die Rückwand
        g.Stand(3.45, 0.5, g.B, "Bernd");
        Vec3d? out_ = null;
        g.Until(() =>
        {
            out_ = g.B.KeepOffWagons(g.B.Wagons[id].ToWorld(new Vec3d(0, 0, 0.6)), new Vec3d(1, 0, 0)) ?? out_;
            var at = g.B.Wagons[id].ToWorld(new Vec3d(0, 0, 0.8));
            g.B.SendMove(at, -MathF.PI / 2, 0);
            return g.Info(id).Speed > 1.5;
        }, "sie rollt");
        Assert.True(out_ is { X: < -0.05 } way && System.Math.Abs(way.Z) < 0.01, $"Bernd steht nicht in der Lore, sie drängt ihn nach hinten hinaus ({out_})");
        g.Until(() => g.Info(id).Speed == 0, "sie rollt aus");
        Assert.True(g.Info(id).Position.X > g.Feet.X + 6, $"ein gutes Stück gefahren ({g.Info(id).Position.X - g.Feet.X:0.0})");
        Assert.True((g.Server.PositionForTest("Anna")!.Value - g.A.Wagons[id].Seat).Length < 0.1, "Anna fuhr mit");
        Assert.True(g.EventsB.OfType<ClientEvent.PlayerMoved>().LastOrDefault() is { } seen && (seen.Position - g.A.Wagons[id].Seat).Length < 0.1, "Bernd sieht sie darin");
        g.A.LeaveWagon();
        g.Until(() => g.A.Riding is null && g.B.Wagons[id].Rider == 0, "ausgestiegen");
        var feet = g.Server.PositionForTest("Anna")!.Value;
        Assert.True(!PlayerBody.Collides(g.A.World, feet) && System.Math.Abs(feet.Z - g.Feet.Z - 0.5) > 0.6 && System.Math.Abs(feet.Y - g.Feet.Y) < 0.01, "sie steht daneben auf dem Boden");

        // beladen lädt sie niemanden ein
        g.Server.LoadWagonForTest(id, new ItemStack(ItemIds.Flint, 3));
        g.A.UseEntity(id, shift: true);
        g.Until(() => g.Heard("nicht leer"), "in eine volle Lore steigt man nicht");
        g.Server.LoadWagonForTest(id);

        // Ein Huhn auf dem Gleis: Der Zug schiebt es weg, weh tut es nicht
        var loco = g.Put(WagonKind.Loco, 2);
        int hen = g.Server.SpawnAnimalForTest(EntityKind.Chicken, 0, new Vec3d(g.Feet.X + 5.5, g.Feet.Y, g.Feet.Z + 0.5));
        float health = g.Server.CreatureStateForTest(hen)!.Value.Health;
        g.Server.SetLeverForTest(loco, 1);
        g.Until(() =>
        {
            Vec3d at = default;
            WagonInfo info = null!;
            g.Server.HoldForTest(() => (at, info) = (g.Server.CreatureStateForTest(hen)!.Value.Position, g.Info(loco))); // beides aus demselben Takt
            var local = Wagons.ToWagon(info.Position, info.Yaw, 0, at);
            Assert.True(Wagons.Gap(Wagons.Loco, local) > 0.02, "das Huhn steckt nicht in der Lok");
            return info.Position.X > g.Feet.X + 7;
        }, "die Lok ist vorbei");
        Assert.Equal(health, g.Server.CreatureStateForTest(hen)!.Value.Health, "dem Huhn fehlt nichts");
    }

    [Test]
    public static void TheLocoIsHeatedWateredAndDriven()
    {
        using var g = new Game();
        g.Line(0, 20);
        int id = g.Put(WagonKind.Loco, 5, steam: false);
        g.Stand(5.5, 1.5);
        g.Hold(new ItemStack(BlockIds.Torch, 1));
        g.A.UseEntity(id);
        g.Until(() => g.Heard("kein Brennstoff"), "ohne Brennstoff brennt nichts");
        g.Hold(new ItemStack(ItemIds.Coal, 5));
        for (int i = 0; i < 3; i++) g.A.UseEntity(id);
        g.Until(() => g.InWagon(id, ItemIds.Coal) == 3 && g.Count(ItemIds.Coal) == 2, "je Klick ein Stück Kohle in die Feuerung");
        g.Hold(new ItemStack(ItemIds.BucketWater, 1));
        g.A.UseEntity(id);
        g.Until(() => g.Info(id).Water == Wagons.BucketLitres && g.Count(ItemIds.Bucket) == 1, "ein Eimer Wasser in den Tank");
        g.Hold(new ItemStack(BlockIds.Torch, 1));
        g.A.UseEntity(id);
        g.Ticks((int)(FireRules.IgniteSecondsFire * GameServer.TicksPerSecond) + 1);
        g.A.UseEntity(id);
        g.Until(() => g.A.Wagons[id].Lit, "nach dem Halten brennt das Feuer");
        g.Hold(ItemStack.Empty);
        g.A.UseEntity(id);
        g.Until(() => g.A.Container is { Kind: ContainerKind.MineLoco, Lit: true, Slots.Length: 1 } c && c.Setting2 == Wagons.BucketLitres, "das Fenster zeigt Feuer und Wasser");
        g.A.CloseInventory();
        double most = 0;
        g.Server.HoldForTest(() => { for (int i = 0; i < Wagons.RaiseSeconds * GameServer.TicksPerSecond + 20; i++) g.Server.StepForTest(); });
        Assert.True(g.Info(id) is { Pressure: > 0.99, Speed: 0 }, "unter Dampf, der Hebel steht auf Halt");

        g.A.UseEntity(id, shift: true);
        g.Until(() => g.A.Riding?.Id == id, "auf der Lok");
        g.Until(() => { g.A.DriveWagon(1); most = System.Math.Max(most, g.Info(id).Speed); return g.Info(id).Position.X > g.Feet.X + 14; }, "der Fahrer fährt vor");
        Assert.True(most > Wagons.TopSpeed * 0.6 && most <= Wagons.TopSpeed + 1e-6, $"flott ({most:0.0})");
        g.Until(() => { g.A.DriveWagon(-1); return g.Info(id).Speed < -1; }, "und zurück");
        g.A.DriveWagon(0);
        g.Until(() => g.Info(id).Speed == 0, "ohne Taste rollt sie aus");
        g.A.PullLever(id, 2);
        g.Until(() => g.Info(id).Lever == -1, "der Hebel legt sich in die letzte Richtung um");
        g.A.LeaveWagon();
        g.Until(() => g.Info(id) is { Speed: < -1, Rider: 0 }, "sie fährt ohne Fahrer");
        g.Until(() => g.Info(id) is { Lever: 1, Speed: > 1 }, "am Prellbock kehrt sie um", 40000);

        // Wasserrohr neben dem Gleis
        g.Server.SetLeverForTest(id, 0);
        g.Until(() => g.Info(id).Speed == 0, "sie steht");
    }

    [Test]
    public static void AWaterPipeBesideTheTrackFillsTheTank()
    {
        using var g = new Game();
        BlockPos w = g.At(3, 4), pump = g.At(4, 4);
        g.Line(0, 12, 2, [(w, BlockIds.Water), (g.At(2, 4), BlockIds.Stone), (g.At(3, 5), BlockIds.Stone), (g.At(3, 3), BlockIds.Stone), (pump, Facings.Make(BlockIds.Pump, 1)),
            .. Game.Mill(pump), (g.At(5, 4), BlockIds.WaterPipe), (g.At(5, 3), BlockIds.WaterPipe)]);
        g.Until(() => g.Server.WaterAt(g.At(5, 3)) is { Supply: > 0 }, "die Pumpe drückt Wasser ins Rohr");
        int beside = g.Put(WagonKind.Loco, 5, 2, steam: false), away = g.Put(WagonKind.Loco, 9, 2, steam: false);
        g.Server.HoldForTest(() => { for (int i = 0; i < 10 * GameServer.TicksPerSecond; i++) g.Server.StepForTest(); });
        Assert.True(System.Math.Abs(g.Info(beside).Water - 10 * Wagons.PipeLitres) < 3, $"in zehn Sekunden {g.Info(beside).Water:0} Liter");
        Assert.Equal(0, g.Info(away).Water, "weiter weg bleibt der Tank leer");
        g.Until(() => g.A.Wagons[beside].Water > 0.2f, "das Spiel sieht den Stand");
    }

    // ---------------- Be- und entladen ----------------

    [Test]
    public static void HoppersLoadAndUnloadWagons()
    {
        using var g = new Game();
        BlockPos from = g.At(4, 0, 2), into = g.At(8, 0, -2);
        g.Line(0, 12, 0, (from, BlockIds.Chest), (g.At(4, 0, 1), BlockIds.Hopper), (g.At(8, 0, -1), BlockIds.Hopper), (into, BlockIds.Chest));
        g.Server.PutInContainerForTest(from, 0, new ItemStack(ItemIds.IronOreChunk, 9));
        g.Ticks(60);
        int waiting = 0;
        g.Server.HoldForTest(() => waiting = g.InBox(from, ItemIds.IronOreChunk) + g.InBox(g.At(4, 0, 1), ItemIds.IronOreChunk));
        Assert.True(waiting == 9 && g.Server.LooseItemCount(ItemIds.IronOreChunk) == 0, "ohne Fahrzeug bleibt das Erz im Trichter und fällt nicht aufs Gleis");
        int cart = g.Put(WagonKind.Cart, 4);
        g.Until(() => g.InWagon(cart, ItemIds.IronOreChunk) == 9, "der Trichter füllt die Lore darunter");
        g.Server.LoadWagonForTest(cart);
        int lower = g.Put(WagonKind.Cart, 8);
        g.Server.LoadWagonForTest(lower, new ItemStack(ItemIds.IronOreChunk, 5), new ItemStack(ItemIds.Flint, 4));
        g.Until(() => g.InBox(into, ItemIds.IronOreChunk) == 5 && g.InBox(into, ItemIds.Flint) == 4, "der Trichter darunter leert die Lore");
        Assert.True(g.Info(lower).Slots.All(s => s.IsEmpty), "sie ist leer");

        // Die Lok nimmt nur Brennstoff
        g.Hold(ItemStack.Empty);
        g.Stand(4.5, 1.5);
        g.A.Attack(cart);
        g.Until(() => !g.A.Wagons.ContainsKey(cart), "Lore weg");
        int loco = g.Put(WagonKind.Loco, 4, steam: false);
        g.Server.PutInContainerForTest(from, 0, new ItemStack(ItemIds.Coal, 6));
        g.Until(() => g.InWagon(loco, ItemIds.Coal) == 6, "Kohle fällt in die Feuerung");
        g.Server.PutInContainerForTest(from, 0, new ItemStack(ItemIds.IronOreChunk, 3));
        g.Ticks(50);
        Assert.True(g.Info(loco).Slots is [{ Id: ItemIds.Coal, Count: 6 }], "Erz nicht");
        g.Server.HoldForTest(() => waiting = g.InBox(from, ItemIds.IronOreChunk) + g.InBox(g.At(4, 0, 1), ItemIds.IronOreChunk));
        Assert.Equal(3, waiting, "nichts ging verloren");
    }

    /// <summary>In älteren Welten liegt in einem Feld mehr, als heute hineinpasst: Beim Umladen zählt jedes Stück.</summary>
    [Test]
    public static void LargerStacksFromOldWorldsAreUnloadedToTheLastPiece()
    {
        using var g = new Game();
        BlockPos hopper = g.At(8, 0, -1), into = g.At(8, 0, -2), chute = g.At(4, 1, 1), low = g.At(1, 2, 1), box = g.At(1, 1);
        g.Line(0, 12, 0, (hopper, BlockIds.Hopper), (into, BlockIds.Chest), (chute, Facings.Make(BlockIds.Chute, 0)), (low, Facings.Make(BlockIds.Chute, 0)), (box, BlockIds.Chest));
        int full = g.Put(WagonKind.Cart, 8), under = g.Put(WagonKind.Cart, 4);
        g.Server.LoadWagonForTest(full, new ItemStack(ItemIds.Firewood, 40), new ItemStack(ItemIds.CopperIngot, 20));
        g.Server.DropItemForTest(new Vec3d(chute.X + 0.5, chute.Y + 1.5, chute.Z + 0.6), new ItemStack(ItemIds.Firewood, 48));
        g.Server.DropItemForTest(new Vec3d(low.X + 0.5, low.Y + 1.5, low.Z + 0.6), new ItemStack(ItemIds.CopperIngot, 40));
        g.Until(() => g.InBox(into, ItemIds.Firewood) == 40 && g.InBox(into, ItemIds.CopperIngot) == 20, "der Trichter leert die Lore ganz", 60000);
        g.Until(() => g.InWagon(under, ItemIds.Firewood) == 48 && g.InBox(box, ItemIds.CopperIngot) == 40, "die Rutschen auch");
        Assert.True(g.Info(full).Slots.All(s => s.IsEmpty) && g.Server.LooseItemCount(ItemIds.Firewood) == 0 && g.Server.LooseItemCount(ItemIds.CopperIngot) == 0, "nichts bleibt übrig, nichts liegt daneben");
        foreach (var s in g.Info(under).Slots.Concat(g.Server.ContainerSlotsForTest(into)).Concat(g.Server.ContainerSlotsForTest(box)))
            Assert.True(s.IsEmpty || s.Count <= ItemRegistry.MaxStack(s.Id), $"{s.Count} in einem Feld");
    }

    [Test]
    public static void GrabberChuteAndBeltReachIntoTheCart()
    {
        using var g = new Game();
        // Beide Greifer heben nach Norden: aus der Truhe in die Lore, aus der Lore in die Truhe
        BlockPos give = g.At(4, 1), box = g.At(4, 2), take = g.At(7, -1), home = g.At(7, -2);
        g.Line(0, 16, 0, [(give, Facings.Make(BlockIds.Grabber, 0)), (box, BlockIds.Chest), .. Game.Mill(give), (take, Facings.Make(BlockIds.Grabber, 0)), (home, BlockIds.Chest), .. Game.Mill(take)]);
        int cart = g.Put(WagonKind.Cart, 4), full = g.Put(WagonKind.Cart, 7);
        g.Server.PutInContainerForTest(box, 0, new ItemStack(ItemIds.Flint, 4));
        g.Server.LoadWagonForTest(full, new ItemStack(ItemIds.IronOreChunk, 3), new ItemStack(ItemIds.Stick, 2));
        g.Server.SetContainerSettingForTest(take, ItemIds.IronOreChunk, 0);
        g.Until(() => g.InWagon(cart, ItemIds.Flint) == 4, "der Greifer lädt aus der Truhe in die Lore", 40000);
        g.Until(() => g.InBox(home, ItemIds.IronOreChunk) == 3, "der Greifer lädt aus der Lore in die Truhe", 40000);
        g.Ticks(40);
        Assert.Equal(2, g.InWagon(full, ItemIds.Stick), "die gewählte Sorte gilt auch hier");

        // Rutsche: wartet, bis eine Lore dasteht
        BlockPos chute = g.At(11, 1, 1);
        g.Server.SetBlocks((chute, Facings.Make(BlockIds.Chute, 0)));
        g.Until(() => Chutes.Is(g.A.World.GetBlock(chute)), "Rutsche steht");
        g.Server.DropItemForTest(new Vec3d(chute.X + 0.5, chute.Y + 1.5, chute.Z + 0.6), new ItemStack(ItemIds.IronOreChunk, 3));
        g.Ticks(60);
        Assert.Equal(3, g.Server.LooseItemCount(ItemIds.IronOreChunk), "das Erz liegt noch in der Rutsche");
        Assert.True(g.A.Entities.Values.Single(e => e.Kind == EntityKind.Item).Position is var lies && lies.Z > chute.Z && lies.Y > chute.Y, "am unteren Ende");
        int under = g.Put(WagonKind.Cart, 11);
        g.Until(() => g.InWagon(under, ItemIds.IronOreChunk) == 3, "mit der Lore fällt es hinein");
        Assert.Equal(0, g.Server.LooseItemCount(ItemIds.IronOreChunk), "nichts liegt daneben");

        // Band: eine Rolle mit Windrad, ebenerdig vor dem Gleis
        BlockPos belt = g.At(14, 1);
        g.Server.SetBlocks([(belt, Facings.Make(BlockIds.BeltRoller, 0)), (belt.Offset(1, 0, 0), PowerNet.Gear(1, 2)), .. Game.Mill(belt.Offset(1, 0, 0))]);
        g.Until(() => g.Server.PowerAt(belt) is { Supply: > 0 }, "die Rolle läuft");
        g.Server.DropItemForTest(new Vec3d(belt.X + 0.5, belt.Y + Belt.Surface + 0.05, belt.Z + 0.6), new ItemStack(ItemIds.Flint, 2));
        g.Ticks(60);
        Assert.True(g.A.Entities.Values.Single(e => e.Kind == EntityKind.Item).Position is var rests && rests.Z > belt.Z && rests.Y > belt.Y + 0.5, $"am Ende des Bands wartet es ({rests} vor {belt})");
        int last = g.Put(WagonKind.Cart, 14);
        g.Until(() => g.InWagon(last, ItemIds.Flint) == 2, "bis eine Lore kommt");
    }

    [Test]
    public static void ATrainCarriesAChestfulHomeAlone()
    {
        using var g = new Game();
        BlockPos mine = g.At(6, 0, 2), hopper = g.At(6, 0, 1), sink = g.At(17, 0, -1), home = g.At(17, 0, -2);
        g.Line(0, 23, 0, (g.At(6), (ushort)(Rails.Halt + 1)), (mine, BlockIds.Chest), (hopper, BlockIds.Hopper), (g.At(17), (ushort)(Rails.Halt + 1)), (sink, BlockIds.Hopper), (home, BlockIds.Chest));
        const int ore = 90;
        g.Server.PutInContainerForTest(mine, 0, new ItemStack(ItemIds.IronOreChunk, 32));
        g.Server.PutInContainerForTest(mine, 1, new ItemStack(ItemIds.IronOreChunk, 32));
        g.Server.PutInContainerForTest(mine, 2, new ItemStack(ItemIds.IronOreChunk, ore - 64));
        var ids = g.Train(11, 2);
        g.Server.SetLeverForTest(ids[0], -1); // zuerst zum Bergwerk
        int seconds = 0, trips = 0;
        double before = 0;
        g.Server.HoldForTest(() =>
        {
            for (; seconds < 400; seconds++)
            {
                for (int i = 0; i < GameServer.TicksPerSecond; i++) g.Server.StepForTest();
                int Sum(BlockPos p) => g.Server.ContainerSlotsForTest(p).Where(s => s.Id == ItemIds.IronOreChunk).Sum(s => s.Count);
                int there = Sum(home), rolling = ids.Sum(id => g.InWagon(id, ItemIds.IronOreChunk)), all = there + rolling + Sum(mine) + Sum(hopper) + Sum(sink);
                Assert.True(all == ore && g.Server.LooseItemCount(ItemIds.IronOreChunk) == 0, $"nach {seconds} s sind es {all} von {ore}");
                double lever = g.Info(ids[0]).Lever;
                if (lever != before) (before, trips) = (lever, trips + 1);
                var at = ids.Select(id => g.Info(id).Position).ToList();
                Assert.True(System.Math.Abs((at[0] - at[1]).Length - Wagons.Loco.Reach - Wagons.Cart.Reach) < 0.01 && System.Math.Abs((at[1] - at[2]).Length - 2 * Wagons.Cart.Reach) < 0.01, "der Zug hält zusammen");
                if (there == ore) break;
            }
        });
        Assert.True(g.InBox(home, ItemIds.IronOreChunk) == ore, $"alles ist zu Hause (nach {seconds} s: {g.InBox(home, ItemIds.IronOreChunk)})");
        Assert.True(trips >= 2, "er ist dafür hin- und hergefahren");
        Assert.True(seconds is > 30 and < 300, $"in vernünftiger Zeit ({seconds} s)");
        Console.WriteLine($"        {ore} Stück Erz in {seconds} s, {trips} Umkehrungen");
    }

    // ---------------- Dauerhaft und für alle gleich ----------------

    [Test]
    public static void TrainsAreSavedWithEverything()
    {
        string dir;
        BlockPos feet;
        WagonInfo[] before;
        using (var g = new Game(keep: true))
        {
            (dir, feet) = (g.Dir, g.Feet);
            // eine Steigung in der Mitte, der Zug steht teils darauf
            g.Line(0, 20, 0, (g.At(9), WagonTests.UpE), (g.At(10), BlockIds.Stone), (g.At(10, 0, 1), WagonTests.UpW), (g.At(11), X));
            g.Server.SetBlocks((g.At(10), BlockIds.Stone), (g.At(10, 0, 1), X), (g.At(11), WagonTests.UpW));
            var ids = g.Train(8, 2);
            g.Server.LoadWagonForTest(ids[1], new ItemStack(ItemIds.IronOreChunk, 21), new ItemStack(ItemIds.Flint, 5));
            g.Server.SetLeverForTest(ids[0], 1);
            g.Until(() => g.Info(ids[0]).Position.Y > g.Feet.Y + 0.4, "der Zug fährt den Hügel hinauf");
            int loose = g.Put(WagonKind.Cart, 18);
            g.Server.LoadWagonForTest(loose, new ItemStack(ItemIds.Coal, 2));
            g.Stand(18.5, 1.5);
            g.Hold(ItemStack.Empty);
            g.Server.SetBlocks((g.At(18), BlockIds.Air));
            g.Until(() => g.Info(loose).Train == -1, "eine steht neben dem Gleis");
            g.Server.HoldForTest(() => { g.Server.SaveForTest(); before = g.Server.WagonsForTest(); });
            before = g.Server.WagonsForTest();
            g.Server.HoldForTest(() => before = g.Server.WagonsForTest());
        }
        using (var g = new Game(dir: dir, feet: feet))
        {
            g.Until(() => g.A.Wagons.Count == 4, "alle vier sind wieder da");
            WagonInfo[] now = [];
            g.Server.HoldForTest(() => now = g.Server.WagonsForTest());
            var loco = now.Single(w => w.Kind == WagonKind.Loco);
            Assert.True(loco is { Lit: true, Lever: 1, Pressure: > 0.9, Water: > 50 } && loco.Slots[0] is { Id: ItemIds.Coal, Count: >= 30 }, $"Feuer, Wasser, Hebel und Kohle ({loco})");
            Assert.True(now.Count(w => w.Train == loco.Train) == 3, "der Zug hängt noch zusammen");
            Assert.True(now.Single(w => w.Slots.Any(s => s is { Id: ItemIds.IronOreChunk, Count: 21 })).Slots.Any(s => s is { Id: ItemIds.Flint, Count: 5 }), "die Ladung ist da");
            Assert.True(now.Count(w => w.Train == -1) == 1, $"eine steht noch neben dem Gleis: vorher {Where(before)}; jetzt {Where(now)}; dort {g.A.World.GetBlock(g.At(18))}");
            var off = now.Single(w => w.Train == -1);
            static string Where(WagonInfo[] all) => string.Join(", ", all.Select(w => $"{w.Kind} Zug {w.Train} bei {w.Position.X:0.0}/{w.Position.Y:0.0}"));
            Assert.True(off.Slots.Any(s => s is { Id: ItemIds.Coal, Count: 2 }), "auch die neben dem Gleis hat ihren Inhalt");
            Assert.True((off.Position - before.Single(w => w.Train == -1).Position).Length < 0.1, "und steht, wo sie stand");
            double was = before.Single(w => w.Kind == WagonKind.Loco).Position.X;
            Assert.True(System.Math.Abs(loco.Position.X - was) < 8, $"die Lok ist, wo sie war ({loco.Position.X - was:0.0})");
            double from = loco.Position.X;
            g.Until(() => System.Math.Abs(g.Info(loco.Id).Position.X - from) > 2, "und fährt weiter");
        }
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    [Test]
    public static void WithoutARailTheCartStaysWithItsLoad()
    {
        using var g = new Game();
        g.Line(0, 14);
        var ids = g.Train(8, 2);
        g.Server.LoadWagonForTest(ids[1], new ItemStack(ItemIds.IronOreChunk, 12));
        g.Stand(5.5, 1.5);
        g.Hold(ItemStack.Empty);
        double x = g.Info(ids[1]).Position.X - g.Feet.X;
        var rail = g.At((int)System.Math.Floor(x));
        g.Server.SetBlocks((rail, BlockIds.Air));
        g.Until(() => g.A.Wagons[ids[1]].Derailed, "das Gleis ist weg, die Lore steht am Boden");
        Assert.True(g.Info(ids[1]) is { Train: -1, Speed: 0 } off && System.Math.Abs(off.Position.X - g.Feet.X - x) < 0.6 && g.InWagon(ids[1], ItemIds.IronOreChunk) == 12, "mit allem, was darin war");
        g.Until(() => (g.A.Wagons[ids[1]].Position - g.Info(ids[1]).Position).Length < 0.02, "das Spiel sieht sie dort");
        g.A.UseEntity(ids[1]);
        g.Until(() => g.A.Container is { Kind: ContainerKind.MineCart }, "sie lässt sich öffnen");
        g.A.CloseInventory();
        Assert.Equal(-1, g.Info(ids[1]).Train, "ohne Gleis kein Zug");
        g.Server.SetBlocks((rail, X));
        g.Until(() => !g.A.Wagons[ids[1]].Derailed && g.Info(ids[1]).Train != -1, "liegt das Gleis wieder, steht sie darauf");
        Assert.Equal(12, g.InWagon(ids[1], ItemIds.IronOreChunk), "das Erz ist noch da");
        Assert.True(g.Info(ids[0]).Train != -1 && g.Info(ids[2]).Train != -1, "die anderen standen auf ihrem Gleis");

        // Alles Gleis weg über einem Loch: Sie fällt, und nichts ist verloren
        g.Server.SetBlocks([.. Enumerable.Range(0, 15).Select(k => (g.At(k), BlockIds.Air)), .. Enumerable.Range(0, 15).Select(k => (g.At(k, 0, -1), BlockIds.Air))]);
        g.Until(() => g.Server.WagonsForTest().All(w => w.Train == -1 && System.Math.Abs(w.Position.Y - g.Feet.Y + 1) < 0.05), "alle liegen eine Stufe tiefer");
        Assert.Equal(12, g.InWagon(ids[1], ItemIds.IronOreChunk), "auch jetzt noch");
    }

    [Test]
    public static void TheGroundUnderATrainGivesWay()
    {
        using var g = new Game();
        g.Line(0, 14);
        var ids = g.Train(8, 3);
        g.Server.LoadWagonForTest(ids[2], new ItemStack(ItemIds.IronOreChunk, 12));
        g.Server.LoadWagonForTest(ids[1], new ItemStack(ItemIds.Coal, 7));
        g.Hold(ItemStack.Empty);
        g.Stand(5.5, 2.5);
        // Anna gräbt den Boden unter der zweiten Lore weg: Das Gleis fällt herunter, die Lore bleibt mit ihrer Ladung da
        var under = g.Info(ids[2]).Position.ToBlockPos();
        g.Server.SetBlocks((under.Offset(0, -1, 0), BlockIds.Dirt));
        g.Until(() => g.A.World.GetBlock(under.Offset(0, -1, 0)) == BlockIds.Dirt, "Erde darunter");
        g.A.RequestBreak(under.Offset(0, -1, 0));
        g.Until(() => g.A.World.GetBlock(under) == BlockIds.Air && g.A.Wagons[ids[2]].Derailed, "Boden und Gleis sind weg, sie steht daneben");
        Assert.Equal(12, g.InWagon(ids[2], ItemIds.IronOreChunk), "das Erz ist noch darin");
        g.Ticks(40);
        Assert.True(g.Server.WagonsForTest().Length == 4 && g.Server.LooseItemCount(ItemIds.IronOreChunk) == 0 && g.Info(ids[0]).Train == g.Info(ids[1]).Train && g.Info(ids[1]).Train != -1,
            "keine verschwindet, Lok und erste Lore hängen noch zusammen");
        Assert.True(g.Info(ids[2]).Position.Y > g.Feet.Y - 1.05 && g.Info(ids[2]).Position.ToBlockPos() is var lies && lies.X == under.X && lies.Z == under.Z, $"sie liegt höchstens im Loch ({g.Info(ids[2]).Position - under.Center})");

        // und das Gleis unter der ersten mit der Hand
        var rail = g.Info(ids[1]).Position.ToBlockPos();
        g.A.RequestBreak(rail);
        g.Until(() => g.A.World.GetBlock(rail) == BlockIds.Air && g.A.Wagons[ids[1]].Derailed, "Gleis abgebaut");
        Assert.True(g.InWagon(ids[1], ItemIds.Coal) == 7 && g.Info(ids[0]).Train != -1, "die Kohle ist noch da, die Lok steht auf ihrem Gleis");
        g.Hold(new ItemStack(Rails.Rail, 1));
        g.A.RequestPlace(rail, 1);
        g.Until(() => g.Info(ids[1]).Train != -1 && !g.A.Wagons[ids[1]].Derailed, "liegt dort wieder eines, steht sie darauf");
        Assert.Equal(7, g.InWagon(ids[1], ItemIds.Coal), "nichts verloren");
    }

    [Test]
    public static void ASwitchStaysPutUnderATrain()
    {
        using var g = new Game();
        // Spitze im Westen, der Abzweig führt nach Süden bis zu einem Prellbock
        var points = g.At(12);
        g.Line(0, 23, 0, [(points, Rails.Points(3, right: true)), .. Enumerable.Range(1, 6).Select(k => (g.At(12, k), Z)), (g.At(12, 7), (ushort)(Rails.Buffer + 0))]);
        var ids = g.Train(14, 3);
        ushort before = g.A.World.GetBlock(points);
        Assert.True(Rails.IsSwitch(before) && g.Server.WagonsForTest().Any(w => w.Position.ToBlockPos() == points), "eine Lore steht auf der Weiche");
        g.Hold(ItemStack.Empty);
        g.Stand(12.5, -1.5);
        WagonInfo[] Whole(string when)
        {
            var all = g.Server.WagonsForTest(); // alle aus demselben Takt
            WagonInfo[] cars = [.. ids.Select(id => all.Single(w => w.Id == id))];
            Assert.True(cars.All(c => c.Train != -1 && c.Train == cars[0].Train), $"{when}: der Zug ist noch ein Zug");
            for (int i = 1; i < cars.Length; i++)
            {
                double gap = (cars[i].Position - cars[i - 1].Position).Length, want = Wagons.Get(cars[i].Kind).Reach + Wagons.Get(cars[i - 1].Kind).Reach;
                Assert.True(gap <= want + 0.01 && gap > want * 0.79, $"{when}: Abstand {gap:0.00} statt {want:0.00}"); // quer über den Bogen gemessen
            }
            return cars;
        }
        g.A.UseBlock(points);
        g.Until(() => g.Heard("Auf der Weiche steht ein Zug"), "sie lässt sich nicht umstellen");
        Assert.Equal(before, g.A.World.GetBlock(points), "und steht wie vorher");
        Whole("im Stand");

        // auch nicht, während er darüberfährt. Nur klicken, solange der letzte Wagen noch sicher darauf steht: Ein Klick, der erst hinter dem Zug ankommt, stellt sie zu Recht um
        g.Server.SetLeverForTest(ids[0], -1);
        int tries = 0, over = 0;
        g.Until(() =>
        {
            var cars = ids.Select(id => g.Info(id).Position.X - g.Feet.X).ToList();
            if (cars.Max() < 11) return true;
            if (cars.Any(x => x is > 12.2 and < 12.8)) over++;
            if (cars.Max() > 12.5)
            {
                g.A.UseBlock(points);
                tries++;
            }
            return false;
        }, "der Zug ist darüber");
        Assert.True(over > 0 && tries > 2 && g.A.World.GetBlock(points) == before, "unter dem Zug blieb sie, wie sie war");
        Whole("nach der Fahrt");
        g.Server.SetLeverForTest(ids[0], 0);
        g.Until(() => ids.All(id => g.Info(id).Speed == 0), "steht");
        g.A.UseBlock(points); // genau ein Klick: ein zweiter, der noch unterwegs ist, stellte sie gleich wieder zurück, und der Zug führe geradeaus
        g.Until(() => g.A.World.GetBlock(points) == Rails.Thrown(before), "frei lässt sie sich umstellen");

        // Fällt sie doch unter ihm um (Sprengung, Verwalter), bleibt jeder auf dem Ast, auf dem er ist
        g.Server.SetLeverForTest(ids[0], 1);
        int flips = 0;
        bool round = false;
        g.Server.HoldForTest(() => // Takt für Takt gerechnet: Wie oft sie umfällt, hängt sonst daran, wie schnell der Rechner nachsieht
        {
            for (int t = 0; t < 20 * GameServer.TicksPerSecond && !round; t++)
            {
                g.Server.StepForTest();
                var cars = Whole("beim Umstellen");
                if (t % 3 == 0 && cars[0].Position.Z > g.Feet.Z + 2.2) g.Server.SetBlockForTest(points, ++flips % 2 == 0 ? before : Rails.Thrown(before));
                round = cars.All(c => c.Position.Z > g.Feet.Z + 1.2);
            }
        });
        Assert.True(round, "alle sind auf dem Abzweig");
        Assert.True(flips > 5, $"mitten in der Fahrt vielmals umgestellt ({flips})");
        Assert.Equal(4, g.Server.WagonsForTest().Length, "keine verschwindet");
    }

    [Test]
    public static void RailsAreLaidAroundATrain()
    {
        using var g = new Game();
        // eine offene Strecke, die Lore steht auf ihrem letzten Gleis
        g.Server.SetBlocks([.. Enumerable.Range(2, 6).Select(x => (g.At(x), X)), (g.At(5, 3, -1), BlockIds.Hopper)]);
        g.Until(() => g.A.World.GetBlock(g.At(7)) == X, "das Gleis liegt");
        int cart = g.Put(WagonKind.Cart, 7);
        g.Hold(new ItemStack(Rails.Rail, 6));
        g.A.SendMove(new Vec3d(g.Feet.X + 5.5, g.Feet.Y, g.Feet.Z + 2.5), 0, 0); // Blick nach Norden
        g.A.RequestPlace(g.At(7, -1), 1);
        g.Until(() => Rails.IsRail(g.A.World.GetBlock(g.At(7, -1))), "ein Gleis daneben");
        g.Ticks(12);
        Assert.True(g.A.World.GetBlock(g.At(7)) == X && !g.A.Wagons[cart].Derailed, "unter der Lore dreht sich keines weg");

        // ein Gleis hält auf einem Trichter: So leert er die Fahrzeuge darüber
        g.A.RequestPlace(g.At(5, 3), 1);
        g.Until(() => Rails.IsRail(g.A.World.GetBlock(g.At(5, 3))), "das Gleis liegt auf dem Trichter");
        g.A.RequestBreak(g.At(5, 3, -1));
        g.Until(() => g.A.World.GetBlock(g.At(5, 3)) == BlockIds.Air, "ohne ihn fällt es");
    }

    [Test]
    public static void BothPlayersSeeTheSameTrain()
    {
        using var g = new Game(second: true);
        // Kreis über den ganzen Hof
        var blocks = new List<(BlockPos, ushort)>();
        for (int x = 1; x < 19; x++) blocks.AddRange([(g.At(x, -5), X), (g.At(x, 5), X)]);
        for (int z = -4; z < 5; z++) blocks.AddRange([(g.At(0, z), Z), (g.At(19, z), Z)]);
        blocks.AddRange([(g.At(0, -5), WagonTests.Curve + 1), (g.At(19, -5), WagonTests.Curve + 2), (g.At(19, 5), WagonTests.Curve + 3), (g.At(0, 5), WagonTests.Curve)]);
        g.Server.SetBlocks([.. blocks]);
        g.Until(() => g.A.World.GetBlock(g.At(0, 5)) == WagonTests.Curve && g.B!.World.GetBlock(g.At(0, 5)) == WagonTests.Curve, "der Kreis liegt");
        var ids = g.Train(10, 3, -5);
        g.Server.SetLeverForTest(ids[0], 1);
        g.Until(() => g.Info(ids[0]).Speed > 5, "in Fahrt");
        var (count, _) = g.Server.SentForTest("Bernd");
        double gap = 0, rolled = g.B!.Wagons[ids[0]].Rolled;
        var apart = new List<double>();
        var last = ids.ToDictionary(i => i, i => (At: g.B.Wagons[i].Position, g.B.Wagons[i].Rolled));
        double path = 0, jump = 0;
        long at = g.Server.TickForTest;
        g.Ticks(400, () =>
        {
            foreach (int id in ids)
            {
                WagonView a = g.A.Wagons[id], b = g.B.Wagons[id];
                apart.Add((a.Position - b.Position).Length);
                double way = (b.Position - last[id].At).Length, turned = b.Rolled - last[id].Rolled;
                jump = System.Math.Max(jump, System.Math.Abs(way - System.Math.Abs(turned)));
                if (id == ids[0]) path += way;
                last[id] = (b.Position, b.Rolled);
            }
            for (int i = 1; i < ids.Count; i++)
            {
                double want = i == 1 ? Wagons.Loco.Reach + Wagons.Cart.Reach : 2 * Wagons.Cart.Reach, is_ = (g.B.Wagons[ids[i]].Position - g.B.Wagons[ids[i - 1]].Position).Length;
                gap = System.Math.Max(gap, System.Math.Max(is_ - want, want - 0.35 - is_)); // in der Kurve stehen sie Luftlinie näher
            }
        });
        double seconds = (g.Server.TickForTest - at) / (double)GameServer.TicksPerSecond;
        // Neun von zehn Vergleichen: Beide werden nacheinander gefragt, auf einem vollen Rechner hat der eine den neuen Ort dann schon und der andere noch nicht
        double worst = apart.Order().ElementAt(apart.Count * 9 / 10);
        Assert.True(worst < 0.4, $"beide sehen dasselbe ({worst:0.00}, im schlimmsten Augenblick {apart.Max():0.00})");
        Assert.True(gap < 0.03, $"die Abstände im Zug bleiben auch im Bild ({gap:0.000})");
        Assert.True(jump < 0.2, $"kein Sprung: Der Weg im Bild ist der, den die Räder rollen ({jump:0.00})");
        Assert.True(System.Math.Abs(g.B.Wagons[ids[0]].Rolled - rolled - path) < 0.5 + path * 0.03, $"Räder {g.B.Wagons[ids[0]].Rolled - rolled:0.0}, Weg {path:0.0}");
        var info = g.Info(ids[0]);
        Assert.True((g.B.Wagons[ids[0]].Position - info.Position).Length < 1.2, $"und zwar da, wo er ist ({(g.B.Wagons[ids[0]].Position - info.Position).Length:0.00})");
        double rate = (g.Server.SentForTest("Bernd").Messages - count) / seconds;
        Assert.True(rate < 40, $"sparsam im Netz ({rate:0} Nachrichten je Sekunde)");
        Console.WriteLine($"        Abstand der Bilder {worst:0.00}, {rate:0} Nachrichten je Sekunde");
    }

    [Test]
    public static void MessagesSurviveTheWire()
    {
        IMessage[] all =
        [
            new WagonActMsg(WagonAct.Push, 7, -1, 0.5f, -2), new WagonSeatMsg(9),
            new WagonStateMsg(3, WagonFlags.Lit | WagonFlags.CoupledBack, 4, 200, ItemIds.IronOreChunk, -1, 9, 8, 7, 6),
            new WagonMoveMsg([new WagonPlace(3, new TrackSpot(new BlockPos(-5, 60, 9), 3, Track.End, 0.25), -2.5f), new WagonPlace(4, new TrackSpot(new BlockPos(1, 2, 3), 0, 2, 0.5), 0)]),
        ];
        foreach (var m in all)
        {
            using var s = new MemoryStream();
            using var w = new BinaryWriter(s);
            m.Write(w);
            s.Position = 0;
            using var r = new BinaryReader(s);
            IMessage back = m switch { WagonActMsg => WagonActMsg.Read(r), WagonSeatMsg => WagonSeatMsg.Read(r), WagonStateMsg => WagonStateMsg.Read(r), _ => WagonMoveMsg.Read(r) };
            Assert.True(m.Equals(back) && s.Position == s.Length, m.GetType().Name + " kommt an, wie sie war");
        }
    }
}
