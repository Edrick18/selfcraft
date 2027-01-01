using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Moderne: Glas. Alle Flächen mit Glaskacheln (<c>Glazing.IsGlassTile</c>) bekommen dieses Material statt des gewöhnlichen und werden
/// durchsichtig gezeichnet, nach den festen Blöcken und nach dem Wasser. Glas wirft keinen Schatten: Was dahinter liegt, bekommt Sonne wie im Freien.
///
/// Zu sehen ist Glas an drei Dingen: Es spiegelt den Himmel, je flacher der Blick, desto mehr; helle Streifen laufen schräg über die ganze
/// Scheibe und wandern mit, wenn man daran vorbeigeht; und seine Kanten sind grünlich und dichter. In Räumen und nachts spiegelt es das Licht
/// der Lampen, unter offenem Himmel blitzt die Sonne darin.
/// </summary>
public static partial class BlockMaterials
{
    private static readonly string GlassShader = "shader_type spatial;\nrender_mode unshaded, cull_back, blend_mix, depth_draw_never;\n" + Common
        + $"const int CRYSTALS[] = {{ {string.Join(", ", Selfcraft.Core.World.MoreCrystals.AllTiles)} }};\n" + """
        bool is_crystal(float tile) {
            int t = int(tile + 0.5);
            for (int i = 0; i < CRYSTALS.length(); i++) if (CRYSTALS[i] == t) return true;
            return false;
        }


        // Himmel für die Spiegelung, wie beim Wasser
        uniform vec3 zenith_color = vec3(0.32, 0.55, 0.86);
        uniform vec3 horizon_color = vec3(0.68, 0.8, 0.93);
        uniform float sun_glint = 1.0;
        instance uniform vec2 item_light : instance_index(0) = vec2(-1.0); // dieselben Nummern wie bei den Blöcken
        instance uniform float item_full : instance_index(4) = -1.0;
        const float STREAK = 0.17;  // Deckkraft der Glanzstreifen
        const float BAND = 2.6;     // Abstand der Streifen in Blöcken
        const float MIRROR = 0.85;  // Anteil der Spiegelung bei ganz flachem Blick

        float ghash(float n) {
            return fract(sin(n * 12.9898) * 43758.5453);
        }

        // Ein breiter und daneben ein schmaler Streifen je Band, jedes Band etwas anders
        float streaks(vec2 p) {
            float d = (p.x + p.y) * 0.7071 / BAND;
            float band = floor(d), at = d - band;
            float h = ghash(band), h2 = ghash(band + 17.0);
            float mid = 0.25 + 0.4 * h, wide = 0.05 + 0.07 * h2;
            float s = smoothstep(wide, wide * 0.5, abs(at - mid)) + 0.7 * smoothstep(wide * 0.4, wide * 0.15, abs(at - mid - wide * 1.8));
            return s * (0.5 + 0.5 * h2);
        }

        vec3 mirrored_sky(vec3 r) {
            float h = max(r.y, 0.0);
            vec3 c = mix(horizon_color, zenith_color, sqrt(h));
            float toward = max(dot(normalize(r.xz + 1e-5), normalize(sun_dir.xz + 1e-5)), 0.0);
            return c + glow_color * glow * exp(-h * 7.0) * (0.3 + 1.1 * pow(toward, 3.0));
        }

        void fragment() {
            vec4 c = tile_color(UV, UV2.x);
            vec4 col = COLOR;
            if (item_light.x >= 0.0) { col.r = face_shade(world_normal); col.g = item_light.x; col.b = item_light.y; }
            vec3 light = max(sky_color * sky_light(col.g), block_light(col.b));
            float open_sky = smoothstep(0.35, 0.9, col.g);
            if (item_full >= 0.0) { light = vec3(max(pow(item_full, 2.2), 0.05)); open_sky = 0.0; }

            vec3 n = normalize(world_normal);
            vec3 v = normalize(CAMERA_POSITION_WORLD - world_pos);
            vec3 r = reflect(-v, n);
            float facing = clamp(dot(n, v), 0.0, 1.0);
            float sheet = smoothstep(0.08, 0.11, c.a); // 0 auf dem dünnen Glas der Vitrine: Es soll zeigen, was darin liegt, nicht den Himmel
            float mirror = (0.04 + 0.96 * pow(1.0 - facing, 5.0)) * MIRROR * mix(0.35, 1.0, sheet);
            vec3 seen = mix(light * 0.5, mirrored_sky(r), open_sky);

            // Farbe des Glases, darüber die Spiegelung
            vec3 result = c.rgb * light * mix(1.0, col.r, 0.5) * c.a * (1.0 - mirror) + seen * mirror;
            float alpha = c.a * (1.0 - mirror) + mirror;

            // Glanzstreifen in der Ebene der Scheibe; mit dem Blick verschoben, darum wandern sie im Vorbeigehen
            vec3 across = abs(n.y) > 0.95 ? vec3(1.0, 0.0, 0.0) : normalize(vec3(n.z, 0.0, -n.x));
            vec3 along = cross(n, across);
            vec2 at = vec2(dot(world_pos, across), dot(world_pos, along)) + vec2(dot(v, across), dot(v, along)) * 1.3;
            float pane = (1.0 - smoothstep(0.25, 0.4, c.a)) * sheet; // nicht auf den Kanten
            float shine = streaks(at) * STREAK * pane * (0.4 + 0.6 * facing);
            result = result * (1.0 - shine) + mix(light, max(seen * 1.15, light * 0.8), open_sky) * shine;
            alpha = alpha * (1.0 - shine) + shine;

            // die Sonne blitzt
            float sd = max(dot(r, sun_dir), 0.0);
            float glint = (pow(sd, 700.0) * 6.0 + pow(sd, 60.0) * 0.18) * sun_glint * open_sky * pane;
            result += sun_color * glint;
            alpha = max(alpha, min(glint, 1.0));

            // Kristall: trüb durchscheinend. Man sieht ein Stück hinein (dieselbe Zeichnung, mit dem Blick verschoben), die Kanten leuchten hell, und
            // gegen die Sonne oder eine Fackel gesehen glimmt er auf
            if (is_crystal(UV2.x)) {
                vec2 inward = vec2(dot(v, across), v.y);
                vec3 inner = tile_color(UV * 0.8 + inward * 0.4, UV2.x).rgb;
                float edge = smoothstep(0.5, 0.95, dot(c.rgb, vec3(0.3, 0.59, 0.11)) / max(dot(inner, vec3(0.3, 0.59, 0.11)), 0.02) - 0.35);
                float rim = pow(1.0 - facing, 2.0);
                vec3 glow_in = light * mix(0.95, 1.25, rim) + vec3(0.035);
                vec3 body = c.rgb * 0.5 + inner * 0.42;
                body = max(mix(vec3(dot(body, vec3(0.3, 0.59, 0.11))), body, 1.35), vec3(0.0)); // im Inneren sammelt sich die Farbe
                result = body * glow_in * mix(1.0, col.r, 0.6);
                result = mix(result, seen, mirror * 0.45) + c.rgb * sun_color * pow(max(dot(-v, sun_dir), 0.0), 4.0) * 0.5 * open_sky;
                result += (mix(c.rgb, vec3(1.0), 0.35) * light * 0.28) * max(edge, rim * 0.6) + sun_color * (pow(sd, 90.0) * 0.8) * sun_glint * open_sky;
                alpha = mix(0.76, 0.95, max(edge * 0.8, rim));
                result *= alpha;
            }

            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, col.g);
            ALBEDO = mix(result / max(alpha, 0.001), fog.rgb, fog.a);
            ALPHA = clamp(alpha, 0.0, 1.0);
        }
        """;

    private static ShaderMaterial? _glass;

    /// <summary>Durchsichtiges Glas; Netze dafür kommen aus <see cref="Selfcraft.Core.Meshing.MeshData.SplitGlass"/>.</summary>
    public static ShaderMaterial Glass
    {
        get
        {
            if (_glass is not null) return _glass;
            _glass = Make(GlassShader);
            _glass.RenderPriority = 1; // nach dem Wasser: Durch ein Fenster sieht man auf den See, nicht umgekehrt
            return _glass;
        }
    }

    /// <summary>
    /// Hängt ein Netz an <paramref name="mesh"/>: Festes mit dem gewöhnlichen Material und, falls vorhanden, sein Glas als eigene Fläche.
    /// Für alles, was außerhalb der Chunks gezeichnet wird (Gegenstände, Anzeigen, drehende Teile).
    /// </summary>
    public static void AddSurfaces(ArrayMesh mesh, Selfcraft.Core.Meshing.MeshData data)
    {
        var (solid, glass) = data.SplitGlass();
        Add(solid, Opaque);
        Add(glass, Glass);

        void Add(Selfcraft.Core.Meshing.MeshData part, ShaderMaterial material)
        {
            if (part.IsEmpty) return;
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(part).ToGodot());
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
        }
    }
}
