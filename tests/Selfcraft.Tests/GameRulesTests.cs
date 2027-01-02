using Selfcraft.Core.Content;

namespace Selfcraft.Tests;

/// <summary>Paket Games, Regeln ohne Server: Schach, Dame, Mühle, Backgammon und die Rechnung der Kegelbahn.</summary>
public static class GameRulesTests
{
    private static byte Sq(string s) => (byte)(s[0] - 'a' + (s[1] - '1') * 8);

    private static GameMove M(string from, string to, int extra = 0) => new(Sq(from), Sq(to), (byte)extra);

    private static ChessGame Chess(params string[] moves)
    {
        var game = new ChessGame();
        foreach (string m in moves) Assert.True(game.Play(M(m[..2], m[2..4])), $"{m} ist erlaubt");
        return game;
    }

    // ---------------- Schach ----------------

    /// <summary>Zählt alle Zugfolgen und vergleicht mit den bekannten Zahlen: Rochade, en passant, Umwandlung, Fesselung und Schach sind darin.</summary>
    [Test]
    public static void ChessFindsExactlyTheLegalMoves()
    {
        foreach (var (fen, depth, count) in ((string, int, long)[])
                 [
                     ("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1", 4, 197281),
                     ("r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1", 3, 97862),
                     ("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1", 4, 43238),
                     ("r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1", 3, 9467),
                     ("rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8", 3, 62379),
                 ])
            Assert.Equal(count, ChessGame.FromFen(fen).Count(depth), fen);
    }

    [Test]
    public static void ChessEndsByMateStalemateRepetitionFiftyMovesAndBareKings()
    {
        var mate = Chess("f2f3", "e7e5", "g2g4", "d8h4");
        Assert.True(mate is { Over: true, Winner: 1, Reason: EndReason.Checkmate } && mate.Legal().Count == 0 && !mate.Play(M("a2", "a3")), "Narrenmatt");
        Assert.True(mate.Notes("SLTDK")[^1].Text.EndsWith("h4#"), "Matt steht in der Zugliste");

        var stale = ChessGame.FromFen("7k/5K2/8/6Q1/8/8/8/8 w - - 0 1");
        Assert.True(stale.Play(M("g5", "g6")) && stale is { Over: true, Winner: -1, Reason: EndReason.Stalemate }, "Patt");

        var again = Chess("g1f3", "g8f6", "f3g1", "f6g8", "g1f3", "g8f6", "f3g1");
        Assert.True(!again.Over && again.Play(M("f6", "g8")) && again is { Winner: -1, Reason: EndReason.Threefold }, "dreimal dieselbe Stellung");

        var fifty = ChessGame.FromFen("7k/8/8/8/8/8/R7/K7 w - - 99 80");
        Assert.True(fifty.Play(M("a2", "b2")) && fifty is { Winner: -1, Reason: EndReason.FiftyMoves }, "fünfzig Züge");

        var bare = ChessGame.FromFen("7k/8/8/8/8/8/1r6/K7 w - - 0 1");
        Assert.True(bare.Play(M("a1", "b2")) && bare is { Winner: -1, Reason: EndReason.TooFewPieces }, "nur noch Könige");

        var check = Chess("e2e4", "f7f6", "d1h5");
        Assert.True(check.InCheck && !check.Play(M("a7", "a6")) && check.Play(M("g7", "g6")), "im Schach zählt nur, was es abwehrt");
    }

