using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Fadenkreuz, Farbhilfe, Geräusche als Text, Chatverlauf, angeheftete Rezepte, Schleichen per Antippen, Fotomodus und Statistik, mit Maus und Tasten wie im Spiel
/// (nur auf Wunsch: <c>--only PlayerComfort</c>, englisch mit <c>English,PlayerComfort</c>).
/// </summary>
public partial class Probe
{
    private async Task PlayerComfort(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var hud = s.Hud;
        var window = GetWindow();
        var whole = window.Size;
        void Down(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down });
        async Task Resize(int w, int h, double ui)
        {
            window.Size = new Vector2I(w, h);
            GameSettings.Set(GameOptions.UiScale, ui);
            await Seconds(0.8);
        }

        Defaults();
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        client.SendChat("/heilen");
        client.SendChat("/wetter klar");
        client.SendChat("/zeit 10");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var blocks = new Dictionary<BlockPos, ushort>();
        for (int x = -7; x <= 7; x++)
        for (int z = -9; z <= 7; z++)
        {
            blocks[feet.Offset(x, -1, z)] = (x + z) % 5 == 0 ? BlockIds.Grass : BlockIds.Planks;
            for (int y = 0; y <= 7; y++) blocks[feet.Offset(x, y, z)] = y < 4 && x == 4 ? BlockIds.Stone : BlockIds.Air;
        }
        foreach (var (x, id) in new (int, ushort)[] { (-3, BlockIds.RedClay), (-2, BlockIds.Grass), (-1, BlockIds.Chest), (1, BlockIds.Log), (2, BlockIds.Barrel) }) blocks[feet.Offset(x, 0, -4)] = id;
        server.SetBlocks([.. blocks.Select(p => (p.Key, p.Value))]);
        await Until(() => client.World.GetBlock(feet.Offset(2, 0, -4)) == BlockIds.Barrel, 10, "der Hof steht");
        LookFrom(s, Spot(feet, 0, 0, 0.5), Spot(feet, 0, 0.6, -4));
        await Seconds(1);

        // ---------------- Fadenkreuz und Farbhilfe ----------------
        for (int shape = 0; shape < ComfortOptions.CrossShape.Steps.Length; shape++)
        {
            GameSettings.Set(ComfortOptions.CrossShape, shape);
            GameSettings.Set(ComfortOptions.CrossSize, 1 + shape % 3);
            GameSettings.Set(ComfortOptions.CrossColor, shape);
            await Seconds(0.15);
            Shot($"wohl_01_kreuz_{shape}");
        }
        Defaults();
        for (int aid = 1; aid <= ComfortOptions.BlueWeak; aid++)
        {
            GameSettings.Set(ComfortOptions.ColorAid, aid);
            await Seconds(0.2);
            if (!ColorAid.IsOn) Fail("Die Farbhilfe liegt nicht über dem Bild");
            Shot($"wohl_02_farbhilfe_{aid}");
        }
        Defaults();
        await Seconds(0.2);
        if (ColorAid.IsOn) Fail("Abgeschaltet liegt die Farbhilfe noch über dem Bild");

        // ---------------- Geräusche als Text ----------------
        GameSettings.Set(ComfortOptions.SoundTexts, 1);
        var ear = s.Player.Body.Eye;
        foreach (var (sound, at) in new[]
                 {
                     (Core.Audio.Sound.CallPig, new Vec3d(0, 0, -8)), (Core.Audio.Sound.CallSheep, new Vec3d(-8, 0, 0)), (Core.Audio.Sound.BearGrowl, new Vec3d(8, 0, 0)),
                     (Core.Audio.Sound.CallChicken, new Vec3d(0, 0, 9)), (Core.Audio.Sound.Howl, new Vec3d(0, 12, 1)),
                 }) s.Audio.Play(sound, ear + at);
        await Seconds(0.3);
        Note("  Geräusche: " + string.Join(", ", hud.Cues.Select(c => $"{c.Text} {c.Side}")));
        if (hud.Cues.FirstOrDefault(c => c.Danger) is not { Side: CueSide.Right }) Fail("Der Bär rechts steht nicht als Gefahr von rechts da");
        if (hud.Cues.Count < 4) Fail($"Nur {hud.Cues.Count} von 5 Geräuschen stehen da");
        Shot("wohl_03_geraeusche");
        await Seconds(4.2);
        if (hud.Cues.Any(c => c.Danger)) Fail("Die Geräusche bleiben stehen");
        GameSettings.Set(ComfortOptions.SoundTexts, 0);

