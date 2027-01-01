using Godot;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>
/// Stoffe der Boote. <see cref="Boat"/>: die Kacheln im selben Licht wie die Blöcke, aber mit weichem Seitenschatten, weil Boote schräg liegen und
/// sich drehen; Segel blähen und schlagen darin. <see cref="Foam"/>: Schaum um den Rumpf und im Kielwasser, im 1/16-Raster der Welt.
/// <see cref="HullMask"/>: unsichtbarer Deckel über dem Innenraum. Er wird vor dem Wasser gezeichnet und schreibt nur seine Tiefe, darum läuft
/// die Wasserfläche nicht durch das Boot.
/// </summary>
public static partial class BlockMaterials
{
    // als Eigenschaft: Common steht in einer anderen Datei und wäre als Feld hier womöglich noch leer
    private static string BoatShader => "shader_type spatial;\nrender_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;\n"
        + """
        instance uniform vec2 item_light : instance_index(0) = vec2(1.0, 0.0); // Himmel, Fackel 0..1; dieselben Nummern wie bei Blöcken und Glas
        instance uniform float item_full : instance_index(4) = -1.0;
        instance uniform vec3 sail : instance_index(5) = vec3(0.0);            // Bauch in Blöcken (Vorzeichen: Seite), Schlagen 0..1, Takt
        const float SAIL_BEAT = 9.0;

        """
        + Common.Replace("void vertex() {", """
        void vertex() {
            // Segel: Die Eckfarbe trägt die Stelle im Tuch (R vom Mast zum Schothorn, G von unten nach oben), für alle Ecken eines Stücks dieselbe
            if (sail.x != 0.0 || sail.y > 0.0) {
                float along = COLOR.r, high = COLOR.g;
                float belly = sin(3.14159 * pow(along, 0.8)) * (0.55 + 0.45 * sin(3.14159 * clamp(high * 0.85 + 0.15, 0.0, 1.0)));
                float shake = sin(along * 7.0 - sail.z * SAIL_BEAT + high * 3.0) * along + 0.35 * sin(along * 15.0 - sail.z * SAIL_BEAT * 1.7) * along;
                VERTEX.x += sail.x * belly * (1.0 + 0.05 * sin(sail.z * 1.7 + high * 4.0)) + sail.y * 0.14 * shake;
            }
        """) + """
        varying float bounce_v;
        const float BOAT_BOUNCE = 0.22; // Anteil des Sonnenlichts, den Wasser und Boden zurückwerfen
        const float OWN_LIGHT = 1.3;    // Glut, Anzeige und Scheinwerfer leuchten selbst

        void fragment() {
            vec4 c = tile_color(UV, UV2.x);
            if (c.a < 0.5) discard;
            vec3 albedo = c.rgb;
            float own = step(0.99, COLOR.b);
            float wet = wetness * smoothstep(0.85, 1.0, item_light.x) * (world_normal.y > 0.5 ? 1.0 : 0.55);
            float lum = dot(albedo, vec3(0.3, 0.59, 0.11));
            vec3 body = mix(vec3(lum), albedo, 1.0 + 0.3 * wet) * (1.0 - 0.3 * wet);
            vec3 n = normalize(world_normal), n2 = n * n;
            float side = n2.x * 0.8 + n2.z * 0.7 + n2.y * (n.y > 0.0 ? 1.0 : 0.55);
            EMISSION = body * side * max(shade_sky(item_light.x), block_light(item_light.y));
            EMISSION = mix(EMISSION, albedo * OWN_LIGHT, own);
            ALBEDO = body * smoothstep(0.45, 0.9, water_sky(item_light.x)) * (1.0 - own);
            bounce_v = max(-n.y, 0.0);
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, item_light.x);
            ALBEDO *= 1.0 - fog.a;
            EMISSION = mix(EMISSION, fog.rgb, fog.a);
        }

        void light() {
            float n = dot(NORMAL, LIGHT);
            DIFFUSE_LIGHT += ATTENUATION * LIGHT_COLOR / PI * (max(n, 0.0) + BOAT_BOUNCE * bounce_v);
        }
        """;

