using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Stoff des Fernlands (<see cref="FarRenderer"/>). Dort kosten fast nur die Ecken: gut eine Million Dreiecke, jedes wenige Bildpunkte groß. Darum trägt eine Ecke
/// nur Lage, Richtung, Kachel, Färbung, Schatten, Himmelslicht und Bewuchs; die Stelle auf der Kachel folgt aus der Lage. Schatten der Sonne reichen nie bis hierher.
/// Farbe und Licht rechnen dieselben Funktionen wie bei den Chunks (<c>Common</c>, <c>Ground</c>), sonst sähe man die Grenze.
/// </summary>
public static partial class BlockMaterials
{
    /// <summary>
    /// Kacheln, die gerade kommen oder gehen, zeigen nur einen Teil ihrer Bildpunkte: Die neue Fassung nimmt genau die, die die alte frei lässt, darum entsteht kein
    /// Loch. Ein eigener Stoff, denn wer Punkte auslässt, verliert den billigen Tiefen-Vorlauf (<c>ShadowMesh</c>).
    /// </summary>
    private const string FadeUniform = """

        #ifdef FADE
        instance uniform float shown = 1.0; // 0 bis 1: So viel ist schon da; −2 bis −1: So viel ist schon gegangen
        #endif

        """;

    private const string FadeCut = """
            #ifdef FADE
                float cut = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
                if (shown < 0.0 ? cut < shown + 2.0 : cut >= shown) discard;
            #endif

        """;

    private static string Fading(string shader) => shader.Replace("shader_type spatial;\n", "shader_type spatial;\n#define FADE\n");

    private static readonly string FarShader = "shader_type spatial;\n#define FAR\nrender_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled, shadows_disabled;\n" + Common + Ground + FadeUniform + """
        void fragment() {
        """ + "\n" + FadeCut + """
            float blocks = -VERTEX.z * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y); // so viele Blöcke breit ist ein Bildpunkt
            float coarse = smoothstep(0.35, 1.0, blocks);
            // Böschungen und Laub zeigen schräg nach oben, liegen aber an ihrer Seite des Blocks
            vec2 uv = abs(world_normal.x) > 0.3 ? vec2(-world_pos.z, -world_pos.y) : abs(world_normal.z) > 0.3 ? vec2(world_pos.x, -world_pos.y) : world_pos.xz;
            vec4 c = tile_color(uv, UV2.x);
            float shaded = COLOR.r, open = COLOR.g, leaf = leaf_of(UV2.y);
            if (leaf > 0.5) shaded = mix(face_shade(world_normal), shaded, 0.35);
            vec3 albedo = tinted_as(c.rgb, UV2.y, 0.0, coarse);
            float lit = litter_of(UV2.y), grown = 0.0;
            if (lit > 0.0 && leaf < 0.5 && world_normal.y > 0.9) albedo = litter_on(albedo, c.rgb, lit, coarse);
            if (COLOR.b > 0.001) albedo = growth_on(albedo, COLOR.b, UV2.y, blocks, coarse, normalize(world_pos - CAMERA_POSITION_WORLD), grown);
            albedo = wet_on(albedo, open);
            EMISSION = albedo * shaded * max(shade_sky(open), torch_color * torch_light(0.0));
            float ao = clamp(shaded / face_shade(world_normal), 0.0, 1.0);
            ALBEDO = albedo * ao * smoothstep(0.45, 0.9, open);
            leaf_l = leaf;
            plant_l = grown * 0.5;
            bounce_l = 0.0;
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, open);
            ALBEDO *= 1.0 - fog.a;
            EMISSION = mix(EMISSION, fog.rgb, fog.a);
        }
        """;

    private static ShaderMaterial? _far, _farFading, _liquidFading;

    /// <summary>Festes im Fernland.</summary>
    public static ShaderMaterial Far => _far ??= WithGrowth(FarShader);

    /// <summary>Festes und Wasser einer Kachel, die gerade kommt oder geht (<c>shown</c>).</summary>
    public static ShaderMaterial FarFading => _farFading ??= WithGrowth(Fading(FarShader));
    public static ShaderMaterial LiquidFading => _liquidFading ??= Make(Fading(LiquidShader));
}
