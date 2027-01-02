using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Gleiten auf Kufen und Ski. Auf ihrem Grund hat der Körper Schwung: Er fährt in eine Richtung, der Blick dreht sie nur so rasch, wie die Kanten greifen, und jeder Bogen
/// kostet Tempo. Auf allem anderen stakst er.
/// </summary>
public sealed partial class PlayerBody
{
    /// <summary>Was an den Füßen sitzt (<see cref="TravelIds"/>), 0: Schuhe. Und ob er Skistöcke in der Hand hat.</summary>
    public ushort Gear { get; set; }
    public bool Poles { get; set; }

    /// <summary>Steht oder fährt er auf einem Grund, auf dem sein Gerät läuft, auch im Sprung daraus?</summary>
    public bool Skims { get; private set; }

    /// <summary>Drehung der Fahrt (Bogenmaß je Sekunde, positiv nach links), wie stark er bremst (0 bis 1) und das Gefälle (bergab positiv), alles geglättet für Haltung und Klang.</summary>
    public double SkimTurn { get; private set; }
    public double SkimBrake { get; private set; }
    public double SkimSlope { get; private set; }

    /// <summary>Schiebt er sich gerade selbst voran?</summary>
    public bool SkimPushes { get; private set; }

    /// <summary>So lange (Sekunden) liegt er noch nach einem Sturz.</summary>
    public double Tumble { get; set; }

    private double _spill, _stepTop = StepHeight, _eyeFollow = EyeFollow;

    /// <summary>Tempo eines Aufpralls seit der letzten Frage, 0: keiner.</summary>
    public double TakeSpill()
    {
        double v = _spill;
        _spill = 0;
        return v;
    }

    private MoveInput Stumbling(MoveInput input, double dt)
    {
        if (Tumble <= 0) return input;
        Tumble = System.Math.Max(0, Tumble - dt);
        return default;
    }

