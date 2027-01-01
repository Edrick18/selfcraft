using System;
using Godot;
using Selfcraft.Core.Time;

namespace Selfcraft.Game.World;

/// <summary>
/// Sand in der Luft: Körner und Fäden jagen waagerecht mit dem Wind, Schleier aus Staub ziehen hinterher, und dicht über dem Boden fließt der Sand in Zungen.
/// Unter Dächern weht nichts (Deckkarte). Alle Zahlen vorläufig (Claude).
/// </summary>
public partial class WeatherRenderer
{
    private const int SandGrains = 2600, SandTongues = 620, SandVeils = 110;

    /// <summary>Seitenlänge des Kastens um die Kamera und so viel weiter (Blöcke je Sekunde) treibt der Sand bei Wind 1.</summary>
    private const float SandBox = 32, SandSpeed = 9;

    private MultiMeshInstance3D _sandGrains = null!, _sandTongues = null!, _sandVeils = null!;
    private readonly ShaderMaterial _sandGrainMat = new() { RenderPriority = 2 }, _sandTongueMat = new() { RenderPriority = 2 }, _sandVeilMat = new() { RenderPriority = 2 };
    private Vector2 _sandDrift;
    private float _sandShare = -1;

    /// <summary>Wie dicht hier der Sand weht, 0 bis 1, weich überblendet.</summary>
    public float Dust { get; private set; }

    /// <summary>Für den Probelauf: Sand nicht zeichnen (zum Messen), und gleich auf den Stand des Servers.</summary>
    public bool SandHiddenForTest { get; set; }
    public void SettleSandForTest() => Dust = _client.Weather.Dust;

    private void ReadySand()
    {
        _sandGrains = HailMesh(SandGrains, _sandGrainMat, SandHead + SandGrainShader, new QuadMesh { Size = Vector2.One });
        _sandTongues = HailMesh(SandTongues, _sandTongueMat, SandHead + SandTongueShader, new PlaneMesh { Size = Vector2.One, SubdivideWidth = 7, SubdivideDepth = 1 });
        _sandVeils = HailMesh(SandVeils, _sandVeilMat, SandHead + SandVeilShader, new QuadMesh { Size = Vector2.One });
    }

    private void StepSand(float dt, WeatherState w, float light, Vector2 coverOrigin)
    {
        Dust = Approach(Dust, w.Dust, dt * 0.12f);
        var (x, z) = _client.Wind.Toward;
        // Der Weg wird aufsummiert: Ändert sich der Wind, macht der Sand keinen Sprung. Alle Geschwindigkeiten sind Vielfache von einem Zehntel, darum passt der Umbruch
        _sandDrift += new Vector2((float)x, (float)z) * (SandSpeed * Math.Max(0.5f, (float)_client.Wind.Strength) * dt);
        _sandDrift = new Vector2(Mathf.PosMod(_sandDrift.X, SandBox * 10), Mathf.PosMod(_sandDrift.Y, SandBox * 10));
        bool shown = Dust > 0.01f && !Underwater && !SandHiddenForTest;
        _sandGrains.Visible = _sandTongues.Visible = _sandVeils.Visible = shown;
        if (!shown) return;
        if (_sandShare != _share)
        {
            _sandShare = _share;
            _sandGrains.Multimesh.VisibleInstanceCount = (int)(SandGrains * _share);
            _sandTongues.Multimesh.VisibleInstanceCount = (int)(SandTongues * _share);
            _sandVeils.Multimesh.VisibleInstanceCount = (int)(SandVeils * Math.Max(0.5f, _share));
        }
        foreach (var m in new[] { _sandGrainMat, _sandTongueMat, _sandVeilMat })
        {
            m.Put("amount", Dust);
            m.Put("light", light);
            m.Put("cover_origin", coverOrigin);
            m.Put("drift", _sandDrift);
            m.Put("blow", new Vector2((float)x, (float)z));
        }
    }

    private const string SandHead = "shader_type spatial;\nrender_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;\n" + Common + """

        uniform vec2 drift = vec2(0.0);
        uniform vec2 blow = vec2(1.0, 0.0);
        varying float alpha;
        varying float tint;

        // Stelle im Kasten um die Kamera; jedes Korn hat sein eigenes Tempo (Vielfache von einem Zehntel)
        vec3 place(float id, vec3 box, float low, vec3 cam, float slow) {
            vec3 p = vec3(hash(id + 0.11), hash(id + 0.53), hash(id + 0.83)) * box;
            p.xz += drift * (slow + 0.1 * floor(hash(id + 0.29) * 6.0));
            vec3 lo = cam - vec3(box.x * 0.5, box.y * low, box.z * 0.5);
            return lo + mod(p - lo, box);
        }

        vec3 sand_tone(float t) { return mix(vec3(0.62, 0.44, 0.26), vec3(0.95, 0.76, 0.5), t) * light; }
        """;

