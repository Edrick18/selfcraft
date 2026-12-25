using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Feuerholzstapel (Vintage-Treue 6): Er wächst sichtbar mit der Menge, wie in Vintage Story. Je vier Feuerholz kommt eine Lage dazu,
/// acht Lagen sind ein voller Block (<see cref="BlockIds.FirewoodPile"/>, 32 Stück); die Stufen 1–7 haben eigene Kennungen.
/// </summary>
public static class Piles
{
    public const int Stages = 8;

    /// <summary>Feuerholz je Lage.</summary>
    public const int PerStage = FireRules.PileMax / Stages;

    public static bool Is(ushort id) => id == BlockIds.FirewoodPile || id >= BlockIds.FirewoodPile1 && id < BlockIds.FirewoodPile1 + Stages - 1;

    /// <summary>Lagen des Stapels (1–8), 0 wenn der Block keiner ist.</summary>
    public static int Stage(ushort id) => id == BlockIds.FirewoodPile ? Stages : Is(id) ? id - BlockIds.FirewoodPile1 + 1 : 0;

    /// <summary>Der Block für so viel Feuerholz: angebrochene Lagen zählen ganz, mindestens eine.</summary>
    public static ushort Block(int count)
    {
        int stage = System.Math.Clamp((count + PerStage - 1) / PerStage, 1, Stages);
        return stage == Stages ? BlockIds.FirewoodPile : (ushort)(BlockIds.FirewoodPile1 + stage - 1);
    }
}

public static partial class BlockRegistry
{
    /// <summary>Vintage-Treue 6: Feuerholzstapel mit 1–7 Lagen (227–233).</summary>
    private static IEnumerable<BlockDef> PileBlocks()
    {
        for (int stage = 1; stage < Piles.Stages; stage++)
            yield return new BlockDef((ushort)(BlockIds.FirewoodPile1 + stage - 1), $"firewood_pile_{stage}", "Feuerholzstapel", RenderKind.Model, true, 1.0f,
                BlockIds.Air, TileFirewoodTop, TileFirewoodSide, TileFirewoodTop)
                { Interactable = true, Material = BlockMaterial.Wood, ItemTile = TileFirewood, Box = (0, 0, 0, 16, (byte)(stage * 2), 16) };
    }
}
