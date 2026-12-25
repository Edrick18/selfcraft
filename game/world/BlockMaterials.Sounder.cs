using Godot;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Die leuchtende Scheibe des Echolots.</summary>
public static partial class BlockMaterials
{
    // Das Bild liegt im Kreis in der Textur (SounderScreen): „from“ ist die Stelle seines linken Rands. Die neueste Spalte schiebt sich am rechten Rand
    // herein, statt zu springen, darum ist immer eine weniger zu sehen, als es gibt.
    private const string SounderShader = """
        shader_type spatial;
        render_mode unshaded, cull_back, shadows_disabled;
        uniform sampler2D picture : source_color, filter_nearest_mipmap, repeat_enable;
        uniform float from = 0.0;
        uniform float shown = 0.99;
        uniform float glow = 1.0;
        void fragment() {
            vec3 c = texture(picture, vec2(from + UV.x * shown, UV.y)).rgb;
            vec2 edge = min(UV, 1.0 - UV);
            ALBEDO = c * glow * mix(0.7, 1.0, smoothstep(0.0, 0.03, min(edge.x, edge.y)));
        }
        """;

    private static Shader? _sounder;

    /// <summary>Ein eigener Stoff je Gerät, denn jedes zeigt sein eigenes Bild.</summary>
    public static ShaderMaterial Sounder(Texture2D picture)
    {
        var made = new ShaderMaterial { Shader = _sounder ??= new Shader { Code = SounderShader } };
        made.SetShaderParameter("picture", picture);
        made.SetShaderParameter("shown", (SounderScreen.Columns - 1f) / SounderScreen.Columns);
        return made;
    }
}
