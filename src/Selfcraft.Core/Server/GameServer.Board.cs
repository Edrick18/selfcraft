using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

public sealed partial class GameServer
{
    /// <summary>
    /// Koch-Plan, Schritt 3: Rechtsklick auf das Brotbrett. Mit einer Brotscheibe oder einem Belag in der Hand kommt genau das oben drauf,
    /// mit leerer Hand nimmt man, was auf dem Brett liegt. Ein Fenster hat das Brett nicht, man sieht alles.
    /// </summary>
    private bool UseBoard(PlayerSession s, BlockPos pos, ushort block)
    {
        if (ContainerRules.KindOf(block) != ContainerKind.BreadBoard) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty)
        {
            TakeFromBoard(s, c);
            return true;
        }
        if (UseFishBoard(s, c, held)) return true; // ein ganzer Fisch zum Zerlegen (GameServer.Fishes.cs)
        // Schritt 4: auf dem Brett liegt Teig, Mehl oder eine Pastete, sonst geht es ums belegte Brot
        if (Pies.OwnsBoard(c.Slots[Pies.BaseSlot])) return UsePieBoard(s, c, held);
        if (c.Slots[Pies.BaseSlot].IsEmpty && StartOnBoard(s, c, held)) return true;

        bool based = !c.Slots[Sandwiches.BaseSlot].IsEmpty, closed = !c.Slots[Sandwiches.TopSlot].IsEmpty;
        // unten liegt Verdorbenes: erst abräumen
        if (based && c.Slots[Sandwiches.BaseSlot].Id != ItemIds.BreadSlice) return Reply(s, "Erst abräumen.");
        int filled = 0, free = -1;
        bool egg = false;
        for (int i = Sandwiches.FirstTopping; i < Sandwiches.TopSlot; i++)
        {
            var on = c.Slots[i];
            if (on.IsEmpty || on.Id == ItemIds.Bowl) // eine liegen gebliebene Schüssel zählt nicht
            {
                if (free < 0) free = i;
                continue;
            }
            filled++;
            egg |= Sandwiches.IsScrambled(on.Id);
        }

        if (held.Id == ItemIds.BreadSlice)
        {
            if (!based) PutOnBoard(s, c, Sandwiches.BaseSlot, held);
            else if (closed) return Reply(s, "Das Sandwich ist fertig.");
            else if (filled == 0) return Reply(s, "Erst etwas drauflegen.");
            else PutOnBoard(s, c, Sandwiches.TopSlot, held);
            return true;
        }

        bool scrambled = Sandwiches.IsScrambled(held.Id), stew = Sandwiches.IsStewBowl(held.Id);
        if (!scrambled && !stew && !Sandwiches.IsTopping(held.Id))
            return Reply(s, BoardHint);
        if (!based) return Reply(s, "Erst Brot, Teig oder Mehl aufs Brett.");
        if (closed) return Reply(s, "Der Deckel liegt schon drauf.");
        if (Cooking.EatenOf(held) > 0) return Reply(s, "Aus dieser Schüssel wurde schon gegessen.");
        if (stew)
        {
            // Eintopf mit Brot: die Scheibe wandert zur Schüssel
            if (filled > 0) return Reply(s, "Zu Eintopf und Suppe gehört eine Scheibe ohne Belag.");
            if ((held.Extra & Sandwiches.BreadFlag) != 0) return Reply(s, "In dieser Schüssel liegt schon Brot.");
            var bread = c.Slots[Sandwiches.BaseSlot];
            int data = held.Data == 0 ? bread.Data : bread.Data == 0 ? held.Data : System.Math.Min(held.Data, bread.Data);
            c.Slots[Sandwiches.BaseSlot] = default;
            s.Inventory.SlotRef(s.Inventory.Selected) = held with { Extra = held.Extra | Sandwiches.BreadFlag, Data = data };
            SendInventory(s);
            return true;
        }
        if (egg || scrambled && filled > 0) return Reply(s, "Das Rührei füllt das Brot allein.");
        if (free < 0) return Reply(s, "Mehr als drei Beläge passen nicht drauf.");
        PutOnBoard(s, c, free, held);
        // Aus der Schüssel aufs Brot: die leere Schüssel kommt gleich zurück
        if (scrambled) GiveOrDrop(s, Clays.Like(held, new ItemStack(ItemIds.Bowl, 1)), s.Position);
        return true;
    }

    private void PutOnBoard(PlayerSession s, BlockContainer c, int slot, ItemStack held, int count = 1)
    {
        c.Slots[slot] = held.WithCount(count);
        s.Inventory.Take(s.Inventory.Selected, count);
        SendInventory(s);
    }

    private static (ItemStack Food, List<ItemStack> Leftovers) ComposeBoard(ItemStack[] slots) =>
        Pies.OwnsBoard(slots[Pies.BaseSlot]) ? Pies.Compose(slots) : Sandwiches.Compose(slots);

    private void TakeFromBoard(PlayerSession s, BlockContainer c)
    {
        var (food, rest) = ComposeBoard(c.Slots);
        if (food.IsEmpty && rest.Count == 0) return;
        System.Array.Clear(c.Slots);
        if (!food.IsEmpty) GiveOrDrop(s, food, s.Position, send: false);
        foreach (var stack in rest) GiveOrDrop(s, stack, s.Position, send: false);
        SendInventory(s);
    }

    /// <summary>Brett abgebaut: was darauf liegt, fällt so herunter, wie man es genommen hätte.</summary>
    private void DropBoard(BlockPos pos, BlockContainer c)
    {
        var (food, rest) = ComposeBoard(c.Slots);
        if (!food.IsEmpty) DropFromBlock(pos, food);
        foreach (var stack in rest) DropFromBlock(pos, stack);
    }
}
