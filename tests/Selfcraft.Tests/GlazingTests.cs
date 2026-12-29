using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Moderne, Gruppe „Glas und Gold“: Glas gießen, Fenster setzen und öffnen, Licht, Räume, Durchsicht, Quarzgänge mit Gold.</summary>
public static class GlazingTests
{
    // angeklickte Seiten des Nachbarn (PowerNet.Dirs)
    private const int EastSide = 0, WestSide = 1, Top = 2, Under = 3, SouthSide = 4;

    private static readonly ushort[] Glazed = [.. Enumerable.Range(Glazing.Block, 40).Select(i => (ushort)i).Where(Glazing.IsGlazed)];

    /// <summary>Welt über neun Säulen: Stein bis Höhe 99, darüber Luft.</summary>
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

    private static ushort Placed(ChunkMap w, int x, int y, int z, ushort item, int look, int face, Vec3d? eye = null) =>
        Glazing.Place(w, new BlockPos(x, y, z), item, look, face, eye ?? new Vec3d(x + 0.5, y, z + 3.5));

    private static void Near(double want, double got, double slack, string what) => Assert.True(System.Math.Abs(want - got) <= slack, $"{what}: erwartet {want:0.###}, ist {got:0.###}");

    // ---------------- Kennungen, Räume, Licht ----------------

    [Test]
    public static void KindsAndStates()
    {
        Assert.Equal(1 + 2 + 2 + 8 + 2 + 4, Glazed.Length, "Glasblock, Scheibe, Sprossenfenster, Flügelfenster, Dach, Schräge");
        foreach (ushort id in Glazed)
        {
            var d = BlockRegistry.Get(id);
            Assert.True(!d.Opaque && d.Solid && !d.NeedsTool, $"{d.Name}: durchsichtig, fest, mit der Hand abzubauen");
            Assert.Equal(!Glazing.IsOpen(id), Glazing.IsGlass(id), $"{d.Name} ({id}): schließt den Raum, wenn es zu ist");
            Assert.True(d.Material is not (BlockMaterial.Stone or BlockMaterial.Soil), $"{d.Name}: kühlt keinen Keller");
            var got = BlockDrops.Roll(id, null, new Random(1));
            Assert.True(got.Count == 1 && got[0].Id == Modern.ItemOf(id) && got[0].Count == 1, $"{d.Name}: kommt ganz zurück");
        }
        Assert.Equal(4, Glazed.Count(Glazing.IsOpen), "nur das Flügelfenster lässt sich öffnen");
        Assert.True(!Glazing.IsGlass(BlockIds.Stone) && !Glazing.IsGlass(Glazing.QuartzVein) && !Glazing.IsGlass(BlockIds.Air), "alles andere ist kein Glas");
    }

    [Test]
    public static void GlassClosesARoom()
    {
        foreach (ushort id in Glazed)
        {
            var w = Ground();
            for (int x = -2; x <= 2; x++)
            for (int z = -2; z <= 2; z++)
            for (int y = 100; y <= 102; y++)
                w.SetBlock(new BlockPos(x, y, z), System.Math.Abs(x) < 2 && System.Math.Abs(z) < 2 && y < 102 ? BlockIds.Air : BlockIds.Stone);
            Assert.True(Rooms.Find(w, new BlockPos(0, 100, 0)).IsRoom, "der Raum aus Stein ist dicht");
            w.SetBlock(new BlockPos(0, 101, 2), BlockIds.Air);
            Assert.True(!Rooms.Find(w, new BlockPos(0, 100, 0)).IsRoom, "mit Loch nicht");
            w.SetBlock(new BlockPos(0, 101, 2), id);
            Assert.Equal(!Glazing.IsOpen(id), Rooms.Find(w, new BlockPos(0, 100, 0)).IsRoom, $"{BlockRegistry.Get(id).Name} ({id}) in der Wand");
            w.SetBlock(new BlockPos(0, 101, 2), BlockIds.Stone);
            w.SetBlock(new BlockPos(0, 102, 0), id);
            var roof = Rooms.Find(w, new BlockPos(0, 100, 0));
            Assert.Equal(!Glazing.IsOpen(id), roof.IsRoom, $"{BlockRegistry.Get(id).Name} ({id}) im Dach");
            if (roof.IsRoom) Assert.True(roof.SkylightShare > 0, $"{BlockRegistry.Get(id).Name}: durch das Glasdach sieht man den Himmel");
        }
    }

    [Test]
    public static void DaylightComesThroughUnweakened()
    {
        foreach (ushort id in Glazed)
        {
            var map = Ground();
            for (int x = 0; x <= 8; x++)
            for (int z = 0; z <= 8; z++)
            for (int y = 100; y <= 104; y++)
                if (y == 104) map.SetBlock(new BlockPos(x, y, z), id);
                else if (x is 0 or 8 || z is 0 or 8) map.SetBlock(new BlockPos(x, y, z), BlockIds.Stone);
            Assert.Equal(15, LightRegion.At(map, 4, 100, 4).Sky, $"{BlockRegistry.Get(id).Name} ({id}) als Dach: volles Tageslicht");
        }
    }

    // ---------------- Bild ----------------

