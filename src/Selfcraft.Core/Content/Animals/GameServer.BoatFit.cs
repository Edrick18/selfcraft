using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Der Ausbau eines Boots: was auf den Stellplätzen steht, die Schilde und wer an den Pfosten steht (<see cref="BoatFittings"/>).</summary>
internal sealed class BoatFit(BoatKind kind)
{
    public ItemStack[] Items { get; } = new ItemStack[BoatFittings.Slots(kind)];
    public ItemStack[] Shields { get; } = new ItemStack[BoatFittings.ShieldPlaces(kind)];

    /// <summary>
    /// Truhen, Kisten und Körbe haben ihre eigenen Felder. Jede Ladung ist ein Ding nur für die Fenster des Servers: eigene Kennung unter null, es steht nicht in der
    /// Liste aller Dinge und geht nie als solches übers Netz.
    /// </summary>
    public ServerEntity?[] Cargo { get; } = new ServerEntity?[BoatFittings.Slots(kind)];

    /// <summary>Kennung des Tiers an diesem Pfosten, 0: keins.</summary>
    public int[] Tied { get; } = new int[BoatFittings.Slots(kind)];

    /// <summary>Beim Zerlegen schon herausgegeben.</summary>
    public bool Taken { get; set; }

    public ushort ItemAt(int slot) => slot >= 0 && slot < Items.Length && !Items[slot].IsEmpty ? Items[slot].Id : (ushort)0;
}

/// <summary>An welchem Boot und Pfosten ein Tier steht, und wie viele Stellplätze es dahinter belegt.</summary>
internal readonly record struct Berth(int Boat, int Post, int Rows);

/// <summary>Der Ausbau eines Boots im Spielstand.</summary>
public sealed class SavedFit
{
    /// <summary>Nummer des Boots in diesem Spielstand; die Tiere an Bord nennen sie (<see cref="SavedAnimal.Berth"/>).</summary>
    public int Key { get; set; }
    public List<SavedContainer.SavedStack> Items { get; set; } = [];
    public List<SavedContainer.SavedStack>? Shields { get; set; }
    public List<List<SavedContainer.SavedStack>?>? Cargo { get; set; }
}

// Segelboot und Floß frei beladen (Content/Animals/BoatFittings.cs)
public sealed partial class GameServer
{
    // ---------------- Kennungen der Ladung ----------------

    private const int CargoSlots = 16;

    private static int CargoId(int boat, int slot) => -(boat * CargoSlots + slot) - 1;

    /// <summary>Ein Ding in der Welt, oder bei einer Kennung unter null die Truhe, Kiste oder der Korb an Bord.</summary>
    private ServerEntity? Holding(int id)
    {
        if (id >= 0) return _entities.Get(id);
        int code = -(id + 1);
        return _entities.Get(code / CargoSlots) is { Removed: false, Boat: { } ride } && code % CargoSlots < ride.Fit.Cargo.Length ? ride.Fit.Cargo[code % CargoSlots] : null;
    }

    /// <summary>Alle Dinge der Welt, dazu die Ladung auf den Booten.</summary>
    private IEnumerable<ServerEntity> WithCargo()
    {
        foreach (var e in _entities.All)
        {
            yield return e;
            if (e is not { Removed: false, Boat: { } ride }) continue;
            foreach (var c in ride.Fit.Cargo)
                if (c is not null) yield return c;
        }
    }

    private static ServerEntity NewCargo(ServerEntity e, int slot, ItemStack item)
    {
        var body = new EntityBody(0.25, 0.5) { Position = e.Body.Position };
        // die Stelle liegt weit unter der Welt: Kein Block mit Inhalt wird je mit ihr verwechselt
        var hold = new BlockContainer(new BlockPos(0, -1_000_000, 0), ContainerRules.KindOf(item.Id));
        if (hold.Kind == ContainerKind.Crate) hold.Setting2 = item.Data;
        return new ServerEntity(CargoId(e.Id, slot), EntityKind.Boat, body) { Boat = e.Boat, Loot = hold };
    }

