namespace Selfcraft.Core.Content;

/// <summary>
/// Backgammon: je fünfzehn Steine auf 24 Spitzen. Weiß läuft von Spitze 23 nach 0, Schwarz von 0 nach 23. Der erste Wurf entscheidet, wer beginnt; ein Pasch
/// gilt viermal. Beide Würfel müssen gespielt werden, wenn es geht, sonst der größere. Wer auf der Bar steht, muss erst wieder herein; ausgewürfelt wird, wenn
/// alle im Heimfeld stehen. Ohne erlaubten Zug ist gleich der andere dran. Einen Verdopplungswürfel gibt es nicht.
/// </summary>
public sealed class BackgammonGame : TableGame
{
    public const int Points = 24, Checkers = 15;
    public const byte Bar = 24, Off = 25;

    private readonly int[][] _men = [new int[26], new int[26]];
    private readonly List<int> _dice = [];
    private bool _opening = true, _waiting = true;

    public BackgammonGame()
    {
        foreach (var (point, count) in ((int, int)[])[(23, 2), (12, 5), (7, 3), (5, 5)]) (_men[0][point], _men[1][23 - point]) = (count, count);
    }

    public override TableKind Kind => TableKind.Backgammon;

    public override bool NeedsRoll => _waiting && !Over;

    /// <summary>Entscheidet der nächste Wurf erst, wer beginnt?</summary>
    public bool Opening => _opening;

    /// <summary>Der letzte Wurf, 0 wenn noch keiner fiel.</summary>
    public (int A, int B) Dice { get; private set; }

    /// <summary>Wer ihn warf; beim ersten Wurf gehört jedem einer.</summary>
    public int Thrower { get; private set; }

    /// <summary>War beim letzten Wurf kein Zug möglich?</summary>
    public bool Passed { get; private set; }

    /// <summary>Die Augen, die noch zu spielen sind.</summary>
    public IReadOnlyList<int> Left => _dice;

    public int Count(int side, int point) => _men[side][point];

    /// <summary>So viele Augen braucht diese Seite noch bis ins Ziel.</summary>
    public int Pips(int side) => Enumerable.Range(0, Points).Sum(p => _men[side][p] * Far(side, p)) + _men[side][Bar] * 25;

    /// <summary>Wie weit es von hier bis ins Ziel ist: 1–24.</summary>
    private static int Far(int side, int point) => side == 0 ? point + 1 : Points - point;

    private static int At(int side, int far) => side == 0 ? far - 1 : Points - far;

    protected override bool Rolled(int a, int b)
    {
        if (_opening)
        {
            if (a == b) return false; // gleich: noch einmal
            Turn = a > b ? 0 : 1;
            _opening = false;
        }
        (Dice, Thrower, _waiting) = ((a, b), Turn, false);
        _dice.Clear();
        _dice.AddRange(a == b ? [a, a, a, a] : [a, b]);
        Passed = Find().Count == 0;
        if (Passed) Pass();
        return true;
    }

    private void Pass()
    {
        _dice.Clear();
        Turn = 1 - Turn;
        _waiting = true;
    }

    protected override List<GameMove> Find()
    {
        var all = new List<GameMove>();
        var dice = _dice.Distinct().ToList();
        foreach (int d in dice) Steps(d, all);
        if (all.Count == 0 || _dice.Count == 1) return all;
        // So viele Würfel spielen wie möglich: Ein Zug, der das verbaut, ist nicht erlaubt
        var deep = all.Select(m => (Move: m, Uses: Uses(m))).ToList();
        int most = deep.Max(x => x.Uses);
        all = deep.Where(x => x.Uses == most).Select(x => x.Move).ToList();
        if (most == 1 && dice.Count == 2 && all.Exists(m => m.Extra == dice.Max())) all.RemoveAll(m => m.Extra != dice.Max());
        return all;
    }

