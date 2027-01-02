namespace Selfcraft.Core.Content;

/// <summary>Wie die Begleitung eines Stücks läuft.</summary>
public enum Accompaniment : byte { Flowing, Waltz, Dance, Hymn, Drone }

/// <summary>Eine Note der Partitur: Beginn und Länge in Zähleinheiten (<see cref="Piece"/>), Tonhöhe als MIDI-Nummer (69 = Kammerton).</summary>
public readonly record struct ScoreNote(double At, double Length, int Note);

/// <summary>Ein Akkord der Begleitung: Grundton (0 = C), Terz (3 moll, 4 dur, 0 ohne) und wie lange er gilt.</summary>
public readonly record struct ScoreChord(double At, double Length, int Root, int Third)
{
    public int[] Tones => Third == 0 ? [Root, (Root + 7) % 12] : [Root, (Root + Third) % 12, (Root + 7) % 12];
    public bool Has(int note) => Array.IndexOf(Tones, (note % 12 + 12) % 12) >= 0;
}

/// <summary>
/// Ein Musikstück als Noten. Melodie und Bass stehen in der verbreiteten Buchstabenschrift (C das eingestrichene c, c eine Oktave höher, ' und , je eine Oktave;
/// ^ erhöht, _ erniedrigt, = löst auf; Zahlen sind Längen in Zähleinheiten, z ist eine Pause), die Akkorde je Takt, gleichmäßig auf ihn verteilt.
/// </summary>
/// <param name="Title">Name in der Liste.</param>
/// <param name="Origin">Woher das Stück stammt; alle sind gemeinfrei oder eigens geschrieben.</param>
/// <param name="Bar">Zähleinheiten je Takt.</param>
/// <param name="PerMinute">Zähleinheiten je Minute.</param>
/// <param name="Sharps">Vorzeichen: Kreuze, negativ: B.</param>
/// <param name="Shift">Um so viele Halbtöne erklingt alles höher als geschrieben.</param>
/// <param name="Beat">Zähleinheiten je Schlag.</param>
/// <param name="Canon">So viele Einheiten später setzt eine zweite Melodiestimme ein; 0: Sie spielt stattdessen eine Begleitstimme darunter.</param>
public sealed record Piece(string Key, string Title, string Origin, int Bar, double PerMinute, int Sharps, int Shift, Accompaniment Style, int Beat, string Melody, string Chords, string Bass = "", int Canon = 0)
{
    private ScoreNote[]? _melody, _bass;
    private ScoreChord[]? _chords;

    public IReadOnlyList<ScoreNote> Tune => _melody ??= Scores.Read(Melody, Sharps, Shift);
    public IReadOnlyList<ScoreNote> Low => _bass ??= Scores.Read(Bass, Sharps, Shift);
    public IReadOnlyList<ScoreChord> Harmony => _chords ??= Scores.ReadChords(this);

    /// <summary>Länge des Auftakts in Zähleinheiten (0: keiner).</summary>
    public double Pickup => Scores.BarsOf(Melody)[0] is var first && Scores.LengthOf(first) is var l && l < Bar ? l : 0;

    /// <summary>Ganze Länge in Zähleinheiten.</summary>
    public double Length => Scores.LengthOf(Melody);

    public int Lowest => Tune.Min(n => n.Note);
    public int Highest => Tune.Max(n => n.Note);
}

/// <summary>Die Stücke, die man auf den Instrumenten spielen kann, und wie ihre Noten gelesen werden. Die Nummer steckt in Nachrichten und Platten: nur hinten anfügen.</summary>
public static partial class Scores
{
    public static readonly Piece[] All =
    [
        new("frere_jacques", "Bruder Jakob", "Volksweise aus Frankreich, 18. Jahrhundert", 8, 208, 0, 5, Accompaniment.Dance, 2, Jacob + Jacob + Jacob, JacobHarmony, Canon: 16),
        // Ah! vous dirai-je, maman
        new("ah_vous", "Morgen kommt der Weihnachtsmann", "Volksweise aus Frankreich, gedruckt 1761", 4, 112, 0, 2, Accompaniment.Flowing, 1, Maman + MamanRun, MamanChords + MamanChords),
        new("drunken_sailor", "Drunken Sailor", "Seemannslied, Volksweise, gedruckt 1839", 8, 224, 0, 0, Accompaniment.Dance, 2, SailorA + SailorB + SailorA + SailorB, SailorHarmony),
        new("augustin", "O du lieber Augustin", "Volksweise aus Wien, um 1800", 3, 150, 0, 5, Accompaniment.Waltz, 1, AugustinA + AugustinB + AugustinA + AugustinB, AugustinHarmony),
        new("greensleeves", "Greensleeves", "Volksweise aus England, 16. Jahrhundert", 6, 152, 0, 5, Accompaniment.Flowing, 3, GreenMelody, GreenHarmony),
        new("sakura", "Sakura", "Volksweise aus Japan, Edo-Zeit", 4, 76, 0, 0, Accompaniment.Drone, 1, SakuraMelody, SakuraHarmony),
        new("minuet_g", "Menuett in G", "Christian Petzold (1677–1733), aus dem Notenbüchlein für Anna Magdalena Bach, 1725", 6, 246, 1, 0, Accompaniment.Waltz, 2, MinuetA + MinuetB, MinuetChords, MinuetABass + MinuetBBass),
        new("ode_to_joy", "Ode an die Freude", "Ludwig van Beethoven (1770–1827), neunte Sinfonie, 1824", 4, 116, 2, 2, Accompaniment.Hymn, 1, OdeA + OdeB + OdeB, OdeAChords + OdeBChords + OdeBChords),
        new("fur_elise", "Für Elise", "Ludwig van Beethoven (1770–1827), Klavierstück in a-Moll, 1810: der erste Teil", 6, 276, 0, 0, Accompaniment.Flowing, 2, EliseMelody, EliseHarmony, EliseLow),
        new("lullaby", "Guten Abend, gut Nacht", "Johannes Brahms (1833–1897), Wiegenlied, 1868", 6, 168, 0, 2, Accompaniment.Waltz, 2, LullabyMelody, LullabyHarmony),
        new("silent_night", "Stille Nacht", "Franz Xaver Gruber (1787–1863), 1818", 6, 132, 0, -2, Accompaniment.Flowing, 3, NightTune + NightTune, NightChords + NightChords),
        new("auld_lang_syne", "Auld Lang Syne", "Volksweise aus Schottland, 18. Jahrhundert", 4, 92, -1, 0, Accompaniment.Hymn, 1, AuldMelody, AuldHarmony),
        new("canon_d", "Kanon in D", "Johann Pachelbel (1653–1706), gekürzt", 4, 62, 2, 0, Accompaniment.Flowing, 1, CanonMelody, CanonHarmony, Canon: 16),
        new("by_the_fire", "Am Feuer", "für dieses Spiel geschrieben", 8, 168, 0, 6, Accompaniment.Drone, 2, FireMelody, FireHarmony),
        new("village_dance", "Dorftanz", "für dieses Spiel geschrieben", 8, 236, 1, -4, Accompaniment.Dance, 2, DanceA + DanceA + DanceB + DanceA + DanceB, DanceHarmony),
    ];

