using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Players;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Pad;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Das Gamepad (Schritt „Pad“, Bilder <c>pad_…</c>), mit eingespeisten Joypad-Ereignissen: im Hauptmenü, in den Einstellungen samt Umlegen, in der Welt laufen,
/// umsehen, abbauen, setzen und die Leiste, dann Inventar, Karte, Lexikon, Pause, Chat mit der Bildschirmtastatur, Boot, freier Zeiger und das Fenster
/// „Aktionen“. Danach gelten Maus und Tastatur wieder. Ein echtes Gerät ist nie dabei.
/// </summary>
public partial class Probe
{
    private static void PadButtonNow(JoyButton button, bool down) =>
        Godot.Input.ParseInputEvent(new InputEventJoypadButton { Device = MouseCapture.ProbeDevice, ButtonIndex = button, Pressed = down });

    private static void PadAxis(JoyAxis axis, float value) =>
        Godot.Input.ParseInputEvent(new InputEventJoypadMotion { Device = MouseCapture.ProbeDevice, Axis = axis, AxisValue = value });

    private async Task PadHit(JoyButton button, params JoyButton[] held)
    {
        foreach (var h in held) PadButtonNow(h, true);
        if (held.Length > 0) await Seconds(0.05);
        PadButtonNow(button, true);
        await Seconds(0.08);
        PadButtonNow(button, false);
        await Seconds(0.05);
        foreach (var h in held) PadButtonNow(h, false);
        await Seconds(0.12);
    }

    private async Task PadTrigger(JoyAxis trigger, double seconds = 0.08)
    {
        PadAxis(trigger, 1);
        await Seconds(seconds);
        PadAxis(trigger, 0);
        await Seconds(0.12);
    }

    private static PadDriver Pad => PadDriver.Current!;

    /// <summary>Den Zeiger mit dem Stick über ein Ziel führen und loslassen, wie es ein Daumen täte.</summary>
    private async Task PadPoint(Vector2 to, string what)
    {
        for (int i = 0; i < 400 && Pad.Pointer.DistanceTo(to) > 9; i++)
        {
            var way = to - Pad.Pointer;
            var push = way.Normalized() * Math.Clamp(way.Length() / 160, 0.34f, 1);
            PadAxis(JoyAxis.LeftX, push.X);
            PadAxis(JoyAxis.LeftY, push.Y);
            await Frame();
        }
        PadAxis(JoyAxis.LeftX, 0);
        PadAxis(JoyAxis.LeftY, 0);
        await Seconds(0.12);
        if (Pad.Pointer.DistanceTo(to) > 26) Fail($"{what}: Der Zeiger steht bei {Pad.Pointer} statt bei {to}");
    }

    private async Task PadClickOn(Control what, JoyButton button = JoyButton.A)
    {
        await PadPoint(what.GetGlobalRect().GetCenter(), what.Name);
        await PadHit(button);
        await Seconds(0.15);
    }

    /// <summary>Mit dem Steuerkreuz in eine Richtung, bis der Zeiger auf dem Ziel steht.</summary>
    private async Task PadWalkTo(Control what, JoyButton way, int most, string name)
    {
        for (int i = 0; i < most && !what.GetGlobalRect().HasPoint(Pad.Pointer); i++) await PadHit(way);
        if (!what.GetGlobalRect().HasPoint(Pad.Pointer)) Fail($"{name}: mit dem Steuerkreuz nicht erreicht, der Zeiger steht bei {Pad.Pointer}, das Ziel liegt bei {what.GetGlobalRect()}");
    }

    /// <summary>Tippt auf der Tastatur des Bildschirms, nur mit dem Steuerkreuz.</summary>
    private async Task PadSpell(string text)
    {
        var board = Pad.Keyboard;
        foreach (char c in text)
        {
            if (c == ' ')
            {
                await PadHit(JoyButton.Y);
                continue;
            }
            for (int row = 0; row < 4 && board.Chosen != c; row++)
            {
                for (int column = 0; column < 11 && board.Chosen != c; column++) await PadHit(JoyButton.DpadRight);
                if (board.Chosen != c) await PadHit(JoyButton.DpadDown);
            }
            if (board.Chosen != c) Fail($"„{c}“ steht nicht auf der Tastatur");
            await PadHit(JoyButton.A);
        }
    }

    // ---------------- Vor der Welt ----------------

