using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Hauptmenü vor der Kulisse (<see cref="MenuScene"/>): Am Balken unter dem Schriftzug hängen die Bretter mit neuer Welt, Welt laden, Mehrspieler,
/// Charakter, Einstellungen und dem Namen des Spielers. Schriftzug und Balken sind Körper in der Szene, die Bretter liegen als Knöpfe darüber.
/// </summary>
public partial class MainMenu : Control
{
    /// <summary>Regel für den Spielernamen, im Menü und im Figur-Editor.</summary>
    public const string NameRule = "Name: 1 bis 16 Zeichen, nur Buchstaben ohne Umlaute, Ziffern, _ und -";

    private const double FadeIn = 0.7;

    /// <summary>Der Schein des Feuers auf den Brettern, damit sie im selben Licht hängen wie der Balken darüber.</summary>
    private static readonly Color Dusk = new(1.08f, 0.96f, 0.8f);

    /// <summary>Liegt ein Fenster davor, tritt die Kulisse zurück, bleibt aber zu sehen.</summary>
    public static readonly Color Dim = new(0.05f, 0.03f, 0.05f, 0.34f);

    private readonly Main _main;

    private ColorRect _veil = null!;
    private Control _content = null!;
    private bool _built;
    private VBoxContainer _page = null!;
    private PanelContainer _slip = null!, _nameBoard = null!, _tongues = null!;
    private int _tongue; // Stand von Lang.Version, den die Tafel zeigt
    private Label _message = null!;
    private LineEdit _name = null!;
    private CharacterScreen? _character;
    private NewWorldScreen? _newWorld;
    private SettingsScreen? _settings;
    private Action? _back; // was Esc auf der offenen Seite tut
    private float _size = 1; // Bildpunkte je Bildpunkt des Entwurfs (1600 × 900)

    public MainMenu(Main main)
    {
        _main = main;
    }

    /// <summary>Die Kulisse; auch für den Probelauf.</summary>
    public MenuScene Scene { get; private set; } = null!;

    /// <summary>Die Bretter der offenen Seite (für den Probelauf: Sie müssen im Bild liegen).</summary>
    public Control Board
    {
        get
        {
            Build();
            return _page;
        }
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(Scene = new MenuScene());

        // bis die Kulisse steht: die Farbe des Abends, dann blendet sie auf
        _veil = new ColorRect { Color = new Color(0.075f, 0.06f, 0.085f), MouseFilter = MouseFilterEnum.Ignore };
        _veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_veil);

