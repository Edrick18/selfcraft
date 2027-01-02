using System.Numerics;
using Selfcraft.Core.Content;

namespace Selfcraft.Core.Figures;

/// <summary>Was eine Figur auf Ski, Kufen oder im Ballon gerade tut; daraus macht <see cref="TravelMotion"/> die Haltung.</summary>
/// <param name="Speed">Tempo in Blöcken je Sekunde.</param>
/// <param name="Turn">Drehung der Fahrt, positiv nach links.</param>
/// <param name="Stride">Takt der Schritte, läuft von 0 bis 1.</param>
/// <param name="Push">Wie sehr er sich selbst schiebt (0 bis 1).</param>
/// <param name="Brake">Wie stark er bremst (0 bis 1).</param>
/// <param name="Fallen">Wie weit er liegt (0 bis 1).</param>
public readonly record struct SkimState(ushort Gear, double Speed, float Turn, float Stride, float Push, float Brake, float Fallen, bool Poles);

/// <summary>Haltungen auf Ski und Schlittschuhen und im Korb des Ballons, wie <see cref="BoatMotion"/> von den Füßen aus (vorn ist −Z).</summary>
public static class TravelMotion
{
    /// <summary>Dicke von Ski und Kufe unter der Sohle (Blöcke).</summary>
    public const float SkiRise = 1.05f / 16, SkateRise = 2.3f / 16;

    private const float Stand = 0.76f;

    private static float Mix(float a, float b, float t) => a + (b - a) * t;

    /// <summary>Wie weit sich der ganze Körper in die Kurve legt (Bogenmaß, positiv nach links).</summary>
    public static float Bank(in SkimState s) => System.Math.Clamp((float)(s.Turn * s.Speed) * 0.035f, -0.5f, 0.5f) * (1 - s.Fallen);

    /// <summary>Wie weit die Spitzen zueinander zeigen: der Schneepflug.</summary>
    public static float ToeIn(in SkimState s) => TravelIds.IsSkis(s.Gear) ? 0.34f * s.Brake : 0;

    public static SeatPose Pose(in SkimState s)
    {
        var up = TravelIds.IsSkis(s.Gear) ? Skiing(s) : Skating(s);
        if (s.Fallen <= 0) return up;
        // auf dem Hosenboden, die Beine voraus, die Hände hinten aufgestützt
        float f = s.Fallen;
        return new SeatPose(Mix(up.HipHeight, 0.17f, f), Mix(up.Lean, -0.32f, f), Mix(up.Twist, 0.12f, f),
            Vector3.Lerp(up.HandRight ?? default, new Vector3(0.44f, 0.12f, 0.36f), f), Vector3.Lerp(up.HandLeft ?? default, new Vector3(-0.46f, 0.12f, 0.3f), f),
            Vector3.Lerp(up.FootRight, new Vector3(0.2f, 0.16f, -0.62f), f), Vector3.Lerp(up.FootLeft, new Vector3(-0.16f, 0.1f, -0.66f), f), false, Mix(up.Splay, 0.2f, f));
    }

    /// <summary>Länge eines Skistocks vom Griff bis zur Spitze.</summary>
    public const float PoleLong = 18.4f / 16;

    /// <summary>Wohin die Spitze des Stocks zeigt: beim Schieben schräg hinten im Schnee, in der Hocke unter dem Arm nach hinten, beim Bremsen seitlich.</summary>
    public static Vector3 Pole(in SkimState s, int side, Vector3 hand)
    {
        float tuck = System.Math.Clamp((float)(s.Speed - 3) / 11, 0, 1) * (1 - s.Brake * 0.6f);
        float down = System.Math.Clamp(hand.Y / PoleLong, 0.05f, 0.995f); // so steil, dass die Spitze den Schnee gerade berührt
        float flat = MathF.Sqrt(1 - down * down), aside = 0.18f + 0.5f * s.Brake;
        var planted = Vector3.Normalize(new Vector3(side * aside, 0, 1)) * flat - new Vector3(0, down, 0);
        var tucked = Vector3.Normalize(new Vector3(side * 0.14f, -0.1f, 1));
        var fallen = Vector3.Normalize(new Vector3(side * 0.9f, -0.02f, 0.5f));
        var way = Vector3.Lerp(planted, tucked, tuck * (1 - s.Push));
        return Vector3.Normalize(Vector3.Lerp(way, fallen, s.Fallen));
    }

    /// <summary>Wie weit sich beim Schieben die Ferse des hinteren Schuhs vom Ski hebt (Bogenmaß); die Bindung hält nur die Zehen.</summary>
    public static float Heel(in SkimState s, float behind) => TravelIds.IsSkis(s.Gear) ? 0.62f * s.Push * (1 - s.Fallen) * System.Math.Clamp(behind / 0.45f, 0, 1) : 0;

