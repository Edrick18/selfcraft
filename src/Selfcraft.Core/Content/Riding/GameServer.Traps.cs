using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Fallen für Landtiere (Content/Riding/Traps.cs): aufstellen und beködern, Tiere anlocken, fangen, tragen und freilassen. Die gestellten Fallen und die
// Gefangenen stehen im Stand des Pakets; die volle Falle in der Hand trägt ihre Nummer in ItemStack.Extra.
public sealed partial class GameServer
{
    /// <summary>Eine Falle, die nicht leer am Boden steht: was sie sein soll, ihr Köder und wer darin sitzt (0: niemand).</summary>
    private sealed class Snare
    {
        public ushort Block { get; set; }
        public ushort Bait { get; set; }
        public int Prisoner { get; set; }
    }

    /// <summary>Ein gefangenes Tier, so wie es eben noch war.</summary>
    private sealed class Prisoner
    {
        public SavedAnimal Animal { get; set; } = new();
        public double CaughtAt { get; set; }
        public double DiesAt { get; set; }
        public double Debt { get; set; } // Stunden in Fallen, die noch nachwirken
    }

    private sealed class SnareSave
    {
        public List<SavedSnare> Traps { get; set; } = [];
        public Dictionary<int, Prisoner> Prisoners { get; set; } = [];
        public int Next { get; set; } = 1;
        public Dictionary<int, SavedMount> Mounts { get; set; } = [];
        public int NextMount { get; set; } = 1;
    }

    private sealed class SavedMount
    {
        public bool Tamed { get; set; }
        public int Breaks { get; set; }
        public int Needed { get; set; }
        public long LastDay { get; set; } = -1;
        public string Owner { get; set; } = "";
        public List<SavedContainer.SavedStack> Slots { get; set; } = [];
    }