    public static Piece? Of(int number) => number >= 0 && number < All.Length ? All[number] : null;

    private static string Times(string bars, int n) => string.Concat(Enumerable.Repeat(bars + " ", n));

    // ---------------- Lesen ----------------

    public static string[] BarsOf(string text) => [.. text.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];

    public static double LengthOf(string text)
    {
        double sum = 0;
        foreach (string t in text.Split((char[])[' ', '|'], StringSplitOptions.RemoveEmptyEntries)) sum += Token(t).Length;
        return sum;
    }

    private static readonly int[] Steps = [9, 11, 0, 2, 4, 5, 7]; // A bis G

    /// <summary>Ein Zeichen: Buchstabe (z Pause), Oktave über dem eingestrichenen c, Vorzeichen (null: das der Tonart) und Länge.</summary>
    private static (char Letter, int Octave, int? Accidental, double Length) Token(string t)
    {
        int i = 0, octave = 0;
        int? sign = null;
        if (t[i] is '^' or '_' or '=') sign = t[i++] switch { '^' => 1, '_' => -1, _ => 0 };
        char c = t[i++];
        if (c is >= 'a' and <= 'g') (c, octave) = (char.ToUpperInvariant(c), 1);
        else if (c is not (>= 'A' and <= 'G') and not 'z') throw new FormatException($"Note „{t}“");
        for (; i < t.Length && t[i] is '\'' or ','; i++) octave += t[i] == ',' ? -1 : 1;
        string rest = t[i..];
        int slash = rest.IndexOf('/');
        double length = rest.Length == 0 ? 1 : slash < 0 ? int.Parse(rest) : (slash == 0 ? 1 : int.Parse(rest[..slash])) / (double)int.Parse(rest[(slash + 1)..]);
        return (c, octave, sign, length);
    }

    public static ScoreNote[] Read(string text, int sharps, int shift)
    {
        var notes = new List<ScoreNote>();
        double at = 0;
        foreach (string bar in BarsOf(text))
        {
            var signs = new Dictionary<(char, int), int>(); // gelten bis zum Taktstrich
            foreach (string t in bar.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var (c, octave, sign, length) = Token(t);
                if (c != 'z')
                {
                    if (sign is { } s) signs[(c, octave)] = s;
                    int raised = signs.TryGetValue((c, octave), out int own) ? own : SharpOrder.IndexOf(c) is var n && sharps > 0 && n < sharps ? 1 : sharps < 0 && n >= 7 + sharps ? -1 : 0;
                    notes.Add(new(at, length, 60 + Steps[c - 'A'] + octave * 12 + raised + shift));
                }
                at += length;
            }
        }
        return [.. notes];
    }

    public static ScoreChord[] ReadChords(Piece p)
    {
        var chords = new List<ScoreChord>();
        var bars = BarsOf(p.Melody);
        var names = BarsOf(p.Chords);
        if (bars.Length != names.Length) throw new FormatException($"{p.Key}: {bars.Length} Takte, aber Akkorde für {names.Length}");
        double at = 0;
        for (int i = 0; i < bars.Length; i++)
        {
            double length = LengthOf(bars[i]);
            var here = names[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int k = 0; k < here.Length; k++)
            {
                string n = here[k];
                if (n == "-") continue;
                int root = Steps[n[0] - 'A'], j = 1;
                if (j < n.Length && n[j] is '#' or 'b') root += n[j++] == '#' ? 1 : -1;
                chords.Add(new(at + length * k / here.Length, length / here.Length, ((root + p.Shift) % 12 + 12) % 12, n[j..] switch { "m" => 3, "5" => 0, "" => 4, _ => throw new FormatException($"{p.Key}: Akkord {n}") }));
            }
            at += length;
        }
        return [.. chords];
    }
}
