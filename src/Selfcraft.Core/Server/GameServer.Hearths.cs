using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Was Lehmbackofen, Rennofen und Esse ohne Fenster zeigen und annehmen (<see cref="HearthView"/>, <see cref="HandFed"/>).</summary>
public sealed partial class GameServer
{
    /// <summary>Die vier Backplätze, das Holz und der Zustand; nichts, wenn der Ofen leer und kalt ist.</summary>
    private ItemStack[] OvenDisplay(BlockContainer c)
    {
        var wood = c.Slots[Baking.FuelSlot];
        double degrees = System.Math.Max(c.Temperature, Heat.Ambient);
        bool hot = !c.Lit && c.Timer > 0 && degrees >= Baking.BakeTemperature;
        if (c.IsEmpty && !c.Lit && degrees <= Heat.Ambient + 10) return [];
        double seconds = c.Lit ? c.BurnLeft + (wood.IsEmpty ? 0 : wood.Count * FireRules.FuelSeconds(wood.Id)) : hot ? c.Timer : 0;
        int stamp = c.Slots.Skip(Baking.FirstSlot).Where(s => Hardening.HoldsHeat(s.Id)).Sum(HeatStamp);
        return [.. c.Slots.Skip(Baking.FirstSlot).Take(Baking.Slots), wood, new HearthView(c.Lit, hot, (int)degrees, Tenths(seconds), 0, stamp).Marker(BlockIds.ClayOven)];
    }

    /// <summary>Kohle, Erz, Luppen und der Zustand; nichts, wenn der Ofen leer und kalt ist. Ob der Kamin fehlt, sieht der Client selbst (BlockInfo).</summary>
    private ItemStack[] BloomeryDisplay(BlockContainer c)
    {
        if (c.IsEmpty && !c.Lit) return [];
        int first = System.Array.FindIndex(ContainerRules.InputSlots(c.Kind), i => !c.Slots[i].IsEmpty);
        ushort sort = first < 0 ? (ushort)0 : c.Slots[ContainerRules.InputSlots(c.Kind)[first]].Id;
        var ore = first < 0 ? ItemStack.Empty : new ItemStack(sort, c.InputOf(sort));
        var view = new HearthView(c.Lit, c.Lit && c.Setting == 1, 0, c.Lit ? (int)System.Math.Ceiling((1 - c.Progress) * Smithing.BloomHours * 10) : 0, c.Phase, c.Lit ? c.Setting : 0);
        return [c.Slots[ContainerRules.FuelSlot], ore, c.Slots[ContainerRules.OutputSlot], view.Marker(BlockIds.Bloomery)];
    }

    /// <summary>Alles, was in der Esse liegt, und ihr Zustand (<see cref="HearthView.ForgeText"/>); nichts, wenn sie leer und kalt ist.</summary>
    private ItemStack[] ForgeDisplay(BlockContainer c)
    {
        double degrees = System.Math.Max(c.Temperature, Heat.Ambient);
        if (c.IsEmpty && !c.Lit && degrees <= Heat.Ambient + 10) return [];
        var (piece, fuel, crucible) = (c.Slots[ContainerRules.ForgeHeatSlot], c.Slots[ContainerRules.FuelSlot], c.Slots[Casting.CrucibleSlot]);
        double seconds = c.Lit ? c.BurnLeft + (fuel.IsEmpty ? 0 : fuel.Count * FireRules.FuelSeconds(fuel.Id)) : 0;
        var view = new HearthView(c.Lit, false, (int)degrees, Tenths(seconds), 0, HeatStamp(piece) + HeatStamp(crucible));
        return [piece, fuel, c.Slots[ContainerRules.OutputSlot], crucible, .. c.Slots.Skip(Casting.ContentFirst).Take(Casting.ContentSlots), view.Marker(BlockIds.Forge)];
    }

    /// <summary>Ändert sich alle zehn Grad und mit der Anlassfarbe.</summary>
    private static int HeatStamp(ItemStack s) => s.IsEmpty ? 0 : (int)(Heat.Of(s) / 10) * 3 + (Hardening.HoldsHeat(s.Id) ? Hardening.TemperText(s).Length : 0);

    /// <summary>Zehntel Spielstunden, aufgerundet: Solange es noch dauert, steht dort nicht null.</summary>
    private int Tenths(double seconds) => (int)System.Math.Ceiling(System.Math.Max(0, seconds) / SecondsPerGameHour * 10 - 1e-9);

    /// <summary>
    /// Umschalt + Rechtsklick auf die Esse, wie in Vintage Story: Holzkohle nachlegen und ein schmiedbares Stück in die Glut legen (mit Strg bis zu
    /// <see cref="HandFed.Many"/>), die leere Hand nimmt das Stück heraus. Das Fenster bleibt für den Tiegel. Falsch, wenn das in der Hand nicht hierher gehört.
    /// </summary>
    private bool FeedForge(PlayerSession s, BlockContainer c)
    {
        ref var held = ref Gripped(s);
        if (held.IsEmpty)
        {
            var piece = c.Slots[ContainerRules.ForgeHeatSlot];
            // wer die Taste nach dem letzten Stück weiter hält, holt es nicht gleich zurück
            if (piece.IsEmpty || s.Fed.Pos == c.Pos && Now - s.Fed.At < FedPause) return true;
            c.Slots[ContainerRules.ForgeHeatSlot] = ItemStack.Empty;
            EmitPut(piece.Id, c.Pos.Center, taken: true);
            Grab(s, piece, c.Pos.Center + new Vec3d(0, 0.8, 0));
        }
        else
        {
            int slot = ContainerRules.Accepts(c.Kind, ContainerRules.FuelSlot, held.Id) ? ContainerRules.FuelSlot
                : ContainerRules.Accepts(c.Kind, ContainerRules.ForgeHeatSlot, held.Id) ? ContainerRules.ForgeHeatSlot : -1;
            if (slot < 0) return false;
            var there = c.Slots[slot];
            int put = !there.IsEmpty && !there.SameKind(held) ? 0
                : System.Math.Min(System.Math.Min(held.Count, s.UseMany ? HandFed.Many : 1), ContainerRules.SlotLimit(c.Kind, held.Id, slot) - there.Count);
            if (put <= 0) return true;
            c.Slots[slot] = held.WithCount(there.Count + put);
            EmitPut(held.Id, c.Pos.Center);
            held = held.WithCount(held.Count - put);
            s.Fed = (c.Pos, Now);
        }
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }
}