    private sealed class SavedSnare
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public Snare Trap { get; set; } = new();
    }

    /// <summary>Ein Tier, das gerade zum Köder geht.</summary>
    private sealed class Approach
    {
        public BlockPos Trap;
        public double Since, Eating;
    }

    private readonly Dictionary<BlockPos, Snare> _snares = new();
    private readonly Dictionary<int, Prisoner> _prisoners = new();
    private readonly Dictionary<int, Approach> _approaches = new();
    private readonly Dictionary<int, double> _approachRest = new(); // wer eben nicht herankam, sucht eine Weile nicht wieder
    private readonly Dictionary<int, (double Hours, double At)> _snareMemory = new(); // wie lange ein Tier saß und wann es freikam (nur bis zum Neustart)
    private int _nextPrisoner = 1;

    private const double LureRange = 18, LureScare = 6, LureChance = 0.35, LureTimeout = 45, LureRest = 60, EatSeconds = 2.5;

    private double SnareClock => _tickCount * Dt;

    // ---------------- Takt ----------------

    internal void TickSnares()
    {
        if (_tickCount % (TicksPerSecond * 5) == 0) KeepFullSnares();
        if (_snares.Count == 0 && _approaches.Count == 0) return;
        WatchSnares();
        if (_tickCount % TicksPerSecond == TicksPerSecond / 4) Entice();
        FeedAtSnares();
    }

    /// <summary>Eine volle Falle verschwindet nicht wie anderes am Boden: Sonst ginge das Tier darin verloren.</summary>
    private void KeepFullSnares()
    {
        foreach (var e in _entities.All)
            if (e.Kind == EntityKind.Item && !e.Removed && Traps.IsFull(e.Item.Id)) e.Age = 0;
    }

    /// <summary>Steht jede gestellte Falle noch? Zerschlagen, fortgeschwemmt oder verbrannt: Der Köder fällt heraus, das Tier kommt frei.</summary>
    private void WatchSnares()
    {
        foreach (var (pos, snare) in _snares.ToList())
        {
            if (!_world.IsLoaded(pos.X, pos.Y, pos.Z) || _world.GetBlock(pos) == snare.Block) continue;
            _snares.Remove(pos);
            var at = new Vec3d(pos.X + 0.5, pos.Y + 0.3, pos.Z + 0.5);
            if (snare.Bait != 0) SpawnDroppedItem(at, new ItemStack(snare.Bait, 1), RandomToss(1), 0.4);
            if (snare.Prisoner != 0) FreePrisoner(snare.Prisoner, new Vec3d(pos.X + 0.5, pos.Y, pos.Z + 0.5));
            if (Traps.Of(snare.Block) is { State: TrapState.Broken, Trap: TrapKind.Basket })
            {
                int stalks = BlockDrops.Amount(_rng, Traps.BasketStalksDrop, Traps.BasketStalksSpread);
                if (stalks > 0) SpawnDroppedItem(at, new ItemStack(ItemIds.ReedStalk, stalks), RandomToss(1), 0.4);
            }
        }
    }

    private void SetSnare(BlockPos pos, ushort block)
    {
        _world.SetByPlayer(pos, block);
        BroadcastBlock(pos, block);
    }

    private static Vec3d Center(BlockPos pos) => new(pos.X + 0.5, pos.Y, pos.Z + 0.5);

    // ---------------- Anlocken ----------------

    /// <summary>Jede Sekunde: Kommt ein Tier in der Nähe auf den Geschmack?</summary>
    private void Entice()
    {
        var busy = _approaches.Values.Select(l => l.Trap).ToHashSet();
        foreach (var (pos, snare) in _snares)
        {
            if (snare.Bait == 0 || busy.Contains(pos) || !_world.IsLoaded(pos.X, pos.Y, pos.Z)) continue;
            var at = Center(pos);
            if (Traps.Of(snare.Block) is not { } trap || _players.Values.Any(p => !p.Dead && !Spectating(p) && (p.Position - at).Length < LureScare)) continue;
            ServerEntity? best = null;
            double nearest = LureRange;
            foreach (var e in _entities.All)
            {
                if (!CanApproach(e, trap.Trap, snare.Bait)) continue;
                double d = (e.Body.Position - at).Length;
                if (d < nearest) (best, nearest) = (e, d);
            }
            if (best is not null && _rng.NextDouble() < LureChance) _approaches[best.Id] = new Approach { Trap = pos, Since = SnareClock };
        }
    }

    private bool CanApproach(ServerEntity e, TrapKind trap, ushort bait) =>
        e is { Removed: false, Def: not null, Brain: { } b, Harnessed: false } && b.Sleep <= 0 && b.Doze <= 0 && b.FleeTime <= 0 && !b.Fleeing && b.FightTime <= 0
        && !_approaches.ContainsKey(e.Id) && !(_approachRest.TryGetValue(e.Id, out double until) && until > SnareClock)
        && Traps.Chances(e.Kind, e.Breed, b.Variant, trap) is not null && Traps.Eats(e.Kind, bait);

    /// <summary>Aus dem Denken der Tiere (GameServer.Creatures.cs): Wer zum Köder unterwegs ist, läuft dorthin. True: Es ist für diesen Takt fertig.</summary>
    private bool RidingThink(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (MountOf(e) is { } mount) return MountHolds(e, b, mount);
        if (!_approaches.TryGetValue(e.Id, out var approach)) return FeedCalf(e, def, b);
        if (b.Stun > 0 || b.FleeTime > 0 || b.Fleeing || b.FightTime > 0 || e.Harnessed)
        {
            _approaches.Remove(e.Id);
            return false;
        }
        var pos = e.Body.Position;
        double dx = approach.Trap.X + 0.5 - pos.X, dz = approach.Trap.Z + 0.5 - pos.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        double wishX = 0, wishZ = 0, speed = 0;
        if (dist > 0.6)
        {
            (wishX, wishZ, speed) = (dx / dist, dz / dist, def.WalkSpeed);
            e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
        }
        MindEdges(e, b, false, ref wishX, ref wishZ, ref speed);
        Move(e, b, wishX, wishZ, speed);
        return true;
    }

    private void FeedAtSnares()
    {
        foreach (var (id, approach) in _approaches.ToList())
        {
            if (_entities.Get(id) is not { Removed: false, Brain: not null } e || !_snares.TryGetValue(approach.Trap, out var snare) || snare.Bait == 0)
            {
                _approaches.Remove(id);
                continue;
            }
            var pos = e.Body.Position;
            double dx = approach.Trap.X + 0.5 - pos.X, dz = approach.Trap.Z + 0.5 - pos.Z;
            double reach = System.Math.Max(1.0, 0.75 + e.Body.HalfWidth); // die Falle hat einen Körper: Große Tiere stehen weiter von ihrer Mitte weg
            if (dx * dx + dz * dz < reach * reach && System.Math.Abs(pos.Y - approach.Trap.Y) < 1.3)
            {
                approach.Eating += Dt;
                if (approach.Eating >= EatSeconds) SnareSprings(approach.Trap, snare, e);
            }
            else if (SnareClock - approach.Since > LureTimeout)
            {
                _approaches.Remove(id);
                _approachRest[id] = SnareClock + LureRest;
            }
        }
    }

    /// <summary>Das Tier frisst den Köder: Es ist gefangen, zerlegt die Falle, oder nur der Köder ist weg.</summary>
    private void SnareSprings(BlockPos pos, Snare snare, ServerEntity e)
    {
        _approaches.Remove(e.Id);
        if (Traps.Of(snare.Block) is not { } trap || Traps.Chances(e.Kind, e.Breed, e.Brain!.Variant, trap.Trap) is not { } chance) return;
        snare.Bait = 0; // gefressen ist er so oder so
        var at = Center(pos) + new Vec3d(0, 0.5, 0);
        if (_rng.NextDouble() < chance.Catch) CatchIn(pos, trap.Trap, e);
        else if (_rng.NextDouble() < chance.Break)
        {
            (snare.Block, snare.Prisoner) = (Traps.Block(trap.Trap, Traps.Broken), 0);
            SetSnare(pos, snare.Block);
            EmitSound(Sound.BreakWood, at);
        }
        else
        {
            _snares.Remove(pos);
            SetSnare(pos, Traps.EmptyOf(trap.Trap));
            EmitSound(Sound.Eat, at);
        }
    }

    private void CatchIn(BlockPos pos, TrapKind trap, ServerEntity e)
    {
        int prey = Traps.PreyOf(e.Kind, e.Breed, e.Brain!.Variant);
        int number = _nextPrisoner++;
        double now = GameHours, debt = 0;
        if (_snareMemory.TryGetValue(e.Id, out var past) && now - past.At < past.Hours) debt = past.Hours;
        _prisoners[number] = new Prisoner { Animal = Capture(e), CaughtAt = now, DiesAt = now + Traps.LiveHours - debt, Debt = debt };
        _entities.Remove(e);
        ushort full = Traps.FullOf(trap, prey);
        _snares[pos] = new Snare { Block = full, Prisoner = number };
        SetSnare(pos, full);
        EmitSound(Sound.DoorClose, Center(pos) + new Vec3d(0, 0.5, 0));
    }

    // ---------------- Tiere einpacken und auspacken ----------------

    /// <summary>Alles, was das Tier ausmacht (wie im Spielstand, ohne Ort und Arbeit).</summary>
    private SavedAnimal Capture(ServerEntity e) => new()
    {
        Kind = (byte)e.Kind, Health = e.Health, Nutrition = e.Nutrition, Breed = e.Breed,
        Generation = e.Brain!.Generation, Variant = e.Brain.Variant, GrowHours = e.Brain.GrowHours, Portions = e.Brain.Portions, EatAt = e.Brain.EatAt,
        LayAt = e.Brain.LayAt, HerdId = e.Brain.HerdId, PregnantUntil = e.Brain.PregnantUntil, BreedAt = e.Brain.BreedAt,
        LastBirth = e.Brain.LastBirth > -1e8 ? e.Brain.LastBirth : null, LastMilked = e.Brain.LastMilked > -1e8 ? e.Brain.LastMilked : null,
        ManureTimer = e.Brain.ManureTimer, Wild = !e.Brain.Tame, Fed = Hunger.Hunts(e.Kind, e.Brain.Variant, e.Breed) ? e.Brain.Beast.Fed : null,
        LastAte = e.Brain.LastAte > -1e8 ? e.Brain.LastAte : null, WeighedAt = e.Brain.WeighedAt,
    };

    private ServerEntity Restore(SavedAnimal a, Vec3d at)
    {
        var kind = (EntityKind)a.Kind;
        var e = _entities.SpawnCreature(Creatures.Get(kind), at, (float)(_rng.NextDouble() * System.Math.Tau), a.Nutrition ?? 0.6f, a.Breed);
        e.Health = a.Health > 0 ? System.Math.Min(a.Health, e.Def!.Health) : e.Def!.Health;
        var b = e.Brain!;
        if (a.Fed is { } fed) b.Beast.Fed = System.Math.Clamp(fed, 0, 1);
        b.Tame = !a.Wild;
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
        if (b.HerdId >= _nextHerd) _nextHerd = b.HerdId + 1;
        return e;
    }

    /// <summary>Lässt den Gefangenen mit dieser Nummer bei <paramref name="at"/> frei. Wer zu lange saß, liegt tot da.</summary>
    private ServerEntity? FreePrisoner(int number, Vec3d at, PlayerSession? by = null)
    {
        if (!_prisoners.Remove(number, out var p)) return null;
        var e = Restore(p.Animal, at);
        if (GameHours >= p.DiesAt)
        {
            CreatureDies(e, e.Def!);
            by?.Conn.Send(new ChatMsg(ChatKind.Reply, "Das Tier ist in der Falle verendet."));
            return null;
        }
        _snareMemory[e.Id] = (GameHours - p.CaughtAt + p.Debt, GameHours);
        return e;
    }

    // ---------------- Der Spieler ----------------

    /// <summary>Rechtsklick auf eine Falle. True: erledigt.</summary>
    internal bool UseSnare(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (Traps.Of(block) is not { } trap || PlayerById(player) is not { } s) return false;
        if (s.Dead || !InReach(s, pos)) return true;
        var held = s.Inventory.SelectedStack;
        var at = Center(pos) + new Vec3d(0, 0.3, 0);
        switch (trap.State)
        {
            case TrapState.Empty when !sneak && !held.IsEmpty && ItemRegistry.Exists(held.Id) && ItemRegistry.Get(held.Id).Food is not null:
                if (!Traps.IsBait(trap.Trap, held.Id))
                {
                    s.Conn.Send(new ChatMsg(ChatKind.Reply, trap.Trap == TrapKind.Crate && ItemRegistry.Get(held.Id).Food is { Group: FoodGroup.Grain }
                        ? "Körner rutschen durch die Latten. Nimm Gemüse, Obst oder Fleisch." : "Das lockt kein Tier an."));
                    return true;
                }
                s.Inventory.Take(s.Inventory.Selected, 1);
                _snares[pos] = new Snare { Block = Traps.Block(trap.Trap, Traps.Baited), Bait = held.Id };
                SetSnare(pos, _snares[pos].Block);
                SendInventory(s);
                EmitSound(Sound.Pickup, at);
                return true;
            case TrapState.Empty or TrapState.Baited when !sneak && held.IsEmpty:
                if (_snares.Remove(pos, out var baited) && baited.Bait != 0) GiveOrDrop(s, baited.Bait, 1, at);
                SetSnare(pos, BlockIds.Air);
                GiveOrDrop(s, Traps.EmptyOf(trap.Trap), 1, at);
                SendInventory(s);
                EmitSound(Sound.Pickup, at);
                return true;
            case TrapState.Full when !sneak:
                int number = _snares.TryGetValue(pos, out var full) ? full.Prisoner : 0;
                _snares.Remove(pos);
                SetSnare(pos, BlockIds.Air);
                GiveOrDrop(s, new ItemStack(Traps.FullOf(trap.Trap, trap.Prey), 1, Extra: number), at);
                EmitSound(Sound.Pickup, at);
                return true;
            case TrapState.Full when held.IsEmpty:
                if (_snares.Remove(pos, out var open)) FreePrisoner(open.Prisoner, Center(pos), s);
                SetSnare(pos, Traps.EmptyOf(trap.Trap));
                EmitSound(Sound.DoorOpen, at);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Umschalt + Rechtsklick mit der vollen Falle: Sie wird abgestellt, wie ein Block gesetzt wird.</summary>
    internal void PlaceSnare(int player, BlockPos pos, byte face)
    {
        if (PlayerById(player) is not { } s) return;
        var held = s.Inventory.SelectedStack;
        if (!Traps.IsFull(held.Id)) return;
        bool was = _world.GetBlock(pos) == held.Id;
        _builder = s;
        HandlePlace(s, pos, (byte)s.Inventory.Selected, face, default);
        _builder = null;
        if (!was && _world.GetBlock(pos) == held.Id) _snares[pos] = new Snare { Block = held.Id, Prisoner = held.Extra };
    }

    /// <summary>Rechtsklick mit der vollen Falle: Das Tier kommt heraus, die leere Falle bleibt in der Hand.</summary>
    internal void ReleaseSnare(int player, BlockPos pos)
    {
        if (PlayerById(player) is not { } s) return;
        var held = s.Inventory.SelectedStack;
        if (Traps.Of(held.Id) is not { State: TrapState.Full } trap || s.Dead || !InReach(s, pos) || !_world.HasChunk(pos.Chunk)) return;
        if (BlockRegistry.IsSolid(_world.GetBlock(pos)))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Hier ist kein Platz für das Tier."));
            return;
        }
        FreePrisoner(held.Extra, Center(pos), s);
        s.Inventory.SetSlot(s.Inventory.Selected, new ItemStack(Traps.EmptyOf(trap.Trap), 1));
        SendInventory(s);
        EmitSound(Sound.DoorOpen, Center(pos) + new Vec3d(0, 0.5, 0));
    }

    // ---------------- Spielstand ----------------

    internal JsonNode? SaveRiding()
    {
        if (_snares.Count == 0 && _prisoners.Count == 0 && _mounts.Count == 0) return null;
        return JsonSerializer.SerializeToNode(new SnareSave
        {
            Traps = [.. _snares.Select(x => new SavedSnare { X = x.Key.X, Y = x.Key.Y, Z = x.Key.Z, Trap = x.Value })],
            Prisoners = new(_prisoners), Next = _nextPrisoner,
            Mounts = _mounts.ToDictionary(x => x.Key, x => new SavedMount
            {
                Tamed = x.Value.Tamed, Breaks = x.Value.Breaks, Needed = x.Value.Needed, LastDay = x.Value.LastDay, Owner = x.Value.Owner,
                Slots = [.. x.Value.Slots.Select(i => new SavedContainer.SavedStack { Id = i.IsEmpty ? (ushort)0 : i.Id, Count = i.Count, Data = i.Data, Extra = i.Extra, Hue = i.Hue })],
            }),
            NextMount = _nextMount,
        });
    }

    internal void LoadRiding(JsonElement data)
    {
        if (data.Deserialize<SnareSave>() is not { } saved) return;
        _snares.Clear();
        _prisoners.Clear();
        _mounts.Clear();
        foreach (var t in saved.Traps) _snares[new BlockPos(t.X, t.Y, t.Z)] = t.Trap;
        foreach (var (number, p) in saved.Prisoners) _prisoners[number] = p;
        _nextPrisoner = saved.Next;
        foreach (var (number, m) in saved.Mounts)
        {
            var mount = new Steed { Tamed = m.Tamed, Breaks = m.Breaks, Needed = m.Needed, LastDay = m.LastDay, Owner = m.Owner ?? "" };
            for (int i = 0; i < mount.Slots.Length && i < m.Slots.Count; i++)
                if (m.Slots[i] is { Id: not 0, Count: > 0 } x && ItemRegistry.Known(x.Id)) mount.Slots[i] = new ItemStack(x.Id, x.Count, x.Data, x.Extra) { Hue = x.Hue };
            _mounts[number] = mount;
        }
        _nextMount = saved.NextMount;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Köder in eine beköderte Falle legen, ohne Spieler.</summary>
    public void BaitForTest(BlockPos pos, ushort item) => RunOnTick(() =>
    {
        if (Traps.Of(_world.GetBlock(pos)) is { State: TrapState.Baited }) _snares[pos] = new Snare { Block = _world.GetBlock(pos), Bait = item };
    });

    /// <summary>Für Tests: die Falle an dieser Stelle (Köder, Nummer des Gefangenen) und wie viele Tiere gerade darauf zugehen.</summary>
    public (ushort Bait, int Prisoner, int Coming)? SnareForTest(BlockPos pos)
    {
        (ushort, int, int)? found = null;
        RunOnTick(() =>
        {
            if (_snares.TryGetValue(pos, out var snare)) found = (snare.Bait, snare.Prisoner, _approaches.Values.Count(l => l.Trap == pos));
        });
        return found;
    }

    /// <summary>Für Tests: das Tier an dieser Falle frisst jetzt, mit diesem Würfel (0: gefangen, ein Wert zwischen den Chancen: kaputt …).</summary>
    public void SpringForTest(BlockPos pos, int entity) => RunOnTick(() =>
    {
        if (_snares.TryGetValue(pos, out var snare) && _entities.Get(entity) is { Brain: not null } e) SnareSprings(pos, snare, e);
    });

    /// <summary>Für Tests: das Tier sofort fangen, gleich wie die Würfel fallen.</summary>
    public void CatchForTest(BlockPos pos, int entity) => RunOnTick(() =>
    {
        if (_entities.Get(entity) is { Brain: not null } e && Traps.Of(_world.GetBlock(pos)) is { } trap) CatchIn(pos, trap.Trap, e);
    });

    /// <summary>Für Tests: den Gefangenen altern lassen.</summary>
    public void AgePrisonerForTest(int number, double hours) => RunOnTick(() =>
    {
        if (_prisoners.TryGetValue(number, out var p)) (p.CaughtAt, p.DiesAt) = (p.CaughtAt - hours, p.DiesAt - hours);
    });

    /// <summary>Für Tests: die gefangene Art, Variante, Rasse und das Leben (oder null).</summary>
    public (EntityKind Kind, byte Variant, byte Breed, float Health)? PrisonerForTest(int number)
    {
        (EntityKind, byte, byte, float)? found = null;
        RunOnTick(() =>
        {
            if (_prisoners.TryGetValue(number, out var p)) found = ((EntityKind)p.Animal.Kind, p.Animal.Variant, p.Animal.Breed, p.Animal.Health);
        });
        return found;
    }
}
