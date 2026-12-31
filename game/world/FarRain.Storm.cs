using System;
using System.Runtime.InteropServices;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.World;

/// <summary>
/// Die Front, die man kommen sieht: eine Wand aus Wolkentürmen über den Regenschleiern, vor ihr ziehen sich die Wolken zu, und in ihren Gewittern leuchtet
/// es auf. Wo die Türme stehen, weiß <see cref="RainPanorama.Wall"/>; geblitzt wird nur, wo gerade wirklich ein Gewitter steht.
/// </summary>
public sealed partial class FarRain
{
    /// <summary>So weit (Blöcke) sieht man Fronten ohne Fernland.</summary>
    public const int WallReach = 2048;

    /// <summary>Wetterleuchten so weit weg (Blöcke), und alle so viele Sekunden im Mittel eine Stelle, an der es blitzen könnte.</summary>
    private const double FlareNear = 450, FlareFar = 3400, FlareEvery = 0.9;

    private readonly byte[] _wallBytes = new byte[RainPanorama.Azimuths * RainPanorama.WallLayers * 8];
    private ImageTexture _wallTable = null!;
    private RainField? _field, _next;
    private float _tallest;
    private readonly Random _rng = new(41);
    private double _flareTimer = 1;
    private readonly (float Phi, float Far, double Age, float Seed)[] _flares = [(0, 1, 9, 0), (0, 1, 9, 0)];

    /// <summary>Es hat in dieser Entfernung (Blöcke) geblitzt, weit draußen; leise kommt der Donner nach.</summary>
    public event Action<float>? Flared;

    /// <summary>Wohin sich die Wolken häufen (x, z), Länge 0 bis 1 (<see cref="SkyController.FrontPull"/>).</summary>
    public Vector2 Pull { get; private set; }

    /// <summary>Für den Probelauf: so viele Blitze in der Ferne gab es, und jetzt einen in dieser Richtung.</summary>
    public int FlaresForTest { get; private set; }
    public void FlareForTest(double yaw, double far) => Flare(Math.Atan2(-Math.Sin(yaw), -Math.Cos(yaw)), far);

    /// <summary>Für den Probelauf: Feld, nach dem gerade gezeichnet wird.</summary>
    public RainField? FieldForTest => _field;

    private void ReadyWall()
    {
        using var empty = Image.CreateEmpty(RainPanorama.Azimuths, RainPanorama.WallLayers, false, Image.Format.Rgbah);
        _wallTable = ImageTexture.CreateFromImage(empty);
        _material.SetShaderParameter("wall_table", _wallTable);
        _material.SetShaderParameter("puffs", _puffs ??= Puffs());
        _material.SetShaderParameter("wall_middle", new Vector3((float)RainPanorama.WallMiddle(0), (float)RainPanorama.WallMiddle(1), (float)RainPanorama.WallMiddle(2)));
    }

    private void PackWall()
    {
        var half = MemoryMarshal.Cast<byte, Half>(_wallBytes.AsSpan());
        for (int i = 0; i < _shown.Wall.Length; i++) half[i] = (Half)_shown.Wall[i];
    }

    private void TakeWall()
    {
        _field = _next;
        using (var image = Image.CreateFromData(RainPanorama.Azimuths, RainPanorama.WallLayers, false, Image.Format.Rgbah, _wallBytes))
            _wallTable.Update(image);
        _tallest = 0;
        for (int i = 0; i < _shown.Wall.Length; i += 4) _tallest = Math.Max(_tallest, _shown.Wall[i]);
        Pull = new Vector2(_shown.Pull.X, _shown.Pull.Z);
    }

