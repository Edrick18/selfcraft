using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Die Turmglocke: Ein Zug am Seil läutet sie, und auf Wunsch schlägt sie mit einer Uhr in der Nähe die Stunden.</summary>
public sealed partial class GameServer
{
    /// <summary>Glocken, die die Stunden schlagen, und die Uhr, nach der sie gehen.</summary>
    private readonly Dictionary<BlockPos, BlockPos> _hourBells = [];
    private readonly Dictionary<BlockPos, long> _pulledAt = [];
    private int _struckHour = -1;

    private bool UseBell(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        ushort held = s.Inventory.SelectedStack.Id;
        if (held == MusicIds.Block(MusicPart.BellRope) && !sneak) return LengthenRope(s, pos, block);
        if (BellAbove(pos, block) is not { } bell) return Reply(s, "An diesem Seil hängt keine Glocke.");
        if (sneak) return held == 0 && ToggleHours(s, bell);
        if (_tickCount < _pulledAt.GetValueOrDefault(bell)) return true;
        _pulledAt[bell] = _tickCount + (long)(MusicRules.PullEvery * TicksPerSecond);
        Toll(bell, 1);
        return true;
    }

    /// <summary>Die Glocke, zu der dieser Block gehört: sie selbst oder die am oberen Ende des Seils.</summary>
    private BlockPos? BellAbove(BlockPos pos, ushort block)
    {
        if (MusicIds.IsPart(block, MusicPart.TowerBell)) return MusicIds.Main(pos, block);
        for (int i = 1; i <= MusicRules.RopeMost; i++)
        {
            var p = pos.Offset(0, i, 0);
            ushort id = _world.GetBlock(p);
            if (MusicIds.IsPart(id, MusicPart.TowerBell)) return MusicIds.IsMain(id) ? p : null;
            if (!MusicIds.IsPart(id, MusicPart.BellRope)) return null;
        }
        return null;
    }

    /// <summary>Ein Stück Seil in der Hand verlängert das, was schon hängt, nach unten.</summary>
    private bool LengthenRope(PlayerSession s, BlockPos pos, ushort block)
    {
        if (BellAbove(pos, block) is not { } bell) return Reply(s, "An diesem Seil hängt keine Glocke.");
        var p = bell;
        int n = 0;
        do { p = p.Offset(0, -1, 0); n++; } while (MusicIds.IsPart(_world.GetBlock(p), MusicPart.BellRope) || MusicIds.IsPart(_world.GetBlock(p), MusicPart.RopeEnd));
        if (n > MusicRules.RopeMost) return Reply(s, "Länger darf das Seil nicht werden.");
        if (!FlatFree(p)) return Reply(s, "Darunter ist kein Platz mehr für das Seil.");
        if (KeptOffClaims(s, p, () => LengthenRope(s, pos, block))) return true;
        ushort end = MusicIds.Make(MusicPart.RopeEnd, MusicIds.Of(_world.GetBlock(bell)).Facing);
        SetSteamBlock(p, end);
        MusicPlaced(p, end);
        EmitPlaced(p, end);
        if (!Creative(s)) s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        return true;
    }

    private void Toll(BlockPos bell, int strokes)
    {
        foreach (var o in _players.Values)
            if ((o.Position - bell.Center).Length <= MusicRules.BellHearing) o.Conn.Send(new BellMsg(bell, (byte)strokes));
    }

    private bool ToggleHours(PlayerSession s, BlockPos bell)
    {
        if (_hourBells.Remove(bell)) return Reply(s, "Die Glocke schlägt die Stunden nicht mehr.");
        if (ClockNear(bell) is not { } clock) return Reply(s, $"Dafür braucht es eine Uhr im Umkreis von {MusicRules.ClockReach} Blöcken um die Glocke.");
        _hourBells[bell] = clock;
        return Reply(s, "Die Glocke schlägt jetzt die Stunden, nach der Uhr in der Nähe.");
    }

    private static bool IsClock(ushort id) => HouseIds.Is(id) && HouseIds.PartOf(id) is HousePart.WallClock or HousePart.TallClock;

    private BlockPos? ClockNear(BlockPos at)
    {
        const int r = MusicRules.ClockReach;
        BlockPos? best = null;
        double near = r + 0.5;
        for (int y = -r; y <= r; y++)
            for (int z = -r; z <= r; z++)
                for (int x = -r; x <= r; x++)
                {
                    double far = System.Math.Sqrt(x * x + y * y + z * z);
                    if (far < near && IsClock(_world.GetBlock(at.X + x, at.Y + y, at.Z + z))) (best, near) = (at.Offset(x, y, z), far);
                }
        return best;
    }

    private void TickBells()
    {
        int hour = (int)_calendar.HourOfDay;
        if (hour == _struckHour) return;
        bool next = _struckHour >= 0 && hour == (_struckHour + 1) % 24;
        _struckHour = hour;
        if (!next || _timeRate > 1) return; // gestellte Zeit und verschlafene Stunden schlägt sie nicht nach
        foreach (var (bell, clock) in _hourBells.ToList())
        {
            if (!_world.IsLoaded(bell.X, bell.Y, bell.Z) || !_world.IsLoaded(clock.X, clock.Y, clock.Z)) continue;
            if (!MusicIds.IsPart(_world.GetBlock(bell), MusicPart.TowerBell)) { _hourBells.Remove(bell); continue; }
            if (!IsClock(_world.GetBlock(clock)))
            {
                if (ClockNear(bell) is not { } other) { _hourBells.Remove(bell); continue; }
                _hourBells[bell] = other;
            }
            Toll(bell, MusicRules.Strokes(hour));
        }
    }

    public bool StrikesHoursForTest(BlockPos bell) => _hourBells.ContainsKey(bell);
}
