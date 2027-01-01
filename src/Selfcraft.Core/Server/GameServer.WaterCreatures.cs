using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Verhalten und Erscheinen der Wassertiere (<see cref="WaterCreatures"/>). Krebse laufen am Grund, die Strandkrabbe auch über den Strand; Frösche
/// sitzen am Ufer und springen ins Wasser, wenn jemand kommt; Enten ziehen zu mehreren über den See; Quallen pulsieren durchs Meer und nesseln.
/// Die Großen im Meer stehen in GameServer.SeaAnimals.cs, die Vögel in GameServer.ShoreBirds.cs. Alle Zahlen vorläufig (Claude).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Ring um den Spieler, in dem sie erscheinen, und so viele Versuche je Sekunde.</summary>
    private const double WaterSpawnNear = 9, WaterSpawnFar = 46;
    private const int WaterTries = 4;

    /// <summary>In diesem Umkreis zählen sie als seine; weiter als <see cref="WaterDespawn"/> von allen Spielern verschwinden sie.</summary>
    private const double WaterCountRange = 64, WaterDespawn = 80;

    /// <summary>Halbe Größe, die eine Qualle um sich herum frei haben muss.</summary>
    private const double JellyRoom = 0.22;

    /// <summary>So weit weg müssen Vögel und Große erscheinen, wenn jemand in ihre Richtung schaut: Man sieht sie weiter als einen Fisch.</summary>
    private const double FarBirds = 42, FarBig = 30;

    // ---------------- Verhalten ----------------

    private void ThinkWaterCreature(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        switch (def.Kind)
        {
            case EntityKind.Crayfish or EntityKind.ShoreCrab: ThinkCrab(e, def, b); break;
            case EntityKind.Frog: ThinkFrog(e, def, b); break;
            case EntityKind.Duck: ThinkDuck(e, def, b); break;
            case EntityKind.Gull or EntityKind.Heron: ThinkShoreBird(e, def, b); break;
            case >= EntityKind.Dolphin and <= EntityKind.Whale: ThinkSeaAnimal(e, def, b); break;
            default: ThinkJellyfish(e, def, b); break;
        }
    }

    /// <summary>
    /// Wer dem Tier gerade zu nahe ist: <paramref name="near"/> gilt für jemanden, der still steht oder schleicht, wer sich bewegt, wird bis zum
    /// Doppelten davon bemerkt. Nach einem Treffer flieht es vor dem, der es traf.
    /// </summary>
    private Vec3d? WaterThreat(ServerEntity e, CreatureBrain b, double near)
    {
        if (CalmWaterCreaturesForTest) return null;
        if (b.FleeTime > 0 && b.FleeFrom is { } from) return from;
        var s = NearestPlayer(e.Body.Position, near * 2);
        if (s is null) return null;
        double notice = s.Sneaking ? near * 0.6 : near + System.Math.Min(near, s.Speed * near * 0.25);
        if ((s.Position - e.Body.Position).Length > notice) return null;
        b.FleeTime = 1.2 + _rng.NextDouble();
        b.FleeFrom = s.Position;
        return s.Position;
    }

    /// <summary>Steht das Tier hier noch, wo es hingehört: der Flusskrebs im Wasser, die Krabbe im Wasser oder auf nahem Strand?</summary>
    private bool CrabMayStand(EntityKind kind, Vec3d at)
    {
        var p = at.ToBlockPos();
        for (int dy = 1; dy >= -2; dy--)
        {
            ushort id = _world.GetBlock(p.X, p.Y + dy, p.Z);
            if (BlockRegistry.IsLiquid(id)) return true;
            if (!BlockRegistry.IsSolid(id)) continue;
            return kind == EntityKind.ShoreCrab && dy < 1 && WaterCreatures.Bank(kind, id) && WaterCreatures.WaterNear(_world, p.Offset(0, dy, 0), 5) is not null;
        }
        return false;
    }

    /// <summary>Höhe der Wasserfläche über dieser Stelle am Grund, null auf dem Trockenen.</summary>
    private double? TopAt(Vec3d at) => Waters.SurfaceAt(_world, at.X, at.Y + 0.02, at.Z, 24, 1);

    /// <summary>
    /// Ist das Wasser mit der Fläche <paramref name="top"/> eines, in das die Art nicht gehört? An einer Flussmündung liegen Fluss und Meer
    /// nebeneinander: Dorthin geht niemand spazieren. Wer auf der Flucht hineingeriet, dem ist jeder Weg recht. Auf dem Trockenen nie.
    /// </summary>
    private bool Foreign(EntityKind kind, Vec3d at, double? top)
    {
        if (top is not { } level) return false;
        int x = (int)System.Math.Floor(at.X), z = (int)System.Math.Floor(at.Z), y = (int)System.Math.Ceiling(level) - 1;
        return (WaterCreatures.Home(kind).Water & WaterCreatures.HabitatAt(_world.Generator, _world, x, y, z, Climate.MeanTemperature(x, z))) == 0;
    }

    private void ThinkCrab(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        var pos = e.Body.Position;
        bool side = def.Kind == EntityKind.ShoreCrab;
        double wx = 0, wz = 0, speed = 0;
        if (b.Stun > 0) { }
        else if (WaterThreat(e, b, side ? 2.2 : 1.6) is { } from)
        {
            speed = RunFrom(e, def, from, ref wx, ref wz);
            b.WanderTarget = null;
        }
        else
        {
            // tags sitzt der Flusskrebs meist still unter dem Kraut, nachts ist er unterwegs
            double lazy = side ? 1 : _calendar.Daylight > 0.4 ? 3 : 1;
            if (b.Timer <= 0)
            {
                b.Timer = (2 + _rng.NextDouble() * 5) * lazy;
                double a = _rng.NextDouble() * System.Math.Tau, far = 1 + _rng.NextDouble() * 4;
                b.WanderTarget = _rng.NextDouble() < 0.65 ? pos + new Vec3d(System.Math.Cos(a) * far, 0, System.Math.Sin(a) * far) : null;
                if (b.WanderTarget is { } goal && Foreign(e.Kind, goal, TopAt(goal)) && !Foreign(e.Kind, pos, TopAt(pos))) b.WanderTarget = null;
            }
            speed = b.WanderTarget is null ? 0 : GoTo(b, pos, def.WalkSpeed, 0.2, ref wx, ref wz);
        }
        if (speed > 0)
        {
            // nicht aus dem Wasser oder zu weit den Strand hinauf: lieber quer dazu ausweichen, sonst stehen bleiben
            if (!CrabMayStand(def.Kind, pos + new Vec3d(wx, 0, wz) * 0.5))
            {
                double turn = (e.Id & 1) == 0 ? 1 : -1;
                (wx, wz) = (-wz * turn, wx * turn);
                if (!CrabMayStand(def.Kind, pos + new Vec3d(wx, 0, wz) * 0.5))
                {
                    b.WanderTarget = null;
                    speed = 0;
                }
            }
            // Die Krabbe läuft seitwärts, der fliehende Flusskrebs schießt rückwärts davon, die Scheren zum Feind
            double yaw = System.Math.Atan2(-wx, -wz);
            if (speed > 0) e.Yaw = (float)(side ? yaw + System.Math.PI / 2 * ((e.Id & 2) == 0 ? 1 : -1) : b.FleeTime > 0 ? yaw + System.Math.PI : yaw);
        }
        e.Body.Step(_world, wx, wz, speed, false, Dt);
        if (e.Body.Blocked) b.WanderTarget = null;
    }

    /// <summary>Richtung zum Ziel des Umherstreifens und <paramref name="pace"/>; 0, wenn es da ist.</summary>
    private static double GoTo(CreatureBrain b, Vec3d pos, double pace, double close, ref double wx, ref double wz)
    {
        double dx = b.WanderTarget!.Value.X - pos.X, dz = b.WanderTarget.Value.Z - pos.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist < close)
        {
            b.WanderTarget = null;
            return 0;
        }
        (wx, wz) = (dx / dist, dz / dist);
        return pace;
    }

    /// <summary>Höhe der Wasserfläche, wenn der Körper im Wasser ist oder darauf schwimmt, sonst null.</summary>
    private double? SwimsAt(Vec3d pos, double draft) => Waters.SurfaceAt(_world, pos.X, pos.Y + 0.02, pos.Z, 0, 0) is { } top && pos.Y < top - draft * 0.4 ? top
        : null;

    // ---------------- Frosch ----------------

    private void ThinkFrog(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        var pos = e.Body.Position;
        var threat = b.Stun > 0 ? null : WaterThreat(e, b, 2.6);
        if (SwimsAt(pos, WaterCreatures.FrogDraft) is { } top)
        {
            // Im Wasser: auf der Flucht hinunter zum Grund und dort eine Weile bleiben, sonst an der Fläche treiben und bald wieder ans Ufer
            if (threat is { } from)
            {
                b.SitUntil = 5 + _rng.NextDouble() * 6; // so lange bleibt er unten
                double dx = pos.X - from.X, dz = pos.Z - from.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
                e.Yaw = (float)System.Math.Atan2(-dx, -dz);
                e.Body.Swim(_world, new Vec3d(dx / dist * def.RunSpeed, -1.4, dz / dist * def.RunSpeed), Dt);
                return;
            }
            if (b.SitUntil > 0)
            {
                b.SitUntil -= Dt;
                e.Body.Swim(_world, new Vec3d(0, -0.8, 0), Dt);
                return;
            }
            if (b.Timer <= 0)
            {
                b.Timer = 3 + _rng.NextDouble() * 5;
                b.WanderTarget = FrogBank(pos) ?? pos + new Vec3d((_rng.NextDouble() - 0.5) * 6, 0, (_rng.NextDouble() - 0.5) * 6);
            }
            double wx = 0, wz = 0, speed = b.WanderTarget is null ? 0 : GoTo(b, pos, def.WalkSpeed, 0.3, ref wx, ref wz);
            if (speed > 0) e.Yaw = (float)System.Math.Atan2(-wx, -wz);
            if (speed > 0 && e.Body.Blocked && pos.Y > top - 0.5)
            {
                // am Ufer: mit einem Satz hinaus
                e.Body.Velocity = new Vec3d(wx * 1.6, 7.4, wz * 1.6);
                e.Body.Step(_world, wx, wz, 1.6, false, Dt, 1);
                return;
            }
            e.Body.Swim(_world, new Vec3d(wx * speed, System.Math.Clamp((top - WaterCreatures.FrogDraft - pos.Y) * 5, -1.2, 1.6), wz * speed), Dt);
            return;
        }
        b.SitUntil = 0;
        if (!e.Body.OnGround)
        {
            // im Sprung behält er seine Richtung
            var v = e.Body.Velocity;
            double fly = System.Math.Sqrt(v.X * v.X + v.Z * v.Z);
            e.Body.Step(_world, fly > 0.05 ? v.X / fly : 0, fly > 0.05 ? v.Z / fly : 0, fly, false, Dt, 1);
            return;
        }
        // An Land: sitzen, ab und zu ein Hüpfer in der Nähe des Wassers; erschreckt mit schnellen Sätzen hinein
        if (threat is { } danger && b.Timer > 0.12) b.Timer = 0.05 + _rng.NextDouble() * 0.07;
        if (b.Timer > 0 || b.Stun > 0)
        {
            e.Body.Step(_world, 0, 0, 0, false, Dt);
            return;
        }
        var home = WaterCreatures.FrogHome(_world, pos.ToBlockPos());
        Vec3d way;
        bool stroll = false;
        if (threat is { } foe) way = home is { } water ? water.Center - pos : pos - foe;
        else if (home is null || (home.Value.Center - pos).Length > 4) way = (home?.Center ?? pos + new Vec3d(_rng.NextDouble() - 0.5, 0, _rng.NextDouble() - 0.5)) - pos;
        else
        {
            way = new Vec3d(_rng.NextDouble() - 0.5, 0, _rng.NextDouble() - 0.5);
            stroll = true;
        }
        double length = System.Math.Max(0.01, System.Math.Sqrt(way.X * way.X + way.Z * way.Z)), leap = threat is null ? 1.7 : 2.9;
        var (hx, hz) = (way.X / length, way.Z / length);
        bool step = e.Body.Collides(_world, pos + new Vec3d(hx * 0.5, 0.02, hz * 0.5)); // eine Stufe im Weg: höher springen
        b.Timer = threat is null ? 2.5 + _rng.NextDouble() * 7 : 0.1;
        if (stroll && (step || Rises(1) || Rises(1.5) || Rises(2)))
        {
            // nicht zum Vergnügen den Hang hinauf: Von oben fände er sein Wasser nicht mehr
            e.Body.Step(_world, 0, 0, 0, false, Dt);
            return;
        }
        e.Yaw = (float)System.Math.Atan2(-hx, -hz);
        e.Body.Velocity = new Vec3d(hx * leap, step ? 7.8 : 5.2, hz * leap);
        e.Body.Step(_world, hx, hz, leap, false, Dt, 1);

        bool Rises(double far) => e.Body.Collides(_world, pos + new Vec3d(hx * far, 0.02, hz * far));
    }

    /// <summary>Die nächste Stelle am Ufer, auf der ein Frosch sitzen kann.</summary>
    private Vec3d? FrogBank(Vec3d pos)
    {
        var p = pos.ToBlockPos();
        for (int r = 1; r <= 8; r++)
            for (int k = 0; k < 8; k++)
            {
                double a = (k + _rng.NextDouble()) * System.Math.Tau / 8;
                int x = p.X + (int)System.Math.Round(System.Math.Cos(a) * r), z = p.Z + (int)System.Math.Round(System.Math.Sin(a) * r);
                for (int y = p.Y; y <= p.Y + 1; y++)
                    if (WaterCreatures.Bank(EntityKind.Frog, _world.GetBlock(x, y, z)) && !BlockRegistry.IsSolid(_world.GetBlock(x, y + 1, z)) && !BlockRegistry.IsLiquid(_world.GetBlock(x, y + 1, z)))
                        return new Vec3d(x + 0.5, y + 1, z + 0.5);
            }
        return null;
    }

    // ---------------- Ente ----------------

    /// <summary>Steht an dieser Stelle Wasser auf Höhe <paramref name="top"/>, auf dem eine Ente schwimmen kann?</summary>
    private bool OpenWater(double x, double z, double top)
    {
        int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z), y = (int)System.Math.Ceiling(top) - 1;
        return BlockRegistry.IsStillWater(_world.GetBlock(bx, y, bz)) && !Content.Modes.ModeBlocks.IsHotWater(_world.GetBlock(bx, y, bz)) && !BlockRegistry.IsSolid(_world.GetBlock(bx, y + 1, bz)) && !BlockRegistry.IsLiquid(_world.GetBlock(bx, y + 1, bz));
    }

    private void ThinkDuck(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        var pos = e.Body.Position;
        var threat = b.Stun > 0 ? null : WaterThreat(e, b, 4);
        double wx = 0, wz = 0, speed;
        if (SwimsAt(pos, WaterCreatures.DuckDraft) is not { } top)
        {
            // an Land watschelt sie zum nächsten Wasser
            if (b.Timer <= 0)
            {
                b.Timer = 2 + _rng.NextDouble() * 3;
                b.WanderTarget = WaterCreatures.WaterNear(_world, pos.ToBlockPos(), 10)?.Center ?? pos + new Vec3d((_rng.NextDouble() - 0.5) * 8, 0, (_rng.NextDouble() - 0.5) * 8);
            }
            speed = threat is { } scare ? RunFrom(e, def, scare, ref wx, ref wz) : b.WanderTarget is null ? 0 : GoTo(b, pos, def.WalkSpeed, 0.4, ref wx, ref wz);
            if (speed > 0) e.Yaw = (float)System.Math.Atan2(-wx, -wz);
            Move(e, b, wx, wz, speed);
            return;
        }
        if (threat is { } from)
        {
            speed = RunFrom(e, def, from, ref wx, ref wz);
            b.WanderTarget = null;
            foreach (var other in _entities.All) // eine warnt alle
                if (other != e && other.Kind == e.Kind && other.Brain is { FleeTime: <= 0 } mate && mate.HerdId == b.HerdId) (mate.FleeTime, mate.FleeFrom) = (1.5, from);
        }
        else
        {
            if (b.Timer <= 0)
            {
                b.Timer = 4 + _rng.NextDouble() * 9;
                b.WanderTarget = null;
                bool astray = Foreign(e.Kind, pos, top);
                for (int k = 0; k < 4 && b.WanderTarget is null && _rng.NextDouble() < 0.8; k++)
                {
                    var goal = (HerdPull(e, b) ?? pos) + new Vec3d((_rng.NextDouble() - 0.5) * 14, 0, (_rng.NextDouble() - 0.5) * 14);
                    if (OpenWater(goal.X, goal.Z, top) && (astray || !Foreign(e.Kind, goal, top))) b.WanderTarget = goal;
                }
            }
            speed = b.WanderTarget is null ? 0 : GoTo(b, pos, def.WalkSpeed, 0.5, ref wx, ref wz);
        }
        // am Ufer kehrt sie um oder weicht zur Seite aus
        if (speed > 0 && !OpenWater(pos.X + wx * 0.8, pos.Z + wz * 0.8, top))
        {
            double turn = (e.Id & 1) == 0 ? 1 : -1;
            (wx, wz) = (-wz * turn, wx * turn);
            b.WanderTarget = null;
            if (!OpenWater(pos.X + wx * 0.8, pos.Z + wz * 0.8, top)) speed = 0;
        }
        if (speed > 0) e.Yaw = TurnToward(e.Yaw, System.Math.Atan2(-wx, -wz), Dt * (threat is null ? 2.5 : 8));
        e.Body.Swim(_world, new Vec3d(wx * speed, System.Math.Clamp((top - WaterCreatures.DuckDraft - pos.Y) * 6, -2, 2), wz * speed), Dt, 2.5);
    }

    private static float TurnToward(float yaw, double goal, double most)
    {
        double way = System.Math.IEEERemainder(goal - yaw, System.Math.Tau);
        return (float)System.Math.IEEERemainder(yaw + System.Math.Clamp(way, -most, most), System.Math.Tau);
    }

    // ---------------- Qualle ----------------

    private void ThinkJellyfish(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        var pos = e.Body.Position;
        if (Waters.SurfaceAt(_world, pos.X, pos.Y + 0.3, pos.Z, 1, 1) is not { } top)
        {
            // gestrandet: Sie zerfließt bald
            e.Body.Step(_world, 0, 0, 0, false, Dt);
            if ((b.SitSeconds += Dt) > 20) _entities.Remove(e);
            return;
        }
        b.SitSeconds = 0;
        if (b.Timer <= 0)
        {
            b.Timer = 6 + _rng.NextDouble() * 10;
            double a = _rng.NextDouble() * System.Math.Tau, floor = top - Waters.DepthAt(_world, pos.X, pos.Y, pos.Z, 30);
            // irgendwo zwischen einem Block unter der Fläche und dem Grund, nachts höher
            double high = top - 1.2, low = System.Math.Min(high, floor + 0.8), pick = _rng.NextDouble();
            double y = high - (high - low) * (_calendar.Daylight > 0.4 ? pick : pick * pick * 0.6);
            b.WanderTarget = new Vec3d(pos.X + System.Math.Cos(a) * 6, y, pos.Z + System.Math.Sin(a) * 6);
        }
        var goal = b.WanderTarget ?? pos;
        double push = AnimalMotion.JellyAt(_tickCount * Dt, e.Id);
        double rise = System.Math.Clamp((goal.Y - pos.Y) * 0.6, -0.22, 0.4);
        // Der Schlag hebt sie, dazwischen sinkt sie ein wenig
        double up = rise + (push - 0.45) * 0.3, dx = goal.X - pos.X, dz = goal.Z - pos.Z, dist = System.Math.Max(1, System.Math.Sqrt(dx * dx + dz * dz));
        if (pos.Y + def.Height > top - 0.25) up = System.Math.Min(up, -0.15);
        e.Body.Swim(_world, new Vec3d(dx / dist * def.WalkSpeed * push, up, dz / dist * def.WalkSpeed * push), Dt, 2);
        if (e.Body.Blocked) b.Timer = System.Math.Min(b.Timer, 0.5);

        // Wer hineinschwimmt, wird genesselt; den eigenen Willen dazu hat sie nicht
        if (b.AttackCooldown > 0 || _info.Settings.CreatureHostility == CreatureHostility.Off) return;
        foreach (var s in _players.Values)
        {
            var way = s.Position - pos;
            if (Unseen(s) || System.Math.Abs(way.X) > def.AttackRange || System.Math.Abs(way.Z) > def.AttackRange || way.Y > def.Height || way.Y < -PlayerBody.EyeHeight - 0.2) continue;
            b.AttackCooldown = 2.5;
            HurtPlayer(s, def.Damage * _info.Settings.CreatureStrength, DamageCause.Creature, pos, def.Attack, def.Level, who: def.Name);
            break;
        }
    }

    // ---------------- Erscheinen und Verschwinden ----------------

    /// <summary>Einmal je Sekunde: Was weit weg ist, verschwindet; um jeden Spieler kommen neue hinzu, wo es zu ihnen passt.</summary>
    private void SpawnWaterCreatures()
    {
        foreach (var e in _entities.All.ToList())
        {
            if (e.Removed || !WaterCreatures.Is(e.Kind)) continue;
            double near = _players.Values.Select(s => HorizontalDistance(s.Position, e.Body.Position)).DefaultIfEmpty(double.MaxValue).Min();
            var p = e.Body.Position.ToBlockPos();
            // im Winter verkriechen sich die Frösche, wenn gerade niemand hinsieht
            bool sleeps = e.Kind == EntityKind.Frog && AirTemperature(p.X, p.Y, p.Z) < WaterCreatures.FrogAwake - 2 && UnseenByAll(e.Body.Position);
            if (near > WaterDespawn || sleeps) _entities.Remove(e);
        }
        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            int count = CountWaterCreatures(s);
            for (int i = 0; i < WaterTries && count < WaterCreatures.PerPlayer; i++)
                if (TrySpawnWaterCreature(s, WaterCreatures.PerPlayer - count) > 0) break;
        }
    }

    /// <summary>Wie viele jeder Art um den gerade betrachteten Spieler leben, in der Reihenfolge der Kennungen (<see cref="CountWaterCreatures"/>).</summary>
    private readonly int[] _waterCounts = new int[WaterCreatures.Last - EntityKind.Crayfish + 1];

    /// <summary>Zählt einmal alle Wassertiere um diesen Spieler, nach Arten in <see cref="_waterCounts"/>; gibt die Summe zurück.</summary>
    private int CountWaterCreatures(PlayerSession s)
    {
        Array.Clear(_waterCounts);
        int sum = 0;
        foreach (var e in _entities.All)
        {
            if (e.Removed || !WaterCreatures.Is(e.Kind) || HorizontalDistance(s.Position, e.Body.Position) > WaterCountRange) continue;
            _waterCounts[e.Kind - EntityKind.Crayfish]++;
            sum++;
        }
        return sum;
    }

    /// <summary>Ein Versuch an einer zufälligen Stelle im Ring um den Spieler; gibt zurück, wie viele Tiere erschienen sind.</summary>
    private int TrySpawnWaterCreature(PlayerSession s, int most)
    {
        double angle = _rng.NextDouble() * System.Math.Tau, far = WaterSpawnNear + _rng.NextDouble() * (WaterSpawnFar - WaterSpawnNear);
        int x = (int)System.Math.Floor(s.Position.X + System.Math.Cos(angle) * far), z = (int)System.Math.Floor(s.Position.Z + System.Math.Sin(angle) * far);
        if (!_world.IsLoaded(x, (int)s.Position.Y, z)) return 0;
        double mean = _climate.MeanTemperature(x, z);
        WaterHabitat water;
        int depth = 0, area = 0;
        Vec3d at;
        if (FishWaterNear(s, x, z) is { } y)
        {
            if (!BlockRegistry.IsStillWater(_world.GetBlock(x, y, z))) return 0; // Eis
            water = WaterCreatures.HabitatAt(_world.Generator, _world, x, y, z, mean);
            depth = FishHabitat.DepthBelow(_world, x, y, z);
            area = FishHabitat.Area(_world, x, y, z);
            at = new Vec3d(x + 0.5, y, z + 0.5);
        }
        else
        {
            if (Surface(x, z, (int)s.Position.Y) is not { } floor || WaterCreatures.WaterNear(_world, new BlockPos(x, floor - 1, z), 3) is not { } shore) return 0;
            if (FishHabitat.SurfaceBlock(_world, shore.X, shore.Y, shore.Z, 2, 0) is not { } top) return 0;
            water = WaterCreatures.HabitatAt(_world.Generator, _world, shore.X, top, shore.Z, mean);
            area = FishHabitat.Area(_world, shore.X, top, shore.Z);
            at = new Vec3d(x + 0.5, floor, z + 0.5);
        }
        if (!UnseenByAll(at)) return 0;

        ushort ground = _world.GetBlock(x, (int)at.Y - System.Math.Max(1, depth), z);
        double Weight(WaterCreatureHome h) =>
            !WaterCreatures.Suits(h, water, depth, mean) || area < h.MinArea || _waterCounts[h.Kind - EntityKind.Crayfish] + h.GroupMin > h.Most ? 0
            : depth == 0 && !WaterCreatures.Bank(h.Kind, ground) ? 0
            : h.Kind == EntityKind.Frog && AirTemperature(x, (int)at.Y, z) < WaterCreatures.FrogAwake ? 0 : h.Weight;
        double sum = WaterCreatures.Homes.Sum(Weight), roll = _rng.NextDouble() * sum;
        if (sum <= 0) return 0;
        var home = WaterCreatures.Homes.First(h => Weight(h) is > 0 and var w && (roll -= w) < 0 || roll <= 0 && Weight(h) > 0);
        double seen = WaterCreatures.Flies(home.Kind) ? FarBirds : WaterCreatures.Swims(home.Kind) && depth == 0 || home.Kind == EntityKind.Whale ? FarBig : 0;
        if (seen > 0 && !UnseenByAll(at, seen)) return 0;
        most = System.Math.Min(most, home.Most - _waterCounts[home.Kind - EntityKind.Crayfish]);
        int group = System.Math.Min(most, home.GroupMin + _rng.Next(home.GroupMax - home.GroupMin + 1));
        return SpawnWaterGroup(home.Kind, at, depth, group);
    }

    private int SpawnWaterGroup(EntityKind kind, Vec3d at, int depth, int count)
    {
        var def = Creatures.Get(kind);
        int herd = count > 1 ? _nextHerd++ : 0, came = 0;
        for (int i = 0; i < count; i++)
            for (int k = 0; k < 6; k++)
            {
                double spread = i == 0 && k == 0 ? 0 : kind switch { EntityKind.Jellyfish or EntityKind.Gull => 5, EntityKind.Dolphin or EntityKind.ReefShark => 3.5, _ => 2.2 };
                double x = at.X + (_rng.NextDouble() - 0.5) * 2 * spread, z = at.Z + (_rng.NextDouble() - 0.5) * 2 * spread;
                if (WaterPlaceFor(kind, x, at.Y, z, depth) is not { } place) continue;
                var e = _entities.SpawnCreature(def, place, (float)(_rng.NextDouble() * System.Math.Tau), WildNutrition(place));
                e.Brain!.HerdId = herd;
                e.Brain.Variant = (byte)(WaterCreatures.Variants(kind) > 1 && (i & 1) == 1 ? WaterCreatures.Drake : WaterCreatures.Hen);
                e.Brain.Timer = _rng.NextDouble() * 3;
                came++;
                break;
            }
        return came;
    }

    /// <summary>Wo genau es in dieser Säule erscheint; null, wenn dort kein Platz ist. <paramref name="y"/>: oberster Wasserblock oder die Füße am Ufer.</summary>
    private Vec3d? WaterPlaceFor(EntityKind kind, double x, double y, double z, int depth)
    {
        var body = new EntityBody(Creatures.Get(kind).HalfWidth, Creatures.Get(kind).Height);
        int bx = (int)System.Math.Floor(x), by = (int)System.Math.Floor(y), bz = (int)System.Math.Floor(z);
        Vec3d at;
        if (depth == 0)
        {
            if (Surface(bx, bz, by) is not { } floor || System.Math.Abs(floor - by) > 1 || !WaterCreatures.Bank(kind, _world.GetBlock(bx, floor - 1, bz))) return null;
            at = new Vec3d(x, floor + 0.02, z);
        }
        else
        {
            if (!BlockRegistry.IsStillWater(_world.GetBlock(bx, by, bz)) || BlockRegistry.IsLiquid(_world.GetBlock(bx, by + 1, bz))) return null;
            int deep = FishHabitat.DepthBelow(_world, bx, by, bz);
            double top = by + BlockRegistry.LiquidHeight(_world.GetBlock(bx, by, bz));
            if (kind == EntityKind.Jellyfish && deep < 3) return null;
            double floor = by - deep + 1.02, room = top - floor; // Grund und Wassersäule darüber
            at = new Vec3d(x, kind switch
            {
                EntityKind.Duck => top - WaterCreatures.DuckDraft,
                EntityKind.Jellyfish => top - 1.2 - _rng.NextDouble() * (deep - 2.5),
                EntityKind.Dolphin or EntityKind.ReefShark or EntityKind.Seal => floor + room * (0.25 + 0.4 * _rng.NextDouble()),
                EntityKind.Whale => floor + 1 + _rng.NextDouble() * System.Math.Max(0, room - 10),
                EntityKind.SeaTurtle or EntityKind.Ray => floor + 0.25,
                EntityKind.Gull => top + 7 + _rng.NextDouble() * 5,
                _ => floor,
            }, z);
        }
        return body.Collides(_world, at) ? null : at;
    }

    // ---------------- Für Tests und Probe ----------------

    /// <summary>Für die Probe: Niemand erschrickt sie, damit man sie aus der Nähe ansehen kann.</summary>
    public bool CalmWaterCreaturesForTest { get; set; }

    private long _waterTime, _waterTicks;

    /// <summary>Takte der Wassertiere; in Tests laufen sie schneller als die Uhr (<see cref="TickWaterCreaturesForTest"/>).</summary>
    private long _seaClock;

    /// <summary>Für Tests: wie lange die Wassertiere im Mittel je Takt gebraucht haben (Millisekunden), seit dem letzten Fragen.</summary>
    public double WaterCreatureCostForTest()
    {
        double cost = 0;
        RunOnTick(() =>
        {
            cost = _waterTicks == 0 ? 0 : System.Diagnostics.Stopwatch.GetElapsedTime(0, _waterTime).TotalMilliseconds / _waterTicks;
            _waterTime = _waterTicks = 0;
        });
        return cost;
    }

    /// <summary>Lässt eine Gruppe um diese Säule erscheinen (<paramref name="at"/>: oberster Wasserblock oder die Füße am Ufer) und zählt sie.</summary>
    public int SpawnWaterCreaturesForTest(EntityKind kind, Vec3d at, int count)
    {
        int came = 0;
        RunOnTick(() =>
        {
            var p = at.ToBlockPos();
            came = SpawnWaterGroup(kind, at with { Y = p.Y }, BlockRegistry.IsLiquid(_world.GetBlock(p)) ? FishHabitat.DepthBelow(_world, p.X, p.Y, p.Z) : 0, count);
        });
        return came;
    }

    /// <summary>Für Tests: ein Wassertier, wie der Server es kennt.</summary>
    public sealed record WaterCreatureView(int Id, EntityKind Kind, Vec3d At, float Yaw, string Mood, float Health);

    /// <summary>
    /// Für Tests: so viele Takte nur der Wassertiere auf einmal, ohne auf die Uhr zu warten. <paramref name="each"/> sieht nach jedem Takt alle und
    /// die Welt.
    /// </summary>
    public void TickWaterCreaturesForTest(int ticks, Action<WaterCreatureView[], IBlockAccess>? each = null) => RunOnTick(() =>
    {
        for (int i = 0; i < ticks; i++)
        {
            _seaClock++;
            foreach (var e in _entities.All.ToList())
                if (!e.Removed && WaterCreatures.Is(e.Kind)) Think(e, e.Def!, e.Brain!);
            each?.Invoke([.. _entities.All.Where(e => !e.Removed && WaterCreatures.Is(e.Kind)).Select(e => new WaterCreatureView(e.Id, e.Kind, e.Body.Position, e.Yaw, (e.Brain!.Sea?.Mood ?? SeaMood.Roam).ToString(), e.Health))], _world);
        }
    });

    /// <summary>Für Tests, nur aus <see cref="TickWaterCreaturesForTest"/> heraus: setzt ein Boot an diese Stelle, als führe es dort mit diesem Tempo.</summary>
    public void SailForTest(int id, Vec3d at, double yaw, double speed)
    {
        var e = _entities.Get(id)!;
        (e.Body.Position, e.Yaw, e.Boat!.Hull.Speed) = (at, (float)yaw, speed);
    }

    /// <summary>Für Tests und Probe: Alle dieser Art holen gleich Luft, springen, stoßen zu oder brechen auf, statt damit zu warten.</summary>
    public void HurryWaterCreaturesForTest(EntityKind kind) => RunOnTick(() =>
    {
        foreach (var e in _entities.All)
            if (e.Kind == kind && e.Brain?.Sea is { } m) (m.Breath, m.Next, m.Time) = (0, 0, 0);
    });

    public void RemoveWaterCreaturesForTest() => RunOnTick(() =>
    {
        foreach (var e in _entities.All.ToList())
            if (WaterCreatures.Is(e.Kind)) _entities.Remove(e);
    });

    /// <summary>So viele Sekunden Erscheinen und Verschwinden auf einmal; gibt alle Wassertiere mit Art und Ort zurück.</summary>
    public (EntityKind Kind, Vec3d At)[] WaterCreaturesForTest(int seconds = 0)
    {
        (EntityKind, Vec3d)[] found = [];
        RunOnTick(() =>
        {
            for (int i = 0; i < seconds; i++) SpawnWaterCreatures();
            found = [.. _entities.All.Where(e => !e.Removed && WaterCreatures.Is(e.Kind)).Select(e => (e.Kind, e.Body.Position))];
        });
        return found;
    }
}
