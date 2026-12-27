using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Einschlagende Blitze (Paket Modes), wie in Vintage Story: Im Gewitter schlägt es ab und zu im Umkreis eines Spielers ein. Jeder in acht
// Blöcken Abstand nimmt Schaden, ein Blitzableiter lenkt Blitze der Umgebung auf sich, und mit der Welteinstellung „Blitzfeuer“ kann
// Brennbares am Einschlag Feuer fangen.
public sealed partial class GameServer
{
    /// <summary>So oft im Mittel je Sekunde schlägt es ein, solange bei jemandem ein Gewitter tobt.</summary>
    public const double BoltsPerSecond = 0.1;

    /// <summary>Einschläge liegen so weit um einen Spieler verstreut.</summary>
    private const int BoltSpread = 200;

    /// <summary>Wie in VS: Wer näher ist, nimmt Schaden.</summary>
    public const double BoltReach = 8;

    public const float BoltDamage = 6;

    /// <summary>Höchste Reichweite eines Blitzableiters.</summary>
    public const int RodReachMost = 40;

    private readonly HashSet<BlockPos> _rods = new();

    private void TrackRod(BlockPos pos, ushort id)
    {
        if (id == ModeBlocks.Rod) _rods.Add(pos);
        else if (_rods.Count > 0) _rods.Remove(pos);
    }

    private void TickBolts()
    {
        if (_tickCount % TicksPerSecond != 0 || _players.Count == 0 || _rng.NextDouble() >= BoltsPerSecond) return;
        var under = _players.Values.Where(s => !s.Dead && WeatherAt((int)System.Math.Floor(s.Position.X), (int)System.Math.Floor(s.Position.Y), (int)System.Math.Floor(s.Position.Z)).Thunder).ToList();
        if (under.Count == 0) return;
        var near = under[_rng.Next(under.Count)].Position.ToBlockPos();
        for (int attempt = 0, spread = BoltSpread; attempt < 8; attempt++, spread = System.Math.Max(16, spread * 2 / 3))
        {
            int x = near.X + _rng.Next(-spread, spread + 1), z = near.Z + _rng.Next(-spread, spread + 1);
            if (!_world.IsLoaded(x, 0, z)) continue;
            BoltAt(x, z);
            return;
        }
    }

    /// <summary>Ein Blitz schlägt in dieser Säule ein, oder in einen Blitzableiter in der Nähe.</summary>
    private void BoltAt(int x, int z)
    {
        int y = Weather.CoverY(_world, x, z);
        if (y < 0) return;
        var hit = RodFor(new BlockPos(x, y, z)) ?? new BlockPos(x, y, z);
        var at = new Vec3d(hit.X + 0.5, hit.Y + 1, hit.Z + 0.5);
        var news = new LightningMsg(at);
        foreach (var s in _players.Values)
            if ((s.Position - at).Length < 2 * BoltSpread) SendContent(s.Id, news);

        foreach (var s in _players.Values.ToList())
            if (!s.Dead && !Untouchable(s) && (s.Position - at).Length < BoltReach) HurtPlayer(s, BoltDamage, DamageCause.Lightning);
        foreach (var e in _entities.All.ToList())
        {
            if (e.Removed || e.Def is not { } def || e.Brain is not { } b || (e.Body.Position - at).Length >= BoltReach) continue;
            if (b.Sleep > 0 || b.Doze > 0) WakeCreature(e, b);
            e.Health -= BoltDamage;
            TellHurt(e);
            b.FleeTime = 6;
            b.FleeFrom = at;
            if (e.Health <= 0) CreatureDies(e, def);
        }
        if (_rods.Contains(hit)) return; // der Ableiter führt den Blitz in den Boden
        LightningKindles(hit);
    }

    /// <summary>
    /// Der Blitzableiter, der den Einschlag anzieht: Er steht zuoberst in seiner Säule und reicht umso weiter, je höher er über dem Einschlag
    /// steht (wie in VS: 2·(5 + Höhenunterschied), höchstens 40 Blöcke). Bei mehreren der höchste.
    /// </summary>
    private BlockPos? RodFor(BlockPos impact)
    {
        BlockPos? best = null;
        foreach (var rod in _rods.ToList())
        {
            if (_world.IsLoaded(rod.X, rod.Y, rod.Z) && _world.GetBlock(rod) != ModeBlocks.Rod) { _rods.Remove(rod); continue; }
            if (!_world.IsLoaded(rod.X, rod.Y, rod.Z) || Weather.CoverY(_world, rod.X, rod.Z) != rod.Y) continue;
            int reach = System.Math.Min(RodReachMost, 2 * (5 + rod.Y - impact.Y));
            double dx = rod.X - impact.X, dz = rod.Z - impact.Z;
            if (dx * dx + dz * dz <= reach * reach && (best is not { } b || rod.Y > b.Y)) best = rod;
        }
        return best;
    }

    private void LightningKindles(BlockPos impact)
    {
        if (!_info.Settings.LightningFires) return;
        var target = impact.Offset(_rng.Next(2) - 1, _rng.Next(2) - 1, _rng.Next(2) - 1);
        if (Blazes.Burnable(_world.GetBlock(target))) Kindle(target, FireRules.BlazeReach, lightning: true);
    }

    /// <summary>Für Tests und den Probelauf: ein Blitz in diese Säule, auf dem Server-Thread.</summary>
    public void StrikeForTest(int x, int z) => RunOnTick(() => BoltAt(x, z));
}
