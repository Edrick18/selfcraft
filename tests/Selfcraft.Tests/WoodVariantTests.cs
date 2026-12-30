using Selfcraft.Core.Content;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.BagServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Möbel je Holzsorte: Jedes Holz verhält sich wie Eiche und bleibt beim Setzen, Abbauen und Speichern das eigene.</summary>
public static class WoodVariantTests
{
    private static IEnumerable<(ushort Oak, ushort Id, int Wood)> Variants() =>
        from oak in WoodVariants.OakStates
        from wood in WoodsOf(oak).Skip(1)
        select (oak, WoodVariants.In(oak, wood), wood);

    /// <summary>Die Hölzer, in denen es das Stück gibt, Eiche zuerst, alte und uralte Bretter zuletzt.</summary>
    internal static IEnumerable<int> WoodsOf(ushort oak) => WoodVariants.Kin(oak).Select(WoodVariants.Of);

    /// <summary>Die Gegenstände der Familien in Eiche.</summary>
    private static ushort[] OakItems() => [.. WoodVariants.OakStates.Where(o => ItemCatalog.Listed.Any(d => d.Id == o) || o == Stowage.CrateOpen)];

    [Test]
    public static void TheIdsStayAsTheyWereGivenOut()
    {
        Assert.Equal((ushort)30000, WoodVariants.In(BlockIds.WoodDoor, 1), "Birkentür");
        Assert.Equal((ushort)30175, WoodVariants.In(BlockIds.WoodDoor + 15, 11), "letzte Tür");
        Assert.Equal((ushort)30176, WoodVariants.In(BlockIds.WoodHatch, 1), "Falltüren ab 30176");
        Assert.Equal((ushort)30351, WoodVariants.In(BlockIds.WoodHatch + 15, 11), "letzte Falltür");
        Assert.Equal((ushort)30352, WoodVariants.In(Ladders.ItemOf(LadderKind.Wood), 1), "Leitern ab 30352");
        Assert.Equal((ushort)30395, WoodVariants.In(Ladders.Make(LadderKind.Wood, 3), 11), "letzte Leiter");
        Assert.Equal((ushort)30803, WoodVariants.In(Stowage.Crate, 1), "Kisten ab 30803");
        Assert.Equal((ushort)30890, WoodVariants.In(Stowage.CrateOpen + 3, 11), "letzte Kiste");
        Assert.Equal((ushort)30891, WoodVariants.In(Shelves.Cupboard, 1), "Schränke ab 30891");
        Assert.Equal((ushort)30978, WoodVariants.In(Shelves.Cupboard + 7, 11), "letzter Schrank");
        Assert.Equal((ushort)30396, WoodVariants.In(DecoShelf.BookShelf0, 1), "Bücherregale ab 30396");
        Assert.Equal((ushort)30571, WoodVariants.In(DecoShelf.BookShelf0 + 15, 11), "letztes Bücherregal");
        Assert.Equal((ushort)30572, WoodVariants.In(DecoShelf.ScrollRack0, 1), "Rollenregale ab 30572");
        Assert.Equal((ushort)30615, WoodVariants.In(DecoShelf.ScrollRack0 + 3, 11), "letztes Rollenregal");
        Assert.Equal((ushort)30616, WoodVariants.In(TrophyIds.Mount, 1), "Halterungen ab 30616");
        Assert.Equal((ushort)30747, WoodVariants.In((ushort)(TrophyIds.MountEnd - 1), 11), "letzte Halterung");
        Assert.Equal((ushort)30748, WoodVariants.In(TrophyIds.Figurehead, 1), "Galionsfiguren ab 30748");
        Assert.Equal((ushort)30802, WoodVariants.In((ushort)(TrophyIds.FigureheadEnd - 1), 11), "letzte Galionsfigur");
        Assert.Equal((ushort)40800, WoodVariants.In(BlockIds.WoodDoor, WoodVariants.Aged), "Tür aus alten Brettern");
        Assert.Equal((ushort)40831, WoodVariants.In(BlockIds.WoodDoor + 15, WoodVariants.VeryAged), "letzte Tür aus uralten");
        Assert.Equal((ushort)40832, WoodVariants.In(BlockIds.WoodHatch, WoodVariants.Aged), "Falltüren ab 40832");
        Assert.Equal((ushort)40864, WoodVariants.In(Ladders.ItemOf(LadderKind.Wood), WoodVariants.Aged), "Leitern ab 40864");
        Assert.Equal((ushort)40880, WoodVariants.In(Shelves.Cupboard, WoodVariants.Aged), "Schränke ab 40880");
        Assert.Equal((ushort)40896, WoodVariants.In(DecoShelf.BookShelf0, WoodVariants.Aged), "Bücherregale ab 40896");
        Assert.Equal((ushort)40928, WoodVariants.In(DecoShelf.ScrollRack0, WoodVariants.Aged), "Rollenregale ab 40928");
        Assert.Equal((ushort)40936, WoodVariants.In(TrophyIds.Mount, WoodVariants.Aged), "Halterungen ab 40936");
        Assert.Equal((ushort)40960, WoodVariants.In(Stowage.Crate, WoodVariants.Aged), "Kisten ab 40960");
        Assert.Equal((ushort)40967, WoodVariants.In(Stowage.CrateOpen + 3, WoodVariants.Aged), "letzte Kiste");
        Assert.True(WoodVariants.In(Stowage.Crate, WoodVariants.VeryAged) == Stowage.Crate && WoodVariants.In(TrophyIds.Figurehead, WoodVariants.Aged) == TrophyIds.Figurehead,
            "wie in Vintage Story: keine Kiste aus uralten Brettern, keine Galionsfigur aus alten");
        Assert.True(Variants().Select(v => v.Id).Distinct().Count() == Variants().Count(), "keine Kennung doppelt");
        foreach (var (oak, id, wood) in Variants())
            Assert.True(BlockRegistry.Exists(id) && WoodVariants.Oak(id) == oak && WoodVariants.Of(id) == wood && WoodVariants.Of(oak) == 0, $"{id}: hin und zurück");
        var trees = Trees.AllPlanks.ToArray();
        Assert.Equal(WoodVariants.Woods, trees.Length, "zwölf Hölzer");
        for (int w = 1; w < WoodVariants.Woods; w++)
        {
            var door = BlockRegistry.Get(WoodVariants.In(BlockIds.WoodDoor, w));
            Assert.Equal("wood_door_" + BlockRegistry.Get(trees[w]).Key.Replace("_planks", ""), door.Key, "Schlüssel in der Reihenfolge der Bretter");
            Assert.Equal("Tür aus " + Trees.All.First(t => t.Planks == trees[w]).Name, door.Name, "Name");
        }
    }

