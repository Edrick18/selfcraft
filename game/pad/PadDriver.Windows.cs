using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game.Pad;

/// <summary>
/// Das Gamepad in Fenstern und Menüs. Der linke Stick führt einen Zeiger, der auf Feldern einrastet, das Steuerkreuz springt von Feld zu Feld. A klickt links,
/// X rechts, Y mit Umschalt; B geht zurück, LB und RB blättern, der rechte Stick ist das Mausrad. LT gehalten ist Umschalt, und mit RT gehalten tun die Knöpfe,
/// was sie in der Welt tun (wegwerfen, Hände tauschen). Alles kommt als Maus- oder Tastendruck an, darum gilt es in jedem Fenster.
/// </summary>
public sealed partial class PadDriver
{
    /// <summary>So schnell läuft der Zeiger bei vollem Ausschlag (Bildpunkte je Sekunde) und so viel langsamer über einem Feld.</summary>
    private const float PointerSpeed = 950, OverField = 0.55f;

    /// <summary>So weit neben einem Feld rastet der Zeiger noch ein; in einem eben geöffneten Fenster sucht er weiter.</summary>
    private const float SnapReach = 34, FirstReach = 420;

    /// <summary>Kürzer nacheinander auf derselben Stelle ist ein Doppelklick (Sekunden).</summary>
    private const double TwiceWithin = 0.35;

    /// <summary>So oft je Sekunde dreht der rechte Stick das Mausrad um eine Raste.</summary>
    private const double WheelRate = 14;

    private readonly PadKeyboard _keyboard = new();
    private Control _pointer = null!;
    private Vector2 _clickedAt;
    private double _wheel, _sinceClick = 9, _sinceScan = 9;
    private bool _moving, _pointing, _ownFocus;
    private MouseButtonMask _mask; // gehaltene Maustaste
    private int _settle; // so viele Bilder, bis ein eben geöffnetes Fenster steht und der Zeiger auf ein Feld darf
    private List<PadTargets.Target> _seen = [];

    private bool Holding => _mask != 0;

    /// <summary>Wo der Zeiger steht (Bildpunkte der Oberfläche).</summary>
    public Vector2 Pointer { get; private set; }

    /// <summary>Die Tastatur auf dem Bildschirm (für den Probelauf).</summary>
    public PadKeyboard Keyboard => _keyboard;

    /// <summary>Für den Probelauf.</summary>
    public static PadDriver? Current => _current;

    private void BuildPointer()
    {
        AddChild(_pointer = new PadPointer { Visible = false });
        AddChild(_keyboard);
        _keyboard.Typed += Type;
        _keyboard.Pressed += TapKey;
        _keyboard.Finished += FinishTyping;
    }

    private void StartPointer() =>
        Pointer = MouseCapture.Virtual || MouseCapture.Captured ? GetWindow().GetVisibleRect().Size / 2 : GetWindow().GetMousePosition().Clamp(Vector2.Zero, GetWindow().GetVisibleRect().Size);

    private void ShowPointer()
    {
        bool shown = !_keyboard.IsOpen && !Screenshots.Busy && (!_inWorld ? !Screens<IPadCamera>().Any(s => s.PadPointerHidden) : Session?.Player.Pointing == true);
        if (_pointer.Visible != shown) _pointer.Visible = shown;
        _pointer.Position = Pointer.Round();
        if (_inWorld && Session?.Player.Pointing != true) _pointing = false;
    }

    private void EnterWindow()
    {
        (_moving, _pointing, _wheel) = (false, false, 0);
        _settle = 3;
    }

    /// <summary>Bekommt etwas von selbst den Fokus (eine neue Seite im Menü), geht der Zeiger mit.</summary>
    private void FollowFocus(Control control)
    {
        if (!Active || _inWorld || _ownFocus || Holding || control is LineEdit or TextEdit || !IsInstanceValid(control)) return;
        _settle = 3;
    }

    // ---------------- Je Bild ----------------

