using Selfcraft.Core.Physics;

namespace Selfcraft.Core.Items;

/// <summary>
/// Zielen mit Bogen, Armbrust und Wurfspeer wie in Vintage Story (EntityBehaviorAimingAccuracy): Sobald man spannt, wächst die Genauigkeit, das
/// Fadenkreuz geht zusammen. Wer dabei geht oder rennt, trifft schlechter, und wer lange gespannt hält, wackelt. Der Server rechnet damit, wohin
/// der Schuss geht, das Spiel zeigt damit das Fadenkreuz. Schusswaffen haben ihre eigene Streuung (<see cref="GunStats.SpreadAt"/>).
/// </summary>
public sealed class Aiming
{
    /// <summary>So viel fehlt einer gewöhnlichen Waffe auch in Ruhe an der vollen Genauigkeit.</summary>
    public const double Rest = 0.075;

    /// <summary>So viel Genauigkeit gewinnt man je Sekunde.</summary>
    public const double PerSecond = 1.7;

    /// <summary>So weit (im Bogenmaß) geht ein Schuss höchstens daneben, in jeder Richtung, wenn man gar nicht gezielt hat.</summary>
    public const double Spread = 0.375;

    /// <summary>Was Gehen und was Rennen dazu kostet, wie lange es braucht, bis es voll zählt, und wie schnell es im Stehen wieder vergeht.</summary>
    public const double WalkCost = 0.2, RunCost = 0.3, CostSeconds = 0.75, CostFades = 0.5;

    /// <summary>Ab so vielen Sekunden am gespannten Bogen wackelt die Hand, um so viel.</summary>
    public const double WobbleAfter = 0.75, Wobble = 0.0125;

    /// <summary>
    /// Die beste Genauigkeit in Ruhe (0 bis 1). <paramref name="bonus"/>: Zuschlag der Waffe (<see cref="Hunting.Launcher.Accuracy"/>) und Abzug der
    /// Rüstung zusammen. Beide verändern nur den Rest, der immer fehlt: Mit Platte (−0,3) sind es 89,3 statt 92,5 %.
    /// </summary>
    public static double Best(double bonus = 0) => System.Math.Clamp(1 - Rest / System.Math.Max(0.05, 1 + bonus), 0, 1);

    private double _walk, _run;

    /// <summary>
    /// Ein Takt von <paramref name="dt"/> Sekunden, auch wenn gerade niemand zielt: Wer aus dem Lauf heraus spannt, muss erst zur Ruhe kommen.
    /// Schwimmen zählt wie Gehen.
    /// </summary>
    public void Tick(double dt, bool moves, bool runs)
    {
        _walk = Cost(_walk, moves, WalkCost, dt);
        _run = Cost(_run, moves && runs, RunCost, dt);
    }

    private static double Cost(double now, bool on, double most, double dt) =>
        on ? System.Math.Min(most, now + most / CostSeconds * dt) : System.Math.Max(0, now - CostFades * dt);

    /// <summary>
    /// Wie genau man nach <paramref name="seconds"/> Sekunden Zielen trifft, 0 bis 1. <paramref name="bonus"/> wie bei <see cref="Best"/>;
    /// <paramref name="pace"/>: so schnell kommt man dorthin (1 = ohne Rüstung). Eine gute Waffe verzeiht auch das Gehen, eine schlechte macht es
    /// nicht schlimmer.
    /// </summary>
    public double Accuracy(double seconds, double bonus = 0, double pace = 1)
    {
        double steady = System.Math.Max(1, 1 + bonus);
        double wobble = seconds > WobbleAfter ? System.Math.Sin((seconds - WobbleAfter) * 5) * Wobble / steady : 0;
        double grown = System.Math.Min(Best(bonus), System.Math.Max(0, seconds) * PerSecond * System.Math.Max(0, pace));
        return System.Math.Clamp(grown - (_walk + _run) / steady - System.Math.Abs(wobble), 0, 1);
    }

    /// <summary>
    /// Wie genau der nächste Schuss trifft: Bogen und Speer nach so vielen Sekunden Spannen oder Ausholen. Eine geladene Armbrust liegt schon an
    /// und schießt beim Klick, bei ihr zählt nur, ob man dabei geht.
    /// </summary>
    public double Of(Hunting.Launcher? launcher, double seconds, Burden armor)
    {
        double bonus = (launcher?.Accuracy ?? 0) - armor.Aim;
        return launcher is { Crossbow: true }
            ? System.Math.Max(0, Best(bonus) - (_walk + _run) / System.Math.Max(1, 1 + bonus))
            : Accuracy(seconds, bonus, 1 - armor.AimPace);
    }

    /// <summary>Geht jemand bei diesem Tempo (Blöcke je Sekunde), und rennt er? <paramref name="pace"/>: Faktor auf jedes Tempo (Weltregel, Rüstung).</summary>
    public static bool Moves(double speed) => speed > 0.4;
    public static bool Runs(double speed, double pace) => speed > 1.2 * PlayerBody.WalkSpeed * pace;

    /// <summary>So weit (im Bogenmaß) geht der Schuss bei dieser Genauigkeit höchstens daneben, nach jeder Seite.</summary>
    public static double Angle(double accuracy) => Spread * (1 - System.Math.Clamp(accuracy, 0, 1));

    /// <summary>Wohin der Schuss bei dieser Genauigkeit wirklich geht: Drehung und Neigung, jede für sich zufällig daneben.</summary>
    public static (double Yaw, double Pitch) Scatter(double yaw, double pitch, double accuracy, Random rng)
    {
        double most = Angle(accuracy);
        return (yaw + (rng.NextDouble() * 2 - 1) * most,
            System.Math.Clamp(pitch + (rng.NextDouble() * 2 - 1) * most, -System.Math.PI / 2, System.Math.PI / 2));
    }
}
