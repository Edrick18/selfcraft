using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Effects;

/// <summary>
/// Bewegung einer Angelrute, ohne Godot: wie weit die Hand sie neigt und wie sie sich biegt. Beides federt; schwingt die Hand, hinkt die
/// Spitze nach. Der Zug an der Schnur kommt vom Server, die eigene Hand wirkt sofort. Winkel in Bogenmaß.
/// </summary>
public sealed class RodMotion
{
    /// <summary>Neigung vom Lot nach vorn: in Ruhe, ausgeholt, am Ende des Wurfs, beim Ziehen und beim Nachgeben am Fisch.</summary>
    public const float Rest = 1.0f, Back = -0.5f, Thrown = 1.42f, Pulling = 0.64f, Yielding = 1.18f;

    /// <summary>So lange schwingt sie beim Wurf nach vorn, und so lange reißt der Anschlag sie hoch.</summary>
    private const double ThrowSeconds = 0.17, JerkSeconds = 0.2;

    private const double Step1 = 1.0 / 120;

    private double _lean = Rest, _leanSpeed, _bendX, _bendZ, _bendXSpeed, _bendZSpeed, _throw, _jerk;

    /// <summary>Neigung vom Lot nach vorn.</summary>
    public float Lean => (float)_lean;

    /// <summary>
    /// Biegung im Rahmen der Rute (sie steht entlang +Y, vorn und unten ist −Z): nach rechts und nach hinten. Länge 1 ist so krumm, wie die Rute
    /// wird, bevor die Schnur reißt.
    /// </summary>
    public (float X, float Z) Bend => ((float)_bendX, (float)_bendZ);

    public float BendAmount => (float)System.Math.Sqrt(_bendX * _bendX + _bendZ * _bendZ);

    /// <summary>So steil steht sie, wenn dicht vor dem Angler jemand sitzt: eine Spur zurückgelehnt, über ihn hinweg.</summary>
    public const float Upright = -0.12f;

    /// <summary>So nah (Blöcke) ist jemand der Rute im Weg, und so viel Platz braucht er nach jeder Seite.</summary>
    private const double Crowded = 1.7, Elbows = 0.62;

    /// <summary>Wie sehr die Rute jemandem ausweicht, der davor sitzt: 0 gar nicht, 1 steht sie steil (<see cref="InTheWay"/>).</summary>
    public double Over { get; set; }

    /// <summary>Wo jemand vom Angler aus sitzt: Winkel aus der Blickrichtung <paramref name="yaw"/> nach links (rechts: unter 0) und Abstand; null, wenn er nicht nah ist.</summary>
    private static (double At, double Far)? Near(Vec3d angler, double yaw, Vec3d other)
    {
        double x = other.X - angler.X, z = other.Z - angler.Z, far = System.Math.Sqrt(x * x + z * z);
        return far is < 0.1 or > Crowded ? null : (System.Math.IEEERemainder(System.Math.Atan2(-x, -z) - yaw, 2 * System.Math.PI), far);
    }

    /// <summary>Wie sehr dieser Jemand der Rute im Weg ist (0 bis 1). Die Hand ist rechts: Dort stört er schon, wenn man weiter an ihm vorbeischaut.</summary>
    public static double InTheWay(Vec3d angler, double yaw, Vec3d other) =>
        Near(angler, yaw, other) is { } n ? System.Math.Clamp(System.Math.Min((n.At + 1.25) / 0.2, (0.65 - n.At) / 0.2), 0, 1) : 0;

    /// <summary>
    /// Um so viel zur Seite (links über 0) sieht man an ihm vorbei; dort hängt der Fang. Sitzt er genau davor, geht es rechts vorbei.
    /// </summary>
    public static double Past(Vec3d angler, double yaw, Vec3d other)
    {
        if (Near(angler, yaw, other) is not { } n) return 0;
        double need = System.Math.Asin(System.Math.Min(1, Elbows / n.Far));
        return System.Math.Abs(n.At) >= need ? 0 : n.At > -0.2 ? n.At - need : n.At + need;
    }

    /// <summary>So viel höher (Bogenmaß) hebt die Hand die Rute mit dem Fang daran.</summary>
    public double Lift { get; set; }

    /// <summary>Schwung nach vorn.</summary>
    public void Throw() => (_throw, _jerk) = (ThrowSeconds, 0);

    /// <summary>Ruck nach oben: Anschlag.</summary>
    public void Jerk() => _jerk = JerkSeconds;

    /// <summary>Die Rute ruckt an der Spitze, ohne dass die Hand etwas tut (Zupfer, Reißen der Schnur).</summary>
    public void Kick(double x, double z) => (_bendXSpeed, _bendZSpeed) = (_bendXSpeed + x, _bendZSpeed + z);

    /// <summary>
    /// <paramref name="drawn"/>: wie weit ausgeholt ist (0 bis 1), <paramref name="pulling"/>: Die Hand holt ein, <paramref name="tension"/>: Zug an der
    /// Schnur (1 reißt), <paramref name="pull"/>: wohin die Schnur zieht, quer zur Rute in ihrem Rahmen (Länge höchstens 1).
    /// </summary>
    public void Step(double delta, FishingPhase phase, double drawn, bool pulling, double tension, (double X, double Z) pull)
    {
        delta = System.Math.Clamp(delta, 0, 0.25);
        while (delta > 1e-9)
        {
            double dt = System.Math.Min(delta, Step1);
            delta -= dt;
            Advance(dt, phase, drawn, pulling, tension, pull);
        }
    }

    private void Advance(double dt, FishingPhase phase, double drawn, bool pulling, double tension, (double X, double Z) pull)
    {
        double lean = phase switch
        {
            FishingPhase.Fight => pulling ? Pulling : Yielding,
            FishingPhase.Landed => 0.5 - Lift,
            FishingPhase.Flying => 1.1,
            FishingPhase.Waiting or FishingPhase.Nibble or FishingPhase.Bite => pulling ? 0.82 : 1.08,
            _ => Rest,
        };
        double quick = phase == FishingPhase.Fight ? 9 : 7;
        if (drawn > 0) (lean, quick) = (Rest + (Back - Rest) * (drawn * (2 - drawn)), 12);
        if (_throw > 0) (lean, quick, _throw) = (Thrown, 30, _throw - dt);
        if (_jerk > 0) (lean, quick, _jerk) = (-0.05, 26, _jerk - dt);
        if (Over > 0) lean = System.Math.Min(lean, lean + (Upright + (lean - Rest) * 0.2 - lean) * Over);
        Spring(ref _lean, ref _leanSpeed, lean, quick, 0.92, dt);

        // Die Spitze folgt der Schnur und hinkt der Hand nach
        double load = System.Math.Clamp(tension, 0, 1.15);
        double lag = System.Math.Clamp(_leanSpeed * 0.055, -0.7, 0.7);
        Spring(ref _bendX, ref _bendXSpeed, pull.X * load, 21, 0.3, dt);
        Spring(ref _bendZ, ref _bendZSpeed, pull.Z * load + lag, 21, 0.3, dt);
    }

    private static void Spring(ref double at, ref double speed, double goal, double quick, double damping, double dt)
    {
        speed += (quick * quick * (goal - at) - 2 * damping * quick * speed) * dt;
        at += speed * dt;
    }
}
