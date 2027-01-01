using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.Painting;
using Selfcraft.Core.Server;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>Anzeige im Spiel: Fadenkreuz, Schnellleiste, Lebenswerte, Abbau-Fortschritt, Ladehinweis, Tod, Chat und Infos (Strg+F3).</summary>
public partial class Hud : CanvasLayer
{
    // Schnellleiste und dahinter (Index HotbarSize) die Nebenhand, links davon angezeigt (Amboss-Umbau, Teil B)
    private const int OffHandIndex = Inventory.HotbarSize;
    private readonly Panel[] _slots = new Panel[Inventory.HotbarSize + 1];
    private readonly TextureRect[] _icons = new TextureRect[Inventory.HotbarSize + 1];
    private readonly Label[] _counts = new Label[Inventory.HotbarSize + 1];
    private readonly Label[] _keys = new Label[Inventory.HotbarSize + 1]; // die Taste in der Ecke jedes Felds
    private (int Keys, int Tongue) _keysShown;
    private readonly PaintedBar[] _wear = new PaintedBar[Inventory.HotbarSize + 1];
    private const int SlotSize = 52;
    private PaintedBar _breakBar = null!;
    private Label _debug = null!;
    private Label _fps = null!;
    private int _fpsValue = -1;
    private Control _loading = null!;
    private Control _root = null!;
    private VBoxContainer _barColumn = null!; // Name, Lebenswerte und Leisten unten in der Mitte
    private VBoxContainer _chatLog = null!;
    private LineEdit _chatInput = null!;
    private readonly List<(Label Line, double Born)> _chatLines = new();
    private double _clock;
    private PaintedBar _health = null!, _satiety = null!, _air = null!;
    private Label _healthText = null!, _satietyText = null!;
    // Heilung läuft: ein ruhig pulsierendes grünes „+“ am Ende der Lebensleiste und ein grüner Strich um sie herum; ohne Heilung nichts davon
    private TextureRect _healSign = null!;
    private Panel _healRing = null!;
    private bool _healing;
    private double _healClock;
    private ColorRect _hurtFlash = null!;
    private ColorRect _sleepVeil = null!;
    private Label _sleepText = null!;
    private bool _sleeping;
    private Control _deathScreen = null!;
    private Label _deathText = null!, _deathLoss = null!, _deathLives = null!;
    private Button _deathButton = null!;
    private Control _deathCenter = null!;
    private Label _itemName = null!;
    private PanelContainer _lookAt = null!;
    private TextureRect _lookIcon = null!, _lookTool = null!;
    private Label _lookName = null!, _lookBreak = null!, _lookState = null!;
    private HBoxContainer _lookBreakRow = null!;
    private VBoxContainer _lookNutrients = null!;
    private readonly NutrientBar[] _nutrientBars = new NutrientBar[Nutrients.Count];
    private readonly Label[] _nutrientLabels = new Label[Nutrients.Count];
    private Label _moistureLabel = null!;
    private string _nutrientKey = "";
    private string _lookKey = "";
    private double _itemNameTime;
    private const int MaxChatLines = 12;
    private const double ChatLineSeconds = 12;
    private const float ChatLeft = 14, ChatWidth = 620;

    /// <summary>Text aus dem Chat-Eingabefeld wurde abgeschickt.</summary>
    public event Action<string>? ChatSubmitted;

    /// <summary>Knopf „Wiederbeleben“ auf dem Todesbildschirm.</summary>
    public event Action? RespawnPressed;

    /// <summary>Knopf „Welt verlassen“ auf dem Todesbildschirm, wenn kein Leben mehr da ist.</summary>
    public event Action? LeavePressed;

    public bool DeathVisible => _deathScreen.Visible;

    /// <summary>Der Text des Todesbildschirms; unter dem Pausenmenü schiene er sonst durch die Knöpfe.</summary>
    public bool DeathTextShown { set => _deathCenter.Visible = value; }

    /// <summary>Der Todesbildschirm steht da, und es gibt kein Leben mehr.</summary>
    public bool LivesOver { get; private set; }

    /// <summary>Oberkante von Leben und Sättigung im Bild.</summary>
    public float VitalsTopForProbe => _health.GetGlobalRect().Position.Y;

    /// <summary>Für den Probelauf: was die Anzeige oben in der Mitte gerade sagt.</summary>
    public string LookAtText => _lookAt.Visible
        ? $"{_lookName.Text} | {_lookBreak.Text} | {_lookState.Text}" + (_lookNutrients.Visible ? " | " + string.Join(" · ", _nutrientLabels.Select(l => l.Text)) + " · " + _moistureLabel.Text : "")
        : "";

    /// <summary>Für den Probelauf: ist Feld <paramref name="i"/> der Schnellleiste als gewählt markiert?</summary>
    public bool HotbarMarked(int i) => _slots[i].GetThemeStylebox("panel") == UiTheme.SlotSelected;

    public bool ChatOpen => _chatInput.Visible;

    public bool DebugVisible
    {
        get => _debug.Visible;
        set => _debug.Visible = value;
    }

