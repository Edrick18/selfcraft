using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Was von einem Boot zu hören ist, für das eigene wie für die der Mitspieler: Es folgt allein aus dem, was man sieht (<see cref="BoatView"/>). Das
/// Spiel stellt nur die Stimmen. Hammerschläge beim Bauen und das Setzen des Segels meldet der Server.
/// </summary>
public sealed class BoatNoise(BoatView boat, Random rng)
{
    /// <summary>Ein Dauerklang mit seiner Lautstärke (0 bis 1, weich nachgeführt) und Tonhöhe.</summary>
    public readonly record struct Level(Sound Sound, float Gain, float Pitch);

    public BoatView Boat { get; } = boat;

    /// <summary>Was gerade dauernd klingt; leere Klänge haben Lautstärke 0.</summary>
    public IReadOnlyList<Level> Loops => _loops;

    /// <summary>Leiser stößt nichts an (Blöcke je Sekunde), und so lange ist nach einem Stoß Ruhe, solange der Rumpf am Ufer schrammt.</summary>
    private const double KnockFrom = 0.7, KnockRest = 0.5, ScrapeRest = 0.25;

    /// <summary>Zwei Züge liegen nie näher beieinander (Sekunden): Der gemeldete Zug fremder Boote ruckt manchmal ein wenig zurück.</summary>
    private const double StrokeRest = 0.55;

    /// <summary>So rasch wird ein Dauerklang lauter und leiser (je Sekunde).</summary>
    private const double Fade = 1.4;

    private readonly List<Level> _loops = [];
    private bool _pulling;
    private double _strokeRest, _knockRest, _creakIn = 3, _flapIn;

    /// <summary>Holz knarrt, Stahl nicht.</summary>
    public static bool Wooden(BoatDef def) => def.Drive is BoatDrive.Paddle or BoatDrive.Oars or BoatDrive.Sail;

    /// <summary>Wie stark das Segel schlägt (0 bis 1): nur, wenn das Boot fast gegen den Wind zeigt. In der Flaute hängt es still.</summary>
    public static double Flutter(in Wind wind, double yaw)
    {
        if (wind.Strength <= Winds.Calm) return 0;
        double headOn = System.Math.PI - System.Math.Abs(wind.From(yaw)); // 0: der Wind steht genau von vorn
        return (1 - Smooth((headOn - 0.35) / 0.4)) * System.Math.Min(1, 0.25 + wind.Strength * 0.75);
    }

    /// <summary>Was man hört, wenn dieses Teil ans Boot kommt.</summary>
    public static Sound Building(ushort part) => part switch
    {
        ItemIds.Tallow => Sound.ClayPat,
        Content.EpochIds.Rubber or ItemIds.Sailcloth or ItemIds.TrawlNet or ItemIds.Cordage => Sound.SailFlap,
        Content.LateIds.TitanSheet or Content.LateIds.Bearing or ItemIds.SteelPlate or ItemIds.CastIronPipe or ItemIds.Propeller => Sound.AnvilHit,
        _ when part == Metals.Ingot(Metal.Iron) || BlockRegistry.Exists(part) && Sounds.Ground(part) == SoundGround.Metal => Sound.AnvilHit,
        _ => Sound.BoatHammer,
    };

