using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Getränke, Teil 4: die Destille. Sie steht auf einer Feuerstelle oder einem Kochherd (<see cref="StillStand"/>) und hat kein Fenster: ein Eimer Bier oder Obstwein kommt in den Kessel, ein
/// Eimer Wasser ins Kühlfass, mit dem Tonbecher oder einem leeren Eimer schöpft man den Brand. Sie brennt, solange das Feuer darunter brennt.
/// In Kessel und Vorlage steht immer nur eine Sorte; was aus dem Kessel wird, steht in <see cref="BlockContainer.Setting"/>.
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
            ushort distils = Drinks.ByLiquid(carried)?.Distils ?? 0;
            int slot = distils != 0 ? Distilling.KettleSlot : carried == ItemIds.WaterLiquid ? Distilling.CoolSlot : -1;
            if (slot < 0) return Reply(s, "In den Kessel kommen Bier, Obstwein und Met, ins Kühlfass Wasser.");
            var there = c.Slots[slot];
            if (!there.IsEmpty && there.Id != carried) return Reply(s, $"Im Kessel ist noch {Barrels.LiquidName(there.Id)}.");
            int max = slot == Distilling.KettleSlot ? Distilling.KettleLiters : Distilling.CoolLiters;
            int pour = System.Math.Min(System.Math.Min(LitersPerClick(s), Barrels.LitersIn(held)), max - there.Count);
            if (pour <= 0) return Reply(s, slot == Distilling.KettleSlot ? "Der Kessel ist voll." : "Das Kühlfass ist voll.");
            c.Slots[slot] = slot == Distilling.KettleSlot ? Barrels.Filled(there, held, pour) : new ItemStack(carried, there.Count + pour);
            if (slot == Distilling.KettleSlot) Retarget(c, distils);
            s.Inventory.SetSlot(s.Inventory.Selected, Barrels.Left(held, Barrels.LitersIn(held) - pour));
            EmitSound(Sound.Pour, pos.Center);
        }
        else if (held.Id == ItemIds.Bucket)
        {
            // leerer Eimer: erst den Brand, dann den Kessel zurück, zuletzt das Kühlwasser
            int slot = !c.Slots[Distilling.SpiritSlot].IsEmpty ? Distilling.SpiritSlot : !c.Slots[Distilling.KettleSlot].IsEmpty ? Distilling.KettleSlot
                : !c.Slots[Distilling.CoolSlot].IsEmpty ? Distilling.CoolSlot : -1;
            if (slot < 0) return Reply(s, "Die Destille ist leer.");
            var tank = c.Slots[slot];
            int take = System.Math.Min(LitersPerClick(s), tank.Count);
            c.Slots[slot] = tank.Count > take ? tank.WithCount(tank.Count - take) : ItemStack.Empty;
            SwapOneHeld(s, Barrels.Drawn(tank, take));
            EmitSound(Sound.Pour, pos.Center);
        }
        else if (Content.TinCups.IsEmptyCup(held.Id))
        {
            var spirit = c.Slots[Distilling.SpiritSlot];
            if (spirit.IsEmpty) return Reply(s, "In der Vorlage ist noch nichts.");
            c.Slots[Distilling.SpiritSlot] = spirit.Count > 1 ? spirit.WithCount(spirit.Count - 1) : ItemStack.Empty;
            FillCup(s, Drinks.ByLiquid(spirit.Id)!);
        }
        else return false;
        SendInventory(s);
        s.Conn.Send(new ChatMsg(ChatKind.Reply, StillText(c)));
        return true;
    }

    private bool FireUnder(BlockPos pos) => StillStand.Heats(_world.GetBlock(pos.Offset(0, -1, 0)));

    /// <summary>Was die Destille aus dem Kessel macht; bei leerem Kessel 0.</summary>
    private static ushort SpiritOf(BlockContainer c) => Drinks.ByLiquid(c.Slots[Distilling.KettleSlot].Id)?.Distils ?? 0;

    /// <summary>
    /// Kommt etwas anderes in den Kessel als vorher, zählt der angefangene Liter nicht mehr. Stände von früher haben keine Einstellung,
    /// dort kann nur Bier gewesen sein.
    /// </summary>
    private static void Retarget(BlockContainer c, ushort spirit)
    {
        ushort last = c.Setting == 0 ? ItemIds.VodkaLiquid : (ushort)c.Setting;
        if (spirit != last) (c.Progress, c.Timer) = (0, 0);
        c.Setting = spirit;
    }

    private string StillText(BlockContainer c)
    {
        var kettle = c.Slots[Distilling.KettleSlot];
        var cool = c.Slots[Distilling.CoolSlot];
        var spirit = c.Slots[Distilling.SpiritSlot];
        string inKettle = kettle.IsEmpty ? "Kessel leer" : $"Kessel {kettle.Count} l {Barrels.LiquidName(kettle.Id)}";
        string inJug = spirit.IsEmpty ? "Vorlage leer" : $"Vorlage {spirit.Count} l {Barrels.LiquidName(spirit.Id)}";
        string state = $"Destille: {inKettle} · Kühlfass {cool.Count} l Wasser · {inJug}.";
        if (spirit.Count >= Distilling.SpiritLiters) return state + " Die Vorlage ist voll.";
        if (kettle.IsEmpty) return state + " Wartet: Der Kessel ist leer.";
        ushort target = SpiritOf(c);
        if (!spirit.IsEmpty && spirit.Id != target) return state + " Wartet: Erst die Vorlage leeren.";
        int need = Distilling.LitersToNext(c.Progress, !cool.IsEmpty);
        string name = Barrels.LiquidName(target);
        string water = cool.IsEmpty ? " Kein Kühlwasser." : "";
        if (kettle.Count < need) return state + $" Für den nächsten Liter {name} fehlen {need - kettle.Count} l {Barrels.LiquidName(kettle.Id)}.{water}";
        if (!FireUnder(c.Pos)) return state + (StillStand.IsRange(_world.GetBlock(c.Pos.Offset(0, -1, 0))) ? " Der Herd darunter ist aus." : " Die Feuerstelle darunter brennt nicht.") + water;
        int seconds = System.Math.Max(1, (int)System.Math.Ceiling(need * Distilling.SecondsPerLiter - c.Timer));
        return state + $" Nächster Liter {name} in {seconds / 60}:{seconds % 60:00} Minuten.{water}";
    }

    /// <summary>Solange das Feuer brennt, läuft alle <see cref="Distilling.SecondsPerLiter"/> Sekunden ein Liter aus dem Kessel durch.</summary>
    private bool TickStill(BlockContainer c, double dt)
    {
        var kettle = c.Slots[Distilling.KettleSlot];
        var spirit = c.Slots[Distilling.SpiritSlot];
        ushort target = SpiritOf(c);
        bool boiling = StillWants(c) && FireUnder(c.Pos);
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
            c.Slots[Distilling.SpiritSlot] = new ItemStack(target, spirit.Count + 1);
            if (!cool.IsEmpty) c.Slots[Distilling.CoolSlot] = cool.Count > 1 ? cool.WithCount(cool.Count - 1) : ItemStack.Empty;
        }
        return true;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Kessel, Kühlfass und Vorlage.</summary>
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
