using System.Numerics;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content;

/// <summary>Was die Hände gerade tun: die zuletzt gespielten Töne (geglättet) und wie viele Sekunden her das ist. Ohne Ton eine große Zahl.</summary>
public readonly record struct Fingers(float RightNote, float RightSince, float LeftNote, float LeftSince, float Time)
{
    public static readonly Fingers Still = new(72, 99, 48, 99, 0);

    /// <summary>Klingt noch etwas vom Spiel der letzten Sekunden?</summary>
    public bool Busy => MathF.Min(RightSince, LeftSince) < 1.6f;
}

/// <summary>
/// Haltung beim Spielen, im Rahmen der Füße wie <see cref="Figures.BoatMotion"/>: vorn ist −Z, rechts +X, in Blöcken. Dazu, wo das Instrument liegt (Ursprung und Achsen
/// seiner Form, <see cref="Scale"/> Blöcke je Pixel); bei Klavier und Harfe steht es in der Welt, bei der Basstrommel ist es der Schlägel.
/// </summary>
public readonly record struct PlayingPose(Vector3 Right, Vector3 Left, Vector3 At, Vector3 X, Vector3 Y, Vector3 Z, float Scale, float Lean, float Nod)
{
    public bool Holds => Scale > 0;
}

/// <summary>Wie man die Instrumente hält und spielt. Figur und Ich-Sicht fragen beide hier.</summary>
public static class MusicMotion
{
    /// <summary>So weit vor der Mitte der Basstrommel steht, wer sie schlägt.</summary>
    public const double DrumStand = 0.92;

    /// <summary>Mitte des Sitzenden vor Klavier und Harfe, in Pixeln hinter der Rückseite des Instruments.</summary>
    private const float SeatZ = 24 - MusicRules.StoolAhead;

    private static (Vector3 X, Vector3 Y, Vector3 Z) Axes(Vector3 y, Vector3 z)
    {
        y = Vector3.Normalize(y);
        z = Vector3.Normalize(z - y * Vector3.Dot(z, y));
        return (Vector3.Cross(y, z), y, z);
    }

    /// <summary>Hebt die Hand nach dem Anschlag wieder: 0 im Augenblick des Anschlags, 1 in Ruhe.</summary>
    private static float Lift(float since, float pace = 7) => 1 - MathF.Exp(-MathF.Max(0, since) * pace);

