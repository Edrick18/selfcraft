using System;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Tastet den Raum ringsum reihum mit Strahlen ab (<see cref="Acoustics.Cast"/>). Nach jeder Änderung, die ein Strahl treffen könnte (ein Schritt, ein
/// Block, ein eintreffendes Weltstück), ist nach zwei Dritteln einer Sekunde jede Richtung neu; solange sich nichts rührt, geht es fünfmal langsamer,
/// denn jeder Strahl gäbe dieselbe Antwort.
/// </summary>
public sealed class RoomScan
{
    /// <summary>Strahlen je Sekunde, flott und in Ruhe. Ein Strahl kostet rund 0,004 ms.</summary>
    public const double PerSecond = 600, PerSecondCalm = 120;

    private const int MostPerStep = 48;

    /// <summary>Wer sich weniger bewegt (Blöcke), steht; wer in einem Schritt weiter kommt, ist versetzt worden und hört alles auf einmal neu.</summary>
    private const double Stands = 0.05, Jumps = 6;

    private readonly Acoustics.Ray[] _rays = new Acoustics.Ray[Acoustics.Rays];
    private Vec3d _ear = new(0, double.MinValue, 0);
    private int _next, _old;
    private double _due;

    public ReadOnlySpan<Acoustics.Ray> Rays => _rays;

    /// <summary>Jede Richtung wurde seit der letzten Änderung neu gehört.</summary>
    public bool Calm => _old <= 0;

    /// <summary>Für Proben und Tests: wie oft etwas geweckt hat; und taub für jede Änderung, damit sich zeigt, ob eine Verspätung auffiele.</summary>
    public int Wakes { get; private set; }
    public bool Deaf { get; set; }

    /// <summary>Hört weiter; true, wenn man eben erst hier steht und alles auf einmal neu ist.</summary>
    public bool Step(IBlockAccess world, Vec3d ear, double dt)
    {
        double moved = (ear - _ear).Length;
        if (moved > Stands)
        {
            _ear = ear;
            Wake();
        }
        bool jumped = moved > Jumps;
        _due = jumped ? _rays.Length : System.Math.Min(MostPerStep, _due + dt * (Calm ? PerSecondCalm : PerSecond));
        for (; _due >= 1; _due--)
        {
            _rays[_next] = Acoustics.Cast(world, _ear, _next);
            _next = (_next + 149) % _rays.Length; // reihum über die Kugel verstreut
            _old--;
        }
        return jumped;
    }

    /// <summary>Ein Block hat sich geändert, durch wen auch immer.</summary>
    public void Stir(BlockPos at) => Stir(at, 1);

    /// <summary>Ein Stück Welt ist eingetroffen oder ersetzt worden.</summary>
    public void Stir(ChunkPos at) => Stir(at.Origin, WorldConstants.ChunkSize);

    /// <summary>Weckt, wenn der Würfel da ist, wo ein Strahl hinkommt oder nach einem Dach darüber sieht (<see cref="Acoustics.Overhead"/>).</summary>
    private void Stir(BlockPos corner, int size)
    {
        if (Deaf) return;
        const double Far = Acoustics.Reach + 1;
        if (corner.X > _ear.X + Far || corner.X + size < _ear.X - Far || corner.Z > _ear.Z + Far || corner.Z + size < _ear.Z - Far) return;
        if (corner.Y > _ear.Y + Far + Acoustics.Overhead || corner.Y + size < _ear.Y - Far) return;
        Wake();
    }

    private void Wake()
    {
        _old = _rays.Length;
        Wakes++;
    }

    /// <summary>Für Proben und Tests: wie viele Richtungen noch das Alte hören.</summary>
    public int Outdated(IBlockAccess world)
    {
        int n = 0;
        for (int i = 0; i < _rays.Length; i++)
            if (_rays[i] != Acoustics.Cast(world, _ear, i)) n++;
        return n;
    }
}
