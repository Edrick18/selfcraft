using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using CoreWeather = Selfcraft.Core.Time.Weather;

namespace Selfcraft.Game.World;

/// <summary>
/// Grafik-Plan, Teil 9: Wetter im Bild. Regen fällt als feine Schnüre, Schnee als taumelnde Flocken in einem Kasten um die Kamera; die
/// Tropfen stehen in der Welt fest und ziehen mit dem Wind, die Kamera wandert nur durch sie hindurch (Rechnung ganz im Shader). Eine
/// Deckkarte (64 × 64 Säulen, oberster Block, der Regen abhält) sorgt dafür, dass unter Dächern, Bäumen und in Höhlen nichts fällt; auf
/// ihr blühen Spritzer auf. Bei Gewitter zucken Blitze in der Ferne und hellen alles kurz auf. Dazu gibt der Renderer Wolkendecke,
/// Niederschlag, Schneeanteil, Nässe und Blitzlicht weich überblendet an Himmel und Blöcke weiter.
/// </summary>
public partial class WeatherRenderer : Node3D
{
    private const int MapSize = 64, Drops = 14000, Splashes = 420, RowsPerFrame = 4;
    private const float Box = 34, BoxHeight = 26, SplashBox = 26;

    private readonly GameClient _client;
    private readonly float[] _cover = new float[MapSize * MapSize];
    private readonly byte[] _coverBytes = new byte[MapSize * MapSize * 4];
    private Image _coverImage = null!;
    private ImageTexture _coverTexture = null!;
    private int _originX = int.MinValue, _originZ = int.MinValue, _scanRow = MapSize;
    private bool _coverDirty;
    private ShaderMaterial _dropMat = null!, _splashMat = null!;
    private MeshInstance3D _bolt = null!;
    private ImmediateMesh _boltMesh = null!;
    private readonly Random _rng = new(9);
    private double _boltTimer = 6, _boltShow;

    /// <summary>Weich überblendete Werte für Himmel und Blöcke.</summary>
    public float Overcast { get; private set; }
    public float Precipitation { get; private set; }
    public float SnowShare { get; private set; }
    public float Wetness { get; private set; }
    public float Flash { get; private set; }

    /// <summary>Ein Dach über dem Kopf (für den Klang des Regens).</summary>
    public bool Sheltered { get; private set; }

    /// <summary>So hoch über den Augen liegt das Oberste der Säule (0: freier Himmel).</summary>
    public float Roof { get; private set; }

    /// <summary>Ein Blitz ist eingeschlagen, so viele Blöcke entfernt.</summary>
    public event Action<float>? Struck;

    /// <summary>Tageshelligkeit 0..1 (setzt die Sitzung), damit Regen und Flocken nachts dunkel sind.</summary>
    public float Daylight { get; set; } = 1;

    /// <summary>Kopf unter Wasser: kein Niederschlag zu sehen.</summary>
    public bool Underwater { get; set; }

    /// <summary>Für den Probelauf: so viele Blitze gab es.</summary>
    public int Bolts { get; private set; }

    /// <summary>Für den Probelauf: Säulen der Deckkarte, die schon berechnet sind.</summary>
    public bool CoverReady => _scanRow >= MapSize && !_unknown;

    /// <summary>Für den Probelauf: Lage der Deckkarte, Wert in der Mitte, Anzahl unbekannter Säulen, Kamera.</summary>
    public string CoverInfo
    {
        get
        {
            int unknown = 0;
            foreach (var v in _cover) if (v >= Unknown) unknown++;
            return $"Karte ab {_originX} {_originZ}, Mitte {_cover[MapSize / 2 * MapSize + MapSize / 2]:0.0}, unbekannt {unknown}, Kamera {_lastCam.X:0.0} {_lastCam.Y:0.0} {_lastCam.Z:0.0}, Zeile {_scanRow}";
        }
    }

    private Vector3 _lastCam;
    private MultiMesh _drops = null!, _splashes = null!;
    private float _share = 1;

    private readonly WorldRenderer _renderer;

