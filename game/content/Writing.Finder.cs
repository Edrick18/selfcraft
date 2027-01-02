using System;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.Pad;
using Selfcraft.Game.Player;

// Der Blick durch den Sucher: Plattenkamera auf dem Stativ und Sofortbildkamera in der Hand.

namespace Selfcraft.Game.Ui
{
    /// <summary>
    /// Der Sucher: ein Rahmen im Format des Bilds, dahinter die Welt. Maus oder rechter Stick schwenkt, Mausrad oder linker Stick holt heran, Linksklick oder
    /// rechter Trigger löst aus, Rechtsklick oder Esc geht zurück. Auf dem Bild ist nichts davon zu sehen.
    /// </summary>
    public partial class FinderScreen : CanvasLayer, IPadCamera
    {
        /// <summary>So viel der Fensterhöhe und -breite nimmt der Rahmen höchstens ein.</summary>
        private const float ShareHigh = 0.8f, ShareWide = 0.92f;

        private Control _root = null!, _mask = null!;
        private ColorRect _glass = null!;
        private Label _text = null!;
        private float _wink; // die Blende: 1 gerade zu, 0 offen
        private bool _trigger;
        private ulong _opened;

        public FinderScreen() => Layer = 9;

        public bool IsOpen => _root.Visible;
        public bool Covered { get; set; }

        /// <summary>Steht die Kamera auf dem Stativ? Dann ist das Bild braun, wie später der Abzug.</summary>
        public bool OnTripod { get; private set; }

        public event Action? CloseRequested, Shot;
        public event Action<Vector2>? Turned, TurnedByPad;
        public event Action<float>? Zoomed;

        public bool PadPointerHidden => IsOpen;

        /// <summary>So viele Rasten des Mausrads holt der ganz ausgelenkte Stick in der Sekunde heran.</summary>
        private const float PadSteps = 10;

        public bool PadCamera(Vector2 move, Vector2 turn, float lift)
        {
            if (!IsOpen || Covered) return false;
            if (turn != Vector2.Zero) TurnedByPad?.Invoke(turn);
            if (Mathf.Abs(move.Y) > 0.2f) Zoomed?.Invoke(move.Y * PadSteps * (float)GetProcessDeltaTime());
            bool pulled = lift > 0.5f;
            if (pulled && !_trigger) Shot?.Invoke();
            _trigger = pulled;
            return true;
        }

        /// <summary>Der Rahmen in Bildpunkten der Oberfläche.</summary>
        public Rect2 Frame
        {
            get
            {
                var all = _root.Size;
                float high = Mathf.Min(all.Y * ShareHigh, all.X * ShareWide * PictureCodec.High / PictureCodec.Wide);
                var size = new Vector2(high * PictureCodec.Wide / PictureCodec.High, high);
                return new Rect2((all - size) / 2, size);
            }
        }

