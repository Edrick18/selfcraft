using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

// Paket Spans auf der Spielseite: Brücken, Seilbahn und Wurfhaken bedienen, am Seil hängen, in der Gondel sitzen; gezeichnet wird in game/world/SpanRenderer.cs
namespace Selfcraft.Game
{
    public partial class GameSession
    {
        public SpanRenderer SpanView { get; private set; } = null!;

        private readonly Dictionary<int, (Vec3d At, double Way)> _bridgeWalk = new();

        /// <summary>Nach so viel Weg (Blöcke) knarrt eine Hängebrücke unter einem.</summary>
        private const double CreakEvery = 2.6;

        private void ConnectSpans()
        {
            AddChild(SpanView = new SpanRenderer(_client, _renderer, _rotors)
            {
                Riders = TrolleyRiders,
                Hand = id => id != _client.PlayerId ? _others.HandAt(id) : (_player.SeenFromOutside ? _mirror.HandAt(id) : null) ?? _player.LineHand,
                Aim = () => _player.Target?.Block,
            });
            _ambient.Sources.Add(() => SpanView.Running);
            _player.Heard += sound => _audio.PlayOwn(sound);
            _others.Throws = _mirror.Throws = id => _client.IsThrowing(id);
            _others.DeckOf = at => _client.OnElevator(at) + _client.SwayAt(at);
            _mirror.DeckOf = at => at + _client.SwayAt(at);
            _others.GondolaOf = _mirror.GondolaOf = id => _client.CarSeatOf(id) is var (car, line, seat)
                ? (car.Seat(line, car.D, seat), (float)(CableCar.Yaw(line, car.D) + (seat == 0 ? 0 : Math.PI))) : null;
        }

        private IEnumerable<(Cable Cable, double T, double Speed)> TrolleyRiders()
        {
            if (_player.Body.Ride is { } ride) yield return (ride.Cable, ride.T, ride.Speed);
            foreach (var other in _others.OnTrolley) yield return other;
        }

        /// <summary>Alles Gespannte ein Bild weiter, ehe sich der Spieler bewegt.</summary>
        private void GlideSpans(double delta)
        {
            if (_client.World.Spans.Version == 0 && _client.HookFlights.Count == 0) return;
            _client.GlideSpans(Math.Min(delta, 0.1), Walkers());
            _player.SteerGondola();
            if (_client.World.Spans.Bridges.Count == 0) return;
            foreach (var (who, feet, _) in Walkers())
            {
                if (who < 0 || _client.World.Spans.BridgeUnder(feet, 0.2) is not var (bridge, _)) { _bridgeWalk.Remove(who); continue; }
                var (was, way) = _bridgeWalk.TryGetValue(who, out var known) ? known : (feet, CreakEvery / 2);
                double step = ((feet - was) with { Y = 0 }).Length;
                if (step < 2) way += step;
                if (way >= CreakEvery)
                {
                    way = 0;
                    _audio.Play(Sound.SpanCreak, feet, bridge.Make == 2 ? 0.4f : 0.75f, bridge.Make == 1 ? 1.15f : 1);
                }
                _bridgeWalk[who] = (feet, way);
            }
        }

        /// <summary>Alle, die eine Hängebrücke spüren kann: Spieler mit ihrer Kennung, Tiere und Karren mit der negativen ihren.</summary>
        private IEnumerable<(int Who, Vec3d Feet, double Weight)> Walkers()
        {
            if (!_client.IsDead && !_client.Spectator) yield return (_client.PlayerId, _player.WorldPosition, 1);
            foreach (var (id, at) in _others.Standing) yield return (id, at, 1);
            if (_client.World.Spans.Bridges.Count == 0) yield break;
            foreach (var (id, e) in _client.Entities)
                if (e.Kind != EntityKind.Item && !_client.Boats.ContainsKey(id)) yield return (-1 - id, e.Position, e.Kind == EntityKind.Cart ? 1.5 : Creatures.TryGet(e.Kind) is { } def ? Math.Clamp(def.HalfWidth * 2.4, 0.2, 2) : 0.2);
        }

