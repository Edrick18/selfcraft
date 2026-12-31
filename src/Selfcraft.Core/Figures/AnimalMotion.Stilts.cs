using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Beine der Monster: anders als bei den Tieren frei im Raum. Man sagt, wo ein Fuß stehen soll, daraus folgen die Winkel. So bleiben die Füße am
/// Boden, wie auch immer sich der Rumpf neigt, dreht oder senkt.
/// </summary>
public static partial class AnimalMotion
{
    /// <summary>Ein Bein: Hüfte, Knie, Fuß. <paramref name="Sideways"/>: Es spreizt sich zur Seite und knickt nach oben (Klüftling) statt nach vorn.</summary>
    private readonly record struct Stilt(Joint Upper, Joint Lower, Joint Foot, bool Sideways);

    /// <summary>Ort eines Fußgelenks über dem Boden (Blöcke, das Wesen läuft auf der Stelle) und seine Drehung; ohne Drehung liegt er wie im Stehen.</summary>
    private readonly record struct Footing(Vector3 At, Quaternion Turn);

    private static readonly Stilt[] ShamblerLegs =
        [new(Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot, false), new(Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot, false)];

    /// <summary>Vorn, Mitte, hinten, je links und rechts.</summary>
    private static readonly Stilt[] CrawlerLegs =
    [
        new(Joint.FrontLeft, Joint.FrontLeftLower, Joint.FrontLeftFoot, true), new(Joint.FrontRight, Joint.FrontRightLower, Joint.FrontRightFoot, true),
        new(Joint.MidLeft, Joint.MidLeftLower, Joint.MidLeftFoot, true), new(Joint.MidRight, Joint.MidRightLower, Joint.MidRightFoot, true),
        new(Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot, true), new(Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot, true),
    ];

    private static Stilt[] StiltsOf(Gait gait) => gait.Kind switch
    {
        GaitKind.Shambler => ShamblerLegs,
        GaitKind.Crawler => CrawlerLegs,
        GaitKind.Spitter => SpitterLegs,
        GaitKind.Scurrier => ScurrierLegs,
        GaitKind.Hulk => HulkLegs,
        >= GaitKind.Bogmaw => RegionalLegs(gait.Kind),
        _ => [],
    };

    /// <summary>Wo ein Fuß in dieser Haltung ist.</summary>
    private static Footing FootOf(AnimalPose pose, Gait gait, in Stilt leg)
    {
        var (hip, knee, foot, trunk) = (gait.At(leg.Upper), gait.At(leg.Lower), gait.At(leg.Foot), gait.At(Joint.Body));
        var (body, upper) = (pose.RotationOf(Joint.Body), pose.RotationOf(leg.Upper));
        var lower = upper * pose.RotationOf(leg.Lower);
        var at = hip + Vector3.Transform(knee - hip, upper) + Vector3.Transform(foot - knee, lower);
        return new Footing(trunk + Vector3.Transform(at - trunk, body) + pose.Offset, body * lower * pose.RotationOf(leg.Foot));
    }

    /// <summary>Merkt sich, wo alle Füße sind. Danach darf sich der Rumpf bewegen; <see cref="StandOn"/> stellt sie wieder hin.</summary>
    private static void FeetOf(AnimalPose pose, Gait gait, Stilt[] legs, Span<Footing> feet)
    {
        for (int i = 0; i < legs.Length; i++) feet[i] = FootOf(pose, gait, legs[i]);
    }

    /// <summary>Beugt alle Beine so, dass die Füße an diesen Orten stehen, egal wie der Rumpf gerade liegt.</summary>
    private static void StandOn(AnimalPose pose, Gait gait, Stilt[] legs, ReadOnlySpan<Footing> feet)
    {
        for (int i = 0; i < legs.Length; i++) Reach(pose, gait, legs[i], feet[i]);
    }

    /// <summary>Beugt ein Bein so, dass der Fuß dort steht. Liegt der Ort zu weit weg, streckt es sich nur in seine Richtung.</summary>
    private static void Reach(AnimalPose pose, Gait gait, in Stilt leg, Footing to)
    {
        var (hip, knee, foot, trunk) = (gait.At(leg.Upper), gait.At(leg.Lower), gait.At(leg.Foot), gait.At(Joint.Body));
        var back = Quaternion.Inverse(pose.RotationOf(Joint.Body));
        var (upper, lower, way) = (knee - hip, foot - knee, trunk + Vector3.Transform(to.At - pose.Offset - trunk, back) - hip);
        float a = upper.Length(), b = lower.Length(), l = System.Math.Clamp(way.Length(), MathF.Abs(a - b) + 0.01f, (a + b) * 0.999f);
        var d = way.LengthSquared() < 1e-8f ? Vector3.Normalize(foot - hip) : Vector3.Normalize(way);
        // Das Bein liegt immer in einer Ebene durch die Hüfte: senkrecht beim Klüftling, nach vorn gerichtet beim Schlickgänger
        bool sideways = leg.Sideways;
        Vector3 Across(Vector3 along) => Vector3.Normalize(sideways ? Vector3.Cross(Vector3.UnitY, along) : Vector3.UnitX - along * along.X);
        var stand = Vector3.Normalize(Vector3.Cross(upper, foot - hip));
        var n = Across(d) * MathF.Sign(Vector3.Dot(stand, Across(Vector3.Normalize(foot - hip))));
        float cos = System.Math.Clamp((a * a + l * l - b * b) / (2 * a * l), -1, 1), sin = MathF.Sqrt(1 - cos * cos);
        var bent = d * cos - Vector3.Cross(n, d) * sin;
        var up = Between(upper / a, stand, bent, n);
        var low = Between(lower / b, stand, Vector3.Normalize(d * l - bent * a), n);
        pose.Turn(leg.Upper, up);
        pose.Turn(leg.Lower, Quaternion.Inverse(up) * low);
        if (gait.Kind == GaitKind.Rimestilt) pose[leg.Foot] = Vector3.Zero; // seine Spitze ist ein Stück mit dem Bein
        else pose.Turn(leg.Foot, Quaternion.Inverse(low) * back * to.Turn);

        // Drehung, die eine Richtung samt ihrer Querachse auf eine andere samt Querachse legt
        static Quaternion Between(Vector3 from, Vector3 side, Vector3 to, Vector3 across)
        {
            static Matrix4x4 Frame(Vector3 a, Vector3 b)
            {
                var c = Vector3.Cross(a, b);
                return new Matrix4x4(a.X, a.Y, a.Z, 0, b.X, b.Y, b.Z, 0, c.X, c.Y, c.Z, 0, 0, 0, 0, 1);
            }
            return Quaternion.CreateFromRotationMatrix(Matrix4x4.Transpose(Frame(from, side)) * Frame(to, across));
        }
    }

    /// <summary>
    /// Weg eines Fußes über einen Umlauf vor und hinter seinem Platz: am Boden gleichmäßig nach hinten, dann gehoben wieder nach vorn. Liefert
    /// (Höhe, Z) in Anteilen: Höhe 0 bis 1, Z von −1 (vorn) bis 1 (hinten).
    /// </summary>
    private static (float Up, float Back) Pace(float p, float duty)
    {
        p -= MathF.Floor(p);
        if (p < duty) return (0, 2 * p / duty - 1);
        float t = (p - duty) / (1 - duty);
        return (MathF.Sin(t * MathF.PI), 1 - 2 * t * t * (3 - 2 * t));
    }
}
