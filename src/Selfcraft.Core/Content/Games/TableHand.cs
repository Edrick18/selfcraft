namespace Selfcraft.Core.Content;

/// <summary>Die Hand am Brett: Aus Klicks auf Felder werden Züge. Das Spiel fragt hier, was leuchtet und was ein Klick tut; ob der Zug gilt, prüft der Server.</summary>
public static class TableHand
{
    public const int Nothing = -1;

    /// <summary>Wovon der nächste Zug ausgehen muss, ohne dass man es anklickt: ein Stein aus der Hand, ein Stein zum Wegnehmen, die Bar, ein Stein mitten im Schlagen.</summary>
    public static int Forced(TableGame game)
    {
        var legal = game.Legal();
        if (legal.Count == 0) return Nothing;
        int from = legal[0].From;
        bool given = game switch { MorrisGame => from >= MorrisGame.FromHand, BackgammonGame => from == BackgammonGame.Bar, DraughtsGame d => d.Chain >= 0, _ => false };
        return given && legal.All(m => m.From == from) ? from : Nothing;
    }

    /// <summary>Was wirklich in der Hand ist, wenn zuletzt <paramref name="picked"/> gewählt war.</summary>
    public static int Held(TableGame game, int picked) => Forced(game) is >= 0 and var forced ? forced : picked >= 0 && game.Legal().Any(m => m.From == picked) ? picked : Nothing;

    /// <summary>Wohin es von dort gehen darf.</summary>
    public static IEnumerable<int> Targets(TableGame game, int picked) => game.Legal().Where(m => m.From == picked).Select(m => (int)m.To).Distinct();

    /// <summary>Ein Klick auf ein Feld: was danach in der Hand ist, und welche Züge er meint. Mehr als einer heißt: Der Spieler wählt, in was sich sein Bauer verwandelt.</summary>
    public static (int Picked, GameMove[] Moves) Click(TableGame game, int picked, int point)
    {
        int held = Held(game, picked);
        if (point < 0) return (Forced(game), []);
        var meant = game.Legal().Where(m => m.From == held && m.To == point).ToArray();
        if (meant.Length > 0) return (Nothing, game.Kind == TableKind.Chess ? meant : [meant.MinBy(m => m.Extra)]); // beim Auswürfeln reicht der kleinere Würfel
        if (Forced(game) >= 0) return (held, []);
        return (point != held && game.Legal().Any(m => m.From == point) ? point : Nothing, []);
    }

    /// <summary>Ein Platz auf diesem Feld für das Zeichen, das es anzeigt: obenauf, wo der Stein hinkäme.</summary>
    public static GamePiece Spot(TableGame game, int point, int side)
    {
        int index = game.Kind != TableKind.Backgammon ? 0 : point == BackgammonGame.Off ? game.Pieces().Count(p => p.Point == point && p.Side == side)
            : game.Pieces().Where(p => p.Point == point).ToList() is var there && there.Count > 0 && there[0].Side == side ? there.Count : 0;
        return new GamePiece(point, index, 0, side);
    }
}