    private static ContainerMsg CargoState(ServerEntity cargo) => new(cargo.Loot!.Kind, default, (ItemStack[])cargo.Loot.Slots.Clone(), false, 0, 0);

    // ---------------- Stellen und Herunternehmen ----------------

    internal void UseBoatSlot(int player, BoatSlotMsg m)
    {
        if (PlayerById(player) is not { Dead: false, SleepPos: null } s) return;
        if (_entities.Get(m.Boat) is not { Removed: false, Boat: { Finished: true } ride } e || !ReachesBoat(s, ride) && s.Boat != e) return;
        if (!WithHim(s, e) && !MayHandle(s, e.Body.Position, ClaimRight.Use)) return;
        if (m.Slot >= BoatFittings.ShieldCode) { UseShieldPlace(s, e, ride, m.Slot - BoatFittings.ShieldCode, m.Sneak); return; }
        int slot = m.Slot;
        if (slot >= ride.Fit.Items.Length) return;
        var held = s.Inventory.SelectedStack;
        ushort there = ride.Fit.ItemAt(slot);
        if (there == 0) PutOnSlot(s, e, ride, slot, held);
        else if (m.Sneak) { if (held.IsEmpty) TakeOffSlot(s, e, ride, slot); }
        else if (there == AnimalIds.TiePost) UseTiePost(s, e, ride, slot, held);
        else if (ride.Fit.Cargo[slot] is { } cargo)
        {
            if (IsViewing(s, cargo.Id)) CloseLoot(s, cargo.Id);
            else if (m.Beside) Beside(s, () => OpenLoot(s, cargo));
            else OpenLoot(s, cargo);
        }
    }

    private void PutOnSlot(PlayerSession s, ServerEntity e, BoatRide ride, int slot, ItemStack held)
    {
        if (held.IsEmpty || !BoatFittings.Fits(ride.Def.Kind, slot, held.Id)) return;
        if (BeastOn(ride, slot) is not null) { Reply(s, "Dort steht ein Tier."); return; }
        if (ride.Def.Kind == BoatKind.Raft && BoatFittings.SeatOf(ride.Def.Kind, slot) is >= 0 and var seat && ride.Riders[seat] != 0) { Reply(s, "Dort sitzt jemand."); return; }
        var item = s.Inventory.Take(s.Inventory.Selected, 1);
        SetSlot(e, ride, slot, item);
        SendInventory(s);
        EmitSound(Sound.PlaceWood, SlotPlace(ride, slot));
        ride.Still = 0;
        ShowFit(e);
    }

    private static void SetSlot(ServerEntity e, BoatRide ride, int slot, ItemStack item)
    {
        ride.Fit.Items[slot] = item;
        ride.Fit.Cargo[slot] = !item.IsEmpty && BoatFittings.IsLoad(item.Id) ? NewCargo(e, slot, item) : null;
    }

    private void TakeOffSlot(PlayerSession s, ServerEntity e, BoatRide ride, int slot)
    {
        var item = ride.Fit.Items[slot];
        int seat = BoatFittings.SeatOf(ride.Def.Kind, slot);
        if (item.Id == AnimalIds.BoatSeat && ride.Riders[seat] != 0) { Reply(s, "Dort sitzt jemand."); return; }
        if (ride.Fit.Tied[slot] != 0) { Reply(s, "Hier ist noch ein Tier angebunden."); return; }
        if (ride.Fit.Cargo[slot] is { } cargo)
        {
            if (cargo.Loot is { IsEmpty: false }) { Reply(s, $"{ItemRegistry.Get(item.Id).Name}: erst ausräumen."); return; }
            CloseViewers(cargo.Id);
            if (cargo.Loot is { Kind: ContainerKind.Crate, Setting2: var label }) item = item with { Data = label };
        }
        SetSlot(e, ride, slot, ItemStack.Empty);
        GiveOrDrop(s, item, SlotPlace(ride, slot), send: false);
        SendInventory(s);
        EmitSound(Sound.PlaceWood, SlotPlace(ride, slot), 0.8f, 0.85f);
        ride.Still = 0;
        ShowFit(e);
    }

