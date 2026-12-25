using Godot;

namespace Selfcraft.Game.World;

/// <summary>Stoffe des kleinen Lebens am Wasser (<see cref="SmallLifeRenderer"/>): Tiere aus einem Netz je Art, Blasen und Schwebteilchen als kleine Scheiben.</summary>
public static partial class BlockMaterials
{
    // UV.x der Netze: 0 starr, 1 Schwanzschlag eines Fischs, 2 Flügel einer Libelle (durchscheinend). INSTANCE_CUSTOM: Licht vom Himmel, Licht von
    // Lampen, Takt, Tempo
    private static string SmallLifeShader => "shader_type spatial;\nrender_mode unshaded, cull_disabled;\n" + Common.Replace("void vertex() {", """
        varying vec2 small_light;
        varying float wing;
        varying vec2 wing_at;
        void vertex() {
            small_light = INSTANCE_CUSTOM.xy;
            wing_at = VERTEX.xz;
            wing = step(1.5, UV.x);
            if (UV.x > 0.5 && UV.x < 1.5) VERTEX.x += sin(TIME * INSTANCE_CUSTOM.w + INSTANCE_CUSTOM.z - VERTEX.z * 5.0) * 0.16 * smoothstep(-0.35, 0.6, VERTEX.z);
            if (wing > 0.5) VERTEX.y += sin(TIME * 95.0 + INSTANCE_CUSTOM.z + (VERTEX.z > 0.0 ? 1.6 : 0.0)) * abs(VERTEX.x) * 0.38;
        """) + """
        void fragment() {
            // Flügel: nur das Netz der Adern, dazwischen sieht man hindurch
            vec2 vein = mod(floor(wing_at * 260.0), vec2(4.0, 3.0));
            if (wing > 0.5 && vein.x > 0.5 && vein.y > 0.5) discard;
            vec3 n = normalize(world_normal), n2 = n * n;
            float side = n2.x * 0.75 + n2.z * 0.7 + n2.y * (n.y > 0.0 ? 1.1 : 0.5);
            vec3 light = max(shade_sky(small_light.x) * 1.35, block_light(small_light.y)) + water_glimmer(small_light.x);
            vec3 c = (wing > 0.5 ? vec3(0.17, 0.165, 0.13) : pow(COLOR.rgb, vec3(2.2))) * side * light;
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, small_light.x);
            ALBEDO = mix(c, fog.rgb, fog.a);
        }
        """;

    // Schwebteilchen: ein Würfel voller Punkte, der mit der Kamera wandert, ohne dass die Punkte es tun; INSTANCE_CUSTOM ist ihr Platz darin.
    // Blasen stehen, wo sie sind (INSTANCE_CUSTOM.w = 1)
    private static string SpecksShader => "shader_type spatial;\nrender_mode unshaded, cull_disabled, blend_mix, depth_draw_never;\n" + Common.Replace("void vertex() {", """
        uniform vec3 speck_drift = vec3(0.0);
        const float ROOM = 11.0;
        varying float bubble;
        varying float fade;
        void vertex() {
            bubble = INSTANCE_CUSTOM.w;
        """).Replace("world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;", """
            vec3 at = MODEL_MATRIX[3].xyz;
            float size = length(MODEL_MATRIX[0].xyz);
            fade = 1.0;
            if (bubble < 0.5) {
                vec3 own = INSTANCE_CUSTOM.xyz * ROOM + speck_drift * (0.7 + 0.6 * INSTANCE_CUSTOM.x)
                    + 0.12 * vec3(sin(TIME * 0.4 + INSTANCE_CUSTOM.y * 40.0), sin(TIME * 0.31 + INSTANCE_CUSTOM.z * 40.0), cos(TIME * 0.36 + INSTANCE_CUSTOM.x * 40.0));
                vec3 from = CAMERA_POSITION_WORLD - ROOM * 0.5;
                at = from + mod(own - from, ROOM);
                float far = length(at - CAMERA_POSITION_WORLD);
                fade = smoothstep(0.35, 0.9, far) * (1.0 - smoothstep(ROOM * 0.3, ROOM * 0.5, far)) * step(at.y, water_top - 0.05);
            }
            world_pos = at + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * size;
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world_pos, 1.0);
        """) + """
        void fragment() {
            if (underwater < 0.5) discard;
            float d = length(UV - 0.5) * 2.0;
            if (d > 1.0 || fade < 0.01) discard;
            vec3 bright = underwater_color * 5.0 + vec3(0.015);
            if (bubble > 0.5) {
                // Rand hell, innen fast klar, ein Glanzpunkt oben links
                float rim = smoothstep(0.55, 0.95, d), spot = 1.0 - smoothstep(0.0, 0.28, length(UV - vec2(0.36, 0.33)));
                ALBEDO = bright * (1.0 + spot);
                ALPHA = max(rim * 0.6, spot * 0.75) + 0.06;
            } else {
                ALBEDO = bright;
                ALPHA = (1.0 - d * d) * 0.34 * fade;
            }
        }
        """;

    private static ShaderMaterial? _smallLife, _specks;

    /// <summary>Jungfische, Wasserläufer, Libellen.</summary>
    public static ShaderMaterial SmallLife => _smallLife ??= Make(SmallLifeShader);

    /// <summary>Blasen und Schwebteilchen; nur mit dem Kopf unter Wasser zu sehen.</summary>
    public static ShaderMaterial Specks => _specks ??= Make(SpecksShader);
}
