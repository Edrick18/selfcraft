using System.Linq;
using Godot;
using Godot.Collections;
using Selfcraft.Core.Content;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Texturen und Materialien für Blöcke. Einmal erzeugt, von allen Chunks geteilt.
///
/// Licht: Jede Ecke trägt Himmelslicht und Fackellicht getrennt (Farbe G und B, R ist der Schatten).
/// Der Shader verrechnet das Himmelslicht mit der Tageshelligkeit (<see cref="SetDaylight"/>),
/// deshalb wird bei Tag und Nacht nichts neu gebaut.
///
/// Grafik-Plan, Teil 1: Bei Tag kommt ein Teil des Himmelslichts (<see cref="SetSunShare"/>) als gerichtete Sonne mit Schatten
/// (ein <c>DirectionalLight3D</c> im <see cref="SkyController"/>), der Rest als Umgebungslicht mit Seiten- und Eckenschatten. Die Sonne
/// trifft nur Stellen, die den Himmel sehen; so bleiben Höhlen dunkel, auch jenseits der Schattenweite.
///
/// Teil 2: Der Nebel wird im Shader gerechnet (<see cref="SetFog"/>): Dunst in der Ferne wie bisher und Nebel nach Höhe, der am Morgen
/// in Tälern und über dem Wasser liegt; er wächst mit dem Abstand, damit das Nahe klar bleibt.
///
/// Teil 3: Wasser zeichnet sich selbst (<see cref="LiquidShader"/>): Wellen, Spiegelung des Himmels nach Blickwinkel, Sonnenglanz, Farbe
/// und Durchsicht nach der Tiefe bis zum Grund (Tiefenpuffer), Schaum am Ufer, ziehende Strömung nach der Richtung aus dem Flächenbau.
/// Mit dem Kopf unter Wasser wird alles trüb und blaugrün (<see cref="SetUnderwater"/>).
///
/// Teil 4: Gras und Laub färben sich nach dem Klima ihrer Säule (Temperatur und Regen im Fach „Färbung“, siehe <c>ColumnClimate</c>),
/// Laub im Herbst je Block rot, orange oder gelb (<see cref="SetAutumn"/>). Pflanzen und Laub schwingen im Wind (Windanteil im Alpha
/// der Eckfarbe, Stärke <see cref="SetWind"/>); der Fuß der Pflanzen bleibt stehen.
///
/// Kühles Licht: Leuchtpilze und Glühwürmchen geben blaugrünes Licht statt fackelwarmem. Ihr Anteil am Blocklicht der Ecke steht in
/// <c>CUSTOM0.x</c>; Netze ohne solches Licht haben das Fach nicht, dort ist er 0. Elektrisches Licht ist so warm wie Fackellicht, flackert
/// aber nicht; sein Anteil steht in <c>CUSTOM0.y</c>.
/// </summary>
public static partial class BlockMaterials
{
    // Kachelstapel und tile_color() kommen aus TileStacks, passend zur Zahl der Kacheln
    private static readonly string Common = TileStacks.ShaderCode(BlockRegistry.TileCount) + """
        uniform float daylight = 1.0;
        uniform vec3 sky_color = vec3(1.0);
        // Feuerlicht (0.44): nahe der Flamme hell und gelborange, zum Rand des Lichtkreises hin tief orange, im Dunkeln der matte Grundton von früher
        // (Teil 14: überall 1 | 0,8 | 0,56, das sah an der Wand nach Braun aus)
        uniform vec3 torch_color = vec3(1.22, 0.79, 0.4);
        const vec3 TORCH_RIM = vec3(1.12, 0.63, 0.31), TORCH_DARK = vec3(0.95, 0.76, 0.56);
        vec3 flame_tone(float l) { return mix(mix(TORCH_DARK, TORCH_RIM, smoothstep(0.026, 0.09, l)), torch_color, smoothstep(0.08, 0.6, l)); }
        uniform vec3 cool_color = vec3(0.32, 0.95, 0.85); // Leuchtpilze und Glühwürmchen: blaugrün, so hell wie die Fackelfarbe
        uniform vec3 season_color = vec3(0.36, 0.6, 0.22);
        uniform float season_strength = 0.0;
        // Anteil des Himmelslichts, der als gerichtete Sonne kommt (0 nachts, ohne Sonnenlicht)
        uniform float sun_share = 0.0;
        // So viel mehr Himmelslicht haben Zimmer und Höhlen als Stellen im Freien: Der kräftigere Gegensatz von 0.44 und das schwere Wetter gelten draußen, im Haus
        // soll es so hell sein wie bis 0.43 (SkyController.Indoors)
        uniform float indoor_gain = 1.0;
        varying vec3 world_normal;
        varying vec3 world_pos;
        // FAR (BlockMaterials.Far.cs): Fernland ruht und trägt weder Fackellicht noch Pflanzen, seine vielen Ecken geben darum nur Lage und Richtung weiter
        #ifdef FAR
        #define rest_pos world_pos
        #define plant_v 0.0
        #define weed_v 0.0
        #define block_tone vec4(1.0, 0.0, 0.0, 0.0)
        #else
        varying vec3 rest_pos; // Stelle ohne Wind, für Werte je Block
        #endif
        // Teil 2: Dunst in der Ferne (Anfang, Ende) und Nebel nach Höhe (Obergrenze, Stärke) in der Farbe des Horizonts
        uniform vec3 fog_color = vec3(0.68, 0.8, 0.93);
        uniform vec2 fog_depth = vec2(80.0, 120.0);
        uniform float mist_top = 118.0;
        uniform float mist_amount = 0.0;
        uniform vec3 mist_color = vec3(0.8, 0.84, 0.88);
        // Teil 18: Luftperspektive ab aerial_start über die ganze Entfernung (in tiefer Luft dichter), Taldunst unter mist_top auch am Tag
        uniform float aerial_start = 20.0;      // so nah bleibt alles klar
        uniform float aerial_distance = 300.0;  // Blöcke dahinter, bis der Dunst auf Meereshöhe 63 % seiner Stärke hat
        uniform float aerial_strength = 0.55;
        uniform float aerial_falloff = 80.0;    // so viele Blöcke höher ist die Luft um 63 % dünner
        uniform float sea_level = 114.0;
        uniform vec2 tide = vec2(0.0, -100.0); // Ebbe: Blöcke unter Hochwasser, Jahresmittel der Frostgrenze (BlockMaterials.Tides.cs)
        uniform vec3 aerial_color = vec3(0.62, 0.74, 0.9);
        uniform float valley_haze = 0.08;       // Taldunst am Tag, der Morgennebel kommt dazu
        // Fernland: so weit (Blöcke) reicht die Sicht, im Regen weniger; 0 ohne Fernland, dann ist alles wie bisher
        uniform float far_sight = 0.0;
        // Mit Fernland: so viel vom Dunst bleibt bis in mittlere Entfernung; zum Horizont hin wird er immer voll
        uniform float air_share = 1.0;
        uniform float open_air = 0.0;           // steht die Kamera im Freien (1) oder unter Tage und unter Dächern (0)
        uniform float forest_haze = 0.0;        // Grafik-Plan, Teil 29: Dunst zwischen den Stämmen, wenn die Kamera im Wald steht
        // Sonne und Morgen-/Abendrot wie im Himmels-Shader: für den Glanz des Wassers und (Teil 21) warmen Dunst zur Sonne hin
        uniform vec3 glow_color = vec3(1.0, 0.45, 0.18);
        uniform float glow = 0.0;
        uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0);
        uniform vec3 sun_color = vec3(1.0, 0.95, 0.85);
        // Teil 4: Wind und Klima
        uniform float wind_strength = 0.06;
        uniform vec2 wind_dir = vec2(0.8, 0.6);
        uniform float autumn = 0.0;
        uniform float climate_strength = 0.85;
        // Vintage-Ton: so viel Farbkraft behalten die kahle Rasenfläche (x), Halme und Kräuter (y) und Laub (z). Der Rasen liegt voll in der Sonne, zwischen
        // Halmen ist Schatten; darum war er viel greller als die Wiese daneben. turf_dim macht ihn dazu eine Spur dunkler
        uniform vec3 green_keep = vec3(0.86, 1.0, 1.06); // 0.44: vorher 0,53 | 0,8 | 0,88
        uniform float turf_dim = 0.9;
        // Teil 3: Kopf unter Wasser
        uniform float underwater = 0.0;
        uniform vec3 underwater_color = vec3(0.03, 0.12, 0.13);
        uniform float underwater_sight = 12.0;  // nach so vielen Blöcken sind zwei Drittel im Trüben verschwunden
        uniform float water_top = -1000.0;      // Höhe der Wasserfläche über der Kamera
        uniform float water_fill = 3.0;         // Restlicht der Trübung, wo im Wasser kein Himmelslicht mehr ankommt (0 = keins)
        uniform float wetness = 0.0; // Teil 9: nach Regen
        // Feuer animiert (Teil 2): Fackel- und Feuerlicht flackert leicht, als Welle durch den Raum, damit nicht alles im Gleichtakt zuckt
        // Ton des Blocklichts: x dieses Flackern, y Anteil kühlen Lichts (flackert nicht); z die Kachel, die über der eigentlichen liegt (Erz auf Gestein,
        // 0 keine); in einem Fach, um keine Übergabe mehr zu brauchen
        #ifndef FAR
        // w Färbung des Himmelslichts durch Fenster: −1 grünlich (Butzen) bis 1 gelblich (Leinen, Pergament, Horn)
        varying vec4 block_tone;
        // Grafik-Plan, Teil 20: 1 bei Laub (Färbungskennung mit Laub-Stelle), für Farbe und Durchleuchten
        varying float leaf_v;
        varying float plant_v; // Teil 24: Pflanzen (Windanteil ohne Laub), zur Spitze 1
        varying float weed_v;  // Wasserwelt: 1 bei Pflanzen, die sich im Wasser wiegen
        #ifdef LIQUID
        varying float film_v;  // nasser Grund bei Ebbe: so hoch liegt er über dem Wasser, −1000 bei allem anderen
        #endif
        #endif

        float leaf_of(float tint) { return tint > 1.5 && mod(tint - 1.0, 131072.0) > 65535.5 ? 1.0 : 0.0; }

        #ifdef FAR
        void vertex() {
            world_normal = NORMAL;
            world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }
        #else
        void vertex() {
            float phase = dot((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, vec3(0.37, 0.23, 0.41));
            leaf_v = leaf_of(UV2.y);
            plant_v = leaf_v < 0.5 ? 1.0 - COLOR.a : 0.0;
            block_tone.y = CUSTOM0.x;
            block_tone.z = floor(CUSTOM0.z * 255.0 + 0.5) + floor(CUSTOM0.w * 255.0 + 0.5) * 256.0;
            block_tone.x = 1.0 + 0.05 * sin(TIME * 7.3 + phase) + 0.035 * sin(TIME * 12.7 + phase * 1.7) + 0.02 * sin(TIME * 21.1 + phase * 2.3);
            float second = floor(CUSTOM0.y * 255.0 + 0.5), stain = floor(second / 16.0);
            block_tone.w = stain < 7.5 ? stain / 7.0 : (7.0 - stain) / 7.0;
            block_tone.x = mix(block_tone.x, 1.0, (second - stain * 16.0) / 15.0); // Lampen am Strom brennen ruhig
            world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
            world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            rest_pos = world_pos;
        #ifdef LIQUID
            film_v = -1000.0;
        #endif
        #ifndef FIRM
            // Ebbe und Flut: Was mit dem Meer geht, trägt im Fach „Färbung“, wie stark und wie warm es dort ist (Tides.CodeOf)
            if (UV2.y < -199.5) {
                float q = -UV2.y - (UV2.y < -99999.5 ? 100000.0 : 200.0);
                float share = mod(q, 64.0) / 63.0, mean = floor(q / 64.0) / 1023.0 * 62.0 - 28.0;
                float sink = tide.x * share * smoothstep(tide.y, tide.y + 3.0, mean);
        #ifdef LIQUID
                if (UV2.y < -99999.5) film_v = world_pos.y - (sea_level + 0.88 + sink);
                else sink = min(sea_level + 0.88 + sink - world_pos.y, 0.0);
                if (UV2.y < -99999.5) sink = 0.0;
        #endif
                VERTEX.y += sink;
                world_pos.y += sink;
            }
            // Wind: Böen als Welle über das Land, dazu schnelles Zittern; Alpha der Eckfarbe = 1 − Windanteil
            float w = 1.0 - COLOR.a;
            if (w > 0.001) {
                float along = dot(world_pos.xz, wind_dir);
                float gust = 0.55 + 0.45 * sin(TIME * 0.9 - along * 0.18) * sin(TIME * 0.37 - along * 0.05);
                float sway = sin(TIME * 2.1 - along * 0.6 + world_pos.y * 0.4) * 0.7 + sin(TIME * 5.3 + dot(world_pos.xz, vec2(1.7, 1.3))) * 0.3;
                vec2 offset = wind_dir * (gust * 0.6 + sway * 0.4) * wind_strength * w * 2.0;
                VERTEX.xz += offset; // Chunks und Gegenstände sind nicht gedreht, lokal = Welt
                world_pos.xz += offset;
            }
            // Wasserwelt: Pflanzen wiegen sich (Waterlife.Sway). In stehendem Wasser langsam hin und her, höhere Stellen später als tiefere; in der
            // Strömung laufen Wellen mit ihr durch die Halme, die quer ausschlagen
            weed_v = step(UV2.y, -19.5) * step(-199.5, UV2.y);
            if (weed_v > 0.5) {
                float sway = -UV2.y - 20.0;
                float stream = floor(sway + 0.001);
                float share = clamp((sway - stream) / 0.9, 0.0, 1.0);
                // Bei Ebbe legt sich, was sonst aus dem Meer ragte (Waterlife.SwaySinks, SwayLies), und zwar so tief, dass die Kronen keinen
                // Uferschaum bekommen; was auf trockenem Grund wächst, liegt flach darauf, zur Seite gekippt
                if (stream > 61.5) {
                    float low = sea_level + 0.5 + tide.x;
                    if (stream > 62.5) low = max(low, floor(world_pos.y - share + 0.5) + 0.04 + 0.16 * share);
                    float sink = min(low - world_pos.y, 0.0) * smoothstep(0.0, 0.3, -tide.x);
                    VERTEX.y += sink;
                    world_pos.y += sink;
                    if (stream > 62.5) {
                        vec2 over = world_normal.xz;
                        over = dot(over, over) > 0.1 ? normalize(over) * (over.x + 0.37 * over.y < 0.0 ? -1.0 : 1.0) : vec2(0.8, 0.6);
                        VERTEX.xz -= over * sink * 0.7;
                        world_pos.xz -= over * sink * 0.7;
                        share *= clamp(1.0 + sink * 1.5, 0.0, 1.0); // was liegt, wiegt sich nicht
                    }
                    stream = 0.0;
                }
                vec2 push;
                if (stream < 0.5) {
                    push = vec2(0.1, 0.085) * vec2(sin(TIME * 0.8 + dot(world_pos.xz, vec2(0.55, 0.35)) - world_pos.y * 0.7),
                                                   sin(TIME * 0.63 + dot(world_pos.xz, vec2(-0.3, 0.6)) - world_pos.y * 0.55));
                } else {
                    float a = mod(stream - 1.0, 8.0) * 0.7853982, fast = step(8.5, stream);
                    vec2 along = vec2(cos(a), sin(a)), across = vec2(-along.y, along.x);
                    float wave = TIME * mix(2.1, 3.6, fast) - dot(world_pos.xz, along) * 2.3;
                    push = across * sin(wave + dot(world_pos.xz, across) * 1.4) * mix(0.075, 0.1, fast) + along * sin(wave * 0.6 + 1.0) * 0.04;
                }
                VERTEX.xz += push * share;
                world_pos.xz += push * share;
            }
            // Eisschollen wippen: das Fach „Färbung“ trägt dort ihren Takt (−1 bis −16, ChunkMesher.IceFloes.cs)
            if (UV2.y < -0.5 && UV2.y > -16.5) {
                float lift = 0.02 * sin(TIME * 1.25 + UV2.y * 2.4 + dot(world_pos.xz, vec2(1.1, 0.7))) + 0.013 * sin(TIME * 0.8 - UV2.y * 1.7 + dot(world_pos.xz, vec2(-0.6, 1.3)));
                VERTEX.y += lift;
                world_pos.y += lift;
            }
        #else
            weed_v = 0.0;
        #endif
        }
        #endif

        // Gras und Laub nach Klima: Steppe gelblich, Regenwald satt, Tundra graugrün, dazwischen gemäßigt
        vec3 climate_color(float temp, float rain) {
            vec3 c = vec3(0.43, 0.5, 0.1); // gemäßigt: gelbgrün (0.44; vorher 0,36 | 0,53 | 0,22, das Blau darin machte jede Wiese graugrün)
            c = mix(c, vec3(0.66, 0.55, 0.19), smoothstep(0.42, 0.16, rain) * smoothstep(2.0, 14.0, temp));
            c = mix(c, vec3(0.24, 0.5, 0.07), smoothstep(0.6, 0.85, rain) * smoothstep(16.0, 24.0, temp));
            c = mix(c, vec3(0.5, 0.49, 0.24), smoothstep(4.0, -8.0, temp));
            return c;
        }

        float block_hash(vec3 p) {
            vec3 q = fract(floor(p) * vec3(0.1031, 0.1030, 0.0973));
            q += dot(q, q.yxz + 33.33);
            return fract((q.x + q.y) * q.z);
        }

        // Seitenschatten wie im Flächenbau (oben 1, unten 0,55, X 0,8, Z 0,7); R / Seitenschatten = Eckenschatten
        float face_shade(vec3 n) {
            if (n.y > 0.5) return 1.0;
            if (n.y < -0.5) return 0.55;
            return abs(n.x) > abs(n.z) ? 0.8 : 0.7;
        }

        float light_curve(float l) {
            return 0.025 + 0.975 * pow(clamp(l, 0.0, 1.0), 1.35);
        }

        // Teil 14: Höhlen und Innenräume dunkler. Das Himmelslicht nimmt je Block nur um 1 von 15 ab; dieser Faktor macht
        // es abseits vom offenen Himmel steiler dunkel. Unter freiem Himmel (15) ist er 1, die Nacht draußen bleibt gleich.
        uniform float cave_falloff = 2.6;
        uniform float torch_falloff = 2.5; // 0.44: weicher (vorher 2,8). Teil 14: Fackellicht fällt schneller ab (davor 1,35 wie das Himmelslicht), ein Lichtkreis statt gleichmäßiger Helle
        // Teil 17: im Halbschatten (Licht über 0,62, etwa unter Laub) wird der Abfall flacher, damit der Wald nicht wie eine Höhle
        // wirkt; darunter bleibt er wie in Teil 14
        uniform float shade_falloff = 0.3;
        // Mit dem Kopf unter Wasser gewöhnen sich die Augen: Das Licht, das am Grund ankommt, zählt mehr als in einer Höhle
        float water_sky(float g) { return underwater > 0.5 ? pow(g, 0.24) : g; }
        float sky_light(float g) {
            float c = water_sky(clamp(g, 0.0, 1.0));
            float falloff = mix(cave_falloff, shade_falloff, smoothstep(0.62, 0.92, c));
            float sun = underwater > 0.5 ? max(daylight, 0.5) : daylight; // auch in der Dämmerung erkennt man noch den Grund, in Höhlen (c = 0) nicht
            return max(light_curve(c * sun) * pow(c, falloff), 0.015);
        }
        // Neuer Wald: Unter einem Kronendach fällt ein Teil des Sonnenlichts gedämpft und gelbgrün durch die Blätter. leaf_light ist dieser
        // Anteil je Farbe (0, wenn die Kamera nicht im Wald steht); er gilt weder unter freiem Himmel noch in Höhlen und Räumen.
        uniform vec3 leaf_light = vec3(0.0);
        // Umgebungslicht dort, wo die Sonne nicht selbst hinkommt
        vec3 shade_sky(float g) {
            vec3 through = leaf_light * smoothstep(0.55, 0.8, g) * (1.0 - smoothstep(0.93, 1.0, g));
            if (underwater > 0.5) through += vec3(0.3, 0.4, 0.38); // Wasser streut die Sonne auch dorthin, wo sie nicht selbst hinkommt
            return sky_color * sky_light(g) * mix(indoor_gain, 1.0, smoothstep(0.8, 0.97, g)) * (1.0 - sun_share + sun_share * through);
        }
        // Wasser schluckt das Himmelslicht nach wenigen Blöcken ganz, tiefe Riffe stünden als schwarze Klötze vor hellem Wasser und Fische als dunkle
        // Schatten davor. Darunter leuchtet die Trübung selbst Wände, Unterseiten, Grund und Tiere schwach an, halb entfärbt, damit Korallen bunt
        // bleiben. Zur Tiefsee und in tiefen Höhlen verliert es sich. g: Himmelslicht der Stelle
        vec3 water_glimmer(float g) {
            float surface = max(water_top, sea_level); // unter einem Überhang endet water_top schon an dessen Decke
            if (underwater < 0.5 || world_pos.y >= surface) return vec3(0.0);
            float gone = 1.0 - smoothstep(0.1, 0.6, sky_light(g));
            vec3 glimmer = mix(underwater_color, vec3(dot(underwater_color, vec3(0.3, 0.59, 0.11))), 0.5);
            return glimmer * water_fill * gone * exp((world_pos.y - surface) / 14.0);
        }
        float torch_light(float b) {
            return 0.025 + 0.975 * pow(clamp(b, 0.0, 1.0), torch_falloff);
        }
        // Grafik-Plan, Teil 26: Licht aus der Hand (Fackel, Öllampe): xyz die Augen, w die Lichtstärke /15. Es nimmt wie Blocklicht je
        // Block um 1/15 ab und folgt derselben Kurve wie eine gesetzte Fackel. Weil es vom Blickpunkt kommt, ist alles Sichtbare
        // beleuchtet und es braucht keine Schatten; zum Auge gewandte Flächen etwas heller.
        uniform vec4 hand_light = vec4(0.0);
        float hand_glow(vec3 p, vec3 n) {
            if (hand_light.w <= 0.0) return 0.0;
            vec3 d = hand_light.xyz - p;
            float dist = length(d);
            float b = hand_light.w - dist / 15.0;
            if (b <= 0.0) return 0.0;
            float facing = 0.55 + 0.45 * clamp(dot(n, d / max(dist, 0.001)), 0.0, 1.0);
            return 0.975 * pow(b, torch_falloff) * facing;
        }
        // Moderne: Stirnlampe, xyz die Blickrichtung, w die Lichtstärke /15; sie sitzt an den Augen (hand_light.xyz). Rundum hell wie eine Lampe
        // in der Hand, dazu ein weiter Strahl dorthin, wohin man schaut
        uniform vec4 head_light = vec4(0.0);
        uniform float beam_range = 26.0;
        const vec3 lamp_white = vec3(0.96, 0.98, 1.0);
        float head_glow(vec3 p, vec3 n) {
            if (head_light.w <= 0.0) return 0.0;
            vec3 d = hand_light.xyz - p;
            float dist = length(d);
            vec3 to_eye = d / max(dist, 0.001);
            float around = pow(max(head_light.w - dist / 15.0, 0.0), torch_falloff);
            float beam = smoothstep(0.85, 0.975, dot(-to_eye, head_light.xyz)) * pow(clamp(1.0 - dist / beam_range, 0.0, 1.0), 1.4);
            float facing = 0.55 + 0.45 * clamp(dot(n, to_eye), 0.0, 1.0);
            return 0.975 * max(around, beam) * facing;
        }
        """ + BoatLampCode + MountLampCode + FireLampCode + RedLampCode + """
        // Blocklicht der Stelle (b aus dem Netz oder vom Gegenstand) und Licht aus der Hand: Feuer warm und flackernd, Leuchtpilze und
        // Glühwürmchen kühl und ruhig. Zum Dunklen hin läuft das Kühle in den warmen Grundton der Finsternis aus, sonst sähe man seinen Rand.
        vec3 block_light(float b) {
            float lit = torch_light(b), held = max(hand_glow(world_pos, world_normal), mount_glow(world_pos, world_normal));
            vec3 tone = mix(flame_tone(lit) * block_tone.x, cool_color, block_tone.y * smoothstep(0.0, 0.3, b));
            vec3 carried = max(max(flame_tone(held) * block_tone.x * held, lamp_white * head_glow(world_pos, world_normal)), boat_white * boat_glow(world_pos, world_normal));
            return max(max(tone * lit, carried) + fire_glow(world_pos, world_normal), red_glow(world_pos, world_normal));
        }

        // cam: Kameraposition in der Welt; shade: Himmelslicht der Stelle (1 offen, unter 0,5 Höhle oder Raum). Teil 18: Den Dunst am
        // Ende der Sicht legt Godot selbst darüber (Umgebungsnebel), dazu den Volumennebel; deshalb wird dieser Nebel
        // in die Farbe gemischt statt über FOG gesetzt (FOG schaltet Godots Nebel für die Fläche ab)
        vec4 fog_at(vec3 view_pos, vec3 cam, float shade) {
            float dist = length(view_pos);
            if (underwater > 0.5) {
                // nach oben hin wird das Wasser heller, zum Grund hin dunkler
                float up = normalize(world_pos - cam).y;
                float glow_up = mix(0.62, 1.0, smoothstep(-0.8, 0.0, up)) * mix(1.0, 1.9, smoothstep(0.0, 0.95, up));
                return vec4(underwater_color * glow_up, 1.0 - exp(-dist / underwater_sight));
            }
            float haze = 0.0;
            // Luftperspektive: dichte nach der mittleren Höhe des Blickstrahls
            float height = max(0.5 * (cam.y + world_pos.y) - sea_level, 0.0);
            // in Höhlen und Räumen (wenig Himmelslicht) ist die Luft dunkel: dort fast kein Dunst. Von draußen gesehen liegt der Dunst
            // davor: ferne dunkle Stellen (unter Bäumen am anderen Ufer) wären sonst schwarze Löcher darin
            shade = max(shade, open_air * smoothstep(10.0, 45.0, dist));
            float outside = mix(0.1, 1.0, smoothstep(0.5, 0.9, shade));
            float aerial = aerial_strength * outside * (1.0 - exp(-max(dist - aerial_start, 0.0) * exp(-height / aerial_falloff) / aerial_distance));
            // Der Dunst von eben ist nach tausend Blöcken gesättigt. Im Fernland nimmt er bis zum Horizont weiter zu, sonst stünden Berge in 1000 und
            // in 4000 Blöcken gleich klar da
            if (far_sight > 0.0) aerial = 1.0 - (1.0 - aerial) * exp(-max(dist - 250.0, 0.0) * exp(-height / 300.0) * outside / (far_sight * 0.6));
            if (far_sight > 0.0) aerial *= mix(air_share, 1.0, smoothstep(0.35, 0.95, dist / far_sight));
            // Taldunst und Morgennebel unter mist_top, weich über 10 Blöcke
            float below = clamp((mist_top - world_pos.y) / 10.0, 0.0, 1.0);
            float mist = min(mist_amount + valley_haze, 0.85) * below * outside * (1.0 - exp(-dist / 55.0));
            // Teil 29: im Wald liegt Dunst zwischen den Stämmen (Vintage Story: Bäume verschwimmen nach wenigen Dutzend Blöcken)
            // Neuer Wald: erst ab 6 Blöcken und grün wie das Laub ringsum (vorher ab der Kamera und grau, das nahm dem Waldboden die Farbe)
            float woods = forest_haze * mix(0.4, 1.0, smoothstep(0.3, 0.8, shade)) * (1.0 - exp(-max(dist - 6.0, 0.0) / 36.0));
            vec3 misty = mist_color * mix(vec3(1.0), vec3(0.86, 1.0, 0.66), woods / max(1.0 - (1.0 - mist) * (1.0 - woods), 1e-4));
            mist = 1.0 - (1.0 - mist) * (1.0 - woods);
            // Teil 21: Gegenlicht: zur Sonne hin wird der Dunst warm und hell wie der Himmel dort (Rot am Horizont, Hof um die Sonne),
            // der Nebel ist vom Licht durchflutet
            vec3 dir = normalize(world_pos - cam);
            float sd = max(dot(dir, sun_dir), 0.0);
            float toward = max(dot(normalize(dir.xz + 1e-5), normalize(sun_dir.xz + 1e-5)), 0.0);
            float sun_up = smoothstep(-0.05, 0.02, sun_dir.y) * daylight;
            // das Rot nur, solange die Sonne kaum unter dem Horizont steht (zur blauen Stunde färbte es Land und Meer schmutzig braun)
            vec3 warm = glow_color * glow * (0.06 + pow(toward, 3.0)) * smoothstep(-0.1, 0.02, sun_dir.y) + sun_color * (pow(sd, 8.0) * 0.6 + pow(sd, 2.0) * 0.2) * sun_up; // 0.44: Gegenlicht weiter und wärmer (vorher 0,12)
            float amount = 1.0 - (1.0 - haze) * (1.0 - mist) * (1.0 - aerial);
            float sum = max(haze + mist + aerial, 1e-4);
            vec3 color = (fog_color * haze + (misty + warm) * mist + (aerial_color + warm * 0.8) * aerial) / sum;
            return vec4(color, amount);
        }

        // blades: 0 Rasen, bis 1 die Spitzen der Halme; bei Laub ohne Bedeutung
        // coarse: bis 1, wo Blöcke kleiner als ein Bildpunkt sind (nur mit Fernland); Muster je Block flimmerten dort und werden zu ihrem Mittel
        vec3 tinted_as(vec3 albedo, float tint, float blades, float coarse) {
            if (tint < 0.5) return albedo;
            // Nur grüne Pixel umfärben (Grasnarbe, Blätter), nicht die Erde darunter.
            float green = clamp((albedo.g - max(albedo.r, albedo.b)) * 5.0, 0.0, 1.0);
            float lum = dot(albedo, vec3(0.3, 0.59, 0.11));
            float temp = 10.0;
            bool leaf = false;
            if (tint > 1.5) {
                float v = tint - 1.0;
                // Teil 19: Wiesenfläche der Säule (ColumnClimate.Patch, 1 … 31, 16 neutral, 0 ohne Angabe) über der Kennung
                float level = floor(v / 131072.0);
                v -= level * 131072.0;
                float meadow = level < 0.5 || level > 31.5 ? 0.0 : clamp((level - 16.0) / 15.0, -1.0, 1.0); // Teil 29: ab 32 Laubstreu statt Wiese
                leaf = v > 65535.5;
                v = mod(v, 65536.0);
                float rain = floor(v / 256.0) / 255.0;
                temp = (mod(v, 256.0) - 1.0) / 254.0 * 62.0 - 28.0;
                vec3 cc = climate_color(temp, rain);
                // Teil 19: große Flächen etwas trockener und heller oder satter und dunkler; Laub nur halb so stark
                // Teil 20: Laub frischer und heller, gelbgrün statt dunkel oliv (wie im Vergleich mit Vintage Story)
                if (leaf) {
                    cc = mix(cc, vec3(0.55, 0.66, 0.05), 0.5) * 1.75;
                    // Teil 30: Laub trägt in dieser Stufe den Ton seines Baums (ColumnClimate): heller und gelbgrüner oder dunkler und blaugrüner
                    // (zu den Enden gespreizt, damit Nachbarkronen sich deutlich abheben)
                    float t = sign(meadow) * sqrt(abs(meadow));
                    cc = t > 0.0 ? mix(cc, vec3(1.12, 1.05, 0.14), t * 0.5) * (1.0 + 0.08 * t) : mix(cc, vec3(0.3, 0.5, 0.1), -t * 0.6);
                } else {
                    cc = meadow > 0.0 ? mix(cc, vec3(0.56, 0.56, 0.13), meadow * 0.8) : mix(cc, vec3(0.24, 0.42, 0.06), -meadow * 0.8);
                }
                albedo = mix(albedo, lum * cc * 2.2, green * climate_strength);
            }
            // Jahreszeit: in warmen Gegenden schwächer
            float season = season_strength * mix(1.0, 0.3, smoothstep(16.0, 26.0, temp));
            if (season > 0.0) albedo = mix(albedo, lum * season_color * 2.1, green * season);
            // Herbst: Laub je Block rot, orange oder gelb (nicht in den Tropen)
            if (leaf && autumn > 0.0) {
                float h = block_hash(rest_pos - world_normal * 0.01);
                vec3 fall = h < 0.33 ? vec3(0.72, 0.18, 0.07) : h < 0.7 ? vec3(0.88, 0.45, 0.1) : vec3(0.86, 0.72, 0.2);
                fall = mix(fall, vec3(0.821, 0.442, 0.12), coarse);
                float a = autumn * smoothstep(24.0, 14.0, temp) * (0.55 + 0.45 * mix(block_hash((rest_pos - world_normal * 0.01).zxy + 7.0), 0.5, coarse));
                albedo = mix(albedo, lum * fall * 2.4, green * a);
            }
            float blade = leaf ? 1.0 : smoothstep(0.0, 0.15, blades);
            float keep = leaf ? green_keep.z : mix(green_keep.x, green_keep.y, blade);
            return mix(vec3(dot(albedo, vec3(0.3, 0.59, 0.11))), albedo, mix(1.0, keep, green)) * mix(1.0, mix(turf_dim, 1.0, blade), green);
        }

        vec3 tinted(vec3 albedo, float tint) {
            return tinted_as(albedo, tint, plant_v, 0.0);
        }

        // Grafik-Plan, Teil 29: Laubstreu der Säule (Stufe 32 … 63 über der Kennung), 0 ohne
        float litter_of(float tint) {
            if (tint < 1.5) return 0.0;
            float level = floor((tint - 1.0) / 131072.0);
            return level > 31.5 ? clamp((level - 32.0) / 31.0, 0.0, 1.0) : 0.0;
        }

        // Teil 29: Laub auf der Grasnarbe: kleine Blätter im Raster der Kachel (32 je Block), braun, rostrot und gelblich, dazwischen
        // dunkle Erde und Moos; in Flecken von etwa zwei Blöcken mehr oder weniger. Nur die grünen Punkte der Kachel werden bedeckt.
        vec3 litter_on(vec3 albedo, vec3 raw, float lit, float coarse) {
            float green = clamp((raw.g - max(raw.r, raw.b)) * 5.0, 0.0, 1.0);
            vec2 px = floor(world_pos.xz * 32.0 + 1e-3);
            vec2 cell = floor(vec2(px.x + floor(px.y / 3.0) * 1.5, px.y) / 3.0); // Reihen versetzt, damit kein Gitter entsteht
            float h = block_hash(vec3(cell, 17.0));
            float h2 = block_hash(vec3(cell, 29.0));
            float area = block_hash(vec3(floor(world_pos.xz * 0.5), 5.0));
            float cover = lit * (0.62 + 0.3 * area);
            float tex = block_hash(vec3(px, 41.0));
            vec3 leafc = h2 < 0.3 ? vec3(0.36, 0.22, 0.11) : h2 < 0.55 ? vec3(0.45, 0.27, 0.1) : h2 < 0.75 ? vec3(0.42, 0.33, 0.15)
                : h2 < 0.9 ? vec3(0.27, 0.19, 0.11) : vec3(0.5, 0.41, 0.19);
            leafc = mix(vec3(dot(leafc, vec3(0.3, 0.59, 0.11))), leafc, 0.68) * 0.88; // Vintage-Ton: in der Sonne war die Streu goldgelb
            leafc *= 0.82 + 0.3 * tex;
            vec3 under = mix(albedo, vec3(0.15, 0.12, 0.08) * (0.8 + 0.4 * tex), 0.5 * lit);
            vec3 look = h < cover ? leafc : under;
            if (coarse > 0.0) look = mix(look, mix(mix(albedo, vec3(0.15, 0.12, 0.08), 0.5 * lit), vec3(0.303, 0.244, 0.18), 0.77 * lit), coarse); // Mittel über alle Blätter
            return mix(albedo, look, green);
        }

        vec3 shade(vec3 albedo, vec4 col, float tint) {
            albedo = tinted(albedo, tint);
            vec3 sky = sky_color * sky_light(col.g);
            return albedo * col.r * max(sky, block_light(col.b));
        }
        """;

