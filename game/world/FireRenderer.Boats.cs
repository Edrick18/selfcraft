using Godot;

namespace Selfcraft.Game.World;

/// <summary>Rauch aus den Schornsteinen der Dampfboote: derselbe Stoff wie über Öfen und Feuern, nur dunkler und dichter.</summary>
public partial class FireRenderer
{
    /// <summary>
    /// Kohlenrauch. Die Ballen bleiben in der Welt stehen, wo sie herauskamen, und ziehen mit dem Wind: Ein fahrendes Boot lässt eine Fahne hinter sich.
    /// </summary>
    public static CpuParticles3D FunnelSmoke(Vector3 at, bool heavy = false)
    {
        float soot = heavy ? 0.45f : 1; // unter Last kommt schwerer, rußiger Qualm dazu
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.2f * soot, 0.2f * soot, 0.21f * soot, 0f));
        ramp.SetColor(1, new Color(0.56f, 0.56f, 0.57f, 0f));
        ramp.AddPoint(0.06f, new Color(0.22f * soot, 0.22f * soot, 0.23f * soot, heavy ? 0.9f : 0.72f));
        ramp.AddPoint(0.4f, new Color(0.4f * soot, 0.4f * soot, 0.41f * soot, heavy ? 0.5f : 0.34f));
        var grow = new Curve { MaxValue = 4 };
        grow.AddPoint(new Vector2(0, 0.8f));
        grow.AddPoint(new Vector2(1, 3.2f));
        var smoke = new CpuParticles3D
        {
            Position = at,
            Amount = heavy ? 110 : 64,
            Lifetime = 3.6,
            Randomness = 0.2f,
            LocalCoords = false,
            Mesh = new QuadMesh { Size = Vector2.One * (heavy ? 0.52f : 0.42f), Material = SmokeMaterial },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(0.05f, 0.02f, 0.05f),
            Direction = Vector3.Up,
            Spread = 9,
            InitialVelocityMin = heavy ? 1.2f : 0.7f,
            InitialVelocityMax = heavy ? 1.9f : 1.15f,
            Gravity = new Vector3(0, 0.05f, 0),
            DampingMin = 0.2f,
            DampingMax = 0.35f,
            ScaleAmountCurve = grow,
            ColorRamp = ramp,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Emitting = false,
        };
        smoke.AddToGroup(DriftGroup);
        return smoke;
    }

    /// <summary>Näher als das an den Augen verschwindet der Rauch der Grubenlok (Blöcke): Fahrer und Mitfahrer sehen durch ihn hindurch.</summary>
    private const float SmokeAside = 3.2f;

    private static ShaderMaterial? _trainSmoke;

    /// <summary>
    /// Rauch der Grubenlok, viel weniger als auf den Booten: Ein Ballen beginnt so weit wie der Schornstein, wächst auf knapp einen halben Block und ist
    /// nach gut einer Sekunde verflogen. Er steigt rasch, damit er über die Mitfahrer hinwegzieht.
    /// </summary>
    public static CpuParticles3D TrainSmoke(Vector3 at, bool heavy)
    {
        if (_trainSmoke is null)
        {
            _trainSmoke = new ShaderMaterial { Shader = SmokeMaterial.Shader };
            _trainSmoke.SetShaderParameter("square", true);
            _trainSmoke.SetShaderParameter("aside", SmokeAside);
        }
        var smoke = FunnelSmoke(at, heavy);
        float gray = heavy ? 0.24f : 0.3f, thick = heavy ? 0.62f : 0.32f;
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(gray, gray, gray, 0));
        ramp.SetColor(1, new Color(0.56f, 0.56f, 0.57f, 0));
        ramp.AddPoint(0.08f, new Color(gray, gray, gray, thick));
        ramp.AddPoint(0.45f, new Color(gray * 1.5f, gray * 1.5f, gray * 1.5f, thick * 0.4f));
        smoke.ColorRamp = ramp;
        smoke.Amount = heavy ? 36 : 9;
        smoke.Lifetime = heavy ? 1.5 : 1.2;
        smoke.EmissionBoxExtents = new Vector3(0.02f, 0.01f, 0.02f);
        smoke.Mesh = new QuadMesh { Size = Vector2.One * 0.15f, Material = _trainSmoke }; // wächst auf das 3,2-Fache
        (smoke.InitialVelocityMin, smoke.InitialVelocityMax) = heavy ? (1.7f, 2.3f) : (0.9f, 1.3f);
        return smoke;
    }
}
