using System.Diagnostics;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Auflagen auf Blockflächen: Kennungen, Speichern, Zeichnen, Lage großer Bilder, Rezepte, Weltentstehung, Rechenzeit.</summary>
public static class WallOverlayTests
{
    private static readonly ChunkPos Home = new(0, 1, 0);

    private static ushort[] Six(int face, ushort entry)
    {
        var six = new ushort[Overlays.Faces];
        six[face] = entry;
        return six;
    }

    private static ushort Entry(string look, int turn = 0, int hue = 0) => Overlays.Entry(Overlays.ByKey(look).First, turn, hue);

    private static ChunkMap Air()
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++) for (int cy = 0; cy <= 2; cy++) for (int cz = -1; cz <= 1; cz++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz)));
        return map;
    }

    [Test]
    public static void LooksAreNumberedInOrder()
    {
        int next = 1;
        for (int n = 0; n < Overlays.Looks.Length; n++)
        {
            var look = Overlays.Looks[n];
            Assert.True(look.Number == n && look.First == next, look.Key);
            for (int i = 0; i < look.Images; i++) Assert.True(Overlays.LookOf(next + i) == look, $"{look.Key}: Bild {i}");
            next += look.Images;
            // Jedes Muster bringt genau ein Stoff an, Gemaltes jede Malfarbe, Reliefs der Meißel
            bool drawn = Overlays.IsDrawn(look.Group);
            Assert.Equal(drawn || look.Group == OverlayGroup.Relief, OverlayItems.ItemFor(look) == 0, look.Key);
            ushort with = drawn ? OverlayItems.ChalkPiece : look.Group == OverlayGroup.Relief ? Chisels.Of(Metal.Copper) : OverlayItems.ItemFor(look);
            Assert.True(OverlayItems.LooksOf(with).Contains(look), $"{look.Key}: {ItemRegistry.Get(with).Name} bringt es an");
        }
        Assert.Equal(next - 1, Overlays.ImageCount, "Bilder");
        Assert.True(Overlays.ImageCount < 1024, "passt in zehn Bit");
        Assert.True(ChunkMesher.OverlayCode(Overlays.ImageCount, Overlays.HueCount - 1, 7) < 59999, "die Kennungen im Netz bleiben unter denen des Bewuchses in der Ferne");
        Assert.True(BlockRegistry.TileCount < ChunkMesher.OverlayFrom, "und über allen Kacheln");
        Assert.Equal(Overlays.Looks.Length, Overlays.Looks.Select(l => l.Key).Distinct().Count(), "Schlüssel");
        foreach (int image in (int[])[1, 77, Overlays.ImageCount])
            foreach (int hue in (int[])[0, 15])
                for (int pose = 0; pose < 8; pose++) Assert.Equal((image, hue, pose), ChunkMesher.OverlayOf(ChunkMesher.OverlayCode(image, hue, pose))!.Value, "hin und zurück");
    }

    [Test]
    public static void WhatCarriesAnOverlay()
    {
        foreach (ushort yes in (ushort[])[StoneWalls.Cobble(0), MoreRocks.Ashlar(0), Shingles.Block(0), BlockIds.Stone, BlockIds.Planks, BlockIds.Dirt, BlockIds.BrickWall, BlockIds.Log, Chiseled.Of(BlockIds.Granite)]) Assert.True(Overlays.Carries(yes), BlockRegistry.Get(yes).Name);
        foreach (ushort no in (ushort[])[BlockIds.Air, BlockIds.Water, BlockIds.Leaves, BlockIds.Chest, BlockIds.IronOre, BlockIds.Construct]) Assert.True(!Overlays.Carries(no), BlockRegistry.Get(no).Name);
        foreach (var def in BlockRegistry.All)
            if (def is not null && Shapes.Is(def.Id) && (Shapes.IsStair(def.Id) || Shapes.IsSlab(def.Id)) && !Shapes.IsGlassMaterial(Shapes.MaterialOf(def.Id))) Assert.True(Overlays.Carries(def.Id), def.Name);
        Assert.True(!Overlays.TakesPaint(BlockIds.Dirt) && Overlays.TakesPaint(BlockIds.Planks), "gemalt wird auf Festes, nicht auf Erde");
        Assert.True(Overlays.TakesRelief(BlockIds.Stone) && !Overlays.TakesRelief(BlockIds.Planks) && !Overlays.TakesRelief(Chiseled.Of(BlockIds.Stone)), "Reliefs nur in vollem Stein");
    }

    [Test]
    public static void StoredThinAndGoneWithTheBlock()
    {
        var chunk = new Chunk(new ChunkPos(0, 3, 0), BlockIds.Stone);
        Assert.True(chunk.OverlaysAt(3, 4, 5) is null && chunk.AllOverlays is null, "am Anfang nichts");
        chunk.Set(0, 0, 0, BlockIds.Dirt);
        int bare = chunk.Serialize().Length;
        ushort moss = Entry("moss", 2), fish = Entry("fish", 0, Overlays.RedOchre), sun = Entry("relief_sun");
        chunk.SetOverlay(3, 4, 5, 0, moss);
        chunk.SetOverlay(3, 4, 5, 4, fish);
        chunk.SetOverlay(31, 31, 31, 2, sun);
        var back = Chunk.Deserialize(chunk.Pos, chunk.Serialize());
        Assert.True(back.OverlaysAt(3, 4, 5) is { } six && six.SequenceEqual((ushort[])[moss, 0, 0, 0, fish, 0]), "übersteht Speichern und Laden");
        Assert.True(back.OverlaysAt(31, 31, 31) is { } top && top[2] == sun && back.Get(31, 31, 31) == BlockIds.Stone, "auch in der letzten Ecke eines einfarbigen Chunks");
        Assert.Equal(2, back.AllOverlays!.Count, "zwei belegte Blöcke");
        Assert.True(chunk.Serialize().Length - bare < 80, $"dünn gespeichert: {chunk.Serialize().Length - bare} Bytes für drei Auflagen");
        var copy = chunk.Clone();
        chunk.Set(3, 4, 5, BlockIds.Air);
        Assert.True(chunk.OverlaysAt(3, 4, 5) is null, "fällt der Block, ist sie weg");
        chunk.Set(3, 4, 5, BlockIds.Stone);
        Assert.True(chunk.OverlaysAt(3, 4, 5) is null, "und kommt mit dem nächsten nicht wieder");
        Assert.True(copy.OverlaysAt(3, 4, 5) is { } kept && kept[0] == moss, "die Kopie hat sie noch");
        copy.Set(3, 4, 5, Chiseled.Of(BlockIds.Stone));
        Assert.True(copy.OverlaysAt(3, 4, 5) is not null, "Moos bleibt beim Meißeln");
        copy.Set(31, 31, 31, Chiseled.Of(BlockIds.Stone));
        Assert.True(copy.OverlaysAt(31, 31, 31) is null, "ein Relief nicht");
        copy.SetOverlay(3, 4, 5, 0, 0);
        copy.SetOverlay(3, 4, 5, 4, 0);
        Assert.True(copy.AllOverlays is null || copy.AllOverlays.Count == 0, "das letzte Stück entfernt: wieder ein Chunk ohne");
        var plain = new Chunk(new ChunkPos(0, 3, 0));
        plain.Set(1, 1, 1, BlockIds.Stone);
        Assert.True(Chunk.Deserialize(plain.Pos, plain.Serialize()).AllOverlays is null, "Chunks ohne laden wie bisher");
    }

    /// <summary>Alle Ecken einer Seite: Bildkoordinaten, die der Shader daraus macht, gegen die, die an der Stelle liegen sollen.</summary>
    private static int Check(MeshData m, int side, ushort entry, float x, float y, float z, string what, bool whole = true)
    {
        int seen = 0;
        for (int i = 0; i < m.VertexCount; i++)
        {
            float px = m.Positions[i * 3] - x, py = m.Positions[i * 3 + 1] - y, pz = m.Positions[i * 3 + 2] - z;
            if (px is < -0.01f or > 1.01f || py is < -0.01f or > 1.01f || pz is < -0.01f or > 1.01f) continue;
            var (ox, oy, oz) = Overlays.Out(side);
            if (m.Normals[i * 3] * ox + m.Normals[i * 3 + 1] * oy + m.Normals[i * 3 + 2] * oz < 0.9f) continue;
            // der Grasüberhang und die Halme sind eigene Flächen vor der Seite
            if (whole && MathF.Abs((ox + oy + oz > 0 ? 1 : 0) - (ox != 0 ? px : oy != 0 ? py : pz)) > 0.001f) continue;
            Assert.True(i < m.Covers.Count && ChunkMesher.OverlayOf((int)m.Covers[i]) is not null, $"{what}: Seite {side} trägt die Auflage");
            var (image, hue, pose) = ChunkMesher.OverlayOf((int)m.Covers[i])!.Value;
            Assert.Equal((Overlays.ImageOf(entry), Overlays.HueOf(entry)), (image, hue), what);
            // wie im Shader: spiegeln, dann drehen
            float u = m.Uvs[i * 2], v = m.Uvs[i * 2 + 1];
            if (pose >= 4) u = 1 - u;
            for (int r = 0; r < (pose & 3); r++) (u, v) = (v, 1 - u);
            var want = Overlays.At(side, Overlays.TurnOf(entry), px, py, pz);
            Assert.True(MathF.Abs(want.U - u) < 0.02f && MathF.Abs(want.V - v) < 0.02f, $"{what}, Seite {side}: {want} statt {(u, v)}");
            seen++;
        }
        Assert.True(seen >= 4 || !whole, $"{what}: Seite {side} ist gezeichnet");
        return seen;
    }

    [Test]
    public static void EveryCarryingBlockShowsItOnAllSides()
    {
        // Je Block einer im Freien, alle sechs Seiten belegt, jede anders gedreht: Die Lage stimmt trotz gedrehter und gespiegelter Kacheln
        var ids = BlockRegistry.All.Where(d => d is not null && Overlays.Carries(d.Id) && !Chiseled.Is(d.Id)).Select(d => d!.Id).ToList();
        Assert.True(ids.Count > 1500, $"{ids.Count} Blöcke tragen Auflagen");
        var six = Enumerable.Range(0, 6).Select(f => Overlays.Entry(Overlays.ByKey("arrow").First, f < 2 || f > 3 ? 0 : f, 1 + f % 4)).ToArray();
        for (int from = 0; from < ids.Count; from += 1000)
        {
            var map = Air();
            var part = ids.Skip(from).Take(1000).ToList();
            BlockPos Spot(int k) => new(1 + k % 10 * 3, 33 + k / 10 % 10 * 3, 1 + k / 100 * 3);
            for (int k = 0; k < part.Count; k++)
            {
                map.SetBlock(Spot(k), part[k]);
                map.SetOverlays(Spot(k), six);
            }
            var m = ChunkMesher.Build(map, Home).Opaque;
            for (int k = 0; k < part.Count; k++)
            {
                bool shape = Shapes.Is(part[k]);
                var p = Spot(k);
                int seen = 0;
                for (int f = 0; f < 6; f++) seen += Check(m, f, six[f], p.X, p.Y - 32, p.Z, BlockRegistry.Get(part[k]).Name, whole: !shape);
                Assert.True(seen >= 20, $"{BlockRegistry.Get(part[k]).Name}: {seen} Ecken");
            }
        }
    }

    [Test]
    public static void ChiseledFacesFollowTheShape()
    {
        var map = Air();
        var at = new BlockPos(5, 40, 5);
        map.SetBlock(at, Chiseled.Of(BlockIds.Limestone));
        var bits = Chiseled.Full();
        Chiseled.Carve(bits, 15, 15, 15, 8);
        map.SetShape(at, bits);
        map.SetOverlays(at, Six(0, Entry("bison", 0, Overlays.Charcoal)));
        var m = ChunkMesher.Build(map, Home).Opaque;
        Assert.True(Check(m, 0, Entry("bison", 0, Overlays.Charcoal), 5, 8, 5, "gemeißelt") >= 8, "die vordere Fläche und die im Ausschnitt");
        Assert.True(Enumerable.Range(0, m.VertexCount).All(i => m.Normals[i * 3] > 0.5f || i >= m.Covers.Count || m.Covers[i] == 0), "die anderen Seiten bleiben leer");
    }

    [Test]
    public static void OnlyReliefsGrowTheMesh()
    {
        var map = Air();
        for (int x = 4; x < 12; x++) for (int y = 36; y < 40; y++) map.SetBlock(new BlockPos(x, y, 5), BlockIds.Stone);
        int bare = ChunkMesher.Build(map, Home).Opaque.VertexCount;
        for (int x = 4; x < 12; x++) for (int y = 36; y < 40; y++) map.SetOverlays(new BlockPos(x, y, 5), [.. Enumerable.Repeat(Entry("moss"), 6)]);
        Assert.Equal(bare, ChunkMesher.Build(map, Home).Opaque.VertexCount, "Moos ringsum kostet keine einzige Ecke");
        map.SetOverlays(new BlockPos(6, 38, 5), Six(4, Entry("relief_sun")));
        var near = ChunkMesher.Build(map, Home).Opaque;
        int faces = ChunkMesher.ReliefFaces(Overlays.ByKey("relief_sun").First);
        Assert.Equal(bare + faces * 4, near.VertexCount, "ein Relief steht aus der Wand");
        float most = Enumerable.Range(0, near.VertexCount).Max(i => near.Positions[i * 3 + 2]);
        Assert.True(most > 6.05f && most < 6.09f, $"flach: {most - 6:0.000} Blöcke");
        for (int image = 1; image <= Overlays.ImageCount; image++)
            if (Overlays.LookOf(image).Group == OverlayGroup.Relief) Assert.True(ChunkMesher.ReliefFaces(image) is > 0 and < 700, $"{Overlays.LookOf(image).Key}: {ChunkMesher.ReliefFaces(image)} Flächen");
    }

    [Test]
    public static void BigPicturesHangTogether()
    {
        var look = Overlays.ByKey("bison");
        var at = new BlockPos(10, 40, 10);
        for (int face = 0; face < 6; face++)
        for (int yaw = 0; yaw < 4; yaw++)
        {
            int turn = Overlays.TurnFor(face, yaw);
            var cells = Overlays.Layout(look, at, face, turn, Overlays.Chalk).ToList();
            Assert.True(cells.Count == 6 && cells.Select(c => c.Pos).Distinct().Count() == 6 && cells.Any(c => c.Pos == at), $"Seite {face}");
            // gleiche Bildkoordinate an der gemeinsamen Kante: rechts von Feld (c, r) liegt Feld (c+1, r)
            var (right, down) = Overlays.Steps(face, turn);
            for (int r = 0; r < 2; r++)
            for (int c = 0; c < 2; c++)
                Assert.True(cells[r * 3 + c + 1].Pos == cells[r * 3 + c].Pos.Offset(right.X, right.Y, right.Z), "nach rechts");
            Assert.True(cells[3].Pos == cells[0].Pos.Offset(down.X, down.Y, down.Z), "nach unten");
            if (face is not (2 or 3)) Assert.True(down == new BlockPos(0, -1, 0), "an der Wand steht das Bild aufrecht");
            var (ox, oy, oz) = Overlays.Out(face);
            // Rechts × oben = nach außen: Das Bild ist nicht gespiegelt
            var up = new BlockPos(-down.X, -down.Y, -down.Z);
            Assert.True((right.Y * up.Z - right.Z * up.Y, right.Z * up.X - right.X * up.Z, right.X * up.Y - right.Y * up.X) == (ox, oy, oz), $"Seite {face}: seitenrichtig");
        }
    }

    [Test]
    public static void TilesAreDrawn()
    {
        foreach (var look in Overlays.Looks)
            for (int i = 0; i < look.Images; i++)
            {
                var tile = TextureAtlas.BuildTileRgba(Overlays.Tile(look.First + i));
                int shown = Enumerable.Range(0, tile.Length / 4).Count(k => tile[k * 4 + 3] > 60);
                Assert.True(shown > (look.Cells > 1 || look.Group is OverlayGroup.Relief or OverlayGroup.Tracks ? 8 : 40), $"{look.Key}, Bild {i}: {shown} Bildpunkte");
            }
        foreach (ushort id in OverlayItems.Ids)
        {
            var tile = TextureAtlas.BuildTileRgba(ItemRegistry.Get(id).Tile);
            Assert.True(tile.Where((_, k) => k % 4 == 3).All(a => a == 255), $"{ItemRegistry.Get(id).Name}: die Haut des Körpers deckt");
        }
        for (int p = 0; p < CarvedLogs.Patterns; p++)
            Assert.True(TextureAtlas.BuildTileRgba(CarvedLogs.PatternTile(p)).Where((_, k) => k % 4 == 3).Count(a => a > 40) > 100, CarvedLogs.Names[p].Name);
    }

    [Test]
    public static void EverythingCanBeMade()
    {
        foreach (ushort id in OverlayItems.Ids)
        {
            if (id == OverlayItems.Moss) // Moos hebt man mit Messer oder Schaufel vom Moosboden ab, mit der bloßen Hand gibt er nur Erde
            {
                foreach (var kind in new[] { ToolKind.Knife, ToolKind.Shovel, ToolKind.None })
                {
                    var tool = kind == ToolKind.None ? null : ItemRegistry.Tool(ItemRegistry.All.First(i => i.Tool?.Kind == kind).Id);
                    var drops = BlockDrops.Roll(BlockIds.MossGround, tool, new Random(1));
                    Assert.Equal(tool is null ? 0 : OverlayItems.MossPerBlock, drops.Where(d => d.Id == id).Sum(d => d.Count), $"Moos vom Moosboden mit {kind}");
                    Assert.True(drops.Any(d => Soil.IsDirt(d.Id)), $"die Erde gibt es immer, auch mit {kind}");
                }
            }
            else Assert.True(Recipes.All.Any(r => r.Output.Id == id), $"{ItemRegistry.Get(id).Name} lässt sich herstellen");
            Assert.True(!string.IsNullOrEmpty(OverlayItems.Help(id)), $"{ItemRegistry.Get(id).Name}: erklärt");
        }
        foreach (var r in Recipes.All.Where(r => r.Id is >= OverlayItems.FirstRecipe and < OverlayItems.FirstRecipe + 500))
            Assert.True(OverlayItems.Is(r.Output.Id), $"Rezept {r.Id}");
        Assert.Equal(CarvedLogs.Items.Count(), ItemCatalog.Listed.Count(i => CarvedLogs.Is(i.Id)), "geschnitzte Stämme: je Holz und Muster ein Eintrag");
        foreach (ushort id in CarvedLogs.Items) Assert.True(ContentPacks.Owner(id)?.Id == ContentId.Timberwork, BlockRegistry.Get(id).Name);
    }

    [Test]
    public static void PeeledLogsTakeEveryPattern()
    {
        for (int wood = 0; wood < LaidLogs.WoodCount; wood++)
        for (int axis = 0; axis < 3; axis++)
        for (int p = 0; p < CarvedLogs.Patterns; p++)
        {
            ushort peeled = LaidLogs.Laid(LaidLogs.PeeledItems[wood], axis);
            Assert.True(CarvedLogs.CanCarve(peeled), BlockRegistry.Get(peeled).Name);
            ushort carved = CarvedLogs.Carved(peeled, p);
            Assert.True(CarvedLogs.Is(carved) && CarvedLogs.WoodOf(carved) == wood && CarvedLogs.PatternOf(carved) == p && CarvedLogs.AxisOf(carved) == LaidLogs.AxisOf(peeled), $"{BlockRegistry.Get(peeled).Name}, {p}");
            Assert.True(CarvedLogs.Carved(carved, (p + 1) % CarvedLogs.Patterns) == CarvedLogs.Id(wood, (p + 1) % CarvedLogs.Patterns, axis), "noch einmal anders");
        }
        // im Netz: vier Seiten mit Muster, zwei Enden mit Jahresringen
        for (int axis = 0; axis < 3; axis++)
        {
            var map = Air();
            map.SetBlock(new BlockPos(5, 40, 5), CarvedLogs.Id(3, 4, axis));
            var m = ChunkMesher.Build(map, Home).Opaque;
            Assert.Equal(16, m.Covers.Count(c => c == CarvedLogs.PatternTile(4)), "vier Seiten geschnitzt");
        }
    }

    // ---------------- Weltentstehung ----------------

    [Test]
    public static void RuinsGrowMossAndRust()
    {
        var found = new Dictionary<OverlayGroup, int>();
        int faces = 0, taken = 0;
        foreach (var def in StructureRegistry.All)
        {
            var gen = new TerrainGenerator(1234) { StructureDefs = [def] };
            var plan = StructurePlan.Create(gen, def, 300, 300, 1);
            var again = StructurePlan.Create(new TerrainGenerator(1234) { StructureDefs = [def] }, def, 300, 300, 1);
            Assert.True(plan.Walls.Count == again.Walls.Count && plan.Walls.All(w => again.Walls.TryGetValue(w.Key, out var six) && six.SequenceEqual(w.Value)), $"{def.Key}: aus der Startzahl, immer gleich");
            var blocks = plan.Build().Blocks;
            foreach (var (p, six) in plan.Walls)
                for (int f = 0; f < 6; f++)
                {
                    if (six[f] == 0) continue;
                    Assert.True(Overlays.IsEntry(six[f]) && Overlays.Holds(blocks[p], six[f]), $"{def.Key}: hält an {BlockRegistry.Get(blocks[p]).Name}");
                    var group = Overlays.LookOf(six[f]).Group;
                    found[group] = found.GetValueOrDefault(group) + 1;
                    taken++;
                }
            foreach (var (p, id) in blocks)
                if (id != BlockIds.Air && Overlays.TakesPaint(id))
                    for (int f = 0; f < 6; f++)
                    {
                        var (x, y, z) = Overlays.Out(f);
                        if (blocks.TryGetValue(p.Offset(x, y, z), out ushort n) && n == BlockIds.Air) faces++;
                    }
        }
        Console.WriteLine($"  Ruinen: {taken} Auflagen auf rund {faces} freien Flächen: {string.Join(", ", found.OrderByDescending(f => f.Value).Select(f => $"{f.Key} {f.Value}"))}");
        foreach (var need in (OverlayGroup[])[OverlayGroup.Growth, OverlayGroup.Rust, OverlayGroup.Plaster, OverlayGroup.Paper, OverlayGroup.Scribble, OverlayGroup.Dirt]) Assert.True(found.GetValueOrDefault(need) > 0, $"{need} kommt vor");
        Assert.True(taken < faces * 0.45, "sparsam: die meisten Wände bleiben blank");
    }

    [Test]
    public static void ChunksCarryTheRuinWalls()
    {
        var def = StructureRegistry.All.First(d => d.Epoch >= Epoch.Iron);
        Chunk Make(ChunkPos p, out StructurePlan plan)
        {
            var gen = new TerrainGenerator(77) { StructureDefs = [def] };
            plan = StructurePlan.Create(gen, def, 100, 100);
            var c = new Chunk(p);
            plan.Apply(c);
            plan.DressWalls(c);
            return c;
        }
        Make(default, out var any);
        var spot = any.Walls.First();
        var a = Make(spot.Key.Chunk, out _);
        var b = Make(spot.Key.Chunk, out _);
        const int m = WorldConstants.ChunkMask;
        Assert.True(a.OverlaysAt(spot.Key.X & m, spot.Key.Y & m, spot.Key.Z & m) is { } six && six.SequenceEqual(spot.Value), "im Chunk angekommen");
        Assert.True(a.Serialize().SequenceEqual(b.Serialize()), "zweimal derselbe Chunk");
        Assert.True(a.AllOverlays!.All(o => o.Value.All(e => e == 0 || Overlays.Holds(a.Get(o.Key & 31, o.Key >> 10, o.Key >> 5 & 31), e))), "alles hat Halt");
    }

    [Test]
    public static void CavesAreRarelyPainted()
    {
        var gen = new TerrainGenerator(4711);
        int painted = 0, chunks = 0, big = 0;
        Chunk? first = null;
        for (int cz = 0; cz < 20; cz++)
        for (int cx = 0; cx < 20; cx++)
        for (int cy = 0; cy < 3; cy++)
        {
            var c = gen.Generate(new ChunkPos(cx, cy, cz));
            chunks++;
            var drawn = c.AllOverlays?.SelectMany(o => o.Value.Select((e, f) => (o.Key, Entry: e, Face: f))).Where(o => o.Entry != 0 && Overlays.LookOf(o.Entry).Group == OverlayGroup.Cave && BlockRegistry.IsRock(c.Get(o.Key & 31, o.Key >> 10, o.Key >> 5 & 31))).ToList();
            if (drawn is null || drawn.Count < 2) continue;
            painted++;
            first ??= c;
            if (drawn.Any(d => Overlays.LookOf(d.Entry).Cells > 1)) big++;
            foreach (var (key, entry, face) in drawn)
            {
                var (x, y, z) = Overlays.Out(face);
                int lx = (key & 31) + x, ly = (key >> 10) + y, lz = (key >> 5 & 31) + z;
                Assert.True(face is not (2 or 3) && (uint)lx < 32 && (uint)lz < 32 && c.Get(lx, ly, lz) == BlockIds.Air, "an der Wand, davor ist Luft");
            }
        }
        Console.WriteLine($"  Höhlenmalerei: {painted} bemalte Wände in {chunks} Chunks (640 × 640 Blöcke), davon {big} mit großem Tier");
        Assert.True(painted is > 0 and < 40, $"selten, aber es gibt sie: {painted}");
        Assert.Equal(painted, big, "in der Mitte steht immer ein großes Bild");
        Assert.True(new TerrainGenerator(4711).Generate(first!.Pos).Serialize().SequenceEqual(first.Serialize()), "immer dieselbe");
    }

    // ---------------- Rechenzeit ----------------

    [Test]
    public static void MeshingStaysFast()
    {
        // Ein hügeliger Chunk aus Fels und Erde, einmal blank, einmal mit 400 Auflagen (mehr als in jeder Ruine), abwechselnd gemessen
        ChunkMap Hills(bool dressed)
        {
            var map = Air();
            for (int z = -8; z < 40; z++)
            for (int x = -8; x < 40; x++)
                for (int y = 20, top = 44 + (int)(MathF.Sin(x * 0.5f) * 4 + MathF.Cos(z * 0.4f) * 5); y < top; y++) map.SetBlock(new BlockPos(x, y, z), y > top - 3 ? BlockIds.Dirt : BlockIds.Stone);
            int n = 0;
            for (int z = 0; dressed && z < 32; z++)
            for (int x = 0; x < 32; x++)
            for (int y = 32; y < 63 && n < 400; y++)
                if (map.GetBlock(new BlockPos(x, y, z)) != BlockIds.Air && map.GetBlock(new BlockPos(x, y + 1, z)) == BlockIds.Air) { map.SetOverlays(new BlockPos(x, y, z), [.. Enumerable.Repeat(Entry("moss_spotty"), 6)]); n++; }
            return map;
        }
        ChunkMap bare = Hills(false), full = Hills(true);
        double Time(ChunkMap map)
        {
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 6; i++) ChunkMesher.Build(map, Home);
            return clock.Elapsed.TotalMilliseconds / 6;
        }
        Time(bare); Time(full);
        double a = double.MaxValue, b = double.MaxValue;
        for (int round = 0; round < 12; round++) (a, b) = (System.Math.Min(a, Time(bare)), System.Math.Min(b, Time(full)));
        Assert.Equal(ChunkMesher.Build(bare, Home).Opaque.VertexCount, ChunkMesher.Build(full, Home).Opaque.VertexCount, "gleich viele Ecken");
        Console.WriteLine($"  Meshen: blank {a:0.00} ms, mit 400 belegten Blöcken {b:0.00} ms");
        Assert.True(b < a * 1.35 + 0.3, $"{b:0.00} ms statt {a:0.00} ms");
    }
}

