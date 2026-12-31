using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game.Ui;

// Der Reiter „Tasten“ hat zwei Listen: Tastatur und Maus oder die Knöpfe des Gamepads. Umgelegt wird beides gleich: Zeile wählen, dann drücken.
public partial class SettingsScreen
{
    private readonly Dictionary<GameAction, KeyRow> _padRows = new();
    private readonly Button[] _keyKinds = new Button[2];
    private Control _keyList = null!, _padList = null!;

    /// <summary>Stehen im Reiter „Tasten“ gerade die Knöpfe des Gamepads?</summary>
    public bool PadShown { get; private set; }

    /// <summary>Für den Probelauf.</summary>
    public KeyRow PadRowOf(GameAction action) => _padRows[action];
    public Button KeyKind(bool pad) => _keyKinds[pad ? 1 : 0];

    private VBoxContainer SplitKeys(VBoxContainer page)
    {
        var kinds = new HBoxContainer();
        kinds.AddThemeConstantOverride("separation", 6);
        page.AddChild(kinds);
        var together = new ButtonGroup();
        foreach (bool pad in new[] { false, true })
        {
            var button = _keyKinds[pad ? 1 : 0] = new Button { Text = pad ? "Gamepad" : "Tastatur und Maus", ToggleMode = true, ButtonGroup = together, CustomMinimumSize = new Vector2(190, 34) };
            button.Pressed += () => ShowKeyKind(pad);
            kinds.AddChild(button);
        }
        page.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8), MouseFilter = Control.MouseFilterEnum.Ignore });
        var lists = new VBoxContainer[2];
        for (int i = 0; i < 2; i++)
        {
            page.AddChild(lists[i] = new VBoxContainer());
            lists[i].AddThemeConstantOverride("separation", 0);
        }
        (_keyList, _padList) = (lists[0], lists[1]);
        foreach (var group in KeyActions.All.Where(a => !PadTable.OnStick(a.Action)).GroupBy(a => a.Group))
        {
            _padList.AddChild(Heading(group.Key, first: _padList.GetChildCount() == 0));
            foreach (var action in group)
            {
                var row = _padRows[action.Action] = new KeyRow(action.Action, pad: true);
                row.Picked += Wait;
                row.Looked += r => { _lookedKey = r.Action; ExplainKey(); };
                _padList.AddChild(row);
            }
        }
        PadShown = PadDriver.Active; // wer mit dem Gamepad hereinkommt, sieht gleich seine Knöpfe
        ShowKind();
        return lists[0];
    }

    public void ShowKeyKind(bool pad)
    {
        EndWaiting();
        PadShown = pad;
        _lookedKey = (pad ? _padRows : _keys).Keys.First();
        ShowKind();
        _scroll.ScrollVertical = 0;
        Refresh();
    }

    private void ShowKind()
    {
        (_keyList.Visible, _padList.Visible) = (!PadShown, PadShown);
        for (int i = 0; i < 2; i++) _keyKinds[i].SetPressedNoSignal(PadShown == (i == 1));
    }

    private void ShowPadRows()
    {
        foreach (var row in _padRows.Values) row.Show(row == _waiting);
    }

    /// <summary>Der Knopf „Alles zurücksetzen“ meint die Liste, die dasteht.</summary>
    private void Restore()
    {
        if (Tab == OptionTab.Keys && PadShown) GameSettings.ResetPadBindings();
        else GameSettings.Reset(Tab);
    }

    private void CountPad()
    {
        int moved = GameSettings.PadBinds.Changed, doubled = _padRows.Values.Count(r => r.Doubled);
        _count.Text = Lang.Say(moved switch { 0 => "Alle Knöpfe wie vorgegeben.", 1 => "1 Knopf geändert.", _ => $"{moved} Knöpfe geändert." })
            + (doubled == 0 ? "" : " " + Lang.Say($"{doubled} doppelt belegt."));
        _reset.Text = "Alles zurücksetzen";
        _reset.Disabled = moved == 0;
        ExplainKey();
    }

    private static string PadHint(ActionInfo info) => info.Held && info.Action != GameAction.MouseFree
        ? "Zeile wählen, dann den neuen Knopf drücken. Eine Schultertaste dabei halten belegt sie mit. Allein gehen die Schultertasten und der kleine Knopf links der Mitte hier nicht: Sie wirken erst beim Loslassen. Der Menüknopf oder Esc bricht ab."
        : "Zeile wählen, dann den neuen Knopf drücken. Eine oder beide Schultertasten dabei halten belegt sie mit. Der Menüknopf oder Esc bricht ab.";

    // ---------------- Warten ----------------

    /// <summary>Solange gewartet wird, tut das Gamepad sonst nichts. Wartet eine Zeile der Tastatur, brechen B und der Menüknopf nur ab.</summary>
    private void CatchPad() => PadDriver.Catch = bind =>
    {
        if (_waiting is not { } row) return;
        if (bind is not { } pressed || !row.Pad && pressed.Button == PadButton.B) EndWaiting();
        else if (row.Pad && GameSettings.BindPad(row.Action, pressed)) EndWaiting();
    };

    /// <summary>Eine Zeile des Gamepads wartet, und es kommt Maus oder Tastatur: Esc oder ein Klick bricht ab, alles andere zählt nicht.</summary>
    private void TakeForPad(InputEvent e)
    {
        if (!KeyMap.IsPress(e)) return;
        GetViewport().SetInputAsHandled();
        if (e is InputEventMouseButton || e is InputEventKey { PhysicalKeycode: Key.Escape }) EndWaiting();
    }

    public override void _ExitTree() => PadDriver.Catch = null; // das Fenster kann auch mitten im Warten verschwinden
}