    /// <summary>Farbtöne der Auflagen im Shader (<see cref="Overlays.HueRgb"/>), umgerechnet wie die Kacheln beim Lesen.</summary>
    private static string OverlayHues()
    {
        static double Linear(byte v) => v / 255.0 is var s && s <= 0.04045 ? s / 12.92 : System.Math.Pow((s + 0.055) / 1.055, 2.4);
        var hues = Enumerable.Range(0, Overlays.HueCount).Select(Overlays.HueRgb)
            .Select(c => System.FormattableString.Invariant($"vec3({Linear(c.R):0.00000}, {Linear(c.G):0.00000}, {Linear(c.B):0.00000})"));
        return $"const vec3 OVERLAY_HUES[{Overlays.HueCount}] = {{ {string.Join(", ", hues)} }};\n";
    }

    /// <summary>Kennungen von Mosaik und Parkett, dazu die Farben der Hölzer, als Konstanten für den Shader.</summary>
    private static string LaidWork()
    {
        static double Linear(double v) => v <= 0.04045 ? v / 12.92 : System.Math.Pow((v + 0.055) / 1.055, 2.4);
        double grey = Linear(HearthTiles.Neutral / 255.0);
        var woods = Parquet.WoodRgb.Select(c => System.FormattableString.Invariant($"vec3({Linear(c.R / 255.0) / grey:0.00000}, {Linear(c.G / 255.0) / grey:0.00000}, {Linear(c.B / 255.0) / grey:0.00000})"));
        return System.FormattableString.Invariant($"const float MOSAIC_FROM = {ChunkMesher.MosaicFrom}.0, PARQUET_FROM = {ChunkMesher.ParquetFrom}.0, PARQUET_TILE = {HearthTiles.Tile(0)}.0, WOODS = {HearthIds.Woods}.0;\n")
            + $"const vec3 PARQUET_WOODS[{HearthIds.Woods}] = {{ {string.Join(", ", woods)} }};\n";
    }

