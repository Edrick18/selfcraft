using System;
using Godot;
using Selfcraft.Core.Painting;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Kleines Fenster aus demselben Holz wie das Inventar: oben das Brett mit Bild, Titel und Knopf zum Schließen, darunter der Inhalt. Am Brett lässt es
/// sich verschieben und bleibt dabei ganz im Bild.
/// </summary>
public sealed partial class FloatingWindow : PanelContainer
{
    private const float Edge = 8;
    private readonly TextureRect _icon;
    private readonly Label _title;
    private readonly HBoxContainer _row;
    private readonly Button _close;

    /// <summary>Hier hinein kommt der Inhalt.</summary>
    public VBoxContainer Body { get; }

    /// <summary>Der Knopf „?“, wenn das Fenster einen hat (<see cref="OfferHelp"/>).</summary>
    public Button? HelpButton { get; private set; }

    /// <summary>Der Spieler hat es verschoben; die neue Lage als Anteil des freien Platzes.</summary>
    public Action<Vector2>? Moved { get; set; }

    public Action? Closed { get; set; }

    public FloatingWindow()
    {
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", new PaintedBox(Shells.Window, over: Shells.Over).Inset(18, 14, 14));
        Body = new VBoxContainer();
        Body.AddThemeConstantOverride("separation", 8);
        AddChild(Body);

        var plate = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(6));
        Body.AddChild(plate);
        var row = _row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 26) };
        row.AddThemeConstantOverride("separation", 8);
        plate.AddChild(row);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0), MouseFilter = MouseFilterEnum.Ignore });
        _icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.Nearest,
            CustomMinimumSize = new Vector2(24, 24),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        row.AddChild(_icon);
        _title = new Label { VerticalAlignment = VerticalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        UiTheme.Burn(_title, 18);
        row.AddChild(_title);
        var close = _close = new Button { Text = "×", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(30, 26) };
        close.Pressed += () => Closed?.Invoke();
        row.AddChild(close);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(4, 0), MouseFilter = MouseFilterEnum.Ignore });
        Drag(plate, () => Position, at => { Position = at; KeepInView(); }, () => Moved?.Invoke(Share));
    }

    /// <summary>Knopf „?“ vor dem Schließen; ohne Aufruf hat das Fenster keinen.</summary>
    public void OfferHelp(Action help)
    {
        var button = HelpButton = new Button { Text = "?", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(30, 26) };
        button.Pressed += help;
        _row.AddChild(button);
        _row.MoveChild(button, _close.GetIndex());
    }

    public void SetTitle(string title, Texture2D? icon)
    {
        _title.Text = title;
        _icon.ShowIcon(icon);
        _icon.Visible = icon is not null;
    }

    /// <summary>So groß ist es auf dem Bild.</summary>
    public Vector2 Shown => Size * Scale;

    /// <summary>In dieser Größe zeigen, verkleinert auf <paramref name="scale"/>.</summary>
    public void Show(Vector2 size, float scale)
    {
        (Size, Scale) = (size, new Vector2(scale, scale));
        TextureFilter = scale < 1 ? TextureFilterEnum.Linear : TextureFilterEnum.ParentNode; // wie das große Fenster (InventoryScreen.FitFrame)
    }

    /// <summary>So viel Platz bleibt neben dem Fenster.</summary>
    private Vector2 Room => (GetViewportRect().Size - Shown - 2 * Edge * Vector2.One).Max(Vector2.Zero);

    /// <summary>Lage als Anteil des freien Platzes.</summary>
    public Vector2 Share
    {
        get
        {
            var free = Room;
            return new Vector2(free.X > 0 ? (Position.X - Edge) / free.X : 0, free.Y > 0 ? (Position.Y - Edge) / free.Y : 0).Clamp(Vector2.Zero, Vector2.One);
        }
        set => Position = Edge * Vector2.One + Room * value;
    }

    public void KeepInView() => Position = Position.Clamp(Edge * Vector2.One, Edge * Vector2.One + Room);

    /// <summary>
    /// Ziehen am Titelbrett: <paramref name="at"/> nennt die Lage beim Anfassen, <paramref name="move"/> bekommt die neue, und <paramref name="done"/>
    /// kommt beim Loslassen, wenn sich etwas bewegt hat.
    /// </summary>
    public static void Drag(Control plate, Func<Vector2> at, Action<Vector2> move, Action done)
    {
        Vector2? grip = null;
        bool moved = false;
        plate.MouseDefaultCursorShape = CursorShape.Drag;
        plate.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            {
                if (!mb.Pressed && moved) done();
                (grip, moved) = (mb.Pressed ? mb.GlobalPosition - at() : null, false);
                plate.AcceptEvent();
            }
            else if (e is InputEventMouseMotion motion && grip is { } held)
            {
                moved = true;
                move(motion.GlobalPosition - held);
                plate.AcceptEvent();
            }
        };
    }
}
