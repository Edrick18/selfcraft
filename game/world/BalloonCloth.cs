using System;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Das Tuch des Ballons: sechzehn Bahnen vom Mund zum Scheitel, zwischen den Nähten gebauscht. Solange die Hülle sich füllt, liegt sie auf dem Boden neben dem Korb,
/// wird dicker, rollt sich auf und richtet sich dann über ihrem Mund auf. Der Ursprung ist die Mitte des Korbbodens, hingelegt wird sie nach +Z.
/// </summary>
internal static class BalloonCloth
{
    public const int Gores = 16, Parts = 3, Rings = 20;
    private const int Around = Gores * Parts;

    /// <summary>Halbmesser des Munds und Länge der Hülle vom Mund zum Scheitel.</summary>
    private const float MouthWide = 0.78f, MouthAt = (float)Balloon.Mouth, Long = (float)(Balloon.Crown - Balloon.Mouth);

    /// <summary>Umriss der stehenden Hülle: Höhe über dem Mund (0 bis 1) und Halbmesser, unten der Kragen, oben rund.</summary>
    private static (float Up, float Wide) Outline(float t)
    {
        const float skirt = 0.07f;
        if (t < skirt) return (t, MouthWide * (1 - 0.06f * MathF.Sin(t / skirt * MathF.PI)));
        // ein Tropfen: vom Mund gerade hinaus, dann eine Kugel
        float u = (t - skirt) / (1 - skirt), ball = (float)Balloon.Radius / Long, top = 1 - ball;
        const float joint = 0.5f;
        float touch = 0.9f; // Winkel, in dem der Kegel die Kugel berührt
        float coneUp = top - ball * MathF.Sin(touch * 0.62f), coneWide = (float)Balloon.Radius * MathF.Cos(touch * 0.62f);
        if (u < joint)
        {
            float k = u / joint;
            return (Mathf.Lerp(skirt, coneUp, k), Mathf.Lerp(MouthWide, coneWide, k) + 0.34f * MathF.Sin(k * MathF.PI));
        }
        float a = Mathf.Lerp(-touch * 0.62f, MathF.PI / 2, (u - joint) / (1 - joint));
        return (top + ball * MathF.Sin(a), (float)Balloon.Radius * MathF.Max(0.02f, MathF.Cos(a)));
    }

    private static float Noise(float a, float b) => MathF.Sin(a * 2.1f + b * 3.7f) * 0.5f + MathF.Sin(a * 5.3f - b * 2.3f + 1.7f) * 0.3f + MathF.Sin(a * 9.1f + b * 7.9f + 4) * 0.2f;

    /// <summary>Wo der Mund der Hülle bei dieser Füllung ist und wie weit sie schon steht (0 liegt, 1 steht).</summary>
    public static (Vector3 Mouth, float Upright, float Swell) Pose(float fill)
    {
        float up = Mathf.SmoothStep(0.5f, 1, fill), swell = Mathf.SmoothStep(0.02f, 0.72f, fill);
        var lying = new Vector3(0, 0.25f + 0.75f * swell, 1.7f);
        return (lying.Lerp(new Vector3(0, MouthAt, 0), up), up, swell);
    }

    /// <summary>Ein Punkt am Saum des Munds (0 bis 1 rundherum), für die Seile.</summary>
    public static Vector3 Rim(float fill, float turn)
    {
        var (mouth, up, swell) = Pose(fill);
        return Place(mouth, up, swell, 0, turn, 0, null);
    }

