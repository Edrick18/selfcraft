using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Vintage-Treue 7, Teil 3: Herden und Nachwuchs wie in Vintage Story. Wilde Tiere erscheinen in Herden mit gemeinsamer Kennung
/// (HerdId); sie bleiben beieinander, und wird eines getroffen, hört es die Herde im Umkreis von 12 Blöcken: Schweine, Schafe und
/// Wölfe greifen den Angreifer an, Rehe und Hühner fliehen. Wildschweine und Wildschafe fressen wie Hühner vom Boden oder aus dem
/// Trog; mit 10 Portionen und einem Männchen in der Nähe werden Weibchen trächtig und werfen Junge (BehaviorMultiply, BehaviorGrow).
/// </summary>
public sealed partial class GameServer
{
    private int _nextHerd = 1;

    /// <summary>Ein Tier mit Variante, Generation und Herde (Huhn, Nutztier, Reh oder anderes).</summary>
    private ServerEntity SpawnAnimal(EntityKind kind, byte variant, int generation, Vec3d at, float nutrition, int herd, byte breed = 0)
    {
        ServerEntity e;
        if (kind == EntityKind.Chicken) e = SpawnChicken(at, variant, generation, nutrition, breed);
        else
        {
            e = _entities.SpawnCreature(Creatures.Get(kind), at, (float)(_rng.NextDouble() * System.Math.Tau), nutrition, breed);
            var b = e.Brain!;
            b.Variant = kind == EntityKind.Hare
                ? (byte)(variant | Breeds.CoatOf(breed, _calendar.Seasons ? _calendar.YearFraction : null, _climate.MeanTemperature((int)System.Math.Floor(at.X), (int)System.Math.Floor(at.Z))))
                : variant;
            b.Generation = generation;
            if (Livestock.Of(kind) is { } def)
            {
                double now = GameHours;
                b.GrowHours = Livestock.IsYoung(variant) ? now + def.GrowHours : 0;
                b.EatAt = now;
                b.BreedAt = now;
                if (Livestock.IsYoung(variant)) e.Health = def.BabyHealth;
                if (generation >= Chickens.TameGeneration) b.Tame = true;
                b.ManureTimer = ManureInterval();
            }
        }
        e.Brain!.HerdId = herd;
        return e;
    }

    /// <summary>
    /// Eine ganze Herde an einer Stelle: Zusammensetzung nach <see cref="Livestock.Herd"/>, gemeinsame Kennung. Die Tiere verteilen sich um
    /// <paramref name="at"/>; wo <paramref name="fits"/> eine Stelle ablehnt, erscheint das Tier in der Mitte. <paramref name="members"/>: andere
    /// Zusammensetzung (<see cref="Wildlife.HerdOf"/>).
    /// </summary>
    private List<ServerEntity> SpawnHerd(EntityKind kind, Vec3d at, Func<Vec3d, bool>? fits = null, List<byte>? members = null, byte breed = 0)
    {
        var def = Breeds.Def(kind, breed);
        int herd = _nextHerd++;
        var list = new List<ServerEntity>();
        foreach (byte v in members ?? Livestock.Herd(kind, _rng, breed))
        {
            var spot = new Vec3d(at.X + (_rng.NextDouble() - 0.5) * 4, at.Y, at.Z + (_rng.NextDouble() - 0.5) * 4);
            if (new EntityBody(def.HalfWidth, def.Height).Collides(_world, spot) || fits?.Invoke(spot) == false) spot = at;
            list.Add(SpawnAnimal(kind, v, 0, spot, WildNutrition(spot), herd, breed));
        }
        return list;
    }

    /// <summary>Wohin ein Tier beim Umherstreifen geht: zurück zur Herde, wenn es sich zu weit entfernt hat, sonst null.</summary>
    private Vec3d? HerdPull(ServerEntity e, CreatureBrain b)
    {
        if (b.HerdId == 0) return null;
        double sx = 0, sz = 0;
        int n = 0;
        foreach (var o in _entities.All)
        {
            if (o == e || o.Removed || o.Brain?.HerdId != b.HerdId || o.Kind != e.Kind) continue;
            if (HorizontalDistance(o.Body.Position, e.Body.Position) > 48) continue;
            sx += o.Body.Position.X;
            sz += o.Body.Position.Z;
            n++;
        }
        if (n == 0) return null;
        var center = new Vec3d(sx / n, e.Body.Position.Y, sz / n);
        return HorizontalDistance(center, e.Body.Position) > Livestock.HerdRadius
            ? center + new Vec3d((_rng.NextDouble() - 0.5) * 4, 0, (_rng.NextDouble() - 0.5) * 4)
            : null;
    }

