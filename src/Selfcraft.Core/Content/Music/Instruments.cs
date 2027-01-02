using Selfcraft.Core.Audio;

namespace Selfcraft.Core.Content;

/// <summary>Was man spielen kann. Die Zahl steckt in Nachrichten und Platten: nur hinten anfügen.</summary>
public enum Instrument : byte { Ocarina, Recorder, FrameDrum, Lute, Harp, Piano, BassDrum }

/// <summary>Wie der Ton entsteht und endet.</summary>
public enum ToneWay : byte { Blown, Plucked, Struck }

/// <summary>Ein Instrument: seine Aufnahmen, sein Umfang und wie es gespielt wird.</summary>
/// <param name="Lowest">Tiefster Ton (MIDI-Nummer); bei Trommeln die Nummer des ersten Schlags.</param>
/// <param name="Voices">So viele Töne klingen höchstens zugleich.</param>
/// <param name="Release">So schnell verklingt ein Ton, der zu Ende ist (Sekunden).</param>
/// <param name="Home">Um diesen Ton liegt eine Melodie am schönsten.</param>
public sealed record InstrumentDef(Instrument Kind, Sound Sound, string Name, ToneWay Way, int Lowest, int Highest, int Voices, double Release, int Home)
{
    public bool IsDrum => Way == ToneWay.Struck;

    /// <summary>Kann es mehrere Töne zugleich, also sich selbst begleiten?</summary>
    public bool Chords => Way == ToneWay.Plucked;

    public bool Plays(int note) => note >= Lowest && note <= Highest;

    /// <summary>Muss man davor sitzen?</summary>
    public bool Seated => Kind is Instrument.Piano or Instrument.Harp;

    /// <summary>Trägt man es beim Spielen in der Hand?</summary>
    public bool Held => Kind is Instrument.Ocarina or Instrument.Recorder or Instrument.FrameDrum or Instrument.Lute;
}

public static class Instruments
{
    public static readonly InstrumentDef[] All =
    [
        new(Instrument.Ocarina, Sound.ToneOcarina, "Okarina", ToneWay.Blown, 67, 87, 1, 0.09, 77),
        new(Instrument.Recorder, Sound.ToneRecorder, "Blockflöte", ToneWay.Blown, 70, 98, 1, 0.07, 81),
        new(Instrument.FrameDrum, Sound.ToneFrameDrum, "Rahmentrommel", ToneWay.Struck, 0, 2, 6, 0.4, 0),
        new(Instrument.Lute, Sound.ToneLute, "Laute", ToneWay.Plucked, 48, 83, 8, 0.22, 69),
        new(Instrument.Harp, Sound.ToneHarp, "Harfe", ToneWay.Plucked, 34, 94, 14, 0.6, 72),
        new(Instrument.Piano, Sound.TonePiano, "Klavier", ToneWay.Plucked, 19, 107, 16, 0.16, 74),
        new(Instrument.BassDrum, Sound.ToneBassDrum, "Basstrommel", ToneWay.Struck, 0, 1, 4, 0.5, 0),
    ];

    public static InstrumentDef Of(Instrument kind) => All[(int)kind];

    public static InstrumentDef? Try(int number) => number >= 0 && number < All.Length ? All[number] : null;

    /// <summary>Schläge der Trommeln: Name und die Aufnahmen dazu (Nummern der Dateien).</summary>
    public static (string Name, int[] Takes)[] Strokes(Instrument kind) => kind == Instrument.BassDrum ? BassStrokes : FrameStrokes;

    private static readonly (string, int[])[] FrameStrokes = [("Mitte", [0, 1, 2, 3]), ("Gedämpft", [4, 5, 6, 7]), ("Rand", [8, 9, 10, 11])], BassStrokes = [("Leise", [0, 1, 2, 3]), ("Kräftig", [4, 5, 6, 7])];

    public static bool IsBlack(int note) => (note % 12 + 12) % 12 is 1 or 3 or 6 or 8 or 10;

    /// <summary>
    /// Welche Aufnahme einen Ton gibt und wie schnell sie dafür läuft. Nie weiter als zwei Halbtöne verschoben. <paramref name="again"/>: Wie oft derselbe Ton eben schon
    /// kam; liegt eine zweite Aufnahme nah genug, wechseln sie sich ab, damit nichts zweimal gleich klingt.
    /// </summary>
    public static (int Take, double Rate) Pick(Instrument kind, int note, int again = 0)
    {
        if (Of(kind).IsDrum)
        {
            var takes = Strokes(kind)[System.Math.Clamp(note, 0, Strokes(kind).Length - 1)].Takes;
            return (takes[again % takes.Length], 1);
        }
        var tones = Tones.Of(kind);
        int best = 0, second = -1;
        for (int i = 1; i < tones.Length; i++) if (Off(i) < Off(best)) best = i;
        for (int i = 0; i < tones.Length; i++) if (i != best && Off(i) <= Shift && (second < 0 || Off(i) < Off(second))) second = i;
        int take = second >= 0 && again % 2 == 1 ? second : best;
        return (take, System.Math.Pow(2, (note - tones[take].Note) / 12.0));
        int Off(int i) => System.Math.Abs(tones[i].Note - note);
    }

    /// <summary>So viele Halbtöne darf eine Aufnahme höchstens verschoben werden.</summary>
    public const int Shift = 2;

    // ---------------- Spielen ----------------

    /// <summary>So weit sind Instrumente zu hören (Blöcke), und so weit schickt der Server Töne.</summary>
    public const double Hearing = 48;

    /// <summary>Wer so nah bei einem Spielenden einsetzt, spielt mit.</summary>
    public const double Together = 10;

    /// <summary>So lange hebt man das Instrument, bevor ein Stück aus der Liste beginnt (Sekunden); derweil mischt jedes Spiel seinen Klang.</summary>
    public const double LeadIn = 1.2;

    /// <summary>So viele Töne je Sekunde nimmt der Server von einem Spieler, und so viele auf einmal.</summary>
    public const double PerSecond = 24;
    public const int Burst = 30;
}
