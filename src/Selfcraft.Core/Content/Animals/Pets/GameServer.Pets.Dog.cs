using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Der Hund (Content/Animals/Pets): folgt, bleibt und bewacht, treibt Vieh zusammen und heim, meldet Monster und Räuber, steht vor, stellt Wild und bringt Pfeile und
// kleine Beute. Was er davon gut kann, hängt an seiner Rasse und daran, wie oft er gleich nach der Tat belohnt wurde.
public sealed partial class GameServer
{
    /// <summary>Tiere, die ein Hund gerade treibt: wohin und bis wann.</summary>
    private readonly Dictionary<int, (Vec3d To, double Until)> _driven = new();

    private void ThinkDog(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p)
    {
        if (Clock < p.Posed) { Move(e, b, 0, 0, 0); return; }
        Survey(e, p);
        if (!p.Owned) { ThinkStray(e, def, b, p); return; }
        bool pup = Livestock.IsYoung(b.Variant);
        var master = MasterOf(p);
        if (!pup) LookOut(e, b, p, master);
        if (p.Foe != 0 && Fight(e, def, b, p)) return;
        if (Clock < p.CallUntil && master is not null)
        {
            if (PetGo(e, b, p, master.Position, 1.8, Pets.ChaseUp(e.Breed))) (p.CallUntil, p.HappyUntil) = (0, Clock + 5);
            return;
        }
        if (PetEats(e, def, b, p)) return;
        if (!pup && Clock < p.HerdUntil && Herd(e, def, b, p, master)) return;
        if (!pup && p.Quarry != 0 && Bay(e, def, b, p, master)) return;
        if (!pup && Fetch(e, def, b, p, master)) return;
        // Was er gemeldet hat, behält er im Auge
        if (Clock < p.AlertUntil && p.AlertAt is { } there)
        {
            if (p.Order == PetOrder.Follow && master is not null && HorizontalDistance(master.Position, e.Body.Position) > 6) { Follow(e, def, b, p, master); return; }
            if (p.Pose is not (PetPose.Bark or PetPose.Growl)) PetRest(e, b, p, PetPose.None, 0.2, there);
            else PetRest(e, b, p, p.Pose, 0.2, there);
            return;
        }
        switch (p.Order)
        {
            case PetOrder.Follow when master is not null: Follow(e, def, b, p, master); break;
            case PetOrder.Stay or PetOrder.Guard when p.Post is { } post: Keep(e, def, b, p, post); break;
            default: PetIdle(e, def, b, p, p.Post ??= e.Body.Position, 7); break; // der Besitzer ist nicht da: Er wartet, wo er ist
        }
    }

    // ---------------- Folgen und bleiben ----------------

    /// <summary>Hinter dem Besitzer her; bleibt der stehen, setzt es sich dazu. Wer weit zurückfällt oder feststeckt, taucht außer Sicht wieder hinter ihm auf.</summary>
    private void Follow(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p, PlayerSession s)
    {
        var pos = e.Body.Position;
        double far = HorizontalDistance(s.Position, pos), high = System.Math.Abs(s.Position.Y - pos.Y);
        p.Post = null;
        if (far > 40 || (far > 14 || high > 6) && (p.Lost || p.Stuck > 2)) p.Away += Dt;
        else p.Away = System.Math.Max(0, p.Away - Dt);
        if (p.Away > (far > 40 ? 1 : 5) && CatchUp(e, s)) { (p.Away, p.Path, p.Lost) = (0, null, false); return; }
        bool cat = e.Kind == EntityKind.Cat;
        // Hysterese: Erst wenn er sich entfernt, steht es auf
        bool near = far < (p.Following ? 2.4 : cat ? 6 : 4.2) && high < 2.5;
        if (near)
        {
            p.Following = false;
            b.WanderTarget = null;
            if (s.Speed < 0.3) PetIdle(e, def, b, p, pos, 0);
            else if (p.Pose is PetPose.None) PetRest(e, b, p, PetPose.None, 0.1, s.Position);
            else Move(e, b, 0, 0, 0);
            return;
        }
        p.Following = true;
        double top = cat ? def.RunSpeed : System.Math.Max(def.RunSpeed, Pets.ChaseUp(e.Breed));
        if (IsOld(p)) top *= 0.85;
        PetGo(e, b, p, s.Position, 1.9, far > 7 ? top : System.Math.Clamp(s.Speed * 1.1, def.WalkSpeed * 1.3, top));
    }

