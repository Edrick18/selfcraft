using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Pilzzucht: Brut im Steintopf ansetzen, Strohbeet, Pilzkasten und gekerbter Stamm. Zahlen in <see cref="ShroomFarm"/>, Regeln in <see cref="SpawnItems"/>, <see cref="ShroomBeds"/> und
/// <see cref="ShroomLogs"/>.
/// </summary>
public sealed partial class GameServer
{
    private bool UseShroomFarm(PlayerSession s, BlockPos pos, ushort id, bool sneak) => ContainerRules.KindOf(id) switch
    {
        ContainerKind.GroundStorage => UseSpawnCrock(s, pos, sneak),
        ContainerKind.StrawBed => UseStrawBed(s, pos),
        ContainerKind.ShroomBox => UseShroomBox(s, pos),
        ContainerKind.NotchedLog => UseNotchedLog(s, pos),
        _ when sneak => false,
        _ => s.Inventory.SelectedStack.Id switch
        {
            ItemIds.DryGrass => LayStrawBed(s, pos),
            ItemIds.Spawn => PlantInGround(s, pos),
            ItemIds.BucketWater => WaterFarm(s, pos),
            _ => false,
        },
    };

    // ---------------- Strohbeet ----------------

    /// <summary>Trockengras auf Erde: der Anfang eines Strohbeets.</summary>
    private bool LayStrawBed(PlayerSession s, BlockPos ground)
    {
        if (!ShroomBeds.CanLay(_world, ground)) return false;
        var pos = ground.Offset(0, 1, 0);
        _world.SetByPlayer(pos, BlockIds.StrawBed0);
        BroadcastBlock(pos, BlockIds.StrawBed0);
        return UseStrawBed(s, pos);
    }

    /// <summary>Am Strohbeet: pflücken, gießen, Trockengras nachlegen, je Griff eine Stufe; auf das volle Beet kommt die Brut. Nimmt es eine Art nicht an, sagt das Infofeld, warum.</summary>
    private bool UseStrawBed(PlayerSession s, BlockPos pos)
    {
        if (ContainerAt(pos) is not { } c || WaterFarm(s, pos) || PickFarm(s, pos)) return true;
        var held = s.Inventory.SelectedStack;
        int grass = c.Slots[ShroomBeds.BedStraw].Count;
        if (held.Id == ItemIds.DryGrass && grass < ShroomFarm.GrassPerBed)
        {
            int more = System.Math.Min(held.Count, ShroomBeds.GrassPerStage - grass % ShroomBeds.GrassPerStage);
            c.Slots[ShroomBeds.BedStraw] = new ItemStack(ItemIds.DryGrass, grass + more);
            s.Inventory.Take(s.Inventory.Selected, more);
            EmitSound(Sound.Strew, pos.Center);
        }
        else if (held.Id == ItemIds.Spawn && grass >= ShroomFarm.GrassPerBed && c.Slots[ShroomBeds.BedSpawn].IsEmpty && ShroomFarm.Fits(SpawnItems.KindOf(held), MyceliumHost.StrawBed))
        {
            PutSpawn(s, c, ShroomBeds.BedSpawn);
            PlantFarm(SpawnItems.KindOf(held)!, pos, MyceliumHost.StrawBed);
        }
        else return true;
        SendInventory(s);
        ShowBed(c);
        return true;
    }

    /// <summary>Zieht den Block des Beets auf sein Aussehen nach.</summary>
    private void ShowBed(BlockContainer c)
    {
        var (web, wet) = ShroomLook(c);
        ushort look = ShroomBeds.Bed(c.Slots[ShroomBeds.BedStraw].Count, web, wet), now = _world.GetBlock(c.Pos);
        if (look == now || !ShroomBeds.IsBed(now)) return;
        _world.SetByPlayer(c.Pos, look);
        BroadcastBlock(c.Pos, look);
    }

    // ---------------- Pilzkasten ----------------

