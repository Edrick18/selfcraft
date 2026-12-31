using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Painting;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>Was der Spieler sich an der Anzeige selbst einrichtet: das Fadenkreuz, Geräusche als Text und angeheftete Rezepte am rechten Rand.</summary>
public partial class Hud
{
    private int _comfortSeen = -1;

    private void StepComfort(double delta)
    {
        if (_comfortSeen != GameSettings.Version)
        {
            _comfortSeen = GameSettings.Version;
            DressCross();
        }
        StepCues();
        StepPins(delta);
    }

    // ---------------- Fadenkreuz ----------------

    private (int Shape, int Size, int Color)? _dressed;

    private void DressCross()
    {
        var v = GameSettings.Options;
        var look = (Shape: v.Int(ComfortOptions.CrossShape), Size: v.Int(ComfortOptions.CrossSize), Color: v.Int(ComfortOptions.CrossColor));
        if (look == _dressed) return;
        _dressed = look;
        var (r, g, b) = ComfortOptions.CrossColors[look.Color];
        var cross = (TextureRect)_cross;
        cross.Texture = Glyphs.Cross(look.Shape) is { } sheet ? PaintedBox.Texture(Glyphs.Bigger(sheet, look.Size)) : null;
        cross.SelfModulate = new Color(r, g, b);
        for (int i = 0; i < _arms.Length; i++)
        {
            _arms[i].Texture = PaintedBox.Texture(Glyphs.Bigger(Glyphs.CrossArm(upright: i < 2), look.Size));
            _arms[i].SelfModulate = cross.SelfModulate;
        }
        var aim = AimSpread;
        AimSpread = null;
        if (aim is not null) SetAimSpread(aim); // die Striche sind jetzt länger
        ShowCross();
    }

    /// <summary>Für den Probelauf: wie groß das Fadenkreuz gemalt ist (Bildpunkte) und in welcher Farbe; ohne Bild leer.</summary>
    public (Vector2 Size, Color Tint) CrossForTest => (((TextureRect)_cross).Texture?.GetSize() ?? default, _cross.SelfModulate);

    // ---------------- Geräusche als Text ----------------

    private const float SideEdge = 12, CueHigh = 24;

    private readonly SoundCueList _cues = new();
    private VBoxContainer? _cueBox;
    private int _cueVersion;

    /// <summary>Wo man steht und wohin man schaut (setzt die Spielsitzung).</summary>
    public Func<(Vec3d Ear, double Yaw)>? Listening { get; set; }

    /// <summary>Für den Probelauf: was gerade als Text dasteht.</summary>
    public IReadOnlyList<SoundCue> Cues => _cues.Cues;

    /// <summary>Ein Klang kommt an (<see cref="Audio.SoundPlayer.Heard"/>).</summary>
    public void Hear(Sound sound, Vec3d? at)
    {
        if (!GameSettings.Options.On(ComfortOptions.SoundTexts) || Listening?.Invoke() is not { } me) return;
        _cues.Add(sound, at - me.Ear, me.Yaw, _clock, placed: at is not null);
    }

    private void StepCues()
    {
        if (!GameSettings.Options.On(ComfortOptions.SoundTexts)) _cues.Clear();
        _cues.Tick(_clock);
        if (_cueBox is not null)
        {
            _cueBox.Size = _cueBox.GetCombinedMinimumSize();
            _cueBox.Position = new Vector2(_root.Size.X - SideEdge - _cueBox.Size.X, SideBottom() - _cueBox.Size.Y).Floor();
        }
        if (_cueVersion == _cues.Version) return;
        _cueVersion = _cues.Version;
        if (_cueBox is null)
        {
            _cueBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            _cueBox.AddThemeConstantOverride("separation", 0);
            _root.AddChild(_cueBox);
            _root.MoveChild(_cueBox, _hurtFlash.GetIndex()); // hinter allen Schleiern
        }
        foreach (var old in _cueBox.GetChildren()) { _cueBox.RemoveChild(old); old.QueueFree(); }
        foreach (var cue in _cues.Cues)
        {
            var line = Speech.Own(Over(16));
            line.Text = CueText(cue);
            line.HorizontalAlignment = HorizontalAlignment.Right;
            line.CustomMinimumSize = new Vector2(0, CueHigh);
            if (cue.Danger) line.AddThemeColorOverride("font_color", LookMissing);
            _cueBox.AddChild(line);
        }
    }

    private static string CueText(SoundCue cue)
    {
        string what = Lang.Say(cue.Text);
        return cue.Side switch
        {
            CueSide.Left => "◀ " + what,
            CueSide.Right => what + " ▶",
            CueSide.Behind => $"{what} ({Lang.Say("hinter dir")})",
            CueSide.Above => $"{what} ({Lang.Say("über dir")})",
            CueSide.Below => $"{what} ({Lang.Say("unter dir")})",
            CueSide.Ahead => $"{what} ({Lang.Say("vor dir")})",
            _ => what,
        };
    }

    /// <summary>So weit nach unten ist der rechte Rand frei: über der Tafel unten rechts oder, wenn die Leisten bis dorthin reichen, über ihnen.</summary>
    private float SideBottom()
    {
        if (BoardAt(GameOptions.BottomRight)) return _boardPlace.Position.Y - 6;
        var bars = _barColumn.GetGlobalRect();
        return _root.Size.X - bars.End.X < 300 ? bars.Position.Y - 6 : _root.Size.Y - 14;
    }