    private static SeatPose Skiing(SkimState s)
    {
        float fast = System.Math.Clamp((float)(s.Speed - 3) / 11, 0, 1), swing = MathF.Sin(s.Stride * MathF.Tau) * s.Push, lift = MathF.Max(0, MathF.Cos(s.Stride * MathF.Tau)) * s.Push;
        float tuck = fast * (1 - s.Brake * 0.6f), turn = System.Math.Clamp(s.Turn * 0.05f, -0.09f, 0.09f);
        float wide = Mix(0.125f, 0.15f, tuck) + 0.1f * s.Brake;
        float hip = Mix(Stand - 0.03f, 0.53f, tuck) - 0.1f * s.Brake - 0.03f * MathF.Abs(swing);
        // Diagonalschritt: Fuß und Hand gegengleich; in der Kurve geht der innere Ski voraus. Die Hüfte bleibt hinter den Füßen, sonst knickten die Knöchel ein
        float ahead = -Mix(0.05f, 0.17f, tuck) - 0.05f * s.Brake;
        var right = new Vector3(wide, SkiRise + 0.03f * lift, ahead + 0.25f * swing - turn);
        var left = new Vector3(-wide, SkiRise + 0.03f * MathF.Max(0, -MathF.Cos(s.Stride * MathF.Tau)) * s.Push, ahead - 0.25f * swing + turn);
        Vector3 Hand(int side)
        {
            float reach = -side * swing;
            var rest = Vector3.Lerp(new Vector3(side * 0.36f, 0.88f, -0.3f), new Vector3(side * 0.24f, 0.78f, -0.44f), tuck);
            var stride = new Vector3(side * 0.33f, 0.9f + 0.1f * MathF.Max(0, reach), -0.12f + 0.38f * -reach);
            return Vector3.Lerp(rest, stride, s.Push);
        }
        return new SeatPose(hip, Mix(0.2f, 0.72f, tuck) + 0.1f * s.Push - 0.14f * s.Brake, 0, Hand(1), Hand(-1), right, left, false, 0.05f);
    }

    private static SeatPose Skating(SkimState s)
    {
        float fast = System.Math.Clamp((float)s.Speed / 9, 0, 1), swing = MathF.Sin(s.Stride * MathF.Tau), push = s.Push * MathF.Min(1, fast * 2 + 0.3f);
        float outR = MathF.Max(0, swing) * push, outL = MathF.Max(0, -swing) * push; // abwechselnd stößt ein Fuß nach außen und hinten ab
        float wide = 0.1f + 0.05f * (1 - push);
        var right = new Vector3(wide + 0.26f * outR, SkateRise + 0.1f * outR * outR, 0.03f + 0.3f * outR + 0.05f * s.Brake);
        var left = new Vector3(-wide - 0.26f * outL, SkateRise + 0.1f * outL * outL, 0.03f + 0.3f * outL - 0.16f * s.Brake);
        Vector3 Hand(int side)
        {
            float fore = side * swing * push;
            return new Vector3(side * (0.36f - 0.1f * MathF.Max(0, fore)), 0.84f + 0.1f * MathF.Abs(fore), -0.06f - 0.34f * fore - 0.1f * (1 - push));
        }
        return new SeatPose(Mix(Stand - 0.02f, 0.62f, fast * (0.5f + 0.5f * push)) + SkateRise * 0.5f - 0.06f * s.Brake, Mix(0.08f, 0.42f, fast * (0.4f + 0.6f * push)) - 0.1f * s.Brake, 0.1f * swing * push,
            Hand(1), Hand(-1), right, left, false, 0.06f + 0.1f * MathF.Max(outR, outL));
    }

    /// <summary>
    /// Im Korb: die Hände am Rand; wer heizt, greift mit der rechten über sich zum Blasebalg. <paramref name="ahead"/>: so weit vor ihm ist der Rand (Blöcke),
    /// <paramref name="handle"/>: wo der Griff hängt, von seinen Füßen aus, oder null; <paramref name="pump"/>: 0 oben, 1 gezogen.
    /// </summary>
    public static SeatPose Aloft(float ahead, Vector3? handle, float pump)
    {
        const float rim = 0.97f;
        float z = -System.Math.Clamp(ahead, 0.3f, 0.52f);
        Vector3 right = new(0.24f, rim, z), left = new(-0.24f, rim, z);
        if (handle is { } h)
        {
            var at = h with { Y = h.Y - 0.14f * pump };
            var shoulder = new Vector3(BoatMotion.ShoulderSide, Stand + BoatMotion.ShoulderAboveHip, 0);
            var way = at - shoulder;
            float most = BoatMotion.ArmReach * 0.97f;
            right = way.Length() > most ? shoulder + way * (most / way.Length()) : at;
        }
        return new SeatPose(Stand, 0.05f, 0, right, left, new Vector3(0.1f, 0, 0.03f), new Vector3(-0.1f, 0, 0.03f), false, 0.06f);
    }
}
