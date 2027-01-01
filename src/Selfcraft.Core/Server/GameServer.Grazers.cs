using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Was die Pflanzenfresser voneinander unterscheidet (<see cref="TemperDef"/>): Wildschafe und Ziegen fliehen bergauf und über Felsstufen, Hasen schlagen
/// Haken, Auerochsen schließen einen Ring um ihre Kälber, Bisons rennen alle zusammen und stoßen um, was im Weg steht, Wildschweine ruhen am Tag.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Bergauf und Haken ----------------

    /// <summary>In diese Richtungen sucht ein fliehendes Tier den Weg nach oben (Bogenmaß neben der Richtung, die geradeaus wegführt), und so weit sieht es.</summary>
    private static readonly double[] Slants = [0, 0.4, -0.4, 0.8, -0.8, 1.2, -1.2];
    private const int LooksUp = 8;

    /// <summary>So lange läuft ein Hase geradeaus, bis er einen Haken schlägt (Sekunden), und so nah muss ihm dafür jemand sein und so weit der Boden eben (Blöcke).</summary>
    private const double HookSeconds = 0.8, HooksWithin = 12, HookRoom = 4;

    /// <summary>Wohin es flieht, statt geradeaus weg.</summary>
    private (double X, double Z) WayOff(ServerEntity e, CreatureBrain b, TemperDef t, double awayX, double awayZ, double far)
    {
        if (t.Zigzags && b.Beast.Act == Act.Flee && far < HooksWithin)
        {
            long beat = (long)System.Math.Floor(Clock / HookSeconds + e.Id * 0.37);
            double turn = ((beat & 1) == 0 ? 1 : -1) * (0.3 + 0.4 * ((beat * 7919 + e.Id * 104729L & 1023) / 1023.0));
            var hook = Turned(awayX, awayZ, turn);
            return LevelAhead(e, hook.X, hook.Z, HookRoom) && LevelAhead(e, awayX, awayZ, HookRoom) ? hook : (awayX, awayZ); // am Hang trüge ihn der Schwung über die Kante
        }
        if (!t.Uphill || far < Falls.Heels) return (awayX, awayZ); // mit dem Verfolger auf den Fersen sucht es nicht lange
        if (DecidesNow(e)) b.Beast.Way = WayUp(e, b, t, awayX, awayZ);
        return b.Beast.Way ?? (awayX, awayZ);
    }

    private static (double X, double Z) Turned(double x, double z, double turn)
    {
        double cos = System.Math.Cos(turn), sin = System.Math.Sin(turn);
        return (x * cos - z * sin, x * sin + z * cos);
    }

    /// <summary>Die Richtung, in der es am weitesten hinaufgeht, ohne dass es an einer Wand oder Kante endet. Null: überall gleich schlecht.</summary>
    private (double X, double Z)? WayUp(ServerEntity e, CreatureBrain b, TemperDef t, double awayX, double awayZ)
    {
        var pos = e.Body.Position;
        int climbs = b.Beast.Penned == false ? t.Climbs : 1, feet = (int)System.Math.Floor(pos.Y + 0.01);
        (double X, double Z)? best = null;
        double most = double.NegativeInfinity;
        foreach (double slant in Slants)
        {
            var (x, z) = Turned(awayX, awayZ, slant);
            int y = feet, steps = 0;
            for (; steps < LooksUp && StepAt((int)System.Math.Floor(pos.X + x * (steps + 1)), (int)System.Math.Floor(pos.Z + z * (steps + 1)), y, climbs) is { } next; steps++) y = next;
            if (steps < 2) continue;
            double score = System.Math.Clamp(y - feet, -4, 6) + 3 * System.Math.Cos(slant) + 0.4 * steps;
            if (score > most) (most, best) = (score, (x, z));
        }
        return best;
    }

    /// <summary>So hoch stünden seine Füße in dieser Säule, wenn es von <paramref name="y"/> aus dorthin geht; null: Es kommt nicht hin.</summary>
    private int? StepAt(int x, int z, int y, int climbs)
    {
        for (int ny = y + climbs; ny >= y - Falls.Painless; ny--)
        {
            ushort ground = _world.GetBlock(x, ny - 1, z);
            if (Gates.HoldsAnimals(ground) || BlockRegistry.IsLiquid(ground)) return null;
            if (BlockRegistry.IsSolid(ground)) return BlockRegistry.IsSolid(_world.GetBlock(x, ny, z)) || BlockRegistry.IsSolid(_world.GetBlock(x, ny + 1, z)) || ny > y + 1 && !IsCrag(ground) ? null : ny;
        }
        return null;
    }

    /// <summary>Fels und Erde, wie sie gewachsen sind: Daran klettern Ziegen hinauf, an Mauern nicht.</summary>
    private static bool IsCrag(ushort id) => BlockRegistry.IsRock(id) || Rocks.IsErratic(id) || BlockIds.IsClimateGround(id) || Soil.IsDirt(id) || BlockIds.IsSward(id);

    /// <summary>
    /// So hoch (Blöcke) muss es springen, um auf den Fels zu kommen, an dem es gerade anstößt. 0: Das kann es nicht, es ist keine natürliche Stufe, oder es ist
    /// eingesperrt.
    /// </summary>
    private int LeapsOnto(ServerEntity e, double dirX, double dirZ)
    {
        if (e.Brain is not { Beast.Penned: false } || !e.Body.OnGround || TemperOf(e) is not { Climbs: > 1 } t) return 0;
        var pos = e.Body.Position;
        int y = (int)System.Math.Floor(pos.Y + 0.01), high = 0;
        double half = e.Body.HalfWidth, ahead = half + 0.3;
        foreach (double side in (ReadOnlySpan<double>)[-half, 0, half])
        {
            int x = (int)System.Math.Floor(pos.X + dirX * ahead - dirZ * side), z = (int)System.Math.Floor(pos.Z + dirZ * ahead + dirX * side), h = 0;
            for (; h <= t.Climbs && _world.GetBlock(x, y + h, z) is var id && BlockRegistry.IsSolid(id); h++)
                if (!IsCrag(id)) return 0;
            high = System.Math.Max(high, h);
        }
        return high <= t.Climbs && !e.Body.Collides(_world, pos + new Vec3d(0, high + 0.1, 0)) ? high : 0;
    }

    /// <summary>Mit diesem Schwung kommt es knapp über eine Stufe dieser Höhe (Blöcke je Sekunde); ein Takt Schwerkraft geht gleich ab.</summary>
    private static double LeapSpeed(int high)
    {
        const double Pull = EntityBody.Gravity * Dt / 2;
        return Pull + System.Math.Sqrt(Pull * Pull + 2 * EntityBody.Gravity * (high + 0.3));
    }

    // ---------------- Der Ring um die Kälber ----------------

    /// <summary>So viel Platz braucht ein Rind im Ring, und so eng ist er mindestens um die Kälber (Blöcke).</summary>
    private const double RingRoom = 1.9, RingLeast = 2.4;

    /// <summary>Etwas hat die Herde erschreckt: Die Auerochsen bleiben bei den Kälbern, bis eine Weile Ruhe ist.</summary>
    private void Guards(CreatureBrain b, Vec3d from, double seconds) => (b.Beast.GuardUntil, b.Beast.GuardFrom) = (Clock + seconds + Temper.RingSeconds, from);

    /// <summary>
    /// Alle Großen der Herde verteilen sich um die Mitte der Kälber, zuerst dort, wo die Gefahr herkommt, mit den Hörnern nach außen. Gibt das Tempo zurück.
    /// </summary>
    private double Guard(ServerEntity e, CreatureDef def, CreatureBrain b, Vec3d danger, ref double wishX, ref double wishZ)
    {
        var m = b.Beast;
        var pos = e.Body.Position;
        if (DecidesNow(e) || m.Post is null) TakePost(e, b, danger);
        if (m.Post is { } post)
        {
            double dx = post.X - pos.X, dz = post.Z - pos.Z, off = System.Math.Sqrt(dx * dx + dz * dz);
            if (off > 0.9)
            {
                (wishX, wishZ) = (dx / off, dz / off);
                Face(e, dx, dz);
                return off > 3 ? def.RunSpeed : def.WalkSpeed * 1.6;
            }
        }
        Face(e, danger.X - pos.X, danger.Z - pos.Z);
        return 0;
    }

    private void TakePost(ServerEntity e, CreatureBrain b, Vec3d danger)
    {
        var m = b.Beast;
        m.Post = null;
        double x = 0, z = 0;
        int calves = 0, rank = 0, all = 1;
        foreach (var o in _entities.All)
        {
            if (o == e || o.Removed || o.Kind != e.Kind || o.Brain is not { } ob || ob.HerdId != b.HerdId || HorizontalDistance(o.Body.Position, e.Body.Position) > 32) continue;
            if (Livestock.IsYoung(ob.Variant)) (x, z, calves) = (x + o.Body.Position.X, z + o.Body.Position.Z, calves + 1);
            else if (Livestock.IsAdult(ob.Variant) && TemperOf(o) is not null) (all, rank) = (all + 1, rank + (o.Id < e.Id ? 1 : 0));
        }
        if (calves == 0) return;
        m.Ring = new Vec3d(x / calves, e.Body.Position.Y, z / calves);
        double wide = System.Math.Max(RingLeast, all * RingRoom / System.Math.Tau), apart = System.Math.Min(System.Math.Tau / all, RingRoom / wide);
        double turn = System.Math.Atan2(danger.Z - m.Ring.Z, danger.X - m.Ring.X) + (rank + 1) / 2 * ((rank & 1) == 0 ? apart : -apart);
        m.Post = m.Ring + new Vec3d(System.Math.Cos(turn) * wide, 0, System.Math.Sin(turn) * wide);
    }

    /// <summary>Steht ein großes Tier der Herde so bei diesem Kalb, dass kein Wolf es holt?</summary>
    private bool IsGuarded(ServerEntity calf)
    {
        if (calf.Brain is not { HerdId: > 0 } b || !Livestock.IsYoung(b.Variant) || Temper.Of(calf.Kind, calf.Breed) is not { Rings: true }) return false;
        foreach (var o in _entities.All)
            if (o.Kind == calf.Kind && !o.Removed && o.Brain is { Beast.Act: Act.Guard or Act.Threaten } ob && ob.HerdId == b.HerdId && HorizontalDistance(o.Body.Position, calf.Body.Position) < RingLeast + 1.5) return true;
        return false;
    }

    // ---------------- Die Herde rennt ----------------

    /// <summary>So weit reißt ein Bison die Herde mit, und so lange rennt sie mindestens; ihr Stoß trifft mit diesem Anteil vom Schaden und nur ab diesem Tempo.</summary>
    private const double StampedeRange = 24, StampedeSeconds = 5, Trampling = 0.5, TramplesFrom = 3;

    /// <summary>Wer einer rennenden Herde im Weg steht, wird umgestoßen. Verletzt wird er nur, wo Tiere angreifen dürfen.</summary>
    private void Trample(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        var v = e.Body.Velocity;
        if (b.AttackCooldown > 0 || v.X * v.X + v.Z * v.Z < TramplesFrom * TramplesFrom) return;
        foreach (var s in _players.Values)
        {
            double dx = s.Position.X - e.Body.Position.X, dz = s.Position.Z - e.Body.Position.Z, far = System.Math.Sqrt(dx * dx + dz * dz);
            if (Unseen(s) || far > def.HalfWidth + PlayerBody.HalfWidth + 0.25 || System.Math.Abs(s.Position.Y - e.Body.Position.Y) > 1.2 || dx * v.X + dz * v.Z <= 0) continue;
            b.AttackCooldown = 2;
            float damage = def.Damage * (float)Trampling * _info.Settings.CreatureStrength;
            if (RuleFor(false) == CreatureHostility.Aggressive && !HurtPlayer(s, damage, DamageCause.Creature, e.Body.Position, DamageType.Blunt, def.Level, who: def.Name)) continue;
            double push = Combat.Shove(damage);
            s.Conn.Send(new KnockbackMsg(far > 0.01 ? new Vec3d(dx / far * push, 4.5, dz / far * push) : new Vec3d(0, 4.5, 0)));
        }
    }

    /// <summary>Die Weltregel, nach der sich ein Pflanzenfresser richtet. <paramref name="hit"/>: Er wurde getroffen; sonst greift in Läufen ohne Raubtiere keiner an.</summary>
    private CreatureHostility RuleFor(bool hit) =>
        KeepPredatorsAwayForTest && !hit && _info.Settings.CreatureHostility == CreatureHostility.Aggressive ? CreatureHostility.Passive : _info.Settings.CreatureHostility;

    // ---------------- Ruhen am Tag ----------------

    /// <summary>So lange ruht eine Rotte und wühlt dann wieder (Sekunden).</summary>
    private const double NapSeconds = 150;

    /// <summary>Wildschweine sind nachts unterwegs: Am Tag liegt die ganze Rotte etwa die halbe Zeit.</summary>
    private bool Naps(ServerEntity e, CreatureBrain b) =>
        _calendar.Daylight > 0.5 && NightAnimal(e) && ((long)(Clock / NapSeconds + (b.HerdId > 0 ? b.HerdId : e.Id) * 0.37) & 1) == 0;

    private static bool NightAnimal(ServerEntity e) => Breeds.Of(e.Kind, e.Breed) is { Nocturnal: true } || Content.NewAnimals.RestsByDay(e.Kind);
}
