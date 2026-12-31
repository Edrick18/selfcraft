using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Leine der Harpune und Seil am schlafenden Tier: ein Strang von der Hand des Spielers bis zu dem, was daran hängt. Der Server sagt nur,
/// wer am anderen Ende steht (<see cref="ClientEntity.Mark"/>). Dazu die Haltung schlafender Tiere: Sie legen sich auf die Seite und atmen.
/// </summary>
public partial class EntityRenderer
{
    /// <summary>Wo die Hand eines Spielers gerade ist (auch die eigene), null: nicht zu sehen.</summary>
    public Func<int, Vec3d?>? HandOf { get; set; }

    private readonly Dictionary<int, MeshInstance3D> _leashes = new();
    private readonly List<int> _loose = new();

    /// <summary>Halbe Dicke an der Hand (Blöcke): dicht vor dem Auge wirkt der Strang sonst wie ein Balken.</summary>
    private const float LeashAtHand = 0.16f / 16;

    /// <summary>Für den Probelauf: so viele Leinen und Seile sind gerade zu sehen.</summary>
    public int LeashCount => _leashes.Count;

    /// <summary>Für den Probelauf: Liegt dieses Tier und schläft?</summary>
    public bool Lies(int id) => _visuals.TryGetValue(id, out var v) && v.Animal is { Dozing: >= 1 };

    private void ShowLeashes()
    {
        _loose.Clear();
        foreach (var id in _leashes.Keys)
            if (!Holds(id)) _loose.Add(id);
        foreach (int id in _loose)
        {
            _leashes[id].QueueFree();
            _leashes.Remove(id);
        }
        foreach (var (id, v) in _visuals)
        {
            if (!_client.Entities.TryGetValue(id, out var e) || !Holds(id) || HandOf!(e.MarkPlayer) is not { } hand) continue;
            // am Geschoss hinten (die Spitze ist sein Ursprung), am Tier am Rumpf oder, wenn es liegt, knapp über dem Boden
            var at = v.IsShot ? v.Current - v.Heading * 0.95
                : v.Current + new Vec3d(0, v.Animal is { } a ? a.Dozing > 0 || !v.IsAlive ? a.HalfWidth : v.Height * 0.55 : 0.3, 0);
            if ((hand - at).Length < 0.2) continue;
            var light = (v.SkyLight / 15f, v.BlockLight / 15f);
            var origin = at.ToBlockPos();
            var m = new MeshData();
            Models.EmitWire(m, at, hand, origin, _ => light, Selfcraft.Core.World.Outfit.TileForLine, LeashAtHand);
            if (!_leashes.TryGetValue(id, out var node))
                AddChild(_leashes[id] = node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            node.Mesh = WireRenderer.ToMesh(m);
            node.Position = _renderer.ToLocal(origin);
        }
    }

    private bool Holds(int id) => HandOf is not null && _visuals.ContainsKey(id) && _client.Entities.TryGetValue(id, out var e)
        && e.Mark is EntityMark.Line or EntityMark.Rope && HandOf(e.MarkPlayer) is not null;

    /// <summary>
    /// Ein betäubtes Tier sinkt auf die Seite, liegt und atmet; wacht es auf, kommt es denselben Weg wieder hoch. <c>true</c>, solange es nicht
    /// auf den Beinen ist, dann geht es nicht.
    /// </summary>
    private static bool Doze(Visual v, ClientEntity e, double delta, double time)
    {
        bool asleep = e.Mark is EntityMark.Asleep or EntityMark.Rope || (e.Marks & Selfcraft.Core.Content.Animals.BeastMarks.Down) != 0;
        if (v.Animal is not { } animal || !asleep && animal.Dozing <= 0) return false;
        v.Hold();
        float roll = animal.Doze(asleep, delta, time);
        animal.Node.Rotation = new Vector3(0, 0, roll);
        animal.Node.Position = new Vector3(v.Side.X, v.Side.Y, 0) * MathF.Sin(roll);
        return animal.Dozing > 0;
    }
}
