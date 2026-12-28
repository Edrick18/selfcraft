using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Feuer animiert (Umbau „Alles bewegt sich“, Teil 2): Zeichnet an jedem brennenden Block (<see cref="Flames"/>) bewegte Flammen,
/// glimmende Glut, Funken und Rauch. Die Flammen selbst stehen in FireRenderer.Squares.cs.
/// </summary>
public partial class FireRenderer : Node3D
{
    private const string EmberShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
        uniform float seed = 0.0;

        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
        }

        void fragment() {
            vec2 p = UV * 7.0 + seed * 9.0;
            float glow = noise(p + vec2(TIME * 0.35, -TIME * 0.22)) * 0.6 + noise(p * 2.3 - vec2(TIME * 0.5, 0.0)) * 0.4;
            float pulse = 0.75 + 0.25 * sin(TIME * 2.1 + seed * 6.0 + glow * 6.0);
            float edge = 1.0 - smoothstep(0.32, 0.5, length(UV - 0.5));
            float f = clamp(glow * pulse * 1.4 - 0.25, 0.0, 1.0) * edge;
            ALBEDO = mix(vec3(0.45, 0.04, 0.0), vec3(1.0, 0.55, 0.1), f) * (1.0 + 1.2 * f); // helle Glut leuchtet
            ALPHA = smoothstep(0.05, 0.4, f) * 0.95;
        }
        """;

    /// <summary>
    /// Rauchwolke oder Funke als weiche Scheibe, die zur Kamera zeigt; Farbe und Deckkraft kommen von den Teilchen
    /// (<c>COLOR</c>), <c>light</c> dunkelt den Rauch nachts ab.
    /// </summary>
    private const string PuffShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
        uniform float light = 1.0;
        uniform float hardness = 1.0;
        uniform bool square = false; // Rauch über Feuer: eckige Flächen wie die Flammen
        uniform float billow = 0.0; // Grafik-Plan, Teil 7: Dampf als Wolke aus Ballen statt glatter Scheibe
        uniform float aside = 0.0; // so nah vor den Augen (Blöcke) wird er durchsichtig: Rauch der Grubenlok, durch den man selbst fährt
        varying float seed;

        // ohne sin(x) * 43758: Dessen Rundungsfehler gaben benachbarten Feldern verschiedene Werte für dieselbe Ecke, und im Rauch standen Vierecke
        float hash(vec2 p) {
            vec3 q = fract(vec3(p.x, p.y, p.x) * 0.1031);
            q += dot(q, q.yzx + 33.33);
            return fract((q.x + q.y) * q.z);
        }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
        }

        void vertex() {
            mat4 world = mat4(normalize(INV_VIEW_MATRIX[0]), normalize(INV_VIEW_MATRIX[1]), normalize(INV_VIEW_MATRIX[2]), MODEL_MATRIX[3]);
            world = world * mat4(vec4(cos(INSTANCE_CUSTOM.x), -sin(INSTANCE_CUSTOM.x), 0.0, 0.0), vec4(sin(INSTANCE_CUSTOM.x), cos(INSTANCE_CUSTOM.x), 0.0, 0.0),
                vec4(0.0, 0.0, 1.0, 0.0), vec4(0.0, 0.0, 0.0, 1.0));
            MODELVIEW_MATRIX = VIEW_MATRIX * world;
            seed = INSTANCE_CUSTOM.x;
            MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0), vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
                vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0), vec4(0.0, 0.0, 0.0, 1.0));
        }

        void fragment() {
            float d = clamp(length(UV - 0.5) * 2.0, 0.0, 1.0);
            float soft = square ? 1.0 : pow(1.0 - d, hardness);
            if (billow > 0.0) {
                vec2 q = UV * 3.2 + vec2(seed * 1.7, seed * 2.3);
                float n = noise(q) * 0.6 + noise(q * 2.1 + 5.0) * 0.4;
                soft = clamp(soft * mix(1.0, 0.35 + 1.3 * n, billow), 0.0, 1.0);
                ALBEDO = COLOR.rgb * light * mix(1.0, 0.82 + 0.3 * n, billow);  // Ballen oben heller, dazwischen dunkler
            } else {
                ALBEDO = COLOR.rgb * light;
            }
            ALPHA = COLOR.a * soft;
            if (aside > 0.0) ALPHA *= smoothstep(aside * 0.4, aside, length(VERTEX));
        }
        """;

    private static Shader? _emberShader;
    private static ShaderMaterial? _smokeMaterial, _steamMaterial;
    private const string DriftGroup = "fire_drift";
    private double _driftTimer;

    private readonly ChunkMap _world;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, (ushort Id, Node3D Node, IReadOnlyList<FireSpot> Spots)> _fires = new();

    public FireRenderer(ChunkMap world, WorldRenderer renderer)
    {
        _world = world;
        _renderer = renderer;
    }

    /// <summary>Für den Probelauf: wie viele Feuer gerade gezeichnet werden.</summary>
    public int Count => _fires.Count;

    /// <summary>Alle Feuer mit ihrer Kennung (für die Klänge).</summary>
    public IEnumerable<(BlockPos Pos, ushort Id)> Burning
    {
        get
        {
            foreach (var (pos, fire) in _fires) yield return (pos, fire.Id);
        }
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Brennt oder raucht dieser Block? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => Flames.Of(id).Count > 0 || id == BlockIds.CokeOvenDoorLit;

    /// <summary>FireRenderer.Roof.cs: Im neuen Chunk kann die Decke über einem Feuer liegen, das schon brennt.</summary>
    public void OnChunkLoaded(ChunkPos cp) => LookUpAgain(cp.Origin);

    public void OnChunkUnloaded(ChunkPos cp)
    {
        var gone = new List<BlockPos>();
        foreach (var pos in _fires.Keys)
            if (pos.Chunk == cp) gone.Add(pos);
        foreach (var pos in gone) Remove(pos);
    }

    /// <summary>Ein Block hat sich geändert: Feuer anlegen, ersetzen oder löschen.</summary>
    public void Refresh(BlockPos pos)
    {
        // Abdeckung eines Meilers gesetzt oder weggenommen: sein Rauch steigt jetzt woanders auf
        for (int down = 1; down <= Flames.PitCover; down++)
        {
            var pile = pos.Offset(0, -down, 0);
            if (_world.GetBlock(pile) != BlockIds.CharcoalPitLit) continue;
            Remove(pile);
            Place(pile, BlockIds.CharcoalPitLit);
            break;
        }
        LookUpAgain(pos.X, pos.Y, pos.Z); // FireRenderer.Roof.cs
        ushort id = _world.GetBlock(pos);
        if (_fires.TryGetValue(pos, out var old) && old.Id == id) return;
        Remove(pos);
        Place(pos, id);
    }

    /// <summary>Wo es an diesem Feuer brennt und raucht, bei Öfen und Meilern nach dem Bauwerk ringsum; ein Schornstein darüber zählt hier noch nicht.</summary>
    private IReadOnlyList<FireSpot> SpotsAt(BlockPos pos, ushort id)
    {
        // Koksofen: Rauch oben aus der Mitte des Würfels (die Stelle hängt am Bauwerk, nicht nur am Block)
        if (Flames.CokeOvenSmoke(_world.GetBlock, pos) is { } smoke) return [smoke with { Y = smoke.Y + Flames.CokeChimney }];
        // Bienenkorbofen: Rauch aus dem Schlot im Gewölbe
        if (Flames.KilnSmoke(_world.GetBlock, pos) is { } hive) return [hive];
        // Hochofen: Gichtflamme und Rauch oben auf dem Schacht
        if (Flames.BlastFurnaceTop(_world.GetBlock, pos) is { } top) return [top with { Y = top.Y + Flames.BlastRim }];
        // Zementationsofen: aus dem Schornstein auf dem Dach
        if (Flames.CementationSmoke(_world.GetBlock, pos) is { } flue) return [flue];
        // Steinsarg: die Kohle darunter brennt, der Rauch zieht oben aus dem Schornstein
        if (Flames.CoffinSpots(_world.GetBlock, pos) is { } coffin) return coffin;
        // Meiler: über der Abdeckung
        if (id == BlockIds.CharcoalPitLit) return Flames.PitSmoke(_world.GetBlock, pos) is { } pit ? [pit] : [];
        return Flames.Of(id);
    }

    private void Place(BlockPos pos, ushort id)
    {
        var spots = SpotsAt(pos, id);
        if (spots.Count == 0) return;
        if (RoomSmoke.Rate(id) > RoomSmoke.TorchRate)
        {
            // nicht alle Feuer im selben Bild nachsehen
            var hearth = new Hearth { Way = Flames.FlueOver(_world, pos, spots), Wait = FlueLookSeconds * (0.3 + (uint)pos.GetHashCode() % 100 / 142.0) };
            _hearths[pos] = hearth;
            if (hearth.Way is { } way) spots = Flames.Through(way, pos, id, spots);
        }
        if (!_hearths.TryGetValue(pos, out var through) || through.Way is null) spots = Flames.Under(_world, pos, spots);
        var root = new Node3D();
        AddChild(root);
        uint seed = (uint)HashCode.Combine(pos.X, pos.Y, pos.Z);
        foreach (var spot in spots) Build(root, spot, seed);
        if (id == BlockIds.SmokePanLit) AddSmolder(pos, root, spots[0], seed); // FireRenderer.Smolder.cs
        if (_hearths.TryGetValue(pos, out var smoking) && smoking.Way is not null)
        {
            (smoking.Trail, smoking.Core) = (root.GetNodeOrNull<CpuParticles3D>(TrailName), root.GetNodeOrNull<CpuParticles3D>(CoreName));
            _shareWait = 0;
        }
        _fires[pos] = (id, root, spots);
        AddToColumn(pos);
        root.Position = _renderer.ToLocal(pos);
    }

    private void Remove(BlockPos pos)
    {
        if (_fires.Remove(pos, out var f))
        {
            f.Node.QueueFree();
            RemoveFromColumn(pos);
        }
        _smolders.Remove(pos);
        _hearths.Remove(pos);
    }

    private void Reposition()
    {
        foreach (var (pos, f) in _fires) f.Node.Position = _renderer.ToLocal(pos);
    }

    public override void _Process(double delta)
    {
        // Rauch leuchtet nachts nicht: seine Farbe folgt dem Tageslicht (die Glut darunter bleibt hell)
        float d = Mathf.Clamp(BlockMaterials.Daylight, 0.18f, 1f);
        SmokeMaterial.Put("light", d);
        _trainSmoke?.Put("light", d);
        _gunSmoke?.Put("light", d);
        SteamMaterial.Put("light", Mathf.Clamp(BlockMaterials.Daylight, 0.12f, 1f));
        BeeParticles.Light = d;
        TickSmolders(delta);
        TickHearths(delta); // FireRenderer.Chimney.cs
        TickRoofs(); // FireRenderer.Roof.cs
        // Teil 7: Rauch und Dampf ziehen mit dem Wind (alle halbe Sekunde nachgestellt)
        _driftTimer -= delta;
        if (_driftTimer > 0) return;
        _driftTimer = 0.5;
        var wind = BlockMaterials.WindVelocity;
        foreach (var n in GetTree().GetNodesInGroup(DriftGroup))
            if (n is CpuParticles3D p)
            {
                float pull = p.IsInGroup(PlumeGroup) ? PlumeDrift : 0.5f;
                p.Gravity = new Vector3(wind.X * pull, p.Gravity.Y, wind.Y * pull);
            }
    }

    private static void Build(Node3D root, FireSpot spot, uint seed)
    {
        var at = new Vector3(spot.X / 16f, spot.Y / 16f, spot.Z / 16f);
        float w = spot.Width / 16f, h = spot.Height / 16f;
        float s = seed % 1000 / 1000f;
        switch (spot.Look)
        {
            case FireLook.Flame:
                AddFlame(root, at, w, h, s, 1, new Vector2(spot.Wall.X, spot.Wall.Z), spot.Roof);
                if (w > 0.3f && spot.Bed) root.AddChild(Embers(at + new Vector3(0, 0.01f, 0), w * 1.05f, s));
                break;
            case FireLook.Embers:
                root.AddChild(Embers(at + new Vector3(0, 0.01f, 0), w, s));
                AddFlame(root, at, w * 0.6f, h, s, 0.8f, default, spot.Roof);
                break;
            case FireLook.Steam:
                root.AddChild(Steam(at, w));
                break;
            case FireLook.Bees:
                var bees = BeeParticles.Swarm(at, w, 14);
                bees.AddToGroup(BeeParticles.Loose);
                root.AddChild(bees);
                break;
        }
        if (spot.Plume > 0) AddPlume(root, at, w, spot.Plume); // FireRenderer.Chimney.cs
        else if (spot.Lift > 0) root.AddChild(Wisp(at + new Vector3(0, h, 0), spot.Lift));
        else if (spot.Smoke)
        {
            var from = at + new Vector3(-0.25f * spot.Wall.X, spot.Look == FireLook.Smoke ? 0.05f : h, -0.25f * spot.Wall.Z);
            if (spot.Roof > 0) AddSmokeUnder(root, from, Math.Max(w, 0.3f), spot.Roof, spot.Sides); // FireRenderer.Roof.cs
            else root.AddChild(Smoke(from, Math.Max(w, 0.3f)));
        }
    }

    private static MeshInstance3D Embers(Vector3 center, float size, float seed)
    {
        _emberShader ??= new Shader { Code = EmberShader };
        var mat = new ShaderMaterial { Shader = _emberShader };
        mat.SetShaderParameter("seed", seed);
        return new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(size, size) },
            MaterialOverride = mat,
            Position = center,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static ShaderMaterial SmokeMaterial
    {
        get
        {
            if (_smokeMaterial is null)
            {
                _smokeMaterial = new ShaderMaterial { Shader = new Shader { Code = PuffShader } };
                _smokeMaterial.SetShaderParameter("square", true);
            }
            return _smokeMaterial;
        }
    }

    private static ShaderMaterial SteamMaterial
    {
        get
        {
            if (_steamMaterial is null)
            {
                _steamMaterial = new ShaderMaterial { Shader = new Shader { Code = PuffShader } };
                _steamMaterial.SetShaderParameter("billow", 0.7f);
                _steamMaterial.SetShaderParameter("hardness", 1.4f);
            }
            return _steamMaterial;
        }
    }

    /// <summary>Grafik-Plan, Teil 7: Dampfstöße der Maschine, weiß, schnell größer werdend und verfliegend, im Takt des Kolbens.</summary>
    private static CpuParticles3D Steam(Vector3 at, float width)
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.95f, 0.96f, 0.98f, 0f));
        ramp.SetColor(1, new Color(1f, 1f, 1f, 0f));
        ramp.AddPoint(0.08f, new Color(0.95f, 0.96f, 0.98f, 0.62f));
        ramp.AddPoint(0.45f, new Color(0.97f, 0.97f, 0.99f, 0.22f));
        var grow = new Curve();
        grow.MaxValue = 3;
        grow.AddPoint(new Vector2(0, 0.3f));
        grow.AddPoint(new Vector2(1, 2.6f));
        var p = new CpuParticles3D
        {
            Position = at,
            Amount = 10,
            Lifetime = 1.6,
            Explosiveness = 0.55f, // Stöße statt gleichmäßigem Strom
            Randomness = 0.5f,
            Mesh = new QuadMesh { Size = new Vector2(0.3f, 0.3f), Material = SteamMaterial },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(width * 0.3f, 0.02f, width * 0.3f),
            Direction = Vector3.Up,
            Spread = 40,
            InitialVelocityMin = 0.7f,
            InitialVelocityMax = 1.4f,
            Gravity = new Vector3(0, 0.1f, 0),
            DampingMin = 0.6f,
            DampingMax = 1.2f,
            AngleMin = -180,
            AngleMax = 180,
            AngularVelocityMin = -40,
            AngularVelocityMax = 40,
            ScaleAmountCurve = grow,
            ColorRamp = ramp,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        p.AddToGroup(DriftGroup);
        return p;
    }

    private static CpuParticles3D Smoke(Vector3 at, float width)
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.09f, 0.085f, 0.08f, 0f));
        ramp.SetColor(1, new Color(0.24f, 0.24f, 0.24f, 0f));
        ramp.AddPoint(0.15f, new Color(0.085f, 0.08f, 0.075f, 0.4f));
        ramp.AddPoint(0.6f, new Color(0.18f, 0.18f, 0.18f, 0.17f));
        var grow = new Curve();
        grow.MaxValue = 2;
        grow.AddPoint(new Vector2(0, 0.35f));
        grow.AddPoint(new Vector2(1, 1.6f));
        var smoke = new CpuParticles3D
        {
            Position = at,
            Amount = 12,
            Lifetime = 4.5,
            Randomness = 0.6f,
            Mesh = new QuadMesh { Size = new Vector2(0.3f, 0.3f), Material = SmokeMaterial },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(width * 0.25f, 0.02f, width * 0.25f),
            Direction = Vector3.Up,
            Spread = 12,
            InitialVelocityMin = 0.35f,
            InitialVelocityMax = 0.6f,
            Gravity = new Vector3(0.05f, 0.02f, 0.03f),
            DampingMin = 0.05f,
            DampingMax = 0.12f,
            ScaleAmountCurve = grow,
            ColorRamp = ramp,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        smoke.AddToGroup(DriftGroup);
        return smoke;
    }
}
