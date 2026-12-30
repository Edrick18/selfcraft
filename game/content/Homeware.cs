using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Paket Homeware auf der Spielseite: Trageseile spannen, abschneiden und zeichnen
namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void HomewareClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (creature is not null) return;
            if (AimedRope(held) is { } rope)
            {
                _client.CutRope(rope);
                _placeTimer = 1e9; // einmal je Klick
                done = true;
                return;
            }
            if (!HomeIds.IsRope(held.Id) || hit is not { } t) return;
            if (_client.RopeStart is null && !KeyMap.Held(GameAction.Sneak) && BlockRegistry.Get(_client.World.GetBlock(t.Block)).Interactable) return; // Tür, Truhe und dergleichen wie immer
            _client.TieRope(t.Block, AimEye + AimLook * t.Distance);
            _placeTimer = 1e9;
            done = true;
        }

        /// <summary>Das Trageseil, das ein Klick mit dem Messer <paramref name="held"/> jetzt abschneidet, sonst null.</summary>
        public int? AimedRope(ItemStack held)
        {
            if (ItemRegistry.Tool(held.Id)?.Kind != ToolKind.Knife || _client.Ropes.Count == 0) return null;
            double near = Target?.Distance ?? Reach;
            int? found = null;
            foreach (var rope in _client.Ropes.Values)
                if (rope.Hit(AimEye, AimLook, near) is { } at) (near, found) = (at, rope.Id);
            return found;
        }
    }
}

namespace Selfcraft.Game.World
{
    /// <summary>
    /// Zeichnet die Trageseile, je Seil ein eigenes Netz. Wer gerade eines spannt, sieht es vom festgemachten Ende zu seiner Hand laufen, rot, sobald es zu
    /// weit ist.
    /// </summary>
    public partial class RopeRenderer : Node3D
    {
        private const double RelightSeconds = 2;
        private const float SeenFrom = 140;

        private readonly GameClient _client;
        private readonly WorldRenderer _renderer;
        private readonly Dictionary<int, (Rope Rope, MeshInstance3D Node)> _shown = new();
        private readonly MeshInstance3D _hand = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        private int _version = -1;
        private double _relight = RelightSeconds;

        /// <summary>Wo die Hand des Spielers gerade ist (Weltkoordinaten).</summary>
        public required Func<Vec3d> Hand { get; init; }

        public RopeRenderer(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

        /// <summary>Für den Probelauf: so viele Seile sind gezeichnet, und läuft gerade eines zur Hand?</summary>
        public (int Ropes, bool Hand) Drawn => (_shown.Count, _hand.Visible);

        public override void _Ready()
        {
            AddChild(_hand);
            _renderer.OriginShifted += Reposition;
        }

        public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

        public override void _Process(double delta)
        {
            ShowHand();
            _relight -= delta;
            bool relight = _relight <= 0;
            if (_client.RopesVersion == _version && !relight) return;
            if (relight) _relight = RelightSeconds;
            if (_client.RopesVersion != _version)
            {
                _version = _client.RopesVersion;
                foreach (var (id, was) in new List<KeyValuePair<int, (Rope Rope, MeshInstance3D Node)>>(_shown))
                {
                    if (_client.Ropes.TryGetValue(id, out var now) && now == was.Rope) continue;
                    was.Node.QueueFree();
                    _shown.Remove(id);
                }
            }
            foreach (var rope in _client.Ropes.Values)
            {
                bool known = _shown.TryGetValue(rope.Id, out var shown);
                if (known && !relight) continue;
                if (!known)
                {
                    shown = (rope, new MeshInstance3D { VisibilityRangeEnd = SeenFrom, Position = _renderer.ToLocal(rope.A.Block) });
                    _shown[rope.Id] = shown;
                    AddChild(shown.Node);
                }
                shown.Node.Mesh = Build(rope.A.At, rope.B.At, rope.A.Block, rope.Kind, false, LightAt);
            }
        }

        private static ArrayMesh Build(Vec3d from, Vec3d to, BlockPos origin, int kind, bool far, Func<Vec3d, (float, float)> light)
        {
            var m = new MeshData();
            Models.EmitRope(m, from, to, origin, light, kind, far);
            return WireRenderer.ToMesh(m);
        }

        private (float Sky, float Block) LightAt(Vec3d p)
        {
            var b = p.ToBlockPos();
            if (!_client.World.IsLoaded(b.X, b.Y, b.Z)) return (1, 0);
            var (sky, block) = LightSpots.Of(_client.World).At(b.X, b.Y, b.Z);
            return (sky / 15f, block / 15f);
        }

        private void ShowHand()
        {
            var held = _client.Inventory.SelectedStack;
            _hand.Visible = _client.RopeStart is not null && HomeIds.IsRope(held.Id);
            if (!_hand.Visible || _client.RopeStart is not { } start) return;
            var to = Hand();
            var light = LightAt(to);
            _hand.Mesh = Build(start.At, to, start.Block, held.Id - HomeIds.Rope, (to - start.At).Length > Rope.MaxLength, _ => light);
            _hand.Position = _renderer.ToLocal(start.Block);
        }

        private void Reposition()
        {
            foreach (var (rope, node) in _shown.Values) node.Position = _renderer.ToLocal(rope.A.Block);
        }
    }
}
