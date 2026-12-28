using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Vorrat, Teil Salz: Pökeln und Einlegen im Fass (Mengen und Dauer in <see cref="Larder.Cures"/>). Gezählt wird nach dem Kalender wie beim Gären
/// (<see cref="BlockContainer.Timer"/> = Spieltag, seit dem es liegt), also auch, wenn niemand in der Nähe war. Salz und Lake werden erst am Ende
/// verbraucht: Wer früher etwas herausnimmt, hat es roh wieder.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Läuft im Fass das Pökeln (dann ob sich etwas geändert hat), oder nicht (null)? <see cref="BlockContainer.Phase"/> merkt sich, was und wie viel
    /// davon seit <see cref="BlockContainer.Timer"/> liegt. Reichen Salz oder Lake nicht mehr (etwa weil jemand nachgelegt hat) oder steht Wasser bei
    /// Fleisch, hält es an und geht danach weiter. Von vorn beginnt es erst, wenn das Rohe heraus ist, etwas anderes darin liegt oder Saft oder Milch im
    /// Fass steht: Die brauchen Beginn und Fortschritt für sich.
    /// </summary>
    private bool? TickCure(BlockContainer c)
    {
        var stand = Larder.StandOf(c.Slots).Stand;
        var raw = c.Slots[Barrels.InputSlot];
        int had = !raw.IsEmpty && c.Phase >> 8 == raw.Id ? c.Phase & 255 : 0;
        bool runs = stand is CureStand.Runs or CureStand.Blocked, paused = !runs && had > 0 && !Larder.IsWorking(c.Slots[Barrels.LiquidSlot]);
        if (!runs && !paused)
        {
            if (c.Phase != 0) c.Timer = c.Progress = 0;
            c.Phase = 0;
            return null;
        }
        var cure = Larder.CureOf(raw.Id)!;
        double now = _calendar.TotalDays;
        if (paused) c.Timer = now - c.Progress * cure.Days; // der Beginn wandert mit: Die Pause zählt nicht, auch nicht die in einem entladenen Chunk
        // später Zugelegtes braucht so lange wie alles: Der Beginn ist das Mittel nach Stückzahl
        if (had == 0) c.Timer = now;
        else if (raw.Count > had) c.Timer = (c.Timer * had + now * (raw.Count - had)) / raw.Count;
        c.Phase = raw.Id << 8 | System.Math.Min(raw.Count, 255);
        c.Progress = System.Math.Clamp((now - c.Timer) / cure.Days, 0, 1);
        if (c.Progress < 1 || stand != CureStand.Runs) return false;
        float speed = System.Math.Max(0.01f, _info.Settings.FoodSpoilSpeed);
        Larder.Finish(c.Slots, (int)System.Math.Min(int.MaxValue, (now + Farming.ShelfLifeDays(cure.Cured) / speed) * Farming.MinutesPerDay));
        c.Phase = 0;
        c.Timer = c.Progress = 0;
        return true;
    }

    /// <summary>Was im Fass gerade entsteht, als Stückzahl die Spielstunden bis dahin (<see cref="Larder.BarrelMakingSlot"/>).</summary>
    private static ItemStack BarrelMaking(BlockContainer c)
    {
        ItemStack In(ushort what, double hours) => new(what, System.Math.Max(1, (int)System.Math.Ceiling((1 - c.Progress) * hours - 1e-6)));
        var tank = c.Slots[Barrels.LiquidSlot];
        if (Brewing(c) is { } brew) return Barrels.StandOf(c.Slots).Stand == BrewStand.Runs ? In(brew.Output, brew.Hours) : ItemStack.Empty;
        if (Larder.StandOf(c.Slots).Stand == CureStand.Runs && Larder.CureOf(c.Slots[Barrels.InputSlot].Id) is { } cure) return In(cure.Cured, cure.Days * 24);
        if (Drinks.ByLiquid(tank.Id) is { Ferments: not 0 } juice) return tank.Count < juice.Per ? ItemStack.Empty : In(juice.Ferments, juice.Hours);
        return tank.Id == ItemIds.MilkLiquid && Dairy.CurdLack(tank.Count, c.Slots[Barrels.InputSlot]).Length == 0 && c.Progress < 1
            ? In(ItemIds.Quark, Dairy.CurdHours) : ItemStack.Empty;
    }

    /// <summary>Liegt in diesem Feld etwas im Salz, in der Lake oder in einem Ansatz, und reicht es für alles? Dann verdirbt es nicht; in der Pause schon.</summary>
    private static bool IsCuring(BlockContainer c, int slot) =>
        c.Kind == ContainerKind.Barrel && slot == Barrels.InputSlot && (Larder.StandOf(c.Slots).Stand is CureStand.Runs or CureStand.Blocked || Brewing(c) is not null);

    /// <summary>Für Tests: Salz im Fass und wie weit das Pökeln ist (0–1).</summary>
    public (int Salt, double Progress)? CuringForTest(BlockPos pos)
    {
        (int, double)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { Kind: ContainerKind.Barrel } c) result = (c.Slots[Larder.BarrelSaltSlot].Count, c.Progress);
        });
        return result;
    }
}
