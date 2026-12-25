using System;
using Godot;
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

    /// <summary>Tasten bei offenem Fenster: Ziffern und Q wirken auf das Feld unter der Maus. Ohne Feld wählt eine Ziffer den Platz der Schnellleiste.</summary>
    public void PressKey(InputEventKey key)
    {
        if (Typing || _dragButton >= 0) return;
        int slot = key.PhysicalKeycode is >= Key.Key1 and <= Key.Key9 ? (int)(key.PhysicalKeycode - Key.Key1) : key.PhysicalKeycode == Key.Key0 ? Inventory.HotbarSize - 1 : -1;
        if (slot >= 0 && !key.CtrlPressed)
        {
            if (_hovered is null) _client.SelectSlot(slot);
            else if (_hovered.Area != SlotArea.Inventory || !_client.Inventory.IsBagSlot(_hovered.Index)) _client.ClickSlot(_hovered.Area, _hovered.Index, SlotButton.Number + slot);
        }
        else if (key.PhysicalKeycode == Key.Q && _hovered is not null && !StackOf(_hovered).IsEmpty)
            _client.ClickSlot(_hovered.Area, _hovered.Index, key.CtrlPressed ? SlotButton.DropAll : SlotButton.DropOne);
    }
}
