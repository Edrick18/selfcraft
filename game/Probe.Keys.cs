using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Tasten frei belegen (Schritt „KeyBinding“). Vor der Welt der Reiter „Tasten“: in vier Bildgrößen auf Deutsch und Englisch (<c>tasten_01_…</c>), Umlegen mit
/// Taste, Kombination, Zusatztaste allein, Maustaste und Rad, Abbruch mit Esc, doppelte Belegung, je Zeile und alles zurücksetzen. In der Welt wirken die neuen
/// Belegungen: laufen, Inventar auf der Seitentaste der Maus, Leistenplatz, Setzen und Abbauen mit Buchstaben, das Lexikon nennt sie (<c>tasten_2…</c>).
/// </summary>
public partial class Probe
{
    private async Task PushMouse(MouseButton button, Vector2? at = null)
    {
        var where = at ?? GetViewport().GetVisibleRect().Size / 2;
        MapMouse(where);
        await Frame();
        MapMouse(where, button);
        await Frame();
        MapMouse(where, button, false);
        await Seconds(0.15);
    }

    /// <summary>Passt der Text dieser Beschriftung in ihre Breite? Abgeschnittenes fiele sonst nur auf dem Bild auf.</summary>
    private void Whole(Control c, string what)
    {
        string text = Shown(c);
        if (text.Length == 0) return;
        bool button = c is Button;
        float wide = c.GetThemeFont("font").GetStringSize(text, HorizontalAlignment.Left, -1, c.GetThemeFontSize("font_size")).X;
        float room = c.Size.X - (button ? 8 : 0);
        if (wide > room + 0.5f) Fail($"{what}: „{text}“ braucht {wide:0} Punkte, hat {room:0}");
    }

    private async Task KeyTabFits(SettingsScreen screen, string end)
    {
        screen.ShowTab(OptionTab.Keys);
        await Seconds(0.4);
        InView(screen.Frame, $"Tasten {end}");
        // Fünf Reiter und die Bildzeit teilen sich eine Zeile
        var meter = screen.Meter.GetGlobalRect();
        if (!screen.Frame.GetGlobalRect().Grow(0.5f).Encloses(meter)) Fail($"Die Bildzeit ragt {end} aus dem Fenster");
        foreach (var tab in Enum.GetValues<OptionTab>())
        {
            Whole(screen.TabButton(tab), $"Reiter {tab} {end}");
            if (screen.TabButton(tab).GetGlobalRect().Intersects(meter)) Fail($"Reiter {tab} {end} liegt unter der Bildzeit");
        }
        Whole(screen.ResetButton, $"Alles zurücksetzen {end}");
        var list = screen.Scroll.GetGlobalRect();
        foreach (var action in KeyActions.All)
        {
            var row = screen.KeyRowOf(action.Action);
            if (row.GetGlobalRect().End.X > list.End.X + 0.5f) Fail($"{action.Action} {end}: Die Zeile ist breiter als die Liste");
            foreach (var label in Below<Label>(row)) Whole(label, $"{action.Action} {end}");
            Whole(row.Handles.Bind, $"{action.Action} {end}");
        }
        Shot($"tasten_01_{end}");
        screen.Scroll.ScrollVertical = 100000;
        await Seconds(0.3);
        Shot($"tasten_01_{end}_unten");
        screen.Scroll.ScrollVertical = 0;
    }

