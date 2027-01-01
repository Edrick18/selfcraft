using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game.World;

/// <summary>
/// Grafik-Plan, Teil 7: zeichnet die kleinen Teilchen aus <see cref="ParticleSim"/> und löst sie aus: Splitter und Staub beim Abbauen
/// und wenn ein Block zerfällt, Blätter, die unter Laub herabtrudeln (im Herbst mehr und bunt), Spritzer, wenn der Spieler ins Wasser
/// springt oder hindurchwatet, und Funken beim Schlag auf glühendes Metall. Alle Teilchen stehen in zwei MultiMeshes: deckende
/// (Splitter, Blätter) und weiche (Staub, Tropfen, Funken).
/// </summary>
public partial class ParticleRenderer : Node3D
{
    private const string ShaderHead = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled, {0};

        float hash(vec2 p) {{ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }}

        varying float kind;
        varying float resting;

        void vertex() {{
            // INSTANCE_CUSTOM: Drehung, Art, liegt, Phase. Fliegende Teilchen sehen zur Kamera, liegende liegen flach.
            float s = length(MODEL_MATRIX[0].xyz);
            float a = INSTANCE_CUSTOM.x;
            kind = INSTANCE_CUSTOM.y;
            resting = INSTANCE_CUSTOM.z;
            vec2 v = VERTEX.xy;
            if (kind > 1.5 && kind < 2.5 && resting < 0.5) v.x *= 0.25 + 0.75 * abs(cos(TIME * 3.1 + INSTANCE_CUSTOM.w)); // Blatt dreht sich
            vec2 r = vec2(v.x * cos(a) - v.y * sin(a), v.x * sin(a) + v.y * cos(a)) * s;
            vec3 at = MODEL_MATRIX[3].xyz;
            vec3 world = resting > 0.5 ? at + vec3(r.x, 0.0, r.y) : at + INV_VIEW_MATRIX[0].xyz * r.x + INV_VIEW_MATRIX[1].xyz * r.y;
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
        }}
        """;

    private const string SolidFragment = """
        void fragment() {
            vec2 p = UV - 0.5;
            float shade = 1.0;
            if (kind > 1.5) {
                // Blatt: spitzes Oval mit Mittelrippe und kurzem Stiel
                float w = 0.34 * sqrt(max(0.0, 1.0 - pow(abs(p.y * 2.1), 1.6)));
                bool stem = abs(p.x) < 0.035 && p.y > 0.38;
                if (abs(p.x) > w && !stem) discard;
                shade = abs(p.x) < 0.03 ? 0.78 : 0.9 + 0.2 * (p.x + 0.5) - 0.1 * abs(p.y);
            } else {
                // Splitter: kantiges Stück, eine Ecke abgeschlagen, oben heller
                if (p.x + p.y > 0.62) discard;
                shade = 0.82 + 0.3 * (0.5 - p.y) + 0.06 * hash(floor(UV * 4.0));
            }
            if (COLOR.a < hash(FRAGCOORD.xy * 0.71)) discard; // Ausblenden ohne Sortieren
            ALBEDO = pow(COLOR.rgb * shade, vec3(2.2)); // Farben der Bilder sind sRGB
        }
        """;

    private const string SoftFragment = """
        void fragment() {
            float d = length(UV - 0.5) * 2.0;
            if (d > 1.0) discard;
            float a;
            vec3 c = COLOR.rgb;
            if (kind > 3.5) { a = pow(1.0 - d, 1.6); c = mix(c, vec3(1.0, 0.95, 0.8) * 3.0, pow(1.0 - d, 4.0)); }      // Funke: heller Kern
            else if (kind > 2.5) { a = (1.0 - smoothstep(0.6, 1.0, d)) * 0.9; c *= 1.0 + 0.6 * (1.0 - smoothstep(0.0, 0.5, length(UV - vec2(0.38, 0.36)))); } // Tropfen mit Glanz
            else { a = pow(1.0 - d, 1.5) * (0.55 + 0.45 * hash(floor(UV * 5.0))); }                                     // Staub
            ALBEDO = pow(c, vec3(2.2));
            ALPHA = a * COLOR.a;
        }
        """;

    private const int Stride = 20; // 12 Lage, 4 Farbe, 4 eigene Werte

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly ParticleSim _sim = new(7);
    private readonly Random _rng = new(11);
    private readonly MultiMesh _solid, _soft;
    private readonly float[] _solidBuf = new float[ParticleSim.Capacity * Stride], _softBuf = new float[ParticleSim.Capacity * Stride];
    private readonly Dictionary<ushort, IReadOnlyList<(byte R, byte G, byte B)>> _colors = new();
    private BlockPos? _chipBlock;
    private (byte, byte) _chipLight = (15, 0);
    private double _chipTimer, _wadeTimer, _leafCarry;
    private bool _wasInWater;

    public ParticleRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
        _solid = Layer("depth_draw_opaque", SolidFragment);
        _soft = Layer("blend_mix, depth_draw_never", SoftFragment, priority: 1); // nach dem Wasser, sonst deckt es Spritzer zu
    }

    public float Daylight { get; set; } = 1;

    /// <summary>Für Probelauf und Tests: die Teilchen.</summary>
    public ParticleSim Sim => _sim;

    private MultiMesh Layer(string mode, string fragment, int priority = 0)
    {
        var mat = new ShaderMaterial { Shader = new Shader { Code = string.Format(ShaderHead, mode) + fragment }, RenderPriority = priority };
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = new QuadMesh { Size = Vector2.One, Material = mat },
        };
        mm.InstanceCount = ParticleSim.Capacity;
        mm.VisibleInstanceCount = 0;
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-4096, -4096, -4096), new Vector3(8192, 8192, 8192)),
        });
        return mm;
    }

    private IReadOnlyList<(byte R, byte G, byte B)> ColorsOf(ushort id)
    {
        if (!_colors.TryGetValue(id, out var c)) _colors[id] = c = ParticleSim.BlockColors(id);
        return c;
    }

    private float R(float lo, float hi) => lo + (float)_rng.NextDouble() * (hi - lo);

    private (byte, byte) LightAt(BlockPos p)
    {
        var w = _client.World;
        if (!w.IsLoaded(p.X, p.Y, p.Z)) return (15, 0);
        var (sky, block) = LightRegion.At(w, p.X, p.Y, p.Z);
        return ((byte)sky, (byte)block);
    }

    private const int MaxBursts = 48, MaxLitBursts = 6;
    private int _bursts;
    private (byte, byte) _burstLight;

    /// <summary>Ein Block hat sich geändert: zerfällt er (wird zu Luft oder Wasser), fliegen Splitter, Staub und bei Laub Blätter.</summary>
    public void OnBlockChanged(BlockPos pos, ushort oldBlock, ushort newBlock, Vec3d viewer)
    {
        if (oldBlock == newBlock || oldBlock == BlockIds.Air || BlockRegistry.IsLiquid(oldBlock) || IceGivesWay(pos, oldBlock, newBlock)) return;
        if (newBlock != BlockIds.Air && !BlockRegistry.IsLiquid(newBlock)) return;
        double dx = pos.X + 0.5 - viewer.X, dy = pos.Y + 0.5 - viewer.Y, dz = pos.Z + 0.5 - viewer.Z;
        if (dx * dx + dy * dy + dz * dz > 40 * 40) return;
        var def = BlockRegistry.Get(oldBlock);
        if (def.Render == RenderKind.Invisible) return;
        // Verschwinden viele Blöcke auf einmal, reichen ein paar Dutzend Wolken (mehr Teilchen passen ohnehin nicht), und das Licht
        // dafür auszurechnen ist teuer: nur für die ersten, die übrigen nehmen das letzte
        if (_bursts >= MaxBursts) return;
        if (_bursts++ < MaxLitBursts) _burstLight = LightAt(pos);
        _sim.SpawnLight = _burstLight;
        bool small = def.Render is RenderKind.Plant or RenderKind.Torch or RenderKind.Pebble || Lamps.Is(oldBlock) || Lamps.IsOil(oldBlock) || TorchHolders.Is(oldBlock);
        _sim.Burst(pos, ColorsOf(oldBlock), small ? 8 : 26, ParticleSim.IsDusty(oldBlock));
        if (def.Material == BlockMaterial.Leaves)
            for (int i = 0; i < 4; i++) _sim.Leaf(pos.X + R(0.1f, 0.9f), pos.Y + R(0.2f, 0.8f), pos.Z + R(0.1f, 0.9f), LeafColor(oldBlock));
    }

    /// <summary>Hammerschlag auf den Amboss: auf glühendem Metall stieben Funken.</summary>
    public void OnAnvilStruck(BlockPos anvil, bool glowing)
    {
        if (!glowing) return;
        _sim.SpawnLight = (15, 15);
        _sim.Sparks(anvil.X + 0.5, anvil.Y + Anvils.Top / (float)AnvilWork.Size + 0.06, anvil.Z + 0.5, 14);
    }

    /// <summary>Ein Schlag auf Schlacke: ein paar dunkle Brocken springen ab.</summary>
    public void OnSlagStruck(BlockPos anvil)
    {
        _sim.SpawnLight = LightAt(anvil);
        for (int i = 0; i < 6; i++)
            _sim.Flake(anvil.X + 0.5, anvil.Y + Anvils.Top / (float)AnvilWork.Size + 0.06, anvil.Z + 0.5, R(-1, 1), R(-1, 1), (70, 44, 36));
    }

    /// <summary>Zu schwaches Metall prallt vom Fels ab: ein paar Fünkchen, aber keine Splitter, denn der Block bleibt ganz.</summary>
    public void OnBounced(Vec3d at)
    {
        _sim.SpawnLight = (15, 15);
        _sim.SolderSparks(at.X, at.Y, at.Z, 3);
        BounceSparks++;
    }

    /// <summary>Für den Probelauf: wie oft Metall schon vom Fels abgeprallt ist.</summary>
    public int BounceSparks { get; private set; }

    /// <summary>Am Lötplatz oder im Lötautomaten: ein Rauchwölkchen vom Flussmittel, bei einem frischen Punkt dazu ein paar Fünkchen.</summary>
    public void OnSoldered(Vec3d at, SolderTouch touch)
    {
        var light = LightAt(at.ToBlockPos());
        _sim.SpawnLight = light;
        _sim.SolderSmoke(at.X, at.Y, at.Z, touch == SolderTouch.Blob ? 5 : touch == SolderTouch.Joint ? 3 : 2);
        if (touch != SolderTouch.Joint) return;
        _sim.SpawnLight = (15, 15);
        _sim.SolderSparks(at.X, at.Y, at.Z, 4);
    }

    /// <summary>Amboss-Umbau, Teil G: der Kopf des Hammerwerks schlägt auf; die Funken sprühen an seinem Rand hervor, sonst verdeckt er sie.</summary>
    public void OnHammerStruck(BlockPos anvil, bool glowing)
    {
        if (!glowing) return;
        _sim.SpawnLight = (15, 15);
        _sim.SparkRing(anvil.X + 0.5, anvil.Y + Anvils.Top / (float)AnvilWork.Size + 0.1, anvil.Z + 0.5, 0.26f, 24);
    }

    /// <summary>Der Dampfhammer schlägt auf: ein weiter Kranz aus Funken, wenn das Stück glüht, und Staub vom Boden unter dem Amboss.</summary>
    public void OnSteamHammerStruck(BlockPos anvil, bool glowing)
    {
        _sim.SpawnLight = LightAt(anvil);
        _sim.FlourDust(anvil.X + 0.5, anvil.Y + 0.06, anvil.Z + 0.5, 0.6f, anvil.Y + 0.01, (112, 104, 96), 8);
        if (!glowing) return;
        double top = anvil.Y + Anvils.Top / (float)AnvilWork.Size + 0.1;
        _sim.SpawnLight = (15, 15);
        _sim.SparkRing(anvil.X + 0.5, top, anvil.Z + 0.5, 0.26f, 34);
        _sim.SparkRing(anvil.X + 0.5, top, anvil.Z + 0.5, 0.4f, 22);
    }

    /// <summary>Eine Handmühle mahlt: Mehl rieselt aus der Fuge zwischen den Steinen.</summary>
    public void OnQuernTurned(BlockPos mill, (byte R, byte G, byte B) color)
    {
        _sim.SpawnLight = LightAt(mill);
        // Fuge bei 4,25 Pixeln Höhe, Brett bei 1 Pixel; die Krumen rieseln über den 6 Pixel breiten Bodenstein hinaus
        _sim.FlourDust(mill.X + 0.5, mill.Y + 4.4 / 16, mill.Z + 0.5, 5.2f / 16, mill.Y + 1.1 / 16, color, 4);
    }

    /// <summary>Eine Schaufel eines Wasserrads taucht ein (Spritzer) oder auf (Tropfen).</summary>
    public void OnPaddle(double x, double y, double z, bool entering)
    {
        _sim.SpawnLight = (15, 0);
        if (entering) _sim.Splash(x, y, z, 0.4f); // hoch genug, dass man sie über den Rand einer Rinne sieht
        else _sim.Drip(x, y, z);
    }

    /// <summary>Ein Monster im Licht: Ein dünner dunkler Rauchfaden steigt von Schultern oder Panzer auf.</summary>
    public void OnMonsterSmokes(EntityKind kind, Vec3d at)
    {
        var def = Creatures.Get(kind);
        // Alle Wölkchen kommen fast von derselben Stelle, die langsam wandert: So überdecken sie sich zu einem Faden
        double turn = Time.GetTicksMsec() * 0.0004, wide = def.HalfWidth * 0.5;
        byte grey = (byte)_rng.Next(58, 80);
        // Das Licht dafür zu suchen wäre zu teuer: Er entsteht nur, wo es hell ist
        _sim.Add(new Particle
        {
            Kind = ParticleKind.Dust, R = grey, G = grey, B = (byte)(grey + 4), SkyLight = 12, BlockLight = 12,
            X = at.X + Math.Cos(turn) * wide + R(-0.04f, 0.04f), Y = at.Y + def.Height * 0.95, Z = at.Z + Math.Sin(turn) * wide + R(-0.04f, 0.04f),
            Vx = R(-0.05f, 0.05f), Vy = R(1.1f, 1.4f), Vz = R(-0.05f, 0.05f),
            Life = R(2.2f, 3.2f), Size = R(0.26f, 0.4f), Angle = R(0, MathF.Tau), Spin = R(-1, 1), Phase = R(0, MathF.Tau),
        });
    }

    private (byte R, byte G, byte B) LeafColor(ushort leaf)
    {
        var cs = ColorsOf(leaf);
        var c = cs.Count > 0 ? cs[_rng.Next(cs.Count)] : ((byte)70, (byte)110, (byte)40);
        float autumn = BlockMaterials.Autumn;
        if (autumn <= 0) return c;
        (byte, byte, byte)[] fall = [(196, 92, 30), (214, 160, 40), (156, 58, 28), (170, 120, 50)];
        var t = fall[_rng.Next(fall.Length)];
        float k = autumn * R(0.6f, 1f);
        return ((byte)(c.Item1 + (t.Item1 - c.Item1) * k), (byte)(c.Item2 + (t.Item2 - c.Item2) * k), (byte)(c.Item3 + (t.Item3 - c.Item3) * k));
    }

    /// <summary>Einen Schritt: auslösen, bewegen, zeichnen.</summary>
    public void Step(double delta, PlayerController player)
    {
        float dt = (float)Math.Min(delta, 0.1);
        _sim.Share = GameSettings.Options.Float(GameOptions.Particles);
        _bursts = 0;
        _sandPuffs = Math.Min(MostSandPuffs, _sandPuffs + SandPuffsPerSecond * dt);
        var world = _client.World;
        var eye = player.WorldPosition;

        // Abbauen: alle 0,11 s ein paar Splitter von der getroffenen Fläche
        if (player.BreakProgress > 0 && player.Target is { } hit)
        {
            if (_chipBlock != hit.Block)
            {
                _chipBlock = hit.Block;
                _chipLight = LightAt(hit.Block.Offset(hit.NormalX, hit.NormalY, hit.NormalZ));
                _chipTimer = 0;
            }
            _chipTimer -= dt;
            if (_chipTimer <= 0)
            {
                _chipTimer = 0.11;
                ushort id = world.GetBlock(hit.Block);
                if (id != BlockIds.Air)
                {
                    _sim.SpawnLight = _chipLight;
                    _sim.Chips(hit.Block, hit.NormalX, hit.NormalY, hit.NormalZ, ColorsOf(id), 3, ParticleSim.IsDusty(id));
                }
            }
        }
        else _chipBlock = null;

        // Blätter: Stichproben um den Spieler; Laub mit Luft darunter lässt ab und zu eines fallen
        _leafCarry += 6000 * dt;
        int samples = (int)_leafCarry;
        _leafCarry -= samples;
        float chance = 0.06f + 0.3f * BlockMaterials.Autumn;
        _sim.SpawnLight = (15, 0);
        for (int i = 0; i < samples; i++)
        {
            int x = (int)Math.Floor(eye.X) + _rng.Next(-20, 21), z = (int)Math.Floor(eye.Z) + _rng.Next(-20, 21);
            int y = (int)Math.Floor(eye.Y) + _rng.Next(-6, 16);
            ushort id = world.GetBlock(x, y, z);
            if (id == BlockIds.Air || BlockRegistry.Get(id).Material != BlockMaterial.Leaves || BlockRegistry.IsCutout(id) == false) continue;
            ushort below = world.GetBlock(x, y - 1, z);
            if (below != BlockIds.Air || _rng.NextDouble() > chance) continue;
            _sim.Leaf(x + R(0.15f, 0.85f), y - 0.08, z + R(0.15f, 0.85f), LeafColor(id));
        }

        StepSteam(dt); // ParticleRenderer.Quench.cs

        // Wasser: hineinspringen spritzt nach der Wucht, waten wirft kleine Tropfen
        var feet = eye.ToBlockPos();
        bool inWater = Waters.IsWet(world, feet);
        var vel = player.Body.Velocity;
        if (inWater && !_wasInWater && vel.Y < -1.5)
        {
            _sim.SpawnLight = LightAt(feet.Offset(0, 1, 0));
            _sim.Splash(eye.X, SurfaceY(feet), eye.Z, (float)Math.Clamp(-vel.Y / 14, 0.1, 1));
        }
        _wadeTimer -= dt;
        if (inWater && !Waters.IsWet(world, feet.Offset(0, 1, 0)) && vel.X * vel.X + vel.Z * vel.Z > 2.2 && _wadeTimer <= 0)
        {
            _wadeTimer = 0.22;
            _sim.SpawnLight = (15, 0);
            _sim.Splash(eye.X + vel.X * 0.08, SurfaceY(feet), eye.Z + vel.Z * 0.08, 0.02f);
        }
        _wasInWater = inWater;

        var wind = BlockMaterials.WindVelocity;
        _sim.Update(dt, (x, y, z) => BlockRegistry.IsSolid(world.GetBlock(x, y, z)), (x, y, z) => Waters.IsWet(world, x, y, z), wind.X, wind.Y);
        Draw();
    }

    private double SurfaceY(BlockPos feet)
    {
        if (Waters.IsSea(_client.World, feet.X, feet.Y, feet.Z)) return feet.Y + Waters.Fill(_client.World, feet.X, feet.Y, feet.Z) + 0.02; // Ebbe
        ushort id = _client.World.GetBlock(feet);
        int level = BlockRegistry.FlowLevel(id);
        return feet.Y + (level <= 0 ? 0.9 : 0.9 - level * 0.11);
    }

    private void Draw()
    {
        static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);
        int ns = 0, nf = 0;
        var o = _renderer.Origin;
        foreach (ref readonly var p in _sim.Items)
        {
            bool solid = p.Kind is ParticleKind.Chip or ParticleKind.Leaf or ParticleKind.Flour;
            var buf = solid ? _solidBuf : _softBuf;
            int k = (solid ? ns++ : nf++) * Stride;
            float s = p.Size;
            buf[k] = s; buf[k + 1] = 0; buf[k + 2] = 0; buf[k + 3] = (float)(p.X - o.X);
            buf[k + 4] = 0; buf[k + 5] = s; buf[k + 6] = 0; buf[k + 7] = (float)(p.Y - o.Y);
            buf[k + 8] = 0; buf[k + 9] = 0; buf[k + 10] = s; buf[k + 11] = (float)(p.Z - o.Z);
            float light = p.Kind == ParticleKind.Spark ? 1.6f : Math.Max(Curve(p.SkyLight / 15f * Daylight), Curve(p.BlockLight / 15f) * 0.95f);
            buf[k + 12] = p.R / 255f * light; buf[k + 13] = p.G / 255f * light; buf[k + 14] = p.B / 255f * light; buf[k + 15] = p.Alpha;
            buf[k + 16] = p.Angle; buf[k + 17] = p.Kind == ParticleKind.Flour ? 0 : (float)p.Kind; // Mehlkrumen sehen aus wie Splitter
            buf[k + 18] = p.Resting ? 1 : 0; buf[k + 19] = p.Phase;
        }
        _solid.Buffer = _solidBuf;
        _solid.VisibleInstanceCount = ns;
        _soft.Buffer = _softBuf;
        _soft.VisibleInstanceCount = nf;
    }
}
