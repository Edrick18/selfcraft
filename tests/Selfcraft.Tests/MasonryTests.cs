using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Bauen und Einrichten: Farben, gefärbtes Leinen, Quader, polierter Stein, Kalkputz und Fachwerk.</summary>
public static class MasonryTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static Recipe? Crafted(params ushort[] cells) => Recipes.Match([.. Enumerable.Range(0, 9).Select(i => i < cells.Length && cells[i] != 0 ? S(cells[i]) : ItemStack.Empty)]);

    [Test]
    public static void EverythingCanBeMadeAndLookedUp()
    {
        var recipes = Recipes.All.Where(r => r.Id is >= 2250 and < 2350).ToList();
        Assert.True(recipes.Count == 35 + 21 && recipes.All(r => Masonry.Kinds.Any(k => k.First == r.Output.Id) || DyeItems.IsPaint(r.Output.Id)), $"Rezepte im eigenen Bereich ({recipes.Count})");
        foreach (ushort id in Masonry.Kinds.Select(k => k.First).Concat(Dyes.All.Select(ItemIds.DyeOf)).Concat(Dyes.All.Select(ItemIds.LinenOf)))
        {
            string name = ItemRegistry.Get(id).Name;
            Assert.True(recipes.Any(r => r.Output.Id == id) || ItemCatalog.ProcessesFor(id).Any(p => p.Station == ContainerKind.Barrel), $"{name}: lässt sich herstellen");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id) && Modern.Help(id).Length > 0 && ItemCatalog.Source(id).Length > 0, $"{name}: Kurztext");
            Assert.True(Lexicon.HelpFor(id) is "guide:quader" or "guide:fachwerk" or "guide:farben", $"{name}: Artikel {Lexicon.HelpFor(id)}");
        }
    }

    // ---------------- Quader, polierter Stein, Kalkputz ----------------

    [Test]
    public static void RockKeepsItsKindFromQuarryToWall()
    {
        ushort chisel = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Chisel }).Id, pick = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Pickaxe, Tier: >= 1 }).Id;
        ushort hammer = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Hammer }).Id;
        for (int i = 0; i < Masonry.Rocks.Length; i++)
        {
            ushort rock = Masonry.Rocks[i];
            if (rock == Selfcraft.Core.Content.OreIds.BauxiteRock) continue; // gibt Bauxit: MoreRocksTests
            Assert.True(BlockDrops.RockOf(rock) == rock && BlockDrops.Roll(rock, ItemRegistry.Tool(pick), new Random(4)) is [{ Id: ItemIds.StoneChunk }], $"{BlockRegistry.Get(rock).Name}: behält beim Abbauen seine Art");
            ushort Slab(int r) => Shapes.Slab(Array.FindIndex(Shapes.Materials, m => m.Block == Masonry.Polished(r)));
            if (i < Masonry.Ashlars) Assert.True(Crafted(Slab(i), Slab(i), hammer, 0, ItemIds.Mortar, chisel)?.Output == S(Masonry.Ashlar(i), 2), "Quader aus genau diesem Gestein");
            Assert.True(Crafted(hammer, 0, 0, chisel, 0, 0, rock)?.Output == S(Masonry.Polished(i), 1), "polierter Stein aus genau diesem Gestein");
            Assert.True(Crafted(Slab(i), Slab((i + 1) % Masonry.Rocks.Length), hammer, 0, ItemIds.Mortar, chisel) is null, "Gestein nicht gemischt");
            if (i < Masonry.Ashlars) Assert.True(Masonry.RockOf(Masonry.Ashlar(i)) == i && Masonry.RockOf((ushort)(Masonry.Polished(i) + 1)) == i && !Masonry.IsPolished(Masonry.Ashlar(i)) && Masonry.IsPolished(Masonry.Polished(i)), "Gestein zur Kennung");
        }
        ushort chunk = ItemIds.StoneChunk;
        var rough = Recipes.Get(2262)!;
        Assert.True(rough.Output == S(Masonry.Ashlar(0), 1) && rough.Inputs.Select((x, n) => x == chunk ? rough.Amount(n) : 0).Sum() == 8, "ein Block aus acht Steinbrocken");
        var dry = Recipes.All.Single(r => r.Output.Id == BlockIds.DryStoneWall && r.Inputs.All(i => i == chunk));
        Assert.True(dry.Inputs.Select((_, n) => dry.Amount(n)).Sum() == 8, "die Trockenmauer braucht so viel Stein wie der behauene Quader");
    }

    [Test]
    public static void PlasterIsMadeFromLimeAndColoredWithDye()
    {
        ushort sand = BlockIds.Sand, white = Masonry.Plaster(Dye.White);
        Assert.True(Crafted(ItemIds.Quicklime, sand, 0, sand, sand)?.Output == S(white, 4) && Crafted(ItemIds.Mortar, ItemIds.Mortar, 0, sand, sand)?.Output == S(white, 4), "weißer Putz");
        foreach (var d in Dyes.All)
        {
            if (d != Dye.White) Assert.True(Crafted(white, white, ItemIds.DyeOf(d), white, white)?.Output == S(Masonry.Plaster(d), 4), $"{Dyes.Noun(d)}: im Raster gefärbt");
            Assert.True(Masonry.PlasterOf(Masonry.Plaster(d)) == d && Masonry.PlasterOf((ushort)(Masonry.Plaster(d) + 1)) == d, "Farbe zur Kennung");
            // matt: weniger satt als das Leinen, aber erkennbar dieselbe Farbe
            var (r, g, b) = TextureAtlas.PlasterColor(d);
            var c = Dyes.Rgb(d);
            Assert.True(d is Dye.White or Dye.Gray or Dye.Black || Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) <= Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)), $"{Dyes.Noun(d)}: keine Knallfarbe");
        }
        Assert.True(Masonry.PlasterOf(Masonry.Ashlar(2)) is null && Masonry.RockOf(white) is null, "Stein ist kein Putz");
    }

    /// <summary>Quader passen in jeder Abwandlung aneinander: Der linke und der rechte Rand der Kachel sind in allen dreien gleich gefügt.</summary>
    [Test]
    public static void AshlarJointsMeetInEveryVariant()
    {
        for (int i = 0; i < Masonry.Ashlars; i++)
        {
            int tile = Masonry.AshlarTile(i);
            Assert.Equal(4, TextureAtlas.Orientation(tile), "Quader werden nicht gedreht und nicht gespiegelt");
            var seen = new HashSet<int>();
            var edges = new HashSet<string>();
            for (int v = 0; v < 3; v++)
            {
                int t = TextureAtlas.VariantTile(tile, v);
                Assert.True(seen.Add(t) && t < (i >= Rocks.Count ? BlockRegistry.TileCount : i >= Rocks.Grouped ? Selfcraft.Core.Content.StoneRocks.Tile(Selfcraft.Core.Content.StoneRocks.TileMoss0)
                    : Modern.Tile(i < Rocks.Old ? ModernGroup.Masonry : ModernGroup.Rocks, Modern.GroupTiles)), "eigene Kachel in der Gruppe");
                // die untere Lage: der Stein über der Blockgrenze ist überall derselbe
                edges.Add(string.Join(";", Enumerable.Range(16, 15).Select(y => $"{TextureAtlas.PixelHi(t, 0, y)}{TextureAtlas.PixelHi(t, 31, y)}")));
            }
            Assert.Equal(1, edges.Count, "der Stein auf der Blockgrenze ist in jeder Abwandlung derselbe");
            int slab = Masonry.PolishedTile(i);
            Assert.True(TextureAtlas.Orientation(slab) == (Masonry.Rocks[i] is BlockIds.Sandstone or BlockIds.Slate or Rocks.Gneiss or Rocks.Claystone or Selfcraft.Core.Content.StoneRocks.Travertine or Selfcraft.Core.Content.OreIds.Phyllite or MoreRocks.Shale ? 1 : 2) && Enumerable.Range(0, 3).Select(v => TextureAtlas.VariantTile(slab, v)).Distinct().Count() == 3, "polierter Stein: drei Platten, Bänder bleiben waagerecht");
        }
        Assert.True(TextureAtlas.Orientation(Masonry.TileOf(Masonry.TilePlaster0)) == 2 && TextureAtlas.Orientation(Masonry.TileOf(Masonry.TileTimber)) == 0, "Putz darf man drehen, Balken nicht");
        // jede Mauer hat die Farbe ihres Gesteins (Mittel der Kachel, auf 26 genau)
        for (int i = 0; i < Masonry.Rocks.Length; i++)
        {
            var rock = TextureAtlas.AverageColor(BlockRegistry.Get(Masonry.Rocks[i]).TileSide);
            foreach (int k in new[] { Masonry.AshlarTile(i < Masonry.Ashlars ? i : 0), Masonry.PolishedTile(i) }.Skip(i < Masonry.Ashlars ? 0 : 1))
            {
                var c = TextureAtlas.AverageColor(k);
                Assert.True(Math.Abs(c.R - rock.R) < 26 && Math.Abs(c.G - rock.G) < 26 && Math.Abs(c.B - rock.B) < 26, $"{BlockRegistry.Get(Masonry.Rocks[i]).Name}, Kachel {k}: {c} statt {rock}");
            }
        }
    }

    /// <summary>Im Spiel gemeißelt: Quader, polierter Stein und Putz werden zu ihrer gemeißelten Fassung, die beim Abbauen den ganzen Block gibt.</summary>
    [Test]
    public static void MasonryCanBeChiseled()
    {
        ushort chisel = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Chisel }).Id, hammer = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Hammer }).Id;
        foreach (ushort id in new[] { Masonry.Ashlar(2), Masonry.Polished(5), Masonry.Plaster(Dye.Red) })
        {
            Assert.True(Chiseled.Materials.Contains(id) && Masonry.IsCut((ushort)(id + 1)) && Chiseled.Is((ushort)(id + 1)) && Chiseled.MaterialOf((ushort)(id + 1)) == id, $"{BlockRegistry.Get(id).Name}: lässt sich meißeln");
            using var rig = new Rig();
            var at = rig.At(2);
            rig.Build((rig.At(2, -1), BlockIds.Stone), (at, id));
            rig.Hold(chisel, 1);
            rig.Server.SetOffHandForTest("Anna", S(hammer));
            Assert.Eventually(() => rig.Client.OffHand.Id == hammer, rig.Pump, "Hammer in der Nebenhand");
            rig.Client.Chisel(at, 0, 15, 3, 1);
            Assert.Eventually(() => rig.Block(at) == id + 1, rig.Pump, $"{BlockRegistry.Get(id).Name}: gemeißelt");
        }
    }

    // ---------------- Fachwerk und Streichen ----------------

    private static IEnumerable<Dye?> Fills => [null, .. Dyes.All.Select(d => (Dye?)d)];

    [Test]
    public static void TimberKnowsItsPatternAndFilling()
    {
        Assert.True(Masonry.Timber0 == BlockIds.MasonryFrom + 64 && Masonry.Timber(Dye.Gray, TimberPattern.Rail) == Masonry.Timber0 + 54 && !Masonry.IsTimber((ushort)(Masonry.Timber0 + 55)), "Kennungen stehen im Spielstand: nie ändern");
        foreach (var fill in Fills)
        {
            ushort first = Masonry.Timber(fill), id = first;
            var def = BlockRegistry.Get(first);
            for (int i = 0; i < Masonry.Patterns; i++, id = Masonry.NextPattern(id))
            {
                Assert.True(Masonry.IsTimber(id) && (int)Masonry.PatternOf(id) == i && Masonry.TimberPlaster(id) == fill && Modern.ItemOf(id) == first && BlockRegistry.Get(id).Drop == first, $"{def.Name}, Muster {i}");
                Assert.True(Rooms.IsWall(id) && BlockRegistry.IsOpaque(id) && Blazes.Burnable(id) && !Constructs.CanCover(id), $"{def.Name}: dicht, dunkel, brennt");
            }
            Assert.Equal(first, id, "nach fünf Mustern wieder das erste");
            ushort stuff = fill is { } d ? Masonry.Plaster(d) : ItemIds.Daub;
            ushort axe = fill is null ? ItemIds.FlintAxe : ItemRegistry.All.First(i => i.Tool is { Kind: ToolKind.Axe }).Id;
            Assert.True(Crafted(BlockIds.Log, axe, BlockIds.Log, stuff, ItemIds.Stick, stuff)?.Output == S(first, 4), $"{def.Name}: Rezept");
        }
        Assert.True(!Blazes.Burnable(Masonry.Ashlar(0)) && !Blazes.Burnable(Masonry.Plaster(Dye.Red)), "Stein und Putz brennen nicht");
    }

    [Test]
    public static void PaintAndBareHandsReactOnlyWhereTheyShould()
    {
        ushort hammer = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Hammer }).Id, red = ItemIds.DyeOf(Dye.Red);
        ushort white = Masonry.Plaster(Dye.White), loam = Masonry.Timber(null, TimberPattern.Cross);
        Assert.True(Masonry.Painted(white, Dye.Red) == Masonry.Plaster(Dye.Red) && Masonry.Painted((ushort)(white + 1), Dye.Red) == Masonry.Plaster(Dye.Red) + 1, "Putz, auch gemeißelt");
        Assert.True(Masonry.Painted(Masonry.Plaster(Dye.Gray), Dye.White) == white && Masonry.Painted(white, Dye.White) is null, "zurück zu Weiß; dieselbe Farbe zweimal tut nichts");
        Assert.True(Masonry.Painted(loam, Dye.Blue) == Masonry.Timber(Dye.Blue, TimberPattern.Cross), "Fachwerk behält sein Muster");
        Assert.True(Masonry.Reacts(loam, 0) && Masonry.Reacts(loam, hammer) && Masonry.Reacts(loam, red) && !Masonry.Reacts(loam, loam) && !Masonry.Reacts(loam, ItemIds.LinenOf(Dye.Red)), "Fachwerk");
        Assert.True(!Masonry.Reacts(white, 0) && !Masonry.Reacts(white, hammer) && Masonry.Reacts(white, red) && !Masonry.Reacts(Masonry.Plaster(Dye.Red), red), "Putz");
        Assert.True(!Masonry.Reacts(Masonry.Ashlar(0), red) && !Masonry.Reacts(BlockIds.Planks, 0) && !Masonry.Reacts(BlockIds.Stone, hammer), "anderes nicht");
    }

    /// <summary>Balken und Gefach bedecken die Seite lückenlos, auf der Blockgrenze teilen sich zwei Blöcke einen Balken, und nichts ragt in den Nachbarn.</summary>
    [Test]
    public static void TimberFramesShareTheirBeams()
    {
        ushort frame = Masonry.Timber(Dye.White), stone = BlockIds.Stone;
        foreach (var (nx, nz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            for (int mask = 0; mask < 16; mask++)
            {
                ushort Near(int dx, int dy, int dz)
                {
                    if (dx * nx + dz * nz != 0) return BlockIds.Air; // vor der Wand
                    int side = nz != 0 ? dx : dz;
                    return (dy, side) switch { (0, -1) => (mask & 1) != 0 ? frame : stone, (0, 1) => (mask & 2) != 0 ? frame : stone, (-1, 0) => (mask & 4) != 0 ? frame : stone, (1, 0) => (mask & 8) != 0 ? frame : stone, _ => stone };
                }
                var boxes = new List<ModelBox>();
                Models.TimberSide(boxes, frame, nx, 0, nz, Near, 5, 70, 9);
                boxes.RemoveAll(b => b.Tile == Masonry.TileOf(Masonry.TilePeg));
                float A0(ModelBox b) => nz != 0 ? b.X0 : b.Z0;
                float A1(ModelBox b) => nz != 0 ? b.X1 : b.Z1;
                var fill = boxes.Single(b => b.Tile == Masonry.TileOf(Masonry.TilePlaster0));
                // hinter den Balken weiter, damit kein Spalt bleibt; bis an die Blockkante aber nur, wo Fachwerk anschließt: An der Hausecke schimmerte es sonst auf der anderen Seite durch
                float End(int bit) => (mask & bit) != 0 ? 0 : 1.5f;
                Assert.True(A0(fill) == End(1) && A1(fill) == 16 - End(2) && fill.Y0 == End(4) && fill.Y1 == 16 - End(8), $"das Gefach endet hinter den Balken (Nachbarn {mask})");
                boxes.Remove(fill);
                float W(int bit) => (mask & bit) != 0 ? 1.5f : 3;
                Assert.True(Math.Abs(boxes.Sum(b => (A1(b) - A0(b)) * (b.Y1 - b.Y0)) + (16 - W(1) - W(2)) * (16 - W(4) - W(8)) - 256) < 1e-3f, $"halbe Balken neben Fachwerk, ganze am Rand (Nachbarn {mask})");
                Assert.True(boxes.Any(b => A0(b) == 0 && A1(b) == W(1)) && boxes.Any(b => A1(b) == 16 && A0(b) == 16 - W(2)) && boxes.Any(b => b.Y0 == 0 && b.Y1 == W(4)) && boxes.Any(b => b.Y1 == 16 && b.Y0 == 16 - W(8)), "auf jeder Seite einer");
                float depth = nx + nz > 0 ? 16 - (nz != 0 ? fill.Z1 : fill.X1) : nz != 0 ? fill.Z0 : fill.X0;
                Assert.True(depth == 1, "das Gefach liegt einen Pixel zurück");
            }
        // alle Muster bleiben im Block, nur die Nägel stehen haarfein vor
        for (int p = 0; p < Masonry.Patterns; p++)
        {
            var (x0, y0, z0, x1, y1, z1) = Models.Bounds(Models.ModernItem(Masonry.Timber(null, (TimberPattern)p)));
            Assert.True(x0 > -0.005f && y0 > -0.005f && z0 > -0.005f && x1 < 1.005f && y1 < 1.005f && z1 < 1.005f, $"Muster {p} bleibt im Block");
        }
        // die Strebe steigt nach der einen oder der anderen Seite; an der Hausecke lehnen beide Seiten gleich
        List<ModelBox> Side(TimberPattern p, int nx, int nz, Func<int, int, int, ushort> near) { var l = new List<ModelBox>(); Models.TimberSide(l, Masonry.Timber(null, p), nx, 0, nz, near, 0, 64, 0); return l; }
        ushort Free(int x, int y, int z) => BlockIds.Air;
        Assert.True(Side(TimberPattern.BraceLeft, 0, 1, Free).Single(b => b.RotZ != 0).RotZ == -Side(TimberPattern.BraceRight, 0, 1, Free).Single(b => b.RotZ != 0).RotZ, "links und rechts sind Spiegelbilder");
        Assert.True(Side(TimberPattern.Cross, 1, 0, Free).Count(b => b.RotX != 0) == 2 && Side(TimberPattern.Frame, 1, 0, Free).All(b => b.RotX == 0 && b.RotZ == 0), "Andreaskreuz: zwei Streben, Rahmen: keine");
        foreach (var (sx, sz) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
        {
            ushort Corner(int x, int y, int z) => y == 0 && (x == -sx && z == 0 || z == -sz && x == 0) ? frame : BlockIds.Air;
            // steigt sie zur Ecke hin? RotZ > 0 steigt nach +X, RotX < 0 steigt nach +Z
            bool onZ = Side(TimberPattern.BraceRight, 0, sz, Corner).Single(b => b.RotZ != 0).RotZ > 0 == sx > 0, onX = Side(TimberPattern.BraceRight, sx, 0, Corner).Single(b => b.RotX != 0).RotX < 0 == sz > 0;
            Assert.Equal(onZ, onX, $"Hausecke ({sx}, {sz}): beide Seiten lehnen gleich");
        }
    }

    /// <summary>Im Flächenbau: Fachwerk ist nur außen gebaut, Licht und Eckschatten sind die eines vollen Blocks.</summary>
    [Test]
    public static void TimberWallIsMeshedOnItsVisibleSidesOnly()
    {
        using var rig = new Rig();
        BlockPos a = rig.At(3), b = rig.At(3, 1);
        rig.Build((rig.At(3, -1), BlockIds.Stone), (a, Masonry.Timber(null)), (b, Masonry.Timber(Dye.Red, TimberPattern.Cross)));
        var mesh = ChunkMesher.Build(rig.Client.World, a.Chunk).Opaque;
        int Count(BlockPos p, Func<int, bool> tile)
        {
            var o = p.Chunk.Origin;
            int n = 0;
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                float x = mesh.Positions[i * 3] - (p.X - o.X), y = mesh.Positions[i * 3 + 1] - (p.Y - o.Y), z = mesh.Positions[i * 3 + 2] - (p.Z - o.Z);
                if (x > -0.01f && x < 1.01f && y > -0.01f && y < 1.01f && z > -0.01f && z < 1.01f && tile((int)mesh.Layers[i])) n++;
            }
            return n;
        }
        Assert.True(Count(a, t => t == Masonry.TileOf(Masonry.TileLoam)) == 16 && Count(b, t => t == Masonry.TileOf(Masonry.TilePlaster0 + (int)Dye.Red)) == 16, "je Block vier Gefache");
        Assert.True(Enumerable.Range(0, mesh.VertexCount).All(i => mesh.Shades[i] is > 0 and <= 1.0001f && mesh.SkyLight[i] is >= 0 and <= 1.0001f), "Licht und Schatten im Rahmen");
    }

    [Test]
    public static void TimberIsTurnedAndWallsArePaintedOnTheServer()
    {
        using var rig = new Rig();
        BlockPos post = rig.At(2), next = rig.At(2, 1), wall = rig.At(2, 0, 1), cut = rig.At(2, 0, -1), stone = rig.At(2, 0, -2);
        ushort white = Masonry.Plaster(Dye.White), loam = Masonry.Timber(null), hammer = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Hammer }).Id;
        rig.Build((rig.At(2, -1), BlockIds.Stone), (post, loam), (wall, white), (stone, BlockIds.Stone), (next, BlockIds.Air));
        var bits = Chiseled.Full();
        Chiseled.Carve(bits, 3, 15, 3, 2);
        rig.Server.SetChiseledForTest(cut, white, bits);
        Assert.Eventually(() => rig.Block(cut) == white + 1 && rig.Client.World.ShapeAt(cut) is not null, rig.Pump, "gemeißelter Putz");

        // leere Hand und Hammer: das nächste Muster
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
        rig.Client.UseBlock(post);
        Assert.Eventually(() => rig.Block(post) == Masonry.Timber(null, TimberPattern.BraceLeft), rig.Pump, "leere Hand: Strebe");
        rig.Hold(hammer, 1);
        rig.Client.UseBlock(post);
        Assert.Eventually(() => rig.Block(post) == Masonry.Timber(null, TimberPattern.BraceRight), rig.Pump, "Hammer: andere Strebe");

        // ein neuer Block nimmt das Muster des Fachwerks, auf das man ihn setzt; abgebaut ist er wieder derselbe Gegenstand
        rig.Hold(Masonry.Timber(Dye.White), 2);
        rig.Place(next, 2, Masonry.Timber(Dye.White, TimberPattern.BraceRight), "übernimmt das Muster");
        rig.Client.RequestBreak(next);
        Assert.Eventually(() => rig.Block(next) == BlockIds.Air && rig.Total(Masonry.Timber(Dye.White)) == 2, rig.Pump, "derselbe Gegenstand");

        // streichen: ein einzelnes Schälchen reicht für vier Blöcke und ist erst mit dem vierten leer
        rig.Hold(ItemIds.DyeOf(Dye.Red), 1);
        void Paint(BlockPos p, ushort expected, int left, string what)
        {
            rig.Client.UseBlock(p);
            Assert.Eventually(() => rig.Block(p) == expected, rig.Pump, what);
            Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.DyeOf(Dye.Red)) == left, rig.Pump, $"{what}: noch {left} Schälchen");
        }
        Paint(wall, Masonry.Plaster(Dye.Red), 1, "Putz rot");
        Paint(post, Masonry.Timber(Dye.Red, TimberPattern.BraceRight), 1, "Lehm im Fachwerk rot");
        Paint(cut, (ushort)(Masonry.Plaster(Dye.Red) + 1), 1, "gemeißelter Putz rot");
        Assert.Eventually(() => rig.Client.World.ShapeAt(cut) is { } now && Chiseled.Count(now) == Chiseled.Count(bits), rig.Pump, "die Form bleibt");
        rig.Client.UseBlock(wall); // schon rot
        rig.Client.UseBlock(stone); // Stein nimmt keine Farbe
        Thread.Sleep(250);
        rig.Pump();
        Assert.True(rig.Block(stone) == BlockIds.Stone && rig.Client.Inventory.CountOf(ItemIds.DyeOf(Dye.Red)) == 1, "nichts verbraucht, wo nichts geschieht");
        rig.Server.SetBlocks((wall, white));
        Assert.Eventually(() => rig.Block(wall) == white, rig.Pump, "wieder weiß");
        Paint(wall, Masonry.Plaster(Dye.Red), 0, "vierter Block");
    }

    /// <summary>Zwei Spieler an derselben Wand: Jeder sieht, was der andere wechselt und streicht, auch wer erst später dazukommt.</summary>
    [Test]
    public static void OthersSeeTheNewPatternAndColor()
    {
        using var rig = new Rig();
        using var other = GameClient.Connect("127.0.0.1", rig.Server.Port, "Bernd", TimeSpan.FromSeconds(10));
        BlockPos post = rig.At(2), far = rig.At(12);
        void Pump() { rig.Pump(); other.Poll(_ => { }); }
        void Both(BlockPos p, ushort id, string what) => Assert.Eventually(() => rig.Block(p) == id && other.World.GetBlock(p) == id, Pump, what);

        Assert.Eventually(() => other.World.HasChunk(post.Chunk) && other.World.HasChunk(far.Chunk), Pump, "Bernd hat die Gegend");
        rig.Build((post, Masonry.Timber(Dye.White)), (far, Masonry.Timber(Dye.White)));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.ClearInventoryForTest("Bernd");
        rig.Stand();
        other.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 1.5), 0, 0);
        bool Close(string name) => rig.Server.PositionForTest(name) is { } at && (at - post.Center).Length < 4;
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty && other.Inventory[0].IsEmpty && Close("Anna") && Close("Bernd"), Pump, "beide stehen mit leeren Händen davor");

        // reihum: Anna, Bernd, Anna …, einmal durch alle Muster und zurück zum ersten
        for (int i = 1; i <= Masonry.Patterns; i++)
        {
            (i % 2 == 1 ? rig.Client : other).UseBlock(post);
            Both(post, Masonry.Timber(Dye.White, (TimberPattern)(i % Masonry.Patterns)), $"Klick {i}: beide sehen dasselbe Muster");
        }

        // geduckt und zu weit weg geschieht nichts
        rig.Client.UseBlock(post, sneak: true);
        rig.Client.UseBlock(far);
        Thread.Sleep(250);
        Both(post, Masonry.Timber(Dye.White), "geduckt bleibt das Muster");
        Both(far, Masonry.Timber(Dye.White), "außer Reichweite bleibt das Muster");

        rig.Client.UseBlock(post);
        Both(post, Masonry.Timber(Dye.White, TimberPattern.BraceLeft), "Strebe");
        rig.Server.SetSlotForTest("Bernd", 0, new ItemStack(ItemIds.DyeOf(Dye.Blue), 1));
        other.SelectSlot(0);
        Assert.Eventually(() => other.Inventory[0].Id == ItemIds.DyeOf(Dye.Blue), Pump, "Bernd hat Farbe");
        other.UseBlock(post);
        Both(post, Masonry.Timber(Dye.Blue, TimberPattern.BraceLeft), "Bernd streicht, das Muster bleibt");

        using var late = GameClient.Connect("127.0.0.1", rig.Server.Port, "Carla", TimeSpan.FromSeconds(10));
        Assert.Eventually(() => late.World.HasChunk(post.Chunk) && late.World.GetBlock(post) == Masonry.Timber(Dye.Blue, TimberPattern.BraceLeft), () => { Pump(); late.Poll(_ => { }); }, "wer später kommt, sieht es auch");
    }

    // ---------------- Farben ----------------

    [Test]
    public static void NumbersStayWhereTheyAre()
    {
        // stehen im Spielstand: nie ändern
        Assert.True(ItemIds.DyeOf(Dye.White) == 3040 && ItemIds.DyeOf(Dye.Gray) == 3049 && ItemIds.LinenOf(Dye.Red) == 3051 && ItemIds.DyeBathOf(Dye.Blue) == 3062 && ItemIds.BucketDyeOf(Dye.Gray) == 3079, "Farben");
        Assert.Equal("White,Red,Blue,Yellow,Green,Orange,Purple,Brown,Black,Gray", string.Join(",", Dyes.All), "Reihenfolge der Farben");
        foreach (var d in Dyes.All)
            foreach (var (kind, id) in new[] { (DyeItemKind.Paint, ItemIds.DyeOf(d)), (DyeItemKind.Linen, ItemIds.LinenOf(d)), (DyeItemKind.Bath, ItemIds.DyeBathOf(d)), (DyeItemKind.Bucket, ItemIds.BucketDyeOf(d)) })
                Assert.True(DyeItems.KindOf(id) == kind && DyeItems.DyeIn(id) == d, $"{ItemRegistry.Get(id).Name}: Art und Farbe");
        Assert.True(DyeItems.KindOf(ItemIds.Linen) == DyeItemKind.None && DyeItems.KindOf((ushort)(ItemIds.DyeItemsFrom - 1)) == DyeItemKind.None, "anderes gehört nicht dazu");
    }

    /// <summary>Jede der zehn Farben lässt sich machen, und mit Hand und Feuerstein kommt man schon an Rot, Blau, Gelb, Weiß und Schwarz.</summary>
    [Test]
    public static void EveryDyeCanBeMade()
    {
        foreach (var d in Dyes.All)
        {
            var ways = Recipes.All.Where(r => r.Output.Id == ItemIds.DyeOf(d)).ToList();
            Assert.True(ways.Count > 0 && ways.All(r => (r.Id is >= 2300 and < 2350 or 10801 or 10802 or >= 47000 and < 47500 || d == Dye.White) && r.Tool == ToolKind.None), $"{Dyes.Noun(d)}: Rezept im eigenen Bereich, ohne Werkzeug");
            foreach (ushort pigment in DyeItems.PigmentsOf(d))
                foreach (ushort clay in new[] { ItemIds.ClayBall, ItemIds.RedClayBall })
                    Assert.True(Crafted(pigment, pigment, clay)?.Output == S(ItemIds.DyeOf(d), DyeItems.PerPigment), $"zwei {ItemRegistry.Get(pigment).Name} und Ton geben {Dyes.Noun(d)}");
        }
        Assert.True(Crafted(ItemIds.ClayBall, ItemIds.ClayBall, ItemIds.ClayBall)?.Output.Id != ItemIds.DyeOf(Dye.Red), "blauer Ton ist kein Ocker");
        foreach (var (made, a, b) in DyeItems.MixList)
            Assert.True(Crafted(ItemIds.DyeOf(b), 0, 0, ItemIds.DyeOf(a))?.Output == S(ItemIds.DyeOf(made), DyeItems.PerMix), $"{Dyes.Noun(a)} und {Dyes.Noun(b)} geben {Dyes.Noun(made)}");
        foreach (var d in new[] { Dye.Red, Dye.Blue, Dye.Yellow, Dye.White })
            Assert.True(DyeItems.PigmentsOf(d).Any(DyeItems.IsPicked), $"{Dyes.Noun(d)}: aus einer Wiesenblume");
    }

    [Test]
    public static void MeadowFlowersArePicked()
    {
        foreach (ushort flower in new[] { DyeItems.Poppy, DyeItems.Cornflower, DyeItems.Daisy, DyeItems.Buttercup })
        {
            string name = BlockRegistry.Get(flower).Name;
            foreach (var tool in new ToolInfo?[] { null, ItemRegistry.Tool(ItemIds.FlintKnife) })
                Assert.True(BlockDrops.Roll(flower, tool, new Random(1)) is [var one] && one == S(flower), $"{name}: gibt sich selbst");
            Assert.True(ItemCatalog.Listed.Any(i => i.Id == flower) && ItemCatalog.Source(flower).Contains("Wiesen") && !Models.IsExtruded(flower), $"{name}: im Nachschlagewerk, mit Fundort und Form");
        }
        Assert.True(!DyeItems.IsPicked(HealingHerbs.LavenderBlock) && !DyeItems.IsPicked(HealingHerbs.YarrowBlock), "Lavendel und Schafgarbe geben ihr Heilkraut");

        using var rig = new Rig();
        BlockPos grass = rig.At(2, -1), above = rig.At(2), stone = rig.At(3, -1);
        rig.Build((grass, Soil.Grass(2)), (above, DyeItems.Poppy), (stone, BlockIds.Stone), (stone.Offset(0, 1, 0), BlockIds.Air));
        rig.Stand();
        rig.Client.RequestBreak(above);
        Assert.Eventually(() => rig.Total(DyeItems.Poppy) == 1, rig.Pump, "gepflückt");
        rig.Hold(DyeItems.Poppy, 2);
        rig.Place(above, 2, DyeItems.Poppy, "wieder eingepflanzt");
        rig.Client.RequestPlace(stone.Offset(0, 1, 0));
        Thread.Sleep(250);
        rig.Pump();
        Assert.True(rig.Block(stone.Offset(0, 1, 0)) == BlockIds.Air && rig.Client.Inventory[0] == S(DyeItems.Poppy), "auf Stein wächst sie nicht");
    }

    /// <summary>Beize, Färbebad und Färben: je Liter eine Farbe, je Leinen zwei Liter, jeder Schritt acht Stunden.</summary>
    [Test]
    public static void DyeNeedsMordantLinenAndTime()
    {
        // Beizen in schwacher Gerbbrühe, Braun in starker auch ohne Beize
        ItemStack[] tan = [S(ItemIds.Linen, 4), ItemStack.Empty, S(ItemIds.WeakTan, 7), ItemStack.Empty];
        Assert.True(Barrels.For(ItemIds.WeakTan, ItemIds.Linen) is { Hours: 8, PerLiters: 2, OutItem: ItemIds.MordantLinen }, "acht Stunden in zwei Litern");
        Assert.True(!Barrels.Mix(tan) && Barrels.Convert(tan) && tan[Barrels.OutputSlot] == S(ItemIds.MordantLinen, 3) && tan[Barrels.InputSlot] == S(ItemIds.Linen) && tan[Barrels.LiquidSlot] == S(ItemIds.WeakTan), "drei Leinen gebeizt, sechs Liter weg");
        foreach (ushort cloth in new[] { ItemIds.Linen, ItemIds.MordantLinen })
            Assert.True(Barrels.For(ItemIds.TanLiquid, cloth) is { Hours: 8, PerLiters: 2 } brown && brown.OutItem == ItemIds.LinenOf(Dye.Brown), "starke Brühe färbt braun");
        foreach (var d in Dyes.All)
        {
            // 25 Liter brauchen 25 Farben, eine weniger reicht nicht
            ItemStack[] barrel = [S(ItemIds.DyeOf(d), 24), ItemStack.Empty, S(ItemIds.WaterLiquid, 25), ItemStack.Empty];
            Assert.True(!Barrels.Convert(barrel) && barrel[Barrels.LiquidSlot].Id == ItemIds.WaterLiquid, "zu wenig Farbe: nichts geschieht");
            barrel[Barrels.InputSlot] = S(ItemIds.DyeOf(d), 27);
            Assert.True(!Barrels.Mix(barrel) && Barrels.BrewText(barrel, 0) == $"25 l Färbebad in {Dyes.Noun(d)} in 8 Spielstunden.", $"zieht erst ({Barrels.BrewText(barrel, 0)})");
            Assert.True(Barrels.Convert(barrel) && barrel[Barrels.LiquidSlot] == S(ItemIds.DyeBathOf(d), 25) && barrel[Barrels.InputSlot] == S(ItemIds.DyeOf(d), 2), "Bad, zwei Farben übrig");
            barrel[Barrels.InputSlot] = S(ItemIds.Linen, 7);
            Assert.True(!Barrels.Convert(barrel) && Barrels.BrewText(barrel, 0).Contains("gebeiztem Leinen"), "ohne Beize hält die Farbe nicht, und das Fass sagt es");
            barrel[Barrels.InputSlot] = S(ItemIds.MordantLinen, 7);
            Assert.True(!Barrels.Mix(barrel) && Barrels.For(ItemIds.DyeBathOf(d), ItemIds.MordantLinen)!.Hours == 8 && Barrels.Convert(barrel), "färbt in acht Stunden");
            Assert.True(barrel[Barrels.OutputSlot] == S(ItemIds.LinenOf(d), 7) && barrel[Barrels.LiquidSlot].Count == 11 && barrel[Barrels.InputSlot].IsEmpty, "zwei Liter je Leinen");
            var bucket = Barrels.UseBucket(barrel, S(ItemIds.Bucket));
            Assert.True(bucket is { Data: 10 } full && full.Id == ItemIds.BucketDyeOf(d) && Barrels.LiquidIn(full.Id) == ItemIds.DyeBathOf(d) && Barrels.LiquidName(ItemIds.DyeBathOf(d)) == "Färbebad in " + Dyes.Noun(d), "im Eimer");
            Assert.True(Barrels.UseBucket(barrel, bucket!.Value) is { Id: ItemIds.Bucket } && barrel[Barrels.LiquidSlot].Count == 11, "und wieder zurück");
            var other = Barrels.Bucket(ItemIds.DyeBathOf(d == Dye.Red ? Dye.Blue : Dye.Red), 5);
            Assert.True(Barrels.UseBucket(barrel, other) is null, "zwei Bäder mischen sich nicht");
            Assert.True(Barrels.CapacityOf(ItemIds.WaterLiquid) == Barrels.Liters && Barrels.For(ItemIds.DyeBathOf(d), ItemIds.LinenOf(d)) is null, "das Fass fasst so viel wie vorher");
            Assert.True(!ItemCatalog.Listed.Any(i => i.Id == ItemIds.DyeBathOf(d) || i.Id == ItemIds.BucketDyeOf(d)) && Lexicon.ItemFor(ItemIds.BucketDyeOf(d)) == ItemIds.LinenOf(d), "nicht in der Liste, die Hilfe führt zum Leinen");
            Assert.True(ItemCatalog.ProcessesFor(ItemIds.LinenOf(d)).Any(p => p.Station == ContainerKind.Barrel && p.Verb == "färben" && p.Input == ItemIds.MordantLinen) && ItemCatalog.ProcessesFor(ItemIds.DyeBathOf(d)).Any(p => p.Verb == "ansetzen" && p.Note.Contains("je Liter 1 ")), "beide Schritte im Nachschlagewerk");
        }
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.MordantLinen).Any(p => p.Verb == "beizen") && ItemCatalog.Source(ItemIds.MordantLinen).Contains("Gerbbrühe") && Lexicon.HelpFor(ItemIds.MordantLinen) == "guide:farben", "die Beize steht auch dort");
        var roll = Models.ItemForm(ItemIds.MordantLinen)!;
        var plain = Models.ItemForm(ItemIds.Linen)!;
        Assert.True(roll.Count == plain.Count && roll.Zip(plain).All(p => p.First.Tile != p.Second.Tile), "derselbe Ballen, sandfarben");
        // die alten Rezepte rechnen wie zuvor
        Assert.True(Barrels.All.Where(r => r.PerLiters == 1).All(r => r.Need(7) == 7 * r.ItemsPerLiter), "je Liter so viel wie angegeben");
    }

    [Test]
    public static void DyedLinenLooksLikeLinenInItsColor()
    {
        var plain = Models.ItemForm(ItemIds.Linen)!;
        var cloth = Dyes.All.ToDictionary(d => d, d => TextureAtlas.AverageColor(Dyes.TileOf(Dyes.TileCloth0, d)));
        double Far((byte R, byte G, byte B) a, (byte R, byte G, byte B) b) => Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));
        // Farbwinkel in Grad und Sättigung 0–1
        (double Hue, double Strength) Tint((byte R, byte G, byte B) c)
        {
            double max = Math.Max(c.R, Math.Max(c.G, c.B)), span = max - Math.Min(c.R, Math.Min(c.G, c.B));
            double hue = span == 0 ? 0 : max == c.R ? (c.G - c.B) / span : max == c.G ? 2 + (c.B - c.R) / span : 4 + (c.R - c.G) / span;
            return (hue * 60, span / max);
        }
        foreach (var d in Dyes.All)
        {
            var form = Models.ModernItem(ItemIds.LinenOf(d));
            Assert.True(form.Count == plain.Count && form.Zip(plain).All(p => p.First with { Tile = 0, EndTile = 0 } == p.Second with { Tile = 0, EndTile = 0 }), $"{Dyes.Noun(d)}: derselbe Ballen");
            // Der gemeinsame Ton dämpft beim Zeichnen, darum nicht auf den Punkt genau: derselbe Farbwinkel, noch kräftig genug, ungefähr so hell
            var (want, painted) = (Tint(Dyes.Rgb(d)), Tint(cloth[d]));
            bool colored = d is not (Dye.White or Dye.Gray or Dye.Black);
            Assert.True(Far(Dyes.Rgb(d), cloth[d]) < 36 && (!colored || Math.Abs(Math.IEEERemainder(want.Hue - painted.Hue, 360)) < 8 && painted.Strength > want.Strength * 0.6), $"{Dyes.Noun(d)}: Farbton {Dyes.Rgb(d)}, gemalt {cloth[d]}");
            foreach (var other in Dyes.All.Where(o => o > d)) Assert.True(Far(cloth[d], cloth[other]) > 24, $"{Dyes.Noun(d)} und {Dyes.Noun(other)} sind gut zu unterscheiden: {cloth[d]}, {cloth[other]}");
            var bowl = Models.ModernItem(ItemIds.DyeOf(d));
            Assert.True(bowl.Any(p => p.Tile == Dyes.TileOf(Dyes.TilePaint0, d)) && bowl.Any(p => p.Tile == Dyes.TileOf(Dyes.TileBowl)), "Schälchen voll Farbe");
            foreach (ushort id in new[] { ItemIds.DyeOf(d), ItemIds.LinenOf(d) }) Assert.True(ItemCatalog.Source(id).Length > 0 && Lexicon.HelpFor(id) == "guide:farben", $"{ItemRegistry.Get(id).Name}: Kurztext und Artikel");
        }
        double Light(Dye d) { var c = Dyes.Rgb(d); return c.R * 0.3 + c.G * 0.59 + c.B * 0.11; }
        Assert.True(Light(Dye.White) > Light(Dye.Gray) + 60 && Light(Dye.Gray) > Light(Dye.Black) + 60, "Weiß, Grau und Schwarz sind gut zu unterscheiden");
    }

    /// <summary>Im Spiel: Wasser ins Fass, Farbe dazu, gebeiztes Leinen hinein, jedes Mal acht Stunden warten.</summary>
    [Test]
    public static void LinenIsDyedInTheBarrel()
    {
        using var rig = new Rig();
        var barrel = rig.At(2);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (barrel, BlockIds.Barrel));
        rig.Server.SetSlotForTest("Anna", 0, Barrels.Bucket(ItemIds.WaterLiquid, 10));
        rig.Client.SelectSlot(0);
        rig.Stand();
        Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.BucketWater, rig.Pump, "Eimer Wasser");
        rig.Client.UseBlock(barrel, false);
        Assert.Eventually(() => rig.Server.BarrelForTest(barrel)!.Value.Liquid == S(ItemIds.WaterLiquid, 10), rig.Pump, "Wasser im Fass");
        rig.Server.PutInContainerForTest(barrel, Barrels.InputSlot, S(ItemIds.DyeOf(Dye.Blue), 10));
        void Passes(double hours, Func<bool> done, string what)
        {
            Assert.Eventually(() => rig.Server.CuringForTest(barrel) is { Progress: > 0 }, rig.Pump, what + ": es zieht");
            rig.Server.PassDaysForTest(hours / 24);
            Assert.Eventually(done, rig.Pump, what);
        }
        Passes(DyeItems.Hours, () => rig.Server.BarrelForTest(barrel)!.Value is { Input.IsEmpty: true } b && b.Liquid == S(ItemIds.DyeBathOf(Dye.Blue), 10), "Färbebad");
        rig.Server.PutInContainerForTest(barrel, Barrels.InputSlot, S(ItemIds.MordantLinen, 5));
        Passes(DyeItems.Hours, () => rig.Server.BarrelForTest(barrel)!.Value is { Input.IsEmpty: true, Liquid.IsEmpty: true } b && b.Output == S(ItemIds.LinenOf(Dye.Blue), 5), "fünf blaue Leinen");
    }
}