    /// <summary>
    /// Am Pilzkasten: pflücken, gießen, Kompost und Tiermist hinein, dann Brut, dann eine Erde darüber; ein Griff legt so viel hinein, wie noch fehlt. Solange er nicht zugedeckt ist, nimmt die leere Hand
    /// alles wieder heraus.
    /// </summary>
    private bool UseShroomBox(PlayerSession s, BlockPos pos)
    {
        if (ContainerAt(pos) is not { } c || WaterFarm(s, pos) || PickFarm(s, pos)) return true;
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty && c.Slots[ShroomBeds.BoxEarth].IsEmpty)
        {
            int last = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
            if (last < 0) return true;
            GiveOrDrop(s, c.Slots[last], pos.Center + new Vec3d(0, 0.5, 0));
            EmitPut(c.Slots[last].Id, pos.Center, taken: true);
            c.Slots[last] = ItemStack.Empty;
            return true;
        }
        var (slot, count) = ShroomBeds.Takes(c.Slots, held);
        if (count <= 0) return true;
        if (slot == ShroomBeds.BoxSpawn) PutSpawn(s, c, slot);
        else
        {
            c.Slots[slot] = new ItemStack(held.Id, c.Slots[slot].Count + count);
            s.Inventory.Take(s.Inventory.Selected, count);
            EmitPut(held.Id, pos.Center);
            if (slot == ShroomBeds.BoxEarth && SpawnItems.KindOf(c.Slots[ShroomBeds.BoxSpawn]) is { } kind) PlantFarm(kind, pos, MyceliumHost.Box); // zugedeckt: Jetzt wächst es
        }
        SendInventory(s);
        return true;
    }

    // ---------------- Stamm mit Kerben ----------------

    /// <summary>Ein Schnitt mit dem Messer: eine Kerbe mehr. Mit der letzten nutzt es sich ab; wer vorher aufhört, kerbt später weiter.</summary>
    private void NotchLog(PlayerSession s, BlockPos pos, bool sneak)
    {
        ushort current = _world.GetBlock(pos);
        byte[]? shape = ShroomLogs.Is(current) ? _world.ShapeAt(pos) : null;
        if (LogWork.LogAt(_world, pos) == 0 || !ShroomLogs.Cuts(s.Inventory.SelectedStack, current, shape, sneak)) return;
        RestAfterBlow(s, ShroomLogs.Pause);
        ushort notched = ShroomLogs.Of(current);
        if (notched != current)
        {
            _world.SetByPlayer(pos, notched);
            BroadcastBlock(pos, notched);
        }
        int cuts = ShroomLogs.Count(shape) + 1;
        var bits = ShroomLogs.Shape(LaidLogs.AxisOf(ShroomLogs.Whole(notched)), cuts);
        _world.SetShapeByPlayer(pos, bits);
        BroadcastShape(pos, bits);
        EmitSound(Sound.Carve, pos.Center);
        if (cuts == ShroomLogs.Notches.Length) WearSelected(s);
    }

    /// <summary>Am gekerbten Stamm: eine Portion Brut füllt alle Kerben, Bienenwachs oder Fett streicht sie zu.</summary>
    private bool UseNotchedLog(PlayerSession s, BlockPos pos)
    {
        var held = s.Inventory.SelectedStack;
        if (held.Id == ItemIds.BucketWater)
        {
            WaterFarm(s, pos);
            return true;
        }
        if (held.Id != ItemIds.Spawn && !Cooking.IsSealant(held.Id)) return false;
        if (ShroomLogs.Count(_world.ShapeAt(pos)) < ShroomLogs.Notches.Length || ContainerAt(pos) is not { } c) return true;
        if (held.Id == ItemIds.Spawn)
        {
            if (!c.Slots[ShroomLogs.SpawnSlot].IsEmpty || !ShroomFarm.Fits(SpawnItems.KindOf(held), MyceliumHost.LaidLog, Trees.DefOf(_world.GetBlock(pos))?.Kind)) return true;
            PutSpawn(s, c, ShroomLogs.SpawnSlot);
        }
        else
        {
            if (c.Slots[ShroomLogs.SpawnSlot].IsEmpty || !c.Slots[ShroomLogs.SealSlot].IsEmpty) return true;
            c.Slots[ShroomLogs.SealSlot] = held.WithCount(1) with { Data = 0 };
            s.Inventory.Take(s.Inventory.Selected, 1);
            EmitSound(Sound.Salve, pos.Center);
            if (SpawnItems.KindOf(c.Slots[ShroomLogs.SpawnSlot]) is { } kind) PlantFarm(kind, pos, MyceliumHost.LaidLog);
        }
        SendInventory(s);
        return true;
    }

    // ---------------- Gemeinsames ----------------

    /// <summary>Eine Portion Brut aus der Hand in dieses Feld.</summary>
    private void PutSpawn(PlayerSession s, BlockContainer c, int slot)
    {
        c.Slots[slot] = s.Inventory.SelectedStack.WithCount(1);
        s.Inventory.Take(s.Inventory.Selected, 1);
        EmitSound(Sound.Strew, c.Pos.Center);
    }

    /// <summary>In welchem Feld dieses Behälters die Brut liegt.</summary>
    private static int SpawnSlotOf(ContainerKind kind) => kind switch { ContainerKind.StrawBed => ShroomBeds.BedSpawn, ContainerKind.ShroomBox => ShroomBeds.BoxSpawn, _ => ShroomLogs.SpawnSlot };

    /// <summary>Wie weit das Geflecht zu sehen ist (0 bis <see cref="ShroomBeds.Webs"/> − 1) und ob es nass ist.</summary>
    private (int Web, bool Wet) ShroomLook(BlockContainer c)
    {
        if (c.Slots[SpawnSlotOf(c.Kind)].IsEmpty) return (0, false);
        if (FarmAt(c.Pos) is not { } m || Mushrooms.Of(m.Kind) is not { } kind) return (1, false);
        double grown = m.Flush > 0 ? 1 : 1 - (LifeOf(m, kind).RestDays - m.Rested) / ShroomFarm.RhythmOf(m.Host).RunUp;
        return (System.Math.Clamp(1 + (int)(grown * (ShroomBeds.Webs - 1)), 1, ShroomBeds.Webs - 1), m.Moisture >= Farming.MinMoisture);
    }

    /// <summary>Was man in Beet, Kasten und Kerben sieht: die Felder, dahinter Geflecht und Nässe, dahinter die Pilze auf Beet und Kasten.</summary>
    private ItemStack[] ShroomDisplay(BlockContainer c)
    {
        if (c.IsEmpty) return [];
        var (web, wet) = ShroomLook(c);
        IEnumerable<ShroomFruit> fruits = c.Kind != ContainerKind.NotchedLog && FarmAt(c.Pos) is { } m ? m.Fruits : [];
        return [.. c.Slots.Select(x => x with { Data = 0 }), ShroomBeds.Look(web, wet), .. fruits.Select(f => ShroomBeds.Fruit(FarmAt(c.Pos)!.Kind, f.Side))];
    }

    /// <summary>
    /// Eine Zuchtstelle wird abgebaut. Ohne Brut kommt alles wieder heraus; ist welche darin, ist das Stroh durchwachsen und nichts mehr wert, aus dem Kasten fällt Kompost, und aus den Kerben kommt
    /// nur unversiegelte Brut zurück (vorläufig, Claude).
    /// </summary>
    private void DropShroomFarm(BlockPos pos, BlockContainer c)
    {
        var spawn = c.Slots[SpawnSlotOf(c.Kind)];
        if (spawn.IsEmpty)
            foreach (var stack in c.Slots.Where(x => !x.IsEmpty)) DropFromBlock(pos, stack);
        else if (c.Kind == ContainerKind.ShroomBox) DropFromBlock(pos, new ItemStack(ItemIds.Compost, ShroomFarm.CompostPerBox));
        else if (c.Kind == ContainerKind.NotchedLog && c.Slots[ShroomLogs.SealSlot].IsEmpty) DropFromBlock(pos, spawn);
    }

    /// <summary>Ist der gekerbte Stamm versiegelt? Dann gibt er beim Abbauen nur noch Feuerholz.</summary>
    private bool IsSealedLog(BlockPos pos) => _containers.TryGetValue(pos, out var c) && c.Kind == ContainerKind.NotchedLog && !c.Slots[ShroomLogs.SealSlot].IsEmpty;

    // ---------------- Steintopf ----------------

    /// <summary>
    /// Am abgestellten Steintopf: Pilz oder Brut, Trockengras und Wasser hinein, in beliebiger Reihenfolge, dann mit Bienenwachs oder Fett versiegeln. Aus dem durchwachsenen nimmt die leere
    /// Hand die Brut, mit Umschalt den ganzen Topf; ein offener Ansatz wird mit Umschalt wieder ausgeräumt. Es zählt der Topf, auf den man zeigt, sonst der erste, in den es passt.
    /// </summary>
    private bool UseSpawnCrock(PlayerSession s, BlockPos pos, bool sneak)
    {
        if (ContainerAt(pos) is not { } c || !c.Slots.Take(ContainerRules.GroundSlots).Any(x => x.Id == ItemIds.Crock || SpawnItems.IsCrock(x.Id))) return false;
        var held = s.Inventory.SelectedStack;
        int aimed = FieldToTake(s, c);
        if (held.IsEmpty)
        {
            if (aimed < 0) return false;
            var pot = c.Slots[aimed];
            if (pot.Id == ItemIds.SpawnCrockGrown && sneak)
            {
                c.Slots[aimed] = ItemStack.Empty;
                GiveOrDrop(s, pot, pos.Center);
                EmitPut(pot.Id, pos.Center, taken: true);
                if (c.IsEmpty) RemoveEmptyGoods(c);
                else SyncGoods(c);
                return true;
            }
            if (pot.Id != (sneak ? ItemIds.SpawnCrock : ItemIds.SpawnCrockGrown)) return false;
            c.Slots[aimed] = Clays.Like(pot, new ItemStack(ItemIds.Crock, 1));
            foreach (var part in sneak ? SpawnItems.Emptied(pot) : [SpawnItems.TakeOut(pot)]) GiveOrDrop(s, part, pos.Center);
            EmitSound(Sound.Strew, pos.Center);
            UpdateViewers(c);
            return true;
        }
        if (sneak) return false; // abstellen oder die Brenngrube bauen
        var order = Enumerable.Range(0, ContainerRules.GroundSlots).OrderBy(i => i == aimed ? 0 : 1).ToArray();
        if (Cooking.IsSealant(held.Id))
        {
            int ready = System.Array.FindIndex(order, i => SpawnItems.IsComplete(c.Slots[i]));
            if (ready < 0)
                return !c.Slots.Any(x => Cooking.IsCrockMeal(x.Id) && !Cooking.IsSealed(x.Id)) && c.Slots.FirstOrDefault(x => x.Id == ItemIds.SpawnCrock) is { IsEmpty: false } open
                       && Reply(s, $"Es fehlt noch etwas: {Missing(open)}.");
            c.Slots[order[ready]] = SpawnItems.Seal(c.Slots[order[ready]]);
            s.Inventory.Take(s.Inventory.Selected, 1);
            EmitSound(Sound.Salve, pos.Center);
        }
        else
        {
            if (!SpawnItems.IsPart(held.Id)) return false;
            int used = 0, slot = -1;
            ItemStack filled = default;
            foreach (int i in order)
                if (SpawnItems.Fill(c.Slots[i], held, out used) is { } next)
                {
                    (slot, filled) = (i, next);
                    break;
                }
            if (slot < 0) return !Larder.IsSeaWater(held) || Reply(s, "Meerwasser ist zu salzig."); // schon genug davon: Es geschieht nichts, und der Eimer wird nicht daneben ausgekippt
            c.Slots[slot] = filled;
            if (held.Id == ItemIds.BucketWater)
            {
                SwapOneHeld(s, Barrels.Bucket(ItemIds.WaterLiquid, Barrels.LitersIn(held) - used));
                EmitSound(Sound.Pour, pos.Center);
            }
            else
            {
                s.Inventory.Take(s.Inventory.Selected, used);
                if (held.Id == ItemIds.DryGrass) EmitSound(Sound.Strew, pos.Center);
                else EmitPut(held.Id, pos.Center);
            }
        }
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }

    /// <summary>Was dem Ansatz noch fehlt, in Worten.</summary>
    private static string Missing(ItemStack crock)
    {
        var parts = new List<string>();
        if (SpawnItems.KindOf(crock) is null) parts.Add("ein Pilz oder Pilzbrut");
        if (ShroomFarm.GrassPerCrock - SpawnItems.GrassIn(crock) is > 0 and var grass) parts.Add($"{grass} {ItemRegistry.Get(ItemIds.DryGrass).Name}");
        if (!SpawnItems.HasWater(crock)) parts.Add("ein Liter Wasser");
        return string.Join(", ", parts);
    }

    private double _spawnCarry;

    /// <summary>Im versiegelten Topf wächst die Brut, solange es über <see cref="Mycelium.WarmDay"/> °C warm ist: abgestellt oder in einem Behälter, der nicht kühlt.</summary>
    private void GrowSpawn(double elapsed)
    {
        _spawnCarry += elapsed;
        int minutes = (int)_spawnCarry;
        if (minutes <= 0) return;
        _spawnCarry -= minutes;
        GrowShelvedBags(minutes); // Zuchtsäcke (GameServer.ShroomFarm.Bags.cs)
        foreach (var c in _containers.Values.Concat(PluggedCells()))
        {
            if (!c.Slots.Any(x => x.Id == ItemIds.SpawnCrockSealed) || c.Kind is ContainerKind.Fridge or ContainerKind.Freezer || Icebox.Is(c.Kind)
                || StoreClimate(c.Pos).Temperature <= Mycelium.WarmDay) continue;
            for (int i = 0; i < c.Slots.Length; i++) c.Slots[i] = SpawnItems.Grow(c.Slots[i], minutes);
            UpdateViewers(c);
        }
    }
}
