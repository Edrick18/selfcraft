using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Heilmittel, Teil Verbände: Leinenverband, Wundsalbe, Honigverband, Gewachster Verband, Verbandskasten, Steriler Verband.</summary>
public static class HealingBandagesTests
{
    /// <summary>Die Reihe, die mit jeder Zeit besser wird (die Wundsalbe wirkt anders: langsam und lang).</summary>
    private static readonly ushort[] Chain = [ItemIds.LinenBandage, ItemIds.HoneyBandage, ItemIds.WaxedBandage, ItemIds.FirstAidKit, ItemIds.SterileBandage];

    private static readonly ushort[] All = [ItemIds.LinenBandage, ItemIds.WoundSalve, ItemIds.HoneyBandage, ItemIds.WaxedBandage, ItemIds.FirstAidKit, ItemIds.SterileBandage];

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    [Test]
    public static void BandagesHaveTheDesignedEffects()
    {
        // Gegenstand, Zeit, sofort, über Zeit, Sekunden, Anwendung, Rest, Anwendungen, Stapel
        (ushort Id, string Name, Epoch Epoch, float Instant, float Over, float Seconds, float Use, ushort Left, int Uses, int Stack)[] table =
        [
            (ItemIds.LinenBandage, "Leinenverband", Epoch.Copper, 3, 3.5f, 16, 2.3f, 0, 1, 16),
            (ItemIds.WoundSalve, "Wundsalbe", Epoch.Bronze, 2, 6, 30, 3.0f, ItemIds.Bowl, 1, 8),
            (ItemIds.HoneyBandage, "Honigverband", Epoch.Bronze, 3.5f, 4, 15, 2.1f, 0, 1, 16),
            (ItemIds.WaxedBandage, "Gewachster Verband", Epoch.Iron, 4, 5.5f, 14, 1.9f, 0, 1, 16),
            (ItemIds.FirstAidKit, "Verbandskasten", Epoch.Mechanics, 4.5f, 6.5f, 14, 1.8f, 0, 8, 1),
            (ItemIds.SterileBandage, "Steriler Verband", Epoch.Industry, 5, 7.5f, 14, 1.7f, 0, 1, 8),
        ];
        foreach (var t in table)
        {
            var def = ItemRegistry.Get(t.Id);
            var h = def.Heal ?? throw new Exception($"{t.Name}: kein Heilmittel");
            Assert.Equal(t.Name, def.Name, "Name");
            Assert.Equal(t.Epoch, h.Epoch, $"{t.Name}: Zeit");
            Assert.True(h.Instant == t.Instant && h.Over == t.Over && h.Seconds == t.Seconds, $"{t.Name}: Wirkung {h.Instant} + {h.Over} in {h.Seconds}");
            Assert.Equal(t.Use, h.UseSeconds, $"{t.Name}: Anwendungsdauer");
            Assert.Equal(t.Left, h.Leftover, $"{t.Name}: was übrig bleibt");
            Assert.Equal(t.Uses, h.Uses, $"{t.Name}: Anwendungen");
            Assert.Equal(t.Stack, def.MaxStack, $"{t.Name}: Stapel");
            Assert.True(def.Food is null && h.Alcohol == 0 && h.Warmth == 0, $"{t.Name}: keine Nahrung, kein Rausch, keine Wärme");
            Assert.True(Healing.OfEpoch(t.Epoch).Any(d => d.Id == t.Id), $"{t.Name}: erscheint bei seiner Zeit");
            Assert.True(ItemRegistry.All.Count(d => d.Name == def.Name) == 1, $"{t.Name}: Name nur einmal");
        }
        Assert.Equal(8, ItemRegistry.Get(ItemIds.FirstAidKit).Durability, "die Haltbarkeitsleiste zeigt die Anwendungen des Kastens");
        Assert.Equal(0, ItemRegistry.Get(ItemIds.LinenBandage).Durability, "ein Verband hat keine Leiste");
    }

    [Test]
    public static void EachEpochHealsMoreAndWorksFasterAndCostsMore()
    {
        float lastTotal = 0, lastInstant = 0, lastUse = 99, lastCost = 0;
        Epoch last = Epoch.Stone;
        foreach (ushort id in Chain)
        {
            var h = Healing.Of(id)!;
            Assert.True(h.Epoch > last, $"{Name(id)}: jede Stufe aus einer späteren Zeit");
            Assert.True(h.Total > lastTotal && h.Instant > lastInstant, $"{Name(id)}: heilt mehr und gleich mehr als der vorige");
            Assert.True(h.UseSeconds <= lastUse, $"{Name(id)}: nicht langsamer anzuwenden");
            float cost = CostPerUse(id);
            Assert.True(cost > lastCost, $"{Name(id)}: kostet mehr je Anwendung ({cost} gegen {lastCost})");
            (last, lastTotal, lastInstant, lastUse, lastCost) = (h.Epoch, h.Total, h.Instant, h.UseSeconds, cost);
        }
        // Die Salbe ist langsam, aber ausdauernd: mehr insgesamt als der Honigverband, dafür weniger sofort und länger in der Anwendung
        var salve = Healing.Of(ItemIds.WoundSalve)!;
        var honey = Healing.Of(ItemIds.HoneyBandage)!;
        Assert.True(salve.Total > honey.Total && salve.Instant < honey.Instant && salve.UseSeconds > honey.UseSeconds && salve.Seconds > honey.Seconds, "Salbe: lang und langsam");
        Assert.True(CostPerUse(ItemIds.WoundSalve) > CostPerUse(ItemIds.LinenBandage), "Salbe kostet mehr als der Leinenverband");
    }

