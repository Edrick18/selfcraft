using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Räucherrauch: der Schwaden unter der Decke und der dünne Faden aus der Pfanne (<see cref="FireRenderer"/>, FireRenderer.Smolder.cs). Beide sind keine
/// Teilchen, sondern Luft in einem unsichtbaren Kasten: Je Bildpunkt wird gerechnet, wie viel Rauch der Blick darin durchquert, bis er hinten
/// herauskommt oder auf etwas Festes trifft. Darum schneidet keine Wand etwas ab, und stoßen zwei Kästen aneinander, sieht man keine Fuge.
/// Beleuchtet wird er wie ein grauer Block an derselben Stelle: dieselben Kurven und Lichtfarben, samt der Fackel in der Hand.
/// </summary>
public static partial class BlockMaterials
{
    private static string SmokeVeilShader => "shader_type spatial;\nrender_mode unshaded, cull_front, blend_mix, depth_draw_never, depth_test_disabled, shadows_disabled;\n" + Common + """
        uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
        uniform vec2 smoke_wind = vec2(0.0);
        // Höhe des Kastens, Dichte je Block, Abfall zur Seite (0 = keiner), Art: 0 Schwaden, 1 Faden unter einem Dach, 2 Faden im Freien
        instance uniform vec4 smoke_form = vec4(1.0, 0.5, 0.0, 0.0);
        // Himmelslicht und Blocklicht (SmokeLight): Wert an der Ecke des Blocks der Pfanne, Zunahme je Block nach X und Z
        instance uniform vec3 smoke_sky = vec3(1.0, 0.0, 0.0);
        instance uniform vec3 smoke_torch = vec3(0.0);
        // Schwaden: halbe Breite in X und Z, Mitte vom Block der Pfanne aus
        instance uniform vec4 smoke_box = vec4(0.5, 0.5, 0.5, 0.5);
        const vec3 TONE = vec3(0.34, 0.33, 0.315); // neutral, kaum warm; die Farbe kommt vom Licht
        const float RISE = 0.42; // Blöcke je Sekunde

        // Ganzzahlig gestreut: Mit Sinus gerechnet, kommen an Nachbarzellen verschiedene Werte heraus, und man sieht Kanten im Rauch
        float smoke_hash(ivec3 p) {
            uint h = uint(p.x) * 374761393u + uint(p.y) * 668265263u + uint(p.z) * 1440662683u;
            h = (h ^ (h >> 13u)) * 1274126177u;
            return float((h ^ (h >> 16u)) & 65535u) / 65535.0;
        }
        float smoke_noise(vec3 p) {
            ivec3 i = ivec3(floor(p));
            vec3 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            vec4 low = vec4(smoke_hash(i), smoke_hash(i + ivec3(1, 0, 0)), smoke_hash(i + ivec3(0, 1, 0)), smoke_hash(i + ivec3(1, 1, 0)));
            vec4 high = vec4(smoke_hash(i + ivec3(0, 0, 1)), smoke_hash(i + ivec3(1, 0, 1)), smoke_hash(i + ivec3(0, 1, 1)), smoke_hash(i + ivec3(1, 1, 1)));
            vec4 v = mix(low, high, f.z);
            return mix(mix(v.x, v.y, f.x), mix(v.z, v.w, f.x), f.y);
        }

        // Mitte eines der beiden Fäden in der Höhe y: unten ruhig, nach oben schlängelt er sich weiter, im Freien neigt ihn der Wind
        vec2 strand_at(float y, float which, float wind) {
            float a = y * 3.4 - TIME * RISE * 3.4 + which * 2.6, b = y * 7.9 - TIME * RISE * 7.9 + which * 4.1;
            float reach = 0.02 + 0.085 * y;
            return vec2(sin(a) + 0.35 * sin(b), cos(a * 0.83 + 1.0) + 0.35 * cos(b * 1.1)) * reach + vec2(which - 0.5, 0.5 - which) * 0.16 * exp(-y) + smoke_wind * (wind * y * y);
        }

        void fragment() {
            vec3 to = world_pos - CAMERA_POSITION_WORLD;
            float leave = length(to);
            vec3 dir = to / leave;
            dir += vec3(1e-5) * (1.0 - step(vec3(1e-5), abs(dir)));
            float d = textureLod(depth_tex, SCREEN_UV, 0.0).r;
            float stop = 1e5; // so weit reicht der Blick, bis etwas Festes kommt
            if (d > 1e-6) {
                vec4 g = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, d, 1.0);
                stop = length(g.xyz / g.w);
            }
            vec3 cam = CAMERA_POSITION_WORLD - NODE_POSITION_WORLD; // vom Fuß des Fadens oder der Mitte des Schwadens aus
            vec3 seen = cam + dir * min(leave, stop);
            float alpha = 0.0, ember = 0.0;
            if (smoke_form.w < 0.5) {
                vec3 size = vec3(smoke_box.x, smoke_form.x * 0.5, smoke_box.y);
                vec3 a = (-size - cam) / dir, b = (size - cam) / dir;
                vec3 first = min(a, b);
                float enter = max(max(max(first.x, first.y), first.z), 0.0), way = min(leave, stop) - enter;
                if (way <= 0.0) discard;
                float sum = 0.0;
                for (int i = 0; i < 8; i++) {
                    vec3 p = cam + dir * (enter + way * (float(i) + 0.5) / 8.0);
                    p.xz += smoke_box.zw;
                    float n = smoke_noise(p * vec3(1.15, 1.9, 1.15) + vec3(TIME * 0.11, -TIME * 0.07, TIME * 0.08));
                    // nach unten läuft er weich aus, an jeder Stelle verschieden tief
                    float h = clamp((p.y / smoke_form.x + 0.5) * 1.35 - 0.35 * n, 0.0, 1.0);
                    float wide = length(p.xz - vec2(0.5));
                    sum += h * h * (3.0 - 2.0 * h) * (0.5 + n) * mix(1.0, 1.0 - smoothstep(0.35, 1.45, wide), smoke_form.z);
                }
                alpha = 1.0 - exp(-sum / 8.0 * way * smoke_form.y);
                seen = cam + dir * (enter + way * 0.5);
                seen.xz += smoke_box.zw;
            } else {
                // Faden: die Stelle, an der der Blick ihm am nächsten kommt; ein paar Schritte reichen, weil er fast senkrecht steht
                vec3 from = cam + vec3(-0.5, 0.0, -0.5);
                float flat_way = max(dot(dir.xz, dir.xz), 0.03), clear = 1.0, wind = smoke_form.w > 1.5 ? 1.0 : 0.0;
                for (float which = 0.0; which < 1.5; which += 1.0) {
                    vec2 c = vec2(0.0);
                    float t = 0.0;
                    for (int i = 0; i < 4; i++) {
                        t = clamp(dot(c - from.xz, dir.xz) / flat_way, 0.0, leave);
                        c = strand_at(clamp(from.y + dir.y * t, 0.0, smoke_form.x), which, wind);
                    }
                    float y = from.y + dir.y * t, share = y / smoke_form.x;
                    if (share <= 0.0 || share >= 1.0) continue;
                    float w = 0.05 + 0.075 * y, off = length(from.xz + dir.xz * t - c) / w;
                    float n = smoke_noise(vec3(which * 7.0, (y - TIME * RISE) * 2.3, off * 0.7));
                    float a = exp(-off * off) * smoke_form.y * sqrt(0.05 / w) * (0.35 + 1.1 * n);
                    a *= smoothstep(0.0, 0.12, y) * (1.0 - smoothstep(wind > 0.5 ? 0.35 : 0.7, 1.0, share)) * smoothstep(-w, w, stop - t);
                    clear *= 1.0 - clamp(a, 0.0, 1.0);
                    ember = max(ember, exp(-y * 5.0));
                    seen = cam + dir * t;
                }
                alpha = 1.0 - clear;
            }
            if (alpha < 0.003) discard;
            float torch = clamp(smoke_torch.x + dot(smoke_torch.yz, seen.xz), 0.0, 1.0), open_sky = clamp(smoke_sky.x + dot(smoke_sky.yz, seen.xz), 0.0, 1.0);
            // Himmelslicht wie bei den Blöcken ohne den Anteil der Sonne; die trifft ihn nur im Freien. Dazu ihr mittlerer Seitenschatten
            vec3 sky = shade_sky(open_sky) + sky_color * sky_light(open_sky) * sun_share * 2.0 * smoothstep(0.93, 1.0, open_sky);
            vec3 light = max(sky, block_light(torch)) * 0.8;
            vec3 color = TONE * light + torch_color * vec3(1.0, 0.6, 0.35) * ember * 0.1;
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, open_sky);
            ALBEDO = mix(color, fog.rgb, fog.a);
            ALPHA = clamp(alpha, 0.0, 1.0);
        }
        """;

    private static ShaderMaterial? _smokeVeil;

    /// <summary>Rauch aus der Räucherpfanne; Form und Licht stehen je Kasten in <c>smoke_form</c>, <c>smoke_sky</c> und <c>smoke_torch</c>.</summary>
    public static ShaderMaterial SmokeVeil
    {
        get
        {
            if (_smokeVeil is not null) return _smokeVeil;
            _smokeVeil = Make(SmokeVeilShader);
            _smokeVeil.RenderPriority = 2; // nach Wasser und Glas
            return _smokeVeil;
        }
    }
}