    /// <summary>
    /// Ein Tier wurde getroffen: Die Herde im Umkreis hört es (Vintage Story alarmherdondamage). Wer sich wehrt, greift an,
    /// die anderen fliehen.
    /// </summary>
    private void AlarmHerd(ServerEntity hit, PlayerSession attacker)
    {
        if (hit.Brain is not { HerdId: > 0 } hb) return;
        foreach (var o in _entities.All)
        {
            if (o == hit || o.Removed || o.Def is not { } od || o.Brain is not { } ob || ob.HerdId != hb.HerdId) continue;
            if ((o.Body.Position - hit.Body.Position).Length > Livestock.AlarmRange || ob.Fleeing) continue;
            bool fights = TemperOf(o) is { } temper
                ? Stands(o, temper, attacker, forYoung: Livestock.IsYoung(hb.Variant)) // GameServer.Temper.cs
                : od.Category == CreatureCategory.Predator && !Livestock.IsYoungOf(od.Kind, ob.Variant)
                  || _rng.NextDouble() < Livestock.FightChance(od.Kind, ob.Variant);
            if (fights)
            {
                ob.Provoked = true;
                ob.TargetPlayer = attacker.Id;
                ob.FightTime = Livestock.Of(od.Kind)?.FightSeconds ?? 30;
            }
            else
            {
                ob.FleeTime = 6;
                ob.FleeFrom = attacker.Position;
            }
        }
    }

