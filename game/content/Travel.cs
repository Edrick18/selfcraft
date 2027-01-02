using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.World;

// Paket Travel auf der Spielseite: Ballon aufbauen und fahren, Ski und Schlittschuhe, Haltung, Anzeige. Gezeichnet wird in game/world/BalloonRenderer.cs, die Spuren in
// game/world/SkimTracks.cs, die Figur in game/player/PlayerModel.Travel.cs.
namespace Selfcraft.Game
{
    public partial class GameSession
    {
        public BalloonRenderer BalloonView { get; private set; } = null!;
        public SkimTracks Tracks { get; private set; } = null!;

        private void ConnectTravel()
        {
            AddChild(BalloonView = new BalloonRenderer(_client, _renderer) { Daylight = () => _sky.Daylight, Smokes = at => _particles.OnBeeSmoke(at) });
            AddChild(Tracks = new SkimTracks(_client.World, _renderer) { Skimmers = Skimmers, Daylight = () => _sky.Daylight });
            _ambient.Sources.Add(() => BalloonView.Running);
            _ambient.Sources.Add(Scraping);
            _player.Balloons = BalloonView;
            _others.AloftOf = _mirror.AloftOf = Aloft;
            _others.TumbleOf = id => _client.TumbleOf(id);
            _mirror.SkimOf = id => id == _client.PlayerId ? _player.SkimNow : null;
        }

        private AloftSeat? Aloft(int id)
        {
            if (_client.BalloonSeatOf(id) is not var (b, seat)) return null;
            return new AloftSeat(b, seat, b.SeatAt(seat), BalloonView.BasisOf(b), BalloonView.PumpOf(b.Id));
        }

        /// <summary>Alle, die gerade auf Ski oder Kufen gleiten, der eigene Spieler zuerst.</summary>
        private IEnumerable<(int Id, ushort Gear, Vec3d Feet, float Way, float Brake, double Speed, bool Runs)> Skimmers()
        {
            var body = _player.Body;
            if (body.Gear != 0 && !_client.IsDead && !_player.Carried)
                yield return (_client.PlayerId, body.Gear, body.Position, (float)_player.SkimWay, (float)body.SkimBrake, (body.Velocity with { Y = 0 }).Length, body.Skims && body.OnGround);
            foreach (var other in _others.Skimming) yield return other;
        }

        private IEnumerable<(Sound Sound, Vec3d At, float Gain)> Scraping()
        {
            foreach (var (_, gear, feet, _, brake, speed, runs) in Skimmers())
                if (runs && speed > 0.8)
                    yield return (TravelIds.IsSkates(gear) ? Sound.LoopSkates : Sound.LoopSkis, feet, (float)Math.Min(1.3, 0.12 + speed * 0.06) * (1 + 0.5f * brake));
        }

        /// <summary>Ballone ein Bild weiter, ehe sich der Spieler bewegt.</summary>
        private void GlideTravel(double delta)
        {
            _client.GlideBalloons(Math.Min(delta, 0.1));
            _player.SteerBalloon();
            foreach (var fire in BalloonView.Fires) _balloonFires.Add(fire);
        }

        private readonly List<(Vec3d At, int Level)> _balloonFires = [];

        /// <summary>Das Feuer der Ballone beleuchtet Figuren und Tiere wie eine Fackel in der Hand.</summary>
        private void AddBalloonFires(List<(Vec3d At, int Level)> into)
        {
            into.AddRange(_balloonFires);
            _balloonFires.Clear();
        }

        private static string WayName(double yaw) => (((int)Math.Round(-yaw / (Math.PI / 4)) % 8 + 8) % 8) switch
        {
            0 => "Norden", 1 => "Nordosten", 2 => "Osten", 3 => "Südosten", 4 => "Süden", 5 => "Südwesten", 6 => "Westen", _ => "Nordwesten",
        };

