using System.Numerics;
using Selfcraft.Core.Players;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Haltung einer Geste in einem Augenblick. Die Hände stehen im Rahmen des Rumpfs: x von der Körpermitte nach außen (für beide Seiten gleich),
/// y über dem Schultergelenk, z nach vorn negativ; null lässt den Arm, wie er ist. Winkel in Bogenmaß.
/// </summary>
public readonly record struct GesturePose(Vector3? Right, Vector3? Left)
{
    /// <summary>Kopf: heben (positiv) oder senken, nach links drehen (positiv), zur Seite neigen.</summary>
    public float HeadPitch { get; init; }
    public float HeadYaw { get; init; }
    public float HeadRoll { get; init; }

    /// <summary>So weit neigt sich der Rumpf aus der Hüfte nach vorn.</summary>
    public float Lean { get; init; }

    /// <summary>So weit heben sich beide Schultern (Blöcke).</summary>
    public float Shoulders { get; init; }
}

/// <summary>Die Bewegungen der Gesten. Reine Rechnung, damit Prüfungen sie ohne Bild ansehen können.</summary>
public static class GestureMotion
{
    /// <summary>So lange dauert es, bis die Figur die Haltung eingenommen hat, und bis sie sie wieder verlässt (Sekunden).</summary>
    public const double EaseIn = 0.25, EaseOut = 0.3;

    /// <summary>Wie weit die Figur in der Geste ist (0 bis 1), <paramref name="t"/> Sekunden nach dem Anfang.</summary>
    public static double Weight(Gesture gesture, double t)
    {
        if (Gestures.Of(gesture) is not { } info || t <= 0 || t >= info.Seconds) return 0;
        double w = System.Math.Min(1, System.Math.Min(t / EaseIn, (info.Seconds - t) / EaseOut));
        return w * w * (3 - 2 * w);
    }

    /// <summary>Bewegt sich der Kopf für sich? Dann braucht die Figur ein Gelenk am Hals.</summary>
    public static bool MovesHead(Gesture gesture) => gesture is not (Gesture.None or Gesture.Point or Gesture.Clap);

    /// <summary>Welche Arme die Geste führt; was sie halten, ist solange weggesteckt.</summary>
    public static (bool Right, bool Left) Arms(Gesture gesture)
    {
        var pose = At(gesture, 0.5, 0);
        return (pose.Right is not null, pose.Left is not null);
    }

    /// <param name="aim">Wie hoch gezeigt wird (nur beim Zeigen): der Blick des Spielers, positiv nach oben.</param>
    public static GesturePose At(Gesture gesture, double t, float aim)
    {
        float Beat(double perSecond, double shift = 0) => (float)System.Math.Sin((t * perSecond + shift) * 2 * System.Math.PI);
        switch (gesture)
        {
            case Gesture.Wave:
                return new(new Vector3(0.51f + 0.12f * Beat(1.8), 0.46f - 0.03f * MathF.Abs(Beat(1.8)), -0.16f), null) { HeadRoll = -0.06f, HeadPitch = 0.05f };
            case Gesture.Cheer:
            {
                float up = 0.58f + 0.07f * Beat(2.8);
                return new(new Vector3(0.36f, up, -0.1f), new Vector3(0.36f, up, -0.1f)) { HeadPitch = 0.22f, Lean = -0.05f };
            }
            case Gesture.Nod:
                return new(null, null) { HeadPitch = -0.17f + 0.17f * (float)System.Math.Cos(t * 1.5 * 2 * System.Math.PI) - 0.03f };
            case Gesture.Shake:
                return new(null, null) { HeadYaw = 0.5f * Beat(1.4), HeadPitch = -0.04f };
            case Gesture.Bow:
                return new(new Vector3(0.02f, -0.36f, -0.21f), null) { Lean = 0.72f, HeadPitch = -0.22f };
            case Gesture.Point:
            {
                float at = System.Math.Clamp(aim, -1.2f, 1.2f);
                return new(new Vector3(0.24f, 0.67f * MathF.Sin(at), -0.67f * MathF.Cos(at)), null);
            }
            case Gesture.Laugh:
            {
                float shake = 0.035f * Beat(4.5);
                return new(new Vector3(0.09f, -0.42f, -0.24f), new Vector3(0.09f, -0.36f, -0.24f)) { Lean = -0.1f + shake, HeadPitch = 0.2f - 1.5f * shake, Shoulders = 0.012f * Beat(4.5) };
            }
            case Gesture.Clap:
            {
                float apart = 0.03f + 0.13f * (0.5f + 0.5f * Beat(2.6, 0.25));
                return new(new Vector3(apart, -0.2f, -0.42f), new Vector3(apart, -0.2f, -0.42f)) { Lean = 0.03f };
            }
            case Gesture.Shrug:
                return new(new Vector3(0.55f, -0.26f, -0.26f), new Vector3(0.55f, -0.26f, -0.26f)) { Shoulders = 0.045f, HeadRoll = 0.14f, HeadPitch = -0.05f };
            default:
                return default;
        }
    }
}
