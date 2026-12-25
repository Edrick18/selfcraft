namespace Selfcraft.Game.Ui;

/// <summary>Pausenmenü: die Einstellungen darüberlegen.</summary>
public partial class PauseMenu
{
    private SettingsScreen? _settings;

    /// <summary>So viele Chunks weit lässt der Server höchstens sehen.</summary>
    public int? ViewLimit { get; init; }

    /// <summary>So weit (Blöcke) schickt der Server Fernland; null: kein Server gefragt.</summary>
    public int? FarLimit { get; init; }

    /// <summary>Das Einstellungsfenster öffnen; ist es schon offen, kommt dasselbe zurück. Auch für den Probelauf.</summary>
    public SettingsScreen OpenSettings()
    {
        if (_settings is not null) return _settings;
        var screen = new SettingsScreen(ownBackdrop: false) { ViewLimit = ViewLimit, FarLimit = FarLimit };
        screen.Peeked += on => _veil.Visible = !on;
        screen.Closed += () =>
        {
            _settings = null;
            _veil.Visible = _mainPage.Visible = true;
        };
        _mainPage.Visible = false;
        AddChild(screen);
        return _settings = screen;
    }
}
