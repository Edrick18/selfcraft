using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet die Büchsen der Rohrpost. Zu sehen sind sie nur, wo ein Glasrohr ist; hinter Messing und Kunststoff braucht es kein Bild. Ihre Stelle rechnet das Spiel selbst aus Weg und
/// Tempo (<see cref="ShownCapsule"/>).
/// </summary>
public partial class CapsuleRenderer(GameClient client, WorldRenderer renderer) : Node3D
{
    private const float SeenFrom = 80;

    /// <summary>So weit schaut eine Büchse aus der Mitte heraus: Ihr Ende ist schon im Glas zu sehen, wenn sie noch im Messing steckt.</summary>
    private const double Half = 0.3;

    private readonly Dictionary<int, MeshInstance3D> _shown = new();
    private readonly Dictionary<(float, float), ArrayMesh> _meshes = new();

    /// <summary>Für den Probelauf: wie viele Büchsen gerade zu sehen sind.</summary>
    public int Drawn => _shown.Count;

    public override void _Process(double delta)
    {
        client.GlideCapsules(Math.Min(delta, 0.25));
        if (client.Capsules.Count == 0 && _shown.Count == 0) return;
        foreach (int gone in _shown.Keys.Where(id => !client.Capsules.TryGetValue(id, out var c) || !IsSeen(c)).ToList())
        {
            _shown[gone].QueueFree();
            _shown.Remove(gone);
        }
        foreach (var (id, c) in client.Capsules)
        {
            if (!_shown.TryGetValue(id, out var node))
            {
                if (!IsSeen(c)) continue;
                AddChild(node = _shown[id] = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
            var (at, way) = c.Place;
            var cell = at.ToBlockPos();
            var (sky, block) = LightSpots.Of(client.World).At(cell.X, cell.Y, cell.Z);
            var light = (sky / 15f, block / 15f);
            if (!_meshes.TryGetValue(light, out var mesh)) _meshes[light] = mesh = WireRenderer.ToMesh(Models.CapsuleMesh(light.Item1, light.Item2));
            if (node.Mesh != mesh) node.Mesh = mesh;
            var z = new Vector3((float)way.X, (float)way.Y, (float)way.Z).Normalized();
            var side = Math.Abs(z.Y) > 0.9f ? Vector3.Right : Vector3.Up;
            var x = side.Cross(z).Normalized();
            node.Transform = new Transform3D(new Basis(x, z.Cross(x), z), renderer.ToLocal(at));
        }
    }

    private bool IsSeen(ShownCapsule c)
    {
        var (at, _) = c.Place;
        return GetViewport().GetCamera3D() is { } eye && eye.GlobalPosition.DistanceTo(renderer.ToLocal(at)) < SeenFrom && (Glass(c, c.Done) || Glass(c, c.Done - Half) || Glass(c, c.Done + Half));
    }

    private bool Glass(ShownCapsule c, double done)
    {
        var (at, _) = Tubes.Place(c.Run.Start, c.Run.Way, done);
        ushort id = client.World.GetBlock(at.ToBlockPos());
        return PipeIds.IsTube(id) && PipeIds.StuffOf(id) == TubeStuff.Glass;
    }
}
