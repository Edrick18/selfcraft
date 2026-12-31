using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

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

    /// <summary>Wo die Figur dieses Spielers sitzt, wie sein Tier gerade gezeigt wird; null, wenn er nicht reitet oder mitreitet.</summary>
    public (Vec3d Feet, float Yaw)? RiderPlace(int player)
    {
        foreach (var (id, state) in _client.MountStates)
            if ((state.Rider == player || state.Passenger == player) && _visuals.TryGetValue(id, out var v) && _client.Entities.TryGetValue(id, out var e))
                return (Mounts.RiderFeet(v.Current, v.Yaw, e.Kind, Mounts.Shaped((byte)e.ItemId, e.Breed), pillion: state.Passenger == player), v.Yaw);
        return null;
    }

    private bool _mountLampLit;

    /// <summary>Die Laternen an den Reittieren und an den Masten der Segelboote: Sie beleuchten Figuren, die nächste auch das Gelände.</summary>
    public void ShowMountLanterns(Vec3d eye)
    {
        int level = 0;
        Vec3d? near = null;
        double best = double.MaxValue;
        foreach (var (id, state) in _client.MountStates)
        {
            if (_client.MountLanterns.GetValueOrDefault(id) is not (> 0 and var lantern) || !_visuals.TryGetValue(id, out var v) || !v.IsAlive) continue;
            Shine(Mounts.LanternAt(v.Current, v.Yaw), lantern);
        }
        foreach (var b in _client.Boats.Values)
            if (b.Def.Lantern is { } place && _client.BoatLanterns.GetValueOrDefault(b.Id) is > 0 and var lantern)
                Shine(Boats.ToWorld(b.Position, b.Yaw, place), lantern);
        if (near is null && !_mountLampLit) return;
        _mountLampLit = near is not null;
        BlockMaterials.SetMountLamp(near is { } lamp ? _renderer.ToLocal(lamp) : Vector3.Zero, near is null ? 0 : level);

        void Shine(Vec3d at, ushort lantern)
        {
            int light = BlockRegistry.Emission(lantern);
            HandLights.Add((at, light));
            if ((at - eye).Length is var far && far < best) (near, best, level) = (at, far, light);
        }
    }

    private void ShowTack()
    {
        foreach (var (id, state) in _client.MountStates)
            if (_visuals.TryGetValue(id, out var v) && v.Animal is { } animal && v.IsAlive)
            {
                animal.Wear(state.Tack, _client.MountBlankets.GetValueOrDefault(id), _client.MountLanterns.GetValueOrDefault(id));
                animal.Carry(_client.MountGear.GetValueOrDefault(id), _client.Guns);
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
    private static readonly Dictionary<(EntityKind Kind, byte Variant, Tack Part, bool Bare), AnimalMeshes.Entry?> TackMeshes = new();
    private static readonly Dictionary<(EntityKind Kind, byte Variant, byte Blanket), AnimalMeshes.Entry?> BlanketMeshes = new();

    private static readonly Tack[] Parts =
    [
        Tack.Saddle, Tack.Bridle, Tack.Bags, Tack.Bags | Tack.SturdyBags, Tack.Pillion, Tack.Pillion | Tack.SturdyPillion,
        .. Enumerable.Range(0, Selfcraft.Core.Content.Riding.Tacks.Medals.Length).Select(d => Tack.Medallion | Mounts.WithDesign(d)),
        Tack.Bridle | Tack.Curb,
    ];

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

    /// <summary>Geschlecht und Rasse des Reittiers, für alles, was auf ihm liegt.</summary>
    private byte Shape => Mounts.Shaped(_who.Variant, _who.Breed);

    private MeshInstance3D? _blanket;

    /// <summary>Welche Satteldecke zu sehen ist (0: keine).</summary>
    public byte Blanket { get; private set; }

    public void Wear(Tack tack, byte blanket = 0, ushort lantern = 0)
    {
        if (blanket != Blanket) WearBlanket(blanket);
        if (lantern != Lantern) WearLantern(lantern);
        tack &= ~Tack.Tamed;
        if (tack == Worn && (tack == Tack.None || _tack.Count > 0)) return;
        Worn = tack;
        foreach (var part in Parts)
        {
            // von den Taschen, Sitzen und Medaillons zeigt sich genau das, was dran hängt
            var kind = (part & Tack.Bridle) != 0 ? Tack.Bridle | Tack.Curb : (part & Tack.Bags) != 0 ? Tack.Bags | Tack.SturdyBags : (part & Tack.Pillion) != 0 ? Tack.Pillion | Tack.SturdyPillion
                : (part & Tack.Medallion) != 0 ? Tack.Medallion | Tack.Design1 | Tack.Design2 : part;
            bool on = (tack & kind) == part;
            if (_tack.TryGetValue(part, out var node)) node.Visible = on;
            else if (on && TackMesh(_who.Kind, Shape, part, Blanket != 0) is { } entry) _tack[part] = Dress(entry);
        }
    }

    private MeshInstance3D Dress(AnimalMeshes.Entry entry)
    {
        var node = new MeshInstance3D { Mesh = entry.Mesh, Skin = entry.Skin, Skeleton = new NodePath("..") };
        _skeleton.AddChild(node);
        node.Put("item_light", _light);
        return node;
    }

    /// <summary>Die Satteldecke wechselt: Das Sattelzeug wird neu angezogen, denn der Sattel liegt auf ihr ohne eigenes Kissen.</summary>
    private void WearBlanket(byte blanket)
    {
        Blanket = blanket;
        _blanket?.QueueFree();
        _blanket = null;
        foreach (var node in _tack.Values) node.QueueFree();
        _tack.Clear();
        Worn = Tack.None;
        if (blanket == 0) return;
        var key = (_who.Kind, Shape, blanket);
        if (!BlanketMeshes.TryGetValue(key, out var entry))
            BlanketMeshes[key] = entry = AnimalFigures.BlanketFor(_who.Kind, Shape, blanket) is { } figure ? AnimalMeshes.Build(figure) : null;
        if (entry is not null) _blanket = Dress(entry);
    }

    private static readonly Dictionary<(EntityKind Kind, byte Variant, ushort Lantern), AnimalMeshes.Entry> LanternMeshes = new();

    private MeshInstance3D? _lantern;

    /// <summary>Welche Laterne am Hals zu sehen ist (0: keine).</summary>
    public ushort Lantern { get; private set; }

    private void WearLantern(ushort lantern)
    {
        Lantern = lantern;
        _lantern?.QueueFree();
        _lantern = null;
        if (lantern == 0) return;
        var key = (_who.Kind, Shape, lantern);
        if (!LanternMeshes.TryGetValue(key, out var entry)) LanternMeshes[key] = entry = AnimalMeshes.Build(AnimalFigures.LanternFor(_who.Kind, Shape, lantern));
        _lantern = Dress(entry);
    }

    private static AnimalMeshes.Entry? TackMesh(EntityKind kind, byte variant, Tack part, bool onBlanket)
    {
        bool bare = onBlanket && part == Tack.Saddle;
        if (!TackMeshes.TryGetValue((kind, variant, part, bare), out var entry))
            TackMeshes[(kind, variant, part, bare)] = entry = AnimalFigures.TackFor(kind, variant, part, bare) is { } figure ? AnimalMeshes.Build(figure) : null;
        return entry;
    }
}
