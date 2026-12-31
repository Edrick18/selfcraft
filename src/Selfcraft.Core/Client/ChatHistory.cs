namespace Selfcraft.Core.Client;

/// <summary>Welche Zeilen des Chats zu sehen sind: sonst die neuesten, bei offenem Chat blättert man zurück.</summary>
public sealed class ChatScroll(int shown, int kept)
{
    /// <summary>So viele Zeilen stehen gleichzeitig da, und so viele werden aufgehoben.</summary>
    public int Shown => shown;
    public int Kept => kept;

    public int Count { get; private set; }

    /// <summary>So viele neuere Zeilen liegen unter dem Ausschnitt; 0: ganz unten.</summary>
    public int Below { get; private set; }

    /// <summary>Erste Zeile des Ausschnitts und die erste dahinter.</summary>
    public (int From, int To) Window => (System.Math.Max(0, Count - Below - shown), Count - Below);

    /// <summary>Eine Zeile kommt dazu. Wer gerade weiter oben liest, bleibt dort stehen.</summary>
    /// <returns>Ob die älteste dafür weg muss.</returns>
    public bool Add()
    {
        if (Below > 0) Below++;
        bool full = Count == kept;
        if (!full) Count++;
        Below = System.Math.Min(Below, Most);
        return full;
    }

    private int Most => System.Math.Max(0, Count - shown);

    /// <summary>Nach oben (positiv) oder unten.</summary>
    public bool Move(int lines)
    {
        int to = System.Math.Clamp(Below + lines, 0, Most);
        if (to == Below) return false;
        Below = to;
        return true;
    }

    public void ToEnd() => Below = 0;

    public void Clear() => (Count, Below) = (0, 0);
}

/// <summary>Was man zuletzt in den Chat geschrieben hat; mit den Pfeiltasten kommt es zurück ins Feld.</summary>
public sealed class ChatTyped
{
    public const int Kept = 50;

    private readonly List<string> _lines = [];
    private int _at; // gleich der Zahl der Zeilen: das, was man gerade schreibt
    private string _draft = "";

    public IReadOnlyList<string> Lines => _lines;

    /// <summary>Abgeschickt. Zweimal dasselbe hintereinander steht nur einmal da.</summary>
    public void Add(string text)
    {
        text = text.Trim();
        if (text.Length > 0 && (_lines.Count == 0 || _lines[^1] != text)) _lines.Add(text);
        if (_lines.Count > Kept) _lines.RemoveAt(0);
        Leave();
    }

    /// <summary>Der Chat geht auf oder zu: wieder ganz hinten anfangen.</summary>
    public void Leave() => (_at, _draft) = (_lines.Count, "");

    /// <summary>Eine Eingabe weiter zurück; <paramref name="now"/> ist, was gerade im Feld steht. null: Es gibt keine ältere.</summary>
    public string? Older(string now)
    {
        if (_at == 0) return null;
        if (_at == _lines.Count) _draft = now;
        return _lines[--_at];
    }

    /// <summary>Wieder nach vorn, zuletzt zu dem, was man angefangen hatte. null: Man ist schon dort.</summary>
    public string? Newer() => _at >= _lines.Count ? null : ++_at == _lines.Count ? _draft : _lines[_at];
}