    private void UseShieldPlace(PlayerSession s, ServerEntity e, BoatRide ride, int place, bool sneak)
    {
        if (place >= ride.Fit.Shields.Length) return;
        var held = s.Inventory.SelectedStack;
        var there = ride.Fit.Shields[place];
        var at = Boats.ToWorld(ride.Hull.Position, ride.Hull.Yaw, BoatFittings.ShieldAt(place).At);
        if (there.IsEmpty)
        {
            if (held.IsEmpty || ItemRegistry.Shield(held.Id) is null) return;
            ride.Fit.Shields[place] = s.Inventory.Take(s.Inventory.Selected, 1);
            EmitPut(held.Id, at);
        }
        else if (sneak && held.IsEmpty)
        {
            ride.Fit.Shields[place] = ItemStack.Empty;
            GiveOrDrop(s, there, at, send: false);
            EmitPut(there.Id, at, taken: true);
        }
        else return;
        SendInventory(s);
        ride.Still = 0;
        ShowFit(e);
    }

    private static Vec3d SlotPlace(BoatRide ride, int slot) => Boats.ToWorld(ride.Hull.Position, ride.Hull.Yaw, BoatFittings.SlotAt(ride.Def.Kind, slot) + new Vec3d(0, 0.3, 0));

    /// <summary>Ein Boot ist fertig gebaut: Die Bänke, für die es Bretter bekam, stehen darin.</summary>
    private static void FirstFit(ServerEntity e)
    {
        var ride = e.Boat!;
        if (ride.Def.Kind != BoatKind.SailBoat) return;
        foreach (int slot in BoatFittings.FirstSeats) SetSlot(e, ride, slot, new ItemStack(AnimalIds.BoatSeat, 1));
    }

    // ---------------- Sitze ----------------

    /// <summary>Kann sich jemand dorthin setzen: Die Bank steht, der Platz ist frei, und im Ausguck hängen Webleinen?</summary>
    private static bool SeatOpen(BoatRide ride, int seat) => ride.Riders[seat] == 0 && (!ride.Def.IsCrow(seat) || (ride.Flags & BoatFlags.Ratlines) != 0)
        && BoatFittings.SeatStands(ride.Def.Kind, seat, ride.Fit.ItemAt);

    /// <summary>Der erste freie Sitz; in den Mast klettert man erst vom Boot aus. −1: keiner.</summary>
    private static int OpenSeat(BoatRide ride)
    {
        for (int i = 0; i < ride.Riders.Length; i++)
            if (!ride.Def.IsCrow(i) && SeatOpen(ride, i)) return i;
        return -1;
    }

    // ---------------- Tiere an Bord ----------------

    /// <summary>
    /// Rechtsklick auf den Pfosten: Mit leerer Hand bindet man das Tier los, sonst das an, das man am Seil führt; mit einem Seil in der Hand das nächste zahme Tier,
    /// auch ein Reittier.
    /// </summary>
    private void UseTiePost(PlayerSession s, ServerEntity e, BoatRide ride, int post, ItemStack held)
    {
        if (TiedAt(ride, post) is { } there)
        {
            if (held.IsEmpty || held.Id is ItemIds.Halter or ItemIds.Rope) Untie(s, there);
            return;
        }
        var beast = _entities.All.FirstOrDefault(a => a is { Removed: false, Brain: not null, Berth: null } && a.LedBy == s.Id);
        bool roped = false;
        if (beast is null && held.Id == ItemIds.Rope)
        {
            beast = _entities.All.Where(a => a is { Removed: false, Brain.Tame: true, Berth: null } && a.PulledBy is null && a.LedBy is null && a.Work == DraftWork.None && BoatFittings.RowsFor(a.Kind, a.Brain!.Variant) > 0
                    && (a.Body.Position - s.Position).Length < TieReach)
                .MinBy(a => (a.Body.Position - s.Position).Length);
            roped = beast is not null;
        }
        if (beast is null) { Reply(s, "Führ ein Tier am Halfter her, oder nimm ein Seil in die Hand und stell dich zu deinem zahmen Tier."); return; }
        Tie(s, e, ride, post, beast, roped);
    }

