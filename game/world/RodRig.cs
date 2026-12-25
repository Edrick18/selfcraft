using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Eine Angelrute aus Gliedern (<see cref="RodForm"/>): Jedes Glied hängt am Ende des vorigen und kippt für sich, zur Spitze hin immer
/// mehr. Ursprung ist die Faust, die Rute steht entlang +Y, die Schnur läuft an der Seite −Z. In der eigenen Hand und bei Mitspielern dieselbe. Spule,
/// Zahnrad und Kurbel drehen mit der Schnur, das Glöckchen hängt immer nach unten und schwingt.
/// </summary>
public sealed partial class RodRig : Node3D
{
    private static readonly Dictionary<RodLook, (ArrayMesh[] Joints, ArrayMesh[] Parts)> Meshes = new();

    private readonly RodForm _form;
    private readonly float[] _share;
    private readonly Node3D[] _joints;
    private readonly Basis[] _grown;
    private readonly List<GeometryInstance3D> _drawn = new();
    private readonly List<(RodPiece Piece, MeshInstance3D Node)> _moving = new();
    private readonly Node3D _tip = new();
    private FishingPhase _phase;
    private double _swing, _swingAt, _tug;

    public RodMotion Motion { get; } = new();

    /// <summary>Welche Rute das ist.</summary>
    public RodDef Def { get; }

    public RodRig(RodDef rod)
    {
        Def = rod;
        _form = Models.RodFormOf(rod.Look);
        if (!Meshes.TryGetValue(rod.Look, out var meshes))
        {
            meshes = (new ArrayMesh[_form.Joints], new ArrayMesh[_form.Parts.Count]);
            for (int j = 0; j < _form.Joints; j++) meshes.Joints[j] = MeshOf(_form.Joint(j));
            for (int k = 0; k < _form.Parts.Count; k++) meshes.Parts[k] = MeshOf(_form.Parts[k].Boxes);
            Meshes[rod.Look] = meshes;
        }
        _share = Shares(_form.Joints, _form.Limber);
        _joints = new Node3D[_form.Joints];
        _grown = new Basis[_form.Joints];
        Node3D parent = this;
        for (int j = 0; j < _joints.Length; j++)
        {
            var (x, z) = _form.Crook(j);
            _grown[j] = Basis.FromEuler(new Vector3(Mathf.DegToRad(x), 0, Mathf.DegToRad(z)));
            _joints[j] = new Node3D { Position = new Vector3(0, j == 0 ? 0 : _form.JointLength / 16, 0), Basis = _grown[j] };
            Draw(_joints[j], meshes.Joints[j]);
            parent.AddChild(_joints[j]);
            parent = _joints[j];
        }
        _tip.Position = new Vector3(0, _form.Tip.Y, _form.Tip.Z) / 16;
        parent.AddChild(_tip);
        for (int k = 0; k < _form.Parts.Count; k++)
        {
            var part = _form.Parts[k];
            var node = Draw(_joints[part.Joint], meshes.Parts[k]);
            node.Position = new Vector3(part.X, part.Y, part.Z) / 16;
            if (part.Piece != RodPiece.Fixed) _moving.Add((part.Piece, node));
        }
    }

    private MeshInstance3D Draw(Node3D on, ArrayMesh mesh)
    {
        var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        on.AddChild(node);
        _drawn.Add(node);
        return node;
    }

