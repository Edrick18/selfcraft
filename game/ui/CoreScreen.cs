using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Painting;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Der Bohrkern groß: ein senkrechter Streifen aus den echten Kacheln, oben die Oberkante des Lochs, links die Tiefe in Blöcken, rechts die
/// Namen. Erze haben ihre Farbe, wo nichts war, klafft eine Lücke. Liegt der Kern noch in der Kiste, nimmt man ihn hier mit.
/// </summary>
public partial class CoreScreen : CanvasLayer
{
    private Control _root = null!;
    private Label _line = null!;
    private ScrollContainer _scroll = null!;
    private Strip _strip = null!;
    private Button _take = null!;

    public CoreScreen() => Layer = 6;

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste (getippt wird in der Suche).</summary>
    public bool Covered { get; set; }

    /// <summary>Der Bohrer, in dessen Kiste der gezeigte Kern liegt; null: ein Bohrkern in der Hand.</summary>
    public BlockPos? Foot { get; private set; }

    /// <summary>Der gezeigte Kern (auch für den Probelauf).</summary>
    public DrillCore? Core => IsOpen ? _strip.Core : null;

    public event Action<BlockPos>? TakeRequested;

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var dim = new ColorRect { Color = new Color(0.03f, 0.02f, 0.01f, 0.45f), MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(dim);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);

        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(frame);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        frame.AddChild(box);

        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        box.AddChild(plate);
        var head = new VBoxContainer();
        head.AddThemeConstantOverride("separation", 0);
        plate.AddChild(head);
        var title = new Label { Text = "Bohrkern", HorizontalAlignment = HorizontalAlignment.Center };
        UiTheme.Burn(title, 23);
        head.AddChild(title);
        _line = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _line.AddThemeFontSizeOverride("font_size", 15);
        _line.AddThemeColorOverride("font_color", UiTheme.Burnt);
        _line.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
        head.AddChild(_line);

