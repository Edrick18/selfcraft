using Selfcraft.Core.Help;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Den angesehenen Block in die Hand holen (mittlere Maustaste): nur, was man besitzt. Spiel und Server rechnen damit dasselbe aus.
/// </summary>
public static class PickBlock
{
    /// <summary>Welche Gegenstände für diesen Block in die Hand sollen, der passendste zuerst: er selbst, bei Feldfrüchten die Saat, sonst was man dafür in der Hand hat.</summary>
    public static IEnumerable<ushort> Items(ushort block)
    {
        if (block == BlockIds.Air) yield break;
        if (World.BigGates.Is(block)) // nur der Angelblock weiß, welches Tor es ist (World.BigGates.Seen)
        {
            if (World.BigGates.IsHinge(block)) yield return World.BigGates.Item(World.BigGates.WoodOf(block), World.BigGates.SizeOf(block));
            yield break;
        }
        if (Clutter.Is(block)) yield return Clutter.ItemOf(block); // Ruinen-Zierat: in der Hand ist er immer wiederhergestellt
        if (World.Shapes.Is(block) && World.Shapes.ItemOf(block) is var part && part != block) yield return part; // Treppen und Halbblöcke aus demselben Baustoff
        if (World.Gates.Is(block) && World.Gates.ItemOf(block) is var gate && gate != block) yield return gate; // im Holz des Tors, offen wie geschlossen
        if (World.Mushrooms.Of(block) is { OnTrunk: true } shroom && shroom.Id != block) yield return shroom.Id; // Baumpilz an einer anderen Seite des Stamms
        if (ItemRegistry.Exists(block)) yield return block;
        if (Farming.CropOf(block) is { } crop) yield return crop.Seed;
        if (Lanterns.Has(block) && Lamps.Of(block)!.First is var lantern && lantern != block) yield return lantern; // vor der eisernen, bei der sie im Lexikon steht
        ushort known = Clays.Like(block, World.WoodVariants.Like(block, Lexicon.ItemFor(Clays.Base(World.WoodVariants.Oak(block))))); // derselbe Gegenstand im Holz des Blocks
        if (known != 0 && known != block) yield return known;
    }

    /// <summary>Das Feld mit dem Block: der gewählte Platz, sonst die Schnellleiste, sonst die Taschen; −1, wenn man keinen hat.</summary>
    public static int Find(Inventory inv, ushort block)
    {
        foreach (ushort id in Items(block))
        {
            if (!inv.SelectedStack.IsEmpty && inv.SelectedStack.Id == id && !inv.IsBagSlot(inv.Selected)) return inv.Selected;
            for (int i = 0; i < inv.Size; i++)
                if (!inv.IsBagSlot(i) && !inv[i].IsEmpty && inv[i].Id == id) return i;
        }
        return -1;
    }

    /// <summary>Wohin etwas aus den Taschen kommt: auf den gewählten Platz, wenn er frei ist, sonst auf einen freien der Schnellleiste, sonst doch auf den gewählten.</summary>
    public static int Target(Inventory inv)
    {
        int selected = System.Math.Min(inv.Selected, Inventory.HotbarSize - 1);
        if (inv[selected].IsEmpty) return selected;
        for (int i = 0; i < Inventory.HotbarSize; i++)
            if (inv[i].IsEmpty) return i;
        return selected;
    }
}
