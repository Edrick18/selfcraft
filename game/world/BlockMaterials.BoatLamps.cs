using Godot;

namespace Selfcraft.Game.World;

/// <summary>Licht der Scheinwerfer an Booten auf Wasser, Ufer und allem, was davor steht. Gerechnet werden höchstens zwei Lampen, die nächsten.</summary>
public static partial class BlockMaterials
{
    /// <summary>So viele Lampen kennt der Shader.</summary>
    public const int BoatLamps = 2;

    /// <summary>
    /// Je Lampe Ort (w: Stärke, 0 = aus) und Richtung (w: Reichweite in Blöcken). Der Strahl ist ein weiter Kegel mit einem Kern, der heller ist
    /// als eine Fackel. Schatten gibt es keine; damit er trotzdem nicht durch den Boden in Höhlen scheint, bleiben Rückseiten dunkel, und tief
    /// unter der Lampe läuft er aus.
    /// </summary>
    private const string BoatLampCode = """
        uniform vec4 boat_lamp0 = vec4(0.0);
        uniform vec4 boat_lamp1 = vec4(0.0);
        uniform vec4 boat_beam0 = vec4(0.0, 0.0, -1.0, 1.0);
        uniform vec4 boat_beam1 = vec4(0.0, 0.0, -1.0, 1.0);
        const vec3 boat_white = vec3(1.0, 0.92, 0.77);
        float boat_beam(vec4 lamp, vec4 beam, vec3 p, vec3 n) {
            if (lamp.w <= 0.0) return 0.0;
            vec3 d = lamp.xyz - p;
            float dist = length(d);
            if (dist > beam.w) return 0.0;
            vec3 back = d / max(dist, 0.001);
            float along = dot(-back, beam.xyz);
            float cone = 0.45 * smoothstep(0.35, 0.8, along) + 0.9 * smoothstep(0.84, 0.975, along);
            float front = dot(n, back);
            float facing = smoothstep(-0.35, -0.02, front) * (0.75 + 0.25 * clamp(front, 0.0, 1.0)); // die Böschung am Ufer liegt oft etwas höher als die Lampe
            float deep = 1.0 - smoothstep(3.0, 7.0, d.y);
            float share = dist / beam.w; // bis zur halben Reichweite fast gleich hell, dann läuft er aus
            return lamp.w * cone * facing * deep * (1.0 - share * share);
        }
        float boat_glow(vec3 p, vec3 n) {
            return max(boat_beam(boat_lamp0, boat_beam0, p, n), boat_beam(boat_lamp1, boat_beam1, p, n));
        }
        // Schimmer auf dem Wasser: Die kleinen Wellen werfen das Licht warm zurück, am hellsten auf ihren Kämmen (crests 0 bis 1). Wo sie
        // kleiner als ein Bildpunkt werden, bleibt nur der mittlere Schimmer, sonst flimmert es
        vec3 boat_sheen(vec3 p, float crests, float far) {
            float shine = boat_glow(p, vec3(0.0, 1.0, 0.0));
            if (shine <= 0.0) return vec3(0.0);
            float crest = mix(0.3, smoothstep(0.42, 0.88, crests), clamp(1.0 - far / 26.0, 0.12, 1.0));
            return vec3(1.0, 0.84, 0.6) * shine * (0.13 + 0.2 * crest);
        }

        """;

    private static readonly bool[] LampLit = new bool[BoatLamps];

    /// <summary>
    /// Lampe <paramref name="index"/> an diese Stelle (Raum von Godot) mit Strahl nach <paramref name="ahead"/>, so weit wie
    /// <paramref name="range"/>, und so stark wie <paramref name="power"/> (0 bis 1); Reichweite 0 macht sie aus.
    /// </summary>
    public static void SetBoatLamp(int index, Vector3 at, Vector3 ahead, float range, float power = 1)
    {
        bool on = range > 0;
        if (!on && !LampLit[index]) return;
        LampLit[index] = on;
        string lamp = index == 0 ? "boat_lamp0" : "boat_lamp1", beam = index == 0 ? "boat_beam0" : "boat_beam1";
        var place = new Vector4(at.X, at.Y, at.Z, on ? power : 0);
        var way = new Vector4(ahead.X, ahead.Y, ahead.Z, on ? range : 1);
        SetAll(lamp, place);
        if (on) SetAll(beam, way);
    }
}
