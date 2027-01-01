using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Haustiere (Content/Animals/Pets): was Hund und Katze gemeinsam haben – Zustand, Futter, Wachsen und Junge, Gehen und Ruhen, Streicheln, Halsband, Belohnen.
// Der Hund steht in GameServer.Pets.Dog.cs, die Katze in GameServer.Pets.Cat.cs, woher sie kommen in GameServer.Pets.Origin.cs, die Mäuse in GameServer.Mice.cs.
public sealed partial class GameServer
{
    private PetState PetOf(ServerEntity e) => e.Care.Pet ??= new PetState { BornAt = _calendar.TotalDays, Food = 0.35 + 0.3 * _rng.NextDouble() };

    /// <summary>Der Besitzer, wenn er da ist und lebt.</summary>
    private PlayerSession? MasterOf(PetState p) => p.Owned ? _players.Values.FirstOrDefault(s => !s.Dead && Low(s.Name) == p.Owner) : null;

    private static bool IsMine(PlayerSession s, PetState p) => p.Owned && Low(s.Name) == p.Owner;

    /// <summary>Haustiere trifft kein Spieler aus Versehen: Schlag, Schuss und Wurf gehen an ihnen vorbei.</summary>
    private static bool IsSpared(ServerEntity e) => Pets.Is(e.Kind) && e.Care.Pet is { Owned: true };

    // ---------------- Takt ----------------

    /// <summary>Aus Think: Hund, Katze und Maus haben ihr eigenes Denken. <c>true</c>: Es ist für diesen Takt fertig.</summary>
    private bool PetThink(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (!Pets.IsOurs(e.Kind)) return Driven(e, def, b);
        if (e.Kind == EntityKind.Mouse) { ThinkMouse(e, def, b); return true; }
        var p = PetOf(e);
        if (p.Pose != PetPose.None && Clock >= p.PoseUntil) p.Pose = PetPose.None;
        if (b.Stun > 0) { p.Pose = PetPose.None; Move(e, b, 0, 0, 0); }
        else if (e.Kind == EntityKind.Dog) ThinkDog(e, def, b, p);
        else ThinkCat(e, def, b, p);
        if (p.Load != 0) CarryLoad(e, p);
        ShowPet(e, b, p);
        return true;
    }

    /// <summary>Aus TickHusbandry: satt werden und hungrig, wachsen, Junge. Haustiere verhungern nicht; hungrig werden sie nur träge und betteln.</summary>
    private void TickPetLife(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (e.Kind == EntityKind.Mouse) return;
        var p = PetOf(e);
        double days = Dt * _calendar.DaysPerSecond * _worked, now = GameHours;
        p.Food = System.Math.Max(0, p.Food - days / Pets.FullDays);
        e.Nutrition = (float)(0.3 + 0.6 * p.Food);
        if (Livestock.Of(e.Kind) is not { } stock) return;
        if (Livestock.IsYoung(b.Variant))
        {
            if (b.GrowHours <= 0) b.GrowHours = now + stock.GrowHours;
            if (now >= b.GrowHours)
            {
                b.Variant = Livestock.Sex(b.Variant) == Livestock.Baby ? Livestock.Male : Livestock.Female;
                b.GrowHours = 0;
                e.Health = def.Health;
                p.Sent = null;
                ResendEntity(e);
            }
            return;
        }
        if ((_tickCount + e.Id) % (TicksPerSecond * 2) != 0 || Livestock.Sex(b.Variant) != Livestock.Female || !b.Tame) return;
        if (b.PregnantUntil > 0 && now >= b.PregnantUntil) Litter(e, b, p, stock);
        else if (b.PregnantUntil <= 0 && now >= b.BreedAt && p.Food >= Pets.WellFed && p.Bed is not null && PetsNear(e) < Pets.Crowd
                 && _entities.All.FirstOrDefault(o => o.Kind == e.Kind && !o.Removed && o.Brain is { Tame: true } mate && Livestock.Sex(mate.Variant) == Livestock.Male && !Livestock.IsYoung(mate.Variant)
                                                       && o.Care.Pet is { } op && op.Food >= Pets.WellFed && (o.Body.Position - e.Body.Position).Length <= Livestock.MaleRange) is { } father)
        {
            b.PregnantUntil = now + stock.PregnancyDays * 24;
            p.Father = father.Breed;
        }
    }

    private int PetsNear(ServerEntity e) => _entities.All.Count(o => o.Kind == e.Kind && !o.Removed && HorizontalDistance(o.Body.Position, e.Body.Position) <= Pets.CrowdRange);