    private static Vector3 Place(Vector3 mouth, float up, float swell, float t, float turn, float puff, Func<float, float, float>? ground)
    {
        var (high, wide) = Outline(t);
        float a = turn * MathF.Tau, flat = 1 - swell;
        wide *= 1 + 0.035f * puff * swell;
        // liegend: quer breit und flach, mit Falten; die Achse zeigt vom Korb weg
        float across = MathF.Sin(a) * wide * (1 + 0.28f * flat), thick = -MathF.Cos(a) * wide * (0.03f + 0.97f * swell);
        float fold = flat * 0.16f * Noise(t * 9, a * 2);
        float along = high * Long * (1 - 0.06f * flat);
        float tilt = (1 - up) * MathF.PI / 2; // 90 Grad: liegt nach +Z
        float sin = MathF.Sin(tilt), cos = MathF.Cos(tilt);
        // thick steht quer zur Achse: im Stehen nach −Z, im Liegen nach oben
        var p = mouth + new Vector3(across, along * cos + thick * sin, along * sin - thick * cos);
        // die Unterseite darf nicht in den Boden: die ganze liegende Hülle hebt sich um ihre Dicke
        p.Y += sin * (wide * (0.03f + 0.97f * swell) - 0.25f - 0.75f * swell + 0.06f) * Mathf.SmoothStep(0, 0.1f, t) + fold * 0.6f + flat * 0.1f;
        if (ground is not null && up < 1)
        {
            float floor = ground(p.X, p.Z) + 0.05f + (thick > 0 ? 0.06f + 0.05f * flat : 0);
            if (p.Y < floor) p.Y = floor + 0.02f * (Noise(t * 15, a * 3) + 1) * flat;
        }
        return p;
    }

    /// <summary>Ungefärbter Stoff und Farben der Farbtöpfe.</summary>
    public static Color Tint(byte hue, int cloth, bool trim)
    {
        if (hue == 0) return trim ? cloth == 2 ? new Color(0.72f, 0.56f, 0.3f) : new Color(0.55f, 0.36f, 0.22f) : cloth == 2 ? new Color(0.93f, 0.89f, 0.78f) : new Color(0.83f, 0.76f, 0.6f);
        var (r, g, b) = Dyes.Rgb((Dye)(hue - 1));
        return new Color(r / 255f, g / 255f, b / 255f);
    }

    /// <summary>Trägt dieses Feld (Bahn und Ring) die Zierfarbe?</summary>
    public static bool Trimmed(EnvelopePattern pattern, int gore, int ring) => pattern switch
    {
        EnvelopePattern.Gores => gore % 2 == 1,
        EnvelopePattern.Rings => ring / 3 % 2 == 1,
        EnvelopePattern.Spiral => (gore + ring) / 2 % 4 == 0,
        EnvelopePattern.Checks => (gore / 2 + ring / 2) % 2 == 1,
        EnvelopePattern.Zigzag => (ring + (gore % 4 is 1 or 2 ? 1 : 0) + (gore % 4 == 2 ? 1 : 0) + (gore % 4 == 3 ? 1 : 0)) / 2 % 3 == 0,
        EnvelopePattern.Halves => gore < Gores / 2,
        EnvelopePattern.Diamonds => ring is >= 6 and <= 14 && Math.Abs(gore % 4 - 1.5f) + Math.Abs(ring - 10) / 2f is < 2.1f and > 0.4f,
        _ => ring is 7 or 13, // einfarbig, nur zwei schmale Ringe
    };