    /// <summary>Ein freier Platz hinter dem Spieler, den er gerade nicht sieht.</summary>
    private bool CatchUp(ServerEntity e, PlayerSession s)
    {
        if (s.Boat is not null || s.Carried) return false;
        for (int k = 0; k < 24; k++)
        {
            double turn = s.Yaw + (_rng.NextDouble() - 0.5) * 2, far = 5 + _rng.NextDouble() * 6; // Blickrichtung ist (−sin, −cos): dahinter also (+sin, +cos)
            int x = (int)System.Math.Floor(s.Position.X + System.Math.Sin(turn) * far), z = (int)System.Math.Floor(s.Position.Z + System.Math.Cos(turn) * far), y = (int)System.Math.Floor(s.Position.Y);
            for (int up = 0; up <= 6; up++)
            {
                int at = y + (up % 2 == 0 ? up / 2 : -(up + 1) / 2);
                if (BlockRegistry.IsLiquid(_world.GetBlock(x, at, z)) || PetPath.Stand(_world, e.Body, x, at, z) is not { } height) continue;
                e.Body.Position = new Vec3d(x + 0.5, height, z + 0.5);
                e.Body.Velocity = Vec3d.Zero;
                return true;
            }
        }
        return false;
    }

    /// <summary>An seinem Platz: Nachts schläft es, am liebsten in Hütte oder Körbchen. Der Wachhund schläft leicht und dreht am Tag seine Runde.</summary>
    private void Keep(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p, Vec3d post)
    {
        bool night = _calendar.Daylight < 0.25;
        if ((night || p.Food > 0.8 && IsOld(p)) && p.Bed is { } bed)
        {
            SleepIn(e, def, b, p, bed);
            return;
        }
        if (p.Order == PetOrder.Guard) { HomeAtDusk(e, p, post); PetIdle(e, def, b, p, post, 7); return; }
        // „Bleib“ ist eine Übung: Ein junger oder ungeübter Hund hält es nicht lange aus
        if (e.Kind == EntityKind.Dog)
        {
            if (p.StayedAt <= 0) p.StayedAt = Clock;
            if (Clock - p.StayedAt > 12 && p.Deed is null) { p.Did(PetSkill.Stay, Clock); p.StayedAt = Clock + 30; }
        }
        PetIdle(e, def, b, p, post, e.Kind == EntityKind.Cat ? 8 : 3.5 * (1 - p.Knows(PetSkill.Stay)));
    }

    private void SleepIn(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p, BlockPos bed)
    {
        var at = new Vec3d(bed.X + 0.5, PetPath.Stand(_world, e.Body, bed.X, bed.Y, bed.Z) ?? bed.Y, bed.Z + 0.5);
        if (HorizontalDistance(at, e.Body.Position) > 0.3 && !PetGo(e, b, p, at, 0.22, def.WalkSpeed * 1.2))
        {
            if (p.Lost && p.Path is null) PetIdle(e, def, b, p, e.Body.Position, 0);
            return;
        }
        if (PetIds.IsKennel(_world.GetBlock(bed))) // er sieht zur Öffnung hinaus
        {
            var (dx, dz) = PetIds.Opening(_world.GetBlock(bed));
            Face(e, dx, dz);
        }
        if (p.Pose is PetPose.None) PetRest(e, b, p, p.LastRest == PetPose.Lie ? PetPose.Sleep : PetPose.Lie, p.LastRest == PetPose.Lie ? 60 : 5);
        else Move(e, b, 0, 0, 0);
        p.LastRest = p.Pose;
    }

