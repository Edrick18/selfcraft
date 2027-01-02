using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Was die Monster der Gegenden (<see cref="NewMonsters"/>) sich merken; Zeiten in Sekunden.</summary>
internal sealed class MonsterQuirk
{
    /// <summary>Abgetaucht, eingegraben, erstarrt oder in der Urne; <c>Settled</c>: so lange ist es schon ohne Ziel.</summary>
    public bool Hidden { get; set; }
    public double Settled { get; set; } = 1e6; // frisch erschienen liegt es schon auf der Lauer

    /// <summary>So lange steckt das Bein des Firnstelzers noch im Boden; so lange bleibt der Dünenpflug noch oben.</summary>
    public double Stuck { get; set; }
    public double Surfaced { get; set; }

    /// <summary>Stumpfe Schläge auf die Urne.</summary>
    public int Blows { get; set; }
    public bool Cracked => Blows >= NewMonsters.UrnBlows;

    /// <summary>Wo der Blindkiemer zuletzt etwas hörte und wie lange er noch dorthin will.</summary>
    public Vec3d? Heard { get; set; }
    public double HeardFor { get; set; }

    /// <summary>Steht der Dünenpflug auf losem Boden? Wird ab und zu nachgesehen.</summary>
    public bool Loose { get; set; }
}

