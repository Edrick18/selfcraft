using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Ein fallender Block Sand oder Kies: ein ganzer Würfel, der in seiner Säule herunterkommt, vorher vielleicht einen Block zur Seite rutscht.
/// Server und Anzeige rechnen mit demselben Körper, deshalb laufen beide ohne viele Nachrichten im Gleichschritt.
/// </summary>
public sealed class FallingBody
{
    // Vorläufig, von Claude gesetzt. Etwas träger als der Spieler (28), damit man die Blöcke fallen sieht.
    public const double Gravity = 22.0, MaxSpeed = 24.0, WaterSpeed = 2.5;

    /// <summary>So lange (Sekunden) hängt er noch, bevor er sich bewegt: Eine Säule rieselt dadurch Block für Block nach.</summary>
    public const double RestSeconds = 0.1;

    /// <summary>So lange dauert das Rutschen zur Seite; ab <see cref="TipsAt"/> des Wegs kippt er über die Kante und fällt schon.</summary>
    public const double SlideSeconds = 0.24, TipsAt = 0.7;

    /// <param name="from">Hier lag der Block.</param>
    /// <param name="side">Nummer in <see cref="Falling.Sides"/>, zu der er abrutscht, oder −1: gerade hinunter.</param>
    public FallingBody(BlockPos from, int side = -1)
    {
        From = from;
        Side = side;
        Y = from.Y;
        Cell = side < 0 ? from : from.Offset(Falling.Sides[side].X, 0, Falling.Sides[side].Z);
    }

    public BlockPos From { get; }
    public int Side { get; }

    /// <summary>Die unterste Stelle, die er schon erreicht hat; hier bliebe er liegen, wenn er jetzt aufkäme.</summary>
    public BlockPos Cell { get; private set; }

    /// <summary>Höhe seiner Unterseite.</summary>
    public double Y { get; private set; }

    public double Speed { get; private set; }

    private double _time;

    /// <summary>Hat er sich schon bewegt?</summary>
    public bool Moving => _time > RestSeconds;

    /// <summary>Mitte seiner Unterseite.</summary>
    public Vec3d Position
    {
        get
        {
            if (Side < 0) return new Vec3d(Cell.X + 0.5, Y, Cell.Z + 0.5);
            double t = Slid * Slid; // kommt langsam ins Rutschen
            return new Vec3d(From.X + 0.5 + Falling.Sides[Side].X * t, Y, From.Z + 0.5 + Falling.Sides[Side].Z * t);
        }
    }

    private double Slid => Side < 0 ? 1 : System.Math.Clamp((_time - RestSeconds) / SlideSeconds, 0, 1);

    /// <summary>
    /// Ein Schritt. <paramref name="floor"/>: tiefer kommt er gerade nicht, weil dort noch ein anderer fällt. <paramref name="enter"/> wird für
    /// jede Stelle gerufen, in die er neu kommt. Wahr, wenn er in <see cref="Cell"/> aufgekommen ist.
    /// </summary>
    public bool Step(IBlockAccess world, double dt, double floor = double.MinValue, Action<BlockPos>? enter = null)
    {
        double start = RestSeconds + (Side < 0 ? 0 : SlideSeconds * System.Math.Sqrt(TipsAt));
        double falls = System.Math.Min(dt, _time + dt - start); // nur der Teil des Schritts, in dem er schon fällt
        _time += dt;
        if (falls <= 0) return false;

        var middle = new BlockPos(Cell.X, (int)System.Math.Floor(Y + 0.5), Cell.Z);
        double before = Speed;
        if (BlockRegistry.IsLiquid(world.GetBlock(middle.X, middle.Y, middle.Z))) Speed += (WaterSpeed - Speed) * System.Math.Min(1, 8 * falls); // Wasser bremst ihn
        else Speed = System.Math.Min(MaxSpeed, Speed + Gravity * falls);
        double to = System.Math.Max(Y - (before + Speed) / 2 * falls, System.Math.Min(Y, floor));
        while (to < Cell.Y)
        {
            var below = Cell.Offset(0, -1, 0);
            if (below.Y >= 0 && !world.IsLoaded(below.X, below.Y, below.Z)) // hier endet die geladene Welt: warten, bis sie weitergeht
            {
                (Y, Speed) = (Cell.Y, 0);
                return false;
            }
            if (below.Y < 0 || !Falling.LetsThrough(world.GetBlock(below.X, below.Y, below.Z)))
            {
                (Y, Speed) = (Cell.Y, 0);
                return Slid >= 1; // erst ganz neben der Kante liegt er
            }
            Cell = below;
            enter?.Invoke(below);
        }
        Y = to;
        return false;
    }

    /// <summary>Gleich ganz hinunter, soweit die Welt geladen ist.</summary>
    public void Finish(IBlockAccess world, Action<BlockPos>? enter = null)
    {
        for (var below = Cell.Offset(0, -1, 0); below.Y >= 0 && world.IsLoaded(below.X, below.Y, below.Z) && Falling.LetsThrough(world.GetBlock(below.X, below.Y, below.Z)); below = below.Offset(0, -1, 0))
        {
            Cell = below;
            enter?.Invoke(below);
        }
        _time = RestSeconds + SlideSeconds;
        (Y, Speed) = (Cell.Y, 0);
    }

    /// <summary>Überschneidet er einen Körper mit dieser halben Breite und Höhe, dessen Füße hier stehen?</summary>
    public bool Touches(Vec3d feet, double half, double height)
    {
        var p = Position;
        return System.Math.Abs(feet.X - p.X) < half + 0.5 && System.Math.Abs(feet.Z - p.Z) < half + 0.5 && feet.Y < p.Y + 1 && feet.Y + height > p.Y;
    }
}
