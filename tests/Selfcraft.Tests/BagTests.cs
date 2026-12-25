using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Taschen und Rucksäcke im Kern: Plätze, Regeln, Umstecken (<see cref="Bags"/>, <see cref="Inventory"/>). Am Server: <see cref="BagServerTests"/>.</summary>
public static class BagTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private const int B0 = Inventory.FirstBag;

    private static Inventory With(params ushort[] bags)
    {
        var inv = new Inventory();
        for (int i = 0; i < bags.Length; i++)
            if (bags[i] != 0) inv.SwapBag(B0 + i, S(bags[i]));
        return inv;
    }

    [Test]
    public static void WithoutBagsThereIsOnlyTheHotbar()
    {
        var inv = new Inventory();
        Assert.Equal(14, inv.Size, "zehn Felder und vier Taschenplätze");
        Assert.Equal(5, inv.Add(ItemIds.Stick, 10 * 64 + 5), "mehr als zehn Stapel passen nicht");
        Assert.True(Enumerable.Range(B0, 4).All(i => inv[i].IsEmpty), "nichts in den Taschenplätzen");
        Assert.True(!inv.CanFit(S(ItemIds.Flint)) && inv.RoomFor(S(ItemIds.Stick)) == 0, "voll");
    }

    [Test]
    public static void EveryBagBringsItsSlots()
    {
        foreach (var bag in Bags.All)
        {
            var inv = With(bag.Id);
            Assert.Equal(Inventory.DefaultSize + bag.Slots, inv.Size, bag.Name);
            Assert.True(Enumerable.Range(Inventory.FirstContent, bag.Slots).All(i => inv.BagAt(i) == bag && inv.BagOf(i) == B0), $"{bag.Name}: ihre Felder");
            Assert.Equal(bag, Bags.OfBlock(bag.Block), $"{bag.Name}: Block");
            Assert.Equal(1, ItemRegistry.MaxStack(bag.Id), $"{bag.Name}: nicht stapelbar");
            Assert.Equal(bag.Container, ContainerRules.KindOf(bag.Block), $"{bag.Name}: Behälter am Boden");
        }
    }

    /// <summary>Jede Tasche hat mehr zu bieten als Plätze, und keine ist in allem besser als eine andere aus einer späteren Zeit.</summary>
    [Test]
    public static void EveryBagHasItsReasonAndARecipe()
    {
        foreach (var bag in Bags.All)
        {
            Assert.True(bag.Use != BagUse.Any || bag.Spoil < 1 || bag.Melt < 1 || bag.Cool < 1, $"{bag.Name}: kein Grund außer den Plätzen");
            Assert.True(Recipes.All.Any(r => r.Output.Id == bag.Id), $"{bag.Name}: kein Rezept");
        }
        var baskets = Recipes.All.Where(r => r.Output.Id == ItemIds.Basket).Select(r => r.Inputs.Distinct().Order().ToArray()).ToList();
        Assert.True(baskets.Any(r => r is [ItemIds.ReedStalk]) && baskets.Any(r => r.All(i => i is ItemIds.Stick or ItemIds.DryGrass)), "ein Korb geht mit und ohne Schilf, beides am ersten Tag");
    }

    /// <summary>Am Boden steht die Tasche auf dem Boden und passt in ihren Block; der Kasten zum Anfassen folgt der Form in allen vier Richtungen.</summary>
    [Test]
    public static void StandingBagsFitTheirBox()
    {
        var wrong = new List<string>();
        foreach (var bag in Bags.All)
        {
            var form = Models.BagForm(bag.Id);
            float x0 = form.Min(b => b.X0), x1 = form.Max(b => b.X1), y0 = form.Min(b => b.Y0), y1 = form.Max(b => b.Y1), z0 = form.Min(b => b.Z0), z1 = form.Max(b => b.Z1);
            Assert.True(x0 >= 0 && x1 <= 16 && z0 >= 0 && z1 <= 16 && y1 <= 16 && System.Math.Abs(y0) < 0.1f, $"{bag.Name}: {x0:0.0} bis {x1:0.0}, {y0:0.0} bis {y1:0.0}, {z0:0.0} bis {z1:0.0}");
            for (int n = 0; n < 4; n++)
            {
                var box = BlockRegistry.Get((ushort)(bag.Block + n)).Box;
                float wide = (n & 1) == 0 ? x1 - x0 : z1 - z0, deep = (n & 1) == 0 ? z1 - z0 : x1 - x0;
                if (System.Math.Abs(box.X1 - box.X0 - wide) > 1.5f || System.Math.Abs(box.Y1 - y1) > 1.5f || System.Math.Abs(box.Z1 - box.Z0 - deep) > 1.5f)
                    wrong.Add($"{bag.Name}, Richtung {n}: Kasten {box.X1 - box.X0} × {box.Y1} × {box.Z1 - box.Z0}, Form {wide:0.0} × {y1:0.0} × {deep:0.0}");
            }
            // an der Figur ohne den lose liegenden Riemen, also nie größer
            var (low, high) = Models.BagBounds(bag.Id);
            Assert.True(low.X >= x0 - 0.01f && high.X <= x1 + 0.01f && high.Y <= y1 + 0.01f && high.Z <= z1 + 0.01f && Models.BagWorn(bag.Id).VertexCount > 0, $"{bag.Name}: am Körper");
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    [Test]
    public static void ThingsGoOnStacksThenIntoTheRightBagThenTheHotbar()
    {
        var inv = With(ItemIds.Basket, ItemIds.OreBag, ItemIds.Quiver);
        int basket = 14, ore = 17, quiver = 29;
        inv.SetSlot(basket, S(ItemIds.StoneChunk, 60));
        Assert.Equal(0, inv.Add(ItemIds.StoneChunk, 10), "passt");
        Assert.True(inv[basket].Count == 64 && inv[ore] == S(ItemIds.StoneChunk, 6) && inv[0].IsEmpty, "erst auf den Stapel, dann in die Erztasche");
        inv.Add(ItemIds.FlintArrow, 3);
        Assert.Equal(S(ItemIds.FlintArrow, 3), inv[quiver], "Pfeile in den Köcher");
        inv.Add(ItemIds.Berries, 3);
        Assert.Equal(ItemIds.Berries, inv[0].Id, "Beeren in die Schnellleiste");
        for (int i = 0; i < 10; i++) if (inv[i].IsEmpty) inv.SetSlot(i, S(ItemIds.Stick, 64));
        inv.Add(BlockIds.Planks, 1);
        Assert.Equal(BlockIds.Planks, inv[basket + 1].Id, "ist die Schnellleiste voll, in den Korb");
        inv.SetSlot(basket + 2, S(ItemIds.Bread));
        Assert.Equal(1, inv.Add(ItemIds.Leather, 1), "in Erztasche und Köcher kommt nichts anderes");
    }

    [Test]
    public static void NothingTouchesTheBagSlotsByItself()
    {
        var inv = With(ItemIds.Basket, 0, ItemIds.Basket);
        // Zählen und Nehmen: getragene Taschen sind keine Zutat
        Assert.Equal(0, inv.CountOf(ItemIds.Basket), "getragene zählen nicht");
        Assert.True(!inv.TakeOneOf(ItemIds.Basket, out _), "und werden nicht verbraucht");
        inv.Add(ItemIds.Basket, 1);
        Assert.True(inv[0].Id == ItemIds.Basket && inv[B0 + 1].IsEmpty, "eine neue Tasche kommt in ein gewöhnliches Feld, nicht in den freien Platz");
        Assert.True(inv.TakeOneOf(ItemIds.Basket, out var got) && got == S(ItemIds.Basket) && inv.Size == 20, "nur die lose geht heraus");
        Assert.True(inv.TakeOne(B0) == 0 && !inv.Wear(B0), "auch nicht über das Feld");
        // Auch gezielt in diese Felder legt Add nichts
        Assert.Equal(1, inv.Add(S(ItemIds.Basket), B0, B0 + 4), "auch gezielt nicht");
        for (int i = 0; i < inv.Size; i++) if (!inv.IsBagSlot(i)) inv.SetSlot(i, S(ItemIds.Stick, 64));
        Assert.True(!inv.CanFit(S(ItemIds.HidePouch)) && inv.Add(S(ItemIds.HidePouch)) == 1, "voll trotz des freien Taschenplatzes");
        // Ein Rezept, das eine Tasche braucht, nimmt die getragene nicht
        var recipe = Recipes.All.First(r => r.Output.Id == ItemIds.SturdyBackpack);
        var rich = With(ItemIds.Backpack, ItemIds.PackFrame, ItemIds.PackFrame, ItemIds.PackFrame);
        foreach (var g in recipe.Inputs.Select((id, i) => (id, n: recipe.Amount(i))).Where(x => x.id != 0 && x.id != ItemIds.Backpack)) rich.Add(g.id, g.n);
        Assert.True(!Recipes.CanMake(recipe, rich), "der Rucksack auf dem Rücken ist keine Zutat");
        rich.Add(ItemIds.Backpack, 1);
        Assert.True(Recipes.CanMake(recipe, rich), "der im Gepäck schon");
    }

    [Test]
    public static void ABagKeepsItsContent()
    {
        var inv = With(ItemIds.HidePouch, ItemIds.Backpack, ItemIds.Basket);
        int layout = inv.Layout;
        inv.SetSlot(14, S(ItemIds.Flint, 3));  // Beutel 14–17
        inv.SetSlot(23, S(ItemIds.Bread, 2));  // Rucksack 18–23
        inv.SetSlot(24, S(ItemIds.Stick, 9));  // Korb 24–26
        Assert.True(inv[B0] == S(ItemIds.HidePouch, 1, 1) && inv[B0 + 1].Data == 1, "am Taschenplatz steht, wie viel darin ist");
        Assert.Equal(layout, inv.Layout, "Hineinlegen ändert keine Nummern");

        var pack = inv.SwapBag(B0 + 1, ItemStack.Empty);
        Assert.True(pack.Id == ItemIds.Backpack && pack.Data == 1 && pack.Extra != 0 && inv.Store.Count == 1, "der Rucksack nimmt sein Brot mit");
        Assert.True(inv.Size == 21 && inv[14].Id == ItemIds.Flint && inv[18].Id == ItemIds.Stick && inv.CountOf(ItemIds.Bread) == 0, "die Felder dahinter rücken nach");
        Assert.True(inv.Layout != layout, "neuer Stand");

        Assert.True(inv.TryEquip(pack), "wieder eingesteckt");
        Assert.True(inv[23].Id == ItemIds.Bread && inv[24].Id == ItemIds.Stick && inv.Store.Count == 0, "alles an seinem Platz, die Nummer ist frei");
    }

    [Test]
    public static void SwappingFullBagsKeepsBothContents()
    {
        // Eine kleinere volle gegen eine größere volle und zurück
        var inv = With(ItemIds.Backpack, ItemIds.Basket);
        for (int i = 0; i < 6; i++) inv.SetSlot(14 + i, S(ItemIds.Flint, i + 1));
        inv.SetSlot(20, S(ItemIds.Bread, 7));
        var cursor = inv.Store.Pack(ItemIds.Basket, [S(ItemIds.Stick, 5), default, S(ItemIds.Berries, 8)]);
        inv.ClickBag(B0, ref cursor);
        Assert.True(inv[B0].Id == ItemIds.Basket && inv.Size == 14 + 3 + 3, "der Korb steckt im Platz");
        Assert.True(inv[14] == S(ItemIds.Stick, 5) && inv[15].IsEmpty && inv[16] == S(ItemIds.Berries, 8) && inv[17] == S(ItemIds.Bread, 7), "mit seinem Inhalt, der zweite Korb unverändert");
        Assert.True(cursor.Id == ItemIds.Backpack && cursor.Data == 6, "der volle Rucksack hängt am Mauszeiger");
        Assert.True(inv.Store.Inside(cursor)!.Select((s, i) => s == S(ItemIds.Flint, i + 1)).All(x => x), "mit allen sechs Stapeln");
        inv.ClickBag(B0, ref cursor);
        Assert.True(inv[14 + 5] == S(ItemIds.Flint, 6) && inv[20] == S(ItemIds.Bread, 7) && cursor.Data == 2 && inv.Store.Count == 1, "und zurück");
        // Anderes als eine Tasche bleibt am Mauszeiger
        var bread = S(ItemIds.Bread);
        inv.ClickBag(B0, ref bread);
        Assert.True(bread == S(ItemIds.Bread) && inv[B0].Id == ItemIds.Backpack, "Brot ist keine Tasche");
    }

    [Test]
    public static void TheViewOfAWornBagNeverReplacesIt()
    {
        var inv = With(ItemIds.Basket);
        inv.SetSlot(14, S(ItemIds.Bread, 2));
        inv.SetSlot(B0, inv[B0]); // so schreiben manche Wege ein Feld unverändert zurück
        Assert.Equal(S(ItemIds.Bread, 2), inv[14], "der Inhalt ist noch da");
        inv.SlotRef(B0) = ItemStack.Empty;
        Assert.True(inv[B0].Id == ItemIds.Basket, "über SlotRef ändert sich ein Taschenplatz nicht");
        bool refused = false;
        try { inv.SwapBag(B0 + 1, inv[B0]); }
        catch (ArgumentException) { refused = true; }
        Assert.True(refused && inv.Size == 17, "das Abbild lässt sich nicht verdoppeln");
        var spilled = new List<ItemStack>();
        inv.Spill = spilled.Add;
        inv.SetSlot(B0, S(ItemIds.HidePouch));
        Assert.True(spilled.Count == 1 && inv.Store.Inside(spilled[0])![0] == S(ItemIds.Bread, 2), "was SetSlot verdrängt, geht nicht verloren");
    }

    [Test]
    public static void TakeAllGivesWholeBags()
    {
        var inv = With(ItemIds.Basket, 0, ItemIds.HidePouch);
        inv.SetSlot(0, S(ItemIds.Stick, 2));
        inv.SetSlot(14, S(ItemIds.Bread, 2));
        inv.SetSlot(17, S(ItemIds.Flint, 4));
        var bags = inv.TakeAll(Inventory.HotbarSize);
        Assert.True(bags.Count == 2 && bags.All(Bags.IsFilled) && inv.Size == 14 && inv[0].Count == 2, "nur die Taschen, jede ein Stück");
        Assert.Equal(S(ItemIds.Flint, 4), inv.Store.Inside(bags[1])![0], "mit Inhalt");
        foreach (var b in bags) Assert.True(inv.TryEquip(b), "wieder eingesteckt");
        Assert.Equal(3, inv.TakeAll().Count, "mit der Schnellleiste drei Stücke");
        inv.Clear();
        Assert.Equal(2, inv.Store.Count, "herausgegebene gehören nicht mehr dazu");
    }

    [Test]
    public static void OnlyAWornBagCanBeChosen()
    {
        var inv = With(0, ItemIds.Basket);
        inv.Select(B0 + 1);
        Assert.True(inv.Selected == B0 + 1 && inv.SelectedStack.Id == ItemIds.Basket, "Strg+2");
        inv.SwapBag(B0 + 1, ItemStack.Empty);
        Assert.Equal(Inventory.HotbarSize - 1, inv.Selected, "ohne Tasche das letzte Feld der Schnellleiste");
        inv.Select(200);
        Assert.Equal(Inventory.HotbarSize - 1, inv.Selected, "auch bei falschen Nummern");
    }

    [Test]
    public static void AFullBagFitsNowhereElse()
    {
        var store = new BagStore();
        var full = store.Pack(ItemIds.HidePouch, [S(ItemIds.Bread), default, default, default]);
        var empty = S(ItemIds.HidePouch);
        var inv = With(ItemIds.PackFrame);
        Assert.True(inv.Add(full) == 1 && !inv.CanFit(full) && !inv.Accepts(0, full) && !inv.Accepts(14, full) && inv.Accepts(B0, full), "nur in den Taschenplatz");
        Assert.True(inv.CanFit(empty) && inv.Accepts(14, empty), "eine leere ist ein gewöhnliches Ding");
        foreach (var kind in Enum.GetValues<ContainerKind>().Distinct())
        {
            if (ContainerRules.SlotCount(kind) == 0) continue;
            var c = new BlockContainer(default, kind);
            Assert.True(!c.CanInsert(full) && c.Insert(full) == full, $"{kind} nimmt sie nicht");
            for (int i = 0; i < c.Slots.Length; i++)
            {
                var cursor = full;
                c.Click(i, ref cursor, false);
                Assert.True(cursor == full && c.Slots[i].IsEmpty, $"{kind}, Feld {i}: auch nicht mit einem Klick");
            }
        }
        var chest = new BlockContainer(default, ContainerKind.Chest);
        Assert.True(chest.Insert(empty).IsEmpty, "die leere schon");
        Assert.Equal(full, Cells.Insert(new ItemStack[8], full), "auch die Speicherzelle nicht");
        Assert.True(!full.SameKind(store.Pack(ItemIds.HidePouch, [S(ItemIds.Bread), default, default, default])), "zwei volle sind nie dasselbe, auch mit gleichem Inhalt");
    }

    [Test]
    public static void RestrictedBagsTakeOnlyTheirs()
    {
        var ore = new[] { ItemIds.StoneChunk, ItemIds.CopperNugget, ItemIds.Coal, Metals.Ingot(Metal.Copper), BlockIds.Stone, ItemIds.IronOreChunk, ItemIds.Galena, ItemIds.Sulfur, ItemIds.LeadIngot, ItemIds.SwarfSteel };
        var ammo = new[] { ItemIds.FlintArrow, ItemIds.SteelArrow, ItemIds.IronBolt };
        var tools = new[] { ItemIds.FlintAxe, Metals.Tool(Metal.Steel, MetalTool.Pickaxe), ItemIds.GunFile, ItemIds.Smoker };
        var herbs = new[] { ItemIds.WheatSeeds, ItemIds.FlaxSeeds, BlockIds.Sapling };
        var other = new[] { ItemIds.Bread, ItemIds.Stick, BlockIds.Planks, ItemIds.Basket };
        foreach (var (use, own) in new[] { (BagUse.Ore, ore), (BagUse.Ammo, ammo), (BagUse.Tools, tools), (BagUse.Herbs, herbs) })
        {
            foreach (ushort id in own) Assert.True(Bags.Fits(use, id), $"{use} nimmt {ItemRegistry.Get(id).Name}");
            foreach (ushort id in ore.Concat(ammo).Concat(tools).Concat(herbs).Concat(other).Except(own)) Assert.True(!Bags.Fits(use, id), $"{use} nimmt kein {ItemRegistry.Get(id).Name}");
            var bag = Bags.All.First(b => b.Use == use);
            var standing = new BlockContainer(default, bag);
            Assert.True(standing.Slots.Length == bag.Slots && standing.CanInsert(S(own[0])) && !standing.CanInsert(S(ItemIds.Bread)), $"{bag.Name}: am Boden dieselbe Regel");
        }
    }

    [Test]
    public static void ANumberIsNeverReadAsSomethingElse()
    {
        // Die Nummer steht dort, wo Mahlzeiten ihre Zutaten und Werkzeuge ihre Form haben
        foreach (var bag in Bags.All)
        foreach (int extra in new[] { 1, 77, 0x01020304, int.MaxValue })
        {
            var full = new ItemStack(bag.Id, 1, bag.Slots, extra);
            string text = ItemRegistry.Describe(full);
            Assert.True(text.StartsWith(bag.Name, StringComparison.Ordinal) && text.Contains($"{bag.Slots} von {bag.Slots}"), $"Text: {text}");
            Assert.True(!Hunting.IsCrossbow(bag.Id) && FishItems.Leftover(full).IsEmpty && IceCream.Remainder(full).IsEmpty && !Farming.Blends(bag.Id) && ItemRegistry.Tool(full) is null,
                $"{bag.Name}: weder Waffe noch Essen noch Werkzeug");
            Assert.True(HeldLook.Extra(full) == 0 && !Heat.CarriesHeat(bag.Id) && !GunState.Has(bag.Id) && !GunWood.Carries(bag.Id) && !Wrapping.Fits(full) && !Wrapping.Is(bag.Id),
                $"{bag.Name}: weder Glut noch Umbau noch Holzart noch Wachstuch");
            Assert.True(ItemRegistry.Get(bag.Id) is { Durability: 0, Food: null }, $"{bag.Name}: weder Haltbarkeit noch Nährwert");
        }
    }

    [Test]
    public static void NumbersAreFreedAndNotReusedAtOnce()
    {
        var store = new BagStore();
        Assert.True(store.Pack(ItemIds.Basket, new ItemStack[3]) == S(ItemIds.Basket) && store.Count == 0, "eine leere braucht keine Nummer");
        var a = store.Pack(ItemIds.Basket, [S(ItemIds.Bread), default, default]);
        var b = store.Pack(ItemIds.Basket, [S(ItemIds.Bread), default, default]);
        Assert.True(a.Extra != b.Extra && a.Data == 1, "jede ihre eigene");
        Assert.Equal(S(ItemIds.Bread), store.Unpack(a)[0], "ausgepackt");
        Assert.True(store.Unpack(a).All(s => s.IsEmpty) && store.Count == 1, "zweimal auspacken gibt nichts doppelt");
        var c = store.Pack(ItemIds.Basket, [S(ItemIds.Stick), default, default]);
        Assert.True(c.Extra != a.Extra, "eine alte Nummer zeigt nicht auf fremden Inhalt");
        store.Inside(b)![0] = ItemStack.Empty;
        Assert.True(store.Counted(b) == S(ItemIds.Basket) && store.Count == 1, "leer geworden: Nummer frei");
        store.KeepOnly(new HashSet<int>());
        Assert.Equal(0, store.Count, "alle Nummern frei");
    }
}
