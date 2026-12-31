using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Wasser um das Boot, nach Tempo: ein Kragen aus Schaum am Rumpf, der sich vorn zur Bugwelle aufwirft, das Kielwasser als Band hinter dem Heck
/// (es bleibt in der Welt liegen, wo das Boot fuhr), Tropfen vom Riemen und Gischt am Bug schneller Boote.
/// </summary>
public sealed partial class BoatRig
{
    private const float WakeStep = 0.3f;     // so weit fährt das Heck zwischen zwei Stellen des Kielwassers
    private const float WakeLife = 5;        // Sekunden, bis es vergangen ist
    private const int WakeMax = 48;
    private const float WakeMin = 0.5f;      // darunter hinterlässt es nichts
    private const float Above = 0.015f;      // Schaum liegt so weit über der Wasserfläche

    private readonly record struct WakePoint(Vector3 At, Vector3 Right, float Speed, double Born);

    /// <summary>
    /// Ein Band Kielwasser: beginnt im Rahmen des Boots an der Stelle <paramref name="z"/>, <paramref name="x"/> neben der Mitte, <paramref name="half"/>
    /// breit nach jeder Seite und läuft je Sekunde und Tempo um <paramref name="spread"/> auseinander.
    /// Wie alt, breit und stark es an jeder Stelle ist, rechnet der Shader (<see cref="BlockMaterials.Foam"/>). Das Netz behält seine Größe, neu
    /// geschrieben wird es nur, wenn eine Stelle dazukommt oder vergeht; die Reihe am Heck wandert über Werte je Stück mit.
    /// </summary>
    private sealed class Wake(float z, float x, float half, float spread)
    {
        private const int Across = 5, Rows = WakeMax + 1, Points = Rows * Across;
        private const float Live = -1; // Tempo der Reihen, die am Heck hängen

