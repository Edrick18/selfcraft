using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

// Die Spielseite der Haustiere (Content/Animals/Pets): Haltung, Halsband, Name, was sie im Maul tragen, das Fenster für den Namen und die Pfeife.

namespace Selfcraft.Game.World
{
    public sealed partial class EntityRenderer
    {
        private void ShowPets(Vector3 eye)
        {
            foreach (var (id, v) in _visuals)
                if (v.Animal is { } animal && v.IsAlive && _client.Entities.TryGetValue(id, out var e) && Pets.Is(e.Kind))
                {
                    animal.Wear(e.Pet, (v.Node.GlobalPosition - eye).Length(), _client.Guns);
                    v.Node.Position += Vector3.Down * animal.Settle(v.Current, _client.World);
                }
        }

        /// <summary>Für den Probelauf: das Gerüst dieses Tiers.</summary>
        internal AnimalRig? PetRig(int id) => _visuals.TryGetValue(id, out var v) ? v.Animal : null;
    }

    internal sealed partial class AnimalRig
    {
        private const float NameReach = 9;

        private static readonly Dictionary<(EntityKind, byte, byte, byte), AnimalMeshes.Entry> Collars = new();
        private static readonly Dictionary<(EntityKind, byte, byte), AnimalMeshes.Entry> Aged = new();

        private PetLook _pet;
        private PetPose _posture;
        private double _postured = 99;
        private float _happy;
        private readonly AnimalPose _lastPet = new(), _fromPet = new();
        private bool _blending;
        private MeshInstance3D? _collar;
        private byte _collarWorn;
        private bool _old;
        private BoneAttachment3D? _mouth;
        private ushort _carries;
        private ushort _seat;
        private bool _rests;
        private float _sinks, _settled;
        private Label3D? _name;

        /// <summary>Haltung, die gerade zu sehen ist (Probelauf).</summary>
        public PetPose Posture => _posture;

        /// <summary>Was der Server über dieses Haustier gemeldet hat: Halsband, graue Schnauze, Beute im Maul, Name.</summary>
        public void Wear(PetLook look, float distance, GunBook? guns)
        {
            _pet = look;
            byte collar = (look.Marks & PetMarks.Collar) != 0 ? (byte)(1 + look.Collar) : (byte)0;
            if (collar != _collarWorn)
            {
                _collarWorn = collar;
                _collar?.QueueFree();
                _collar = null;
                if (collar != 0)
                {
                    var key = (_who.Kind, _who.Variant, _who.Breed, look.Collar);
                    if (!Collars.TryGetValue(key, out var band)) Collars[key] = band = AnimalMeshes.Build(AnimalFigures.PetCollar(_who.Kind, _who.Variant, _who.Breed, look.Collar));
                    _collar = Dress(band);
                }
            }
            bool old = (look.Marks & PetMarks.Old) != 0;
            if (old != _old)
            {
                _old = old;
                var entry = _entry;
                if (old)
                {
                    var key = (_who.Kind, _who.Variant, _who.Breed);
                    if (!Aged.TryGetValue(key, out entry!)) Aged[key] = entry = AnimalMeshes.Build(AnimalFigures.OldPet(_who.Kind, _who.Variant, _who.Breed));
                }
                (_mesh.Mesh, _mesh.Skin) = (entry.Mesh, entry.Skin);
            }
            if (look.Carries != _carries) Hold(look.Carries, guns);
            bool named = !string.IsNullOrEmpty(look.Name) && distance < NameReach;
            if (named && _name is null)
            {
                _name = new Label3D
                {
                    AutoTranslateMode = Godot.Node.AutoTranslateModeEnum.Disabled, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize = 0.006f, FontSize = 32, OutlineSize = 8,
                };
                _skeleton.AddChild(_name);
            }
            if (_name is null) return;
            _name.Visible = named;
            if (!named) return;
            _name.Text = look.Name;
            _name.Position = new Vector3(0, (float)Breeds.Def(_who.Kind, _who.Breed).Height * (Livestock.IsYoung(_who.Variant) ? 0.62f : 1) + 0.28f, 0);
        }

        /// <summary>Ruht es oben auf einem Möbel, dessen Modell unter der Blockkante endet, sitzt es auf dem Modell statt darüber.</summary>
        public float Settle(Vec3d at, ChunkMap world)
        {
            _rests = _pet.Pose != PetPose.None && Math.Abs(at.Y - Math.Round(at.Y)) < 0.03;
            if (_rests && world.GetBlock((at - new Vec3d(0, 0.1, 0)).ToBlockPos()) is var under && under != _seat) (_seat, _sinks) = (under, (float)PetPath.Sink(under));
            return _settled;
        }

