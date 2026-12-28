using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Lehmbackofen und Rennofen ohne Fenster, dazu die Esse mit Umschalt.</summary>
public static partial class HandFedTests
{
    private const int Coal = ContainerRules.FuelSlot, Ore = ContainerRules.InputSlot, Done = ContainerRules.OutputSlot;

    // ---------------- Regeln ----------------

    [Test]
    public static void TheOvenTakesASpotPerClickAndGivesTheFinishedFirst()
    {
        var oven = Box(ContainerKind.Oven);
        Assert.Equal(1, HandFed.Put(oven, S(ItemIds.Firewood, 9), many: false), "ein Scheit je Klick");
        Assert.Equal(5, HandFed.Put(oven, S(ItemIds.Firewood, 8), many: true), "mit Strg fünf");
        Assert.Equal(0, HandFed.Put(oven, S(ItemIds.Firewood, 3), many: true), "sechs sind voll");
        Assert.Equal(1, HandFed.Put(oven, S(ItemIds.Dough, 9), many: false), "ein Teig");
        Assert.Equal(Baking.GrainPerSpot, HandFed.Put(oven, S(ItemIds.SoakedGrain, 40), many: false), "ein Backplatz voll Keimkorn");
        Assert.Equal(2, HandFed.Put(oven, S(ItemIds.Dough, 9), many: true), "mit Strg, bis alle Plätze voll sind");
        Assert.Equal(0, HandFed.Put(oven, S(ItemIds.Dough, 9), many: false), "der fünfte Teig bleibt in der Hand");
        foreach (ushort id in (ushort[])[ItemIds.Loaf, ItemIds.Charcoal, ItemIds.Stick])
            Assert.True(HandFed.Put(Box(ContainerKind.Oven), S(id, 3), many: true) == 0, $"{ItemRegistry.Get(id).Name} kommt nicht hinein");

        oven = Box(ContainerKind.Oven, (Baking.FuelSlot, S(ItemIds.Firewood, 3)), (1, S(ItemIds.Dough)), (2, S(ItemIds.Loaf)), (3, S(ItemIds.Loaf)), (4, S(ItemIds.FriedFillet, 4)));
        Assert.Equal(0, HandFed.Take(oven, S(ItemIds.Dough)).Count, "mit Teig in der Hand nimmt man keinen heraus");
        Assert.True(HandFed.Take(oven, S(ItemIds.Loaf, 2)) is [{ Id: ItemIds.Loaf, Count: 1 }] && oven.Slots[2].IsEmpty && !oven.Slots[3].IsEmpty, "Laibe in der Hand nehmen den nächsten dazu, einen je Klick");
        ushort[] order = [.. Enumerable.Range(0, 5).SelectMany(_ => HandFed.Take(oven, ItemStack.Empty)).Select(s => s.Id)];
        Assert.True(order.SequenceEqual([ItemIds.Loaf, ItemIds.FriedFillet, ItemIds.Dough, ItemIds.Firewood]) && oven.IsEmpty, $"erst Fertiges, dann Rohes, zuletzt das Holz ({string.Join(", ", order)})");
    }

    [Test]
    public static void AHardToolGoesIntoTheOvenToBeTempered()
    {
        ushort axe = Selfcraft.Core.Content.ToolHeads.HeadOf(Metals.Tool(Metal.Iron, MetalTool.Axe)); // anlassen lässt sich nur der Kopf
        var brittle = Hardening.With(S(axe), HardState.Quenched);
        var oven = Box(ContainerKind.Oven, (1, S(ItemIds.Dough)));
        Assert.Equal(0, HandFed.Put(oven, S(axe), many: false), "weiches Werkzeug nicht");
        Assert.Equal(1, HandFed.Put(oven, brittle, many: false), "sprödes schon");
        Assert.True(HearthView.OvenText([.. oven.Slots.Skip(1), oven.Slots[0]]).Contains(Hardening.Status(brittle)), "das Infofeld nennt seinen Zustand");
        Assert.True(HandFed.Take(oven, ItemStack.Empty) is [var tool] && tool == brittle, "die leere Hand nimmt es vor dem Teig");
    }

