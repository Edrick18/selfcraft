using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Leitern auf dem Server: in welcher Richtung sie beim Setzen an die Wand kommen, das Verlängern und das Herunterfallen ohne Halt.</summary>
public sealed partial class GameServer
{
    private readonly Queue<BlockPos> _ladderChecks = new();
    private readonly HashSet<BlockPos> _ladderQueued = [];

    /// <summary>Wie viele Sprossen ein Takt höchstens prüft; der Rest kommt im nächsten.</summary>
    private const int LadderChecksPerTick = 512;

    /// <summary>
    /// Richtung für eine neue Sprosse an dieser Stelle: zuerst die der Sprosse darunter oder darüber (die Leiter wächst gerade weiter), dann die
    /// Blickrichtung, die Seiten und zuletzt die Wand im Rücken. Null: nirgends Halt.
    /// </summary>
    private int? LadderFacingFor(BlockPos pos, LadderKind kind, int look)
    {
        var order = new List<int>(6);
        foreach (int dy in new[] { -1, 1 })
        {
            ushort n = _world.GetBlock(pos.X, pos.Y + dy, pos.Z);
            if (Ladders.Is(n)) order.Add(Ladders.Facing(n));
        }
        order.AddRange([look, (look + 1) & 3, (look + 3) & 3, (look + 2) & 3]);
        foreach (int facing in order)
            if (Ladders.Holds(_world, pos, kind, facing))
                return facing;
        return null;
    }

    private static string LadderRefusal(LadderKind kind) => kind switch
    {
        LadderKind.Rope => "Die Seilleiter braucht eine Wand dahinter, eine Decke oder eine Sprosse darüber.",
        LadderKind.Iron => "Die Eisenleiter braucht eine Wand dahinter oder Halt von oben oder unten.",
        _ => "Die Leiter braucht eine Wand dahinter oder muss unten aufstehen.",
    };

    /// <summary>
    /// Rechtsklick mit einer Leiter auf eine Leiter: eine Sprosse kommt an ihr Ende (Vintage Story). Wer das oberste oder unterste Stück trifft,
    /// verlängert dort; sonst wächst die Stock-, Holz- und Eisenleiter nach oben und die Seilleiter rollt sich nach unten aus.
    /// </summary>
    private bool UseLadder(PlayerSession s, BlockPos pos, ushort id)
    {
        var stack = s.Inventory.SelectedStack;
        if (!Ladders.Is(id) || stack.IsEmpty || !Ladders.Is(stack.Id)) return false;
        var kind = Ladders.KindOf(stack.Id);
        bool Rung(int dy)
        {
            ushort n = _world.GetBlock(pos.X, pos.Y + dy, pos.Z);
            return Ladders.Is(n) && Ladders.Facing(n) == Ladders.Facing(id);
        }
        bool above = Rung(1), below = Rung(-1);
        int first = above && !below ? -1 : below && !above ? 1 : Ladders.Stands(kind) ? 1 : -1;
        var target = Ladders.Extension(_world, pos, kind, first) ?? Ladders.Extension(_world, pos, kind, -first);
        if (target is not { } at)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Hier kann die Leiter nicht weiter."));
            return true;
        }
        s.Inventory.TakeOne(s.Inventory.Selected);
        ushort rung = Ladders.Make(kind, Ladders.Facing(id));
        _world.SetByPlayer(at, rung);
        BroadcastBlock(at, rung);
        EmitPlaced(at, rung);
        SendInventory(s);
        return true;
    }

    /// <summary>
    /// Nach jeder Blockänderung: die Leitern an und neben der Stelle auf ihren Halt prüfen. Treppen daneben können dabei ihre Ecke geändert
    /// haben (<paramref name="corners"/>), also auch, was an ihnen hängt.
    /// </summary>
    private void QueueLadderChecks(BlockPos pos, bool corners = true)
    {
        ReadOnlySpan<(int, int, int)> dirs = [(0, 0, 0), (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        foreach (var (dx, dy, dz) in dirs)
        {
            var n = pos.Offset(dx, dy, dz);
            ushort there = _world.GetBlock(n.X, n.Y, n.Z);
            // Hängematten, Wandfackeln, Lampen und Baumpilze hängen wie Leitern an ihren Nachbarn und laufen durch dieselbe Schlange
            if ((Ladders.Is(there) || Sleeping.Of(there) is { Hanging: true } || Lamps.NeedsCheck(there) || Electrics.NeedsHold(there) || TrunkShroomAt(n, there) != 0) && _ladderQueued.Add(n)) _ladderChecks.Enqueue(n);
            else if (corners && Shapes.IsStair(there)) QueueLadderChecks(n, corners: false);
        }
    }

    /// <summary>Sprossen ohne Halt fallen als Gegenstand herunter; ihre Nachbarn kommen damit selbst an die Reihe.</summary>
    private void TickLadders()
    {
        for (int i = 0; i < LadderChecksPerTick && _ladderChecks.TryDequeue(out var pos); i++)
        {
            _ladderQueued.Remove(pos);
            ushort id = _world.GetBlock(pos);
            if (Sleeping.Of(id) is { Hanging: true } hammock) { CheckHammock(pos, id, hammock); continue; }
            if (Lamps.NeedsCheck(id)) { CheckLamp(pos, id); continue; }
            if (Electrics.NeedsHold(id)) { CheckElectricHold(pos, id); continue; }
            if (TrunkShroomAt(pos, id) is > 0 and var shroom) { CheckTrunkShroom(pos, id, shroom); continue; } // GameServer.Mushrooms.cs
            if (!Ladders.Is(id) || Ladders.Holds(_world, pos, Ladders.KindOf(id), Ladders.Facing(id))) continue;
            _world.SetByPlayer(pos, BlockIds.Air);
            BroadcastBlock(pos, BlockIds.Air);
            DropFromBlock(pos, new Items.ItemStack(Ladders.ItemOf(Ladders.KindOf(id)), 1));
        }
    }
}
