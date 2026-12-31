using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Weitere Handgriffe im Inventarfenster: Das Rad schiebt einzelne Stücke, Zahlentasten tauschen mit der Schnellleiste, Q wirft weg, ein Klick neben die
/// Fenster auch, und ein Rechtsklick auf einen Behälter in der Welt öffnet ihn daneben. Was erlaubt ist, entscheidet der Server (GameServer.Mouse.cs).
/// </summary>
public partial class InventoryScreen
{
    private SlotView? _hovered; // das Feld unter der Maus

    /// <summary>Rechtsklick neben alle Fenster mit leerem Mauszeiger; die Spielsitzung sucht den Behälter an dieser Stelle des Bilds.</summary>
    public Action<Vector2>? UseBehind { get; set; }

    /// <summary>Schreibt der Spieler gerade in ein Suchfeld? Dann gehören ihm die Tasten.</summary>
    public bool Typing => IsOpen && GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit;

    /// <summary>Rad über einem Feld. Wahr, wenn es damit erledigt ist.</summary>
    private bool WheelOver(SlotView view, InputEventMouseButton mb)
    {
        if (mb.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown)) return false;
        view.Panel.AcceptEvent();
        if (_dragButton < 0) _client.ClickSlot(view.Area, view.Index, mb.ButtonIndex == MouseButton.WheelUp ? SlotButton.WheelOut : SlotButton.WheelIn);
        return true;
    }

    /// <summary>Klick neben alle Fenster: Was am Mauszeiger hängt, fällt vor den Spieler (rechts ein Stück).</summary>
    private void ClickBeside(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } mb) return;
        GetViewport().GuiReleaseFocus();
        _root.AcceptEvent();
        bool right = mb.ButtonIndex == MouseButton.Right;
        if (!_client.Cursor.IsEmpty) _client.ClickSlot(SlotArea.Outside, 0, right ? SlotButton.Half : SlotButton.Take);
        else if (right && _client.Terminal is null) UseBehind?.Invoke(mb.Position);
    }

    /// <summary>
    /// Tasten bei offenem Fenster: Die Tasten der Schnellleiste (Ziffern) und zum Wegwerfen (Q) wirken auf das Feld unter der Maus. Ohne Feld wählt eine Ziffer
    /// den Platz der Schnellleiste. Im Suchfeld gehören die Tasten dem Feld, die Maustasten wirken weiter. Wahr, wenn der Druck damit verbraucht ist.
    /// </summary>
    public bool PressKey(InputEvent e)
    {
        if (_dragButton >= 0 || Typing && e is not InputEventMouseButton) return false;
        bool ctrl = e is InputEventWithModifiers { CtrlPressed: true };
        int slot = KeyMap.Slot(e, BindWhere.Window);
        // Mit Strg nur, wenn Strg zur Belegung gehört: Strg+1 ist ein Taschenplatz, kein Leistenplatz
        if (slot >= 0 && (!ctrl || GameSettings.Binds[GameAction.Slot1 + slot].Mods.HasFlag(BindMods.Ctrl)))
        {
            if (_hovered is null) _client.SelectSlot(slot);
            else if (_hovered.Area != SlotArea.Inventory || !_client.Inventory.IsBagSlot(_hovered.Index)) _client.ClickSlot(_hovered.Area, _hovered.Index, SlotButton.Number + slot);
            return true;
        }
        bool all = KeyMap.Pressed(GameAction.DropStack, e);
        // Gehalten wirft die Taste Stück für Stück weiter
        if ((all || KeyMap.Pressed(GameAction.Drop, e) || KeyMap.Repeated(GameAction.Drop, e)) && _hovered is not null && !StackOf(_hovered).IsEmpty)
        {
            _client.ClickSlot(_hovered.Area, _hovered.Index, all ? SlotButton.DropAll : SlotButton.DropOne);
            return true;
        }
        if (_hovered is not null && KeyMap.Pressed(GameAction.SwapHands, e, BindWhere.Window))
        {
            _client.ClickSlot(_hovered.Area, _hovered.Index, SlotButton.SwapOffhand);
            return true;
        }
        if (_hovered is not null && KeyMap.Pressed(GameAction.Sort, e, BindWhere.Window))
        {
            SortAt(_hovered); // InventoryScreen.Tidying.cs
            return true;
        }
        if (_mainOpen && _client.Container is null && KeyMap.Pressed(GameAction.RepeatRecipe, e, BindWhere.Window))
        {
            _client.RepeatRecipe(e is InputEventWithModifiers held && KeyMap.Down(held).HasFlag(BindMods.Shift)); // mit Umschalt so viele wie möglich
            return true;
        }
        return false;
    }

    // ---------------- Umschalt halten und ziehen ----------------

    private bool _shiftDrag;
    private readonly HashSet<SlotView> _shiftSeen = new();

    /// <summary>Mit Umschalt und gehaltener linker Taste überfahrene Felder wandern wie beim Umschalt-Klick, jedes einmal.</summary>
    private void TrackShiftDrag()
    {
        if (!_shiftDrag) return;
        if (!Input.IsMouseButtonPressed(MouseButton.Left) || !KeyMap.ShiftDown)
        {
            _shiftDrag = false;
            return;
        }
        var global = ProbeMouse ?? Pad.PadDriver.PointerIn(_root) ?? _root.GetGlobalMousePosition();
        foreach (var v in AllSlots())
        {
            if (v.Area == SlotArea.Output || _shiftSeen.Contains(v) || !v.Panel.IsVisibleInTree() || !v.Panel.GetGlobalRect().HasPoint(global) || !OnTop(v, global)) continue;
            _shiftSeen.Add(v);
            var stack = StackOf(v);
            if (stack.IsEmpty) continue;
            (_quick, _quickStack, _quickUntil) = (v, stack, Time.GetTicksMsec() + 600);
            _client.ClickSlot(v.Area, v.Index, SlotButton.Quick);
        }
    }
}