        /// <summary>Was es apportiert, quer im Maul.</summary>
        private void Hold(ushort item, GunBook? guns)
        {
            _carries = item;
            _mouth?.QueueFree();
            _mouth = null;
            if (item == 0 || !ItemRegistry.Exists(item)) return;
            _skeleton.AddChild(_mouth = new BoneAttachment3D { BoneName = nameof(Joint.Head) });
            var mesh = ItemMeshes.Get(new ItemStack(item, 1), guns);
            // die lange Seite quer zum Kopf; Pfeile liegen in ihrer Form schräg, deshalb zählt die Richtung ihrer Punkte
            var (middle, along, length) = LongWay(mesh);
            var basis = new Basis(new Quaternion(along, Vector3.Right));
            float scale = Math.Min(0.5f, 0.52f / Math.Max(0.1f, length)) * Math.Min(1, _entry.Figure.Scale * 1.3f);
            var gait = _entry.Figure.Gait;
            var grip = AnimalMeshes.ToGodot(gait.Mouth - gait.At(Joint.Head)) * _entry.Figure.Scale + new Vector3(0, 0.03f, 0.045f) * _entry.Figure.Scale;
            basis = basis.Scaled(Vector3.One * scale);
            var node = new MeshInstance3D { Mesh = mesh, Transform = new Transform3D(basis, grip - basis * middle), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _mouth.AddChild(node);
            node.Put("item_light", _light);
        }

        /// <summary>Mitte, Richtung und Länge der längsten Ausdehnung einer Form.</summary>
        private static (Vector3 Middle, Vector3 Along, float Length) LongWay(Mesh mesh)
        {
            var points = mesh.GetFaces();
            if (points.Length == 0) return (Vector3.Zero, Vector3.Right, 1);
            var middle = mesh.GetAabb().GetCenter();
            var far = points.MaxBy(p => p.DistanceSquaredTo(middle));
            var other = points.MaxBy(p => p.DistanceSquaredTo(far));
            var way = far - other;
            // dicke Enden verfälschen die äußersten Ecken: auf die Achse durch die Mitten beider Enden nachziehen
            for (int i = 0; i < 3 && way.LengthSquared() > 1e-6f; i++)
            {
                var n = way.Normalized();
                float low = points.Min(p => p.Dot(n)), high = points.Max(p => p.Dot(n)), edge = (high - low) * 0.15f;
                way = Mean(points.Where(p => p.Dot(n) > high - edge)) - Mean(points.Where(p => p.Dot(n) < low + edge));
            }
            if (way.LengthSquared() < 1e-6f) return (middle, Vector3.Right, 1);
            way = way.Normalized();
            return (middle, way, points.Max(p => p.Dot(way)) - points.Min(p => p.Dot(way)));

            static Vector3 Mean(IEnumerable<Vector3> all)
            {
                var (sum, count) = (Vector3.Zero, 0);
                foreach (var p in all) (sum, count) = (sum + p, count + 1);
                return sum / Math.Max(1, count);
            }
        }

        /// <summary>Hund und Katze nehmen die Haltung ein, die der Server meldet, und gleiten von einer in die nächste.</summary>
        private void Posturing(double own, double time, double passed, int seed)
        {
            if (!Pets.Is(_who.Kind)) return;
            _postured += passed;
            if (_pet.Pose != _posture)
            {
                _fromPet.MixFrom(_lastPet, 0);
                (_posture, _postured, _blending) = (_pet.Pose, 0, true);
            }
            _settled += ((_rests ? _sinks : 0) - _settled) * (float)Math.Min(1, passed * 8);
            _happy += (((_pet.Marks & PetMarks.Happy) != 0 ? 1 : 0) - _happy) * (float)Math.Min(1, passed * 5);
            var gait = _entry.Figure.Gait;
            AnimalMotion.Pet(_pose, gait, _posture, _who.Kind == EntityKind.Cat, Livestock.IsYoung(_who.Variant), _happy, own, time, _postured, seed);
            double over = _posture == PetPose.None ? 0.4 : AnimalMotion.PetBlend(_posture);
            if (_blending && _postured < over)
            {
                float p = (float)(_postured / over);
                _pose.MixFrom(_fromPet, p * p * (3 - 2 * p));
            }
            else _blending = false;
            _lastPet.MixFrom(_pose, 0);
        }

        private void LightPet() => _collar?.Put("item_light", _light);
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Hund und Katze: streicheln, füttern, Anweisung, Halsband; die Pfeife ruft, mit Umschalt treibt der Hund das Vieh.</summary>
        private bool PetClick(ItemStack held, int? creature)
        {
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (creature is { } id && _client.Entities.TryGetValue(id, out var e) && Pets.Is(e.Kind) && !Hunting.IsRanged(held.Id) && !HealingOthers.CanTreat(held.Id))
            {
                _client.UseEntity(id, sneak);
                _placeTimer = 1e9; // einmal je Druck
                return true;
            }
            if (held.Id != PetIds.Whistle) return false;
            _client.SendContent(new PetWhistleMsg(sneak));
            _placeTimer = 1e9;
            return true;
        }

        /// <summary>Ein Haustier, das jemandem gehört: Schläge gehen an ihm vorbei.</summary>
        private bool IsPet(int id) => _client.Entities.TryGetValue(id, out var e) && (e.Pet.Marks & PetMarks.Owned) != 0 && Pets.Is(e.Kind);

        /// <summary>Steht das eigene Tier vor dem Gegner, trifft der Schlag, was dahinter ist.</summary>
        private void StrikePastPets()
        {
            if (TargetCreature is not { } id || !IsPet(id)) return;
            TargetCreature = null;
            double reach = AttackReach + (ItemRegistry.Tool(_client.Inventory.SelectedStack.Id)?.ExtraReach ?? 0); // so weit wie beim Zielen; ob der Hieb reicht, prüft StepSwing
            if (_client.PickCreature(AimEye, AimLook, reach, skip: IsPet) is { } c && VoxelRaycast.Cast(_client.World, AimEye, AimLook, c.Distance, Blows.Stops) is null) TargetCreature = c.Id;
        }

        /// <summary>Was ein Rechtsklick auf dieses Haustier tut.</summary>
        public string PetHint(ClientEntity e, ushort held) => (e.Pet.Marks & PetMarks.Owned) == 0 ? Pets.Eats(held) ? "Futter hinhalten" : "ansehen"
            : held == PetIds.Collar ? "Halsband anlegen" : ToolItems.IsShears(held) && (e.Pet.Marks & PetMarks.Collar) != 0 ? "Halsband abnehmen" : Pets.Eats(held) ? "füttern" : "streicheln, mit Umschalt: bleib oder komm";
    }
}

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private PetNameWindow? _petName;

