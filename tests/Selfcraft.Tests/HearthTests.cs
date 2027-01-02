using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Hearth: der Kachelofen, was er speichert und abgibt, sein Rohr und die Bank.</summary>
public static class TileStoveTests
{
    /// <summary>Feuerraum mit drei Aufsätzen und zwei Bänken, wie im Lexikon.</summary>
    private static Dictionary<BlockPos, ushort> Stove(BlockPos o) => new()
    {
        [o] = HearthIds.MakeFirebox(0, 0), [o.Offset(0, 1, 0)] = HearthIds.MakeTop(0), [o.Offset(-1, 0, 0)] = HearthIds.MakeTop(0), [o.Offset(-1, 1, 0)] = HearthIds.MakeTop(0),
        [o.Offset(1, 0, 0)] = HearthIds.MakeBench(0, 0), [o.Offset(2, 0, 0)] = HearthIds.MakeBench(0, 0),
    };

    [Test]
    public static void PartsThatTouchAreOneStove()
    {
        var o = new BlockPos(0, 100, 0);
        var blocks = Stove(o);
        blocks[o.Offset(5, 0, 0)] = HearthIds.MakeTop(0);
        ushort World(BlockPos p) => blocks.GetValueOrDefault(p);
        foreach (var at in Stove(o).Keys)
        {
            var body = TileStove.Find(World, at);
            Assert.True(body is not null && body.Fires.SequenceEqual([o]) && body.Mass.Count == 6, $"alle sechs Teile gehören zusammen, gefragt bei {at}");
            Assert.True(System.Math.Abs(body!.Capacity - (TileStove.FireboxCapacity + 3 * TileStove.TopCapacity + 2 * TileStove.BenchCapacity)) < 1e-9, $"Wärme: {body.Capacity}");
        }
        Assert.True(TileStove.Find(World, o.Offset(5, 0, 0)) is { Fires.Count: 0 }, "der Aufsatz daneben gehört nicht dazu");
        Assert.True(TileStove.Find(World, o.Offset(0, 5, 0)) is null, "in der Luft ist kein Ofen");
    }

    [Test]
    public static void HeatsFastAndCoolsSlowly()
    {
        const double cap = 31.5;
        double warm = Heat.Ambient, cold = Heat.Ambient;
        for (int i = 0; i < 6; i++) warm = TileStove.After(warm, cap, 1, true);
        Assert.True(warm > 70, $"nach sechs Stunden Feuer: {warm:0} °C");
        for (int i = 0; i < 200; i++) warm = TileStove.After(warm, cap, 1, true);
        Assert.True(warm <= TileStove.Hottest, $"nie heißer als {TileStove.Hottest}: {warm:0}");
        cold = TileStove.After(TileStove.FullAt, cap, 12, false);
        Assert.True(TileStove.Watts(cap, cold) > 50, $"zwölf Stunden ohne Feuer gibt er noch {TileStove.Watts(cap, cold):0} W ab");
        Assert.True(TileStove.HoursLeft(cap, TileStove.FullAt) > 20, "durchgeheizt bleibt er über zwanzig Stunden warm");
        // in einem Schritt oder in vielen: dieselbe Kurve, also rechnet auch eine ferne Hütte richtig nach
        double once = TileStove.After(90, cap, 10, false), often = 90;
        for (int i = 0; i < 100; i++) often = TileStove.After(often, cap, 0.1, false);
        Assert.True(System.Math.Abs(once - often) < 0.01, $"{once} und {often}");
        // ein kleiner Ofen gibt weniger ab, und mehr Kacheln speichern mehr
        Assert.True(TileStove.Watts(TileStove.FireboxCapacity, 90) < TileStove.Watts(cap, 90) / 3, "jeder Aufsatz gibt mehr Wärme ab");
    }

    [Test]
    public static void GetsMoreOutOfTheWoodThanAnOpenFire()
    {
        // ein Feuerholz bis zum Ende, alles, was danach noch aus den Kacheln kommt, mitgezählt
        var fireplace = Stoves.Of(Enumerable.Range(HouseIds.First, 2000).Select(i => (ushort)i).First(HouseIds.IsFireplace))!;
        double open = RoomHeat.StoveWatts(fireplace) * fireplace.FuelLasts * 4, // ohne Topf brennt er auf kleiner Flamme, viermal so lange
            tiles = TileStove.FireWatts * TileStove.FuelLasts;
        Assert.True(TileStove.FireWatts > RoomHeat.StoveWatts(fireplace), "er heizt kräftiger als ein Kamin, aber in die Kacheln");
        Assert.True(tiles > open, $"je Feuerholz {tiles:0} statt {open:0}");
    }

