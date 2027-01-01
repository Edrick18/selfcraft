using Godot;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Ebbe und Flut im Bild (<see cref="Tides"/>): Die Ecken der Meeresfläche wissen, wie stark das Meer dort geht, und der Shader senkt sie nach
/// <c>tide</c>. So kostet ein Wasserstand nur zwei Zahlen je Bild, kein Netz wird neu gebaut, und nah und fern stehen gleich hoch.
/// </summary>
public static partial class BlockMaterials
{
    private static Tide _tide = Tide.None;

    private static ShaderMaterial[]? _tidal;

    /// <summary>Was mit dem Meer sinkt: seine Fläche, Treibtang und die Pflanzen darin.</summary>
    private static ShaderMaterial[] Tidal => _tidal ??= [Liquid, LiquidFading, Opaque, BothSides];

    public static void SetTide(Tide tide)
    {
        if (System.Math.Abs(tide.Drop - _tide.Drop) < 2e-4 && System.Math.Abs(tide.Frost - _tide.Frost) < 1e-2 && (tide.Drop == 0) == (_tide.Drop == 0)) return;
        _tide = tide;
        SetAll("tide", new Vector2((float)tide.Drop, (float)tide.Frost), Tidal);
    }

    /// <summary>
    /// Nasser Grund, den die Ebbe freilegt: Sand und Schlick sind dunkel, in flachen Mulden bleibt Wasser stehen und spiegelt den Himmel. <c>above</c> ist die
    /// Höhe des Grunds über dem Wasser; gerade freigelegt ist er noch blank.
    /// </summary>
    private const string TideFilm = """

        vec4 tide_film(vec3 p, float above, float far, vec3 v, vec4 lit) {
            if (above < 0.004) return vec4(0.0);
            float here = smoothstep(0.004, 0.05, above) * (1.0 - smoothstep(80.0, 130.0, far));
            vec3 light = lit.r * max(sky_color * sky_light(lit.g), block_light(lit.b));
            float hollow = wnoise(p.xz * 0.37 + 3.1) * 0.62 + wnoise(p.xz * 1.15 + 11.7) * 0.28 + wnoise(p.xz * 4.1) * 0.1;
            float drained = smoothstep(0.0, 1.4, above) * 0.07; // je länger es trocken liegt, desto kleiner die Lachen
            float pool = smoothstep(0.55 + drained, 0.585 + drained, hollow), damp = smoothstep(0.3, 0.56 + drained, hollow);
            vec3 n = normalize(vec3((wnoise(p.xz * 3.0 + TIME * 0.35) - 0.5) * 0.05, 1.0, (wnoise(p.zx * 3.0 - TIME * 0.3) - 0.5) * 0.05));
            float fresnel = 0.02 + 0.98 * pow(1.0 - max(dot(n, v), 0.0), 5.0);
            vec3 sky = sky_reflection(reflect(-v, n)) * smoothstep(0.35, 0.9, lit.g);
            vec3 mud = vec3(0.05, 0.047, 0.04) * light, water = mix(water_shallow * 0.5 * light, sky, clamp(0.16 + fresnel, 0.0, 1.0));
            float glint = pow(max(dot(reflect(-v, n), sun_dir), 0.0), 500.0) * 3.0 * sun_glint * pool * lit.g;
            vec3 col = mix(mix(mud, sky, fresnel * 0.35 * damp), water, pool) + sun_color * glint;
            return vec4(col, here * mix(mix(0.22, 0.42, damp), clamp(0.55 + fresnel, 0.0, 0.92), pool));
        }

        """;
}
