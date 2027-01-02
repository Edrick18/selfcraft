using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Heilkräuter: Schafgarbe und Lavendel pflücken, Kräuterumschlag binden und anlegen, Heilkräutertee im Kochtopf ziehen.</summary>
public static class HealingHerbsTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-herbs-" + Guid.NewGuid().ToString("N")[..8]);

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    /// <summary>
    /// Wartet, bis der Server alles verarbeitet hat, was dieser Spieler vorher geschickt hat (Anwenden, Klicken, Abbauen). Der Server liest die Nachrichten
    /// einer Verbindung der Reihe nach; die Antwort auf „/wer“ kommt also erst, wenn alle davor erledigt sind. So gilt ein „es ist nichts geschehen“ ohne
    /// auf Verdacht zu schlafen: unter Last liest der Server eine Nachricht mitunter erst nach Sekunden, und eine verspätete Anwendung träfe sonst den
    /// Zustand des nächsten Schritts (Leben schon gesetzt, Heilmittel im falschen Augenblick verbraucht).
    /// </summary>
    public static void CaughtUp(GameClient a)
    {
        bool answered = false;
        a.SendChat("/wer");
        Assert.Eventually(() => answered, () => a.Poll(e => { if (e is ClientEvent.Chat { Kind: ChatKind.Reply } chat && chat.Text.Contains("Spieler:")) answered = true; }),
            "der Server hat alles Vorherige verarbeitet");
    }

    // ---------------- Gegenstände ----------------

    [Test]
    public static void HerbsAndPoulticeAreRegisteredWithTheAgreedNumbers()
    {
        Assert.Equal(2241, (int)ItemIds.HerbYarrow, "Schafgarbe");
        Assert.Equal(2242, (int)ItemIds.HerbLavender, "Lavendel");
        Assert.Equal(2243, (int)ItemIds.Poultice, "Kräuterumschlag");
        Assert.Equal("Schafgarbe", ItemRegistry.Get(ItemIds.HerbYarrow).Name, "Name Schafgarbe");
        Assert.Equal("Lavendel", ItemRegistry.Get(ItemIds.HerbLavender).Name, "Name Lavendel");
        Assert.True(ItemRegistry.Get(ItemIds.HerbYarrow).Heal is null && ItemRegistry.Get(ItemIds.HerbLavender).Heal is null, "Kräuter sind nur Zutat");

        var poultice = ItemRegistry.Get(ItemIds.Poultice);
        Assert.Equal(16, poultice.MaxStack, "Umschläge stapeln wie in Vintage Story zu 16");
        Assert.True(poultice.Food is null && poultice.Heal is { Instant: 2, Over: 3, Seconds: 20, UseSeconds: 2.5f, Epoch: Epoch.Stone, Uses: 1, Leftover: 0 },
            "zwei gleich, drei über 20 s, 2,5 s anlegen, Steinzeit");
        Assert.True(Healing.OfEpoch(Epoch.Stone).Any(d => d.Id == ItemIds.Poultice), "unter den Heilmitteln der Steinzeit");

        // jeder Gegenstand hat ein eigenes Symbol aus dem Kachelbereich der Kräuter
        foreach (ushort id in new[] { ItemIds.HerbYarrow, ItemIds.HerbLavender, ItemIds.Poultice })
        {
            int tile = ItemRegistry.Get(id).Tile;
            Assert.True(tile >= BlockRegistry.TileHeal0 && tile < BlockRegistry.TileHeal0 + BlockRegistry.HealHerbTiles, $"{ItemRegistry.Get(id).Name}: Kachel im Bereich der Kräuter");
        }
    }

    [Test]
    public static void PoulticeIsBoundFromHerbsAndAReedInTheGrid()
    {
        Assert.True(Healing.Recipes().Any(r => r.Id is >= 1100 and <= 1119 && r.Output.Id == ItemIds.Poultice), "Rezept in 1100–1119");
        ItemStack[] Grid(params ushort[] ids) => Enumerable.Range(0, 9).Select(i => i < ids.Length ? S(ids[i]) : ItemStack.Empty).ToArray();

        var r = Recipes.Match(Grid(ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.ReedStalk, ItemIds.ReedStalk));
        Assert.True(r is { Id: 1100 } && r.Output.Id == ItemIds.Poultice && r.Output.Count == 2, "vier Schafgarben und zwei Schilfhalme ergeben zwei Umschläge");
        Assert.Equal(ItemIds.Poultice, Recipes.Match(Grid(ItemIds.ReedStalk, ItemIds.HerbLavender, ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.ReedStalk, ItemIds.HerbYarrow))?.Output.Id ?? 0,
            "mit Lavendel statt der vierten Schafgarbe geht es auch, in jeder Anordnung");
        Assert.True(Recipes.Match(Grid(ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.ReedStalk, ItemIds.ReedStalk)) is null, "drei Schafgarben reichen nicht");
        Assert.True(Recipes.Match(Grid(ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.HerbYarrow, ItemIds.DryGrass, ItemIds.DryGrass)) is null, "loses Gras hält keinen Umschlag");
        Assert.True(Recipes.Match(Grid(ItemIds.HerbLavender, ItemIds.HerbLavender, ItemIds.HerbLavender, ItemIds.HerbLavender, ItemIds.ReedStalk, ItemIds.ReedStalk)) is null, "Lavendel allein auch nicht");
        Recipes.CheckDistinct();
    }

    // ---------------- Sammeln ----------------

    [Test]
    public static void YarrowAndLavenderGiveOneOrTwoHerbsAndTheOtherFlowersNothing()
    {
        var knife = ItemRegistry.Tool(ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Knife }).Id);
        foreach (var (block, herb) in new[] { (HealingHerbs.YarrowBlock, ItemIds.HerbYarrow), (HealingHerbs.LavenderBlock, ItemIds.HerbLavender) })
        {
            Assert.Equal(herb, HealingHerbs.HerbOf(block), "Block gibt sein Kraut");
            foreach (var tool in new ToolInfo?[] { null, knife })
            {
                var rng = new Random(7);
                var counts = new int[4];
                for (int i = 0; i < 400; i++)
                {
                    var drops = BlockDrops.Roll(block, tool, rng);
                    Assert.True(drops.Count == 1 && drops[0].Id == herb && drops[0].Count is 1 or 2, $"{BlockRegistry.Get(block).Name}: ein Stapel zu einem oder zwei Kräutern");
                    counts[drops[0].Count]++;
                }
                Assert.True(counts[1] > 120 && counts[2] > 120, $"{BlockRegistry.Get(block).Name}: beide Mengen kommen vor ({counts[1]} × 1, {counts[2]} × 2)");
            }
        }
        // Mohn, Kornblume, Margerite und Hahnenfuß heilen nicht: Man pflückt sie als Blume (zum Färben)
        for (int k = 0; k < 4; k++)
            Assert.True(BlockDrops.Roll((ushort)(BlockIds.Flower0 + k), null, new Random(3)) is [{ Count: 1 } one] && one.Id == BlockIds.Flower0 + k, $"{BlockRegistry.Get((ushort)(BlockIds.Flower0 + k)).Name}: gibt sich selbst");
        Assert.True(!HealingHerbs.IsHerbBlock(BlockIds.Flower0) && HealingHerbs.IsHerbBlock(HealingHerbs.YarrowBlock) && HealingHerbs.IsHerbBlock(HealingHerbs.LavenderBlock), "nur die beiden");
        Assert.Equal(BlockIds.Flower0 + 4, (int)HealingHerbs.LavenderBlock, "Lavendel ist der fünfte Blumenblock");
        Assert.Equal(BlockIds.Flower0 + 5, (int)HealingHerbs.YarrowBlock, "Schafgarbe ist der sechste Blumenblock");
        Assert.Equal("Lavendel", BlockRegistry.Get(HealingHerbs.LavenderBlock).Name, "der Block heißt wie das Kraut");
        Assert.Equal("Schafgarbe", BlockRegistry.Get(HealingHerbs.YarrowBlock).Name, "der Block heißt wie das Kraut");
    }

    [Test]
    public static void PickedOnTheServerHerbsLandInTheInventory()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.Stats is not null, Pump, "Chunk und Werte");
            server.ClearInventoryForTest("Anna");
            Assert.Eventually(() => a.Inventory.Snapshot().All(s => s.IsEmpty), Pump, "Inventar leer");

            // Aufgesammelt wird, was höchstens 1,5 Blöcke (waagerecht) vom Spieler liegt, und der Wurf aus dem Block streut das Stück noch um gut einen
            // Zehntelblock. Eine Pflanze schräg daneben (1,41 Blöcke) lag deshalb bei etwa jedem zehnten Lauf außer Reichweite, und das Warten darauf war
            // vergebens. Darum stehen alle Pflanzen unmittelbar neben dem Spieler (1 Block), und das ist abgesichert, statt sich auf den Wurf zu verlassen.
            double Away(BlockPos p) => System.Math.Sqrt(System.Math.Pow(p.X + 0.5 - a.StartPosition.X, 2) + System.Math.Pow(p.Z + 0.5 - a.StartPosition.Z, 2));
            BlockPos Plant(int dx, int dz, ushort flower)
            {
                var p = feet.Offset(dx, 0, dz);
                Assert.True(Away(p) <= 1.2, $"die Pflanze steht {Away(p):0.00} Blöcke vom Spieler: so weit sammelt der Server sicher auf");
                server.SetBlocks((p.Offset(0, -1, 0), BlockIds.Stone), (p, flower));
                Assert.Eventually(() => a.World.GetBlock(p) == flower, Pump, "Pflanze steht");
                return p;
            }

            // eine Mohnblume: sie gibt sich selbst, kein Heilkraut
            var poppy = Plant(1, 0, BlockIds.Flower0);
            a.RequestBreak(poppy);
            Assert.Eventually(() => a.World.GetBlock(poppy) == BlockIds.Air, Pump, "Mohn gepflückt");
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.Flower0) == 1, Pump, "der Mohn liegt im Inventar");
            Assert.True(a.Inventory.Snapshot().Count(s => !s.IsEmpty) == 1, "sonst gibt der Mohn nichts");

            // Schafgarbe und Lavendel: mit der Hand abgebaut, ein bis zwei Kräuter
            var yarrow = Plant(0, 1, HealingHerbs.YarrowBlock);
            var lavender = Plant(-1, 0, HealingHerbs.LavenderBlock);
            a.RequestBreak(yarrow);
            a.RequestBreak(lavender);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.HerbYarrow) is 1 or 2 && a.Inventory.CountOf(ItemIds.HerbLavender) is 1 or 2, Pump, "Kräuter aufgesammelt");
            Assert.True(a.World.GetBlock(yarrow) == BlockIds.Air && a.World.GetBlock(lavender) == BlockIds.Air, "die Pflanzen sind weg");
            // sonst ändert das Pflücken nichts am Boden: der Stein darunter bleibt
            Assert.True(a.World.GetBlock(yarrow.Offset(0, -1, 0)) == BlockIds.Stone, "der Boden bleibt");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void BothHerbsGrowWildOnMeadowsOftenEnoughToLiveOff()
    {
        // Messung an der unveränderten Welterzeugung: Blumenfelder auf Wiesen; Schafgarbe und Lavendel haben 18 und 28 % der Blumen.
        // Auf 100 × 100 Blöcken Land stehen im Mittel gut 70 Schafgarben und 120 Lavendel (je Pflanze 1,5 Kräuter): das reicht für
        // drei Dutzend Umschläge je Hektar, ein Mangel ist es nicht. Darum bleibt die Streuung, wie sie ist.
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 12 };
        const int area = 100, n = 12;
        int c0 = WorldConstants.WorldCenter - n * area / 2;
        int land = 0, yarrow = 0, lavender = 0, areas = 0, withYarrow = 0, withLavender = 0;
        for (int ax = 0; ax < n; ax++)
        for (int az = 0; az < n; az++)
        {
            int cols = 0, y = 0, l = 0;
            for (int dx = 0; dx < area; dx += 2)
            for (int dz = 0; dz < area; dz += 2)
            {
                int x = c0 + ax * area + dx, z = c0 + az * area + dz, h = gen.SurfaceHeight(x, z);
                if (h < WorldConstants.SeaLevel + 3) continue;
                cols++;
                ushort id = gen.Undergrowth(x, z, h, gen.Forest01(x, z) - 0.5);
                if (id == HealingHerbs.YarrowBlock) y++;
                else if (id == HealingHerbs.LavenderBlock) l++;
            }
            land += cols; yarrow += y; lavender += l;
            if (cols < 1250) continue; // überwiegend Wasser
            areas++;
            if (y >= 5) withYarrow++;
            if (l >= 5) withLavender++;
        }
        double ys = 100.0 * yarrow / land, ls = 100.0 * lavender / land;
        Console.WriteLine($"    Wildwuchs: Schafgarbe {ys:0.00} %, Lavendel {ls:0.00} % der Landsäulen; in {withYarrow} von {areas} Gebieten (100 × 100) Schafgarben, in {withLavender} Lavendel");
        Assert.True(areas >= 40, $"genug Gebiete ({areas})");
        Assert.True(ys > 0.3 && ls > 0.5, $"Schafgarbe {ys:0.00} %, Lavendel {ls:0.00} % der Landsäulen");
        Assert.True(withYarrow * 100 / areas >= 40 && withLavender * 100 / areas >= 55, $"in vielen Gebieten wachsen beide ({withYarrow} und {withLavender} von {areas})");
    }

    [Test]
    public static void HerbSourcesNameWhereToFindThem()
    {
        foreach (ushort id in new[] { ItemIds.HerbYarrow, ItemIds.HerbLavender })
        {
            string? source = HealingHerbs.Source(id);
            Assert.True(!string.IsNullOrWhiteSpace(source) && source!.Contains("wild") && source.Contains("Wiesen"), $"{ItemRegistry.Get(id).Name}: Fundort nennt Wildwuchs und Wiesen");
            Assert.Equal(source!, ItemCatalog.Source(id), $"{ItemRegistry.Get(id).Name}: das Nachschlagewerk zeigt ihn");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{ItemRegistry.Get(id).Name}: steht im Nachschlagewerk");
        }
        Assert.True(HealingHerbs.Source(ItemIds.Poultice) is null && ItemCatalog.RecipesFor(ItemIds.Poultice).Any(), "der Umschlag wird gebunden, nicht gefunden");
        Assert.True(ItemCatalog.RecipesUsing(ItemIds.HerbYarrow).Any(r => r.Output.Id == ItemIds.Poultice), "die Schafgarbe steht im Rezept des Umschlags");
    }

    // ---------------- Anwenden ----------------

    [Test]
    public static void PoulticeHealsOnlyWhenHurtAndIsUsedUp()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            Assert.Eventually(() => a.World.HasChunk(a.StartPosition.ToBlockPos().Chunk) && a.Stats is not null, Pump, "Chunk und Werte");
            server.ClearInventoryForTest("Anna");
            server.SetSlotForTest("Anna", 0, S(ItemIds.Poultice, 3));
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory.SelectedStack.Count == 3, Pump, "Umschläge da");
            a.Eat();
            CaughtUp(a); // erst wenn der Server die Anwendung gelesen hat, gilt „bleibt liegen“; sonst träfe sie nach dem Setzen des Lebens (verletzt) den Umschlag
            Assert.Equal(3, a.Inventory.SelectedStack.Count, "bei vollem Leben bleibt er liegen");
            server.SetHealthForTest("Anna", 4);
            Assert.Eventually(() => a.Stats is { Health: < 4.6f }, Pump, "verletzt");
            a.Eat();
            Assert.Eventually(() => a.Inventory.SelectedStack.Count == 2 && a.Stats is { Health: > 5.9f and < 6.6f, Regen: > 2.4f }, Pump, "zwei sofort, drei warten");
            Assert.Eventually(() => a.Stats is { Health: > 7.4f }, Pump, "nach einer Weile hat die Wirkung nachgelegt", timeoutMs: 30000);
        }
        finally { Cleanup(dir); }
    }

    // ---------------- Symbole ----------------

    private static byte[] Tile(int k) => TextureAtlas.BuildTileRgba(BlockRegistry.TileHeal0 + k);

    /// <summary>Der Platzhalter einer nicht gemalten Kachel: ein Quadrat von 6 bis 25 in nur zwei Farben.</summary>
    private static bool IsPlaceholder(byte[] rgba)
    {
        int n = TextureAtlas.TileSize, opaque = 0, x0 = n, x1 = -1, y0 = n, y1 = -1;
        var colors = new HashSet<int>();
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int i = (y * n + x) * 4;
            if (rgba[i + 3] == 0) continue;
            opaque++;
            x0 = System.Math.Min(x0, x); x1 = System.Math.Max(x1, x); y0 = System.Math.Min(y0, y); y1 = System.Math.Max(y1, y);
            colors.Add(rgba[i] << 16 | rgba[i + 1] << 8 | rgba[i + 2]);
        }
        return opaque == 20 * 20 && x0 == 6 && x1 == 25 && y0 == 6 && y1 == 25 && colors.Count <= 2;
    }

    private static int Opaque(byte[] rgba) => Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] != 0);

    private static int Colors(byte[] rgba) => Enumerable.Range(0, rgba.Length / 4).Where(i => rgba[i * 4 + 3] != 0).Select(i => rgba[i * 4] << 16 | rgba[i * 4 + 1] << 8 | rgba[i * 4 + 2]).Distinct().Count();

    private static int Painted => 6;

    [Test]
    public static void HerbSymbolsArePaintedAllDifferentAndNotPlaceholders()
    {
        var seen = new List<byte[]>();
        for (int k = 0; k < Painted; k++)
        {
            var fine = Tile(k);
            Assert.True(!IsPlaceholder(fine), $"Kachel {k}: kein Platzhalter");
            Assert.True(Opaque(fine) is > 250 and <= TextureAtlas.TileSize * TextureAtlas.TileSize, $"Kachel {k}: füllt einen Teil des Bildes ({Opaque(fine)} Bildpunkte)");
            Assert.True(Colors(fine) >= 14, $"Kachel {k}: gemalt mit vielen Farben ({Colors(fine)})");
            Assert.True(!seen.Any(s => s.AsSpan().SequenceEqual(fine)), $"Kachel {k}: anders als die anderen");
            seen.Add(fine);
            var coarse = TextureAtlas.BuildGridRgba(BlockRegistry.TileHeal0 + k);
            Assert.True(Opaque(coarse) > 60 && Colors(coarse) >= 6, $"Kachel {k}: auch im 16er-Raster gemalt");
        }
    }

    [Test]
    public static void HerbSymbolsLookLikeTheirMaterial()
    {
        // Schafgarbe: viel Weiß (Doldenblüten) und Grün (Stiel, Blätter); Lavendel: viel Violett; Umschlag: Grün (Blatt) und helles Bast
        (int White, int Green, int Violet, int Straw) Count(byte[] rgba)
        {
            int white = 0, green = 0, violet = 0, straw = 0;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                if (rgba[i + 3] == 0) continue;
                int r = rgba[i], g = rgba[i + 1], b = rgba[i + 2];
                if (r > 215 && g > 215 && b > 190) white++;
                else if (g > r + 18 && g > b + 25) green++;
                else if (b > g + 40 && r > g + 15) violet++;
                else if (r > 190 && g > 150 && b < 150 && r > b + 60) straw++;
            }
            return (white, green, violet, straw);
        }
        var yarrow = Count(Tile(0));
        var lavender = Count(Tile(1));
        var poultice = Count(Tile(2));
        var cup = Tile(3);
        var pot = Tile(4);
        var top = Tile(5);
        Assert.True(yarrow.White >= 60 && yarrow.Green >= 100, $"Schafgarbe: Weiß {yarrow.White}, Grün {yarrow.Green}");
        Assert.True(lavender.Violet >= 150 && lavender.White < 10, $"Lavendel: Violett {lavender.Violet}");
        Assert.True(poultice.Green >= 160 && poultice.Straw >= 20 && poultice.Violet < 5, $"Umschlag: Grün {poultice.Green}, Bast {poultice.Straw}");

        // Becher und Topf aus gebranntem Ton (rötlich-braun, wie die übrige Töpferware) mit grünlich-brauner Brühe; die Oberfläche ist ganz Brühe
        (int Clay, int Brew, int Steam) Pots(byte[] rgba)
        {
            int clay = 0, brew = 0, steam = 0;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                if (rgba[i + 3] == 0) continue;
                int r = rgba[i], g = rgba[i + 1], b = rgba[i + 2];
                if (r > 150 && r > g + 45 && g > b + 15 && r < 230) clay++;
                else if (r > 90 && g > 80 && r - b > 50 && System.Math.Abs(r - g) < 30 && g > b + 35) brew++;
                else if (r > 200 && g > 200 && b > 200) steam++;
            }
            return (clay, brew, steam);
        }
        var (cupClay, cupBrew, cupSteam) = Pots(cup);
        var (potClay, potBrew, potSteam) = Pots(pot);
        var (_, topBrew, _) = Pots(top);
        Assert.True(cupClay >= 150 && cupBrew >= 25 && cupSteam >= 5, $"Becher: Ton {cupClay}, Brühe {cupBrew}, Dampf {cupSteam}");
        Assert.True(potClay >= 200 && potBrew >= 25 && potSteam >= 5, $"Topf: Ton {potClay}, Brühe {potBrew}, Dampf {potSteam}");
        Assert.True(topBrew >= 900, $"Teeoberfläche: Brühe {topBrew} von 1024");
    }

    // ---------------- Heilkräutertee ----------------

    [Test]
    public static void TeaIsAHealingDrinkThatWarmsAndGivesBackTheCup()
    {
        Assert.Equal(2245, (int)ItemIds.HerbTea, "Heilkräutertee");
        var tea = ItemRegistry.Get(ItemIds.HerbTea);
        Assert.Equal("Heilkräutertee", tea.Name, "Name");
        Assert.True(tea.Food is null && tea.Heal is { Instant: 0, Over: 5, Seconds: 30, UseSeconds: 1.5f, Warmth: 1.5f, Alcohol: 0, Uses: 1, Epoch: Epoch.Copper }
                    && tea.Heal.Leftover == ItemIds.Cup, "0 gleich, 5 über 30 s, wärmt um 1,5 °C, 1,5 s, Kupferzeit, der Becher bleibt");
        Assert.Equal(8, tea.MaxStack, "acht Becher je Feld");
        Assert.True(Healing.Describe(tea.Heal!).Contains("wärmt") && Healing.OfEpoch(Epoch.Copper).Any(d => d.Id == ItemIds.HerbTea), "Anzeige nennt die Wärme, steht bei der Kupferzeit");
        Assert.True(Farming.IsPerishable(ItemIds.HerbTea) && Farming.IsPerishable(ItemIds.HerbTeaPot), "der Tee verdirbt (Näheres: HealingSpoilTests)");

        var pot = ItemRegistry.Get(ItemIds.HerbTeaPot);
        Assert.True(pot.Id == 2286 && pot.Name == "Kochtopf mit Heilkräutertee" && pot.Heal is null && pot.Food is null && pot.MaxStack == 1, "der Topf mit Tee");
        Assert.True(pot.Tile == BlockRegistry.TileHeal0 + 4 && tea.Tile == BlockRegistry.TileHeal0 + 3, "eigene Symbole");

        // Wege im Nachschlagewerk: im Topf kochen, mit dem Becher schöpfen, und jedes Stück erklärt sich
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.HerbTeaPot).Any(p => p.Station == ContainerKind.Campfire && p.Input == ItemIds.CookingPot && p.Verb == "kochen"), "Topf kochen");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.HerbTea).Any(p => p.Input == ItemIds.HerbTeaPot && p.Needs == ItemIds.Cup && p.Verb == "schöpfen"), "mit dem Becher schöpfen");
        foreach (ushort id in new[] { ItemIds.HerbTea, ItemIds.HerbTeaPot })
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id) && ItemCatalog.Source(id).Length > 0 && ItemCatalog.Source(id).Contains("Kochtopf"), $"{ItemRegistry.Get(id).Name}: Fundort nennt den Kochtopf");
        Assert.True(ItemCatalog.OtherUses(ItemIds.HerbYarrow).Contains("Heilkräutertee") && ItemCatalog.OtherUses(ItemIds.HerbLavender).Contains("Kräuterumschlag"), "Kräuter nennen ihre Verwendung");
        // die bisherigen Eintöpfe behalten ihre eigenen Wege (je Gericht ein Topf und eine Schüssel)
        Assert.Equal(7, ItemCatalog.Processes().Count(p => p.Input == ItemIds.CookingPot && p.Station == ContainerKind.Campfire && p.Output != ItemIds.HerbTeaPot), "sieben Mahlzeiten, seit dem Zucker auch Kompott");
    }

    [Test]
    public static void TeaNeedsTwoHerbsAndALiterOfWaterPerCup()
    {
        var water = Barrels.Bucket(ItemIds.WaterLiquid, 10);
        Assert.True(Cooking.IsIngredient(ItemIds.HerbYarrow) && Cooking.IsIngredient(ItemIds.HerbLavender) && Cooking.IsIngredient(ItemIds.BucketWater), "darf in den Topf");
        Assert.True(ContainerRules.Accepts(ContainerKind.Campfire, Casting.ContentFirst, ItemIds.HerbYarrow)
                    && ContainerRules.Accepts(ContainerKind.Campfire, Casting.ContentFirst + 3, ItemIds.BucketWater), "die Felder unter dem Topf nehmen es an");
        Assert.Equal(1, ContainerRules.SlotLimit(ContainerKind.Campfire, ItemIds.BucketWater, Casting.ContentFirst), "der Eimer stapelt sich nie");
        Assert.Equal(Cooking.MaxServings, ContainerRules.SlotLimit(ContainerKind.Campfire, ItemIds.HerbYarrow, Casting.ContentFirst), "Kräuter bis zur Portionenzahl je Feld");

        var one = Cooking.Evaluate([S(ItemIds.HerbYarrow, 2), water]);
        Assert.True(one.Meal == MealKind.HerbTea && one.Servings == 1 && one.Problem.Length == 0, $"zwei Kräuter und Wasser: ein Becher ({one.Problem})");
        Assert.True(System.Math.Abs(one.Seconds - (Cooking.TeaSeconds + Cooking.TeaSecondsPerCup)) < 1e-9, "Kochzeit 20 s plus 4 s je Becher");
        var mixed = Cooking.Evaluate([S(ItemIds.HerbYarrow, 3), ItemStack.Empty, S(ItemIds.HerbLavender, 3), water]);
        Assert.True(mixed.Meal == MealKind.HerbTea && mixed.Servings == 3, $"Schafgarbe und Lavendel gemischt: drei Becher ({mixed.Problem})");
        Assert.Equal(6, Cooking.Evaluate([S(ItemIds.HerbYarrow, 6), S(ItemIds.HerbLavender, 6), water]).Servings, "zwölf Kräuter: sechs Becher");
        Assert.True(Cooking.Evaluate([S(ItemIds.HerbYarrow, 6), S(ItemIds.HerbLavender, 6), water], 7).Servings == 6 && Cooking.Evaluate([S(ItemIds.HerbYarrow, 7), S(ItemIds.HerbLavender, 7), water], 7).Servings == 7,
            "ein besserer Herd kocht sieben");

        string Problem(params ItemStack[] slots) => Cooking.Evaluate(slots).Problem;
        Assert.True(Problem(S(ItemIds.HerbYarrow, 7), S(ItemIds.HerbLavender, 7), water).Contains("Höchstens 6"), "nicht mehr als sechs Becher");
        Assert.True(Problem(S(ItemIds.HerbYarrow, 3), water).Contains("Je Becher 2"), "je Becher zwei Kräuter, drei sind einer zu viel");
        Assert.True(Problem(S(ItemIds.HerbYarrow, 2)).Contains("Wasser"), "ohne Wasser kein Tee");
        Assert.True(Problem(water).Contains("Heilkräuter"), "ohne Kräuter kein Tee");
        Assert.True(Problem(S(ItemIds.HerbYarrow, 2), water, Barrels.Bucket(ItemIds.WaterLiquid, 4)).Contains("Nur ein Eimer"), "nur ein Eimer");
        Assert.True(Problem(S(ItemIds.HerbYarrow, 6), Barrels.Bucket(ItemIds.WaterLiquid, 2)).Contains("braucht der Eimer 3 l"), "für drei Becher braucht der Eimer drei Liter");
        Assert.True(Problem(S(ItemIds.HerbYarrow, 2), water, S(ItemIds.RawMeat, 2)).Contains("nur zusammen in den Tee"), "nicht mit Fleisch");
        Assert.True(Problem(S(ItemIds.HerbYarrow, 2), S(ItemIds.Carrot, 2), water).Contains("nur zusammen in den Tee"), "nicht mit Gemüse");
        Assert.True(Cooking.Evaluate([S(ItemIds.Carrot, 2), S(ItemIds.Onion, 2), water]).Meal == MealKind.Soup, "Gemüse und Wasser: Suppe");
        // Eintöpfe bleiben, was sie waren
        Assert.True(Cooking.Evaluate([S(ItemIds.RawMeat, 2), S(ItemIds.RawPoultry, 2)]).Meal == MealKind.MeatStew, "Fleischeintopf wie zuvor");
        Assert.Equal(2, Cooking.RecipeServings([S(ItemIds.HerbYarrow, 2), S(ItemIds.HerbLavender, 2), new ItemStack(ItemIds.BucketWater, 1)]), "gemerkter Tee: zwei Becher");
        Assert.Equal(3, Cooking.RecipeServings([S(ItemIds.RawMeat, 3), S(ItemIds.Carrot, 3), new ItemStack(ItemIds.BucketHoney, 1)]), "gemerkter Eintopf: drei Portionen");
    }

    /// <summary>Süßholz vom Acker ist das dritte Kraut für den Tee, allein und beliebig gemischt; alle anderen Heilmittel bleiben bei Schafgarbe und Lavendel.</summary>
    [Test]
    public static void LicoriceIsATeaHerbAndNothingElse()
    {
        var water = Barrels.Bucket(ItemIds.WaterLiquid, 10);
        Assert.True(HealingHerbs.IsHerb(ItemIds.Licorice) && Cooking.IsIngredient(ItemIds.Licorice)
                    && ContainerRules.Accepts(ContainerKind.Campfire, Casting.ContentFirst, ItemIds.Licorice)
                    && ContainerRules.Accepts(ContainerKind.Stove, Stoves.ContentFirst(0), ItemIds.Licorice), "darf in den Topf, auf dem Feuer wie auf dem Herd");
        Assert.Equal(Cooking.MaxServings, ContainerRules.SlotLimit(ContainerKind.Campfire, ItemIds.Licorice, Casting.ContentFirst), "bis zur Portionenzahl je Feld");
        Cooking.PotResult Tea(params ItemStack[] slots) => Cooking.Evaluate(slots);
        var alone = Tea(S(ItemIds.Licorice, 4), water);
        Assert.True(alone.Meal == MealKind.HerbTea && alone.Servings == 2 && alone == Tea(S(ItemIds.HerbYarrow, 4), water), $"vier Süßholz: zwei Becher wie aus Schafgarbe ({alone})");
        var mixed = Tea(S(ItemIds.HerbYarrow, 1), S(ItemIds.HerbLavender, 2), S(ItemIds.Licorice, 3), water);
        Assert.True(mixed.Meal == MealKind.HerbTea && mixed.Servings == 3, $"alle drei gemischt: drei Becher ({mixed.Problem})");
        Assert.True(Tea(S(ItemIds.Licorice, 3), water).Problem.Contains("Je Becher 2") && Tea(S(ItemIds.Licorice, 2)).Problem.Contains("Wasser"), "dieselben Regeln");
        Assert.True(Tea(S(ItemIds.Licorice, 2), S(ItemIds.RawMeat, 2), S(ItemIds.RawMeat, 2)).Meal is null, "kein Gewürz für den Eintopf");
        Assert.Equal(2, Cooking.RecipeServings([S(ItemIds.HerbYarrow, 1), S(ItemIds.Licorice, 3), new ItemStack(ItemIds.BucketWater, 1)]), "gemerkter Tee: zwei Becher");

        // Umschlag, Salbe, Tinktur, Trank: unverändert ohne Süßholz
        Assert.True(!Recipes.All.Any(r => r.Inputs.Contains(ItemIds.Licorice)), "kein Rezept im Raster");
        Assert.True(!Barrels.IsIngredient(ItemIds.Licorice), "nicht ins Fass");
        Assert.True(ItemRegistry.Get(ItemIds.Licorice).Heal is null && ItemRegistry.Get(ItemIds.Licorice).Food is null, "allein heilt und sättigt es nicht");

        // Texte: am Gegenstand, beim Tee, im Acker und bei den Heilmitteln
        string about = ItemCatalog.Source(ItemIds.Licorice) + "\n" + ItemCatalog.OtherUses(ItemIds.Licorice);
        Assert.True(about.Contains("Heilkräutertee") && about.Contains("je Becher") && !about.Contains("ohne Verwendung"), about);
        Assert.True(ItemCatalog.OtherUses(ItemIds.HerbYarrow).Contains("Kräuterumschlag") && !HealingHerbs.Use(ItemIds.Licorice)!.Contains("Schilfhalm"), "der Umschlag steht nur bei den anderen");
        Assert.True(HealingHerbs.Source(ItemIds.HerbTea)!.Contains("Süßholz") && HealingHerbs.Processes().First().Note.Contains("Süßholz"), "beim Tee stehen alle drei");
        string Text(string guide) => string.Join("\n", Lexicon.Find(guide)!.Parts.Where(p => p.Kind is PartKind.Text or PartKind.List).SelectMany(p => p.Lines));
        Assert.True(Text("guide:ackerbau").Contains("Süßholz isst man nicht") && Text("guide:heilen").Contains("Heilkräuter sind: Lavendel, Schafgarbe, Süßholz."), "im Nachschlagewerk bei Acker und Heilen");
    }

    [Test]
    public static void TeaPotKeepsServingsAndGivesOneCupEach()
    {
        var pot = Cooking.PackPot(MealKind.HerbTea, 3, 123456);
        Assert.True(pot.Id == ItemIds.HerbTeaPot && Cooking.IsPotMeal(pot.Id) && Cooking.IsMeal(pot.Id) && !Cooking.IsBowlMeal(ItemIds.HerbTea), "ein Topf mit Mahlzeit");
        Assert.True(Cooking.Servings(pot) == 3 && pot.Data == (123456 & ~7 | 3), "drei Portionen und der Verfallszeitpunkt wie beim Eintopf");
        Assert.True(Cooking.MealOf(pot.Id) == MealKind.HerbTea && Cooking.DishName(pot) == "Heilkräutertee", "Name");
        Assert.True(Cooking.ServingVessel(pot.Id) == ItemIds.Cup && Cooking.ServingVessel(Cooking.PotMeal(MealKind.MeatStew)) == ItemIds.Bowl, "Tee in den Becher, Eintopf in die Schüssel");
        Assert.True(ItemRegistry.Describe(pot).Contains("3 Portionen") && ItemRegistry.Describe(pot).Contains("Tonbecher"), "Beschreibung");
        Assert.True(Cooking.NourishmentOf(pot).Satiety == 0, "Tee nährt nicht");

        var (left, cup) = Cooking.Serve(pot);
        Assert.True(cup == new ItemStack(ItemIds.HerbTea, 1, 123456 & ~7) && Cooking.Servings(left) == 2 && left.Id == ItemIds.HerbTeaPot, "ein Becher mit der Frist des Topfes, zwei Portionen bleiben");
        (left, cup) = Cooking.Serve(Cooking.Serve(left).Pot);
        Assert.True(cup.Id == ItemIds.HerbTea && left.Id == ItemIds.CookingPot, "der letzte Becher leert den Topf: ein Kochtopf bleibt");
        Assert.True(Farming.IsPerishable(pot.Id) && Cooking.ShelfLifeDays(MealKind.HerbTea) == 3, "drei Tage Frist");
        Assert.Equal(ItemIds.HerbTea, Cooking.BowlMeal(MealKind.HerbTea), "die Portion ist ein Becher Tee");
        Assert.Equal(ItemIds.HerbTeaPot, Cooking.PotMeal(MealKind.HerbTea), "der Topf");
    }

    private static void Wait(GameClient a, Func<bool> condition, string what, int ms = 15000) => Assert.Eventually(condition, () => a.Poll(_ => { }), what, ms);

    [Test]
    public static void TeaBrewsOnTheFireIsServedInCupsAndDrunkWarmsAndHeals()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Wait(a, () => a.World.HasChunk(feet.Chunk) && a.Stats is not null, "Chunk und Werte");
            server.ClearInventoryForTest("Anna");

            // Feuerstelle mit Topf, zwei Schafgarben, zwei Lavendel und einem vollen Wassereimer
            var fire = feet.Offset(2, 0, 0);
            server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.Campfire));
            Wait(a, () => a.World.GetBlock(fire) == BlockIds.Campfire, "Feuerstelle steht");
            server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Firewood, 4));
            server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.CookingPot));
            server.PutInContainerForTest(fire, Casting.ContentFirst, S(ItemIds.HerbYarrow, 2));
            server.PutInContainerForTest(fire, Casting.ContentFirst + 1, S(ItemIds.HerbLavender, 2));
            server.PutInContainerForTest(fire, Casting.ContentFirst + 2, Barrels.Bucket(ItemIds.WaterLiquid, 10));
            server.LightForTest(fire);
            Wait(a, () => a.World.GetBlock(fire) == BlockIds.CampfireLit, "Feuer brennt");
            server.SetFireTemperatureForTest(fire, 300);
            server.SetProgressForTest(fire, 0.999);
            Wait(a, () => server.ContainerSlotsForTest(fire)[ContainerRules.OutputSlot] is { } pot && pot.Id == ItemIds.HerbTeaPot && Cooking.Servings(pot) == 2, "zwei Becher Tee gezogen", 30000);
            var slots = server.ContainerSlotsForTest(fire);
            Assert.True(slots[ContainerRules.InputSlot].IsEmpty, "der Kochtopf ist zum Tee geworden");
            Assert.True(slots[Casting.ContentFirst].IsEmpty && slots[Casting.ContentFirst + 1].IsEmpty, "die Kräuter sind verbraucht");
            Assert.True(slots[Casting.ContentFirst + 2] is { Id: ItemIds.BucketWater } bucket && Barrels.LitersIn(bucket) == 8, "der Eimer gab zwei Liter ab und bleibt mit acht");

            // mit dem leeren Tonbecher schöpfen: einer nach dem anderen, ein Becher je Portion
            server.SetSlotForTest("Anna", 0, S(ItemIds.Cup, 3));
            a.SelectSlot(0);
            Wait(a, () => a.Inventory.SelectedStack.Id == ItemIds.Cup && a.Inventory.SelectedStack.Count == 3, "drei Becher in der Hand");
            a.UseBlock(fire);
            Wait(a, () => a.Inventory.CountOf(ItemIds.HerbTea) == 1 && a.Inventory.CountOf(ItemIds.Cup) == 2, "ein Becher Tee");
            Assert.Equal(1, Cooking.Servings(server.ContainerSlotsForTest(fire)[ContainerRules.OutputSlot]), "eine Portion bleibt");
            a.UseBlock(fire);
            Wait(a, () => a.Inventory.CountOf(ItemIds.HerbTea) == 2 && a.Inventory.CountOf(ItemIds.Cup) == 1, "zweiter Becher Tee");
            Assert.Equal(ItemIds.CookingPot, server.ContainerSlotsForTest(fire)[ContainerRules.OutputSlot].Id, "leer: wieder ein Kochtopf");
            a.UseBlock(fire);
            CaughtUp(a);
            Assert.True(a.Inventory.CountOf(ItemIds.HerbTea) == 2 && a.Inventory.CountOf(ItemIds.Cup) == 1, "aus dem leeren Topf kommt nichts mehr");
            a.CloseInventory();
            CaughtUp(a); // jede Inventarmeldung des Servers setzt die Auswahl zurück: erst abwarten, dann wählen

            // trinken: heilt nicht gleich, wärmt, gibt den Becher zurück
            server.SetHealthForTest("Anna", 4);
            server.SetBodyTemperatureForTest("Anna", 34f);
            Wait(a, () => a.Stats is { Health: < 4.6f }, "verletzt");
            int teaSlot = Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.HerbTea);
            a.SelectSlot(teaSlot);
            Wait(a, () => a.Inventory.SelectedStack.Id == ItemIds.HerbTea, "Tee in der Hand");
            a.Eat();
            Wait(a, () => a.Inventory.CountOf(ItemIds.HerbTea) == 1 && a.Inventory.CountOf(ItemIds.Cup) == 2 && a.Stats is { Regen: > 4.5f }, "ein Tee getrunken, der Becher bleibt, fünf warten");
            Assert.True(a.Stats is { Health: < 4.8f }, "gleich heilt der Tee nichts");
            Assert.True(server.BodyForTest("Anna") is { Body: > 35.4f and < 35.6f }, $"wärmt um 1,5 °C (hat {server.BodyForTest("Anna")?.Body})");
            Wait(a, () => a.Stats is { Health: > 5.2f }, "nach einer Weile heilt er", 30000);
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void TeaBrewsOnAStoveAndIsServedWithACupOnlyWhenAMealPotDoesNotWantTheBowl()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Wait(a, () => a.World.HasChunk(feet.Chunk) && a.Stats is not null, "Chunk und Werte");
            server.ClearInventoryForTest("Anna");

            var kind = Stoves.Kinds.First(k => !k.Steam && k.Pots == 2);
            var stove = feet.Offset(2, 0, 0);
            var block = Stoves.Make(kind, false, 0);
            server.SetBlocks((stove.Offset(0, -1, 0), BlockIds.Stone), (stove, block));
            Wait(a, () => a.World.GetBlock(stove) == block, "Herd steht");
            // Topf A kocht Tee, Topf B steht mit fertigem Eintopf da
            server.PutInContainerForTest(stove, Stoves.PotInputA, S(ItemIds.CookingPot));
            server.PutInContainerForTest(stove, Stoves.ContentFirstA, S(ItemIds.HerbYarrow, 4));
            server.PutInContainerForTest(stove, Stoves.ContentFirstA + 1, Barrels.Bucket(ItemIds.WaterLiquid, 10));
            server.PutInContainerForTest(stove, Stoves.PotOutputB, Cooking.PackPot(MealKind.MeatStew, 2, 10_000_000));
            server.SetFurnaceTemperatureForTest(stove, 500);
            server.SetProgressForTest(stove, 0.999);
            Wait(a, () => server.ContainerSlotsForTest(stove)[Stoves.PotOutputA] is { } pot && pot.Id == ItemIds.HerbTeaPot && Cooking.Servings(pot) == 2, "Topf A: zwei Becher Tee", 30000);

            // der Becher schöpft den Tee (Topf A), nicht den Eintopf in Topf B; die Schüssel den Eintopf, nicht den Tee
            server.SetSlotForTest("Anna", 0, S(ItemIds.Cup, 1));
            server.SetSlotForTest("Anna", 1, S(ItemIds.Bowl, 1));
            a.SelectSlot(0);
            Wait(a, () => a.Inventory.SelectedStack.Id == ItemIds.Cup && a.Inventory[1].Id == ItemIds.Bowl, "Becher und Schüssel da");
            a.UseBlock(stove);
            Wait(a, () => a.Inventory.CountOf(ItemIds.HerbTea) == 1 && a.Inventory.CountOf(ItemIds.Cup) == 0, "ein Becher Tee vom Herd");
            Assert.True(Cooking.Servings(server.ContainerSlotsForTest(stove)[Stoves.PotOutputA]) == 1 && Cooking.Servings(server.ContainerSlotsForTest(stove)[Stoves.PotOutputB]) == 2, "Tee in A, Eintopf in B unberührt");
            CaughtUp(a); // alle Meldungen des Servers zum Becher sind da, keine setzt die Auswahl später zurück
            a.SelectSlot(1);
            Wait(a, () => a.Inventory.SelectedStack.Id == ItemIds.Bowl, "Schüssel in der Hand");
            a.UseBlock(stove);
            Wait(a, () => a.Inventory.CountOf(Cooking.BowlMeal(MealKind.MeatStew)) == 1 && a.Inventory.CountOf(ItemIds.Bowl) == 0, "eine Portion Eintopf in die Schüssel");
            Assert.True(Cooking.Servings(server.ContainerSlotsForTest(stove)[Stoves.PotOutputA]) == 1 && Cooking.Servings(server.ContainerSlotsForTest(stove)[Stoves.PotOutputB]) == 1, "jeder Topf gab seine Portion");
        }
        finally { Cleanup(dir); }
    }
}