    /// <summary>So nah muss das Tier beim Anbinden stehen (Blöcke).</summary>
    private const double TieReach = 7;

    private void Tie(PlayerSession s, ServerEntity e, BoatRide ride, int post, ServerEntity beast, bool roped)
    {
        var b = beast.Brain!;
        string name = Livestock.Name(beast.Kind, b.Variant);
        int rows = BoatFittings.RowsFor(beast.Kind, b.Variant);
        if (rows == 0) { Reply(s, $"{name}: kommt nicht mit an Bord."); return; }
        if ((beast.Body.Position - s.Position).Length > TieReach) { Reply(s, $"{name}: zu weit weg."); return; }
        if (MountOf(beast) is { } m && !MayUseMount(s, m)) { DenyMount(s); return; }
        if (RiderOf(beast.Id) is not null || PassengerOf(beast.Id) is not null) { Reply(s, "Da sitzt noch jemand darauf."); return; }
        if (beast.Gear is not null || beast.Work != DraftWork.None) { Reply(s, $"{name}: erst abspannen."); return; }
        if (beast.Care.DownUntil > 0) { Reply(s, $"{name}: liegt verletzt am Boden."); return; }
        if (post % BoatFittings.Rows < rows) { Reply(s, $"{name}: Hinter dem Pfosten ist nicht genug Platz, setz ihn weiter nach vorn."); return; }
        foreach (int slot in BoatFittings.Covered(post, rows))
            if (ride.Fit.ItemAt(slot) != 0 || BeastOn(ride, slot) is not null)
            {
                Reply(s, rows > 1 ? "Hinter dem Pfosten müssen zwei Stellplätze frei sein." : "Hinter dem Pfosten muss der Stellplatz frei sein.");
                return;
            }
        if (roped)
        {
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
        }
        if (beast.LedBy is not null) Lead(beast, null);
        beast.RopedAboard = roped;
        CloseViewers(beast.Id);
        Moor(e, ride, post, beast, rows);
        EmitSound(Sound.Halter, beast.Body.Position + new Vec3d(0, 0.8, 0));
        ShowFit(e);
    }

    private static void Moor(ServerEntity e, BoatRide ride, int post, ServerEntity beast, int rows)
    {
        beast.Berth = new Berth(e.Id, post, rows);
        ride.Fit.Tied[post] = beast.Id;
        ride.Still = 0;
        PlaceAboard(ride, beast);
    }

    private static void PlaceAboard(BoatRide ride, ServerEntity beast)
    {
        if (beast.Berth is not { } at) return;
        beast.Body.Position = Boats.ToWorld(ride.Hull.Position, ride.Hull.Yaw, BoatFittings.BeastAt(at.Post, at.Rows));
        beast.Body.Velocity = Vec3d.Zero;
        beast.Yaw = (float)ride.Hull.Yaw;
        if (beast.Brain is not { } b) return;
        b.Beast.FallTop = null; // ein Boot fällt sanft
        (b.WanderTarget, b.FleeTime, b.Fleeing, b.TargetPlayer) = (null, 0, false, null);
    }

    /// <summary>Das Tier an diesem Pfosten; ist es nicht mehr da (tot), wird der Pfosten frei.</summary>
    private ServerEntity? TiedAt(BoatRide ride, int post)
    {
        if (ride.Fit.Tied[post] is not (not 0 and var id)) return null;
        if (_entities.Get(id) is { Removed: false, Berth: { } at } beast && at.Post == post && _entities.Get(at.Boat)?.Boat == ride) return beast;
        ride.Fit.Tied[post] = 0;
        return null;
    }

