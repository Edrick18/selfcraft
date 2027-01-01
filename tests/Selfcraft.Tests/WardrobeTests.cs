using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Garderobe: Stücke und Felder, Rezepte, Farbe am Stück, Anstecker aus Faltern, Händler und Funde.</summary>
public static class WardrobeTests
{
    private static ItemStack S(string key) => new(Wardrobe.Of(key), 1);

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    [Test]
    public static void EveryPieceHasASlotAPictureAndAWay()
    {
        var ids = Wardrobe.Ids.ToArray();
        Assert.True(ids.Length - Butterflies.All.Length is >= 80 and <= 140, $"{ids.Length - Butterflies.All.Length} Stücke ohne die Falter");
        Assert.Equal(ids.Length, ids.Distinct().Count(), "Kennungen");
        Assert.True(ids.All(id => id is >= Wardrobe.First and < Wardrobe.End), "im eigenen Bereich");
        Assert.Equal(ids.Length, ids.Select(Name).Distinct().Count(), "Namen nur einmal");
        var sold = TraderLists.All.SelectMany(t => t.Selling).Select(w => w.Item).ToHashSet();
        var found = Wardrobe.TreasureLoot.Concat(Wardrobe.SupplyLoot).Select(l => l.Item).Concat(Wardrobe.ClosetItems).ToHashSet();
        foreach (ushort id in ids)
        {
            var g = Wardrobe.Info(id)!;
            var def = ItemRegistry.Get(id);
            Assert.Equal(1, Enumerable.Range(0, ArmorRules.Slots).Count(s => ArmorRules.Fits(s, id)), $"{g.Name}: passt in genau ein Feld");
            Assert.Equal(g.Slot, ArmorRules.SlotOf(id), $"{g.Name}: Feld");
            Assert.Equal(1, ItemRegistry.MaxStack(id), $"{g.Name}: einzeln");
            Assert.Equal(g.Durability > 0, def.Armor is not null, $"{g.Name}: Schmuck nutzt sich nicht ab");
            if (def.Armor is { } a) Assert.True(a.Protection == 0 && a.Warmth == g.Cold && Garments.HeatOf(new ItemStack(id, 1)) == g.Heat && (g.Cold > 0 || g.Heat > 0 || g.Slot is Garments.FaceSlot or Wardrobe.WaistSlot or Garments.ShoulderSlot), $"{g.Name}: Wärme und Hitze");
            Assert.True(Models.ItemForm(id) is { Count: > 2 }, $"{g.Name}: eigene Form");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{g.Name}: in der Liste");
            bool sewn = Recipes.All.Any(r => r.Output.Id == id);
            Assert.Equal(sewn, Wardrobe.IsSewn(id), $"{g.Name}: genäht?");
            Assert.True(sewn || sold.Contains(id) || found.Contains(id), $"{g.Name}: kein Weg dorthin");
            Assert.True(sewn || Wardrobe.Source(id) is { Length: > 10 }, $"{g.Name}: das Lexikon sagt, woher");
        }
        for (int slot = ArmorRules.ClothingFirst; slot < ArmorRules.Slots; slot++)
            if (slot is not (Core.World.Outfit.HeadlampSlot or DecoJewels.NeckSlot or DecoJewels.WristSlot)) Assert.True(ids.Count(id => ArmorRules.SlotOf(id) == slot) >= 4, $"Feld {ArmorRules.SlotName(slot)} hat Auswahl");
        Assert.Equal("Gürtel", ArmorRules.SlotName(Wardrobe.WaistSlot), "Name des Gürtelfelds");
        Assert.Equal("Anstecker", ArmorRules.SlotName(Wardrobe.EmblemSlot), "Name des Ansteckerfelds");
    }

    /// <summary>Jedes Stück hat seinen eigenen Körper: gleiche Klötzchen in gleichen Kacheln gibt es kein zweites Mal.</summary>
    [Test]
    public static void NoTwoPiecesLookAlike()
    {
        var seen = new Dictionary<string, string>();
        foreach (ushort id in Wardrobe.Ids)
        {
            string shape = string.Join(";", Models.ItemForm(id)!.Select(b => b.ToString()));
            Assert.True(seen.TryAdd(shape, Name(id)), $"{Name(id)} sieht aus wie {seen.GetValueOrDefault(shape)}");
        }
    }

