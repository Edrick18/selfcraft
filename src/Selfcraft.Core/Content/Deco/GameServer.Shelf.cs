using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Bücher- und Schriftrollenregal: je Klick ein Stück hinein oder heraus, ohne Fenster.
public sealed partial class GameServer
{
    internal bool UseDecoShelf(int player, BlockPos pos, ushort block)
    {
        if (!DecoShelf.Is(block) || PlayerById(player) is not { } s) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty)
        {
            int from = DecoShelf.Nearest(block, s.UseSpot, i => !c.Slots[i].IsEmpty);
            if (from < 0) return true;
            var taken = c.Slots[from];
            c.Slots[from] = ItemStack.Empty;
            GiveOrDrop(s, taken, pos.Center, send: false);
            SendInventory(s);
            EmitPut(taken.Id, pos.Center, taken: true);
            return true;
        }
        if (!DecoShelf.Fits(c.Kind, held.Id))
        {
            Reply(s, $"{ItemRegistry.Get(held.Id).Name}: gehört hier nicht hin.");
            return true;
        }
        int to = DecoShelf.Nearest(block, s.UseSpot, i => c.Slots[i].IsEmpty);
        if (to < 0)
        {
            Reply(s, "Hier ist alles voll.");
            return true;
        }
        c.Slots[to] = held.WithCount(1);
        s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
        SendInventory(s);
        EmitPut(held.Id, pos.Center);
        return true;
    }
}