    internal static ArrayMesh MeshOf(IReadOnlyList<ModelBox> boxes)
    {
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, Models.AnglingMesh(boxes));
        return mesh;
    }

    private static float[] Shares(int joints, float limber)
    {
        var share = new float[joints];
        float sum = 0;
        for (int j = 1; j < share.Length; j++) sum += share[j] = MathF.Pow(j / (share.Length - 1f), limber);
        for (int j = 1; j < share.Length; j++) share[j] /= sum;
        return share;
    }

    /// <summary>Wo die Schnur die Rute verlässt (Godot-Raum).</summary>
    public Vector3 Tip => _tip.GlobalPosition;

    /// <summary>Wo die Rute verläuft, vom Griff zur Spitze hin (Godot-Raum).</summary>
    public IEnumerable<Vector3> Along
    {
        get { foreach (var joint in _joints) yield return joint.GlobalPosition; }
    }

    /// <summary>Wohin die Schnur quer zur Rute zieht, im Rahmen der Rute; zeigt sie auf den Fisch, biegt sich nichts.</summary>
    public (double X, double Z) PullToward(Vector3 target)
    {
        var way = (GlobalBasis.Inverse() * (target - GlobalPosition)).Normalized();
        return (Math.Clamp(way.X * 1.25, -1, 1), Math.Clamp(way.Z * 1.25, -1, 1));
    }

    /// <summary>Eingeholte Schnur (Blöcke), so weit ist die Kurbel gedreht, und wie lang die Schnur zuletzt war (0: keine draußen).</summary>
    public double Wound { get; private set; }

    public double Cranked { get; private set; }

    private double _long;

    /// <summary>
    /// Die Schnur geht bis hierher (null: keine draußen): Danach dreht sich die Spule. Die Kurbel geht nur mit, wenn die Hand einholt; rutscht die Bremse,
    /// dreht sie leer, während die Spule rückwärts läuft. <paramref name="cranking"/> null: Man weiß es nicht, dann zählt, ob Schnur hereinkommt.
    /// </summary>
    public void Follow(Vector3? end, bool? cranking, double delta)
    {
        if (end is not { } far)
        {
            _long = 0;
            return;
        }
        double length = (far - Tip).Length(), got = _long > 0 ? Math.Clamp(_long - length, -1, 1) : 0;
        _long = length;
        Wound += got;
        if (cranking ?? got > 0.4 * delta) Cranked += Math.Max(got, cranking == true ? Def.Reel * 0.4 * delta : 0);
    }

    /// <summary>Glieder nach <see cref="Motion"/> stellen, Spule, Rad und Kurbel nach der Schnur, das Glöckchen nach dem Lot.</summary>
    public void Pose(double delta)
    {
        if (Def.Ground && _phase == FishingPhase.Bite && (_tug -= delta) <= 0) // solange er am Köder zerrt, schlägt die Spitze immer wieder aus
        {
            _tug = 0.32;
            Kick(8);
        }
        var (x, z) = Motion.Bend;
        float amount = MathF.Sqrt(x * x + z * z);
        var axis = amount < 1e-4f ? Vector3.Right : new Vector3(z, 0, -x) / amount; // die Spitze kippt nach (x, z)
        for (int j = 1; j < _joints.Length; j++) _joints[j].Basis = new Basis(axis, Math.Min(amount, 1.25f) * _form.Bend * _share[j]) * _grown[j];
        const double cogs = Models.ReelTeeth / (double)Models.ReelGearTeeth;
        foreach (var (piece, node) in _moving)
            switch (piece)
            {
                case RodPiece.Winder: node.Rotation = new Vector3((float)(Wound * _form.Wind % Math.Tau), 0, 0); break;
                case RodPiece.Gear: node.Rotation = new Vector3((float)(-Wound * _form.Wind * cogs % Math.Tau), 0, 0); break;
                case RodPiece.Crank: node.Rotation = new Vector3((float)(-Cranked * _form.Wind * cogs % Math.Tau), 0, 0); break;
                case RodPiece.Bell: Hang(node, delta); break;
            }
    }

    /// <summary>Das Glöckchen: senkrecht unter seiner Öse, es schwingt nach jedem Ruck aus.</summary>
    private void Hang(Node3D bell, double delta)
    {
        if (!bell.IsInsideTree()) return;
        _swing = _phase == FishingPhase.Bite ? Math.Max(_swing, 1) : _phase == FishingPhase.Fight ? Math.Max(_swing, 0.35 * Motion.BendAmount) : _swing;
        _swing *= Math.Exp(-2.4 * delta);
        _swingAt += delta * 31;
        var across = GlobalBasis.X with { Y = 0 };
        across = across.LengthSquared() < 1e-4f ? Vector3.Right : across.Normalized();
        float size = GlobalBasis.Scale.X, angle = (float)(_swing * 0.85 * Math.Sin(_swingAt));
        var hanging = new Basis(across, Vector3.Up, across.Cross(Vector3.Up));
        bell.GlobalBasis = (hanging * new Basis(Vector3.Back, angle) * new Basis(Vector3.Right, angle * 0.4f)).Scaled(Vector3.One * size);
    }

    public void SetHeldLight(float brightness)
    {
        foreach (var part in _drawn) ItemMeshes.SetHeldLight(part, brightness);
    }

    /// <summary>Was am anderen Ende geschieht, spürt man in der Spitze: Zupfen, Abtauchen, Reißen.</summary>
    public void Feel(FishingPhase before, FishingPhase now)
    {
        _phase = now;
        double kick = now switch
        {
            FishingPhase.Nibble => 1.6, FishingPhase.Bite => 4.5, FishingPhase.Fight => 7,
            FishingPhase.Lost => -13,
            FishingPhase.Waiting when before == FishingPhase.Fight => -8,
            _ => 0,
        };
        if (Def.Ground && now is (FishingPhase.Nibble or FishingPhase.Bite)) // die feine Zitterspitze zeigt mehr
        {
            kick *= 2.2;
            _swing = Math.Max(_swing, now == FishingPhase.Bite ? 1.1 : 0.5);
            _tug = 0.3;
        }
        if (kick != 0) Kick(kick);
    }

    /// <summary>Ruck in die Richtung, in die sie gebogen ist.</summary>
    private void Kick(double by)
    {
        var (x, z) = Motion.Bend;
        float length = MathF.Max(0.05f, MathF.Sqrt(x * x + z * z));
        Motion.Kick(x / length * by, z / length * by);
    }

    /// <summary>Für den Probelauf: wie weit die Spitze gegen den Griff gekippt ist (Grad), und wie weit das Glöckchen ausschlägt (0 bis etwa 1).</summary>
    public float BentDegrees => Mathf.RadToDeg((GlobalBasis.Orthonormalized().Y).AngleTo(_joints[^1].GlobalBasis.Orthonormalized().Y));

    public double Swinging => _swing;
}
