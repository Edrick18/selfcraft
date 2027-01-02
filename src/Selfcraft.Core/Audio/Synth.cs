using System;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Klänge aus dem Code wie die Texturen: aus Rauschen, Schwingungen und Hüllkurven. Sie gelten, wo es keine Datei gibt (<see cref="SoundFiles"/>).
/// Ein Klang ist ein Feld von Werten zwischen −1 und 1 bei <see cref="Rate"/> Werten je Sekunde. Gleiche Spielart, gleicher Klang.
/// </summary>
public static partial class Synth
{
    public const int Rate = 22050;

    /// <summary>Lautester Wert nach dem Angleichen.</summary>
    public const float Peak = 0.9f;

    public static float[] Render(Sound sound, int variant)
    {
        sound = Sounds.StandIn(sound).Sound;
        var rng = new Random(SeedOf(sound) + variant * 131 + 17);
        var x = Ground(sound, rng) ?? OnEarth(sound, rng) ?? Craft(sound, rng) ?? Nature(sound, rng) ?? Life(sound, rng) ?? Rest(sound, rng) ?? OfStudio(sound, rng) ?? Hunt(sound, rng) ?? Medicine(sound, rng) ?? Electric(sound, rng) ?? FishLife(sound, rng) ?? Fishing(sound, rng) ?? Boating(sound, rng) ?? BreakingIce(sound, rng) ?? Sounding(sound, rng) ?? Mapping(sound, rng) ?? CoreDrill(sound, rng) ?? OnRock(sound, rng) ?? Works(sound, rng) ?? Gin(sound, rng) ?? Cattle(sound, rng) ?? BearCalls(sound, rng) ?? Smoking(sound, rng) ?? OfSalt(sound, rng) ?? Plowing(sound, rng) ?? Monsters(sound, rng) ?? SandAndGravel(sound, rng) ?? Rail(sound, rng) ?? RollingMetal(sound, rng) ?? SteamWorks(sound, rng) ?? OnRails(sound, rng) ?? Wildlife(sound, rng) ?? Landscape(sound, rng) ?? Brittle(sound, rng) ?? Handling(sound, rng) ?? Garden(sound, rng) ?? Body(sound, rng) ?? AtTheWater(sound, rng) ?? Guns(sound, rng) ?? OnMachineTools(sound, rng) ?? BowMaking(sound, rng) ?? Quenching(sound, rng) ?? AtSea(sound, rng) ?? OfHives(sound, rng) ?? Firearms(sound, rng) ?? NewAnimalCalls(sound, rng) ?? NewMonsters(sound, rng) ?? OfMeadow(sound, rng) ?? OfHouse(sound, rng) ?? OfCordless(sound, rng) ?? OfWeather(sound, rng) ?? OfFields(sound, rng) ?? OfSteel(sound, rng) ?? OfSpans(sound, rng) ?? OfLeisure(sound, rng) ?? OfPreserves(sound, rng) ?? OfPets(sound, rng) ?? OfPasture(sound, rng) ?? OfTravel(sound, rng) ?? OfMusic(sound, rng) ?? throw new ArgumentOutOfRangeException(nameof(sound), sound, "kein Klang");
        return Finish(x, Sounds.Info(sound).Loop);
    }

    /// <summary>
    /// Der Zufall eines Klangs. Bis zur Lorenbahn hängt er an der Nummer, danach am Namen: Kommt vorne ein Klang dazu, klingen und wiegen
    /// die übrigen wie zuvor.
    /// </summary>
    private static int SeedOf(Sound sound)
    {
        if (sound <= Sound.LoopRail) return (int)sound * 977;
        uint hash = 2166136261;
        foreach (char c in sound.ToString()) hash = (hash ^ c) * 16777619;
        return (int)(hash & 0xFFFFFF);
    }

    /// <summary>16 Bit mit Vorzeichen, niedrigstes Byte zuerst (so erwartet es das Spiel).</summary>
    public static byte[] Pcm16(float[] x)
    {
        var bytes = new byte[x.Length * 2];
        for (int i = 0; i < x.Length; i++)
        {
            short v = (short)System.Math.Round(System.Math.Clamp(x[i], -1f, 1f) * short.MaxValue);
            bytes[i * 2] = (byte)v;
            bytes[i * 2 + 1] = (byte)(v >> 8);
        }
        return bytes;
    }

    // ---------------- Bausteine ----------------

    private static float[] Buf(double seconds) => new float[(int)(seconds * Rate)];

    private static float[] Noise(double seconds, Random rng)
    {
        var x = Buf(seconds);
        for (int i = 0; i < x.Length; i++) x[i] = (float)(rng.NextDouble() * 2 - 1);
        return x;
    }