        /// <summary>Für den Probelauf.</summary>
        public PetNameWindow? PetNameWindow => _petName;

        partial void AnimalsNews(ContentMsg msg)
        {
            if (msg is not PetNameMsg ask || WritingBlocked || WritingOpen) return;
            if (_petName is null)
            {
                AddChild(_petName = new PetNameWindow());
                _petName.Named += (id, name) => _client.SendContent(new PetNameMsg(id, name));
                _petName.Closed += () => MouseCapture.Capture();
            }
            _petName.Open(ask.Entity, ask.Name);
            MouseCapture.Release();
        }
    }
}

namespace Selfcraft.Game.Ui
{
    /// <summary>Der Name eines Haustiers, auf die Marke am Halsband geschrieben: eine Zeile, Enter ist fertig, Escape lässt den alten Namen.</summary>
    public sealed partial class PetNameWindow : CanvasLayer
    {
        private Control _root = null!;
        private LineEdit _line = null!;
        private int _pet;

        public PetNameWindow() => Layer = 6;

        public bool IsOpen => _root is { Visible: true };

        /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
        public bool Covered { get; set; }

        public event Action<int, string>? Named;
        public event Action? Closed;

        public override void _Ready()
        {
            _root = new Control { Visible = false, Theme = UiTheme.Window };
            _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(_root);
            var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _root.AddChild(center);
            var frame = new PanelContainer();
            frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
            center.AddChild(frame);
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 10);
            frame.AddChild(box);
            box.AddChild(new Label { Text = "Name auf der Marke", HorizontalAlignment = HorizontalAlignment.Center });
            _line = new LineEdit { MaxLength = PetNames.Longest, Alignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(300, 0), CaretBlink = true, ContextMenuEnabled = false };
            _line.TextSubmitted += _ => Finish();
            box.AddChild(_line);
            var last = new HBoxContainer();
            last.AddThemeConstantOverride("separation", 8);
            box.AddChild(last);
            last.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            foreach (var (text, act) in new (string, Action)[] { ("Abbrechen", RequestClose), ("Fertig", Finish) })
            {
                var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
                b.Pressed += act;
                last.AddChild(b);
            }
        }

        public void Open(int pet, string name)
        {
            _pet = pet;
            _line.Text = name;
            _root.Visible = true;
            _line.GrabFocus();
            _line.CaretColumn = name.Length;
            _line.SelectAll();
        }

        /// <summary>Für den Probelauf: diesen Namen eintippen und fertig.</summary>
        public void Write(string name)
        {
            _line.Text = name;
            Finish();
        }

        private void Finish()
        {
            Named?.Invoke(_pet, _line.Text);
            RequestClose();
        }

        public void RequestClose()
        {
            if (!IsOpen) return;
            Close();
            Closed?.Invoke();
        }

        public void Close()
        {
            _root.Visible = false;
            _line.ReleaseFocus();
        }

        public override void _Input(InputEvent e)
        {
            if (!MouseCapture.Accepts(e) || !IsOpen || Covered || e is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) return;
            RequestClose();
            GetViewport().SetInputAsHandled();
        }
    }
}
