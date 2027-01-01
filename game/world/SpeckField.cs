using System;
using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Viele kleine Teilchen in einem Zug gezeichnet: in jedem Bild neu gefüllt (<see cref="Begin"/>, <see cref="Add"/>, <see cref="End"/>), gespeichert wird keines.
/// Tropfen sind kleine Quader, Funken Scheibchen, die zur Kamera schauen und leuchten, Rauch weiche Flecken.
/// </summary>
public sealed partial class SpeckField : Node3D
{
    public enum Look { Drop, Spark, Smoke }

    /// <summary>Scheibe zur Kamera, entlang der zweiten Achse gestreckt; Kern heiß, Rand läuft aus.</summary>
    private const string SparkShader = """
        shader_type spatial;
        render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
        varying vec4 tint;
        void vertex() {
            vec3 at = MODEL_MATRIX[3].xyz;
            vec3 along = MODEL_MATRIX[1].xyz;
            float wide = length(MODEL_MATRIX[0].xyz);
            vec3 eye = normalize(CAMERA_POSITION_WORLD - at);
            vec3 up = along - eye * dot(along, eye);
            float long1 = max(length(up), wide);
            up = length(up) > 1e-5 ? normalize(up) : normalize(cross(eye, vec3(1.0, 0.0, 0.01)));
            vec3 side = normalize(cross(up, eye));
            vec3 p = at + side * VERTEX.x * wide + up * VERTEX.y * long1;
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(p, 1.0);
            tint = COLOR;
        }
        void fragment() {
            vec2 q = UV * 2.0 - 1.0;
            float d = clamp(1.0 - dot(q, q), 0.0, 1.0);
            float core = pow(d, 6.0);
            ALBEDO = (tint.rgb * pow(d, 1.6) + vec3(1.0) * core * 0.3 * max(tint.r, max(tint.g, tint.b))) * tint.a * 1.9;
            ALPHA = 1.0;
        }
        """;

    private const string SmokeShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
        varying vec4 tint;
        void vertex() {
            vec3 at = MODEL_MATRIX[3].xyz;
            float wide = length(MODEL_MATRIX[0].xyz);
            vec3 eye = normalize(CAMERA_POSITION_WORLD - at);
            vec3 side = normalize(cross(vec3(0.0, 1.0, 0.0), eye) + vec3(1e-5));
            vec3 up = cross(eye, side);
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(at + (side * VERTEX.x + up * VERTEX.y) * wide, 1.0);
            tint = COLOR;
        }
        void fragment() {
            vec2 q = UV * 2.0 - 1.0;
            float d = clamp(1.0 - dot(q, q), 0.0, 1.0);
            ALBEDO = pow(tint.rgb, vec3(2.2));
            ALPHA = tint.a * d * d;
        }
        """;

    private const int Stride = 16; // 12 Lage, 4 Farbe

    private readonly MultiMesh _mesh;
    private readonly Look _look;
    private float[] _buffer = [];
    private int _n;

    /// <summary>So viele waren es im letzten Bild.</summary>
    public int Count { get; private set; }

    public SpeckField(Look look)
    {
        _look = look;
        string code = look switch { Look.Drop => SprinklerRenderer.DropShader, Look.Spark => SparkShader, _ => SmokeShader };
        var material = new ShaderMaterial { Shader = new Shader { Code = code }, RenderPriority = look == Look.Smoke ? 1 : 2 };
        _mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = look == Look.Drop ? new BoxMesh { Size = Vector3.One, Material = material } : new QuadMesh { Size = Vector2.One, Material = material },
        };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-4096, -4096, -4096), new Vector3(8192, 8192, 8192)),
        });
    }

    public void Begin() => _n = 0;

    /// <summary>Ein Teilchen an <paramref name="p"/>, längs <paramref name="v"/> gestreckt. Farben von Funken sind linear.</summary>
    public void Add(Vector3 p, Vector3 v, float wide, float length, Color color)
    {
        int k = _n * Stride;
        if (k + Stride > _buffer.Length) Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, 256 * Stride));
        var along = v.LengthSquared() > 1e-8f ? v.Normalized() : Vector3.Up;
        var x = (MathF.Abs(along.Y) > 0.99f ? Vector3.Right : Vector3.Up).Cross(along).Normalized();
        var third = along.Cross(x);
        // Quader strecken die dritte Achse, Scheiben die zweite
        var (a, b, c) = _look == Look.Drop ? (x * wide, third * wide, along * length) : (x * wide, along * length, third * wide);
        _buffer[k] = a.X; _buffer[k + 1] = b.X; _buffer[k + 2] = c.X; _buffer[k + 3] = p.X;
        _buffer[k + 4] = a.Y; _buffer[k + 5] = b.Y; _buffer[k + 6] = c.Y; _buffer[k + 7] = p.Y;
        _buffer[k + 8] = a.Z; _buffer[k + 9] = b.Z; _buffer[k + 10] = c.Z; _buffer[k + 11] = p.Z;
        _buffer[k + 12] = color.R; _buffer[k + 13] = color.G; _buffer[k + 14] = color.B; _buffer[k + 15] = color.A;
        _n++;
    }

    public void End()
    {
        Count = _n;
        if (_n == 0 && _mesh.VisibleInstanceCount <= 0) return;
        int room = _buffer.Length / Stride;
        if (_mesh.InstanceCount != room) _mesh.InstanceCount = room;
        if (room > 0) _mesh.Buffer = _buffer;
        _mesh.VisibleInstanceCount = _n;
    }

    /// <summary>Helligkeit aus Himmels- und Blocklicht (0–15) wie bei den übrigen Teilchen.</summary>
    public static float Lit((int Sky, int Block) light, float daylight)
    {
        static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);
        return MathF.Max(Curve(light.Sky / 15f * daylight), 0.02f + 0.85f * MathF.Pow(light.Block / 15f, 2.8f)); // Fackellicht fällt steiler, wie im Blockshader
    }
}
