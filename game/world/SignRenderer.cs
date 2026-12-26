using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game.World;

/// <summary>
/// Der Text auf den Schildern (<see cref="GameClient.SignTexts"/>): dunkel eingebrannt, mit einem Hauch Brandrand. Das Brett selbst steckt im
/// Chunk-Netz (Meshing/Models.Shelves.cs). Wenige Zeichen stehen groß da, viele kleiner, immer so, dass alles auf das Brett passt.
/// </summary>
public partial class SignRenderer : Node3D
{
    /// <summary>Schriftgröße, in der gezeichnet wird, und bis wohin man ein Schild noch lesen kann (Blöcke).</summary>
    private const int Pixels = 48, Halo = 10; // Schriftgröße und angesengter Saum darum
    private const float Seen = 28, RelightSeconds = 0.5f;

    private static readonly Color Ink = new(0.15f, 0.085f, 0.045f), Scorch = new(0.34f, 0.19f, 0.08f, 0.55f);

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Label3D> _labels = new();
    private readonly Font _font = Ui.UiFont.Heading;
    private double _relight;

    public SignRenderer(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

    /// <summary>Tageshelligkeit 0..1.</summary>
    public float Daylight { get; set; } = 1;

    /// <summary>Für den Probelauf: was an dieser Stelle zu lesen ist.</summary>
    public string? TextAt(BlockPos pos) => _labels.TryGetValue(pos, out var l) && l.Visible ? l.Text : null;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Text oder Block an dieser Stelle hat sich geändert.</summary>
    public void Refresh(BlockPos pos)
    {
        if (!_client.SignTexts.TryGetValue(pos, out string? text))
        {
            if (_labels.Remove(pos, out var gone)) gone.QueueFree();
            return;
        }
        if (!_labels.TryGetValue(pos, out var l))
        {
            l = new Label3D
            {
                Font = _font, FontSize = Pixels, OutlineSize = Halo, OutlineModulate = Scorch, Shaded = false, DoubleSided = false, LineSpacing = -6,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, AlphaCut = Label3D.AlphaCutMode.Disabled,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                VisibilityRangeEnd = Seen, VisibilityRangeEndMargin = 3, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(l);
            _labels[pos] = l;
        }
        Speech.Own(l).Text = text;
        string[] lines = text.Split('\n');
        float wide = lines.Max(t => _font.GetStringSize(t, HorizontalAlignment.Left, -1, Pixels).X), high = lines.Length * (_font.GetHeight(Pixels) - 6);
        // höchstens so groß, dass zwei Zeilen Platz hätten: Ein kurzes Wort soll nicht über das ganze Brett brüllen
        l.PixelSize = MathF.Min(Signs.TextWide / 16 / (wide + Halo), Signs.TextHigh / 16 / MathF.Max(high, 1.7f * _font.GetHeight(Pixels)));
        Place(pos, l);
    }

    public override void _Process(double delta)
    {
        _relight -= delta;
        if (_relight > 0) return;
        _relight = RelightSeconds;
        foreach (var (pos, l) in _labels) Place(pos, l);
    }

    private void Reposition()
    {
        foreach (var (pos, l) in _labels) Place(pos, l);
    }

    /// <summary>Vor das Brett stellen und an das Licht dort anpassen.</summary>
    private void Place(BlockPos pos, Label3D l)
    {
        ushort block = _client.World.IsLoaded(pos.X, pos.Y, pos.Z) ? _client.World.GetBlock(pos) : BlockIds.Air;
        l.Visible = Shelves.IsSign(block);
        if (!l.Visible) return;
        bool post = Signs.OnPost(block);
        float y = post ? (Signs.PostLow + Signs.PostHigh) / 2 : (Signs.WallLow + Signs.WallHigh) / 2, z = (post ? Signs.PostFront : Signs.WallFront) + 0.16f;
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(Signs.Yaw(block)));
        l.Transform = new Transform3D(turn, _renderer.ToLocal(pos) + new Vector3(0.5f, y / 16, 0.5f) + turn * new Vector3(0, 0, z / 16 - 0.5f));
        var (sky, lamp) = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        static float Curve(float v) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(v, 0, 1), 1.35f);
        float light = MathF.Max(Curve(sky / 15f * Daylight), Curve(lamp / 15f) * 0.95f);
        l.Modulate = new Color(Ink.R * light, Ink.G * light, Ink.B * light);
        l.OutlineModulate = new Color(Scorch.R * light, Scorch.G * light, Scorch.B * light, Scorch.A);
    }
}
