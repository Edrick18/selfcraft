namespace Selfcraft.Core.Content;

/// <summary>
/// Schach nach den üblichen Regeln: Rochade, Schlagen im Vorübergehen, Umwandlung, Schachgebot, Matt und Patt. Unentschieden von selbst bei dreimal derselben
/// Stellung, nach fünfzig Zügen ohne Schlag und Bauernzug und wenn keiner mehr mattsetzen kann. Felder: a1 = 0, h1 = 7, h8 = 63.
/// </summary>
public sealed class ChessGame : TableGame
{
    public const int Pawn = 1, Knight = 2, Bishop = 3, Rook = 4, Queen = 5, King = 6;

    /// <summary>Figur je Feld, 0 = leer; Schwarz hat das achte Bit.</summary>
    private readonly byte[] _at = new byte[64];
    private readonly List<(int Type, int Side)> _taken = [];
    private readonly Seen _seen = new();
    private int _castle = 15, _passant = -1, _quiet; // Rochaderechte: 1 weiß kurz, 2 weiß lang, 4 schwarz kurz, 8 schwarz lang

    private static readonly (int X, int Y)[] Jumps = [(1, 2), (2, 1), (2, -1), (1, -2), (-1, -2), (-2, -1), (-2, 1), (-1, 2)];
    private static readonly (int X, int Y)[] Rays = [(1, 0), (0, 1), (-1, 0), (0, -1), (1, 1), (-1, 1), (-1, -1), (1, -1)];

    public ChessGame()
    {
        byte[] back = [Rook, Knight, Bishop, Queen, King, Bishop, Knight, Rook];
        for (int f = 0; f < 8; f++)
        {
            _at[f] = back[f];
            _at[8 + f] = Pawn;
            _at[48 + f] = Pawn | 8;
            _at[56 + f] = (byte)(back[f] | 8);
        }
        _seen.Add(Key());
    }

    public override TableKind Kind => TableKind.Chess;

    public override bool InCheck => Attacked(KingOf(Turn), 1 - Turn);

    public int TypeAt(int square) => _at[square] & 7;
    public int SideAt(int square) => _at[square] == 0 ? -1 : _at[square] >> 3;

    private int KingOf(int side) => Array.IndexOf(_at, (byte)(King | side << 3));

    private bool Attacked(int square, int by)
    {
        int x = square % 8, y = square / 8, mine = by << 3;
        int py = y - (by == 0 ? 1 : -1); // dort stünde der Bauer
        if (py is >= 0 and < 8)
            foreach (int px in (ReadOnlySpan<int>)[x - 1, x + 1])
                if (px is >= 0 and < 8 && _at[py * 8 + px] == (Pawn | mine)) return true;
        foreach (var (dx, dy) in Jumps)
            if (x + dx is >= 0 and < 8 && y + dy is >= 0 and < 8 && _at[(y + dy) * 8 + x + dx] == (Knight | mine)) return true;
        for (int r = 0; r < 8; r++)
            for (int i = 1, cx = x + Rays[r].X, cy = y + Rays[r].Y; cx is >= 0 and < 8 && cy is >= 0 and < 8; i++, cx += Rays[r].X, cy += Rays[r].Y)
            {
                int p = _at[cy * 8 + cx];
                if (p == 0) continue;
                if (p >> 3 == by && ((p & 7) == Queen || (p & 7) == (r < 4 ? Rook : Bishop) || (p & 7) == King && i == 1)) return true;
                break;
            }
        return false;
    }

    protected override List<GameMove> Find()
    {
        var all = new List<GameMove>();
        for (int s = 0; s < 64; s++)
            if (SideAt(s) == Turn) From(s, all);
        all.RemoveAll(m => !Safe(m));
        return all;
    }

    private void From(int s, List<GameMove> all)
    {
        int x = s % 8, y = s / 8, type = TypeAt(s);
        switch (type)
        {
            case Pawn:
            {
                int up = Turn == 0 ? 1 : -1, home = Turn == 0 ? 1 : 6;
                if (_at[s + 8 * up] == 0)
                {
                    Step(s, s + 8 * up, all);
                    if (y == home && _at[s + 16 * up] == 0) Add(s, s + 16 * up, all);
                }
                foreach (int cx in (ReadOnlySpan<int>)[x - 1, x + 1])
                    if (cx is >= 0 and < 8 && (y + up) * 8 + cx is var to && (SideAt(to) == 1 - Turn || to == _passant)) Step(s, to, all);
                break;
            }
            case Knight or King:
                foreach (var (dx, dy) in type == Knight ? Jumps : Rays)
                    if (x + dx is >= 0 and < 8 && y + dy is >= 0 and < 8 && SideAt((y + dy) * 8 + x + dx) != Turn) Add(s, (y + dy) * 8 + x + dx, all);
                if (type == King) Castle(s, all);
                break;
            default:
                for (int r = type == Bishop ? 4 : 0; r < (type == Rook ? 4 : 8); r++)
                    for (int cx = x + Rays[r].X, cy = y + Rays[r].Y; cx is >= 0 and < 8 && cy is >= 0 and < 8; cx += Rays[r].X, cy += Rays[r].Y)
                    {
                        int to = cy * 8 + cx;
                        if (SideAt(to) != Turn) Add(s, to, all);
                        if (_at[to] != 0) break;
                    }
                break;
        }
    }

