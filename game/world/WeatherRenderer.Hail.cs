using System;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;

namespace Selfcraft.Game.World;

/// <summary>
/// Hagel im Bild: Körner fallen schnell und fast gerade, springen auf dem Boden noch einmal hoch, und danach liegen sie eine Weile und tauen
/// (<see cref="Core.Client.GameClient.HailStones"/>). Die liegenden stehen in der Welt fest; unter Dächern und auf dem Wasser liegt keins. Dazu Dunst und
/// Polarlicht, weich überblendet für den Himmel.
/// </summary>
public partial class WeatherRenderer
{
    private const int HailFalling = 2600, HailHopping = 700, HailLying = 7200;
    private const float HailBox = 30, LieBox = 30;

    private MultiMeshInstance3D _hailFall = null!, _hailHop = null!, _hailLie = null!;
    private readonly ShaderMaterial _hailFallMat = new() { RenderPriority = 2 }, _hailHopMat = new(), _hailLieMat = new();
    private float _hailShare = -1;

    /// <summary>Wie stark es hagelt, wie dicht die Körner liegen, wie trüb die Luft ist und wie hell das Polarlicht steht, je 0 bis 1.</summary>
    public float Hail { get; private set; }
    public float Stones { get; private set; }
    public float Haze { get; private set; }
    public float Aurora { get; private set; }

    private void ReadyHail()
    {
        _hailFall = HailMesh(HailFalling, _hailFallMat, HailFallShader, new QuadMesh { Size = Vector2.One });
        _hailHop = HailMesh(HailHopping, _hailHopMat, HailHopShader, Grain());
        _hailLie = HailMesh(HailLying, _hailLieMat, HailLieShader, Grain());
    }

    /// <summary>Ein Korn: wenige Flächen, das genügt bei der Größe.</summary>
    private static SphereMesh Grain() => new() { Radius = 0.5f, Height = 1, RadialSegments = 5, Rings = 2 };

