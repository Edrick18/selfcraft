using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Rauchabzüge (<see cref="Flues"/>): was zieht und was die Raumsuche daraus macht.</summary>
public static class FlueTests
{
    private const int Stone = BlockIds.Stone;

    /// <summary>Loch im Dach der Stube aus <see cref="House"/>, dort beginnt jeder Zug.</summary>
    private static readonly BlockPos Hole = new(3, 104, 3);

    private static readonly BlockPos Inside = new(1, 101, 1);

    /// <summary>Stube aus Stein: innen 7 × 7 × 3 ab (0, 101, 0), Decke auf 104 mit einem Loch über der Mitte.</summary>
    private static ChunkMap House()
    {
        var map = LightTests.Floor();
        for (int x = -1; x <= 7; x++)
        for (int z = -1; z <= 7; z++)
        for (int y = 101; y <= 104; y++)
            if (y == 104 || x is -1 or 7 || z is -1 or 7) map.SetBlock(new BlockPos(x, y, z), Stone);
        map.SetBlock(Hole, BlockIds.Air);
        return map;
    }

    /// <summary>Gemeißelter Stein mit einem Loch von unten nach oben, 4 × 4 Würfel in der Mitte.</summary>
    internal static byte[] Bored()
    {
        var bits = Chiseled.Full();
        for (int y = 0; y < 16; y += 4)
            foreach (int x in new[] { 4, 8 })
            foreach (int z in new[] { 4, 8 }) Chiseled.Carve(bits, x, y, z, 4);
        return bits;
    }

    private static void Bore(ChunkMap map, BlockPos p, byte[]? bits = null)
    {
        map.SetBlock(p, Chiseled.Of(BlockIds.Granite));
        map.SetShape(p, bits ?? Bored());
    }

    private static readonly ushort Chimney = (ushort)(BlockIds.ShapesFrom + 15 * Shapes.PerMaterial + Shapes.Chimneys); // aus Ziegeln

    /// <summary>Vier Wände um eine Luftzelle.</summary>
    private static void Ring(ChunkMap map, BlockPos p, ushort wall = Stone)
    {
        foreach (var (x, z) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) map.SetBlock(p.Offset(x, 0, z), wall);
    }

    /// <summary>Ein Schacht nur aus aufrechten Halbblöcken, die mit ganzer Fläche an die Zelle grenzen.</summary>
    private static void Slabs(ChunkMap map, BlockPos p, int material = 15)
    {
        map.SetBlock(p.Offset(0, 0, -1), Shapes.Slab(material, 4));
        map.SetBlock(p.Offset(1, 0, 0), Shapes.Slab(material, 5));
        map.SetBlock(p.Offset(0, 0, 1), Shapes.Slab(material, 2));
        map.SetBlock(p.Offset(-1, 0, 0), Shapes.Slab(material, 3));
    }

    /// <summary>Zieht der Zug im Dach, ist die Stube ein Raum mit genau ihren 147 Zellen; sonst ist sie offen oder (Block im Loch) ohne Zug zu.</summary>
    private static void Check(ChunkMap map, BlockPos? mouth, bool room, string what)
    {
        var cells = new HashSet<BlockPos>();
        var flues = new List<BlockPos> { default };
        var with = Rooms.Find(map, Inside, cells, flues);
        Assert.Equal(room, with.IsRoom, $"{what}: Raum");
        Assert.Equal(with, Rooms.Find(map, Inside), $"{what}: ohne Liste dasselbe");
        Assert.Equal(mouth, Flues.MouthAbove(map, Hole), $"{what}: Mündung");
        BlockPos? lowest = mouth is null ? null : Hole;
        for (int y = 101; y <= 103; y++) Assert.Equal(lowest, Flues.LowestOver(map, new BlockPos(3, y - 1, 3)), $"{what}: vom Feuer auf {y - 1} aus");
        Assert.True(Flues.LowestOver(map, new BlockPos(2, 101, 3)) is null, $"{what}: neben dem Zug nicht");
        if (!room) return;
        Assert.True(with.Cells == 147 && cells.Count == 147 && with.IsCellar, $"{what}: 147 Zellen, ein Keller ({with}, {cells.Count})");
        Assert.True(mouth is null ? flues.Count == 0 : flues.SequenceEqual([Hole]), $"{what}: Züge {string.Join(", ", flues)}");
    }