    /// <summary>Unter der eigenen Regendecke und im Nebel ist von der Wand nichts mehr zu sehen.</summary>
    private void ShowWall(SkyController sky, bool clouds)
    {
        float show = clouds && _tallest > 0.02f ? (1 - Mathf.SmoothStep(0.55f, 0.95f, sky.Overcast)) * (1 - Mathf.SmoothStep(0.15f, 0.5f, sky.Haze)) : 0;
        _material.SetShaderParameter("wall_show", show);
        var veil = sky.Veil;
        _material.SetShaderParameter("wall_light", Vec(veil.WallLight));
        _material.SetShaderParameter("wall_dark", Vec(veil.CloudDark));
        _material.SetShaderParameter("sun_flat", new Vector3(veil.Sun.X, veil.Sun.Y, veil.Sun.Z));
        float seen = 1 - Mathf.SmoothStep(0.2f, 0.6f, sky.Haze);
        _material.SetShaderParameter("flare_a", FlareNow(0, seen));
        _material.SetShaderParameter("flare_b", FlareNow(1, seen));
    }

    /// <summary>Richtung, Entfernung, Helligkeit und Zufallszahl eines Blitzes: zwei, drei Mal zuckt es, dann ist es dunkel.</summary>
    private Vector4 FlareNow(int i, float seen)
    {
        var f = _flares[i];
        if (f.Age > 0.75) return Vector4.Zero;
        double t = f.Age, second = 0.13 + 0.12 * f.Seed, third = 0.34 + 0.15 * f.Seed;
        double light = Math.Exp(-t * 16) + (t > second ? 0.8 * Math.Exp(-(t - second) * 13) : 0) + (t > third && f.Seed > 0.4 ? 0.6 * Math.Exp(-(t - third) * 9) : 0);
        return new Vector4(f.Phi, f.Far, (float)Math.Min(1, light) * seen, f.Seed);
    }

    private void StepFlares(double delta, Vector3 world, SkyController sky, bool clouds)
    {
        for (int i = 0; i < _flares.Length; i++) _flares[i].Age += delta;
        _flareTimer -= delta;
        if (_flareTimer > 0) return;
        _flareTimer = FlareEvery * (0.5 + _rng.NextDouble());
        if (_field is not { Any: true } field) return;
        double phi = _rng.NextDouble() * Math.Tau, far = FlareNear + (Math.Min(FlareFar, _far * 0.93) - FlareNear) * Math.Sqrt(_rng.NextDouble());
        if (far < FlareNear || !field.Storm(world.X + Math.Sin(phi) * far, world.Z + Math.Cos(phi) * far).Thunder) return;
        Flare(phi, far);
    }

    private void Flare(double phi, double far)
    {
        int i = _flares[0].Age > _flares[1].Age ? 0 : 1;
        _flares[i] = ((float)phi, (float)far, 0, (float)_rng.NextDouble());
        FlaresForTest++;
        if (far < StormNoise.ThunderReach) Flared?.Invoke((float)far);
    }

    private static ImageTexture? _puffs;