    /// <summary>
    /// Ein Takt für Wildschwein und Wildschaf: wachsen, fressen (Boden 10 Blöcke, Trog 48), trächtig werden und werfen.
    /// Gibt ein Ziel zurück (Futter, Trog) oder null.
    /// </summary>
    private Vec3d? TickLivestock(ServerEntity e, LivestockDef def, CreatureBrain b)
    {
        double now = GameHours;
        var pos = e.Body.Position;

        if (Livestock.IsYoung(b.Variant))
        {
            if (b.GrowHours <= 0) b.GrowHours = now + def.GrowHours;
            if (now >= b.GrowHours)
            {
                // Vintage Story: das Junge wird zum Erwachsenen seines Geschlechts
                b.Variant = (byte)(b.Variant & Livestock.WinterCoat | (Livestock.Sex(b.Variant) == Livestock.Baby ? Livestock.Male : Livestock.Female));
                b.GrowHours = 0;
                e.Health = e.Def!.Health;
                ResendEntity(e);
            }
        }

        // Werfen
        if (b.PregnantUntil > 0 && now >= b.PregnantUntil)
        {
            b.PregnantUntil = 0;
            b.LastBirth = now; // Vintage-Treue 8, Teil 2: Milch bis 21 Tage danach
            b.BreedAt = now + 24 * (def.CooldownDaysMin + _rng.NextDouble() * (def.CooldownDaysMax - def.CooldownDaysMin));
            int n = _rng.Next(def.LitterMin, def.LitterMax + 1);
            for (int i = 0; i < n; i++)
            {
                var at = pos + new Vec3d((_rng.NextDouble() - 0.5) * 1.5, 0.2, (_rng.NextDouble() - 0.5) * 1.5);
                if (BornAsDog(e, b, at)) continue; // aus zahmen Wölfen werden Hunde (Content/Animals/Pets)
                SpawnAnimal(def.Kind, _rng.NextDouble() < 0.5 ? Livestock.Baby : Livestock.BabyFemale, b.Generation + 1, at, 0.3f, b.HerdId, Breeds.Offspring(def.Kind, e.Breed)); // das Junge erbt die Rasse
            }
        }

        // Trächtig werden: genug gefressen, Pause vorbei, ein erwachsenes Männchen derselben Rasse in der Nähe (so verlangt es auch Vintage Story)
        if (def.Kind == EntityKind.Raccoon) return RaidBushes(e, b); // Content/Wildlife
        if (def.Breeds && Livestock.Sex(b.Variant) == Livestock.Female && b.PregnantUntil <= 0 && now >= b.BreedAt && b.Portions >= def.PortionsToMultiply && Content.Animals.Fodder.Breeds(e.Nutrition) // Rehe vermehren sich nicht (Vintage Story)
            && _entities.All.Any(o => !o.Removed && o.Kind == def.Kind && Breeds.Offspring(o.Kind, o.Breed) == Breeds.Offspring(def.Kind, e.Breed) && o.Brain is { } mate && Livestock.Sex(mate.Variant) == Livestock.Male
                                      && (o.Body.Position - pos).Length <= Livestock.MaleRange))
        {
            b.PregnantUntil = now + def.PregnancyDays * 24;
            b.Portions = 0;
        }

        // Fressen: Futter vom Boden (10 Blöcke), sonst aus dem Trog (48 Blöcke)
        // Rehe und Reittiere, die einer hält, gehen nur im Frost oder mager daran; auch wer satt ist, frisst dann nach
        if (now >= b.EatAt && (def.Breeds && b.Portions < def.PortionsToMultiply || WantsFodder(e, b)))
        {
            if (LooseFood(b, pos, id => Livestock.Eats(def.Kind, id), def.UsesTrough, Livestock.ReachesLargeTrough(def.Kind)) is { } food)
            {
                if (HorizontalDistance(food.Body.Position, pos) < FodderReach(e, 1.1))
                {
                    if (food.Item.Count <= 1) _entities.Remove(food);
                    else food.Item = food.Item with { Count = food.Item.Count - 1 };
                    AteLivestock(b, def, now, fed: def.Breeds);
                    return null;
                }
                return food.Body.Position;
            }
            if (def.UsesTrough && NearestTrough(def.Kind, pos, Chickens.TroughRange,
                    c => TroughFeeds(c, def.Kind, id => Livestock.EatsFromTrough(def.Kind, id))) is { } trough)
            {
                if (HorizontalDistance(trough.At, pos) < FodderReach(e, 1.5))
                {
                    EatFromTrough(trough.Trough, def.Kind);
                    AteLivestock(b, def, now, fed: def.Breeds);
                    b.LastTrough = trough.Trough.Pos;
                    return null;
                }
                return trough.At;
            }
            // Sonst reife Beeren vom Strauch: Er ist danach leer. Davon wird es nicht zahm, und satt macht es kaum (Vintage Story: ein Zehntel einer Portion)
            if (b.FleeTime <= 0 && def.Diet.Contains(FoodGroup.Fruit) && RipeBushFor(b, pos) is { } berries)
            {
                if (HorizontalDistance(berries.Center, pos) >= 1.3 || System.Math.Abs(berries.Y - pos.Y) > 1.5) return berries.Center;
                EmptyBush(berries, _bushes[berries]);
                EmitSound(Audio.Sound.Eat, berries.Center);
                AteLivestock(b, def, now, 0.1, fed: false);
                b.Bush = null;
                return null;
            }
            b.EatAt = now + 0.5;
        }
        return null;
    }

    /// <summary>Liegt in diesem Trog genug von etwas, das das Tier frisst?</summary>
    private static bool TroughFeeds(BlockContainer c, EntityKind kind, System.Func<ushort, bool> eats) =>
        c.Slots[0] is { IsEmpty: false } feed && eats(feed.Id) && feed.Count >= Chickens.TroughTake(kind, feed.Id);

    private void EatFromTrough(BlockContainer c, EntityKind kind)
    {
        c.Slots[0] = c.Slots[0].WithCount(c.Slots[0].Count - Chickens.TroughTake(kind, c.Slots[0].Id));
        UpdateViewers(c);
    }

    private void AteLivestock(CreatureBrain b, LivestockDef def, double now, double portion = 1, bool fed = true)
    {
        b.LastAte = now;
        b.Portions = System.Math.Min(System.Math.Max(b.Portions, def.PortionsToMultiply), b.Portions + portion);
        b.EatAt = now + Chickens.EatCooldownMin + _rng.NextDouble() * (Chickens.EatCooldownMax - Chickens.EatCooldownMin);
        b.Tame |= fed; // gefütterte Tiere bleiben (verschwinden nicht mehr, vorläufig wie bei Hühnern)
    }

