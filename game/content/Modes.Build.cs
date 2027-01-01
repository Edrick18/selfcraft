using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Net;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Die Bauwerkzeuge im laufenden Spiel: Fenster, Ansicht in der Welt und der Ordner mit den Vorlagen.</summary>
public partial class GameSession
{
    private BuildWindow _buildWindow = null!;
    private BuildView _buildView = null!;
    private TemplateDesk _templates = null!;

    /// <summary>Für den Probelauf.</summary>
    public BuildWindow BuildWindow => _buildWindow;
    public BuildView BuildView => _buildView;
    public TemplateDesk Templates => _templates;

    private void ConnectBuild()
    {
        _templates = new TemplateDesk(_client, new TemplateStore(Main.TemplatesDirectory));
        AddChild(_buildView = new BuildView(_client, _renderer, _player) { WindowOpen = () => _buildWindow.IsOpen });
        AddChild(_buildWindow = new BuildWindow(_client, _player.Pole, _templates) { Say = Reply });
        _hud.Damage = _client.DamageLog;
        _player.BuildWindowRequested += () =>
        {
            if (_hud.DeathVisible) return;
            _buildWindow.Open();
            MouseCapture.Release();
        };
    }

    /// <summary>In jedem Bild: Ist eine Vorlage gespeichert oder geladen?</summary>
    private void StepBuild()
    {
        if (_templates.Poll() is not { } said) return;
        Reply(said);
        _buildWindow.ListFiles();
    }

    /// <summary>Ein Befehl (/bau speichern …) gilt dem Ordner auf diesem Rechner.</summary>
    private void TemplateNews(TemplateMsg m)
    {
        if (_templates.Do(m.Act, m.Name) is { } said) Reply(said);
        _buildWindow.ListFiles();
    }
}
