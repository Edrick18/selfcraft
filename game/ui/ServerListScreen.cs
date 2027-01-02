using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Net;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Seite „Mehrspieler“ im Hauptmenü: gespeicherte Server und die offenen Welten im Heimnetz, jeweils mit Spielerzahl, Version und Ping, ohne beizutreten.
/// Eine Zeile wählen setzt ihre Adresse ins Feld; „Beitreten“ geht immer zu der Adresse, die dort steht. Gefragt wird im Hintergrund.
/// </summary>
public partial class ServerListScreen : Control
{
    private const int Wide = 1040, High = 660, EdgeX = 22, EdgeY = 14, RowHeight = 42;

    /// <summary>So oft (Sekunden) fragt die Seite von selbst wieder nach.</summary>
    private const double Again = 20;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4), LanWait = TimeSpan.FromSeconds(1.5);

    private readonly CancellationTokenSource _gone = new();
    private readonly List<Row> _saved = [], _near = [];
    private readonly ButtonGroup _together = new();
    private Task<IReadOnlyList<LanGame>>? _search;
    private double _age;
    private bool _removing;
    private int _editing = -2; // Platz in der Liste, −1: ein neuer Eintrag, −2: es wird keiner bearbeitet

    private PanelContainer _frame = null!, _slip = null!, _editor = null!;
    private LineEdit _address = null!, _editName = null!, _editAddress = null!;
    private VBoxContainer _savedRows = null!, _nearRows = null!;
    private Label _message = null!, _noneSaved = null!, _noneNear = null!;
    private Button _join = null!, _add = null!, _change = null!, _remove = null!;
    private Control _buttons = null!;

    /// <summary>„Zurück“ oder Esc; danach nimmt sich die Seite selbst weg.</summary>
    public event Action? Closed;

    /// <summary>„Beitreten“ zu dieser Adresse.</summary>
    public event Action<ServerAddress>? Join;

    /// <summary>Der äußere Rahmen (für den Probelauf: Er muss ganz im Bild liegen).</summary>
    public Control Frame => _frame;

    /// <summary>Was in der Liste steht: Name, Adresse und das Ergebnis der Abfrage, erst die gespeicherten, dann die im Heimnetz (für den Probelauf).</summary>
    public IEnumerable<(bool Saved, string Name, string Address, ServerAnswer Answer)> Shown =>
        _saved.Select(r => (true, r.Title, r.Address, r.Answer)).Concat(_near.Select(r => (false, r.Title, r.Address, r.Answer)));

    /// <summary>Läuft noch eine Abfrage oder die Suche?</summary>
    public bool IsAsking => _search is not null || _saved.Any(r => r.Asking is not null);

    public void ShowMessage(string text)
    {
        _message.Text = text;
        _message.AddThemeColorOverride("font_color", text.EndsWith('…') ? UiTheme.InkSoft : UiTheme.Warn); // es läuft noch
        _slip.Visible = text.Length > 0;
    }

    /// <summary>Solange der Beitritt läuft, ist der Knopf dafür aus.</summary>
    public bool Joining { set => _join.Disabled = value; }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        _gone.Cancel();
        Closed?.Invoke();
        QueueFree();
    }

    public override void _ExitTree() => _gone.Cancel();

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !Visible || e is not InputEventKey { PhysicalKeycode: Key.Escape, Pressed: true, Echo: false }) return;
        if (_editing != -2) StopEditing();
        else Close();
        GetViewport().SetInputAsHandled();
    }

    // ---------------- Aufbau ----------------

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = UiTheme.Window;
        var bg = new ColorRect { Color = MainMenu.Dim };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        _frame = new PanelContainer();
        _frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(_frame);
        var window = new VBoxContainer();
        window.AddThemeConstantOverride("separation", 10);
        _frame.AddChild(window);
        window.AddChild(UiTheme.TitlePlate("Mehrspieler"));
        BuildList(window);

        _slip = new PanelContainer { Theme = UiTheme.Paper, Visible = false };
        _slip.AddThemeStyleboxOverride("panel", UiTheme.Card(10));
        _message = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(600, 0) };
        _message.AddThemeColorOverride("font_color", UiTheme.Warn);
        _slip.AddChild(_message);
        window.AddChild(_slip);

        BuildEditor(window);
        BuildButtons(window);
        Resized += Fit;
        Fit();
        FillSaved();
        Refresh();
        _address.GrabFocus();
        _address.CaretColumn = _address.Text.Length;
    }

    private void BuildList(Control parent)
    {
        var sheet = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(14));
        parent.AddChild(sheet);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        sheet.AddChild(scroll);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(column);

        VBoxContainer Part(string title, out Label none, bool heads)
        {
            var head = new HBoxContainer { Theme = UiTheme.Paper };
            head.AddThemeConstantOverride("separation", Row.Gap);
            var name = new Label { Text = title, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            name.AddThemeFontOverride("font", UiFont.Heading);
            name.AddThemeFontSizeOverride("font_size", 18);
            head.AddChild(name);
            if (heads)
                foreach (var (text, width) in new[] { ("Adresse", Row.AddressWide), ("Spieler", Row.CountWide), ("Passwort", Row.LockWide), ("Version", Row.VersionWide), ("Ping", Row.PingWide) })
                {
                    var label = new Label { Text = text, CustomMinimumSize = new Vector2(width, 0), VerticalAlignment = VerticalAlignment.Bottom, SizeFlagsVertical = SizeFlags.Fill };
                    label.AddThemeColorOverride("font_color", UiTheme.InkSoft);
                    head.AddChild(Speech.Sense(label, "Spalte")); // „Spieler“ meint hier mehrere
                }
            head.AddChild(new Control { CustomMinimumSize = new Vector2(4, 0) });
            column.AddChild(head);
            var rows = new VBoxContainer();
            rows.AddThemeConstantOverride("separation", 4);
            column.AddChild(rows);
            none = new Label { Theme = UiTheme.Paper, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(400, 34) };
            none.AddThemeColorOverride("font_color", UiTheme.InkSoft);
            column.AddChild(none);
            return rows;
        }

        _savedRows = Part("Gespeichert", out _noneSaved, heads: true);
        _noneSaved.Text = "Noch kein Server gespeichert.";
        _nearRows = Part("Im Heimnetz", out _noneNear, heads: false);
    }

    private void BuildEditor(Control parent)
    {
        _editor = new PanelContainer { Theme = UiTheme.Paper, Visible = false };
        _editor.AddThemeStyleboxOverride("panel", UiTheme.Card(12));
        parent.AddChild(_editor);
        var row = new HBoxContainer { Theme = UiTheme.Window };
        row.AddThemeConstantOverride("separation", 10);
        _editor.AddChild(row);
        LineEdit Field(string title, string hint, int most, float share)
        {
            var label = new Label { Text = title, Theme = UiTheme.Paper };
            row.AddChild(label);
            label.AddThemeColorOverride("font_color", UiTheme.Ink);
            label.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
            var edit = new LineEdit { PlaceholderText = hint, MaxLength = most, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = share, CustomMinimumSize = new Vector2(0, 36) };
            edit.TextChanged += _ => ShowMessage("");
            edit.TextSubmitted += _ => FinishEditing();
            row.AddChild(edit);
            return edit;
        }
        _editName = Field("Name", "wie die Adresse", SavedServers.MaxName, 1);
        _editAddress = Field("Adresse", "z. B. 192.168.1.20", 260, 1);
        row.AddChild(MakeButton("Abbrechen", StopEditing, 110));
        row.AddChild(MakeButton("Speichern", FinishEditing, 110));
    }

    private void BuildButtons(Control parent)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        parent.AddChild(_buttons = column);
        var direct = new HBoxContainer();
        direct.AddThemeConstantOverride("separation", 12);
        column.AddChild(direct);
        _address = new LineEdit { PlaceholderText = "Adresse, z. B. 192.168.1.20", Text = GameSettings.LastServer, MaxLength = 260, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 44) };
        _address.TextChanged += _ => { ShowMessage(""); Mark(); };
        _address.TextSubmitted += _ => TryJoin();
        direct.AddChild(_address);
        direct.AddChild(_join = MakeButton("Beitreten", TryJoin, 210));

        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 12);
        column.AddChild(bottom);
        bottom.AddChild(MakeButton("Zurück", Close, 130));
        bottom.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        bottom.AddChild(MakeButton("Aktualisieren", Refresh, 140));
        bottom.AddChild(_remove = MakeButton("Löschen", RemoveChosen, 130));
        bottom.AddChild(_change = MakeButton("Ändern", () => { if (ChosenSaved() is >= 0 and var i) Edit(i); }, 130));
        bottom.AddChild(_add = MakeButton("Hinzufügen", () => Edit(-1), 130));
    }

    private static Button MakeButton(string text, Action onPressed, int width)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(width, 44) };
        b.Pressed += onPressed;
        return b;
    }

    private void Fit() => _frame.CustomMinimumSize = new Vector2(Mathf.Min(Wide, Size.X - 2 * EdgeX), Mathf.Min(High, Size.Y - 2 * EdgeY));

    // ---------------- Liste ----------------

    private void FillSaved()
    {
        Clear(_savedRows, _saved);
        foreach (var s in GameSettings.Servers) _saved.Add(AddRow(_savedRows, s.Name, s.Address));
        _noneSaved.Visible = _saved.Count == 0;
        Mark();
    }

    private static void Clear(Container into, List<Row> rows)
    {
        foreach (var r in rows)
        {
            into.RemoveChild(r);
            r.QueueFree();
        }
        rows.Clear();
    }

    private Row AddRow(Container into, string name, string address)
    {
        var row = new Row(name, address) { ButtonGroup = _together };
        row.Pressed += () =>
        {
            Put(address);
            ShowMessage("");
            Mark();
        };
        row.Entered += () =>
        {
            Put(address);
            TryJoin();
        };
        into.AddChild(row);
        return row;
    }

    private void Put(string address)
    {
        _address.Text = address;
        _address.CaretColumn = address.Length;
    }

    /// <summary>Die Zeile, deren Adresse gerade im Feld steht, ist gewählt.</summary>
    private void Mark()
    {
        string wanted = ServerAddress.TryParse(_address.Text, out var at) ? at.ToString() : "";
        foreach (var r in _saved.Concat(_near)) r.SetPressedNoSignal(false);
        (_saved.Concat(_near).FirstOrDefault(r => r.Address == wanted))?.SetPressedNoSignal(true);
        int chosen = ChosenSaved();
        _change.Disabled = _remove.Disabled = chosen < 0;
        _add.Disabled = GameSettings.Servers.Count >= SavedServers.Most;
        _removing = false;
        _remove.Text = "Löschen";
    }

    private int ChosenSaved() => _saved.FindIndex(r => r.ButtonPressed);

    // ---------------- Fragen ----------------

    /// <summary>Alle Einträge fragen und im Heimnetz suchen; was noch läuft, läuft weiter.</summary>
    public void Refresh()
    {
        _age = 0;
        foreach (var r in _saved) Ask(r);
        if (_search is not null) return;
        var targets = Main.LanTargets();
        _search = Task.Run(() => LanSearch.Find(targets, LanWait, _gone.Token));
        _noneNear.Text = "Sucht …";
        _noneNear.Visible = _near.Count == 0;
    }

    private void Ask(Row r)
    {
        if (r.Asking is not null) return;
        string address = r.Address;
        r.Asking = Task.Run(() => ServerQuery.Ask(address, Patience, _gone.Token));
        if (r.Answer.Reach != ServerReach.Online) r.Show(new ServerAnswer(ServerReach.Asking));
    }

    public override void _Process(double delta)
    {
        foreach (var r in _saved)
            if (r.Asking is { IsCompleted: true } done)
            {
                r.Asking = null;
                r.Show(done.IsCompletedSuccessfully ? done.Result : new ServerAnswer(ServerReach.Unreachable));
            }
        if (_search is { IsCompleted: true } search)
        {
            _search = null;
            ShowNear(search.IsCompletedSuccessfully ? search.Result : []);
        }
        if ((_age += delta) > Again && _editing == -2) Refresh();
    }

    private void ShowNear(IReadOnlyList<LanGame> games)
    {
        // dieselben Welten bleiben stehen, sonst verlöre eine gerade angewählte Zeile die Tastatur
        var found = games.OrderBy(g => g.Status.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(g => g.Address.ToString(), StringComparer.Ordinal).ToList();
        if (!_near.Select(r => (r.Title, r.Address)).SequenceEqual(found.Select(g => (g.Status.Name, g.Address.ToString()))))
        {
            Clear(_nearRows, _near);
            foreach (var g in found) _near.Add(AddRow(_nearRows, g.Status.Name, g.Address.ToString()));
            Mark();
        }
        for (int i = 0; i < found.Count; i++) _near[i].Show(new ServerAnswer(ServerReach.Online, found[i].Status, found[i].PingMs));
        _noneNear.Text = "Gerade ist keine offene Welt zu finden.";
        _noneNear.Visible = found.Count == 0;
    }

    // ---------------- Ändern ----------------

    /// <summary>Einen Eintrag ändern oder (−1) einen neuen anlegen; steht im Adressfeld ein Server, der noch nicht gespeichert ist, dann diesen.</summary>
    private void Edit(int index)
    {
        _editing = index;
        ShowMessage("");
        if (index >= 0) (_editName.Text, _editAddress.Text) = (GameSettings.Servers[index].Name, GameSettings.Servers[index].Address);
        else
        {
            bool fresh = ServerAddress.TryParse(_address.Text, out var at) && at.Host != "127.0.0.1" && _saved.All(r => r.Address != at.ToString());
            _editAddress.Text = fresh ? at.ToString() : "";
            _editName.Text = fresh && _near.FirstOrDefault(r => r.Address == at.ToString()) is { } near ? near.Title : "";
        }
        _editor.Visible = true;
        _buttons.Visible = false;
        _editName.GrabFocus();
        _editName.SelectAll();
    }

    private void StopEditing()
    {
        _editing = -2;
        ShowMessage("");
        _editor.Visible = false;
        _buttons.Visible = true;
        _address.GrabFocus();
    }

    private void FinishEditing()
    {
        if (SavedServers.Clean(_editName.Text, _editAddress.Text) is not { } entry)
        {
            ShowMessage("Das ist keine Adresse. So geht es: 192.168.1.20 oder spiel.example.org:42424");
            _editAddress.GrabFocus();
            return;
        }
        var list = GameSettings.Servers.ToList();
        if (list.Where((s, i) => i != _editing).Any(s => s.Address == entry.Address))
        {
            ShowMessage("Diese Adresse steht schon in der Liste.");
            return;
        }
        if (_editing >= 0 && _editing < list.Count) list[_editing] = entry;
        else list.Add(entry);
        GameSettings.Servers = list;
        Put(entry.Address);
        StopEditing();
        Rebuild();
    }

    /// <summary>Der erste Druck fragt nach, der zweite löscht.</summary>
    private void RemoveChosen()
    {
        int chosen = ChosenSaved();
        if (chosen < 0) return;
        if (!_removing)
        {
            _removing = true;
            _remove.Text = "Wirklich?";
            return;
        }
        GameSettings.Servers = [.. GameSettings.Servers.Where((_, i) => i != chosen)];
        _address.Text = "";
        Rebuild();
    }

    /// <summary>Die Liste neu aufstellen; was über die anderen bekannt ist, bleibt stehen.</summary>
    private void Rebuild()
    {
        var known = _saved.GroupBy(r => r.Address).ToDictionary(g => g.Key, g => g.First().Answer);
        FillSaved();
        foreach (var r in _saved)
            if (known.TryGetValue(r.Address, out var answer) && answer.Reach != ServerReach.Asking) r.Show(answer);
            else Ask(r);
    }

    private void TryJoin()
    {
        if (_join.Disabled) return;
        if (ServerAddress.TryParse(_address.Text, out var at)) Join?.Invoke(at);
        else
        {
            ShowMessage(_address.Text.Trim().Length == 0 ? "Bitte eine Adresse eingeben." : "Das ist keine Adresse. So geht es: 192.168.1.20 oder spiel.example.org:42424");
            _address.GrabFocus();
        }
    }

    /// <summary>Ein Server der Liste. Doppelklick oder noch einmal Enter tritt bei.</summary>
    private sealed partial class Row : Button
    {
        public const int Gap = 12, AddressWide = 230, CountWide = 130, LockWide = 84, VersionWide = 130, PingWide = 66;

        private readonly Label _count, _lock, _version, _ping;

        public Row(string name, string address)
        {
            (Title, Address) = (name, address);
            Theme = UiTheme.Planks;
            ToggleMode = true;
            CustomMinimumSize = new Vector2(0, RowHeight);
            Speech.Own(this);
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.AddThemeConstantOverride("separation", Gap);
            line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            (line.OffsetLeft, line.OffsetRight) = (14, -4 - Gap); // die Spalten stehen unter ihren Überschriften
            AddChild(line);
            Label Cell(int width, bool own)
            {
                var label = new Label
                {
                    VerticalAlignment = VerticalAlignment.Center, SizeFlagsVertical = SizeFlags.Fill, CustomMinimumSize = new Vector2(width, 0), MouseFilter = MouseFilterEnum.Ignore,
                    ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                };
                if (own) Speech.Own(label);
                else label.AutoTranslateMode = AutoTranslateModeEnum.Always; // die Zeile selbst ist ein Name und gäbe „nicht übersetzen“ weiter
                line.AddChild(label);
                return label;
            }
            var title = Cell(120, own: true);
            title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            title.AddThemeFontOverride("font", UiFont.Heading);
            title.AddThemeFontSizeOverride("font_size", 17);
            title.Text = name;
            Cell(AddressWide, own: true).Text = address;
            (_count, _lock, _version, _ping) = (Cell(CountWide, false), Cell(LockWide, false), Cell(VersionWide, false), Cell(PingWide, false));
            Toggled += _ => Ink();
            Show(new ServerAnswer(ServerReach.Asking));
        }

        public string Title { get; }
        public string Address { get; }
        public ServerAnswer Answer { get; private set; } = new(ServerReach.Asking);
        public Task<ServerAnswer>? Asking { get; set; }

        /// <summary>Doppelklick, oder Enter auf der schon gewählten Zeile.</summary>
        public event Action? Entered;

        public override void _GuiInput(InputEvent e)
        {
            if (!MouseCapture.Accepts(e)) return;
            if (e is InputEventMouseButton { DoubleClick: true, ButtonIndex: MouseButton.Left } || ButtonPressed && e is InputEventKey && e.IsActionPressed("ui_text_submit"))
            {
                AcceptEvent();
                Entered?.Invoke();
            }
        }

        public override void _Process(double delta) => Ink();

        private bool _inked;

        /// <summary>Auf dem hellen Brett der gewählten Zeile steht alles dunkel.</summary>
        private void Ink()
        {
            if (_inked == ButtonPressed) return;
            _inked = ButtonPressed;
            Paint();
        }

        public void Show(ServerAnswer answer)
        {
            Answer = answer;
            var s = answer.Status;
            _count.Text = answer.Reach switch
            {
                ServerReach.Asking => "fragt …",
                ServerReach.Online => $"{s!.Players} von {s.MaxPlayers}",
                ServerReach.Silent => "antwortet nicht",
                ServerReach.BadAddress => "keine Adresse",
                _ => "nicht erreichbar",
            };
            _lock.Text = s is null ? "" : s.HasPassword ? "nötig" : "keins";
            _version.Text = s is null ? "" : answer.SameVersion ? $"{s.Version}" : $"andere ({s.Version})";
            _ping.Text = answer.PingMs >= 0 && s is not null ? $"{answer.PingMs} ms" : "";
            TooltipText = "";
            Paint();
        }

        private void Paint()
        {
            foreach (var child in GetChild(0).GetChildren())
                if (child is Label label)
                {
                    label.AddThemeColorOverride("font_color", _inked ? UiTheme.Burnt : label == _count && (Answer.Reach is ServerReach.Silent or ServerReach.Unreachable or ServerReach.BadAddress) ? UiTheme.WarnLight
                        : label == _version && Answer is { Status: not null, SameVersion: false } ? UiTheme.WarnLight : label.GetIndex() == 0 ? UiTheme.Light : UiTheme.LightSoft);
                    label.AddThemeColorOverride("font_shadow_color", _inked ? Colors.Transparent : new Color(UiTheme.Burnt, 0.85f));
                }
        }
    }
}
