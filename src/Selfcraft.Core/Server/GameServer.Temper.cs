using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Führt aus, was <see cref="Temper"/> entscheidet: aufmerken, weggehen, fliehen, anpirschen, drohen, Scheinangriff, Angriff. Entschieden wird alle
/// <see cref="DecideTicks"/> Takte, jedes Tier in einem anderen; dazwischen tut es, was es vorhatte. Ein Wesen haben alle wilden Tiere an Land außer
/// Huhn und Grauwolf; diese beiden, Junge und zahme laufen über den alten Weg (<c>Think</c>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Eine Entscheidung alle fünf Takte (0,25 s).</summary>
    private const int DecideTicks = 5;

    /// <summary>Weiter weg kümmert ein Mensch kein Tier (Blöcke).</summary>
    private const double PersonRange = 48;

    /// <summary>Ab diesem Tempo rennt jemand, bis zu diesem steht er (Blöcke je Sekunde bei gewöhnlichem Lauftempo).</summary>
    private const double RunPace = 5, StandPace = 0.4;

    /// <summary>So lange weiß der Mensch, dass der letzte Angriff nur Schein war (Sekunden).</summary>
    private const double BluffMemory = 30;

    /// <summary>So lange muss es vergeblich gegen eine Wand drücken, bis es die Seite versucht, und so lange, bis es in der Enge ist (Sekunden).</summary>
    private const double StuckVeer = 0.4, StuckCornered = 1.4;

    private double Clock => (double)_tickCount / TicksPerSecond;

    /// <summary>Wesen eines ausgewachsenen Tiers mit eigener Regel, sonst null. Junge halten sich an die Mutter, zahme Tiere sind Menschen gewohnt.</summary>
    private TemperDef? TemperOf(ServerEntity e) =>
        e.Brain is not { } b || Livestock.IsYoung(b.Variant) || e.Harnessed || e.Kind != EntityKind.Bear && (b.Tame || b.Generation >= Chickens.TameGeneration) ? null
        : Temper.Of(e.Kind, e.Breed, b.Variant, _calendar.Seasons && Breeds.Rut(e.Kind, _calendar.YearFraction));

    /// <summary>
    /// So hoch springt ein fliehendes Reh ab (Blöcke je Sekunde: einen halben Block), so lange läuft es dazwischen (Sekunden), und so weit muss der Boden vor
    /// ihm eben sein.
    /// </summary>
    private const double BoundSpeed = 5.2, BoundPause = 0.45, BoundRoom = 5;

    /// <param name="lure">Futter oder ein Partner, zu dem es will, solange sich kein Mensch darum kümmert.</param>
    private void ThinkTempered(ServerEntity e, CreatureDef def, CreatureBrain b, TemperDef t, Vec3d? lure)
    {
        var m = b.Beast;
        m.Since += Dt;
        if (m.Act == Act.Attack && b.TargetPlayer is { } hunted && _players.TryGetValue(hunted, out var runner) && Tires(e, b, runner)) SetAct(e, b, Act.Flee, null); // GameServer.Pursuit.cs
        if (DecidesNow(e)) Decide(e, def, b, t, Trusted(lure, b));
        var person = m.Person is { } id && _players.TryGetValue(id, out var p) && !p.Dead ? p : null;
        double wishX = 0, wishZ = 0, speed = 0;
        if (Swims(e, m)) speed = Wander(e, def, b, ref wishX, ref wishZ);
        else if (t.Spars && lure is null && b.Stun <= 0 && Rams(m) && Spar(e, def, b, ref wishX, ref wishZ) is { } sparring) speed = sparring; // GameServer.Sparring.cs
        else if (lure is { } goal && b.Stun <= 0 && m.Prey < 0 && m.Act is Act.Ignore or Act.Watch or Act.Approach)
        {
            if (m.Act == Act.Ignore) SetMood(e, m, Mood.Calm);
            double dx = goal.X - e.Body.Position.X, dz = goal.Z - e.Body.Position.Z, far = System.Math.Sqrt(dx * dx + dz * dz);
            if (far > 1)
            {
                (wishX, wishZ, speed) = (dx / far, dz / far, def.WalkSpeed * 1.3);
                Face(e, dx, dz);
            }
        }
        else if (b.Stun <= 0) speed = person is null && m.Act is not (Act.Flee or Act.Guard) ? Forage(e, def, b, ref wishX, ref wishZ) : Behave(e, def, b, t, person, ref wishX, ref wishZ);
        if (t.Stampedes && m.Act == Act.Flee) Trample(e, def, b);
        MindEdges(e, b, m.Act is Act.Flee or Act.Attack or Act.Bluff || m.RushSince > 0, ref wishX, ref wishZ, ref speed);
        NoteStuck(e, m, m.Act is Act.Avoid or Act.Flee ? speed : 0);
        if (!e.Body.OnGround)
        {
            m.Landed = Clock;
            // Im Sprung lenkt es nicht: Vor ihm ist es eben, daneben vielleicht nicht
            if (t.Bounds && m.Act == Act.Flee && e.Body.Velocity is var v && System.Math.Sqrt(v.X * v.X + v.Z * v.Z) is > 1 and var pace) (wishX, wishZ) = (v.X / pace, v.Z / pace);
        }
        else if (t.Bounds && m.Act == Act.Flee && speed > def.WalkSpeed && !e.Body.Blocked && Clock - m.Landed > BoundPause && LevelAhead(e, wishX, wishZ, BoundRoom)) e.Body.Velocity = e.Body.Velocity with { Y = BoundSpeed };
        Move(e, b, wishX, wishZ, speed);
    }

    /// <summary>
    /// Nimmt die Strömung es mit, hält es erst auf das Ufer zu (<c>ToShore</c> in <see cref="Wander"/>). Wer angreift, bleibt dran, und wer weg will, schwimmt
    /// zuerst ein Stück davon.
    /// </summary>
    private static bool Swims(ServerEntity e, BeastMind m) =>
        e.Body.Swept && m.Act is not (Act.Attack or Act.Bluff) && (m.Act is not (Act.Avoid or Act.Flee) || m.Since > 3);

    private bool DecidesNow(ServerEntity e) => (_tickCount + e.Id) % DecideTicks == 0;

    private void Decide(ServerEntity e, CreatureDef def, CreatureBrain b, TemperDef t, bool tempted)
    {
        var m = b.Beast;
        if (b.FightTime > 0 && b.TargetPlayer is { } hitter) m.Foe = hitter;
        else if (b.FightTime <= 0) m.Foe = null;

        var person = m.Foe is { } foe && _players.TryGetValue(foe, out var angryAt) && !angryAt.Dead ? angryAt : null;
        bool hit = person is not null;
        var pos = e.Body.Position;
        bool guards = Clock < m.GuardUntil && t.Rings;
        // Pflanzenfresser: Ist niemand so nah, dass sie ihn auch nur rennen hören, spart das den Blick und die Suche nach den Jungen
        var near = person is null && t.Grazer ? MostPressing(e, m, null) : person;
        bool alone = t.Grazer && !hit && (near is null || b.FleeTime <= 0 && m.Act == Act.Ignore && (near.Position - pos).Length > t.Notice * Temper.Loudest);
        var young = !alone && (b.Variant == Livestock.Female || t.Rings) && b.HerdId > 0 ? YoungOf(e, b) : null;
        person = alone ? null : t.Grazer ? near : person ?? MostPressing(e, m, young);
        if (person is null)
        {
            (m.Person, m.Spooked) = (null, false);
            SetAct(e, b, b.FleeTime > 0 ? Act.Flee : guards ? Act.Guard : Act.Ignore, null);
            return;
        }

        var way = person.Position - pos;
        double far = way.Length;
        // Wie schnell der Mensch von sich aus näher kommt; was das Tier dazu tut, zählt nicht
        var step = person.Id == m.Person ? person.Position - m.PersonAt : Vec3d.Zero;
        double closing = far > 0.1 ? -Along(step, way) / far / (DecideTicks * Dt) : 0;
        (m.Person, m.PersonAt) = (person.Id, person.Position);

        double youngFar = double.PositiveInfinity;
        m.Young = -1;
        foreach (var y in young ?? [])
            if ((y.Body.Position - person.Position).Length is var d && d < youngFar) (youngFar, m.Young) = (d, y.Id);

        bool left = Leaves(m, person);
        double fed = left ? 1 : m.Fed; // hat gerade aufgegeben: Er ist eine Weile keine Beute
        bool hungry = fed < Hunger.Hungry;
        var s = new Situation
        {
            Distance = far, YoungDistance = youngFar, Range = Hunger.PersonRange(e.Kind, AirAt(pos)), Fed = fed, Left = left, Pack = !left && PackHunts(e, b, person), Health = e.Health / def.Health, Pace = PaceOf(person, System.Math.Sqrt(step.X * step.X + step.Z * step.Z) / (DecideTicks * Dt)), Closing = closing,
            Seen = far < PersonRange && SeesTarget(pos + new Vec3d(0, def.Height * 0.85, 0), person),
            Keen = ClassFactor(person, Content.Classes.ClassStat.SeekRange),
            Meat = hungry && (Hunger.Smells(person.Inventory.SelectedStack.Id) || Hunger.Smells(person.OffHand.Id)),
            Food = (hungry || m.Food >= 0 && m.Fed < Hunger.Sated) && FoodFor(e, m) is { } food && (food.Body.Position - pos).Length <= far,
            Cornered = Clock < m.CorneredUntil, Night = _calendar.Daylight < 0.3, Hit = hit, Rule = t.Grazer ? RuleFor(hit) : _info.Settings.CreatureHostility,
            Penned = m.Penned == true, Dozes = m.Mood == Mood.Rest, Tempted = tempted, Since = m.Since, Bluffed = Clock < m.BluffedUntil,
        };
        bool spooked = b.FleeTime > 0 && !hit; // vor einem Raubtier, oder die Herde läuft
        // War es ein Raubtier, ist die Flucht danach vorbei; vor dem Menschen flieht es zu Ende und sieht dann zurück
        bool calms = t.Grazer && m.Spooked && b.FleeFrom is { } from && HorizontalDistance(from, person.Position) > 8;
        var act = spooked ? Act.Flee : Temper.Next(t, s, calms ? Act.Ignore : m.Act, _rng.NextDouble());
        m.Spooked = spooked;
        if (guards && act is Act.Ignore or Act.Watch or Act.Avoid) act = Act.Guard;
        if (m.Duel is not null && act == Act.Watch) act = Act.Ignore; // Widder, die sich messen, stört nur, wer ihnen zu nahe kommt
        if (t.Grazer && act == Act.Flee && !spooked) AlarmOthers(e, b, person.Position, 1.5); // eines flieht vor ihm, und solange laufen alle
        if (t.ComesTo > 0 && act == Act.Avoid && m.Act == Act.Watch && far > t.Near) (m.Left, m.LeaveUntil) = (person.Id, Clock + Hunger.HuntRest); // genug gesehen
        if (hit && act == Act.Flee)
        {
            // Zu schwer verletzt: Es gibt auf und kommt nicht gleich wieder
            b.FightTime = 0;
            m.Foe = null;
            b.FleeTime = 8;
            b.FleeFrom = person.Position;
        }
        SetAct(e, b, act, person);

        static double Along(Vec3d a, Vec3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }

    private void SetAct(ServerEntity e, CreatureBrain b, Act act, PlayerSession? person)
    {
        var m = b.Beast;
        if (act != m.Act)
        {
            (m.Act, m.Since) = (act, 0);
            b.WanderTarget = null;
            if (act == Act.Attack) StartChase(m);
            if (act == Act.Bluff) m.BluffedUntil = Clock + BluffMemory;
            if (act is Act.Threaten or Act.Attack) b.NoiseWait = 0; // man hört es, bevor es rennt
            if (act is not (Act.Ignore or Act.Watch)) (m.RestUntil, m.Prey, m.RushSince) = (0, -1, 0);
        }
        // Nur wer auf jemanden losgeht, hat ein Ziel: Daran hängen Musik, Schlaf und Schläge
        b.TargetPlayer = act is Act.Attack or Act.Bluff ? person?.Id : null;
        if (b.TargetPlayer is null) b.TargetDistance = double.PositiveInfinity;
        if (act != Act.Ignore) SetMood(e, m, act == Act.Watch && Temper.Of(e.Kind, e.Breed) is { Hides: true } ? Mood.Stalk : Temper.MoodOf(act)); // der Hase drückt sich
    }

    /// <summary>Was es gerade tut, für einen Takt. Gibt das Tempo zurück.</summary>
    private double Behave(ServerEntity e, CreatureDef def, CreatureBrain b, TemperDef t, PlayerSession? person, ref double wishX, ref double wishZ)
    {
        var m = b.Beast;
        var pos = e.Body.Position;
        var at = t.Grazer && m.Spooked && b.FleeFrom is { } danger ? danger : person?.Position ?? b.FleeFrom ?? pos;
        double dx = at.X - pos.X, dz = at.Z - pos.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        switch (m.Act)
        {
            case Act.Watch:
                if (!t.Hides) Face(e, dx, dz); // wer sich drückt, rührt sich nicht
                return 0;
            case Act.Guard:
                return Guard(e, def, b, Clock < m.GuardUntil ? m.GuardFrom : at, ref wishX, ref wishZ); // GameServer.Grazers.cs
            case Act.Avoid or Act.Flee:
                (wishX, wishZ) = (-dx / dist, -dz / dist);
                (wishX, wishZ) = WayOff(e, b, t, wishX, wishZ, dist); // GameServer.Grazers.cs
                if (t.Follows && m.Act == Act.Flee) (wishX, wishZ) = BehindTheLeader(e, b, wishX, wishZ);
                (wishX, wishZ) = Veered(m, wishX, wishZ);
                Face(e, wishX, wishZ);
                return m.Act == Act.Flee ? def.RunSpeed : t.AvoidsAt > 0 ? def.RunSpeed * Temper.Trot : def.WalkSpeed * 1.15;
            case Act.Stalk:
                Face(e, dx, dz);
                if (dist < 2.5) return 0;
                (wishX, wishZ) = (dx / dist, dz / dist);
                return def.WalkSpeed * 1.5;
            case Act.Approach:
                Face(e, dx, dz);
                (wishX, wishZ) = (dx / dist, dz / dist);
                return def.WalkSpeed * 1.2;
            case Act.Threaten:
                EmitGrowl(e, def, b);
                Face(e, dx, dz);
                // Die Mutter stellt sich zwischen den Menschen und das Junge
                if (_entities.Get(m.Young) is { Removed: false } young && HorizontalDistance(young.Body.Position, at) is < Temper.YoungClear and > 0.5 and var gap)
                {
                    var guard = young.Body.Position + (at - young.Body.Position) * (System.Math.Min(2.5, gap / 2) / gap);
                    double gx = guard.X - pos.X, gz = guard.Z - pos.Z, off = System.Math.Sqrt(gx * gx + gz * gz);
                    if (off > 1.5 && dist > 3)
                    {
                        (wishX, wishZ) = (gx / off, gz / off);
                        return def.WalkSpeed * 1.6;
                    }
                }
                return 0;
            case Act.Bluff:
                EmitGrowl(e, def, b);
                Face(e, dx, dz);
                (wishX, wishZ) = (dx / dist, dz / dist);
                return System.Math.Clamp((dist - Temper.BluffStop + 0.4) * 4, 0, def.RunSpeed); // bremst kurz davor
            case Act.Attack when person is not null:
                EmitGrowl(e, def, b);
                return Hound(e, def, b, person, ref wishX, ref wishZ); // GameServer.Pursuit.cs
            default:
                return Forage(e, def, b, ref wishX, ref wishZ);
        }
    }

    /// <summary>Ist einer aus seinem Rudel schon hinter diesem Menschen her?</summary>
    private bool PackHunts(ServerEntity e, CreatureBrain b, PlayerSession person) =>
        b.HerdId > 0 && e.Kind == EntityKind.Wolf && _hunters.Any(o => o != e && !o.Removed && o.Kind == e.Kind && o.Brain is { } ob && ob.HerdId == b.HerdId && ob.Beast.Act == Act.Attack && ob.TargetPlayer == person.Id);

    /// <summary>Das Leittier einer Herde: die älteste Kuh in der Nähe, ohne Kühe der älteste Bulle. Null: Es führt selbst oder ist allein.</summary>
    private ServerEntity? HerdLeader(ServerEntity e, CreatureBrain b)
    {
        if (b.HerdId == 0) return null;
        var lead = e;
        foreach (var o in _entities.All)
        {
            if (o == e || o.Removed || o.Kind != e.Kind || o.Brain is not { } ob || ob.HerdId != b.HerdId || !Livestock.IsAdult(ob.Variant) || HorizontalDistance(o.Body.Position, e.Body.Position) > 48) continue;
            bool cow = ob.Variant == Livestock.Female, now = lead.Brain!.Variant == Livestock.Female;
            if (cow != now ? cow : o.Id < lead.Id) lead = o;
        }
        return lead == e ? null : lead;
    }

    /// <summary>Auf der Flucht hält sich die Herde an das Leittier: weg von der Gefahr, aber dorthin, wo es läuft.</summary>
    private (double X, double Z) BehindTheLeader(ServerEntity e, CreatureBrain b, double awayX, double awayZ)
    {
        if (DecidesNow(e)) b.Beast.Lead = HerdLeader(e, b)?.Id ?? -1;
        if (_entities.Get(b.Beast.Lead) is not { Removed: false } lead) return (awayX, awayZ);
        var spot = lead.Body.Position + lead.Body.Velocity * 0.6;
        double dx = spot.X - e.Body.Position.X, dz = spot.Z - e.Body.Position.Z, far = System.Math.Sqrt(dx * dx + dz * dz);
        if (far < 2) return (awayX, awayZ); // nicht in es hinein
        double pull = System.Math.Min(1.2, far / 6), x = awayX * 0.6 + dx / far * pull, z = awayZ * 0.6 + dz / far * pull, all = System.Math.Sqrt(x * x + z * z);
        return all < 0.2 ? (awayX, awayZ) : (x / all, z / all);
    }

    private static void Face(ServerEntity e, double dx, double dz)
    {
        if (System.Math.Abs(dx) + System.Math.Abs(dz) > 1e-6) e.Yaw = (float)System.Math.Atan2(-dx, -dz);
    }

    /// <summary>Drückt es beim Weggehen gegen eine Wand, geht es eine Weile daran entlang; hilft auch das nicht, ist es in der Enge.</summary>
    private void NoteStuck(ServerEntity e, BeastMind m, double speed)
    {
        var v = e.Body.Velocity;
        bool stuck = speed > 0 && System.Math.Sqrt(v.X * v.X + v.Z * v.Z) < speed * 0.25;
        m.Stuck = stuck ? m.Stuck + Dt : System.Math.Max(0, m.Stuck - Dt / 2);
        if (!stuck) return;
        if (m.Stuck > StuckCornered) m.CorneredUntil = Clock + 5;
        if (m.Stuck > StuckVeer && Clock > m.VeerUntil) (m.VeerUntil, m.VeerSide) = (Clock + 1.2, -m.VeerSide);
    }

    private (double X, double Z) Veered(BeastMind m, double x, double z)
    {
        if (Clock > m.VeerUntil) return (x, z);
        const double Turn = 1.3;
        double cos = System.Math.Cos(Turn), sin = System.Math.Sin(Turn) * m.VeerSide;
        return (x * cos - z * sin, x * sin + z * cos);
    }

    /// <summary><paramref name="now"/>: sein Tempo seit der letzten Entscheidung. Das geglättete (<c>Speed</c>) hinkt nach, wenn jemand losrennt.</summary>
    private Pace PaceOf(PlayerSession s, double now)
    {
        double speed = System.Math.Max(s.Speed, now) / WalkPaceOf(s);
        return speed > RunPace ? Pace.Run : s.Sneaking ? Pace.Sneak : speed > StandPace ? Pace.Walk : Pace.Still;
    }

    /// <summary>Der Mensch, auf den es ankommt: der nächste, wobei auch zählt, wie nah er den Jungen ist; der bisherige geht im Zweifel vor.</summary>
    private PlayerSession? MostPressing(ServerEntity e, BeastMind m, List<ServerEntity>? young)
    {
        PlayerSession? best = null;
        double bestFar = PersonRange;
        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            double far = (s.Position - e.Body.Position).Length;
            foreach (var y in young ?? []) far = System.Math.Min(far, (s.Position - y.Body.Position).Length);
            if (s.Id == m.Person) far -= 2;
            if (far < bestFar) (bestFar, best) = (far, s);
        }
        return best;
    }

    /// <summary>Die Jungen einer Mutter in ihrer Nähe.</summary>
    private List<ServerEntity>? YoungOf(ServerEntity e, CreatureBrain b)
    {
        List<ServerEntity>? list = null;
        foreach (var o in _entities.All)
            if (o.Kind == e.Kind && !o.Removed && o.Brain is { } ob && ob.HerdId == b.HerdId && Livestock.IsYoung(ob.Variant) && (o.Body.Position - e.Body.Position).Length < 32)
                (list ??= []).Add(o);
        return list;
    }

    /// <summary>Wehrt es sich nach einem Treffer, oder flieht es? Wer es aus der Ferne trifft, den kann es nicht stellen.</summary>
    private bool Stands(ServerEntity e, TemperDef t, PlayerSession attacker, bool forYoung) =>
        _info.Settings.CreatureHostility != CreatureHostility.Off
        && (attacker.Position - e.Body.Position).Length <= Temper.Pursue
        && Temper.StandsAndFights(t, e.Health / e.Def!.Health, forYoung || e.Brain is { Variant: Livestock.Female, HerdId: > 0 } b && YoungOf(e, b) is not null, _rng.NextDouble());

    private void SetMood(ServerEntity e, BeastMind m, Mood mood)
    {
        if (m.Mood == mood) return;
        m.Mood = mood;
        SendToKnowing(e.Id, new EntityMoodMsg(e.Id, mood));
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Hunger eines Tiers setzen, 0 bis 1.</summary>
    public void SetFedForTest(int entityId, double fed) => RunOnTick(() =>
    {
        if (_entities.Get(entityId)?.Brain is { } b) (b.Beast.Fed, b.Beast.NextLook, b.Beast.NoHuntUntil, b.Beast.RestUntil) = (fed, 0, 0, 0);
    });

    /// <summary>Der Spieler geht dorthin, ohne Umweg über sein Spiel: für Läufe in <see cref="HoldForTest"/>.</summary>
    public void WalkForTest(string name, Vec3d to, bool sneaking = false) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) (s.Position, s.Sneaking) = (to, sneaking);
    });

    /// <summary>So lange holt das Tier noch aus, bis sein Schlag trifft (Sekunden); 0: Es holt nicht aus.</summary>
    public double SwingForTest(int entityId)
    {
        double left = 0;
        RunOnTick(() => left = _entities.Get(entityId)?.Brain?.Swing ?? 0);
        return left;
    }

    public float HealthForTest(string name)
    {
        float health = 0;
        RunOnTick(() => health = _players.Values.FirstOrDefault(p => p.Name == name)?.Vitals.Health ?? 0);
        return health;
    }

    /// <summary>Als hätte ein Spieler das Tier oder Monster gerade getroffen.</summary>
    public void MarkHitForTest(int entityId) => RunOnTick(() =>
    {
        if (_entities.Get(entityId)?.Brain is { } b) b.Beast.HitAt = Clock;
    });

    public double SecondsPerDayForTest => 1 / _calendar.DaysPerSecond;

    /// <summary>
    /// Bestand: Tiere, die Wolf und Bär jagen, alle übrigen Tiere mit ihnen zusammen, die Räuber mit ihren Jungen; dazu begonnene Jagden, gerissene und
    /// zu Tode gestürzte Tiere und von selbst gekommene Gruppen von Räubern, seit der Server läuft.
    /// </summary>
    public (int Prey, int Grazers, int Hunters, int Hunts, int Torn, int Fallen, int Packs) CensusForTest()
    {
        (int Prey, int Grazers, int Hunters, int Hunts, int Torn, int Fallen, int Packs) c = default;
        RunOnTick(() =>
        {
            c = (0, 0, 0, _toll.Hunts, _toll.Torn, _toll.Fallen, _toll.Packs);
            foreach (var e in _entities.All)
            {
                if (e.Removed || e.Brain is not { } b || e.Def is not { } def || WaterCreatures.Is(e.Kind)) continue;
                if (def.Category == CreatureCategory.Predator) c.Hunters++;
                if (def.Category != CreatureCategory.Passive) continue;
                c.Grazers++;
                if (Hunger.IsPrey(e.Kind, b.Variant, e.Breed)) c.Prey++;
            }
        });
        return c;
    }

    /// <summary>Alle Kadaver und Knochen: von welchem Tier, wie viel davon schon gefressen ist und wo sie liegen.</summary>
    public (int Id, EntityKind Kind, EntityKind Species, byte Variant, byte Breed, double Eaten, Vec3d At)[] RemainsForTest()
    {
        (int, EntityKind, EntityKind, byte, byte, double, Vec3d)[] result = [];
        RunOnTick(() => result = [.. _entities.All.Where(e => !e.Removed && Remains.Is(e.Kind)).Select(e => (e.Id, e.Kind, e.Species, e.Variant, e.Breed, e.Eaten, e.Body.Position))]);
        return result;
    }

    /// <summary>Was ein Tier gerade tut: Verhalten, Stimmung, Hunger, Rasse, seine Beute (−1: keine), Leben und Ort.</summary>
    public (Act Act, Mood Mood, double Fed, byte Breed, int Prey, float Health, Vec3d At)? BeastForTest(int entityId)
    {
        (Act, Mood, double, byte, int, float, Vec3d)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId) is { Removed: false, Brain.Beast: { } m } e) result = (m.Act, m.Mood, m.Fed, e.Breed, m.Prey, e.Health, e.Body.Position);
        });
        return result;
    }
}