    private float SideTop()
    {
        float top = _corner.HasArea() ? _corner.End.Y + 8 : 10;
        if (BoardAt(GameOptions.TopRight)) top = Math.Max(top, _boardPlace.End.Y + 8);
        return _place.Visible ? Math.Max(top, _place.Position.Y + _place.Size.Y + 6) : top;
    }

    // ---------------- Angeheftete Rezepte ----------------

    private const float PinWide = 236;
    private const double PinsEvery = 0.25; // Sekunden: so oft wird nachgezählt

    private readonly List<PanelContainer> _pinCards = [];
    private int _pinVersion = -1, _pinTongue;
    private double _pinWait;
    private string _pinState = "";

    /// <summary>Was angeheftet ist, und was man davon hat (setzt die Spielsitzung).</summary>
    public RecipePins? Pins { get; set; }
    public Func<Inventory>? PinStock { get; set; }

    /// <summary>Für den Probelauf: die angehefteten Karten am Rand.</summary>
    public IReadOnlyList<PanelContainer> PinCards => _pinCards;

    private void StepPins(double delta)
    {
        if (Pins is not { } pins) return;
        if (pins.All.Count == 0 && _pinCards.Count == 0) return;
        bool turned = _pinVersion != pins.Version || _pinTongue != Lang.Version;
        if (turned || (_pinWait -= delta) <= 0)
        {
            _pinWait = PinsEvery;
            (_pinVersion, _pinTongue) = (pins.Version, Lang.Version);
            var have = PinStock?.Invoke() ?? new Inventory(1);
            var parts = pins.All.Select(p => p.Parts(have)).ToList();
            string state = string.Join('|', parts.Select(p => string.Join(',', p.Select(x => Math.Min(x.Have, 999)))));
            if (turned || state != _pinState)
            {
                _pinState = state;
                foreach (var old in _pinCards) old.QueueFree();
                _pinCards.Clear();
                for (int i = 0; i < pins.All.Count; i++) _pinCards.Add(PinCard(pins.All[i], parts[i]));
            }
        }
        PlacePins();
    }

    private PanelContainer PinCard(RecipePin pin, List<PinPart> parts)
    {
        var card = new PanelContainer { CustomMinimumSize = new Vector2(PinWide, 0), MouseFilter = Control.MouseFilterEnum.Stop, TooltipText = "Klick: lösen" };
        card.AddThemeStyleboxOverride("panel", UiTheme.LookPatch);
        card.GuiInput += e =>
        {
            if (MouseCapture.Captured || !MouseCapture.Accepts(e) || e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            card.AcceptEvent();
            Pins?.Remove(pin.Key);
        };
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 0);
        card.AddChild(box);
        string name = Lang.Say(ItemRegistry.Get(pin.Output.Id).Name);
        box.AddChild(PinLine(pin.Output.Id, 22, pin.Output.Count > 1 ? $"{pin.Output.Count} {name}" : name, "", 15, UiTheme.Light));
        if (pin.Place.Length > 0)
        {
            var place = new Label { Text = pin.Place, MouseFilter = Control.MouseFilterEnum.Ignore, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            place.AddThemeFontSizeOverride("font_size", 12);
            place.AddThemeColorOverride("font_color", LookCalm);
            box.AddChild(place);
        }
        foreach (var part in parts)
            box.AddChild(PinLine(part.Item, 18, Lang.Say(part.Name), $"{Math.Min(part.Have, 999)}/{part.Need}", 13, part.Enough ? LookReady : LookMissing));
        _root.AddChild(card);
        _root.MoveChild(card, _hurtFlash.GetIndex());
        return card;
    }

    private static HBoxContainer PinLine(ushort item, int size, string text, string count, int font, Color tint)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        var icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        icon.ShowIcon(BlockMaterials.Icon(item));
        row.AddChild(icon);
        var name = Speech.Own(new Label
        {
            Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        name.AddThemeFontSizeOverride("font_size", font);
        row.AddChild(name);
        if (count.Length == 0) return row;
        var number = Speech.Own(new Label { Text = count, MouseFilter = Control.MouseFilterEnum.Ignore });
        number.AddThemeFontSizeOverride("font_size", font);
        number.AddThemeColorOverride("font_color", tint);
        row.AddChild(number);
        return row;
    }

    /// <summary>Am rechten Rand untereinander; reicht die Höhe nicht, geht es links daneben weiter.</summary>
    private void PlacePins()
    {
        float top = SideTop(), bottom = SideBottom() - (GameSettings.Options.On(ComfortOptions.SoundTexts) ? SoundCueList.Most * CueHigh + 6 : 0);
        float x = _root.Size.X - SideEdge - PinWide, y = top;
        foreach (var card in _pinCards)
        {
            var size = card.GetCombinedMinimumSize();
            if (y > top && y + size.Y > bottom) (x, y) = (x - PinWide - 6, top);
            (card.Position, card.Size) = (new Vector2(x, y).Floor(), new Vector2(PinWide, size.Y));
            y += size.Y + 6;
        }
    }

    private bool OnPins(Vector2 at) => _pinCards.Exists(c => c.GetGlobalRect().HasPoint(at));
}
