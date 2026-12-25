using System;
using System.Linq;
using Godot;
using Selfcraft.Game;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Painting;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Vorlagen-Wahl für ein Werkstück am Boden (Feuerstein klopfen, Ton formen) wie in Vintage Story: Nach dem Hinlegen erscheint die
/// Liste; die Wahl kostet den Stoff. Gearbeitet wird danach in der Welt, direkt an den Würfeln.
/// </summary>
public partial class WorkScreen : CanvasLayer
{
    private readonly GameClient _client;
    private Control _root = null!;
    private Label _title = null!;
    private GridContainer _recipeList = null!;
    private static ImageTexture? _hole;

    public WorkScreen(GameClient client)
    {
        _client = client;
        Layer = 6;
    }

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste (getippt wird in der Suche).</summary>
    public bool Covered { get; set; }

    /// <summary>Werkstück, für das gerade gewählt wird.</summary>
    public BlockPos? Pos { get; private set; }

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.45f), MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(dim);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);

        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(frame);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(440, 0) };
        box.AddThemeConstantOverride("separation", 10);
        frame.AddChild(box);

        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        box.AddChild(plate);
        _title = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(0, 30) };
        UiTheme.Burn(_title, 23);
        plate.AddChild(_title);

        _recipeList = new GridContainer();
        _recipeList.AddThemeConstantOverride("h_separation", 6);
        _recipeList.AddThemeConstantOverride("v_separation", 4);
        box.AddChild(_recipeList);
        var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(0, 36) };
        close.Pressed += RequestClose;
        box.AddChild(close);
    }

    /// <summary>Vorlagen für das Werkstück an <paramref name="pos"/> zeigen.</summary>
    public void Open(BlockPos pos)
    {
        if (!_client.Workpieces.TryGetValue(pos, out var w)) return;
        Pos = pos;
        _title.Text = Workpieces.Title(w.Kind) + ": Vorlage wählen";
        foreach (var c in _recipeList.GetChildren()) c.QueueFree();
        ushort material = Workpieces.Material(w.Kind);
        foreach (var r in Workpieces.For(w.Kind))
        {
            // Ton nimmt man erst beim Setzen aus der Hand (Vintage Story); nur Feuerstein muss vorab da sein
            bool enough = Workpieces.IsClay(w.Kind) || _client.Inventory.CountOf(material) >= r.Cost;
            string cost = $"{r.Cost} {ItemRegistry.Get(material).Name}";
            int id = r.Id;
            var btn = Template(r.Name, Workpieces.IsClay(w.Kind) ? $"etwa {cost}, {r.CellCount} Würfel" : cost, r.Output.Id, id, () => Choose(id), enough);
            _recipeList.AddChild(btn);
        }
        _recipeList.Columns = Columns(Workpieces.For(w.Kind).Count(), _root);
        _root.Visible = true;
    }

    /// <summary>Knopf einer Vorlage, hier und am Amboss: das Stück und darunter, was es kostet.</summary>
    internal static Button Template(string name, string cost, ushort output, int id, Action pressed, bool enough = true)
    {
        const int hole = 40;
        var b = new Button
        {
            Text = $"{name}\n{cost}",
            Icon = _hole ??= PaintedBox.Texture(Carvings.Slot(hole / PaintedBox.Pixel, hole / PaintedBox.Pixel, Hold.Plain, 1)),
            Disabled = !enough,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(250, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Name = $"recipe_{id}",
        };
        b.AddThemeConstantOverride("line_spacing", -3);
        var icon = BlockMaterials.Icon(output); // im dunklen Loch, auf dem Holz des Knopfs gingen Kupfer und Ton unter
        b.AddChild(new TextureRect
        {
            Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = BlockMaterials.IconFilter(icon), MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = enough ? Colors.White : new Color(1, 1, 1, 0.45f),
            AnchorTop = 0.5f, AnchorBottom = 0.5f, OffsetLeft = 12 + 5, OffsetRight = 12 + hole - 5, OffsetTop = 4 - hole / 2, OffsetBottom = hole / 2 - 6,
        });
        b.Pressed += pressed;
        return b;
    }

    /// <summary>So viele Spalten, dass alle Vorlagen aufs Bild passen: 56 je Zeile, dazu Titel und Knöpfe.</summary>
    internal static int Columns(int count, Control on)
    {
        int rows = Math.Max(4, (int)((on.GetViewportRect().Size.Y - 240) / 56));
        return Math.Max(1, (count + rows - 1) / rows);
    }

    /// <summary>Vorlage wählen (auch für den Probelauf).</summary>
    public void Choose(int recipe)
    {
        if (Pos is { } pos) _client.WorkAction(pos, WorkActionKind.Select, recipe);
        RequestClose();
    }

    public void RequestClose()
    {
        Close();
        MouseCapture.Capture();
    }

    public void Close()
    {
        _root.Visible = false;
        Pos = null;
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (!IsOpen || Covered) return;
        if (e is InputEventKey { Pressed: true, Echo: false } key && key.PhysicalKeycode is Key.E or Key.Escape)
        {
            RequestClose();
            GetViewport().SetInputAsHandled();
        }
    }
}