    [Test]
    public static void ChessCastlesTakesInPassingAndPromotes()
    {
        var castle = Chess("e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "f8c5", "e1g1");
        Assert.True(castle.TypeAt(Sq("g1")) == ChessGame.King && castle.TypeAt(Sq("f1")) == ChessGame.Rook && castle.TypeAt(Sq("h1")) == 0, "Rochade");
        Assert.True(castle.Notes("SLTDK")[^1].Text.StartsWith("0-0") || castle.Notes("SLTDK")[^1].Text.StartsWith("O-O"), "Rochade in der Zugliste");

        var passing = Chess("e2e4", "a7a6", "e4e5", "d7d5", "e5d6");
        Assert.True(passing.TypeAt(Sq("d5")) == 0 && passing.TypeAt(Sq("d6")) == ChessGame.Pawn, "en passant");
        var late = Chess("e2e4", "a7a6", "e4e5", "d7d5", "h2h3", "a6a5");
        Assert.True(!late.Play(M("e5", "d6")), "nur sofort");

        foreach (int piece in (int[])[ChessGame.Queen, ChessGame.Rook, ChessGame.Bishop, ChessGame.Knight])
        {
            var up = ChessGame.FromFen("7k/P7/8/8/8/8/8/K7 w - - 0 1");
            Assert.True(!up.Play(M("a7", "a8")) && !up.Play(M("a7", "a8", ChessGame.King)) && up.Play(M("a7", "a8", piece)) && up.TypeAt(Sq("a8")) == piece, "Umwandlung nach Wahl");
        }
    }

    // ---------------- Dame ----------------

    [Test]
    public static void DraughtsForcesCapturesAndChains()
    {
        var fresh = new DraughtsGame();
        Assert.True(fresh.Legal().Count == 7 && fresh.Pieces().Count() == 24, "Anfang");

        var must = DraughtsGame.Set(0, "wc3", "wa1", "bd4");
        Assert.True(must.Legal().Count == 1 && !must.Play(M("a1", "b2")) && must.Play(M("c3", "e5")), "Schlagzwang");

        var chain = DraughtsGame.Set(0, "wa1", "wh2", "bb2", "bd4", "bh8");
        Assert.True(chain.Play(M("a1", "c3")) && chain.Turn == 0 && chain.Legal().Count == 1 && !chain.Play(M("h2", "g3")) && chain.Play(M("c3", "e5")) && chain.Turn == 1, "derselbe Stein schlägt weiter");
        Assert.Equal(3, chain.Pieces().Count(p => p.Point < TableGame.Taken), "zwei geschlagen");

        var back = DraughtsGame.Set(0, "wc5", "bb4", "bh8");
        Assert.True(back.Legal().All(m => m.To / 8 == 5), "Steine schlagen nicht zurück");

        int chained = 0; // in der Zugliste steht ein weiterer Sprung als „x“ und sein Feld, hinter dem Sprung derselben Seite
        var rng = new Random(5);
        for (int n = 0; n < 20; n++)
        {
            var game = new DraughtsGame();
            while (!game.Over && game.Legal() is { Count: > 0 } moves) game.Play(moves[rng.Next(moves.Count)]);
            var notes = game.Notes("SLTDK");
            for (int i = 0; i < notes.Count; i++)
                if (notes[i].Text[0] == 'x' && ++chained > 0) Assert.True(i > 0 && notes[i - 1].Side == notes[i].Side && notes[i - 1].Text.Contains('x'), "Kette in der Zugliste");
        }
        Assert.True(chained > 0, "Ketten kamen vor");
    }

    [Test]
    public static void DraughtsQueensFlyAndGamesEnd()
    {
        var crown = DraughtsGame.Set(0, "wa7", "bh2");
        Assert.True(crown.Play(M("a7", "b8")) && crown.TypeAt(Sq("b8")) == DraughtsGame.Queen, "Dame");

        var fly = DraughtsGame.Set(0, "Wa1", "bd4", "bh2");
        Assert.True(fly.Legal().Select(m => (int)m.To).Order().SequenceEqual(new[] { "e5", "f6", "g7", "h8" }.Select(s => (int)Sq(s)).Order()), "hinter dem Stein auf jedem freien Feld");

        var last = DraughtsGame.Set(0, "wc3", "bd4");
        Assert.True(last.Play(M("c3", "e5")) && last is { Over: true, Winner: 0, Reason: EndReason.NoPieces }, "alle geschlagen");

        var stuck = DraughtsGame.Set(0, "wb2", "wa3", "wc3", "ba5", "wb4", "wc5");
        Assert.True(!stuck.Over, "läuft");
        var shut = DraughtsGame.Set(0, "wg1", "wf2", "bh2", "wb2");
        Assert.True(shut.Play(M("b2", "a3")) && !shut.Legal().Any(m => m.From == Sq("h2") && m.To != Sq("g1")) && shut is { Over: true, Winner: 0, Reason: EndReason.NoMoves }, "eingesperrt");
    }

    // ---------------- Mühle ----------------

    [Test]
    public static void MorrisPlacesSlidesFliesAndTakes()
    {
        var game = new MorrisGame();
        static GameMove Put(int p) => new(MorrisGame.FromHand, (byte)p);
        static GameMove Take(int p) => new(MorrisGame.Take, (byte)p);
        foreach (int p in (int[])[0, 8, 1, 9]) Assert.True(game.Play(Put(p)), "setzen");
        Assert.True(!game.Play(Put(0)) && !game.Play(new GameMove(0, 7)) && game.Play(Put(2)) && game.Taking && game.Turn == 0, "Mühle: besetzt geht nicht, ziehen noch nicht");
        Assert.True(!game.Play(Put(5)) && !game.Play(Take(0)) && game.Play(Take(8)) && game.Turn == 1 && game.LeftOf(1) == 8, "fremden Stein weg");

        // Schwarz hat eine Mühle (8, 9, 10) und einen losen Stein: nur der ist zu haben
        var safe = MorrisGame.Set(0, [0, 1, 3, 5], [8, 9, 10, 20]);
        Assert.True(safe.Play(new GameMove(3, 2)) && safe.Taking && safe.Legal().SequenceEqual([Take(20)]), "Mühle ist geschützt");
        var open = MorrisGame.Set(0, [0, 1, 3, 5], [8, 9, 10]);
        Assert.True(open.Play(new GameMove(3, 2)) && open.Legal().Count == 3 && open.Play(Take(9)) && open is { Over: true, Winner: 0, Reason: EndReason.NoPieces }, "es sei denn, alle stehen in Mühlen; mit zweien verloren");

        var fly = MorrisGame.Set(0, [0, 4, 20], [8, 9, 11, 13]);
        Assert.True(fly.Flies(0) && !fly.Flies(1) && fly.Legal().Count == 3 * 17, "springen mit drei Steinen");
        Assert.True(fly.Play(new GameMove(0, 23)) && !fly.Play(new GameMove(8, 23)) && !fly.Play(new GameMove(8, 20)), "Gegner springt nicht");

        var shut = MorrisGame.Set(1, [1, 7, 10, 20, 5], [0, 2, 4, 6]);
        Assert.True(!shut.Over && MorrisGame.Set(0, [2, 7, 10, 20, 5, 9], [0, 1, 8, 15]) is { Over: false }, "läuft");
    }

    [Test]
    public static void EveryMorrisPointHasItsNeighboursAndLines()
    {
        Assert.Equal(16, MorrisGame.Lines.Length, "sechzehn Linien");
        for (int p = 0; p < MorrisGame.Points; p++)
        {
            Assert.Equal(2, MorrisGame.Lines.Count(l => l.Contains(p)), "jeder Punkt liegt auf zwei Linien");
            foreach (int q in MorrisGame.Beside(p)) Assert.True(MorrisGame.Beside(q).Contains(p) && MorrisGame.Lines.Any(l => l.Contains(p) && l.Contains(q)), "Nachbarn gegenseitig");
        }
        Assert.Equal(24, Enumerable.Range(0, 24).Select(MorrisGame.Place).Distinct().Count(), "jeder Punkt hat seinen Platz");
    }

    // ---------------- Backgammon ----------------

    [Test]
    public static void BackgammonOpensRollsAndPlaysBothDice()
    {
        var game = new BackgammonGame();
        Assert.True(game.NeedsRoll && game.Opening && game.Pips(0) == 167 && game.Pips(1) == 167, "Anfang");
        Assert.True(!game.Play(new GameMove(23, 22, 1)) && !game.Throw(4, 4) && !game.Throw(0, 7) && game.Throw(3, 5) && game.Turn == 1, "der höhere Wurf beginnt");
        Assert.True(game.Left.Order().SequenceEqual([3, 5]) && !game.Play(new GameMove(0, 1, 1)), "nur die gewürfelten Augen");
        Assert.True(game.Play(new GameMove(0, 3, 3)) && game.Turn == 1 && game.Play(new GameMove(11, 16, 5)) && game.Turn == 0 && game.NeedsRoll, "zwei Züge, dann der andere");
        Assert.True(game.Throw(2, 2) && game.Left.Count == 4, "Pasch zählt vierfach");

        // Nur die 6 oder nur die 1 geht, nicht beide: die höhere ist Pflicht
        var both = BackgammonGame.Set(0, [(10, 1)], [(3, 2), (8, 2), (2, 2)]);
        Assert.True(both.Throw(6, 1) && both.Legal().Count == 1 && both.Legal()[0].Extra == 6, "die höhere Zahl");
    }

    [Test]
    public static void BackgammonHitsEntersAndBearsOff()
    {
        var hit = BackgammonGame.Set(0, [(10, 2)], [(7, 1), (20, 2)]);
        Assert.True(hit.Throw(3, 1) && hit.Play(new GameMove(10, 7, 3)) && hit.Count(1, BackgammonGame.Bar) == 1, "geschlagen");
        Assert.True(hit.Play(new GameMove(7, 6, 1)) && hit.Turn == 1 && hit.Throw(2, 2) && hit.Legal().All(m => m.From == BackgammonGame.Bar && m.To == 1), "erst von der Bar");

        var shut = BackgammonGame.Set(1, [(0, 2), (1, 2), (2, 2), (3, 2), (4, 2), (5, 2)], [(BackgammonGame.Bar, 1)]);
        Assert.True(shut.Throw(6, 3) && shut.Passed && shut.Turn == 0 && shut.NeedsRoll, "kein Einlass: der andere ist dran");

        var off = BackgammonGame.Set(0, [(4, 1), (1, 1)], [(20, 1)]);
        Assert.True(off.Throw(6, 2) && off.Play(new GameMove(4, BackgammonGame.Off, 6)) && off.Play(new GameMove(1, BackgammonGame.Off, 2)), "höhere Zahl nimmt den hintersten");
        Assert.True(off is { Over: true, Winner: 0, Reason: EndReason.BornOff, Worth: 1 }, "gewonnen");

        var early = BackgammonGame.Set(0, [(8, 1), (1, 1)], [(20, 15)]);
        Assert.True(early.Throw(2, 2) && !early.Legal().Any(m => m.To == BackgammonGame.Off), "erst alle ins Heimfeld");
        var gammon = BackgammonGame.Set(0, [(0, 1)], [(15, 15)]);
        Assert.True(gammon.Throw(1, 2) && gammon.Play(gammon.Legal()[0]) && gammon.Worth == 2, "Gammon");
        var triple = BackgammonGame.Set(0, [(0, 1)], [(15, 14), (2, 1)]);
        Assert.True(triple.Throw(1, 2) && triple.Play(triple.Legal()[0]) && triple.Worth == 3, "dreifach");
    }

    /// <summary>Viele Zufallspartien: nichts wirft, Steine gehen nicht verloren, alles endet, und der Stand lässt sich packen und nachspielen.</summary>
    [Test]
    public static void RandomGamesEndAndReplay()
    {
        var rng = new Random(45);
        foreach (var kind in Enum.GetValues<TableKind>())
            for (int n = 0; n < 12; n++)
            {
                var match = new TableMatch(kind);
                var game = match.Game;
                int men = game.Pieces().Count();
                while (!game.Over)
                {
                    if (game.NeedsRoll) { game.Throw(rng.Next(1, 7), rng.Next(1, 7)); continue; }
                    var legal = game.Legal();
                    Assert.True(legal.Count > 0 && game.Play(legal[rng.Next(legal.Count)]), $"{kind}: es gibt immer einen Zug");
                    if (kind != TableKind.Chess || game.History.Count % 20 == 0) Assert.Equal(men, game.Pieces().Count(), $"{kind}: kein Stein geht verloren");
                }
                match.Seats[0] = "Anna";
                var copy = TableMatch.Unpack(kind, match.Pack());
                Assert.True(copy.Game.History.SequenceEqual(game.History) && copy.Game.Winner == game.Winner && copy.Game.Reason == game.Reason && copy.Seats[0] == "Anna"
                    && copy.Game.Pieces().SequenceEqual(game.Pieces()), $"{kind}: nachgespielt");
                Assert.True(game.Notes("SLTDK").Count > 0 && match.Pack().Length < ushort.MaxValue, "Zugliste");
            }
        Assert.True(TableMatch.Unpack(TableKind.Chess, [9, 9, 9]).IsFresh && TableMatch.Unpack(TableKind.Chess, new byte[200]).Game.Over == false, "Unsinn gibt ein frisches Brett");
    }

    [Test]
    public static void EveryPieceStandsOnItsOwnSpotAndIsFoundThere()
    {
        foreach (var kind in Enum.GetValues<TableKind>())
        {
            var spots = TableGame.New(kind).Pieces().Select(p => (Piece: p, At: TableLayout.SpotOf(kind, p))).ToList();
            Assert.Equal(spots.Count, spots.Select(s => s.At).Distinct().Count(), $"{kind}: keine zwei auf einem Platz");
            Assert.True(spots.All(s => s.At.X is > 0 and < 16 && s.At.Z is > 0 and < 16), $"{kind}: alle auf dem Brett");
            foreach (var (piece, at) in spots)
                if (piece.Point < TableGame.Taken) Assert.Equal(piece.Point, TableLayout.PointAt(kind, 0, at.X, at.Z), $"{kind}: Blick auf den Stein trifft sein Feld");
        }
    }

    // ---------------- Kegel ----------------

    private static PinFall Rolled(double x, double sideways, double forward, double distance = 8)
    {
        var fall = new PinFall(PinFall.AllUpright());
        fall.Throw(x, distance, sideways, forward);
        fall.Finish();
        return fall;
    }

    private static int Fell(PinFall fall) => PinFall.Pins - fall.Poses().Count(PinFall.Stands);

    [Test]
    public static void PinsFallPlausibly()
    {
        int all = 0, sum = 0, throws = 0, wreaths = 0;
        double longest = 0;
        var hist = new int[10];
        for (int i = 0; i < 41; i++)
            foreach (double speed in (double[])[3.4, 5, 6.5, 8, 9.6])
            {
                var fall = Rolled((i - 20) * 0.008, 0, speed);
                int fell = Fell(fall);
                hist[fell]++;
                sum += fell;
                throws++;
                if (fell == 9) all++;
                if (fell == 8 && PinFall.Stands(fall.Pose(PinFall.King))) wreaths++;
                longest = System.Math.Max(longest, fall.Seconds);
                foreach (var p in fall.Poses())
                    Assert.True(float.IsFinite(p.X + p.Y + p.Z) && MathF.Abs(p.X) <= 0.5f && p.Y > -0.3f && p.Z < 1.5f, $"kein Kegel fliegt aus der Bahn: {i - 20}, {speed}: {p}");
            }
        Console.WriteLine($"Kegel: im Mittel {sum / (double)throws:0.0}, alle neun {all}, Kränze {wreaths}, längster {longest:0.0} s; Verteilung {string.Join(" ", hist)}");
        Assert.True(sum / (double)throws is > 4 and < 8.2 && all > 0 && all < throws / 2 && longest < 20, "gute Würfe räumen viel, nicht immer alles");
        Assert.Equal(0, Fell(Rolled(0, 1.2, 4)), "schräg in die Rinne trifft nichts");
        Assert.True(Rolled(0, 1.2, 4).InGutter && !Rolled(0, 0, 6).InGutter, "Rinne");
        // ganz rechts liegen drei Kegel im Weg der Kugel, und die treffen noch ein paar andere
        Assert.True(Fell(Rolled(0.26, 0, 6)) is >= 3 and <= 6, $"am Rand fällt nur ein Teil: {Fell(Rolled(0.26, 0, 6))}");
    }

    [Test]
    public static void TheSameThrowAlwaysFallsTheSameWay()
    {
        var once = Rolled(0.03, 0.05, 7).Poses();
        var step = new PinFall(PinFall.AllUpright());
        step.Throw(0.03, 8, 0.05, 7);
        while (!step.Done) step.Run(12); // in Häppchen wie im Takt des Servers
        Assert.True(once.SequenceEqual(step.Poses()), "gleich, ob am Stück oder im Takt gerechnet");
        var quiet = new PinFall(PinFall.AllUpright());
        quiet.Throw(0, 3, 2, 3.4);
        quiet.Finish();
        Assert.True(quiet.Poses().All(PinFall.Stands), "stehende Kegel bleiben ruhig stehen");
        // zweiter Wurf auf das, was noch steht
        var rest = Rolled(0.1, 0, 5).Poses();
        int stood = rest.Count(PinFall.Stands);
        var second = new PinFall(rest);
        second.Throw(-0.1, 8, 0, 6);
        second.Finish();
        Assert.True(second.Poses().Count(PinFall.Stands) < stood, "der zweite Wurf trifft weiter");
    }

    [Test]
    public static void ClicksOnTheBoardBecomeMoves()
    {
        static GameMove Only((int Picked, GameMove[] Moves) click) { Assert.Equal(1, click.Moves.Length, "genau ein Zug"); return click.Moves[0]; }
        var chess = TableGame.New(TableKind.Chess);
        Assert.Equal(TableHand.Nothing, TableHand.Click(chess, TableHand.Nothing, 52).Picked, "fremde Figur");
        Assert.Equal(TableHand.Nothing, TableHand.Click(chess, TableHand.Nothing, 0).Picked, "der Turm kann noch nicht ziehen");
        Assert.Equal(1, TableHand.Click(chess, TableHand.Nothing, 1).Picked, "Springer in der Hand");
        Assert.Equal(12, TableHand.Click(chess, 1, 12).Picked, "andere Figur genommen");
        Assert.Equal(TableHand.Nothing, TableHand.Click(chess, 1, 1).Picked, "wieder hingestellt");
        Assert.Equal(new GameMove(1, 18), Only(TableHand.Click(chess, 1, 18)), "Springer nach c3");
        // flach von vorn über den König auf seinen Bauern: Der König kann noch nicht ziehen, also ist der Bauer gemeint
        var (px, py, pz) = TableLayout.SpotOf(TableKind.Chess, new GamePiece(12, 0, 0, 0));
        (double, double, double) eye = (px, py + 9, pz + 16), way = (0, -8.4, -16);
        Assert.Equal(12, TableLayout.Aim(chess, TableHand.Nothing, eye, way), "durch den König hindurch");
        Assert.Equal(4, TableLayout.Aim(ChessGame.FromFen("4k3/8/8/8/8/8/4P3/4K3 w - - 0 1"), TableHand.Nothing, eye, way), "hier kann der König ziehen");
        var pawn = ChessGame.FromFen("8/P6k/8/8/8/8/8/K7 w - - 0 1");
        Assert.Equal(4, TableHand.Click(pawn, 48, 56).Moves.Length, "vier Figuren zur Wahl");

        var morris = TableGame.New(TableKind.Morris);
        Assert.Equal((int)MorrisGame.FromHand, TableHand.Forced(morris), "der Stein kommt aus der Hand");
        foreach (int p in (int[])[0, 3, 1, 4]) Assert.True(morris.Play(Only(TableHand.Click(morris, TableHand.Nothing, p))), "setzen");
        Assert.True(morris.Play(Only(TableHand.Click(morris, TableHand.Nothing, 2))), "Mühle");
        Assert.Equal((int)MorrisGame.Take, TableHand.Forced(morris), "jetzt wird genommen");
        Assert.Equal(0, TableHand.Click(morris, TableHand.Nothing, 0).Moves.Length, "nicht der eigene");
        Assert.True(morris.Play(Only(TableHand.Click(morris, TableHand.Nothing, 3))), "genommen");

        var dice = new BackgammonGame();
        Assert.Equal(0, TableHand.Click(dice, TableHand.Nothing, 23).Moves.Length, "erst würfeln");
        Assert.True(dice.Throw(6, 5), "Wurf");
        int from = dice.Legal()[0].From, to = dice.Legal()[0].To;
        Assert.Equal(from, TableHand.Click(dice, TableHand.Nothing, from).Picked, "Stein angehoben");
        Assert.True(TableHand.Targets(dice, from).Contains(to) && dice.Play(Only(TableHand.Click(dice, from, to))), "gezogen");
    }

    [Test]
    public static void TheTargetCountsRingsFromEveryDirection()
    {
        var at = new Core.Math.BlockPos(10, 5, 10);
        foreach (int f in Enumerable.Range(0, 4))
        {
            var (sx, sz) = GameIds.Step(f);
            var from = at.Center + new Core.Math.Vec3d(-sx * 4, TargetState.Middle / 16 - 0.5, -sz * 4);
            var hit = TargetState.Hit(at, f, from, new Core.Math.Vec3d(sx, 0, sz), 10);
            Assert.True(hit is { Front: true } h && TargetState.Ring(h.X, h.Y) == 10 && h.Far is > 3.4 and < 4.6, "Mitte");
            var right = TargetState.Hit(at, f, from + new Core.Math.Vec3d(-sz * 0.2, 0, sx * 0.2), new Core.Math.Vec3d(sx, 0, sz), 10);
            Assert.True(right is { X: > 3.1 and < 3.3 } r && TargetState.Ring(r.X, r.Y) == 6, "rechts daneben");
            Assert.True(TargetState.Hit(at, f, at.Center + new Core.Math.Vec3d(sx * 4, 0, sz * 4), new Core.Math.Vec3d(-sx, 0, -sz), 10) is { Front: false }, "von hinten");
            Assert.True(TargetState.Hit(at, f, from + new Core.Math.Vec3d(0, 0.48, 0), new Core.Math.Vec3d(sx, 0, sz), 10) is null, "vorbei");
        }
    }
}