    /// <summary>Wie viele Würfel sich mit diesem Zug zuerst höchstens spielen lassen.</summary>
    private int Uses(GameMove m)
    {
        bool hit = Shift(m);
        _dice.Remove(m.Extra);
        int best = 0;
        if (_dice.Count > 0)
        {
            var next = new List<GameMove>();
            foreach (int d in _dice.Distinct().ToList()) Steps(d, next);
            foreach (var n in next)
            {
                best = System.Math.Max(best, Uses(n));
                if (best == _dice.Count) break; // mehr geht nicht
            }
        }
        _dice.Add(m.Extra);
        Back(m, hit);
        return best + 1;
    }

    private void Steps(int die, List<GameMove> all)
    {
        var mine = _men[Turn];
        if (mine[Bar] > 0)
        {
            int to = At(Turn, 25 - die);
            if (_men[1 - Turn][to] < 2) all.Add(new GameMove(Bar, (byte)to, (byte)die));
            return;
        }
        int farthest = 0;
        for (int p = 0; p < Points; p++)
            if (mine[p] > 0) farthest = System.Math.Max(farthest, Far(Turn, p));
        for (int p = 0; p < Points; p++)
        {
            if (mine[p] == 0) continue;
            int far = Far(Turn, p);
            if (far > die)
            {
                int to = At(Turn, far - die);
                if (_men[1 - Turn][to] < 2) all.Add(new GameMove((byte)p, (byte)to, (byte)die));
            }
            else if (farthest <= 6 && (far == die || far == farthest)) all.Add(new GameMove((byte)p, Off, (byte)die));
        }
    }

    /// <summary>Versetzt einen Stein; true, wenn er einen fremden auf die Bar schickt.</summary>
    private bool Shift(GameMove m)
    {
        _men[Turn][m.From]--;
        _men[Turn][m.To]++;
        if (m.To >= Points || _men[1 - Turn][m.To] == 0) return false;
        _men[1 - Turn][m.To]--;
        _men[1 - Turn][Bar]++;
        return true;
    }

    private void Back(GameMove m, bool hit)
    {
        _men[Turn][m.From]++;
        _men[Turn][m.To]--;
        if (!hit) return;
        _men[1 - Turn][m.To]++;
        _men[1 - Turn][Bar]--;
    }

    protected override void Apply(GameMove m)
    {
        Shift(m);
        _dice.Remove(m.Extra);
    }

    protected override void Settle()
    {
        if (_waiting) return;
        if (_men[Turn][Off] == Checkers)
        {
            int other = 1 - Turn;
            bool home = _men[other][Bar] > 0 || Enumerable.Range(0, Points).Any(p => _men[other][p] > 0 && Far(Turn, p) <= 6);
            Worth = _men[other][Off] > 0 ? 1 : home ? 3 : 2;
            Finish(Turn, EndReason.BornOff);
        }
        else if (_dice.Count == 0 || Find().Count == 0) Pass();
    }

    public override IEnumerable<GamePiece> Pieces()
    {
        for (int side = 0; side < 2; side++)
        for (int p = 0; p <= Off; p++)
        for (int i = 0; i < _men[side][p]; i++) yield return new GamePiece(p, i, 1, side);
    }

    /// <summary>Spitzen heißen von der Seite aus, die zieht, 24 bis 1.</summary>
    public override string Write(GameMove m, string letters)
    {
        bool hit = m.To < Points && _men[1 - Turn][m.To] == 1;
        return $"{(m.From == Bar ? "Bar" : Far(Turn, m.From))}/{(m.To == Off ? "0" : Far(Turn, m.To))}{(hit ? "x" : "")}";
    }

    /// <summary>Für Tests: eine Stellung (Spitze, Anzahl), der Rest ist ausgewürfelt; <paramref name="turn"/> muss würfeln.</summary>
    public static BackgammonGame Set(int turn, (int Point, int Count)[] white, (int Point, int Count)[] black)
    {
        var game = new BackgammonGame { Turn = turn, _opening = false };
        for (int side = 0; side < 2; side++)
        {
            Array.Clear(game._men[side]);
            foreach (var (p, n) in side == 0 ? white : black) game._men[side][p] += n;
            game._men[side][Off] = Checkers - game._men[side].Sum();
        }
        return game;
    }
}
