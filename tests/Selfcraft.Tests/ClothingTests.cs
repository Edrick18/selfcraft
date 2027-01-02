using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kleidung aus Gras, Leinen und Fell: Felder, Rezepte, Symbole, Wärme und der Lexikonartikel.</summary>
public static class ClothingTests
{
    private static readonly ushort[] Grass = [ItemIds.StrawHat, ItemIds.GrassCape, ItemIds.GrassSkirt, ItemIds.GrassSandals];
    private static readonly ushort[] Linen = [ItemIds.LinenHood, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes];
    private static readonly ushort[] Fur = [ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots];

    /// <summary>Alle Teile je Kleidungsfeld.</summary>
    private static readonly (int Slot, ushort[] Items)[] Slots =
    [
        (3, [ItemIds.StrawHat, ItemIds.LinenHood, ItemIds.FurHat, ItemIds.BeeHat, Core.Content.Forage.ForageIds.Conehat, Core.Content.Forage.ForageIds.LargeConehat]),
        (4, [ItemIds.LinenShirt, ItemIds.FurVest, ItemIds.BeeJacket]),
        (5, [ItemIds.GrassSkirt, ItemIds.LinenTrousers, ItemIds.FurLeggings, ItemIds.BeeTrousers]),
        (6, [ItemIds.GrassSandals, ItemIds.LinenShoes, ItemIds.FurBoots]),
        (Garments.HandsSlot, [ItemIds.LeatherGloves, ItemIds.FurMittens]),
        (Garments.CoatSlot, [ItemIds.FurCoat, ItemIds.Parka]),
        (Garments.ShoulderSlot, [ItemIds.GrassCape, ItemIds.LinenCape, ItemIds.Poncho, ItemIds.FurWrap]),
        (Garments.FaceSlot, [ItemIds.FaceCloth, ItemIds.SnowMask]),
    ];

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    [Test]
    public static void EveryClothingFitsItsSlotHasRecipeIconAndWarmth()
    {
        var all = Slots.SelectMany(s => s.Items).ToArray();
        var known = ItemRegistry.All.Where(d => ArmorRules.SlotOf(d.Id) >= ArmorRules.ClothingFirst && d.Id != ItemIds.Headlamp
            && d.Id != Selfcraft.Core.Content.Explore.ExploreIds.Glider // der Gleitschirm liegt auf der Schulter, ist aber keine Kleidung
            && d.Id != Selfcraft.Core.Content.DyeingIds.Parachute // der Fallschirm ebenso
            && !Selfcraft.Core.Content.TravelIds.IsGear(d.Id) // Schlittschuhe und Ski (Paket Travel, SkimmingTests)
            && !Selfcraft.Core.Content.Wardrobe.Is(d.Id) // die Garderobe hat ihre eigenen Tests (WardrobeTests)
            && !Selfcraft.Core.Content.DecoJewels.Is(d.Id)).Select(d => d.Id).ToHashSet(); // Schmuck (Paket Deco) auch nicht
        Assert.True(known.SetEquals(all), "genau diese Teile gehören in die Kleidungsfelder");

        var icons = new HashSet<string>();
        foreach (var (slot, items) in Slots)
        foreach (ushort id in items)
        {
            var def = ItemRegistry.Get(id);
            Assert.Equal(slot, ArmorRules.SlotOf(id), $"{def.Name}: Feld");
            for (int other = 0; other < ArmorRules.Slots; other++)
                Assert.Equal(other == slot, ArmorRules.Fits(other, id), $"{def.Name}: passt nur in sein Feld ({other})");
            Assert.True(def.Armor!.Warmth > 0 && def.Armor.Durability > 0, $"{def.Name}: wärmt und hält");
            Assert.True(Recipes.All.Any(r => r.Output.Id == id), $"{def.Name}: Rezept");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{def.Name}: in der Liste");
            if (id >= ItemIds.ModernItemsFrom) continue; // Imkerkleidung zeigt überall ihren Körper, ein gemaltes Bild hat sie nicht (BodyIconTests)

            var icon = TextureAtlas.BuildGridRgba(def.Tile);
            var fine = TextureAtlas.BuildTileRgba(def.Tile);
            Assert.True(Enumerable.Range(0, icon.Length / 4).Count(i => icon[i * 4 + 3] >= 128) >= 40, $"{def.Name}: Bild nicht leer");
            Assert.True(Enumerable.Range(0, fine.Length / 4).Count(i => fine[i * 4 + 3] >= 128) >= 160, $"{def.Name}: feines Bild nicht leer");
            Assert.True(icons.Add(Convert.ToBase64String(icon)), $"{def.Name}: eigenes Bild");
        }
        var painted = all.Where(id => id < ItemIds.ModernItemsFrom).ToArray();
        Assert.Equal(painted.Length, painted.Select(id => ItemRegistry.Get(id).Tile).Distinct().Count(), "jedes gemalte Teil hat eine eigene Kachel");

        // Gras unter Leinen unter Fell, an jeder Körperstelle
        for (int i = 0; i < 4; i++)
        {
            var (g, l, f) = (ItemRegistry.Armor(Grass[i])!, ItemRegistry.Armor(Linen[i])!, ItemRegistry.Armor(Fur[i])!);
            Assert.True(g.Warmth < l.Warmth && l.Warmth < f.Warmth, $"{Name(Grass[i])}: Wärme Gras < Leinen < Fell");
            Assert.True(g.Durability < l.Durability && l.Durability < f.Durability, $"{Name(Grass[i])}: Haltbarkeit Gras < Leinen < Fell");
        }
    }

