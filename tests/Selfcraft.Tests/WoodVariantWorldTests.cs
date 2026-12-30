using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.BagServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Möbel in den anderen Hölzern mit Inhalt, Schild, Fisch und Figur: abbauen, sprengen, zu zweit, am Boot und über das Speichern hinweg.</summary>
public static class WoodVariantWorldTests
{
    private static void Place(Game g, ItemStack stack, BlockPos pos, Func<ushort, bool> stands, int face = -1)
    {
        g.Set(0, stack);
        g.A.SelectSlot(0);
        g.A.RequestPlace(pos, face);
        g.Wait(() => stands(g.Block(pos)), $"{ItemRegistry.Get(stack.Id).Name} steht");
        g.Wait(() => g.A.Inventory[0].IsEmpty, "aus der Hand");
    }

    /// <summary>So viele Stücke davon gibt es im Gepäck und am Boden, mit diesem Schild und Zusatz.</summary>
    private static int Count(Game g, ushort id, int data = 0, int extra = 0) =>
        g.Server.StacksForTest().Where(s => s.Id == id && s.Data == data && s.Extra == extra).Sum(s => s.Count);

    [Test]
    public static void CupboardsOfEveryWoodSpillTheirContent()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        var up = pos.Offset(0, 1, 0);
        foreach (int w in WoodVariantTests.WoodsOf(Shelves.Cupboard))
        {
            ushort cupboard = WoodVariants.In(Shelves.Cupboard, w);
            Place(g, new ItemStack(cupboard, 1), pos, b => Shelves.IsCupboard(b) && Modern.ItemOf(b) == cupboard);
            Place(g, new ItemStack(cupboard, 1), up, b => Shelves.IsCupboard(b) && Modern.ItemOf(b) == cupboard);
            g.Server.PutInContainerForTest(pos, 0, new ItemStack(ItemIds.Stick, 3));
            g.Server.PutInContainerForTest(up, 0, new ItemStack(ItemIds.Flint, 2));
            g.Wait(() => g.Server.ContainerSlotsForTest(up).Any(s => s.Id == ItemIds.Flint), "liegt darin");
            g.A.RequestBreak(pos);
            g.Wait(() => Count(g, ItemIds.Stick) == 3 && Count(g, cupboard) == 1, $"Holz {w}: der untere Schrank samt Inhalt");
            Assert.Equal(0, Count(g, ItemIds.Flint), "der obere behält seinen");
            g.A.RequestBreak(up);
            g.Wait(() => Count(g, ItemIds.Flint) == 2 && Count(g, cupboard) == 2, $"Holz {w}: der obere auch");
            g.Server.ClearItemsForTest();
            g.Fresh();
        }
    }

    [Test]
    public static void LabelledCratesKeepWoodAndLabel()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        int label = Stowage.Drawn(ItemIds.Stick);
        foreach (int w in WoodVariantTests.WoodsOf(Stowage.Crate))
        {
            ushort crate = WoodVariants.In(w % 2 == 0 ? Stowage.Crate : Stowage.CrateOpen, w);
            Place(g, new ItemStack(crate, 1, label), pos, b => Stowage.IsCrate(b) && Stowage.ItemOf(b) == crate);
            g.Server.PutInContainerForTest(pos, 0, new ItemStack(ItemIds.Stick, 3));
            g.Wait(() => g.Server.ContainerSlotsForTest(pos)[0].Count == 3, "liegt darin");
            g.A.RequestBreak(pos);
            g.Wait(() => Count(g, ItemIds.Stick) == 3 && Count(g, crate, label) == 1, $"Holz {w}: Kiste mit Schild und Inhalt");
            g.Server.ClearItemsForTest();
            g.Fresh();
        }
    }

    /// <summary>Gesprengt gibt jedes Holz dasselbe her wie Eiche, nur in seinem Holz.</summary>
    [Test]
    public static void ExplodedFurnitureGivesTheSameAsOak()
    {
        int label = Stowage.Drawn(ItemIds.Stick);
        (string What, ushort Oak, ItemStack Inside, int Label)[] cases =
        [
            ("Kiste", Stowage.Crate, new ItemStack(ItemIds.Antler, 3), label),
            ("Schrank", Shelves.Cupboard, new ItemStack(ItemIds.Silicon, 2), 0),
            ("Regal", DecoShelf.ScrollRack0, new ItemStack(WritingIds.Parchment, 1), 0),
            ("Halterung", TrophyIds.MountOf(0), new ItemStack(TrophyIds.StuffedOf(FishKind.Pike), 1, 0, FishItems.Huge), 0),
            ("Galionsfigur", TrophyIds.Figurehead, ItemStack.Empty, 0),
        ];
        // Inhalt, den die Sprengung nicht nebenbei aus der Umgebung losschlagen kann (Stöcke etwa schon)
        foreach (var c in cases)
        {
            var results = new List<(int Block, int Labelled, int Inside)>();
            foreach (int w in new[] { 0, 3, 9 })
            {
                using var g = new Game();
                g.Fresh();
                ushort item = WoodVariants.In(c.Oak, w);
                var at = g.Feet.Offset(5, 0, 0);
                if (TrophyIds.IsMount(item)) g.Server.SetBlocks([(at.Offset(1, 0, 0), BlockIds.Stone)]);
                Place(g, new ItemStack(item, 1, c.Label), at, b => WoodVariants.Of(b) == w && WoodVariants.Oak(b) is var o && o >= c.Oak && o < c.Oak + 8, TrophyIds.IsMount(item) ? 1 : -1);
                if (!c.Inside.IsEmpty)
                {
                    g.Server.PutInContainerForTest(at, 0, c.Inside);
                    g.Wait(() => g.Server.ContainerSlotsForTest(at)[0].Id == c.Inside.Id, "liegt darin");
                }
                var bomb = at.Offset(-1, 0, 0);
                g.Server.SetBlocks([(bomb, Selfcraft.Core.Content.Blasting.Bombs.Block(Selfcraft.Core.Content.Blasting.BombKind.Stone))]);
                g.Wait(() => g.Block(bomb) != BlockIds.Air, "Bombe liegt");
                g.Server.LightBombForTest(bomb, 0.3);
                g.Wait(() => g.Block(at) == BlockIds.Air, $"{c.What}: gesprengt");
                g.Idle(500);
                var stacks = g.Server.StacksForTest();
                Assert.True(!stacks.Any(s => s.Id != item && WoodVariants.Oak(s.Id) == c.Oak), $"{c.What}, Holz {w}: kein anderes Holz");
                results.Add((stacks.Where(s => s.Id == item).Sum(s => s.Count), stacks.Where(s => s.Id == item && s.Data == c.Label).Sum(s => s.Count),
                    c.Inside.IsEmpty ? 0 : stacks.Where(s => s.Id == c.Inside.Id && s.Extra == c.Inside.Extra).Sum(s => s.Count)));
            }
            Assert.Equal(results[0], results[1], $"{c.What}: wie Eiche (Block, mit Schild, Inhalt)");
            Assert.Equal(results[0], results[2], $"{c.What}: wie Eiche (Block, mit Schild, Inhalt)");
            Assert.Equal(c.Inside.IsEmpty ? 0 : c.Inside.Count, results[0].Inside, $"{c.What}: Inhalt da");
        }
    }

    [Test]
    public static void MountsOfEveryWoodGiveTheFishBackWithItsSize()
    {
        using var g = new Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        var wall = pos.Offset(1, 0, 0);
        ushort fish = TrophyIds.StuffedOf(FishKind.Pike);
        foreach (int w in WoodVariantTests.WoodsOf(TrophyIds.Mount))
        {
            g.Server.SetBlocks([(wall, BlockIds.Planks)]);
            g.Wait(() => g.Block(wall) == BlockIds.Planks, "Wand");
            ushort mount = WoodVariants.In(TrophyIds.MountOf(w % TrophyIds.Shapes), w);
            Place(g, new ItemStack(mount, 1), pos, b => TrophyIds.IsMount(b) && TrophyIds.MountFacingBase(b) == mount, face: 1);
            for (int way = 0; way < 2; way++) // mit leerer Hand abnehmen, dann hängend mit dem Holz fallen
            {
                g.Set(0, new ItemStack(fish, 1, 0, FishItems.Huge));
                g.A.SelectSlot(0);
                g.A.UseBlock(pos);
                g.Wait(() => g.Server.ContainerSlotsForTest(pos)[0].Id == fish && g.A.Inventory[0].IsEmpty, $"Holz {w}: hängt");
                if (way != 0) break;
                g.A.UseBlock(pos);
                g.Wait(() => g.A.Inventory[0].Id == fish && g.A.Inventory[0].Extra == FishItems.Huge, "wieder in der Hand");
                g.Fresh();
            }
            g.A.RequestBreak(w % 2 == 0 ? pos : wall);
            g.Wait(() => g.Block(pos) == BlockIds.Air && Count(g, mount) == 1 && Count(g, fish, 0, FishItems.Huge) == 1, $"Holz {w}: Halterung und kapitaler Hecht");
            g.Server.ClearItemsForTest();
            g.Fresh();
        }
    }

    [Test]
    public static void ASecondPlayerSeesEveryWoodAndPlacesOne()
    {
        using var g = new Game();
        g.Fresh();
        ushort[] oaks = [BlockIds.WoodDoor, BlockIds.WoodHatch, Ladders.ItemOf(LadderKind.Wood), Stowage.Crate, Shelves.Cupboard, DecoShelf.ScrollRack0, TrophyIds.MountOf(1), TrophyIds.Figurehead];
        var placed = new List<(BlockPos Pos, ushort Id)>();
        for (int k = 0; k < oaks.Length; k++)
        foreach (int w in WoodVariantTests.WoodsOf(oaks[k]).Skip(1))
            placed.Add((g.Feet.Offset(-6 + w, Ladders.Is(oaks[k]) ? 0 : 2, -4 + k), WoodVariants.In(oaks[k], w))); // Leitern stehen auf dem Boden
        g.Server.SetBlocks([.. placed]);
        g.Wait(() => placed.All(p => g.Block(p.Pos) == p.Id), "gesetzt");

        // Eine Halterung mit Fisch und eine Figur, von Anna wirklich aufgehängt und aufgestellt
        var mountAt = g.Feet.Offset(3, 0, 0);
        var figureAt = g.Feet.Offset(3, 0, 2);
        ushort mount = WoodVariants.In(TrophyIds.MountOf(2), 5), figure = WoodVariants.In((ushort)(TrophyIds.Figurehead + 3), 7), fish = TrophyIds.StuffedOf(FishKind.Perch);
        g.Server.SetBlocks([(mountAt.Offset(1, 0, 0), BlockIds.Planks)]);
        Place(g, new ItemStack(mount, 1), mountAt, b => TrophyIds.IsMount(b) && TrophyIds.MountFacingBase(b) == mount, face: 1);
        g.Set(0, new ItemStack(fish, 1));
        g.A.UseBlock(mountAt);
        g.Wait(() => g.A.Displays.TryGetValue(mountAt, out var on) && on.Any(s => s.Id == fish), "der Fisch hängt");
        Place(g, new ItemStack(figure, 1), figureAt, b => b == figure);
        g.Wait(() => g.A.Displays.ContainsKey(figureAt), "die Figur ist zu sehen");

        g.B = g.Join("Bernd");
        g.Wait(() => g.B.World.HasChunk(mountAt.Chunk) && placed.All(p => g.B.World.GetBlock(p.Pos) == p.Id), "Bernd sieht jedes Holz");
        g.Wait(() => g.B.World.GetBlock(mountAt) == g.Block(mountAt) && g.B.World.GetBlock(figureAt) == figure, "Halterung und Figur");
        g.Wait(() => g.B.Displays.TryGetValue(mountAt, out var on) && on.Any(s => s.Id == fish) && g.B.Displays.ContainsKey(figureAt), "samt Inhalt");

        // Bernd setzt und Anna sieht es im selben Holz
        var his = g.Feet.Offset(-3, 0, 3);
        ushort ebony = WoodVariants.In(Stowage.Crate, 10);
        g.Server.SetSlotForTest("Bernd", 0, new ItemStack(ebony, 1));
        g.Wait(() => g.B.Inventory[0].Id == ebony, "Bernd hält die Kiste");
        g.B.SelectSlot(0);
        g.B.RequestPlace(his, -1);
        g.Wait(() => g.Block(his) is var b && Stowage.IsCrate(b) && Stowage.ItemOf(b) == ebony, "Anna sieht sie");
    }

    [Test]
    public static void SailBoatsKeepTheWoodOfTheirFigurehead()
    {
        string dir;
        BlockPos feet;
        ushort last;
        ushort Figure(int w) => WoodVariants.In((ushort)(TrophyIds.Figurehead + w % 2), w);
        using (var g = new BoatServerTests.Game(keep: true))
        {
            (dir, feet) = (g.Dir, g.Feet);
            g.Stand();
            int id = g.Spawn(BoatKind.SailBoat, 0, -6);
            g.Hold(new ItemStack(Figure(0), 1));
            g.A.UseEntity(id);
            g.Until(() => g.A.Figureheads.TryGetValue(id, out ushort at) && at == Figure(0), "Eiche am Bug");
            g.B = g.Join("Bernd");
            g.Until(() => g.B.Figureheads.TryGetValue(id, out ushort at) && at == Figure(0), "Bernd sieht sie beim Beitritt");
            for (int w = 1; w < WoodVariants.Woods; w++)
            {
                g.Server.ClearInventoryForTest("Anna");
                g.Hold(new ItemStack(Figure(w), 1));
                g.A.UseEntity(id);
                g.Until(() => g.A.Figureheads[id] == Figure(w) && g.Count(Figure(w - 1)) == 1, $"Holz {w}: getauscht, die alte im eigenen Holz zurück");
                g.Until(() => g.B.Figureheads[id] == Figure(w), "Bernd auch");
            }
            last = Figure(WoodVariants.Woods - 1);
            g.Server.ClearInventoryForTest("Anna");
            g.Until(() => g.Server.BoatsForTest().All(b => b.Resting), "das Boot ruht");
        }
        try
        {
            using var g = new BoatServerTests.Game(dir: dir, feet: feet, keep: true);
            g.Stand();
            g.Until(() => g.A.Boats.Count == 1, "das Boot ist wieder da");
            int id = g.Server.BoatsForTest().Single().Id;
            g.Until(() => g.A.Figureheads.TryGetValue(id, out ushort at) && at == last, "mit ihrer Figur");
            g.Hold(new ItemStack(ItemIds.CrankSaw, 1));
            g.A.Attack(id);
            g.Until(() => g.Server.BoatsForTest().Length == 0 && g.Server.CountForTest(last) == 1, "beim Zerlegen im selben Holz zurück");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    /// <summary>Jeder Zustand jeder Familie in jedem Holz, dazu Inhalt, Schild, Blickrichtung der Figur und Gepäck.</summary>
    [Test]
    public static void SavingKeepsEveryFamilyWithItsContent()
    {
        string dir = MechanicsTests.TempDir();
        int label = Stowage.Drawn(ItemIds.Stick);
        ushort[] oaks = [BlockIds.WoodDoor, BlockIds.WoodHatch, Ladders.ItemOf(LadderKind.Wood), Stowage.Crate, Shelves.Cupboard, DecoShelf.BookShelf0, DecoShelf.ScrollRack0, TrophyIds.MountOf(2), TrophyIds.Figurehead];
        var placed = new List<(BlockPos Pos, ushort Id)>();
        var filled = new List<(BlockPos Pos, ItemStack Inside)>();
        var bag = new ItemStack[] { new(WoodVariants.In(Stowage.Crate, 4), 1, label), new(WoodVariants.In(BlockIds.WoodDoor, 6), 2), new(WoodVariants.In(TrophyIds.Figurehead, 11), 1) };
        BlockPos crateAt = default, figureAt = default;
        ushort figure = WoodVariants.In((ushort)(TrophyIds.Figurehead + 2), 8), crate = WoodVariants.In(Stowage.Crate, 9);
        try
        {
            using (var g = new Game(dir))
            {
                g.Fresh();
                var ids = WoodVariants.OakStates.SelectMany(o => WoodVariants.Kin(o).Skip(1)).ToArray();
                var rungs = ids.Where(Ladders.Is).ToArray(); // Leitern brauchen Halt: sie stehen auf dem Boden, alles andere in der Luft
                placed.AddRange(ids.Where(id => !Ladders.Is(id)).Select((id, i) => (g.Feet.Offset(-6 + i % 13, 3 + i / 169, -6 + i / 13 % 13), id)));
                placed.AddRange(rungs.Select((id, i) => (g.Feet.Offset(-6 + i % 11, 0, 3 + i / 11), id)));
                crateAt = g.Feet.Offset(3, 0, 0); // eine zweite in Reichweite, um nach dem Laden ihr Schild zu sehen
                placed.Add((crateAt, crate));
                g.Server.SetBlocks([.. placed]);
                g.Wait(() => placed.All(p => g.Block(p.Pos) == p.Id), "gesetzt");
                foreach (var oak in oaks[3..8])
                foreach (int w in WoodVariantTests.WoodsOf(oak).Skip(1))
                {
                    var at = placed.First(p => p.Id == WoodVariants.In(oak, w)).Pos;
                    var inside = TrophyIds.IsMount(WoodVariants.In(oak, w)) ? new ItemStack(TrophyIds.StuffedOf(FishKind.Pike), 1, 0, FishItems.Huge)
                        : DecoShelf.Is(WoodVariants.In(oak, w)) ? new ItemStack(WritingIds.Parchment, 1) : new ItemStack(WoodVariants.In(BlockIds.WoodHatch, w), 2);
                    filled.Add((at, inside));
                    g.Server.PutInContainerForTest(at, 0, inside);
                }
                figureAt = placed.First(p => p.Id == figure).Pos;
                g.Server.SetContainerSettingForTest(crateAt, 0, label);
                g.Server.SetContainerSettingForTest(figureAt, 3, 0);
                for (int i = 0; i < bag.Length; i++) g.Set(i, bag[i]);
                g.Idle();
                Assert.True(placed.All(p => g.Block(p.Pos) == p.Id), "vor dem Speichern alle da");
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => placed.All(p => g.Block(p.Pos) == p.Id), "alle Zustände nach dem Laden");
                var lost = filled.Where(f => g.Server.ContainerSlotsForTest(f.Pos) is not { Length: > 0 } slots || slots[0] != f.Inside).ToList();
                Assert.True(lost.Count == 0, $"{lost.Count} von {filled.Count} Inhalten weg");
                for (int i = 0; i < bag.Length; i++) g.Wait(() => g.A.Inventory[i] == bag[i], $"Gepäck {i}");
                g.Wait(() => g.A.Displays.TryGetValue(figureAt, out var shown) && shown[0].Id == figure && shown[0].Extra == 2, "Figur im Holz und in ihrer Richtung");
                g.Fresh();
                g.A.RequestBreak(crateAt);
                g.Wait(() => Count(g, crate, label) == 1, "die Kiste hat ihr Schild noch");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
