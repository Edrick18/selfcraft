using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Vorrat, Teil Salz: die Siedepfanne. Sie steht auf einer Feuerstelle und hat kein Fenster: Ein Eimer Meerwasser kommt hinein, solange darunter
/// Feuer brennt, siedet es ein, und das Salz am Boden nimmt man mit der Hand heraus.
/// </summary>
public sealed partial class GameServer
{
    private bool UseSaltPan(PlayerSession s, BlockPos pos, ushort block)
    {
        if (ContainerRules.KindOf(block) != ContainerKind.SaltPan) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        var water = c.Slots[Larder.PanWaterSlot];
        var salt = c.Slots[Larder.PanSaltSlot];
        int most = Larder.PanLiters(block);
        if (Barrels.LiquidIn(held.Id) != 0)
        {
            if (!Larder.IsSeaWater(held)) return Reply(s, "In die Siedepfanne gehört Meerwasser, anderes lässt kein Salz zurück.");
            int pour = System.Math.Min(System.Math.Min(LitersPerClick(s), Barrels.LitersIn(held)), most - water.Count);
            if (pour <= 0) return Reply(s, "Die Siedepfanne ist voll.");
            c.Slots[Larder.PanWaterSlot] = new ItemStack(ItemIds.WaterLiquid, water.Count + pour);
            s.Inventory.SetSlot(s.Inventory.Selected, Larder.SeaBucket(Barrels.LitersIn(held) - pour));
            EmitSound(Sound.Pour, pos.Center);
        }
        else if (held.Id == ItemIds.Bucket && !water.IsEmpty)
        {
            int take = System.Math.Min(LitersPerClick(s), water.Count);
            c.Slots[Larder.PanWaterSlot] = water.WithCount(water.Count - take);
            SwapOneHeld(s, Larder.SeaBucket(take));
            EmitSound(Sound.Pour, pos.Center);
        }
        else if ((held.IsEmpty || held.Id == ItemIds.Salt) && !salt.IsEmpty)
        {
            c.Slots[Larder.PanSaltSlot] = ItemStack.Empty;
            GiveOrDrop(s, salt, pos.Center, send: false);
            EmitSound(Sound.SaltScrape, pos.Center);
        }
        else return Reply(s, SaltPanText(c));
        SendInventory(s);
        return true;
    }

    private string SaltPanText(BlockContainer c)
    {
        int water = c.Slots[Larder.PanWaterSlot].Count, salt = c.Slots[Larder.PanSaltSlot].Count;
        if (water == 0) return salt > 0 ? $"Siedepfanne: {salt} Salz." : "Siedepfanne: leer.";
        string state = $"Siedepfanne: {water} l Meerwasser{(salt > 0 ? $", {salt} Salz" : "")}.";
        if (salt >= Larder.PanSaltMost) return state + " Wartet: Das Salz muss heraus.";
        if (!FireUnder(c.Pos)) return state + " Die Feuerstelle darunter brennt nicht.";
        int seconds = System.Math.Max(1, (int)System.Math.Ceiling(water * Larder.BoilSeconds - c.Timer));
        return state + $" Eingekocht in {seconds / 60}:{seconds % 60:00} Minuten.";
    }

    /// <summary>Solange das Feuer brennt, verdampft alle <see cref="Larder.BoilSeconds"/> Sekunden ein Liter und lässt sein Salz zurück.</summary>
    private bool TickSaltPan(BlockContainer c, double dt)
    {
        bool boiling = !c.Slots[Larder.PanWaterSlot].IsEmpty && c.Slots[Larder.PanSaltSlot].Count < Larder.PanSaltMost && FireUnder(c.Pos);
        ushort block = _world.GetBlock(c.Pos);
        bool changed = Modern.IsOn(block) != boiling;
        if (changed) SetContainerBlock(c, Modern.With(block, boiling));
        if (!boiling) return changed;
        c.Timer += dt;
        while (c.Timer >= Larder.BoilSeconds && !c.Slots[Larder.PanWaterSlot].IsEmpty && c.Slots[Larder.PanSaltSlot].Count < Larder.PanSaltMost)
        {
            c.Timer -= Larder.BoilSeconds;
            var water = c.Slots[Larder.PanWaterSlot];
            c.Slots[Larder.PanWaterSlot] = water.WithCount(water.Count - 1);
            c.Progress += Larder.SaltPerLiter; // der Anteil am nächsten Salz bleibt in der Pfanne
            if (c.Progress < 1 - 1e-9) continue;
            c.Progress = System.Math.Max(0, c.Progress - 1);
            c.Slots[Larder.PanSaltSlot] = new ItemStack(ItemIds.Salt, c.Slots[Larder.PanSaltSlot].Count + 1);
            changed = true;
        }
        if (c.Slots[Larder.PanWaterSlot].IsEmpty) c.Timer = 0;
        return changed;
    }

    /// <summary>Kommt das Wasser, aus dem dieser Klick schöpft, aus dem Meer? See, Fluss, Sumpf und Höhle sind süß.</summary>
    private bool IsSeaAt(BlockPos clicked, BlockPos feet)
    {
        var up = clicked.Offset(0, 1, 0);
        var at = BlockRegistry.IsStillWater(_world.GetBlock(clicked)) ? clicked : BlockRegistry.IsStillWater(_world.GetBlock(up)) ? up
            : BlockRegistry.IsStillWater(_world.GetBlock(feet)) ? feet : feet.Offset(0, -1, 0);
        return FishHabitat.WaterAt(_world.Generator, _world, at.X, at.Y, at.Z) == FishWater.Sea;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Meerwasser und Salz in der Pfanne.</summary>
    public (int Water, int Salt)? SaltPanForTest(BlockPos pos)
    {
        (int, int)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { Kind: ContainerKind.SaltPan } c) result = (c.Slots[Larder.PanWaterSlot].Count, c.Slots[Larder.PanSaltSlot].Count);
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: die Pfanne so tun lassen, als stehe sie schon so lange auf dem Feuer.</summary>
    public void AdvanceSaltPanForTest(BlockPos pos, double seconds) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { Kind: ContainerKind.SaltPan } c) c.Timer += seconds;
    });
}
