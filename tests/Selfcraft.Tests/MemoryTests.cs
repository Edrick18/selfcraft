using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Arbeitsspeicher: Was geteilt, gepackt oder weggelassen wird, darf man nirgends merken.</summary>
public static class MemoryTests
{
    /// <summary>In der eigenen Welt liegen Server und Spiel auf denselben Blockfeldern; ändert einer etwas, merkt es der andere erst durch die Nachricht.</summary>
    [Test]
    public static void OwnWorldKeepsItsBlocksOnce() => WithServer("Anna", (server, anna) =>
    {
        Assert.Eventually(() => server.SharedForTest(anna.World) is { Full: > 20 } s && s.Shared >= s.Full * 9 / 10, () => anna.Poll(_ => { }), "fast alle Blockfelder geteilt", 60000);

        var theirs = anna.World.All.First(c => !c.IsUniform && server.SharedForTest(Only(c)).Shared == 1);
        var at = new BlockPos(theirs.Pos.X * 32 + 3, theirs.Pos.Y * 32 + 4, theirs.Pos.Z * 32 + 5);
        ushort before = theirs.Get(3, 4, 5), other = before == BlockIds.Stone ? BlockIds.Dirt : BlockIds.Stone;
        var all = new ushort[WorldConstants.ChunkVolume];
        theirs.CopyTo(all);

        // Der Server ändert sein Feld: Beim Spieler steht bis zur Nachricht alles wie zuvor
        server.SetBlocks([(at, other)]);
        Assert.Equal(before, theirs.Get(3, 4, 5), "das Spiel hat noch keine Nachricht verarbeitet");
        Assert.Equal(0, server.SharedForTest(Only(theirs)).Shared, "der Server schreibt in ein eigenes Feld");
        Assert.Eventually(() => anna.World.GetBlock(at) == other, () => anna.Poll(_ => { }), "die Änderung kommt an", 10000);
        var now = new ushort[WorldConstants.ChunkVolume];
        anna.World.GetChunk(at.Chunk)!.CopyTo(now);
        all[Chunk.Index(3, 4, 5)] = other;
        int differ = Enumerable.Range(0, all.Length).Count(i => all[i] != now[i]);
        Assert.True(differ < 20, $"sonst blieb alles gleich: {differ} andere Blöcke"); // ringsum darf etwas nachrutschen
    });

    /// <summary>Auch wer viele Stellen auf einmal ändert (Bauwerkzeuge), schreibt vorher ab.</summary>
    [Test]
    public static void ManyCellsAtOnceAreWrittenIntoAnOwnCopy() => WithServer("Anna", (server, anna) =>
    {
        Assert.Eventually(() => server.SharedForTest(anna.World).Shared > 20, () => anna.Poll(_ => { }), "Blockfelder geteilt", 60000);
        var theirs = anna.World.All.First(c => !c.IsUniform && server.SharedForTest(Only(c)).Shared == 1);
        ushort before = theirs.Get(3, 4, 5), other = before == BlockIds.Stone ? BlockIds.Dirt : BlockIds.Stone;
        server.ApplyForTest(theirs.Pos, [(ushort)Chunk.Index(3, 4, 5)], [other]);
        Assert.Equal(other, server.ChunkForTest(theirs.Pos).Chunk.Get(3, 4, 5), "beim Server steht das Neue");
        Assert.Equal(before, theirs.Get(3, 4, 5), "das Spiel hat noch keine Nachricht verarbeitet");
        Assert.Equal(0, server.SharedForTest(Only(theirs)).Shared, "und der Server ein eigenes Feld");
    });

    /// <summary>Und umgekehrt: Was das Spiel schon zeigt, bevor der Server es bestätigt, steht nicht heimlich in der Welt des Servers.</summary>
    [Test]
    public static void GameWritesIntoItsOwnCopy() => WithServer("Anna", (server, anna) =>
    {
        Assert.Eventually(() => server.SharedForTest(anna.World).Shared > 20, () => anna.Poll(_ => { }), "Blockfelder geteilt", 60000);
        var mine = anna.World.All.First(c => !c.IsUniform && server.SharedForTest(Only(c)).Shared == 1);
        ushort before = mine.Get(7, 8, 9);
        mine.Set(7, 8, 9, before == BlockIds.Stone ? BlockIds.Dirt : BlockIds.Stone);
        Assert.Equal(before, server.ChunkForTest(mine.Pos).Chunk.Get(7, 8, 9), "beim Server unverändert");
    });

    [Test]
    public static void GuestsGetTheirOwnBlocks() => WithServer(null, (server, anna) =>
    {
        Assert.Eventually(() => server.SharedForTest(anna.World).Full > 20, () => anna.Poll(_ => { }), "Land angekommen", 60000);
        Assert.Equal(0, server.SharedForTest(anna.World).Shared, "ohne eigenen Spieler teilt der Server nichts");
    });

