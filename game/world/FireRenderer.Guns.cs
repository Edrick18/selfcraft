using Godot;

namespace Selfcraft.Game.World;

/// <summary>Pulverdampf: hell, in einem Stoß, aus weichen Ballen wie der Dampf der Maschinen.</summary>
public partial class FireRenderer
{
    /// <summary>So lange hängt die Wolke eines Schusses in der Luft (Sekunden).</summary>
    public const double GunSmokeSeconds = 4.2;

    /// <summary>
    /// Weiche Ballen, die zur Kamera zeigen. Das Rauschen ist ganzzahlig gestreut wie beim Räucherrauch (BlockMaterials.Smoke.cs), sonst sähe man die
    /// Nachbarzellen als Rauten. Vor dem Boden, der Waffe und Figuren wird jeder Ballen durchsichtig, statt gerade abgeschnitten zu werden.
    /// </summary>
    private const string GunSmokeShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
        uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
        uniform float light = 1.0;
        varying flat float seed;
        varying flat float size;

        float hash(ivec2 p) {
            uint h = uint(p.x) * 374761393u + uint(p.y) * 668265263u;
            h = (h ^ (h >> 13u)) * 1274126177u;
            return float((h ^ (h >> 16u)) & 65535u) / 65535.0;
        }
        float noise(vec2 p) {
            ivec2 i = ivec2(floor(p));
            vec2 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + ivec2(1, 0)), f.x), mix(hash(i + ivec2(0, 1)), hash(i + ivec2(1, 1)), f.x), f.y);
        }

        void vertex() {
            seed = INSTANCE_CUSTOM.x;
            size = length(MODEL_MATRIX[0].xyz);
            float c = cos(seed), s = sin(seed);
            mat4 roll = mat4(vec4(c, -s, 0.0, 0.0), vec4(s, c, 0.0, 0.0), vec4(0.0, 0.0, 1.0, 0.0), vec4(0.0, 0.0, 0.0, 1.0));
            MODELVIEW_MATRIX = VIEW_MATRIX * mat4(normalize(INV_VIEW_MATRIX[0]), normalize(INV_VIEW_MATRIX[1]), normalize(INV_VIEW_MATRIX[2]), MODEL_MATRIX[3]) * roll;
            VERTEX *= size;
        }

        void fragment() {
            vec2 q = UV * 3.2 + vec2(seed * 1.7 + 20.0, seed * 2.3 + 20.0);
            float n = noise(q) * 0.6 + noise(q * 2.1 + 5.0) * 0.4;
            float d = clamp(length(UV - 0.5) * 2.0, 0.0, 1.0);
            float soft = smoothstep(0.0, 1.0, 1.0 - d);
            soft = clamp(soft * (0.45 + 1.1 * n), 0.0, 1.0);
            float depth = textureLod(depth_tex, SCREEN_UV, 0.0).r;
            if (depth > 1e-6) {
                vec4 solid = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
                soft *= smoothstep(0.0, 0.2 + 0.1 * size, VERTEX.z - solid.z / solid.w);
            }
            soft *= smoothstep(0.12, 0.6, -VERTEX.z);
            ALBEDO = COLOR.rgb * light * (0.84 + 0.26 * n); // Ballen heller, dazwischen dunkler
            ALPHA = COLOR.a * soft;
        }
        """;

    private static ShaderMaterial? _gunSmoke;

    private static ShaderMaterial GunSmokeMaterial
    {
        get
        {
            if (_gunSmoke is null)
            {
                _gunSmoke = new ShaderMaterial { Shader = new Shader { Code = GunSmokeShader } };
                _gunSmoke.SetShaderParameter("light", Mathf.Clamp(BlockMaterials.Daylight, 0.18f, 1f));
            }
            return _gunSmoke;
        }
    }

    /// <summary>
    /// Die Wolke nach einem Schuss: Sie schießt aus der Mündung (<paramref name="ahead"/>), bleibt nach ein, zwei Blöcken stehen, wird groß und zieht mit dem
    /// Wind ab. <paramref name="much"/>: 1 = die Wolke der Muskete; Feinpulver raucht kaum, davon bleibt ein kleiner, dünner Schleier, der gleich verfliegt.
    /// Sonst nähme er beim Dauerfeuer das Ziel weg.
    /// </summary>
    public static CpuParticles3D GunSmoke(Vector3 at, Vector3 ahead, float much)
    {
        float full = SmokeShare(much);
        return Puff(at, ahead, Mathf.Max(3, Mathf.RoundToInt(34 * much)), GunSmokeLife(much), 0.04f + 0.66f * full + 0.2f * Mathf.Max(0, much - 1), 2 + 2.6f * full, 1.2f, 7.5f, 20, 0.85f * (0.2f + 0.8f * full));
    }

    /// <summary>So lange steht der Rauch eines Schusses.</summary>
    public static double GunSmokeLife(float much) => GunSmokeSeconds * (0.08 + 0.92 * SmokeShare(much));

    /// <summary>Größe, Dichte und Dauer der Wolke wachsen langsamer als die Menge des Rauchs.</summary>
    private static float SmokeShare(float much) => Mathf.Pow(Mathf.Clamp(much, 0, 1), 0.7f);

    /// <summary>Das Wölkchen, wenn das Zündpulver zischt.</summary>
    public static CpuParticles3D PanSmoke(Vector3 at) => Puff(at, Vector3.Up, 8, 1.3, 0.14f, 3.4f, 0.5f, 1.1f, 26, 0.75f);

    private static CpuParticles3D Puff(Vector3 at, Vector3 ahead, int amount, double life, float size, float growTo, float slow, float fast, float spread, float thick)
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.9f, 0.88f, 0.82f, 0));
        ramp.SetColor(1, new Color(0.8f, 0.8f, 0.8f, 0));
        ramp.AddPoint(0.01f, new Color(0.9f, 0.88f, 0.82f, 0.1f)); // einen Augenblick gehört das Bild dem Feuer
        ramp.AddPoint(0.05f, new Color(0.92f, 0.9f, 0.85f, thick));
        ramp.AddPoint(0.3f, new Color(0.84f, 0.84f, 0.83f, thick * 0.6f));
        ramp.AddPoint(0.65f, new Color(0.8f, 0.8f, 0.8f, thick * 0.2f));
        var grow = new Curve { MaxValue = growTo };
        grow.AddPoint(new Vector2(0, 0.35f));
        grow.AddPoint(new Vector2(0.2f, growTo * 0.55f));
        grow.AddPoint(new Vector2(1, growTo));
        var p = new CpuParticles3D
        {
            Position = at,
            Amount = amount,
            Lifetime = life,
            OneShot = true,
            Explosiveness = 0.94f,
            Randomness = 0.35f,
            LocalCoords = true, // verschiebt sich der Ursprung der Welt, zieht die ganze Wolke mit
            Mesh = new QuadMesh { Size = Vector2.One * size, Material = GunSmokeMaterial },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = size * 0.25f,
            Direction = ahead,
            Spread = spread,
            InitialVelocityMin = slow,
            InitialVelocityMax = fast,
            Gravity = new Vector3(0, 0.06f, 0),
            DampingMin = fast * 0.9f,
            DampingMax = fast * 1.5f,
            AngleMin = -180,
            AngleMax = 180,
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.25f,
            ScaleAmountCurve = grow,
            ColorRamp = ramp,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Emitting = true,
        };
        p.AddToGroup(DriftGroup);
        return p;
    }
}
