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
using Selfcraft.Game.World;

// Paket Handcraft auf der Spielseite: freie Stützbalken setzen, abnehmen und zeichnen, farbige Schrift auf Schildern
namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private BeamRenderer _beams = null!;
        public BeamRenderer BeamView => _beams;

        partial void HandcraftNews(Core.Net.ContentMsg msg)
        {
            if (msg is not SignPaintMsg paint) return;
            _signs.Refresh(paint.Pos);
            if (_signWindow.IsOpen && _signWindow.Sign == paint.Pos) _signWindow.WriteIn(SignInk(paint.Pos));
        }

        /// <summary>Farbe, in der gleich geschrieben wird: die des Pigments in der Hand, sonst die auf dem Schild; null: eingebrannt.</summary>
        private Color? SignInk(BlockPos pos)
        {
            int held = WritingIds.Pigment(_client.Inventory.SelectedStack.Id), paint = held >= 0 ? held : _client.SignPaints.GetValueOrDefault(pos);
            if (paint == 0) return null;
            var (r, g, b) = WritingIds.PigmentColor(paint);
            return Color.Color8(r, g, b);
        }

        private static string CabinetHint(ushort block, ushort held)
        {
            if (HandIds.IsCabinetDoor(held) && Cabinets.DoorsOf(block) == CabinetDoors.None) return "Türen einhängen";
            if (KeyMap.Held(GameAction.Sneak) && held == 0 && Cabinets.DoorsOf(block) != CabinetDoors.None) return "Türen abnehmen";
            return Cabinets.IsShut(block) ? "Türen öffnen" : held == 0 ? "herausnehmen; am leeren Platz Türen schließen" : "hineinstellen";
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void HandcraftClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (creature is not null || !HandIds.IsBeamItem(held.Id) || BeamAim(hit) is not { } at) return;
            if (_client.BeamStart is null && !KeyMap.Held(GameAction.Sneak) && AimedBeam() is null && BlockRegistry.Get(_client.World.GetBlock(at.Block)).Interactable) return; // Tür, Truhe wie immer
            _client.SetBeam(at.Block, at.At);
            _placeTimer = 1e9; // einmal je Klick
            done = true;
        }

        /// <summary>Wo ein Balkenende jetzt säße: an einem Balken im Blick, sonst am Block dahinter.</summary>
        public (BlockPos Block, Vec3d At)? BeamAim(RayHit? hit)
        {
            if (AimedBeam() is { } id && _client.World.Beams.Get(id) is { } beam)
            {
                // auf die Mitte des Balkens: dort sitzt das neue Ende im Holz statt an der Kante
                var at = AimEye + AimLook * ((beam.Hit(AimEye, AimLook, Reach) ?? 0) + Beam.Half);
                return (at.ToBlockPos(), at);
            }
            return hit is { } t ? (t.Block, AimEye + AimLook * t.Distance) : null;
        }

        /// <summary>Der freie Stützbalken im Blick, sonst null.</summary>
        public int? AimedBeam()
        {
            if (_client.World.Beams.Count == 0) return null;
            double near = Target?.Distance ?? Reach;
            int? found = null;
            foreach (var beam in _client.World.Beams.All)
                if (beam.Hit(AimEye, AimLook, near) is { } at) (near, found) = (at, beam.Id);
            return found;
        }

        /// <summary>Die Brechstange nimmt den freien Balken im Blick ab.</summary>
        private bool PryAimedBeam(ItemStack held)
        {
            if (!Crowbars.Is(held.Id) || AimedBeam() is not { } beam) return false;
            _client.PryBeam(beam);
            _placeTimer = 1e9;
            return true;
        }
    }
}

namespace Selfcraft.Game.World
{
    /// <summary>
    /// Zeichnet die freien Stützbalken, je Balken ein eigenes Netz. Wer gerade einen setzt, sieht ihn vom ersten Ende zu der Stelle im Blick, rot, sobald es
    /// zu weit ist.
    /// </summary>
    public partial class BeamRenderer : Node3D
    {
        private const double RelightSeconds = 2;
        private const float SeenFrom = 160;

        private readonly GameClient _client;
        private readonly WorldRenderer _renderer;
        private readonly Dictionary<int, (Beam Beam, MeshInstance3D Node)> _shown = new();
        private readonly MeshInstance3D _ghost = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, Transparency = 0.2f };
        private int _version = -1;
        private double _relight = RelightSeconds;

        /// <summary>Wohin der Spieler gerade zeigt (Weltkoordinaten).</summary>
        public required Func<Vec3d> Aim { get; init; }

        public BeamRenderer(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

        /// <summary>Für den Probelauf: so viele Balken sind gezeichnet, und schwebt gerade einer zur Probe?</summary>
        public (int Beams, bool Ghost) Drawn => (_shown.Count, _ghost.Visible);

        public override void _Ready()
        {
            AddChild(_ghost);
            _renderer.OriginShifted += Reposition;
        }

        public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

        public override void _Process(double delta)
        {
            ShowGhost();
            var beams = _client.World.Beams;
            _relight -= delta;
            bool relight = _relight <= 0;
            if (beams.Version == _version && !relight) return;
            if (relight) _relight = RelightSeconds;
            _version = beams.Version;
            foreach (var (id, was) in new List<KeyValuePair<int, (Beam Beam, MeshInstance3D Node)>>(_shown))
            {
                if (beams.Get(id) == was.Beam) continue;
                was.Node.QueueFree();
                _shown.Remove(id);
            }
            foreach (var beam in beams.All)
            {
                bool known = _shown.TryGetValue(beam.Id, out var shown);
                if (known && !relight) continue;
                if (!known)
                {
                    shown = (beam, new MeshInstance3D { VisibilityRangeEnd = SeenFrom, Position = _renderer.ToLocal(beam.A.Block) });
                    _shown[beam.Id] = shown;
                    AddChild(shown.Node);
                }
                var (from, to) = Beam.Ends(beam.A, beam.B);
                shown.Node.Mesh = Build(from, to, beam.A.Block, beam.Wood, beam.Id, false, LightAt);
            }
        }

        private static ArrayMesh Build(Vec3d from, Vec3d to, BlockPos origin, int wood, int seed, bool far, Func<Vec3d, (float, float)> light)
        {
            var m = new MeshData();
            Models.EmitBeam(m, from, to, origin, light, wood, seed, far);
            return WireRenderer.ToMesh(m);
        }

        private (float Sky, float Block) LightAt(Vec3d p)
        {
            var b = p.ToBlockPos();
            if (!_client.World.IsLoaded(b.X, b.Y, b.Z)) return (1, 0);
            var (sky, block) = LightSpots.Of(_client.World).At(b.X, b.Y, b.Z);
            return (sky / 15f, block / 15f);
        }

        private void ShowGhost()
        {
            var held = _client.Inventory.SelectedStack;
            _ghost.Visible = _client.BeamStart is not null && HandIds.IsBeamItem(held.Id);
            if (!_ghost.Visible || _client.BeamStart is not { } start) return;
            var to = Aim();
            var light = (1f, MathF.Max(LightAt(to).Block, 0.8f)); // auch im Schatten gut zu sehen
            _ghost.Mesh = Build(start.At, to, start.Block, held.Id - HandIds.BeamItem, 0, (to - start.At).Length > Beam.MaxLength, _ => light);
            _ghost.Position = _renderer.ToLocal(start.Block);
        }

        private void Reposition()
        {
            foreach (var (beam, node) in _shown.Values) node.Position = _renderer.ToLocal(beam.A.Block);
        }
    }
}
