using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Was man einem Boot ansieht. <paramref name="Step"/> und <paramref name="Added"/>: Baufortschritt (<see cref="BoatDef.Steps"/>).
/// <paramref name="Stroke"/>: Stelle im Ruderzug (0 bis 1), <paramref name="Rudder"/>: Ausschlag nach rechts (−1 bis 1).
/// <paramref name="Wind"/>: Richtung im Rahmen des Boots, in die der Wind weht (Bogenmaß, 0 = nach vorn), <paramref name="Gust"/> seine Stärke (1 = mittel).
/// <paramref name="Fuel"/>: Vorrat des Antriebs, <paramref name="Load"/>: Fang im Schleppnetz (je 0 bis 1).
/// </summary>
public readonly record struct BoatLook(int Step, int Added, BoatFlags Flags, float Speed, float Stroke, float Rudder, float Power, float Wind, float Gust,
    float Fuel = 0, float Load = 0);

/// <summary>
/// Die Figur eines Boots: Rumpf, bewegte Teile, Wellen und Gischt. Ursprung in der Mitte des Bodens, vorne ist −Z. Die Formen kommen aus
/// <see cref="Models.Boat"/>, die Bewegung der Riemen, der Pinne und des Rads aus <see cref="BoatMotion"/> (dort greift auch die Figur zu).
/// Alles hängt an <see cref="Node"/>; wer das Boot wegnimmt, gibt nur diesen Knoten frei.
/// </summary>
public sealed partial class BoatRig
{
    /// <summary>So weit hebt sich das Tragflügelboot bei vollem Tempo aus dem Wasser (Blöcke), und ab welchem Anteil des Reisetempos.</summary>
    private const float FoilRise = 0.5f, FoilFrom = 0.42f, FoilFull = 0.8f;
    private const float SailBelly = 0.3f; // Bauch des Segels im mittleren Wind (Blöcke)

    private readonly BoatForm _form;
    private readonly Node3D _body = new();
    private readonly Dictionary<BoatMover, MeshInstance3D> _movers = new();
    private readonly MeshInstance3D? _mask;
    private readonly List<CpuParticles3D> _smoke = new();
    private (int Step, int Added) _built = (-1, -1);
    private int _sky = 15, _block;
    private float _rudder, _speed, _hoist, _net, _lift, _pitch, _roll, _boom, _belly, _flutter, _wheel, _screw, _winch;
    private double _time;
    private bool _first = true;

    public Node3D Node { get; } = new();
    public BoatDef Def { get; }

    /// <summary>Schwimmt es gerade? An Land wiegt es sich nicht und wirft keine Wellen.</summary>
    public bool Afloat { get; set; } = true;

    /// <summary>Sitzt jemand im Ausguck? Dann ist der Wimpel eingeholt, sonst wehte er ihm durch die Brust.</summary>
    public bool Lookout { get; set; }

