using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Blöcke der Gruppe „Hafen“ (<see cref="Harbor"/>) auf dem Server. Aufgerufen wird alles aus GameServer.Modern.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah.</summary>
    private bool UseHarbor(PlayerSession s, BlockPos pos, ushort id, bool sneak) => false;

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceHarbor(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal) => false;

    private void HarborPlaced(PlayerSession s, BlockPos pos, ushort id) { }

    private void HarborRemoved(BlockPos pos, ushort removed) { }

    /// <summary>So viele Watt will dieser Block gerade, und was er mit dem bekommenen Strom tut.</summary>
    private double HarborWatts(BlockPos p, ushort id) => ShorePower.Is(id) ? ShoreWatts(p) : 0;

    private void ServeHarbor(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (ShorePower.Is(id)) ServeShore(p, id, share, dt);
    }

    private string? HarborText(BlockPos p, ushort id, GridShare g) => null;
}