    private MultiMeshInstance3D HailMesh(int count, ShaderMaterial material, string code, Mesh mesh)
    {
        material.Shader = new Shader { Code = code };
        material.Put("cover", _coverTexture);
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count };
        for (int i = 0; i < count; i++) many.SetInstanceTransform(i, Transform3D.Identity);
        var node = new MultiMeshInstance3D
        {
            Multimesh = many, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
            CustomAabb = new Aabb(new Vector3(-1e5f, -1e3f, -1e5f), new Vector3(2e5f, 2e3f, 2e5f)),
        };
        AddChild(node);
        return node;
    }

    private void StepHail(float dt, WeatherState w, float light, Vector2 coverOrigin, BlockPos o)
    {
        Hail = Approach(Hail, w.Hail, dt * 0.25f);
        // Liegende Körner werden erst mehr, wenn sie auch fallen; wer neu ankommt, sieht sie gleich
        Stones = _client.HailStones > Stones + 0.3f && w.Hail <= 0 ? _client.HailStones : Approach(Stones, _client.HailStones, dt * 0.05f);
        Haze = Approach(Haze, w.Haze, dt * 0.06f);
        Aurora = Approach(Aurora, _client.Aurora, dt * 0.05f);
        if (_hailShare != _share)
        {
            _hailShare = _share;
            _hailFall.Multimesh.VisibleInstanceCount = (int)(HailFalling * _share);
            _hailHop.Multimesh.VisibleInstanceCount = (int)(HailHopping * _share);
            _hailLie.Multimesh.VisibleInstanceCount = (int)(HailLying * Math.Max(0.25f, _share)); // die liegenden gehören zum Boden
        }
        float falls = Underwater || HailHiddenForTest ? 0 : Hail;
        _hailFall.Visible = _hailHop.Visible = falls > 0.01f;
        _hailLie.Visible = Stones > 0.01f && !HailHiddenForTest;
        if (_hailFall.Visible)
        {
            _hailFallMat.Put("amount", falls);
            _hailFallMat.Put("light", light);
            _hailFallMat.Put("wind", BlockMaterials.WindVelocity);
            _hailFallMat.Put("cover_origin", coverOrigin);
            _hailHopMat.Put("amount", falls);
            _hailHopMat.Put("light", light);
            _hailHopMat.Put("cover_origin", coverOrigin);
            _hailHopMat.Put("anchor", new Vector2(Mathf.PosMod(o.X, HailBox), Mathf.PosMod(o.Z, HailBox)));
        }
        if (!_hailLie.Visible) return;
        _hailLieMat.Put("amount", Stones);
        _hailLieMat.Put("light", light);
        _hailLieMat.Put("cover_origin", coverOrigin);
        _hailLieMat.Put("anchor", new Vector2(Mathf.PosMod(o.X, LieBox), Mathf.PosMod(o.Z, LieBox)));
    }

    /// <summary>Für den Probelauf: Hagel nicht zeichnen (zum Messen).</summary>
    public bool HailHiddenForTest { get; set; }

    /// <summary>Für den Probelauf: Hagel, liegende Körner, Dunst und Polarlicht gleich auf den Stand des Servers.</summary>
    public void SettleForTest()
    {
        var w = _client.Weather;
        (Hail, Stones, Haze, Aurora) = (w.Hail, _client.HailStones, w.Haze, _client.Aurora);
        (Precipitation, Overcast, SnowShare) = (w.Precipitation, Math.Max(w.Overcast, w.Precipitation), w.Snow ? 1 : 0);
    }

    private const string HailFallShader = "shader_type spatial;\nrender_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;\n" + Common + """
        uniform vec2 wind = vec2(0.0);
        varying float alpha;

        void vertex() {
            float id = float(INSTANCE_ID);
            float h1 = hash(id), h2 = hash(id + 0.37), h3 = hash(id + 0.71);
            vec3 box = vec3(30.0, 24.0, 30.0);
            vec3 p = vec3(hash(id + 0.11), hash(id + 0.53), hash(id + 0.83)) * box;
            float fall = 15.0 + 5.0 * h1;
            p.y -= TIME * fall;
            p.xz += wind * TIME * 0.35;
            vec3 cam = INV_VIEW_MATRIX[3].xyz;
            vec3 lo = cam - vec3(box.x * 0.5, box.y * 0.45, box.z * 0.5);
            p = lo + mod(p - lo, box);
            float d = length(p.xz - cam.xz) / (box.x * 0.5);
            alpha = (h3 < amount ? 1.0 : 0.0) * (1.0 - smoothstep(0.75, 1.0, d));
            alpha *= p.y > cover_at(p.xz) ? 1.0 : 0.0;
            alpha *= smoothstep(0.8, 2.2, length(p - cam));
            vec3 to_cam = normalize(cam - p);
            vec3 dir = normalize(vec3(-wind.x * 0.02, 1.0, -wind.y * 0.02));
            vec3 side = normalize(cross(dir, to_cam));
            float s = 0.024 + 0.024 * h2;
            // ein Korn, vom schnellen Fall in die Länge gezogen
            vec3 world = p + side * VERTEX.x * s + dir * VERTEX.y * s * 4.6;
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
        }

        void fragment() {
            if (alpha <= 0.0) discard;
            vec2 q = vec2(UV.x * 2.0 - 1.0, UV.y);
            // unten das helle Korn, darüber sein blasser Schweif
            float grain = 1.0 - smoothstep(0.7, 1.0, length(vec2(q.x, (UV.y - 0.87) * 9.2)));
            float tail = (1.0 - abs(q.x)) * smoothstep(0.0, 0.85, UV.y) * step(UV.y, 0.87) * 0.3;
            ALBEDO = vec3(0.93, 0.96, 1.0) * light;
            ALPHA = max(grain * 0.95, tail) * alpha;
        }
        """;

    /// <summary>Licht auf einem Korn: oben hell, unten im Schatten, etwas bläulich.</summary>
    private const string GrainLight = """

        varying float shade;
        varying float shown;
        varying float tone;

        void fragment() {
            if (shown < 0.5) discard;
            ALBEDO = mix(vec3(0.36, 0.43, 0.54), vec3(0.84, 0.88, 0.93), smoothstep(0.1, 1.0, shade)) * light * tone;
        }
        """;

    private const string HailHopShader = "shader_type spatial;\nrender_mode unshaded, shadows_disabled;\n" + Common + GrainLight + """

        uniform vec2 anchor = vec2(0.0);

        void vertex() {
            float id = float(INSTANCE_ID);
            float period = 0.5 + 0.3 * hash(id + 0.5);
            float t = TIME / period + hash(id);
            float cycle = floor(t), f = fract(t);
            vec3 cam = INV_VIEW_MATRIX[3].xyz;
            float box = 30.0;
            vec2 xz = vec2(hash(id * 1.7 + cycle * 3.1), hash(id * 2.3 + cycle * 1.9)) * box - anchor;
            vec2 lo = cam.xz - box * 0.5;
            xz = lo + mod(xz - lo, box);
            float top = cover_at(xz);
            // springt schräg weg, erst hoch, dann noch einmal flach
            float angle = hash(id + cycle * 0.7) * TAU, jump = 0.12 + 0.3 * hash(id * 3.3 + cycle);
            float first = 4.0 * jump * f / 0.62 * (1.0 - f / 0.62), second = 1.2 * jump * (f - 0.62) / 0.38 * (1.0 - (f - 0.62) / 0.38);
            float high = f < 0.62 ? first : second;
            vec3 at = vec3(xz.x + cos(angle) * f * jump * 1.6, top + 0.03 + max(high, 0.0), xz.y + sin(angle) * f * jump * 1.6);
            bool wet = abs(fract(top) - 0.88) < 0.01; // im Wasser springt nichts
            shown = hash(id + cycle * 0.13) < amount && abs(top - cam.y) < 12.0 && !wet ? 1.0 : 0.0;
            shade = NORMAL.y * 0.5 + 0.5;
            tone = 0.95;
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(at + VERTEX * 0.042 * shown, 1.0);
        }
        """;

    private const string HailLieShader = "shader_type spatial;\nrender_mode unshaded, shadows_disabled;\n" + Common + GrainLight + """

        uniform vec2 anchor = vec2(0.0);

        void vertex() {
            float id = float(INSTANCE_ID);
            float box = 30.0;
            // In kleinen Häufchen: Jedes achte Korn gibt den Ort vor, die übrigen liegen lose darum
            float heap = floor(id / 8.0), loose = 0.25 + 1.5 * hash(heap + 0.9);
            vec2 spread = vec2(hash(id * 1.31 + 0.2), hash(id * 1.77 + 0.6)) - 0.5;
            vec2 xz = vec2(hash(heap * 1.7 + 0.31), hash(heap * 2.3 + 0.77)) * box + spread * loose - anchor;
            vec3 cam = INV_VIEW_MATRIX[3].xyz;
            vec2 lo = cam.xz - box * 0.5;
            xz = lo + mod(xz - lo, box);
            float top = cover_at(xz);
            bool wet = abs(fract(top) - 0.88) < 0.01;
            vec2 off = abs(xz - cam.xz) / (box * 0.5);
            float edge = 1.0 - smoothstep(0.8, 1.0, max(off.x, off.y)); // zum Rand hin kleiner, damit nichts aufspringt
            float left = clamp((amount - hash(id * 0.73 + 0.4) * 0.85) * 5.0, 0.0, 1.0); // tauend werden sie erst kleiner, dann weniger
            float grain = hash(id + 0.8);
            float size = (0.028 + 0.045 * grain * grain) * edge * left; // viele kleine, wenige große
            shown = size > 0.004 && abs(top - cam.y) < 20.0 && !wet ? 1.0 : 0.0;
            shade = NORMAL.y * 0.5 + 0.5;
            tone = 0.82 + 0.2 * hash(id + 0.17);
            vec3 at = vec3(xz.x, top + size * 0.32, xz.y);
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(at + VERTEX * vec3(1.0, 0.8, 1.0) * size * shown, 1.0);
        }
        """;
}
