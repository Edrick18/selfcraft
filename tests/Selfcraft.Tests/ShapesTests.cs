using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Treppen und Halbblöcke (<see cref="Shapes"/>).</summary>
public static class ShapesTests
{
    // Angeklickte Seite des Nachbarn (PowerNet.Dirs)
    private const int East = 0, West = 1, Top = 2, Under = 3, South = 4, North = 5;

    // ---------------- Form ----------------

    /// <summary>Wie viel der Säule (hx, hz) gefüllt ist: 0 leer, 1 unten, 2 oben, 3 ganz.</summary>
    private static int Column(int octants, int hx, int hz) => (octants >> hx + 4 * hz & 1) + 2 * (octants >> hx + 2 + 4 * hz & 1);

    [Test]
    public static void CornersComeFromTheNeighbours()
    {
        var o = new BlockPos(5, 101, 5);
        foreach (bool up in new[] { false, true })
        for (int f = 0; f < 4; f++)
        {
            var map = LightTests.Floor();
            var (dx, dz) = Facings.Dir(f);
            var (rx, rz) = Facings.Dir(f + 1 & 3);
            // Säule vorn/hinten und links/rechts, vom Blick der Treppe aus
            int At(int octants, bool front, bool right)
            {
                double x = 0.5 + 0.25 * ((front ? 1 : -1) * dx + (right ? 1 : -1) * rx), z = 0.5 + 0.25 * ((front ? 1 : -1) * dz + (right ? 1 : -1) * rz);
                return Column(octants, x > 0.5 ? 1 : 0, z > 0.5 ? 1 : 0);
            }
            void Check(string what, bool frontLeft, bool frontRight, bool backLeft, bool backRight)
            {
                int octants = Shapes.Octants(map, o, map.GetBlock(o)), low = up ? 2 : 1;
                Assert.True(At(octants, true, false) == (frontLeft ? 3 : low) && At(octants, true, true) == (frontRight ? 3 : low)
                    && At(octants, false, false) == (backLeft ? 3 : low) && At(octants, false, true) == (backRight ? 3 : low), $"Treppe nach {f}, kopfüber {up}: {what}");
            }
            void Set(int forward, int right, ushort id) => map.SetBlock(o.Offset(dx * forward + rx * right, 0, dz * forward + rz * right), id);

            Set(0, 0, Shapes.Stair(0, f, up));
            Check("allein gerade: vorn hoch", true, true, false, false);
            Set(1, 0, Shapes.Stair(0, f + 1, up));
            Check("oben eine nach rechts: Außenecke rechts", false, true, false, false);
            Set(1, 0, Shapes.Stair(0, f + 3, up));
            Check("oben eine nach links: Außenecke links", true, false, false, false);
            Set(0, -1, Shapes.Stair(3, f, up));
            Check("links schließt die Treppe an die Ecke an: sie bleibt", true, false, false, false);
            Set(1, 0, Shapes.Stair(0, f + 1, up));
            Check("eine Außenecke nach rechts risse die Reihe links ab: gerade", true, true, false, false);
            Set(0, -1, BlockIds.Air);
            Set(1, 0, Shapes.Stair(0, f + 1, !up));
            Check("eine kopfüber stehende zählt nicht", true, true, false, false);
            Set(1, 0, Shapes.Stair(0, f + 2, up));
            Check("eine entgegenkommende auch nicht", true, true, false, false);
            Set(1, 0, BlockIds.Air);
            Set(-1, 0, Shapes.Stair(12, f + 1, up));
            Check("unten eine nach rechts, anderer Baustoff: Innenecke rechts", true, true, false, true);
            Set(-1, 0, Shapes.Stair(0, f + 3, up));
            Check("unten eine nach links: Innenecke links", true, true, true, false);
            Set(0, -1, Shapes.Stair(0, f, up));
            Check("links geht es gerade weiter: keine Innenecke", true, true, false, false);
        }
    }

    [Test]
    public static void BodiesFillTheirOctantsExactly()
    {
        for (int octants = 0; octants < 256; octants++)
        {
            var boxes = Shapes.BoxesOf(octants);
            int volume = boxes.Sum(b => (b.X1 - b.X0) * (b.Y1 - b.Y0) * (b.Z1 - b.Z0));
            Assert.Equal(System.Numerics.BitOperations.PopCount((uint)octants) * 512, volume, $"Achtel {octants}: ohne Lücke und Überschneidung");
            Assert.True(boxes.Count <= 4 && boxes.All(b => b.X1 <= 16 && b.Y1 <= 16 && b.Z1 <= 16), $"Achtel {octants}: wenige Kästen im Rahmen");
        }
        for (int f = 0; f < 4; f++)
            for (int mask = 0; mask < Shapes.Corners; mask++)
                Assert.True(Shapes.BoxesOf(Shapes.Octants(Shapes.Stair(0, f), mask)).Count <= 3, "eine Treppe braucht höchstens drei Kästen");
    }

    // ---------------- Setzen ----------------

    [Test]
    public static void ThePointAndTheSideDecideHowItLies()
    {
        ushort stair = Shapes.Stair(0), slab = Shapes.Slab(0);
        PlaceSpot low = new(8, 3, 8), high = new(8, 12, 8);
        for (int look = 0; look < 4; look++)
        {
            Assert.Equal(Shapes.Stair(0, look), Shapes.PlacedStair(stair, look, Top, high), "auf dem Boden steht sie, gleich wo getroffen");
            Assert.Equal(Shapes.Stair(0, look, true), Shapes.PlacedStair(stair, look, Under, low), "an der Decke kopfüber");
            foreach (int side in new[] { East, West, South, North })
            {
                Assert.Equal(Shapes.Stair(0, look), Shapes.PlacedStair(stair, look, side, low), "untere Hälfte einer Seite: aufrecht");
                Assert.Equal(Shapes.Stair(0, look, true), Shapes.PlacedStair(stair, look, side, high), "obere Hälfte einer Seite: kopfüber");
            }
            Assert.Equal(Shapes.Stair(0, look), Shapes.PlacedStair(stair, look, 255, high), "in hohes Gras hinein: aufrecht");
        }
        Assert.Equal(Shapes.Slab(0, 0), Shapes.PlacedSlab(slab, Top, high, false), "auf dem Boden unten");
        Assert.Equal(Shapes.Slab(0, 1), Shapes.PlacedSlab(slab, Under, low, false), "unter der Decke oben");
        Assert.Equal(Shapes.Slab(0, 0), Shapes.PlacedSlab(slab, 255, high, false), "in hohes Gras hinein: unten");
        foreach (int side in new[] { East, West, South, North })
        {
            Assert.Equal(Shapes.Slab(0, 0), Shapes.PlacedSlab(slab, side, low, false), "untere Hälfte einer Seite");
            Assert.Equal(Shapes.Slab(0, 1), Shapes.PlacedSlab(slab, side, high, false), "obere Hälfte einer Seite");
            ushort wall = Shapes.PlacedSlab(slab, side, high, true);
            Assert.True(Shapes.FaceFull(wall, side ^ 1), $"mit Umschalt liegt er mit ganzer Fläche an der Wand ({side})");
            Assert.True(!Shapes.FaceFull(wall, side) && !Shapes.FaceFull(wall, Top), "nur dort");
        }
        for (int side = 0; side < Shapes.SlabStates; side++)
        {
            ushort placed = Shapes.Slab(4, side);
            int inner = Enumerable.Range(0, 6).Single(d => Shapes.HitsInside(placed, d));
            Assert.True(Shapes.FaceFull(placed, inner ^ 1), "die innere Fläche liegt der ganzen gegenüber");
            Assert.True(Shapes.Completes(placed, Shapes.Slab(4)) && !Shapes.Completes(placed, Shapes.Slab(5)) && !Shapes.Completes(placed, Shapes.Stair(4)), "voll nur mit demselben Baustoff");
        }
    }