    public WeatherRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    public override void _Ready()
    {
        Array.Fill(_cover, 1e4f);
        _coverImage = Image.CreateEmpty(MapSize, MapSize, false, Image.Format.Rf);
        _coverTexture = ImageTexture.CreateFromImage(_coverImage);

        _dropMat = new ShaderMaterial { Shader = new Shader { Code = DropShader }, RenderPriority = 2 }; // über dem Regen in der Ferne (FarRain)
        _dropMat.Put("cover", _coverTexture);
        _dropMat.Put("box", new Vector3(Box, BoxHeight, Box));
        var drops = _drops = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = Drops };
        var rng = new Random(77);
        for (int i = 0; i < Drops; i++)
            drops.SetInstanceTransform(i, new Transform3D(Basis.Identity, new Vector3((float)rng.NextDouble() * Box, (float)rng.NextDouble() * BoxHeight, (float)rng.NextDouble() * Box)));
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = drops, MaterialOverride = _dropMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-1e5f, -1e3f, -1e5f), new Vector3(2e5f, 2e3f, 2e5f)),
        });

        _splashMat = new ShaderMaterial { Shader = new Shader { Code = SplashShader }, RenderPriority = 2 };
        _splashMat.Put("cover", _coverTexture);
        _splashMat.Put("box", SplashBox);
        var splashes = _splashes = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = Splashes };
        for (int i = 0; i < Splashes; i++) splashes.SetInstanceTransform(i, Transform3D.Identity);
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = splashes, MaterialOverride = _splashMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-1e5f, -1e3f, -1e5f), new Vector3(2e5f, 2e3f, 2e5f)),
        });

        _boltMesh = new ImmediateMesh();
        _bolt = new MeshInstance3D
        {
            Mesh = _boltMesh, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(3.2f, 3.4f, 4.2f),
                CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true,
            },
        };
        AddChild(_bolt);
        ReadyHail(); // WeatherRenderer.Hail.cs
        ReadySand(); // WeatherRenderer.Sand.cs
    }

    /// <summary>Ein Block hat sich geändert: seine Säule in der Deckkarte neu bestimmen.</summary>
    public void OnBlockChanged(BlockPos pos)
    {
        int mx = pos.X - _originX, mz = pos.Z - _originZ;
        if (mx < 0 || mz < 0 || mx >= MapSize || mz >= MapSize) return;
        _cover[mz * MapSize + mx] = Column(pos.X, pos.Z, _lastCamY) - _renderer.Origin.Y;
        _coverDirty = true;
    }

    private int _lastCamY;
    private bool _unknown = true;
    private double _rescanTimer;

    /// <summary>Wert der Deckkarte für Säulen ohne geladenen Chunk: gilt als Dach, es fällt nichts.</summary>
    private const float Unknown = 1e4f;

    /// <summary>Je Bild: Werte überblenden, Deckkarte nachführen, Blitze.</summary>
    public void Step(double delta, Vector3 camera)
    {
        float dt = (float)Math.Min(delta, 0.1);
        if (GameSettings.Options.Float(GameOptions.Particles) is var share && share != _share)
        {
            // die Tropfen stehen in zufälliger Folge: Jeder Anfang davon füllt den Kasten gleichmäßig
            _share = share;
            _drops.VisibleInstanceCount = (int)(Drops * share);
            _splashes.VisibleInstanceCount = (int)(Splashes * share);
        }
        var w = _client.Weather;
        Precipitation = Approach(Precipitation, w.Precipitation, dt * 0.15f);
        Overcast = Approach(Overcast, Math.Max(w.Overcast, w.Precipitation), dt * 0.1f);
        SnowShare = Approach(SnowShare, w.Snow ? 1 : 0, dt * 0.5f);
        // Nässe: im Regen in etwa einer halben Minute, trocknet in zwei Minuten
        float wetTarget = w.Raining ? Math.Min(1, w.Precipitation * 1.4f) : 0;
        Wetness = Approach(Wetness, wetTarget, dt * (wetTarget > Wetness ? 1 / 30f : 1 / 120f));
        BlockMaterials.SetWetness(Wetness * (1 - SnowShare));

        // Die Deckkarte rechnet in Weltblöcken; gezeichnet wird um den verschobenen Nullpunkt des Renderers
        var o = _renderer.Origin;
        var worldCam = camera + new Vector3(o.X, o.Y, o.Z);
        _lastCamY = (int)MathF.Floor(worldCam.Y);
        _lastCam = worldCam;
        UpdateCover(worldCam, dt);
        var coverOrigin = new Vector2(_originX - o.X, _originZ - o.Z);

        float amount = Underwater ? 0 : Precipitation;
        float light = 0.04f + 0.96f * MathF.Pow(Math.Clamp(Daylight, 0, 1), 2.2f);
        light = Math.Min(1.4f, light + Flash * 0.8f);
        var wind = BlockMaterials.WindVelocity;
        _dropMat.Put("amount", amount);
        _dropMat.Put("snow", SnowShare);
        _dropMat.Put("wind", wind);
        _dropMat.Put("light", light);
        _dropMat.Put("cover_origin", coverOrigin);
        _splashMat.Put("amount", amount * (1 - SnowShare));
        _splashMat.Put("light", light);
        _splashMat.Put("cover_origin", coverOrigin);
        _splashMat.Put("anchor", new Vector2(Mathf.PosMod(o.X, SplashBox), Mathf.PosMod(o.Z, SplashBox)));

        int cx = (int)MathF.Floor(worldCam.X) - _originX, cz = (int)MathF.Floor(worldCam.Z) - _originZ;
        float above = cx >= 0 && cz >= 0 && cx < MapSize && cz < MapSize ? _cover[cz * MapSize + cx] - worldCam.Y : 0;
        Sheltered = above > 0.5f;
        Roof = Math.Max(0, above);

        StepHail(dt, w, light, coverOrigin, o);
        StepSand(dt, w, light, coverOrigin);
        StepLightning(dt, camera, w.Thunder && Precipitation > 0.4f);
    }

    private static float Approach(float v, float target, float step) => v < target ? Math.Min(target, v + step) : Math.Max(target, v - step);

    // ---------------- Deckkarte ----------------

    private void UpdateCover(Vector3 camera, float dt)
    {
        int cx = (int)MathF.Floor(camera.X) - MapSize / 2, cz = (int)MathF.Floor(camera.Z) - MapSize / 2;
        if (Math.Abs(cx - _originX) > 6 || Math.Abs(cz - _originZ) > 6)
        {
            // Verschieben: Bekanntes behalten, Neues erst einmal als Dach (kein Regen), dann Zeile für Zeile berechnen
            var old = (float[])_cover.Clone();
            for (int z = 0; z < MapSize; z++)
            for (int x = 0; x < MapSize; x++)
            {
                int ox = x + cx - _originX, oz = z + cz - _originZ;
                _cover[z * MapSize + x] = ox >= 0 && oz >= 0 && ox < MapSize && oz < MapSize ? old[oz * MapSize + ox] : 1e4f;
            }
            _originX = cx;
            _originZ = cz;
            _scanRow = 0;
            _coverDirty = true;
        }
        // Neu durchgehen: gleich wieder, solange Säulen ohne Chunk waren (beim Laden), sonst alle paar Sekunden
        _rescanTimer -= dt;
        if (_scanRow >= MapSize && (_unknown || _rescanTimer <= 0))
        {
            _scanRow = 0;
            _unknown = false;
            _rescanTimer = 4;
        }
        for (int r = 0; r < RowsPerFrame && _scanRow < MapSize; r++, _scanRow++)
        {
            for (int x = 0; x < MapSize; x++)
            {
                float v = Column(_originX + x, _originZ + _scanRow, _lastCamY);
                if (v >= Unknown) _unknown = true;
                int i = _scanRow * MapSize + x;
                if (_cover[i] != v) { _cover[i] = v; _coverDirty = true; }
            }
        }
        if (!_coverDirty) return;
        _coverDirty = false;
        Buffer.BlockCopy(_cover, 0, _coverBytes, 0, _coverBytes.Length);
        _coverImage.SetData(MapSize, MapSize, false, Image.Format.Rf, _coverBytes);
        _coverTexture.Update(_coverImage);
    }

    /// <summary>Oberkante der Deckung einer Säule (Blockoberseite); gesucht ab 80 Blöcke über der Kamera.</summary>
    private float Column(int x, int z, int camY)
    {
        var world = _client.World;
        if (!world.HasChunk(new BlockPos(x, Math.Clamp(camY, 0, WorldConstants.WorldHeight - 1), z).Chunk)) return 1e4f;
        int y = CoreWeather.CoverY(world, x, z, camY + 80);
        if (y < 0) return -1e4f;
        ushort id = world.GetBlock(x, y, z);
        if (!BlockRegistry.IsLiquid(id)) return y + 1f;
        // Bei Ebbe steht das Meer tiefer oder gibt den Grund frei
        while (y > 1 && BlockRegistry.IsLiquid(world.GetBlock(x, y, z)) && !Waters.IsWet(world, x, y, z)) y--;
        return y + (Waters.Fill(world, x, y, z) is > 0 and var fill ? (float)fill : 1f);
    }

    // ---------------- Blitze ----------------

    private void StepLightning(float dt, Vector3 camera, bool thunder)
    {
        Flash = Math.Max(0, Flash - dt * 4.5f);
        if (_boltShow > 0)
        {
            _boltShow -= dt;
            // zwei, drei Mal aufflackern
            _bolt.Visible = _boltShow > 0 && (_boltShow > 0.22 || (_boltShow > 0.1 && _boltShow < 0.16) || _boltShow < 0.05);
            if (_boltShow <= 0) _bolt.Visible = false;
        }
        if (!thunder) return;
        _boltTimer -= dt;
        if (_boltTimer > 0) return;
        _boltTimer = 4 + _rng.NextDouble() * 12;
        Strike(camera);
    }

    /// <summary>Ein Blitz in 60 bis 160 Blöcken Entfernung (auch für den Probelauf, in Blickrichtung).</summary>
    public void Strike(Vector3 camera, Vector3? toward = null)
    {
        double angle = _rng.NextDouble() * Math.PI * 2;
        var dir = toward is { } t ? new Vector3(t.X, 0, t.Z).Normalized() : new Vector3((float)Math.Cos(angle), 0, (float)Math.Sin(angle));
        float dist = 60 + (float)_rng.NextDouble() * 100;
        var ground = camera + dir * dist;
        ground.Y = Math.Max(WorldConstants.SeaLevel, camera.Y - 6);
        var top = ground + new Vector3(0, 120, 0);
        var side = dir.Cross(Vector3.Up).Normalized();

        _boltMesh.ClearSurfaces();
        _boltMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        AddBranch(top, ground, side, 1.1f, 14, true);
        _boltMesh.SurfaceEnd();
        _bolt.Visible = true;
        _boltShow = 0.3;
        Flash = 1;
        Bolts++;
        Struck?.Invoke(dist);
    }

    private void AddBranch(Vector3 from, Vector3 to, Vector3 side, float width, int segments, bool main)
    {
        var prev = from;
        for (int i = 1; i <= segments; i++)
        {
            float f = i / (float)segments;
            var next = from.Lerp(to, f);
            if (i < segments) next += side * (float)(_rng.NextDouble() * 2 - 1) * 6 * (main ? 1 : 0.6f) + new Vector3(0, (float)(_rng.NextDouble() - 0.5) * 3, 0);
            Ribbon(prev, next, side, width * (1 - f * 0.5f));
            if (main && i is 4 or 8 && _rng.NextDouble() < 0.8)
                AddBranch(next, next + new Vector3(0, -(to.Y - next.Y) * -0.35f, 0) + side * (float)(_rng.NextDouble() * 2 - 1) * 25, side, width * 0.45f, 5, false);
            prev = next;
        }
    }

    private void Ribbon(Vector3 a, Vector3 b, Vector3 side, float width)
    {
        var o = side * width * 0.5f;
        _boltMesh.SurfaceAddVertex(a - o); _boltMesh.SurfaceAddVertex(a + o); _boltMesh.SurfaceAddVertex(b + o);
        _boltMesh.SurfaceAddVertex(a - o); _boltMesh.SurfaceAddVertex(b + o); _boltMesh.SurfaceAddVertex(b - o);
    }

    // ---------------- Shader ----------------

    private const string Common = """
        uniform sampler2D cover : filter_nearest, repeat_disable;
        uniform vec2 cover_origin = vec2(0.0);
        uniform float amount = 0.0;
        uniform float light = 1.0;

        float hash(float n) { return fract(sin(n * 12.9898) * 43758.5453); }

        // Oberkante der Deckung an einer Stelle; außerhalb der Karte: Dach (nichts fällt)
        float cover_at(vec2 xz) {
            vec2 uv = (xz - cover_origin) / 64.0;
            if (uv.x < 0.0 || uv.y < 0.0 || uv.x >= 1.0 || uv.y >= 1.0) return 1e4;
            return texture(cover, uv).r;
        }
        """;

    private const string DropShader = "shader_type spatial;\nrender_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;\n" + Common + """
        uniform vec3 box = vec3(34.0, 26.0, 34.0);
        uniform float snow = 0.0;
        uniform vec2 wind = vec2(0.0);
        varying float alpha;
        varying float flake;

        void vertex() {
            float id = float(INSTANCE_ID);
            float h1 = hash(id), h2 = hash(id + 0.37), h3 = hash(id + 0.71);
            // Schnee nimmt jede Flocke als eigenen Teil, Regen jede Schnur; bei wenig Niederschlag fallen nur die ersten
            flake = step(0.5, snow);
            vec3 p = MODEL_MATRIX[3].xyz;
            float fall = mix(10.0, 1.2, snow) * (0.85 + 0.3 * h1);
            p.y -= TIME * fall;
            p.xz += wind * TIME * mix(0.25, 0.8, snow);
            p.x += sin(TIME * (0.9 + h2) + h1 * 6.28) * 0.45 * snow;
            p.z += cos(TIME * (0.7 + h3) + h2 * 6.28) * 0.45 * snow;
            vec3 cam = INV_VIEW_MATRIX[3].xyz;
            vec3 lo = cam - vec3(box.x * 0.5, box.y * 0.45, box.z * 0.5);
            p = lo + mod(p - lo, box);

            float d = length(p.xz - cam.xz) / (box.x * 0.5);
            alpha = (h3 < amount ? 1.0 : 0.0) * (1.0 - smoothstep(0.75, 1.0, d));
            alpha *= p.y > cover_at(p.xz) ? 1.0 : 0.0;
            // dicht vor dem Auge blasser, damit keine Balken durchs Bild ziehen
            alpha *= smoothstep(0.6, 2.0, length(p - cam));

            vec3 to_cam = normalize(cam - p);
            vec3 world;
            if (flake > 0.5) {
                float s = 0.05 + 0.04 * h2;
                world = p + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * s;
            } else {
                vec3 dir = normalize(vec3(-wind.x * 0.03, 1.0, -wind.y * 0.03));
                vec3 side = normalize(cross(dir, to_cam));
                world = p + side * VERTEX.x * 0.022 + dir * VERTEX.y * (0.5 + 0.3 * h2);
            }
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
        }

        void fragment() {
            if (alpha <= 0.0) discard;
            if (flake > 0.5) {
                float d = length(UV - 0.5) * 2.0;
                float a = 1.0 - smoothstep(0.45, 1.0, d);
                ALBEDO = vec3(0.93, 0.95, 1.0) * light;
                ALPHA = a * alpha * 0.9;
            } else {
                float across = 1.0 - abs(UV.x * 2.0 - 1.0);
                float along = smoothstep(0.0, 0.35, UV.y) * smoothstep(1.0, 0.75, UV.y);
                ALBEDO = vec3(0.8, 0.84, 0.9) * light;
                ALPHA = across * along * alpha * 0.5;
            }
        }
        """;

    private const string SplashShader = "shader_type spatial;\nrender_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;\n" + Common + """
        uniform float box = 26.0;
        uniform vec2 anchor = vec2(0.0); // Rest des verschobenen Nullpunkts: So bleibt ein Spritzer auch beim Verschieben auf seinem Fleck
        varying float alpha;

        void vertex() {
            float id = float(INSTANCE_ID);
            float period = 0.45 + 0.25 * hash(id + 0.5);
            float t = TIME / period + hash(id);
            float cycle = floor(t), f = fract(t);
            vec3 cam = INV_VIEW_MATRIX[3].xyz;
            // Fest in der Welt, solange er lebt; das Feld aus Spritzern wiederholt sich und deckt immer das Stück um die Kamera
            vec2 xz = vec2(hash(id * 1.7 + cycle * 3.1), hash(id * 2.3 + cycle * 1.9)) * box - anchor;
            vec2 lo = cam.xz - box * 0.5;
            xz = lo + mod(xz - lo, box);
            float top = cover_at(xz);
            alpha = (hash(id + cycle * 0.13) < amount ? 1.0 : 0.0) * (1.0 - f);
            alpha *= abs(top - cam.y) < 14.0 ? 1.0 : 0.0;
            vec2 off = abs(xz - cam.xz) / (box * 0.5);
            alpha *= 1.0 - smoothstep(0.85, 1.0, max(off.x, off.y)); // am Rand springt er auf die andere Seite, das soll keiner sehen
            float size = 0.05 + f * 0.2;
            vec3 world = vec3(xz.x, top + 0.02, xz.y) + vec3(VERTEX.x, 0.0, VERTEX.y) * size;
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
        }

        void fragment() {
            if (alpha <= 0.0) discard;
            float d = length(UV - 0.5) * 2.0;
            float ring = smoothstep(0.55, 0.8, d) * (1.0 - smoothstep(0.85, 1.0, d));
            ALBEDO = vec3(0.8, 0.84, 0.9) * light;
            ALPHA = ring * alpha * 0.55;
        }
        """;
}
