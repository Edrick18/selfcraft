using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die Stapelgrößen (<see cref="StackSizes"/>): Jedes Ding hat seine Zeile, kein Vorgang verlangt oder gibt in einem Feld mehr, als hineinpasst, und der Brennstoff
/// reicht. Stapel aus alten Welten, die größer sind, bleiben ganz und wachsen nur nicht mehr.
/// </summary>
public static class StackSizeTests
{
    private const ushort Wood = ItemIds.Firewood;

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static string N(ushort id) => ItemRegistry.Exists(id) ? ItemRegistry.Get(id).Name : id.ToString();

    // ---------------- Tabelle ----------------

    [Test]
    public static void EveryThingHasARowOfItsOwn()
    {
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        var missing = new List<string>();
        foreach (var d in ItemRegistry.All)
        {
            if (StackSizes.Lists(d.Id) || d.Tool is not null || d.Armor is not null || d.Shield is not null || d.Part is not null || d.Charge != 0 || d.Heal is { Uses: > 1 }) continue; // stapelt sich nie
            // Von den Blöcken nur, was arbeitet, etwas fasst, Strom führt oder essbar ist, und ab der Pilzzucht alles, was kein voller Würfel ist: Erde, Stein und Treppen bleiben ohne Zeile bei 64
            if (d.IsBlock && !(listed.Contains(d.Id) && (ContainerRules.KindOf(d.Id) != ContainerKind.None || Electrics.Is(d.Id) || d.IsFood || d.Id >= BlockIds.ShroomFarmFrom && !BlockRegistry.Get(d.Id).Opaque))) continue;
            missing.Add($"{d.Name} ({d.Id})");
        }
        Assert.True(missing.Count == 0, $"Diese Dinge fehlen in der Tabelle der Stapelgrößen, je in ihre Zeile von StackSizes.Rows oder, wenn sie 64 behalten sollen, in StackSizes.Whole: {string.Join(", ", missing)}");
        foreach (var (size, items) in StackSizes.Rows)
        {
            Assert.True(size is 1 or 2 or 4 or 5 or 8 or 16 or 32, $"{size} ist keine der Größen"); // 5: leere Eimer wie in Vintage Story
            foreach (ushort id in items) Assert.True(ItemRegistry.Exists(id) && ItemRegistry.MaxStack(id) <= size, $"{N(id)}: {ItemRegistry.MaxStack(id)} statt {size}");
        }
        foreach (var d in ItemRegistry.All) Assert.True(d.MaxStack is >= 1 and <= ItemStack.MaxStack, $"{d.Name}: {d.MaxStack}");
    }

