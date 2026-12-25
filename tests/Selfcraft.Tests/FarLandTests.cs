using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fernland: Auswahl der Kacheln, ihr Weg über das Netz und dass sie zum echten Land passen.</summary>
public static class FarLandTests
{
    [Test]
    public static void TilesCoverTheLandExactlyOnce()
    {
        foreach (var (x, z, distance, sharpness) in new[] { (512000, 512000, 4096, 128), (511987, 512345, 1500, 64), (77, 3, 8192, 128) })
        {
            var tiles = FarLand.Around(x, z, distance, sharpness);
            for (int dz = -distance; dz <= distance; dz += 97)
            for (int dx = -distance; dx <= distance; dx += 101)
                Assert.Equal(1, tiles.Count(t => t.Away(x + dx, z + dz) == 0), $"Säule {dx}, {dz} gehört zu genau einer Kachel");
            foreach (var t in tiles) Assert.True(t.Level == 0 || t.Cell * sharpness <= t.Away(x, z), $"{t} ist fein genug");
            Assert.True(tiles.Zip(tiles.Skip(1)).All(p => p.First.Away(x, z) <= p.Second.Away(x, z)), "nahe zuerst");
        }
        Assert.Equal(0, FarLand.Around(0, 0, 0, 128).Count, "ausgeschaltet: keine");
    }

    [Test]
    public static void ParentAndChildCoverTheSameLand()
    {
        var key = new FarKey(3, -5, 7);
        for (int i = 0; i < 4; i++)
        {
            var c = key.Child(i);
            Assert.True(c.Parent == key && c.MinX >= key.MinX && c.MinZ >= key.MinZ && c.MinX + c.Span <= key.MinX + key.Span && c.MinZ + c.Span <= key.MinZ + key.Span, $"Kind {i}");
        }
    }

    [Test]
    public static void TileSurvivesTheNetwork()
    {
        // Kaltes Land mit Schnee im Winter, und die feinste Stufe im geschlossenen Wald: dort ist am meisten zu packen
        var cold = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -9 }.FarTileAt(new FarKey(2, 1000, 1001));
        Assert.True(cold.Frost.Any(f => f != 0), "hier wird es im Winter weiß");
        var cliffs = FarTruthTests.Cliffs;
        int span = FarLand.SpanOf(0), at = WorldConstants.WorldCenter;
        var wood = new TerrainGenerator(cliffs.Seed) { MeanTemperature = (_, _) => cliffs.Mean, Distant = true }.FarTileAt(new FarKey(0, (at + cliffs.X) / span, (at + cliffs.Z) / span));
        Assert.True(wood.Under.Any(u => u > 0) && wood.Wood.Count(b => b != 0) > 100 && wood.Stem.Any(b => b != 0), "hier stehen Bäume mit Luft unter der Krone");
        Assert.True(wood.Litter.Any(l => l > 0) && Enumerable.Range(0, wood.Ground.Length).Count(i => wood.LayersAt(i).Length > 1) > 50, "über Laubstreu und an geschichtetem Fels");
        var full = new FarTile(new FarKey(1, 3, 4)); // mehr Schichten, als hineinpassen: die überzähligen fallen weg
        for (int i = 0; i < full.Ground.Length; i++) full.SetLayers(i, [.. Enumerable.Range(0, 30).Select(k => new FarLayer((ushort)(BlockIds.Stone + k), (byte)(200 - k * 2 - i % 5)))]);
        Assert.True(full.LayersAt(0).Length == FarTile.LayersPerCell && full.LayersAt(full.Ground.Length - 1).IsEmpty, "je Zelle und je Kachel gibt es eine Grenze");
        foreach (var (tile, most) in new[] { (cold, 22_000), (wood, 25_000), (full, 60_000) })
        {
            using var s = new MemoryStream();
            tile.Write(new BinaryWriter(s));
            s.Position = 0;
            var back = FarTile.Read(new BinaryReader(s));
            Assert.True(back.Key == tile.Key && back.Ground.SequenceEqual(tile.Ground) && back.Water.SequenceEqual(tile.Water) && back.Crown.SequenceEqual(tile.Crown)
                && back.Under.SequenceEqual(tile.Under) && back.Wood.SequenceEqual(tile.Wood) && back.Stem.SequenceEqual(tile.Stem)
                && back.Temperature.SequenceEqual(tile.Temperature) && back.Rain.SequenceEqual(tile.Rain) && back.Top.SequenceEqual(tile.Top)
                && back.Flank.SequenceEqual(tile.Flank) && back.Leaves.SequenceEqual(tile.Leaves) && back.Frost.SequenceEqual(tile.Frost) && back.Litter.SequenceEqual(tile.Litter)
                && Enumerable.Range(0, tile.Ground.Length).All(i => back.LayersAt(i).SequenceEqual(tile.LayersAt(i))), "alles kommt an, wie es war");
            Assert.True(s.Length < most, $"{tile.Key}: gepackt klein genug: {s.Length} Bytes");
        }
    }

    [Test]
    public static void ServerAnswersEveryWish()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false, FarDistance = 2048 });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            Assert.Equal(2048, a.FarLimit, "Der Server nennt, wie weit er Fernland zeigt");
            var feet = a.StartPosition.ToBlockPos();
            var want = FarLand.Around(feet.X, feet.Z, 1024, 32);
            var got = new Dictionary<FarKey, FarTile>();
            Assert.Eventually(() =>
            {
                while (a.FarArrived.TryDequeue(out var tile)) got.Add(tile.Key, tile);
                a.WishFarLand(want.Where(k => !got.ContainsKey(k)));
                return got.Count == want.Count;
            }, () => a.Poll(_ => { }), $"alle {want.Count} Kacheln kommen, jede einmal", timeoutMs: 60000); // auf einem vollen Rechner dauert es über 15 Sekunden
            Assert.Equal(0, a.FarWaiting, "nichts ist mehr offen");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