    /// <summary>Rechtsklick auf ein Nutztier: Art, Generation, Ernährung, Portionen, Trächtigkeit.</summary>
    private void DescribeLivestock(PlayerSession s, ServerEntity e, LivestockDef def, CreatureBrain b)
    {
        string state = $"{Breeds.Name(def.Kind, e.Breed, b.Variant)}, Generation {b.Generation}, {Remains.NutritionName(e.Nutrition)}";
        double now = GameHours;
        static string In(double hours) => $"{System.Math.Max(0, hours) / 24:0.#}" is var days && days == "1" ? "1 Tag" : $"{days} Tagen";
        static string For(double hours) => $"{hours / 24:0.#}" is var days && days == "1" ? "1 Tag" : $"{days} Tage";
        if (Livestock.IsYoung(b.Variant)) state += $", erwachsen in {In(b.GrowHours - now)}";
        else if (Livestock.Sex(b.Variant) == Livestock.Female && def.Breeds)
        {
            if (b.PregnantUntil > 0) state += $", trächtig (wirft in {In(b.PregnantUntil - now)})";
            else
            {
                state += $", {b.Portions:0}/{def.PortionsToMultiply:0} Portionen";
                if (now < b.BreedAt) state += $", Pause noch {For(b.BreedAt - now)}";
            }
        }
        if (def.Milkable && b.Variant == Livestock.Female && Livestock.Lactating(now - b.LastBirth))
            state += Content.Animals.Fodder.MilkLiters(e.Nutrition) <= 0 ? ", zu schwach für Milch" : now - b.LastMilked < Livestock.MilkEveryHours ? ", heute schon gemolken" : ", gibt Milch";
        if (WastesAway(e, b)) state += ", magert ab";
        if (Content.Wool.Fleece.Grows(e.Kind, b.Variant)) state += ", " + Content.Wool.Fleece.Describe(FleeceLength(e));
        s.Conn.Send(new ChatMsg(ChatKind.Reply, state + "."));
    }