    private static string FoamShader => "shader_type spatial;\nrender_mode unshaded, cull_disabled, blend_mix, depth_draw_never, shadows_disabled;\n" + """
        // UV.x quer (0 Mitte oder Bordwand, 1 außen), UV.y Alter in Sekunden; Eckfarbe: R Stärke, G Kielwasser (0) oder Kragen am Rumpf (1),
        // A beim Kragen: Anteil an der Höhe der Bugwelle
        instance uniform vec2 item_light = vec2(1.0, 0.0);
        instance uniform vec3 collar = vec3(0.0); // Kragen: Stärke, Höhe der Bugwelle, Breite (Anteil der vollen)
        // Kielwasser: Jede Stelle trägt in CUSTOM0 ihre Querrichtung (x, z), das Tempo und die Zeit, zu der das Heck dort war. Tempo unter null: Sie
        // hängt noch am Heck
        instance uniform vec4 wake_at = vec4(0.0);     // Heck in der Szene, Zeit jetzt
        instance uniform vec3 wake_side = vec3(0.0);   // Querrichtung am Heck (x, z), Tempo
        instance uniform vec2 wake_shape = vec2(0.0);  // halbe Breite am Heck, wie rasch es auseinanderläuft
        const float WAKE_LIFE = 5.0, WAKE_MIN = 0.5;   // wie BoatRig.WakeLife und WakeMin

        """ + Common.Replace("void vertex() {", """
        void vertex() {
            if (COLOR.g > 0.5) { VERTEX.y += COLOR.a * collar.y; COLOR.r *= collar.x; }
            else {
                bool live = CUSTOM0.z < 0.0;
                vec3 place = live ? wake_at.xyz : VERTEX;
                vec3 side = live ? wake_side : CUSTOM0.xyz;
                float age = live ? 0.0 : max(wake_at.w - CUSTOM0.w, 0.0);
                float width = wake_shape.x + (min(side.z, 9.0) + 0.6) * wake_shape.y * age;
                float power = smoothstep(0.0, 1.0, (side.z - WAKE_MIN) / 5.0) * (0.75 + 0.25 * clamp(side.z / 9.0, 0.0, 1.0));
                VERTEX = place + vec3(side.x, 0.0, side.y) * (UV.x * width);
                UV.y = age;
                COLOR.r *= power * pow(max(1.0 - age / WAKE_LIFE, 0.0), 1.3);
            }
            COLOR.a = 1.0; // kein Wind
        """) + """

        float fhash(vec2 p) {
            vec3 q = fract(vec3(p.xyx) * 0.1031);
            q += dot(q, q.yzx + 33.33);
            return fract((q.x + q.y) * q.z);
        }

        float fnoise(vec2 p) {
            vec2 i = floor(p), f = fract(p), u = f * f * (3.0 - 2.0 * f);
            return mix(mix(fhash(i), fhash(i + vec2(1.0, 0.0)), u.x), mix(fhash(i + vec2(0.0, 1.0)), fhash(i + vec2(1.0, 1.0)), u.x), u.y);
        }

        void fragment() {
            // ganze Kästchen im 1/16-Raster: Quer- und Längswert werden in ihre Mitte gerechnet, sonst schnitten die Ränder schräg hindurch
            vec2 at = world_pos.xz * 16.0;
            vec2 cell = floor(at) + 0.5, off = cell - at;
            vec2 gx = dFdx(at), gy = dFdy(at);
            float det = gx.x * gy.y - gx.y * gy.x;
            vec2 k = abs(det) > 1e-6 ? vec2(off.x * gy.y - off.y * gy.x, gx.x * off.y - gx.y * off.x) / det : vec2(0.0);
            k = clamp(k, vec2(-40.0), vec2(40.0));
            vec2 f = UV + dFdx(UV) * k.x + dFdy(UV) * k.y;
            float strength = clamp(COLOR.r + dFdx(COLOR.r) * k.x + dFdy(COLOR.r) * k.y, 0.0, 1.0);
            float across = abs(f.x), age = max(f.y, 0.0);

            float slow = TIME * 1.6 + fhash(cell) * 4.0, beat = floor(slow);
            float grain = mix(fhash(cell + beat * 17.0), fhash(cell + (beat + 1.0) * 17.0), smoothstep(0.0, 1.0, slow - beat));
            float cloud = fnoise(cell * 0.11 + vec2(TIME * 0.12, -TIME * 0.09)) * 0.6 + fnoise(cell * 0.31 - TIME * 0.17) * 0.4;
            float pattern = clamp((cloud * 0.55 + grain * 0.45 - 0.5) * 1.8 + 0.5, 0.02, 1.0);

            // Anteil der Kästchen, die Schaum tragen; er bleibt überall unter eins, damit Flocken bleiben und keine Fläche entsteht
            float amount;
            if (COLOR.g > 0.5) { // Kragen: ein Saum an der Bordwand, nach außen aufgelöst
                amount = strength * (1.0 - smoothstep(0.0, 1.0, across / max(collar.z, 0.05)));
            } else { // Kielwasser: zwei Wellenkämme außen, dazwischen quirlt es hinter dem Heck; mit dem Alter breiter und dünner
                float crest = smoothstep(0.55, 0.88, across) * (1.0 - smoothstep(0.9, 1.0, across)) * exp(-age * 0.6);
                float boil = (1.0 - smoothstep(0.0, 0.62, across)) * exp(-age * 0.75);
                amount = strength * max(crest * 0.6, boil * 0.85);
            }
            float edge = min(amount, 0.8) - pattern;
            if (edge < -0.12) discard;
            float white = smoothstep(-0.01, 0.02, edge), thick = clamp(edge * 2.2, 0.0, 1.0);
            vec3 light = max(sky_color * sky_light(item_light.x), block_light(item_light.y));
            vec3 color = mix(vec3(0.3, 0.5, 0.5), mix(vec3(0.62, 0.76, 0.77), vec3(0.92, 0.96, 0.96), thick), white) * light;
            vec4 fog = fog_at(VERTEX, CAMERA_POSITION_WORLD, item_light.x);
            ALBEDO = mix(color, fog.rgb, fog.a);
            ALPHA = mix(0.16, mix(0.3, 0.68, thick), white) * smoothstep(0.0, 0.1, strength);
        }
        """;