        var pit = new PanelContainer();
        pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(10));
        box.AddChild(pit);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        pit.AddChild(_scroll);
        _strip = new Strip();
        _scroll.AddChild(_strip);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        box.AddChild(row);
        _take = new Button { Text = "Mitnehmen", CustomMinimumSize = new Vector2(0, 36), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _take.Pressed += Take;
        row.AddChild(_take);
        var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(0, 36), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        close.Pressed += RequestClose;
        row.AddChild(close);
    }

    public void Open(DrillCore core, BlockPos? foot)
    {
        Foot = foot;
        _line.Text = DrillCore.LabelText(core.Label());
        _take.Visible = foot is not null;
        _root.Visible = true;
        // ein Kern mit vielen dünnen Schichten kann höher sein als der Bildschirm, dann rollt er
        float room = _root.GetViewportRect().Size.Y - 214;
        _strip.Show(core, room);
        _scroll.CustomMinimumSize = new Vector2(_strip.CustomMinimumSize.X + (_strip.CustomMinimumSize.Y > room ? 20 : 0), MathF.Min(_strip.CustomMinimumSize.Y, room));
        _scroll.ScrollVertical = 0;
    }

    /// <summary>Den Kern aus der Kiste nehmen (auch für den Probelauf).</summary>
    public void Take()
    {
        if (Foot is { } foot) TakeRequested?.Invoke(foot);
        RequestClose();
    }

    public void RequestClose()
    {
        Close();
        MouseCapture.Capture();
    }

    public void Close()
    {
        _root.Visible = false;
        Foot = null;
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (!IsOpen || Covered) return;
        if (e is InputEventKey { Pressed: true, Echo: false } key && key.PhysicalKeycode is Key.E or Key.Escape)
        {
            RequestClose();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Tiefe, Streifen und Namen.</summary>
    private partial class Strip : Control
    {
        private const float Left = 40, Wide = 104, Gap = 34, Names = 236, LabelHigh = 19, Edge = 6;

        /// <summary>So groß liegt eine Kachel auf dem Streifen: je Bildpunkt der Kachel zwei auf dem Schirm.</summary>
        private const float TileSize = 64;

        private readonly List<(float At, float Label, int From, int Count, ushort Block)> _runs = [];
        private float _row = 20;

        public DrillCore Core { get; private set; } = DrillCore.Empty;

        public Strip()
        {
            TextureFilter = TextureFilterEnum.Nearest;
            TextureRepeat = TextureRepeatEnum.Enabled;
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public void Show(DrillCore core, float room)
        {
            Core = core;
            int n = core.Layers.Length;
            var runs = core.Runs().ToList();
            _row = MathF.Floor(System.Math.Clamp((room - 2 * Edge) / System.Math.Max(n, 1), 9, 22));
            // je Schicht muss ihr Name Platz haben
            if (runs.Count * LabelHigh > n * _row) _row = MathF.Ceiling(runs.Count * LabelHigh / n);
            float high = System.Math.Max(n * _row, 60);
            _runs.Clear();
            foreach (var (from, count, block) in runs) _runs.Add(((from - 1 + count / 2f) * _row, 0, from, count, block));
            // Namen stehen neben ihrer Schicht; wo es eng wird, rücken sie auseinander
            float y = -LabelHigh / 2;
            for (int i = 0; i < _runs.Count; i++) _runs[i] = _runs[i] with { Label = y = MathF.Max(_runs[i].At, y + LabelHigh) };
            y = high + LabelHigh / 2;
            for (int i = _runs.Count - 1; i >= 0; i--) _runs[i] = _runs[i] with { Label = y = MathF.Min(_runs[i].Label, y - LabelHigh) };
            CustomMinimumSize = new Vector2(Left + Wide + Gap + Names, high + 2 * Edge);
            QueueRedraw();
        }

        public override void _Draw()
        {
            var font = UiFont.Text;
            int n = Core.Layers.Length;
            if (n == 0)
            {
                DrawString(font, new Vector2(0, Size.Y / 2 + 6), Lang.Say("Dieser Kern ist zerbröselt."), HorizontalAlignment.Center, Size.X, 16, UiTheme.LightSoft);
                return;
            }
            // Tiefe: jede vierte Schicht mit Zahl, dazwischen ein kurzer Strich
            int step = _row >= 14 ? 4 : 6;
            for (int d = 0; d <= n; d++)
            {
                float y = Edge + d * _row;
                bool full = d % step == 0;
                DrawRect(new Rect2(Left - (full ? 12 : 8), y - 1, full ? 8 : 4, 2), full ? UiTheme.LightSoft : new Color(UiTheme.LightSoft, 0.35f));
                if (full && d > 0) DrawString(font, new Vector2(0, y + 5), $"{d}", HorizontalAlignment.Right, Left - 16, 14, UiTheme.LightSoft);
            }
            for (int i = 0; i < _runs.Count; i++) DrawRun(i, _runs[i].From, _runs[i].Count, _runs[i].Block);
            DrawRings();
            foreach (var run in _runs)
            {
                int kind = OreScan.KindOf(run.Block);
                float y = Edge + run.At, to = Edge + run.Label, x = Left + Wide;
                var ink = kind >= 0 ? OreColor(kind) : Prospecting.IsHollow(run.Block) ? new Color(UiTheme.LightSoft, 0.75f) : UiTheme.Light;
                Chalk(new Vector2(x + 6, y), new Vector2(x + Gap - 6, to), new Color(ink, kind >= 0 ? 1 : 0.3f));
                var face = kind >= 0 ? UiFont.Heading : font;
                string name = Lang.Say(DrillCore.NameOf(run.Block));
                DrawString(face, new Vector2(x + Gap, to + 5), name, HorizontalAlignment.Left, -1, 15, ink);
                string depth = run.Count == 1 ? $"{run.From}" : Lang.Say($"{run.From} bis {run.From + run.Count - 1}");
                DrawString(font, new Vector2(x + Gap, to + 5), depth, HorizontalAlignment.Right, Names - 4, 13, new Color(UiTheme.LightSoft, kind >= 0 ? 1 : 0.6f));
            }
        }

        /// <summary>Kreidestrich von der Schicht zu ihrem Namen, in gemalten Bildpunkten: an beiden Enden waagerecht, dazwischen schräg.</summary>
        private void Chalk(Vector2 from, Vector2 to, Color color)
        {
            const int px = PaintedBox.Pixel;
            int steps = (int)((to.X - from.X) / px), flat = steps / 4, start = 0;
            float Row(int k) => MathF.Round(Mathf.Lerp(from.Y, to.Y, System.Math.Clamp((k - flat) / (float)(steps - 2 * flat), 0, 1)) / px) * px;
            for (int k = 1; k <= steps; k++)
            {
                if (k < steps && Row(k) == Row(start)) continue;
                DrawRect(new Rect2(from.X + start * px, Row(start) - 1, (k - start) * px, px), color);
                start = k;
            }
        }

        /// <summary>Rundung des Kerns, mehrere, damit gleich hohe Schichten nicht gleich aussehen.</summary>
        private static readonly StyleBox[] Rounds = [.. Enumerable.Range(1, 5).Select(k => (StyleBox)new PaintedBox((w, h, _) => Inks.Round(w, h, (uint)k)))];

        private static readonly Dictionary<(bool Ring, int High, int Look), ImageTexture> Strokes = new();

        /// <summary>Kreidering um eine Schicht oder nasse Farbe darin; hell gemalt, die Farbe kommt beim Zeichnen dazu.</summary>
        private static ImageTexture Stroke(bool ring, float high, int look)
        {
            var key = (ring, (int)high, look % 3);
            if (Strokes.TryGetValue(key, out var t)) return t;
            int w = (int)Wide / PaintedBox.Pixel, h = System.Math.Max(1, key.Item2 / PaintedBox.Pixel);
            return Strokes[key] = PaintedBox.Texture(ring ? Carvings.Ring(w, h, Stuff.Chalk, (uint)key.Item3 + 1) : Inks.Wash(w - 6, h, Stuff.Chalk, 9, (uint)key.Item3 + 1));
        }

        private void DrawRun(int i, int from, int count, ushort block)
        {
            float y = Edge + (from - 1) * _row, high = count * _row;
            var at = new Rect2(Left, y, Wide, high);
            if (Prospecting.IsHollow(block))
            {
                // Lücke: Nur der gerissene Rand ist angedeutet, im Wasser steht es blau
                if (block == BlockIds.Water) DrawTexture(Stroke(false, high, i), at.Position + new Vector2(6, 0), new Color("3f6a86", 0.75f));
                for (float dash = y + 3; dash < y + high - 2; dash += 8)
                    foreach (float x in (float[])[Left, Left + Wide - 2]) DrawRect(new Rect2(x, dash, 2, 4), new Color(UiTheme.LightSoft, 0.3f));
                return;
            }
            var tile = BlockMaterials.TileIcon(BlockRegistry.Get(block).TileSide);
            float k = tile.GetWidth() / TileSize;
            DrawTextureRectRegion(tile, at, new Rect2(from * 5 * k, (from - 1) * _row * k, Wide * k, high * k));
            DrawStyleBox(Rounds[i % Rounds.Length], at);
        }

        /// <summary>Die Erze umringt; das kommt nach allen Schichten, sonst läge die nächste auf dem Strich.</summary>
        private void DrawRings()
        {
            for (int i = 0; i < _runs.Count; i++)
                if (OreScan.KindOf(_runs[i].Block) is var kind and >= 0)
                    DrawTexture(Stroke(true, _runs[i].Count * _row, i), new Vector2(Left - 4, Edge + (_runs[i].From - 1) * _row - 4), OreColor(kind));
        }

        /// <summary>Farbe des Erzes; dunkle werden aufgehellt, damit man sie auf dem dunklen Grund liest.</summary>
        private static Color OreColor(int kind)
        {
            var c = new Color((uint)MarkPaint.Pigment(OreScan.Kinds[kind].Rgb) << 8 | 0xFF);
            return c.Luminance < 0.45f ? c.Lerp(UiTheme.Light, 0.45f) : c;
        }
    }
}