    [Test]
    public static void TheBloomeryTakesExactlyOneCharge()
    {
        var furnace = Box(ContainerKind.Bloomery);
        Assert.True(HearthView.FullOre == 120 && HearthView.FullCoal == 6, "ein voller Brand: sechs Luppen zu 20 Brocken und einer Holzkohle");
        Assert.True(HandFed.Put(furnace, S(ItemIds.IronOreChunk, 64), many: false) == 1 && HandFed.Put(furnace, S(ItemIds.LimoniteChunk, 64), many: true) == HandFed.Many, "ein Brocken, mit Strg fünf, auch gemischt");
        for (int i = 0; i < 40; i++) HandFed.Put(furnace, S(ItemIds.IronOreChunk, 64), many: true);
        for (int i = 0; i < 9; i++) HandFed.Put(furnace, S(ItemIds.Charcoal, 64), many: false);
        Assert.True(furnace.InputOf(ItemIds.IronOreChunk) == 120 && furnace.Slots[Coal].Count == 6, $"mehr nimmt er nicht ({furnace.InputOf(ItemIds.IronOreChunk)}, {furnace.Slots[Coal].Count})");
        foreach (ushort id in (ushort[])[ItemIds.Lignite, ItemIds.Firewood, ItemIds.Bloom, ItemIds.CopperNugget])
            Assert.Equal(0, HandFed.Put(Box(ContainerKind.Bloomery), S(id, 5), many: true), $"{ItemRegistry.Get(id).Name} kommt nicht hinein");
        foreach (ushort id in (ushort[])[ItemIds.Coal, ItemIds.Coke, ItemIds.Anthracite])
            Assert.Equal(5, HandFed.Put(Box(ContainerKind.Bloomery), S(id, 5), many: true), $"{ItemRegistry.Get(id).Name} ist heiß genug");
        var lit = Box(ContainerKind.Bloomery);
        lit.Lit = true;
        Assert.True(HandFed.Put(lit, S(ItemIds.IronOreChunk, 5), many: false) == 0 && HandFed.Put(lit, S(ItemIds.Charcoal, 5), many: false) == 0, "solange er brennt, legt man nichts nach");

        furnace.Slots[Done] = Heat.With(S(ItemIds.Bloom, 2), 900);
        Assert.Equal(0, HandFed.Take(furnace, S(ItemIds.Charcoal, 2)).Count, "Holzkohle in der Hand nimmt nichts heraus");
        Assert.True(HandFed.Take(furnace, ItemStack.Empty) is [{ Id: ItemIds.Bloom, Count: 2 }], "zuerst die Luppen");
        var rest = HandFed.Take(furnace, ItemStack.Empty);
        Assert.True(rest.Where(s => Ores.IsIronChunk(s.Id)).Sum(s => s.Count) == 120 && rest.Any(s => s is { Id: ItemIds.Charcoal, Count: 6 }) && furnace.IsEmpty, "danach alles Erz und die Kohle");
        var old = Box(ContainerKind.Bloomery, (Ore, S(ItemIds.IronOreChunk, 64)), (3, S(ItemIds.IronOreChunk, 64)), (4, S(ItemIds.LimoniteChunk, 64)), (Coal, S(ItemIds.Charcoal, 64)));
        Assert.True(HandFed.Put(old, S(ItemIds.IronOreChunk), many: false) == 0 && HandFed.Take(old, ItemStack.Empty).Sum(s => s.Count) == 256, "aus alten Spielständen kommt alles heraus, auch über den Brand hinaus");
    }