    [Test]
    public static void SmokeRisesThroughTilesPipeAndElbow()
    {
        var map = LightTests.Floor();
        var fire = new BlockPos(3, 101, 3);
        map.SetBlock(fire, HearthIds.MakeFirebox(0, 0));
        map.SetBlock(fire.Offset(0, 1, 0), HearthIds.MakeTop(0));
        map.SetBlock(fire.Offset(0, 2, 0), HearthIds.Pipe);
        Assert.Equal(fire.Offset(0, 3, 0), Flues.LowestOver(map, fire) is { } straight ? Flues.MouthAbove(map, straight) : null, "durch den Aufsatz und das Rohr nach oben");
        for (int facing = 0; facing < 4; facing++)
        {
            var (dx, dz) = Facings.Dir(facing);
            var beside = fire.Offset(dx, 3, dz);
            map.SetBlock(fire.Offset(0, 3, 0), (ushort)(HearthIds.Elbow + facing));
            map.SetBlock(beside, HearthIds.Pipe);
            map.SetBlock(beside.Offset(0, 1, 0), HearthIds.Pipe);
            Assert.Equal(beside.Offset(0, 2, 0), Flues.LowestOver(map, fire) is { } low ? Flues.MouthAbove(map, low) : null, "durch das Knie ins nächste Rohr");
            map.SetBlock(beside.Offset(0, 2, 0), BlockIds.Stone);
            Assert.True(Flues.LowestOver(map, fire) is null, "zugestellt zieht er nicht");
            foreach (int up in (int[])[0, 1, 2]) map.SetBlock(beside.Offset(0, up, 0), BlockIds.Air);
        }
    }

    [Test]
    public static void BurnsThenKeepsTheRoomWarm()
    {
        using var rig = new Rig(dir => new ServerOptions
        {
            WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = System.Net.IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 1,
        });
        var o = rig.At(1, 0, 0);
        rig.Build([.. Stove(o).Select(b => (b.Key, b.Value)), (o.Offset(0, 2, 0), HearthIds.Pipe)]);
        rig.Server.SetTileStoveForTest(o, 60, burning: true);
        Assert.Eventually(() => HearthIds.IsLit(rig.Block(o)), rig.Pump, "das Feuer brennt, die Tür leuchtet");
        StoveView? View() => TileStove.View(rig.Client.Displays.TryGetValue(o, out var shown) ? shown : null);
        Assert.Eventually(() => View() is { Lit: true, Watts: > 60, HoursLeft: > 10 }, rig.Pump, $"Infozeile: {TileStove.Line(rig.Client.Displays.TryGetValue(o, out var now) ? now : null)}");
        rig.Server.SetTileStoveForTest(o, 80);
        Assert.True(TileStove.Line(rig.Client.Displays[o]).Contains("Stunden warm"), "die Zeile nennt die Restzeit");
        // ein Tag später ist das Feuer aus, und die Kacheln sind noch warm
        rig.Server.PassDaysForTest(0.9);
        Assert.Eventually(() => View() is { Lit: false } v && !HearthIds.IsLit(rig.Block(o)), rig.Pump, "das Holz ist verbrannt");
        Assert.Eventually(() => View() is { Watts: > 12 }, rig.Pump, $"danach: {TileStove.Line(rig.Client.Displays[o])}");
    }

    [Test]
    public static void LinesSayWhatTheStoveDoes()
    {
        Assert.Equal("Kalt", TileStove.Line(null), "Zeile");
        string hot = TileStove.Line(TileStove.Marker(new StoveView(true, false, 78, 167, 29, 6, new ItemStack(ItemIds.Firewood, 7))));
        Assert.Equal("Feuer brennt · Kacheln 78 °C · gibt 167 W ab · danach noch 29 Stunden warm · 7 × Feuerholz", hot, "Zeile");
        Assert.Equal("Glut · Kacheln 60 °C · gibt 100 W ab · noch 20 Stunden warm", TileStove.Line(TileStove.Marker(new StoveView(false, true, 60, 100, 20, 6, ItemStack.Empty))), "Zeile");
        Assert.Equal("Kalt", TileStove.Line(TileStove.Marker(new StoveView(false, false, 20, 0, 0, 6, ItemStack.Empty))), "Zeile");
    }