    /// <summary>Paritätsprobe: Jede Regel antwortet für jedes Holz wie für Eiche, Kennungen im selben Holz.</summary>
    [Test]
    public static void EveryWoodFollowsTheRulesOfOak()
    {
        foreach (var (oak, v, _) in Variants())
        {
            var (a, b) = (BlockRegistry.Get(oak), BlockRegistry.Get(v));
            ushort L(ushort id) => WoodVariants.Like(v, id);
            void Same<T>(T x, T y, string what) => Assert.Equal(x, y, $"{b.Key}: {what}");
            Same((a.Solid, a.Hardness, a.Material, a.Box, a.NeedsSupport, a.Interactable, a.Render), (b.Solid, b.Hardness, b.Material, b.Box, b.NeedsSupport, b.Interactable, b.Render), "Eigenschaften");
            Same(L(a.Drop), b.Drop, "Fund");
            Same(Doors.IsDoor(oak), Doors.IsDoor(v), "Tür");
            if (Doors.IsDoor(oak)) Same((L(Doors.Base(oak)), Doors.Facing(oak), Doors.IsOpen(oak), Doors.IsUpper(oak)), (Doors.Base(v), Doors.Facing(v), Doors.IsOpen(v), Doors.IsUpper(v)), "Türzustand");
            Same((Gates.Is(oak), Gates.IsHatch(oak), L(Gates.ItemOf(oak))), (Gates.Is(v), Gates.IsHatch(v), Gates.ItemOf(v)), "Falltür");
            if (Gates.Is(oak)) Same((Gates.Facing(oak), Gates.IsOpen(oak), Gates.IsHigh(oak), L(Gates.With(oak, true))), (Gates.Facing(v), Gates.IsOpen(v), Gates.IsHigh(v), Gates.With(v, true)), "Falltürzustand");
            Same(Ladders.Is(oak), Ladders.Is(v), "Leiter");
            if (Ladders.Is(oak)) Same((Ladders.KindOf(oak), Ladders.Facing(oak), L(Ladders.ItemOf(oak))), (Ladders.KindOf(v), Ladders.Facing(v), Ladders.ItemOf(v)), "Leiterzustand");
            Same((Stowage.Is(oak), Stowage.IsCrate(oak), Stowage.IsCrateOpen(oak), L(Stowage.ItemOf(oak))), (Stowage.Is(v), Stowage.IsCrate(v), Stowage.IsCrateOpen(v), Stowage.ItemOf(v)), "Kiste");
            if (Stowage.Is(oak)) Same(Stowage.Facing(oak), Stowage.Facing(v), "Kistenrichtung");
            Same((Shelves.IsCupboard(oak), Modern.KindAt(oak), Modern.GroupOf(oak), L(Modern.ItemOf(oak)), Modern.IsOn(oak), Modern.FacingOf(oak), L(Modern.With(oak, true))),
                (Shelves.IsCupboard(v), Modern.KindAt(v), Modern.GroupOf(v), Modern.ItemOf(v), Modern.IsOn(v), Modern.FacingOf(v), Modern.With(v, true)), "Schrank");
            Same((DecoShelf.IsBookShelf(oak), DecoShelf.IsRack(oak)), (DecoShelf.IsBookShelf(v), DecoShelf.IsRack(v)), "Regal");
            if (DecoShelf.Is(oak)) Same((DecoShelf.FacingOf(oak), DecoShelf.TypeOf(oak)), (DecoShelf.FacingOf(v), DecoShelf.TypeOf(v)), "Regalzustand");
            Same((TrophyIds.IsMount(oak), TrophyIds.IsFigurehead(oak)), (TrophyIds.IsMount(v), TrophyIds.IsFigurehead(v)), "Trophäen");
            if (TrophyIds.IsMount(oak)) Same((TrophyIds.MountShape(oak), TrophyIds.MountFacing(oak), L(TrophyIds.MountFacingBase(oak))), (TrophyIds.MountShape(v), TrophyIds.MountFacing(v), TrophyIds.MountFacingBase(v)), "Halterung");
            Same((Facings.Has(oak), L(Facings.Base(oak)), Facings.Of(oak)), (Facings.Has(v), Facings.Base(v), Facings.Of(v)), "Richtung");
            Same(ContainerRules.KindOf(oak), ContainerRules.KindOf(v), "Behälter");
            Same((Bodies.Is(oak), Bulk.InWay(oak)), (Bodies.Is(v), Bulk.InWay(v)), "Körper");
            if (Bodies.Is(oak)) Assert.True(Bodies.Boxes(new ChunkMap(), default, oak).SequenceEqual(Bodies.Boxes(new ChunkMap(), default, v)), $"{b.Key}: Kästen");
            Same(ItemRegistry.MaxStack(oak), ItemRegistry.MaxStack(v), "Stapel");
            Same((FireRules.FuelSeconds(oak), FireRules.HouseholdSeconds(oak), Heat.FuelTemperature(oak)), (FireRules.FuelSeconds(v), FireRules.HouseholdSeconds(v), Heat.FuelTemperature(v)), "Brennstoff");
            Assert.True(PickBlock.Items(v).All(i => WoodVariants.Of(i) == WoodVariants.Of(v)), $"{b.Key}: Mausrad nimmt dasselbe Holz");
            Same(ItemCatalog.EntryOf(oak), ItemCatalog.EntryOf(v), "Katalogeintrag");
            Same(Lexicon.ItemFor(oak), Lexicon.ItemFor(v), "Seite");
            Assert.True(!ItemCatalog.Listed.Any(d => d.Id == v), $"{b.Key}: kein eigener Eintrag");
        }
    }

