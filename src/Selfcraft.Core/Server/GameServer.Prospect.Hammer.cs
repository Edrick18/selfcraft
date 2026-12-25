using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Erzsuche mit dem Geologenhammer: Proben schlagen und den Fels abklopfen. Die Regeln stehen in <see cref="Prospecting"/>.</summary>
public sealed partial class GameServer
{
    /// <summary>Was ein Spieler mit dem Geologenhammer angefangen hat; wird nicht gespeichert.</summary>
    private sealed class HammerWork
    {
        public readonly List<BlockPos> Samples = new();
        public long SampleAt; // Takt der letzten Probe
        public long ReadyAt;  // ab diesem Takt zählt der nächste Schlag
    }

    private readonly Dictionary<int, HammerWork> _hammers = new();

    private void HandleHammer(PlayerSession s, HammerStrikeMsg m)
    {
        if (s.Dead || s.SleepPos is not null || ProspectItems.HammerMetal(s.Inventory.SelectedStack.Id) is not { } metal || !InReach(s, m.Pos)) return;
        ushort block = _world.GetBlock(m.Pos);
        if (!Prospecting.IsHammerRock(block) || m.Face > 5) return;
        var (nx, ny, nz) = PowerNet.Dirs[m.Face];
        if (BlockRegistry.IsOpaque(_world.GetBlock(m.Pos.Offset(nx, ny, nz)))) return; // diese Seite liegt gar nicht frei
        if (!_hammers.TryGetValue(s.Id, out var work)) _hammers[s.Id] = work = new HammerWork();
        if (_tickCount < work.ReadyAt) return;
        work.ReadyAt = _tickCount + (long)((m.Tap ? Prospecting.TapPause : Prospecting.StrikePause) * TicksPerSecond) - 2; // zwei Takte Luft für die Leitung
        var at = Prospecting.HitPoint(m.Pos, m.Face);

        if (m.Tap)
        {
            EmitSound(Sounds.Tap(Prospecting.ToneAt(Prospecting.NearestOre(_world, m.Pos, Prospecting.TapRange(metal)))), at);
            WearSelected(s);
            return;
        }

        if (work.Samples.Count > 0 && !Prospecting.InSpread(work.Samples[0], m.Pos.X, m.Pos.Z)) work.Samples.Clear(); // eine andere Gegend: von vorn
        // Zu nah an der letzten Stelle, oder gesetzter Stein: Der Hammer prallt ab, das kostet nichts
        if (Prospecting.TooClose(work.Samples, m.Pos) || !HasGrown(m.Pos, block))
        {
            EmitSound(Sound.RockBounce, at);
            s.Conn.Send(new HammerStateMsg([.. work.Samples], true, []));
            return;
        }
        work.Samples.Add(m.Pos);
        work.SampleAt = _tickCount;
        EmitSound(Sound.RockChip, at);
        byte[] levels = [];
        if (work.Samples.Count >= Prospecting.HammerSamples)
        {
            var (x, z) = Prospecting.Middle(work.Samples);
            levels = TracesAt(x, z);
            RecordSample(s, _lastSample[s.Id] = new OreSample(SampleSource.Hammer, x, z, levels));
        }
        s.Conn.Send(new HammerStateMsg([.. work.Samples], false, levels));
        if (levels.Length > 0) work.Samples.Clear(); // der nächste Schlag beginnt eine neue Reihe
        WearSelected(s);
    }

    /// <summary>Jede Sekunde: Eine angefangene Reihe verfällt, wenn der Spieler die Gegend verlässt oder zu lange wartet.</summary>
    private void TickHammers()
    {
        if (_hammers.Count == 0 || _tickCount % TicksPerSecond != 0) return;
        foreach (int id in _hammers.Keys.Where(id => !_players.ContainsKey(id)).ToList()) _hammers.Remove(id);
        foreach (var (id, work) in _hammers)
        {
            if (work.Samples.Count == 0) continue;
            var s = _players[id];
            if (_tickCount - work.SampleAt <= Prospecting.SampleWait * TicksPerSecond && Prospecting.StaysNear(work.Samples[0], s.Position)) continue;
            work.Samples.Clear();
            s.Conn.Send(new HammerStateMsg([], false, []));
        }
    }

    private readonly Dictionary<int, OreSample> _lastSample = new();

    /// <summary>Für Tests und den Probelauf: die letzte Probe dieses Spielers aus Waschpfanne oder Geologenhammer, oder null.</summary>
    public OreSample? LastSampleForTest(string name)
    {
        OreSample? sample = null;
        RunOnTick(() => sample = _players.Values.FirstOrDefault(p => p.Name == name) is { } s ? _lastSample.GetValueOrDefault(s.Id) : null);
        return sample;
    }

    /// <summary>Für Tests: Die letzte Probe ist um so viele Sekunden älter.</summary>
    public void AgeHammerSamplesForTest(string name, double seconds) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s && _hammers.TryGetValue(s.Id, out var work)) work.SampleAt -= (long)(seconds * TicksPerSecond);
    });

    /// <summary>Für Tests und den Probelauf: Steht hier noch der Fels, den die Welt wachsen ließ?</summary>
    public bool IsGrownRockForTest(BlockPos pos)
    {
        bool grown = false;
        RunOnTick(() => grown = _world.GetBlock(pos) is var block && Prospecting.IsHammerRock(block) && HasGrown(pos, block));
        return grown;
    }
}
