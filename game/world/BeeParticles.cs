using System.Collections.Generic;
using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Fliegende Bienen um Stock, Korb und Schwarm: von nahem ein gestreifter Leib mit zwei schlagenden Flügeln, der in Flugrichtung schaut, weiter weg nur noch
/// ein Punkt. Dicht vor den Augen werden sie nicht größer.
/// </summary>
internal static class BeeParticles
{
    private const string BeeShader = """
        shader_type spatial;
        render_mode unshaded, skip_vertex_transform, cull_disabled, shadows_disabled;
        uniform float light = 1.0;

        void vertex() {
            vec3 at = MODEL_MATRIX[3].xyz;
            float away = distance(at, CAMERA_POSITION_WORLD);
            float point = smoothstep(4.5, 7.0, away); // ab hier nur noch der Leib, dafür etwas dicker
            // kommt und geht klein; näher als ein Block bleibt sie im Bild gleich groß
            float size = smoothstep(0.0, 0.08, INSTANCE_CUSTOM.y) * smoothstep(0.0, 0.08, 1.0 - INSTANCE_CUSTOM.y) * clamp((away - 0.2) / 0.9, 0.0, 1.0);
            // sie schaut dahin, wohin sie fliegt, aber nie steil auf oder ab
            vec3 ahead = normalize(MODEL_MATRIX[1].xyz);
            ahead = normalize(vec3(ahead.x + 0.001, ahead.y * 0.35, ahead.z));
            vec3 side = normalize(cross(ahead, vec3(0.0, 1.0, 0.0))), up = cross(side, ahead);
            vec3 v = VERTEX;
            if (COLOR.a < 0.75) {
                v.y += abs(v.x) * (0.45 + 0.7 * sin(TIME * 70.0 + float(INSTANCE_ID) * 1.7));
                v *= 1.0 - point;
            } else {
                v *= 1.0 + 0.6 * point;
            }
            VERTEX = (VIEW_MATRIX * vec4(at + (side * v.x + up * v.y + ahead * v.z) * size, 1.0)).xyz;
            NORMAL = vec3(0.0, 0.0, 1.0);
        }

        void fragment() { ALBEDO = COLOR.rgb * light; }
        """;

    private static ArrayMesh? _bee;
    private static ShaderMaterial? _material;

    /// <summary>Wie hell es ist: Sie werden nicht beleuchtet, sonst wären sie im Schatten schwarz.</summary>
    public static float Light { set => _material?.Put("light", value); }

    /// <summary>Gruppe der Bienen um Korb, wilden Stock und Schwarm: Auch sie fliegen nur bei Tag, ohne Regen und Frost (<see cref="HiveRenderer"/>).</summary>
    public const string Loose = "freie_bienen";

    /// <summary>So viele Bienen schwirren um diese Mitte; <paramref name="seenFrom"/>: so weit sieht man sie (0: immer).</summary>
    public static CpuParticles3D Swarm(Vector3 at, float width, int amount, float seenFrom = 0) => new()
    {
        Position = at,
        Amount = amount,
        VisibilityRangeEnd = seenFrom,
        Lifetime = 2.6,
        Preprocess = 2.6,
        Randomness = 1,
        Mesh = _bee ??= Bee(),
        ParticleFlagAlignY = true, // die Y-Achse zeigt in Flugrichtung, daraus dreht der Shader sie
        // auf einer Kugelschale um Stock oder Korb, sonst steckten die meisten darin
        EmissionShape = CpuParticles3D.EmissionShapeEnum.SphereSurface,
        EmissionSphereRadius = width * 0.62f,
        Direction = Vector3.Up,
        Spread = 180,
        InitialVelocityMin = 0.05f,
        InitialVelocityMax = 0.3f,
        Gravity = Vector3.Zero,
        TangentialAccelMin = -0.6f,
        TangentialAccelMax = 0.6f,
        RadialAccelMin = -0.15f,
        RadialAccelMax = 0.05f,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    /// <summary>Kopf, Brust, Streifen und Spitze hintereinander (vorn ist +Z), obenauf zwei helle Flügel. Maße in Blöcken.</summary>
    private static ArrayMesh Bee()
    {
        Color dark = new(0.035f, 0.022f, 0.012f), fur = new(0.3f, 0.17f, 0.03f), gold = new(0.6f, 0.33f, 0.02f), wing = new(0.72f, 0.8f, 0.86f, 0.5f);
        var at = new List<Vector3>();
        var colors = new List<Color>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            foreach (var p in new[] { a, b, c, a, c, d }) { at.Add(p); colors.Add(color); }
        }
        Color Shade(Color c, float k) => new(c.R * k, c.G * k, c.B * k);
        void Piece(float z0, float z1, float half, Color color)
        {
            Vector3 V(float x, float y, float z) => new(x * half, y * half, z);
            Quad(V(-1, 1, z1), V(1, 1, z1), V(1, 1, z0), V(-1, 1, z0), Shade(color, 1.25f));
            Quad(V(-1, -1, z0), V(1, -1, z0), V(1, -1, z1), V(-1, -1, z1), Shade(color, 0.6f));
            Quad(V(1, -1, z1), V(1, -1, z0), V(1, 1, z0), V(1, 1, z1), color);
            Quad(V(-1, -1, z0), V(-1, -1, z1), V(-1, 1, z1), V(-1, 1, z0), color);
            Quad(V(-1, -1, z1), V(1, -1, z1), V(1, 1, z1), V(-1, 1, z1), Shade(color, 0.9f));
            Quad(V(1, -1, z0), V(-1, -1, z0), V(-1, 1, z0), V(1, 1, z0), Shade(color, 0.8f));
        }
        Piece(0.021f, 0.031f, 0.009f, dark);
        Piece(0.006f, 0.021f, 0.0135f, fur);
        Piece(-0.002f, 0.006f, 0.014f, dark);
        Piece(-0.011f, -0.002f, 0.0135f, gold);
        Piece(-0.019f, -0.011f, 0.0115f, dark);
        Piece(-0.027f, -0.019f, 0.0075f, gold);
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 a = new(s * 0.004f, 0.0145f, 0.014f), b = new(s * 0.036f, 0.0145f, 0.006f), c = new(s * 0.038f, 0.0145f, -0.012f), d = new(s * 0.004f, 0.0145f, -0.004f);
            Quad(a, b, c, d, wing);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, _material = new ShaderMaterial { Shader = new Shader { Code = BeeShader } });
        return mesh;
    }
}
