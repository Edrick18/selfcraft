using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Titel links im Lexikon: Kategorien zum Auf- und Zuklappen, darunter ihre Seiten. Sie zeichnet nur, was gerade zu sehen ist, darum kosten auch über tausend
/// Gegenstände oder Suchtreffer keine Zeit.
/// </summary>
public partial class LexiconList : Control
{
    /// <param name="Page">Kennung der Seite; null: eine Kategorie.</param>
    public readonly record struct Row(string Text, string? Page, bool Open);

    private const int RowHeight = 32, TextPx = 15, Side = 10;

    private static readonly Color Head = new("ddba7b"), Entry = new("f5e9ca"), Shade = new("0d0703", 0.85f);
    private static readonly StyleBox Chosen = new PaintedBox(Inks.Row);
    private static readonly ImageTexture Open = PaintedBox.Texture(Inks.Wedge(0, Stuff.Ochre, 10)), Folded = PaintedBox.Texture(Inks.Wedge(1, Stuff.Ochre, 10));

    private List<Row> _rows = [];
    private int _under = -1, _down = -1;
    private string? _current;

    /// <summary>Klick auf eine Seite und auf eine Kategorie.</summary>
    public event Action<string>? PageChosen, CategoryChosen;

    /// <summary>Was in der Liste steht, von oben nach unten.</summary>
    public IReadOnlyList<Row> Rows => _rows;

    /// <summary>Die gelesene Seite; ihre Zeile ist hervorgehoben.</summary>
    public string? Current
    {
        get => _current;
        set
        {
            _current = value;
            QueueRedraw();
        }
    }

    public void Fill(List<Row> rows)
    {
        _rows = rows;
        CustomMinimumSize = new Vector2(0, Math.Max(1, _rows.Count) * RowHeight);
        QueueRedraw();
    }

    public override void _Ready()
    {
        MouseExited += () => Under(-1);
        if (GetParent() is not ScrollContainer scroll) return;
        scroll.Resized += QueueRedraw;
        scroll.GetVScrollBar().ValueChanged += _ =>
        {
            if (_under >= 0) Under((int)((Pad.PadDriver.PointerIn(this) ?? GetLocalMousePosition()).Y / RowHeight)); // unter der Maus liegt jetzt eine andere Zeile
            QueueRedraw();
        };
    }

    /// <summary>Lage der Zeile dieser Seite, falls sie in der Liste steht.</summary>
    public Rect2? RectOf(string page) => _rows.FindIndex(r => r.Page == page) is var i and >= 0 ? new Rect2(0, i * RowHeight, Size.X, RowHeight) : null;

    private void Under(int row)
    {
        if (row >= _rows.Count) row = -1;
        if (row == _under) return;
        _under = row;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouse mouse) return;
        Under(mouse.Position.Y < 0 || !new Rect2(Vector2.Zero, Size).HasPoint(mouse.Position) ? -1 : (int)(mouse.Position.Y / RowHeight));
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } b) return;
        AcceptEvent();
        if (b.Pressed) _down = _under;
        else if (_under >= 0 && _under == _down)
        {
            var row = _rows[_under];
            if (row.Page is { } page) PageChosen?.Invoke(page);
            else CategoryChosen?.Invoke(row.Text);
        }
    }

    public override void _Draw()
    {
        var seen = GetParent() is ScrollContainer scroll ? (Top: scroll.ScrollVertical, scroll.Size.Y) : (Top: 0, Size.Y);
        if (_rows.Count == 0) Write(UiFont.Text, new Vector2(Side, 21), Lang.Say("Nichts gefunden"), UiTheme.LightSoft);
        for (int i = Math.Max(0, seen.Top / RowHeight), last = Math.Min(_rows.Count - 1, (int)((seen.Top + seen.Y) / RowHeight)); i <= last; i++)
        {
            var row = _rows[i];
            var rect = new Rect2(0, i * RowHeight + 1, Size.X, RowHeight - 2);
            var at = rect.Position + new Vector2(Side, 20);
            bool chosen = row.Page is not null && row.Page == _current;
            if (chosen) DrawStyleBox(Chosen, rect);
            else if (i == _under) DrawStyleBox(UiTheme.WallHover[i % UiTheme.Strokes], rect);
            if (row.Page is null)
            {
                var mark = row.Open ? Open : Folded;
                DrawTexture(mark, new Vector2(Side, rect.Position.Y + (rect.Size.Y - mark.GetHeight()) / 2 + 1).Round());
                Write(UiFont.Heading, at + new Vector2(22, 0), Lang.Say(row.Text), Head);
            }
            else if (chosen) DrawString(UiFont.Text, at + new Vector2(0, 1), MarkList.Fit(UiFont.Text, Lang.Say(row.Text), Size.X - 2 * Side, TextPx), HorizontalAlignment.Left, -1, TextPx, UiTheme.Burnt);
            else Write(UiFont.Text, at, Lang.Say(row.Text), Entry);
        }
    }

    /// <summary>Helle Schrift mit Schatten, wie sie überall auf dunklem Holz steht.</summary>
    private void Write(Font font, Vector2 at, string text, Color color)
    {
        text = MarkList.Fit(font, text, Size.X - at.X - Side, TextPx);
        DrawString(font, at + new Vector2(1, 2), text, HorizontalAlignment.Left, -1, TextPx, Shade);
        DrawString(font, at, text, HorizontalAlignment.Left, -1, TextPx, color);
    }
}
