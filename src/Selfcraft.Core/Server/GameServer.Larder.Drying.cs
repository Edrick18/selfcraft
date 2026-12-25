using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Trocknen: Das Gestell ist ein Behälter ohne Fenster wie das Räuchergestell und merkt sich seine Stücke ebenso (<see cref="SmokeState"/>, ohne Pfanne).
/// Gezählt wird nach dem Kalender. Wetter und Temperatur hängen nur von der Zeit ab, darum lassen sie sich für die Zeit nachrechnen, in der niemand in der
/// Nähe war. Wie alt die Stücke werden, führt das Gestell selbst und nicht <see cref="TickSpoilage"/>: Was trocknet, altert nicht, was nass hängt oder
/// fertig ist, schon.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>In so langen Schritten (Spielstunden) wird nachgeholt.</summary>
    private const double DryStepHours = 1;

    private readonly Dictionary<BlockPos, DryView> _dryShown = new();

    // ---------------- Setzen ----------------

    private bool PlaceDryRack(BlockPos pos, ushort item, int look, ref ushort? id)
    {
        if (!Larder.IsDryRack(item)) return false;
        bool Beside(int axis) => ((int[])[-1, 1]).Any(step => _world.GetBlock(Larder.DryNeighbor(pos, axis, step)) is var n && Larder.IsDryRack(n) && Larder.DryAxis(n) == axis);
        int axis = look & 1; // die Stangen liegen quer zum Blick
        if (!Beside(axis) && Beside(axis ^ 1)) axis ^= 1; // am Ende einer Reihe geht sie weiter
        id = Larder.DryRackFor(_world, pos, axis);
        return true;
    }

    private void DryPlaced(BlockPos pos, ushort id)
    {
        if (!Larder.IsDryRack(id) || ContainerAt(pos) is not { } c) return;
        c.Timer = _calendar.TotalDays;
        JoinDryNeighbors(pos);
        TickDryRack(c);
    }

    /// <summary>Kommt ein Gestell dazu oder weg, bekommen die Nachbarn in der Reihe ihren Pfosten ab oder wieder.</summary>
    private void JoinDryNeighbors(BlockPos pos)
    {
        for (int axis = 0; axis < 2; axis++)
            foreach (int step in (int[])[-1, 1]) JoinDryRack(Larder.DryNeighbor(pos, axis, step));
    }

    private void JoinDryRack(BlockPos pos)
    {
        ushort id = _world.GetBlock(pos);
        if (!Larder.IsDryRack(id)) return;
        int axis = Larder.DryAxis(id);
        foreach (int step in (int[])[-1, 1])
            if (Larder.DryNeighbor(pos, axis, step) is var n && !_world.IsLoaded(n.X, n.Y, n.Z)) return;
        SetSmokeBlock(pos, Larder.DryRackFor(_world, pos, axis));
    }

    // ---------------- Takt ----------------

    private void TickDrying()
    {
        if (_tickCount % (TicksPerSecond * SmokeCheckSeconds) != 0 || _containers.Count == 0 && _dryShown.Count == 0) return;
        foreach (var c in _containers.Values.Where(c => c.Kind == ContainerKind.DryRack).ToList())
        {
            if (!_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)) continue; // die Zeit läuft weiter, gezählt wird beim nächsten Mal
            if (Larder.IsDryRack(_world.GetBlock(c.Pos))) TickDryRack(c);
            else _containers.Remove(c.Pos);
        }
        foreach (var pos in _dryShown.Keys.Where(p => !_containers.ContainsKey(p)).ToList())
        {
            _dryShown.Remove(pos);
            SendToAll(new DryStateMsg(pos, null));
        }
    }

    private void TickDryRack(BlockContainer c)
    {
        var dry = c.Smoke ??= new SmokeState();
        if (dry.LookedAt < 0 || _tickCount - dry.LookedAt >= SmokeLookSeconds * TicksPerSecond)
        {
            if (DrySpaceAt(c.Pos) is { } space) (dry.Space, dry.LookedAt) = (space, _tickCount);
            JoinDryRack(c.Pos);
        }
        double now = _calendar.TotalDays, from = c.Timer <= 0 ? now : c.Timer;
        c.Timer = now;
        for (double end; from < now && c.Slots.Any(s => !s.IsEmpty && (Farming.IsPerishable(s.Id) || Larder.DryJobFor(s.Id) is not null)); from = end)
        {
            end = System.Math.Min(now, from + DryStepHours / 24);
            var (temperature, precipitation) = DryAirAt(c.Pos, dry.Space, (from + end) / 2);
            DryStep(c, dry, from, (end - from) * 24, temperature, Larder.DryRate(dry.Space, temperature, precipitation));
        }
        ShowDrying(c);
    }

    /// <summary>Wie viel Luft und wie viel Regen an das Gestell kommt; null, solange die Umgebung noch nicht ganz geladen ist.</summary>
    private SmokeSpace? DrySpaceAt(BlockPos pos)
    {
        bool covered = false;
        for (int y = pos.Y + 1; y < WorldConstants.WorldHeight && !covered; y++)
        {
            if (!_world.IsLoaded(pos.X, y, pos.Z)) return null;
            covered = Weather.StopsRain(_world.GetBlock(pos.X, y, pos.Z));
        }
        if (!covered) return SmokeSpace.Open;
        if (Rooms.Find(_world, pos, _smokeCells).IsRoom) return SmokeSpace.Closed;
        return _smokeCells.Any(q => !_world.IsLoaded(q.X, q.Y, q.Z)) ? null : SmokeSpace.Roofed;
    }

    /// <summary>Temperatur und Niederschlag am Gestell zu dieser Zeit (Spieltage), auch in der Vergangenheit.</summary>
    private (double Temperature, float Precipitation) DryAirAt(BlockPos pos, SmokeSpace space, double time)
    {
        _stepCalendar ??= new GameCalendar(_calendar.DayLengthMinutes, _calendar.DaysPerMonth);
        _stepCalendar.TotalDays = time;
        double outside = AirTemperatureForTest ?? _climate.Temperature(pos.X, pos.Y, pos.Z, _stepCalendar);
        // drinnen die Luft des Raums, wie bei jedem Vorrat (Keller, Klimagerät)
        return (space == SmokeSpace.Closed && AirTemperatureForTest is null ? StoreClimate(pos).Temperature : outside,
            Weather.At(FrontAt(time), RainAt(pos.X, pos.Z), outside, _weatherForce).Precipitation);
    }

    /// <summary>
    /// Ein Schritt ab <paramref name="from"/> (Spieltage), in dem das Wetter gleich bleibt. Was trocknet, wird nicht älter; Nasses und Fertiges altert wie
    /// in jedem Behälter nach der Temperatur.
    /// </summary>
    private void DryStep(BlockContainer c, SmokeState dry, double from, double hours, double temperature, double rate)
    {
        float speed = _info.Settings.FoodSpoilSpeed;
        double start = from * Farming.MinutesPerDay, minutes = hours * 60, spared = minutes * (1 - Farming.PerishRate(temperature));
        int Stamp(ushort id, double at) => speed <= 0 ? 0 : (int)System.Math.Min(int.MaxValue, at + Farming.ShelfLifeDays(id) * Farming.MinutesPerDay / speed);
        // Der Verfallszeitpunkt zählt ganze Minuten; die Bruchteile hebt sich das Gestell auf, für Rohes und Fertiges getrennt
        c.Progress += rate > 0 ? minutes : spared;
        c.Progress2 += spared;
        int raw = (int)System.Math.Truncate(c.Progress), done = (int)System.Math.Truncate(c.Progress2);
        c.Progress -= raw;
        c.Progress2 -= done;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            var s = c.Slots[i];
            var job = s.IsEmpty ? null : Larder.DryJobFor(s.Id);
            bool perishes = !s.IsEmpty && Farming.IsPerishable(s.Id); // ein Stab oder Pulverkuchen verdirbt nicht, trocknet aber genauso
            if (!perishes && job is null) continue;
            if (perishes && !Farming.IsStamped(s)) s = s with { Data = Stamp(s.Id, start) };
            if (job is not null && rate > 0)
            {
                double left = (job.Hours - dry.Hours[i]) / rate;
                dry.Hours[i] = System.Math.Min(job.Hours, dry.Hours[i] + hours * rate);
                if (left <= hours + 1e-6)
                {
                    c.Slots[i] = Larder.Dried(s) with { Data = Farming.IsPerishable(job.Dried) ? Stamp(job.Dried, start + left * 60) : 0 };
                    continue;
                }
            }
            if (perishes && speed > 0)
            {
                s = s with { Data = (int)System.Math.Clamp((long)s.Data + (job is null ? done : raw), 1, int.MaxValue - 8) };
                if (start + minutes >= s.Data) s = Farming.Spoiled(s);
            }
            c.Slots[i] = s;
        }
    }

    // ---------------- Bedienen ----------------

    private bool UseDryRack(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!Larder.IsDryRack(id)) return false;
        if (ContainerAt(pos) is not { } c) return true;
        TickDryRack(c);
        if (!UseRack(s, c, sneak)) return true; // aufhängen und abnehmen wie am Räuchergestell (GameServer.Larder.Smoke.cs)
        SendInventory(s);
        EmitSound(Sound.TrapCreak, pos.Center, 0.5f, 1.25f); // die Äste knarren leise
        ShowDrying(c);
        return true;
    }

    // ---------------- Zeigen ----------------

    /// <summary>Was an den Stangen zu sehen ist: das Stück, wie es roh war, und wie weit es ist (<see cref="Larder.HangingStage"/>).</summary>
    private static ItemStack[] DryDisplay(BlockContainer c)
    {
        if (c.IsEmpty) return [];
        var shown = new ItemStack[c.Slots.Length];
        for (int i = 0; i < shown.Length; i++)
        {
            var s = c.Slots[i];
            var raw = c.Smoke?.Raw[i] ?? ItemStack.Empty;
            shown[i] = s.IsEmpty ? ItemStack.Empty
                : Larder.DryJobFor(s.Id) is { } job ? Larder.Hanging(s, Larder.StageOf((c.Smoke?.Hours[i] ?? 0) / job.Hours))
                : !raw.IsEmpty && Larder.DryJobFor(raw.Id)?.Dried == s.Id ? Larder.Hanging(raw, Larder.SmokeStages - 1)
                : s with { Data = 0, Extra = 0 }; // verdorben
        }
        return shown;
    }

    private DryView DryViewOf(BlockContainer c)
    {
        if (c.IsEmpty) return default;
        var dry = c.Smoke ??= new SmokeState();
        int done = 0;
        bool still = dry.Space == SmokeSpace.Closed;
        double next = double.MaxValue;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            if (c.Slots[i].IsEmpty) continue;
            if (Larder.DryJobFor(c.Slots[i].Id) is { } job) next = System.Math.Min(next, job.Hours - dry.Hours[i]);
            else if (c.Slots[i].Id != ItemIds.Rot) done++;
        }
        if (next == double.MaxValue) return done > 0 ? new(DryStand.Done, Done: done, Still: still) : new(DryStand.Spoiled, Still: still);
        var (temperature, precipitation) = DryAirAt(c.Pos, dry.Space, _calendar.TotalDays);
        double rate = Larder.DryRate(dry.Space, temperature, precipitation);
        if (rate <= 0) return new(DryStand.Wet, Done: done);
        var stand = still ? DryStand.StillAir : precipitation > 0 ? DryStand.DampAir : DryStand.Drying;
        return new(stand, (int)System.Math.Round(next / rate, MidpointRounding.AwayFromZero), done, still);
    }

    /// <summary>Allen den neuen Stand melden, wenn er sich geändert hat.</summary>
    private void ShowDrying(BlockContainer c)
    {
        var view = DryViewOf(c);
        if (_dryShown.TryGetValue(c.Pos, out var old) && old == view) return;
        _dryShown[c.Pos] = view;
        SendToAll(new DryStateMsg(c.Pos, view));
    }

    private void SendDrying(PlayerSession s)
    {
        foreach (var (pos, view) in _dryShown) s.Conn.Send(new DryStateMsg(pos, view));
    }

    // ---------------- Für Tests ----------------

    /// <summary>
    /// Für Tests: was an den Plätzen hängt, wie viele Stunden es schon trocknet, wie viel Luft herankommt und der Stand, alles bis zu diesem Augenblick
    /// gerechnet; null, wenn dort keines steht. Die Zeit stellt <see cref="PassDaysForTest"/> vor.
    /// </summary>
    public (ItemStack[] Slots, double[] Hours, SmokeSpace Space, DryView View)? DryForTest(BlockPos pos)
    {
        (ItemStack[], double[], SmokeSpace, DryView)? result = null;
        RunOnTick(() =>
        {
            if (!Larder.IsDryRack(_world.GetBlock(pos)) || ContainerAt(pos) is not { } c) return;
            if (c.Smoke is { } dry) dry.LookedAt = -1;
            TickDryRack(c);
            result = ([.. c.Slots], [.. c.Smoke!.Hours], c.Smoke.Space, DryViewOf(c));
        });
        return result;
    }

    /// <summary>Für den Probelauf: hängt das an das Gestell, ohne Hand und Maus.</summary>
    public void HangForTest(BlockPos pos, params ItemStack[] items) => RunOnTick(() =>
    {
        if (!Larder.IsDryRack(_world.GetBlock(pos)) || ContainerAt(pos) is not { } c) return;
        for (int i = 0; i < items.Length; i++) c.Slots[i] = items[i];
        TickDryRack(c); // gezeigt wird es mit dem nächsten Takt der Anzeige
    });

    /// <summary>Für den Probelauf: Alles an diesem Gestell hing schon diesen Anteil seiner Zeit (1 = fertig).</summary>
    public void SetDriedForTest(BlockPos pos, double share) => RunOnTick(() =>
    {
        if (!_containers.TryGetValue(pos, out var c) || c.Smoke is not { } dry) return;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            if (c.Slots[i].IsEmpty || Larder.DryJobFor(c.Slots[i].Id) is not { } job) continue;
            dry.Hours[i] = job.Hours * share;
            if (share >= 1) c.Slots[i] = Larder.Dried(c.Slots[i]) with { Data = 0 };
        }
        ShowDrying(c);
    });
}
