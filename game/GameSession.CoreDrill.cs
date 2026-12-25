using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Handbohrer in der Sitzung: das Kernfenster, was in der Welt gezeichnet wird und die Zeile am Blickziel.</summary>
public partial class GameSession
{
    private DrillRenderer _drill = null!;
    private CoreScreen _core = null!;

    /// <summary>Für den Probelauf.</summary>
    public DrillRenderer DrillView => _drill;
    public CoreScreen CoreScreen => _core;

    private void ConnectDrill()
    {
        AddChild(_core = new CoreScreen());
        _core.TakeRequested += foot => _client.TakeCore(foot);
        _player.CoreWanted += foot =>
        {
            if (_client.CoreAt(foot) is { } core) ShowCore(core, foot);
        };
    }

    /// <summary>Den Kern groß zeigen; <paramref name="foot"/> ist der Bohrer, in dessen Kiste er liegt, null ein Bohrkern in der Hand.</summary>
    public void ShowCore(DrillCore core, BlockPos? foot)
    {
        if (_hud.DeathVisible || _pause.Visible || _inventory.IsOpen) return;
        _player.StopDrill();
        _core.Open(core, foot);
        MouseCapture.Release();
    }

    /// <summary>Bohrt ein anderer weiter, wächst der offene Kern mit; nimmt er ihn mit, geht das Fenster zu.</summary>
    private void OnDrillChanged(BlockPos foot)
    {
        if (!_core.IsOpen || _core.Foot != foot) return;
        if (_client.CoreAt(foot) is { } core) _core.Open(core, foot);
        else _core.RequestClose();
    }

    private void LookAtDrill(BlockPos pos, ushort id)
    {
        string state = "Ohne Bohrkopf";
        if (_client.Drills.TryGetValue(Prospecting.DrillFoot(pos, id), out var d))
        {
            int n = d.Layers.Length;
            if (d.Stuck) state = $"{n} Blöcke, unten ist Grundfels";
            else if (d.Bit != 0) state = $"{n} von {d.Reach} Blöcken\n{ItemRegistry.Get(d.Bit).Name}";
            else if (n > 0) state += $"\n{n} Blöcke tief";
        }
        _hud.SetLookAt(BlockRegistry.Get(id).Name, BlockMaterials.Icon(BlockIds.CoreDrill), state: state);
    }
}
