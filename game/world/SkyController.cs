using System;
using Godot;
using Selfcraft.Core.Time;

namespace Selfcraft.Game.World;

/// <summary>
/// Himmel, Sonne, Mond und Nebel nach der Tageszeit. Gibt die Tageshelligkeit an die Block-Materialien weiter.
/// Sonnen- und Mondscheibe kommen von zwei Lichtern nur für den Himmel. Grafik-Plan, Teil 1: Ein drittes Licht ist die Sonne für die
/// Blöcke, mit Schatten (Stufe aus <see cref="GameSettings.Shadows"/>); es trägt <see cref="SunShare"/> des Himmelslichts, den Rest
/// geben die Blöcke als Umgebungslicht aus dem Flächenbau. Dazu filmisches Tonemapping und Leuchten heller Stellen (Feuer, Glut).
///
/// Teil 2: Der Himmel ist ein eigener Shader (<see cref="SkyShader"/>), die Scheiben-Lichter fallen weg. Hier werden je Bild Farben,
/// Sonnen- und Mondrichtung (Mondphase aus dem Tag im Monat), Wolkendecke und Wind, Sternendrehung und der Nebel gesetzt.
/// </summary>
public partial class SkyController : Node
{
    private static readonly Color DayTop = new(0.14f, 0.37f, 0.84f); // Teil 10: tieferes Blau; 0.44: noch tiefer, damit der helle Horizont sich abhebt (vorher 0,2 | 0,44 | 0,88)
    private static readonly Color DayHorizon = new(0.73f, 0.78f, 0.77f); // 0.44: hell und fast farblos wie Luft in der Sonne; blau (0,55 | 0,72 | 0,93) legte sich als kalter Schleier über die ganze Ferne
    private static readonly Color NightTop = new(0.010f, 0.014f, 0.035f);
    private static readonly Color NightHorizon = new(0.030f, 0.040f, 0.075f);
    private static readonly Color DuskHorizon = new(0.92f, 0.47f, 0.34f); // Teil 35: kräftiger und etwas dunkler (vorher 0,95 | 0,62 | 0,45)
    private static readonly Color BlueHourTop = new(0.07f, 0.11f, 0.26f);
    private static readonly Color GlowOrange = new(1.0f, 0.42f, 0.14f), GlowRed = new(0.62f, 0.22f, 0.26f);
    private static readonly Color SunHigh = new(1.0f, 0.96f, 0.88f), SunLow = new(1.0f, 0.55f, 0.25f);
    private static readonly Color CloudDay = new(1.05f, 1.0f, 0.91f), CloudNight = new(0.028f, 0.033f, 0.05f);
    private static readonly Color MistDay = new(0.9f, 0.92f, 0.95f);
    /// <summary>Grafik-Plan, Teil 18: Taldunst und Morgennebel liegen bis so viele Blöcke über dem Meer (vorher 5).</summary>
    public const int MistAboveSea = 9;

    /// <summary>Teil 18: Dichte des Volumennebels für Lichtfahnen (vorläufig).</summary>
    public const float VolumeFogDensity = 0.003f;
    private static readonly Color NightLightColor = new(0.72f, 0.80f, 1.12f);
    private static readonly Color DuskLightColor = new(1.0f, 0.74f, 0.5f); // Teil 35: wärmer (vorher 1 | 0,82 | 0,66)

    /// <summary>
    /// Grafik-Plan, Teil 35 (sechster Vergleich: Abendrot über dem Meer fast weiß überstrahlt, in Vintage Story kräftig gelb bis rosa):
    /// wie stark Horizont und Sonnenlicht bei tiefer Sonne die Abendfarbe annehmen (vorher 0,45 und 0,4), wie stark der Dunst Licht
    /// zur Sonne streut (vorher 1,1 mal Glühen) und wie viel der Volumennebel dann vom Sonnenlicht nimmt (vorläufig von Claude).
    /// </summary>
    public const float DuskHorizonShare = 0.7f, DuskLightShare = 0.75f, GlowScatter = 0.55f, GlowFogDim = 0.5f;

