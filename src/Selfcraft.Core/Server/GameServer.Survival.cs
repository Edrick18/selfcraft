using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Überleben: Lebenswerte, Tod, Essen, Pflücken, liegende Gegenstände und ihr Abgleich mit den Spielen.</summary>
public sealed partial class GameServer
{
    private const double Dt = 1.0 / TicksPerSecond;
    private const double EntityViewDistance = 64;
    private const double PickupDistance = 1.5;

    /// <summary>So viele Takte liegen mindestens zwischen zwei Klängen beim Aufsammeln: Wer durch einen Haufen läuft, hört einzelne Griffe und kein Rattern.</summary>
    private const int PickupSoundTicks = 3;

    private readonly EntityManager _entities = new();
    private Random _rng = new();

    /// <summary>Für Tests: derselbe Zufall in jedem Lauf.</summary>
    public void SeedForTest(int seed) => RunOnTick(() => _rng = new Random(seed));

    private Climate _climate = null!;

    /// <summary>Temperatur nach Ort und Zeit (auch für Probeläufe, die eine Gegend nach Klima suchen).</summary>
    public Climate Climate => _climate;

    private readonly Dictionary<(int, int), byte[]> _columnClimate = new();

    /// <summary>Grafik-Plan, Teil 4: Klima der Säulen eines Chunks (Jahresmittel, Regen an der Geländehöhe), einmal je Säule gerechnet.</summary>
    private byte[] ClimateOfColumn(int cx, int cz)
    {
        if (_columnClimate.TryGetValue((cx, cz), out var known)) return known;
        var gen = _world.Generator;
        var data = ColumnClimate.Build(cx, cz, _climate.MeanTemperature, (x, z) => gen.Rain(x, z, gen.SurfaceHeight(x, z)), gen.ForestFloor,
            gen.TreeTones(cx, cz), gen.TideCornersOf(cx, cz)); // Teil 29: mit Laubstreu, Teil 30: mit Ton je Baum
        _columnClimate[(cx, cz)] = data;
        return data;
    }
    private long _tickCount;

    /// <summary>Anzahl der Dinge in der Welt (liegende Gegenstände, Tiere, Monster). Für Tests und Anzeige.</summary>
    public int EntityCount { get; private set; }

