using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Schornsteinblöcke (<see cref="Shapes.IsChimney"/>): Baustoffe, Rezepte, Halt, Bild. Ob sie ziehen, prüfen die <see cref="FlueTests"/>.</summary>
public static class ChimneyTests
{
    private static readonly int Brick = System.Array.FindIndex(Shapes.Materials, m => m.Block == BlockIds.BrickWall);

    [Test]
    public static void OnlyMasonryAndStoneMakeOne()
    {
        for (int m = 0; m < Shapes.Materials.Length; m++)
        {
            var (block, name) = Shapes.Materials[m];
            ushort id = Shapes.Chimney(m);
            // ein Weg ist kein Mauerwerk; die Baustoffe des zweiten Formenbereichs (Schindeln, Bruchstein, Glas) haben keinen
            bool stone = m < Shapes.FirstCount && !Trees.IsPlanks(block) && block != BlockIds.StainlessWall && block != Paths.Stone;
            Assert.True(Shapes.IsChimney(id) == stone && BlockRegistry.Exists(id) == stone && Shapes.ChimneyMaterials.Contains(m) == stone, $"{name}: Schornstein {stone}");
            Assert.True(!BlockRegistry.Exists((ushort)(id + 1)), $"{name}: die letzte Kennung bleibt frei");
            if (!stone) continue;
            BlockDef def = BlockRegistry.Get(id), full = BlockRegistry.Get(block);
            Assert.True(full.Material is BlockMaterial.Stone or BlockMaterial.Soil, $"{name}: gemauert, Stein oder Erde, mit Spitzhacke oder Schaufel abzubauen");
            Assert.True(!Shapes.IsStair(id) && !Shapes.IsSlab(id) && Shapes.MaterialOf(id) == block && def.Drop == id && Built.ItemOf(id) == id, $"{def.Name}: weder Treppe noch Halbblock, gibt sich selbst");
            Assert.True(def.Name == "Schornstein aus " + name && def.Material == full.Material && def.NeedsTool == full.NeedsTool && def.MinTier == full.MinTier && def.Hardness == full.Hardness, $"{def.Name}: Abbau wie {full.Name}");
            Assert.Equal(Core.Audio.Sounds.Ground(block), Core.Audio.Sounds.Ground(id), $"{def.Name}: klingt wie {full.Name}");
            Assert.True(Blazes.BurnSeconds(id) == 0 && Rooms.IsWall(id) && Rooms.IsCooling(id) == Rooms.IsCooling(block), $"{def.Name}: brennt nicht, hält den Raum dicht");
            Assert.True(Core.Time.Weather.StopsRain(id) && !Core.Time.Weather.HoldsSnow(id), $"{def.Name}: darunter ist es trocken, auf dem Loch bleibt kein Schnee liegen");
            Assert.True(MapPaletteKnows(id), $"{def.Name}: hat eine Farbe auf der Karte");
        }
        // Die Liste wächst nur hinten: Bis zum polierten Tuff bleiben es genau diese 40, keiner fällt weg und keiner rutscht dazwischen
        int tuff = System.Array.FindIndex(Shapes.Materials, m => m.Name == "poliertem Tuff");
        Assert.Equal(40, Shapes.ChimneyMaterials.Count(m => m <= tuff), "Baustoffe bis zum polierten Tuff");
        Assert.Equal(46, Shapes.ChimneyMaterials.Length, "Baustoffe mit den sechs farbigen Ziegeln");
        static bool MapPaletteKnows(ushort id) => Core.Maps.MapPalette.BaseColor(id) != 0;
    }