    [Test]
    public static void SizesFollowTheModel()
    {
        (ushort Item, int Size)[] want =
        [
            (Wood, 32), (ItemIds.Stick, 64), (ItemIds.Board0, 64), (BlockIds.Planks, 32), (BlockIds.Log, 16), (ItemIds.CopperIngot, 16), (Metals.Ingot(Metal.Steel), 16), (ItemIds.CopperPlate, 8), (ItemIds.Gear, 8),
            (ItemIds.SteelRod, 16), (ItemIds.Rope, 16), (ItemIds.Cordage, 32), (ItemIds.Linen, 32), (ItemIds.Leather, 64), (ItemIds.Hide, 32), (ItemIds.Honeycomb, 8), (ItemIds.Beeswax, 32), (ItemIds.Sail, 4),
            (BlockIds.Vessel, 4), (BlockIds.Barrel, 1), (BlockIds.Anvil, 1), (BlockIds.Millstone, 1), (BlockIds.Axle, 16), (BlockIds.AngledGear, 8), (BlockIds.OilLamp, 8), (ItemIds.PeatPiece, 32),
            (ItemIds.Resin, 32), (ItemIds.Coal, 64), (ItemIds.Charcoal, 64), (ItemIds.Flour, 64), (ItemIds.Wheat, 64), (ItemIds.Brick, 64), (ItemIds.CopperNugget, 64), (BlockIds.Stone, 64), (BlockIds.Dirt, 64),
            (BlockIds.Chest, 64), (BlockIds.ElectricMotor, 2), (BlockIds.SteamEngine, 1), (ItemIds.ControlBoard, 16), (ItemIds.Chip, 64), (ItemIds.FlintAxe, 1),
            (ItemIds.Berries, 64), (ItemIds.Cranberries, 64), (ItemIds.CactusFig, 64), (ItemIds.BushCuttings, 64), (Mushrooms.All[^1].Id, 64), (ItemIds.Spawn, 16), (ItemIds.SpawnCrock, 1), (ItemIds.GrowBag, 8),
            (ItemIds.GrowBagLive, 1), (BlockIds.ShroomBox, 64), (BlockIds.StrawBed0, 64), (BlockIds.WattleFence, 64), (BlockIds.BoardFence, 64), (BlockIds.FenceGate, 64), (BlockIds.IronGate, 64),
        ];
        foreach (var (item, size) in want) Assert.Equal(size, ItemRegistry.MaxStack(item), N(item));
        // Ein gesetzter Block hat in jeder Richtung und jedem Zustand die Zahl seines Gegenstands
        var wrong = new List<string>();
        foreach (var d in ItemRegistry.All.Where(d => d.IsBlock))
            if (BlockRegistry.Get(d.Id).Drop is var drop && drop != d.Id && ItemRegistry.Exists(drop) && ItemRegistry.Get(drop).Name == d.Name && ItemRegistry.MaxStack(drop) != d.MaxStack)
                wrong.Add($"{d.Name} ({d.Id}): {d.MaxStack} statt {ItemRegistry.MaxStack(drop)} wie sein Gegenstand ({drop})");
        Assert.Equal("", string.Join(", ", wrong), "Blöcke mit einer anderen Zahl als ihr Gegenstand");
    }

    // ---------------- Rezepte und Vorgänge ----------------

