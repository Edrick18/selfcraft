using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Werkzeugmaschinen im Spiel: Zeichner, Klang, Späne, die Zeile beim Anschauen.</summary>
public partial class GameSession
{
    private MachineToolRenderer _machineTools = null!;

    /// <summary>Für den Probelauf: der Zeichner der Werkzeugmaschinen, wie viele Hübe der Presse und wie viele fertige Stücke schon zu hören waren.</summary>
    public MachineToolRenderer MachineToolView => _machineTools;
    public int PressHitsHeard { get; private set; }
    public int PiecesHeard { get; private set; }

    private void ConnectMachineTools()
    {
        AddChild(_machineTools = new MachineToolRenderer(_client, _renderer, _rotors) { Viewer = () => _player.WorldPosition });
        _ambient.Sources.Add(() => _machineTools.Sounding);
        _machineTools.Started += (at, tool) =>
        {
            // die beiden an der Welle laufen schon; dort hört man nur das Einrücken
            if (MachineTools.IsElectric(tool)) _audio.Play(Sound.SpindleUp, at, 1, tool == MachineTool.MachiningCenter ? 1.15f : 0.95f);
        };
        _machineTools.Struck += (at, rate) =>
        {
            PressHitsHeard++;
            _audio.Play(Sound.PressHit, at, 1, (float)System.Math.Clamp(0.85 + 0.15 * rate, 0.8, 1.15));
        };
        _machineTools.Done += (at, tool) =>
        {
            PiecesHeard++;
            _audio.Play(Sound.ToolDone, at, tool == MachineTool.MachiningCenter ? 0.8f : 1, MachineTools.IsElectric(tool) ? 1.1f : 0.95f);
        };
        _machineTools.Chipped += (at, away, blank, inside) => _particles.OnChipped(at, away, blank, inside);
    }

    /// <summary>Was die angeschaute Werkzeugmaschine gerade tut; leer für alles andere.</summary>
    private string MachineToolLine(BlockPos hit, ushort hitId)
    {
        if (MachineTools.ToolOf(hitId) is not { } tool) return "";
        var pos = MachineTools.Main(hit, hitId);
        _client.Displays.TryGetValue(pos, out var shown);
        var view = MachineTools.View(tool, shown);
        bool driven = view.State == ToolState.Works ? view.Rate > 0
            : tool == MachineTool.MachiningCenter ? Modern.IsOn(hitId) // seine Lampe brennt auch ohne Arbeit
            : MachineTools.IsElectric(tool) || (_rotors.SpeedAt(pos) ?? 0) > 0;
        return MachineTools.Line(tool, shown, _machineTools.PoseAt(pos)?.Progress ?? view.Progress, driven);
    }
}
