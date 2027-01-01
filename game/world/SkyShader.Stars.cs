namespace Selfcraft.Game.World;

/// <summary>
/// Der feste Sternhimmel (<see cref="Selfcraft.Core.Time.Stars"/>): Jede Blickrichtung wird in den Rahmen des Himmels gedreht und auf einen Würfel gelegt; in jedem
/// Feld darauf steht höchstens ein Stern, den eine kleine Tabelle nennt. So kostet der ganze Himmel einen Blick in die Tabelle. Dazu Milchstraße, Wandelsterne und
/// Sternschnuppen. Was ein Stern an Größe hat, richtet sich nach dem Bildpunkt: Im Fernrohr bleibt er ein Punkt, nur die Wandelsterne werden zu Scheiben.
/// </summary>
public static partial class SkyShader
{
    private const string StarCode = """

        uniform sampler2D star_table : filter_nearest, repeat_disable; // je Feld: Stelle darin, Helligkeit, Farbe
        uniform vec3 star_x = vec3(1.0, 0.0, 0.0); // wohin die Achsen des Himmels in der Welt zeigen, die dritte zum Pol
        uniform vec3 star_y = vec3(0.0, 1.0, 0.0);
        uniform vec3 star_pole = vec3(0.0, 0.0, 1.0);
        uniform vec3 galaxy = vec3(0.0, 0.0, 1.0); // Achse der Milchstraße und ihre hellste Stelle, im Rahmen des Himmels
        uniform vec3 bulge = vec3(1.0, 0.0, 0.0);
        uniform float star_pixel = 0.001;  // so breit ist ein Bildpunkt (Bogenmaß)
        uniform float star_deep = 0.0;     // im Fernrohr kommen schwache Sterne dazu, 0..1
        uniform vec4 planets[4];           // Richtung in der Welt, Helligkeit
        uniform vec4 planet_looks[4];      // Farbe, Halbmesser
        uniform vec4 meteor_from = vec4(0.0); // Richtung, Helligkeit
        uniform vec4 meteor_to = vec4(0.0);   // Richtung, wie weit sie ist

        const float STAR_CELLS = 40.0;

        // Seite des Würfels und Stelle darauf, wie Stars.Cell
        vec3 star_cell(vec3 r) {
            vec3 a = abs(r);
            vec3 f = a.x >= a.y && a.x >= a.z ? vec3(r.yz / a.x, r.x > 0.0 ? 0.0 : 1.0)
                : a.y >= a.z ? vec3(r.xz / a.y, r.y > 0.0 ? 2.0 : 3.0) : vec3(r.xy / a.z, r.z > 0.0 ? 4.0 : 5.0);
            return vec3((atan(f.xy) * (4.0 / PI) + 1.0) * 0.5 * STAR_CELLS, f.z);
        }

        vec3 star_way(vec2 at, float face) {
            vec2 t = tan((at / STAR_CELLS * 2.0 - 1.0) * (PI / 4.0));
            return normalize(face < 0.5 ? vec3(1.0, t) : face < 1.5 ? vec3(-1.0, t) : face < 2.5 ? vec3(t.x, 1.0, t.y)
                : face < 3.5 ? vec3(t.x, -1.0, t.y) : face < 4.5 ? vec3(t, 1.0) : vec3(t, -1.0));
        }

        vec3 star_tint(float warmth) {
            return warmth < 0.55 ? mix(vec3(0.66, 0.78, 1.0), vec3(0.98, 0.98, 1.0), warmth / 0.55) : mix(vec3(0.98, 0.98, 1.0), vec3(1.0, 0.6, 0.36), (warmth - 0.55) / 0.45);
        }

        vec3 planet_disc(vec3 d, int i) {
            vec4 p = planets[i], look = planet_looks[i];
            if (dot(d, p.xyz) < 0.9995) return vec3(0.0);
            vec3 right = normalize(cross(p.xyz, vec3(0.0, 1.0, 0.001))), up = cross(right, p.xyz);
            vec2 q = vec2(dot(d, right), dot(d, up));
            float big = max(look.w, star_pixel * 1.25), r = length(q);
            float disc = smoothstep(big + star_pixel * 0.7, big - star_pixel * 0.7, r);
            float detail = smoothstep(2.5, 6.0, look.w / star_pixel);
            vec3 col = look.rgb;
            vec2 s = q / big;
            if (detail > 0.0) {
                float z = sqrt(max(0.0, 1.0 - dot(s, s)));
                if (i == 0) { // die Botin steht nahe der Sonne: Sie hat Phasen wie der Mond
                    vec3 n = right * s.x + up * s.y - p.xyz * z;
                    col *= mix(1.0, smoothstep(-0.05, 0.25, dot(n, sun_dir)) * 1.15 + 0.03, detail);
                } else if (i == 1) {
                    col *= mix(1.0, 0.72 + 0.4 * smoothstep(0.35, 0.6, fbm(s * 1.7 + 3.0)) + 0.5 * smoothstep(0.78, 0.9, s.y), detail);
                } else {
                    float bands = sin(s.y * (i == 2 ? 15.0 : 9.0) + fbm(s * vec2(1.5, 4.0)) * 1.6);
                    col *= mix(1.0, 0.86 + 0.16 * bands, detail);
                    if (i == 2) col = mix(col, vec3(0.85, 0.4, 0.25), detail * 0.7 * smoothstep(1.0, 0.6, length((s - vec2(0.35, -0.35)) * vec2(4.5, 8.0))));
                }
                col *= mix(1.0, 0.45 + 0.55 * z, detail);
            }
            vec3 sum = col * p.w * disc;
            if (i == 2 && detail > 0.0) { // vier kleine Begleiter in einer Linie
                for (int k = 0; k < 4; k++) {
                    float turn = time_s * 0.002 * (1.0 + float(3 - k)) + float(k) * 2.1;
                    vec2 at = vec2(sin(turn) * (2.2 + 1.7 * float(k)), cos(turn) * 0.12) * look.w;
                    sum += vec3(0.9, 0.9, 1.0) * 0.55 * detail * exp(-dot(q - at, q - at) / (star_pixel * star_pixel * 1.6));
                }
            }
            if (i == 3 && detail > 0.0) { // der Ring, schräg gesehen, vorn über der Scheibe
                vec2 t = vec2(s.x * 0.94 + s.y * 0.34, -s.x * 0.34 + s.y * 0.94);
                float ring = length(vec2(t.x, t.y * 3.1)), soft = star_pixel / look.w * 1.6;
                float band = smoothstep(1.35, 1.35 + soft, ring) * smoothstep(2.25, 2.25 - soft, ring) * (1.0 - 0.75 * smoothstep(0.07, 0.03, abs(ring - 1.9)));
                float front = t.y < 0.0 ? 1.0 : 1.0 - smoothstep(1.0, 0.97, length(s));
                sum = mix(sum, vec3(0.95, 0.86, 0.66) * p.w * 0.8, band * front * detail * 0.9);
            }
            // ein Hof, solange er nur ein heller Punkt ist
            return sum + look.rgb * p.w * 0.16 * (1.0 - detail) * exp(-r / (star_pixel * 2.4));
        }

        vec3 stars(vec3 d) {
            vec3 r = vec3(dot(d, star_x), dot(d, star_y), dot(d, star_pole));
            // Je tiefer, desto mehr Luft liegt davor: blasser, und es flimmert stärker
            float clear = mix(0.3, 1.0, smoothstep(0.0, 0.3, d.y)), unrest = mix(0.5, 0.14, smoothstep(0.0, 0.5, d.y));
            vec3 at = star_cell(r);
            vec2 cell = clamp(floor(at.xy), vec2(0.0), vec2(STAR_CELLS - 1.0));
            vec2 next = cell + sign(at.xy - cell - 0.5);
            vec2 border = min(at.xy, STAR_CELLS - at.xy);
            float rim = smoothstep(0.0, 0.04, min(border.x, border.y)); // nur an den Kanten des Würfels fehlt das Feld nebenan
            vec3 sum = vec3(0.0);
            for (int i = 0; i < 4; i++) { // das eigene Feld und die drei nächsten, damit kein Hof an der Kante abbricht
                vec2 there = vec2((i & 1) == 0 ? cell.x : next.x, (i & 2) == 0 ? cell.y : next.y);
                if (there.x < 0.0 || there.y < 0.0 || there.x >= STAR_CELLS || there.y >= STAR_CELLS) continue;
                vec4 s = texelFetch(star_table, ivec2(int(at.z * STAR_CELLS + there.x), int(there.y)), 0);
                if (s.z <= 0.0) continue;
                float away = length(r - star_way(there + s.xy, at.z)) / star_pixel;
                if (away > 14.0) continue;
                float light = pow(s.z, 1.7) * 2.1 + 0.03, size = 0.72 + 0.85 * s.z;
                float twinkle = 1.0 + unrest * sin(time_s * (3.0 + 4.0 * s.x) + s.y * 60.0) * sin(time_s * (1.7 + 2.0 * s.y) + s.x * 40.0);
                float spot = exp(-away * away / (size * size)) + 0.07 * s.z * s.z * exp(-away / 2.6);
                sum += star_tint(s.w) * light * twinkle * spot * rim;
            }
            if (star_deep > 0.0) { // im Fernrohr: viele schwache dazwischen
                vec2 fine = at.xy * 9.0, k = floor(fine);
                vec3 h = hash3(vec3(k, at.z + 3.0));
                float off = dot(r, galaxy);
                if (h.x < 0.16 + 0.5 * exp(-off * off * 30.0)) {
                    vec2 spot = (k + 0.25 + 0.5 * hash3(vec3(k, at.z + 11.0)).xy) / 9.0;
                    float away = length(r - star_way(spot, at.z)) / star_pixel;
                    sum += star_tint(h.z) * (0.05 + 0.4 * pow(h.y, 5.0)) * exp(-away * away / 0.7) * star_deep;
                }
            }
            // Milchstraße: ein fleckiges Band mit dunklen Wolken darin, zur Mitte hin breiter und wärmer
            float off = dot(r, galaxy), near = dot(r, bulge) * 0.5 + 0.5;
            float wide = mix(0.11, 0.25, near * near * near);
            if (abs(off) < wide * 3.2) {
                float patchy = (fbm(r.xy * 5.0) + fbm(r.yz * 5.0 + 3.0) + fbm(r.zx * 5.0 + 7.0)) / 3.0;
                float lanes = (fbm(r.xy * 11.0 + 17.0) + fbm(r.yz * 11.0 + 23.0) + fbm(r.zx * 11.0 + 29.0)) / 3.0;
                float band = exp(-off * off / (wide * wide)), core = exp(-off * off / (wide * wide * 0.1));
                float dust = smoothstep(0.44, 0.6, lanes + 0.07 * core) * core;
                float shine = band * (0.35 + 1.4 * smoothstep(0.38, 0.62, patchy)) * (0.55 + 1.1 * near * near) * (1.0 - 0.8 * dust);
                sum += mix(vec3(0.5, 0.6, 0.85), vec3(0.9, 0.78, 0.62), near * near * band * 0.7) * shine * 0.042;
            }
            sum *= clear;
            for (int i = 0; i < 4; i++) sum += planet_disc(d, i) * mix(0.45, 1.0, clear);
            // Sternschnuppe: ein Strich, der vorn hell ist und hinten verglüht
            if (meteor_from.w > 0.0) {
                vec3 a = meteor_from.xyz, b = meteor_to.xyz;
                vec3 normal = normalize(cross(a, b)), ahead = normalize(cross(normal, a));
                float whole = acos(clamp(dot(a, b), -1.0, 1.0)), here = atan(dot(d, ahead), dot(d, a)) / whole;
                float side = abs(dot(d, normal)) / star_pixel, head = meteor_to.w;
                float tail = smoothstep(head - 0.42, head, here) * step(here, head) * step(0.0, here);
                float fade = smoothstep(0.0, 0.12, head) * (1.0 - smoothstep(0.75, 1.0, head));
                float streak = tail * tail * exp(-side * side / mix(0.5, 2.2, tail));
                float tip = length(d - normalize(a * cos(head * whole) + ahead * sin(head * whole))) / star_pixel;
                sum += (vec3(0.75, 0.95, 0.85) * streak * 1.3 + vec3(1.0, 0.97, 0.88) * 2.0 * exp(-tip * tip / 3.0)) * meteor_from.w * fade;
            }
            return sum;
        }
        """;
}
