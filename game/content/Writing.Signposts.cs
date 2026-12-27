using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game.World;

/// <summary>
/// Der Text auf den Brettern der Wegweiser (<see cref="GameClient.Signposts"/>), auf beiden Seiten jedes Bretts in der Farbe des Pigments. Die Bretter
/// selbst stecken im Chunk-Netz (Content/Writing/Models.Writing.cs). Die Schrift ist immer so groß, dass sie auf das Brett passt.
/// </summary>
public partial class SignpostLabels : Node3D
{
    private const int Pixels = 48, Halo = 8;
    private const float Seen = 28, RelightSeconds = 0.5f;

    /// <summary>So lang und hoch darf die Schrift sein (Pixel des Blocks).</summary>
    private const float Wide = Models.SignpostTo - Models.SignpostFrom - 1.2f, High = 3.6f;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Func<float> _daylight;
    private readonly Font _font = UiFont.Heading;
    private readonly Dictionary<BlockPos, List<(Label3D Node, int Direction, bool Back)>> _posts = new();
    private double _relight;

    public SignpostLabels(GameClient client, WorldRenderer renderer, Func<float> daylight) => (_client, _renderer, _daylight) = (client, renderer, daylight);

    /// <summary>Für den Probelauf: die sichtbaren Texte dieses Wegweisers nach Richtung.</summary>
    public IReadOnlyList<(int Direction, string Text)> TextsAt(BlockPos foot) => _posts.TryGetValue(foot, out var list)
        ? [.. list.Where(l => !l.Back && l.Node.Visible).Select(l => (l.Direction, l.Node.Text))]
        : [];

    public override void _Ready()
    {
        _renderer.OriginShifted += Reposition;
        foreach (var pos in _client.Signposts.Keys.ToList()) Refresh(pos);
    }

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public void Refresh(BlockPos foot)
    {
        if (_posts.Remove(foot, out var old))
            foreach (var (node, _, _) in old) node.QueueFree();
        if (!_client.Signposts.TryGetValue(foot, out var data)) return;
        var list = _posts[foot] = [];
        var (r, g, b) = WritingIds.PigmentColor(data.Pigment);
        for (int d = 0; d < data.Texts.Length; d++)
        {
            string text = data.Texts[d];
            if (text.Length == 0) continue;
            float wide = _font.GetStringSize(text, HorizontalAlignment.Left, -1, Pixels).X + Halo;
            float pixel = MathF.Min(Wide / 16 / wide, High / 16 / _font.GetHeight(Pixels));
            foreach (bool back in (bool[])[false, true])
            {
                var label = new Label3D
                {
                    Font = _font, FontSize = Pixels, OutlineSize = Halo, Shaded = false, DoubleSided = false, PixelSize = pixel,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, AlphaCut = Label3D.AlphaCutMode.Disabled,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    VisibilityRangeEnd = Seen, VisibilityRangeEndMargin = 3, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                label.SetMeta("ink", new Color(r / 255f, g / 255f, b / 255f));
                AddChild(label);
                Speech.Own(label).Text = text;
                list.Add((label, d, back));
            }
        }
        foreach (var (node, d, back) in list) Place(foot, node, d, back);
    }

    public override void _Process(double delta)
    {
        _relight -= delta;
        if (_relight > 0) return;
        _relight = RelightSeconds;
        Reposition();
    }

    private void Reposition()
    {
        foreach (var (foot, list) in _posts)
            foreach (var (node, d, back) in list)
                Place(foot, node, d, back);
    }

    private void Place(BlockPos foot, Label3D label, int direction, bool back)
    {
        // Das Brett gibt es nur, solange der Pfosten da ist; die geraden sitzen am oberen Teil
        var at = direction % 2 == 0 ? foot.Offset(0, 1, 0) : foot;
        ushort block = _client.World.IsLoaded(at.X, at.Y, at.Z) ? _client.World.GetBlock(at) : (ushort)0;
        label.Visible = direction % 2 == 0 ? WritingIds.IsTop(block) : WritingIds.IsFoot(block);
        if (!label.Visible) return;
        var (y0, y1) = Models.SignpostBoard(direction);
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(Models.SignpostTurn(direction)));
        float along = (Models.SignpostFrom + Models.SignpostTo) / 2;
        var offset = turn * new Vector3(along / 16, 0, (back ? -0.62f : 0.62f) / 16);
        label.Transform = new Transform3D(back ? turn * new Basis(Vector3.Up, MathF.PI) : turn,
            _renderer.ToLocal(foot) + new Vector3(0.5f, (y0 + y1) / 2 / 16, 0.5f) + offset);
        var (sky, lamp) = LightSpots.Of(_client.World).At(at.X, at.Y, at.Z);
        static float Curve(float v) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(v, 0, 1), 1.35f);
        float light = MathF.Max(Curve(sky / 15f * _daylight()), Curve(lamp / 15f) * 0.95f);
        var ink = label.GetMeta("ink").AsColor();
        label.Modulate = new Color(ink.R * light, ink.G * light, ink.B * light);
        label.OutlineModulate = new Color(0.72f * light, 0.58f * light, 0.38f * light, 0.6f);
    }
}
