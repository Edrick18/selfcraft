using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Die Katze (Content/Animals/Pets): geht ihre eigenen Wege, springt auf Möbel, putzt sich, schläft viel und fängt Mäuse. Solange sie in der Nähe wohnt, kommen kaum welche.
public sealed partial class GameServer
{
    private void ThinkCat(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p)
    {
        if (Clock < p.Posed) { Move(e, b, 0, 0, 0); return; }
        Survey(e, p);
        if (!p.Owned) { ThinkStray(e, def, b, p); return; }
        // Vor Monstern und Räubern bringt sie sich in Sicherheit
        if (Clock >= p.NextLook)
        {
            p.NextLook = Clock + 0.5;
            foreach (var o in _entities.All)
                if (IsThreat(o) && (o.Body.Position - e.Body.Position).Length < 7) { (b.FleeTime, b.FleeFrom) = (2.5, o.Body.Position); break; }
        }
        if (b.FleeTime > 0 && b.FleeFrom is { } from) { PetFlees(e, def, b, p, from); return; }
        if (PetEats(e, def, b, p)) return;
        if (!Livestock.IsYoung(b.Variant) && Mousing(e, def, b, p)) return;
        var master = MasterOf(p);
        if (Clock < p.HappyUntil && Clock >= p.VoiceAt)
        {
            p.VoiceAt = Clock + 2.6;
            EmitSound(Sound.CatPurr, e.Body.Position, 0.7f, CreatureVoices.Own(e.Id));
        }
        if (p.Food < Pets.Hungry && master is not null && Clock >= p.VoiceAt && HorizontalDistance(master.Position, e.Body.Position) < 6)
        {
            p.VoiceAt = Clock + 14 + _rng.NextDouble() * 20;
            PetVoice(e, b, happy: false);
            PetRest(e, b, p, PetPose.Beg, 3, master.Position);
            return;
        }
        if (p.Order == PetOrder.Follow && master is not null && HorizontalDistance(master.Position, e.Body.Position) > (p.Following ? 2.4 : 7)) { (p.Perch, b.WanderTarget) = (null, null); Follow(e, def, b, p, master); return; }
        p.Following = false;
        if (Lounge(e, def, b, p)) return;
        PetIdle(e, def, b, p, p.Order == PetOrder.Follow && master is not null ? master.Position : p.Post ??= e.Body.Position, 6);
    }

    private void PetFlees(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p, Vec3d from)
    {
        double wishX = 0, wishZ = 0, speed = RunFrom(e, def, from, ref wishX, ref wishZ);
        (p.Pose, p.Path, p.Perch) = (PetPose.None, null, null);
        MindEdges(e, b, true, ref wishX, ref wishZ, ref speed);
        Move(e, b, wishX, wishZ, speed);
    }

