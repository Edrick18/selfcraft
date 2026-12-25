using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Honigschleuder (<see cref="Extracting"/>): beschicken, drehen, Honig abfüllen. Sie läuft im Takt der Maschinen (GameServer.Mechanics.cs), von Hand oder an
/// der Welle. <see cref="BlockContainer.Progress"/> sind angefangene Hundertstel, <see cref="BlockContainer.Progress2"/> der angefangene Liter im Kessel und
/// <see cref="BlockContainer.Setting"/> die Sorte darin (<see cref="Honey"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Rechtsklick: Ein Rähmchen mit Honig kommt in den Korb, ein Eimer an den Hahn; mit leerer Hand nimmt man unten den Eimer, sonst ein Rähmchen heraus. Gekurbelt
    /// wird mit gehaltener Taste (<see cref="HandleGrind"/>), solange Honig in den Rähmchen ist.
    /// </summary>
    private bool UseExtractor(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Hives.IsExtractor(id)) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        var bucket = c.Slots[Extracting.BucketSlot];
        if (Frames.Is(held.Id))
        {
            if (!Extracting.Takes(held)) return Reply(s, "In diesem Rähmchen ist kein Honig.");
            int free = Array.FindIndex(c.Slots, 0, Extracting.FrameSlots, f => f.IsEmpty);
            if (free < 0) return Reply(s, "Der Korb ist voll.");
            c.Slots[free] = held.WithCount(1);
            SwapHeld(s, ItemStack.Empty);
            EmitSound(Sound.HiveFrame, pos.Center + new Vec3d(0, 0.4, 0), 0.8f, 1.1f);
        }
        else if (Barrels.IsBucket(held.Id))
        {
            if (Barrels.LiquidIn(held.Id) is not (0 or ItemIds.HoneyLiquid)) return Reply(s, "Darin ist etwas anderes als Honig.");
            c.Slots[Extracting.BucketSlot] = held.WithCount(1);
            SwapHeld(s, bucket);
            EmitSound(Sound.StepMetal, pos.Center, 0.7f, 1.3f);
        }
        else if (held.IsEmpty)
        {
            int frame = Array.FindIndex(c.Slots, 0, Extracting.FrameSlots, f => !f.IsEmpty && Frames.Of(f).Honey == 0);
            if (frame < 0) frame = Array.FindIndex(c.Slots, 0, Extracting.FrameSlots, f => !f.IsEmpty);
            bool fromTap = !bucket.IsEmpty && (s.UseSpot.Y == 1 || frame < 0);
            if (!fromTap && frame < 0) return true;
            int slot = fromTap ? Extracting.BucketSlot : frame;
            s.Inventory.SetSlot(s.Inventory.Selected, c.Slots[slot]);
            c.Slots[slot] = ItemStack.Empty;
            SendInventory(s);
            EmitSound(fromTap ? Sound.StepMetal : Sound.HiveFrame, pos.Center + new Vec3d(0, fromTap ? -0.3 : 0.4, 0), 0.7f, fromTap ? 1.2f : 1);
        }
        else return true;
        ShowExtractor(c);
        return true;
    }

    /// <summary>Im Takt der Maschinen; <paramref name="dt"/>: Sekunden, mit der Leistung malgenommen (0, wenn sie steht).</summary>
    private void TickExtractor(BlockContainer c, double dt)
    {
        if (dt > 0 && Extracting.HasWork(c.Slots))
        {
            // ein Rest unter einem Liter färbt den nächsten Gang nicht
            int sort = Extracting.Spinning(c.Slots);
            c.Setting = c.Slots[Extracting.HoneySlot].IsEmpty ? sort : Honey.Mixed(c.Setting, sort);
            c.Progress += dt * 100 / Extracting.Seconds;
            int points = (int)(c.Progress + 1e-9);
            c.Progress = System.Math.Max(0, c.Progress - points);
            c.Progress2 += Extracting.Spin(c.Slots, points);
            int liters = (int)(c.Progress2 + 1e-9);
            if (liters > 0)
            {
                c.Slots[Extracting.HoneySlot] = new ItemStack(ItemIds.HoneyLiquid, c.Slots[Extracting.HoneySlot].Count + liters, 0, c.Setting);
                c.Progress2 = System.Math.Max(0, c.Progress2 - liters);
            }
        }
        // unten läuft jede halbe Sekunde ein Liter in den Eimer, wenn einer am Hahn hängt
        var honey = c.Slots[Extracting.HoneySlot];
        var bucket = c.Slots[Extracting.BucketSlot];
        if (!honey.IsEmpty && !bucket.IsEmpty && _workTick % (TicksPerSecond / 2) == 0 && Barrels.LitersIn(bucket) is var had && had < Barrels.BucketLiters)
        {
            c.Slots[Extracting.BucketSlot] = Honey.With(Barrels.Bucket(honey.Id, had + 1), Honey.Poured(bucket, honey));
            c.Slots[Extracting.HoneySlot] = honey.WithCount(honey.Count - 1);
            EmitSound(Sound.HoneyRun, c.Pos.Center - new Vec3d(0, 0.3, 0));
        }
        ShowExtractor(c);
    }

    /// <summary>Aus Trichter und Greifer kommen Rähmchen mit Honig in den Korb.</summary>
    private ItemStack FeedExtractor(BlockContainer c, ItemStack stack)
    {
        int free = Extracting.Takes(stack) ? Array.FindIndex(c.Slots, 0, Extracting.FrameSlots, f => f.IsEmpty) : -1;
        if (free < 0) return stack;
        c.Slots[free] = stack.WithCount(1);
        ShowExtractor(c);
        return stack.WithCount(stack.Count - 1);
    }

    /// <summary>Heraus kommen Rähmchen, aus denen der Honig geschleudert ist.</summary>
    private static IEnumerable<int> SpunFrames(BlockContainer c) =>
        Enumerable.Range(0, Extracting.FrameSlots).Where(i => !c.Slots[i].IsEmpty && Frames.Of(c.Slots[i]).Honey == 0).ToList();

    private static ItemStack[] ExtractorDisplay(BlockContainer c)
    {
        if (c.IsEmpty && c.Progress2 <= 0) return [];
        var bucket = c.Slots[Extracting.BucketSlot];
        int tenths = (int)((c.Slots[Extracting.HoneySlot].Count + c.Progress2) * 10 + 1e-6);
        return [Extracting.Marker(new ExtractorView(Hives.PackLooks(c.Slots, 0, Extracting.FrameSlots), tenths, bucket.IsEmpty ? 0 : Barrels.LitersIn(bucket) + 1,
            Extracting.HasWork(c.Slots), c.Setting, Honey.SortOf(bucket)))];
    }

    private void ShowExtractor(BlockContainer c) => ShowNow(c, ExtractorDisplay(c));

    /// <summary>Für Tests: was in der Schleuder ist und wie viele Liter insgesamt im Kessel stehen; null, wenn dort keine steht.</summary>
    public (ItemStack[] Slots, double Kettle)? ExtractorForTest(BlockPos pos)
    {
        (ItemStack[], double)? result = null;
        RunOnTick(() =>
        {
            if (Hives.IsExtractor(_world.GetBlock(pos)) && ContainerAt(pos) is { } c) result = ([.. c.Slots], c.Slots[Extracting.HoneySlot].Count + c.Progress2);
        });
        return result;
    }

    /// <summary>Für Tests: die Schleuder so viele Sekunden bei voller Kraft drehen.</summary>
    public void SpinExtractorForTest(BlockPos pos, double seconds) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { Kind: ContainerKind.Extractor } c) TickExtractor(c, seconds);
    });

    /// <summary>Für Tests und den Probelauf: die Schleuder füllen (vier Rähmchen, Honig dieser Sorte, Eimer).</summary>
    public void SetExtractorForTest(BlockPos pos, ItemStack[] slots, int sort = Honey.Meadow) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: ContainerKind.Extractor } c) return;
        c.Setting = sort;
        for (int i = 0; i < c.Slots.Length; i++) c.Slots[i] = i < slots.Length ? slots[i] : ItemStack.Empty;
        ShowExtractor(c);
    });
}
