using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

// Die Spielseite der Wurfsachen (Content/Thrown): Strohpuppe stellen und einpacken, wie Puppe und Bienenvolk aussehen.

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void ThrownClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (creature is { } id && _client.Entities.TryGetValue(id, out var thing) && thing.Kind == ThrownKinds.Dummy)
            {
                if (!KeyMap.Held(GameAction.Sneak)) return;
                _client.SendContent(new TakeDummyMsg(id));
                _placeTimer = 1e9; // einmal je Klick
                done = true;
                return;
            }
            if (held.Id != ThrownItems.StrawDummy || hit is not { } t || t.NormalY != 1) return;
            if (BlockRegistry.Get(_client.World.GetBlock(t.Block)).Interactable && !KeyMap.Held(GameAction.Sneak)) return; // Truhe öffnen und dergleichen wie immer
            _client.SendContent(new PlaceDummyMsg(t.Block));
            _placeTimer = 1e9;
            done = true;
        }
    }
}

namespace Selfcraft.Game.World
{
    public partial class EntityRenderer
    {
        private static Visual ForThrown(ClientEntity e)
        {
            var node = new Node3D();
            var v = new Visual(node, false);
            if (e.Kind == ThrownKinds.BeeMob) node.AddChild(BeeParticles.Swarm(Vector3.Zero, 0.8f, 40));
            else
            {
                // die Form des Gegenstands, doppelt so groß: Füße auf dem Boden
                var piece = ItemMeshes.Create(ThrownItems.StrawDummy, 2);
                piece.Position = new Vector3(0, 1, 0);
                node.AddChild(piece);
                v.Pieces.Add(piece);
            }
            return v;
        }

        /// <summary>Das Summen der losen Völker, für die Dauerklänge.</summary>
        public System.Collections.Generic.IEnumerable<(Sound Sound, Vec3d At, float Gain)> BeeHum
        {
            get
            {
                foreach (var e in _client.Entities.Values)
                    if (e.Kind == ThrownKinds.BeeMob) yield return (Selfcraft.Core.Audio.Sound.LoopBees, e.Position, 1f);
            }
        }
    }
}

namespace Selfcraft.Game
{
    /// <summary>Steinanker am Bug und Webleinen an den Wanten des Segelboots.</summary>
    public sealed partial class BoatRig
    {
        private MeshInstance3D? _anchor, _ratlines;
        private (int Sky, int Block) _fittedLight = (-1, -1);

        private void ShowFitted(BoatFlags flags)
        {
            Fitted(ref _anchor, (flags & BoatFlags.Anchor) != 0, AnchorShape);
            Fitted(ref _ratlines, (flags & BoatFlags.Ratlines) != 0, RatlinesShape);
            if (_fittedLight == (_sky, _block)) return;
            _fittedLight = (_sky, _block);
            if (_anchor is not null) ItemMeshes.SetLight(_anchor, _sky, _block);
            if (_ratlines is not null) ItemMeshes.SetLight(_ratlines, _sky, _block);
        }

        private void Fitted(ref MeshInstance3D? piece, bool there, Func<List<ModelBox>> shape)
        {
            if (piece is null && there)
            {
                var data = new MeshData();
                Models.Emit(data, shape(), 0, 0, 0, 1, 0);
                _body.AddChild(piece = new MeshInstance3D { Mesh = BlockMaterials.BoatMesh(data) });
                _fittedLight = (-1, -1);
            }
            if (piece is not null) piece.Visible = there;
        }

        /// <summary>Der Stein hängt an Steuerbord am Bug, knapp über dem Wasser.</summary>
        private static List<ModelBox> AnchorShape()
        {
            int stone = BlockRegistry.Get(BlockIds.Stone).TileSide, cord = BoatTiles.Of(BoatTiles.Cord);
            return
            [
                new(8.4f, 6.8f, -35.2f, 12.6f, 10.4f, -30.8f, stone), new(9, 10.4f, -34.4f, 12, 12, -31.6f, stone),
                new(10.1f, 12, -33.4f, 10.9f, 15.4f, -32.6f, cord), new(6, 14.6f, -33.4f, 10.9f, 15.4f, -32.6f, cord),
            ];
        }

        /// <summary>Zwei Strickleitern vom Dollbord zum Mast.</summary>
        private static List<ModelBox> RatlinesShape()
        {
            const float mast = -14, foot = 14, top = 86, width = 13.6f;
            int cord = BoatTiles.Of(BoatTiles.Cord);
            var list = new List<ModelBox>();
            foreach (int side in (int[])[1, -1])
            {
                for (float y = foot; y < top; y += 1.1f)
                {
                    float t = (y - foot) / (top - foot), x = side * (width + (1.2f - width) * t);
                    foreach (float z in (float[])[-17, -10])
                    {
                        float at = z + (mast - z) * t;
                        list.Add(new(x - 0.3f, y, at - 0.3f, x + 0.3f, y + 1.3f, at + 0.3f, cord));
                    }
                }
                for (float y = foot + 6; y < top - 6; y += 6.5f)
                {
                    float t = (y - foot) / (top - foot), x = side * (width + (1.2f - width) * t);
                    list.Add(new(x - 0.25f, y, -17 + (mast + 17) * t, x + 0.25f, y + 0.6f, -10 + (mast + 10) * t, cord));
                }
            }
            return list;
        }
    }
}