    private async Task PadMenu()
    {
        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        Defaults();
        GameSettings.ResetPadBindings();
        await Until(() => menu.Scene.IsShown, 20, "die Kulisse steht");
        if (PadDriver.Active) Fail("Ohne Knopfdruck gilt das Gamepad");
        PadAxis(JoyAxis.LeftX, 0.1f);
        await Seconds(0.1);
        if (PadDriver.Active) Fail("Ein zitternder Stick schaltet aufs Gamepad um");
        var settings = Below<Button>(menu.Board).First(b => b.Atr(b.Text) == Lang.Say("Einstellungen"));
        await PadHit(JoyButton.DpadDown);
        if (!PadDriver.Active || KeyTexts.Pad != PadStyle.Xbox) Fail("Ein Knopf schaltet nicht aufs Gamepad um");
        await PadWalkTo(settings, JoyButton.DpadDown, 12, "Einstellungen im Hauptmenü");
        Shot("pad_01_menue");
        await PadHit(JoyButton.A);
        await Seconds(0.6);
        var screen = Below<SettingsScreen>(_main).FirstOrDefault(x => x.IsVisibleInTree()) ?? throw new Exception("A öffnet die Einstellungen nicht");

        // Blättern mit RB, dann eine Einstellung des Gamepads mit dem Steuerkreuz
        for (int i = 0; i < 6 && screen.Tab != OptionTab.Controls; i++) await PadHit(JoyButton.RightShoulder);
        if (screen.Tab != OptionTab.Controls) Fail("RB blättert nicht zu „Steuerung“");
        var look = screen.Row(GameOptions.PadLook);
        for (int i = 0; i < 40 && !look.GetGlobalRect().HasPoint(Pad.Pointer); i++) await PadHit(JoyButton.DpadDown);
        if (!look.GetGlobalRect().HasPoint(Pad.Pointer)) Fail("Das Steuerkreuz kommt nicht bis zum „Tempo des Blicks“");
        double before = GameSettings.Options[GameOptions.PadLook];
        await PadHit(JoyButton.DpadRight);
        if (GameSettings.Options[GameOptions.PadLook] <= before) Fail("Rechts stellt die Zeile nicht höher");
        await PadHit(JoyButton.DpadLeft);
        for (int i = 0; i < 5; i++) await PadHit(JoyButton.DpadDown);
        await Seconds(0.2);
        Shot("pad_02_steuerung");

        // Knöpfe umlegen
        for (int i = 0; i < 6 && screen.Tab != OptionTab.Keys; i++) await PadHit(JoyButton.RightShoulder);
        if (!screen.PadShown) await PadClickOn(screen.KeyKind(true));
        if (!screen.PadShown) Fail("Die Liste des Gamepads fehlt");
        Shot("pad_03_knoepfe");
        var jump = screen.PadRowOf(GameAction.Jump);
        for (int i = 0; i < 30 && !jump.GetGlobalRect().HasPoint(Pad.Pointer); i++) await PadHit(JoyButton.DpadDown);
        await PadHit(JoyButton.A);
        if (!screen.Waiting) Fail("A auf einer Zeile beginnt das Umlegen nicht");
        Shot("pad_04_wartet");
        await PadHit(JoyButton.Y, JoyButton.RightShoulder);
        if (screen.Waiting || GameSettings.PadBinds[GameAction.Jump] != new PadBind(PadButton.Y, PadLayer.RB)) Fail($"Springen liegt auf {GameSettings.PadBinds[GameAction.Jump].Write()} statt rb+y");
        if (!jump.Doubled) Fail("RB und Y ist doppelt belegt und fällt nicht auf");
        if (!GameSettings.StoredPadKeys.SequenceEqual(["jump"])) Fail($"Im Abschnitt „padkeys“ steht: {string.Join(", ", GameSettings.StoredPadKeys)}");
        if (GameSettings.Binds.Changed != 0) Fail("Umlegen am Gamepad ändert die Tasten");
        await Seconds(0.2);
        Shot("pad_05_umgelegt");
        await PadHit(JoyButton.A);
        if (!screen.Waiting) Fail("Ein zweites Umlegen beginnt nicht");
        await PadHit(JoyButton.Start);
        if (screen.Waiting || !screen.IsVisibleInTree()) Fail("Der Menüknopf bricht das Warten nicht sauber ab");
        GameSettings.ResetPadBindings();
        if (GameSettings.StoredPadKeys.Length > 0) Fail("Nach dem Zurücksetzen steht noch etwas in „padkeys“");

        // In mehreren Größen
        var window = GetWindow();
        var whole = window.Size;
        foreach (var (size, ui) in new (Vector2I, double)[] { (new(1280, 720), 1), (new(1920, 1080), 1.5) })
        {
            window.Size = size;
            GameSettings.Set(GameOptions.UiScale, ui);
            await Seconds(0.8);
            screen.Scroll.ScrollVertical = 0;
            foreach (var row in Below<KeyRow>(screen).Where(r => r.Pad)) Whole(row.Handles.Bind, $"{row.Action} {size}");
            Whole(screen.KeyKind(true), "Gamepad");
            Whole(screen.KeyKind(false), "Tastatur und Maus");
            Shot($"pad_06_knoepfe_{size.X}x{size.Y}");
            screen.ShowTab(OptionTab.Controls);
            screen.Scroll.ScrollVertical = 100000;
            await Seconds(0.3);
            await PadPoint(look.GetGlobalRect().GetCenter() + new Vector2(0, 60), "größere Oberfläche");
            Shot($"pad_07_steuerung_{size.X}x{size.Y}");
            screen.ShowTab(OptionTab.Keys);
        }
        window.Size = whole;
        GameSettings.Set(GameOptions.UiScale, 1);
        await Seconds(0.8);
        await PadHit(JoyButton.B);
        await Seconds(0.3);
        if (IsInstanceValid(screen) && screen.IsVisibleInTree()) Fail("B schließt die Einstellungen nicht");

        // Weltname mit der Bildschirmtastatur
        var newWorld = Below<Button>(menu.Board).First(b => b.Atr(b.Text) == Lang.Say("Neue Welt"));
        await PadClickOn(newWorld);
        await Seconds(0.8);
        var page = Below<NewWorldScreen>(_main).FirstOrDefault() ?? throw new Exception("„Neue Welt“ geht mit dem Gamepad nicht auf");
        var name = Below<LineEdit>(page).First();
        if (!Pad.Keyboard.IsOpen)
        {
            await PadClickOn(name);
            await Seconds(0.2);
        }
        if (!Pad.Keyboard.IsOpen) Fail("Im Textfeld fehlt die Tastatur");
        for (int i = 0; i < 40 && name.Text.Length > 0; i++) await PadHit(JoyButton.X);
        await PadSpell("moor hof");
        await Seconds(0.2);
        Shot("pad_08_weltname");
        if (name.Text != "moor hof") Fail($"Weltname „{name.Text}“ statt „moor hof“");
        if (Pad.Keyboard.Board.Intersects(name.GetGlobalRect())) Fail("Die Tastatur verdeckt ihr Textfeld");
        await PadHit(JoyButton.B);
        if (Pad.Keyboard.IsOpen || !IsInstanceValid(page) || !page.IsVisibleInTree()) Fail("B schließt nicht nur die Tastatur");
        await PadHit(JoyButton.B);
        await Seconds(0.4);
        if (Below<NewWorldScreen>(_main).Any(p => !p.IsQueuedForDeletion() && p.IsVisibleInTree())) Fail("B schließt „Neue Welt“ nicht");

        // Eine Taste, und die Tastatur gilt wieder
        MapKeyPress(Key.Shift);
        await Seconds(0.2);
        if (PadDriver.Active || KeyTexts.Pad != PadStyle.None) Fail("Eine Taste schaltet nicht zurück");
        Defaults();
    }

