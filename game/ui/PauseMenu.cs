using System;
using System.Linq;
using Godot;

namespace Selfcraft.Game.Ui;

/// <summary>Menü mit Esc: weiterspielen, Welt für andere öffnen, speichern und verlassen.</summary>
public partial class PauseMenu : CanvasLayer
{
    private readonly bool _canOpen;
    private Control _veil = null!;
    private Label _info = null!;
    private Button? _openButton;

    public PauseMenu(bool canOpenToOthers)
    {
        _canOpen = canOpenToOthers;
        Layer = 10;
    }

    public event Action? Resume;
    public event Action? Quit;
    public event Action? LexiconRequested;
    public event Func<int>? OpenToOthers;

    public override void _Ready()
    {
        AddChild(_veil = UiTheme.Veil(new Color(0.03f, 0.02f, 0.01f, 0.4f), 1, 1.8f));

        var center = new CenterContainer { Theme = UiTheme.Window };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(center);

        var (page, col) = MakePage(center, "Pause", PageWidth);
        BuildMapPage(center, page); // PauseMenu.Map.cs
        BuildWorldPage(center); // PauseMenu.World.cs

        col.AddChild(MakeButton("Weiterspielen", () => Resume?.Invoke()));
        col.AddChild(MakeButton("Lexikon", () => LexiconRequested?.Invoke()));
        col.AddChild(MakeButton("Karte", ShowMapPage));
        col.AddChild(MakeButton("Welt", ShowWorldPage));
        if (_canOpen)
        {
            _openButton = MakeButton("Für andere öffnen", () =>
            {
                try
                {
                    int port = OpenToOthers?.Invoke() ?? 0;
                    var addresses = IP.GetLocalAddresses()
                        .Where(a => a.Contains('.') && !a.StartsWith("127.") && !a.StartsWith("169.254."))
                        .ToArray();
                    ShowInfo(addresses.Length == 0 ? $"Offen auf Anschluss {port}." : $"Offen: {string.Join(" oder ", addresses.Select(a => $"{a}:{port}"))}");
                    if (_openButton is not null) _openButton.Disabled = true;
                }
                catch (Exception e)
                {
                    ShowInfo("Öffnen fehlgeschlagen: " + e.Message);
                }
            });
            col.AddChild(_openButton);
        }
        col.AddChild(MakeButton("Einstellungen", () => OpenSettings()));
        col.AddChild(MakeButton("Speichern und zum Hauptmenü", () => Quit?.Invoke()));

        _info = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(PageWidth, 0), Visible = false };
        col.AddChild(_info);
    }

    /// <summary>Der Knopf gibt sich nach dem Öffnen nicht wieder frei; beim nächsten Öffnen des Menüs bleibt die Adresse stehen.</summary>
    public void MarkAlreadyOpen(string text)
    {
        if (_openButton is not null) _openButton.Disabled = true;
        ShowInfo(text);
    }

    private void ShowInfo(string text)
    {
        _info.Text = text;
        _info.Visible = text.Length > 0;
    }

    private const int PageWidth = 420;

    /// <summary>Eine Seite des Menüs: Hülle, Überschrift und darunter eine Spalte.</summary>
    private static (PanelContainer Page, VBoxContainer Column) MakePage(Control parent, string title, int width)
    {
        var page = new PanelContainer();
        page.AddThemeStyleboxOverride("panel", UiTheme.Frame(22));
        parent.AddChild(page);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
        column.AddThemeConstantOverride("separation", 10);
        page.AddChild(column);
        column.AddChild(UiTheme.TitlePlate(title, 36));
        return (page, column);
    }

    private static Button MakeButton(string text, Action onPressed)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, 44) };
        b.Pressed += onPressed;
        return b;
    }
}