    [Test]
    public static void RecipesAreDistinctAndMatchInTheGrid()
    {
        Recipes.CheckDistinct();
        var own = Recipes.All.Where(r => Wardrobe.Is(r.Output.Id)).ToArray();
        Assert.True(own.Length >= 60 + Butterflies.All.Length && own.All(r => r.Id is >= 44000 and < 45000 or >= Selfcraft.Core.Content.EpochIds.FirstRecipe and < Selfcraft.Core.Content.EpochIds.FirstRecipe + 1000 or >= Selfcraft.Core.Content.Wool.WoolIds.FirstRecipe and < Selfcraft.Core.Content.Wool.WoolIds.FirstRecipe + Selfcraft.Core.Content.Wool.WoolIds.Recipes
            or >= Selfcraft.Core.Content.SkyIds.FirstRecipe and < Selfcraft.Core.Content.SkyIds.FirstRecipe + 100), $"{own.Length} Rezepte im eigenen Bereich");
        foreach (var r in own)
        {
            var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(Recipes.Variants(r.Inputs[i], false).Append(r.Inputs[i]).First(), r.Amount(i));
            if (r.Tool != ToolKind.None) grid[r.ToolCell] = new ItemStack(Recipes.ExampleTool(r.Tool), 1);
            Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? -1, $"Raster von {Name(r.Output.Id)}");
        }
    }

    // ---------------- Farbe ----------------

    [Test]
    public static void SewingTakesTheColorOfTheLinen()
    {
        ItemStack Sewn(string key, params ushort[] linen)
        {
            var r = Recipes.All.Single(r => r.Output.Id == Wardrobe.Of(key));
            var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
            int cloth = 0;
            for (int i = 0; i < r.Inputs.Length; i++)
                grid[r.SlotOf(i)] = new ItemStack(r.Inputs[i] == Recipes.AnyLinen ? linen[cloth++ % linen.Length] : r.Inputs[i], r.Amount(i));
            Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? -1, $"{key} aus {string.Join(", ", linen.Select(Name))}");
            return Wardrobe.Crafted(r.Output, grid);
        }
        foreach (var d in Dyes.All) Assert.Equal<Dye?>(d, Wardrobe.DyeOf(Sewn("linen_dress", ItemIds.LinenOf(d))), $"Kleid {Dyes.Noun(d)}");
        Assert.True(Wardrobe.DyeOf(Sewn("linen_dress", ItemIds.Linen)) is null, "aus ungefärbtem Leinen ungefärbt");
        Assert.True(Wardrobe.DyeOf(Sewn("linen_dress", ItemIds.MordantLinen)) is null, "gebeizt heißt noch nicht gefärbt");
        Assert.Equal<Dye?>(Dye.Blue, Wardrobe.DyeOf(Sewn("linen_dress", ItemIds.LinenOf(Dye.Red), ItemIds.LinenOf(Dye.Blue), ItemIds.LinenOf(Dye.Blue))), "die häufigste Farbe");
        Assert.True(Sewn("sailor_shirt").Hue == 0, "das Matrosenhemd hat seine festen Farben");
        // auch die alten Leinenkleider
        var shirt = Recipes.All.Single(r => r.Output.Id == ItemIds.LinenShirt);
        var cells = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        for (int i = 0; i < shirt.Inputs.Length; i++) cells[shirt.SlotOf(i)] = new ItemStack(shirt.Inputs[i] == Recipes.AnyLinen ? ItemIds.LinenOf(Dye.Green) : shirt.Inputs[i], shirt.Amount(i));
        Assert.True(Recipes.Match(cells)?.Id == shirt.Id && Wardrobe.DyeOf(Wardrobe.Crafted(shirt.Output, cells)) == Dye.Green, "grünes Leinenhemd");
    }

    [Test]
    public static void TheBarrelDyesFinishedClothesAgainAndAgain()
    {
        ItemStack Bathed(ItemStack garment, Dye d, bool changes = true)
        {
            var slots = Enumerable.Repeat(ItemStack.Empty, 3).ToArray();
            ushort bath = ItemRegistry.All.First(i => DyeItems.KindOf(i.Id) == DyeItemKind.Bath && DyeItems.DyeIn(i.Id) == d).Id;
            (slots[Barrels.LiquidSlot], slots[Barrels.InputSlot]) = (new ItemStack(bath, 5), garment);
            Assert.Equal(changes, Barrels.Convert(slots), $"{Name(garment.Id)} in {Dyes.Noun(d)}");
            if (!changes) return garment;
            Assert.True(slots[Barrels.InputSlot].IsEmpty && slots[Barrels.LiquidSlot].Count == 5 - DyeItems.LitersPerLinen, "verbraucht zwei Liter");
            return slots[Barrels.OutputSlot];
        }
        var worn = S("linen_dress") with { Data = 77 };
        var red = Bathed(worn, Dye.Red);
        Assert.True(Wardrobe.DyeOf(red) == Dye.Red && red.Data == 77 && red.Id == worn.Id, "rot, so abgetragen wie vorher");
        Assert.Equal<Dye?>(Dye.Blue, Wardrobe.DyeOf(Bathed(red, Dye.Blue)), "umgefärbt");
        Bathed(red, Dye.Red, changes: false);
        Bathed(S("wool_shirt"), Dye.Red, changes: false);
        Assert.Equal<Dye?>(Dye.Purple, Wardrobe.DyeOf(Bathed(new ItemStack(ItemIds.LinenCape, 1), Dye.Purple)), "auch der alte Leinenumhang");
        Assert.True(Wardrobe.DyeOf(Garments.Worn(red, 20)) == Dye.Red && Wardrobe.DyeOf(Garments.Mended(red)) == Dye.Red, "Abnutzen und Flicken lassen die Farbe");
    }

    [Test]
    public static void DyedClothesHaveTheirOwnLookAndName()
    {
        var looks = new HashSet<ushort>();
        foreach (ushort id in Wardrobe.Dyeable)
        foreach (var d in Dyes.All)
        {
            var s = Wardrobe.Dyed(new ItemStack(id, 1), d);
            ushort look = Outfit.WornId(s);
            Assert.True(looks.Add(look) && look is >= Wardrobe.FirstLook and < Wardrobe.EndLook && !ItemRegistry.Exists(look) && !BlockRegistry.Exists(look), $"{Name(id)} {d}: eigene Aussehen-Kennung {look}");
            Assert.True(Wardrobe.FromLook(look) == (id, d), $"{Name(id)} {d}: und zurück");
        }
        Assert.Equal(ItemIds.LinenShirt, Outfit.WornId(new ItemStack(ItemIds.LinenShirt, 1)), "ungefärbt bleibt die Kennung");
        string german = ItemRegistry.Describe(Wardrobe.Dyed(S("linen_dress"), Dye.Red), 0);
        Assert.True(german.StartsWith("Leinenkleid (rot"), $"Name: {german}");
        Assert.True(Phrasebook.English.Say(german) is var said && !said.Contains("Leinen") && said.Contains("red"), $"englisch: {said}");
    }

    // ---------------- Spiel ----------------

    [Test]
    public static void ColorAndNewSlotsReachOthersAndTheSave()
    {
        string dir = MechanicsTests.TempDir();
        var dress = Wardrobe.Dyed(S("linen_dress"), Dye.Red);
        (ItemStack Item, int Slot)[] set = [(dress, 4), (S("leather_belt"), Wardrobe.WaistSlot), (new ItemStack(Wardrobe.PinOf(3), 1), Wardrobe.EmblemSlot)];
        using (var game = new BagServerTests.Game(dir))
        {
            var seen = new List<ClientEvent>();
            using var bernd = game.Join("Bernd");
            for (int i = 0; i < set.Length; i++)
            {
                game.Set(i, set[i].Item);
                game.Click(i, 2);
                game.Wait(() => game.A.Armor[set[i].Slot].Id == set[i].Item.Id && game.A.Armor[set[i].Slot].Hue == set[i].Item.Hue, $"{Name(set[i].Item.Id)} angelegt");
            }
            Assert.Eventually(() => seen.OfType<ClientEvent.PlayerWorn>().LastOrDefault(e => e.Id == game.A.PlayerId) is { } w && set.All(p => w.Worn[p.Slot] == Outfit.WornId(p.Item)),
                () => { game.Pump(); bernd.Poll(seen.Add); }, "Bernd sieht rotes Kleid, Gürtel und Falter", 20000);
        }
        using (var again = new BagServerTests.Game(dir))
            again.Wait(() => set.All(p => again.A.Armor[p.Slot].Id == p.Item.Id && again.A.Armor[p.Slot].Hue == p.Item.Hue), "nach dem Laden noch an, noch rot");
    }

    [Test]
    public static void AShirtSewnAtTheServerIsColored()
    {
        using var game = new BagServerTests.Game();
        game.Set(0, new ItemStack(ItemIds.LinenOf(Dye.Red), 8));
        game.Set(1, new ItemStack(ItemIds.Cordage, 4));
        game.A.FillRecipe(Recipes.All.Single(r => r.Output.Id == ItemIds.LinenShirt).Id);
        game.Wait(() => Wardrobe.DyeOf(game.A.GridOutput) == Dye.Red, "das Ergebnisfeld zeigt es rot");
        game.A.ClickSlot(SlotArea.Output, 0, 2);
        game.Wait(() => game.A.Inventory.Snapshot().Any(s => s.Id == ItemIds.LinenShirt && Wardrobe.DyeOf(s) == Dye.Red), "rotes Hemd im Gepäck");
    }

    // ---------------- Anstecker, Händler, Funde ----------------

    [Test]
    public static void EveryButterflyBecomesItsPin()
    {
        for (int i = 0; i < Butterflies.All.Length; i++)
        {
            ushort pin = Wardrobe.PinOf(i);
            var r = Recipes.All.Single(r => r.Output.Id == pin);
            Assert.True(r.Inputs.Contains(Butterflies.ItemOf(i)) && r.Inputs.Contains(ItemIds.Resin), $"{Butterflies.All[i].Name}: aus dem Falter, mit Harz");
            Assert.True(Name(pin).Contains(Butterflies.All[i].Name) && Wardrobe.PinSpecies(pin) == i && ArmorRules.SlotOf(pin) == Wardrobe.EmblemSlot, $"{Name(pin)}: Art und Feld");
        }
    }

    [Test]
    public static void RottenWardrobesHoldOldClothes()
    {
        ushort closet = Clutter.Make(Clutter.Find("wardrobe"), false);
        var hung = new HashSet<ushort>();
        var rng = new Random(5);
        for (int n = 0; n < 600; n++)
        {
            var drops = BlockDrops.Roll(closet, null, rng).Where(s => Wardrobe.Is(s.Id)).ToArray();
            Assert.True(drops.Length is >= 1 and <= 3, $"{drops.Length} Stücke");
            foreach (var s in drops)
            {
                hung.Add(s.Id);
                if (Wardrobe.Info(s.Id)!.Durability is > 0 and var life) Assert.True(s.Data > life * 0.3 && s.Data < life, $"{Name(s.Id)}: abgetragen, nicht zerfallen");
            }
        }
        Assert.True(hung.SetEquals(Wardrobe.ClosetItems), "alles kommt einmal vor");
        ushort whole = Clutter.Repaired(closet);
        Assert.True(!BlockDrops.Roll(whole, null, rng).Any(s => Wardrobe.Is(s.Id)), "ein wiederhergestellter Schrank gibt keine");
    }

    [Test]
    public static void HatsAndOilskinKeepTheRainOff()
    {
        double Rain(string key) => WetRules.RainProtection(Wardrobe.Of(key));
        Assert.True(Rain("southwester") >= 0.85 && Rain("oilskin_coat") >= 0.85 && Rain("felt_hat") > Rain("knit_cap") && Rain("linen_dress") == 0, "Südwester und Ölmantel, Hut vor Strickmütze, ein Kleid gar nicht");
    }

    [Test]
    public static void TheLexiconShowsCostumesAndDyeing()
    {
        var page = Lexicon.Find("guide:garderobe")!;
        string text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        foreach (string word in new[] { "Bauer", "Hirte", "Kaufmann", "Adel", "Schmied", "Seemann", "Narr", "Färbebad", "Schmetterling" }) Assert.True(text.Contains(word), $"„{word}“ fehlt");
        Assert.True(Lexicon.Find("guide:wetter")!.Parts.Any(p => p.Kind == PartKind.See && p.Lines.Contains("guide:garderobe")), "Verweis von der Wetterseite");
    }
}
