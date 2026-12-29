using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Chests (11) am Server: große Truhe (zwei Blöcke), Kiste (eine Sorte, Schild), Formenständer (Gussformen und Schilde) und Krug (Flüssigkeit).
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Setzen und Abbauen ----------------

    /// <summary>Kennung beim Setzen der großen Truhe und des Formenständers; null mit <paramref name="refusal"/>, wenn kein Platz ist.</summary>
    private ushort? StowagePlaceFor(BlockPos pos, ushort item, int look, byte face, out string refusal)
    {
        if (Stowage.IsLargeChest(item))
        {
            refusal = "Die große Truhe braucht zwei freie Blöcke nebeneinander.";
            foreach (bool right in (bool[])[false, true]) // erst als linke Hälfte, sonst als rechte
            {
                ushort half = Stowage.LargeBlock(look, right);
                if (SteamFree(Stowage.OtherHalf(pos, half))) return half;
            }
            return null;
        }
        // Formenständer: an die angeklickte Wand, sonst an die Wand in Blickrichtung
        refusal = "Der Formenständer braucht eine Wand.";
        int facing = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => look };
        ushort rack = (ushort)(Stowage.MoldRack + facing);
        return HoldsRack(Stowage.Wall(pos, rack), rack) ? rack : null;
    }

    /// <summary>Trägt der Block an <paramref name="wall"/> diesen Ständer?</summary>
    private bool HoldsRack(BlockPos wall, ushort rack)
    {
        ushort id = _world.GetBlock(wall);
        byte toRack = Stowage.Facing(rack) switch { 0 => 4, 1 => 1, 2 => 5, _ => 0 };
        return BlockRegistry.IsOpaque(id) || Shapes.FaceFull(id, toRack) || ChiseledSideHolds(wall, Stowage.Facing(rack));
    }

    /// <summary>Der Block steht; die andere Hälfte dazu.</summary>
    private void StowagePlaced(BlockPos pos, ushort id)
    {
        if (!Stowage.IsLargeChest(id)) return;
        SetSteamBlock(Stowage.OtherHalf(pos, id), Stowage.LargeBlock(Stowage.Facing(id), right: !Stowage.IsRight(id)));
        ContainerAt(pos); // gleich anlegen
    }

    /// <summary>Die Kiste aus dem Gepäck behält ihr Schild.</summary>
    private void StowageLabel(BlockPos pos, ItemStack from)
    {
        if (from.Data != 0 && Stowage.IsCrate(_world.GetBlock(pos)) && ContainerAt(pos) is { Kind: ContainerKind.Crate } crate) crate.Setting2 = from.Data;
    }

    private int StowageLabelAt(BlockPos pos, ushort block) => Stowage.IsCrate(block) && ContainerAt(pos) is { Kind: ContainerKind.Crate } crate ? crate.Setting2 : 0;

    private static ItemStack StowageDrop(ItemStack drop, int label) => label != 0 && Stowage.IsCrate(drop.Id) ? drop with { Data = label } : drop;

    /// <summary>Nach jedem Entfernen (auch Feuer): die andere Hälfte der Truhe geht mit, und Ständer an dieser Wand fallen herunter.</summary>
    private void StowageRemoved(BlockPos pos, ushort removed)
    {
        if (Stowage.IsLargeChest(removed))
        {
            var other = Stowage.OtherHalf(pos, removed);
            if (Stowage.IsPair(removed, _world.GetBlock(other))) SetSteamBlock(other, BlockIds.Air);
            DropContainerContents(Stowage.MainHalf(pos, removed));
        }
        for (int facing = 0; facing < 4; facing++)
        {
            var (x, z) = Facings.Dir(facing);
            var at = pos.Offset(-x, 0, -z);
            ushort id = _world.GetBlock(at);
            if (!Stowage.IsRack(id) || Stowage.Facing(id) != facing || HoldsRack(pos, id)) continue;
            SetSteamBlock(at, BlockIds.Air);
            DropContainerContents(at);
            DropFromBlock(at, new ItemStack(Stowage.MoldRack, 1));
        }
    }

    // ---------------- Herstellen ----------------

    /// <summary>Deckel der Kiste auf und zu (im Raster, wie in Vintage Story): Das Schild bleibt.</summary>
    private static ItemStack StowageCrafted(Recipe recipe, ItemStack[] grid)
    {
        if (WoodRecipes.Base(recipe.Id) is ChestsPack.OpenCrateRecipe or ChestsPack.CloseCrateRecipe && grid.FirstOrDefault(x => !x.IsEmpty && Stowage.IsCrate(x.Id)) is { IsEmpty: false } old)
            return recipe.Output with { Data = old.Data };
        return recipe.Output;
    }

    // ---------------- Rechtsklick ----------------

    /// <summary>Aus <see cref="ChestsPack.UseBlock"/>.</summary>
    internal bool StowageUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        if (Stowage.IsCrate(block)) return UseCrate(s, pos, block, sneak);
        if (Stowage.IsRack(block)) return UseMoldRack(s, pos, block);
        return Stowage.IsJug(s.Inventory.SelectedStack.Id) && !sneak && UseJug(s, pos, block);
    }

    /// <summary>Krug am Fass oder am Wasser: wie ein Eimer, aber drei Liter.</summary>
    private bool UseJug(PlayerSession s, BlockPos pos, ushort block)
    {
        if (block != BlockIds.Barrel && BlockRegistry.Get(block).Interactable) return false; // Truhe und Co. öffnen
        var jug = s.Inventory.SelectedStack;
        return UseBucket(s, pos, block, Stowage.AsBucket(jug), Stowage.JugLiters, bucket => Clays.Like(jug, Stowage.FromBucket(bucket)));
    }

    /// <summary>
    /// Rechtsklick öffnet das Fenster wie bei der Truhe. Mit Umschalt: ein Stück hineinlegen (mit Strg den ganzen Stapel), mit leerer Hand eines nehmen
    /// (mit Strg einen Stapel). Holzkohle von vorn auf das Schild zeichnet die Sorte.
    /// </summary>
    private bool UseCrate(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        if (!sneak) return false;
        if (ContainerAt(pos) is not { Kind: ContainerKind.Crate } c) return true;
        var held = s.Inventory.SelectedStack;
        if (held.Id == ItemIds.Charcoal && c.Setting2 != 0 && s.UseFace == Stowage.FrontFace(block)) DrawLabel(s, c);
        else if (held.IsEmpty) TakeFromCrate(s, c);
        else PutIntoCrate(s, c, held);
        return true;
    }

    private void DrawLabel(PlayerSession s, BlockContainer c)
    {
        int first = Array.FindIndex(c.Slots, x => !x.IsEmpty);
        if (first < 0)
        {
            Reply(s, "Auf eine leere Kiste lässt sich nichts zeichnen.");
            return;
        }
        int label = Stowage.Drawn(c.Slots[first].Id);
        if (c.Setting2 == label) return;
        c.Setting2 = label;
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        UpdateViewers(c);
        EmitSound(Sound.MapScribble, c.Pos.Center, 0.7f, 0.9f);
    }

    private void PutIntoCrate(PlayerSession s, BlockContainer c, ItemStack held)
    {
        if (RefusesHot(s, c, held)) return;
        var part = held.WithCount(s.UseMany ? held.Count : 1);
        var rest = c.Insert(part);
        int moved = part.Count - (rest.IsEmpty ? 0 : rest.Count);
        if (moved == 0)
        {
            var there = c.Slots.FirstOrDefault(x => !x.IsEmpty);
            Reply(s, !there.IsEmpty && (there.Id != held.Id || there.Extra != held.Extra || there.Hue != held.Hue) ? $"In der Kiste liegt schon {Clays.Named(there, ItemRegistry.Get(there.Id).Name)}."
                : there.IsEmpty ? "Das geht nicht in die Kiste." : "Die Kiste ist voll.");
            return;
        }
        s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - moved));
        SendInventory(s);
        UpdateViewers(c);
        EmitPut(held.Id, c.Pos.Center);
    }

    private void TakeFromCrate(PlayerSession s, BlockContainer c)
    {
        int last = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
        if (last < 0)
        {
            Reply(s, "Die Kiste ist leer.");
            return;
        }
        var sample = c.Slots[last];
        var taken = c.Take(sample.Id, s.UseMany ? ItemRegistry.MaxStack(sample.Id) : 1, extra: sample.Extra, hue: sample.Hue);
        if (taken.IsEmpty) return;
        if (s.Inventory.SelectedStack.IsEmpty) s.Inventory.SetSlot(s.Inventory.Selected, taken);
        else GiveOrDrop(s, taken, c.Pos.Center, send: false);
        SendInventory(s);
        UpdateViewers(c);
        EmitPut(taken.Id, c.Pos.Center, taken: true);
    }

    /// <summary>Mit einer Form oder einem Schild: auf den angeschauten Platz (sonst den nächsten freien). Mit leerer Hand: abnehmen.</summary>
    private bool UseMoldRack(PlayerSession s, BlockPos pos, ushort block)
    {
        if (ContainerAt(pos) is not { Kind: ContainerKind.MoldRack } c) return true;
        var held = s.Inventory.SelectedStack;
        int aim = Stowage.RackSlot(block, s.UseSpot);
        if (held.IsEmpty)
        {
            int from = !c.Slots[aim].IsEmpty ? aim : Array.FindIndex(c.Slots, x => !x.IsEmpty);
            if (from < 0) return true;
            var taken = c.Slots[from];
            c.Slots[from] = ItemStack.Empty;
            s.Inventory.SetSlot(s.Inventory.Selected, taken);
            EmitPut(taken.Id, pos.Center, taken: true);
        }
        else if (Stowage.GoesInRack(held.Id))
        {
            int to = c.Slots[aim].IsEmpty ? aim : Array.FindIndex(c.Slots, x => x.IsEmpty);
            if (to < 0)
            {
                Reply(s, "Der Formenständer ist voll.");
                return true;
            }
            c.Slots[to] = held.WithCount(1);
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
            EmitPut(held.Id, pos.Center);
        }
        else
        {
            Reply(s, "In den Formenständer passen Gussformen und Schilde.");
            return true;
        }
        SendInventory(s);
        return true;
    }

    // ---------------- Anzeige ----------------

    /// <summary>
    /// Kiste: die Sorte (offen mit der Füllhöhe 1–8 als Stückzahl), dazu das Schild (Data 1 = leer). Formenständer: seine Plätze.
    /// </summary>
    private ItemStack[] StowageDisplay(BlockContainer c)
    {
        if (c.Kind == ContainerKind.MoldRack) return c.IsEmpty ? [] : (ItemStack[])c.Slots.Clone();
        var content = ItemStack.Empty; // zu: nur die Sorte (Anzahl CrateClosed), damit man mit Umschalt auch an die Kiste bauen kann
        if (c.Slots.FirstOrDefault(x => !x.IsEmpty) is { IsEmpty: false } sample)
        {
            double full = c.Slots.Sum(x => (double)x.Count) / (c.Slots.Length * ItemRegistry.MaxStack(sample.Id));
            content = new ItemStack(sample.Id, Stowage.IsCrateOpen(_world.GetBlock(c.Pos)) ? System.Math.Clamp((int)System.Math.Ceiling(full * 8), 1, 8) : Stowage.CrateClosed);
        }
        var label = ItemStack.Empty;
        if (c.Setting2 != 0)
        {
            ushort symbol = Stowage.Symbol(c.Setting2);
            label = symbol == 0 ? new ItemStack(ItemIds.Linen, 1, 1) : new ItemStack(symbol, 1);
        }
        return content.IsEmpty && label.IsEmpty ? [] : [content, label];
    }
}