    private void StepWindows(double delta)
    {
        var options = GameSettings.Options;
        double dead = options[GameOptions.PadDead];
        _sinceClick += delta;
        _sinceScan += delta;
        FollowTyping();
        var (x, y) = PadStick.Shape(_state.LeftStick.X, _state.LeftStick.Y, dead, 1.6);
        if (_keyboard.IsOpen)
        {
            _keyboard.Step(delta, _state);
            return;
        }
        if (Screens<IPadCamera>().Any(s => s.PadCamera(CameraMove(dead), CameraTurn(dead, delta), (_state.IsDown(PadButton.RT) ? 1 : 0) - (_state.IsDown(PadButton.LT) ? 1 : 0))))
        {
            Shift = false;
            if (_settle > 0 && --_settle == 0) Settle();
            return;
        }
        Shift = _state.IsDown(PadButton.LT) || _state.IsDown(PadButton.Y) && !_state.IsDown(PadButton.RT);
        if (_settle > 0 && --_settle == 0) Settle();

        if (x != 0 || y != 0)
        {
            if (_sinceScan > 0.25) Scan();
            float slow = !Holding && _seen.Any(t => !t.Hidden && t.Rect.HasPoint(Pointer)) ? OverField : 1;
            MoveBy(new Vector2((float)x, (float)y) * (float)(PointerSpeed * slow * options[GameOptions.PadPointer] * delta));
            _moving = true;
            _settle = 0;
        }
        else if (_moving)
        {
            _moving = false;
            if (!Holding && options.On(GameOptions.PadSnap)) SnapWithin(SnapReach);
        }

        var (rx, ry) = PadStick.Shape(_state.RightStick.X, _state.RightStick.Y, dead, 1.4);
        if (rx == 0 && ry == 0) _wheel = 0;
        else if (!Screens<IPadPan>().Any(s => s.PadPan(new Vector2((float)rx, (float)ry) * (float)(PointerSpeed * delta)))) Roll(ry * WheelRate * delta);
    }

    private Vector2 CameraMove(double dead)
    {
        var (x, y) = PadStick.Shape(_state.LeftStick.X, _state.LeftStick.Y, dead, 1);
        return new Vector2((float)x, (float)-y);
    }

    /// <summary>So viel dreht der rechte Stick in diesem Bild, bei vollem Ausschlag 1 je Sekunde, mit denselben Einstellungen wie der Blick in der Welt.</summary>
    private Vector2 CameraTurn(double dead, double delta)
    {
        var options = GameSettings.Options;
        var (x, y) = PadStick.Shape(_state.RightStick.X, _state.RightStick.Y, dead, options[GameOptions.PadCurve]);
        return new Vector2((float)x, (float)y * (options.On(GameOptions.PadInvert) ? -1 : 1)) * (float)(options[GameOptions.PadLook] * delta);
    }

    private void Roll(double by)
    {
        if (_wheel == 0) _wheel = Math.Sign(by) * 0.99; // die erste Raste sofort
        _wheel += by;
        for (; Math.Abs(_wheel) >= 1; _wheel -= Math.Sign(_wheel))
        {
            int button = _wheel > 0 ? KeyCodes.WheelDown : KeyCodes.WheelUp;
            SendButton(button, true);
            SendButton(button, false);
            MoveBy(Vector2.Zero); // unter dem Zeiger liegt jetzt etwas anderes
        }
    }

    /// <summary>Ein Fenster ist eben aufgegangen: auf das, was den Fokus hat, sonst auf das nächste Feld.</summary>
    private void Settle()
    {
        var focus = GetWindow().GuiGetFocusOwner();
        Scan();
        if (focus is not null and not (LineEdit or TextEdit) && _seen.FindIndex(t => t.Control == focus && !t.Hidden) is var at and >= 0)
        {
            if (!_seen[at].Rect.HasPoint(Pointer)) JumpTo(_seen[at], focus: false);
        }
        else if (Under() < 0)
        {
            Pointer = GetWindow().GetVisibleRect().Size / 2; // von der Mitte aus: So landet er in jedem Fenster immer an derselben Stelle
            SnapWithin(FirstReach);
        }
    }

