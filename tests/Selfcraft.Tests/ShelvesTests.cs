using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Bauen und Einrichten, Gruppe „Ablagen“: Regale und was darauf steht.</summary>
public static class ShelvesTests
{
    // angeklickte Seiten des Nachbarn (PowerNet.Dirs)
    private const int EastSide = 0, WestSide = 1, Top = 2, SouthSide = 4, NorthSide = 5;

    private static readonly ushort[] ShelfItems = [Shelves.Branch, Shelves.Board];

    private static ChunkMap Ground()
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
        for (int x = -32; x < 64; x++)
        for (int z = -32; z < 64; z++)
        for (int y = 96; y <= 99; y++) map.SetBlock(new BlockPos(x, y, z), BlockIds.Stone);
        return map;
    }

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    // ---------------- Kennungen und Form ----------------

    [Test]
    public static void ShelvesAreWoodAndComeBackWhole()
    {
        foreach (ushort first in ShelfItems)
        for (int n = 0; n < 8; n++)
        {
            var id = (ushort)(first + n);
            var d = BlockRegistry.Get(id);
            Assert.True(!d.Opaque && d.Solid && d.Interactable && d.Material == BlockMaterial.Wood && !d.NeedsTool, $"{d.Name} ({id}): Holz, fest, durchsichtig, mit der Hand abzubauen");
            Assert.True(Blazes.Burnable(id), $"{d.Name}: Holz brennt");
            var got = BlockDrops.Roll(id, null, new Random(1));
            Assert.True(got.Count == 1 && got[0].Id == first && got[0].Count == 1, $"{d.Name}: kommt ganz zurück");
            Assert.Equal(ContainerKind.Shelf, ContainerRules.KindOf(id), "Behälter");
            Assert.Equal(n >= 4, Shelves.IsStanding(id), "erst die hängenden, dann die stehenden");
        }
        Assert.Equal(Shelves.ShelfMost, ContainerRules.SlotCount(ContainerKind.Shelf), "je Stück ein Feld");
    }

    [Test]
    public static void ShapesStayInsideTheirBody()
    {
        foreach (ushort first in ShelfItems)
        for (int n = 0; n < 8; n++)
        for (int mask = 0; mask < 16; mask++)
        {
            var id = (ushort)(first + n);
            var form = Models.Connected(id, mask);
            Assert.True(form.Count > 6, $"{Name(first)}: hat eine Form");
            var body = Shelves.Boxes(Ground(), default, id)[0];
            foreach (var p in form.Where(p => p.RotX == 0 && p.RotY == 0 && p.RotZ == 0))
            {
                // Zapfen, Rinde und Nägel dürfen eine Spur vorstehen; Pfosten an einer Fuge gehören halb zum Nachbarn
                float side = mask == 0 ? 0.35f : 0.8f;
                Assert.True(p.X0 >= body.X0 - side && p.X1 <= body.X1 + side && p.Z0 >= body.Z0 - side && p.Z1 <= body.Z1 + side && p.Y0 >= -0.01f && p.Y1 <= 16.01f,
                    $"{Name(first)} ({n}, Nachbarn {mask}): Teil {p.X0:0.##},{p.Y0:0.##},{p.Z0:0.##}–{p.X1:0.##},{p.Y1:0.##},{p.Z1:0.##} ragt heraus");
            }
        }
    }

    [Test]
    public static void SameShelvesGrowTogether()
    {
        for (int f = 0; f < 4; f++)
        {
            var at = new BlockPos(5, 100, 5);
            var (lx, lz) = Shelves.Out(f, -1, 0);
            foreach (var (dx, dy, dz, bit) in ((int, int, int, int)[])[(lx, 0, lz, Shelves.Left), (-lx, 0, -lz, Shelves.Right), (0, 1, 0, Shelves.Up), (0, -1, 0, Shelves.Down)])
            {
                int Mask(ushort other) => Shelves.Mask((ushort)(Shelves.Board + f), (x, y, z) => (x, y, z) == (dx, dy, dz) ? other : BlockIds.Air);
                Assert.Equal(bit, Mask((ushort)(Shelves.Board + f)), $"Richtung {f}: gleiches Regal");
                Assert.Equal(bit, Mask((ushort)(Shelves.Board + 4 + f)), "auch auf ein stehendes");
                Assert.Equal(0, Mask((ushort)(Shelves.Board + (f + 1) % 4)), "nicht, wenn es woanders hinzeigt");
                Assert.Equal(0, Mask((ushort)(Shelves.Branch + f)), "nicht mit dem Steckregal");
            }
        }
    }

    [Test]
    public static void OtherFurnitureStaysInsideItsBody()
    {
        foreach (ushort first in (ushort[])[Shelves.ToolWall, Shelves.Showcase, Shelves.Cupboard])
        for (int n = 0; n < 4; n++)
        for (int mask = 0; mask < (first == Shelves.Showcase ? 1 : 16); mask++)
        {
            var id = (ushort)(first + n);
            var d = BlockRegistry.Get(id);
            Assert.True(!d.Opaque && d.Interactable && d.Material == BlockMaterial.Wood && Blazes.Burnable(id), $"{d.Name}: Holz, brennt, durchsichtig");
            Assert.Equal(first, BlockDrops.Roll(id, null, new Random(1)).Single().Id, "kommt ganz zurück");
            var form = first == Shelves.Showcase ? Models.Block(id)! : Models.Connected(id, mask);
            Assert.True(form.Count > 10, $"{d.Name}: hat eine Form");
            var body = Shelves.Boxes(Ground(), default, id)[0];
            foreach (var p in form.Where(p => p.RotX == 0 && p.RotY == 0 && p.RotZ == 0))
                Assert.True(p.X0 >= body.X0 - 0.9f && p.X1 <= body.X1 + 0.9f && p.Z0 >= body.Z0 - 0.9f && p.Z1 <= body.Z1 + 0.9f && p.Y0 >= -0.01f && p.Y1 <= 16.01f,
                    $"{d.Name} ({n}, Nachbarn {mask}): Teil {p.X0:0.##},{p.Y0:0.##},{p.Z0:0.##}–{p.X1:0.##},{p.Y1:0.##},{p.Z1:0.##} ragt heraus");
        }
        // Schränke werden nur übereinander zu einem, Werkzeugwände nach allen Seiten
        var (lx, lz) = Shelves.Out(0, -1, 0);
        Assert.Equal(0, Shelves.Mask(Shelves.Cupboard, (x, y, z) => (x, y, z) == (lx, 0, lz) ? Shelves.Cupboard : BlockIds.Air), "Schrank neben Schrank");
        Assert.Equal(Shelves.Up, Shelves.Mask(Shelves.Cupboard, (x, y, z) => y == 1 ? Modern.With(Shelves.Cupboard, true) : BlockIds.Air), "auch unter einem offenen");
        Assert.Equal(Shelves.Left, Shelves.Mask(Shelves.ToolWall, (x, y, z) => (x, y, z) == (lx, 0, lz) ? Shelves.ToolWall : BlockIds.Air), "Werkzeugwand neben Werkzeugwand");
    }

    // ---------------- Plätze ----------------

    [Test]
    public static void ToolsHangInsideTheWall()
    {
        Assert.True(!Shelves.Fits(ContainerKind.ToolWall, ItemIds.Loaf) && !Shelves.Fits(ContainerKind.ToolWall, BlockIds.Stone), "nur Werkzeug, Waffen, Schilde");
        Assert.True(Shelves.Fits(ContainerKind.ToolWall, ItemIds.FlintAxe) && Shelves.Fits(ContainerKind.ToolWall, ItemIds.FlintSpear), "Werkzeug und Waffen");
        int count = 0;
        foreach (var item in ItemRegistry.All.Where(d => Shelves.Fits(ContainerKind.ToolWall, d.Id)))
            for (int place = 0; place < Shelves.ToolPlaces; place++)
            {
                var tools = new ItemStack[Shelves.ToolPlaces];
                tools[place] = new ItemStack(item.Id, 1);
                var m = new MeshData();
                Models.EmitShelved(m, Shelves.ToolWall, tools, 1, 0);
                Assert.True(m.VertexCount > 0, $"{item.Name}: ist zu sehen");
                float Least(int axis) => Enumerable.Range(0, m.VertexCount).Min(i => m.Positions[i * 3 + axis]) * 16;
                float Most(int axis) => Enumerable.Range(0, m.VertexCount).Max(i => m.Positions[i * 3 + axis]) * 16;
                Assert.True(Least(0) > -0.1f && Most(0) < 16.1f && Least(1) > -0.1f && Most(1) < 16.1f,
                    $"{item.Name} auf Platz {place}: bleibt auf der Wand ({Least(0):0.##}–{Most(0):0.##}, {Least(1):0.##}–{Most(1):0.##})");
                Assert.True(Least(2) > 1.2f && Most(2) < 7, $"{item.Name} auf Platz {place}: hängt vor den Dielen ({Least(2):0.##}–{Most(2):0.##})");
                count++;
            }
        Assert.True(count > 200, $"viele Werkzeuge geprüft ({count})");
    }

    [Test]
    public static void ToolWallPlacesFollowWhatHangsThere()
    {
        var empty = new ItemStack[Shelves.ToolPlaces];
        int At(double x, double y, ItemStack[] there, ushort held) =>
            Shelves.PlaceAt(Shelves.ToolWall, PlaceSpot.Of(new Vec3d(x / 16, y / 16, 0.1), default), there, held);
        Assert.Equal(0, At(2.6, 6, empty, ItemIds.FlintAxe), "links");
        Assert.Equal(1, At(6.4, 6, empty, ItemIds.FlintAxe), "daneben");
        Assert.Equal(2, At(10.4, 8, empty, ItemIds.FlintAxe), "rechte Hälfte");
        Assert.Equal(3, At(14, 3, empty, ItemIds.FlintAxe), "ganz rechts");
        ushort shield = ItemRegistry.All.First(d => ItemRegistry.Shield(d.Id) is not null).Id;
        Assert.Equal(0, At(6.4, 12, empty, shield), "ein Schild nimmt das obere Viertel");
        Assert.Equal(1, At(2.6, 4, empty, shield), "oder das untere");
        ItemStack[] hung = [new ItemStack(shield, 1), default, default, default];
        Assert.Equal(1, At(2.6, 4, hung, 0), "neben einem Schild teilt sich die Hälfte in oben und unten");
        Assert.Equal(3, At(14, 3, hung, 0), "die andere Hälfte bleibt, wie sie ist");
    }

    [Test]
    public static void TheLookGoesThroughTheGlass()
    {
        var at = new BlockPos(-3, 100, 7);
        for (int n = 0; n < 4; n++)
        for (int place = 0; place < Shelves.ShowPlaces; place++)
        {
            var id = (ushort)(Shelves.Showcase + n);
            double px = place % 2 == 0 ? 4.7 : 11.3, pz = place < 2 ? 4.6 : 11.1;
            Vec3d World(double x, double y, double z)
            {
                var (wx, wz) = (x / 16 - 0.5, z / 16 - 0.5);
                for (int k = 0; k < n; k++) (wx, wz) = (-wz, wx);
                return new Vec3d(at.X + 0.5 + wx, at.Y + y / 16, at.Z + 0.5 + wz);
            }
            // schräg von vorn oben auf das Stück geschaut; getroffen wird zuerst das Glas obendrauf
            var target = World(px, Shelves.ClothFront, pz);
            var eye = World(px, 40, pz + 12);
            var look = (target - eye).Normalized();
            double hit = (eye.Y - (at.Y + 15 / 16.0)) / -look.Y;
            Assert.Equal(place, Shelves.PlaceAt(id, PlaceSpot.Unpack(Shelves.Aim(at, id, eye, look, hit).Pack())), $"Vitrine {n}, Platz {place}");
        }
    }

    [Test]
    public static void TheLookFindsItsPlace()
    {
        var at = new BlockPos(10, 100, -4);
        foreach (ushort first in ShelfItems)
        for (int n = 0; n < 8; n++)
        for (int place = 0; place < Shelves.ShelfPlaces; place++)
        {
            var id = (ushort)(first + n);
            // Mitte der Ware auf diesem Platz, aus drei Richtungen von vorn angesehen
            double px = 2.3 + 3.8 * (place % 4), py = (place < 4 ? Shelves.HighBoard : Shelves.LowBoard) + 2.5, pz = Shelves.GoodsDepth;
            Vec3d World(double x, double y, double z)
            {
                var (wx, wz) = (x / 16 - 0.5, z / 16 - 0.5);
                for (int k = 0; k < (n & 3); k++) (wx, wz) = (-wz, wx);
                return new Vec3d(at.X + 0.5 + wx, at.Y + y / 16, at.Z + 0.5 + wz);
            }
            foreach (double side in (double[])[0, -18, 18])
            {
                var eye = World(px + side, py, pz + 32);
                var look = (World(px, py, pz) - eye).Normalized();
                double front = (World(px, py, pz) - eye).Length * (32 - (Shelves.ShelfDepth - pz)) / 32; // bis zur Vorderseite des Körpers
                var spot = Shelves.Aim(at, id, eye, look, front);
                Assert.Equal(place, Shelves.PlaceAt(id, PlaceSpot.Unpack(spot.Pack())), $"{Name(first)} {n}, Platz {place}, {side} von der Seite");
            }
        }
    }

    [Test]
    public static void SmallGoodsShareAPlace()
    {
        int Per(ushort item) => Shelves.PerPlace(ContainerKind.Shelf, item);
        foreach (ushort one in (ushort[])[BlockIds.Vessel, BlockIds.Chest, ItemIds.Bucket, ItemIds.FlintAxe]) Assert.Equal(1, Per(one), $"{Name(one)}: steht für sich");
        foreach (ushort small in (ushort[])[ItemIds.Loaf, ItemIds.Cheese, Metals.Ingot(Metal.Copper), ItemIds.Egg]) Assert.Equal(Shelves.SmallGoods, Per(small), $"{Name(small)}: mehrere auf einem Platz");
        foreach (ushort own in ShelfItems) Assert.True(!Shelves.Fits(ContainerKind.Shelf, own), "Regale stehen nicht im Regal");
    }

    [Test]
    public static void GoodsStandOnTheBoardsAndInsideTheShelf()
    {
        // jeder Gegenstand des Spiels, damit nichts durch die Böden ragt oder unsichtbar bleibt
        foreach (var item in ItemRegistry.All.Where(d => Shelves.Fits(ContainerKind.Shelf, d.Id)))
        {
            int per = Shelves.PerPlace(ContainerKind.Shelf, item.Id);
            foreach (int count in (int[])[1, per])
            {
                var goods = Enumerable.Repeat(ItemStack.Empty, Shelves.ShelfPlaces).ToArray();
                goods[5] = new ItemStack(item.Id, count); // der zweite Platz unten (Mitte bei 6,1)
                var m = new MeshData();
                Models.EmitShelved(m, Shelves.Board, goods, 1, 0);
                Assert.True(m.VertexCount > 0, $"{item.Name}: ist zu sehen");
                float Least(int axis) => Enumerable.Range(0, m.VertexCount).Min(i => m.Positions[i * 3 + axis]) * 16;
                float Most(int axis) => Enumerable.Range(0, m.VertexCount).Max(i => m.Positions[i * 3 + axis]) * 16;
                Assert.True(System.Math.Abs(Least(1) - Shelves.LowBoard) < 0.05f, $"{item.Name}: steht auf dem Boden ({Least(1):0.##})");
                Assert.True(Most(1) < Shelves.HighBoard - 1.1f, $"{item.Name} × {count}: passt unter den oberen Boden ({Most(1):0.##})");
                Assert.True(Least(0) > 4.0f && Most(0) < 8.25f, $"{item.Name} × {count}: bleibt auf seinem Platz ({Least(0):0.##} bis {Most(0):0.##})");
                Assert.True(Least(2) > 0.5f && Most(2) < 8.3f, $"{item.Name} × {count}: steht nicht in der Wand ({Least(2):0.##} bis {Most(2):0.##})");
            }
        }
    }

    [Test]
    public static void LampsOnAShelfAreOut()
    {
        foreach (ushort lamp in (ushort[])[BlockIds.Torch, BlockIds.OilLamp, .. Lamps.Kinds.Select(k => k.First)])
        {
            var m = new MeshData();
            Models.EmitShelved(m, Shelves.Board, [new ItemStack(lamp, 1), default, default, default, default, default], 0.4f, 0.2f);
            Assert.True(m.VertexCount > 0 && m.BlockLight.All(l => l == 0.2f), $"{Name(lamp)}: leuchtet nicht");
            Assert.True(!m.Layers.Any(l => (int)l is BlockRegistry.TileLampFlame or BlockRegistry.TileTorchFlame or BlockRegistry.TileTorchEmber), $"{Name(lamp)}: keine Flamme");
        }
    }

    // ---------------- Setzen ----------------

    [Test]
    public static void HangsOnWallsAndStandsOnTheFloor()
    {
        var w = Ground();
        var at = new BlockPos(3, 100, 3);
        ushort? Put(int look, int face) => Shelves.PlaceShelf(w, at, Shelves.Board, look, face);
        Assert.Equal((ushort)(Shelves.Board + 4 + 1), Put(1, Top), "auf dem Boden: steht, mit dem Rücken vom Spieler weg");
        foreach (var (face, facing, dx, dz) in ((int, int, int, int)[])[(EastSide, 3, -1, 0), (WestSide, 1, 1, 0), (SouthSide, 0, 0, -1), (NorthSide, 2, 0, 1)])
        {
            w.SetBlock(at.Offset(dx, 0, dz), BlockIds.Stone);
            Assert.Equal((ushort)(Shelves.Board + facing), Put(0, face), $"an der Wand {facing}: hängt");
            w.SetBlock(at.Offset(dx, 0, dz), BlockIds.Air);
        }
        // neben einem gleichen: übernimmt Richtung und Art
        w.SetBlock(at.Offset(-1, 0, 0), (ushort)(Shelves.Board + 4 + 2));
        Assert.Equal((ushort)(Shelves.Board + 4 + 2), Put(1, EastSide), "neben einem stehenden");
        w.SetBlock(at.Offset(-1, 0, 0), Shelves.Board);
        Assert.Equal(null, Put(1, EastSide), "neben einem hängenden, aber ohne Wand dahinter");
        w.SetBlock(at.Offset(0, 0, -1), BlockIds.Stone);
        Assert.Equal(Shelves.Board, Put(1, EastSide), "mit Wand");
    }

    [Test]
    public static void GrowsWhereTheLookIsNearest()
    {
        var w = Ground();
        var at = new BlockPos(3, 100, 3);
        w.SetBlock(at, Shelves.Board);
        (BlockPos, int)? Next(double x, double y) => Shelves.Grow(w, at, Shelves.Board, PlaceSpot.Of(new Vec3d(at.X + x, at.Y + y, at.Z + 0.3), at));
        Assert.Equal((at.Offset(-1, 0, 0), WestSide), Next(0.1, 0.5)!.Value, "links");
        Assert.Equal((at.Offset(1, 0, 0), EastSide), Next(0.9, 0.5)!.Value, "rechts");
        Assert.Equal((at.Offset(0, 1, 0), Top), Next(0.5, 0.9)!.Value, "oben");
        foreach (var q in (BlockPos[])[at.Offset(-1, 0, 0), at.Offset(1, 0, 0), at.Offset(0, 1, 0)]) w.SetBlock(q, BlockIds.Stone);
        Assert.Equal(null, Next(0.1, 0.5), "rundum zu");
    }

    // ---------------- Nachricht ----------------

    [Test]
    public static void ClickCarriesItsSpot()
    {
        foreach (var sent in (UseBlockMsg[])[new(new BlockPos(3, -7, 900)), new(new BlockPos(1, 2, 3), true, PlaceSpot.Of(new Vec3d(1.9, 2.2, 3.4), new BlockPos(1, 2, 3)))])
        {
            var bytes = new MemoryStream();
            using (var w = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true)) sent.Write(w);
            bytes.Position = 0;
            using var r = new BinaryReader(bytes);
            Assert.Equal(sent, UseBlockMsg.Read(r), "Meldung");
            Assert.Equal(bytes.Length, bytes.Position, "ganz gelesen");
        }
    }

    // ---------------- Auf dem Server ----------------

    /// <summary>Der Punkt eines Platzes im hängenden Regal an der Ostwand (Rücken nach Osten).</summary>
    private static PlaceSpot Spot(BlockPos p, ushort id, int place)
    {
        double px = 2.3 + 3.8 * (place % 4), py = place < 4 ? 12.5 : 4.5;
        var (x, z) = (px / 16 - 0.5, Shelves.GoodsDepth / 16.0 - 0.5);
        for (int k = 0; k < Modern.FacingOf(id); k++) (x, z) = (-z, x);
        var spot = PlaceSpot.Of(new Vec3d(p.X + 0.5 + x, p.Y + py / 16, p.Z + 0.5 + z), p);
        Assert.Equal(place, Shelves.PlaceAt(id, spot), "Punkt und Platz gehören zusammen");
        return spot;
    }

    [Test]
    public static void GoodsGoOnTheirPlaceAndComeBack()
    {
        using var rig = new Rig();
        var wall = rig.At(3);
        var at = rig.At(2);
        rig.Build((wall, BlockIds.Stone), (wall.Offset(0, 1, 0), BlockIds.Stone));
        rig.Hold(Shelves.Board, 2);
        rig.Place(at, WestSide, (ushort)(Shelves.Board + 1), "das Regal hängt an der Wand");
        ushort id = rig.Block(at);
        ItemStack On(int place) => rig.Server.ContainerSlotsForTest(at)[place];

        rig.Hold(ItemIds.Loaf, 6);
        rig.Client.UseBlock(at, false, Spot(at, id, 5));
        Assert.Eventually(() => On(5) is { Id: ItemIds.Loaf, Count: 1 }, rig.Pump, "ein Brot unten");
        rig.Client.UseBlock(at, true, Spot(at, id, 0));
        Assert.Eventually(() => On(0).Count == Shelves.SmallGoods, rig.Pump, "mit Umschalt so viele, wie passen");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 1, rig.Pump, "eins bleibt in der Hand");
        rig.Client.UseBlock(at, true, Spot(at, id, 0)); // der Stapel ist voll: Das letzte kommt zu dem angefangenen unten
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty && On(0).Count == Shelves.SmallGoods && rig.Server.ContainerSlotsForTest(at).Sum(x => x.Count) == Shelves.SmallGoods + 2, rig.Pump, "voll ist voll");
        Assert.Eventually(() => rig.Client.Displays.TryGetValue(at, out var shown) && shown[0].Count == Shelves.SmallGoods && shown[5].Count == 2, rig.Pump, "alle sehen es");

        // leere Hand nimmt genau diesen Platz
        rig.Server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
        rig.Client.UseBlock(at, false, Spot(at, id, 0));
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.Loaf) == Shelves.SmallGoods && On(0).IsEmpty, rig.Pump, "alles vom Platz genommen");
        Assert.Equal(2, On(5).Count, "das andere bleibt stehen");

        // fällt die Wand, fällt das Regal mit dem Brot
        rig.Server.ClearInventoryForTest("Anna");
        rig.Client.SendMove(new Vec3d(rig.O.X - 3.5, rig.O.Y, rig.O.Z + 0.5), 0, 0);
        rig.Server.SetBlocks((wall, BlockIds.Air));
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air, rig.Pump, "ohne Wand hält es nicht");
        Assert.Eventually(() => rig.Total(ItemIds.Loaf) == 2 && rig.Total(Shelves.Board) == 1, rig.Pump, "Brot und Regal liegen am Boden");
    }

    [Test]
    public static void ToolsSwapOnTheWall()
    {
        using var rig = new Rig();
        var wall = rig.At(3);
        var at = rig.At(2);
        rig.Build((wall, BlockIds.Stone));
        rig.Hold(Shelves.ToolWall, 1);
        rig.Place(at, WestSide, (ushort)(Shelves.ToolWall + 1), "hängt an der Wand");
        // Rücken nach Osten: links von vorn gesehen ist Norden
        PlaceSpot Left(double y) => PlaceSpot.Of(new Vec3d(at.X + 0.85, at.Y + y / 16, at.Z + 2.6 / 16), at);
        ItemStack On(int place) => rig.Server.ContainerSlotsForTest(at)[place];

        rig.Hold(ItemIds.FlintAxe, 1);
        rig.Client.UseBlock(at, false, Left(6));
        Assert.Eventually(() => On(0).Id == ItemIds.FlintAxe && rig.Client.Inventory[0].IsEmpty, rig.Pump, "die Axt hängt");
        rig.Hold(ItemIds.FlintShovel, 1);
        rig.Client.UseBlock(at, false, Left(6));
        Assert.Eventually(() => On(0).Id == ItemIds.FlintShovel && rig.Client.Inventory[0].Id == ItemIds.FlintAxe, rig.Pump, "getauscht");
        rig.Hold(ItemIds.Loaf, 1);
        rig.Client.UseBlock(at, false, Left(6));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("gehört hier nicht hin")), rig.Pump, "Brot hängt man nicht auf");
        rig.Server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
        rig.Client.UseBlock(at, false, Left(6));
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.FlintShovel) == 1 && On(0).IsEmpty, rig.Pump, "abgenommen");
    }

    [Test]
    public static void ShowcaseTakesOnePieceEach()
    {
        using var rig = new Rig();
        var at = rig.At(2);
        rig.Build((at.Offset(0, -1, 0), BlockIds.Stone));
        rig.Hold(Shelves.Showcase, 1);
        rig.Place(at, Top, (ushort)(Shelves.Showcase + 1), "die Vitrine steht");
        rig.Hold(ItemIds.GoldIngot, 6);
        var spot = PlaceSpot.Of(at.Center, at); // immer auf dieselbe Stelle geklickt: Die Stücke verteilen sich
        for (int i = 1; i <= Shelves.ShowPlaces; i++)
        {
            rig.Client.UseBlock(at, true, spot);
            int n = i;
            Assert.Eventually(() => rig.Server.ContainerSlotsForTest(at).Count(s => s is { Id: ItemIds.GoldIngot, Count: 1 }) == n, rig.Pump, $"Stück {n}");
        }
        rig.Client.UseBlock(at, false, spot);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("voll")), rig.Pump, "mehr passt nicht hinein");
    }

    [Test]
    public static void CupboardOpensItsDoorsWhileSomeoneLooks()
    {
        using var rig = new Rig();
        var at = rig.At(2);
        rig.Build((at.Offset(0, -1, 0), BlockIds.Stone));
        rig.Hold(Shelves.Cupboard, 2);
        rig.Place(at, Top, (ushort)(Shelves.Cupboard + 1), "der Schrank steht");
        rig.Place(at.Offset(0, 1, 0), Top, (ushort)(Shelves.Cupboard + 1), "ein zweiter darauf");
        rig.Server.PutInContainerForTest(at, Shelves.CupboardSlots - 1, new ItemStack(ItemIds.Loaf, 3));
        Assert.Eventually(() => !rig.Client.Displays.ContainsKey(at), rig.Pump, "zu sieht man nichts");
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Client.Container is { Kind: ContainerKind.Cupboard } c && c.Slots.Length == Shelves.CupboardSlots && c.Slots[^1].Count == 3, rig.Pump, "das Fenster zeigt alle Fächer");
        Assert.Eventually(() => Modern.IsOn(rig.Block(at)) && rig.Client.Displays.TryGetValue(at, out var shown) && shown[0].Id == ItemIds.Loaf, rig.Pump, "Türen offen, Brot zu sehen");
        Assert.True(!Modern.IsOn(rig.Block(at.Offset(0, 1, 0))), "der obere bleibt zu");
        rig.Client.CloseInventory();
        Assert.Eventually(() => !Modern.IsOn(rig.Block(at)) && !rig.Client.Displays.ContainsKey(at), rig.Pump, "wieder zu");
        Assert.Equal(3, rig.Server.ContainerSlotsForTest(at)[Shelves.CupboardSlots - 1].Count, "das Brot liegt noch da");
    }

    [Test]
    public static void StorageNetAndGrabbersUseTheCupboard()
    {
        using var rig = new Rig();
        // aus dem Schrank über Greifer und Lagerzugang in einen zweiten, der nur Feuerstein nimmt
        var from = rig.At(3);
        var (grabber, port, terminal) = (from.Offset(1, 0, 0), from.Offset(2, 0, 0), from.Offset(3, 0, 0));
        var sorted = port.Offset(0, -1, 0);
        rig.Build((from, Shelves.Cupboard), (sorted, Shelves.Cupboard), (grabber, (ushort)(BlockIds.Grabber + 1)), (port, BlockIds.StoragePort), (terminal, BlockIds.Terminal4),
            (port.Offset(0, 0, -1), BlockIds.StoragePipe), (grabber.Offset(0, 1, 0), PowerNet.Gear(3, 4)), (grabber.Offset(0, 1, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
        rig.Server.SetContainerSettingForTest(sorted, (int)ItemCategory.Single, ItemIds.Flint);
        rig.Server.PutInContainerForTest(from, 0, new ItemStack(ItemIds.Flint, 5));
        int In(BlockPos p) => rig.Server.ContainerSlotsForTest(p).Where(s => s.Id == ItemIds.Flint).Sum(s => s.Count);
        Assert.Eventually(() => In(sorted) == 5 && In(from) == 0, rig.Pump, "alle fünf über Greifer und Netz im zweiten Schrank", 30000);
    }

    // ---------------- Schild ----------------

    [Test]
    public static void SignTextIsShortAndClean()
    {
        Assert.Equal("Schmiede", Signs.Clean("  Schmiede  "), "ohne Rand");
        Assert.Equal("Käse & Brot\n\nfür alle", Signs.Clean("Käse & Brot\r\n\r\nfür \t alle\n\n"), "leere Zeile in der Mitte bleibt, am Ende fällt sie weg");
        Assert.Equal("a\nb\nc\nd", Signs.Clean("a\nb\nc\nd\ne\nf"), "höchstens vier Zeilen");
        Assert.Equal(new string('x', Signs.PerLine), Signs.Clean(new string('x', 5000)), "höchstens sechzehn Zeichen je Zeile");
        Assert.Equal("a b", Signs.Clean("a\u0007b\0"), "keine Steuerzeichen");
        Assert.Equal("ab", Signs.Clean("a\u202Eb\u200B\u0301"), "nichts Unsichtbares, nichts Umgedrehtes");
        Assert.Equal("ab", Signs.Clean("a\uD83Db"), "keine halben Zeichen");
        Assert.Equal("", Signs.Clean(null), "nichts bleibt nichts");
        foreach (string text in (string[])["Ofen\n\nzwei", "Ä ö ß — „ja“", ""]) Assert.Equal(Signs.Clean(text), Signs.Clean(Signs.Clean(text)), "zweimal gesäubert ändert nichts");
    }

    [Test]
    public static void SignLooksAtWhoSetsIt()
    {
        var w = Ground();
        var at = new BlockPos(3, 100, 3);
        for (int k = 0; k < 16; k++)
        {
            double yaw = k * System.Math.PI / 8;
            ushort id = Shelves.PlaceShelf(w, at, Shelves.Sign, 0, Top, yaw)!.Value;
            Assert.True(Signs.OnPost(id), "auf dem Boden: auf dem Pfosten");
            // Vorderseite nach der Drehung und die Richtung zum Spieler (0 = er blickt nach Norden, steht also im Süden)
            double turn = Signs.Yaw(id) * System.Math.PI / 180;
            double facing = System.Math.Sin(turn) * System.Math.Sin(yaw) + System.Math.Cos(turn) * System.Math.Cos(yaw);
            Assert.True(facing > System.Math.Cos(System.Math.PI / 8) - 1e-6, $"Blick {k * 22.5}°: das Schild schaut ihn an ({facing:0.##})");
        }
        // der eingebrannte Rand steht vor beiden Dielen, auf allen vier Seiten
        var board = Models.Block(Shelves.Sign)!;
        float front = board.Where(p => p.Tile == Shelves.Tile(Shelves.TileSign)).Max(p => p.Z1);
        Assert.Equal(4, board.Count(p => p.Tile == Shelves.Tile(Shelves.TileScorch) && p.Z1 > front + 0.05f), "Rand rundum zu sehen");
        w.SetBlock(at.Offset(1, 0, 0), BlockIds.Stone);
        Assert.Equal((ushort)(Shelves.Sign + 1), Shelves.PlaceShelf(w, at, Shelves.Sign, 0, WestSide), "an der angeklickten Wand");
        w.SetBlock(at.Offset(0, -1, 0), BlockIds.Air);
        Assert.Equal(null, Shelves.PlaceShelf(w, at, Shelves.Sign, 0, Top), "ohne Boden kein Pfosten");
        for (int n = 0; n < 4 + Signs.PostWays; n++)
        {
            var id = (ushort)(Shelves.Sign + n);
            Assert.True(BlockRegistry.Get(id) is { Solid: false, Interactable: true } && Blazes.Burnable(id) && Models.Block(id)!.Count > 8, "Form, kein Hindernis, brennt");
            Assert.Equal(Shelves.Sign, BlockDrops.Roll(id, null, new Random(1)).Single().Id, "kommt als Schild zurück");
            foreach (var b in Shelves.Boxes(w, default, id)) Assert.True(b.X0 < b.X1 && b.Y0 < b.Y1 && b.Z0 < b.Z1 && b.X1 <= 16 && b.Y1 <= 16 && b.Z1 <= 16, "Körper");
        }
    }

    [Test]
    public static void SignMessagesTravel()
    {
        foreach (var sent in (IMessage[])[new EditSignMsg(new BlockPos(3, -7, 900), "Ofen\nheiß"), new SignTextMsg(new BlockPos(1, 2, 3), "Käse"), new SignTextMsg(new BlockPos(1, 2, 3), "", true)])
        {
            var bytes = new MemoryStream();
            using (var w = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true)) sent.Write(w);
            bytes.Position = 0;
            using var r = new BinaryReader(bytes);
            Assert.Equal(sent, Protocol.Read(sent.Type, r), "Meldung");
            Assert.Equal(bytes.Length, bytes.Position, "ganz gelesen");
        }
    }

    [Test]
    public static void EveryoneReadsTheSign()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos sign, far;
        try
        {
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                bool asked = false;
                void Pump() => a.Poll(e => asked |= e is ClientEvent.SignChanged { Edit: true });
                var o = MechanicsTests.Area(a, Pump);
                (sign, far) = (o.Offset(2, 0, 0), o.Offset(14, 0, 0));
                server.SetBlocks((sign.Offset(1, 0, 0), BlockIds.Stone), (far, (ushort)(Shelves.Sign + 4)));
                server.SetSlotForTest("Anna", 0, new ItemStack(Shelves.Sign, 2));
                Assert.Eventually(() => a.World.GetBlock(sign.Offset(1, 0, 0)) == BlockIds.Stone && a.World.GetBlock(far) == Shelves.Sign + 4 && a.Inventory[0].Id == Shelves.Sign, Pump, "Wand und Schild");
                a.SelectSlot(0);
                a.SendMove(new Vec3d(o.X + 0.5, o.Y, o.Z + 0.5), 0, 0);
                a.RequestPlace(sign, WestSide);
                Assert.Eventually(() => a.World.GetBlock(sign) == Shelves.Sign + 1 && asked, Pump, "es hängt, und Anna darf schreiben");
                a.EditSign(sign, " Schmiede\u0007 \nvon\tAnna\n\n");
                Assert.Eventually(() => a.SignTexts.GetValueOrDefault(sign) == "Schmiede\nvon Anna", Pump, "gesäubert auf dem Schild");
                a.EditSign(far, "zu weit weg");
                asked = false;
                a.UseBlock(sign);
                Assert.Eventually(() => asked, Pump, "Rechtsklick: noch einmal schreiben");
                Assert.True(!a.SignTexts.ContainsKey(far), "außer Reichweite schreibt niemand");

                using var b = GameClient.Connect("127.0.0.1", server.Port, "Bert", TimeSpan.FromSeconds(10));
                Assert.Eventually(() => b.SignTexts.GetValueOrDefault(sign) == "Schmiede\nvon Anna", () => { Pump(); b.Poll(_ => { }); }, "wer später kommt, liest es auch");
                a.EditSign(sign, "Backstube");
                Assert.Eventually(() => b.SignTexts.GetValueOrDefault(sign) == "Backstube", () => { Pump(); b.Poll(_ => { }); }, "Änderungen sehen alle");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.SignTexts.GetValueOrDefault(sign) == "Backstube" && a.World.GetBlock(sign) == Shelves.Sign + 1, Pump, "nach dem Neustart steht es noch da");
                a.RequestBreak(sign);
                Assert.Eventually(() => a.World.GetBlock(sign) == BlockIds.Air && !a.SignTexts.ContainsKey(sign), Pump, "abgenommen: der Text ist weg");
                server.SetBlocks((sign, (ushort)(Shelves.Sign + 1)));
                Assert.Eventually(() => a.World.GetBlock(sign) == Shelves.Sign + 1, Pump, "ein neues an derselben Stelle");
                Assert.True(!a.SignTexts.ContainsKey(sign), "ist leer");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void GoodsSurviveRestartAndSpoilLikeInAChest()
    {
        var dir = MechanicsTests.TempDir();
        BlockPos shelf, chest;
        try
        {
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var client = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => client.Poll(_ => { });
                shelf = MechanicsTests.Area(client, Pump).Offset(2, 0, 2);
                chest = shelf.Offset(2, 0, 0);
                server.SetBlocks((shelf, (ushort)(Shelves.Board + 4)), (chest, BlockIds.Chest));
                Assert.Eventually(() => client.World.GetBlock(chest) == BlockIds.Chest, Pump, "Regal und Truhe stehen");
                server.PutInContainerForTest(shelf, 3, new ItemStack(ItemIds.RawMeat, 2));
                server.PutInContainerForTest(shelf, 1, new ItemStack(ItemIds.FlintAxe, 1, 7));
                server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.RawMeat, 2));
                server.PassDaysForTest(0.5);
                Assert.Eventually(() => server.ContainerSlotsForTest(shelf)[3].Data > 0 || server.ContainerSlotsForTest(shelf)[3].Id != ItemIds.RawMeat, Pump, "es altert");
                Assert.Eventually(() => server.ContainerSlotsForTest(shelf)[3] == server.ContainerSlotsForTest(chest)[0], Pump, "wie in der Truhe");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var client = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => client.Poll(_ => { });
                Assert.Eventually(() => client.Displays.TryGetValue(shelf, out var shown) && shown[1].Id == ItemIds.FlintAxe, Pump, "nach dem Neustart steht alles wieder da");
                var slots = server.ContainerSlotsForTest(shelf);
                Assert.True(slots[1] is { Id: ItemIds.FlintAxe, Count: 1, Data: 7 } && !slots[3].IsEmpty && slots[0].IsEmpty, "am selben Platz, mit Abnutzung");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
