namespace Selfcraft.Core.Content;

/// <summary>Die Brettspiele am Tisch. Nur hinten anfügen: steckt in Kennungen und Spielständen.</summary>
public enum TableKind : byte { Morris, Draughts, Chess, Backgammon }

/// <summary>Woran eine Partie endete. Nur hinten anfügen.</summary>
public enum EndReason : byte
{
    None, Checkmate, Stalemate, Threefold, FiftyMoves, TooFewPieces, NoPieces, NoMoves, BornOff, Resigned, Agreed, TooLong,
}

/// <summary>
/// Ein Schritt einer Partie: von einem Feld auf ein anderes. <see cref="Extra"/> ist die Figur, in die sich ein Bauer verwandelt, oder der benutzte Würfel.
/// Neben Zügen stehen auch Würfe und Aufgaben in der Liste (<see cref="TableGame.Roll"/>, <see cref="TableGame.Resign"/>, <see cref="TableGame.Agree"/>).
/// </summary>
public readonly record struct GameMove(byte From, byte To, byte Extra = 0);

/// <summary>Ein Stein oder eine Figur für die Zeichnung. <see cref="Index"/> zählt, was auf demselben Feld liegt.</summary>
public readonly record struct GamePiece(int Point, int Index, int Type, int Side);

/// <summary>
/// Eine Partie Mühle, Dame, Schach oder Backgammon. Sie besteht allein aus der Liste ihrer Schritte: Server und Spiel spielen dieselbe Liste nach und sehen
/// darum immer dasselbe, und ein Spielstand kann keine Stellung enthalten, die es nicht geben darf. Seite 0 ist Weiß und beginnt (außer beim Backgammon,
/// dort entscheidet der erste Wurf).
/// </summary>
public abstract class TableGame
{
    public const byte Roll = 255, Resign = 254, Agree = 253;

    /// <summary>Gedachte Felder neben dem Brett: geschlagen; noch in der Hand.</summary>
    public const int Taken = 200, Hand = 201;

    /// <summary>Länger wird keine Partie; danach ist sie unentschieden.</summary>
    public const int MaxSteps = 1600;

    private readonly List<GameMove> _history = [];
    private IReadOnlyList<GameMove>? _legal;

    public abstract TableKind Kind { get; }

    /// <summary>Wer am Zug ist.</summary>
    public int Turn { get; protected set; }

    public bool Over => Reason != EndReason.None;

    /// <summary>Wer gewonnen hat, -1 für unentschieden oder eine laufende Partie.</summary>
    public int Winner { get; private set; } = -1;

    public EndReason Reason { get; private set; }

    /// <summary>Wie viel der Sieg zählt: beim Backgammon 1, 2 (Gammon) oder 3, sonst 1.</summary>
    public int Worth { get; protected set; } = 1;

    public IReadOnlyList<GameMove> History => _history;

    /// <summary>Wartet die Partie auf einen Wurf? Nur beim Backgammon.</summary>
    public virtual bool NeedsRoll => false;

    /// <summary>Steht der König am Zug im Schach?</summary>
    public virtual bool InCheck => false;

    public static TableGame New(TableKind kind) => kind switch
    {
        TableKind.Morris => new MorrisGame(), TableKind.Draughts => new DraughtsGame(), TableKind.Chess => new ChessGame(), _ => new BackgammonGame(),
    };

    /// <summary>Spielt die Schritte nach, so weit sie erlaubt sind.</summary>
    public static TableGame Replay(TableKind kind, IEnumerable<GameMove> steps)
    {
        var game = New(kind);
        foreach (var m in steps)
            if (!game.Enter(m)) break;
        return game;
    }

    /// <summary>Alle erlaubten Züge; leer, wenn erst gewürfelt werden muss oder die Partie vorbei ist.</summary>
    public IReadOnlyList<GameMove> Legal() => _legal ??= Over || NeedsRoll ? [] : Find();

