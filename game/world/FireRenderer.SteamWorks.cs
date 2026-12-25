using Godot;

namespace Selfcraft.Game.World;

/// <summary>Dampf am Netz: die Fahne eines abblasenden Sicherheitsventils und der Stoß aus dem Auspuff des Dampfhammers. Dazu der kalte Dunst der Gefriertruhe.</summary>
public partial class FireRenderer
{
    /// <summary>Ein dichter Strahl senkrecht nach oben, der sich erst weiter oben zur Wolke ausbreitet.</summary>
    internal static CpuParticles3D ValvePlume()
    {
        var p = SteamCloud(56, 1.5, 0.75f, 0.24f, 0.22f, 3.6f);
        (p.Spread, p.InitialVelocityMin, p.InitialVelocityMax, p.DampingMin, p.DampingMax) = (7, 3.6f, 4.8f, 1.6f, 2.4f);
        p.Emitting = false;
        return p;
    }

    /// <summary>Ein einzelner Stoß; <see cref="CpuParticles3D.Restart"/> löst den nächsten aus.</summary>
    internal static CpuParticles3D ExhaustPuff()
    {
        var p = SteamCloud(12, 0.9, 0.7f, 0.22f, 0.35f, 2.8f);
        (p.Spread, p.InitialVelocityMin, p.InitialVelocityMax, p.DampingMin, p.DampingMax) = (14, 1.6f, 2.6f, 1.6f, 2.6f);
        (p.OneShot, p.Explosiveness, p.Emitting) = (true, 0.85f, false);
        return p;
    }

    /// <summary>
    /// Kalter Dunst aus einer offenen Gefriertruhe: dünn und träge, quillt über den vorderen Rand und sinkt daran hinab. Der Rahmen des Knotens: X längs der
    /// Truhe, +Z zum Betrachter.
    /// </summary>
    internal static CpuParticles3D ColdMist()
    {
        var p = SteamCloud(34, 2.2, 0.26f, 0.3f, 0.6f, 2f);
        (p.EmissionBoxExtents, p.LocalCoords) = (new Vector3(0.72f, 0.03f, 0.2f), true);
        (p.Direction, p.Spread, p.InitialVelocityMin, p.InitialVelocityMax) = (new Vector3(0, 0.25f, 1), 24, 0.16f, 0.34f);
        (p.Gravity, p.DampingMin, p.DampingMax) = (new Vector3(0, -0.34f, 0.05f), 0.02f, 0.08f);
        (p.AngularVelocityMin, p.AngularVelocityMax, p.Emitting) = (-14, 14, false);
        return p;
    }

    private static CpuParticles3D SteamCloud(int amount, double seconds, float thick, float size, float from, float to)
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.95f, 0.96f, 0.98f, 0f));
        ramp.SetColor(1, new Color(1f, 1f, 1f, 0f));
        ramp.AddPoint(0.04f, new Color(0.95f, 0.96f, 0.98f, thick));
        ramp.AddPoint(0.5f, new Color(0.97f, 0.97f, 0.99f, thick * 0.35f));
        var grow = new Curve { MaxValue = to };
        grow.AddPoint(new Vector2(0, from));
        grow.AddPoint(new Vector2(1, to));
        var p = new CpuParticles3D
        {
            Amount = amount, Lifetime = seconds, Randomness = 0.4f,
            Mesh = new QuadMesh { Size = new Vector2(size, size), Material = SteamMaterial },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.03f, 0.02f, 0.03f),
            Direction = Vector3.Up, Gravity = new Vector3(0, 0.1f, 0),
            AngleMin = -180, AngleMax = 180, AngularVelocityMin = -40, AngularVelocityMax = 40,
            ScaleAmountCurve = grow, ColorRamp = ramp, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        p.AddToGroup(DriftGroup);
        return p;
    }
}