    /// <summary>Das Rezept so ins Raster gelegt, wie das Lexikon es zeigt.</summary>
    private static ItemStack[] Grid(Recipe r)
    {
        var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(r.Inputs[i], r.Amount(i));
        if (r.Tool != ToolKind.None) grid[r.ToolCell] = new ItemStack(Recipes.ExampleTool(r.Tool), 1);
        return grid;
    }

    /// <summary>Kein Kleidungsrezept verdeckt ein anderes, und keines wird verdeckt.</summary>
    [Test]
    public static void ClothingRecipesCollideWithNothing()
    {
        Recipes.CheckDistinct();
        var clothes = Slots.SelectMany(s => s.Items).ToHashSet();
        foreach (var r in Recipes.All)
        {
            var got = Recipes.Match(Grid(r));
            if (clothes.Contains(r.Output.Id)) Assert.Equal(r.Id, got?.Id ?? -1, $"Raster von {Name(r.Output.Id)}");
            else Assert.True(got is null || !clothes.Contains(got.Output.Id), $"Rezept {r.Id} ergäbe {Name(got?.Output.Id ?? 0)}");
        }
    }

    [Test]
    public static void GrassOutfitFromDryGrassAlone()
    {
        // Trockengras gibt es mit dem ersten Messer, ohne Acker
        var knife = ItemRegistry.Tool(ItemIds.FlintKnife);
        Assert.True(BlockDrops.Roll(BlockIds.TallGrass, knife, new Random(1)).Any(s => s.Id == ItemIds.DryGrass), "Messer schneidet Trockengras");

        var recipes = Grass.Select(id => Recipes.All.Single(r => r.Output.Id == id)).ToArray();
        Assert.True(recipes.All(r => r.Tool == ToolKind.None && r.Inputs.All(i => i == ItemIds.DryGrass)), "nur Trockengras");
        int needed = recipes.Sum(r => Enumerable.Range(0, r.Inputs.Length).Sum(r.Amount));
        Assert.Equal(26, needed, "Trockengras für das ganze Set");

        var inv = new Inventory();
        Assert.Equal(0, inv.Add(ItemIds.DryGrass, needed), "Gras ins Inventar");
        var worn = Enumerable.Repeat(ItemStack.Empty, ArmorRules.Slots).ToArray();
        foreach (var r in recipes)
        {
            Assert.True(Recipes.CanMake(r, inv), $"{Name(r.Output.Id)}: Gras reicht");
            var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = Recipes.TakeFor(inv, r.Inputs[i], r.Amount(i));
            var made = Recipes.Match(grid, out _, out var take);
            Assert.True(made?.Output.Id == r.Output.Id, $"{Name(r.Output.Id)}: aus dem Raster");
            Assert.True(Enumerable.Range(0, grid.Length).All(i => take[i] == grid[i].Count), $"{Name(r.Output.Id)}: verbraucht, was drinliegt");
            worn[ArmorRules.SlotOf(r.Output.Id)] = made!.Output;
        }
        Assert.Equal(0, inv.CountOf(ItemIds.DryGrass), "alles verbraucht");
        Assert.True(ArmorRules.Warmth(worn) == 7 && ArmorRules.Protection(worn) == 0, "Grasset wärmt um 7 °C, schützt nicht");
    }