    [Test]
    public static void EveryKindOfFlueDraws()
    {
        for (int height = 1; height <= 9; height += 4)
        {
            var map = House();
            for (int i = 0; i < height; i++) map.SetBlock(Hole.Offset(0, i, 0), Chimney);
            Check(map, Hole.Offset(0, height, 0), true, $"{height} Schornsteinblöcke");

            map = House();
            for (int i = 0; i < height; i++) Bore(map, Hole.Offset(0, i, 0));
            Check(map, Hole.Offset(0, height, 0), true, $"{height} gemeißelte Blöcke");

            map = House();
            for (int i = 1; i < height; i++) Ring(map, Hole.Offset(0, i, 0));
            Check(map, height == 1 ? null : Hole.Offset(0, height, 0), height > 1, $"gemauerter Schacht, {height} hoch");

            map = House();
            for (int i = 1; i < height; i++) Slabs(map, Hole.Offset(0, i, 0));
            Check(map, height == 1 ? null : Hole.Offset(0, height, 0), height > 1, $"Schacht aus aufrechten Halbblöcken, {height} hoch");
        }

        // gemischt: Loch im Dach, Schacht, gemeißelt, Halbblöcke, Schornstein
        var mixed = House();
        Ring(mixed, Hole.Offset(0, 1, 0), BlockIds.BrickWall);
        Bore(mixed, Hole.Offset(0, 2, 0));
        Slabs(mixed, Hole.Offset(0, 3, 0));
        mixed.SetBlock(Hole.Offset(0, 4, 0), Chimney);
        Check(mixed, Hole.Offset(0, 5, 0), true, "gemischt");

        // ein Loch im Dach mit einem Schornsteinblock darauf ist hoch genug
        var low = House();
        low.SetBlock(Hole.Offset(0, 1, 0), Chimney);
        Check(low, Hole.Offset(0, 2, 0), true, "Schornstein auf dem Loch");
    }

    [Test]
    public static void ABlockedFlueDoesNotDraw()
    {
        foreach (var (lid, what) in new (ushort, string)[] { (Stone, "Stein"), (BlockIds.Water, "Wasser"), (Shapes.Slab(0), "Halbblock"), (Roofs.Slope(RoofKind.Thatch), "Dach"), (Glazing.Block, "Glas") })
            foreach (int gap in new[] { 0, 3 }) // gleich darauf oder weiter oben
            {
                var map = House();
                for (int i = 0; i < 3; i++) map.SetBlock(Hole.Offset(0, i, 0), Chimney);
                map.SetBlock(Hole.Offset(0, 3 + gap, 0), lid);
                Check(map, null, true, $"Schornstein, {what} {gap} darüber: Wand");

                map = House();
                for (int i = 0; i < 3; i++) Bore(map, Hole.Offset(0, i, 0));
                map.SetBlock(Hole.Offset(0, 3 + gap, 0), lid);
                Check(map, null, true, $"gemeißelt, {what} {gap} darüber: Wand");

                map = House();
                for (int i = 1; i < 3; i++) Ring(map, Hole.Offset(0, i, 0));
                map.SetBlock(Hole.Offset(0, 3 + gap, 0), lid);
                if (gap > 0) Check(map, null, false, $"Schacht unter einem Dach ({what}): ein offenes Loch");
                else if (lid != BlockIds.Water) Assert.True(Rooms.Find(map, Inside) is { IsRoom: true, Cells: 149 or 150 } && Flues.MouthAbove(map, Hole) is null, $"Schacht mit {what} zugedeckt: ein Raum mit Nische");
            }

        // ein Block mitten im Zug, ein Pfropfen im Schacht
        var plugged = House();
        plugged.SetBlock(Hole, Chimney);
        plugged.SetBlock(Hole.Offset(0, 1, 0), Stone);
        plugged.SetBlock(Hole.Offset(0, 2, 0), Chimney);
        Check(plugged, null, true, "Stein zwischen zwei Schornsteinen");

        // Laub: ein Baum über dem Schornstein stört nicht, Laub auf der Mündung schon
        var tree = House();
        tree.SetBlock(Hole, Chimney);
        tree.SetBlock(Hole.Offset(0, 4, 0), BlockIds.Leaves);
        Check(tree, Hole.Offset(0, 1, 0), true, "ein Baum darüber");
        tree.SetBlock(Hole.Offset(0, 1, 0), BlockIds.Leaves);
        Check(tree, null, true, "Laub auf der Mündung");
    }