    /// <summary>Vor der Welt: aus dem Hauptmenü in den Reiter „Tasten“.</summary>
    private async Task KeyBindingMenu()
    {
        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        Defaults();
        await Until(() => menu.Scene.IsShown, 20, "die Kulisse steht");
        var window = GetWindow();
        var whole = window.Size;
        await Click(Below<Button>(menu.Board).First(b => b.Atr(b.Text) == Lang.Say("Einstellungen")));
        var screen = menu.OpenSettings();
        await Seconds(1);
        await Click(screen.TabButton(OptionTab.Keys));
        if (screen.Tab != OptionTab.Keys) Fail("Klick auf den Reiter „Tasten“ wirkt nicht");

        int tongue = (int)GameSettings.Options[GameOptions.Language];
        foreach (var language in new[] { 0, 1 })
        {
            GameSettings.Set(GameOptions.Language, language);
            foreach (var size in new Vector2I[] { new(1024, 600), new(1280, 720), new(1600, 900), new(1920, 1080) })
            {
                window.Size = size;
                await Seconds(0.8);
                await KeyTabFits(screen, $"{(language == 0 ? "de" : "en")}_{size.X}x{size.Y}");
            }
        }
        GameSettings.Set(GameOptions.Language, tongue);
        window.Size = whole;
        await Seconds(0.8);

        var binds = GameSettings.Binds;
        async Task<KeyRow> Bring(GameAction action)
        {
            var row = screen.KeyRowOf(action);
            screen.Scroll.EnsureControlVisible(row);
            await Seconds(0.2);
            return row;
        }

        async Task Pick(GameAction action)
        {
            var row = await Bring(action);
            await Click(row.Handles.Bind);
            if (!screen.Waiting) Fail($"Klick auf die Belegung von {action}: das Fenster wartet nicht");
        }

        void Is(GameAction action, KeyBind want, string what)
        {
            if (binds[action] != want) Fail($"{what}: {action} liegt auf {binds[action].Write()} statt {want.Write()}");
            if (screen.Waiting) Fail($"{what}: Das Fenster wartet noch");
        }

        // eine Taste
        await Pick(GameAction.Forward);
        Shot("tasten_02_wartet");
        MapKeyPress(Key.I);
        await Seconds(0.3);
        Is(GameAction.Forward, KeyBind.Key((int)Key.I), "Vorwärts auf I");
        var forward = screen.KeyRowOf(GameAction.Forward);
        if (Shown(forward.Handles.Bind) != "I") Fail($"Die Zeile zeigt „{Shown(forward.Handles.Bind)}“ statt I");
        if (!screen.Count.Contains(Lang.Say("1 Taste geändert."))) Fail($"Unten steht „{screen.Count}“");
        if (!GameSettings.StoredKeys.SequenceEqual(["forward"])) Fail($"Im Abschnitt „keys“ steht: {string.Join(", ", GameSettings.StoredKeys)}");

        // Esc bricht ab, das Fenster bleibt
        await Pick(GameAction.Back);
        MapKeyPress(Key.Escape);
        await Seconds(0.3);
        Is(GameAction.Back, KeyBind.Key((int)Key.S), "Esc");
        if (!IsInstanceValid(screen) || !screen.Visible) Fail("Esc beim Umlegen schließt das Fenster");

        // Kombination, Zusatztaste allein, Zusatztaste beim Halten
        await Pick(GameAction.Drop);
        HoldKey(Key.Ctrl, true);
        await Frame();
        if (!screen.Waiting) Fail("Strg allein belegt schon beim Drücken");
        MapKeyPress(Key.G);
        HoldKey(Key.Ctrl, false);
        await Seconds(0.3);
        Is(GameAction.Drop, KeyBind.Key((int)Key.G, BindMods.Ctrl), "Strg+G");
        await Pick(GameAction.Map);
        HoldKey(Key.Alt, true);
        await Frame();
        HoldKey(Key.Alt, false);
        await Seconds(0.3);
        Is(GameAction.Map, KeyBind.Key((int)Key.Alt), "Alt allein");
        await Pick(GameAction.Sprint);
        HoldKey(Key.Shift, true);
        await Seconds(0.2);
        HoldKey(Key.Shift, false);
        await Seconds(0.2);
        Is(GameAction.Sprint, KeyBind.Key((int)Key.Shift), "Rennen auf Umschalt, sofort beim Drücken");

        // Maustaste; was man hält, geht nicht aufs Rad
        await Pick(GameAction.Lexicon);
        await PushMouse(MouseButton.Xbutton1);
        Is(GameAction.Lexicon, KeyBind.Button((int)MouseButton.Xbutton1), "Seitentaste");
        await Pick(GameAction.Left);
        await PushMouse(MouseButton.WheelUp);
        if (!screen.Waiting || !binds.IsDefault(GameAction.Left)) Fail("Das Mausrad legt das Laufen um");
        MapKeyPress(Key.J);
        await Seconds(0.3);
        Is(GameAction.Left, KeyBind.Key((int)Key.J), "Nach links auf J");

        // die linke Maustaste selbst: Ihr Loslassen darf das Warten nicht gleich neu beginnen
        await Pick(GameAction.Mark);
        await PushMouse(MouseButton.Left, screen.KeyRowOf(GameAction.Mark).Handles.Bind.GetGlobalRect().GetCenter());
        Is(GameAction.Mark, KeyBind.Button((int)MouseButton.Left), "Linke Maustaste");

        // mit der Tastatur: Enter auf der Zeile, dann die Leertaste; ihr Loslassen darf nicht gleich wieder warten lassen
        // (die eingebauten Tastenbefehle hören sonst nur auf das Gerät des Spielers, nicht auf das des Probelaufs)
        foreach (var key in InputMap.ActionGetEvents("ui_accept")) key.Device = -1;
        (await Bring(GameAction.Sneak)).GrabFocus();
        await Frame();
        MapKeyPress(Key.Enter);
        await Seconds(0.2);
        if (!screen.Waiting) Fail("Enter auf der Zeile beginnt das Umlegen nicht");
        MapKeyPress(Key.Space);
        await Seconds(0.3);
        Is(GameAction.Sneak, KeyBind.Key((int)Key.Space), "Mit der Tastatur");
        GameSettings.ResetBinding(GameAction.Sneak); // sonst läge die Leertaste weiter doppelt
        await Seconds(0.2);

        // doppelt belegt
        await Pick(GameAction.Jump);
        MapKeyPress(Key.E);
        await Seconds(0.3);
        var jump = screen.KeyRowOf(GameAction.Jump);
        int doubled = KeyActions.All.Count(a => binds.Clashes(a.Action).Any());
        if (!jump.Doubled || !screen.Count.Contains(Lang.Say($"{doubled} doppelt belegt."))) Fail($"E für Springen und Inventar fällt nicht auf: „{screen.Count}“");
        jump.EmitSignal(Control.SignalName.MouseEntered);
        await Seconds(0.2);
        if (!screen.Explanation.Contains(Lang.Say("Inventar"))) Fail($"Rechts steht nicht, wer E noch hat: {screen.Explanation}");
        Shot("tasten_03_doppelt");

        // eine Zeile zurück, dann alle
        await Click(jump.Handles.Back);
        await Seconds(0.3);
        if (!binds.IsDefault(GameAction.Jump) || jump.Doubled) Fail("Der Pfeil an der Zeile stellt Springen nicht zurück");
        await Click(screen.ResetButton);
        await Seconds(0.3);
        if (binds.Changed != 0) Fail($"„Alles zurücksetzen“ lässt {binds.Changed} geändert");
        if (GameSettings.StoredKeys.Length > 0) Fail($"Nach dem Zurücksetzen steht in „keys“ noch: {string.Join(", ", GameSettings.StoredKeys)}");
        if (!screen.ResetButton.Disabled) Fail("Nach dem Zurücksetzen ist der Knopf noch an");

        MapKeyPress(Key.Escape);
        await Seconds(0.3);
        if (IsInstanceValid(screen) && screen.Visible) Fail("Esc schließt die Einstellungen nicht");
    }