    private void Litter(ServerEntity e, CreatureBrain b, PetState p, LivestockDef stock)
    {
        b.PregnantUntil = 0;
        b.LastBirth = GameHours;
        b.BreedAt = GameHours + 24 * (stock.CooldownDaysMin + _rng.NextDouble() * (stock.CooldownDaysMax - stock.CooldownDaysMin));
        for (int i = _rng.Next(stock.LitterMin, stock.LitterMax + 1); i > 0; i--)
        {
            bool male = _rng.NextDouble() < 0.5;
            var at = e.Body.Position + new Vec3d((_rng.NextDouble() - 0.5) * 0.8, 0.1, (_rng.NextDouble() - 0.5) * 0.8);
            if (e.Body.Collides(_world, at)) at = e.Body.Position;
            var young = SpawnPet(e.Kind, male ? Livestock.Baby : Livestock.BabyFemale, Pets.Young(e.Kind, e.Breed, p.Father ?? e.Breed, male, _rng.NextDouble()), at, p.Owner);
            young.Brain!.Generation = b.Generation + 1;
            PetOf(young).Post = p.Post ?? e.Body.Position;
        }
        p.Father = null;
        PetVoice(e, b, happy: true);
    }

    /// <summary>Ein Haustier, das jemandem gehört; ohne Besitzer ein zutrauliches, das noch keinen hat.</summary>
    private ServerEntity SpawnPet(EntityKind kind, byte variant, byte breed, Vec3d at, string owner)
    {
        var e = SpawnAnimal(kind, variant, 0, at, 0.6f, 0, breed);
        e.Brain!.Tame = true;
        var p = PetOf(e);
        (p.Owner, p.Trust, p.Food) = (owner, 1, 0.7);
        ResendEntity(e);
        return e;
    }

    // ---------------- Gehen und Ruhen ----------------

    /// <summary>Gehen oder rennen, um Hindernisse herum und über Stufen. <c>true</c>: Es ist höchstens <paramref name="stop"/> Blöcke entfernt und steht.</summary>
    private bool PetGo(ServerEntity e, CreatureBrain b, PetState p, Vec3d goal, double stop, double speed)
    {
        var pos = e.Body.Position;
        double far = HorizontalDistance(goal, pos), high = goal.Y - pos.Y;
        if (far <= stop && System.Math.Abs(high) < 1.3)
        {
            p.Path = null;
            Move(e, b, 0, 0, 0);
            return true;
        }
        if (Livestock.IsYoung(b.Variant)) speed *= 0.85;
        p.Pose = PetPose.None;
        double leap = e.Kind == EntityKind.Dog ? 1.1 : e.Kind == EntityKind.Cat ? 2 : 1.1;
        // Kommt es nicht voran, sucht es neu
        if ((pos - p.StuckAt).Length > 0.4) (p.StuckAt, p.Stuck) = (pos, 0);
        else p.Stuck += Dt;
        bool moved = (goal - p.PathTo).Length > System.Math.Max(1.5, far * 0.2);
        if (Clock >= p.NextPath && (p.Path is null ? e.Body.Blocked || p.Stuck > 0.4 || System.Math.Abs(high) > 1.1 || !Straight(e, goal) : moved || p.Stuck > 0.9))
        {
            var (way, reached) = PetPath.Find(_world, e.Body, pos, goal, leap, System.Math.Max(stop, 1.2), at => _world.GetBlock(at) == BlockIds.CampfireLit || _blazes.ContainsKey(at));
            (p.Path, p.PathTo, p.NextPath, p.Lost) = (way, goal, Clock + 0.8 + 0.01 * (e.Id % 40), !reached);
            p.Stuck = 0;
        }
        else if (p.Path is not null && (p.Path.Count == 0 || far < 2.5 && System.Math.Abs(high) < 0.6 && Straight(e, goal))) p.Path = null;
        var next = goal;
        if (p.Path is { } path)
        {
            while (path.Count > 0 && HorizontalDistance(path.Peek(), pos) < 0.3 && pos.Y > path.Peek().Y - 0.35) path.Dequeue();
            if (path.Count > 0) next = path.Peek();
            else if (p.Lost) { p.Path = null; Move(e, b, 0, 0, 0); return false; } // näher geht es nicht
        }
        double dx = next.X - pos.X, dz = next.Z - pos.Z, dist = System.Math.Max(0.001, System.Math.Sqrt(dx * dx + dz * dz));
        double wishX = dx / dist, wishZ = dz / dist;
        if (p.Path is null) speed = System.Math.Min(speed, System.Math.Max(1.2, (far - stop) * 3 + 0.8)); // kommt weich zum Stehen
        if (dist > 0.1) Face(e, wishX, wishZ);
        double rise = next.Y - pos.Y;
        if (rise > 0.6 && p.Path is not null && dist < 1.25 && e.Body.OnGround && !e.Body.InWater && !e.Body.Collides(_world, pos + new Vec3d(0, rise + 0.1, 0)))
            e.Body.Velocity = e.Body.Velocity with { Y = LeapSpeed(1) * System.Math.Sqrt((rise + 0.3) / 1.3) }; // springt genau so hoch wie nötig
        if (!e.Body.OnGround && !e.Body.InWater) speed = System.Math.Max(speed, 3);
        bool hurried = p.Path is not null || e.Kind == EntityKind.Cat; // der Weg ist geprüft
        if (!hurried) MindEdges(e, b, speed > 4, ref wishX, ref wishZ, ref speed);
        Move(e, b, wishX, wishZ, speed);
        return false;
    }

