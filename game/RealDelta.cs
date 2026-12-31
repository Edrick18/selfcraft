using System;
using Godot;

namespace Selfcraft.Game;

/// <summary>Die Dauer eines Bilds für alles, was auch in der Pause weitergeht: Dort steht die Zeit des Spiels, und <c>_Process</c> bekommt 0.</summary>
public struct RealDelta
{
    private const double Longest = 0.1;

    private ulong _last;

    public double Of(double delta)
    {
        ulong now = Time.GetTicksUsec();
        double real = _last == 0 ? 0 : Math.Min(Longest, (now - _last) / 1e6);
        _last = now;
        return Engine.TimeScale == 0 ? real : delta;
    }
}
