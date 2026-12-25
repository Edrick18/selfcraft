using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Buchführung des Fernlands: Beim Gehen, Fliegen und Springen ist jede Säule genau einmal zu sehen, einmal grob oder einmal echt.</summary>
public static class FarViewTests
{
    private sealed record Mesh(FarView<Mesh>.Order Order);

    /// <summary>Ein Spiel ohne Bild: Chunks und Kacheln kommen mit Verzögerung und in wilder Reihenfolge.</summary>
    private sealed class Play(int seed, int distance, int sharpness, int chunks)
    {
        public readonly FarView<Mesh> View = new();
        public readonly Random Random = new(seed);
        public double X = 512_000, Z = 512_000;
        private int _now;
        private readonly Dictionary<FarKey, int> _coming = new();
        private readonly List<(FarView<Mesh>.Order Order, int When)> _building = new();
        private readonly Dictionary<FarKey, Mesh> _drawn = new();
        private readonly Dictionary<(int X, int Z), int> _loaded = new(); // Säule und seit wann
        private readonly HashSet<(int X, int Z)> _whole = new(), _left = new();
        public int Built, Swaps;

        public (int X, int Z) Here => ((int)Math.Floor(X) >> 5, (int)Math.Floor(Z) >> 5);

        public void Tick()
        {
            _now++;
            var here = Here;
            // Der Server: ein Kreis, das Nahe zuerst; weg geht, was außerhalb des Quadrats liegt
            foreach (var c in _loaded.Keys.Where(c => Math.Abs(c.X - here.X) > chunks + 1 || Math.Abs(c.Z - here.Z) > chunks + 1).ToList())
            {
                _loaded.Remove(c);
                bool whole = _whole.Remove(c), kept = false;
                for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++) kept = View.ChunkLeft(new ChunkPos(c.X, y, c.Z));
                if (kept && whole) _left.Add(c);
                Assert.True(!kept || _left.Contains(c), "stehen bleibt nur, was fertig war");
            }
            var circle = from dz in Enumerable.Range(-chunks, 2 * chunks + 1) from dx in Enumerable.Range(-chunks, 2 * chunks + 1)
                where dx * dx + dz * dz <= chunks * chunks + chunks && !_loaded.ContainsKey((here.X + dx, here.Z + dz)) orderby dx * dx + dz * dz select (X: here.X + dx, Z: here.Z + dz);
            foreach (var c in circle.Take(6).ToList())
            {
                _loaded[c] = _now;
                for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++) View.ChunkCame(new ChunkPos(c.X, y, c.Z));
            }
            foreach (var c in View.Coming.ToList())
            {
                Assert.True(_loaded.ContainsKey(c) && !_whole.Contains(c), "nur geladene, unfertige Säulen warten");
                if (_now - _loaded[c] < 2 + (c.X * 7 + c.Z * 3 & 3) || Enumerable.Range(0, 9).Any(i => !_loaded.ContainsKey((c.X + i % 3 - 1, c.Z + i / 3 - 1)))) continue;
                _whole.Add(c);
                View.ColumnDone(c);
            }

            View.Aim((int)Math.Floor(X), (int)Math.Floor(Z), distance, sharpness);
            foreach (var key in View.Missing) _coming.TryAdd(key, _now + Random.Next(1, 25));
            foreach (var key in _coming.Where(p => p.Value <= _now).Select(p => p.Key).ToList())
            {
                _coming.Remove(key);
                View.Take(new FarTile(key));
            }
            foreach (var job in _building.Where(b => b.When <= _now).ToList())
            {
                _building.Remove(job);
                View.Finish(job.Order, new Mesh(job.Order));
            }
            while (_building.Count < 3 && View.Next() is { } order)
            {
                Built++;
                Assert.True(_building.All(b => b.Order.Key != order.Key), "nie zweimal dieselbe Kachel zugleich");
                _building.Add((order, _now + Random.Next(1, 4)));
            }

