using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Fenster wie im Vorbild Vintage Story am laufenden Server: Mausrad, Zahlentasten, Wegwerfen und mehrere Behälter zugleich. Nichts geht verloren,
/// nichts verdoppelt sich, und kein Klick trifft ein falsches Fenster.
/// </summary>
public static class WindowServerTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private const int B0 = Inventory.FirstBag, First = Inventory.FirstContent;

    private static BlockPos Put(BagServerTests.Game g, int dx, int dz, ushort block, params ItemStack[] inside)
    {
        var pos = g.Feet.Offset(dx, 0, dz);
        g.Server.SetBlocks([(pos, block)]);
        g.Wait(() => g.Block(pos) == block, "Behälter steht");
        for (int i = 0; i < inside.Length; i++) g.Server.PutInContainerForTest(pos, i, inside[i]);
        return pos;
    }

    /// <summary>So oft gibt es jedes davon, bei Spielern, am Boden, in Taschen und in diesen Behältern; alles in einem Augenblick gezählt.</summary>
    private static int[] CountAll(BagServerTests.Game g, ushort[] ids, params BlockPos[] at)
    {
        ItemStack[] all = [];
        g.Server.HoldForTest(() => all = [.. g.Server.StacksForTest(), .. at.SelectMany(p => g.Server.ContainerSlotsForTest(p))]); // sonst wandert dazwischen ein Stapel und zählt doppelt
        return [.. ids.Select(id => all.Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count))];
    }

    private static void SameCount(int[] before, int[] now, ushort[] ids, string when)
    {
        for (int k = 0; k < ids.Length; k++) Assert.Equal(before[k], now[k], $"{when}: {ItemRegistry.Get(ids[k]).Name}");
    }

    private static ItemStack At(BagServerTests.Game g, BlockPos pos, int slot) => g.Server.ContainerSlotsForTest(pos)[slot];

    private static int SideOf(BagServerTests.Game g, BlockPos pos) => System.Array.FindIndex(g.A.Sides, c => c is not null && c.Pos == pos);

    private static int Beside(BagServerTests.Game g, BlockPos pos)
    {
        g.A.OpenBeside(pos);
        g.Wait(() => SideOf(g, pos) >= 0, "Nebenfenster offen");
        return SideOf(g, pos);
    }

    // ---------------- Rad ----------------

    [Test]
    public static void TheWheelMovesSinglePieces()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket);
        g.Set(0, S(ItemIds.Stick, 10));
        // ohne Behälter: Schnellleiste und Tasche
        g.Click(0, SlotButton.WheelOut);
        g.Wait(() => g.A.Inventory[0].Count == 9 && g.A.Inventory[First] == S(ItemIds.Stick), "eins in die Tasche");
        g.Click(First, SlotButton.WheelIn);
        g.Wait(() => g.A.Inventory[0].Count == 8 && g.A.Inventory[First].Count == 2, "noch eins in die Tasche");
        g.Click(First, SlotButton.WheelOut);
        g.Wait(() => g.A.Inventory[0].Count == 9 && g.A.Inventory[First].Count == 1, "eins zurück");
        // mit Truhe
        var chest = Put(g, 2, 0, BlockIds.Chest);
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Chest, "Truhe offen");
        g.Click(0, SlotButton.WheelOut);
        g.Wait(() => g.A.Inventory[0].Count == 8 && g.A.Container!.Slots[0] == S(ItemIds.Stick), "eins in die Truhe");
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.WheelIn);
        g.Wait(() => g.A.Container!.Slots[0].Count == 2 && g.A.Inventory[First].IsEmpty, "noch eins, zuerst aus der Tasche");
        g.Click(0, SlotButton.WheelIn);
        g.Wait(() => g.A.Inventory[0].Count == 9 && g.A.Container!.Slots[0].Count == 1, "eins aus der Truhe");
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.WheelOut);
        g.Wait(() => g.A.Inventory[0].Count == 10 && g.A.Container!.Slots[0].IsEmpty, "das letzte auch");
        // mit etwas am Mauszeiger: eins ablegen, eins aufnehmen; andere Sorten rührt das Rad nicht an
        g.Click(0);
        g.Wait(() => g.A.Cursor.Count == 10, "alles am Mauszeiger");
        g.A.ClickSlot(SlotArea.Container, 4, SlotButton.WheelIn);
        g.A.ClickSlot(SlotArea.Container, 4, SlotButton.WheelIn);
        g.A.ClickSlot(SlotArea.Grid, 1, SlotButton.WheelIn);
        g.Wait(() => g.A.Cursor.Count == 7 && g.A.Container!.Slots[4].Count == 2 && g.A.Grid[1].Count == 1, "einzeln abgelegt");
        g.A.ClickSlot(SlotArea.Container, 4, SlotButton.WheelOut);
        g.A.ClickSlot(SlotArea.Grid, 1, SlotButton.WheelOut);
        g.Wait(() => g.A.Cursor.Count == 9 && g.A.Container!.Slots[4].Count == 1 && g.A.Grid[1].IsEmpty, "einzeln aufgenommen");
        g.Set(5, S(ItemIds.Flint, 3));
        g.Click(5, SlotButton.WheelOut);
        g.Click(5, SlotButton.WheelIn);
        g.Click(B0, SlotButton.WheelOut);
        g.Click(B0, SlotButton.WheelIn);
        g.Idle();
        Assert.True(g.A.Inventory[5].Count == 3 && g.A.Cursor.Count == 9 && g.A.Inventory[B0].Id == ItemIds.Basket, "Fremdes und Taschenplätze bleiben");
        Assert.Equal(10, g.Everywhere(ItemIds.Stick, chest), "zehn Stöcke");
    }

    [Test]
    public static void TheWheelRespectsWhatASlotTakes()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Quiver);
        g.Set(0, S(ItemIds.Stick, 4));
        g.Click(0, SlotButton.WheelOut);
        g.Idle(250);
        Assert.True(g.A.Inventory[0].Count == 4, "Stöcke gehören nicht in den Köcher");
        // volle Truhe: nichts geht verloren
        var chest = Put(g, 2, 0, BlockIds.Chest, [.. Enumerable.Repeat(S(ItemIds.Flint, ItemRegistry.MaxStack(ItemIds.Flint)), ContainerRules.SlotCount(ContainerKind.Chest))]);
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container is not null, "Truhe offen");
        g.Click(0, SlotButton.WheelOut);
        g.Idle(250);
        Assert.Equal(4, g.A.Inventory[0].Count, "kein Platz, keine Bewegung");
        // eine gefüllte Tasche am Mauszeiger dreht sich nirgends hinein
        g.A.CloseInventory();
        g.Wear(1, ItemIds.Basket, S(ItemIds.Charcoal, 5));
        g.Click(B0 + 1);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "Korb am Mauszeiger");
        g.Click(3, SlotButton.WheelIn);
        g.A.ClickSlot(SlotArea.Grid, 0, SlotButton.WheelIn);
        g.Idle(250);
        Assert.True(g.A.Cursor.Id == ItemIds.Basket && g.A.Inventory[3].IsEmpty && g.A.Grid[0].IsEmpty, "bleibt am Mauszeiger");
        Assert.Equal(5, g.Server.CountForTest(ItemIds.Charcoal), "Inhalt da");
    }

    /// <summary>
    /// Rad, Zahlentaste und Q über jedem Feld vieler Stationen, mit Tiegel, Topf, Schalen, Rähmchen, Magazin und Eimer: Jedes Feld behält seine Regeln, und
    /// von allem ist nachher genau so viel da wie vorher.
    /// </summary>
    [Test]
    public static void TheWheelCountsTheSameAtEveryStation()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Server.KeepBagsForTest = true;
        Luggage.Wear(g.Server, g.A, g.Pump);
        var mag = Magazines.With(S(ItemIds.PistolMag), ItemIds.PistolCase + 1, 5);
        ItemStack[] load =
        [
            S(ItemIds.Crucible), S(ItemIds.CookingPot), S(ItemIds.Bowl, 3), S(ItemIds.HiveFrame, 4), mag, S(ItemIds.Bucket, 2), S(ItemIds.CopperNugget, 9), S(ItemIds.Charcoal, 9), S(ItemIds.Firewood, 9),
            new(ItemIds.RawMeat, 5, 100000), S(Metals.Ingot(Metal.Copper), 5), S(ItemIds.Stick, 9), S(ItemIds.IronOreChunk, 7), S(ItemIds.Coke, 6), S(ItemIds.FlintAxe),
            S(ItemRegistry.All.First(d => ArmorParts.Info(d.Id) is not null).Id),
        ];
        ushort[] ids = [.. load.Select(s => s.Id).Distinct()];
        void Fill()
        {
            for (int i = 0; i < load.Length; i++) g.Server.SetSlotForTest("Anna", First + i, load[i]);
            g.Wait(() => Enumerable.Range(0, load.Length).All(i => g.A.Inventory[First + i].Id == load[i].Id), "Gepäck gefüllt"); // dazu kann Weggeworfenes kommen, das er wieder aufhebt
        }
        Fill();
        ContainerKind[] kinds =
        [
            ContainerKind.Chest, ContainerKind.Campfire, ContainerKind.Forge, ContainerKind.Smelter, ContainerKind.Bloomery, ContainerKind.Stove, ContainerKind.Oven, ContainerKind.Mill, ContainerKind.Sawmill,
            ContainerKind.Barrel, ContainerKind.ArmorStand, ContainerKind.ElectricFurnace, ContainerKind.Fridge, ContainerKind.Trough, ContainerKind.Henbox, ContainerKind.Hopper, ContainerKind.Finery,
            ContainerKind.IceChest, ContainerKind.Lathe, ContainerKind.MillingMachine, ContainerKind.WeaponBench,
        ];
        var rng = new Random(311);
        int opened = 0;
        foreach (var kind in kinds)
        {
            var at = Put(g, 2, 0, BlockRegistry.All.First(b => ContainerRules.KindOf(b.Id) == kind).Id);
            g.A.SelectSlot(9);
            g.A.UseBlock(at);
            long until = Environment.TickCount64 + 2500;
            while (g.A.Container is null && Environment.TickCount64 < until) g.Idle(20);
            if (g.A.Container is not { } open) { g.Server.SetBlocks((at, BlockIds.Air)); continue; }
            opened++;
            int[] before = CountAll(g, ids, at);
            int size = open.Slots.Length;
            void Same(string when)
            {
                g.Idle(120);
                SameCount(before, CountAll(g, ids, at), ids, $"{open.Kind}, {when}");
            }
            for (int i = 0; i < Luggage.Size; i++) if (!g.A.Inventory[i].IsEmpty && !g.A.Inventory.IsBagSlot(i)) g.Click(i, SlotButton.WheelOut);
            Same("einzeln hinein");
            for (int i = 0; i < size; i++)
                foreach (int button in (int[])[SlotButton.WheelIn, SlotButton.WheelOut, SlotButton.Number + 2, SlotButton.WheelOut, SlotButton.Number + 2]) g.A.ClickSlot(SlotArea.Container, i, button);
            Same("jedes Feld dazu, heraus und getauscht");
            for (int n = 0; n < 80; n++)
            {
                bool there = rng.Next(3) > 0;
                int slot = there ? rng.Next(size) : rng.Next(6) == 0 ? rng.Next(4) : First + rng.Next(load.Length + 2);
                int button = rng.Next(9) switch { < 3 => SlotButton.WheelIn, < 6 => SlotButton.WheelOut, 6 => 0, 7 => 1, _ => SlotButton.Number + rng.Next(4) };
                g.A.ClickSlot(there ? SlotArea.Container : SlotArea.Inventory, slot, button);
                if (n % 40 == 39) Same("durcheinander");
            }
            for (int i = 0; i < size; i++) g.A.ClickSlot(SlotArea.Container, i, SlotButton.DropOne);
            Same("weggeworfen");
            g.A.CloseInventory();
            Same("Fenster zu");
            for (int i = 0; i < size; i++) g.Server.PutInContainerForTest(at, i, ItemStack.Empty);
            g.Server.SetBlocks((at, BlockIds.Air));
            g.Server.ClearInventoryForTest("Anna");
            Luggage.Wear(g.Server, g.A, g.Pump);
            Fill();
        }
        Console.WriteLine($"    {opened} von {kinds.Length} Fenstern geprüft");
        Assert.True(opened >= 12, $"nur {opened} Fenster gingen auf");
    }

    /// <summary>Ein Tiegel mit Inhalt bleibt im Feuer, auch vor dem Rad; aus einem Tierkörper kommt nur heraus; am Lager stimmt die Zahl.</summary>
    [Test]
    public static void TheWheelKeepsTheRulesOfVesselCarcassAndStore()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.LinenBag);
        var fire = Put(g, 2, 0, BlockIds.Campfire);
        g.A.UseBlock(fire);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Campfire, "Feuerstelle offen");
        int vessel = Enumerable.Range(0, g.A.Container!.Slots.Length).First(i => ContainerRules.ContentUnder(ContainerKind.Campfire, i) >= 0), content = ContainerRules.ContentUnder(ContainerKind.Campfire, vessel);
        g.Server.PutInContainerForTest(fire, vessel, S(ItemIds.Crucible));
        g.Server.PutInContainerForTest(fire, content, S(ItemIds.CopperNugget, 4));
        g.A.ClickSlot(SlotArea.Container, vessel, SlotButton.WheelOut);
        g.A.ClickSlot(SlotArea.Container, vessel, SlotButton.DropOne);
        g.A.ClickSlot(SlotArea.Container, vessel, SlotButton.Number + 3);
        g.A.ClickSlot(SlotArea.Container, content, SlotButton.WheelOut);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.CopperNugget) == 1, "ein Stück Kupfer heraus");
        Assert.True(At(g, fire, vessel).Id == ItemIds.Crucible && At(g, fire, content).Count == 3 && g.Everywhere(ItemIds.Crucible, fire) == 1, "der Tiegel bleibt stehen");
        for (int i = 0; i < 3; i++) g.A.ClickSlot(SlotArea.Container, content, SlotButton.WheelOut);
        g.A.ClickSlot(SlotArea.Container, vessel, SlotButton.WheelOut);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Crucible) == 1 && g.A.Inventory.CountOf(ItemIds.CopperNugget) == 4, "leer kommt er heraus");
        g.A.CloseInventory();

        // Tierkörper
        g.Fresh();
        g.Set(0, S(ItemIds.FlintKnife));
        g.Set(1, new ItemStack(ItemIds.RawMeat, 2, 100000));
        g.A.SelectSlot(0);
        g.Server.SpawnRemainsForTest(EntityKind.Carcass, EntityKind.Deer, g.A.StartPosition + new Vec3d(-1.5, 0, 0));
        ClientEntity? body = null;
        g.Wait(() => (body = g.A.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Carcass)) is not null, "Tierkörper");
        g.A.Butcher(body!.Id, false);
        g.Idle((int)(Remains.ButcherSeconds(EntityKind.Deer) * 1000) + 300);
        g.A.Butcher(body.Id, true);
        g.Wait(() => g.A.Container is { Kind: ContainerKind.Carcass }, "Ausbeute offen");
        ushort[] ids = [.. g.A.Container!.Slots.Where(s => !s.IsEmpty).Select(s => s.Id).Append(ItemIds.RawMeat).Distinct()];
        int Total(ushort id) => g.A.Inventory.CountOf(id) + (g.A.Container?.Slots.Where(s => s.Id == id).Sum(s => s.Count) ?? 0);
        int[] before = [.. ids.Select(Total)];
        for (int round = 0; round < 3; round++)
        {
            for (int i = 0; i < g.A.Container!.Slots.Length; i++)
                foreach (int button in (int[])[SlotButton.WheelOut, SlotButton.WheelIn]) g.A.ClickSlot(SlotArea.Container, i, button);
            g.Click(1, SlotButton.WheelOut);
            g.Click(1, SlotButton.WheelIn);
            g.Idle(300);
            if (g.A.Container is null) break; // alles heraus: Er ist ausgeräumt
            Assert.True(ids.Select(Total).SequenceEqual(before), "am Tierkörper gleich viel: " + string.Join(", ", ids.Select((id, k) => $"{ItemRegistry.Get(id).Name} {before[k]} → {Total(id)}")));
        }
        g.A.CloseInventory();

        // Lager
        g.Fresh();
        var board = g.Feet.Offset(0, 1, 2);
        var chest = board.Offset(1, 0, 0);
        g.Server.SetBlocks((board, BlockIds.Terminal1), (chest, BlockIds.Chest));
        g.Wait(() => g.Block(chest) == BlockIds.Chest && g.Block(board) == BlockIds.Terminal1, "Lager steht");
        g.Set(0, S(ItemIds.Flint, 6));
        g.A.SelectSlot(5);
        g.A.UseBlock(board);
        g.Wait(() => g.A.Terminal is not null, "Lagerbrett offen");
        for (int i = 0; i < 4; i++) g.Click(0, SlotButton.WheelOut);
        g.Wait(() => g.A.Inventory[0].Count == 2 && g.Server.ContainerSlotsForTest(chest).Sum(s => s.Count) == 4, "vier einzeln eingelagert");
        g.Click(0, SlotButton.WheelIn);
        g.Wait(() => g.A.Inventory[0].Count == 3 && g.Everywhere(ItemIds.Flint, chest) == 6, "eins zurück, sechs insgesamt");
    }

    // ---------------- Zahlentasten ----------------

    [Test]
    public static void NumberKeysSwapWithTheHotbar()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket);
        g.Wear(1, ItemIds.Quiver);
        g.Set(0, S(ItemIds.Stick, 10));
        g.Set(First, S(ItemIds.Flint, 3));
        g.Click(First, SlotButton.Number);
        g.Wait(() => g.A.Inventory[0] == S(ItemIds.Flint, 3) && g.A.Inventory[First] == S(ItemIds.Stick, 10), "getauscht");
        g.Click(First, SlotButton.Number + 9);
        g.Wait(() => g.A.Inventory[9] == S(ItemIds.Stick, 10) && g.A.Inventory[First].IsEmpty, "in das zehnte Feld");
        // gleiche Sorte legt sich zusammen
        g.Set(First + 1, S(ItemIds.Stick, 5));
        g.Click(First + 1, SlotButton.Number + 9);
        g.Wait(() => g.A.Inventory[First + 1].Count == 15 && g.A.Inventory[9].IsEmpty, "zusammengelegt");
        // was ein Platz nicht nimmt, bleibt, wo es ist; Taschenplätze und das Feld selbst auch
        int quiver = First + 3;
        g.Click(quiver, SlotButton.Number);
        g.Click(B0, SlotButton.Number);
        g.Click(0, SlotButton.Number);
        g.Idle();
        Assert.True(g.A.Inventory[0] == S(ItemIds.Flint, 3) && g.A.Inventory[quiver].IsEmpty && g.A.Inventory[B0].Id == ItemIds.Basket, "nichts bewegt");
        // Truhe
        var chest = Put(g, 2, 0, BlockIds.Chest, S(ItemIds.Charcoal, 8));
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container is not null, "Truhe offen");
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.Number);
        g.Wait(() => g.A.Inventory[0] == S(ItemIds.Charcoal, 8) && g.A.Container!.Slots[0] == S(ItemIds.Flint, 3), "mit der Truhe getauscht");
        Assert.True(g.Everywhere(ItemIds.Flint, chest) == 3 && g.Everywhere(ItemIds.Charcoal, chest) == 8 && g.Everywhere(ItemIds.Stick, chest) == 15, "alles einmal da");
        // was am Mauszeiger hängt, stört nicht
        g.Click(0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Charcoal, "Kohle am Mauszeiger");
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.Number + 4);
        g.Wait(() => g.A.Inventory[4] == S(ItemIds.Flint, 3) && g.A.Cursor == S(ItemIds.Charcoal, 8), "der Mauszeiger behält seines");
    }

    [Test]
    public static void ANumberKeyOverTheResultCraftsIntoThatSlot()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Set(0, S(ItemIds.FlaxFibers, 5));
        g.A.FillRecipe(2); // Schnur
        g.Wait(() => g.A.GridRecipe is not null, "im Raster");
        ushort made = g.A.GridRecipe!.Output.Id;
        int count = g.A.GridRecipe.Output.Count;
        g.A.ClickSlot(SlotArea.Output, 0, SlotButton.Number + 6);
        g.Wait(() => g.A.Inventory[6].Id == made && g.A.Inventory[6].Count == count, "im siebten Feld");
        Assert.True(g.A.Cursor.IsEmpty, "nichts am Mauszeiger");
    }

    // ---------------- Wegwerfen ----------------

    [Test]
    public static void ClicksBesideTheWindowsThrowAway()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Server.KeepBagsForTest = true;
        g.Set(0, S(ItemIds.Stick, 10));
        g.A.ClickSlot(SlotArea.Outside, 0, SlotButton.Take); // nichts am Mauszeiger
        g.Click(0);
        g.Wait(() => g.A.Cursor.Count == 10, "am Mauszeiger");
        g.A.ClickSlot(SlotArea.Outside, 0, SlotButton.Half);
        g.Wait(() => g.A.Cursor.Count == 9 && g.Lying(ItemIds.Stick).Count >= 1, "rechts eins");
        g.A.ClickSlot(SlotArea.Outside, 0, SlotButton.Take);
        g.Wait(() => g.A.Cursor.IsEmpty, "links alles");
        Assert.Equal(10, g.Server.CountForTest(ItemIds.Stick), "zehn Stöcke");
        // eine gefüllte Tasche fällt ganz, auch mit rechts
        g.Wear(0, ItemIds.Basket, S(ItemIds.Flint, 5));
        g.Click(B0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "Korb am Mauszeiger");
        g.A.ClickSlot(SlotArea.Outside, 0, SlotButton.Half);
        g.Wait(() => g.A.Cursor.IsEmpty && g.Lying(ItemIds.Basket).Count == 1, "Korb liegt");
        Assert.True(g.Server.CountForTest(ItemIds.Flint) == 5 && g.Server.CountForTest(ItemIds.Basket) == 1, "mit Inhalt");
    }

    [Test]
    public static void QThrowsFromTheSlotUnderTheMouse()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Server.KeepBagsForTest = true;
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
        g.Click(First, SlotButton.DropOne);
        g.Wait(() => g.A.Inventory[First].Count == 4, "eins aus der Tasche");
        g.Click(First, SlotButton.DropAll);
        g.Wait(() => g.A.Inventory[First].IsEmpty, "alles aus dem Feld");
        var chest = Put(g, 2, 0, BlockIds.Chest, S(ItemIds.Flint, 6), S(ItemIds.Charcoal, 1));
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container is not null, "Truhe offen");
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.DropOne);
        g.Wait(() => g.A.Container!.Slots[0].Count == 5, "eins aus der Truhe");
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.DropAll);
        g.A.ClickSlot(SlotArea.Container, 1, SlotButton.DropOne);
        g.A.ClickSlot(SlotArea.Container, 2, SlotButton.DropAll);
        g.Wait(() => g.A.Container!.Slots.All(s => s.IsEmpty), "Truhe leer");
        Assert.True(g.Server.CountForTest(ItemIds.Flint) == 6 && g.Server.CountForTest(ItemIds.Charcoal) == 1 && g.Server.CountForTest(ItemIds.Stick) == 5, "alles liegt oder ist aufgehoben");
        // die Tasche selbst, mit allem darin
        g.Wear(1, ItemIds.HidePouch, S(ItemIds.ClayBall, 9));
        g.Click(B0 + 1, SlotButton.DropOne);
        g.Wait(() => g.A.Inventory[B0 + 1].IsEmpty && g.Lying(ItemIds.HidePouch).Count == 1, "Beutel liegt");
        Assert.Equal(9, g.Server.CountForTest(ItemIds.ClayBall), "Ton im Beutel");
    }

    // ---------------- Mehrere Behälter ----------------

    [Test]
    public static void SeveralContainersStandOpenSideBySide()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var a = Put(g, 2, 0, BlockIds.Chest, S(ItemIds.Stick, 5));
        var b = Put(g, 2, 1, BlockIds.Vessel, S(ItemIds.Flint, 7));
        int first = Beside(g, a), second = Beside(g, b);
        Assert.True(first != second && g.A.Container is null, "zwei Nebenfenster, das Handwerksraster bleibt");
        Assert.True(g.A.Sides[first]!.Slots[0] == S(ItemIds.Stick, 5) && g.A.Sides[second]!.Slots[0] == S(ItemIds.Flint, 7), "jedes zeigt seinen Behälter");
        // von einem ins andere: nehmen und ablegen, danach Umschalt-Klick ins zuletzt angefasste
        g.A.ClickSlot(SideWindows.Area(first), 0, SlotButton.Take);
        g.Wait(() => g.A.Cursor.Count == 5 && g.A.Sides[first]!.Slots[0].IsEmpty, "genommen");
        g.A.ClickSlot(SideWindows.Area(second), 3, SlotButton.Take);
        g.Wait(() => g.A.Cursor.IsEmpty && g.A.Sides[second]!.Slots[3] == S(ItemIds.Stick, 5), "abgelegt");
        g.Set(0, S(ItemIds.Charcoal, 4));
        g.Click(0, SlotButton.Quick);
        g.Wait(() => g.A.Sides[second]!.Slots[1] == S(ItemIds.Charcoal, 4) && g.A.Inventory[0].IsEmpty, "ins zuletzt angefasste Fenster");
        g.A.ClickSlot(SideWindows.Area(second), 1, SlotButton.Quick);
        g.Wait(() => g.A.Inventory[0] == S(ItemIds.Charcoal, 4), "Umschalt-Klick heraus");
        // Verteilen über beide
        g.Click(0);
        g.Wait(() => g.A.Cursor.Count == 4, "am Mauszeiger");
        g.A.SpreadSlots(false, [(SideWindows.Area(first), 5), (SideWindows.Area(second), 6)]);
        g.Wait(() => g.A.Sides[first]!.Slots[5].Count == 2 && g.A.Sides[second]!.Slots[6].Count == 2 && g.A.Cursor.IsEmpty, "auf beide verteilt");
        // Rechtsklick auf denselben schließt ihn, das andere bleibt
        g.A.OpenBeside(a);
        g.Wait(() => g.A.Sides[first] is null, "zu");
        Assert.True(g.A.Sides[second] is not null, "das andere bleibt offen");
        g.A.ClickSlot(SideWindows.Area(first), 5, SlotButton.Take); // Klick ins eben geschlossene
        g.Idle(250);
        Assert.True(g.A.Cursor.IsEmpty && At(g, a, 5).Count == 2, "kein Klick mehr hinein");
        g.A.CloseInventory();
        g.Wait(() => g.Server.ViewedForTest("Anna").Count == 0, "alles zu");
        Assert.True(g.A.Sides.All(c => c is null), "keines mehr offen");
    }

    [Test]
    public static void AStationTakesTheMainWindowAndTheChestMovesAside()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var chest = Put(g, 2, 0, BlockIds.Chest, S(ItemIds.Stick, 5));
        var fire = Put(g, 2, 1, BlockIds.Campfire);
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Chest, "Truhe im großen Fenster");
        g.A.OpenBeside(fire);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Campfire && SideOf(g, chest) >= 0, "Feuerstelle groß, Truhe daneben");
        var open = g.Server.ViewedForTest("Anna");
        Assert.True(open.Count == 2 && open[0] == fire && open[1] == chest, "beide einmal offen");
        // Rad und Umschalt-Klick aus der Truhe legen Brennstoff nicht versehentlich in ein Fenster, das es nicht gibt
        g.A.ClickSlot(SideWindows.Area(SideOf(g, chest)), 0, SlotButton.Quick);
        g.Wait(() => g.A.Inventory[0].Count == 5, "aus der Truhe");
        // die Feuerstelle geht zu, die Truhe bleibt
        g.A.OpenBeside(fire);
        g.Wait(() => g.A.Container is null, "Feuerstelle zu");
        Assert.True(SideOf(g, chest) >= 0, "Truhe noch offen");
        // Rechtsklick ohne Fenster davor (UseBlock) holt sie nach vorn, nie doppelt
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container?.Pos == chest && SideOf(g, chest) < 0, "nur noch groß");
        Assert.Equal(1, g.Server.ViewedForTest("Anna").Count, "einmal offen");
    }

    [Test]
    public static void TheFifthWindowReplacesTheOldest()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var all = Enumerable.Range(-2, 5).Select(i => Put(g, 2, i, BlockIds.Chest, S(ItemIds.Stick, i + 3))).ToList();
        foreach (var pos in all)
        {
            Beside(g, pos);
            g.Idle(120); // damit „das älteste“ eindeutig ist
        }
        Assert.True(SideOf(g, all[0]) < 0 && all.Skip(1).All(p => SideOf(g, p) >= 0), "das erste ist zu, vier stehen offen");
        Assert.Equal(4, g.Server.ViewedForTest("Anna").Count, "vier");
    }

    [Test]
    public static void WindowsCloseWhenTheirContainerGoes()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Server.KeepBagsForTest = true;
        var a = Put(g, 2, 0, BlockIds.Chest, S(ItemIds.Stick, 5));
        var b = Put(g, 2, 1, BlockIds.Chest, S(ItemIds.Flint, 7));
        Beside(g, a);
        Beside(g, b);
        g.Server.SetBlocks([(a, BlockIds.Air)]);
        g.Wait(() => SideOf(g, a) < 0, "Fenster der verschwundenen Truhe zu");
        Assert.True(SideOf(g, b) >= 0, "das andere bleibt");
        // eine stehende Tasche, die ein anderer aufnimmt
        g.B = g.Join("Ben");
        g.Wait(() => g.Server.PositionForTest("Ben") is not null, "Ben ist da");
        var bag = Put(g, 1, 2, Bags.Of(ItemIds.Basket)!.Block, S(ItemIds.ClayBall, 3));
        int side = Beside(g, bag);
        g.Wait(() => g.B.Inventory[g.B.Inventory.Selected].IsEmpty, "Ben hat die Hand frei");
        g.B.UseBlock(bag, sneak: true);
        g.Wait(() => g.A.Sides[side] is null, "Tasche weg, Fenster zu");
        g.A.ClickSlot(SideWindows.Area(side), 0, SlotButton.Take);
        g.Idle(250);
        Assert.True(g.A.Cursor.IsEmpty && g.Server.CountForTest(ItemIds.ClayBall) == 3, "der Ton ist genau einmal da, bei Ben");
    }

    [Test]
    public static void WalkingAwayClosesOnlyWhatIsFar()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var near = Put(g, 4, 0, BlockIds.Chest);
        var far = Put(g, -4, 0, BlockIds.Chest);
        Beside(g, near);
        Beside(g, far);
        for (int step = 1; step <= 5; step++) // bis (5, 2): von dort sind es zur fernen gut neun Blöcke
        {
            var at = g.Feet.Offset(step, 0, 2);
            g.A.SendMove(new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5), 0, 0);
            g.Idle(150);
        }
        g.Wait(() => SideOf(g, far) < 0, "das ferne schließt sich");
        g.Idle(1200);
        Assert.True(SideOf(g, near) >= 0, "das nahe bleibt offen");
    }

    [Test]
    public static void TwoPlayersInTheSameChestsGetEverythingOnce()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.B = g.Join("Ben");
        g.Wait(() => g.Server.PositionForTest("Ben") is not null, "Ben ist da");
        var a = Put(g, 2, 0, BlockIds.Chest, [.. Enumerable.Range(0, 8).Select(i => S(ItemIds.Stick, i + 1))]);
        var b = Put(g, 2, 1, BlockIds.Chest);
        var sideA = Beside(g, a);
        Beside(g, b);
        g.B.OpenBeside(b);
        g.B.OpenBeside(a);
        g.Wait(() => g.B.Sides.Count(c => c is not null) == 2, "Ben hat beide offen");
        int benA = System.Array.FindIndex(g.B.Sides, c => c?.Pos == a), benB = System.Array.FindIndex(g.B.Sides, c => c?.Pos == b);
        for (int i = 0; i < 8; i++)
        {
            g.A.ClickSlot(SideWindows.Area(sideA), i, SlotButton.Quick);
            g.B.ClickSlot(SideWindows.Area(benA), i, SlotButton.Take);
            g.B.ClickSlot(SideWindows.Area(benB), i, SlotButton.Take);
        }
        g.Wait(() => g.A.Sides[sideA]!.Slots.All(s => s.IsEmpty) && g.B.Sides[benA]!.Slots.All(s => s.IsEmpty), "Truhe leer, beide sehen es");
        Assert.Equal(36, g.Everywhere(ItemIds.Stick, a, b), "36 Stöcke, keiner doppelt");
    }

    /// <summary>
    /// Zwei Spieler zugleich an derselben Truhe, jeder Handgriff für sich: Rad, Ziehen, Zahlentaste, Q und Wurf neben das Fenster. Jeder bewirkt etwas, und
    /// nach jeder Runde ist von allem genau so viel da wie am Anfang.
    /// </summary>
    [Test]
    public static void EveryGripCountsTheSameForTwoPlayersAtOneChest()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.B = g.Join("Ben");
        g.Wait(() => g.Server.PositionForTest("Ben") is not null, "Ben ist da");
        ushort[] kinds = [ItemIds.Stick, ItemIds.Flint, ItemIds.Charcoal, ItemIds.Bread];
        const int Main = (int)SlotArea.Container;
        var rng = new Random(2512);
        int Slot() => rng.Next(3) == 0 ? rng.Next(5) : First + rng.Next(5);
        (SlotArea, int) Field() => rng.Next(2) == 0 ? ((SlotArea)Main, rng.Next(8)) : (SlotArea.Inventory, Slot());
        void Take(GameClient who)
        {
            var (area, slot) = Field();
            who.ClickSlot(area, slot, SlotButton.Take);
        }
        (string Name, Action<GameClient> Do)[] grips =
        [
            ("Rad", who => { var (area, slot) = Field(); who.ClickSlot(area, slot, rng.Next(2) == 0 ? SlotButton.WheelOut : SlotButton.WheelIn); }),
            ("Rad mit etwas am Mauszeiger", who => { if (rng.Next(6) == 0) Take(who); var (area, slot) = Field(); who.ClickSlot(area, slot, rng.Next(2) == 0 ? SlotButton.WheelOut : SlotButton.WheelIn); }),
            ("Ziehen", who => { Take(who); who.SpreadSlots(rng.Next(2) == 0, [Field(), Field(), Field(), Field()]); Take(who); }),
            ("Zahlentaste", who => { var (area, slot) = Field(); who.ClickSlot(area, slot, SlotButton.Number + rng.Next(Inventory.HotbarSize)); }),
            ("Q", who => { var (area, slot) = Field(); who.ClickSlot(area, slot, rng.Next(4) == 0 ? SlotButton.DropAll : SlotButton.DropOne); }),
            ("Wurf neben das Fenster", who => { Take(who); who.ClickSlot(SlotArea.Outside, 0, rng.Next(2) == 0 ? SlotButton.Take : SlotButton.Half); }),
        ];
        foreach (var (name, act) in grips)
        {
            foreach (string who in (string[])["Anna", "Ben"])
            {
                g.Server.ClearInventoryForTest(who);
                g.Server.WearBagForTest(who, 0, ItemIds.LinenBag, S(ItemIds.Stick, 20), S(ItemIds.Flint, 9), new ItemStack(ItemIds.Bread, 3, 100000));
                g.Server.SetSlotForTest(who, 0, S(ItemIds.Charcoal, 17));
                g.Server.SetSlotForTest(who, 2, S(ItemIds.Stick, 40));
            }
            var chest = Put(g, 2, 0, BlockIds.Chest, S(ItemIds.Stick, 30), S(ItemIds.Flint, 12), ItemStack.Empty, S(ItemIds.Charcoal, 5), new ItemStack(ItemIds.Bread, 2, 100000), S(ItemIds.Stick, 64));
            g.A.UseBlock(chest);
            g.B.UseBlock(chest);
            g.Wait(() => g.A.Container?.Pos == chest && g.B.Container?.Pos == chest && g.B.Inventory.Size == First + 5, $"{name}: beide haben die Truhe offen");
            int[] before = CountAll(g, kinds, chest);
            ItemStack[] State() => [.. g.Server.ContainerSlotsForTest(chest), .. g.Server.StacksForTest()];
            var start = State();
            for (int round = 0; round < 6; round++)
            {
                for (int i = 0; i < 40; i++) { act(g.A); act(g.B); }
                g.Idle(200);
                SameCount(before, CountAll(g, kinds, chest), kinds, $"{name}, Runde {round + 1}");
                if (round == 0) Assert.True(!State().SequenceEqual(start), $"{name} bewirkt etwas");
                if (round == 0 && name is "Q" or "Wurf neben das Fenster") g.Wait(() => g.A.Entities.Values.Any(e => e.Kind == EntityKind.Item), $"{name}: es liegt etwas am Boden");
            }
            g.A.CloseInventory();
            g.B.CloseInventory();
            g.Idle(200);
            SameCount(before, CountAll(g, kinds, chest), kinds, $"{name}, Fenster zu");
            for (int i = 0; i < 27; i++) g.Server.PutInContainerForTest(chest, i, ItemStack.Empty);
            g.Server.SetBlocks((chest, BlockIds.Air));
        }
    }

    [Test]
    public static void ACartOpensBesideAChest()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Set(0, S(ItemIds.Cart));
        g.A.SelectSlot(0);
        g.Idle(150);
        g.A.UseBlock(g.Feet.Offset(1, -1, 1));
        g.Wait(() => g.A.Entities.Values.Any(e => e.Kind == EntityKind.Cart), "Karren steht");
        int cart = g.A.Entities.Values.First(e => e.Kind == EntityKind.Cart).Id;
        var chest = Put(g, 2, -1, BlockIds.Chest, S(ItemIds.Stick, 5));
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Chest, "Truhe im großen Fenster");
        g.A.OpenBeside(default, cart);
        g.Wait(() => g.A.Sides[0]?.Kind == ContainerKind.Cart, "Ladefläche daneben");
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.Take);
        g.A.ClickSlot(SideWindows.Area(0), 2, SlotButton.Take);
        g.Wait(() => g.A.Sides[0]!.Slots[2] == S(ItemIds.Stick, 5) && g.A.Container!.Slots[0].IsEmpty, "umgeladen");
        g.A.ClickSlot(SideWindows.Area(0), 2, SlotButton.Quick);
        g.Wait(() => g.A.Sides[0]!.Slots[2].IsEmpty && g.A.Inventory.CountOf(ItemIds.Stick) == 5, "wieder leer");
        g.A.Attack(cart);
        g.Wait(() => g.A.Sides[0] is null && g.A.Inventory.CountOf(ItemIds.Cart) == 1, "Karren aufgehoben, Fenster zu");
        Assert.True(g.A.Container?.Kind == ContainerKind.Chest, "die Truhe bleibt offen");
    }

    /// <summary>Wilde Klicks mit allen Tasten über alle Felder und Fenster, dazwischen auf und zu: Am Ende ist von allem genau so viel da wie am Anfang.</summary>
    [Test]
    public static void WildClicksLoseAndDoubleNothing()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Server.KeepBagsForTest = true;
        g.B = g.Join("Ben");
        g.Wait(() => g.Server.PositionForTest("Ben") is not null, "Ben ist da");
        ushort[] kinds = [ItemIds.Stick, ItemIds.Flint, ItemIds.Charcoal, ItemIds.ClayBall];
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 20), S(ItemIds.Flint, 64));
        g.Wear(1, ItemIds.HidePouch, S(ItemIds.ClayBall, 13));
        g.Set(0, S(ItemIds.Stick, 33));
        g.Set(3, S(ItemIds.Charcoal, 21));
        BlockPos[] at =
        [
            Put(g, 2, 0, BlockIds.Chest, S(ItemIds.Flint, 40), S(ItemIds.Stick, 64), S(ItemIds.ClayBall, 2)), Put(g, 2, 1, BlockIds.Vessel, S(ItemIds.Charcoal, 64)),
            Put(g, 1, 2, Bags.Of(ItemIds.Basket)!.Block, S(ItemIds.ClayBall, 30)),
        ];
        int[] before = [.. kinds.Select(k => g.Everywhere(k, at))];
        g.A.UseBlock(at[0]);
        g.A.OpenBeside(at[1]);
        g.A.OpenBeside(at[2]);
        g.B.OpenBeside(at[0]);
        g.B.OpenBeside(at[2]);
        g.Wait(() => g.A.Container is not null && g.A.Sides.Count(c => c is not null) == 2 && g.B.Sides.Count(c => c is not null) == 2, "alles offen");
        var rng = new Random(20261225);
        int[] buttons = [0, 0, 0, 1, 1, 2, 2, SlotButton.WheelOut, SlotButton.WheelIn, SlotButton.DropOne, SlotButton.DropAll, SlotButton.Number, SlotButton.Number + 3, SlotButton.Number + 9];
        for (int i = 0; i < 3000; i++)
        {
            var who = i % 4 == 3 ? g.B : g.A;
            var area = rng.Next(9) switch { < 4 => SlotArea.Inventory, 4 => SlotArea.Grid, 5 => SlotArea.Container, 6 => SideWindows.Area(rng.Next(3)), 7 => SideWindows.Area(rng.Next(2)), _ => SlotArea.OffHand };
            int slot = area == SlotArea.Inventory ? rng.Next(24) : area == SlotArea.Grid ? rng.Next(9) : area == SlotArea.OffHand ? 0 : rng.Next(12);
            if (rng.Next(60) == 0) who.ClickSlot(SlotArea.Outside, 0, rng.Next(2));
            else if (rng.Next(80) == 0) who.OpenBeside(at[rng.Next(at.Length)]);
            else if (rng.Next(25) == 0) who.SpreadSlots(rng.Next(2) == 0, [(SlotArea.Inventory, rng.Next(20)), (SideWindows.Area(0), rng.Next(10)), (SlotArea.Container, rng.Next(10)), (SlotArea.Grid, rng.Next(9))]);
            else who.ClickSlot(area, slot, buttons[rng.Next(buttons.Length)]);
            if (i % 20 == 0) g.Idle(20);
            if (i % 500 != 499) continue;
            g.Idle(200);
            for (int k = 0; k < kinds.Length; k++) Assert.Equal(before[k], g.Everywhere(kinds[k], at), $"nach {i + 1} Klicks: {ItemRegistry.Get(kinds[k]).Name}");
        }
        g.A.CloseInventory();
        g.B.CloseInventory();
        g.Idle(300);
        for (int k = 0; k < kinds.Length; k++) Assert.Equal(before[k], g.Everywhere(kinds[k], at), $"am Ende: {ItemRegistry.Get(kinds[k]).Name}");
        Assert.Equal(2, g.Server.CountForTest(ItemIds.Basket) + g.Server.CountForTest(ItemIds.HidePouch), "Korb und Beutel");
    }
}