    [Test]
    public static void NothingNeedsOrGivesMoreThanAFieldHolds()
    {
        var wrong = new SortedSet<string>();
        void Fits(string where, ushort id, int count, string how)
        {
            if (id != 0 && count > ItemRegistry.MaxStack(id)) wrong.Add($"{where} {how} {count} {N(id)}, ein Feld fasst {ItemRegistry.MaxStack(id)}");
        }
        foreach (var r in Recipes.All)
        {
            string where = $"Rezept {r.Id} ({N(r.Output.Id)})";
            Fits(where, r.Output.Id, r.Output.Count, "gibt");
            for (int i = 0; i < r.Inputs.Length; i++)
                if (r.Amount(i) > 1)
                    foreach (var d in ItemRegistry.All) if (r.Amount(i) > d.MaxStack && r.Takes(i, d.Id)) Fits(where, d.Id, r.Amount(i), "braucht");
        }
        foreach (var p in ItemCatalog.Processes())
        {
            string where = $"{p.StationName} ({N(p.Output)})";
            // Bier misst die Destille in Litern, und das Metall eines großen Gusses verteilt sich auf die Felder des Tiegels
            int fields = p.Station == ContainerKind.Casting ? Casting.ContentSlots : 1;
            // Nur beim Tonformen darf es mehr sein: Der Ton geht wie in Vintage Story Klumpen für Klumpen aus der Hand und lässt sich mitten in der Arbeit nachlegen
            if (p.Input != 0 && Drinks.ByCup(p.Input) is null && p.Station != ContainerKind.ClayForming) Fits(where, p.Input, (p.InputCount + fields - 1) / fields, "braucht");
            Fits(where, p.Output, p.OutputCount, "gibt");
            Fits(where, p.Extra, p.ExtraCount, "gibt dazu");
        }
        foreach (var r in Forging.All)
        {
            Fits($"Amboss ({N(r.Output.Id)})", r.Output.Id, r.Output.Count, "gibt");
            Fits($"Amboss ({N(r.Output.Id)})", Metals.Ingot(r.Metal), r.Ingots, "braucht");
        }
        foreach (var r in Mechanics.Recipes)
        {
            Fits($"{r.Machine}", r.Input, r.InputCount, "braucht");
            Fits($"{r.Machine}", r.Output, r.OutputCount, "gibt");
            Fits($"{r.Machine}", r.Extra, r.ExtraCount, "gibt dazu");
        }
        foreach (var r in Rolling.Recipes)
        {
            Fits("Walzwerk", Metals.Ingot(r.Metal), r.InputCount, "braucht");
            Fits("Walzwerk", r.Output, r.OutputCount, "gibt");
        }
        foreach (var j in Machining.All)
        {
            Fits($"Werkzeugmaschine ({j.Name})", j.Output, j.Count, "gibt");
            foreach (var (item, count) in j.Parts.Append((j.Blank, j.BlankCount)))
                foreach (var d in ItemRegistry.All) if (count > d.MaxStack && Recipes.Accepts(item, d.Id)) Fits($"Werkzeugmaschine ({j.Name})", d.Id, count, "braucht");
        }
        foreach (var r in Workpieces.All) Fits("Werkstück am Boden", r.Output.Id, r.Output.Count, "gibt");
        foreach (var d in ItemRegistry.All.Where(d => FireRules.KilnBatch(d.Id) > 1)) Fits("Brenngrube", d.Id, FireRules.KilnBatch(d.Id), "brennt");
        // Fass: Feste Zutaten gehen auch in kleinen Mengen, eine Flüssigkeit wird nur ganz verwandelt; ein Eimer voll muss immer gehen
        foreach (var r in Barrels.All)
        {
            string where = $"Fass ({N(r.Output)})";
            Fits(where, r.OutItem, r.OutPerLiter, "gibt");
            if (r.Item == 0) continue;
            int room = ContainerRules.SlotLimit(ContainerKind.Barrel, r.Item, Barrels.InputSlot), liters = r.OutItem == 0 ? Barrels.BucketLiters : 1;
            if (r.Need(liters) > room) wrong.Add($"{where} braucht für {liters} l {r.Need(liters)} {N(r.Item)}, das Feld fasst {room}");
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    /// <summary>Der Lehmbackofen braucht mehr Feuerton, als in einem Feld liegt. Ist das erste leer, geht es mit dem zweiten in der Hand weiter, und es kostet genau so viel, wie dasteht.</summary>
    [Test]
    public static void TheClayOvenTakesItsClayFromTwoFields()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var oven = Workpieces.Making(BlockIds.ClayOven).Single();
        int most = ItemRegistry.MaxStack(ItemIds.FireClay);
        Assert.True(oven.Cost > most && oven.Cost < 2 * most, $"{oven.Cost} Feuerton, {most} in einem Feld");
        var ground = g.Feet.Offset(2, -1, 0);
        var spot = ground.Offset(0, 1, 0);
        g.Server.SetBlocks((ground, BlockIds.Granite), (spot, BlockIds.Air), (spot.Offset(0, 1, 0), BlockIds.Air));
        g.Set(0, S(ItemIds.FireClay, most));
        g.Set(1, S(ItemIds.FireClay, oven.Cost - most));
        g.A.SelectSlot(0);
        g.Wait(() => g.Block(ground) == BlockIds.Granite && g.Block(spot) == BlockIds.Air, "Unterlage");
        g.A.UseBlock(ground);
        g.Wait(() => g.A.Workpieces.ContainsKey(spot), "Feuerton liegt am Boden");
        g.A.WorkAction(spot, WorkActionKind.Select, oven.Id);
        g.Wait(() => g.A.Workpieces.GetValueOrDefault(spot)?.Recipe == oven.Id, "Lehmbackofen gewählt");
        (int X, int Y)[] Open(int layer) => g.A.Workpieces.TryGetValue(spot, out var w) ? [.. Enumerable.Range(0, 256).Select(i => (X: i % 16, Y: i / 16)).Where(c => oven.At(c.X, c.Y, layer) && !w.At(c.X, c.Y, layer))] : [];
        bool second = false;
        for (int l = 0; l < oven.Layers; l++)
        {
            foreach (var (x, y) in Open(l)) g.A.WorkAction(spot, WorkActionKind.Add, x, y, l, 1);
            g.Wait(() => Open(l).Length == 0 || !second && g.A.Inventory[0].IsEmpty, $"Schicht {l}");
            if (Open(l).Length == 0) continue;
            second = true;
            g.A.SelectSlot(1);
            g.Idle(150);
            foreach (var (x, y) in Open(l)) g.A.WorkAction(spot, WorkActionKind.Add, x, y, l, 1);
            g.Wait(() => Open(l).Length == 0, $"Schicht {l} mit dem zweiten Feld");
        }
        g.Wait(() => !g.A.Workpieces.ContainsKey(spot) && g.A.Inventory.CountOf(BlockIds.ClayOven) == 1, "der Ofen ist fertig");
        Assert.True(second && g.A.Inventory.CountOf(ItemIds.FireClay) == 0, $"aus zwei Feldern, übrig sind {g.A.Inventory.CountOf(ItemIds.FireClay)}");
    }

    /// <summary>Alles, was auf Holz gart, wird mit einem vollen Brennstofffeld fertig, wie vorher.</summary>
    [Test]
    public static void AFullFieldOfFirewoodOutlastsEveryMeal()
    {
        double burns = FireRules.FuelSeconds(Wood) * ItemRegistry.MaxStack(Wood);
        double heat = Heat.FuelTemperature(Wood);
        foreach (var d in ItemRegistry.All)
            if (Cooking.Single(d.Id) is { Output: not 0 } single && single.MeltPoint <= heat)
            {
                int pieces = System.Math.Min(d.MaxStack / Cooking.InputPer(d.Id), ItemRegistry.MaxStack(single.Output));
                Assert.True(pieces * Cooking.PieceSeconds(d.Id, heat) < burns, $"{pieces} {d.Name}: {pieces * Cooking.PieceSeconds(d.Id, heat):0} s, das Holz brennt {burns:0} s");
            }
        Assert.True(Distilling.KettleLiters * Distilling.SecondsPerLiter < burns, "ein voller Kessel Bier");
    }

    /// <summary>Honigwaben stapeln sich zu acht, das Fass nimmt trotzdem genug für einen Eimer; heraus kommt je Klick höchstens ein gewöhnlicher Stapel.</summary>
    [Test]
    public static void TheBarrelTakesEnoughCombsForABucket()
    {
        var c = new BlockContainer(default, ContainerKind.Barrel);
        int most = ItemRegistry.MaxStack(ItemIds.Honeycomb), room = Barrels.InputRoom(ItemIds.Honeycomb), laid = 0;
        Assert.True(room == ItemStack.MaxStack && Barrels.InputRoom(ItemIds.OakBark) == ItemRegistry.MaxStack(ItemIds.OakBark) && Barrels.InputRoom(ItemIds.Hide) == ItemRegistry.MaxStack(ItemIds.Hide), "nur Waben");
        for (int i = 0; i < 12; i++)
        {
            var cursor = S(ItemIds.Honeycomb, most);
            c.Click(Barrels.InputSlot, ref cursor, false);
            laid += most - cursor.Count;
        }
        Assert.True(laid == room && c.Slots[Barrels.InputSlot].Count == room, $"{laid} Waben im Fass");
        foreach (var other in (ItemStack[])[S(ItemIds.OakBark, 3), S(ItemIds.Honeycomb, most)])
        {
            var cursor = other;
            c.Click(Barrels.InputSlot, ref cursor, false);
            Assert.True(cursor == other && c.Slots[Barrels.InputSlot].Count == room, "getauscht wird nicht, sonst wären alle auf einmal in der Hand");
        }
        ItemStack hand = default;
        c.Click(Barrels.InputSlot, ref hand, false);
        Assert.True(hand.Count == most && c.Slots[Barrels.InputSlot].Count == room - most, "ein Stapel heraus");
        hand = default;
        c.Click(Barrels.InputSlot, ref hand, true);
        Assert.True(hand.Count == most / 2 && c.Slots[Barrels.InputSlot].Count == room - most - most / 2, "rechts ein halber");
    }

    // ---------------- Alte Stapel, die größer sind ----------------

    [Test]
    public static void OldStacksMoveWholeAndNeverGrow()
    {
        // Nehmen, ablegen, tauschen, teilen
        ItemStack slot = S(Wood, 64), cursor = default;
        Inventory.Click(ref slot, ref cursor, false);
        Assert.True(slot.IsEmpty && cursor == S(Wood, 64), "ganz am Mauszeiger");
        Inventory.Click(ref slot, ref cursor, false);
        Assert.True(slot == S(Wood, 64) && cursor.IsEmpty, "ganz abgelegt");
        cursor = S(Wood, 5);
        Inventory.Click(ref slot, ref cursor, true);
        Assert.True(slot.Count == 64 && cursor.Count == 5, "wächst nicht");
        cursor = S(ItemIds.Flint, 3);
        Inventory.Click(ref slot, ref cursor, false);
        Assert.True(slot == S(ItemIds.Flint, 3) && cursor == S(Wood, 64), "getauscht");
        slot = S(Wood, 64);
        cursor = default;
        Inventory.Click(ref slot, ref cursor, true);
        Assert.True(slot.Count == 32 && cursor.Count == 32, "geteilt");

        // Im Gepäck und in jedem Behälter durcheinander geklickt: Es wird nie mehr und nie weniger, und was zu groß ist, wächst nicht
        var rng = new Random(77);
        ushort[] kinds = [Wood, ItemIds.CopperIngot, ItemIds.Flint, ItemIds.Honeycomb];
        foreach (var kind in (ContainerKind[])[ContainerKind.None, ContainerKind.Chest, ContainerKind.Campfire, ContainerKind.Barrel, ContainerKind.Hopper, ContainerKind.SteamBoiler, ContainerKind.Smelter])
        {
            var c = kind == ContainerKind.None ? null : new BlockContainer(default, kind);
            var inv = new Inventory();
            for (int i = 0; i < 4; i++) inv.SetSlot(i, S(kinds[i], 64));
            cursor = default;
            int Total(ushort id) => (cursor.Id == id ? cursor.Count : 0) + inv.CountOf(id) + (c?.Slots.Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count) ?? 0);
            for (int step = 0; step < 3000; step++)
            {
                bool right = rng.Next(3) == 0, inside = c is not null && rng.Next(2) == 0;
                int at = rng.Next(inside ? c!.Slots.Length : 10);
                var (before, held) = (inside ? c!.Slots[at] : inv[at], cursor);
                if (inside) c!.Click(at, ref cursor, right);
                else Inventory.Click(ref inv.SlotRef(at), ref cursor, right);
                var after = inside ? c!.Slots[at] : inv[at];
                Assert.True(kinds.All(id => Total(id) == 64), $"{kind}, Schritt {step}: {string.Join(" ", kinds.Select(Total))}");
                int most = System.Math.Max(System.Math.Max(before.Count, held.Count), inside && kind == ContainerKind.Barrel ? 64 : ItemRegistry.MaxStack(after.Id)); // zwei gleiche dürfen tauschen
                if (!after.IsEmpty && before.SameKind(after)) Assert.True(after.Count <= most, $"{kind}, Schritt {step}: {before.Count} und {held.Count} wurden {after.Count} {N(after.Id)}");
            }
        }

        // Dazulegen geht am vollen Feld vorbei, einlegen von Maschinen auch
        var pack = new Inventory();
        pack.SetSlot(0, S(Wood, 64));
        Assert.True(pack.Add(S(Wood, 40)) == 0 && pack[0].Count == 64 && pack[1].Count == 32 && pack[2].Count == 8, "auf neue Felder");
        Assert.True(pack.CanFit(S(Wood)) && pack.RoomFor(S(Wood), 1000) == 24 + 7 * 32, $"Platz: {pack.RoomFor(S(Wood), 1000)}");
        var chest = new BlockContainer(default, ContainerKind.Chest);
        chest.Slots[0] = S(Wood, 64);
        var rest = chest.Insert(S(Wood, 64));
        Assert.True(rest.IsEmpty && chest.Slots[0].Count == 64 && chest.Slots[1].Count == 32 && chest.Slots[2].Count == 32, "die Truhe auch");
    }