    /// <summary>Was Chunks und Fernland beim Festen gemeinsam haben, damit man ihre Grenze nicht sieht: gemaltes Gras, Nässe und das Licht der Sonne.</summary>
    private static readonly string Ground = OverlayHues() + System.FormattableString.Invariant($"const float GROWTH_FROM = {ChunkMesher.GrowthFrom}.0, GROWTH_STEPS = {ChunkMesher.GrowthSteps}.0, GROWTH_HIDES = {ChunkMesher.GrowthHides:0.000}, OVERLAY_FROM = {ChunkMesher.OverlayFrom}.0, OVERLAY_TILE = {BlockRegistry.TileOverlay0}.0, TUFT_GREENEST = {TextureAtlas.TuftGreenest}.0, TUFT_RIPENS = {TextureAtlas.TuftRipens:0.000};\n") + """
        uniform vec4 growth_look; // hohes Gras: mittlere Farbe der Halme und welchen Teil eines Blocks eine Fläche des Büschels füllt (GrowthLook)
        uniform float growth_ripe; // welcher Teil davon mitten im Herbst strohig ist
        const float TUFT_VIVID = 0.055; // so viel mehr Farbkraft als der Rasen (green_keep) haben die Spitzen hohen Grases
        varying float leaf_l; // Teil 20: Laub-Merker für light()
        varying float plant_l; // Teil 24: Pflanzen-Merker für light()
        varying float bounce_l; // Gegenstände am Boden: wie weit die Fläche nach unten zeigt, für light()
        const float GROUND_BOUNCE = 0.25; // Anteil des Sonnenlichts, den der Boden zurückwirft

        // Herbst: welcher Anteil der Halme hohen Grases hier strohig ist, nicht in den Tropen (wie das Laub in tinted_as)
        float ripening(float tint) {
            float temp = tint > 1.5 ? (mod(tint - 1.0, 256.0) - 1.0) / 254.0 * 62.0 - 28.0 : 10.0;
            return TUFT_RIPENS * autumn * smoothstep(24.0, 14.0, temp);
        }

        vec3 strawy(vec3 albedo, float share) {
            return mix(albedo, dot(albedo, vec3(0.3, 0.59, 0.11)) * vec3(1.42, 1.27, 0.86), share);
        }

        // Am Horizont stehen keine Halme mehr, der Boden malt sie mit (ChunkMesher.Horizon.cs): je flacher der Blick, desto mehr verdecken sie.
        // Farbe und Deckung sind die der Halme, in jeder Bildstufe dieselben (TextureAtlas.TuftLevels); ein Bildpunkt zeigt Halm oder Boden, wie bei ihnen.
        // Weich gemischt wäre es im Vorbeiflug ruhiger, hebt sich aber glatt von den echten Halmen davor ab (Probe HorizonFlight); erst wo ein Halm
        // kleiner als ein Bildpunkt ist (coarse), zählt das Mittel
        vec3 growth_on(vec3 albedo, float dense, float tint, float coarse, vec3 look_at, out float grown) {
            float rise = clamp(abs(look_at.y), 0.03, 0.999);
            float seen = 1.0 - exp(-dense * GROWTH_HIDES * growth_look.a * sqrt(1.0 - rise * rise) / rise);
            grown = mix(step(block_hash(vec3(floor(world_pos.xz * 2.0), 61.0)), seen), seen, coarse);
            return mix(albedo, strawy(tinted_as(growth_look.rgb, tint, TUFT_VIVID * 0.5, coarse), growth_ripe * ripening(tint) / TUFT_RIPENS), grown);
        }

        vec2 posed(vec2 uv, float pose) {
            if (pose > 3.5) uv.x = 1.0 - uv.x;
            float turn = mod(pose, 4.0);
            uv = turn < 0.5 ? uv : turn < 1.5 ? vec2(uv.y, 1.0 - uv.x) : turn < 2.5 ? 1.0 - uv : vec2(1.0 - uv.y, uv.x);
            return clamp(uv, 0.001, 0.999);
        }

        // Auflage auf einer Blockfläche (ChunkMesher.Overlays.cs): Bild, Farbton und Lage stecken in einer Zahl
        vec4 overlay_on(vec2 uv, float code) {
            float k = floor(code - OVERLAY_FROM + 0.5);
            float pose = mod(k, 8.0);
            k = floor(k / 8.0);
            int hue = int(mod(k, 16.0) + 0.5);
            vec4 over = tile_color(posed(uv, pose), OVERLAY_TILE + floor(k / 16.0));
            return vec4(over.rgb * OVERLAY_HUES[hue], over.a);
        }

        uniform vec2 grain_origin = vec2(0.0); // Ursprung der Zeichnung in der Welt (FarOrigin): Muster, die an der Stelle hängen, springen beim Nachrücken nicht
        float soft_noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(block_hash(vec3(i, 9.0)), block_hash(vec3(i + vec2(1.0, 0.0), 9.0)), f.x),
                       mix(block_hash(vec3(i + vec2(0.0, 1.0), 9.0)), block_hash(vec3(i + vec2(1.0, 1.0), 9.0)), f.x), f.y);
        }
        // Nasser Boden glänzt: Flach gesehen spiegelt er den Himmel, in Mulden steht das Wasser. Ergebnis: Licht dazu (rgb) und wie viel Farbe des Bodens bleibt (a)
        vec4 wet_sheen(float sky, vec3 look, float blocks) {
            float wet = wetness * smoothstep(0.85, 1.0, sky);
            if (wet <= 0.01 || world_normal.y < 0.9) return vec4(0.0, 0.0, 0.0, 1.0);
            vec2 at = floor((world_pos.xz + grain_origin) * 32.0 + 0.01) / 32.0;
            float pool = mix(smoothstep(0.6, 0.67, soft_noise(at * 0.37) * 0.7 + soft_noise(at * 1.3) * 0.3), 0.18, smoothstep(0.5, 2.0, blocks));
            float flat_view = pow(1.0 - clamp(-look.y, 0.0, 1.0), 3.0);
            return vec4(fog_color * daylight * wet * (flat_view * mix(0.1, 0.4, pool) + 0.02 * pool), 1.0 - wet * pool * mix(0.42, 0.7, flat_view));
        }

        // Teil 9: nass unter freiem Himmel: dunkler und satter, Oberseiten stärker
        vec3 wet_on(vec3 albedo, float sky) {
            float wet = wetness * smoothstep(0.85, 1.0, sky) * (world_normal.y > 0.5 ? 1.0 : 0.55);
            if (wet <= 0.0) return albedo;
            return mix(vec3(dot(albedo, vec3(0.3, 0.59, 0.11))), albedo, 1.0 + 0.3 * wet) * (1.0 - 0.3 * wet);
        }

        void light() {
            float n = dot(NORMAL, LIGHT);
            DIFFUSE_LIGHT += ATTENUATION * LIGHT_COLOR / PI * max(n, 0.0);
            // Gegenstände am Boden: der besonnte Boden hellt ihre Unterseiten auf, sonst wären sie neben besonnten Flächen fast schwarz (Futter der Kapuze, Säume)
            DIFFUSE_LIGHT += ATTENUATION * LIGHT_COLOR / PI * GROUND_BOUNCE * bounce_l;
            // Grafik-Plan, Teil 20: Laub ist dünn: die Rückseite bekommt gedämpftes Licht, und im Gegenlicht (Sonne hinter dem Laub)
            // leuchtet es gelbgrün auf. Der Schatten dämpft es nur zum Teil, weil der eigene Block das Schattenbild verdeckt.
            if (leaf_l > 0.5) {
                float back = pow(clamp(dot(-VIEW, LIGHT), 0.0, 1.0), 4.0);
                float through = max(-n, 0.0) * 0.45 + back * 0.9;
                DIFFUSE_LIGHT += LIGHT_COLOR / PI * through * mix(0.3, 1.0, ATTENUATION) * vec3(1.0, 1.06, 0.62);
            }
            // Teil 24: Halme sind dünn wie Laub: gegen die Sonne leuchten sie zur Spitze hin golden auf
            if (plant_l > 0.01) {
                float back = pow(clamp(dot(-VIEW, LIGHT), 0.0, 1.0), 4.0);
                DIFFUSE_LIGHT += LIGHT_COLOR / PI * back * 1.1 * plant_l * mix(0.3, 1.0, ATTENUATION) * vec3(1.0, 0.92, 0.55);
            }
        }
        """;

