using System;
using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Die Flammen selbst, eckig wie der Rest der Welt (Vorbild Vintage Story): viele kleine Farbflächen, die aufsteigen, dabei von Gelb über
/// Orange nach Rot wechseln und schrumpfen, dazu Glutwürfel, die höher fliegen. Alles rechnet der Shader aus Zeit und Zufallszahl je Stück;
/// das Spiel muss je Bild nichts nachführen, auch nicht bei hundert Flammen auf einmal.
/// </summary>
public partial class FireRenderer
{
    private const int SquaresLarge = 26, SquaresSmall = 11, Cubes = 6;

    private const string SquareShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
        uniform float seed = 0.0;
        uniform float pace = 1.0;
        uniform vec2 size = vec2(0.6, 0.9);   // Breite und Höhe der Flamme in Blöcken
        uniform bool cubes = false;
        uniform float roof = 1000.0;           // Höhe der Decke über dem Fuß der Flamme: Dort ist Schluss
        uniform vec2 wall = vec2(0.0);         // Richtung zur Wand, an der die Flamme liegt; 0: sie steht frei
        varying flat vec4 tone;

        float hash(float n) { return fract(sin(n * 12.9898 + 4.1414) * 43758.5453); }

        void vertex() {
            vec4 r = INSTANCE_CUSTOM;
            float life = cubes ? mix(1.0, 1.9, r.y) : mix(0.5, 0.95, r.y);
            float clock = TIME * pace / life + r.x * 13.0 + seed * 7.0;
            float age = fract(clock);
            float k = mod(floor(clock), 89.0) + r.z * 57.0 + seed * 31.0; // jedes Leben eines Stücks sieht anders aus
            float a = hash(k), b = hash(k + 3.1), c = hash(k + 7.7), d = hash(k + 11.3);
            float heat, side;
            vec3 at;
            if (cubes) {
                at = vec3((a - 0.5) * size.x * 0.6 + (c - 0.5) * 0.4 * age, size.y * (0.25 + age * mix(0.7, 1.5, d)), (b - 0.5) * size.x * 0.6 + (d - 0.5) * 0.4 * age);
                side = clamp(size.x * 0.13, 0.02, 0.075) * (1.0 - age * age);
                heat = 0.75 - age * 0.6;
            } else {
                at = vec3((a - 0.5) * size.x * 0.8, 0.0, (b - 0.5) * size.x * 0.8) * mix(1.0, 0.36, age);
                at.y = size.y * (c * 0.12 + age * mix(0.45, 1.0, d));
                side = size.x * mix(0.36, 0.24, c) * (1.0 - 0.7 * age);
                heat = 1.0 - age * 0.95 + (hash(k + 17.9) - 0.5) * 0.8;
            }
            if (wall != vec2(0.0)) {
                // Auf der ganzen Fläche verteilt statt in der Mitte gebündelt, knapp davor, damit die Wand keine Stücke abschneidet
                vec3 along = vec3(wall.y, 0.0, wall.x), off = vec3(-wall.x, 0.0, -wall.y);
                if (cubes) {
                    at = along * (a - 0.5) * size.x + off * (0.08 + 0.3 * age * b) + vec3(0.0, size.y * (0.2 + 0.4 * c + age * mix(0.4, 1.0, d)), 0.0);
                } else {
                    side = mix(0.3, 0.18, c) * (1.0 - 0.6 * age);
                    at = along * (a - 0.5) * (size.x - side * 0.8) + off * (side * 0.45 + 0.05 * b) + vec3(0.0, size.y * (0.7 * d * d + 0.42 * age) + 0.04, 0.0);
                    heat = 1.05 - 0.5 * d * d - age * 0.75 + (hash(k + 17.9) - 0.5) * 0.7; // unten am heißesten
                }
            }
            if (cubes) side *= step(at.y + side, roof); // Funken verlöschen an der Decke
            else at.y = min(at.y, max(roof - side * 0.5, 0.0));
            vec3 col = mix(vec3(0.62, 0.04, 0.005), vec3(1.0, 0.2, 0.01), smoothstep(0.05, 0.6, heat));
            col = mix(col, vec3(1.0, 0.52, 0.045), smoothstep(0.6, 1.05, heat));
            tone = vec4(col * 1.15, cubes ? 1.0 : 0.9 * (1.0 - age * age * age) * smoothstep(0.0, 0.05, age));
            vec4 centre = MODEL_MATRIX * vec4(at, 1.0);
            if (cubes) {
                tone.rgb *= NORMAL.y > 0.5 ? 1.0 : abs(NORMAL.x) > 0.5 ? 0.82 : 0.68; // Seiten dunkler, sonst sieht man den Würfel nicht
                MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(1.0, 0.0, 0.0, 0.0), vec4(0.0, 1.0, 0.0, 0.0), vec4(0.0, 0.0, 1.0, 0.0), centre);
            } else {
                MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], centre);
            }
            VERTEX *= side;
        }

        void fragment() {
            ALBEDO = tone.rgb;
            ALPHA = tone.a;
        }
        """;

    private static Shader? _squareShader;
    private static MultiMesh? _squaresLarge, _squaresSmall, _cubes;

    /// <summary>Eine Flamme mit dem Fuß in <paramref name="foot"/>, Breite und Höhe in Blöcken; große werfen dazu Glutwürfel. <paramref name="roof"/>: Decke über dem Feuerblock (0: keine).</summary>
    private static void AddFlame(Node3D root, Vector3 foot, float width, float height, float seed, float pace = 1, Vector2 wall = default, float roof = 0)
    {
        bool large = width > 0.3f;
        root.AddChild(Pieces(large ? _squaresLarge ??= Lot(SquaresLarge, new QuadMesh()) : _squaresSmall ??= Lot(SquaresSmall, new QuadMesh()), false));
        if (large) root.AddChild(Pieces(_cubes ??= Lot(Cubes, new BoxMesh()), true));

        MultiMeshInstance3D Pieces(MultiMesh lot, bool cubes)
        {
            _squareShader ??= new Shader { Code = SquareShader };
            var mat = new ShaderMaterial { Shader = _squareShader };
            mat.SetShaderParameter("seed", seed);
            mat.SetShaderParameter("pace", pace);
            mat.SetShaderParameter("size", new Vector2(width, height));
            mat.SetShaderParameter("cubes", cubes);
            mat.SetShaderParameter("wall", wall);
            if (roof > 0) mat.SetShaderParameter("roof", roof - foot.Y);
            return new MultiMeshInstance3D
            {
                Multimesh = lot,
                MaterialOverride = mat,
                Position = foot,
                CustomAabb = new Aabb(new Vector3(-width, 0, -width), new Vector3(width * 2, height * 2, width * 2)), // die Stücke bewegt erst der Shader
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
        }
    }

    /// <summary>So viele Stücke, jedes mit eigenen Zufallszahlen; alle Feuer teilen sich denselben Satz.</summary>
    private static MultiMesh Lot(int count, Mesh mesh)
    {
        var lot = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = count };
        var random = new Random(count);
        for (int i = 0; i < count; i++)
        {
            lot.SetInstanceTransform(i, Transform3D.Identity);
            lot.SetInstanceCustomData(i, new Color((i + random.NextSingle()) / count, random.NextSingle(), random.NextSingle(), random.NextSingle()));
        }
        return lot;
    }
}