    /// <summary>
    /// Ein Stück Quellwolke, das sich nach allen Seiten fortsetzen lässt: weiche Hauben in vier Größen übereinander, dazu ihre Neigung (für das Licht) und
    /// ein grobes Rauschen für hohe und niedrige Türme. Einmal gerechnet, danach liest der Shader nur noch ab.
    /// </summary>
    private static ImageTexture Puffs()
    {
        const int size = PuffSize;
        const float sharp = 22; // je größer, desto deutlicher trennen sich die Hauben; darunter fließen sie ineinander
        var (bendX, bendY, rough) = (Clouded(5, 1, 4), Clouded(5, 20, 4), Clouded(6, 50, 5));
        var height = new float[size * size];
        foreach (var (cells, weight) in new[] { (5, 0.40f), (11, 0.28f), (23, 0.19f), (49, 0.12f) })
        {
            var points = new (float X, float Y, float R)[cells * cells];
            var rng = new Random(cells * 71);
            for (int i = 0; i < points.Length; i++) points[i] = ((float)rng.NextDouble(), (float)rng.NextDouble(), 0.75f + 0.5f * (float)rng.NextDouble());
            System.Threading.Tasks.Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    int at = y * size + x;
                    float px = ((x + 0.5f) / size + (bendX[at] - 0.5f) * 0.03f + 1) * cells, py = ((y + 0.5f) / size + (bendY[at] - 0.5f) * 0.03f + 1) * cells, sum = 1e-9f;
                    int cx = (int)px, cy = (int)py;
                    for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        var p = points[(cy + oy) % cells * cells + (cx + ox) % cells];
                        float dx = px - (cx + ox + p.X), dy = py - (cy + oy + p.Y);
                        sum += MathF.Exp(-sharp * (dx * dx + dy * dy) / (p.R * p.R));
                    }
                    height[at] += weight * Math.Clamp(1 + 1.1f * MathF.Log(sum) / sharp, 0, 1.4f);
                }
            });
        }
        float low = float.MaxValue, top = float.MinValue;
        for (int i = 0; i < height.Length; i++)
        {
            height[i] += 0.15f * (rough[i] - 0.5f);
            (low, top) = (Math.Min(low, height[i]), Math.Max(top, height[i]));
        }
        for (int i = 0; i < height.Length; i++) height[i] = (height[i] - low) / (top - low);
        var soft = Softened(height); // Wolken haben keine Kanten: das Licht folgt der weichen Form, von der feinen bleibt nur ein Hauch
        var coarse = Clouded(3, 13, 2);
        var bytes = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            static float Of(float[] h, int a, int b) => h[(b + size) % size * size + (a + size) % size];
            float gx = (Of(soft, x + 1, y) - Of(soft, x - 1, y)) * 16 + (Of(height, x + 1, y) - Of(height, x - 1, y)) * 2;
            float gy = (Of(soft, x, y + 1) - Of(soft, x, y - 1)) * 16 + (Of(height, x, y + 1) - Of(height, x, y - 1)) * 2;
            int o = (y * size + x) * 4;
            static byte Byte(float v) => (byte)Math.Clamp(v * 255 + 0.5f, 0, 255);
            (bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3]) = (Byte(soft[y * size + x]), Byte(gx * 0.25f + 0.5f), Byte(gy * 0.25f + 0.5f), Byte(coarse[y * size + x]));
        }
        using var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private const int PuffSize = 512;

    /// <summary>Kachelbares Rauschen 0 bis 1 in <paramref name="octaves"/> Stufen, die gröbste mit so vielen Feldern.</summary>
    private static float[] Clouded(int cells, int seed, int octaves)
    {
        var sum = new float[PuffSize * PuffSize];
        float weight = 1, total = 0;
        for (int o = 0; o < octaves; o++, cells *= 2, weight *= 0.5f)
        {
            var values = new float[cells * cells];
            var rng = new Random(seed + o);
            for (int i = 0; i < values.Length; i++) values[i] = (float)rng.NextDouble();
            float At(int a, int b) => values[b % cells * cells + a % cells];
            for (int y = 0; y < PuffSize; y++)
            for (int x = 0; x < PuffSize; x++)
            {
                float px = (float)x / PuffSize * cells, py = (float)y / PuffSize * cells;
                int cx = (int)px, cy = (int)py;
                float u = px - cx, v = py - cy;
                (u, v) = (u * u * (3 - 2 * u), v * v * (3 - 2 * v));
                sum[y * PuffSize + x] += weight * Mathf.Lerp(Mathf.Lerp(At(cx, cy), At(cx + 1, cy), u), Mathf.Lerp(At(cx, cy + 1), At(cx + 1, cy + 1), u), v);
            }
            total += weight;
        }
        for (int i = 0; i < sum.Length; i++) sum[i] /= total;
        return sum;
    }

    private static float[] Softened(float[] from)
    {
        const int reach = 12;
        const float width = 4;
        var weights = new float[2 * reach + 1];
        float total = 0;
        for (int i = -reach; i <= reach; i++) total += weights[i + reach] = MathF.Exp(-i * i / (2 * width * width));
        float[] Pass(float[] h, int stepX, int stepY)
        {
            var to = new float[h.Length];
            System.Threading.Tasks.Parallel.For(0, PuffSize, y =>
            {
                for (int x = 0; x < PuffSize; x++)
                {
                    float sum = 0;
                    for (int i = -reach; i <= reach; i++)
                        sum += weights[i + reach] * h[(y + i * stepY + PuffSize) % PuffSize * PuffSize + (x + i * stepX + PuffSize) % PuffSize];
                    to[y * PuffSize + x] = sum / total;
                }
            });
            return to;
        }
        return Pass(Pass(from, 1, 0), 0, 1);
    }

    private const string WallCode = """

        uniform sampler2D wall_table : filter_linear, repeat_enable; // Richtung gegen Schicht: Höhe, Entfernung, Gewitter, Schnee
        uniform vec3 wall_middle = vec3(0.14, 0.34, 0.72);
        uniform float wall_show = 0.0;
        uniform vec3 wall_light = vec3(0.8);
        uniform vec3 wall_dark = vec3(0.3);
        uniform vec3 sun_flat = vec3(0.0, 1.0, 0.0);
        uniform vec4 flare_a = vec4(0.0);  // Richtung, Entfernung, Helligkeit, Zufall
        uniform vec4 flare_b = vec4(0.0);

        uniform sampler2D puffs : filter_linear_mipmap, repeat_enable; // Quellwolken: Wölbung, Neigung (x, y), grobe Türme (FarRain.Puffs)

        vec4 wall_at(float phi, float slope, vec2 ahead, float reach) {
            vec4 sum = vec4(0.0); // mit der Deckung malgenommen, fern nach nah
            float turn = phi / TAU;
            // quer zum Blick, nach oben, auf den Betrachter zu: So steht die Sonne zur Wand
            vec3 sun = vec3(dot(sun_flat.xz, vec2(ahead.y, -ahead.x)), sun_flat.y, -dot(sun_flat.xz, ahead));
            for (int i = 2; i >= 0; i--) {
                vec4 w = textureLod(wall_table, vec2(turn + 0.5 / table_size.x, (float(i) + 0.5) / 3.0), 0.0);
                if (w.x < 0.03) continue;
                float far = w.y * far_s;
                float y = cam_world.y + slope * far;
                float high = mix(140.0, 820.0, smoothstep(0.05, 1.35, w.x)) * (i == 0 ? 0.6 : 1.0); // so hoch steht die Wolke über ihrer Unterkante
                if (y > base_y + high * 1.3 + 160.0 || y < base_y - 130.0) continue;
                // Das Muster hängt an der Richtung und der festen mittleren Entfernung der Schicht: So springt es nicht, wenn sich die Front bewegt.
                // Zwei Größen, die rundum verschieden oft passen: Darum fällt keine Wiederholung auf
                float middle = wall_middle[i] * far_s, size = 1100.0 + 500.0 * float(i);
                float around = max(2.0, floor(TAU * middle / size)), fine = around * 3.0 + 1.0;
                float rise = slope * middle / size - TIME * 0.0011 + float(i) * 0.37;
                float lod = max(0.0, log2(fwidth(slope) * middle / size * 512.0));
                vec4 big = textureLod(puffs, vec2(turn * around, -rise), lod);
                vec4 small = textureLod(puffs, vec2(turn * fine + 0.3, -rise * 3.2), lod + 1.65);
                float shape = big.r * 0.82 + small.r * 0.18;
                vec2 lean = (big.gb - 0.5) * 4.0 + (small.gb - 0.5) * 1.6;
                float hollow = big.r - textureLod(puffs, vec2(turn * around, -rise), lod + 5.5).r; // tief zwischen den Hauben ist es dunkel
                float crown = textureLod(puffs, vec2(turn * max(1.0, floor(around * 0.7)) + 0.17, float(i) * 0.31 + TIME * 0.0004), 2.0).a;
                float top = base_y + high * mix(0.66, 1.12, smoothstep(0.2, 0.8, crown));
                float edge = (top - y) / 230.0 + (shape - 0.6) * 3.6; // die großen Kuppeln geben den Umriss, nicht eine Linie
                float body = smoothstep(0.0, 0.42, edge) * smoothstep(base_y - 100.0, base_y + 60.0, y + (shape - 0.5) * 120.0);
                body *= smoothstep(0.03, 0.3, w.x) * smoothstep(far * 0.86, far * 0.97, reach);
                if (body < 0.004) continue;
                // Licht: Jede Quellung hat ihre Sonnen- und ihre Schattenseite, oben ist die Wolke hell, zum Fuß hin schiefergrau; gegen die Sonne leuchtet nur der Saum
                float toward = -lean.x * sun.x + lean.y * (sun.y * 0.8 + 0.2);
                float lit = clamp(0.5 + 0.5 * toward / sqrt(1.0 + toward * toward) + 0.12 * sun.z, 0.0, 1.0) * clamp(0.75 + 2.2 * hollow, 0.2, 1.25);
                float height = clamp((y - base_y) / (high * 1.05), 0.0, 1.0);
                float light = mix(0.02, 1.15, smoothstep(0.0, 0.9, height)) * lit + 0.12 * height;
                light += (1.0 - smoothstep(0.03, 0.4, edge)) * clamp(-sun.z, 0.0, 1.0) * 0.55 * height;
                light *= 1.0 - 0.3 * w.z;
                vec3 col = mix(wall_dark * mix(1.0, 0.82, w.z), wall_light, clamp(light, 0.0, 1.0));
                col = mix(col, haze_color, 0.55 * (1.0 - exp(-far / 4200.0)));
                float a = body * 0.97;
                sum = vec4(col * a, a) + sum * (1.0 - a);
            }
            if (sum.a < 0.004) return vec4(0.0);
            return vec4(sum.rgb / sum.a, sum.a * wall_show);
        }

        // Ein Blitz weit draußen: Er hellt die Wolke ringsum auf; manche fahren sichtbar zu Boden. Gibt Licht und Deckung zurück
        vec4 flare(vec4 f, float phi, float slope, float reach, float cover) {
            if (f.z <= 0.0) return vec4(0.0);
            float off = (fract((phi - f.x) / TAU + 0.5) - 0.5) * TAU * f.y; // Blöcke quer
            float y = cam_world.y + slope * f.y;
            float up = y - (base_y + 130.0);
            float size = 190.0 + 170.0 * f.w;
            // Das Licht sitzt zwischen den Quellungen: Was ihm zugewandt ist, leuchtet, die Fugen und Rückseiten bleiben dunkel, und der Rand ist ausgefranst
            vec4 folds = textureLod(puffs, vec2(off, -y) / 1000.0 + f.w, 1.0);
            vec4 fine = textureLod(puffs, vec2(off, -y) / 370.0 + f.w * 1.7, 1.5);
            float ring = length(vec2(off, up * mix(1.0, 1.5, step(up, 0.0)))) / size;
            vec2 toward = -vec2(off, -up) / max(1.0, length(vec2(off, up)));
            vec2 tilt = (folds.gb - 0.5) * 2.2 + (fine.gb - 0.5) * 1.2;
            float patchy = clamp(0.6 - dot(tilt, toward) * 0.8 * smoothstep(0.1, 0.6, ring), 0.06, 1.5) * mix(0.2, 1.15, smoothstep(0.35, 0.75, folds.r * 0.65 + fine.r * 0.35));
            ring *= 1.5 - folds.a;
            float seen = step(f.y * 0.9, reach);
            float shine = (0.75 * exp(-ring * ring * 1.6) + 0.35 * exp(-ring * 1.5)) * smoothstep(3.2, 1.6, ring) * patchy * f.z * seen;
            vec3 col = vec3(0.62, 0.7, 1.0) * shine * (0.08 + 0.46 * cover);
            float a = shine * 0.15;
            if (f.w > 0.45 && y < base_y + 30.0 && seen > 0.0) {
                float zig = (noise(vec2(y / 46.0, f.w * 91.0)) - 0.5) * 95.0 + (noise(vec2(y / 13.0, f.w * 37.0)) - 0.5) * 24.0;
                float wide = max(1.6, f.y * 0.0011);
                float bolt = smoothstep(wide * 1.6, wide * 0.4, abs(off - zig)) * f.z * smoothstep(0.25, 0.6, f.z);
                col += vec3(1.5, 1.6, 2.1) * bolt;
                a = max(a, bolt);
            }
            return vec4(col, a);
        }
        """;
}
