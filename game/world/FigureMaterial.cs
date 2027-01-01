using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Muster auf dem Stoff: Kettenringe, Fellbüschel, geflochtenes Stroh, genarbtes Leder und Naht (Stiche aus hellem Garn auf einem
/// dunklen Wulst); Haut und Gewebe nur am eigenen Arm, so nah am Auge. Die Zahl geht so an den Shader. <see cref="Glow"/> ist kein Muster: Das Stück leuchtet selbst und bleibt immer hell.
/// </summary>
public enum FigurePattern { None, Rings, Fur, Straw, Leather, Stitch, Glow, Veil, Denim, Knit, Check, Skin, Woven }

/// <summary>
/// Grafik-Plan, Teil 8: Stoff für die Klötzchen von Spielerfiguren, eigenem Arm, Karren und Knochen (Tiere und Monster: <see cref="BlockMaterials.Animals"/>). Statt einer flachen Farbe:
/// Flächen hell oder dunkel nach ihrer Richtung wie bei Blöcken (oben 1, unten 0,55, Seiten 0,8 und 0,7), eine feine Körnung im
/// Raster von 32 Punkten je Block (Fell, Stoff, Haut), unten am Klötzchen etwas dunkler und an den Kanten ein Hauch Schatten, damit die
/// Form lesbar bleibt. Kleidung und Rüstung der Spielerfigur haben dazu ein <see cref="FigurePattern"/>. Helligkeit und Rot bei Treffern setzt das Spiel je Bild.
/// </summary>
public static class FigureMaterial
{
    private const string Code = """
        shader_type spatial;
        render_mode unshaded, cull_back;
        uniform vec3 base_color = vec3(1.0); // sRGB wie die Farben im Code, im Shader umgerechnet
        uniform float brightness = 1.0;
        uniform float hurt = 0.0;
        uniform float grain = 1.0;
        uniform vec3 half_size = vec3(0.5);
        uniform int pattern = 0;
        uniform float detail = 1.0;  // so viel feiner ist das Muster (eigener Arm)
        uniform float tuck = 0.0;    // so dunkel wird es nach hinten, wo die Hand im Ärmel steckt

        varying vec3 lpos;
        varying vec3 lnormal;
        varying vec3 wnormal;

        float hash(vec3 p) { return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453); }

        void vertex() {
            lpos = VERTEX;
            lnormal = NORMAL;
            wnormal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
        }

        void fragment() {
            vec3 n2 = wnormal * wnormal;
            float shade = n2.x * 0.8 + n2.z * 0.7 + n2.y * (wnormal.y > 0.0 ? 1.0 : 0.55);
            // Körnung: Punkte im 32er-Raster, gröbere Flecken darüber
            vec3 cell = floor(lpos * 32.0 * detail + 0.001);
            float fine = hash(cell), coarse = hash(floor(lpos * 8.0 * detail + 0.001) + 17.0);
            float tex = 1.0 + grain * ((fine - 0.5) * 0.16 + (coarse - 0.5) * 0.08);
            vec3 tint = base_color; // beim Garn der Naht heller
            if (pattern > 0) { // Muster auf der Fläche, in Blöcken
                vec3 axis = abs(lnormal);
                vec2 uv = axis.x > 0.5 ? lpos.zy : (axis.y > 0.5 ? lpos.xz : lpos.xy);
                if (pattern != 5 && pattern != 7 && pattern < 11) uv *= detail; // Naht und Schleier haben ihr eigenes Maß
                if (pattern == 11) { // Haut: fleckig, zu den Kanten hin rötlich und dunkler, als wäre sie rund; feine Fältchen quer
                    vec2 ext = axis.x > 0.5 ? half_size.zy : (axis.y > 0.5 ? half_size.xz : half_size.xy);
                    vec2 q = floor(uv * 150.0 + 0.001), r = abs((q + 0.5) / 150.0) / ext;
                    bool lengthways = ext.x > ext.y;
                    float round_off = max(smoothstep(0.35, 1.05, lengthways ? r.y : r.x), 0.55 * smoothstep(0.75, 1.0, lengthways ? r.x : r.y));
                    float blotch = hash(vec3(floor(q / 5.0), 4.0)) * 0.6 + hash(vec3(floor((q + 2.0) / 9.0), 8.0)) * 0.4;
                    tint *= mix(vec3(1.02, 1.02, 1.02), vec3(0.83, 0.74, 0.69), clamp(round_off * 0.8 + (blotch - 0.5) * 0.3, 0.0, 1.0));
                    float along = lengthways ? q.x : q.y, over = lengthways ? q.y : q.x;
                    if (hash(vec3(along, floor(over / 4.0), 6.0)) < 0.07) tint *= vec3(0.94, 0.9, 0.88);
                } else if (pattern == 12) { // Gewebe: Kette und Schuss im Wechsel, quer zum Arm ein paar weiche Falten
                    vec2 q = floor(uv * 150.0 + 0.001);
                    tex *= (mod(q.x + q.y, 2.0) < 1.0 ? 1.05 : 0.93) * (0.95 + 0.1 * hash(vec3(q.x, 1.0, 2.0)) * hash(vec3(1.0, q.y, 2.0)));
                    float fold = sin(lpos.z * 95.0 + sin(lpos.x * 40.0 + lpos.y * 31.0) * 1.3 + sin(lpos.z * 37.0) * 1.6);
                    tex *= 0.96 + 0.11 * fold;
                } else if (pattern == 1) { // Kettenringe, Reihe um Reihe versetzt
                    vec2 g = uv * 30.0;
                    g.x += 0.5 * mod(floor(g.y), 2.0);
                    float d = length(fract(g) - 0.5);
                    tex *= (d > 0.18 && d < 0.52) ? 1.28 : 0.6;
                } else if (pattern == 2) { // Fellbüschel, die Spitzen hell
                    float col = floor(uv.x * 40.0);
                    float v = uv.y * 16.0 + hash(vec3(col, 3.0, 1.0));
                    tex *= 0.72 + 0.34 * hash(vec3(col, floor(v), 5.0)) + 0.24 * (1.0 - fract(v));
                } else if (pattern == 3) { // Stroh, abwechselnd quer und längs geflochten
                    vec2 g = uv * 22.0;
                    bool across = mod(floor(g.x) + floor(g.y), 2.0) < 1.0;
                    float s = fract((across ? g.y : g.x) * 3.0);
                    tex *= s < 0.3 ? 0.7 : (across ? 1.16 : 0.98);
                } else if (pattern == 4) { // gegerbtes Leder: Narbung aus Körnern mit dunklen Furchen, je Fleck etwas heller oder dunkler
                    vec2 g = uv * 30.0;
                    vec2 id = floor(g);
                    vec2 jit = vec2(hash(vec3(id, 3.0)), hash(vec3(id, 9.0))) - 0.5;
                    float d = length(fract(g) - 0.5 - jit * 0.5);
                    float bump = 1.0 - smoothstep(0.26, 0.62, d);
                    tex *= 0.84 + 0.3 * bump + 0.1 * (hash(vec3(id, 5.0)) - 0.5);
                    tex *= 1.0 + 0.1 * (hash(floor(vec3(uv * 3.0, 1.0))) - 0.5);
                } else if (pattern == 7) { // Schleier: ein Netz aus dünnen Fäden, dazwischen sieht man hindurch
                    float turn = length(lpos.xz) > 0.001 ? atan(lpos.z, lpos.x) * 0.28 : 0.0;
                    vec2 g = fract(vec2(axis.y > 0.5 ? lpos.x : turn, axis.y > 0.5 ? lpos.z : lpos.y) * 58.0);
                    if (min(g.x, g.y) > 0.3) discard;
                } else if (pattern == 8) { // Jeansköper: feine Schrägen, helle Schussfäden, längs etwas ausgewaschen
                    float s = fract((uv.x + uv.y * 2.0) * 44.0);
                    tex *= (s < 0.3 ? 1.17 : 0.95) * (0.94 + 0.12 * hash(vec3(floor(uv.x * 64.0), floor(uv.y * 9.0), 2.0)));
                } else if (pattern == 9) { // gestrickt: Reihen aus kleinen V
                    vec2 g = uv * vec2(44.0, 40.0);
                    float side = abs(fract(g.x) - 0.5);
                    float v = fract(g.y - side * 1.3);
                    tex *= (v < 0.28 ? 0.76 : 1.07) * (side > 0.42 ? 0.84 : 1.0);
                } else if (pattern == 10) { // Karo: breite dunkle Bahnen längs und quer, dazwischen ein heller Faden
                    vec2 g = fract(uv * 11.0 + 0.27);
                    float bands = step(g.x, 0.46) + step(g.y, 0.46);
                    tint *= bands > 1.5 ? 0.22 : (bands > 0.5 ? 0.55 : 1.0);
                    if ((g.x > 0.7 && g.x < 0.76) || (g.y > 0.7 && g.y < 0.76)) tint = mix(tint, vec3(0.92, 0.84, 0.66), 0.55);
                } else { // Naht: helle Stiche längs des Streifens, mittig auf dem dunklen Wulst
                    vec2 ext = axis.x > 0.5 ? half_size.zy : (axis.y > 0.5 ? half_size.xz : half_size.xy);
                    bool lengthways = ext.x > ext.y;
                    float along = lengthways ? uv.x : uv.y, across = lengthways ? uv.y : uv.x;
                    if (fract(along * 38.0) < 0.56 && abs(across) < min(ext.x, ext.y) * 0.62) tint = vec3(0.93, 0.85, 0.63);
                }
            }
            // unten dunkler, Kanten leicht abgesetzt
            vec3 rel = clamp(abs(lpos) / max(half_size, vec3(0.001)), 0.0, 1.0);
            float low = mix(0.84, 1.0, clamp(lpos.y / max(half_size.y, 0.001) * 0.5 + 0.5, 0.0, 1.0));
            float m1 = max(rel.x, max(rel.y, rel.z));
            float m2 = rel.x + rel.y + rel.z - m1 - min(rel.x, min(rel.y, rel.z)); // zweitgrößte: Nähe zur Kante auf der Fläche
            float edge = 1.0 - 0.14 * smoothstep(0.8, 1.0, m2);
            edge *= 1.0 - tuck * smoothstep(-0.2, 1.0, lpos.z / max(half_size.z, 0.001));
            float b = max(pow(brightness, 2.2), 0.05); // Helligkeit war bisher auf die sRGB-Farbe gerechnet; nachts ein Hauch Mondlicht wie die Blöcke
            vec3 c = pow(tint, vec3(2.2)) * shade * tex * low * edge * b;
            ALBEDO = mix(c, vec3(0.8, 0.01, 0.01) * max(b, 0.1), hurt);
        }
        """;

    private static Shader? _shader;

    /// <summary>Neuer Stoff für ein Klötzchen der Größe <paramref name="size"/>; <paramref name="grain"/> 0 (glatt, Augen) bis 1 (Fell).</summary>
    public static ShaderMaterial Create(Color color, Vector3 size, float grain = 1f, FigurePattern pattern = FigurePattern.None)
    {
        _shader ??= new Shader { Code = Code };
        var m = new ShaderMaterial { Shader = _shader };
        m.SetShaderParameter("base_color", new Vector3(color.R, color.G, color.B));
        m.SetShaderParameter("half_size", size / 2);
        m.SetShaderParameter("grain", grain);
        if (pattern is not (FigurePattern.None or FigurePattern.Glow)) m.SetShaderParameter("pattern", (int)pattern);
        return m;
    }

    public static void SetColor(ShaderMaterial m, Color color) => m.SetShaderParameter("base_color", new Vector3(color.R, color.G, color.B));

    public static void SetLight(ShaderMaterial m, float brightness, float hurt = 0)
    {
        m.SetShaderParameter("brightness", brightness);
        m.SetShaderParameter("hurt", hurt);
    }
}