    [Test]
    public static void LexiconListsAllClothing()
    {
        var page = Lexicon.Find("guide:wetter")!;
        var text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        Assert.True(text.Contains("Unterwäsche"), "man beginnt in Unterwäsche");
        foreach (ushort id in Slots.SelectMany(s => s.Items))
        {
            var row = page.Parts.Where(p => p.Kind == PartKind.Table).SelectMany(p => p.Lines).SingleOrDefault(l => l.StartsWith(Name(id) + "|", StringComparison.Ordinal));
            Assert.True(row is not null && row.Split('|').Length == 6, $"{Name(id)}: Zeile in der Tabelle");
            Assert.True(page.About.Contains(id) && page.Parts.Any(p => p.Kind == PartKind.Recipes && p.Ids.Contains(id)), $"{Name(id)}: Rezeptkarte");
        }
    }

    // ---------------- Zustand, Flicken, Bärenfell ----------------

    /// <summary>Im alten Stand lagen Mantel und Grasumhang im Oberkörperfeld: Beim Laden kommen sie an ihre neuen Plätze, mit Abnutzung.</summary>
    [Test]
    public static void OldSavesMoveCoatAndCapeToTheirNewSlots()
    {
        foreach (var (id, slot) in new[] { (ItemIds.FurCoat, Garments.CoatSlot), (ItemIds.GrassCape, Garments.ShoulderSlot) })
        {
            var saved = new PlayerData { Armor = [new() { Slot = 4, Id = id, Data = 7 }] };
            var armor = Enumerable.Repeat(ItemStack.Empty, ArmorRules.Slots).ToArray();
            Assert.Equal(0, saved.ApplyArmor(armor, new Inventory()).Count, "nichts bleibt übrig");
            Assert.True(armor[slot].Id == id && armor[slot].Data == 7 && armor[4].IsEmpty, $"{Name(id)}: im neuen Feld");
        }
    }