        /// <summary>Die Anzeige oben im Korb oder vor einem Ballon.</summary>
        private (ushort Item, string Name, string State) BalloonLine(Balloon b)
        {
            bool mine = _player.InBalloon;
            ushort item = b.Cloth == 2 ? TravelIds.SilkEnvelope : b.Cloth == 1 ? TravelIds.LinenEnvelope : TravelIds.Basket;
            if (!b.Burner) return (item, "Heißluftballon", "Brenner fehlt");
            if (b.Cloth == 0) return (item, "Heißluftballon", "Hülle fehlt");
            string fuel = b.Fuel <= 0 ? "Kein Brennstoff" : $"Brennstoff für {(int)(b.Fuel / 60)}:{(int)b.Fuel % 60:00} Minuten";
            if (b.Fill < 1) return (item, "Heißluftballon", $"{(b.Fill <= 0 ? "Hülle schlaff" : $"Hülle zu {(int)(b.Fill * 100)} % gefüllt")} · {fuel}");
            if (!mine) return (item, "Heißluftballon", $"{fuel} · {(b.Bags == 1 ? "1 Sandsack" : $"{b.Bags} Sandsäcke")}");
            double lift = b.Heat - b.FloatHeat;
            string trend = b.Grounded && lift < 0 ? "am Boden" : b.Velocity.Y > 0.25 ? "steigt" : b.Velocity.Y < -0.25 ? "sinkt" : "schwebt";
            var wind = HighWind.At(_client.Wind, b.Position.Y);
            string over = $"Höhe {(int)Math.Round(b.Position.Y - WorldConstants.SeaLevel)}, {trend}";
            return (item, "Heißluftballon", $"{over} · Hülle {(int)Math.Round(b.Heat)} °C, schwebt bei {(int)Math.Round(b.FloatHeat)} °C · {fuel}\nWind nach {WayName(wind.Yaw)}, {HighWind.Speed(wind):0.0} Blöcke je Sekunde{(b.Moored is not null ? " · Anker hält" : "")}");
        }

        /// <summary>Im Korb: die Tasten, die gerade etwas tun.</summary>
        private bool BalloonKeys(Action<GameAction, string> say)
        {
            if (!_player.InBalloon || _player.AimedBalloon is not { } b) return false;
            if (b.Burner && b.Cloth != 0 && b.Fuel > 0) say(GameAction.Jump, "heizen");
            if (b.Fill >= 1 && !b.Grounded) say(GameAction.Back, "Ventil öffnen");
            if (b.Bags > 0) say(GameAction.Hold, "Sandsack abwerfen");
            if (b.Anchor) say(GameAction.Net, b.Moored is null ? "Anker auswerfen" : "Anker einholen");
            if (b.Grounded) say(GameAction.Sneak, "aussteigen");
            return true;
        }

        /// <summary>Was die rechte Taste hier tut, wenn es mit diesem Paket zu tun hat; sonst null.</summary>
        private string? BalloonHint(ItemStack held)
        {
            if (_player.InBalloon) return null;
            if (held.Id == TravelIds.Basket) return _player.Target is { } hit && hit.NormalY > 0 ? "Korb aufstellen" : null;
            if (_player.AimedBalloon is not { } b) return null;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (held.IsEmpty) return sneak ? "ein Teil abnehmen" : "einsteigen";
            if (DyeItems.IsPaint(held.Id) && b.Cloth != 0) return sneak ? "Muster färben" : "Hülle färben";
            return PlayerController.FitsBalloon(held.Id) ? held.Id is TravelIds.Burner or TravelIds.LinenEnvelope or TravelIds.SilkEnvelope or TravelIds.Sandbag or TravelIds.Anchor ? "am Korb befestigen" : "Brenner füllen" : "einsteigen";
        }
    }
}

namespace Selfcraft.Game.Player
{
    /// <summary>Ein Platz im Korb: Ballon, Platz, Füße, Lage des Korbs und wie weit der Blasebalg gezogen ist.</summary>
    public readonly record struct AloftSeat(Balloon Balloon, int Seat, Vec3d Feet, Basis Basket, float Pump)
    {
        /// <summary>Haltung der Figur, die dorthin schaut: wo vor ihr der Rand ist, und ob sie den Griff des Blasebalgs erreicht und zieht.</summary>
        public SeatPose Pose(float yaw, bool pumps)
        {
            var at = Balloon.Turned(Core.Content.Balloon.Seat(Seat) with { Y = 0 }, Balloon.Yaw);
            double ax = -Math.Sin(yaw), az = -Math.Cos(yaw);
            // bis zum Rand in Blickrichtung, im Rahmen des Korbs gemessen
            var way = Core.Content.Balloon.Turned(new Vec3d(ax, 0, az), -Balloon.Yaw);
            var seat = Core.Content.Balloon.Seat(Seat);
            const double rim = Core.Content.Balloon.Half - 0.06;
            double tx = Math.Abs(way.X) < 1e-6 ? 9 : (Math.Sign(way.X) * rim - seat.X) / way.X, tz = Math.Abs(way.Z) < 1e-6 ? 9 : (Math.Sign(way.Z) * rim - seat.Z) / way.Z;
            System.Numerics.Vector3? handle = null;
            if (pumps)
            {
                double cx = -at.X, cz = -at.Z, sin = Math.Sin(yaw), cos = Math.Cos(yaw);
                handle = new((float)(cx * cos - cz * sin), BalloonRenderer.FrameAt - BalloonRenderer.HandleBelow - 0.12f, (float)(cx * sin + cz * cos));
            }
            return TravelMotion.Aloft((float)Math.Min(tx, tz), handle, Pump);
        }
    }

