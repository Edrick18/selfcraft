using Selfcraft.Core.Client;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Was von Lore und Grubenlok beim Fahren zu hören ist: Es folgt allein aus dem, was man sieht (<see cref="WagonView"/>). Anstoßen, Kuppeln, Hebel und
/// Pfiff meldet der Server.
/// </summary>
public sealed class WagonNoise(WagonView wagon, Random rng)
{
    /// <summary>So lang sind die Schienen: Danach klopft es wieder an einem Stoß (Blöcke).</summary>
    public const double RailLength = 4;

    /// <summary>Alle so viele Blöcke stößt die Maschine einmal Dampf aus.</summary>
    public const double ChuffEvery = 0.75;

    /// <summary>So rasch wird ein Dauerklang lauter und leiser (je Sekunde).</summary>
    private const double Fade = 2.5;

    public WagonView Wagon { get; } = wagon;

    /// <summary>Was gerade dauernd klingt: Rollen und das Feuer der Lok.</summary>
    public IReadOnlyList<BoatNoise.Level> Loops => _loops;

    private readonly List<BoatNoise.Level> _loops = [];
    private double _joint = double.NaN, _chuff = double.NaN;

    /// <summary>Ein Bild weiter; <paramref name="play"/> bekommt, was einmal klingt: Klang, Lautstärke, Tonhöhe.</summary>
    public void Step(double dt, Action<Sound, float, float> play)
    {
        double speed = System.Math.Abs(Wagon.Speed), share = System.Math.Min(1.3, speed / Wagons.TopSpeed);
        bool loco = Wagon.Def.Kind == WagonKind.Loco;
        float weight = loco ? 1 : 0.55f + 0.45f * Wagon.Fill;
        if (Passed(ref _joint, RailLength) && speed > 0.3)
            play(Sound.RailJoint, (0.35f + 0.65f * (float)System.Math.Min(1, share)) * weight, (loco ? 0.85f : 1.08f - 0.16f * Wagon.Fill) * (0.85f + 0.25f * (float)share));
        if (loco && Passed(ref _chuff, ChuffEvery) && Wagon.Steam > Wagons.LeastSteam && Wagon.Work > 0.02f)
            play(Sound.LocoChuff, 0.4f + 0.6f * System.Math.Min(1, Wagon.Work * 1.3f), 0.9f + 0.2f * (float)share + 0.05f * (float)rng.NextDouble());
        Fill(Sound.LoopRail, Wagon.Derailed ? 0 : System.Math.Clamp((speed - 0.1) / 4, 0, 1) * weight, 0.7 + 0.45 * share, dt);
        if (loco) Fill(Sound.LoopEmbers, Wagon.Lit ? Wagon.Fuel > 0 ? 0.6 : 0.25 : 0, 0.9, dt);
    }

    /// <summary>Ist das Fahrzeug seit dem letzten Bild über die nächste Marke gerollt?</summary>
    private bool Passed(ref double last, double every)
    {
        double now = System.Math.Floor((Wagon.Rolled + Wagon.Id * 0.37) / every);
        bool passed = !double.IsNaN(last) && now != last;
        last = now;
        return passed;
    }

    private void Fill(Sound sound, double gain, double pitch, double dt)
    {
        int i = _loops.FindIndex(l => l.Sound == sound);
        if (i < 0)
        {
            i = _loops.Count;
            _loops.Add(new BoatNoise.Level(sound, 0, (float)pitch));
        }
        double was = _loops[i].Gain;
        _loops[i] = new BoatNoise.Level(sound, (float)(was + System.Math.Clamp(gain - was, -Fade * dt, Fade * dt)), (float)pitch);
    }
}