    [Test]
    public static void ItMustReachTheOpenSkyStraightUp()
    {
        // endet unter dem Dachboden: Schornsteine sind Wand, ein Schacht ist nur ein Loch in den Dachboden
        void Attic(ChunkMap map)
        {
            for (int x = -1; x <= 7; x++)
            for (int z = -1; z <= 7; z++)
            for (int y = 105; y <= 110; y++)
                if (y == 110 || x is -1 or 7 || z is -1 or 7) map.SetBlock(new BlockPos(x, y, z), Stone);
        }
        var chimney = House();
        Attic(chimney);
        for (int i = 0; i < 4; i++) chimney.SetBlock(Hole.Offset(0, i, 0), Chimney);
        Check(chimney, null, true, "endet im Dachboden");
        Assert.True(Rooms.Find(chimney, new BlockPos(0, 105, 0)) is { IsRoom: true, Cells: 7 * 7 * 5 - 3 }, "der Dachboden ist ein eigener Raum");
        for (int i = 4; i < 7; i++) chimney.SetBlock(Hole.Offset(0, i, 0), Chimney);
        Check(chimney, Hole.Offset(0, 7, 0), true, "durch den Dachboden hindurch");
        Assert.True(Rooms.Find(chimney, new BlockPos(0, 105, 0)) is { IsRoom: true, Cells: 7 * 7 * 5 - 5 }, "und der Dachboden bleibt zu");

        var bored = House();
        Attic(bored);
        for (int i = 0; i < 2; i++) Bore(bored, Hole.Offset(0, i, 0));
        Check(bored, null, true, "gemeißelt, endet im Dachboden");
        Assert.True(Rooms.Find(bored, new BlockPos(0, 105, 0)) is { IsRoom: true, Cells: 7 * 7 * 5 - 1 }, "auch von oben ist er Wand");

        var shaft = House();
        Attic(shaft);
        for (int i = 1; i < 3; i++) Ring(shaft, Hole.Offset(0, i, 0));
        Assert.True(Rooms.Find(shaft, Inside) is { IsRoom: true, Cells: > 300 } && Flues.MouthAbove(shaft, Hole) is null, "ein Schacht in den Dachboden verbindet beide");

        // Knick: oben geht es einen Block daneben weiter
        foreach (bool built in new[] { true, false })
        {
            var knee = House();
            for (int i = 0; i < 6; i++)
            {
                var at = Hole.Offset(i < 3 ? 0 : 1, i, 0);
                if (built) knee.SetBlock(at, Chimney);
                else Bore(knee, at);
            }
            knee.SetBlock(Hole.Offset(0, 3, 0), Stone);
            Check(knee, null, true, "Knick");
        }
        var bent = House();
        for (int i = 1; i < 6; i++) Ring(bent, Hole.Offset(i < 3 ? 0 : 1, i, 0));
        for (int i = 1; i < 3; i++) bent.SetBlock(Hole.Offset(0, i, 0), BlockIds.Air);
        bent.SetBlock(Hole.Offset(0, 3, 0), Stone);
        bent.SetBlock(Hole.Offset(1, 2, 0), BlockIds.Air);
        Assert.True(Flues.MouthAbove(bent, Hole) is null && Flues.LowestOver(bent, new BlockPos(3, 101, 3)) is null, "Schacht mit Knick zieht nicht");

        // ein Loch in der Seite des Schachts
        var leaky = House();
        for (int i = 1; i < 5; i++) Ring(leaky, Hole.Offset(0, i, 0));
        leaky.SetBlock(Hole.Offset(1, 3, 0), BlockIds.Air);
        Assert.Equal(Hole.Offset(0, 3, 0), Flues.MouthAbove(leaky, Hole), "darunter bleibt genug Schacht: Er mündet am Loch");
        leaky.SetBlock(Hole.Offset(1, 1, 0), BlockIds.Air);
        Check(leaky, null, false, "gleich über dem Dach offen: ein Loch");
    }

