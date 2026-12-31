using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Umbau Schritt 7, Teil 1: Meißel, gemeißelte Blöcke mit Form im Chunk, Netz aus Würfeln, Meißeln auf dem Server.</summary>
public static class ChiselTests
{
    /// <summary>Kennungen, Materialien, Breiten, Zielen, Formen im Chunk (speichern, ersetzen, kopieren), Meißel als Gegenstand.</summary>
    [Test]
    public static void ChiselRulesAndShapes()
    {
        // Gemeißelte Blöcke gleich nach den Teilen an der Lagerleitung, je Material einer mit dessen Eigenschaften
        Assert.Equal(StorageParts.Last + 1, (int)Chiseled.First, "erste Kennung");
        Assert.Equal(BlockIds.Rice0 - 1, (int)Chiseled.Last, "nach den gemeißelten Blöcken folgen die Feldfrüchte aus Vintage-Treue 8, Teil 3");
        foreach (ushort material in Chiseled.Materials)
        {
            ushort id = Chiseled.Of(material);
            var def = BlockRegistry.Get(id);
            var mat = BlockRegistry.Get(material);
            Assert.True(mat.Render == RenderKind.Opaque || MoreCuts.PassesLight(id), $"{mat.Name} ist ein voller Block");
            Assert.True(Chiseled.Is(id) && Chiseled.MaterialOf(id) == material && Chiseled.Base(id) == material && Chiseled.CanChisel(material)
                && Chiseled.CanChisel(id), $"{mat.Name}: Kennung {id}");
            Assert.True(def.Render == RenderKind.Chiseled && def.Solid && def.Hardness == mat.Hardness && def.Drop == mat.Drop
                && def.Name == mat.Name + " (gemeißelt)" && !BlockRegistry.IsOpaque(id) && !ItemCatalog.Listed.Any(d => d.Id == id), $"{def.Name}");
        }
        foreach (ushort no in new[] { BlockIds.Dirt, BlockIds.Sand, BlockIds.Grass, BlockIds.Chest, BlockIds.Air, BlockIds.LooseCopper })
            Assert.True(!Chiseled.CanChisel(no) && Chiseled.Of(no) == 0, $"{BlockRegistry.Get(no).Name} lässt sich nicht meißeln");

        // Breiten am eigenen Raster: 4 auf (5, 6, 7) nimmt den Würfel 4..7 in allen Achsen, ein zweiter Schlag dort nichts mehr
        var bits = Chiseled.Full();
        Assert.Equal(Chiseled.Cells, Chiseled.Count(bits), "voll");
        Assert.Equal(64, Chiseled.Carve(bits, 5, 6, 7, 4), "4 breit: 64 Würfel");
        Assert.True(!Chiseled.Get(bits, 4, 4, 4) && !Chiseled.Get(bits, 7, 7, 7) && Chiseled.Get(bits, 8, 7, 7) && Chiseled.Get(bits, 3, 4, 4), "am Raster");
        Assert.Equal(0, Chiseled.Carve(bits, 6, 5, 4, 2), "schon weg");
        Assert.Equal(512, Chiseled.Carve(bits, 15, 15, 15, 8), "8 breit: 512 Würfel");
        Assert.Equal(1, Chiseled.Carve(bits, 0, 0, 0, 1), "1 breit");
        Assert.Equal(Chiseled.Cells - 64 - 512 - 1, Chiseled.Count(bits), "Rest");
        Assert.True(Chiseled.IsWidth(8) && !Chiseled.IsWidth(3) && !Chiseled.IsWidth(16), "Breiten 1, 2, 4, 8");

        // Zielen: von oben senkrecht in die Mitte trifft die oberste Schicht; ist die Ecke oben weg, geht der Strahl tiefer
        var down = new Vec3d(0, -1, 0);
        Assert.True(Chiseled.Pick(null, new Vec3d(0.53, 1.5, 0.53), down) == (8, 15, 8), "voller Block: oberste Schicht");
        Assert.True(Chiseled.Pick(bits, new Vec3d(0.8, 1.5, 0.8), down) == (12, 7, 12), "über der weggeschlagenen Ecke: eine Schicht unter ihr");
        Assert.True(Chiseled.Pick(bits, new Vec3d(-0.5, 0.5, 0.5), new Vec3d(1, 0, 0)) == (0, 8, 8), "von Westen");
        Assert.True(Chiseled.Pick(bits, new Vec3d(2, 2, 2), new Vec3d(1, 0, 0)) is null, "vorbei");
        var hole = Chiseled.Full();
        for (int y = 0; y < 16; y += 8) Chiseled.Carve(hole, 8, y, 8, 8); // Säule durch die ganze Höhe
        for (int y = 0; y < 16; y += 8) Chiseled.Carve(hole, 0, y, 8, 8);
        for (int y = 0; y < 16; y += 8) Chiseled.Carve(hole, 8, y, 0, 8);
        for (int y = 0; y < 16; y += 8) Chiseled.Carve(hole, 0, y, 0, 8);
        Assert.Equal(0, Chiseled.Count(hole), "alles weg");
        Assert.True(Chiseled.Pick(hole, new Vec3d(0.5, 1.5, 0.5), down) is null, "durch einen leeren Block hindurch");

        // Form im Chunk: gespeichert und gelesen, kopiert, beim Ersetzen des Blocks entfernt
        var chunk = new Chunk(new ChunkPos(0, 3, 0), BlockIds.Air);
        ushort cut = Chiseled.Of(BlockIds.Granite);
        chunk.Set(5, 6, 7, cut);
        chunk.SetShape(5, 6, 7, bits);
        chunk.Set(1, 1, 1, BlockIds.Stone);
        var back = Chunk.Deserialize(chunk.Pos, chunk.Serialize());
        Assert.True(back.Get(5, 6, 7) == cut && back.ShapeAt(5, 6, 7) is { } kept && kept.SequenceEqual(bits) && back.Get(1, 1, 1) == BlockIds.Stone,
            "Form übersteht Speichern und Laden");
        Assert.True(chunk.Clone().ShapeAt(5, 6, 7) == bits, "Kopie behält die Form");
        var plain = new Chunk(new ChunkPos(0, 3, 0), BlockIds.Air);
        plain.Set(2, 2, 2, BlockIds.Stone);
        Assert.True(Chunk.Deserialize(plain.Pos, plain.Serialize()).Shapes is null, "alte Chunks ohne Formen laden wie bisher");
        back.Set(5, 6, 7, BlockIds.Air);
        Assert.True(back.ShapeAt(5, 6, 7) is null && back.Shapes is null, "abgebaut: Form weg");
        back.Set(5, 6, 7, cut);
        Assert.True(back.ShapeAt(5, 6, 7) is null, "neu gesetzt: voller Block");

        // Meißel: aus einem Barren Kupfer, Bronze oder Eisen am Amboss, Werkzeugart Meißel
        foreach (var m in Chisels.Metals_)
        {
            ushort chisel = Chisels.Of(m);
            var tool = ItemRegistry.Tool(chisel);
            Assert.True(Chisels.Is(chisel) && tool is { Kind: ToolKind.Chisel } && tool.Durability == Chisels.Durability(m)
                && ItemRegistry.Get(chisel).Name == Metals.Name(m) + "meißel", $"{Metals.Name(m)}meißel");
            Assert.True(Forging.For(Metals.Ingot(m)).Any(r => r.Output.Id == chisel && r.Ingots == 1), $"{Metals.Name(m)}meißel aus einem Barren");
        }
        // Seit den Werkzeug-Varianten gibt es auch einen Meißel aus Stahl (neben dem schweren)
        Assert.True(Forging.For(Metals.Ingot(Metal.Steel)).Any(r => r.Output.Id == ItemIds.SteelChisel && r.Ingots == 1)
            && Chisels.Is(ItemIds.SteelChisel), "Stahlmeißel aus einem Barren");
        Assert.True(ItemCatalog.OtherUses(Chisels.Of(Metal.Copper)).Contains("Nebenhand"), "Beschreibung nennt die Nebenhand");
    }