    private static readonly string OpaqueShader = "shader_type spatial;\nrender_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;\n" + Common + HullCut + CartCut
        + $"\nconst float GLOW_TILE = {Models.GlowTile(1)}.0; // glühendes Metall: fünf Kacheln von Dunkelrot bis Weißgelb\n"
        + $"const float TURF_FROM = {BlockRegistry.TileTurf0}.0;\nconst float TURF_END = {BlockRegistry.TileTurf0 + TurfEdges.TileCount}.0;\n"
        + $"const float TUFT_FROM = {BlockRegistry.TileTuft0}.0, TUFT_END = {BlockRegistry.TileTuft0 + GrassTufts.TileCount}.0;\n" + LaidWork() + Ground + """
        // Parkett (Content/Hearth/Parquet.cs): graue Zeichnung mal Farbe des Holzes
        vec3 parquet_on(vec2 uv, float code) {
            float k = floor(code - PARQUET_FROM + 0.5);
            float pose = mod(k, 8.0);
            k = floor(k / 8.0);
            return tile_color(posed(uv, pose), PARQUET_TILE + floor(k / WOODS)).rgb * PARQUET_WOODS[int(mod(k, WOODS) + 0.5)];
        }

        // Mosaik (MosaicSheets.cs): Farbe und Glanz (a) eines Steins. Von nahem ist jeder etwas anders zugehauen, heller oder dunkler, mit Fugen und gebrochenen
        // Kanten; wo ein Stein kaum größer als ein Bildpunkt ist, zählt das Mittel, sonst flimmerte es
        uniform sampler2DArray mosaics : source_color, filter_nearest_mipmap, repeat_disable;
        const vec3 GROUT = vec3(0.31, 0.275, 0.23);
        vec3 mosaic_on(vec3 under, vec2 uv, float code, out float gloss, out vec2 lean) {
            float place = floor(code - MOSAIC_FROM + 0.5), here = mod(place, 256.0);
            vec2 wide = fwidth(uv) * 16.0; // so viele Steine deckt ein Bildpunkt
            float across = max(max(wide.x, wide.y), 0.001);
            vec2 at = clamp(uv, 0.001, 0.999) * 16.0, stone = floor(at), in_stone = at - stone - 0.5;
            vec3 sheet = vec3((vec2(mod(here, 16.0), floor(here / 16.0)) * 16.0 + at) / 256.0, floor(place / 256.0));
            float far = smoothstep(0.3, 0.8, across);
            vec4 mean = textureLod(mosaics, sheet, clamp(log2(across) + 1.0, 1.0, 4.0));
            vec4 near = textureLod(mosaics, sheet, 0.0);
            vec3 seed = vec3(stone, here + 3.0);
            vec2 off = vec2(block_hash(seed), block_hash(seed.yxz + 5.0)) - 0.5;
            float turn = (block_hash(seed + 11.0) - 0.5) * 0.16;
            vec2 edge = 0.43 + off * 0.05 - abs(mat2(vec2(1.0, turn), vec2(-turn, 1.0)) * in_stone - off * 0.05);
            float gap = min(edge.x, edge.y), soft = max(across, 0.04);
            float cover = smoothstep(-soft * 0.5, soft * 0.5, gap) * step(0.1, near.a);
            gloss = clamp((near.a - 0.4) / 0.6, 0.0, 1.0);
            float rim = (1.0 - smoothstep(0.0, 0.11, gap)) * (in_stone.x + in_stone.y < 0.0 ? 0.16 : -0.2); // gebrochene Kante, oben links heller
            vec3 tone = near.rgb * (0.86 + 0.28 * block_hash(seed + 19.0)) * (1.0 + rim);
            tone = mix(tone, tone * (1.1 - 0.35 * dot(in_stone, in_stone)), gloss); // Glas ist in der Mitte heller
            vec3 grout = GROUT * (0.9 + 0.2 * block_hash(vec3(floor(uv * 64.0), 23.0)));
            lean = off * gloss * (1.0 - far);
            gloss *= cover * (1.0 - far);
            // Zwischen den Steinen steht Fugenmasse; wo gar keiner liegt, bleibt der Block zu sehen
            vec3 shown = mix(near.a > 0.1 ? grout : under, tone, cover);
            return mix(shown, mix(under, mean.rgb * 0.9 + GROUT * 0.1, mean.a), far);
        }

        // Teil 7: Gegenstände (am Boden, in der Hand) tragen ihr Licht nicht im Netz, sondern je Stück in item_light (Himmel, Fackel)
        // Die Nummern stehen fest: Glas, Boot und Angel zeichnen dasselbe Stück mit und müssen dieselben Werte an derselben Stelle finden
        instance uniform vec2 item_light : instance_index(0) = vec2(-1.0);
        // Fallender Sand und Kies: Licht (Himmel, Fackel) je Seite wie beim liegenden Block; xy und zw: +X und −X, +Z und −Z, oben und unten
        instance uniform vec4 side_light_x : instance_index(1) = vec4(-1.0);
        instance uniform vec4 side_light_z : instance_index(2) = vec4(-1.0);
        instance uniform vec4 side_light_y : instance_index(3) = vec4(-1.0);
        instance uniform float item_full : instance_index(4) = -1.0; // in einer Hand: Helligkeit wie Arm und Figur (FigureMaterial), -1 = wie die Welt
        float ripple_noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(block_hash(vec3(i, 3.0)), block_hash(vec3(i + vec2(1.0, 0.0), 3.0)), f.x),
                       mix(block_hash(vec3(i + vec2(0.0, 1.0), 3.0)), block_hash(vec3(i + vec2(1.0, 1.0), 3.0)), f.x), f.y);
        }
        // Netz aus hellen Linien, das sich ständig umbaut: Höhenlinien zweier Rauschfelder, die gegeneinander ziehen
        float caustics(vec2 p) {
            float a = abs(ripple_noise(p * 0.95 + TIME * vec2(0.21, 0.13)) - 0.5), b = abs(ripple_noise(p * 1.4 - TIME * vec2(0.17, 0.24) + 7.3) - 0.5);
            float line = smoothstep(0.16, 0.0, a) * 0.55 + smoothstep(0.16, 0.0, b) * 0.45;
            return line * line;
        }
        void fragment() {
            vec4 c = tile_color(UV, UV2.x);
        #ifndef FIRM
            if (c.a < 0.5 || UV2.y < -0.5 && in_hull(world_pos) || plant_v > 0.01 && in_cart(world_pos)) discard; // Schollen im Rumpf eines Boots, Gras im Karren
        #endif
        #ifdef BOTH_SIDES
            if (!FRONT_FACING) NORMAL = -NORMAL; // Godot dreht sie von hinten um; Halme sollen von beiden Seiten nach oben zeigen
        #endif
            vec4 col = COLOR;
            // Gegenstände drehen sich frei: ihr Seitenschatten richtet sich nach der wirklichen Lage, nicht nach der im Netz
            if (item_light.x >= 0.0) { col.r = face_shade(world_normal); col.g = item_light.x; col.b = item_light.y; }
            if (side_light_x.x >= 0.0) {
                vec3 w = world_normal;
                vec4 pair = abs(w.x) > 0.5 ? side_light_x : abs(w.z) > 0.5 ? side_light_z : side_light_y;
                col.gb = w.x + w.y + w.z > 0.0 ? pair.xy : pair.zw;
            }
            // Teil 20: Laub grenzt fast überall an Laub; die Eckverschattung machte die Kronen fleckig dunkel, sie bleibt nur zu 35 %
            if (leaf_v > 0.5) col.r = mix(face_shade(world_normal), col.r, 0.35);
            float blocks = -VERTEX.z * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y); // so viele Blöcke breit ist ein Bildpunkt
            float coarse = far_sight > 0.0 ? smoothstep(0.35, 1.0, blocks) : 0.0;
            // Hohes Gras ist gemalt wie der Rasen, aus dem es wächst, und bekommt am Fuß auch dessen Farbkraft, zur Spitze hin kaum mehr
            bool tuft = UV2.x > TUFT_FROM - 0.5 && UV2.x < TUFT_END - 0.5;
            vec3 albedo = tinted_as(c.rgb, UV2.y, tuft ? TUFT_VIVID * plant_v : plant_v, coarse);
            if (tuft && autumn > 0.0) albedo = strawy(albedo, step(1.0 - ripening(UV2.y), (c.a * 255.0 - TUFT_GREENEST) / (255.0 - TUFT_GREENEST)));
            // Erz liegt durchsichtig auf dem Gestein, in dem es steckt (ChunkMesher.Minerals.cs)
            float laid = 0.0, gloss = 0.0;
            vec2 lean = vec2(0.0);
            if (block_tone.z > PARQUET_FROM - 0.5 && block_tone.z < OVERLAY_FROM - 0.5) {
                albedo = parquet_on(UV, block_tone.z);
                laid = 1.0;
            }
            else if (block_tone.z > MOSAIC_FROM - 0.5 && block_tone.z < PARQUET_FROM - 0.5) {
                albedo = mosaic_on(albedo, UV, block_tone.z, gloss, lean);
                laid = 1.0;
            }
            else if (block_tone.z > 0.5 && block_tone.z < OVERLAY_FROM - 0.5) {
                vec4 ore = tile_color(UV, block_tone.z);
                if (block_tone.z > TURF_FROM - 0.5 && block_tone.z < TURF_END - 0.5) ore.rgb = tinted_as(ore.rgb, UV2.y, 0.0, coarse); // Saum der Wiese (TurfEdges): Farbe des Rasens daneben
                albedo = mix(albedo, ore.rgb, ore.a);
                laid = ore.a;
            }
            else if (block_tone.z > 0.5 && block_tone.z < GROWTH_FROM - 0.5) {
                vec4 over = overlay_on(UV, block_tone.z);
                albedo = mix(albedo, over.rgb, over.a);
            }
            // Teil 29: Laubstreu nur auf Oberseiten von Blöcken (nicht auf Pflanzen, Laub oder Halmen)
            float lit = litter_of(UV2.y);
            if (lit > 0.0 && leaf_v < 0.5 && plant_v < 0.001 && world_normal.y > 0.9 && abs(fract(world_pos.y + 0.5) - 0.5) < 0.02)
                albedo = mix(litter_on(albedo, c.rgb, lit, coarse), albedo, laid); // was als Waldboden gemalt ist, bleibt (Meadow.FloorCover)
            float grown = 0.0;
            if (block_tone.z > GROWTH_FROM - 0.5) albedo = growth_on(albedo, (block_tone.z - GROWTH_FROM) / GROWTH_STEPS, UV2.y, coarse, normalize(world_pos - CAMERA_POSITION_WORLD), grown);
            albedo = wet_on(albedo, col.g);
            // Umgebung: Himmel ohne den Sonnenanteil, Fackel; beides mit Seiten- und Eckenschatten wie bisher
            vec3 sky = shade_sky(col.g) * (block_tone.w < 0.0 ? mix(vec3(1.0), vec3(0.88, 1.06, 0.86), -block_tone.w) : mix(vec3(1.0), vec3(1.14, 0.93, 0.6), block_tone.w));
            EMISSION = albedo * col.r * max(sky, block_light(col.b));
            // Glas und Glasur im Mosaik: Jeder Stein liegt etwas anders und fängt Himmel und Sonne für sich
            if (gloss > 0.01) {
                vec3 look = normalize(world_pos - CAMERA_POSITION_WORLD);
                vec3 n = normalize(world_normal + (abs(world_normal.y) > 0.5 ? vec3(lean.x, 0.0, lean.y) : vec3(lean.x * world_normal.z, lean.y, lean.x * world_normal.x)) * 0.5);
                vec3 back = reflect(look, n);
                float flat_view = pow(1.0 - clamp(dot(-look, n), 0.0, 1.0), 4.0);
                EMISSION += fog_color * sky * gloss * (0.02 + 0.3 * flat_view) * smoothstep(-0.2, 0.5, back.y);
                EMISSION += sun_color * sun_share * gloss * 1.6 * pow(max(dot(back, sun_dir), 0.0), 90.0) * smoothstep(0.6, 0.95, water_sky(col.g));
                EMISSION += block_light(col.b) * gloss * 0.12 * flat_view;
            }
            // Blätter im Wasser sind dünn: Das Licht von oben geht hindurch. Schräg nach oben und gegen die Sonne gesehen leuchten sie olivgelb,
            // auf der Schattenseite bleibt so viel, dass man Adern und Ränder erkennt
            if (weed_v > 0.5 && item_light.x < 0.0) {
                vec3 look = normalize(world_pos - CAMERA_POSITION_WORLD);
                float against = 0.55 * smoothstep(-0.5, 0.8, look.y) + 0.7 * sun_share * pow(max(dot(look, sun_dir), 0.0), 3.0);
                EMISSION += albedo * vec3(1.3, 1.16, 0.62) * sky * (0.7 + against) * mix(0.75, 1.0, col.r);
            }
            // Sonne: nur der Eckenschatten, die Richtung macht light(); nur wo der Himmel zu sehen ist
            float ao = clamp(col.r / face_shade(world_normal), 0.0, 1.0);
            ALBEDO = albedo * ao * smoothstep(0.45, 0.9, water_sky(col.g));
            EMISSION += albedo * mix(col.r, ao, 0.5) * water_glimmer(col.g); // auch für Gegenstände, die am Grund liegen
            // Lichtflecken: Die Wellen oben bündeln die Sonne auf dem Grund, in der Tiefe verlieren sie sich
            if (underwater > 0.5 && world_pos.y < water_top && world_normal.y > 0.1 && sun_share > 0.01) {
                float net = caustics(world_pos.xz + world_pos.y * vec2(0.35, 0.2)) * exp((world_pos.y - water_top) / 7.0);
                EMISSION += albedo * sun_color * net * sun_share * 2.2 * smoothstep(0.35, 0.8, water_sky(col.g)) * world_normal.y;
            }
            if (wetness > 0.0 && plant_v < 0.001 && leaf_v < 0.5 && item_light.x < 0.0) {
                vec4 wet = wet_sheen(col.g, normalize(world_pos - CAMERA_POSITION_WORLD), blocks);
                EMISSION = EMISSION * wet.a + wet.rgb * col.r;
                ALBEDO *= wet.a;
            }
            leaf_l = leaf_v;
            plant_l = max(plant_v, grown * 0.5);
            bounce_l = item_light.x >= 0.0 ? max(-world_normal.y, 0.0) : 0.0;
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, col.g);
            ALBEDO *= 1.0 - fog.a;
            EMISSION = mix(EMISSION, fog.rgb, fog.a);
            // In der Hand: wie der Arm gezeichnet, sonst wären Werkzeuge neben der hellen Faust fast schwarz
            if (item_full >= 0.0) {
                ALBEDO = vec3(0.0);
                EMISSION = albedo * col.r * max(pow(item_full, 2.2), 0.05);
            }
            // Glühendes Metall leuchtet selbst, ob am Boden, in der Hand oder in der Esse, je heißer, desto heller
            float hot_step = UV2.x - GLOW_TILE;
            if (hot_step > -0.5 && hot_step < 4.5) {
                ALBEDO = vec3(0.0);
                EMISSION = c.rgb * mix(col.r, 1.0, 0.6) * (1.0 + 0.1 * hot_step);
                if (item_full < 0.0) EMISSION = mix(EMISSION, fog.rgb, fog.a);
            }
        }
        """;

