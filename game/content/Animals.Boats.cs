using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

// Der Ausbau der Boote im Bild und unter der Maus (Content/Animals/BoatFittings.cs)

namespace Selfcraft.Game
{
    public sealed partial class BoatRig
    {
        private static readonly Dictionary<(BoatKind Kind, int Place, ushort Item), ArrayMesh> FitMeshes = new();

        private readonly Dictionary<int, MeshInstance3D> _fit = new();
        private readonly Dictionary<int, MeshInstance3D> _ropes = new();
        private BoatFitMsg? _fitted;
        private (int Sky, int Block) _fitLight = (-1, -1);

        /// <summary>Für den Probelauf: so viele Stücke Ausbau und Schilde sind gerade zu sehen.</summary>
        public int FitCount => _fit.Count;

        private ArrayMesh FitMesh(int place, ushort item)
        {
            bool shield = place >= BoatFittings.ShieldCode;
            var key = (Def.Kind, shield ? BoatFittings.ShieldCode : place, item);
            if (FitMeshes.TryGetValue(key, out var mesh)) return mesh;
            var data = new MeshData();
            if ((shield ? Models.Shield(item) : Models.BoatFitting(Def.Kind, place, item)) is { } form) Models.Emit(data, form, 0, 0, 0, 1, 0);
            return FitMeshes[key] = BlockMaterials.BoatMesh(data);
        }

        /// <summary>Was der Server für die Stellplätze und die Bordwand genannt hat.</summary>
        public void ShowFittings(BoatFitMsg? fit)
        {
            if (!ReferenceEquals(fit, _fitted))
            {
                _fitted = fit;
                _fitLight = (-1, -1);
                foreach (var node in _fit.Values) node.QueueFree();
                _fit.Clear();
                for (int i = 0; i < (fit?.Items.Length ?? 0); i++)
                {
                    if (fit!.Items[i] == 0) continue;
                    Add(i, FitMesh(i, fit.Items[i]), Transform3D.Identity);
                }
                for (int i = 0; i < (fit?.Shields.Length ?? 0); i++)
                {
                    if (fit!.Shields[i] == 0) continue;
                    var (at, turn) = BoatFittings.ShieldAt(i);
                    // ein wenig nach außen gelehnt, wie es die Bordwand vorgibt
                    var basis = new Basis(Vector3.Up, (float)turn) * new Basis(Vector3.Right, -0.14f) * Basis.FromScale(Vector3.One * 0.6f);
                    Add(BoatFittings.ShieldCode + i, FitMesh(BoatFittings.ShieldCode + i, fit.Shields[i]), new Transform3D(basis, new Vector3((float)at.X, (float)at.Y, (float)at.Z)));
                }
            }
            if (_fitLight == (_sky, _block)) return;
            _fitLight = (_sky, _block);
            foreach (var node in _fit.Values.Concat(_ropes.Values)) ItemMeshes.SetLight(node, _sky, _block);

            void Add(int key, ArrayMesh mesh, Transform3D at)
            {
                var node = new MeshInstance3D { Mesh = mesh, Transform = at };
                _body.AddChild(node);
                _fit[key] = node;
            }
        }

        /// <summary>Wo ein angebundenes Tier gerade steht, im Rahmen von <see cref="Node"/>, mit allem Wiegen.</summary>
        public Transform3D BeastPlace(int post, int rows)
        {
            var at = BoatFittings.BeastAt(post, rows);
            return _body.Transform * new Transform3D(Basis.Identity, new Vector3((float)at.X, (float)at.Y, (float)at.Z));
        }

        /// <summary>Das Seil vom Pfosten zum Hals des Tiers; <paramref name="neck"/> über und vor seinen Füßen (Blöcke), null: keins.</summary>
        public void ShowTether(int post, int rows, Vector2? neck)
        {
            if (neck is not { } n)
            {
                if (_ropes.Remove(post, out var old)) old.QueueFree();
                return;
            }
            if (_ropes.ContainsKey(post)) return;
            Vec3d slot = BoatFittings.SlotAt(Def.Kind, post), beast = BoatFittings.BeastAt(post, rows);
            var tie = Models.TiePoint;
            var data = new MeshData();
            Models.EmitRope(data, slot + new Vec3d(tie.X / 16, tie.Y / 16, tie.Z / 16), beast + new Vec3d(0, n.X, -n.Y), default, _ => (1, 0), 0);
            var node = new MeshInstance3D { Mesh = WireRenderer.ToMesh(data) };
            _body.AddChild(node);
            _ropes[post] = node;
            ItemMeshes.SetLight(node, _sky, _block);
        }
    }
}

namespace Selfcraft.Game.World
{
    public partial class EntityRenderer
    {
        private readonly Dictionary<int, (int Boat, int Post, int Rows)> _aboard = new();