    public partial class PlayerController
    {
        /// <summary>Die gezeichneten Ballone: Neigung des Korbs, Takt des Blasebalgs.</summary>
        public BalloonRenderer? Balloons { get; set; }

        private int _balloonId, _pullSent;
        private bool _balloonSneak;
        private double _pullAt;
        private (ulong Frame, Balloon? Balloon) _balloonAim = (ulong.MaxValue, null);

        /// <summary>Steht der Spieler gerade im Korb eines Ballons?</summary>
        public bool InBalloon => _balloonId != 0;

        /// <summary>Der Ballon im Blick, wenn nichts davor ist.</summary>
        public Balloon? AimedBalloon
        {
            get
            {
                if (InBalloon) return _client.BalloonOf(_balloonId);
                if (_client.Balloons.Count == 0) return null;
                ulong frame = Engine.GetProcessFrames();
                if (_balloonAim.Frame == frame) return _balloonAim.Balloon;
                var aim = TargetCreature is not null ? null : _client.AimBalloon(AimEye, AimLook, Math.Min(Reach, Target?.Distance ?? Reach));
                _balloonAim = (frame, aim?.Balloon);
                return aim?.Balloon;
            }
        }

        internal static bool FitsBalloon(ushort id) => TravelIds.IsBalloonPart(id) && id != TravelIds.Basket || DyeItems.IsPaint(id) || BoatEngine.FuelOf(id) > 0;

        private bool BalloonClick(ItemStack held, int? creature, RayHit? hit)
        {
            if (InBalloon)
            {
                // im Korb nur, was an den Ballon gehört; alles andere tut, was es immer tut
                if (held.IsEmpty || !FitsBalloon(held.Id)) return false;
                _client.BalloonDo(BalloonAct.Fit, _balloonId, value: KeyMap.Held(GameAction.Sneak) ? 1 : 0);
                _placeTimer = 1e9;
                return true;
            }
            if (creature is not null) return false;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (AimedBalloon is { } b)
            {
                if (held.IsEmpty) _client.BalloonDo(sneak ? BalloonAct.Take : BalloonAct.Board, b.Id);
                else if (FitsBalloon(held.Id)) _client.BalloonDo(BalloonAct.Fit, b.Id, value: sneak ? 1 : 0);
                else if (!sneak) _client.BalloonDo(BalloonAct.Board, b.Id);
                else return false;
            }
            else if (held.Id == TravelIds.Basket && hit is { } h && h.NormalY > 0)
            {
                if (!sneak && BlockRegistry.Get(_client.World.GetBlock(h.Block)).Interactable) return false;
                _client.BalloonDo(BalloonAct.Place, at: TopOf(h.Block));
            }
            else return false;
            _placeTimer = 1e9; // einmal je Klick
            return true;
        }

        /// <summary>Mitte der Oberseite dieses Blocks, auch wenn er nicht voll ist.</summary>
        private Vec3d TopOf(BlockPos at)
        {
            for (int k = 16; k > 0; k--)
                if (Chiseled.SolidIn(_client.World, at.X, at.Y, at.Z, at.X + 0.4, at.Y + (k - 1) / 16.0, at.Z + 0.4, at.X + 0.6, at.Y + k / 16.0, at.Z + 0.6)) return new Vec3d(at.X + 0.5, at.Y + k / 16.0, at.Z + 0.5);
            return new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5);
        }

