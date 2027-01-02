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
/// Wilde Tiere werden nicht gespeichert, sondern erscheinen immer neu; zahme und eingesperrte bleiben (animals.json, GameServer.Pens.cs).
/// </summary>
public sealed partial class GameServer
{
    public const int AnimalsPerPlayer = 14; // Vintage-Treue 7, Teil 3: Tiere kommen in Herden (vorher 10)
    public const int MonstersPerPlayer = 8;
    private const double DespawnDistance = 128;

    /// <summary>
    /// So weit um einen Spieler zählen Tiere und Monster zu seinen Plätzen. Wilde Landtiere gibt es auch nur so weit: Lebten sie außerhalb weiter, kämen
    /// drinnen immer neue nach (<see cref="IsForgotten"/>).
    /// </summary>
    private const double CountDistance = 96;
    private static bool IsLandAnimal(CreatureDef def) => def.Category != CreatureCategory.Monster && !WaterCreatures.Is(def.Kind) && def.Kind != EntityKind.Mouse;
    private const double PlayerAttackReach = 4.0;

    /// <summary>Um so viel (Sekunden) darf ein Schlag früher ankommen, als der Schwung dauert: Die Meldungen sind verschieden lange unterwegs.</summary>
    private const double AttackSlack = 0.1;

    /// <summary>Serverzeit in Sekunden für die kurze Unverwundbarkeit nach einem Treffer.</summary>
    private double HurtClock => _tickCount * Dt;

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