    // ---------------- Melden und verteidigen ----------------

    /// <summary>
    /// Zweimal je Sekunde hört und wittert er sich um. Ein Monster oder Räuber, der näher kommt, wird gemeldet: bellen, und ganz nah knurren. Greift es den Besitzer an
    /// oder kommt es dem bewachten Ort zu nahe, geht der Hund dazwischen.
    /// </summary>
    private void LookOut(ServerEntity e, CreatureBrain b, PetState p, PlayerSession? master)
    {
        if (Clock < p.NextLook) return;
        p.NextLook = Clock + 0.5;
        var pos = e.Body.Position;
        double skill = p.Knows(PetSkill.Warn), range = Pets.WarnRange(e.Breed, skill) * (p.Pose == PetPose.Sleep ? 0.8 : 1);
        ServerEntity? foe = null;
        double near = range;
        foreach (var o in _entities.All)
        {
            if (!IsThreat(o) || System.Math.Abs(o.Body.Position.Y - pos.Y) > 9) continue;
            double d = HorizontalDistance(o.Body.Position, pos);
            if (d < near) (near, foe) = (d, o);
        }
        if (foe is null) return;
        var at = foe.Body.Position;
        bool attacks = master is not null && foe.Brain!.TargetPlayer == master.Id && HorizontalDistance(at, master.Position) < 12 && p.Order == PetOrder.Follow;
        bool intrudes = p.Order == PetOrder.Guard && p.Post is { } post && HorizontalDistance(at, post) < 12;
        if (Clock >= p.TruceUntil && p.Foe == 0 && near < 18 && (attacks || intrudes) && e.Health > FullHealth(e) * 0.5
            && _rng.NextDouble() < 0.25 + 0.75 * Pets.GiftsOf(e.Breed).Guard)
            (p.Foe, p.FoeUntil) = (foe.Id, Clock + 25);
        if (Clock < p.NextWarn) { if (Clock < p.AlertUntil) p.AlertAt = at; return; }
        if (near > range * 0.45 && _rng.NextDouble() > Pets.Success(skill, Pets.GiftsOf(e.Breed).Guard)) { p.NextWarn = Clock + 2; return; } // hat es nicht gemerkt
        Warn(e, b, p, at, near < 10);
    }

    private static bool IsThreat(ServerEntity o) => !o.Removed && o.Brain is { Tame: false, Sleep: <= 0 } ob && o.Def is { } od
        && (od.Category == CreatureCategory.Monster || od.Category == CreatureCategory.Predator && !Livestock.IsYoungOf(od.Kind, ob.Variant)) && ob.Beast.Penned != true;

    private void Warn(ServerEntity e, CreatureBrain b, PetState p, Vec3d at, bool close)
    {
        (p.AlertAt, p.AlertUntil, p.NextWarn) = (at, Clock + 4, Clock + (close ? 3.5 : 6) + _rng.NextDouble());
        b.WanderTarget = null;
        PetRest(e, b, p, close ? PetPose.Growl : PetPose.Bark, close ? 2.6 : 1.5, at);
        var mouth = e.Body.Position + new Vec3d(0, 0.5, 0);
        if (close) EmitSound(Sound.DogGrowl, mouth, 1, VoicePitch(e, b));
        else EmitSound(Sound.DogBark, mouth, 1.2f, VoicePitch(e, b) * Vary());
        p.Did(PetSkill.Warn, Clock);
    }

