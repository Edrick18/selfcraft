using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Was an der Angelschnur unter Wasser hängt, von oben gesehen: wie bei den Fischen (<see cref="FishVeil"/>) ein zweiter, zarter Durchgang nach der
/// Wasserfläche, mit der Tiefe schwächer. Ein Blinker blitzt darin auf.
/// </summary>
public static partial class BlockMaterials
{
    // item_light und item_full tragen hier dieselben Nummern wie im gewöhnlichen Stoff: Beide Durchgänge teilen sich die Werte je Stück
    private static string TackleVeilShader => "shader_type spatial;\nrender_mode unshaded, cull_back, blend_mix, depth_draw_never;\n" + Common + """
        instance uniform vec2 item_light : instance_index(0) = vec2(-1.0);
        instance uniform float item_full : instance_index(4) = -1.0;
        instance uniform float surface : instance_index(5) = -1000000.0; // Höhe der Wasserfläche darüber
        instance uniform float flash : instance_index(6) = 0.0;          // so hell blitzt blankes Metall gerade
        const float SEEN = 0.9, PER_BLOCK = 0.1;
        const vec3 WATER = vec3(0.05, 0.2, 0.2);

        void fragment() {
            float under = surface - world_pos.y;
            if (under <= 0.0 || underwater > 0.5) discard;
            vec4 c = tile_color(UV, UV2.x);
            if (c.a < 0.5) discard;
            vec2 lit = item_light.x >= 0.0 ? item_light : COLOR.gb;
            vec3 light = max(shade_sky(lit.x) * 1.5, block_light(lit.y));
            float shine = flash * step(0.0, item_light.x);
            ALBEDO = mix(c.rgb * face_shade(world_normal), WATER, clamp(0.1 + under * 0.07, 0.0, 0.5) * (1.0 - shine)) * light + vec3(1.0, 0.86, 0.66) * shine * light;
            float dist = length(VERTEX), steep = (CAMERA_POSITION_WORLD.y - world_pos.y) / max(dist, 0.1);
            ALPHA = clamp(SEEN * exp(-under * PER_BLOCK) + shine * 0.3, 0.0, 1.0) * mix(0.35, 1.0, smoothstep(0.08, 0.5, steep)) * (1.0 - smoothstep(18.0, 40.0, dist));
        }
        """;

    private static ShaderMaterial? _tackleVeil;

    public static ShaderMaterial TackleVeil
    {
        get
        {
            if (_tackleVeil is not null) return _tackleVeil;
            _tackleVeil = Make(TackleVeilShader);
            _tackleVeil.RenderPriority = 1;
            return _tackleVeil;
        }
    }
}