        // ---------------- Schleichen per Antippen ----------------
        async Task Tap(Key key)
        {
            Down(key, true);
            await Seconds(0.12);
            Down(key, false);
            await Seconds(0.2);
        }
        await Tap(Key.Shift);
        if (KeyMap.Held(GameAction.Sneak)) Fail("Ohne die Einstellung schleicht man nach dem Loslassen weiter");
        GameSettings.Set(ComfortOptions.SneakToggle, 1);
        await Seconds(0.1);
        await Tap(Key.Shift);
        if (s.Player.SneakOn != true || !KeyMap.Held(GameAction.Sneak)) Fail("Einmal tippen lässt nicht schleichen");
        await Tap(Key.Shift);
        if (s.Player.SneakOn != false || KeyMap.Held(GameAction.Sneak)) Fail("Noch einmal tippen beendet das Schleichen nicht");
        GameSettings.Set(ComfortOptions.SneakToggle, 0);

        // ---------------- Chat ----------------
        foreach (string action in new[] { "ui_text_submit", "ui_up", "ui_down", "ui_page_up", "ui_page_down" })
        foreach (var key in InputMap.ActionGetEvents(action)) key.Device = -1; // sonst zählt nur die echte Tastatur
        for (int i = 1; i <= 40; i++) hud.AddChat(Core.Net.ChatKind.System, $"Zeile {i} im Verlauf");
        foreach (string line in new[] { "/zeit", "guten Morgen" })
        {
            MapKeyPress(Key.T);
            await Seconds(0.2);
            if (!hud.ChatOpen) { Fail("T öffnet den Chat nicht"); break; }
            hud.ChatInputForTest.Text = line;
            MapKeyPress(Key.Enter);
            await Seconds(0.4);
        }
        MapKeyPress(Key.T);
        await Seconds(0.2);
        MapKeyPress(Key.Up);
        await Frame();
        if (hud.ChatInputForTest.Text != "guten Morgen") Fail($"Pfeil hoch holt „{hud.ChatInputForTest.Text}“");
        MapKeyPress(Key.Up);
        await Frame();
        if (hud.ChatInputForTest.Text != "/zeit") Fail($"Pfeil hoch zweimal holt „{hud.ChatInputForTest.Text}“");
        string[] end = hud.ChatWindow;
        MapMouse(new Vector2(640, 300), MouseButton.WheelUp);
        await Frame();
        MapKeyPress(Key.Pageup);
        await Seconds(0.2);
        string[] back = hud.ChatWindow;
        Note($"  Chat: unten „{end[^1]}“, zurückgeblättert „{back[^1]}“");
        if (back.SequenceEqual(end) || !back[0].StartsWith("Zeile")) Fail("Mausrad und Bild auf blättern nicht zurück");
        Shot("wohl_04_chat_zurueck");
        hud.AddChat(Core.Net.ChatKind.System, "eben gekommen");
        await Frame();
        if (!hud.ChatWindow.SequenceEqual(back)) Fail("Eine neue Zeile schiebt den Ausschnitt weg");
        await Resize(1280, 720, 1);
        Shot("wohl_04_chat_1280");
        MapKeyPress(Key.Escape);
        await Seconds(0.3);
        if (hud.ChatOpen || hud.ChatWindow[^1] != "eben gekommen") Fail("Nach dem Schließen steht der Chat nicht wieder unten");
        await Resize(whole.X, whole.Y, 1);

