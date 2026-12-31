using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.Game.Ui;

/// <summary>Wer gerade spielt, mit Rolle, gemeinsamen Gruppen und Ping. Zu sehen, solange die Taste gehalten wird; nimmt keine Maus an.</summary>
public partial class PlayerListView : CanvasLayer
{
    private const int NameWide = 170, RoleWide = 180, GroupWide = 240, PingWide = 76, RowHigh = 27;

    private readonly GameClient _client;
    private Control _root = null!;
    private PanelContainer _frame = null!;
    private VBoxContainer _rows = null!;
    private Label _title = null!, _more = null!;
    private PlayerListMsg? _filled;
    private int _room;

    public PlayerListView(GameClient client)
    {
        _client = client;
        Layer = 4; // über der Anzeige, unter jedem Fenster
    }

    /// <summary>Ist sie zu sehen? Beim ersten Mal erst, wenn der Server geantwortet hat.</summary>
    public bool Shown { get; set; }

    /// <summary>Der Rahmen (für den Probelauf: Er muss ganz im Bild liegen).</summary>
    public Control Frame => _frame;

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window, MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _frame = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(14));
        _frame.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _frame.GrowHorizontal = Control.GrowDirection.Both;
        _frame.OffsetTop = 40;
        _root.AddChild(_frame);
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 8);
        _frame.AddChild(box);
        var plate = UiTheme.TitlePlate("");
        _title = plate.GetChild<Label>(0);
        box.AddChild(plate);
        var sheet = new PanelContainer { Theme = UiTheme.Paper, MouseFilter = Control.MouseFilterEnum.Ignore };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(10));
        box.AddChild(sheet);
        var table = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        table.AddThemeConstantOverride("separation", 0);
        sheet.AddChild(table);
        table.AddChild(Line(UiTheme.TableHead, ("Name", false), ("Rolle", false), ("Gruppe", false), ("Ping", false), head: true));
        table.AddChild(_rows = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        _rows.AddThemeConstantOverride("separation", 0);
        table.AddChild(_more = new Label { HorizontalAlignment = HorizontalAlignment.Center });
        _more.AddThemeColorOverride("font_color", UiTheme.InkSoft);
    }

    public override void _Process(double delta)
    {
        _root.Visible = Shown && _client.PlayerList is not null;
        if (!_root.Visible) return;
        int room = Math.Max(3, (int)((_root.Size.Y - 260) / RowHigh)); // Leisten unten bleiben frei
        if (_client.PlayerList == _filled && room == _room) return;
        (_filled, _room) = (_client.PlayerList, room);
        Fill(_filled!, room);
    }

    private void Fill(PlayerListMsg list, int room)
    {
        foreach (var old in _rows.GetChildren())
        {
            _rows.RemoveChild(old);
            old.QueueFree();
        }
        _title.Text = $"Spieler: {list.Rows.Length} von {list.MaxPlayers}";
        // wer selbst fragt, steht immer oben; der Server ordnet nach Namen
        var rows = list.Rows.OrderBy(r => r.Id == _client.PlayerId ? 0 : 1).ToList();
        int shown = rows.Count <= room ? rows.Count : room - 1;
        for (int i = 0; i < shown; i++)
        {
            var r = rows[i];
            var line = Line(i % 2 == 0 ? UiTheme.TableLight : UiTheme.TableDark, (r.Name, true), (GameServer.RoleName(r.Role), false), (string.Join(", ", r.Groups), true), (r.Ping < 0 ? "…" : $"{r.Ping} ms", false), head: false);
            var cells = line.GetChild(0);
            if (r.Id == _client.PlayerId) cells.GetChild<Label>(0).AddThemeFontOverride("font", UiFont.Heading);
            cells.GetChild<Label>(3).AddThemeColorOverride("font_color", r.Ping < 0 ? UiTheme.InkSoft : r.Ping < 120 ? UiTheme.Good : r.Ping < 300 ? UiTheme.Amber : UiTheme.Warn);
            _rows.AddChild(line);
        }
        _more.Visible = shown < rows.Count;
        _more.Text = $"und {rows.Count - shown} weitere";
        _frame.ResetSize();
    }

    private static PanelContainer Line(StyleBox back, (string Text, bool Own) name, (string Text, bool Own) role, (string Text, bool Own) group, (string Text, bool Own) ping, bool head)
    {
        var line = new PanelContainer { CustomMinimumSize = new Vector2(0, RowHigh), MouseFilter = Control.MouseFilterEnum.Ignore };
        line.AddThemeStyleboxOverride("panel", back);
        var cells = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        cells.AddThemeConstantOverride("separation", 10);
        line.AddChild(cells);
        foreach (var ((text, own), width) in new[] { (name, NameWide), (role, RoleWide), (group, GroupWide), (ping, PingWide) })
        {
            var label = new Label
            {
                Text = text, CustomMinimumSize = new Vector2(width, 0), ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                HorizontalAlignment = width == PingWide ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            };
            if (head) label.AddThemeFontOverride("font", UiFont.Heading);
            cells.AddChild(own ? Speech.Own(label) : label);
        }
        return line;
    }
}