    /// <summary>Ist der Weg geradeaus frei und eben, ohne Kante und Wasser dazwischen?</summary>
    private bool Straight(ServerEntity e, Vec3d goal)
    {
        var pos = e.Body.Position;
        double far = HorizontalDistance(goal, pos);
        if (far > 12) goal = pos + (goal - pos) * (12 / far);
        int steps = (int)System.Math.Ceiling(System.Math.Min(far, 12) * 2);
        double y = pos.Y;
        for (int i = 1; i <= steps; i++)
        {
            var at = pos + (goal - pos) * ((double)i / steps);
            at = at with { Y = y };
            if (e.Body.Collides(_world, at))
            {
                if (e.Body.Collides(_world, at with { Y = y + 1.02 })) return false;
                y += 1.02;
            }
            else
            {
                int fall = 0;
                while (fall < 3 && !e.Body.Collides(_world, at with { Y = y - 0.5 }) ) { y -= 0.5; at = at with { Y = y }; fall++; }
                if (fall >= 3) return false;
            }
        }
        return true;
    }

    /// <summary>Stehen bleiben und eine Haltung einnehmen, mindestens so lange (Sekunden).</summary>
    private void PetRest(ServerEntity e, CreatureBrain b, PetState p, PetPose pose, double seconds, Vec3d? look = null)
    {
        if (look is { } at && HorizontalDistance(at, e.Body.Position) > 0.3) Face(e, at.X - e.Body.Position.X, at.Z - e.Body.Position.Z);
        if (p.Pose != pose || p.PoseUntil < Clock + 0.2) (p.Pose, p.PoseUntil) = (pose, Clock + seconds);
        p.Path = null;
        Move(e, b, 0, 0, 0);
    }

    /// <summary>In Ruhe, und niemand will etwas: sitzen, liegen, strecken, kratzen, putzen oder ein paar Schritte gehen, höchstens <paramref name="roam"/> Blöcke um <paramref name="home"/>.</summary>
    private void PetIdle(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p, Vec3d home, double roam)
    {
        var pos = e.Body.Position;
        bool cat = e.Kind == EntityKind.Cat, old = IsOld(p), young = Livestock.IsYoung(b.Variant);
        if (HorizontalDistance(home, pos) > roam + 1.5 && !(b.WanderTarget is { } to && HorizontalDistance(home, to) <= roam + 1))
            b.WanderTarget = home + new Vec3d((_rng.NextDouble() - 0.5) * roam, 0, (_rng.NextDouble() - 0.5) * roam);
        if (b.WanderTarget is { } goal)
        {
            if (Clock > p.IdleUntil + 20 || PetGo(e, b, p, goal, 0.6, def.WalkSpeed * (young ? 1.5 : 1)) || p.Lost && p.Path is null) (b.WanderTarget, p.NextIdle) = (null, Clock + 1 + _rng.NextDouble() * 2);
            return;
        }
        if (p.Pose != PetPose.None || Clock < p.NextIdle) { Move(e, b, 0, 0, 0); return; }
        p.NextIdle = Clock + 2 + _rng.NextDouble() * 4;
        p.IdleUntil = Clock;
        double roll = _rng.NextDouble();
        if (p.LastRest is PetPose.Lie or PetPose.Sleep && roll < 0.6) { p.LastRest = PetPose.None; PetRest(e, b, p, PetPose.Stretch, 2.4); return; }
        var pose = roll switch
        {
            < 0.3 => PetPose.Sit,
            < 0.56 => PetPose.Lie,
            < 0.66 => cat ? PetPose.Groom : PetPose.Scratch,
            < 0.7 when cat => PetPose.Scratch,
            _ => old && roll < 0.85 ? PetPose.Lie : PetPose.None,
        };
        if (pose == PetPose.None && roam > 0.5)
        {
            double turn = _rng.NextDouble() * System.Math.Tau, far = (0.3 + 0.7 * _rng.NextDouble()) * roam;
            b.WanderTarget = new Vec3d(home.X + System.Math.Sin(turn) * far, home.Y, home.Z + System.Math.Cos(turn) * far);
            return;
        }
        if (pose == PetPose.None) pose = PetPose.Sit;
        p.LastRest = pose;
        PetRest(e, b, p, pose, pose switch { PetPose.Lie => 12 + _rng.NextDouble() * 20, PetPose.Sit => 6 + _rng.NextDouble() * 10, PetPose.Groom => 5 + _rng.NextDouble() * 5, _ => 2.2 });
    }

