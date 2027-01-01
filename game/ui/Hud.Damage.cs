using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Reiter des Chats: „Allgemein“ und „Schaden“ (was einen traf und was man traf). Zu sehen sind sie nur, solange der Chat offen ist; von selbst zeigt
/// sich das Protokoll nie. Gewechselt wird mit der Maus oder mit Strg und Tab.
/// </summary>
public partial class Hud
{
    private readonly ChatScroll _damageScroll = new(MaxChatLines, DamageLog.MaxLines);
    private readonly Button[] _chatTabs = new Button[2];
    private readonly Label[] _damageLines = new Label[MaxChatLines];
    private HBoxContainer _chatTabRow = null!;
    private VBoxContainer _damageColumn = null!;
    private int _damageSeen = -1;
    private bool _damageTab;

    /// <summary>Was das Protokoll zeigt.</summary>
    public DamageLog? Damage { get; set; }

    public bool DamageShown => ChatOpen && _damageTab;

    /// <summary>Für den Probelauf: die Zeilen, die gerade dastehen.</summary>
    public string[] DamageWindow => DamageShown ? [.. System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(_damageLines, l => l.Visible), l => l.Text)] : [];
    public Button[] ChatTabsForTest => _chatTabs;

    private void BuildDamage(Control root)
    {
        _damageColumn = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End, Visible = false };
        _damageColumn.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _damageColumn.GrowVertical = Control.GrowDirection.Begin;
        _damageColumn.AddThemeConstantOverride("separation", 0);
        root.AddChild(_damageColumn);
        for (int i = 0; i < _damageLines.Length; i++)
        {
            var line = _damageLines[i] = Speech.Own(Over());
            (line.Visible, line.AutowrapMode) = (false, TextServer.AutowrapMode.WordSmart);
            _damageColumn.AddChild(line);
        }
        _chatTabRow = new HBoxContainer { Visible = false, Theme = UiTheme.Window };
        _chatTabRow.AddThemeConstantOverride("separation", 4);
        root.AddChild(_chatTabRow);
        foreach (var (at, text) in new[] { (0, "Allgemein"), (1, "Schaden") })
        {
            var tab = _chatTabs[at] = new Button { Text = text, ToggleMode = true, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 34) };
            tab.Pressed += () => ChooseChatTab(at == 1);
            _chatTabRow.AddChild(tab);
        }
    }

    /// <summary>Den Reiter wählen; er bleibt, bis man einen anderen wählt.</summary>
    public void ChooseChatTab(bool damage)
    {
        _damageTab = damage;
        _damageScroll.ToEnd();
        _scrollback.ToEnd();
        ShowChatWindow();
    }

    private void PlaceDamage(float under)
    {
        // rechts neben dem Eingabefeld: Darüber stünden die Reiter auf dem Verlauf
        _chatTabRow.Position = new Vector2(ChatLeft + ChatWidth + 8, _root.Size.Y + under - 34);
        (_damageColumn.OffsetLeft, _damageColumn.OffsetRight, _damageColumn.OffsetTop, _damageColumn.OffsetBottom) = (_chatLog.OffsetLeft, _chatLog.OffsetRight, _chatLog.OffsetTop, _chatLog.OffsetBottom);
        foreach (var line in _damageLines) line.CustomMinimumSize = new Vector2(_chatWide, 0);
    }

    /// <summary>Reiter und Protokoll nach dem Stand des Chats; gibt zurück, wie viele neuere Zeilen darunter liegen.</summary>
    private int ShowDamage()
    {
        bool on = DamageShown;
        _chatTabRow.Visible = ChatOpen;
        _chatTabs[0].SetPressedNoSignal(!_damageTab);
        _chatTabs[1].SetPressedNoSignal(_damageTab);
        _damageColumn.Visible = on;
        _chatLog.Visible = !on;
        if (!on || Damage is null) return 0;
        while (_damageScroll.Count < Damage.Lines.Count) _damageScroll.Add();
        _damageSeen = Damage.Version;
        var (from, to) = _damageScroll.Window;
        for (int i = 0; i < _damageLines.Length; i++)
        {
            var label = _damageLines[i];
            bool used = from + i < to;
            label.Visible = used || Damage.Lines.Count == 0 && i == 0;
            if (!label.Visible) continue;
            if (!used)
            {
                label.Text = Core.Language.Lang.Say("Noch kein Schaden.");
                label.RemoveThemeColorOverride("font_color");
                continue;
            }
            var line = Damage.Lines[from + i];
            label.Text = line.Shown;
            label.AddThemeColorOverride("font_color", line.Hit.Mine ? line.Hit.Amount <= 0 ? UiTheme.LightSoft : UiTheme.WarnLight : new Color("c9dca6"));
        }
        return _damageScroll.Below;
    }

    /// <summary>In jedem Bild: Kam etwas dazu, während man es ansieht?</summary>
    private void StepDamage()
    {
        if (DamageShown && Damage is { } log && log.Version != _damageSeen) ShowChatWindow();
    }
}
