using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

// Handbohrer: was das Spiel von ihnen weiß und was der Spieler daran tut
public sealed partial class GameClient
{
    private readonly Dictionary<BlockPos, DrillView> _drills = new();

    /// <summary>Alle Handbohrer nach ihrem unteren Block.</summary>
    public IReadOnlyDictionary<BlockPos, DrillView> Drills => _drills;

    /// <summary>Der Kern in der Kiste dieses Bohrers, oder null, wenn dort noch nichts liegt.</summary>
    public DrillCore? CoreAt(BlockPos foot) =>
        _drills.TryGetValue(foot, out var d) && d.Layers.Length > 0 ? new DrillCore(foot.X, foot.Y - 1, foot.Z, d.Layers) : null;

    /// <summary>Am Griff drehen; solange die Maustaste gehalten wird, wiederholen.</summary>
    public void TurnDrill(BlockPos pos, bool on, bool start) => _conn.Send(new DrillTurnMsg(pos, on, start));

    /// <summary>Den Kern mitnehmen, den man gerade sieht.</summary>
    public void TakeCore(BlockPos foot)
    {
        if (_drills.TryGetValue(foot, out var d)) _conn.Send(new DrillActMsg(DrillAction.Take, foot, d.Hole));
    }

    /// <summary>Den Bohrkern in der Hand ansehen; die Antwort ist <see cref="ClientEvent.CoreShown"/>.</summary>
    public void ShowCore() => _conn.Send(new DrillActMsg(DrillAction.Show, default, 0));

    private void OnDrillState(DrillStateMsg m, Action<ClientEvent> onEvent)
    {
        if (m.View is { } view) _drills[m.Pos] = view;
        else _drills.Remove(m.Pos);
        onEvent(new ClientEvent.DrillChanged(m.Pos));
    }
}
