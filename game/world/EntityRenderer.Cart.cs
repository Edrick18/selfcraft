using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Karren: Kasten mit Deichsel und zwei Räder, die abrollen, was der Karren zurücklegt, ob ihn jemand zieht oder ein Tier.</summary>
public partial class EntityRenderer
{
    internal sealed class CartRig
    {
        /// <summary>Weiter rollt er in einem Bild nicht; dann hat ihn der Server versetzt.</summary>
        private const double Jump = 3;

        private static ArrayMesh? _bodyMesh, _wheelMesh;
        private readonly MeshInstance3D _body = new() { Mesh = _bodyMesh ??= MeshOf(Models.CartBody) };
        private readonly MeshInstance3D[] _wheels = [Wheel(-1), Wheel(1)];
        private readonly double[] _rolled = new double[2];
        private (Vec3d At, double Yaw)? _last;

        public CartRig(Node3D node)
        {
            node.AddChild(_body);
            foreach (var wheel in _wheels) node.AddChild(wheel);
        }

        /// <summary>Wie weit das linke und das rechte Rad gerollt sind (Bogenmaß).</summary>
        public (double Left, double Right) Rolled => (_rolled[0], _rolled[1]);

        private static MeshInstance3D Wheel(int side) => new()
        {
            Mesh = _wheelMesh ??= MeshOf(Models.CartWheel),
            Position = new Vector3(side * (float)Draft.CartTrack, Models.CartWheelRadius, Models.CartAxleBack),
        };

        public void Roll(Vec3d at, double yaw)
        {
            if (_last is { } last && (at - last.At).Length < Jump)
                for (int i = 0; i < 2; i++)
                {
                    _rolled[i] += Draft.WheelRoll(last.At, last.Yaw, at, yaw, i * 2 - 1, Models.CartWheelRadius, Models.CartAxleBack);
                    _wheels[i].Rotation = new Vector3(-(float)(_rolled[i] % Math.Tau), 0, 0); // vorwärts läuft die Oberseite nach −Z
                }
            _last = (at, yaw);
        }

        public void SetLight(int sky, int block)
        {
            ItemMeshes.SetLight(_body, sky, block);
            foreach (var wheel in _wheels) ItemMeshes.SetLight(wheel, sky, block);
        }
    }

    private readonly List<Vector4> _cartsInGrass = new();

    /// <summary>Für den Probelauf: wie weit die Räder dieses Karrens gerollt sind.</summary>
    public (double Left, double Right)? WheelsOf(int cart) => _visuals.TryGetValue(cart, out var v) ? v.Cart?.Rolled : null;

    private void ShowCarts(Vector3 eye)
    {
        _cartsInGrass.Clear();
        foreach (var v in _visuals.Values)
        {
            if (v.Cart is not { } cart) continue;
            cart.Roll(v.Current, v.Yaw);
            var at = v.Node.GlobalPosition;
            if (_cartsInGrass.Count < BlockMaterials.MaxCarts && (at - eye).Length() < 40) _cartsInGrass.Add(new Vector4(at.X, at.Y, at.Z, v.Node.GlobalRotation.Y));
        }
        BlockMaterials.SetCarts(_cartsInGrass);
    }
}
