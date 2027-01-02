using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

// Paket Kiln (37): die Spielseite von Töpferscheibe und Glasbläserei. Gezeichnet wird in game/world/KilnRenderer.cs, das Fenster der Formen steht in Kiln.Window.cs.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private KilnWindow _kilnWindow = null!;

        /// <summary>Für den Probelauf.</summary>
        public KilnWindow KilnWindow => _kilnWindow;
        public KilnRenderer Kilns { get; private set; } = null!;

        private void ConnectKiln()
        {
            AddChild(Kilns = new KilnRenderer(_client, _renderer, _rotors));
            _watch.Add(KilnRenderer.Wants, Kilns.Refresh);
            AddChild(_kilnWindow = new KilnWindow(_client));
            _kilnWindow.Closed += RecaptureAfterWindows;
            _kilnWindow.Chosen += (wheel, form) => _client.SendContent(wheel is { } at ? new WheelFormMsg(at, (byte)form) : new PipeFormMsg((byte)form));
            _player.WheelWanted += at => OpenStudio(() => _kilnWindow.OpenWheel(at));
            _player.PipeFormsWanted += OpenPipeForms;
        }

        public void OpenPipeForms() => OpenStudio(_kilnWindow.OpenPipe);

        /// <summary>Was Töpferscheibe, Ofen oder Platte gerade tut.</summary>
        private string KilnLine(BlockPos at, ushort block) => !KilnIds.IsWorks(block) ? "" : KilnLines.Line(block, _client.Displays.GetValueOrDefault(KilnIds.Main(at, block)));

        /// <summary>Die Scheibe, auf deren hohem Gefäß das Fadenkreuz steht, obwohl ihr Block darunter nicht im Blick ist.</summary>
        private bool LooksAtThrownClay()
        {
            if (_player.AimedWheel() is not { } wheel || _player.Target is { } t && t.Block == wheel) return false;
            _hud.SetLookAt(BlockRegistry.Get(_client.World.GetBlock(wheel)).Name, BlockMaterials.Icon(KilnIds.ItemOf(_client.World.GetBlock(wheel))), state: KilnLine(wheel, _client.World.GetBlock(wheel)));
            return true;
        }

        /// <summary>Tastenhinweis an Scheibe, Öfen, Platte und mit der Pfeife; null: nichts davon.</summary>
        private string? KilnHint()
        {
            if (_player.TargetCreature is not null) return null;
            var held = _client.Inventory.SelectedStack;
            var at = _player.AimedWheel() ?? _player.Target?.Block;
            ushort block = at is { } p ? _client.World.GetBlock(p) : BlockIds.Air;
            if (KilnIds.IsPipe(held.Id))
            {
                if (!KilnIds.IsWorks(block) && !KilnIds.IsMold(block)) return BlockRegistry.Get(block).Interactable ? null : KilnLines.PipeHint(held, BlockIds.Air) is { Length: > 0 } free ? free : null;
                return KilnLines.PipeHint(held, block);
            }
            return at is { } pos ? KilnLines.Hint(block, held, _client.Displays.GetValueOrDefault(KilnIds.Main(pos, block)), KeyMap.Held(GameAction.Sneak)) : null;
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Mit Ton in der Hand an eine freie Töpferscheibe: die Formen zeigen.</summary>
        public event Action<BlockPos>? WheelWanted;

        /// <summary>F mit der leeren Glasmacherpfeife: was daraus werden soll.</summary>
        public event Action? PipeFormsWanted;

        // ---------------- Töpferscheibe ----------------

        private WheelView? WheelAt(BlockPos pos) => PotteryWheel.View(_client.Displays.GetValueOrDefault(pos));

        /// <summary>Die Scheibe im Blick, auch wenn das Fadenkreuz auf dem Ton darüber steht: Der ragt aus ihrem Block heraus.</summary>
        public BlockPos? AimedWheel()
        {
            if (TargetCreature is not null) return null;
            if (Target is { } t && KilnIds.IsWheel(_client.World.GetBlock(t.Block))) return t.Block;
            double far = Math.Min(Reach, Target?.Distance ?? Reach);
            for (double d = 0.2; d <= far; d += 0.06)
            {
                var at = AimEye + AimLook * d;
                var cell = at.ToBlockPos();
                for (int down = 0; down < 2; down++)
                {
                    var pos = cell.Offset(0, -down, 0);
                    if (!KilnIds.IsWheel(_client.World.GetBlock(pos)) || WheelAt(pos) is not { } v) continue;
                    var form = PotteryWheel.Forms[v.Form];
                    double x = (at.X - pos.X - 0.5) * 16, z = (at.Z - pos.Z - 0.5) * 16, y = (at.Y - pos.Y) * 16 - PotteryWheel.HeadTop;
                    if (x * x + z * z <= (form.Widest + 2.5) * (form.Widest + 2.5) && y >= -2 && y <= PotteryWheel.HeightAt(form, v.Phase, v.Progress) + 3) return pos;
                }
            }
            return null;
        }

        /// <summary>Scheibe mit Ton darauf, an der es noch etwas zu tun gibt; mit leerer Hand oder mit Ton.</summary>
        private bool AimingAtWheel(out BlockPos pos)
        {
            pos = default;
            ushort held = _client.Inventory.SelectedStack.Id;
            if (held != 0 && !Workpieces.IsClay(Workpieces.KindFor(held)) || KeyMap.Held(GameAction.Sneak)) return false;
            if (AimedWheel() is not { } at || WheelAt(at) is not { Phase: not WheelPhase.Done }) return false;
            pos = at;
            return true;
        }

        /// <summary>Wie weit das Stück auf der Scheibe ist, an der gerade gearbeitet wird, oder der Handgriff an der Pfeife (0 bis 1).</summary>
        public double KilnProgress => _glassProgress > 0 ? _glassProgress : GrindingAt is { } at && KilnIds.IsWheel(_client.World.GetBlock(at)) && WheelAt(at) is { } v ? v.Progress : 0;

        /// <summary>Rechtsklick auf Gerät, Gefäß auf der Scheibe oder mit der Pfeife: einmal je Druck.</summary>
        private bool KilnClick(ItemStack held, int? creature, RayHit? hit)
        {
            if (creature is not null) return false;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            void Use(BlockPos at)
            {
                _client.UseBlock(at, sneak: sneak);
                _placeTimer = 1e9;
            }
            if (AimedWheel() is { } wheel)
            {
                bool clay = Workpieces.IsClay(Workpieces.KindFor(held.Id));
                if (sneak && !held.IsEmpty) return false; // daran bauen
                if (WheelAt(wheel) is { } v)
                {
                    if (v.Phase == WheelPhase.Done || sneak) Use(wheel);
                    return v.Phase == WheelPhase.Done || sneak || clay || held.IsEmpty; // gedreht wird mit gehaltener Taste
                }
                if (!clay) return false;
                WheelWanted?.Invoke(wheel);
                _placeTimer = 1e9;
                return true;
            }
            ushort block = hit is { } aimed ? _client.World.GetBlock(aimed.Block) : BlockIds.Air;
            if (KilnIds.IsPipe(held.Id)) return !BlockRegistry.Get(block).Interactable || KilnIds.IsWorks(block); // halten (HandleGlass)
            if (!KilnIds.IsWorks(block) || sneak && !held.IsEmpty) return false;
            if (!held.IsEmpty && string.IsNullOrEmpty(KilnLines.Hint(block, held, _client.Displays.GetValueOrDefault(KilnIds.Main(hit!.Value.Block, block)), sneak))) return false;
            Use(hit!.Value.Block);
            return true;
        }

        // ---------------- Glasmacherpfeife ----------------

        private (GlassStep Step, BlockPos? At)? _glassWork;
        private double _glassProgress;
        private bool _glassIdle;

        /// <summary>Der Handgriff, der gerade läuft, für Haltung und Probelauf.</summary>
        public GlassStep? GlassWorking => _glassWork?.Step;

        /// <summary>Der Block des Pakets, an dem die Pfeife etwas tut; null: frei in der Luft oder vor etwas Fremdem.</summary>
        private (bool Fits, BlockPos? At, ushort Block) PipeTarget()
        {
            if (TargetCreature is not null) return (false, null, 0);
            if (Target is not { } t) return (true, null, BlockIds.Air);
            ushort id = _client.World.GetBlock(t.Block);
            if (KilnIds.IsWorks(id) && !KilnIds.IsWheel(id) || KilnIds.IsMold(id)) return (true, t.Block, id);
            return (!BlockRegistry.Get(id).Interactable, null, BlockIds.Air);
        }

        /// <summary>Pfeife: rechte Taste halten. Beim Drücken und nach der Haltezeit geht je eine Nachricht an den Server, der Hitze, Glas und Zeit nachprüft.</summary>
        private void HandleGlass(double delta)
        {
            var pipe = _client.Inventory.SelectedStack;
            if (!KeyMap.Held(GameAction.Use) || !KilnIds.IsPipe(pipe.Id))
            {
                if (_glassWork is not null) _workBeat = 0;
                (_glassWork, _glassProgress, _glassIdle) = (null, 0, false);
                return;
            }
            if (_glassIdle) return;
            var (fits, at, block) = PipeTarget();
            if (!fits && _glassWork is null) return;
            var work = Glassworks.At(pipe, block);
            if (!fits || !work.Possible || !OvenReady(pipe, work.Step, at, block))
            {
                _client.SendContent(new GlassHandMsg(false, at)); // der Server sagt, woran es fehlt
                (_glassWork, _glassProgress, _glassIdle) = (null, 0, true);
                return;
            }
            if (_glassWork != (work.Step, at))
            {
                (_glassWork, _glassProgress) = ((work.Step, at), 0);
                _client.SendContent(new GlassHandMsg(false, at));
            }
            if (work.Step is GlassStep.Blow or GlassStep.Mold) Work(delta, Sound.Breath, _body.Position + new Vec3d(0, 1.5, 0), 1.3);
            _glassProgress += delta / work.Seconds;
            if (_glassProgress < 1) return;
            _client.SendContent(new GlassHandMsg(true, at));
            (_glassWork, _glassProgress, _glassIdle) = (null, 0, true); // jeder Handgriff ein neuer Druck
        }

        /// <summary>Was man dem Ofen ansieht: Ist er heiß, ist Glas darin, ist noch Platz? Sonst beginnt die Hand gar nicht erst.</summary>
        private bool OvenReady(ItemStack pipe, GlassStep step, BlockPos? at, ushort block)
        {
            if (step is not (GlassStep.Gather or GlassStep.Reheat or GlassStep.Done)) return true;
            if (at is not { } pos || Glassworks.View(_client.Displays.GetValueOrDefault(KilnIds.Main(pos, block))) is not { } v) return false;
            return step == GlassStep.Done ? v.Lit && v.Temperature >= Glassworks.LehrReady - 10 && Array.FindIndex(v.Slots, Glassworks.FirstPiece, s => s.IsEmpty) >= 0
                : v.Temperature >= Glassworks.WorkOven - 10 && (step == GlassStep.Reheat || v.Units > 0 && (pipe.Id == KilnIds.Pipe || pipe.Hue == v.Color));
        }

        /// <summary>Ab der Mitte des Handgriffs sieht man an der Pfeife schon, was er aus dem Glas macht.</summary>
        private ItemStack WorkedGlass(ItemStack held) =>
            _glassWork is { Step: GlassStep.Marver or GlassStep.Blow or GlassStep.Swing or GlassStep.Mold } w && _glassProgress > 0.5 && held.Id == KilnIds.LoadedPipe
                ? Glassworks.After(held, new GlassWork(w.Step, 1), w.At is { } at ? _client.World.GetBlock(at) : BlockIds.Air, held.Data, held.Hue) : held;

        /// <summary>F mit der leeren Pfeife.</summary>
        private bool AskPipeForm()
        {
            if (_client.Inventory.SelectedStack.Id != KilnIds.Pipe || ShelfAim is not null) return false; // vor dem Regal dreht die Taste sie (PlayerController.ShelfSpace.cs)
            PipeFormsWanted?.Invoke();
            return true;
        }

        // ---------------- Haltung der Hände ----------------

        private double _kilnPose, _kilnClock;
        private (Vector3 Mouth, Vector3 Way, float Roll, Vector3 Right, Vector3 Left, bool Pipe) _kilnLast;
        private bool _kilnHands;

        /// <summary>Für den Probelauf: diesen Handgriff zeigen, auch ohne gedrückte Taste.</summary>
        public GlassStep? GlassPoseForTest { get; set; }

        private static readonly Vector3 PipeMouthAt = new(Models.PipeMouthX / 16 - 0.5f, Models.PipeMouthX / 16 - 0.5f, 0);
        private static readonly Vector3 PipeAlong = new Vector3(1, 1, 0).Normalized();
        private const float PipeLong = Models.PipeLength / 16;

        /// <summary>Netz der Pfeife so legen, dass ihr Mundstück bei <paramref name="mouth"/> liegt und sie nach <paramref name="way"/> zeigt; im Rahmen der Kamera.</summary>
        private static Transform3D PipeLaid(Vector3 mouth, Vector3 way, float roll, float size)
        {
            way = way.Normalized();
            var side = (Math.Abs(way.Y) > 0.95f ? Vector3.Back : Vector3.Up).Cross(way).Normalized();
            var to = new Basis(way, side, way.Cross(side).Normalized()) * new Basis(Vector3.Right, roll);
            var from = new Basis(PipeAlong, new Vector3(-1, 1, 0).Normalized(), Vector3.Back);
            var basis = (to * from.Transposed()).Scaled(new Vector3(size, size, size));
            return new Transform3D(basis, mouth - basis * PipeMouthAt);
        }

        /// <summary>In Ruhe: an der Holzhülse gefasst, das Glas schräg nach vorn oben zur Mitte, damit man es sieht.</summary>
        private static Transform3D PipeHold(Transform3D wristRest, float side)
        {
            const float size = 0.66f;
            var fist = wristRest * new Vector3(0, -0.005f, -0.04f);
            var way = new Vector3(-0.2f * side, 0.42f, -0.55f).Normalized();
            return wristRest.AffineInverse() * PipeLaid(fist - way * (size * 5 / 16f), way, 0, size);
        }

        private Vector3 InHands(Vec3d world) => _hands.GlobalTransform.AffineInverse() * _renderer.ToLocal(world);

        /// <summary>Punkt am Gerät (Pixel, von vorn gesehen), gedreht wie es steht.</summary>
        private static Vec3d Spot(BlockPos at, ushort block, float x, float y, float z)
        {
            (x, z) = Anvils.Turn(Facings.Of(block), x, z);
            return new Vec3d(at.X + x / 16, at.Y + y / 16, at.Z + z / 16);
        }

        private const float ArmLong = 0.5f; // Schulter bis Faust
        private static readonly Vector3 PipeHip = new(0.24f, -0.3f, -0.36f);

        /// <summary>Wohin Mundstück und Pfeife beim Handgriff zeigen.</summary>
        private (Vector3 Mouth, Vector3 Way, float Roll) PipePose(GlassStep step, BlockPos? at, ushort block)
        {
            float t = (float)_kilnClock;
            (Vector3, Vector3, float) To(Vector3 tip, float roll, Vector3? from = null)
            {
                var way = (tip - (from ?? PipeHip)).Normalized();
                return (tip - way * PipeLong, way, roll);
            }
            switch (step)
            {
                case GlassStep.Gather or GlassStep.Reheat when at is { } p: // ins Arbeitsloch, die Pfeife dreht sich ständig
                {
                    var main = KilnIds.Main(p, block);
                    float dip = step == GlassStep.Gather ? 0.5f + 0.5f * Mathf.Sin(t * 1.9f) : 0.4f;
                    return To(InHands(Spot(main, block, 8 + Mathf.Sin(t * 1.3f) * 0.5f, 21.2f - dip * 1.1f, 11.5f - dip * 2.5f)), t * 4.2f);
                }
                case GlassStep.Marver when at is { } p: // hin und her gerollt: so weit, wie das Glas dabei abrollt
                {
                    float roll = Mathf.Sin(t * 2.6f) * 3.2f;
                    return To(InHands(Spot(p, block, 8 + roll * 1.15f, 13.9f, 8)), -roll);
                }
                case GlassStep.Shear or GlassStep.Handle when at is { } p:
                    return To(InHands(Spot(p, block, 8, 15.5f, 9.5f)), t * (step == GlassStep.Shear ? 1.8f : 0.5f));
                case GlassStep.Mold when at is { } p: // senkrecht von oben hinein, am Mund
                {
                    var tip = InHands(Spot(p, block, 8, 13, 8));
                    return To(tip, Mathf.Sin(t * 2) * 0.7f, tip + (InHands(p.Center + new Vec3d(0, 3, 0)) - tip).Normalized() + new Vector3(0, 0, 0.25f));
                }
                case GlassStep.Done when at is { } p:
                    return To(InHands(Spot(p, block, 8, 8.5f, 13.5f - 3 * Mathf.Min(1, t))), 0);
                case GlassStep.Swing: // ein Pendel vor dem Körper
                {
                    float a = Mathf.Sin(t * 3.1f) * 0.62f;
                    return (new Vector3(0.02f, -0.12f, -0.32f), new Vector3(Mathf.Sin(a), 0.22f - 0.24f * Mathf.Cos(a), -0.9f), t * 0.6f);
                }
                default: // am Mund, schräg zur Seite, damit man das Glas wachsen sieht; beim Pusten zittert sie ein wenig
                    return (new Vector3(-0.05f, -0.09f, -0.24f), new Vector3(-0.5f + Mathf.Sin(t * 1.1f) * 0.02f, -0.02f + Mathf.Sin(t * 9) * 0.004f, -1), t * 1.4f);
            }
        }

        /// <summary>Beide Hände an Pfeife oder Ton; läuft nach allem anderen, was den Arm bewegt (<see cref="UpdateHeld"/>).</summary>
        private void PoseKiln(double delta)
        {
            ushort item = _client.Inventory.SelectedStack.Id;
            bool pipe = KilnIds.IsPipe(item) && (_glassWork is not null || GlassPoseForTest is not null);
            bool clay = !pipe && GrindingAt is { } at0 && KilnIds.IsWheel(_client.World.GetBlock(at0)) && WheelAt(at0) is not null;
            if (pipe || clay)
            {
                if (_kilnPose <= 0) _kilnClock = 0;
                _kilnClock += delta;
                if (pipe)
                {
                    var (_, at, block) = PipeTarget();
                    var (mouth, way, roll) = PipePose(GlassPoseForTest ?? _glassWork!.Value.Step, _glassWork is { } w ? w.At : at, block);
                    way = way.Normalized();
                    bool hangs = way.Y < -0.7f;
                    var under = at is null ? new Vector3(0, -0.07f, 0) : Vector3.Zero; // frei in der Luft tragen die Hände sie von unten, sonst ginge das Mundstück durch den Arm
                    _kilnLast = (mouth, way, roll, under + mouth + way * (PipeLong * (hangs ? 0.12f : 0.2f)), under + mouth + way * (PipeLong * (hangs ? 0.3f : 0.4f)), true);
                }
                else
                {
                    var at = GrindingAt!.Value;
                    var v = WheelAt(at)!.Value;
                    var form = PotteryWheel.Forms[v.Form];
                    var (y, r) = PotteryWheel.Ring(form, v.Phase, v.Progress);
                    var axis = InHands(new Vec3d(at.X + 0.5, at.Y + (PotteryWheel.HeadTop + (v.Phase == WheelPhase.Pull ? y : y * 0.6)) / 16 - 0.05, at.Z + 0.5));
                    float wide = MathF.Max(r, v.Phase == WheelPhase.Pull ? 1 : PotteryWheel.LumpRadius(form) * 0.8f) / 16 + 0.035f, sway = MathF.Sin((float)_kilnClock * 2.3f) * 0.006f;
                    // außen führt die eine Hand, die andere stützt gegenüber
                    _kilnLast = (default, default, 0, axis + new Vector3(wide, 0.01f + sway, 0.05f), axis + new Vector3(-wide, 0.02f - sway, 0.05f), false);
                }
            }
            bool on = (pipe || clay) && !_rig.Visible && SleepBlend < 0.01;
            _kilnPose = Mathf.MoveToward((float)_kilnPose, on ? 1f : 0f, (float)delta * 4.5f);
            if (_kilnPose <= 0 || _rig.Visible)
            {
                if (!_kilnHands) return;
                _kilnHands = false;
                _wrist.Scale = ((Node3D)_offHeld.GetParent()).Scale = Vector3.One;
                _shoulder.Basis = _shoulder.Basis.Orthonormalized();
                _offShoulder.Transform = OffShoulderRest;
                _offHeld.Visible = true;
                _offShoulder.Visible = ShowsOffHand;
                _held.Visible = _heldId != 0 && ItemRegistry.Exists(_heldId);
                if (_held.Visible) _held.Transform = HandTransform(_heldId, 1);
                return;
            }
            _kilnHands = true;
            float k = Mathf.SmoothStep(0, 1, (float)_kilnPose);
            ReachFor(_shoulder, _kilnLast.Right, 1, k);
            _wrist.Rotation = new Vector3(_wrist.Rotation.X * (1 - k), 0, 0);
            if (_offId == 0)
            {
                ReachFor(_offShoulder, _kilnLast.Left, -1, k);
                _offShoulder.Visible = true;
                _offHeld.Visible = false;
            }
            if (_kilnLast.Pipe && KilnIds.IsPipe(_heldId))
            {
                var wrist = (_shoulder.Transform * _wrist.Transform).AffineInverse();
                _held.Transform = HandTransform(_heldId, 1).InterpolateWith(wrist * PipeLaid(_kilnLast.Mouth, _kilnLast.Way, _kilnLast.Roll, 1), k);
            }
            else if (!_kilnLast.Pipe) _held.Visible = k < 0.4f && _heldId != 0 && ItemRegistry.Exists(_heldId); // der übrige Ton liegt derweil weg
        }

        /// <summary>Der Arm greift an diese Stelle (Rahmen der Kamera), zu <paramref name="k"/> Teilen.</summary>
        private void ReachFor(Node3D arm, Vector3 goal, int side, float k)
        {
            var from = arm.Transform;
            if (side < 0) from = OffShoulderRest.Translated(new Vector3(0, -0.45f, 0)); // ein freier linker Arm kommt von unten ins Bild
            goal += new Vector3(0, 0.035f, 0);
            var shoulder = new Vector3(side * 0.34f, -0.45f, 0.08f);
            var way = goal - shoulder;
            shoulder += way * (Mathf.Clamp(way.Length() - ArmLong, 0, 0.28f) / way.Length()); // erst beugt man sich vor, dann streckt sich der Arm
            var look = Basis.LookingAt(way, Vector3.Up);
            float longer = Mathf.Lerp(1, Mathf.Max(1, (goal - shoulder).Length() / ArmLong), k);
            var origin = goal - look * ((WristAt + new Vector3(0, -0.005f, -0.04f)) * new Vector3(1, 1, longer));
            arm.Transform = new Transform3D(new Basis(from.Basis.GetRotationQuaternion().Slerp(look.GetRotationQuaternion(), k)) * Basis.FromScale(new Vector3(1, 1, longer)), from.Origin.Lerp(origin, k));
            (side > 0 ? _wrist : (Node3D)_offHeld.GetParent()).Scale = new Vector3(1, 1, 1 / longer); // die Hand bleibt, wie sie ist
        }
    }
}
