using Godot;
using Selfcraft.Core.World;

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

    /// <summary>
    /// Eine Ecke des Fernlands weiß nichts von den einzelnen Blöcken ihrer Fläche. Ohne diese Zeilen zeigte darum jeder Block dieselbe Kachel gleich herum, und aus
    /// der Ferne war das Kronendach ein gleichmäßiges Noppenraster, Stufen lange Striche, Nadelbäume glatte Klötze. Je Block wird die Kachel gedreht und
    /// gespiegelt und ein wenig heller oder dunkler; das verschwindet, wo ein Block kleiner als ein Bildpunkt ist, sonst flimmerte es.
    /// </summary>
    private static readonly string FarGrain = "bool needle(float number) { int tile = int(number + 0.5); return "
        + string.Join(" || ", System.Array.ConvertAll(new[] { BlockIds.PineLeaves, BlockIds.LarchLeaves, BlockIds.RedwoodLeaves },
            id => $"tile == {BlockRegistry.Get(id).TileSide}"))
        + "; }\n" + """
        // Weiches Rauschen (0 bis 1): Büschel und Lücken, über ein paar Blöcke hinweg
        float clumps(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(block_hash(vec3(i, 7.0)), block_hash(vec3(i + vec2(1.0, 0.0), 7.0)), f.x),
                mix(block_hash(vec3(i + vec2(0.0, 1.0), 7.0)), block_hash(vec3(i + vec2(1.0, 1.0), 7.0)), f.x), f.y);
        }

        """;

    private static readonly string FarShader = "shader_type spatial;\n#define FAR\nrender_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled, shadows_disabled;\n" + Common + Ground + FarGrain + FadeUniform + """

        void fragment() {
        """ + "\n" + FadeCut + """
            float blocks = -VERTEX.z * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y); // so viele Blöcke breit ist ein Bildpunkt
            float coarse = smoothstep(0.35, 1.0, blocks);
            // Böschungen und Laub zeigen schräg nach oben, liegen aber an ihrer Seite des Blocks
            vec2 uv = abs(world_normal.x) > 0.3 ? vec2(-world_pos.z, -world_pos.y) : abs(world_normal.z) > 0.3 ? vec2(world_pos.x, -world_pos.y) : world_pos.xz;
            // Die Muster je Block hängen an der Stelle in der Welt: Am Ursprung der Zeichnung allein würfelte jedes Nachrücken alle neu
            vec3 place = world_pos + vec3(grain_origin.x, 0.0, grain_origin.y);
            // Die Seite des Blocks hinter dem Punkt und der Block selbst
            vec3 face = abs(world_normal.x) > 0.3 ? vec3(sign(world_normal.x), 0.0, 0.0) : abs(world_normal.z) > 0.3 ? vec3(0.0, 0.0, sign(world_normal.z))
                : vec3(0.0, sign(world_normal.y), 0.0);
            vec3 voxel = floor(place - face * 0.25);
            float dice = block_hash(voxel), other = block_hash(voxel.zxy + 5.0);
            float leaf = leaf_of(UV2.y), grain = 1.0 - smoothstep(0.7, 1.2, blocks);
            // Je Block anders herum, soweit die Kachel das darf (FarMesher.Mark…): Seiten nur gespiegelt (oben bleibt oben), Deckel und Laub auch gedreht
            float may = fract(UV2.x);
            bool bushy = may > 0.375; // Laub, auch das ungefärbte, das leaf_of nicht kennt
            vec2 spot = fract(uv) - 0.5;
            float turn = floor(dice * 8.0);
            if (may > 0.125 && mod(turn, 2.0) > 0.5) spot.x = -spot.x;
            if (may > 0.25 && (bushy || face.y > 0.5)) {
                if (mod(floor(turn * 0.5), 2.0) > 0.5) spot.y = -spot.y;
                if (turn > 3.5) spot = spot.yx;
            }
            vec4 c = tile_color_grad(floor(uv) + 0.5 + spot, UV2.x, dFdx(uv), dFdy(uv));
            float shaded = COLOR.r, open = COLOR.g;
            if (leaf > 0.5) shaded = mix(face_shade(world_normal), shaded, 0.35);
            vec3 albedo = tinted_as(c.rgb, UV2.y, 0.0, coarse);
            float lit = litter_of(UV2.y), grown = 0.0;
            if (lit > 0.0 && leaf < 0.5 && world_normal.y > 0.9) albedo = litter_on(albedo, c.rgb, lit, coarse);
            if (COLOR.b > 0.001) albedo = growth_on(albedo, COLOR.b, UV2.y, coarse, normalize(world_pos - CAMERA_POSITION_WORLD), grown);
            // Laub in Büscheln und jeder Block eine Spur anders
            if (bushy) {
                albedo *= 1.0 + (other - 0.5) * 0.34 * grain + (clumps(place.xz * 0.3 + place.y * 0.21) - 0.5) * 0.3 * (1.0 - smoothstep(2.0, 4.0, blocks));
                // Nadelbäume stehen in Etagen: unter jeder ein Schatten
                if (face.y == 0.0 && needle(UV2.x)) {
                    float band = fract((place.y + block_hash(vec3(floor(place.xz * 0.5), 3.0)) * 1.2) * 0.4);
                    albedo *= mix(1.0, band < 0.4 ? 0.7 : 1.16, grain);
                }
            } else if (world_normal.y > 0.5 && world_normal.y < 0.95) {
                albedo *= mix(1.0, other < 0.35 ? 1.3 : 0.9, grain); // Stufen nicht als durchgehender Strich
            } else if (world_normal.y > 0.95 && COLOR.b > 0.001) {
                // Wiese: jeder Block eine Spur anders, dazu dunkle Büschel und Stauden in Nestern, wie sie nahebei stehen
                float nest = smoothstep(0.55, 0.85, clumps(place.xz * 0.11));
                float tuft = step(block_hash(vec3(floor(place.xz), 23.0)), COLOR.b * (0.05 + 0.34 * nest));
                albedo *= (1.0 + (other - 0.5) * 0.32 * grain) * mix(vec3(1.0), vec3(0.42, 0.54, 0.4), tuft * grain);
            } else albedo *= 1.0 + (other - 0.5) * 0.14 * grain;
            albedo = wet_on(albedo, open);
            EMISSION = albedo * shaded * max(shade_sky(open), flame_tone(torch_light(0.0)) * torch_light(0.0));
            float ao = clamp(shaded / face_shade(world_normal), 0.0, 1.0);
            ALBEDO = albedo * ao * smoothstep(0.45, 0.9, open);
            if (wetness > 0.0 && leaf < 0.5) {
                vec4 wet = wet_sheen(open, normalize(world_pos - CAMERA_POSITION_WORLD), blocks);
                EMISSION = EMISSION * wet.a + wet.rgb * shaded;
                ALBEDO *= wet.a;
            }
            leaf_l = leaf;
            plant_l = grown * 0.5;
            bounce_l = 0.0;
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, open);
            ALBEDO *= 1.0 - fog.a;
            EMISSION = mix(EMISSION, fog.rgb, fog.a);
        }
        """;

    /// <summary>Sagt dem Fernland, wo der Ursprung der Zeichnung liegt (<see cref="WorldRenderer.Origin"/>), auf 4096 Blöcke gekürzt, damit die Zahlen klein bleiben.</summary>
    public static void FarOrigin(Core.Math.BlockPos origin)
    {
        var within = new Vector2(origin.X & 4095, origin.Z & 4095);
        foreach (var stuff in Blocks) stuff.SetShaderParameter("grain_origin", within);
    }

    private static ShaderMaterial? _far, _farFading, _liquidFading;

    /// <summary>Festes im Fernland.</summary>
    public static ShaderMaterial Far => _far ??= WithGrowth(FarShader);

    /// <summary>Festes und Wasser einer Kachel, die gerade kommt oder geht (<c>shown</c>).</summary>
    public static ShaderMaterial FarFading => _farFading ??= WithGrowth(Fading(FarShader));
    public static ShaderMaterial LiquidFading => _liquidFading ??= Make(Fading(LiquidShader));
}
