using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Die Spielseite des Pakets Animals (Tiere und Boote).

namespace Selfcraft.Game.World
{
    public sealed partial class EntityRenderer
    {
        /// <summary>Wer eben gestreichelt wurde, genießt es sichtbar.</summary>
        private void ShowPetting()
        {
            while (_client.Petted.TryDequeue(out int id))
                if (_visuals.TryGetValue(id, out var v)) v.Animal?.StartEnjoying();
        }

        /// <summary>Für den Probelauf: Genießt dieses Tier gerade die Hand?</summary>
        public bool Enjoys(int id) => _visuals.TryGetValue(id, out var v) && v.Animal is { Enjoying: true };
    }

    internal sealed partial class AnimalRig
    {
        private MeshInstance3D? _sprouts; // das wachsende Geweih, solange es nicht fertig ist
        private double _joy = double.PositiveInfinity;

        public bool Enjoying => _joy < Care.PetSeconds;

        public void StartEnjoying() => _joy = 0;

        /// <summary>Gestreichelt: Es senkt den Hals, legt den Kopf schief und reibt ihn an der Hand.</summary>
        private void Enjoy(double passed)
        {
            _joy += passed;
            if (!Enjoying) return;
            float t = (float)(_joy / Care.PetSeconds), soft = MathF.Sin(MathF.PI * MathF.Min(1, t));
            soft = MathF.Min(1, soft * 1.8f);
            float rub = MathF.Sin((float)_joy * 7.5f) * 0.13f * soft;
            _pose.Grazing = 0;
            _pose[Joint.Neck] += new System.Numerics.Vector3(-0.22f * soft, 0, rub * 0.5f);
            _pose[Joint.Head] += new System.Numerics.Vector3(0.1f * soft, rub, 0.34f * soft + rub);
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        private bool _treatsBeast; // der Verband geht an ein Tier, nicht an einen Mitspieler

        /// <summary>Das verletzte Tier im Fadenkreuz, das ein Heilmittel in der Hand verbinden würde.</summary>
        private bool AimedBeast(ref int aim)
        {
            var held = _client.Inventory.SelectedStack;
            if (held.IsEmpty || !HealingOthers.CanTreat(held.Id) || KeyMap.Held(GameAction.Sneak) || _client.IsDead || _client.Sleeping is not null) return false;
            double reach = HealingOthers.Reach;
            if (VoxelRaycast.Cast(_client.World, AimEye, AimLook, reach, BlockRegistry.IsSolid) is { } wall) reach = Math.Min(reach, wall.Distance);
            if (_client.TreatableBeast(AimEye, AimLook, reach) is not { } id) return false;
            aim = id;
            return true;
        }
    }
}
