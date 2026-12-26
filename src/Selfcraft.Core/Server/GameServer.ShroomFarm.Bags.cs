using Selfcraft.Core.Audio;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Zuchtsäcke im Regal (<see cref="GrowBags"/>): beimpfen, wachsen, pflücken, und das Wasser, das von oben durch die Böden läuft.</summary>
public sealed partial class GameServer
{
    /// <summary>Brut in den keimfreien Sack, oder die Pilze von einem beimpften nehmen; sonst ist er eine Ware wie jede andere.</summary>
    private bool UseGrowBag(PlayerSession s, BlockContainer c, int place)
    {
        if (c.Kind != ContainerKind.Shelf) return false;
        var (bag, held) = (c.Slots[place], s.Inventory.SelectedStack);
        if (held.Id == ItemIds.Spawn && GrowBags.IsSterile(bag.Id))
        {
            if (SpawnItems.KindOf(held) is not { } kind || GrowBags.WhyNot(bag.Id, kind) is not null) return true; // warum nicht, steht im Infofeld
            c.Slots[place] = GrowBags.Plant(bag.Id, kind);
            s.Inventory.Take(s.Inventory.Selected, 1);
            EmitPut(held.Id, c.Pos.Center);
        }
        else if (GrowBags.FruitsIn(bag) is > 0 and var fruits && SpawnItems.KindOf(bag) is { } ripe && (held.IsEmpty || held.Id == ripe.Id))
        {
            c.Slots[place] = GrowBags.Picked(bag);
            GiveOrDrop(s, new ItemStack(ripe.Id, fruits), c.Pos.Center, send: false);
            EmitSound(Sounds.Broken(ripe.Id, null), c.Pos.Center);
        }
        else return false;
        SendInventory(s);
        return true;
    }

    /// <summary>So viele Minuten sind vergangen: In allen Regalen wachsen und trocknen die Säcke.</summary>
    private void GrowShelvedBags(int minutes)
    {
        foreach (var c in _containers.Values)
        {
            if (c.Kind != ContainerKind.Shelf || !c.Slots.Any(x => GrowBags.IsLive(x.Id))) continue;
            double air = StoreClimate(c.Pos).Temperature;
            bool kept = !_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z);
            for (int i = 0; i < c.Slots.Length; i++)
                c.Slots[i] = GrowBags.Grow(c.Slots[i], minutes, air, kept, Hashing.Unit(_info.Seed + GrowBags.Left(c.Slots[i]), c.Pos.X * 8 + i, c.Pos.Z, c.Pos.Y));
        }
    }

    /// <summary>
    /// Wohin das Wasser eines Beregners fällt: Es läuft durch jedes Regal hindurch auf das darunter, bis es auf etwas anderes Festes trifft. Regale und angelegte Stellen, die er erreicht.
    /// </summary>
    private (List<BlockPos> Farms, List<BlockPos> Racks) RainsOn(BlockPos sprinkler)
    {
        const int r = Controls.SprinklerRadius;
        var (farms, racks) = (new List<BlockPos>(), new List<BlockPos>());
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (Controls.Shadowed(_world, sprinkler, dx, dz)) continue;
            for (int dy = Controls.SprinklerAbove; dy >= -Controls.SprinklerBelow; dy--)
            {
                var p = sprinkler.Offset(dx, dy, dz);
                ushort id = _world.GetBlock(p);
                if (Shelves.IsShelf(id)) racks.Add(p);
                else if (BlockRegistry.IsSolid(id))
                {
                    if (_myceliumAt.TryGetValue(p, out var m) && m.Farmed) farms.Add(p);
                    break;
                }
            }
        }
        return (farms, racks);
    }

    /// <summary>So lange lief der Beregner: Jeder Sack in diesen Regalen wird nasser.</summary>
    private void SprinkleRacks(IReadOnlyList<BlockPos> racks, double seconds)
    {
        foreach (var pos in racks)
            if (_containers.TryGetValue(pos, out var c) && c.Kind == ContainerKind.Shelf)
                for (int i = 0; i < c.Slots.Length; i++) c.Slots[i] = GrowBags.Water(c.Slots[i], seconds / Controls.SprinklerSeconds);
    }
}