    [Test]
    public static void BothOvensTellHeatTimeAndContent()
    {
        foreach (var v in (HearthView[])[new(true, false, 300, 255, 0, 0), new(false, true, 160, 1, 0, 255), new(false, false, 20, 0, 6, 17), new(true, true, 2550, 511, 15, 3)])
            Assert.Equal(v, HearthView.Unpack(v.Pack()), "Hin- und Rückweg");
        Assert.True(HearthView.OvenText(null) == "Leer" && HearthView.BloomeryText(null) == "Leer", "ohne Meldung");

        static string Oven(HearthView v, ItemStack wood, params ItemStack[] spots) =>
            HearthView.OvenText([.. spots, .. Enumerable.Repeat(ItemStack.Empty, Baking.Slots - spots.Length), wood, v.Marker(BlockIds.ClayOven)]);
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        var burning = new HearthView(true, false, 180, 6, 0, 0);
        var hot = new HearthView(false, true, 210, 15, 0, 0);
        Assert.Equal($"Das Feuer heizt: 180 °C, noch {0.6:0.0} Spielstunden\nRoh: 2 {N(ItemIds.Dough)}, {N(ItemIds.RawPie)}\nFeuerholz: 2 von 6",
            Oven(burning, S(ItemIds.Firewood, 2), S(ItemIds.Dough), S(ItemIds.Dough), S(ItemIds.RawPie)), "im Feuer");
        Assert.Equal($"Die Nachhitze backt: 210 °C, noch {1.5:0.0} Spielstunden\nFertig: 2 {N(ItemIds.Loaf)}\nBackt: {N(ItemIds.Dough)} 40 %",
            Oven(hot, ItemStack.Empty, S(ItemIds.Loaf), new(ItemIds.Dough, 1, 0, Baking.Done / 100 * 40), S(ItemIds.Loaf)), "in der Nachhitze");
        Assert.Equal("Kühlt aus: 120 °C", Oven(new(false, false, 120, 0, 0, 0), ItemStack.Empty), "danach");
        Assert.Equal($"Feuerholz: 6 von 6", Oven(new(false, false, 20, 0, 0, 0), S(ItemIds.Firewood, 6)), "kalt mit Holz");

        static string Bloomery(HearthView v, ItemStack coal, ItemStack ore, ItemStack bloom) => HearthView.BloomeryText([coal, ore, bloom, v.Marker(BlockIds.Bloomery)]);
        ItemStack none = ItemStack.Empty;
        Assert.Equal("Eisenerz: 40 von 120 · Holzkohle: 2 von 6", Bloomery(default, S(ItemIds.Charcoal, 2), S(ItemIds.IronOreChunk, 40), none), "gefüllt");
        Assert.Equal($"Brennt: 2 Luppen, noch {5.8:0.0} Spielstunden.", Bloomery(new(true, false, 0, 58, 2, 0), none, none, none), "im Brand");
        Assert.Equal("Fertig: 1 Luppe, glühend", Bloomery(default, none, none, Heat.With(S(ItemIds.Bloom), 900)), "heiß");
        Assert.Equal("Fertig: 3 Luppen", Bloomery(default, none, none, S(ItemIds.Bloom, 3)), "kalt");
        Assert.True(HandFed.ContentText(BlockIds.BloomeryLit, null) == "Leer" && HandFed.ContentText(Facings.Make(BlockIds.ClayOvenHot, 2), null) == "Leer", "in jedem Zustand und jeder Richtung");
    }

    [Test]
    public static void TheForgeTellsHeatContentAndFuel()
    {
        Assert.True(HandFed.ContentText(BlockIds.Forge, null) == "Leer" && HandFed.ContentText(BlockIds.ForgeLit, null) == "Leer", "ohne Meldung");
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        ItemStack none = ItemStack.Empty;
        string Forge(HearthView v, ItemStack piece, int coal = 0, ItemStack crucible = default, ItemStack done = default, params ItemStack[] content) => HandFed.ContentText(BlockIds.Forge,
            [piece, coal == 0 ? none : S(ItemIds.Charcoal, coal), done, crucible, .. content, .. Enumerable.Repeat(none, Casting.ContentSlots - content.Length), v.Marker(BlockIds.Forge)])!;
        ushort iron = Metals.Ingot(Metal.Iron), sword = Metals.Tool(Metal.Steel, MetalTool.Sword);
        Assert.Equal($"Das Feuer brennt: 1390 °C, noch {3.3:0.0} Spielstunden\n2 {N(iron)}: {Heat.Text(860)}\nHolzkohle: 12", Forge(new(true, false, 1390, 33, 0, 0), Heat.With(S(iron, 2), 860), 12), "im Feuer");
        Assert.Equal($"Kühlt aus: 400 °C\n{N(iron)}: {Heat.Text(20)}", Forge(new(false, false, 400, 0, 0, 0), S(iron)), "danach");
        Assert.Equal("Holzkohle: 6", Forge(new(false, false, 20, 0, 0, 0), none, 6), "kalt mit Kohle");
        var hot = Heat.With(S(sword), 850);
        Assert.Equal(Hardening.Status(hot), Forge(default, hot), "Werkzeug mit seinem Zustand");
        Assert.Equal($"Im Tiegel: 50 {N(ItemIds.CopperNugget)}, 5 {N(ItemIds.Cassiterite)}", Forge(default, none, 0, S(ItemIds.Crucible), none, S(ItemIds.CopperNugget, 40), S(ItemIds.CopperNugget, 10), S(ItemIds.Cassiterite, 5)), "was im Tiegel liegt");
        Assert.Equal($"Ohne Tiegel: 5 {N(ItemIds.Cassiterite)}", Forge(default, none, content: S(ItemIds.Cassiterite, 5)), "ohne Tiegel schmilzt es nicht");
        var molten = Casting.Molten(Metal.Copper, 200, 1150);
        Assert.Equal(Casting.Describe(molten), Forge(default, none, 0, molten), "geschmolzen");
        Assert.Equal($"Tiegel leer\nFertig: 2 {N(ItemIds.Sulfur)}", Forge(default, none, 0, S(ItemIds.Crucible), S(ItemIds.Sulfur, 2)), "Schwefel aus Pyrit");
    }

