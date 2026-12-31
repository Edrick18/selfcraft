using System;
using Godot;
using Selfcraft.Core.Players;
using Selfcraft.Core.Time;

namespace Selfcraft.Game.Ui;

/// <summary>Pausenmenü, Seite „Statistik“: was der Spieler in dieser Welt getan hat, wie der Server es zählt. Dazu der Knopf zum Fotomodus.</summary>
public partial class PauseMenu
{
    private const int RecordWidth = 900, RecordHeight = 620, RecordColumn = 392;
    private const double RecordEvery = 2; // Sekunden: so oft wird neu gefragt, solange die Seite offen ist

    private Control _recordPage = null!;
    private Control _recordFrame = null!;
    private HBoxContainer _recordColumns = null!;
    private Label _recordSince = null!;
    private int _recordShown = -1;
    private double _recordWait;

    /// <summary>Den Server nach der Statistik fragen; die Antwort steht in <see cref="RecordNow"/>, mit einer Nummer, die mit jeder steigt.</summary>
    public Action? AskRecord { get; set; }
    public Func<(PlayerRecord? Record, int Version, GameCalendar Calendar)>? RecordNow { get; set; }

    /// <summary>Für den Probelauf: der Rahmen der Seite und ihre Spalten.</summary>
    public Control RecordFrame => _recordFrame;
    public Control RecordColumns => _recordColumns;

    private void AddRecordButtons(VBoxContainer column)
    {
        // zwei in einer Reihe, sonst wird das Menü im kleinen Fenster zu hoch
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        column.AddChild(row);
        foreach (var button in new[] { MakeButton("Statistik", ShowRecordPage), MakeButton("Fotomodus", () => PhotoRequested?.Invoke()) })
        {
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(button);
        }
    }

    private void BuildRecordPage(Control parent)
    {
        var frame = new PanelContainer { Visible = false };
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        parent.AddChild(_recordPage = _recordFrame = frame);
        var window = new VBoxContainer();
        window.AddThemeConstantOverride("separation", 10);
        frame.AddChild(window);
        window.AddChild(UiTheme.TitlePlate("Statistik"));

        var sheet = new PanelContainer { Theme = UiTheme.Paper, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(18));
        window.AddChild(sheet);
        // Pfeiltasten blättern, wenn die Seite länger ist als das Fenster
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FocusMode = Control.FocusModeEnum.None };
        sheet.AddChild(scroll);
        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(column);
        _recordColumns = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _recordColumns.AddThemeConstantOverride("separation", 36);
        column.AddChild(_recordColumns);
        _recordSince = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _recordSince.AddThemeFontSizeOverride("font_size", 14);
        _recordSince.AddThemeColorOverride("font_color", UiTheme.InkSoft);
        column.AddChild(_recordSince);

        var back = MakeButton("Zurück", () => Back());
        back.CustomMinimumSize = new Vector2(210, 44);
        back.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        window.AddChild(back);
        back.GuiInput += e =>
        {
            int by = e.IsActionPressed("ui_down", true) ? 60 : e.IsActionPressed("ui_up", true) ? -60 : 0;
            if (by == 0) return;
            scroll.ScrollVertical += by;
            back.AcceptEvent();
        };
        frame.VisibilityChanged += () =>
        {
            if (frame.Visible) back.GrabFocus(true);
        };

        void Fit() => frame.CustomMinimumSize = new Vector2(Mathf.Min(RecordWidth, parent.Size.X - 2 * RulesEdge), Mathf.Min(RecordHeight, parent.Size.Y - 2 * RulesEdge));
        parent.Resized += Fit;
        Fit();
    }

    public void ShowRecordPage()
    {
        (_recordShown, _recordWait) = (-1, 0);
        _mainPage.Visible = false;
        _recordPage.Visible = true;
        RefreshRecord(0);
    }

    private bool CloseRecordPage()
    {
        if (!_recordPage.Visible) return false;
        _recordPage.Visible = false;
        _mainPage.Visible = true;
        return true;
    }

    private RealDelta _recordClock;

    private void RefreshRecord(double delta)
    {
        delta = _recordClock.Of(delta); // im Pausenmenü steht die Zeit des Spiels
        if (!_recordPage.Visible) return;
        if ((_recordWait -= delta) <= 0)
        {
            _recordWait = RecordEvery;
            AskRecord?.Invoke();
        }
        if (RecordNow?.Invoke() is not { Record: { } record } now || now.Version == _recordShown) return;
        _recordShown = now.Version;
        foreach (var old in _recordColumns.GetChildren()) { _recordColumns.RemoveChild(old); old.QueueFree(); }
        var parts = RecordPage.Of(record, now.Calendar);
        var columns = new VBoxContainer[2];
        var filled = new int[2];
        for (int i = 0; i < 2; i++)
        {
            _recordColumns.AddChild(columns[i] = new VBoxContainer { CustomMinimumSize = new Vector2(RecordColumn, 0) });
            columns[i].AddThemeConstantOverride("separation", 2);
        }
        foreach (var part in parts)
        {
            int into = filled[1] < filled[0] ? 1 : 0; // die kürzere Spalte
            if (filled[into] > 0) columns[into].AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
            filled[into] += part.Rows.Count + 2;
            var title = new Label { Text = part.Title };
            title.AddThemeFontOverride("font", UiFont.Heading);
            title.AddThemeFontSizeOverride("font_size", 18);
            columns[into].AddChild(title);
            foreach (var (name, value) in part.Rows)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 10);
                row.AddChild(new Label { Text = name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin });
                row.AddChild(new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Right });
                columns[into].AddChild(row);
            }
        }
        _recordSince.Text = $"Gezählt wird seit dem {RecordPage.DayText(record.Since, now.Calendar)}.";
    }
}