        /// <summary>Tasten, die nur im Korb oder auf Ski etwas tun; <c>true</c>, wenn die Taste verbraucht ist.</summary>
        private bool TravelKey(InputEvent e)
        {
            if (InBalloon)
            {
                if (KeyMap.Pressed(GameAction.Hold, e)) _client.BalloonDo(BalloonAct.DropBag);
                else if (KeyMap.Pressed(GameAction.Net, e)) _client.BalloonDo(BalloonAct.Moor, _balloonId);
                else return false;
                return true;
            }
            if (!KeyMap.Pressed(GameAction.ToolMode, e)) return false;
            var held = _client.Inventory.SelectedStack;
            if (AimedBalloon is { Cloth: not 0 } b && (held.IsEmpty || DyeItems.IsPaint(held.Id)))
            {
                _client.BalloonDo(BalloonAct.Pattern, b.Id);
                return true;
            }
            if (!TravelIds.IsSkis(_body.Gear) || !held.IsEmpty && held.Id != TravelIds.Poles) return false;
            _client.SendContent(new SkinsMsg());
            return true;
        }

        // ---------------- Im Korb ----------------

        /// <summary>Vor der Bewegung: Brenner, Ventil, Aussteigen; dazu, was an den Füßen sitzt.</summary>
        public void SteerBalloon()
        {
            ushort feet = _client.Armor.Length > TravelIds.FeetSlot ? _client.Armor[TravelIds.FeetSlot].Id : (ushort)0;
            _body.Gear = TravelIds.IsGear(feet) ? feet : (ushort)0;
            _body.Poles = _client.Inventory.SelectedStack.Id == TravelIds.Poles;
            if (_body.TakeSpill() is > 0 and var hard)
            {
                _client.SendContent(new SpillMsg(_client.PlayerId, (float)hard));
                _sendTimer = 0;
            }

            if (_client.BalloonSeatOf(_client.PlayerId) is not var (b, _))
            {
                if (_balloonId == 0) return;
                (_balloonId, _stepOver) = (0, Vector3.Inf);
                return;
            }
            var keys = ReadKeys(ControlsActive && MouseSteers);
            if (_balloonId != b.Id) (_balloonId, _balloonSneak, _stepOver, _pullSent, _pullAt) = (b.Id, true, Vector3.Inf, 0, 0); // was noch gedrückt ist, zählt erst nach dem Loslassen
            if (keys.Sneak && !_balloonSneak) _client.BalloonDo(BalloonAct.Leave);
            _balloonSneak = keys.Sneak;
            int pull = (keys.Jump || keys.Forward > 0.3 ? 1 : 0) | (keys.Forward < -0.3 ? 2 : 0);
            double now = Time.GetTicksMsec() / 1000.0;
            if (pull == _pullSent && (pull == 0 || now < _pullAt)) return;
            (_pullSent, _pullAt) = (pull, now + 2);
            _client.BalloonDo(BalloonAct.Pull, b.Id, value: pull);
        }

        private bool RideBalloon()
        {
            if (!InBalloon || _client.BalloonSeatOf(_client.PlayerId) is not var (b, seat)) return false;
            _body.Position = b.SeatAt(seat);
            _body.Velocity = Vec3d.Zero;
            return true;
        }

        private bool ShowInBalloon()
        {
            if (!InBalloon || _client.BalloonSeatOf(_client.PlayerId) is not var (b, seat)) return false;
            var at = new AloftSeat(b, seat, _body.Position, Balloons?.BasisOf(b) ?? Basis.Identity, Balloons?.PumpOf(b.Id) ?? 0);
            bool hands = _client.Inventory.SelectedStack.IsEmpty;
            var own = OwnFigure();
            own.Visible = true;
            own.Transform = new Transform3D(new Basis(Vector3.Up, (float)_body.Yaw), _renderer.ToLocal(_body.Position));
            own.Sunk = OwnTrunk;
            var pose = at.Pose((float)_body.Yaw, false); // der Griff hängt dicht neben den Augen: Der Arm daran nähme das halbe Bild, man sieht nur den Griff gehen
            own.PoseAloft(hands ? pose : pose with { HandRight = null, HandLeft = null });
            own.SetBrightness(_heldBright);
            own.ShoulderRight.Visible = own.ShoulderLeft.Visible = hands;
            if (hands) _shoulder.Visible = _offShoulder.Visible = false;
            return true;
        }

        // ---------------- Auf Ski und Kufen ----------------

        private float _skimStride, _skimPush, _skimFallen, _skimLift, _skimWay, _skimPitch;
        private ulong _skimFrame;

        /// <summary>Wohin die Spitzen gerade zeigen (Bogenmaß wie der Blick).</summary>
        public double SkimWay => _skimWay;