    /// <summary>
    /// Vintage-Treue 8, Teil 2: Melken wie in Vintage Story (EntityBehaviorMilkable): ein leerer Eimer in der Hand, rechte Maustaste
    /// 3 Sekunden auf einem Weibchen halten, das in den letzten 21 Tagen geworfen hat und heute noch nicht gemolken wurde. Am
    /// Anfang wird es je nach Generation unruhig (95 %, 66 %, 33 %, ab Generation 3 nie) und wehrt sich dann statt Milch zu geben.
    /// Gibt 10 Liter in den Eimer, ein mageres Tier die Hälfte, ein abgemagertes nichts.
    /// </summary>
    private void HandleMilk(PlayerSession s, ServerEntity e, LivestockDef def, CreatureBrain b, bool finish)
    {
        if ((e.Body.Position - s.Position).Length > PlayerAttackReach + 1 || !WithHim(s, e) && !MayHandle(s, e.Body.Position, Content.ClaimRight.Use)) return;
        string name = Livestock.Name(def.Kind, b.Variant);
        bool sheep = def.Kind == EntityKind.Sheep; // „das Mutterschaf“, sonst „die Ziege“, „die Kuh“
        void Say(string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
        if (s.Inventory.SelectedStack.Id != ItemIds.Bucket) { if (!finish) Say("Zum Melken brauchst du einen leeren Holzeimer."); return; }
        double now = GameHours;
        if (b.Variant != Livestock.Female || !Livestock.Lactating(now - b.LastBirth))
        {
            if (!finish) Say(b.Variant != Livestock.Female ? "Nur Weibchen geben Milch." : sheep ? $"Das {name} gibt keine Milch." : $"Die {name} gibt keine Milch.");
            return;
        }
        if (Content.Animals.Fodder.MilkLiters(e.Nutrition) <= 0) { if (!finish) Say(sheep ? $"Das {name} ist zu abgemagert und gibt keine Milch." : $"Die {name} ist zu abgemagert und gibt keine Milch."); return; }
        if (now - b.LastMilked < Livestock.MilkEveryHours) { if (!finish) Say(sheep ? $"Das {name} wurde heute schon gemolken." : $"Die {name} wurde heute schon gemolken."); return; }
        double clock = (double)_tickCount / TicksPerSecond;
        if (!finish)
        {
            if (b.Sleep <= 0 && _rng.NextDouble() < Livestock.MilkAggroChance(b.Generation) * (e.Care.PetUntil > now ? Content.Animals.Care.PettedMilkUnrest : 1)) // im Schlaf wehrt sich keines
            {
                // Unruhig: kein Melken, das Tier wehrt sich eine Weile (aggressiveondamage)
                s.ButcherTarget = -1;
                b.Provoked = true;
                b.TargetPlayer = s.Id;
                b.FightTime = def.FightSeconds;
                Say(sheep ? $"Das {name} wehrt sich." : $"Die {name} wehrt sich.");
                return;
            }
            s.ButcherTarget = e.Id;
            s.ButcherStart = clock;
            return;
        }
        if (s.ButcherTarget != e.Id || clock - s.ButcherStart < Livestock.MilkSeconds - 0.5) return; // Spielraum für Bildrate und Laufzeit
        s.ButcherTarget = -1;
        b.LastMilked = now;
        SwapOneHeld(s, Barrels.Bucket(ItemIds.MilkLiquid, (int)Content.Animals.Fodder.MilkLiters(e.Nutrition)));
        SendInventory(s);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    public int SpawnAnimalForTest(EntityKind kind, byte variant, Vec3d at, int generation = 0, int herd = 0, byte breed = 0)
    {
        int id = -1;
        RunOnTick(() => id = SpawnAnimal(kind, variant, generation, at, 0.6f, herd, breed).Id);
        return id;
    }

    /// <summary>Für Tests: ein Tier an eine Stelle setzen (zum Beispiel in Reichweite des Spielers).</summary>
    public void MoveAnimalForTest(int entityId, Vec3d to, bool keepsSpeed = false) => RunOnTick(() =>
    {
        if (_entities.Get(entityId) is not { } e) return;
        e.Body.Position = to;
        if (!keepsSpeed) e.Body.Velocity = default;
        if (e.Brain is { } b) b.Beast.FallTop = null; // versetzt, nicht gefallen
    });

    public int[] SpawnHerdForTest(EntityKind kind, Vec3d at, List<byte>? members = null, byte breed = 0)
    {
        int[] ids = [];
        RunOnTick(() => ids = [.. SpawnHerd(kind, at, members: members, breed: breed).Select(e => e.Id)]);
        return ids;
    }

    public void SetLivestockForTest(int entityId, double? portions = null, double? pregnantInHours = null, double? growInHours = null, double? breedInHours = null,
        double? bornHoursAgo = null)
        => RunOnTick(() =>
        {
            if (_entities.Get(entityId) is not { Brain: { } b }) return;
            if (bornHoursAgo is { } ago) b.LastBirth = GameHours - ago;
            if (portions is { } p) (b.Portions, b.EatAt) = (p, GameHours); // gleich wieder hungrig, auch wenn es eben gefressen hat
            if (pregnantInHours is { } h) b.PregnantUntil = GameHours + h;
            if (growInHours is { } g) b.GrowHours = GameHours + g;
            if (breedInHours is { } r) b.BreedAt = GameHours + r;
        });

    /// <summary>Für Tests: Art, Variante, Generation, Portionen, Stunden bis zum Werfen (0 = nicht trächtig), zahm, Herde, Leben.</summary>
    public (EntityKind Kind, byte Variant, int Generation, double Portions, double PregnantHours, bool Tame, int Herd, float Health)? AnimalForTest(int entityId)
    {
        (EntityKind, byte, int, double, double, bool, int, float)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId) is { Removed: false, Brain: { } b } e)
                result = (e.Kind, b.Variant, b.Generation, b.Portions, b.PregnantUntil > 0 ? b.PregnantUntil - GameHours : 0, b.Tame, b.HerdId, e.Health);
        });
        return result;
    }

    /// <summary>Für Tests: alle lebenden Tiere einer Art (Kennungen).</summary>
    public int[] AnimalsOfKindForTest(EntityKind kind)
    {
        int[] ids = [];
        RunOnTick(() => ids = [.. _entities.All.Where(e => !e.Removed && e.Kind == kind && e.Brain is not null).Select(e => e.Id)]);
        return ids;
    }

    /// <summary>Für Tests: Ziel (Spieler) und Flucht eines Tiers.</summary>
    public (int? Target, bool Fleeing)? AnimalMoodForTest(int entityId)
    {
        (int?, bool)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId) is { Brain: { } b }) result = (b.TargetPlayer, b.FleeTime > 0 || b.Beast.Act == Act.Flee);
        });
        return result;
    }
}