        /// <summary>Was die Anzeige oben zum angeschauten Gespannten sagt.</summary>
        private (ushort Item, string Name, string State) SpanLine(SpanAim aim)
        {
            var spans = _client.World.Spans;
            switch (aim.Sort)
            {
                case SpanSort.Bridge when spans.Bridge(aim.Id) is { } b:
                    int gaps = b.Planks.AsSpan().Count((byte)0);
                    return (SpanIds.RopeItem(b.Make), "Hängebrücke", gaps == 0 ? $"{b.Length} Blöcke lang" : gaps == 1 ? $"{b.Length} Blöcke lang · 1 Brett fehlt" : $"{b.Length} Blöcke lang · {gaps} Bretter fehlen");
                case SpanSort.Flap when spans.Flap(aim.Id) is { } f:
                    return (SpanIds.Hinge, "Zugbrücke", !f.Connected ? "Ketten fehlen" : f.Speed > 0 ? "Hebt sich" : f.Speed < 0 ? "Senkt sich" : f.Angle <= 0 ? "Gesenkt" : f.Angle >= Drawbridge.Upright ? "Gehoben" : "Halb offen");
                case SpanSort.Cable when spans.CableOf(aim.Id) is { } c:
                    return (SpanIds.RopeItem(c.Make), "Tragseil", $"{c.Length:0} Blöcke lang");
                case SpanSort.Hook: return (SpanIds.Grapple, ItemRegistry.Get(SpanIds.Grapple).Name, "");
                case SpanSort.Car when spans.Car(aim.Id) is { } car:
                    bool basket = car.Kind == CarKind.Basket;
                    ushort item = basket ? SpanIds.Basket : SpanIds.Gondola;
                    int full = 0;
                    foreach (var cargo in car.Cargo) if (!cargo.IsEmpty) full++;
                    return (item, ItemRegistry.Get(item).Name, !basket ? "" : full == 0 ? "Leer" : $"{full} von {CableCar.Slots} Plätzen belegt");
            }
            return (0, "", "");
        }