    private bool IsOld(PetState p) => _calendar.TotalDays - p.BornAt >= Pets.OldDays;

    /// <summary>Alle acht Sekunden: Wo stehen Napf, Schlafplatz und, für die Katze, Möbel zum Hinaufspringen?</summary>
    private void Survey(ServerEntity e, PetState p)
    {
        if (Clock < p.NextSurvey) return;
        p.NextSurvey = Clock + 8 + e.Id % 7 * 0.3;
        var home = (p.Order is PetOrder.Stay or PetOrder.Guard && p.Post is { } post ? post : e.Body.Position).ToBlockPos();
        double bed = double.PositiveInfinity, bowl = double.PositiveInfinity;
        bool cat = e.Kind == EntityKind.Cat;
        (p.Bed, p.Bowl) = (null, null);
        p.Perches.Clear();
        for (int y = home.Y - 4; y <= home.Y + 5; y++)
        for (int z = home.Z - 12; z <= home.Z + 12; z++)
        for (int x = home.X - 12; x <= home.X + 12; x++)
        {
            ushort id = _world.GetBlock(x, y, z);
            if (id == BlockIds.Air || id < 256 && !cat) continue;
            var at = new BlockPos(x, y, z);
            double far = (at.Center - home.Center).Length;
            if (PetIds.IsBowl(id) && PetIds.Portions(id) > 0 && far < bowl) (bowl, p.Bowl) = (far, at);
            // der Hund mag die Hütte lieber, die Katze das Körbchen; ein anderer liegt vielleicht schon darin
            if (PetIds.IsBed(id) && far + (PetIds.IsKennel(id) == cat ? 8 : 0) is var cost && cost < bed && !Taken(e, at)) (bed, p.Bed) = (cost, at);
            if (cat && p.Perches.Count < 40 && IsPerch(id) && !BlockRegistry.IsSolid(_world.GetBlock(x, y + 1, z))) p.Perches.Add(at);
        }
    }

    private bool Taken(ServerEntity e, BlockPos bed) =>
        _entities.All.Any(o => o != e && !o.Removed && Pets.Is(o.Kind) && o.Care.Pet is { Pose: PetPose.Lie or PetPose.Sleep } && o.Body.Position.ToBlockPos() == bed);

    /// <summary>Möbel, auf die eine Katze springt: alles mit einer festen Oberseite, das kein Gelände ist.</summary>
    private static bool IsPerch(ushort id) => BlockRegistry.IsSolid(id) && BlockRegistry.Get(id) is { Render: RenderKind.Model } def
        && (ContainerRules.KindOf(id) is ContainerKind.Chest or ContainerKind.LargeChest or ContainerKind.Crate or ContainerKind.Cupboard or ContainerKind.Barrel or ContainerKind.Shelf or ContainerKind.Desk
            || def.Key.Contains("table") || def.Key.Contains("bed") || def.Key.Contains("chair") || def.Key.Contains("sofa") || def.Key.Contains("bench") || def.Key.Contains("stool"));

    // ---------------- Fressen ----------------

    /// <summary>Hungrig: an den Napf, sonst an Fleisch, das am Boden liegt. <c>true</c>: Es ist damit beschäftigt.</summary>
    private bool PetEats(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p)
    {
        if (p.Food >= Pets.Hungry) { p.AteAt = 0; return false; }
        var pos = e.Body.Position;
        if (LooseFood(b, pos, Pets.Eats, false) is { } food && MayHaveFood(e, p, food.Body.Position))
        {
            if (!PetGo(e, b, p, food.Body.Position, 0.7, def.WalkSpeed * 1.6)) return !p.Lost;
            if (!Chew(e, b, p, food.Body.Position)) return true;
            if (food.Item.Count <= 1) _entities.Remove(food);
            else food.Item = food.Item with { Count = food.Item.Count - 1 };
            Fill(e, b, p, Pets.Meal);
            if (!p.Owned && NearestPlayer(pos, 16) is { } giver) Befriend(e, b, p, giver);
            return true;
        }
        if (p.Bowl is not { } bowl || !PetIds.IsBowl(_world.GetBlock(bowl)) || PetIds.Portions(_world.GetBlock(bowl)) == 0 || !b.Tame) return false;
        var dish = bowl.Center with { Y = bowl.Y };
        if (!PetGo(e, b, p, dish, 0.75, def.WalkSpeed * 1.6)) return !(p.Lost && p.Path is null);
        if (!Chew(e, b, p, dish)) return true;
        SetPetBlock(bowl, (ushort)(_world.GetBlock(bowl) - 1));
        Fill(e, b, p, Pets.Meal);
        return true;
    }

