using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Dinge auf den Boden legen (<see cref="GroundPiles"/>): Umschalt und Rechtsklick legt ein Stück hin oder dazu, Rechtsklick nimmt es wieder auf. Ein
/// voller Haufen wächst nach oben weiter; mit Umschalt und leerer Hand nimmt man so viel davon, wie in ein Feld passt.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Oben auf festen Boden oder einen Tisch, nachdem alles andere nichts damit anfangen konnte.</summary>
    private bool UseLayDown(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        if (!sneak || held.IsEmpty || !GroundPiles.IsGoods(held.Id)) return false;
        bool table = Furniture.IsTable(block);
        if (table ? GroundPiles.PileSize(held.Id) > 0 : !BlockRegistry.IsOpaque(block) && !Shapes.FaceFull(block, 2) || BlockRegistry.Get(block).Interactable) return false;
        if (!LayGoods(s, pos.Offset(0, 1, 0), held)) Reply(s, "Oben auf dem Block muss Platz sein.");
        return true;
    }

    /// <summary>Hier mit einem Stück aus der Hand eine neue Ablage beginnen. Falsch, wenn kein Platz ist.</summary>
    private bool LayGoods(PlayerSession s, BlockPos at, ItemStack held)
    {
        ushort there = _world.GetBlock(at);
        if (!WorldConstants.IsInsideHeight(at.Y) || !_world.HasChunk(at.Chunk) || !BlockRegistry.Get(there).Replaceable || BlockRegistry.IsLiquid(there)) return false;
        ushort block = GroundPiles.BlockFor([held.WithCount(1)]);
        _containers.Remove(at);
        _world.SetByPlayer(at, block);
        BroadcastBlock(at, block);
        ContainerAt(at)!.Slots[0] = s.Inventory.Take(s.Inventory.Selected, 1);
        EmitPut(held.Id, at.Center);
        SendInventory(s);
        return true;
    }

    /// <summary>
    /// Klick auf etwas, das schon da liegt. Wahr, wenn er damit erledigt ist; Geschirr und die Brenngrube behandelt <see cref="UseGround"/>.
    /// </summary>
    private bool UseGoods(PlayerSession s, BlockContainer c, ItemStack held, bool sneak)
    {
        bool pile = GroundPiles.PileSize(c.Slots[0].Id) > 0;
        if (sneak && !held.IsEmpty)
        {
            if (Cooking.IsSealant(held.Id) && c.Slots.Any(x => Cooking.IsCrockMeal(x.Id) && !Cooking.IsSealed(x.Id))) return false; // Wachs und Fett versiegeln den offenen Steintopf
            if (GroundPiles.IsGoods(held.Id))
            {
                if (PlaceOnGround(c, held.WithCount(1)))
                {
                    s.Inventory.Take(s.Inventory.Selected, 1);
                    SyncGoods(c);
                    EmitPut(held.Id, c.Pos.Center);
                    SendInventory(s);
                }
                else if (!pile || !c.Slots[0].SameKind(held) || !StackHigher(s, c.Pos, held)) Reply(s, "Hier ist kein Platz mehr.");
                return true;
            }
            // Trockengras deckt nur Töpferware zu, sonst verbrennte, was daneben liegt
            return held.Id == ItemIds.DryGrass && c.Slots.Any(x => GroundPiles.IsGoods(x.Id)) && Reply(s, "Hier liegt noch etwas anderes.");
        }
        int last = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
        if (last < 0 || !GroundPiles.IsGoods(c.Slots[last].Id) || !held.IsEmpty && (sneak || !held.SameKind(c.Slots[last]))) return false;
        var lying = c.Slots[last];
        var taken = lying.WithCount(sneak && pile ? System.Math.Min(lying.Count, ItemRegistry.MaxStack(lying.Id)) : 1);
        c.Slots[last] = lying.WithCount(lying.Count - taken.Count);
        EmitPut(taken.Id, c.Pos.Center, taken: true);
        if (!c.IsEmpty) SyncGoods(c);
        else
        {
            _containers.Remove(c.Pos);
            _world.SetByPlayer(c.Pos, BlockIds.Air);
            BroadcastBlock(c.Pos, BlockIds.Air);
        }
        DropUnsupportedAbove(c.Pos);
        GiveOrDrop(s, taken, c.Pos.Center);
        return true;
    }

    /// <summary>Der Haufen ist voll: oben drauf weiter, auch wenn dort schon der nächste liegt.</summary>
    private bool StackHigher(PlayerSession s, BlockPos pos, ItemStack held)
    {
        for (int up = 1; up < 4; up++)
        {
            var at = pos.Offset(0, up, 0);
            if (!GroundPiles.Is(_world.GetBlock(at)) || ContainerAt(at) is not { } next) return LayGoods(s, at, held);
            if (!next.Slots[0].SameKind(held)) return false;
            if (!PlaceOnGround(next, held.WithCount(1))) continue;
            s.Inventory.Take(s.Inventory.Selected, 1);
            SyncGoods(next);
            EmitPut(held.Id, at.Center);
            SendInventory(s);
            return true;
        }
        return false;
    }

    /// <summary>Der Haufen wird so hoch, wie es zu seiner Menge passt.</summary>
    private void SyncGoods(BlockContainer c)
    {
        ushort now = _world.GetBlock(c.Pos), want = GroundPiles.BlockFor(c.Slots);
        if (now != want && (now == BlockIds.GroundStorage || GroundPiles.Is(now))) SetContainerBlock(c, want);
    }
}