    /// <summary>Das Tier, das auf diesem Stellplatz steht (angebunden ist es an einem Pfosten davor).</summary>
    private ServerEntity? BeastOn(BoatRide ride, int slot)
    {
        for (int post = slot + 1; post <= slot + 2 && post < ride.Fit.Tied.Length && post / BoatFittings.Rows == slot / BoatFittings.Rows; post++)
            if (TiedAt(ride, post) is { Berth: { } at } beast && post - slot <= at.Rows) return beast;
        return null;
    }

    private bool AnyoneTied(BoatRide ride)
    {
        for (int i = 0; i < ride.Fit.Tied.Length; i++)
            if (TiedAt(ride, i) is not null) return true;
        return false;
    }

    /// <summary>Steht dieses Tier an Bord? Dann führt es das Boot, und es tut nichts als warten.</summary>
    private bool StandsAboard(ServerEntity e)
    {
        if (e.Berth is not { } at) return false;
        if (_entities.Get(at.Boat) is not { Removed: false, Boat: { } ride } || ride.Fit.Tied[at.Post] != e.Id) { e.Berth = null; return false; } // das Boot ist weg: Es ist frei
        PlaceAboard(ride, e);
        return true;
    }

    /// <summary>Losbinden: ans Ufer neben dem Boot. Ohne Ufer bleibt es an Bord, im tiefen Wasser wäre es verloren.</summary>
    private void Untie(PlayerSession s, ServerEntity beast)
    {
        if (beast.Berth is not { } at || _entities.Get(at.Boat) is not { Boat: { } ride } e) return;
        if (MountOf(beast) is { } m && !MayUseMount(s, m)) { DenyMount(s); return; }
        string name = Livestock.Name(beast.Kind, beast.Brain!.Variant);
        if (LandingFor(ride, beast) is not { } spot) { Reply(s, $"{name}: Hier ist kein Ufer in der Nähe."); return; }
        GoAshore(ride, beast, spot);
        if (beast.Harnessed) Lead(beast, s);
        if (beast.RopedAboard) GiveOrDrop(s, ItemIds.Rope, 1, s.Position);
        beast.RopedAboard = false;
        EmitSound(Sound.Halter, spot + new Vec3d(0, 0.8, 0), 0.8f, 0.9f);
        ShowFit(e);
    }

    private static void GoAshore(BoatRide ride, ServerEntity beast, Vec3d spot)
    {
        if (beast.Berth is { } at && ride.Fit.Tied[at.Post] == beast.Id) ride.Fit.Tied[at.Post] = 0;
        beast.Berth = null;
        beast.Body.Position = spot;
        beast.Body.Velocity = Vec3d.Zero;
        if (beast.Brain is { } b) b.Beast.FallTop = null;
    }

    /// <summary>So weit neben dem Boot geht ein Tier noch an Land (Blöcke vom Rumpf).</summary>
    private const double LandingReach = 3.5;

    /// <summary>Fester Boden am Boot, auf dem dieses Tier Platz hat, der nächste zuerst; null: ringsum nur Wasser.</summary>
    private Vec3d? LandingFor(BoatRide ride, ServerEntity beast)
    {
        var from = beast.Body.Position;
        double top = ride.Hull.Position.Y + ride.Def.Draft, half = beast.Def!.HalfWidth;
        int r = (int)System.Math.Ceiling(ride.Def.HalfLength + LandingReach), level = (int)System.Math.Floor(top);
        var mid = ride.Hull.Position.ToBlockPos();
        Vec3d? spot = null;
        double best = double.MaxValue;
        for (int dx = -r; dx <= r; dx++)
        for (int dz = -r; dz <= r; dz++)
        {
            var at = new Vec3d(mid.X + dx + 0.5, 0, mid.Z + dz + 0.5);
            double gap = HullGap(ride, at), far = Flat(at - from);
            if (gap < half + 0.1 || gap > LandingReach || far >= best) continue;
            for (int y = level + 2; y >= level - 1; y--)
            {
                var feet = at with { Y = y };
                if (!StandsAt(feet, half, beast.Def!.Height)) continue;
                (best, spot) = (far, feet);
                break;
            }
        }
        return spot;
    }

