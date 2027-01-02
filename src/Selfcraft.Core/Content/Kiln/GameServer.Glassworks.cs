using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Glasbläserei (Regeln: <see cref="Glassworks"/>): Glasmacherofen, Kühlofen, Marmorplatte, Blasformen und die Arbeit mit der Pfeife. Im Glasmacherofen ist <c>Setting</c> die
/// Zahl der Posten im Hafen, <c>Setting2</c> ihre Farbe und <c>Progress</c> das Einschmelzen; im Kühlofen stehen die Restsekunden in <see cref="ItemStack.Data"/> der Stücke.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Setzen und Abbauen ----------------

    private ushort? KilnPlaceFor(BlockPos pos, ushort item, int look, out string refusal)
    {
        refusal = "";
        if (!KilnIds.IsWorks(item)) return item;
        var part = KilnIds.Of(item).Kind;
        if (!Chiseled.Supports(_world, pos.Offset(0, -1, 0))) refusal = $"{part.Name}: braucht festen Boden.";
        else if (part.High > 1 && !FlatFree(pos.Offset(0, 1, 0))) refusal = $"{part.Name}: Darüber muss ein Block frei sein.";
        else return KilnIds.Make(part.Part, 0, look);
        return null;
    }

    private void KilnPlaced(BlockPos pos, ushort id)
    {
        if (KilnIds.IsFurnace(id) && !KilnIds.IsTop(id)) SetSteamBlock(pos.Offset(0, 1, 0), (ushort)(id + 4));
    }

    private void RemoveKilnPartner(BlockPos pos, ushort removed)
    {
        if (!KilnIds.IsFurnace(removed)) return;
        bool top = KilnIds.IsTop(removed);
        var other = pos.Offset(0, top ? -1 : 1, 0);
        ushort there = _world.GetBlock(other);
        if (KilnIds.IsFurnace(there) && KilnIds.IsTop(there) != top)
        {
            if (top) DropContainerContents(other);
            SetSteamBlock(other, BlockIds.Air);
        }
    }

    /// <summary>Vor dem übrigen Inhalt: Was im Hafen war, fällt als Scherben heraus; was im Kühlofen noch nicht fertig war, springt.</summary>
    private void DropKiln(BlockContainer c)
    {
        for (int i = Glassworks.FirstPiece; c.Kind == KilnIds.LehrKind && i < c.Slots.Length; i++) c.Slots[i] = FromLehr(c.Slots[i]);
        if (c.Kind != KilnIds.FurnaceKind || c.Setting <= 0) return;
        DropFromBlock(c.Pos, new ItemStack(KilnIds.Cullet, c.Setting) { Hue = (byte)c.Setting2 });
        c.Setting = 0;
    }

    /// <summary>So kommt ein Stück aus dem Kühlofen: ganz, oder in Scherben, wenn es noch nicht durch ist.</summary>
    private static ItemStack FromLehr(ItemStack piece) => KilnIds.FormOf(piece.Id) is null || piece.Data <= 0 ? piece : Shattered(piece);

    private static ItemStack Shattered(ItemStack piece) => new(KilnIds.Cullet, KilnIds.FormOf(piece.Id) is { } form ? Glassworks.Gathers(form) : 1) { Hue = (byte)KilnIds.ColorOf(piece) };

    // ---------------- Bedienen ----------------

    /// <summary>Aus <see cref="KilnPack.UseBlock"/>: Rechtsklick auf einen Block des Pakets.</summary>
    internal bool UseKiln(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (!KilnIds.Is(block) || KilnIds.HoldsFlowers(block) || PlayerById(player) is not { } s) return false;
        if (KilnIds.IsWheel(block)) return UsePotteryWheel(s, pos, sneak);
        var held = s.Inventory.SelectedStack;
        if (KilnIds.IsPipe(held.Id) || IsIgniter(held.Id)) return !KilnIds.IsWare(block); // mit Pfeife und Feuerbohrer heißt es halten
        if (KilnIds.IsFurnace(block)) return UseGlassFurnace(s, KilnIds.Main(pos, block));
        if (KilnIds.IsLehr(block)) return UseLehr(s, pos, sneak);
        return KilnIds.IsMarver(block) && UseMarver(s, pos);
    }

    private bool UseGlassFurnace(PlayerSession s, BlockPos pos)
    {
        if (ContainerAt(pos) is not { } c) return true;
        ref var held = ref Gripped(s);
        if (held.IsEmpty)
        {
            foreach (int slot in (ReadOnlySpan<int>)[Glassworks.BatchSlot, Glassworks.FuelSlot])
            {
                var stack = c.Slots[slot];
                if (stack.IsEmpty) continue;
                c.Slots[slot] = ItemStack.Empty;
                GiveOrDrop(s, stack, pos.Center + new Vec3d(0, 0.7, 0));
                EmitPut(stack.Id, pos.Center, taken: true);
                ShowKiln(c);
                return true;
            }
            return true;
        }
        if (Glassworks.Tints(held.Id) is var color and > 0)
        {
            if (c.Setting <= 0) return Reply(s, "Erst muss Glas im Hafen geschmolzen sein.");
            if (c.Setting2 == color) return Reply(s, "Diese Farbe hat das Glas schon.");
            if (c.Setting2 > 0) return Reply(s, "Das Glas im Hafen ist schon gefärbt. Erst ausarbeiten.");
            c.Setting2 = color;
            if (!Creative(s)) held = held.WithCount(held.Count - 1);
            SendInventory(s);
            EmitSound(Sound.HissShort, pos.Center + new Vec3d(0, 0.7, 0), 0.7f);
            ShowKiln(c);
            return true;
        }
        int at = Glassworks.Melts(held.Id) ? Glassworks.BatchSlot : FireRules.FuelSeconds(held.Id) > 0 ? Glassworks.FuelSlot : -1;
        if (at < 0) return !BlockRegistry.Exists(held.Id) && Reply(s, "In den Hafen gehören Glasgemenge, Glas und Scherben, darunter Brennstoff, zum Färben Farbe oder ein Metalloxid.");
        if (at == Glassworks.FuelSlot && Glassworks.Target(held.Id) < GlazingItems.GlassMelts) return Reply(s, "Davon wird der Ofen nicht heiß genug für Glas. Er braucht Holzkohle oder besser.");
        return PutKiln(s, c, at, ref held);
    }

    /// <summary>Legt hinein, was in der Hand ist; Farbiges stapelt sich nur mit derselben Farbe.</summary>
    private bool PutKiln(PlayerSession s, BlockContainer c, int slot, ref ItemStack held)
    {
        var at = c.Slots[slot];
        if (!at.IsEmpty && !at.SameKind(held)) return Reply(s, "Darin liegt schon etwas anderes.");
        int move = System.Math.Min(held.Count, ItemRegistry.MaxStack(held.Id) - at.Count);
        if (move <= 0) return Reply(s, "Mehr passt nicht hinein.");
        c.Slots[slot] = held.WithCount(at.Count + move);
        if (!Creative(s)) held = held.WithCount(held.Count - move);
        SendInventory(s);
        EmitPut(c.Slots[slot].Id, c.Pos.Center);
        _active.Add(c.Pos);
        ShowKiln(c);
        return true;
    }

    private bool UseLehr(PlayerSession s, BlockPos pos, bool sneak)
    {
        if (ContainerAt(pos) is not { } c) return true;
        ref var held = ref Gripped(s);
        if (!held.IsEmpty)
        {
            if (FireRules.FuelSeconds(held.Id) > 0) return PutKiln(s, c, Glassworks.FuelSlot, ref held);
            return !BlockRegistry.Exists(held.Id) && Reply(s, "In den Kühlofen kommt das fertige Stück von der Glasmacherpfeife, darunter Brennstoff.");
        }
        int slot = -1;
        for (int i = Glassworks.FirstPiece; i < c.Slots.Length; i++) // zuerst, was fertig ist
            if (!c.Slots[i].IsEmpty && (slot < 0 || c.Slots[i].Data < c.Slots[slot].Data)) slot = i;
        if (slot < 0 && !c.Slots[Glassworks.FuelSlot].IsEmpty && !c.Lit) slot = Glassworks.FuelSlot;
        if (slot < 0) return true;
        var stack = c.Slots[slot];
        if (slot != Glassworks.FuelSlot && stack.Data > 0 && !sneak) return Reply(s, $"Das Glas kühlt noch {stack.Data} Sekunden. Wer es jetzt herausholt (Umschalt), dem springt es.");
        c.Slots[slot] = ItemStack.Empty;
        var got = FromLehr(stack);
        if (got.Id == KilnIds.Cullet) EmitSound(Sound.QuenchCrack, pos.Center);
        else EmitPut(got.Id, pos.Center, taken: true);
        GiveOrDrop(s, got, pos.Center + new Vec3d(0, 0.5, 0));
        ShowKiln(c);
        return true;
    }

    /// <summary>Die Schere liegt auf der Platte bereit.</summary>
    private bool UseMarver(PlayerSession s, BlockPos pos)
    {
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        var lies = c.Slots[0];
        if (ToolItems.IsShears(held.Id) && lies.IsEmpty)
        {
            c.Slots[0] = held.WithCount(1);
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
        }
        else if (held.IsEmpty && !lies.IsEmpty)
        {
            c.Slots[0] = ItemStack.Empty;
            s.Inventory.SetSlot(s.Inventory.Selected, lies);
        }
        else return !BlockRegistry.Exists(held.Id);
        SendInventory(s);
        EmitSound(Sound.ItemMetal, pos.Center, 0.8f);
        ShowKiln(c);
        return true;
    }

    // ---------------- An der Pfeife ----------------

    private readonly Dictionary<int, (GlassStep Step, BlockPos? At, double Since)> _glassWork = new();

    internal void ForgetGlass(int player) => _glassWork.Remove(player);

    /// <summary>Beim Drücken und nach der Haltezeit je eine Nachricht, wie beim Auswaschen und Spinnen.</summary>
    internal void GlassByHand(int player, bool finish, BlockPos? at)
    {
        if (PlayerById(player) is not { Dead: false } s || s.SleepPos is not null) return;
        var pipe = s.Inventory.SelectedStack;
        if (!KilnIds.IsPipe(pipe.Id)) return;
        ushort block = at is { } p ? _world.GetBlock(p) : BlockIds.Air;
        if (at is { } reach && (!KilnIds.Is(block) || !InReach(s, reach))) return;
        var work = Glassworks.At(pipe, block);
        string? no = work.Refusal ?? GlassRefusal(s, pipe, work.Step, at, block);
        if (no is not null)
        {
            _glassWork.Remove(player);
            if (!finish && no.Length > 0) Reply(s, no);
            return;
        }
        if (!finish)
        {
            _glassWork[player] = (work.Step, at, Now);
            if (work.Step is GlassStep.Blow or GlassStep.Mold) EmitSound(Sound.Breath, s.Position + new Vec3d(0, 1.5, 0), 0.8f, 0.8f);
            return;
        }
        if (!_glassWork.Remove(player, out var began) || began.Step != work.Step || began.At != at || Now - began.Since < work.Seconds - 0.3) return;
        DoGlass(s, pipe, work, at, block);
    }

    /// <summary>Was nur der Server weiß: Hitze und Füllung des Ofens, die Schere, Platz im Kühlofen.</summary>
    private string? GlassRefusal(PlayerSession s, ItemStack pipe, GlassStep step, BlockPos? at, ushort block)
    {
        var c = at is { } p ? ContainerAt(KilnIds.Main(p, block)) : null;
        switch (step)
        {
            case GlassStep.Gather or GlassStep.Reheat:
                if (c is null || c.Temperature < Glassworks.WorkOven) return "Der Glasmacherofen ist noch nicht heiß genug.";
                if (step == GlassStep.Reheat) return null;
                if (c.Setting <= 0) return "Im Hafen ist kein flüssiges Glas.";
                if (c.Setting2 != 0 && Glassworks.FormOf(pipe) == BlownForm.Jar) return Glassworks.ClearOnly;
                return pipe.Id == KilnIds.LoadedPipe && pipe.Hue != c.Setting2 ? "Im Hafen ist Glas in einer anderen Farbe." : null;
            case GlassStep.Shear:
                return ShearsFor(s, c) < -1 ? "Dafür braucht es eine Schere, auf der Platte oder im Gepäck." : null;
            case GlassStep.Done:
                if (c is null || !c.Lit || c.Temperature < Glassworks.LehrReady) return "Der Kühlofen ist noch kalt. Darin spränge das Glas.";
                return Array.FindIndex(c.Slots, Glassworks.FirstPiece, x => x.IsEmpty) < 0 ? "Der Kühlofen ist voll." : null;
            default:
                return null;
        }
    }

    /// <summary>Wo eine Schere ist: −1 auf der Platte, sonst das Feld im Gepäck; −2, wenn keine da ist.</summary>
    private static int ShearsFor(PlayerSession s, BlockContainer? marver)
    {
        if (marver is { Kind: KilnIds.MarverKind } && ToolItems.IsShears(marver.Slots[0].Id)) return -1;
        for (int i = 0; i < s.Inventory.Size; i++)
            if (!s.Inventory.IsBagSlot(i) && ToolItems.IsShears(s.Inventory[i].Id)) return i;
        return -2;
    }

    private void DoGlass(PlayerSession s, ItemStack pipe, GlassWork work, BlockPos? at, ushort block)
    {
        var c = at is { } p ? ContainerAt(KilnIds.Main(p, block)) : null;
        var spot = at?.Center ?? s.Position + new Vec3d(0, 1.2, 0);
        int hand = s.Inventory.Selected;
        if (work.Step == GlassStep.Done)
        {
            var piece = KilnIds.Piece(Glassworks.FormOf(pipe), pipe.Hue) with { Data = Glassworks.AnnealSeconds };
            c!.Slots[Array.FindIndex(c.Slots, Glassworks.FirstPiece, x => x.IsEmpty)] = piece;
            s.Inventory.SetSlot(hand, Glassworks.Empty(Glassworks.FormOf(pipe)));
            CountMade(s, piece with { Data = 0 });
            EmitSound(Sound.PlaceGlass, spot, 0.8f, 1.1f);
        }
        else
        {
            int color = work.Step == GlassStep.Gather ? c!.Setting2 : pipe.Hue;
            if (work.Step == GlassStep.Gather && !Creative(s) && --c!.Setting <= 0) c.Setting2 = 0;
            if (work.Step == GlassStep.Shear && !Creative(s))
            {
                int shears = ShearsFor(s, c);
                if (shears >= 0) WearSlot(s, shears);
                else c!.Slots[0] = WornBy(s, c.Slots[0]);
            }
            s.Inventory.SetSlot(hand, Glassworks.After(pipe, work, block, c?.Temperature ?? 0, color));
            if (work.Step == GlassStep.Mold && at is { } mold && !KilnIds.IsIronMold(block) && !Creative(s) && (WoodMoldBreaksForTest ?? _rng.NextDouble() < KilnPack.MoldBurns))
            {
                SetSteamBlock(mold, BlockIds.Air);
                DropFromBlock(mold, new ItemStack(ItemIds.WoodAsh, 1));
                Reply(s, "Die Holzform ist ausgebrannt.");
            }
            EmitSound(work.Step switch
            {
                GlassStep.Gather => Sound.HissShort, GlassStep.Marver => Sound.StepGlass, GlassStep.Shear => Sound.DigGlass, GlassStep.Mold => Sound.HissLong, GlassStep.Handle => Sound.PlaceGlass, _ => Sound.Breath,
            }, spot, 0.6f, work.Step == GlassStep.Swing ? 0.6f : 1);
        }
        SendInventory(s);
        if (c is not null) ShowKiln(c);
    }

    /// <summary>Für Tests: statt des Zufalls.</summary>
    public bool? WoodMoldBreaksForTest { get; set; }

    /// <summary>Einmal je Sekunde: Zu kalt gewordenes Glas springt von der Pfeife, gleich in welchem Feld sie steckt.</summary>
    private void CrackColdGlass()
    {
        foreach (var s in _players.Values)
        {
            bool changed = false;
            for (int i = 0; i < s.Inventory.Size; i++) changed |= Crack(ref s.Inventory.SlotRef(i));
            changed |= Crack(ref s.OffHand);
            if (changed) SendInventory(s);

            bool Crack(ref ItemStack pipe)
            {
                if (pipe.Id != KilnIds.LoadedPipe || pipe.Data >= Glassworks.CracksBelow) return false;
                var at = s.Position + new Vec3d(0, 1.1, 0);
                SpawnDroppedItem(at, new ItemStack(KilnIds.Cullet, System.Math.Max(1, Glassworks.GathersOn(pipe))) { Hue = pipe.Hue }, RandomToss(1.2), 0.5);
                pipe = Glassworks.Empty(Glassworks.FormOf(pipe));
                EmitSound(Sound.QuenchCrack, at);
                Reply(s, "Das Glas an der Pfeife ist kalt geworden und gesprungen.");
                return true;
            }
        }
    }

    internal void KilnTick()
    {
        TickWheels();
        if (_tickCount % TicksPerSecond == 0) CrackColdGlass();
    }

    internal void ChoosePipeForm(int player, int form)
    {
        if (PlayerById(player) is not { Dead: false } s || s.Inventory.SelectedStack is not { Id: KilnIds.Pipe } pipe || form < 0 || form >= Glassworks.Forms.Length) return;
        s.Inventory.SetSlot(s.Inventory.Selected, pipe with { Extra = form });
        SendInventory(s);
    }

    // ---------------- Öfen ----------------

    private static bool StokeKiln(BlockContainer c, double rate)
    {
        while (c.BurnLeft <= 0)
        {
            var fuel = c.Slots[Glassworks.FuelSlot];
            if (fuel.IsEmpty) return false;
            c.Slots[Glassworks.FuelSlot] = fuel.WithCount(fuel.Count - 1);
            c.BurnTotal = FireRules.FuelSeconds(fuel.Id) / rate;
            c.BurnLeft += c.BurnTotal;
            c.BurningFuel = fuel.Id;
        }
        return true;
    }

    private bool IgniteKilnware(PlayerSession s, BlockPos pos, ushort block)
    {
        pos = KilnIds.Main(pos, block);
        if (ContainerAt(pos) is not { } c || c.Lit) return true;
        if (c.Slots[Glassworks.FuelSlot].IsEmpty) return Reply(s, "Erst Brennstoff hineinlegen.");
        c.Lit = true;
        c.BurnLeft = 0;
        StokeKiln(c, 1);
        LightKilnware(c);
        _active.Add(pos);
        ShowKiln(c);
        return true;
    }

    private void LightKilnware(BlockContainer c)
    {
        ushort id = _world.GetBlock(c.Pos);
        if (!KilnIds.Burns(id) || KilnIds.IsLit(id) == c.Lit) return;
        SetSteamBlock(c.Pos, KilnIds.Lit(id, c.Lit));
        if (KilnIds.IsFurnace(id) && _world.GetBlock(c.Pos.Offset(0, 1, 0)) is var top && KilnIds.IsTop(top)) SetSteamBlock(c.Pos.Offset(0, 1, 0), KilnIds.Lit(top, c.Lit));
    }

    /// <summary>Im Takt der Maschinen: Glasmacherofen und Kühlofen.</summary>
    private void TickKilnware(BlockContainer c, double dt)
    {
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        if (c.Lit)
        {
            c.BurnLeft -= dt;
            if (!StokeKiln(c, 1)) (c.Lit, c.BurnLeft, c.BurnTotal) = (false, 0, 0);
        }
        LightKilnware(c);
        if (c.Kind == KilnIds.FurnaceKind) TickGlassFurnace(c, dt);
        else TickLehr(c, dt);
        ShowKiln(c);
        if (!c.Lit && c.Temperature < Heat.Ambient + 5) { c.Temperature = Heat.Ambient; _active.Remove(c.Pos); }
    }

    private static void TickGlassFurnace(BlockContainer c, double dt)
    {
        double target = c.Lit ? Glassworks.Target(c.BurningFuel) : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? Glassworks.HeatTau : Glassworks.OvenCoolTau);
        ref var batch = ref c.Slots[Glassworks.BatchSlot];
        if (c.Temperature < GlazingItems.GlassMelts) return;
        for (double left = dt; left > 0 && !batch.IsEmpty && c.Setting + Glassworks.Units(batch.Id) <= Glassworks.PotHolds;)
        {
            int color = batch.Id == KilnIds.Cullet ? batch.Hue : 0;
            if (c.Setting > 0 && color > 0 && color != c.Setting2) return; // farbige Scherben nur zu Glas derselben Farbe
            double need = (1 - c.Progress) * Glassworks.MeltSeconds;
            if (left < need) { c.Progress += left / Glassworks.MeltSeconds; return; }
            left -= need;
            c.Progress = 0;
            if (c.Setting == 0) c.Setting2 = color;
            c.Setting += Glassworks.Units(batch.Id);
            batch = batch.WithCount(batch.Count - 1);
        }
    }

    private void TickLehr(BlockContainer c, double dt)
    {
        double target = c.Lit ? Glassworks.LehrTarget : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? Glassworks.LehrHeatTau : Glassworks.LehrCoolTau);
        c.Timer += dt;
        int seconds = (int)c.Timer;
        c.Timer -= seconds;
        for (int i = Glassworks.FirstPiece; i < c.Slots.Length; i++)
        {
            ref var piece = ref c.Slots[i];
            if (piece.IsEmpty || piece.Data <= 0) continue;
            if (c.Temperature < Glassworks.LehrCracks)
            {
                piece = Shattered(piece);
                EmitSound(Sound.QuenchCrack, c.Pos.Center);
            }
            else piece = piece with { Data = System.Math.Max(0, piece.Data - seconds) };
        }
    }

    // ---------------- Anzeige ----------------

    private ItemStack[] KilnDisplay(BlockContainer c) => c.Kind switch
    {
        KilnIds.WheelKind => WheelDisplay(c),
        KilnIds.MarverKind => c.IsEmpty ? [] : [c.Slots[0]],
        _ => c.IsEmpty && !c.Lit && c.Setting == 0 && c.Temperature < 60 ? [] : Glassworks.Marker(c.Lit, c.Temperature, c.Setting, c.Setting2, c.Slots),
    };

    private void ShowKiln(BlockContainer c)
    {
        if (_catchingUp) return; // das holt TickDisplays nach
        var items = KilnDisplay(c);
        bool had = _shown.TryGetValue(c.Pos, out var old);
        if (items.Length == 0 && !had || had && SameDisplay(old!, items)) return;
        if (items.Length == 0) _shown.Remove(c.Pos);
        else _shown[c.Pos] = items;
        SendToAll(new DisplayMsg(c.Pos, items));
    }

    // ---------------- Greifer und Trichter ----------------

    /// <summary>Felder des Kühlofens, deren Glas durch ist.</summary>
    private static IEnumerable<int> CooledIn(BlockContainer c) => Enumerable.Range(Glassworks.FirstPiece, Glassworks.LehrPieces).Where(i => !c.Slots[i].IsEmpty && c.Slots[i].Data <= 0);

    private void KilnTaken(BlockContainer c)
    {
        if (c.Kind == KilnIds.WheelKind && c.Slots[PotteryWheel.OutSlot].IsEmpty) (c.Setting, c.Phase, c.Progress, c.Progress2) = (0, 0, 0, 0);
        ShowKiln(c);
    }

    private ItemStack FeedKiln(BlockContainer c, ItemStack stack)
    {
        for (int slot = 0; slot < c.Slots.Length; slot++)
        {
            if (!ContainerRules.Accepts(c.Kind, slot, stack.Id)) continue;
            var at = c.Slots[slot];
            if (!at.IsEmpty && (!at.SameKind(stack) || at.Count >= ItemRegistry.MaxStack(stack.Id))) return stack;
            c.Slots[slot] = stack.WithCount(at.Count + 1);
            _active.Add(c.Pos);
            ShowKiln(c);
            return stack.WithCount(stack.Count - 1);
        }
        return stack;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Stand eines Ofens oder der Platte.</summary>
    public (ItemStack[] Slots, double Temperature, int Units, int Color, bool Lit)? KilnForTest(BlockPos pos)
    {
        (ItemStack[], double, int, int, bool)? found = null;
        RunOnTick(() => { if (KilnIds.IsWorks(_world.GetBlock(pos)) && ContainerAt(pos) is { } c) found = ([.. c.Slots], c.Temperature, c.Setting, c.Setting2, c.Lit); });
        return found;
    }

    public void SetKilnForTest(BlockPos pos, double temperature, int units = 0, int color = 0, bool lit = true, params ItemStack[] slots) => RunOnTick(() =>
    {
        if (!KilnIds.IsWorks(_world.GetBlock(pos)) || ContainerAt(pos) is not { } c) return;
        (c.Temperature, c.Lit) = (temperature, lit);
        if (c.Kind == KilnIds.FurnaceKind) (c.Setting, c.Setting2) = (units, color);
        for (int i = 0; i < slots.Length && i < c.Slots.Length; i++) c.Slots[i] = slots[i];
        if (lit && c.BurnLeft <= 0) (c.BurnLeft, c.BurnTotal, c.BurningFuel) = (600, 600, ItemIds.Charcoal);
        LightKilnware(c);
        _active.Add(pos);
        ShowKiln(c);
    });

    /// <summary>Für Tests: so viele Sekunden Feuer auf einmal.</summary>
    public void RunKilnForTest(BlockPos pos, double seconds) => RunOnTick(() =>
    {
        if (KilnIds.Burns(_world.GetBlock(pos)) && ContainerAt(pos) is { } c)
            for (; seconds > 0; seconds -= 0.5) TickKilnware(c, System.Math.Min(0.5, seconds));
    });

    /// <summary>Für Tests und den Probelauf: ein Gerät mit allen Feldern hinstellen.</summary>
    public void BuildKilnForTest(BlockPos pos, KilnPart part, int facing) => RunOnTick(() =>
    {
        ushort id = KilnIds.Make(part, 0, facing);
        SetSteamBlock(pos, id);
        KilnPlaced(pos, id);
    });
}