    private const string SandGrainShader = """

        void vertex() {
            float id = float(INSTANCE_ID);
            float h1 = hash(id), h2 = hash(id + 0.37), h3 = hash(id + 0.71);
            vec3 cam = INV_VIEW_MATRIX[3].xyz;
            vec3 box = vec3(32.0, 12.0, 32.0);
            vec3 p = place(id, box, 0.4, cam, 1.2);
            p.y += sin(TIME * (1.5 + 2.0 * h1) + id) * 0.35;
            float d = length(p.xz - cam.xz) / (box.x * 0.5);
            alpha = (h3 < amount ? 1.0 : 0.0) * (1.0 - smoothstep(0.7, 1.0, d)) * smoothstep(0.6, 1.8, length(p - cam));
            alpha *= p.y > cover_at(p.xz) ? 1.0 : 0.0;
            tint = h2;
            vec3 to_cam = normalize(cam - p);
            vec3 dir = normalize(vec3(blow.x, 0.12 * sin(id * 1.7 + TIME * 2.0), blow.y));
            vec3 side = normalize(cross(dir, to_cam) + vec3(0.0, 1e-4, 0.0));
            // die meisten sind Körner, manche lange Fäden
            float thin = 0.008 + 0.012 * h1, far = h2 > 0.82 ? 0.9 + 0.9 * h1 : 0.07 + 0.12 * h1;
            alpha *= h2 > 0.82 ? 0.38 : 0.9;
            vec3 world = p + side * VERTEX.y * thin * 2.0 + dir * VERTEX.x * far;
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
        }

        void fragment() {
            if (alpha <= 0.0) discard;
            float along = 1.0 - abs(UV.x * 2.0 - 1.0), across = 1.0 - abs(UV.y * 2.0 - 1.0);
            ALBEDO = sand_tone(tint);
            ALPHA = alpha * smoothstep(0.0, 0.5, along) * smoothstep(0.0, 0.6, across);
        }
        """;

    private const string SandTongueShader = """

        void vertex() {
            float id = float(INSTANCE_ID);
            float h1 = hash(id), h2 = hash(id + 0.37), h3 = hash(id + 0.71);
            vec3 cam = INV_VIEW_MATRIX[3].xyz;
            vec3 p = place(id, vec3(32.0, 1.0, 32.0), 0.0, cam, 0.7);
            float ground = cover_at(p.xz);
            float d = length(p.xz - cam.xz) / 16.0;
            alpha = smoothstep(h3 * 0.8, h3 * 0.8 + 0.2, amount) * (1.0 - smoothstep(0.75, 1.0, d)) * (abs(ground - cam.y) < 20.0 ? 1.0 : 0.0);
            tint = h2;
            vec2 side = vec2(-blow.y, blow.x);
            float snake = sin(VERTEX.x * 5.0 + TIME * 5.0 + id) * 0.09;
            vec2 at = p.xz + blow * VERTEX.x * (1.6 + 2.2 * h1) + side * (VERTEX.z * (0.25 + 0.35 * h2) + snake);
            float y = ground + 0.03 + 0.12 * h1 + 0.05 * sin(TIME * 6.0 + VERTEX.x * 9.0 + id);
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(at.x, y, at.y, 1.0);
        }

        void fragment() {
            if (alpha <= 0.0) discard;
            float along = 1.0 - abs(UV.x * 2.0 - 1.0), across = 1.0 - abs(UV.y * 2.0 - 1.0);
            float grain = 0.55 + 0.45 * sin(UV.y * 31.0 + sin(UV.x * 7.0 - TIME * 9.0) * 2.0);
            ALBEDO = sand_tone(0.45 + 0.5 * tint);
            ALPHA = alpha * 0.34 * smoothstep(0.0, 0.8, along) * smoothstep(0.0, 0.9, across) * grain;
        }
        """;

    private const string SandVeilShader = """

        varying float seed;

        void vertex() {
            float id = float(INSTANCE_ID);
            float h1 = hash(id), h2 = hash(id + 0.37), h3 = hash(id + 0.71);
            vec3 cam = INV_VIEW_MATRIX[3].xyz;
            vec3 box = vec3(32.0, 9.0, 32.0);
            vec3 p = place(id, box, 0.35, cam, 0.6);
            float d = length(p.xz - cam.xz) / 16.0;
            alpha = smoothstep(h3 * 0.7, h3 * 0.7 + 0.3, amount) * (1.0 - smoothstep(0.6, 1.0, d)) * smoothstep(3.0, 6.5, length(p - cam));
            alpha *= p.y + 0.5 > cover_at(p.xz) ? 1.0 : 0.0;
            tint = h1;
            seed = h2 * 40.0;
            vec3 to_cam = normalize(cam - p);
            vec3 along = normalize(cross(vec3(0.0, 1.0, 0.0), to_cam));
            vec3 world = p + along * VERTEX.x * (5.0 + 4.0 * h1) + vec3(0.0, 1.0, 0.0) * VERTEX.y * (1.8 + 1.6 * h2);
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
        }

        float veil_noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = hash(i.x + i.y * 57.0), b = hash(i.x + 1.0 + i.y * 57.0), c = hash(i.x + (i.y + 1.0) * 57.0), e = hash(i.x + 1.0 + (i.y + 1.0) * 57.0);
            return mix(mix(a, b, f.x), mix(c, e, f.x), f.y);
        }

        void fragment() {
            if (alpha <= 0.0) discard;
            vec2 q = UV * 2.0 - 1.0;
            float soft = smoothstep(1.0, 0.1, length(q));
            float n = veil_noise(vec2(UV.x * 3.0 + seed + TIME * 0.5, UV.y * 2.5 + seed)) * 0.65 + veil_noise(vec2(UV.x * 8.0 - seed + TIME, UV.y * 6.0)) * 0.35;
            ALBEDO = sand_tone(0.55 + 0.3 * tint);
            ALPHA = alpha * soft * smoothstep(0.25, 0.8, n) * 0.3;
        }
        """;
}