    private const string MaskShader = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_always, shadows_disabled;
        void fragment() { ALBEDO = vec3(0.0); ALPHA = 0.0; }
        """;

    private static ShaderMaterial? _boat, _foam, _hullMask;

    /// <summary>Rumpf, bewegte Teile und Segel der Boote; das Licht setzt <see cref="ItemMeshes.SetLight"/> je Stück.</summary>
    public static ShaderMaterial Boat => _boat ??= Make(BoatShader);

    /// <summary>Schaum am Rumpf und im Kielwasser, gezeichnet nach dem Wasser.</summary>
    public static ShaderMaterial Foam
    {
        get
        {
            if (_foam is not null) return _foam;
            _foam = Make(FoamShader);
            _foam.RenderPriority = 1;
            return _foam;
        }
    }

    /// <summary>Deckel über dem Rumpf: vor dem Wasser, nur Tiefe.</summary>
    public static ShaderMaterial HullMask => _hullMask ??= new ShaderMaterial { Shader = new Shader { Code = MaskShader }, RenderPriority = -1 };

    /// <summary>Wie <see cref="AddSurfaces"/>, aber mit dem Stoff der Boote; Glas bleibt Glas.</summary>
    public static ArrayMesh BoatMesh(MeshData data)
    {
        var mesh = new ArrayMesh();
        var (solid, glass) = data.SplitGlass();
        foreach (var (part, material) in new[] { (solid, Boat), (glass, Glass) })
        {
            if (part.IsEmpty) continue;
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(part).ToGodot());
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
        }
        return mesh;
    }
}