        /// <summary>Was die rechte Taste hier tut, wenn es mit diesem Paket zu tun hat; sonst null.</summary>
        private string? SpanHint(ItemStack held)
        {
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (_player.InGondola) return "fahren, mit Umschalt aussteigen";
            if (_player.Body.Ride is not null) return null;
            if (_player.AimedSpan is { } aim)
                switch (aim.Sort)
                {
                    case SpanSort.Bridge when Crowbars.Is(held.Id): return sneak ? "Brücke abbauen" : "Brett herausnehmen";
                    case SpanSort.Bridge when SpanIds.PlankWood(held.Id) >= 0: return sneak ? "alle fehlenden Bretter legen" : "Brett legen";
                    case SpanSort.Flap when Crowbars.Is(held.Id): return "äußerste Reihe abnehmen";
                    case SpanSort.Flap when SpanIds.PlankWood(held.Id) >= 0: return "Klappe verlängern";
                    case SpanSort.Cable when Crowbars.Is(held.Id): return "Seil abnehmen";
                    case SpanSort.Hook when sneak: return "Haken einholen";
                    case SpanSort.Car when sneak && held.IsEmpty: return "abnehmen";
                    case SpanSort.Car: return _client.World.Spans.Car(aim.Id)?.Kind == CarKind.Gondola ? "einsteigen" : held.IsEmpty ? "herausnehmen" : "hineinlegen";
                }
            if (held.Id == SpanIds.Trolley && _player.CableToGrab() is not null) return "einhängen";
            if (held.Id == SpanIds.Grapple) return "werfen";
            if (_player.Target is not { } hit) return null;
            ushort block = _client.World.GetBlock(hit.Block);
            if (_player.Ties(held, block)) return _client.SpanStart is null ? "festmachen" : "spannen";
            if (SpanIds.IsWinch(block)) return "kurbeln (halten)";
            if (SpanIds.IsHinge(block) && SpanIds.PlankWood(held.Id) >= 0) return "Klappe anbauen";
            if (SpanIds.IsStation(block)) return held.Id is SpanIds.Gondola or SpanIds.Basket ? "Fahrzeug anhängen" : "rufen oder losschicken";
            return null;
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>So sitzt man auf der Bank der Gondel (<see cref="Core.Meshing.Models.GondolaCar"/>).</summary>
        public static readonly SeatDef GondolaSeat = new(5.7f, 0, 1);

        /// <summary>So weit über und neben den Augen greift man mit der Laufrolle nach einem Seil (Blöcke).</summary>
        private const double TrolleyReach = 2.3;

        private bool _cranking, _carSneak;
        private int _carId;
        private double _carYaw;
        private (ulong Frame, SpanAim? Aim) _spanAim = (ulong.MaxValue, null);

        /// <summary>Sitzt der Spieler gerade in einer Gondel?</summary>
        public bool InGondola => _carId != 0;

        /// <summary>Brücke, Klappe, Seil, Fahrzeug oder Haken im Blick, wenn nichts davor ist.</summary>
        public SpanAim? AimedSpan
        {
            get
            {
                if (_client.World.Spans.Version == 0 || InGondola) return null;
                ulong frame = Engine.GetProcessFrames();
                if (_spanAim.Frame == frame) return _spanAim.Aim;
                // die Brücke steht im Bild um das Schwanken versetzt, ihre Körper nicht
                var aim = TargetCreature is not null ? null : _client.AimSpans(AimEye - _client.SwayAt(_body.Position), AimLook, Math.Min(Reach, Target?.Distance ?? Reach));
                _spanAim = (frame, aim);
                return aim;
            }
        }

        /// <summary>Ließe sich das in der Hand an diesem Block festmachen?</summary>
        public bool Ties(ItemStack held, ushort block)
        {
            int make = held.IsEmpty ? -1 : SpanIds.RopeMake(held.Id);
            return make >= 0 && (SpanIds.IsPost(block) || make != 1 && SpanIds.HoldsCable(block) || make == 1 && (SpanIds.IsWinch(block) || SpanIds.IsHinge(block)));
        }

        /// <summary>Das Tragseil, in das sich die Laufrolle hier einhängen lässt.</summary>
        public (Cable Cable, double T)? CableToGrab() => _client.World.Spans.Cables.Count == 0 ? null : _client.World.Spans.CableInReach(_body.Position + new Vec3d(0, CableRide.Hang - 0.3, 0), TrolleyReach);

        private bool SpansClick(ItemStack held, int? creature, RayHit? hit)
        {
            bool sneak = KeyMap.Held(GameAction.Sneak);
            bool Once()
            {
                _placeTimer = 1e9; // einmal je Klick
                return true;
            }
            if (InGondola)
            {
                _client.SpanDo(SpanAct.SendCar, _carId);
                return Once();
            }
            if (creature is not null) return false;
            if (held.Id == SpanIds.Trolley)
            {
                if (_body.Ride is not null) return Once();
                if (CableToGrab() is not var (cable, t) || !_body.HangOn(_client.World, cable, t)) return false;
                Heard?.Invoke(Sound.TrolleyCatch);
                return Once();
            }
            if (AimedSpan is { } aim && ClickSpan(aim, held, sneak)) return Once();
            if (held.Id == SpanIds.Grapple)
            {
                if (!sneak && hit is { } before && BlockRegistry.Get(_client.World.GetBlock(before.Block)).Interactable) return false; // Tür, Truhe wie immer
                _client.SpanDo(SpanAct.Throw, look: AimLook);
                return Once();
            }
            if (hit is not { } h) return false;
            ushort block = _client.World.GetBlock(h.Block);
            if (Ties(held, block)) _client.SpanDo(SpanAct.Tie, pos: h.Block);
            else if (sneak) return false;
            else if (SpanIds.IsWinch(block))
            {
                _client.SpanDo(SpanAct.Crank, pos: h.Block, value: _cranking ? 0 : 1);
                _cranking = true;
                _placeTimer = 0.3; // gehalten wird weitergekurbelt
                return true;
            }
            else if (SpanIds.IsHinge(block) && SpanIds.PlankWood(held.Id) >= 0) _client.SpanDo(SpanAct.ExtendFlap, pos: h.Block, value: -1);
            else if (SpanIds.IsStation(block)) _client.SpanDo(held.Id is SpanIds.Gondola or SpanIds.Basket ? SpanAct.HangCar : SpanAct.SendCar, pos: h.Block);
            else return false;
            return Once();
        }

        private bool ClickSpan(SpanAim aim, ItemStack held, bool sneak)
        {
            bool crowbar = Crowbars.Is(held.Id);
            int wood = held.IsEmpty ? -1 : SpanIds.PlankWood(held.Id);
            switch (aim.Sort)
            {
                case SpanSort.Bridge when crowbar: _client.SpanDo(sneak ? SpanAct.TakeBridge : SpanAct.PryPlank, aim.Id, value: aim.Cell); return true;
                case SpanSort.Bridge when wood >= 0: _client.SpanDo(sneak ? SpanAct.FillPlanks : SpanAct.LayPlank, aim.Id, value: aim.Cell); return true;
                case SpanSort.Flap when crowbar: _client.SpanDo(SpanAct.PryFlap, aim.Id, value: aim.Cell); return true;
                case SpanSort.Flap when wood >= 0 && _client.World.Spans.Flap(aim.Id) is { } flap:
                    _client.SpanDo(SpanAct.ExtendFlap, pos: flap.Hinge, value: aim.Cell);
                    return true;
                case SpanSort.Cable when crowbar: _client.SpanDo(SpanAct.TakeCable, aim.Id); return true;
                case SpanSort.Hook when sneak: _client.SpanDo(SpanAct.TakeHook, aim.Id); return true;
                case SpanSort.Car:
                    _client.SpanDo(sneak && held.IsEmpty ? SpanAct.TakeCar : _client.World.Spans.Car(aim.Id)?.Kind == CarKind.Gondola ? SpanAct.Board : SpanAct.Load, aim.Id);
                    return true;
            }
            return false;
        }

        // ---------------- Mitfahren ----------------

        /// <summary>Vor der Bewegung: Tasten für die Gondel; losgelassen hört auch das Kurbeln auf.</summary>
        public void SteerGondola()
        {
            if (!KeyMap.Held(GameAction.Use)) _cranking = false;
            if (_client.CarSeatOf(_client.PlayerId) is not var (car, line, seat))
            {
                if (_carId == 0) return;
                _carId = 0;
                _stepOver = Vector3.Inf;
                return;
            }
            double yaw = CableCar.Yaw(line, car.D);
            bool sneak = KeyMap.Held(GameAction.Sneak) && ControlsActive && MouseSteers;
            if (_carId != car.Id)
            {
                // eben eingestiegen: Was noch gedrückt ist, zählt erst nach dem Loslassen; der Blick geht zur anderen Bank
                (_carId, _carYaw, _carSneak, _stepOver) = (car.Id, yaw, true, Vector3.Inf);
                _body.Yaw += Math.IEEERemainder(yaw + (seat == 0 ? 0 : Math.PI) - _body.Yaw, Math.Tau);
                _body.LetGo();
            }
            if (sneak && !_carSneak) _client.SpanDo(SpanAct.Leave);
            _carSneak = sneak;
        }

        /// <summary>In der Gondel bestimmt der Platz, wo der Spieler ist. Vor <see cref="SitInBoat"/> aufrufen, dort gleitet der Blick hinüber.</summary>
        private bool RideGondola()
        {
            if (!InGondola || _client.CarSeatOf(_client.PlayerId) is not var (car, line, seat)) return false;
            double yaw = CableCar.Yaw(line, car.D);
            _body.Yaw += Math.IEEERemainder(yaw - _carYaw, Math.Tau);
            _carYaw = yaw;
            _body.Position = car.Seat(line, car.D, seat);
            _body.Velocity = Vec3d.Zero;
            return true;
        }

        private bool ShowInGondola()
        {
            if (!InGondola || _client.CarSeatOf(_client.PlayerId) is not var (car, line, seat)) return false;
            var own = OwnFigure();
            own.Visible = true;
            own.Transform = new Transform3D(new Basis(Vector3.Up, (float)(CableCar.Yaw(line, car.D) + (seat == 0 ? 0 : Math.PI))), _renderer.ToLocal(_body.Position));
            own.Sunk = OwnTrunk;
            own.PoseChair(GondolaSeat, handsFree: false);
            own.SetBrightness(_heldBright);
            own.ShoulderRight.Visible = own.ShoulderLeft.Visible = false;
            return true;
        }

        /// <summary>An der Laufrolle: beide Hände oben am Griff, was in der Hand war, ist die Rolle selbst.</summary>
        private bool ShowOnTrolley()
        {
            if (_body.Ride is not { } ride) return false;
            var own = OwnFigure();
            own.Visible = true;
            own.Transform = new Transform3D(new Basis(Vector3.Up, (float)_body.Yaw), _renderer.ToLocal(_body.Position));
            own.Sunk = OwnTrunk;
            own.PoseCrow(0);
            var (right, left) = TrolleyGrip(ride.Cable, ride.T, _body.Position, (float)_body.Yaw);
            own.Grasp(right, left);
            own.SetBrightness(_heldBright);
            own.ShoulderRight.Visible = own.ShoulderLeft.Visible = true;
            _shoulder.Visible = _offShoulder.Visible = false;
            return true;
        }

        /// <summary>Wo die Hände am Griff der Laufrolle liegen, von den Füßen aus und im Rahmen der Figur.</summary>
        public static (Vector3 Right, Vector3 Left) TrolleyGrip(Cable cable, double t, Vec3d feet, float yaw)
        {
            const double apart = 0.24, down = 6.2 / 16;
            var way = ((cable.B.At - cable.A.At) with { Y = 0 }).Normalized();
            var at = cable.Point(t) - feet - new Vec3d(0, down, 0);
            var inverse = new Basis(Vector3.Up, -yaw);
            Vector3 a = inverse * new Vector3((float)(at.X - way.Z * apart), (float)at.Y, (float)(at.Z + way.X * apart)), b = inverse * new Vector3((float)(at.X + way.Z * apart), (float)at.Y, (float)(at.Z - way.X * apart));
            return a.X >= b.X ? (a, b) : (b, a);
        }

        /// <summary>Um so viel schwankt, worauf man steht; Kamera und Blick gehen mit.</summary>
        private Vec3d Sways => _client.SwayAt(_body.Position);

        /// <summary>Ein eigener Klang ohne Ort.</summary>
        public event Action<Sound>? Heard;
    }

