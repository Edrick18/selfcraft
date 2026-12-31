namespace Selfcraft.Game.World;

/// <summary>
/// Grafik-Plan, Teil 2: eigener Himmel statt Godots Standardhimmel. Farbverlauf vom Horizont zum Zenit, Glühen um die tiefe Sonne
/// (Morgen- und Abendrot, danach die blaue Stunde), Sonnenscheibe mit Hof, Mond als beleuchtete Kugel (die Phase ergibt sich aus der
/// Richtung zur Sonne), Sterne, die sich mit der Nacht um den Himmelspol drehen, ein schwaches Himmelsband und zwei Wolkenschichten
/// (Haufenwolken und hohe Schleier), die im Wind ziehen und von der Sonne her hell sind. Alles aus Rauschen gerechnet, ohne Bilder.
/// Die Farben setzt der <see cref="SkyController"/> je Bild.
/// </summary>
public static class SkyShader
{
    public const string Code = """
        shader_type sky;

        uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0);
        uniform vec3 moon_dir = vec3(0.0, -1.0, 0.0);
        uniform vec3 zenith_color = vec3(0.32, 0.55, 0.86);
        uniform vec3 horizon_color = vec3(0.68, 0.8, 0.93);
        uniform vec3 glow_color = vec3(1.0, 0.45, 0.18);
        uniform float glow = 0.0;          // Morgen- und Abendrot 0..1
        uniform float night = 0.0;         // 0 Tag .. 1 Nacht
        uniform vec3 sun_color = vec3(1.0, 0.95, 0.85);
        uniform vec2 cloud_offset = vec2(0.0);
        uniform float cloud_cover_here = 0.4; // Haufenwolken 0..1
        uniform float cirrus_cover = 0.3;  // hohe Schleier 0..1
        uniform int cloud_layers = 5;      // Lagen Rauschen in den Wolken: weniger sind weicher und schneller
        uniform vec3 cloud_lit = vec3(1.0);
        uniform vec3 cloud_shade = vec3(0.6, 0.65, 0.72);
        uniform float star_angle = 0.0;
        uniform float time_s = 0.0;
        uniform float haze = 0.0;          // Dunst und Nebel 0..1 (Paket Weather)
        uniform vec3 haze_color = vec3(0.7);
        uniform vec2 cover_slope = vec2(0.0); // dorthin (x, z) sind die Wolken dichter: Von dort zieht eine Front heran
        uniform float aurora = 0.0;        // Polarlicht 0..1
        uniform int aurora_steps = 18;     // Schichten darin: weniger sind schneller
        // Grafik-Plan, Teil 38: Strahlenfächer bei tiefer Sonne und Knie der Helligkeit (vorläufig von Claude)
        const float RAY_STRENGTH = 0.35, RAY_FALLOFF = 1.6, KNEE = 0.7, KNEE_ROOM = 0.45;

        // Hash mit kleinen Faktoren, damit es auch bei großen Koordinaten nicht in Streifen zerfällt
        float hash2(vec2 p) {
            vec3 p3 = fract(vec3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return fract((p3.x + p3.y) * p3.z);
        }

        vec3 hash3(vec3 p) {
            p = fract(p * vec3(0.1031, 0.1030, 0.0973));
            p += dot(p, p.yxz + 33.33);
            return fract((p.xxy + p.yxx) * p.zyx);
        }

        float noise(vec2 p) {
            vec2 i = floor(p);
            vec2 f = fract(p);
            vec2 u = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash2(i), hash2(i + vec2(1.0, 0.0)), u.x), mix(hash2(i + vec2(0.0, 1.0)), hash2(i + vec2(1.0, 1.0)), u.x), u.y);
        }

        float layers(vec2 p, int count) {
            float v = 0.0, a = 0.5;
            for (int i = 0; i < count; i++) {
                v += a * noise(p);
                p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p;
                a *= 0.5;
            }
            return v + a - 0.015625; // was die fehlenden Lagen im Mittel dazugäben; bei fünf ist das null
        }

        float fbm(vec2 p) { return layers(p, 5); }

        // Drehung um eine Achse (Rodrigues)
        vec3 rotate(vec3 v, vec3 axis, float a) {
            return v * cos(a) + cross(axis, v) * sin(a) + axis * dot(axis, v) * (1.0 - cos(a));
        }

        vec3 stars(vec3 d) {
            // Himmelspol im Norden (−Z), 40° über dem Horizont
            vec3 r = rotate(d, normalize(vec3(0.0, 0.64, -0.77)), star_angle);
            vec3 p = r * 220.0;
            vec3 cell = floor(p);
            vec3 h = hash3(cell);
            float lum = 0.0;
            if (h.x > 0.93) {
                vec3 star = cell + 0.2 + 0.6 * hash3(cell + 17.0);
                float dist = length(p - star);
                float bright = pow(h.y, 6.0) * 2.5 + 0.25;
                float twinkle = 0.75 + 0.25 * sin(time_s * (2.0 + 3.0 * h.z) + h.x * 60.0);
                lum = bright * twinkle * smoothstep(0.16, 0.0, dist);
            }
            vec3 tint = mix(vec3(0.75, 0.82, 1.0), vec3(1.0, 0.88, 0.72), h.z);
            // schwaches Himmelsband
            float band = exp(-pow(dot(r, normalize(vec3(0.5, 0.2, 0.84))), 2.0) * 22.0);
            // aus drei Ebenen gemischt, damit das Rauschen nicht in eine Richtung gezogen wird
            float cloudy = (fbm(r.xy * 6.0) + fbm(r.yz * 6.0 + 3.0) + fbm(r.zx * 6.0 + 7.0)) / 3.0;
            float milky = band * smoothstep(0.4, 0.7, cloudy) * 0.03;
            return tint * lum + vec3(0.55, 0.6, 0.75) * milky;
        }

        vec3 moon(vec3 d, out float cover) {
            cover = 0.0;
            float radius = 0.021;
            float c = dot(d, moon_dir);
            if (c < cos(radius)) return vec3(0.0);
            vec3 right = normalize(cross(moon_dir, abs(moon_dir.y) > 0.99 ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 1.0, 0.0)));
            vec3 up = cross(right, moon_dir);
            vec2 q = vec2(dot(d, right), dot(d, up)) / sin(radius);
            float r2 = dot(q, q);
            if (r2 > 1.0) return vec3(0.0);
            vec3 n = right * q.x + up * q.y - moon_dir * sqrt(1.0 - r2);
            float lit = max(dot(n, sun_dir), 0.0);
            float maria = 0.78 + 0.22 * smoothstep(0.3, 0.7, fbm(q * 2.3 + 5.0));
            cover = smoothstep(1.0, 0.92, r2);
            return vec3(1.0, 0.97, 0.9) * (lit * 2.2 + 0.02) * maria * cover;
        }

        // Polarlicht: gefaltete Vorhänge aus Licht, unten scharf und grün, nach oben ausgefranst und violett. Der Blick geht durch waagerechte Schichten;
        // in jeder steht dasselbe Band ein Stück weiter oben, so werden aus Linien senkrechte Strahlen. Alles zieht langsam.
        float ripple(float x, float row) { // Rauschen entlang einer Linie, halb so teuer
            float i = floor(x), f = x - i;
            return mix(hash2(vec2(i, row)), hash2(vec2(i + 1.0, row)), f * f * (3.0 - 2.0 * f));
        }

        vec3 northern_light(vec3 d) {
            vec3 sum = vec3(0.0);
            float slow = time_s * 0.012;
            float jitter = hash2(floor(d.xz / (d.y + 0.2) * 900.0)) - 0.5;
            for (int i = 0; i < aurora_steps; i++) {
                float f = (float(i) + 0.5 + jitter * 0.9) / float(aurora_steps); // 0 unten .. 1 oben
                vec2 p = d.xz * (1.0 + 0.85 * f) / (d.y + 0.09);
                // zwei Bänder von Osten nach Westen, das eine höher über dem Norden, in weiten Falten
                vec2 bend = vec2(ripple(p.x * 0.55 + slow + 63.0, 23.0), ripple(p.x * 0.42 - slow * 0.8 + 87.0, 49.0)) * 2.0 - 1.0;
                float fold = (noise(vec2(p.x * 2.1 - slow * 2.0 + 211.0, p.y * 0.6 + 19.0)) - 0.5) * 0.5;
                float a = abs(p.y + 1.55 + bend.x * 1.05 + fold);
                float b = abs(p.y + 3.7 + bend.y * 1.6 - fold * 1.3);
                float line = exp(-a * a * 110.0) + 0.22 * exp(-a * a * 14.0) + 0.75 * exp(-b * b * 30.0); // ein scharfer Faltensaum in einem weichen Schein
                if (line < 0.008) continue; // der meiste Himmel liegt neben den Bändern
                // Strahlen im Band und Stellen, an denen es heller und dunkler wird
                float comb = noise(vec2(p.x * 10.0 + fold * 2.5 + slow * 5.0 + 157.3, slow * 3.0 + 31.0)) * 0.6 + noise(vec2(p.x * 25.0 + fold * 5.0 - slow * 7.0 + 391.7, slow * 4.0 + 78.0)) * 0.4; // weit weg von null, dort ist hash2 immer 0
                float rays = 0.42 + 1.9 * comb * comb;
                float glowing = smoothstep(0.22, 0.7, noise(vec2(p.x * 0.7 + 40.0 - slow * 1.6, slow * 1.3 + 27.0)));
                float up = smoothstep(0.0, 0.06, f) * exp(-f * mix(5.2, 1.7, clamp(rays, 0.0, 1.0)));
                vec3 tone = mix(vec3(0.16, 0.95, 0.42), vec3(0.14, 0.62, 0.72), smoothstep(0.12, 0.45, f));
                tone = mix(tone, vec3(0.52, 0.22, 0.72), smoothstep(0.4, 0.85, f));
                sum += tone * line * rays * glowing * up;
            }
            sum *= 6.3 / float(aurora_steps);
            // ein stiller grüner Schein über dem nördlichen Horizont, darin stehen die Bänder
            float north = smoothstep(-0.25, 0.9, -d.z / max(length(d.xz), 1e-3));
            sum += vec3(0.05, 0.26, 0.15) * north * exp(-abs(d.y - 0.2) * 5.0) * 0.32;
            return sum * smoothstep(0.02, 0.16, d.y) * mix(0.45, 1.0, north);
        }

        void sky() {
            vec3 d = normalize(EYEDIR);
            float h = d.y;
            float t = pow(clamp(h, 0.0, 1.0), 0.5);
            vec3 col = mix(horizon_color, zenith_color, t);
            if (h < 0.0) col = mix(horizon_color, horizon_color * 0.8, clamp(-h * 2.0, 0.0, 1.0));

            // Glühen um die tiefe Sonne, am stärksten am Horizont
            float sd = dot(d, sun_dir);
            float toward = max(dot(normalize(vec2(d.x, d.z) + 1e-5), normalize(vec2(sun_dir.x, sun_dir.z) + 1e-5)), 0.0);
            float band = exp(-max(h, 0.0) * 7.0);
            col += glow_color * glow * band * (0.25 + 0.8 * pow(toward, 3.0)); // Teil 35: weniger, sonst überstrahlt es weiß (vorher 0,3 + 1,1)
            col += glow_color * glow * pow(max(sd, 0.0), 24.0) * 0.45; // Teil 35: vorher 0,6
            // Grafik-Plan, Teil 35: weiter, warmer Hof bei tiefer Sonne (gelb zur Sonne, rosa nach außen)
            col += vec3(1.0, 0.62, 0.22) * glow * pow(max(sd, 0.0), 6.0) * 0.4; // Teil 38: gelb-orange statt rosa-gelb (vorher Mischung aus Glühen und 1 | 0,82 | 0,45, 0,28)
            // Hof um die Sonne am Tag; bei tiefer Sonne in der Farbe des Glühens statt weiß (Teil 35)
            float sun_up = smoothstep(-0.05, 0.02, sun_dir.y);
            vec3 halo = mix(sun_color, vec3(1.0, 0.66, 0.3), glow * 0.75); // Teil 38: oranger (vorher 1 | 0,78 | 0,42 zu 70 %)
            col += halo * (pow(max(sd, 0.0), 300.0) * 0.8 + pow(max(sd, 0.0), 20.0) * 0.12 * (1.0 - 0.4 * glow)) * (1.0 - night) * sun_up;

            if (!AT_CUBEMAP_PASS) {
                float above = smoothstep(-0.01, 0.06, h);
                // Sterne und Mond hinter den Wolken
                vec3 back = vec3(0.0);
                back += stars(d) * night * above;
                if (aurora * night > 0.02 && h > 0.02 && haze < 0.95) back += northern_light(d) * aurora * night * night * 0.34;
                float moon_cover;
                vec3 m = moon(d, moon_cover);
                back += m * (0.35 + 0.65 * night) * smoothstep(-0.02, 0.01, h);
                col = mix(col, col * 0.4, moon_cover * night * 0.8) + back;
                // Sonnenscheibe
                float disc = smoothstep(0.99985, 0.99992, sd);
                col += sun_color * disc * (3.0 + 11.0 * smoothstep(0.0, 0.3, sun_dir.y)) * smoothstep(-0.03, 0.0, h);
                // Grafik-Plan, Teil 38 (siebter Vergleich: in Vintage Story fächern bei tiefer Sonne Strahlen über den ganzen Himmel):
                // Streifen nach dem Winkel um die Sonne, zur Sonne hin kräftiger, ziehen langsam; nicht in Spiegelung und Umgebungslicht
                if (glow > 0.01) {
                    vec3 ax = normalize(cross(sun_dir, vec3(0.0, 1.0, 0.0)) + vec3(1e-4, 0.0, 0.0));
                    vec3 ay = cross(ax, sun_dir);
                    vec2 q = normalize(vec2(dot(d, ax), dot(d, ay)) + 1e-6);
                    float spread = acos(clamp(sd, -1.0, 1.0));
                    float stripes = noise(q * 7.0 + vec2(time_s * 0.01, 0.0)) * 0.6 + noise(q * 19.0 + vec2(4.1, time_s * 0.015)) * 0.4;
                    stripes = smoothstep(0.42, 0.78, stripes);
                    float fan = stripes * exp(-spread * RAY_FALLOFF) * smoothstep(0.02, 0.1, spread) * smoothstep(-0.03, 0.03, h)
                              * glow * smoothstep(-0.04, 0.02, sun_dir.y) * (1.0 - night);
                    col += mix(glow_color, vec3(1.0, 0.82, 0.5), 0.6) * fan * RAY_STRENGTH;
                }

                // Wolken: Ebene über dem Spieler, Haufenwolken unten, Schleier oben; zu einer Front hin dichter
                float cloud_cover = clamp(cloud_cover_here + dot(d.xz, cover_slope) * smoothstep(0.0, 0.25, h), 0.0, 1.0);
                if (h > 0.0 && cloud_cover + cirrus_cover > 0.0) {
                    vec2 uv = d.xz / (h + 0.05);
                    vec2 cu = uv * 2.2 + cloud_offset;
                    float n = layers(cu, cloud_layers);
                    float cumulus = smoothstep(1.0 - cloud_cover, 1.0 - cloud_cover + 0.22, n);
                    float toward_sun = layers(cu + normalize(sun_dir.xz + 1e-5) * 0.12, cloud_layers);
                    float lit = clamp(0.55 + (n - toward_sun) * 5.0, 0.0, 1.0);
                    vec3 ccol = mix(cloud_shade, cloud_lit, lit);
                    ccol += cloud_lit * pow(max(sd, 0.0), 8.0) * (1.0 - cumulus) * 0.6; // heller Rand zur Sonne
                    vec2 ci = uv * 0.7 + cloud_offset * 0.5;
                    float cirrus = smoothstep(0.55, 0.85, layers(vec2(ci.x * 0.8, ci.y * 1.7) + 11.0, cloud_layers)) * cirrus_cover * (1.0 - 0.7 * night);
                    float fade = smoothstep(0.02, 0.2, h);
                    col = mix(col, mix(cloud_lit, horizon_color, 0.3), cirrus * 0.45 * fade);
                    col = mix(col, ccol, cumulus * 0.93 * fade);
                }
            }
            // Paket Weather: Dunst liegt vor allem, am Horizont am dichtesten; im Nebel bleibt von der Sonne eine matte Scheibe
            if (haze > 0.0) {
                float murky = 1.0 - exp(-pow(haze, 1.3) * 2.4 * (0.35 + 0.42 / (max(h, 0.0) + 0.2)));
                col = mix(col, haze_color * (1.0 + 0.35 * pow(max(sd, 0.0), 10.0) * (1.0 - night)), murky);
            }
            // Teil 38: zur tiefen Sonne hin weniger Blau und Grün, so wird der Kern gelb-orange statt cremeweiß
            col *= mix(vec3(1.0), vec3(1.0, 0.86, 0.6), glow * (1.0 - night) * pow(max(sd, 0.0), 3.0));
            // Teil 38: bei tiefer Sonne die Helligkeit über Weiß zusammendrücken, ohne den Farbton zu ändern; sonst bleicht der
            // Tonemapper Kern und Scheibe zu Creme (am Tag ohne Glühen unverändert)
            float peak = max(col.r, max(col.g, col.b));
            float squeeze = glow * (1.0 - night);
            if (peak > KNEE && squeeze > 0.0) {
                float target = KNEE + (1.0 - exp(-(peak - KNEE) * 1.5)) * KNEE_ROOM;
                col = mix(col, col * (target / peak), squeeze);
            }
            COLOR = col;
        }
        """;
}