        /// <summary>Haltung der eigenen Figur auf Ski oder Kufen, oder null, wenn sie geht.</summary>
        public SkimView? SkimNow
        {
            get
            {
                if (_body.Gear == 0 || _carried || _client.Sleeping is not null || _body.Gliding || _body.InWater || _body.OnLadder) return null;
                if (!_body.Skims && _skimFallen <= 0.01f) return null;
                StepSkim();
                double speed = (_body.Velocity with { Y = 0 }).Length;
                var held = _client.Inventory.SelectedStack.Id;
                return new SkimView(new SkimState(_body.Gear, speed, (float)_body.SkimTurn, _skimStride, _skimPush, (float)_body.SkimBrake, _skimFallen, _body.Poles && TravelIds.IsSkis(_body.Gear)),
                    _skimWay, _skimLift, _skimPitch, held == 0 && _client.OffHand.IsEmpty || _body.Poles);
            }
        }

        /// <summary>Takt und Übergänge einmal je Bild weiterführen.</summary>
        private void StepSkim()
        {
            ulong frame = Engine.GetProcessFrames();
            if (_skimFrame == frame) return;
            _skimFrame = frame;
            float dt = (float)Math.Min(0.1, GetProcessDeltaTime());
            double speed = (_body.Velocity with { Y = 0 }).Length;
            _skimPush = Mathf.MoveToward(_skimPush, _body.SkimPushes && _body.OnGround ? 1 : 0, dt * 3.5f);
            if (_skimPush > 0.01f) _skimStride = (_skimStride + dt * (TravelIds.IsSkis(_body.Gear) ? 0.75f + 0.05f * (float)speed : 0.62f + 0.03f * (float)speed)) % 1;
            _skimFallen = Mathf.MoveToward(_skimFallen, _body.Tumble > 0.3 ? 1 : 0, dt * (_body.Tumble > 0.3 ? 5 : 2.6f));
            float want = speed > 0.7 ? (float)Math.Atan2(-_body.Velocity.X, -_body.Velocity.Z) : (float)_body.Yaw;
            _skimWay += Mathf.AngleDifference(_skimWay, want) * Math.Min(1, 12 * dt);
            _skimLift = Mathf.MoveToward(_skimLift, _body.Skims && TravelIds.IsSkis(_body.Gear) ? (float)Skimming.Rides(_client.World, _body.Position) : 0, dt * 2.5f);
            _skimPitch += (SkimView.Tilt(_body.SkimSlope, _skimFallen) - _skimPitch) * Math.Min(1, 6 * dt);
        }

        /// <summary>Um so viel trägt einen der Schnee höher als die Stiefel; beim Sturz sinkt der Blick.</summary>
        private Vec3d SkimSway
        {
            get
            {
                if (_body.Gear == 0) { (_skimLift, _skimFallen) = (0, 0); return Vec3d.Zero; }
                if (_carried) return Vec3d.Zero;
                StepSkim();
                float crouch = _body.Skims && TravelIds.IsSkis(_body.Gear) ? 0.16f * Math.Clamp((float)((_body.Velocity with { Y = 0 }).Length - 3) / 11, 0, 1) : 0;
                return new Vec3d(0, _skimLift + 0.06f - crouch - 0.72f * Mathf.SmoothStep(0, 1, _skimFallen), 0);
            }
        }