    [Test]
    public static void WornClothingWarmsLessAndNeverFallsApart()
    {
        var parka = new ItemStack(ItemIds.Parka, 1);
        int life = ItemRegistry.Armor(ItemIds.Parka)!.Durability;
        Assert.Equal(18f, Garments.WarmthOf(parka), "neu");
        Assert.True(Garments.WarmthOf(parka) >= ItemRegistry.Armor(ItemIds.FurCoat)!.Warmth, "der Parka ist mindestens so warm wie der Pelzmantel");
        Assert.Equal(18f, Garments.WarmthOf(parka with { Data = life / 2 }), "bis zur Hälfte voll");
        Assert.Equal(9f, Garments.WarmthOf(parka with { Data = life * 3 / 4 }), "danach weniger");
        var rag = Garments.Worn(parka, life * 10);
        Assert.True(!rag.IsEmpty && rag.Data == life - 1 && Garments.WarmthOf(rag) < 0.1f, "ein Fetzen, aber noch da");
        var mended = Garments.Mended(rag);
        Assert.Equal(life - 1 - (int)Math.Ceiling(life * Garments.MendShare), mended.Data, "drei Viertel zurück");
        Assert.True(Garments.MendStrength(ItemIds.SewingKit) == 0.75 && Garments.MendStrength(ItemIds.Linen) == 0.5 && Garments.MendStrength(ItemIds.Cordage) == 0.1
            && Garments.MendStrength(ItemIds.Stick) == 0, "Nähzeug, Leinen und Zwirn wie in Vintage Story");
        var worn = Enumerable.Repeat(ItemStack.Empty, ArmorRules.Slots).ToArray();
        worn[Garments.CoatSlot] = parka with { Data = life * 3 / 4 };
        Assert.Equal(9f, ArmorRules.Warmth(worn), "die Summe rechnet mit dem Zustand");
        var poncho = new ItemStack(ItemIds.Poncho, 1);
        worn[Garments.ShoulderSlot] = poncho with { Data = ItemRegistry.Armor(ItemIds.Poncho)!.Durability * 3 / 4 };
        Assert.Equal(2.5f, ArmorRules.Shade(worn), "auch der Hitzeschutz lässt nach");
        foreach (var (id, value) in Garments.Insulation)
        {
            Assert.Equal(value.Cold, ItemRegistry.Armor(id)!.Warmth, $"{Name(id)}: Kältewert");
            Assert.Equal(value.Heat, Garments.HeatOf(new ItemStack(id, 1)), $"{Name(id)}: Hitzewert");
            Assert.True(Models.ItemForm(id) is { Count: > 3 }, $"{Name(id)}: eigene Form");
        }
    }

    [Test]
    public static void RaggedClothingReadsInEnglishAndStopsFewerStings()
    {
        var hat = new ItemStack(ItemIds.BeeHat, 1);
        int life = ItemRegistry.Armor(ItemIds.BeeHat)!.Durability;
        var worn = Enumerable.Repeat(ItemStack.Empty, ArmorRules.Slots).ToArray();
        worn[3] = hat;
        Assert.Equal(Apiary.Guard(ItemIds.BeeHat), Apiary.Guard(worn), "neu");
        worn[3] = Garments.Worn(hat, life * 10);
        Assert.True(Apiary.Guard(worn) < 0.01, "in Fetzen hält er nichts mehr ab");
        var parka = new ItemStack(ItemIds.Parka, 1);
        int lasts = ItemRegistry.Armor(ItemIds.Parka)!.Durability;
        foreach (var (part, english) in new[] { (0.0, "in good shape"), (0.3, "worn"), (0.6, "shabby"), (0.9, "ragged"), (1.0, "in tatters") })
        {
            string said = Phrasebook.English.Say(ItemRegistry.Describe(Garments.Worn(parka, (int)(lasts * part)), 0));
            Assert.True(said.Contains(english, StringComparison.OrdinalIgnoreCase), $"{said}: {english}");
        }
    }

