using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

// Reittiere in der Welt (Content/Riding): Sattelzeug am Tier, das eigene Tier folgt ohne Verzug dem eigenen Ritt, und wo ein Reiter sitzt.
public partial class EntityRenderer
{
    /// <summary>Das eigene Reittier steht, wo das Spiel es eben gerechnet hat.</summary>
    private bool OwnMount(int id, Visual v)
    {
        if (id != _client.MountId) return false;
        (v.Current, v.Yaw) = (_client.MountBody.Position, (float)_client.MountBody.Yaw);
        return true;
    }

    /// <summary>Wo die Figur dieses Spielers sitzt, wie sein Tier gerade gezeigt wird; null, wenn er nicht reitet.</summary>
    public (Vec3d Feet, float Yaw)? RiderPlace(int player)
    {
        foreach (var (id, state) in _client.MountStates)
            if (state.Rider == player && _visuals.TryGetValue(id, out var v) && _client.Entities.TryGetValue(id, out var e))
                return (Mounts.RiderFeet(v.Current, v.Yaw, e.Kind, (byte)e.ItemId), v.Yaw);
        return null;
    }

    private void ShowTack()
    {
        foreach (var (id, state) in _client.MountStates)
            if (_visuals.TryGetValue(id, out var v) && v.Animal is { } animal && v.IsAlive)
            {
                animal.Wear(state.Tack);
                animal.Ridden = state.Rider != 0 || id == _client.MountId;
                animal.Own = id == _client.MountId;
            }
    }

    /// <summary>Für den Probelauf: welche Stücke Sattelzeug an diesem Tier zu sehen sind.</summary>
    public Tack TackShown(int id) => _visuals.TryGetValue(id, out var v) && v.Animal is { } animal ? animal.Worn : Tack.None;
}

// Sattel, Satteltaschen und Zaumzeug: eigene Netze am Gerüst des Tiers, sie machen jede Bewegung mit
internal sealed partial class AnimalRig
{
    private static readonly Dictionary<(EntityKind Kind, byte Variant, Tack Part), AnimalMeshes.Entry?> TackMeshes = new();

    private readonly Dictionary<Tack, MeshInstance3D> _tack = new();

    public Tack Worn { get; private set; }

    public bool Ridden { get; set; }

    /// <summary>Man sitzt selbst darauf und sieht von hinten über den Kopf.</summary>
    public bool Own { get; set; }

    /// <summary>
    /// Unter dem Reiter streckt es den Hals vor und frisst nicht. Beim eigenen Tier neigt sich auch der Kopf, damit das Geweih
    /// nach vorn zeigt und weniger vom Weg verdeckt.
    /// </summary>
    private void CarryRider()
    {
        if (!Ridden) return;
        _pose.Grazing = 0;
        _pose.Shift(Joint.Neck, System.Numerics.Vector3.Zero);
        _pose[Joint.Neck] = new System.Numerics.Vector3(Math.Clamp(_pose[Joint.Neck].X, -0.1f, 0.1f) - (Own ? 0.8f : 0.6f), 0, 0);
        _pose[Joint.Head] = new System.Numerics.Vector3(Math.Clamp(_pose[Joint.Head].X, -0.1f, 0.1f) + (Own ? -0.3f : 0.4f), 0, 0);
        _pose[Joint.Jaw] = default;
    }

    public void Wear(Tack tack)
    {
        tack &= ~Tack.Tamed;
        if (tack == Worn && (tack == Tack.None || _tack.Count > 0)) return;
        Worn = tack;
        foreach (var part in (System.ReadOnlySpan<Tack>)[Tack.Saddle, Tack.Bridle, Tack.Bags, Tack.Bags | Tack.SturdyBags])
        {
            // von den beiden Taschen zeigt sich genau die, die dran hängt
            bool on = (part & Tack.Bags) != 0 ? (tack & (Tack.Bags | Tack.SturdyBags)) == part : (tack & part) != 0;
            if (_tack.TryGetValue(part, out var node)) node.Visible = on;
            else if (on && TackMesh(_who.Kind, _who.Variant, part) is { } entry)
            {
                node = new MeshInstance3D { Mesh = entry.Mesh, Skin = entry.Skin, Skeleton = new NodePath("..") };
                _skeleton.AddChild(node);
                node.Put("item_light", _light);
                _tack[part] = node;
            }
        }
    }

    private static AnimalMeshes.Entry? TackMesh(EntityKind kind, byte variant, Tack part)
    {
        if (!TackMeshes.TryGetValue((kind, variant, part), out var entry))
            TackMeshes[(kind, variant, part)] = entry = AnimalFigures.TackFor(kind, variant, part) is { } figure ? AnimalMeshes.Build(figure) : null;
        return entry;
    }
}
