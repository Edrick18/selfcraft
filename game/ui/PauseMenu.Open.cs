using System;
using Godot;
using Selfcraft.Core.Net;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Pausenmenü: die eigene Welt für andere öffnen, im Heimnetz oder fürs Internet, jedes Mal mit Rückfrage. Darunter steht, wo man beitreten kann und
/// wie es um die Portfreigabe steht.
/// </summary>
public partial class PauseMenu
{
    private const int OpenPageWidth = 520;

    /// <summary>Wie offen die Welt ist und was darüber im Menü steht.</summary>
    public sealed record OpenState(bool Lan, bool Internet, bool Password, string Text);

    private static readonly OpenState NotOpen = new(false, false, false, "");

    private Button? _lanButton, _internetButton;
    private Control _openPage = null!;
    private Label _openTitle = null!, _openWhat = null!, _openWarning = null!;
    private LineEdit _password = null!;
    private bool _toInternet;
    private OpenState _openShown = NotOpen;

    /// <summary>Öffnen: fürs Internet (sonst nur Heimnetz), mit diesem Passwort; leer lässt es, wie es ist.</summary>
    public event Action<bool, string>? Open;

    public Func<OpenState> OpenStatus { get; set; } = () => NotOpen;

    private void AddOpenButtons(VBoxContainer column)
    {
        column.AddChild(_lanButton = MakeButton("Fürs Heimnetz öffnen", () => AskToOpen(false)));
        column.AddChild(_internetButton = MakeButton("Fürs Internet öffnen", () => AskToOpen(true)));
    }

    private void BuildOpenPage(Control parent)
    {
        var page = new PanelContainer { Visible = false };
        page.AddThemeStyleboxOverride("panel", UiTheme.Frame(22));
        parent.AddChild(_openPage = page);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(OpenPageWidth, 0) };
        column.AddThemeConstantOverride("separation", 12);
        page.AddChild(column);

        var plate = UiTheme.TitlePlate("Fürs Heimnetz öffnen", 30);
        _openTitle = plate.GetChild<Label>(0);
        column.AddChild(plate);

        Label Words() => new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(OpenPageWidth, 0) };
        column.AddChild(_openWhat = Words());
        _password = new LineEdit { Secret = true, MaxLength = JoinPassword.MaxLength, CustomMinimumSize = new Vector2(0, 40) };
        _password.TextSubmitted += _ => Confirm();
        _password.TextChanged += _ => ShowWarning();
        column.AddChild(_password);
        column.AddChild(_openWarning = Words());
        _openWarning.AddThemeColorOverride("font_color", UiTheme.WarnLight);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 16);
        column.AddChild(row);
        foreach (var button in new[] { MakeButton("Öffnen", Confirm), MakeButton("Abbrechen", CloseOpenPage) })
        {
            button.CustomMinimumSize = new Vector2(200, 44);
            row.AddChild(button);
        }
    }

    /// <summary>Die Rückfrage zeigen.</summary>
    private void AskToOpen(bool internet)
    {
        _toInternet = internet;
        _openTitle.Text = internet ? "Fürs Internet öffnen" : "Fürs Heimnetz öffnen";
        _openWhat.Text = internet
            ? $"Spieler von überall können dann beitreten. Dafür richtet das Spiel in deinem Router eine Portfreigabe ein (TCP, Anschluss {Protocol.DefaultPort}) und nimmt sie beim Schließen der Welt wieder weg. Gib die Adresse nur Leuten, denen du traust."
            : "Andere Rechner in deinem Netz können dann beitreten. Die Adresse dafür steht danach hier im Menü.";
        _password.Text = "";
        _password.PlaceholderText = OpenStatus().Password ? "Passwort (leer: bleibt wie bisher)" : "Passwort (leer: keins)";
        ShowWarning();
        _mainPage.Visible = false;
        _openPage.Visible = true;
        _password.GrabFocus(true);
    }

    private void ShowWarning()
    {
        _openWarning.Text = "Ohne Passwort kann jeder beitreten, der die Adresse kennt.";
        _openWarning.Visible = _toInternet && !OpenStatus().Password && JoinPassword.Clean(_password.Text).Length == 0;
    }

    private void CloseOpenPage()
    {
        _password.Text = "";
        _openPage.Visible = false;
        _mainPage.Visible = true;
    }

    private void Confirm()
    {
        string password = _password.Text;
        CloseOpenPage();
        try
        {
            Open?.Invoke(_toInternet, password);
        }
        catch (Exception e)
        {
            ShowInfo("Öffnen fehlgeschlagen: " + e.Message);
            return;
        }
        RefreshOpen();
    }

    /// <summary>Die Freigabe läuft nebenher: Was sich tut, steht gleich da.</summary>
    private void RefreshOpen()
    {
        if (!_canOpen) return;
        var now = OpenStatus();
        if (now == _openShown) return;
        _openShown = now;
        (_lanButton!.Disabled, _internetButton!.Disabled) = (now.Lan, now.Internet);
        ShowInfo(now.Text);
    }

    /// <summary>Für den Probelauf: So sieht das Menü einer offenen Welt aus.</summary>
    public void MarkAlreadyOpen(string text)
    {
        if (_lanButton is not null) _lanButton.Disabled = text.Length > 0;
        ShowInfo(text);
    }

    /// <summary>Für den Probelauf: die Seite mit der Rückfrage, ihr Passwortfeld und was unter den Knöpfen steht.</summary>
    public Control OpenPage => _openPage;
    public LineEdit PasswordField => _password;
    public string InfoText => _info.Visible ? _info.Text : "";
}