    /// <summary>Preis eines Stücks in Rohstoffen: Verbände der Reihe zählen mit dem, was in ihnen steckt; der Kasten geteilt durch seine Anwendungen.</summary>
    private static float CostPerUse(ushort id)
    {
        var recipe = Recipes.All.Single(r => r.Output.Id == id);
        float units = 0;
        for (int i = 0; i < recipe.Inputs.Length; i++)
            units += recipe.Amount(i) * (All.Contains(recipe.Inputs[i]) ? CostPerUse(recipe.Inputs[i]) : 1);
        return units / recipe.Output.Count / System.Math.Max(1, Healing.Of(id)!.Uses);
    }

    [Test]
    public static void EveryBandageHasOneRecipeOfItsEpochAndItsOwnIngredients()
    {
        var mine = Recipes.All.Where(r => r.Id is >= 1120 and <= 1149).ToList();
        Assert.Equal(All.Length, mine.Count, "ein Rezept je Gegenstand");
        foreach (ushort id in All) Assert.Equal(1, mine.Count(r => r.Output.Id == id), $"{Name(id)}: genau ein Rezept");
        Recipes.CheckDistinct(); // keine gleichen Zutaten wie ein anderes Rezept

        bool Has(ushort id, params ushort[] inputs) => inputs.All(i => Recipes.All.Single(r => r.Output.Id == id).Inputs.Contains(i));
        Assert.True(Has(ItemIds.LinenBandage, ItemIds.Linen), "Leinenverband aus Leinen");
        Assert.True(Has(ItemIds.WoundSalve, ItemIds.Bowl, ItemIds.Tallow, ItemIds.HerbYarrow, ItemIds.Beeswax), "Wundsalbe: Schüssel, Fett, Schafgarbe, Bienenwachs");
        Assert.True(Has(ItemIds.HoneyBandage, ItemIds.LinenBandage, ItemIds.Honeycomb), "Honigverband: Leinenverband und Honigwabe");
        var waxed = Recipes.All.Single(r => r.Output.Id == ItemIds.WaxedBandage);
        Assert.True(Has(ItemIds.WaxedBandage, ItemIds.Linen, ItemIds.Beeswax) && waxed.Tool == ToolKind.Needle, "Gewachster Verband: Leinen, Wachs und Nähzeug");
        var kit = Recipes.All.Single(r => r.Output.Id == ItemIds.FirstAidKit);
        Assert.True(Has(ItemIds.FirstAidKit, ItemIds.IronPlate, ItemIds.WaxedBandage) && kit.Amount(Array.IndexOf(kit.Inputs, ItemIds.WaxedBandage)) == 8,
            "Verbandskasten: Eisenblech und acht Gewachste Verbände");
        Assert.True(!kit.Inputs.Contains(ItemIds.CopperPlate) && !kit.Inputs.Contains(ItemIds.BronzePlate), "Kupfer und Bronze reichen für den Kasten nicht");
        var sterile = Recipes.All.Single(r => r.Output.Id == ItemIds.SterileBandage);
        Assert.True(Has(ItemIds.SterileBandage, ItemIds.WaxedBandage, ItemIds.CupVodka) && sterile.Output.Count == 2
            && sterile.Amount(Array.IndexOf(sterile.Inputs, ItemIds.WaxedBandage)) == 2 && sterile.Amount(Array.IndexOf(sterile.Inputs, ItemIds.CupVodka)) == 1,
            "Steriler Verband: zwei Gewachste Verbände und ein Becher Wodka geben zwei");
    }

    /// <summary>Das Rezept so ins Raster gelegt, wie das Lexikon es zeigt.</summary>
    private static ItemStack[] Grid(Recipe r)
    {
        var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(r.Inputs[i], r.Amount(i));
        if (r.Tool != ToolKind.None) grid[r.ToolCell] = new ItemStack(r.Tool == ToolKind.Knife ? ItemIds.FlintKnife : ItemIds.SewingKit, 1);
        return grid;
    }