    private static ushort ToolFor(ToolKind kind) => ItemRegistry.All.First(d => ItemRegistry.Tool(d.Id)?.Kind == kind).Id;

    /// <summary>Das Raster eines Rezepts, mit den Brettern, die <paramref name="board"/> je Zutat nennt.</summary>
    private static ItemStack[] Grid(Recipe r, Func<int, ushort> board)
    {
        var grid = new ItemStack[Recipes.GridSize];
        for (int i = 0; i < r.Inputs.Length; i++)
            grid[r.Cells[i]] = new ItemStack(r.Inputs[i] == Recipes.AnyBoard ? board(i) : r.Inputs[i], r.Amount(i));
        for (int k = 0; k < r.Tools.Length; k++) grid[r.ToolCellOf(k)] = new ItemStack(ToolFor(r.Tools[k]), 1);
        return grid;
    }

    [Test]
    public static void BoardsOfOneWoodGiveThatWoodMixedBoardsGiveOak()
    {
        var boards = Boards.All.ToArray();
        var found = new HashSet<ushort>();
        foreach (var r in Recipes.All.Where(r => r.Id < 30000 && OakItems().Contains(r.Output.Id)).ToArray())
        {
            if (!r.Inputs.Contains(Recipes.AnyBoard)) continue;
            foreach (int w in WoodsOf(r.Output.Id))
            {
                var made = Recipes.Match(Grid(r, _ => boards[w]))?.Output ?? default;
                Assert.Equal(WoodVariants.In(r.Output.Id, w), made.Id, $"Rezept {r.Id}, Holz {w}");
                Assert.Equal(r.Output.Count, made.Count, $"Rezept {r.Id}: Stückzahl");
                found.Add(made.Id);
            }
            if (r.Inputs.Count(i => i == Recipes.AnyBoard) > 1)
                Assert.Equal(r.Output.Id, Recipes.Match(Grid(r, i => boards[i == 0 ? 2 : 1]))?.Output.Id ?? 0, $"Rezept {r.Id}: gemischt bleibt Eiche");
        }
        Assert.True(found.Count >= WoodVariants.Woods, "es gibt Rezepte");
    }