    /// <summary>Teil 35: so viel Abendfarbe nimmt der Horizont mit dem Glühen an, und so viel kräftiger werden die Farben dann (vorläufig).</summary>
    public const float GlowHorizonShare = 0.9f, GlowSaturation = 0.32f; // Teil 38: 0,32 statt 0,22

    /// <summary>Teil 35: um so viel sinkt die Belichtung im Abendrot (sonst wird alles pastellig hell und der Tonemapper bleicht die Farben aus).</summary>
    public const float GlowExposureDim = 0.3f;

    private ShaderMaterial _sky = null!;
    private Godot.Environment _env = null!;
    private double _cloudTime;

    /// <summary>Teil 9: Wetter (setzt <see cref="GameSession"/> je Bild aus dem <see cref="WeatherRenderer"/>): Wolkendecke, Niederschlag, Schneeanteil, Blitz.</summary>
    public float Overcast { get; set; }
    public float Precipitation { get; set; }
    public float SnowShare { get; set; }
    public float Flash { get; set; }

    /// <summary>
    /// Paket Weather: Dunst und Nebel (0..1), wie hell heute Nacht das Polarlicht steht (0..1), und wohin sich die Wolken einer Front häufen (Länge 0..1).
    /// </summary>
    public float Haze { get; set; }
    public float Aurora { get; set; }
    public Vector2 FrontPull { get; set; }

    /// <summary>Für den Probelauf: Polarlicht nicht zeichnen (zum Messen).</summary>
    public bool AuroraHiddenForTest { get; set; }

    /// <summary>So weit (Blöcke) sieht man im dichtesten Nebel.</summary>
    public const float FogSight = 72;

    private static readonly Color AuroraLight = new(0.62f, 1.08f, 0.86f);

    private static readonly Color OvercastTop = new(0.4f, 0.415f, 0.43f), OvercastHorizon = new(0.56f, 0.57f, 0.57f);

    /// <summary>
    /// 0.44, schweres Wetter: So viel Licht nimmt voller Regen dem bedeckten Himmel und dem Land, und so weit (Blöcke) sieht man im Grau, bis zwei Drittel
    /// verschwunden sind (bei klarem Wetter <see cref="ClearAir"/>). Bäume und Türme sind dahinter nur noch Umrisse. Vorläufig von Claude.
    /// </summary>
    public const float RainSkyDim = 0.62f, RainLightDim = 0.3f, RainAir = 85, SnowAir = 60, ClearAir = 300;

    /// <summary>Farben für Regen und Schnee in der Ferne (<see cref="FarRain"/>), passend zu Himmel, Tageszeit, Wetter und Blitz.</summary>
    public readonly record struct RainVeil(Color Rain, Color Snow, Color CloudDark, Color CloudLight, Color Haze, Color WallLight, Vector3 Sun);

    public RainVeil Veil { get; private set; }

    /// <summary>Entsättigt um <paramref name="grey"/> und mit <paramref name="light"/> gemalt: Regen nimmt dem Himmel Farbe und Licht.</summary>
    private static Color Washed(Color c, float grey, float light)
    {
        float lum = 0.3f * c.R + 0.59f * c.G + 0.11f * c.B;
        return new Color(Mathf.Lerp(c.R, lum, grey) * light, Mathf.Lerp(c.G, lum, grey) * light, Mathf.Lerp(c.B, lum, grey) * light);
    }

    /// <summary>Teil 3: Kopf unter Wasser (setzt <see cref="GameSession"/> je Bild).</summary>
    public bool Underwater { get; set; }

    /// <summary>Farbe, Sichtweite und Wasserfläche dort, wo der Kopf gerade ist (nur mit <see cref="Underwater"/>).</summary>
    public WaterView Water { get; set; }

    /// <summary>Grafik-Plan, Teil 29: wie dicht Laub über der Kamera steht (0 offen, 1 geschlossenes Kronendach), geglättet.</summary>
    public float ForestCover { get; set; }

    /// <summary>Ist ein fester Block über der Kamera (1) oder nicht (0), geglättet: im Haus gibt es keine dunklen Bildecken.</summary>
    public float Roofed { get; set; }

