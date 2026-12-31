using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Inventarfenster: Felder anklicken, im 3×3-Raster herstellen, Rezepte einlegen. Alles prüft der Server.</summary>
public sealed partial class GameServer
{
    private void HandleClick(PlayerSession s, ClickSlotMsg m)
    {
        if (s.Dead) return;
        var worn = System.Array.ConvertAll(s.Armor, a => a.Id);
        if (m.Area == SlotArea.Inventory && IsStale(s, m.Slot, m.Layout)) { SendInventory(s); return; } // GameServer.Bags.cs
        if (m.Area == SlotArea.Container || SideWindows.Of(m.Area) >= 0) s.LastWindow = m.Area;
        if (m.Button == SlotButton.Quick) s.LastQuick = (m.Area, m.Slot, StackAt(s, m.Area, m.Slot)); // für Umschalt und Doppelklick
        bool made = m.Button > SlotButton.Quick ? ExtraClick(s, m.Area, m.Slot, m.Button) : ClickArea(s, m.Area, m.Slot, m.Button); // GameServer.Mouse.cs
        // Handwerken und Anziehen hören auch die anderen; ein ganzer Stapel klingt einmal
        var chest = s.Position + new Vec3d(0, 1.1, 0);
        if (made) EmitSound(Sound.CraftWork, chest);
        for (int i = 0; i < worn.Length; i++)
        {
            if (s.Armor[i].Id == worn[i]) continue;
            EmitSound(HandlingNoise.Worn(s.Armor[i].IsEmpty ? worn[i] : s.Armor[i].Id), chest, 1, s.Armor[i].IsEmpty ? 0.9f : 1);
            break;
        }
        SendInventory(s);
    }

    /// <summary>Links-, Rechts- oder Umschalt-Klick auf ein Feld. Wahr, wenn dabei etwas hergestellt wurde.</summary>
    private bool ClickArea(PlayerSession s, SlotArea area, int slot, int button)
    {
        bool right = button == SlotButton.Half, quick = button == SlotButton.Quick, made = false;
        if (button == SlotButton.Take && TryMend(s, area, slot)) return true; // Content/Clothing
        switch (area)
        {
            case SlotArea.Inventory when slot < s.Inventory.Size:
                if (quick && QuickMoveIntoContainer(s, slot)) { }
                else if (quick && QuickMoveIntoStorage(s, slot)) { }
                else if (quick) QuickMove(s, slot);
                else if (s.Inventory.IsBagSlot(slot)) ClickBagSlot(s, slot);
                else if (s.Cursor.IsEmpty || s.Inventory.Accepts(slot, s.Cursor)) Inventory.Click(ref s.Inventory.SlotRef(slot), ref s.Cursor, right);
                break;
            case SlotArea.Grid or SlotArea.OffHand when !quick && Bags.IsFilled(s.Cursor): break; // nur in einen Taschenplatz oder auf den Boden
            case SlotArea.Grid when slot < Recipes.GridSize:
                if (quick)
                {
                    int rest = s.Inventory.Add(s.Grid[slot]);
                    s.Grid[slot] = s.Grid[slot].WithCount(rest);
                }
                else Inventory.Click(ref s.Grid[slot], ref s.Cursor, right);
                break;
            case SlotArea.Outside:
                ThrowCursor(s, one: right);
                break;
            case SlotArea.Armor when slot < s.Armor.Length:
                if (right && slot == World.Outfit.HeadlampSlot && s.Cursor.IsEmpty) ToggleHeadlamp(s); // Rechtsklick schaltet die Stirnlampe
                else ClickArmor(s, slot, quick);
                break;
            case SlotArea.OffHand:
                if (quick)
                {
                    if (!s.OffHand.IsEmpty) s.OffHand = s.OffHand.WithCount(s.Inventory.Add(s.OffHand));
                }
                else Inventory.Click(ref s.OffHand, ref s.Cursor, right);
                break;
            case SlotArea.Output:
                if (quick)
                {
                    for (int i = 0; i < 64 && CraftInto(s, toInventory: true); i++) made = true;
                }
                else made = CraftInto(s, toInventory: false);
                break;
            default:
                if (WindowOf(s, area) is { } c) ClickContainer(s, c, slot, button);
                break;
        }
        return made;
    }

