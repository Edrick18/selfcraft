using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Vintage-Treue 1: Feuerstelle, Brenngrube, Abstellen am Boden, Holzkohlemeiler und Anzünden durch Halten, wie in Vintage Story.
/// Die Feuerstelle baut man aus einem Trockengras und vier Feuerholz am Boden; die Brenngrube aus abgestellter Töpferware, Trockengras,
/// Stöcken und Brennstoff; den Meiler aus Feuerholzstapeln, die man anzündet und mit Erde abdeckt.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Echte Sekunden je Spielstunde (Tageslänge aus den Welteinstellungen).</summary>
    private double SecondsPerGameHour => _info.Settings.DayLengthMinutes * 60 / 24;

    /// <summary>
    /// Rechtsklick (mit oder ohne Umschalt) für Feuer und Abstellen. Wahr, wenn der Klick damit erledigt ist.
    /// </summary>
    private bool UseFire(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        var kind = ContainerRules.KindOf(block);
        switch (kind)
        {
            case ContainerKind.FirepitBuild:
                return BuildFirepit(s, pos, held);
            case ContainerKind.GroundStorage:
            case ContainerKind.PitKiln:
                return UseGround(s, pos, block, held, sneak);
            case ContainerKind.FirewoodPile:
                return UsePile(s, pos, block, held, sneak);
            case ContainerKind.Campfire when sneak && ContainerAt(pos) is { } fire:
                return FeedCampfire(s, fire, held);
            case ContainerKind.Forge when sneak && ContainerAt(pos) is { } forge:
                return FeedForge(s, forge); // GameServer.Hearths.cs
            case ContainerKind.Campfire when Cooking.CanDraw(PotIn(ContainerAt(pos)), held):
                ServeFromPot(s, ContainerAt(pos)!, ContainerRules.InputSlot, ContainerRules.OutputSlot);
                return true;
            case ContainerKind.Stove when sneak && ContainerAt(pos) is { } stove:
                return FeedStove(s, stove, held);
            case ContainerKind.Stove when ContainerAt(pos) is { } stove && ReadyPot(stove, held) is var pot and >= 0:
                ServeFromPot(s, stove, Stoves.PotInput(pot), Stoves.PotOutput(pot));
                return true;
        }
        if (!sneak || held.IsEmpty) return false;

        // Umschalt + Rechtsklick oben auf festen Boden: Feuerstelle beginnen, abstellen oder Feuerholz stapeln
        bool table = Furniture.IsTable(block); // auf einem Tisch nur abstellen
        if (!table && (!BlockRegistry.IsOpaque(block) && !Shapes.FaceFull(block, 2) || BlockRegistry.Get(block).Interactable)) return false;
        bool grass = !table && held.Id == ItemIds.DryGrass, wood = !table && DeadWoodItems.IsFirewood(held.Id), ground = FireRules.GroundLayout(held.Id).Spots > 0;
        if (!grass && !wood && !ground) return false;
        var above = pos.Offset(0, 1, 0);
        ushort there = _world.GetBlock(above);
        if (!BlockRegistry.Get(there).Replaceable || BlockRegistry.IsLiquid(there) || !_world.HasChunk(above.Chunk))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Oben auf dem Block muss Platz sein."));
            return true;
        }
        int laid = wood ? System.Math.Min(held.Count, Piles.PerClick(s.UseMany)) : 1;
        ushort newBlock = grass ? BlockIds.FirepitBuild : wood ? Piles.Block(laid) : BlockIds.GroundStorage;
        _world.SetByPlayer(above, newBlock);
        BroadcastBlock(above, newBlock);
        var c = ContainerAt(above)!;
        c.Slots[0] = s.Inventory.Take(s.Inventory.Selected, laid);
        if (wood) c.Slots[0] = new ItemStack(ItemIds.Firewood, c.Slots[0].Count); // im Stapel ist trockenes Holz Feuerholz wie jedes andere
        EmitPut(held.Id, above.Center);
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }

    // ---------------- Feuerstelle ----------------

    /// <summary>Feuerstelle im Bau: jedes Feuerholz kommt dazu; mit dem vierten ist sie fertig und hat es als Brennstoff.</summary>
    private bool BuildFirepit(PlayerSession s, BlockPos pos, ItemStack held)
    {
        if (ContainerAt(pos) is not { } c) return true;
        if (!DeadWoodItems.IsFirewood(held.Id))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Feuerstelle im Bau: {c.Slots[1].Count} von {FireRules.FirepitWood} Feuerholz."));
            return true;
        }
        s.Inventory.Take(s.Inventory.Selected, 1);
        EmitPut(held.Id, pos.Center);
        SendInventory(s);
        int wood = c.Slots[1].Count + 1;
        if (wood < FireRules.FirepitWood)
        {
            c.Slots[1] = new ItemStack(ItemIds.Firewood, wood);
            ushort stage = Firepits.BuildBlock(wood); // jedes Scheit ist zu sehen
            _world.SetByPlayer(pos, stage);
            BroadcastBlock(pos, stage);
            return true;
        }
        // Fertig: das Gras verbrennt beim Anzünden mit, das Holz liegt als Brennstoff darin
        _containers.Remove(pos);
        SetContainerBlock(new BlockContainer(pos, ContainerKind.FirepitBuild), BlockIds.Campfire);
        var fire = ContainerAt(pos)!;
        fire.Slots[ContainerRules.FuelSlot] = new ItemStack(ItemIds.Firewood, FireRules.FirepitWood);
        return true;
    }

    /// <summary>Umschalt + Rechtsklick auf die Feuerstelle: ein Stück Brennstoff oder ein Stück zum Garen von außen hineinlegen.</summary>
    private bool FeedCampfire(PlayerSession s, BlockContainer c, ItemStack held)
    {
        if (held.IsEmpty) return false;
        int slot = FireRules.FuelSeconds(held.Id) > 0 ? ContainerRules.FuelSlot
            : FireRules.Cooked(held.Id) != 0 && !GrowBags.IsRaw(held.Id) || Hardening.WantsTemper(held) ? ContainerRules.InputSlot : -1;
        if (slot < 0) return false;
        var one = held.WithCount(1);
        var target = c.Slots[slot];
        if (!target.IsEmpty && (!target.SameKind(one) || target.Count >= c.LimitOf(slot, one.Id))) return true;
        s.Inventory.Take(s.Inventory.Selected, 1);
        c.Slots[slot] = target.IsEmpty ? one : target.WithCount(target.Count + 1) with { Data = Farming.MergedData(target, one) };
        EmitPut(one.Id, c.Pos.Center);
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }

    /// <summary>Der Kochtopf mit Mahlzeit im Feld „Garen“, sonst was im Feld „Fertig“ liegt (auch nichts).</summary>
    private static ItemStack PotIn(BlockContainer? c, int inputSlot = ContainerRules.InputSlot, int outputSlot = ContainerRules.OutputSlot)
    {
        if (c is null) return ItemStack.Empty;
        var input = c.Slots[inputSlot];
        return Cooking.IsPotMeal(input.Id) ? input : c.Slots[outputSlot];
    }

    /// <summary>
    /// Mit einer leeren Schüssel (beim Tee: einem leeren Tonbecher) eine Portion oder mit dem Steintopf mehrere aus dem Kochtopf an einer Kochstelle
    /// nehmen (Feuerstelle oder Herd).
    /// </summary>
    private void ServeFromPot(PlayerSession s, BlockContainer c, int inputSlot, int outputSlot) =>
        DrawFrom(s, c, Cooking.IsPotMeal(c.Slots[inputSlot].Id) ? inputSlot : outputSlot);

    /// <summary>Schöpft mit dem Gefäß in der Hand aus dem Topf in diesem Feld (<see cref="Cooking.Draw"/>).</summary>
    private void DrawFrom(PlayerSession s, BlockContainer c, int slot)
    {
        var held = s.Inventory.SelectedStack;
        (c.Slots[slot], var taken) = Cooking.Draw(c.Slots[slot], held, _calendar.TotalDays * Farming.MinutesPerDay);
        s.Inventory.Take(s.Inventory.Selected, 1);
        // Der Steintopf bleibt in der Hand, wenn dort Platz ist, die volle Schüssel kommt in den Rucksack
        if (Cooking.IsCrockMeal(taken.Id) && s.Inventory.SelectedStack.IsEmpty)
        {
            s.Inventory.SlotRef(s.Inventory.Selected) = taken;
            SendInventory(s);
        }
        else GiveOrDrop(s, taken, c.Pos.Center);
        UpdateViewers(c);
    }

    /// <summary>
    /// Feuerstelle: Temperatur (rechnet <see cref="TickCrucible"/>), Garen des Stapels im Feld „Garen“ oder des Kochtopfs, Brennstoff
    /// nachlegen, Glut. Wahr, wenn sich etwas Sichtbares geändert hat.
    /// </summary>
    private bool TickCampfire(BlockContainer c, double dt)
    {
        var input = c.Slots[ContainerRules.InputSlot];
        double t = System.Math.Max(c.Temperature, Heat.Ambient);

        double progress = c.Progress;
        bool changed = TickCookSpot(c, dt, t, ContainerRules.InputSlot, ContainerRules.OutputSlot, Casting.ContentFirst, ref progress,
            1, Cooking.MaxServings);
        c.Progress = progress;

        if (!c.Lit)
        {
            // Glut: neuer Brennstoff fängt von selbst Feuer, bis sie erloschen ist
            if (c.Timer <= 0) return changed;
            c.Timer -= dt;
            var fuel = c.Slots[ContainerRules.FuelSlot];
            if (!fuel.IsEmpty)
            {
                c.Slots[ContainerRules.FuelSlot] = fuel.WithCount(fuel.Count - 1);
                c.BurnLeft = c.BurnTotal = FireRules.FuelSeconds(fuel.Id);
                c.BurningFuel = fuel.Id;
                c.Lit = true;
                c.Timer = 0;
                SetContainerBlock(c, BlockIds.CampfireLit);
                return true;
            }
            if (c.Timer <= 0)
            {
                c.Timer = 0;
                SetContainerBlock(c, BlockIds.Campfire);
                return true;
            }
            return changed;
        }

        // Ohne etwas zum Garen und schon fast heiß brennt der Brennstoff viermal langsamer (Vintage Story)
        bool idle = input.IsEmpty && t > FireMaxTemperature(c) - 50;
        c.BurnLeft -= idle ? dt / 4 : dt;
        if (c.BurnLeft > 0) return changed;
        if (c.BurnTotal > 0 && _rng.NextDouble() < FireRules.AshChance(c.BurnTotal))
            DropFromBlock(c.Pos, new ItemStack(ItemIds.WoodAsh, 1));
        c.BurnTotal = 0;
        var next = c.Slots[ContainerRules.FuelSlot];
        if (!next.IsEmpty)
        {
            c.Slots[ContainerRules.FuelSlot] = next.WithCount(next.Count - 1);
            c.BurnLeft = c.BurnTotal = FireRules.FuelSeconds(next.Id);
            c.BurningFuel = next.Id;
            return true;
        }
        // Ausgegangen: Glut für zwei Spielstunden, nach Torf länger
        c.Lit = false;
        c.BurnLeft = 0;
        c.Timer = FireRules.EmberHoursOf(c.BurningFuel) * SecondsPerGameHour;
        SetContainerBlock(c, BlockIds.CampfireEmbers);
        return true;
    }

    // ---------------- Kochstellen (Feuerstelle und Herde) ----------------

    /// <summary>
    /// Eine Kochstelle: brät den Stapel im Feld <paramref name="inputSlot"/> Stück für Stück (das Fertige sammelt sich im Ergebnisfeld) oder kocht den Kochtopf darin mit dem, was in den vier
    /// Feldern ab <paramref name="contentFirst"/> liegt. <paramref name="speed"/> ist so vielfach schneller als an der Feuerstelle.
    /// Wahr, wenn sich die Felder geändert haben.
    /// </summary>
    private bool TickCookSpot(BlockContainer c, double dt, double t, int inputSlot, int outputSlot, int contentFirst, ref double progress,
        double speed, int servings)
    {
        var input = c.Slots[inputSlot];
        if (Content.Cookware.IsPot(input.Id)) return TickPot(c, dt, t, inputSlot, outputSlot, contentFirst, ref progress, speed, servings);
        if (Cooking.Single(input) is not { Output: not 0 } single)
        {
            if (input.Id is not (ItemIds.Crucible or ItemIds.CrucibleMolten)) progress = 0;
            return false;
        }
        var output = c.Slots[outputSlot];
        int per = Cooking.InputPer(input.Id); // Kalk: zwei geben einen Branntkalk
        int most = System.Math.Min(input.Count / per, output.IsEmpty || output.Id == single.Output ? ItemRegistry.MaxStack(single.Output) - output.Count : 0);
        if (most <= 0) progress = 0;
        if (most <= 0 || t < single.MeltPoint) return false;
        progress += dt / Cooking.PieceSeconds(input, t, speed);
        if (progress < 1) return false;
        int made = System.Math.Min(most, (int)progress); // nach einem langen Takt auch mehrere
        progress = made < most ? progress - made : 0;
        int rest = input.Count - made * per;
        c.Slots[inputSlot] = rest > 0 ? input.WithCount(rest) : ItemStack.Empty;
        c.Slots[outputSlot] = output.IsEmpty ? new ItemStack(single.Output, made) : output.WithCount(output.Count + made);
        return true;
    }

    /// <summary>Kocht der Topf gerade: Der Inhalt ergibt etwas, daneben ist Platz dafür, und es ist heiß genug.</summary>
    private static bool Boils(in Cooking.PotResult r, ItemStack beside, double t) => r.Cooks && t >= Cooking.PotMinTemperature
        && (beside.IsEmpty || beside.SameKind(r.Product) && beside.Count + r.Product.Count <= ItemRegistry.MaxStack(beside.Id));

    /// <summary>
    /// Was auf einer Kochstelle zu sehen ist. Kocht der Topf, steht in <see cref="ItemStack.Extra"/> eine Eins: Daran erkennt das Spiel, dass es blubbert.
    /// </summary>
    private static ItemStack OnTheFire(BlockContainer c, int inputSlot, int outputSlot, int contentFirst, int servings)
    {
        var pot = c.Slots[inputSlot].WithCount(1);
        return Content.Cookware.IsPot(pot.Id) && Boils(Cooking.Evaluate(c.Slots.AsSpan(contentFirst, Casting.ContentSlots), servings), c.Slots[outputSlot], c.Temperature)
            ? pot with { Extra = 1 } : pot;
    }

    /// <summary>Kochtopf an einer Kochstelle: ist der Inhalt eine Mahlzeit und das Feuer heiß genug, wird gekocht.</summary>
    private bool TickPot(BlockContainer c, double dt, double t, int inputSlot, int outputSlot, int contentFirst, ref double progress,
        double speed, int servings)
    {
        var r = Cooking.Evaluate(c.Slots.AsSpan(contentFirst, Casting.ContentSlots), servings);
        var beside = c.Slots[outputSlot];
        if (!Boils(r, beside, t))
        {
            if (!r.Cooks) progress = 0;
            return false;
        }
        progress += dt * speed * Content.Cookware.Speed(c.Slots[inputSlot]) / r.Seconds; // Kupfer und Druck garen schneller
        if (progress < 1) return false;
        progress = 0;
        if (r.Chemistry != 0) Content.Chemistry.ChemistryPot.Consume(c.Slots, contentFirst, Casting.ContentSlots, r); // Paket Chemistry
        else for (int i = contentFirst; i < contentFirst + Casting.ContentSlots; i++)
        {
            // Der Eimer mit Milch, Wasser oder Honig gibt seinen Teil ab und bleibt mit dem Rest (oder leer) im Feld
            var used = c.Slots[i];
            c.Slots[i] = Cooking.IsPotBucket(used.Id)
                ? Honey.With(Barrels.Left(used, Barrels.LitersIn(used) - Cooking.LitersFor(used.Id, r.Servings, r.Meal == MealKind.Jam)), Honey.SortOf(used)) : ItemStack.Empty;
        }
        if (r.Meal is not { } meal)
        {
            c.Slots[outputSlot] = beside.IsEmpty ? r.Product : beside.WithCount(beside.Count + r.Product.Count); // Leim, Pech: Der Topf bleibt stehen
            return true;
        }
        // Nur ein Topf wird zur Mahlzeit; weitere aus dem Stapel bleiben im Feld
        var pots = c.Slots[inputSlot];
        c.Slots[inputSlot] = pots.Count > 1 ? pots.WithCount(pots.Count - 1) : ItemStack.Empty;
        double spoilSpeed = _info.Settings.FoodSpoilSpeed > 0 ? _info.Settings.FoodSpoilSpeed : 1;
        double spoil = _calendar.TotalDays * Farming.MinutesPerDay + Cooking.ShelfLifeDays(meal) * Content.Cookware.Keeps(pots) * Farming.MinutesPerDay / spoilSpeed;
        c.Slots[outputSlot] = Clays.Like(pots, Cooking.PackPot(meal, r.Servings, spoil, r.Mix));
        return true;
    }

    /// <summary>Zeile über das Feuer, wenn es nicht brennt: wie lange die Glut noch hält.</summary>
    private string FireStateText(BlockContainer c) => !c.Lit && c.Timer > 0 ? $"noch {c.Timer / SecondsPerGameHour:0.0} Spielstunden Glut" : "";

    /// <summary>Zeile zu einer Kochstelle: was sie gerade brät oder kocht, leer, wenn nichts davon.</summary>
    private static string CookSpotInfo(BlockContainer c, double t, int inputSlot, int outputSlot, int contentFirst, double progress,
        int servings, string potName, double speed, double fuelLasts)
    {
        var input = c.Slots[inputSlot];
        if (Content.Cookware.IsPot(input.Id))
        {
            var r = Cooking.Evaluate(c.Slots.AsSpan(contentFirst, Casting.ContentSlots), servings);
            // Steht die fertige Mahlzeit daneben (weitere Töpfe im Feld), sind die leeren Töpfe keine Meldung wert
            if (!r.Cooks) return Cooking.IsPotMeal(c.Slots[outputSlot].Id) || Cooking.IsPotProduct(c.Slots[outputSlot].Id) ? "" : $"{potName}: {r.Problem}";
            return (r.Meal is { } meal ? $"{potName}: {r.Servings} × {Cooking.DishName(Cooking.PackPot(meal, r.Servings, 0, r.Mix))}"
                       : Barrels.IsBucket(r.Product.Id) ? $"{potName}: {Barrels.LitersIn(r.Product)} l {Barrels.LiquidName(Barrels.LiquidIn(r.Product.Id))}"
                       : $"{potName}: {r.Product.Count} × {ItemRegistry.Get(r.Product.Id).Name}")
                   + (t < Cooking.PotMinTemperature ? $", kocht ab {Cooking.PotMinTemperature:0} °C" : $", {progress * 100:0} %");
        }
        if (Cooking.Single(input) is { Output: not 0 } single)
        {
            string name = ItemRegistry.Get(input.Id).Name;
            if (t < single.MeltPoint) return $"{name}: gart ab {single.MeltPoint:0} °C";
            int left = input.Count / Cooking.InputPer(input.Id) - 1;
            string text = $"{name}: {progress * 100:0} %" + (left > 0 ? $", danach noch {left}" : "");
            if (!c.Lit || fuelLasts <= 0) return text;
            // wie weit das Feuer noch reicht, damit man vor dem Weggehen genug nachlegt
            var fuel = c.Slots[ContainerRules.FuelSlot];
            double burns = (c.BurnLeft + (fuel.IsEmpty ? 0 : fuel.Count * FireRules.FuelSeconds(fuel.Id))) * fuelLasts;
            int pieces = (int)(burns / Cooking.PieceSeconds(input, t, speed) + progress);
            return text + $". Der Brennstoff reicht {(pieces > left ? "für alle" : pieces > 0 ? $"noch für {pieces}" : "nicht mehr")}";
        }
        return Hardening.HoldsHeat(input.Id) ? Hardening.Status(input) : "";
    }

    /// <summary>Zeile im Fenster der Feuerstelle.</summary>
    private string CampfireInfo(BlockContainer c)
    {
        double t = System.Math.Max(c.Temperature, Heat.Ambient);
        var input = c.Slots[ContainerRules.InputSlot];
        if (input.Id is ItemIds.Crucible or ItemIds.CrucibleMolten) return FireInfo(c);
        string spot = CookSpotInfo(c, t, ContainerRules.InputSlot, ContainerRules.OutputSlot, Casting.ContentFirst, c.Progress,
            Cooking.MaxServings, Content.Cookware.Of(input)?.Name ?? "Kochtopf", 1, 1);
        return JoinInfo(FireStateText(c), spot);
    }

    // ---------------- Abstellen und Brenngrube ----------------

    /// <summary>
    /// Abgestelltes und Brenngrube: Umschalt + Rechtsklick legt dazu (weitere Töpferware, dann Trockengras, Stöcke, Brennstoff);
    /// Rechtsklick nimmt das Letzte wieder an sich; mit einer Schüssel aus Kochtopf oder Steintopf schöpfen, mit Bienenwachs oder
    /// Fett einen Steintopf versiegeln.
    /// </summary>
    private bool UseGround(PlayerSession s, BlockPos pos, ushort block, ItemStack held, bool sneak)
    {
        if (ContainerAt(pos) is not { } c) return true;
        if (block == BlockIds.PitKilnLit)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Die Brenngrube brennt: {c.Progress * 100:0} %."));
            return true;
        }
        if (c.Kind == ContainerKind.GroundStorage && UseGoods(s, c, held, sneak)) return true; // GameServer.GroundPiles.cs
        if (c.Kind == ContainerKind.GroundStorage && !held.IsEmpty)
        {
            // Steht Offenes und Versiegeltes da, zuerst aus dem Offenen
            int potSlot = Array.FindIndex(c.Slots, x => Cooking.CanDraw(x, held) && !Cooking.IsSealed(x.Id));
            if (potSlot < 0) potSlot = Array.FindIndex(c.Slots, x => Cooking.CanDraw(x, held));
            if (potSlot >= 0)
            {
                DrawFrom(s, c, potSlot);
                return true;
            }
            if (Cooking.IsSealant(held.Id) && Array.FindIndex(c.Slots, x => Cooking.IsCrockMeal(x.Id) && !Cooking.IsSealed(x.Id)) is var crock and >= 0)
            {
                c.Slots[crock] = Cooking.Seal(c.Slots[crock], _calendar.TotalDays * Farming.MinutesPerDay);
                s.Inventory.Take(s.Inventory.Selected, 1);
                SendInventory(s);
                UpdateViewers(c);
                EmitSound(Sound.Salve, pos.Center);
                return true;
            }
        }
        if (!sneak)
        {
            if (c.Kind != ContainerKind.GroundStorage) return Reply(s, KilnHint(c, block));
            // Ein Handgriff geht vor: Mit dem Hammer nimmt man kein Erz auf (Schlag auf Schlag kommt es über WorkGoods)
            if (!held.IsEmpty && Array.Exists(TopOfTower(c).Slots, x => GroundWork.Of(held, x) is not null)) return true;
            // Ebenso mit Wachs oder Fett: Der Steintopf ist schon versiegelt und bleibt stehen
            if (Cooking.IsSealant(held.Id) && FieldToTake(s, c) is var pot and >= 0 && (Cooking.IsSealed(c.Slots[pot].Id) || c.Slots[pot].Id == ItemIds.SpawnCrockSealed)) return true;
            // Aufnehmen, worauf man zeigt, sonst das zuletzt Abgestellte, gleich, was man in der Hand hat
            if (TakeGoods(s, c, sneak: false)) return true;
            if (FieldToTake(s, c) is var i and >= 0)
            {
                var taken = c.Slots[i].WithCount(1);
                c.Slots[i] = c.Slots[i].WithCount(c.Slots[i].Count - 1);
                GiveOrDrop(s, taken, pos.Center);
                EmitPut(taken.Id, pos.Center, taken: true);
            }
            if (c.IsEmpty) RemoveEmptyGoods(c);
            else SyncGoods(c);
            return true;
        }
        if (held.IsEmpty) return true;

        // Weitere Töpferware abstellen (nur solange noch kein Gras darauf liegt)
        var layout = FireRules.GroundLayout(held.Id);
        if (c.Kind == ContainerKind.GroundStorage && layout.Spots > 0)
        {
            if (!PutDown(s, c, held) && !StackHigher(s, c, held)) Reply(s, "Hier ist kein Platz mehr.");
            return true;
        }

        // Brenngrube aufbauen: Trockengras (je 2), Stöcke (je 4), Brennstoff (je 1, eine Sorte)
        int grass = c.Kind == ContainerKind.PitKiln ? c.Slots[ContainerRules.KilnGrassSlot].Count : 0;
        int sticks = c.Kind == ContainerKind.PitKiln ? c.Slots[ContainerRules.KilnSticksSlot].Count : 0;
        if (held.Id == ItemIds.DryGrass && grass < FireRules.KilnGrass)
        {
            if (held.Count < FireRules.KilnGrassStep) return Reply(s, $"Es braucht {FireRules.KilnGrassStep} Trockengras auf einmal.");
            c = c.Kind == ContainerKind.PitKiln ? c : ConvertContainer(c, ContainerKind.PitKiln, BlockIds.KilnGrass);
            s.Inventory.Take(s.Inventory.Selected, FireRules.KilnGrassStep);
            c.Slots[ContainerRules.KilnGrassSlot] = new ItemStack(ItemIds.DryGrass, grass + FireRules.KilnGrassStep);
        }
        else if (held.Id == ItemIds.Stick && grass >= FireRules.KilnGrass && sticks < FireRules.KilnSticks)
        {
            if (held.Count < FireRules.KilnSticksStep) return Reply(s, $"Es braucht {FireRules.KilnSticksStep} Stöcke auf einmal.");
            s.Inventory.Take(s.Inventory.Selected, FireRules.KilnSticksStep);
            c.Slots[ContainerRules.KilnSticksSlot] = new ItemStack(ItemIds.Stick, sticks + FireRules.KilnSticksStep);
            SetContainerBlock(c, BlockIds.KilnSticks);
        }
        else if (FireRules.IsKilnFuel(held.Id) && sticks >= FireRules.KilnSticks)
        {
            var fuel = c.Slots[ContainerRules.KilnFuelSlot];
            int need = KilnFuelNeeded(c);
            if (fuel.Count >= need) return Reply(s, KilnHint(c, block));
            if (!fuel.IsEmpty && fuel.Id != held.Id) return Reply(s, $"Nur eine Sorte Brennstoff: hier liegt schon {ItemRegistry.Get(fuel.Id).Name}.");
            s.Inventory.Take(s.Inventory.Selected, 1);
            c.Slots[ContainerRules.KilnFuelSlot] = new ItemStack(held.Id, fuel.Count + 1);
            if (fuel.Count + 1 >= need) SetContainerBlock(c, BlockIds.PitKiln);
        }
        else return Reply(s, KilnHint(c, block));
        EmitPut(held.Id, pos.Center);
        SendInventory(s);
        return true;
    }

    private static bool Reply(PlayerSession s, string text)
    {
        s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
        return true;
    }

    /// <summary>
    /// Von <paramref name="held"/> höchstens <paramref name="want"/> Stück hinstellen: auf den Haufen, in das Viertel <paramref name="field"/>, sonst in das erste
    /// freie. Großes und Haufen liegen allein, Langes zu zweit. Ergebnis: wie viele es wurden.
    /// </summary>
    private static int PlaceOnGround(BlockContainer c, ItemStack held, int want = 1, int field = -1)
    {
        var (spots, per) = GroundPiles.Layout(held.Id);
        want = System.Math.Min(want, held.Count);
        var used = Enumerable.Range(0, ContainerRules.GroundSlots).Where(i => !c.Slots[i].IsEmpty).ToList();
        // Gleiches stapeln, soweit es geht
        foreach (int i in used)
            if (c.Slots[i].SameKind(held) && c.Slots[i].Count < per)
            {
                int more = System.Math.Min(want, per - c.Slots[i].Count);
                c.Slots[i] = c.Slots[i].WithCount(c.Slots[i].Count + more);
                return more;
            }
        if (GroundPiles.IsHeap(c.Slots) || used.Any(i => GroundPiles.Layout(c.Slots[i].Id).Spots == 1)) return 0; // ein Haufen oder ein großes Stück füllt alles
        if (spots == 1 && used.Count > 0) return 0;
        if (used.Count(i => c.Slots[i].Id == held.Id) >= spots) return 0;
        bool pairs = GroundPiles.IsLong(held.Id);
        if (used.Any(i => GroundPiles.IsLong(c.Slots[i].Id) != pairs)) return 0;
        int fields = pairs ? 2 : ContainerRules.GroundSlots;
        if (spots == 1) field = 0;
        if (field < 0 || field >= fields || !c.Slots[field].IsEmpty) field = Array.FindIndex(c.Slots, 0, fields, x => x.IsEmpty);
        if (field < 0) return 0;
        c.Slots[field] = held.WithCount(System.Math.Min(want, per));
        return c.Slots[field].Count;
    }

    /// <summary>Behälter an derselben Stelle in eine andere Art umbauen (Abgestelltes → Brenngrube und zurück).</summary>
    private BlockContainer ConvertContainer(BlockContainer old, ContainerKind kind, ushort block)
    {
        CloseViewers(old.Pos);
        _containers.Remove(old.Pos);
        var items = old.Slots.Take(ContainerRules.GroundSlots).ToArray();
        _world.SetByPlayer(old.Pos, block);
        BroadcastBlock(old.Pos, block);
        var c = ContainerAt(old.Pos) ?? throw new InvalidOperationException("Kein Behälter nach dem Umbau");
        for (int i = 0; i < items.Length && i < c.Slots.Length; i++) c.Slots[i] = items[i];
        return c;
    }

    private static int KilnFuelNeeded(BlockContainer c) =>
        c.Slots.Take(ContainerRules.GroundSlots).Any(x => x.Id == ItemIds.RawVessel) ? FireRules.KilnFuelLarge : FireRules.KilnFuel;

    private string KilnHint(BlockContainer c, ushort block)
    {
        if (c.Kind == ContainerKind.GroundStorage) return "Mit leerer Hand nehmen.";
        int grass = c.Slots[ContainerRules.KilnGrassSlot].Count, sticks = c.Slots[ContainerRules.KilnSticksSlot].Count;
        var fuel = c.Slots[ContainerRules.KilnFuelSlot];
        if (grass < FireRules.KilnGrass) return $"Brenngrube: {grass} von {FireRules.KilnGrass} Trockengras.";
        if (sticks < FireRules.KilnSticks) return $"Brenngrube: {sticks} von {FireRules.KilnSticks} Stöcken.";
        int need = KilnFuelNeeded(c);
        if (fuel.Count < need) return $"Brenngrube: {fuel.Count} von {need} Brennstoff.";
        return KilnProblem(c.Pos) ?? $"Brenngrube bereit, brennt {FireRules.KilnHours(fuel.Id):0} Spielstunden.";
    }

    /// <summary>
    /// Vintage Story: Die vier Seiten und der Boden müssen fest und unbrennbar sein (die Grube liegt in einem Loch), darüber Luft.
    /// Null, wenn alles passt.
    /// </summary>
    private string? KilnProblem(BlockPos pos)
    {
        bool Tight(BlockPos p)
        {
            ushort id = _world.GetBlock(p);
            var d = BlockRegistry.Get(id);
            return d.Solid && BlockRegistry.IsOpaque(id) && d.Material is not (BlockMaterial.Wood or BlockMaterial.Plant or BlockMaterial.Leaves);
        }
        int open = 0;
        foreach (var (x, z) in HatchSides) if (!Tight(pos.Offset(x, 0, z))) open++;
        if (!Tight(pos.Offset(0, -1, 0))) open++;
        if (open > 0) return $"Brenngrube: {open} Seite(n) offen oder brennbar.";
        ushort above = _world.GetBlock(pos.Offset(0, 1, 0));
        if (!BlockRegistry.Get(above).Replaceable || BlockRegistry.IsLiquid(above)) return "Über der Brenngrube muss Luft sein.";
        return null;
    }

    /// <summary>Brenngrube: brennt so viele Spielstunden, wie der Brennstoff vorgibt; danach steht die Töpferware gebrannt da.</summary>
    private bool TickKiln(BlockContainer c, double dt)
    {
        var fuel = c.Slots[ContainerRules.KilnFuelSlot];
        c.Progress += dt / (FireRules.KilnHours(fuel.Id) * SecondsPerGameHour);
        FlyEmbers(c.Pos, dt / SecondsPerGameHour);
        if (c.Progress < 1) return false;
        // Fertig: Brennstoff, Gras und Stöcke sind verbrannt; war die Grube offen, bleibt der Ton roh
        bool ok = KilnProblem(c.Pos) is null;
        var items = c.Slots.Take(ContainerRules.GroundSlots)
            .Select(x => ok && Clays.Fired(x) is { IsEmpty: false } fired ? fired : x).ToArray();
        var g = ConvertContainer(c, ContainerKind.GroundStorage, BlockIds.GroundStorage);
        for (int i = 0; i < items.Length; i++) g.Slots[i] = items[i];
        SyncGoods(g); // gebrannte Ziegel liegen als Haufen da
        // Gebrannte Vorratsgefäße sind Blöcke: sie stehen dann gleich als Gefäß da
        if (items.Count(x => !x.IsEmpty) == 1 && items.First(x => !x.IsEmpty).Id is var vessel && Clays.Base(vessel) == BlockIds.Vessel)
        {
            _containers.Remove(c.Pos);
            _world.SetByPlayer(c.Pos, vessel);
            BroadcastBlock(c.Pos, vessel);
        }
        return false;
    }

    // ---------------- Feuerholzstapel (der Meiler steht in GameServer.Charring.cs) ----------------

    private bool UsePile(PlayerSession s, BlockPos pos, ushort block, ItemStack held, bool sneak)
    {
        if (ContainerAt(pos) is not { } c) return true;
        if (block == BlockIds.CharcoalPitLit) return Reply(s, "Der Meiler glimmt.");
        if (sneak && held.Id == ItemIds.DryGrass) return StartPitFire(s, pos, c);
        if (sneak && DeadWoodItems.IsFirewood(held.Id))
        {
            var target = c;
            if (c.Slots[0].Count >= FireRules.PileMax)
            {
                // Voll: oben drauf ein neuer Stapel
                var above = pos.Offset(0, 1, 0);
                if (!BlockRegistry.Get(_world.GetBlock(above)).Replaceable) return Reply(s, "Der Stapel ist voll.");
                _world.SetByPlayer(above, Piles.Block(1));
                BroadcastBlock(above, Piles.Block(1));
                target = ContainerAt(above)!;
            }
            var have = target.Slots[0];
            var more = s.Inventory.Take(s.Inventory.Selected, System.Math.Min(Piles.PerClick(s.UseMany), FireRules.PileMax - have.Count));
            target.Slots[0] = new ItemStack(ItemIds.Firewood, have.Count + more.Count);
            SyncPile(target);
            EmitPut(ItemIds.Firewood, target.Pos.Center);
            SendInventory(s);
            return true;
        }
        if (IsIgniter(held.Id)) return Reply(s, "Den Meiler zündet eine Feuerstelle oben auf einem vollen Stapel an.");
        if (!sneak)
        {
            TakeFromPile(s, c);
            return true;
        }
        return Reply(s, $"Feuerholzstapel: {c.Slots[0].Count} von {FireRules.PileMax}.");
    }

    private void TakeFromPile(PlayerSession s, BlockContainer c)
    {
        if (c.Slots[0].IsEmpty) return;
        var taken = c.Slots[0].WithCount(System.Math.Min(c.Slots[0].Count, Piles.PerClick(s.UseMany)));
        c.Slots[0] = c.Slots[0].WithCount(c.Slots[0].Count - taken.Count);
        GiveOrDrop(s, taken, c.Pos.Center);
        EmitPut(taken.Id, c.Pos.Center, taken: true);
        if (!c.Slots[0].IsEmpty)
        {
            SyncPile(c);
            DropUnsupportedAbove(c.Pos); // die Feuerstelle steht nur auf einem vollen Stapel
            return;
        }
        _containers.Remove(c.Pos);
        _world.SetByPlayer(c.Pos, BlockIds.Air);
        BroadcastBlock(c.Pos, BlockIds.Air);
        DropUnsupportedAbove(c.Pos);
    }

    // ---------------- Anzünden durch Halten ----------------

    /// <summary>Lässt sich dieser Block mit Feuerbohrer oder Fackel anzünden? Und wie lange muss man halten?</summary>
    public static double IgniteSeconds(ushort block) => block switch
    {
        BlockIds.Campfire or BlockIds.CampfireEmbers => FireRules.IgniteSecondsFire,
        BlockIds.PitKiln => FireRules.IgniteSecondsKiln,
        // auch mit Glut, die wie kalt aussieht; der Dampfherd hat kein eigenes Feuer
        _ when Stoves.Of(block) is { } stove => !stove.HasFire || Stoves.IsLit(block) ? 0 : FireRules.IgniteSecondsFire,
        _ when ContainerRules.KindOf(block) == ContainerKind.Oven => Facings.Base(block) == BlockIds.ClayOvenLit ? 0 : FireRules.IgniteSecondsFire,
        BlockIds.FurnaceHatch => FireRules.IgniteSecondsFire, // zündet die Zementierkiste dahinter an
        BlockIds.TapHole => FireRules.IgniteSecondsFire,      // Hochofen-Weg B, Teil 2: zündet den Herd daneben an
        BlockIds.SmokePan => FireRules.IgniteSecondsFire,
        _ when Content.Blasting.Bombs.Of(block) is not null => 1, // Sprengen: Lunte anzünden (auch eine, die ihre verloren hat)
        _ when Content.GardenIds.IsGrill(block) => Content.GardenIds.IsGrillLit(block) ? 0 : FireRules.IgniteSecondsFire, // Paket Garden
        _ when Content.SteelIds.Is(block) => SteelIgnites(block) ? FireRules.IgniteSecondsFire : 0, // Paket Steel
        _ when Content.LeisureIds.IsFirework(block) => LeisureIgnites(block) ? 1 : 0, // Paket Leisure: die Lunte
        _ when Content.KilnIds.Burns(block) => Content.KilnIds.IsLit(block) ? 0 : FireRules.IgniteSecondsFire, // Paket Kiln
        _ when Content.HearthIds.IsFirebox(block) => Content.HearthIds.IsLit(block) ? 0 : FireRules.IgniteSecondsFire, // Paket Hearth
        _ when Content.PantryIds.Is(block, Content.PantryGear.Drum) => FireRules.IgniteSecondsFire, // Paket Pantry: die Wanne unter der Rösttrommel
        _ => ContainerRules.KindOf(block) is ContainerKind.Smelter or ContainerKind.Bloomery or ContainerKind.Forge or ContainerKind.BlastFurnace
            or ContainerKind.SteamEngine or ContainerKind.SteamBoiler or ContainerKind.Cementation or ContainerKind.CokeOven or ContainerKind.Finery && !IsLitBlock(block) ? FireRules.IgniteSecondsFire : 0,
    };

    private static bool IsLitBlock(ushort block) => Facings.Base(block) is BlockIds.SmelterLit or BlockIds.BloomeryLit or BlockIds.ForgeLit or BlockIds.BlastFurnaceLit
        or BlockIds.SteamEngineLit or BlockIds.CementationFurnaceLit or BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatchLit or BlockIds.BlastHearthLit or BlockIds.FineryForgeLit
        or Content.OreIds.StoneCoffinLit || Steam.IsBoiler(block) && Modern.IsOn(block);

    public static bool IsIgniter(ushort item) => item is ItemIds.FireDrill or BlockIds.Torch;

    /// <summary>
    /// Wie lange man mit <paramref name="held"/> in der Hand auf <paramref name="block"/> halten muss, 0 = geht nicht.
    /// Unangezündete Fackel in der Hand: an brennender Feuerstelle oder Fackel 2 s. Gesetzte unangezündete oder abgebrannte Fackel und
    /// Halter mit erloschener Fackel: mit Feuerbohrer oder brennender Fackel 1 s (Vintage Story).
    /// </summary>
    public static double IgniteSecondsWith(ushort block, ushort held)
    {
        if (held == BlockIds.TorchUnlit) return LightsTorch(block) ? LightTorchSeconds : 0;
        if (!IsIgniter(held)) return 0;
        return CanRelight(block) ? 1 : IgniteSeconds(block);
    }

    /// <summary>Wie <see cref="IgniteSecondsWith"/>, dazu der Kohlehaufen unter einem Steinsarg (dafür zählt, was darüber steht).</summary>
    public static double IgniteSecondsAt(Func<BlockPos, ushort> world, BlockPos pos, ushort held) =>
        IsIgniter(held) && (CoffinFurnace.UnderCoffin(world, pos) || BeehiveKiln.Ignitable(world, pos) is not null) ? FireRules.IgniteSecondsFire
            : IgniteSecondsWith(world(pos), held);

    /// <summary>Eine gesetzte Fackel, die nicht brennt: sie lässt sich (wieder) anzünden.</summary>
    private static bool CanRelight(ushort block) => Lamps.TorchState(block) is BlockIds.TorchUnlit or BlockIds.TorchBurnedOut;

    /// <summary>Halten beginnt (Zeit merken) oder ist fertig (Zeit nachprüfen, dann anzünden).</summary>
    private void HandleIgnite(PlayerSession s, IgniteMsg m)
    {
        if (s.Dead || !InReach(s, m.Pos) || KeptOffClaims(s, m.Pos, () => HandleIgnite(s, m))) return;
        ushort block = _world.GetBlock(m.Pos);
        var held = s.Inventory.SelectedStack;
        double need = IgniteSecondsAt(_world.GetBlock, m.Pos, held.Id);
        if (need <= 0) return;
        if (_options.QuickIgnite) need = 0;
        if (!m.Finish)
        {
            s.IgniteStart = (m.Pos, Now);
            return;
        }
        if (s.IgniteStart is not { } start || start.Pos != m.Pos || Now - start.Time < need - 0.3) return;
        s.IgniteStart = null;
        if (held.Id == BlockIds.TorchUnlit)
        {
            LightHeldTorches(s);
            EmitSound(Sound.Ignite, s.Position + new Vec3d(0, 1, 0), 0.6f, 1.3f);
            return;
        }
        if (held.Id == ItemIds.FireDrill)
        {
            WearSelected(s);
            if (!_options.QuickIgnite && _rng.NextDouble() >= FireRules.FireDrillChance)
            {
                s.Conn.Send(new ChatMsg(ChatKind.Reply, "Es hat nur geraucht."));
                return;
            }
        }
        if (CanRelight(block))
        {
            ushort burning = Lamps.TorchAs(block, BlockIds.Torch);
            SetPlant(m.Pos, burning);
            StartBlockTimer(m.Pos, burning, TimerHours(burning)); // 48 Stunden, im Halter ewig
            EmitSound(Sound.Ignite, m.Pos.Center, 0.6f, 1.3f);
            return;
        }
        Ignite(s, m.Pos, block);
        if (_world.GetBlock(m.Pos) != block) EmitSound(Sound.Ignite, m.Pos.Center); // nur, wenn es wirklich angegangen ist
    }

    private void Ignite(PlayerSession s, BlockPos pos, ushort block)
    {
        if (CoffinFurnace.UnderCoffin(_world.GetBlock, pos)) { IgniteCoffin(s, pos); return; }
        if (BeehiveKiln.Ignitable(_world.GetBlock, pos) is { } kiln) { IgniteKiln(s, kiln); return; }
        if (block is BlockIds.FurnaceHatch or BlockIds.TapHole)
        {
            var behind = block == BlockIds.TapHole ? ContainerKind.BlastFurnace : ContainerKind.Cementation;
            var core = HatchSides.Select(d => pos.Offset(d.Item1, 0, d.Item2))
                .FirstOrDefault(p => ContainerRules.KindOf(_world.GetBlock(p)) == behind, pos);
            if (core == pos) return;
            pos = core;
        }
        if (Content.Blasting.Bombs.Of(block) is not null) { LightBomb(pos, lighter: s.Name); return; } // Sprengen
        if (Content.SteelIds.Is(block)) { IgniteSteel(s, pos, block); return; } // Paket Steel
        if (Content.LeisureIds.IsFirework(block)) { IgniteFirework(s, pos); return; } // Paket Leisure
        if (Content.KilnIds.Burns(block)) { IgniteKilnware(s, pos, block); return; } // Paket Kiln
        if (Content.HearthIds.IsFirebox(block)) { IgniteTileStove(s, pos); return; } // Paket Hearth
        if (Content.PantryIds.IsDrum(block)) { IgniteDrum(s, pos, block); return; } // Paket Pantry
        if (ContainerAt(pos) is not { } c) return;
        switch (c.Kind)
        {
            case Content.GardenIds.GrillKind: // Paket Garden
                LightGrill(s, c);
                break;
            case ContainerKind.Campfire:
            {
                var fuel = c.Slots[ContainerRules.FuelSlot];
                if (fuel.IsEmpty)
                {
                    s.Conn.Send(new ChatMsg(ChatKind.Reply, "In der Feuerstelle liegt kein Brennstoff."));
                    return;
                }
                if (LightPit(s, c)) return;
                c.Slots[ContainerRules.FuelSlot] = fuel.WithCount(fuel.Count - 1);
                c.BurnLeft = c.BurnTotal = FireRules.FuelSeconds(fuel.Id);
                c.BurningFuel = fuel.Id;
                c.Lit = true;
                c.Timer = 0;
                SetContainerBlock(c, BlockIds.CampfireLit);
                break;
            }
            case ContainerKind.PitKiln:
                if (KilnProblem(pos) is { } problem)
                {
                    s.Conn.Send(new ChatMsg(ChatKind.Reply, problem));
                    return;
                }
                c.Progress = 0;
                c.Lit = true;
                SetContainerBlock(c, BlockIds.PitKilnLit);
                WarnOfEmbers(s, pos);
                break;
            case ContainerKind.Oven:
                if (!IgniteOven(s, c)) return;
                break;
            case ContainerKind.Stove:
                if (!LightStove(c))
                {
                    s.Conn.Send(new ChatMsg(ChatKind.Reply, "Im Herd liegt kein Brennstoff."));
                    return;
                }
                break;
            case ContainerKind.SmokePan:
                IgnitePan(s, c);
                return;
            default:
                IgniteFurnace(s, c);
                return;
        }
        UpdateViewers(c);
    }

    private double Now => (double)_tickCount / TicksPerSecond;

    // ---------------- Für Tests ----------------

    /// <summary>
    /// Für Tests und den Probelauf: Fortschritt eines Behälters setzen (Brenngrube, Meiler, Töpfe eines Herds), statt Spielstunden zu
    /// warten; dazu auf Wunsch die Restzeit (Glut) und den Fortschritt von Topf B.
    /// </summary>
    public void SetProgressForTest(BlockPos pos, double progress, double timer = -1, double progress2 = -1) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { } c) return;
        c.Progress = progress;
        if (timer >= 0) c.Timer = timer;
        if (progress2 >= 0) c.Progress2 = progress2;
    });
}
