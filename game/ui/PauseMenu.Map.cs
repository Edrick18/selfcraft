using System;
using Godot;
using Selfcraft.Core.Maps;

namespace Selfcraft.Game.Ui;

/// <summary>Pausenmenü, Seite „Karte“: kleine Karte an oder aus, Größe und Zoom beider Karten.</summary>
public partial class PauseMenu
{
    private Control _mainPage = null!, _mapPage = null!, _mapSettings = null!;
    private Label _mapForbidden = null!;
    private CheckButton _miniShown = null!;
    private readonly System.Collections.Generic.List<Action> _refresh = [];

    /// <summary>Erlaubt die Welt eine Karte? Sonst steht auf der Seite, warum es nichts einzustellen gibt.</summary>
    public Func<bool> MapAllowed { get; set; } = () => true;

    /// <summary>Die Seite „Karte“ ging auf oder zu: Solange zeigt sich die kleine Karte vor dem Menü.</summary>
    public event Action<bool>? MapPageShown;

    /// <summary>Etwas schmaler als die Hauptseite: Rechts oben steht so lange die kleine Karte, bis zu drei Zehntel des Bildes breit.</summary>
    private const int MapPageWidth = 388;

    private void BuildMapPage(Control parent, Control mainPage)
    {
        _mainPage = mainPage;
        var (page, col) = MakePage(parent, "Karte", MapPageWidth);
        page.Visible = false;
        _mapPage = page;

        _mapForbidden = new Label
        {
            Text = "In dieser Welt gibt es keine Karte. Ein Admin kann sie mit /karte an erlauben.",
            HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(MapPageWidth, 0),
        };
        col.AddChild(_mapForbidden);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        col.AddChild(_mapSettings = box);
        AddSlider(box, "Große Karte: Zoom", ZoomSteps(MapRules.MinZoom), ZoomSteps(MapRules.MaxZoom), 1, () => ZoomSteps(GameSettings.MapZoom), v => GameSettings.MapZoom = Zoom(v), v => $"{Zoom(v) * 100:0} %");
        AddSlider(box, "Große Karte: Fenster", MapRules.MinWindow, MapRules.MaxWindow, MapRules.WindowStep, () => GameSettings.MapWindow, v => GameSettings.MapWindow = (int)v, v => $"{v:0} %");
        _miniShown = new CheckButton { Text = "Kleine Karte (F6)", CustomMinimumSize = new Vector2(0, 40) };
        _miniShown.AddThemeFontOverride("font", UiFont.Text);
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            _miniShown.AddThemeColorOverride(state, UiTheme.Light); // im Theme ist die Schrift gedrückter Knöpfe dunkel, hier liegt sie auf dunklem Holz
        _miniShown.Toggled += on => GameSettings.MiniMapShown = on;
        _refresh.Add(() => _miniShown.SetPressedNoSignal(GameSettings.MiniMapShown));
        box.AddChild(_miniShown);
        AddSlider(box, "Kleine Karte: Größe", MapRules.MinMiniSize, MapRules.MaxMiniSize, MapRules.MiniSizeStep, () => GameSettings.MiniMapSize, v => GameSettings.MiniMapSize = (int)v, v => $"{v:0}");
        AddSlider(box, "Kleine Karte: Zoom", ZoomSteps(MapRules.MinMiniZoom), ZoomSteps(MapRules.MaxMiniZoom), 1, () => ZoomSteps(GameSettings.MiniMapZoom), v => GameSettings.MiniMapZoom = Zoom(v), v => $"{Zoom(v) * 100:0} %");
        col.AddChild(MakeButton("Zurück", () => Back()));

        VisibilityChanged += () =>
        {
            if (!Visible) Back(); // das nächste Mal wieder von vorn
        };
    }

    /// <summary>Zoom als Zahl der Rasten ab 100 %, damit der Regler überall gleich fein ist.</summary>
    private static double ZoomSteps(double zoom) => Math.Round(Math.Log(zoom) / Math.Log(MapRules.ZoomStep));

    private static double Zoom(double steps) => Math.Pow(MapRules.ZoomStep, steps);

    private void AddSlider(Control parent, string text, double min, double max, double step, Func<double> read, Action<double> write, Func<double, string> show)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 32) };
        row.AddThemeConstantOverride("separation", 12);
        row.AddChild(new Label { Text = text, CustomMinimumSize = new Vector2(170, 0), VerticalAlignment = VerticalAlignment.Center });
        var slider = new HSlider
        {
            MinValue = min, MaxValue = max, Step = step, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        var value = new Label { CustomMinimumSize = new Vector2(56, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        slider.ValueChanged += v =>
        {
            write(v);
            value.Text = show(v);
        };
        _refresh.Add(() =>
        {
            slider.SetValueNoSignal(read());
            value.Text = show(slider.Value);
        });
        row.AddChild(slider);
        row.AddChild(value);
        parent.AddChild(row);
    }

    public void ShowMapPage()
    {
        bool allowed = MapAllowed();
        _mapForbidden.Visible = !allowed;
        _mapSettings.Visible = allowed;
        foreach (var refresh in _refresh) refresh();
        _mainPage.Visible = false;
        _mapPage.Visible = true;
        MapPageShown?.Invoke(allowed);
    }

    /// <summary>Von der Seite „Karte“ oder „Welt“ oder aus den Einstellungen zurück; falsch, wenn nichts davon offen war.</summary>
    public bool Back()
    {
        if (_settings is not null)
        {
            _settings.Close();
            return true;
        }
        if (_openPage.Visible)
        {
            CloseOpenPage(); // PauseMenu.Open.cs
            return true;
        }
        if (CloseRecordPage()) return true; // PauseMenu.Record.cs
        if (_worldPage.Visible)
        {
            _worldPage.Visible = false;
            _mainPage.Visible = true;
            return true;
        }
        if (!_mapPage.Visible) return false;
        _mapPage.Visible = false;
        _mainPage.Visible = true;
        MapPageShown?.Invoke(false);
        return true;
    }
}
