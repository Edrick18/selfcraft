using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.Pad;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>Das Brett groß, schräg von oben gesehen: Steine anklicken wie in der Welt. Das Gamepad springt von Zug zu Zug.</summary>
public partial class BoardStage : SubViewportContainer, IPadRows
{
    private readonly Node3D _turn = new();
    private readonly Camera3D _camera = new() { Fov = 24, Current = true };
    private BoardView? _view;
    private MeshInstance3D? _board;
    private TableKind _kind;
    private TableMatch? _match;
    private bool _mine;
    private int _picked = TableHand.Nothing, _hover = TableHand.Nothing;
    private Vector2 _mouse;

    /// <summary>Ein Klick wurde zu Zügen; leer: würfeln.</summary>
    public event Action<GameMove[]>? Meant;

    public BoardStage()
    {
        Stretch = true;
        var viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, GuiDisableInput = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible };
        AddChild(viewport);
        viewport.AddChild(_turn);
        viewport.AddChild(_camera);
        MouseExited += () => Point(TableHand.Nothing);
    }

    public BoardView? View => _view;
    public int Picked => _picked;

    public void Show(TableKind kind, TableMatch match, bool mine, bool turned)
    {
        if (_view is null || _kind != kind)
        {
            _view?.QueueFree();
            _board?.QueueFree();
            _board = new MeshInstance3D { Mesh = BoardView.Build(Models.EmptyBoard(kind)), Position = new Vector3(-0.5f, 0, -0.5f) };
            _turn.AddChild(_board);
            ItemMeshes.SetHeldLight(_board, 1);
            _turn.AddChild(_view = new BoardView(kind, 0));
            _view.FullLight(1);
            (_kind, _match, _picked) = (kind, null, TableHand.Nothing);
            // vom Spieler aus schräg: Die Felder bleiben lesbar, und Schachfiguren erkennt man an ihrem Umriss, darum bei ihnen flacher
            _camera.LookAtFromPosition(kind == TableKind.Chess ? new Vector3(0, 1.98f, 1.68f) : new Vector3(0, 2.28f, 1.3f), new Vector3(0, 0.05f, kind == TableKind.Chess ? 0 : 0.02f), Vector3.Up);
        }
        _turn.Basis = new Basis(Vector3.Up, turned ? Mathf.Pi : 0);
        if (_match == match && _mine == mine && _steps == match.Game.History.Count) return;
        (_match, _mine, _steps) = (match, mine, match.Game.History.Count);
        _view.Show(match);
        Pick(TableHand.Held(match.Game, _picked));
    }

    private int _steps;

    private void Pick(int picked)
    {
        _picked = _mine ? picked : TableHand.Nothing;
        _view?.Mark(_picked, _hover);
    }

    private void Point(int hover)
    {
        if (!_mine) hover = TableHand.Nothing;
        if (hover == _hover) return;
        _hover = hover;
        _view?.Mark(_picked, _hover);
    }

    /// <summary>Welches Feld unter dieser Stelle des Bilds liegt.</summary>
    public int FieldAt(Vector2 at)
    {
        if (_match is null) return TableHand.Nothing;
        var back = _turn.Basis.Inverse();
        var (from, way) = (back * _camera.ProjectRayOrigin(at) * 16, back * _camera.ProjectRayNormal(at));
        return TableLayout.Aim(_match.Game, _picked, (from.X + 8, from.Y, from.Z + 8), (way.X, way.Y, way.Z));
    }

    /// <summary>Wo ein Feld im Bild liegt.</summary>
    public Vector2 PlaceOf(int field)
    {
        var at = BoardView.SpotOf(_kind, TableHand.Spot(_match!.Game, field, _match.Game.Turn));
        return _camera.UnprojectPosition(_turn.Basis * at);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m) Point(FieldAt(_mouse = m.Position));
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } b) return;
        AcceptEvent();
        Click(FieldAt(b.Position));
    }

    /// <summary>Auch für den Probelauf.</summary>
    public void Click(int field)
    {
        if (_match is not { } match || !_mine || match.Game.Over) return;
        if (match.Game.NeedsRoll) { Meant?.Invoke([]); return; }
        var (picked, moves) = TableHand.Click(match.Game, _picked, field);
        Pick(picked);
        if (moves.Length > 0) Meant?.Invoke(moves);
    }

    // ---------------- Gamepad ----------------

    private List<int> Fields()
    {
        if (_match is not { } match || !_mine || match.Game.Over) return [];
        if (match.Game.NeedsRoll) return [TableHand.Nothing];
        var all = TableHand.Forced(match.Game) >= 0 ? [] : match.Game.Legal().Select(m => (int)m.From).Distinct().ToList();
        if (_picked >= 0) all.AddRange(TableHand.Targets(match.Game, _picked).Except(all).ToList());
        return all;
    }

    public int PadRowCount => Fields().Count;

    public Rect2 PadRow(int row)
    {
        var fields = Fields();
        if (row < 0 || row >= fields.Count) return default;
        var at = fields[row] < 0 ? Size / 2 : PlaceOf(fields[row]);
        return new Rect2(at - new Vector2(11, 11), new Vector2(22, 22));
    }
}

