using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game.World;

/// <summary>Zielscheiben mit Pfeilen und Löchern, und die Tafel mit Kreideschrift.</summary>
public partial class GamesRenderer
{
    private sealed class TargetStand : Stand
    {
        private readonly List<(MeshInstance3D Node, TargetMark Mark, Transform3D Calm)> _stuck = [];
        private MeshInstance3D? _holes;
        private float _wobble;

        public override void Show(byte[]? data, bool first)
        {
            var state = TargetState.Unpack(data);
            int same = 0;
            while (same < _stuck.Count && same < state.Stuck.Count && _stuck[same].Mark == state.Stuck[same]) same++;
            for (int i = _stuck.Count - 1; i >= same; i--)
            {
                _stuck[i].Node.QueueFree();
                _stuck.RemoveAt(i);
            }
            for (int i = same; i < state.Stuck.Count; i++)
            {
                var m = state.Stuck[i];
                var node = Node(ItemMeshes.Projectile(m.Item));
                float deep = node.GetAabb().Size.Y > 1.1f ? 0.185f : 0.13f; // ein Speer dringt mit dem halben Blatt ein
                var way = Hunting.Direction(m.Yaw, m.Pitch);
                var dir = (Root.Basis.Inverse() * new Vector3((float)way.X, (float)way.Y, (float)way.Z)).Normalized();
                var at = new Vector3(m.X, (float)TargetState.Middle + m.Y, (float)TargetState.Face - 8) / 16 + dir * deep;
                var rest = new Transform3D(new Basis(new Quaternion(Vector3.Up, dir)), at);
                node.Transform = rest;
                _stuck.Add((node, m, rest));
                if (!first && i == state.Stuck.Count - 1) _wobble = 0.45f;
            }
            Holes(state.Holes);
        }

        private void Holes(List<TargetMark> holes)
        {
            if (holes.Count == 0)
            {
                _holes?.QueueFree();
                _holes = null;
                return;
            }
            var boxes = new List<ModelBox>();
            int dark = GameTiles.Tile(GameTiles.Ebony), torn = GameTiles.Tile(GameIds.IsStraw(Id) ? GameTiles.Straw : GameTiles.EndGrain);
            const float face = (float)TargetState.Face;
            foreach (var h in holes)
            {
                float x = 8 + h.X, y = (float)TargetState.Middle + h.Y;
                for (int k = 0; k < 2; k++)
                {
                    boxes.Add(new(x - 0.26f, y - 0.26f, face - 0.1f, x + 0.26f, y + 0.26f, face + 0.03f + k * 0.001f, torn, RotZ: 20 + k * 45, Ox: x, Oy: y, Oz: 0));
                    boxes.Add(new(x - 0.17f, y - 0.17f, face - 0.1f, x + 0.17f, y + 0.17f, face + 0.05f + k * 0.001f, dark, RotZ: k * 45, Ox: x, Oy: y, Oz: 0));
                }
            }
            _holes ??= Node(new ArrayMesh());
            _holes.Mesh = BoardView.Build(boxes);
            _holes.Position = new Vector3(-0.5f, 0, -0.5f);
        }

        public override void Step(float delta)
        {
            if (_wobble <= 0 || _stuck.Count == 0) return;
            _wobble = Math.Max(0, _wobble - delta);
            var (node, _, rest) = _stuck[^1];
            float swing = MathF.Sin(_wobble * 48) * _wobble * _wobble * 0.5f; // eingeschlagen: der Schaft wippt um die Spitze
            node.Basis = rest.Basis * Basis.FromEuler(new Vector3(swing, 0, swing * 0.4f));
        }

        public override void Relight()
        {
            foreach (var (node, _, _) in _stuck) Lit(node);
            if (_holes is not null) Lit(_holes);
        }
    }

    /// <summary>Kreide: Überschrift, darunter je Spieler Name, letzte Würfe und Summe.</summary>
    private sealed class ScoreStand : Stand
    {
        private const int Pixels = 64, Columns = 3;
        private const float High = 1.55f, Left = 1.6f, Right = 14.4f, Front = Models.ScoreFront + 0.06f;