        private bool ShowOnSkis()
        {
            if (SkimNow is not { } v) return false;
            var own = OwnFigure();
            own.Visible = true;
            v.Place(own, _renderer.ToLocal(_body.Position + new Vec3d(0, _body.EyeLag, 0)));
            own.Sunk = OwnTrunk;
            bool hands = v.State.Poles || v.State.Fallen > 0.35f;
            own.PoseSkim(v.State, hands);
            own.SetBrightness(_heldBright);
            own.ShoulderRight.Visible = own.ShoulderLeft.Visible = hands;
            if (hands) _shoulder.Visible = _offShoulder.Visible = false;
            return true;
        }
    }

    /// <summary>Haltung auf Ski oder Kufen, wohin die Spitzen zeigen, wie hoch der Schnee trägt, wie weit sie sich mit dem Hang neigen und ob die Hände frei sind.</summary>
    public readonly record struct SkimView(SkimState State, float Way, float Lift, float Pitch, bool HandsFree)
    {
        /// <summary>So weit neigen sich Ski und Körper mit dem Gefälle: nicht ganz, denn der Hang hat Stufen.</summary>
        public static float Tilt(double slope, float fallen) => -(float)Math.Atan(slope) * 0.6f * (1 - fallen);

        /// <summary>Stellt die Figur: in Fahrtrichtung, mit dem Hang geneigt und in die Kurve gelegt.</summary>
        public void Place(Node3D body, Vector3 feet) => body.Transform = new Transform3D(
            new Basis(Vector3.Up, Way) * new Basis(Vector3.Right, Pitch) * new Basis(Vector3.Back, TravelMotion.Bank(State)), feet + new Vector3(0, Lift + 0.4f * MathF.Abs(MathF.Sin(Pitch)), 0));
    }

    public partial class RemotePlayers
    {
        /// <summary>Platz eines Spielers im Korb eines Ballons, oder null.</summary>
        public Func<int, AloftSeat?>? AloftOf { get; set; }

        /// <summary>So lange liegt ein Mitspieler noch nach einem Sturz (Sekunden).</summary>
        public Func<int, double>? TumbleOf { get; set; }

        /// <summary>Haltung des eigenen Spielers, aus seinem Körper; bei Mitspielern wird sie aus ihrer Bewegung gelesen.</summary>
        public Func<int, SkimView?>? SkimOf { get; set; }

        /// <summary>Alle Mitspieler, die auf Ski oder Kufen unterwegs sind.</summary>
        public IEnumerable<(int Id, ushort Gear, Vec3d Feet, float Way, float Brake, double Speed, bool Runs)> Skimming
        {
            get
            {
                foreach (var (id, f) in _figures)
                    if (f.Skis is { } s && !_hidden.Contains(id)) yield return (id, s.Gear, f.Current, s.Way, s.Brake, s.Speed, s.Runs);
            }
        }

        private bool PlaceInBalloon(int id, Figure f, double delta)
        {
            if (f.Lying || AloftOf?.Invoke(id) is not { } seat)
            {
                if (f.Flies) (f.Flies, f.Main.Rest, f.Off.Rest) = (false, f.Lying, f.Lying);
                return false;
            }
            f.Flies = true;
            f.Current = seat.Feet;
            f.Node.Position = _renderer.ToLocal(seat.Feet);
            f.Node.Rotation = Vector3.Zero;
            f.Body.Transform = new Transform3D(new Basis(Vector3.Up, f.Yaw), Vector3.Zero);
            f.Label.Position = new Vector3(0, 2.16f, 0);
            // wer den kürzesten Weg zum Griff hat, pumpt: der erste im Korb
            bool pumps = seat.Balloon.Burning && Array.FindIndex(seat.Balloon.Riders, r => r != 0) == seat.Seat, free = pumps || f.Main.Shown == 0 && f.Off.Shown == 0;
            if (f.Main.Rest != free) f.Main.Rest = f.Off.Rest = free;
            var pose = seat.Pose(f.Yaw, pumps);
            f.StandAloft(free ? pose : pose with { HandRight = null, HandLeft = null });
            if (!free)
            {
                f.Main.Lift(delta);
                f.Off.Lift(delta);
            }
            return true;
        }

        private bool PlaceOnSkis(int id, Figure f, double delta)
        {
            ushort gear = f.Worn.Count > TravelIds.FeetSlot && TravelIds.IsGear(f.Worn[TravelIds.FeetSlot]) ? f.Worn[TravelIds.FeetSlot] : (ushort)0;
            if (gear == 0 || f.Lying) return NoSkis(f);
            float dt = (float)Math.Max(delta, 1e-4);
            SkimView view;
            if (SkimOf is { } own)
            {
                if (own(id) is not { } mine) return NoSkis(f);
                f.Current = f.Target;
                view = mine;
            }
            else
            {
                var before = f.Current;
                f.Current = Exact ? f.Target : f.Current + (f.Target - f.Current) * f.Gliding.Step(f.Target, f.Yaw, delta);
                bool runs = Core.Content.Skimming.Runs(_world, f.Current, gear);
                double tumble = TumbleOf?.Invoke(id) ?? 0;
                var s = f.Skis ??= new SkiTrail { Way = f.Yaw };
                var move = (f.Current - before) with { Y = 0 };
                double speed = move.Length / dt;
                if (speed > 60) speed = s.Speed;
                double was = s.Speed;
                s.Gear = gear;
                s.Speed += (speed - s.Speed) * Math.Min(1, 8 * dt);
                s.Since = runs ? 0 : s.Since + dt;
                s.Runs = runs;
                if (s.Since > 0.45 && tumble <= 0 && s.Fallen <= 0.01f) return NoSkis(f, keep: true);
                float want = s.Speed > 0.7 ? (float)Math.Atan2(-move.X, -move.Z) : f.Yaw, before2 = s.Way;
                if (move.Length > 1e-4 || s.Speed <= 0.7) s.Way += Mathf.AngleDifference(s.Way, want) * Math.Min(1, 9 * dt);
                s.Turn += (Mathf.AngleDifference(before2, s.Way) / dt - s.Turn) * Math.Min(1, 5 * dt);
                s.Gain += ((float)(s.Speed - was) / dt - s.Gain) * Math.Min(1, 3 * dt);
                double stride = Core.Content.Skimming.Of(gear)!.Stride * 1.5;
                s.Push = Mathf.MoveToward(s.Push, s.Speed > 0.6 && s.Speed < stride && s.Gain > -0.9f ? 1 : 0, dt * 2.5f);
                s.Brake = Mathf.MoveToward(s.Brake, s.Speed > 1.5 && s.Gain < -2.6f ? 1 : 0, dt * 4);
                if (s.Push > 0.01f) s.Stride = (s.Stride + dt * (TravelIds.IsSkis(gear) ? 0.75f + 0.05f * (float)s.Speed : 0.62f + 0.03f * (float)s.Speed)) % 1;
                s.Fallen = Mathf.MoveToward(s.Fallen, tumble > 0.3 ? 1 : 0, dt * (tumble > 0.3 ? 5 : 2.6f));
                s.Lift = Mathf.MoveToward(s.Lift, TravelIds.IsSkis(gear) ? (float)Core.Content.Skimming.Rides(_world, f.Current) : 0, dt * 2.5f);
                double slope = TravelIds.IsSkis(gear) ? Core.Content.Skimming.Slope(_world, f.Current, s.Way) : 0;
                s.Pitch += (SkimView.Tilt(slope, s.Fallen) - s.Pitch) * Math.Min(1, 6 * dt);
                bool poles = f.Main.Shown == TravelIds.Poles;
                view = new SkimView(new SkimState(gear, s.Speed, s.Turn, s.Stride, s.Push, s.Brake, s.Fallen, poles && TravelIds.IsSkis(gear)), s.Way, s.Lift, s.Pitch, poles || f.Main.Shown == 0 && f.Off.Shown == 0);
            }
            bool free = view.HandsFree || view.State.Fallen > 0.35f;
            if (!f.Skims || f.Main.Rest != free) f.Main.Rest = f.Off.Rest = free;
            f.Skims = true;
            f.Node.Position = _renderer.ToLocal(DeckOf?.Invoke(f.Current) ?? f.Current);
            f.Node.Rotation = Vector3.Zero;
            view.Place(f.Body, Vector3.Zero);
            f.Label.Position = new Vector3(0, 2.16f + view.Lift - 0.9f * view.State.Fallen, 0);
            f.Ski(view);
            if (!free)
            {
                f.Main.Lift(delta);
                f.Off.Lift(delta);
            }
            return true;
        }

        private static bool NoSkis(Figure f, bool keep = false)
        {
            if (!keep) f.Skis = null;
            if (!f.Skims) return false;
            f.Skims = false;
            f.Main.Rest = f.Off.Rest = f.Lying;
            f.Body.Transform = Transform3D.Identity;
            return false;
        }

        /// <summary>Was an der Bewegung eines Mitspielers abzulesen ist.</summary>
        private sealed class SkiTrail
        {
            public ushort Gear;
            public double Speed, Since;
            public float Way, Turn, Gain, Push, Brake, Stride, Fallen, Lift, Pitch;
            public bool Runs;
        }

        private sealed partial class Figure
        {
            /// <summary>Steht im Korb eines Ballons.</summary>
            public bool Flies { get; set; }

            /// <summary>Gleitet gerade auf Ski oder Kufen.</summary>
            public bool Skims { get; set; }
            public SkiTrail? Skis { get; set; }

            public void StandAloft(SeatPose pose) => _model.PoseAloft(pose);
            public void Ski(in SkimView v) => _model.PoseSkim(v.State, v.HandsFree);
        }
    }
}