            View.Settle();
            foreach (var (key, mesh) in View.Hide) Assert.True(_drawn.Remove(key, out var old) && old == mesh, $"{key} war zu sehen");
            foreach (var (key, mesh) in View.Show) Assert.True(_drawn.TryAdd(key, mesh), $"{key} kommt nur einmal");
            foreach (var c in View.Gone) _left.Remove(c);
            Swaps += View.Show.Count;
            View.Show.Clear();
            View.Hide.Clear();
            View.Gone.Clear();
            View.Turned.Clear();
            View.Wasted.Clear();
        }

        /// <summary>Wie oft das Land der Säule zu sehen ist.</summary>
        public int Seen((int X, int Z) c)
        {
            int seen = _left.Contains(c) || _whole.Contains(c) && !View.Holds(c) ? 1 : 0;
            foreach (var (key, mesh) in _drawn)
            {
                if (key.Away(c.X << 5, c.Z << 5) > 0) continue;
                int columns = key.Span / 32;
                if (mesh.Order.Real is not { } real || !real[(c.Z - key.Z * columns) * columns + c.X - key.X * columns]) seen++;
            }
            return seen;
        }

        public void AssertWhole(string what)
        {
            var here = Here;
            int far = (distance - 384) / 32; // am äußersten Rand darf noch etwas unterwegs sein
            for (int dz = -far; dz <= far; dz += dz >= -14 && dz < 11 ? 1 : 7)
            for (int dx = -far; dx <= far; dx += dx >= -14 && dx < 11 ? 1 : 7)
                Assert.Equal(1, Seen((here.X + dx, here.Z + dz)), $"{what}: Säule {dx}, {dz} neben dem Spieler");
        }

        /// <summary>Jedes Netz hat die Seiten, die man von hier und acht Blöcke weiter sieht.</summary>
        public void AssertSides(string what)
        {
            foreach (var (key, mesh) in _drawn)
            {
                int seen = FarMesher.SidesSeen(key, (int)Math.Floor(X), (int)Math.Floor(Z), 8);
                Assert.True((mesh.Order.Sides & seen) == seen, $"{what}: {key} hat jede Seite, die man sieht");
            }
        }

        public void Rest(string what)
        {
            for (int i = 0; i < 4000 && (i < 30 || !View.Settled || View.Coming.Count != RimOf(chunks)); i++) Tick();
            Assert.True(View.Settled, $"{what}: kommt zur Ruhe");
            Assert.Equal(View.WantedCount, View.ShownCount, $"{what}: genau das Gewünschte ist zu sehen");
            Assert.True(!_whole.Any(View.Holds), $"{what}: jede fertige Säule zeigt sich selbst");
            Assert.Equal(0, _left.Count, $"{what}: nichts bleibt liegen");
        }

        private int RimOf(int r) => _loaded.Keys.Count(c => Enumerable.Range(0, 9).Any(i => !_loaded.ContainsKey((c.X + i % 3 - 1, c.Z + i / 3 - 1))));
    }

    [Test]
    public static void WalkingShowsEveryColumnExactlyOnce()
    {
        Parallel.For(0, 4, seed =>
        {
            var play = new Play(seed, 1024, seed % 2 == 0 ? 64 : 128, 6);
            play.Rest("am Anfang");
            play.AssertWhole("am Anfang");
            double angle = seed;
            for (int step = 0; step < 900; step++)
            {
                // Schneller als jeder Flug: 3 Blöcke je Bild, mit Kehrtwenden
                if (play.Random.Next(40) == 0) angle += play.Random.NextDouble() * 6;
                (play.X, play.Z) = (play.X + Math.Cos(angle) * 3, play.Z + Math.Sin(angle) * 3);
                play.Tick();
                if (step % 5 == 0) play.AssertWhole($"unterwegs, Bild {step}");
            }
            play.Rest("am Ziel");
            play.AssertWhole("am Ziel");
        });
    }

    [Test]
    public static void NobodySeesAMissingSide()
    {
        Parallel.For(0, 3, seed =>
        {
            var play = new Play(20 + seed, 2048, 96, 6);
            play.Rest("am Anfang");
            int built = play.Built;
            for (int step = 0; step < 900; step++)
            {
                // Ein Block je Bild, das sind immer noch 60 in der Sekunde
                (play.X, play.Z) = (play.X + Math.Cos(seed), play.Z + Math.Sin(seed));
                play.Tick();
                if (step % 10 == 0) play.AssertSides($"Bild {step}");
            }
            Assert.True(play.Built - built < 900, $"gut zwei Kacheln je Schritt der Auswahl und die am Rand der Chunks: {play.Built - built}");
        });
    }

    [Test]
    public static void AJumpEndsWithTheRightLand()
    {
        var play = new Play(5, 2048, 64, 6);
        play.Rest("am Anfang");
        foreach (var (dx, dz) in new[] { (700, 0), (40_000, -3000), (-1500, 1500) })
        {
            (play.X, play.Z) = (play.X + dx, play.Z + dz);
            for (int i = 0; i < 15; i++) play.Tick();
            play.Rest($"nach dem Sprung um {dx}, {dz}");
            play.AssertWhole($"nach dem Sprung um {dx}, {dz}");
        }
    }

    [Test]
    public static void StandingStillBuildsNothing()
    {
        var play = new Play(6, 1024, 128, 6);
        play.Rest("am Anfang");
        int built = play.Built;
        for (int i = 0; i < 200; i++)
        {
            play.X += i % 2 == 0 ? 12 : -12;
            play.Tick();
        }
        Assert.Equal(built, play.Built, "hin und her auf der Stelle kostet nichts");
    }

    [Test]
    public static void ChangesShowUpAndTheOldStaysUntilThen()
    {
        var view = new FarView<Mesh>();
        view.Aim(512_000, 512_000, 256, 128);
        var all = view.Missing.ToList();
        foreach (var key in all) view.Take(new FarTile(key));
        while (view.Next() is { } order) view.Finish(order, new Mesh(order));
        view.Settle();
        Assert.Equal(all.Count, view.Show.Count, "alles da");
        view.Show.Clear();
        view.Outdate(all[3]);
        view.Outdate(new FarKey(2, 7, 7));
        Assert.True(view.Missing.SequenceEqual([all[3]]), "nur die geänderte fehlt wieder");
        view.Settle();
        Assert.Equal(0, view.Hide.Count, "die alte bleibt zu sehen");
        var tile = new FarTile(all[3]);
        view.Take(tile);
        var next = view.Next()!;
        Assert.True(next.Tile == tile && view.Next() is null, "nur sie wird neu gebaut");
        view.Aim(512_000 + FarView<Mesh>.Step, 512_000, 256, 128); // wechselt mitten im Bau die Auswahl, geht nichts verloren
        view.Finish(next, new Mesh(next));
        view.Settle();
        Assert.True(view.Show.Any(s => s.Key == all[3] && s.Mesh.Order.Tile == tile) && view.Hide.Any(h => h.Key == all[3]), "neu gegen alt im selben Bild");

        // Ein neuer Tag: alles noch einmal, ohne dass etwas verschwindet
        foreach (var key in view.Missing.ToList()) view.Take(new FarTile(key));
        while (view.Next() is { } order) view.Finish(order, new Mesh(order));
        view.Settle();
        int shown = view.ShownCount;
        view.Repaint();
        view.Settle();
        Assert.Equal(shown, view.ShownCount, "bis zum neuen Netz steht das alte");
        int again = 0;
        while (view.Next() is { } order) { view.Finish(order, new Mesh(order)); again++; }
        Assert.Equal(shown, again, "jede Kachel einmal");
    }

    [Test]
    public static void SwitchedOffTheQueuesStayEmpty()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false, FarDistance = 1024 });
            server.FarTileForTest = key => new FarTile(key);
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var (feet, view) = (a.StartPosition.ToBlockPos(), new FarView<Mesh>());
            void Frame(int distance)
            {
                a.Poll(_ => { });
                view.Follow(a, feet.X, feet.Z, distance, 128);
                while (view.Next() is { } order) view.Finish(order, new Mesh(order));
                view.Settle();
            }
            Assert.Eventually(() => view.Settled && view.ShownCount > 0, () => Frame(4096), "das Fernland steht");
            Assert.Equal(FarLand.Around(feet.X, feet.Z, 1024, 128).Count, view.ShownCount, "so weit, wie der Server es zeigt");
            Assert.Equal(0, a.FarWaiting, "alle Wünsche sind erfüllt");

            Frame(0);
            Assert.True(view.ShownCount == 0 && view.Missing.Count == 0, "ausgeschaltet ist alles weg");
            int sent = a.FarWishesSent;
            var near = FarLand.Around(feet.X, feet.Z, 128, 128);
            for (int i = 0; i < 10; i++)
            {
                server.FarChangedForTest(near);
                Thread.Sleep(20);
                Frame(0);
                Assert.True(a.FarArrived.Count == 0 && a.FarStale.Count == 0, "was der Server noch meldet, bleibt nicht liegen");
            }
            Assert.Equal(sent, a.FarWishesSent, "und niemand fragt mehr");
            Assert.Eventually(() => view.Settled && view.ShownCount > 0, () => Frame(1024), "wieder eingeschaltet kommt alles zurück");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
