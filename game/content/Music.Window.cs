using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game.Ui;

/// <summary>Was man auf diesem Instrument spielen will: frei, mit jemandem in der Nähe oder ein Stück aus der Liste.</summary>
public partial class MusicWindow(GameClient client, MusicStage stage) : StudioWindow
{
    private const int Line = 32;

    private ScrollContainer _scroll = null!;
    private VBoxContainer _list = null!;
    private Button _free = null!, _join = null!;
    private readonly Dictionary<byte, Button> _pieces = [];
    private Instrument _kind;
    private BlockPos? _at;
    private ushort _held;
    private byte? _band;

    /// <summary>Gewählt: dieses Stück (<see cref="PlayMsg.Free"/>: frei), auf dem Instrument dort oder dem in der Hand.</summary>
    public event Action<byte, BlockPos?>? Chosen;

    /// <summary>Wo man steht.</summary>
    public required Func<Vec3d> Standing { get; init; }

    protected override void Build()
    {
        Box.CustomMinimumSize = new Vector2(430, 0);
        _free = Entry("Frei spielen", () => Choose(PlayMsg.Free));
        Box.AddChild(_free);
        _join = Entry("", () => { if (_band is { } piece) Choose(piece); });
        _join.AddThemeColorOverride("font_color", UiTheme.Gold);
        Box.AddChild(_join);
        Box.AddChild(_scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
        _scroll.AddChild(_list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _list.AddThemeConstantOverride("separation", 3);
        for (byte i = 0; i < Scores.All.Length; i++)
        {
            byte number = i;
            var piece = Scores.All[i];
            var b = Entry(piece.Title, () => Choose(number));
            double s = Arranger.Seconds(piece);
            var time = new Label
            {
                Text = $"{(int)s / 60}:{(int)s % 60:00}", HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore,
                AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
            };
            time.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            time.OffsetRight = -14;
            b.AddChild(time);
            _list.AddChild(b);
            _pieces[i] = b;
        }
        var row = Row(Box, BoxContainer.AlignmentMode.Center);
        var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(200, 36) };
        close.Pressed += RequestClose;
        row.AddChild(close);
    }

    private static Button Entry(string text, Action pressed)
    {
        var b = new Button { Text = text, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, Line), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        b.Pressed += pressed;
        return b;
    }

    public void Open(Instrument kind, BlockPos? at)
    {
        (_kind, _at, _held) = (kind, at, client.Inventory.SelectedStack.Id);
        Heading.Text = Instruments.Of(kind).Name;
        foreach (var (i, b) in _pieces) b.Visible = Arranger.Suits(Scores.All[i], kind);
        _scroll.ScrollVertical = 0;
        Appear();
    }

    protected override void Fit(bool low) => _scroll.CustomMinimumSize = new Vector2(0, (low ? 7 : 11) * (Line + 3));

    /// <summary>Auch für den Probelauf.</summary>
    public void Choose(byte piece)
    {
        var at = _at;
        RequestClose();
        Chosen?.Invoke(piece, at);
    }

    /// <summary>Für den Probelauf: das Stück, bei dem man mitspielen kann.</summary>
    public byte? Band => _band;

    protected override bool StillThere() => _at is { } at ? MusicIds.StandsAs(client.World.GetBlock(at)) == _kind : client.Inventory.SelectedStack.Id == _held;

    protected override void Step()
    {
        var here = Standing();
        byte? band = null;
        double near = Instruments.Together;
        foreach (var (msg, at) in stage.Bands())
            if (msg.Player != client.PlayerId && (at - here).Length is var far && far <= near && Arranger.Suits(Scores.Of(msg.Piece)!, _kind)) (band, near) = (msg.Piece, far);
        if (band == _band && _join.Visible == band is not null) return;
        _band = band;
        _join.Visible = band is not null;
        if (band is { } piece) _join.Text = Lang.Say($"Mitspielen: {Lang.Say(Scores.Of(piece)!.Title)}");
    }
}
