using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Tiere und Monster: Erscheinen um die Spieler herum, Verhalten (umherstreifen, fliehen, jagen) und Kampf.
/// Wilde Tiere werden nicht gespeichert, sondern erscheinen immer neu; zahme Tiere bleiben (animals.json).
/// </summary>
public sealed partial class GameServer
{
    public const int AnimalsPerPlayer = 14; // Vintage-Treue 7, Teil 3: Tiere kommen in Herden (vorher 10)
    public const int MonstersPerPlayer = 8;
    private const double DespawnDistance = 128;
    private const double PlayerAttackReach = 4.0;

    private void TickCreatures()
    {
        RefreshDarkness();
        if (_tickCount % TicksPerSecond == 0 && _options.SpawnCreatures) SpawnAndDespawn();
        _waterTicks++;
        _seaClock++;
        if (_tickCount % TicksPerSecond == TicksPerSecond / 2 && _options.SpawnCreatures)
        {
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            SpawnWaterCreatures(); // GameServer.WaterCreatures.cs
            _waterTime += System.Diagnostics.Stopwatch.GetTimestamp() - from;
        }
        if (_tickCount % StructureLife.CheckTicks == StructureLife.CheckTicks / 2 && _options.SpawnCreatures) TickStructureLife(); // Bewohner der Bauwerke (GameServer.StructureLife.cs)

        foreach (var e in _entities.All.ToList())
        {
            if (e.Def is null || e.Brain is null || e.Removed) continue;
            var p = e.Body.Position.ToBlockPos();
            if (!_world.IsLoaded(p.X, p.Y, p.Z)) continue;
            Think(e, e.Def, e.Brain);
            if (e.Body.Position.Y < -10) _entities.Remove(e);
        }
    }

    // ---------------- Verhalten ----------------

