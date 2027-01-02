using System;
using Godot;

namespace Selfcraft.Game.World;

/// <summary>Licht auf einem Blatt Papier: <paramref name="Shade"/> ist, was Himmel, Fackeln und Lampen geben (linear), <paramref name="Sun"/>, wie weit die Sonne hinkommt (0 bis 1).</summary>
public readonly record struct PaperLight(Vector3 Shade, float Sun)
{
    public bool IsClose(PaperLight other) => (Shade - other.Shade).LengthSquared() < 1e-6f && Mathf.Abs(Sun - other.Sun) < 0.002f;
}

/// <summary>
/// Fotos und Drucke haben eigene Bilder statt Kacheln, sollen aber genauso hell sein wie die Wand, an der sie hängen: dieselbe Rechnung wie im Shader der Blöcke.
/// Dazu die rote Lampe des nächsten Dunkelkammertischs, die es nur im Bild gibt.
/// </summary>
public static partial class BlockMaterials
{
    private static readonly Vector3 RedTone = new(0.62f, 0.075f, 0.04f);

    private const string RedLampCode = """
        uniform vec4 red_lamp = vec4(0.0); // xyz Ort, w Reichweite in Blöcken, 0 = aus
        vec3 red_glow(vec3 p, vec3 n) {
            if (red_lamp.w <= 0.0) return vec3(0.0);
            vec3 d = red_lamp.xyz - p;
            float dist = length(d), near = clamp(1.0 - dist / red_lamp.w, 0.0, 1.0);
            return vec3(0.62, 0.075, 0.04) * near * near * (0.15 + 0.85 * clamp(dot(n, d / max(dist, 0.001)), 0.0, 1.0)); // Rückseiten fast nichts: kein Schein außen an der Wand
        }

        """;

    /// <summary>Die rote Lampe an diese Stelle (Raum von Godot); Reichweite 0 macht sie aus.</summary>
    public static void SetRedLamp(Vector3 at, float range) => SetAll("red_lamp", range > 0 ? new Vector4(at.X, at.Y, at.Z, range) : Vector4.Zero);

    /// <summary>Licht an der Stelle <paramref name="at"/> (Raum von Godot) auf einer Fläche, die nach <paramref name="normal"/> schaut; Himmel und Fackel 0 bis 15.</summary>
    public static PaperLight LightOnPaper(int sky, int block, Vector3 at, Vector3 normal)
    {
        static T Now<T>(string name, T otherwise) where T : struct, IEquatable<T> => Last<T>.Values.TryGetValue(name, out var v) ? v : otherwise;
        static float Torch(float b) => 0.975f * MathF.Pow(Math.Clamp(b, 0, 1), 2.5f); // torch_falloff
        // flame_tone im Shader: am Rand des Lichtkreises rötlicher, ohne Feuer fast farblos
        static Vector3 Flame(float l) => new Vector3(0.95f, 0.76f, 0.56f).Lerp(new Vector3(1.12f, 0.63f, 0.31f), Mathf.SmoothStep(0.026f, 0.09f, l))
            .Lerp(Now("torch_color", new Vector3(1.22f, 0.79f, 0.4f)), Mathf.SmoothStep(0.08f, 0.6f, l));
        float side = normal.Y > 0.5f ? 1 : normal.Y < -0.5f ? 0.55f : Mathf.Abs(normal.X) > Mathf.Abs(normal.Z) ? 0.8f : 0.7f; // face_shade
        float c = sky / 15f, falloff = Mathf.Lerp(2.6f, 0.3f, Mathf.SmoothStep(0.62f, 0.92f, c)); // sky_light
        float open = MathF.Max(Curve(c * Daylight) * MathF.Pow(c, falloff), 0.015f);
        var shade = Now("sky_color", Vector3.One) * open * (1 - Now("sun_share", 0f)) * Mathf.Lerp(Now("indoor_gain", 1f), 1, Mathf.SmoothStep(0.8f, 0.97f, c));
        float lamp = 0.025f + Torch(block / 15f), white = 0;
        float Carried(Vector4 from)
        {
            var d = new Vector3(from.X, from.Y, from.Z) - at;
            return Torch(from.W - d.Length() / 15) * (0.55f + 0.45f * Math.Clamp(normal.Dot(d.Normalized()), 0, 1));
        }
        if (Now("hand_light", Vector4.Zero) is { W: > 0 } hand) lamp = MathF.Max(lamp, Carried(hand));
        if (Now("mount_lamp", Vector4.Zero) is { W: > 0 } mount) lamp = MathF.Max(lamp, Carried(mount));
        if (Now("head_light", Vector4.Zero) is { W: > 0 } head)
        {
            var eye = Now("hand_light", Vector4.Zero);
            var d = at - new Vector3(eye.X, eye.Y, eye.Z);
            float beam = Mathf.SmoothStep(0.85f, 0.975f, d.Normalized().Dot(new Vector3(head.X, head.Y, head.Z))) * MathF.Pow(Math.Clamp(1 - d.Length() / Now("beam_range", 26f), 0, 1), 1.4f);
            white = MathF.Max(0.975f * beam * (0.55f + 0.45f * Math.Clamp(-normal.Dot(d.Normalized()), 0, 1)), Carried(new Vector4(eye.X, eye.Y, eye.Z, head.W)));
        }
        shade = shade.Max(Flame(lamp) * lamp).Max(new Vector3(0.96f, 0.98f, 1) * white);
        if (Now("red_lamp", Vector4.Zero) is { W: > 0 } red)
        {
            var d = new Vector3(red.X, red.Y, red.Z) - at;
            float near = Math.Clamp(1 - d.Length() / red.W, 0, 1);
            shade = shade.Max(RedTone * (near * near * (0.15f + 0.85f * Math.Clamp(normal.Dot(d.Normalized()), 0, 1))));
        }
        return new PaperLight(shade * side, Mathf.SmoothStep(0.45f, 0.9f, c));
    }

    /// <summary>Wie hell Ungeschattetes (Schrift) dort wirkt: das Licht samt der Sonne, soweit sie auf die Fläche fällt.</summary>
    public static Vector3 FullLight(PaperLight light, Vector3 normal)
    {
        float share = Last<float>.Values.TryGetValue("sun_share", out float s) ? s : 0, facing = Last<Vector3>.Values.TryGetValue("sun_dir", out var sun) ? Math.Clamp(normal.Dot(sun), 0, 1) : 0;
        return light.Shade + Vector3.One * (light.Sun * share * facing);
    }
}
