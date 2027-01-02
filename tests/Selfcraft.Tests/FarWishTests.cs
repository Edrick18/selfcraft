using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fernland: Jeder Wunsch endet beim Spiel, überholte fallen weg, und eine Kachel mit altem Stand wird noch einmal gefragt.</summary>
public static class FarWishTests
{
    [Test]
    public static void RefusedAndFailedWishesEndAndMayBeAskedAgain() => With(1024, (server, a, feet) =>
    {
        var ground = KeyAt(1, feet.X, feet.Z);
        FarKey broken = ground with { X = ground.X + 2 }, far = KeyAt(6, feet.X + 12_000, feet.Z), fine = KeyAt(0, feet.X + 900, feet.Z) with { Level = 9 };
        // Ein Kästchen hinter der erlaubten Weite: Dort sind sich Server und Spiel über den Ort des Spielers nicht ganz einig, darum kommt es noch
        var rim = Enumerable.Range(0, 64).Select(i => KeyAt(0, feet.X + 900 + i * 32, feet.Z)).First(k => k.Away(feet.X, feet.Z) is > 1024 and <= 1024 + FarDesk.Slack);
        int tries = 0;
        bool works = false;
        server.FarTileForTest = key =>
        {
            if (key != broken) return new FarTile(key);
            Interlocked.Increment(ref tries);
            return Volatile.Read(ref works) ? new FarTile(key) : throw new InvalidOperationException("geht gerade nicht");
        };
        var want = new List<FarKey> { ground, broken, far, fine, rim };
        void Pump()
        {
            a.WishFarLand(want);
            a.Poll(_ => { });
            while (a.FarArrived.TryDequeue(out var tile)) Assert.True(want.Remove(tile.Key), $"{tile.Key} kommt einmal");
        }
        Assert.Eventually(() => want.Count == 3 && a.FarWaiting == 0, Pump, "Auch was zu weit weg ist, was es nicht gibt und was scheitert, endet");
        Assert.True(want.SequenceEqual([broken, far, fine]), "der Rand kommt noch");
        int sent = a.FarWishesSent;
        for (int i = 0; i < 50; i++) { Pump(); Thread.Sleep(5); }
        Assert.Equal(1, tries, "nicht in jedem Bild noch einmal gefragt");
        Assert.Equal(sent, a.FarWishesSent, "und keine Nachricht je Bild");
        Volatile.Write(ref works, true);
        Assert.Eventually(() => !want.Contains(broken), Pump, "nach einer Weile fragt das Spiel wieder");
        Assert.Equal(2, tries, "dafür genügte ein zweiter Versuch");
    });

    [Test]
    public static void AfterAJumpTheOldWishesFallAway() => With(FarLand.MaxDistance, (server, a, feet) =>
    {
        var made = new List<FarKey>();
        using var gate = new SemaphoreSlim(0);
        server.FarTileForTest = key =>
        {
            lock (made) made.Add(key);
            gate.Wait(TimeSpan.FromSeconds(10));
            return new FarTile(key);
        };
        var here = FarLand.Around(feet.X, feet.Z, 8192, 128);
        Assert.True(here.Count > FarWishMsg.MostOpen, $"genug Wünsche für eine volle Liste: {here.Count}");
        Assert.Eventually(() => a.FarWaiting == FarWishMsg.MostOpen, () => { a.WishFarLand(here); a.Poll(_ => { }); }, "die Liste ist voll");
        Assert.Eventually(() => { lock (made) return made.Count > 0; }, () => { }, "der Server rechnet schon");
        Thread.Sleep(200);
        int before;
        lock (made) before = made.Count;

        var there = new BlockPos(feet.X + 6000, 200, feet.Z);
        server.RunCommand($"tp {there.X} {there.Y} {there.Z} Anna");
        var next = FarLand.Around(there.X, there.Z, 1024, 128);
        var got = new HashSet<FarKey>();
        a.WishFarLand(next);
        Thread.Sleep(200); // der Server liest den Wunsch im nächsten Takt
        gate.Release(1000);
        Assert.Eventually(() =>
        {
            while (a.FarArrived.TryDequeue(out var tile)) got.Add(tile.Key);
            return next.All(got.Contains);
        }, () => { a.WishFarLand(next.Where(k => !got.Contains(k))); a.Poll(_ => { }); }, "das Land am neuen Ort kommt");
        lock (made)
        {
            var stray = made.Skip(before).Where(k => !next.Contains(k)).ToList();
            Assert.Equal(0, stray.Count, "nach dem Sprung entsteht nichts Altes mehr");
        }
    });

    [Test]
    public static void AWishInTheTickOfTheJumpCountsForTheNewPlace() => With(4096, (server, a, feet) =>
    {
        server.FarTileForTest = key => new FarTile(key);
        var got = new List<FarKey>();
        void Pump() { a.Poll(_ => { }); while (a.FarArrived.TryDequeue(out var tile)) got.Add(tile.Key); }
        a.WishFarLand([KeyAt(0, feet.X, feet.Z)]);
        Assert.Eventually(() => got.Count == 1, Pump, "am alten Ort ist der Spieler bekannt");
        var next = FarLand.Around(feet.X + 9000, feet.Z, 256, 128);
        System.Threading.Tasks.Task? jump = null;
        server.HoldForTest(() =>
        {
            // eigener Thread: Aus dem gemeinsamen Vorrat käme der Sprung erst nach dem Wunsch an die Reihe, wenn dort noch Chunks gerechnet werden
            jump = System.Threading.Tasks.Task.Factory.StartNew(() => server.RunCommand($"tp {feet.X + 9000} 200 {feet.Z} Anna"), System.Threading.Tasks.TaskCreationOptions.LongRunning);
            Thread.Sleep(200);
            a.WishFarLand(next);
            Thread.Sleep(200);
        });
        Assert.Eventually(() => a.FarWaiting == 0, Pump, "alles ist beantwortet");
        jump!.Wait();
        Assert.Equal(1 + System.Math.Min(next.Count, FarWishMsg.Most), got.Count, "und nichts abgelehnt");
    });

