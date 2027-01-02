namespace Selfcraft.Core.Content;

/// <summary>
/// Dame auf 8 × 8 Feldern nach deutschen Regeln: je zwölf Steine auf den dunklen Feldern. Steine ziehen und schlagen nur vorwärts, schlagen muss man, wenn man
/// kann, und weiter, solange es geht; welchen Weg, wählt der Spieler. Auf der letzten Reihe wird ein Stein zur Dame; sie zieht und schlägt beliebig weit in alle
/// Richtungen und landet auf einem freien Feld dahinter. Jeder Sprung einer Kette ist ein eigener Schritt, geschlagene Steine gehen erst am Ende vom Brett.
/// </summary>
public sealed class DraughtsGame : TableGame
{
    public const int Man = 1, Queen = 2;

    /// <summary>So viele Züge beider Seiten nur mit Damen und ohne Schlag, dann ist es unentschieden.</summary>
    public const int QuietMoves = 50;

    private readonly byte[] _at = new byte[64]; // wie beim Schach: a1 = 0, Schwarz mit dem achten Bit
    private readonly List<int> _struck = []; // in der laufenden Kette geschlagen, noch auf dem Brett
    private readonly int[] _lost = [0, 0];
    private readonly Seen _seen = new();
    private int _chain = -1, _quiet;

    public DraughtsGame()
    {
        for (int s = 0; s < 64; s++)
            if (IsDark(s)) _at[s] = (byte)(s < 24 ? Man : s >= 40 ? Man | 8 : 0);
        _seen.Add(Key());
    }

    public override TableKind Kind => TableKind.Draughts;

    public static bool IsDark(int s) => (s % 8 + s / 8) % 2 == 0;

    public int TypeAt(int square) => _at[square] & 7;
    public int SideAt(int square) => _at[square] == 0 ? -1 : _at[square] >> 3;

    /// <summary>Das Feld, von dem die Kette weitergehen muss, oder -1.</summary>
    public int Chain => _chain;

    protected override List<GameMove> Find()
    {
        var jumps = new List<GameMove>();
        for (int s = 0; s < 64; s++)
            if (SideAt(s) == Turn && (_chain < 0 || _chain == s)) Jumps(s, jumps);
        if (jumps.Count > 0 || _chain >= 0) return jumps;
        for (int s = 0; s < 64; s++)
        {
            if (SideAt(s) != Turn) continue;
            foreach (var (dx, dy) in Ways(s, TypeAt(s)))
                for (int to = Next(s, dx, dy); to >= 0 && _at[to] == 0; to = TypeAt(s) == Queen ? Next(to, dx, dy) : -1) jumps.Add(new GameMove((byte)s, (byte)to));
        }
        return jumps;
    }

    private void Jumps(int s, List<GameMove> all)
    {
        bool queen = TypeAt(s) == Queen;
        foreach (var (dx, dy) in Ways(s, TypeAt(s)))
        {
            int over = Next(s, dx, dy);
            while (queen && over >= 0 && _at[over] == 0) over = Next(over, dx, dy);
            if (over < 0 || SideAt(over) != 1 - Turn || _struck.Contains(over)) continue;
            for (int to = Next(over, dx, dy); to >= 0 && _at[to] == 0; to = queen ? Next(to, dx, dy) : -1) all.Add(new GameMove((byte)s, (byte)to));
        }
    }

    private (int, int)[] Ways(int s, int type) => type == Queen ? [(1, 1), (-1, 1), (1, -1), (-1, -1)] : SideAt(s) == 0 ? [(1, 1), (-1, 1)] : [(1, -1), (-1, -1)];

    private static int Next(int s, int dx, int dy) => s % 8 + dx is >= 0 and < 8 and var x && s / 8 + dy is >= 0 and < 8 and var y ? y * 8 + x : -1;

    /// <summary>Der Stein, den dieser Zug überspringt, oder -1.</summary>
    private int Jumped(GameMove m)
    {
        int dx = System.Math.Sign(m.To % 8 - m.From % 8), dy = System.Math.Sign(m.To / 8 - m.From / 8);
        for (int s = Next(m.From, dx, dy); s >= 0 && s != m.To; s = Next(s, dx, dy))
            if (_at[s] != 0) return s;
        return -1;
    }

    protected override void Apply(GameMove m)
    {
        int over = Jumped(m), type = TypeAt(m.From);
        (_at[m.To], _at[m.From]) = (_at[m.From], 0);
        _quiet = over >= 0 || type == Man ? 0 : _quiet + 1;
        if (_quiet == 0) _seen.Clear();
        if (over >= 0)
        {
            _struck.Add(over);
            if (!(type == Man && m.To / 8 == (Turn == 0 ? 7 : 0)))
            {
                var more = new List<GameMove>();
                Jumps(m.To, more);
                if (more.Count > 0)
                {
                    _chain = m.To;
                    return;
                }
            }
            foreach (int s in _struck) _at[s] = 0;
            _lost[1 - Turn] += _struck.Count;
            _struck.Clear();
        }
        _chain = -1;
        if (type == Man && m.To / 8 == (Turn == 0 ? 7 : 0)) _at[m.To]++; // zur Dame
        Turn = 1 - Turn;
    }

    protected override void Settle()
    {
        if (_chain >= 0) return;
        if (_lost[Turn] >= 12) Finish(1 - Turn, EndReason.NoPieces);
        else if (Legal().Count == 0) Finish(1 - Turn, EndReason.NoMoves);
        else if (_seen.Add(Key()) >= 3) Finish(-1, EndReason.Threefold);
        else if (_quiet >= QuietMoves) Finish(-1, EndReason.FiftyMoves);
    }

    private string Key() => string.Concat(_at.Select(b => (char)('A' + b))) + Turn;

    public override IEnumerable<GamePiece> Pieces()
    {
        for (int s = 0; s < 64; s++)
            if (_at[s] != 0) yield return new GamePiece(s, 0, TypeAt(s), SideAt(s));
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < _lost[side]; i++) yield return new GamePiece(Taken, i, Man, side);
    }

    /// <summary>Ein weiterer Sprung derselben Kette ist nur sein Ende: „d4xb6“, dann „xd8“.</summary>
    public override string Write(GameMove m, string letters) => _chain >= 0 ? $"x{Square(m.To)}" : $"{Square(m.From)}{(Jumped(m) >= 0 ? "x" : "-")}{Square(m.To)}";

    /// <summary>Für Tests: Steine auf benannten Feldern, „w a1“, „W“ für eine Dame.</summary>
    public static DraughtsGame Set(int turn, params string[] pieces)
    {
        var game = new DraughtsGame { Turn = turn };
        Array.Clear(game._at);
        foreach (string p in pieces)
            game._at[p[1] - 'a' + (p[2] - '1') * 8] = (byte)((char.IsUpper(p[0]) ? Queen : Man) | (char.ToLowerInvariant(p[0]) == 'b' ? 8 : 0));
        for (int side = 0; side < 2; side++) game._lost[side] = 12 - game._at.Count(b => b != 0 && b >> 3 == side);
        game._seen.Clear();
        game._seen.Add(game.Key());
        return game;
    }
}