    /// <summary>
    /// Netz: Ein gemeißelter Granit auf Stein, dem oben die Ecke (8 × 8 × 8) fehlt. Es gibt die Stufe auf halber Höhe, keine Unterseite
    /// zum Stein hin, alle Flächen liegen im Block und zeigen nach außen wie bei vollen Blöcken; zusammengefasst sind es wenige Flächen.
    /// </summary>
    [Test]
    public static void ChiseledBlockMesh()
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
        var below = new BlockPos(5, 100, 5);
        var pos = new BlockPos(5, 101, 5);
        map.SetBlock(below, BlockIds.Stone);
        ushort cut = Chiseled.Of(BlockIds.Granite);
        map.SetBlock(pos, cut);
        var bits = Chiseled.Full();
        Chiseled.Carve(bits, 15, 15, 15, 8);
        map.SetShape(pos, bits);
        var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;

        // Flächen des Granits (Kacheln des Materials), Lage im Chunk: x 5..6, y 5..6, z 5..6
        int side = BlockRegistry.Get(BlockIds.Granite).TileSide, top = BlockRegistry.Get(BlockIds.Granite).TileTop;
        var quads = new List<(float Nx, float Ny, float Nz, float X0, float Y0, float Z0, float X1, float Y1, float Z1, float Sign)>();
        for (int i = 0; i < m.Indices.Count; i += 6)
        {
            int b = Enumerable.Range(i, 6).Min(k => m.Indices[k]); // erste Ecke (Teil 3: die Diagonale kann gedreht sein)
            float layer = m.Layers[b];
            float px = m.Positions[b * 3], py = m.Positions[b * 3 + 1], pz = m.Positions[b * 3 + 2];
            if (px < 4.99f || px > 6.01f || py < 4.99f || pz < 4.99f || pz > 6.01f || layer != side && layer != top) continue;
            if (py < 5.01f && m.Normals[b * 3 + 1] == 0 && !Enumerable.Range(0, 4).Any(c => m.Positions[(b + c) * 3 + 1] > 5.01f)) continue;
            float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
            for (int c = 0; c < 4; c++)
            {
                float x = m.Positions[(b + c) * 3], y = m.Positions[(b + c) * 3 + 1], z = m.Positions[(b + c) * 3 + 2];
                x0 = System.Math.Min(x0, x); y0 = System.Math.Min(y0, y); z0 = System.Math.Min(z0, z);
                x1 = System.Math.Max(x1, x); y1 = System.Math.Max(y1, y); z1 = System.Math.Max(z1, z);
            }
            // Umlaufsinn des ersten Dreiecks gegen die Normale (muss bei allen Flächen dasselbe Vorzeichen haben wie bei Quadern)
            int i0 = m.Indices[i], i1 = m.Indices[i + 1], i2 = m.Indices[i + 2];
            var e1 = (m.Positions[i1 * 3] - m.Positions[i0 * 3], m.Positions[i1 * 3 + 1] - m.Positions[i0 * 3 + 1], m.Positions[i1 * 3 + 2] - m.Positions[i0 * 3 + 2]);
            var e2 = (m.Positions[i2 * 3] - m.Positions[i0 * 3], m.Positions[i2 * 3 + 1] - m.Positions[i0 * 3 + 1], m.Positions[i2 * 3 + 2] - m.Positions[i0 * 3 + 2]);
            var cr = (e1.Item2 * e2.Item3 - e1.Item3 * e2.Item2, e1.Item3 * e2.Item1 - e1.Item1 * e2.Item3, e1.Item1 * e2.Item2 - e1.Item2 * e2.Item1);
            float sign = System.MathF.Sign(cr.Item1 * m.Normals[b * 3] + cr.Item2 * m.Normals[b * 3 + 1] + cr.Item3 * m.Normals[b * 3 + 2]);
            quads.Add((m.Normals[b * 3], m.Normals[b * 3 + 1], m.Normals[b * 3 + 2], x0, y0, z0, x1, y1, z1, sign));
        }
        // Teil 3: Eckschatten teilen die Flächen an den Kanten der Kerbe in Streifen (vorher 9–14), immer noch wenige gegen 24 576 Würfelflächen
        Assert.True(quads.Count is >= 9 and <= 40, $"wenige zusammengefasste Flächen ({quads.Count})");
        Assert.True(quads.All(q => q.X0 >= 5 && q.X1 <= 6 && q.Y0 >= 5 && q.Y1 <= 6 && q.Z0 >= 5 && q.Z1 <= 6), "alles im Block");
        Assert.True(quads.Select(q => q.Sign).Distinct().Count() == 1, "alle Flächen mit demselben Umlaufsinn");

