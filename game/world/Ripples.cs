using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>
/// Ringe auf dem Wasser, wo etwas die Fläche berührt: Fische, die schnappen oder springen, und der Schwimmer der Angel. Sie laufen im Wasser selbst (Teil des Shaders in
/// <see cref="BlockMaterials"/>), deshalb liegen sie nie als Scheibe darauf und folgen Licht und Spiegelung.
/// </summary>
internal static class Ripples
{
    private const int Most = 16;
    private const double Seconds = 2.6;

    /// <summary>
    /// Shader: Neigung der Wasserfläche und Helligkeit des Kamms durch alle Ringe an dieser Stelle. Je Ring stehen Ort und Alter in <c>ripples</c>,
    /// Stärke in <c>ripple_force</c>.
    /// </summary>
    public const string Code = """
        uniform int ripple_count = 0;
        uniform vec4 ripples[16];
        uniform float ripple_force[16];

        vec3 ripples_at(vec3 at) {
            vec3 sum = vec3(0.0); // Neigung in x und z, Kamm
            for (int i = 0; i < ripple_count; i++) {
                vec4 r = ripples[i];
                vec2 way = at.xz - r.xz;
                float far = length(way), front = 0.12 + r.w * 0.85;
                if (abs(at.y - r.y) > 0.5 || far > front + 0.4) continue;
                float left = 1.0 - r.w / 2.6;
                // drei Wellenberge laufen hintereinander nach außen und werden schwächer
                float wave = (front - far) * 16.0;
                float hull = smoothstep(-1.5, 0.5, wave) * exp(-max(wave, 0.0) * 0.17) * left * left * ripple_force[i] / (0.6 + far);
                sum.xy += way / max(far, 0.05) * cos(wave) * hull;
                sum.z += pow(max(sin(wave), 0.0), 3.0) * hull;
            }
            return sum;
        }

        """;

    private sealed class Ring(Vec3d at, float force)
    {
        public Vec3d At { get; } = at;
        public float Force { get; } = force;
        public double Age { get; set; }
    }

    private static readonly List<Ring> Rings = [];

    /// <summary>Für den Probelauf: so viele Ringe laufen gerade.</summary>
    public static int Count => Rings.Count;

    /// <summary>Ringe um diese Stelle der Wasserfläche; <paramref name="force"/> 1 ist ein kräftiger Platscher.</summary>
    public static void Add(Vec3d at, float force)
    {
        if (Rings.Count >= Most) Rings.RemoveAt(0);
        Rings.Add(new Ring(at, force));
    }

    /// <summary>Lässt die Ringe wandern; der Ursprung der Welt verschiebt sich mit dem Spieler, deshalb werden sie jedes Mal neu gemeldet.</summary>
    public static void Step(double delta, WorldRenderer renderer)
    {
        if (Rings.Count == 0) return;
        foreach (var r in Rings) r.Age += delta;
        Rings.RemoveAll(r => r.Age >= Seconds);
        var (at, force) = (new Vector4[Most], new float[Most]);
        for (int i = 0; i < Rings.Count; i++)
        {
            var p = renderer.ToLocal(Rings[i].At);
            at[i] = new Vector4(p.X, p.Y, p.Z, (float)Rings[i].Age);
            force[i] = Rings[i].Force;
        }
        var m = BlockMaterials.Liquid;
        m.Put("ripple_count", Rings.Count);
        m.Put("ripples", at);
        m.Put("ripple_force", force);
    }
}