    private void Scan()
    {
        _seen = PadTargets.Find(GetWindow());
        _sinceScan = 0;
    }

    private void SnapWithin(float reach)
    {
        Scan();
        var shown = _seen.Where(t => !t.Hidden).ToList();
        if (PadNav.Snap(Pointer.X, Pointer.Y, shown.ConvertAll(t => t.Area), reach) is not { } on) return;
        MoveTo(new Vector2((float)on.X, (float)on.Y));
    }

    // ---------------- Knöpfe ----------------

    private void InWindow(PadPress press)
    {
        var (bind, phase) = press;
        if (bind == new PadBind(PadButton.A) && _state.IsDown(PadButton.RT))
        {
            if (phase == PadPhase.Down) Click(PadButton.A, KeyCodes.MouseLeft, ctrl: true); // Anheften im Lagerterminal
            return;
        }
        bool world = bind.Layer != PadLayer.None || bind.Button is PadButton.L3 or PadButton.R3 or PadButton.View || _state.IsDown(PadButton.RT) && bind.Button is not (PadButton.LB or PadButton.RB);
        if (world)
        {
            if (bind.Button is PadButton.RT or PadButton.LT && bind.Layer == PadLayer.None) return;
            int code = PadCodes.Of(bind);
            if (phase == PadPhase.Repeat)
            {
                SendKey(code, true, echo: true);
                return;
            }
            _release[(int)bind.Button] = () => SendKey(code, false);
            SendKey(code, true, shift: Shift);
            return;
        }
        var way = bind.Button switch
        {
            PadButton.Up => Vector2I.Up,
            PadButton.Down => Vector2I.Down,
            PadButton.Left => Vector2I.Left,
            PadButton.Right => Vector2I.Right,
            _ => Vector2I.Zero,
        };
        if (way != Vector2I.Zero) Jump(way);
        else if (phase != PadPhase.Down) return;
        else if (bind.Button == PadButton.A && !OnRow()) Click(PadButton.A, KeyCodes.MouseLeft, Shift);
        else if (bind.Button == PadButton.X) Click(PadButton.X, KeyCodes.MouseRight, Shift);
        else if (bind.Button == PadButton.Y)
        {
            Shift = true;
            Click(PadButton.Y, KeyCodes.MouseLeft, shift: true);
        }
        else if (bind.Button == PadButton.B) TapKey(KeyCodes.Escape);
        else if (bind.Button is PadButton.LB or PadButton.RB) Page(bind.Button == PadButton.LB ? -1 : 1);
    }

    /// <summary>Drücken und, beim Loslassen des Knopfs, loslassen: Dazwischen lässt sich ziehen.</summary>
    private void Click(PadButton button, int mouse, bool shift = false, bool ctrl = false)
    {
        bool twice = _sinceClick < TwiceWithin && _clickedAt.DistanceTo(Pointer) < 6;
        (_sinceClick, _clickedAt) = (twice ? 9 : 0, Pointer);
        MoveBy(Vector2.Zero);
        _mask = mouse == KeyCodes.MouseLeft ? MouseButtonMask.Left : MouseButtonMask.Right;
        _release[(int)button] = () =>
        {
            _mask = 0;
            SendButton(mouse, false, shift);
        };
        SendButton(mouse, true, shift, twice, ctrl);
    }

    /// <summary>A auf dem Namen einer Zeile schaltet sie um oder eine Stufe weiter; auf ihren Pfeilen, Reglern und Schaltern ist es ein Klick.</summary>
    private bool OnRow()
    {
        Scan();
        int at = Under();
        if (at < 0 || _seen[at].Control is not (SettingRow or RuleRow) || Pointer.X > _seen[at].Rect.End.X - 320) return false;
        Focus(_seen[at].Control);
        TapKey(KeyCodes.Enter);
        if (_seen[at].Control is SettingRow { Handles: (not CheckButton, _) } or RuleRow { Switch: null }) TapKey(KeyCodes.Right);
        return true;
    }

