using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Info-Tafel: ein schmales Brett mit kurzen Zeilen, vor jedem Eintrag ein kleines gemaltes Zeichen. Was darauf steht, sagt <see cref="InfoBoard"/>;
/// wo sie hängt, bestimmt die Anzeige (Hud.Board.cs).
/// </summary>
public partial class InfoPanel : PanelContainer
{
    private const int Rows = 9, PerRow = 2;

    /// <summary>So breit ist das Brett mindestens: Laufende Zahlen lassen den Rand dann in Ruhe.</summary>
    private const float Least = 216;

    private static readonly Dictionary<BoardSign, ImageTexture> Signs = new();

    private readonly (HBoxContainer Row, (HBoxContainer Box, TextureRect Sign, Label Text)[] Cells)[] _rows;

    /// <summary>Für den Probelauf: die Zeilen, wie sie dastehen (deutsch, so wie sie gesetzt wurden).</summary>
    public string Shown { get; private set; } = "";

    public InfoPanel()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Theme = UiTheme.OverWorld;
        Visible = false;
        CustomMinimumSize = new Vector2(Least, 0);
        AddThemeStyleboxOverride("panel", UiTheme.Shelf(8));
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 2);
        AddChild(column);
        _rows = new (HBoxContainer, (HBoxContainer, TextureRect, Label)[])[Rows];
        for (int i = 0; i < Rows; i++)
        {
            var row = new HBoxContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 12);
            column.AddChild(row);
            var cells = new (HBoxContainer, TextureRect, Label)[PerRow];
            for (int k = 0; k < PerRow; k++)
            {
                var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                box.AddThemeConstantOverride("separation", 5);
                row.AddChild(box);
                var sign = new TextureRect
                {
                    CustomMinimumSize = new Vector2(BoardSigns.Size, BoardSigns.Size) * PaintedBox.Pixel, StretchMode = TextureRect.StretchModeEnum.KeepCentered,
                    TextureFilter = TextureFilterEnum.Nearest, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore,
                };
                box.AddChild(sign);
                var text = new Label { MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
                text.AddThemeFontSizeOverride("font_size", 14);
                box.AddChild(text);
                cells[k] = (box, sign, text);
            }
            _rows[i] = (row, cells);
        }
    }

    private static ImageTexture Picture(BoardSign sign) =>
        Signs.TryGetValue(sign, out var known) ? known : Signs[sign] = PaintedBox.Texture(BoardSigns.Paint(sign));

    public void Fill(IReadOnlyList<BoardItem[]> rows)
    {
        string now = string.Join("\n", rows.Select(r => string.Join(" | ", r.Select(i => $"{i.Sign}:{i.Text}"))));
        if (now == Shown) return;
        Shown = now;
        for (int i = 0; i < Rows; i++)
        {
            var (row, cells) = _rows[i];
            var items = i < rows.Count ? rows[i] : [];
            row.Visible = items.Length > 0;
            for (int k = 0; k < PerRow; k++)
            {
                var (box, sign, text) = cells[k];
                box.Visible = k < items.Length;
                if (!box.Visible) continue;
                sign.Visible = items[k].Sign != BoardSign.None;
                if (sign.Visible) sign.Texture = Picture(items[k].Sign);
                text.Text = items[k].Text;
            }
        }
        ResetSize();
    }
}
