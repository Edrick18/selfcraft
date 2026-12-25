using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Mündungsfeuer aus vielen kleinen Farbflächen wie die Flammen (FireRenderer.Squares.cs): an der Mündung fast weiß, nach vorn über Gelb nach Dunkelorange,
/// zur Schussrichtung gestreckt. Wie alt es ist, sagt der Zeichner (<see cref="AgeFlash"/>); nach einem Augenblick ist es vorbei.
/// </summary>
public partial class FireRenderer
{
    private const int FlashPieces = 64;

    private const string FlashShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
        uniform float age = 0.0;     // 0 bis 1
        uniform float seed = 0.0;
        uniform float reach = 0.5;   // so weit schlägt sie nach vorn (Blöcke), vorn ist +Y
        varying flat vec4 tone;

        float hash(float n) { return fract(sin(n * 12.9898 + 4.1414) * 43758.5453); }

        void vertex() {
            float order = INSTANCE_CUSTOM.x; // 0 bis 1 in der Reihenfolge, in der gezeichnet wird (Lot)
            float k = order * 91.0 + seed * 37.0;
            float a = hash(k), b = hash(k + 3.1), c = hash(k + 7.7);
            float way = 1.0 - order; // die vordersten Stücke zuerst gezeichnet, der helle Kern zuletzt obenauf
            float off = pow(b, 0.6), angle = a * 6.28318;
            float wide = 0.2 * sin(3.14159 * pow(min(1.0, way * 0.93 + 0.03), 0.72));
            float grown = mix(0.6, 1.0, smoothstep(0.0, 0.35, age));
            vec3 at = vec3(cos(angle) * wide * off, pow(way, 1.35) * grown + 0.02, sin(angle) * wide * off) * reach;
            float side = mix(0.1, 0.18, smoothstep(0.0, 0.35, way)) * mix(1.0, 0.5, smoothstep(0.45, 1.0, way)) * mix(0.75, 1.2, c) * (1.0 - 0.4 * age) * reach;
            float heat = 1.18 - way * 0.95 - off * 0.42 - age * 0.3 + (c - 0.5) * 0.16;
            vec3 col = mix(vec3(0.72, 0.17, 0.015), vec3(1.2, 0.42, 0.04), smoothstep(0.0, 0.3, heat));
            col = mix(col, vec3(1.5, 0.92, 0.25), smoothstep(0.28, 0.55, heat));
            col = mix(col, vec3(1.8, 1.65, 1.25), smoothstep(0.55, 0.85, heat));
            tone = vec4(col, mix(1.0, 0.75, way) * (1.0 - smoothstep(0.5, 1.0, age)));
            vec4 centre = MODEL_MATRIX * vec4(at, 1.0);
            float turn = b * 6.28318;
            mat4 roll = mat4(vec4(cos(turn), sin(turn), 0.0, 0.0), vec4(-sin(turn), cos(turn), 0.0, 0.0), vec4(0.0, 0.0, 1.0, 0.0), vec4(0.0, 0.0, 0.0, 1.0));
            MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], centre) * roll;
            VERTEX *= side;
        }

        void fragment() {
            vec2 p = abs(UV - 0.5);
            float edge = mix(max(p.x, p.y), length(p), 0.45) * 2.0; // Quadrate wie die Flammen, der Rand etwas weicher
            ALBEDO = tone.rgb;
            ALPHA = tone.a * (1.0 - smoothstep(0.45, 1.0, edge));
        }
        """;

    private static Shader? _flashShader;
    private static MultiMesh? _flashLot;

    /// <summary>Ein Feuerstoß vom Ursprung des Knotens in Richtung <paramref name="ahead"/>, <paramref name="reach"/> Blöcke weit.</summary>
    public static MultiMeshInstance3D MuzzleFlash(Vector3 ahead, float reach)
    {
        _flashShader ??= new Shader { Code = FlashShader };
        var mat = new ShaderMaterial { Shader = _flashShader, RenderPriority = 1 }; // über dem Rauch, der im selben Augenblick aufsteigt
        mat.SetShaderParameter("seed", GD.Randf());
        mat.SetShaderParameter("reach", reach);
        var side = Mathf.Abs(ahead.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        var x = ahead.Cross(side).Normalized();
        return new MultiMeshInstance3D
        {
            Multimesh = _flashLot ??= Lot(FlashPieces, new QuadMesh()),
            MaterialOverride = mat,
            Basis = new Basis(x, ahead.Normalized(), x.Cross(ahead).Normalized()),
            CustomAabb = new Aabb(new Vector3(-reach, -reach, -reach), Vector3.One * reach * 2.5f), // die Stücke bewegt erst der Shader
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// <summary>Wie weit der Feuerstoß ist: 0 = eben gezündet, 1 = vorbei.</summary>
    public static void AgeFlash(Node3D flash, float age) => ((ShaderMaterial)((MultiMeshInstance3D)flash).MaterialOverride).SetShaderParameter("age", age);
}
