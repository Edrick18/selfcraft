using System;
using Godot;

namespace Selfcraft.Game.Ui;

/// <summary>Wie eine Karte aussieht: gezeichnet auf Pergament oder in den Farben der Welt.</summary>
public enum MapLook
{
    Parchment,
    Color,
}

/// <summary>
/// Das Gelände einer Karte. Ein Shader zeichnet beide Aussehen aus denselben Bildern (<see cref="MapSheets"/>): Papier, Küste, Schummerung und
/// Zeichen rechnet er in Bildpunkten, sie bleiben also in jedem Zoom gleich fein.
/// </summary>
public partial class MapSurface : Control
{
    private readonly MapSheets _sheets;
    private readonly ShaderMaterial _material;
    private MapView _view;
    private MapLook _look;
    private int _drawn = -1;

    /// <summary>Alle Muster des Shaders wiederholen sich spätestens nach so vielen Blöcken: Ein Sprung dahin ist nicht zu sehen.</summary>
    private const double Round = 65536;

    private static Shader? _shader;
    private static ImageTexture? _grain, _blank;

    public MapSurface(MapSheets sheets)
    {
        _sheets = sheets;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ShowBehindParent = true; // Zeichen und Marker malt das Feld darüber selbst
        TextureFilter = TextureFilterEnum.Nearest;
        Material = _material = new ShaderMaterial { Shader = _shader ??= new Shader { Code = Code } };
        _material.SetShaderParameter("grain", _grain ??= PaintGrain());
    }

    /// <summary>Diesen Ausschnitt zeigen. Zeichnet nur neu, wenn sich etwas geändert hat.</summary>
    public void Show(MapView view, MapLook look)
    {
        if (view == _view && look == _look && _drawn == _sheets.Version) return;
        (_view, _look, _drawn) = (view, look, _sheets.Version);
        _material.SetShaderParameter("look", (int)look);
        _material.SetShaderParameter("scale", (float)view.Scale);
        // Weltkoordinaten gehen in die Hunderttausende: Der Shader rechnet ab der nächsten runden Stelle, sonst zitterten feine Zeichen
        double x0 = Math.Floor(view.CenterX / Round) * Round, z0 = Math.Floor(view.CenterZ / Round) * Round;
        _material.SetShaderParameter("origin", new Vector2I((int)x0, (int)z0));
        _material.SetShaderParameter("center", new Vector2((float)(view.CenterX - x0), (float)(view.CenterZ - z0)));
        _material.SetShaderParameter("extent", view.Size);
        QueueRedraw();
    }

    public override void _Draw()
    {
        _blank ??= ImageTexture.CreateFromImage(Image.CreateEmpty(1, 1, false, Image.Format.Rgba8));
        DrawTextureRect(_blank, new Rect2(Vector2.Zero, Size), false, new Color(0, 0, 0));
        foreach (var piece in _sheets.Pieces(_view)) DrawTextureRectRegion(piece.Texture, piece.Target, piece.Region, new Color((piece.Level + 1) / 8f, 0, 0));
    }

