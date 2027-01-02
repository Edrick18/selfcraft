namespace Selfcraft.Core.Content;

/// <summary>
/// Mühle: 24 Punkte auf drei Ringen, je neun Steine. Erst setzen, dann ziehen, mit nur noch drei Steinen springen. Wer drei in eine Reihe bringt, nimmt dem
/// anderen einen Stein, der in keiner Mühle steht (es sei denn, alle stehen in Mühlen). Verloren hat, wem nur zwei bleiben oder wer nicht mehr ziehen kann.
/// Punkte: je Ring acht, von der Ecke links unten im Uhrzeigersinn, der äußere zuerst; ungerade sind die Mitten der Seiten.
/// </summary>
public sealed class MorrisGame : TableGame
{
    public const int Points = 24, Stones = 9, QuietMoves = 100;

    /// <summary>Gedachte Herkunft: aus der Hand gesetzt; Wegnehmen eines fremden Steins.</summary>
    public const byte FromHand = 250, Take = 251;

    private readonly sbyte[] _at = new sbyte[Points]; // 0 leer, sonst Seite + 1
    private readonly int[] _hand = [Stones, Stones], _left = [Stones, Stones];
    private readonly Seen _seen = new();
    private bool _taking;
    private int _quiet;

    public override TableKind Kind => TableKind.Morris;

    /// <summary>Muss der Spieler am Zug gerade einen fremden Stein wegnehmen?</summary>
    public bool Taking => _taking;

    public int InHand(int side) => _hand[side];
    public int LeftOf(int side) => _left[side];
    public int SideAt(int point) => _at[point] - 1;

    /// <summary>Darf diese Seite springen?</summary>
    public bool Flies(int side) => _hand[side] == 0 && _left[side] == 3;

    public static readonly int[][] Lines =
    [
        .. from ring in Enumerable.Range(0, 3) from side in Enumerable.Range(0, 4) select (int[])[ring * 8 + side * 2, ring * 8 + side * 2 + 1, ring * 8 + (side * 2 + 2) % 8],
        .. from middle in Enumerable.Range(0, 4) select (int[])[middle * 2 + 1, 8 + middle * 2 + 1, 16 + middle * 2 + 1],
    ];

    public static IEnumerable<int> Beside(int p)
    {
        int ring = p / 8, at = p % 8;
        yield return ring * 8 + (at + 1) % 8;
        yield return ring * 8 + (at + 7) % 8;
        if (at % 2 == 0) yield break;
        if (ring > 0) yield return p - 8;
        if (ring < 2) yield return p + 8;
    }

    private bool InMill(int p) => _at[p] != 0 && Lines.Any(l => l.Contains(p) && l.All(q => _at[q] == _at[p]));

    protected override List<GameMove> Find()
    {
        var all = new List<GameMove>();
        if (_taking)
        {
            var theirs = Enumerable.Range(0, Points).Where(p => SideAt(p) == 1 - Turn).ToList();
            var loose = theirs.Where(p => !InMill(p)).ToList();
            foreach (int p in loose.Count > 0 ? loose : theirs) all.Add(new GameMove(Take, (byte)p));
            return all;
        }
        for (int to = 0; to < Points; to++)
        {
            if (_at[to] != 0) continue;
            if (_hand[Turn] > 0) all.Add(new GameMove(FromHand, (byte)to));
            else if (Flies(Turn)) all.AddRange(Enumerable.Range(0, Points).Where(p => SideAt(p) == Turn).Select(p => new GameMove((byte)p, (byte)to)));
            else all.AddRange(Beside(to).Where(p => SideAt(p) == Turn).Select(p => new GameMove((byte)p, (byte)to)));
        }
        return all;
    }

    protected override void Apply(GameMove m)
    {
        if (m.From == Take)
        {
            _at[m.To] = 0;
            _left[1 - Turn]--;
            _taking = false;
            _quiet = 0;
            _seen.Clear();
            Turn = 1 - Turn;
            return;
        }
        if (m.From == FromHand) _hand[Turn]--;
        else
        {
            _at[m.From] = 0;
            _quiet++;
        }
        _at[m.To] = (sbyte)(Turn + 1);
        _taking = InMill(m.To);
        if (!_taking) Turn = 1 - Turn;
    }

    protected override void Settle()
    {
        if (_taking) return;
        if (_left[Turn] < 3) Finish(1 - Turn, EndReason.NoPieces);
        else if (Legal().Count == 0) Finish(1 - Turn, EndReason.NoMoves);
        else if (_hand[0] + _hand[1] == 0 && _seen.Add(string.Concat(_at.Select(b => (char)('A' + b))) + Turn) >= 3) Finish(-1, EndReason.Threefold);
        else if (_quiet >= QuietMoves) Finish(-1, EndReason.FiftyMoves);
    }

    public override IEnumerable<GamePiece> Pieces()
    {
        for (int p = 0; p < Points; p++)
            if (_at[p] != 0) yield return new GamePiece(p, 0, 1, SideAt(p));
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < _hand[side]; i++) yield return new GamePiece(Hand, i, 1, side);
            for (int i = 0; i < Stones - _left[side]; i++) yield return new GamePiece(Taken, i, 1, side);
        }
    }

    /// <summary>Spalte und Reihe 0–6, wie in Büchern als a1–g7.</summary>
    public static (int X, int Y) Place(int p)
    {
        int ring = p / 8, far = 3 - ring;
        var (x, y) = (p % 8) switch { 0 => (-1, -1), 1 => (-1, 0), 2 => (-1, 1), 3 => (0, 1), 4 => (1, 1), 5 => (1, 0), 6 => (1, -1), _ => (0, -1) };
        return (3 + x * far, 3 + y * far);
    }

    public static string Name(int p) => Place(p) is var (x, y) ? $"{(char)('a' + x)}{y + 1}" : "";

    public override string Write(GameMove m, string letters) => m.From == FromHand ? Name(m.To) : m.From == Take ? $"x{Name(m.To)}" : $"{Name(m.From)}-{Name(m.To)}";

    /// <summary>Für Tests: alle Steine gesetzt, diese stehen noch.</summary>
    public static MorrisGame Set(int turn, int[] white, int[] black)
    {
        var game = new MorrisGame { Turn = turn };
        foreach (int p in white) game._at[p] = 1;
        foreach (int p in black) game._at[p] = 2;
        (game._hand[0], game._hand[1], game._left[0], game._left[1]) = (0, 0, white.Length, black.Length);
        return game;
    }
}