    /// <summary>
    /// Ziehen mit gedrückter Maustaste über mehrere Felder: der Stapel am Mauszeiger wird verteilt,
    /// links gleichmäßig (Rest bleibt am Zeiger), rechts je ein Stück. Felder mit anderem Inhalt werden übersprungen.
    /// </summary>
    private void HandleSpread(PlayerSession s, SpreadSlotsMsg m)
    {
        var held = s.Cursor;
        if (!s.Dead && !held.IsEmpty && !m.Slots.Any(t => t.Area == SlotArea.Inventory && IsStale(s, t.Slot, m.Layout)))
        {
            var targets = m.Slots.Distinct().Where(t => CanSpreadInto(s, t.Area, t.Slot, held)).ToList();
            if (targets.Count > 0)
            {
                int left = held.Count;
                int per = m.OneEach ? 1 : System.Math.Max(1, held.Count / targets.Count);
                foreach (var (area, slot) in targets)
                {
                    if (left <= 0) break;
                    int give = System.Math.Min(per, left);
                    left -= give;
                    s.Cursor = held.WithCount(give);
                    switch (area)
                    {
                        case SlotArea.Inventory: Inventory.Click(ref s.Inventory.SlotRef(slot), ref s.Cursor, false); break;
                        case SlotArea.Grid: Inventory.Click(ref s.Grid[slot], ref s.Cursor, false); break;
                        default: if (WindowOf(s, area) is { } c) ClickContainer(s, c, slot, SlotButton.Take); break;
                    }
                    left += s.Cursor.Count; // was nicht passte, bleibt am Zeiger
                }
                s.Cursor = held.WithCount(left);
            }
        }
        SendInventory(s);
    }

    /// <summary>Darf beim Verteilen etwas in dieses Feld (leer oder gleiche Sorte mit Platz)?</summary>
    private bool CanSpreadInto(PlayerSession s, SlotArea area, int slot, ItemStack held)
    {
        if (Bags.IsFilled(held)) return false;
        ItemStack target;
        int limit = ItemRegistry.MaxStack(held.Id);
        switch (area)
        {
            case SlotArea.Inventory when slot < s.Inventory.Size && !s.Inventory.IsBagSlot(slot) && s.Inventory.Accepts(slot, held):
                target = s.Inventory[slot];
                break;
            case SlotArea.Grid when slot < Recipes.GridSize:
                target = s.Grid[slot];
                break;
            case not (SlotArea.Inventory or SlotArea.Grid) when WindowOf(s, area) is { } c && slot < c.Slots.Length:
                if (c.Kind == ContainerKind.PitKiln && c.Lit || !c.AcceptsHere(slot, held)) return false;
                target = c.Slots[slot];
                limit = System.Math.Min(limit, c.LimitOf(slot, held.Id));
                break;
            default:
                return false;
        }
        return target.IsEmpty || target.SameKind(held) && target.Count < limit;
    }

    /// <summary>Klick auf ein Rüstungsfeld: nur passende Teile hinein; Umschalt+Klick zieht es aus.</summary>
    private static void ClickArmor(PlayerSession s, int slot, bool quick)
    {
        ref var a = ref s.Armor[slot];
        if (quick)
        {
            if (!a.IsEmpty && s.Inventory.Add(a) == 0) a = ItemStack.Empty;
            return;
        }
        if (!s.Cursor.IsEmpty && (!ArmorRules.Fits(slot, s.Cursor.Id) || s.Cursor.Count != 1)) return;
        (a, s.Cursor) = (s.Cursor, a);
    }

