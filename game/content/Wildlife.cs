using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Meshing;

// Die Spielseite der Schmetterlinge (Content/Wildlife): zwei Flügel aus der Kachel der Art, die flattern.

namespace Selfcraft.Game.World
{
    public partial class EntityRenderer
    {
        private static readonly Dictionary<(int Species, bool Left), ArrayMesh> Wings = new();
        private static ArrayMesh? _butterflyBody;

        private static ArrayMesh ButterflyBody()
        {
            if (_butterflyBody is not null) return _butterflyBody;
            var mesh = new ArrayMesh();
            BlockMaterials.AddSurfaces(mesh, Models.ButterflyBody(ContentPacks.Of(ContentId.Wildlife).FirstTile + Butterflies.All.Length));
            return _butterflyBody = mesh;
        }

        private static ArrayMesh Wing(int species, bool left)
        {
            if (Wings.TryGetValue((species, left), out var mesh)) return mesh;
            mesh = new ArrayMesh();
            BlockMaterials.AddSurfaces(mesh, Models.ButterflyWing(ContentPacks.Of(ContentId.Wildlife).FirstTile + species, left));
            return Wings[(species, left)] = mesh;
        }

        private static Visual ForButterfly(ClientEntity e) => ButterflyOf(Math.Min((int)e.Breed, Butterflies.All.Length - 1));

        private static Visual ButterflyOf(int species)
        {
            var node = new Node3D();
            var v = new Visual(node, false);
            float size = Butterflies.All[species].Size;
            foreach (bool left in new[] { true, false })
            {
                var hinge = new Node3D { Position = new Vector3(0, (float)Butterflies.Height / 2, 0) };
                var wing = new MeshInstance3D { Mesh = Wing(species, left), Scale = new Vector3(size, size, size), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                hinge.AddChild(wing);
                node.AddChild(hinge);
                v.Pieces.Add(wing);
            }
            var body = new MeshInstance3D
            {
                Mesh = ButterflyBody(), Position = new Vector3(0, (float)Butterflies.Height / 2, 0), Scale = new Vector3(size, size, size),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            node.AddChild(body);
            v.Pieces.Add(body);
            return v;
        }

        /// <summary>Ein Falter für sich allein, mit den Gelenken beider Flügel (Glasbecken, TankRenderer).</summary>
        internal static (Node3D Node, Node3D Left, Node3D Right) LooseButterfly(int species)
        {
            var node = ButterflyOf(species).Node;
            return (node, (Node3D)node.GetChild(0), (Node3D)node.GetChild(1));
        }

        /// <summary>Flügelschlag: Beide Flügel heben und senken sich um den Leib, jeder Falter in seinem Takt.</summary>
        private void Flap(Visual v, int id)
        {
            float lift = _heldWings ?? 0.1f + 1.15f * MathF.Abs(MathF.Sin((float)(_time * 9 + id * 1.7)));
            ((Node3D)v.Node.GetChild(0)).Rotation = new Vector3(0, 0, -lift);
            ((Node3D)v.Node.GetChild(1)).Rotation = new Vector3(0, 0, lift);
        }

        /// <summary>Für den Probelauf: die Flügel eines Falters still und halb offen halten.</summary>
        public void HoldWingsForTest(float? lift) => _heldWings = lift;

        private float? _heldWings;
    }
}