    [Test]
    public static void OldStacksSurviveSavingAndLoading()
    {
        var inv = new Inventory();
        inv.SetSlot(3, S(Wood, 64));
        inv.SetSlot(4, S(BlockIds.Barrel, 12));
        var data = PlayerData.From(default, 0, 0, inv, new Vitals(new WorldSettings()));
        data.OffHand = new PlayerData.SlotData { Id = ItemIds.CopperIngot, Count = 64 };
        var again = new Inventory();
        Assert.True(data.ApplyTo(again, new Vitals(new WorldSettings())).Count == 0 && again[3] == S(Wood, 64) && again[4] == S(BlockIds.Barrel, 12) && again.CountOf(Wood) == 64, "liegt wie vorher");
        Assert.Equal(S(ItemIds.CopperIngot, 64), data.LoadOffHand(), "Nebenhand");
    }

    [Test]
    public static void OldStacksAtTheLiveServer()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket);
        int All(params BlockPos[] at) => g.Everywhere(Wood, at);
        // Umschalt-Klick: in passende Stapel aufgeteilt
        g.Set(0, S(Wood, 64));
        g.Click(0, 2);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.A.Inventory[Inventory.FirstContent] == S(Wood, 32), "in der Tasche aufgeteilt");
        Assert.Equal(64, All(), "Umschalt-Klick");
        // Aus der Truhe und hinein
        var chest = g.Feet.Offset(0, 0, 3);
        g.Server.SetBlocks((chest, BlockIds.Chest));
        g.Wait(() => g.Block(chest) == BlockIds.Chest, "Truhe steht");
        g.Fresh();
        g.Server.PutInContainerForTest(chest, 0, S(Wood, 64));
        g.A.SelectSlot(8);
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container is { Kind: ContainerKind.Chest }, "Truhe offen");
        g.A.ClickSlot(SlotArea.Container, 0, 0);
        g.Wait(() => g.A.Cursor == S(Wood, 64), "am Mauszeiger");
        g.A.ClickSlot(SlotArea.Container, 5, 0);
        g.Wait(() => g.A.Cursor.IsEmpty, "wieder abgelegt");
        Assert.Equal(S(Wood, 64), g.Server.ContainerSlotsForTest(chest)[5], "ganz im anderen Feld");
        g.A.ClickSlot(SlotArea.Container, 5, 2);
        g.Wait(() => g.A.Inventory.CountOf(Wood) == 64, "Umschalt-Klick ins Gepäck");
        Assert.True(g.A.Inventory.Snapshot().All(s => s.Id != Wood || s.Count <= 32) && All(chest) == 64, "aufgeteilt, nichts fehlt");
        g.Fresh();
        g.Set(0, S(Wood, 64));
        g.Click(0, 2);
        g.Wait(() => g.A.Inventory.CountOf(Wood) == 0, "Umschalt-Klick in die Truhe");
        Assert.Equal(64, All(chest), "alles in der Truhe");
        g.A.CloseInventory();
        // Der ganze Stapel fliegt und kommt zurück
        g.Fresh();
        g.Server.PutInContainerForTest(chest, 0, default);
        g.Server.PutInContainerForTest(chest, 1, default);
        g.Server.PutInContainerForTest(chest, 2, default);
        g.Set(0, S(Wood, 64));
        g.A.SelectSlot(0);
        g.A.Drop(true);
        g.Wait(() => g.A.Inventory[0].IsEmpty, "geworfen");
        Assert.Equal(64, All(), "ganz geworfen");
        g.Fresh(); // nur das Gepäck; das Geworfene liegt noch
        // Tod: alles liegt da
        g.Server.ChangeRuleForTest("tod", (int)DeathPenalty.DropAll);
        g.Set(0, S(ItemIds.CopperIngot, 64));
        g.Set(1, S(BlockIds.Barrel, 5));
        int ingots = g.Everywhere(ItemIds.CopperIngot), barrels = g.Everywhere(BlockIds.Barrel);
        g.Server.HurtPlayerForTest("Anna", 1000);
        g.Wait(() => g.A.IsDead && g.A.Inventory[0].IsEmpty, "tot");
        Assert.True(ingots == 64 && g.Everywhere(ItemIds.CopperIngot) == 64 && barrels == 5 && g.Everywhere(BlockIds.Barrel) == 5, $"liegt alles da: {g.Everywhere(ItemIds.CopperIngot)} Barren, {g.Everywhere(BlockIds.Barrel)} Fässer");
        g.A.Respawn();
        g.Wait(() => !g.A.IsDead && g.A.Inventory.CountOf(ItemIds.CopperIngot) == 64 && g.A.Inventory.CountOf(BlockIds.Barrel) == 5, "wieder aufgesammelt");
        Assert.True(g.A.Inventory.Snapshot().All(s => s.IsEmpty || s.Count <= ItemRegistry.MaxStack(s.Id)), "in passenden Stapeln");
    }

    [Test]
    public static void TheCartGivesBackOldStacks()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Set(0, S(ItemIds.Cart));
        g.A.SelectSlot(0);
        g.Idle(150);
        g.A.UseBlock(g.Feet.Offset(1, -1, 1));
        g.Wait(() => g.A.Entities.Values.Any(e => e.Kind == EntityKind.Cart), "Karren steht");
        int cart = g.A.Entities.Values.First(e => e.Kind == EntityKind.Cart).Id;
        var chest = g.Feet.Offset(2, 0, -1);
        g.Server.SetBlocks((chest, BlockIds.Chest));
        g.Wait(() => g.Block(chest) == BlockIds.Chest, "Truhe steht");
        g.Server.PutInContainerForTest(chest, 0, S(Wood, 64));
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container is { Kind: ContainerKind.Chest } c && c.Slots[0].Count == 64, "Truhe offen");
        g.A.OpenBeside(default, cart);
        g.Wait(() => g.A.Sides[0]?.Kind == ContainerKind.Cart, "Ladefläche daneben");
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.Take);
        g.A.ClickSlot(SideWindows.Area(0), 2, SlotButton.Take);
        g.Wait(() => g.A.Sides[0]!.Slots[2] == S(Wood, 64) && g.A.Container!.Slots[0].IsEmpty, "ganz umgeladen");
        g.A.ClickSlot(SideWindows.Area(0), 2, SlotButton.Quick);
        g.Wait(() => g.A.Sides[0]!.Slots[2].IsEmpty && g.A.Inventory.CountOf(Wood) == 64, "ganz entladen");
        Assert.True(g.A.Inventory.Snapshot().All(s => s.Id != Wood || s.Count <= 32), "in passenden Stapeln");
    }

    [Test]
    public static void GrabberBeltHopperAndStoreCarryOldStacks()
    {
        using var g = new SleepWorkTests.Game();
        const int Many = 48;
        // Trichter über einer Truhe
        var hopper = g.P(8, 1, -4);
        g.Build((hopper, BlockIds.Hopper), (hopper.Offset(0, -1, 0), BlockIds.Chest));
        // Greifer von Truhe zu Truhe
        var from = g.P(3, 5, -2);
        var grabber = from.Offset(1, 0, 0);
        g.Build((from, BlockIds.Chest), (grabber, (ushort)(BlockIds.Grabber + 1)), (from.Offset(2, 0, 0), BlockIds.Chest), (grabber.Offset(0, 1, 0), PowerNet.Gear(3, 4)),
            (grabber.Offset(0, 1, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
        // Band in eine Truhe
        var b = g.P(3, 5, 4);
        var roller = b.Offset(2, 0, 0);
        g.Build((roller.Offset(0, 0, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)), (b, (ushort)(BlockIds.Conveyor + 1)), (b.Offset(1, 0, 0), (ushort)(BlockIds.Conveyor + 1)),
            (roller, (ushort)(BlockIds.BeltRoller + 1)), (b.Offset(3, 0, 0), BlockIds.Chest));
        // Lager: Annahmetruhe, Lagertruhe, Ausgabetruhe am Brett
        var board = g.P(8, 0, 4);
        var (stock, input, output) = (board.Offset(1, 0, 0), board.Offset(-1, 0, 0), board.Offset(1, 1, 0));
        g.Build((stock, BlockIds.Chest), (input, BlockIds.InputChest), (output, BlockIds.OutputChest), (board, BlockIds.Terminal3));
        g.Wait(() => g.Server.PowerAt(roller).Supply > 0 && g.Server.PowerAt(grabber).Supply > 0, "Kraft da");
        g.Put(hopper, 0, Wood, Many);
        g.Put(from, 0, Wood, Many);
        g.Server.DropItemForTest(b.Center + new Vec3d(0, 0.6, 0), S(Wood, Many));
        g.Put(input, 0, Wood, Many);
        g.Put(stock, 3, ItemIds.CopperIngot, 64);
        g.Server.SetContainerSettingForTest(output, ItemIds.CopperIngot, 40);
        BlockPos[] ends = [hopper.Offset(0, -1, 0), from.Offset(2, 0, 0), b.Offset(3, 0, 0), stock];
        g.Server.HoldForTest(() =>
        {
            for (int i = 0; i < 20 * 240 && (ends.Any(c => g.Count(c, Wood) < Many) || g.Count(output, ItemIds.CopperIngot) < 40); i++) g.Server.StepForTest();
        });
        Assert.True(ends.All(c => g.Count(c, Wood) == Many), $"Trichter, Greifer, Band, Annahmetruhe: {string.Join(" ", ends.Select(c => g.Count(c, Wood)))}");
        Assert.True(g.Count(output, ItemIds.CopperIngot) == 40 && g.Count(stock, ItemIds.CopperIngot) == 24, $"Ausgabetruhe: {g.Count(output, ItemIds.CopperIngot)} und {g.Count(stock, ItemIds.CopperIngot)}");
        Assert.True(ends.Append(output).All(c => g.Slots(c).Where((s, i) => c != stock || i != 3).All(s => s.IsEmpty || s.Count <= ItemRegistry.MaxStack(s.Id))), "überall in passenden Stapeln");
        // Zu viel im Lager zählt und lässt sich ganz holen
        g.Server.PutInContainerForTest(stock, 3, S(ItemIds.CopperIngot, 64));
        Assert.True(g.Server.StoredForTest(board, ItemIds.CopperIngot) >= 64, "das Lager kennt den ganzen Stapel");
        Assert.Equal(0, g.Server.StoreForTest(board, S(Wood, 64)), "ein großer Stapel geht ganz hinein");
    }

    // ---------------- Beute ----------------

    [Test]
    public static void LootLosesNothingToTheSmallerStacks()
    {
        foreach (var epoch in RuinChests.Epochs)
        foreach (bool rich in new[] { false, true })
        {
            int most = Loot.Table(epoch, rich).Max(e => (e.Max + ItemRegistry.MaxStack(e.Item) - 1) / ItemRegistry.MaxStack(e.Item) + (e.Also?.Count ?? 0));
            Assert.True(Loot.Rolls(epoch, rich).Max * most <= Loot.Slots, $"{epoch}, {(rich ? "reich" : "gewöhnlich")}: Auch der volle Wurf hat Platz");
            for (int i = 0; i < 200; i++)
                foreach (var s in Loot.Fill(epoch, rich, 99, new BlockPos(i * 31, 70, i * 17)))
                    Assert.True(s.IsEmpty || s.Count <= ItemRegistry.MaxStack(s.Id), $"{epoch}: {s.Count} {N(s.Id)} in einem Feld");
        }
    }
}
