using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Monster meiden das Licht (<see cref="Darkness"/>): Sie jagen nur, wer im Dunkeln steht, betreten kein Licht, laufen aus ihm heraus und
/// lauern am Rand, solange jemand im Licht steht. Wer eines trifft, macht es wütend: Dann folgt es ihm auch ins Licht (<see cref="FuriousAt"/>).
/// Tiere und Raubtiere stört Licht nicht.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So weit (Blöcke) spüren Monster einen Spieler.</summary>
    private const double MonsterSense = 16;

    /// <summary>Nachdem das Ziel ins Licht getreten ist, sucht das Monster so lange (Sekunden) kein neues: sonst zuckte es am Rand hin und her.</summary>
    private const double WarySeconds = 0.8;

    /// <summary>So weit (Blöcke) folgt ein Monster seinem Ziel.</summary>
    private const double MonsterFollows = 24;

    /// <summary>In vollem Licht tut es einem wütenden Monster alle so viele Sekunden weh.</summary>
    private const double BurnEvery = 2;

    /// <summary>So lange (Sekunden) flieht ein Monster, das jemand aus dem Licht heraus trifft, der zu weit weg ist, um auf ihn loszugehen.</summary>
    private const double LightHitFleeSeconds = 6;

    /// <summary>Lauern: Mindestabstand zum Spieler, so lange (Sekunden) wartet es auf ihn, so lange danach mindestens lässt es ihn in Ruhe.</summary>
    private const double LurkDistance = 5, LurkSeconds = 25, BoredSeconds = 20;

    /// <summary>So weit (Blöcke) sucht ein Monster im Licht nach einer dunklen Stelle.</summary>
    private const int ShelterRadius = 12;

    // ---------------- Wie hell ist es? ----------------

    // Das Licht der Welt in Würfeln aus 16³ Stellen, gerechnet mit gerade so viel Rand, dass jeder Wert über der Grenze stimmt: Licht 16
    // reicht mit mehr als MaxLight nur noch LightRim Blöcke weit. Werte darunter können zu niedrig sein, dort ist es ohnehin dunkel genug.
    private const int LightCoreShift = 4, LightCore = 1 << LightCoreShift, LightRim = LightRegion.MaxEmission - Darkness.MaxLight - 1;
    private const int LightCheckTicks = 4;                                                 // so oft wird nachgesehen, ob sich Blöcke geändert haben
    private const int LightDayTicks = 5 * TicksPerSecond, LightNightTicks = 20 * TicksPerSecond; // spätestens dann neu: Dächer weit darüber, Gemeißeltes

    private sealed class LightPatch(LightRegion region, long tick)
    {
        public LightRegion Region { get; set; } = region;
        public long Computed { get; set; } = tick;
        public long Checked { get; set; } = tick;
        public long Used { get; set; } = tick;
    }

    private readonly Dictionary<(int X, int Y, int Z), LightPatch> _lightPatches = new();
    private readonly List<(Vec3d At, int Level)> _handLights = [];
    private double _daylightNow;

    /// <summary>Tageshelligkeit und die Lichter in den Händen und an der Stirn aller Spieler für diesen Takt.</summary>
    private void RefreshDarkness()
    {
        _daylightNow = _calendar.Daylight;
        _handLights.Clear();
        foreach (var s in _players.Values)
            if (!s.Dead && !Spectating(s) && System.Math.Max(System.Math.Max(Outfit.HeadLight(s.Armor), GunStats.LampLevel(s.Inventory.SelectedStack, _guns)),
                    System.Math.Max(BlockRegistry.Emission(s.Inventory.SelectedStack.Id), BlockRegistry.Emission(s.OffHand.Id))) is > 0 and var level)
                _handLights.Add((s.Position, level));
        _handLights.AddRange(MountLanterns()); // Content/Riding
        _handLights.AddRange(BoatLanterns()); // GameServer.Boats.Lantern.cs
        if (_tickCount % (10 * TicksPerSecond) != 0) return;
        foreach (var (key, patch) in _lightPatches.ToList())
            if (_tickCount - patch.Used > 10 * TicksPerSecond) _lightPatches.Remove(key);
    }

    /// <summary>Licht der Welt an einem Block; genau, sobald es über <see cref="Darkness.MaxLight"/> liegt.</summary>
    private double WorldLight(BlockPos p)
    {
        if (p.Y < 0) return 0;
        if (p.Y >= WorldConstants.WorldHeight) return Darkness.Light(LightRegion.MaxLight, _daylightNow, 0);
        var key = (p.X >> LightCoreShift, p.Y >> LightCoreShift, p.Z >> LightCoreShift);
        if (!_lightPatches.TryGetValue(key, out var patch))
            _lightPatches[key] = patch = new LightPatch(ComputePatch(key), _tickCount);
        else if (_tickCount - patch.Checked >= LightCheckTicks)
        {
            patch.Checked = _tickCount;
            var now = CopyPatch(key);
            bool sun = LightRegion.MaxLight * _daylightNow > Darkness.MaxLight;
            if (_tickCount - patch.Computed >= (sun ? LightDayTicks : LightNightTicks) || !now.Blocks.AsSpan().SequenceEqual(patch.Region.Blocks))
            {
                now.ComputeLight(_world);
                patch.Region = now;
                patch.Computed = _tickCount;
            }
        }
        patch.Used = _tickCount;
        return Darkness.Light(patch.Region.SkyAt(p.X, p.Y, p.Z), _daylightNow, patch.Region.BlockLightAt(p.X, p.Y, p.Z));
    }

    private LightRegion CopyPatch((int X, int Y, int Z) key)
    {
        const int size = LightCore + 2 * LightRim;
        return LightRegion.Copy(_world, (key.X << LightCoreShift) - LightRim, (key.Y << LightCoreShift) - LightRim, (key.Z << LightCoreShift) - LightRim, size, size, size);
    }

    private LightRegion ComputePatch((int X, int Y, int Z) key)
    {
        var region = CopyPatch(key);
        region.ComputeLight(_world);
        return region;
    }

    /// <summary>
    /// Licht, in dem ein Körper mit den Füßen an <paramref name="feet"/> steht: an den Füßen oder <paramref name="top"/> Blöcke darüber, was
    /// heller ist, mit den Fackeln und Lampen in den Händen der Spieler.
    /// </summary>
    private double BodyLight(Vec3d feet, double top)
    {
        double light = System.Math.Max(WorldLight((feet + new Vec3d(0, 0.1, 0)).ToBlockPos()), WorldLight((feet + new Vec3d(0, top, 0)).ToBlockPos()));
        foreach (var (at, level) in _handLights) light = System.Math.Max(light, Darkness.HandLight(level, (at - feet).Length));
        return light;
    }

    /// <summary>So hoch über den Füßen zählt das Licht bei einem Monster noch: am Kopf, beim niedrigen Klüftling im Block darüber.</summary>
    private static double LightTop(CreatureDef def) => System.Math.Max(1.1, def.Height * 0.85);

    /// <summary>Steht der Spieler im Licht? Dann ist er vor Monstern sicher, außer vor einem, das er gerade getroffen hat.</summary>
    private bool InLight(PlayerSession s) => !Darkness.Is(BodyLight(s.Position, PlayerBody.EyeHeight));

    /// <summary>Schützt das Licht den Spieler vor diesem Monster?</summary>
    private bool LightGuards(PlayerSession s, ServerEntity from) => !(from.Brain is { Fury: > 0 } b && b.FuryAt == s.Id) && InLight(s);

    /// <summary>
    /// Der Spieler, der das Monster getroffen hat und auf den es deshalb auch im Licht losgeht. Die Wut vergeht nach einer Weile, oder wenn er
    /// tot oder zu weit weg ist; wer sich erschreckt hat (Huscher, wenn einer fällt), ist nicht mehr wütend.
    /// </summary>
    private PlayerSession? FuriousAt(CreatureBrain b, Vec3d pos)
    {
        if (b.Fury > 0 && b.FleeTime <= 0 && b.FuryAt is { } id && _players.TryGetValue(id, out var s) && !Unseen(s)
            && HorizontalDistance(s.Position, pos) <= MonsterFollows) return s;
        b.Fury = b.Burnt = 0;
        b.FuryAt = null;
        return null;
    }

    /// <summary>
    /// Ein wütendes Monster steht im Licht: Es verbrennt langsam, je heller, desto schneller. Falsch, wenn es daran gestorben ist; dann bleibt
    /// seine Beute liegen, als hätte sein Angreifer es erschlagen.
    /// </summary>
    private bool Burn(ServerEntity e, CreatureDef def, CreatureBrain b, double light, PlayerSession foe)
    {
        b.Burnt += Dt * Darkness.Pain(light);
        if (b.Burnt < BurnEvery) return true;
        b.Burnt -= BurnEvery;
        e.Health -= (float)(def.Health * Darkness.BurnPerSecond * BurnEvery);
        TellHurt(e);
        if (e.Health > 0) return true;
        CreatureDies(e, def);
        if (e.Kind == EntityKind.Scurrier) FrightenPack(e, foe);
        return false;
    }

    /// <summary>Der nächste Spieler im Dunkeln.</summary>
    private PlayerSession? NearestInTheDark(Vec3d pos, double within)
    {
        PlayerSession? best = null;
        foreach (var s in _players.Values)
        {
            if (Unseen(s) || (s.Position - pos).Length is var d && (d > within || d > MudSense && Muddy(s)) || InLight(s)) continue; // Schlicktarnung: GameServer.MonsterLoot.cs
            within = d;
            best = s;
        }
        return best;
    }

    // ---------------- Verhalten ----------------

    private void ThinkMonster(ServerEntity e, CreatureDef def, CreatureBrain b, CreatureHostility hostility)
    {
        var pos = e.Body.Position;
        double top = LightTop(def);
        double here = BodyLight(pos, top);
        bool lit = !Darkness.Is(here);
        b.Wary -= Dt;
        b.Bored -= Dt;
        b.PathWait -= Dt;
        b.SideHold -= Dt;
        b.Fury -= Dt;
        var foe = FuriousAt(b, pos);
        if (foe is not null)
        {
            b.Path = null;
            if (lit && !Burn(e, def, b, here, foe)) return;
        }

        // Ziel ist nur, wer im Dunkeln steht. Wer ins Licht tritt, wird sofort in Ruhe gelassen, außer er hat das Monster gerade getroffen
        PlayerSession? target = b.TargetPlayer is { } tid && _players.TryGetValue(tid, out var tp) && !Unseen(tp) ? tp : null;
        if (target is not null && HorizontalDistance(target.Position, pos) > MonsterFollows) target = null;
        if (target is not null && InLight(target)) { target = null; b.Wary = WarySeconds; }
        if (target is null && hostility == CreatureHostility.Aggressive && b.Wary <= 0) target = NearestInTheDark(pos, MonsterSense);
        if (b.Quarry is not null && b.FleeTime <= 0 && hostility == CreatureHostility.Aggressive) target ??= Remembered(b, pos); // GameServer.Monsters.cs
        if (lit || b.Path is not null || b.FleeTime > 0 || hostility == CreatureHostility.Off && !b.Provoked) target = null;
        target = foe ?? target;
        b.TargetPlayer = target?.Id;
        if (target is null) b.TargetDistance = double.PositiveInfinity;
        else b.LurkTime = b.Bored = 0;
        if (target is null || b.Stun > 0) b.WindUp = 0; // aus dem Ausholen wird nichts

        if (NewMonsters.Is(def.Kind)) TickQuirk(e, def, b, target is not null); // GameServer.NewMonsters.cs
        double wishX = 0, wishZ = 0, speed = 0;
        if (b.Stun > 0)
        {
            // Nach einem Treffer kurz benommen.
        }
        else if (foe is null && (lit || b.Path is not null)) speed = Hide(e, def, b, lit, top, ref wishX, ref wishZ);
        else if (target is not null)
        {
            speed = LuredTo(e, def, b, foe) is { } urn ? BreakLure(e, def, b, urn, ref wishX, ref wishZ) : Hunt(e, def, b, target, ref wishX, ref wishZ); // Lockurne: GameServer.MonsterLoot.cs
            if (foe is null) StayInTheDark(e, b, here, top, around: true, ref wishX, ref wishZ, ref speed);
        }
        else if (b.FleeTime > 0 && b.FleeFrom is { } from)
        {
            speed = RunFrom(e, def, from, ref wishX, ref wishZ);
            StayInTheDark(e, b, here, top, around: true, ref wishX, ref wishZ, ref speed);
        }
        else if (b.Bored <= 0 && hostility == CreatureHostility.Aggressive && NearestPlayer(pos, MonsterSense) is { } watched)
            speed = StaysPut(def, b) ? 0 : Lurk(e, def, b, watched, here, top, ref wishX, ref wishZ);
        else
        {
            b.LurkTime = System.Math.Max(0, b.LurkTime - Dt);
            var before = b.WanderTarget;
            speed = StaysPut(def, b) ? 0 : Wander(e, def, b, ref wishX, ref wishZ);
            if (b.WanderTarget is { } goal && goal != before && !Darkness.Is(BodyLight(goal, top))
                || !StayInTheDark(e, b, here, top, around: false, ref wishX, ref wishZ, ref speed))
            {
                b.WanderTarget = null;
                speed = 0;
            }
        }
        Move(e, b, wishX, wishZ, speed);
        // Auch der Schwung aus der vorigen Richtung oder eine geschnittene Ecke trägt es nicht ins Licht, nur ein Rückstoß
        if (foe is null && !lit && b.Stun <= 0 && !Darkness.Is(BodyLight(e.Body.Position, top)))
        {
            e.Body.Position = pos with { Y = e.Body.Position.Y };
            e.Body.Velocity = e.Body.Velocity with { X = 0, Z = 0 };
        }
    }

    /// <summary>
    /// Lauern: Der Spieler steht im Licht. Das Monster schleicht bis an den dunklen Rand, sieht ihn an, zieht ab und zu ein Stück um das Licht
    /// herum und verliert nach <see cref="LurkSeconds"/> das Interesse.
    /// </summary>
    private double Lurk(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession s, double here, double top, ref double wishX, ref double wishZ)
    {
        var pos = e.Body.Position;
        double dx = s.Position.X - pos.X, dz = s.Position.Z - pos.Z;
        double flat = System.Math.Sqrt(dx * dx + dz * dz), dist = (s.Position - pos).Length;
        if (flat < 0.01) return 0;
        dx /= flat; dz /= flat;
        e.Yaw = (float)System.Math.Atan2(-dx, -dz);
        b.LurkTime += Dt;
        b.SidleTime -= Dt;
        b.LurkRest -= Dt;
        if (b.LurkTime > LurkSeconds)
        {
            b.LurkTime = 0;
            b.Bored = BoredSeconds + _rng.NextDouble() * 15;
            b.WanderTarget = pos - new Vec3d(dx * 10, 0, dz * 10);
            b.Timer = 6;
            return 0;
        }

        double speed = def.WalkSpeed;
        if (dist < LurkDistance)
        {
            // zu nah: ein paar Schritte zurück
            wishX = -dx; wishZ = -dz;
            StayInTheDark(e, b, here, top, around: true, ref wishX, ref wishZ, ref speed);
            return speed;
        }
        if (b.SidleTime > 0)
        {
            // seitlich am Rand entlang; ragt das Licht vor, weiter außen herum
            if (e.Body.Blocked) { b.Side = -b.Side; b.SidleTime = 0; return 0; }
            foreach (double outward in (ReadOnlySpan<double>)[0, 0.6, 1.5])
            {
                double sx = -dz * b.Side - dx * outward, sz = dx * b.Side - dz * outward, n = System.Math.Sqrt(sx * sx + sz * sz);
                if (!DarkAhead(pos, sx / n, sz / n, here, top)) continue;
                wishX = sx / n; wishZ = sz / n;
                return speed;
            }
            b.Side = -b.Side;
            b.SidleTime = 0;
            return 0;
        }
        if (b.LurkRest <= 0)
        {
            b.SidleTime = 1 + _rng.NextDouble() * 1.5;
            b.LurkRest = b.SidleTime + 2.5 + _rng.NextDouble() * 3;
            b.Pressed = 0;
            if (_rng.NextDouble() < 0.4) b.Side = -b.Side;
            return 0;
        }
        // näher heran, bis das Licht beginnt; an einer Wand nicht ewig hochspringen
        if (dist < LurkDistance + 1 || b.Pressed > 1) return 0;
        if (e.Body.Blocked) b.Pressed += Dt;
        wishX = dx; wishZ = dz;
        StayInTheDark(e, b, here, top, around: false, ref wishX, ref wishZ, ref speed);
        return speed;
    }

    /// <summary>Im Licht: auf dem kürzesten Weg ins Dunkle rennen. Gibt es in der Nähe keins, kauert es auf der Stelle.</summary>
    private double Hide(ServerEntity e, CreatureDef def, CreatureBrain b, bool lit, double top, ref double wishX, ref double wishZ)
    {
        var pos = e.Body.Position;
        if (lit && b.PathWait <= 0)
        {
            b.Path = PathToDark(e, def, top);
            b.PathWait = b.Path is null ? 1 : 0.5; // das Licht kann wandern (Fackel in der Hand)
        }
        while (b.Path is { Count: > 0 } path && HorizontalDistance(path.Peek(), pos) < 0.3) path.Dequeue();
        if (b.Path is not { Count: > 0 } way || !lit && b.PathWait < -1) // angekommen oder stecken geblieben
        {
            b.Path = null;
            return 0;
        }
        double dx = way.Peek().X - pos.X, dz = way.Peek().Z - pos.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (!lit && !DarkAhead(pos, dx / dist, dz / dist, Darkness.MaxLight, top)) // schon im Dunkeln, und der Rest des Wegs führte noch einmal ins Licht
        {
            b.Path = null;
            return 0;
        }
        wishX = dx / dist; wishZ = dz / dist;
        e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
        return def.RunSpeed;
    }

    /// <summary>
    /// Würde der nächste Schritt aus dem Dunkeln ins Licht führen, geht das Monster nicht weiter: Es bleibt stehen oder weicht seitlich aus
    /// (<paramref name="around"/>). Falsch, wenn es stehen bleibt.
    /// </summary>
    private bool StayInTheDark(ServerEntity e, CreatureBrain b, double here, double top, bool around, ref double wishX, ref double wishZ, ref double speed)
    {
        if (speed <= 0 || DarkAhead(e.Body.Position, wishX, wishZ, here, top)) return true;
        if (around)
        {
            if (e.Body.Blocked && b.SideHold <= 0) { b.Side = -b.Side; b.SideHold = 2; }
            foreach (double turn in (ReadOnlySpan<double>)[System.Math.PI / 4, System.Math.PI / 2, System.Math.PI * 2 / 3])
            {
                double cos = System.Math.Cos(turn), sin = System.Math.Sin(turn) * b.Side;
                double x = wishX * cos - wishZ * sin, z = wishX * sin + wishZ * cos;
                if (!DarkAhead(e.Body.Position, x, z, here, top)) continue;
                wishX = x; wishZ = z;
                return true;
            }
            if (b.SideHold <= 0) { b.Side = -b.Side; b.SideHold = 2; }
        }
        speed = 0;
        return false;
    }

    /// <summary>Bleibt es dunkel, wenn man in diese Richtung geht (oder wird es wenigstens nicht heller als hier)?</summary>
    private bool DarkAhead(Vec3d pos, double x, double z, double here, double top)
    {
        foreach (double step in (ReadOnlySpan<double>)[0.15, 0.35, 0.6, 0.85, 1.1])
            if (BodyLight(pos + new Vec3d(x * step, 0, z * step), top) is var light && !Darkness.Is(light) && light > here) return false;
        return true;
    }

    // ---------------- Der Weg ins Dunkle ----------------

    private static readonly (int X, int Z)[] ShelterSteps = [(1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)];
    private const int ShelterSize = 2 * ShelterRadius + 1;
    private readonly int[] _shelterFrom = new int[ShelterSize * ShelterSize], _shelterY = new int[ShelterSize * ShelterSize];
    private readonly Queue<int> _shelterQueue = new();

    /// <summary>
    /// Kürzester begehbarer Weg zu einer dunklen Stelle in höchstens <see cref="ShelterRadius"/> Blöcken Entfernung (Breitensuche über den
    /// Boden), bei gleicher Länge eher vom nächsten Spieler weg; null, wenn es keinen gibt. Lieber eine Stufe dunkler als die Grenze, damit
    /// es nicht gleich wieder im Licht steht.
    /// </summary>
    private Queue<Vec3d>? PathToDark(ServerEntity e, CreatureDef def, double top)
    {
        var start = (e.Body.Position + new Vec3d(0, 0.1, 0)).ToBlockPos();
        int room = (int)System.Math.Ceiling(def.Height), middle = ShelterRadius * ShelterSize + ShelterRadius;
        int first = e.Id & 7;
        bool wide = def.HalfWidth > 0.5;
        if (NearestPlayer(e.Body.Position, 24) is { } s)
        {
            var away = e.Body.Position - s.Position;
            first = (int)System.Math.Round(System.Math.Atan2(away.Z, away.X) / (System.Math.PI / 4)) & 7;
        }
        Array.Fill(_shelterFrom, -1);
        _shelterQueue.Clear();
        _shelterFrom[middle] = middle;
        _shelterY[middle] = start.Y;
        _shelterQueue.Enqueue(middle);
        int found = -1;
        while (_shelterQueue.TryDequeue(out int i))
        {
            int gx = i % ShelterSize, gz = i / ShelterSize, x = start.X + gx - ShelterRadius, z = start.Z + gz - ShelterRadius, y = _shelterY[i];
            if (i != middle)
            {
                double light = BodyLight(new Vec3d(x + 0.5, y, z + 0.5), top);
                if (light <= Darkness.MaxLight - 1) { found = i; break; }
                if (found < 0 && Darkness.Is(light)) found = i;
            }
            for (int k = 0; k < 8; k++)
            {
                var (dx, dz) = ShelterSteps[(first + ((k & 1) == 0 ? k / 2 : -(k + 1) / 2)) & 7];
                int nx = gx + dx, nz = gz + dz;
                if ((uint)nx >= ShelterSize || (uint)nz >= ShelterSize) continue;
                int n = nz * ShelterSize + nx;
                if (_shelterFrom[n] >= 0) continue;
                if (dx != 0 && dz != 0 && !(Free(x + dx, y, z, room) && Free(x, y, z + dz, room))) continue; // nicht um die Ecke schrammen
                if (StepTo(x, y, z, dx, dz, room) is not { } ny || wide && !RoomAround(x + dx, ny, z + dz, room)) continue;
                _shelterFrom[n] = i;
                _shelterY[n] = ny;
                _shelterQueue.Enqueue(n);
            }
        }
        if (found < 0) return null;
        var way = new Stack<Vec3d>();
        for (int i = found; i != middle; i = _shelterFrom[i])
            way.Push(new Vec3d(start.X + i % ShelterSize - ShelterRadius + 0.5, _shelterY[i], start.Z + i / ShelterSize - ShelterRadius + 0.5));
        return new Queue<Vec3d>(way);
    }

    /// <summary>Höhe der Füße nach einem Schritt in die Nachbarsäule: eine Stufe hinauf oder bis zu drei hinunter; null, wenn es dort nicht weitergeht.</summary>
    private int? StepTo(int x, int y, int z, int dx, int dz, int room)
    {
        int nx = x + dx, nz = z + dz;
        if (!_world.IsLoaded(nx, y, nz)) return null;
        if (!Free(nx, y, nz, room))
            return Free(nx, y + 1, nz, room) && Free(x, y + 1, z, room) && Gates.IsStep(_world.GetBlock(nx, y, nz))
                ? y + 1 : null;
        for (int ny = y; ny >= y - 3; ny--)
        {
            ushort ground = _world.GetBlock(nx, ny - 1, nz);
            if (BlockRegistry.IsSolid(ground)) return ny;
            if (BlockRegistry.IsLiquid(ground)) return null;
        }
        return null;
    }

    /// <summary>Passt ein Körper hierher, der breiter als ein Block ist? Ringsum darf höchstens eine Stufe im Weg sein.</summary>
    private bool RoomAround(int x, int y, int z, int room)
    {
        foreach (var (dx, dz) in ShelterSteps)
            if (!Free(x + dx, y, z + dz, room) && !Free(x + dx, y + 1, z + dz, room)) return false;
        return true;
    }

    private bool Free(int x, int y, int z, int room)
    {
        for (int i = 0; i < room; i++)
            if (Gates.Blocks(_world.GetBlock(x, y + i, z))) return false;
        return true;
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: das Licht der Welt an einem Block, wie die Monster es sehen, und das vollständig gerechnete.</summary>
    public (double Monsters, double Full) MonsterLightForTest(BlockPos p)
    {
        (double, double) result = default;
        RunOnTick(() =>
        {
            RefreshDarkness();
            var (sky, block) = LightRegion.At(_world, p.X, p.Y, p.Z);
            result = (WorldLight(p), Darkness.Light(sky, _calendar.Daylight, block));
        });
        return result;
    }

    /// <summary>Für Tests: das Licht, in dem ein Körper hier stünde, mit allem, was Spieler, Reittiere und Boote an Laternen tragen.</summary>
    public double BodyLightForTest(Vec3d feet)
    {
        double light = 0;
        RunOnTick(() =>
        {
            RefreshDarkness();
            light = BodyLight(feet, PlayerBody.EyeHeight);
        });
        return light;
    }

    /// <summary>Für Tests: wo ein Monster steht, in welchem Licht (mit den Fackeln in den Händen der Spieler), wen es jagt und ob es flieht.</summary>
    public (Vec3d At, double Light, int? Target, bool Fleeing)? MonsterForTest(int entityId)
    {
        (Vec3d, double, int?, bool)? result = null;
        RunOnTick(() =>
        {
            RefreshDarkness();
            if (_entities.Get(entityId) is { Removed: false, Def: { } def, Brain: { } b } e)
                result = (e.Body.Position, BodyLight(e.Body.Position, LightTop(def)), b.TargetPlayer, b.FleeTime > 0);
        });
        return result;
    }

    /// <summary>Für Tests: Leben eines Monsters und wie lange (Sekunden) es noch wütend ist. Was null ist, bleibt; zurück kommt der neue Stand.</summary>
    public (float Health, double Fury)? MonsterMoodForTest(int entityId, float? health = null, double? fury = null)
    {
        (float, double)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId) is not { Removed: false, Brain: { } b } e) return;
            e.Health = health ?? e.Health;
            b.Fury = fury ?? b.Fury;
            result = (e.Health, System.Math.Max(0, b.Fury));
        });
        return result;
    }

    /// <summary>Für Tests: als träfe ein Spieler das Monster von dort, wo er steht, mit einem Geschoss.</summary>
    public void HitFromAfarForTest(string player, int entityId, float damage) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(s => s.Name == player) is { } s && _entities.Get(entityId) is { Def: { } def, Brain: { } b } e)
            HurtCreature(e, def, b, s, damage, e.Body.Position - s.Position, bullet: true);
    });

    /// <summary>Für Tests: als hätte das Monster schon so viele Sekunden gelauert.</summary>
    public void LurkForTest(int entityId, double seconds) => RunOnTick(() =>
    {
        if (_entities.Get(entityId)?.Brain is { } b) b.LurkTime = seconds;
    });

    /// <summary>Für Tests: ließe das Licht an dieser Stelle ein Monster erscheinen?</summary>
    public bool DarkEnoughForTest(BlockPos p)
    {
        bool dark = false;
        RunOnTick(() => dark = DarkEnoughToAppear(p.X, p.Y, p.Z, _calendar.Daylight, out _));
        return dark;
    }

    /// <summary>Ist es an dieser Stelle dunkel genug, dass ein Monster erscheint? <paramref name="sky"/>: das Himmelslicht dort.</summary>
    private bool DarkEnoughToAppear(int x, int y, int z, double daylight, out int sky)
    {
        (sky, int block) = LightRegion.At(_world, x, y, z);
        return Darkness.Is(Darkness.Light(sky, daylight, block));
    }
}