    [Test]
    public static void AHoleInTheRoofAndANarrowPitStayOpen()
    {
        Check(House(), null, false, "Loch im Dach");
        var wide = House();
        for (int i = 1; i < 5; i++)
        {
            Ring(wide, Hole.Offset(0, i, 0));
            wide.SetBlock(Hole.Offset(1, i, 0), BlockIds.Air);
        }
        Check(wide, null, false, "ein Schacht, der auf einer Seite offen ist");

        // schmale Gruben im Boden, bis fünf tief; auch mit einer Nische unten
        for (int depth = 1; depth <= 10; depth++)
        {
            var map = LightTests.Floor();
            for (int i = 0; i < depth; i++) map.SetBlock(new BlockPos(5, 100 - i, 5), BlockIds.Air);
            for (int i = 0; i < depth; i++) Assert.True(!Rooms.Find(map, new BlockPos(5, 100 - i, 5)).IsRoom, $"Grube {depth} tief, Zelle {i}: kein Raum");
            if (depth < 3) continue;
            map.SetBlock(new BlockPos(6, 101 - depth, 5), BlockIds.Air);
            map.SetBlock(new BlockPos(7, 101 - depth, 5), BlockIds.Air);
            for (int x = 5; x <= 7; x++) Assert.True(!Rooms.Find(map, new BlockPos(x, 101 - depth, 5)).IsRoom, $"Grube {depth} tief mit Nische: kein Raum");
            map.SetBlock(new BlockPos(8, 101 - depth, 5), BlockIds.Air);
            var flues = new List<BlockPos>();
            Assert.True(Rooms.Find(map, new BlockPos(8, 101 - depth, 5), null, flues) is { IsRoom: true, Cells: 4 } && flues.Single() == new BlockPos(5, 102 - depth, 5), "ein Stollen mit Schacht ab vier Zellen schon");
            Assert.True(!Rooms.Find(map, new BlockPos(5, 100, 5)).IsRoom, "im Schacht selbst steht man im Freien");
        }

        // ein Leiterschacht bleibt ein offener Eingang
        var ladder = House();
        for (int i = 1; i < 5; i++) Ring(ladder, Hole.Offset(0, i, 0));
        for (int i = 0; i < 5; i++) ladder.SetBlock(Hole.Offset(0, i, 0), Ladders.Make(LadderKind.Wood, 0));
        Assert.True(!Rooms.Find(ladder, Inside).IsRoom, "Leiter bis oben: offen");
    }

    [Test]
    public static void WallsAreTheSameEverywhere()
    {
        var map = LightTests.Floor();
        foreach (var def in BlockRegistry.All)
            if (!Chiseled.Is(def.Id)) Assert.Equal(Rooms.IsWall(def.Id), Rooms.Closes(map, Hole, def.Id, new BlockPos(1, 0, 0)), def.Name);
    }

    [Test]
    public static void ManyFluesAndTallRooms()
    {
        var map = House();
        map.SetBlock(Hole, Stone);
        var expected = new List<BlockPos>();
        foreach (var (x, z) in new[] { (0, 0), (6, 6), (3, 1) })
        {
            expected.Add(new BlockPos(x, 104, z));
            for (int i = 0; i < 3; i++) map.SetBlock(new BlockPos(x, 104 + i, z), Chimney);
        }
        var second = new BlockPos(2, 104, 5);
        for (int i = 0; i < 3; i++) Ring(map, second.Offset(0, i, 0));
        map.SetBlock(second, BlockIds.Air);
        expected.Add(second);
        var flues = new List<BlockPos>();
        Assert.True(Rooms.Find(map, Inside, null, flues) is { IsRoom: true, Cells: 147 } && flues.ToHashSet().SetEquals(expected) && flues.Count == 4, $"vier Züge ({string.Join(", ", flues)})");

        // Halle so hoch, wie ein Raum sein darf: Der Schacht darüber macht sie nicht zu groß
        var hall = LightTests.Floor();
        for (int x = -1; x <= 3; x++)
        for (int z = -1; z <= 3; z++)
        for (int y = 101; y <= 115; y++)
            if (y == 115 || x is -1 or 3 || z is -1 or 3) hall.SetBlock(new BlockPos(x, y, z), Stone);
        for (int x = 0; x <= 2; x++)
        for (int z = 0; z <= 2; z++) hall.SetBlock(new BlockPos(x, 116, z), Stone);
        hall.SetBlock(new BlockPos(1, 115, 1), BlockIds.Air);
        hall.SetBlock(new BlockPos(1, 116, 1), BlockIds.Air);
        Assert.True(Rooms.Find(hall, new BlockPos(0, 101, 0), null, flues) is { IsRoom: true, Cells: 9 * 14 } && flues.Single() == new BlockPos(1, 115, 1), "vierzehn hoch mit Schacht");
        Assert.Equal(new BlockPos(1, 115, 1), Flues.LowestOver(hall, new BlockPos(1, 101, 1)), "vierzehn über dem Feuer");
        Assert.True(Flues.LowestOver(hall, new BlockPos(1, 100, 1)) is null, "fünfzehn nicht mehr");

        // freistehender Schacht mitten im Raum, dessen Außenseiten zum Raum gehören: Haube aus Halbblöcken über dem Feuer
        var hood = House();
        for (int i = -1; i < 0; i++) Slabs(hood, Hole.Offset(0, i, 0));
        var info = Rooms.Find(hood, Inside, null, flues);
        Assert.True(info is { IsRoom: true } && flues.Single() == Hole.Offset(0, -1, 0), $"Haube unter dem Loch: Zug ab ihrer Unterkante ({info}, {string.Join(", ", flues)})");
        Assert.Equal(147 - 5, info.Cells, "Haube und Zug zählen nicht mit");
    }

