using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Furnish (25) am Server: großer Futtertrog, Schneiderpuppe, Bilder und Tafeln an der Wand, Gomoku, Beschriften, Gold- und Eulentruhen in Ruinen.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Setzen ----------------

    /// <summary>Kennung beim Setzen; null mit <paramref name="refusal"/>, wenn kein Platz ist.</summary>
    private ushort? FurnishPlaceFor(BlockPos pos, ushort item, int look, byte face, out string refusal)
    {
        refusal = "";
        if (PowerNet.IsSpur(item)) return PowerNet.SpurFor(_world, pos, face < 6 ? PowerNet.Opposite(face) : -1, look switch { 0 => 5, 1 => 0, 2 => 4, _ => 1 });
        if (FurnishIds.IsLargeTrough(item))
        {
            refusal = "Der große Futtertrog braucht zwei freie Blöcke nebeneinander auf festem Boden.";
            foreach (bool right in (bool[])[false, true]) // erst als linke Hälfte, sonst als rechte
            {
                ushort half = FurnishIds.TroughId(look, right);
                var other = FurnishIds.TroughOther(pos, half);
                if (SteamFree(other) && Chiseled.Supports(_world, other.Offset(0, -1, 0))) return half;
            }
            return null;
        }
        if (FurnishIds.IsDummy(item))
        {
            refusal = "Die Schneiderpuppe braucht zwei freie Blöcke übereinander.";
            var part = FurnishIds.PartOf(item);
            return part != DummyPart.Whole || SteamFree(pos.Offset(0, 1, 0)) ? FurnishIds.DummyId(part, look) : null;
        }
        int? clicked = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => null };
        int wall = clicked ?? look;
        if (FurnishIds.IsScrap(item)) // nur der große Haufen lehnt an, und nur an einer angeklickten Wand
            return FurnishIds.ScrapKind(item) == 3 && clicked is { } lean && HoldsFlat(Behind(pos, lean), lean) ? (ushort)(FurnishIds.Scrap + 4 + lean) : item;
        if (FurnishIds.IsPlaque(item))
        {
            refusal = "Die Tafel braucht eine Wand.";
            return HoldsFlat(Behind(pos, wall), wall) ? FurnishIds.PlaqueId(FurnishIds.PlaqueIndex(item), wall) : null;
        }
        return HangingPlaceFor(pos, item, wall, out refusal);
    }

    /// <summary>Ein Gemälde oder Wandteppich an der Wand in Richtung <paramref name="wall"/>; auch die des Pakets Homeware.</summary>
    private ushort? HangingPlaceFor(BlockPos pos, ushort item, int wall, out string refusal)
    {
        var def = Hangings.Of(item);
        refusal = def.Cells == 1 ? "Das braucht eine Wand." : $"{def.Name} ist {def.Wide} breit und {def.High} hoch und braucht so viel freie Wand.";
        for (int row = def.High - 1; row >= 0; row--) // am liebsten steht die Stelle unten links
        for (int col = 0; col < def.Wide; col++)
        {
            ushort cell = Hangings.Make(def, col, row, wall);
            if (Hangings.Group(pos, cell).All(c => (c.Pos == pos || FlatFree(c.Pos)) && HoldsFlat(Behind(c.Pos, wall), wall))) return cell;
        }
        return null;
    }

    /// <summary>Der Block, an dem etwas mit dieser Richtung hängt.</summary>
    private static BlockPos Behind(BlockPos pos, int facing)
    {
        var (x, z) = Facings.Dir(facing);
        return pos.Offset(x, 0, z);
    }

    /// <summary>Frei für etwas Flaches an der Wand: Ein Spieler darf davorstehen.</summary>
    private bool FlatFree(BlockPos p) => WorldConstants.IsInsideHeight(p.Y) && _world.HasChunk(p.Chunk) && BlockRegistry.Get(_world.GetBlock(p)).Replaceable
        && !BlockRegistry.IsLiquid(_world.GetBlock(p));

    /// <summary>Trägt der Block an <paramref name="wall"/> etwas, das in Richtung <paramref name="facing"/> an ihm hängt?</summary>
    private bool HoldsFlat(BlockPos wall, int facing)
    {
        ushort id = _world.GetBlock(wall);
        byte side = facing switch { 0 => 4, 1 => 1, 2 => 5, _ => 0 };
        return BlockRegistry.IsOpaque(id) || Shapes.FaceFull(id, side) || ChiseledSideHolds(wall, facing);
    }

    /// <summary>Der Block steht; was dazugehört, kommt dazu.</summary>
    private void FurnishPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!FurnishIds.Is(id) && !Hangings.Is(id)) return;
        if (FurnishIds.IsLargeTrough(id))
        {
            SetSteamBlock(FurnishIds.TroughOther(pos, id), FurnishIds.TroughId(FurnishIds.Facing(id), !FurnishIds.IsTroughRight(id)));
            ContainerAt(pos); // Tiere suchen ihn unter den Behältern
        }
        else if (FurnishIds.IsDummy(id) && FurnishIds.PartOf(id) == DummyPart.Whole)
            SetSteamBlock(pos.Offset(0, 1, 0), FurnishIds.DummyId(DummyPart.WholeTop, FurnishIds.Facing(id)));
        else if (Hangings.Is(id))
        {
            foreach (var (at, cell) in Hangings.Group(pos, id))
                if (at != pos) SetSteamBlock(at, cell);
        }
        else if (FurnishIds.IsTreasure(id)) _containers[pos] = new BlockContainer(pos, ContainerKind.TreasureChest); // leer: Beute hat nur, was die Welt hinstellt
        else if (FurnishIds.IsWritten(id) && ContainerAt(pos) is { } c) s.Conn.Send(new SignTextMsg(pos, c.Text, Edit: true));
    }

    // ---------------- Abbauen ----------------

    /// <summary>Die andere Hälfte geht mit, ohne eigenen Fund; was darin lag, fällt heraus.</summary>
    private void RemoveFurnishPartner(BlockPos pos, ushort removed)
    {
        if (!FurnishIds.Is(removed) && !Hangings.Is(removed)) return;
        if (FurnishIds.IsLargeTrough(removed))
        {
            var other = FurnishIds.TroughOther(pos, removed);
            if (FurnishIds.IsTroughPair(removed, _world.GetBlock(other))) SetSteamBlock(other, BlockIds.Air);
            DropContainerContents(FurnishIds.IsTroughRight(removed) ? other : pos);
        }
        else if (FurnishIds.IsDummy(removed) && FurnishIds.PartOf(removed) is DummyPart.Whole or DummyPart.WholeTop)
        {
            bool top = FurnishIds.IsDummyTop(removed);
            var other = pos.Offset(0, top ? -1 : 1, 0);
            if (_world.GetBlock(other) is var id && FurnishIds.IsDummy(id) && FurnishIds.PartOf(id) == (top ? DummyPart.Whole : DummyPart.WholeTop)) SetSteamBlock(other, BlockIds.Air);
            DropContainerContents(top ? other : pos);
        }
        else if (Hangings.Is(removed))
        {
            foreach (var (at, cell) in Hangings.Group(pos, removed))
                if (at != pos && _world.GetBlock(at) == cell) SetSteamBlock(at, BlockIds.Air);
        }
        else if (FurnishIds.IsWritten(removed)) SendToAll(new SignTextMsg(pos, "")); // auch an die, die gerade weit weg sind
    }

    /// <summary>Nach jedem Entfernen und Meißeln: Tafeln, Gemälde und Teppiche an dieser Wand fallen herunter.</summary>
    private void DropFurnishFrom(BlockPos wall)
    {
        for (int facing = 0; facing < 4; facing++)
        {
            var (x, z) = Facings.Dir(facing);
            var at = wall.Offset(-x, 0, -z);
            ushort id = _world.GetBlock(at);
            if (!FurnishIds.IsPlaque(id) && !Hangings.Is(id) || (Hangings.Is(id) ? Hangings.FacingOf(id) : FurnishIds.Facing(id)) != facing || HoldsFlat(wall, facing)) continue;
            SetSteamBlock(at, BlockIds.Air);
            DropContainerContents(at);
            RemoveFurnishPartner(at, id);
            DropFromBlock(at, new ItemStack(Hangings.Is(id) ? Hangings.ItemOf(id) : FurnishIds.ItemOf(id), 1));
        }
    }

    // ---------------- Gold- und Eulentruhe ----------------

    /// <summary>
    /// Eine Truhe, die noch nie jemand angefasst hat, füllt sich beim ersten Hinsehen mit ihrer Beute: aus der Startzahl und der Stelle, also immer dieselbe.
    /// Selbst hingestellte haben schon ihren (leeren) Behälter; er wird immer gespeichert, sonst wüchse die Beute nach.
    /// </summary>
    private void FillTreasure(BlockContainer c, ushort block)
    {
        var epoch = FurnishIds.TreasureKind(block) == 0 ? Epoch.Mechanics : Epoch.Iron;
        int at = 0;
        foreach (var stack in Loot.Fill(epoch, rich: true, Generator.Seed, c.Pos).Where(x => !x.IsEmpty).Take(c.Slots.Length)) c.Slots[at++] = stack;
    }

    // ---------------- Futtertröge ----------------

    /// <summary>
    /// Der nächste Trog, aus dem dieses Tier frisst, und die Stelle, zu der es geht. Den großen erreichen nur große Tiere, dafür von beiden Hälften aus.
    /// </summary>
    private (BlockContainer Trough, Vec3d At)? NearestTrough(EntityKind kind, Vec3d pos, double range, Func<BlockContainer, bool> ok, Func<Vec3d, bool>? where = null)
    {
        (BlockContainer, Vec3d)? best = null;
        double bestD = range;
        bool big = Livestock.ReachesLargeTrough(kind);
        foreach (var c in _containers.Values)
        {
            if (c.Kind != ContainerKind.Trough && !(big && c.Kind == ContainerKind.LargeTrough)) continue;
            Try(c.Pos.Center);
            if (c.Kind == ContainerKind.LargeTrough && FurnishIds.IsLargeTrough(_world.GetBlock(c.Pos))) Try(FurnishIds.TroughOther(c.Pos, _world.GetBlock(c.Pos)).Center);

            void Try(Vec3d at)
            {
                double d = (at - pos).Length;
                if (d >= bestD || where?.Invoke(at) == false || !ok(c) || ContainerRules.KindOf(_world.GetBlock(c.Pos)) != c.Kind) return;
                best = (c, at);
                bestD = d;
            }
        }
        return best;
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: was in diesem Behälter liegt; null, wenn dort keiner ist.</summary>
    public ItemStack[]? ContentForTest(BlockPos pos)
    {
        ItemStack[]? result = null;
        RunOnTick(() => result = _containers.TryGetValue(pos, out var c) ? c.Slots.ToArray() : null);
        return result;
    }

    // ---------------- Rechtsklick ----------------

    /// <summary>Aus <see cref="FurnishPack.UseBlock"/>.</summary>
    internal bool FurnishUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        if (FurnishIds.IsWritten(block) && (sneak || FurnishIds.IsPlaque(block)))
        {
            if (ContainerAt(pos) is { } written) s.Conn.Send(new SignTextMsg(pos, written.Text, Edit: true));
            return true;
        }
        if (FurnishIds.IsDummy(block)) return UseDummy(s, pos, block);
        return FurnishIds.IsGomoku(block) && UseGomoku(s, pos, sneak);
    }

    private bool UseDummy(PlayerSession s, BlockPos pos, ushort block)
    {
        bool top = FurnishIds.IsDummyTop(block);
        if (top) pos = pos.Offset(0, -1, 0);
        if (ContainerAt(pos) is not { Kind: ContainerKind.Dummy } c) return true;
        var part = FurnishIds.PartOf(_world.GetBlock(pos));
        var held = s.Inventory.SelectedStack;
        int slot = held.IsEmpty ? Dummies.Aimed(part, c.Slots, s.UseSpot.Y + 0.5 + (top ? 16 : 0)) : Dummies.SlotFor(part, held.Id);
        if (slot < 0)
        {
            if (!held.IsEmpty)
                Reply(s, ArmorRules.SlotOf(held.Id) < 0 ? "Die Puppe trägt nur Kleidung und Rüstung."
                    : $"Das gehört nicht an diese Puppe ({ArmorRules.SlotName(ArmorRules.SlotOf(held.Id))}).");
            return true;
        }
        var old = c.Slots[slot];
        if (held.IsEmpty)
        {
            c.Slots[slot] = ItemStack.Empty;
            s.Inventory.SetSlot(s.Inventory.Selected, old);
        }
        else
        {
            c.Slots[slot] = held.WithCount(1);
            s.Inventory.SetSlot(s.Inventory.Selected, held.Count > 1 ? held.WithCount(held.Count - 1) : old);
            if (held.Count > 1 && !old.IsEmpty) GiveOrDrop(s, old, pos.Center, send: false);
        }
        SendInventory(s);
        UpdateViewers(c);
        EmitPut(held.IsEmpty ? old.Id : held.Id, pos.Center, taken: held.IsEmpty);
        return true;
    }

    /// <summary>Was an der Puppe zu sehen ist: ihre vierzehn Felder, dahinter alle Teile der Rüstung (die Figur wird aus ihnen gezeichnet).</summary>
    private ItemStack[] DummyDisplay(BlockContainer c) =>
        c.IsEmpty ? [] : [.. c.Slots, .. ArmorRules.Parts([.. c.Slots.Take(ArmorRules.ArmorSlots)], _armorBook).Where(p => !p.IsEmpty)];

    /// <summary>Stein setzen oder nehmen; mit Umschalt und leerer Hand das Brett abräumen. Wer am Zug ist, machen die Spieler unter sich aus.</summary>
    private bool UseGomoku(PlayerSession s, BlockPos pos, bool sneak)
    {
        if (ContainerAt(pos) is not { Kind: ContainerKind.Gomoku } c) return true;
        var held = s.Inventory.SelectedStack;
        if (sneak)
        {
            if (!held.IsEmpty) return false;
            var stones = c.Slots.Where(x => !x.IsEmpty).GroupBy(x => x.Id).Select(g => new ItemStack(g.Key, g.Count())).ToList();
            if (stones.Count == 0) return true;
            Array.Fill(c.Slots, ItemStack.Empty);
            foreach (var pile in stones) // mehr als ein Stapel geht auf mehrmals ins Gepäck
                for (int left = pile.Count, most = ItemRegistry.MaxStack(pile.Id); left > 0; left -= most) GiveOrDrop(s, pile.WithCount(System.Math.Min(left, most)), pos.Center, send: false);
            SendInventory(s);
            UpdateViewers(c);
            EmitPut(stones[0].Id, pos.Center, taken: true);
            return true;
        }
        int point = Gomoku.PointOf(s.UseSpot);
        if (point < 0) return true;
        if (held.IsEmpty)
        {
            var stone = c.Slots[point];
            if (stone.IsEmpty) return true;
            c.Slots[point] = ItemStack.Empty;
            s.Inventory.SetSlot(s.Inventory.Selected, stone);
            EmitPut(stone.Id, pos.Center, taken: true);
        }
        else
        {
            if (!FurnishIds.IsStone(held.Id))
            {
                Reply(s, "Auf das Brett kommen nur Spielsteine.");
                return true;
            }
            if (!c.Slots[point].IsEmpty) return true;
            bool over = Gomoku.Winner(c.Slots) != 0;
            c.Slots[point] = new ItemStack(held.Id, 1);
            s.Inventory.Take(s.Inventory.Selected, 1);
            EmitPut(held.Id, pos.Center);
            if (!over && Gomoku.Winner(c.Slots) is var won and not 0)
                foreach (var near in _players.Values.Where(p => (p.Position - pos.Center).Length < 8)) Reply(near, $"Fünf in einer Reihe: {ItemRegistry.Get(won).Name} gewinnt.");
        }
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }
}
