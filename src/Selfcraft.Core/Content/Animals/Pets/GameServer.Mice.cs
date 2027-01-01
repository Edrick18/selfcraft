using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Mäuse (Content/Animals/Pets): Nachts kommen sie an Getreide, das offen liegt oder nur in Korb, Kiste, Regal oder Trog steht. Sie sind zu sehen und zu hören, nehmen ein
// paar Körner, nie das letzte, und verschwinden wieder. Gefäße, Truhen, Fässer, Schränke, das Lagersystem und Keller sind sicher. Falle und Katze helfen; die Weltregel
// „Mäuse“ schaltet sie ab.
public sealed partial class GameServer
{
    private sealed class MouseMind
    {
        public BlockPos? Store;          // an diesem Behälter knabbert sie
        public int Food;                 // oder an diesem losen Stück
        public Vec3d Hole;               // dort kam sie her, dorthin verschwindet sie
        public int Left = Pets.GrainsPerMouse;
        public double Gnaws, Since, VoiceAt, NextPath;
        public BlockPos? Trap;
        public bool Leaves;
        public bool Roams;               // mit /tier gesetzt
        public Queue<Vec3d>? Path;
    }

    private readonly Dictionary<int, MouseMind> _mice = new();
    private readonly Dictionary<BlockPos, (int Night, int Count)> _mouseNights = new();

    private const double MouseEvery = 15, MouseChance = 0.3, MouseNight = 0.3;

    /// <summary>Für Tests: Mäuse kommen auch ohne <c>SpawnCreatures</c>.</summary>
    public bool MiceForTest { get; set; }

    /// <summary>Was Mäuse fressen: Körner, Mehl und Brot, nichts aus dem Becher.</summary>
    public static bool IsMouseFood(ItemStack s) => !s.IsEmpty && ItemRegistry.Exists(s.Id) && ItemRegistry.Get(s.Id) is { Food.Group: FoodGroup.Grain } def && !def.Key.StartsWith("cup_", StringComparison.Ordinal);

    /// <summary>In diesen Behältern steht es offen genug für eine Maus.</summary>
    public static bool IsOpenToMice(ContainerKind kind) => kind is ContainerKind.ReedBasket or ContainerKind.Crate or ContainerKind.Shelf or ContainerKind.Trough or ContainerKind.LargeTrough
        or ContainerKind.HouseDisplay or ContainerKind.GroundStorage;

    private void TickMice()
    {
        if (_mice.Count > 0)
            foreach (int id in _mice.Keys.ToList())
                if (_entities.Get(id) is not { Removed: false } gone) _mice.Remove(id);
                else if (!_info.Settings.Mice || _players.Values.All(s => HorizontalDistance(s.Position, gone.Body.Position) > 60)) { _entities.Remove(gone); _mice.Remove(id); }
        if (_tickCount % (long)(MouseEvery * TicksPerSecond) != 7 || !_options.SpawnCreatures && !MiceForTest || _calendar.Daylight > MouseNight) return;
        foreach (var s in _players.Values.ToList())
            if (!s.Dead && !Spectating(s) && _rng.NextDouble() < MouseChance) MouseFor(s);
    }

    private int Night => (int)System.Math.Floor(_calendar.TotalDays + 0.5);