    public partial class RemotePlayers
    {
        /// <summary>Hat dieser Spieler gerade einen Wurfhaken in der Luft? Dann streckt er den Arm ihm nach.</summary>
        public Func<int, bool>? Throws { get; set; }

        /// <summary>Platz eines Spielers in einer Gondel: Füße und Blick, oder null.</summary>
        public Func<int, (Vec3d Feet, float Yaw)?>? GondolaOf { get; set; }

        /// <summary>Alle Figuren, die mit der Laufrolle an einem Seil hängen: Seil, Stelle und Tempo.</summary>
        public IEnumerable<(Cable Cable, double T, double Speed)> OnTrolley
        {
            get
            {
                foreach (var f in _figures.Values)
                    if (f.Trolley is { } at) yield return at;
            }
        }

        /// <summary>Alle, die auf ihren Füßen sind.</summary>
        public IEnumerable<(int Id, Vec3d At)> Standing
        {
            get
            {
                foreach (var (id, f) in _figures)
                    if (!_hidden.Contains(id) && !f.Lying && f.Trolley is null) yield return (id, f.Current);
            }
        }

        private bool PlaceInGondola(int id, Figure f, double delta)
        {
            if (f.Lying || GondolaOf?.Invoke(id) is not var (feet, yaw)) return false;
            f.Current = feet;
            f.Node.Position = _renderer.ToLocal(feet);
            f.Node.Rotation = Vector3.Zero;
            f.Body.Rotation = new Vector3(0, yaw, 0);
            f.Label.Position = new Vector3(0, 2.16f - SitMotion.EyeDrop(PlayerController.GondolaSeat), 0);
            bool free = f.Main.Shown == 0 && f.Off.Shown == 0;
            f.Sit(PlayerController.GondolaSeat, free);
            if (!free) RestArms(f, delta);
            return true;
        }

