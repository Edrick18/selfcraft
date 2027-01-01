using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Hängebrücken: spannen, Bretter legen und tauschen, abbauen.</summary>
public sealed partial class GameServer
{
    private bool SpanBridge(PlayerSession s, BlockPos a, BlockPos b, int make)
    {
        var (bridge, no) = Footbridge.Between(_nextSpan, a, b, make, p => SpanIds.IsPost(_world.GetBlock(p)));
        ushort rope = SpanIds.RopeItem(make);
        int cost = bridge is null ? 0 : Footbridge.RopeCost(bridge.Span);
        no ??= bridge is null ? "" : Spans.Bridges.Any(o => o.Posts().Intersect(bridge.Posts()).Count() > 2) ? "Zwischen diesen Pfosten hängt schon eine Brücke."
            : BridgeBlocked(bridge) is { } wall ? $"{BlockRegistry.Get(_world.GetBlock(wall)).Name} ist im Weg."
            : !Creative(s) && Has(s, rope) < cost ? $"So weit brauchst du {cost}× {ItemRegistry.Get(rope).Name}." : null;
        if (bridge is null || no is not null)
        {
            Reply(s, no ?? "");
            return false;
        }
        foreach (var post in bridge.Posts())
            if (!MayTouch(s, post, ClaimRight.All, locks: false)) return false;
        PaySpan(s, rope, cost);
        SendInventory(s);
        _nextSpan++;
        PutBridge(bridge);
        EmitSound(Sound.SpanRope, b.Center);
        return true;
    }

    private void PutBridge(Footbridge bridge)
    {
        Spans.Put(bridge);
        TellSpan(new BridgeMsg(bridge));
    }

    /// <summary>Der erste feste Block, durch den Bretter oder Geländer gingen.</summary>
    private BlockPos? BridgeBlocked(Footbridge bridge)
    {
        for (int k = 0; k < bridge.Boards; k++)
        {
            var (from, to) = bridge.BoardAt(k);
            double u = (from + to) / 2, y = bridge.Height(u), v = bridge.Side(u);
            for (double across = 0.35; across <= bridge.Width - 0.3; across += 0.3)
                for (double up = 0.15; up <= Footbridge.RailHeight; up += 0.3)
                    if (bridge.World(u, y + up, v + across).ToBlockPos() is var p && Loaded(p) && Chiseled.SolidIn(_world, p.X, p.Y, p.Z, p.X, p.Y, p.Z, p.X + 1, p.Y + 1, p.Z + 1)
                        && !SpanIds.IsPost(_world.GetBlock(p))) return p;
        }
        return null;
    }

    /// <summary>Die Stelle eines Bretts, an die er greift.</summary>
    private static Vec3d BoardSpot(Footbridge bridge, int board)
    {
        var (from, to) = bridge.BoardAt(board);
        double u = (from + to) / 2;
        return bridge.World(u, bridge.Height(u), bridge.Side(u) + bridge.Width / 2.0);
    }

    private (Footbridge Bridge, Vec3d At)? BridgeAt(PlayerSession s, int id, int board) =>
        Spans.Bridge(id) is { } bridge && board >= 0 && board < bridge.Boards && BoardSpot(bridge, board) is var at && SpanInReach(s, at) ? (bridge, at) : null;

    private void LayPlank(PlayerSession s, int id, int board, ItemStack held)
    {
        int wood = held.IsEmpty ? -1 : SpanIds.PlankWood(held.Id);
        if (wood < 0 || BridgeAt(s, id, board) is not var (bridge, at) || bridge.Planks[board] == wood + 1) return;
        var planks = (byte[])bridge.Planks.Clone();
        int was = planks[board];
        planks[board] = (byte)(wood + 1);
        PaySpan(s, held.Id, 1);
        if (was != 0 && !Creative(s)) GiveOrDrop(s, new ItemStack(HomeIds.PlanksOf(was - 1), 1), s.Position, send: false);
        SendInventory(s);
        PutBridge(bridge with { Planks = planks });
        EmitSound(Sound.PlaceWood, at, 0.8f, 1.1f);
    }

