using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Sanft abgedunkelte Bildecken: ein Viereck über dem fertigen Bild der Welt, das nur malnimmt. Es liegt unter Fenstern und Anzeigen und rechnet je Bildpunkt zwei
/// Zeilen, darum kostet es so gut wie nichts. Ein Hauch Rauschen nimmt dunklen Himmeln die Ringe.
/// </summary>
public sealed partial class Vignette : MeshInstance3D
{
    private const string Code = """
        shader_type spatial;
        render_mode unshaded, blend_mul, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
        uniform float strength = 0.4;

        void vertex() {
            POSITION = vec4(VERTEX.xy * 2.0, 1.0, 1.0);
        }

        void fragment() {
            vec2 p = SCREEN_UV * 2.0 - 1.0;
            float far = dot(p, p) * 0.5; // 0 in der Mitte, 0,5 am Rand, 1 in der Ecke
            float noise = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))) - 0.5;
            ALBEDO = vec3(clamp(1.0 - strength * smoothstep(0.12, 1.15, far) + noise * 0.006, 0.0, 1.0));
        }
        """;

    /// <summary>So viel Licht nehmen die Stufen den Ecken, bezogen auf 1,15 Bildecken (vorläufig von Claude).</summary>
    private static readonly float[] Strengths = [0, 0.35f, 0.62f, 0.85f];

    private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = Code }, RenderPriority = 127 }; // nach allem Durchsichtigen

    public override void _Ready()
    {
        Mesh = new QuadMesh { Size = Vector2.One };
        MaterialOverride = _material;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(new Vector3(-1e5f, -1e5f, -1e5f), new Vector3(2e5f, 2e5f, 2e5f));
    }

    /// <summary>Stufe 0 (aus) bis 3.</summary>
    public void Set(int level)
    {
        Visible = level > 0;
        _full = Strengths[level];
    }

    private float _full, _set = -1;

    /// <summary>Anteil der eingestellten Stufe: nachts schwächer, in Höhlen und Räumen gar nicht: Sie sollen so hell bleiben wie ohne diese Ecken (0.43).</summary>
    public float Share
    {
        set
        {
            if (Mathf.Abs(_full * value - _set) < 0.002f) return;
            _material.SetShaderParameter("strength", _set = _full * value);
        }
    }
}