/// <summary>Die Partie im Fenster: das Brett groß, wer spielt, die Züge und was man außer Ziehen tun kann.</summary>
public partial class BoardWindow(GameClient client, Func<BlockPos, TableMatch?> matches) : StudioWindow
{
    private const double SureFor = 3;

    private BoardStage _stage = null!;
    private PanelContainer _choice = null!;
    private HBoxContainer _choices = null!;
    private Label _status = null!, _offer = null!;
    private readonly Label[] _seats = new Label[2], _notes = new Label[3];
    private readonly StyleBoxFlat[] _swatch = new StyleBoxFlat[2];
    private ScrollContainer _scroll = null!;
    private Control _side = null!;
    private Button _new = null!, _resign = null!, _draw = null!, _undo = null!, _leave = null!;
    private BlockPos _at;
    private ushort _block;
    private GameMove[] _asked = [];
    private (TableGame? Game, int Steps, GameLanguage Language) _noted;
    private double _sureNew, _sureResign;

    /// <summary>Für den Probelauf.</summary>
    public BoardStage Stage => _stage;
    public bool Asks => _choice.Visible;
    public (Button New, Button Resign, Button Draw, Button Undo, Button Leave) Buttons => (_new, _resign, _draw, _undo, _leave);
    public string Status => _status.Text;

