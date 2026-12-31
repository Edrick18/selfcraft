using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Feldwinde (<see cref="FieldMachines"/>): Sie zieht an der Welle eine Mähmaschine am Seil über drei Reihen bis zur Umlenkrolle und wieder zurück. Im Behälter ist
/// <see cref="BlockContainer.Progress"/> der Weg des Messerbalkens ab der Winde, <see cref="BlockContainer.Setting"/> was sie tut (<see cref="WinchRun"/>),
/// <see cref="BlockContainer.Setting2"/> wie viele Garben auf dieser Fahrt schon auf dem Tisch liegen und <see cref="BlockContainer.Timer"/> die Zeit bis zum nächsten Blick
/// aufs Feld.
/// </summary>
public sealed partial class GameServer
{
    private bool UseWinch(PlayerSession s, BlockContainer c)
    {
        var held = s.Inventory.SelectedStack;
        ref var mower = ref c.Slots[FieldMachines.MowerSlot];
        if (held.Id == FieldItems.Reaper)
        {
            if (!mower.IsEmpty) return Reply(s, "Am Seil hängt schon eine Mähmaschine.");
            mower = held.WithCount(1);
            SwapHeld(s, ItemStack.Empty);
            Rest(c);
            EmitSound(Sound.PlowHitch, c.Pos.Center, 0.8f);
        }
        else if (held.IsEmpty)
        {
            int slot = Array.FindIndex(c.Slots, FieldMachines.FirstSheaf, x => !x.IsEmpty);
            if (slot < 0)
            {
                if (mower.IsEmpty) return true;
                if ((WinchRun)c.Setting != WinchRun.Waits) return Reply(s, "Die Mähmaschine ist noch auf dem Feld.");
                slot = FieldMachines.MowerSlot;
            }
            var taken = c.Slots[slot];
            c.Slots[slot] = ItemStack.Empty;
            s.Inventory.SetSlot(s.Inventory.Selected, taken);
            SendInventory(s);
            EmitSound(slot == FieldMachines.MowerSlot ? Sound.PlowHitch : Sound.Reap, c.Pos.Center, 0.7f, 0.9f);
        }
        _active.Add(c.Pos);
        ShowNow(c, WinchDisplay(c));
        return true;
    }

    /// <summary>Die Mähmaschine steht wieder vor der Winde und wartet.</summary>
    private static void Rest(BlockContainer c) => (c.Progress, c.Setting, c.Setting2, c.Timer) = (FieldMachines.StartAt, (int)WinchRun.Waits, 0, 0);

    /// <summary>Kraft will sie nur unterwegs.</summary>
    private bool WinchRuns(BlockPos p) => _containers.TryGetValue(p, out var c) && (WinchRun)c.Setting != WinchRun.Waits;

    /// <summary>Im Takt der Maschinen; <paramref name="rate"/>: Leistung der Welle (1 bei voller Kraft).</summary>
    private void TickWinch(BlockContainer c, ushort id, double dt, double rate)
    {
        if (c.Progress < FieldMachines.StartAt) c.Progress = FieldMachines.StartAt;
        var run = (WinchRun)c.Setting;
        bool mower = !c.Slots[FieldMachines.MowerSlot].IsEmpty;
        if (!mower && run != WinchRun.Waits)
        {
            Rest(c);
            run = WinchRun.Waits;
        }
        if (run == WinchRun.Waits)
        {
            c.Timer -= dt;
            if (c.Timer > 0) return;
            c.Timer = FieldMachines.LookSeconds;
            var (length, trouble, _) = FieldMachines.Strip(_world, c.Pos, id);
            if (mower && trouble == WinchTrouble.None && RipeBefore(c, id, length)) (c.Setting, c.Setting2) = ((int)WinchRun.Out, 0);
            ShowNow(c, WinchDisplay(c, length));
            return;
        }
        if (rate <= 0) return;
        var strip = FieldMachines.Strip(_world, c.Pos, id);
        if (run == WinchRun.Out)
        {
            // Rolle weg oder etwas im Weg: Sie holt die Maschine heim
            if (strip.Trouble != WinchTrouble.None) c.Setting = (int)WinchRun.Back;
            else
            {
                double end = strip.Length - FieldMachines.StopBefore;
                c.Progress = System.Math.Min(end, c.Progress + FieldMachines.MowSpeed * rate * dt);
                if (!MowPassed(c, id, strip.Length) || c.Progress >= end) c.Setting = (int)WinchRun.Back;
            }
        }
        else
        {
            c.Progress = System.Math.Max(FieldMachines.StartAt, c.Progress - FieldMachines.HaulSpeed * rate * dt);
            if (c.Progress <= FieldMachines.StartAt) Rest(c);
        }
        EmitSound(Sound.WinchRattle, c.Pos.Center, 0.8f, 0.94f + 0.1f * (float)_rng.NextDouble());
        ShowNow(c, WinchDisplay(c, strip.Length));
    }

