using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Time;

namespace Selfcraft.Game.World;

/// <summary>
/// Regen und Schnee, die man von weitem sieht: breite graublaue Vorhänge, dunkler als der Himmel dahinter (Schnee heller, mit
/// Fallstreifen), von den Tropfen um die Kamera bis ins Fernland, darüber dunkle Regenwolken. Wo es weit weg regnet, rechnet das Spiel aus der Klimakarte des Servers (<see cref="RainField"/>)
/// wie der Server selbst; wer hinläuft, wird dort nass. Keine Teilchen: Ein Viereck über dem Bild liest je Bildpunkt aus einer selten
/// gerechneten Tabelle (<see cref="RainPanorama"/>), wie viel Regen bis zum Gelände dahinter vor dem Auge liegt.
/// </summary>
public sealed partial class FarRain : MeshInstance3D
{
    /// <summary>Unterkante und Oberkante der Regenwolken (Welthöhe): über den höchsten Bergen (vorläufig von Claude).</summary>
    public const float CloudBase = 350, CloudTop = 440;

    /// <summary>So oft (s) wird die Tabelle neu gerechnet, dazwischen auch, wenn der Spieler so weit (Blöcke) weiter ist.</summary>
    private const double Every = 0.5, Moved = 24;

    /// <summary>So schnell (Blöcke je Sekunde bei Wind 1) ziehen die Fäden des Regens.</summary>
    private const float DriftSpeed = 3;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = Code }, RenderPriority = 1 };
    private readonly RainPanorama _shown = new(), _fresh = new();
    private readonly byte[] _bytes = new byte[RainPanorama.Azimuths * RainPanorama.Rings * 8]; // vier halbe Zahlen je Feld
    private float _far, _strongest, _snow; // von der gezeigten Tabelle: Weite, stärkste Trübung, Anteil Schnee
    private ImageTexture _table = null!;
    private Task? _job;
    private double _timer;
    private (double X, double Z) _builtAt, _shownAt;
    private object? _builtMap;
    private (bool Natural, WeatherForce Force, double Far, double Spell) _builtFor;
    private bool _nothing = true;
    private Vector2 _drift;

    public FarRain(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

    /// <summary>Für den Probelauf: nicht zeichnen (zum Messen), alles andere wie sonst.</summary>
    public bool HiddenForTest { get; set; }

    /// <summary>Für den Probelauf: die Tabelle, die gerade zu sehen ist.</summary>
    public RainPanorama PanoramaForTest => _shown;

    /// <summary>Für den Probelauf: längste Rechnung einer Tabelle (ms, im Hintergrund) und längstes Hochladen (ms, auf dem Spiel-Thread).</summary>
    public double BuildForTest { get; private set; }
    public double UploadForTest { get; private set; }

    /// <summary>Für den Probelauf: Die Tabelle zeigt den heutigen Stand.</summary>
    public bool ReadyForTest => _job is null && !_nothing;

    /// <summary>Für den Probelauf: sofort neu rechnen und ohne Überblenden übernehmen.</summary>
    public void AgainForTest() => (_timer, _nothing) = (0, true);

    public override void _Ready()
    {
        Mesh = new QuadMesh { Size = Vector2.One };
        MaterialOverride = _material;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(new Vector3(-1e5f, -1e5f, -1e5f), new Vector3(2e5f, 2e5f, 2e5f));
        using var empty = Image.CreateEmpty(RainPanorama.Azimuths, RainPanorama.Rings, false, Image.Format.Rgbah);
        _table = ImageTexture.CreateFromImage(empty);
        _material.SetShaderParameter("rain_table", _table);
        _material.SetShaderParameter("table_size", new Vector2(RainPanorama.Azimuths, RainPanorama.Rings));
        _material.SetShaderParameter("near_s", (float)RainPanorama.Near);
        ReadyWall(); // FarRain.Storm.cs
        ReadyDust(); // FarRain.Dust.cs
        _material.SetShaderParameter("base_y", CloudBase);
        _material.SetShaderParameter("top_y", CloudTop);
        Visible = false;
    }

    /// <summary>
    /// Einmal je Bild. <paramref name="sky"/>: Farben des Himmels, wie weit man gerade sieht und wie viel als Schnee fällt.
    /// <paramref name="reach"/>: so weit reicht das Fernland (0: aus, dann nichts). <paramref name="clouds"/>: Wolken sind eingeschaltet
    /// (sonst keine Regenwolken über den Schleiern). <paramref name="open"/>: Der Himmel ist zu sehen, man steckt nicht tief in einer Höhle.
    /// </summary>
    public void Step(double delta, Vector3 camera, SkyController sky, int reach, bool underwater, bool clouds, bool open)
    {
        var o = _renderer.Origin;
        var world = camera + new Vector3(o.X, o.Y, o.Z);
        // Ohne natürliches oder erzwungenes Wetter fällt nirgends etwas, dann braucht es auch keine Karte
        bool possible = _client.ForcedWeather is WeatherForce.Rain or WeatherForce.Storm or WeatherForce.Hail
            || _client.NaturalWeather && _client.ForcedWeather == WeatherForce.None;
        if (!possible) reach = 0;
        else if (reach <= 0 && clouds && open) reach = WallReach; // ohne Fernland sieht man die Front am Himmel trotzdem kommen
        if (reach > 0) _client.WishClimateMap(reach, world.X, world.Z);
        var (dx, dz) = _client.Wind.Toward;
        _drift += new Vector2((float)dx, (float)dz) * (float)(DriftSpeed * _client.Wind.Strength * Math.Min(delta, 0.1));
        _drift = new Vector2(_drift.X % 30000, _drift.Y % 30000);

        var map = _client.ClimateMap;
        if (reach <= 0 || map is null)
        {
            (Visible, _nothing) = (false, true);
            _field = null;
            return;
        }
        double far = Math.Max(reach, 256);
        StepFlares(delta, world, sky, clouds);
        _timer -= delta;
        if (_job is { IsCompleted: true }) Take();
        if (_job is null && _client.WeatherField is { } weather)
        {
            var now = (_client.NaturalWeather, _client.ForcedWeather, far, _client.WeatherSpell);
            double moved = Math.Max(Math.Abs(world.X - _builtAt.X), Math.Abs(world.Z - _builtAt.Z));
            if (_nothing || _timer <= 0 || moved > Moved || !ReferenceEquals(map, _builtMap) || now != _builtFor)
                Start(map, weather, world.X, world.Z, far, sky.SightEnd);
        }

        Visible = !underwater && !HiddenForTest && !_nothing && (_strongest > 0 || _dustiest > 0.02f);
        if (!Visible) return;
        var wind = _client.Wind;
        // Regen fällt schräg mit dem Wind, Schnee noch schräger (auch bei Flaute etwas, sonst stehen die Streifen wie Stäbe)
        float lean = Mathf.Max(0.35f, (float)wind.Strength) * Mathf.Lerp(0.28f, 0.6f, _snow);
        _material.SetShaderParameter("slant", new Vector2((float)dx, (float)dz) * lean);
        _material.SetShaderParameter("cam_world", world);
        _material.SetShaderParameter("drift", _drift);
        _material.SetShaderParameter("far_s", _far);
        _material.SetShaderParameter("clouds", clouds ? 1f : 0f);
        var veil = sky.Veil;
        _material.SetShaderParameter("rain_color", Vec(veil.Rain));
        _material.SetShaderParameter("snow_color", Vec(veil.Snow));
        _material.SetShaderParameter("cloud_dark", Vec(veil.CloudDark));
        _material.SetShaderParameter("cloud_light", Vec(veil.CloudLight));
        _material.SetShaderParameter("haze_color", Vec(veil.Haze));
        ShowWall(sky, clouds);
        ShowDust(sky);
    }

    private static Vector3 Vec(Color c) => new(c.R, c.G, c.B);

    private void Start(Selfcraft.Core.World.ClimateMap map, WeatherField weather, double x, double z, double far, double sight)
    {
        var now = _client.Calendar;
        // Die Uhr läuft auf dem Spiel-Thread weiter, die Rechnung bekommt ihren eigenen Stand
        var calendar = new GameCalendar(now.DayLengthMinutes, now.DaysPerMonth) { TotalDays = now.TotalDays, Seasons = now.Seasons, HeldMonth = now.HeldMonth };
        bool seasons = _client.Rules.Seasons, harsh = _client.Rules.HarshWinters, natural = _client.NaturalWeather;
        var force = _client.ForcedWeather;
        double spell = _client.WeatherSpell;
        var drift = _drift;
        // Nach einem Sprung oder beim ersten Mal sofort, sonst gleitend: Wetterlage und Standort ändern sich langsam
        // Auch bei anderer Weite: Dann liegen die Ringe der Tabelle anders, ineinander blenden ginge nicht
        bool jumped = _nothing || Math.Max(Math.Abs(x - _shownAt.X), Math.Abs(z - _shownAt.Z)) > 200 || Math.Abs(far - _far) > 1;
        (_builtAt, _builtMap, _builtFor, _timer) = ((x, z), map, (natural, force, far, spell), Every);
        // Alles Rechnen im Hintergrund; das Spiel lädt danach nur noch hoch (die Tabelle wird so lange nicht gelesen, _job ist gesetzt)
        _job = Task.Run(() =>
        {
            ulong from = Time.GetTicksUsec();
            var field = RainField.Of(map, weather, calendar, seasons, harsh, natural, force, spell);
            _next = field;
            _fresh.Build(field, x, z, far, sight, drift.X, drift.Y);
            _shown.Toward(_fresh, jumped ? 1 : 0.4f);
            var half = MemoryMarshal.Cast<byte, Half>(_bytes.AsSpan());
            for (int i = 0; i < _shown.Values.Length; i++) half[i] = (Half)_shown.Values[i];
            PackWall();
            BuildDust(field, x, z, far, jumped ? 1 : 0.4f);
            BuildForTest = Math.Max(BuildForTest, (Time.GetTicksUsec() - from) / 1000.0);
        });
    }

    private void Take()
    {
        var job = _job!;
        _job = null;
        if (job.IsFaulted)
        {
            GD.PushError($"Regen in der Ferne ging nicht: {job.Exception!.GetBaseException().Message}");
            return;
        }
        ulong from = Time.GetTicksUsec();
        (_shownAt, _nothing, _far, _strongest, _snow) = (_builtAt, false, (float)_shown.Far, _shown.Strongest, _shown.SnowShare);
        using (var image = Image.CreateFromData(RainPanorama.Azimuths, RainPanorama.Rings, false, Image.Format.Rgbah, _bytes))
            _table.Update(image);
        TakeWall();
        TakeDust();
        UploadForTest = Math.Max(UploadForTest, (Time.GetTicksUsec() - from) / 1000.0);
    }

    private const string Code = Head + WallCode + DustCode + Body;

    private const string Head = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

        uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
        uniform sampler2D rain_table : filter_linear, repeat_enable; // Richtung (waagerecht, rundum) gegen Entfernung (senkrecht)
        uniform vec2 table_size = vec2(256.0, 64.0);
        uniform float near_s = 24.0;
        uniform float far_s = 4096.0;
        uniform float base_y = 350.0;
        uniform float top_y = 440.0;
        uniform vec3 cam_world = vec3(0.0);
        uniform vec2 slant = vec2(0.0);
        uniform vec2 drift = vec2(0.0);
        uniform float clouds = 1.0;
        uniform vec3 rain_color = vec3(0.4, 0.45, 0.54);
        uniform vec3 snow_color = vec3(0.8, 0.85, 0.9);
        uniform vec3 cloud_dark = vec3(0.35, 0.39, 0.47);
        uniform vec3 cloud_light = vec3(0.65, 0.68, 0.75);
        uniform vec3 haze_color = vec3(0.6, 0.74, 0.9);

        void vertex() {
            POSITION = vec4(VERTEX.xy * 2.0, 1.0, 1.0);
        }

        // Rauschen, das sich waagerecht nach period Zellen wiederholt: So entsteht rundum keine Naht
        float hash2(vec2 p) {
            vec3 p3 = fract(vec3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return fract((p3.x + p3.y) * p3.z);
        }

        float noise_round(vec2 p, float period) {
            vec2 i = floor(p), f = fract(p);
            vec2 u = f * f * (3.0 - 2.0 * f);
            float a = mod(i.x, period), b = mod(i.x + 1.0, period);
            return mix(mix(hash2(vec2(a, i.y)), hash2(vec2(b, i.y)), u.x), mix(hash2(vec2(a, i.y + 1.0)), hash2(vec2(b, i.y + 1.0)), u.x), u.y);
        }

        float noise(vec2 p) { return noise_round(p, 4096.0); }

        // Aufsummiert bis zur waagerechten Entfernung s (Ringe gleichmäßig im Verhältnis)
        vec4 sum_to(float u, float s) {
            if (s <= near_s) return vec4(0.0);
            float v = min(log(s / near_s) / log(far_s / near_s), 1.0);
            return textureLod(rain_table, vec2(u, (v * (table_size.y - 1.0) + 0.5) / table_size.y), 0.0);
        }

        // Stück des Blicks (waagerechte Entfernung), das unter der Höhe y liegt, höchstens bis reach
        vec2 under_height(float y, float slope, float reach) {
            float h = y - cam_world.y;
            if (abs(slope) < 1e-4) return h > 0.0 ? vec2(0.0, reach) : vec2(0.0);
            float s = h / slope;
            return slope > 0.0 ? vec2(0.0, clamp(s, 0.0, reach)) : vec2(clamp(s, 0.0, reach), reach);
        }

        vec4 along(float u, vec2 part) {
            return part.y > part.x ? sum_to(u, part.y) - sum_to(u, part.x) : vec4(0.0);
        }


        """;

    private const string Body = """
        void fragment() {
            vec4 p = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, 0.5, 1.0);
            vec3 ray = mat3(INV_VIEW_MATRIX) * (p.xyz / p.w);
            float flat_len = length(ray.xz);
            if (flat_len < 1e-4) discard;
            float slope = ray.y / flat_len;
            vec2 ahead = ray.xz / flat_len;
            float phi = atan(ahead.x, ahead.y);
            // schräg im Wind: In der Höhe steht der Faden dort, wo er am Boden weiter in Windrichtung ankommt
            float turn = phi + dot(slant, vec2(ahead.y, -ahead.x)) * clamp(slope, 0.0, 0.8);
            float u = turn / TAU + 0.5 / table_size.x;
            vec4 all = sum_to(u, far_s);
            bool wall = clouds > 0.0 && wall_show > 0.0 && slope > -0.02;
            bool sandy = dust_show > 0.0 && slope < 3.0;
            if (!wall && !sandy && all.x + all.w * clouds < 0.004) discard; // in diese Richtung regnet es nicht

            // Vorhänge: breite, zusammenhängende Bahnen dichten Regens mit weichen Rändern, dazwischen klarer Himmel, dort, wo er in dieser
            // Richtung im Mittel fällt. Die Stelle hängt nur an der Richtung: So stehen sie aufrecht (im Wind schräg), ziehen mit und
            // verschieben sich beim Laufen gegeneinander
            float there = all.x > 1e-4 ? all.y / all.x * far_s : far_s * 0.5;
            vec2 spot = cam_world.xz + ahead * there - drift;
            float bands = noise(spot / 700.0) * 0.5 + noise(spot / 300.0 + 17.0) * 0.2 + noise_round(vec2(turn / TAU * 20.0, TIME * 0.02), 20.0) * 0.3;
            float dense = smoothstep(0.34, 0.66, bands);
            float curtain = mix(0.06, 1.5, dense);

            float z = textureLod(depth_tex, SCREEN_UV, 0.0).r;
            float reach = 1e7;
            if (z > 1e-6) {
                vec4 g = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
                reach = length((mat3(INV_VIEW_MATRIX) * (g.xyz / g.w)).xz);
            }

            // Vorhang bis unter die Wolken, die Oberkante weich
            vec4 r = 0.5 * (along(u, under_height(base_y - 30.0, slope, reach)) + along(u, under_height(base_y + 30.0, slope, reach)));
            float snow = all.x > 1e-4 ? clamp(all.z / all.x, 0.0, 1.0) : 0.0;
            float alpha_rain = 0.0;
            vec3 col_rain = rain_color;
            if (r.x > 1e-4) {
                float mean = r.y / r.x * far_s;
                float thick = (1.0 - exp(-r.x * curtain * mix(1.7, 1.45, snow))) * 0.9;
                // Höhe im Vorhang: 0 am Boden, 1 an der Wolke
                float height = clamp((cam_world.y + mean * slope - 120.0) / (base_y - 120.0), 0.0, 1.0);
                // Streifen nur im Vorhang (sie ändern, was da ist, und fügen nichts hinzu). Regen: fein, unregelmäßig, schnell
                float a = turn + slope * 0.09;
                float lines = noise_round(vec2(a / TAU * 940.0, slope * 9.0 + TIME * 1.1), 940.0) * 0.65
                    + noise_round(vec2(a / TAU * 370.0, slope * 5.0 + TIME * 0.7), 370.0) * 0.35 - 0.5;
                // Schnee: Fallstreifen, die unten im Wind zurückbleiben (gebogen), an der Wolke dicht sind und nach unten ausdünnen
                float lag = (1.0 - height) * (1.0 - height) * clamp(dot(slant, vec2(ahead.y, -ahead.x)) * 6.0, -1.0, 1.0) * 0.08;
                float b = turn + slope * 0.2 - lag;
                float fall = smoothstep(0.24, 0.76, noise_round(vec2(b / TAU * 150.0, height * 2.2 + TIME * 0.07), 150.0) * 0.6
                    + noise_round(vec2(b / TAU * 410.0, height * 3.5 + TIME * 0.13), 410.0) * 0.4) - 0.5;
                float rain_part = thick * (1.0 + 0.24 * lines);
                float snow_part = thick * (1.0 + 1.36 * fall) * mix(0.45, 1.12, smoothstep(0.05, 0.8, height));
                alpha_rain = min(mix(rain_part, snow_part, snow), 0.92);
                col_rain = mix(rain_color * (1.0 - 0.12 * lines), snow_color * (1.0 + 0.17 * fall), snow);
                // unter der Wolke am dunkelsten, zum Boden hin lichter; weit weg geht er in den Dunst, bleibt aber dunkler als der
                col_rain *= mix(1.14, 0.86, height);
                float far_haze = smoothstep(0.1, 0.95, mean / far_s);
                col_rain = mix(col_rain, haze_color, (0.02 + 0.26 * far_haze) * mix(1.0, 0.5, snow));
                alpha_rain *= mix(1.0, 0.85, far_haze);
            }

            // Regenwolke darüber: deutlich dunkler als der Himmel, aufgerissen und bauschig, über den Vorhängen am dunkelsten
            float alpha_cloud = 0.0;
            vec3 col_cloud = cloud_dark;
            if (clouds > 0.0 && slope > 0.0 && all.w > 1e-3) {
                vec4 c = along(u, under_height(top_y, slope, reach)) - along(u, under_height(base_y, slope, reach));
                if (c.w > 1e-3) {
                    float s_mid = clamp(((base_y + top_y) * 0.5 - cam_world.y) / slope, 0.0, far_s);
                    vec2 at = (cam_world.xz + ahead * s_mid - drift) / 230.0;
                    float lump = noise(at) * 0.62 + noise(at * 2.7 + 31.0) * 0.26 + noise(at * 6.3 + 7.0) * 0.12;
                    float puff = smoothstep(0.26, 0.62, lump);
                    alpha_cloud = (1.0 - exp(-c.w * puff * mix(2.2, 3.4, dense))) * 0.92;
                    col_cloud = mix(cloud_dark, cloud_light, smoothstep(0.6, 0.9, lump));
                    col_cloud = mix(col_cloud, snow_color * 0.85, snow * 0.6);
                    col_cloud *= mix(1.18, 0.86, dense);
                    col_cloud = mix(col_cloud, haze_color, 0.45 * smoothstep(0.2, 0.95, s_mid / far_s));
                }
            }

            // Dahinter türmt sich die Wolkenwand der Front, ganz hinten
            vec4 tower = wall ? wall_at(phi, slope, ahead, reach) : vec4(0.0);
            vec4 sand = sandy ? dust_at(phi, slope, ahead, reach) : vec4(0.0); // die Sandwand steht vor allem anderen
            float alpha = 1.0 - (1.0 - alpha_rain) * (1.0 - alpha_cloud) * (1.0 - tower.a) * (1.0 - sand.a);
            if (alpha < 0.004 && flare_a.z + flare_b.z <= 0.0) discard;
            vec3 col = col_rain * alpha_rain + (col_cloud * alpha_cloud + tower.rgb * tower.a * (1.0 - alpha_cloud)) * (1.0 - alpha_rain);
            col = sand.rgb * sand.a + col * (1.0 - sand.a);
            // Wetterleuchten hellt Wolken und Schleier von innen auf
            if (flare_a.z + flare_b.z > 0.0) {
                vec4 lit = flare(flare_a, phi, slope, reach, alpha) + flare(flare_b, phi, slope, reach, alpha);
                col += lit.rgb;
                alpha = max(alpha, min(lit.a, 1.0));
                if (alpha < 0.004) discard;
            }
            col /= max(alpha, 1e-3);
            ALBEDO = col;
            ALPHA = alpha;
        }
        """;
}
