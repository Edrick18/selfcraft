using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>
/// Komfort im Inventar mit Maus und Tasten wie im Spiel (nur auf Wunsch: <c>--only ComfortLook</c>, englisch mit <c>English,ComfortLook</c>): die Knöpfe an
/// Truhe und Nebenfenster, das größte Lager im kleinen Bild, Sortieren, Doppelklick, Umschalt-Ziehen, das Suchfeld, „Nur Herstellbares“, Block holen,
/// gehaltenes Q und die Seite „Steuerung“.
/// </summary>
public partial class Probe
{
    private async Task ComfortLook(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var screen = s.InventoryScreen;
        static ItemStack I(ushort id, int count = 1) => new(id, count);
        int Held(int slot) => slot < client.Inventory.Size ? client.Inventory[slot].Count : 0;
        Vector2 Mid(int slot) => screen.InventorySlotCenterForProbe(slot);
        void Key_(Key key, bool down, bool shift = false, bool echo = false, long unicode = 0) => Input.ParseInputEvent(new InputEventKey
        {
            Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down, ShiftPressed = shift, Echo = echo, Unicode = unicode,
        });
        async Task Press(Key key, long unicode = 0)
        {
            Key_(key, true, unicode: unicode);
            await Seconds(0.05);
            Key_(key, false);
            await Seconds(0.15);
        }
        void Click_(Vector2 at, MouseButton button, bool down, bool shift = false, bool twice = false) => Input.ParseInputEvent(new InputEventMouseButton
        {
            Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = down, ShiftPressed = shift, DoubleClick = twice,
        });
        async Task Over(Vector2 at)
        {
            screen.ProbeMouse = at;
            Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at });
            await Seconds(0.15);
        }
        async Task Tap_(Vector2 at, MouseButton button = MouseButton.Left, bool shift = false, bool twice = false)
        {
            await Over(at);
            Click_(at, button, true, shift, twice);
            await Seconds(0.05);
            Click_(at, button, false, shift);
            await Seconds(0.15);
        }
        static IEnumerable<Node> Below(Node n) => n.GetChildren().SelectMany(k => Below(k).Prepend(k));
        Button Named(string text) => Below(screen).OfType<Button>().First(b => b.Text == text && b.IsVisibleInTree());

        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        client.SendChat("/heilen");
        client.SendChat("/wetter klar");
        client.SendChat("/zeit 10");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var blocks = new Dictionary<BlockPos, ushort>();
        for (int x = -8; x <= 8; x++)
        for (int z = -8; z <= 6; z++)
        {
            blocks[feet.Offset(x, -1, z)] = BlockIds.Planks;
            for (int y = 0; y <= 6; y++) blocks[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        BlockPos chest = feet.Offset(0, 0, -3), second = feet.Offset(2, 0, -3), freezer = feet.Offset(-2, 0, -3), stone = feet.Offset(0, 0, -2);
        blocks[chest] = BlockIds.Chest;
        blocks[second] = BlockIds.Chest;
        blocks[freezer] = BlockIds.Freezer;
        server.SetBlocks([.. blocks.Select(p => (p.Key, p.Value))]);
        await Until(() => client.World.GetBlock(freezer) == BlockIds.Freezer, 10, "Truhen stehen");
        server.PutInContainerForTest(chest, 1, I(ItemIds.Flint, 5));
        server.PutInContainerForTest(chest, 4, I(ItemIds.Stick, 12));
        server.PutInContainerForTest(chest, 7, I(ItemIds.Flint, 8));
        server.PutInContainerForTest(second, 0, I(ItemIds.Charcoal, 9));
        server.PutInContainerForTest(freezer, 0, I(ItemIds.Bread, 3));
        server.WearBagForTest("Probe", 0, ItemIds.Backpack, I(ItemIds.Flint, 9), I(ItemIds.Stick, 20), I(ItemIds.Charcoal, 3));
        server.SetSlotForTest("Probe", 0, I(ItemIds.Stick, 6));
        server.SetSlotForTest("Probe", 1, I(ItemIds.Flint, 4));
        await Until(() => Held(1) == 4 && Held(Inventory.FirstContent) == 9, 4, "das Gepäck ist gepackt");
        LookFrom(s, Spot(feet, 0, 0, 0.3), Spot(feet, 0, 0.3, -3));
        await Seconds(0.8);

        // ---------------- Truhe, Nebenfenster, größtes Lager ----------------
        client.UseBlock(chest);
        await Until(() => client.Container?.Kind == ContainerKind.Chest && screen.IsOpen, 4, "Truhe offen");
        await Seconds(0.8);
        CheckWindow("Truhe mit Knöpfen", screen);
        Shot("komfort_01_truhe");
        client.OpenBeside(second);
        await Until(() => screen.SidesForProbe.Count == 1, 4, "Nebenfenster offen");
        await Seconds(0.8);
        CheckWindow("Nebenfenster", screen);
        Shot("komfort_02_nebenfenster");
        var window = GetWindow();
        var whole = window.Size;
        window.Size = new Vector2I(1024, 600);
        await Seconds(1);
        CheckWindow("Nebenfenster klein", screen);
        Shot("komfort_03_nebenfenster_klein");
        s.SetInventoryOpen(false);
        await Seconds(0.4);
        client.UseBlock(freezer);
        await Until(() => client.Container?.Kind == ContainerKind.Freezer && screen.IsOpen, 4, "Gefriertruhe offen");
        await Seconds(1);
        CheckWindow("größtes Lager klein", screen);
        Shot("komfort_04_gefriertruhe_klein");
        window.Size = whole;
        s.SetInventoryOpen(false);
        await Seconds(0.8);

        // ---------------- Knöpfe, Sortieren, Doppelklick, Ziehen ----------------
        client.UseBlock(chest);
        await Until(() => client.Container?.Kind == ContainerKind.Chest && screen.IsOpen, 4, "Truhe wieder offen");
        await Seconds(0.6);
        await Tap_(Named("Gleiches einlagern").GetGlobalRect().GetCenter());
        await Until(() => Held(Inventory.FirstContent) == 0 && Held(Inventory.FirstContent + 1) == 0 && Held(Inventory.FirstContent + 2) == 3, 4, "Feuerstein und Stöcke eingelagert, die Holzkohle bleibt");
        await Tap_(screen.ContainerSlotCenterForProbe(0), MouseButton.Middle);
        await Until(() => client.Container!.Slots[0].Count > 0 && client.Container.Slots[1].Count > 0 && client.Container.Slots[2].IsEmpty, 4, "die mittlere Taste sortiert die Truhe");
        Shot("komfort_05_sortiert");
        await Tap_(Named("Alles nehmen").GetGlobalRect().GetCenter());
        await Until(() => client.Container!.Slots.All(x => x.IsEmpty), 4, "alles genommen");
        server.SetSlotForTest("Probe", 5, I(ItemIds.Stick, 10)); // ein zweiter Stapel zum Einsammeln
        await Until(() => Held(5) == 10, 4, "zweiter Stapel Stöcke");
        int sticks = client.Inventory.CountOf(ItemIds.Stick), flints = client.Inventory.CountOf(ItemIds.Flint);
        await Tap_(Mid(0));
        await Tap_(Mid(0), twice: true);
        await Until(() => client.Cursor.Id == ItemIds.Stick && client.Cursor.Count == Math.Min(sticks, ItemRegistry.MaxStack(ItemIds.Stick)), 4, "Doppelklick sammelt die Stöcke");
        Shot("komfort_06_gesammelt");
        await Tap_(Mid(0));
        await Until(() => client.Cursor.IsEmpty, 4, "abgelegt");
        // Umschalt halten und ziehen: beide Felder wandern in die Truhe
        Key_(Key.Shift, true, shift: true);
        await Over(Mid(0));
        Click_(Mid(0), MouseButton.Left, true, shift: true);
        await Seconds(0.15);
        await Over(Mid(1));
        await Over(Mid(Inventory.FirstContent + 2));
        Click_(Mid(Inventory.FirstContent + 2), MouseButton.Left, false, shift: true);
        Key_(Key.Shift, false);
        await Until(() => Held(0) == 0 && Held(1) == 0 && Held(Inventory.FirstContent + 2) == 0, 4, "gezogen");
        await Seconds(0.3);
        if (client.Inventory.CountOf(ItemIds.Flint) + client.Container!.Slots.Where(x => x.Id == ItemIds.Flint).Sum(x => x.Count) != flints) Fail("beim Ziehen stimmt die Zahl der Feuersteine nicht");
        s.SetInventoryOpen(false);
        await Seconds(0.4);

        // ---------------- Suchfeld, X, R, Nur Herstellbares ----------------
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, I(ItemIds.Stick, 8));
        server.SetSlotForTest("Probe", 1, I(ItemIds.Flint, 8));
        server.SetSlotForTest("Probe", 2, I(BlockIds.Planks, 16));
        await Until(() => Held(1) == 8 && Held(2) == 16, 4, "Stöcke, Feuerstein und Bretter");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        var recipe = Recipes.All.First(r => Recipes.CanMake(r, client.Inventory));
        client.FillRecipe(recipe.Id);
        await Until(() => client.Grid.Any(x => !x.IsEmpty), 4, "Rezept im Raster");
        client.ClickSlot(Core.Net.SlotArea.Grid, Array.FindIndex(client.Grid, x => !x.IsEmpty), Core.Net.SlotButton.Quick);
        await Seconds(0.3);
        while (client.Grid.Any(x => !x.IsEmpty))
        {
            client.ClickSlot(Core.Net.SlotArea.Grid, Array.FindIndex(client.Grid, x => !x.IsEmpty), Core.Net.SlotButton.Quick);
            await Seconds(0.3);
        }
        await Tap_(screen.SearchCenterForProbe);
        await Over(Mid(0));
        foreach (string word in new[] { "Axt", "Ruder" })
        {
            screen.SetSearch("");
            foreach (char c in word) await Press(OS.FindKeycodeFromString(char.ToUpperInvariant(c).ToString()), c);
            await Seconds(0.3);
            if (screen.SearchTextForProbe != word) Fail($"im Suchfeld steht „{screen.SearchTextForProbe}“ statt „{word}“");
            if (!client.OffHand.IsEmpty || client.Grid.Any(x => !x.IsEmpty) || !s.InventoryScreen.IsOpen) Fail($"beim Tippen von „{word}“ hat eine Taste gewirkt");
            Shot("komfort_07_suche_" + word);
        }
        // Die Maustaste sortiert auch, während der Zeiger im Suchfeld steht
        server.SetSlotForTest("Probe", Inventory.FirstContent + 1, I(ItemIds.Flint, 3));
        await Until(() => Held(Inventory.FirstContent + 1) == 3, 4, "ein Rest in der Tasche");
        if (!screen.Typing) Fail("der Zeiger steht nicht mehr im Suchfeld");
        await Tap_(Mid(Inventory.FirstContent + 1), MouseButton.Middle);
        await Until(() => Held(Inventory.FirstContent) == 3 && Held(Inventory.FirstContent + 1) == 0, 4, "die mittlere Taste sortiert trotz Suchfeld");
        // wie von der echten Tastatur (die eingebauten Aktionen hören nur auf ihr Gerät): Die Eingabetaste gibt das Suchfeld frei
        int keyboard = InputMap.ActionGetEvents("ui_text_submit").OfType<InputEventKey>().First().Device;
        Note($"  ui_text_submit hört auf Gerät {keyboard}");
        foreach (bool down in (bool[])[true, false])
            Input.ParseInputEvent(new InputEventKey { Device = Math.Max(0, keyboard), PhysicalKeycode = Key.Enter, Keycode = Key.Enter, Pressed = down });
        await Seconds(0.3);
        if (screen.Typing) Fail("nach der Eingabetaste steht der Zeiger noch im Suchfeld");
        screen.SetSearch("");
        await Over(Mid(0));
        await Press(Key.X);
        await Until(() => client.OffHand.Id == ItemIds.Stick, 4, "X tauscht das Feld unter der Maus mit der Nebenhand");
        await Press(Key.X);
        await Until(() => client.OffHand.IsEmpty && Held(0) == 8, 4, "und zurück");
        await Press(Key.R);
        await Until(() => client.Grid.Any(x => !x.IsEmpty), 4, "R legt das letzte Rezept ein");
        int listed = screen.ListedCount;
        screen.CraftableForProbe(true);
        await Seconds(0.5);
        int craftable = screen.ListedCount;
        Note($"  Liste: {listed} Einträge, nur herstellbar {craftable}");
        if (craftable == 0 || craftable >= listed) Fail($"„Nur Herstellbares“ zeigt {craftable} von {listed}");
        CheckWindow("nur Herstellbares", screen);
        Shot("komfort_08_nur_herstellbares");
        // Der Umschalter neben dem Suchfeld im kleinen Bild
        window.Size = new Vector2I(1024, 600);
        await Seconds(1);
        CheckWindow("Suchfeld und Umschalter klein", screen);
        Shot("komfort_10_suche_klein");
        window.Size = whole;
        screen.CraftableForProbe(false);
        s.SetInventoryOpen(false);
        await Seconds(0.6);

        // ---------------- Dauer des Filters bei vollem Gepäck und großer offener Truhe ----------------
        server.ClearInventoryForTest("Probe");
        ushort[] parts = [.. Recipes.All.SelectMany(r => r.Inputs).Where(i => !Recipes.IsGroup(i) && !Bags.Is(i)).Distinct()];
        int pack = Bags.Of(ItemIds.PackFrame)!.Slots, next = 0;
        ItemStack Filled() { ushort id = parts[next++ % parts.Length]; return I(id, ItemRegistry.MaxStack(id)); }
        for (int n = 0; n < Inventory.BagSlots; n++) server.WearBagForTest("Probe", n, ItemIds.PackFrame, [.. Enumerable.Range(0, pack).Select(_ => Filled())]);
        for (int i = 0; i < Inventory.HotbarSize; i++) server.SetSlotForTest("Probe", i, Filled());
        for (int i = 0; i < 36; i++) server.PutInContainerForTest(freezer, i, Filled());
        await Until(() => Held(Inventory.HotbarSize - 1) > 0 && client.Inventory.Size == Inventory.FirstContent + Inventory.BagSlots * pack, 5, "volles Gepäck");
        client.UseBlock(freezer);
        await Until(() => client.Container?.Kind == ContainerKind.Freezer && screen.IsOpen, 4, "große Truhe offen");
        await Seconds(0.8);
        screen.CraftableForProbe(false);
        double plain = screen.FilterTimeForProbe(30);
        screen.CraftableForProbe(true);
        await Seconds(0.3);
        double filtered = screen.FilterTimeForProbe(30);
        Note($"  Filter bei vollem Gepäck ({client.Inventory.Snapshot().Count(x => !x.IsEmpty)} Stapel, {Recipes.All.Count()} Rezepte): ohne Umschalter {plain:0.00} ms, nur Herstellbares {filtered:0.00} ms, {screen.ListedCount} Einträge");
        screen.CraftableForProbe(false);
        s.SetInventoryOpen(false);
        await Seconds(0.4);

        // ---------------- in der Welt: Block holen, Q halten ----------------
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([(stone, BlockIds.Stone)]);
        server.WearBagForTest("Probe", 0, ItemIds.Backpack, I(BlockIds.Stone, 7));
        server.SetSlotForTest("Probe", 0, I(ItemIds.Stick, 30));
        await Until(() => Held(0) == 30 && client.World.GetBlock(stone) == BlockIds.Stone, 4, "Stein steht");
        client.SelectSlot(0);
        LookFrom(s, Spot(feet, 0, 0, 0.3), Spot(feet, 0, 0.5, -2));
        await Seconds(0.6);
        Click_(Vector2.Zero, MouseButton.Middle, true);
        await Seconds(0.05);
        Click_(Vector2.Zero, MouseButton.Middle, false);
        await Until(() => client.Inventory.SelectedStack.Id == BlockIds.Stone, 4, "der angesehene Stein ist in der Hand");
        Note($"  Block holen: Platz {client.Inventory.Selected}, {client.Inventory.SelectedStack.Count} Stein");
        client.SelectSlot(0);
        LookFrom(s, Spot(feet, 0, 0, 0.3), Spot(feet, 0, 1.6, 6)); // ins Freie werfen, sonst kommt es gleich zurück
        await Seconds(0.3);
        Key_(Key.Q, true);
        for (int i = 0; i < 5; i++)
        {
            await Seconds(0.08);
            Key_(Key.Q, true, echo: true);
        }
        Key_(Key.Q, false);
        await Until(() => Held(0) == 24, 4, "gehaltenes Q wirft Stück für Stück (1 + 5)");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        await Over(Mid(0));
        Key_(Key.Q, true);
        for (int i = 0; i < 3; i++)
        {
            await Seconds(0.08);
            Key_(Key.Q, true, echo: true);
        }
        Key_(Key.Q, false);
        await Until(() => Held(0) == 20, 4, "auch im Inventar (1 + 3)");
        s.SetInventoryOpen(false);
        screen.ProbeMouse = null;
        await Seconds(0.4);

        // ---------------- Umgelegt: dieselben Handgriffe auf anderen Tasten ----------------
        GameSettings.Bind(GameAction.PickBlock, KeyBind.Key((int)Key.G));
        GameSettings.Bind(GameAction.Drop, KeyBind.Key((int)Key.K));
        GameSettings.Bind(GameAction.SwapHands, KeyBind.Key((int)Key.J));
        GameSettings.Bind(GameAction.Sort, KeyBind.Key((int)Key.O));
        GameSettings.Bind(GameAction.RepeatRecipe, KeyBind.Key((int)Key.P));
        async Task Hold(Key key, int repeats)
        {
            Key_(key, true);
            for (int i = 0; i < repeats; i++)
            {
                await Seconds(0.08);
                Key_(key, true, echo: true);
            }
            Key_(key, false);
            await Seconds(0.4);
        }
        server.ClearInventoryForTest("Probe");
        server.WearBagForTest("Probe", 0, ItemIds.Backpack, I(BlockIds.Stone, 7));
        server.SetSlotForTest("Probe", 0, I(ItemIds.Stick, 30));
        server.SetSlotForTest("Probe", Inventory.FirstContent + 1, I(ItemIds.Flint, 3));
        server.SetSlotForTest("Probe", Inventory.FirstContent + 3, I(ItemIds.Flint, 4));
        await Until(() => Held(0) == 30 && Held(Inventory.FirstContent + 3) == 4, 4, "Stöcke und Feuerstein");
        client.SelectSlot(0);
        MouseCapture.Capture();
        LookFrom(s, Spot(feet, 0, 0, 0.3), Spot(feet, 0, 0.5, -2));
        await Seconds(0.6);
        Click_(Vector2.Zero, MouseButton.Middle, true);
        await Seconds(0.05);
        Click_(Vector2.Zero, MouseButton.Middle, false);
        await Seconds(0.4);
        if (client.Inventory.SelectedStack.Id != ItemIds.Stick) Fail("umgelegt holt die mittlere Taste noch den Block");
        await Press(Key.G);
        await Until(() => client.Inventory.SelectedStack.Id == BlockIds.Stone, 4, "umgelegt: G holt den angesehenen Stein");
        client.SelectSlot(0);
        LookFrom(s, Spot(feet, 0, 0, 0.3), Spot(feet, 0, 1.6, 6));
        await Seconds(0.3);
        await Hold(Key.Q, 2);
        if (Held(0) != 30) Fail("umgelegt wirft Q noch weg");
        await Hold(Key.K, 3);
        await Until(() => Held(0) == 26, 4, "umgelegt: K gehalten wirft Stück für Stück (1 + 3)");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        await Over(Mid(0));
        await Hold(Key.K, 2);
        await Until(() => Held(0) == 23, 4, "umgelegt: auch im Inventar (1 + 2)");
        await Press(Key.X);
        await Seconds(0.3);
        if (!client.OffHand.IsEmpty) Fail("umgelegt tauscht X noch");
        await Press(Key.J);
        await Until(() => client.OffHand.Id == ItemIds.Stick, 4, "umgelegt: J tauscht das Feld mit der Nebenhand");
        await Press(Key.J);
        await Until(() => client.OffHand.IsEmpty && Held(0) == 23, 4, "und zurück");
        await Tap_(Mid(Inventory.FirstContent), MouseButton.Middle);
        await Seconds(0.3);
        if (Held(Inventory.FirstContent + 3) != 4) Fail("umgelegt sortiert die mittlere Taste noch");
        await Over(Mid(Inventory.FirstContent));
        await Press(Key.O);
        await Until(() => Held(Inventory.FirstContent) == 7 && Held(Inventory.FirstContent + 1) == 0 && Held(Inventory.FirstContent + 3) == 0, 4, "umgelegt: O sortiert die Taschen"); // der Stein liegt schon in der Leiste
        await Press(Key.R);
        await Seconds(0.3);
        if (client.Grid.Any(x => !x.IsEmpty)) Fail("umgelegt legt R noch das Rezept ein");
        await Press(Key.P);
        await Until(() => client.Grid.Any(x => !x.IsEmpty), 4, "umgelegt: P legt das letzte Rezept ein");
        s.SetInventoryOpen(false);
        screen.ProbeMouse = null;
        await Seconds(0.4);
        s.LexiconScreen.Open("guide:steuerung");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:steuerung", 3, "Lexikon: Steuerung");
        await Seconds(0.6);
        string[] labels = [.. Below(s.LexiconScreen).OfType<Label>().Select(l => l.Atr(l.Text).ToString())];
        foreach (string line in new[] { "~sort~ über einem Feld, Knopf „Sortieren“", "~swaphands~ über einem Feld", "~repeatrecipe~", "Wer ~drop~ gedrückt hält, wirft weiter, Stück für Stück." })
        {
            string want = KeyTexts.Fill(Lang.Say(line));
            if (!labels.Any(x => x == want || line.Length > 20 && x.Contains(want))) Fail($"Lexikon nennt die neue Belegung nicht: „{want}“");
        }
        s.LexiconScreen.ScrollForProbe(3 * 620);
        await Seconds(0.4);
        Shot("komfort_11_steuerung_umgelegt");
        s.LexiconScreen.Close();
        GameSettings.ResetBindings();
        await Seconds(0.4);

        // ---------------- Seite „Steuerung“ ----------------
        s.LexiconScreen.Open("guide:steuerung");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:steuerung", 3, "Lexikon: Steuerung");
        await Seconds(0.6);
        if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
        for (int i = 1; i <= 5; i++)
        {
            s.LexiconScreen.ScrollForProbe(i * 620);
            await Seconds(0.4);
            Shot($"komfort_09_steuerung_{i}");
        }
        s.LexiconScreen.Close();
        server.ClearInventoryForTest("Probe");
    }
}
