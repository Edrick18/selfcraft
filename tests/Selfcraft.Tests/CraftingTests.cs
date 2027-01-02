using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class CraftingTests
{
    [Test]
    public static void CatalogExplainsEveryListedItem()
    {
        Assert.True(ItemCatalog.Listed.Count > 30, $"Liste hat {ItemCatalog.Listed.Count} Einträge");
        Assert.True(!ItemCatalog.Listed.Any(d => BlockRegistry.IsLiquid(d.Id) && !Waterlife.Is(d.Id) || d.Id == BlockIds.CampfireLit), "Wasser und brennende Feuer nicht in der Liste");
        foreach (var d in ItemCatalog.Listed)
        {
            bool known = ItemCatalog.RecipesFor(d.Id).Any() || ItemCatalog.ProcessesFor(d.Id).Any() || ItemCatalog.Source(d.Id).Length > 0;
            Assert.True(known, $"{d.Name}: weder Rezept noch Fundort");
        }
        Assert.True(ItemCatalog.Matches(ItemRegistry.Get(ItemIds.FlintAxe), "BEIL"), "Suche ohne Groß- und Kleinschreibung");
        Assert.True(ItemCatalog.ProcessesUsing(ItemIds.Flint).Count(p => p.Station == ContainerKind.Knapping) >= 5, "aus Feuerstein klopft man die Werkzeugteile");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.RawVessel).Any(p => p.Station == ContainerKind.ClayForming), "Gefäß wird aus Ton geformt");
        Assert.True(!ItemCatalog.RecipesFor(ItemIds.FlintPickaxe).Any() && !ItemCatalog.Listed.Any(d => d.Id == ItemIds.FlintPickaxe),
            "keine Spitzhacke aus Feuerstein");
        Assert.True(!ItemCatalog.RecipesFor(ItemIds.RawVessel).Any() && !ItemCatalog.RecipesFor(Metals.RawMold(MoldShape.Axe)).Any(),
            "Gefäß und Gussformen nicht mehr im Raster");
        Assert.True(ItemCatalog.ProcessesFor(BlockIds.Vessel).Any(p => p.Station == ContainerKind.PitKiln), "Gefäß aus der Brenngrube");

        // Fehlende Zutaten: Schaufel braucht Schaufelblatt über einem Stock (wie in Vintage Story); da ist nur das Blatt.
        var inv = new Inventory();
        inv.Add(new ItemStack(ItemRegistry.Head(FlintHead.Shovel), 1));
        var shovel = ItemCatalog.RecipesFor(ItemIds.FlintShovel).Single();
        var missing = ItemCatalog.Missing(shovel, inv);
        Assert.Equal(1, missing.Count(m => m), "eine Zutat fehlt");
        Assert.True(missing[Array.IndexOf(shovel.Inputs, ItemIds.Stick)] && !missing[Array.IndexOf(shovel.Inputs, ItemRegistry.Head(FlintHead.Shovel))], "der Stock fehlt, das Blatt nicht");
        // Mengen: Fackel braucht zwei Trockengras in einem Feld
        inv.Add(new ItemStack(ItemIds.DryGrass, 1));
        inv.Add(new ItemStack(ItemIds.Stick, 1));
        var torch = Recipes.All.Single(r => r.Id == 90); // die aus Trockengras; daneben die aus einem Schilfhalm
        Assert.True(ItemCatalog.Missing(torch, inv)[Array.IndexOf(torch.Inputs, ItemIds.DryGrass)], "ein Trockengras reicht nicht");

        // Anzeige oben: siehe BlockInfoTests
    }

    /// <summary>
    /// „Auch zu finden“ steht im Gepäck nur bei dem, was man herstellen und auch fertig aus der Welt holen kann, „Fundort“ nur bei dem, was es ohne Rezept in der
    /// Welt gibt (<see cref="Reach.InWorld"/> rechnet das aus). Vor einer Erklärung oder der Herstellung in Worten steht kein Vorwort.
    /// </summary>
    [Test]
    public static void OnlyWhatTheWorldGivesIsAlsoFound()
    {
        const string also = "Auch zu finden: ", place = "Fundort: ";
        // in der Welt, aber nicht als Beute eines Blocks oder Tiers: in alten Bauwerken, in der Waschpfanne, am Stamm und vom wilden Strauch
        ushort[] elsewhere = [TorchHolders.Old.First, RuinChests.PageItem, ItemIds.GoldNugget, ItemIds.Resin, .. BerryItems.Cuttings,
            Selfcraft.Core.Content.Trade.TradeIds.Coin, // alte Münzen liegen in alten Truhen und im Pfannensand
            .. Enumerable.Range(0, Corroded.Count).Select(Corroded.Block), // verrostete Metallblöcke stecken in Ruinenmauern
            .. Clutter.Items, // Ruinen-Zierat steht in Ruinen
            Selfcraft.Core.Content.SkyIds.Lugworm, // die Ebbe legt seine Häufchen frei
            .. Enumerable.Range(0, ushort.MaxValue).Select(i => (ushort)i).Where(Selfcraft.Core.Content.RelicIds.IsStuff), // Baustoffe der Schiffswracks und Tempel
            BlockIds.OldHay, .. Enumerable.Range(0, Nature.Carcasses.Length).Select(k => Nature.Carcass(k))]; // ebenso altes Heu und trockene Kadaver
        var wrong = new List<string>();
        int found = 0;
        foreach (var d in ItemCatalog.Listed)
        {
            string text = ItemCatalog.Source(d.Id), note = ItemCatalog.SourceNote(d.Id), world = Reach.InWorld(d.Id);
            bool made = ItemCatalog.RecipesFor(d.Id).Any() || ItemCatalog.ProcessesFor(d.Id).Any();
            string right = text.Length == 0 ? "" : made ? (world.Length > 0 ? also : "") + text
                : (ItemCatalog.Explains(d.Id) || world.Length == 0 && !elsewhere.Contains(d.Id) ? "" : place) + text;
            if (text.Length == 0 && world.Length > 0) wrong.Add($"{d.Name} ({world}): kein Text dazu");
            if (note != right) wrong.Add($"{d.Name} ({(world.Length > 0 ? world : "nicht in der Welt")}): „{note[..Math.Min(note.Length, 60)]}“");
            if (note.StartsWith(also, StringComparison.Ordinal)) found++;
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} Dinge mit falschem Vorwort: {string.Join("; ", wrong.Take(12))}");
        Assert.True(found >= 10, $"nur {found} Dinge sind auch zu finden");

        foreach (ushort id in new[] { BlockIds.Trough, BlockIds.Henbox, ItemIds.Loaf, ItemIds.Leather, ItemIds.Sandwich, ItemIds.RawCake, BlockIds.BoardFence, BlockIds.FenceGate, ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Chain, ArmorStuff.Iron) })
            Assert.Equal(ItemCatalog.Source(id), ItemCatalog.SourceNote(id), $"{ItemRegistry.Get(id).Name}: ohne Vorwort");
        foreach (ushort id in new[] { ItemIds.Stick, ItemIds.CopperNugget, ItemIds.MalachiteChunk, ItemIds.ReedStalk, ItemIds.RawFillet, ItemIds.Firewood, ItemIds.Lime })
            Assert.True(ItemCatalog.SourceNote(id).StartsWith(also, StringComparison.Ordinal), $"{ItemRegistry.Get(id).Name}: liegt auch in der Welt");
        Assert.True(ItemCatalog.SourceNote(BlockIds.Sand).StartsWith(place, StringComparison.Ordinal), "ohne Rezept heißt es Fundort");
    }

    /// <summary>
    /// Texte aus zwei Stücken passen zusammen: Hinter „… erlegen; auch“ geht der Satz weiter, dort fängt kein neuer groß an, und auf einen Punkt folgt kein
    /// weiteres Satzzeichen.
    /// </summary>
    [Test]
    public static void ComposedTextsHaveCleanSeams()
    {
        var seam = new System.Text.RegularExpressions.Regex(@"\.[;,:]|(?<!\.)\.\.(?!\.)");
        var also = new System.Text.RegularExpressions.Regex(@"erlegen; auch (?!Kadaver )\p{Lu}"); // hier setzt ItemCatalog.Source zusammen, „Kadaver“ ist ein Hauptwort
        var wrong = new List<string>();
        void Check(string where, string text, bool source = false)
        {
            var m = seam.Match(text);
            if (!m.Success && source) m = also.Match(text);
            if (m.Success) wrong.Add($"{where}: „{text[Math.Max(0, m.Index - 25)..Math.Min(text.Length, m.Index + 25)]}“");
        }
        foreach (var d in ItemCatalog.Listed)
        {
            Check(d.Name, ItemCatalog.Source(d.Id), true);
            Check($"{d.Name}, Verwendung", ItemCatalog.OtherUses(d.Id));
        }
        foreach (var p in ItemCatalog.Processes()) Check($"{ItemRegistry.Get(p.Output).Name}, Verfahren", p.Note);
        foreach (var page in Lexicon.Guides)
            foreach (string line in page.Parts.SelectMany(p => p.Lines)) Check(page.Title, line);
        Assert.True(wrong.Count == 0, $"{wrong.Count} Texte mit falscher Naht: {string.Join("; ", wrong.Take(12))}");
        Assert.True(ItemCatalog.Source(ItemIds.RawFillet).Contains("erlegen. Auch aus einem ganzen Fisch"), ItemCatalog.Source(ItemIds.RawFillet));
        Assert.True(ItemCatalog.Source(ItemIds.Thorn).Contains(". Auch Beute von Monstern"), ItemCatalog.Source(ItemIds.Thorn));
    }

    [Test]
    public static void RecipesMatchRegardlessOfOrder()
    {
        // Form wie in Vintage Story: Kopf über dem Stock, in jeder Spalte und Höhe
        var grid = Enumerable.Repeat(ItemStack.Empty, 9).ToArray();
        grid[3] = new ItemStack(ItemRegistry.Head(FlintHead.Shovel), 5);
        grid[6] = new ItemStack(ItemIds.Stick, 1);
        Assert.Equal(ItemIds.FlintShovel, Recipes.Match(grid)?.Output.Id ?? 0, "Schaufel aus Blatt über dem Stock");
        grid[3] = new ItemStack(ItemIds.Flint, 3);
        Assert.True(Recipes.Match(grid) is null, "aus rohem Feuerstein wird im Raster nichts");
        grid[3] = new ItemStack(ItemRegistry.Head(FlintHead.Hoe), 1);
        Assert.Equal(ItemIds.FlintHoe, Recipes.Match(grid)?.Output.Id ?? 0, "mit dem Hackenblatt wird es eine Hacke");
        grid[5] = new ItemStack(BlockIds.Dirt, 1);
        Assert.True(Recipes.Match(grid) is null, "mit Erde dabei passt nichts");

        // Keine zwei Rezepte mit denselben Zutaten in derselben Lage.
        var twins = Recipes.All.GroupBy(Recipes.KeyOf).Where(g => g.Count() > 1)
            .Select(g => string.Join(" = ", g.Select(r => $"{r.Id} {ItemRegistry.Get(r.Output.Id).Name}")));
        Assert.Equal("", string.Join("; ", twins), "Rezepte eindeutig");
        foreach (var r in Recipes.All)
        {
            Assert.True(ItemRegistry.Exists(r.Output.Id) && r.Inputs.All(ItemRegistry.Exists), $"Rezept {r.Id} kennt alle Dinge");
            Assert.True(r.Inputs.Length <= Recipes.GridSize, $"Rezept {r.Id} passt ins Raster");
        }
    }

    [Test]
    public static void ClickingSlotsLikeMinecraft()
    {
        var slot = new ItemStack(ItemIds.Flint, 10);
        var cursor = ItemStack.Empty;
        Inventory.Click(ref slot, ref cursor, right: true);
        Assert.True(slot.Count == 5 && cursor.Count == 5, "rechts nimmt die Hälfte");
        Inventory.Click(ref slot, ref cursor, right: true);
        Assert.True(slot.Count == 6 && cursor.Count == 4, "rechts legt einen ab");
        Inventory.Click(ref slot, ref cursor, right: false);
        Assert.True(slot.Count == 10 && cursor.IsEmpty, "links legt alles ab");

        var other = new ItemStack(ItemIds.Stick, 3);
        Inventory.Click(ref slot, ref other, right: false);
        Assert.True(slot.Id == ItemIds.Stick && other.Id == ItemIds.Flint, "verschiedene Dinge werden getauscht");

        var tool = new ItemStack(ItemIds.FlintAxe, 1);
        var hand = new ItemStack(ItemIds.FlintAxe, 1);
        Inventory.Click(ref tool, ref hand, right: false);
        Assert.True(tool.Count == 1 && hand.Count == 1, "Werkzeuge stapeln sich nicht");

        var inv = new Inventory();
        inv.Add(new ItemStack(ItemIds.FlintKnife, 1));
        for (int i = 0; i < 129; i++) Assert.True(!inv.Wear(0), "hält noch");
        Assert.Equal(129, inv[0].Data, "abgenutzt");
        Assert.True(inv.Wear(0) && inv[0].IsEmpty, "nach 130 Mal zerbrochen (Feuersteinmesser wie in Vintage Story)");
    }

    [Test]
    public static void BlocksDropTheRightThings()
    {
        var rng = new Random(1);
        var pick = ItemRegistry.Tool(Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
        var stone = BlockRegistry.Get(BlockIds.Stone);
        Assert.True(BlockDrops.Roll(BlockIds.Stone, null, rng).Count == 0, "Stein mit der Hand gibt nichts");
        Assert.Equal(ItemIds.StoneChunk, BlockDrops.Roll(BlockIds.Stone, pick, rng)[0].Id, "Stein mit Spitzhacke");
        Assert.True(BlockDrops.BreakSeconds(stone, pick) is > 1.5 and < 2.5 && double.IsInfinity(BlockDrops.BreakSeconds(stone, null)), "Stein geht mit der Spitzhacke, die Hand prallt ab");

        // Vintage Story: Laub gibt selten Stock oder Eichensamen, Gras ohne Messer nichts, Kies keinen Feuerstein
        int seeds = 0, sticks = 0, grass = 0, flint = 0;
        for (int i = 0; i < 2000; i++)
        {
            foreach (var d in BlockDrops.Roll(BlockIds.Leaves, null, rng))
            {
                if (d.Id == ItemIds.OakSeed) seeds++;
                if (d.Id == ItemIds.Stick) sticks++;
            }
            grass += BlockDrops.Roll(BlockIds.TallGrass, null, rng).Count;
            flint += BlockDrops.Roll(BlockIds.Gravel, null, rng).Count(d => d.Id == ItemIds.Flint);
        }
        Assert.True(seeds is > 15 and < 70, $"Laub: selten ein Eichensamen ({seeds} von 2000)");
        Assert.True(sticks is > 15 and < 70, $"Laub: selten ein Stock ({sticks} von 2000)");
        Assert.Equal(0, grass, "Gras ohne Messer gibt nichts");
        Assert.Equal(0, flint, "Kies gibt keinen Feuerstein");
        Assert.Equal(ItemIds.Flint, BlockDrops.Roll(BlockIds.LooseFlint, null, rng)[0].Id, "loser Feuerstein");
        Assert.True(BlockDrops.Roll(BlockIds.LooseStones, null, rng).All(d => d.Id == ItemIds.StoneChunk), "lose Steine geben Steinbrocken");
        Assert.Equal(ItemIds.CopperNugget, BlockDrops.Roll(BlockIds.LooseCopper, null, rng)[0].Id, "loser Kupferbrocken mit der Hand");
        Assert.Equal(ItemIds.Cassiterite, BlockDrops.Roll(BlockIds.LooseTin, null, rng)[0].Id, "loser Zinnstein mit der Hand");
        Assert.True(BlockDrops.Roll(BlockIds.OldBogIron, null, rng) is [{ Id: BlockIds.Dirt, Count: 1 }], "wo früher Raseneisenerz lag, ist nur noch Erde");
    }

    [Test]
    public static void DragSpreadsStackOverSlots()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            a.SendChat("/gib feuerstein 14");
            a.SendChat("/gib stock 1");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == 14 && a.Inventory.CountOf(ItemIds.Stick) == 1, Pump, "Feuerstein und Stock");
            int flintSlot = Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.Flint);
            int stickSlot = Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.Stick);
            Luggage.Wear(server, a, Pump);

            // Ganzen Stapel aufnehmen und links über drei leere Felder und das Feld mit dem Stock ziehen.
            a.ClickSlot(SlotArea.Inventory, flintSlot, 0);
            Assert.Eventually(() => a.Cursor.Id == ItemIds.Flint && a.Cursor.Count == 14, Pump, "Stapel am Mauszeiger");
            a.SpreadSlots(false, [(SlotArea.Inventory, 20), (SlotArea.Inventory, 21), (SlotArea.Inventory, stickSlot), (SlotArea.Inventory, 22)]);
            Assert.Eventually(() => a.Inventory[20].Count == 4 && a.Inventory[21].Count == 4 && a.Inventory[22].Count == 4, Pump, "je vier verteilt");
            Assert.Equal(2, a.Cursor.Count, "Rest bleibt am Mauszeiger");
            Assert.Equal(ItemIds.Stick, a.Inventory[stickSlot].Id, "Stock nicht angetastet");

            // Rechts: je eines, auch ins Herstellraster.
            a.SpreadSlots(true, [(SlotArea.Grid, 0), (SlotArea.Grid, 4)]);
            Assert.Eventually(() => a.Grid[0].Count == 1 && a.Grid[4].Count == 1 && a.Cursor.IsEmpty, Pump, "je eines ins Raster");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void CraftToolsAndUseThem()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int Count(ushort id) => a.Inventory.Snapshot().Where(s => s.Id == id).Sum(s => s.Count);

            ushort head = ItemRegistry.Head(FlintHead.Axe);
            Luggage.Wear(server, a, Pump);
            a.SendChat("/gib beilkopf 1");
            a.SendChat("/gib stock 1");
            a.SendChat("/gib flax_fibers 5");
            Assert.Eventually(() => Count(head) == 1 && Count(ItemIds.Stick) == 1 && Count(ItemIds.FlaxFibers) == 5, Pump, "Zutaten");

            // Flachszwirn: Rezept einlegen, Ergebnis an den Mauszeiger nehmen und ins Feld 20 legen.
            a.FillRecipe(2);
            Assert.Eventually(() => a.GridRecipe?.Output.Id == ItemIds.Cordage && Count(ItemIds.FlaxFibers) == 1, Pump, "vier Fasern im Raster");
            a.ClickSlot(SlotArea.Output, 0, 0);
            Assert.Eventually(() => a.Cursor.Id == ItemIds.Cordage && a.Grid.All(g => g.IsEmpty), Pump, "Schnur am Mauszeiger, Raster leer");
            a.ClickSlot(SlotArea.Inventory, 20, 0);
            Assert.Eventually(() => a.Inventory[20].Id == ItemIds.Cordage && a.Cursor.IsEmpty, Pump, "Schnur im Rucksack");

            // Beil aus Beilkopf über dem Stock (ohne Schnur, wie in Vintage Story) mit Umschalt-Klick direkt ins Inventar.
            a.FillRecipe(4);
            Assert.Eventually(() => a.GridRecipe?.Output.Id == ItemIds.FlintAxe, Pump, "Zutaten des Beils");
            a.ClickSlot(SlotArea.Output, 0, 2);
            Assert.Eventually(() => Count(ItemIds.FlintAxe) == 1 && Count(head) == 0 && Count(ItemIds.Stick) == 0 && Count(ItemIds.Cordage) == 1, Pump, "Beil hergestellt, Zwirn bleibt");

            // Fehlt etwas, bleibt das Raster leer.
            a.FillRecipe(4);
            Thread.Sleep(200);
            Pump();
            Assert.True(a.Grid.All(g => g.IsEmpty), "ohne Beilkopf kein Beil");

            // Was im Raster liegt, kommt beim Schließen zurück.
            a.ClickSlot(SlotArea.Inventory, Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.FlaxFibers), 0);
            Assert.Eventually(() => a.Cursor.Id == ItemIds.FlaxFibers, Pump, "Faser am Mauszeiger");
            a.ClickSlot(SlotArea.Grid, 4, 0);
            Assert.Eventually(() => a.Grid[4].Id == ItemIds.FlaxFibers, Pump, "Faser im Raster");
            a.CloseInventory();
            Assert.Eventually(() => a.Grid[4].IsEmpty && Count(ItemIds.FlaxFibers) == 1, Pump, "Faser zurück im Inventar");

            // Mit der Spitzhacke abbauen nutzt sie ab (Erde passt nicht zur Spitzhacke, eine Schaufel schon).
            a.SendChat("/gib feuersteinschaufel");
            Assert.Eventually(() => Count(ItemIds.FlintShovel) == 1, Pump, "Schaufel");
            int shovel = Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.FlintShovel);
            if (shovel >= Inventory.HotbarSize)
            {
                a.ClickSlot(SlotArea.Inventory, shovel, 2); // in die Schnellleiste
                Assert.Eventually(() => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.FlintShovel) < Inventory.HotbarSize, Pump, "Schaufel in der Schnellleiste");
                shovel = Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.FlintShovel);
            }
            a.SelectSlot(shovel);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Offset(0, -1, 0).Chunk), Pump, "Chunk");
            a.RequestBreak(feet.Offset(0, -1, 0));
            Assert.Eventually(() => a.Inventory[shovel].Data == 1, Pump, "Schaufel einmal benutzt");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
