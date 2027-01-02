using Godot;

namespace Selfcraft.Game.Player;

/// <summary>Rahmen um einen Block: zwölf Linien, einen Bildpunkt fein oder als Bänder, die überall im Bild gleich dick sind.</summary>
public static class TargetFrame
{
    private const float Edge = 0.002f; // so weit steht er ab, damit er nicht im Block steckt

    private const string Bands = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled;
        uniform vec4 color : source_color = vec4(0.0, 0.0, 0.0, 0.7);
        uniform float width = 2.0;     // Bildpunkte
        const float LENGTH = 1.004;

        void vertex() {
            // NORMAL zeigt zum anderen Ende der Kante, UV.x sagt, auf welcher Seite der Punkt liegt
            vec3 a = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz, b = (MODELVIEW_MATRIX * vec4(VERTEX + NORMAL * LENGTH, 1.0)).xyz;
            const float near = -0.06;
            if (a.z > near && b.z < near) a = mix(a, b, (a.z - near) / (a.z - b.z)); // ein Ende hinter dem Auge
            if (b.z > near && a.z < near) b = mix(b, a, (b.z - near) / (b.z - a.z));
            vec4 ca = PROJECTION_MATRIX * vec4(a, 1.0), cb = PROJECTION_MATRIX * vec4(b, 1.0);
            vec2 along = (cb.xy / cb.w - ca.xy / ca.w) * VIEWPORT_SIZE;
            along = length(along) > 1e-4 ? normalize(along) : vec2(1.0, 0.0);
            ca.xy += (vec2(-along.y, along.x) * UV.x - along * 0.5) * width / VIEWPORT_SIZE * ca.w; // ein halber Punkt über das Ende, dann schließen sich die Ecken
            POSITION = ca;
        }

        void fragment() {
            ALBEDO = color.rgb;
            ALPHA = color.a;
        }
        """;

    private static readonly int[][] Lines =
    [
        [0, 0, 0, 1, 0, 0], [0, 1, 0, 1, 1, 0], [0, 0, 1, 1, 0, 1], [0, 1, 1, 1, 1, 1],
        [0, 0, 0, 0, 1, 0], [1, 0, 0, 1, 1, 0], [0, 0, 1, 0, 1, 1], [1, 0, 1, 1, 1, 1],
        [0, 0, 0, 0, 0, 1], [1, 0, 0, 1, 0, 1], [0, 1, 0, 0, 1, 1], [1, 1, 0, 1, 1, 1],
    ];

    private static Shader? _bands;

    /// <summary>Um einen ganzen Block; <paramref name="width"/> in Bildpunkten.</summary>
    public static Mesh Build(Color color, int width = 1)
    {
        var mesh = new ImmediateMesh();
        if (width <= 1)
        {
            mesh.SurfaceBegin(Mesh.PrimitiveType.Lines, new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = color, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            });
            foreach (var line in Lines)
            {
                mesh.SurfaceAddVertex(Corner(line, 0));
                mesh.SurfaceAddVertex(Corner(line, 3));
            }
            mesh.SurfaceEnd();
            return mesh;
        }
        var material = new ShaderMaterial { Shader = _bands ??= new Shader { Code = Bands } };
        material.SetShaderParameter("color", color);
        material.SetShaderParameter("width", (float)width);
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles, material);
        foreach (var line in Lines)
        {
            Vector3 a = Corner(line, 0), b = Corner(line, 3), to = (b - a).Normalized();
            // am anderen Ende zeigt die Linie zurück, ihre Seiten sind dort vertauscht
            Point(a, to, -1); Point(a, to, 1); Point(b, -to, -1);
            Point(a, to, -1); Point(b, -to, -1); Point(b, -to, 1);
        }
        mesh.SurfaceEnd();
        return mesh;

        void Point(Vector3 at, Vector3 to, float side)
        {
            mesh.SurfaceSetNormal(to);
            mesh.SurfaceSetUV(new Vector2(side * 0.5f, 0));
            mesh.SurfaceAddVertex(at);
        }
    }

    /// <summary>
    /// Zarter Umriss für ein Stück im Regal: derselbe Rahmen um seine Mitte (Fuß bei 0, eine Einheit breit), oder der kleine Pfeil (<paramref name="arrow"/>), der zeigt, wo vorn ist.
    /// </summary>
    public static Mesh BuildGhost(Color color, int width, bool arrow)
    {
        var material = new ShaderMaterial { Shader = _bands ??= new Shader { Code = Bands } };
        material.SetShaderParameter("color", color);
        material.SetShaderParameter("width", (float)width);
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles, material);
        if (arrow)
        {
            Vector3 tip = new(0, 0.05f, 0.55f), left = new(-0.5f, 0.05f, 0), right = new(0.5f, 0.05f, 0);
            Band(left, tip);
            Band(right, tip);
        }
        else foreach (var line in Lines) Band(Corner(line, 0) - Middle, Corner(line, 3) - Middle);
        mesh.SurfaceEnd();
        return mesh;

        void Band(Vector3 a, Vector3 b)
        {
            var to = (b - a) / 1.004f; // der Shader verlängert um LENGTH
            Point(a, to, -1); Point(a, to, 1); Point(b, -to, -1);
            Point(a, to, -1); Point(b, -to, -1); Point(b, -to, 1);
        }

        void Point(Vector3 at, Vector3 to, float side)
        {
            mesh.SurfaceSetNormal(to);
            mesh.SurfaceSetUV(new Vector2(side * 0.5f, 0));
            mesh.SurfaceAddVertex(at);
        }
    }

    private static readonly Vector3 Middle = new(0.5f, 0, 0.5f);

    private static Vector3 Corner(int[] line, int at) => new(Out(line[at]), Out(line[at + 1]), Out(line[at + 2]));

    private static float Out(int side) => side == 0 ? -Edge : 1 + Edge;
}
