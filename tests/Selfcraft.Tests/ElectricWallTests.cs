using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Konstruktionsblock: verkleiden, Kabel darin, Eigenschaften des eingesetzten Blocks, Keller, Netz, Bild, Spielstand.</summary>
public static class ElectricWallTests
{
    private const int West = 1, Top = 2;

    private static readonly CableKind Copper = Cables.Kinds[0], Cloth = Cables.Kinds[1], Heavy = Cables.Kinds[2];

    private static string Name(ushort id) => BlockRegistry.Get(id).Name;

    private static ChunkMap World()
    {
        var w = new ChunkMap();
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
            w.PutChunk(new Chunk(new ChunkPos(x, y, z)));
        return w;
    }

    /// <summary>Eine Rille von <paramref name="wide"/> Würfeln Breite mitten in der Westseite, bis zur Mitte tief, waagerecht durch den ganzen Block.</summary>
    private static byte[] Groove(int wide = 4)
    {
        var bits = Chiseled.Full();
        for (int z = 0; z < 16; z += wide)
        for (int x = 0; x < 8; x += wide)
            Chiseled.Carve(bits, x, 8 - wide / 2, z, wide);
        return bits;
    }

    [Test]
    public static void CoversCloseARoomAndDoNothingElse()
    {
        foreach (ushort m in Chiseled.Materials.Except(MoreCuts.Materials)) Assert.True(Constructs.CanCover(m), Name(m) + " lässt sich meißeln, also auch einsetzen");
        foreach (ushort id in (ushort[])[Soil.Dirt(2), BlockIds.LogPlaced, BlockIds.WattleDaub]) Assert.True(Constructs.CanCover(id), Name(id));
        foreach (var def in BlockRegistry.All.Where(d => Constructs.CanCover(d.Id)))
        {
            Assert.True(Rooms.IsWall(def.Id) && def.Opaque && def.Breakable, def.Name + " schließt einen Raum");
            Assert.True(ContainerRules.KindOf(def.Id) == ContainerKind.None && !Electrics.Is(def.Id) && !def.Interactable, def.Name + " ist kein Gerät");
        }
        foreach (ushort id in (ushort[])[BlockIds.Construct, BlockIds.Chest, BlockIds.Battery, BlockIds.CableDuct, BlockIds.Water, BlockIds.Air, BlockIds.Bedrock,
                     BlockIds.Leaves, BlockIds.WoodDoor, BlockIds.Millstone, BlockIds.SteamEngine, BlockIds.StoragePipe])
            Assert.True(!Constructs.CanCover(id), Name(id) + " nicht");
        Console.WriteLine("Verkleidungen: " + string.Join(", ", BlockRegistry.All.Where(d => Constructs.CanCover(d.Id)).Select(d => d.Name)));
        Assert.Equal(BlockIds.LogPlaced, (int)Constructs.CoverFor(BlockIds.Log, false), "ein Stamm in der Wand gehört zu keinem Baum");
        Assert.Equal((int)Chiseled.Of(BlockIds.Log), Chiseled.Of(BlockIds.LogPlaced), "und lässt sich meißeln wie jeder Stamm");
        Assert.Equal(0, (int)Constructs.CoverFor(Soil.Dirt(2), true), "Erde nimmt keine Form an");
    }