    /// <summary>Rechnet die Fahrt auf Kufen oder Ski; falsch: Er geht wie immer. <paramref name="otherwise"/>: Wasser, Leiter oder Schirm gehen vor.</summary>
    private bool Skim(IBlockAccess world, MoveInput input, double walk, bool otherwise, double dt, ref double vx, ref double vz)
    {
        _stepTop = StepHeight;
        _eyeFollow = EyeFollow;
        if (Gear == 0 || otherwise || Skimming.Of(Gear) is not { } gear)
        {
            (Skims, SkimTurn, SkimBrake, SkimSlope, SkimPushes) = (false, 0, 0, 0, false);
            return false;
        }
        double s = System.Math.Sqrt(Velocity.X * Velocity.X + Velocity.Z * Velocity.Z), soft = System.Math.Min(1, 7 * dt);
        if (!OnGround)
        {
            if (!Skims) return false;
            (vx, vz) = (Velocity.X * (1 - 0.04 * dt), Velocity.Z * (1 - 0.04 * dt)); // im Sprung trägt der Schwung
            SkimTurn -= SkimTurn * soft;
            SkimPushes = false;
            return true;
        }
        if (!Skimming.Runs(world, Position, Gear))
        {
            (Skims, SkimPushes) = (false, false);
            SkimTurn -= SkimTurn * soft;
            SkimBrake -= SkimBrake * soft;
            if (s < walk + 0.5) return false;
            double left = System.Math.Max(walk, s - 13 * dt) / s; // auf Gras und Stein ist der Schwung gleich weg
            (vx, vz) = (Velocity.X * left, Velocity.Z * left);
            return false;
        }
        Skims = true;
        bool ahead = input.Forward > 0.1, brake = input.Forward < -0.1 || input.Sneak || Tumble > 0;
        double wish = Yaw - input.Strafe * 0.55, way = s < 0.3 ? wish : System.Math.Atan2(-Velocity.X, -Velocity.Z);
        double off = System.Math.IEEERemainder(wish - way, 2 * System.Math.PI), turn = 0;
        if (Tumble <= 0)
        {
            if (System.Math.Abs(off) < 2.1)
            {
                double rate = gear.Grip * (1 + 3 / (1 + s));
                turn = System.Math.Clamp(off, -rate * dt, rate * dt);
                way += turn;
                s -= s * (0.55 / gear.Grip) * System.Math.Abs(System.Math.Sin(off)) * dt; // quer gestellte Kanten schaben
            }
            else s -= 6 * dt; // verkehrt herum bremst man sich ein
        }
        SkimTurn += ((dt > 0 ? turn / dt : 0) - SkimTurn) * soft;
        SkimBrake += ((brake && s > 0.5 ? 1 : 0) - SkimBrake) * soft;
        double slope = gear.Skis ? Skimming.Slope(world, Position, way) : 0;
        SkimSlope += (slope - SkimSlope) * System.Math.Min(1, 5 * dt);

        double a = -gear.Roll - gear.Drag * s * s * (input.Sprint && !ahead ? 0.8 : 1); // Rennen ohne Schieben: in die Hocke
        a += Skimming.Pull * SkimSlope * (gear.Skins ? 0.35 : 1);
        double stride = gear.Stride * (Poles && gear.Skis ? Skimming.PoleShare : 1) * (input.Sprint ? 1.2 : 1) * Pace * Boost * (1 - System.Math.Clamp(input.Load, 0, 0.5));
        SkimPushes = ahead && !brake && s < stride && SkimSlope < 0.3;
        if (SkimPushes) a += gear.Push * (Poles && gear.Skis ? Skimming.PoleShare : 1) * (1 - s / stride) + gear.Roll;
        if (brake) a = System.Math.Min(a, 0) - gear.Brake;
        if (!gear.Skins && a < 0 && s < 0.6 && SkimSlope < -0.1) a = -s / System.Math.Max(dt, 1e-3); // bergauf stehen bleiben, nicht rückwärts rutschen
        s = System.Math.Clamp(s + a * dt, 0, gear.Top * 1.1);
        if (ahead && !brake) s = System.Math.Max(s, 1.2); // Treppenschritt, auch am Hang
        (vx, vz) = (-System.Math.Sin(way) * s, -System.Math.Cos(way) * s);
        if (s < 0.4 && Tumble <= 0 && !ahead) // langsam zurück und zur Seite treten
        {
            double sin = System.Math.Sin(Yaw), cos = System.Math.Cos(Yaw), back = System.Math.Min(0, input.Forward);
            (vx, vz) = ((-sin * back + cos * input.Strafe) * 1.3, (-cos * back - sin * input.Strafe) * 1.3);
        }
        if (gear.Skis && (gear.Skins || s > Skimming.LeapSpeed)) _stepTop = Skimming.StepTop;
        if (s > 2) _eyeFollow = 10; // über gestufte Hänge gleitet der Blick
        return true;
    }

    /// <summary>Nach der Bewegung: Ein Absatz bergauf kostet Schwung, ein Hindernis beendet die Fahrt.</summary>
    private void Skimmed(double climbed, bool hitX, bool hitZ, ref double vx, ref double vz)
    {
        double lost = System.Math.Sqrt((hitX ? vx * vx : 0) + (hitZ ? vz * vz : 0));
        if (lost > Skimming.SpillFrom)
        {
            (_spill, Tumble) = (lost, Skimming.SpillSeconds);
            (vx, vz) = (vx * 0.15, vz * 0.15);
            return;
        }
        if (climbed < 0.55 || TravelIds.HasSkins(Gear)) return;
        double s = System.Math.Sqrt(vx * vx + vz * vz);
        if (s < 0.1) return;
        double left = System.Math.Sqrt(System.Math.Max(0.5, s * s - 2 * 5 * climbed)) / s;
        (vx, vz) = (vx * System.Math.Min(1, left), vz * System.Math.Min(1, left));
    }
}