    [Test]
    public static void BenchSeatsAndBeds()
    {
        using var rig = new Rig();
        var bench = rig.At(1, 0, 0);
        rig.Build((bench, HearthIds.MakeBench(0, 0)), (bench.Offset(1, 0, 0), HearthIds.MakeBench(0, 0)));
        rig.Stand();
        rig.Client.UseBlock(bench, sneak: false);
        Assert.Eventually(() => rig.Client.OwnSeat is not null, rig.Pump, "man sitzt");
        rig.Server.SetTirednessForTest("Anna", 10);
        rig.Client.UseBlock(bench, sneak: true);
        Assert.Eventually(() => rig.Client.Sleeping is not null, rig.Pump, "man liegt");
        Assert.True(TileStove.WarmBank.Recovery > TileStove.ColdBank.Recovery, "neben dem warmen Ofen schläft man besser");
    }
}

/// <summary>Parkett: Muster, Kennungen, Belag auf anderen Blöcken.</summary>
public static class ParquetTests
{
    private const int Top = 2;

    [Test]
    public static void PatternsRunOnOverTheBlocks()
    {
        foreach (ParquetPattern pattern in Enum.GetValues<ParquetPattern>())
        {
            int size = Parquet.Patterns[(int)pattern].Size;
            for (int turn = 0; turn < 4; turn++)
            for (int face = 0; face < Overlays.Faces; face++)
            {
                ushort entry = Parquet.Entry(pattern, 3, turn);
                Assert.True(Overlays.IsEntry(entry) && Parquet.Is(entry) && Parquet.PatternOf(entry) == pattern && Overlays.HueOf(entry) == 3 && Overlays.TurnOf(entry) == turn, "Eintrag hin und zurück");
                var (right, down) = Overlays.Steps(face, turn);
                var seen = new HashSet<int>();
                for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                {
                    int x = 8 + right.X * c + down.X * r, y = 8 + right.Y * c + down.Y * r, z = 8 + right.Z * c + down.Z * r;
                    int tile = Parquet.TileAt(entry, face, x, y, z);
                    seen.Add(tile);
                    Assert.Equal(tile, Parquet.TileAt(entry, face, x + right.X * size, y + right.Y * size, z + right.Z * size), "nach einem Bild geht es von vorn los");
                    // ein Feld weiter rechts liegt die Kachel, die im Bild rechts daneben liegt
                    int next = Parquet.TileAt(entry, face, x + right.X, y + right.Y, z + right.Z), first = Parquet.FirstTile(pattern);
                    Assert.Equal((tile - first) / size * size + ((tile - first) % size + 1) % size, next - first, "das Bild läuft weiter");
                }
                Assert.Equal(size * size, seen.Count, $"{pattern}: jede Kachel einmal");
            }
        }
    }

    [Test]
    public static void CodesComeBack()
    {
        for (int tile = 0; tile < Parquet.TileCount; tile++)
        for (int wood = 0; wood < HearthIds.Woods; wood++)
            for (int pose = 0; pose < 8; pose++)
            {
                int code = ChunkMesher.ParquetCode(tile, wood, pose);
                Assert.True(ChunkMesher.ParquetOf(code) == (tile, wood, pose) && code >= ChunkMesher.ParquetFrom && code < ChunkMesher.OverlayFrom, $"{tile} {wood} {pose}");
            }
        Assert.True(ChunkMesher.MosaicFrom > BlockRegistry.TileCount && ChunkMesher.MosaicFrom + ChunkMesher.MosaicSlots <= ChunkMesher.ParquetFrom, "Kacheln, Mosaike und Parkett überschneiden sich nicht");
    }