        // Gleicher Umlaufsinn wie die Flächen der Quader (Box-Blöcke): eine Truhe daneben
        var chestMesh = new ChunkMap();
        foreach (var c in map.All) chestMesh.PutChunk(new Chunk(c.Pos, BlockIds.Air));
        chestMesh.SetBlock(pos, BlockIds.Chest);
        var cm = ChunkMesher.Build(chestMesh, new ChunkPos(0, 3, 0)).Opaque;
        if (cm.Indices.Count >= 3 && Selfcraft.Core.World.BlockRegistry.Get(BlockIds.Chest).Render is RenderKind.Box)
        {
            int j0 = cm.Indices[0], j1 = cm.Indices[1], j2 = cm.Indices[2];
            var f1 = (cm.Positions[j1 * 3] - cm.Positions[j0 * 3], cm.Positions[j1 * 3 + 1] - cm.Positions[j0 * 3 + 1], cm.Positions[j1 * 3 + 2] - cm.Positions[j0 * 3 + 2]);
            var f2 = (cm.Positions[j2 * 3] - cm.Positions[j0 * 3], cm.Positions[j2 * 3 + 1] - cm.Positions[j0 * 3 + 1], cm.Positions[j2 * 3 + 2] - cm.Positions[j0 * 3 + 2]);
            var cc = (f1.Item2 * f2.Item3 - f1.Item3 * f2.Item2, f1.Item3 * f2.Item1 - f1.Item1 * f2.Item3, f1.Item1 * f2.Item2 - f1.Item2 * f2.Item1);
            float boxSign = System.MathF.Sign(cc.Item1 * cm.Normals[j0 * 3] + cc.Item2 * cm.Normals[j0 * 3 + 1] + cc.Item3 * cm.Normals[j0 * 3 + 2]);
            Assert.True(quads[0].Sign == boxSign, "Umlaufsinn wie bei Quadern");
        }