    /// <summary>Sucht in der Nähe des Spielers ein ungeschütztes Lager und lässt dort eine Maus kommen; gibt ihre Kennung zurück, 0: keine.</summary>
    private int MouseFor(PlayerSession s)
    {
        if (!_info.Settings.Mice) return 0;
        var places = new List<(BlockPos At, BlockPos? Store, int Food)>();
        foreach (var c in _containers.Values)
        {
            if (!IsOpenToMice(c.Kind) || (c.Pos.Center - s.Position).Length is > 30 or < 3 || System.Math.Abs(c.Pos.Y - s.Position.Y) > 8) continue;
            if (c.Slots.Any(x => IsMouseFood(x) && x.Count > 1) && ContainerRules.KindOf(_world.GetBlock(c.Pos)) == c.Kind) places.Add((c.Pos, c.Pos, 0));
        }
        foreach (var e in _entities.All)
            if (e.Kind == EntityKind.Item && !e.Removed && e.Item.Count > 1 && IsMouseFood(e.Item) && (e.Body.Position - s.Position).Length is > 3 and < 30) places.Add((e.Body.Position.ToBlockPos(), null, e.Id));
        while (places.Count > 0)
        {
            int k = _rng.Next(places.Count);
            var (at, store, food) = places[k];
            places.RemoveAt(k);
            var (night, count) = _mouseNights.GetValueOrDefault(at);
            if (night == Night && count >= Pets.MiceANight) continue;
            if (_mice.Count(m => m.Value.Store == store && m.Value.Food == food) >= Pets.MiceAtOnce || StoreClimate(at).Room.IsCellar) continue;
            if (CatNear(at.Center) && _rng.NextDouble() < Pets.CatScares) continue; // sie riechen die Katze
            if (MouseHole(at) is not { } hole) continue;
            _mouseNights[at] = (Night, (night == Night ? count : 0) + 1);
            var e = SpawnAnimal(EntityKind.Mouse, 0, 0, hole, 0.5f, 0);
            _mice[e.Id] = new MouseMind { Store = store, Food = food, Hole = hole, Since = Clock };
            return e.Id;
        }
        return 0;
    }

    private bool CatNear(Vec3d at) => _entities.All.Any(e => e.Kind == EntityKind.Cat && !e.Removed && e.Care.DownUntil <= 0 && e.Brain is { } b && !Livestock.IsYoung(b.Variant) && e.Care.Pet is { Owned: true }
                                                            && (e.Body.Position - at).Length <= Pets.CatRange);