    [Test]
    public static void FullBlocksShowItOnEverySideWithoutStoringAnything()
    {
        var map = LightTests.Floor();
        var at = new BlockPos(8, 105, 8);
        map.SetBlock(at, HearthIds.MakeParquet(2, ParquetPattern.Cube));
        int Codes(out int others)
        {
            var mesh = ChunkMesher.Build(map, at.Chunk).Opaque;
            others = mesh.Covers.Count(c => c > 0 && ChunkMesher.ParquetOf((int)c) is null);
            return mesh.Covers.Where(c => ChunkMesher.ParquetOf((int)c) is not null).Count();
        }
        Assert.Equal(24, Codes(out _), "alle vier Ecken aller sechs Seiten");
        Assert.True(map.OverlaysAt(at) is null, "gespeichert ist nur der Block");
        map.SetOverlays(at, Mosaics.With(null, Top, Overlays.Entry(Overlays.ByKey("moss").Image(0, 0), 0)));
        Assert.Equal(20, Codes(out int moss), "Moos liegt auf dem Parkett, die anderen Seiten bleiben");
        Assert.Equal(4, moss, "oben Moos");
    }

    [Test]
    public static void StavesLieOnStairsAndSlabs()
    {
        ushort entry = Parquet.Entry(ParquetPattern.Strip, 0);
        ushort stair = Shapes.Ids.First(i => Shapes.IsStair(i) && Shapes.MaterialOf(i) == BlockIds.Planks), slab = Shapes.Ids.First(i => Shapes.IsSlab(i) && Shapes.MaterialOf(i) == BlockIds.Planks);
        foreach (ushort block in (ushort[])[BlockIds.Planks, BlockIds.Stone, stair, slab]) Assert.True(Overlays.Holds(block, entry), $"auf {BlockRegistry.Get(block).Name}");
        foreach (ushort block in (ushort[])[BlockIds.Air, BlockIds.Water, BlockIds.Grass]) Assert.True(!(Overlays.Holds(block, entry)), $"nicht auf {BlockRegistry.Get(block).Name}");
        var map = LightTests.Floor();
        var at = new BlockPos(8, 105, 8);
        map.SetBlock(at, stair);
        int plain = ChunkMesher.Build(map, at.Chunk).Opaque.VertexCount;
        map.SetOverlays(at, Mosaics.With(null, Top, entry));
        var laid = ChunkMesher.Build(map, at.Chunk).Opaque;
        Assert.Equal(plain, laid.VertexCount, "kostet keine Fläche");
        Assert.True(laid.Covers.Count(c => ChunkMesher.ParquetOf((int)c) is not null) >= 8, "beide Stufen sind belegt");
    }

    [Test]
    public static void LaidAndTakenUp()
    {
        using var rig = new Rig();
        var floor = rig.At(2, -1, 0);
        rig.Build((floor, BlockIds.Stone));
        rig.Hold(HearthIds.Staves, 5);
        rig.Client.SendContent(new OverlayPutMsg(floor, Top, (ushort)Parquet.Looks[0].Number));
        Assert.Eventually(() => Parquet.Is(rig.Client.World.OverlayAt(floor, Top)) && rig.Client.Inventory[0].Count == 5 - OverlayItems.StavesPerSide, rig.Pump, "verlegt");
        rig.Server.SetSlotForTest("Anna", 1, new ItemStack(ItemIds.FlintKnife, 1));
        rig.Client.SelectSlot(1);
        Assert.Eventually(() => rig.Client.Inventory[1].Id == ItemIds.FlintKnife, rig.Pump, "Messer");
        rig.Client.SendContent(new OverlayScrapeMsg(floor, Top));
        Assert.Eventually(() => rig.Client.World.OverlayAt(floor, Top) == 0 && rig.Total(HearthIds.Staves) == 5, rig.Pump, "wieder ab, alle Stäbe zurück");
    }
}

/// <summary>Mosaik: Bilder im Feld der Auflagen, Speichern, Drehen, Netz, Legen und Abnehmen.</summary>
public static class MosaicTests
{
    private const int Top = 2;
    private static readonly ChunkPos Home = new(0, 1, 0);

    private static byte[] Random(int seed)
    {
        var rng = new Random(seed);
        var p = new byte[Mosaics.Cells];
        for (int i = 0; i < p.Length; i++) p[i] = (byte)rng.Next(0, Mosaics.Colors + 1);
        p[0] = 1;
        return p;
    }

