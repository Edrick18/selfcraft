using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Automatikbeute (<see cref="AutoHives"/>): Sie lebt wie die anderen Beuten (GameServer.Hives.cs), dazu kommen Strom, Ablassen und Abfüllen. Ob sie Strom hat,
/// steht in <see cref="BlockContainer.Lit"/>, der angefangene Liter in <see cref="BlockContainer.Setting2"/>. War niemand da, gilt der letzte Stand des Stroms.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Rechtsklick: Ein bewohnter Korb gibt sein Volk ab, ein Eimer kommt an den Hahn, mit leerer Hand nimmt man ihn ab. Hungert das Volk, geht ein Honigeimer
    /// in die Waben. Gestochen wird hier niemand, man kommt nicht an die Bienen.
    /// </summary>
    private bool UseAutoHive(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!AutoHives.Is(id)) return false;
        if (ContainerAt(pos) is not { } c) return true;
        TickHive(c, fresh: true);
        ushort block = _world.GetBlock(pos);
        var held = s.Inventory.SelectedStack;
        var bucket = c.Slots[AutoHives.BucketSlot];
        bool hungry = _hiveSites.TryGetValue(pos, out var site) && site.Note == HiveNote.LowStores && Wintering.LitersFit(c.Slots, false) > 0;
        if (held.Id == BlockIds.SkepBees) MoveSkepIn(s, c, block, held);
        else if (held.Id == ItemIds.BucketHoney && hungry) FeedBees(s, c, block, held);
        else if (Barrels.IsBucket(held.Id))
        {
            if (Barrels.LiquidIn(held.Id) is not (0 or ItemIds.HoneyLiquid)) return Reply(s, "Darin ist etwas anderes als Honig.");
            c.Slots[AutoHives.BucketSlot] = held.WithCount(1);
            SwapHeld(s, bucket);
            EmitSound(Sound.StepMetal, pos.Center, 0.7f, 1.3f);
        }
        else if (held.IsEmpty && !bucket.IsEmpty)
        {
            c.Slots[AutoHives.BucketSlot] = ItemStack.Empty;
            s.Inventory.SetSlot(s.Inventory.Selected, bucket);
            SendInventory(s);
            EmitSound(Sound.StepMetal, pos.Center, 0.7f, 1.2f);
        }
        TickHive(c);
        ShowHive(c);
        return true;
    }

    private void AutoHivePlaced(BlockPos pos, ushort id)
    {
        if (!AutoHives.Is(id) || ContainerAt(pos) is not { } c) return;
        AutoHives.Fit(c.Slots);
        c.Timer = _calendar.TotalDays;
        ShowHive(c);
    }

    // ---------------- Strom ----------------

    private static double ApiaryWatts(ushort id) => AutoHives.IsInhabited(id) ? AutoHives.Watts : 0;

    private void ServeApiary(BlockPos p, ushort id, GridShare share)
    {
        if (!AutoHives.Is(id)) return;
        bool power = share.Enough && share.Want > 0;
        SetElectricBlock(p, id, AutoHives.Make(Modern.FacingOf(id), power, AutoHives.IsInhabited(id)));
        if (ContainerAt(p) is not { } c || c.Lit == power) return;
        TickHive(c); // bis hierher galt der alte Stand
        c.Lit = power;
        TickHive(c);
        ShowHive(c);
    }

    // ---------------- Honig ----------------

    /// <summary>Mit Strom läuft der Honig voller Waben in den Tank; aus ihm in den Eimer, sonst in Fass oder Tank. Gibt zurück, ob etwas floss.</summary>
    private bool RunHoney(BlockContainer c, HiveSite site)
    {
        bool ran = false;
        if (c.Lit)
        {
            int rest = c.Setting2;
            ran = AutoHives.Tap(c.Slots, AutoHives.Reserve(site.ColdYear), ref rest);
            c.Setting2 = rest;
        }
        var honey = c.Slots[AutoHives.HoneySlot];
        if (honey.IsEmpty) return ran;
        var bucket = c.Slots[AutoHives.BucketSlot];
        int had = bucket.IsEmpty ? Barrels.BucketLiters : Barrels.LitersIn(bucket), pour = System.Math.Min(honey.Count, Barrels.BucketLiters - had);
        if (pour > 0)
        {
            c.Slots[AutoHives.BucketSlot] = Honey.With(Barrels.Bucket(honey.Id, had + pour), Honey.Poured(bucket, honey));
            c.Slots[AutoHives.HoneySlot] = honey = honey.Count > pour ? honey.WithCount(honey.Count - pour) : ItemStack.Empty;
            ran = true;
        }
        if (honey.IsEmpty || site.Outlet is not { } at || ContainerAt(at) is not { Kind: ContainerKind.Barrel or ContainerKind.Tank } vessel) return ran;
        bool barrel = vessel.Kind == ContainerKind.Barrel;
        int slot = barrel ? Barrels.LiquidSlot : Stainless.TankSlot;
        var inside = vessel.Slots[slot];
        if (!inside.IsEmpty && inside.Id != honey.Id) return ran;
        pour = System.Math.Min(honey.Count, (barrel ? Barrels.CapacityOf(honey.Id) : Stainless.TankLiters) - inside.Count);
        if (pour <= 0) return ran;
        vessel.Slots[slot] = new ItemStack(honey.Id, inside.Count + pour, 0, Honey.Poured(inside, honey));
        c.Slots[AutoHives.HoneySlot] = honey.Count > pour ? honey.WithCount(honey.Count - pour) : ItemStack.Empty;
        UpdateViewers(vessel);
        return true;
    }

    /// <summary>
    /// Wohin der Honig abläuft, wenn kein Eimer am Hahn hängt: in ein Fass unter der Beute oder unter dem Hahn (vorn, eine Stufe tiefer), sonst hinten hinaus in
    /// einen Edelstahltank, auch über Wasserrohre, in denen kein Wasser steht.
    /// </summary>
    private BlockPos? HoneyOutlet(BlockPos hive, ushort id)
    {
        int rear = AutoHives.PipeDir(id);
        var below = hive.Offset(0, -1, 0);
        foreach (var p in (BlockPos[])[below, PowerNet.Step(below, PowerNet.Opposite(rear))])
            if (Loaded(p) && _world.GetBlock(p) == BlockIds.Barrel) return p;
        var start = PowerNet.Step(hive, rear);
        if (!Loaded(start) || !WaterNet.Connects(id, rear, _world.GetBlock(start))) return null;
        var seen = new HashSet<BlockPos> { hive, start };
        var queue = new Queue<BlockPos>([start]);
        while (queue.Count > 0 && seen.Count < AutoHives.MaxPipes)
        {
            var p = queue.Dequeue();
            ushort at = _world.GetBlock(p);
            if (Stainless.IsTank(at)) return p;
            if (at != BlockIds.WaterPipe) continue;
            if (_water.ContainsKey(p)) return null; // hier läuft Wasser
            for (int d = 0; d < 6; d++)
            {
                var n = PowerNet.Step(p, d);
                if (!seen.Contains(n) && Loaded(n) && WaterNet.Connects(at, d, _world.GetBlock(n)))
                {
                    seen.Add(n);
                    queue.Enqueue(n);
                }
            }
        }
        return null;
    }

    private static HoneyTankView HoneyTank(BlockContainer c)
    {
        var bucket = c.Slots[AutoHives.BucketSlot];
        return new(c.Slots[AutoHives.HoneySlot].Count * 10 + c.Setting2 / 100, bucket.IsEmpty ? 0 : Barrels.LitersIn(bucket) + 1, Honey.SortOf(c.Slots[AutoHives.HoneySlot]), Honey.SortOf(bucket));
    }

    /// <summary>Steht neben dem Steuerkasten eine Automatikbeute und zählt er etwas aus ihr: worin.</summary>
    private string? HiveUnitBeside(BlockPos box, ushort item) =>
        AutoHives.Unit(item) is { } unit && Enumerable.Range(0, 6).Any(d => PowerNet.Step(box, d) is var q && Loaded(q) && AutoHives.Is(_world.GetBlock(q))) ? unit : null;
}