    private int Under()
    {
        int best = -1;
        for (int i = 0; i < _seen.Count; i++)
            if (!_seen[i].Hidden && _seen[i].Rect.HasPoint(Pointer) && (best < 0 || _seen[i].Rect.Area < _seen[best].Rect.Area)) best = i;
        return best;
    }

    private void Jump(Vector2I way)
    {
        Scan();
        _settle = 0;
        int at = Under();
        if (way.X != 0 && at >= 0 && PadTargets.Steps(_seen[at].Control))
        {
            Focus(_seen[at].Control);
            TapKey(way.X < 0 ? KeyCodes.Left : KeyCodes.Right);
            return;
        }
        var scroll = at >= 0 ? _seen[at].Scroll : null;
        // Was herausgerollt ist, erreicht man nur von einer Zeile derselben Liste aus
        var open = _seen.Where(t => !t.Hidden || t.Scroll == scroll).ToList();
        var from = at >= 0 ? _seen[at].Area : new PadArea(Pointer.X - 1, Pointer.Y - 1, 2, 2);
        int next = PadNav.Next(from, open.ConvertAll(t => t.Area), way.X, way.Y);
        if (next >= 0) JumpTo(open[next], focus: true);
    }

    private void JumpTo(PadTargets.Target target, bool focus)
    {
        if (target.Scroll is { } scroll)
        {
            var room = scroll.GetGlobalRect();
            int before = scroll.ScrollVertical;
            float above = room.Position.Y + 4 - target.Rect.Position.Y, below = target.Rect.End.Y + 4 - room.End.Y;
            if (above > 0) scroll.ScrollVertical = before - Mathf.CeilToInt(above);
            else if (below > 0) scroll.ScrollVertical = before + Mathf.CeilToInt(below);
            int moved = scroll.ScrollVertical - before;
            if (moved != 0) target = target with { Rect = new Rect2(target.Rect.Position - new Vector2(0, moved), target.Rect.Size) };
        }
        if (focus)
        {
            // Eine Liste, die dem Fokus nachrollt, täte es hier ein zweites Mal
            bool follows = target.Scroll is { FollowFocus: true };
            if (follows) target.Scroll!.FollowFocus = false;
            Focus(target.Control);
            if (follows) target.Scroll!.FollowFocus = true;
        }
        MoveTo(PadTargets.Rest(target));
        _sinceScan = 9;
    }

    private void Focus(Control control)
    {
        _ownFocus = true;
        // Ein Textfeld bekäme mit dem Fokus gleich die Tastatur; dafür ist A da
        if (control.FocusMode == Control.FocusModeEnum.All && control is not (LineEdit or TextEdit)) control.GrabFocus();
        else GetWindow().GuiReleaseFocus();
        _ownFocus = false;
    }

    private IEnumerable<T> Screens<T>() => Session?.GetChildren().OfType<CanvasLayer>().OrderByDescending(c => c.Layer).OfType<T>() ?? [];

    /// <summary>Blättern: das Fenster selbst, sonst die nächste Lasche in der obersten Reihe von Reitern.</summary>
    private void Page(int by)
    {
        if (Screens<IPadPages>().Any(s => s.PadPage(by))) return;
        Scan();
        var tabs = _seen.Where(t => !t.Hidden).Select(t => t.Control).OfType<BaseButton>().Where(b => b is { ToggleMode: true, ButtonGroup: not null }).ToList();
        if (tabs.Count == 0) return;
        var row = tabs.Where(b => b.ButtonGroup == tabs[0].ButtonGroup).ToList();
        int at = row.FindIndex(b => b.ButtonPressed);
        var next = row[((at < 0 ? 0 : at + by) % row.Count + row.Count) % row.Count];
        next.ButtonPressed = true;
        next.EmitSignal(BaseButton.SignalName.Pressed);
        Focus(next);
        MoveTo(next.GetGlobalRect().GetCenter());
    }