    /// <summary>Hat ein Tier dieser Breite hier Boden unter sich, kein Wasser an den Beinen und nichts Festes im Leib?</summary>
    private bool StandsAt(Vec3d feet, double half, double height)
    {
        if (BlockRegistry.IsLiquid(_world.GetBlock(feet.ToBlockPos()))) return false;
        var body = new EntityBody(half, height) { Position = feet };
        return !body.Collides(_world, feet) && body.Collides(_world, feet with { Y = feet.Y - 0.1 });
    }

    // ---------------- Takt, Zerlegen ----------------

    /// <summary>Mit dem Boot bewegt sich, was darauf steht.</summary>
    private void CarryFit(ServerEntity e, BoatRide ride)
    {
        for (int i = 0; i < ride.Fit.Items.Length; i++)
        {
            if (ride.Fit.Cargo[i] is { } cargo) cargo.Body.Position = ride.Hull.Position;
            if (ride.Fit.Tied[i] == 0) continue;
            if (TiedAt(ride, i) is { } beast) PlaceAboard(ride, beast);
            else ShowFit(e); // gestorben: der Pfosten ist frei
        }
    }

    /// <summary>Was dem Zerlegen im Weg steht, oder null.</summary>
    private string? FitInTheWay(BoatRide ride)
    {
        if (AnyoneTied(ride)) return "An Bord ist noch ein Tier angebunden.";
        for (int i = 0; i < ride.Fit.Cargo.Length; i++)
            if (ride.Fit.Cargo[i]?.Loot is { IsEmpty: false }) return $"{ItemRegistry.Get(ride.Fit.Items[i].Id).Name} an Bord: erst ausräumen.";
        return null;
    }

    /// <summary>
    /// Was beim Zerlegen vom Ausbau zurückkommt. Die ersten vier Bänke stecken in den Planken: Stehen mehr darin, gibt es die übrigen als Bank; fehlt eine, fehlen ihre
    /// Bretter unter den Teilen.
    /// </summary>
    private static List<ItemStack> TakeFit(BoatRide ride)
    {
        var back = new List<ItemStack>();
        if (ride.Fit.Taken) return back; // schon ausgebaut, ehe das Boot verschwindet
        ride.Fit.Taken = true;
        int seats = 0;
        for (int i = 0; i < ride.Fit.Items.Length; i++)
        {
            var item = ride.Fit.Items[i];
            if (item.IsEmpty) continue;
            if (item.Id == AnimalIds.BoatSeat) seats++;
            else back.Add(ride.Fit.Cargo[i]?.Loot is { Kind: ContainerKind.Crate, Setting2: var label } ? item with { Data = label } : item);
            ride.Fit.Items[i] = ItemStack.Empty;
            ride.Fit.Cargo[i] = null;
        }
        back.AddRange(ride.Fit.Shields.Where(x => !x.IsEmpty));
        System.Array.Clear(ride.Fit.Shields);
        int first = ride.Def.Kind == BoatKind.SailBoat ? BoatFittings.FirstSeats.Length : 0;
        if (seats > first) back.Add(new ItemStack(AnimalIds.BoatSeat, seats - first));
        int missing = (first - seats) * BoatFittings.SeatBoards;
        for (int i = ride.Parts.Count - 1; i >= 0 && missing > 0; i--)
        {
            var part = ride.Parts[i];
            if (!Recipes.Accepts(Recipes.AnyBoard, part.Id) && part.Id != Recipes.AnyBoard) continue;
            int less = System.Math.Min(missing, part.Count);
            missing -= less;
            if (less == part.Count) ride.Parts.RemoveAt(i);
            else ride.Parts[i] = part.WithCount(part.Count - less);
        }
        return back;
    }