    /// <summary>Was vor jemandes Füßen liegt, nimmt ein Hund nur, wenn es ihm gehört oder er noch niemandem gehört; herrenloses Futter nimmt jeder.</summary>
    private bool MayHaveFood(ServerEntity e, PetState p, Vec3d at) => !p.Owned || p.Order != PetOrder.Stay || p.Post is not { } post || HorizontalDistance(post, at) < 8;

    private bool Chew(ServerEntity e, CreatureBrain b, PetState p, Vec3d at)
    {
        PetRest(e, b, p, PetPose.Eat, 0.6, at);
        p.AteAt += Dt;
        if (p.AteAt < 2.2)
        {
            if (p.AteAt % 0.7 < Dt) EmitSound(Sound.Eat, e.Body.Position, 0.5f, e.Kind == EntityKind.Cat ? 1.4f : 0.95f);
            return false;
        }
        p.AteAt = 0;
        return true;
    }

    private void Fill(ServerEntity e, CreatureBrain b, PetState p, double by)
    {
        p.Food = System.Math.Min(1, p.Food + by);
        b.LastAte = GameHours;
        p.HappyUntil = Clock + 5;
    }

    // ---------------- Zutrauen, Belohnen, Streicheln ----------------

    /// <summary>Ein Streuner hat von diesem Spieler gefressen. Nach ein paar Mahlzeiten gehört er ihm.</summary>
    private void Befriend(ServerEntity e, CreatureBrain b, PetState p, PlayerSession s)
    {
        if (p.Owned) return;
        b.Tame = true; // wer einmal von Menschen gefressen hat, verschwindet nicht mehr
        b.FleeTime = 0;
        p.Trust = System.Math.Min(1, p.Trust + Pets.TrustPerMeal);
        p.FedAt = Clock;
        if (p.Trust < 1) return;
        Adopt(e, b, p, s);
    }

    private void Adopt(ServerEntity e, CreatureBrain b, PetState p, PlayerSession s)
    {
        (p.Owner, p.Trust, p.Order, p.HappyUntil) = (Low(s.Name), 1, PetOrder.Follow, Clock + 12);
        b.Tame = true;
        PetVoice(e, b, happy: true);
        s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{PetName(e, b, p)} bleibt jetzt bei dir."));
    }

    /// <summary>Gelobt oder gefüttert: War die letzte Tat frisch genug, merkt es sich, wofür.</summary>
    private void Reward(ServerEntity e, CreatureBrain b, PetState p, double by)
    {
        if (e.Kind != EntityKind.Dog || p.Deed is not { } deed || Clock - p.DeedAt > Pets.RewardWindow) return;
        p.Deed = null;
        double before = p.Skill[(int)deed];
        p.Skill[(int)deed] = Pets.Learned(before, by * (Livestock.IsYoung(b.Variant) ? 1.3 : 1), Gift(e.Breed, deed));
        p.HappyUntil = Clock + 8;
    }

    private static double Gift(byte breed, PetSkill skill) => Pets.GiftsOf(breed) is var g ? skill switch
    {
        PetSkill.Herd => g.Herd, PetSkill.Warn => g.Guard, PetSkill.Bay => g.Hunt, PetSkill.Fetch => System.Math.Max(0.5, g.Hunt), _ => 0.5,
    } : 0;

    private static string PetName(ServerEntity e, CreatureBrain b, PetState p) => p.Name.Length > 0 ? p.Name : Breeds.Name(e.Kind, e.Breed, b.Variant);

