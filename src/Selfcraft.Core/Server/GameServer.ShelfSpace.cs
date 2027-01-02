using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Regal und Schrank aus Teilen frei einräumen (<see cref="ShelfRules"/>). Was das Spiel schickt, ist nur ein Wunsch: Hier wird geprüft, ob das Ding dort steht, wie es gedreht ist und was im
/// Weg ist. Reichweite und fremdes Land hat <see cref="HandleUse"/> schon geprüft.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Wonach die Lagen eines Regals zuletzt geprüft wurden: sein Raum und die Größe jedes Stücks. Ändert sich nichts davon, ist nichts zu tun.</summary>
    private sealed record ShelfOrder(ShelfFrame Frame, ShelfSize[] Sizes);

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<BlockContainer, ShelfOrder> _settled = new();
    private readonly Dictionary<BlockPos, int[]> _shownSpots = new();

    private Func<ItemStack, ShelfSize> ShelfSizes(bool cabinet) => s => Models.ShelfSizeOf(s, cabinet, _guns);

    /// <summary>Der Raum in diesem Regal; null, wenn ein Nachbar noch nicht geladen ist: Dann weiß niemand, ob dort eine Wange steht.</summary>
    private ShelfFrame? FrameOf(BlockPos p, ushort block)
    {
        if (Cabinets.Is(block)) return Models.ShelfFrame(block, 0);
        if (!_world.IsLoaded(p.X - 1, p.Y, p.Z) || !_world.IsLoaded(p.X + 1, p.Y, p.Z) || !_world.IsLoaded(p.X, p.Y, p.Z - 1) || !_world.IsLoaded(p.X, p.Y, p.Z + 1)) return null;
        return Models.ShelfFrame(block, Shelves.Mask(block, (x, y, z) => _world.GetBlock(p.X + x, p.Y + y, p.Z + z)));
    }

    /// <summary>
    /// Die Lagen in Ordnung bringen (<see cref="ShelfRules.Settle"/>), wenn sich seit dem letzten Mal etwas geändert hat. Was auf keinen Boden mehr passt, weil neben dem Regal ein anderes
    /// fehlt, fällt davor zu Boden.
    /// </summary>
    private ShelfFrame? SettleShelf(BlockContainer c, ushort block)
    {
        bool cabinet = Cabinets.Is(block);
        if (!cabinet && !Shelves.IsShelf(block)) return null;
        var sizes = ShelfSizes(cabinet);
        var spots = c.Spots ??= new int[c.Slots.Length];
        var frame = FrameOf(c.Pos, block);
        bool same = _settled.TryGetValue(c, out var last) && (frame is null || ReferenceEquals(last.Frame, frame));
        for (int i = 0; same && i < c.Slots.Length; i++) same = c.Slots[i].IsEmpty ? spots[i] == 0 : spots[i] != 0 && last!.Sizes[i] == sizes(c.Slots[i]);
        if (same) return frame ?? last!.Frame;
        if (frame is null) // nur, was noch gar keine Lage hat: Die alten Plätze gehen in jedem Regal
        {
            for (int i = 0; i < spots.Length; i++) spots[i] = c.Slots[i].IsEmpty ? 0 : spots[i] != 0 ? spots[i] : ShelfRules.OldPlace(i, cabinet).Pack();
            return null;
        }
        foreach (int slot in ShelfRules.Settle(frame, c.Slots, spots, cabinet, sizes))
        {
            DropFromBlock(c.Pos, c.Slots[slot]);
            (c.Slots[slot], spots[slot]) = (ItemStack.Empty, 0);
        }
        _settled.AddOrUpdate(c, new(frame, [.. c.Slots.Select(s => s.IsEmpty ? default : sizes(s))]));
        return frame;
    }

    // ---------------- Anzeige ----------------

    private ItemStack[] ShelfDisplay(BlockContainer c)
    {
        if (c.IsEmpty) return [];
        SettleShelf(c, _world.GetBlock(c.Pos));
        return c.IsEmpty ? [] : c.Slots.ToArray();
    }

    private bool SameSpots(BlockContainer c) => c.Kind != ContainerKind.Shelf || c.Spots is null || _shownSpots.TryGetValue(c.Pos, out var told) && told.AsSpan().SequenceEqual(c.Spots);

    /// <summary>Die Lagen zu einer Meldung, und sich merken, was gemeldet ist.</summary>
    private int[]? ShownSpots(BlockContainer c, ItemStack[] items)
    {
        if (c.Kind != ContainerKind.Shelf || items.Length == 0 || c.Spots is null)
        {
            _shownSpots.Remove(c.Pos);
            return null;
        }
        return _shownSpots[c.Pos] = [.. c.Spots];
    }

    /// <summary>Gleich zeigen, was eben geschah: Wer zügig einräumt, zielt sonst noch auf den alten Stand.</summary>
    private void ShowShelf(BlockContainer c)
    {
        var items = ShelfDisplay(c);
        if (items.Length == 0) _shown.Remove(c.Pos);
        else _shown[c.Pos] = items;
        SendToAll(new DisplayMsg(c.Pos, items, ShownSpots(c, items)));
    }

    /// <summary>Für Probelauf und Tests: so einräumen, wie es ein Spieler täte, der genau dorthin zielt. Wie viele hineinkamen.</summary>
    public int PutOnShelfForTest(BlockPos pos, ItemStack goods, ShelfSpot want)
    {
        int put = 0;
        RunOnTick(() =>
        {
            ushort block = _world.GetBlock(pos);
            if (ContainerAt(pos) is not { Kind: ContainerKind.Shelf } c || SettleShelf(c, block) is not { } frame) return;
            var sizes = ShelfSizes(Cabinets.Is(block));
            if (ShelfRules.Put(frame, c.Slots, ShelfRules.Pieces(c.Slots, c.Spots, sizes), goods, -1, want, true, Cabinets.Is(block), sizes) is not { Stacks: false } plan) return;
            c.Slots[plan.Slot] = goods.WithCount(put = plan.Count);
            foreach (var p in plan.Moved) c.Spots![p.Slot] = p.Spot.Pack();
            ShowShelf(c);
        });
        return put;
    }

    public int[] ShelfSpotsForTest(BlockPos pos)
    {
        int[] spots = [];
        RunOnTick(() => spots = [.. ContainerAt(pos)?.Spots ?? []]);
        return spots;
    }

    // ---------------- Benutzen ----------------

    /// <summary>
    /// Rechtsklick in ein Regal oder einen offenen Schrank: mit einem Ding in der Hand eins hineinstellen (mit Umschalt so viele, wie auf einen Stapel passen), mit leerer Hand das Stück im
    /// Blick nehmen oder drehen. <c>false</c>, wenn die leere Hand auf nichts zeigt.
    /// </summary>
    private bool UseShelf(PlayerSession s, BlockContainer c, ushort block, bool sneak)
    {
        bool cabinet = Cabinets.Is(block);
        if (SettleShelf(c, block) is not { } frame) return true;
        var sizes = ShelfSizes(cabinet);
        var pieces = ShelfRules.Pieces(c.Slots, c.Spots, sizes);
        var held = s.Inventory.SelectedStack;
        var click = ShelfClick.Unpack(s.UseFine);
        int slot;
        ShelfSpot want;
        if (click is { } k)
        {
            want = k.Spot;
            slot = held.IsEmpty || k.Deed != ShelfDeed.Use ? pieces.FindIndex(p => p.Spot == want) is >= 0 and var at ? pieces[at].Slot : -1 // genau dieses Stück oder keines
                : k.Slot >= 0 && k.Slot < c.Slots.Length && !c.Slots[k.Slot].IsEmpty ? k.Slot : -1;
            if (k.Deed != ShelfDeed.Use)
            {
                if (slot >= 0 && ShelfRules.Turn(frame, pieces, pieces.First(p => p.Slot == slot), k.Deed == ShelfDeed.TurnBack) is { } turned)
                {
                    c.Spots![slot] = turned.Pack();
                    EmitPut(c.Slots[slot].Id, c.Pos.Center);
                    ShowShelf(c);
                }
                return true;
            }
            if (held.IsEmpty && slot < 0) return k.Slot >= 0; // dort stand eben noch etwas: Ein anderer war schneller
        }
        else // ohne genaue Angabe: der alte Platz, auf den der Punkt zeigt, und was dort steht
        {
            want = ShelfRules.OldPlace(cabinet ? Cabinets.PlaceAt(block, s.UseSpot) : Shelves.PlaceAt(block, s.UseSpot), cabinet);
            var near = pieces.Where(p => p.Spot.Board == want.Board && System.Math.Abs(p.Spot.X - want.X) <= 14).OrderBy(p => System.Math.Abs(p.Spot.X - want.X)).ToList();
            slot = near.Count > 0 ? near[0].Slot : -1;
            if (held.IsEmpty && slot < 0) return false;
        }
        if (slot >= 0 && UseGrowBag(s, c, slot)) // Zuchtsack: beimpfen, pflücken (GameServer.ShroomFarm.Bags.cs)
        {
            ShowShelf(c);
            return true;
        }
        if (held.IsEmpty)
        {
            var taken = c.Slots[slot];
            (c.Slots[slot], c.Spots![slot]) = (ItemStack.Empty, 0);
            GiveOrDrop(s, taken, c.Pos.Center, send: false);
            SendInventory(s);
            EmitPut(taken.Id, c.Pos.Center, taken: true);
            ShowShelf(c);
            return true;
        }
        if (!Shelves.Fits(c.Kind, held.Id) || Bags.IsFilled(held))
        {
            Reply(s, $"{ItemRegistry.Get(held.Id).Name}: gehört hier nicht hin.");
            return true;
        }
        if (ShelfRules.Put(frame, c.Slots, pieces, held, slot, want, sneak, cabinet, sizes) is not { } plan)
        {
            Reply(s, c.Slots.Any(x => x.IsEmpty) ? "Hier ist kein Platz mehr dafür." : "Das Regal ist voll.");
            return true;
        }
        var (put, there) = (held.WithCount(plan.Count), c.Slots[plan.Slot]);
        c.Slots[plan.Slot] = plan.Stacks ? there.WithCount(there.Count + put.Count) with { Data = Farming.MergedData(there, put) } : put;
        foreach (var p in plan.Moved) c.Spots![p.Slot] = p.Spot.Pack();
        s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - put.Count));
        SendInventory(s);
        EmitPut(held.Id, c.Pos.Center);
        ShowShelf(c);
        return true;
    }
}