    /// <summary>
    /// Das Boot verschwindet, ohne dass jemand es ordentlich ausgeräumt hat: Alles, was noch darauf ist, liegt danach da, und die Tiere stehen am Ufer oder schwimmen.
    /// </summary>
    private void SpillFit(ServerEntity e)
    {
        var ride = e.Boat!;
        var at = ride.Hull.Position + new Vec3d(0, ride.Def.Draft + 0.3, 0);
        for (int i = 0; i < ride.Fit.Tied.Length; i++)
            if (TiedAt(ride, i) is { } beast)
            {
                if (beast.RopedAboard) SpawnDroppedItem(at, new ItemStack(ItemIds.Rope, 1), RandomToss(1), 0.5);
                beast.RopedAboard = false;
                GoAshore(ride, beast, LandingFor(ride, beast) ?? beast.Body.Position);
            }
        for (int i = 0; i < ride.Fit.Items.Length; i++)
        {
            if (ride.Fit.Cargo[i] is not { Loot: { } hold } cargo) continue;
            CloseViewers(cargo.Id);
            foreach (var stack in hold.Slots.Concat(hold.Spill ?? []))
                if (!stack.IsEmpty) SpawnDroppedItem(at, stack, RandomToss(1), 0.5);
        }
        foreach (var item in TakeFit(ride)) SpawnDroppedItem(at, item, RandomToss(1), 0.5);
    }

    // ---------------- Melden ----------------

    private static BoatFitMsg FitOf(ServerEntity e) => new(e.Id, [.. e.Boat!.Fit.Items.Select(x => x.IsEmpty ? (ushort)0 : x.Id)],
        [.. e.Boat.Fit.Shields.Select(x => x.IsEmpty ? (ushort)0 : x.Id)], (int[])e.Boat.Fit.Tied.Clone());

    private void ShowFit(ServerEntity e) => SendToKnowing(e.Id, FitOf(e));

    // ---------------- Spielstand ----------------

    private static SavedFit? SaveFit(ServerEntity e) => e.Boat is not { Fit: { Items.Length: > 0 } fit } ? null : new SavedFit
    {
        Key = e.Id,
        Items = [.. fit.Items.Select(StackFor)],
        Shields = fit.Shields.Any(x => !x.IsEmpty) ? [.. fit.Shields.Select(StackFor)] : null,
        Cargo = fit.Cargo.Any(c => c is not null) ? [.. fit.Cargo.Select(c => c?.Loot is { } hold ? hold.Slots.Concat(hold.Spill ?? []).Select(StackFor).ToList() : null)] : null,
    };

    private static SavedContainer.SavedStack StackFor(ItemStack x) => new() { Id = x.IsEmpty ? (ushort)0 : x.Id, Count = x.Count, Data = x.Data, Extra = x.Extra, Hue = x.Hue };

    /// <summary>Der Ausbau aus dem Spielstand; ein Boot aus älteren hat seine vier Bänke.</summary>
    private void LoadFit(ServerEntity e, SavedFit? saved)
    {
        var ride = e.Boat!;
        if (saved is null)
        {
            if (ride.Finished) FirstFit(e);
            return;
        }
        for (int i = 0; i < ride.Fit.Items.Length && i < saved.Items.Count; i++)
        {
            if (StackFrom(saved.Items[i]) is not { IsEmpty: false } item || !BoatFittings.Fits(ride.Def.Kind, i, item.Id)) continue;
            SetSlot(e, ride, i, item);
            if (ride.Fit.Cargo[i]?.Loot is { } hold && saved.Cargo is { } cargo && i < cargo.Count) LoadHold(hold, cargo[i]);
        }
        for (int i = 0; i < ride.Fit.Shields.Length && i < (saved.Shields?.Count ?? 0); i++) ride.Fit.Shields[i] = StackFrom(saved.Shields![i]);
        _fitKeys[saved.Key] = e;
    }