    private static ChunkMeshResult Meshed(params (int X, int Y, int Z, ushort Id)[] blocks)
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cy = -1; cy <= 1; cy++)
        for (int cz = -1; cz <= 1; cz++) map.PutChunk(new Chunk(new ChunkPos(cx, cy + 3, cz), BlockIds.Air));
        foreach (var b in blocks) map.SetBlock(new BlockPos(b.X, 96 + b.Y, b.Z), b.Id);
        return ChunkMesher.Build(map, new ChunkPos(0, 3, 0));
    }

    private static int Quads(MeshData m, Func<int, bool> tile) => Enumerable.Range(0, m.VertexCount / 4).Count(q => tile((int)m.Layers[q * 4]));

    [Test]
    public static void GlassGoesIntoItsOwnMesh()
    {
        var all = Meshed([.. Glazed.Select((id, i) => (2 + i % 5 * 4, 2 + i / 5 * 4, 8, id)), (2, 20, 2, BlockIds.Stone)]);
        Assert.True(all.Glass.VertexCount > 0 && all.Opaque.VertexCount > 0, "beides da");
        Assert.True(Quads(all.Opaque, Glazing.IsGlassTile) == 0 && Quads(all.Glass, t => !Glazing.IsGlassTile(t)) == 0, "sauber getrennt");
        foreach (var m in (MeshData[])[all.Opaque, all.Glass])
        {
            Assert.True(m.Positions.Count == m.VertexCount * 3 && m.Uvs.Count == m.VertexCount * 2 && m.Shades.Count == m.VertexCount && m.SkyLight.Count == m.VertexCount
                        && m.Cool.Count <= m.VertexCount && m.Steady.Count <= m.VertexCount && m.Wind.Count <= m.VertexCount, "jede Ecke vollständig");
            Assert.True(m.Indices.All(i => i >= 0 && i < m.VertexCount), "Dreiecke zeigen auf eigene Ecken");
        }
        Assert.True(Meshed((2, 2, 2, BlockIds.Stone)).Glass.IsEmpty, "ohne Glas kein Glasnetz");
        for (int k = Glazing.TileGlass; k <= Glazing.TileRim; k++)
            Assert.True(TextureAtlas.BuildTileRgba(Glazing.Tile(k)).Where((_, i) => i % 4 == 3).All(a => a is > 0 and < 128), $"Glaskachel {k} bleibt halb durchsichtig");
    }

    [Test]
    public static void NeighboursShowNoInnerFaces()
    {
        bool Sheet(int t) => t == Glazing.Tile(Glazing.TileGlass);
        Assert.Equal(6, Quads(Meshed((4, 4, 4, Glazing.Block)).Glass, Sheet), "ein Glasblock: sechs Seiten");
        Assert.Equal(10, Quads(Meshed((4, 4, 4, Glazing.Block), (5, 4, 4, Glazing.Block)).Glass, Sheet), "zwei: innen nichts");
        Assert.Equal(5, Quads(Meshed((4, 4, 4, Glazing.Block), (5, 4, 4, BlockIds.Stone)).Glass, Sheet), "am Stein keine Fläche");
        // kein Glas, auch kein Rand, liegt in der Ebene zwischen zwei gleichen Nachbarn
        foreach (var (id, dx, dy) in ((ushort, int, int)[])[(Glazing.Block, 1, 0), (Glazing.Pane, 1, 0), (Glazing.Pane, 0, 1), (Glazing.Lattice, 1, 0), (Glazing.Lattice, 0, 1), (Glazing.Skylight, 1, 0)])
        {
            var m = Meshed((4, 4, 4, id), (4 + dx, 4 + dy, 4, id)).Glass;
            for (int q = 0; q < m.VertexCount / 4; q++)
            {
                bool between = Enumerable.Range(q * 4, 4).All(v => System.Math.Abs(dx > 0 ? m.Positions[v * 3] - 5 : m.Positions[v * 3 + 1] - 5) < 1e-3f);
                Assert.True(!between, $"{BlockRegistry.Get(id).Name}: keine Trennwand zwischen Nachbarn");
            }
        }
        // Giebel: an jedem freien Ende einer Reihe, dazwischen keiner
        int One(params (int, int, int, ushort)[] b) => Quads(Meshed(b).Glass, Sheet);
        int plate = One((4, 4, 4, Glazing.Slope), (3, 4, 4, BlockIds.Stone), (5, 4, 4, BlockIds.Stone));
        Assert.Equal(plate + 2, One((4, 4, 4, Glazing.Slope)), "frei: ein Giebel, von beiden Seiten zu sehen");
        Assert.Equal(3 * plate + 4, One((4, 4, 4, Glazing.Slope), (5, 4, 4, Glazing.Slope), (6, 4, 4, Glazing.Slope)), "drei nebeneinander: Giebel nur außen");
    }

    /// <summary>
    /// Giebelwand aus Scheiben unter einer Dachschräge, in allen vier Richtungen: Zwischen Scheibe und Giebel läuft weder ein heller Rand noch
    /// eine Leiste, die Treppe der Blöcke ist nicht zu sehen. Der äußere Rand der Wand bleibt.
    /// </summary>
    [Test]
    public static void GableWallShowsNoSteps()
    {
        for (int facing = 0; facing < 4; facing++)
        {
            var (fx, fz) = Facings.Dir(facing);
            ushort slope = (ushort)(Glazing.Slope + facing), pane = (ushort)(Glazing.Pane + (fx == 0 ? 1 : 0));
            // drei Stufen; unter und hinter jeder Schräge Scheiben bis zur Mitte des Dachs
            var wall = new List<(int X, int Y, int Z, ushort Id)>();
            for (int step = 0; step < 4; step++)
            for (int y = 0; y <= step; y++)
                wall.Add((8 + fx * step, 4 + y, 8 + fz * step, y == step && step < 3 ? slope : pane));
            var result = Meshed([.. wall]);
            bool alongX = fz == 0;
            foreach (var (m, what) in ((MeshData, string)[])[(result.Glass, "Rand"), (result.Opaque, "Leiste")])
                for (int q = 0; q < m.VertexCount / 4; q++)
                {
                    int tile = (int)m.Layers[q * 4];
                    if (what == "Rand" ? tile != Glazing.Tile(Glazing.TileRim) : tile != Glazing.Tile(Glazing.TileFrame) && tile != Glazing.Tile(Glazing.TileBattenLong)) continue;
                    float x = 0, y = 0, z = 0, lo = 99, hi = -99;
                    for (int v = q * 4; v < q * 4 + 4; v++)
                    {
                        (x, y, z) = (x + m.Positions[v * 3] / 4, y + m.Positions[v * 3 + 1] / 4, z + m.Positions[v * 3 + 2] / 4);
                        float across = m.Positions[v * 3 + (alongX ? 2 : 0)];
                        (lo, hi) = (MathF.Min(lo, across), MathF.Max(hi, across));
                    }
                    if (hi - lo > 0.3f) continue; // Pfette, First und Traufe laufen quer über die ganze Breite
                    // Höhe in der Wand gegen die Schräge an dieser Stelle: im Inneren darf nichts liegen
                    float along = alongX ? (x - 8.5f) * fx + 0.5f : (z - 8.5f) * fz + 0.5f, height = y - 4;
                    bool outer = height < 0.1f || along > 3.9f || height > along - 0.15f && along > 3 || height > 3.9f;
                    bool under = height < along - 0.15f;
                    Assert.True(outer || !under, $"Richtung {facing}: {what} mitten in der Giebelwand bei {along:0.00} hoch {height:0.00}");
                }
            int gables = Quads(result.Glass, t => t == Glazing.Tile(Glazing.TileGlass));
            Assert.True(gables > 0 && Quads(result.Glass, t => t == Glazing.Tile(Glazing.TileRim)) > 0, "Glas und äußerer Rand sind da");
            // Die Scheibe unter der Schräge und die Schräge sehen sich gegenseitig
            ushort At(int dx, int dy, int dz) => wall.Where(w => (w.X, w.Y, w.Z) == (8 + fx + dx, 5 + dy, 8 + fz + dz)).Select(w => w.Id).FirstOrDefault();
            int mask = Glazing.Mask(slope, At);
            Assert.True((mask & Glazing.GableBelow) != 0 && (mask & Glazing.GableBehind) != 0, $"Richtung {facing}: Scheibe unter und hinter dem Giebel");
        }

        // Am First liegt ein flaches Glasdach auf: auch dort kein Rand dazwischen, unter einem hoch liegenden schon
        const int over = Glazing.GableOverX | Glazing.GableOverZ;
        Assert.True((Glazing.Mask(Glazing.Pane, (_, dy, _) => dy == 1 ? Glazing.Skylight : BlockIds.Air) & over) == over
                    && (Glazing.Mask(Glazing.Pane, (_, dy, _) => dy == 1 ? (ushort)(Glazing.Skylight + 1) : BlockIds.Air) & over) == 0, "Scheibe unter dem flachen Glasdach");

        // Pultdach an einer Glaswand: Die Wand läuft quer, mitten im Dach entsteht kein Giebel, an den Enden schließt er an
        ushort Lean(int x, int y, int z) => z == 0 && x is >= -2 and <= 2 && y == 0 ? Glazing.Slope : z == -1 && x is >= -2 and <= 2 ? Glazing.Pane : BlockIds.Air;
        Assert.True(!Glazing.HasGable(Glazing.Slope, Glazing.Mask(Glazing.Slope, (dx, dy, dz) => Lean(dx, dy, dz))), "mitten im Pultdach kein Giebel");
        Assert.True(Glazing.HasGable(Glazing.Slope, Glazing.Mask(Glazing.Slope, (dx, dy, dz) => Lean(2 + dx, dy, dz))), "am Ende schon");
        Assert.Equal(0b11, Glazing.Mask(Glazing.Pane, (dx, dy, dz) => Lean(dx, dy, dz - 1)) & 0b110011, "die Wand dahinter bleibt eine gerade Fläche");
        Assert.Equal(0b010010, Glazing.Mask(Glazing.Pane, (dx, dy, dz) => Lean(2 + dx, dy, dz - 1)) & 0b110011, "an ihrem Ende biegt sie zum Giebel ab");
    }

    /// <summary>Wie <see cref="FlickerTests"/>, für alle Nachbarschaften des Glases: jede Form allein, mit gleichem Glas und mit Stein auf jeder Seite.</summary>
    [Test]
    public static void NothingFlickers()
    {
        var found = new List<string>();
        foreach (ushort id in Glazed)
        {
            var seen = new HashSet<int>();
            for (int same = 0; same < 64; same++)
                for (int stone = 0; stone < 64; stone++)
                {
                    if ((same & stone) != 0) continue;
                    int mask = Models.ConnectMask(id, (x, y, z) =>
                    {
                        for (int s = 0; s < 6; s++)
                            if (PowerNet.Dirs[s] is var d && (d.X, d.Y, d.Z) == (x, y, z)) return (same >> s & 1) != 0 ? id : (stone >> s & 1) != 0 ? BlockIds.Stone : BlockIds.Air;
                        return (same & 1) != 0 ? id : BlockIds.Air;
                    });
                    if (!seen.Add(mask)) continue;
                    var m = new MeshData();
                    Models.Emit(m, Glazing.IsCasement(id) ? Models.Block(id)! : Models.Connected(id, mask), 0, 0, 0, 1, 0);
                    foreach (var hit in FlickerTests.Pairs(m, [.. Enumerable.Range(0, m.VertexCount / 4).Select(q => $"Fläche {q}")])) found.Add($"{BlockRegistry.Get(id).Name} ({id}), Maske {mask}: {hit}");
                }
        }
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(',')])) Console.WriteLine($"    {g.Count(),4} × {g.First()}");
        Assert.True(found.Count == 0, $"{found.Count} Paare flimmernder Flächen");
    }

    // ---------------- Körper und Blick ----------------

    [Test]
    public static void BodiesAndLooksPassBesideThinGlass()
    {
        var w = Ground();
        w.SetBlock(new BlockPos(0, 100, 0), Glazing.Pane);
        w.SetBlock(new BlockPos(0, 101, 0), Glazing.Pane);
        bool Fits(double x, double z) => !Chiseled.SolidIn(w, 0, 100, 0, x - 0.1, 100, z - 0.1, x + 0.1, 101, z + 0.1);
        Assert.True(Fits(0.5, 0.2) && Fits(0.5, 0.8) && !Fits(0.5, 0.5), "vor und hinter der Scheibe ist Platz, in ihr nicht");

        var body = new PlayerBody { Position = new Vec3d(0.5, 100, 2.5) }; // Blick nach Norden auf die Scheibe
        for (int i = 0; i < 120; i++) body.Step(w, new MoveInput(1, 0, false, false, false), 1 / 60.0);
        Near(0.5 + 1 / 16.0 + PlayerBody.HalfWidth, body.Position.Z, 0.02, "der Spieler steht dicht an der Scheibe");

        // Strahl: trifft die Scheibe in ihrer Ebene, geht am Rand eines offenen Fensters hindurch
        var hit = VoxelRaycast.Cast(w, new Vec3d(0.5, 100.5, 3), new Vec3d(0, 0, -1), 6, BlockRegistry.IsSolid);
        Assert.True(hit is { } h && h.Block == new BlockPos(0, 100, 0), "die Scheibe ist zu treffen");
        foreach (bool open in (bool[])[false, true])
        {
            var room = Ground();
            room.SetBlock(new BlockPos(0, 101, 0), (ushort)(Glazing.Casement + (open ? 4 : 0)));
            room.SetBlock(new BlockPos(0, 101, -3), BlockIds.Stone);
            var through = VoxelRaycast.Cast(room, new Vec3d(0.5, 101.5, 3), new Vec3d(0, 0, -1), 8, BlockRegistry.IsSolid);
            Assert.Equal(new BlockPos(0, 101, open ? -3 : 0), through!.Value.Block, open ? "durch das offene Fenster greift man hindurch" : "das geschlossene hält auf");
        }

        // Unter der Schräge ist Platz, auf ihr läuft man hinauf
        Assert.True(!Glazing.SolidIn(w, Glazing.Slope, 0, 100, 0, 0.3, 100, 0.05, 0.7, 100.5, 0.4) && Glazing.SolidIn(w, Glazing.Slope, 0, 100, 0, 0.3, 100.6, 0.05, 0.7, 101, 0.4), "frei unter dem Glas");
    }

    // ---------------- Setzen ----------------

    [Test]
    public static void WindowsFitWhereTheyArePlaced()
    {
        var w = Ground();
        Assert.Equal(Glazing.Pane, Placed(w, 0, 100, 0, Glazing.Pane, 0, Top), "Scheibe quer zum Blick nach Norden");
        Assert.Equal((ushort)(Glazing.Pane + 1), Placed(w, 0, 100, 0, Glazing.Pane, 1, Top), "und nach Osten");
        // Maueröffnung in Ost-West-Richtung: das Fenster passt sich ein, gleich wohin man schaut
        w.SetBlock(new BlockPos(-1, 101, 0), BlockIds.Stone);
        w.SetBlock(new BlockPos(1, 101, 0), BlockIds.Stone);
        for (int look = 0; look < 4; look++) Assert.Equal(Glazing.Lattice, Placed(w, 0, 101, 0, Glazing.Lattice, look, Top), $"Sprossenfenster in der Wand, Blick {look}");
        Assert.Equal(Glazing.Casement, Placed(w, 0, 101, 0, Glazing.Casement, 0, Top), "Flügelfenster von Süden gesetzt schlägt nach Norden auf");
        Assert.Equal((ushort)(Glazing.Casement + 2), Placed(w, 0, 101, 0, Glazing.Casement, 1, Top, new Vec3d(0.5, 100, -2)), "von Norden gesetzt nach Süden, auch schräg angeschaut");
        // Daneben und darüber geht es genauso weiter
        w.SetBlock(new BlockPos(0, 101, 0), (ushort)(Glazing.Casement + 2));
        Assert.Equal((ushort)(Glazing.Casement + 2), Placed(w, 0, 102, 0, Glazing.Casement, 0, Top), "das Fenster darüber geht nach derselben Seite auf");
        w.SetBlock(new BlockPos(5, 100, 5), (ushort)(Glazing.Lattice + 1));
        Assert.Equal((ushort)(Glazing.Lattice + 1), Placed(w, 5, 101, 5, Glazing.Lattice, 0, Top), "Sprossenfenster führt das untere fort");
        // Glasdach
        Assert.Equal(Glazing.Skylight, Placed(w, 9, 100, 9, Glazing.Skylight, 0, Top), "auf einem Block unten");
        Assert.Equal((ushort)(Glazing.Skylight + 1), Placed(w, 9, 100, 9, Glazing.Skylight, 0, SouthSide), "an einer Wand oben");
        Assert.Equal((ushort)(Glazing.Skylight + 1), Placed(w, 9, 100, 9, Glazing.Skylight, 0, Under), "unter der Decke oben");
        w.SetBlock(new BlockPos(9, 100, 8), Glazing.Skylight);
        Assert.Equal(Glazing.Skylight, Placed(w, 9, 100, 9, Glazing.Skylight, 0, EastSide), "neben einem Glasdach auf derselben Höhe");
        for (int look = 0; look < 4; look++) Assert.Equal((ushort)(Glazing.Slope + look), Placed(w, 9, 103, 9, Glazing.Slope, look, WestSide), "die Schräge steigt vom Betrachter weg an");
    }

    [Test]
    public static void CasementOpensByHandAndComesBackWhole()
    {
        using var rig = new Rig();
        BlockPos at = rig.At(3, 1);
        rig.Build((rig.At(3), BlockIds.Stone), (rig.At(3, 1, -1), BlockIds.Stone), (rig.At(3, 1, 1), BlockIds.Stone));
        rig.Hold(Glazing.Casement, 1);
        rig.Place(at, Top, (ushort)(Glazing.Casement + 1), "Anna schaut nach Osten: die Flügel gehen nach Osten auf");
        ushort shut = rig.Block(at);
        Assert.Equal("Zu", Glazing.Info(rig.Client.World, at, shut), "Zustand beim Anschauen");
        rig.Client.UseBlock(at);
        Assert.Eventually(() => Glazing.IsOpen(rig.Block(at)), rig.Pump, "das Fenster geht auf");
        Assert.Equal(Modern.With(shut, true), rig.Block(at), "in derselben Richtung");
        Assert.Equal("Offen", Glazing.Info(rig.Client.World, at, rig.Block(at)), "Zustand beim Anschauen");
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == shut, rig.Pump, "und wieder zu");
        // Die anderen Gläser reagieren nicht
        rig.Build((at, Glazing.Pane));
        rig.Client.UseBlock(at);
        rig.Settled(Glazing.Pane);
        Assert.Equal(Glazing.Pane, rig.Block(at), "eine Scheibe öffnet sich nicht");
    }

    // ---------------- Gießen ----------------

    [Test]
    public static void GlassAndGoldMeltInTheCrucible()
    {
        double charcoal = Heat.FuelTemperature(ItemIds.Charcoal);
        Assert.True(charcoal < Heat.MeltPoint(Metal.Glass) && charcoal + Heat.ForgeBonus > Heat.MeltPoint(Metal.Glass), "Glas braucht die Esse, die Feuerstelle reicht nicht");
        Assert.True(Heat.FuelTemperature(ItemIds.Coke) < Heat.MeltPoint(Metal.Glass) || Heat.FuelTemperature(ItemIds.Coke) >= charcoal, "Koks ist kein Schlupfloch ohne Eisenzeit");
        Assert.True(charcoal > Heat.MeltPoint(Metal.Gold), "Gold schmilzt über Holzkohle");

        ItemStack S(ushort id, int n) => new(id, n);
        Assert.True(Casting.Mix([S(ItemIds.GlassBatch, GlazingItems.BatchesPerPane)]) is { Ok: true, Metal: Metal.Glass, Units: 100 }, "zwei Glasgemenge füllen eine Form");
        Assert.True(!Casting.Mix([S(ItemIds.GlassBatch, 1), S(ItemIds.CopperNugget, 4)]).Ok, "Glas nicht mit Metall");
        Assert.True(Casting.Mix([S(ItemIds.GoldOre, GlazingItems.GoldOrePerIngot)]) is { Ok: true, Metal: Metal.Gold, Units: 100 }, "zehn Golderzbrocken: ein Barren");
        Assert.True(Casting.Mix([S(ItemIds.GoldNugget, GlazingItems.NuggetsPerIngot)]) is { Ok: true, Metal: Metal.Gold, Units: 100 }, "zwanzig Goldnuggets: derselbe Barren");
        Assert.True(!Casting.Mix([S(ItemIds.GoldNugget, 2), S(ItemIds.CopperNugget, 10)]).Ok, "Gold nicht mit Kupfer");

        foreach (var shape in Enum.GetValues<MoldShape>())
        {
            Assert.Equal(shape == MoldShape.Pane ? ItemIds.Glass : (ushort)0, Metals.CastResult(shape, Metal.Glass), $"Glas in der Form {Metals.ShapeName(shape)}");
            // seit dem Paket Ores gießt man aus Gold auch Werkzeug (wie in Vintage Story)
            if (shape is MoldShape.Ingot or MoldShape.Pickaxe or MoldShape.Pane)
                Assert.Equal(shape == MoldShape.Ingot ? ItemIds.GoldIngot : shape == MoldShape.Pickaxe ? Selfcraft.Core.Content.ToolHeads.HeadOf(ToolMaterials.Id(Metal.Gold, MaterialPart.Pickaxe)) : (ushort)0,
                    Metals.CastResult(shape, Metal.Gold), $"Gold in der Form {Metals.ShapeName(shape)}");
        }
        Assert.True(Metals.CastResult(MoldShape.Pane, Metal.Copper) == 0 && Metals.CastResult(MoldShape.Pane, Metal.CastIron) == 0, "die Scheibenform ist nur für Glas");
        Assert.True(Workpieces.Making(ItemIds.RawPaneMold).Count() == 1 && FireRules.Fired(ItemIds.RawPaneMold) == ItemIds.PaneMold && Metals.MoldOf(ItemIds.PaneMold) == MoldShape.Pane, "Form aus Ton");

        foreach (var (input, count, output) in ((ushort, int, ushort)[])[(ItemIds.GlassBatch, GlazingItems.BatchesPerPane, ItemIds.Glass),
                     (ItemIds.GoldOre, GlazingItems.GoldOrePerIngot, ItemIds.GoldIngot), (ItemIds.GoldNugget, GlazingItems.NuggetsPerIngot, ItemIds.GoldIngot)])
        {
            Assert.True(Mechanics.Recipes.Any(r => r.Machine == ContainerKind.ElectricFurnace && r.Input == input && r.Output == output && r.InputCount == count), $"Elektroofen: {ItemRegistry.Get(input).Name}");
            Assert.True(ItemCatalog.ProcessesFor(output).Any(p => p.Station == ContainerKind.Casting && p.Input == input), $"die Liste erklärt den Guss aus {ItemRegistry.Get(input).Name}");
        }
    }

    [Test]
    public static void ForgeMeltsGlassAndMoldGivesASheet()
    {
        using var rig = new Rig();
        BlockPos forge = rig.At(3, 0, -2), fire = rig.At(3, 0, 2), mold = rig.At(2);
        rig.Build((forge, BlockIds.Forge), (fire, BlockIds.Campfire), (mold.Offset(0, -1, 0), BlockIds.Stone));
        foreach (var (p, kind) in ((BlockPos, ContainerKind)[])[(forge, ContainerKind.Forge), (fire, ContainerKind.Campfire)])
        {
            rig.Server.PutInContainerForTest(p, ContainerRules.VesselSlot(kind), new ItemStack(ItemIds.Crucible, 1));
            rig.Server.PutInContainerForTest(p, Casting.ContentFirst, new ItemStack(ItemIds.GlassBatch, 2));
            rig.Server.PutInContainerForTest(p, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 12));
            rig.Server.LightForTest(p);
        }
        ItemStack Vessel(BlockPos p, ContainerKind kind) => rig.Server.ContainerSlotsForTest(p)[ContainerRules.VesselSlot(kind)];
        Assert.Eventually(() => Vessel(forge, ContainerKind.Forge) is { Id: ItemIds.CrucibleMolten } c && Heat.Of(c) > GlazingItems.GlassMelts + 15, rig.Pump, "in der Esse schmilzt das Glas", timeoutMs: 90000);
        Assert.True(Casting.Unpack(Vessel(forge, ContainerKind.Forge).Data) is { Metal: Metal.Glass, Units: 100 }, "100 Einheiten Glas");
        Assert.True(Vessel(fire, ContainerKind.Campfire).Id == ItemIds.Crucible, "auf der Feuerstelle bleibt es Gemenge");

        rig.Hold(ItemIds.PaneMold, 1);
        rig.Client.UseBlock(mold.Offset(0, -1, 0));
        Assert.Eventually(() => rig.Block(mold) == BlockIds.CastingMold, rig.Pump, "die Form steht am Boden");
        rig.Hold(ItemIds.CrucibleMolten, 1);
        rig.Server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange; erst jetzt, Hold leert auch die Nebenhand
        // Einmal je Sekunde kühlt der Tiegel, im Prüfstand dreißigmal so schnell: ein einziger Schritt, und das Glas ist fest. Darum gleich nach einem Schritt anfangen
        Assert.Eventually(() => rig.Server.TickForTest % GameServer.TicksPerSecond is >= 1 and <= 8, rig.Pump, "eben erst abgekühlt");
        rig.Server.SetSlotForTest("Anna", 0, Casting.Molten(Metal.Glass, 100, 1420));
        Assert.Eventually(() => rig.Client.Inventory[0].Data != 0, rig.Pump, "heißes Glas in der Hand");
        rig.Client.UseBlock(mold);
        Assert.Eventually(() => rig.Server.MoldAt(mold) is { Metal: Metal.Glass, Units: 100 }, rig.Pump, "gegossen");
        rig.Server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => rig.Server.MoldAt(mold).Temperature < Casting.TakeOutBelow, rig.Pump, "das Glas ist abgekühlt", timeoutMs: 30000);
        rig.Client.UseBlock(mold);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.Glass) == 1, rig.Pump, "eine Scheibe Glas aus der Form");
    }

    [Test]
    public static void EverythingCanBeMadeAndIsExplained()
    {
        foreach (ushort id in Glazing.Kinds.Select(k => k.First).Where(Glazing.IsGlazed).Append(ItemIds.GlassBatch))
            Assert.True(ItemCatalog.RecipesFor(id).Any(), $"{ItemRegistry.Get(id).Name}: Rezept");
        foreach (ushort id in Glazing.Kinds.Select(k => k.First).Concat(GlazingItems.Ids))
            Assert.True(GlazingItems.Help(id).Length > 20, $"{ItemRegistry.Get(id).Name}: Kurztext");
        var pages = Lexicon.Guides.Where(p => p.Id is "guide:glas" or "guide:gold").ToList();
        Assert.Equal(2, pages.Count, "zwei Artikel im Lexikon");
        foreach (ushort id in Glazing.Kinds.Select(k => k.First).Concat(GlazingItems.Ids))
            Assert.True(pages.Any(p => p.About.Contains(id)), $"{ItemRegistry.Get(id).Name}: steht in einem Artikel");
        int from = Array.IndexOf(Recipes.All.Select(r => r.Id).ToArray(), 1300);
        Assert.True(from >= 0 && Recipes.All.Count(r => r.Id is >= 1300 and < 1340) == 8, "acht Rezepte im eigenen Bereich (Quarz wird im Rennofen zu Glas)");
    }

    // ---------------- Quarz und Gold ----------------

    [Test]
    public static void QuartzAndGoldDropsAndTools()
    {
        var rng = new Random(5);
        double Mean(ushort block, ushort item, ToolInfo? tool) => Enumerable.Range(0, 2000).Sum(_ => BlockDrops.Roll(block, tool, rng).Where(s => s.Id == item).Sum(s => s.Count)) / 2000.0;
        ToolInfo? Pick(Metal m) => ItemRegistry.Get(Metals.Tool(m, MetalTool.Pickaxe)).Tool;
        ToolInfo? iron = ItemRegistry.All.Where(i => i.Tool is { Kind: ToolKind.Pickaxe, Tier: Glazing.GoldTier }).Select(i => i.Tool).First();
        Assert.True(Pick(Metal.Bronze)!.Tier < Glazing.GoldTier, "Bronze reicht nicht für Gold");
        Assert.Equal(0.0, Mean(Glazing.GoldVein, ItemIds.GoldOre, Pick(Metal.Bronze)), "Golderz nicht mit Bronze");
        Near(GlazingItems.GoldOrePerBlock, Mean(Glazing.GoldVein, ItemIds.GoldOre, iron), 0.1, "Golderzbrocken je Block mit Eisen");
        Near(GlazingItems.QuartzPerVein, Mean(Glazing.QuartzVein, ItemIds.Quartz, Pick(Metal.Copper)), 0.1, "Quarz mit der Kupferspitzhacke");
        Assert.Equal(0.0, Mean(Glazing.QuartzVein, ItemIds.Quartz, null), "nicht mit der Hand");
        foreach (ushort crystal in (ushort[])[BlockIds.Quartz, BlockIds.QuartzHanging]) Near(GlazingItems.QuartzPerCluster, Mean(crystal, ItemIds.Quartz, null), 0.1, "Höhlenkristall gibt Quarz");
        foreach (ushort crystal in (ushort[])[BlockIds.Amethyst, BlockIds.AmethystHanging]) Near(GlazingItems.QuartzPerAmethyst, Mean(crystal, ItemIds.Quartz, null), 0.1, "Amethyst auch, weniger");
        foreach (ushort crystal in (ushort[])[BlockIds.Amethyst, BlockIds.AmethystHanging])
            Near(GlazingItems.AmethystPerCluster, Mean(crystal, Selfcraft.Core.Content.GlazeIds.Amethyst, null), 0.1, "und den Amethyst selbst");
        Assert.True(ElectricItems.Drills(Glazing.QuartzVein) && ElectricItems.Drills(Glazing.GoldVein), "der Bohrer kommt durch");
    }

    [Test]
    public static void SeamsReplaceOnlyRock()
    {
        // dieselbe Welt mit und ohne Quarzgänge (Erzmenge 0 hieße auch andere Lagerstätten, darum wird der Gang aus der Regel zurückgerechnet)
        int c = WorldConstants.WorldCenter;
        var gen = new TerrainGenerator(4711) { RichLodes = false }; // hier geht es um den Kern der Gänge und sein Gold; der Zuwachs ist reiner Quarz (RichLodeTests)
        var seams = gen.SeamsNear(c, c, 1500).ToList();
        double per = seams.Count / 9.0; // je Quadratkilometer
        Assert.True(per is > 15 and < 45, $"Quarzgänge je km²: {per:0}");
        int quartz = 0, gold = 0, other = 0;
        foreach (var s in seams.Take(12))
        {
            Assert.True(s.Y is >= TerrainGenerator.SeamLowest and <= TerrainGenerator.SeamHighest && s.Reach <= 40, "Lage und Reichweite");
            int here = 0, nuggets = 0;
            var lo = new BlockPos(s.X - s.Reach, s.Y - 15, s.Z - s.Reach).Chunk;
            var hi = new BlockPos(s.X + s.Reach, s.Y + 15, s.Z + s.Reach).Chunk;
            for (int cx = lo.X; cx <= hi.X; cx++)
            for (int cz = lo.Z; cz <= hi.Z; cz++)
            for (int cy = System.Math.Max(lo.Y, 0); cy <= hi.Y; cy++)
            {
                var pos = new ChunkPos(cx, cy, cz);
                var chunk = gen.Generate(pos);
                var o = pos.Origin;
                for (int y = 0; y < 32; y++)
                for (int z = 0; z < 32; z++)
                for (int x = 0; x < 32; x++)
                {
                    ushort id = chunk.Get(x, y, z);
                    ushort want = gen.SeamAt(s, o.X + x, o.Y + y, o.Z + z);
                    if (id is Glazing.QuartzVein or Glazing.GoldVein)
                    {
                        here++;
                        if (id == Glazing.GoldVein) nuggets++;
                        if (want == id) quartz++;
                        else other++;
                    }
                    else Assert.True(want == BlockIds.Air || !BlockRegistry.IsRock(id), "im Gang bleibt kein Gestein stehen");
                }
            }
            gold += nuggets;
            Assert.True(here > 100, $"Gang bei {s.X},{s.Y},{s.Z}: {here} Blöcke");
        }
        Assert.True(quartz > 0 && other < quartz / 10, "jeder Block im Gang folgt seiner Regel (höchstens ein Nachbargang ragt herein)");
        double share = gold / (double)(quartz + other), blocks = gold / 12.0;
        Console.WriteLine($"    {per:0.0} Gänge je km², im Mittel {(quartz + other) / 12.0:0} Blöcke, davon {blocks:0.0} Golderz ({share:P1}), also etwa {blocks * GlazingItems.GoldOrePerBlock / GlazingItems.GoldOrePerIngot:0.0} Barren je Gang");
        Assert.True(blocks is > 5 and < 40, "Gold ist selten, aber ein Gang lohnt sich");
        Assert.True(!new TerrainGenerator(4711) { Options = new WorldGenOptions(OreRate: 0) }.SeamsNear(c, c, 1500).Any(), "ohne Erz in den Welteinstellungen auch kein Gang");
    }

    /// <summary>Dieselbe Welt mit und ohne Quarzgänge: Block für Block gleich, nur Gestein ist durch Quarz und Golderz ersetzt.</summary>
    [Test]
    public static void RestOfTheLandIsUnchanged()
    {
        int c = WorldConstants.WorldCenter, changed = 0;
        var gen = new TerrainGenerator(4711) { RichLodes = false, OreContent = false, RockSands = false }; // Höhlensand richtet sich nach dem Fels darunter; der Zuwachs der Lager kommt danach und nimmt, was die Gänge frei lassen (RichLodeTests)
        var plain = new TerrainGenerator(4711) { Seams = false, RichLodes = false, OreContent = false, RockSands = false };
        var seams = gen.SeamsNear(c, c, 600).ToList();
        Assert.True(seams.Count > 3, "Gänge in der Nähe der Weltmitte");
        var columns = seams.Take(4).Select(s => new BlockPos(s.X, 0, s.Z).Chunk).Append(new BlockPos(c, 0, c).Chunk);
        foreach (var column in columns)
            for (int cy = 0; cy < 5; cy++)
            {
                var pos = new ChunkPos(column.X, cy, column.Z);
                Chunk with = gen.Generate(pos), without = plain.Generate(pos);
                for (int y = 0; y < 32; y++)
                for (int z = 0; z < 32; z++)
                for (int x = 0; x < 32; x++)
                {
                    ushort now = with.Get(x, y, z), before = without.Get(x, y, z);
                    if (now == before) continue;
                    changed++;
                    Assert.True(now is Glazing.QuartzVein or Glazing.GoldVein && BlockRegistry.IsRock(before), $"{BlockRegistry.Get(before).Name} wurde {BlockRegistry.Get(now).Name}");
                }
            }
        Assert.True(changed > 200, $"{changed} Blöcke Quarz und Gold in den vier Säulen");
    }
}
