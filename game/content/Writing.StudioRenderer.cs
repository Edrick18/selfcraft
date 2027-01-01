using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game.World;

/// <summary>
/// Was an Kamera, Dunkelkammertisch und Pressen beweglich ist oder vom Inhalt abhängt, dazu die Bilder in Rahmen und an der Wand samt dem Text der Flugblätter
/// und Anschläge. Bilder holt das Spiel erst, wenn man ihnen nahe kommt.
/// </summary>
public partial class StudioRenderer : Node3D
{
    private const float WorksSeen = 48, WallSeen = 72, TextSeen = 24, LampSeen = 20;
    private const double WallEvery = 0.3;

    private sealed class Station
    {
        public required Node3D Root;
        public readonly List<(MeshInstance3D Node, StudioPiece Piece)> Parts = [];
        public readonly List<Sheet> Sheets = [];
        public (ushort Id, StudioLook Look, int Sky, int Block) Built;
        public float Shown; // wie weit der Gang gezeichnet wird, 0 bis 1
        public double Turns;
        public int Strokes;
    }

    /// <summary>Ein Blatt: die leere Unterlage und darauf das Bild, das auch erst erscheinen kann.</summary>
    private sealed class Sheet
    {
        public required MeshInstance3D Base, Picture;
        public required StandardMaterial3D BaseLook, PictureLook;
        public Color Ground; // Farbe des leeren Blatts (linear)
        public PaperLight Lit = new(-Vector3.One, 0);
    }

    private sealed class Hung
    {
        public required Node3D Root;
        public Sheet? Sheet;
        public Label3D? Title, Text;
        public (ushort Id, ItemStack Item) Built;
        public bool Written;
        public int Sky, Block;
        public Vector3 At;
        public PaperLight Lit = new(-Vector3.One, 0);
    }

    private static readonly QuadMesh Quad = new() { Size = Vector2.One };

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly PictureTextures _pictures;
    private readonly HashSet<BlockPos> _spots = [];
    private readonly Dictionary<BlockPos, Station> _stations = [];
    private readonly Dictionary<BlockPos, Hung> _walls = [];
    private double _wallWait;

