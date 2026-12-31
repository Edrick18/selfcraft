using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>Die Marker neben der großen Karte: der nächste oben, mit Zeichen, Name und Entfernung in Blöcken. Zeichnet nur, was gerade zu sehen ist.</summary>
public partial class MarkList : Control
{
    private const int RowHeight = 30, IconPx = 24, TextPx = 15;

    private List<(MapMark Mark, double Distance)> _rows = [];
    private int _under = -1;
    private Dictionary<int, string> _groups = new(); // Marker einer Gruppe: wie sie heißt

    /// <summary>Links- und Rechtsklick auf eine Zeile.</summary>
    public event Action<MapMark>? Chosen, EditRequested;

    /// <summary>Die Zeile unter der Maus, 0: keine.</summary>
    public int Hover => _under >= 0 && _under < _rows.Count ? _rows[_under].Mark.Id : 0;

    /// <summary>Was gerade in der Liste steht, von oben nach unten.</summary>
    public IReadOnlyList<(MapMark Mark, double Distance)> Rows => _rows;

    public void Fill(GameClient client, double x, double z, string search)
    {
        string wanted = search.Trim();
        _rows = [.. SharedMarks.All(client).Where(m => SharedMarks.Find(client, m.Id)?.Offer is null).Where(m => wanted.Length == 0 || m.Shown.Contains(wanted, StringComparison.CurrentCultureIgnoreCase))
            .Select(m => (m, Math.Sqrt((m.X + 0.5 - x) * (m.X + 0.5 - x) + (m.Z + 0.5 - z) * (m.Z + 0.5 - z)))).OrderBy(r => r.Item2)];
        _groups = SharedMarks.Of(client).Where(s => s.Group is not null).ToDictionary(s => s.Mark.Id, s => s.Group!.Group);
        CustomMinimumSize = new Vector2(0, _rows.Count * RowHeight);
        QueueRedraw();
    }

    public override void _Ready()
    {
        MouseExited += () => { _under = -1; QueueRedraw(); };
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouse mouse) return;
        int row = (int)(mouse.Position.Y / RowHeight);
        if (row != _under) { _under = row; QueueRedraw(); }
        if (e is not InputEventMouseButton { Pressed: true } b || row < 0 || row >= _rows.Count) return;
        if (b.ButtonIndex == MouseButton.Left) Chosen?.Invoke(_rows[row].Mark);
        else if (b.ButtonIndex == MouseButton.Right) EditRequested?.Invoke(_rows[row].Mark);
        else return;
        AcceptEvent();
    }

    public override void _Draw()
    {
        var font = UiFont.Text;
        // nur die Zeilen im Ausschnitt des Rollfelds
        var seen = GetParent() is ScrollContainer scroll ? (Top: scroll.ScrollVertical, scroll.Size.Y) : (Top: 0, Size.Y);
        int first = Math.Max(0, seen.Top / RowHeight), last = Math.Min(_rows.Count - 1, (int)((seen.Top + seen.Y) / RowHeight));
        for (int i = first; i <= last; i++)
        {
            var (m, distance) = _rows[i];
            float y = i * RowHeight;
            if (i == _under || i % 2 == 1) DrawStyleBox((i == _under ? UiTheme.ListHover : UiTheme.ListDark)[i % UiTheme.Strokes], new Rect2(0, y, Size.X, RowHeight));
            DrawTexture(MapMarkPainter.Icon(m.Icon, m.Rgb, IconPx, m.Pinned), new Vector2(4, y + (RowHeight - IconPx) / 2));
            string far = $"{distance:0}";
            float width = font.GetStringSize(far, HorizontalAlignment.Left, -1, TextPx).X;
            DrawString(font, new Vector2(Size.X - width - 6, y + 20), far, HorizontalAlignment.Left, -1, TextPx, UiTheme.InkSoft);
            string name = Fit(font, m.Shown, Size.X - width - 50, TextPx);
            DrawString(font, new Vector2(34, y + 20), name, HorizontalAlignment.Left, -1, TextPx, UiTheme.Ink);
            if (m.Id >= 0 || !_groups.TryGetValue(m.Id, out string? group)) continue;
            float after = 34 + font.GetStringSize(name, HorizontalAlignment.Left, -1, TextPx).X + 7; // die Gruppe, wenn dafür Platz ist
            if (Size.X - width - 14 - after > 24) DrawString(font, new Vector2(after, y + 20), Fit(font, group, Size.X - width - 14 - after, TextPx - 2), HorizontalAlignment.Left, -1, TextPx - 2, UiTheme.InkSoft);
        }
    }

    /// <summary>Kürzt einen Text mit „…“, wenn er breiter ist als <paramref name="room"/>.</summary>
    public static string Fit(Font font, string text, float room, int size)
    {
        if (font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X <= room) return text;
        while (text.Length > 1 && font.GetStringSize(text + "…", HorizontalAlignment.Left, -1, size).X > room) text = text[..^1].TrimEnd();
        return text + "…";
    }
}