    /// <summary>Wie frei die Kamera steht (0 unter Tage oder im Haus, 1 im Freien, auch unter Bäumen), geglättet.</summary>
    public float OpenAir { get; set; }

    /// <summary>Teil 29: Dunst zwischen den Stämmen bei vollem Kronendach und so viel dichterer Volumennebel (Lichtbahnen durch die Kronen); vorläufig von Claude.</summary>
    public const float ForestHaze = 0.28f, ForestFogBoost = 1;

    /// <summary>
    /// Neuer Wald: so viel vom Sonnenlicht kommt unter einem vollen Kronendach durch die Blätter, je Farbe (gelbgrün); vorläufig von Claude.
    /// Ohne diesen Anteil blieb im Schatten nur das Himmelslicht (ein Viertel), und nur grauer Dunst hellte den Waldboden auf.
    /// </summary>
    public static readonly Vector3 LeafLight = new Vector3(1.05f, 1, 0.62f) * 0.85f;

    private DirectionalLight3D _sunLight = null!;
    private SunRays _rays = null!;

    /// <summary>Teil 10: Stärke der Lichtstrahlen bei hoher und tief stehender Sonne (vorläufig von Claude).</summary>
    public const float RaysHigh = 0.75f, RaysLow = 2.2f; // Teil 28: bei tiefer Sonne kräftiger (vorher 0,5 und 0,9)

    /// <summary>Anteil des Himmelslichts, der bei vollem Tag als gerichtete Sonne kommt.</summary>
    public const float SunShare = 0.8f; // 0.44: kräftigerer Gegensatz von Sonne und Schatten (Teil 10: 0,76, davor 0,72)

    /// <summary>Schattenstufe von 0 (aus) bis 5, siehe <see cref="RenderTuning.ShadowAt"/>.</summary>
    public int ShadowLevel { get; private set; } = -1;

    public SkyController(int viewDistance)
    {
        ViewDistance = viewDistance;
    }

    /// <summary>Aktuelle Tageshelligkeit 0..1 (für Figuren und Anzeigen).</summary>
    public float Daylight { get; private set; } = 1;