    /// <summary>Ein Zug des Spielers, der dran ist. False: nicht erlaubt, nichts geschieht.</summary>
    public bool Play(GameMove m) => m.From < Agree && Enter(m);

    /// <summary>Ein Wurf. Die Augen bestimmt der Server.</summary>
    public bool Throw(int a, int b) => Enter(new GameMove(Roll, (byte)a, (byte)b));

    /// <summary>Nimmt einen Schritt an: Zug, Wurf, Aufgabe oder vereinbartes Unentschieden.</summary>
    public bool Enter(GameMove m)
    {
        if (Over) return false;
        switch (m.From)
        {
            case Roll:
                if (!NeedsRoll || m.To is < 1 or > 6 || m.Extra is < 1 or > 6 || !Rolled(m.To, m.Extra)) return false;
                break;
            case Resign:
                if (m.To > 1) return false;
                Finish(1 - m.To, EndReason.Resigned);
                break;
            case Agree:
                Finish(-1, EndReason.Agreed);
                break;
            default:
                if (!Legal().Contains(m)) return false;
                Apply(m);
                break;
        }
        _history.Add(m);
        _legal = null;
        if (!Over) Settle();
        if (!Over && _history.Count >= MaxSteps) Finish(-1, EndReason.TooLong);
        _legal = null;
        return true;
    }

    protected void Finish(int winner, EndReason reason) => (Winner, Reason) = (winner, reason);

    /// <summary>Der letzte Zug (kein Wurf, keine Aufgabe), oder null.</summary>
    public GameMove? Last
    {
        get
        {
            for (int i = _history.Count - 1; i >= 0; i--)
                if (_history[i].From < Agree) return _history[i];
            return null;
        }
    }

    /// <summary>Alle erlaubten Züge der Stellung, ohne auf ein Ende zu sehen.</summary>
    protected abstract List<GameMove> Find();

    /// <summary>Führt einen erlaubten Zug aus und gibt den Zug weiter.</summary>
    protected abstract void Apply(GameMove m);

    /// <summary>Nach jedem Schritt: Ist die Partie vorbei?</summary>
    protected abstract void Settle();

    protected virtual bool Rolled(int a, int b) => false;

    /// <summary>Alles, was auf dem Brett und daneben liegt.</summary>
    public abstract IEnumerable<GamePiece> Pieces();

    /// <summary>Wie ein Schritt in der Zugliste heißt. <paramref name="letters"/>: Springer, Läufer, Turm, Dame, König in der Sprache des Spielers.</summary>
    public abstract string Write(GameMove m, string letters);

    /// <summary>Die Zugliste in Worten, mit der Seite, die zog.</summary>
    public List<(int Side, string Text)> Notes(string letters)
    {
        var all = new List<(int, string)>();
        var game = New(Kind);
        foreach (var m in _history)
        {
            int side = m.From == Resign ? m.To : game.Turn;
            string text = m.From < Agree ? game.Write(m, letters) : m.From == Roll ? $"{m.To}-{m.Extra}" : "";
            if (!game.Enter(m)) break;
            if (game.Kind == TableKind.Chess && m.From < Agree) text += game.Reason == EndReason.Checkmate ? "#" : game.InCheck ? "+" : "";
            if (m.From == Roll && game is BackgammonGame dice)
            {
                side = dice.Thrower;
                text += dice.Passed ? " –" : ":";
            }
            if (text.Length > 0) all.Add((side, text));
        }
        return all;
    }

    /// <summary>Zählt, wie oft eine Stellung schon da war.</summary>
    protected sealed class Seen
    {
        private readonly Dictionary<string, int> _count = new(StringComparer.Ordinal);

        public int Add(string key) => _count[key] = _count.GetValueOrDefault(key) + 1;

        public void Clear() => _count.Clear();
    }

    protected static string Square(int s) => $"{(char)('a' + s % 8)}{s / 8 + 1}";
}