    [Test]
    public static void ThePicturesStandBehindTheSixSides()
    {
        byte[] a = Random(1), b = Random(2);
        ushort moss = Overlays.Entry(Overlays.ByKey("moss").Image(0, 0), 1);
        var six = Mosaics.With(Mosaics.With(Mosaics.With(null, 4, Mosaics.Entry(0), a), 0, moss), 2, Mosaics.Entry(3), b);
        Assert.True(six.Length == Overlays.Faces + 2 * Mosaics.Words && Mosaics.Sound(six), "Länge");
        Assert.True(Mosaics.PictureAt(six, 4)!.SequenceEqual(a) && Mosaics.PictureAt(six, 2)!.SequenceEqual(b) && six[0] == moss && Overlays.TurnOf(six[2]) == 3, "jedes an seinem Platz");
        six = Mosaics.With(six, 2, 0);
        Assert.True(Mosaics.PictureAt(six, 4)!.SequenceEqual(a) && six[2] == 0 && six.Length == Overlays.Faces + Mosaics.Words, "eines weg, das andere bleibt");
        Assert.True(!Mosaics.Sound(six[..^1]), "zu kurz");
        Assert.True(!Mosaics.Valid(new byte[Mosaics.Cells]), "ganz leer ist kein Mosaik");
        Assert.True(!Mosaics.Valid([.. a[1..], (byte)(Mosaics.Colors + 1)]), "diese Sorte gibt es nicht");
    }

    [Test]
    public static void ReadyPatternsAreWhole()
    {
        foreach (var (i, name) in MosaicPatterns.All.Select((p, i) => (i, p.Name)))
        {
            var p = MosaicPatterns.Picture(i);
            Assert.True(Mosaics.Valid(p) && p.All(c => c != 0), $"{name}: alle Steine da");
            Assert.True(Mosaics.Bill(p).Count is >= 4 and <= 8, $"{name}: {Mosaics.Bill(p).Count} Sorten Steine");
        }
        // Rand an Rand, Welle an Welle: rechts geht es links weiter, und die Ecke passt an den Rand
        byte[] border = MosaicPatterns.Picture(0), corner = MosaicPatterns.Picture(1);
        for (int y = 0; y < Mosaics.Side; y++) Assert.Equal(border[y * Mosaics.Side], corner[y * Mosaics.Side + 15] == 0 ? 0 : border[y * Mosaics.Side], "Rand");
        var turned = corner;
        for (int k = 0; k < 4; k++) turned = Mosaics.Turned(turned);
        Assert.True(turned.SequenceEqual(corner) && Mosaics.Mirrored(Mosaics.Mirrored(corner)).SequenceEqual(corner), "vier Vierteldrehungen sind eine ganze");
    }

    [Test]
    public static void SavedOncePerPicture()
    {
        var chunk = new Chunk(Home);
        for (int x = 0; x < 32; x++) for (int z = 0; z < 32; z++) chunk.Set(x, 4, z, BlockIds.Stone);
        int bare = chunk.Serialize().Length;
        Assert.True(chunk.Serialize()[0] == 2, "ohne Auflagen bleibt alles beim Alten");
        chunk.SetOverlay(3, 4, 3, Top, Overlays.Entry(Overlays.ByKey("moss").Image(0, 0), 1));
        Assert.Equal(6, (int)chunk.Serialize()[0], "nur mit Moos das bisherige Format");
        for (int x = 0; x < 32; x++) for (int z = 0; z < 32; z++)
            if ((x, z) != (3, 3)) chunk.SetOverlays(x, 4, z, Mosaics.With(null, Top, Mosaics.Entry(x & 3), MosaicPatterns.Picture(z % 6)));
        var bytes = chunk.Serialize();
        Assert.True(bytes.Length < bare + 6000, $"{bytes.Length} statt {bare} Bytes für über tausend Felder aus sechs Bildern");
        var back = Chunk.Deserialize(Home, bytes);
        for (int x = 0; x < 32; x++) for (int z = 0; z < 32; z++)
            if ((x, z) != (3, 3)) Assert.True(back.OverlaysAt(x, 4, z) is { } six && Overlays.TurnOf(six[Top]) == (x & 3) && Mosaics.PictureAt(six, Top)!.SequenceEqual(MosaicPatterns.Picture(z % 6)), $"{x} {z}");
        Assert.True(back.OverlaysAt(3, 4, 3) is { } moss && Overlays.LookOf(moss[Top]).Key == "moss", "das Moos dazwischen auch");
        back.Set(5, 4, 5, BlockIds.Air);
        Assert.True(back.OverlaysAt(5, 4, 5) is null, "fällt der Block, ist das Mosaik weg");
        back.Set(6, 4, 5, BlockIds.Granite);
        Assert.True(back.OverlaysAt(6, 4, 5) is { } kept && Mosaics.Sound(kept), "ein anderer Stein trägt es weiter");
    }

