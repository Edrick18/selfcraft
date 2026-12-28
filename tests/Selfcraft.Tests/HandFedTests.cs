using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Behälter ohne Fenster: Legenest, Futtertrog und Pochwerk füllt und leert man mit der Hand, der Inhalt ist am Block zu sehen und steht im Infofeld.</summary>
public static partial class HandFedTests
{
    private const int In = ContainerRules.MachineInSlot, Out = ContainerRules.MachineOutSlot;

    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static BlockContainer Box(ContainerKind kind, params (int Slot, ItemStack Stack)[] put)
    {
        var c = new BlockContainer(default, kind);
        foreach (var (slot, stack) in put) c.Slots[slot] = stack;
        return c;
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void EggsGoInWithAnEggAndComeOutWithAnyHand()
    {
        var nest = Box(ContainerKind.Henbox);
        Assert.Equal(1, HandFed.Put(nest, S(ItemIds.FertileEgg, 5), many: false), "ein Ei je Klick");
        Assert.Equal(2, HandFed.Put(nest, S(ItemIds.Egg, 5), many: true), "mit Strg, was noch passt");
        Assert.True(nest.Slots.All(s => s.Count == 1) && nest.CountOf(ItemIds.FertileEgg) == 1, "drei Felder, je ein Ei");
        Assert.True(HandFed.Put(nest, S(ItemIds.Egg), many: false) == 0 && HandFed.Take(nest, S(ItemIds.Egg)).Count == 0, "volles Nest: Das Ei bleibt in der Hand, und keins kommt heraus");
        Assert.Equal(0, HandFed.Put(nest, S(ItemIds.Stick), many: true), "Stöcke gehören nicht hinein");
        var taken = HandFed.Take(nest, S(ItemIds.Stick, 3));
        Assert.True(taken.Sum(s => s.Count) == 3 && nest.IsEmpty, "mit irgendetwas in der Hand nimmt man alle Eier");
        Assert.Equal(0, HandFed.Take(nest, ItemStack.Empty).Count, "ein leeres Nest gibt nichts");
    }

    [Test]
    public static void TheTroughTakesOneSortUpToItsPortions()
    {
        var trough = Box(ContainerKind.Trough);
        Assert.Equal(1, HandFed.Put(trough, S(ItemIds.Wheat, 20), many: false), "eine Portion je Klick");
        Assert.Equal(HandFed.Many, HandFed.Put(trough, S(ItemIds.Wheat, 20), many: true), "mit Strg fünf");
        Assert.Equal(HandFed.Many, HandFed.Put(trough, S(ItemIds.Wheat, 20), many: true), "noch einmal fünf");
        Assert.Equal(Chickens.TroughRoom(ItemIds.Wheat) - 2 * HandFed.Many - 1, HandFed.Put(trough, S(ItemIds.Wheat, 20), many: true), "bis er voll ist");
        Assert.True(HandFed.Put(trough, S(ItemIds.Rye, 3), many: false) == 0 && HandFed.Take(trough, S(ItemIds.Rye, 3)).Count == 0, "anderes Futter: nichts hinein, nichts heraus");
        Assert.Equal(0, HandFed.Take(trough, S(ItemIds.Wheat)).Count, "auch das gleiche Futter in der Hand holt nichts heraus");
        Assert.Equal(0, HandFed.Put(Box(ContainerKind.Trough), S(ItemIds.RawMeat, 3), many: true), "Fleisch nicht");
        Assert.True(HandFed.Take(trough, ItemStack.Empty) is [{ Id: ItemIds.Wheat, Count: 16 }] && trough.IsEmpty, "die leere Hand nimmt alles");
    }

    [Test]
    public static void TheStampMillGivesTheResultFirst()
    {
        var lump = OreLumps.All.First();
        var chunk = Mechanics.RecipeFor(ContainerKind.StampMill, lump)!.Output;
        var mill = Box(ContainerKind.StampMill, (Out, S(chunk, 7)));
        Assert.True(HandFed.Put(mill, S(lump, 9), many: false) == 1 && HandFed.Put(mill, S(lump, 9), many: true) == HandFed.Many, "eines, mit Strg fünf");
        Assert.Equal(0, HandFed.Put(mill, S(ItemIds.Wheat, 9), many: true), "Getreide gehört in die Mühle");
        Assert.Equal(0, HandFed.Take(mill, S(ItemIds.Stick)).Count, "mit anderem in der Hand geschieht nichts");
        Assert.True(HandFed.Take(mill, S(chunk, 2)) is [{ Count: 7 }] && mill.Slots[In].Count == 6, "die gleichen Brocken in der Hand nehmen die fertigen dazu");
        mill.Slots[Out] = S(chunk, 3);
        Assert.True(HandFed.Take(mill, ItemStack.Empty) is [var first] && first.Id == chunk && first.Count == 3, "die leere Hand zuerst das Fertige");
        Assert.True(HandFed.Take(mill, ItemStack.Empty) is [var raw] && raw.Id == lump && raw.Count == 6 && mill.IsEmpty, "danach das Rohe");
    }

    [Test]
    public static void TheInfoFieldTellsTheContent()
    {
        static string? T(ushort block, params ItemStack[] shown) => HandFed.ContentText(block, shown);
        Assert.Equal("Leer", HandFed.ContentText(BlockIds.Henbox, null), "Nest ohne Meldung");
        Assert.Equal("1 Ei", T(BlockIds.Henbox, S(ItemIds.Egg), ItemStack.Empty, ItemStack.Empty), "ein Ei");
        Assert.Equal("1 Ei, befruchtet", T(BlockIds.Henbox, ItemStack.Empty, S(ItemIds.FertileEgg), ItemStack.Empty), "ein befruchtetes");
        Assert.Equal("3 Eier, davon 1 befruchtet", T(BlockIds.Henbox, S(ItemIds.Egg), S(ItemIds.FertileEgg), S(ItemIds.Egg)), "gemischt");
        Assert.Equal("2 Eier, alle befruchtet", T(BlockIds.Henbox, S(ItemIds.FertileEgg), S(ItemIds.FertileEgg)), "alle");
        Assert.Equal("Leer", T(BlockIds.Trough), "leerer Trog");
        Assert.Equal($"5 von 16 Stück: {ItemRegistry.Get(ItemIds.Wheat).Name}", T(BlockIds.Trough, S(ItemIds.Wheat, 5)), "Trog");
        string bone = ItemRegistry.Get(ItemIds.Bone).Name, meal = ItemRegistry.Get(ItemIds.BoneMeal).Name;
        foreach (ushort half in (ushort[])[BlockIds.StampMill, BlockIds.StampMillTop])
            Assert.Equal($"Im Trog: 4 {bone}\nFertig: 2 {meal}", T(half, S(ItemIds.Bone, 4), S(ItemIds.BoneMeal, 2)), "Pochwerk, beide Hälften");
        Assert.Equal("", HandFed.ContentText(BlockIds.StampMill, null), "leeres Pochwerk: Das sagt schon die Zeile über die Schläge");
        Assert.True(HandFed.ContentText(BlockIds.Chest, null) is null && HandFed.ContentText(BlockIds.Millstone, null) is null, "alle anderen nichts");
    }

    [Test]
    public static void TheContentIsVisible()
    {
        var one = Models.Shown(BlockIds.Henbox, [S(ItemIds.Egg), ItemStack.Empty, ItemStack.Empty]);
        var three = Models.Shown(BlockIds.Henbox, [S(ItemIds.Egg), S(ItemIds.FertileEgg), S(ItemIds.Egg)]);
        Assert.True(one.Count > 0 && three.Count == 3 * one.Count, $"je Ei eine Form ({one.Count}, {three.Count})");
        Assert.True(!one[0].Tile.Equals(three[one.Count].Tile), "das befruchtete sieht anders aus");
        Assert.True(three.All(b => b.X0 > 3 && b.X1 < 13 && b.Z0 > 3 && b.Z1 < 13 && b.Y0 >= 0.8f && b.Y1 < 6), "die Eier liegen im Körbchen");
        float last = 0;
        for (int n = 1; n <= Chickens.TroughRoom(ItemIds.Wheat); n++)
        {
            var feed = Models.Shown(BlockIds.Trough, [S(ItemIds.Wheat, n)]);
            float top = feed.Max(b => b.Y1);
            Assert.True(feed.Count > 0 && top > last && top < 4.6f, $"{n} Portionen: höher als vorher, unter dem Rand ({top})");
            last = top;
        }
        Assert.True(Models.Shown(BlockIds.Trough, []).Count == 0 && Models.Shown(BlockIds.TripHammer, [S(ItemIds.CopperPlate)]).Count == 0, "leer nichts, am Hammerwerk liegt nichts");
    }

    // ---------------- In der Welt ----------------

    private static void Use(BagServerTests.Game g, GameClient who, BlockPos at, bool many = false)
    {
        who.UseBlock(at, many: many);
        g.Idle(150);
    }

    private static void Hold(BagServerTests.Game g, string name, ItemStack stack)
    {
        var who = name == "Anna" ? g.A : g.B!;
        g.Server.SetSlotForTest(name, 0, stack);
        who.SelectSlot(0);
        g.Wait(() => Assert.Placed(who.Inventory[0], stack), $"{name} hält es");
        g.Idle(700); // damit die leere Hand gleich nehmen darf
    }

    [Test]
    public static void WhatLiesInsideStaysWithinTheBody()
    {
        // Der Körper richtet sich nach dem leeren Block (Bulk): Er wächst mit dem Inhalt nicht mit, und bis zum Rand gefüllt ragt nichts heraus
        foreach (var (block, full) in new (ushort, ItemStack[])[] { (BlockIds.Henbox, [S(ItemIds.Egg), S(ItemIds.FertileEgg), S(ItemIds.Egg)]), (BlockIds.Trough, [S(ItemIds.Wheat, Chickens.TroughRoom(ItemIds.Wheat))]) })
        {
            string name = BlockRegistry.Get(block).Name;
            Assert.True(Bulk.Has(block), $"{name} hält auf");
            var body = Bulk.Boxes(new ChunkMap(), 0, 0, 0, block);
            Assert.Equal(1, body.Count, $"{name}: ein Kasten");
            var (x0, y0, z0, x1, y1, z1) = Models.Bounds(Models.Shown(block, full));
            Assert.True(x0 * 16 >= body[0].X0 - 0.3f && x1 * 16 <= body[0].X1 + 0.3f && z0 * 16 >= body[0].Z0 - 0.3f && z1 * 16 <= body[0].Z1 + 0.3f && y0 >= 0 && y1 * 16 <= body[0].Y1 + 0.3f,
                $"{name}: Inhalt {x0 * 16:0.0},{y0 * 16:0.0},{z0 * 16:0.0} bis {x1 * 16:0.0},{y1 * 16:0.0},{z1 * 16:0.0} im Körper {body[0]}");
        }
    }

    [Test]
    public static void TwoPlayersFeedAndEmptyByHand()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.B = g.Join("Bert");
        BlockPos nest = g.Feet.Offset(2, 0, 0), trough = g.Feet.Offset(2, 0, 1), mill = g.Feet.Offset(2, 0, -1);
        g.Server.SetBlocks((nest, BlockIds.Henbox), (trough, BlockIds.Trough), (mill, BlockIds.StampMill), (mill.Offset(0, 1, 0), BlockIds.StampMillTop));
        g.Wait(() => g.Block(nest) == BlockIds.Henbox && g.B.World.GetBlock(mill.Offset(0, 1, 0)) == BlockIds.StampMillTop, "alles steht");
        ItemStack[] Slots(BlockPos p) => g.Server.ContainerSlotsForTest(p);
        string? Seen(GameClient who, BlockPos p) => HandFed.ContentText(who.World.GetBlock(p), who.Displays.GetValueOrDefault(p));

        // Nest: Anna legt zwei befruchtete Eier hinein, Bert sieht sie und nimmt sie mit einem Stock in der Hand
        Hold(g, "Anna", S(ItemIds.FertileEgg, 2));
        Use(g, g.A, nest);
        Assert.True(Slots(nest).Sum(s => s.Count) == 1 && g.A.Inventory[0].Count == 1 && g.A.Container is null, "ein Ei hinein, kein Fenster");
        Use(g, g.A, nest);
        g.Wait(() => Seen(g.B, nest) == "2 Eier, alle befruchtet", "Bert sieht zwei Eier");
        Use(g, g.A, nest); // die Hand ist seit eben leer: Wer die Taste hält, holt sie nicht gleich zurück
        Assert.Equal(2, Slots(nest).Sum(s => s.Count), "ein verspäteter Klick nimmt nichts heraus");
        Hold(g, "Bert", S(ItemIds.Stick, 4));
        Use(g, g.B, nest);
        g.Wait(() => g.B.Inventory.CountOf(ItemIds.FertileEgg) == 2 && Slots(nest).All(s => s.IsEmpty) && Seen(g.A, nest) == "Leer", "Bert hat beide, Anna sieht das leere Nest");

        // Trog: Bert füllt, Anna nimmt mit leerer Hand alles heraus
        Hold(g, "Bert", S(ItemIds.Wheat, 20));
        Use(g, g.B, trough);
        Use(g, g.B, trough, many: true);
        g.Wait(() => Seen(g.A, trough) == $"6 von 16 Stück: {ItemRegistry.Get(ItemIds.Wheat).Name}", "Anna liest sechs Stück");
        Use(g, g.B, trough, many: true);
        Use(g, g.B, trough, many: true);
        g.Wait(() => g.B.Inventory[0].Count == 4 && Slots(trough)[0].Count == 16, "sechzehn passen, der Rest bleibt in der Hand");
        g.Fresh();
        g.Idle(700);
        Use(g, g.A, trough);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Wheat) == 16 && Slots(trough)[0].IsEmpty, "Anna hat das Futter");

        // Pochwerk über die obere Hälfte: Rohes hinein, die leere Hand nimmt erst das Fertige
        Hold(g, "Anna", S(ItemIds.Bone, 6));
        Use(g, g.A, mill.Offset(0, 1, 0), many: true);
        Assert.True(Slots(mill)[In].Count == 5 && g.A.Inventory[0].Count == 1, "fünf Knochen unten im Trog");
        g.Server.PutInContainerForTest(mill, Out, S(ItemIds.BoneMeal, 3));
        g.Wait(() => Seen(g.B, mill)?.Contains("Fertig: 3") == true, "Bert sieht das Fertige");
        g.Fresh();
        g.Idle(700);
        Use(g, g.A, mill);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.BoneMeal) == 3 && Slots(mill)[In].Count == 5, "zuerst das Mehl");
        g.A.SelectSlot(9);
        g.Idle(100);
        Use(g, g.A, mill.Offset(0, 1, 0));
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Bone) == 5 && Slots(mill).All(s => s.IsEmpty), "dann die Knochen");

        // aus einem offenen Fenster heraus angeklickt, öffnet sich auch keins
        g.Server.PutInContainerForTest(trough, 0, S(ItemIds.Wheat, 4));
        g.A.OpenBeside(trough);
        g.Wait(() => Slots(trough)[0].IsEmpty, "auch neben dem Inventar nimmt die leere Hand das Futter");
        Assert.True(g.A.Container is null && g.A.Sides.All(w => w is null), "kein Haupt- und kein Nebenfenster");
    }

    [Test]
    public static void ContentSurvivesLoadingAndFallsOutWhenBroken()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos nest, trough;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                (nest, trough) = (g.Feet.Offset(2, 0, 0), g.Feet.Offset(2, 0, 1));
                g.Server.SetBlocks((nest, BlockIds.Henbox), (trough, BlockIds.Trough));
                g.Wait(() => g.Block(trough) == BlockIds.Trough, "Nest und Trog stehen");
                Hold(g, "Anna", S(ItemIds.Egg, 2));
                Use(g, g.A, nest, many: true);
                Hold(g, "Anna", S(ItemIds.Rye, 5));
                Use(g, g.A, trough, many: true);
                Assert.True(g.Server.ContainerSlotsForTest(nest).Sum(s => s.Count) == 2 && g.Server.ContainerSlotsForTest(trough)[0].Count == 5, "gefüllt");
                g.Server.Stop();
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                g.Wait(() => g.Block(trough) == BlockIds.Trough && g.A.Displays.ContainsKey(nest) && g.A.Displays.ContainsKey(trough), "nach dem Laden wieder zu sehen");
                Assert.True(HandFed.ContentText(BlockIds.Henbox, g.A.Displays[nest]) == "2 Eier" && g.A.Displays[trough][0] is { Id: ItemIds.Rye, Count: 5 }, "derselbe Inhalt");
                g.A.SelectSlot(9);
                g.A.RequestBreak(nest);
                g.Wait(() => g.Block(nest) == BlockIds.Air, "Nest abgebaut");
                g.A.RequestBreak(trough);
                g.Wait(() => g.Block(trough) == BlockIds.Air, "Trog abgebaut");
                g.Wait(() => g.Server.CountForTest(ItemIds.Egg) == 2 && g.Server.CountForTest(ItemIds.Rye) == 5, "zwei Eier und fünf Körner liegen da oder stecken im Gepäck");
                g.Wait(() => !g.A.Displays.ContainsKey(nest) && !g.A.Displays.ContainsKey(trough), "und das Bild ist weg");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
