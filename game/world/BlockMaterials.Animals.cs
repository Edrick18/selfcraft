using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Stoff der Tiere und Monster: ihr gemaltes Bild (<see cref="Selfcraft.Core.Figures.Figure"/>) im selben Licht wie die Blöcke: Sonne mit
/// Schatten, Himmelslicht, Fackeln und das Licht aus der Hand, Dunst in der Ferne, Nässe nach Regen. Die Augen der Monster leuchten von selbst
/// (<see cref="Selfcraft.Core.Figures.Figure.Glow"/>) und erlöschen im Tod. Alle teilen sich ein Material und ein Sammelbild
/// (<see cref="AnimalMeshes"/>); Licht, Treffer und Tod stehen je Wesen in eigenen Werten.
/// </summary>
public static partial class BlockMaterials
{
    // als Eigenschaft: Common steht in einer anderen Datei und wäre als Feld hier womöglich noch leer
    private static string AnimalShader => "shader_type spatial;\nrender_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;\n" + Common + """
        uniform sampler2D coat : source_color, filter_nearest;
        instance uniform vec2 item_light = vec2(1.0, 0.0); // Himmel, Fackel 0..1 an der Stelle des Wesens
        instance uniform float hurt = 0.0;  // Treffer: rot
        instance uniform float dead = 0.0;  // Kadaver: bis 1 zunehmend matt (beim Umfallen), 2 ausgenommen
        const float OWN_LIGHT = 1.25; // so hell sind Flächen, die von selbst leuchten (UV2.x), auch im Dunkeln
        varying float bounce_v;
        const float ANIMAL_BOUNCE = 0.25; // Anteil des Sonnenlichts, den der Boden an den Bauch zurückwirft

        void fragment() {
            // Aus der Ferne sind die Bildpunkte kleiner als die des Bildschirms und flimmerten: dort die mittlere Farbe der Fläche
            vec2 texel = UV * vec2(textureSize(coat, 0));
            float coarse = max(length(dFdx(texel)), length(dFdy(texel)));
            vec3 albedo = mix(texture(coat, UV).rgb, pow(COLOR.rgb, vec3(2.2)), smoothstep(0.7, 1.8, coarse));
            // Das Bild im Spiel ist kräftiger als der Malkasten: Fell etwas gedämpft, sonst wirkt Rotbraun orange
            albedo = mix(vec3(dot(albedo, vec3(0.3, 0.59, 0.11))), albedo, 0.8);
            vec3 own = albedo * OWN_LIGHT;
            float shine = UV2.x * (1.0 - clamp(dead, 0.0, 1.0));
            if (dead > 1.5) {
                float speck = block_hash(vec3(floor(texel), 3.0));
                albedo = mix(albedo * 0.45, vec3(0.17, 0.026, 0.02) * (0.7 + 0.6 * speck), 0.35 + 0.5 * speck);
            } else if (dead > 0.0) {
                albedo = mix(albedo, mix(albedo * 0.62, vec3(0.17, 0.12, 0.09), 0.15), dead);
            }
            float wet = wetness * smoothstep(0.85, 1.0, item_light.x);
            albedo *= 1.0 - 0.22 * wet;
            // Seitenschatten wie bei Blöcken, aber weich über die Rundung
            vec3 n = normalize(world_normal), n2 = n * n;
            float side = n2.x * 0.8 + n2.z * 0.7 + n2.y * (n.y > 0.0 ? 1.0 : 0.55);
            vec3 sky = shade_sky(item_light.x);
            EMISSION = albedo * (side * max(sky, block_light(item_light.y)) + mix(side, 1.0, 0.5) * water_glimmer(item_light.x));
            EMISSION = mix(EMISSION, own, shine);
            ALBEDO = albedo * smoothstep(0.45, 0.9, water_sky(item_light.x)) * (1.0 - shine);
            bounce_v = max(-n.y, 0.0);
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, item_light.x);
            ALBEDO *= 1.0 - fog.a;
            EMISSION = mix(EMISSION, fog.rgb, fog.a);
            float glow_red = max(max(side * sky.r, 0.12), 0.0);
            ALBEDO *= 1.0 - hurt;
            EMISSION = mix(EMISSION, vec3(0.75, 0.02, 0.015) * glow_red, hurt);
        }

        void light() {
            float n = dot(NORMAL, LIGHT);
            DIFFUSE_LIGHT += ATTENUATION * LIGHT_COLOR / PI * (max(n, 0.0) + ANIMAL_BOUNCE * bounce_v);
        }
        """;

    private static ShaderMaterial? _animals;

    /// <summary>Gemeinsames Material aller Tiere und Monster; das Sammelbild setzt <see cref="AnimalMeshes"/>.</summary>
    public static ShaderMaterial Animals => _animals ??= Make(AnimalShader);
}
