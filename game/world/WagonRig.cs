using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Die Figur einer Lore oder Grubenlok. Ursprung auf dem Boden des Gleises unter der Mitte, vorn ist −Z. Die Formen kommen aus <see cref="Models"/>;
/// Räder und Stangen folgen der gerollten Strecke (<see cref="WagonView.Rolled"/>), nicht einer Uhr. Alles hängt an <see cref="Node"/>.
/// </summary>
public sealed class WagonRig
{
    /// <summary>So rasch klappt der Schornstein um und auf, und so rasch folgen Hebel, Zeiger und Wasserstand (Anteil je Sekunde).</summary>
    private const float FoldRate = 2.8f, Ease = 7;

    /// <summary>So lange quillt nach einem Auspuffschlag dichter Rauch nach (Sekunden).</summary>
    private const float PuffTime = 0.13f;

    private static readonly Dictionary<(WagonKind, int), ArrayMesh> Meshes = new();
    private static readonly Dictionary<(int Level, int Tile), ArrayMesh> Heaps = new();
    private static readonly LocoPart[] Fixed = [LocoPart.FireLit, LocoPart.FireOut, LocoPart.LampOn, LocoPart.LampOff, LocoPart.Bunker];

    private readonly List<MeshInstance3D> _pieces = new();
    private readonly MeshInstance3D[] _wheels = new MeshInstance3D[2]; // vorn, hinten
    private readonly Coupler[] _couplers;
    private readonly MeshInstance3D? _heap, _bench;
    private readonly Dictionary<(LocoPart Part, int Side), MeshInstance3D> _parts = new();
    private readonly CpuParticles3D? _smoke, _puff;
    private (int Level, int Tile) _heaped = (0, 0);
    private (int Sky, int Block) _light = (-1, -1);
    private float _fold, _lever, _steam, _water, _puffing;
    private double _chuff = double.NaN;
    private bool _first = true;

    /// <summary>Eine Kupplung: offen hängt die Kette, geschlossen zeigt die Lasche auf das Gelenk des Nachbarn.</summary>
    private readonly record struct Coupler(Node3D Node, MeshInstance3D Open, MeshInstance3D Shut);

    public Node3D Node { get; } = new();
    public WagonDef Def { get; }

    /// <summary>Drehwinkel der Räder um die X-Achse (Bogenmaß), für den Probelauf.</summary>
    public double WheelAngle { get; private set; }

    /// <summary>Wie weit der Schornstein umgeklappt ist (0 bis 1).</summary>
    public float Folded => _fold;

    public WagonRig(WagonKind kind)
    {
        Def = Wagons.Get(kind);
        bool loco = kind == WagonKind.Loco;
        Piece(Node, Shape(kind, 0, () => loco ? Models.LocoFrame : Models.CartFrame));
        float hub = (float)(Track.RailTop + Def.WheelRadius);
        for (int i = 0; i < 2; i++)
        {
            bool back = i == 1;
            _wheels[i] = Piece(Node, Shape(kind, 1 + i, () => Models.WagonWheels(kind, back)), new Vector3(0, hub, (back ? 1 : -1) * (float)Def.Axle));
        }
        _couplers = new Coupler[2];
        for (int i = 0; i < 2; i++)
        {
            var node = new Node3D { Position = Pivot(i == 0 ? 1 : -1) };
            Node.AddChild(node);
            _couplers[i] = new Coupler(node, Piece(node, Shape(kind, 3, () => Models.WagonCoupling(kind, false))), Piece(node, Shape(kind, 4, () => Models.WagonCoupling(kind, true))));
        }
        if (!loco)
        {
            _heap = Piece(Node, null);
            _bench = Piece(Node, Shape(kind, 5, () => Models.CartBench));
            return;
        }
        foreach (var part in Fixed) Part(part, 0, default);
        foreach (var part in (LocoPart[])[LocoPart.Chimney, LocoPart.Lever, LocoPart.Needle, LocoPart.WaterColumn]) Part(part, 0, Px(Models.LocoPivot(part)));
        foreach (int side in (int[])[1, -1])
        foreach (var part in (LocoPart[])[LocoPart.CouplingRod, LocoPart.MainRod, LocoPart.Crosshead]) Part(part, side, default);
        var mouth = Px(Models.ChimneyMouth);
        var chimney = _parts[(LocoPart.Chimney, 0)];
        chimney.AddChild(_smoke = FireRenderer.TrainSmoke(mouth, heavy: false));
        chimney.AddChild(_puff = FireRenderer.TrainSmoke(mouth, heavy: true));

        void Part(LocoPart part, int side, Vector3 at) => _parts[(part, side)] = Piece(Node, Shape(kind, 10 + (int)part, () => Models.LocoForm(part)), at);
    }