    protected override void Build()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        Box.AddChild(row);
        var pit = new PanelContainer();
        pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(5));
        row.AddChild(pit);
        pit.AddChild(_stage = new BoardStage { CustomMinimumSize = new Vector2(520, 450) });
        _stage.Meant += Do;
        var over = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        pit.AddChild(over);
        over.AddChild(_choice = new PanelContainer { Visible = false });
        _choice.AddThemeStyleboxOverride("panel", UiTheme.Board(12));
        var ask = new VBoxContainer();
        _choice.AddChild(ask);
        ask.AddChild(new Label { Text = "Der Bauer wird", HorizontalAlignment = HorizontalAlignment.Center });
        ask.AddChild(_choices = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        foreach (var (text, type) in ((string, int)[])[("zur Dame", ChessGame.Queen), ("zum Turm", ChessGame.Rook), ("zum Läufer", ChessGame.Bishop), ("zum Springer", ChessGame.Knight)])
            Small(_choices, text, () => Choose(type)).CustomMinimumSize = new Vector2(104, 36);

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(236, 0) };
        side.AddThemeConstantOverride("separation", 6);
        row.AddChild(_side = side);
        for (int i = 0; i < 2; i++)
        {
            var seat = new HBoxContainer();
            seat.AddThemeConstantOverride("separation", 8);
            side.AddChild(seat);
            var patch = new Panel { CustomMinimumSize = new Vector2(16, 16), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            _swatch[i] = new StyleBoxFlat { BorderColor = UiTheme.LightSoft, AntiAliasing = false };
            _swatch[i].SetBorderWidthAll(1);
            patch.AddThemeStyleboxOverride("panel", _swatch[i]);
            seat.AddChild(patch);
            seat.AddChild(_seats[i] = Speech.Own(new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true }));
        }
        side.AddChild(_status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _status.AddThemeColorOverride("font_color", UiTheme.Gold);
        side.AddChild(_offer = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false });
        var paper = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        paper.AddThemeStyleboxOverride("panel", UiTheme.Parchment(10));
        side.AddChild(paper);
        paper.AddChild(_scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 90) });
        var columns = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _scroll.AddChild(columns);
        for (int i = 0; i < 3; i++)
        {
            columns.AddChild(_notes[i] = Speech.Own(new Label { HorizontalAlignment = i == 0 ? HorizontalAlignment.Right : HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }));
            _notes[i].AddThemeColorOverride("font_color", i == 0 ? UiTheme.InkSoft : UiTheme.Ink);
            _notes[i].AddThemeColorOverride("font_shadow_color", Colors.Transparent); // Tinte wirft keinen Schatten
            _notes[i].AddThemeFontSizeOverride("font_size", 15);
            if (i == 0) _notes[i].CustomMinimumSize = new Vector2(30, 0);
            else _notes[i].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        var first = Row(side, BoxContainer.AlignmentMode.Begin);
        _undo = Small(first, "Zug zurück", () => Send(TableAct.Undo), "Den letzten Zug zurücknehmen, nur allein am Brett");
        _leave = Small(first, "Platz frei", () => Send(TableAct.Leave), "Aufstehen, ohne die Partie zu beenden");
        var second = Row(side, BoxContainer.AlignmentMode.Begin);
        _draw = Small(second, "Remis", () => Send(TableAct.Draw), "Unentschieden anbieten oder annehmen");
        _resign = Small(second, "Aufgeben", () => Sure(ref _sureResign, TableAct.Resign));
        var third = Row(side, BoxContainer.AlignmentMode.Begin);
        _new = Small(third, "Neue Partie", () => Sure(ref _sureNew, TableAct.New));
        Small(third, "Schließen", RequestClose);
        foreach (var line in (HBoxContainer[])[first, second, third])
            foreach (var b in line.GetChildren().OfType<Button>()) b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    }

    public void Open(BlockPos at, GameMove[] ask)
    {
        (_at, _block, _asked, _sureNew, _sureResign, _noted) = (at, client.World.GetBlock(at), ask, 0, 0, default);
        if (!GameIds.IsBoard(_block) || matches(at) is null) return;
        Heading.Text = BlockRegistry.Get(_block).Name;
        Appear();
    }

    private void Send(TableAct act, GameMove move = default) => client.SendContent(new TableActMsg(_at, act, move));

    /// <summary>Was eine Partie beendet, fragt nach: Derselbe Knopf noch einmal tut es.</summary>
    private void Sure(ref double since, TableAct act)
    {
        bool must = act == TableAct.Resign || matches(_at) is { Game: { Over: false, History.Count: > 0 } };
        if (must && since <= 0) { since = SureFor; return; }
        since = 0;
        Send(act);
    }

    private void Do(GameMove[] moves)
    {
        if (moves.Length == 0) Send(TableAct.Roll);
        else if (moves.Length == 1) Send(TableAct.Move, moves[0]);
        else _asked = moves;
    }

    /// <summary>Auch für den Probelauf.</summary>
    public void Choose(int type)
    {
        foreach (var m in _asked) if (m.Extra == type) Send(TableAct.Move, m);
        _asked = [];
    }

    protected override bool StillThere() => client.World.GetBlock(_at) == _block;

    protected override void Step()
    {
        if (matches(_at) is not { } match) return;
        double delta = GetProcessDeltaTime();
        (_sureNew, _sureResign) = (Math.Max(0, _sureNew - delta), Math.Max(0, _sureResign - delta));
        var game = match.Game;
        int own = match.SideOf(client.OwnName);
        bool alone = match.IsAlone(client.OwnName), seated = own >= 0;
        _stage.Show(game.Kind, match, client.MayPlay(match), own == 1 && !alone);
        if (_asked.Length > 0 && !game.Legal().Contains(_asked[0])) _asked = [];
        _choice.Visible = _asked.Length > 0;
        for (int i = 0; i < 2; i++)
        {
            _swatch[i].BgColor = i == 0 ? new Color("e6d2a4") : game.Kind == TableKind.Backgammon ? new Color("8e2a1e") : new Color("2b1d17");
            string side = Lang.Say(GameLines.SideName(game.Kind, i));
            _seats[i].Text = match.Seats[i].Length > 0 ? $"{side}: {match.Seats[i]}" : side;
            _seats[i].AddThemeColorOverride("font_color", !game.Over && game.Turn == i && game is not BackgammonGame { Opening: true } ? UiTheme.Gold : UiTheme.Light);
        }
        _status.Text = GameLines.Status(game);
        _offer.Visible = match.DrawBy >= 0 && !game.Over;
        if (_offer.Visible) _offer.Text = match.DrawBy == own ? "Du bietest Unentschieden an" : $"{GameLines.SideName(game.Kind, match.DrawBy)} bietet Unentschieden an";
        _undo.Disabled = !alone || game.History.Count == 0 || game.History[^1].From == TableGame.Roll;
        _leave.Disabled = !seated;
        _draw.Disabled = !seated || alone || game.Over;
        _resign.Disabled = !seated || game.Over;
        _new.Disabled = match.IsFresh;
        _new.Text = _sureNew > 0 ? "Wirklich neu?" : "Neue Partie";
        _resign.Text = _sureResign > 0 ? "Wirklich?" : "Aufgeben";
        Notes(game);
    }

    /// <summary>Die Züge in zwei Spalten, der letzte unten im Bild.</summary>
    private void Notes(TableGame game)
    {
        var now = (game, game.History.Count, Lang.Current);
        if (_noted == now) return;
        _noted = now;
        var lines = new List<string[]>();
        _notes[0].Visible = _notes[2].Visible = game.Kind != TableKind.Backgammon;
        _notes[1].AutowrapMode = game.Kind == TableKind.Backgammon ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        foreach (var (side, text) in game.Notes(Lang.Current == GameLanguage.English ? "NBRQK" : "SLTDK"))
        {
            if (game.Kind == TableKind.Backgammon) // ein Wurf und seine Züge in einer Zeile
            {
                if (text[0] is >= '1' and <= '6' && text[1] == '-') lines.Add(["", Lang.Say(GameLines.SideName(game.Kind, side)) + " " + text, ""]);
                else lines[^1][1] += " " + text;
                continue;
            }
            if (lines.Count == 0 || lines[^1][side].Length > 0 && !text.StartsWith('x') || side == 0 && lines[^1][1].Length > 0) lines.Add(["", ""]);
            lines[^1][side] += text; // „d4xb6“ und „xd8“: ein Zug
        }
        _notes[0].Text = string.Join("\n", lines.Select((_, i) => $"{i + 1}."));
        for (int s = 0; s < 2; s++) _notes[s + 1].Text = string.Join("\n", lines.Select(l => l[game.Kind == TableKind.Backgammon ? s + 1 : s]));
        Callable.From(() => _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue).CallDeferred();
    }

    protected override void Fit(bool low) => _stage.CustomMinimumSize = low ? new Vector2(430, 372) : new Vector2(520, 450);
}