    private void Think(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        b.Timer -= Dt;
        b.AttackCooldown -= Dt;
        b.SinceStrike += Dt;
        b.NoiseWait -= Dt;
        b.FleeTime -= Dt;
        b.Stun -= Dt;
        b.FightTime -= Dt;
        if (b.Fleeing && b.FleeTime <= 0) { b.Fleeing = false; b.Provoked = false; }
        var hostility = _info.Settings.CreatureHostility;
        var pos = e.Body.Position;
        var lure = TickHusbandry(e, def, b);
        if (Helpless(e, def, b)) return; // schläft oder hängt an der Leine (GameServer.Outfit.Hunt.cs)
        if (WaterCreatures.Is(def.Kind)) // Krebs, Frosch, Ente, Qualle … (GameServer.WaterCreatures.cs)
        {
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            ThinkWaterCreature(e, def, b);
            _waterTime += System.Diagnostics.Stopwatch.GetTimestamp() - from;
            return;
        }
        if (e.Harnessed && TickDraft(e, def, b)) return; // am Seil, am Göpel oder vor dem Pflug (GameServer.Draft.cs)
        if (def.Category == CreatureCategory.Monster) { ThinkMonster(e, def, b, hostility); return; } // sie meiden Licht (GameServer.Darkness.cs)
        // Vintage-Treue 8, Teil 2: Welpen jagen nicht, sie fliehen wie scheue Tiere
        bool passive = def.Category == CreatureCategory.Passive || Livestock.IsYoungOf(def.Kind, b.Variant);

        // Ziel suchen oder verlieren
        PlayerSession? target = b.TargetPlayer is { } tid && _players.TryGetValue(tid, out var tp) && !tp.Dead ? tp : null;
        if (target is not null && HorizontalDistance(target.Position, pos) > 24) target = null;
        if (target is null && !passive && hostility == CreatureHostility.Aggressive)
        {
            target = NearestPlayer(pos, def.Kind == EntityKind.Bear ? 5 : 7);
        }
        // Vintage-Treue 7, Teil 3: ein wilder Keiler geht auf Spieler los, die ihm zu nahe kommen (Vintage Story: bis Generation 2)
        if (target is null && def.Kind == EntityKind.Pig && b.Variant == Livestock.Male && b.Generation < Livestock.PeacefulGeneration
            && hostility == CreatureHostility.Aggressive && !KeepPredatorsAwayForTest
            && NearestPlayer(pos, 4) is { } near4)
        {
            target = near4;
            b.FightTime = System.Math.Max(b.FightTime, Livestock.Of(def.Kind)!.FightSeconds);
        }
        // Vintage-Treue 8, Teil 2: wer sich wehrt, tut es eine Weile (Vintage Story aggressiveondamage, 15–30 s)
        bool fighter = b.FightTime > 0;
        if (passive && !fighter || b.Fleeing || hostility == CreatureHostility.Off && !b.Provoked) target = null;
        b.TargetPlayer = target?.Id;
        if (target is null) b.TargetDistance = double.PositiveInfinity;
        else EmitGrowl(e, def, b); // GameServer.CreatureNoise.cs

        // Scheue Tiere fliehen vor Spielern, die heranrennen.
        if (passive && b.FleeTime <= 0 && b.Generation < Chickens.TameGeneration && lure is null)
        {
            var near = NearestPlayer(pos, 4);
            if (near is not null && near.Speed > 3) { b.FleeTime = 3; b.FleeFrom = near.Position; }
        }

        double wishX = 0, wishZ = 0, speed = 0;
        if (b.Stun > 0)
        {
            // Nach einem Treffer kurz benommen.
        }
        else if (target is not null) speed = Chase(e, def, b, target, ref wishX, ref wishZ);
        else if (lure is { } goal && b.FleeTime <= 0)
        {
            // Zum Futter in der Hand eines Spielers oder zum Partner
            double dx = goal.X - pos.X, dz = goal.Z - pos.Z;
            double dist = System.Math.Sqrt(dx * dx + dz * dz);
            if (dist > 1.0)
            {
                wishX = dx / dist; wishZ = dz / dist;
                speed = def.WalkSpeed * 1.3;
                e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
            }
        }
        else if (b.FleeTime > 0 && b.FleeFrom is { } from) speed = RunFrom(e, def, from, ref wishX, ref wishZ);
        else speed = Wander(e, def, b, ref wishX, ref wishZ);
        Move(e, b, wishX, wishZ, speed);
    }