/// <summary>
/// Wie die Monster der Gegenden jagen. Jedes hat eine Schwäche: Der Moorschlund ist mit offenem Maul wehrlos, der Dünenpflug auf festem Boden langsam und weich,
/// der Firnstelzer bleibt stecken, der Borkenwicht rührt sich nicht, solange man ihn ansieht, der Blindkiemer hört nur, und die Urne des Urnenkriechers zerspringt
/// unter stumpfen Schlägen. Für alle gilt die Lichtregel (<see cref="ThinkMonster"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So nah muss man dem Moorschlund kommen, bevor er auftaucht; so lange ohne Ziel taucht er wieder ab.</summary>
    private const double BogmawWakes = 6, SettleSeconds = 5;

    /// <summary>So stark zieht die Zunge heran (Blöcke je Sekunde).</summary>
    private const double TonguePull = 8.5;

    /// <summary>Hier bricht der Dünenpflug aus dem Sand, und so lange bleibt er danach oben.</summary>
    private const double PlowBreaks = 2.1, PlowSurfaced = 3.2;

    /// <summary>Tempo des Dünenpflugs, wenn er laufen muss.</summary>
    private const double PlowOnFoot = 2.3;

    /// <summary>So lange steckt der Firnstelzer fest, und so weit daneben trifft er noch.</summary>
    public const double RimestiltStuck = 2.6;

    private const double LanceWide = 0.62;

    /// <summary>So nah wagt sich der Borkenwicht heran, auch wenn man ihn ansieht; so weit wirkt ein Blick, und so breit ist er (Cosinus von 32 Grad).</summary>
    private const double StumplingDares = 3.2, StareReach = 26, StareCone = 0.848;

    /// <summary>So weit hört der Blindkiemer jemanden gehen und rennen; schleichen und stillstehen hört er nicht.</summary>
    private const double HearsWalk = 11, HearsRun = 20;

    /// <summary>So lange geht er einem Geräusch nach, und so frisch muss es sein, damit er zubeißt.</summary>
    private const double HearingLasts = 3, BitesWithin = 0.9;

    /// <summary>So nah weckt man den Urnenkriecher.</summary>
    private const double UrnWakes = 4.2;

    /// <summary>Vor der Jagd und dem Umherstreifen: Zeiten laufen ab, wer lange kein Ziel hat, versteckt sich.</summary>
    private void TickQuirk(ServerEntity e, CreatureDef def, CreatureBrain b, bool hunting)
    {
        var q = b.Quirk ??= new MonsterQuirk { Settled = SettleSeconds, Hidden = def.Kind is EntityKind.Bogmaw or EntityKind.Urnback };
        q.Stuck -= Dt;
        q.Surfaced -= Dt;
        q.HeardFor -= Dt;
        if (hunting) q.Settled = 0;
        else q.Settled += Dt;
        if (def.Kind == EntityKind.Duneplow && _tickCount % 5 == e.Id % 5) q.Loose = Falling.IsLoose(_world.GetBlock((e.Body.Position - new Vec3d(0, 0.3, 0)).ToBlockPos()));
        if (hunting) return;
        bool idle = b.FleeTime <= 0 && b.Path is null && b.Fury <= 0 && q.Settled > SettleSeconds;
        q.Hidden = def.Kind switch
        {
            EntityKind.Bogmaw => idle,
            // um das Licht herum schleicht er weiter, solange niemand hinsieht; allein im Wald steht er still
            EntityKind.Stumpling => Watched(e, def) || idle && b.Bored <= 0 && NearestPlayer(e.Body.Position, MonsterSense) is null,
            EntityKind.Urnback => idle && !q.Cracked,
            EntityKind.Duneplow => q.Loose && q.Surfaced <= 0,
            _ => false,
        };
        ShowQuirk(e, def, b, q);
    }

    /// <summary>Bleibt es liegen, statt umherzustreifen? Versteckte warten, der Firnstelzer kommt nicht los.</summary>
    private static bool StaysPut(CreatureDef def, CreatureBrain b) =>
        b.Quirk is { } q && (q.Stuck > 0 || q.Hidden && def.Kind != EntityKind.Duneplow);

    /// <summary>Was man ihm ansieht (<see cref="Figures.AnimalMotion.IsRegional"/>).</summary>
    private void ShowQuirk(ServerEntity e, CreatureDef def, CreatureBrain b, MonsterQuirk q)
    {
        bool before = b.Beast.Mood == Mood.Stalk;
        SetMood(e, b.Beast, q.Stuck > 0 ? Mood.Threat : q.Hidden ? Mood.Stalk : def.Kind == EntityKind.Palegill && q.HeardFor <= 0 && b.WanderTarget is null ? Mood.Alert : Mood.Calm);
        if (def.Kind == EntityKind.Duneplow && before != q.Hidden) EmitSound(Sound.SandDig, e.Body.Position, 1, Vary());
    }

    private double HuntRegional(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var q = b.Quirk!;
        double speed = def.Kind switch
        {
            EntityKind.Bogmaw => HuntWithTongue(e, def, b, q, target, ref wishX, ref wishZ),
            EntityKind.Duneplow => HuntFromBelow(e, def, b, q, target, ref wishX, ref wishZ),
            EntityKind.Rimestilt => HuntOnStilts(e, def, b, q, target, ref wishX, ref wishZ),
            EntityKind.Stumpling => HuntUnseen(e, def, b, q, target, ref wishX, ref wishZ),
            EntityKind.Palegill => HuntByEar(e, def, b, q, target, ref wishX, ref wishZ),
            _ => HuntInTheUrn(e, def, b, q, target, ref wishX, ref wishZ),
        };
        ShowQuirk(e, def, b, q);
        return speed;
    }

    private static (double X, double Z, double Dist) Towards(ServerEntity e, Vec3d to)
    {
        double dx = to.X - e.Body.Position.X, dz = to.Z - e.Body.Position.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        return (dx / dist, dz / dist, dist);
    }

    private void StartWindUp(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        b.AttackCooldown = def.StrikePause;
        b.WindUp = def.StrikeLead;
        ShowStrike(e, b);
    }

    // ---------------- Moorschlund ----------------

    private double HuntWithTongue(ServerEntity e, CreatureDef def, CreatureBrain b, MonsterQuirk q, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var (x, z, dist) = Towards(e, target.Position);
        if (b.WindUp > 0) // das Maul steht offen, er dreht sich nicht mehr
        {
            b.WindUp -= Dt;
            if (b.WindUp <= 0) Lash(e, def, target);
            return 0;
        }
        if (q.Hidden)
        {
            if (dist > BogmawWakes && b.Fury <= 0) return 0;
            q.Hidden = false;
            b.AttackCooldown = System.Math.Max(b.AttackCooldown, 0.6); // erst taucht er auf, dann reißt er das Maul auf
        }
        e.Yaw = (float)System.Math.Atan2(-x, -z);
        if (dist <= def.AttackRange && System.Math.Abs(target.Position.Y - e.Body.Position.Y) < 1.9 && b.AttackCooldown <= 0 && SeesTarget(Mouth(e, def), target))
        {
            StartWindUp(e, def, b);
            return 0;
        }
        (wishX, wishZ) = (x, z);
        return dist < 1.3 ? 0 : def.RunSpeed;
    }

    private static Vec3d Mouth(ServerEntity e, CreatureDef def) => e.Body.Position + new Vec3d(0, def.Height * 0.5, 0);

    /// <summary>Die Zunge schießt geradeaus: Wer noch davor steht, wird herangezogen.</summary>
    private void Lash(ServerEntity e, CreatureDef def, PlayerSession target)
    {
        var (x, z, dist) = Towards(e, target.Position);
        double ahead = Ahead(e, target.Position, out double beside);
        if (target.Dead || dist > def.AttackRange + PlayerBody.HalfWidth + 0.2 || ahead < 0 || beside > 0.6 || System.Math.Abs(target.Position.Y - e.Body.Position.Y) > 2.1 || !SeesTarget(Mouth(e, def), target)) return;
        if (!HurtPlayer(target, def.Damage * MonsterStrength, DamageCause.Creature, e.Body.Position, def.Attack, def.Level, who: def.Name)) return;
        double pull = System.Math.Min(1, (dist - 0.9) / 2) * TonguePull;
        if (pull > 0) target.Conn.Send(new KnockbackMsg(new Vec3d(-x * pull, 3, -z * pull)));
    }

    /// <summary>So weit liegt ein Ort vor dem Monster, in der Richtung, in die es sieht, und wie weit daneben.</summary>
    private static double Ahead(ServerEntity e, Vec3d at, out double beside)
    {
        double dx = at.X - e.Body.Position.X, dz = at.Z - e.Body.Position.Z, fx = -System.Math.Sin(e.Yaw), fz = -System.Math.Cos(e.Yaw);
        beside = System.Math.Abs(dx * fz - dz * fx);
        return dx * fx + dz * fz;
    }

    // ---------------- Dünenpflug ----------------

    private double HuntFromBelow(ServerEntity e, CreatureDef def, CreatureBrain b, MonsterQuirk q, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var (x, z, dist) = Towards(e, target.Position);
        if (b.WindUp > 0)
        {
            b.WindUp -= Dt;
            if (b.WindUp <= 0) Heave(e, def, target);
            return 0;
        }
        e.Yaw = (float)System.Math.Atan2(-x, -z);
        q.Hidden = q.Loose && q.Surfaced <= 0;
        if (dist <= (q.Hidden ? PlowBreaks : def.AttackRange) && b.AttackCooldown <= 0 && System.Math.Abs(target.Position.Y - e.Body.Position.Y) < 1.6)
        {
            q.Hidden = false;
            q.Surfaced = PlowSurfaced;
            StartWindUp(e, def, b);
            return 0;
        }
        (wishX, wishZ) = (x, z);
        if (q.Hidden && b.AttackCooldown > 0.3 && dist < 5) // taucht nach dem Schlag unter ihm weg und kommt von der Seite wieder
        {
            AroundTarget(x * dist, z * dist, dist, b.Side, dist < 3.5 ? 0.9 : 0, out wishX, out wishZ);
            e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
            return def.RunSpeed * 0.7;
        }
        return dist < 1.1 ? 0 : q.Hidden ? def.RunSpeed : PlowOnFoot;
    }

    /// <summary>Die Schar kracht herunter: Sie trifft jeden, der noch dicht davor steht, und wirft ihn um.</summary>
    private void Heave(ServerEntity e, CreatureDef def, PlayerSession target)
    {
        var (x, z, dist) = Towards(e, target.Position);
        double ahead = Ahead(e, target.Position, out double beside);
        if (target.Dead || dist > def.AttackRange + PlayerBody.HalfWidth || ahead < 0 || beside > 0.75 || System.Math.Abs(target.Position.Y - e.Body.Position.Y) > 1.6) return;
        if (HurtPlayer(target, def.Damage * MonsterStrength, DamageCause.Creature, e.Body.Position, def.Attack, def.Level, who: def.Name))
            target.Conn.Send(new KnockbackMsg(new Vec3d(x * 4.5, 5, z * 4.5)));
    }

    // ---------------- Firnstelzer ----------------

    private double HuntOnStilts(ServerEntity e, CreatureDef def, CreatureBrain b, MonsterQuirk q, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var (x, z, dist) = Towards(e, target.Position);
        if (q.Stuck > 0) return 0; // er zerrt an seinem Bein
        if (b.WindUp > 0)
        {
            b.WindUp -= Dt;
            if (b.WindUp > 0.35) e.Yaw = (float)System.Math.Atan2(-x, -z); // zielt noch mit, dann liegt der Stich fest
            if (b.WindUp <= 0) Lance(e, def, q, target);
            return 0;
        }
        e.Yaw = (float)System.Math.Atan2(-x, -z);
        if (dist <= def.AttackRange && b.AttackCooldown <= 0 && System.Math.Abs(target.Position.Y - e.Body.Position.Y) < 1.9 && SeesTarget(Mouth(e, def), target))
        {
            StartWindUp(e, def, b);
            return 0;
        }
        if (dist < 1.3) // zu nah für den Stich: Er stakst zurück
        {
            (wishX, wishZ) = (-x, -z);
            return def.WalkSpeed;
        }
        (wishX, wishZ) = (x, z);
        return dist < 1.8 ? 0 : def.RunSpeed;
    }

    /// <summary>Das Bein schlägt ein. Trifft es niemanden, steckt es fest.</summary>
    private void Lance(ServerEntity e, CreatureDef def, MonsterQuirk q, PlayerSession target)
    {
        double ahead = Ahead(e, target.Position, out double beside);
        bool struck = !target.Dead && ahead > 0 && ahead <= def.AttackRange + PlayerBody.HalfWidth && beside <= LanceWide && System.Math.Abs(target.Position.Y - e.Body.Position.Y) <= 1.9
            && SeesTarget(Mouth(e, def), target);
        if (!struck)
        {
            q.Stuck = RimestiltStuck;
            return;
        }
        var (x, z, _) = Towards(e, target.Position);
        if (HurtPlayer(target, def.Damage * MonsterStrength, DamageCause.Creature, e.Body.Position, def.Attack, def.Level, who: def.Name))
            target.Conn.Send(new KnockbackMsg(new Vec3d(x * 3, 3.5, z * 3)));
    }

    // ---------------- Borkenwicht ----------------

    /// <summary>Sieht gerade jemand zu ihm hin, und steht nichts dazwischen?</summary>
    private bool Watched(ServerEntity e, CreatureDef def)
    {
        var at = e.Body.Position + new Vec3d(0, def.Height * 0.65, 0);
        foreach (var s in _players.Values)
        {
            if (Unseen(s)) continue;
            var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
            var way = at - eye;
            double far = way.Length;
            if (far > StareReach || far > 0.1 && Along(way, Hunting.Direction(s.Yaw, s.Pitch)) < StareCone * far) continue;
            if (far < 0.1 || VoxelRaycast.Cast(_world, eye, way * (1 / far), far, Content.Animals.PastureRules.StopsShots) is null) return true;
        }
        return false;
    }

    private static double Along(Vec3d way, Vec3d look) => way.X * look.X + way.Y * look.Y + way.Z * look.Z;

    private double HuntUnseen(ServerEntity e, CreatureDef def, CreatureBrain b, MonsterQuirk q, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var (_, _, dist) = Towards(e, target.Position);
        // Aus der Nähe lässt er sich nicht mehr aufhalten, sonst steht er da wie ein Stumpf, solange man hinsieht
        q.Hidden = dist > StumplingDares && b.Swing <= 0 && Watched(e, def);
        return q.Hidden ? 0 : Chase(e, def, b, target, ref wishX, ref wishZ);
    }

    // ---------------- Blindkiemer ----------------

    /// <summary>Hört er diesen Spieler gerade? Schritte ja, Schleichen und Stillstehen nicht; ein Schlag verrät einen immer.</summary>
    private bool Hears(ServerEntity e, PlayerSession s)
    {
        double far = (s.Position - e.Body.Position).Length;
        if (s.AttackCooldown > 0 && far < HearsWalk) return true;
        return PaceOf(s, 0) switch { Pace.Run => far < HearsRun, Pace.Walk => far < HearsWalk, _ => false };
    }

    private double HuntByEar(ServerEntity e, CreatureDef def, CreatureBrain b, MonsterQuirk q, PlayerSession target, ref double wishX, ref double wishZ)
    {
        if (b.Swing > 0) return 0;
        if (Hears(e, target)) (q.Heard, q.HeardFor) = (target.Position, HearingLasts);
        if (q.Heard is not { } noise || q.HeardFor <= 0) // still: Er sucht umher und hebt dazwischen den Kopf, um zu horchen
        {
            q.Heard = null;
            return Wander(e, def, b, ref wishX, ref wishZ);
        }
        if (q.HeardFor > HearingLasts - BitesWithin) return Chase(e, def, b, target, ref wishX, ref wishZ);
        // er läuft noch dorthin, wo er zuletzt etwas gehört hat
        var (x, z, dist) = Towards(e, noise);
        if (dist < 0.8)
        {
            q.HeardFor = 0;
            return 0;
        }
        e.Yaw = (float)System.Math.Atan2(-x, -z);
        (wishX, wishZ) = (x, z);
        return def.RunSpeed * 0.8;
    }

    // ---------------- Urnenkriecher ----------------

    private double HuntInTheUrn(ServerEntity e, CreatureDef def, CreatureBrain b, MonsterQuirk q, PlayerSession target, ref double wishX, ref double wishZ)
    {
        if (q.Hidden)
        {
            if (Towards(e, target.Position).Dist > UrnWakes && b.Fury <= 0) return 0; // ein Krug wie jeder andere
            q.Hidden = false;
            b.AttackCooldown = System.Math.Max(b.AttackCooldown, 0.6); // erst kommen Beine und Scheren heraus
        }
        return Chase(e, def, b, target, ref wishX, ref wishZ);
    }

    // ---------------- Schwächen ----------------

    /// <summary>Womit man ein Monster gerade trifft: eingegraben fast nur auf Stein, ohne Urne auf weiches Fleisch.</summary>
    private static CreatureDef GuardNow(ServerEntity e, CreatureDef def) => (def.Kind, e.Brain?.Quirk) switch
    {
        (EntityKind.Urnback, { Cracked: true }) => NewMonsters.Cracked,
        (EntityKind.Duneplow, { Hidden: true }) => NewMonsters.Buried,
        _ => def,
    };

    /// <summary>Um so viel stärker wirkt ein Treffer, weil er die Schwäche trifft.</summary>
    private static float WeakNow(CreatureDef def, CreatureBrain b) => (def.Kind, b.Quirk) switch
    {
        (EntityKind.Bogmaw, _) when b.WindUp > 0 => NewMonsters.WeakSpot,
        (EntityKind.Rimestilt, { Stuck: > 0 }) => NewMonsters.WeakSpot,
        (EntityKind.Duneplow, { Loose: false }) => NewMonsters.OnHardGround,
        _ => 1,
    };

    /// <summary>
    /// Ein Schlag mit der Waffe in der Hand: Die Axt fährt tief in den Borkenwicht, alles Stumpfe lässt die Urne springen. Gibt den Faktor auf den Schaden
    /// zurück.
    /// </summary>
    private float StrikeQuirk(ServerEntity e, CreatureDef def, CreatureBrain b, ToolInfo? weapon, DamageType type)
    {
        if (def.Kind == EntityKind.Stumpling && weapon is { Kind: ToolKind.Axe }) return NewMonsters.AxeBite;
        if (def.Kind == EntityKind.Urnback && type == DamageType.Blunt)
        {
            var q = b.Quirk ??= new MonsterQuirk { Settled = SettleSeconds, Hidden = def.Kind is EntityKind.Bogmaw or EntityKind.Urnback };
            if (!q.Cracked)
            {
                q.Blows++;
                EmitSound(Sound.UrnCrack, e.Body.Position + new Vec3d(0, 0.5, 0), q.Cracked ? 1 : 0.6f, q.Cracked ? 0.95f : 1.08f);
            }
        }
        return 1;
    }

    /// <summary>Ein Treffer schreckt es auf: Wer versteckt war, ist es nicht mehr.</summary>
    private void DisturbQuirk(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession by)
    {
        if (!NewMonsters.Is(def.Kind)) return;
        var q = b.Quirk ??= new MonsterQuirk { Settled = SettleSeconds, Hidden = def.Kind is EntityKind.Bogmaw or EntityKind.Urnback };
        q.Settled = 0;
        if (def.Kind != EntityKind.Duneplow) q.Hidden = false;
        if (def.Kind == EntityKind.Palegill) (q.Heard, q.HeardFor) = (by.Position, HearingLasts);
        ShowQuirk(e, def, b, q);
    }

    // ---------------- Erscheinen ----------------

    /// <summary>In welcher Gegend diese dunkle Stelle liegt; unter der Erde zählt nur, ob ein tiefer See daneben ist.</summary>
    private MonsterLand LandAt(int x, int y, int z, int sky)
    {
        var gen = _world.Generator;
        if (sky > 0) return RegionalMonsters.LandOf(gen.ZoneAt(x, z), gen.MarshAt(x, z), gen.IsSwamp(x, z, y - 1), gen.Forest01(x, z));
        if (y > RegionalMonsters.LakeDepth) return MonsterLand.None;
        const int reach = RegionalMonsters.LakeReach;
        int wet = 0;
        for (int dx = -reach; dx <= reach; dx++)
        for (int dz = -reach; dz <= reach; dz++)
        for (int dy = -2; dy <= 0; dy++)
            if (BlockRegistry.IsLiquid(_world.GetBlock(x + dx, y + dy, z + dz)) && ++wet >= 6) return MonsterLand.DeepLake;
        return MonsterLand.None;
    }

    private int RegionalNear(Vec3d at) => _entities.CountWhere(e => !e.Removed && NewMonsters.Is(e.Kind) && (e.Body.Position - at).Length < RegionalMonsters.Neighbourhood);

    /// <summary>Statt des gewöhnlichen Monsters vielleicht das der Gegend.</summary>
    private EntityKind OfTheLand(EntityKind usual, int x, int y, int z, int sky, double days, Vec3d at)
    {
        double roll = _rng.NextDouble();
        return roll >= RegionalMonsters.Share || days < 5 ? usual : RegionalMonsters.Choose(usual, LandAt(x, y, z, sky), days, RegionalNear(at), roll);
    }

    /// <summary>In alten Bauwerken wohnt statt des Klüftlings oder Schlickgängers manchmal ein Urnenkriecher.</summary>
    private EntityKind OfTheRuin(EntityKind usual, Vec3d at) => usual is EntityKind.Crawler or EntityKind.Mudwalker
        ? RegionalMonsters.Choose(usual, MonsterLand.Ruin, DaysOfMonsters, RegionalNear(at), _rng.NextDouble()) : usual;

    /// <summary>Tage, seit die ersten Monster kommen dürfen.</summary>
    private double DaysOfMonsters => _calendar.TotalDays - _calendar.StartTime - _info.Settings.GraceDays;

    /// <summary>Faktor auf den Schaden der Monster (Weltregel).</summary>
    private float MonsterStrength => _info.Settings.MonsterStrength;

    private float StrengthOf(CreatureDef def) => def.Category == CreatureCategory.Monster ? MonsterStrength : _info.Settings.CreatureStrength;

    /// <summary>So viele Monster stehen höchstens um einen Spieler (Weltregel).</summary>
    private int MonsterCap => (int)System.Math.Round(MonstersPerPlayer * _info.Settings.MonsterCount);

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Ist es versteckt, steckt es fest, ist seine Urne gesprungen, horcht es gerade?</summary>
    public (bool Hidden, bool Stuck, bool Cracked, bool Hearing, bool WindingUp)? QuirkForTest(int entityId)
    {
        (bool, bool, bool, bool, bool)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId) is { Removed: false, Brain: { } b })
                result = (b.Quirk?.Hidden ?? false, b.Quirk?.Stuck > 0, b.Quirk?.Cracked ?? false, b.Quirk?.HeardFor > 0, b.WindUp > 0 || b.Swing > 0);
        });
        return result;
    }

    /// <summary>Für Tests: die Gegend an einer Stelle, wie sie beim Erscheinen zählt.</summary>
    public MonsterLand LandForTest(BlockPos p, int sky)
    {
        var land = MonsterLand.None;
        RunOnTick(() => land = LandAt(p.X, p.Y, p.Z, sky));
        return land;
    }
}