    /// <summary>Alle fehlenden Bretter, so weit die in der Hand reichen, von diesem Ufer aus.</summary>
    private void FillPlanks(PlayerSession s, int id, ItemStack held)
    {
        int wood = held.IsEmpty ? -1 : SpanIds.PlankWood(held.Id);
        if (wood < 0 || Spans.Bridge(id) is not { } bridge) return;
        int near = Enumerable.Range(0, bridge.Boards).MinBy(k => (BoardSpot(bridge, k) - s.Position).Length);
        if (!SpanInReach(s, BoardSpot(bridge, near))) return;
        int have = Creative(s) ? bridge.Boards : Has(s, held.Id), laid = 0;
        var planks = (byte[])bridge.Planks.Clone();
        foreach (int k in Enumerable.Range(0, bridge.Boards).OrderBy(k => System.Math.Abs(k - near)))
            if (planks[k] == 0 && laid < have) (planks[k], laid) = ((byte)(wood + 1), laid + 1);
        if (laid == 0) return;
        PaySpan(s, held.Id, laid);
        SendInventory(s);
        PutBridge(bridge with { Planks = planks });
        EmitSound(Sound.PlaceWood, BoardSpot(bridge, near));
    }

    private void PryPlank(PlayerSession s, int id, int board)
    {
        if (!Crowbars.Is(s.Inventory.SelectedStack.Id) || BridgeAt(s, id, board) is not var (bridge, at) || bridge.Planks[board] == 0) return;
        var planks = (byte[])bridge.Planks.Clone();
        ushort plank = HomeIds.PlanksOf(planks[board] - 1);
        planks[board] = 0;
        if (!Creative(s)) GiveOrDrop(s, new ItemStack(plank, 1), s.Position, send: false);
        WearSelected(s);
        SendInventory(s);
        PutBridge(bridge with { Planks = planks });
        EmitSound(Sound.BreakWood, at, 0.8f, 1.15f);
    }

    private static IEnumerable<ItemStack> BridgeParts(Footbridge bridge) =>
        bridge.Planks.Where(p => p != 0).GroupBy(p => p).Select(g => new ItemStack(HomeIds.PlanksOf(g.Key - 1), g.Count()))
            .Append(new ItemStack(SpanIds.RopeItem(bridge.Make), Footbridge.RopeCost(bridge.Span)))
            .SelectMany(st => Enumerable.Range(0, (st.Count + ItemRegistry.MaxStack(st.Id) - 1) / ItemRegistry.MaxStack(st.Id))
                .Select(i => st.WithCount(System.Math.Min(ItemRegistry.MaxStack(st.Id), st.Count - i * ItemRegistry.MaxStack(st.Id)))));

    private void TakeBridge(PlayerSession s, int id, int board)
    {
        if (!Crowbars.Is(s.Inventory.SelectedStack.Id) || BridgeAt(s, id, board) is not var (bridge, at)) return;
        if (_players.Values.Any(p => !p.Dead && !Spectating(p) && bridge.Carries(p.Position) is not null))
        {
            Reply(s, "Auf der Brücke ist noch jemand.");
            return;
        }
        Spans.RemoveBridge(id);
        TellSpan(new SpanGoneMsg(SpanSort.Bridge, id));
        if (!Creative(s)) foreach (var part in BridgeParts(bridge)) GiveOrDrop(s, part, s.Position, send: false);
        WearSelected(s);
        SendInventory(s);
        EmitSound(Sound.SpanRope, at, 1, 0.9f);
    }

    /// <summary>Ein Pfosten ist weg: Die Brücke stürzt ab, ihr Material liegt am anderen Ufer oder dort, wo der Pfosten stand.</summary>
    private void DropBridge(Footbridge bridge, BlockPos post)
    {
        Spans.RemoveBridge(bridge.Id);
        TellSpan(new SpanGoneMsg(SpanSort.Bridge, bridge.Id));
        foreach (var part in BridgeParts(bridge)) DropFromBlock(post, part);
        EmitSound(Sound.SpanRope, post.Center, 1.2f, 0.8f);
    }
}