    private static Vector3 Px(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z) / 16;

    private MeshInstance3D Piece(Node3D parent, ArrayMesh? mesh, Vector3 at = default)
    {
        var piece = new MeshInstance3D { Mesh = mesh, Position = at };
        parent.AddChild(piece);
        _pieces.Add(piece);
        return piece;
    }

    private static ArrayMesh Shape(WagonKind kind, int key, Func<IReadOnlyList<ModelBox>> form)
    {
        if (Meshes.TryGetValue((kind, key), out var mesh)) return mesh;
        return Meshes[(kind, key)] = Built(form());
    }

    private static ArrayMesh Built(IReadOnlyList<ModelBox> boxes)
    {
        var data = new MeshData();
        Models.Emit(data, boxes, 0, 0, 0, 1, 0);
        return BlockMaterials.BoatMesh(data);
    }

    /// <summary>Licht an der Stelle des Fahrzeugs (0–15): Himmel und Lampen.</summary>
    public void SetLight(int sky, int block)
    {
        if (_light == (sky, block)) return;
        _light = (sky, block);
        foreach (var piece in _pieces) ItemMeshes.SetLight(piece, sky, block);
    }

    /// <summary>Gelenk der Kupplung im Rahmen des Fahrzeugs; <paramref name="end"/> 1 vorn, −1 hinten.</summary>
    public Vector3 Pivot(int end) => new(0, Models.CouplingY / 16, -end * Models.CouplingZ(Def.Kind) / 16);

    /// <summary>Kupplung stellen. <paramref name="mate"/>: Gelenk des Nachbarn im Raum von Godot, null: offen.</summary>
    public void Couple(int end, Vector3? mate, float reach)
    {
        var c = _couplers[end > 0 ? 0 : 1];
        (c.Open.Visible, c.Shut.Visible) = (mate is null, mate is not null);
        var home = new Basis(Vector3.Up, end > 0 ? 0 : MathF.PI);
        if (mate is not { } there)
        {
            c.Node.Basis = home;
            return;
        }
        var way = Node.Transform.AffineInverse() * there - c.Node.Position;
        float far = way.Length();
        if (far < 0.05f) return;
        var z = -way / far;
        var x = Vector3.Up.Cross(z).Normalized();
        // beide Laschen treffen sich in der Mitte; im Bogen stehen die Fahrzeuge einen Hauch näher beieinander
        c.Node.Basis = new Basis(x, z.Cross(x), z * (far / reach));
    }

    /// <summary>Die Laterne im Raum von Godot: Ort und Richtung.</summary>
    public (Vector3 At, Vector3 Ahead) Lamp()
    {
        var t = Node.Transform;
        return (t * (Px(Models.LocoLamp) + new Vector3(0, 0, -0.12f)), (t.Basis * new Vector3(0, -0.24f, -1)).Normalized());
    }