        _content = new Control { MouseFilter = MouseFilterEnum.Ignore, Modulate = Colors.Transparent };
        _content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_content);
        Scene.Shown += () =>
        {
            var fade = CreateTween().SetParallel();
            fade.TweenProperty(_veil, "modulate:a", 0.0, FadeIn).SetTrans(Tween.TransitionType.Sine);
            fade.TweenProperty(_content, "modulate:a", 1.0, FadeIn).SetTrans(Tween.TransitionType.Sine);
        };

        if (UiFont.Prepare().IsCompleted) Build();
    }

    public override void _Process(double delta)
    {
        if (!_built && UiFont.Prepare().IsCompleted) Build();
        if (_built && _tongue != Lang.Version) ShowTongue();
    }

    /// <summary>Die Bretter aufhängen, sobald die Schrift gezeichnet ist; vorher steht nur der Abend da. Wer schon eher eine Seite aufruft, wartet auf die Schrift.</summary>
    private void Build()
    {
        if (_built) return;
        _built = true;
        _content.Theme = UiTheme.Window;
        _name = new LineEdit { Text = GameSettings.PlayerName, MaxLength = 16, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = HorizontalAlignment.Center };
        _name.TextSubmitted += _ => _name.ReleaseFocus();
        _name.TextChanged += _ => ShowMessage("");
        _nameBoard = new PanelContainer();
        _nameBoard.AddThemeStyleboxOverride("panel", UiTheme.Plank);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(Written(new Label { Text = "Name" }, 17));
        row.AddChild(Written(_name, 17));
        _nameBoard.AddChild(row);

        _slip = new PanelContainer { Theme = UiTheme.Paper, Visible = false };
        _slip.AddThemeStyleboxOverride("panel", UiTheme.Parchment(12));
        _message = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _message.AddThemeColorOverride("font_color", UiTheme.Warn);
        _slip.AddChild(Written(_message, 16));

        _page = new VBoxContainer { Theme = UiTheme.Planks, Modulate = Dusk };
        _page.MinimumSizeChanged += Settle;
        _content.AddChild(_page);
        _content.AddChild(_tongues = Tongues());
        _tongues.MinimumSizeChanged += HangTongues;
        Resized += Arrange;
        ShowStart();
        if (_pendingMessage is not null) ShowMessage(_pendingMessage);
    }

    /// <summary>Die Wahl der Sprache, oben rechts und in beiden Sprachen beschriftet: Auch wer kein Deutsch kann, sieht sie sofort.</summary>
    private PanelContainer Tongues()
    {
        var board = new PanelContainer { Theme = UiTheme.Planks, Modulate = Dusk };
        board.AddThemeStyleboxOverride("panel", UiTheme.Plank);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        board.AddChild(row);
        row.AddChild(Written(new Label { Text = GameOptions.Language.Name }, 17));
        var together = new ButtonGroup();
        foreach (var step in GameOptions.Language.Steps)
        {
            var button = new Button { Text = step.Text, ToggleMode = true, ButtonGroup = together };
            button.Pressed += () => GameSettings.Set(GameOptions.Language, step.Value);
            row.AddChild(Written(button, 17));
        }
        return board;
    }

    /// <summary>Den Knopf der eingestellten Sprache drücken; die Bretter sind mit anderen Wörtern anders breit.</summary>
    private void ShowTongue()
    {
        _tongue = Lang.Version;
        int at = GameOptions.Language.Nearest(GameSettings.Options[GameOptions.Language]);
        _tongues.GetChild(0).GetChild<Button>(1 + at).SetPressedNoSignal(true);
        if (!GameSettings.IsNamed && _name.Text is "Spieler" or "Player") _name.Text = GameSettings.PlayerName;
        Arrange();
    }

    /// <summary>Die Tafel mit der Sprache (für den Probelauf).</summary>
    public Control LanguageBoard => _tongues;

    public override void _ExitTree()
    {
        // beide hängen nur auf der Seite, zu der sie gehören
        foreach (var board in (Control?[])[_nameBoard, _slip])
            if (board is not null && board.GetParent() is null) board.QueueFree();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || _back is null || !_content.Visible || e is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) return;
        GetViewport().SetInputAsHandled();
        _back();
    }

    public void ShowMessage(string text)
    {
        if (_message is null)
        {
            _pendingMessage = text;
            return;
        }
        _message.Text = text;
        _slip.Visible = text.Length > 0;
        _newWorld?.ShowMessage(text);
    }

    private string? _pendingMessage;

    // ---------------- Aufbau ----------------

    /// <summary>
    /// Schriftzug und Bretter in die rechte Bildhälfte, links bleiben Hütte und Feuer frei. Alles wächst mit dem Fenster; nur Schrift und Knöpfe werden
    /// nie kleiner als in einem kleinen Fenster gewohnt.
    /// </summary>
    private void Arrange()
    {
        const float wide = 1600, high = 900, unit = 4.4f; // unit: Bildpunkte des Entwurfs je Einheit des Gerüsts
        _size = Math.Min(Size.X / wide, Size.Y / high);
        float middle = Size.X * 0.725f, beam = 262 * _size, step = unit * _size;
        float width = Math.Max(300, 344 * _size), at = middle + MenuSign.BoardsAt * step, top = beam + (MenuSign.BeamHigh + 7) * step;
        (_beam, _step, _width) = (new Vector2(middle, beam), step, MathF.Round(width));
        _page.Position = new Vector2(MathF.Round(at - width / 2), MathF.Round(top));
        _page.AddThemeConstantOverride("separation", (int)Math.Max(4, 9 * _size));
        foreach (var node in _page.GetChildren())
            if (node is MarginContainer hung)
            {
                // kein Brett ist so breit wie das andere, und keines hängt genau mittig
                int k = hung.GetIndex();
                hung.AddThemeConstantOverride("margin_left", (int)(Uneven[k * 2 % Uneven.Length] * _size));
                hung.AddThemeConstantOverride("margin_right", (int)(Uneven[(k * 2 + 1) % Uneven.Length] * _size));
                var board = hung.GetChild<Button>(0);
                board.CustomMinimumSize = new Vector2(0, MathF.Round(Math.Max(40, 56 * _size)));
                board.AddThemeFontSizeOverride("font_size", Text(23));
            }
        foreach (var node in _content.FindChildren("*", "", true, false))
            if (node is Control text && text.HasMeta(Grows)) text.AddThemeFontSizeOverride("font_size", Math.Max((int)text.GetMeta(Least), Text((int)text.GetMeta(Grows))));
        HangTongues();
        Settle();
    }

    /// <summary>Die Tafel mit der Sprache hängt immer ganz im Bild: Wie breit sie mit einer anderen Schriftgröße ist, steht erst ein Bild später fest.</summary>
    private void HangTongues()
    {
        _tongues.Size = _tongues.GetCombinedMinimumSize();
        _tongues.Position = new Vector2(Size.X - _tongues.Size.X - 16, 16);
    }

    private Vector2 _beam; // Mitte der Balkenoberkante im Bild
    private float _step, _width;

    /// <summary>
    /// Die Seite ist so hoch wie ihre Bretter, die Liste der Welten höchstens bis zum unteren Bildrand (dann rollt sie), und die Seile reichen bis hinter
    /// das letzte Brett. Gilt auch, wenn eine Meldung dazukommt.
    /// </summary>
    private void Settle()
    {
        if (_step <= 0) return;
        if (_list is { } list)
        {
            foreach (var row in list.Rows.GetChildren()) ((Control)row).CustomMinimumSize = new Vector2(0, MathF.Round(Math.Max(54, 54 * _size)));
            float others = _page.GetCombinedMinimumSize().Y - list.Scroll.GetCombinedMinimumSize().Y, room = Size.Y - 24 - _page.Position.Y - others;
            list.Scroll.CustomMinimumSize = new Vector2(0, MathF.Max(60, Math.Min(list.Rows.GetCombinedMinimumSize().Y, MathF.Floor(room))));
        }
        _page.Size = new Vector2(_width, 0);
        float rope = (_page.Position.Y + _page.GetCombinedMinimumSize().Y - _beam.Y) / _step - 3;
        Scene.Sign.Place(Scene.Camera, Size.Y, _beam.X - Size.X / 2, _beam.Y - Size.Y / 2, _step, rope);
    }

    private static readonly int[] Uneven = [0, 9, 14, 3, 6, 16, 17, 0, 4, 11, 10, 6];

    private int Text(float size) => (int)MathF.Round(Math.Max(Math.Min(size, 16), size * _size));

    private const string Grows = "grows", Least = "least"; // Schriftgröße im Entwurf, sie wächst mit dem Fenster; und wie klein sie höchstens wird

    private static T Written<T>(T control, int size, int least = 0) where T : Control
    {
        control.SetMeta(Grows, size);
        control.SetMeta(Least, least);
        return control;
    }

    /// <summary>Den Figur-Editor über das Menü legen; ist er schon offen, kommt derselbe zurück. Auch für den Probelauf.</summary>
    public CharacterScreen OpenCharacter()
    {
        Build();
        if (_character is not null) return _character;
        var screen = new CharacterScreen(_name.Text);
        screen.Closed += saved =>
        {
            _character = null;
            Cover(false);
            if (!saved) return;
            _name.Text = GameSettings.PlayerName;
            Scene.Dress();
        };
        Cover(true);
        AddChild(screen);
        return _character = screen;
    }

    /// <summary>Die Einstellungen über das Menü legen; sind sie schon offen, kommt dasselbe Fenster zurück. Auch für den Probelauf.</summary>
    public SettingsScreen OpenSettings()
    {
        Build();
        if (_settings is not null) return _settings;
        var screen = new SettingsScreen(ownBackdrop: true);
        screen.Closed += () =>
        {
            _settings = null;
            Cover(false);
        };
        Cover(true);
        AddChild(screen);
        return _settings = screen;
    }

    /// <summary>Liegt ein großes Fenster über dem Menü, sind Gerüst und Bretter weg; sonst wanderte der Tastaturfokus auf die verdeckten Knöpfe.</summary>
    private void Cover(bool covered)
    {
        ShowMessage("");
        _content.Visible = Scene.Sign.Visible = !covered;
    }

    /// <summary>Gleiche Zahl für gleichen Text, auf jedem Rechner (string.GetHashCode wechselt je Start).</summary>
    private static long StableHash(string s)
    {
        ulong h = 14695981039346656037UL;
        foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
        return (long)h;
    }

    /// <summary>Eine neue Seite beginnen; Esc führt zu <paramref name="back"/>.</summary>
    private void Turn(Action? back)
    {
        _back = back;
        _list = null;
        foreach (var c in _page.GetChildren())
        {
            _page.RemoveChild(c);
            if (c != _nameBoard && c != _slip) c.QueueFree();
        }
        ShowMessage("");
    }

    /// <summary>Die Seite steht: Meldung darunter, alles auf Maß bringen, die Tastatur beginnt oben.</summary>
    private void Hang(Control first)
    {
        _page.AddChild(_slip);
        Arrange();
        first.GrabFocus(true);
    }

    private Button AddButton(string text, Action onPressed)
    {
        var b = new Button { Text = text };
        b.Pressed += onPressed;
        var hung = new MarginContainer();
        hung.AddChild(b);
        _page.AddChild(hung);
        return b;
    }

    /// <summary>Tafel mit Überschrift für die Unterseiten.</summary>
    private VBoxContainer AddPanel(string title)
    {
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(12));
        _page.AddChild(frame);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        frame.AddChild(column);
        var plate = UiTheme.TitlePlate(title);
        Written(plate.GetChild<Label>(0), 23, 23);
        column.AddChild(plate);
        return column;
    }

    private bool TakeName(out string name)
    {
        name = _name.Text.Trim();
        if (!IsValidName(name))
        {
            if (_nameBoard.GetParent() is null) ShowStart(); // dort steht das Namensfeld
            ShowMessage(NameRule);
            _name.GrabFocus();
            return false;
        }
        GameSettings.PlayerName = name;
        return true;
    }

    public static bool IsValidName(string name) => Regex.IsMatch(name, "^[A-Za-z0-9_-]{1,16}$");

    private void ShowStart()
    {
        Turn(null);
        var first = AddButton("Neue Welt", () => { if (TakeName(out _)) ShowNewWorld(); });
        AddButton("Welt laden", ShowLoadWorld);
        AddButton("Mehrspieler", ShowJoin);
        AddButton("Charakter", () => OpenCharacter());
        AddButton("Einstellungen", () => OpenSettings());
        AddButton("Beenden", () => GetTree().Quit());
        _page.AddChild(_nameBoard);
        Hang(first);
    }

    /// <summary>Die Seite „Neue Welt“ über das Menü legen; ist sie schon offen, kommt dieselbe zurück. Auch für den Probelauf.</summary>
    public NewWorldScreen ShowNewWorld()
    {
        Build();
        if (_newWorld is not null) return _newWorld;
        var screen = new NewWorldScreen();
        screen.Closed += () =>
        {
            _newWorld = null;
            Cover(false);
        };
        screen.Create += (name, seed, rules) =>
        {
            if (!TakeName(out var player)) return;
            long? seedValue = seed.Length == 0 ? null : long.TryParse(seed, out long n) ? n : StableHash(seed);
            _main.StartLocal(UniqueFolder(name), name, seedValue, player, rules);
        };
        Cover(true);
        AddChild(screen);
        return _newWorld = screen;
    }

    /// <summary>Alle Welten, die zuletzt gespielte oben. Auch für den Probelauf.</summary>
    public void ShowLoadWorld()
    {
        Turn(ShowStart);
        var column = AddPanel("Welt laden");
        var worlds = Directory.GetDirectories(Main.SavesDirectory)
            .Where(WorldStorage.Exists)
            .Select(d => (Dir: d, Info: new WorldStorage(d).LoadInfo()))
            .Where(w => w.Info is not null)
            .OrderByDescending(w => w.Info!.LastPlayed)
            .ToList();
        Button? first = null;
        if (worlds.Count == 0) column.AddChild(Written(new Label { Text = "Noch keine Welten.", HorizontalAlignment = HorizontalAlignment.Center }, 17));
        else
        {
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
            var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            list.AddThemeConstantOverride("separation", 6);
            scroll.AddChild(list);
            column.AddChild(scroll);
            foreach (var (dir, info) in worlds)
            {
                string folder = Path.GetFileName(dir);
                var row = WorldRow(info!.Name, info.LastPlayed.ToLocalTime().ToString(Lang.Current == GameLanguage.English ? "yyyy-MM-dd HH:mm" : "dd.MM.yyyy HH:mm"));
                row.Pressed += () =>
                {
                    if (TakeName(out var player)) _main.StartLocal(folder, info.Name, null, player);
                };
                list.AddChild(row);
                first ??= row;
            }
            _list = (scroll, list);
        }
        var back = AddButton("Zurück", ShowStart);
        Hang(first ?? back);
    }

    private (ScrollContainer Scroll, VBoxContainer Rows)? _list;

    /// <summary>Ein Brett der Liste: links der Name der Welt, rechts, wann sie zuletzt gespielt wurde.</summary>
    private static Button WorldRow(string name, string when)
    {
        var row = Speech.Own(new Button { TooltipText = name });
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        lines.AddThemeConstantOverride("separation", -4);
        lines.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 0);
        (lines.OffsetLeft, lines.OffsetRight) = (12, -12);
        var title = Speech.Own(new Label { Text = name, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis });
        var date = Speech.Own(new Label { Text = when });
        date.AddThemeColorOverride("font_color", UiTheme.LightSoft);
        lines.AddChild(Written(title, 18));
        lines.AddChild(Written(date, 16));
        row.AddChild(lines);
        return row;
    }

    /// <summary>Beitreten über die Adresse. Auch für den Probelauf.</summary>
    public void ShowJoin()
    {
        Turn(ShowStart);
        var column = AddPanel("Mehrspieler");
        var address = new LineEdit { PlaceholderText = "Adresse, z. B. 192.168.1.20", Text = GameSettings.LastServer, CustomMinimumSize = new Vector2(0, 40) };
        address.TextSubmitted += _ => Join(address.Text.Trim());
        column.AddChild(Written(address, 17));
        AddButton("Beitreten", () => Join(address.Text.Trim()));
        AddButton("Zurück", ShowStart);
        Hang(address);
    }

    /// <summary>Die Welt verlangt ein Passwort. Gespeichert wird es nirgends.</summary>
    public void ShowPassword(string host, int port, string player, string message)
    {
        Turn(ShowJoin);
        var column = AddPanel("Passwort");
        column.AddChild(Written(new Label { Text = "Diese Welt verlangt ein Passwort.", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart }, 17));
        var field = new LineEdit { PlaceholderText = "Passwort", Secret = true, MaxLength = JoinPassword.MaxLength, CustomMinimumSize = new Vector2(0, 40) };
        void Send()
        {
            if (JoinPassword.Clean(field.Text).Length == 0) { ShowMessage("Bitte das Passwort eingeben."); return; }
            ShowMessage("Verbinde …");
            _main.Join(host, port, player, field.Text);
        }
        field.TextSubmitted += _ => Send();
        column.AddChild(Written(field, 17));
        AddButton("Beitreten", Send);
        AddButton("Zurück", ShowJoin);
        Hang(field);
        ShowMessage(message);
    }

    private void Join(string text)
    {
        if (!TakeName(out var player)) return;
        string host = text;
        int port = Protocol.DefaultPort;
        int colon = text.LastIndexOf(':');
        if (colon > 0 && int.TryParse(text[(colon + 1)..], out int p))
        {
            host = text[..colon];
            port = p;
        }
        if (host.Length == 0) { ShowMessage("Bitte eine Adresse eingeben."); return; }
        GameSettings.LastServer = text;
        ShowMessage("Verbinde …");
        _main.Join(host, port, player);
    }

    /// <summary>Ordnername aus dem Weltnamen, ohne Sonderzeichen und ohne Doppelte.</summary>
    private static string UniqueFolder(string name)
    {
        string baseName = Regex.Replace(name, "[^A-Za-z0-9_-]+", "_").Trim('_');
        if (baseName.Length == 0) baseName = "Welt";
        string folder = baseName;
        for (int i = 2; Directory.Exists(Path.Combine(Main.SavesDirectory, folder)); i++) folder = $"{baseName}_{i}";
        return folder;
    }
}