    /// <summary>Mit Umschalt steht der Halbblock auch ohne Wand: an der Kante, die dem getroffenen Punkt am nächsten liegt.</summary>
    [Test]
    public static void UprightSlabsStandAnywhere()
    {
        const int N = 2, E = 3, S = 4, W = 5;
        ushort slab = Shapes.Slab(3);
        foreach (int face in new[] { Top, Under, 255 })
        {
            for (byte x = 0; x < 16; x++)
                for (byte z = 0; z < 16; z++)
                {
                    int side = Shapes.SideOf(Shapes.PlacedSlab(slab, face, new PlaceSpot(x, 0, z), true));
                    int[] away = [z, 15 - x, 15 - z, x]; // Nord, Ost, Süd, West
                    Assert.Equal(away.Min(), away[side - 2], $"getroffen bei ({x}, {z}), Seite {face}: die nächste Kante, nicht {side}");
                }
            foreach (var (x, z, side) in new[] { (8, 1, N), (14, 8, E), (7, 15, S), (0, 9, W) })
                Assert.Equal(Shapes.Slab(3, side), Shapes.PlacedSlab(slab, face, new PlaceSpot((byte)x, 0, (byte)z), true), "die vier Kanten");
        }

        // An einem aufrechten Halbblock geht es auf derselben Kante weiter, gleich welche Hälfte der schmalen Seite man trifft
        var map = LightTests.Floor();
        var o = new BlockPos(5, 110, 5);
        foreach (int edge in new[] { N, E, S, W })
        {
            map.SetBlock(o, Shapes.Slab(7, edge)); // ein anderer Baustoff tut nichts zur Sache
            foreach (int face in new[] { East, West, Top, Under, South, North })
            {
                var (dx, dy, dz) = PowerNet.Dirs[face];
                bool wide = edge is E or W ? face is East or West : face is South or North;
                foreach (var spot in new[] { new PlaceSpot(1, 1, 7), new PlaceSpot(14, 14, 8), new PlaceSpot(7, 12, 0) })
                {
                    ushort next = Shapes.PlacedAt(map, o.Offset(dx, dy, dz), slab, 0, face, spot, true);
                    if (!wide) Assert.Equal(Shapes.Slab(3, edge), next, $"Kante {edge}, Seite {face}: in einer Flucht");
                    else Assert.True(Shapes.FaceFull(next, face ^ 1), $"Kante {edge}, Seite {face}: an die breite Fläche mit dem Rücken");
                    ushort flat = Shapes.PlacedAt(map, o.Offset(dx, dy, dz), slab, 0, face, spot, false);
                    Assert.True(Shapes.SideOf(flat) < 2, "ohne Umschalt liegt er");
                }
            }
        }
        map.SetBlock(o, Shapes.Slab(7, 0));
        Assert.Equal(Shapes.Slab(3, W), Shapes.PlacedAt(map, o.Offset(0, 1, 0), slab, 0, Top, new PlaceSpot(1, 0, 8), true), "auf einem liegenden zählt der Punkt");
        Assert.Equal(Shapes.Stair(3, 1), Shapes.PlacedAt(map, o.Offset(0, 1, 0), Shapes.Stair(3), 1, Top, new PlaceSpot(1, 0, 8), true), "Treppen kümmert Umschalt nicht");
    }

