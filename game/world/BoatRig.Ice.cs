using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Der Bug im Eis: Er schiebt sich hinauf, es knackt, die Decke bricht, er sackt durch und wippt nach. Dabei splittert es, und Platten kippen an
/// der Bordwand hoch (<see cref="BowSlab"/>). Wie viel Eis vor dem Bug liegt, sieht <see cref="EntityRenderer"/> nach.
/// </summary>
public sealed partial class BoatRig
{
    /// <summary>So viel Weg liegt zwischen zwei Brüchen (Blöcke, kürzester und längster), und bei welchem Anteil davon es knackt und bricht.</summary>
    private const float BreakShort = 2.2f, BreakLong = 3.6f, CrackAt = 0.5f, BreakAt = 0.74f;

    /// <summary>So hoch neigt sich der Bug (Bogenmaß) und hebt sich das Boot (Blöcke), ehe es bricht.</summary>
    private const float IcePitch = 0.085f, IceLift = 0.07f;

    private const int SlabMax = 14;

    /// <summary>Welcher Teil der Breite vor dem Bug noch festes Eis hat (0 bis 1), und ob Schnee darauf liegt.</summary>
    public float IceAtBow { get; set; }
    public bool IceIsSnowy { get; set; }

    private readonly List<(BowSlab Slab, MeshInstance3D Node)> _slabs = new();
    private readonly Random _iceRng = new();
    private float _ice, _iceWay, _icePeriod = BreakShort, _iceRise, _iceFall, _icePitch, _iceLift, _iceRoll, _iceLean, _crack, _crush;
    private bool _cracked, _broke;
    private Vector3 _slabsFrom;

    public float TakeCrack() => Take(ref _crack);
    public float TakeCrush() => Take(ref _crush);

    private static float Take(ref float noise)
    {
        float n = noise;
        noise = 0;
        return n;
    }

    private float Dice(float lo, float hi) => lo + (float)_iceRng.NextDouble() * (hi - lo);

    private void RideIce(float dt)
    {
        _ice += (IceAtBow - _ice) * MathF.Min(1, dt * 5);
        if (_ice < 0.01f) _ice = 0;
        float want = 0, pace = MathF.Abs(_speed);
        if (_ice > 0.05f && Afloat)
        {
            _iceWay += pace * dt / _icePeriod;
            if (_iceWay >= 1) (_iceWay, _icePeriod, _cracked, _broke, _iceLean) = (0, Dice(BreakShort, BreakLong), false, false, Dice(-0.02f, 0.02f));
            if (!_cracked && _iceWay > CrackAt) (_cracked, _crack) = (true, 0.55f + 0.45f * _ice);
            if (!_broke && _iceWay > BreakAt)
            {
                _broke = true;
                Shatter(pace);
            }
            want = _iceWay < BreakAt ? Smooth(_iceWay / BreakAt) * _ice : 0;
        }
        // Hinauf folgt er dem Eis, hinunter fällt er und wippt nach (weiche Feder)
        for (float left = dt; left > 0; left -= 1 / 120f)
        {
            float h = MathF.Min(left, 1 / 120f);
            _iceFall += ((want - _iceRise) * 100 - _iceFall * 8.5f) * h;
            _iceRise += _iceFall * h;
        }
        if (want == 0 && MathF.Abs(_iceRise) < 0.002f && MathF.Abs(_iceFall) < 0.02f) _iceRise = _iceFall = 0;
        (_icePitch, _iceLift, _iceRoll) = (IceWay * IcePitch * _iceRise, IceLift * _iceRise, _iceLean * _iceRise);
        MoveSlabs(dt);
    }

    /// <summary>1: Es bricht mit dem Bug voraus, −1: mit dem Heck.</summary>
    private int IceWay => _speed < -0.1f ? -1 : 1;