    private void TickSurvival()
    {
        _tickCount++;
        _workTick++;
        var damage = new List<(float Amount, DamageCause Cause)>();
        TickRecords(); // GameServer.Record.cs
        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            if (s.Position.Y < VoidDepth && HurtPlayer(s, 1000, DamageCause.Fall) && s.Dead) continue; // hinter dem Weltrand (Content/Modes)

            // Tempo aus der Bewegung seit dem letzten Takt (waagerecht), etwas geglättet.
            var d = s.Position - s.LastTickPosition;
            s.LastTickPosition = s.Position;
            double speed = s.Boat is not null ? RowingPace(s) : s.Wagon is not null ? 0 : System.Math.Sqrt(d.X * d.X + d.Z * d.Z) / Dt / Footing.Boost(_world, s.Position); // im Boot zehrt nur das Rudern, auf Wegen geht es leichter
            s.Speed = s.Speed * 0.8 + System.Math.Min(speed, 20) * 0.2;
            var burden = BurdenOf(s);
            s.Aim.Tick(Dt, !s.Carried && Aiming.Moves(s.Speed), Aiming.Runs(s.Speed, WorldRules.WalkPace(_info.Settings) * (1 - burden.Walk)));

            s.TemperatureTimer -= Dt;
            if (s.TemperatureTimer <= 0)
            {
                s.TemperatureTimer = 1;
                var bp = s.Position.ToBlockPos();
                s.Temperature = (float)_climate.Temperature(bp.X, bp.Y, bp.Z, _calendar);
                UpdateWet(s); // GameServer.Wetness.cs
                UpdateFelt(s, bp);
                UpdateSmoke(s);
                PrickPlayer(s);
                if (s.Dead) continue;
            }

            Soak(s);
            var head = (s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0)).ToBlockPos();
            bool headInWater = Waters.Contains(_world, s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0));
            if (headInWater) DouseHeldTorch(s);
            bool buried = Falling.IsLoose(_world.GetBlock(head)); // verschüttet (GameServer.Falling.cs)

            // Im Schlaf läuft der Lebenstakt je Schritt der Zeit im Zeitraffer; der Schlafplatz bestimmt, wie wenig man zehrt
            double pace = !s.Carried ? s.Speed / WorldRules.WalkPace(_info.Settings) : s.Speed; // wer in einer flinken Welt geht, zehrt nicht wie im Rennen
            pace = GearPace(s, pace); // Ski und Kufen (Content/Travel)
            var vitalsInput = new VitalsInput(pace, headInWater, s.Temperature, s.Felt, s.NearHeat, HungerFactorOf(s), RecoveryOf(s), buried, s.InSmoke, _calendar.DaysPerSecond * 24, headInWater ? ArmorParts.BreathUse(s.Armor, _armorBook) : 1);
            bool asleep = s.SleepPos is not null;
            Tire(s);
            for (int step = LifeSteps(s); step > 0 && !s.Dead; step--)
            {
                damage.Clear();
                if (!Untouchable(s)) s.Vitals.Tick(Dt, vitalsInput, damage); // kreativ und beim Zuschauen: kein Hunger, keine Kälte, keine Atemnot
                else (s.Vitals.Satiety, s.Vitals.Drunk) = (Vitals.MaxSatiety, 0); // auch was Arbeit kostet, zählt nicht, und ein Rausch hält nicht an
                ApplyDamage(s, damage);
                if (asleep && s.SleepPos is not null) CheckSleeper(s);
                if (asleep && s.SleepPos is null) break; // aufgewacht: der Rest des Zeitraffers gilt nicht mehr
            }
            if (s.Dead) continue;
            TickSleepSound(s);
            if (s.EatCooldown > 0) s.EatCooldown -= Dt;
            if (s.AttackCooldown > 0) s.AttackCooldown -= Dt;

            s.StatsTimer -= Dt;
            if (s.StatsTimer <= 0) SendStats(s);
        }

        // Pflanzen wachsen und reifen.
        _world.RandomTicks(_rng, _options.RandomTicksPerChunk, PlantTick);

        _entities.TickItems(Dt, _world, _info.Settings.DroppedItemsSeconds);
        _entities.TickRemains(Dt, _world, 1 / _calendar.DaysPerSecond, _options.DecaySpeed);
        TickCarts();
        TickCreatures();
        TickShots();
        PickUpItems();
        if (_tickCount % 2 == 0 || AnyShotFlying()) SyncEntities();
        EntityCount = _entities.Count;
    }

    private Burden BurdenOf(PlayerSession s) => s.ArmorCost.Of(s.Armor, _armorBook);

    /// <summary>Wie viel man hier und so gerüstet zehrt: im Bett und auf dem Stuhl weniger, in schwerer Rüstung mehr.</summary>
    private double HungerFactorOf(PlayerSession s) => (s.SleepSpot?.Hunger ?? (s.Chair is null ? 1 : Furniture.SitHunger)) * (1 + BurdenOf(s).Hunger);

    /// <summary>Wie viel schneller Wunden hier heilen: Bett und Stuhl helfen.</summary>
    private double RecoveryOf(PlayerSession s) => s.SleepSpot?.Recovery ?? SeatOf(s)?.Recovery ?? 1;

    // ---------------- Leben und Tod ----------------

    private void ApplyDamage(PlayerSession s, List<(float Amount, DamageCause Cause)> damage, Blow blow = default)
    {
        if (damage.Count == 0) return;
        LogDamage(s, damage, blow); // Content/Modes
        foreach (var (amount, cause) in damage) s.Conn.Send(new PlayerHurtMsg(amount, (byte)cause));
        if (s.SleepPos is not null) WakePlayer(s, "Au! Du wachst auf.");
        if ((s.Chair is not null || s.FloorSeat is not null) && damage.Any(d => d.Cause is not (DamageCause.Hunger or DamageCause.Cold))) // wer getroffen wird, springt auf
        {
            LeaveFloor(s);
            StandUp(s, SitMsg.Anywhere, quiet: true);
        }
        SendStats(s);
        if (s.Vitals.IsDead) Die(s, damage[^1].Cause);
    }

    /// <summary>
    /// Verletzt einen Spieler. Ein Angriff (<see cref="DamageCause.Creature"/>) von <paramref name="from"/> trifft erst auf den Schild, dann auf die
    /// Rüstung an der getroffenen Stelle, je nach Schadensart und Schadensstufe (<paramref name="level"/>); <paramref name="shot"/>: Er kommt geflogen.
    /// Danach ist man kurz unverwundbar gegen Angriffe. In Vintage Story löst jeder Schaden das aus, auch Hunger und Feuer. Hier nicht: Gift, Ertrinken
    /// und Rauch kommen im Sekundentakt und höben sich sonst gegenseitig auf oder schützten vor dem nächsten Biss. Der Fall geht wie dort hindurch.
    /// <paramref name="who"/> und <paramref name="rival"/> nennt das Schadensprotokoll: das Tier oder den Mitspieler.
    /// Falsch: Der Angriff kam zu früh nach dem letzten und zählt nicht, auch nicht als Rückstoß.
    /// </summary>
    private bool HurtPlayer(PlayerSession s, float amount, DamageCause cause, Vec3d? from = null, DamageType type = DamageType.Slash, int level = 0, bool shot = false, bool bullet = false,
        string? who = null, PlayerSession? rival = null)
    {
        if (Untouchable(s) || cause == DamageCause.Creature && InCapsule(s)) return false; // an der Schlafkapsel beißt sich jedes Monster die Zähne aus
        var blow = new Blow(amount, rival?.Name ?? who ?? "", rival); // fürs Schadensprotokoll (Content/Modes)
        amount = ArmorParts.Special(s.Armor, _armorBook, cause, amount); // Schweißer- und Splitterschutz (Content/Epochs)
        if (cause is DamageCause.Creature or DamageCause.Player)
        {
            if (!bullet && HurtClock - s.HurtAt < Combat.GraceSeconds) return false; // wie beim Tier: eine Kugel prallt nicht ab
            if (from is { } attacker) amount = BlockWithShield(s, amount, attacker, shot);
            if (amount <= 0) { LogStopped(s, cause, blow); return true; } // ganz abgefangen: Die Rüstung bekommt nichts ab
            if (bullet) amount = ArmorParts.Bullet(s.Armor, _armorBook, amount); // Keramikplatten
            if (s.Armor.Any(a => !a.IsEmpty)) amount = Combat.Through(amount, level, StrikeArmor(s, type));
            if (amount < LogFrom) LogStopped(s, cause, blow);
            if (amount > Combat.GraceFrom) s.HurtAt = HurtClock;
        }
        var damage = new List<(float Amount, DamageCause Cause)>();
        s.Vitals.Hurt(amount, cause, damage);
        ApplyDamage(s, damage, blow);
        return true;
    }

    /// <summary>Für Tests: Statt zu würfeln, ob ein Schild den Angriff erwischt und welche Stelle er trifft, gilt überall diese Zahl (0 bis 1).</summary>
    public double? LuckForTest { get; set; }

    private double Luck() => LuckForTest ?? _rng.NextDouble();

    /// <summary>Ein Treffer geht auf eine Stelle: Gibt zurück, was die Rüstung dort aufhält, und nutzt sie ab.</summary>
    private Guard StrikeArmor(PlayerSession s, DamageType type)
    {
        var spot = ArmorParts.HitSpot(ArmorParts.HitZone(Luck()), Luck());
        var guard = ArmorRules.GuardAt(s.Armor, _armorBook, spot, type);
        WearParts(s, spot); // Rüstung aus Teilen: nur an der getroffenen Stelle (GameServer.ArmorStand.cs)
        for (int i = 0; i < s.Armor.Length; i++)
        {
            var a = s.Armor[i];
            if (a.IsEmpty || ArmorRules.ZoneOf(a.Id) is not null || ItemRegistry.Armor(a.Id) is null) continue;
            s.Armor[i] = WornBy(s, a);
        }
        SendInventory(s);
        return guard;
    }

    /// <summary>Der Schild, mit dem der Spieler gerade blockt, sonst null.</summary>
    private static ShieldInfo? BlockingShield(PlayerSession s) =>
        s.Dead || s.SleepPos is not null ? null
        : Shields.Blocking(s.Sneaking, s.OffHand.IsEmpty ? (ushort)0 : s.OffHand.Id,
            s.Inventory.SelectedStack.IsEmpty ? (ushort)0 : s.Inventory.SelectedStack.Id);

    /// <summary>
    /// Der Schild am Arm fängt Angriffe von vorn ab, erhoben fast immer, hängend selten (<see cref="Shields.Catches"/>). Jeder Angriff, den er
    /// deckt, nutzt ihn ab. Gibt zurück, was durchkommt.
    /// </summary>
    private float BlockWithShield(PlayerSession s, float amount, Vec3d attacker, bool shot)
    {
        if (amount <= 0 || s.Dead || s.SleepPos is not null
            || Shields.Carried(s.OffHand.IsEmpty ? (ushort)0 : s.OffHand.Id, s.Inventory.SelectedStack.IsEmpty ? (ushort)0 : s.Inventory.SelectedStack.Id) is not { } shield
            || !Shields.Covers(s.Yaw, s.Pitch, attacker - s.Position)) return amount;
        float caught = Shields.Catches(shield, BlockingShield(s) is not null, shot, Luck());
        s.OffHand = WornBy(s, s.OffHand);
        if (caught > 0) EmitSound(Sounds.Parried(shield), s.Position + new Vec3d(0, 1.2, 0));
        SendInventory(s);
        return System.Math.Max(0, amount - caught);
    }

    /// <summary>Für Tests und den Probelauf: ein Angriff wie von einem Tier, das an dieser Stelle steht.</summary>
    public void AttackPlayerForTest(string name, float amount, Vec3d from, DamageType type = DamageType.Slash, int level = 0, bool shot = false) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) HurtPlayer(s, amount, DamageCause.Creature, from, type, level, shot);
    });

    private void Die(PlayerSession s, DamageCause cause)
    {
        if (s.Dead || Untouchable(s)) return;
        s.Dead = true;
        s.Record.Died(cause);
        s.FallStartY = null;
        EmitSound(Sound.PlayerDeath, s.Position + new Vec3d(0, 1, 0));
        QuitSeat(s);
        CloseContainer(s);
        CloseTerminal(s);
        DieContent(s); // Inhaltspakete: was sie jetzt zurückgeben, fällt nach derselben Regel wie alles andere
        MarkDeath(s); // GameServer.Marks.cs
        string text = $"{s.Name} ist {Vitals.CauseText(cause)}.";
        Write(text);
        if (_info.Settings.PlayerLives > 0) s.Deaths++;
        s.DeathText = text;
        SendDeath(s);
        Broadcast(ChatKind.System, text);

        // Was man bei sich trug, fällt zu Boden (je nach Welteinstellung). Mit „Ausrüstung behalten“ bleibt die Rüstung an,
        // mit „alles behalten“ ebenso; sonst fällt sie mit.
        var at = s.Position + new Vec3d(0, 0.8, 0);
        var penalty = _info.Settings.DeathPenalty;
        var lost = new List<ItemStack>();
        if (penalty == DeathPenalty.KeepAll)
        {
            ReturnGrid(s);
            ReturnCursor(s);
        }
        else
        {
            lost.AddRange(s.Grid.Where(g => !g.IsEmpty));
            Array.Fill(s.Grid, ItemStack.Empty);
            if (!s.Cursor.IsEmpty) lost.Add(s.Cursor);
            s.Cursor = ItemStack.Empty;
            lost.AddRange(s.Inventory.TakeAll(penalty == DeathPenalty.KeepHotbar ? Inventory.HotbarSize : 0));
            if (penalty != DeathPenalty.KeepHotbar && !s.OffHand.IsEmpty)
            {
                lost.Add(s.OffHand);
                s.OffHand = ItemStack.Empty;
            }
            if (penalty != DeathPenalty.KeepEquipment)
            {
                lost.AddRange(s.Armor.Where(a => !a.IsEmpty));
                Array.Fill(s.Armor, ItemStack.Empty);
            }
        }
        foreach (var stack in lost) SpawnDroppedItem(at, stack, RandomToss(2.5), 2);
        SendInventory(s);
    }

    private void HandleRespawn(PlayerSession s)
    {
        if (!s.Dead || LivesLeft(s) == 0) return;
        s.Dead = false;
        s.Vitals.Respawn();
        s.Position = RespawnPoint(s);
        s.LastTickPosition = s.Position;
        s.SleepPos = null;
        s.SleepSpot = null;
        s.FallStartY = null;
        s.Conn.Send(new TeleportMsg(s.Position));
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch));
        SendStats(s);
    }

    private Vec3d SpawnPoint => new(_info.SpawnX + 0.5, _info.SpawnY, _info.SpawnZ + 0.5);

    /// <summary>Fallhöhe verfolgen: höchster Punkt in der Luft bis zur Landung. Wasser fängt ab.</summary>
    private void TrackFall(PlayerSession s)
    {
        if (NoFall(s)) return; // Kreativmodus (Content/Modes)
        ExploreTrackGlide(s); // der Gleitschirm bremst (Content/Explore)
        var p = s.Position;
        var feet = p.ToBlockPos();
        if (!_world.IsLoaded(feet.X, feet.Y, feet.Z)) return;
        bool inWater = Waters.IsWet(_world, feet) || Waters.IsWet(_world, feet.Offset(0, 1, 0));
        if (inWater || PlayerBody.TouchesLava(_world, p) || Ladders.At(_world, p, below: true) is not null || OnTrolley(s) || s.Car is not null || s.Balloon is not null) // Wasser, Lava, Leitern und Seilbahn fangen den Sturz ab
        {
            s.FallStartY = null;
            return;
        }
        bool grounded = PlayerBody.Collides(_world, p with { Y = p.Y - 0.06 }) || OnElevator(p);
        if (grounded)
        {
            if (s.FallStartY is { } top)
            {
                var damage = new List<(float Amount, DamageCause Cause)>();
                s.Vitals.Landed(top - p.Y, false, damage, ArmorParts.FallShare(s.Armor, _armorBook)); // Titan federt (Content/Late)
                ApplyDamage(s, damage);
            }
            s.FallStartY = null;
        }
        else if (s.FallStartY is null || p.Y > s.FallStartY)
        {
            s.FallStartY = p.Y;
        }
    }

    private void SendStats(PlayerSession s)
    {
        s.StatsTimer = 0.5;
        var v = s.Vitals;
        var now = new VitalsInput(0, false, s.Temperature, HungerFactor: HungerFactorOf(s), Recovery: RecoveryOf(s));
        var msg = new PlayerStatsMsg(v.Health, v.MaxHealth, v.Satiety, (float[])v.Nutrients.Clone(), v.Air, v.MaxAir, s.Temperature,
            v.BodyTemperature, (float)s.Felt, v.Drunk, v.RegenPool, v.Refreshed, (float)s.SmokeBottom, s.Outside, s.Inside, s.Place,
            (float)v.HealingModifier(now), (float)v.HungerModifier(now), v.Wetness, s.Loss, s.LossShare, v.Washed);
        s.Conn.Send(msg);
    }

    // ---------------- Essen, Pflücken, Wegwerfen ----------------

    private void HandleEat(PlayerSession s, byte slot)
    {
        if (s.Dead || slot >= Inventory.FirstContent || s.EatCooldown > 0) return; // nur was in der Hand liegt; die Nummern dahinter wandern mit den Taschen
        var stack = s.Inventory[slot];
        if (stack.IsEmpty || !ItemRegistry.Exists(stack.Id)) return;
        if (ItemRegistry.Get(stack.Id).Heal is { } heal) { HandleHeal(s, slot, stack, heal); return; }
        if (Wrapping.Is(stack.Id)) { EatWrapped(s, slot, stack); return; }
        if (Content.PreserveIds.IsFilled(stack.Id)) { EatPreserved(s, slot, stack); return; } // Paket Preserves
        if (!ItemRegistry.Get(stack.Id).IsFood) return;
        if (Cooking.IsBowlMeal(stack.Id)) { EatFromBowl(s, slot, stack); return; }
        if (EatPantry(s, slot, stack)) return; // Paket Pantry: Kaffee, Trinkschokolade, Salat
        if (IceCream.Is(stack.Id)) { EatIceCream(s, slot, stack); return; }
        var meal = Faded(stack, Cooking.NourishmentOf(stack)); // eine Mahlzeit bringt, was ihre Zutaten bringen
        var drink = Drinks.ByCup(stack.Id);
        var groups = drink is { NoNutrition: true } ? new float[meal.Groups.Length] : meal.Groups; // Gebranntes und Met nähren nicht
        s.Vitals.Eat(meal.Satiety, groups); // wie in Vintage Story auch satt
        if (stack.Id == ItemIds.Honeycomb) TasteHoney(s.Vitals, Honey.SortOf(stack)); // GameServer.Honey.cs
        TasteShrooms(s, stack); // GameServer.ShroomLore.cs
        s.EatCooldown = 0.8;
        s.Inventory.Take(slot, 1);
        EmitSound(drink is null ? Sound.Eat : Sound.Drink, s.Position + new Vec3d(0, 1.4, 0));
        if (drink is not null)
        {
            GiveOrDrop(s, Content.TinCups.Like(stack, new ItemStack(ItemIds.Cup, 1)), s.Position, send: false);
            s.Vitals.Drunk = System.Math.Min(1, s.Vitals.Drunk + drink.Alcohol);
        }
        SendInventory(s);
        SendStats(s);
    }

    /// <summary>Was am Verderben ist, bringt weniger (<see cref="Farming.Goodness"/>).</summary>
    private Cooking.Nourishment Faded(ItemStack food, Cooking.Nourishment full)
    {
        float good = Farming.Goodness(food, _calendar.TotalDays * Farming.MinutesPerDay, _info.Settings.FoodSpoilSpeed);
        return good >= 1 ? full : new(full.Satiety * good, [.. full.Groups.Select(g => g * good)]);
    }

    /// <summary>Ein Stück aus dem Wachstuch (<see cref="Wrapping"/>); nach dem letzten bleibt das Tuch in der Hand.</summary>
    private void EatWrapped(PlayerSession s, byte slot, ItemStack wrapped)
    {
        if (!Wrapping.CanEat(wrapped)) return;
        var meal = Faded(wrapped, Cooking.NourishmentOf(Wrapping.Inside(wrapped).WithCount(1)));
        s.Vitals.Eat(meal.Satiety, meal.Groups);
        TasteShrooms(s, Wrapping.Inside(wrapped));
        s.EatCooldown = 0.8;
        s.Inventory.SetSlot(slot, Wrapping.Less(wrapped));
        EmitSound(Sound.Eat, s.Position + new Vec3d(0, 1.4, 0));
        SendInventory(s);
        SendStats(s);
    }

    /// <summary>Aus der Schüssel, bis man satt ist: Der Rest bleibt darin, sonst ist es die leere Schüssel.</summary>
    private void EatFromBowl(PlayerSession s, byte slot, ItemStack bowl)
    {
        float room = Vitals.MaxSatiety - s.Vitals.Satiety;
        if (room < 1) return; // aus der Schüssel isst man nur, bis man satt ist
        float good = Farming.Goodness(bowl, _calendar.TotalDays * Farming.MinutesPerDay, _info.Settings.FoodSpoilSpeed);
        var (eaten, left) = Cooking.EatFrom(bowl, room / System.Math.Max(0.01f, good));
        eaten = Faded(bowl, eaten);
        s.Vitals.Eat(eaten.Satiety, eaten.Groups);
        if (Cooking.HasHoney(bowl) && Cooking.EatenOf(bowl) == 0) TasteHoney(s.Vitals, Cooking.HoneyIn(bowl));
        TasteShrooms(s, bowl, Cooking.ShareEaten(bowl, left));
        s.EatCooldown = 0.8;
        s.Inventory.Take(slot, 1);
        // Ein Rest bleibt in der Hand; eine leere Schüssel legt sich zu den anderen
        if (left.Id != ItemIds.Bowl && s.Inventory[slot].IsEmpty) s.Inventory.SlotRef(slot) = left;
        else GiveOrDrop(s, left, s.Position, send: false);
        EmitSound(Sound.Eat, s.Position + new Vec3d(0, 1.4, 0));
        SendInventory(s);
        SendStats(s);
    }

    private void HandleUse(PlayerSession s, BlockPos pos, bool sneak = false)
    {
        if (s.Dead || !InReachUse(s, pos) || KeptOffClaims(s, pos, () => HandleUse(s, pos, sneak))) return; // Content/Protection
        ushort id = _world.GetBlock(pos);
        if (!ClaimAllows(s, pos, Content.ClaimRight.All)) UseOnly(s, pos, id, sneak); // fremdes Land: nur benutzen (Content/Protection)
        else if (ProtectionUse(s.Id, pos, id, sneak)) { } // Lot und Winkel, Vorhängeschloss: vor allem, was der Block selbst täte
        else if (UseBag(s, pos, id, sneak)) { } // Tasche hinstellen, öffnen, aufnehmen (GameServer.Bags.cs)
        else if (UseCrowbar(s, pos, id)) { } // Brechstange: Stützbalken abnehmen (GameServer.Crowbar.cs)
        else if (UseClutter(s, pos, id)) { } // Ruinen-Zierat mit Pechleim wiederherstellen (GameServer.Clutter.cs)
        else if (!sneak && BlockRegistry.IsLoose(id)) PickUpLoose(s, pos, id);
        else if (UseContent(s, pos, id, sneak)) { } // Inhaltspakete (GameServer.Content.cs)
        else if (ArmorStands.Is(id)) UseArmorStand(s, pos, id); // Rüstungs-Baukasten: vor allem, was mit dem Ding in der Hand sonst geschähe
        else if (UseLadder(s, pos, id)) { } // Leiter mit Leiter verlängern
        else if (UseConstruct(s, pos, id)) { } // Konstruktionsblock: das Kabel mit leerer Hand herausnehmen
        else if (UseHolder(s, pos, id)) { } // Fackelhalter (vor allem anderen: mit anderen Dingen in der Hand geschieht dort nichts)
        else if (UseChandelier(s, pos, id)) { } // Radleuchter: Kerzen einstecken
        else if (!sneak && LineLantern(s, pos, id)) { } // Laterne mit Silber, Gold oder Elektrum auslegen
        else if (UseQuench(s, pos, id)) { } // Heißes in Wasser tauchen (GameServer.Quench.cs), nur mit einem heißen Stück in der Hand
        else if (UseModern(s, pos, id, sneak)) { } // Moderne (GameServer.Modern.cs)
        else if (UseIceVessel(s, pos, id, sneak)) { } // Fass und Eimer mit Eis (GameServer.IceVessels.cs)
        else if (UseOverheadWire(s, pos)) { } // Freileitung von Mast zu Mast
        else if (UseBandLink(s, pos, id)) { } // Förderband als Bahn: der Bandverbinder
        else if (UseBoard(s, pos, id)) { } // Koch-Plan, Schritt 3 (vor dem Eimer: auf dem Brett zählt nur das Brett)
        else if (UseBees(s, pos, id)) { } // Getränke, Teil 5: der Bienenkorb sagt, wie es um das Volk steht
        else if (UseBedroll(s, pos, id)) { } // Schlafen: Schlafsack
        else if (FillOilLamp(s, pos, id)) { } // Stoffe aus der Natur: leere Öllampe am Leinöl füllen (vor der Presse, die sonst ablehnt)
        else if (UsePress(s, pos, id, sneak)) { } // Getränke: Obstpresse (vor dem Eimer: er kommt darunter)
        else if (UseStill(s, pos, id)) { } // Teil 4: Destille (vor dem Eimer: er gießt in Kessel oder Kühlfass)
        else if (UseSaltPan(s, pos, id)) { } // Vorrat: Siedepfanne (vor dem Eimer: er gießt Meerwasser hinein)
        else if (UseCup(s, pos, id)) { } // Getränke: Becher am Fass füllen
        else if (UseWaterOnBlaze(s, pos)) { } // übergreifendes Feuer löschen
        else if (UseShroomFarm(s, pos, id, sneak)) { } // Pilzzucht (GameServer.ShroomFarm.cs), vor dem Eimer: Er wässert
        else if (UseBucket(s, pos, id)) { } // Vintage-Treue 7, Teil 4b
        else if (UseTongs(s, pos, id)) { } // Amboss-Umbau, Teil B
        else if (UsePlanting(s, pos, id, sneak)) { }
        else if (UseDaub(s, pos, id)) { }
        else if (UseFire(s, pos, id, sneak)) { }
        else if (UseRotor(s, pos, id)) { }
        else if (id == BlockIds.BerryBushRipe)
        {
            _world.SetByPlayer(pos, BlockIds.BerryBush);
            BroadcastBlock(pos, BlockIds.BerryBush);
            EmitSound(Sound.Pluck, pos.Center);
            s.Record.Harvested++;
            GiveOrDrop(s, ItemIds.Berries, Picked(pos, _rng.Next(2, 5)), pos.Center);
        }
        else if (id == BlockIds.GrapeVineRipe)
        {
            _world.SetByPlayer(pos, BlockIds.GrapeVine);
            BroadcastBlock(pos, BlockIds.GrapeVine);
            EmitSound(Sound.Pluck, pos.Center, 1, 0.92f);
            s.Record.Harvested++;
            GiveOrDrop(s, ItemIds.Grapes, Picked(pos, _rng.Next(3, 7)), pos.Center);
        }
        else if (UseWildStuff(s, pos, id)) { } // Harz absammeln (GameServer.Stuffs.cs)
        else if (!(sneak && s.UseMany) && UseWork(s, pos, id)) { } // mit Umschalt und Strg wird aus Steinen und Ton ein Haufen
        else if (UseAnvil(s, pos, id, sneak)) { }
        else if (UseTripHammer(s, pos, id)) { } // Amboss-Umbau, Teil E
        else if (UseCasting(s, pos, id)) { }
        else if (UseHatch(s, pos, id)) { }
        else if (UseCoffin(s, pos, id)) { } // Zementationsofen (GameServer.Coffin.cs)
        else if (UseKilnHatch(s, pos, id)) { } // Bienenkorbofen (Content/Ores/GameServer.Kiln.cs)
        else if (sneak && UseKilnDoorStatus(s, pos, id)) { }
        else if (s.Inventory.SelectedStack.Id == ItemIds.Cart) PlaceCart(s, pos);
        else if (Doors.IsDoor(id)) UseDoor(s, pos, id);
        else if (Gates.Is(id)) UseGate(s, pos, id);
        else if (BigGates.Is(id)) UseBigGate(s, pos);
        else if (id is BlockIds.Lever or BlockIds.LeverOn) UseLever(s, pos, id);
        else if (Electrics.PartOf(id) == ElectricPart.Switch) TogglePowerSwitch(pos, id);
        else if (PowerNet.IsBrake(id)) ToggleBrake(pos, id);
        else if (PowerNet.IsClutch(id)) ToggleClutch(pos, id);
        else if (UseFarming(s, pos, id)) { }
        else if (UseBucketOnGround(s, pos, id, sneak)) { } // Eimer hinstellen oder auskippen: erst, wenn er sonst nichts zu tun hat
        else if (UseLayDown(s, pos, id, sneak)) { } // hinlegen, was in der Hand ist (GameServer.GroundPiles.cs), ebenso
        else if (BlockRegistry.TerminalTier(id) > 0) OpenTerminal(s, pos);
        else if (ContainerRules.KindOf(id) != ContainerKind.None) UseContainer(s, pos);
    }

    /// <summary>Lose Steine, Stöcke, Feuerstein und Erzbrocken hebt der Rechtsklick auf (Vintage Story: RightClickPickup).</summary>
    private void PickUpLoose(PlayerSession s, BlockPos pos, ushort id)
    {
        var found = BlockDrops.Roll(id, null, _rng);
        TakeBlock(pos, id, null, gives: false);
        EmitSound(Sound.Pluck, pos.Center);
        foreach (var stack in found) GiveOrDrop(s, stack, pos.Center, send: false);
        SendInventory(s);
        DropStanding(pos, id);
    }

    private void HandleDrop(PlayerSession s, DropItemMsg m)
    {
        if (s.Dead || m.Slot >= s.Inventory.Size) return;
        if (IsStale(s, m.Slot, m.Layout)) { SendInventory(s); return; }
        var stack = s.Inventory.Take(m.Slot, m.WholeStack ? int.MaxValue : 1);
        if (stack.IsEmpty) return;
        Toss(s, stack); // GameServer.Mouse.cs
        SendInventory(s);
    }

    /// <summary>
    /// Ein Stück aus der Hand wird zu <paramref name="result"/> (Eimer füllen, Melken …). Vom Stapel bleiben die übrigen in der Hand,
    /// das Neue kommt ins Inventar oder fällt zu Boden. Schickt das Inventar nicht selbst.
    /// </summary>
    private void SwapOneHeld(PlayerSession s, ItemStack result)
    {
        var held = s.Inventory.SelectedStack;
        if (held.Count > 1)
        {
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
            GiveOrDrop(s, result, s.Position + new Vec3d(0, 1, 0), send: false);
        }
        else s.Inventory.SetSlot(s.Inventory.Selected, result);
    }

    /// <summary>Ins Inventar legen; was nicht passt, fällt an <paramref name="at"/> zu Boden.</summary>
    private void GiveOrDrop(PlayerSession s, ushort id, int count, Vec3d at) => GiveOrDrop(s, new ItemStack(id, count), at);

    private void GiveOrDrop(PlayerSession s, ItemStack stack, Vec3d at, bool send = true)
    {
        int rest = s.Inventory.Add(stack);
        if (send) SendInventory(s);
        if (rest > 0) SpawnDroppedItem(at, stack.WithCount(rest), RandomToss(1.5), 0.5);
    }

    /// <summary>Was ein abgebauter Block hergibt: fällt aus der Mitte des Blocks, leicht gestreut.</summary>
    private void DropFromBlock(BlockPos pos, ItemStack stack)
    {
        var vel = new Vec3d((_rng.NextDouble() - 0.5) * 1.2, 2.5, (_rng.NextDouble() - 0.5) * 1.2);
        SpawnDroppedItem(pos.Center - new Vec3d(0, 0.25, 0), WithTraits(pos, stack), vel, 0.3);
    }

    private void SpawnDroppedItem(Vec3d at, ItemStack stack, Vec3d velocity, double pickupDelay)
    {
        if (_quietBuild) return; // Bauwerkzeuge räumen Bereiche, ohne dass etwas herunterfällt (Content/Modes/BuildTools)
        while (stack.Count > 0)
        {
            int n = System.Math.Min(stack.Count, ItemRegistry.MaxStack(stack.Id));
            _entities.SpawnItem(at, stack with { Count = n }, velocity, pickupDelay);
            stack = stack with { Count = stack.Count - n };
        }
    }

    private Vec3d RandomToss(double strength) =>
        new((_rng.NextDouble() - 0.5) * strength, 2 + _rng.NextDouble() * 2, (_rng.NextDouble() - 0.5) * strength);

    private void PickUpItems()
    {
        foreach (var s in _players.Values)
        {
            if (s.Dead || Spectating(s)) continue;
            bool changed = false;
            foreach (var e in _entities.All.ToList())
            {
                // liegende Gegenstände und steckende Pfeile und Speere
                if (e.Kind != EntityKind.Item && e.Shot is not { Stuck: true } || e.Removed || e.PickupDelay > 0) continue;
                // Aufsammeln in einem Bereich um den Körper: etwas breiter als der Spieler, von knapp unter den Füßen bis über den Kopf.
                var d = e.Body.Position - s.Position;
                if (d.X * d.X + d.Z * d.Z > PickupDistance * PickupDistance || d.Y < -0.7 || d.Y > 2.3) continue;
                var left = TopUpOffHand(s, e.Item);
                int rest = left.IsEmpty || Bags.IsFilled(left) && s.Inventory.TryEquip(left) ? 0 : s.Inventory.Add(left); // eine volle Tasche nur in einen freien Taschenplatz
                if (rest == e.Item.Count) continue;
                if (!changed && _tickCount - s.PickupHeard >= PickupSoundTicks)
                {
                    s.PickupHeard = _tickCount;
                    EmitSound(Sound.Pickup, s.Position + new Vec3d(0, 0.8, 0), only: s);
                }
                changed = true;
                if (rest == 0) _entities.Remove(e);
                else e.Item = e.Item with { Count = rest };
            }
            if (changed) SendInventory(s);
        }
    }

    /// <summary>Was zum Stapel in der Nebenhand passt, füllt ihn zuerst; zurück kommt der Rest für das Gepäck.</summary>
    private static ItemStack TopUpOffHand(PlayerSession s, ItemStack item)
    {
        if (s.OffHand.IsEmpty || !s.OffHand.SameKind(item)) return item;
        int n = System.Math.Min(item.Count, ItemRegistry.MaxStack(item.Id) - s.OffHand.Count);
        if (n <= 0) return item;
        s.OffHand = s.OffHand.WithCount(s.OffHand.Count + n) with { Data = Farming.MergedData(s.OffHand, item.WithCount(n)) };
        return item.WithCount(item.Count - n);
    }

    // ---------------- Pflanzen ----------------

    private void PlantTick(BlockPos pos, ushort id)
    {
        double temp = _climate.Temperature(pos.X, pos.Y, pos.Z, _calendar);
        int month = _calendar.Month; // 0 = Januar
        if (Farming.CropOf(id) is { } crop) CropTick(pos, id, crop, temp);
        else if (Blazes.Is(id)) { if (!_blazes.ContainsKey(pos)) PutOutBlaze(pos); } // vergessene Flamme, etwa nach einem Absturz
        // Samen keimt, Setzling wächst, Fackel brennt ab, Gras wächst nach: nach Zeitgeber (Spielstunden), hier nur nachträglich anlegen
        else if (TreeSeeds.IsSapling(id) || TreeSeeds.IsSeedling(id) || id == BlockIds.TallGrassCut || Lamps.TorchState(id) == BlockIds.Torch) EnsureBlockTimer(pos, id);
        else if (Meadow.IsFreshBundle(id)) EnsureBlockTimer(pos, id); // aufgehängte Kräuter
        else if (WildStuffs.Regrows(id)) EnsureBlockTimer(pos, id); // abgesammeltes Harz, geschnittener Rohrkolben
        else if (Content.FloraIds.Grows(id) || Content.FloraIds.IsWildVine(id)) FloraTick(pos, id); // Paket Flora
        else if (id == BlockIds.BerryBush)
        {
            // Reift von Mai bis September bei milder Wärme.
            if (month >= 4 && month <= 8 && temp is >= 10 and <= 32 && _rng.NextDouble() < 0.1)
                SetPlant(pos, BlockIds.BerryBushRipe);
        }
        else if (id == BlockIds.BerryBushRipe)
        {
            // Frost verdirbt die Beeren.
            if (temp < -2 && _rng.NextDouble() < 0.2) SetPlant(pos, BlockIds.BerryBush);
        }
        else if (id == BlockIds.GrapeVine)
        {
            // Getränke: Trauben reifen von Juni bis Oktober bei milder Wärme (vorläufig).
            if (month >= 5 && month <= 9 && temp is >= 10 and <= 32 && _rng.NextDouble() < 0.1)
                SetPlant(pos, BlockIds.GrapeVineRipe);
        }
        else if (id == BlockIds.GrapeVineRipe)
        {
            if (temp < -2 && _rng.NextDouble() < 0.2) SetPlant(pos, BlockIds.GrapeVine);
        }
    }

    private void SetPlant(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    // ---------------- Dinge an die Spiele melden ----------------

    private void SyncEntities()
    {
        // Im Zeitraffer eilen Stücke in einem Takt über ein ganzes Band: Von losen Gegenständen genügt ein Bild je Sekunde
        bool items = _worked == 1 || _tickCount % TicksPerSecond == 0;
        var removed = _entities.TakeRemoved();
        var moved = new List<EntityMove>();
        foreach (var e in _entities.All)
        {
            if (e.Kind == EntityKind.Item && !items || !SyncsNow(e)) continue;
            if (e.Boat is null && e.Wagon is not { Car.Train: not null } && ((e.Body.Position - e.SentPosition).Length > 0.01 || System.Math.Abs(e.Yaw - e.SentYaw) > 0.01f)) // Boote meldet ShowBoat, Züge ShowTrain
                moved.Add(new EntityMove(e.Id, e.Body.Position, e.Yaw));
        }

        foreach (var s in _players.Values)
        {
            foreach (int id in removed)
                if (s.KnownEntities.Remove(id)) s.Conn.Send(new EntityRemoveMsg(id));

            foreach (var e in _entities.All)
            {
                if (e.Kind == EntityKind.Item && !items) continue;
                double dx = e.Body.Position.X - s.Position.X, dz = e.Body.Position.Z - s.Position.Z;
                bool near = dx * dx + dz * dz <= EntityViewDistance * EntityViewDistance;
                if (near && s.KnownEntities.Add(e.Id))
                {
                    s.Conn.Send(SpawnMsgOf(e));
                    if (e.Boat is not null) s.Conn.Send(BoatStateOf(e));
                    if (e.Boat is { Fit.Items.Length: > 0 }) s.Conn.Send(FitOf(e)); // Content/Animals
                    IntroducePet(s, e);
                    if (e.Wagon is not null) IntroduceWagon(s, e);
                    if (e.Harnessed) s.Conn.Send(HarnessOf(e));
                    if (e.BehindAnimal is not null || e.Gear is { Down: true }) s.Conn.Send(GearOf(e));
                    if (e.Gear is { Load.IsEmpty: false }) s.Conn.Send(LoadOf(e));
                }
                else if (!near && s.KnownEntities.Remove(e.Id))
                {
                    s.Conn.Send(new EntityRemoveMsg(e.Id));
                }
                // Gleiche Stücke sind zusammengerückt, oder jemand hat einen Teil genommen: der Stapel sieht jetzt anders aus
                else if (near && (e.Kind == EntityKind.Item && e.SentCount != e.Item.Count || Lies(e) && e.SentLook != HeldLook.Extra(e.Item))) // oder es glüht nicht mehr so hell
                {
                    s.Conn.Send(SpawnMsgOf(e));
                }
            }

            if (moved.Count > 0)
            {
                var mine = moved.Where(m => s.KnownEntities.Contains(m.Id)).ToArray();
                if (mine.Length > 0) s.Conn.Send(new EntityMovesMsg(mine));
            }
        }

        foreach (var e in _entities.All)
        {
            if (e.Kind == EntityKind.Item && !items || !SyncsNow(e)) continue;
            e.SentPosition = e.Body.Position;
            e.SentYaw = e.Yaw;
            e.SentCount = e.Item.Count;
            e.SentLook = HeldLook.Extra(e.Item);
        }
    }

    /// <summary>Ferne Fische (<see cref="FishMind.Every"/>) werden seltener gemeldet, nicht alle im selben Takt; dazwischen gleitet ihr Bild weiter.</summary>
    private bool SyncsNow(ServerEntity e) => e.Fish is not { Mind.Every: > 1 and var every } || ((_tickCount >> 1) + e.Id) % every == 0;

    /// <summary>
    /// Wie ein Ding den Spielen gemeldet wird. Gegenstände: Kennung und Anzahl. Kadaver und Knochen: Tierart im
    /// Gegenstandsfeld. Tiere, Kadaver und Knochen: Ernährungszustand (und „ausgenommen“) im Anzahlfeld, Rasse und Stimmung im Feld für das Aussehen.
    /// </summary>
    private EntitySpawnMsg SpawnMsgOf(ServerEntity e)
    {
        if (e.Kind == EntityKind.Item) return new(e.Id, e.Kind, e.Body.Position, e.Yaw, e.Item.Id, (ushort)e.Item.Count, HeldLook.Extra(e.Item));
        if (e.Shot is { } shot) return new(e.Id, e.Kind, e.Body.Position, e.Yaw, e.Item.Id, Hunting.PackPitch(shot.Pitch), HeldLook.Extra(e.Item));
        if (e.Boat is { } boat) return new(e.Id, e.Kind, e.Body.Position, e.Yaw, (ushort)boat.Def.Kind, 0); // Bauschritt und Insassen: BoatStateMsg
        if (e.Fish is { } fish) return new(e.Id, e.Kind, e.Body.Position, e.Yaw, (ushort)fish.Def.Kind, (ushort)System.Math.Round(fish.Size * 100));
        if (e.Bobber is { } bobber) return new(e.Id, e.Kind, e.Body.Position, e.Yaw, bobber.Rod.Item, bobber.Look);
        if (e.Fall is { } fall) return new(e.Id, e.Kind, e.Body.Position, e.Yaw, fall.Block, (ushort)(fall.Body.Moving ? 0 : 2 + fall.Body.Side)); // 0: fällt schon, 1: gerade hinunter, ab 2: seine Seite
        ushort species = Remains.Is(e.Kind) ? (ushort)e.Species : Figures.AnimalFigures.Variants(e.Kind) > 1 ? e.Brain?.Variant ?? 0 : (ushort)0;
        return new(e.Id, e.Kind, e.Body.Position, e.Yaw, species, Remains.Pack(e.Nutrition, e.Loot is not null, Remains.Is(e.Kind) ? e.Variant : (byte)0),
            BeastLook.Pack(e.Breed, e.Brain?.Beast.Mood ?? Mood.Calm) | Content.Animals.BeastMarks.Pack(MarksOf(e)));
    }

    /// <summary>Ein Ding neu melden, wenn sich etwas Sichtbares geändert hat (ausgenommen, Ernährungszustand).</summary>
    private void ResendEntity(ServerEntity e)
    {
        var msg = SpawnMsgOf(e);
        foreach (var s in _players.Values)
            if (s.KnownEntities.Contains(e.Id)) s.Conn.Send(msg);
    }

    private void SendToKnowing(int entityId, IMessage msg)
    {
        foreach (var s in _players.Values)
            if (s.KnownEntities.Contains(entityId)) s.Conn.Send(msg);
    }
}