    /// <summary>Umschalt+Klick: Rüstung anziehen, sonst zwischen Schnellleiste und Taschen verschieben. Eine leere Tasche verlässt so ihren Platz, eine volle nicht.</summary>
    private static void QuickMove(PlayerSession s, int slot)
    {
        var stack = s.Inventory[slot];
        if (stack.IsEmpty) return;
        if (s.Inventory.IsBagSlot(slot))
        {
            if (!Bags.IsFilled(stack) && s.Inventory.Take(slot, 1) is var bag && s.Inventory.Add(bag) > 0) s.Inventory.SwapBag(slot, bag);
            return;
        }
        if (ArmorRules.SlotOf(stack.Id) is var armorSlot && armorSlot >= 0 && s.Armor[armorSlot].IsEmpty)
        {
            s.Armor[armorSlot] = stack;
            s.Inventory.SetSlot(slot, ItemStack.Empty);
            return;
        }
        if (ItemRegistry.Shield(stack.Id) is not null && s.OffHand.IsEmpty) // ein Schild in die freie Nebenhand
        {
            s.OffHand = stack;
            s.Inventory.SetSlot(slot, ItemStack.Empty);
            return;
        }
        bool fromHotbar = slot < Inventory.HotbarSize;
        int rest = fromHotbar
            ? s.Inventory.Add(stack, Inventory.FirstContent, s.Inventory.Size, skip: slot)
            : s.Inventory.Add(stack, 0, Inventory.HotbarSize, skip: slot);
        s.Inventory.SetSlot(slot, stack.WithCount(rest));
    }

    /// <summary>Einmal herstellen: das Ergebnis an den Mauszeiger oder ins Inventar. Falsch, wenn nichts ging.</summary>
    private bool CraftInto(PlayerSession s, bool toInventory)
    {
        var recipe = Recipes.Match(s.Grid, out _, out int[] take);
        if (recipe is null) return false;
        var output = Content.Wardrobe.Crafted(Clays.Crafted(ForageCrafted(StowageCrafted(recipe, s.Grid), s.Grid), s.Grid), s.Grid); // Paket Chests: die Kiste behält ihr Schild; Paket Forage: der Käse sein Alter
        if (toInventory)
        {
            if (!s.Inventory.CanFit(output)) return false;
            s.Inventory.Add(output);
        }
        else if (s.Cursor.IsEmpty) s.Cursor = output;
        else if (s.Cursor.SameKind(output) && s.Cursor.Count + output.Count <= ItemRegistry.MaxStack(output.Id))
            s.Cursor = s.Cursor.WithCount(s.Cursor.Count + output.Count) with { Data = output.Data == 0 ? s.Cursor.Data : Farming.MergedData(s.Cursor, output) };
        else return false;
        if (Recipes.Get((ushort)recipe.Id) is not null) s.LastRecipe = (ushort)recipe.Id; // für die Taste R
        CountMade(s, output); // GameServer.Record.cs

        var before = s.Grid.Select(g => g.Id).ToArray();
        for (int i = 0; i < s.Grid.Length; i++)
        {
            if (s.Grid[i].IsEmpty) continue;
            if (take[i] > 0) ReturnLoadedBolts(s, s.Grid[i]);
            if (take[i] > 0 && HiveItems.Leftover(recipe, s.Grid[i]) is { IsEmpty: false } frame) GiveOrDrop(s, frame, s.Position + new Vec3d(0, 1, 0), send: false);
            if (take[i] > 0 && Wrapping.Leftover(recipe, s.Grid[i]) is { IsEmpty: false } cloth) GiveOrDrop(s, cloth, s.Position + new Vec3d(0, 1, 0), send: false);
            if (take[i] == 0 && recipe.Tools.Length > 0)
            {
                // Das Werkzeug bleibt liegen und nutzt sich ab
                s.Grid[i] = WornBy(s, s.Grid[i]);
                before[i] = 0;
                continue;
            }
            if (take[i] > 0 && IceCream.Remainder(s.Grid[i]) is { IsEmpty: false } bucket) // vom Eimer Milch oder Wasser wird nur etwas gebraucht
            {
                s.Grid[i] = bucket;
                before[i] = 0;
                continue;
            }
            int left = s.Grid[i].Count - take[i];
            s.Grid[i] = left <= 0 ? ItemStack.Empty : s.Grid[i].WithCount(left);
        }
        RefillGrid(s, before);
        return true;
    }