    public BoatRig(BoatKind kind)
    {
        Def = Boats.Get(kind);
        _form = Models.Boat(kind);
        Node.AddChild(_body);
        foreach (var mover in _form.Movers)
        {
            var piece = new MeshInstance3D();
            _movers[mover] = piece;
            _body.AddChild(piece);
            var p = _form.Pivot(mover);
            piece.Position = new Vector3(p.X, p.Y, p.Z) / 16;
        }
        if (_form.Rim.Length > 0) _body.AddChild(_mask = new MeshInstance3D { Mesh = Lid(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        if (Def.Drive == BoatDrive.Steam)
            foreach (var top in Models.Funnels)
            {
                var smoke = FireRenderer.FunnelSmoke(new Vector3(top.X, top.Y, top.Z) / 16);
                _smoke.Add(smoke);
                _body.AddChild(smoke);
            }
        _collar = BuildCollar();
        _wakes.Add(new Wake((float)Def.HalfLength * 0.86f, 0, (float)Def.HalfWidth * 0.8f, 0.2f));
        if (Def.Kind == BoatKind.Foil) // abgehoben ziehen nur die Stelzen schmale Spuren
            foreach (int side in (ReadOnlySpan<int>)[1, -1]) _wakes.Add(new Wake(Models.FoilStrut.Z / 16, side * Models.FoilStrut.X / 16, 0.1f, 0.035f));
        foreach (var wake in _wakes) Node.AddChild(wake.Node);
        SetLight(15, 0);
    }

    /// <summary>Licht an der Stelle des Boots (0–15): Himmel und Lampen.</summary>
    public void SetLight(int sky, int block)
    {
        if (!_first && (sky, block) == (_sky, _block)) return;
        (_sky, _block) = (sky, block);
        foreach (var piece in _movers.Values) ItemMeshes.SetLight(piece, sky, block);
        LightNet(sky, block);
        ItemMeshes.SetLight(_collar, sky, block);
        foreach (var wake in _wakes) ItemMeshes.SetLight(wake.Node, sky, block);
    }

    /// <summary>
    /// Wo die Füße auf diesem Platz gerade sind, im Rahmen von <see cref="Node"/>: mit Wiegen, Neigung und dem Anheben des Tragflügelboots.
    /// Insassen an diese Stelle gesetzt, sitzen genau auf ihrer Bank und mit den Händen am Griff.
    /// </summary>
    public Transform3D Seat(int seat)
    {
        var at = Def.Place(seat);
        return _body.Transform * new Transform3D(Basis.Identity, new Vector3((float)at.X, (float)at.Y, (float)at.Z));
    }

    /// <summary>In jedem Bild: bewegte Teile, Segel, Rauch, Licht und Wellen stellen.</summary>
    public void Apply(in BoatLook look, double delta)
    {
        float dt = (float)Math.Min(delta, 0.1);
        _time += dt;
        if ((look.Step, look.Added) != _built) Rebuild(look.Step, look.Added);
        bool done = look.Step >= Def.Steps.Length;
        float ease = _first ? 1 : 1 - MathF.Exp(-dt * 7);
        _rudder += (look.Rudder - _rudder) * ease;
        float before = _speed;
        _speed += (look.Speed - _speed) * (_first ? 1 : 1 - MathF.Exp(-dt * 10));

        Trim(look, done, dt);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
            if (_movers.TryGetValue(side > 0 ? BoatMover.OarRight : BoatMover.OarLeft, out var oar)) oar.Basis = OarBasis(oar.Position, look.Stroke, _rudder, side);
        if (_movers.TryGetValue(BoatMover.Rudder, out var rudder)) rudder.Basis = new Basis(Vector3.Up, BoatMotion.RudderAngle(_rudder));
        if (_movers.TryGetValue(BoatMover.Helm, out var helm)) helm.Basis = new Basis(Vector3.Right, -BoatMotion.HelmTilt) * new Basis(Vector3.Back, -BoatMotion.HelmTurn(_rudder));
        PaddleSide = BoatMotion.PaddleSide(PaddleSide, look.Rudder, dt);
        Sail(look, dt);
        Engine(look, dt);
        Stock(look, dt, before); // BoatRig.Engine.cs
        Gear(look, dt);
        ShowFitted(look.Flags); // Steinanker, Webleinen (Content/Thrown)
        Water(look, dt, before);
        _first = false;
    }

    // ---------------- Lage ----------------

    /// <summary>Wiegen in kleinen Wellen, bei Fahrt den Bug etwas höher, in Kurven und unter Segel geneigt; Tragflügel heben es an.</summary>
    private void Trim(in BoatLook look, bool done, float dt)
    {
        float t = (float)_time, rate = MathF.Min(1, MathF.Abs(_speed) / (float)Def.Speed), size = 1.8f / (float)Def.HalfLength;
        float lift = 0, pitch = 0, roll = 0;
        if (Afloat || Hovering)
        {
            pitch = (0.010f * MathF.Sin(t * 1.3f) + 0.006f * MathF.Sin(t * 2.1f + 1)) * size;
            roll = (0.014f * MathF.Sin(t * 1.05f + 0.6f) + 0.007f * MathF.Sin(t * 1.9f)) * size;
            lift = 0.008f * MathF.Sin(t * 1.5f + 2);
            float turn = Math.Clamp(_rudder * _speed / (float)Def.Speed, -1, 1);
            switch (Def.Drive)
            {
                case BoatDrive.Battery: pitch += 0.035f * rate * (1 - 0.6f * rate); roll -= 0.11f * turn; break; // legt sich in die Kurve
                case BoatDrive.Sail: pitch += 0.012f * rate; roll += _hoist * -MathF.Sin(_boom) * 0.075f * Math.Clamp(look.Gust, 0, 1.5f) * (1 - _flutter); break;
                case BoatDrive.Steam: pitch += 0.008f * rate; roll += 0.02f * turn; break;
                default: pitch += 0.014f * rate; roll += 0.015f * turn; break;
            }
            if (Def.Kind == BoatKind.Foil && done) lift += FoilRise * Smooth((rate - FoilFrom) / (FoilFull - FoilFrom));
        }
        float ease = _first ? 1 : 1 - MathF.Exp(-dt * 3);
        _lift += (lift - _lift) * ease;
        if (Def.Kind == BoatKind.Foil)
        {
            _flying = Math.Clamp(_lift / FoilRise, 0, 1);
            foreach (var mover in FoilGear)
            {
                var p = _form.Pivot(mover);
                _movers[mover].Position = new Vector3(p.X, p.Y - _flying * Models.FoilDrop, p.Z) / 16;
            }
        }
        _pitch += (pitch - _pitch) * ease;
        _roll += (roll - _roll) * ease;
        // um die Wasserlinie gedreht, damit der Boden nicht zur Seite wandert
        if (Def.BreaksIce) RideIce(dt);
        var basis = new Basis(Vector3.Right, _pitch + _icePitch) * new Basis(Vector3.Back, _roll + _iceRoll);
        var around = new Vector3(0, (float)Def.Draft, 0);
        _body.Transform = new Transform3D(basis, around - basis * around + new Vector3(0, _lift + _iceLift, 0));
    }

    /// <summary>Der Riemen zeigt von der Hand durch die Dolle; auf dem Rückweg liegt das Blatt flach.</summary>
    private Basis OarBasis(Vector3 pivot, float stroke, float rudder, int side)
    {
        var hand = BoatMotion.OarHandle(stroke, rudder, side);
        var seat = Def.Seats[0];
        var grip = new Vector3(hand.X + (float)seat.X, hand.Y + (float)seat.Y, hand.Z + (float)seat.Z);
        var along = (pivot - grip).Normalized();
        var across = along.Cross(Vector3.Up).Normalized();
        return new Basis(along, across.Cross(along), across) * new Basis(Vector3.Right, side * BoatMotion.Feather(stroke));
    }

    // ---------------- Segel, Maschine, Netz ----------------

    private void Sail(in BoatLook look, float dt)
    {
        if (!_movers.TryGetValue(BoatMover.Boom, out var boom)) return;
        bool set = (look.Flags & BoatFlags.Sail) != 0 && look.Step >= Def.Steps.Length;
        _hoist = _first ? set ? 1 : 0 : Mathf.MoveToward(_hoist, set ? 1 : 0, dt / 1.1f);
        var (angle, belly, flutter) = BoatMotion.SailTrim(look.Wind, look.Gust);
        if (!set) angle = Models.BoomStowed + 0.04f * MathF.Sin((float)_time * 0.8f) * MathF.Min(1, look.Gust);
        float ease = _first ? 1 : 1 - MathF.Exp(-dt * 2.2f);
        _boom += (angle - _boom) * ease;
        _belly += (belly - _belly) * ease;
        _flutter += (flutter - _flutter) * ease;
        boom.Basis = new Basis(Vector3.Up, _boom);
        if (_movers.TryGetValue(BoatMover.Furled, out var furled)) { furled.Basis = boom.Basis; furled.Visible = _hoist < 0.45f; }
        _windClock = (_windClock + dt * (0.6f + 0.4f * look.Gust)) % 1000;
        float loose = MathF.Max(_flutter, _hoist < 1 && _hoist > 0 ? 0.7f : 0);
        var hoisted = Basis.FromScale(new Vector3(1, Math.Max(_hoist, 0.02f), 1));
        if (_movers.TryGetValue(BoatMover.Sail, out var sail))
        {
            sail.Visible = _hoist > 0.02f;
            sail.Basis = boom.Basis * hoisted;
            sail.Put("sail", new Vector3(_belly * SailBelly + 0.001f, loose, _windClock));
        }
        if (_movers.TryGetValue(BoatMover.Jib, out var jib))
        {
            jib.Visible = _hoist > 0.02f;
            var stay = Models.JibStay(Def.Kind);
            jib.Basis = new Basis(new Vector3(stay.X, stay.Y, stay.Z), _boom * 0.55f) * hoisted;
            jib.Put("sail", new Vector3(_belly * SailBelly * 0.65f + 0.001f, loose, _windClock + 0.4f));
        }
        Show(BoatMover.JibFurled, _hoist < 0.45f);
        if (_movers.TryGetValue(BoatMover.Pennant, out var pennant))
        {
            pennant.Visible = !Lookout;
            pennant.Basis = new Basis(Vector3.Up, look.Wind + MathF.PI) * new Basis(Vector3.Right, 0.5f * Smooth(1 - look.Gust * 1.6f)); // in der Flaute hängt er
            pennant.Put("sail", new Vector3(0.001f, 0.35f + 0.5f * MathF.Min(look.Gust, 1.3f), _windClock * 1.2f));
        }
        if (_movers.TryGetValue(BoatMover.Sheet, out var sheet)) // Schot: vom Deck zum Baum gespannt
        {
            var (deck, end) = Models.SheetLine(Def.Kind, _boom);
            var from = new Vector3(deck.X, deck.Y, deck.Z) / 16;
            var way = new Vector3(end.X, end.Y, end.Z) / 16 - from;
            float len = way.Length();
            var z = way / len;
            var x = Vector3.Up.Cross(z).Normalized();
            sheet.Transform = new Transform3D(new Basis(x, z.Cross(x), z * len), from);
        }
    }

    private float _windClock;

    /// <summary>Was mit den Tragflügeln nach unten ausfährt, und wie weit das Boot gerade abgehoben hat (0 bis 1).</summary>
    private static readonly BoatMover[] FoilGear = [BoatMover.Foils, BoatMover.Propeller, BoatMover.PropellerLeft, BoatMover.Rudder];
    private float _flying;

    private void Engine(in BoatLook look, float dt)
    {
        bool lit = (look.Flags & BoatFlags.Lit) != 0;
        Show(BoatMover.FireLit, lit);
        Show(BoatMover.FireOut, !lit);
        foreach (var smoke in _smoke)
            if (smoke.Emitting != lit) smoke.Emitting = lit;
        bool lamp = (look.Flags & BoatFlags.Lamp) != 0;
        Show(BoatMover.LampOn, lamp);
        Show(BoatMover.LampOff, !lamp);
        // Schaufelräder rollen auf dem Wasser ab, beim Wenden laufen sie verschieden schnell
        if (_movers.TryGetValue(BoatMover.WheelRight, out var right))
        {
            float radius = Models.PaddleWheelRadius / 16;
            _wheel -= (_speed * 1.15f) / radius * dt;
            _wheelTurn += _rudder * MathF.Min(1, look.Power) * 0.9f * dt;
            right.Basis = new Basis(Vector3.Right, _wheel + _wheelTurn);
            _movers[BoatMover.WheelLeft].Basis = new Basis(Vector3.Right, _wheel - _wheelTurn + MathF.PI / 8);
            if (_movers.TryGetValue(BoatMover.Crank, out var crank)) crank.Basis = new Basis(Vector3.Right, _wheel);
        }
        if (_movers.TryGetValue(BoatMover.Propeller, out var screw))
        {
            _screw = (_screw + (Def.Hovers ? FanTurn(look.Power, dt) : (_speed * 2.2f + (lit ? look.Power * 9 : 0)) * dt)) % MathF.Tau; // BoatRig.Hover.cs
            screw.Basis = new Basis(Vector3.Back, _screw);
            if (_movers.TryGetValue(BoatMover.PropellerLeft, out var other)) other.Basis = new Basis(Vector3.Back, -_screw);
        }
    }

    private float _wheelTurn;

    private void Gear(in BoatLook look, float dt)
    {
        Trawl(look, dt);
    }

    private void Show(BoatMover mover, bool visible)
    {
        if (_movers.TryGetValue(mover, out var piece)) piece.Visible = visible;
    }

    // ---------------- Bauen ----------------

    private void Rebuild(int step, int added)
    {
        _built = (step, added);
        foreach (var (mover, piece) in _movers) piece.Mesh = Shapes.Get(Def.Kind, mover, step, added, Def.Steps.Length);
        if (_mask is not null) _mask.Visible = step >= _form.TightStep;
    }

    /// <summary>Netze der Boote, je Teil und Baustand einmal gebaut und von allen gleichen Booten geteilt.</summary>
    private static class Shapes
    {
        private static readonly Dictionary<(BoatKind, BoatMover, int, int), ArrayMesh> Cache = new();

        public static ArrayMesh Get(BoatKind kind, BoatMover mover, int step, int added, int steps)
        {
            if (step >= steps) (step, added) = (steps, 0);
            if (Cache.TryGetValue((kind, mover, step, added), out var mesh)) return mesh;
            var data = new MeshData();
            var boxes = Models.Boat(kind).Boxes(mover, step, added);
            Models.Emit(data, boxes, 0, 0, 0, 1, 0);
            if (Models.IsCloth(mover)) Models.MarkSail(kind, mover, boxes, data);
            return Cache[(kind, mover, step, added)] = BlockMaterials.BoatMesh(data);
        }
    }

    private static ArrayMesh? _paddle;

    /// <summary>Das Paddel, wie es die Figur auf dem Floß führt: Knauf im Ursprung, das Blatt nach unten.</summary>
    public static ArrayMesh PaddleMesh()
    {
        if (_paddle is not null) return _paddle;
        var data = new MeshData();
        Models.Emit(data, Models.PaddleShape, 0, 0, 0, 1, 0);
        return _paddle = BlockMaterials.BoatMesh(data);
    }

    /// <summary>Der Deckel über dem Innenraum: ein flaches Vieleck innen am Rand des Rumpfs.</summary>
    private ArrayMesh Lid()
    {
        var rim = _form.Rim;
        float y = _form.Lid / 16;
        var v = new List<Vector3>();
        for (int i = 0; i + 1 < rim.Length; i++)
        {
            Vector3 a = new(-rim[i].W / 16, y, rim[i].Z / 16), b = new(rim[i].W / 16, y, rim[i].Z / 16),
                c = new(rim[i + 1].W / 16, y, rim[i + 1].Z / 16), d = new(-rim[i + 1].W / 16, y, rim[i + 1].Z / 16);
            v.AddRange([a, b, c, a, c, d]);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, BlockMaterials.HullMask);
        return mesh;
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