    private static ChunkMap Only(Chunk c)
    {
        var map = new ChunkMap();
        map.PutChunk(c);
        return map;
    }

    private static void WithServer(string? owner, Action<GameServer, GameClient> test)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 3, SpawnCreatures = false, LocalPlayer = owner,
            });
            server.Start();
            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            test(server, anna);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    /// <summary>Die Bilder der Fächer liegen gepackt, und jedes kommt Byte für Byte heraus, auch wenn die Zeichenfläche schon für andere diente.</summary>
    [Test]
    public static void SlotPicturesComeBackExactly()
    {
        var ids = Core.Items.ItemCatalog.Listed.Where(d => BodyIcons.Is(d.Id)).Select(d => d.Id).Where((_, i) => i % 61 == 0).ToList();
        Assert.True(ids.Count > 50, $"{ids.Count} Bilder");
        var first = ids.Select(BodyIcons.Image).ToList();
        for (int i = ids.Count - 1; i >= 0; i--)
        {
            Assert.True(BodyIcons.Image(ids[i]).SequenceEqual(first[i]), $"{ids[i]}: zweimal dasselbe Bild");
            Assert.True(BodyIcons.Render(ids[i]).SequenceEqual(first[i]), $"{ids[i]}: neu gezeichnet gleich");
        }
    }

    /// <summary>Der Vorrat der Netze bleibt unter seiner Grenze, wirft das Älteste zuerst hinaus und verzählt sich auch beim Ersetzen nicht.</summary>
    [Test]
    public static void MeshShelfStaysSmall()
    {
        static MeshData Of(int corners)
        {
            var m = new MeshData();
            for (int i = 0; i < corners * 3; i++) m.Positions.Add(i);
            return m;
        }
        var shelf = new MeshShelf<int>(100);
        for (int i = 0; i < 5; i++) shelf.Put(i, Of(30));
        Assert.Equal(90, shelf.Corners, "drei zu 30 Ecken passen");
        Assert.True(!shelf.TryGetValue(0, out _) && !shelf.TryGetValue(1, out _) && shelf.TryGetValue(2, out _) && shelf.TryGetValue(4, out _), "die ältesten gingen");
        shelf.Put(4, Of(10));
        Assert.Equal(70, shelf.Corners, "ersetzt, nicht dazugezählt");
        shelf.Put(9, Of(500));
        Assert.True(shelf.Corners == 500 && shelf.TryGetValue(9, out _), "ein übergroßes steht allein da");
        shelf.Put(10, Of(20));
        Assert.Equal(20, shelf.Corners, "und geht als Nächstes");
    }

    /// <summary>Ein Gegenstand, der aus dem Vorrat fiel, sieht neu gebaut genauso aus.</summary>
    [Test]
    public static void ItemShapesAreTheSameWhenBuiltAgain()
    {
        var ids = Core.Items.ItemCatalog.Listed.Select(d => d.Id).ToList();
        var some = ids.Where((_, i) => i % 97 == 0).ToList();
        var first = some.Select(Models.Item).ToList();
        foreach (ushort id in ids) Models.Item(id); // mehr, als der Vorrat fasst
        int again = 0;
        for (int i = 0; i < some.Count; i++)
        {
            var m = Models.Item(some[i]);
            if (!ReferenceEquals(m, first[i])) again++;
            Assert.True(m.Positions.SequenceEqual(first[i].Positions) && m.Normals.SequenceEqual(first[i].Normals) && m.Uvs.SequenceEqual(first[i].Uvs) && m.Layers.SequenceEqual(first[i].Layers)
                && m.Covers.SequenceEqual(first[i].Covers) && m.Indices.SequenceEqual(first[i].Indices), $"Gegenstand {some[i]}");
        }
        Assert.True(again > some.Count / 2, $"{again} von {some.Count} waren hinausgefallen");
    }

    /// <summary>Wasser und Land haben getrennte Vorräte: Aus einem gemeinsamen nahm jedes Netz einmal das Land auf und blieb so groß.</summary>
    [Test]
    public static void WaterNeverGetsTheRoomOfLand()
    {
        var chunks = new ChunkMap();
        for (int y = 0; y < 2; y++) chunks.PutChunk(new Chunk(new ChunkPos(0, y, 0), y == 0 ? BlockIds.Stone : BlockIds.Air));
        for (int i = 0; i < 30; i++)
        {
            var r = ChunkMesher.Build(chunks, new ChunkPos(0, 0, 0));
            r.Opaque.Recycle();
            r.Liquid.Recycle();
            var (land, liquid) = MeshData.SpareForTest;
            Assert.True(land <= MeshData.MostSpare + 8 && liquid <= MeshData.MostSpare + 8, $"begrenzt: {land} und {liquid}"); // andere Prüfungen bauen zugleich
        }
    }
}
