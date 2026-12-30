using System.Linq;
using Godot;
using Selfcraft.Game;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Vorlagen-Wahl für ein Werkstück am Boden (Feuerstein klopfen, Ton formen) wie in Vintage Story: Nach dem Hinlegen erscheinen die
/// Bilder; die Wahl kostet den Stoff. Gearbeitet wird danach in der Welt, direkt an den Würfeln.
/// </summary>
public partial class WorkScreen : CanvasLayer
{
    private readonly GameClient _client;
    private Control _root = null!;
    private Label _title = null!;
    private readonly PictureGrid _recipeList = new();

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
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(360, 0) };
        box.AddThemeConstantOverride("separation", 10);
        frame.AddChild(box);

        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        box.AddChild(plate);
        _title = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(0, 30) };
        UiTheme.Burn(_title, 23);
        plate.AddChild(_title);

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
        _title.Text = Workpieces.Title(w.Kind);
        _recipeList.Begin(Workpieces.For(w.Kind).Count(), _root);
        ushort material = Workpieces.Material(w.Kind);
        foreach (var r in Workpieces.For(w.Kind))
        {
            // Ton nimmt man erst beim Setzen aus der Hand (Vintage Story); nur Feuerstein muss vorab da sein
            bool enough = Workpieces.IsClay(w.Kind) || _client.Inventory.CountOf(material) >= r.Cost;
            string cost = $"{r.Cost} {ItemRegistry.Get(material).Name}";
            int id = r.Id;
            _recipeList.Add(r.Name, Workpieces.IsClay(w.Kind) ? $"etwa {cost}, {r.CellCount} Würfel" : cost, r.Output.Id, id, () => Choose(id), enough, r.Output.Count);
        }
        _root.Visible = true;
    }

    /// <summary>Beim Laden: Platz für die meisten Vorlagen, die ein Werkstück hat.</summary>
    public void Warm() => _recipeList.Warm(Workpieces.All.Select(r => r.Kind).Distinct().Max(k => Workpieces.For(k).Count()));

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
        if (KeyMap.Closes(e))
        {
            RequestClose();
            GetViewport().SetInputAsHandled();
        }
    }
}