        /// <summary>Nach dem Stellen aller Boote: Ausbau, Schilde und Seile, und welches Tier wo mitfährt.</summary>
        private void ShowFits()
        {
            _aboard.Clear();
            foreach (var b in _client.Boats.Values)
            {
                if (!_visuals.TryGetValue(b.Id, out var v) || v.Boat is not { } rig || BoatFittings.Slots(b.Def.Kind) == 0) continue;
                var fit = b.Finished ? _client.BoatFits.GetValueOrDefault(b.Id) : null;
                rig.ShowFittings(fit);
                for (int post = 0; post < BoatFittings.Slots(b.Def.Kind); post++)
                {
                    int id = fit is not null && post < fit.Tied.Length ? fit.Tied[post] : 0, rows = 0;
                    Vector2? neck = null;
                    if (id != 0 && _client.Entities.TryGetValue(id, out var beast) && _visuals.TryGetValue(id, out var figure) && figure.IsAlive
                        && (rows = BoatFittings.RowsFor(beast.Kind, (byte)beast.ItemId)) > 0)
                    {
                        _aboard[id] = (b.Id, post, rows);
                        neck = new Vector2((float)(figure.Height * 0.72), (float)((figure.Animal?.HalfWidth ?? 0.3) * 1.3));
                    }
                    rig.ShowTether(post, rows, neck);
                }
            }
        }

        /// <summary>Ein angebundenes Tier steht auf seinem Boot und macht dessen Bewegung mit, ohne nachzulaufen.</summary>
        private bool RidesBoat(int id, Visual v)
        {
            if (!_aboard.TryGetValue(id, out var at) || !_visuals.TryGetValue(at.Boat, out var boat) || boat.Boat is not { } rig) return false;
            var off = (rig.Node.Transform * rig.BeastPlace(at.Post, at.Rows)).Origin - rig.Node.Transform.Origin;
            (v.Current, v.Yaw) = (boat.Current + new Vec3d(off.X, off.Y, off.Z), boat.Yaw);
            if (_client.Entities.TryGetValue(id, out var e)) (e.Position, e.Yaw) = (v.Current, v.Yaw); // dort trifft es auch das Fadenkreuz
            return true;
        }

        /// <summary>Für den Probelauf: Steht dieses Tier im Bild auf einem Boot?</summary>
        public bool IsAboard(int id) => _aboard.ContainsKey(id);
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Stellplatz oder Schild am Boot im Fadenkreuz: stellen, öffnen, anbinden, herunternehmen. Vom eigenen Platz im Boot aus geht es genauso.</summary>
        partial void AnimalsClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            done = done || PetClick(held, creature) || PastureClick(held, hit); // Animals.Pets.cs, Animals.Pasture.cs
            if (done || BoatSlotUnder(AimEye, AimLook, creature, hit?.Distance) is not { } aim) return;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (!_client.BoatSlotTakes(aim.Boat, aim.Slot, held, sneak)) return;
            _client.UseBoatSlot(aim.Boat, aim.Slot, sneak);
            _placeTimer = 1e9; // einmal je Druck
            done = true;
        }

        /// <summary>
        /// Was von Ausbau oder Schilden im Fadenkreuz steht, und eine Zeile dazu; mit etwas Passendem in der Hand auch der freie Stellplatz. Null: nichts davon.
        /// </summary>
        public (ushort Item, string State)? AimedFitting()
        {
            if (BoatSlotUnder(AimEye, AimLook, TargetCreature, Target?.Distance) is not { } aim) return null;
            var fit = _client.BoatFits.GetValueOrDefault(aim.Boat);
            var held = _client.Inventory.SelectedStack;
            if (aim.Slot >= BoatFittings.ShieldCode)
            {
                int place = aim.Slot - BoatFittings.ShieldCode;
                ushort shield = fit is not null && place < fit.Shields.Length ? fit.Shields[place] : (ushort)0;
                return shield != 0 ? (shield, "") : !held.IsEmpty && ItemRegistry.Shield(held.Id) is not null ? (held.Id, "Hier ist Platz an der Bordwand") : null;
            }
            ushort there = fit?.ItemAt(aim.Slot) ?? 0;
            if (there == 0) return _client.BoatSlotTakes(aim.Boat, aim.Slot, held, false) ? (held.Id, "Freier Stellplatz") : null;
            if (there != AnimalIds.TiePost) return (there, "");
            return (there, _client.Entities.TryGetValue(fit!.Tied[aim.Slot], out var beast) ? $"{Core.Entities.Breeds.Name(beast.Kind, beast.Breed, (byte)beast.ItemId)} angebunden" : "Niemand angebunden");
        }

        private (int Boat, int Slot, double Distance)? BoatSlotUnder(Vec3d eye, Vec3d look, int? creature, double? wall)
        {
            if (creature is { } id && !_client.Boats.ContainsKey(id)) return null; // ein Tier oder Mitspieler steht davor
            if (_client.AimBoatSlot(eye, look, AttackReach) is not { } aim) return null;
            return wall is { } far && far < aim.Distance - 0.6 || creature is { } boat && boat != aim.Boat ? null : aim;
        }
    }
}
