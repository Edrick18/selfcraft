using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Womit ein Fisch schwimmt: mit dem Schwanz, wie ein Aal mit dem ganzen Leib, oder als Scheibe, die sich auf und ab wellt.</summary>
public enum FishGait : byte { Tail, Eel, Flat }

/// <summary>
/// Wie sich ein Fisch bewegt, ohne Godot: Eine Welle läuft vom Kopf zur Schwanzflosse, je schneller, desto rascher und weiter. Im Stand
/// rudern die Brustflossen. Dazu der Sprung aus dem Wasser und das Zappeln an Land.
/// </summary>
public static class FishMotion
{
    /// <summary>Dauer eines Sprungs in Sekunden und seine Höhe über der Wasserfläche in Fischlängen (höchstens in Blöcken).</summary>
    public const double JumpSeconds = 0.62;

    /// <summary>So lange braucht er vorher aus der Tiefe bis zur Fläche.</summary>
    public const double RiseSeconds = 0.3;
    private const float JumpLengths = 1.5f, JumpMost = 1.1f;

    /// <summary>Schwanzschläge je Sekunde im Stand und dazu je Fischlänge, die er in der Sekunde schwimmt.</summary>
    private const double BeatIdle = 0.7, BeatPerLength = 0.75, BeatMost = 7;

    /// <summary>Um so viel rückt die Welle in <paramref name="dt"/> Sekunden vor (Umläufe).</summary>
    public static double Advance(double length, double speed, double dt) =>
        System.Math.Min(BeatMost, BeatIdle + BeatPerLength * speed / System.Math.Max(0.1, length)) * dt;

    /// <summary>
    /// Setzt die Haltung. <paramref name="phase"/>: Stand der Welle (<see cref="Advance"/>), <paramref name="speed"/> in Fischlängen je Sekunde,
    /// <paramref name="turn"/>: Drehung nach links in Bogenmaß je Sekunde (er krümmt sich in die Kurve), <paramref name="dry"/> 0 bis 1: zappelt.
    /// </summary>
    public static void Set(AnimalPose pose, double phase, double speed, double turn, double time, int seed, float dry = 0, FishGait gait = FishGait.Tail)
    {
        pose.Clear();
        float go = Coat.Step(0.1f, 4f, (float)speed);
        float wave = 0.07f + 0.17f * go + 0.4f * dry;
        float bend = System.Math.Clamp((float)turn * 0.07f, -0.4f, 0.4f);
        double at = phase * System.Math.Tau;
        float Swing(double behind) => (float)System.Math.Sin(at - behind);
        switch (gait)
        {
            case FishGait.Eel: // die Welle beginnt schon am Kopf und ist kürzer als der Leib
                wave = 0.2f + 0.24f * go + 0.4f * dry;
                pose[Joint.Body] = new Vector3(0, wave * 1.1f * Swing(0), 0);
                pose[Joint.Head] = new Vector3(0, bend - wave * 1.7f * Swing(-0.9), 0);
                pose[Joint.Tail] = new Vector3(0, -bend - wave * 1.9f * Swing(1.5), 0);
                pose[Joint.TailTip] = new Vector3(0, -bend - wave * 2.1f * Swing(2.9), 0);
                pose[Joint.Beard] = new Vector3(0, -bend - wave * 1.6f * Swing(4.0), 0);
                break;
            case FishGait.Flat: // liegend, darum geht dieselbe Welle auf und ab; in Ruhe liegt er ganz still
                wave = 0.2f * go + 0.4f * dry;
                pose[Joint.Body] = new Vector3(wave * 0.35f * Swing(0), 0, 0);
                pose[Joint.Head] = new Vector3(-wave * 0.55f * Swing(-0.5), bend * 0.4f, 0);
                pose[Joint.Tail] = new Vector3(-wave * 0.9f * Swing(1.0), -bend, 0);
                pose[Joint.TailTip] = new Vector3(-wave * 1.3f * Swing(1.9), -bend, 0);
                pose[Joint.Beard] = new Vector3(-wave * 1.5f * Swing(2.7), -bend * 0.6f, 0);
                break;
            default:
                pose[Joint.Body] = new Vector3(0, wave * 0.35f * Swing(0), 0);
                pose[Joint.Head] = new Vector3(0, bend * 0.6f - wave * 0.55f * Swing(-0.5), 0);
                pose[Joint.Tail] = new Vector3(0, -bend - wave * 0.9f * Swing(1.0), 0);
                pose[Joint.TailTip] = new Vector3(0, -bend - wave * 1.35f * Swing(1.9), 0);
                pose[Joint.Beard] = new Vector3(0, -bend * 0.6f - wave * 1.7f * Swing(2.7), 0);
                break;
        }

        // Brustflossen: im Stand rudern sie, bei Fahrt liegen sie an
        float row = (float)System.Math.Sin(time * 4.2 + seed) * 0.3f * (1 - go), fold = 0.75f * go;
        if (gait == FishGait.Flat) (row, fold) = (row * 0.4f + 0.35f, 0);
        pose[Joint.WingLeft] = new Vector3(0, fold, -0.35f + row);
        pose[Joint.WingRight] = new Vector3(0, -fold, 0.35f - row);
        // Kiemen: das Maul geht langsam auf und zu, an Land schnappt es
        float gulp = MathF.Max(0, (float)System.Math.Sin(time * (dry > 0 ? 9 : 2.1) + seed * 1.3));
        pose[Joint.Jaw] = new Vector3(-(0.05f + 0.3f * dry) * gulp, 0, 0);
    }

    /// <summary>Höhe über der Wasserfläche und Neigung (positiv: Nase hoch) im Sprung, <paramref name="t"/> von 0 bis 1.</summary>
    public static (float Up, float Pitch) Jump(double t, double length)
    {
        t = System.Math.Clamp(t, 0, 1);
        float top = MathF.Min(JumpMost, JumpLengths * (float)length);
        return (top * (float)(4 * t * (1 - t)), (float)System.Math.Cos(t * System.Math.PI) * 0.95f);
    }
}
