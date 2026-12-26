using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Werkstücke, die schon fertig aussehen: zum Vergleichen mit dem, was man daraus hinstellt.</summary>
public sealed partial class GameServer
{
    /// <summary>Für Probe und Tests: Hier liegt dieses Werkstück, alle Würfel sitzen. Fertig wird es erst durch den nächsten Handgriff.</summary>
    public void ShowFinishedForTest(BlockPos pos, WorkRecipe r) => RunOnTick(() =>
    {
        _world.SetByPlayer(pos, BlockIds.WorkSpot);
        BroadcastBlock(pos, BlockIds.WorkSpot);
        var w = new Workpiece { Kind = r.Kind };
        w.Begin(r);
        r.Cells.CopyTo(w.Cells, 0);
        _workpieces[pos] = w;
        BroadcastWork(pos, w);
    });

    /// <summary>Für die Probe: Auf dem Amboss liegt das Schmiedestück dieser Vorlage, fertig geschlagen.</summary>
    public void ShowForgedForTest(BlockPos anvil, SmithRecipe r, double temperature = Heat.Ambient) => RunOnTick(() =>
    {
        if (ContainerAt(anvil) is not { } c) return;
        int id = _nextSmithPiece++;
        _smithPieces[id] = SmithPiece.FromHeights(r.Id, r.Heights);
        c.Slots[ContainerRules.AnvilInputSlot] = new ItemStack(Forging.PieceItem(r.Metal), 1, Forging.PackPiece(id, temperature));
        ShowAnvil(c);
    });
}