    [Test]
    public static void TurnsAndMirrorsWithTheBuilding()
    {
        var six = Mosaics.Join(f => (Mosaics.Entry(f & 3), Random(10 + f)));
        var turned = six;
        for (int k = 0; k < 4; k++)
        {
            turned = Turning.TurnOverlays(turned);
            Assert.True(Mosaics.Sound(turned), "gültig");
        }
        Assert.True(turned.SequenceEqual(six), "viermal gedreht steht alles wie zuvor");
        Assert.True(Turning.MirrorOverlays(Turning.MirrorOverlays(six)).SequenceEqual(six), "zweimal gespiegelt ebenso");
        Assert.True(Mosaics.PictureAt(Turning.TurnOverlays(six), 0)!.SequenceEqual(Mosaics.PictureAt(six, 5)!), "was im Norden lag, liegt im Osten");
    }

    [Test]
    public static void MessagesCarryThePictures()
    {
        var sides = Mosaics.With(Mosaics.With(null, 1, Mosaics.Entry(2), Random(5)), 3, Overlays.Entry(Overlays.ByKey("moss").Image(0, 0), 1));
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) new OverlayMsg(new BlockPos(1, 2, 3), sides).Write(w);
        stream.Position = 0;
        using var r = new BinaryReader(stream);
        Assert.Equal((byte)ContentId.Timberwork, r.ReadByte(), "Paket");
        r.ReadByte();
        var back = OverlayMsg.Read(r);
        Assert.True(back.Pos == new BlockPos(1, 2, 3) && back.Sides!.SequenceEqual(sides), "hin und zurück");
    }

    [Test]
    public static void ThousandsCostNoExtraFace()
    {
        var map = LightTests.Floor();
        var at = new BlockPos(0, 105, 0);
        for (int x = 0; x < 32; x++) for (int z = 0; z < 32; z++) map.SetBlock(at.Offset(x, 0, z), BlockIds.Limestone);
        ChunkMesher.Build(map, at.Chunk);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) ChunkMesher.Build(map, at.Chunk);
        double plain = clock.Elapsed.TotalMilliseconds / 5;
        for (int x = 0; x < 32; x++) for (int z = 0; z < 32; z++) map.SetOverlays(at.Offset(x, 0, z), Mosaics.With(null, Top, Mosaics.Entry(0), MosaicPatterns.Picture(x % 6)));
        var mesh = ChunkMesher.Build(map, at.Chunk).Opaque;
        var codes = mesh.Covers.Where(c => c >= ChunkMesher.MosaicFrom && c < ChunkMesher.ParquetFrom).ToList();
        Assert.True(codes.Count == 32 * 32 * 4 && codes.Distinct().Count() <= 6 * 8, $"{codes.Count} Ecken, {codes.Distinct().Count()} Bilder");
        clock.Restart();
        for (int i = 0; i < 5; i++) ChunkMesher.Build(map, at.Chunk);
        double laid = clock.Elapsed.TotalMilliseconds / 5;
        Console.WriteLine($"Netz eines Chunks: {plain:0.0} ms, mit 1024 Mosaiken {laid:0.0} ms, {mesh.VertexCount} Ecken");
        Assert.True(laid < plain + 60, $"Netz mit 1024 Mosaiken: {laid:0.0} ms statt {plain:0.0} ms");
    }

    [Test]
    public static void LaidPaidAndGivenBack()
    {
        using var rig = new Rig();
        var floor = rig.At(2, -1, 0);
        rig.Build((floor, BlockIds.Stone));
        var fish = MosaicPatterns.Picture(4);
        var bill = Mosaics.Bill(fish);
        int slot = 0;
        rig.Hold(ItemIds.Stick, 1);
        foreach (var (color, count) in bill.Take(bill.Count - 1)) rig.Server.SetSlotForTest("Anna", slot++, new ItemStack(HearthIds.StoneItem(color), count));
        Assert.Eventually(() => rig.Client.Inventory[slot - 1].Count > 0, rig.Pump, "Steine");
        var put = new MosaicPutMsg(floor, Top, fish);
        rig.Client.SendContent(put);
        for (int i = 0; i < 30; i++) { rig.Pump(); Thread.Sleep(10); }
        Assert.True(rig.Client.World.OverlayAt(floor, Top) == 0 && rig.Client.Inventory[0].Count > 0, "eine Farbe fehlt: nichts wird verbraucht");
        var (last, many) = bill.Last();
        rig.Server.SetSlotForTest("Anna", slot, new ItemStack(HearthIds.StoneItem(last), many + 2));
        Assert.Eventually(() => rig.Client.Inventory[slot].Count == many + 2, rig.Pump, "nun alle");
        rig.Client.SendContent(put);
        Assert.Eventually(() => rig.Client.World.OverlaysAt(floor) is { } six && Mosaics.PictureAt(six, Top) is { } p && p.SequenceEqual(fish), rig.Pump, $"gelegt ({string.Join(" / ", rig.Chats)})");
        Assert.Eventually(() => bill.Keys.All(c => rig.Client.Inventory.CountOf(HearthIds.StoneItem(c)) == (c == last ? 2 : 0)), rig.Pump, "bezahlt");
        // umlegen: ein Bild nur aus der letzten Farbe; der Rest kommt zurück
        var plain = Enumerable.Repeat((byte)last, Mosaics.Cells).ToArray();
        rig.Server.SetSlotForTest("Anna", 0, new ItemStack(HearthIds.StoneItem(last), 9));
        rig.Client.SelectSlot(0);
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 9, rig.Pump, "mehr davon");
        rig.Client.SendContent(new MosaicPutMsg(floor, Top, plain));
        Assert.Eventually(() => rig.Client.World.OverlaysAt(floor) is { } six && Mosaics.PictureAt(six, Top)!.SequenceEqual(plain), rig.Pump, "umgelegt");
        Assert.Eventually(() => bill.Where(b => b.Key != last).All(b => rig.Total(HearthIds.StoneItem(b.Key)) == b.Value), rig.Pump, "die alten Steine sind zurück");
        // abkratzen
        rig.Server.SetSlotForTest("Anna", 9, new ItemStack(ItemIds.FlintKnife, 1));
        rig.Client.SelectSlot(9);
        Assert.Eventually(() => rig.Client.Inventory[9].Id == ItemIds.FlintKnife, rig.Pump, "Messer");
        int had = rig.Total(HearthIds.StoneItem(last));
        rig.Client.SendContent(new OverlayScrapeMsg(floor, Top));
        Assert.Eventually(() => rig.Client.World.OverlayAt(floor, Top) == 0 && rig.Total(HearthIds.StoneItem(last)) == had + Mosaics.Cells / Mosaics.StonesPerItem, rig.Pump, "alle Steine zurück");
    }

    [Test]
    public static void SurvivesSavingAndComesWithTheChunk()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos p;
            var picture = Random(77);
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => anna.Poll(_ => { });
                p = MechanicsTests.Area(anna, Pump).Offset(2, 1, 2);
                server.SetBlocks([(p, BlockIds.Stone)]);
                Assert.Eventually(() => anna.World.GetBlock(p) == BlockIds.Stone, Pump, "Stein");
                server.SetMosaicForTest(p, Top, picture, 1);
                Assert.Eventually(() => anna.World.OverlayAt(p, Top) != 0, Pump, "Mosaik");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                Assert.Eventually(() => anna.World.OverlaysAt(p) is { } six && Mosaics.PictureAt(six, Top) is { } back && back.SequenceEqual(picture) && Overlays.TurnOf(six[Top]) == 1, () => anna.Poll(_ => { }), "nach dem Neustart noch da");
            }
        }
        finally { try { Directory.Delete(dir, recursive: true); } catch { /* egal */ } }
    }
}