    /// <summary>Die Decke bricht: Krachen, Splitter ringsum am Bug, und ein paar Platten stellen sich auf.</summary>
    private void Shatter(float pace)
    {
        float hard = Math.Clamp(pace / 5, 0.35f, 1);
        _crush = (0.5f + 0.5f * hard) * MathF.Max(0.5f, _ice);
        if (!Node.IsInsideTree()) return;
        var g = Node.GlobalTransform;
        if (ParticleRenderer.Boats is { } drops) drops.IceBreaks(Def, g, -g.Basis.Z * _speed, IceWay, hard, IceIsSnowy, _iceRng, ((byte)_sky, (byte)_block));
        var at = Node.GlobalPosition;
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 2 + _iceRng.Next(2); i++) FreeSlab()?.Rise(Def, new(at.X, at.Y, at.Z), Node.GlobalRotation.Y, side, IceWay, _iceRng);
        foreach (var (slab, node) in _slabs)
        {
            if (slab.Done || node.Visible) continue;
            node.Mesh = SlabMesh(slab.Variant, IceIsSnowy);
            ItemMeshes.SetLight(node, _sky, _block);
        }
    }

    private BowSlab? FreeSlab()
    {
        foreach (var (slab, _) in _slabs)
            if (slab.Done) return slab;
        if (_slabs.Count >= SlabMax) return null;
        var node = new MeshInstance3D { TopLevel = true, Visible = false };
        Node.AddChild(node);
        _slabs.Add((new BowSlab(), node));
        return _slabs[^1].Slab;
    }

    private void MoveSlabs(float dt)
    {
        if (!Node.IsInsideTree()) return;
        var at = Node.GlobalPosition;
        bool jumped = at.DistanceSquaredTo(_slabsFrom) > 4 * 4; // der Nullpunkt der Szene ist gewandert, oder das Boot wurde versetzt
        _slabsFrom = at;
        foreach (var (slab, node) in _slabs)
        {
            if (slab.Done && !node.Visible) continue;
            if (jumped) slab.Vanish();
            var pose = slab.Step(dt, Def, new(at.X, at.Y, at.Z), Node.GlobalRotation.Y);
            node.Visible = pose is not null;
            if (pose is not { } p) continue;
            node.GlobalTransform = new Transform3D(new Basis(Of(p.X), Of(p.Y), Of(p.Z)), Of(p.At));
        }
    }

    private static Vector3 Of(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>Umriss des Rumpfs, wie er gerade liegt: Darin sind keine Schollen zu sehen.</summary>
    public HullShape Hull
    {
        get
        {
            var at = Node.GlobalPosition;
            _outline ??= Outline();
            return new HullShape(new Vector4(at.X, at.Y, at.Z, Node.GlobalRotation.Y), _outline.Value.Size, _outline.Value.Bend);
        }
    }

    private (Vector4 Size, Vector4 Bend)? _outline;

    /// <summary>Länge des Bugs und des Hecks und halbe Breite, dazu wie bauchig beide sind, abgelesen auf vier Fünfteln der Länge.</summary>
    private (Vector4 Size, Vector4 Bend) Outline()
    {
        float bow = (float)Def.HalfLength, stern = bow, wide = (float)Def.HalfWidth;
        if (_form.Rim is not { Length: > 0 } rim) return (new Vector4(bow, stern, wide, 0), new Vector4(12, 12, 0, 0)); // Floß: fast ein Rechteck
        (bow, stern, wide) = (-rim[0].Z / 16, rim[^1].Z / 16, 0);
        foreach (var (_, w) in rim) wide = MathF.Max(wide, w / 16);
        float Bend(float end)
        {
            float share = Math.Clamp(BowIce.Edge(Def, end * 0.8f) / BowIce.Edge(Def, 0), 0.2f, 0.97f);
            return MathF.Log(1 - share * share) / MathF.Log(0.8f);
        }
        return (new Vector4(bow, stern, wide, 0), new Vector4(Bend(-bow), Bend(stern), 0, 0));
    }

    private static readonly Dictionary<(int, bool), ArrayMesh> SlabMeshes = new();

    private static ArrayMesh SlabMesh(int variant, bool snowy)
    {
        if (SlabMeshes.TryGetValue((variant, snowy), out var mesh)) return mesh;
        var data = new MeshData();
        Models.Emit(data, Models.IceSlab(variant, snowy), 0, 0, 0, 1, 0);
        return SlabMeshes[(variant, snowy)] = BlockMaterials.BoatMesh(data);
    }
}