    /// <summary>Alles unter <paramref name="hz"/> bleibt (ein Pol, sanft).</summary>
    private static float[] Low(float[] x, double hz)
    {
        double a = 1 - System.Math.Exp(-2 * System.Math.PI * hz / Rate);
        double y = 0;
        for (int i = 0; i < x.Length; i++)
        {
            y += a * (x[i] - y);
            x[i] = (float)y;
        }
        return x;
    }

    /// <summary>Alles über <paramref name="hz"/> bleibt.</summary>
    private static float[] High(float[] x, double hz)
    {
        var low = Low((float[])x.Clone(), hz);
        for (int i = 0; i < x.Length; i++) x[i] -= low[i];
        return x;
    }

    /// <summary>Ein Band um <paramref name="hz"/>; je größer <paramref name="q"/>, desto schmaler und klingender.</summary>
    private static float[] Band(float[] x, double hz, double q)
    {
        double w = 2 * System.Math.PI * System.Math.Min(hz, Rate * 0.45) / Rate;
        double alpha = System.Math.Sin(w) / (2 * q), a0 = 1 + alpha;
        double b0 = alpha / a0, a1 = -2 * System.Math.Cos(w) / a0, a2 = (1 - alpha) / a0;
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double y = b0 * x[i] - b0 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x[i];
            y2 = y1; y1 = y;
            x[i] = (float)y;
        }
        return x;
    }

    /// <summary>Lauter werden in <paramref name="attack"/> Sekunden, dann ausklingen (nach <paramref name="decay"/> Sekunden noch ein Drittel).</summary>
    private static float[] Env(float[] x, double attack, double decay)
    {
        for (int i = 0; i < x.Length; i++)
        {
            double t = (double)i / Rate;
            double e = t < attack ? t / attack : System.Math.Exp(-(t - attack) / decay);
            x[i] *= (float)e;
        }
        return x;
    }

    private static void Mix(float[] into, float[] part, double at, double gain)
    {
        int start = (int)(at * Rate);
        for (int i = 0; i < part.Length && start + i < into.Length; i++)
            if (start + i >= 0) into[start + i] += (float)(part[i] * gain);
    }

    /// <summary>Ein Ton ab <paramref name="at"/>, der ausklingt; mit <paramref name="endHz"/> gleitet die Höhe dorthin.</summary>
    private static void Tone(float[] into, double at, double hz, double decay, double amp, double endHz = 0, double attack = 0.002)
    {
        int start = (int)(at * Rate);
        int length = System.Math.Min(into.Length - start, (int)((attack + decay * 6) * Rate));
        double phase = 0;
        for (int i = 0; i < length; i++)
        {
            double t = (double)i / Rate;
            double f = endHz > 0 ? hz + (endHz - hz) * i / length : hz;
            phase += 2 * System.Math.PI * f / Rate;
            double e = t < attack ? t / attack : System.Math.Exp(-(t - attack) / decay);
            into[start + i] += (float)(System.Math.Sin(phase) * e * amp);
        }
    }

    /// <summary>Viele kurze Körnchen Rauschen, über <paramref name="span"/> Sekunden verstreut: Kies, Knirschen, Rascheln, Splittern.</summary>
    private static void Grains(float[] into, Random rng, int count, double span, double length, double lowHz, double highHz, double amp, double q = 1.4)
    {
        for (int i = 0; i < count; i++)
        {
            double hz = lowHz * System.Math.Pow(highHz / lowHz, rng.NextDouble());
            var grain = Env(Band(Noise(length * (0.6 + rng.NextDouble() * 0.8), rng), hz, q), 0.001, length * 0.35);
            // vorn dichter und lauter als hinten
            double at = span * System.Math.Pow(rng.NextDouble(), 1.5);
            Mix(into, grain, at, amp * (0.5 + rng.NextDouble() * 0.5) * (1 - 0.6 * at / System.Math.Max(span, 1e-6)));
        }
    }

    /// <summary>Auf den Höchstwert bringen, am Ende ohne Knacken auslaufen (Dauerklänge bleiben, wie sie sind).</summary>
    private static float[] Finish(float[] x, bool loop)
    {
        float max = 0;
        foreach (var v in x) max = System.Math.Max(max, System.Math.Abs(v));
        if (max > 0)
            for (int i = 0; i < x.Length; i++) x[i] *= Peak / max;
        if (loop) return x;
        int fade = System.Math.Min(x.Length, Rate / 200);
        for (int i = 0; i < fade; i++) x[x.Length - 1 - i] *= (float)i / fade;
        return x;
    }
}