    // ---------------- In der Welt ----------------

    private async Task PadPlay(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var player = s.Player;
        var screen = s.InventoryScreen;
        Defaults();
        GameSettings.ResetPadBindings();
        var feet = await BuildingSite(s);
        var middle = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.SetInventoryOpen(false);
        MouseCapture.Capture();
        GameSettings.Set(GameOptions.Hints, 1);
        PadRumble.Log.Clear();

        async Task Stand(double pitch)
        {
            player.Teleport(middle);
            player.Body.Yaw = 0;
            player.Body.Pitch = pitch;
            await Seconds(0.5);
        }

        async Task<double> Walk(float push, bool sprint = false, bool sneak = false)
        {
            await Stand(0);
            if (sneak) await PadHit(JoyButton.B);
            var from = player.WorldPosition;
            PadAxis(JoyAxis.LeftY, -push);
            await Frame();
            if (sprint) await PadHit(JoyButton.LeftStick);
            await Seconds(1);
            var gone = (player.WorldPosition - from).Length;
            PadAxis(JoyAxis.LeftY, 0);
            await Seconds(0.4);
            if (sneak) await PadHit(JoyButton.B);
            return gone;
        }

        // ---- Laufen, Rennen, Schleichen, Umsehen, Springen
        double full = await Walk(1), half = await Walk(0.55f), run = await Walk(1, sprint: true), low = await Walk(1, sneak: true);
        Note($"Laufen: voll {full:0.00}, halb {half:0.00}, rennen {run:0.00}, schleichen {low:0.00} Blöcke");
        if (full < 2 || half > full * 0.75 || half < 0.5) Fail("Der Stick bestimmt das Tempo nicht");
        if (run < full * 1.12) Fail("L3 lässt nicht rennen");
        if (low > full * 0.7) Fail("B angetippt schleicht nicht");
        if (KeyMap.Held(GameAction.Sneak) || KeyMap.Held(GameAction.Sprint)) Fail("Schleichen oder Rennen bleibt hängen");

        await Stand(0);
        double yaw = player.Body.Yaw;
        PadAxis(JoyAxis.RightX, 1);
        await Seconds(0.3);
        PadAxis(JoyAxis.RightX, 0);
        PadAxis(JoyAxis.RightY, 1);
        await Seconds(0.2);
        PadAxis(JoyAxis.RightY, 0);
        await Seconds(0.1);
        Note($"Umsehen: {yaw - player.Body.Yaw:0.00} rad nach rechts, {player.Body.Pitch:0.00} rad geneigt");
        if (yaw - player.Body.Yaw < 0.5 || player.Body.Pitch > -0.2) Fail("Der rechte Stick dreht den Blick nicht nach rechts und unten");
        double resting = player.Body.Yaw;
        PadAxis(JoyAxis.RightX, 0.12f);
        await Seconds(0.3);
        PadAxis(JoyAxis.RightX, 0);
        if (Math.Abs(player.Body.Yaw - resting) > 1e-6) Fail("In der toten Zone wandert der Blick");
        PadButtonNow(JoyButton.A, true);
        double top = 0;
        for (int i = 0; i < 25; i++)
        {
            await Frame();
            top = Math.Max(top, player.WorldPosition.Y - feet.Y);
        }
        PadButtonNow(JoyButton.A, false);
        await Seconds(0.5);
        if (top < 0.4) Fail($"A springt nicht ({top:0.00})");

        // ---- Setzen, Abbauen, Leiste, Wegwerfen
        server.SetSlotForTest("Probe", 0, new ItemStack(Soil.Dirt(2), 20));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Flint, 6));
        server.SetSlotForTest("Probe", 9, new ItemStack(ItemIds.Bread, 3));
        client.SelectSlot(0);
        await Stand(-0.75);
        await Until(() => client.Inventory[0].Id == Soil.Dirt(2) && player.Target is not null, 3, "Erde in der Hand, Blick auf den Boden");
        await Seconds(0.3);
        Note($"Hinweise am Gamepad: {s.Hud.HintText.Replace('\n', '|')}");
        if (!s.Hud.HintText.Any(PadGlyphs)) Fail("In den Hinweisen fehlen die Knopfzeichen");
        Shot("pad_10_welt");
        var spot = player.Target!.Value;
        var above = spot.Block.Offset(spot.NormalX, spot.NormalY, spot.NormalZ);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.World.GetBlock(above) != BlockIds.Air, 3, "LT setzt einen Block");
        PadAxis(JoyAxis.TriggerRight, 1);
        await Until(() => client.World.GetBlock(above) == BlockIds.Air, 8, "RT gehalten baut ihn wieder ab");
        PadAxis(JoyAxis.TriggerRight, 0);
        await Seconds(0.2);
        await PadHit(JoyButton.RightShoulder);
        await Until(() => client.Inventory.Selected == 1, 2, "RB: nächster Platz");
        await PadHit(JoyButton.LeftShoulder);
        await PadHit(JoyButton.LeftShoulder);
        await Until(() => client.Inventory.Selected == 9, 2, "LB zweimal: letzter Platz");
        await PadHit(JoyButton.DpadRight, JoyButton.LeftShoulder, JoyButton.RightShoulder);
        await Until(() => client.Inventory.Selected == 1, 2, "LB, RB und rechts: zweiter Platz");
        await PadHit(JoyButton.DpadDown);
        await Until(() => client.Inventory[1].Count == 5, 3, "Kreuz runter wirft eines weg");
        await PadHit(JoyButton.DpadLeft);
        await Until(() => client.OffHand.Id == ItemIds.Flint, 3, "Kreuz links tauscht mit der Nebenhand");
        await PadHit(JoyButton.DpadLeft);
        await Until(() => client.OffHand.IsEmpty && client.Inventory[1].Id == ItemIds.Flint, 3, "und zurück");

        // ---- Inventar: Zeiger, ganzer und halber Stapel, schnelles Verschieben, Ziehen
        await PadHit(JoyButton.Y);
        await Until(() => screen.IsOpen, 3, "Y öffnet das Inventar");
        await Seconds(0.5);
        Vector2 Slot(int i) => screen.InventorySlotCenterForProbe(i);
        int count = client.Inventory[1].Count;
        await PadPoint(Slot(1), "Feuerstein");
        if (Pad.Pointer.DistanceTo(Slot(1)) > 2) Fail($"Der Zeiger rastet nicht ein: {Pad.Pointer} statt {Slot(1)}");
        Shot("pad_11_inventar");
        await PadHit(JoyButton.X);
        await Until(() => client.Cursor.Id == ItemIds.Flint && client.Cursor.Count == (count + 1) / 2, 3, $"X nimmt den halben Stapel ({count})");
        await PadHit(JoyButton.DpadRight);
        if (Pad.Pointer.DistanceTo(Slot(2)) > 2) Fail($"Rechts springt nicht aufs nächste Feld: {Pad.Pointer} statt {Slot(2)}");
        await PadHit(JoyButton.X);
        await Until(() => client.Inventory[2] is { Id: ItemIds.Flint, Count: 1 }, 3, "X legt ein Stück ab");
        await PadHit(JoyButton.DpadRight);
        await PadHit(JoyButton.A);
        await Until(() => client.Cursor.IsEmpty && client.Inventory[3].Id == ItemIds.Flint, 3, "A legt den Rest ab");
        await PadPoint(Slot(0), "Erde");
        int dirt = client.Inventory[0].Count;
        await PadHit(JoyButton.Y);
        await Until(() => client.Inventory[0].IsEmpty && client.Inventory.CountOf(Soil.Dirt(2)) == dirt, 3, "Y verschiebt den Stapel schnell");
        // Ziehen: am Zeiger, A halten und über drei Felder
        int home = Enumerable.Range(0, client.Inventory.Size).First(i => client.Inventory[i].Id == Soil.Dirt(2));
        await PadPoint(Slot(home), "Erde im Gepäck");
        await PadHit(JoyButton.A);
        await Until(() => client.Cursor.Id == Soil.Dirt(2), 3, "Erde am Zeiger");
        await PadPoint(Slot(5), "Feld 6");
        PadButtonNow(JoyButton.A, true);
        await Seconds(0.1);
        await PadPoint(Slot(6), "Feld 7, ziehend");
        await PadPoint(Slot(7), "Feld 8, ziehend");
        Shot("pad_12_ziehen");
        PadButtonNow(JoyButton.A, false);
        await Until(() => client.Inventory[5].Id == Soil.Dirt(2) && client.Inventory[6].Id == Soil.Dirt(2) && client.Inventory[7].Id == Soil.Dirt(2), 3, "Ziehen verteilt auf drei Felder");
        if (!client.Cursor.IsEmpty)
        {
            await PadPoint(Slot(8), "Rest");
            await PadHit(JoyButton.A);
            await Until(() => client.Cursor.IsEmpty, 3, "der Rest ist abgelegt");
        }
        // RT gehalten: Kreuz runter wirft weg, was unter dem Zeiger liegt
        await PadPoint(Slot(9), "Brot");
        int bread = client.Inventory.CountOf(ItemIds.Bread);
        PadAxis(JoyAxis.TriggerRight, 1);
        await PadHit(JoyButton.DpadDown);
        PadAxis(JoyAxis.TriggerRight, 0);
        await Until(() => client.Inventory.CountOf(ItemIds.Bread) == bread - 1, 3, "RT und Kreuz runter wirft das Brot unter dem Zeiger weg");
        await PadHit(JoyButton.RightShoulder);
        await Seconds(0.3);
        Shot("pad_13_inventar_seite");
        await PadHit(JoyButton.B);
        await Seconds(0.4);
        if (screen.IsOpen || !MouseCapture.Captured) Fail("B schließt das Inventar nicht");

        // ---- Karte
        await PadHit(JoyButton.Back);
        await Until(() => s.MapScreen.IsOpen, 3, "View öffnet die Karte");
        await Seconds(0.8);
        await PadPoint(s.MapScreen.Places.Field.GetCenter(), "Karte");
        var view = s.MapScreen.View;
        await PadHit(JoyButton.RightShoulder);
        PadAxis(JoyAxis.RightX, 1);
        await Seconds(0.4);
        PadAxis(JoyAxis.RightX, 0);
        await Seconds(0.2);
        Note($"Karte: {view} → {s.MapScreen.View}");
        if (s.MapScreen.View.Scale <= view.Scale || s.MapScreen.View.CenterX <= view.CenterX) Fail("RB vergrößert die Karte nicht, oder der rechte Stick schiebt sie nicht");
        Shot("pad_14_karte");
        await PadHit(JoyButton.B);
        await Seconds(0.4);
        if (s.MapScreen.IsOpen || !MouseCapture.Captured) Fail("B schließt die Karte nicht");

        // ---- Lexikon
        await PadHit(JoyButton.Y, JoyButton.LeftShoulder);
        await Until(() => s.LexiconScreen.IsOpen, 3, "LB und Y öffnen das Lexikon");
        foreach (string id in new[] { "guide:gamepad", "guide:steuerung" })
        {
            s.LexiconScreen.ShowPage(id);
            await Seconds(0.8);
            if (s.LexiconScreen.Overflow() is { } spill) Fail($"Lexikon {id}: {spill}");
            if (Below<Label>(s.LexiconScreen).Any(l => l.IsVisibleInTree() && l.Text.Contains('~'))) Fail($"{id}: ein Name zwischen Tilden");
            Shot($"pad_15_{id[6..]}_1");
            for (int i = 2; i < 5; i++)
            {
                await PadHit(JoyButton.RightShoulder);
                await Seconds(0.3);
                Shot($"pad_15_{id[6..]}_{i}");
            }
        }
        await PadHit(JoyButton.B);
        await Seconds(0.4);
        if (s.LexiconScreen.IsOpen) Fail("B schließt das Lexikon nicht");

        // ---- Pause
        await PadHit(JoyButton.Start);
        await Seconds(0.6);
        if (MouseCapture.Captured) Fail("Der Menüknopf öffnet die Pause nicht");
        Shot("pad_16_pause");
        await PadHit(JoyButton.B);
        await Seconds(0.4);
        if (!MouseCapture.Captured) Fail("B verlässt die Pause nicht");

        // ---- Chat
        s.Hud.ClearChat();
        await PadHit(JoyButton.A, JoyButton.RightShoulder);
        await Seconds(0.3);
        if (!s.Hud.ChatOpen || !Pad.Keyboard.IsOpen) Fail("RB und A: Chat mit Tastatur fehlt");
        await PadHit(JoyButton.LeftStick);
        await PadSpell("Hallo da");
        Shot("pad_17_chat");
        if (s.Hud.ChatTyped != "Hallo da") Fail($"Im Chat steht „{s.Hud.ChatTyped}“");
        await PadHit(JoyButton.Start);
        await Until(() => !s.Hud.ChatOpen && s.Hud.ChatCount > 0, 3, "der Menüknopf sendet");
        await Seconds(0.2);
        if (!MouseCapture.Captured || Pad.Keyboard.IsOpen) Fail("Nach dem Senden geht das Spiel nicht weiter");

        // ---- Fenster „Aktionen“
        PadButtonNow(JoyButton.Back, true);
        await Seconds(0.7);
        PadButtonNow(JoyButton.Back, false);
        await Seconds(0.4);
        if (!s.PadActions.IsOpen || s.MapScreen.IsOpen) Fail("View gehalten öffnet das Fenster „Aktionen“ nicht");
        Shot("pad_18_aktionen");
        var character = s.PadActions.ButtonOf(GameAction.Camera) ?? throw new Exception("Kamera fehlt im Fenster „Aktionen“");
        await PadClickOn(character);
        await Seconds(0.4);
        if (s.PadActions.IsOpen || player.View != Player.CameraView.Outside) Fail("Kamera aus dem Fenster „Aktionen“ wirkt nicht");
        await PadHit(JoyButton.RightStick, JoyButton.LeftShoulder);
        await PadHit(JoyButton.RightStick, JoyButton.LeftShoulder);
        if (player.View != Player.CameraView.First) Fail("LB und R3 schaltet die Kamera nicht weiter");

        // ---- Freier Zeiger
        await Stand(-0.65);
        await PadHit(JoyButton.LeftStick, JoyButton.LeftShoulder);
        await Seconds(0.3);
        if (!player.Pointing) Fail("LB und L3 gibt den Zeiger nicht frei");
        var was = Pad.Pointer;
        PadAxis(JoyAxis.RightX, 1);
        await Seconds(0.25);
        PadAxis(JoyAxis.RightX, 0);
        await Seconds(0.2);
        if (Pad.Pointer.X < was.X + 60 || Math.Abs(player.Pointer.X - Pad.Pointer.X) > 2) Fail($"Der rechte Stick führt den freien Zeiger nicht: {was} → {Pad.Pointer}, im Spiel {player.Pointer}");
        Shot("pad_19_freier_zeiger");
        await PadHit(JoyButton.LeftStick, JoyButton.LeftShoulder);
        await Seconds(0.3);
        if (player.Pointing || !MouseCapture.Captured) Fail("LB und L3 nimmt den Zeiger nicht zurück");

        // ---- Schusswaffe: im Anschlag dreht der Stick feiner, der Schuss rüttelt
        await PadGun(s, Stand);

        // ---- Rütteln, wenn etwas weh tut; abschaltbar
        PadRumble.Log.Clear();
        client.SendChat("/schaden 2");
        await Until(() => PadRumble.Log.Count > 0, 4, "Schaden rüttelt");
        GameSettings.Set(GameOptions.PadRumble, 0);
        int shakes = PadRumble.Log.Count;
        client.SendChat("/schaden 2");
        await Seconds(1.2);
        if (PadRumble.Log.Count != shakes) Fail("Vibration ist aus und rüttelt trotzdem");
        client.SendChat("/heilen");

        await PadCompany(s);

        // ---- PlayStation
        GameSettings.Set(GameOptions.PadGlyphs, PadOptions.GlyphsPlayStation);
        await Stand(-0.75);
        await PadHit(JoyButton.RightShoulder);
        await Seconds(0.6);
        if (!s.Hud.HintText.Contains(Selfcraft.Core.Lettering.PadGlyphs.Char(PadButton.RT, true))) Fail($"Die Hinweise zeigen nicht R2: {s.Hud.HintText}");
        if (KeyTexts.Pad != PadStyle.PlayStation) Fail("Die Knopfbilder folgen der Einstellung nicht");
        Shot("pad_20_playstation");
        GameSettings.Set(GameOptions.PadGlyphs, PadOptions.GlyphsAuto);

        // ---- Zurück zur Tastatur: Sie wirkt sofort und die Hinweise folgen
        HoldKey(Key.W, true);
        await Frame();
        await Seconds(0.3);
        if (PadDriver.Active || KeyMap.Axis(GameAction.Forward, GameAction.Back) != 1) Fail("W wirkt nach dem Gamepad nicht sofort");
        HoldKey(Key.W, false);
        await Seconds(0.4);
        if (s.Hud.HintText.Length == 0 || s.Hud.HintText.Any(PadGlyphs)) Fail("In den Hinweisen stehen noch Knopfzeichen");
        Shot("pad_21_tastatur");

        // ---- Boot, zuletzt: Es gräbt einen See
        await PadBoat(s);
        Defaults();
    }

    /// <summary>Gestenrad, Spielerliste und Fotomodus mit dem Gamepad.</summary>
    private async Task PadCompany(GameSession s)
    {
        var player = s.Player;
        var wheel = s.GestureWheel;
        await PadHit(JoyButton.RightStick, JoyButton.LeftShoulder, JoyButton.RightShoulder);
        await Seconds(0.5);
        if (!wheel.IsOpen) Fail("LB, RB und R3 öffnen das Gestenrad nicht");
        else
        {
            await PadPoint(wheel.Plate(Gesture.Cheer).GetGlobalRect().GetCenter(), "Jubeln");
            if (!wheel.Plate(Gesture.Cheer).ButtonPressed) Fail("Der Stick zeigt im Gestenrad auf nichts");
            Shot("pad_24_gesten");
            var done = Gesture.None;
            void Note1(Gesture g) => done = g;
            wheel.Chosen += Note1;
            await PadHit(JoyButton.A);
            wheel.Chosen -= Note1;
            if (wheel.IsOpen || done != Gesture.Cheer) Fail($"A wählt im Gestenrad {done}");
            await PadHit(JoyButton.RightStick, JoyButton.LeftShoulder, JoyButton.RightShoulder);
            await PadHit(JoyButton.B);
            if (wheel.IsOpen || !MouseCapture.Captured) Fail("B schließt das Gestenrad nicht");
        }

        foreach (var b in new[] { JoyButton.LeftShoulder, JoyButton.RightShoulder, JoyButton.LeftStick }) PadButtonNow(b, true);
        await Seconds(0.8);
        if (!s.PlayerListView.Shown) Fail("LB, RB und L3 zeigen die Spielerliste nicht");
        Shot("pad_25_spielerliste");
        foreach (var b in new[] { JoyButton.LeftStick, JoyButton.RightShoulder, JoyButton.LeftShoulder }) PadButtonNow(b, false);
        await Seconds(0.3);
        if (s.PlayerListView.Shown) Fail("Losgelassen bleibt die Spielerliste stehen");

        PadDriver.Do(GameAction.PhotoMode); // wie aus dem Fenster „Aktionen“
        await Seconds(0.6);
        var photo = s.PhotoScreen;
        if (!photo.IsOpen) { Fail("„Aktionen“ öffnet den Fotomodus nicht"); return; }
        InView(photo.Panel, "Fotomodus am Gamepad");
        Shot("pad_26_foto");
        player.AimPhoto(0, 0);
        PadAxis(JoyAxis.LeftY, 1);
        PadAxis(JoyAxis.TriggerRight, 1);
        await Seconds(0.8);
        PadAxis(JoyAxis.LeftY, 0);
        PadAxis(JoyAxis.TriggerRight, 0);
        await Seconds(0.2);
        Note($"Fotomodus: Kamera {player.PhotoDistance:0.0} Blöcke weit weg");
        if (player.PhotoDistance < 2.5) Fail("Der Stick schiebt die Kamera nicht");
        double far = player.PhotoDistance;
        var looking = player.Camera.Rotation;
        PadAxis(JoyAxis.RightX, 1);
        await Seconds(0.3);
        PadAxis(JoyAxis.RightX, 0);
        await Seconds(0.2);
        if (Mathf.Abs(Mathf.AngleDifference(looking.Y, player.Camera.Rotation.Y)) < 0.3) Fail("Der rechte Stick dreht die Fotokamera nicht");
        if (Math.Abs(player.PhotoDistance - far) > 0.1) Fail("Die Kamera bewegt sich beim Umsehen oder bleibt nicht stehen");
        await PadWalkTo(photo.Rows.Blur, JoyButton.DpadDown, 6, "Tiefenunschärfe");
        await PadHit(JoyButton.DpadRight);
        await PadHit(JoyButton.DpadRight);
        if (photo.Blur <= 0) Fail("Das Steuerkreuz verstellt die Tiefenunschärfe nicht");
        Shot("pad_27_foto_regler");
        await PadHit(JoyButton.DpadDown, JoyButton.RightShoulder);
        await Seconds(0.2);
        if (!photo.Hidden) Fail("RB und Steuerkreuz runter nehmen das Feld nicht weg");
        Shot("pad_28_foto_ohne_feld");
        await PadHit(JoyButton.DpadDown, JoyButton.RightShoulder);
        await PadHit(JoyButton.B);
        await Seconds(0.3);
        if (photo.IsOpen || s.Pause.Visible || !MouseCapture.Captured) Fail("B beendet nur den Fotomodus nicht");
    }

    private static bool PadGlyphs(char c) => Selfcraft.Core.Lettering.PadGlyphs.Is(c);

    private async Task PadGun(GameSession s, Func<double, Task> stand)
    {
        var server = s.Server!;
        await stand(0.1);
        server.SetSlotForTest("Probe", 0, GunState.WithLoad(server.GunForTest(ItemIds.Musket), ItemIds.LeadBall, 1));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.Musket, 3, "Muskete im Gepäck");
        s.Client.SelectSlot(0);
        await Seconds(1.2);

        async Task<double> Turned()
        {
            double from = s.Player.Body.Yaw;
            PadAxis(JoyAxis.RightX, 0.8f);
            await Seconds(0.3);
            PadAxis(JoyAxis.RightX, 0);
            await Frame();
            return Math.Abs(s.Player.Body.Yaw - from);
        }

        double free = await Turned();
        PadAxis(JoyAxis.TriggerLeft, 1);
        await Seconds(0.8);
        double aimed = await Turned();
        Shot("pad_22_anschlag");
        PadRumble.Log.Clear();
        await PadTrigger(JoyAxis.TriggerRight);
        await Until(() => PadRumble.Log.Count > 0, 3, "RT schießt, und es rüttelt");
        PadAxis(JoyAxis.TriggerLeft, 0);
        Note($"Drehen: frei {free:0.00}, im Anschlag {aimed:0.00} rad");
        if (aimed >= free * 0.95) Fail("Im Anschlag dreht der Stick nicht feiner");
        await Seconds(0.5);
    }

    private async Task PadBoat(GameSession s)
    {
        var feet = s.Player.WorldPosition.ToBlockPos();
        s.Server!.ClearInventoryForTest("Probe");
        await DigLake(s, feet);
        LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 0, -0.1, -4.4));
        await HandTo(s, 0, new ItemStack(ItemIds.RowBoatKeel, 1));
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.Client.Boats.Count == 1, 4, "der Kiel schwimmt");
        var boat = s.Client.Boats.Values.First();
        LookFrom(s, Spot(feet, 0, 0, -1.4), boat.Position + new Vec3d(0, 0.3, 0));
        await Seconds(0.4);
        foreach (var (step, i) in boat.Def.Steps.Select((x, i) => (x, i)))
        {
            await HandTo(s, 1, new ItemStack(step.Item, step.Count));
            await PadTrigger(JoyAxis.TriggerLeft);
            await Until(() => boat.Step == i + 1, 4, $"{step.Name} sind dran");
        }
        s.Server!.ClearInventoryForTest("Probe");
        await Seconds(0.3);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.Client.Aboard is { Seat: 0 }, 4, "LT steigt ein");
        s.Player.Body.Yaw = boat.Yaw;
        await Seconds(0.6);
        var from = boat.Position;
        double heading = boat.Yaw;
        PadAxis(JoyAxis.LeftY, -1);
        await Seconds(2);
        double way = (boat.Position - from).Length;
        PadAxis(JoyAxis.LeftX, 0.8f);
        await Seconds(1.5);
        Shot("pad_23_boot");
        PadAxis(JoyAxis.LeftX, 0);
        PadAxis(JoyAxis.LeftY, 0);
        Note($"Boot: {way:0.00} Blöcke in zwei Sekunden, dann {boat.Yaw - heading:0.00} rad gedreht");
        if (way < 1 || Math.Abs(boat.Yaw - heading) < 0.05) Fail("Der linke Stick rudert und lenkt nicht");
        await PadHit(JoyButton.B);
        await Until(() => s.Client.Aboard is null, 4, "B steigt aus");
        await Seconds(0.4);
        if (KeyMap.Held(GameAction.Sneak)) Fail("Nach dem Aussteigen bleibt das Schleichen an");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5); // zurück ans Ufer: Der nächste Schritt baut dort, wo man steht, und nicht auf dem Grund des Sees
        await Seconds(0.5);
    }
}
