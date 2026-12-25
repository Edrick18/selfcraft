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
/// Halfter und Führseil (Bronzezeit): Trägt ein Tier ein Halfter, sitzt es an seinem Kopf; führt es ein Spieler, hängt ein Seil vom Ring unter dem
/// Kinn bis in dessen Hand und schleift am Boden, wenn beide dicht beieinanderstehen. Am Göpel und vor dem Pflug bleibt nur das Halfter, die
/// Zugseile dort zeichnen <c>EntityRenderer.Gin.cs</c> und der Pflug selbst.
/// </summary>
public partial class EntityRenderer
{
    /// <summary>Wo ein Spieler das Führseil hält (auch der eigene), null: nicht zu sehen.</summary>
    public Func<int, Vec3d?>? LeadHandOf { get; set; }

    private readonly Dictionary<int, MeshInstance3D> _leads = new();

    /// <summary>Für den Probelauf: so viele Führseile sind gerade zu sehen.</summary>
    public int LeadCount => _leads.Count;

    /// <summary>Für den Probelauf: die Seile kurz unsichtbar machen, um zu messen, wo sie im Bild zu sehen sind.</summary>
    public bool LeadsHidden { get; set; }

    /// <summary>Für den Probelauf: die Punkte des Seils an diesem Tier, wie sie zuletzt gezeichnet wurden (Weltkoordinaten).</summary>
    public IReadOnlyList<Vec3d> LeadShown(int id) => _leadPaths.TryGetValue(id, out var path) && _leads.ContainsKey(id) ? path : [];

    private readonly Dictionary<int, Vec3d[]> _leadPaths = new();

    /// <summary>Für den Probelauf: Sitzt an diesem Tier ein Halfter, und wo ist der Ring?</summary>
    public Vec3d? HalterRing(int id) => _visuals.TryGetValue(id, out var v) ? RingOf(v) : null;

    private static Vec3d? RingOf(Visual v)
    {
        if (v.Animal?.HalterRing is not { } ring) return null;
        var at = v.Node.Basis * ring;
        return v.Current + new Vec3d(at.X, at.Y, at.Z);
    }

    private void ShowHalters()
    {
        _loose.Clear();
        foreach (int id in _leads.Keys)
            if (!_visuals.ContainsKey(id) || Leader(id) is null) _loose.Add(id);
        foreach (int id in _loose)
        {
            _leads[id].QueueFree();
            _leads.Remove(id);
            _leadPaths.Remove(id);
        }
        foreach (var (id, v) in _visuals)
        {
            if (v.Animal is not { } animal || !v.IsAlive || !_client.Entities.TryGetValue(id, out var e)) continue;
            if (animal.Harnessed != e.Harness is not null) animal.Harness(e.Harness is not null);
            if (Leader(id) is not { } hand || RingOf(v) is not { } ring) continue;
            if ((hand - ring).Length < 0.2) continue;
            var path = _leadPaths[id] = Draft.LeadPath(_client.World, ring, hand);
            var light = (v.SkyLight / 15f, v.BlockLight / 15f);
            var origin = ring.ToBlockPos();
            var m = new MeshData();
            Models.EmitWire(m, ring, hand, origin, _ => light, Draft.TileOf(Draft.HalterTiles + 2), LeashAtHand, Draft.LeadHalf, path.Length - 1, t => path[(int)Math.Round(t * (path.Length - 1))]);
            if (!_leads.TryGetValue(id, out var node))
                AddChild(_leads[id] = node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            node.Mesh = WireRenderer.ToMesh(m);
            node.Position = _renderer.ToLocal(origin);
            node.Visible = !LeadsHidden;
        }
    }

    /// <summary>Die Hand des Spielers, der dieses Tier am Seil hat; null, wenn es frei steht, arbeitet oder er nicht zu sehen ist.</summary>
    private Vec3d? Leader(int id) => LeadHandOf is not null && _client.Entities.TryGetValue(id, out var e)
        && e.Harness is { LedBy: > 0 and var leader, Work: DraftWork.None } && e.Mark is not (EntityMark.Rope or EntityMark.Line) ? LeadHandOf(leader) : null;
}

internal static partial class CreatureModels
{
    /// <summary>Schädel des Rinds: die lange Schnauze und die Hörner auf ihren Zapfen bleiben liegen.</summary>
    private static void CattleSkull(EntityRenderer.Visual v, Node3D root, float s, Color bone)
    {
        Box(v, root, new Vector3(0.14f, 0.1f, 0.24f) * s, new Vector3(0.02f, 0.055f, -0.63f) * s, bone.Darkened(0.03f));
        var horn = new Color(0.62f, 0.57f, 0.46f);
        foreach (int side in (int[])[-1, 1])
        {
            Piece(new Vector3(side * 0.2f, 0.12f, -0.36f), new Vector3(0.2f, 0.055f, 0.06f), new Vector3(0, side * 0.35f, 0), horn);
            Piece(new Vector3(side * 0.33f, 0.125f, -0.46f), new Vector3(0.05f, 0.05f, 0.2f), new Vector3(0.15f, side * 0.1f, 0), horn.Darkened(0.12f));
            Piece(new Vector3(side * 0.32f, 0.16f, -0.6f), new Vector3(0.034f, 0.034f, 0.13f), new Vector3(0.5f, side * -0.35f, 0), horn.Darkened(0.6f));
        }

        void Piece(Vector3 at, Vector3 size, Vector3 turn, Color color)
        {
            var mat = FigureMaterial.Create(color, size * s);
            v.Materials.Add((mat, color));
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size * s, Material = mat }, Position = (at + new Vector3(0.02f, 0, 0)) * s, Rotation = turn });
        }
    }
}