    [Test]
    public static void SlabsInsideTheShaftLeaveHalfOfIt()
    {
        // Auch wenn der Halbblock in der Zugzelle selbst steht, ist sie zu, solange der Rest zu ist
        var map = House();
        for (int i = 1; i < 4; i++)
        {
            Ring(map, Hole.Offset(0, i, 0));
            map.SetBlock(Hole.Offset(1, i, 0), BlockIds.Air);
            map.SetBlock(Hole.Offset(0, i, 0), Shapes.Slab(15, 3));
        }
        Check(map, Hole.Offset(0, 4, 0), true, "Halbblock als vierte Wand");
        map.SetBlock(Hole.Offset(0, 2, 0), Shapes.Slab(15, 5));
        Assert.True(Flues.MouthAbove(map, Hole) is null, "gegenüber gesetzt schließt er den Zug");
    }

    [Test]
    public static void ItCanSitRightOnAnOven()
    {
        var map = LightTests.Floor();
        var oven = new BlockPos(5, 101, 5);
        map.SetBlock(oven, BlockIds.ClayOvenLit);
        Assert.True(Flues.LowestOver(map, oven) is null, "ohne Zug");
        for (int i = 1; i <= 3; i++) map.SetBlock(oven.Offset(0, i, 0), Chimney);
        Assert.Equal(oven.Offset(0, 1, 0), Flues.LowestOver(map, oven), "gleich darauf");
        map.SetBlock(oven.Offset(0, 1, 0), BlockIds.Air);
        Assert.Equal(oven.Offset(0, 2, 0), Flues.LowestOver(map, oven), "mit einem Block Abstand");
        map.SetBlock(oven.Offset(0, 1, 0), Stone);
        Assert.True(Flues.LowestOver(map, oven) is null, "Stein dazwischen");
        map.SetBlock(oven.Offset(0, 1, 0), Shapes.Slab(0));
        Assert.True(Flues.LowestOver(map, oven) is null, "liegender Halbblock dazwischen");
        map.SetBlock(oven.Offset(0, 1, 0), Shapes.Slab(0, 3));
        Assert.Equal(oven.Offset(0, 2, 0), Flues.LowestOver(map, oven), "an einem aufrechten zieht er vorbei");
    }

    [Test]
    public static void OnlyATightBoreIsAFlue()
    {
        Assert.True(Chiseled.IsFlue(Bored()) && !Chiseled.IsFlue(Chiseled.Full()), "Loch von unten nach oben");
        var side = Bored();
        Chiseled.Carve(side, 0, 8, 4, 4);
        Assert.True(!Chiseled.IsFlue(side), "ein Loch in der Seite macht ihn undicht");
        var blind = Chiseled.Full();
        for (int y = 4; y < 16; y += 4) Chiseled.Carve(blind, 4, y, 4, 4);
        Assert.True(!Chiseled.IsFlue(blind), "unten zu");
        var crown = Bored();
        for (int i = 0; i < 16; i++)
            foreach (var (x, z) in new[] { (i, 0), (i, 15), (0, i), (15, i) }) Chiseled.Carve(crown, x, 15, z, 1);
        Assert.True(Chiseled.IsFlue(crown), "eine Verzierung am oberen Rand stört nicht");
        var second = Bored();
        for (int y = 0; y < 3; y++) Chiseled.Carve(second, 1, y, 1, 1);
        Chiseled.Carve(second, 0, 2, 1, 1);
        Assert.True(!Chiseled.IsFlue(second), "ein zweites Loch von unten zur Seite macht ihn undicht");
        Assert.Equal(Chiseled.OpenFaces(Bored()), Chiseled.FaceUp | Chiseled.FaceDown, "Licht fällt hindurch wie bisher");
        Assert.Equal(63, Chiseled.WetFaces(crown), "Wasser wie bisher");

        // Ein Loch im Dach mit gemeißeltem Block, der auch zur Seite offen ist, bleibt offen
        var map = House();
        Bore(map, Hole, side);
        Assert.True(Rooms.Find(map, Inside).IsRoom is false && Flues.MouthAbove(map, Hole) is null, "undicht gemeißelt: ein Loch");
    }
}