    /// <summary>Zubeißen und zurückweichen. Unter vierzig Prozent Leben lässt er ab.</summary>
    private bool Fight(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p)
    {
        if (_entities.Get(p.Foe) is not { Removed: false, Def: { } foeDef, Brain: { } fb } foe || Clock > p.FoeUntil || e.Health < FullHealth(e) * 0.4
            || p.Order == PetOrder.Guard && p.Post is { } post && HorizontalDistance(post, e.Body.Position) > 20)
        {
            if (e.Health < FullHealth(e) * 0.4) p.TruceUntil = Clock + 20;
            p.Foe = 0;
            return false;
        }
        var pos = e.Body.Position;
        double dx = foe.Body.Position.X - pos.X, dz = foe.Body.Position.Z - pos.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz)), reach = def.AttackRange + foeDef.HalfWidth;
        if (b.AttackCooldown > def.StrikePause * 0.45) // nach dem Biss ein Satz zurück
        {
            double wishX = -dx / dist, wishZ = -dz / dist, speed = dist < 4 ? def.WalkSpeed * 2 : 0;
            Face(e, dx, dz);
            MindEdges(e, b, true, ref wishX, ref wishZ, ref speed);
            Move(e, b, wishX, wishZ, speed);
            return true;
        }
        if (dist > reach) { PetGo(e, b, p, foe.Body.Position, reach * 0.9, def.RunSpeed); return true; }
        Face(e, dx, dz);
        Move(e, b, 0, 0, 0);
        if (b.SinceStrike > def.StrikeLead + 0.2 && b.AttackCooldown <= 0) { ShowStrike(e, b); return true; }
        if (b.SinceStrike < def.StrikeLead || b.AttackCooldown > 0) return true;
        b.AttackCooldown = def.StrikePause;
        PetBites(e, def, foe, foeDef, fb, new Vec3d(dx / dist, 0, dz / dist));
        // Es wehrt sich: Das ist die echte Gefahr, in der ein Hund lebt
        if (!foe.Removed && foeDef.Damage > 0 && _rng.NextDouble() < 0.4)
        {
            e.Health -= foeDef.Damage * 0.3f;
            TellHurt(e);
            if (e.Health <= 0) CreatureDies(e, def);
        }
        return true;
    }

    private void PetBites(ServerEntity e, CreatureDef def, ServerEntity prey, CreatureDef preyDef, CreatureBrain pb, Vec3d way)
    {
        prey.Health -= def.Damage * (float)(0.8 + 0.4 * _rng.NextDouble()) * (Livestock.IsYoung(e.Brain!.Variant) ? 0.3f : 1);
        pb.Beast.HitAt = Clock;
        TellHurt(prey);
        prey.Body.Velocity += way * (preyDef.Knock * 0.4);
        if (prey.Health <= 0) CreatureDies(prey, preyDef);
    }

    // ---------------- Vieh treiben ----------------

    /// <summary>In der Dämmerung holt ein Hund, der einen Ort bewacht, das Vieh von selbst heim.</summary>
    private void HomeAtDusk(ServerEntity e, PetState p, Vec3d post)
    {
        if (e.Kind != EntityKind.Dog || Livestock.IsYoung(e.Brain!.Variant) || _calendar.TotalDays < p.NextDusk || _calendar.HourOfDay is < 17.5 or > 20.5) return;
        p.NextDusk = System.Math.Floor(_calendar.TotalDays) + 1;
        if (_rng.NextDouble() < Pets.Success(p.Knows(PetSkill.Herd), Pets.GiftsOf(e.Breed).Herd)) (p.HerdUntil, p.HerdTo) = (Clock + 120, post);
    }

    private const double HerdRange = 36, HerdClose = 5;

    private static bool IsHerdable(ServerEntity o) => !o.Removed && o.Kind is EntityKind.Sheep or EntityKind.Goat or EntityKind.Cattle or EntityKind.Pig or EntityKind.Chicken && !o.Harnessed
        && o.Brain is { Sleep: <= 0, FightTime: <= 0, HerdId: >= 0 } b && (b.Tame || b.Generation >= Chickens.TameGeneration);

    /// <summary>
    /// Er läuft außen herum hinter das Tier, das am weitesten weg ist, und drückt es auf den Sammelpunkt zu. Ein ungeübter Hund verliert dabei öfter den Faden. <c>false</c>:
    /// Alle sind beisammen oder zu weit weg.
    /// </summary>
    private bool Herd(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p, PlayerSession? master)
    {
        if (p.HerdTo is not { } home) { p.HerdUntil = 0; return false; }
        if (master is not null && p.Order == PetOrder.Follow) p.HerdTo = home = master.Position; // die Herde kommt zu ihm, auch wenn er geht
        var pos = e.Body.Position;
        var beast = p.Drives != 0 && _entities.Get(p.Drives) is { } known && IsHerdable(known) && Clock < p.DrivesUntil ? known : null;
        if (beast is not null && HorizontalDistance(beast.Body.Position, home) < HerdClose) { beast = null; p.Did(PetSkill.Herd, Clock); }
        if (beast is null)
        {
            p.Drives = 0;
            double most = HerdClose + 1.5;
            foreach (var o in _entities.All)
                if (IsHerdable(o) && System.Math.Abs(o.Body.Position.Y - home.Y) < 10 && HorizontalDistance(o.Body.Position, home) is var d && d < HerdRange && d > most) (most, beast) = (d, o);
            if (beast is null) { (p.HerdUntil, p.HappyUntil) = (0, Clock + 6); return false; }
            if (_rng.NextDouble() > Pets.Success(p.Knows(PetSkill.Herd), Pets.GiftsOf(e.Breed).Herd)) { PetRest(e, b, p, PetPose.Bow, 1.8, beast.Body.Position); beast = null; return true; } // will lieber spielen
            (p.Drives, p.DrivesUntil) = (beast.Id, Clock + 30);
        }
        if (p.Pose == PetPose.Bow) { Move(e, b, 0, 0, 0); return true; }
        var at = beast.Body.Position;
        double hx = at.X - home.X, hz = at.Z - home.Z, away = System.Math.Max(0.1, System.Math.Sqrt(hx * hx + hz * hz));
        (hx, hz) = (hx / away, hz / away);
        double dx = pos.X - at.X, dz = pos.Z - at.Z, far = System.Math.Sqrt(dx * dx + dz * dz), behind = far < 0.01 ? 1 : (dx * hx + dz * hz) / far;
        double gap = 2.2 + beast.Def!.HalfWidth;
        if (behind < 0.35 && far < 9) // im Bogen herum, statt das Tier wegzuscheuchen
        {
            double side = dx * hz - dz * hx >= 0 ? 1 : -1, wide = gap + 2;
            PetGo(e, b, p, new Vec3d(at.X + hz * side * wide + hx * 3.5, at.Y, at.Z - hx * side * wide + hz * 3.5), 0.8, def.RunSpeed * 0.9);
            return true;
        }
        PetGo(e, b, p, new Vec3d(at.X + hx * gap, at.Y, at.Z + hz * gap), 0.5, far > 6 ? def.RunSpeed : def.WalkSpeed * 2.2);
        if (behind >= 0.35 && far < gap + 2.5)
        {
            _driven[beast.Id] = (home, Clock + 1);
            if (Clock >= p.VoiceAt && _rng.NextDouble() < 0.02) { p.VoiceAt = Clock + 5; EmitSound(Sound.DogBark, pos + new Vec3d(0, 0.5, 0), 0.7f, VoicePitch(e, b) * Vary()); }
        }
        return true;
    }

    /// <summary>Aus PetThink für alle anderen Tiere: Ein Hund treibt es gerade, es geht vor ihm her.</summary>
    private bool Driven(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (_driven.Count == 0 || !_driven.TryGetValue(e.Id, out var way)) return false;
        if (Clock > way.Until || b.Stun > 0 || b.FleeTime > 0 || b.FightTime > 0) { _driven.Remove(e.Id); return false; }
        double dx = way.To.X - e.Body.Position.X, dz = way.To.Z - e.Body.Position.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist < HerdClose * 0.6) { _driven.Remove(e.Id); b.WanderTarget = null; return false; }
        double wishX = dx / dist, wishZ = dz / dist, speed = System.Math.Max(def.WalkSpeed * 1.8, 2.2);
        Face(e, wishX, wishZ);
        b.WanderTarget = null;
        MindEdges(e, b, false, ref wishX, ref wishZ, ref speed);
        Move(e, b, wishX, wishZ, speed);
        return true;
    }

    // ---------------- Jagd ----------------

    /// <summary>Aus HurtCreature: Der Besitzer hat Wild getroffen, seine Hunde in der Nähe setzen nach.</summary>
    private void NoteQuarry(ServerEntity hit, PlayerSession s)
    {
        if (hit.Def is not { Category: CreatureCategory.Passive } || hit.Brain is not { Tame: false } hb || hb.Generation >= Chickens.TameGeneration || Pets.IsOurs(hit.Kind) || !IsLandAnimal(hit.Def)) return;
        foreach (var e in _entities.All)
        {
            if (e.Kind != EntityKind.Dog || e.Removed || e.Care.Pet is not { Order: PetOrder.Follow } p || !IsMine(s, p) || Livestock.IsYoung(e.Brain!.Variant) || p.Quarry == hit.Id) continue;
            if (HorizontalDistance(e.Body.Position, s.Position) > 32) continue;
            (p.Quarry, p.QuarryUntil, p.Points, p.NextErrand) = (hit.Id, Clock + 30, false, 0);
        }
    }

    /// <summary>
    /// Ein angeschossenes Tier holt er ein und stellt es: Er umkreist es, und es kommt nicht weiter, bis der Jäger da ist (höchstens zwölf Sekunden). Ungestörtes Wild
    /// zeigt ein Jagdhund nur an: Er steht still und weist mit der Nase dorthin.
    /// </summary>
    private bool Bay(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p, PlayerSession? master)
    {
        if (_entities.Get(p.Quarry) is not { Removed: false, Def: { } quarryDef, Brain: { } qb } quarry || Clock > p.QuarryUntil || master is null || HorizontalDistance(quarry.Body.Position, master.Position) > 70)
        {
            p.Quarry = 0;
            return false;
        }
        var at = quarry.Body.Position;
        double far = HorizontalDistance(at, e.Body.Position);
        if (p.Points)
        {
            if (qb.FleeTime > 0 || far < 4 || far > 30 || HorizontalDistance(master.Position, e.Body.Position) > 14) { p.Quarry = 0; return false; }
            PetRest(e, b, p, PetPose.Point, 0.3, at);
            return true;
        }
        double hold = quarryDef.HalfWidth + 2;
        if (far > hold + 1)
        {
            PetGo(e, b, p, at, hold, System.Math.Max(def.RunSpeed, quarryDef.RunSpeed) * (1.06 + 0.12 * Pets.GiftsOf(e.Breed).Hunt));
            return true;
        }
        if (p.BayFrom <= 0 || Clock - p.BayFrom > 40)
        {
            if (_rng.NextDouble() > Pets.Success(p.Knows(PetSkill.Bay), Pets.GiftsOf(e.Breed).Hunt)) { p.Quarry = 0; return false; } // es entwischt ihm
            p.BayFrom = Clock;
            p.QuarryUntil = Clock + 12;
            p.Did(PetSkill.Bay, Clock + 12);
        }
        // Es steht ihm gegenüber und dreht sich mit
        (qb.FleeTime, qb.WanderTarget, qb.Fleeing) = (0, null, false);
        qb.Stun = System.Math.Max(qb.Stun, 0.15);
        Face(quarry, e.Body.Position.X - at.X, e.Body.Position.Z - at.Z);
        p.Circle += Dt * 0.9;
        var spot = at + new Vec3d(System.Math.Sin(p.Circle + e.Id) * hold, 0, System.Math.Cos(p.Circle + e.Id) * hold);
        if (Clock >= p.VoiceAt)
        {
            p.VoiceAt = Clock + 1.1 + _rng.NextDouble();
            EmitSound(Sound.DogBark, e.Body.Position + new Vec3d(0, 0.5, 0), 1, VoicePitch(e, b) * Vary());
        }
        PetGo(e, b, p, spot, 0.3, def.WalkSpeed * 1.6);
        Face(e, at.X - e.Body.Position.X, at.Z - e.Body.Position.Z);
        return true;
    }

    private bool IsGame(ServerEntity o) => !o.Removed && o.Brain is { Tame: false } ob && ob.Generation < Chickens.TameGeneration && ob.Beast.Penned != true && Hunger.IsPrey(o.Kind, ob.Variant, o.Breed);

    /// <summary>Was er holt: Pfeile und Speere seines Besitzers und frisch erlegte kleine Tiere. Er legt es ihm vor die Füße.</summary>
    private bool Fetch(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p, PlayerSession? master)
    {
        if (master is null || p.Order != PetOrder.Follow) return Drop(e, p, null);
        var pos = e.Body.Position;
        if (!p.Carries.IsEmpty || p.Load != 0)
        {
            if (Clock > p.ErrandUntil || PetGo(e, b, p, master.Position, 2, def.RunSpeed * 0.9))
            {
                Drop(e, p, master);
                p.Did(PetSkill.Fetch, Clock);
                p.HappyUntil = Clock + 4;
                PetRest(e, b, p, PetPose.Sit, 3, master.Position);
            }
            return true;
        }
        if (p.Errand != 0)
        {
            if (_entities.Get(p.Errand) is not { Removed: false } thing || Clock > p.ErrandUntil || !Fetchable(thing, master)) { p.Errand = 0; return false; }
            if (!PetGo(e, b, p, thing.Body.Position, 0.9, def.RunSpeed))
            {
                if (p.Lost && p.Path is null) { p.Errand = 0; p.NextErrand = Clock + 20; }
                return true;
            }
            p.Errand = 0;
            p.ErrandUntil = Clock + 30;
            if (thing.Kind == EntityKind.Carcass) p.Load = thing.Id;
            else { p.Carries = thing.Item; _entities.Remove(thing); }
            EmitSound(Sound.Pickup, pos, 0.5f);
            return true;
        }
        if (Clock < p.NextErrand) return false;
        p.NextErrand = Clock + 1.5;
        ServerEntity? best = null;
        double near = 28;
        ServerEntity? game = null;
        double scent = 10 + 12 * Pets.GiftsOf(e.Breed).Hunt;
        foreach (var o in _entities.All)
        {
            double d = (o.Body.Position - pos).Length;
            if (d < near && Fetchable(o, master) && HorizontalDistance(o.Body.Position, master.Position) > 4) (near, best) = (d, o);
            else if (d < scent && d > 6 && Pets.GiftsOf(e.Breed).Hunt > 0.5 && IsGame(o) && o.Brain!.FleeTime <= 0) (scent, game) = (d, o);
        }
        if (best is not null)
        {
            if (_rng.NextDouble() > Pets.Success(p.Knows(PetSkill.Fetch), Gift(e.Breed, PetSkill.Fetch))) { p.NextErrand = Clock + 6; return false; }
            (p.Errand, p.ErrandUntil) = (best.Id, Clock + 25);
            return true;
        }
        // Vorstehen, wenn der Jäger mit einer Waffe unterwegs ist
        if (game is not null && Clock >= p.NextPoint && Hunting.IsRanged(master.Inventory.SelectedStack.Id) && HorizontalDistance(master.Position, pos) < 12)
        {
            p.NextPoint = Clock + 40;
            if (_rng.NextDouble() > Pets.Success(p.Knows(PetSkill.Bay), Pets.GiftsOf(e.Breed).Hunt)) return false;
            (p.Quarry, p.QuarryUntil, p.Points, p.BayFrom) = (game.Id, Clock + 10, true, 0);
            p.Did(PetSkill.Bay, Clock);
            return true;
        }
        return false;
    }

    private static bool Fetchable(ServerEntity o, PlayerSession s) => !o.Removed
        && (o.Shot is { Stuck: true } shot && shot.Shooter == s.Id || o.Kind == EntityKind.Carcass && o.Loot is null && o.Age < 120 && o.Body.HalfWidth <= 0.36);

    /// <summary>Legt ab, was er trägt: dem Besitzer vor die Füße, sonst dort, wo er steht. Gibt immer <c>false</c> zurück: Er hat danach nichts mehr zu tun.</summary>
    private bool Drop(ServerEntity e, PetState p, PlayerSession? master)
    {
        var at = e.Body.Position + new Vec3d(-System.Math.Sin(e.Yaw) * 0.5, 0.3, -System.Math.Cos(e.Yaw) * 0.5);
        if (!p.Carries.IsEmpty) { SpawnDroppedItem(at, p.Carries, Vec3d.Zero, 0.3); EmitPut(p.Carries.Id, at); }
        if (p.Load != 0 && _entities.Get(p.Load) is { Removed: false } load) { load.Body.Position = e.Body.Position + new Vec3d(0, 0.1, 0); load.Body.Velocity = Vec3d.Zero; }
        (p.Carries, p.Load, p.Errand) = (ItemStack.Empty, 0, 0);
        return false;
    }

    /// <summary>Der kleine Kadaver hängt ihm im Maul und geht mit.</summary>
    private void CarryLoad(ServerEntity e, PetState p)
    {
        if (_entities.Get(p.Load) is not { Removed: false } load) { p.Load = 0; return; }
        double reach = e.Def!.HalfWidth + 0.28;
        load.Body.Position = e.Body.Position + new Vec3d(-System.Math.Sin(e.Yaw) * reach, 0.28 * e.Def.Height / 0.68, -System.Math.Cos(e.Yaw) * reach);
        load.Body.Velocity = Vec3d.Zero;
        load.Yaw = e.Yaw + (float)(System.Math.PI / 2);
    }

    // ---------------- Pfeife ----------------

    private readonly Dictionary<int, double> _whistledAt = new();

    /// <summary>Die Hundepfeife: Alle eigenen Hunde bis 64 Blöcke kommen; mit Umschalt treiben sie stattdessen das Vieh zum Spieler.</summary>
    internal void Whistle(int player, bool herd)
    {
        if (PlayerById(player) is not { Dead: false } s || s.Inventory.SelectedStack.Id != PetIds.Whistle || _whistledAt.TryGetValue(player, out double at) && Clock - at < 1) return;
        _whistledAt[player] = Clock;
        EmitSound(Sound.PetWhistle, s.Position + new Vec3d(0, 1.6, 0), 1, herd ? 1.16f : 1);
        foreach (var e in _entities.All)
        {
            if (e.Kind != EntityKind.Dog || e.Removed || e.Care.Pet is not { } p || !IsMine(s, p) || e.Care.DownUntil > 0 || (e.Body.Position - s.Position).Length > 64) continue;
            if (herd && !Livestock.IsYoung(e.Brain!.Variant))
            {
                (p.HerdUntil, p.HerdTo, p.Drives, p.Pose) = (Clock + 90, s.Position, 0, PetPose.None);
                continue;
            }
            (p.CallUntil, p.Order, p.Quarry, p.HerdUntil, p.Foe, p.Pose, p.AlertUntil) = (Clock + 25, PetOrder.Follow, 0, 0, 0, PetPose.None, 0);
        }
    }
}
