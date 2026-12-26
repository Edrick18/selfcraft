using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class LightSpotsTests
{
    /// <summary>Stellen auf zwei Höhen über mehrere Chunksäulen, in einem Feld genug, dass sie sich beim ersten Fragen einen Ausschnitt teilen.</summary>
    private static List<BlockPos> Places()
    {
        var places = new List<BlockPos>();
        for (int x = -6; x <= 40; x += 5)
        for (int z = -3; z <= 37; z += 10)
            places.Add(new BlockPos(x, 101, z));
        places.Add(new BlockPos(3, 106, 3));
        places.Add(new BlockPos(30, 106, 3));
        return places;
    }

    private static void Settle(LightSpots spots)
    {
        for (int i = 0; i < 3; i++)
        {
            spots.Step(0.1);
            spots.Wait();
        }
    }

    private static void Same(ChunkMap map, LightSpots spots, string when)
    {
        foreach (var p in Places()) Assert.Equal(LightRegion.At(map, p.X, p.Y, p.Z), spots.At(p.X, p.Y, p.Z), $"{when} bei {p}");
    }

    /// <summary>Was Räder und Zeiger aus der Zwischenablage bekommen, ist nach jeder Änderung in Reichweite dasselbe wie frisch gerechnet.</summary>
    [Test]
    public static void TheKeptLightFollowsEveryChange()
    {
        var map = LightTests.Floor();
        var spots = LightSpots.Of(map);
        Assert.True(spots == LightSpots.Of(map), "eine je Welt");
        Same(map, spots, "beim ersten Fragen");
        Settle(spots);
        Assert.Equal(0, spots.Version, "ohne Änderung wird nichts neu gerechnet");

        map.SetBlock(new BlockPos(12, 102, 8), BlockIds.Torch);
        Settle(spots);
        Assert.True(spots.Version > 0, "die Fackel macht es heller");
        Same(map, spots, "mit Fackel");

        for (int x = -10; x <= 44; x++)
        for (int z = -10; z <= 44; z++)
            map.SetBlock(new BlockPos(x, 180, z), BlockIds.Stone); // weit über jedem Ausschnitt: nur der Himmel merkt es
        Settle(spots);
        Same(map, spots, "unter hohem Dach");

        map.PutChunk(new Chunk(new ChunkPos(0, 5, 0), BlockIds.Air)); // das Dach über einer Chunksäule ist wieder weg
        Settle(spots);
        Same(map, spots, "mit ersetztem Chunk");
        map.RemoveChunk(new ChunkPos(1, 5, 0));
        Settle(spots);
        Same(map, spots, "mit entferntem Chunk");

        var block = new BlockPos(13, 101, 8);
        map.SetBlock(block, Chiseled.First);
        Settle(spots);
        Same(map, spots, "neben gemeißeltem Block");
        int before = map.GetChunk(block.Chunk)!.Changes;
        map.SetShape(block, new byte[Chiseled.Bytes]);
        Assert.True(map.GetChunk(block.Chunk)!.Changes > before, "auch eine neue Form zählt als Änderung");
        Settle(spots);
        Same(map, spots, "mit neuer Form");
    }

    /// <summary>Steht an der Stelle selbst ein anderer Block, wird sofort gerechnet, ohne auf den nächsten Schritt zu warten.</summary>
    [Test]
    public static void ANewBlockIsLitAtOnce()
    {
        var map = LightTests.Floor();
        var spots = LightSpots.Of(map);
        var at = new BlockPos(5, 101, 5);
        Assert.Equal((15, 0), spots.At(at.X, at.Y, at.Z), "freies Feld");
        map.SetBlock(at, BlockIds.Torch);
        Assert.Equal(LightRegion.At(map, at.X, at.Y, at.Z), spots.At(at.X, at.Y, at.Z), "Fackel an der Stelle selbst");
        Assert.Equal((0, 0), spots.At(5, 60, 5), "tief im Stein");
        Assert.Equal((15, 0), spots.At(5, WorldConstants.WorldHeight, 5), "über der Welt");
    }

    [Test]
    public static void PlacesNobodyAsksForAreForgotten()
    {
        var map = LightTests.Floor();
        var spots = LightSpots.Of(map);
        foreach (var p in Places()) spots.At(p.X, p.Y, p.Z);
        Assert.Equal(Places().Count, spots.Count, "alle gemerkt");
        for (int i = 0; i < 12; i++) spots.Step(1);
        Assert.Equal(0, spots.Count, "nach zwölf Sekunden ohne Frage");
    }
}