        public override void _Ready()
        {
            _root = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Theme = UiTheme.Window };
            _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(_root);
            _glass = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = new Shader { Code = Sepia } } };
            _root.AddChild(_glass);
            _mask = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            _mask.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _mask.Draw += Draw;
            _root.AddChild(_mask);
            _text = Speech.Own(new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore });
            _text.AddThemeColorOverride("font_color", UiTheme.LightSoft);
            _text.AddThemeFontSizeOverride("font_size", 15);
            _root.AddChild(_text);
        }

        /// <summary>Dieselben Brauntöne wie <see cref="PictureCodec.Sepia"/>.</summary>
        private const string Sepia = """
            shader_type canvas_item;
            uniform sampler2D screen : hint_screen_texture, filter_nearest;
            void fragment() {
                vec3 c = texture(screen, SCREEN_UV).rgb;
                float b = smoothstep(0.0, 1.0, dot(c, vec3(0.3, 0.59, 0.11))) * 0.5 + dot(c, vec3(0.3, 0.59, 0.11)) * 0.5;
                COLOR = vec4(mix(vec3(0.13, 0.09, 0.07), vec3(0.95, 0.9, 0.79), b), 1.0);
            }
            """;

        public void Open(bool tripod)
        {
            (OnTripod, _wink, _trigger, _opened, _openedIn) = (tripod, 0, true, Time.GetTicksMsec(), Engine.GetProcessFrames());
            _glass.Visible = tripod;
            _root.Visible = true;
        }

        private ulong _openedIn;

        /// <summary>In diesem Bild aufgegangen: Der Knopf oder die Taste, die ihn öffnete, kommt gleich noch einmal hier vorbei.</summary>
        public bool JustOpened => Engine.GetProcessFrames() == _openedIn;

        public void Close() => _root.Visible = false;

        /// <summary>Die Blende fällt.</summary>
        public void Wink() => _wink = 1;

        /// <summary>Was unter dem Rahmen steht: wie viele Bilder noch gehen und die Tasten.</summary>
        public void Say(string line)
        {
            string keys = PadDriver.Active ? KeyTexts.Fill(Lang.Say("~padrightstick~ schwenkt, ~padleftstick~ holt heran, ~padrt~ löst aus, ~padb~ geht zurück."))
                : Lang.Say("Maus schwenkt, Mausrad holt heran, Linksklick löst aus, Rechtsklick geht zurück.");
            string text = line + "\n" + keys;
            if (_text.Text != text) _text.Text = text;
        }

        public string TextForTest => _text.Text;

        /// <summary>Die Maus gehört dem Sucher.</summary>
        public bool TakesMouse(InputEvent e)
        {
            if (!IsOpen || Covered) return false;
            switch (e)
            {
                case InputEventMouseMotion motion:
                    if (MouseCapture.Captured) Turned?.Invoke(motion.Relative);
                    return true;
                case InputEventMouseButton { Pressed: true } button:
                    if (Time.GetTicksMsec() - _opened < 120) return true; // noch der Klick, der ihn geöffnet hat
                    if (!MouseCapture.Captured && button.ButtonIndex == MouseButton.Left) MouseCapture.Capture();
                    else if (button.ButtonIndex == MouseButton.Left) Shot?.Invoke();
                    else if (button.ButtonIndex == MouseButton.Right) CloseRequested?.Invoke();
                    else if (button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) Zoomed?.Invoke(button.ButtonIndex == MouseButton.WheelUp ? 1 : -1);
                    return true;
                default: return e is InputEventMouseButton;
            }
        }

        public override void _Process(double delta)
        {
            if (!IsOpen) return;
            _wink = Mathf.MoveToward(_wink, 0, (float)delta * 5);
            var frame = Frame;
            (_glass.Position, _glass.Size) = (frame.Position, frame.Size);
            (_text.Position, _text.Size) = (new Vector2(0, frame.End.Y + 4), new Vector2(_root.Size.X, _root.Size.Y - frame.End.Y - 6));
            _mask.QueueRedraw();
        }

        private void Draw()
        {
            var (all, f) = (_root.Size, Frame);
            var dark = new Color(0.03f, 0.025f, 0.02f, OnTripod ? 0.94f : 0.88f);
            void Fill(float x0, float y0, float x1, float y1, Color c) => _mask.DrawRect(new Rect2(x0, y0, x1 - x0, y1 - y0), c);
            Fill(0, 0, all.X, f.Position.Y, dark);
            Fill(0, f.End.Y, all.X, all.Y, dark);
            Fill(0, f.Position.Y, f.Position.X, f.End.Y, dark);
            Fill(f.End.X, f.Position.Y, all.X, f.End.Y, dark);
            var line = new Color(UiTheme.Light, OnTripod ? 0.28f : 0.5f);
            if (OnTripod) // Gitter der Mattscheibe
                for (int k = 1; k < 3; k++)
                {
                    _mask.DrawLine(f.Position + new Vector2(f.Size.X * k / 3, 0), f.Position + new Vector2(f.Size.X * k / 3, f.Size.Y), line, 1);
                    _mask.DrawLine(f.Position + new Vector2(0, f.Size.Y * k / 3), f.Position + new Vector2(f.Size.X, f.Size.Y * k / 3), line, 1);
                }
            else // Leuchtrahmen: vier Ecken und die Mitte
            {
                float leg = f.Size.Y * 0.09f, rim = f.Size.Y * 0.05f;
                foreach (var (sx, sy) in ((int, int)[])[(1, 1), (-1, 1), (1, -1), (-1, -1)])
                {
                    var corner = new Vector2(sx > 0 ? f.Position.X + rim : f.End.X - rim, sy > 0 ? f.Position.Y + rim : f.End.Y - rim);
                    _mask.DrawLine(corner, corner + new Vector2(sx * leg, 0), line, 2);
                    _mask.DrawLine(corner, corner + new Vector2(0, sy * leg), line, 2);
                }
                _mask.DrawArc(f.GetCenter(), 7, 0, Mathf.Tau, 24, line, 1.5f, true);
            }
            _mask.DrawRect(f, new Color(UiTheme.LightSoft, 0.55f), false, 2);
            if (_wink <= 0) return;
            float shut = f.Size.Y / 2 * Mathf.Min(1, _wink * 1.6f);
            Fill(f.Position.X, f.Position.Y, f.End.X, f.Position.Y + shut, Colors.Black);
            Fill(f.Position.X, f.End.Y - shut, f.End.X, f.End.Y, Colors.Black);
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>So weit lässt sich die Kamera auf dem Stativ schwenken und neigen (Bogenmaß).</summary>
        private const double TripodTurn = Math.PI / 4, TripodNod = Math.PI / 6;

        private const float TripodFov = 50, HandFov = 55, NearestFov = 20, WidestFov = 70;

        private Vec3d? _finderLens;
        private double _finderYaw, _finderAside, _finderNod;
        private CameraView _viewBeforeFinder;

        /// <summary>Ebene der Namen über Spielern und Händlern: Ein Foto zeigt sie nicht.</summary>
        public const uint NameTags = 1u << 18;

        /// <summary>Sieht gerade durch einen Sucher.</summary>
        public bool InFinder { get; private set; }

        /// <summary>Blickwinkel des Rahmens im Sucher, von oben nach unten (Grad).</summary>
        public float FinderFov { get; private set; }

        /// <summary>So viel der Fensterhöhe nimmt der Rahmen ein.</summary>
        public float FinderShare { get; set; } = 1;

        /// <param name="tripod">Die Kamera auf dem Stativ und ihre Richtung, oder null: die in der Hand.</param>
        public void StartFinder((BlockPos Pos, int Facing)? tripod)
        {
            if (InFinder || InPhoto) return;
            _viewBeforeFinder = View;
            _finderLens = null;
            FinderFov = HandFov;
            View = CameraView.First;
            if (tripod is var (pos, facing))
            {
                var turn = new Basis(Vector3.Up, -facing * Mathf.Pi / 2);
                var lens = turn * (new Vector3(Models.PlateLensX - 8, Models.PlateLensY, Models.PlateLensZ - 2.2f - 8) / 16); // gerade vor dem Glas
                _finderLens = new Vec3d(pos.X + 0.5 + lens.X, pos.Y + lens.Y, pos.Z + 0.5 + lens.Z);
                (_finderYaw, _finderAside, _finderNod, FinderFov) = (-facing * Math.PI / 2, 0, 0, TripodFov);
                View = CameraView.Photo; // der eigene Körper steht daneben und darf ins Bild
            }
            InFinder = true;
            _camera.CullMask &= ~NameTags;
        }

        public void EndFinder()
        {
            if (!InFinder) return;
            (InFinder, View) = (false, _viewBeforeFinder);
            _camera.CullMask |= NameTags;
            _camera.Fov = BaseFov;
        }

        public void TurnFinder(Vector2 by, bool pad = false)
        {
            double fine = FinderFov / BaseFov, x = by.X * (pad ? PadTurn : GameSettings.MouseSensitivity) * fine, y = by.Y * (pad ? PadNod : GameSettings.MouseSensitivity) * fine;
            if (!pad && GameSettings.Options.On(Core.Client.ComfortOptions.InvertMouse)) y = -y;
            if (_finderLens is null)
            {
                _body.Yaw -= x;
                _body.Pitch = Math.Clamp(_body.Pitch - y, -PitchMost, PitchMost);
            }
            else (_finderAside, _finderNod) = (Math.Clamp(_finderAside - x, -TripodTurn, TripodTurn), Math.Clamp(_finderNod - y, -TripodNod, TripodNod));
        }

        /// <summary>Näher heran (positiv) oder weiter; feiner, je näher man ist.</summary>
        public void ZoomFinder(float steps) => FinderFov = Math.Clamp(FinderFov * MathF.Pow(0.93f, steps), NearestFov, WidestFov);

        /// <summary>Blickwinkel der Kamera, damit der Rahmen genau <see cref="FinderFov"/> zeigt.</summary>
        private float FinderCameraFov => Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(FinderFov) / 2) / Mathf.Max(0.3f, FinderShare)));

        /// <summary>Auf dem Stativ steht das Auge vor dem Objektiv.</summary>
        private bool PlaceFinderCamera()
        {
            if (!InFinder || _finderLens is not { } lens) return false;
            _camera.Position = _renderer.ToLocal(lens);
            _camera.Rotation = new Vector3((float)_finderNod, (float)(_finderYaw + _finderAside), 0);
            return true;
        }

        /// <summary>Zuletzt im Bild: keine Hände vor dem Sucher, und der Blickwinkel des Rahmens.</summary>
        private void StepFinder()
        {
            if (!InFinder) return;
            _hands.Visible = _selection.Visible = false;
            _camera.Fov = FinderCameraFov;
        }

        /// <summary>
        /// Was im Rahmen zu sehen ist, als Bild von 192 × 128 Punkten (RGB): Dieselbe Welt wird ein zweites Mal gemalt, mit viermal so vielen Punkten und
        /// ohne jede Anzeige. Null, wenn die Kamera inzwischen weg ist.
        /// </summary>
        public async Task<byte[]?> TakePicture()
        {
            const int fine = 4;
            var view = GetViewport();
            var small = new SubViewport
            {
                Size = new Vector2I(PictureCodec.Wide, PictureCodec.High) * fine, World3D = view.FindWorld3D(), RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                Msaa3D = Viewport.Msaa.Msaa2X, HandleInputLocally = false,
            };
            AddChild(small);
            try
            {
                var eye = new Camera3D { Fov = FinderFov, Near = _camera.Near, Far = _camera.Far, KeepAspect = Camera3D.KeepAspectEnum.Height, Environment = _camera.Environment, CullMask = _camera.CullMask };
                small.AddChild(eye);
                eye.GlobalTransform = _camera.GlobalTransform;
                eye.Current = true;
                for (int k = 0; k < 3; k++) await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
                if (!IsInstanceValid(small)) return null;
                var image = small.GetTexture().GetImage();
                image.Resize(PictureCodec.Wide, PictureCodec.High, Image.Interpolation.Trilinear);
                image.Convert(Image.Format.Rgb8);
                return image.GetData()[..(PictureCodec.Wide * PictureCodec.High * 3)];
            }
            finally
            {
                if (IsInstanceValid(small)) small.QueueFree();
            }
        }
    }
}