    [Test]
    public static void TheChargeIsVisibleInBothOvens()
    {
        ItemStack none = ItemStack.Empty;
        IReadOnlyList<ModelBox> Oven(int wood, bool lit = false, ushort bread = 0) => Models.Shown(lit ? BlockIds.ClayOvenLit : BlockIds.ClayOven,
            [bread == 0 ? none : S(bread), none, none, none, wood == 0 ? none : S(ItemIds.Firewood, wood), new HearthView(lit, false, 20, 0, 0, 0).Marker(BlockIds.ClayOven)]);
        Assert.Equal(0, Oven(0).Count, "leer nichts, der Zustand ist kein Gegenstand im Ofen");
        for (int n = 1; n <= Baking.MaxWood; n++) Assert.Equal(n, Oven(n).Count, "je Scheit ein Stück");
        Assert.True(Oven(2, bread: ItemIds.Dough).Count == 2 + Oven(0, bread: ItemIds.Dough).Count, "Teig und Holz zugleich");
        Assert.True(Oven(6, lit: true).Min(b => b.Y0) > Oven(6).Min(b => b.Y0), "im Feuer liegt es auf der Glut");

        IReadOnlyList<ModelBox> Bloomery(int ore, int coal, int bloom = 0, int burning = 0, double heat = 20) => Models.Shown(burning > 0 ? BlockIds.BloomeryLit : BlockIds.Bloomery,
        [
            coal == 0 ? none : S(ItemIds.Charcoal, coal), ore == 0 ? none : S(ItemIds.IronOreChunk, ore), bloom == 0 ? none : Heat.With(S(ItemIds.Bloom, bloom), heat),
            new HearthView(burning > 0, false, 0, 50, burning, 0).Marker(BlockIds.Bloomery),
        ]);
        static float Low(IReadOnlyList<ModelBox> m) => Models.Bounds(m).Y0 * 16;
        static float Top(IReadOnlyList<ModelBox> m) => Models.Bounds(m).Y1 * 16;
        Assert.Equal(0, Bloomery(0, 0).Count, "leer nichts");
        int lump = Bloomery(10, 0).Count, piece = Bloomery(0, 1).Count;
        Assert.True(lump > 0 && piece > 0, "Erz und Kohle in ihrer Form");
        for (int n = 1; n <= Smithing.MaxBlooms; n++) Assert.Equal(n * (2 * lump + piece), Bloomery(20 * n, n).Count, $"für {n} Luppen je zwei Brocken Erz und eine Kohle");
        Assert.True(Bloomery(5, 0).Count == lump && Top(Bloomery(5, 0)) < Top(Bloomery(10, 0)) && Bloomery(25, 0).Count == 3 * lump, "ein angefangener Brocken ist kleiner");
        Assert.True(Top(Bloomery(20, 1)) < 4.4f && Top(Bloomery(60, 3)) is > 5 and < 5.8f && Top(Bloomery(120, 6)) > 6.5f, "wenig liegt niedrig, voll reicht es bis unter den Rand der Öffnung");
        IReadOnlyList<ModelBox> Other(ushort ore) => Models.Shown(BlockIds.Bloomery, [S(ItemIds.Charcoal, 6), S(ore, 120), none, default(HearthView).Marker(BlockIds.Bloomery)]);
        var kinds = Ores.IronChunks.Select(id => Other(id).Select(q => q.Tile).ToHashSet()).ToList();
        Assert.True(kinds.All(k => k.Count > 1) && !kinds[0].SetEquals(kinds[1]) && !kinds[0].SetEquals(kinds[2]) && !kinds[1].SetEquals(kinds[2]), "jedes Eisenerz in seiner Farbe");
        Assert.True(Top(Bloomery(0, 0, burning: 6)) > Top(Bloomery(0, 0, burning: 1)), "ein großer Brand glüht höher");
        var cold = Bloomery(0, 0, bloom: 2);
        var hot = Bloomery(0, 0, bloom: 2, heat: 900);
        Assert.True(cold.Count > 0 && cold.Count == hot.Count && !cold[0].Tile.Equals(hot[0].Tile), "Luppen, heiße glühen");
        Assert.True(Bloomery(0, 0, 6).Count == 3 * cold.Count && Bloomery(120, 6, 6).Count > 2 * cold.Count && Bloomery(20, 1, 2).Count == cold.Count + Bloomery(20, 1).Count, "neues Erz liegt sichtbar über den fertigen Luppen");
        foreach (var m in new[] { Bloomery(5, 0), Bloomery(0, 6), Bloomery(45, 2), Bloomery(120, 6), Bloomery(256, 64), Other(ItemIds.LimoniteChunk), Other(ItemIds.MagnetiteChunk), cold, Bloomery(0, 0, 6), Bloomery(120, 6, 6) })
        {
            Assert.True(Low(m) is > 2.6f and < 3, $"alles steht unten in der Öffnung auf, nichts schwebt: {Low(m):0.00}");
            var (x0, _, z0, x1, y1, z1) = Models.Bounds(m);
            Assert.True(x0 * 16 > 5.6f && x1 * 16 < 10.4f && y1 * 16 < 7.05f && z0 * 16 > 10.3f && z1 * 16 < 14.5f,
                $"alles liegt hinter dem Abstichloch, nichts über seinem Rand: x {x0 * 16:0.0} bis {x1 * 16:0.0}, bis y {y1 * 16:0.0}, z {z0 * 16:0.0} bis {z1 * 16:0.0}");
        }
    }