    /// <summary>Ein Schritt des Bauern; auf der letzten Reihe wird er Dame, Turm, Läufer oder Springer.</summary>
    private static void Step(int from, int to, List<GameMove> all)
    {
        if (to / 8 is 0 or 7)
            for (int t = Queen; t >= Knight; t--) all.Add(new GameMove((byte)from, (byte)to, (byte)t));
        else Add(from, to, all);
    }

    private static void Add(int from, int to, List<GameMove> all) => all.Add(new GameMove((byte)from, (byte)to));

    /// <summary>Rochade: König und Turm noch nie bewegt, nichts dazwischen, der König nicht im Schach und über kein bedrohtes Feld.</summary>
    private void Castle(int king, List<GameMove> all)
    {
        int home = Turn * 56 + 4, rights = _castle >> Turn * 2;
        if (king != home || (rights & 3) == 0 || Attacked(king, 1 - Turn)) return;
        if ((rights & 1) != 0 && _at[home + 1] == 0 && _at[home + 2] == 0 && !Attacked(home + 1, 1 - Turn)) Add(king, home + 2, all);
        if ((rights & 2) != 0 && _at[home - 1] == 0 && _at[home - 2] == 0 && _at[home - 3] == 0 && !Attacked(home - 1, 1 - Turn)) Add(king, home - 2, all);
    }

    /// <summary>Bleibt der eigene König nach dem Zug ohne Schach?</summary>
    private bool Safe(GameMove m)
    {
        byte moved = _at[m.From], hit = _at[m.To];
        int beside = (moved & 7) == Pawn && m.To == _passant ? m.To + (Turn == 0 ? -8 : 8) : -1;
        byte passed = beside >= 0 ? _at[beside] : (byte)0;
        (_at[m.From], _at[m.To]) = (0, moved);
        if (beside >= 0) _at[beside] = 0;
        bool safe = !Attacked(KingOf(Turn), 1 - Turn);
        (_at[m.From], _at[m.To]) = (moved, hit);
        if (beside >= 0) _at[beside] = passed;
        return safe;
    }

    protected override void Apply(GameMove m)
    {
        int type = TypeAt(m.From), back = Turn == 0 ? -8 : 8;
        bool struck = _at[m.To] != 0;
        if (struck) _taken.Add((TypeAt(m.To), SideAt(m.To)));
        else if (type == Pawn && m.To == _passant)
        {
            _taken.Add((Pawn, 1 - Turn));
            _at[m.To + back] = 0;
            struck = true;
        }
        _at[m.To] = m.Extra != 0 ? (byte)(m.Extra | Turn << 3) : _at[m.From];
        _at[m.From] = 0;
        if (type == King && System.Math.Abs(m.To - m.From) == 2)
        {
            int corner = m.To > m.From ? m.From + 3 : m.From - 4;
            _at[(m.From + m.To) / 2] = _at[corner];
            _at[corner] = 0;
        }
        foreach (int s in (ReadOnlySpan<int>)[m.From, m.To])
            _castle &= s switch { 0 => ~2, 7 => ~1, 4 => ~3, 56 => ~8, 63 => ~4, 60 => ~12, _ => ~0 };
        _passant = type == Pawn && System.Math.Abs(m.To - m.From) == 16 ? (m.From + m.To) / 2 : -1;
        _quiet = struck || type == Pawn ? 0 : _quiet + 1;
        if (_quiet == 0) _seen.Clear(); // dorthin führt kein Zug zurück
        Turn = 1 - Turn;
    }

    protected override void Settle()
    {
        int seen = _seen.Add(Key());
        if (Legal().Count == 0) Finish(InCheck ? 1 - Turn : -1, InCheck ? EndReason.Checkmate : EndReason.Stalemate);
        else if (TooFew()) Finish(-1, EndReason.TooFewPieces);
        else if (seen >= 3) Finish(-1, EndReason.Threefold);
        else if (_quiet >= 100) Finish(-1, EndReason.FiftyMoves);
    }

