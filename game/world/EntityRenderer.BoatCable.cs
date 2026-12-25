using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Ladekabel von der Ladesäule (<see cref="ShorePower"/>) zum Boot. Welches Boot an welcher Säule hängt, sagt der Server.</summary>
public partial class EntityRenderer
{
    private sealed class BoatCable(MeshInstance3D node)
    {
        public readonly MeshInstance3D Node = node;
        public Vec3d From, To;
        public BlockPos Origin;
        public (float Sky, float Block) Light;
    }

    /// <summary>Um so viel muss sich ein Ende bewegen, bis das Kabel neu gelegt wird (Blöcke).</summary>
    private const double CableStir = 0.006;

    private readonly Dictionary<int, BoatCable> _cables = new();

    /// <summary>Für den Probelauf: so viele Ladekabel sind gerade zu sehen.</summary>
    public int CableCount => _cables.Count;

    /// <summary>In jedem Bild nach den Booten, damit das Kabel im selben Bild mitwiegt.</summary>
    private void ShowBoatCables()
    {
        if (_cables.Count > 0)
        {
            _loose.Clear();
            foreach (int id in _cables.Keys)
                if (!_client.Boats.TryGetValue(id, out var b) || b.Cable is null || !_visuals.ContainsKey(id)) _loose.Add(id);
            foreach (int id in _loose)
            {
                _cables[id].Node.QueueFree();
                _cables.Remove(id);
            }
        }
        foreach (var b in _client.Boats.Values)
        {
            if (b.Cable is not { } post || !_visuals.TryGetValue(b.Id, out var v) || v.Boat is not { } rig) continue;
            var from = ShorePower.Outlet(post);
            Vec3d right = Plug(1), left = Plug(-1), to = (right - from).Length < (left - from).Length ? right : left;
            if (!_cables.TryGetValue(b.Id, out var cable)) AddChild((_cables[b.Id] = cable = new BoatCable(new MeshInstance3D())).Node);
            var light = (v.SkyLight / 15f, v.BlockLight / 15f);
            if (cable.Node.Mesh is null || (cable.From - from).Length + (cable.To - to).Length > CableStir || light != cable.Light)
            {
                (cable.From, cable.To, cable.Origin, cable.Light) = (from, to, from.ToBlockPos(), light);
                var m = new MeshData();
                Models.EmitShoreCable(m, from, to, cable.Origin, _ => light);
                cable.Node.Mesh = WireRenderer.ToMesh(m);
            }
            cable.Node.Position = _renderer.ToLocal(cable.Origin);

            Vec3d Plug(int side)
            {
                var off = rig.Node.Transform.Basis * rig.Socket(side);
                return v.Current + new Vec3d(off.X, off.Y, off.Z);
            }
        }
    }
}