    /// <summary>Rauschen für Papier und Striche, nahtlos aneinanderzulegen: weiche Flecken, Korn je Punkt, liegende Fasern, noch einmal weiche Flecken.</summary>
    private static ImageTexture PaintGrain()
    {
        const int n = 256;
        var px = new byte[n * n * 4];
        float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)((x & n - 1) * 374761393 + (y & n - 1) * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }
        float Soft(float x, float y, int cellsX, int cellsY, int seed)
        {
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
            float u = x - x0, v = y - y0;
            u = u * u * (3 - 2 * u);
            v = v * v * (3 - 2 * v);
            float V(int i, int j) => Hash(Mathf.PosMod(i, cellsX), Mathf.PosMod(j, cellsY), seed);
            return Mathf.Lerp(Mathf.Lerp(V(x0, y0), V(x0 + 1, y0), u), Mathf.Lerp(V(x0, y0 + 1), V(x0 + 1, y0 + 1), u), v);
        }
        float Cloud(int x, int y, int seed)
        {
            float sum = 0, weight = 0.5f;
            for (int cells = 4; cells <= 64; cells *= 2, weight /= 2) sum += weight * Soft(x * cells / (float)n, y * cells / (float)n, cells, cells, seed + cells);
            return sum / 0.97f;
        }
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int i = (y * n + x) * 4;
            px[i] = (byte)(Cloud(x, y, 1) * 255);
            px[i + 1] = (byte)(Hash(x, y, 2) * 255);
            px[i + 2] = (byte)((0.6f * Soft(x / 16f, y / 2f, n / 16, n / 2, 3) + 0.4f * Soft(x / 2f, y / 16f, n / 2, n / 16, 4)) * 255);
            px[i + 3] = (byte)(Cloud(x, y, 9) * 255);
        }
        return ImageTexture.CreateFromImage(Image.CreateFromData(n, n, false, Image.Format.Rgba8, px));
    }

    private const string Code = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform int look;                 // 0 Pergament, 1 Farben der Welt
        uniform float scale = 1.0;        // Bildpunkte je Block
        uniform ivec2 origin;             // runde Stelle der Welt, ab der alles gerechnet ist
        uniform vec2 center;              // Ort in der Mitte, ab dort
        uniform vec2 extent;              // Größe des Felds in Bildpunkten
        uniform sampler2D grain : filter_linear, repeat_enable;

        varying vec2 at;
        varying flat int level;           // Stufe des Bilds, -1: leeres Blatt

        const vec3 INK = vec3(0.20, 0.125, 0.065);
        const vec3 SUN = vec3(-0.532, -0.588, 0.609); // aus Nordwesten

        void vertex() {
            at = VERTEX;
            level = int(round(COLOR.r * 8.0)) - 1;
        }

        float hash(vec2 cell, uint seed) {
            uvec2 u = uvec2(ivec2(cell));
            uint h = u.x * 374761393u + u.y * 668265263u + seed * 1442695041u;
            h = (h ^ (h >> 13u)) * 1274126177u;
            return float((h ^ (h >> 16u)) & 65535u) / 65535.0;
        }

        // fester Zufall je Feld der Welt; cell zählt ab der runden Stelle, size ist die Kantenlänge in Blöcken
        float field_hash(vec2 cell, float size, uint seed) {
            return hash(cell + vec2(origin / int(size)), seed);
        }

        // size: Breite des Musters in Punkten, eine Zweierpotenz.
        // Rauschen, das an der Welt klebt und beim Zoomen gleich fein bleibt: zwei Stufen, weich ineinander übergehend
        vec4 cling(vec2 world, float size) {
            float o = -log2(scale), k = floor(o), f = o - k;
            vec2 p = world / (exp2(k) * size);
            return mix(texture(grain, p), texture(grain, p * 0.5), f);
        }

        vec3 paper(vec2 world, float tone) {
            vec4 wide = cling(world, 1024.0), near = cling(world, 256.0);
            float cloud = wide.r * 0.6 + near.a * 0.4;
            vec3 c = mix(vec3(0.760, 0.640, 0.430), vec3(0.905, 0.820, 0.635), smoothstep(0.25, 0.75, cloud));
            c *= 0.955 + 0.09 * near.b;
            c *= 0.985 + 0.03 * cling(world, 256.0).g;
            return c * tone;
        }

        void fragment() {
            vec2 world = center + (at - extent * 0.5) / scale;
            vec3 sheet = paper(world, look == 1 ? 0.80 : 0.94);
            vec3 col = sheet;
            if (level >= 0) {
                float blocks = exp2(float(level));            // Blöcke je Punkt des Bilds
                float px = scale * blocks;                    // Bildpunkte je Punkt des Bilds
                vec2 t = UV * vec2(576.0, 288.0);
                ivec2 own = ivec2(t);
                vec4 mine = texelFetch(TEXTURE, own, 0);
                int mineKind = int(mine.b * 255.0 + 0.5) >> 4;
                float mineHeight = mine.g * 255.0 + float(int(mine.b * 255.0 + 0.5) & 15) / 16.0;
                float mineCoast = texelFetch(TEXTURE, own + ivec2(288, 0), 0).a * 255.0;

                // Höhe, Steigung und Anteile weich aus 4 x 4 Punkten (kubische B-Splines)
                vec2 q = t - 0.5;
                ivec2 base = ivec2(floor(q));
                vec2 f = q - vec2(base), g = 1.0 - f, f2 = f * f, f3 = f2 * f;
                vec4 wx = vec4(g.x * g.x * g.x, 4.0 - 6.0 * f2.x + 3.0 * f3.x, 1.0 + 3.0 * f.x + 3.0 * f2.x - 3.0 * f3.x, f3.x) / 6.0;
                vec4 wy = vec4(g.y * g.y * g.y, 4.0 - 6.0 * f2.y + 3.0 * f3.y, 1.0 + 3.0 * f.y + 3.0 * f2.y - 3.0 * f3.y, f3.y) / 6.0;
                vec4 sx = vec4(-g.x * g.x, 3.0 * f2.x - 4.0 * f.x, -3.0 * f2.x + 2.0 * f.x + 1.0, f2.x) / 2.0;
                vec4 sy = vec4(-g.y * g.y, 3.0 * f2.y - 4.0 * f.y, -3.0 * f2.y + 2.0 * f.y + 1.0, f2.y) / 2.0;
                float height = 0.0, known = 0.0, edge = 0.0, coast = 0.0;
                float wood = 0.0, snow = 0.0, sand = 0.0, rock = 0.0, field = 0.0, built = 0.0;
                vec2 slope = vec2(0.0);
                for (int j = 0; j < 4; j++) {
                    for (int i = 0; i < 4; i++) {
                        ivec2 p = clamp(base + ivec2(i - 1, j - 1), ivec2(0), ivec2(287));
                        vec4 d = texelFetch(TEXTURE, p, 0);
                        int b = int(d.b * 255.0 + 0.5), kind = b >> 4;
                        float w = wx[i] * wy[j];
                        float h = kind == 0 ? mineHeight : d.g * 255.0 + float(b & 15) / 16.0;
                        height += w * h;
                        slope += vec2(sx[i] * wy[j], wx[i] * sy[j]) * h;
                        coast += w * (kind == 0 ? mineCoast : texelFetch(TEXTURE, p + ivec2(288, 0), 0).a * 255.0);
                        edge += w * d.a;
                        if (kind != 0) known += w;
                        if (kind == 3 || kind == 4) wood += w;
                        else if (kind == 5) snow += w;
                        else if (kind == 6) sand += w;
                        else if (kind == 7) rock += w;
                        else if (kind == 8) field += w;
                        else if (kind == 9) built += w;
                    }
                }
                float shore = (coast - 128.0) / 8.0 * px;     // Bildpunkte bis zur Küste, auf dem Wasser negativ
                float land = smoothstep(-0.7, 0.7, shore);
                slope /= blocks;                              // Blöcke je Block
                float steep = exp2(float(level) * 0.5);       // grobe Bilder glätten die Hänge, dafür hier kräftiger
                vec3 n = normalize(vec3(-slope * steep, 0.9));
                float lit = dot(n, SUN) / 0.609 - 1.0;      // 0 = eben

                if (look == 1) {
                    // Farben der Welt: Punkte mit scharfer, aber geglätteter Kante
                    vec2 sharp = clamp((f - 0.5) * max(px, 1.0) + 0.5, 0.0, 1.0);
                    vec4 sum = vec4(0.0);
                    for (int i = 0; i < 4; i++) {
                        ivec2 o = ivec2(i & 1, i >> 1), p = clamp(base + o, ivec2(0), ivec2(287));
                        if ((int(texelFetch(TEXTURE, p, 0).b * 255.0 + 0.5) >> 4) == 0) continue;
                        float w = (o.x == 1 ? sharp.x : 1.0 - sharp.x) * (o.y == 1 ? sharp.y : 1.0 - sharp.y);
                        sum += vec4(texelFetch(TEXTURE, p + ivec2(288, 0), 0).rgb, 1.0) * w;
                    }
                    vec3 c = sum.rgb / max(sum.a, 0.001);
                    c *= 1.0 + land * clamp(lit * 0.75, -0.45, 0.35);
                    // Helles Gestein an der Sonnenseite läuft sanft aus, statt weiß zu überstrahlen
                    float most = max(c.r, max(c.g, c.b));
                    if (most > 0.78) c *= (0.96 - 0.18 * exp((0.78 - most) / 0.18)) / most;
                    c = mix(c, c * 0.62, 0.55 * (1.0 - smoothstep(0.4, 1.7, abs(shore))));
                    c = mix(c, vec3(0.80, 0.88, 0.86), 0.20 * (1.0 - land) * (1.0 - smoothstep(1.5, 6.0, -shore)));
                    col = c;
                } else {
                    vec3 clean = paper(world, 1.03);
                    vec4 near = cling(world, 256.0);
                    // Land: Höhe als leichter Ton, Schummerung in Sepia
                    vec3 ground = mix(clean, clean * vec3(0.93, 0.83, 0.68), smoothstep(112.0, 175.0, height));
                    ground = mix(ground, ground * vec3(0.86, 0.88, 0.68), 0.75 * wood);
                    ground = mix(ground, ground * vec3(0.90, 0.88, 0.86), 0.6 * rock);
                    ground = mix(ground, vec3(0.955, 0.945, 0.900), 0.72 * snow);
                    ground = mix(ground, ground * vec3(1.04, 1.01, 0.86), sand);
                    ground = mix(ground, vec3(0.40, 0.25, 0.13), clamp(-lit * 0.62, 0.0, 0.58));
                    ground = mix(ground, vec3(1.0, 0.965, 0.86), clamp(lit * 0.55, 0.0, 0.34));

                    // Schraffen: Rauschen, den Hang hinab verschmiert, ergibt Striche in Fallrichtung
                    float rise = length(slope) * steep;
                    float hang = smoothstep(0.28, 0.85, rise);
                    if (hang > 0.01) {
                        vec2 down = slope / max(length(slope), 0.0001) * 1.6 / 256.0;
                        vec2 p = world / (exp2(floor(-log2(scale))) * 2.0 * 256.0);
                        float streak = 0.0;
                        for (int k = -4; k <= 4; k++) streak += texture(grain, p + down * float(k)).g;
                        streak = (streak / 9.0 - 0.5) * 3.2 + 0.5;
                        float dark = clamp(0.5 - lit * 0.7, 0.0, 1.0);
                        float ink = smoothstep(0.68 - 0.30 * dark, 0.92 - 0.30 * dark, streak);
                        ground = mix(ground, INK, ink * hang * (0.22 + 0.42 * dark) * (1.0 - 0.45 * snow));
                    }

                    // feine Höhenlinien
                    float every = level <= 1 ? 8.0 : level == 2 ? 16.0 : 32.0;
                    float perPixel = length(slope) * blocks / px;
                    float off = abs(mod(height - 0.5 + every * 0.5, every) - every * 0.5) / max(perPixel, 0.0005);
                    ground = mix(ground, INK, 0.20 * (1.0 - smoothstep(0.3, 1.1, off)));

                    // Sand getüpfelt, Äcker mit Furchen
                    float fine = exp2(ceil(-log2(scale)));
                    vec2 grid = world / (fine * 4.0);
                    vec2 spot = floor(grid) + 0.25 + 0.5 * vec2(hash(floor(grid), 5u), hash(floor(grid), 6u));
                    ground = mix(ground, INK, 0.42 * smoothstep(0.55, 0.9, sand) * (1.0 - smoothstep(0.10, 0.22, distance(grid, spot))) * step(0.35, hash(floor(grid), 7u)));
                    float furrow = abs(fract((world.x + world.y) / (fine * 4.0)) - 0.5);
                    ground = mix(ground, vec3(0.42, 0.27, 0.12), 0.5 * smoothstep(0.35, 0.6, field) * (1.0 - smoothstep(0.08, 0.2, furrow)));

                    // Wasser: gedämpftes Blaugrau, zum Ufer hin dunkler, mit Wellenlinien längs der Küste
                    float out_ = max(-shore, 0.0);
                    vec3 sea = mix(clean, vec3(0.545, 0.600, 0.540), 0.50);
                    sea = mix(sea, vec3(0.350, 0.400, 0.370), 0.42 * exp(-out_ / 9.0));
                    float reach = 16.0 * px;                  // weiter reicht der gemerkte Abstand nicht
                    for (int k = 1; k <= 3; k++) {
                        float ring = 4.5 * float(k) + float(k * k) * 0.6 + (near.r - 0.5) * 3.0;
                        float show = (0.42 - 0.10 * float(k)) * (1.0 - smoothstep(0.35, 1.1, abs(out_ - ring))) * step(ring + 2.0, reach);
                        sea = mix(sea, vec3(0.22, 0.24, 0.20), show * smoothstep(0.30, 0.55, near.a + 0.12));
                    }
                    col = mix(sea, ground, land);
                    float width = 0.55 + 0.5 * near.a;
                    col = mix(col, INK, 0.88 * (1.0 - smoothstep(width, width + 0.95, abs(shore))));

                    // Bäume als kleine Zeichen, das südliche vor dem nördlichen
                    float cell = max(exp2(ceil(log2(8.0 / scale))), 4.0), big = cell * scale;
                    float aa = 0.8 / big;
                    vec2 here = floor(world / cell);
                    for (int j = 0; j < 2; j++) {
                        for (int i = -1; i <= 1; i++) {
                            vec2 c = here + vec2(float(i), float(j));
                            if (field_hash(c, cell, 4u) < 0.10) continue;
                            vec2 foot = c + vec2(0.24 + 0.52 * field_hash(c, cell, 1u), 0.50 + 0.40 * field_hash(c, cell, 2u));
                            vec2 d = world / cell - foot;
                            if (abs(d.x) > 0.48 || d.y > 0.10 || d.y < -1.02) continue;
                            vec2 there = t + (foot * cell - world) / blocks;
                            if (there.x < 0.0 || there.y < 0.0 || there.x >= 288.0 || there.y >= 288.0) continue;
                            int kind = int(texelFetch(TEXTURE, ivec2(there), 0).b * 255.0 + 0.5) >> 4;
                            if (kind != 3 && kind != 4) continue;
                            float size = 0.82 + 0.25 * field_hash(c, cell, 3u);
                            d /= size;
                            float e = aa / size;
                            col = mix(col, INK, 0.20 * (1.0 - smoothstep(0.6, 1.0, length((d - vec2(0.12, 0.0)) / vec2(0.34, 0.09)))));
                            float trunk = max(abs(d.x) - 0.045, max(d.y, -0.4 - d.y));
                            col = mix(col, INK, 0.85 * (1.0 - smoothstep(-e, e, trunk)));
                            float body;
                            vec3 fill;
                            if (kind == 3) {
                                vec2 o = d - vec2(0.0, -0.56);
                                float a = atan(o.y, o.x);
                                body = length(o * vec2(0.96, 1.05)) - 0.32 - 0.022 * sin(a * 6.0 + 6.28 * field_hash(c, cell, 8u));
                                fill = mix(vec3(0.735, 0.690, 0.440), vec3(0.480, 0.430, 0.225), smoothstep(-0.28, 0.34, o.x * 0.7 + o.y * 0.7));
                            } else {
                                float y = (d.y + 0.98) / 0.80;     // 0 Spitze, 1 unterer Rand
                                float tier = 0.30 * y - 0.05 * fract(y * 2.6) + 0.02;
                                body = max((abs(d.x) - tier) * 0.93, max(y - 1.0, -y) * 0.80);
                                fill = mix(vec3(0.600, 0.595, 0.400), vec3(0.350, 0.350, 0.205), smoothstep(-0.05, 0.10, d.x));
                            }
                            col = mix(col, fill, 0.92 * (1.0 - smoothstep(-e, e, body)));
                            col = mix(col, INK, 0.80 * (1.0 - smoothstep(0.35 * e, 1.7 * e, abs(body + 0.5 * e))));
                        }
                    }

                    // Gebautes in dunkler Tinte, deutlich auch wenn es klein ist
                    float house = smoothstep(0.24, 0.36, built);
                    col = mix(col, vec3(0.52, 0.255, 0.150) * (1.0 + clamp(lit, -0.3, 0.3)), house * 0.95);
                    col = mix(col, INK, 0.9 * house * (1.0 - smoothstep(0.36, 0.60, built)));
                }

                // Rand des Erkundeten: läuft unregelmäßig ins leere Blatt aus
                float far = edge * 255.0 / 16.0 * px;
                float ragged = cling(world, 256.0).r + 0.5 * cling(world, 128.0).a;
                float shown = mineKind == 0 && known < 0.02 ? 0.0 : smoothstep(0.0, 9.0, far - 1.0 - 9.0 * (ragged - 0.45));
                shown *= smoothstep(0.35, 0.7, known);
                col = mix(sheet, col, shown);
                if (look == 1) col = mix(col, sheet * 0.55, 0.5 * shown * (1.0 - shown) * 4.0 * 0.5);
                else col = mix(col, INK, 0.10 * shown * (1.0 - shown) * 4.0);
            }
            // zum Rand des Felds hin etwas dunkler, wie eingelegt
            vec2 border = min(at, extent - at);
            float room = min(46.0, 0.12 * min(extent.x, extent.y));
            float inset = min(smoothstep(0.0, room, border.x), smoothstep(0.0, room, border.y));
            col *= mix(0.76, 1.0, inset);
            COLOR = vec4(col, 1.0);
        }
        """;
}