        // ---------------- Rezepte anheften ----------------
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Stick, 3));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.Planks, 20));
        if (hud.PinCards.Count > 0) Fail("Es hängt etwas da, was niemand angeheftet hat");
        s.OpenLexicon("item:" + BlockIds.Chest);
        await Seconds(0.8);
        var button = AllBelow(s.LexiconScreen).OfType<PinButton>().FirstOrDefault(b => b.IsVisibleInTree());
        if (button is null) Fail("Im Lexikon steht bei der Truhe kein „Anheften“");
        else
        {
            await Click(button);
            await Seconds(0.3);
            if (!s.Pins.Has(button.Key)) Fail("Der Knopf im Lexikon heftet nichts an");
        }
        Shot("wohl_05_lexikon");
        MapKeyPress(Key.Escape);
        await Seconds(0.3);
        s.SetInventoryOpen(true);
        s.InventoryScreen.ShowRecipeOf(BlockIds.Barrel);
        await Seconds(0.8);
        var inBag = AllBelow(s.InventoryScreen).OfType<PinButton>().FirstOrDefault(b => b.IsVisibleInTree());
        if (inBag is null) Fail("Beim Rezept im Inventar steht kein „Anheften“");
        Shot("wohl_06_inventar");
        s.SetInventoryOpen(false);
        foreach (var recipe in Recipes.All.Where(r => r.Output.Id is BlockIds.Barrel or ItemIds.Backpack or ItemIds.FlintAxe or BlockIds.Millstone)) s.Pins.Toggle(new RecipePin(recipe));
        await Seconds(0.6);
        if (!s.Pins.Full || hud.PinCards.Count != RecipePins.Most) Fail($"{hud.PinCards.Count} Karten am Rand statt {RecipePins.Most}");
        void Inside(string what)
        {
            for (int i = 0; i < hud.PinCards.Count; i++)
            {
                InView(hud.PinCards[i], $"Karte {i} {what}");
                for (int k = 0; k < i; k++)
                    if (hud.PinCards[i].GetGlobalRect().Intersects(hud.PinCards[k].GetGlobalRect())) Fail($"Karten {k} und {i} liegen übereinander ({what})");
            }
        }
        Inside("groß");
        Shot("wohl_07_karten");
        GameSettings.Set(ComfortOptions.SoundTexts, 1);
        GameSettings.Set(GameOptions.InfoBoard, 1);
        await Resize(1280, 720, 1);
        s.Audio.Play(Core.Audio.Sound.CallPig, ear + new Vec3d(-8, 0, 0));
        await Seconds(0.3);
        Inside("1280");
        Shot("wohl_07_karten_1280");
        await Resize(1920, 1080, 1.5);
        Inside("150 %");
        Shot("wohl_07_karten_150");
        GameSettings.Set(ComfortOptions.SoundTexts, 0);
        await Resize(whole.X, whole.Y, 1);
        s.SetInventoryOpen(true);
        await Seconds(0.5);
        Shot("wohl_08_karten_am_inventar");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        Down(Key.Alt, true);
        await Seconds(0.3);
        bool free = !MouseCapture.Captured;
        Note($"  Mauszeiger frei: {free}");
        await Click(hud.PinCards[0]);
        Down(Key.Alt, false);
        await Seconds(0.3);
        if (free && hud.PinCards.Count != RecipePins.Most - 1) Fail("Ein Klick löst die Karte nicht");
        foreach (var pin in s.Pins.All.ToList()) s.Pins.Remove(pin.Key);
        await Seconds(0.4);
        if (hud.PinCards.Count > 0) Fail("Gelöste Karten stehen noch da");

        // ---------------- Fotomodus ----------------
        int pig = server.SpawnWildForTest(EntityKind.Pig, feet.Offset(-3, 0, -2).Center);
        await Seconds(0.6);
        MapKeyPress(Key.F7);
        await Seconds(0.6);
        var photo = s.PhotoScreen;
        if (!photo.IsOpen || !s.Player.InPhoto) { Fail("F7 öffnet den Fotomodus nicht"); return; }
        if (!s.Player.PhotoAlone) Fail("Allein in der Welt gilt nicht als allein");
        InView(photo.Panel, "Fotomodus");
        Shot("wohl_09_foto_offen");
        var stand = s.Player.WorldPosition;
        s.Player.AimPhoto(0, 0);
        Down(Key.S, true);
        Down(Key.Space, true);
        await Seconds(0.8);
        Down(Key.S, false);
        await Seconds(0.2);
        Down(Key.Space, false);
        if ((s.Player.WorldPosition - stand).Length > 0.05) Fail("Der Körper läuft im Fotomodus mit");
        Note($"  Kamera {s.Player.PhotoDistance:0.0} Blöcke weit weg");
        if (s.Player.PhotoDistance < 3) Fail("Die Kamera bewegt sich nicht");
        s.Player.AimPhoto(0, -0.45);
        photo.Rows.Blur.Step(3);
        photo.Rows.Mood.Step(1);
        await Seconds(0.5);
        Shot("wohl_10_foto_unscharf");
        photo.Rows.Blur.Step(-3);
        photo.Rows.Mood.Step(5);
        photo.Rows.Time.Step(1 + 2 * 21);
        await Seconds(1);
        double clock = client.Calendar.HourOfDay;
        Shot("wohl_11_foto_nacht");
        if (Math.Abs(client.Calendar.HourOfDay - 21) < 4 || clock > 16) Fail($"Die Zeit der Welt hat sich verstellt ({clock:0.0} Uhr)");
        photo.Rows.Mood.Step(-6);
        photo.Rows.Time.Step(-43);
        string before = Screenshots.Last;
        foreach (string text in new[] { "Aufnehmen", "Doppelt so groß" })
        {
            await Click(NamedButton(photo, text));
            await Until(() => Screenshots.Last != before, 8, $"{text}: ein Foto liegt da");
            before = Screenshots.Last;
            Note($"  Foto {before}");
            if (!before.StartsWith(_dir)) Fail("Das Foto liegt nicht im Ordner des Probelaufs");
            else File.Copy(before, Path.Combine(_dir, $"wohl_12_aufnahme_{(text[0] == 'A' ? "einfach" : "doppelt")}.png"), true);
            await Seconds(0.4);
        }
        MapMouse(new Vector2(200, 200), MouseButton.WheelUp);
        await Seconds(0.2);
        var looking = s.Player.Camera.Rotation;
        MapMouse(new Vector2(200, 200), MouseButton.Right);
        await Frame();
        Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Relative = new Vector2(60, 0) });
        await Seconds(0.1);
        MapMouse(new Vector2(200, 200), MouseButton.Right, false);
        await Seconds(0.1);
        if (Math.Abs(s.Player.Camera.Rotation.Y - looking.Y) < 0.01) Fail("Mit gehaltener rechter Maustaste dreht sich die Kamera nicht");
        if (MouseCapture.Captured) Fail("Nach dem Umsehen bleibt der Mauszeiger gefangen");
        if (s.Player.PhotoFov >= GameSettings.Options.Float(GameOptions.Fov)) Fail("Das Mausrad ändert den Blickwinkel nicht");
        await Resize(1280, 720, 1);
        InView(photo.Panel, "Fotomodus 1280");
        Shot("wohl_13_foto_1280");
        await Resize(1920, 1080, 1.5);
        InView(photo.Panel, "Fotomodus 150 %");
        Shot("wohl_13_foto_150");
        await Resize(whole.X, whole.Y, 1);
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            await Until(() => !s.Player.PhotoAlone, 10, "Bernd ist da, die Kamera merkt es");
            await Seconds(0.3);
            if (photo.Rows.Time.Visible) Fail("Mit anderen ist die Tageszeit noch wählbar");
            if (s.Player.PhotoDistance > PhotoCamera.FarTogether + 0.1) Fail($"Mit anderen ist die Kamera {s.Player.PhotoDistance:0} Blöcke weit weg");
            Shot("wohl_14_foto_zu_zweit");
        }
        await Until(() => s.Player.PhotoAlone, 10, "Bernd ist wieder weg");
        MapKeyPress(Key.Escape);
        await Seconds(0.4);
        if (photo.IsOpen || s.Player.InPhoto || s.Pause.Visible) Fail("Esc beendet nur den Fotomodus nicht");
        MapKeyPress(Key.F7);
        await Seconds(0.3);
        server.HurtPlayerForTest("Probe", 2);
        await Until(() => !photo.IsOpen, 3, "verletzt: der Fotomodus endet");
        server.RemoveCreatureForTest(pig);

        // ---------------- Statistik ----------------
        var record = server.RecordOf("Probe")!;
        record.Reach(Epoch.Copper, client.Calendar.TotalDays);
        record.Killed(EntityKind.Pig);
        record.Killed(EntityKind.Wolf);
        record.Killed(EntityKind.Mudwalker);
        for (int i = 0; i < 900; i++) { record.Travel(Core.Players.TravelWay.Walk, 1.4); record.Travel(Core.Players.TravelWay.Boat, 2); }
        s.SetPaused(true);
        await Seconds(0.4);
        Shot("wohl_15_pause");
        await Click(NamedButton(s.Pause, "Statistik"));
        await Until(() => s.Pause.RecordColumns.GetChildCount() == 2, 5, "die Statistik steht da");
        await Seconds(0.3);
        InView(s.Pause.RecordFrame, "Statistik");
        Shot("wohl_16_statistik");
        await Resize(1280, 720, 1);
        InView(s.Pause.RecordFrame, "Statistik 1280");
        Shot("wohl_16_statistik_1280");
        await Resize(1920, 1080, 1.5);
        InView(s.Pause.RecordFrame, "Statistik 150 %");
        Shot("wohl_16_statistik_150");
        MapKeyPress(Key.Escape);
        await Seconds(0.3);
        if (s.Pause.RecordFrame.Visible || !s.Pause.Visible) Fail("Esc führt von der Statistik nicht zum Pausenmenü");
        await Resize(1280, 720, 1);
        foreach (var b in AllBelow(s.Pause).OfType<Button>().Where(b => b.IsVisibleInTree())) InView(b, $"Pausenmenü 1280, „{b.Text}“");
        Shot("wohl_17_pause_1280");

        // ---------------- Ausgabegerät ----------------
        var settings = s.Pause.OpenSettings();
        settings.ShowTab(OptionTab.Sound);
        await Seconds(0.5);
        settings.OutputRow.GrabFocus();
        await Seconds(0.3);
        if (!settings.Explanation.StartsWith("Ausgabegerät")) Fail($"Zum Ausgabegerät steht rechts „{settings.Explanation}“");
        Shot("wohl_19_ausgabe");
        Note($"  Geräte: {settings.OutputDevices.Length}");
        if (settings.OutputDevices.Length > 0)
        {
            settings.OutputRow.Step(1);
            await Seconds(0.4);
            if (AudioServer.OutputDevice != settings.OutputDevices[0]) Fail("Das gewählte Ausgabegerät kommt nicht an");
            Shot("wohl_19_ausgabe_gewaehlt");
            settings.OutputRow.Step(-1);
            await Seconds(0.2);
            if (AudioServer.OutputDevice != "Default") Fail("Zurück zu „wie Windows“ geht nicht");
        }
        MapKeyPress(Key.Escape);
        await Seconds(0.2);
        s.SetPaused(false);
        await Resize(whole.X, whole.Y, 1);
        Defaults();
        await Seconds(0.3);
        Shot("wohl_18_vorgabe");
    }

    private static Button NamedButton(Node top, string text) => AllBelow(top).OfType<Button>().First(b => b.Text == text && b.IsVisibleInTree());
}