    private static readonly string LiquidShader = "shader_type spatial;\n#define LIQUID\nrender_mode unshaded, cull_disabled, blend_mix, depth_draw_opaque;\n" + Common + FadeUniform + Ripples.Code + """
        // Teil 3: Himmel für die Spiegelung (wie im Himmels-Shader), Sonne für den Glanz
        uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
        uniform vec3 zenith_color = vec3(0.32, 0.55, 0.86);
        uniform vec3 horizon_color = vec3(0.68, 0.8, 0.93);
        uniform float sun_glint = 1.0;
        // Teil 12: grün bis petrol statt hellblau, nach dem Vergleich mit Vintage Story (vorher 0,08 | 0,34 | 0,44 und 0,02 | 0,09 | 0,18)
        uniform vec3 water_shallow = vec3(0.048, 0.145, 0.105); // 0.44: dunkel blaugrün statt türkis (vorher 0,07 | 0,29 | 0,29)
        uniform vec3 water_deep = vec3(0.012, 0.047, 0.036); // 0.44: dunkler (vorher 0,012 | 0,072 | 0,066). Teil 41: etwas grüner (vorher 0,012 | 0,065 | 0,075)
        uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
        uniform float reflect_steps = 16.0; // Teil 12: Schritte der Spiegelung aus dem Bild (0 = nur Himmel)
        // Teil 39: fließendes Wasser: Wellenstärke (vorher 0,5), Farbe des flachen Wassers, Anteil der Spiegelung (sonst 0,75), Blasen
        const float FLOW_WAVES = 0.25, FLOW_BODY = 0.6, FLOW_REFLECT = 0.25, FLOW_FOAM = 0.2;
        // Teil 41: Seen und Meer spiegeln weniger (sonst 0,75) und den Himmel blaugrün getönt, außer im Abendrot
        const float STILL_REFLECT = 0.38;
        const vec3 SKY_TINT = vec3(0.48, 0.76, 0.7);

        // Teil 12: Spiegelung aus dem Bild: dem gespiegelten Blick im Sichtraum folgen, bis er hinter das Tiefenbild gerät.
        // Ergebnis: Farbe und Anteil (0 = nichts getroffen, dann Himmel).
        vec4 screen_reflection(vec3 from_view, vec3 dir_view, mat4 proj, mat4 inv_proj, mat4 inv_view, float surface_y) {
            float len = 0.5;
            vec3 p = from_view + dir_view * 0.05;
            for (float i = 0.0; i < reflect_steps; i += 1.0) {
                p += dir_view * len;
                len *= 1.2;
                vec4 clip = proj * vec4(p, 1.0);
                if (clip.w <= 0.0) break;
                vec2 suv = clip.xy / clip.w * 0.5 + 0.5;
                if (suv.x < 0.0 || suv.x > 1.0 || suv.y < 0.0 || suv.y > 1.0) break;
                float d = texture(depth_tex, suv).r;
                if (d <= 1e-6) continue; // Himmel: weiter, vielleicht trifft der Blick später etwas davor
                vec4 g = inv_proj * vec4(suv * 2.0 - 1.0, d, 1.0);
                g.xyz /= g.w;
                // der Grund unter dem Wasser spiegelt sich nicht (das Tiefenbild kennt die Oberfläche nicht)
                if ((inv_view * vec4(g.xyz, 1.0)).y < surface_y + 0.05) continue;
                if (p.z < g.z && g.z - p.z < len * 2.5 + 0.3) {
                    vec2 edge = min(suv, 1.0 - suv);
                    float fade = smoothstep(0.0, 0.08, min(edge.x, edge.y)) * (1.0 - i / reflect_steps * 0.5);
                    return vec4(texture(screen_tex, suv).rgb, fade);
                }
            }
            return vec4(0.0);
        }

        float whash(vec2 p) {
            vec3 p3 = fract(vec3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return fract((p3.x + p3.y) * p3.z);
        }

        float wnoise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            vec2 u = f * f * (3.0 - 2.0 * f);
            return mix(mix(whash(i), whash(i + vec2(1.0, 0.0)), u.x), mix(whash(i + vec2(0.0, 1.0)), whash(i + vec2(1.0, 1.0)), u.x), u.y);
        }

        // wie weit es hinter der Wasseroberfläche (Abstand surface) bis zum nächsten festen Ding ist
        float water_depth(sampler2D depths, vec2 uv, mat4 inv_projection, float surface) {
            vec4 p = inv_projection * vec4(uv * 2.0 - 1.0, texture(depths, uv).r, 1.0);
            return max(length(p.xyz / p.w) - surface, 0.0);
        }

        // kleine Wellen aus drei Lagen, die gegeneinander ziehen
        float waves(vec2 p) {
            return 0.5 * wnoise(p * 1.1 + TIME * vec2(0.31, 0.17))
                 + 0.3 * wnoise(p * 2.3 - TIME * vec2(0.22, 0.38))
                 + 0.2 * wnoise(p * 4.7 + TIME * vec2(-0.45, 0.29));
        }

        // Flusswasser: das Bild zieht in zwei Takten mit, die sich ablösen; so reißt es auch in Kurven nicht auseinander
        const float RIVER_TURN = 2.6;     // Sekunden je Takt
        const float RIVER_STREAKS = 0.3;  // helle Fäden, die mitziehen
        const float RIVER_FOAM = 0.45;    // Schaum in Schnellen

        float river_turn(vec2 p) { return TIME / RIVER_TURN + wnoise(p * 0.13); }

        vec2 river_shift(vec2 p, vec2 drift, float turn) { return p - drift * RIVER_TURN * (fract(turn) - 0.5); }

        // Rauschen, das in Richtung der Strömung verwischt ist
        float river_threads(vec2 p, vec2 along) {
            float s = 0.0;
            for (float i = -3.0; i < 3.5; i += 1.0) s += wnoise((p + along * i * 0.27) * 4.6);
            return s / 7.0;
        }

        vec3 sky_reflection(vec3 r) {
            float h = max(r.y, 0.0);
            vec3 col = mix(horizon_color, zenith_color, sqrt(h));
            vec2 toward2 = normalize(vec2(r.x, r.z) + 1e-5);
            float toward = max(dot(toward2, normalize(vec2(sun_dir.x, sun_dir.z) + 1e-5)), 0.0);
            col += glow_color * glow * exp(-h * 7.0) * (0.3 + 1.1 * pow(toward, 3.0));
            return col;
        }

""" + TideFilm + """
        void fragment() {
        """ + "\n" + FadeCut + """
            if (film_v > -900.0) {
                vec4 film = tide_film(world_pos, film_v, length(VERTEX), normalize(INV_VIEW_MATRIX[3].xyz - world_pos), COLOR);
                if (film.a < 0.004) discard;
                vec4 dim = fog_at(VERTEX, CAMERA_POSITION_WORLD, 1.0);
                ALBEDO = mix(film.rgb, dim.rgb, dim.a);
                ALPHA = film.a;
            } else {
            float code = UV2.y, splash = 0.0;
            if (code > 19.0) { code -= 20.0; splash = COLOR.r; } // hier stürzt ein Fall herein (ChunkMesher.SplashCode)
            vec2 flow = vec2(0.0);
            if (code > 1.5 && code < 3.5) { float a = (code - 2.5) * 6.2831853; flow = vec2(cos(a), sin(a)); }
            bool falling = code > 3.5 && code < 9.0;
            // Flusswasser: Winkel und Tempo (Blöcke je Sekunde, geteilt durch 2) stehen an den Ecken
            vec2 river = vec2(0.0);
            float pace = 0.0, turn = 0.0, swap = 0.0;
            if (code > 9.0) {
                float a = (code - 10.5) * 6.2831853;
                pace = COLOR.r * 2.0;
                river = vec2(cos(a), sin(a)) * pace;
                turn = river_turn(world_pos.xz);
                swap = abs(1.0 - 2.0 * fract(turn));
            }
            // Teil 39: fließendes und fallendes Wasser (dünne Schichten über dem Boden) ruhiger, dunkler, ohne Uferschaum
            float running = (length(flow) > 0.5 || falling) ? 1.0 : 0.0;
            vec3 n = world_normal;
            bool top = n.y > 0.5;

            // Kachel zieht mit der Strömung, an fallenden Seiten nach unten
            vec2 uv = UV;
            if (top) uv -= flow * TIME * 0.5;
            else if (falling) uv.y -= TIME * 1.2;
            vec4 c = tile_color(uv, UV2.x);
            float tex = dot(c.rgb, vec3(1.0)) / 1.36;

            if (top) {
                vec2 p = world_pos.xz - flow * TIME * 1.4;
                float e = 0.06;
                float h0 = waves(p);
                float hx = waves(p + vec2(e, 0.0));
                float hz = waves(p + vec2(0.0, e));
                float pull = smoothstep(0.0, 0.25, pace); // zu stehendem Wasser hin läuft die Strömung aus
                if (pull > 0.0) {
                    vec2 a = river_shift(p, river, turn), b = river_shift(p, river, turn + 0.5) + vec2(17.3, 41.7);
                    h0 = mix(h0, mix(waves(a), waves(b), swap), pull);
                    hx = mix(hx, mix(waves(a + vec2(e, 0.0)), waves(b + vec2(e, 0.0)), swap), pull);
                    hz = mix(hz, mix(waves(a + vec2(0.0, e)), waves(b + vec2(0.0, e)), swap), pull);
                }
                // in der Ferne glatter, sonst flimmern die kleinen Wellen körnig
                float far_fade = clamp(1.0 - length(VERTEX) / 60.0, 0.08, 1.0);
                float k = mix(0.28, FLOW_WAVES, running) * (1.0 + 0.5 * smoothstep(0.6, 1.3, pace)) * far_fade * far_fade;
                n = normalize(vec3(-(hx - h0) / e * k, 1.0, -(hz - h0) / e * k));
            }
            vec3 ring = top && ripple_count > 0 ? ripples_at(world_pos) : vec3(0.0);
            n = normalize(n - vec3(ring.x, 0.0, ring.y));
            vec3 cam = INV_VIEW_MATRIX[3].xyz;
            vec3 v = normalize(cam - world_pos);
            if (!FRONT_FACING) n = -n;

            vec4 col = COLOR;
            if (code > 9.0 || UV2.y > 19.0) col.r = 1.0; // hier steht das Tempo oder der Schaum
            // Fallendes Wasser: schmale Fäden, die verschieden schnell stürzen, im Raster der Kacheln; dazwischen ist der Schleier dünn
            float sheet = 0.5, gap = 0.5;
            if (falling && !top) {
                bool along_z = abs(world_normal.x) > abs(world_normal.z);
                vec2 q = floor(vec2(along_z ? world_pos.z : world_pos.x, world_pos.y + TIME * 2.2) * 32.0) / 32.0;
                float calm = 1.0 - smoothstep(24.0, 70.0, length(VERTEX)); // weit weg wären die Fäden kleiner als ein Bildpunkt
                float wide = wnoise(vec2(q.x * 3.7, q.y * 0.5)), slim = wnoise(vec2(q.x * 11.0 + 7.0, q.y * 0.9 + TIME * 1.3)), fine = wnoise(vec2(q.x * 27.0 + 3.0, q.y * 1.9 + TIME * 2.4));
                sheet = mix(0.5, wide * 0.4 + slim * 0.37 + fine * 0.23, calm);
                gap = mix(0.5, wide * 0.55 + slim * 0.45, calm);
                float lean = (slim - 0.5) * 1.1 * calm;
                n = normalize(n + (along_z ? vec3(0.0, (fine - 0.5) * 0.5, lean) : vec3(lean, (fine - 0.5) * 0.5, 0.0)));
            }
            vec3 light = col.r * max(sky_color * sky_light(col.g), block_light(col.b));
            float open_sky = smoothstep(0.35, 0.9, col.g);

            // Tiefe bis zum Grund entlang des Blicks
            float thick = water_depth(depth_tex, SCREEN_UV, INV_PROJECTION_MATRIX, length(VERTEX));
            // Tiefe ohne Rücksicht auf Pflanzen im Wasser: ist es links und rechts (oder davor und dahinter) tief, steht hier nur ein
            // Halm; am Ufer liegt auf einer Seite Land. Sonst bekämen Halme Uferfarbe und Schaum.
            float bed = thick;
            if (top && thick < 3.0 && length(VERTEX) < 60.0) {
                vec2 px = vec2(PROJECTION_MATRIX[0][0], PROJECTION_MATRIX[1][1]) * 0.5 / max(length(VERTEX), 0.5);
                for (int i = 0; i < 6; i++) {
                    float a = float(i) * 1.0472, far = (i % 2 == 0) ? 0.35 : 0.8;
                    vec2 o = vec2(cos(a), sin(a)) * far * px;
                    // dicht vor den Augen reicht das über den Bildrand hinaus; dort läse man die Tiefe der anderen Bildseite, als Bogen im Wasser
                    vec2 room = (min(SCREEN_UV, 1.0 - SCREEN_UV) - 0.002) / max(abs(o), vec2(1e-5));
                    o *= clamp(min(room.x, room.y), 0.0, 1.0);
                    bed = max(bed, min(water_depth(depth_tex, SCREEN_UV + o, INV_PROJECTION_MATRIX, length(VERTEX)),
                                       water_depth(depth_tex, SCREEN_UV - o, INV_PROJECTION_MATRIX, length(VERTEX))));
                }
            }

            // Teil 12: schneller dunkel und undurchsichtig, die Kachel nur noch leise
            float deep = 1.0 - exp(-bed / 2.8);
            vec3 body = mix(water_shallow * mix(1.0, FLOW_BODY, running), water_deep, deep) * light * mix(0.93, 1.07, tex);
            float alpha = mix(0.1, 0.97, 1.0 - exp(-thick / 2.3)); // 0.44: am Ufer klar, man sieht den Grund (vorher 0,34). Wasserwelt: Pflanzen im Flachen scheinen durch (vorher 0,42 und 1,2)

            float facing = max(dot(n, v), 0.0);
            float fresnel = 0.02 + 0.98 * pow(1.0 - facing, 5.0);
            vec3 r = reflect(-v, n);
            vec3 sky_tint = FRONT_FACING && underwater < 0.5 ? mix(SKY_TINT, vec3(1.0), glow) : vec3(1.0);
            vec3 refl = mix(light * 0.6, sky_reflection(r) * sky_tint * mix(1.0, 0.25, step(0.5, underwater)), open_sky);
            // Teil 12: Ufer, Bäume und Berge aus dem Bild spiegeln (nur Oberseite von oben, nicht unter Wasser)
            // nur wo sie zu sehen ist (flacher Blick) und bis 80 Blöcke weit, sonst kostet sie zu viel Bildrate
            float reach = 1.0 - smoothstep(60.0, 80.0, length(VERTEX));
            if (top && FRONT_FACING && underwater < 0.5 && reflect_steps > 0.0 && fresnel > 0.06 && reach > 0.0) {
                vec3 rv = normalize((VIEW_MATRIX * vec4(r, 0.0)).xyz);
                vec4 hit = screen_reflection(VERTEX, rv, PROJECTION_MATRIX, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, world_pos.y);
                refl = mix(refl, hit.rgb, hit.a * reach * smoothstep(0.06, 0.12, fresnel));
            }
            vec3 result = mix(body, refl, fresnel * (FRONT_FACING ? mix(STILL_REFLECT, FLOW_REFLECT, running) : 0.4));
            alpha = max(alpha, fresnel * 0.9);

            // Sonnenglanz (heller als Weiß, leuchtet)
            float sd = max(dot(r, sun_dir), 0.0);
            float spark = pow(sd, 900.0) * 9.0 + pow(sd, 90.0) * 0.35;
            if (far_sight > 0.0 && top) {
                // In der Ferne sind die Wellen geglättet, die Sonne stünde als runde Scheibe auf dem Meer. Dort zählt, wie viele der kleinen Wellen gerade
                // so geneigt sind, dass sie die Sonne zeigen: Das gibt die lange, schmale Bahn auf sie zu
                vec3 tilt = normalize(v + sun_dir);
                float slope = dot(tilt.xz, tilt.xz) / max(tilt.y * tilt.y, 1e-4);
                spark = mix(spark, exp(-slope / 0.0025) * 1.5 + exp(-slope / 0.014) * 0.8, smoothstep(28.0, 60.0, length(VERTEX)));
            }
            float glint = spark * sun_glint * open_sky * (FRONT_FACING ? 1.0 : 0.0);
            result += sun_color * glint;
            alpha = max(alpha, min(glint, 1.0));
            if (top && FRONT_FACING) {
                vec2 q = world_pos.xz - flow * TIME * 1.4;
                float crests = 0.55 * wnoise(q * vec2(3.1, 3.4) + TIME * vec2(0.5, 0.3)) + 0.45 * wnoise(q * 6.3 - TIME * vec2(0.4, 0.7));
                vec3 sheen = boat_sheen(world_pos, crests, length(VERTEX));
                result += sheen;
                alpha = max(alpha, min(sheen.r * 1.5, 1.0));
            }

            // Schaum, wo das Wasser flach auf Land trifft
            if (top && FRONT_FACING) {
                float edge = (1.0 - smoothstep(0.0, 0.2, bed)) * 0.7; // 0.44: schmaler und leiser (vorher 0,32 breit und voll)
                float bubbles = smoothstep(0.42, 0.68, wnoise(world_pos.xz * 5.0 + TIME * vec2(0.4, -0.3)) * 0.6 + wnoise(world_pos.xz * 11.0 - TIME * 0.5) * 0.4);
                // Teil 39: auf fließendem Wasser kein Uferschaum (dort ist es überall dünn, die Flecken wirkten wie Schnee),
                // nur leise, feine Blasen in der Strömung
                float specks = smoothstep(0.68, 0.85, wnoise(world_pos.xz * 9.0 - flow * TIME * 1.4) * 0.6 + wnoise(world_pos.xz * 19.0 - flow * TIME * 1.8) * 0.4);
                float foam = mix(edge * (0.35 + 0.65 * bubbles), specks * FLOW_FOAM, running);
                result = mix(result, mix(vec3(0.92, 0.95, 0.96), vec3(0.72, 0.84, 0.84), running) * light, foam * 0.85);
                alpha = max(alpha, foam * 0.9);
                // Unter einem Fall brodelt es: dichte Blasen, die nach außen dünner werden
                if (splash > 0.01) {
                    vec2 q = floor(world_pos.xz * 32.0) / 32.0;
                    float boil = wnoise(q * 6.0 + TIME * vec2(1.1, -0.9)) * 0.5 + wnoise(q * 13.0 - TIME * vec2(1.3, 1.7)) * 0.5;
                    float froth = smoothstep(0.75 - splash * 0.6, 1.0 - splash * 0.45, boil + splash * 0.25);
                    result = mix(result, vec3(0.8, 0.88, 0.88) * light, froth * 0.85);
                    alpha = max(alpha, froth * 0.9);
                }
            }
            if (falling && !top) {
                float foot = clamp(code - 4.0, 0.0, 1.0);
                float white = smoothstep(0.5, 0.74, sheet + foot * foot * 0.3);
                result = mix(result, vec3(0.72, 0.83, 0.84) * light, white * 0.75);
                alpha = clamp(mix(0.28, 0.8, smoothstep(0.3, 0.62, gap)) + white * 0.35, 0.0, 0.96);
            }
            // Flusswasser: helle Fäden ziehen mit der Strömung, in Schnellen wird daraus Schaum
            if (top && FRONT_FACING && pace > 0.03 && length(VERTEX) < 90.0) {
                vec2 along = river / pace;
                float threads = mix(river_threads(river_shift(world_pos.xz, river, turn), along),
                                    river_threads(river_shift(world_pos.xz, river, turn + 0.5) + vec2(17.3, 41.7), along), swap);
                float near = 1.0 - smoothstep(45.0, 90.0, length(VERTEX));
                float streak = smoothstep(0.51, 0.66, threads) * RIVER_STREAKS * smoothstep(0.05, 0.4, pace) * near;
                float white = smoothstep(0.54, 0.68, threads) * RIVER_FOAM * smoothstep(0.7, 1.25, pace) * near;
                result = mix(result, result * 1.15 + vec3(0.42, 0.52, 0.52) * light * 0.35, streak);
                result = mix(result, vec3(0.86, 0.92, 0.93) * light, white);
                alpha = max(alpha, max(streak, white));
            }
            // Kämme der Ringe fangen Licht
            result = mix(result, vec3(0.75, 0.86, 0.87) * light, min(ring.z * 0.8, 0.55));
            alpha = max(alpha, min(ring.z, 0.6));
            ALBEDO = result;
            ALPHA = clamp(alpha, 0.0, 1.0);
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, 1.0);
            ALBEDO = mix(ALBEDO, fog.rgb, fog.a);
            }
        }
        """;