    /// <summary>In jedem Bild: Räder, Stangen, Ladung, Anzeigen und Rauch stellen. <paramref name="fold"/>: Über dem Schornstein ist kein Platz.</summary>
    public void Apply(WagonView w, bool fold, double delta)
    {
        float dt = (float)Math.Min(delta, 0.1), ease = _first ? 1 : 1 - MathF.Exp(-dt * Ease);
        WheelAngle = -w.Rolled / Def.WheelRadius;
        float angle = (float)(WheelAngle % Math.Tau);
        foreach (var wheel in _wheels) wheel.Basis = new Basis(Vector3.Right, angle);
        if (_heap is not null)
        {
            _bench!.Visible = w.Rider != 0;
            var now = (Models.HeapLevel(w.Fill), w.Cargo == 0 ? 0 : Models.CargoTile(w.Cargo));
            if (now != _heaped)
            {
                _heaped = now;
                _heap.Mesh = now.Item1 == 0 || w.Cargo == 0 ? null : Heap(now.Item1, now.Item2);
            }
        }
        if (Def.Kind == WagonKind.Loco) Engine(w, angle, fold, dt, ease);
        _first = false;
    }

    private static ArrayMesh Heap(int level, int tile) =>
        Heaps.TryGetValue((level, tile), out var mesh) ? mesh : Heaps[(level, tile)] = Built(Models.CartHeap(level, tile));

    private void Engine(WagonView w, float angle, bool fold, float dt, float ease)
    {
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            var gear = Models.LocoGear(side, angle);
            _parts[(LocoPart.CouplingRod, side)].Position = Px(gear.Coupling);
            _parts[(LocoPart.MainRod, side)].Transform = new Transform3D(new Basis(Vector3.Right, gear.Tilt), Px(gear.Main));
            _parts[(LocoPart.Crosshead, side)].Position = Px(gear.Crosshead);
        }
        _fold = _first ? fold ? 1 : 0 : Mathf.MoveToward(_fold, fold ? 1 : 0, dt * FoldRate);
        _parts[(LocoPart.Chimney, 0)].Basis = new Basis(Vector3.Right, Mathf.SmoothStep(0, 1, _fold) * MathF.PI / 2);
        _lever += (w.Lever - _lever) * ease;
        _parts[(LocoPart.Lever, 0)].Basis = new Basis(Vector3.Right, -_lever * Models.LeverTilt);
        _steam += (w.Steam - _steam) * ease;
        // der Zeiger zittert unter Last mit den Schlägen
        float tremble = w.Work > 0.02f ? 0.025f * MathF.Sin(angle * 2) : 0;
        _parts[(LocoPart.Needle, 0)].Basis = new Basis(Vector3.Back, -Models.NeedleAngle(_steam) + tremble);
        _water += (w.Water - _water) * ease;
        _parts[(LocoPart.WaterColumn, 0)].Basis = Basis.FromScale(new Vector3(1, Math.Max(_water, 0.02f), 1));
        Show(LocoPart.FireLit, w.Lit);
        Show(LocoPart.FireOut, !w.Lit);
        Show(LocoPart.LampOn, w.Lit);
        Show(LocoPart.LampOff, !w.Lit);
        Show(LocoPart.Bunker, w.Fuel > 0.02f);
        if (_smoke!.Emitting != w.Lit) _smoke.Emitting = w.Lit;
        // Auspuffschläge: je Achtelstrecke wie beim Klang (WagonNoise)
        double beat = Math.Floor((w.Rolled + w.Id * 0.37) / Selfcraft.Core.Audio.WagonNoise.ChuffEvery);
        if (!double.IsNaN(_chuff) && beat != _chuff && w.Work > 0.02f && w.Steam > Wagons.LeastSteam) _puffing = PuffTime * (0.6f + w.Work);
        _chuff = beat;
        _puffing -= dt;
        bool puff = _puffing > 0;
        if (_puff!.Emitting != puff) _puff.Emitting = puff;
    }

    private void Show(LocoPart part, bool on) => _parts[(part, 0)].Visible = on;
}
