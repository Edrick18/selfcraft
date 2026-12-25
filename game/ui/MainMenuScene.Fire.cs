using System;
using System.Linq;
using Godot;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Der Feuerschein der Kulisse. Blocklicht allein liegt gleichmäßig auf allem; hier kommt eine wirkliche Lichtquelle dazu, die Gras, Giebel und
/// Figur von der Seite anstrahlt, Schatten wirft und flackert. Dazu Rauch, ein Schwarm kleiner Funken und leuchtende Fenster.
/// </summary>
public sealed partial class MenuScene
{
    private static readonly Color Glow = new(1f, 0.52f, 0.2f);

    private const uint Land = 1; // Ebene der Landschaft; das Gerüst des Menüs hat ein eigenes Licht

    private const float FirePower = 6.5f, DoorPower = 2.6f;

    private OmniLight3D? _fire, _door;
    private ShaderMaterial? _halo;
    private Vector3 _hearth;
    private float _flame = 1;
    private ShaderMaterial? _panes;

    /// <summary>Alles anzünden, was über die Feuer des Spiels hinaus leuchtet und raucht.</summary>
    private void Kindle(MenuCamp camp, FireRenderer fires)
    {
        _hearth = Local(camp.Fire) + new Vector3(0.5f, 0.3f, 0.5f);
        AddChild(_fire = new OmniLight3D
        {
            LightColor = Glow, OmniRange = 17, OmniAttenuation = 1.35f, ShadowEnabled = GameSettings.Shadows > 0, ShadowBlur = 1.6f, LightCullMask = Land, ShadowCasterMask = Land,
        });
        AddChild(_door = new OmniLight3D { Position = Local(camp.Door) + new Vector3(0.9f, 1.1f, 0.5f), LightColor = Glow, OmniRange = 9, OmniAttenuation = 1.3f, LightCullMask = Land });

        // die großen Glutwürfel des gewöhnlichen Lagerfeuers bleiben weg, hier steigen viele kleine Funken auf
        foreach (var root in fires.GetChildren())
        foreach (var lot in root.GetChildren().OfType<MultiMeshInstance3D>())
            if (lot.Multimesh.Mesh is BoxMesh) lot.Visible = false;
        AddChild(Tongues(_hearth));
        _halo = Halo(_hearth + Vector3.Up * 0.5f, 7);
        AddChild(Sparks(_hearth + new Vector3(0, 0.5f, 0)));
        Smoke(_hearth + new Vector3(0, 1.1f, 0), 84, 7.5f, 0.3f, 1.1f, true);
        Smoke(Local(camp.Vent) + new Vector3(0.5f, 0.1f, 0.5f), 60, 9, 0.24f, 0.7f, false);

        _panes = new ShaderMaterial { Shader = new Shader { Code = PaneShader } };
        foreach (var (at, wide) in camp.Panes)
            AddChild(new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = _panes, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transform = new Transform3D(wide ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2), Local(at) + new Vector3(0.5f, 0.5f, 0.5f) + (wide ? new Vector3(0, 0, 0.3f) : new Vector3(-0.3f, 0, 0))),
            });
    }

    /// <summary>Lichthof um ein Feuer.</summary>
    private ShaderMaterial Halo(Vector3 at, float size)
    {
        var glow = new ShaderMaterial { Shader = new Shader { Code = HaloShader } };
        AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * size }, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = glow });
        return glow;
    }

    /// <summary>Eine kleine Laterne im Boot, damit auch auf dem dunklen See etwas leuchtet.</summary>
    private void Lantern(Vector3 at)
    {
        var glass = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(3f, 1.7f, 0.6f) };
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.2f, 0.26f, 0.2f), Material = glass }, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Halo(at, 3.2f);
        BlockMaterials.SetBoatLamp(1, at, (_camera.GlobalPosition with { Y = at.Y - 3 } - at).Normalized(), 14, 0.9f);
    }

    /// <summary>Ein Hauch von Feuer: zwei langsame und zwei schnelle Wellen, die nie im Gleichtakt laufen.</summary>
    private void Flicker()
    {
        if (_fire is null) return;
        float t = (float)(_time % 1000);
        _flame = 0.9f + 0.1f * MathF.Sin(t * 2.3f) * MathF.Sin(t * 1.1f + 0.7f) + 0.09f * MathF.Sin(t * 9.7f + MathF.Sin(t * 3.3f) * 2) + 0.05f * MathF.Sin(t * 17.9f);
        _fire.LightEnergy = FirePower * _flame;
        _fire.ShadowEnabled = GameSettings.Shadows > 0;
        // über den Scheiten, sonst läge der ganze Platz in ihrem Schatten; die Schatten zittern mit
        _fire.Position = _hearth + new Vector3(0, 0.95f, 0) + new Vector3(MathF.Sin(t * 7.1f), MathF.Sin(t * 5.3f + 1), MathF.Sin(t * 6.1f + 2)) * 0.035f;
        _door!.LightEnergy = DoorPower * (0.96f + 0.04f * MathF.Sin(t * 6.7f));
        var lake = new Vector3((float)-Math.Cos(MenuCamp.Heading), -0.12f, (float)Math.Sin(MenuCamp.Heading)).Normalized();
        BlockMaterials.SetBoatLamp(0, _hearth + Vector3.Up * 0.6f, lake, 30, 0.55f * _flame); // Schimmer auf dem See
        _halo!.SetShaderParameter("power", _flame * _flame);
        Sign.Burn(_flame);
        _warm?.SetShaderParameter("fire", _hearth);
        _warm?.SetShaderParameter("power", _flame);
    }

    // ---------------- Rauch und Funken ----------------

    /// <summary>Rauch wie über den Schornsteinen der Boote, nur dünner und länger; über dem Lagerfeuer unten vom Feuer beschienen.</summary>
    private void Smoke(Vector3 at, int amount, float life, float size, float speed, bool lit)
    {
        var smoke = FireRenderer.FunnelSmoke(at);
        var ramp = new Gradient();
        ramp.SetColor(0, lit ? new Color(1.5f, 0.62f, 0.26f, 0) : new Color(0.7f, 0.64f, 0.62f, 0));
        ramp.SetColor(1, new Color(0.62f, 0.56f, 0.62f, 0));
        ramp.AddPoint(0.05f, lit ? new Color(1.3f, 0.58f, 0.28f, 0.2f) : new Color(0.74f, 0.66f, 0.64f, 0.26f));
        ramp.AddPoint(0.25f, new Color(0.7f, 0.56f, 0.55f, 0.2f));
        ramp.AddPoint(0.6f, new Color(0.62f, 0.56f, 0.6f, 0.1f));
        var grow = new Curve { MaxValue = 4 };
        grow.AddPoint(new Vector2(0, 0.7f));
        grow.AddPoint(new Vector2(1, 3.4f));
        (smoke.Amount, smoke.Lifetime, smoke.Preprocess) = (amount, life, life);
        ((QuadMesh)smoke.Mesh).Size = Vector2.One * size;
        (smoke.ColorRamp, smoke.ScaleAmountCurve) = (ramp, grow);
        (smoke.InitialVelocityMin, smoke.InitialVelocityMax, smoke.Spread) = (speed * 0.8f, speed * 1.2f, 7);
        (smoke.DampingMin, smoke.DampingMax) = (0.02f, 0.06f);
        smoke.Gravity = new Vector3(0.02f, 0.03f, -0.07f); // zieht langsam nach rechts über den See
        AddChild(smoke);
        smoke.Emitting = true;
    }

    /// <summary>Kleine Zungen zwischen den großen Flammen des Lagerfeuers: unten hell und dicht, nach oben rot und einzeln.</summary>
    private static CpuParticles3D Tongues(Vector3 at)
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(3.4f, 2.3f, 0.8f));
        ramp.SetColor(1, new Color(1.1f, 0.12f, 0.02f, 0));
        ramp.AddPoint(0.3f, new Color(3f, 1.35f, 0.22f));
        ramp.AddPoint(0.7f, new Color(2f, 0.45f, 0.05f));
        var shrink = new Curve();
        shrink.AddPoint(new Vector2(0, 1));
        shrink.AddPoint(new Vector2(1, 0.25f));
        return new CpuParticles3D
        {
            Position = at + new Vector3(0, -0.05f, 0), Amount = 90, Lifetime = 0.95, Preprocess = 1, Randomness = 1, LifetimeRandomness = 0.5,
            Mesh = new QuadMesh { Size = Vector2.One * 0.11f, Material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, DisableFog = true,
            } },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.24f, 0.08f, 0.24f),
            Direction = Vector3.Up, Spread = 7, InitialVelocityMin = 0.7f, InitialVelocityMax = 1.5f, Gravity = Vector3.Zero, RadialAccelMin = -0.9f, RadialAccelMax = -0.3f,
            ScaleAmountMin = 0.6f, ScaleAmountMax = 1.3f, ScaleAmountCurve = shrink, ColorRamp = ramp, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// <summary>Der Schein in der dunstigen Abendluft, in groben Punkten und wenigen Stufen.</summary>
    private const string HaloShader = """
        shader_type spatial;
        render_mode unshaded, blend_add, depth_draw_never, shadows_disabled, fog_disabled;
        uniform float power = 1.0;
        void vertex() {
            MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
        }
        void fragment() {
            vec2 p = (floor(UV * 56.0) + 0.5) / 28.0 - 1.0;
            float f = pow(max(1.0 - length(p), 0.0), 2.4);
            ALBEDO = vec3(1.0, 0.38, 0.1) * f * power * 0.3;
        }
        """;

    /// <summary>Viele winzige Funken, die im Aufwind taumeln und verglühen.</summary>
    private static CpuParticles3D Sparks(Vector3 at)
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(3.2f, 1.7f, 0.5f));
        ramp.SetColor(1, new Color(0.7f, 0.08f, 0.01f, 0));
        ramp.AddPoint(0.35f, new Color(2.6f, 0.95f, 0.18f));
        ramp.AddPoint(0.75f, new Color(1.5f, 0.32f, 0.05f));
        return new CpuParticles3D
        {
            Position = at, Amount = 70, Lifetime = 2.8, Preprocess = 2.8, Randomness = 1, LifetimeRandomness = 0.6,
            Mesh = new BoxMesh { Size = Vector3.One * 0.028f, Material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, DisableFog = true,
            } },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.22f, 0.1f, 0.22f),
            Direction = Vector3.Up, Spread = 16, InitialVelocityMin = 0.7f, InitialVelocityMax = 2.1f, Gravity = new Vector3(0, 0.12f, -0.1f),
            TangentialAccelMin = -0.9f, TangentialAccelMax = 0.9f, RadialAccelMin = -0.2f, RadialAccelMax = 0.25f, DampingMin = 0.15f, DampingMax = 0.5f,
            ColorRamp = ramp, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    // ---------------- Fenster ----------------

    /// <summary>Warmes Licht hinter den Fenstern: im Raum hell, zu den Ecken dunkler, in groben Punkten wie die Blöcke.</summary>
    private const string PaneShader = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled;
        void fragment() {
            vec2 p = (floor(UV * 16.0) + 0.5) / 16.0 - vec2(0.5, 0.45);
            float near = 1.0 - smoothstep(0.1, 0.75, length(p));
            float breathe = 0.94 + 0.06 * sin(TIME * 5.1) * sin(TIME * 2.3);
            ALBEDO = mix(vec3(0.62, 0.2, 0.045), vec3(1.5, 0.78, 0.26), near) * breathe;
        }
        """;

    // ---------------- Figur ----------------

    /// <summary>
    /// Die Figur kennt nur eine Helligkeit. Hier liegt ein zweiter Durchgang darüber, der sie wie die Blöcke beleuchtet: kühles Abendlicht von oben,
    /// warmes vom Feuer auf den Seiten, die zu ihm zeigen.
    /// </summary>
    private const string WarmShader = """
        shader_type spatial;
        render_mode unshaded, blend_mul, depth_draw_never, shadows_disabled;
        uniform vec3 fire;
        uniform float power = 1.0;
        uniform vec3 dusk = vec3(0.2, 0.19, 0.27);
        varying vec3 at;
        varying vec3 n;
        void vertex() {
            at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            n = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
        }
        void fragment() {
            vec3 d = fire - at;
            float dist = length(d);
            float toward = max(dot(n, d / dist) * 0.85 + 0.15, 0.0);
            ALBEDO = dusk * (0.75 + 0.25 * n.y) + vec3(1.35, 0.66, 0.26) * toward * power * (1.0 - smoothstep(1.0, 7.0, dist));
        }
        """;

    private ShaderMaterial? _warm;

    private void Warm(PlayerModel figure)
    {
        _warm ??= new ShaderMaterial { Shader = new Shader { Code = WarmShader } };
        figure.SetBrightness(1);
        foreach (var part in figure.FindChildren("*", nameof(MeshInstance3D), true, false)) ((MeshInstance3D)part).MaterialOverlay = _warm;
    }
}