        private bool PlaceOnTrolley(Figure f, double delta)
        {
            if (f.Lying || f.Main.Shown != SpanIds.Trolley || _world.Spans.Cables.Count == 0 || _world.Spans.CableAbove(f.Target, 0.6) is null)
            {
                if (f.Trolley is null) return false;
                f.Trolley = null;
                f.Main.Rest = f.Off.Rest = false;
                f.LetGo();
                return false;
            }
            var before = f.Current;
            f.Current = Exact ? f.Target : f.Current + (f.Target - f.Current) * f.Gliding.Step(f.Target, f.Yaw, delta);
            if (_world.Spans.CableAbove(f.Current, 1.5) is not var (cable, t)) return false;
            if (f.Trolley is null) f.Main.Rest = f.Off.Rest = true;
            f.Trolley = (cable, t, Exact ? 0 : (f.Current - before).Length / Math.Max(delta, 1e-4));
            f.Main.Item.Visible = f.Off.Item.Visible = false;
            f.Node.Position = _renderer.ToLocal(f.Current);
            f.Node.Rotation = Vector3.Zero;
            f.Body.Rotation = new Vector3(0, f.Yaw, 0);
            f.Label.Position = new Vector3(0, 2.5f, 0);
            f.SitInCrow(0);
            var (right, left) = PlayerController.TrolleyGrip(cable, t, f.Current, f.Yaw);
            f.Grasp(right, left);
            return true;
        }

        private sealed partial class Figure
        {
            /// <summary>Hängt an der Laufrolle: Seil, Stelle und Tempo.</summary>
            public (Cable Cable, double T, double Speed)? Trolley { get; set; }
        }
    }
}