    public override void _Ready()
    {
        _sky = new ShaderMaterial { Shader = new Shader { Code = SkyShader.Code } };
        ReadyStars(); // SkyController.Stars.cs
        float far = ViewDistance * Selfcraft.Core.World.WorldConstants.ChunkSize;
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky, RadianceSize = Sky.RadianceSizeEnum.Size32 },
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Depth,
            FogLightColor = DayHorizon,
            FogDepthBegin = far * 0.6f,
            FogDepthEnd = far * 0.95f,
            FogSkyAffect = 0f,
            FogDensity = 1f, // im Tiefenmodus die volle Stärke am Ende (Tiere und Gegenstände wie die Blöcke)
            // Grafik-Plan, Teil 21: der Dunst am Sichtende nimmt die Farbe des Himmels in Blickrichtung an (auch das Glühen zur Sonne),
            // so verschwindet die Kante der Sichtweite im Himmel statt als graue, flache Linie stehen zu bleiben
            FogAerialPerspective = 1f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = Exposure,
            TonemapWhite = 6f,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White,
            // Leuchten: nur was heller als Weiß ist (Flammen, Glut, glühendes Metall)
            GlowEnabled = true,
            GlowHdrThreshold = 0.92f, // 0.44: helle Flächen in der Sonne schimmern ganz leicht (vorher 1)
            GlowIntensity = 0.7f,
            GlowBloom = 0f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
            AdjustmentEnabled = true,
            AdjustmentSaturation = Saturation,
            AdjustmentContrast = Contrast,
            // Grafik-Plan, Teil 18: dünner Volumennebel in der Nähe; nur die Sonne leuchtet ihn an (kein Umgebungslicht), so fallen
            // Lichtfahnen durch Lücken im Laub, im Schatten und in Höhlen bleibt er dunkel
            VolumetricFogEnabled = true,
            VolumetricFogDensity = VolumeFogDensity,
            VolumetricFogAlbedo = new Color(0.9f, 0.92f, 0.95f),
            VolumetricFogLength = 48f,
            VolumetricFogDetailSpread = 2f,
            VolumetricFogAmbientInject = 0f,
            VolumetricFogSkyAffect = 0f,
            VolumetricFogGIInject = 0f,
            VolumetricFogTemporalReprojectionEnabled = true,
        };
        AddChild(new WorldEnvironment { Environment = _env });

        _sunLight = new DirectionalLight3D
        {
            SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
            LightColor = Colors.White,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowBlendSplits = true,
            ShadowBias = 0.04f,
            ShadowBlur = 0.5f,
        };
        AddChild(_sunLight);
        AddChild(_rays = new SunRays());
        AddChild(_corners = new CornerShade());
        AddChild(_vignette = new Vignette());
        FollowOptions(); // SkyController.Options.cs
    }

    /// <summary>Dünner Nebel mit Lichtfahnen in der Nähe; aus spart Bildzeit.</summary>
    public static bool VolumeFog { get; set; } = true;

    /// <summary>Belichtung, Sättigung und Kontrast nach dem Tonemapping (vorläufig von Claude; Teil 10 kräftiger nach dem Vergleich mit Vintage Story).</summary>
    private const float Exposure = 1.05f, Saturation = 1.14f, Contrast = 1.06f; // 0.44: Sättigung vorher 1,12

    /// <summary>Am Tag ist das Umgebungslicht (Himmel) etwas blauer, die Sonne etwas wärmer.</summary>
    private static readonly Color AmbientTint = new(0.93f, 0.94f, 0.98f), SunTint = new(1.14f, 1.02f, 0.8f); // 0.44: Schatten fast neutral statt blau (vorher 0,8 | 0,9 | 1,14), Sonne wärmer (vorher 1,09 | 1 | 0,88). Teil 10: wärmer gegen kühler; Vintage-Ton: nicht mehr 1,14 | 1 | 0,8, davon wurde grauer Stein braun und Holz orange

    public override void _Process(double delta)
    {
        _cloudTime += delta;
        var (x, z) = Wind.Toward;
        _cloudDrift -= new Vector2((float)x, (float)z) * (float)(CloudSpeed * (0.5 + 0.5 * Wind.Strength) * delta);
        _cloudDrift = new Vector2(_cloudDrift.X % 1000, _cloudDrift.Y % 1000);
    }

    /// <summary>Der Wind, nach dem Segel und Boote fahren: Gras, Laub, Rauch und Wolken folgen ihm, damit man ihn sieht.</summary>
    public Selfcraft.Core.World.Wind Wind { get; set; } = new(0, 1);

    private const double CloudSpeed = 0.019; // Wolken bei gutem Segelwind, im Maß des Himmels je Sekunde
    private Vector2 _cloudDrift;

    private ulong _setAt;
    private (bool Under, float Flash) _setFor;

    /// <summary>
    /// Himmel, Licht und Dunst nach Uhrzeit und Wetter. Das ändert sich langsam und geht an gut ein Dutzend Stoffe, deshalb nur zwanzigmal in der Sekunde;
    /// die Wolken ziehen in jedem Bild, und Blitz und Untertauchen gelten sofort.
    /// </summary>
    public void UpdateSky(GameCalendar calendar)
    {
        FollowOptions();
        _sky.Put("cloud_offset", _cloudDrift);
        _sky.Put("time_s", (float)(_cloudTime % 10000));
        ulong now = Time.GetTicksMsec();
        if (now - _setAt < 50 && _setFor == (Underwater, Flash)) return;
        (_setAt, _setFor) = (now, (Underwater, Flash));
        double elevation = calendar.SunElevation;
        float daylight = (float)calendar.Daylight;
        Daylight = daylight;
        float day = (daylight - (float)GameCalendar.NightLight) / (1 - (float)GameCalendar.NightLight); // 0 Nacht .. 1 Tag
        float dusk = Mathf.Clamp(1 - Math.Abs((float)elevation) / 0.22f, 0, 1);                            // nahe am Horizont

        // Sonne geht im Osten (+X) auf, steht mittags im Süden (+Z) und geht im Westen unter.
        var toSun = ToVec(SkyCycle.ToSun(calendar));
        float e = toSun.Y;
        float glow = Mathf.SmoothStep(-0.22f, -0.01f, e) * (1 - Mathf.SmoothStep(0.04f, 0.32f, e));
        float blueHour = Mathf.SmoothStep(-0.28f, -0.04f, e) * (1 - Mathf.SmoothStep(0.0f, 0.2f, e));

        var top = NightTop.Lerp(DayTop, day).Lerp(BlueHourTop, blueHour * 0.55f);
        var horizon = NightHorizon.Lerp(DayHorizon, day).Lerp(DuskHorizon, Math.Max(dusk * DuskHorizonShare, glow * GlowHorizonShare) * Mathf.Clamp(day * 2, 0, 1));
        var glowColor = GlowRed.Lerp(GlowOrange, Mathf.SmoothStep(-0.14f, 0.03f, e));
        var sunColor = SunLow.Lerp(SunHigh, Mathf.SmoothStep(0.0f, 0.3f, e));
        // Teil 9: bei Wetter grauer Himmel; die Sonne verschwindet hinter der Decke
        float oc = Overcast;
        float dim = 0.06f + 0.94f * day;
        top = top.Lerp(OvercastTop * dim, oc * 0.8f);
        horizon = horizon.Lerp(OvercastHorizon * dim, oc * 0.75f);
        float heavy = Underwater ? 0 : Mathf.Clamp(Precipitation, 0, 1), gloom = heavy * (1 - 0.6f * SnowShare) * (0.5f + 0.5f * day);
        if (heavy > 0)
        {
            // Im Regen ist der Himmel eine einzige graue Fläche, in der die Ferne verschwindet
            var grey = OvercastHorizon * dim * (1 - RainSkyDim * gloom);
            horizon = horizon.Lerp(grey, Mathf.Min(1, heavy * 1.4f));
            top = top.Lerp(grey * 0.8f, Mathf.Min(1, heavy * 1.4f));
        }
        // Paket Weather: im Dunst wird der Himmel milchig, im Nebel hell und grau; das Abendrot versinkt darin
        float mist = Underwater ? 0 : Mathf.Clamp(Haze, 0, 1);
        horizon = horizon.Lerp(Washed(horizon, 0.7f, 1).Lerp(MistDay * (0.025f + 0.8f * day), 0.55f), mist * (1 - 0.35f * glow));
        glow *= 1 - Math.Max(oc * 0.8f, mist * 0.7f);
        Sandy(ref top, ref horizon, ref glow, ref mist, day); // SkyController.Dust.cs
        var cloudLit = CloudNight.Lerp(CloudDay, day).Lerp(glowColor * 1.15f, glow * 0.65f) * (1 - 0.42f * oc) * (1 - RainSkyDim * 0.5f * gloom);
        var cloudShade = (cloudLit * 0.52f + top * 0.4f) * (1 - 0.35f * oc);
        if (Flash > 0)
        {
            var flash = new Color(0.75f, 0.8f, 1f) * Flash;
            top += flash * 0.5f;
            horizon += flash * 0.6f;
            cloudLit += flash;
            cloudShade += flash * 0.8f;
        }

        // Mond: läuft je Tag um den Bruchteil des Monats hinter der Sonne her; die Phase ergibt sich im Shader aus der Sonnenrichtung
        var toMoon = ToVec(SkyCycle.ToMoon(calendar));

        _sky.Put("sun_dir", toSun);
        _sky.Put("moon_dir", toMoon);
        _sky.Put("zenith_color", ToVec(top));
        _sky.Put("horizon_color", ToVec(horizon));
        _sky.Put("glow_color", ToVec(glowColor));
        _sky.Put("glow", glow);
        _sky.Put("night", 1 - day);
        _sky.Put("sun_color", ToVec(_clouds ? sunColor : sunColor * (1 - oc))); // ohne Wolken verdeckt sonst nichts die Sonne im Regen
        float clearing = 1 - 0.55f * Aurora * (1 - day); // Nächte mit Polarlicht sind klar, nur einzelne Wolken ziehen davor
        _sky.Put("cloud_cover_here", _clouds ? Mathf.Lerp(SkyCycle.CloudCover(calendar.TotalDays) * clearing, 1f, oc) : 0);
        _sky.Put("cirrus_cover", _clouds ? (1 - SkyCycle.CloudCover(calendar.TotalDays + 3.3)) * clearing : 0);
        _sky.Put("cover_slope", _clouds ? FrontPull * 0.42f * (1 - oc) : Vector2.Zero);
        _sky.Put("haze", Math.Max(mist, Math.Min(0.95f, 1.25f * heavy)));
        _sky.Put("haze_color", ToVec(horizon));
        _sky.Put("aurora", AuroraHiddenForTest ? 0 : Aurora * (1 - oc) * (1 - mist));
        _sky.Put("cloud_lit", ToVec(cloudLit));
        _sky.Put("cloud_shade", ToVec(cloudShade));
        // Regen in der Ferne: deutlich dunkler als der Himmel dahinter und graublau; Schnee nur wenig dunkler; nachts von selbst fast schwarz
        var rain = Washed(horizon.Lerp(cloudShade, 0.6f), 0.15f, 0.254f);
        rain = new Color(rain.R * 0.9f, rain.G * 0.98f, rain.B * 1.1f);
        Veil = new RainVeil(rain, Washed(horizon.Lerp(cloudLit, 0.35f), 0.25f, 0.56f), rain * 0.85f, (cloudLit * 0.82f).Lerp(rain, 0.72f), horizon, cloudLit * 0.86f, day > 0.02f ? toSun : toMoon);
        // Teil 4: Wind weht wie die Wolken ziehen; von fast still bis Sturm (Stärke 1,9) so weit wie früher zwischen klarem Himmel und Regen
        BlockMaterials.SetWind(0.03f + 0.072f * (float)Wind.Strength, new Vector2((float)Wind.Toward.X, (float)Wind.Toward.Z), _sway);
        StepStars(calendar, 1 - day); // SkyController.Stars.cs

        // Dunst in der Ferne in der Farbe des Horizonts; Morgennebel in Tälern und über dem Wasser
        float far = ViewDistance * Selfcraft.Core.World.WorldConstants.ChunkSize;
        // Die Blöcke rechnen linear, der Nebel der Umgebung erwartet eine gewöhnliche Farbe: Vorher lag deshalb ein dunkelblaues Band am Ende der Sicht
        var murk = Water.Color * (0.17f + 0.83f * day);
        _env.FogLightColor = Underwater ? new Color(murk.X, murk.Y, murk.Z).LinearToSrgb() : horizon;
        // Teil 9: im Regen rückt der Dunst näher, im Schnee noch mehr
        float thick = Precipitation * (0.55f + 0.2f * SnowShare);
        float fogBegin = far * (0.6f - 0.5f * thick), fogEnd = far * (0.95f - 0.6f * thick);
        bool wide = FarSight > far;
        if (mist > 0 && !wide) (fogBegin, fogEnd) = Misty(fogBegin, fogEnd, mist, NearSight);
        if (wide)
        {
            // Mit Fernland ist im Trockenen erst am Horizont Schluss. Regen und Schnee rücken von dort im Verhältnis heran, nicht um feste Blöcke: Aus 4096
            // werden im vollen Regen gut 600, im Schneetreiben 350. Der Dunst fängt etwas früher an als ohne, damit er nirgends eine Kante zeigt
            float inner = fogBegin / fogEnd * 0.9f;
            fogEnd = MathF.Pow(FarSight * 0.95f, 1 - thick) * MathF.Pow(fogEnd, thick);
            fogBegin = fogEnd * inner;
            if (mist > 0) (fogBegin, fogEnd) = Misty(fogBegin, fogEnd, mist, NearSight);
        }
        SightEnd = wide || mist > 0 ? fogEnd / 0.95f : far;
        BlockMaterials.SetFarSight(wide ? SightEnd : 0, Mathf.Lerp(AirShare, 1, Math.Min(Math.Max(Precipitation / 0.15f, mist / 0.12f), 1))); // sobald es richtig regnet oder schneit, volle Trübung
        _env.FogDepthBegin = Underwater ? 0 : fogBegin;
        _env.FogDepthEnd = Underwater ? Water.Sight * 4 : fogEnd; // Teil 18: unter Wasser trübt vor allem der Block-Shader, das hier nur für Figuren
        _env.VolumetricFogEnabled = VolumeFog && _fogLight && !Underwater; // Teil 18: unter Wasser trübt schon der Wassernebel
        _env.FogSkyAffect = Underwater ? 1 : 0;
        _env.FogAerialPerspective = Underwater ? 0 : 1;
        // Teil 21: Sonnenlicht im Dunst am Sichtende (Godot gibt es in Richtung der Sonne dazu), kräftig bei tiefer Sonne
        _env.FogSunScatter = Underwater ? 0 : (0.25f + GlowScatter * glow) * day * (1 - 0.8f * oc) * (1 - 0.7f * mist);
        BlockMaterials.SetUnderwater(Underwater, murk, Math.Max(1, Water.Sight), Water.Top);
        BlockMaterials.SetWaterSky(top, horizon, glowColor, glow, toSun, sunColor, day * Mathf.SmoothStep(-0.02f, 0.05f, e) * _glint);
        var mistColor = horizon.Lerp(MistDay.Lerp(SandDay, SandHere) * (0.15f + 0.85f * day), 0.55f);
        // Teil 18: Luftperspektive zwischen Horizont und Himmel, etwas blauer; Taldunst bis 9 über dem Meer
        var aerialColor = horizon.Lerp(top, 0.12f) * new Color(1.0f, 0.99f, 0.95f); // 0.44: hell und warm statt himmelblau (vorher zu 30 % die Farbe des Zenits)
        BlockMaterials.SetFog(horizon, fogBegin, fogEnd, Selfcraft.Core.World.WorldConstants.SeaLevel + MistAboveSea, SkyCycle.Mist(calendar.TotalDays), mistColor,
            heavy > 0 ? aerialColor.Lerp(horizon * 0.88f, Mathf.Min(1, heavy * 1.4f)) : aerialColor);
        // Im Regen ist der Dunst etwas dunkler als der Himmel, so bleiben Bäume und Türme als Umrisse stehen. Regen und Schnee trüben schon die Nähe: Die Luft füllt sich in wenigen Dutzend Blöcken und lässt am Ende nichts durch
        float air = MathF.Sqrt(heavy), dense = Mathf.Lerp(RainAir, SnowAir, SnowShare);
        BlockMaterials.SetAir(Mathf.Lerp(0.55f, 0.95f, air), MathF.Pow(ClearAir, 1 - air) * MathF.Pow(dense, air), Mathf.Lerp(20, 4, air), Mathf.Lerp(80, 400, air));
        _env.AmbientLightColor = Colors.White * (0.15f + 0.85f * day);
        // Teil 29: im Wald Dunst zwischen den Stämmen und dichterer Volumennebel
        float woods = Underwater ? 0 : Mathf.Clamp(ForestCover, 0, 1);
        _env.VolumetricFogDensity = VolumeFogDensity * (1 + ForestFogBoost * woods);
        BlockMaterials.SetForest(ForestHaze * woods, LeafLight * woods);
        BlockMaterials.SetOpenAir(Mathf.Clamp(OpenAir, 0, 1));

        // Teil 9: unter dichter Decke dunkler, der Blitz hellt kurz auf
        float lit = Math.Min(1, daylight * (1 - 0.3f * oc) * (1 - RainLightDim * gloom) + Flash * 0.7f);
        var lightColor = NightLightColor.Lerp(Colors.White, day).Lerp(DuskLightColor, dusk * DuskLightShare * day * (1 - oc));
        // Paket Weather: im Nebel etwas matter; unter dem Polarlicht liegt ein Hauch Grün auf dem Schnee
        lit *= 1 - 0.12f * mist;
        lightColor = lightColor.Lerp(AuroraLight, 0.4f * Aurora * (1 - day) * (1 - oc) * (1 - mist));
        BlockMaterials.SetDaylight(lit, lightColor * Colors.White.Lerp(AmbientTint, day).Lerp(new Color(0.97f, 0.98f, 0.97f), oc));


        // Sonne für die Blöcke: blendet am Horizont weich aus; ihr Anteil fehlt dafür dem Umgebungslicht
        float share = SunShare * day * Mathf.SmoothStep(-0.02f, 0.12f, toSun.Y) * (1 - Math.Max(0.85f * oc, 0.8f * mist)); // Teil 9: bedeckt fast ohne harte Schatten
        BlockMaterials.SetSunShare(share);
        BlockMaterials.SetIndoorGain(Indoors(daylight, lit, share, oc, mist));
        _env.TonemapExposure = Exposure * (1 - GlowExposureDim * glow * day); // Teil 35: im Abendrot dunkler, damit die Farben kräftig bleiben
        _vignette.Share = Mathf.Lerp(0.5f, 1, Math.Max(day, 0.4f)) * Mathf.Clamp(OpenAir, 0, 1) * (1 - Mathf.Clamp(Roofed, 0, 1));
        _env.AdjustmentSaturation = Mathf.Lerp(Saturation + GlowSaturation * glow * day, 0.94f, oc) * _color; // Teil 10: unter der Wolkendecke matter; Teil 35: im Abendrot kräftiger
        // Teil 10: Lichtstrahlen, am kräftigsten bei tief stehender Sonne; nicht unter Wasser, kaum bei Wolkendecke
        float low = 1 - Mathf.SmoothStep(0.15f, 0.6f, e);
        float rays = day * Mathf.SmoothStep(-0.03f, 0.06f, e) * (1 - oc) * (1 - 0.8f * mist) * (Underwater ? 0 : 1) * Mathf.Lerp(RaysHigh, RaysLow, low);
        _rays.Set(toSun, sunColor.Lerp(glowColor, glow * 0.5f) * SunTint, rays);
        _sunLight.Visible = share > 0.001f;
        if (_sunLight.Visible)
        {
            Aim(_sunLight, toSun.Y < 0.05f ? new Vector3(toSun.X, 0.05f, toSun.Z).Normalized() : toSun);
            float curve = 0.025f + 0.975f * Mathf.Pow(Mathf.Clamp(daylight, 0, 1), 1.35f);
            _sunLight.LightColor = lightColor * SunTint;
            _sunLight.LightEnergy = share * curve;
            _sunLight.LightVolumetricFogEnergy = 1.5f * (1 - GlowFogDim * glow); // Teil 35: bei tiefer Sonne nicht milchig weiß
        }
    }

    /// <summary>Dunst und Nebel rücken das Sichtende heran, im Verhältnis und nicht um feste Blöcke; je dichter, desto näher beginnt er schon.</summary>
    private static (float Begin, float End) Misty(float begin, float end, float mist, float nearest)
    {
        float near = MathF.Pow(mist, 0.8f), sight = MathF.Pow(end, 1 - near) * MathF.Pow(Math.Min(end, nearest), near);
        return (sight * Mathf.Lerp(begin / end, 0.03f, Math.Min(1, mist * 1.6f)), sight);
    }

    private static Vector3 ToVec(Color c) => new(c.R, c.G, c.B);
    private static Vector3 ToVec((double X, double Y, double Z) v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z).Normalized();

    /// <summary>Das Licht fällt entlang −Z; die Scheibe am Himmel steht dort, woher es kommt.</summary>
    private static void Aim(DirectionalLight3D light, Vector3 toLight)
    {
        var up = Math.Abs(toLight.Y) > 0.99f ? Vector3.Forward : Vector3.Up;
        light.Basis = Basis.LookingAt(-toLight, up);
    }
}