    /// <summary>In der Welt: die neuen Belegungen wirken, die alten Tasten nicht mehr.</summary>
    private async Task KeyBinding(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        Defaults();
        var feet = await BuildingSite(s);
        var middle = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.SetInventoryOpen(false);
        MouseCapture.Capture();

        async Task<double> Walk(Key key)
        {
            s.Player.Teleport(middle);
            s.Player.Body.Yaw = 0;
            s.Player.Body.Pitch = 0;
            await Seconds(0.5);
            var from = s.Player.WorldPosition;
            HoldKey(key, true);
            await Seconds(0.7);
            HoldKey(key, false);
            await Seconds(0.4);
            return (s.Player.WorldPosition - from).Length;
        }

        double old = await Walk(Key.W);
        if (old < 1) Fail($"Mit den Vorgaben läuft W nicht ({old:0.00} Blöcke)");
        GameSettings.Bind(GameAction.Forward, KeyBind.Key((int)Key.I));
        double now = await Walk(Key.I), gone = await Walk(Key.W);
        Note($"Laufen: W vorher {old:0.00}, I nach dem Umlegen {now:0.00}, W danach {gone:0.00} Blöcke");
        if (now < 1 || gone > 0.2) Fail($"Umgelegtes Laufen: I {now:0.00}, W {gone:0.00}");

        // Inventar auf der Seitentaste: auf, über dem Fenster wieder zu; E tut nichts mehr
        GameSettings.Bind(GameAction.Inventory, KeyBind.Button((int)MouseButton.Xbutton1));
        MapKeyPress(Key.E);
        await Seconds(0.4);
        if (s.InventoryScreen.IsOpen) Fail("E öffnet noch das Inventar");
        await PushMouse(MouseButton.Xbutton1);
        await Seconds(0.4);
        if (!s.InventoryScreen.IsOpen) Fail("Die Seitentaste öffnet das Inventar nicht");
        Shot("tasten_20_inventar");
        await PushMouse(MouseButton.Xbutton1);
        await Seconds(0.4);
        if (s.InventoryScreen.IsOpen) Fail("Die Seitentaste schließt das Inventar nicht");
        s.SetInventoryOpen(false);
        MouseCapture.Capture();

        // Leistenplatz und Nebenhand
        GameSettings.Bind(GameAction.Slot1, KeyBind.Key((int)Key.P));
        client.SelectSlot(5);
        await Until(() => client.Inventory.Selected == 5, 3, "Platz 6");
        MapKeyPress(Key.P);
        await Until(() => client.Inventory.Selected == 0, 3, "P wählt den ersten Platz");
        client.SelectSlot(5);
        await Until(() => client.Inventory.Selected == 5, 3, "Platz 6");
        MapKeyPress(Key.Key1);
        await Seconds(0.4);
        if (client.Inventory.Selected != 5) Fail("1 wählt noch den ersten Platz");
        client.SelectSlot(0);

        // Setzen und Abbauen mit Buchstaben
        server.SetSlotForTest("Probe", 0, new ItemStack(Soil.Dirt(2), 8));
        await Until(() => client.Inventory[0].Id == Soil.Dirt(2), 3, "Erde in der Hand");
        GameSettings.Bind(GameAction.Use, KeyBind.Key((int)Key.K));
        GameSettings.Bind(GameAction.Attack, KeyBind.Key((int)Key.L));
        s.Player.Teleport(middle);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.75;
        await Until(() => s.Player.Target is not null, 3, "Blick auf den Boden");
        await Seconds(0.3);
        var spot = s.Player.Target!.Value;
        var above = spot.Block.Offset(spot.NormalX, spot.NormalY, spot.NormalZ);
        MapKeyPress(Key.K);
        await Until(() => client.World.GetBlock(above) != BlockIds.Air, 3, "K setzt einen Block");
        await Seconds(0.3);
        HoldKey(Key.L, true);
        await Until(() => client.World.GetBlock(above) == BlockIds.Air, 8, "L gehalten baut ihn wieder ab");
        HoldKey(Key.L, false);
        await Seconds(0.3);

        // Halten: Benutzen auf K isst, die rechte Maustaste nicht mehr
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Bread, 3));
        await Until(() => client.Inventory.CountOf(ItemIds.Bread) == 3, 3, "Brot in der Hand");
        client.SendChat("/satt 100");
        await Until(() => client.Stats is { Satiety: < 200 }, 3, "hungrig");
        s.Player.Body.Pitch = 0.5; // in die Luft: nur essen
        await Seconds(0.3);
        var centre = GetViewport().GetVisibleRect().Size / 2;
        MapMouse(centre, MouseButton.Right);
        await Seconds(2.5);
        MapMouse(centre, MouseButton.Right, false);
        if (client.Inventory.CountOf(ItemIds.Bread) != 3) Fail("Die rechte Maustaste isst noch, obwohl Benutzen auf K liegt");
        HoldKey(Key.K, true);
        await Until(() => client.Inventory.CountOf(ItemIds.Bread) == 2, 8, "K gehalten isst ein Brot");
        HoldKey(Key.K, false);
        await Seconds(0.3);

        // Ecken der Leiste mit langen Belegungen
        GameSettings.Bind(GameAction.Inventory, KeyBind.Key((int)Key.E));
        GameSettings.Bind(GameAction.Slot1, KeyBind.Button((int)MouseButton.Xbutton1));
        GameSettings.Bind(GameAction.Slot2, KeyBind.Key((int)Key.Q, BindMods.Ctrl));
        GameSettings.Bind(GameAction.Slot3, KeyBind.Key((int)Key.Space));
        GameSettings.Bind(GameAction.Slot4, KeyBind.Key((int)Key.Q, BindMods.Ctrl | BindMods.Shift | BindMods.Alt));
        GameSettings.Bind(GameAction.Slot5, KeyBind.Button((int)MouseButton.WheelUp));
        GameSettings.Bind(GameAction.SwapHands, KeyBind.Button((int)MouseButton.Xbutton2));
        await Seconds(0.5);
        foreach (int i in new[] { 0, 1, 2, 3, 4, 10 })
        {
            var label = s.Hud.KeyLabelForProbe(i);
            float wide = label.GetThemeFont("font").GetStringSize(label.Text, HorizontalAlignment.Left, -1, label.GetThemeFontSize("font_size")).X;
            if (label.Position.X + wide > label.GetParent<Control>().Size.X) Fail($"Ecke {i + 1}: „{label.Text}“ ist breiter als das Feld ({wide:0})");
        }
        if (s.Hud.KeyLabelForProbe(0).Text != "M4" || s.Hud.KeyLabelForProbe(1).Text != "C+Q") Fail($"Ecken: „{s.Hud.KeyLabelForProbe(0).Text}“, „{s.Hud.KeyLabelForProbe(1).Text}“");
        Shot("tasten_21_leiste");

        // Das Lexikon nennt, was gilt; es geht mit seiner neuen Taste auf und zu
        GameSettings.Bind(GameAction.Lexicon, KeyBind.Key((int)Key.Y));
        MapKeyPress(Key.H);
        await Seconds(0.4);
        if (s.LexiconScreen.IsOpen) Fail("H öffnet noch das Lexikon");
        MapKeyPress(Key.Y);
        await Until(() => s.LexiconScreen.IsOpen, 3, "Y öffnet das Lexikon");
        s.LexiconScreen.ShowPage("guide:steuerung");
        await Seconds(0.8);
        var shown = string.Join("\n", Below<Label>(s.LexiconScreen).Where(l => l.IsVisibleInTree()).Select(l => Seen(l, l.Text)));
        if (shown.Contains('~')) Fail("Im Lexikon steht noch ein Name zwischen Tilden");
        if (s.LexiconScreen.Overflow() is { } spill) Fail($"Lexikon Steuerung: {spill}");
        Shot("tasten_22_lexikon");
        GameSettings.Bind(GameAction.Forward, KeyBind.Key((int)Key.O));
        await Seconds(0.8);
        var again = string.Join("\n", Below<Label>(s.LexiconScreen).Where(l => l.IsVisibleInTree()).Select(l => Seen(l, l.Text)));
        if (again == shown) Fail("Die offene Seite folgt dem Umlegen nicht");
        MapKeyPress(Key.Y);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Y schließt das Lexikon");

        // alles zurück: W läuft wieder
        GameSettings.ResetBindings();
        if (GameSettings.StoredKeys.Length > 0) Fail($"Nach dem Zurücksetzen steht in „keys“ noch: {string.Join(", ", GameSettings.StoredKeys)}");
        MouseCapture.Capture();
        double back = await Walk(Key.W);
        if (back < 1) Fail($"Nach dem Zurücksetzen läuft W nicht ({back:0.00})");
        server.ClearInventoryForTest("Probe");
        Defaults();
    }
}