    private static Texture2DArray[]? _tiles;
    private static ShaderMaterial? _opaque, _firm, _both;
    private static ShaderMaterial? _liquid;
    private static readonly System.Collections.Generic.Dictionary<int, ImageTexture> TileIcons = new();

    private static Texture2DArray[] Tiles => _tiles ??= BuildTiles();

    public static ShaderMaterial Opaque => _opaque ??= Make(OpaqueShader);

    /// <summary>
    /// Wie <see cref="Opaque"/>, aber nur für Festes (<see cref="Selfcraft.Core.Meshing.MeshParts.Firm"/>): Es rückt keine Ecke und schneidet nichts aus.
    /// Nur dann zeichnet Godot Schatten und Tiefe mit seinem einfachsten Shader, und nur die Lage der Ecken muss durch die Grafikkarte.
    /// </summary>
    public static ShaderMaterial Firm => _firm ??= MakeFirm();

    private static ShaderMaterial MakeFirm() => WithGrowth(OpaqueShader.Replace("shader_type spatial;\n", "shader_type spatial;\n#define FIRM\n"));

    private static ShaderMaterial WithGrowth(string code)
    {
        var m = Make(code);
        var (look, ripe) = GrowthLook();
        m.SetShaderParameter("growth_look", look);
        m.SetShaderParameter("growth_ripe", ripe);
        return m;
    }