    /// <summary>Über Server und Spiel: frei auf dem Boden, unter der Decke, bündig weiter, gegenüber voll, an Truhe und Herd.</summary>
    [Test]
    public static void PlayersBuildThinWalls()
    {
        using var rig = new Rig();
        ushort slab = Shapes.Slab(12), stove = Stoves.Kinds[0].First;
        rig.Build((rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(3, -1), BlockIds.Stone), (rig.At(1, 3), BlockIds.Stone),
            (rig.At(2).Offset(0, 0, 2), BlockIds.Chest), (rig.At(1).Offset(0, 0, -2), stove));
        void Put(BlockPos at, int face, int x, int y, int z, ushort expected, string what)
        {
            rig.Hold(slab, 4);
            rig.Client.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 0.5), (float)LookEast, 0, sneak: true); // gleich davor: so macht es das Spiel
            rig.Client.RequestPlace(at, face, new PlaceSpot((byte)x, (byte)y, (byte)z));
            Assert.Eventually(() => rig.Block(at) == expected && rig.Client.Inventory[0].Count == 3, rig.Pump, what);
        }
        Put(rig.At(1), Top, 9, 0, 1, Shapes.Slab(12, 2), "frei auf dem Boden, an der Nordkante");
        Put(rig.At(2), East, 0, 9, 7, Shapes.Slab(12, 2), "daneben in derselben Flucht");
        Put(rig.At(2, 1), Top, 1, 0, 4, Shapes.Slab(12, 2), "darüber auch");
        Put(rig.At(1, 2), Under, 15, 15, 8, Shapes.Slab(12, 3), "unter der Decke an der Ostkante");
        Put(rig.At(1), Top, 9, 0, 15, BlockIds.DryStoneWall, "der zweite gegenüber macht den Block voll");
        Put(rig.At(2).Offset(0, 0, 1), North, 8, 3, 15, Shapes.Slab(12, 4), "an der Truhe, mit dem Rücken zu ihr");
        Put(rig.At(1).Offset(0, 0, -1), South, 8, 3, 0, Shapes.Slab(12, 2), "am Herd ebenso");
        Assert.True(rig.Client.Container is null, "und kein Fenster geht auf");
    }

    [Test]
    public static void PlayersPlaceStairsAndSlabs()
    {
        using var rig = new Rig();
        rig.Build((rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone), (rig.At(3, 1), BlockIds.Stone), (rig.At(0, -1), BlockIds.Stone));
        PlaceSpot low = new(8, 3, 8), high = new(8, 12, 8);
        void Put(BlockPos at, int face, PlaceSpot spot, ushort expected, string what)
        {
            rig.Client.RequestPlace(at, face, spot);
            Assert.Eventually(() => rig.Block(at) == expected, rig.Pump, what);
        }
        rig.Hold(Shapes.Stair(12), 4);
        Put(rig.At(1), Top, high, Shapes.Stair(12, 1), "steigt vom Spieler weg nach Osten");
        Put(rig.At(2, 1), West, high, Shapes.Stair(12, 1, true), "an der oberen Hälfte der Wand kopfüber");
        rig.Client.RequestBreak(rig.At(2, 1));
        Assert.Eventually(() => rig.Block(rig.At(2, 1)) == BlockIds.Air, rig.Pump, "abgebaut");
        rig.Build((rig.At(1), BlockIds.Air));

        rig.Hold(Shapes.Slab(0), 6);
        Put(rig.At(2), West, high, Shapes.Slab(0, 1), "obere Hälfte der Wand");
        Put(rig.At(2), Under, low, BlockIds.Planks, "der zweite macht ihn voll");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 4, rig.Pump, "zwei verbraucht");
        Put(rig.At(1), Top, low, Shapes.Slab(0), "auf dem Boden");
        rig.Client.SelectSlot(1);
        rig.Server.SetSlotForTest("Anna", 1, new ItemStack(Shapes.Slab(1), 3));
        Assert.Eventually(() => rig.Client.Inventory[1].Id == Shapes.Slab(1), rig.Pump, "Birke in der Hand");
        rig.Client.RequestPlace(rig.At(1), Top, low);
        rig.Settled(BlockIds.Dirt);
        Assert.True(rig.Block(rig.At(1)) == Shapes.Slab(0) && rig.Client.Inventory[1].Count == 3, "ein anderer Baustoff passt nicht dazu und kostet nichts");

        // mit Umschalt aufrecht an die Wand, der zweite daneben macht voll
        rig.Hold(Shapes.Slab(12), 4);
        rig.Client.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 0.5), (float)LookEast, 0, sneak: true);
        rig.Settled(BlockIds.Dirt);
        Put(rig.At(2, 1), West, high, Shapes.Slab(12, 3), "aufrecht an der Wand im Osten");
        Put(rig.At(2, 1), West, high, BlockIds.DryStoneWall, "und voll");

        // nicht in Anna hinein: weder in ihre Füße noch den Halbblock voll machen, in dem sie steht
        rig.Hold(Shapes.Slab(12), 4);
        rig.Client.RequestPlace(rig.O, Top, low);
        rig.Settled(BlockIds.Dirt);
        Assert.True(rig.Block(rig.O) == BlockIds.Air && rig.Client.Inventory[0].Count == 4, "nicht in Annas Füße");
        rig.Build((rig.At(0), Shapes.Slab(12)));
        rig.Client.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y + 0.5, rig.O.Z + 0.5), (float)LookEast, 0);
        rig.Settled(BlockIds.Dirt);
        rig.Client.RequestPlace(rig.O, Top, low);
        rig.Settled(BlockIds.Dirt);
        Assert.True(rig.Block(rig.O) == Shapes.Slab(12) && rig.Client.Inventory[0].Count == 4, "auf dem Halbblock stehend wird er nicht voll");
    }

    // ---------------- Rezepte und Lexikon ----------------

    [Test]
    public static void NothingIsLostInCrafting()
    {
        var grid = new ItemStack[Recipes.GridSize];
        for (int m = 0; m < Shapes.Materials.Length; m++)
        {
            ushort block = Shapes.Materials[m].Block, stair = Shapes.Stair(m), slab = Shapes.Slab(m);
            string name = Shapes.Materials[m].Name;
            var tool = ShapeItems.ToolOf(block);
            foreach (var (made, input, amount, count) in new[] { (stair, block, 3, 4), (slab, block, 1, 2), (block, slab, 2, 1) })
            {
                if (made == stair && !Shapes.HasStairs(block)) continue;
                var r = Recipes.All.Single(x => x.Exact && x.Output.Id == made && x.Inputs[0] == input);
                Assert.True(r.Inputs.Length == amount && r.Inputs.All(i => i == input) && r.Output.Count == count && r.Amounts is null, $"{name}: {amount} zu {count}");
                Assert.Equal(made == block ? ToolKind.None : tool, r.Tool, $"{name}: Werkzeug");
                Assert.True(r.Id is >= 2000 and < 2200 or >= ShapeItems.FirstRecipe2 and < ShapeItems.FirstRecipe2 + 3 * Shapes.MoreLimit or >= ShapeItems.FirstRecipe3 and < ShapeItems.FirstRecipe3 + 3 * Shapes.ThirdLimit, "Rezeptnummer im eigenen Bereich");
                // genau so ins Raster gelegt, kommt genau das heraus
                System.Array.Fill(grid, ItemStack.Empty);
                for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(input, 1);
                if (r.ToolCell >= 0) grid[r.ToolCell] = new ItemStack(Recipes.ExampleTool(r.Tool), 1);
                Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? 0, $"{name}: das Raster gibt {ItemRegistry.Get(made).Name}");
            }
        }
        // Zwei Holzarten gemischt gehen nicht, und Eiche steht hier nicht für jedes Holz
        System.Array.Fill(grid, ItemStack.Empty);
        (grid[0], grid[3], grid[4]) = (new(BlockIds.Planks, 1), new(BlockIds.BirchPlanks, 1), new(BlockIds.Planks, 1));
        Assert.True(Recipes.Match(grid) is not { } mixed || !Shapes.Is(mixed.Output.Id), "gemischte Hölzer geben keine Treppe");
        System.Array.Fill(grid, ItemStack.Empty);
        (grid[0], grid[1], grid[2]) = (new(ItemIds.Board0, 1), new(ItemIds.Board0, 1), new(ItemIds.Board0, 1));
        Assert.Equal(BlockIds.Chute, Recipes.Match(grid)?.Output.Id ?? 0, "drei Bretter nebeneinander bleiben eine Rutsche");
        var inv = new Inventory();
        inv.Add(new ItemStack(BlockIds.BirchPlanks, 9));
        var oak = ItemCatalog.RecipesFor(Shapes.Stair(0)).Single(r => r.Inputs.Contains(BlockIds.Planks)); // daneben das Rezept aus drei Brettern
        Assert.True(!Recipes.CanMake(oak, inv) && ItemCatalog.Missing(oak, inv).All(x => x), "aus Birke keine Eichentreppe");
        Assert.True(Recipes.CanMake(ItemCatalog.RecipesFor(Shapes.Stair(1)).Single(r => r.Inputs.Contains(BlockIds.BirchPlanks)), inv), "aber eine Birkentreppe");
        Assert.True(CraftBook.For(Shapes.Stair(0)).All(r => r.Needs.All(n => n.Variants.SequenceEqual([BlockIds.Planks]) || n.Variants.SequenceEqual([(ushort)ItemIds.Board0]))), "auch der Fertiger nimmt für Eiche nur Eiche");
        Assert.True(CraftBook.CanMake(Shapes.Slab(7)) && !CraftBook.All.Any(r => !Selfcraft.Core.Content.HandIds.IsCabinetDoor(r.Output) && r.Needs.Any(n => n.Variants.Any(Shapes.IsSlab))), "der Fertiger klebt keine Halbblöcke zusammen");
    }

    /// <summary>Gilt für alle Rezepte im Spiel: So hingelegt, wie die Karte es zeigt, kommt heraus, was darauf steht.</summary>
    [Test]
    public static void EveryRecipeFindsItself()
    {
        var bad = new List<string>();
        foreach (var r in Recipes.All)
        {
            var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(r.Inputs[i], r.Amount(i));
            if (r is { Tool: ToolKind.Knife, Inputs: [ItemIds.HiveFrame] }) grid[r.SlotOf(0)] = Frames.Full; // aus einem leeren gibt es nichts zu schneiden
            for (int k = 0; k < r.Tools.Length; k++) grid[r.ToolCellOf(k)] = new ItemStack(Recipes.ExampleTool(r.Tools[k]), 1); // manche brauchen Hammer, Säge und Meißel
            if (Recipes.Match(grid)?.Id != r.Id) bad.Add($"{r.Id} gibt {Recipes.Match(grid)?.Id}");
        }
        Assert.Equal("", string.Join("; ", bad), "jedes Rezept findet sich selbst");
    }

    [Test]
    public static void OneEntryStandsForAllMaterials()
    {
        Assert.Equal(3, ItemCatalog.Listed.Count(d => Shapes.Is(d.Id)), "eine Treppe, ein Halbblock und ein Schornstein in der Liste");
        ushort stair = Shapes.Stair(0);
        Assert.True(Selfcraft.Core.Help.Lexicon.Find(Selfcraft.Core.Help.Lexicon.ItemPageId(stair)) is { Title: "Treppe" } page && page.About.Count == Shapes.Materials.Count(m => Shapes.HasStairs(m.Block)), "eine Seite für alle");
        for (int m = 0; m < Shapes.Materials.Length; m++)
        {
            if (!Shapes.HasStairs(Shapes.Materials[m].Block)) continue;
            ushort id = Shapes.Stair(m, 2, true);
            Assert.Equal(stair, Selfcraft.Core.Help.Lexicon.ItemFor(id), "jede Treppe in der Welt führt dorthin");
            Assert.Equal("guide:treppen", Selfcraft.Core.Help.Lexicon.HelpFor(Shapes.Stair(m)), "und die Hilfe zum Artikel");
            string name = BlockRegistry.Get(id).Name;
            Assert.True(ItemCatalog.Find(name).Any(d => d.Id == Shapes.Stair(m)), $"die Suche nach „{name}“ zeigt sie selbst");
            Assert.True(Selfcraft.Core.Help.Lexicon.Search(name).Any(p => p.Title == "Treppe"), $"das Lexikon findet „{name}“");
            Assert.Equal(Shapes.Stair(m), BodyIcons.Subject(id), "angeschaut zeigt sie sich in ihrem Baustoff");
        }
        var inv = new Inventory();
        Assert.Equal(stair, ItemCatalog.Shown(stair, inv), "ohne Vorrat die erste");
        inv.Add(new ItemStack(BlockIds.LarchPlanks, 3));
        Assert.Equal(Shapes.Stair(4), ItemCatalog.Shown(stair, inv), "sonst die, für die man etwas hat");
        inv.Add(new ItemStack(BlockIds.BrickWall, 3));
        inv.TakeOne(0); inv.TakeOne(0); inv.TakeOne(0);
        Assert.Equal(stair, ItemCatalog.Shown(stair, inv), "Ziegel ohne Hammer reichen nicht");
        Assert.True(ItemCatalog.RecipesUsing(Chisels.Of(Metal.Copper)).Count(r => Shapes.Is(r.Output.Id)) == 3, "beim Meißel steht nur je ein Beispiel");
    }

    [Test]
    public static void HandAndSlotShowTheSteps()
    {
        for (int m = 0; m < Shapes.Materials.Length; m++)
        {
            bool stairs = Shapes.HasStairs(Shapes.Materials[m].Block);
            foreach (ushort id in stairs ? [Shapes.Stair(m), Shapes.Slab(m)] : new[] { Shapes.Slab(m) })
            {
                var (x0, y0, z0, x1, y1, z1) = Models.Bounds(Models.Block(id)!);
                Assert.True(x0 == 0 && y0 == 0 && z0 == 0 && x1 == 1 && z1 == 1 && y1 == (Shapes.IsStair(id) ? 1 : 0.5f), $"{BlockRegistry.Get(id).Name}: Maße");
            }
            Assert.True(!BodyIcons.Image(stairs ? Shapes.Stair(m) : Shapes.Slab(m)).AsSpan().SequenceEqual(BodyIcons.Image(Shapes.Materials[m].Block)), "im Fach keine volle Kiste");
        }
    }

    // ---------------- Laufen ----------------

    /// <summary>Den Spieler laufen lassen; gibt je Takt Höhe der Füße und der Augen zurück.</summary>
    private static List<(double Feet, double Eye)> Walk(ChunkMap map, PlayerBody body, double seconds, double yaw, bool sneak = false, bool sprint = false, int rate = 60)
    {
        var path = new List<(double, double)>();
        body.Yaw = yaw;
        for (int i = 0; i < seconds * rate; i++)
        {
            body.Step(map, new MoveInput(1, 0, false, sprint, sneak), 1.0 / rate);
            path.Add((body.Position.Y, body.Eye.Y));
        }
        return path;
    }

    private const double LookEast = -System.Math.PI / 2, LookWest = System.Math.PI / 2;

    /// <summary>Freitreppe nach Osten: fünf Stufenblöcke ab x = 4, danach eine Ebene auf Höhe 106.</summary>
    private static ChunkMap Flight()
    {
        var map = LightTests.Floor();
        for (int z = 0; z < 10; z++)
        for (int i = 0; i < 20; i++)
        {
            for (int y = 0; y < System.Math.Min(i, 5); y++) map.SetBlock(new BlockPos(4 + i, 101 + y, z), BlockIds.Stone);
            if (i < 5) map.SetBlock(new BlockPos(4 + i, 101 + i, z), Shapes.Stair(12, 1));
        }
        return map;
    }

    [Test]
    public static void StairsAreWalkedUpAndDownWithoutJumping()
    {
        foreach (int rate in new[] { 20, 60, 144 })
        foreach (bool sprint in new[] { false, true })
        {
            var map = Flight();
            var body = new PlayerBody { Position = new Vec3d(2.5, 101, 5.5) };
            var up = Walk(map, body, 3, LookEast, sprint: sprint, rate: rate);
            string how = $"{rate} Bilder, rennt {sprint}";
            Assert.True(System.Math.Abs(body.Position.Y - 106) < 0.02 && body.Position.X > 11, $"{how}: oben angekommen ({body.Position})");
            Assert.True(up.Zip(up.Skip(1)).All(p => p.Second.Feet >= p.First.Feet - 0.02), $"{how}: hinauf nie zurückgefallen");
            // Der Blick gleitet: keine Bewegung über 12 Blöcke je Sekunde, sonst wären es bei 60 Bildern Sprünge von einem halben Block
            double fastest = up.Zip(up.Skip(1)).Max(p => System.Math.Abs(p.Second.Eye - p.First.Eye)) * rate;
            Assert.True(fastest < 12, $"{how}: der Blick springt nicht ({fastest:0.0} Blöcke je Sekunde)");

            var down = Walk(map, body, 4, LookWest, sprint: sprint, rate: rate);
            Assert.True(System.Math.Abs(body.Position.Y - 101) < 0.02 && body.Position.X < 4, $"{how}: unten angekommen ({body.Position})");
            Assert.True(down.Zip(down.Skip(1)).All(p => p.Second.Feet <= p.First.Feet + 0.02), $"{how}: hinunter nie gehüpft");
            fastest = down.Zip(down.Skip(1)).Max(p => System.Math.Abs(p.Second.Eye - p.First.Eye)) * rate;
            Assert.True(fastest < 12, $"{how}: der Blick springt auch hinunter nicht ({fastest:0.0} Blöcke je Sekunde)");
            Assert.True(System.Math.Abs(body.EyeLag) < 0.001, "am Ende steht der Blick richtig");
        }
    }

    [Test]
    public static void SlabsAreStepsButWholeBlocksAreNot()
    {
        var map = LightTests.Floor();
        for (int z = 0; z < 10; z++)
        {
            for (int x = 4; x < 7; x++) map.SetBlock(new BlockPos(x, 101, z), Shapes.Slab(12));
            for (int x = 7; x < 10; x++) map.SetBlock(new BlockPos(x, 101, z), BlockIds.Stone);
            for (int x = 10; x < 13; x++) map.SetBlock(new BlockPos(x, 102, z), Shapes.Slab(12, 1));
            for (int x = 10; x < 13; x++) map.SetBlock(new BlockPos(x, 101, z), BlockIds.Stone);
        }
        var body = new PlayerBody { Position = new Vec3d(2.5, 101, 5.5) };
        Walk(map, body, 3, LookEast);
        Assert.True(System.Math.Abs(body.Position.Y - 102) < 0.02 && body.Position.X is > 9 and < 10, $"Halbblock und Block hinauf, vor dem oberen Halbblock (ein ganzer Block hoch) ist Schluss ({body.Position})");
        // Schleichen: eine Stufe hinunter geht, über eine Kante von einem ganzen Block nicht
        var edge = new PlayerBody { Position = new Vec3d(8.5, 102, 5.5) };
        edge.Step(map, default, 1.0 / 60);
        Walk(map, edge, 3, LookWest, sneak: true);
        Assert.True(System.Math.Abs(edge.Position.Y - 101.5) < 0.02 || System.Math.Abs(edge.Position.Y - 101) < 0.02, $"schleichend auf den Halbblock hinunter ({edge.Position})");
        var brink = new PlayerBody { Position = new Vec3d(8.5, 102, 9.2) };
        brink.Step(map, default, 1.0 / 60);
        Walk(map, brink, 3, System.Math.PI, sneak: true);
        Assert.True(System.Math.Abs(brink.Position.Y - 102) < 0.02 && brink.Position.Z < 10.3, $"schleichend nicht über die Kante ({brink.Position})");
        // Unter einer niedrigen Decke geht es nicht hinauf
        for (int z = 0; z < 10; z++) map.SetBlock(new BlockPos(3, 103, z), BlockIds.Stone);
        for (int z = 0; z < 10; z++) map.SetBlock(new BlockPos(4, 103, z), BlockIds.Stone);
        var low = new PlayerBody { Position = new Vec3d(2.5, 101, 5.5) };
        Walk(map, low, 2, LookEast);
        Assert.True(low.Position.Y < 101.1 && low.Position.X < 3.8, "unter zwei Blöcken Höhe passt man nicht auf den Halbblock");
    }

    [Test]
    public static void AnimalsAndMonstersTakeTheStairs()
    {
        var map = Flight();
        foreach (var (half, height) in new[] { (0.45, 0.9), (0.3, 1.8), (0.9, 1.6) })
        {
            var body = new EntityBody(half, height) { Position = new Vec3d(2.2, 101, 5.5), StepHeight = PlayerBody.StepHeight };
            for (int i = 0; i < 110; i++) body.Step(map, 1, 0, 2.5, false, 1.0 / 20);
            Assert.True(System.Math.Abs(body.Position.Y - 106) < 0.05, $"Breite {2 * half}: ohne Sprung oben ({body.Position})");
            double most = 0;
            for (int i = 0; i < 160; i++)
            {
                double y = body.Position.Y;
                body.Step(map, -1, 0, 2.5, false, 1.0 / 20);
                most = System.Math.Max(most, y - body.Position.Y);
            }
            Assert.True(System.Math.Abs(body.Position.Y - 101) < 0.05 && most < 0.6, $"Breite {2 * half}: Stufe für Stufe hinunter ({body.Position}, größter Schritt {most:0.00})");
            var cart = new EntityBody(half, height) { Position = new Vec3d(2.2, 101, 5.5) };
            for (int i = 0; i < 100; i++) cart.Step(map, 1, 0, 2.5, false, 1.0 / 20);
            Assert.True(cart.Position.Y < 101.05, "ein Karren bleibt vor der Treppe stehen");
        }
    }

    // ---------------- Zusammenspiel ----------------

    [Test]
    public static void ThingsHoldOnlyOnWholeFaces()
    {
        var map = LightTests.Floor();
        var at = new BlockPos(5, 110, 5); // Fackel hier, das Bauteil darunter oder daneben
        ushort torch = BlockIds.Torch;
        bool Holds(BlockPos part, ushort shape, ushort thing)
        {
            map.SetBlock(part, shape);
            bool holds = thing == torch ? Chiseled.Supports(map, part) : Lamps.Holds(map, at, thing);
            map.SetBlock(part, BlockIds.Air);
            return holds;
        }
        var under = at.Offset(0, -1, 0);
        Assert.True(!Holds(under, Shapes.Slab(0), torch), "auf dem unteren Halbblock schwebte die Fackel");
        Assert.True(Holds(under, Shapes.Slab(0, 1), torch), "auf dem oberen steht sie");
        Assert.True(!Holds(under, Shapes.Stair(0), torch) && Holds(under, Shapes.Stair(0, 0, true), torch), "auf der Treppe nur kopfüber");
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            var wall = at.Offset(dx, 0, dz);
            ushort hung = Lamps.WallTorch(torch, f);
            for (int side = 0; side < Shapes.SlabStates; side++)
                Assert.Equal(side == (f + 2 & 3) + 2, Holds(wall, Shapes.Slab(0, side), hung), $"Wandfackel im {f}: nur am Halbblock, dessen Fläche an sie grenzt ({side})");
            for (int stair = 0; stair < 4; stair++)
                Assert.Equal(stair == (f + 2 & 3), Holds(wall, Shapes.Stair(0, stair), hung), $"Wandfackel im {f}: nur am Rücken der Treppe ({stair})");
            map.SetBlock(wall, Shapes.Slab(0, (f + 2 & 3) + 2));
            Assert.True(Ladders.Holds(map, at, LadderKind.Stick, f), "die Leiter auch");
            map.SetBlock(wall, Shapes.Slab(0, 0));
            Assert.True(!Ladders.Holds(map, at, LadderKind.Stick, f), "aber nicht am liegenden Halbblock");
            map.SetBlock(wall, BlockIds.Air);
        }
        // Decke: Hängelampe und Kabel halten an der Unterseite von unterem Halbblock und aufrechter Treppe
        var above = at.Offset(0, 1, 0);
        ushort lamp = Lamps.Make(Lamps.Kinds.First(k => k.Ceiling), Mount.Ceiling), cable = Cables.Make(Cables.Kinds[0], 2);
        foreach (var (shape, holds) in new[] { (Shapes.Slab(0), true), (Shapes.Slab(0, 1), false), (Shapes.Slab(0, 3), false), (Shapes.Stair(0, 2), true), (Shapes.Stair(0, 2, true), false) })
        {
            map.SetBlock(above, shape);
            Assert.True(Lamps.Holds(map, at, lamp) == holds && Cables.Holds(map, at, cable) == holds, $"{BlockRegistry.Get(shape).Key}: hält Hängelampe und Kabel {holds}");
        }
        map.SetBlock(above, BlockIds.Air);
        // Innenecke: auch ihre zweite Seite ist eine ganze Fläche
        var corner = at.Offset(-1, 0, 0);
        map.SetBlock(corner, Shapes.Stair(0, 0));
        Assert.True(!Lamps.Holds(map, at, Lamps.WallTorch(torch, 3)), "an der Seite einer geraden Treppe nicht");
        map.SetBlock(corner.Offset(0, 0, 1), Shapes.Stair(0, 1));
        Assert.True(Lamps.Holds(map, at, Lamps.WallTorch(torch, 3)), "an der Seite der Innenecke schon");
    }

    [Test]
    public static void RoomsOfPartsAreTight()
    {
        var inside = new BlockPos(3, 101, 3);
        foreach (var (part, what) in new[] { (Shapes.Slab(0), "Halbblöcke unten"), (Shapes.Slab(0, 1), "Halbblöcke oben"), (Shapes.Stair(12, 1), "Treppen"), (Shapes.Stair(12, 2, true), "Treppen kopfüber") })
        {
            var room = Rooms.Find(Room((_, _) => part), inside);
            Assert.True(room.IsRoom && room.IsCellar && room.Cells == 7 * 7 * 3 && room.SkylightShare == 0, $"Decke aus: {what} ({room})");
        }
        Assert.True(!Rooms.Find(Room((x, z) => (x, z) == (3, 3) ? BlockIds.Air : Shapes.Slab(0)), inside).IsRoom, "mit Loch nicht");
        // Wand aus aufrechten Halbblöcken: dicht, wenn sie an der Blockgrenze steht; quer gestellt bleibt ein Spalt
        foreach (var (side, tight) in new[] { (3, true), (5, true), (2, false) })
        {
            var map = Room((_, _) => BlockIds.Stone);
            for (int y = 101; y <= 103; y++)
            for (int z = 0; z <= 6; z++) map.SetBlock(new BlockPos(-1, y, z), Shapes.Slab(0, side));
            Assert.Equal(tight, Rooms.Find(map, inside).IsRoom, $"Wand aus aufrechten Halbblöcken in Lage {side}");
        }
        // Wer auf einem Halbblock steht, dessen Füße im Block des Halbblocks sind, ist auch im Raum
        var floor = Room((_, _) => BlockIds.Stone);
        floor.SetBlock(inside, Shapes.Slab(0));
        Assert.True(Rooms.Find(floor, inside).IsRoom, "auf dem Halbblock stehend ist man im Raum");
        // Fenster aus einer Treppe zwischen zwei Räumen: die Treppe selbst lässt nichts durch
        Assert.True(Rooms.IsCooling(Shapes.Slab(12)) && !Rooms.IsCooling(Shapes.Slab(0)), "Stein kühlt den Keller, Holz nicht");
    }

    [Test]
    public static void PartsBehaveLikeTheirMaterial()
    {
        for (int m = 0; m < Shapes.Materials.Length; m++)
        {
            ushort full = Shapes.Materials[m].Block;
            var def = BlockRegistry.Get(full);
            foreach (ushort id in new[] { Shapes.Stair(m), Shapes.Stair(m, 3, true), Shapes.Slab(m), Shapes.Slab(m, 4) })
            {
                if (!Shapes.HasStairs(full) && !Shapes.Is(id)) continue;
                var part = BlockRegistry.Get(id);
                Assert.Equal(Core.Audio.Sounds.Ground(full), Core.Audio.Sounds.Ground(id), $"{part.Name}: klingt wie {def.Name}");
                Assert.True(part.Material == def.Material && part.NeedsTool == def.NeedsTool && part.MinTier == def.MinTier && part.Solid && !part.Replaceable, $"{part.Name}: Werkzeug wie bei {def.Name}");
                Assert.Equal(Blazes.BurnSeconds(full), Blazes.BurnSeconds(id), $"{part.Name}: brennt wie {def.Name}");
                Assert.True(Core.Time.Weather.StopsRain(id), "hält Regen ab");
                Assert.Equal(Shapes.FaceFull(id, 2), Core.Time.Weather.HoldsSnow(id), "Schnee nur auf ganzer Oberseite");
            }
        }
    }

    [Test]
    public static void WaterStopsAtThemAndDoorsNeedAWholeTop()
    {
        using var rig = new Rig();
        // Rinne aus Stein über dem Boden, in der Mitte ein Bauteil: davor steht das Wasser, dahinter bleibt es trocken
        ushort[] parts = [Shapes.Slab(0), Shapes.Slab(0, 1), Shapes.Slab(0, 3), Shapes.Stair(12), Shapes.Stair(12, 1, true)];
        for (int k = 0; k < parts.Length; k++)
        {
            var row = rig.O.Offset(-3, 4 + k * 3, 0);
            var trough = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= 5; x++)
            for (int z = -1; z <= 1; z++)
            {
                trough.Add((row.Offset(x, -1, z), BlockIds.Stone));
                if (z != 0 || x is -1 or 5) trough.Add((row.Offset(x, 0, z), BlockIds.Stone));
            }
            trough.Add((row.Offset(2, 0, 0), parts[k]));
            rig.Build([.. trough]);
            rig.Build((row, BlockIds.Water));
        }
        for (int k = 0; k < parts.Length; k++)
        {
            var row = rig.O.Offset(-3, 4 + k * 3, 0);
            Assert.Eventually(() => BlockRegistry.IsLiquid(rig.Block(row.Offset(1, 0, 0))), rig.Pump, "Wasser fließt bis davor", timeoutMs: 15000);
        }
        // Gegenprobe: ohne Bauteil fließt es weiter; so lange hätte es also Zeit gehabt
        var open = rig.O.Offset(-3, 4, 0);
        rig.Server.SetBlocks((open.Offset(2, 0, 0), BlockIds.Air)); // nicht auf die Luft warten: Das Wasser kann schon nachgelaufen sein
        Assert.Eventually(() => BlockRegistry.IsLiquid(rig.Block(open.Offset(3, 0, 0))), rig.Pump, "ohne Bauteil fließt es durch", timeoutMs: 15000);
        for (int k = 1; k < parts.Length; k++)
        {
            var row = rig.O.Offset(-3, 4 + k * 3, 0);
            Assert.True(rig.Block(row.Offset(2, 0, 0)) == parts[k] && rig.Block(row.Offset(3, 0, 0)) == BlockIds.Air, $"{BlockRegistry.Get(parts[k]).Key}: hält das Wasser auf");
        }

        // Türen stehen nur auf einer ganzen Oberseite
        rig.Hold(BlockIds.WoodDoor, 2);
        foreach (var (part, stands) in new[] { (Shapes.Slab(0), false), (Shapes.Stair(12), false), (Shapes.Slab(0, 1), true), (Shapes.Stair(12, 0, true), true) })
        {
            rig.Build((rig.At(2, -1), part), (rig.At(2), BlockIds.Air), (rig.At(2, 1), BlockIds.Air));
            rig.Client.RequestPlace(rig.At(2), Top, new PlaceSpot(8, 0, 8));
            rig.Settled(BlockIds.Dirt);
            Assert.Equal(stands, Doors.IsDoor(rig.Block(rig.At(2))), $"Tür auf {BlockRegistry.Get(part).Key}");
        }
    }

    // ---------------- Licht ----------------

    /// <summary>Steinraum innen (0..6, 101..103, 0..6) mit Wänden bis 105; <paramref name="part"/> liefert die Decke auf Höhe 104.</summary>
    private static ChunkMap Room(Func<int, int, ushort> part)
    {
        var map = LightTests.Floor();
        for (int i = -1; i <= 7; i++)
        for (int y = 101; y <= 105; y++)
            foreach (var p in new BlockPos[] { new(i, y, -1), new(i, y, 7), new(-1, y, i), new(7, y, i) }) map.SetBlock(p, BlockIds.Stone);
        for (int x = 0; x <= 6; x++)
        for (int z = 0; z <= 6; z++)
            map.SetBlock(new BlockPos(x, 104, z), part(x, z));
        return map;
    }

    [Test]
    public static void ACeilingOfPartsKeepsTheDaylightOut()
    {
        for (int side = 0; side < 2; side++)
        {
            ushort slab = Shapes.Slab(0, side);
            var map = Room((_, _) => slab);
            Assert.Equal(0, LightRegion.At(map, 3, 101, 3).Sky, $"Decke aus Halbblöcken in Lage {side}: innen dunkel");
            Assert.Equal(side == 0 ? 15 : 0, LightRegion.At(map, 3, 104, 3).Sky, $"Lage {side}: das Licht im Block selbst kommt von seiner offenen Seite");
        }
        for (int facing = 0; facing < 4; facing++)
            foreach (bool up in new[] { false, true })
            {
                var map = Room((_, _) => Shapes.Stair(12, facing, up));
                Assert.Equal(0, LightRegion.At(map, 3, 101, 3).Sky, $"Decke aus Treppen nach {facing}, kopfüber {up}: innen dunkel");
                Assert.Equal(up ? 0 : 15, LightRegion.At(map, 3, 104, 3).Sky, "die Treppe selbst ist nicht schwarz");
            }
        // Ecken jeder Art und Halbblöcke, unten und oben im Wechsel, berühren sich nur an Kanten: auch das ist dicht
        Assert.Equal(0, LightRegion.At(Room((x, z) => Shapes.Stair(0, (x * 3 + z * 5) & 3)), 3, 101, 3).Sky, "Treppen in allen Richtungen: innen dunkel");
        Assert.Equal(0, LightRegion.At(Room((x, _) => Shapes.Slab(0, x & 1)), 3, 101, 3).Sky, "Halbblöcke unten und oben im Wechsel: innen dunkel");
        Assert.True(LightRegion.At(Room((x, z) => (x, z) == (3, 3) ? BlockIds.Air : Shapes.Slab(0)), 3, 101, 3).Sky == 15, "ein Loch in der Decke lässt den Tag herein");
        Assert.True(LightRegion.At(Room((_, _) => Shapes.Slab(0, 2)), 3, 101, 3).Sky == 15, "aufrechte Halbblöcke sind kein Dach");
        // Über dem Ausschnitt entscheidet allein die Kennung: 20 Blöcke unter der Decke gilt dasselbe
        var high = LightTests.Floor();
        for (int x = -24; x <= 30; x++)
        for (int z = -24; z <= 30; z++)
            high.SetBlock(new BlockPos(x, 121, z), (x & 1) == 0 ? Shapes.Slab(0) : Shapes.Stair(0, z & 3, true));
        Assert.Equal(0, LightRegion.At(high, 3, 101, 3).Sky, "auch weit unter einer Decke aus Bauteilen dunkel");
    }

    [Test]
    public static void WallsOfPartsKeepLightInAndOut()
    {
        // Raum aus Stein, dessen Westwand (x = −1) aus Bauteilen besteht; eine Fackel innen
        foreach (ushort part in new[] { Shapes.Slab(0, 3), Shapes.Slab(0, 5), Shapes.Stair(0, 1), Shapes.Stair(0, 3), Shapes.Stair(0, 3, true) })
        {
            var map = Room((_, _) => BlockIds.Stone);
            for (int y = 101; y <= 103; y++)
            for (int z = 0; z <= 6; z++)
                map.SetBlock(new BlockPos(-1, y, z), part);
            map.SetBlock(new BlockPos(1, 101, 3), BlockIds.Torch);
            Assert.Equal(0, LightRegion.At(map, 3, 101, 3).Sky, $"{BlockRegistry.Get(part).Key}: kein Tageslicht durch die Wand");
            Assert.Equal(0, LightRegion.At(map, -2, 101, 3).Block, $"{BlockRegistry.Get(part).Key}: kein Fackellicht nach draußen");
        }
        // quer gestellt lässt der Halbblock die halbe Öffnung frei
        var gap = Room((_, _) => BlockIds.Stone);
        gap.SetBlock(new BlockPos(-1, 101, 3), Shapes.Slab(0, 2));
        Assert.True(LightRegion.At(gap, 0, 101, 3).Sky > 0, "neben einem quer gestellten Halbblock fällt Licht herein");
    }

    [Test]
    public static void RoofsKeepTheSkyOut()
    {
        foreach (ushort roof in new[] { Roofs.Slope(RoofKind.Thatch), Roofs.Ridge(RoofKind.Slate, 1) })
            Assert.Equal(0, LightRegion.At(Room((_, _) => roof), 3, 101, 3).Sky, $"{BlockRegistry.Get(roof).Key}: unter dem Dach dunkel");
    }

    /// <summary>Bunt gemischte Bauteile, Stein, Luft und Fackeln in Schichten über der Ebene, damit an jeder Stelle andere Ecken entstehen.</summary>
    private static ChunkMap Jumble(int seed)
    {
        var map = LightTests.Floor();
        var random = new Random(seed);
        for (int y = 101; y <= 126; y++)
        for (int z = -20; z < 52; z++)
        for (int x = -4; x < 64; x++)
        {
            int roll = random.Next(100), material = random.Next(Shapes.Materials.Length);
            ushort id = roll < 25 && Shapes.HasStairs(Shapes.Materials[material].Block) ? Shapes.Stair(material, random.Next(4), random.Next(4) == 0)
                : roll < 40 ? Shapes.Slab(material, random.Next(Shapes.SlabStates))
                : roll < 45 ? BlockIds.Stone : roll < 46 ? BlockIds.Torch : BlockIds.Air;
            if (id != BlockIds.Air) map.SetBlock(new BlockPos(x, y, z), id);
        }
        return map;
    }

    [Test]
    public static void NoSeamsBetweenChunks()
    {
        const int S = WorldConstants.ChunkSize, M = LightRegion.Margin + 1;
        for (int seed = 1; seed <= 3; seed++)
        {
            var map = Jumble(seed);
            // Dieselben Stellen aus drei Ausschnitten: linker Chunk, rechter Chunk, beide zusammen mit doppeltem Rand
            var left = LightRegion.Compute(map, -M, 96 - M, -M, S + 2 * M, S + 2 * M, S + 2 * M);
            var right = LightRegion.Compute(map, S - M, 96 - M, -M, S + 2 * M, S + 2 * M, S + 2 * M);
            var wide = LightRegion.Compute(map, -2 * M, 96 - 2 * M, -2 * M, 2 * S + 4 * M, S + 4 * M, S + 4 * M);
            for (int y = 95; y <= 128; y++)
            for (int z = -1; z <= S; z++)
            for (int x = -1; x <= 2 * S; x++)
                foreach (var (part, name) in new[] { (left, "links"), (right, "rechts") })
                {
                    if (part == left ? x > S : x < S - 1) continue;
                    Assert.True(part.SkyAt(x, y, z) == wide.SkyAt(x, y, z) && part.BlockLightAt(x, y, z) == wide.BlockLightAt(x, y, z),
                        $"Mischung {seed}, {name} an ({x}, {y}, {z}): {part.SkyAt(x, y, z)}/{part.BlockLightAt(x, y, z)} statt {wide.SkyAt(x, y, z)}/{wide.BlockLightAt(x, y, z)}");
                }
        }
    }

    /// <summary>
    /// Säße die Ecke eines Dreiecks mitten auf der Kante eines anderen, blitzte dort beim Bewegen der Hintergrund durch. Geprüft an einzelnen
    /// Bauteilen und an Ringen mit Außen- und Innenecken; dazu zeigt jedes Dreieck nach außen, die Schatten gehen ineinander über, und die Flächen ergeben zusammen den Körper.
    /// </summary>
    [Test]
    public static void NoCornerSitsOnAnEdge()
    {
        void Check(Action<ChunkMap> build, double volume, string what)
        {
            var map = new ChunkMap();
            for (int c = 0; c < 9 * WorldConstants.ChunkColumnHeight; c++) map.PutChunk(new Chunk(new ChunkPos(c % 3 - 1, c / 9, c / 3 % 3 - 1), BlockIds.Air));
            build(map);
            var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
            Vec3d P(int i) => new(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
            var points = Enumerable.Range(0, m.VertexCount).Select(P).Distinct().ToList();
            double sum = 0;
            for (int t = 0; t < m.Indices.Count; t += 3)
            {
                Vec3d a = P(m.Indices[t]), b = P(m.Indices[t + 1]), c = P(m.Indices[t + 2]);
                int i = m.Indices[t] * 3;
                Vec3d n = new(m.Normals[i], m.Normals[i + 1], m.Normals[i + 2]), turn = Cross(b - a, c - a);
                Assert.True(Dot(turn, n) < 0, $"{what}: ein Dreieck zeigt nach innen"); // Umlaufsinn wie bei vollen Blöcken
                sum -= Dot(a, Cross(b, c)) / 6;
                foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
                    foreach (var x in points)
                        if (x != p && x != q && Cross(x - p, q - p).Length < 1e-6 && Dot(x - p, x - q) < 0) throw new Exception($"{what}: Ecke {x} liegt auf der Kante {p} bis {q}");
            }
            foreach (var same in Enumerable.Range(0, m.VertexCount).GroupBy(i => (P(i), m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2])))
                Assert.True(same.Max(i => m.Shades[i]) - same.Min(i => m.Shades[i]) < 1e-4f, $"{what}: an {same.Key} stoßen zwei Schatten aneinander");
            Assert.True(System.Math.Abs(sum - volume) < 1e-3, $"{what}: die Flächen schließen {sum:0.###} Blöcke ein statt {volume}");
        }
        static double Dot(Vec3d a, Vec3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        static Vec3d Cross(Vec3d a, Vec3d b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        var at = new BlockPos(9, 105, 9);
        Check(map => map.SetBlock(at, BlockIds.Stone), 1, "voller Block");
        for (int state = 0; state < 14; state++)
            Check(map => map.SetBlock(at, (ushort)(Shapes.Stair(12) + state)), state < 8 ? 0.75 : 0.5, $"Lage {state}");
        // Schornstein: der Zug ist einen halben Block breit, oben steht der Kranz ringsum einen Pixel vor, vier Pixel hoch
        const double bore = 0.25, crown = 0.25 * (1.125 * 1.125 - 1);
        Check(map => map.SetBlock(at, Shapes.Chimney(12)), 1 - bore + crown, "Schornstein");
        Check(map => { for (int y = 0; y < 3; y++) map.SetBlock(at.Offset(0, y, 0), Shapes.Chimney(12)); }, 3 * (1 - bore) + crown, "drei Schornsteinblöcke");
        foreach (bool upsideDown in new[] { false, true })
            foreach (bool inward in new[] { false, true })
                Check(map =>
                {
                    for (int k = 0; k < 4; k++)
                        foreach (var (x, z, facing) in new[] { (k, 3, 0), (k, 0, 2), (0, k, 1), (3, k, 3) })
                            if (x is 0 or 3 != z is 0 or 3 || facing is 0 or 2) map.SetBlock(at.Offset(x, 0, z), Shapes.Stair(12, inward ? facing : facing ^ 2, upsideDown));
                }, 8 * 0.75 + 4 * (inward ? 0.625 : 0.875), $"Ring, {(upsideDown ? "kopfüber, " : "")}{(inward ? "Außenecken" : "Innenecken")}");
    }

    [Test]
    public static void FlatSlabFloorsMeetWithoutAnEdge()
    {
        const int S = WorldConstants.ChunkSize;
        // Boden aus Halbblöcken über die Chunkgrenze x = 32, mit Fackel daneben und halbem Dach darüber
        var map = LightTests.Floor();
        for (int x = 0; x < 2 * S; x++)
        for (int z = 0; z < S; z++)
        {
            map.SetBlock(new BlockPos(x, 101, z), Shapes.Slab(0));
            if (z < 12) map.SetBlock(new BlockPos(x, 105, z), Shapes.Stair(0, 2));
        }
        map.SetBlock(new BlockPos(30, 102, 6), BlockIds.Torch);
        Dictionary<(float Z, float Light, float Sky, float Shade), int> Rim(int chunk, float x)
        {
            var m = ChunkMesher.Build(map, new ChunkPos(chunk, 3, 0)).Opaque;
            var rim = new Dictionary<(float, float, float, float), int>();
            for (int i = 0; i < m.VertexCount; i++)
                if (m.Normals[i * 3 + 1] == 1 && m.Positions[i * 3] == x && m.Positions[i * 3 + 1] == 5.5f)
                {
                    var key = (m.Positions[i * 3 + 2], m.BlockLight[i], m.SkyLight[i], m.Shades[i]);
                    rim[key] = rim.GetValueOrDefault(key) + 1;
                }
            return rim;
        }
        var a = Rim(0, S);
        var b = Rim(1, 0);
        Assert.True(a.Count > 20, $"Ecken an der Grenze gefunden ({a.Count})");
        Assert.True(a.Count == b.Count && a.All(p => b.GetValueOrDefault(p.Key) == p.Value), "beide Chunks haben an der Grenze dasselbe Licht und denselben Schatten");
    }
}
