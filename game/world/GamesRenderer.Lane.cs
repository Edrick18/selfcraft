using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Kegelbahn: Der Wurf kommt als Kraft und Richtung vom Server, gerechnet wird er hier noch einmal genauso (<see cref="PinFall"/>).</summary>
public partial class GamesRenderer
{
    private static ArrayMesh? _pin, _king, _ball;
    private static CylinderMesh? _string;
    private static readonly StandardMaterial3D Cord = new() { AlbedoColor = new Color(0.75f, 0.7f, 0.6f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };

    private static ArrayMesh PinMesh(bool king) => king ? _king ??= BoardView.Build(Models.BowlingPin(true)) : _pin ??= BoardView.Build(Models.BowlingPin(false));
    private static ArrayMesh BallMesh => _ball ??= BoardView.Build(Models.BowlingBall());

    /// <summary>Kegelrechnung und Welt: Dort zeigt Z vom Werfer weg, hier nach vorn. Gespiegelt wird an der Ebene dazwischen.</summary>
    private static Transform3D Laid(PinPose p, float middle)
    {
        var turn = new Basis(new Quaternion(-p.Qx, -p.Qy, p.Qz, p.Qw).Normalized());
        return new Transform3D(turn, new Vector3(p.X, p.Y + (float)Lanes.Surface, -p.Z) - turn * new Vector3(0, middle, 0));
    }

    private sealed class DeckStand : Stand
    {
        private const float ByHand = 0.55f, Raised = 1.2f, Held = 1.9f, Lowered = 3.7f, Hanging = 0.62f;

        private readonly MeshInstance3D[] _pins = new MeshInstance3D[PinFall.Pins];
        private readonly MeshInstance3D?[] _strings = new MeshInstance3D?[PinFall.Pins];
        private readonly List<MeshInstance3D> _balls = [];
        private PinPose[] _now = PinFall.AllUpright(), _from = PinFall.AllUpright();
        private PinDeckState _state = PinDeckState.Fresh;
        private PinFall? _fall;
        private MeshInstance3D? _rolling;
        private Vector3 _ballFrom;
        private byte[]? _waiting;
        private bool _isWaiting, _machine, _settled;
        private float _clock = 99, _time, _ballClock = 99;
        private double _owed;

        /// <summary>Wo die Kugel gerade rollt und wie schnell (Blöcke je Sekunde).</summary>
        public (Vec3d At, float Speed)? Ball { get; private set; }
        public bool Busy => _fall is not null || _clock < Lowered && _state.News == DeckNews.ByMachine;
        public int Standing => _state.Standing;
        public PinPose[] Poses => _now;

        public override void Show(byte[]? data, bool first)
        {
            if (_fall is not null)
            {
                (_waiting, _isWaiting) = (data, true); // erst fallen die Kegel hier fertig
                return;
            }
            var before = _state;
            _state = PinDeckState.Unpack(data);
            for (int i = 0; i < PinFall.Pins; i++) _pins[i] ??= Node(PinMesh(i == PinFall.King));
            _machine = GameIds.IsSetter(On._client.World.GetBlock(Pos.Offset(0, 1, 0)));
            Strings();
            _from = [.. _now];
            bool moved = !first && !before.Pins.SequenceEqual(_state.Pins);
            (_clock, _settled) = (moved && _state.News is DeckNews.ByHand or DeckNews.ByMachine ? 0 : 99, false);
            Balls(first);
        }

        private void Strings()
        {
            for (int i = 0; i < PinFall.Pins; i++)
            {
                if (_machine && _strings[i] is null)
                {
                    _string ??= new CylinderMesh { TopRadius = 0.0035f, BottomRadius = 0.0035f, Height = 1, RadialSegments = 5, Rings = 1, Material = Cord };
                    var s = new MeshInstance3D { Mesh = _string, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 20 };
                    Root.AddChild(s);
                    _strings[i] = s;
                }
                if (!_machine && _strings[i] is { } gone)
                {
                    gone.QueueFree();
                    _strings[i] = null;
                }
            }
        }

        /// <summary>Platz einer Kugel im Fang.</summary>
        private static Vector3 PitSpot(int i) => new(-0.28f + i * 0.187f, (float)(PinFall.PitFloor + PinFall.BallRadius + Lanes.Surface), -1.2f + i % 2 * 0.05f);

        private void Balls(bool first)
        {
            if (_rolling is not null && (_state.Balls > 0 || _state.News != DeckNews.Thrown))
            {
                if (_state.Balls > _balls.Count)
                {
                    _balls.Add(_rolling);
                    _ballFrom = _rolling.Position;
                    _ballClock = 0;
                }
                else _rolling.QueueFree();
                _rolling = null;
            }
            while (_balls.Count > _state.Balls)
            {
                _balls[^1].QueueFree();
                _balls.RemoveAt(_balls.Count - 1);
            }
            while (_balls.Count < _state.Balls) _balls.Add(Node(BallMesh));
            for (int i = 0; i < _balls.Count; i++)
                if (first || i < _balls.Count - 1 || _ballClock >= 1) _balls[i].Position = PitSpot(i) - Middle;
        }

        private static readonly Vector3 Middle = Vector3.Zero;

        public void Throw(BowlThrowMsg m)
        {
            _fall = new PinFall(_state.Pins);
            _fall.Throw(m.Side, m.Distance, m.Sideways, m.Forward);
            (_owed, _clock) = (0, 99);
            _rolling?.QueueFree();
            _rolling = Node(BallMesh);
            Ball = (Pos.Center, (float)m.Forward);
        }

        private Vec3d World(double x, double y, double z)
        {
            var at = Root.Basis * new Vector3((float)x, 0, (float)-z);
            return new Vec3d(Pos.X + 0.5 + at.X, Pos.Y + Lanes.Surface + y, Pos.Z + 0.5 + at.Z);
        }

        public override void Step(float delta)
        {
            _time += delta;
            if (_fall is { } fall)
            {
                _owed = Math.Min(_owed + delta, 0.25);
                int steps = (int)(_owed / PinFall.StepSeconds);
                _owed -= steps * PinFall.StepSeconds;
                fall.Run(steps);
                _now = fall.Poses();
                var b = fall.Ball;
                _rolling!.Transform = new Transform3D(new Basis(new Quaternion((float)-b.Qx, (float)-b.Qy, (float)b.Qz, (float)b.Qw).Normalized()), new Vector3((float)b.X, (float)(b.Y + Lanes.Surface), (float)-b.Z));
                double knock = fall.TakeKnock();
                if (knock > 0.5) On.Beat?.Invoke(World(b.X, 0.2, b.Z), knock > 2.2 ? Sound.HullKnock : Sound.ItemWood, (float)Math.Clamp(knock / 4.5, 0.25, 1), 1.25f + 0.25f * (float)((knock * 7) % 1));
                Ball = b.Z < PinFall.DeckEnd + 0.1 ? (World(b.X, 0, b.Z), (float)fall.BallSpeed) : null;
                if (fall.Done)
                {
                    (_fall, Ball) = (null, null);
                    if (_isWaiting)
                    {
                        _isWaiting = false;
                        _now = fall.Poses();
                        Show(_waiting, false);
                    }
                }
                Lay();
                return;
            }
            if (_ballClock < 1 && _balls.Count > 0)
            {
                _ballClock += delta * 1.6f;
                _balls[^1].Position = _ballFrom.Lerp(PitSpot(_balls.Count - 1), Mathf.SmoothStep(0, 1, Math.Min(1, _ballClock)));
            }
            if (_settled) return;
            _clock += delta;
            for (int i = 0; i < PinFall.Pins; i++) _now[i] = Moved(i);
            Lay();
            _settled = _clock > Lowered;
        }

        private PinPose Moved(int i)
        {
            var to = Goal(i);
            if (_clock >= Lowered) return to;
            var from = _from[i];
            var up = PinFall.Upright(i) with { Y = (float)PinFall.PinMiddle + Hanging };
            if (_state.News == DeckNews.ByHand)
            {
                if (_clock >= ByHand) return to;
                float t = Mathf.SmoothStep(0, 1, Math.Clamp((_clock - i * 0.02f) / (ByHand - 0.18f), 0, 1)), far = MathF.Abs(to.X - from.X) + MathF.Abs(to.Z - from.Z) + MathF.Abs(to.Y - from.Y);
                var at = Between(from, to, t);
                return far < 0.01f ? at : at with { Y = at.Y + MathF.Sin(t * MathF.PI) * 0.12f };
            }
            // an den Schnüren: hochziehen, auspendeln, absenken
            if (_clock < Raised)
            {
                float t = _clock / Raised, lift = t * t * (3 - 2 * t);
                var at = Between(from, up, lift);
                float side = MathF.Min(1, t * 1.6f);
                return at with { X = Mathf.Lerp(from.X, up.X, side * side), Z = Mathf.Lerp(from.Z, up.Z, side * side) };
            }
            float swing = MathF.Sin((_clock - Raised) * 9 + i) * 0.05f * MathF.Exp(-(_clock - Raised) * 2.2f);
            var hangs = up with { Qx = swing, Qw = MathF.Sqrt(1 - swing * swing) };
            if (_clock < Held || _state.Pins[i].Away) return hangs;
            float down = Mathf.SmoothStep(0, 1, (_clock - Held) / (Lowered - Held));
            return Between(hangs, to, down);
        }

        /// <summary>Wohin ein Kegel gehört: weggeräumte hängen in der Maschine oder stehen in einer Reihe auf dem Fang.</summary>
        private PinPose Goal(int i)
        {
            var p = _state.Pins[i];
            if (!p.Away) return p;
            return _machine ? PinFall.Upright(i) with { Y = (float)PinFall.PinMiddle + Hanging } : new PinPose(-0.4f + i * 0.1f, (float)(1 - Lanes.Surface + PinFall.PinMiddle), 0.85f + i % 2 * 0.12f, 0, 0, 0, 1, true);
        }

        private static PinPose Between(PinPose a, PinPose b, float t)
        {
            var q = new Quaternion(a.Qx, a.Qy, a.Qz, a.Qw).Normalized().Slerp(new Quaternion(b.Qx, b.Qy, b.Qz, b.Qw).Normalized(), t);
            return new PinPose(Mathf.Lerp(a.X, b.X, t), Mathf.Lerp(a.Y, b.Y, t), Mathf.Lerp(a.Z, b.Z, t), q.X, q.Y, q.Z, q.W, b.Away);
        }

        private void Lay()
        {
            for (int i = 0; i < PinFall.Pins; i++)
            {
                _pins[i].Transform = Laid(_now[i].Away && _fall is not null ? Goal(i) : _now[i], (float)PinFall.PinMiddle);
                if (_strings[i] is not { } s) continue;
                var spot = PinFall.Spots[i];
                var hole = new Vector3((float)spot.X, 1 + 12.6f / 16, (float)-spot.Z);
                var head = _pins[i].Transform * new Vector3(0, (float)PinFall.PinHeight, 0);
                var way = hole - head;
                float length = way.Length();
                s.Visible = length > 0.02f;
                if (s.Visible) s.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, way / length)) * Basis.FromScale(new Vector3(1, length, 1)), head + way / 2);
            }
        }

        public override void Relight()
        {
            foreach (var p in _pins) if (p is not null) Lit(p);
            foreach (var b in _balls) Lit(b);
            if (_rolling is not null) Lit(_rolling);
            bool machine = GameIds.IsSetter(On._client.World.GetBlock(Pos.Offset(0, 1, 0)));
            if (machine == _machine) return;
            _machine = machine;
            Strings();
            _settled = false;
        }
    }

    private sealed class RackStand : Stand
    {
        private readonly List<MeshInstance3D> _balls = [];

        public override void Show(byte[]? data, bool first)
        {
            int count = data is { Length: > 0 } ? Math.Min((int)data[0], GameIds.BallSlots) : 0;
            while (_balls.Count > count)
            {
                _balls[^1].QueueFree();
                _balls.RemoveAt(_balls.Count - 1);
            }
            while (_balls.Count < count)
            {
                var ball = Node(BallMesh);
                var at = Models.RackSpot(_balls.Count);
                ball.Transform = new Transform3D(new Basis(Vector3.Right, 0.5f + _balls.Count * 1.3f) * new Basis(Vector3.Back, _balls.Count * 0.9f), new Vector3(at.X - 8, at.Y, at.Z - 8) / 16);
                _balls.Add(ball);
            }
        }

        public override void Relight()
        {
            foreach (var b in _balls) Lit(b);
        }
    }

    /// <summary>Der Server meldet einen Wurf.</summary>
    public void Throw(BowlThrowMsg m)
    {
        if (_stands.GetValueOrDefault(m.Deck) is DeckStand deck) deck.Throw(m);
    }

    /// <summary>Wohin ein Kegelstand blickt, hängt vom Fang dahinter ab; ändert sich dort etwas, steht er neu da.</summary>
    private void LaneChanged(BlockPos pos)
    {
        for (int f = 0; f < 4; f++)
        {
            var (x, z) = GameIds.Step(f);
            var at = pos.Offset(x, 0, z);
            if (_stands.GetValueOrDefault(at) is not DeckStand deck || deck.Busy) continue;
            var basis = new Basis(Vector3.Up, -Lanes.FacingOf(_client.World, at) * Mathf.Pi / 2);
            if (!deck.Root.Basis.IsEqualApprox(basis)) deck.Root.Basis = basis;
        }
    }

    /// <summary>Was auf den Bahnen rollt, für den Dauerklang: je schneller, desto lauter.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Gain)> Rolling =>
        _stands.Values.OfType<DeckStand>().Where(d => d.Ball is { Speed: > 0.3f }).Select(d => (Sound.LoopRolls, d.Ball!.Value.At, Mathf.Clamp(d.Ball.Value.Speed / 9, 0.2f, 1)));

    /// <summary>Für den Probelauf: rollt oder fällt dort noch etwas, und wie viele stehen?</summary>
    public (bool Busy, int Standing)? DeckAt(BlockPos pos) => _stands.GetValueOrDefault(pos) is DeckStand d ? (d.Busy, d.Poses.Count(PinFall.Stands)) : null;
}
