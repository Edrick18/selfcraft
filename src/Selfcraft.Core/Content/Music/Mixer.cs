using Selfcraft.Core.Audio;

namespace Selfcraft.Core.Content;

/// <summary>
/// Setzt aus Noten und den Aufnahmen der einzelnen Töne einen Klang zusammen: für Stücke aus der Liste, für bespielte Platten und für die Hörproben. Freies Spiel läuft
/// Ton für Ton (im Spiel: ToneVoices).
/// </summary>
public static class Mixer
{
    /// <summary>Eine Aufnahme: einspurig, mit ihrer Abtastrate.</summary>
    public delegate (float[] Samples, int Rate) Source(Sound sound, int take);

    /// <summary>Spitze des fertigen Klangs; was lauter würde, wird im Ganzen leiser.</summary>
    public const float Peak = 0.89f;

    /// <summary>So laut ist eine fertige Stimme über das ganze Stück (LUFS wie <see cref="Loudness"/>), wenn ihre Spitzen es zulassen.</summary>
    public const double Target = -23;

    /// <summary>Anschlag in Lautstärke: von kaum hörbar bis voll über rund 30 dB, wie am Instrument.</summary>
    public static float Gain(int force) => MathF.Pow(System.Math.Clamp(force, 1, 127) / 100f, 1.7f);

    /// <summary>Leise Töne sind auch dunkler: Grenze des Tiefpasses in Hertz.</summary>
    public static double Brightness(int force, int note, InstrumentDef d)
    {
        double f = System.Math.Clamp(force / 100.0, 0.05, 1.2);
        return d.IsDrum ? 900 + 15000 * f * f : d.Way == ToneWay.Blown ? 3500 + 14000 * f : 700 + 15000 * f * f + 2.5 * Hertz(note);
    }

    public static double Hertz(int note) => 440 * System.Math.Pow(2, (note - 69) / 12.0);

    /// <summary>Mischt eine Stimme. Ergebnis mit <paramref name="rate"/> Werten je Sekunde, so lang wie <paramref name="seconds"/>, am Ende still.</summary>
    public static float[] Render(Instrument kind, IReadOnlyList<PlayedNote> notes, double seconds, Source source, int rate)
    {
        var into = new float[(int)(seconds * rate)];
        Add(into, kind, notes, source, rate);
        return Finish(into, rate);
    }

    /// <summary>Bringt den Klang auf seine Lautstärke und blendet das Ende aus.</summary>
    public static float[] Finish(float[] x, int rate)
    {
        float top = 0;
        foreach (float v in x) top = MathF.Max(top, MathF.Abs(v));
        if (top < 1e-5f) return x;
        double db = Target - Loudness.Of(x, rate);
        float gain = MathF.Min(Peak / top, (float)Loudness.FromDb(db));
        int fade = System.Math.Min(x.Length, (int)(0.8 * rate));
        for (int i = 0; i < x.Length; i++)
        {
            int left = x.Length - 1 - i;
            x[i] *= left < fade ? gain * (0.5f - 0.5f * MathF.Cos(MathF.PI * left / fade)) : gain;
        }
        return x;
    }

    /// <summary>Legt die Töne einer Stimme in den Klang dazu, ohne ihn auszusteuern.</summary>
    public static void Add(float[] into, Instrument kind, IReadOnlyList<PlayedNote> notes, Source source, int rate)
    {
        var d = Instruments.Of(kind);
        var again = new Dictionary<int, int>();
        var until = new double[notes.Count];
        for (int i = 0; i < notes.Count; i++)
        {
            var n = notes[i];
            until[i] = n.Start + n.Length;
            // Eine Saite, die neu angeschlagen wird, klingt nicht weiter; ein Bläser hat nur einen Ton
            for (int j = i + 1; j < notes.Count && notes[j].Start < until[i] + 4; j++)
                if (d.Way == ToneWay.Blown || notes[j].Note == n.Note && !d.IsDrum) { until[i] = d.Way == ToneWay.Blown ? System.Math.Min(until[i], notes[j].Start + Slur) : System.Math.Min(until[i], notes[j].Start); break; }
            if (d.IsDrum) until[i] = n.Start + 30;
        }
        for (int i = 0; i < notes.Count; i++)
        {
            var n = notes[i];
            again[n.Note] = again.GetValueOrDefault(n.Note) + 1;
            bool slurred = d.Way == ToneWay.Blown && i > 0 && until[i - 1] > n.Start - 0.005;
            Tone(into, d, n, until[i], again[n.Note] - 1, slurred, source, rate);
        }
    }

    /// <summary>So lange überlappen zwei gebundene Töne eines Bläsers.</summary>
    private const double Slur = 0.03;

    private static void Tone(float[] into, InstrumentDef d, PlayedNote n, double until, int again, bool slurred, Source source, int rate)
    {
        var (take, speed) = Instruments.Pick(d.Kind, n.Note, again);
        var (x, from) = source(d.Sound, take);
        if (x.Length < 4) return;
        double step = speed * from / rate, at = slurred ? 0.045 * from : 0; // gebunden: der Anblasstoß fällt weg
        double loopFrom = 0, loopTo = 0;
        if (!d.IsDrum && Tones.Of(d.Kind)[take] is { LoopTo: > 0 } loop) (loopFrom, loopTo) = (loop.LoopFrom * from, System.Math.Min(loop.LoopTo * from, x.Length - 3));
        int first = (int)(n.Start * rate), hold = (int)((until - n.Start) * rate), release = (int)(d.Release * rate), rise = (int)((slurred ? 0.028 : 0.001) * rate);
        float gain = Gain(n.Force);
        double cut = System.Math.Min(Brightness(n.Force, n.Note, d), rate * 0.45);
        float k = (float)(1 - System.Math.Exp(-2 * System.Math.PI * cut / rate)), low = 0;
        for (int i = 0; i < hold + release && first + i < into.Length; i++, at += step)
        {
            if (loopTo > loopFrom && at >= loopTo) at -= loopTo - loopFrom;
            int p = (int)at;
            if (p + 2 >= x.Length) break;
            float v = At(x, p, (float)(at - p));
            low += k * (v - low);
            float e = gain;
            if (i < rise) e *= (float)i / rise;
            if (i > hold) { float left = 1 - (float)(i - hold) / release; e *= left * left * (3 - 2 * left); }
            if (first + i >= 0) into[first + i] += low * e;
        }
    }

    /// <summary>Zwischen zwei Abtastwerten, mit einer Kurve durch die vier nächsten.</summary>
    private static float At(float[] x, int p, float t)
    {
        float a = p > 0 ? x[p - 1] : x[0], b = x[p], c = x[p + 1], e = x[p + 2];
        return b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - e + t * (3 * (b - c) + e - a)));
    }
}