    private static ItemStack StackFrom(SavedContainer.SavedStack x) =>
        x.Id != 0 && x.Count > 0 && ItemRegistry.Known(x.Id) ? new ItemStack(Stoves.UpgradeItem(x.Id), x.Count, x.Data, x.Extra) { Hue = x.Hue } : ItemStack.Empty;

    /// <summary>Nur beim Laden: welches Boot welche Nummer im Spielstand hatte, und wer an Bord stand.</summary>
    private readonly Dictionary<int, ServerEntity> _fitKeys = new();
    private readonly List<(ServerEntity Beast, int[] Berth)> _boarders = new();

    /// <summary>Nach dem Laden aller Dinge: die Tiere zurück an ihre Pfosten. Passt etwas nicht mehr, bleibt das Tier, wo es gespeichert ist.</summary>
    private void BoardAfterLoad()
    {
        foreach (var (beast, at) in _boarders)
        {
            if (at is not [var key, var post, var roped] || !_fitKeys.TryGetValue(key, out var e)) continue;
            var ride = e.Boat!;
            int rows = BoatFittings.RowsFor(beast.Kind, beast.Brain!.Variant);
            if (post < 0 || post >= ride.Fit.Items.Length || ride.Fit.ItemAt(post) != AnimalIds.TiePost || ride.Fit.Tied[post] != 0 || rows == 0 || post % BoatFittings.Rows < rows) continue;
            beast.RopedAboard = roped != 0;
            Moor(e, ride, post, beast, rows);
        }
        _boarders.Clear();
        _fitKeys.Clear();
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Der Ausbau eines Boots: was auf jedem Stellplatz steht, die Schilde und die Tiere an den Pfosten.</summary>
    public (ushort[] Items, ushort[] Shields, int[] Tied)? FitForTest(int boat)
    {
        (ushort[], ushort[], int[])? result = null;
        RunOnTick(() => { if (_entities.Get(boat) is { Removed: false, Boat: not null } e && FitOf(e) is var f) result = (f.Items, f.Shields, f.Tied); });
        return result;
    }

    /// <summary>Etwas auf einen Stellplatz stellen, mit Inhalt; 0 räumt ihn leer.</summary>
    public void SetFitForTest(int boat, int slot, ItemStack item, params ItemStack[] inside) => RunOnTick(() =>
    {
        if (_entities.Get(boat) is not { Removed: false, Boat: { } ride } e) return;
        SetSlot(e, ride, slot, item);
        if (ride.Fit.Cargo[slot]?.Loot is { } hold) inside.CopyTo(hold.Slots, 0);
        ShowFit(e);
    });

    public void SetShieldForTest(int boat, int place, ItemStack shield) => RunOnTick(() =>
    {
        if (_entities.Get(boat) is not { Removed: false, Boat: { } ride } e) return;
        ride.Fit.Shields[place] = shield;
        ShowFit(e);
    });

    public ItemStack[] CargoForTest(int boat, int slot)
    {
        ItemStack[] result = [];
        RunOnTick(() => { if (Holding(CargoId(boat, slot))?.Loot is { } hold) result = (ItemStack[])hold.Slots.Clone(); });
        return result;
    }

    /// <summary>Ein leeres Boot an eine andere Stelle setzen.</summary>
    public void MoveBoatForTest(int boat, Vec3d to) => RunOnTick(() =>
    {
        if (_entities.Get(boat) is not { Removed: false, Boat: { } ride } e) return;
        ride.Hull.Position = e.Body.Position = to with { Y = ride.Hull.Position.Y };
        ride.Still = 0;
    });

    /// <summary>Ein Tier an einen Pfosten stellen.</summary>
    public void MoorForTest(int boat, int post, int beast) => RunOnTick(() =>
    {
        if (_entities.Get(boat) is not { Removed: false, Boat: { } ride } e || _entities.Get(beast) is not { Removed: false, Brain: { } b } a) return;
        b.Tame = true;
        Moor(e, ride, post, a, BoatFittings.RowsFor(a.Kind, b.Variant));
        ShowFit(e);
    });
}
