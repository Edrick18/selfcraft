using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Grafik-Plan, Teil 10: Lichtstrahlen. Ein Viereck über dem ganzen Bild sammelt entlang der Linie zur Sonne
/// den hellen Himmel (Tiefe = Himmel, nahe der Sonne, nach Helligkeit, also auch hinter Wolken schwächer) und
/// legt das Ergebnis in Sonnenfarbe auf das Bild. Laub, Stämme und Berge schneiden so Strahlen heraus.
/// </summary>
public sealed partial class SunRays : MeshInstance3D
{
    /// <summary>Schritte je Bildpunkt (vorläufig von Claude). Mehr zeichnen die Strahlen feiner; so lang und so hell wie bei der Vorgabe bleiben sie mit jeder Zahl.</summary>
    public const int Default = 36;

    private int _samples = Default;

    public int Samples
    {
        get => _samples;
        set
        {
            if (value == _samples) return;
            _samples = value;
            _material.SetShaderParameter("samples", value);
        }
    }

    private const string Code = """
        shader_type spatial;
        render_mode unshaded, blend_add, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
        uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
        uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
        uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0);
        uniform vec3 ray_color = vec3(1.0, 0.9, 0.7);
        uniform float strength = 0.0;
        uniform int samples = 36;

        void vertex() {
            POSITION = vec4(VERTEX.xy * 2.0, 1.0, 1.0);
        }

        float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

        void fragment() {
            vec3 vd = (VIEW_MATRIX * vec4(sun_dir, 0.0)).xyz;
            float facing = smoothstep(0.0, 0.35, -vd.z);
            if (strength <= 0.0 || facing <= 0.0) discard;
            vec4 clip = PROJECTION_MATRIX * vec4(vd, 1.0);
            vec2 sun_uv = clip.xy / clip.w * 0.5 + 0.5;
            float aspect = VIEWPORT_SIZE.x / VIEWPORT_SIZE.y;
            float weaker = samples == 36 ? 0.965 : pow(0.965, 36.0 / float(samples)); // je Schritt, am Ende immer gleich viel
            vec2 step_uv = (sun_uv - SCREEN_UV) / float(samples) * 0.85;
            vec2 uv = SCREEN_UV + step_uv * hash(FRAGCOORD.xy);
            float acc = 0.0, w = 1.0;
            for (int i = 0; i < samples; i++) {
                uv += step_uv;
                if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) { w *= weaker; continue; }
                float sky = texture(depth_tex, uv).r <= 1e-6 ? 1.0 : 0.0;
                vec3 c = texture(screen_tex, uv).rgb;
                float lum = dot(c, vec3(0.3, 0.59, 0.11));
                // Grafik-Plan, Teil 28: weicher und weiter (vorher hart nach 0,42 Bildhöhen zu Ende), auch mittelheller Himmel zählt
                float near_sun = exp(-length((uv - sun_uv) * vec2(aspect, 1.0)) * 2.4);
                acc += sky * near_sun * clamp(lum - 0.3, 0.0, 2.0) * w;
                w *= weaker;
            }
            ALBEDO = ray_color * (acc / float(samples)) * strength * facing;
        }
        """;

    private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = Code }, RenderPriority = 100 };

    public override void _Ready()
    {
        Mesh = new QuadMesh { Size = Vector2.One };
        MaterialOverride = _material;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(new Vector3(-1e5f, -1e5f, -1e5f), new Vector3(2e5f, 2e5f, 2e5f));
    }

    /// <summary>Richtung zur Sonne (Welt), Farbe der Strahlen und Stärke (0 = aus).</summary>
    public void Set(Vector3 toSun, Color color, float strength)
    {
        Visible = strength > 0.001f && Samples > 0;
        if (!Visible) return;
        _material.Put("sun_dir", toSun);
        _material.Put("ray_color", new Vector3(color.R, color.G, color.B));
        _material.Put("strength", strength);
    }
}
