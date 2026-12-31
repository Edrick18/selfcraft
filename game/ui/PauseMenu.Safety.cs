using System;
using Godot;
using Selfcraft.Core.Language;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Pausenmenü: beschädigte Dateien und ein Stand, der sich nicht speichern lässt. Beides steht auf einer Tafel links neben dem Menü und nur hier, nie über
/// dem laufenden Spiel.
/// </summary>
public partial class PauseMenu
{
    private const float WarningWidth = 360, WarningEdge = 16;

    private PanelContainer _warnBoard = null!;
    private Label _unsaved = null!, _warning = null!;

    /// <summary>Was mit den Dateien der Welt war; leer: nichts.</summary>
    public Func<string> Warning { get; set; } = () => "";

    /// <summary>Die erste Seite und die Tafel daneben (für den Probelauf: Beide müssen ins Bild passen, ohne sich zu decken).</summary>
    public Control MainPage => _mainPage;

    public Control WarnBoard => _warnBoard;

    private void BuildWarning()
    {
        _warnBoard = new PanelContainer { Theme = UiTheme.Window, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _warnBoard.AddThemeStyleboxOverride("panel", UiTheme.Frame(22));
        AddChild(_warnBoard);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        _warnBoard.AddChild(column);
        Label Line()
        {
            var label = Speech.Own(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false });
            label.AddThemeColorOverride("font_color", UiTheme.WarnLight);
            column.AddChild(label);
            return label;
        }
        _unsaved = Line();
        _warning = Line();
        VisibilityChanged += () =>
        {
            if (!Visible) _unsaved.Visible = false;
        };
    }

    private void RefreshWarning()
    {
        string text = Warning();
        if (_warning.Text != text) _warning.Text = text;
        _warning.Visible = text.Length > 0;
        _warnBoard.Visible = _mainPage.Visible && (_warning.Visible || _unsaved.Visible);
        if (!_warnBoard.Visible) return;
        var screen = _warnBoard.GetViewportRect().Size;
        float room = (screen.X - _mainPage.Size.X) / 2 - 2 * WarningEdge;
        _warnBoard.Size = new Vector2(MathF.Floor(Math.Clamp(room, 200, WarningWidth)), 0);
        _warnBoard.Position = new Vector2(WarningEdge, MathF.Floor(Math.Max(WarningEdge, (screen.Y - _warnBoard.Size.Y) / 2)));
    }

    /// <summary>Der Spieler wollte gehen, aber nicht alles ist gespeichert.</summary>
    public void TellUnsaved(string why)
    {
        for (int i = 0; i < 4 && Back(); i++) { } // auf die erste Seite
        _unsaved.Text = Lang.Say("Die Welt ist nicht ganz gespeichert:") + " " + Lang.Say(why) + "\n"
            + Lang.Say("Gehst du noch einmal hinaus, ist verloren, was seit dem letzten Speichern geschah.");
        _unsaved.Visible = true;
    }
}