/// <summary>Die Tafel aus der Nähe: jeder Wurf und jeder Schuss, abwischen, Länge und Art des Spiels.</summary>
public partial class ScoreWindow(GameClient client) : StudioWindow
{
    private GridContainer _grid = null!;
    private Label _empty = null!;
    private Button _wipe = null!, _rounds = null!, _mode = null!;
    private BlockPos _at;
    private byte[]? _shown;
    private bool _stale = true;

    /// <summary>Für den Probelauf.</summary>
    public (Button Wipe, Button Rounds, Button Mode) Buttons => (_wipe, _rounds, _mode);

    protected override void Build()
    {
        Heading.Text = "Ergebnistafel";
        Box.CustomMinimumSize = new Vector2(620, 0);
        var slate = new PanelContainer { CustomMinimumSize = new Vector2(0, 236) };
        slate.AddThemeStyleboxOverride("panel", UiTheme.Pit(14));
        Box.AddChild(slate);
        slate.AddChild(_grid = new GridContainer { Columns = 4, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin });
        _grid.AddThemeConstantOverride("h_separation", 18);
        _grid.AddThemeConstantOverride("v_separation", 6);
        slate.AddChild(_empty = new Label { Text = "Noch kein Wurf und kein Schuss.", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        _empty.AddThemeColorOverride("font_color", UiTheme.LightSoft);
        var row = Row(Box, BoxContainer.AlignmentMode.Center);
        _mode = Small(row, "", () => Send(ScoreAct.Mode), "In die Vollen: vor jedem Wurf alle neun. Abräumen: Was steht, bleibt stehen.");
        _rounds = Small(row, "", () => Send(ScoreAct.Rounds), "So viele Würfe oder Schüsse hat jeder");
        _wipe = Small(row, "Abwischen", () => Send(ScoreAct.New));
        Small(row, "Schließen", RequestClose);
    }

    private void Send(ScoreAct act) => client.SendContent(new ScoreActMsg(_at, act));

    public void Open(BlockPos at)
    {
        (_at, _stale) = (at, true);
        Appear();
    }

    protected override bool StillThere() => GameIds.IsScore(client.World.GetBlock(_at));

    protected override void Step()
    {
        var data = client.GameData.GetValueOrDefault(_at);
        if (!_stale && data == _shown) return;
        (_shown, _stale) = (data, false);
        var sheet = ScoreSheet.Unpack(data);
        _mode.Text = sheet.Mode == BowlMode.Full ? "In die Vollen" : "Abräumen";
        _rounds.Text = $"{sheet.PerGame} Würfe";
        _wipe.Disabled = sheet.Lines.Count == 0;
        _empty.Visible = sheet.Lines.Count == 0;
        foreach (var old in _grid.GetChildren()) { _grid.RemoveChild(old); old.QueueFree(); }
        foreach (var line in sheet.Lines)
        {
            Cell(Speech.Own(new Label { Text = line.Name, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new Vector2(130, 0) }), UiTheme.Light);
            Cell(new Label { Text = line.Shots ? "Schießen" : "Kegeln" }, UiTheme.LightSoft);
            Cell(Speech.Own(new Label { Text = string.Join("  ", line.Throws.Select(ScoreLine.Write)), AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }), UiTheme.Light);
            Cell(Speech.Own(new Label { Text = $"{line.Sum}", HorizontalAlignment = HorizontalAlignment.Right, CustomMinimumSize = new Vector2(44, 0) }), line.Throws.Count >= sheet.PerGame ? UiTheme.Gold : UiTheme.Light);
        }
    }

    private void Cell(Label label, Color color)
    {
        label.AddThemeColorOverride("font_color", color);
        _grid.AddChild(label);
    }
}
