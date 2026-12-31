using System.Collections.Generic;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Schilder in der Sitzung: der Text in der Welt und das Fenster zum Beschriften.</summary>
public partial class GameSession
{
    private SignRenderer _signs = null!;
    private SignWindow _signWindow = null!;

    /// <summary>Für den Probelauf.</summary>
    public SignRenderer SignView => _signs;
    public SignWindow SignWindow => _signWindow;

    private void ConnectSigns()
    {
        AddChild(_signs = new SignRenderer(_client, _renderer));
        AddChild(_signWindow = new SignWindow());
        _signWindow.Written += _client.EditSign;
        _signWindow.Closed += () => MouseCapture.Capture();
    }

    private void OnSignChanged(ClientEvent.SignChanged e)
    {
        _signs.Refresh(e.Pos);
        if (!e.Edit || _hud.DeathVisible || _pause.Visible || _inventory.IsOpen || _lexicon.IsOpen || _map.IsOpen || _core.IsOpen) return;
        _signWindow.Open(e.Pos, _client.SignTexts.GetValueOrDefault(e.Pos, ""));
        _signWindow.WriteIn(SignInk(e.Pos)); // game/content/Handcraft.cs
        MouseCapture.Release();
    }

    /// <summary>Ein Block hat sich geändert: Ist das Schild weg, geht auch sein Fenster zu.</summary>
    private void SignBlockChanged(BlockPos pos)
    {
        _signs.Refresh(pos);
        if (_signWindow.IsOpen && _signWindow.Sign == pos && !Signs.IsWritable(_client.World.GetBlock(pos))) _signWindow.RequestClose();
    }
}