    public override void _Ready()
    {
        var root = _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = UiTheme.Window };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        // Von hinten nach vorn: Leisten, Schleier, Laden, Zeilen, Todesbildschirm, Chat
        _cross = Picture(Glyphs.Cross());
        _cross.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_cross);
        BuildArms(root); // Hud.Scope.cs
        BuildBars(root);
        root.AddChild(_board = new InfoPanel()); // Hud.Board.cs; hinter allen Schleiern

        _hurtFlash = UiTheme.Veil(new Color("8f1d10", 0), 0.6f, 2.2f);
        root.AddChild(_hurtFlash);

        // Schlafen: das Bild wird dunkel, unten steht die Uhrzeit
        _sleepVeil = UiTheme.Veil(new Color("07070f", 0), 0.95f, 1.2f);
        root.AddChild(_sleepVeil);
        _sleepText = Over(20);
        _sleepText.Visible = false;
        _sleepText.HorizontalAlignment = HorizontalAlignment.Center;
        _sleepText.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _sleepText.GrowHorizontal = Control.GrowDirection.Both;
        _sleepText.Position += new Vector2(0, -150);
        root.AddChild(_sleepText);

        _debug = Over();
        _debug.Position = new Vector2(12, 10);
        _debug.Visible = false;
        root.AddChild(_debug);

        _fps = Over();
        _fps.Visible = false;
        root.AddChild(_fps);

        BuildLoading(root);

        BuildLookAt(root);
        BuildDeath(root);
        _deathScreen.VisibilityChanged += ShowCross; // Hud.Scope.cs
        BuildChat(root);
        BuildPointerParts(root); // Hud.Pointer.cs
    }

    /// <summary>Schrift, die ohne Brett darunter über der Welt steht.</summary>
    private static Label Over(int size = 16)
    {
        var label = new Label { Theme = UiTheme.OverWorld, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }

    /// <summary>Ein gemaltes Zeichen in seiner eigenen Größe, mittig in der Fläche.</summary>
    private static TextureRect Picture(Sheet sheet) => new()
    {
        Texture = PaintedBox.Texture(sheet), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>Unten in der Mitte: Name des Gegenstands, Lebenswerte, Nebenhand und Schnellleiste; dazu der Fortschritt unter dem Fadenkreuz.</summary>
    private void BuildBars(Control root)
    {
        _breakBar = new PaintedBar(new Vector2(120, 8), new Rect2I(1, 1, 58, 2), Stuff.Chalk, new PaintedBox(Carvings.Track)) { Visible = false };
        _breakBar.SetAnchorsPreset(Control.LayoutPreset.Center);
        _breakBar.Position += new Vector2(-60, 26);
        root.AddChild(_breakBar);

        var column = _barColumn = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End, MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 6);
        column.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        column.GrowHorizontal = Control.GrowDirection.Both;
        column.GrowVertical = Control.GrowDirection.Begin;
        column.Position += new Vector2(0, -6);
        root.AddChild(column);

        _itemName = Over();
        _itemName.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(_itemName);

        // Lebenswerte über der Schnellleiste: links Leben (und Luft unter Wasser), rechts Sättigung
        var vitals = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        _vitalsRow = vitals;
        vitals.AddThemeConstantOverride("separation", 20);
        column.AddChild(vitals);
        var left = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        left.AddThemeConstantOverride("separation", 4);
        vitals.AddChild(left);
        (_air, _) = MakeBar(Stuff.Chalk, 3, left);
        _air.Tint = UiTheme.Dyed("5f93b8");
        _air.Visible = false;
        (_health, _healthText) = MakeBar(Stuff.RedChalk, 1, left);
        _healRing = new Panel { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _healRing.AddThemeStyleboxOverride("panel", new PaintedBox((w, h, seed) => Carvings.Ring(w, h, Stuff.Chalk, seed), over: 2));
        _healRing.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _health.AddChild(_healRing);
        _healSign = Picture(Glyphs.Plus());
        _healSign.Visible = false;
        _healSign.AnchorLeft = _healSign.AnchorRight = 1;
        _healSign.AnchorTop = _healSign.AnchorBottom = 0.5f;
        (_healSign.OffsetLeft, _healSign.OffsetRight, _healSign.OffsetTop, _healSign.OffsetBottom) = (2, 18, -8, 8);
        _health.AddChild(_healSign);
        var right = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End, MouseFilter = Control.MouseFilterEnum.Ignore };
        vitals.AddChild(right);
        (_satiety, _satietyText) = MakeBar(Stuff.Ochre, 2, right);

        var bar = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        _hotbarRow = bar;
        bar.AddThemeConstantOverride("separation", 14);
        column.AddChild(bar);
        var hand = Shelf(bar);
        hand.AddChild(MakeSlot(OffHandIndex));
        _slots[OffHandIndex].TooltipText = "Nebenhand";
        var row = Shelf(bar);
        for (int i = 0; i < Inventory.HotbarSize; i++) row.AddChild(MakeSlot(i));
        _bagBar = new BagBar(Shelf(bar));
        ShowKeys();
    }

    /// <summary>Die Beschriftung in der Ecke eines Felds, zehn ist die Nebenhand (für die Probe).</summary>
    public Label KeyLabelForProbe(int slot) => _keys[slot];

    /// <summary>Die Tasten an der Schnellleiste und an der Nebenhand, wie sie gerade belegt sind.</summary>
    private void ShowKeys()
    {
        _keysShown = (KeyTexts.Version, Lang.Version);
        _keys[OffHandIndex].Text = KeyTexts.Short(GameAction.SwapHands);
        for (int i = 0; i < Inventory.HotbarSize; i++) _keys[i].Text = KeyTexts.Short(GameAction.Slot1 + i);
        foreach (var key in _keys) key.AddThemeFontSizeOverride("font_size", KeyTexts.Pad == PadStyle.None ? 11 : 15);
        if (KeyTexts.Pad == PadStyle.None) return;
        // Am Gamepad braucht ein Platz zwei Schultertasten; an den Enden steht, womit man die Leiste durchgeht
        if (_keys[0].Text.Length == 0) _keys[0].Text = KeyTexts.Short(GameAction.PrevSlot);
        if (_keys[Inventory.HotbarSize - 1].Text.Length == 0) _keys[Inventory.HotbarSize - 1].Text = KeyTexts.Short(GameAction.NextSlot);
    }

    /// <summary>Brett mit einer Reihe Felder darauf.</summary>
    private static HBoxContainer Shelf(Control parent)
    {
        var shelf = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        shelf.AddThemeStyleboxOverride("panel", UiTheme.Shelf(6));
        parent.AddChild(shelf);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 4);
        shelf.AddChild(row);
        return row;
    }

    private Panel MakeSlot(int i)
    {
        var slot = _slots[i] = new Panel { CustomMinimumSize = new Vector2(SlotSize, SlotSize) };
        slot.AddThemeStyleboxOverride("panel", UiTheme.Slot);
        slot.GuiInput += e => SlotInput(i, e); // Hud.Pointer.cs
        slot.AddChild(_icons[i] = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Position = new Vector2(8, 8),
            Size = new Vector2(36, 36),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var number = _keys[i] = Speech.Own(Over(11)); // schon übersetzt (KeyTexts)
        number.Position = new Vector2(6, 2);
        number.AddThemeColorOverride("font_color", UiTheme.LightSoft);
        slot.AddChild(number);
        var count = _counts[i] = Over();
        count.HorizontalAlignment = HorizontalAlignment.Right;
        (count.Position, count.Size) = (new Vector2(2, SlotSize - 27), new Vector2(SlotSize - 8, 22));
        slot.AddChild(count);
        // Abnutzung: Kreidestrich am unteren Rand, von Moosgrün über Ocker nach Rot
        slot.AddChild(_wear[i] = new PaintedBar(new Vector2(44, 8), new Rect2I(1, 1, 20, 2), Stuff.Chalk, WearGroove) { Position = new Vector2(4, SlotSize - 11), Visible = false });
        return slot;
    }

    private static readonly StyleBox WearGroove = new PaintedBox(Carvings.Track);

    private static (PaintedBar Bar, Label Text) MakeBar(Stuff paint, uint seed, Control parent)
    {
        var bar = new PaintedBar(new Vector2(260, 20), new Rect2I(4, 2, 122, 5), paint, UiTheme.Bar, seed);
        var text = Over(13);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.VerticalAlignment = VerticalAlignment.Center;
        text.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        bar.AddChild(text);
        parent.AddChild(bar);
        return (bar, text);
    }

    /// <summary>Was man anschaut, oben in der Mitte.</summary>
    private void BuildLookAt(Control root)
    {
        _lookAt = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _lookAt.AddThemeStyleboxOverride("panel", UiTheme.LookPatch);
        _lookAt.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _lookAt.GrowHorizontal = Control.GrowDirection.Both;
        _lookAt.Position += new Vector2(0, 10);
        var lookRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        lookRow.AddThemeConstantOverride("separation", 10);
        _lookAt.AddChild(lookRow);
        _lookIcon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            CustomMinimumSize = new Vector2(40, 40),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        lookRow.AddChild(_lookIcon);
        var lookText = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        lookText.AddThemeConstantOverride("separation", 0);
        lookRow.AddChild(lookText);
        _lookName = new Label();
        _lookName.AddThemeFontSizeOverride("font_size", 18);
        _lookBreak = new Label();
        _lookBreak.AddThemeFontSizeOverride("font_size", 13);
        _lookState = new Label();
        _lookState.AddThemeFontSizeOverride("font_size", 13);
        lookText.AddChild(_lookName);
        _lookBreakRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _lookBreakRow.AddThemeConstantOverride("separation", 5);
        _lookTool = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(24, 24),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        _lookBreakRow.AddChild(_lookTool);
        _lookBreakRow.AddChild(_lookBreak);
        lookText.AddChild(_lookBreakRow);
        lookText.AddChild(_lookState);

        // Nährstoffe des Ackers: drei Balken mit Strich beim natürlichen Niveau
        _lookNutrients = new VBoxContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _lookNutrients.AddThemeConstantOverride("separation", 1);
        Color[] colors = [new("7da04a"), new("cd8a3f"), new("9a80bd")];
        for (int i = 0; i < Nutrients.Count; i++)
        {
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 6);
            _nutrientBars[i] = new NutrientBar(colors[i]);
            _nutrientLabels[i] = new Label { CustomMinimumSize = new Vector2(120, 0) };
            _nutrientLabels[i].AddThemeFontSizeOverride("font_size", 12);
            _nutrientLabels[i].AddThemeColorOverride("font_color", colors[i].Lightened(0.4f));
            row.AddChild(_nutrientBars[i]);
            row.AddChild(_nutrientLabels[i]);
            _lookNutrients.AddChild(row);
        }
        _moistureLabel = new Label();
        _moistureLabel.AddThemeFontSizeOverride("font_size", 12);
        _moistureLabel.AddThemeColorOverride("font_color", LookCalm);
        _lookNutrients.AddChild(_moistureLabel);
        lookText.AddChild(_lookNutrients);
        root.AddChild(_lookAt);
    }

    private static readonly Color LookPlain = new("dccaa4"), LookCalm = new("a9cbd0"), LookDry = new("e3b25c"), LookMissing = new("ec8468"), LookReady = new("a9cf83");

    private const int DeathWidth = 440, DeathEdge = 16;

    private void BuildDeath(Control root)
    {
        _deathScreen = new Control { Visible = false };
        _deathScreen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _deathScreen.AddChild(UiTheme.Veil(new Color("3d0a06", 0.55f), 0.95f, 1.6f));
        _deathCenter = new CenterContainer();
        _deathCenter.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _deathScreen.AddChild(_deathCenter);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(DeathEdge));
        _deathCenter.AddChild(frame);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(DeathWidth, 0) };
        column.AddThemeConstantOverride("separation", 12);
        frame.AddChild(column);
        var title = UiTheme.TitlePlate("Du bist gestorben", 44);
        column.AddChild(title);

        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(20));
        column.AddChild(sheet);
        var text = new VBoxContainer();
        text.AddThemeConstantOverride("separation", 12);
        sheet.AddChild(text);
        Label Line(int size)
        {
            var line = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(DeathWidth - 40, 0) };
            line.AddThemeFontSizeOverride("font_size", size);
            text.AddChild(line);
            return line;
        }
        _deathText = Line(20);
        _deathLoss = Line(16);
        _deathLoss.AddThemeColorOverride("font_color", UiTheme.InkSoft);
        _deathLives = Line(20);
        _deathButton = new Button { CustomMinimumSize = new Vector2(260, 48), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _deathButton.AddThemeFontSizeOverride("font_size", 16);
        _deathButton.Pressed += () => (LivesOver ? LeavePressed : RespawnPressed)?.Invoke();
        column.AddChild(_deathButton);
        root.AddChild(_deathScreen);
    }

    private void BuildLoading(Control root)
    {
        var wall = new Panel();
        wall.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        wall.AddThemeStyleboxOverride("panel", UiTheme.Backdrop);
        wall.AddChild(UiTheme.Veil(new Color("050302", 0.6f), 0, 1));
        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        wall.AddChild(center);
        var plate = UiTheme.TitlePlate("Welt wird geladen …", 32);
        plate.CustomMinimumSize = new Vector2(440, 72);
        center.AddChild(plate);
        root.AddChild(_loading = wall);
    }

    /// <summary>Chat links unten. Er liegt vor dem Schleier des Todesbildschirms: Nach dem letzten Leben geht es nur noch hier und im Pausenmenü weiter.</summary>
    private void BuildChat(Control root)
    {
        _chatLog = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        _chatLog.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _chatLog.GrowVertical = Control.GrowDirection.Begin;
        _chatLog.AddThemeConstantOverride("separation", 0);
        root.AddChild(_chatLog);

        _chatInput = new LineEdit { Visible = false, MaxLength = ChatSendMsg.MaxLength, CustomMinimumSize = new Vector2(ChatWidth, 34) };
        _chatInput.AddThemeFontSizeOverride("font_size", 16);
        _chatInput.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _chatInput.GrowVertical = Control.GrowDirection.Begin;
        _chatInput.TextSubmitted += text =>
        {
            _typed.Add(text);
            CloseChat();
            if (text.Trim().Length > 0) ChatSubmitted?.Invoke(text);
        };
        root.AddChild(_chatInput);
        BuildChatReading(root); // Hud.Chat.cs
        BuildDamage(root); // Hud.Damage.cs
        root.Resized += PlaceChat;
        _air.VisibilityChanged += PlaceChat;
        _deathScreen.VisibilityChanged += PlaceChat;
        PlaceChat();
    }

    private float _chatWide;
    private Control? _note;

    /// <summary>Die Eingabe steht über den Lebenswerten, der Verlauf über der Eingabe; neben dem Todesbildschirm bricht er früher um.</summary>
    private void PlaceChat()
    {
        float under = _air.Visible ? -128 : -104;
        if (BoardAt(GameOptions.BottomLeft)) under = Math.Min(under, _boardPlace.Position.Y - _root.Size.Y - 6); // die Tafel unten links bleibt darunter frei
        (_chatInput.OffsetLeft, _chatInput.OffsetRight, _chatInput.OffsetTop, _chatInput.OffsetBottom) = (ChatLeft, ChatLeft + ChatWidth, under - 34, under);
        _chatWide = ChatWidth;
        // Das Schild der Überschrift steht noch einmal zwanzig Punkte über den Rahmen hinaus
        if (_deathScreen.Visible) _chatWide = Math.Clamp((_root.Size.X - DeathWidth) / 2 - DeathEdge - 20 - 12 - ChatLeft, 200, ChatWidth);
        foreach (var (line, _) in _chatLines) line.CustomMinimumSize = new Vector2(_chatWide, 0);
        (_chatLog.OffsetLeft, _chatLog.OffsetRight, _chatLog.OffsetTop, _chatLog.OffsetBottom) = (ChatLeft, ChatLeft + _chatWide, under - 38, under - 38);
        (_newer.Position, _newer.Size) = (new Vector2(ChatLeft + ChatWidth - 212, _root.Size.Y + under - 28), new Vector2(200, 22)); // rechts im Eingabefeld
        PlaceDamage(under); // Hud.Damage.cs
    }

    /// <summary>Etwas, das zur Anzeige gehört, aber selbst entscheidet, wann es da ist (Erznotiz): hinter alle Schleier.</summary>
    public void AddNote(Control note)
    {
        LetMouseThrough(note);
        _root.AddChild(_note = note);
        _noteTop = note.Position.Y;
        _root.MoveChild(note, _hurtFlash.GetIndex());
    }

    /// <summary>Leben, Sättigung und Atemluft vom Server.</summary>
    private Control _vitalsRow = null!, _hotbarRow = null!;

    /// <summary>Wer zuschaut, hat weder Leben noch Schnellleiste.</summary>
    public void SetSpectator(bool watching) => (_vitalsRow.Visible, _hotbarRow.Visible) = (!watching, !watching);

    /// <summary>Für den Probelauf: ob Leben und Schnellleiste zu sehen sind.</summary>
    public bool BarsShown => _vitalsRow.Visible && _hotbarRow.Visible;

    public void SetVitals(PlayerStatsMsg s)
    {
        _health.Set(s.Health / s.MaxHealth);
        _healthText.Text = $"Leben {s.Health:0.0} / {s.MaxHealth:0.0}";
        SetHealing(HealingSign.Shown(s));
        _satiety.Set(s.Satiety / 1500);
        _satietyText.Text = $"Sättigung {s.Satiety:0} / 1500";
        _air.Visible = s.Air < s.MaxAir - 0.01f;
        _air.Set(s.Air / s.MaxAir);
    }

    private static readonly Color HealGreen = UiTheme.Dyed("79a84a");

    /// <summary>Für den Probelauf: läuft die Heilung, und ist das Zeichen an der Lebensleiste zu sehen?</summary>
    public bool HealingShown => _healSign.Visible;

    /// <summary>Für den Probelauf: wo das Zeichen auf dem Bild liegt (leer, wenn es nicht zu sehen ist).</summary>
    public Rect2 HealingSignRect => _healSign.Visible ? _healSign.GetGlobalRect() : default;

    /// <summary>Das Zeichen der laufenden Heilung an- oder ausschalten (ändert nichts, wenn der Zustand schon stimmt).</summary>
    private void SetHealing(bool on)
    {
        if (on == _healing) return;
        _healing = on;
        _healSign.Visible = _healRing.Visible = on;
        if (on) _healClock = 0;
    }

    /// <summary>Schlafen: das Bild dunkel stellen und die Schlafanzeige zeigen; ohne Schlaf wieder hell.</summary>
    public void SetSleeping(bool sleeping, string text = "")
    {
        _sleeping = sleeping;
        _sleepText.Text = text;
        _sleepText.Visible = sleeping;
    }

    /// <summary>Wie dunkel das Schlafbild gerade ist (0 bis 1), für den Probelauf.</summary>
    public float SleepDarkness => _sleepVeil.Color.A;

    /// <summary>Kurzes rotes Aufblitzen bei Schaden.</summary>
    public void FlashHurt(float amount)
    {
        _hurtFlash.Color = _hurtFlash.Color with { A = Math.Clamp(0.14f + amount * 0.03f, 0.14f, 0.32f) };
    }

    /// <summary>
    /// Todesbildschirm: woran, ob etwas liegen blieb und wie viele Leben noch da sind (−1: unbegrenzt, dann steht nichts davon da). Nach dem
    /// letzten Leben führt der Knopf ins Hauptmenü.
    /// </summary>
    public void ShowDeath(string text, int lives, DeathPenalty penalty)
    {
        LivesOver = lives == 0;
        _deathText.Text = text;
        _deathLoss.Text = penalty == DeathPenalty.DropAll ? "Was du bei dir hattest, liegt am Ort deines Todes." : penalty == DeathPenalty.KeepHotbar ? "Deine Taschen liegen am Ort deines Todes." : "Was du verloren hast, liegt am Ort deines Todes.";
        _deathLoss.Visible = penalty != DeathPenalty.KeepAll;
        _deathLives.Text = LivesOver ? "Das war dein letztes Leben." : $"Noch {lives} Leben";
        _deathLives.Visible = lives >= 0;
        _deathButton.Text = LivesOver ? "Welt verlassen" : "Wiederbeleben";
        _deathScreen.Visible = true;
        CloseChat();
    }

    public void HideDeath()
    {
        LivesOver = false;
        _deathScreen.Visible = false;
    }

    /// <summary>Die Namenszeile des gewählten Gegenstands, leer, wenn sie schon wieder weg ist.</summary>
    public string ItemNameShown => _itemNameTime > 0 ? _itemName.Text : "";

    /// <summary>Name des gewählten Gegenstands kurz über der Schnellleiste zeigen.</summary>
    public void ShowItemName(string text)
    {
        _itemName.Text = text;
        _itemNameTime = 2.5;
        _itemName.Modulate = Colors.White;
    }

    /// <summary>
    /// Anzeige des angeschauten Blocks oder Tiers. <paramref name="name"/> null blendet sie aus.
    /// <paramref name="toolMissing"/> färbt die Abbau-Zeile rot (das gehaltene Werkzeug reicht nicht).
    /// </summary>
    public void SetLookAt(string? name, Texture2D? icon = null, string breakText = "", bool toolMissing = false, string state = "") =>
        SetLookAt(name, icon, new Selfcraft.Core.Items.ToolNeed(breakText, 0, toolMissing ? Selfcraft.Core.Items.ToolFit.Missing : Selfcraft.Core.Items.ToolFit.Free), state);

    /// <summary>
    /// Dasselbe mit dem Werkzeug, das man mindestens braucht: sein Bild steht vor der Zeile, grün heißt, das in der Hand reicht, rot, es reicht nicht.
    /// </summary>
    public void SetLookAt(string? name, Texture2D? icon, Selfcraft.Core.Items.ToolNeed need, string state = "")
    {
        if (name is null)
        {
            if (_lookAt.Visible) _lookAt.Visible = false;
            return;
        }
        string key = $"{name}|{icon?.GetRid()}|{need}|{state}";
        if (_lookAt.Visible && key == _lookKey) return;
        _lookKey = key;
        _lookAt.Visible = true;
        _lookName.Text = name;
        _lookIcon.ShowIcon(icon);
        _lookIcon.Visible = icon is not null;
        _lookBreak.Text = need.Text;
        _lookBreakRow.Visible = need.Text.Length > 0;
        _lookTool.Visible = need.Tool != 0;
        if (need.Tool != 0) _lookTool.ShowIcon(BlockMaterials.Icon(need.Tool));
        _lookBreak.AddThemeColorOverride("font_color", need.Fit switch
        {
            Selfcraft.Core.Items.ToolFit.Missing => LookMissing,
            Selfcraft.Core.Items.ToolFit.Ready => LookReady,
            _ => LookPlain,
        });
        _lookState.Text = state;
        _lookState.Visible = state.Length > 0;
        _lookState.AddThemeColorOverride("font_color", state.StartsWith("Trocken") || state.Contains("trocken") ? LookDry : LookCalm);
        CenterLookAt();
    }

    /// <summary>Nährstoffbalken unter dem Blickziel (beim Acker und der Pflanze darauf); null blendet sie aus. Ohne <paramref name="moisture"/> fehlt nur die Zeile zur Feuchte.</summary>
    public void SetLookNutrients(SoilNutrients? values, double natural, double? moisture = null)
    {
        string key = values is { } k ? $"{k.N:0}|{k.P:0}|{k.K:0}|{natural:0}|{moisture:0}" : "";
        if (key == _nutrientKey) return;
        _nutrientKey = key;
        _lookNutrients.Visible = values is not null;
        if (values is { } v)
        {
            foreach (var n in Nutrients.All)
            {
                int i = (int)n;
                _nutrientBars[i].Set((float)v[n], (float)natural);
                _nutrientLabels[i].Text = $"{Nutrients.Names[i]} {v[n]:0}";
            }
            _moistureLabel.Visible = moisture is not null;
            _moistureLabel.Text = moisture is null ? "" : moisture < Farming.MinMoisture * 100 ? $"Feuchte {moisture:0} %: zu trocken" : $"Feuchte {moisture:0} %";
        }
        CenterLookAt();
    }

    private Rect2 _corner; // hier liegt die kleine Karte, leer: sie ist aus

    /// <summary>
    /// Die kleine Karte gehört oben rechts in die Ecke: Solange sie zu sehen ist, hängt die Info-Tafel dort darunter, und das Angeschaute macht beiden
    /// Platz, falls es sonst an sie stieße. Leer: Sie ist aus. Zurück kommt, wie weit die Ecke belegt ist; darunter ist wieder frei.
    /// </summary>
    public float MakeRoomFor(Rect2 map)
    {
        if (map != _corner)
        {
            _corner = map;
            PlaceBoard();
            CenterLookAt();
        }
        return BoardAt(GameOptions.TopRight) ? _boardPlace.End.Y : map.End.Y;
    }

    /// <summary>Mittig halten, auch wenn sich die Größe ändert.</summary>
    private void CenterLookAt()
    {
        _lookAt.ResetSize();
        // Auf runde Maße aufgehen lassen: Sonst hätte jeder Name seinen eigenen Lederfleck, und bei laufenden Zahlen zappelte der Rand
        _lookAt.Size = new Vector2(Mathf.Ceil(_lookAt.Size.X / 16) * 16, Mathf.Ceil(_lookAt.Size.Y / 4) * 4);
        var at = new Vector2(Mathf.Floor((_lookAt.GetParentAreaSize().X - _lookAt.Size.X) / 2), 10);
        // So weit reicht der freie Streifen oben zwischen kleiner Karte und Info-Tafel
        float left = 10, right = _lookAt.GetParentAreaSize().X - 10, below = 0;
        if (_corner.HasArea()) (right, below) = (Math.Min(right, _corner.Position.X - 8), _corner.End.Y);
        if (BoardAt(GameOptions.TopRight)) (right, below) = (Math.Min(right, _boardPlace.Position.X - 8), Math.Max(below, _boardPlace.End.Y));
        if (BoardAt(GameOptions.TopLeft)) (left, below) = (_boardPlace.End.X + 8, Math.Max(below, _boardPlace.End.Y));
        if (at.X < left || at.X + _lookAt.Size.X > right)
        {
            // Schmales Spielfenster: zur Seite rücken, und reicht auch das nicht, unter die Tafel
            float beside = Math.Max(left, Math.Min(at.X, right - _lookAt.Size.X));
            at = beside + _lookAt.Size.X <= right ? new Vector2(beside, 10) : new Vector2(at.X, below + 6);
        }
        _lookAt.Position = at;
    }

    public void SetLoading(bool loading)
    {
        if (_loading.Visible != loading) _loading.Visible = loading;
    }

    /// <summary>Rüstungs-Baukasten: woraus zusammengebaute Stücke bestehen (für ihr Bild); setzt die Spielsitzung.</summary>
    public ArmorBook? Builds { get; set; }

    private BagBar _bagBar = null!; // die vier Taschenplätze (BagBar.cs)

    public void UpdateHotbar(Inventory inv, ItemStack offHand)
    {
        _bagBar.Update(inv);
        for (int i = 0; i <= Inventory.HotbarSize; i++)
        {
            var s = i == OffHandIndex ? offHand : inv[i];
            _icons[i].ShowIcon(ArmorUi.Icon(s, Builds));
            _icons[i].Modulate = ArmorUi.Tint(s);
            _counts[i].Text = s.IsEmpty || s.Count == 1 ? "" : s.Count.ToString();
            // Abnutzung von Werkzeugen als kleiner Balken (grün → rot)
            if (!s.IsEmpty && (ItemRegistry.Tool(s.Id) is not null || ItemRegistry.Shield(s.Id) is not null) && ArmorUi.Left(s) is { } left)
            {
                _wear[i].Visible = true;
                _wear[i].Set(left);
                _wear[i].Tint = left > 0.5f ? WearHalf.Lerp(WearGood, left * 2 - 1) : WearBad.Lerp(WearHalf, left * 2);
            }
            else _wear[i].Visible = false;
            var style = i == inv.Selected ? UiTheme.SlotSelected : UiTheme.Slot;
            if (_slots[i].GetThemeStylebox("panel") != style) _slots[i].AddThemeStyleboxOverride("panel", style);
        }
    }

    private static readonly Color WearGood = UiTheme.Dyed("7f9d45"), WearHalf = UiTheme.Dyed("c89a3c"), WearBad = UiTheme.Dyed("b8432c");

    /// <summary>Für den Probelauf: liegt in der angezeigten Nebenhand dieser Gegenstand?</summary>
    public bool OffHandShows(ushort id) => _icons[OffHandIndex].Texture is not null && _icons[OffHandIndex].Texture == BlockMaterials.Icon(id);

    /// <summary>Wo die Info-Tafel und das Angeschaute stehen (für den Probelauf).</summary>
    public (Rect2 Board, Rect2 LookAt) PlacesForTest() => (_board.Visible ? _board.GetGlobalRect() : default, _lookAt.Visible ? _lookAt.GetGlobalRect() : default);

    public void AddChat(ChatKind kind, string text)
    {
        var line = Over();
        if (kind == ChatKind.Player || kind == ChatKind.System && !Lang.Knows(text)) Speech.Own(line); // auch die Ansage eines Admins (/sag) bleibt, wie er sie geschrieben hat
        line.Text = text;
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        line.CustomMinimumSize = new Vector2(_chatWide, 0);
        if (kind == ChatKind.System) line.AddThemeColorOverride("font_color", new Color("efcf83"));
        else if (kind == ChatKind.Reply) line.AddThemeColorOverride("font_color", new Color("b9d6dc"));
        _chatLog.AddChild(line);
        _chatLines.Add((line, _clock));
        if (_scrollback.Add())
        {
            _chatLines[0].Line.QueueFree();
            _chatLines.RemoveAt(0);
        }
        ShowChatWindow(); // Hud.Chat.cs
    }

    /// <summary>Eine Privatnachricht: in eigener Farbe, davor steht, von wem oder an wen sie ist.</summary>
    public void AddPrivate(string name, bool mine, string text)
    {
        AddChat(ChatKind.Player, $"{Lang.Say(mine ? $"Privat an {name}" : $"Privat von {name}")}: {text}");
        _chatLines[^1].Line.AddThemeColorOverride("font_color", new Color("dcb9e6"));
    }

    public void OpenChat(string prefill)
    {
        _chatInput.Text = prefill;
        _chatInput.Visible = true;
        EndChatReading(); // Hud.Chat.cs
        _chatInput.GrabFocus();
        _chatInput.CaretColumn = prefill.Length;
    }

    public void CloseChat()
    {
        _chatInput.ReleaseFocus();
        _chatInput.Visible = false;
        EndChatReading(); // Hud.Chat.cs
    }

    public void SetBreakProgress(double progress)
    {
        _breakBar.Visible = progress > 0;
        _breakBar.Set(progress);
    }

    public void SetDebugText(string text)
    {
        if (_debug.Visible) _debug.Text = text;
    }

    /// <summary>Steht die Bildrate da (für den Probelauf)?</summary>
    public bool FpsSeen => _fps.Visible;

    /// <summary>Die Bildrate oben links, wenn sie in den Einstellungen an ist; mit den Anzeigedaten (Strg+F3) steht sie ohnehin im Text.</summary>
    private void ShowFps()
    {
        _fps.Visible = GameSettings.FpsShown && !_debug.Visible;
        if (!_fps.Visible) return;
        int fps = (int)Engine.GetFramesPerSecond();
        if (fps != _fpsValue) _fps.Text = $"{_fpsValue = fps} FPS";
        _fps.Position = new Vector2(12, BoardAt(GameOptions.TopLeft) ? _boardPlace.End.Y + 6 : 10);
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        PlaceBoard(); // Fenstergröße, Anzeigedaten und die Leisten unten ändern sich jederzeit
        ShowFps();
        StepComfort(delta); // Hud.Comfort.cs
        StepDamage(); // Hud.Damage.cs
        if (_keysShown != (KeyTexts.Version, Lang.Version)) ShowKeys();
        // Ein langer Verlauf reicht im kleinen Fenster bis an den Zettel zum Geologenhammer: Zeilen, die auf ihm lägen, bleiben so lange weg
        float free = _note is { Visible: true } ? _note.Position.Y + _note.Size.Y : 0;
        // Oben hängt die Tafel links oder, neben einer großen Karte, so weit herein, dass der Verlauf an sie stieße
        if ((BoardAt(GameOptions.TopLeft) || BoardAt(GameOptions.TopRight)) && _boardPlace.Position.X < ChatLeft + _chatWide) free = Math.Max(free, _boardPlace.End.Y);
        // Unten links schiebt die Tafel den Verlauf hoch: Er bricht dann unter den Anzeigedaten ab
        if (BoardAt(GameOptions.BottomLeft) && _debug.Visible) free = Math.Max(free, _debug.Position.Y + _debug.GetCombinedMinimumSize().Y);
        foreach (var (line, born) in _chatLines)
        {
            double age = _clock - born;
            float shown = ChatOpen ? 1f : (float)Math.Clamp((ChatLineSeconds - age) / 2, 0, 1);
            line.Modulate = new Color(1, 1, 1, _chatLog.Position.Y + line.Position.Y < free ? 0 : shown);
        }
        if (_itemNameTime > 0)
        {
            _itemNameTime -= delta;
            _itemName.Modulate = new Color(1, 1, 1, (float)Math.Clamp(_itemNameTime, 0, 1));
        }
        if (_healing)
        {
            // sanftes Auf und Ab: Das Zeichen wird heller und blasser, der Strich um die Leiste mit ihm
            _healClock += delta;
            float pulse = HealingSign.Pulse(_healClock);
            _healSign.Modulate = HealGreen with { A = 0.5f + 0.5f * pulse };
            _healRing.Modulate = HealGreen with { A = 0.3f + 0.6f * pulse };
        }
        if (_hurtFlash.Color.A > 0)
            _hurtFlash.Color = _hurtFlash.Color with { A = Math.Max(0, _hurtFlash.Color.A - (float)delta * 0.9f) };
        float veil = Mathf.MoveToward(_sleepVeil.Color.A, _sleeping ? 0.82f : 0f, (float)delta * (_sleeping ? 0.5f : 1.2f));
        _sleepVeil.Color = _sleepVeil.Color with { A = veil };
        _hurtFlash.Visible = _hurtFlash.Color.A > 0;
        _sleepVeil.Visible = veil > 0;
    }
}