    [Test]
    public static void RecipesMatchTheirGridAndTheNeedleStays()
    {
        foreach (ushort id in All)
        {
            var recipe = Recipes.All.Single(r => r.Output.Id == id);
            var grid = Grid(recipe);
            var found = Recipes.Match(grid, out int toolSlot, out int[] take);
            Assert.True(found is not null && found.Id == recipe.Id, $"{Name(id)}: das Raster ergibt das Rezept");
            Assert.Equal(id, found!.Output.Id, $"{Name(id)}: Ergebnis");
            for (int i = 0; i < recipe.Inputs.Length; i++)
                Assert.Equal(recipe.Amount(i), take[recipe.SlotOf(i)], $"{Name(id)}: verbraucht von Zutat {i}");
            if (recipe.Tool == ToolKind.None) Assert.Equal(-1, toolSlot, $"{Name(id)}: ohne Werkzeug");
            else Assert.True(toolSlot == recipe.ToolCell && take[toolSlot] == 0, $"{Name(id)}: das Werkzeug bleibt liegen");
        }
        // wie in Vintage Story: ein Leinen gibt vier Verbände, geschnitten mit dem Messer
        Assert.True(Recipes.All.Single(r => r.Output.Id == ItemIds.LinenBandage) is { Output.Count: 4, Tool: ToolKind.Knife, Inputs.Length: 1 } cut && cut.Amount(0) == 1, "vier Leinenverbände aus einem Leinen");
        // Verbandskasten fängt voll an
        Assert.Equal(0, Recipes.All.Single(r => r.Output.Id == ItemIds.FirstAidKit).Output.Data, "der Kasten ist voll");
        // Ohne Nähzeug und mit zu wenig Leinen gibt es keinen Gewachsten Verband
        var noNeedle = Grid(Recipes.All.Single(r => r.Output.Id == ItemIds.WaxedBandage));
        noNeedle[Array.FindIndex(noNeedle, s => s.Id == ItemIds.SewingKit)] = ItemStack.Empty;
        Assert.True(Recipes.Match(noNeedle) is null || Recipes.Match(noNeedle)!.Output.Id != ItemIds.WaxedBandage, "ohne Nähzeug kein Gewachster Verband");
        var oneLinen = Grid(Recipes.All.Single(r => r.Output.Id == ItemIds.WaxedBandage));
        int linen = Array.FindIndex(oneLinen, s => s.Id == ItemIds.Linen);
        oneLinen[linen] = oneLinen[linen] with { Count = 1 };
        Assert.True(Recipes.Match(oneLinen) is null, "ein Leinen reicht nicht");
        var fewBandages = Grid(Recipes.All.Single(r => r.Output.Id == ItemIds.FirstAidKit));
        int waxedSlot = Array.FindIndex(fewBandages, s => s.Id == ItemIds.WaxedBandage);
        fewBandages[waxedSlot] = fewBandages[waxedSlot] with { Count = 4 };
        Assert.True(Recipes.Match(fewBandages) is null, "vier Verbände füllen den Kasten nicht");
    }

    [Test]
    public static void DescriptionShowsTheEffectAndTheUsesLeftOfTheKit()
    {
        string fresh = ItemRegistry.Describe(new ItemStack(ItemIds.FirstAidKit, 1));
        Assert.True(fresh.Contains($"heilt {4.5f:0.#} sofort") && fresh.Contains($"dazu {6.5f:0.#} über 14 s") && fresh.Contains("noch 8 von 8"), fresh);
        string worn = ItemRegistry.Describe(new ItemStack(ItemIds.FirstAidKit, 1, Data: 3));
        Assert.True(worn.Contains("noch 5 von 8"), worn);
        Assert.True(ItemRegistry.Describe(new ItemStack(ItemIds.LinenBandage, 1)).Contains($"heilt 3 sofort, dazu {3.5f:0.#} über 16 s"), "Leinenverband: Text");
        Assert.True(All.All(id => ItemCatalog.RecipesFor(id).Any()), "jedes Stück hat ein Rezept in der Liste");
    }