    /// <summary>Dieselbe Stellung: dieselben Figuren, derselbe am Zug, dieselben Rochaden und dasselbe Schlagen im Vorübergehen (nur wenn es wirklich geht).</summary>
    private string Key()
    {
        int passant = -1;
        if (_passant >= 0)
        {
            var moves = new List<GameMove>();
            for (int dx = -1; dx <= 1; dx += 2)
                if (_passant % 8 + dx is >= 0 and < 8 && _passant + (Turn == 0 ? -8 : 8) + dx is var s && _at[s] == (Pawn | Turn << 3)) moves.Add(new GameMove((byte)s, (byte)_passant));
            if (moves.Exists(Safe)) passant = _passant;
        }
        return string.Create(67, (_at, Turn, _castle, passant), static (span, k) =>
        {
            for (int i = 0; i < 64; i++) span[i] = (char)('A' + k._at[i]);
            (span[64], span[65], span[66]) = ((char)('0' + k.Turn), (char)('A' + k._castle), (char)('A' + k.passant + 1));
        });
    }

    /// <summary>Kann keiner mehr mattsetzen? König gegen König, auch mit einer Leichtfigur, oder nur Läufer auf Feldern einer Farbe.</summary>
    private bool TooFew()
    {
        int light = 0, colours = 0, knights = 0;
        for (int s = 0; s < 64; s++)
            switch (TypeAt(s))
            {
                case Pawn or Rook or Queen: return false;
                case Knight: (light, knights) = (light + 1, knights + 1); break;
                case Bishop: (light, colours) = (light + 1, colours | 1 << (s % 8 + s / 8) % 2); break;
            }
        return light <= 1 || knights == 0 && colours != 3;
    }

    public override IEnumerable<GamePiece> Pieces()
    {
        for (int s = 0; s < 64; s++)
            if (_at[s] != 0) yield return new GamePiece(s, 0, TypeAt(s), SideAt(s));
        int[] n = [0, 0];
        foreach (var (type, side) in _taken) yield return new GamePiece(Taken, n[side]++, type, side);
    }

    public override string Write(GameMove m, string letters)
    {
        int type = TypeAt(m.From);
        if (type == King && System.Math.Abs(m.To - m.From) == 2) return m.To > m.From ? "0-0" : "0-0-0";
        bool struck = _at[m.To] != 0 || type == Pawn && m.To == _passant;
        return $"{(type > Pawn ? letters[type - Knight].ToString() : "")}{Square(m.From)}{(struck ? "x" : "-")}{Square(m.To)}{(m.Extra != 0 ? letters[m.Extra - Knight].ToString() : "")}";
    }

    /// <summary>Für Tests: stellt eine Stellung in der üblichen Kurzschrift auf (FEN).</summary>
    public static ChessGame FromFen(string fen)
    {
        var parts = fen.Split(' ');
        var game = new ChessGame();
        Array.Clear(game._at);
        int x = 0, y = 7;
        foreach (char c in parts[0])
            if (c == '/') (x, y) = (0, y - 1);
            else if (char.IsDigit(c)) x += c - '0';
            else game._at[y * 8 + x++] = (byte)(" pnbrqk".IndexOf(char.ToLowerInvariant(c)) | (char.IsLower(c) ? 8 : 0));
        game.Turn = parts[1] == "w" ? 0 : 1;
        game._castle = (parts[2].Contains('K') ? 1 : 0) | (parts[2].Contains('Q') ? 2 : 0) | (parts[2].Contains('k') ? 4 : 0) | (parts[2].Contains('q') ? 8 : 0);
        game._passant = parts[3] == "-" ? -1 : parts[3][0] - 'a' + (parts[3][1] - '1') * 8;
        if (parts.Length > 4) game._quiet = int.Parse(parts[4], System.Globalization.CultureInfo.InvariantCulture);
        game._seen.Clear();
        game._seen.Add(game.Key());
        return game;
    }

    /// <summary>Für Tests: so viele Zugfolgen gibt es von hier, <paramref name="depth"/> Züge tief.</summary>
    public long Count(int depth)
    {
        var moves = Find();
        if (depth <= 1) return moves.Count;
        long sum = 0;
        foreach (var m in moves)
        {
            var next = new ChessGame();
            Array.Copy(_at, next._at, 64);
            (next.Turn, next._castle, next._passant) = (Turn, _castle, _passant);
            next.Apply(m);
            sum += next.Count(depth - 1);
        }
        return sum;
    }
}