    /// <summary>
    /// Hohes Gras im Mittel aller Zeichnungen (<see cref="GrassTufts"/>): Farbe der Halme (linear, noch ohne Klima), welchen Teil eines Blocks eine Fläche des Büschels
    /// füllt, und wie viel davon mitten im Herbst strohig ist.
    /// </summary>
    private static (Vector4 Look, float Ripe) GrowthLook()
    {
        var sum = new Vector4();
        int ripe = 0;
        for (int k = 0; k < GrassTufts.TileCount - GrassTufts.Feet; k++)
        {
            var data = TextureAtlas.TuftLevels(BlockRegistry.TileTuft0 + k);
            for (int i = 0; i < TextureAtlas.TileSize * TextureAtlas.TileSize * 4; i += 4)
            {
                if (data[i + 3] < 128) continue;
                var c = Color.Color8(data[i], data[i + 1], data[i + 2]).SrgbToLinear();
                sum += new Vector4(c.R, c.G, c.B, 1);
                if (data[i + 3] - TextureAtlas.TuftGreenest >= (1 - TextureAtlas.TuftRipens) * (255 - TextureAtlas.TuftGreenest)) ripe++;
            }
        }
        float sheets = GrassTufts.Drawings * GrassTufts.Heights.Length;
        return (new Vector4(sum.X / sum.W, sum.Y / sum.W, sum.Z / sum.W, sum.W / (sheets * TextureAtlas.TileSize * TextureAtlas.TileSize)), ripe / sum.W);
    }

    /// <summary>Wie <see cref="Opaque"/>, für Flächen, die nur einmal da sind und von beiden Seiten zu sehen (<see cref="Selfcraft.Core.Meshing.MeshParts.Both"/>).</summary>
    public static ShaderMaterial BothSides => _both ??= Make(OpaqueShader.Replace("shader_type spatial;\nrender_mode cull_back", "shader_type spatial;\n#define BOTH_SIDES\nrender_mode cull_disabled"));

    /// <summary>Je Kachel: deckt sie überall?</summary>
    public static bool[] FirmTiles
    {
        get
        {
            _ = Tiles;
            return Covering;
        }
    }

    private static readonly bool[] Covering = new bool[BlockRegistry.TileCount];

    private static bool[]? _firmAtHorizon;

    /// <summary>Ebenso für die gröbste Stufe: Dort zählt auch Laub als dicht (<see cref="ChunkMesher.LeafTiles"/>).</summary>
    public static bool[] FirmAtHorizon => _firmAtHorizon ??= FirmTiles.Zip(ChunkMesher.LeafTiles, (firm, leaf) => firm || leaf).ToArray();

    public static ShaderMaterial Liquid => _liquid ??= Make(LiquidShader);

    private static ShaderMaterial[]? _lit;

    /// <summary>Alles, was Himmel, Dunst und Fackeln beleuchten: Blöcke, Wasser, Tiere, Glas, Boote, Schaum und Fische unter der Fläche.</summary>
    private static ShaderMaterial[] Lit => _lit ??= [Opaque, Firm, Far, FarFading, BothSides, Liquid, LiquidFading, Animals, Glass, Boat, Foam, FishVeil, TackleVeil, SmokeVeil, SmallLife, Specks, Shoal, ShoalVeil];

    private static ShaderMaterial[]? _mirrors, _swaying, _blocks, _sunlit, _rained;

    /// <summary>Spiegelt den Himmel.</summary>
    private static ShaderMaterial[] Mirrors => _mirrors ??= [Liquid, LiquidFading, Glass];

    /// <summary>Schwankt im Wind.</summary>
    private static ShaderMaterial[] Swaying => _swaying ??= [Opaque, BothSides];

    private static ShaderMaterial[] Blocks => _blocks ??= [Opaque, BothSides, Firm, Far, FarFading];

    /// <summary>Bekommt Sonne mit Schatten.</summary>
    private static ShaderMaterial[] Sunlit => _sunlit ??= [Opaque, BothSides, Firm, Far, FarFading, Animals, Boat, SmokeVeil];

    /// <summary>Wird im Regen nass.</summary>
    private static ShaderMaterial[] Rained => _rained ??= [Opaque, BothSides, Firm, Far, FarFading, Animals, Boat];

    /// <summary>Was zuletzt gesetzt wurde: Derselbe Wert noch einmal kostet dann nichts. Je Name immer dieselben Stoffe.</summary>
    private static class Last<T> where T : struct, System.IEquatable<T>
    {
        public static readonly System.Collections.Generic.Dictionary<string, T> Values = new();
    }

    private static void SetAll<[MustBeVariant] T>(string name, T value, ShaderMaterial[]? to = null) where T : struct, System.IEquatable<T>
    {
        if (Last<T>.Values.TryGetValue(name, out var old) && old.Equals(value)) return;
        Last<T>.Values[name] = value;
        var v = Variant.From(value);
        foreach (var m in to ?? Lit) m.Put(name, v);
    }

    /// <summary>Zuletzt gesetzte Tageshelligkeit (0..1), etwa für Rauch, der nachts nicht leuchten soll.</summary>
    public static float Daylight { get; private set; } = 1;

    /// <summary>Tageshelligkeit (0..1) und Farbe des Himmelslichts für alle Blöcke.</summary>
    public static void SetDaylight(float daylight, Color skyColor)
    {
        Daylight = daylight;
        SetAll("daylight", daylight);
        SetAll("sky_color", new Vector3(skyColor.R, skyColor.G, skyColor.B));
    }

    /// <summary>
    /// Teil 2: Dunst in der Ferne (Farbe des Horizonts, von <paramref name="begin"/> bis <paramref name="end"/> Blöcken) und Nebel nach
    /// Höhe unter <paramref name="mistTop"/> (Welthöhe) mit Stärke <paramref name="mist"/> 0..1.
    /// </summary>
    public static void SetFog(Color color, float begin, float end, float mistTop, float mist, Color mistColor, Color aerialColor)
    {
        SetAll("aerial_color", new Vector3(aerialColor.R, aerialColor.G, aerialColor.B));
        SetAll("sea_level", (float)Selfcraft.Core.World.WorldConstants.SeaLevel);
        SetAll("fog_color", new Vector3(color.R, color.G, color.B));
        SetAll("fog_depth", new Vector2(begin, end));
        SetAll("mist_top", mistTop);
        SetAll("mist_amount", mist);
        SetAll("mist_color", new Vector3(mistColor.R, mistColor.G, mistColor.B));
    }

    /// <summary>
    /// Trübung der Luft: wie viel sie höchstens verdeckt, nach wie vielen Blöcken zwei Drittel davon erreicht sind, ab wo sie beginnt und wie viele Blöcke höher sie
    /// um zwei Drittel dünner ist (Regen und Schnee hängen bis zu den Wolken).
    /// </summary>
    public static void SetAir(float strength, float distance, float start, float height)
    {
        SetAll("aerial_strength", strength);
        SetAll("aerial_distance", distance);
        SetAll("aerial_start", start);
        SetAll("aerial_falloff", height);
    }

    /// <param name="sight">So weit (Blöcke) reicht die Sicht mit Fernland gerade, bei Regen und Schnee weniger; 0 ohne Fernland.</param>
    /// <param name="air">So viel vom Dunst davor bleibt (1: alles).</param>
    public static void SetFarSight(float sight, float air)
    {
        SetAll("far_sight", sight);
        SetAll("air_share", air);
    }

    /// <summary>Wie frei die Kamera steht (0 unter Tage oder im Haus, 1 im Freien, auch unter Bäumen): so weit liegt Dunst vor fernen dunklen Stellen.</summary>
    public static void SetOpenAir(float amount)
    {
        SetAll("open_air", amount);
    }

    /// <summary>Grafik-Plan, Teil 29: Stärke des Dunsts zwischen den Stämmen (0 außerhalb des Walds).</summary>
    public static void SetForest(float haze, Vector3 leafLight)
    {
        SetAll("forest_haze", haze);
        SetAll("leaf_light", leafLight);
    }

    /// <summary>Teil 4: Windstärke (Ausschlag in Blöcken bei voller Böe) und Richtung in der x-z-Ebene.</summary>
    public static void SetWind(float strength, Vector2 direction)
    {
        SetAll("wind_strength", strength, Swaying);
        SetAll("wind_dir", direction.Normalized(), Swaying);
        WindVelocity = direction.Normalized() * strength * 12f;
    }

    /// <summary>Grafik-Plan, Teil 7: Wind als Geschwindigkeit in Blöcken je Sekunde (x, z) für Blätter, Staub, Rauch und Dampf.</summary>
    public static Vector2 WindVelocity { get; private set; } = new(-0.5f, -0.2f);

    /// <summary>Grafik-Plan, Teil 7: wie herbstlich das Laub gerade ist (für fallende Blätter).</summary>
    public static float Autumn { get; private set; }

    /// <summary>Teil 4: wie stark das Laub herbstlich bunt ist (0..1).</summary>
    public static void SetAutumn(float amount)
    {
        SetAll("autumn", amount, Blocks);
        Autumn = amount;
    }

