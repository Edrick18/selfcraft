using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Jungsteinzeit wie in Vintage Story: Ackerbau (hacken, säen, wachsen nach Zeit, Feuchte, Nährstoff und Temperatur, ernten),
/// Hühner (Trog, Legenest, Hahn, Küken) und das Verderben von Essen (nach Temperatur, im Vorratsgefäß und im Keller langsamer).
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Ackerbau ----------------

    /// <summary>Rechtsklick mit Hacke, Saatgut oder einem Mittel für den Acker. Gibt true zurück, wenn etwas geschah.</summary>
    private bool UseFarming(PlayerSession s, BlockPos pos, ushort id)
    {
        if (UseNutrientItem(s, pos, id)) return true;
        var held = s.Inventory.SelectedStack;
        var above = pos.Offset(0, 1, 0);
        ushort aboveId = _world.GetBlock(above);

        if (ItemRegistry.Tool(held.Id) is { Kind: ToolKind.Hoe } hoe && Tillable(pos))
        {
            Till(s, pos);
            EmitSound(Sound.HoeTill, above.Center);
            if (hoe.Form == ToolForm.Karst) // Werkzeug-Varianten: links und rechts gleich mit
                foreach (var p in Beside(s, pos))
                    if (ItemRegistry.Tool(s.Inventory.SelectedStack.Id)?.Form == ToolForm.Karst && Tillable(p)) Till(s, p);
            return true;
        }
        if (Farming.PlantedBy(held.Id) is { } crop && Soil.IsFarmland(id) && (aboveId == BlockIds.Air || aboveId == BlockIds.DeadCrop))
        {
            s.Inventory.TakeOne(s.Inventory.Selected);
            SetPlant(above, crop.FirstStage);
            EmitSound(Sound.Strew, above.Center);
            SoilSown(pos);
            SendInventory(s);
            return true;
        }
        return false;
    }

    /// <summary>Gras, Erde oder ein Boden der Klimazonen mit Platz darüber, den man zu Acker lockern kann; nicht der Grund eines Gewässers, auch nicht unter Wasserpflanzen.</summary>
    private bool Tillable(BlockPos pos) => Soil.CanTill(_world.GetBlock(pos)) && BlockRegistry.IsFreeOnLand(_world.GetBlock(pos.Offset(0, 1, 0)));

    private void Till(PlayerSession s, BlockPos pos)
    {
        TurnSoil(pos);
        WearSelected(s);
    }

    /// <summary>Aus dem Boden wird Acker, mit der Hacke oder unter dem Pflug (GameServer.Draft.Plow.cs).</summary>
    private void TurnSoil(BlockPos pos)
    {
        var above = pos.Offset(0, 1, 0);
        if (_world.GetBlock(above) != BlockIds.Air) SetPlant(above, BlockIds.Air); // hohes Gras oder Heidekraut weg
        ushort farmland = Soil.Farmland(Soil.GroundTier(_world.GetBlock(pos))); // Fruchtbarkeit bleibt
        SetPlant(pos, farmland);
        _soil.Remove(pos);
        SetSoil(pos, Nutrients.Fresh(farmland));
    }

    /// <summary>Die Blöcke links und rechts, quer zur Blickrichtung (Karst, Breitschaufel).</summary>
    private static IEnumerable<BlockPos> Beside(PlayerSession s, BlockPos pos)
    {
        var (fx, fz) = Facings.Dir(Doors.FacingFromYaw(s.Yaw));
        yield return new BlockPos(pos.X + fz, pos.Y, pos.Z - fx);
        yield return new BlockPos(pos.X - fz, pos.Y, pos.Z + fx);
    }

    /// <summary>
    /// Zufallstakt einer Feldfrucht. Auf dem Acker wächst sie nach Zeit (<see cref="SoilStep"/>); hier wird nur ihr Acker angelegt,
    /// falls er noch keinen Eintrag hat. Wilde Pflanzen wachsen wie in Vintage Story mit 5 % je Takt, wenn es nicht friert.
    /// </summary>
    private void CropTick(BlockPos pos, ushort id, CropDef crop, double temp)
    {
        var soil = pos.Offset(0, -1, 0);
        ushort soilId = _world.GetBlock(soil);
        if (Soil.IsFarmland(soilId))
        {
            SoilStateAt(soil, soilId);
            return;
        }
        if (id == crop.RipeStage || !Farming.CanGrow(crop, temp) || _rng.NextDouble() >= Farming.WildGrowthChance) return;
        SetPlant(pos, (ushort)(id + 1));
    }

    // ---------------- Tiere ----------------

    private void HandleUseEntity(PlayerSession s, int entityId, bool shift)
    {
        if (s.Dead) return;
        var e = _entities.Get(entityId);
        if (e is { Removed: false } and ({ Kind: EntityKind.Cart } or { Boat: not null } or { Wagon: not null })
            && !WithHim(s, e) && !MayHandle(s, e.Body.Position, Content.ClaimRight.Use)) return; // fremdes Land (Content/Protection)
        if (e is { Kind: EntityKind.Cart, Removed: false } cart)
        {
            UseCart(s, cart, shift);
            return;
        }
        if (e is { Boat: not null, Removed: false })
        {
            UseBoat(s, e, shift);
            return;
        }
        if (e is { Wagon: not null, Removed: false })
        {
            UseWagon(s, e, shift);
            return;
        }
        if (e is { Removed: false } r && Remains.Is(r.Kind))
        {
            UseRemains(s, r);
            return;
        }
        if (e?.Def is not { } def || e.Brain is not { } b || e.Removed) return;
        if ((e.Body.Position - s.Position).Length > PlayerAttackReach + 1) return;
        if (!WithHim(s, e) && !MayHandle(s, e.Body.Position, Content.ClaimRight.Use)) return; // Tiere auf fremdem Land führt niemand weg
        if (b.Sleep > 0) { RopeCreature(s, e, def, b); return; } // Betäubungsgewehr: ans Seil nehmen
        if (Pets.IsOurs(def.Kind)) { UsePet(s, e, def, b, shift); return; } // Hund und Katze (Content/Animals/Pets)
        if (UseHalter(s, e, def, b, shift)) return; // Halfter anlegen, führen, abnehmen (GameServer.Draft.cs)
        if (s.Inventory.SelectedStack.IsEmpty) Pet(e, def, b); // streicheln (Content/Animals), dabei sieht man es sich an
        if (Livestock.Of(def.Kind) is { } stock)
        {
            DescribeLivestock(s, e, stock, b);
            return;
        }
        if (def.Kind != EntityKind.Chicken) return;
        // Vintage Story: Hühner fressen nicht aus der Hand, sondern aus dem Futtertrog oder Körner vom Boden.
        string state = $"{Breeds.Name(e.Kind, e.Breed, b.Variant)}, Generation {b.Generation}, {Remains.NutritionName(e.Nutrition)}";
        if (Chickens.IsAdult(b.Variant) && !Chickens.IsMale(b.Variant))
            state += Content.Animals.Fodder.LayRest(e.Nutrition) is null ? ", zu schwach zum Legen" : TooColdToLay(e) ? ", friert und legt nicht" : b.Portions >= Chickens.PortionsToLay ? ", satt genug zum Legen" : ", hungrig";
        if (WastesAway(e, b)) state += ", magert ab";
        s.Conn.Send(new ChatMsg(ChatKind.Reply, state + "."));
    }

    // ---------------- Kadaver ----------------

    /// <summary>Ernährungszustand setzen; ändert sich die Stufe (mager, gut genährt …), sehen die Spiele es neu.</summary>
    private void SetNutrition(ServerEntity e, double value)
    {
        int before = Remains.NutritionClass(e.Nutrition);
        e.Nutrition = (float)System.Math.Clamp(value, 0, 1);
        if (Remains.NutritionClass(e.Nutrition) != before) ResendEntity(e);
    }

    /// <summary>
    /// Rechtsklick (kurz) auf Knochen: aufsammeln. Auf einen ausgenommenen Kadaver: Ausbeute-Fenster wieder öffnen.
    /// Auf einen noch nicht ausgenommenen: Hinweis, ausgenommen wird durch Halten (<see cref="HandleButcher"/>).
    /// </summary>
    private void UseRemains(PlayerSession s, ServerEntity e)
    {
        if ((e.Body.Position - s.Position).Length > PlayerAttackReach + 1.5) return;
        if (e.Kind == EntityKind.Bones)
        {
            _entities.Remove(e);
            int bones = Remains.BoneCount(e.Species);
            if (bones > 0) GiveOrDrop(s, ItemIds.Bone, bones, e.Body.Position + new Vec3d(0, 0.3, 0));
            return;
        }
        if (e.Loot is not null)
        {
            OpenLoot(s, e);
            return;
        }
        if (!Remains.CanButcher(s.Inventory.SelectedStack.Id)) // mit Messer: die Taste halten (HandleButcher)
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Zum Ausnehmen brauchst du ein Messer."));
    }

    /// <summary>
    /// Ausnehmen durch Halten: Beim Drücken merkt sich der Server Ziel und Zeit, beim Fertigmelden prüft er, ob lange genug
    /// gehalten wurde (je nach Tier 1,5 bis 5 Sekunden). Dann wird die Ausbeute gewürfelt (nach dem Ernährungszustand)
    /// und das Fenster geht auf.
    /// </summary>
    private void HandleButcher(PlayerSession s, int entityId, bool finish)
    {
        if (s.Dead) return;
        var e = _entities.Get(entityId);
        if (e is { Kind: EntityKind.Sheep, Def: not null, Brain: { } wool, Removed: false } && Content.ToolItems.IsShears(s.Inventory.SelectedStack.Id))
        {
            HandleShear(s, e, Livestock.Of(EntityKind.Sheep)!, wool, finish); // Content/Wool
            return;
        }
        if (e is { Def: { } living, Brain: { } lb, Removed: false } && Livestock.Of(living.Kind) is { Milkable: true } milkable)
        {
            HandleMilk(s, e, milkable, lb, finish); // Vintage-Treue 8, Teil 2: Melken durch Halten wie das Ausnehmen
            return;
        }
        if (e is not { Kind: EntityKind.Carcass, Removed: false } || e.Loot is not null) return;
        if ((e.Body.Position - s.Position).Length > PlayerAttackReach + 1.5) return;
        if (!Remains.CanButcher(s.Inventory.SelectedStack.Id))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Zum Ausnehmen brauchst du ein Messer."));
            return;
        }
        double now = (double)_tickCount / TicksPerSecond;
        if (!finish)
        {
            s.ButcherTarget = entityId;
            s.ButcherStart = now;
            return;
        }
        // Etwas Spielraum für die Laufzeit der Nachrichten
        if (s.ButcherTarget != entityId || now - s.ButcherStart < Remains.ButcherSeconds(e.Species) - 0.3) return;
        s.ButcherTarget = -1;

        var loot = new BlockContainer(default, ContainerKind.Carcass);
        if (Creatures.TryGet(e.Species) is not null)
        {
            var drops = Remains.Loot(Breeds.Def(e.Species, e.Breed), e.Variant, e.Nutrition, _rng, e.Eaten, e.Breed, e.Care.Antlers ?? Content.Animals.AntlerGrowth.Full);
            // im Schleichen ausgenommen: Kopf oder Balg als Trophäe (Content/Herdbook)
            if (s.Sneaking && Content.Herdbook.Trophies.Taken(drops, e.Species, e.Breed, e.Variant, e.Eaten, e.Care.Antlers ?? Content.Animals.AntlerGrowth.Full) is { } trophy) drops = trophy;
            var knife = ItemRegistry.Tool(s.Inventory.SelectedStack.Id); // Werkzeug-Varianten: das Hackmesser holt mehr heraus
            for (int i = 0; i < drops.Count && i < loot.Slots.Length; i++)
                loot.Slots[i] = Content.Animals.AntlerGrowth.Is(drops[i].Id) || Content.Herdbook.Trophies.Is(drops[i].Id) ? drops[i] : drops[i].WithCount(ToolForms.ButcherYield(drops[i].Count, knife, _rng));
        }
        e.Loot = loot;
        WearSelected(s);
        ResendEntity(e);
        if (loot.IsEmpty) LootChanged(e);
        else OpenLoot(s, e);
    }

    private void OpenLoot(PlayerSession s, ServerEntity e)
    {
        s.OpenContainer = null;
        s.OpenLoot = e.Id;
        ShowMain(s, () => LootState(e));
    }

    private static ContainerMsg LootState(ServerEntity e)
    {
        if (e.Id < 0) return CargoState(e); // Truhe, Kiste oder Korb an Bord (Content/Animals)
        if (e.Loot!.Kind == ContainerKind.SaddleBags) // Reittier (Content/Riding)
            return new ContainerMsg(ContainerKind.SaddleBags, default, (ItemStack[])e.Loot.Slots.Clone(), false, 0, 0);
        if (e.Kind == EntityKind.Cart)
            return new ContainerMsg(ContainerKind.Cart, default, (ItemStack[])e.Loot!.Slots.Clone(), false, 0, 0);
        if (e.Boat is { } boat)
            return new ContainerMsg(ContainerKind.BoatHold, default, (ItemStack[])e.Loot!.Slots.Clone(), false, 0, 0, boat.Def.Name);
        if (e.Wagon is { } wagon)
            return wagon.Def.Kind == WagonKind.Loco ? LocoState(e) : new ContainerMsg(ContainerKind.MineCart, default, (ItemStack[])e.Loot!.Slots.Clone(), false, 0, 0);
        string animal = Creatures.TryGet(e.Species) is null ? "Tier" : Breeds.Def(e.Species, e.Breed).Name;
        return new ContainerMsg(ContainerKind.Carcass, default, (ItemStack[])e.Loot!.Slots.Clone(), false, 0, 0,
            $"{animal}, {Remains.NutritionName(e.Nutrition)}");
    }

    /// <summary>Ausbeute verändert: Fenster aktualisieren; ist alles genommen, bleiben nur die Knochen.</summary>
    private void LootChanged(ServerEntity e)
    {
        if (e.Loot is not { } loot) return;
        loot.TakeUpSpill();
        WeighWagon(e);
        if (loot.IsEmpty && e.Kind == EntityKind.Carcass)
        {
            CloseViewers(e.Id);
            _entities.Remove(e);
            _entities.SpawnRemains(EntityKind.Bones, e.Species, e.Body.Position, e.Yaw, e.Nutrition, breed: e.Breed);
            return;
        }
        ContainerMsg? msg = null;
        foreach (var p in _players.Values)
        {
            if (p.OpenLoot == e.Id) p.Conn.Send(msg ??= LootState(e));
            UpdateSides(p, e.Id, () => msg ??= LootState(e));
        }
    }

    /// <summary>Für Tests: Ernährungszustand eines Dings.</summary>
    public float? NutritionOf(int entityId)
    {
        float? result = null;
        RunOnTick(() => result = _entities.Get(entityId)?.Nutrition);
        return result;
    }

    /// <summary>Zahme Tiere lassen etwa alle ein bis anderthalb Spieltage Mist fallen (ohne Vorbild in Vintage Story, vorläufig).</summary>
    private double ManureInterval() => _info.Settings.DayLengthMinutes * 60 * (0.9 + _rng.NextDouble() * 0.6);

    /// <summary>Ein neues Huhn: Art, Generation und die Zeitpunkte für Wachsen, Fressen und Legen.</summary>
    private void InitChicken(ServerEntity e, byte variant, int generation)
    {
        var b = e.Brain!;
        b.Variant = variant;
        b.Generation = generation;
        double now = GameHours;
        b.GrowHours = Chickens.IsAdult(variant) ? 0 : now + HenHabits.Of(e.Breed).GrowHours(variant);
        b.EatAt = now;
        b.LayAt = now + Chickens.LayCooldownMin;
        b.Portions = Chickens.IsAdult(variant) ? 1 : 0;
        if (generation >= Chickens.TameGeneration) b.Tame = true;
        b.ManureTimer = ManureInterval();
    }

    /// <summary>Ein Huhn für den Befehl /tier und das Erscheinen in der Wildnis.</summary>
    private ServerEntity SpawnChicken(Vec3d at, byte variant, int generation, float nutrition, byte breed = 0)
    {
        var e = _entities.SpawnCreature(Creatures.Get(EntityKind.Chicken), at, (float)(_rng.NextDouble() * System.Math.Tau), nutrition, breed);
        InitChicken(e, variant, generation);
        return e;
    }

    /// <summary>
    /// Ein Takt der Tierhaltung. Gibt ein Ziel zurück, zu dem das Tier gehen will (Futter, Trog, Nest), oder null.
    /// Bisher nur Hühner; dazu wachsen gefütterte Tiere zu ihrem vollen Gewicht.
    /// </summary>
    private Vec3d? TickHusbandry(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        TickCare(e, def, b); // Wunden, Geweih (Content/Animals)
        if (Pets.IsOurs(def.Kind)) { if (!e.Removed) TickPetLife(e, def, b); return null; } // Content/Animals/Pets
        double now = GameHours;
        double daysPerTick = Dt * _calendar.DaysPerSecond * _worked;

        // Gewicht (Vintage Story): langsam von selbst, schnell, wenn es in der letzten Woche gefressen hat; ungefüttert zehrt der Frost (Content/Animals/GameServer.Winter.cs)
        Weigh(e, def, b);

        if (b.Tame && (b.ManureTimer -= Dt) <= 0)
        {
            b.ManureTimer = ManureInterval();
            SpawnDroppedItem(e.Body.Position + new Vec3d(0, 0.2, 0), new ItemStack(ItemIds.Manure, 1), RandomToss(0.6), 0.5);
        }
        if (Livestock.Of(def.Kind) is { } stock) return TickLivestock(e, stock, b);
        if (def.Kind != EntityKind.Chicken) return null;
        var habits = HenHabits.Of(e.Breed);

        // Wachsen: Küken → Junghenne oder Junghahn → Henne oder Hahn
        if (!Chickens.IsAdult(b.Variant))
        {
            if (b.GrowHours <= 0) b.GrowHours = now + habits.GrowHours(b.Variant);
            if (now >= b.GrowHours)
            {
                b.Variant = b.Variant switch
                {
                    Chickens.Chick => _rng.NextDouble() < Chickens.RoosterShare ? Chickens.RoosterPoult : Chickens.HenPoult,
                    Chickens.HenPoult => Chickens.Hen,
                    _ => Chickens.Rooster,
                };
                b.GrowHours = Chickens.IsAdult(b.Variant) ? 0 : now + habits.GrowHours(b.Variant);
                ResendEntity(e);
            }
        }

        var pos = e.Body.Position;
        bool hen = b.Variant == Chickens.Hen;

        // Brüten: auf dem Nest sitzen bleiben
        if (hen && b.SitUntil > now && b.Target is { } nestPos)
        {
            if (ContainerAt(nestPos) is not { Kind: ContainerKind.Henbox } nest || !NestBroody(nest)
                || nest.Setting2 != 0 && nest.Setting2 != e.Id)
            {
                b.SitUntil = 0;
                b.Target = null;
            }
            else
            {
                nest.Setting2 = e.Id;
                if (HorizontalDistance(nestPos.Center, pos) < 1.2)
                {
                    Incubate(nest, daysPerTick * habits.Hatching);
                    EmitRoost(e, b);
                }
                return nestPos.Center;
            }
        }

        // Fressen: Körner vom Boden (10 Blöcke), sonst aus dem Trog (48 Blöcke)
        if (now >= b.EatAt && (b.Portions < Chickens.MaxPortions || WantsFodder(e, b)))
        {
            if (LooseFood(b, pos, id => Farming.IsFeedFor(def.Kind, id), usesTrough: true) is { } grain)
            {
                if (HorizontalDistance(grain.Body.Position, pos) < 0.9)
                {
                    if (grain.Item.Count <= 1) _entities.Remove(grain);
                    else grain.Item = grain.Item with { Count = grain.Item.Count - 1 };
                    Ate(b, now);
                    return null;
                }
                return grain.Body.Position;
            }
            if (NearestContainer(ContainerKind.Trough, pos, Chickens.TroughRange,
                    c => TroughFeeds(c, def.Kind, id => Farming.IsFeedFor(def.Kind, id))) is { } trough)
            {
                if (HorizontalDistance(trough.Pos.Center, pos) < 1.3)
                {
                    EatFromTrough(trough, def.Kind);
                    Ate(b, now);
                    b.LastTrough = trough.Pos;
                    return null;
                }
                return trough.Pos.Center;
            }
            b.EatAt = now + 0.5; // nichts gefunden: später wieder schauen
        }

        if (!hen) return null;

        // Legen: mit genug Futter ins Nest (42 Blöcke); findet sie keins, manchmal auf den Boden
        if (b.Portions >= Chickens.PortionsToLay && now >= b.LayAt && TooColdToLay(e)) b.LayAt = now + 0.5; // später wieder: Im geheizten Stall legt sie
        if (b.Portions >= Chickens.PortionsToLay && now >= b.LayAt && Content.Animals.Fodder.LayRest(e.Nutrition) * habits.LayRest is { } rest)
        {
            BlockContainer? nest = b.Target is { } t && ContainerAt(t) is { Kind: ContainerKind.Henbox } tn && NestFree(tn) ? tn : null;
            if (nest is null)
            {
                nest = NearestContainer(ContainerKind.Henbox, pos, Chickens.NestRange, NestFree);
                b.Target = nest?.Pos;
                b.TargetSince = now;
                b.SitSeconds = 0;
            }
            if (nest is null || now - b.TargetSince > 12)
            {
                b.Target = null;
                if (_rng.NextDouble() < Chickens.GroundEggChance)
                {
                    SpawnDroppedItem(pos + new Vec3d(0, 0.3, 0), new ItemStack(ItemIds.Egg, 1) { Hue = e.Breed }, RandomToss(0.5), 0.5);
                    PayForEgg(b);
                }
                b.LayAt = now + rest * (Chickens.LayCooldownMin + _rng.NextDouble() * (Chickens.LayCooldownMax - Chickens.LayCooldownMin));
                return null;
            }
            if (HorizontalDistance(nest.Pos.Center, pos) < 1.2)
            {
                b.SitSeconds += Dt;
                EmitRoost(e, b);
                if (b.SitSeconds >= Chickens.LaySeconds)
                {
                    LayEgg(e, b, nest);
                    b.Target = null;
                    b.SitSeconds = 0;
                    b.LayAt = now + rest * (Chickens.LayCooldownMin + _rng.NextDouble() * (Chickens.LayCooldownMax - Chickens.LayCooldownMin));
                }
            }
            return nest.Pos.Center;
        }

        // Brüten anfangen: ein volles Nest mit befruchteten Eiern, auf dem noch keine sitzt
        if (b.Portions >= 1 && Content.Animals.Fodder.Breeds(e.Nutrition) && habits.WantsToSit(e.Id, (long)(now / 24)) && b.SitUntil < now - 2 && _tickCount % TicksPerSecond == e.Id % TicksPerSecond
            && NearestContainer(ContainerKind.Henbox, pos, Chickens.NestRange,
                c => NestBroody(c) && (c.Setting2 == 0 || _entities.Get(c.Setting2) is not { Removed: false } sitter || sitter.Brain?.SitUntil < now)) is { } broody)
        {
            broody.Setting2 = e.Id;
            b.Target = broody.Pos;
            b.SitUntil = now + Chickens.MaxSitDays * 24;
            return broody.Pos.Center;
        }
        return null;
    }

    private void Ate(CreatureBrain b, double now)
    {
        b.LastAte = now;
        b.Portions = System.Math.Min(Chickens.MaxPortions, b.Portions + 1);
        b.EatAt = now + Chickens.EatCooldownMin + _rng.NextDouble() * (Chickens.EatCooldownMax - Chickens.EatCooldownMin);
        b.Tame = true; // gefütterte Tiere bleiben (verschwinden nicht mehr, vorläufig)
    }

    private void PayForEgg(CreatureBrain b) =>
        b.Portions = System.Math.Max(0, b.Portions - (_rng.NextDouble() < Chickens.LayCostHighChance ? 3 : 1));

    /// <summary>Ist es dieser Henne zum Legen zu kalt (<see cref="HenHabits.LaysAbove"/>)?</summary>
    private bool TooColdToLay(ServerEntity e)
    {
        var habits = HenHabits.Of(e.Breed);
        if (habits.LaysAbove is null) return false;
        var pos = e.Body.Position.ToBlockPos();
        return !habits.WarmEnough(StallAir(pos, RoomWith(pos), _calendar.TotalDays, past: false));
    }

    /// <summary>
    /// Ein Ei ins Nest: befruchtet, wenn ein Hahn ihrer Rasse in der Nähe ist. Das Nest merkt sich die Generation der Mutter, das Ei die Rasse (<see cref="ItemStack.Hue"/>).
    /// </summary>
    private void LayEgg(ServerEntity hen, CreatureBrain b, BlockContainer nest)
    {
        bool fertile = _entities.All.Any(o => !o.Removed && o.Kind == EntityKind.Chicken && o.Brain?.Variant == Chickens.Rooster && o.Breed == hen.Breed
                                              && (o.Body.Position - hen.Body.Position).Length <= Chickens.RoosterRange);
        int slot = Array.FindIndex(nest.Slots, x => x.IsEmpty);
        if (slot < 0) return;
        nest.Slots[slot] = new ItemStack(fertile ? ItemIds.FertileEgg : ItemIds.Egg, 1) { Hue = hen.Breed };
        if (fertile) nest.Setting = System.Math.Max(nest.Setting, b.Generation);
        PayForEgg(b);
        UpdateViewers(nest);
    }

    private static bool NestFree(BlockContainer c) => c.Slots.Any(x => x.IsEmpty);

    /// <summary>Ein volles Nest mit mindestens einem befruchteten Ei: Eine Henne setzt sich darauf (Vintage Story).</summary>
    private static bool NestBroody(BlockContainer c) => c.Slots.All(x => !x.IsEmpty) && c.Slots.Any(x => x.Id == ItemIds.FertileEgg);

    /// <summary>Brüten: nach <see cref="Chickens.IncubationDays"/> Tagen schlüpft aus jedem befruchteten Ei ein Küken.</summary>
    private void Incubate(BlockContainer nest, double days)
    {
        nest.Progress += days;
        if (nest.Progress < Chickens.IncubationDays) return;
        for (int i = 0; i < nest.Slots.Length; i++)
        {
            if (nest.Slots[i].Id != ItemIds.FertileEgg) continue;
            byte breed = Breeds.Known(EntityKind.Chicken, nest.Slots[i].Hue); // jedes Ei hat seine Rasse, gleich wer darauf sitzt
            nest.Slots[i] = ItemStack.Empty;
            var at = nest.Pos.Center + new Vec3d(_rng.NextDouble() - 0.5, 0.2, _rng.NextDouble() - 0.5);
            SpawnChicken(at, Chickens.Chick, nest.Setting + 1, 0.3f, breed);
        }
        nest.Progress = 0;
        nest.Setting = 0;
        if (_entities.Get(nest.Setting2) is { Brain: { } sitter }) sitter.SitUntil = 0;
        nest.Setting2 = 0;
        UpdateViewers(nest);
    }

    /// <summary>
    /// So lange (Sekunden) versucht ein Tier, an loses Futter zu kommen, ohne ihm näher zu kommen, und so lange frisst es danach lieber aus
    /// dem Trog (vorläufig von Claude).
    /// </summary>
    private const double FoodPatience = 4, FoodRefusal = 45;

    /// <summary>
    /// Das nächste lose Futter am Boden (<see cref="Chickens.GroundFoodRange"/>). Tiere laufen geradeaus: Liegt es hinter einem Zaun und steht
    /// ein Trog mit Futter in Reichweite, geben sie auf und gehen eine Weile zum Trog, sonst verhungerten sie daneben. Ohne Trog bleiben sie
    /// davor stehen und kommen heraus, sobald der Zaun offen ist.
    /// </summary>
    private ServerEntity? LooseFood(CreatureBrain b, Vec3d pos, Func<ushort, bool> eats, bool usesTrough, bool large = false)
    {
        double clock = _tickCount * Dt;
        if (clock < b.NoLooseFoodUntil && Trough()) return null;
        ServerEntity? food = null;
        double best = Chickens.GroundFoodRange;
        foreach (var o in _entities.All)
        {
            if (o.Kind != EntityKind.Item || o.Removed || !eats(o.Item.Id)) continue;
            double d = (o.Body.Position - pos).Length;
            if (d < best) { best = d; food = o; }
        }
        if (food is null) return null;
        // Anderes Futter, näher gekommen, weit weggelaufen oder zwischendurch satt: die Geduld beginnt von vorn
        if (food.Id != b.FoodId || best < b.FoodNear - 0.25 || best > b.FoodNear + 2 || clock - b.FoodSeen > 1)
            (b.FoodId, b.FoodNear, b.FoodSince) = (food.Id, best, clock);
        b.FoodSeen = clock;
        if (clock - b.FoodSince <= FoodPatience || !Trough()) return food;
        b.NoLooseFoodUntil = clock + FoodRefusal;
        return null;

        bool Trough() => usesTrough
            && (NearestContainer(ContainerKind.Trough, pos, Chickens.TroughRange, c => c.Slots[0].Count > 0 && eats(c.Slots[0].Id)) is not null
                || large && NearestContainer(ContainerKind.LargeTrough, pos, Chickens.TroughRange, c => c.Slots[0].Count > 0 && eats(c.Slots[0].Id)) is not null);
    }

    /// <summary>Der nächste Behälter dieser Art in Reichweite, der die Bedingung erfüllt.</summary>
    private BlockContainer? NearestContainer(ContainerKind kind, Vec3d pos, double range, Func<BlockContainer, bool> ok)
    {
        BlockContainer? best = null;
        double bestD = range;
        foreach (var c in _containers.Values)
        {
            if (c.Kind != kind) continue;
            double d = (c.Pos.Center - pos).Length;
            if (d >= bestD || !ok(c) || ContainerRules.KindOf(_world.GetBlock(c.Pos)) != kind) continue;
            best = c;
            bestD = d;
        }
        return best;
    }

    /// <summary>Für Tests: Zustand eines Huhns (Art, Generation, Futter).</summary>
    public (byte Variant, int Generation, double Portions, bool Tame)? ChickenInfo(int entityId)
    {
        (byte, int, double, bool)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId) is { Kind: EntityKind.Chicken, Brain: { } b }) result = (b.Variant, b.Generation, b.Portions, b.Tame);
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: Huhn setzen; ein Tier altern lassen oder sein Futter setzen.</summary>
    public int SpawnChickenForTest(Vec3d at, byte variant, int generation = 0, byte breed = 0)
    {
        int id = -1;
        RunOnTick(() => id = SpawnChicken(at, variant, generation, 0.6f, breed).Id);
        return id;
    }

    public void SetChickenForTest(int entityId, double? portions = null, double? growInHours = null, double? layInHours = null) => RunOnTick(() =>
    {
        if (_entities.Get(entityId) is not { Brain: { } b }) return;
        if (portions is { } p) b.Portions = p;
        if (growInHours is { } g) b.GrowHours = GameHours + g;
        if (layInHours is { } l) b.LayAt = GameHours + l;
    });

    /// <summary>Für Tests und den Probelauf: Brutfortschritt eines Nests (Spieltage).</summary>
    public double NestProgress(BlockPos pos)
    {
        double result = 0;
        RunOnTick(() => result = ContainerAt(pos)?.Progress ?? 0);
        return result;
    }

    public void SetNestProgressForTest(BlockPos pos, double days) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { } c) c.Progress = days;
    });

    /// <summary>Zahme und eingesperrte Tiere sowie Kadaver und Knochen (animals.json). Freie wilde Tiere erscheinen immer neu.</summary>
    private List<SavedAnimal> SaveAnimals() => _entities.All
        .Where(e => !e.Removed && e.Kind != EntityKind.Mouse && (e is { Def: not null, Brain: { Tame: true } or { Beast.Penned: true } } || Remains.Is(e.Kind) || e.Kind is EntityKind.Cart or EntityKind.Boat || e.Wagon is not null))
        .Select(e => new SavedAnimal
        {
            Kind = (byte)e.Kind, X = e.Body.Position.X, Y = e.Body.Position.Y, Z = e.Body.Position.Z, Yaw = e.Yaw,
            Health = e.Health, ManureTimer = e.Brain?.ManureTimer ?? 0, Species = (byte)e.Species, Age = e.Age, Nutrition = e.Nutrition,
            Generation = e.Brain?.Generation ?? 0, Variant = e.Brain?.Variant ?? e.Variant, GrowHours = e.Brain?.GrowHours ?? 0,
            Portions = e.Brain?.Portions ?? 0, EatAt = e.Brain?.EatAt ?? 0, LayAt = e.Brain?.LayAt ?? 0,
            HerdId = e.Brain?.HerdId ?? 0, PregnantUntil = e.Brain?.PregnantUntil ?? 0, BreedAt = e.Brain?.BreedAt ?? 0,
            LastBirth = e.Brain is { LastBirth: > -1e8 } lb ? lb.LastBirth : null,
            LastMilked = e.Brain is { LastMilked: > -1e8 } lm ? lm.LastMilked : null,
            LastAte = e.Brain is { LastAte: > -1e8 } la ? la.LastAte : null, WeighedAt = e.Brain?.WeighedAt, LastTrough = e.Brain?.LastTrough is { } lt ? [lt.X, lt.Y, lt.Z] : null,
            Loot = e.Loot?.Slots.Concat(e.Loot.Spill ?? []).Select(x => new SavedContainer.SavedStack { Id = x.IsEmpty ? (ushort)0 : x.Id, Count = x.Count, Data = x.Data, Extra = x.Extra, Hue = x.Hue }).ToList(),
            Boat = SaveBoat(e),
            Wagon = SaveWagon(e),
            Harnessed = e.Harnessed, Work = (byte)e.Work, WorksAt = e.WorksAt is { } at ? [at.X, at.Y, at.Z] : null,
            Plow = e.Gear is { Plow: { IsEmpty: false } plow } ? new SavedContainer.SavedStack { Id = plow.Id, Count = plow.Count, Data = plow.Data, Extra = plow.Extra } : null,
            PlowLoad = e.Gear is { Load: { IsEmpty: false } load } ? new SavedContainer.SavedStack { Id = load.Id, Count = load.Count, Data = load.Data, Extra = load.Extra } : null,
            BehindAnimal = e.Kind == EntityKind.Cart && AnimalBefore(e) is not null,
            Care = Content.Animals.SavedCare.Of(e.Care),
            Berth = e.Berth is { } berth ? [berth.Boat, berth.Post, e.RopedAboard ? 1 : 0] : null,
            Wild = e.Brain is { Tame: false }, Breed = e.Breed, Eaten = e.Eaten, Fed = e.Brain is { } mind && Hunger.Hunts(e.Kind, mind.Variant, e.Breed) ? mind.Beast.Fed : null, Fright = e.Brain is { } wary && Knows(wary.Beast) is > 0 and var knows ? knows : null,
        })
        .ToList();

    /// <summary>Ladung von Karren, Lore und Boot aus dem Spielstand. Waren es dort mehr Felder, wartet der Rest darin (<see cref="BlockContainer.Overfill"/>).</summary>
    private static void LoadHold(BlockContainer hold, List<SavedContainer.SavedStack>? saved)
    {
        var all = (saved ?? []).Select(x => x.Id != 0 && x.Count > 0 && ItemRegistry.Known(x.Id) ? new ItemStack(Stoves.UpgradeItem(x.Id), x.Count, x.Data, x.Extra) { Hue = x.Hue } : ItemStack.Empty).ToList();
        for (int i = 0; i < all.Count && i < hold.Slots.Length; i++) hold.Slots[i] = all[i];
        hold.Overfill(all.Skip(hold.Slots.Length));
    }

    private void LoadAnimals(WorldStorage storage)
    {
        var hitched = new List<ServerEntity>(); // Karren, die hinter einem Tier hingen
        var wagons = new List<SavedAnimal>();
        foreach (var a in storage.LoadAnimals())
        {
            var kind = (EntityKind)a.Kind;
            if (!Enum.IsDefined(kind) || kind == EntityKind.Item) continue;
            var pos = new Vec3d(a.X, a.Y, a.Z);
            if (kind == EntityKind.Cart)
            {
                var cart = _entities.SpawnCart(pos, a.Yaw);
                cart.Loot = new BlockContainer(default, ContainerKind.Cart);
                LoadHold(cart.Loot, a.Loot);
                if (a.BehindAnimal) hitched.Add(cart);
                continue;
            }
            if (kind == EntityKind.Boat) { LoadBoat(a); continue; }
            if (Creatures.IsWagon(kind)) { wagons.Add(a); continue; }
            if (Remains.Is(kind))
            {
                if (!Remains.ValidSpecies((EntityKind)a.Species)) continue;
                var r = _entities.SpawnRemains(kind, (EntityKind)a.Species, pos, a.Yaw, a.Nutrition ?? 0.6f, a.Variant, a.Breed);
                r.Age = a.Age;
                r.Eaten = a.Eaten;
                a.Care?.To(r.Care);
                if (kind == EntityKind.Carcass && a.Loot is { } saved)
                {
                    r.Loot = new BlockContainer(default, ContainerKind.Carcass);
                    for (int i = 0; i < saved.Count && i < r.Loot.Slots.Length; i++)
                        if (saved[i].Id != 0 && saved[i].Count > 0 && ItemRegistry.Exists(saved[i].Id))
                            r.Loot.Slots[i] = new ItemStack(saved[i].Id, saved[i].Count, saved[i].Data, saved[i].Extra) { Hue = saved[i].Hue };
                }
                continue;
            }
            var def = Creatures.Get(kind);
            var e = _entities.SpawnCreature(def, pos, a.Yaw, a.Nutrition ?? 0.6f, a.Breed);
            e.Health = a.Health > 0 ? System.Math.Min(a.Health, e.Def!.Health) : e.Def!.Health; // Schwein, Schaf und Ziege hatten in alten Welten mehr
            var b = e.Brain!;
            if (a.Fed is { } fed) b.Beast.Fed = System.Math.Clamp(fed, 0, 1);
            if (a.Fright is { } fright) (b.Beast.Lesson, b.Beast.LessonDay) = (System.Math.Clamp(fright, 0, 1), _calendar.TotalDays); // kennt den Weidezaun
            a.Care?.To(e.Care);
            if (a.Wild) b.Beast.Penned = true; // eingesperrt, bis jemand nachsieht (GameServer.Pens.cs)
            else b.Tame = true;
            b.ManureTimer = a.ManureTimer > 0 ? a.ManureTimer : ManureInterval();
            b.Generation = a.Generation;
            b.Variant = a.Variant;
            b.GrowHours = a.GrowHours;
            b.Portions = a.Portions;
            b.EatAt = a.EatAt;
            b.LayAt = a.LayAt;
            b.HerdId = a.HerdId;
            b.PregnantUntil = a.PregnantUntil;
            b.BreedAt = a.BreedAt;
            if (a.LastBirth is { } birth) b.LastBirth = birth;
            if (a.LastMilked is { } milked) b.LastMilked = milked;
            LoadFodder(b, a);
            if (Livestock.IsYoung(b.Variant) && Livestock.Of(kind) is { } young) e.Health = System.Math.Min(e.Health, young.BabyHealth);
            if (b.HerdId >= _nextHerd) _nextHerd = b.HerdId + 1;
            e.Harnessed = a.Harnessed;
            if (a.Berth is { } berth) _boarders.Add((e, berth)); // GameServer.BoatFit.cs
            if (a.WorksAt is [var wx, var wy, var wz]) (e.Work, e.WorksAt) = ((DraftWork)a.Work, new BlockPos(wx, wy, wz));
            if (a.Plow is { } plow && FieldMachines.IsImplement(plow.Id) && e.Harnessed)
            {
                HitchPlow(e, new ItemStack(plow.Id, 1, plow.Data, plow.Extra));
                if (a.PlowLoad is { Count: > 0 } load && ItemRegistry.Exists(load.Id)) e.Gear!.Load = new ItemStack(load.Id, load.Count, load.Data, load.Extra);
            }
        }
        HitchAfterLoad(hitched);
        BoardAfterLoad();
        LoadWagons(wagons);
    }

    public int RemainsCount(EntityKind kind) => _entities.CountWhere(e => e.Kind == kind && !e.Removed);

    public int TameAnimalCount => _entities.CountWhere(e => e.Brain is { Tame: true } && !e.Removed);

    // ---------------- Verderben ----------------

    private double _lastSpoilMinutes = -1;

    /// <summary>Regel „Essen verdirbt“ beim letzten Durchgang; −1: noch keiner.</summary>
    private float _spoilSpeed = -1;
    private double _ripenCarry;

    /// <summary>Frischer Käse reift nur in Behältern im Keller; anderswo wartet er.</summary>
    private void RipenCheese(double elapsed)
    {
        _ripenCarry += elapsed;
        int minutes = (int)_ripenCarry;
        if (minutes <= 0) return;
        _ripenCarry -= minutes;
        foreach (var c in _containers.Values.Concat(PluggedCells()))
        {
            if (!c.Slots.Any(s => s.Id == ItemIds.CheeseYoung) || c is { Kind: ContainerKind.Freezer, Temperature: <= 0 } || !StoreClimate(c.Pos).Room.IsCellar) continue; // gefroren reift nichts
            for (int i = 0; i < c.Slots.Length; i++)
            {
                var s = c.Slots[i];
                if (s.IsEmpty || s.Id != ItemIds.CheeseYoung) continue;
                int ripe = s.Data + minutes;
                c.Slots[i] = ripe >= Dairy.RipenMinutes ? new ItemStack(ItemIds.Cheese, s.Count) : s with { Data = ripe };
            }
            UpdateViewers(c);
        }
    }

    /// <summary>Angesammelte Bruchteile von Spielminuten je Behälter und Verderb-Faktor (Tausendstel).</summary>
    private readonly Dictionary<(BlockPos Pos, int Factor), double> _spoilCarry = new();

    /// <summary>Zuletzt gerechnete Temperatur am Behälter und wann (echte Sekunden).</summary>
    private readonly Dictionary<BlockPos, (double At, double Temperature, RoomInfo Room)> _storeClimate = new();

    private const double StoreClimateSeconds = 30;

    /// <summary>
    /// Temperatur an einem Behälter: die Luft dort, in einem Raum dessen Luft (GameServer.Thermal.cs); ein Keller, Eis oder ein Klimagerät wirken darüber.
    /// Alle 30 Sekunden neu gerechnet, jeder Behälter zu seiner Zeit: So bleibt die Last auf viele Takte verteilt.
    /// </summary>
    private (double Temperature, RoomInfo Room) StoreClimate(BlockPos pos)
    {
        double nowSec = (double)_tickCount / TicksPerSecond;
        if (_storeClimate.TryGetValue(pos, out var c) && nowSec - c.At < StoreClimateSeconds) return (c.Temperature, c.Room);
        double air = AirTemperature(pos.X, pos.Y, pos.Z);
        var own = RoomWith(pos);
        double t = KeptClimate(own, air) ?? air;
        var room = own?.Info ?? default;
        double since = _storeClimate.ContainsKey(pos) ? nowSec : nowSec - (uint)(pos.X * 7 + pos.Y * 13 + pos.Z * 31) % 15 * 2;
        _storeClimate[pos] = (since, t, room);
        return (t, room);
    }

    /// <summary>Für Tests und den Probelauf: Temperatur, Raum und Verderb-Geschwindigkeit an einem Behälter.</summary>
    public (double Temperature, RoomInfo Room, double Rate)? StoreClimateAt(BlockPos pos)
    {
        (double, RoomInfo, double)? result = null;
        RunOnTick(() =>
        {
            _storeClimate.Remove(pos);
            var (t, room) = StoreClimate(pos);
            result = (t, room, Farming.PerishRate(t));
        });
        return result;
    }

    /// <summary>Verdorbener Saft im Fass: ins Zutatenfeld, ist das belegt, neben das Fass.</summary>
    private void LeaveRot(BlockContainer c, int count)
    {
        var at = c.Slots[Barrels.InputSlot];
        if (at.IsEmpty) c.Slots[Barrels.InputSlot] = new ItemStack(ItemIds.Rot, count);
        else if (at.Id == ItemIds.Rot && at.Count + count <= ItemRegistry.MaxStack(ItemIds.Rot)) c.Slots[Barrels.InputSlot] = at.WithCount(at.Count + count);
        else DropFromBlock(c.Pos, new ItemStack(ItemIds.Rot, count));
    }

    /// <summary>
    /// Alle zwei Sekunden: frisches Essen bekommt seinen Verfallszeitpunkt, Abgelaufenes wird zu Verdorbenem.
    /// Im Inventar verdirbt es mit voller Geschwindigkeit; in Behältern nach der Temperatur dort (Vintage Story), im Vorratsgefäß
    /// Gemüse und Getreide langsamer, im Kühlschrank mit Strom sehr viel langsamer, im Legenest gar nicht. Dafür wird der Zeitpunkt nach hinten (oder vorne) geschoben.
    /// Stellt jemand die Regel „Essen verdirbt“ um, rechnet sich die Frist von allem um; ohne Verderben verliert es sie und ist wieder frisch.
    /// </summary>
    private void TickSpoilage()
    {
        double now = _calendar.TotalDays * Farming.MinutesPerDay;
        double elapsed = _lastSpoilMinutes < 0 ? 0 : System.Math.Max(0, now - _lastSpoilMinutes);
        _lastSpoilMinutes = now;
        ChillFreezers(elapsed); // Moderne: wie kalt es in den Gefriertruhen ist, danach richtet sich alles Weitere (GameServer.Stainless.cs)
        RipenCheese(elapsed);
        GrowSpawn(elapsed); // Pilzbrut im versiegelten Steintopf (GameServer.ShroomFarm.cs)
        CoolGelPads(elapsed); // Strom: Gelkompressen werden im Kühlschrank kalt (GameServer.Outfit.cs)
        TickMelting(elapsed); // Speiseeis, Eis und Schnee (GameServer.Icebox.cs)
        float speed = _info.Settings.FoodSpoilSpeed, before = _spoilSpeed < 0 ? speed : _spoilSpeed;
        _spoilSpeed = speed;
        bool changed = speed != before;

        bool Age(ref ItemStack s, int shift)
        {
            if (s.IsEmpty || !Farming.IsPerishable(s.Id) || Wrapping.IsSpoiled(s) || Content.Canning.IsSpoiled(s)) return false;
            int stamped = s.Data, bits = Farming.CountBits(s.Id); // Kochtopf, Steintopf und Milcheimer behalten Portionen oder Liter in den unteren Bits
            if (Wrapping.Is(s.Id)) shift += Wrapping.Spared(elapsed - shift, _rng.NextDouble()); // Imkerei: im Wachstuch altert es langsamer
            bool cures = Farming.Cures(s.Id); // gefettete Haut reift nach der Uhr: weder Kälte noch die Einstellung „Verderben“ zählen
            float pace = cures ? 1 : speed;
            if (cures) shift = 0;
            if (pace <= 0)
            {
                if (!Farming.IsStamped(s)) return false;
                s = s with { Data = s.Data & bits };
                return true;
            }
            if (!Farming.IsStamped(s))
            {
                int stamp = (int)System.Math.Min(int.MaxValue, now + (Content.PreserveIds.IsFilled(s.Id) ? Content.Canning.ShelfLifeDays(s, _calendar.DaysPerYear) : Farming.ShelfLifeDays(s)) * Farming.MinutesPerDay / pace);
                s = s with { Data = stamp & ~bits | s.Data & bits };
                return true;
            }
            if (changed && before > 0 && !cures) shift += (int)System.Math.Clamp((s.Data - now) * (before / speed - 1), -1e9, 1e9);
            if (shift != 0)
            {
                long d = System.Math.Clamp((long)s.Data + shift, bits + 1, int.MaxValue - 16);
                s = s with { Data = (int)d & ~bits | s.Data & bits };
            }
            if (now < s.Data) return Wrapping.Is(s.Id) && s.Data / Wrapping.ShownStep != stamped / Wrapping.ShownStep; // die Anzeige im Gepäck bleibt so auf dem Laufenden
            // Verdorben: Topf, Schüssel und Becher bleiben (vorläufig ohne Fäulnis darin), auch bei Tee und Salbe; sonst Verdorbenes
            s = SouredBucket(s) ?? Farming.Spoiled(s);
            return true;
        }

        // Milch, Saft und Gegorenes im Gefäß altern wie im Eimer. Verdorben sind sie fort, nur Milch im Fass bleibt: Saurer als sauer wird sie nicht,
        // sie wird ja Quark. Vom Saft bleibt im Fass wie in Vintage Story ein halbes Verdorbenes je Liter im Zutatenfeld.
        bool AgeLiquid(BlockContainer c, int slot, int shift)
        {
            var tank = c.Slots[slot];
            var one = Barrels.Drawn(tank, 1);
            ushort bucket = one.Id;
            Age(ref one, shift);
            bool spoiled = one.Id != bucket;
            if (spoiled && TurnsSour(c, slot)) return true; // Paket Pantry: Gegorenes wird Essig
            if (spoiled && (c.Kind == ContainerKind.Bucket || tank.Id != ItemIds.MilkLiquid))
            {
                c.Slots[slot] = ItemStack.Empty;
                if (c.Kind == ContainerKind.Barrel && tank.Count / 2 > 0) LeaveRot(c, tank.Count / 2);
                return true;
            }
            c.Slots[slot] = tank with { Data = spoiled ? (int)now & ~Barrels.MilkLiterBits : Barrels.SpoilStamp(one) };
            return false;
        }

        foreach (var p in _players.Values)
        {
            // Auch im Gepäck hält Essen in der Kälte länger, gefroren unbegrenzt
            double carry = p.ColdSpoilCarry + (p.TemperatureTimer > 0 ? elapsed * (1 - Farming.PerishRate(p.Temperature)) : 0);
            int cold = (int)System.Math.Truncate(carry);
            p.ColdSpoilCarry = carry - cold;
            bool aged = changed;
            for (int i = 0; i < p.Inventory.Size; i++) aged |= Age(ref p.Inventory.SlotRef(i), cold); // Taschen ändern nichts (Vintage Story)
            for (int i = 0; i < p.Grid.Length; i++) aged |= Age(ref p.Grid[i], cold);
            aged |= Age(ref p.Cursor, cold);
            if (aged) SendInventory(p);
        }
        var shifts = new Dictionary<int, int>();
        foreach (var c in _containers.Values)
        {
            if (c.IsEmpty || c.Kind is ContainerKind.DryRack or ContainerKind.FlowerPot or ContainerKind.Planter or Content.LeisureIds.TankKind or Content.DyeingIds.TrayKind || ShroomFarm.IsHost(c.Kind)) continue; // das Trockengestell zählt selbst (GameServer.Larder.Drying.cs), im Topf wächst es weiter
            // Warm hält nur, was auch brennt: ohne geladenen Block steht die Temperatur still und kostet keinen Brennstoff
            bool hot = c.Temperature > 75 && _world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z);
            double rate = c.Kind is ContainerKind.Henbox or ContainerKind.FishTrap or ContainerKind.Tank || hot || c is { Kind: ContainerKind.SmokeRack, Lit: true } ? 0 : Icebox.Is(c.Kind) ? IceboxRate(c) : c.Kind == ContainerKind.Freezer ? Stainless.FreezerRate(c.Temperature) : c is { Kind: ContainerKind.Fridge, Lit: true } ? Farming.FridgeRate
                : Farming.PerishRate(StoreClimate(c.Pos).Temperature);
            shifts.Clear();
            bool aged = changed;
            for (int i = 0; i < c.Slots.Length; i++)
            {
                var s = c.Slots[i];
                bool liquid = Barrels.Spoils(s.Id);
                if (s.IsEmpty || !liquid && !Farming.IsPerishable(s.Id)) continue;
                // Was im Fass gärt, verdirbt nicht dabei (Vintage Story: im versiegelten Fass)
                bool ferments = c.Kind == ContainerKind.Barrel && i == Barrels.LiquidSlot && Drinks.ByLiquid(s.Id) is { Ferments: not 0 } juice && s.Count >= juice.Per;
                double factor = ferments || IsCuring(c, i) ? 0 : rate * (c.Kind == ContainerKind.Vessel ? Farming.VesselFactor(s.Id) : c.Kind == ContainerKind.Amphora ? Content.VariantBlocks.AmphoraKeeps : 1);
                int key = (int)System.Math.Round(factor * 1000);
                if (!shifts.TryGetValue(key, out int shift))
                {
                    _spoilCarry.TryGetValue((c.Pos, key), out double carry);
                    carry += elapsed * (1 - key / 1000.0);
                    shift = (int)System.Math.Truncate(carry);
                    _spoilCarry[(c.Pos, key)] = carry - shift;
                    shifts[key] = shift;
                }
                aged |= liquid ? AgeLiquid(c, i, shift) : Age(ref c.Slots[i], shift) && (s.Id != c.Slots[i].Id || s.Extra != c.Slots[i].Extra);
            }
            if (aged) UpdateViewers(c);
        }
        AgeCells(elapsed, Age);
        AgeBoats(elapsed, Age);
        AgeLooseBags(Age);
    }
}
