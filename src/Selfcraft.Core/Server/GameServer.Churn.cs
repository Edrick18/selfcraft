using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Butterfass (<see cref="Churning"/>): Milch eingießen, stampfen, Butter herausnehmen. <see cref="BlockContainer.Progress"/> ist der Fortschritt dieser Füllung
/// (0 bis 1), <see cref="BlockContainer.Timer"/> der Tag, seit dem die Milch steht.
/// </summary>
public sealed partial class GameServer
{
    private bool UseChurn(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Meadow.IsChurn(id)) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        var milk = c.Slots[Churning.MilkSlot];
        var butter = c.Slots[Churning.ButterSlot];
        if (held.Id == ItemIds.BucketMilk)
        {
            int had = Barrels.LitersIn(held), pour = System.Math.Min(System.Math.Min(had, LitersPerClick(s)), Churning.Liters - milk.Count);
            if (pour <= 0) return Reply(s, "Das Butterfass ist voll.");
            // Dazugegossenes muss wieder stehen und wieder gestampft werden: beides zählt nach Litern
            double now = _calendar.TotalDays, begun = milk.IsEmpty ? now : System.Math.Max(c.Timer, now - Churning.CreamHours / 24);
            c.Timer = (begun * milk.Count + now * pour) / (milk.Count + pour);
            c.Progress = c.Progress * milk.Count / (milk.Count + pour);
            c.Slots[Churning.MilkSlot] = Barrels.Filled(milk, held, pour);
            SwapOneHeld(s, Barrels.Left(held, had - pour));
            EmitSound(Sound.Pour, pos.Center);
        }
        else if (held.Id == ItemIds.Bucket)
        {
            if (milk.IsEmpty) return Reply(s, "Im Butterfass ist keine Milch.");
            int take = System.Math.Min(milk.Count, LitersPerClick(s));
            SwapOneHeld(s, Barrels.Drawn(milk, take));
            c.Slots[Churning.MilkSlot] = milk.Count > take ? milk.WithCount(milk.Count - take) : ItemStack.Empty;
            if (milk.Count == take) c.Progress = c.Timer = 0;
            EmitSound(Sound.BucketFill, pos.Center);
        }
        else if (!butter.IsEmpty && (held.IsEmpty || held.SameKind(butter)))
        {
            GiveOrDrop(s, butter, pos.Center);
            c.Slots[Churning.ButterSlot] = ItemStack.Empty;
            EmitPut(butter.Id, pos.Center, taken: true);
        }
        else if (!held.IsEmpty) return Barrels.IsBucket(held.Id) ? Reply(s, "Ins Butterfass gehört nur Milch.") : Reply(s, "Zum Stampfen braucht man die leere Hand.");
        else if (milk.Count < Churning.LeastLiters) return Reply(s, $"Zum Buttern braucht es mindestens {Churning.LeastLiters} l Milch.");
        else return true;
        SendInventory(s);
        ShowChurn(c);
        return true;
    }

    /// <summary>Schwimmt der Rahm schon oben?</summary>
    private bool Creamy(BlockContainer c) => !c.Slots[Churning.MilkSlot].IsEmpty && c.Timer > 0 && (_calendar.TotalDays - c.Timer) * 24 >= Churning.CreamHours - 1e-6;

    /// <summary>Im Takt der Maschinen; <paramref name="dt"/>: Sekunden, die gerade gestampft wurde.</summary>
    private void TickChurn(BlockContainer c, double dt)
    {
        bool cream = Creamy(c);
        if (dt > 0 && Churning.HasWork(c.Slots, cream))
        {
            var milk = c.Slots[Churning.MilkSlot];
            c.Progress += dt / Churning.SecondsFor(milk.Count, cream);
            if (c.Progress >= 1 - 1e-9)
            {
                c.Slots[Churning.ButterSlot] = new ItemStack(MeadowItems.Butter, c.Slots[Churning.ButterSlot].Count + Churning.ButterFrom(milk.Count, cream));
                c.Slots[Churning.MilkSlot] = ItemStack.Empty;
                c.Progress = c.Timer = 0;
                EmitSound(Sound.HiveLid, c.Pos.Center, 0.6f, 1.15f); // der Deckel geht auf
            }
        }
        ShowChurn(c);
    }

    private ItemStack[] ChurnDisplay(BlockContainer c) => c.IsEmpty ? [] :
        [Churning.Marker(new ChurnView(c.Slots[Churning.MilkSlot].Count, c.Slots[Churning.ButterSlot].Count, Creamy(c), HandTurned(c.Pos) && Churning.HasWork(c.Slots, Creamy(c)),
            System.Math.Min(99, (int)(c.Progress * 100))))];

    private void ShowChurn(BlockContainer c) => ShowNow(c, ChurnDisplay(c));

    /// <summary>Für Tests und den Probelauf: Milch und Butter hineinlegen, die Milch steht schon so viele Stunden.</summary>
    public void SetChurnForTest(BlockPos pos, int liters, int butter = 0, double stoodHours = 0) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: ContainerKind.Churn } c) return;
        c.Slots[Churning.MilkSlot] = liters > 0 ? new ItemStack(ItemIds.MilkLiquid, liters) : ItemStack.Empty;
        c.Slots[Churning.ButterSlot] = butter > 0 ? new ItemStack(MeadowItems.Butter, butter) : ItemStack.Empty;
        c.Timer = _calendar.TotalDays - stoodHours / 24;
        c.Progress = 0;
        ShowChurn(c);
    });

    /// <summary>Für Tests: so viele Sekunden stampfen; danach der Inhalt.</summary>
    public ItemStack[] StampChurnForTest(BlockPos pos, double seconds)
    {
        ItemStack[] result = [];
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is not { Kind: ContainerKind.Churn } c) return;
            TickChurn(c, seconds);
            result = [.. c.Slots];
        });
        return result;
    }
}
