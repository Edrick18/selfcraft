using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Server;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Weltregeln (Schritt „WorldRules“): die Seite „Neue Welt“ mit Vorlagen und allen Gruppen in zwei Bildgrößen, Bedienung mit Maus, Rad und Tasten,
/// eine Welt mit eigenen Regeln erstellen und wieder laden, dazu die Seite „Welt“ im Pausenmenü.
/// </summary>
public partial class Probe
{
    private static readonly Vector2I[] RuleScreens = [new(1280, 720), new(1920, 1080)];

    private async Task WorldRulesMenu()
    {
        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        var window = GetWindow();
        var whole = window.Size;
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.4);
            string end = $"_{size.X}";
            Shot("regeln_01_start" + end);
            var page = menu.ShowNewWorld();
            foreach (var preset in WorldPresets.All)
            {
                page.Choose(preset);
                await Seconds(0.2);
                InView(page.Frame, preset.Name + end);
                Shot($"regeln_02_{preset.Key}{end}");
            }
            page.Choose(WorldPresets.All[^1]);
            page.ChooseOwn();
            foreach (var group in Enum.GetValues<RuleGroup>())
            {
                page.Rules.ShowGroup(group);
                await Seconds(0.2);
                InView(page.Frame, RuleGroups.NameOf(group) + end);
                double inside = page.Rules.Scroll.GetChild<Control>(0).Size.Y, seen = page.Rules.Scroll.Size.Y;
                Note($"  {RuleGroups.NameOf(group)}{end}: Regeln {inside:0} hoch, zu sehen {seen:0}{(inside > seen ? ", rollt" : "")}");
                foreach (var row in page.Rules.Rows.Where(r => r.Rule.Group == group)) Narrow(row);
                Shot($"regeln_03_{(int)group}_{group}{end}");
            }
            page.Close();
            await Seconds(0.2);
        }

        // Größere Oberfläche: Das Spiel hat dafür keine Einstellung, die Seite kommt trotzdem damit zurecht
        window.ContentScaleFactor = 1.5f;
        var large = menu.ShowNewWorld();
        large.ChooseOwn();
        large.Rules.ShowGroup(RuleGroup.Land);
        await Seconds(0.4);
        InView(large.Frame, "Oberfläche 150 %");
        Shot("regeln_03_gross_150");
        large.Rules.Scroll.EnsureControlVisible(large.Rules.Rows.First(r => r.Rule.Key == "gebirge"));
        await Seconds(0.3);
        Shot("regeln_03_gross_150_gerollt");
        large.Close();
        window.ContentScaleFactor = 1;

        window.Size = RuleScreens[0];
        await Seconds(0.3);
        await UseNewWorld(menu);
        window.Size = whole;
        await Seconds(0.3);
        await RulesSurvive(menu);
    }

    /// <summary>Der Rahmen muss ganz im Bild liegen.</summary>
    private void InView(Control frame, string what)
    {
        var rect = frame.GetGlobalRect();
        if (!GetViewport().GetVisibleRect().Encloses(rect)) Fail($"{what}: Das Fenster ragt aus dem Bild ({rect})");
    }

    /// <summary>Jede Stufe der Regel muss in ihr Feld passen, sonst rückten beim Umschalten die Pfeile.</summary>
    private void Narrow(RuleRow row)
    {
        float left = row.GetGlobalRect().Position.X, right = row.GetGlobalRect().End.X;
        var widths = new List<float>();
        foreach (var choice in row.Rule.Choices) widths.Add(ThemeDB.FallbackFont.GetStringSize(choice.Text, HorizontalAlignment.Left, -1, 15).X);
        if (!row.Rule.IsSwitch && widths.Max() > 230) Fail($"{row.Rule.Name}: Die Stufe „{row.Rule.Choices[widths.IndexOf(widths.Max())].Text}“ ist {widths.Max():0} breit, Platz sind 230");
        if (right - left < 600) Fail($"{row.Rule.Name}: Die Zeile ist nur {right - left:0} breit");
    }

    private RuleRow Row(RuleList list, string key) => list.Rows.First(r => r.Rule.Key == key);

    /// <summary>Klicken, rollen und tippen wie ein Spieler.</summary>
    private async Task UseNewWorld(MainMenu menu)
    {
        var page = menu.ShowNewWorld();
        await Seconds(0.2);
        page.Choose(WorldPresets.All[0]);
        page.ChooseOwn();

        // Der Pfeil unter der Maus
        page.Rules.ShowGroup(RuleGroup.Player);
        await Seconds(0.2);
        var heal = Row(page.Rules, "heilung");
        await Click(ArrowOf(heal, "▶"));
        if (heal.Shown.Value != 1.5 || page.Settings.HealthRegenSpeed != 1.5f) Fail($"Klick auf ▶: Heilung steht auf {heal.Shown.Text}");
        await Click(ArrowOf(heal, "◀"));
        await Click(ArrowOf(heal, "◀"));
        if (page.Settings.HealthRegenSpeed != 0.5f) Fail($"Zweimal ◀: Heilung steht auf {heal.Shown.Text}");

        // Das Rad rollt nur, über Pfeilen wie über Schaltern
        page.Rules.ShowGroup(RuleGroup.Land);
        GetWindow().Size = new Vector2I(1024, 600); // so niedrig, dass die Gruppe sicher rollt
        await Seconds(0.3);
        var before = WorldPresets.Copy(page.Settings);
        var over = ArrowOf(Row(page.Rules, "regen"), "▶").GetGlobalRect().GetCenter();
        for (int i = 0; i < 4; i++)
        {
            MapMouse(over);
            MapMouse(over, MouseButton.WheelDown);
            MapMouse(over, MouseButton.WheelDown, false);
            await Seconds(0.1);
        }
        if (page.Rules.Scroll.ScrollVertical == 0) Fail("Das Rad über einem Pfeil rollt die Liste nicht");
        InView(page.Frame, "niedriges Fenster");
        Shot("regeln_04_1024_gerollt");
        page.Rules.ShowGroup(RuleGroup.Map);
        await Seconds(0.1);
        over = Row(page.Rules, "karte").Switch!.GetGlobalRect().GetCenter();
        foreach (var wheel in new[] { MouseButton.WheelDown, MouseButton.WheelUp })
        {
            MapMouse(over);
            MapMouse(over, wheel);
            MapMouse(over, wheel, false);
            await Seconds(0.1);
        }
        if (!WorldPresets.Same(before, page.Settings)) Fail("Das Mausrad hat eine Regel verstellt");
        GetWindow().Size = RuleScreens[0];
        await Seconds(0.2);

        // Ein Schalter sperrt, was ohne ihn nichts bewirkt
        await Click(Row(page.Rules, "karte").Switch!);
        if (page.Settings.AllowMap) Fail("Klick auf den Schalter „Karte erlaubt“ wirkt nicht");
        if (Row(page.Rules, "kartenfarbe").Usable) Fail("Ohne Karte ist ihre Farbe noch wählbar");
        Shot("regeln_05_gesperrt");

        // Tastatur: rechts und links stellt um, runter geht eine Zeile weiter, Eingabe kippt den Schalter
        // (die eingebauten Tastenbefehle hören sonst nur auf das Gerät des Spielers, nicht auf das des Probelaufs)
        foreach (string action in new[] { "ui_left", "ui_right", "ui_up", "ui_down", "ui_accept" })
            foreach (var key in InputMap.ActionGetEvents(action)) key.Device = -1;
        page.Rules.ShowGroup(RuleGroup.Survival);
        await Seconds(0.1);
        Row(page.Rules, "hunger").GrabFocus();
        MapKeyPress(Key.Right);
        await Seconds(0.1);
        MapKeyPress(Key.Down);
        await Seconds(0.1);
        MapKeyPress(Key.Left);
        await Seconds(0.1);
        if (page.Settings.HungerSpeed != 1.5f || page.Settings.FoodSpoilSpeed != 0.5f)
            Fail($"Tasten: Hunger {page.Settings.HungerSpeed}, Verderben {page.Settings.FoodSpoilSpeed} statt 1,5 und 0,5");
        Shot("regeln_06_tastatur");
        Row(page.Rules, "kellerfelder").GrabFocus();
        MapKeyPress(Key.Enter);
        await Seconds(0.1);
        if (!page.Settings.UndergroundFarming) Fail("Eingabe kippt den Schalter nicht");

        // Eigene Regeln überstehen einen Blick auf eine Vorlage; „Zurücksetzen“ räumt alles auf
        var own = WorldPresets.Copy(page.Settings);
        page.Choose(WorldPresets.All[1]);
        await Seconds(0.2);
        Shot("regeln_07_vorlage_nach_eigenen");
        page.ChooseOwn();
        if (!WorldPresets.Same(own, page.Settings)) Fail("Die eigenen Regeln sind nach dem Blick auf eine Vorlage weg");
        page.ResetAll();
        await Seconds(0.1);
        if (WorldPresets.Changed(page.Settings).Any()) Fail("„Zurücksetzen“ lässt etwas übrig");
        MapKeyPress(Key.Escape);
        await Seconds(0.2);
        if (IsInstanceValid(page) && page.Visible) Fail("Esc schließt die Seite „Neue Welt“ nicht");
    }

    private static Button ArrowOf(Node node, string text)
    {
        foreach (var child in node.FindChildren("*", nameof(Button), true, false))
            if (child is Button b && b.Text == text) return b;
        throw new Exception($"kein Knopf {text}");
    }

    private async Task Click(Control what)
    {
        var at = what.GetGlobalRect().GetCenter();
        MapMouse(at);
        await Frame();
        MapMouse(at, MouseButton.Left);
        await Frame();
        MapMouse(at, MouseButton.Left, false);
        await Seconds(0.1);
    }

    /// <summary>Eine Welt mit eigenen Regeln erstellen, verlassen und wieder laden: Die Regeln stehen noch da.</summary>
    private async Task RulesSurvive(MainMenu menu)
    {
        string called = Core.Language.Lang.Say("Neue Welt"), folder = called.Replace(' ', '_');
        foreach (string old in Directory.GetDirectories(Main.SavesDirectory, folder + "*")) Directory.Delete(old, true); // im Ordner des Probelaufs
        var page = menu.ShowNewWorld();
        page.Choose(WorldPresets.All[2]);
        page.ChooseOwn();
        foreach (var rule in WorldRules.All.Where(r => r.Key is "tod" or "monatslaenge" or "erz" or "karte" or "waerme")) page.Set(rule, rule.Choices[0]);
        var want = WorldPresets.Copy(page.Settings);
        page.Finish();
        for (int round = 1; round <= 2; round++)
        {
            var s = _main.Session ?? throw new Exception("Welt wurde nicht gestartet");
            if (s.Server is not { } server || !WorldPresets.Same(want, server.Info.Settings)) Fail($"Runde {round}: Die Welt hat andere Regeln als gewählt");
            Note($"Runde {round}: {WorldPresets.Changed(want).Count()} geänderte Regeln in der Welt „{s.Client.WorldName}“");
            await Seconds(1);
            s.SetProcess(false); // sonst meldet die Sitzung im selben Bild noch „Verbindung verloren“ und öffnet ein zweites Menü
            s.Shutdown();
            if (round == 1) _main.StartLocal(folder, called, null, "Probe");
            if (round == 1) s.QueueFree();
        }
        _main.ShowMenu(null);
        await Seconds(0.5);
    }

    private async Task WorldRulesPage(GameSession s)
    {
        var window = s.GetWindow();
        var whole = window.Size;
        s.Client.SendChat("/zeit 11");
        s.SetInventoryOpen(false);
        s.SetPaused(true);
        await Seconds(0.3);
        Shot("regeln_10_pause");

        // Umstellen geht über den Befehl; ob die Welt danach anders ist, sagt der Server
        string sent = "";
        s.Pause.Command += text => sent = text;
        s.Pause.ShowWorldPage();
        s.Pause.RuleList.ShowGroup(RuleGroup.Player);
        await Seconds(0.3);
        await Click(ArrowOf(Row(s.Pause.RuleList, "heilung"), "▶"));
        if (sent != "/regel heilung × 1,5") Fail($"Die Seite „Welt“ schickt „{sent}“ statt „/regel heilung × 1,5“");
        for (double waited = 0; waited < 2 && s.Client.Rules.HealthRegenSpeed != 1.5f; waited += 0.1) await Seconds(0.1);
        if (s.Client.Rules.HealthRegenSpeed == 1.5f)
        {
            await Seconds(0.1);
            if (Row(s.Pause.RuleList, "heilung").Shown.Value != 1.5) Fail("Die Seite „Welt“ zeigt die neue Stufe nicht");
            s.Client.SendChat("/regel heilung × 1");
        }
        else Fail("/regel hat die Regel nicht geändert");

        // Eine Welt mit eigenen Regeln, wie ein Admin und wie ein Gast sie sieht
        var real = s.Pause.Rules;
        var shown = WorldPresets.All[2].Create();
        shown.AllowMap = false;
        shown.DaysPerMonth = 12;
        s.Pause.Rules = () => shown;
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            foreach (var group in new[] { RuleGroup.Player, RuleGroup.Time, RuleGroup.Land })
            {
                s.Pause.RuleList.ShowGroup(group);
                await Seconds(0.3);
                InView(s.Pause.WorldPage, $"Seite „Welt“ {size.X}");
                Shot($"regeln_11_welt_{group}_{size.X}");
            }
        }
        window.Size = whole;
        if (Row(s.Pause.RuleList, "erz").Usable || !Row(s.Pause.RuleList, "hunger").Usable) Fail("Seite „Welt“: Erz steht fest, Hunger nicht");
        MapKeyPress(Key.Escape);
        await Seconds(0.2);
        if (!s.Pause.Visible || s.Pause.WorldPage.Visible) Fail("Esc geht von der Seite „Welt“ erst zurück zum Pausenmenü");
        s.SetPaused(false);
        s.Pause.Rules = real;

        var guest = new PauseMenu(false) { WorldName = "Probewelt", CanChangeRules = false, Rules = () => shown };
        s.AddChild(guest);
        guest.ShowWorldPage();
        await Seconds(0.3);
        if (guest.RuleList.Rows.Any(r => r.Usable)) Fail("Ein Gast kann Regeln umstellen");
        Shot("regeln_12_welt_gast");
        guest.QueueFree();
        await Seconds(0.2);
    }
}
