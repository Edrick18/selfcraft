using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Raumschatten (Umgebungsverdeckung im Bild): dunkelt Winkel, Fugen und den Boden dicht an Dingen ab. Godots eigene (SSAO) greift nur ins Umgebungslicht der
/// Umgebung, und das haben die Blöcke abgeschaltet; deshalb liegt hier ein Viereck über dem Bild, das aus der Tiefe rechnet und malnimmt. Es kommt vor allem
/// Durchsichtigen dran, Wasser und Glas liegen also darüber.
/// </summary>
public sealed partial class CornerShade : MeshInstance3D
{
    private const string Code = """
        shader_type spatial;
        render_mode unshaded, blend_mul, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
        uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
        uniform int samples = 10;
        uniform float radius = 0.6;    // so weit (Blöcke) wirkt eine Kante
        uniform float strength = 1.0;
        uniform float least = 0.5;     // so viel Licht bleibt auch im tiefsten Winkel, damit Zimmer nicht schwarz werden
        uniform float sight = 256.0;   // hier endet die Sicht im Dunst

        void vertex() {
            POSITION = vec4(VERTEX.xy * 2.0, 1.0, 1.0);
        }

        vec3 point_at(vec2 uv, mat4 inv_projection) {
            vec4 p = inv_projection * vec4(uv * 2.0 - 1.0, textureLod(depth_tex, uv, 0.0).r, 1.0);
            return p.xyz / p.w;
        }

        void fragment() {
            float shade = 1.0, z = 0.0;
            int odd_x = int(FRAGCOORD.x) & 1, odd_y = int(FRAGCOORD.y) & 1;
            if (textureLod(depth_tex, SCREEN_UV, 0.0).r > 1e-6) {
                vec3 p = point_at(SCREEN_UV, INV_PROJECTION_MATRIX);
                z = p.z;
                // Halbmesser im Bild; wo er unter ein paar Bildpunkte fällt, ist nichts mehr zu sehen
                float reach = radius * abs(PROJECTION_MATRIX[1][1]) * 0.5 / -p.z; // Vulkan stellt das Bild auf den Kopf, der Wert ist dann negativ
                float pixels = reach * VIEWPORT_SIZE.y;
                float fade = smoothstep(1.5, 6.0, pixels) * smoothstep(0.7, 1.4, -p.z) * (1.0 - smoothstep(0.25, 0.55, -p.z / sight)); // nicht auf den eigenen Händen, nicht im Dunst
                if (fade > 0.0) {
                    // Fläche aus der Tiefe: je Richtung der Nachbar, der näher liegt, sonst bekämen Kanten eine schiefe
                    vec2 px = 1.0 / VIEWPORT_SIZE;
                    vec3 r = point_at(SCREEN_UV + vec2(px.x, 0.0), INV_PROJECTION_MATRIX) - p, l = p - point_at(SCREEN_UV - vec2(px.x, 0.0), INV_PROJECTION_MATRIX);
                    vec3 d = point_at(SCREEN_UV + vec2(0.0, px.y), INV_PROJECTION_MATRIX) - p, u = p - point_at(SCREEN_UV - vec2(0.0, px.y), INV_PROJECTION_MATRIX);
                    vec3 n = normalize(cross(abs(d.z) < abs(u.z) ? d : u, abs(r.z) < abs(l.z) ? r : l));
                    if (dot(n, p) > 0.0) n = -n;
                    // vier Nachbarpunkte nehmen verschobene Proben und werden unten gemittelt: vier Mal so fein und trotzdem ohne Rauschen
                    float shift = (float(odd_x + 2 * odd_y) + 0.5) * 0.25;
                    float r2 = radius * radius, bias = 0.02 - p.z * 0.0015, sum = 0.0;
                    vec2 stretch = vec2(VIEWPORT_SIZE.y / VIEWPORT_SIZE.x, 1.0) * min(reach, 0.25);
                    for (int i = 0; i < samples; i++) {
                        float t = (float(i) + shift) / float(samples), a = t * 6.2831853 * 7.0;
                        vec3 v = point_at(SCREEN_UV + vec2(cos(a), sin(a)) * t * stretch, INV_PROJECTION_MATRIX) - p;
                        float vv = dot(v, v), f = max(r2 - vv, 0.0);
                        sum += f * f * f * max((dot(v, n) - bias) / (vv + 0.01), 0.0);
                    }
                    shade = mix(1.0, max(1.0 - sum / (r2 * r2 * r2) * radius * strength * 5.0 / float(samples), least), fade);
                }
            }
            float slope = dFdxFine(shade);
            if (abs(dFdxFine(z)) < 0.05 - z * 0.01) shade -= slope * (float(odd_x) - 0.5);
            slope = dFdyFine(shade);
            if (abs(dFdyFine(z)) < 0.05 - z * 0.01) shade -= slope * (float(odd_y) - 0.5);
            ALBEDO = vec3(clamp(shade, 0.0, 1.0));
        }
        """;

    private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = Code }, RenderPriority = -100 };

    public override void _Ready()
    {
        Mesh = new QuadMesh { Size = Vector2.One };
        MaterialOverride = _material;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(new Vector3(-1e5f, -1e5f, -1e5f), new Vector3(2e5f, 2e5f, 2e5f));
    }

    /// <summary>Stufe 0 (aus) bis 2; <paramref name="sight"/>: so weit reicht die Sicht.</summary>
    public void Set(int level, float sight)
    {
        Visible = level > 0;
        _material.SetShaderParameter("samples", level > 1 ? 20 : 10);
        _material.SetShaderParameter("radius", level > 1 ? 1.1f : 0.7f);
        _material.SetShaderParameter("strength", level > 1 ? 0.38f : 0.42f);
        _material.SetShaderParameter("sight", sight);
    }
}