    [Test]
    public static void EveryWoodLooksLikeItself()
    {
        foreach (ushort oak in OakItems())
        {
            var seen = new HashSet<string>();
            foreach (int w in WoodsOf(oak))
            {
                ushort id = WoodVariants.In(oak, w);
                var tiles = Models.Item(id).Layers.Select(l => (int)l).Distinct().OrderBy(t => t).ToArray();
                Assert.True(tiles.Length > 0, $"{BlockRegistry.Get(id).Key}: hat eine Form");
                Assert.True(seen.Add(string.Join(",", tiles)), $"{BlockRegistry.Get(id).Key}: eigene Kacheln");
                var item = TextureAtlas.AverageColor(ItemRegistry.Get(id).Tile);
                Assert.True(w == 0 || item != TextureAtlas.AverageColor(ItemRegistry.Get(oak).Tile), $"{BlockRegistry.Get(id).Key}: Symbol anders als Eiche");
                Assert.Equal(Models.LookOf(oak), Models.LookOf(id), "gleiche Art von Form");
                Assert.Equal(BodyIcons.Is(oak), BodyIcons.Is(id), "gleiche Art von Bild");
            }
        }
    }

    // ---------------- Am laufenden Server ----------------

    /// <summary>Kommt genau dieser Gegenstand (und nicht der aus Eiche) einmal mehr zum Vorschein?</summary>
    private static void GetsBack(Game g, ushort item, Action remove, string what, int count = 1)
    {
        int before = g.Everywhere(item), oak = g.Everywhere(WoodVariants.Oak(item));
        remove();
        g.Wait(() => g.Everywhere(item) == before + count, $"{what}: {ItemRegistry.Get(item).Name} zurück");
        if (WoodVariants.Of(item) > 0) Assert.Equal(oak, g.Everywhere(WoodVariants.Oak(item)), $"{what}: nichts aus Eiche");
    }

    private static void Place(Game g, ushort item, BlockPos pos, Func<ushort, bool> stands, int face = -1)
    {
        g.Set(0, new ItemStack(item, 1));
        g.A.SelectSlot(0);
        g.A.RequestPlace(pos, face);
        g.Wait(() => stands(g.Block(pos)), $"{ItemRegistry.Get(item).Name} steht");
        g.Wait(() => g.A.Inventory[0].IsEmpty, "aus der Hand");
    }

