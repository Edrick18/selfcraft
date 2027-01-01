using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Ebbe und Flut beim Server (<see cref="Tides"/>): was sie freilegt. Auf trockengefallenem Grund nahe den Spielern liegen nach und nach ein paar Funde
/// (<see cref="SkyIds.IsFlotsam"/>); was niemand aufhebt, nimmt die Flut wieder mit. Sie zählen als Wasser, das Meer über ihnen bleibt, wie es ist.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Säulen je Spieler und Sekunde, im Umkreis, und so viele Funde höchstens in so weitem Umkreis.</summary>
    private const int ShoreSamples = 24, ShoreRadius = 40, FlotsamRoom = 4, FlotsamMost = 1;

    /// <summary>Für Tests und den Probelauf: der Wasserstand, mit dem der Server rechnet.</summary>
    public Tide TideForTest => _world.Tide;

    /// <summary>Antwort auf <c>/zeit</c>: dazu, wann das Meer wieder am höchsten oder niedrigsten steht.</summary>
    private string TimeAndTide()
    {
        var (rising, hours) = Tides.Turning(_calendar.TotalDays, _calendar.DaysPerMonth);
        double hour = (_calendar.HourOfDay + hours) % 24;
        string at = $"{(int)hour:00}:{(int)(hour % 1 * 60):00}";
        return rising
            ? $"{_calendar.DayOfMonth}. {_calendar.MonthName}, Jahr {_calendar.Year}, {_calendar.ClockText} Uhr ({GameCalendar.SeasonName(_calendar.Season)}). Nächste Flut um {at} Uhr."
            : $"{_calendar.DayOfMonth}. {_calendar.MonthName}, Jahr {_calendar.Year}, {_calendar.ClockText} Uhr ({GameCalendar.SeasonName(_calendar.Season)}). Nächste Ebbe um {at} Uhr.";
    }

    internal void TickShore()
    {
        if (_tickCount % TicksPerSecond != 0 || !_info.Settings.Tides) return;
        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            var at = s.Position.ToBlockPos();
            if (System.Math.Abs(at.Y - WorldConstants.SeaLevel) > 30) continue;
            for (int i = 0; i < ShoreSamples; i++) ShoreColumn(at.X + _rng.Next(-ShoreRadius, ShoreRadius + 1), at.Z + _rng.Next(-ShoreRadius, ShoreRadius + 1));
        }
    }

    /// <summary>Eine Säule im Watt: liegt der Grund trocken, kann dort etwas liegen bleiben; steht das Wasser darüber, geht es mit.</summary>
    private void ShoreColumn(int x, int z)
    {
        if (!_world.IsLoaded(x, WorldConstants.SeaLevel, z) || !Waters.IsSea(_world, x, WorldConstants.SeaLevel, z)) return;
        int y = WorldConstants.SeaLevel;
        while (y >= Tides.Lowest && BlockRegistry.IsLiquid(_world.GetBlock(x, y - 1, z))) y--;
        if (y < Tides.Lowest) return;
        var at = new BlockPos(x, y, z);
        ushort here = _world.GetBlock(at);
        double fill = Waters.Fill(_world, x, y, z);
        if (SkyIds.IsFlotsam(here))
        {
            if (fill > 0.5) SetPlant(at, BlockIds.Water);
            return;
        }
        if (here != BlockIds.Water || fill > 0 || _world.GetBlock(x, y - 1, z) is var ground && !MoreSands.IsSand(ground) && !MoreSands.IsGravel(ground) && !Soil.IsSoil(ground)) return;
        int near = 0;
        for (int dz = -FlotsamRoom; dz <= FlotsamRoom; dz++)
        for (int dx = -FlotsamRoom; dx <= FlotsamRoom; dx++)
        for (int dy = -1; dy <= 1; dy++)
            if (SkyIds.IsFlotsam(_world.GetBlock(x + dx, y + dy, z + dz)) && ++near >= FlotsamMost) return;
        double roll = _rng.NextDouble();
        SetPlant(at, roll < 0.45 ? SkyIds.LugCast : roll < 0.75 ? SkyIds.Cockles : SkyIds.Wrack);
    }

    /// <summary>Für Tests und den Probelauf: im Umkreis jede Säule einmal.</summary>
    public void ShoreForTest(BlockPos center, int radius) => RunOnTick(() =>
    {
        for (int dz = -radius; dz <= radius; dz++)
        for (int dx = -radius; dx <= radius; dx++)
            ShoreColumn(center.X + dx, center.Z + dz);
    });
}