/// <summary>Auflagen im laufenden Spiel: anbringen, malen, abkratzen, abbauen, Reliefs, Schnitzen, über das Netz und im Spielstand.</summary>
public static class WallOverlayServerTests
{
    private const int West = 1, Top = 2;

    private static Rig Wall(ushort block)
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-1, 7) from z in Enumerable.Range(-3, 8) select (rig.At(x, -1, z), BlockIds.Stone),
            .. from y in Enumerable.Range(0, 3) from z in Enumerable.Range(-2, 5) select (rig.At(3, y, z), block)]);
        return rig;
    }

    private static ushort On(Rig rig, BlockPos p, int face) => rig.Client.World.OverlayAt(p, face);

    private static void Put(Rig rig, BlockPos p, int face, string look) => rig.Client.SendContent(new OverlayPutMsg(p, (byte)face, (ushort)Overlays.ByKey(look).Number));

    private static void Quiet(Rig rig, Func<bool> stays, string what)
    {
        for (int i = 0; i < 25; i++) { rig.Pump(); Thread.Sleep(10); }
        Assert.True(stays(), what);
    }

    [Test]
    public static void MossIsLaidScrapedAndLaidAgain()
    {
        using var rig = Wall(BlockIds.Stone);
        rig.Hold(OverlayItems.Moss, 3);
        var p = rig.At(3, 1);
        Put(rig, p, West, "moss");
        Assert.Eventually(() => On(rig, p, West) != 0, rig.Pump, "das Moos sitzt auf der Seite");
        Assert.True(Overlays.LookOf(On(rig, p, West)).Key == "moss" && rig.Block(p) == BlockIds.Stone && rig.Block(rig.At(2, 1)) == BlockIds.Air, "der Stein bleibt, der Platz davor ist frei");
        Assert.Eventually(() => rig.Total(OverlayItems.Moss) == 2, rig.Pump, "ein Polster verbraucht");
        Put(rig, p, West, "moss_spotty");
        Quiet(rig, () => rig.Total(OverlayItems.Moss) == 2 && Overlays.LookOf(On(rig, p, West)).Key == "moss", "je Seite nur eine Auflage");
        // davor passt ein Möbel
        rig.Build((rig.At(2, 1), BlockIds.Chest));
        Assert.True(On(rig, p, West) != 0, "auch hinter einer Truhe");
        rig.Build((rig.At(2, 1), BlockIds.Air));

        rig.Client.SendContent(new OverlayScrapeMsg(p, West));
        Quiet(rig, () => On(rig, p, West) != 0, "mit dem Moos in der Hand kratzt man nichts ab");
        rig.Server.SetSlotForTest("Anna", 0, new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Knife), 1));
        Assert.Eventually(() => rig.Client.Inventory[0].Id == Metals.Tool(Metal.Copper, MetalTool.Knife), rig.Pump, "Messer");
        rig.Client.SendContent(new OverlayScrapeMsg(p, West));
        Assert.Eventually(() => On(rig, p, West) == 0, rig.Pump, "abgekratzt");
        Assert.Eventually(() => rig.Total(OverlayItems.Moss) >= 1, rig.Pump, "und wieder in der Hand");
    }

    [Test]
    public static void PaintingsNeedRoomAndWipeOff()
    {
        using var rig = Wall(BlockIds.Planks);
        rig.Hold(ItemIds.Charcoal, 8);
        var p = rig.At(3, 0);
        Put(rig, p, West, "bison");
        Assert.Eventually(() => Enumerable.Range(0, 2).All(y => Enumerable.Range(-1, 3).All(z => On(rig, rig.At(3, y, z), West) != 0)), rig.Pump, "drei breit und zwei hoch");
        Assert.True(Overlays.HueOf(On(rig, p, West)) == Overlays.Charcoal, "in Schwarz");
        Assert.True(rig.Total(ItemIds.Charcoal) >= 7, "fast nichts verbraucht");
        Put(rig, rig.At(3, 2, 2), West, "mammoth");
        Quiet(rig, () => On(rig, rig.At(3, 2, 2), West) == 0, "wo kein Platz ist, bleibt die Wand leer");
        rig.Build((rig.At(4, 0, -3), BlockIds.Dirt));
        Put(rig, rig.At(4, 0, -3), West, "fish");
        Quiet(rig, () => On(rig, rig.At(4, 0, -3), West) == 0, "auf Erde malt man nicht");

        rig.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
        rig.Client.SendContent(new OverlayScrapeMsg(p, West));
        Assert.Eventually(() => On(rig, p, West) == 0, rig.Pump, "mit der Hand weggewischt");
        Assert.True(On(rig, rig.At(3, 1, 0), West) != 0, "Feld für Feld");
        // fällt der Block, ist das Bild dort weg, ohne eigene Nachricht
        rig.Build((rig.At(3, 1, 0), BlockIds.Air));
        Assert.Eventually(() => rig.Block(rig.At(3, 1, 0)) == BlockIds.Air && On(rig, rig.At(3, 1, 0), West) == 0, rig.Pump, "mit dem Block verschwunden");
        rig.Build((rig.At(3, 1, 0), BlockIds.Planks));
        Assert.True(On(rig, rig.At(3, 1, 0), West) == 0 && On(rig, rig.At(3, 1, 1), West) != 0, "das neue Brett ist blank, das daneben nicht");
    }

    [Test]
    public static void ReliefsNeedHammerAndStone()
    {
        using var rig = Wall(BlockIds.Granite);
        ushort chisel = Chisels.Of(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
        rig.Hold(chisel, 1);
        var p = rig.At(3, 1);
        Put(rig, p, West, "relief_sun");
        Quiet(rig, () => On(rig, p, West) == 0, "ohne Hammer nichts");
        rig.Server.SetOffHandForTest("Anna", new ItemStack(hammer, 1));
        Assert.Eventually(() => rig.Client.OffHand.Id == hammer, rig.Pump, "Hammer");
        Put(rig, p, West, "relief_sun");
        Assert.Eventually(() => On(rig, p, West) != 0, rig.Pump, "ein Relief im Granit");
        rig.Build((rig.At(3, 2), BlockIds.Planks));
        Put(rig, rig.At(3, 2), West, "relief_sun");
        Quiet(rig, () => On(rig, rig.At(3, 2), West) == 0, "nicht in Holz");
        rig.Client.SendContent(new OverlayScrapeMsg(p, West));
        Assert.Eventually(() => On(rig, p, West) == 0, rig.Pump, "wieder geglättet");
    }

    [Test]
    public static void KnifeCarvesPeeledLogs()
    {
        using var rig = Wall(BlockIds.Stone);
        ushort peeled = LaidLogs.PeeledItems[2];
        rig.Build((rig.At(2), peeled));
        rig.Client.SendContent(new CarveLogMsg(rig.At(2), 4));
        Quiet(rig, () => rig.Block(rig.At(2)) == peeled, "ohne Messer nicht");
        rig.Hold(Metals.Tool(Metal.Copper, MetalTool.Knife), 1);
        rig.Client.SendContent(new CarveLogMsg(rig.At(2), 4));
        Assert.Eventually(() => rig.Block(rig.At(2)) == CarvedLogs.Id(2, 4), rig.Pump, "geschnitzt");
        rig.Client.SendContent(new CarveLogMsg(rig.At(2), 6));
        Assert.Eventually(() => rig.Block(rig.At(2)) == CarvedLogs.Id(2, 6), rig.Pump, "und noch einmal anders");
        // gesetzt richtet er sich nach der angeklickten Seite wie jeder Stamm
        rig.Hold(CarvedLogs.Id(2, 6), 2);
        rig.Place(rig.At(1), Top, CarvedLogs.Id(2, 6), "auf dem Boden stehend");
        rig.Client.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 0.5), -MathF.PI / 2, 0, sneak: true);
        rig.Place(rig.At(1, 0, 2), Top, CarvedLogs.Id(2, 6, LaidLogs.AlongX), "mit Umschalt liegend");
    }

    [Test]
    public static void OthersSeeItAndTheSaveKeepsIt()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos p, far;
            ushort entry;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                using var bert = GameClient.Connect("127.0.0.1", server.Port, "Bert", TimeSpan.FromSeconds(10));
                void Pump() { anna.Poll(_ => { }); bert.Poll(_ => { }); }
                p = MechanicsTests.Area(anna, Pump).Offset(2, 1, 2);
                far = p.Offset(0, 1, 0);
                Assert.Eventually(() => bert.World.HasChunk(p.Chunk), Pump, "Bert sieht die Stelle");
                server.SetBlocks([(p, BlockIds.Stone), (far, BlockIds.Stone)]);
                Assert.Eventually(() => bert.World.GetBlock(far) == BlockIds.Stone, Pump, "Steine");
                server.SetOverlayForTest(p, West, "tally", Overlays.Chalk);
                server.SetOverlayForTest(far, 4, "moss");
                Assert.Eventually(() => bert.World.OverlayAt(p, West) != 0 && bert.World.OverlayAt(far, 4) != 0, Pump, "auch Bert sieht es");
                Assert.True(anna.World.OverlayAt(p, West) == bert.World.OverlayAt(p, West), "beide dasselbe");
                entry = bert.World.OverlayAt(p, West);
                // Wer später kommt, bekommt es mit dem Chunk
                using var clara = GameClient.Connect("127.0.0.1", server.Port, "Clara", TimeSpan.FromSeconds(10));
                Assert.Eventually(() => clara.World.OverlayAt(p, West) == entry, () => { Pump(); clara.Poll(_ => { }); }, "Clara auch");
                server.SetBlocks([(far, BlockIds.Air)]);
                Assert.Eventually(() => bert.World.OverlayAt(far, 4) == 0 && clara.World.OverlayAt(far, 4) == 0, () => { Pump(); clara.Poll(_ => { }); }, "fällt der Block, ist es bei allen weg");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                Assert.Eventually(() => anna.World.OverlayAt(p, West) == entry && anna.World.GetBlock(p) == BlockIds.Stone, () => anna.Poll(_ => { }), "nach dem Neustart noch da");
                Assert.True(anna.World.OverlayAt(far, 4) == 0, "das andere bleibt weg");
            }
        }
        finally { try { Directory.Delete(dir, recursive: true); } catch { /* egal */ } }
    }

    [Test]
    public static void BadMessagesAreRefused()
    {
        ContentMsg Round(ContentMsg m)
        {
            using var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) m.Write(w);
            stream.Position = 0;
            using var r = new BinaryReader(stream);
            Assert.Equal((byte)ContentId.Timberwork, r.ReadByte(), "Paket");
            return ContentPacks.Of(ContentId.Timberwork).ReadMessage(r.ReadByte(), r)!;
        }
        var p = new BlockPos(-5, 70, 12345);
        ushort[] six = [Overlays.Entry(3, 1), 0, 0, Overlays.Entry(Overlays.ImageCount, 3, 15), 0, 0];
        Assert.True(Round(new OverlayMsg(p, six)) is OverlayMsg a && a.Pos == p && a.Sides!.SequenceEqual(six), "sechs Seiten");
        Assert.True(Round(new OverlayMsg(p, null)) is OverlayMsg { Sides: null }, "keine mehr");
        Assert.Equal(new OverlayPutMsg(p, 4, 77), Round(new OverlayPutMsg(p, 4, 77)), "anbringen");
        Assert.Equal(new OverlayScrapeMsg(p, 2), Round(new OverlayScrapeMsg(p, 2)), "abkratzen");
        Assert.Equal(new CarveLogMsg(p, 9), Round(new CarveLogMsg(p, 9)), "schnitzen");
        bool refused = false;
        try { Round(new OverlayMsg(p, [1000, 0, 0, 0, 0, 0])); } catch (InvalidDataException) { refused = true; }
        Assert.True(refused, "ein Bild, das es nicht gibt");
        using var rig = Wall(BlockIds.Stone);
        rig.Hold(OverlayItems.Moss, 2);
        rig.Client.SendContent(new OverlayPutMsg(rig.At(3, 1), 9, 0));
        rig.Client.SendContent(new OverlayPutMsg(rig.At(3, 1), West, 60000));
        Put(rig, rig.At(3, 1), West, "bison"); // damit malt man nicht
        rig.Client.SendContent(new OverlayPutMsg(rig.At(40, 1), West, 0));
        rig.Client.SendContent(new CarveLogMsg(rig.At(3, 1), 200));
        Quiet(rig, () => On(rig, rig.At(3, 1), West) == 0 && rig.Total(OverlayItems.Moss) == 2, "nichts davon geschieht");
    }
}
