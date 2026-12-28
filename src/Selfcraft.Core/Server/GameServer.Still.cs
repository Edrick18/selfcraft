using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Getränke, Teil 4: die Destille. Sie steht auf einer Feuerstelle und hat kein Fenster: ein Eimer Bier kommt in den Kessel, ein Eimer
/// Wasser ins Kühlfass, mit dem Tonbecher oder einem leeren Eimer schöpft man den Wodka. Sie brennt, solange das Feuer darunter brennt.
/// </summary>
public sealed partial class GameServer
{
    private bool UseStill(PlayerSession s, BlockPos pos, ushort block)
    {
        if (ContainerRules.KindOf(block) != ContainerKind.Still) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty) return Reply(s, StillText(c));
        ushort carried = Barrels.LiquidIn(held.Id);
        if (carried != 0)
        {
            int slot = carried == ItemIds.BeerLiquid ? Distilling.KettleSlot : carried == ItemIds.WaterLiquid ? Distilling.CoolSlot : -1;
            if (slot < 0) return Reply(s, "In den Kessel kommt nur Bier, ins Kühlfass Wasser.");
            int max = slot == Distilling.KettleSlot ? Distilling.KettleLiters : Distilling.CoolLiters;
            int pour = System.Math.Min(System.Math.Min(LitersPerClick(s), Barrels.LitersIn(held)), max - c.Slots[slot].Count);
            if (pour <= 0) return Reply(s, slot == Distilling.KettleSlot ? "Der Kessel ist voll." : "Das Kühlfass ist voll.");
            c.Slots[slot] = carried == ItemIds.BeerLiquid ? Barrels.Filled(c.Slots[slot], held, pour) : new ItemStack(carried, c.Slots[slot].Count + pour);
            s.Inventory.SetSlot(s.Inventory.Selected, Barrels.Left(held, Barrels.LitersIn(held) - pour));
            EmitSound(Sound.Pour, pos.Center);
        }
        else if (held.Id == ItemIds.Bucket)
        {
            // leerer Eimer: erst den Wodka, dann das Bier aus dem Kessel zurück, zuletzt das Kühlwasser
            int slot = !c.Slots[Distilling.SpiritSlot].IsEmpty ? Distilling.SpiritSlot : !c.Slots[Distilling.KettleSlot].IsEmpty ? Distilling.KettleSlot
                : !c.Slots[Distilling.CoolSlot].IsEmpty ? Distilling.CoolSlot : -1;
            if (slot < 0) return Reply(s, "Die Destille ist leer.");
            var tank = c.Slots[slot];
            int take = System.Math.Min(LitersPerClick(s), tank.Count);
            c.Slots[slot] = tank.Count > take ? tank.WithCount(tank.Count - take) : ItemStack.Empty;
            SwapOneHeld(s, Barrels.Drawn(tank, take));
            EmitSound(Sound.Pour, pos.Center);
        }
        else if (held.Id == ItemIds.Cup)
        {
            var spirit = c.Slots[Distilling.SpiritSlot];
            if (spirit.IsEmpty) return Reply(s, "In der Vorlage ist noch kein Wodka.");
            c.Slots[Distilling.SpiritSlot] = spirit.Count > 1 ? spirit.WithCount(spirit.Count - 1) : ItemStack.Empty;
            FillCup(s, Drinks.ByLiquid(ItemIds.VodkaLiquid)!);
        }
        else return false;
        SendInventory(s);
        s.Conn.Send(new ChatMsg(ChatKind.Reply, StillText(c)));
        return true;
    }

    private bool FireUnder(BlockPos pos) => _world.GetBlock(pos.Offset(0, -1, 0)) == BlockIds.CampfireLit;

    private string StillText(BlockContainer c)
    {
        var kettle = c.Slots[Distilling.KettleSlot];
        var cool = c.Slots[Distilling.CoolSlot];
        var spirit = c.Slots[Distilling.SpiritSlot];
        string state = $"Destille: Kessel {kettle.Count} l Bier · Kühlfass {cool.Count} l Wasser · Vorlage {spirit.Count} l Wodka.";
        if (spirit.Count >= Distilling.SpiritLiters) return state + " Die Vorlage ist voll.";
        if (kettle.IsEmpty) return state + " Wartet: kein Bier.";
        int need = Distilling.LitersToNext(c.Progress, !cool.IsEmpty);
        string water = cool.IsEmpty ? " Kein Kühlwasser." : "";
        if (kettle.Count < need) return state + $" Für den nächsten Liter Wodka fehlen {need - kettle.Count} l Bier.{water}";
        if (!FireUnder(c.Pos)) return state + " Die Feuerstelle darunter brennt nicht." + water;
        int seconds = System.Math.Max(1, (int)System.Math.Ceiling(need * Distilling.SecondsPerLiter - c.Timer));
        return state + $" Nächster Liter Wodka in {seconds / 60}:{seconds % 60:00} Minuten.{water}";
    }

    /// <summary>Solange das Feuer brennt, läuft alle <see cref="Distilling.SecondsPerLiter"/> Sekunden ein Liter aus dem Kessel durch.</summary>
    private bool TickStill(BlockContainer c, double dt)
    {
        var kettle = c.Slots[Distilling.KettleSlot];
        var spirit = c.Slots[Distilling.SpiritSlot];
        bool boiling = !kettle.IsEmpty && spirit.Count < Distilling.SpiritLiters && FireUnder(c.Pos);
        ushort state = boiling ? BlockIds.StillBoiling : BlockIds.Still;
        bool changed = false;
        if (Facings.Base(_world.GetBlock(c.Pos)) != state)
        {
            SetContainerBlock(c, state);
            changed = true;
        }
        if (!boiling) return changed;
        c.Timer += dt;
        if (c.Timer < Distilling.SecondsPerLiter) return changed;
        c.Timer -= Distilling.SecondsPerLiter;
        c.Slots[Distilling.KettleSlot] = kettle.Count > 1 ? kettle.WithCount(kettle.Count - 1) : ItemStack.Empty;
        var cool = c.Slots[Distilling.CoolSlot];
        c.Progress += Distilling.Share(!cool.IsEmpty);
        if (c.Progress >= Distilling.BeerPerSpirit - 1e-9)
        {
            c.Progress = System.Math.Max(0, c.Progress - Distilling.BeerPerSpirit);
            c.Slots[Distilling.SpiritSlot] = new ItemStack(ItemIds.VodkaLiquid, spirit.Count + 1);
            if (!cool.IsEmpty) c.Slots[Distilling.CoolSlot] = cool.Count > 1 ? cool.WithCount(cool.Count - 1) : ItemStack.Empty;
        }
        return true;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Bier im Kessel, Wasser im Kühlfass, Wodka in der Vorlage.</summary>
    public (ItemStack Kettle, ItemStack Cool, ItemStack Spirit)? StillForTest(BlockPos pos)
    {
        (ItemStack, ItemStack, ItemStack)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { Kind: ContainerKind.Still } c)
                result = (c.Slots[Distilling.KettleSlot], c.Slots[Distilling.CoolSlot], c.Slots[Distilling.SpiritSlot]);
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: die Destille so tun lassen, als brenne sie schon so lange (ein Liter je Takt wird abgearbeitet).</summary>
    public void AdvanceStillForTest(BlockPos pos, double seconds) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { Kind: ContainerKind.Still } c) c.Timer += seconds;
    });
}
