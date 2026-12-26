using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Handbohrer und Bohrkern (Eisenzeit): was der Kern zeigt, Reichweite, Verschleiß, und dass nichts verloren geht oder doppelt da ist.</summary>
public static class CoreDrillTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    /// <summary>Server mit Anna und Ben an einem Turm in der Luft; der Bohrer steht auf <see cref="Foot"/>, darunter liegt, was der Test hinlegt.</summary>
    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public GameClient Anna;
        public readonly GameClient? Ben;
        public readonly BlockPos Foot;
        public readonly string Dir;
        private readonly bool _keep;

        public Game(string? dir = null, bool ben = false, BlockPos? foot = null)
        {
            _keep = dir is not null;
            Dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            Anna = Connect("Anna");
            if (ben) Ben = Connect("Ben");
            Foot = foot ?? MechanicsTests.Area(Anna, Pump).Offset(0, 6, 0);
            Wait(() => Anna.World.HasChunk(Foot.Chunk) && Anna.World.HasChunk(Foot.Offset(0, -24, 0).Chunk), "geladen");
        }

        public GameClient Connect(string name) => GameClient.Connect("127.0.0.1", Server.Port, name, TimeSpan.FromSeconds(10));

        public readonly List<ClientEvent> Heard = [];

        public void Pump()
        {
            Anna.Poll(Heard.Add);
            Ben?.Poll(_ => { });
        }

        /// <summary>Höchstens so viele Sekunden im Spiel (Takte des Servers): Auf einem ausgelasteten Rechner dauert es länger, aber es geschieht gleich viel.</summary>
        public void Wait(Func<bool> condition, string what, double seconds = 20, Action? also = null)
        {
            long until = Server.TickForTest + (long)(seconds * GameServer.TicksPerSecond);
            bool ok = false;
            Assert.Eventually(() => (ok = condition()) || Server.TickForTest >= until, () => { Pump(); also?.Invoke(); }, $"{what}: der Server steht", 600_000);
            Assert.True(ok, $"{what} (nach {seconds} s im Spiel nicht erfüllt)");
        }

        public void Ticks(int n, Action? also = null)
        {
            long until = Server.TickForTest + n;
            Assert.Eventually(() => Server.TickForTest >= until, () => { Pump(); also?.Invoke(); }, $"{n} Takte: der Server steht", 600_000);
        }

        /// <summary>Den Boden legen (von oben nach unten) und eine Plattform daneben, auf der alle stehen.</summary>
        public void Ground(params ushort[] layers)
        {
            Server.Info.Settings.FallingBlocks = false; // die Schichten hängen hier in der Luft
            var b = new Dictionary<BlockPos, ushort>();
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 3; z++)
            {
                b[Foot.Offset(x, -1, z)] = BlockIds.Planks;
                for (int y = 0; y <= 3; y++) b[Foot.Offset(x, y, z)] = BlockIds.Air;
            }
            for (int i = 0; i < layers.Length; i++) b[Foot.Offset(0, -1 - i, 0)] = layers[i];
            Server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
            Wait(() => Anna.World.GetBlock(Foot.Offset(0, -layers.Length, 0)) == layers[^1], "der Boden liegt");
            Stand("Anna", 0);
            if (Ben is not null) Stand("Ben", 1);
        }

        private void Stand(string name, double dx)
        {
            var to = new Vec3d(Foot.X + 0.5 + dx, Foot.Y, Foot.Z + 2.5);
            Anna.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z} {name}"));
            Wait(() => Server.PositionForTest(name) is { } p && (p - to).Length < 0.6, $"{name} steht am Bohrer");
        }

        /// <summary>Ein Bohrer mit Kopf, ohne Umweg über die Hand.</summary>
        public void Drill(ushort bit = ItemIds.IronDrillBit, int rods = 0, int layers = 0, int wear = 0)
        {
            Server.SetDrillForTest(Foot, 0, bit == 0 ? ItemStack.Empty : S(bit, 1, wear), rods, layers);
            Wait(() => Anna.Drills.TryGetValue(Foot, out var v) && v.Bit == bit && v.Layers.Length == layers && Prospecting.IsDrillTop(Anna.World.GetBlock(Foot.Offset(0, 1, 0))), "der Bohrer steht");
        }

        private long _nextPing;

        /// <summary>Den Griff weiterdrehen, wie es das Spiel meldet, solange die Taste gehalten wird.</summary>
        public void Turn(GameClient who)
        {
            if (Server.TickForTest < _nextPing) return;
            _nextPing = Server.TickForTest + 5;
            who.TurnDrill(Foot, true, false);
        }

        public void TurnUntil(int layers, double seconds = 40) => Wait(() => View.Layers.Length >= layers, $"{layers} Schichten", seconds, () => Turn(Anna));

        public DrillView View => Server.DrillForTest(Foot)!.Value.View;
        public int Wear => Server.DrillForTest(Foot)!.Value.Wear;

        public void Hand(ItemStack stack)
        {
            Server.SetSlotForTest("Anna", 0, stack);
            Anna.SelectSlot(0);
            Wait(() => Assert.Placed(Anna.Inventory[0], stack) && Anna.Inventory.Selected == 0, "in der Hand");
        }

        public int Count(ushort id) => Anna.Inventory.CountOf(id) + Lying(id) + (Ben?.Inventory.CountOf(id) ?? 0);

        /// <summary>
        /// So viele gibt es, bei allen Spielern und am Boden zusammen. Die Meldungen dazu kommen einzeln an, deshalb wird gewartet, bis es stimmt;
        /// danach muss es dabei bleiben, damit ein verdoppeltes Stück auffällt, das später auftaucht.
        /// </summary>
        public void Exactly(string what, params (ushort Id, int N)[] want)
        {
            long until = Server.TickForTest + 10 * GameServer.TicksPerSecond;
            Assert.Eventually(() => want.All(w => Count(w.Id) == w.N) || Server.TickForTest >= until, Pump, $"{what}: der Server steht", 600_000);
            Ticks(20);
            foreach (var (id, n) in want) Assert.Equal(n, Count(id), $"{what}: {ItemRegistry.Get(id).Name}");
        }

        /// <summary>So viele liegen als Gegenstände herum.</summary>
        public int Lying(ushort id) => Anna.Entities.Values.Where(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == id).Sum(e => e.Count);

        public string LastChat => Heard.OfType<ClientEvent.Chat>().LastOrDefault()?.Text ?? "";

        public void Dispose()
        {
            Anna.Dispose();
            Ben?.Dispose();
            Server.Dispose();
            if (!_keep) Directory.Delete(Dir, true);
        }
    }

    [Test]
    public static void TheCoreShowsExactlyWhatLiesBelow()
    {
        using var g = new Game();
        ushort dirt = Soil.Dirt(Soil.DefaultTier);
        ushort[] ground = [dirt, BlockIds.Sand, BlockIds.Sandstone, BlockIds.Air, BlockIds.Air, BlockIds.CoalOre, BlockIds.Water, Ores.Block(2, OreGrade.Rich), BlockIds.Granite, BlockIds.Stone];
        g.Ground(ground);
        // hingestellt, bestückt und gedreht wie im Spiel, ohne Abkürzung
        g.Hand(S(BlockIds.CoreDrill));
        g.Anna.RequestPlace(g.Foot);
        g.Wait(() => g.Anna.Drills.ContainsKey(g.Foot) && Prospecting.IsDrill(g.Anna.World.GetBlock(g.Foot)) && Prospecting.IsDrillTop(g.Anna.World.GetBlock(g.Foot.Offset(0, 1, 0))), "beide Hälften stehen");
        g.Wait(() => g.Anna.Inventory.CountOf(BlockIds.CoreDrill) == 0, "der Gegenstand ist verbraucht");
        g.Anna.TurnDrill(g.Foot, true, true);
        g.Wait(() => g.LastChat.Contains("kein Bohrkopf"), "ohne Bohrkopf sagt er, was fehlt");
        g.Hand(S(ItemIds.IronDrillBit));
        g.Anna.UseBlock(g.Foot.Offset(0, 1, 0)); // die obere Hälfte tut es auch
        g.Wait(() => g.View.Bit == ItemIds.IronDrillBit && g.Anna.Inventory[0].IsEmpty, "der Bohrkopf steckt");
        g.Server.SetSatietyForTest("Anna", 1000);

        g.TurnUntil(ground.Length);
        g.Anna.TurnDrill(g.Foot, false, false);
        g.Wait(() => g.View.Speed == 0 && g.Anna.CoreAt(g.Foot) is { } c && c.Layers.Length == ground.Length, "losgelassen, der Kern ist bei Anna");
        var layers = g.Anna.CoreAt(g.Foot)!.Layers;
        for (int i = 0; i < ground.Length; i++)
        {
            var at = g.Foot.Offset(0, -1 - i, 0);
            Assert.Equal(Prospecting.LayerOf(g.Anna.World.GetBlock(at)), layers[i], $"Schicht {i + 1} ist der Block, der dort liegt");
            Assert.Equal(ground[i], g.Anna.World.GetBlock(at), $"Block {i + 1} liegt noch da");
        }
        Assert.True(layers[3] == BlockIds.Air && layers[4] == BlockIds.Air && layers[6] == BlockIds.Water, "die Höhle ist eine Lücke, das Wasser auch");
        Assert.Equal(ground.Sum(id => Prospecting.DrillWear(Prospecting.LayerOf(id))), g.Wear, "Abnutzung nach dem Gestein");
        int solid = ground.Count(id => !Prospecting.IsHollow(Prospecting.LayerOf(id)));
        Assert.True(g.Server.SatietyForTest("Anna") <= 1000 - solid * Prospecting.DrillSatiety, "Drehen macht hungrig");

        // losgelassen steht er still, der Fortschritt bleibt
        var rest = g.View;
        g.Ticks(20);
        Assert.True(g.View.Layers.Length == rest.Layers.Length && g.View.Progress == rest.Progress && g.View.Speed == 0, "ohne Drehen geht nichts weiter");
    }

    [Test]
    public static void ReachGrowsWithRodsAndBetterBits()
    {
        using var g = new Game();
        Assert.Equal(24, Prospecting.ReachWith(ItemIds.IronDrillBit, 0), "ohne Stangen");
        Assert.Equal(72, Prospecting.ReachWith(ItemIds.SteelDrillBit, Prospecting.MaxRods), "Stahl mit allen Stangen");
        Assert.Equal(48, Prospecting.ReachWith(ItemIds.IronDrillBit, Prospecting.MaxRods), "Eisen kommt nicht so tief");
        g.Ground([.. Enumerable.Repeat(BlockIds.Sand, 27)]);
        g.Drill(layers: Prospecting.DrillReach - 1);
        g.TurnUntil(Prospecting.DrillReach);
        g.Ticks(30, () => g.Turn(g.Anna));
        Assert.Equal(Prospecting.DrillReach, g.View.Layers.Length, "tiefer geht es ohne Stange nicht");
        Assert.True(g.View.Done && g.View.Speed == 0, "er steht still");
        g.Anna.TurnDrill(g.Foot, true, true);
        g.Wait(() => g.LastChat.Contains("Verlängerungsstange"), "er sagt, was fehlt");

        // eine Stange dazu: im selben Loch weiter; mehr als vier passen nicht
        g.Hand(S(ItemIds.DrillRod, 6));
        for (int i = 1; i <= Prospecting.MaxRods + 1; i++)
        {
            g.Anna.UseBlock(g.Foot);
            int want = Math.Min(i, Prospecting.MaxRods);
            g.Wait(() => g.View.Rods == want, $"{want} Stangen");
        }
        g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.DrillRod) == 6 - Prospecting.MaxRods, "die überzähligen bleiben in der Hand");
        g.Ticks(10);
        Assert.Equal(6 - Prospecting.MaxRods, g.Anna.Inventory.CountOf(ItemIds.DrillRod), "und keine mehr");
        g.TurnUntil(Prospecting.DrillReach + 2);

        // anderer Kopf: der alte kommt zurück, mit seiner Abnutzung
        g.Server.SetDrillForTest(g.Foot, 0, S(ItemIds.IronDrillBit, 1, 40), Prospecting.MaxRods, 26);
        g.Hand(S(ItemIds.SteelDrillBit));
        g.Anna.UseBlock(g.Foot);
        g.Wait(() => g.View.Bit == ItemIds.SteelDrillBit && Enumerable.Range(0, g.Anna.Inventory.Size).Any(i => g.Anna.Inventory[i] == S(ItemIds.IronDrillBit, 1, 40)), "getauscht");
        Assert.Equal(26, g.View.Layers.Length, "das Loch bleibt");
    }

    [Test]
    public static void BreakingItGivesEverythingBackOnce()
    {
        using var g = new Game();
        g.Ground([.. Enumerable.Repeat(BlockIds.Stone, 12)]);
        foreach (bool top in (bool[])[false, true])
        {
            g.Server.ClearInventoryForTest("Anna");
            g.Drill(ItemIds.SteelDrillBit, rods: 3, layers: 7, wear: 11);
            g.Ticks(5);
            g.Anna.RequestBreak(g.Foot.Offset(0, top ? 1 : 0, 0));
            string half = top ? "obere Hälfte abgebaut" : "untere Hälfte abgebaut";
            g.Wait(() => g.Anna.World.GetBlock(g.Foot) == BlockIds.Air && g.Anna.World.GetBlock(g.Foot.Offset(0, 1, 0)) == BlockIds.Air && !g.Anna.Drills.ContainsKey(g.Foot), half);
            g.Exactly(half, (BlockIds.CoreDrill, 1), (ItemIds.SteelDrillBit, 1), (ItemIds.DrillRod, 3), (ItemIds.DrillCore, 1));
            g.Anna.SendChat(FormattableString.Invariant($"/tp {g.Foot.X + 0.5} {g.Foot.Y} {g.Foot.Z + 0.5}"));
            g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.DrillCore) == 1 && g.Anna.Inventory.CountOf(ItemIds.SteelDrillBit) == 1 && g.Anna.Inventory.CountOf(ItemIds.DrillRod) == 3, "eingesammelt");
            g.Exactly($"{half}, danach", (ItemIds.DrillCore, 1), (ItemIds.SteelDrillBit, 1), (ItemIds.DrillRod, 3));
            g.Anna.SendChat(FormattableString.Invariant($"/tp {g.Foot.X + 0.5} {g.Foot.Y} {g.Foot.Z + 2.5}"));
            var core = Enumerable.Range(0, g.Anna.Inventory.Size).Select(i => g.Anna.Inventory[i]).First(s => s.Id == ItemIds.DrillCore);
            Assert.Equal(7, g.Server.CoreForTest(core.Extra)!.Layers.Length, "der Kern hat noch alle Schichten");
            Assert.True(Enumerable.Range(0, g.Anna.Inventory.Size).Any(i => g.Anna.Inventory[i] == S(ItemIds.SteelDrillBit, 1, 11)), "der Kopf ist so abgenutzt wie zuvor");
        }
        // Der Boden geht weg: Der Bohrer fällt mit, sein Inhalt auch
        g.Server.ClearInventoryForTest("Anna");
        g.Drill(rods: 1, layers: 3);
        Grip.Pickaxe(g.Server, g.Anna, g.Pump);
        g.Anna.RequestBreak(g.Foot.Offset(0, -1, 0));
        g.Wait(() => g.Anna.World.GetBlock(g.Foot.Offset(0, 1, 0)) == BlockIds.Air && !g.Anna.Drills.ContainsKey(g.Foot), "ohne Boden fällt er");
        g.Exactly("Boden weg", (BlockIds.CoreDrill, 1), (ItemIds.IronDrillBit, 1), (ItemIds.DrillRod, 1), (ItemIds.DrillCore, 1));
    }

    [Test]
    public static void WhenItsBlockVanishesTheContentsFallOutExactlyOnce()
    {
        // Auf Wegen, die nicht über das Abbauen gehen (gesprengt, überschrieben, Stand der Welt nach einem Absturz)
        using var g = new Game();
        g.Ground([.. Enumerable.Repeat(BlockIds.Stone, 6)]);
        g.Server.ClearInventoryForTest("Anna");
        g.Drill(ItemIds.SteelDrillBit, rods: 2, layers: 4);
        g.Server.SetBlocks((g.Foot, BlockIds.Air));
        g.Wait(() => !g.Anna.Drills.ContainsKey(g.Foot), "der Server merkt, dass der Block fehlt");
        g.Wait(() => g.Anna.World.GetBlock(g.Foot.Offset(0, 1, 0)) == BlockIds.Air, "die obere Hälfte bleibt nicht allein stehen", 5);
        void Once(string when) => g.Exactly(when, (ItemIds.SteelDrillBit, 1), (ItemIds.DrillRod, 2), (ItemIds.DrillCore, 1), (BlockIds.CoreDrill, 0));
        Once("herausgefallen");
        // ein neuer Bohrer an derselben Stelle weiß nichts vom alten, und beim Abbauen kommt nur er selbst
        g.Drill(bit: 0);
        g.Ticks(60);
        Once("neuer Bohrer steht");
        Assert.True(g.View is { Bit: 0, Rods: 0, Layers.Length: 0 }, "er ist leer");
    }

    [Test]
    public static void TwoPlayersShareOneDrillWithoutDoublingAnything()
    {
        using var g = new Game(ben: true);
        g.Ground([.. Enumerable.Repeat(BlockIds.Stone, 12)]);
        g.Drill();
        double one = Prospecting.DrillSeconds(BlockIds.Stone);
        // beide drehen zugleich: Es geht so schnell wie mit einem
        long begin = g.Server.TickForTest;
        long ping = 0;
        g.Wait(() => g.View.Layers.Length >= 3, "drei Schichten", 20, () =>
        {
            if (g.Server.TickForTest < ping) return;
            ping = g.Server.TickForTest + 5;
            g.Anna.TurnDrill(g.Foot, true, false);
            g.Ben!.TurnDrill(g.Foot, true, false);
        });
        double took = (g.Server.TickForTest - begin) / (double)GameServer.TicksPerSecond;
        Assert.True(took >= 3 * one - 0.1, $"zwei drehen nicht schneller ({took:0.0} s für drei Schichten, einer braucht {3 * one:0.0})");
        g.Wait(() => g.Ben!.CoreAt(g.Foot) is { Layers.Length: >= 3 }, "Ben sieht denselben Kern");

        // beide nehmen ihn im selben Augenblick
        g.Ticks(20);
        g.Anna.TakeCore(g.Foot);
        g.Ben!.TakeCore(g.Foot);
        g.Exactly("beide greifen zu", (ItemIds.DrillCore, 1));
        Assert.True(g.View is { Layers.Length: 0, Progress: 0, Hole: 2 }, "das Loch fängt von vorn an");

        // Ben sieht noch den alten Kern (hört gerade nichts), im Bohrer steckt schon der nächste: Den bekommt er nicht untergeschoben
        g.Drill(layers: 3);
        g.Wait(() => g.Ben!.CoreAt(g.Foot) is { Layers.Length: 3 }, "Ben sieht drei Schichten");
        void OnlyAnna(int ticks)
        {
            long until = g.Server.TickForTest + ticks;
            Assert.Eventually(() => g.Server.TickForTest >= until, () => g.Anna.Poll(_ => { }), "Takte");
        }
        g.Anna.TakeCore(g.Foot);
        Assert.Eventually(() => g.View.Layers.Length == 0, () => g.Anna.Poll(_ => { }), "Anna hat ihn");
        g.Server.SetDrillForTest(g.Foot, 0, S(ItemIds.IronDrillBit), 0, 2);
        g.Ben!.TakeCore(g.Foot);
        OnlyAnna(10);
        Assert.Equal(2, g.View.Layers.Length, "der neue Kern bleibt liegen");
    }

    [Test]
    public static void HolesAndCoresSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos foot, chest;
            ushort[] first, second;
            using (var g = new Game(dir))
            {
                foot = g.Foot;
                chest = foot.Offset(1, 0, 1);
                g.Ground(BlockIds.Sand, BlockIds.CoalOre, BlockIds.Air, BlockIds.Stone, BlockIds.Slate, BlockIds.Stone, BlockIds.Stone);
                g.Server.SetBlocks((chest, BlockIds.Chest));
                g.Server.ClearInventoryForTest("Anna");
                g.Drill(rods: 2, layers: 5);
                first = g.View.Layers;
                g.Anna.TakeCore(foot);
                g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.DrillCore) == 1, "erster Kern in der Tasche");
                g.Server.PutInContainerForTest(chest, 0, g.Anna.Inventory[0]);
                g.Server.ClearInventoryForTest("Anna");
                g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.DrillCore) == 0, "die Tasche ist leer");
                g.Drill(rods: 2, layers: 3, wear: 9);
                second = g.View.Layers;
                g.Anna.TakeCore(foot);
                g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.DrillCore) == 1, "zweiter Kern in der Tasche");
                Assert.True(g.Anna.Inventory[0].Extra != g.Server.ContainerSlotsForTest(chest)[0].Extra, "jeder Kern hat seine eigene Nummer");
                g.Drill(rods: 2, layers: 2, wear: 17);
                long until = g.Server.TickForTest + 8;
                g.Wait(() => g.Server.TickForTest >= until, "ein Stück weiter gedreht", 20, () => g.Turn(g.Anna));
                Assert.True(g.View.Progress > 0, "mitten in einer Schicht");
            }
            using (var g = new Game(dir, foot: foot))
            {
                g.Wait(() => g.Anna.Drills.ContainsKey(foot) && g.Anna.Inventory[0].Id == ItemIds.DrillCore, "nach dem Neustart da");
                Assert.True(g.View is { Rods: 2, Bit: ItemIds.IronDrillBit, Layers.Length: 2 or 3 }, $"Bohrer wie zuvor ({g.View})");
                Assert.True(g.View.Progress > 0 || g.View.Layers.Length == 3, "auch der halbe Block");
                Assert.True(g.Wear >= 17, "und die Abnutzung");
                var inChest = g.Server.ContainerSlotsForTest(chest)[0];
                Assert.True(inChest.Id == ItemIds.DrillCore && g.Server.CoreForTest(inChest.Extra)!.Layers.SequenceEqual(first), "der Kern in der Truhe zeigt dasselbe");

                // ansehen, wie im Spiel
                g.Anna.SelectSlot(0);
                g.Ticks(5);
                g.Heard.Clear();
                g.Anna.ShowCore();
                g.Wait(() => g.Heard.OfType<ClientEvent.CoreShown>().Any(), "der Kern wird gezeigt");
                var shown = g.Heard.OfType<ClientEvent.CoreShown>().First().Core;
                Assert.True(shown.Layers.SequenceEqual(second) && shown.X == foot.X && shown.Z == foot.Z && shown.Top == foot.Y - 1, "Inhalt und Ort stimmen");
                Assert.Equal($"Bohrkern ({DrillCore.LabelText(shown.Label())})", ItemRegistry.Describe(g.Anna.Inventory[0]), "Name am Gegenstand");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void ABitBreaksInTheHoleAndTheNextOneGoesOn()
    {
        using var g = new Game();
        g.Ground([.. Enumerable.Repeat(BlockIds.Granite, 8)]);
        int uses = Prospecting.BitOf(ItemIds.IronDrillBit)!.Uses;
        Assert.Equal(2, Prospecting.DrillWear(BlockIds.Granite), "harter Fels zählt doppelt");
        g.Drill(layers: 2, wear: uses - 2);
        g.Wait(() => g.View.Bit == 0, "der Kopf zerbricht", 20, () => g.Turn(g.Anna));
        Assert.Equal(3, g.View.Layers.Length, "die Schicht gehört noch zum Kern");
        g.Ticks(20, () => g.Turn(g.Anna));
        Assert.Equal(3, g.View.Layers.Length, "ohne Kopf geht es nicht weiter");
        g.Hand(S(ItemIds.IronDrillBit));
        g.Anna.UseBlock(g.Foot);
        g.TurnUntil(4);
        Assert.Equal(2, g.Wear, "der neue Kopf fängt bei null an");
    }

    [Test]
    public static void LeavingOrWalkingAwayStopsTheDrillAndLosesNothing()
    {
        using var g = new Game(ben: true);
        g.Ground([.. Enumerable.Repeat(BlockIds.Stone, 12)]);
        g.Drill(rods: 1);
        long ping = 0;
        void BenTurns()
        {
            if (g.Server.TickForTest < ping) return;
            ping = g.Server.TickForTest + 5;
            g.Ben!.TurnDrill(g.Foot, true, false);
        }
        g.Wait(() => g.View is { Layers.Length: >= 1, Speed: > 0 }, "Ben bohrt", 20, BenTurns);
        g.Ben!.Dispose(); // mitten im Drehen weg
        g.Ticks(30, () => g.Anna.Poll(_ => { }));
        var rest = g.View;
        Assert.True(rest is { Speed: 0, Rods: 1, Bit: ItemIds.IronDrillBit } && rest.Layers.Length >= 1, "er steht still, alles steckt noch darin");
        g.TurnUntil(rest.Layers.Length + 1);
        // aus der Ferne dreht niemand
        g.Anna.SendChat(FormattableString.Invariant($"/tp {g.Foot.X + 30.5} {g.Foot.Y + 5} {g.Foot.Z + 0.5}"));
        g.Wait(() => g.Server.PositionForTest("Anna") is { } p && p.X > g.Foot.X + 20 && g.View.Speed == 0, "weit weg, der Bohrer steht");
        var away = g.View;
        g.Ticks(40, () => g.Turn(g.Anna));
        Assert.Equal(away.Layers.Length, g.View.Layers.Length, "zu weit weg");
        Assert.Equal(away.Progress, g.View.Progress, "auch kein halber Block");
        g.Anna.TakeCore(g.Foot);
        g.Ticks(10);
        Assert.Equal(0, g.Anna.Inventory.CountOf(ItemIds.DrillCore), "den Kern bekommt man von dort auch nicht");
        // Unsinn von einem fremden Spiel darf nichts anrichten
        g.Anna.TurnDrill(new BlockPos(g.Foot.X, 100000, g.Foot.Z), true, true);
        g.Anna.TurnDrill(g.Foot.Offset(0, -1, 0), true, true);
        g.Ticks(10);
    }

    [Test]
    public static void DyingWhileDrillingLeavesTheDrillAsItIs()
    {
        using var g = new Game();
        g.Ground([.. Enumerable.Repeat(BlockIds.Stone, 12)]);
        g.Drill(rods: 1);
        g.TurnUntil(1);
        g.Server.HurtPlayerForTest("Anna", 1000);
        g.Wait(() => g.Heard.OfType<ClientEvent.Died>().Any(), "gestorben");
        g.Ticks(5, () => g.Turn(g.Anna));
        var rest = g.View;
        g.Ticks(40, () => g.Turn(g.Anna));
        Assert.True(g.View is { Speed: 0, Rods: 1, Bit: ItemIds.IronDrillBit } v && v.Layers.Length == rest.Layers.Length && v.Progress == rest.Progress, "ein Toter dreht nicht weiter, alles steckt noch darin");
        g.Anna.TakeCore(g.Foot);
        g.Ticks(10);
        Assert.Equal(0, g.Count(ItemIds.DrillCore), "und nimmt nichts mit");
    }

    [Test]
    public static void ItNeedsTwoFreeBlocksAndStopsAtBedrock()
    {
        using var g = new Game();
        g.Ground(BlockIds.Stone, BlockIds.Stone, BlockIds.Bedrock, BlockIds.Stone);
        g.Server.SetBlocks((g.Foot.Offset(0, 1, 0), BlockIds.Stone));
        g.Hand(S(BlockIds.CoreDrill));
        g.Anna.RequestPlace(g.Foot);
        g.Wait(() => g.LastChat.Contains("zwei freie Blöcke"), "er sagt, warum es nicht geht");
        Assert.True(g.Anna.World.GetBlock(g.Foot) == BlockIds.Air && g.Anna.Inventory.CountOf(BlockIds.CoreDrill) == 1, "nichts gesetzt, nichts verbraucht");
        g.Server.SetBlocks((g.Foot.Offset(0, 1, 0), BlockIds.Air));
        g.Drill();
        g.Wait(() => g.View.Stuck, "am Grundfels ist Schluss", 20, () => g.Turn(g.Anna));
        Assert.Equal(2, g.View.Layers.Length, "zwei Schichten bis dahin");
        g.Ticks(20, () => g.Turn(g.Anna));
        Assert.Equal(2, g.View.Layers.Length, "der Grundfels bleibt ganz");
        g.Anna.TakeCore(g.Foot);
        g.Wait(() => g.View is { Stuck: false, Layers.Length: 0 }, "mit dem Kern ist das Loch vergessen");
    }

    [Test]
    public static void AFinishedHoleReportsOreAndDepth()
    {
        using var g = new Game();
        var ground = Enumerable.Repeat(BlockIds.Sand, Prospecting.DrillReach).ToArray();
        ground[5] = ground[6] = Ores.Block(0, OreGrade.Poor);
        ground[17] = Ores.Block(2, OreGrade.Rich);
        g.Ground(ground);
        g.Drill(layers: Prospecting.DrillReach - 1);
        g.TurnUntil(Prospecting.DrillReach);
        g.Ticks(20, () => g.Turn(g.Anna));
        var got = g.Server.CoreSamplesForTest();
        Assert.Equal(1, got.Length, "eine Probe je Loch, auch wenn weiter gedreht wird");
        var (who, s) = got[0];
        Assert.True(who == "Anna" && s.Source == SampleSource.Core && s.X == g.Foot.X && s.Z == g.Foot.Z, "wer und wo");
        int above = g.Server.Generator.SurfaceHeight(g.Foot.X, g.Foot.Z) - (g.Foot.Y - 1); // der Turm steht über dem Gelände
        for (int k = 0; k < OreScan.Kinds.Length; k++)
        {
            int depth = k switch { 0 => 6, 2 => 18, _ => 0 };
            Assert.Equal(depth > 0 ? OreTraces.MaxLevel : OreTraces.Unknown, (int)s.Levels[k], $"{OreScan.Kinds[k].Name}: Stufe");
            Assert.Equal(depth > 0 ? Math.Clamp(depth + above, 1, 255) : 0, (int)s.Depths![k], $"{OreScan.Kinds[k].Name}: Tiefe");
        }
        // aus einem Stollen heraus zählt die Tiefe trotzdem ab der Oberfläche
        var deep = new DrillCore(0, 60, 0, [BlockIds.Stone, BlockIds.CoalOre]);
        Assert.Equal(22, (int)deep.Sample(80).Depths![OreScan.Coal], "20 Blöcke unter Tage aufgestellt, Kohle in der zweiten Schicht");

        g.Anna.TakeCore(g.Foot);
        g.Ticks(10);
        Assert.Equal(1, g.Server.CoreSamplesForTest().Length, "beim Mitnehmen nicht noch einmal");
        g.Drill(layers: 3);
        g.Anna.TakeCore(g.Foot);
        g.Wait(() => g.Server.CoreSamplesForTest().Length == 2, "ein vorzeitig gezogener Kern zählt auch");
    }

    [Test]
    public static void MessagesRoundTrip()
    {
        var turn = new DrillTurnMsg(new BlockPos(-4, 70, 9), true, false);
        Assert.Equal((IMessage)turn, Protocol.Decode(Protocol.Encode(turn).AsSpan(4)), "Drehen");
        var act = new DrillActMsg(DrillAction.Take, new BlockPos(5, 6, 7), 12);
        Assert.Equal((IMessage)act, Protocol.Decode(Protocol.Encode(act).AsSpan(4)), "Mitnehmen");
        var layers = Enumerable.Range(1, Prospecting.MaxDrillReach).Select(i => (ushort)(i * 700)).ToArray();
        var state = new DrillStateMsg(new BlockPos(1, 2, 3), new DrillView(ItemIds.SteelDrillBit, 4, 7, layers, 0.25f, 0.9f, true));
        var back = (DrillStateMsg)Protocol.Decode(Protocol.Encode(state).AsSpan(4));
        Assert.True(back.Pos == state.Pos && back.View! with { Layers = layers } == state.View && back.View!.Layers.SequenceEqual(layers), "Stand");
        var gone = new DrillStateMsg(new BlockPos(1, 2, 3), null);
        Assert.Equal((IMessage)gone, Protocol.Decode(Protocol.Encode(gone).AsSpan(4)), "abgebaut");
        var core = new DrillCoreMsg(new DrillCore(-9, 64, 8, layers));
        var coreBack = (DrillCoreMsg)Protocol.Decode(Protocol.Encode(core).AsSpan(4));
        Assert.True(coreBack.Core with { Layers = layers } == core.Core && coreBack.Core.Layers.SequenceEqual(layers), "Kern");
        Assert.True(turn.Type == (MessageType)55 && act.Type == (MessageType)56 && state.Type == (MessageType)167 && core.Type == (MessageType)168, "vereinbarte Nummern");
    }

    [Test]
    public static void TheCoreInTheTrayHasOneSlicePerBlockAndAGapForACave()
    {
        ushort[] layers = [BlockIds.Sand, BlockIds.Air, BlockIds.Water, BlockIds.IronOre];
        int Triangles(params ushort[] l) => Models.DrillCoreMesh(l, 0, 1, 1).Indices.Count;
        Assert.Equal(0, Triangles(BlockIds.Air, BlockIds.Water), "Hohlraum und Wasser halten nichts");
        Assert.Equal(2 * Triangles(BlockIds.Stone), Triangles(layers), "zwei Scheiben für zwei feste Blöcke");
        Assert.Equal(Prospecting.MaxDrillReach * Triangles(BlockIds.Stone), Triangles([.. Enumerable.Repeat(BlockIds.Stone, Prospecting.MaxDrillReach)]), "auch der tiefste Kern passt in die Kiste");
        for (int facing = 0; facing < 4; facing++)
        {
            var m = Models.DrillCoreMesh([.. Enumerable.Repeat(BlockIds.Stone, Prospecting.MaxDrillReach)], facing, 1, 1);
            Assert.True(m.Positions.All(v => v is >= 0 and <= 1), $"Richtung {facing}: der Kern bleibt im Block ({m.Positions.Min():0.000} bis {m.Positions.Max():0.000})");
        }
        Assert.Equal("24 Blöcke, Eisen ab 17", DrillCore.LabelText(new DrillCore(0, 0, 0, [.. Enumerable.Repeat(BlockIds.Stone, 16), BlockIds.IronOre, .. Enumerable.Repeat(BlockIds.Stone, 7)]).Label()), "Kurzfassung");
        Assert.Equal("3 Blöcke, kein Erz", DrillCore.LabelText(new DrillCore(0, 0, 0, [BlockIds.Stone, BlockIds.Stone, BlockIds.Air]).Label()), "Kurzfassung ohne Erz");
    }

    [Test]
    public static void OnTheHighestLevelAHoleOftenHitsOre()
    {
        // Lohnt sich das Bohren? Zufällige Stellen, an denen Hammer und Karte die höchste Stufe melden, dann ein Loch von der Oberfläche.
        // Gelesen wird die Gesteinssäule ohne Höhlen und Boden. Gegen fertige Chunks verglichen (Dezember 2026, 543 Löcher): bei Kupfer, Zinn und
        // Eisen höchstens 1,2 Punkte zu viel, bei Kohle höchstens 4. Zusammen über sechs Startzahlen: Eine einzelne streut bei Zinn und Wismut um
        // vier Punkte nach beiden Seiten (gemessen über zwölf), da entschiede der Zufall
        int c = WorldConstants.WorldCenter;
        int[] kinds = [OreScan.Copper, OreScan.Tin, OreScan.Iron, OreScan.Coal, OreScan.Zinc, OreScan.Bismuth];
        int[] reaches = [Prospecting.DrillReach, Prospecting.BitOf(ItemIds.IronDrillBit)!.Reach, Prospecting.MaxDrillReach];
        var results = new (double Holes, double[] Hits, int Bored)[6, kinds.Length];
        Parallel.For(0, results.GetLength(0), s =>
        {
            var gen = new TerrainGenerator(((long[])[4711, 12345, 20261224, 777, 99, 31337])[s]);
            var rng = new Random(11);
            var near = gen.DepositsNear(c, c, 2000);
            for (int k = 0; k < kinds.Length; k++) results[s, k] = Bore(gen, near, rng, kinds[k]);
        });
        for (int k = 0; k < kinds.Length; k++)
        {
            var all = Enumerable.Range(0, results.GetLength(0)).Select(s => results[s, k]).ToList();
            double holes = all.Sum(r => r.Holes);
            int bored = all.Sum(r => r.Bored);
            double[] hits = [.. Enumerable.Range(0, 3).Select(r => all.Sum(a => a.Hits[r]))];
            string name = OreScan.Kinds[kinds[k]].Name;
            Console.WriteLine($"    {name}: {bored} Löcher auf Stufe 5, Treffer bis {string.Join(" / ", reaches)} Blöcke: " + string.Join(" / ", hits.Select(h => $"{100 * h / holes:0.0} %"))
                + $"; je Startzahl bis {reaches[0]}: " + string.Join(" ", all.Select(r => $"{100 * r.Hits[0] / r.Holes:0}")));
            Assert.True(all.All(r => r.Bored >= 40) && hits[0] >= 0.25 * holes && hits[2] >= 0.55 * holes, $"{name}: ein Loch auf der höchsten Stufe lohnt sich ({hits[0] / holes:0.00} und {hits[2] / holes:0.00} bei {bored} Löchern)");
        }

        static (double Holes, double[] Hits, int Bored) Bore(TerrainGenerator gen, IReadOnlyList<Deposit> near, Random rng, int kind)
        {
            // Große Lager zählen mehr: Auf ihnen steht man öfter
            double holes = 0;
            int[] reaches = [Prospecting.DrillReach, Prospecting.BitOf(ItemIds.IronDrillBit)!.Reach, Prospecting.MaxDrillReach];
            var hits = new double[3];
            int bored = 0;
            var deposits = near.Where(d => OreTraces.KindOf(d.Kind) == kind).OrderBy(_ => rng.Next()).Take(120).ToList();
            foreach (var d in deposits)
            for (int i = 0; i < 10; i++)
            {
                double weight = d.HalfX * d.HalfZ;
                int x = d.X + rng.Next(-d.HalfX, d.HalfX + 1), z = d.Z + rng.Next(-d.HalfZ, d.HalfZ + 1);
                if (d.EdgeDistance(x, z) > 0) continue; // im Umriss des Lagers: Linse, Gang oder Flöz
                int top = gen.SurfaceHeight(x, z);
                if (top < WorldConstants.SeaLevel) continue; // auf dem Meer steht kein Bohrer
                if (bored++ < 3) Assert.Equal(OreTraces.MaxLevel, (int)OreTraces.At(gen, x, z)[kind], "höchste Stufe");
                holes += weight;
                // wie RockAt, aber die Lager der Säule nur einmal gesucht: In jedem Block gilt das erste, das ihn führt
                var column = gen.DepositsNear(x, z, 0).Where(o => o.Kind < DepositKind.Chromite).Select(o => gen.SliceOf(o, x, z)).ToList();
                int first = Enumerable.Range(0, Prospecting.MaxDrillReach).FirstOrDefault(y => column.FindIndex(o => o.Holds(top - y)) is >= 0 and var o && OreTraces.KindOf(column[o].Deposit.Kind) == kind, 99);
                for (int r = 0; r < 3; r++) if (first < reaches[r]) hits[r] += weight;
            }
            return (holes, hits, bored);
        }
    }
}