    [Test]
    public static void EveryBandageHasItsOwnPaintedIcon()
    {
        var seen = new HashSet<string>();
        foreach (ushort id in All)
        {
            var def = ItemRegistry.Get(id);
            int tile = def.Tile;
            Assert.Equal(HealingBandages.Tile(TileOf(def.Id)), tile, $"{def.Name}: Kachel im Bereich der Verbände");
            var fine = TextureAtlas.BuildTileRgba(tile);
            var small = TextureAtlas.BuildGridRgba(tile);
            int Solid(byte[] rgba) => Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128);
            int colours = Enumerable.Range(0, fine.Length / 4).Where(i => fine[i * 4 + 3] >= 128).Select(i => (fine[i * 4], fine[i * 4 + 1], fine[i * 4 + 2])).Distinct().Count();
            Assert.True(colours >= 14, $"{def.Name}: gemalt, nicht der Platzhalter (nur {colours} Farben)");
            Assert.True(Solid(fine) is >= 200 and <= 900 && Solid(small) >= 30, $"{def.Name}: Bild mit Umriss ({Solid(fine)}, {Solid(small)})");
            Assert.True(seen.Add(Convert.ToBase64String(fine)), $"{def.Name}: eigenes Bild");
            Assert.True(seen.Add(Convert.ToBase64String(small)), $"{def.Name}: eigenes kleines Bild");
        }
        Assert.True(!seen.Contains(Convert.ToBase64String(TextureAtlas.BuildTileRgba(BlockRegistry.TileLinen))), "der Leinenverband sieht nicht mehr wie das Leinen aus");
    }

    private static int TileOf(ushort id) => id switch
    {
        ItemIds.LinenBandage => HealingBandages.TileLinenBandage,
        ItemIds.WoundSalve => HealingBandages.TileWoundSalve,
        ItemIds.HoneyBandage => HealingBandages.TileHoneyBandage,
        ItemIds.WaxedBandage => HealingBandages.TileWaxedBandage,
        ItemIds.FirstAidKit => HealingBandages.TileFirstAidKit,
        _ => HealingBandages.TileSterileBandage,
    };

    // ---------------- auf dem Server ----------------

    [Test]
    public static void FirstAidKitWearsOutAndVanishesAfterEightUses()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-kit-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            Assert.Eventually(() => a.World.HasChunk(a.StartPosition.ToBlockPos().Chunk) && a.Stats is not null, Pump, "Chunk und Werte");
            server.ClearInventoryForTest("Anna");
            server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.FirstAidKit, 1));
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory.SelectedStack.Id == ItemIds.FirstAidKit, Pump, "Kasten da");
            for (int use = 1; use <= HealingBandages.KitUses; use++)
            {
                server.SetHealthForTest("Anna", 3);
                Assert.Eventually(() => a.Stats is { Health: < 3.6f }, Pump, $"verletzt vor der {use}. Anwendung");
                a.Eat();
                if (use < HealingBandages.KitUses)
                {
                    int expected = use;
                    Assert.Eventually(() => a.Inventory.SelectedStack.Id == ItemIds.FirstAidKit && a.Inventory.SelectedStack.Data == expected && a.Stats is { Health: > 7.4f }, Pump,
                        $"{use}. Anwendung: viereinhalb sofort, der Kasten nutzt sich ab");
                    Assert.Equal(1, a.Inventory.SelectedStack.Count, "es bleibt ein Kasten");
                    Thread.Sleep(900); // Pause zwischen zwei Anwendungen
                }
                else
                {
                    Assert.Eventually(() => a.Inventory.SelectedStack.IsEmpty && a.Stats is { Health: > 7.4f }, Pump, "achte Anwendung: der leere Kasten ist weg");
                    Assert.True(a.Inventory.CountOf(ItemIds.FirstAidKit) == 0, "kein Kasten mehr im Inventar");
                }
            }
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Test]
    public static void WoundSalveLeavesTheBowlAndBandagesNeedAnInjury()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-salve-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            Assert.Eventually(() => a.World.HasChunk(a.StartPosition.ToBlockPos().Chunk) && a.Stats is not null, Pump, "Chunk und Werte");
            server.ClearInventoryForTest("Anna");
            server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.WoundSalve, 2));
            server.SetSlotForTest("Anna", 1, new ItemStack(ItemIds.SterileBandage, 2));
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory.SelectedStack.Count == 2, Pump, "Salbe da");
            a.Eat();
            Thread.Sleep(300);
            Pump();
            Assert.True(a.Inventory.SelectedStack.Count == 2 && a.Inventory.CountOf(ItemIds.Bowl) == 0, "bei vollem Leben bleibt die Salbe liegen");
            server.SetHealthForTest("Anna", 4);
            Assert.Eventually(() => a.Stats is { Health: < 4.6f }, Pump, "verletzt");
            a.Eat();
            Assert.Eventually(() => a.Inventory.SelectedStack.Count == 1 && a.Inventory.CountOf(ItemIds.Bowl) == 1 && a.Stats is { Health: > 5.9f, Regen: > 5.5f },
                Pump, "zwei sofort, sechs warten, die Schüssel bleibt");
            // der Sterile Verband: fünf sofort, siebeneinhalb warten
            a.SelectSlot(1);
            Thread.Sleep(900);
            server.SetHealthForTest("Anna", 4);
            Assert.Eventually(() => a.Stats is { Health: < 4.6f }, Pump, "wieder verletzt");
            a.Eat();
            Assert.Eventually(() => a.Inventory.SelectedStack.Count == 1 && a.Stats is { Health: > 8.9f }, Pump, "Steriler Verband: fünf sofort");
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }
}