    [Test]
    public static void WoodAndBearArmorAreCraftableAndBearsDropPelts()
    {
        var stand = Enumerable.Repeat(ItemStack.Empty, ArmorParts.StandSlots).ToArray(); // ein leerer Rüstungsständer
        foreach (var (breed, pelt, stuff) in new[] { (Breeds.Brown, ItemIds.BrownBearPelt, ArmorStuff.BrownBear),
                     (Breeds.Black, ItemIds.BlackBearPelt, ArmorStuff.BlackBear), (Breeds.Polar, ItemIds.PolarBearPelt, ArmorStuff.PolarBear) })
        {
            var loot = Remains.Loot(Breeds.Def(EntityKind.Bear, breed), Livestock.Male, 0.8, new Random(2));
            Assert.Equal(1, loot.Where(s => s.Id == pelt).Sum(s => s.Count), $"{Name(pelt)}: ein Pelz je Bär");
            var chest = ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Pelt, stuff);
            Assert.Equal(ArmorFit.Ok, ArmorParts.CanPlace(stand, chest), "Fell braucht nichts darunter");
            Assert.True(Recipes.All.Any(r => r.Output.Id == chest) && Models.ItemForm(chest) is { Count: > 3 }, "Rezept und Form");
            Assert.True(ArmorParts.PieceWarmth([new ItemStack(chest, 1)], ArmorPiece.Chest) > 0, "Fellrüstung wärmt");
        }
        var makeshift = ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Makeshift, ArmorStuff.Wood);
        Assert.Equal(ArmorFit.Ok, ArmorParts.CanPlace(stand, makeshift), "der Behelfspanzer braucht nichts darunter");
        var slats = ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Lamellar, ArmorStuff.Wood);
        Assert.True(ArmorParts.CanPlace(stand, slats) != ArmorFit.Ok, "Holzlamellen brauchen Polster");
        foreach (ushort part in new[] { makeshift, slats })
            Assert.True(Recipes.All.Any(r => r.Output.Id == part) && Models.ItemForm(part) is { Count: > 3 }, $"{Name(part)}: Rezept und Form");
        Recipes.CheckDistinct();
        foreach (var r in Recipes.All.Where(r => r.Id is >= 11800 and < 12000))
            Assert.Equal(r.Id, Recipes.Match(Grid(r))?.Id ?? -1, $"Raster von {Name(r.Output.Id)} (Rezept {r.Id})");
    }

    /// <summary>Am laufenden Server: Der Mantel nutzt sich mit der Uhr ab, ein Klick mit dem Nähzeug flickt ihn.</summary>
    [Test]
    public static void WornCoatFadesWithTimeAndTheSewingKitMendsIt()
    {
        string dir = MechanicsTests.TempDir();
        using (var server = new GameServer(new ServerOptions
               {
                   WorldDirectory = dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false,
               }))
        {
            server.Start();
            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Until(Func<bool> done, string what) => Assert.Eventually(done, () => anna.Poll(_ => { }), what, 20000);
            void Ticks(int count)
            {
                long end = server.TickForTest + count;
                Until(() => server.TickForTest >= end, $"{count} Takte");
            }
            Until(() => server.PositionForTest("Anna") is not null, "da");
            server.SetArmorForTest("Anna", Garments.CoatSlot, ItemIds.FurCoat);
            Until(() => anna.Armor[Garments.CoatSlot].Id == ItemIds.FurCoat, "der Mantel ist an");
            server.SetTimeOfDayForTest(6);
            Ticks(40);
            for (int i = 1; i <= 8 && anna.Armor[Garments.CoatSlot].Data == 0; i++)
            {
                server.SetTimeOfDayForTest((6 + i * 6) % 24);
                Ticks(40);
            }
            Assert.True(anna.Armor[Garments.CoatSlot].Data > 0, "nach Stunden fadenscheinig");

            server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.SewingKit, 1));
            Until(() => anna.Inventory[0].Id == ItemIds.SewingKit, "Nähzeug da");
            anna.ClickSlot(SlotArea.Inventory, 0, SlotButton.Take);
            Until(() => anna.Cursor.Id == ItemIds.SewingKit, "am Mauszeiger");
            anna.ClickSlot(SlotArea.Armor, Garments.CoatSlot, SlotButton.Take);
            Until(() => anna.Armor[Garments.CoatSlot].Data == 0, "geflickt");
            Assert.Equal(ItemIds.FurCoat, anna.Armor[Garments.CoatSlot].Id, "der Mantel bleibt an");
            Until(() => anna.Cursor.IsEmpty, "das Nähzeug ist verbraucht");
        }
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }
}
