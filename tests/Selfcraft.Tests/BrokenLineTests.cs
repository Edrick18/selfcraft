using System.Diagnostics;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Abgerissene Leitungen und Fehler bei einem einzelnen Spieler dürfen die anderen nicht aufhalten.</summary>
public static class BrokenLineTests
{
    private sealed class Two : IDisposable
    {
        public readonly string Dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly BadLine Line;
        public readonly ClientIdentity Key = ClientIdentity.Create();
        public readonly GameClient Anna;
        public GameClient Bernd;
        public readonly List<string> Log = [];
        public readonly HashSet<int> Others = [];
        public readonly List<string> Heard = []; // Chat bei Bernd

        /// <summary>Wen Annas Spiel gerade als Mitspieler führt.</summary>
        public void Hear(ClientEvent e)
        {
            if (e is ClientEvent.PlayerJoined j) Others.Add(j.Id);
            if (e is ClientEvent.PlayerLeft l) Others.Remove(l.Id);
        }

        public Two()
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = System.Net.IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"],
                SpawnCreatures = false, AutosaveInterval = TimeSpan.FromSeconds(3),
            });
            Server.Log += line => { lock (Log) Log.Add(line); };
            Server.Start();
            Line = new BadLine(Server.Port, LineQuality.Good, 1);
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Bernd = Join(Line.Port);
            Until(() => Server.NameBoundForTest("Bernd"), "Bernds Name ist gebunden");
        }

        public GameClient Join(int port, ClientIdentity? key = null) => GameClient.Connect("127.0.0.1", port, "Bernd", TimeSpan.FromSeconds(10), identity: key ?? Key);

        public void Until(Func<bool> done, string what, int ms = 30000) => Assert.Eventually(done, () => { Anna.Poll(Hear); if (!Line.Frozen) Bernd.Poll(e => { if (e is ClientEvent.Chat c) Heard.Add(c.Text); }); }, what, ms);

        public bool Logged(string text) { lock (Log) return Log.Any(l => l.Contains(text)); }

        public void Dispose()
        {
            Line.Dispose();
            Anna.Dispose();
            Bernd.Dispose();
            Server.Dispose();
            MechanicsTests.Cleanup(Dir);
        }
    }

    /// <summary>Das Netzkabel ist gezogen, niemand erfährt es. Der Spieler kommt über eine neue Leitung wieder und hat alles dabei.</summary>
    [Test]
    public static void WhoseLineWentDeadTakesHisOwnPlaceAgain()
    {
        using var g = new Two();
        g.Server.ClearInventoryForTest("Bernd");
        g.Server.SetSlotForTest("Bernd", 3, new ItemStack(ItemIds.Flint, 17));
        g.Until(() => g.Bernd.Inventory[3].Count == 17, "Feuersteine");

        // Solange er antwortet, kommt niemand an seine Stelle, auch nicht mit demselben Ausweis (ein zweites Fenster)
        Assert.True(Refused(g, g.Key).Contains("schon da"), "ein zweites Fenster bleibt draußen");
        g.Line.Frozen = true;
        var old = g.Bernd;
        var watch = Stopwatch.StartNew();
        Assert.True(Refused(g, ClientIdentity.Create()).Contains("gehört"), "ein Fremder kommt auch dann nicht an seine Stelle");
        GameClient? back = null;
        while (back is null && watch.Elapsed.TotalSeconds < 20)
        {
            try { back = g.Join(g.Server.Port); }
            catch (IOException) { Thread.Sleep(250); g.Anna.Poll(g.Hear); }
        }
        Assert.True(back is not null, "nach zwanzig Sekunden ist er wieder da");
        Assert.True(watch.Elapsed.TotalSeconds < 10, $"es dauert nicht lange ({watch.Elapsed.TotalSeconds:0.0} s)");
        g.Line.Frozen = false;
        g.Bernd = back!;
        g.Until(() => g.Bernd.Inventory[3] is { Id: ItemIds.Flint, Count: 17 }, "sein Gepäck ist da");
        string? reason = null;
        g.Until(() => { old.Poll(e => { if (e is ClientEvent.Disconnected d) reason = d.Reason; }); return reason is not null; }, "die alte Verbindung endet");
        g.Until(() => g.Others.Count == 1, "Anna sieht ihn einmal");
        Assert.Equal(1, g.Server.OnlinePlayers.Count(n => n == "Bernd"), "einmal auf dem Server");
        old.Dispose();
    }

    private static string Refused(Two g, ClientIdentity key)
    {
        try { g.Join(g.Server.Port, key).Dispose(); return "herein"; }
        catch (IOException e) { return e.Message; }
    }

    /// <summary>Jemand wird hinausgeworfen, dessen Leitung nichts mehr abnimmt: Der Takt läuft weiter.</summary>
    [Test]
    public static void ThrowingOutAStuckPlayerDoesNotStopTheServer()
    {
        using var g = new Two();
        g.Line.Frozen = true;
        // so viel, dass der Rest nicht mehr in die Leitung passt
        Assert.True(g.Server.StuffLineForTest("Bernd", 12_000_000) > 0, "die Leitung ist verstopft");
        g.Server.PaceForTest();
        g.Server.RunCommand("kick Bernd");
        g.Until(() => g.Others.Count == 0, "er ist fort");
        g.Server.HoldForTest(() => { }); // der Takt des Hinauswurfs ist gezählt
        double longest = g.Server.PaceForTest().Longest;
        Assert.True(longest < 1000, $"der Takt stand {longest:0} ms still");
    }

    /// <summary>
    /// Auf einer schmalen Leitung kommt neues Land langsam, aber was man tut, kommt sofort an: Der Server stopft nur so viele Chunks hinein, wie gerade
    /// hindurchgehen.
    /// </summary>
    [Test]
    public static void ANarrowLineStillAnswersWhileTheLandLoads()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = System.Net.IPAddress.Loopback, ViewDistance = 8, Admins = ["Bernd"], SpawnCreatures = false,
            });
            server.Start();
            using var line = new BadLine(server.Port, new LineQuality("schmal", 0.02, 0, Rate: 250_000), 1);
            using var bernd = GameClient.Connect("127.0.0.1", line.Port, "Bernd", TimeSpan.FromSeconds(30));
            bernd.WishViewDistance(8);
            int ground = 0, worst = 0;
            void Wait(Func<bool> done, double seconds)
            {
                var watch = Stopwatch.StartNew();
                while (!done() && watch.Elapsed.TotalSeconds < seconds) { bernd.Poll(_ => { }); Thread.Sleep(5); server.HoldForTest(() => worst = Math.Max(worst, server.LagForTest("Bernd"))); }
            }
            Wait(() => false, 12);
            ground = bernd.World.Count;
            int atJoin = worst;
            worst = 0;
            long down = line.Down;
            bernd.SendChat($"/tp {bernd.StartPosition.X + 700:0} 150 {bernd.StartPosition.Z:0}");
            Wait(() => false, 15);
            Console.WriteLine($"  schmale Leitung: beim Beitritt bis {atJoin} ms, nach dem Sprung bis {worst} ms; {ground} Chunks nach 12 s, {(line.Down - down) / 15 / 1024} KB/s");
            Assert.True(worst < 3000, $"bis zu {worst} ms, bis eine Handlung ankommt");
            Assert.True(line.Down - down > 15 * 250_000 * 0.6, $"die Leitung ist dabei ausgenutzt ({(line.Down - down) / 15 / 1024} KB/s)");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    /// <summary>Scheitert der Server an der Nachricht des einen, geht es für alle anderen weiter, und gespeichert wird auch.</summary>
    [Test]
    public static void AFaultInOneMessageHitsNobodyElse()
    {
        using var g = new Two();
        int ticks = 0;
        g.Server.FaultForTest = (name, msg) =>
        {
            if (name is null) ticks++;
            if (name == "Bernd" && msg is ChatSendMsg) throw new InvalidOperationException("Absicht");
        };
        g.Bernd.SendChat("Hallo");
        g.Until(() => g.Logged("Fehler bei ChatSend von Bernd"), "der Fehler steht im Protokoll");
        g.Anna.SendChat("Ich bin noch da");
        g.Until(() => g.Heard.Any(t => t.Contains("noch da")), "Annas Nachricht kommt an");
        Assert.True(ticks > 0 && !g.Logged("Fehler im Server-Takt"), "kein Takt brach ab");

        // ein Fehler in jedem Takt: Die Uhr kommt trotzdem weiter an, und der Stand wird gespeichert
        g.Server.FaultForTest = (name, _) => { if (name is null) throw new InvalidOperationException("Absicht"); };
        var from = DateTime.UtcNow;
        g.Until(() => Directory.EnumerateFiles(g.Dir, "*.json", SearchOption.AllDirectories).Any(f => File.GetLastWriteTimeUtc(f) > from.AddSeconds(1)), "trotzdem gespeichert");
        g.Server.FaultForTest = null;
    }

    /// <summary>
    /// Auf einer langsamen Leitung kommt das Land stückweise: Ist der eigene Chunk schon da und der darunter noch nicht, fiel man durch die Lücke, steckte danach
    /// im Gestein oder kam tiefer unten um. Man wartet stattdessen, bis der Boden da ist, und steht dann darauf.
    /// </summary>
    [Test]
    public static void NobodyFallsThroughLandThatIsStillOnItsWay()
    {
        const int size = WorldConstants.ChunkSize, floor = size * 4; // die Oberfläche liegt genau auf der Grenze zweier Chunks
        foreach (double height in new[] { 0.0, 0.3, 6.0 })
        {
            var world = new ChunkMap();
            world.PutChunk(new Chunk(new ChunkPos(0, 4, 0)));
            var body = new PlayerBody { Position = new Vec3d(8.5, floor + height, 8.5) };
            for (int i = 0; i < 180; i++) body.Step(world, default, 1.0 / 60);
            Assert.True(body.Position.Y >= floor, $"aus {height} Blöcken Höhe durch den fehlenden Boden gefallen, bis {body.Position.Y - floor:0.00}");

            var ground = new Chunk(new ChunkPos(0, 3, 0));
            for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
            for (int z = 0; z < size; z++) ground.Set(x, y, z, BlockIds.Granite);
            world.PutChunk(ground);
            for (int i = 0; i < 180; i++) body.Step(world, new MoveInput(0, 0, false, false, false), 1.0 / 60);
            Assert.True(body.OnGround && Math.Abs(body.Position.Y - floor) < 0.01, $"steht nicht auf dem Boden, als er da ist: {body.Position.Y - floor:0.00}");
        }
    }
}
