using System;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

// Freier Mauszeiger (Alt halten), dazu Koordinaten (Strg+V) und Bedienhinweise (Strg+N)
public partial class Hud
{
    /// <summary>Ist die Maus frei? Dann nehmen die Felder der Leiste Klicks an.</summary>
    public bool PointerMode { get; set; }

    /// <summary>Klick auf ein Feld: Platz der Schnellleiste oder <see cref="Inventory.HotbarSize"/> für die Nebenhand, und die Taste (0 links, 1 rechts).</summary>
    public event Action<int, int>? SlotClicked;

    /// <summary>Mausrad über der Leiste: +1 weiter, −1 zurück.</summary>
    public event Action<int>? SlotWheeled;

    private TextureRect? _taken;
    private Label _takenCount = null!, _place = null!, _hint = null!;

    private void SlotInput(int slot, InputEvent e)
    {
        if (!PointerMode || !MouseCapture.Accepts(e) || e is not InputEventMouseButton { Pressed: true } mouse) return;
        if (mouse.ButtonIndex == MouseButton.Left) SlotClicked?.Invoke(slot, 0);
        else if (mouse.ButtonIndex == MouseButton.Right) SlotClicked?.Invoke(slot, 1);
        else if (mouse.ButtonIndex == MouseButton.WheelUp) SlotWheeled?.Invoke(-1);
        else if (mouse.ButtonIndex == MouseButton.WheelDown) SlotWheeled?.Invoke(1);
        else return;
        _slots[slot].AcceptEvent();
    }

    /// <summary>Liegt dort ein Feld der Leiste, der Nebenhand oder der Taschen?</summary>
    public bool OnUi(Vector2 at)
    {
        if (!Visible) return false;
        foreach (var slot in _slots)
            if (slot.GetGlobalRect().HasPoint(at)) return true;
        if (OnPins(at)) return true; // Hud.Comfort.cs
        return _bagBar.RectForProbe.HasPoint(at);
    }

    /// <summary>Die Mitte eines Felds (für den Probelauf).</summary>
    public Vector2 SlotCenter(int slot) => _slots[slot].GetGlobalRect().GetCenter();

    /// <summary>Was man durchklicken können muss: Alles an der Anzeige außer den Feldern selbst lässt die Maus durch.</summary>
    private void LetMouseThrough(Node node)
    {
        if (node is Control control && Array.IndexOf(_slots, control) < 0) control.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var child in node.GetChildren()) LetMouseThrough(child);
    }

    private void BuildPointerParts(Control root)
    {
        foreach (var part in new Node[] { _cross, _breakBar, _barColumn, _lookAt, _board }) LetMouseThrough(part);

        _place = Over(14);
        _place.Visible = false;
        _place.HorizontalAlignment = HorizontalAlignment.Right;
        root.AddChild(_place);
        root.MoveChild(_place, _hurtFlash.GetIndex()); // hinter allen Schleiern

        _hint = Over(13);
        _hint.Visible = false;
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        root.AddChild(_hint);
        root.MoveChild(_hint, _hurtFlash.GetIndex());

        _taken = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, Size = new Vector2(36, 36), MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false,
        };
        root.AddChild(_taken);
        _takenCount = Over();
        _takenCount.HorizontalAlignment = HorizontalAlignment.Right;
        (_takenCount.Position, _takenCount.Size) = (new Vector2(-4, 14), new Vector2(40, 22));
        _taken.AddChild(_takenCount);
    }

    /// <summary>Der Stapel, der am freien Zeiger hängt; leer: keiner.</summary>
    public void ShowTaken(ItemStack stack, Vector2 at)
    {
        if (_taken is null) return;
        _taken.Visible = !stack.IsEmpty;
        if (stack.IsEmpty) return;
        _taken.Position = at - _taken.Size / 2;
        _taken.ShowIcon(ArmorUi.Icon(stack, Builds));
        _taken.Modulate = ArmorUi.Tint(stack);
        _takenCount.Text = stack.Count == 1 ? "" : stack.Count.ToString();
    }

    /// <summary>Für den Probelauf: hängt ein Stapel am Zeiger?</summary>
    public bool TakenShown => _taken is { Visible: true };

    /// <summary>Das Fadenkreuz an diese Stelle setzen (von oben), null: in die Mitte.</summary>
    public void PlaceCross(Vector2? at)
    {
        var shift = at is { } point ? (point - _root.Size / 2).Round() : Vector2.Zero;
        if (_cross.Position != shift) _cross.Position = shift;
    }

    private bool _crossAway;

    /// <summary>Mit freiem Zeiger zielt er selbst: Dann weicht das Fadenkreuz.</summary>
    public bool CrossAway
    {
        set
        {
            if (value == _crossAway) return;
            _crossAway = value;
            ShowCross();
        }
    }

    /// <summary>Für den Probelauf.</summary>
    public bool CrossShown => _cross.IsVisibleInTree();

    /// <summary>Koordinaten und Himmelsrichtung oben rechts, unter der kleinen Karte oder der Info-Tafel; leer: nichts.</summary>
    public void SetPlaceText(string text)
    {
        if (_place.Visible != text.Length > 0) _place.Visible = text.Length > 0;
        if (text.Length == 0) return;
        if (_place.Text != text) _place.Text = text;
        float top = _corner.HasArea() ? _corner.End.Y + 8 : 10;
        if (BoardAt(Core.Client.GameOptions.TopRight)) top = Math.Max(top, _boardPlace.End.Y + 8);
        var size = _place.GetCombinedMinimumSize();
        _place.Size = size;
        _place.Position = new Vector2(_root.Size.X - size.X - 12, top);
    }

    /// <summary>Was die Koordinatenanzeige sagt (für den Probelauf).</summary>
    public string PlaceText => _place.Visible ? _place.Text : "";

    /// <summary>Was die Tasten hier tun, unter dem Fadenkreuz; leer: nichts.</summary>
    public void SetHint(string text)
    {
        if (_hint.Visible != text.Length > 0) _hint.Visible = text.Length > 0;
        if (text.Length == 0) return;
        if (_hint.Text != text) _hint.Text = text;
        var size = _hint.GetCombinedMinimumSize();
        _hint.Size = size;
        _hint.Position = new Vector2((_root.Size.X - size.X) / 2, _root.Size.Y / 2 + 42);
    }

    /// <summary>Was der Bedienhinweis sagt (für den Probelauf).</summary>
    public string HintText => _hint.Visible ? _hint.Text : "";

    /// <summary>Den Verlauf leeren (Befehl „.leeren“).</summary>
    public void ClearChat()
    {
        foreach (var (line, _) in _chatLines) line.QueueFree();
        _chatLines.Clear();
        _scrollback.Clear(); // Hud.Chat.cs
        ShowChatWindow();
    }

    /// <summary>Für den Probelauf: so viele Zeilen stehen im Verlauf.</summary>
    public int ChatCount => _chatLines.Count;

    /// <summary>Was im Eingabefeld des Chats steht (für den Probelauf).</summary>
    public string ChatTyped => _chatInput.Visible ? _chatInput.Text : "";
}