    /// <summary>Wird eine geladene Armbrust oder Büchse als Zutat verbraucht, kommen Bolzen, Kugel und Pulver zurück (ins Inventar oder vor die Füße).</summary>
    private void ReturnLoadedBolts(PlayerSession s, ItemStack used)
    {
        if (!Hunting.IsCrossbow(used.Id)) return;
        foreach (var load in Muzzle.Unloaded(used)) GiveOrDrop(s, load, s.Position + new Vec3d(0, 1, 0), send: false);
    }

    private void HandleFillRecipe(PlayerSession s, ushort recipeId, bool many = false)
    {
        if (s.Dead || Recipes.Get(recipeId) is not { } recipe) return;
        ReturnGrid(s);
        if (many && FillMany(s, recipe)) { } // GameServer.Comfort.cs
        else if (FillRecipeFromStorage(s, recipe)) { }
        else if (Recipes.CanMake(recipe, s.Inventory))
        {
            for (int i = 0; i < recipe.Inputs.Length; i++)
                s.Grid[recipe.SlotOf(i)] = Recipes.TakeFor(s.Inventory, recipe.Inputs[i], recipe.Amount(i), recipe.Strict(recipe.Inputs[i]));
            if (Recipes.ToolsIn(recipe, s.Inventory) is { } tools)
                for (int k = 0; k < tools.Length; k++) s.Grid[recipe.ToolCellOf(k)] = s.Inventory.Take(tools[k], 1);
        }
        if (s.Grid.Any(x => !x.IsEmpty)) s.LastRecipe = recipeId;
        SendInventory(s);
    }

    private void HandleCloseInventory(PlayerSession s)
    {
        s.OpenContainer = null;
        s.OpenLoot = null;
        System.Array.Clear(s.Sides);
        s.LastWindow = SlotArea.Container;
        s.OpenTerminal = null;
        s.LastTerminal = null;
        s.Crafting = new();
        ReturnGrid(s);
        ReturnCursor(s);
        SendInventory(s);
        s.Conn.Send(new InventoryClosedMsg());
    }

    /// <summary>Raster leeren: zurück ins Inventar, was nicht passt, fällt vor die Füße.</summary>
    private void ReturnGrid(PlayerSession s)
    {
        for (int i = 0; i < s.Grid.Length; i++)
        {
            if (s.Grid[i].IsEmpty) continue;
            GiveOrDrop(s, s.Grid[i], s.Position + new Vec3d(0, 1, 0), send: false);
            s.Grid[i] = ItemStack.Empty;
        }
    }

    private void ReturnCursor(PlayerSession s)
    {
        if (s.Cursor.IsEmpty) return;
        if (!s.Inventory.TryEquip(s.Cursor)) GiveOrDrop(s, s.Cursor, s.Position + new Vec3d(0, 1, 0), send: false); // eine Tasche zurück in einen Platz
        s.Cursor = ItemStack.Empty;
    }

    // ---------------- Setzlinge ----------------

    /// <summary>Lässt an der Stelle eines Setzlings einen Baum seiner Art wachsen, wenn Platz ist (<see cref="Trees.Planted"/>). In niemanden hinein.</summary>
    private bool GrowTree(BlockPos pos)
    {
        var tree = Trees.Planted(_world, pos, (ulong)_rng.NextInt64(), p => _players.Values.Any(s => !Spectating(s) && PlayerBody.Intersects(s.Position, p)),
            TreeSeeds.KindOf(_world.GetBlock(pos)) ?? TreeKind.Oak);
        if (tree is null) return false;
        foreach (var (p, id) in tree) SetPlant(p, id);
        return true;
    }
}
