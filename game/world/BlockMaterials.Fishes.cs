using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Fische von oben durchs Wasser: Schon einen Block tief deckt das Wasser fast alles zu. Deshalb werden sie nach der Wasserfläche ein zweites
/// Mal zart darübergemalt, mit der Tiefe, der Ferne und bei flachem Blick schwächer. Unter Wasser und an der Luft gilt nur ihr eigentlicher
/// Stoff (<see cref="Animals"/>).
/// </summary>
public static partial class BlockMaterials
{
    // Die Werte je Wesen müssen dieselben sein und in derselben Reihenfolge stehen wie im Stoff der Tiere
    private static string FishVeilShader => "shader_type spatial;\nrender_mode unshaded, cull_back, blend_mix, depth_draw_never;\n" + Common + """
        uniform sampler2D coat : source_color, filter_nearest;
        instance uniform vec2 item_light = vec2(1.0, 0.0);
        instance uniform float hurt = 0.0;
        instance uniform float dead = 0.0;
        instance uniform float surface = -1000000.0; // Höhe der Wasserfläche über ihm
        const float SEEN = 0.85, PER_BLOCK = 0.13;    // so deutlich dicht unter der Fläche, und so schnell verliert es sich nach unten
        const vec3 WATER = vec3(0.05, 0.2, 0.2);

        // Dem Taucher geht ein dunkler Rücken im Blaugrün unter. Helle Flanken und Bäuche werfen darum das Licht ringsum zurück, und dreht sich der
        // Fisch, blitzen sie kurz auf.
        const vec3 GLINT_A = vec3(0.62, 0.35, 0.7), GLINT_B = vec3(-0.7, 0.35, -0.62);

        void fragment() {
            float below = surface - world_pos.y;
            if (below <= 0.0) discard;
            vec3 albedo = texture(coat, UV).rgb;
            vec3 n = normalize(world_normal), n2 = n * n;
            vec3 light = max(shade_sky(item_light.x) * 1.5, block_light(item_light.y)) + water_glimmer(item_light.x);
            float dist = length(VERTEX);
            if (underwater > 0.5) {
                vec2 texel = UV * vec2(textureSize(coat, 0));
                albedo = mix(albedo, pow(COLOR.rgb, vec3(2.2)), smoothstep(0.7, 1.8, max(length(dFdx(texel)), length(dFdy(texel))))); // fern flimmerte es sonst
                float pale = smoothstep(0.12, 0.55, dot(albedo, vec3(0.3, 0.5, 0.2)));
                vec3 way = normalize(CAMERA_POSITION_WORLD - world_pos);
                float flash = pow(max(dot(n, normalize(way + GLINT_A)), 0.0), 28.0) + pow(max(dot(n, normalize(way + GLINT_B)), 0.0), 28.0);
                float flank = 1.0 - smoothstep(0.35, 0.9, abs(n.y)), belly = smoothstep(0.3, 0.9, -n.y);
                ALBEDO = mix(albedo * 1.7 * light, underwater_color * 1.8, 0.3) + vec3(0.25, 0.28, 0.28) * flash * pale * light;
                ALPHA = clamp(pale * (flank * 0.5 + belly * 0.45 + flash * 0.4), 0.0, 0.9) * exp(-dist / underwater_sight);
            } else {
                float side = n2.x * 0.75 + n2.z * 0.7 + n2.y * (n.y > 0.0 ? 1.1 : 0.5);
                ALBEDO = mix(albedo * side, WATER, clamp(0.1 + below * 0.07, 0.0, 0.55)) * light;
                float steep = (CAMERA_POSITION_WORLD.y - world_pos.y) / max(dist, 0.1);
                ALPHA = SEEN * exp(-below * PER_BLOCK) * mix(0.35, 1.0, smoothstep(0.08, 0.55, steep)) * (1.0 - smoothstep(16.0, 36.0, dist));
            }
        }
        """;

    private static ShaderMaterial? _fishVeil;

    /// <summary>Zweiter Durchgang aller Fische, nach dem Wasser gemalt; das Sammelbild kommt von <see cref="Animals"/>.</summary>
    public static ShaderMaterial FishVeil
    {
        get
        {
            if (_fishVeil is not null) return _fishVeil;
            _fishVeil = Make(FishVeilShader);
            _fishVeil.RenderPriority = 1;
            return _fishVeil;
        }
    }
}