    /// <summary>Ein Platz 3 bis 8 Blöcke vom Lager, von dem eine Maus wirklich hinkommt: am liebsten an einer Wand und im Dunkeln.</summary>
    private Vec3d? MouseHole(BlockPos at)
    {
        var body = new EntityBody(0.07, 0.1);
        for (int k = 0; k < 24; k++)
        {
            double turn = _rng.NextDouble() * System.Math.Tau, far = 3 + _rng.NextDouble() * 5;
            int x = at.X + (int)System.Math.Round(System.Math.Sin(turn) * far), z = at.Z + (int)System.Math.Round(System.Math.Cos(turn) * far);
            for (int y = at.Y + 1; y >= at.Y - 2; y--)
            {
                if (BlockRegistry.IsLiquid(_world.GetBlock(x, y, z)) || PetPath.Stand(_world, body, x, y, z) is not { } height) continue;
                var spot = new Vec3d(x + 0.5, height, z + 0.5);
                if (_players.Values.Any(p => (p.Position - spot).Length < 4)) break;
                if (PetPath.Find(_world, body, spot, new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5), 1.1, 1.7).Reached) return spot;
                break;
            }
        }
        return null;
    }

    private void ThinkMouse(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (!_mice.TryGetValue(e.Id, out var m)) _mice[e.Id] = m = new MouseMind { Hole = e.Body.Position, Since = Clock, Roams = true }; // mit /tier gesetzt: läuft umher und verschwindet bald
        var pos = e.Body.Position;
        if (b.Stun > 0) { Move(e, b, 0, 0, 0); return; }
        // Schritte verscheuchen sie, sie kommt aber wieder; wer schleicht, sieht ihr zu
        var near = NearestPlayer(pos, 3.5);
        if (b.FleeTime <= 0 && near is not null && near.Speed > 1.6) { (b.FleeTime, b.FleeFrom) = (3, near.Position); Squeal(e, m); }
        if (b.FleeTime > 0 && b.FleeFrom is { } from)
        {
            double wishX = 0, wishZ = 0, speed = RunFrom(e, def, from, ref wishX, ref wishZ);
            MindEdges(e, b, true, ref wishX, ref wishZ, ref speed);
            Move(e, b, wishX, wishZ, speed);
            m.Path = null;
            return;
        }
        if (m.Roams && Clock - m.Since < 90)
        {
            double wishX = 0, wishZ = 0, speed = Wander(e, def, b, ref wishX, ref wishZ);
            MindEdges(e, b, false, ref wishX, ref wishZ, ref speed);
            Move(e, b, wishX, wishZ, speed);
            return;
        }
        if (Clock - m.Since > 240 || _calendar.Daylight > 0.45) m.Leaves = true;
        if (m.Leaves)
        {
            if (!MouseGoes(e, def, b, m, m.Hole, 0.5) && Clock - m.Since < 300) return;
            _entities.Remove(e);
            _mice.Remove(e.Id);
            return;
        }
        Vec3d? goal = null;
        if (m.Store is { } store && ContainerAt(store) is { } c && c.Slots.Any(x => IsMouseFood(x) && x.Count > 1)) goal = new Vec3d(store.X + 0.5, store.Y, store.Z + 0.5);
        else if (m.Food != 0 && _entities.Get(m.Food) is { Removed: false } loose && loose.Item.Count > 1) goal = loose.Body.Position;
        if (goal is not { } at) { m.Leaves = true; return; }
        // Eine gespannte Falle in der Nähe riecht besser
        if (m.Trap is null && DecidesNow(e)) m.Trap = TrapNear(pos);
        if (m.Trap is { } trap)
        {
            if (!PetIds.IsTrap(_world.GetBlock(trap)) || _world.GetBlock(trap) is < PetIds.TrapSet or >= PetIds.TrapFull) { m.Trap = null; return; }
            var bait = new Vec3d(trap.X + 0.5, trap.Y, trap.Z + 0.5);
            if (!MouseGoes(e, def, b, m, bait, 0.3)) return;
            SetPetBlock(trap, PetIds.TrapIn(_world.GetBlock(trap), PetIds.TrapFull));
            EmitSound(Sound.SnareSnap, bait, 0.8f, 1.5f);
            EmitSound(Sound.Squeak, bait, 0.6f, 1.15f);
            _entities.Remove(e);
            _mice.Remove(e.Id);
            return;
        }
        if (Clock >= m.VoiceAt) Squeal(e, m);
        if (!MouseGoes(e, def, b, m, at, 1)) return;
        Face(e, at.X - pos.X, at.Z - pos.Z);
        double before = m.Gnaws;
        m.Gnaws += Dt;
        if ((int)(m.Gnaws / 2.5) != (int)(before / 2.5)) EmitSound(Sound.Eat, pos, 0.3f, 1.18f); // knabbert
        if (m.Gnaws < Pets.NibbleSeconds) return;
        m.Gnaws = 0;
        if (m.Store is { } from2 && ContainerAt(from2) is { } box)
        {
            int slot = Array.FindIndex(box.Slots, x => IsMouseFood(x) && x.Count > 1);
            if (slot >= 0) { box.Slots[slot] = box.Slots[slot].WithCount(box.Slots[slot].Count - 1); UpdateViewers(box); }
        }
        else if (_entities.Get(m.Food) is { Removed: false } food && food.Item.Count > 1) food.Item = food.Item with { Count = food.Item.Count - 1 };
        if (--m.Left <= 0) m.Leaves = true;
    }

    private void Squeal(ServerEntity e, MouseMind m)
    {
        m.VoiceAt = Clock + 6 + _rng.NextDouble() * 9;
        EmitSound(Sound.Squeak, e.Body.Position, 0.6f, 1.05f + 0.12f * (float)_rng.NextDouble());
    }

    private BlockPos? TrapNear(Vec3d at)
    {
        var c = at.ToBlockPos();
        int r = (int)Pets.TrapRange;
        BlockPos? best = null;
        double near = r + 0.5;
        for (int y = c.Y - 1; y <= c.Y + 1; y++)
        for (int z = c.Z - r; z <= c.Z + r; z++)
        for (int x = c.X - r; x <= c.X + r; x++)
            if (_world.GetBlock(x, y, z) is >= PetIds.TrapSet and < PetIds.TrapFull && (new BlockPos(x, y, z).Center - at).Length is var d && d < near) (near, best) = (d, new BlockPos(x, y, z));
        return best;
    }

    /// <summary>Huscht in kurzen Sätzen: ein paar Schritte, dann hält sie an und schnuppert.</summary>
    private bool MouseGoes(ServerEntity e, CreatureDef def, CreatureBrain b, MouseMind m, Vec3d goal, double stop)
    {
        var pos = e.Body.Position;
        if (HorizontalDistance(goal, pos) <= stop && System.Math.Abs(goal.Y - pos.Y) < 1.2) { Move(e, b, 0, 0, 0); m.Path = null; return true; }
        if (m.Path is null or { Count: 0 })
        {
            if (Clock < m.NextPath) { Move(e, b, 0, 0, 0); return false; }
            m.NextPath = Clock + 1.5;
            var (way, reached) = PetPath.Find(_world, e.Body, pos, goal, 1.1, System.Math.Max(stop, 1.2));
            if (!reached && way.Count == 0) { Move(e, b, 0, 0, 0); m.Leaves = true; return m.Leaves && Clock - m.Since > 30; }
            way.Enqueue(goal);
            m.Path = way;
        }
        while (m.Path.Count > 0 && HorizontalDistance(m.Path.Peek(), pos) < 0.2) m.Path.Dequeue();
        if (m.Path.Count == 0) { Move(e, b, 0, 0, 0); return false; }
        bool pauses = (Clock * 0.7 + e.Id * 0.37) % 1.6 < 0.45;
        double dx = m.Path.Peek().X - pos.X, dz = m.Path.Peek().Z - pos.Z, dist = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        if (!pauses) Face(e, dx, dz);
        Move(e, b, pauses ? 0 : dx / dist, pauses ? 0 : dz / dist, pauses ? 0 : def.RunSpeed * 0.6);
        if (e.Body.Blocked && !pauses && Clock - m.NextPath > 2) m.Path = null;
        return false;
    }

    // ---------------- Napf und Falle ----------------

    /// <summary>Rechtsklick auf Napf oder Falle (aus AnimalPack.UseBlock). <c>true</c>: erledigt.</summary>
    internal bool UsePetBlock(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (sneak || PlayerById(player) is not { } s) return false;
        if (s.Dead || !InReach(s, pos)) return true;
        var held = s.Inventory.SelectedStack;
        var at = pos.Center with { Y = pos.Y + 0.2 };
        if (PetIds.IsBowl(block))
        {
            if (held.IsEmpty || !Pets.Eats(held.Id) || PetIds.Portions(block) >= PetIds.BowlPortions) return false;
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
            SetPetBlock(pos, (ushort)(block + 1));
            EmitPut(held.Id, at);
            return true;
        }
        if (!PetIds.IsTrap(block)) return false;
        if (block >= PetIds.TrapFull)
        {
            SetPetBlock(pos, PetIds.TrapIn(block, PetIds.Trap));
            EmitSound(Sound.TrapCreak, at, 0.6f, 1.4f);
            s.Conn.Send(new Net.ChatMsg(Net.ChatKind.Reply, "Du nimmst die Maus heraus. Die Falle braucht einen neuen Köder."));
            return true;
        }
        if (block >= PetIds.TrapSet || held.IsEmpty || !IsBait(held)) return false;
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        SetPetBlock(pos, PetIds.TrapIn(block, PetIds.TrapSet));
        EmitSound(Sound.TrapCreak, at, 0.6f, 1.6f);
        return true;
    }

    internal static bool IsBait(ItemStack s) => IsMouseFood(s) || s.Id is ItemIds.Cheese or Content.Forage.ForageIds.BlueCheese;

    /// <summary>Für Tests: sofort eine Maus an ein ungeschütztes Lager in der Nähe dieses Spielers; 0, wenn keines da ist oder die Katze sie fernhält.</summary>
    public int MouseForTest(int player)
    {
        int id = 0;
        RunOnTick(() => { if (PlayerById(player) is { } s) id = MouseFor(s); });
        return id;
    }

    public void RemoveMiceForTest() => RunOnTick(() => { foreach (int id in _mice.Keys.ToList()) if (_entities.Get(id) is { } e) _entities.Remove(e); _mice.Clear(); });

    public int MiceCountForTest()
    {
        int n = 0;
        RunOnTick(() => n = _entities.All.Count(e => e.Kind == EntityKind.Mouse && !e.Removed));
        return n;
    }

    public void HurryMiceForTest() => RunOnTick(() => { foreach (var m in _mice.Values) m.Gnaws = Pets.NibbleSeconds; });
}
