using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Wie die besonderen Monster angreifen: Der Dornspucker hält Abstand und schießt, der Huscher kommt in der Meute, beißt und springt zurück, der
/// Erzrücken stampft auf. Für alle gilt dieselbe Lichtregel (<see cref="ThinkMonster"/>): Sie jagen nur, wer im Dunkeln steht oder sie gerade
/// getroffen hat. Zahlen vorläufig.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Das Monster hat ein Ziel im Dunkeln: Was tut es? Gibt das Tempo zurück.</summary>
    private double Hunt(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession target, ref double wishX, ref double wishZ) => def.Kind switch
    {
        EntityKind.Spitter => HuntWithThorns(e, def, b, target, ref wishX, ref wishZ),
        EntityKind.Scurrier => HuntInThePack(e, def, b, target, ref wishX, ref wishZ),
        EntityKind.Hulk => HuntByStomping(e, def, b, target, ref wishX, ref wishZ),
        >= EntityKind.Bogmaw and <= EntityKind.Urnback => HuntRegional(e, def, b, target, ref wishX, ref wishZ), // GameServer.NewMonsters.cs
        _ => Chase(e, def, b, target, ref wishX, ref wishZ),
    };

    /// <summary>Seitwärts um das Ziel herum; <paramref name="outward"/> über 0 führt dabei weiter weg, unter 0 näher heran.</summary>
    private static void AroundTarget(double dx, double dz, double dist, int side, double outward, out double wishX, out double wishZ)
    {
        double x = -dz / dist * side - dx / dist * outward, z = dx / dist * side - dz / dist * outward, n = System.Math.Sqrt(x * x + z * z);
        wishX = x / n;
        wishZ = z / n;
    }

    // ---------------- Dornspucker ----------------

    /// <summary>Näher (Blöcke) lässt er niemanden an sich heran, ohne zurückzuweichen; weiter weg kommt er näher.</summary>
    private const double SpitTooNear = 5.5, SpitTooFar = 10;

    /// <summary>Tempo des Dorns waagerecht und sein Fall; auf 12 Blöcke fliegt er 0,7 s, in der Zeit geht man drei Schritte zur Seite.</summary>
    private const double ThornFlight = 17, ThornFall = 9;

    private static readonly Hunting.ShotInfo SpatThorn = new(ThornFlight, ThornFall, 0, 0, 0, 0, 0.35);

    private static Vec3d SpitMouth(ServerEntity e, CreatureDef def) => e.Body.Position + new Vec3d(0, def.Height * 0.8, 0);

    private double HuntWithThorns(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var pos = e.Body.Position;
        double dx = target.Position.X - pos.X, dz = target.Position.Z - pos.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        e.Yaw = (float)System.Math.Atan2(-dx, -dz);
        if (b.WindUp > 0) // bläht sich auf und steht dabei still
        {
            b.WindUp -= Dt;
            if (b.WindUp <= 0) SpitThorn(e, def, target);
            return 0;
        }
        bool sees = SeesTarget(SpitMouth(e, def), target);
        if (sees && dist <= def.AttackRange && b.AttackCooldown <= 0)
        {
            b.AttackCooldown = def.StrikePause;
            b.WindUp = def.StrikeLead;
            ShowStrike(e, b);
            return 0;
        }
        if (dist < SpitTooNear)
        {
            // weicht zurück, dreht sich dabei um; wer ihm nachläuft, holt ihn ein
            wishX = -dx / dist; wishZ = -dz / dist;
            e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
            return def.RunSpeed;
        }
        if (!sees || dist > SpitTooFar)
        {
            wishX = dx / dist; wishZ = dz / dist;
            return def.RunSpeed * 0.7;
        }
        // im richtigen Abstand ein paar Schritte zur Seite, dann wieder stehen
        b.SidleTime -= Dt;
        if (b.SidleTime < -1.2) { b.SidleTime = 0.6 + _rng.NextDouble(); b.Side = _rng.NextDouble() < 0.5 ? 1 : -1; }
        if (b.SidleTime <= 0) return 0;
        AroundTarget(dx, dz, dist, b.Side, 0, out wishX, out wishZ);
        e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
        return def.WalkSpeed;
    }

    /// <summary>Ist zwischen dem Maul und der Brust des Spielers nichts Festes?</summary>
    private bool SeesTarget(Vec3d mouth, PlayerSession target)
    {
        var way = target.Position + new Vec3d(0, 1.1, 0) - mouth;
        double far = way.Length;
        return far < 0.1 || VoxelRaycast.Cast(_world, mouth, way * (1 / far), far, Content.Animals.PastureRules.StopsShots) is null;
    }

    /// <summary>Der Dorn fliegt im Bogen dorthin, wo das Ziel jetzt steht: Wer in Bewegung bleibt, dem geht er vorbei.</summary>
    private void SpitThorn(ServerEntity e, CreatureDef def, PlayerSession target)
    {
        var from = SpitMouth(e, def);
        var way = target.Position + new Vec3d(0, 1.1, 0) - from;
        double flat = System.Math.Max(0.5, System.Math.Sqrt(way.X * way.X + way.Z * way.Z)), seconds = flat / ThornFlight;
        double off = (_rng.NextDouble() - 0.5) * 0.08, cos = System.Math.Cos(off), sin = System.Math.Sin(off);
        double x = way.X / flat, z = way.Z / flat;
        var v = new Vec3d((x * cos - z * sin) * ThornFlight, way.Y / seconds + ThornFall * seconds / 2, (x * sin + z * cos) * ThornFlight);
        double yaw = System.Math.Atan2(-v.X, -v.Z), pitch = System.Math.Atan2(v.Y, ThornFlight);
        var shot = _entities.SpawnShot(from, (float)yaw, new ItemStack(ItemIds.Thorn, 1), v,
            new ShotState { Shooter = NoShooter, Foe = true, Furious = e.Brain is { Fury: > 0 } b && b.FuryAt == target.Id, Info = SpatThorn, Damage = def.Damage * MonsterStrength, Pitch = pitch, Type = def.Attack });
        shot.PickupDelay = 0.5;
        EmitSound(Sound.ThornSpit, from);
    }

    /// <summary>Der Dorn trifft einen Spieler: Schild und Rüstung zählen wie bei jedem Angriff. Manchmal bleibt er heil am Boden liegen.</summary>
    private void ThornHits(ServerEntity e, PlayerSession s, Vec3d at, Vec3d dir)
    {
        _entities.Remove(e);
        EmitSound(Sound.ArrowHit, at, pitch: 0.9f);
        if (HurtPlayer(s, e.Shot!.Damage, DamageCause.Creature, s.Position - dir, e.Shot.Type, Creatures.Get(EntityKind.Spitter).Level, shot: true, who: Creatures.Get(EntityKind.Spitter).Name))
            s.Conn.Send(new KnockbackMsg(new Vec3d(dir.X * 2, 1.2, dir.Z * 2)));
        if (_rng.NextDouble() < 0.4) SpawnDroppedItem(at, e.Item, Vec3d.Zero, 0.5);
    }

    /// <summary>Der nächste Spieler auf dem Weg des Geschosses, höchstens <paramref name="within"/> Blöcke weit, ohne den mit der Nummer <paramref name="except"/>.</summary>
    private PlayerSession? StruckPlayer(Vec3d from, Vec3d dir, ref double within, int except = NoShooter)
    {
        PlayerSession? struck = null;
        const double Wide = PlayerBody.HalfWidth + 0.08;
        foreach (var s in _players.Values)
        {
            if (s.Dead || s.Id == except || Spectating(s)) continue; // durch Zuschauer geht jedes Geschoss hindurch
            var lo = new Vec3d(s.Position.X - Wide, s.Position.Y - 0.05, s.Position.Z - Wide);
            var hi = new Vec3d(s.Position.X + Wide, s.Position.Y + PlayerBody.Height + 0.05, s.Position.Z + Wide);
            if (Client.GameClient.RayBox(from, dir, lo, hi) is not { } t || t > within) continue;
            within = t;
            struck = s;
        }
        return struck;
    }

    // ---------------- Huscher ----------------

    /// <summary>Nach dem Biss springt er so lange (Sekunden) zurück, dann umkreist er sein Ziel; in diesem Abstand (Blöcke).</summary>
    private const double BiteRetreat = 0.75, CircleNear = 4, CircleFar = 6.5;

    /// <summary>Stirbt einer aus der Meute, stieben die anderen in diesem Umkreis (Blöcke) für diese Zeit (Sekunden) auseinander.</summary>
    private const double PackRadius = 14, PackFright = 4;

    /// <summary>So weit (Blöcke) finden sie danach zurück; auf der Flucht laufen sie weiter, als ein Monster sieht.</summary>
    private const double PackMemory = 45;

    private double HuntInThePack(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var pos = e.Body.Position;
        double dx = target.Position.X - pos.X, dz = target.Position.Z - pos.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        if (b.Retreat > 0)
        {
            b.Retreat -= Dt;
            AroundTarget(dx, dz, dist, b.Side, 2.2, out wishX, out wishZ);
            e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
            return def.RunSpeed;
        }
        if (b.Circle > 0 && dist < CircleFar + 3)
        {
            b.Circle -= Dt;
            if (e.Body.Blocked && b.SideHold <= 0) { b.Side = -b.Side; b.SideHold = 1; }
            AroundTarget(dx, dz, dist, b.Side, dist < CircleNear ? 0.8 : dist > CircleFar ? -0.8 : 0, out wishX, out wishZ);
            e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
            return def.RunSpeed * 0.6;
        }
        return Chase(e, def, b, target, ref wishX, ref wishZ);
    }

    /// <summary>Er hat zugebissen, ob getroffen oder nicht: Er springt zurück und umkreist sein Ziel.</summary>
    private void LeapBack(CreatureBrain b)
    {
        b.Retreat = BiteRetreat;
        b.Circle = 0.8 + _rng.NextDouble() * 2.2;
        b.Side = _rng.NextDouble() < 0.5 ? 1 : -1;
    }

    /// <summary>Einer aus der Meute ist tot: Die anderen erschrecken und kommen erst nach einer Weile wieder.</summary>
    private void FrightenPack(ServerEntity fallen, PlayerSession by)
    {
        foreach (var e in _entities.All)
        {
            if (e == fallen || e.Removed || e.Kind != EntityKind.Scurrier || e.Brain is not { } b || (e.Body.Position - fallen.Body.Position).Length > PackRadius) continue;
            b.FleeTime = PackFright + _rng.NextDouble();
            b.FleeFrom = by.Position;
            b.TargetPlayer = null;
            b.Quarry = by.Id;
        }
    }

    /// <summary>
    /// Der Spieler, den ein erschrecktes Monster vor der Flucht jagte. Es vergisst ihn, sobald es ihn wieder von selbst sieht, und auch, wenn er
    /// fort, tot oder im Licht ist.
    /// </summary>
    private PlayerSession? Remembered(CreatureBrain b, Vec3d pos)
    {
        var s = b.Quarry is { } id && _players.TryGetValue(id, out var known) && !Unseen(known) ? known : null;
        double far = s is null ? double.PositiveInfinity : HorizontalDistance(s.Position, pos);
        if (s is null || far > PackMemory || InLight(s)) { b.Quarry = null; return null; }
        if (far < MonsterSense - 2) b.Quarry = null;
        return s;
    }

    // ---------------- Erzrücken ----------------

    /// <summary>So nah (Blöcke) kommt er, bevor er aufstampft; so viel höher als er selbst muss man sein, damit das Beben einen nicht trifft.</summary>
    private const double QuakeNear = 2.2, QuakeJump = 0.3;

    private double HuntByStomping(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var pos = e.Body.Position;
        double dx = target.Position.X - pos.X, dz = target.Position.Z - pos.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        if (b.WindUp > 0) // hebt sich auf und lässt sich fallen, dabei dreht er sich nicht mehr
        {
            b.WindUp -= Dt;
            if (b.WindUp <= 0) Quake(e, def);
            return 0;
        }
        e.Yaw = (float)System.Math.Atan2(-dx, -dz);
        if (dist <= QuakeNear + PlayerBody.HalfWidth && System.Math.Abs(target.Position.Y - pos.Y) < 2 && b.AttackCooldown <= 0)
        {
            b.AttackCooldown = def.StrikePause;
            b.WindUp = def.StrikeLead;
            ShowStrike(e, b);
            return 0;
        }
        wishX = dx / dist; wishZ = dz / dist;
        return dist < def.HalfWidth + PlayerBody.HalfWidth + 0.3 ? 0 : def.RunSpeed;
    }

    /// <summary>
    /// Der Erzrücken schlägt auf: Das Beben läuft durch den Boden und trifft jeden, der im Umkreis steht. Wer in dem Augenblick springt oder im
    /// Licht steht, dem tut es nichts; das Licht hilft aber nicht dem, der ihn gerade getroffen hat.
    /// </summary>
    private void Quake(ServerEntity e, CreatureDef def)
    {
        var pos = e.Body.Position;
        EmitSound(Sound.HulkQuake, pos + new Vec3d(0, 0.3, 0));
        foreach (var s in _players.Values.ToList())
        {
            double dx = s.Position.X - pos.X, dz = s.Position.Z - pos.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
            if (s.Dead || dist > def.AttackRange + PlayerBody.HalfWidth || System.Math.Abs(s.Position.Y - pos.Y) > 1.6 || LightGuards(s, e) || Airborne(s)) continue;
            if (HurtPlayer(s, def.Damage * MonsterStrength, DamageCause.Creature, pos, def.Attack, def.Level, who: def.Name))
                s.Conn.Send(new KnockbackMsg(new Vec3d(dx / dist * 5, 6, dz / dist * 5)));
        }
    }

    /// <summary>Hat der Spieler gerade keinen Boden unter den Füßen?</summary>
    private bool Airborne(PlayerSession s) =>
        !new EntityBody(PlayerBody.HalfWidth, 0.5).Collides(_world, s.Position with { Y = s.Position.Y - QuakeJump });

    // ---------------- Erscheinen ----------------

    /// <summary>Ein Monster dieser Art erscheint hier, Huscher gleich zu dritt; falsch, wenn es nicht hineinpasst.</summary>
    private bool SpawnMonster(EntityKind kind, Vec3d at)
    {
        var def = Creatures.Get(kind);
        if (!Fits(at)) return false;
        Add(at);
        if (kind != EntityKind.Scurrier) return true;
        int more = MonsterNights.PackSize - 1;
        foreach (var (x, z) in (ReadOnlySpan<(double, double)>)[(1.2, 0.4), (-1, 0.9), (0.3, -1.3), (-1.2, -0.7)])
        {
            var spot = at + new Vec3d(x, 0, z);
            if (more == 0 || !Fits(spot) || !new EntityBody(def.HalfWidth, def.Height).Collides(_world, spot - new Vec3d(0, 1, 0))) continue;
            Add(spot);
            more--;
        }
        return true;

        bool Fits(Vec3d spot) => !new EntityBody(def.HalfWidth, def.Height).Collides(_world, spot);
        void Add(Vec3d spot) => _entities.SpawnCreature(def, spot, (float)(_rng.NextDouble() * System.Math.Tau));
    }

    private bool HulkNear(Vec3d at) => _entities.All.Any(e => e.Kind == EntityKind.Hulk && !e.Removed && (e.Body.Position - at).Length < 64);

    /// <summary>Für Tests: ein Monster erscheint wie von selbst, Huscher als Meute.</summary>
    public bool SpawnMonsterForTest(EntityKind kind, Vec3d at)
    {
        bool done = false;
        RunOnTick(() => done = SpawnMonster(kind, at));
        return done;
    }
}