    /// <summary>Teil 3: Himmel und Sonne für Spiegelung und Glanz des Wassers (Werte wie im Himmels-Shader).</summary>
    public static void SetWaterSky(Color zenith, Color horizon, Color glowColor, float glow, Vector3 sunDir, Color sunColor, float glint)
    {
        // Teil 21: Sonne und Abendrot auch für den Dunst der Blöcke
        SetAll("glow_color", new Vector3(glowColor.R, glowColor.G, glowColor.B));
        SetAll("glow", glow);
        SetAll("sun_dir", sunDir);
        SetAll("sun_color", new Vector3(sunColor.R, sunColor.G, sunColor.B));
        SetAll("zenith_color", new Vector3(zenith.R, zenith.G, zenith.B), Mirrors);
        SetAll("horizon_color", new Vector3(horizon.R, horizon.G, horizon.B), Mirrors);
        SetAll("sun_glint", glint, Mirrors);
    }

    /// <summary>
    /// Teil 3: Kopf unter Wasser: alles im Wasser trüb in <paramref name="color"/> (linear); <paramref name="sight"/> und <paramref name="top"/> wie in
    /// <see cref="WaterView"/>.
    /// </summary>
    public static void SetUnderwater(bool under, Vector3 color, float sight, float top)
    {
        (_under, _murk, _waterTop) = (under, color, top);
        SetAll("underwater", under ? 1f : 0f);
        SetAll("underwater_color", color);
        SetAll("underwater_sight", sight);
        SetAll("water_top", top);
    }

    /// <summary>
    /// Grafik-Plan, Teil 26: Licht aus der Hand an den Augen <paramref name="eye"/> mit Lichtstärke <paramref name="level"/> (0–15,
    /// 0 = keins). Nur Grafik: Wachstum, Tiere und Regeln sehen nur das Licht gesetzter Blöcke.
    /// </summary>
    /// <param name="lamp">Brennt eine Stirnlampe? Auch sie sitzt an diesen Augen.</param>
    public static void SetHandLight(Vector3 eye, int level, bool lamp = false)
    {
        var v = level > 0 || lamp ? new Vector4(eye.X, eye.Y, eye.Z, level / 15f) : Vector4.Zero; // ohne Licht immer derselbe Wert, das kostet nichts
        SetAll("hand_light", v);
    }

    /// <summary>Licht der Stirnlampe an denselben Augen (<see cref="SetHandLight"/>), der Strahl geht nach <paramref name="ahead"/>.</summary>
    public static void SetHeadLight(Vector3 ahead, int level)
    {
        var v = level > 0 ? new Vector4(ahead.X, ahead.Y, ahead.Z, level / 15f) : Vector4.Zero;
        SetAll("head_light", v);
        SetAll("beam_range", Selfcraft.Core.World.Outfit.BeamRange);
    }

    /// <summary>Anteil des Himmelslichts, der als gerichtete Sonne kommt (Grafik-Plan, Teil 1); 0 ohne Sonne.</summary>
    public static void SetIndoorGain(float gain) => SetAll("indoor_gain", gain);

    public static void SetSunShare(float share)
    {
        SetAll("sun_share", share, Sunlit);
    }

    /// <summary>Grafik-Plan, Teil 9: Nässe nach Regen 0..1 (Blöcke unter freiem Himmel dunkler und satter).</summary>
    public static void SetWetness(float wetness)
    {
        SetAll("wetness", wetness, Rained);
    }

    /// <summary>Färbung von Gras und Laub je nach Jahreszeit (Stärke 0 = Sommergrün).</summary>
    public static void SetSeasonTint(Color color, float strength)
    {
        SetAll("season_color", new Vector3(color.R, color.G, color.B), Blocks);
        SetAll("season_strength", strength, Blocks);
    }

    /// <summary>Bild einer Kachel für Symbole (Schnellleiste).</summary>
    public static Texture2D TileIcon(int tile)
    {
        if (!TileIcons.TryGetValue(tile, out var tex))
        {
            tex = ImageTexture.CreateFromImage(TileImage(tile, mipmaps: false));
            TileIcons[tile] = tex;
        }
        return tex;
    }

    private static readonly System.Collections.Generic.Dictionary<ushort, Texture2D> ItemIcons = new();

    /// <summary>
    /// Bild eines Gegenstands oder Blocks: sein Körper von schräg oben (<see cref="BodyIcons"/>) oder, wo es keinen gibt, seine gemalte Kachel.
    /// Angezeigt wird es mit <see cref="ShowIcon(TextureRect, Texture2D?)"/> oder <see cref="IconFilter"/>.
    /// </summary>
    public static Texture2D? Icon(ushort itemId)
    {
        if (ItemIcons.TryGetValue(itemId, out var known)) return known;
        bool look = HiveLooks.Is(itemId); // Rähmchen und Beuten nach ihrem Zustand
        if (!look && !Selfcraft.Core.Items.ItemRegistry.Exists(itemId)) return null;
        ushort subject = look ? itemId : BodyIcons.Subject(itemId);
        Texture2D icon;
        if (subject == 0) icon = TileIcon(Selfcraft.Core.Items.ItemRegistry.Get(itemId).Tile);
        else if (subject != itemId) icon = Icon(subject)!;
        else icon = BodyTexture(BodyIcons.Image(itemId));
        return ItemIcons[itemId] = icon;
    }

    private static readonly System.Collections.Generic.Dictionary<(ushort, byte), Texture2D> MetalIcons = new();

    /// <summary>Hat dieser Gegenstand ein eigenes Bild, wenn er glüht oder gehärtet ist? Sonst wird sein gewöhnliches nur getönt.</summary>
    public static bool HasLookIcon(ushort itemId, byte look) => look != 0 && (Selfcraft.Core.Items.Hardening.HoldsHeat(itemId) || BodyIcons.Subject(itemId) == itemId);

    /// <summary>Bild eines glühenden oder gehärteten Stücks (<see cref="Selfcraft.Core.Items.Hardening.Look"/>); 0 = wie sonst.</summary>
    public static Texture2D? Icon(ushort itemId, byte look)
    {
        if (!HasLookIcon(itemId, look)) return Icon(itemId);
        if (MetalIcons.TryGetValue((itemId, look), out var known)) return known;
        bool tool = Selfcraft.Core.Items.Hardening.HoldsHeat(itemId);
        var icon = !tool ? BodyTexture(BodyIcons.Render(itemId, look))
            : ImageTexture.CreateFromImage(Image.CreateFromData(TextureAtlas.TileSize, TextureAtlas.TileSize, false, Image.Format.Rgba8, TextureAtlas.ToolIconRgba(itemId, look)));
        return MetalIcons[(itemId, look)] = icon;
    }

    private static readonly System.Collections.Generic.Dictionary<(Selfcraft.Core.Items.WorkMode, Selfcraft.Core.Items.WorkKind), Texture2D> ModeIcons = new();

    /// <summary>Bild eines Modus im Menü am Werkstück (<see cref="ModePictures"/>).</summary>
    public static Texture2D Icon(Selfcraft.Core.Items.WorkMode mode, Selfcraft.Core.Items.WorkKind kind)
    {
        if (!ModeIcons.TryGetValue((mode, kind), out var icon)) ModeIcons[(mode, kind)] = icon = BodyTexture(ModePictures.Image(mode, kind), ModePictures.Size);
        return icon;
    }

    private static ImageTexture BodyTexture(byte[] rgba, int size = BodyIcons.Size)
    {
        var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, rgba);
        img.FixAlphaEdges(); // sonst bekäme der Rand beim Verkleinern einen dunklen Saum
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    private static readonly System.Collections.Generic.Dictionary<object, Texture2D> LookIcons = new();

    /// <summary>Bild eines bestimmten Stücks (<see cref="Selfcraft.Core.Items.HeldLook"/>): die Schusswaffe mit ihren Teilen, Schaft und Bogen in ihrem Holz, das Metall glühend oder gehärtet.</summary>
    public static Texture2D? Icon(Selfcraft.Core.Items.ItemStack s, Selfcraft.Core.Items.GunBook? guns)
    {
        if (s.IsEmpty) return null;
        if (Selfcraft.Core.Items.Hardening.Look(s) is not 0 and var metal) return Icon(s.Id, metal);
        bool body = BodyIcons.Subject(s.Id) == s.Id;
        if (!body && Models.WoodOf(s) == 0 || ItemMeshes.LookKey(s, guns) is not { } key) return Icon(s.Id);
        if (!LookIcons.TryGetValue(key, out var icon))
            LookIcons[key] = icon = body ? BodyTexture(BodyIcons.Render(Selfcraft.Core.Items.HeldLook.Of(s), guns))
                : ImageTexture.CreateFromImage(Image.CreateFromData(TextureAtlas.TileSize, TextureAtlas.TileSize, false, Image.Format.Rgba8, TextureAtlas.WoodIcon(s))); // Bögen: gemalt wie ihre Kachel
        return icon;
    }

    /// <summary>Die feineren Bilder der Blöcke werden im Fach weich verkleinert, gemalte Kacheln behalten ihre harten Bildpunkte.</summary>
    public static CanvasItem.TextureFilterEnum IconFilter(Texture2D? icon) =>
        icon is not null && icon.GetWidth() > TextureAtlas.TileSize ? CanvasItem.TextureFilterEnum.LinearWithMipmaps : CanvasItem.TextureFilterEnum.Nearest;

    /// <summary>Zeigt ein Bild aus <see cref="Icon"/> mit dem passenden Filter.</summary>
    public static void ShowIcon(this TextureRect rect, Texture2D? icon) => (rect.Texture, rect.TextureFilter) = (icon, IconFilter(icon));

    /// <inheritdoc cref="ShowIcon(TextureRect, Texture2D?)"/>
    public static void ShowIcon(this Button button, Texture2D? icon) => (button.Icon, button.TextureFilter) = (icon, IconFilter(icon));

    private static ShaderMaterial Make(string code)
    {
        var m = new ShaderMaterial { Shader = new Shader { Code = code } };
        for (int s = 0; s < Tiles.Length; s++) m.SetShaderParameter(TileStacks.Uniform(s), Tiles[s]);
        if (code.Contains("mosaic_on(")) MosaicSheets.Give(m);
        return m;
    }

    private static Texture2DArray[] BuildTiles()
    {
        var stacks = new Texture2DArray[TileStacks.Count(BlockRegistry.TileCount)];
        for (int s = 0; s < stacks.Length; s++)
        {
            var (first, layers) = TileStacks.Range(s, BlockRegistry.TileCount);
            // Gerechnet wird nebeneinander (jede Kachel für sich, das Ergebnis ist dasselbe), die Bilder von Godot entstehen hier im Hauptfaden
            var drawn = new byte[layers][];
            System.Threading.Tasks.Parallel.For(0, layers, i => drawn[i] = TextureAtlas.BuildTileRgba(first + i));
            var images = new Array<Image>();
            for (int i = 0; i < layers; i++) images.Add(TileImage(first + i, mipmaps: true, drawn[i]));
            stacks[s] = new Texture2DArray();
            var err = stacks[s].CreateFromImages(images);
            if (err != Error.Ok) GD.PushError($"Block-Texturen, Stapel {s} konnte nicht erzeugt werden: {err}");
        }
        return stacks;
    }

    private static Image TileImage(int tile, bool mipmaps, byte[]? drawn = null)
    {
        var rgba = drawn ?? TextureAtlas.BuildTileRgba(tile);
        bool covers = true;
        for (int i = 3; i < rgba.Length; i += 4) covers &= rgba[i] > 127;
        Covering[tile] = covers;
        var img = Image.CreateFromData(TextureAtlas.TileSize, TextureAtlas.TileSize, false, Image.Format.Rgba8, rgba);
        if (mipmaps && GrassTufts.IsTile(tile)) return Image.CreateFromData(TextureAtlas.TileSize, TextureAtlas.TileSize, true, Image.Format.Rgba8, TextureAtlas.TuftLevels(tile));
        if (mipmaps)
        {
            img.GenerateMipmaps();
            if (!Minerals.IsCoverTile(tile) && !Overlays.IsCoverTile(tile)) KeepCoverage(img); // Erz auf Gestein wird gemischt, nicht ausgeschnitten
        }
        return img;
    }

    /// <summary>
    /// Grafik-Plan, Teil 6: In den kleineren Stufen mittelt Godot die Deckkraft, Laub und Gras mit Lücken würden in der Ferne
    /// durchsichtig (der Shader verwirft unter 0,5). Deshalb wird die Deckkraft jeder Stufe so gestreckt, dass derselbe Anteil
    /// deckend bleibt wie im vollen Bild.
    /// </summary>
    private static void KeepCoverage(Image img)
    {
        var data = img.GetData();
        int size = TextureAtlas.TileSize;
        static double Share(byte[] d, int offset, int count, double scale)
        {
            int n = 0;
            for (int i = 0; i < count; i++) if (d[offset + i * 4 + 3] * scale >= 127.5) n++;
            return n / (double)count;
        }
        double target = Share(data, 0, size * size, 1);
        if (target <= 0 || target >= 1) return;
        for (int level = 1; level < img.GetMipmapCount() + 1; level++)
        {
            int s = System.Math.Max(1, size >> level), offset = (int)img.GetMipmapOffset(level), count = s * s;
            if (offset + count * 4 > data.Length) break;
            double lo = 0.5, hi = 8;
            for (int k = 0; k < 16; k++)
            {
                double mid = (lo + hi) / 2;
                if (Share(data, offset, count, mid) < target) lo = mid; else hi = mid;
            }
            for (int i = 0; i < count; i++)
                data[offset + i * 4 + 3] = (byte)System.Math.Min(255, System.Math.Round(data[offset + i * 4 + 3] * hi));
        }
        img.SetData(size, size, true, Image.Format.Rgba8, data);
    }
}