    /// <summary>Verfolgt das Ziel und schlägt zu, sobald es in Reichweite ist. Gibt das Tempo zurück.</summary>
    private double Chase(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var pos = e.Body.Position;
        double dx = target.Position.X - pos.X, dz = target.Position.Z - pos.Z;
        double dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist > 0.01) { wishX = dx / dist; wishZ = dz / dist; }
        double speed = def.RunSpeed;
        e.Yaw = (float)System.Math.Atan2(-dx, -dz);
        double reach = def.AttackRange + PlayerBody.HalfWidth;
        if (dist < reach * 0.8) speed = 0; // nicht in den Spieler hineinlaufen
        bool level = System.Math.Abs(target.Position.Y - pos.Y) < 2;
        if (level && WillStrike(b, dist, reach)) ShowStrike(e, b);
        b.TargetDistance = dist;
        if (dist <= reach && level && b.AttackCooldown <= 0)
        {
            b.AttackCooldown = 1.2;
            if (b.SinceStrike > Figures.AnimalMotion.StrikeLead + 0.15) ShowStrike(e, b); // kam überraschend, etwa ein Sprung vor das Maul
            HurtPlayer(target, def.Damage * _info.Settings.CreatureStrength, DamageCause.Creature, pos, def.Attack);
            var push = dist > 0.01 ? new Vec3d(dx / dist * 6, 4.5, dz / dist * 6) : new Vec3d(0, 4.5, 0);
            target.Conn.Send(new KnockbackMsg(push));
        }
        return speed;
    }

    /// <summary>Rennt von einer Stelle weg. Gibt das Tempo zurück.</summary>
    private static double RunFrom(ServerEntity e, CreatureDef def, Vec3d from, ref double wishX, ref double wishZ)
    {
        var pos = e.Body.Position;
        double dx = pos.X - from.X, dz = pos.Z - from.Z;
        double dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        wishX = dx / dist; wishZ = dz / dist;
        e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
        return def.RunSpeed;
    }

    /// <summary>Umherstreifen: ab und zu ein neues Ziel in der Nähe, dazwischen stehen bleiben. Gibt das Tempo zurück.</summary>
    private double Wander(ServerEntity e, CreatureDef def, CreatureBrain b, ref double wishX, ref double wishZ)
    {
        var pos = e.Body.Position;
        if (e.Body.Swept && b.Timer > ShoreSeconds) b.Timer = ShoreSeconds; // gerade erfasst: nicht erst zu Ende trödeln
        if (b.Timer <= 0 && ToShore(e) is { } shore)
        {
            b.Timer = ShoreSeconds;
            b.WanderTarget = shore;
        }
        else if (b.Timer <= 0)
        {
            b.Timer = 3 + _rng.NextDouble() * 6;
            b.WanderTarget = HerdPull(e, b) ?? (_rng.NextDouble() < 0.6
                ? pos + new Vec3d((_rng.NextDouble() - 0.5) * 16, 0, (_rng.NextDouble() - 0.5) * 16)
                : null);
        }
        if (b.WanderTarget is not { } w) return 0;
        double dx = w.X - pos.X, dz = w.Z - pos.Z;
        double dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist < 0.6)
        {
            b.WanderTarget = null;
            return 0;
        }
        wishX = dx / dist; wishZ = dz / dist;
        e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
        return def.WalkSpeed;
    }

    /// <summary>Ein Schritt in die gewünschte Richtung, über eine Stufe mit einem Sprung.</summary>
    private void Move(ServerEntity e, CreatureBrain b, double wishX, double wishZ, double speed)
    {
        bool jump = e.Body.Blocked && speed > 0 && (e.Body.OnGround || e.Body.InWater || e.Body.AtWater);
        e.Body.Step(_world, wishX, wishZ, speed, jump, Dt, b.Stun > 0 ? 2 : 10);
        if (b.WanderTarget is not null && e.Body.Blocked && !jump && !e.Body.AtWater) b.WanderTarget = null; // am Ufer zieht es sich gleich hinauf
    }

    /// <summary>
    /// Holt das Tier jetzt aus? Wenn es in <see cref="Figures.AnimalMotion.StrikeLead"/> Sekunden zuschlagen kann: Die Pause seit dem letzten Schlag
    /// ist dann um, und so schnell, wie der Abstand gerade schrumpft, ist das Ziel dann in Reichweite. Weicht es aus, geht der Schlag ins Leere.
    /// </summary>
    private static bool WillStrike(CreatureBrain b, double dist, double reach)
    {
        const double Lead = Figures.AnimalMotion.StrikeLead;
        double closing = double.IsFinite(b.TargetDistance) ? System.Math.Clamp((b.TargetDistance - dist) / Dt, 0, 10) : 0;
        return b.AttackCooldown <= Lead + Dt / 2 && b.SinceStrike > Figures.AnimalMotion.StrikeSeconds && dist - closing * Lead <= reach;
    }

    private void ShowStrike(ServerEntity e, CreatureBrain b)
    {
        b.SinceStrike = 0;
        SendToKnowing(e.Id, new EntityStrikeMsg(e.Id));
        EmitStrike(e);
    }

    private PlayerSession? NearestPlayer(Vec3d pos, double within)
    {
        PlayerSession? best = null;
        double bestD = within;
        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            double d = (s.Position - pos).Length;
            if (d <= bestD) { bestD = d; best = s; }
        }
        return best;
    }

    private static double HorizontalDistance(Vec3d a, Vec3d b)
    {
        double dx = a.X - b.X, dz = a.Z - b.Z;
        return System.Math.Sqrt(dx * dx + dz * dz);
    }

    // ---------------- Kampf ----------------

    private void HandleAttack(PlayerSession s, int entityId)
    {
        if (s.Dead || s.AttackCooldown > 0) return;
        var e = _entities.Get(entityId);
        if (e is { Kind: EntityKind.Cart, Removed: false } cart)
        {
            PickUpCart(s, cart);
            return;
        }
        if (e is { Boat: not null, Removed: false })
        {
            TakeBoatApart(s, e);
            return;
        }
        if (e is { Wagon: not null, Removed: false })
        {
            PickUpWagon(s, e);
            return;
        }
        if (e is { Fish: not null, Removed: false })
        {
            StrikeFish(s, e); // GameServer.Fishes.Spear.cs
            return;
        }
        if (e?.Def is not { } def || e.Brain is not { } b || e.Removed) return;
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        var center = e.Body.Position + new Vec3d(0, def.Height / 2, 0);
        var weapon = Items.ItemRegistry.Tool(s.Inventory.SelectedStack);
        var gun = Items.GunStats.Of(s.Inventory.SelectedStack, _guns); // mit dem Bajonett sticht man zu, ohne schlägt man nur
        if ((center - eye).Length > PlayerAttackReach + (weapon?.ExtraReach ?? 0) + (gun?.Reach ?? 0) + def.HalfWidth + def.Height / 2) return;

        s.AttackCooldown = Items.ToolForms.AttackSeconds(weapon);
        if (weapon is not null) WearSelected(s);
        // Die Schadensart richtet sich nach der Waffe in der Hand (Schwert und Axt hauen, Speer und Spitzhacke stechen, Hammer, Keule und Faust schlagen)
        EmitSound(Sounds.Struck(weapon, gun is { Stab: > 0 }), center);
        HurtCreature(e, def, b, s, (weapon?.Damage ?? Items.ItemRegistry.FistDamage) + (gun?.Stab ?? 0), weapon?.Penetration ?? 0,
            gun is { Stab: > 0 } ? Items.DamageType.Pierce : Items.DamageTypes.Of(weapon), e.Body.Position - s.Position);
    }

    /// <summary>
    /// Ein Treffer (Faust, Waffe, Pfeil oder Speer) von <paramref name="s"/>: Schaden durch die Rüstung des Tiers gegen die
    /// Schadensart <paramref name="type"/> (<see cref="CreatureDef.ArmorAgainst"/>, mit <paramref name="penetration"/>), Rückstoß in
    /// Richtung <paramref name="push"/>, Fliehen oder Wehren, Alarm in der Herde und gegebenenfalls Tod.
    /// </summary>
    private void HurtCreature(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession s, float damage, float penetration, Items.DamageType type, Vec3d push)
    {
        if (b.Sleep > 0 || b.Doze > 0) WakeCreature(e, b);
        var center = e.Body.Position + new Vec3d(0, def.Height / 2, 0);
        e.Health -= Combat.ThroughArmor(damage, def.ArmorAgainst(type), penetration);
        TellHurt(e);

        double dx = push.X, dz = push.Z;
        double dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        e.Body.Velocity += new Vec3d(dx / dist * def.Knock, def.Knock < 1 ? 0 : 4, dz / dist * def.Knock);
        b.Stun = def.Stagger;
        b.Provoked = true;
        // Vintage-Treue 7, Teil 3: Schweine und Schafe wehren sich; angeschlagen (unter 40 % Leben) fliehen sie meist.
        // Vintage-Treue 8, Teil 2: mit der Wahrscheinlichkeit aus Vintage Story (Bock und Hirsch 50 %, Ziege und Reh nie); Welpen fliehen
        bool pup = Livestock.IsYoungOf(def.Kind, b.Variant);
        bool fighter = def.Category != CreatureCategory.Passive && !pup || b.FightTime > 0
                       || _rng.NextDouble() < Livestock.FightChance(def.Kind, b.Variant);
        // Der Riffhai wehrt sich, bis er schwer verletzt ist
        if (WaterCreatures.FightSeconds(def.Kind) > 0) fighter = _info.Settings.CreatureHostility != CreatureHostility.Off && e.Health > def.Health * 0.35;
        if (fighter && def.Category == CreatureCategory.Passive && Livestock.Is(def.Kind) && e.Health > 0 && e.Health < def.Health * Livestock.FleeHealth && _rng.NextDouble() < 0.8)
        {
            b.Fleeing = true;
            fighter = false;
        }
        // Ein getroffenes Monster wird wütend und folgt seinem Angreifer auch ins Licht. Nur wen es dort nicht erreichen kann, weil er von
        // weither schießt, vor dem zieht es sich ins Dunkle zurück
        if (def.Category == CreatureCategory.Monster)
        {
            RefreshDarkness();
            if (HorizontalDistance(s.Position, e.Body.Position) > MonsterFollows && InLight(s)) fighter = false;
            b.Fury = fighter ? Darkness.FurySeconds : 0;
            b.FuryAt = s.Id;
        }
        if (!fighter)
        {
            b.FleeTime = def.Category == CreatureCategory.Monster ? LightHitFleeSeconds : 6;
            b.FleeFrom = s.Position;
            b.TargetPlayer = null;
            b.FightTime = 0;
        }
        else
        {
            b.TargetPlayer = s.Id;
            b.FightTime = WaterCreatures.FightSeconds(def.Kind) is > 0 and var angry ? angry : Livestock.Of(def.Kind)?.FightSeconds ?? 30;
            b.FleeTime = 0;
        }
        AlarmHerd(e, s);

        if (e.Health > 0) return;
        CreatureDies(e, def);
        if (e.Kind == EntityKind.Scurrier) FrightenPack(e, s); // GameServer.Monsters.cs
    }

    /// <summary>Das Tier oder Monster ist tot: Ausrüstung, Kadaver oder Beute bleiben liegen.</summary>
    private void CreatureDies(ServerEntity e, CreatureDef def)
    {
        var center = e.Body.Position + new Vec3d(0, def.Height / 2, 0);
        EmitDying(e, def);
        DropGear(e); // Pflug oder Karren hinter dem Zugtier (GameServer.Draft.Plow.cs)
        _entities.Remove(e);
        if (e.Harnessed) SpawnDroppedItem(center, new Items.ItemStack(Items.ItemIds.Halter, 1), RandomToss(2), 0.3); // das Halfter überlebt sein Tier
        // Tiere bleiben als Kadaver liegen (ausnehmen mit dem Messer), Monster zerfallen und lassen ihre Beute fallen: nur hier, wo ein
        // Spieler sie getötet hat, nicht im Tageslicht und nicht beim Verschwinden. Küken geben nichts (Vintage Story).
        if (def.Kind == EntityKind.Chicken && e.Brain?.Variant == Chickens.Chick) { }
        else if (Livestock.Of(def.Kind) is { } young && Livestock.IsYoung(e.Brain?.Variant ?? 0))
        {
            // Frischling und Lamm: kleine Ausbeute gleich am Boden (Vintage Story: eigener kleiner Kadaver, vorläufig)
            foreach (var drop in young.BabyDrops)
            {
                int n = Items.BlockDrops.Amount(_rng, drop.Avg, drop.Var);
                if (n > 0) SpawnDroppedItem(center, new Items.ItemStack(drop.Item, n), RandomToss(2), 0.3);
            }
        }
        else if (Remains.LeavesCarcass(def))
        {
            var carcass = _entities.SpawnRemains(EntityKind.Carcass, def.Kind, e.Body.Position, e.Yaw, e.Nutrition, e.Brain?.Variant ?? 0);
            carcass.Body.Velocity = e.Body.Velocity with { X = e.Body.Velocity.X * 0.3, Z = e.Body.Velocity.Z * 0.3 };
        }
        else
        {
            foreach (var drop in def.Drops)
            {
                int n = Items.BlockDrops.Amount(_rng, drop.Avg, drop.Var);
                if (n > 0) SpawnDroppedItem(center, new Items.ItemStack(drop.Item, n), RandomToss(2), 0.3);
            }
        }
    }

    // ---------------- Erscheinen und Verschwinden ----------------

    /// <summary>Für den Probelauf: Raubtiere und Monster verschwinden, damit späte Stufen nicht an einem Wolfsbiss scheitern.</summary>
    public bool KeepPredatorsAwayForTest { get; set; }

    /// <summary>Für den Probelauf: lebende Tiere und Monster im Umkreis entfernen (ein Küken lief einmal vor den Kadaver).</summary>
    public void RemoveCreaturesNearForTest(Vec3d at, double radius) => RunOnTick(() =>
    {
        foreach (var e in _entities.All.ToList())
            if (e.Def is not null && !e.Removed && (e.Body.Position - at).Length < radius) _entities.Remove(e);
    });

    /// <summary>Für den Probelauf: genau dieses Tier entfernen.</summary>
    public void RemoveCreatureForTest(int entityId) => RunOnTick(() =>
    {
        if (_entities.Get(entityId) is { } e) _entities.Remove(e);
    });

    private void SpawnAndDespawn()
    {
        var settings = _info.Settings;
        double daylight = _calendar.Daylight;

        foreach (var e in _entities.All.ToList())
        {
            if (e.Def is null || e.Removed) continue;
            if (e.Brain?.Tame == true) continue; // zahme Tiere bleiben
            bool anyoneNear = _players.Values.Any(s => HorizontalDistance(s.Position, e.Body.Position) < DespawnDistance);
            if (!anyoneNear) { _entities.Remove(e); continue; }

            // Schlickgänger zerfallen im Tageslicht langsam zu Schlamm, auch Dornspucker und Huscher vergehen.
            if (e.Def.Fades && daylight > 0.5 && _rng.NextDouble() < 0.05)
            {
                var p = (e.Body.Position + new Vec3d(0, LightTop(e.Def), 0)).ToBlockPos();
                if (_world.IsLoaded(p.X, p.Y, p.Z) && LightRegion.At(_world, p.X, p.Y, p.Z).Sky >= 12)
                {
                    EmitDying(e, e.Def, 0.6f);
                    _entities.Remove(e);
                }
            }
            if (settings.CreatureHostility == CreatureHostility.Off && e.Def.Category == CreatureCategory.Monster) _entities.Remove(e);
            else if (KeepPredatorsAwayForTest && e.Def.Category is CreatureCategory.Monster or CreatureCategory.Predator) _entities.Remove(e);
        }

        bool monstersAllowed = settings.CreatureHostility != CreatureHostility.Off
                               && _calendar.TotalDays - _calendar.StartTime >= settings.GraceDays;

        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            int animals = 0, wild = 0, monsters = 0;
            foreach (var e in _entities.All)
            {
                if (e.Def is null || WaterCreatures.Is(e.Kind) || HorizontalDistance(s.Position, e.Body.Position) > 96) continue;
                if (e.Def.Category == CreatureCategory.Monster) monsters++;
                else
                {
                    animals++;
                    if (e.Brain?.Tame != true) wild++;
                }
            }
            if (animals < AnimalsPerPlayer) TrySpawnAnimals(s, wild);
            if (monstersAllowed && monsters < MonstersPerPlayer)
            {
                for (int i = 0; i < 3; i++) TrySpawnMonster(s, daylight);
            }
        }
    }

    /// <summary>
    /// Ein Versuch, eine Herde um den Spieler erscheinen zu lassen. Boden, Arten und Dichte richten sich nach der Klimazone der Stelle
    /// (<see cref="Wildlife"/>); <paramref name="wild"/> ist die Zahl der wilden Tiere, die schon um ihn stehen (die eigene Herde im Pferch soll
    /// die karge Tundra nicht leeren).
    /// </summary>
    private void TrySpawnAnimals(PlayerSession s, int wild)
    {
        double angle = _rng.NextDouble() * System.Math.Tau;
        double dist = 24 + _rng.NextDouble() * 40;
        int x = (int)System.Math.Floor(s.Position.X + System.Math.Cos(angle) * dist);
        int z = (int)System.Math.Floor(s.Position.Z + System.Math.Sin(angle) * dist);
        if (Surface(x, z, (int)s.Position.Y) is not { } y) return;
        var zone = _world.Generator.ZoneAt(x, z);
        if (!Wildlife.LivesOn(_world.GetBlock(x, y - 1, z), zone)) return;
        if (_players.Values.Any(p => HorizontalDistance(p.Position, new Vec3d(x, y, z)) < 20)) return;

        var fauna = Wildlife.Of(zone, Wildlife.IsOasis(_world.Generator, x, z));
        if (wild >= fauna.Cap || fauna.Chance < 1 && _rng.NextDouble() >= fauna.Chance) return;
        var weights = Wildlife.Weights(fauna, _climate.MeanTemperature(x, z), _world.Generator.Rain(x, z, y - 1) / 255.0, y);
        if (Wildlife.Pick(weights, _rng.NextDouble()) is not { } kind) return;
        // Vintage-Treue 7, Teil 3: als Herde mit gemeinsamer Kennung
        SpawnHerd(kind, new Vec3d(x + 0.5, y + 0.05, z + 0.5), spot => StandsOnLand(spot, zone), Wildlife.HerdOf(kind, zone, _rng));
    }

    /// <summary>So tief (Blöcke) darf der Boden unter einem Herdentier liegen, das neben dem ersten erscheint: am Hang fällt es ein Stück.</summary>
    private const int HerdDrop = 3;

    /// <summary>Steht ein Tier hier auf Boden, auf dem Tiere erscheinen? Sonst käme der Rand einer Herde auf Eis, in einem See oder auf einem Dach an.</summary>
    private bool StandsOnLand(Vec3d spot, ClimateZone zone) => Wildlife.LivesOn(GroundUnder(spot), zone);

    /// <summary>Der Boden, auf dem ein Tier an dieser Stelle steht oder gleich landet; Luft, wenn er tiefer als <see cref="HerdDrop"/> liegt.</summary>
    private ushort GroundUnder(Vec3d spot)
    {
        var feet = spot.ToBlockPos();
        for (int dy = 0; dy >= -1 - HerdDrop; dy--)
            if (_world.GetBlock(feet.Offset(0, dy, 0)) is var id && !SeesThrough(id)) return id;
        return BlockIds.Air;
    }

    /// <summary>Luft, Schneeschicht und niedrige Pflanzen: darunter kommt erst der Boden.</summary>
    private static bool SeesThrough(ushort id) =>
        BlockRegistry.IsFreeOnLand(id);

    /// <summary>
    /// Für Tests: so viele Sekunden Erscheinen und Verschwinden auf einmal, ohne dass die Tiere dazwischen laufen. Gibt alle Tiere (keine
    /// Monster) mit Art, Ort und dem Boden unter ihnen zurück.
    /// </summary>
    public (EntityKind Kind, Vec3d At, ushort Ground)[] SpawnAnimalsForTest(int seconds)
    {
        (EntityKind, Vec3d, ushort)[] found = [];
        RunOnTick(() =>
        {
            for (int i = 0; i < seconds; i++) SpawnAndDespawn();
            found = [.. _entities.All.Where(e => !e.Removed && e.Def is { Category: not CreatureCategory.Monster })
                .Select(e => (e.Kind, e.Body.Position, GroundUnder(e.Body.Position)))];
        });
        return found;
    }

    /// <summary>
    /// Ernährungszustand wilder Tiere nach der Jahreszeit: im Winter eher abgemagert, im Herbst angefressen und fett.
    /// </summary>
    private float WildNutrition()
    {
        // Vintage Story: neue Tiere wiegen 0,66 bis 0,86 (Gewicht = 0,5 + 0,5 × Ernährungszustand)
        return (float)Remains.NutritionForWeight(Remains.SpawnWeightMin + _rng.NextDouble() * (Remains.SpawnWeightMax - Remains.SpawnWeightMin));
    }

    private void TrySpawnMonster(PlayerSession s, double daylight)
    {
        double angle = _rng.NextDouble() * System.Math.Tau;
        double dist = 20 + _rng.NextDouble() * 28;
        int x = (int)System.Math.Floor(s.Position.X + System.Math.Cos(angle) * dist);
        int z = (int)System.Math.Floor(s.Position.Z + System.Math.Sin(angle) * dist);
        int py = (int)System.Math.Floor(s.Position.Y);

        // Halb an der Oberfläche, halb in Höhlen in der Nähe der Spielerhöhe.
        int y;
        bool cave = _rng.NextDouble() < 0.5;
        if (!cave)
        {
            if (Surface(x, z, py) is not { } sy) return;
            y = sy;
        }
        else
        {
            y = py - 24 + _rng.Next(32);
            if (!_world.IsLoaded(x, y, z) || !_world.IsLoaded(x, y + 2, z)) return;
            // Nach unten bis zum Boden
            int floor = y;
            while (floor > y - 12 && !BlockRegistry.IsSolid(_world.GetBlock(x, floor - 1, z))) floor--;
            if (!BlockRegistry.IsSolid(_world.GetBlock(x, floor - 1, z))) return;
            y = floor;
        }
        if (BlockRegistry.IsSolid(_world.GetBlock(x, y, z)) || BlockRegistry.IsSolid(_world.GetBlock(x, y + 1, z))) return;
        if (BlockRegistry.IsLiquid(_world.GetBlock(x, y, z))) return;
        if (_players.Values.Any(p => (p.Position - new Vec3d(x, y, z)).Length < 16)) return;

        if (!DarkEnoughToAppear(x, y, z, daylight, out int sky)) return;

        // Wer hier erscheint, steht in MonsterNights: unter der Erde eher Klüftlinge, in der Tiefe der Erzrücken, draußen nachts die anderen
        var at = new Vec3d(x + 0.5, y + 0.05, z + 0.5);
        double days = _calendar.TotalDays - _calendar.StartTime - _info.Settings.GraceDays;
        if (MonsterNights.Pick(sky, daylight > 0.5, y, days, HulkNear(at), _rng.NextDouble()) is { } kind) SpawnMonster(kind, at);
    }

    /// <summary>Höhe des ersten freien Blocks über dem Boden an dieser Säule (nahe der Spielerhöhe), oder null.</summary>
    private int? Surface(int x, int z, int nearY)
    {
        int top = System.Math.Min(nearY + 40, WorldConstants.WorldHeight - 3);
        int bottom = System.Math.Max(nearY - 40, 1);
        if (!_world.IsLoaded(x, top, z) || !_world.IsLoaded(x, bottom, z)) return null;
        for (int y = top; y >= bottom; y--)
        {
            ushort id = _world.GetBlock(x, y, z);
            if (SeesThrough(id)) continue;
            if (!BlockRegistry.IsSolid(id)) return null; // Wasser oder Ähnliches
            return BlockRegistry.IsSolid(_world.GetBlock(x, y + 1, z)) || BlockRegistry.IsSolid(_world.GetBlock(x, y + 2, z)) ? null : y + 1;
        }
        return null;
    }
}
