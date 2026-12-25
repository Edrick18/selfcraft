using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Stoffe der großen Schwärme (<see cref="ShoalRenderer"/>). Wie bei den Fischen (<see cref="FishVeil"/>) gibt es zwei Durchgänge: den eigentlichen und,
/// solange der Betrachter über Wasser ist, einen zarten nach der Wasserfläche, sonst sähe man vom Ufer und vom Boot aus nichts von ihnen.
/// </summary>
public static partial class BlockMaterials
{
    // COLOR.a der Instanz: Tiefe unter der Fläche in Blöcken / 64. INSTANCE_CUSTOM: Licht vom Himmel, Blitzen 0 bis 1, Takt, Tempo
    private const string ShoalVertex = """
        varying float sky_here;
        varying float flash;
        varying float sunk;
        void vertex() {
            sky_here = INSTANCE_CUSTOM.x;
            flash = INSTANCE_CUSTOM.y;
            sunk = COLOR.a * 64.0;
            COLOR.a = 1.0;
            VERTEX.x += sin(TIME * INSTANCE_CUSTOM.w + INSTANCE_CUSTOM.z - VERTEX.z * 5.0) * 0.15 * smoothstep(-0.35, 0.6, VERTEX.z);
        """;

    // Silberne Leiber: Auf der Seite liegend spiegeln sie den Himmel, umso heller, je flacher sie schwimmen
    private const string ShoalLook = """
        vec3 shoal_look(vec3 tint) {
            vec3 n = normalize(world_normal), n2 = n * n;
            float side = n2.x * 0.78 + n2.z * 0.72 + n2.y * (n.y > 0.0 ? 1.1 : 0.5);
            vec3 c = pow(tint, vec3(2.2)) * side;
            return c + (c * 1.2 + vec3(0.16, 0.18, 0.18)) * flash * smoothstep(-0.2, 0.6, n.y) * exp(-sunk * 0.09) * daylight;
        }
        """;

    private static string ShoalShader => "shader_type spatial;\nrender_mode unshaded, cull_back;\n" + Common.Replace("void vertex() {", ShoalVertex) + ShoalLook + """
        void fragment() {
            vec3 light = max(shade_sky(sky_here) * 1.45, block_light(0.0)) + water_glimmer(sky_here);
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, sky_here);
            vec3 look = shoal_look(COLOR.rgb) * light;
            if (underwater > 0.5) look = mix(look, fog.rgb * 1.7, 0.45); // Silber spiegelt das Wasser ringsum, unten ist darum keiner weiß
            ALBEDO = mix(look, fog.rgb, fog.a);
        }
        """;

    private static string ShoalVeilShader => "shader_type spatial;\nrender_mode unshaded, cull_back, blend_mix, depth_draw_never;\n" + Common.Replace("void vertex() {", ShoalVertex) + ShoalLook + """
        const vec3 WATER = vec3(0.05, 0.2, 0.2);
        void fragment() {
            if (underwater > 0.5) discard;
            float dist = length(VERTEX), steep = (CAMERA_POSITION_WORLD.y - world_pos.y) / max(dist, 0.1);
            vec3 light = shade_sky(sky_here) * 1.5;
            ALBEDO = mix(shoal_look(COLOR.rgb), WATER, clamp(0.12 + sunk * 0.08, 0.0, 0.6)) * light;
            ALPHA = 0.75 * exp(-sunk * 0.16) * mix(0.3, 1.0, smoothstep(0.08, 0.55, steep)) * (1.0 - smoothstep(18.0, 40.0, dist));
        }
        """;

    private static ShaderMaterial? _shoal, _shoalVeil;

    /// <summary>Fische der großen Schwärme.</summary>
    public static ShaderMaterial Shoal => _shoal ??= Make(ShoalShader);

    /// <summary>Ihr zweiter Durchgang nach dem Wasser, nur von oben zu sehen.</summary>
    public static ShaderMaterial ShoalVeil
    {
        get
        {
            if (_shoalVeil is not null) return _shoalVeil;
            _shoalVeil = Make(ShoalVeilShader);
            _shoalVeil.RenderPriority = 1;
            return _shoalVeil;
        }
    }
}