    [Test]
    public static void DoorsOfEveryWoodOpenAndComeBackOnEveryPath()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        var floor = pos.Offset(0, -1, 0);
        var top = pos.Offset(0, 1, 0);
        foreach (int w in WoodsOf(BlockIds.WoodDoor))
        {
            ushort door = WoodVariants.In(BlockIds.WoodDoor, w);
            foreach (var target in new[] { pos, top, floor }) // unten, oben, der Boden darunter
            {
                Place(g, door, pos, b => b == door);
                Assert.Equal(door, Doors.Base(g.Block(top)), "oben dasselbe Holz");
                g.A.UseBlock(pos);
                g.Wait(() => Doors.IsOpen(g.Block(pos)) && Doors.IsOpen(g.Block(top)), "offen");
                Assert.Equal(door, Doors.Base(g.Block(pos)), "auch offen dasselbe Holz");
                g.A.UseBlock(top);
                g.Wait(() => !Doors.IsOpen(g.Block(pos)) && g.Block(pos) == door, "wieder zu");
                GetsBack(g, door, () => g.A.RequestBreak(target), "Abbauen");
                g.Wait(() => g.Block(pos) == BlockIds.Air && g.Block(top) == BlockIds.Air, "beide Hälften weg");
                if (target == floor) g.Server.SetBlocks([(floor, BlockIds.Planks)]);
                g.Fresh();
            }
        }
    }

    [Test]
    public static void TrapdoorsOfEveryWoodOpenAndComeBack()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        foreach (int w in WoodsOf(BlockIds.WoodHatch))
        {
            ushort hatch = WoodVariants.In(BlockIds.WoodHatch, w);
            Place(g, hatch, pos, b => Gates.Is(b) && Gates.ItemOf(b) == hatch);
            g.A.UseBlock(pos);
            g.Wait(() => Gates.IsOpen(g.Block(pos)), "offen");
            Assert.Equal(hatch, Gates.ItemOf(g.Block(pos)), "auch offen dasselbe Holz");
            GetsBack(g, hatch, () => g.A.RequestBreak(pos), "Abbauen");
            g.Wait(() => g.Block(pos) == BlockIds.Air, "weg");
            g.Fresh();
        }
    }

    [Test]
    public static void LaddersOfEveryWoodGrowAndComeBack()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        var up = pos.Offset(0, 1, 0);
        var floor = pos.Offset(0, -1, 0);
        var wall = pos.Offset(1, 0, 0);
        foreach (int w in WoodsOf(Ladders.ItemOf(LadderKind.Wood)))
        {
            g.Server.SetBlocks([(floor, BlockIds.Planks), (wall, BlockIds.Planks), (wall.Offset(0, 1, 0), BlockIds.Planks)]);
            g.Wait(() => g.Block(wall) == BlockIds.Planks, "Wand");
            ushort ladder = WoodVariants.In(Ladders.ItemOf(LadderKind.Wood), w);
            Place(g, ladder, pos, b => Ladders.Is(b) && Ladders.ItemOf(b) == ladder);
            g.Set(0, new ItemStack(ladder, 1));
            g.A.UseBlock(pos); // verlängern
            g.Wait(() => Ladders.Is(g.Block(up)), "eine Sprosse mehr");
            Assert.Equal(ladder, Ladders.ItemOf(g.Block(up)), "im selben Holz");
            GetsBack(g, ladder, () => g.A.RequestBreak(up), "Abbauen");
            GetsBack(g, ladder, () =>
            {
                g.A.RequestBreak(floor);
                g.Wait(() => g.Block(floor) == BlockIds.Air, "Boden weg");
                g.A.RequestBreak(wall);
            }, "Halt verloren");
            g.Wait(() => g.Block(pos) == BlockIds.Air, "weg");
            g.Fresh();
        }
    }

    [Test]
    public static void CratesOfEveryWoodSpillAndComeBack()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        foreach (int w in WoodsOf(Stowage.Crate))
        {
            ushort crate = WoodVariants.In(Stowage.Crate, w);
            Place(g, crate, pos, b => Stowage.IsCrate(b) && Stowage.ItemOf(b) == crate);
            Assert.Equal(ContainerKind.Crate, ContainerRules.KindOf(g.Block(pos)), "Behälter");
            g.Server.PutInContainerForTest(pos, 0, new ItemStack(ItemIds.Stick, 3));
            g.Wait(() => g.Server.ContainerSlotsForTest(pos)[0].Count == 3, "liegt darin");
            int sticks = g.Everywhere(ItemIds.Stick);
            GetsBack(g, crate, () => g.A.RequestBreak(pos), "Abbauen");
            g.Wait(() => g.Everywhere(ItemIds.Stick) == sticks + 3, "der Inhalt fällt heraus");
            g.Fresh();
        }
    }

    /// <summary>Deckel auf und zu im Raster: Holz und Schild bleiben.</summary>
    [Test]
    public static void CratesOpenInTheGridAndKeepWoodAndLabel()
    {
        using var g = new Game();
        int label = Stowage.Drawn(ItemIds.Stick);
        foreach (int w in WoodsOf(Stowage.Crate).Skip(1))
        {
            g.Fresh();
            ushort crate = WoodVariants.In(Stowage.Crate, w), open = WoodVariants.In(Stowage.CrateOpen, w);
            foreach (var (from, to) in new[] { (crate, open), (open, crate) })
            {
                g.Fresh();
                g.Set(0, new ItemStack(from, 1, label));
                g.A.ClickSlot(SlotArea.Inventory, 0, 0);
                g.A.ClickSlot(SlotArea.Grid, 4, 0);
                g.A.ClickSlot(SlotArea.Output, 0, 0);
                g.Wait(() => g.A.Cursor.Id == to, $"{ItemRegistry.Get(from).Name}: Deckel");
                Assert.Equal(label, g.A.Cursor.Data, "das Schild bleibt");
                g.A.ClickSlot(SlotArea.Inventory, 1, 0);
                g.Wait(() => g.A.Cursor.IsEmpty, "abgelegt");
            }
        }
    }

    [Test]
    public static void CupboardsOfEveryWoodOpenAndComeBack()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        foreach (int w in WoodsOf(Shelves.Cupboard))
        {
            ushort cupboard = WoodVariants.In(Shelves.Cupboard, w);
            Place(g, cupboard, pos, b => Shelves.IsCupboard(b) && Modern.ItemOf(b) == cupboard);
            g.A.UseBlock(pos);
            g.Wait(() => g.A.Container is { Kind: ContainerKind.Cupboard } && Modern.IsOn(g.Block(pos)), "offen");
            Assert.Equal(cupboard, Modern.ItemOf(g.Block(pos)), "auch offen dasselbe Holz");
            g.A.CloseInventory();
            g.Wait(() => !Modern.IsOn(g.Block(pos)), "wieder zu");
            GetsBack(g, cupboard, () => g.A.RequestBreak(pos), "Abbauen");
            g.Wait(() => g.Block(pos) == BlockIds.Air, "weg");
            g.Fresh();
        }
    }

    /// <summary>Nur gleiches Holz wächst übereinander zu einem hohen Schrank zusammen.</summary>
    [Test]
    public static void CupboardsJoinOnlyWithTheirOwnWood()
    {
        ushort birch = WoodVariants.In(Shelves.Cupboard, 1), ebony = WoodVariants.In(Shelves.Cupboard, 10);
        Assert.Equal(Shelves.Up, Shelves.Mask(birch, (x, y, z) => y == 1 ? Modern.With(birch, true) : BlockIds.Air), "Birke auf Birke");
        Assert.Equal(0, Shelves.Mask(birch, (x, y, z) => y == 1 ? ebony : BlockIds.Air), "Ebenholz auf Birke");
        Assert.Equal(0, Shelves.Mask(birch, (x, y, z) => y == 1 ? Shelves.Cupboard : BlockIds.Air), "Eiche auf Birke");
        Assert.True(!Models.Connected(birch, Shelves.Up).Select(b => b.Tile).SequenceEqual(Models.Connected(Shelves.Cupboard, Shelves.Up).Select(b => b.Tile)), "eigene Kacheln");
    }

    /// <summary>Jedes Holz, die fünf Bauarten reihum; was darin stand, fällt beim Abbauen heraus.</summary>
    [Test]
    public static void ShelvesOfEveryWoodHoldTheirThingsAndComeBack()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        ushort book = ItemRegistry.All.First(d => WritingIds.IsBook(d.Id)).Id;
        foreach (int w in WoodsOf(DecoShelf.BookShelf0))
        {
            bool rack = w % 5 == DecoShelf.Types;
            ushort shelf = WoodVariants.In(rack ? DecoShelf.ScrollRack0 : DecoShelf.BookShelf(w % 5), w);
            ushort inside = rack ? WritingIds.Parchment : book;
            Place(g, shelf, pos, b => DecoShelf.Is(b) && DecoShelf.BaseOf(b) == shelf);
            g.Server.PutInContainerForTest(pos, 0, new ItemStack(inside, 1));
            g.Wait(() => g.Server.ContainerSlotsForTest(pos)[0].Id == inside, "steht darin");
            int had = g.Everywhere(inside);
            GetsBack(g, shelf, () => g.A.RequestBreak(pos), "Abbauen");
            g.Wait(() => g.Everywhere(inside) == had + 1, "der Inhalt fällt heraus");
            g.Fresh();
        }
    }

    /// <summary>Jedes Holz, die drei Formen reihum: an die Wand, Geweih daran, abbauen oder die Wand wegnehmen.</summary>
    [Test]
    public static void AntlerMountsOfEveryWoodHoldAndComeBack()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        var wall = pos.Offset(1, 0, 0);
        foreach (int w in WoodsOf(TrophyIds.Mount))
        {
            g.Server.SetBlocks([(wall, BlockIds.Planks)]); // eine Wand, die auch die bloße Hand abbaut
            g.Wait(() => g.Block(wall) == BlockIds.Planks, "Wand");
            ushort mount = WoodVariants.In(TrophyIds.MountOf(w % TrophyIds.Shapes), w);
            Place(g, mount, pos, b => TrophyIds.IsMount(b) && TrophyIds.MountFacingBase(b) == mount, face: 1); // an die Wand daneben
            g.Server.PutInContainerForTest(pos, 0, new ItemStack(ItemIds.Antler, 1));
            g.Wait(() => g.Server.ContainerSlotsForTest(pos)[0].Id == ItemIds.Antler, "hängt");
            int antlers = g.Everywhere(ItemIds.Antler);
            GetsBack(g, mount, () => g.A.RequestBreak(w % 2 == 0 ? pos : wall), w % 2 == 0 ? "Abbauen" : "Wand weg");
            g.Wait(() => g.Everywhere(ItemIds.Antler) == antlers + 1, "das Geweih fällt mit");
            g.Fresh();
        }
    }

    /// <summary>Jedes Holz, die fünf Figuren reihum; sie zeigt sich am Boden und am Bug im eigenen Holz.</summary>
    [Test]
    public static void FigureheadsOfEveryWoodStandAndComeBack()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        for (int w = 0; w < WoodVariants.Woods; w++)
        {
            ushort oak = (ushort)(TrophyIds.Figurehead + w % 5), figure = WoodVariants.In(oak, w);
            Place(g, figure, pos, b => b == figure);
            Assert.Equal(ContainerKind.TrophyFigure, ContainerRules.KindOf(g.Block(pos)), "trägt die Figur");
            if (w > 0)
            {
                Assert.True(!Tiles(Models.FigureheadOnBow(figure)).SequenceEqual(Tiles(Models.FigureheadOnBow(oak))), "am Bug im eigenen Holz");
                Assert.True(!Tiles(Models.Shown(figure, [new ItemStack(figure, 1)])).SequenceEqual(Tiles(Models.Shown(oak, [new ItemStack(oak, 1)]))), "am Boden im eigenen Holz");
            }
            GetsBack(g, figure, () => g.A.RequestBreak(pos), "Abbauen");
            g.Wait(() => g.Block(pos) == BlockIds.Air, "weg");
            g.Fresh();
        }
        static int[] Tiles(IReadOnlyList<ModelBox> boxes) => [.. boxes.Select(b => b.Tile)];
    }

    [Test]
    public static void FigureheadsAreCarvedFromLogsOfOneWood()
    {
        var planks = Trees.AllPlanks.ToArray();
        ushort[] logs = [.. planks.Select(p => Trees.All.First(t => t.Planks == p).Log)];
        for (int kind = 0; kind < 5; kind++)
        {
            ushort oak = (ushort)(TrophyIds.Figurehead + kind);
            var r = Recipes.All.Single(r => r.Id < 30000 && r.Output.Id == oak);
            ItemStack[] With(Func<int, ushort> log) => Grid(r with { Inputs = [.. r.Inputs.Select((_, i) => log(i))] }, _ => 0);
            for (int w = 0; w < WoodVariants.Woods; w++)
                Assert.Equal(WoodVariants.In(oak, w), Recipes.Match(With(_ => logs[w]))?.Output.Id ?? 0, $"Figur {kind} aus Holz {w}");
            Assert.Equal(oak, Recipes.Match(With(i => logs[i == 0 ? 1 : 2]))?.Output.Id ?? 0, "gemischte Stämme geben Eiche");
        }
    }

    /// <summary>Ein Sortenrezept greift nur dort, wo mit Eiche sein Eichenrezept gegriffen hätte: Es verdrängt kein anderes (etwa Treppen durch die Tür).</summary>
    [Test]
    public static void OtherWoodsStillMakeEverythingElse()
    {
        var planks = Trees.AllPlanks.ToArray();
        ushort[] logs = [.. planks.Select(p => Trees.All.First(t => t.Planks == p).Log)];
        var wrong = new List<string>();
        foreach (var r in Recipes.All.Where(r => r.Id < 30000 && (r.Inputs.Contains(Recipes.AnyBoard) || r.Inputs.Contains(Recipes.AnyLog))))
        {
            ItemStack[] With(int w) => Grid(r with { Inputs = [.. r.Inputs.Select(i => i == Recipes.AnyLog ? logs[w % logs.Length] : i)] }, _ => Boards.Of(w));
            ushort oak = Recipes.Match(With(0))?.Output.Id ?? 0;
            for (int w = 1; w < WoodVariants.AllWoods; w++)
            {
                if (Recipes.Match(With(w)) is not { Id: >= 30000 and < 30000 + 13 * 50 } other || WoodVariants.Oak(other.Output.Id) == oak) continue;
                wrong.Add($"Rezept {r.Id}, Holz {w}: {oak} wird {other.Output.Id}");
                break;
            }
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    [Test]
    public static void ExplosionsGiveTheSameWoodBack()
    {
        using var g = new Game();
        g.Fresh();
        for (int w = 1; w < WoodVariants.Woods; w += 5)
        {
            ushort door = WoodVariants.In(BlockIds.WoodDoor, w);
            var at = g.Feet.Offset(5, 0, -4 + w / 2);
            g.Server.SetBlocks([(at, door), (at.Offset(0, 1, 0), Doors.Make(door, 0, false, true))]);
            g.Wait(() => g.Block(at) == door, "steht");
            var bomb = at.Offset(-1, 0, 0);
            g.Server.SetBlocks([(bomb, Selfcraft.Core.Content.Blasting.Bombs.Block(Selfcraft.Core.Content.Blasting.BombKind.Stone))]);
            g.Wait(() => g.Block(bomb) != BlockIds.Air, "Bombe liegt");
            GetsBack(g, door, () => g.Server.LightBombForTest(bomb, 0.4), "Sprengen");
        }
    }

    [Test]
    public static void SavingKeepsTheWood()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var placed = new List<(BlockPos, ushort)>();
            using (var g = new Game(dir))
            {
                int x = -5;
                for (int w = 1; w < WoodVariants.AllWoods; w++, x++)
                {
                    var at = g.Feet.Offset(x, 0, 4);
                    ushort door = WoodVariants.In(BlockIds.WoodDoor, w);
                    placed.Add((at, door));
                    placed.Add((at.Offset(0, 1, 0), Doors.Make(door, 0, false, true)));
                }
                g.Server.SetBlocks([.. placed]);
                g.Wait(() => placed.All(p => g.Block(p.Item1) == p.Item2), "gesetzt");
            }
            using (var g = new Game(dir))
                g.Wait(() => placed.All(p => g.Block(p.Item1) == p.Item2), "nach dem Laden noch da");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
