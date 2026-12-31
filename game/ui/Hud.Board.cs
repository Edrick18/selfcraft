using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.Ui;

/// <summary>Wo die Info-Tafel hängt, und wer ihr dafür Platz macht: das Angeschaute, der Chat, der Zettel zum Geologenhammer.</summary>
public partial class Hud
{
    private const float BoardEdge = 10;

    private InfoPanel _board = null!;
    private int _boardCorner;
    private Rect2 _boardPlace; // leer: keine Tafel
    private float _noteTop; // wo der Zettel ohne Tafel hängt

    /// <summary>Die Zeilen der Info-Tafel und ihre Ecke (<see cref="GameOptions.TopRight"/> und die anderen); ohne Zeilen ist sie weg.</summary>
    public void SetBoard(IReadOnlyList<BoardItem[]> rows, int corner)
    {
        _boardCorner = corner;
        if (rows.Count > 0) _board.Fill(rows);
        _board.Visible = rows.Count > 0;
        PlaceBoard();
    }

    /// <summary>Für den Probelauf: die Zeilen der Tafel (deutsch), leer, wenn sie weg ist.</summary>
    public string BoardText => _board.Visible ? _board.Shown : "";

    /// <summary>
    /// Für den Probelauf: was gerade zu sehen ist und von der Tafel nicht verdeckt werden darf. Die Namen sind die der Felder, damit sie nicht als
    /// Spieltexte gelten; eine Chatzeile heißt wie ihr Inhalt.
    /// </summary>
    public IEnumerable<(string What, Rect2 Place)> CrowdForTest()
    {
        yield return (nameof(_barColumn), _barColumn.GetGlobalRect());
        if (_chatInput.Visible) yield return (nameof(_chatInput), _chatInput.GetGlobalRect());
        foreach (var (line, _) in _chatLines)
            if (line.Visible && line.Modulate.A > 0) yield return (line.Text, line.GetGlobalRect());
        if (_lookAt.Visible) yield return (nameof(_lookAt), _lookAt.GetGlobalRect());
        if (_note is { Visible: true }) yield return (nameof(_note), _note.GetGlobalRect());
    }

    private bool BoardAt(int corner) => _boardPlace.HasArea() && _boardCorner == corner;

    /// <summary>Oben rechts unter der kleinen Karte, oben links unter den Anzeigedaten (Strg+F3), unten neben der Schnellleiste oder, wenn es da eng ist, über ihr.</summary>
    private Rect2 BoardRect()
    {
        if (!_board.Visible) return default;
        var size = _board.GetCombinedMinimumSize();
        var screen = _root.Size;
        bool right = _boardCorner is GameOptions.TopRight or GameOptions.BottomRight;
        bool bottom = _boardCorner is GameOptions.BottomRight or GameOptions.BottomLeft;
        var at = new Vector2(right ? screen.X - BoardEdge - size.X : BoardEdge, BoardEdge);
        if (bottom)
        {
            at.Y = screen.Y - BoardEdge - size.Y;
            var bars = _barColumn.GetGlobalRect();
            if (at.X < bars.End.X + 8 && at.X + size.X + 8 > bars.Position.X) at.Y = bars.Position.Y - 6 - size.Y;
        }
        else if (right && _corner.HasArea())
        {
            at.Y = _corner.End.Y + 6;
            // Große Karte im kleinen Fenster: Reicht die Tafel darunter bis in die Leisten, hängt sie links neben der Karte
            var bars = _barColumn.GetGlobalRect();
            if (at.Y + size.Y + 6 > bars.Position.Y && at.X < bars.End.X + 8) at = new Vector2(_corner.Position.X - 8 - size.X, BoardEdge);
        }
        else if (!right && _debug.Visible) at.Y = _debug.Position.Y + _debug.GetCombinedMinimumSize().Y + 6;
        return new Rect2(at.Floor(), size);
    }

    private void PlaceBoard()
    {
        var place = BoardRect();
        if (place == _boardPlace) return;
        _boardPlace = place;
        if (place.HasArea()) (_board.Position, _board.Size) = (place.Position, place.Size);
        if (_note is not null)
            _note.Position = new Vector2(_note.Position.X, BoardAt(GameOptions.TopLeft) ? Math.Max(_noteTop, place.End.Y + 8) : _noteTop);
        CenterLookAt();
        PlaceChat();
    }
}
