using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

/// <summary>
/// Was ein Pilz anrichtet: So viele Lebenspunkte nimmt einer in <see cref="Mushrooms.EffectSeconds"/> Sekunden, und so sehr steigt er zu Kopf. Beides 0: Er macht nur satt.
/// </summary>
public readonly record struct ShroomEffect(float Harm, float High)
{
    public bool Toxic => Harm > 0;
    public bool Heady => High > 0;
}

/// <summary>
/// Wie die Pilze in einer Welt heißen und was sie anrichten. Wunsch des Nutzers: In jeder Welt sind Namen und Wirkungen neu gemischt, nur das Aussehen bleibt; was ein Pilz tut,
/// weiß man erst, wenn man ihn gegessen hat. Zu einer Art (<see cref="Mushroom"/>) gehören darum fest nur Körper, Klima, Baum, Häufigkeit und Boden.
/// <para>
/// Es gibt davon drei: Der Server hält die ganze Wahrheit (<see cref="Of"/>), sie wird nur beim Essen gefragt. Jeder Spieler bekommt die Namen und dazu die Wirkung der Arten, die
/// er schon gegessen hat (<see cref="Seen"/>). Und solange der Server Texte schreibt, gelten allein die Namen (<see cref="Blind"/>).
/// </para>
/// <para>
/// Texte fragen <see cref="Here"/>: die Zuordnung der Welt, in der gerade gerechnet wird. Fehlt sie, heißt jeder Pilz „Pilz“ und seine Wirkung ist unbekannt; die Tabelle springt nie
/// ein. Namen darum nicht aufheben, sondern erst beim Zeigen holen, und nie als Schlüssel nehmen (dafür <see cref="Mushroom.Key"/> und <see cref="Mushroom.Id"/>).
/// </para>
/// </summary>
public sealed class ShroomLore
{
    /// <summary>
    /// So viele Arten kamen jeweils zusammen in die Tabelle. Gemischt wird nur innerhalb eines solchen Schubs: Kommen Arten dazu, bekommen sie hinten eine eigene Zahl, und in
    /// bestehenden Welten bleibt alles, wie es war. Keine dieser Zahlen je ändern.
    /// </summary>
    public static readonly IReadOnlyList<int> Batches = [45];

    /// <summary>So heißt jeder, solange die Welt nicht bekannt ist.</summary>
    public const string Nobody = "Pilz";

    /// <summary>Keine Welt: keine Namen, keine Wirkung.</summary>
    public static readonly ShroomLore None = new([], []);

    private readonly byte[] _names; // je Art: wessen Name aus der Tabelle
    private readonly ShroomEffect?[] _effects; // je Art: was sie anrichtet, null: unbekannt

    private ShroomLore(byte[] names, ShroomEffect?[] effects) => (_names, _effects) = (names, effects);

    /// <summary>Die Wahrheit einer Welt, nur für den Server: Zwei voneinander unabhängige Mischungen aus der Weltzahl, eine für die Namen, eine für die Wirkungen.</summary>
    public static ShroomLore Of(long seed) =>
        new(Shuffled(seed ^ 0x4e616d65), [.. Shuffled(seed ^ 0x57696b75).Select(k => (ShroomEffect?)Mushrooms.All[k].TableEffect)]);

    /// <summary>Was der Server geschickt hat: je Art die Nummer ihres Namens in der Tabelle und die Wirkung der bekannten Arten.</summary>
    public static ShroomLore Told(byte[] names, IEnumerable<(int Kind, ShroomEffect Effect)> known)
    {
        if (names.Any(n => n >= Mushrooms.All.Count)) return None;
        var effects = new ShroomEffect?[names.Length];
        foreach (var (kind, effect) in known)
            if (kind >= 0 && kind < effects.Length) effects[kind] = effect;
        return new ShroomLore((byte[])names.Clone(), effects);
    }

    private static byte[] Shuffled(long seed)
    {
        var order = new byte[Mushrooms.All.Count];
        for (int i = 0; i < order.Length; i++) order[i] = (byte)i;
        int from = 0;
        for (int batch = 0; from < order.Length; batch++)
        {
            int count = batch < Batches.Count ? Batches[batch] : order.Length - from;
            for (int i = count - 1; i > 0; i--)
            {
                int other = (int)(Hashing.Hash(seed, batch, i, 0) % (ulong)(i + 1));
                (order[from + i], order[from + other]) = (order[from + other], order[from + i]);
            }
            from += count;
        }
        return order;
    }

    /// <summary>Dieselben Namen, aber nur die Wirkung dieser Arten.</summary>
    public ShroomLore Seen(IReadOnlySet<int> kinds) => new(_names, [.. _effects.Select((e, i) => kinds.Contains(i) ? e : null)]);

    /// <summary>Dieselben Namen ohne jede Wirkung.</summary>
    public ShroomLore Blind => Seen(new HashSet<int>());

    /// <summary>Je Art die Nummer ihres Namens in der Tabelle, für <see cref="Told"/>.</summary>
    public byte[] NameNumbers => (byte[])_names.Clone();

    /// <summary>Alle bekannten Wirkungen mit der Nummer ihrer Art, für <see cref="Told"/>.</summary>
    public IEnumerable<(int Kind, ShroomEffect Effect)> Known => _effects.Select((e, i) => (i, e)).Where(x => x.e is not null).Select(x => (x.i, x.e!.Value));

    public string Name(Mushroom kind) => kind.Index < _names.Length ? Mushrooms.All[_names[kind.Index]].TableName : Nobody;

    /// <summary>Was diese Art anrichtet; <c>null</c>, solange man es nicht weiß. Auch das Harmlose ist erst harmlos, wenn man es gegessen hat.</summary>
    public ShroomEffect? Effect(Mushroom kind) => kind.Index < _effects.Length ? _effects[kind.Index] : null;

    // ---------------- In welcher Welt wird gerade gerechnet? ----------------

    [ThreadStatic] private static ShroomLore? _here;
    private static volatile ShroomLore _shown = None;

    /// <summary>Die Zuordnung, nach der dieser Faden Namen nennt: seine eigene (<see cref="Enter"/>), sonst die der gezeigten Welt.</summary>
    public static ShroomLore Here => _here ?? _shown;

    /// <summary>Die Welt, die gerade gespielt wird, mit dem, was der Spieler weiß; ohne Spiel <see cref="None"/>. Setzt das Spiel, wie <see cref="Help.Lexicon.Rules"/>.</summary>
    public static ShroomLore Shown { get => _shown; set => _shown = value; }

    /// <summary>
    /// Von hier an nennt dieser Faden die Namen dieser Welt, bis das Ergebnis verworfen wird. Der Server tut das für seinen ganzen Takt; wer in einem anderen Faden Texte schreibt,
    /// braucht es auch.
    /// </summary>
    public static Stay Enter(ShroomLore lore)
    {
        var before = _here;
        _here = lore;
        return new Stay(before);
    }

    public readonly ref struct Stay(ShroomLore? before)
    {
        public void Dispose() => _here = before;
    }
}