    /// <summary>Ein Platz zum Ruhen: nachts und wenn sie satt ist das Körbchen, sonst ein Möbel, auf das sie springt. Dort liegt sie, putzt sich und schläft.</summary>
    private bool Lounge(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p)
    {
        if (p.Perch is { } perch)
        {
            if (Clock > p.PerchUntil || !BlockRegistry.IsSolid(_world.GetBlock(perch)) && !PetIds.IsBed(_world.GetBlock(perch))) { p.Perch = null; return false; }
            // oben auf dem Möbel, im Körbchen darin
            double? height = PetPath.Stand(_world, e.Body, perch.X, perch.Y, perch.Z) ?? PetPath.Stand(_world, e.Body, perch.X, perch.Y + 1, perch.Z);
            if (height is not { } top) { p.Perch = null; return false; }
            var at = new Vec3d(perch.X + 0.5, top, perch.Z + 0.5);
            bool there = HorizontalDistance(at, e.Body.Position) < 0.2 && System.Math.Abs(at.Y - e.Body.Position.Y) < 0.3;
            if (!there)
            {
                if (PetGo(e, b, p, at, 0.15, def.WalkSpeed * 1.5)) { if (System.Math.Abs(at.Y - e.Body.Position.Y) > 0.3) p.Perch = null; return true; }
                if (p.Lost && p.Path is null) { p.Perch = null; p.NextPerch = Clock + 30; return false; }
                return true;
            }
            if (p.Pose == PetPose.None)
            {
                double roll = _rng.NextDouble();
                var pose = p.LastRest switch { PetPose.None => PetPose.Sit, PetPose.Sit when roll < 0.5 => PetPose.Groom, PetPose.Lie => PetPose.Sleep, _ => PetPose.Lie };
                p.LastRest = pose;
                PetRest(e, b, p, pose, pose switch { PetPose.Sleep => 30 + roll * 40, PetPose.Lie => 8 + roll * 10, _ => 4 + roll * 5 });
            }
            else Move(e, b, 0, 0, 0);
            return true;
        }
        if (Clock < p.NextPerch || p.Pose != PetPose.None || b.WanderTarget is not null) return false;
        double lazy = Pets.CatSleeps(e.Breed);
        p.NextPerch = Clock + (15 + _rng.NextDouble() * 30) * (1.4 - lazy);
        bool sleepy = _calendar.Daylight > 0.5 && _rng.NextDouble() < lazy;
        if (sleepy && p.Bed is { } bed) p.Perch = bed;
        else if (p.Perches.Count > 0) p.Perch = p.Perches[_rng.Next(p.Perches.Count)];
        else return false;
        if (_entities.All.Any(o => o != e && o.Kind == EntityKind.Cat && !o.Removed && o.Care.Pet?.Perch == p.Perch)) p.Perch = null; // da liegt schon eine
        (p.PerchUntil, p.LastRest) = (Clock + 60 + 140 * lazy, PetPose.None);
        return p.Perch is not null;
    }

    /// <summary>Eine Maus in der Nähe: anschleichen, lauern, springen.</summary>
    private bool Mousing(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p)
    {
        var pos = e.Body.Position;
        var mouse = p.Quarry != 0 && _entities.Get(p.Quarry) is { Removed: false, Kind: EntityKind.Mouse } known && Clock < p.QuarryUntil ? known : null;
        if (mouse is null)
        {
            p.Quarry = 0;
            if (_mice.Count == 0 || Clock < p.TruceUntil) return false;
            if (_rng.NextDouble() > Pets.CatZeal(e.Breed, _calendar.Daylight < 0.35)) { p.TruceUntil = Clock + 8; return false; } // keine Lust, vorerst
            double near = Pets.CatRange;
            foreach (int id in _mice.Keys)
                if (_entities.Get(id) is { Removed: false } o && (o.Body.Position - pos).Length is var d && d < near) (near, mouse) = (d, o);
            if (mouse is null) return false;
            (p.Quarry, p.QuarryUntil, p.Perch, b.WanderTarget) = (mouse.Id, Clock + 30, null, null);
        }
        var at = mouse.Body.Position;
        double far = HorizontalDistance(at, pos);
        if (far > 5) { PetGo(e, b, p, at, 0.3, def.WalkSpeed * 2.4); return true; }
        bool flees = mouse.Brain!.FleeTime > 0;
        if (far > 2.2 && !flees)
        {
            PetGo(e, b, p, at, 0.3, def.WalkSpeed * 0.75);
            (p.Pose, p.PoseUntil) = (PetPose.Crouch, Clock + 0.3);
            return true;
        }
        if (far > 0.65 || System.Math.Abs(at.Y - pos.Y) > 1)
        {
            if (b.SinceStrike > 2) ShowStrike(e, b);
            if (e.Body.OnGround && far is > 1 and < 2.3 && b.AttackCooldown <= 0) { b.AttackCooldown = 1.5; e.Body.Velocity = e.Body.Velocity with { Y = 4.5 }; } // der Mäusesprung
            PetGo(e, b, p, at, 0.3, def.RunSpeed);
            return true;
        }
        _entities.Remove(mouse);
        _mice.Remove(mouse.Id);
        EmitSound(Sound.Squeak, at, 0.7f, 1.15f);
        (p.Quarry, p.HappyUntil, p.Food, p.TruceUntil) = (0, Clock + 5, System.Math.Min(1, p.Food + 0.15), Clock + 4);
        PetRest(e, b, p, PetPose.Eat, 3);
        return true;
    }
}