        long began = System.Diagnostics.Stopwatch.GetTimestamp(), inWater = _waterTime;
        if (_options.SpawnCreatures) LookIntoAPen(); // GameServer.Pens.cs
        NoteHunters(); // GameServer.Beasts.cs
        foreach (var e in _entities.All.ToList())
        {
            if (e.Def is null || e.Brain is null || e.Removed) continue;
            var p = e.Body.Position.ToBlockPos();
            if (!_world.IsLoaded(p.X, p.Y, p.Z)) continue;
            Think(e, e.Def, e.Brain);
            if (!e.Removed) TickFall(e, e.Def, e.Brain); // GameServer.Falls.cs
            if (e.Body.Position.Y < -10) _entities.Remove(e);
        }
        LandAnimalMsForTest = System.Diagnostics.Stopwatch.GetElapsedTime(began + _waterTime - inWater).TotalMilliseconds;
    }

    // ---------------- Verhalten ----------------

    private void Think(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        b.Timer -= Dt;
        b.AttackCooldown -= Dt;
        b.SinceStrike += Dt;
        StrikeNoise(e, def, b);
        b.NoiseWait -= Dt;
        b.FleeTime -= Dt;
        b.Stun -= Dt;
        b.FightTime -= Dt;
        if (b.Fleeing && b.FleeTime <= 0) { b.Fleeing = false; b.Provoked = false; }
        var hostility = _info.Settings.CreatureHostility;
        var pos = e.Body.Position;
        var lure = TickHusbandry(e, def, b);
        if (e.Removed) return; // seinen Wunden erlegen (Content/Animals)
        if (KeepsStill(e, b)) { b.Swing = 0; return; } // liegt verletzt oder wird gestreichelt
        if (Helpless(e, def, b)) { b.Swing = 0; return; } // schläft oder hängt an der Leine (GameServer.Outfit.Hunt.cs)
        if (e.Body.OnGround || e.Body.InWater) b.Beast.StoodAt = pos.Y;
        if (b.Swing > 0) SwingOn(e, def, b);
        if (StandsAboard(e)) { b.Swing = 0; return; } // angebunden auf einem Boot (Content/Animals)
        if (RidingThink(e, def, b)) return; // auf dem Weg zum Köder in einer Falle (Content/Riding)
        if (PetThink(e, def, b)) return; // Hund, Katze, Maus, und Vieh, das ein Hund treibt (Content/Animals/Pets)
        if (WaterCreatures.Is(def.Kind)) // Krebs, Frosch, Ente, Qualle … (GameServer.WaterCreatures.cs)
        {
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            ThinkWaterCreature(e, def, b);
            _waterTime += System.Diagnostics.Stopwatch.GetTimestamp() - from;
            return;
        }
        if (e.Harnessed && TickDraft(e, def, b)) return; // am Seil, am Göpel oder vor dem Pflug (GameServer.Draft.cs)
        if (def.Category == CreatureCategory.Monster) { ThinkMonster(e, def, b, hostility); return; } // sie meiden Licht (GameServer.Darkness.cs)
        lure ??= NibbleCrop(e, b); // junge Feldfrüchte (GameServer.Nibbling.cs)
        if (ThinkBeast(e, def, b, lure)) return; // Bären nach ihrem Wesen, Junge bei der Mutter (GameServer.Temper.cs, GameServer.Beasts.cs)
        // Vintage-Treue 8, Teil 2: Welpen jagen nicht, sie fliehen wie scheue Tiere
        bool passive = def.Category == CreatureCategory.Passive || Livestock.IsYoungOf(def.Kind, b.Variant);

        // Ziel suchen oder verlieren
        PlayerSession? target = b.TargetPlayer is { } tid && _players.TryGetValue(tid, out var tp) && !Unseen(tp) ? tp : null;
        if (!passive) target = SeekPerson(e, def, b, target, hostility == CreatureHostility.Aggressive); // der Wolf (GameServer.Pursuit.cs)
        else if (target is not null && HorizontalDistance(target.Position, pos) > 24) target = null;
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

        // Scheue Tiere fliehen vor Spielern, die heranrennen; nur hingelegtem Futter trauen sie, einem Beerenstrauch oder Beet nicht.
        if (passive && b.FleeTime <= 0 && b.Generation < Chickens.TameGeneration && b.HerdId >= 0 && !Trusted(lure, b)) // Reittiere (negative Herde) kennen ihre Leute
        {
            var near = NearestPlayer(pos, 4);
            if (near is not null && near.Speed > 3) { b.FleeTime = 3; b.FleeFrom = near.Position; }
        }

        double wishX = 0, wishZ = 0, speed = 0;
        if (b.Stun > 0)
        {
            // Nach einem Treffer kurz benommen.
        }
        else if (target is not null) speed = passive ? Chase(e, def, b, target, ref wishX, ref wishZ) : Hound(e, def, b, target, ref wishX, ref wishZ);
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
        else speed = InstinctsForTest && Hunger.Hunts(def.Kind, b.Variant, e.Breed) ? Forage(e, def, b, ref wishX, ref wishZ) : Wander(e, def, b, ref wishX, ref wishZ);
        MindEdges(e, b, b.FleeTime > 0 || target is not null || b.Beast.RushSince > 0, ref wishX, ref wishZ, ref speed);
        Move(e, b, wishX, wishZ, speed);
    }

    /// <summary>
    /// Verfolgt das Ziel und holt aus, sobald es nah genug ist. Ob der Schlag trifft, entscheidet sich erst danach (<see cref="SwingOn"/>). Gibt das
    /// Tempo zurück.
    /// </summary>
    private double Chase(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession target, ref double wishX, ref double wishZ)
    {
        if (b.Swing > 0 && !def.StrikesRunning) return 0; // holt aus: steht und dreht sich nicht mehr
        var pos = e.Body.Position;
        double dx = target.Position.X - pos.X, dz = target.Position.Z - pos.Z;
        double dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist > 0.01) { wishX = dx / dist; wishZ = dz / dist; }
        e.Yaw = (float)System.Math.Atan2(-dx, -dz);
        double reach = StrikeReach(def);
        // Am äußersten Rand träfe es nur jemanden, der stehen bleibt: Es holt erst aus, wenn es näher ist oder nicht näher herankommt
        bool near = dist <= reach * 0.85 || dist <= reach && b.TargetDistance - dist < 0.01;
        b.TargetDistance = dist;
        if (near && b.Swing <= 0 && b.AttackCooldown <= 0 && InBiteReach(e, def, target))
        {
            (b.Swing, b.SwingAt, b.AttackCooldown) = (def.StrikeLead, target.Id, def.StrikePause);
            ShowStrike(e, b);
            if (!def.StrikesRunning) return 0;
        }
        return dist < reach * 0.8 ? 0 : def.RunSpeed; // nicht in den Spieler hineinlaufen
    }

    /// <summary>Cosinus von 20 Grad: So weit neben der Richtung, in die es ausgeholt hat, trifft ein Schlag noch.</summary>
    private const double StrikeCone = 0.94;

    private static double StrikeReach(CreatureDef def) => def.AttackRange + PlayerBody.HalfWidth;

    /// <summary>Ist der Spieler in Reichweite, und steht nichts dazwischen, was einen Hieb aufhält (<see cref="Melee.Sees"/>)?</summary>
    private bool InBiteReach(ServerEntity e, CreatureDef def, PlayerSession s)
    {
        var pos = e.Body.Position;
        double stands = def.Category != CreatureCategory.Monster && !e.Body.OnGround ? System.Math.Min(pos.Y, e.Brain!.Beast.StoodAt) : pos.Y; // im Sprung reicht ein Tier nicht höher
        if (HorizontalDistance(s.Position, pos) > StrikeReach(def) || System.Math.Abs(s.Position.Y - stands) > 1.9) return false; // zwei Blöcke höher ist man sicher
        var mouth = pos + new Vec3d(0, def.Height * 0.75, 0);
        var way = s.Position + new Vec3d(0, PlayerBody.Height / 2, 0) - mouth;
        return way.Length < 0.1 || Melee.Sees(_world, mouth, way * (1 / way.Length), s.Position, PlayerBody.HalfWidth, PlayerBody.Height);
    }

    /// <summary>
    /// Der begonnene Schlag läuft weiter, auch wenn das Tier dabei getroffen wird. Am Ende trifft er, wer dann noch in Reichweite, in Sicht und vor ihm
    /// steht; sonst geht er ins Leere, und die Pause läuft trotzdem. Wer schon in ihm steht, den trifft er immer: So nah springt die Richtung hin und her.
    /// </summary>
    private void SwingOn(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (b.TargetPlayer != b.SwingAt) { b.Swing = 0; return; } // es hat abgelassen
        b.Swing -= Dt;
        if (b.Swing > 1e-6) return;
        b.Swing = 0;
        if (e.Kind == EntityKind.Scurrier) LeapBack(b); // GameServer.Monsters.cs
        if (!_players.TryGetValue(b.SwingAt, out var s) || s.Dead || !InBiteReach(e, def, s)) return;
        double dx = s.Position.X - e.Body.Position.X, dz = s.Position.Z - e.Body.Position.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist > def.HalfWidth && -System.Math.Sin(e.Yaw) * dx - System.Math.Cos(e.Yaw) * dz < dist * StrikeCone) return;
        float damage = def.Damage * (b.Variant == Livestock.Female ? def.FemaleDamage : 1) * StrengthOf(def);
        if (!HurtPlayer(s, damage, DamageCause.Creature, e.Body.Position, def.Attack, def.Level, who: def.Name)) return;
        NoteBite(b, s); // GameServer.Pursuit.cs
        double push = Combat.Shove(damage);
        s.Conn.Send(new KnockbackMsg(dist > 0.01 ? new Vec3d(dx / dist * push, 4.5, dz / dist * push) : new Vec3d(0, 4.5, 0)));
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
            b.WanderTarget = NextGoal(e, b); // GameServer.Straying.cs
        }
        b.Beast.HauntFor += Dt;
        if (b.WanderTarget is not { } w) return 0;
        double dx = w.X - pos.X, dz = w.Z - pos.Z;
        double dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist < 0.6)
        {
            b.WanderTarget = null;
            return 0;
        }
        wishX = dx / dist; wishZ = dz / dist;
        if (!e.Body.AtWater && !OverTheStep(e, b, wishX, wishZ)) { Balk(b); return 0; } // am Ufer zieht es sich gleich hinauf
        e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
        return def.WalkSpeed;
    }

    /// <summary>Ein Schritt in die gewünschte Richtung, über eine Stufe mit einem Sprung.</summary>
    private void Move(ServerEntity e, CreatureBrain b, double wishX, double wishZ, double speed)
    {
        if (b.Swing > 0 && !Creatures.Get(e.Kind).StrikesRunning) speed = 0; // holt gerade aus
        ShyFromStrand(e, b, ref wishX, ref wishZ); // Weidezaun (Content/Animals/Pasture)
        bool jump = e.Body.Blocked && speed > 0 && (e.Body.InWater || e.Body.AtWater || e.Body.OnGround);
        if (jump && !e.Body.InWater && LeapsOnto(e, wishX, wishZ) is > 1 and var high) (jump, e.Body.Velocity) = (false, e.Body.Velocity with { Y = LeapSpeed(high) }); // GameServer.Grazers.cs
        e.Body.Step(_world, wishX, wishZ, speed * Footing.Pace(_world, e.Body.Position) * CaltropPace(e), jump, Dt, b.Stun > 0 ? 2 : 10);
        FeelWire(e, b, wishX, wishZ);
    }

    /// <summary>
    /// Für alle, die aus dem Lauf zubeißen (auf der Jagd, im Wasser): Holt das Tier jetzt aus? Wenn es in <see cref="CreatureDef.StrikeLead"/>
    /// Sekunden zuschlagen kann: Die Pause seit dem letzten Schlag ist dann um, und so schnell, wie der Abstand gerade schrumpft, ist das Ziel dann in
    /// Reichweite.
    /// </summary>
    private static bool WillStrike(CreatureDef def, CreatureBrain b, double dist, double reach)
    {
        double lead = def.StrikeLead, closing = double.IsFinite(b.TargetDistance) ? System.Math.Clamp((b.TargetDistance - dist) / Dt, 0, 10) : 0;
        return b.AttackCooldown <= lead + Dt / 2 && b.SinceStrike > lead + Figures.AnimalMotion.StrikeSeconds && dist - closing * lead <= reach;
    }

    private void ShowStrike(ServerEntity e, CreatureBrain b)
    {
        b.SinceStrike = 0;
        SendToKnowing(e.Id, new EntityStrikeMsg(e.Id));
    }

    /// <summary>Der Klang eines Schlags beginnt so spät, dass sein Schlag mit dem Treffer kommt (<see cref="Audio.CreatureNoise.Strike"/>).</summary>
    private void StrikeNoise(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        double at = System.Math.Max(Dt / 2, def.StrikeLead - Figures.AnimalMotion.StrikeLead);
        if (b.SinceStrike >= at && b.SinceStrike - Dt < at) EmitStrike(e); // GameServer.CreatureNoise.cs
    }

    private PlayerSession? NearestPlayer(Vec3d pos, double within)
    {
        PlayerSession? best = null;
        double bestD = within;
        foreach (var s in _players.Values)
        {
            if (Unseen(s)) continue;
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

    /// <summary>Schwimmt der Spieler? Dann steht ihm das Wasser bis zur Brust; <paramref name="grounded"/>: Er hat noch Grund unter den Füßen.</summary>
    private bool Afloat(PlayerSession s, out bool grounded)
    {
        grounded = !Airborne(s); // GameServer.Monsters.cs
        return s.Boat is null && Waters.Contains(_world, s.Position + new Vec3d(0, 1.1, 0));
    }

    private void HandleAttack(PlayerSession s, int entityId)
    {
        if (s.Dead || s.AttackCooldown > 0) return;
        if (entityId < 0) { StrikePlayer(s, -entityId); return; } // ein Mitspieler (Content/Protection)
        var e = _entities.Get(entityId);
        if (e is { Removed: false } and ({ Kind: EntityKind.Cart } or { Boat: not null } or { Wagon: not null })
            && !MayHandle(s, e.Body.Position, Content.ClaimRight.All)) return; // fremdes Land: nicht aufheben (Content/Protection)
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
        if (e is { Kind: EntityKind.Butterfly, Removed: false })
        {
            CatchButterfly(s, e); // Content/Wildlife
            return;
        }
        if (e is not null && CatchSmall(s, e)) return; // Kescher: Frosch, Krebs, Krabbe (Content/Leisure)
        if (e is { Removed: false } other && Content.Thrown.ThrownKinds.Is(other.Kind))
        {
            StrikeThrown(s, other); // Strohpuppe, Bienenvolk (Content/Thrown)
            return;
        }
        if (e?.Def is not { } def || e.Brain is not { } b || e.Removed || IsSpared(e)) return; // das eigene Haustier trifft niemand aus Versehen
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        var center = e.Body.Position + new Vec3d(0, def.Height / 2, 0);
        var weapon = Items.ItemRegistry.Tool(s.Inventory.SelectedStack);
        var gun = Items.GunStats.Of(s.Inventory.SelectedStack, _guns); // mit dem Bajonett sticht man zu, ohne schlägt man nur
        var strike = Combat.StrikeOf(s.Inventory.SelectedStack, gun);
        // Das Spiel meldet den Angriff im Moment des Treffers (Physics/Swing.cs); hier zählt, ob er bis dorthin reicht und nichts Festes davor steht
        if (Melee.Gap(s.Position, eye.Y, e.Body.Position, def.HalfWidth, def.Height) > strike.Blow.Reach + Melee.Slack) return;
        if (!Melee.Sees(_world, eye, Items.Hunting.Direction(s.Yaw, s.Pitch), e.Body.Position, def.HalfWidth, def.Height)) return;

        s.AttackCooldown = strike.Blow.Seconds - AttackSlack;
        bool charged = weapon?.Form == Items.ToolForm.StunBaton && !Items.ElectricItems.IsEmpty(s.Inventory.SelectedStack); // Content/Late
        if (weapon is not null) WearSelected(s);
        // Die Schadensart richtet sich nach der Waffe in der Hand (Schwert und Axt hauen, Speer und Spitzhacke stechen, Hammer, Keule und Faust schlagen)
        EmitSound(Sounds.Struck(weapon, gun is { Stab: > 0 }), center);
        if (Slaughters(weapon, e, b)) // Hackmesser (Content/Animals)
        {
            Slaughter(e, def);
            s.Vitals.Exert(Vitals.AttackSatiety);
            return;
        }
        double damage = strike.Damage;
        if (Afloat(s, out bool grounded)) damage *= Combat.Afloat(strike.Type, grounded);
        damage *= StrikeQuirk(e, def, b, weapon, strike.Type); // GameServer.NewMonsters.cs
        HurtCreature(e, def, b, s, Combat.Through(damage, strike.Blow.Level, GuardNow(e, def), strike.Type), e.Body.Position - s.Position);
        if (charged) Shock(e, def, b);
        s.Vitals.Exert(Vitals.AttackSatiety * (weapon?.Form == Items.ToolForm.TitanAxe ? (float)Content.LateWeapons.TitanEffort : 1));
    }

    /// <summary>
    /// Ein Treffer (Faust, Waffe, Pfeil oder Speer) von <paramref name="s"/>, der <paramref name="through"/> Leben kostet, die Rüstung ist schon
    /// abgezogen (<see cref="Combat.Through(double, int, CreatureDef, Items.DamageType)"/>): Rückstoß in Richtung <paramref name="push"/>, Fliehen oder
    /// Wehren, Alarm in der Herde und gegebenenfalls Tod. Kurz nach einem Treffer prallt der nächste ab, außer es ist eine Kugel
    /// (<paramref name="bullet"/>).
    /// </summary>
    private void HurtCreature(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession s, float through, Vec3d push, bool bullet = false)
    {
        if (IsSpared(e)) return; // Haustiere (Content/Animals/Pets)
        // Der schnellste Schwung dauert genauso lange: Kommt er wegen der Laufzeit etwas früher an, zählt er trotzdem
        if (!bullet && HurtClock - e.HurtAt < Combat.GraceSeconds - AttackSlack) return;
        if (through > Combat.GraceFrom) e.HurtAt = HurtClock;
        through *= WeakNow(def, b);
        DisturbQuirk(e, def, b, s); // GameServer.NewMonsters.cs
        if (b.Sleep > 0 || b.Doze > 0) WakeCreature(e, b);
        b.Beast.HitAt = Clock;
        var center = e.Body.Position + new Vec3d(0, def.Height / 2, 0);
        LogStruck(s, def.Name, through, e.Health); // Content/Modes
        e.Health -= through;
        TellHurt(e);

        double dx = push.X, dz = push.Z;
        double dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        if (b.Quirk is not { Stuck: > 0 }) // ein festgefahrenes Bein hält stand
            e.Body.Velocity += new Vec3d(dx / dist * def.Knock, def.Knock < 1 ? 0 : 4, dz / dist * def.Knock);
        b.Stun = def.Stagger;
        b.Provoked = true;
        // Vintage-Treue 7, Teil 3: Schweine und Schafe wehren sich; angeschlagen (unter 40 % Leben) fliehen sie meist.
        // Vintage-Treue 8, Teil 2: mit der Wahrscheinlichkeit aus Vintage Story (Bock 50 %, Ziege nie); Welpen fliehen
        bool pup = Livestock.IsYoungOf(def.Kind, b.Variant);
        bool fighter = def.Category != CreatureCategory.Passive && !pup || b.FightTime > 0
                       || _rng.NextDouble() < Livestock.FightChance(def.Kind, b.Variant);
        if (TemperOf(e) is { } temper) fighter = Stands(e, temper, s, forYoung: false); // alle mit eigenem Wesen (GameServer.Temper.cs)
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
            StartChase(b.Beast);
            if (b.Beast.Left == s.Id) b.Beast.LeaveUntil = 0;
            b.FightTime = WaterCreatures.FightSeconds(def.Kind) is > 0 and var angry ? angry : Livestock.Of(def.Kind)?.FightSeconds ?? 30;
            b.FleeTime = 0;
        }
        AlarmHerd(e, s);

        if (e.Health > 0) { NoteQuarry(e, s); return; } // seine Hunde setzen nach
        s.Record.Killed(e.Kind);
        CreatureDies(e, def);
        if (e.Kind == EntityKind.Scurrier) FrightenPack(e, s); // GameServer.Monsters.cs
    }

    /// <summary>
    /// Das Tier oder Monster ist tot: Ausrüstung, Kadaver oder Beute bleiben liegen. <paramref name="torn"/>: Ein Raubtier hat es gerissen, dann
    /// liegt auch ein Jungtier als Kadaver da, an dem es fressen kann. Ohne <paramref name="drops"/> bleibt nichts.
    /// </summary>
    private void CreatureDies(ServerEntity e, CreatureDef def, bool torn = false, bool drops = true)
    {
        if (Collapses(e, def)) return; // ein Reittier bricht erst zusammen (Content/Animals)
        var center = e.Body.Position + new Vec3d(0, def.Height / 2, 0);
        EmitDying(e, def);
        DropGear(e); // Pflug oder Karren hinter dem Zugtier (GameServer.Draft.Plow.cs)
        RidingDies(e); // Sattelzeug eines Reittiers (Content/Riding)
        PetDies(e); // Halsband (Content/Animals/Pets)
        _entities.Remove(e);
        if (e.Harnessed) SpawnDroppedItem(center, new Items.ItemStack(Items.ItemIds.Halter, 1), RandomToss(2), 0.3); // das Halfter überlebt sein Tier
        // Tiere bleiben als Kadaver liegen (ausnehmen mit dem Messer), Monster zerfallen und lassen ihre Beute fallen: nur hier, wo ein
        // Spieler sie getötet hat, nicht im Tageslicht und nicht beim Verschwinden. Küken geben nichts (Vintage Story).
        if (!drops || Pets.IsOurs(def.Kind) || def.Kind == EntityKind.Chicken && e.Brain?.Variant == Chickens.Chick) { }
        else if (!torn && Livestock.Of(def.Kind) is { } young && Livestock.IsYoung(e.Brain?.Variant ?? 0))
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
            var carcass = _entities.SpawnRemains(EntityKind.Carcass, def.Kind, e.Body.Position, e.Yaw, e.Nutrition, e.Brain?.Variant ?? 0, e.Breed);
            carcass.Care.Antlers = e.Brain is { } was && Content.Wool.Fleece.Grows(e.Kind, was.Variant) ? FleeceLook(e, was) : e.Care.Antlers;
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
            if (IsForgotten(e))
            {
                if (!StaysBehind(e)) _entities.Remove(e); // GameServer.Pens.cs
                continue;
            }
            if (e.Brain is { } near) near.Beast.Leaving = false;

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
            int animals = 0, wild = 0, monsters = 0, hunters = 0;
            foreach (var e in _entities.All)
            {
                if (e.Def is null || WaterCreatures.Is(e.Kind) || Pets.IsOurs(e.Kind) || HorizontalDistance(s.Position, e.Body.Position) > CountDistance) continue;
                if (e.Def.Category == CreatureCategory.Monster) monsters++;
                else if (e.Brain is { Tame: false, Beast.Penned: true }) continue; // hinter seinem Zaun nimmt es keinem auf der Weide den Platz
                else if (InstinctsForTest && IsWildHunter(e)) hunters++;
                else
                {
                    animals++;
                    if (e.Brain?.Tame != true) wild++;
                }
            }
            if (InstinctsForTest && !KeepPredatorsAwayForTest && PackComes(s, hunters)) TrySpawnAnimals(s, wild, hunters, onlyHunters: true); // GameServer.Packs.cs
            int places = Content.Animals.WildWinter.Places(AnimalsPerPlayer, WildShare(s.Position.X, s.Position.Z));
            if (animals < places + Hunger.MorePrey(hunters, places)) TrySpawnAnimals(s, wild, hunters);
            if (monstersAllowed && monsters < MonsterCap)
            {
                for (int i = 0; i < 3; i++) TrySpawnMonster(s, daylight);
            }
        }
    }

    /// <summary>
    /// Ein Versuch, eine Herde um den Spieler erscheinen zu lassen. Boden, Arten und Dichte richten sich nach der Klimazone der Stelle
    /// (<see cref="Wildlife"/>); <paramref name="wild"/> ist die Zahl der wilden Tiere, die schon um ihn stehen (die eigene Herde im Pferch soll
    /// die karge Tundra nicht leeren), <paramref name="hunters"/> die der wilden Raubtiere, die eigene Plätze haben (<see cref="Hunger.MostHunters"/>).
    /// <paramref name="onlyHunters"/>: Es kommen Raubtiere, und die Zahl der übrigen Tiere spielt keine Rolle.
    /// </summary>
    private void TrySpawnAnimals(PlayerSession s, int wild, int hunters, bool onlyHunters = false)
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
        int cap = Content.Animals.WildWinter.Places(fauna.Cap, WildShare(x, z)); // im harten Winter weniger Wild (Content/Animals)
        if (!onlyHunters && wild >= cap + Hunger.MorePrey(hunters, cap) || fauna.Chance < 1 && _rng.NextDouble() >= fauna.Chance) return;
        var weights = Wildlife.Weights(fauna, _climate.MeanTemperature(x, z), _world.Generator.Rain(x, z, y - 1) / 255.0, y);
        if (onlyHunters) weights.RemoveAll(w => !BigHunter(w.Kind));
        else if (!HuntersFill(s)) weights.RemoveAll(w => BigHunter(w.Kind));
        bool onlyPrey = !onlyHunters && Hunger.OnlyPrey(hunters, DefiantNear(s.Position), cap) && weights.Exists(w => Hunger.IsPrey(w.Kind, Livestock.Female));
        if (onlyPrey) weights.RemoveAll(w => !Hunger.IsPrey(w.Kind, Livestock.Female));
        if (PickBreed(weights, zone, x, y, z) is not var (kind, breed)) return;
        if (onlyPrey && !Hunger.IsPrey(kind, Livestock.Female, breed)) return; // ein Elch
        var members = Wildlife.HerdOf(kind, zone, _rng, breed);
        bool hunts = InstinctsForTest && BigHunter(kind);
        if (!GetsAway(x, y, z)) return; // GameServer.Straying.cs
        if (hunts)
        {
            if (!HunterMayAppear(kind, breed, new Vec3d(x + 0.5, y, z + 0.5))) return;
            int room = HunterRoom(new Vec3d(x, y, z));
            if (members.Count > room)
            {
                if (room < Hunger.MostHunters) return; // hier lebt schon eine Gruppe
                members.RemoveRange(room, members.Count - room); // ein großes Rudel kommt ohne die letzten Welpen
            }
        }
        else if (cap < fauna.Cap && cap + Hunger.MorePrey(hunters, cap) - wild is var left && members.Count > left) members.RemoveRange(left, members.Count - left); // auch die Herden sind kleiner
        else if (wild >= fauna.Cap && fauna.Cap + Hunger.MorePrey(hunters, fauna.Cap) - wild is var few && members.Count > few) members.RemoveRange(few, members.Count - few);
        // Vintage-Treue 7, Teil 3: als Herde mit gemeinsamer Kennung
        var at = new Vec3d(x + 0.5, y + 0.05, z + 0.5);
        if (hunts) _toll.Packs++;
        foreach (var e in SpawnHerd(kind, at, spot => StandsOnLand(spot, zone) && spot.ToBlockPos() is var feet && GetsAway(feet.X, feet.Y, feet.Z) && (!hunts || HunterMayAppear(kind, breed, spot)), members, breed))
            e.Brain!.Beast.Fed = Hunger.Gathers(kind, breed) ? 1 : WildHunger();
    }

    /// <summary>Wilde Weidetiere um diese Stelle, die keine Beute sind (<see cref="Hunger.IsPrey"/>): Keiler, Bache, Auerochse, Elch, Waschbär.</summary>
    private int DefiantNear(Vec3d at) => _entities.CountWhere(e => !e.Removed && e.Def is { Category: CreatureCategory.Passive } && e.Brain is { Tame: false } b && !WaterCreatures.Is(e.Kind)
        && b.Beast.Penned != true && !Livestock.IsYoung(b.Variant) && !Hunger.IsPrey(e.Kind, b.Variant, e.Breed) && HorizontalDistance(at, e.Body.Position) <= CountDistance);

    /// <summary>Raubtier mit eigenen Plätzen (<see cref="Hunger.MostHunters"/>). Der kleine Fuchs jagt Hühner, zählt aber wie ein gewöhnliches Tier.</summary>
    private static bool BigHunter(EntityKind kind) => Hunger.Hunts(kind, Livestock.Male) && Creatures.Get(kind).Category == CreatureCategory.Predator;

    private static bool IsWildHunter(ServerEntity e) => e.Def is { Category: CreatureCategory.Predator } && e.Brain is not ({ Tame: true } or { Beast.Penned: true });

    /// <summary>
    /// So viele Raubtiere dürfen an dieser Stelle noch dazukommen, damit um keinen Spieler mehr als <see cref="Hunger.MostHunters"/> leben. Wer beieinander
    /// steht, teilt sich also ein Rudel.
    /// </summary>
    private int HunterRoom(Vec3d spot)
    {
        int room = Hunger.MostHunters;
        foreach (var p in _players.Values)
            if (HorizontalDistance(p.Position, spot) <= CountDistance)
                room = System.Math.Min(room, Hunger.MostHunters - _entities.CountWhere(e => !e.Removed && IsWildHunter(e) && HorizontalDistance(p.Position, e.Body.Position) <= CountDistance));
        return room;
    }

    private double WildHunger() => Hunger.AtStart(Hunger.IsLean(_calendar.ShownMonth), _rng.NextDouble());

    /// <summary>
    /// Art und Rasse für diese Stelle. Lebt von der gezogenen Art hier keine Rasse (oder hält sie Winterruhe), kommt eine andere Art: So bleibt die Zahl
    /// der Tiere, wie sie ist.
    /// </summary>
    private (EntityKind Kind, byte Breed)? PickBreed(List<(EntityKind Kind, double Weight)> weights, ClimateZone zone, int x, int y, int z)
    {
        var place = new Place(_climate.MeanTemperature(x, z), _world.Generator.Rain(x, z, y - 1) / 255.0, y, zone, zone == ClimateZone.Tundra && NearSea(x, z), _world.Generator.Forest01(x, z));
        bool deepWinter = _calendar.Seasons && Breeds.DeepWinter(_calendar.YearFraction);
        while (Wildlife.Pick(weights, _rng.NextDouble()) is { } kind)
        {
            if (Breeds.PickAt(kind, place, deepWinter, _rng.NextDouble()) is { } breed) return (kind, breed);
            weights.RemoveAll(w => w.Kind == kind);
        }
        return null;
    }

    /// <summary>Liegt in acht Richtungen binnen hundert Blöcken Meer?</summary>
    private bool NearSea(int x, int z)
    {
        for (int k = 0; k < 16; k++)
        {
            double a = k * System.Math.PI / 4, far = k < 8 ? 50 : 100;
            if (_world.Generator.IsSeaCountry(x + (int)(System.Math.Cos(a) * far), z + (int)(System.Math.Sin(a) * far))) return true;
        }
        return false;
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
    public (EntityKind Kind, Vec3d At, ushort Ground, byte Breed)[] SpawnAnimalsForTest(int seconds)
    {
        (EntityKind, Vec3d, ushort, byte)[] found = [];
        RunOnTick(() =>
        {
            for (int i = 0; i < seconds; i++)
            {
                SpawnAndDespawn();
                for (int t = 0; t < TicksPerSecond; t++) LookIntoAPen();
            }
            found = [.. _entities.All.Where(e => !e.Removed && e.Def is { Category: not CreatureCategory.Monster })
                .Select(e => (e.Kind, e.Body.Position, GroundUnder(e.Body.Position), e.Breed))];
        });
        return found;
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
        if (MonsterNights.Pick(sky, daylight > 0.5, y, days, HulkNear(at), _rng.NextDouble()) is { } kind) SpawnMonster(OfTheLand(kind, x, y, z, sky, days, at), at); // GameServer.NewMonsters.cs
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