    /// <summary>Rechtsklick auf Hund, Katze oder Maus (aus HandleUseEntity; Reichweite und Landrecht sind geprüft).</summary>
    private void UsePet(PlayerSession s, ServerEntity e, CreatureDef def, CreatureBrain b, bool shift)
    {
        if (e.Kind == EntityKind.Mouse) return;
        var p = PetOf(e);
        var held = s.Inventory.SelectedStack;
        bool mine = IsMine(s, p);
        if (!held.IsEmpty && Pets.Eats(held.Id)) { FeedPet(s, e, b, p, held.Id); return; }
        if (held.Id == PetIds.Collar && !held.IsEmpty) { PutCollar(s, e, b, p); return; }
        if (!held.IsEmpty && ItemRegistry.Tool(held)?.Kind == ToolItems.ShearsKind && p.Collar != 0 && mine)
        {
            GiveOrDrop(s, CollarItem(p.Collar), e.Body.Position);
            p.Collar = 0;
            WearSelected(s);
            SendInventory(s);
            EmitSound(Sound.WearCloth, e.Body.Position, 0.6f);
            return;
        }
        if (!held.IsEmpty) { TellPet(s, e, b, p); return; }
        if (shift)
        {
            if (!mine) { TellPet(s, e, b, p); return; }
            OrderPet(s, e, b, p);
            return;
        }
        if (Pet(e, def, b))
        {
            p.HappyUntil = Clock + 7;
            Reward(e, b, p, Pets.LearnPraise);
            if (e.Kind == EntityKind.Cat) EmitSound(Sound.CatPurr, e.Body.Position, 0.9f, CreatureVoices.Own(e.Id));
        }
        TellPet(s, e, b, p);
    }