    /// <summary>Ein Bild weiter; <paramref name="play"/> bekommt, was einmal klingt: Klang, Lautstärke, Tonhöhe.</summary>
    public void Step(in Wind wind, double dt, Action<Sound, float, float> play)
    {
        var def = Boat.Def;
        double share = System.Math.Abs(Boat.Speed) / def.Speed;
        bool driven = Boat.Finished && Boat.Riders is [not 0, ..];
        Knock(dt, play);
        Row(dt, share, play);
        BreakIce(play);
        Ping(dt, play);

        if (Wooden(def) && (_creakIn -= dt * System.Math.Min(1.5, share + System.Math.Abs(Boat.Spin) * 1.2)) <= 0)
        {
            _creakIn = 2.5 + rng.NextDouble() * 4;
            play(Sound.HullCreak, 0.6f + 0.4f * (float)System.Math.Min(1, share), 1.15f - 0.09f * (float)def.HalfLength);
        }

        double flutter = Boat.Finished && (Boat.Flags & BoatFlags.Sail) != 0 ? Flutter(wind, Boat.Yaw) : 0;
        if (flutter > 0.15 && (_flapIn -= dt * (0.6 + wind.Strength)) <= 0)
        {
            _flapIn = 0.16 + rng.NextDouble() * 0.4;
            play(Sound.SailFlap, (float)(flutter * (0.6 + 0.4 * rng.NextDouble())), 0.9f + (float)rng.NextDouble() * 0.2f);
        }

        double fly = Boat.Hovering ? 1 : def.Kind == BoatKind.Foil ? Smooth((share - 0.42) / 0.38) : 0; // hebt sich der Rumpf heraus, streicht kein Wasser mehr daran
        Fill(Sound.LoopHull, System.Math.Clamp((System.Math.Abs(Boat.Speed) - 0.4) / 5, 0, 1) * (1 - fly), 0.85 + 0.03 * System.Math.Min(10, System.Math.Abs(Boat.Speed)), dt);
        if (def.Drive == BoatDrive.Steam) Fill(Sound.LoopEmbers, (Boat.Flags & BoatFlags.Lit) != 0 ? Boat.Fuel > 0 ? 0.6 : 0.25 : 0, 0.9, dt); // das Feuer knistert auch ohne Mannschaft
        // die Dampfmaschine stampft mit dem Druck: mit wenig Dampf leise und zäh. Wer nur noch stakt, hört keine Maschine
        double steam = def.Drive == BoatDrive.Steam && driven ? System.Math.Clamp(Boat.Power * 1.25, 0, 1) : 0;
        if (def.Drive == BoatDrive.Steam) Fill(Sound.LoopBoatSteam, steam * (0.3 + 0.7 * System.Math.Min(1, share)), 0.45 + 0.1 * steam + 0.5 * System.Math.Min(1.2, share), dt);
        if (def.Hovers) // Gebläse und Luftschraube, auch im Stand
        {
            double on = Boat.Hovering ? 1 : 0;
            Fill(Sound.LoopBoatMotor, on * (0.55 + 0.45 * System.Math.Min(1, share)), 1.05 + 0.3 * System.Math.Min(1.2, share), dt);
            Fill(Sound.LoopFoils, on * (0.5 + 0.5 * System.Math.Min(1, share)), 0.65 + 0.3 * System.Math.Min(1.2, share), dt);
        }
        else if (def.Drive == BoatDrive.Battery) Fill(Sound.LoopBoatMotor, driven && Boat.Power > 0 && share > 0.03 ? 0.35 + 0.65 * System.Math.Min(1, share) : 0, 0.6 + 0.6 * System.Math.Min(1.2, share), dt);
        if (def.Kind == BoatKind.Foil) Fill(Sound.LoopFoils, fly, 0.8 + 0.25 * System.Math.Min(1.2, share), dt);
    }

    private void Knock(double dt, Action<Sound, float, float> play)
    {
        double hit = Boat.TakeBump();
        _knockRest -= dt;
        if (hit <= 0) return;
        if (_knockRest > 0 || hit < KnockFrom)
        {
            _knockRest = System.Math.Max(_knockRest, ScrapeRest);
            return;
        }
        _knockRest = KnockRest;
        float gain = (float)System.Math.Clamp(hit / 5, 0.15, 1), deep = 1.15f - 0.12f * (float)Boat.Def.HalfLength;
        play(Sound.HullKnock, gain, deep);
        if (!Wooden(Boat.Def)) play(Sound.StepMetal, gain, 0.7f);
    }

    private void BreakIce(Action<Sound, float, float> play)
    {
        if (Boat.IceCrack > 0) play(Sound.IceCrack, Boat.IceCrack, 0.88f + (float)rng.NextDouble() * 0.24f);
        if (Boat.IceCrush > 0) play(Sound.IceCrush, Boat.IceCrush, 0.9f + (float)rng.NextDouble() * 0.2f);
        Boat.IceCrack = Boat.IceCrush = 0;
    }

    /// <summary>So oft gibt das Echolot leise Laut (Sekunden); es misst viel öfter, als man es hört.</summary>
    public const double PingEvery = 2.4;

    private double _pingIn;

    private void Ping(double dt, Action<Sound, float, float> play)
    {
        if (!Sounder.Runs(Boat.Flags, Boat.Riders)) { _pingIn = 0; return; }
        if ((_pingIn -= dt) > 0) return;
        _pingIn += PingEvery;
        play(Sound.SounderPing, 1, 1);
    }

    private void Row(double dt, double share, Action<Sound, float, float> play)
    {
        _strokeRest -= dt;
        bool pulling = Boat.Stroke > 0 && Boat.Stroke < Physics.BoatBody.StrokePull;
        if (pulling && !_pulling && _strokeRest <= 0)
        {
            _strokeRest = StrokeRest;
            bool oars = Boat.Def.Drive == BoatDrive.Oars;
            play(oars ? Sound.OarStroke : Sound.PaddleStroke, 0.75f + 0.25f * (float)System.Math.Min(1, share), oars ? 1.2f - 0.12f * (float)Boat.Def.HalfLength : 1);
        }
        _pulling = pulling;
    }

    private void Fill(Sound sound, double gain, double pitch, double dt)
    {
        int i = _loops.FindIndex(l => l.Sound == sound);
        if (i < 0)
        {
            i = _loops.Count;
            _loops.Add(new Level(sound, 0, (float)pitch));
        }
        double was = _loops[i].Gain;
        _loops[i] = new Level(sound, (float)(was + System.Math.Clamp(gain - was, -Fade * dt, Fade * dt)), (float)pitch);
    }

    private static double Smooth(double x)
    {
        x = System.Math.Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }
}