    public StudioRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors, PictureTextures pictures) =>
        (_client, _renderer, _rotors, _pictures) = (client, renderer, rotors, pictures);

    /// <summary>Ein Gerät ist zu hören: Ort, Klang, Lautstärke, Tonhöhe.</summary>
    public event Action<Vec3d, Sound, float, float>? Beat;

    /// <summary>Für den Probelauf: Zeigt dieses Wandstück sein Bild (oder seinen Text)?</summary>
    public bool ShowsAt(BlockPos main) => _walls.TryGetValue(main, out var w) && (w.Written || w.Sheet is { PictureLook.AlbedoTexture: not null });

    /// <summary>Für den Probelauf: wie weit der gezeichnete Gang ist, oder null.</summary>
    public float? ShownAt(BlockPos main) => _stations.TryGetValue(main, out var s) ? s.Shown : null;

    public double? TurnsAt(BlockPos main) => _stations.TryGetValue(main, out var s) ? s.Turns : null;

    public override void _Ready()
    {
        _renderer.OriginShifted += Reposition;
        foreach (var pos in _client.Displays.Keys) Refresh(pos);
    }

    public override void _ExitTree()
    {
        _renderer.OriginShifted -= Reposition;
        BlockMaterials.SetRedLamp(Vector3.Zero, 0);
    }

    /// <summary>Was hier zu sehen ist, hat sich geändert.</summary>
    public void Refresh(BlockPos pos)
    {
        // Ob hier ein Gerät steht, zeigt der Inhalt: Der Block kann noch unterwegs sein
        var shown = _client.Displays.GetValueOrDefault(pos);
        bool ours = shown is { Length: StudioWorks.Slots + 1 } && shown[^1].Id == StudioIds.First || shown is { Length: 1 } && StudioIds.ShapeFor(shown[0].Id) >= 0;
        if (ours) _spots.Add(pos);
        else _spots.Remove(pos);
        _wallWait = 0;
    }

    private void Reposition()
    {
        foreach (var (pos, s) in _stations) s.Root.Position = Foot(pos);
        foreach (var (pos, w) in _walls) w.Root.Position = Foot(pos);
    }

    private Vector3 Foot(BlockPos pos) => _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);

    private static Basis Turned(ushort id) => new(Vector3.Up, -StudioIds.Facing(id) * Mathf.Pi / 2);

    public override void _Process(double delta)
    {
        RedLamp();
        if (_spots.Count == 0 && _stations.Count == 0 && _walls.Count == 0) return;
        _wallWait -= delta;
        bool walls = _wallWait <= 0;
        if (walls) _wallWait = WallEvery;
        foreach (var pos in _stations.Keys.Where(p => !Near(p, WorksSeen) || !StudioIds.IsWorks(Block(p)) || !_spots.Contains(p)).ToList())
        {
            _stations[pos].Root.QueueFree();
            _stations.Remove(pos);
        }
        if (walls)
            foreach (var pos in _walls.Keys.Where(p => !Near(p, WallSeen) || !StudioIds.IsWallMain(Block(p)) || !_spots.Contains(p)).ToList())
            {
                _walls[pos].Root.QueueFree();
                _walls.Remove(pos);
            }
        foreach (var pos in _spots)
        {
            ushort id = Block(pos);
            if (StudioIds.IsWorks(id))
            {
                if (StudioIds.IsMain(id) && Near(pos, WorksSeen)) Step(pos, id, (float)delta);
            }
            else if (walls && StudioIds.IsWallMain(id) && Near(pos, WallSeen)) Hang(pos, id);
        }
        foreach (var w in _walls.Values) Relight(w); // die Fackel in der Hand wandert mit
    }

    /// <summary>Die Lampe des nächsten Dunkelkammertischs brennt; sie steht etwas höher als gezeichnet, damit sie auch in die Schalen scheint.</summary>
    private void RedLamp()
    {
        if (GetViewport().GetCamera3D() is not { } eye) return;
        var (best, at, range) = (LampSeen * LampSeen, Vector3.Zero, 0f);
        foreach (var (pos, s) in _stations)
            if (StudioIds.IsWorks(s.Built.Id, StudioPart.DarkTable) && (s.Root.GlobalPosition - eye.GlobalPosition).LengthSquared() is var far && far < best)
            {
                float day = Mathf.Max(s.Built.Sky / 15f * BlockMaterials.Daylight, s.Built.Block / 15f); // im Hellen sieht man sie nicht
                (best, at, range) = (far, s.Root.GlobalTransform * new Vector3(0.7f, 1.35f, 0), 4.2f * Mathf.Clamp(1.3f - day * 2, 0, 1));
            }
        BlockMaterials.SetRedLamp(at, range);
    }

    private ushort Block(BlockPos p) => _client.World.IsLoaded(p.X, p.Y, p.Z) ? _client.World.GetBlock(p) : (ushort)0;

    private bool Near(BlockPos pos, float far) => GetViewport().GetCamera3D() is not { } eye || (Foot(pos) - eye.GlobalPosition).LengthSquared() < far * far;

    // ---------------- Geräte ----------------

    private void Step(BlockPos pos, ushort id, float delta)
    {
        var part = StudioIds.Of(id).Kind.Part;
        if (!_stations.TryGetValue(pos, out var s))
        {
            _stations[pos] = s = new Station { Root = new Node3D { Position = Foot(pos) } };
            AddChild(s.Root);
        }
        var shown = _client.Displays.GetValueOrDefault(pos);
        var view = StudioWorks.View(shown);
        var (sky, block) = Light(pos, StudioIds.Of(id).Kind.High);
        var now = (id, StudioLook.Of(view), sky, block);
        if (now != s.Built) Build(s, part, now);

        string missing = "";
        var job = shown is { Length: > StudioWorks.Slots } ? StudioWorks.Next(part, shown, view.InkLeft, view.InkHue, out missing) : null;
        float want = view.Percent / 100f, was = s.Shown;
        if (job is not null && view.Runs)
        {
            float pace = part == StudioPart.RapidPress ? (float)StudioWorks.RapidPace : 1;
            s.Shown += delta * pace / (float)job.Seconds;
            if (want < s.Shown - 0.5f) s.Shown = want; // der nächste Bogen
            else s.Shown = Mathf.Clamp(s.Shown, want - 0.12f, Mathf.Min(1, want + 0.12f));
        }
        else s.Shown = want < was - 0.5f ? want : Mathf.MoveToward(was, want, delta);
        bool Passed(float mark) => was < mark && s.Shown >= mark;
        var at = pos.Center + new Vec3d(0, 0.5, 0);
        if (part == StudioPart.RapidPress)
        {
            s.Turns += (_rotors.SpeedAt(pos) ?? 0) / Mathf.Tau * delta;
            if (view.Runs && (int)(s.Turns * 0.5) is var strokes && strokes != s.Strokes)
            {
                s.Strokes = strokes;
                Beat?.Invoke(at, Sound.PressTurn, 0.5f, 1.5f);
            }
        }
        else if (view.Runs && part == StudioPart.ScrewPress)
        {
            if (Passed(0.04f)) Beat?.Invoke(at, Sound.InkRoll, 0.8f, 1);
            if (Passed(0.42f)) Beat?.Invoke(at, Sound.PressTurn, 0.9f, 1);
        }
        else if (view.Runs && (Passed(0.08f) || Passed(0.5f))) Beat?.Invoke(at, Sound.TrayRinse, 0.5f, 1.1f);

        foreach (var (node, piece) in s.Parts)
        {
            var (way, axis, angle) = Models.StudioPose(piece.Move, s.Shown, s.Turns);
            var spin = axis switch { 0 => Vector3.Right, 1 => Vector3.Up, _ => Vector3.Back };
            node.Transform = new Transform3D(angle == 0 ? Basis.Identity : new Basis(spin, Mathf.DegToRad(angle)), new Vector3(piece.X + way.X - 8, piece.Y + way.Y, piece.Z + way.Z - 8) / 16);
        }
        int n = 0;
        foreach (var sheet in Models.StudioSheets(part, view with { Percent = (int)(s.Shown * 100) }))
        {
            if (n == s.Sheets.Count) s.Sheets.Add(NewSheet(s.Root, WorksSeen));
            var on = s.Sheets[n++];
            var basis = sheet.Lies ? new Basis(Vector3.Up, Mathf.DegToRad(sheet.Turn)) * new Basis(Vector3.Right, -Mathf.Pi / 2) : Basis.Identity;
            Show(on, sheet.Item, new Vector3(sheet.X - 8, sheet.Y, sheet.Z - 8) / 16, basis, sheet.Wide / 16, sheet.High / 16, sheet.Show);
            Light(on, sky, block);
        }
        for (; n < s.Sheets.Count; n++) s.Sheets[n].Base.Visible = s.Sheets[n].Picture.Visible = false;
    }

    private static void Build(Station s, StudioPart part, (ushort Id, StudioLook Look, int Sky, int Block) now)
    {
        s.Built = now;
        foreach (var (node, _) in s.Parts) node.QueueFree();
        s.Parts.Clear();
        s.Root.Basis = Turned(now.Id);
        foreach (var piece in Models.StudioPieces(part, now.Look))
        {
            var data = new MeshData();
            Models.Emit(data, piece.Boxes, 0, 0, 0, now.Sky / 15f, now.Block / 15f);
            var mesh = new ArrayMesh();
            BlockMaterials.AddSurfaces(mesh, data);
            var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = WorksSeen };
            s.Root.AddChild(node);
            s.Parts.Add((node, piece));
        }
    }

    private (int Sky, int Block) Light(BlockPos pos, int high)
    {
        var light = LightSpots.Of(_client.World);
        var (sky, block) = light.At(pos.X, pos.Y, pos.Z);
        return high > 1 && light.At(pos.X, pos.Y + 1, pos.Z) is var up ? (Math.Max(sky, up.Sky), Math.Max(block, up.Block)) : (sky, block);
    }

    // ---------------- Blätter ----------------

    private static Sheet NewSheet(Node3D on, float seen)
    {
        static StandardMaterial3D Look() => new()
        {
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, TextureRepeat = false, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled, DisableAmbientLight = true,
            EmissionEnabled = true, EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply, // der Schatten der Blöcke; die Sonne kommt von Godots Licht dazu
        };
        MeshInstance3D Node(StandardMaterial3D look)
        {
            var node = new MeshInstance3D { Mesh = Quad, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = seen };
            on.AddChild(node);
            return node;
        }
        var (below, above) = (Look(), Look());
        above.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        above.RenderPriority = 1;
        return new Sheet { Base = Node(below), Picture = Node(above), BaseLook = below, PictureLook = above };
    }

    /// <summary>Ein Blatt an seinen Platz legen; <paramref name="shown"/> 0 ist leeres Papier, 1 das ganze Bild.</summary>
    private void Show(Sheet sheet, ItemStack item, Vector3 at, Basis turn, float wide, float high, float shown)
    {
        bool glass = item.Id == StudioIds.Negative, text = StudioIds.HasText(item.Id);
        sheet.Base.Visible = true;
        sheet.Base.Transform = new Transform3D(turn * Basis.FromScale(new Vector3(wide, high, 1)), at);
        sheet.BaseLook.AlbedoTexture = sheet.BaseLook.EmissionTexture = text ? PictureTextures.Face(item.Id == StudioIds.TextPoster ? StudioArt.Notice : StudioArt.Text) : Blank;
        var ground = text ? Colors.White : glass ? new Color(0.5f, 0.53f, 0.54f) : new Color(0.93f, 0.9f, 0.82f);
        if (sheet.Ground != ground.SrgbToLinear()) (sheet.Ground, sheet.Lit) = (ground.SrgbToLinear(), new(-Vector3.One, 0));
        var picture = _pictures.Of(item);
        sheet.Picture.Visible = picture is not null && shown > 0.01f;
        sheet.PictureLook.AlbedoTexture = sheet.PictureLook.EmissionTexture = picture;
        if (picture is null) return;
        // Auf Papier bleibt rundum ein schmaler Rand, auf Glas nicht
        float rim = glass ? 0 : Mathf.Min(wide, high) * 0.045f;
        sheet.Picture.Transform = new Transform3D(turn * Basis.FromScale(new Vector3(wide - 2 * rim, high - 2 * rim, 1)), at + turn.Z * 0.0025f);
        sheet.PictureLook.AlbedoColor = sheet.PictureLook.AlbedoColor with { A = Mathf.Clamp(shown, 0, 1) };
    }

    /// <summary>Leeres Papier braucht auch ein Bild: Ohne fiele das Licht im Schatten weg.</summary>
    private static readonly ImageTexture Blank = ImageTexture.CreateFromImage(White());

    private static Image White()
    {
        var image = Image.CreateEmpty(4, 4, false, Image.Format.Rgb8);
        image.Fill(Colors.White);
        return image;
    }

    private static Color Shaded(Color linear, Vector3 light) => new Color(linear.R * light.X, linear.G * light.Y, linear.B * light.Z).Clamp().LinearToSrgb();

    /// <summary>So hell wie die Blöcke daneben.</summary>
    private static void Light(Sheet sheet, int sky, int block)
    {
        var place = sheet.Base.GlobalTransform;
        var light = BlockMaterials.LightOnPaper(sky, block, place.Origin, place.Basis.Z.Normalized());
        if (light.IsClose(sheet.Lit)) return;
        sheet.Lit = light;
        var sun = Vector3.One * light.Sun;
        sheet.BaseLook.AlbedoColor = Shaded(sheet.Ground, sun);
        sheet.BaseLook.Emission = Shaded(sheet.Ground, light.Shade);
        sheet.PictureLook.AlbedoColor = Shaded(Colors.White, sun) with { A = sheet.PictureLook.AlbedoColor.A };
        sheet.PictureLook.Emission = Shaded(Colors.White, light.Shade);
    }

    // ---------------- An der Wand ----------------

    private void Hang(BlockPos pos, ushort id)
    {
        if (!_walls.TryGetValue(pos, out var w))
        {
            _walls[pos] = w = new Hung { Root = new Node3D { Position = Foot(pos) } };
            AddChild(w.Root);
        }
        var item = _client.Displays.GetValueOrDefault(pos) is { Length: > 0 } shown ? shown[0] : ItemStack.Empty;
        if (w.Built != (id, item))
        {
            w.Built = (id, item);
            w.Root.Basis = Turned(id);
            w.Title?.QueueFree();
            w.Text?.QueueFree();
            (w.Title, w.Text, w.Written) = (null, null, false);
        }
        var shape = StudioIds.ShapeOf(id);
        var (x, z) = StudioIds.Right(StudioIds.Facing(id));
        var middle = pos.Offset(x * (shape.Wide / 2), shape.High / 2, z * (shape.Wide / 2));
        var (sky, block) = LightSpots.Of(_client.World).At(middle.X, middle.Y, middle.Z);
        (w.Sky, w.Block) = (sky, block);
        var (cx, cy, wide, high, away) = Models.WallWindow(id, item.Id);
        var at = w.At = new Vector3(cx - 8, cy, away - 8) / 16;
        if (StudioIds.HasText(item.Id))
        {
            if (Near(pos, TextSeen + 4)) Write(w, item, at, wide / 16, high / 16);
            if (w.Sheet is { } blank) blank.Base.Visible = blank.Picture.Visible = false;
            return;
        }
        Show(w.Sheet ??= NewSheet(w.Root, WallSeen), item, at, Basis.Identity, wide / 16, high / 16, 1);
        if (_pictures.Of(item) is null && !_pictures.Book.IsGone(item.Extra)) _wallWait = 0.1; // gleich noch einmal, sobald es da ist
    }

    /// <summary>Titel und Text, so groß, dass sie aufs Blatt passen.</summary>
    private void Write(Hung w, ItemStack item, Vector3 at, float wide, float high)
    {
        if (w.Written || _pictures.Book.Text(item.Extra) is not { } text) return;
        w.Written = true;
        w.Lit = new(-Vector3.One, 0);
        bool big = item.Id == StudioIds.TextPoster;
        float margin = wide * 0.09f, room = wide - 2 * margin, top = high / 2 - margin;
        Label3D Put(Font font, string words, float line, float y, float tall, int most)
        {
            const int pixels = 40;
            float pixel = line / font.GetHeight(pixels);
            float Lines(float p) => font.GetMultilineStringSize(words, HorizontalAlignment.Left, room / p, pixels, -1, TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive).Y * p;
            for (int k = 0; k < most && Lines(pixel) > tall; k++) pixel *= 0.92f;
            var label = new Label3D
            {
                Font = font, FontSize = pixels, OutlineSize = 0, PixelSize = pixel, Width = room / pixel, AutowrapMode = TextServer.AutowrapMode.Word, Shaded = false, DoubleSided = false,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, AlphaCut = Label3D.AlphaCutMode.Disabled, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top, VisibilityRangeEnd = TextSeen * (big ? 2 : 1), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = at + new Vector3(0, y, 0.003f),
            };
            w.Root.AddChild(label);
            Speech.Own(label).Text = words;
            return label;
        }
        float used = 0;
        if (text.Title.Length > 0)
        {
            float tall = high * (big ? 0.3f : 0.2f), line = high * (big ? 0.15f : 0.1f);
            w.Title = Put(UiFont.Heading, text.Title, line, top, tall, 24);
            used = UiFont.Heading.GetMultilineStringSize(text.Title, HorizontalAlignment.Left, w.Title.Width, w.Title.FontSize, -1, TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound).Y * w.Title.PixelSize + high * 0.03f;
        }
        if (text.Text.Length > 0)
        {
            w.Text = Put(UiFont.Text, text.Text, high * (big ? 0.075f : 0.05f), top - used, 2 * top - used, 40);
            if (!big) // linksbündig beginnt die Schrift am Ort der Zeile, mittig reicht sie nach beiden Seiten
            {
                w.Text.HorizontalAlignment = HorizontalAlignment.Left;
                w.Text.Position -= new Vector3(room / 2, 0, 0);
            }
        }
    }

    private static void Relight(Hung w)
    {
        if (w.Sheet is { Base.Visible: true } sheet) Light(sheet, w.Sky, w.Block);
        if (!w.Written) return;
        var place = w.Root.GlobalTransform;
        var normal = place.Basis.Z.Normalized();
        var light = BlockMaterials.LightOnPaper(w.Sky, w.Block, place * w.At, normal);
        light = light with { Shade = BlockMaterials.FullLight(light, normal) };
        if (light.IsClose(w.Lit)) return;
        w.Lit = light;
        var (r, g, b) = StudioIds.InkColor(w.Built.Item.Hue);
        var ink = Shaded(new Color(r / 255f, g / 255f, b / 255f).SrgbToLinear(), light.Shade);
        if (w.Title is not null) w.Title.Modulate = ink;
        if (w.Text is not null) w.Text.Modulate = ink;
    }
}