    // ---------------- In der Welt ----------------

    [Test]
    public static void TwoPlayersBakeWithoutAWindow()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.B = g.Join("Bert");
        var oven = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks((oven, Facings.Make(BlockIds.ClayOven, 1)));
        g.Wait(() => ContainerRules.KindOf(g.B.World.GetBlock(oven)) == ContainerKind.Oven, "der Ofen steht");
        string Seen(GameClient who) => HandFed.ContentText(who.World.GetBlock(oven), who.Displays.GetValueOrDefault(oven))!;
        Assert.Equal("Leer", Seen(g.B), "leer und kalt");

        Hold(g, "Anna", S(ItemIds.Firewood, 8));
        Use(g, g.A, oven);
        Use(g, g.A, oven, many: true);
        g.Wait(() => g.A.Inventory[0].Count == 2 && Seen(g.B) == "Feuerholz: 6 von 6", "sechs Scheite, Bert sieht sie");
        Hold(g, "Bert", S(ItemIds.Dough, 3));
        Use(g, g.B, oven);
        g.B.UseBlock(oven, sneak: true); // Umschalt geht weiter
        g.Wait(() => g.B.Inventory[0].Count == 1 && Seen(g.A).Contains($"Roh: 2 {ItemRegistry.Get(ItemIds.Dough).Name}"), "zwei Teige, Anna liest es");
        Assert.True(g.A.Container is null && g.B.Container is null, "kein Fenster");