        public readonly float Z = z, X = x;
        public readonly List<WakePoint> Trail = new();
        public readonly MeshInstance3D Node = new() { TopLevel = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        private ArrayMesh? _mesh;
        private byte[] _places = [], _values = [];
        private int _stride, _custom;
        private bool _foams, _shown;

        /// <summary>In jedem Bild: das Band endet hier.</summary>
        public void Follow(Vector3 stern, Vector3 right, float pace, double now)
        {
            bool shown = Trail.Count > 0 && (_foams || pace > WakeMin);
            if (shown != _shown) Node.Visible = _shown = shown;
            if (!shown) return;
            if (_mesh is null) Write(stern);
            Node.Put("wake_at", new Vector4(stern.X, stern.Y, stern.Z, (float)now));
            Node.Put("wake_side", new Vector3(right.X, right.Z, pace));
        }

        /// <summary>Die Stellen haben sich geändert.</summary>
        public void Write(Vector3 stern)
        {
            _foams = false;
            foreach (var p in Trail) _foams |= p.Speed > WakeMin;
            if (_mesh is null)
            {
                if (!_foams) return; // wer nie Fahrt macht, braucht keins
                Build();
            }
            var box = new Aabb(stern, Vector3.Zero);
            for (int row = 0; row < Rows; row++)
            {
                bool live = row >= Trail.Count;
                var p = live ? new WakePoint(stern, Vector3.Zero, Live, 0) : Trail[row];
                box = box.Expand(p.At);
                for (int k = 0; k < Across; k++)
                {
                    int i = row * Across + k;
                    var place = MemoryMarshal.Cast<byte, float>(_places.AsSpan(i * 12, 12));
                    (place[0], place[1], place[2]) = (p.At.X, p.At.Y, p.At.Z);
                    var value = MemoryMarshal.Cast<byte, float>(_values.AsSpan(i * _stride + _custom, 16));
                    (value[0], value[1], value[2], value[3]) = (p.Right.X, p.Right.Z, p.Speed, (float)p.Born);
                }
            }
            _mesh!.SurfaceUpdateVertexRegion(0, 0, _places);
            _mesh.SurfaceUpdateAttributeRegion(0, 0, _values);
            Node.CustomAabb = box.Grow(half + 9.6f * spread * WakeLife + WakeStep); // so breit läuft es höchstens auseinander
        }

        private void Build()
        {
            var uv = new Vector2[Points];
            var color = new Color[Points];
            var index = new List<int>();
            for (int row = 0; row < Rows; row++)
                for (int k = 0; k < Across; k++)
                {
                    int i = row * Across + k;
                    uv[i] = new Vector2(k / (float)(Across - 1) * 2 - 1, 0);
                    color[i] = new Color(row == 0 ? 0 : 1, 0, 0, 0); // am Ende läuft es aus
                    if (row + 1 < Rows && k + 1 < Across) index.AddRange([i, i + Across, i + Across + 1, i, i + Across + 1, i + 1]);
                }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[Points];
            arrays[(int)Mesh.ArrayType.TexUV] = uv;
            arrays[(int)Mesh.ArrayType.Color] = color;
            arrays[(int)Mesh.ArrayType.Custom0] = new float[Points * 4];
            arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
            _mesh = new ArrayMesh();
            _mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null,
                (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift) | Mesh.ArrayFormat.FlagUseDynamicUpdate);
            _mesh.SurfaceSetMaterial(0, BlockMaterials.Foam);

            // Farbe, Quermaß und die Werte der Stelle liegen je Punkt beieinander und gehen zusammen hinaus: Festes hier einmal, der Rest in Write
            var format = (RenderingServer.ArrayFormat)(long)_mesh.SurfaceGetFormat(0);
            _stride = (int)RenderingServer.MeshSurfaceGetFormatAttributeStride(format, Points);
            _custom = (int)RenderingServer.MeshSurfaceGetFormatOffset(format, Points, (int)Mesh.ArrayType.Custom0);
            int hue = (int)RenderingServer.MeshSurfaceGetFormatOffset(format, Points, (int)Mesh.ArrayType.Color),
                across = (int)RenderingServer.MeshSurfaceGetFormatOffset(format, Points, (int)Mesh.ArrayType.TexUV);
            _places = new byte[Points * 12];
            _values = new byte[Points * _stride];
            for (int i = 0; i < Points; i++)
            {
                _values[i * _stride + hue] = (byte)(color[i].R * 255);
                MemoryMarshal.Cast<byte, float>(_values.AsSpan(i * _stride + across, 8))[0] = uv[i].X;
            }
            Node.Mesh = _mesh;
            Node.Transform = Transform3D.Identity;
            Node.Put("wake_shape", new Vector2(half, spread));
        }
    }

    private readonly MeshInstance3D _collar;
    private readonly List<Wake> _wakes = new();
    private float _dripCarry, _sprayCarry;

    private void Water(in BoatLook look, float dt, float before)
    {
        bool moves = (Afloat || SkimsWater) && look.Step >= Def.Steps.Length;
        float pace = MathF.Abs(_speed), rate = Math.Clamp(pace / 6, 0, 1.6f);
        float foam = moves ? Smooth((pace - 0.6f) / 4) * (0.5f + 0.3f * rate) * Smooth(1 - _flying * 1.5f) : 0;
        _collar.Visible = foam > 0.01f;
        if (foam > 0.01f)
        {
            // die Welle bleibt am Wasser, wenn sich das Boot hebt oder neigt
            _collar.Position = new Vector3(0, WaterLine + Above, 0);
            _collar.Rotation = new Vector3(0, _speed < 0 ? MathF.PI : 0, 0);
            // beim Rudern nur ein schmaler Saum; aufwerfen kann sich die Bugwelle erst bei flotter Fahrt
            _collar.Put("collar", new Vector3(foam, Math.Clamp((pace - 5) * 0.025f, 0, 0.24f), Math.Clamp(0.12f + pace * 0.055f, 0, 1)));
        }
        for (int i = 0; i < _wakes.Count; i++) Trail(_wakes[i], moves ? pace * (i == 0 ? 1 - 0.9f * _flying : _flying) : 0);
        if (moves) Splashes(look, dt, pace);
        Blow(dt, pace); // BoatRig.Hover.cs
    }

    // ---------------- Kragen und Bugwelle ----------------