    private void FeedPet(PlayerSession s, ServerEntity e, CreatureBrain b, PetState p, ushort food)
    {
        if (!p.Owned && Clock - p.FedAt < Pets.TrustPause) return; // kaut noch, und so schnell geht es mit dem Zutrauen nicht
        bool treat = food == PetIds.Treat, rewards = e.Kind == EntityKind.Dog && p.Deed is not null && Clock - p.DeedAt <= Pets.RewardWindow;
        if (p.Owned && p.Food > 0.97 && !rewards)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{PetName(e, b, p)} ist satt."));
            return;
        }
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        EmitSound(Sound.Eat, e.Body.Position, 0.6f, e.Kind == EntityKind.Cat ? 1.4f : 0.95f);
        PetRest(e, b, p, PetPose.Eat, 1.4, s.Position);
        Fill(e, b, p, treat ? Pets.TreatMeal : Pets.Meal);
        Reward(e, b, p, treat ? Pets.LearnTreat : Pets.LearnMeal);
        if (!p.Owned) Befriend(e, b, p, s);
    }

    /// <summary>Folgen und bleiben im Wechsel; neben Hütte oder Körbchen bewacht der Hund den Ort.</summary>
    private void OrderPet(PlayerSession s, ServerEntity e, CreatureBrain b, PetState p)
    {
        (p.Errand, p.Quarry, p.HerdUntil, p.CallUntil) = (0, 0, 0, 0);
        if (p.Order == PetOrder.Follow || p.Order == PetOrder.Free)
        {
            p.NextSurvey = 0;
            p.Post = e.Body.Position;
            Survey(e, p);
            bool guards = e.Kind == EntityKind.Dog && p.Bed is { } bed && (bed.Center - e.Body.Position).Length < 6;
            p.Order = guards ? PetOrder.Guard : PetOrder.Stay;
            PetRest(e, b, p, PetPose.Sit, 6, s.Position);
            s.Conn.Send(new ChatMsg(ChatKind.Reply, guards ? $"{PetName(e, b, p)} bewacht diesen Ort." : $"{PetName(e, b, p)} bleibt hier."));
        }
        else
        {
            (p.Order, p.Pose) = (PetOrder.Follow, PetPose.None);
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{PetName(e, b, p)} folgt dir."));
        }
    }

    private void TellPet(PlayerSession s, ServerEntity e, CreatureBrain b, PetState p)
    {
        var text = new List<string> { p.Name.Length > 0 ? $"{p.Name}, {Breeds.Name(e.Kind, e.Breed, b.Variant)}" : Breeds.Name(e.Kind, e.Breed, b.Variant) };
        if (!p.Owned) text.Add(p.Trust > 0.5 ? "fasst Zutrauen" : p.Trust > 0 ? "noch scheu" : "scheu");
        else if (!IsMine(s, p)) text.Add($"gehört {_players.Values.FirstOrDefault(o => Low(o.Name) == p.Owner)?.Name ?? p.Owner}");
        text.Add(p.Food < 0.15 ? "sehr hungrig" : p.Food < Pets.Hungry ? "hungrig" : p.Food > 0.85 ? "satt" : "zufrieden");
        if (IsOld(p)) text.Add("alt");
        if (b.PregnantUntil > 0) text.Add("trächtig");
        if (e.Kind == EntityKind.Dog && p.Owned)
        {
            string[] names = ["bleiben", "hüten", "melden", "Wild stellen", "bringen"];
            var can = Enumerable.Range(0, PetState.Skills).Where(i => p.Skill[i] >= 0.6).Select(i => names[i]).ToList();
            var learns = Enumerable.Range(0, PetState.Skills).Where(i => p.Skill[i] is >= 0.15 and < 0.6).Select(i => names[i]).ToList();
            if (can.Count > 0) text.Add("kann " + string.Join(", ", can));
            if (learns.Count > 0) text.Add("lernt " + string.Join(", ", learns));
        }
        s.Conn.Send(new ChatMsg(ChatKind.Reply, string.Join(", ", text)));
    }

    // ---------------- Halsband und Name ----------------

    private const byte Undyed = 255;

    private static ItemStack CollarItem(byte collar) => new(PetIds.Collar, 1) { Hue = collar == Undyed ? (byte)0 : collar };

    private void PutCollar(PlayerSession s, ServerEntity e, CreatureBrain b, PetState p)
    {
        if (!IsMine(s, p))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, p.Owned ? "Das Tier gehört schon jemandem." : "Erst muss es dir vertrauen. Füttere es."));
            return;
        }
        var held = s.Inventory.SelectedStack;
        if (p.Collar != 0) GiveOrDrop(s, CollarItem(p.Collar), e.Body.Position, send: false);
        p.Collar = held.Hue == 0 ? Undyed : held.Hue;
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        EmitSound(Sound.WearCloth, e.Body.Position, 0.6f);
        s.Conn.Send(new PetNameMsg(e.Id, p.Name));
    }

    internal void NamePet(int player, int entity, string name)
    {
        if (PlayerById(player) is not { Dead: false } s || _entities.Get(entity) is not { Removed: false, Brain: not null } e || !Pets.Is(e.Kind)) return;
        var p = PetOf(e);
        if (!IsMine(s, p) || p.Collar == 0 || (e.Body.Position - s.Position).Length > 12) return;
        p.Name = PetNames.Clean(name);
    }

    // ---------------- Was die anderen sehen und hören ----------------

    private void ShowPet(ServerEntity e, CreatureBrain b, PetState p)
    {
        if (LookOfPet(e, b, p) is var look && look == p.Sent) return;
        p.Sent = look;
        SendToKnowing(e.Id, new PetLookMsg(e.Id, look));
    }

    private PetLook LookOfPet(ServerEntity e, CreatureBrain b, PetState p)
    {
        var marks = (Clock < p.HappyUntil ? PetMarks.Happy : 0) | (p.Collar != 0 ? PetMarks.Collar : 0) | (IsOld(p) ? PetMarks.Old : 0) | (p.Owned ? PetMarks.Owned : 0)
            | (e.Kind == EntityKind.Cat && Clock < p.HappyUntil && p.Owned ? PetMarks.Purrs : 0);
        return new PetLook(e.Care.DownUntil > 0 ? PetPose.Sleep : p.Pose, marks, p.Collar, p.Carries.IsEmpty ? (ushort)0 : p.Carries.Id, p.Name);
    }

    /// <summary>Aus SyncEntities: Ein Spieler sieht dieses Haustier zum ersten Mal.</summary>
    private void IntroducePet(PlayerSession s, ServerEntity e)
    {
        if (Pets.Is(e.Kind) && e.Brain is { } b) s.Conn.Send(new PetLookMsg(e.Id, LookOfPet(e, b, PetOf(e))));
    }

    /// <summary>Winseln, Freudenlaut oder Miauen.</summary>
    private void PetVoice(ServerEntity e, CreatureBrain b, bool happy)
    {
        var at = e.Body.Position + new Vec3d(0, 0.4, 0);
        var sound = e.Kind == EntityKind.Cat ? Sound.CatMeow : Sound.DogWhine;
        if (MayNoise(sound, at, 1.2, 4)) EmitSound(sound, at, happy ? 0.8f : 0.6f, VoicePitch(e, b) * (happy ? 1.05f : 0.95f));
    }

    private static float VoicePitch(ServerEntity e, CreatureBrain b) => CreatureVoices.Own(e.Id) * (Livestock.IsYoung(b.Variant) ? 1.45f : 1)
        * (e.Kind == EntityKind.Dog ? e.Breed switch { Breeds.GuardDog => 0.78f, Breeds.HuntDog => 0.92f, Breeds.HerdDog => 1.1f, Breeds.Mongrel => 1.16f, _ => 1 } : 1);

    private void SetPetBlock(BlockPos pos, ushort block)
    {
        _world.SetByPlayer(pos, block);
        BroadcastBlock(pos, block);
    }

    /// <summary>Für das Zusammenbrechen in GameServer.Care.cs: Ein Haustier stirbt nicht an seinen Wunden. Nach einem Tag steht es wieder auf und geht heim.</summary>
    private bool RisesAlone(ServerEntity e, BeastCare c)
    {
        if (!Pets.Is(e.Kind) || c.Pet is not { Owned: true } p) return false;
        c.DownUntil = 0;
        e.Health = FullHealth(e) * 0.5f;
        (p.Foe, p.Quarry, p.TruceUntil) = (0, 0, Clock + 60);
        if (p.Order is PetOrder.Stay or PetOrder.Guard && p.Post is { } post && _world.IsLoaded((int)post.X, (int)post.Y, (int)post.Z) && !e.Body.Collides(_world, post)) e.Body.Position = post;
        ShowMarks(e);
        return true;
    }

    /// <summary>Aus CreatureDies: Das Halsband bleibt liegen, was es trug, auch. Haustiere werden nicht ausgenommen.</summary>
    private void PetDies(ServerEntity e)
    {
        if (e.Care.Pet is not { } p || !Pets.Is(e.Kind)) return;
        var at = e.Body.Position + new Vec3d(0, 0.3, 0);
        if (p.Collar != 0) SpawnDroppedItem(at, CollarItem(p.Collar), RandomToss(0.6), 0.5);
        if (!p.Carries.IsEmpty) SpawnDroppedItem(at, p.Carries, RandomToss(0.6), 0.5);
        if (p.Owned && MasterOf(p) is { } s) s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{PetName(e, e.Brain!, p)} ist gestorben."));
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Setzt ein Haustier; mit <paramref name="owner"/> gehört es ihm schon und folgt.</summary>
    public int SpawnPetForTest(EntityKind kind, byte breed, Vec3d at, string owner = "", byte variant = Livestock.Male, PetOrder order = PetOrder.Follow)
    {
        int id = -1;
        RunOnTick(() =>
        {
            var e = kind == EntityKind.Mouse || owner.Length == 0 ? SpawnAnimal(kind, variant, 0, at, 0.6f, 0, breed) : SpawnPet(kind, variant, breed, at, Low(owner));
            id = e.Id;
            if (kind == EntityKind.Mouse) return;
            var p = PetOf(e);
            p.Order = owner.Length > 0 ? order : PetOrder.Free;
            if (order is PetOrder.Stay or PetOrder.Guard) p.Post = at;
        });
        return id;
    }

    public PetState? PetForTest(int id)
    {
        PetState? found = null;
        RunOnTick(() => found = _entities.Get(id) is { Removed: false } e && Pets.Is(e.Kind) ? PetOf(e) : null);
        return found;
    }

    /// <summary>Ändert den Zustand im Takt des Servers.</summary>
    public void TrainPetForTest(int id, Action<PetState> change) => RunOnTick(() => { if (_entities.Get(id) is { } e && Pets.Is(e.Kind)) change(PetOf(e)); });

    /// <summary>Die Uhr, nach der die Haustiere leben (Sekunden).</summary>
    public double PetClockForTest() { double now = 0; RunOnTick(() => now = Clock); return now; }

    /// <summary>Pfeift wie ein Spieler mit der Hundepfeife in der Hand.</summary>
    public void WhistleForTest(string name, bool herd) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(s => s.Name == name) is not { } s) return;
        _whistledAt.Remove(s.Id);
        s.Inventory.SetSlot(s.Inventory.Selected, new ItemStack(PetIds.Whistle, 1));
        Whistle(s.Id, herd);
    });

    /// <summary>Dieser Spieler hat das Wild eben getroffen: Seine Hunde setzen nach.</summary>
    public void QuarryForTest(string name, int game) => RunOnTick(() => { if (_players.Values.FirstOrDefault(s => s.Name == name) is { } s && _entities.Get(game) is { } hit) NoteQuarry(hit, s); });

    /// <summary>Ein Wurf einer zahmen Wölfin dieser Generation; wie viele Hunde es wurden.</summary>
    public int WolfBornForTest(int mother, int generation)
    {
        int dogs = 0;
        RunOnTick(() =>
        {
            if (_entities.Get(mother) is not { Brain: { } b } e) return;
            b.Generation = generation;
            if (BornAsDog(e, b, e.Body.Position)) dogs++;
        });
        return dogs;
    }

    /// <summary>Hält es in dieser Haltung fest (Bilder); <paramref name="yaw"/>: dorthin sieht es.</summary>
    public void PosePetForTest(int id, PetPose pose, double seconds, float? yaw = null) => RunOnTick(() =>
    {
        if (_entities.Get(id) is not { } e || !Pets.Is(e.Kind)) return;
        var p = PetOf(e);
        (p.Pose, p.PoseUntil, p.Posed) = (pose, Clock + seconds, Clock + seconds);
        if (yaw is { } y) e.Yaw = y;
    });

    public Vec3d? PositionForTest(int id)
    {
        Vec3d? at = null;
        RunOnTick(() => at = _entities.Get(id) is { Removed: false } e ? e.Body.Position : null);
        return at;
    }
}