        // fast fertig gebacken, dann die Nachhitze
        foreach (int spot in (int[])[Baking.FirstSlot, Baking.FirstSlot + 1]) g.Server.PutInContainerForTest(oven, spot, new ItemStack(ItemIds.SpeltPartBaked, 1, 0, Baking.Done / 100 * 95));
        g.Server.HeatOvenForTest(oven, 60);
        g.Wait(() => Seen(g.B).StartsWith("Die Nachhitze backt: ") && Seen(g.B).Contains($"Backt: 2 {ItemRegistry.Get(ItemIds.SpeltPartBaked).Name} 9"), "Bert liest Hitze und Backstand");
        g.Wait(() => Seen(g.A).Contains($"Fertig: 2 {ItemRegistry.Get(ItemIds.Loaf).Name}"), "zwei Laibe");
        g.A.SelectSlot(9);
        g.Idle(700);
        Use(g, g.A, oven);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Loaf) == 1, "ein Laib je Klick");
        g.Fresh();
        g.Idle(100);
        Use(g, g.A, oven);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Loaf) == 1 && g.Server.ContainerSlotsForTest(oven).Skip(Baking.FirstSlot).All(s => s.IsEmpty), "der zweite");

        g.Server.LightForTest(oven);
        g.Wait(() => Seen(g.B).StartsWith("Das Feuer heizt: ") && Seen(g.B).EndsWith("Feuerholz: 5 von 6"), $"es brennt, das erste Scheit ist im Feuer ({Seen(g.B)})");
        g.Fresh();
        g.Idle(100);
        Use(g, g.A, oven);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Firewood) == 5 && g.Server.ContainerSlotsForTest(oven).All(s => s.IsEmpty), "die leere Hand nimmt auch das Holz, das noch nicht brennt");
    }

    [Test]
    public static void TheBloomeryIsChargedAndEmptiedByHandAndKeepsItsLoad()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos furnace;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                g.B = g.Join("Bert");
                furnace = g.Feet.Offset(2, 0, 0);
                g.Server.SetBlocks((furnace, BlockIds.Bloomery));
                string Seen(GameClient who) => HandFed.ContentText(who.World.GetBlock(furnace), who.Displays.GetValueOrDefault(furnace))!;
                string State() => BlockInfo.StateText(g.B.World, furnace, g.B.World.GetBlock(furnace));
                g.Wait(() => g.B.World.GetBlock(furnace) == BlockIds.Bloomery && State() == "Kein Kamin auf dem Ofen." && Seen(g.B) == "Leer", "Bert liest, was fehlt, auch am unberührten Ofen");
                Hold(g, "Anna", S(ItemIds.IronOreChunk, 64));
                for (int i = 0; i < 9; i++) Use(g, g.A, furnace, many: true);
                Hold(g, "Bert", S(ItemIds.Charcoal, 9));
                for (int i = 0; i < 8; i++) Use(g, g.B, furnace);
                g.Wait(() => g.A.Inventory[0].Count == 64 - 45 && g.B.Inventory[0].Count == 3 && Seen(g.A).EndsWith("Eisenerz: 45 von 120 · Holzkohle: 6 von 6"), $"gefüllt ({Seen(g.A)})");
                g.Server.SetBlocks((furnace.Offset(0, 1, 0), BlockIds.BloomeryChimney));
                g.Wait(() => State() == "" && Seen(g.B) == "Eisenerz: 45 von 120 · Holzkohle: 6 von 6", "mit Kamin fehlt nichts mehr");
                g.Server.LightForTest(furnace);
                g.Wait(() => Seen(g.B).StartsWith("Brennt: 2 Luppen, noch ") && Seen(g.B).EndsWith("Eisenerz: 5 von 120 · Holzkohle: 4 von 6"), $"zwei Luppen im Brand ({Seen(g.B)})");
                Use(g, g.B, furnace);
                Assert.True(g.B.Inventory[0].Count == 3 && g.A.Container is null && g.B.Container is null, "im Brand nimmt er nichts mehr, und kein Fenster geht auf");
                g.Server.Stop();
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                g.Wait(() => g.Block(furnace) == BlockIds.BloomeryLit && g.A.Displays.ContainsKey(furnace), "nach dem Laden brennt er weiter");
                Assert.True(HearthView.BloomeryText(g.A.Displays[furnace]).Contains("Brennt: 2 Luppen") && g.Server.ContainerSlotsForTest(furnace)[Ore].Count == 5, "mit demselben Brand und Rest");
                // Fertige, glühende Luppen: mit der Zange in der Nebenhand
                g.Server.PutInContainerForTest(furnace, Done, Heat.With(S(ItemIds.Bloom, 2), 900));
                g.Server.SetOffHandForTest("Anna", S(ItemIds.SteelTongs));
                g.Wait(() => Tongs.Ready(g.A.OffHand) && HearthView.BloomeryText(g.A.Displays[furnace]).Contains("Fertig: 2 Luppen, glühend"), "sie glühen im Ofen");
                g.A.SelectSlot(9);
                g.Idle(100);
                Use(g, g.A, furnace);
                g.Wait(() => g.A.Inventory.CountOf(ItemIds.Bloom) == 2 && g.Server.ContainerSlotsForTest(furnace)[Ore].Count == 5, "erst die Luppen");
                g.A.SelectSlot(8);
                g.Idle(100);
                Use(g, g.A, furnace);
                g.Wait(() => g.A.Inventory.CountOf(ItemIds.IronOreChunk) == 5 && g.A.Inventory.CountOf(ItemIds.Charcoal) == 4, "dann Erz und Kohle");

                // Abbauen: Was darin liegt, fällt heraus
                g.Fresh();
                g.Server.PutInContainerForTest(furnace, Ore, S(ItemIds.LimoniteChunk, 30));
                g.Server.PutInContainerForTest(furnace, Coal, S(ItemIds.Charcoal, 3));
                g.Server.SetSlotForTest("Anna", 0, S(Metals.Tool(Metal.Steel, MetalTool.Pickaxe)));
                g.A.SelectSlot(0);
                g.Wait(() => !g.A.Inventory[0].IsEmpty, "Spitzhacke");
                g.A.RequestBreak(furnace);
                g.Wait(() => g.Block(furnace) == BlockIds.Air && g.Server.CountForTest(ItemIds.LimoniteChunk) == 30 && g.Server.CountForTest(ItemIds.Charcoal) == 3, "Erz und Kohle sind da");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void TheForgeTakesCoalAndMetalWithShift()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var forge = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks((forge, BlockIds.Forge));
        g.Wait(() => g.Block(forge) == BlockIds.Forge, "die Esse steht");
        ItemStack[] Slots() => g.Server.ContainerSlotsForTest(forge);
        void Shift(bool many = false) { g.A.UseBlock(forge, sneak: true, many: many); g.Idle(150); }
        ushort ingot = Metals.Ingot(Metal.Iron);

        Hold(g, "Anna", S(ItemIds.Charcoal, 9));
        Shift();
        Shift(many: true);
        g.Wait(() => Slots()[Coal].Count == 6 && g.A.Inventory[0].Count == 3 && g.A.Container is null, "eine Holzkohle, mit Strg fünf");
        Hold(g, "Anna", S(ingot, 1));
        Shift();
        g.Wait(() => Slots()[ContainerRules.ForgeHeatSlot] is var laid && laid.Id == ingot && g.A.Inventory[0].IsEmpty, "der Barren liegt in der Glut");
        Shift();
        Assert.True(!Slots()[ContainerRules.ForgeHeatSlot].IsEmpty, "ein verspäteter Klick holt ihn nicht gleich zurück");
        string Seen() => HandFed.ContentText(g.Block(forge), g.A.Displays.GetValueOrDefault(forge))!;
        g.Wait(() => Seen() == $"{ItemRegistry.Get(ingot).Name}: {Heat.Text(Heat.Ambient)}\nHolzkohle: 6", "das Infofeld nennt Stück und Kohle");
        g.Server.SetFireTemperatureForTest(forge, 900);
        g.Wait(() => Seen().StartsWith("Kühlt aus: ") && Seen().Contains(ItemRegistry.Get(ingot).Name) && !Seen().Contains($": {Heat.Text(Heat.Ambient)}"), "die Glut und wie heiß der Barren darin wird");
        Hold(g, "Anna", S(ItemIds.Stick, 2));
        Shift();
        Assert.True(g.A.Inventory[0].Count == 2 && !Slots()[ContainerRules.ForgeHeatSlot].IsEmpty, "Stöcke gehören nicht hinein");
        g.Fresh();
        g.Idle(700);
        Shift();
        g.Wait(() => g.A.Inventory.CountOf(ingot) == 1 && Slots()[ContainerRules.ForgeHeatSlot].IsEmpty && Slots()[Coal].Count == 6, "die leere Hand nimmt den Barren, die Kohle bleibt");
        g.A.UseBlock(forge);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Forge, "ohne Umschalt öffnet sich das Fenster wie bisher");
    }
}
