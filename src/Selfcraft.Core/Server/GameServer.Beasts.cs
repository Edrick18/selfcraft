using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Tiere untereinander: Hunger, Jagd und Fressen der Raubtiere, die Furcht ihrer Beute, Junge und ihre Mutter. Die Zahlen stehen in
/// <see cref="Hunger"/>. Ein gerissenes Tier bleibt als Kadaver liegen; bis er aufgefressen ist, kann auch der Spieler ihn ausnehmen.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Für Vergleiche in Tests: ohne Hunger, Jagd, Furcht und Wesen laufen die Tiere wie früher.</summary>
    public bool InstinctsForTest { get; set; } = true;

    /// <summary>So lange haben Landtiere und Monster im letzten Takt gebraucht (Millisekunden).</summary>
    public double LandAnimalMsForTest { get; private set; }

    /// <summary>Alle ausgewachsenen Raubtiere, in jedem Takt neu: Danach sehen sich ihre Beutetiere um.</summary>
    private readonly List<ServerEntity> _hunters = [];

    /// <summary>Begonnene Jagden, gerissene und zu Tode gestürzte Tiere, neue Rudel und Stöße der Widder, seit der Server läuft.</summary>
    private (int Hunts, int Torn, int Fallen, int Packs, int Clashes) _toll;

    private void NoteHunters()
    {
        _hunters.Clear();
        foreach (var e in _entities.All)
            if (!e.Removed && e.Brain is { Sleep: <= 0 } b && Hunger.Hunts(e.Kind, b.Variant, e.Breed)) _hunters.Add(e);
    }

    /// <summary>
    /// Hunger, Mutter und Furcht, bevor ein Tier auf dem gewöhnlichen Weg weiterdenkt. <c>true</c>: Es ist für diesen Takt fertig.
    /// </summary>
    private bool ThinkBeast(ServerEntity e, CreatureDef def, CreatureBrain b, Vec3d? lure)
    {
        if (!InstinctsForTest) return false;
        if (Hunger.Hunts(e.Kind, b.Variant, e.Breed))
        {
            var m = b.Beast;
            m.Fed = Hunger.After(m.Fed, Dt * _calendar.DaysPerSecond * _worked, _calendar.Season == Time.Season.Winter);
            if (b.Portions > m.Portions) m.Fed = System.Math.Min(1, m.Fed + Hunger.Meal(e.Kind, 1)); // Fleisch, das man ihm hingelegt hat (AteLivestock)
            m.Portions = b.Portions;
        }
        if (TemperOf(e) is { } temper)
        {
            if (temper.Grazer) FearHunters(e, b);
            ThinkTempered(e, def, b, temper, e.Kind == EntityKind.Bear ? null : lure);
            return true;
        }
        if (def.Category != CreatureCategory.Predator || Livestock.IsYoung(b.Variant)) FearHunters(e, b);
        if (b.Stun > 0 || b.FightTime > 0 || e.Body.Swept || !Livestock.IsYoungOf(e.Kind, b.Variant)) return false; // im Fluss erst ans Ufer
        double wishX = 0, wishZ = 0;
        if (StayWithMother(e, def, b, lure is not null, ref wishX, ref wishZ) is not { } speed) return false;
        MindEdges(e, b, b.FleeTime > 0, ref wishX, ref wishZ, ref speed);
        Move(e, b, wishX, wishZ, speed);
        return true;
    }

    // ---------------- Beute ----------------

    /// <summary>Sieht ein Beutetier ein Raubtier kommen, flieht es, und die Herde mit ihm. Tiere im Halfter und zahme bleiben, bis eines wirklich jagt.</summary>
    private void FearHunters(ServerEntity e, CreatureBrain b)
    {
        if (_hunters.Count == 0 || b.FleeTime > 1 || e.Harnessed || !DecidesNow(e) || !Hunger.IsPrey(e.Kind, b.Variant, e.Breed)) return;
        bool calm = b.Tame || b.Generation >= Chickens.TameGeneration;
        foreach (var h in _hunters)
        {
            var m = h.Brain!.Beast;
            double fear = m.RushSince > 0 ? Hunger.FearRunning : calm ? 0 : m.Prey < 0 ? Hunger.FearCalm : _rng.NextDouble() < Hunger.WaryChance(e.Kind) ? Hunger.Wary : Hunger.FearStalking;
            if (HorizontalDistance(h.Body.Position, e.Body.Position) >= fear || !Hunger.Takes(h.Kind, h.Breed, e.Kind, b.Variant, e.Breed) || !ClearBetween(e.Body.Position, h.Body.Position)) continue;
            b.FleeTime = 3.5;
            b.FleeFrom = h.Body.Position;
            AlarmOthers(e, b, h.Body.Position, 3, hunter: true);
            return;
        }
    }

    /// <summary>
    /// Eines aus der Herde flieht: Die anderen in der Nähe laufen so lange (Sekunden) mit. Wer Menschen standhält wie der Elch, bleibt, außer
    /// <paramref name="hunter"/> jagt auch ihn. Bisons rennen alle, und Auerochsen stellen sich um ihre Kälber.
    /// </summary>
    private void AlarmOthers(ServerEntity e, CreatureBrain b, Vec3d from, double seconds, bool hunter = false)
    {
        if (b.HerdId == 0) return;
        var kind = Temper.Of(e.Kind, e.Breed);
        bool all = kind is { Stampedes: true };
        bool? calves = kind is { Rings: true } ? null : false;
        foreach (var o in _entities.All)
        {
            if (o == e || o.Kind != e.Kind || o.Brain is not { } ob || ob.HerdId != b.HerdId || ob.FleeTime > 0.5 || o.Harnessed
                || HorizontalDistance(o.Body.Position, e.Body.Position) > (all ? StampedeRange : Livestock.AlarmRange)) continue;
            var t = TemperOf(o);
            if (t is { Rings: true } && (calves ??= Livestock.IsYoung(b.Variant) || YoungOf(e, b) is not null)) Guards(ob, from, seconds);
            else if (all || t is not { ChargesAt: > 0 } || hunter && Hunger.IsPrey(o.Kind, ob.Variant, o.Breed)) (ob.FleeTime, ob.FleeFrom) = (all ? System.Math.Max(seconds, StampedeSeconds) : seconds, from);
        }
    }

    /// <summary>Käme es geradeaus dorthin, auf Kniehöhe gemessen? Ein Zaun und ein geschlossenes Gatter halten auch den Biss ab. <paramref name="hunter"/>: Es sucht erst Beute, und durch Draht sieht es sie.</summary>
    private bool ClearBetween(Vec3d a, Vec3d b, ServerEntity? hunter = null)
    {
        var from = a + new Vec3d(0, 0.5, 0);
        var way = b + new Vec3d(0, 0.5, 0) - from;
        double far = way.Length;
        // Der Strahl geht zwischen den Latten eines Gatters hindurch, ein Maul oder eine Pranke nicht
        for (double d = 0; d < far; d += 0.25)
            if ((from + way * (d / far)).ToBlockPos() is var at && _world.GetBlock(at.X, at.Y, at.Z) is var id && Gates.HoldsAnimals(id) && !(hunter is not null && Tempts(hunter, id))) return false;
        return far < 0.1 || VoxelRaycast.Cast(_world, from, way * (1 / far), far, id => Gates.Blocks(id) && !(hunter is not null && Tempts(hunter, id))) is null;
    }

    // ---------------- Mutter und Junge ----------------

    /// <summary>
    /// Ein Junges bleibt bei der Mutter und läuft bei Gefahr hinter sie; eine scheue Mutter schickt es weiter weg. Gibt das Tempo zurück, null:
    /// Es ist nah genug und tut, was es will, oder es hat keine Mutter hier. <paramref name="busy"/>: Es will gerade an Futter.
    /// </summary>
    private double? StayWithMother(ServerEntity e, CreatureDef def, CreatureBrain b, bool busy, ref double wishX, ref double wishZ)
    {
        if (b.HerdId == 0 || b.Tame || e.Harnessed) return null;
        var m = b.Beast;
        var mother = _entities.Get(m.Mother) is { Removed: false, Brain.Sleep: <= 0 } known && known.Brain!.HerdId == b.HerdId ? known : null;
        if (mother is null)
        {
            if (!DecidesNow(e) || Clock < m.NextCall) return null;
            m.NextCall = Clock + 1; // ohne Mutter ruft es nur jede Sekunde nach ihr
            double near = 32;
            foreach (var o in _entities.All)
                if (o.Kind == e.Kind && !o.Removed && o.Brain is { Variant: Livestock.Female } ob && ob.HerdId == b.HerdId && HorizontalDistance(o.Body.Position, e.Body.Position) is var d && d < near)
                    (near, mother) = (d, o);
            m.Mother = mother?.Id ?? -1;
            if (mother is null) return null;
        }
        var pos = e.Body.Position;
        var home = mother.Body.Position;
        double far = HorizontalDistance(home, pos);
        if (far > 32) { m.Mother = -1; return null; }
        var mm = mother.Brain!.Beast;
        if (b.FleeTime <= 0 && NearestPlayer(pos, 6) is { Speed: > 3 } runner) (b.FleeTime, b.FleeFrom) = (3, runner.Position);
        Vec3d? danger = b.FleeTime > 0 ? b.FleeFrom : mother.Brain.FleeTime > 0 ? mother.Brain.FleeFrom : mm.Act is not (Act.Ignore or Act.Watch or Act.Approach) ? mm.PersonAt : null;
        // Haben die Großen einen Ring geschlossen, drängen sich die Kälber darin
        bool ringed = mm.Act == Act.Guard && mm.Post is not null;
        if (ringed) danger = mm.GuardUntil > Clock ? mm.GuardFrom : mm.PersonAt;
        SetMood(e, m, danger is not null || mm.Act == Act.Watch ? Mood.Alert : Mood.Calm);
        if (ringed)
        {
            home = mm.Ring;
            far = HorizontalDistance(home, pos);
            if (far < 1.2) far = 0;
        }
        else if (danger is { } from)
        {
            bool sentOff = Temper.Of(mother.Kind, mother.Breed) is { Shy: true } && mm.Act is Act.Threaten or Act.Bluff or Act.Attack;
            double ax = home.X - from.X, az = home.Z - from.Z, away = System.Math.Max(0.01, System.Math.Sqrt(ax * ax + az * az)), behind = sentOff ? 10 : mm.Act is Act.Attack or Act.Bluff ? 6 : 2 + 0.6 * (e.Id % 3); // beim Angriff läuft es ihr nicht nach
            home = new Vec3d(home.X + ax / away * behind, home.Y, home.Z + az / away * behind);
            far = HorizontalDistance(home, pos);
        }
        else if (far < 4 || busy) return null;
        if (far < 0.8)
        {
            if (danger is { } seen) Face(e, seen.X - pos.X, seen.Z - pos.Z);
            return 0;
        }
        (wishX, wishZ) = ((home.X - pos.X) / far, (home.Z - pos.Z) / far);
        Face(e, wishX, wishZ);
        return danger is not null || far > 10 ? def.RunSpeed : def.WalkSpeed * 1.4;
    }

    // ---------------- Jagd und Fressen ----------------

    /// <summary>
    /// Was ein Tier mit eigenem Wesen oder ein Raubtier tut, wenn kein Mensch es kümmert: satt ruhen, fressen, jagen, sonst umherstreifen. Pflanzenfresser
    /// streifen nur umher und grasen. Gibt das Tempo zurück.
    /// </summary>
    private double Forage(ServerEntity e, CreatureDef def, CreatureBrain b, ref double wishX, ref double wishZ)
    {
        var m = b.Beast;
        if (e.Body.Swept && m.Prey < 0)
        {
            // Im Fluss ruht und frisst keines: erst ans Ufer
            m.RestUntil = 0;
            SetMood(e, m, Mood.Calm);
            return Wander(e, def, b, ref wishX, ref wishZ);
        }
        if (m.Prey < 0 && Clock >= m.RestUntil && SeekHoney(e, def, b, ref wishX, ref wishZ) is { } toHoney) return toHoney; // Content/Wildlife
        if (!Hunger.Hunts(e.Kind, b.Variant, e.Breed))
        {
            if (Naps(e, b)) { SetMood(e, m, Mood.Rest); b.WanderTarget = null; return 0; }
            SetMood(e, m, Mood.Calm);
            return Wander(e, def, b, ref wishX, ref wishZ);
        }
        if (Clock < m.RestUntil) { SetMood(e, m, Mood.Rest); b.WanderTarget = null; return 0; }
        if (m.Prey >= 0) return Hunt(e, def, b, ref wishX, ref wishZ);
        if (m.Fed < (m.Food >= 0 ? Hunger.Sated : Hunger.Hungry) && FoodFor(e, m) is { } food) return Feed(e, def, b, food, ref wishX, ref wishZ);
        // Der Steppenwolf ruht am Tag, außer er ist halb verhungert
        if (m.Fed >= Hunger.Starving && _calendar.Daylight > 0.5 && NightAnimal(e)) { SetMood(e, m, Mood.Rest); b.WanderTarget = null; return 0; }
        if (m.Fed < Hunger.Hungry && Clock >= m.NoHuntUntil && DecidesNow(e) && Clock >= m.NextLook)
        {
            m.NextLook = Clock + 1.5;
            if (ChoosePrey(e, b) is { } prey)
            {
                (m.Prey, m.HuntSince, m.RushSince) = (prey.Id, Clock, 0);
                _toll.Hunts++;
            }
        }
        SetMood(e, m, Mood.Calm);
        if (m.Fed >= Hunger.Hungry || m.Prey >= 0) m.HungrySince = null; else m.HungrySince ??= Clock;
        return Wander(e, def, b, ref wishX, ref wishZ);
    }

    /// <summary>Der Kadaver oder das lose Stück, zu dem es will. Gesucht wird nur ab und zu; was es einmal hat, behält es, bis es weg ist.</summary>
    private ServerEntity? FoodFor(ServerEntity e, BeastMind m)
    {
        var pos = e.Body.Position;
        if (_entities.Get(m.Food) is { Removed: false } known && IsFood(known) && HorizontalDistance(known.Body.Position, pos) <= Hunger.Sight * 1.5 && Clock - m.FoodSince < Hunger.HuntSeconds) return known;
        if (m.Food >= 0)
        {
            // Nicht hingekommen: eine Weile nicht mehr versuchen, sonst steht es ewig vor dem Zaun
            bool gaveUp = Clock - m.FoodSince >= Hunger.HuntSeconds;
            (m.Food, m.Chewed) = (-1, 0);
            if (gaveUp) m.NextLook = Clock + Hunger.HuntRest;
        }
        if (Clock < m.NextLook || Clock < m.NextSniff) return null;
        m.NextSniff = Clock + 0.5;
        ServerEntity? best = null;
        double near = Hunger.Sight;
        foreach (var o in _entities.All)
            if (IsFood(o) && (o.Body.Position - pos).Length is var d && d < near) (near, best) = (d, o);
        if (best is null) return null;
        (m.Food, m.FoodSince) = (best.Id, Clock);
        return best;

        static bool IsFood(ServerEntity o) => !o.Removed && (o.Kind == EntityKind.Carcass ? o.Loot is null && o.Eaten < 1 && !Hunger.Hunts(o.Species, 0) : o.Kind == EntityKind.Item && Hunger.Eats(o.Item.Id));
    }

    private double Feed(ServerEntity e, CreatureDef def, CreatureBrain b, ServerEntity food, ref double wishX, ref double wishZ)
    {
        var m = b.Beast;
        double dx = food.Body.Position.X - e.Body.Position.X, dz = food.Body.Position.Z - e.Body.Position.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        double reach = def.HalfWidth + 0.5 + (food.Kind == EntityKind.Carcass ? food.Body.HalfWidth : 0);
        if (dist > 0.05) Face(e, dx, dz);
        if (dist > reach)
        {
            SetMood(e, m, Mood.Calm);
            (wishX, wishZ) = (dx / dist, dz / dist);
            return def.WalkSpeed * 1.5;
        }
        SetMood(e, m, Mood.Graze);
        m.FoodSince = Clock; // da ist es, und solange es frisst, bleibt es
        b.WanderTarget = null;
        m.Chewed += Dt;
        if (m.Chewed < (food.Kind == EntityKind.Carcass ? Hunger.CarcassSeconds : Hunger.BiteSeconds)) return 0;
        m.Chewed = 0;
        if (food.Kind == EntityKind.Item)
        {
            if (food.Item.Count <= 1) _entities.Remove(food);
            else food.Item = food.Item with { Count = food.Item.Count - 1 };
            Swallow();
            return 0;
        }
        double meat = Hunger.MeatOf(Breeds.Def(food.Species, food.Breed), food.Variant, food.Nutrition);
        food.Eaten += 1 / System.Math.Max(1, meat);
        if (food.Eaten > 0.99)
        {
            _entities.Remove(food);
            _entities.SpawnRemains(EntityKind.Bones, food.Species, food.Body.Position, food.Yaw, food.Nutrition, food.Variant, food.Breed);
        }
        Swallow();
        return 0;

        void Swallow()
        {
            m.Fed = System.Math.Min(1, m.Fed + Hunger.Meal(e.Kind, 1));
            e.Brain!.LastAte = GameHours;
            if (m.Fed >= Hunger.Sated || food.Removed && m.Fed >= Hunger.Hungry * 2) (m.Food, m.RestUntil) = (-1, Clock + Hunger.RestSeconds); // legt sich hin
        }
    }

    /// <summary>
    /// Beute in Sicht, die nächste zuerst. Um eine laufende Jagd beginnt kein anderes Rudel eine zweite; das eigene jagt mit, was es schon hetzt.
    /// </summary>
    private ServerEntity? ChoosePrey(ServerEntity e, CreatureBrain b)
    {
        var pos = e.Body.Position;
        foreach (var h in _hunters)
        {
            if (h == e || h.Brain!.Beast.Prey is var chased && chased < 0 || HorizontalDistance(h.Body.Position, pos) > Hunger.OneHunt) continue;
            return b.HerdId > 0 && h.Brain.HerdId == b.HerdId && h.Kind == e.Kind ? _entities.Get(chased) : null;
        }
        ServerEntity? best = null;
        double near = Hunger.Sight;
        foreach (var o in _entities.All)
        {
            if (o.Removed || o.Harnessed || o.Brain is not { } ob || !Hunger.Takes(e.Kind, e.Breed, o.Kind, ob.Variant, o.Breed)) continue;
            double d = HorizontalDistance(o.Body.Position, pos);
            if (d < near && System.Math.Abs(o.Body.Position.Y - pos.Y) < 6 && !IsGuarded(o) && ClearBetween(pos, o.Body.Position, e)) (near, best) = (d, o);
        }
        return best;
    }

    /// <summary>Anschleichen, losrennen, reißen. Kommt es nicht heran, gibt es auf und ruht eine Weile. Gibt das Tempo zurück.</summary>
    private double Hunt(ServerEntity e, CreatureDef def, CreatureBrain b, ref double wishX, ref double wishZ)
    {
        var m = b.Beast;
        var pos = e.Body.Position;
        if (_entities.Get(m.Prey) is not { Removed: false, Def: { } preyDef, Brain: { } pb } prey) { GiveUp(1); return 0; } // ein anderer war schneller
        double dx = prey.Body.Position.X - pos.X, dz = prey.Body.Position.Z - pos.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        bool tired = m.RushSince > 0 && Clock - m.RushSince > m.Breath;
        if (tired || DecidesNow(e) && IsGuarded(prey) || Clock - m.HuntSince > Hunger.HuntSeconds || dist > Hunger.Sight * 1.5) { GiveUp(Hunger.HuntRest); return 0; }

        Face(e, dx, dz);
        (wishX, wishZ) = (dx / dist, dz / dist);
        if (m.RushSince <= 0)
        {
            SetMood(e, m, Mood.Stalk);
            if (dist > Hunger.Rush && !(pb.FleeTime > 0 && dist < Hunger.Rush * 2)) return def.WalkSpeed * 1.2;
            (m.RushSince, m.Breath) = (Clock, Hunger.SprintLeast + _rng.NextDouble() * (Hunger.SprintMost - Hunger.SprintLeast));
        }
        SetMood(e, m, Mood.Calm);
        double reach = def.AttackRange + preyDef.HalfWidth;
        bool level = System.Math.Abs(prey.Body.Position.Y - pos.Y) < 2;
        if (level && WillStrike(def, b, dist, reach)) ShowStrike(e, b);
        b.TargetDistance = dist;
        if (dist <= reach && level && b.AttackCooldown <= 0 && ClearBetween(pos, prey.Body.Position))
        {
            b.AttackCooldown = def.StrikePause;
            if (b.SinceStrike > def.StrikeLead + 0.15) ShowStrike(e, b);
            Seize(e, def, prey, preyDef, pb);
            if (prey.Removed) { GiveUp(1); m.NextLook = 0; return 0; } // gleich zum Kadaver
            (m.RushSince, m.Breath) = (Clock, Hunger.SprintMost); // hat es einmal gepackt, lässt es nicht nach zwei Schritten los
        }
        return dist < reach * 0.6 ? 0 : def.RunSpeed * Hunger.Sprint;

        void GiveUp(double rest)
        {
            (m.Prey, m.RushSince, m.NoHuntUntil) = (-1, 0, Clock + rest);
            b.TargetDistance = double.PositiveInfinity;
            b.WanderTarget = null;
        }
    }

    /// <summary>Biss oder Hieb gegen ein Beutetier: Es klagt, die Herde flieht, und stirbt es, bleibt es als Kadaver liegen.</summary>
    private void Seize(ServerEntity hunter, CreatureDef def, ServerEntity prey, CreatureDef preyDef, CreatureBrain pb)
    {
        if (HurtClock - prey.HurtAt < Combat.GraceSeconds) return; // ein anderer aus dem Rudel war gerade schneller
        prey.HurtAt = HurtClock;
        prey.Health -= Combat.Through(def.Damage, def.Level, preyDef, def.Attack);
        TellHurt(prey);
        pb.Stun = preyDef.Stagger;
        pb.FleeTime = 6;
        pb.FleeFrom = hunter.Body.Position;
        foreach (var o in _entities.All)
            if (o != prey && pb.HerdId > 0 && o.Kind == prey.Kind && o.Brain is { } ob && ob.HerdId == pb.HerdId && !o.Harnessed && HorizontalDistance(o.Body.Position, prey.Body.Position) <= Livestock.AlarmRange)
                if (TemperOf(o) is { Rings: true } && Livestock.IsYoung(pb.Variant)) Guards(ob, hunter.Body.Position, 6);
                else (ob.FleeTime, ob.FleeFrom) = (6, hunter.Body.Position);
        if (prey.Health > 0) return;
        _toll.Torn++;
        CreatureDies(prey, preyDef, torn: true);
    }
}
