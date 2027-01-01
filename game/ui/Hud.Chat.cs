using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;

namespace Selfcraft.Game.Ui;

/// <summary>Chat: im Verlauf blättern (Mausrad, Bild auf und ab) und frühere Eingaben zurückholen (Pfeil hoch und runter).</summary>
public partial class Hud
{
    private const int KeptChatLines = 300, WheelLines = 3;

    private readonly ChatScroll _scrollback = new(MaxChatLines, KeptChatLines);
    private readonly ChatTyped _typed = new();
    private Label _newer = null!; // wie viele Zeilen darunter noch kommen

    /// <summary>Für den Probelauf: die Zeilen, die im Ausschnitt stehen.</summary>
    public string[] ChatWindow
    {
        get
        {
            var (from, to) = _scrollback.Window;
            return [.. _chatLines.GetRange(from, to - from).ConvertAll(l => l.Line.Text)];
        }
    }

    /// <summary>Für den Probelauf: das Eingabefeld.</summary>
    public LineEdit ChatInputForTest => _chatInput;

    private void BuildChatReading(Control root)
    {
        _newer = Speech.Own(Over(13));
        _newer.Visible = false;
        _newer.HorizontalAlignment = HorizontalAlignment.Right;
        _newer.AddThemeColorOverride("font_color", UiTheme.LightSoft);
        root.AddChild(_newer);
        _chatInput.GuiInput += e =>
        {
            if (!MouseCapture.Accepts(e)) return;
            bool Pressed(StringName action) => e.IsActionPressed(action, allowEcho: true);
            if (Pressed("ui_up")) Recall(_typed.Older(_chatInput.Text));
            else if (Pressed("ui_down")) Recall(_typed.Newer());
            else if (Pressed("ui_page_up")) ScrollChat(MaxChatLines - 2);
            else if (Pressed("ui_page_down")) ScrollChat(2 - MaxChatLines);
            else return;
            _chatInput.AcceptEvent();
        };
    }

    private void Recall(string? text)
    {
        if (text is null) return;
        _chatInput.Text = text;
        _chatInput.CaretColumn = text.Length;
    }

    /// <summary>Das Mausrad gehört dem Verlauf, solange der Chat offen ist, gleich wo der Zeiger steht: Die Maus ist da meist eingefangen.</summary>
    public override void _Input(InputEvent e)
    {
        if (ChatOpen && MouseCapture.Accepts(e) && e is InputEventKey { CtrlPressed: true } && e.IsActionPressed("ui_focus_next")) // Strg und Tab
        {
            ChooseChatTab(!_damageTab); // Hud.Damage.cs
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!ChatOpen || !MouseCapture.Accepts(e) || e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel) return;
        ScrollChat(wheel.ButtonIndex == MouseButton.WheelUp ? WheelLines : -WheelLines);
        GetViewport().SetInputAsHandled();
    }

    private void ScrollChat(int lines)
    {
        if ((DamageShown ? _damageScroll : _scrollback).Move(lines)) ShowChatWindow();
    }

    /// <summary>Nur der Ausschnitt steht in der Spalte; der Rest ist aufgehoben.</summary>
    private void ShowChatWindow()
    {
        var (from, to) = _scrollback.Window;
        for (int i = 0; i < _chatLines.Count; i++)
        {
            bool shown = i >= from && i < to;
            if (_chatLines[i].Line.Visible != shown) _chatLines[i].Line.Visible = shown;
        }
        int damage = ShowDamage(); // Hud.Damage.cs
        int below = DamageShown ? damage : ChatOpen ? _scrollback.Below : 0;
        _newer.Visible = below > 0;
        if (below > 0) _newer.Text = Lang.Say(below == 1 ? "eine neuere Zeile" : $"{below} neuere Zeilen");
    }

    /// <summary>Beim Öffnen und Schließen: wieder ganz unten.</summary>
    private void EndChatReading()
    {
        _typed.Leave();
        _scrollback.ToEnd();
        _damageScroll.ToEnd();
        ShowChatWindow();
    }
}
