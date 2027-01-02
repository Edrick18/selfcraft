using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was die Zeile unter dem Fadenkreuz und die Fenster über Bretter, Bahn, Tafel und Scheibe sagen.</summary>
public static class GameLines
{
    public static string SideName(TableKind kind, int side) => kind switch
    {
        TableKind.Chess => side == 0 ? "Weiß" : "Schwarz", TableKind.Backgammon => side == 0 ? "Hell" : "Rot", _ => side == 0 ? "Hell" : "Dunkel",
    };

    /// <summary>Wer dran ist oder wie es ausging.</summary>
    public static string Status(TableGame game)
    {
        string turn = SideName(game.Kind, game.Turn);
        if (game.Over)
        {
            if (game.Winner < 0)
                return game.Reason switch
                {
                    EndReason.Stalemate => "Patt, unentschieden", EndReason.Threefold => "Dreimal dasselbe Bild, unentschieden", EndReason.Agreed => "Unentschieden vereinbart",
                    EndReason.TooFewPieces => "Keiner kann mehr matt setzen, unentschieden", _ => "Unentschieden",
                };
            string won = SideName(game.Kind, game.Winner);
            return game.Reason switch
            {
                EndReason.Checkmate => $"Matt, {won} gewinnt", EndReason.Resigned => $"Aufgegeben, {won} gewinnt",
                EndReason.BornOff when game.Worth > 1 => $"{won} gewinnt {(game.Worth == 2 ? "doppelt" : "dreifach")}", _ => $"{won} gewinnt",
            };
        }
        return game switch
        {
            BackgammonGame { Opening: true } => "Auswürfeln, wer beginnt",
            BackgammonGame { NeedsRoll: true, Passed: true } b => $"{SideName(game.Kind, 1 - b.Turn)} konnte nicht ziehen, {turn} würfelt",
            BackgammonGame { NeedsRoll: true } => $"{turn} würfelt",
            MorrisGame { Taking: true } => $"{turn} nimmt einen Stein weg",
            MorrisGame m when m.InHand(m.Turn) > 0 => $"{turn} setzt, noch {m.InHand(m.Turn)}",
            MorrisGame m when m.Flies(m.Turn) => $"{turn} darf springen",
            _ when game.InCheck => $"{turn} steht im Schach",
            _ => $"{turn} ist am Zug",
        };
    }

    /// <summary>Wer auf welcher Seite spielt; leer, solange niemand sitzt.</summary>
    public static string Seats(TableMatch match) => string.Join("\n", Enumerable.Range(0, 2).Where(i => match.Seats[i].Length > 0).Select(i => SideName(match.Game.Kind, i) + ": " + match.Seats[i]));

    /// <summary>Was ein Rechtsklick auf ein Gerät tut; null: nichts davon.</summary>
    public static string? Job(ushort block, ushort held, byte[]? data, bool sneak)
    {
        if (!GameIds.Is(block) || sneak && held != 0) return null;
        if (GameIds.IsScore(block)) return "ansehen";
        if (GameIds.IsDeck(block)) return !sneak && PinDeckState.Unpack(data) is { Lying: > 0, Standing: > 0 } ? "Gefallene wegräumen, mit Umschalt alle aufstellen" : "Kegel aufstellen";
        if (GameIds.IsCatcher(block)) return "Kugel nehmen";
        if (GameIds.IsRack(block)) return held == GameIds.Ball ? "Kugel ablegen" : "Kugel nehmen";
        if (GameIds.IsTarget(block)) return TargetState.Unpack(data) is var t && t.Stuck.Count > 0 ? "herausziehen, mit Umschalt alle" : t.Holes.Count > 0 ? "Löcher zumachen" : "";
        return null;
    }

    /// <summary>Die Zeile unter dem Namen, außer am Brett.</summary>
    public static string Line(ushort block, byte[]? data)
    {
        if (GameIds.IsDeck(block)) return PinDeckState.Unpack(data).Standing is var n && n == 1 ? "1 Kegel steht" : $"{n} Kegel stehen";
        if (GameIds.IsCatcher(block)) return PinDeckState.Unpack(data).Balls is var b && b == 0 ? "Keine Kugel darin" : b == 1 ? "1 Kugel darin" : $"{b} Kugeln darin";
        if (GameIds.IsRack(block)) return data is { Length: > 0 } && data[0] is var r && r > 0 ? r == 1 ? "1 Kugel darin" : $"{r} Kugeln darin" : "Keine Kugel darin";
        if (GameIds.IsTarget(block)) return TargetState.Unpack(data).Stuck.Count is var s && s == 0 ? "" : s == 1 ? "1 Geschoss steckt darin" : $"{s} Geschosse stecken darin";
        return "";
    }
}