    /// <summary><paramref name="own"/>: für den eigenen Körper in der Ich-Sicht, dort liegt das Instrument etwas höher und weiter vorn, damit man es sieht.</summary>
    public static PlayingPose Pose(Instrument kind, in Fingers f, bool own = false)
    {
        float sway = f.Busy ? MathF.Sin(f.Time * 1.7f) : 0, breath = MathF.Sin(f.Time * 1.3f) * 0.004f;
        switch (kind)
        {
            case Instrument.Ocarina:
            {
                // der Schnabel (an der Seite −Z des Modells) liegt an den Lippen, die Hände fassen die Enden von unten, dazwischen sieht man die Löcher
                const float s = 0.036f;
                var mouth = new Vector3(0, 1.555f + breath, -0.25f) + (own ? new Vector3(0, -0.19f, -0.18f) : default);
                var (x, y, z) = Axes(new(0, 0.9f, -0.44f), new(0, -0.44f, -0.9f));
                var at = mouth + (x * 0.9f - y * 0.6f + z * 4) * s;
                float finger = 0.012f * Lift(f.RightSince, 14);
                return new(at - x * 0.185f - y * (0.06f - finger) + z * 0.03f, at + x * 0.185f - y * (0.048f + finger) + z * 0.03f, at, x, y, z, s, 0.02f + 0.02f * sway, 0.05f + 0.03f * sway);
            }
            case Instrument.Recorder:
            {
                var mouth = new Vector3(0, 1.56f + breath, -0.24f) + (own ? new Vector3(0, -0.19f, -0.18f) : default);
                const float s = 0.043f;
                float lower = 0.04f * sway;
                var (x, y, z) = Axes(new(0, 0.66f + lower, 0.75f), new(0, 0.75f, -0.66f));
                float finger = 0.01f * Lift(f.RightSince, 14);
                return new(mouth - y * 8.1f * s + z * (0.0f + finger) + x * -0.03f, mouth - y * 5.1f * s + z * (0.01f - finger) + x * 0.03f, mouth, x, y, z, s, 0.02f, 0.06f + 0.03f * sway);
            }
            case Instrument.FrameDrum:
            {
                var at = new Vector3(-0.13f, 1.14f + breath, -0.45f) + (own ? new Vector3(0, 0.1f, -0.16f) : default);
                const float s = 0.038f;
                var (x, y, z) = Axes(new(0.1f, 1, 0.12f), new(0.62f, 0, own ? 0.5f : -0.2f));
                int stroke = (int)MathF.Round(f.RightNote);
                var spot = at + z * 0.055f + (stroke == 2 ? x * 0.17f + y * 0.1f : stroke == 1 ? x * 0.05f - y * 0.02f : x * 0.02f);
                return new(spot + z * (0.02f + 0.2f * Lift(f.RightSince, 9)) - y * 0.05f * Lift(f.RightSince, 9), at - z * 0.05f - y * 0.1f - x * 0.03f, at, x, y, z, s, 0.02f, 0.03f + 0.04f * sway);
            }
            case Instrument.Lute:
            {
                var foot = new Vector3(0.27f, 0.9f + breath, -0.21f) + (own ? new Vector3(0.03f, 0.2f, -0.2f) : default);
                const float s = 0.052f;
                var (x, y, z) = Axes(new(-0.88f, 0.44f, -0.16f), new(-0.08f, own ? 0.5f : 0.2f, own ? 0.62f - 1.2f : -0.95f));
                float pluck = MathF.Exp(-f.RightSince * 9), fret = System.Math.Clamp((f.LeftNote - 48) / 28, 0, 1);
                var strum = foot + y * (3.2f * s) + z * 0.04f + x * (0.045f - 0.1f * pluck);
                return new(strum + z * 0.015f, foot + y * ((12.2f - 3.8f * fret) * s) - z * 0.035f, foot, x, y, z, s, 0.05f + 0.02f * sway, 0.1f + 0.04f * sway);
            }
            case Instrument.Harp:
            {
                Vector3 At(float note, int side, float since)
                {
                    float t = System.Math.Clamp((note - 34) / 60, 0, 1);
                    var foot = new Vector3(0, (3 + 18 * t) / 16, (5.5f + 7.6f * t - SeatZ) / 16);
                    var head = new Vector3(0, (29 - 5.5f * t) / 16, (3.8f + 9.5f * t - SeatZ) / 16);
                    var p = Vector3.Lerp(foot, head, 0.52f - 0.16f * (1 - t));
                    return p + new Vector3(Models.HarpAside / 16 + side * (0.045f + 0.05f * Lift(since)), 0.01f, 0.04f + 0.05f * Lift(since));
                }
                return new(At(f.RightNote, 1, f.RightSince), At(f.LeftNote, -1, f.LeftSince), default, default, default, default, 0, 0.12f + 0.02f * sway, 0.08f + 0.03f * sway);
            }
            case Instrument.Piano:
            {
                float right = (Models.PianoKeyX((int)MathF.Round(f.RightNote)) - 16) / 16, left = (Models.PianoKeyX((int)MathF.Round(f.LeftNote)) - 16) / 16;
                right = System.Math.Clamp(right, -0.3f, 0.66f);
                left = MathF.Min(System.Math.Clamp(left, -0.66f, 0.3f), right - 0.13f);
                float keys = Models.PianoKeyTop / 16 + 0.045f, z = (Models.PianoKeyFront - 1.5f - SeatZ) / 16;
                return new(new(right, keys + 0.05f * Lift(f.RightSince), z), new(left, keys + 0.05f * Lift(f.LeftSince), z), default, default, default, default, 0, 0.1f + 0.025f * sway, 0.12f + 0.04f * sway);
            }
            default: // Basstrommel
            {
                const float s = 0.056f;
                var head = new Vector3(0.03f, 8.6f / 16, (float)-DrumStand + 4.35f / 16);
                float back = Lift(f.RightSince, 8);
                var fist = new Vector3(0.25f, 0.86f, -0.4f) + new Vector3(0.05f, 0.1f, 0.1f) * back;
                var aim = head + new Vector3(0.12f, 0.14f, 0.24f) * back - fist;
                var (x, y, z) = Axes(aim, new(1, 0, 0));
                return new(fist, new(-0.21f, 1.0f, -0.72f), fist, x, y, z, s, 0.1f - 0.05f * back, 0.1f + 0.03f * sway);
            }
        }
    }
}