    // ---------------- Zeiger ----------------

    private void MoveTo(Vector2 to) => MoveBy(to - Pointer);

    private void MoveBy(Vector2 by)
    {
        var before = Pointer;
        Pointer = (Pointer + by).Clamp(Vector2.Zero, GetWindow().GetVisibleRect().Size - Vector2.One);
        var (at, scale) = OnWindow();
        Send(new InputEventMouseMotion
        {
            Device = MouseDevice, Position = at, GlobalPosition = at, Relative = (Pointer - before) * scale, ScreenRelative = (Pointer - before) * scale,
            ButtonMask = _mask, ShiftPressed = Shift,
        });
    }

    private void SendButton(int button, bool down, bool shift = false, bool twice = false, bool ctrl = false)
    {
        var (at, _) = OnWindow();
        Send(new InputEventMouseButton { Device = MouseDevice, ButtonIndex = (MouseButton)button, Position = at, GlobalPosition = at, Pressed = down, ShiftPressed = shift, CtrlPressed = ctrl, DoubleClick = twice, Factor = 1 });
    }

    private static int MouseDevice => MouseCapture.Virtual ? MouseCapture.ProbeDevice : 0;

    /// <summary>Der Zeiger in Bildpunkten des Fensters: Die Oberfläche kann größer gestellt sein.</summary>
    private (Vector2 At, Vector2 Scale) OnWindow()
    {
        var transform = GetWindow().GetFinalTransform();
        return (transform * Pointer, transform.Scale);
    }

    // ---------------- Schreiben ----------------

    /// <summary>Wird ein Textfeld beschrieben, steht die Tastatur da, sonst nicht.</summary>
    private void FollowTyping()
    {
        var field = GetWindow().GuiGetFocusOwner() switch
        {
            LineEdit { Editable: true } line when line.IsEditing() && line.IsVisibleInTree() => line,
            TextEdit { Editable: true } text when text.IsVisibleInTree() => (Control)text,
            _ => null,
        };
        if (field is null) _keyboard.Close();
        else if (_keyboard.Field != field) _keyboard.Open(field, Session?.Hud.ChatOpen == true ? "Senden" : "Fertig");
    }

    /// <summary>„Fertig“ ist Enter, damit auch geschieht, was Enter im Feld täte; in einem mehrzeiligen Text endet nur das Schreiben. Abbrechen lässt stehen, was da ist.</summary>
    private void FinishTyping(bool done)
    {
        var field = _keyboard.Field;
        if (done && field is LineEdit) TapKey(KeyCodes.Enter);
        // Hat Enter das Feld nicht selbst verlassen, ist hier Schluss
        if (field is not null && IsInstanceValid(field) && field.IsInsideTree() && field.HasFocus()) field.ReleaseFocus();
        if (!done && Session?.Hud.ChatOpen == true) TapKey(KeyCodes.Escape); // erst nach dem Loslassen: Das Textfeld behielte Esc für sich
        _keyboard.Close();
    }
}

/// <summary>Der Zeiger des Gamepads: eine Pfeilspitze aus Bernstein mit dunklem Rand, die Spitze zeigt genau auf die Stelle.</summary>
public sealed partial class PadPointer : Control
{
    private static readonly Vector2[] Shape = [new(0, 0), new(0, 21), new(5.2f, 16.4f), new(9, 24.5f), new(13, 22.6f), new(9.3f, 14.7f), new(16, 14.2f)];

    public PadPointer() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        DrawColoredPolygon([.. Shape.Select(p => p + new Vector2(2, 3))], new Color(0, 0, 0, 0.35f));
        DrawColoredPolygon(Shape, new Color("f2c669"));
        DrawPolyline([.. Shape, Shape[0], Shape[1]], new Color("2a1508"), 2, true);
    }
}