    [Test]
    public static void FrameCableAndCoverGoInAndComeOut()
    {
        using var rig = new Rig();
        var wall = rig.At(2);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rig.At(1, -1), BlockIds.Stone));
        rig.Hold(BlockIds.Construct, 2);
        rig.Place(wall, Top, BlockIds.Construct, "Rahmen");

        rig.Hold(Copper.First, 3);
        rig.Client.RequestPlace(wall);
        Assert.Eventually(() => Constructs.CableAt(rig.Client.World, wall) == Copper, rig.Pump, "Kabel im Rahmen");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 2, rig.Pump, "eins verbraucht");
        rig.Client.RequestPlace(wall);
        Assert.Equal(2, rig.Settled(Copper.First), "dasselbe noch einmal kostet nichts");
        rig.Hold(Cloth.First, 1);
        rig.Client.RequestPlace(wall);
        Assert.Eventually(() => Constructs.CableAt(rig.Client.World, wall) == Cloth && rig.Total(Copper.First) == 1, rig.Pump, "getauscht, das alte kommt zurück");
        rig.Server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
        rig.Client.UseBlock(wall);
        Assert.Eventually(() => Constructs.CableAt(rig.Client.World, wall) is null && rig.Total(Cloth.First) == 1, rig.Pump, "mit leerer Hand heraus");
        rig.Hold(Cloth.First, 1);
        rig.Client.RequestPlace(wall);
        Assert.Eventually(() => Constructs.CableAt(rig.Client.World, wall) == Cloth, rig.Pump, "wieder hinein");

        rig.Hold(BlockIds.Chest, 1);
        rig.Client.RequestPlace(wall);
        Assert.Equal(1, rig.Settled(BlockIds.Chest), "eine Truhe passt nicht hinein");
        rig.Hold(BlockIds.BrickWall, 2);
        rig.Place(wall, West, BlockIds.BrickWall, "verkleidet: an der Stelle steht der Ziegelblock");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 1, rig.Pump, "einer verbraucht");
        Assert.Equal(Cloth, Constructs.CableAt(rig.Client.World, wall), "das Kabel bleibt darin");
        Assert.Equal("Konstruktionsblock · Isoliertes Kabel · bis 300 W · nicht verbunden", BlockInfo.StateText(rig.Client.World, wall, BlockIds.BrickWall), "die Wand sagt, was in ihr steckt");

        // Abbauen: erst kommt die Verkleidung ab, dann der Rahmen mit dem Kabel
        int frames = rig.Total(BlockIds.Construct), cables = rig.Total(Cloth.First);
        rig.Client.RequestBreak(wall);
        Assert.Eventually(() => rig.Block(wall) == BlockIds.Construct, rig.Pump, "der Rahmen bleibt stehen");
        Assert.Equal(Cloth, Constructs.CableAt(rig.Client.World, wall), "mit seinem Kabel");
        Assert.Equal(cables, rig.Settled(Cloth.First), "es fiel nicht heraus");
        rig.Client.RequestBreak(wall);
        Assert.Eventually(() => rig.Block(wall) == BlockIds.Air, rig.Pump, "Rahmen weg");
        Assert.Equal(frames + 1, rig.Settled(BlockIds.Construct), "genau ein Rahmen zurück");
        Assert.Equal(cables + 1, rig.Total(Cloth.First), "und das Kabel");
        Assert.Equal(0, (int)rig.Client.World.InlayAt(wall), "nichts bleibt zurück");
    }

    [Test]
    public static void ACoverTakesTheChiseledShape()
    {
        using var rig = new Rig();
        var wall = rig.At(2);
        var groove = Groove();
        rig.Build((rig.At(2, -1), BlockIds.Stone));
        rig.Server.SetConstructForTest(wall, Heavy, bits: groove);
        Assert.Eventually(() => rig.Client.World.ShapeAt(wall) is not null, rig.Pump, "gemeißelter Rahmen");
        rig.Hold(Soil.Dirt(2), 1);
        rig.Client.RequestPlace(wall);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("nicht meißeln")), rig.Pump, "Erde nimmt die Form nicht an");
        rig.Hold(BlockIds.Granite, 1);
        rig.Place(wall, West, Chiseled.Of(BlockIds.Granite), "Granit in der Form des Rahmens");
        Assert.True(rig.Client.World.ShapeAt(wall)!.SequenceEqual(groove), "die Rille bleibt");
        Assert.Equal(Heavy, Constructs.CableAt(rig.Client.World, wall), "das Kabel auch");
        Grip.Pickaxe(rig.Server, rig.Client, rig.Pump);
        rig.Client.RequestBreak(wall);
        Assert.Eventually(() => rig.Block(wall) == BlockIds.Construct, rig.Pump, "wieder offen");
        Assert.True(rig.Client.World.ShapeAt(wall)!.SequenceEqual(groove), "der Rahmen behält seine Form");

        // Glatt verkleidet und danach gemeißelt: dasselbe
        var second = rig.At(3);
        rig.Server.SetConstructForTest(second, Copper, BlockIds.Log);
        Assert.Eventually(() => rig.Block(second) == BlockIds.LogPlaced, rig.Pump, "Stamm");
        rig.Server.SetChiseledForTest(second, BlockIds.Log, groove);
        Assert.Eventually(() => rig.Block(second) == Chiseled.Of(BlockIds.Log), rig.Pump, "gemeißelt");
        Assert.Equal(Copper, Constructs.CableAt(rig.Client.World, second), "der Rahmen dahinter bleibt");
    }

    [Test]
    public static void NothingIsLostWhenTheWallVanishes()
    {
        using var rig = new Rig();
        var a = rig.At(2);
        rig.Stand();
        rig.Server.SetConstructForTest(a, Copper, Soil.Dirt(2));
        Assert.Eventually(() => rig.Block(a) == Soil.Dirt(2), rig.Pump, "Erde");
        rig.Server.SetBlocks((a, Soil.Grass(2)));
        Assert.Eventually(() => rig.Block(a) == Soil.Grass(2), rig.Pump, "sie wächst zu");
        Assert.Equal(Copper, Constructs.CableAt(rig.Client.World, a), "das Kabel bleibt");
        rig.Server.SetBlocks((a, BlockIds.Air));
        Assert.Eventually(() => rig.Total(BlockIds.Construct) == 1 && rig.Total(Copper.First) == 1, rig.Pump, "Rahmen und Kabel fallen heraus");
    }

    [Test]
    public static void CablesInTheWallCarryPowerWithTheirLoss()
    {
        var w = World();
        BlockPos At(int i, int y = 100, int z = 0) => new(i, y, z);
        void Wall(BlockPos p, CableKind? cable, ushort cover) { w.SetBlock(p, BlockIds.Construct); w.SetInlay(p, Constructs.With(cable)); w.SetBlock(p, cover); }
        ushort bulb = ElectricLamps.Make(ElectricLamps.Kinds[0], Mount.Wall, 3);
        w.SetBlock(At(0), BlockIds.Battery);
        Wall(At(1), Copper, BlockIds.Stone);
        Wall(At(2), Copper, BlockIds.BrickWall);
        Wall(At(3), Heavy, BlockIds.Construct);
        w.SetBlock(At(4), Cables.Make(Copper, 3));
        w.SetBlock(At(5), bulb);
        var net = PowerGrid.Component(w, At(0), []);
        Assert.True(net.Contains(At(5)) && net.Count == 6, $"durch die Wand verbunden, {net.Count} Stellen");
        var flow = PowerGrid.Solve(w, net, [new GridSource(At(0), 500, true)], [new GridLoad(At(5), 10)]);
        double kept = (1 - Copper.Loss) * (1 - Copper.Loss) * (1 - Heavy.Loss) * (1 - Copper.Loss);
        Assert.True(System.Math.Abs(flow.Got[At(5)] - 10) < 1e-6 && System.Math.Abs(flow.Given[At(0)] - 10 / kept) < 1e-6, $"mit dem Verlust jeder Art: {flow.Given[At(0)]}");
        flow = PowerGrid.Solve(w, net, [new GridSource(At(0), 500, true)], [new GridLoad(At(5), 400)]);
        Assert.True(flow.Got[At(5)] <= Copper.MaxWatts, "und höchstens so viel, wie das dünnste trägt");

        Wall(At(2), null, BlockIds.Stone);
        Assert.Equal(2, PowerGrid.Component(w, At(0), []).Count, "ein Rahmen ohne Kabel leitet nicht");
        Wall(At(2), Copper, BlockIds.Stone);

        // Ein Schalter an der Wand schaltet das Kabel dahinter
        ushort off = Facings.Make(BlockIds.PowerSwitch, 2), on = Electrics.With(off, true);
        var plate = PowerNet.Step(At(2), PowerNet.Opposite(PowerNet.FacingDir(2)));
        w.SetBlock(plate, off);
        Assert.True(!PowerGrid.Component(w, At(0), []).Contains(At(5)), "aus: dahinter kommt nichts an");
        Assert.True(BlockInfo.StateText(w, At(2), BlockIds.Stone).Contains("vom Schalter getrennt"), "das sagt die Wand auch");
        w.SetBlock(plate, on);
        Assert.True(PowerGrid.Component(w, At(0), []).Contains(At(5)), "an: es geht weiter");
        w.SetBlock(plate, Facings.Make(BlockIds.PowerSwitch, 0));
        Assert.True(PowerGrid.Component(w, At(0), []).Contains(At(5)), "ein Schalter, der an einer anderen Wand hängt, ändert nichts");

        // Der Türantrieb hängt an der Wand und bekommt seinen Strom aus ihr
        ushort drive = Facings.Make(BlockIds.DoorDrive, 2);
        w.SetBlock(plate, drive);
        Assert.True(PowerGrid.Component(w, At(0), []).Contains(plate), "Türantrieb an der Wand");
    }

    [Test]
    public static void PowerRunsThroughTheWallOnTheServer()
    {
        using var rig = new Rig();
        ushort bulb = ElectricLamps.Make(ElectricLamps.Kinds[0], Mount.Wall, 1);
        rig.Build((rig.At(2, 0, -1), BlockIds.Battery), (rig.At(2, -1), BlockIds.Stone));
        for (int i = 0; i < 3; i++) rig.Server.SetConstructForTest(rig.At(2, 0, i), Cloth, BlockIds.BrickWall);
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 2)) == BlockIds.BrickWall, rig.Pump, "Mauer");
        rig.Server.SetBlocks((rig.At(1, 0, 2), bulb));
        rig.Server.SetBatteryForTest(rig.At(2, 0, -1), 0.5);
        Assert.Eventually(() => ElectricLamps.IsOn(rig.Block(rig.At(1, 0, 2))), rig.Pump, "die Lampe an der Wand leuchtet, kein Kabel ist zu sehen");
        rig.Stand();
        rig.Server.SetBlocks((rig.At(1, 0, 1), Facings.Make(BlockIds.PowerSwitch, 1)));
        Assert.Eventually(() => !ElectricLamps.IsOn(rig.Block(rig.At(1, 0, 2))), rig.Pump, "der Schalter davor macht sie aus");
        rig.Client.UseBlock(rig.At(1, 0, 1));
        Assert.Eventually(() => ElectricLamps.IsOn(rig.Block(rig.At(1, 0, 2))), rig.Pump, "und wieder an");
    }

    [Test]
    public static void ACellarOfConstructBlocksIsACellar()
    {
        var w = World();
        // Innen 3 × 2 × 3, alles ringsum aus Stein; die Westwand aus Konstruktionsblöcken
        void Build(Action<BlockPos> west)
        {
            for (int y = 99; y <= 102; y++)
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
            {
                var p = new BlockPos(x, y, z);
                bool inside = System.Math.Abs(x) < 2 && System.Math.Abs(z) < 2 && y is 100 or 101 && System.Math.Abs(x) < 2 && System.Math.Abs(z) < 2;
                if (!inside && x == -2 && System.Math.Abs(z) < 2 && y is 100 or 101 && x == -2 && System.Math.Abs(z) < 2) west(p);
                else w.SetBlock(p, inside ? BlockIds.Air : BlockIds.Stone);
            }
        }
        RoomInfo Room() => Rooms.Find(w, new BlockPos(0, 100, 0));
        Build(p => w.SetBlock(p, BlockIds.Stone));
        var plain = Room();
        Assert.True(plain.IsCellar && plain.OtherWalls == 0 && plain.SkylightShare == 0, "der Keller aus Stein");

        void Frame(BlockPos p, ushort cover, byte[]? bits)
        {
            w.SetBlock(p, BlockIds.Construct);
            w.SetInlay(p, Constructs.With(Copper));
            w.SetShape(p, bits);
            if (cover != 0) w.SetBlock(p, Constructs.CoverFor(cover, bits is not null));
        }
        Build(p => Frame(p, BlockIds.Stone, null));
        Assert.Equal(plain, Room(), "mit Kabel in der Wand genau derselbe Keller");
        Build(p => Frame(p, BlockIds.Stone, Groove()));
        Assert.Equal(plain, Room(), "auch mit einer Rille für das Kabel");
        Build(p => Frame(p, BlockIds.Planks, null));
        Assert.True(Room() is { IsCellar: true } wood && wood.OtherWalls == 6 && wood.SoilWeight < plain.SoilWeight, "Bretter kühlen wie Bretter");
        Build(p => Frame(p, 0, null));
        Assert.True(!Room().IsRoom, "offene Rahmen schließen nichts ab");
        var hole = Chiseled.Full();
        for (int x = 0; x < 16; x += 8) Chiseled.Carve(hole, x, 0, 0, 8);
        Build(p => Frame(p, BlockIds.Stone, hole));
        Assert.True(!Room().IsRoom, "ein Loch durch die Wand macht ihn undicht");
        // Und die Decke
        Build(p => w.SetBlock(p, BlockIds.Stone));
        Frame(new BlockPos(0, 102, 0), BlockIds.Stone, null);
        Assert.Equal(plain, Room(), "Decke");
    }

    [Test]
    public static void OpenFramesLetLightThrough()
    {
        var w = World();
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++)
            w.SetBlock(new BlockPos(x, 100, z), BlockIds.Stone);
        var p = new BlockPos(0, 100, 0);
        int Sky() => LightRegion.At(w, 0, 99, 0).Sky;
        int closed = Sky();
        w.SetBlock(p, BlockIds.Construct);
        w.SetInlay(p, Constructs.With(Copper));
        Assert.True(Sky() == LightRegion.MaxLight, $"durch den offenen Rahmen fällt Licht ({closed} → {Sky()})");
        w.SetShape(p, Groove());
        Assert.True(Sky() == LightRegion.MaxLight, "auch gemeißelt");
        w.SetBlock(p, Chiseled.Of(BlockIds.Stone));
        Assert.Equal(closed, Sky(), "verkleidet nicht mehr");
    }

    [Test]
    public static void TheChunkRemembersTheWall()
    {
        var c = new Chunk(new ChunkPos(0, 3, 0));
        c.Set(1, 2, 3, BlockIds.Construct);
        c.SetInlay(1, 2, 3, Constructs.With(Heavy));
        c.Set(1, 2, 3, BlockIds.Stone);
        c.Set(4, 5, 6, BlockIds.Construct);
        var d = Chunk.Deserialize(c.Pos, c.Serialize());
        Assert.True(d.Get(1, 2, 3) == BlockIds.Stone && d.InlayAt(1, 2, 3) == Constructs.With(Heavy) && d.Shapes is null && d.InlayAt(4, 5, 6) == 0, "ohne Formen");
        c.SetShape(4, 5, 6, Groove());
        c.SetInlay(4, 5, 6, Constructs.Empty);
        d = Chunk.Deserialize(c.Pos, c.Serialize());
        Assert.True(d.ShapeAt(4, 5, 6)!.SequenceEqual(Groove()) && d.InlayAt(4, 5, 6) == Constructs.Empty && d.InlayAt(1, 2, 3) == Constructs.With(Heavy), "mit Form");
        Assert.True(c.Clone().InlayAt(1, 2, 3) == Constructs.With(Heavy), "Kopie");
        // Ein Chunk, in dem alles gleich ist, darf mit Eintrag nicht zusammengefasst werden
        var full = new Chunk(new ChunkPos(0, 0, 0), BlockIds.Stone);
        full.Set(0, 0, 0, BlockIds.Construct);
        full.SetInlay(0, 0, 0, Constructs.With(Copper));
        full.Set(0, 0, 0, BlockIds.Stone);
        Assert.Equal((int)Constructs.With(Copper), Chunk.Deserialize(full.Pos, full.Serialize()).InlayAt(0, 0, 0), "voller Chunk");
        full.Set(0, 0, 0, BlockIds.Air);
        Assert.True(full.Inlays is null, "weg mit dem Block");
    }

    [Test]
    public static void TheWallSurvivesARestart()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos at;
        using (var server = new GameServer(MechanicsTests.Options(dir)))
        {
            server.Start();
            using var client = Selfcraft.Core.Client.GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => client.Poll(_ => { });
            at = MechanicsTests.Area(client, Pump).Offset(1, 1, 1);
            server.SetConstructForTest(at, Cloth, BlockIds.Granite, Groove());
            Assert.Eventually(() => Constructs.CableAt(client.World, at) == Cloth && client.World.GetBlock(at) == Chiseled.Of(BlockIds.Granite), Pump, "steht");
        }
        using (var server = new GameServer(MechanicsTests.Options(dir)))
        {
            server.Start();
            using var client = Selfcraft.Core.Client.GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => client.Poll(_ => { });
            Assert.Eventually(() => Constructs.CableAt(client.World, at) == Cloth && client.World.GetBlock(at) == Chiseled.Of(BlockIds.Granite)
                && client.World.ShapeAt(at) is { } s && s.SequenceEqual(Groove()), Pump, "nach dem Neustart genauso");
        }
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }

    [Test]
    public static void TheCableShowsWhereTheWallIsOpen()
    {
        var w = World();
        var at = new BlockPos(5, 100, 5);
        int Copperish() { var mesh = ChunkMesher.Build(w, at.Chunk).Opaque; return mesh.Layers.Count(l => (int)l == Electrics.TileCopperWire); }
        int Sleeves() { var mesh = ChunkMesher.Build(w, at.Chunk).Opaque; return mesh.Layers.Count(l => (int)l == Electrics.TileCeramic); }
        w.SetBlock(at, BlockIds.Construct);
        w.SetInlay(at, Constructs.With(Copper));
        Assert.True(Sleeves() > 0 && Copperish() == 0, "unverbunden: nur der Isolator");
        w.SetBlock(at.Offset(1, 0, 0), BlockIds.Battery);
        Assert.True(Copperish() > 0, "zum Akku hin");
        w.SetBlock(at, BlockIds.Stone);
        Assert.True(Copperish() == 0 && Sleeves() == 0, "hinter glattem Stein unsichtbar");
        w.SetShape(at, null);
        w.SetBlock(at, Chiseled.Of(BlockIds.Stone));
        w.SetShape(at, Groove());
        Assert.True(Copperish() > 0, "in der Rille sichtbar");
        w.SetBlock(at, BlockIds.Stone);
        w.SetBlock(at.Offset(-1, 0, 0), Cables.Make(Copper, 0));
        Assert.True(Sleeves() > 0, "wo es herauskommt, sitzt eine Tülle");
        // Das Kabel an der Wand und das in der Wand treffen sich in der Mitte der Fläche, auch über eine Chunkgrenze
        foreach (int x in (int[])[5, 0, 31])
        {
            var p = new BlockPos(x, 100, 9);
            w.SetBlock(p, BlockIds.Construct);
            w.SetInlay(p, Constructs.With(Cloth));
            w.SetBlock(p, BlockIds.Stone);
            var front = p.Offset(-1, 0, 0);
            w.SetBlock(front, Cables.Make(Cloth, 0));
            var mesh = ChunkMesher.Build(w, front.Chunk).Opaque;
            float border = front.X - front.Chunk.X * 32 + 1;
            bool meets = false;
            for (int i = 0; i < mesh.VertexCount; i++)
                meets |= (int)mesh.Layers[i] == Electrics.TileCloth && MathF.Abs(mesh.Positions[i * 3] - border) < 0.01f && MathF.Abs(mesh.Positions[i * 3 + 2] - 9.5f) < 0.15f;
            Assert.True(meets, $"das Kabel geht bei x = {x} bis in die Wand");
        }
    }

    [Test]
    public static void TheFrameFollowsTheChisel()
    {
        var full = Constructs.FrameShape(null);
        int beams = Chiseled.Count(full);
        Assert.Equal(12 * 16 * 4 - 8 * 2 * 8, beams, "zwölf Balken, zwei Würfel dick");
        Assert.True(!Chiseled.Get(full, 8, 8, 8) && !Chiseled.Get(full, 8, 8, 0) && Chiseled.Get(full, 0, 8, 0), "dazwischen offen");
        var half = Chiseled.Full();
        for (int z = 0; z < 16; z += 8)
        for (int x = 0; x < 16; x += 8)
            Chiseled.Carve(half, x, 8, z, 8);
        var low = Constructs.FrameShape(half);
        Assert.True(Chiseled.Get(low, 0, 7, 8) && !Chiseled.Get(low, 8, 7, 8) && !Chiseled.Get(low, 0, 8, 0), "die obere Kante liegt auf halber Höhe");
        Assert.True(ReferenceEquals(low, Constructs.FrameShape(half)), "einmal gerechnet");
    }
}
