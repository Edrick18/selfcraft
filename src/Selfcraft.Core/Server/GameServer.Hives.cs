using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Klotzbeute und Magazinbeute (<see cref="Hives"/>): hinstellen und abbauen, öffnen, Waben und Rähmchen herausnehmen und einsetzen, Magazine aufsetzen und
/// abnehmen, ein Volk einsetzen. Beide sind Behälter ohne Fenster: <see cref="BlockContainer.Timer"/> ist der Spieltag der letzten Rechnung,
/// <see cref="BlockContainer.Progress"/> die Zahl der Bienen, <see cref="BlockContainer.Progress2"/> der Weg zum Einzug in einen leeren Stock,
/// <see cref="BlockContainer.MeltProgress"/> die angefangene Arbeit, <see cref="BlockContainer.ChargeTemperature"/> die Lust zu schwärmen (0 bis 1) und
/// <see cref="BlockContainer.Setting"/> die Holzarten samt Zahl der Magazine. Gerechnet wird nach dem Kalender (<see cref="Colony"/>), also auch, wenn niemand
/// in der Nähe war.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So oft (in Sekunden) lebt ein Volk ein Stück weiter; so oft zählt es die Blumen ringsum neu.</summary>
    private const int HiveCheckSeconds = 2, HiveLookSeconds = 10;

    /// <summary>In <see cref="BlockContainer.Setting"/> steht über den drei Holzarten, wie viele Magazine es sind.</summary>
    private const int HiveWoodBits = 0xFFF, HiveCountShift = 12;

    /// <summary>Was ein Stock ringsum gezählt hat (nicht gespeichert) und was ihm gerade fehlt.</summary>
    private sealed class HiveSite
    {
        public long LookedAt = -1;
        public ushort Block;
        public int Flowers, Skeps, Capacity, Hives, Sort;
        public HiveNote Note;

        /// <summary>Ist es gerade zu kalt zum Fliegen? So viele kalte Tage stehen bis zum Frühling noch bevor, gerechnet an diesem Tag.</summary>
        public bool Cold;
        public double ColdAhead, ColdYear;
        public (int Day, double? Test) ColdSeen = (-1, null);

        /// <summary>Automatikbeute: das Fass oder der Tank, in den ihr Honig abläuft; und ob gerade welcher lief.</summary>
        public BlockPos? Outlet;
        public bool Ran;
        public double Share => Colony.ShareOf(Flowers, Skeps, Colony.CapOf(Block), Capacity);
        public double Room => Colony.RoomFor(Colony.CapOf(Block), Share);
    }

    private readonly Dictionary<BlockPos, HiveSite> _hiveSites = new();

    /// <summary>Holzart des Gegenstands, der gerade hingestellt wird.</summary>
    private int _placingWood;

    // ---------------- Hinstellen und Abbauen ----------------

    /// <summary>Der Stock steht: Er merkt sich seine Holzart und fängt ab jetzt an zu zählen.</summary>
    private void HivesPlaced(BlockPos pos, ushort id)
    {
        if (!Hives.Is(id) || ContainerAt(pos) is not { } c) return;
        c.Setting = Hives.WithWood(0, 0, _placingWood);
        c.Timer = _calendar.TotalDays;
        ShowHive(c);
    }

    /// <summary>Eine Hälfte einer hohen Magazinbeute ist weg: Die andere geht mit, und alles, was darin hing, fällt heraus.</summary>
    private void HivesRemoved(BlockPos pos, ushort removed)
    {
        if (!Hives.IsMagazine(removed)) return;
        bool wasTop = Hives.IsTop(removed);
        var other = pos.Offset(0, wasTop ? -1 : 1, 0);
        ushort id = _world.GetBlock(other);
        if (!Hives.IsMagazine(id) || Hives.IsTop(id) == wasTop) return;
        _world.SetByPlayer(other, BlockIds.Air);
        BroadcastBlock(other, BlockIds.Air);
        if (wasTop) DropContainerContents(other);
    }

    /// <summary>
    /// Der abgebaute Stock: er selbst und seine Magazine mit ihrer Holzart, alle Rähmchen, wie sie sind; aus der Klotzbeute die vollen Waben. Das Volk ist fort.
    /// </summary>
    private void DropHive(BlockPos pos, BlockContainer c)
    {
        _hiveSites.Remove(pos);
        bool log = c.Kind == ContainerKind.LogHive;
        DropFromBlock(pos, new ItemStack(log ? BlockIds.LogHive : BlockIds.MagazineHive, 1, 0, Hives.WoodAt(c.Setting, 0)));
        for (int m = 1; m <= c.Setting >> HiveCountShift; m++) DropFromBlock(pos, new ItemStack(ItemIds.HiveMagazine, 1, 0, Hives.WoodAt(c.Setting, m)));
        foreach (var s in c.Slots)
        {
            if (s.IsEmpty) continue;
            if (!log) DropFromBlock(pos, s);
            else if (Frames.IsFull(s)) DropFromBlock(pos, new ItemStack(ItemIds.Honeycomb, Frames.CombsPerLogComb, 0, Honey.SortOf(s)));
        }
    }

    /// <summary>Lebt an dieser Stelle ein Volk in einer Beute (auch über ihre obere Hälfte gefragt)?</summary>
    private bool HiveHasBees(BlockPos pos, ushort id) => Hives.Is(id) && Hives.IsInhabited(_world.GetBlock(Hives.Foot(pos, id)));

    /// <summary>Den Stock umbauen (offen, bewohnt, ein Magazin mehr oder weniger); die obere Hälfte kommt, geht und ändert sich mit.</summary>
    private void SetHive(BlockContainer c, ushort block)
    {
        if (_world.GetBlock(c.Pos) != block)
        {
            _world.SetByPlayer(c.Pos, block);
            BroadcastBlock(c.Pos, block);
        }
        c.Setting = c.Setting & HiveWoodBits | Hives.Magazines(block) - 1 << HiveCountShift;
        var above = c.Pos.Offset(0, 1, 0);
        ushort top = Hives.TopFor(block), now = _world.GetBlock(above);
        if (now != top && (top != BlockIds.Air || Hives.IsTop(now)))
        {
            _world.SetByPlayer(above, top);
            BroadcastBlock(above, top);
        }
        if (_hiveSites.TryGetValue(c.Pos, out var site)) site.Block = block;
    }

    // ---------------- Takt ----------------

    private void TickHives()
    {
        if (_tickCount % (TicksPerSecond * HiveCheckSeconds) != 0 || _containers.Count == 0) return;
        foreach (var c in _containers.Values.Where(c => c.Kind is ContainerKind.LogHive or ContainerKind.MagazineHive or ContainerKind.AutoHive or ContainerKind.Swarm).ToList())
        {
            if (!_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)) continue; // die Zeit läuft weiter, gezählt wird beim nächsten Mal
            if (ContainerRules.KindOf(_world.GetBlock(c.Pos)) != c.Kind) _containers.Remove(c.Pos);
            else if (c.Kind == ContainerKind.Swarm) TickSwarm(c); // GameServer.Swarms.cs
            else TickHive(c);
        }
    }

    /// <summary>Was rings um den Stock steht; null, solange die Umgebung noch nicht ganz geladen ist.</summary>
    private HiveSite? LookAroundHive(BlockContainer c, bool fresh)
    {
        if (!_hiveSites.TryGetValue(c.Pos, out var site)) _hiveSites[c.Pos] = site = new HiveSite();
        site.Block = _world.GetBlock(c.Pos);
        if (!fresh && site.LookedAt >= 0 && _tickCount - site.LookedAt < HiveLookSeconds * TicksPerSecond) return site;
        for (int dx = -Bees.RangeH; dx <= Bees.RangeH; dx += Bees.RangeH)
            for (int dz = -Bees.RangeH; dz <= Bees.RangeH; dz += Bees.RangeH)
                for (int dy = -Bees.RangeV; dy <= Bees.RangeV; dy += Bees.RangeV)
                    if (WorldConstants.IsInsideHeight(c.Pos.Y + dy) && !_world.IsLoaded(c.Pos.X + dx, c.Pos.Y + dy, c.Pos.Z + dz)) return null;
        (site.Flowers, site.Skeps, site.Capacity, site.Hives) = Colony.Around((x, y, z) => _world.GetBlock(x, y, z), c.Pos);
        site.Sort = HoneyAt(c.Pos); // GameServer.Honey.cs
        if (site.ColdSeen != (_calendar.Day, AirTemperatureForTest))
        {
            double now = _calendar.TotalDays;
            (site.ColdSeen, site.ColdAhead) = ((_calendar.Day, AirTemperatureForTest), Wintering.ColdAhead(days => HiveAir(c.Pos, now + days), _calendar.DaysPerYear));
            if (c.Kind == ContainerKind.AutoHive) site.ColdYear = Wintering.ColdInYear(days => HiveAir(c.Pos, now + days), _calendar.DaysPerYear);
        }
        if (c.Kind == ContainerKind.AutoHive) site.Outlet = HoneyOutlet(c.Pos, site.Block);
        site.LookedAt = _tickCount;
        return site;
    }

    /// <summary>Lufttemperatur am Stock zu dieser Zeit (Spieltage), auch in der Vergangenheit.</summary>
    private double HiveAir(BlockPos pos, double time)
    {
        _stepCalendar ??= new GameCalendar(_calendar.DayLengthMinutes, _calendar.DaysPerMonth);
        _stepCalendar.TotalDays = time;
        return AirTemperatureForTest ?? _climate.Temperature(pos.X, pos.Y, pos.Z, _stepCalendar);
    }

    /// <summary>Das Volk lebt weiter bis jetzt, in Schritten von <see cref="Colony.StepHours"/>; in einen leeren Stock zieht vielleicht eines ein.</summary>
    private void TickHive(BlockContainer c, bool fresh = false)
    {
        bool auto = c.Kind == ContainerKind.AutoHive;
        if (auto) AutoHives.Fit(c.Slots);
        if (LookAroundHive(c, fresh) is not { } site) return;
        double now = _calendar.TotalDays, from = c.Timer <= 0 ? now : c.Timer, temperature = AirTemperature(c.Pos.X, c.Pos.Y, c.Pos.Z);
        c.Timer = now;
        for (double end; from < now; from = end)
        {
            end = System.Math.Min(now, from + Colony.StepHours / 24);
            HiveStep(c, site, (end - from) * 24, HiveAir(c.Pos, (from + end) / 2), end);
        }
        if (auto && (RunHoney(c, site) || site.Ran))
        {
            site.Ran = false;
            EmitSound(Sound.HoneyRun, c.Pos.Center - new Vec3d(0, 0.2, 0), 0.8f);
        }
        site.Cold = Wintering.IsCold(temperature);
        site.Note = IsCalm(c.Pos) && Hives.IsInhabited(site.Block) ? HiveNote.Calm : NoteOf(c, site, temperature);
    }

    private void HiveStep(BlockContainer c, HiveSite site, double hours, double temperature, double time)
    {
        ushort block = site.Block;
        bool log = Hives.IsLog(block);
        if (Hives.IsInhabited(block))
        {
            Colony.Live(c, Hives.Magazines(block), log, Hives.IsOpen(block), site.Room, temperature, hours, site.Sort);
            if (c.Progress < Wintering.Dies)
            {
                // verhungert: Der Stock steht mit leeren Waben da, im Frühling kann ein anderes Volk einziehen
                (c.Progress, c.Progress2, c.MeltProgress, c.ChargeTemperature) = (0, 0, 0, 0);
                SetHive(c, Hives.With(_world.GetBlock(c.Pos), inhabited: false));
                return;
            }
            c.ChargeTemperature = Swarms.Urge(c.ChargeTemperature, Swarms.Crowded(c.Slots, Hives.Magazines(block), log, c.Progress, Colony.CapOf(block)), temperature, hours);
            if (c.ChargeTemperature >= 1 && !Hives.IsOpen(block)) SwarmOut(c, time);
            if (c.Kind == ContainerKind.AutoHive) site.Ran |= RunHoney(c, site);
            return;
        }
        if (temperature <= Bees.ResetTemperature) c.Progress2 = 0;
        int colonies = site.Skeps + site.Hives;
        if (temperature <= Bees.SleepTemperature || colonies == 0 || !log && c.IsEmpty || site.Flowers < Bees.FlowersNeeded(colonies - 1)) return;
        c.Progress2 += hours / 24 / Bees.SwarmDays(site.Flowers, colonies - 1);
        if (c.Progress2 >= 1) Inhabit(c, Colony.MovedIn);
    }

    /// <summary>Ein Volk dieser Größe zieht ein.</summary>
    private void Inhabit(BlockContainer c, double bees)
    {
        (c.Progress, c.Progress2, c.MeltProgress, c.ChargeTemperature) = (bees, 0, 0, 0);
        SetHive(c, Hives.With(_world.GetBlock(c.Pos), inhabited: true));
    }

    /// <summary>Was dem Stock gerade fehlt, das Wichtigste zuerst.</summary>
    private static HiveNote NoteOf(BlockContainer c, HiveSite site, double temperature)
    {
        bool log = Hives.IsLog(site.Block);
        int colonies = site.Skeps + site.Hives;
        if (!Hives.IsInhabited(site.Block))
            return !log && c.IsEmpty ? HiveNote.None : temperature <= Bees.SleepTemperature ? HiveNote.TooCold : colonies == 0 ? HiveNote.NoBees
                : site.Flowers < Bees.FlowersNeeded(colonies - 1) ? HiveNote.FewFlowers : HiveNote.Scouted;
        if (Hives.IsOpen(site.Block)) return HiveNote.Open;
        if (Wintering.Stores(c.Slots, log) < Wintering.Need(c.Progress, site.ColdAhead)) return HiveNote.LowStores;
        if (c.Kind == ContainerKind.AutoHive)
        {
            if (!c.Lit) return HiveNote.NoPower;
            if ((c.Slots[AutoHives.HoneySlot].Count + Extracting.LitersPerFrame) * 1000 + c.Setting2 > AutoHives.TankLiters * 1000) return HiveNote.TankFull;
        }
        if (temperature <= Bees.SleepTemperature) return HiveNote.TooCold;
        if (c.ChargeTemperature >= Swarms.ShowsAt) return HiveNote.Swarming;
        double room = site.Room;
        if (room <= 0 || room < Colony.CapOf(site.Block) && c.Progress > room * 0.95) return HiveNote.FewFlowers;
        return Colony.HasRoom(c.Slots, Hives.Magazines(site.Block), log) ? HiveNote.None : HiveNote.NoRoom;
    }

    // ---------------- Bedienen ----------------

    /// <summary>
    /// Rechtsklick auf einen Stock. Zu: Er geht auf. Offen und hineingegriffen: Rähmchen heraus und hinein, mit dem Messer Waben schneiden; außen angefasst geht
    /// er wieder zu. Ein bewohnter Korb in der Hand gibt sein Volk ab, ein Magazin kommt obenauf, mit Umschalt und leerer Hand nimmt man es wieder ab.
    /// </summary>
    private bool UseHive(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!Hives.Is(id)) return false;
        if (ContainerAt(pos) is not { } c || UseSmoker(s, pos, id)) return true;
        TickHive(c, fresh: true);
        ushort block = _world.GetBlock(c.Pos);
        var held = s.Inventory.SelectedStack;
        bool inside = Hives.IsOpen(block) && s.UseSpot.Y == 1;
        if (held.Id == BlockIds.SkepBees) MoveSkepIn(s, c, block, held);
        else if (held.Id == ItemIds.HiveMagazine && Hives.IsMagazine(block)) AddMagazine(s, c, block, held);
        else if (sneak && held.IsEmpty && Hives.IsMagazine(block)) TakeMagazine(s, c, block);
        else if (inside && FeedBees(s, c, block, held)) { }
        else if (inside && Hives.IsLog(block)) CutFromLog(s, c, held);
        else if (inside && ReachIntoMagazine(s, c, block, held)) { }
        else OpenHive(c, block, !Hives.IsOpen(block));
        TickHive(c);
        ShowHive(c);
        return true;
    }

    private void OpenHive(BlockContainer c, ushort block, bool open)
    {
        SetHive(c, Hives.With(block, open: open));
        EmitSound(Sound.HiveLid, HiveTop(c.Pos, block), pitch: open ? 1 : 0.86f);
    }

    private static Vec3d HiveTop(BlockPos pos, ushort block) =>
        new(pos.X + 0.5, pos.Y + (Hives.IsLog(block) ? 0.6 : (Hives.FloorHeight + Hives.Magazines(block) * Hives.MagazineHeight) / 16.0), pos.Z + 0.5);

    /// <summary>Ein Stück aus der Hand geben; <paramref name="instead"/> kommt dafür zurück.</summary>
    private void SwapHeld(PlayerSession s, ItemStack instead)
    {
        var held = s.Inventory.SelectedStack;
        if (held.Count <= 1) s.Inventory.SetSlot(s.Inventory.Selected, instead);
        else
        {
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
            if (!instead.IsEmpty) GiveOrDrop(s, instead, s.Position + new Vec3d(0, 1, 0), send: false);
        }
        SendInventory(s);
    }

    private void MoveSkepIn(PlayerSession s, BlockContainer c, ushort block, ItemStack held)
    {
        if (Hives.IsInhabited(block)) Reply(s, "Hier wohnt schon ein Volk.");
        else if (Hives.IsMagazine(block) && c.IsEmpty) Reply(s, "Es hängt kein Rähmchen darin.");
        else
        {
            Inhabit(c, Colony.SkepBrings);
            SwapHeld(s, new ItemStack(BlockIds.Skep, 1));
            EmitSound(Sound.HiveFrame, HiveTop(c.Pos, block), pitch: 0.8f);
        }
    }

    // ---------------- Magazine ----------------

    private void AddMagazine(PlayerSession s, BlockContainer c, ushort block, ItemStack held)
    {
        int magazines = Hives.Magazines(block);
        if (magazines >= Hives.MaxMagazines) { Reply(s, $"Mehr als {Hives.MaxMagazines} Magazine trägt sie nicht."); return; }
        var above = c.Pos.Offset(0, 1, 0);
        if (magazines == 1 && (!WorldConstants.IsInsideHeight(above.Y) || !BlockRegistry.Get(_world.GetBlock(above)).Replaceable
                               || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, above))))
        {
            Reply(s, "Darüber ist kein Platz.");
            return;
        }
        c.Setting = Hives.WithWood(c.Setting, magazines, held.Extra);
        SetHive(c, Hives.With(block, magazines: magazines + 1));
        SwapHeld(s, ItemStack.Empty);
        EmitSound(Sound.HiveLid, HiveTop(c.Pos, block), pitch: 0.8f);
    }

    private void TakeMagazine(PlayerSession s, BlockContainer c, ushort block)
    {
        int top = Hives.Magazines(block) - 1;
        if (top == 0) { Reply(s, "Das unterste Magazin bleibt."); return; }
        for (int i = 0; i < Hives.FramesPerMagazine; i++)
            if (!c.Slots[top * Hives.FramesPerMagazine + i].IsEmpty) { Reply(s, "Erst die Rähmchen herausnehmen."); return; }
        GiveOrDrop(s, new ItemStack(ItemIds.HiveMagazine, 1, 0, Hives.WoodAt(c.Setting, top)), HiveTop(c.Pos, block));
        c.Setting = Hives.WithWood(c.Setting, top, 0);
        SetHive(c, Hives.With(block, magazines: top));
        EmitSound(Sound.HiveLid, HiveTop(c.Pos, block), pitch: 0.92f);
    }

    // ---------------- Rähmchen und Waben ----------------

    /// <summary>In die offene Magazinbeute gegriffen; <c>false</c>, wenn die Hand etwas hält, das dort nichts zu suchen hat.</summary>
    private bool ReachIntoMagazine(PlayerSession s, BlockContainer c, ushort block, ItemStack held)
    {
        int magazines = Hives.Magazines(block), column = System.Math.Min(s.UseSpot.X, (byte)(Hives.FramesPerMagazine - 1));
        var at = HiveTop(c.Pos, block);
        if (Frames.Is(held.Id))
        {
            int free = Hives.FreeFrom(c.Slots, magazines, column);
            if (free < 0) return Reply(s, "Alle Plätze sind besetzt.");
            c.Slots[free] = held.WithCount(1);
            SwapHeld(s, ItemStack.Empty);
            EmitSound(Sound.HiveFrame, at, pitch: 0.9f);
            return true;
        }
        int slot = Hives.TopmostNear(c.Slots, magazines, column);
        var frame = slot < 0 ? ItemStack.Empty : c.Slots[slot];
        if (held.Id == ItemIds.WaxSheet)
        {
            if (frame.IsEmpty || frame.Data != 0) return Reply(s, "Eine Wachsplatte passt nur in ein leeres Rähmchen.");
            c.Slots[slot] = Frames.Founded;
            SwapHeld(s, ItemStack.Empty);
            EmitSound(Sound.HiveFrame, at, 0.7f, 1.15f);
            return true;
        }
        if (ItemRegistry.Tool(held) is { Kind: ToolKind.Knife })
        {
            if (frame.IsEmpty) return true;
            if (Frames.Cut(frame) is not { IsEmpty: false } cut) return Reply(s, "In diesem Rähmchen ist noch nichts zu holen.");
            c.Slots[slot] = Frames.Empty;
            GiveOrDrop(s, cut, at, send: false);
            WearSelected(s);
            SendInventory(s);
            EmitSound(Sound.CombCut, at);
            HiveStings(s, c);
            return true;
        }
        if (!held.IsEmpty) return false;
        if (frame.IsEmpty) return true;
        c.Slots[slot] = ItemStack.Empty;
        s.Inventory.SetSlot(s.Inventory.Selected, frame);
        SendInventory(s);
        EmitSound(Sound.HiveFrame, at);
        HiveStings(s, c);
        return true;
    }

    /// <summary>
    /// Füttern (<see cref="Wintering"/>): Eine Honigwabe wird wieder hineingehängt, aus dem Honigeimer kommen so viele ganze Liter in die ausgebauten Waben,
    /// wie hineinpassen. <c>false</c>, wenn die Hand etwas anderes hält.
    /// </summary>
    private bool FeedBees(PlayerSession s, BlockContainer c, ushort block, ItemStack held)
    {
        if (held.Id is not (ItemIds.Honeycomb or ItemIds.BucketHoney)) return false;
        if (!Hives.IsInhabited(block)) return Reply(s, "Hier wohnt kein Volk.");
        bool log = Hives.IsLog(block);
        int magazines = Hives.Magazines(block), sort = Honey.SortOf(held);
        if (held.Id == ItemIds.Honeycomb)
        {
            int first = log ? System.Math.Min(s.UseSpot.X, (byte)(Hives.LogCombs - 1))
                : Hives.TopmostNear(c.Slots, magazines, System.Math.Min(s.UseSpot.X, (byte)(Hives.FramesPerMagazine - 1)));
            if (Wintering.Hang(c.Slots, magazines, log, first, sort) < 0) return Reply(s, "Dafür ist kein Platz.");
            SwapHeld(s, ItemStack.Empty);
            EmitSound(Sound.HiveFrame, HiveTop(c.Pos, block), pitch: 0.9f);
            return true;
        }
        int had = Barrels.LitersIn(held), liters = System.Math.Min(had, Wintering.LitersFit(c.Slots, log));
        if (liters == 0) return Reply(s, "In den Waben ist kein Platz.");
        Wintering.Pour(c.Slots, log, liters, sort);
        s.Inventory.SetSlot(s.Inventory.Selected, Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, had - liters), sort));
        SendInventory(s);
        EmitSound(Sound.Pour, HiveTop(c.Pos, block));
        return true;
    }

    /// <summary>In die offene Klotzbeute gegriffen: Das Messer schneidet die Wabe heraus, auf die man zeigt, wenn sie voll ist. Mit etwas anderem geht die Klappe zu.</summary>
    private void CutFromLog(PlayerSession s, BlockContainer c, ItemStack held)
    {
        if (ItemRegistry.Tool(held) is not { Kind: ToolKind.Knife })
        {
            OpenHive(c, _world.GetBlock(c.Pos), false);
            return;
        }
        int comb = System.Math.Min(s.UseSpot.X, (byte)(Hives.LogCombs - 1));
        if (!Frames.IsFull(c.Slots[comb])) { Reply(s, "Diese Wabe ist noch nicht voll."); return; }
        var cut = new ItemStack(ItemIds.Honeycomb, Frames.CombsPerLogComb, 0, Honey.SortOf(c.Slots[comb]));
        c.Slots[comb] = ItemStack.Empty;
        GiveOrDrop(s, cut, c.Pos.Center, send: false);
        WearSelected(s);
        SendInventory(s);
        EmitSound(Sound.CombCut, c.Pos.Center);
        HiveStings(s, c);
    }

    /// <summary>Wer in einen bewohnten Stock greift, wird manchmal gestochen (<see cref="Bees.TakeSting"/>).</summary>
    private void HiveStings(PlayerSession s, BlockContainer c)
    {
        if (!Hives.IsInhabited(_world.GetBlock(c.Pos))) return;
        double chance = Bees.TakeSting(Colony.StrengthOf(c.Progress), InRain(c.Pos.Offset(0, 1, 0)), Sleeping.IsTimeToSleep(_calendar.Daylight));
        MaybeSting(s, c.Pos, chance);
    }

    // ---------------- Trichter und Greifer ----------------

    /// <summary>In die Magazinbeute gehen Rähmchen, in denen noch Platz ist, eines nach dem anderen.</summary>
    private ItemStack FeedHive(BlockContainer c, ItemStack stack)
    {
        if (c.Kind != ContainerKind.MagazineHive || !Frames.Is(stack.Id) || Frames.IsFull(stack)) return stack;
        int slots = Hives.Magazines(_world.GetBlock(c.Pos)) * Hives.FramesPerMagazine, free = Array.FindIndex(c.Slots, s => s.IsEmpty);
        if (free < 0 || free >= slots) return stack;
        c.Slots[free] = stack.WithCount(1);
        ShowHive(c);
        return stack.WithCount(stack.Count - 1);
    }

    /// <summary>Heraus kommen volle Rähmchen.</summary>
    private static IEnumerable<int> FullFrames(BlockContainer c) => Enumerable.Range(0, c.Slots.Length).Where(i => Frames.IsFull(c.Slots[i])).ToList();

    // ---------------- Zeigen ----------------

    private ItemStack[] HiveDisplay(BlockContainer c)
    {
        ushort block = _world.GetBlock(c.Pos);
        _hiveSites.TryGetValue(c.Pos, out var site);
        ItemStack[] tank = c.Kind == ContainerKind.AutoHive ? [AutoHives.Marker(HoneyTank(c))] : [];
        return [.. Hives.Display(block, new HiveView(Hives.IsInhabited(block) ? Colony.StrengthOf(c.Progress) : 0, site?.Note ?? HiveNote.None, c.Setting & HiveWoodBits, site?.Sort ?? 0,
            site?.Cold ?? false),
            c.Slots), .. tank];
    }

    /// <summary>Den Stock gleich allen zeigen, wenn sich etwas geändert hat (nicht erst im nächsten Takt der Anzeigen).</summary>
    private void ShowHive(BlockContainer c) => ShowNow(c, HiveDisplay(c));

    private void ShowNow(BlockContainer c, ItemStack[] items)
    {
        if (_catchingUp) return; // das holt TickDisplays nach
        if (_shown.TryGetValue(c.Pos, out var old) && SameDisplay(old, items)) return;
        _shown[c.Pos] = items;
        SendToAll(new DisplayMsg(c.Pos, items));
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: statt des Zufalls diese Chance auf einen Stich beim Griff in den Stock.</summary>
    public double? HiveStingForTest { get; set; }

    /// <summary>Für Tests: Bienen, Inhalt und was dem Stock fehlt, bis jetzt gerechnet; null, wenn dort keiner steht. Die Zeit stellt <see cref="PassDaysForTest"/> vor.</summary>
    public (double Bees, ItemStack[] Slots, HiveNote Note, int Woods)? HiveForTest(BlockPos pos)
    {
        (double, ItemStack[], HiveNote, int)? result = null;
        RunOnTick(() =>
        {
            if (!Hives.Is(_world.GetBlock(pos)) && !AutoHives.Is(_world.GetBlock(pos)) || ContainerAt(pos) is not { } c) return;
            TickHive(c, fresh: true);
            ShowHive(c);
            result = (c.Progress, [.. c.Slots], _hiveSites.TryGetValue(c.Pos, out var site) ? site.Note : HiveNote.None, c.Setting & HiveWoodBits);
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: Volk (0: keines) und Rähmchen eines Stocks setzen.</summary>
    public void SetHiveForTest(BlockPos pos, double? bees = null, ItemStack[]? frames = null, int? woods = null, bool? open = null) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { } c) return;
        c.Timer = _calendar.TotalDays;
        if (woods is { } w) c.Setting = c.Setting & ~HiveWoodBits | w;
        for (int i = 0; frames is not null && i < c.Slots.Length; i++) c.Slots[i] = i < frames.Length ? frames[i] : ItemStack.Empty;
        ushort block = _world.GetBlock(c.Pos);
        if (bees is { } n) (c.Progress, c.Progress2, c.MeltProgress, c.ChargeTemperature) = (n, 0, 0, 0);
        SetHive(c, Hives.With(block, inhabited: bees is { } b ? b > 0 : null, open: open));
        TickHive(c, fresh: true);
        ShowHive(c);
    });
}