        // Stufe: Oberseite auf halber Höhe über der weggeschlagenen Ecke, oben ganz über dem Rest; keine Unterseite zum Stein hin
        Assert.True(quads.Any(q => q.Ny == 1 && System.MathF.Abs(q.Y0 - 5.5f) < 1e-4 && q.X0 >= 5.5f - 1e-4 && q.Z0 >= 5.5f - 1e-4), "Stufe auf halber Höhe");
        Assert.True(quads.Any(q => q.Ny == 1 && System.MathF.Abs(q.Y0 - 6f) < 1e-4), "Oberseite");
        Assert.True(!quads.Any(q => q.Ny == -1), "keine Unterseite auf dem Stein");
        Assert.True(quads.Any(q => q.Nx == 1 && System.MathF.Abs(q.X0 - 5.5f) < 1e-4 && q.Y0 >= 5.5f - 1e-4), "Wand der Kerbe zeigt nach +X in die Kerbe");
        Assert.True(quads.Any(q => q.Nz == 1 && System.MathF.Abs(q.Z0 - 5.5f) < 1e-4 && q.Y0 >= 5.5f - 1e-4), "Wand der Kerbe zeigt nach +Z in die Kerbe");
        float area = quads.Where(q => q.Ny == 1).Sum(q => (q.X1 - q.X0) * (q.Z1 - q.Z0));
        Assert.True(System.MathF.Abs(area - 1) < 1e-4, $"Oberseiten zusammen ein Block ({area})");
    }

    /// <summary>
    /// Auf dem Server: ohne Hammer in der Nebenhand nichts, Erde lässt sich nicht meißeln; mit Hammer wird der Stein zum gemeißelten
    /// Stein, ein zweiter Spieler sieht die Form, Meißel und Hammer nutzen sich ab, die Form übersteht den Neustart, der letzte Würfel
    /// nimmt den Block weg, Abbauen nimmt die Form mit.
    /// </summary>
    [Test]
    public static void ChiselingOnServer()
    {
        string dir = TempDir();
        try
        {
            var options = Options(dir);
            BlockPos target, dirt;
            ushort chisel = Chisels.Of(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
            ushort cut = Chiseled.Of(BlockIds.Stone);
            using (var server = new GameServer(options))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                using var b = GameClient.Connect("127.0.0.1", server.Port, "Bert", TimeSpan.FromSeconds(10));
                void Pump() { a.Poll(_ => { }); b.Poll(_ => { }); }
                void Wait() { for (int i = 0; i < 20; i++) { Pump(); Thread.Sleep(10); } }
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && b.World.HasChunk(feet.Chunk), Pump, "Chunk");
                target = feet.Offset(0, 1, 2);
                dirt = feet.Offset(1, 1, 2);
                server.SetBlocks((target, BlockIds.Stone), (dirt, BlockIds.Dirt));
                Assert.Eventually(() => a.World.GetBlock(target) == BlockIds.Stone && a.World.GetBlock(dirt) == BlockIds.Dirt, Pump, "Stein und Erde");

                server.SetSlotForTest("Anna", 0, new ItemStack(chisel, 1));
                server.SetSlotForTest("Anna", 1, new ItemStack(hammer, 1));
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == chisel && a.Inventory[1].Id == hammer, Pump, "Meißel und Hammer");

                // ohne Hammer in der Nebenhand: nichts
                a.Chisel(target, 3, 15, 3, 1);
                Wait();
                Assert.True(a.World.GetBlock(target) == BlockIds.Stone && a.World.ShapeAt(target) is null, "ohne Hammer nichts");

                // Hammer in die Nebenhand (Taste X), Meißel wieder in die Hand
                a.SelectSlot(1);
                Pump();
                a.SwapHands();
                Assert.Eventually(() => a.OffHand.Id == hammer && a.Inventory[1].IsEmpty, Pump, "Hammer in der Nebenhand");
                a.SelectSlot(0);
                Pump();

                // Erde: nicht meißelbar
                a.Chisel(dirt, 3, 15, 3, 1);
                Wait();
                Assert.True(a.World.GetBlock(dirt) == BlockIds.Dirt, "Erde bleibt");

                // erster Schlag: gemeißelter Stein mit einem Würfel weniger, auch beim zweiten Spieler
                a.Chisel(target, 3, 15, 3, 1);
                Assert.Eventually(() => a.World.GetBlock(target) == cut && a.World.ShapeAt(target) is { } s && Chiseled.Count(s) == Chiseled.Cells - 1
                    && !Chiseled.Get(s, 3, 15, 3), Pump, "erster Würfel heraus");
                Assert.Eventually(() => b.World.GetBlock(target) == cut && b.World.ShapeAt(target) is { } s && Chiseled.Count(s) == Chiseled.Cells - 1,
                    Pump, "der zweite Spieler sieht die Form");

                // 8 breit: die obere Ecke über (8..15, 8..15, 8..15)
                a.Chisel(target, 12, 9, 10, 8);
                Assert.Eventually(() => a.World.ShapeAt(target) is { } s && Chiseled.Count(s) == Chiseled.Cells - 1 - 512, Pump, "Ecke heraus");
                Assert.Eventually(() => a.Inventory[0].Data == 2 && a.OffHand.Data == 0, Pump, "Meißel zwei Schläge, Hammer noch nicht");
                a.Chisel(target, 0, 0, 0, 1);
                Assert.Eventually(() => a.Inventory[0].Data == 3 && a.OffHand.Data == 1, Pump, "dritter Schlag nutzt den Hammer ab");
                // derselbe Würfel ein zweites Mal: nichts fällt, nichts nutzt sich ab
                a.Chisel(target, 0, 0, 0, 1);
                Wait();
                Assert.True(a.Inventory[0].Data == 3, "leerer Schlag kostet nichts");
            }

            // Neustart: die Form ist noch da
            using (var server = new GameServer(options))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.GetBlock(target) == cut && a.World.ShapeAt(target) is { } s && Chiseled.Count(s) == Chiseled.Cells - 2 - 512
                    && !Chiseled.Get(s, 15, 15, 15) && !Chiseled.Get(s, 0, 0, 0) && Chiseled.Get(s, 7, 7, 7), Pump, "Form nach dem Neustart");
                Assert.Eventually(() => a.OffHand.Id == hammer && a.Inventory.SelectedStack.Id == chisel, Pump, "Meißel und Hammer nach dem Neustart");

                // alle Achtel weg: der Block ist weg
                for (int y = 0; y < 16; y += 8)
                for (int z = 0; z < 16; z += 8)
                for (int x = 0; x < 16; x += 8)
                    a.Chisel(target, x, y, z, 8);
                Assert.Eventually(() => a.World.GetBlock(target) == BlockIds.Air && a.World.ShapeAt(target) is null, Pump, "letzter Würfel: Block weg");

                // abbauen nimmt die Form mit
                server.SetBlocks((target, BlockIds.Stone));
                Assert.Eventually(() => a.World.GetBlock(target) == BlockIds.Stone, Pump, "neuer Stein");
                a.Chisel(target, 4, 4, 4, 4);
                Assert.Eventually(() => a.World.ShapeAt(target) is { } s && Chiseled.Count(s) == Chiseled.Cells - 64, Pump, "wieder gemeißelt");
                Grip.Pickaxe(server, a, Pump);
                a.RequestBreak(target);
                Assert.Eventually(() => a.World.GetBlock(target) == BlockIds.Air && a.World.ShapeAt(target) is null, Pump, "abgebaut ohne Form");
            }
        }
        finally { Cleanup(dir); }
    }

    /// <summary>
    /// Teil 2: Gehen und Zielen nach der Form. Kopffreiheit auf den Würfel genau, im Gehen auf eine halbe Stufe steigen (nicht auf eine
    /// höhere, nicht auf einen vollen Block), Wesen stehen auf der Stufe, der Blickstrahl trifft die Stufe auf halber Höhe mit der
    /// Oberseite als Seite und geht durch ein Loch bis zum Boden.
    /// </summary>
    [Test]
    public static void WalkAndAimByShape()
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
        for (int x = -8; x < 24; x++)
        for (int z = -8; z < 24; z++)
        for (int y = 96; y <= 100; y++)
            map.SetBlock(new BlockPos(x, y, z), BlockIds.Stone);
        ushort cut = Chiseled.Of(BlockIds.Stone);
        void Put(BlockPos p, Func<int, int, int, bool> keep)
        {
            var bits = new byte[Chiseled.Bytes];
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                if (keep(x, y, z)) bits[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
            map.SetBlock(p, cut);
            map.SetShape(p, bits);
        }

        // Kopffreiheit: der Körper reicht 1,8 hoch, also 12,8 Würfel in den Block über dem Kopf
        var head = new BlockPos(5, 102, 5);
        var feet = new Vec3d(5.5, 101, 5.5);
        Put(head, (_, y, _) => y >= 13);
        Assert.True(!PlayerBody.Collides(map, feet), "13 Schichten weg: der Kopf passt darunter");
        Put(head, (_, y, _) => y >= 12);
        Assert.True(PlayerBody.Collides(map, feet), "nur 12 Schichten weg: stößt an");
        map.SetBlock(head, BlockIds.Air);
        Assert.True(map.ShapeAt(head) is null, "Form mit dem Block weg");

        // Gehen nach Osten (+X): auf eine halbe Stufe steigt man, auf neun Würfel nicht, an einem vollen Block bleibt man stehen
        var halfStep = new BlockPos(6, 101, 5);
        Put(halfStep, (_, y, _) => y < 8);
        Put(new BlockPos(6, 101, 8), (_, y, _) => y < 9);
        map.SetBlock(new BlockPos(9, 101, 5), BlockIds.Stone);
        map.SetBlock(new BlockPos(9, 102, 5), BlockIds.Stone);
        PlayerBody Walk(Vec3d start, double seconds, Func<PlayerBody, bool>? until = null)
        {
            var body = new PlayerBody { Position = start, Yaw = -System.Math.PI / 2 };
            for (int i = 0; i < 5; i++) body.Step(map, new MoveInput(0, 0, false, false, false), 1.0 / 60);
            for (int i = 0; i < seconds * 60 && (until is null || !until(body)); i++)
                body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            return body;
        }
        var walker = Walk(new Vec3d(5.5, 101, 5.5), 2, b => b.Position.X > 6.5);
        Assert.True(walker.Position.X > 6.5 && System.Math.Abs(walker.Position.Y - 101.5) < 0.01, $"auf die halbe Stufe gestiegen ({walker.Position})");
        walker = Walk(new Vec3d(5.5, 101, 5.5), 3);
        Assert.True(walker.Position.X < 8.71 && walker.Position.X > 8.6 && System.Math.Abs(walker.Position.Y - 101) < 0.01,
            $"hinunter und vor dem vollen Block stehen geblieben ({walker.Position})");
        var blocked = Walk(new Vec3d(5.5, 101, 8.5), 2);
        Assert.True(blocked.Position.X < 5.71 && System.Math.Abs(blocked.Position.Y - 101) < 0.01, $"neun Würfel sind zu hoch ({blocked.Position})");

        // Wesen (Huhn): steht auf der Stufe, nicht in ihr
        var chick = new Selfcraft.Core.Entities.EntityBody(0.2, 0.4);
        Assert.True(chick.Collides(map, new Vec3d(6.5, 101.45, 5.5)) && !chick.Collides(map, new Vec3d(6.5, 101.5, 5.5)), "Wesen auf der Stufe");

        // Blickstrahl von oben: trifft die Stufe auf halber Höhe, Seite oben, gesetzt wird darüber
        var ray = VoxelRaycast.Cast(map, new Vec3d(6.5, 103, 5.5), new Vec3d(0, -1, 0), 6, VoxelRaycast.IsSelectable);
        Assert.True(ray is { } r && r.Block == halfStep && r.NormalY == 1 && System.Math.Abs(r.Distance - 1.5) < 1e-6 && r.PlacePos == halfStep.Offset(0, 1, 0),
            $"Stufe auf halber Höhe ({ray})");
        // von der Seite über die Stufe hinweg: trifft dahinter die Wand
        var over = VoxelRaycast.Cast(map, new Vec3d(5.5, 101.75, 5.5), new Vec3d(1, 0, 0), 6, VoxelRaycast.IsSelectable);
        Assert.True(over is { } o && o.Block == new BlockPos(9, 101, 5) && o.NormalX == -1, $"über die Stufe hinweg ({over})");
        // in die Stufe von der Seite: Westseite getroffen
        var side = VoxelRaycast.Cast(map, new Vec3d(5.5, 101.25, 5.5), new Vec3d(1, 0, 0), 6, VoxelRaycast.IsSelectable);
        Assert.True(side is { } sd && sd.Block == halfStep && sd.NormalX == -1 && System.Math.Abs(sd.Distance - 0.5) < 1e-6, $"Stufe von der Seite ({side})");

        // Loch mitten durch einen Block: der Strahl geht hindurch bis zum Boden, am Rand trifft er den Block
        var ring = new BlockPos(7, 101, 10);
        Put(ring, (x, _, z) => x < 4 || x >= 12 || z < 4 || z >= 12);
        var through = VoxelRaycast.Cast(map, new Vec3d(7.5, 103, 10.5), new Vec3d(0, -1, 0), 6, VoxelRaycast.IsSelectable);
        Assert.True(through is { } th && th.Block == new BlockPos(7, 100, 10) && System.Math.Abs(th.Distance - 2) < 1e-6, $"durch das Loch auf den Boden ({through})");
        var rim = VoxelRaycast.Cast(map, new Vec3d(7.1, 103, 10.1), new Vec3d(0, -1, 0), 6, VoxelRaycast.IsSelectable);
        Assert.True(rim is { } rm && rm.Block == ring && rm.NormalY == 1 && System.Math.Abs(rm.Distance - 1) < 1e-6, $"am Rand der Block ({rim})");
        // Rahmen um die stehenden Würfel
        Assert.True(Chiseled.Bounds(map.ShapeAt(halfStep)!) == (0, 0, 0, 16, 8, 16) && Chiseled.Bounds(new byte[Chiseled.Bytes]) == (0, 0, 0, 16, 16, 16),
            "Grenzen der Stufe, leer: ganzer Block");
    }

    /// <summary>
    /// Teil 3: Licht nach der Form. Offene Seiten je Form; durch ein Fenster im Dach und eines in der Wand fällt Licht in einen geschlossenen
    /// Raum, durch eine Rille oben, eine halbe Platte und einen gemeißelten, aber dichten Block nicht. Im Netz ist der Boden einer
    /// 1-Würfel-Rille dunkler als die Oberseite (Eckschatten auf Würfelgröße).
    /// </summary>
    [Test]
    public static void LightAndShadowByShape()
    {
        static byte[] Shape(Func<int, int, int, bool> keep)
        {
            var bits = new byte[Chiseled.Bytes];
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                if (keep(x, y, z)) bits[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
            return bits;
        }
        const int Up = Chiseled.FaceUp, Down = Chiseled.FaceDown, Px = Chiseled.FacePosX, Nx = Chiseled.FaceNegX, Pz = Chiseled.FacePosZ, Nz = Chiseled.FaceNegZ;
        var shaft = Shape((x, _, z) => !(x is >= 6 and < 10 && z is >= 6 and < 10));        // senkrechtes Fenster
        var window = Shape((_, y, z) => !(y is >= 6 and < 10 && z is >= 6 and < 10));       // Fenster längs X
        var pit = Shape((x, y, z) => !(y >= 14 && x is >= 2 and < 14 && z is >= 7 and < 9)); // Rille oben, nicht bis zum Rand
        var groove = Shape((_, y, z) => !(y == 15 && z is >= 7 and < 9));                    // Rille oben quer durch
        var lowerHalf = Shape((_, y, _) => y < 8);
        var upperHalf = Shape((_, y, _) => y >= 8);
        var twoPits = Shape((x, y, z) => !(x is >= 6 and < 10 && z is >= 6 and < 10 && (y == 15 || y == 0)));
        Assert.True(Chiseled.OpenFaces(Chiseled.Full()) == 0 && Chiseled.OpenFaces(pit) == 0 && Chiseled.OpenFaces(twoPits) == 0, "dicht");
        Assert.True(Chiseled.OpenFaces(shaft) == (Up | Down) && Chiseled.OpenFaces(window) == (Px | Nx), "Fenster offen an zwei Seiten");
        Assert.True(Chiseled.OpenFaces(groove) == (Up | Px | Nx), $"Rille quer durch ({Chiseled.OpenFaces(groove)})");
        Assert.True(Chiseled.OpenFaces(lowerHalf) == (Up | Px | Nx | Pz | Nz) && Chiseled.OpenFaces(upperHalf) == (Down | Px | Nx | Pz | Nz), "halbe Platten");

        // geschlossener Raum aus Stein, innen 3 × 3 × 3 (x, z 4..6, y 101..103), Dachmitte (5, 104, 5), Wand (3, 102, 5)
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
        for (int x = 3; x <= 7; x++)
        for (int y = 100; y <= 104; y++)
        for (int z = 3; z <= 7; z++)
            map.SetBlock(new BlockPos(x, y, z), x is > 3 and < 7 && y is > 100 and < 104 && z is > 3 and < 7 ? BlockIds.Air : BlockIds.Stone);
        var roof = new BlockPos(5, 104, 5);
        var wall = new BlockPos(3, 102, 5);
        int SkyIn(BlockPos p) => LightRegion.At(map, p.X, p.Y, p.Z).Sky;
        Assert.True(SkyIn(new BlockPos(5, 103, 5)) == 0, "zu: dunkel");
        foreach (var (shape, name) in new[] { (Chiseled.Full(), "dicht gemeißelt"), (pit, "Rille oben"), (groove, "Rille quer"), (lowerHalf, "untere Hälfte"), (upperHalf, "obere Hälfte") })
        {
            map.SetBlock(roof, Chiseled.Of(BlockIds.Stone));
            map.SetShape(roof, shape);
            Assert.True(SkyIn(new BlockPos(5, 103, 5)) == 0, $"{name} im Dach: dunkel ({SkyIn(new BlockPos(5, 103, 5))})");
        }
        map.SetShape(roof, shaft);
        Assert.True(SkyIn(new BlockPos(5, 105, 5)) == 15 && SkyIn(roof) == 13 && SkyIn(new BlockPos(5, 103, 5)) == 12 && SkyIn(new BlockPos(5, 101, 5)) == 10,
            $"Fenster im Dach: {SkyIn(roof)} / {SkyIn(new BlockPos(5, 103, 5))} / {SkyIn(new BlockPos(5, 101, 5))}");
        map.SetBlock(roof, BlockIds.Stone);
        Assert.True(map.ShapeAt(roof) is null && SkyIn(new BlockPos(5, 103, 5)) == 0, "Dach wieder zu");
        map.SetBlock(wall, Chiseled.Of(BlockIds.Stone));
        map.SetShape(wall, window);
        Assert.True(SkyIn(new BlockPos(2, 102, 5)) == 15 && SkyIn(new BlockPos(4, 102, 5)) == 12, $"Fenster in der Wand ({SkyIn(new BlockPos(4, 102, 5))})");
        // Blocklicht (Fackel draußen) geht ebenso hindurch, nicht aber durch die dichte Rille
        map.SetShape(wall, pit);
        Assert.True(SkyIn(new BlockPos(4, 102, 5)) == 0, "Rille in der Wand: dunkel");

        // Netz: Rille 1 Würfel breit und tief quer über einen Steinblock; ihr Boden ist dunkler als die Oberseite
        var block = new BlockPos(5, 110, 5);
        map.SetBlock(block, Chiseled.Of(BlockIds.Stone));
        map.SetShape(block, Shape((x, y, _) => !(y == 15 && x == 7)));
        var m = ChunkMesher.Build(map, block.Chunk).Opaque;
        float lx = block.X & WorldConstants.ChunkMask, ly = block.Y & WorldConstants.ChunkMask, lz = block.Z & WorldConstants.ChunkMask;
        var top = new List<float>();
        var floor = new List<float>();
        for (int v = 0; v < m.VertexCount; v++)
        {
            float px = m.Positions[v * 3] - lx, py = m.Positions[v * 3 + 1] - ly, pz = m.Positions[v * 3 + 2] - lz;
            if (m.Normals[v * 3 + 1] != 1 || px < -0.001f || px > 1.001f || pz < -0.001f || pz > 1.001f) continue;
            if (System.Math.Abs(py - 1) < 1e-4) top.Add(m.Shades[v]);
            if (System.Math.Abs(py - 15 / 16f) < 1e-4 && px > 7 / 16f - 1e-4 && px < 8 / 16f + 1e-4) floor.Add(m.Shades[v]);
        }
        float bright = top.Max();
        Assert.True(top.Count >= 8 && floor.Count >= 4, $"Flächen gefunden ({top.Count} oben, {floor.Count} in der Rille)");
        // Eckschatten-Stufen des Meshers (Grafik, Teil 14: 0,58 und 0,8, vorher 0,65 und 0,82)
        Assert.True(System.Math.Abs(floor.Min() - bright * 0.58f) < 1e-4 && floor.Max() <= bright * 0.8f + 1e-4,
            $"Rillenboden dunkler ({floor.Min() / bright:0.00}–{floor.Max() / bright:0.00} der Oberseite)");
        Assert.True(top.Count(s => System.Math.Abs(s - bright) < 1e-4) >= 4, "Oberseite fern der Rille hell");
    }

    private static byte[] ShapeOf(Func<int, int, int, bool> keep)
    {
        var bits = new byte[Chiseled.Bytes];
        for (int y = 0; y < 16; y++)
        for (int z = 0; z < 16; z++)
        for (int x = 0; x < 16; x++)
            if (keep(x, y, z)) bits[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
        return bits;
    }

    /// <summary>
    /// Teil 4 ohne Server: Abbauen gibt, was der volle Block gäbe (Stein nur mit Spitzhacke, Lehmziegel im Mittel 85 %); Unterlage nur mit ganzer
    /// oberster Schicht; Wasser-Seiten (auch ein Becken nur oben); Wasser im Block übersteht Speichern und Laden, fremdes wird verworfen;
    /// im Netz liegt die Wasserfläche eines Trogs auf der Höhe der Stufe und nur über dem offenen Teil.
    /// </summary>
    [Test]
    public static void WaterBreakAndSupportRules()
    {
        var rng = new Random(1);
        var pick = ItemRegistry.Tool(Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
        Assert.True(BlockDrops.Roll(Chiseled.Of(BlockIds.Stone), null, rng).Count == 0, "gemeißelter Stein mit der Hand: nichts");
        var stoneDrop = BlockDrops.Roll(Chiseled.Of(BlockIds.Stone), pick, rng);
        Assert.True(stoneDrop.Count == 1 && stoneDrop[0].Id == ItemIds.StoneChunk, "gemeißelter Stein zerfällt in Brocken");
        var plank = BlockDrops.Roll(Chiseled.Of(BlockIds.Planks), null, rng);
        Assert.True(plank.Count == 1 && plank[0].Id == BlockIds.Planks, "gemeißelte Bretter geben Bretter");
        int bricks = 0;
        for (int i = 0; i < 2000; i++) bricks += BlockDrops.Roll(Chiseled.Of(BlockIds.MudBrick), null, rng).Sum(d => d.Count);
        Assert.True(bricks is > 1600 and < 1800, $"Lehmziegel bröckeln wie der volle ({bricks} von 2000)");

        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
        var block = new BlockPos(5, 101, 5);
        map.SetBlock(block.Offset(0, -1, 0), BlockIds.Stone);
        map.SetBlock(block, Chiseled.Of(BlockIds.Stone));
        map.SetShape(block, ShapeOf((x, y, z) => y < 15 || x != 3));
        Assert.True(!Chiseled.Supports(map, block), "Rille oben: trägt nicht");
        map.SetShape(block, ShapeOf((x, y, z) => y >= 8 || x < 8));
        Assert.True(Chiseled.Supports(map, block) && Chiseled.Supports(map, block.Offset(0, -1, 0)) && !Chiseled.Supports(map, block.Offset(0, 1, 0)),
            "oben ganz: trägt; voller Stein trägt, Luft nicht");

        const int Up = Chiseled.FaceUp, Px = Chiseled.FacePosX, Nx = Chiseled.FaceNegX, Pz = Chiseled.FacePosZ, Nz = Chiseled.FaceNegZ;
        var basin = ShapeOf((x, y, z) => !(y >= 8 && x is >= 2 and < 14 && z is >= 2 and < 14));
        var trough = ShapeOf((_, y, _) => y < 8);
        Assert.True(Chiseled.WetFaces(basin) == Up && Chiseled.OpenFaces(basin) == 0, "Becken: Wasser nur von oben, kein Licht");
        Assert.True(Chiseled.WetFaces(trough) == (Up | Px | Nx | Pz | Nz) && Chiseled.WetFaces(Chiseled.Full()) == 0, "Trog und dichter Block");

        // Speichern und Laden mit Wasser
        map.SetShape(block, trough);
        Assert.True(map.SetShapeWater(block, 1) && map.ShapeWaterAt(block) == 1, "Wasser gesetzt");
        var chunk = map.GetChunk(block.Chunk)!;
        var loaded = Chunk.Deserialize(chunk.Pos, chunk.Serialize());
        int m = WorldConstants.ChunkMask;
        Assert.True(loaded.WaterAt(block.X & m, block.Y & m, block.Z & m) == 1 && loaded.ShapeAt(block.X & m, block.Y & m, block.Z & m) is not null,
            "Wasser im Block übersteht Speichern");

        // Netz: Wasserfläche des Trogs auf der Höhe der Stufe 1, nur über dem offenen Teil (ganzer Block, weil die ganze obere Hälfte offen ist)
        var liquid = ChunkMesher.Build(map, block.Chunk).Liquid;
        float lx = block.X & m, ly = block.Y & m, lz = block.Z & m;
        float surface = BlockRegistry.LiquidHeight(BlockRegistry.WaterOfLevel(1));
        float area = 0;
        bool sides = false;
        for (int i = 0; i < liquid.Indices.Count; i += 6)
        {
            int b = Enumerable.Range(i, 6).Min(k => liquid.Indices[k]);
            var xs = Enumerable.Range(0, 4).Select(c => liquid.Positions[(b + c) * 3] - lx).ToArray();
            var ys = Enumerable.Range(0, 4).Select(c => liquid.Positions[(b + c) * 3 + 1] - ly).ToArray();
            var zs = Enumerable.Range(0, 4).Select(c => liquid.Positions[(b + c) * 3 + 2] - lz).ToArray();
            if (xs.Min() < -0.001f || xs.Max() > 1.001f || zs.Min() < -0.001f || zs.Max() > 1.001f || ys.Min() < -0.001f || ys.Max() > 1.001f) continue;
            if (liquid.Normals[b * 3 + 1] == 1)
            {
                Assert.True(ys.All(y => System.Math.Abs(y - surface) < 1e-4), $"Wasserspiegel auf {surface} ({ys.Max()})");
                area += (xs.Max() - xs.Min()) * (zs.Max() - zs.Min());
            }
            else if (liquid.Normals[b * 3 + 1] == 0)
            {
                sides = true;
                Assert.True(ys.Min() >= 0.5f - 1e-4 && ys.Max() <= surface + 1e-4, $"Seiten nur zwischen Trogboden und Spiegel ({ys.Min()}–{ys.Max()})");
            }
        }
        Assert.True(System.Math.Abs(area - 1) < 1e-4 && sides, $"Wasserfläche über dem ganzen Trog ({area}), Seiten zur Luft hin");
        map.SetShape(block, basin);
        var basinMesh = ChunkMesher.Build(map, block.Chunk).Liquid;
        float basinArea = 0;
        for (int i = 0; i < basinMesh.Indices.Count; i += 6)
        {
            int b = Enumerable.Range(i, 6).Min(k => basinMesh.Indices[k]);
            if (basinMesh.Normals[b * 3 + 1] != 1) continue;
            var xs = Enumerable.Range(0, 4).Select(c => basinMesh.Positions[(b + c) * 3]).ToArray();
            var zs = Enumerable.Range(0, 4).Select(c => basinMesh.Positions[(b + c) * 3 + 2]).ToArray();
            basinArea += (xs.Max() - xs.Min()) * (zs.Max() - zs.Min());
        }
        Assert.True(System.Math.Abs(basinArea - 0.5625f) < 1e-4, $"Becken: Wasser nur im Becken (12 × 12 Würfel, {basinArea})");
        map.SetBlock(block, BlockIds.Stone);
        Assert.True(map.ShapeWaterAt(block) == -1 && map.ShapeAt(block) is null, "Block ersetzt: Form und Wasser weg");
    }

    /// <summary>
    /// Teil 4 auf dem Server: Wasser läuft von einer Quelle in einen Trog und hinter ihm weiter, ein Block mit einer Kerbe nur oben bleibt trocken,
    /// bis er zum Trog umgeformt wird; in ein Becken fällt Wasser von oben; abgebaut füllt sich die Stelle mit gewöhnlichem Wasser. Eine Fackel
    /// fällt, sobald die oberste Schicht unter ihr nicht mehr ganz steht.
    /// </summary>
    [Test]
    public static void WaterInChiseledOnServer()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var o = feet.Offset(3, 0, 3);
            BlockPos P(int x, int y, int z) => o.Offset(x, y, z);

            // Becken aus Stein: Boden y −1, Wände ringsum drei hoch; Reihen z 1 (Trog), z 3 (Kerbe nur oben), z 5 (Becken unter einer Quelle)
            var build = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= 5; x++)
            for (int z = -1; z <= 7; z++)
            for (int y = -1; y <= 3; y++)
            {
                bool inner = y >= 0 && x is >= 1 and <= 3 && z is 1 or 3 or 5;
                build.Add((P(x, y, z), y == 3 || inner && y < 3 ? BlockIds.Air : BlockIds.Stone));
            }
            server.SetBlocks([.. build]);
            Assert.Eventually(() => a.World.GetBlock(P(2, 0, 1)) == BlockIds.Air && a.World.GetBlock(P(0, 0, 1)) == BlockIds.Stone, Pump, "Becken gebaut");
            // Decke über Reihe 1 und 3 (sonst nichts von oben), Reihe 5 nur bis auf die Quelle zu
            var lids = new List<(BlockPos, ushort)>();
            for (int x = 1; x <= 3; x++) { lids.Add((P(x, 1, 1), BlockIds.Stone)); lids.Add((P(x, 1, 3), BlockIds.Stone)); }
            lids.Add((P(1, 1, 5), BlockIds.Stone)); lids.Add((P(3, 1, 5), BlockIds.Stone));
            server.SetBlocks([.. lids]);

            var trough = ShapeOf((_, y, _) => y < 8);
            var pit = ShapeOf((x, y, z) => !(y >= 8 && x is >= 2 and < 14 && z is >= 2 and < 14));
            server.SetChiseledForTest(P(2, 0, 1), BlockIds.Stone, trough);
            server.SetChiseledForTest(P(2, 0, 3), BlockIds.Stone, pit);
            server.SetChiseledForTest(P(2, 0, 5), BlockIds.Stone, pit);
            Assert.Eventually(() => a.World.ShapeAt(P(2, 0, 1)) is not null && a.World.ShapeAt(P(2, 0, 3)) is not null && a.World.ShapeAt(P(2, 0, 5)) is not null,
                Pump, "Trog und Kerben");
            server.SetBlocks((P(1, 0, 1), BlockIds.Water), (P(1, 0, 3), BlockIds.Water), (P(2, 1, 5), BlockIds.Water));

            Assert.Eventually(() => a.World.ShapeWaterAt(P(2, 0, 1)) == 1 && BlockRegistry.FlowLevel(a.World.GetBlock(P(3, 0, 1))) == 2, Pump,
                "Wasser in den Trog und dahinter weiter");
            Assert.Eventually(() => a.World.ShapeWaterAt(P(2, 0, 5)) == 1, Pump, "Becken füllt sich von oben");
            for (int i = 0; i < 40; i++) { Pump(); Thread.Sleep(25); }
            Assert.True(a.World.ShapeWaterAt(P(2, 0, 3)) == -1 && a.World.GetBlock(P(3, 0, 3)) == BlockIds.Air, "Kerbe nur oben: trocken");

            // zum Trog umgeformt: jetzt läuft das Wasser hinein
            server.SetChiseledForTest(P(2, 0, 3), BlockIds.Stone, trough);
            Assert.Eventually(() => a.World.ShapeWaterAt(P(2, 0, 3)) == 1 && BlockRegistry.FlowLevel(a.World.GetBlock(P(3, 0, 3))) == 2, Pump, "umgeformt: nass");

            // abgebaut: gewöhnliches fließendes Wasser an der Stelle
            server.SetBlocks((P(2, 0, 1), BlockIds.Air));
            Assert.Eventually(() => BlockRegistry.FlowLevel(a.World.GetBlock(P(2, 0, 1))) == 1 && a.World.ShapeWaterAt(P(2, 0, 1)) == -1, Pump,
                "abgebaut: Wasser fließt hinein");

            // Fackel auf einem gemeißelten Block mit ganzer Oberseite; eine Kerbe oben, und sie fällt
            var stand = feet.Offset(-2, 1, -2); // in Reichweite des Meißels
            server.SetChiseledForTest(stand, BlockIds.Stone, ShapeOf((_, y, _) => y >= 8));
            server.SetBlocks((stand.Offset(0, 1, 0), BlockIds.Torch));
            Assert.Eventually(() => a.World.GetBlock(stand.Offset(0, 1, 0)) == BlockIds.Torch, Pump, "Fackel steht");
            ushort chisel = Chisels.Of(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
            server.SetSlotForTest("Anna", 0, new ItemStack(chisel, 1));
            server.SetSlotForTest("Anna", 1, new ItemStack(hammer, 1));
            Assert.Eventually(() => a.Inventory[0].Id == chisel && a.Inventory[1].Id == hammer, Pump, "Meißel und Hammer");
            a.SelectSlot(1);
            Pump();
            a.SwapHands();
            Assert.Eventually(() => a.OffHand.Id == hammer, Pump, "Hammer in der Nebenhand");
            a.SelectSlot(0);
            Pump();
            a.Chisel(stand, 7, 15, 7, 1);
            Assert.Eventually(() => a.World.GetBlock(stand.Offset(0, 1, 0)) == BlockIds.Air && a.World.ShapeAt(stand) is { } s && !Chiseled.TopFull(s), Pump,
                "Kerbe oben: Fackel fällt");
        }
        finally { Cleanup(dir); }
    }

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }

    private static ServerOptions Options(string dir) => new()
    {
        WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
        ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
    };
}