    [Test]
    public static void SixGiveSixAndBack()
    {
        var grid = new ItemStack[Recipes.GridSize];
        foreach (int m in Shapes.ChimneyMaterials)
        {
            ushort block = Shapes.Materials[m].Block, chimney = Shapes.Chimney(m);
            string name = Shapes.Materials[m].Name;
            foreach (var (made, input, amount) in new[] { (chimney, block, 6), (block, chimney, 1) })
            {
                var r = Recipes.All.Single(x => x.Exact && x.Output.Id == made && x.Inputs[0] == input);
                Assert.True(r.Inputs.Length == amount && r.Inputs.All(i => i == input) && r.Output.Count == amount && r.Amounts is null, $"{name}: {amount} zu {amount}");
                Assert.Equal(made == block ? ToolKind.None : ShapeItems.ToolOf(block), r.Tool, $"{name}: Werkzeug");
                Assert.True(r.Id is >= 2900 and < 2900 + 2 * Shapes.MaterialLimit, "Rezeptnummer im eigenen Bereich");
                System.Array.Fill(grid, ItemStack.Empty);
                for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(input, 1);
                if (r.ToolCell >= 0) grid[r.ToolCell] = new ItemStack(Recipes.ExampleTool(r.Tool), 1);
                Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? 0, $"{name}: das Raster gibt {ItemRegistry.Get(made).Name}");
            }
        }
        Recipes.CheckDistinct();
        Assert.True(CraftBook.CanMake(Shapes.Chimney(Brick)) && !CraftBook.All.Any(r => r.Needs.Any(n => n.Variants.Any(Shapes.IsChimney))), "der Fertiger mauert Schornsteine und reißt keine ab");
    }

    [Test]
    public static void OneEntryStandsForAll()
    {
        ushort first = Shapes.Chimney(Shapes.ChimneyMaterials[0]);
        Assert.Equal(1, ItemCatalog.Listed.Count(d => Shapes.IsChimney(d.Id)), "ein Eintrag in der Liste");
        Assert.True(Core.Help.Lexicon.Find(Core.Help.Lexicon.ItemPageId(first)) is { Title: "Schornstein" } page && page.About.Count == Shapes.ChimneyMaterials.Length, "eine Seite für alle");
        foreach (int m in Shapes.ChimneyMaterials)
        {
            ushort id = Shapes.Chimney(m);
            Assert.Equal(first, Core.Help.Lexicon.ItemFor(id), "jeder Schornstein in der Welt führt dorthin");
            Assert.Equal("guide:schornstein", Core.Help.Lexicon.HelpFor(id), "und die Hilfe zum Artikel");
            string name = BlockRegistry.Get(id).Name;
            Assert.True(ItemCatalog.Find(name).Any(d => d.Id == id) && Core.Help.Lexicon.Search(name).Any(p => p.Title == "Schornstein"), $"die Suche nach „{name}“ zeigt ihn");
            Assert.True(!BodyIcons.Image(id).AsSpan().SequenceEqual(BodyIcons.Image(Shapes.Materials[m].Block)), $"{name}: im Fach nicht wie der volle Block");
            var (x0, y0, z0, x1, y1, z1) = Bounds(Models.Item(id));
            Assert.True(x0 >= -0.5f && y0 >= -0.5f && z0 >= -0.5f && x1 <= 0.5f && y1 <= 0.5f && z1 <= 0.5f, $"{name}: in der Hand nicht größer als ein Block");
        }
        static (float, float, float, float, float, float) Bounds(MeshData m)
        {
            float At(int axis, bool max) => Enumerable.Range(0, m.VertexCount).Select(i => m.Positions[i * 3 + axis]).Aggregate(max ? MathF.Max : MathF.Min);
            return (At(0, false), At(1, false), At(2, false), At(0, true), At(1, true), At(2, true));
        }
    }

    /// <summary>An den Seiten hält alles, oben und unten nichts: Dort ist das Loch.</summary>
    [Test]
    public static void ThingsHoldOnItsSides()
    {
        var map = LightTests.Floor();
        var at = new BlockPos(5, 110, 5);
        ushort chimney = Shapes.Chimney(Brick);
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            map.SetBlock(at.Offset(dx, 0, dz), chimney);
            Assert.True(Lamps.Holds(map, at, Lamps.WallTorch(BlockIds.Torch, f)) && Ladders.Holds(map, at, LadderKind.Stick, f), $"Fackel und Leiter an der Seite {f}");
            map.SetBlock(at.Offset(dx, 0, dz), BlockIds.Air);
        }
        map.SetBlock(at.Offset(0, -1, 0), chimney);
        Assert.True(!Chiseled.Supports(map, at.Offset(0, -1, 0)), "auf der Mündung steht keine Fackel");
        map.SetBlock(at.Offset(0, -1, 0), BlockIds.Air);
        map.SetBlock(at.Offset(0, 1, 0), chimney);
        Assert.True(!Lamps.Holds(map, at, Lamps.Make(Lamps.Kinds.First(k => k.Ceiling), Mount.Ceiling)), "unter dem Loch hängt keine Lampe");
        var boxes = Bodies.Boxes(map, at.Offset(0, 1, 0), chimney);
        Assert.True(boxes is [{ X0: 0, Y0: 0, Z0: 0, X1: 16, Y1: 16, Z1: 16 }], "Körper wie ein voller Block, niemand fällt hinein");
    }

    [Test]
    public static void PlayersPlaceIt()
    {
        using var rig = new Rig();
        rig.Build((rig.At(1, -1), BlockIds.Stone));
        ushort chimney = Shapes.Chimney(Brick);
        rig.Hold(chimney, 4);
        for (int y = 0; y < 3; y++)
        {
            var p = rig.At(1, y);
            rig.Client.RequestPlace(p, 2, new PlaceSpot(8, 12, 8));
            Assert.Eventually(() => rig.Block(p) == chimney, rig.Pump, "auf dem Boden und aufeinander");
        }
        var beside = rig.At(1, 1).Offset(0, 0, 1);
        rig.Client.RequestPlace(beside, 4, new PlaceSpot(8, 12, 0));
        Assert.Eventually(() => rig.Block(beside) == chimney && rig.Client.Inventory[0].Count == 0, rig.Pump, "auch an eine Wand, immer senkrecht");
    }

    // ---------------- Rauch ----------------

    /// <summary>Unter einem ziehenden Schornstein steigt der Rauch aus der Mündung, sonst vom Feuer selbst.</summary>
    [Test]
    public static void SmokeEndsUnderTheRoof()
    {
        var fire = new BlockPos(9, 101, 9);
        const byte AllSides = 0b110011;
        FireSpot Spot(ChunkMap map, ushort burning = BlockIds.CampfireLit)
        {
            map.SetBlock(fire, burning);
            return Flames.Under(map, fire, Flames.Of(burning))[0];
        }
        ChunkMap Roofed(ushort roof, int height = 3)
        {
            var map = Empty();
            for (int x = 7; x <= 11; x++)
                for (int z = 7; z <= 11; z++) map.SetBlock(new BlockPos(x, 101 + height, z), roof);
            return map;
        }
        Assert.True(Spot(Empty()) == Flames.Of(BlockIds.CampfireLit)[0], "im Freien bleibt alles, wie es war");
        Assert.True(Spot(Roofed(BlockIds.Leaves)).Roof == 0, "Laub hält ihn nicht auf");
        Assert.True(Spot(Roofed(BlockIds.Stone, 14)).Roof == 14 && Spot(Roofed(BlockIds.Stone, 15)).Roof == 0, "gesucht wird so weit wie nach dem Schornstein");
        foreach (ushort roof in new[] { BlockIds.Stone, BlockIds.Planks, Glazing.Block, Shapes.Slab(0), Shapes.Chimney(Brick) })
            foreach (ushort burning in new[] { BlockIds.CampfireLit, BlockIds.CampfireEmbers, BlockIds.Torch, BlockIds.ForgeLit, BlockIds.BloomeryLit })
                Assert.True(Spot(Roofed(roof), burning) is { Roof: 3, Sides: AllSides }, $"{BlockRegistry.Get(burning).Key} unter {BlockRegistry.Get(roof).Key}: Decke drei Blöcke über dem Boden, ringsum Platz");
        Assert.True(Spot(Roofed(Shapes.Slab(0, 1))).Roof == 3.5f, "unter einem Halbblock an der oberen Hälfte ist mehr Platz");

        // Nische: hinten und an den Seiten Mauer, vorn (+Z) offen; eine geschlossene Tür ist auch Wand, eine offene nicht
        var niche = Roofed(BlockIds.Stone, 2);
        foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, -1) }) niche.SetBlock(fire.Offset(dx, 1, dz), BlockIds.BrickWall);
        Assert.True(Spot(niche) is { Roof: 2, Sides: 1 << 4 }, "aus der Nische zieht er nur nach vorn");
        niche.SetBlock(fire.Offset(0, 1, 1), Doors.Make(BlockIds.WoodDoor, 2, false, true));
        Assert.True(Spot(niche).Sides == 0, "geschlossene Tür");
        niche.SetBlock(fire.Offset(0, 1, 1), Doors.Make(BlockIds.WoodDoor, 2, true, true));
        Assert.True(Spot(niche).Sides == 1 << 4, "offene Tür");

        // übergreifendes Feuer an einer Wand sieht über sich nach, nicht über dem brennenden Block
        var wall = Empty();
        wall.SetBlock(fire.Offset(1, 0, 0), BlockIds.Planks);
        wall.SetBlock(fire.Offset(1, 2, 0), BlockIds.Stone);
        var blaze = new FireSpot(FireLook.Flame, 16, 0, 8, 15, 17, true) { Wall = (1, 0) };
        Assert.True(Flames.Under(wall, fire, [blaze])[0].Roof == 0, "über ihm ist frei");
        wall.SetBlock(fire.Offset(0, 2, 0), BlockIds.Stone);
        Assert.True(Flames.Under(wall, fire, [blaze])[0].Roof == 2, "jetzt nicht mehr");
    }

    [Test]
    public static void SmokeRisesFromTheMouth()
    {
        ushort chimney = Shapes.Chimney(Brick);
        var fire = new BlockPos(9, 101, 9);
        // Feuer unter einem Dach vier Blöcke darüber, im Dach der Schornstein
        ChunkMap Hearth(ushort burning, int roof = 4)
        {
            var map = Empty();
            for (int x = 6; x <= 12; x++)
                for (int z = 6; z <= 12; z++)
                    map.SetBlock(new BlockPos(x, 101 + roof, z), BlockIds.Stone);
            map.SetBlock(fire, burning);
            for (int y = 0; y < 3; y++) map.SetBlock(fire.Offset(0, roof + y, 0), chimney);
            return map;
        }
        SmokeWay? Way(ChunkMap map, BlockPos at) => Flames.FlueOver(map, at, Flames.Of(map.GetBlock(at)));

        var stove = Stoves.Lit(Stoves.Kinds.First(k => k.HasFire).First);
        foreach (ushort burning in new[] { BlockIds.CampfireLit, BlockIds.CampfireEmbers, BlockIds.ForgeLit, BlockIds.BloomeryLit, BlockIds.ClayOvenLit, stove })
        {
            string name = BlockRegistry.Get(burning).Key;
            var map = Hearth(burning);
            var way = new SmokeWay(fire.Offset(0, 4, 0), fire.Offset(0, 7, 0));
            Assert.True(Way(map, fire) == way, $"{name}: durch den Schornstein in der Decke ({Way(map, fire)})");
            var before = Flames.Of(burning);
            var after = Flames.Through(way, fire, burning, before);
            var plume = after[^1];
            Assert.True(plume is { Look: FireLook.Smoke, X: 8, Y: 7 * 16 - 3, Z: 8, Smoke: true } && plume.Plume == (float)RoomSmoke.Rate(burning) && after.Count(s => s.Plume > 0) == 1, $"{name}: eine Fahne an der Mündung");
            Assert.True(after.Where(s => s.Smoke && s.Plume == 0).All(s => s.Lift > 0 && s.Y / 16 + s.Height / 16 + s.Lift <= 4.001f), $"{name}: vom Feuer steigt der Rauch nur bis zum Zug");
            Assert.Equal(before.Count(s => s.Look != FireLook.Smoke), after.Count(s => s.Look != FireLook.Smoke), $"{name}: Flamme und Glut bleiben");

            map = Hearth(burning, 1);
            way = new SmokeWay(fire.Offset(0, 1, 0), fire.Offset(0, 4, 0));
            Assert.True(Way(map, fire) == way && Flames.Through(way, fire, burning, before).Count(s => s.Smoke && s.Lift == 0) == 1, $"{name}: ein Schornstein gleich darauf zieht auch");

            map = Hearth(burning);
            map.SetBlock(fire.Offset(0, 7, 0), BlockIds.Stone);
            Assert.True(Way(map, fire) is null, $"{name}: zugesetzt nicht");
        }
        Assert.True(Way(Hearth(BlockIds.Campfire), fire) is null && Way(Hearth(Stoves.Cold(stove)), fire) is null, "kalte Feuer rauchen nicht");
        Assert.True(Way(Hearth(BlockIds.Torch), fire) is null, "eine Fackel zieht keine Fahne");
        var beside = Empty();
        beside.SetBlock(fire, BlockIds.CampfireLit);
        beside.SetBlock(fire.Offset(1, 4, 0), chimney);
        Assert.True(Way(beside, fire) is null, "nur senkrecht über dem Feuer");

        // Koksofen: der Rauch kommt aus der Mitte seines Dachs, dort gehört der Schornstein hin
        var coke = Empty();
        var middle = fire.Offset(1, 0, 0);
        coke.SetBlock(fire, BlockIds.CokeOvenDoorLit);
        coke.SetBlock(middle.Offset(0, 1, 0), BlockIds.FireBrickWall);
        coke.SetBlock(middle.Offset(0, 2, 0), chimney);
        var top = Flames.CokeOvenSmoke(coke.GetBlock, fire)!.Value;
        Assert.True(Flames.FlueOver(coke, fire, [top with { Y = top.Y + Flames.CokeChimney }]) == new SmokeWay(middle.Offset(0, 2, 0), middle.Offset(0, 3, 0)), "auf dem Koksofen");
        // Hochofen: Sein Schacht zieht selbst, die Fahne steht an der Gicht
        var blast = Empty();
        blast.SetBlock(fire, BlockIds.BlastHearthLit);
        for (int y = 1; y <= 3; y++)
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) blast.SetBlock(fire.Offset(dx, y, dz), BlockIds.FireBrickWall);
        Assert.True(Flames.FlueOver(blast, fire, [Flames.BlastFurnaceTop(blast.GetBlock, fire)!.Value]) is { Mouth: var gout } && gout == fire.Offset(0, 4, 0), "Hochofen: an der Gicht");
    }

    // ---------------- Bild ----------------

    private static ChunkMap Empty()
    {
        var map = new ChunkMap();
        for (int c = 0; c < 9 * WorldConstants.ChunkColumnHeight; c++) map.PutChunk(new Chunk(new ChunkPos(c % 3 - 1, c / 9, c / 3 % 3 - 1), BlockIds.Air));
        return map;
    }

    private static MeshData Mesh(ChunkMap map) => ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;

    private static IEnumerable<(Vec3d Min, Vec3d Max, Vec3d Normal, float Sky)> Quads(MeshData m)
    {
        for (int q = 0; q < m.VertexCount / 4; q++)
        {
            var at = Enumerable.Range(q * 4, 4).Select(i => new Vec3d(m.Positions[i * 3], m.Positions[i * 3 + 1] + 96, m.Positions[i * 3 + 2])).ToArray();
            yield return (new(at.Min(p => p.X), at.Min(p => p.Y), at.Min(p => p.Z)), new(at.Max(p => p.X), at.Max(p => p.Y), at.Max(p => p.Z)),
                new(m.Normals[q * 12], m.Normals[q * 12 + 1], m.Normals[q * 12 + 2]), Enumerable.Range(q * 4, 4).Max(i => m.SkyLight[i]));
        }
    }

    [Test]
    public static void OnlyTheTopWearsACrown()
    {
        var at = new BlockPos(9, 105, 9);
        ushort chimney = Shapes.Chimney(Brick);
        double Widest(ChunkMap map, int y) => Quads(Mesh(map)).Where(q => q.Min.Y >= y && q.Max.Y <= y + 1).Max(q => q.Max.X - q.Min.X);
        var map = Empty();
        for (int y = 0; y < 3; y++) map.SetBlock(at.Offset(0, y, 0), chimney);
        Assert.True(Widest(map, 107) == 1.125 && Widest(map, 106) == 1 && Widest(map, 105) == 1, "nur der oberste steht vor");
        map.SetBlock(at.Offset(0, 3, 0), BlockIds.Stone);
        Assert.Equal(1.0, Widest(map, 107), "zugesetzt nicht");
        map.SetBlock(at.Offset(0, 3, 0), BlockIds.SnowLayer);
        Assert.Equal(1.125, Widest(map, 107), "unter Schnee schon");
        map.SetBlock(at.Offset(0, 3, 0), BlockIds.Air);

        // Neben etwas Festem bleibt er bündig, sonst lägen zwei Oberseiten in derselben Ebene übereinander und flimmerten
        foreach (var (dx, dz) in new[] { (1, 0), (0, 1), (1, 1), (-1, 1) })
            foreach (ushort beside in new[] { BlockIds.Stone, chimney, Shapes.Slab(Brick, 1) })
            {
                map.SetBlock(at.Offset(dx, 2, dz), beside);
                var tops = Quads(Mesh(map)).Where(q => q.Normal.Y > 0.5 && q.Min.Y == 108).ToList();
                foreach (var a in tops)
                    foreach (var b in tops)
                        if (a != b && Cell(a) != Cell(b))
                            Assert.True(System.Math.Min(a.Max.X, b.Max.X) - System.Math.Max(a.Min.X, b.Min.X) < 1e-6 || System.Math.Min(a.Max.Z, b.Max.Z) - System.Math.Max(a.Min.Z, b.Min.Z) < 1e-6,
                                $"Nachbar {BlockRegistry.Get(beside).Name} ({dx}, {dz}): Oberseiten überdecken sich");
                map.SetBlock(at.Offset(dx, 2, dz), BlockIds.Air);
            }
        static (double, double) Cell((Vec3d Min, Vec3d Max, Vec3d Normal, float Sky) q) => (System.Math.Floor((q.Min.X + q.Max.X) / 2), System.Math.Floor((q.Min.Z + q.Max.Z) / 2));
    }

    /// <summary>Durch das Loch sieht man, was darüber und darunter ist; das Licht nimmt nach unten ab und kommt nicht in den Raum.</summary>
    [Test]
    public static void TheBoreIsOpenAndDark()
    {
        var at = new BlockPos(9, 105, 9);
        ushort chimney = Shapes.Chimney(Brick);
        foreach (ushort end in new[] { BlockIds.Stone, Shapes.Slab(Brick), Shapes.Slab(Brick, 1), Shapes.Slab(Brick, 2), Shapes.Stair(Brick) })
        {
            var map = Empty();
            map.SetBlock(at, chimney);
            map.SetBlock(at.Offset(0, 1, 0), end);
            map.SetBlock(at.Offset(0, -1, 0), end);
            var quads = Quads(Mesh(map)).ToList();
            bool low = end == BlockIds.Stone || Shapes.FaceFull(end, 3), high = end == BlockIds.Stone || Shapes.FaceFull(end, 2);
            if (low) Assert.True(quads.Any(q => q.Normal.Y < -0.5 && q.Min.Y == 106 && q.Max.X - q.Min.X == 1), $"{BlockRegistry.Get(end).Key} darüber: durch das Loch ist seine Unterseite zu sehen");
            if (high) Assert.True(quads.Any(q => q.Normal.Y > 0.5 && q.Min.Y == 105 && q.Max.X - q.Min.X == 1), $"{BlockRegistry.Get(end).Key} darunter: seine Oberseite auch");
        }
        var shaft = Empty();
        for (int y = 0; y < 5; y++) shaft.SetBlock(at.Offset(0, y, 0), chimney);
        shaft.SetBlock(at.Offset(0, -1, 0), BlockIds.Stone);
        float last = 1;
        for (int y = 4; y >= 0; y--)
        {
            var walls = Quads(Mesh(shaft)).Where(q => q.Min.Y == 105 + y && q.Max.Y == 106 + y && q.Normal.Y == 0 && q.Min.X >= 9.25 && q.Max.X <= 9.75).ToList();
            Assert.Equal(4, walls.Count(w => w.Min.Z >= 9.25 && w.Max.Z <= 9.75), "vier rußige Wände");
            float sky = walls.Where(w => w.Min.Z >= 9.25 && w.Max.Z <= 9.75).Max(w => w.Sky);
            Assert.True(sky > 0 && (y == 4 || sky < last), $"Block {y}: nach unten dunkler ({sky})");
            last = sky;
        }
        // Eine geschlossene Stube wird durch den Zug nicht heller
        var room = Empty();
        for (int x = 5; x <= 13; x++)
            for (int z = 5; z <= 13; z++)
                for (int y = 100; y <= 104; y++)
                    if (x is 5 or 13 || z is 5 or 13 || y is 100 or 104) room.SetBlock(new BlockPos(x, y, z), BlockIds.Stone);
        room.SetBlock(new BlockPos(9, 104, 9), chimney);
        room.SetBlock(new BlockPos(9, 105, 9), chimney);
        Assert.Equal(0, LightRegion.At(room, 9, 103, 9).Sky, "unter dem Schornstein bleibt es dunkel");
    }
}