        private readonly List<Label3D> _words = [];
        private static readonly Color Chalk = new(0.93f, 0.92f, 0.87f);
        private MeshInstance3D? _line;
        private StandardMaterial3D? _stroke;

        private Label3D Word(int i)
        {
            while (_words.Count <= i)
            {
                var l = new Label3D
                {
                    Font = UiFont.Heading, FontSize = Pixels, OutlineSize = 0, Shaded = false, DoubleSided = false, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                    AlphaCut = Label3D.AlphaCutMode.Disabled, VerticalAlignment = VerticalAlignment.Center, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeEnd = 28, VisibilityRangeEndMargin = 3, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self,
                };
                Root.AddChild(Speech.Own(l));
                _words.Add(l);
            }
            _words[i].Visible = true;
            return _words[i];
        }

        private static float Wide(string text) => UiFont.Heading.GetStringSize(text, HorizontalAlignment.Left, -1, Pixels).X;

        /// <summary>Schreibt ein Wort, höchstens so breit wie der Platz (Pixel des Blocks).</summary>
        private void Write(int i, string text, float x, float y, float size, float room, HorizontalAlignment side)
        {
            var l = Word(i);
            l.Text = text;
            l.HorizontalAlignment = side;
            l.PixelSize = MathF.Min(size / 16 / UiFont.Heading.GetHeight(Pixels), room / 16 / MathF.Max(1, Wide(text)));
            l.Position = new Vector3(x - 8, y, Front - 8) / 16;
        }

        public override void Show(byte[]? data, bool first)
        {
            var sheet = ScoreSheet.Unpack(data);
            foreach (var w in _words) w.Visible = false;
            bool bowls = sheet.Lines.Any(l => !l.Shots), shoots = sheet.Lines.Any(l => l.Shots);
            string game = bowls && !shoots || sheet.Lines.Count == 0 ? sheet.Mode == BowlMode.Full ? "In die Vollen" : "Abräumen" : shoots && !bowls ? "Scheibenschießen" : "Kegeln und Schießen";
            Write(0, $"{Core.Language.Lang.Say(game)}, {sheet.PerGame}", 8, 13.7f, 1.9f, 12.4f, HorizontalAlignment.Center);
            int n = 1;
            for (int k = 0; k < sheet.Lines.Count; k++)
            {
                var line = sheet.Lines[k];
                float y = 11.5f - k * High;
                Write(n++, line.Name, Left, y, 1.5f, 4.4f, HorizontalAlignment.Left);
                int shown = Math.Min(5, line.Throws.Count);
                string last = string.Join("  ", line.Throws.TakeLast(shown).Select(ScoreLine.Write));
                if (line.Throws.Count >= sheet.PerGame) last = Core.Language.Lang.Say("fertig");
                Write(n++, last, 6.6f, y, 1.2f, 5.2f, HorizontalAlignment.Left);
                Write(n++, line.Sum.ToString(System.Globalization.CultureInfo.InvariantCulture), Right, y, 1.6f, 2, HorizontalAlignment.Right);
            }
            if (_line is null)
            {
                _stroke = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Chalk };
                _line = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(12.6f, 0.1f) / 16 }, MaterialOverride = _stroke, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 28 };
                _line.Position = new Vector3(0, 12.55f, Front - 8) / 16;
                Root.AddChild(_line);
            }
            Relight();
        }

        public override void Relight()
        {
            float light = On.Bright(Light) * 0.95f;
            var ink = new Color(Chalk.R * light, Chalk.G * light, Chalk.B * light);
            foreach (var w in _words) w.Modulate = ink;
            if (_stroke is not null) _stroke.AlbedoColor = new Color(ink, 0.8f);
        }

        public string Text => string.Join(" | ", _words.Where(w => w.Visible).Select(w => w.Text));
    }

    /// <summary>Für den Probelauf: was auf der Tafel steht.</summary>
    public string? ScoreAt(Selfcraft.Core.Math.BlockPos pos) => _stands.GetValueOrDefault(pos) is ScoreStand s ? s.Text : null;
}