    /// <summary>Das Netz der Hülle. Farbe im Farbkanal, in Alpha die Stelle zwischen Mund (1) und Scheitel (0), so weit leuchtet das Feuer hinein.</summary>
    public static ArrayMesh Build(float fill, int cloth, byte hue, byte trim, EnvelopePattern pattern, Func<float, float, float>? ground, Shader shader, out ShaderMaterial material)
    {
        var (mouth, up, swell) = Pose(fill);
        var at = new Vector3[(Rings + 1) * (Around + 1)];
        for (int r = 0; r <= Rings; r++)
        for (int k = 0; k <= Around; k++)
        {
            float puff = MathF.Sin(k % Parts / (float)Parts * MathF.PI) * MathF.Sin(MathF.Min(1, r / 4f) * MathF.PI / 2);
            at[r * (Around + 1) + k] = Place(mouth, up, swell, r / (float)Rings, k / (float)Around, puff, ground);
        }
        // weiche Normalen, an jeder Ecke nur eine: Sonst reißen die Bahnen auseinander, sobald das Tuch flattert
        var soft = new Vector3[at.Length];
        for (int r = 0; r < Rings; r++)
        for (int k = 0; k < Around; k++)
        {
            int i = r * (Around + 1) + k, j = i + Around + 1;
            var n = (at[j + 1] - at[i]).Cross(at[i + 1] - at[j]);
            soft[i] += n; soft[i + 1] += n; soft[j] += n; soft[j + 1] += n;
        }
        for (int r = 0; r <= Rings; r++)
        {
            int i = r * (Around + 1);
            soft[i] = soft[i + Around] = soft[i] + soft[i + Around];
            for (int k = 0; k <= Around; k++) soft[i + k] = soft[i + k].LengthSquared() < 1e-12f ? Vector3.Up : soft[i + k].Normalized();
        }
        Color main = Tint(hue, cloth, false), other = Tint(trim, cloth, true);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int r = 0; r < Rings; r++)
        for (int k = 0; k < Around; k++)
        {
            int i = r * (Around + 1) + k, j = i + Around + 1;
            int a = i, b = i + 1, c = j + 1, d = j;
            var color = Trimmed(pattern, k / Parts, r) ? other : main;
            void Put(int v, float x, int ring)
            {
                st.SetColor(color with { A = 1 - ring / (float)Rings });
                st.SetNormal(soft[v]);
                st.SetUV(new Vector2((k + x) / Parts, ring));
                st.AddVertex(at[v]);
            }
            Put(a, 0, r); Put(c, 1, r + 1); Put(b, 1, r);
            Put(a, 0, r); Put(d, 0, r + 1); Put(c, 1, r + 1);
        }
        var mesh = st.Commit();
        material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("silk", cloth == 2 ? 1f : 0f);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    /// <summary>Tuch: Gewebe und Nähte, Sonne auf der einen und durchscheinend auf der anderen Seite, von innen das Licht des Brenners.</summary>
    public const string Code = """
        shader_type spatial;
        render_mode cull_disabled, diffuse_lambert, specular_disabled, ambient_light_disabled, shadows_disabled;
        uniform float silk = 0.0;
        uniform float fire = 0.0;
        uniform float day = 1.0;
        uniform float live = 1.0;
        varying vec3 wn;
        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        void vertex() {
            float ripple = sin(TIME * 2.3 + VERTEX.y * 1.7 + VERTEX.x * 1.4) * 0.018 + sin(TIME * 3.9 + VERTEX.y * 3.1 - VERTEX.z * 1.1) * 0.009;
            VERTEX += NORMAL * ripple * live * smoothstep(0.0, 2.0, UV.y);
            wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
        }
        void fragment() {
            vec3 base = pow(COLOR.rgb, vec3(2.2));
            float x = fract(UV.x), from_seam = min(x, 1.0 - x);
            vec2 cell = floor(vec2(x * 22.0, UV.y * 9.0));
            float weave = 1.0 + (hash(cell + floor(UV.x) * 31.0) - 0.5) * mix(0.13, 0.05, silk) + (hash(floor(cell / 4.0) + 9.0) - 0.5) * 0.06;
            float seam = smoothstep(0.018, 0.045, from_seam) * 0.35 + 0.65;
            float y = fract(UV.y / 2.0) * 2.0;
            float band = smoothstep(0.03, 0.09, min(y, 2.0 - y)) * 0.2 + 0.8;
            base *= weave * seam * band;
            ALBEDO = base;
            BACKLIGHT = base * mix(0.5, 0.75, silk);
            vec3 n = FRONT_FACING ? wn : -wn;
            vec3 air = mix(vec3(0.30, 0.29, 0.26), vec3(0.50, 0.56, 0.64), n.y * 0.5 + 0.5) * (0.03 + 0.97 * pow(day, 1.35));
            float glow = fire * (0.25 + 0.75 * COLOR.a) * (FRONT_FACING ? 0.5 : 1.0);
            EMISSION = base * (air * (FRONT_FACING ? 1.0 : 0.75) + vec3(1.35, 0.62, 0.22) * glow);
        }
        """;
}