    /// <summary>Steht auf dem Streifen etwas Reifes, für das im Gestell noch Platz ist?</summary>
    private bool RipeBefore(BlockContainer c, ushort id, int length)
    {
        for (int row = 1; row < length; row++)
            foreach (var p in FieldMachines.Across(c.Pos, Facings.Of(id), row))
                if (FieldMachines.Reapable(_world.GetBlock(p)) && SheafRoom(c, _world.GetBlock(p)) && MachineMayReach(c.Pos, p, ClaimRight.All)) return true;
        return false;
    }

    /// <summary>Platz für zwei Garben dieser Pflanze: Neben Bienen kann es eine mehr sein.</summary>
    private static bool SheafRoom(BlockContainer c, ushort plant)
    {
        ushort sheaf = FieldItems.SheafOf(Farming.CropOf(plant)!);
        for (int i = FieldMachines.FirstSheaf; i < c.Slots.Length; i++)
            if (c.Slots[i].IsEmpty || c.Slots[i].Id == sheaf && c.Slots[i].Count + 2 <= ItemRegistry.MaxStack(sheaf)) return true;
        return false;
    }

    /// <summary>Alles schneiden, was der Messerbalken schon hinter sich hat. False, wenn er nicht weiter kann: Gestell voll oder Maschine zerbrochen.</summary>
    private bool MowPassed(BlockContainer c, ushort id, int length)
    {
        bool cut = false;
        for (int row = 1; row < length && FieldMachines.CutAt(row, length) <= c.Progress; row++)
            foreach (var p in FieldMachines.Across(c.Pos, Facings.Of(id), row))
            {
                ushort plant = _world.GetBlock(p);
                if (!FieldMachines.Reapable(plant) || !MachineMayReach(c.Pos, p, ClaimRight.All)) continue;
                if (!SheafRoom(c, plant)) return false;
                var sheaves = Mown(p);
                if ((FieldItems.IsSheaf(sheaves.Id) ? Racked(c, sheaves) : sheaves) is { IsEmpty: false } rest) DropFromBlock(p, rest);
                c.Setting2 = System.Math.Min(c.Setting2 + 1, FieldMachines.TableSheaves);
                cut = true;
                c.Slots[FieldMachines.MowerSlot] = Worn(c.Slots[FieldMachines.MowerSlot]);
                if (!c.Slots[FieldMachines.MowerSlot].IsEmpty) continue;
                EmitSound(Sound.BreakWood, p.Center);
                Rest(c);
                return true;
            }
        if (cut) EmitSound(Sound.ReaperCut, FieldMachines.Across(c.Pos, Facings.Of(id), (int)c.Progress).ElementAt(1).Center, 0.9f, 0.95f + 0.1f * (float)_rng.NextDouble());
        return true;
    }

    private static ItemStack Racked(BlockContainer c, ItemStack stack)
    {
        foreach (bool empty in (bool[])[false, true])
            for (int i = FieldMachines.FirstSheaf; i < c.Slots.Length && !stack.IsEmpty; i++)
            {
                if (c.Slots[i].IsEmpty != empty || !empty && c.Slots[i].Id != stack.Id) continue;
                int have = empty ? 0 : c.Slots[i].Count, n = System.Math.Min(stack.Count, ItemRegistry.MaxStack(stack.Id) - have);
                if (n <= 0) continue;
                c.Slots[i] = stack.WithCount(have + n);
                stack = stack.WithCount(stack.Count - n);
            }
        return stack;
    }

    /// <summary>Wie weit das Seil dieser Winde reicht, für das Bild zwischen zwei Blicken aufs Feld.</summary>
    private static ItemStack[] WinchDisplay(BlockContainer c, int length = -1)
    {
        if (length >= 0) c.Progress2 = length;
        return FieldMachines.WinchMarker(c.Slots, System.Math.Max(c.Progress, FieldMachines.StartAt), (WinchRun)c.Setting, (int)c.Progress2, c.Setting2);
    }
}
