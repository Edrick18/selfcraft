using System;
using System.Collections.Generic;
using Godot;

namespace Selfcraft.Game.World;

/// <summary>Farbiges Licht von Feuerwerk (Paket Leisure) auf Boden, Bäumen und Tieren: höchstens sechs Stellen zugleich, ohne Schatten.</summary>
public static partial class BlockMaterials
{
    public const int FireLamps = 6;

    private const string FireLampCode = """
        uniform vec4 fire_at0 = vec4(0.0);
        uniform vec4 fire_at1 = vec4(0.0);
        uniform vec4 fire_at2 = vec4(0.0);
        uniform vec4 fire_at3 = vec4(0.0);
        uniform vec4 fire_at4 = vec4(0.0);
        uniform vec4 fire_at5 = vec4(0.0);
        uniform vec3 fire_tone0 = vec3(0.0);
        uniform vec3 fire_tone1 = vec3(0.0);
        uniform vec3 fire_tone2 = vec3(0.0);
        uniform vec3 fire_tone3 = vec3(0.0);
        uniform vec3 fire_tone4 = vec3(0.0);
        uniform vec3 fire_tone5 = vec3(0.0);
        vec3 fire_lamp(vec4 lamp, vec3 tone, vec3 p, vec3 n) { // w: so weit reicht es
            if (lamp.w <= 0.0) return vec3(0.0);
            vec3 d = lamp.xyz - p;
            float dist = length(d), near = clamp(1.0 - dist / lamp.w, 0.0, 1.0);
            return tone * near * near * (0.4 + 0.6 * clamp(dot(n, d / max(dist, 0.001)), 0.0, 1.0));
        }
        vec3 fire_glow(vec3 p, vec3 n) {
            if (fire_at0.w <= 0.0) return vec3(0.0); // sie stehen der Reihe nach
            return fire_lamp(fire_at0, fire_tone0, p, n) + fire_lamp(fire_at1, fire_tone1, p, n) + fire_lamp(fire_at2, fire_tone2, p, n) + fire_lamp(fire_at3, fire_tone3, p, n) + fire_lamp(fire_at4, fire_tone4, p, n) + fire_lamp(fire_at5, fire_tone5, p, n);
        }

        """;

    private static readonly string[] FireAt = ["fire_at0", "fire_at1", "fire_at2", "fire_at3", "fire_at4", "fire_at5"], FireTone = ["fire_tone0", "fire_tone1", "fire_tone2", "fire_tone3", "fire_tone4", "fire_tone5"];

    /// <summary>Stellen (Raum von Godot), Reichweite in Blöcken und Farbe; was fehlt, ist aus.</summary>
    public static void SetFireLamps(IReadOnlyList<(Vector3 At, float Range, Vector3 Tone)> lamps)
    {
        for (int i = 0; i < FireLamps; i++)
        {
            var (at, range, tone) = i < lamps.Count ? lamps[i] : default;
            SetAll(FireAt[i], new Vector4(at.X, at.Y, at.Z, range));
            SetAll(FireTone[i], tone);
        }
    }
}