    /// <summary>Umriss des Rumpfs in Höhe der Wasserlinie, von vorn nach hinten (Blöcke).</summary>
    private List<(float Z, float W)> Waterline()
    {
        var line = new List<(float Z, float W)>();
        if (_form.Rim.Length == 0) // Floß: die Köpfe der Stämme
        {
            foreach (var (v, w) in ((float, float)[])[(-0.98f, 0.36f), (-0.86f, 0.68f), (-0.64f, 0.96f), (0.64f, 0.96f), (0.84f, 0.7f), (0.97f, 0.4f)])
                line.Add((v * (float)Def.HalfLength, w * (float)Def.HalfWidth));
            return line;
        }
        foreach (var (z, w) in _form.Rim) line.Add((z / 16 * 0.97f, w / 16 * 0.97f + 0.01f));
        return line;
    }

    private MeshInstance3D BuildCollar()
    {
        var line = Waterline();
        // rechte Seite von vorn nach hinten, dann um das Heck und links zurück
        var around = new List<Vector2>();
        foreach (var (z, w) in line) around.Add(new Vector2(w, z));
        for (int i = line.Count - 1; i >= 0; i--) around.Add(new Vector2(-line[i].W, line[i].Z));
        // in kurze Stücke, damit die Bugwelle rund läuft
        var path = new List<Vector2>();
        for (int i = 0; i < around.Count; i++)
        {
            Vector2 a = around[i], b = around[(i + 1) % around.Count];
            int parts = Math.Max(1, (int)MathF.Ceiling(a.DistanceTo(b) / 0.25f));
            for (int k = 0; k < parts; k++) path.Add(a.Lerp(b, k / (float)parts));
        }
        float half = (float)Def.HalfLength, wide = 0.2f + 0.16f * (float)Def.HalfWidth;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var col = new List<Color>();
        var index = new List<int>();
        const int rows = 4;
        for (int i = 0; i <= path.Count; i++)
        {
            Vector2 p = path[i % path.Count], ahead = path[(i + 1) % path.Count], back = path[(i + path.Count - 1) % path.Count];
            var tangent = (ahead - back).Normalized();
            var outward = new Vector2(-tangent.Y, tangent.X); // im Uhrzeigersinn von oben: außen ist links der Laufrichtung
            if (outward.Dot(p) < 0 && MathF.Abs(p.Y) < half * 0.9f) outward = -outward;
            float fore = Math.Clamp(-p.Y / half, -1, 1);
            float strength = Mathf.Lerp(0.5f, 1, Smooth((fore + 0.2f) / 1.1f)), rise = Smooth((fore - 0.35f) / 0.55f);
            float reach = wide * Mathf.Lerp(0.8f, 1.5f, Smooth((fore + 0.1f) / 0.9f));
            for (int r = 0; r < rows; r++)
            {
                float t = r / (float)(rows - 1);
                var at = p + outward * (t * reach - 0.03f);
                // Höhe der Bugwelle: an der Bordwand am höchsten, nach außen fällt sie; die Zahl geht als Alpha in den Shader
                float up = rise * (1 - t) * (1 - t);
                v.Add(new Vector3(at.X, 0, at.Y));
                uv.Add(new Vector2(t, 0));
                col.Add(new Color(strength, 1, 0, up));
            }
            if (i == path.Count) break;
            for (int r = 0; r + 1 < rows; r++)
            {
                int a = i * rows + r, b = a + rows;
                index.AddRange([a, b, b + 1, a, b + 1, a + 1]);
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = col.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, BlockMaterials.Foam);
        var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        Node.AddChild(node);
        return node;
    }

    // ---------------- Kielwasser ----------------

    private void Trail(Wake wake, float pace)
    {
        var trail = wake.Trail;
        if (!Node.IsInsideTree() || trail.Count == 0 && pace <= WakeMin) return;
        double now = _time;
        var g = Node.GlobalTransform;
        float back = _speed >= 0 ? 1 : -1;
        var stern = g * new Vector3(wake.X, WaterLine + Above, back * wake.Z);
        var right = g.Basis.X with { Y = 0 };
        right = right.LengthSquared() > 1e-6f ? right.Normalized() : Vector3.Right;
        int gone = 0;
        while (gone < trail.Count && now - trail[gone].Born > WakeLife) gone++;
        float jump = trail.Count > 0 ? trail[^1].At.DistanceTo(stern) : 0;
        if (jump > 8) gone = trail.Count; // versetzt oder der Nullpunkt der Welt ist gewandert
        bool grows = trail.Count == gone ? pace > WakeMin : jump >= WakeStep;
        if (grows && trail.Count - gone >= WakeMax) gone++;
        if (gone > 0) trail.RemoveRange(0, gone);
        if (grows) trail.Add(new WakePoint(stern, right, pace, now));
        if (gone > 0 || grows) wake.Write(stern);
        wake.Follow(stern, right, pace, now);
    }

    // ---------------- Tropfen und Gischt ----------------

    private void Splashes(in BoatLook look, float dt, float pace)
    {
        if (ParticleRenderer.Boats is not { } drops || !Node.IsInsideTree()) return;
        var g = Node.GlobalTransform;
        var light = ((byte)_sky, (byte)_block);
        // Riemen und Paddel: Spritzer beim Eintauchen, Tropfen auf dem Rückweg
        if (Def.Drive is BoatDrive.Oars or BoatDrive.Paddle && look.Stroke > 0)
        {
            bool dips = _stroke > look.Stroke || _stroke == 0; // ein neuer Zug hat begonnen
            float air = look.Stroke - (float)BoatBody.StrokePull;
            _dripCarry += air > 0 ? dt * 26 * MathF.Max(0, 1 - air * 2.4f) : 0;
            int count = (int)_dripCarry;
            _dripCarry -= count;
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                if (Blade(side, look.Stroke) is not { } blade) continue;
                if (dips) drops.OarDip(g * (blade with { Y = (float)Def.Draft + 0.03f }), g.Basis.X * side, light);
                for (int i = 0; i < count; i++) drops.OarDrip(g * blade, side * g.Basis.X, light);
            }
        }
        _stroke = look.Stroke;
        // Gischt am Bug, erst bei flotter Fahrt
        float spray = Math.Clamp((pace - 5) / 6, 0, 1);
        if (spray > 0 && _speed > 0)
        {
            _sprayCarry += dt * spray * 60;
            for (; _sprayCarry >= 1; _sprayCarry--)
            {
                float half = (float)Def.HalfLength;
                int side = drops.Coin() ? 1 : -1;
                float z = -half * 0.72f, x = side * (float)Def.HalfWidth * 0.62f;
                if (_flying > 0.5f) (x, z) = (side * Models.FoilStrut.X / 16, Models.FoilStrut.Z / 16); // nur noch an den Stelzen
                drops.BowSpray(g * new Vector3(x, WaterLine + 0.06f, z), g.Basis.X * side, -g.Basis.Z, pace, light);
            }
        }
    }

    private float _stroke;

    /// <summary>Mitte des Blatts auf dieser Seite im Rahmen des Boots; null: dort ist keins.</summary>
    private Vector3? Blade(int side, float stroke)
    {
        if (_movers.TryGetValue(side > 0 ? BoatMover.OarRight : BoatMover.OarLeft, out var oar))
        {
            float hand = MathF.Abs(oar.Position.X) - BoatMotion.OarHandle(0, 0, 1).X;
            return oar.Position + oar.Basis.X * (hand * Models.OarLever(Def.Kind));
        }
        if (Def.Drive != BoatDrive.Paddle || side != (PaddleSide >= 0 ? 1 : -1)) return null;
        var (knob, along) = BoatMotion.Paddle(stroke, PaddleSide);
        var tip = knob + along * (BoatMotion.PaddleLength * 0.9f);
        var seat = Def.Seats[0];
        return new Vector3(tip.X + (float)seat.X, tip.Y + (float)seat.Y, tip.Z + (float)seat.Z);
    }

    /// <summary>Auf welcher Seite gerade gepaddelt wird (1 rechts, −1 links): wer steuert, paddelt außen in der Kurve.</summary>
    public float PaddleSide { get; private set; } = 1;
}