    [Test]
    public static void ATileMadeBeforeAChangeIsAskedAgain() => With(2048, (server, a, feet) =>
    {
        var key = KeyAt(0, feet.X, feet.Z);
        int land = 1; // was dort gerade steht
        using var gate = new SemaphoreSlim(0);
        using var begun = new SemaphoreSlim(0);
        server.FarTileForTest = k =>
        {
            var tile = new FarTile(k);
            tile.Ground[0] = (byte)Volatile.Read(ref land);
            begun.Release();
            gate.Wait(TimeSpan.FromSeconds(10));
            return tile;
        };
        // So geht der Zeichner vor: erst Angekommenes übernehmen, dann merken, was veraltet ist
        int shown = 0;
        bool missing = true;
        void Pump()
        {
            a.Poll(_ => { });
            while (a.FarArrived.TryDequeue(out var tile)) (shown, missing) = (tile.Ground[0], false);
            while (a.FarStale.TryDequeue(out var stale)) missing |= stale == key;
            a.WishFarLand(missing ? [key] : []);
        }
        Pump();
        Assert.True(begun.Wait(10_000), "die Kachel entsteht");
        Volatile.Write(ref land, 2);
        server.FarChangedForTest([key]); // die Nachricht überholt die Kachel
        for (int i = 0; i < 20; i++) { Pump(); Thread.Sleep(5); }
        gate.Release(9);
        Assert.Eventually(() => shown == 2 && !missing, Pump, "der neue Stand kommt nach");
        for (int i = 0; i < 20; i++) { Pump(); Thread.Sleep(5); }
        Assert.True(shown == 2 && a.FarWaiting == 0, "und dabei bleibt es");

        Volatile.Write(ref land, 3);
        server.FarChangedForTest([key]);
        Assert.Eventually(() => shown == 3 && !missing, Pump, "auch eine fertige Kachel wird nach einer Änderung neu gerechnet");
    });

    [Test]
    public static void FinishedTilesServeTheNextPlayer() => With(2048, (server, a, feet) =>
    {
        server.FarTileForTest = key => new FarTile(key);
        var want = FarLand.Around(feet.X, feet.Z, 1024, 64);
        void Fetch(GameClient c)
        {
            var open = new HashSet<FarKey>(want);
            Assert.Eventually(() =>
            {
                while (c.FarArrived.TryDequeue(out var tile)) open.Remove(tile.Key);
                return open.Count == 0;
            }, () => { c.WishFarLand(want.Where(open.Contains)); c.Poll(_ => { }); }, "alle Kacheln kommen");
        }
        Fetch(a);
        Assert.Equal(want.Count, server.FarTilesMade, "jede einmal gerechnet");
        using var b = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        Fetch(b);
        Fetch(a);
        Assert.Equal(want.Count, server.FarTilesMade, "für den zweiten Spieler und beim Umkehren nichts neu");
    });

    [Test]
    public static void OnePlayerCannotFloodTheServer()
    {
        int made = 0;
        using var gate = new ManualResetEventSlim();
        using var desk = new FarDesk(key => { gate.Wait(); Interlocked.Increment(ref made); return new FarTile(key); }, 4096, 2, _ => { });
        var answers = new System.Collections.Concurrent.ConcurrentQueue<IMessage>();
        var seat = desk.Enter(answers.Enqueue, () => 0);
        desk.Move(seat, 512_000, 512_000);
        // Tausende feine Kacheln, quer durch die erlaubte Weite: Nur die nahen braucht je ein Spiel
        for (int row = -32; row < 32; row++) desk.Wish(seat, [.. Enumerable.Range(-32, 64).Select(i => new FarKey(0, 4000 + i, 4000 + row))], []);
        int refused = answers.OfType<FarRefuseMsg>().Sum(m => m.Keys.Count);
        Assert.True(refused >= 64 * 64 - FarWishMsg.MostOpen - 2, $"alles über der Obergrenze ist abgelehnt: {refused}");
        gate.Set();
        Assert.Eventually(() => answers.OfType<FarRefuseMsg>().Sum(m => m.Keys.Count) + answers.OfType<FarPackedMsg>().Count() == 64 * 64, () => { }, "jeder Wunsch hat genau eine Antwort");
        Assert.True(made <= FarWishMsg.MostOpen + 2, $"gerechnet nur, was offen sein durfte: {made}");
        desk.Wish(seat, [new FarKey(0, 4000 + 20, 4000)], []);
        Assert.True(answers.Last() is FarRefuseMsg, "eine feine Kachel in 2560 Blöcken Entfernung braucht niemand");
    }

    private static FarKey KeyAt(byte level, int x, int z) => new(level, x / FarLand.SpanOf(level), z / FarLand.SpanOf(level));

    private static void With(int distance, Action<GameServer, GameClient, BlockPos> act)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false, FarDistance = distance });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            act(server, a, a.StartPosition.ToBlockPos());
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
