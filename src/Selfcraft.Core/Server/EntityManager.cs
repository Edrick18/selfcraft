using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Ein Ding in der Welt auf dem Server: liegender Gegenstand, Tier oder Monster.</summary>
internal sealed class ServerEntity
{
    public ServerEntity(int id, EntityKind kind, EntityBody body)
    {
        Id = id;
        Kind = kind;
        Body = body;
    }

    public int Id { get; }
    public EntityKind Kind { get; }
    public EntityBody Body { get; }
    public float Yaw { get; set; }
    public double Age { get; set; }
    public bool Removed { get; set; }

    /// <summary>Wann (Sekunden Serverzeit) es zuletzt verletzt wurde: Danach ist es kurz unverwundbar (<see cref="Combat.GraceSeconds"/>).</summary>
    public double HurtAt { get; set; } = double.NegativeInfinity;

    // Gegenstand
    public ItemStack Item { get; set; }
    public double PickupDelay { get; set; }

    /// <summary>Schritt 6: Der Gegenstand rutscht in einer Rutsche; der Server führt ihn, die Fallrechnung ruht so lange.</summary>
    public bool InChute { get; set; }

    /// <summary>Er liegt heiß im Wasser und hat schon gezischt (GameServer.Quench.cs).</summary>
    public bool Doused { get; set; }

    /// <summary>Ein Förderband hat ihn in diesem Takt auf seine Fläche gesetzt: Er liegt dort auf, zu rechnen gibt es nichts.</summary>
    public bool OnBelt { get; set; }

    /// <summary>Schritt 6: wie schnell er in der Rutsche gerade rutscht (Blöcke je Sekunde).</summary>
    public double SlideSpeed { get; set; }

    // Kadaver und Knochen: von welchem Tier
    public EntityKind Species { get; init; }

    /// <summary>Kadaver und Knochen: Variante des toten Tiers (<see cref="Livestock"/>, <see cref="Chickens"/>).</summary>
    public byte Variant { get; init; }

    /// <summary>Tier, Kadaver und Knochen: die Rasse (<see cref="Breeds"/>); 0 ist die gewöhnliche Form.</summary>
    public byte Breed { get; init; }

    /// <summary>Kadaver: Diesen Teil des Fleischs (0 bis 1) haben Raubtiere schon gefressen.</summary>
    public double Eaten { get; set; }

    /// <summary>Bei ausgenommenen Kadavern: die Ausbeute, die noch nicht genommen wurde. Null = noch nicht ausgenommen.</summary>
    public BlockContainer? Loot { get; set; }

    /// <summary>Karren und schlafende Tiere: von welchem Spieler sie gezogen werden.</summary>
    public int? PulledBy { get; set; }

    /// <summary>Trägt das Tier ein Halfter (gespeichert), und welcher Spieler führt es gerade am Seil (GameServer.Draft.cs)?</summary>
    public bool Harnessed { get; set; }
    public int? LedBy { get; set; }

    /// <summary>Was es im Halfter tut, und an welchem Block (Göpel; gespeichert).</summary>
    public World.DraftWork Work { get; set; }
    public Selfcraft.Core.Math.BlockPos? WorksAt { get; set; }

    /// <summary>Tier im Halfter: der Pflug oder Karren hinter ihm. Karren: hinter welchem Tier er rollt (GameServer.Draft.Plow.cs).</summary>
    public DraftGear? Gear { get; set; }
    public int? BehindAnimal { get; set; }

    /// <summary>Tier oder Kadaver an der Leine der Druckluftharpune (GameServer.Outfit.Hunt.cs).</summary>
    public HookState? Hook { get; set; }

    /// <summary>Ernährungszustand von Tieren und Kadavern, 0 (abgemagert) bis 1 (fett).</summary>
    public float Nutrition { get; set; } = 0.6f;

    // Kreatur
    public CreatureDef? Def { get; init; }
    public float Health { get; set; }
    public CreatureBrain? Brain { get; init; }

    /// <summary>Tier und Kadaver: Geweih, Verbände, Streicheln (Content/Animals).</summary>
    public Content.Animals.BeastCare Care { get; } = new();

    /// <summary>Tier: An welchem Pfosten auf welchem Boot es steht, und ob ein Seil aus dem Gepäck es hält (GameServer.BoatFit.cs).</summary>
    public Berth? Berth { get; set; }
    public bool RopedAboard { get; set; }

    /// <summary>Jagd: ein Pfeil oder Speer im Flug oder steckend; der Gegenstand steht in <see cref="Item"/>.</summary>
    public ShotState? Shot { get; init; }

    /// <summary>Boot, Fisch und Schwimmer (WaterStates.cs).</summary>
    public BoatRide? Boat { get; init; }

    /// <summary>Lore und Grubenlok (WagonStates.cs).</summary>
    public WagonRide? Wagon { get; init; }
    public FishState? Fish { get; init; }
    public BobberState? Bobber { get; init; }

    /// <summary>Fallender Sand oder Kies (GameServer.Falling.cs).</summary>
    public FallState? Fall { get; init; }

    // Abgleich mit den Spielen
    public Vec3d SentPosition { get; set; }
    public float SentYaw { get; set; }

    /// <summary>Liegender Gegenstand: die zuletzt gemeldete Anzahl; 0, solange ihn noch niemand kennt.</summary>
    public int SentCount { get; set; }

    /// <summary>Dazu, wie es zuletzt aussah: glühend, gehärtet, umgebaut (<see cref="HeldLook"/>).</summary>
    public int SentLook { get; set; }
}

/// <summary>Gespeicherter liegender Gegenstand (items.json).</summary>
public sealed class SavedItem
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public ushort Id { get; set; }
    public int Count { get; set; }
    public int Data { get; set; }
    public int Extra { get; set; }
    public byte Hue { get; set; }
    public double Age { get; set; }

    /// <summary>Gefüllte Tasche: ihr Inhalt, je Platz ein Feld.</summary>
    public List<SavedContainer.SavedStack>? Inside { get; set; }
}

/// <summary>Verwaltet alle Dinge in der Welt. Läuft nur auf dem Server-Thread.</summary>
internal sealed class EntityManager
{
    public const double ItemHalf = 0.125;

    /// <summary>
    /// Höhe loser Stücke, nur für Stöße: Auf dem Riemen eines Förderbands (13 Pixel hoch) bleiben sie damit unter der Blockkante. Höher stießen sie an
    /// den Block darüber, und ein Trichter gleich über dem Band bekam jedes Stück zurück.
    /// </summary>
    public const double ItemHeight = 0.16;

    private readonly Dictionary<int, ServerEntity> _entities = new();

    /// <summary>Das Schwimmtempo aller Tiere (Content/Modes).</summary>
    public SwimPace Swim { get; } = new();
    private readonly List<int> _removed = new();
    private int _nextId = 1;
    private double _mergeTimer;

    public IEnumerable<ServerEntity> All => _entities.Values;

    public int Count => _entities.Count;

    public int CountWhere(Func<ServerEntity, bool> predicate) => _entities.Values.Count(predicate);

    public ServerEntity? Get(int id) => _entities.GetValueOrDefault(id);

    /// <summary>Seit dem letzten Abholen entfernte Kennungen (für die Spiele, die sie noch zeigen).</summary>
    public List<int> TakeRemoved()
    {
        var list = new List<int>(_removed);
        _removed.Clear();
        return list;
    }

    /// <summary>Etwas liegt da. Im Wasser schwimmt es oder geht unter, je nachdem, was es ist (<see cref="WaterWeight"/>).</summary>
    public ServerEntity SpawnItem(Vec3d pos, ItemStack stack, Vec3d velocity, double pickupDelay)
    {
        double rises = WaterWeight.Speed(stack.Id);
        var body = new EntityBody(ItemHalf, ItemHeight) { Position = pos, Velocity = velocity, Drift = rises > 0 ? WaterWeight.AfloatDrift : WaterWeight.SunkDrift, Buoyancy = rises };
        var e = new ServerEntity(_nextId++, EntityKind.Item, body) { Item = stack, PickupDelay = pickupDelay };
        _entities.Add(e.Id, e);
        return e;
    }

    public ServerEntity SpawnCreature(CreatureDef def, Vec3d pos, float yaw, float nutrition = 0.6f, byte breed = 0)
    {
        if (breed != 0) def = Breeds.Def(def.Kind, breed);
        var body = new EntityBody(def.HalfWidth, def.Height) { Position = pos, Swimming = Swim, TallFences = true, StaysPenned = def.Category != CreatureCategory.Monster && !WaterCreatures.Is(def.Kind), StepHeight = WaterCreatures.Is(def.Kind) ? WaterCreatures.Climbs(def.Kind) : Physics.PlayerBody.StepHeight, Buoyancy = WaterCreatures.Buoyancy(def.Kind),
            // Landtiere und Monster treiben mit wie der Spieler; was im Wasser zu Hause ist, hält die Strömung aus, nur Quallen nicht
            Drift = WaterCreatures.Is(def.Kind) && def.Kind != EntityKind.Jellyfish ? 0 : 1, Stands = !WaterCreatures.Is(def.Kind) };
        var e = new ServerEntity(_nextId++, def.Kind, body)
        {
            Def = def, Health = def.Health, Yaw = yaw, Brain = new CreatureBrain(), Nutrition = nutrition, Breed = Breeds.Known(def.Kind, breed),
        };
        _entities.Add(e.Id, e);
        return e;
    }

    public ServerEntity SpawnCart(Vec3d pos, float yaw)
    {
        var body = new EntityBody(CartShape.HalfWidth, CartShape.Height) { Position = pos, StepHeight = Physics.PlayerBody.StepHeight }; // kleine Stufen nimmt er ohne Hüpfer
        var e = new ServerEntity(_nextId++, EntityKind.Cart, body) { Yaw = yaw };
        _entities.Add(e.Id, e);
        return e;
    }

    /// <summary>Ein Boot; die Position ist die Mitte seines Bodens. Bewegt wird es über <see cref="BoatRide.Hull"/>, nicht über den Körper.</summary>
    public ServerEntity SpawnBoat(BoatKind kind, Vec3d pos, float yaw)
    {
        var def = Boats.Get(kind);
        var ride = new BoatRide(def);
        ride.Hull.Position = pos;
        ride.Hull.Yaw = yaw;
        return Add(new ServerEntity(_nextId++, EntityKind.Boat, new EntityBody(def.HalfWidth, def.Height) { Position = pos }) { Yaw = yaw, Boat = ride });
    }

    /// <summary>Lore oder Grubenlok; die Position ist die Mitte ihres Bodens auf den Schienen. Wo sie auf dem Gleis steht, führt <see cref="Railway"/>.</summary>
    public ServerEntity SpawnWagon(WagonDef def, Vec3d pos, float yaw)
    {
        int id = _nextId++;
        var kind = def.Kind == WagonKind.Loco ? EntityKind.MineLoco : EntityKind.MineCart;
        return Add(new ServerEntity(id, kind, new EntityBody(def.HalfWidth, def.Height) { Position = pos }) { Yaw = yaw, Wagon = new WagonRide(new RailCar(id, def)) });
    }

    /// <summary>Ein Fisch; die Position ist seine Mitte.</summary>
    public ServerEntity SpawnFish(FishKind kind, Vec3d pos, float yaw, double size)
    {
        var def = Fishes.Get(kind);
        var state = new FishState(def, size) { Goal = pos };
        return Add(new ServerEntity(_nextId++, EntityKind.Fish, new EntityBody(def.Length * 0.15, def.Length * 0.3) { Position = pos }) { Yaw = yaw, Fish = state });
    }

    /// <summary>Ein Schmetterling der Art <paramref name="species"/> (<see cref="Butterflies.All"/>); die Position ist seine Unterseite.</summary>
    public ServerEntity SpawnButterfly(Vec3d pos, float yaw, byte species) =>
        Add(new ServerEntity(_nextId++, EntityKind.Butterfly, new EntityBody(Butterflies.HalfWidth, Butterflies.Height) { Position = pos }) { Yaw = yaw, Breed = species, Health = 1 });

    public ServerEntity SpawnBobber(Vec3d pos, Vec3d velocity, BobberState state) =>
        Add(new ServerEntity(_nextId++, EntityKind.Bobber, new EntityBody(0.06, 0.12) { Position = pos, Velocity = velocity }) { Bobber = state });

    /// <summary>Ein fallender Block; die Position ist die Mitte seiner Unterseite. Bewegt wird er über <see cref="FallState.Body"/>.</summary>
    public ServerEntity SpawnFalling(FallState fall) =>
        Add(new ServerEntity(_nextId++, EntityKind.FallingBlock, new EntityBody(0.5, 1) { Position = fall.Body.Position }) { Fall = fall });

    /// <summary>Etwas aus einem Inhaltspaket, etwa eine Strohpuppe: nur Lage, Körper und Leben.</summary>
    public ServerEntity SpawnOther(EntityKind kind, Vec3d pos, float yaw, double half, double height, float health) =>
        Add(new ServerEntity(_nextId++, kind, new EntityBody(half, height) { Position = pos }) { Yaw = yaw, Health = health });

    private ServerEntity Add(ServerEntity e)
    {
        _entities.Add(e.Id, e);
        return e;
    }

    /// <summary>Ein Geschoss; die Position ist die Spitze, die Höhe des Körpers spielt keine Rolle.</summary>
    public ServerEntity SpawnShot(Vec3d pos, float yaw, ItemStack stack, Vec3d velocity, ShotState shot)
    {
        var body = new EntityBody(0.05, 0.1) { Position = pos, Velocity = velocity };
        var e = new ServerEntity(_nextId++, EntityKind.Projectile, body) { Item = stack, Yaw = yaw, Shot = shot };
        _entities.Add(e.Id, e);
        return e;
    }

    /// <summary>Kadaver oder Knochen eines Tiers.</summary>
    public ServerEntity SpawnRemains(EntityKind kind, EntityKind species, Vec3d pos, float yaw, float nutrition = 0.6f, byte variant = 0, byte breed = 0)
    {
        var (half, height) = Remains.Size(kind, species, breed);
        var body = new EntityBody(half, height) { Position = pos };
        var e = new ServerEntity(_nextId++, kind, body) { Species = species, Yaw = yaw, Nutrition = nutrition, Variant = variant, Breed = Breeds.Known(species, breed) };
        _entities.Add(e.Id, e);
        return e;
    }

    /// <summary>
    /// Kadaver und Knochen: fallen zu Boden, Kadaver verwesen nach <see cref="Remains.CarcassDays"/> zu Knochen,
    /// Knochen zerfallen nach <see cref="Remains.BonesDays"/>. <paramref name="daySeconds"/> ist die Länge eines Spieltags.
    /// </summary>
    public void TickRemains(double dt, IBlockAccess world, double daySeconds, double speed)
    {
        foreach (var e in _entities.Values.ToList())
        {
            if (!Remains.Is(e.Kind)) continue;
            if (e.Hook is not null) { e.Age += dt; continue; } // die Winde bewegt es
            e.Age += dt * speed;
            if (e.Kind == EntityKind.Carcass && e.Age >= Remains.CarcassDays * daySeconds)
            {
                Remove(e);
                SpawnRemains(EntityKind.Bones, e.Species, e.Body.Position, e.Yaw, variant: e.Variant, breed: e.Breed);
                continue;
            }
            if (e.Kind == EntityKind.Bones && e.Age >= Remains.BonesDays * daySeconds)
            {
                Remove(e);
                continue;
            }
            var b = e.Body;
            if (!world.IsLoaded((int)System.Math.Floor(b.Position.X), (int)System.Math.Floor(b.Position.Y), (int)System.Math.Floor(b.Position.Z))) continue;
            if (b.OnGround && b.Velocity.Length < 0.01 && b.Collides(world, b.Position with { Y = b.Position.Y - 0.05 })) continue;
            b.Step(world, 0, 0, 0, false, dt, friction: 8);
            if (b.Collides(world, b.Position)) b.Position = b.Position with { Y = System.Math.Floor(b.Position.Y) + 1 };
        }
    }

    public void Remove(ServerEntity e)
    {
        if (e.Removed) return;
        e.Removed = true;
        _entities.Remove(e.Id);
        _removed.Add(e.Id);
    }

    /// <summary>Wasser bewegt, was ruhig daliegt: Schwimmendes hebt es, Gesunkenes schiebt seine Strömung weiter.</summary>
    private static bool Stirs(IBlockAccess world, EntityBody b)
    {
        var at = b.Position with { Y = b.Position.Y + b.Height * 0.4 };
        var cell = at.ToBlockPos();
        return Waters.IsWet(world, cell.X, cell.Y, cell.Z) && (b.Buoyancy > 0 || Waters.CurrentAt(world, at) != Vec3d.Zero);
    }

    /// <summary>
    /// Gegenstände: fallen, rutschen aus, verschmelzen mit gleichen in der Nähe und verschwinden nach einer Weile. Mit
    /// <paramref name="ages"/> = false werden sie dabei nicht älter (Zeitraffer: liegen bleibt etwas nach echter Zeit).
    /// </summary>
    public void TickItems(double dt, IBlockAccess world, double despawnSeconds, bool ages = true)
    {
        foreach (var e in _entities.Values.ToList())
        {
            if (e.Kind != EntityKind.Item) continue;
            if (ages) e.Age += dt;
            if (e.PickupDelay > 0) e.PickupDelay -= dt;
            if (e.Age > despawnSeconds && !(e.Item.Id == ItemIds.StorageCell && e.Item.Data > 0) && !Items.Bags.IsFilled(e.Item)) { Remove(e); continue; } // gefüllte Speicherzellen und Taschen bleiben liegen
            var b = e.Body;
            if (!world.IsLoaded((int)System.Math.Floor(b.Position.X), (int)System.Math.Floor(b.Position.Y), (int)System.Math.Floor(b.Position.Z))) continue;
            if (e.InChute) continue; // Schritt 6: die Rutsche führt ihn (GameServer.TickChutes)
            if (e.OnBelt && !ages) continue; // im Zeitraffer die teuerste Rechnung, und sie änderte nichts
            // Liegt ruhig auf festem Grund: nichts zu rechnen.
            if (b.OnGround && b.Velocity.Length < 0.01 && b.Collides(world, b.Position with { Y = b.Position.Y - 0.05 }) && !Stirs(world, b)) continue;
            b.Step(world, 0, 0, 0, false, dt, friction: 6);
            if (b.Collides(world, b.Position)) b.Position = b.Position with { Y = System.Math.Floor(b.Position.Y) + 1 }; // im Block gelandet: nach oben schieben
        }

        _mergeTimer += dt;
        if (_mergeTimer < 1) return;
        _mergeTimer = 0;
        var items = _entities.Values.Where(e => e.Kind == EntityKind.Item && !e.Removed).ToList();
        for (int i = 0; i < items.Count; i++)
        {
            var a = items[i];
            if (a.Removed) continue;
            for (int j = i + 1; j < items.Count; j++)
            {
                var b = items[j];
                if (b.Removed || !b.Item.SameKind(a.Item) || (a.Body.Position - b.Body.Position).Length > 0.8) continue;
                int room = ItemRegistry.MaxStack(a.Item.Id) - a.Item.Count;
                if (room <= 0) break;
                int move = System.Math.Min(room, b.Item.Count);
                a.Item = a.Item with { Count = a.Item.Count + move, Data = Farming.MergedData(a.Item, b.Item.WithCount(move)) };
                a.Age = System.Math.Min(a.Age, b.Age);
                if (move == b.Item.Count) Remove(b);
                else b.Item = b.Item with { Count = b.Item.Count - move };
            }
        }
    }

    public List<SavedItem> SaveItems() => _entities.Values
        .Where(e => e.Kind == EntityKind.Item || e.Shot is not null) // Pfeile und Speere werden als liegende Gegenstände gespeichert
        .Select(e => new SavedItem { X = e.Body.Position.X, Y = e.Body.Position.Y, Z = e.Body.Position.Z, Id = e.Item.Id, Count = e.Item.Count, Data = e.Item.Data, Extra = e.Item.Extra, Hue = e.Item.Hue, Age = e.Age, Inside = SavedContainer.Pack(Bags.Inside(e.Item)) })
        .ToList();

    public void LoadItems(IEnumerable<SavedItem> items)
    {
        foreach (var s in items)
        {
            if (!ItemRegistry.Known(s.Id) || s.Count <= 0) continue;
            ushort id = World.Stoves.UpgradeItem(s.Id);
            if (Items.Bags.Of(id) is { } bag)
            {
                foreach (var stack in SavedContainer.Unpack(bag, s.Inside, Bags)) SpawnItem(new Vec3d(s.X, s.Y, s.Z), stack, Vec3d.Zero, 0).Age = s.Age;
                continue;
            }
            var e = SpawnItem(new Vec3d(s.X, s.Y, s.Z), new ItemStack(id, s.Count, s.Data, s.Extra) { Hue = s.Hue }, Vec3d.Zero, 0);
            e.Age = s.Age;
        }
    }

    /// <summary>Was in den gefüllten Taschen steckt, die hier liegen.</summary>
    public BagStore Bags { get; set; } = new();
}

/// <summary>Ein fallender Block: welcher, wo er gerade ist und wen er schon getroffen hat (Tiere mit ihrer Kennung, Spieler mit minus ihrer).</summary>
internal sealed class FallState(ushort block, Physics.FallingBody body)
{
    public ushort Block { get; } = block;
    public Physics.FallingBody Body { get; } = body;
    public HashSet<int> Struck { get; } = [];
}

/// <summary>Ein Pfeil oder Speer: wer ihn abschoss, wie er fliegt, ob er steckt.</summary>
internal sealed class ShotState
{
    /// <summary>Der Spieler, der geschossen hat; bei einem Monster (<see cref="Foe"/>) keiner.</summary>
    public int Shooter { get; init; }

    /// <summary>Ein Monster hat geschossen: Es trifft Spieler statt Tiere und welkt, sobald es ins Licht kommt.</summary>
    public bool Foe { get; init; }

    /// <summary>Ein wütendes Monster hat geschossen: Sein Dorn welkt nicht im Licht.</summary>
    public bool Furious { get; init; }
    public required Selfcraft.Core.Items.Hunting.ShotInfo Info { get; init; }
    public float Damage { get; init; }

    /// <summary>Wie das Geschoss trifft: Breitspitzen hauen, alles andere sticht (<see cref="Selfcraft.Core.Items.DamageTypes.Of(Selfcraft.Core.Items.Hunting.AmmoKind)"/>).</summary>
    public Selfcraft.Core.Items.DamageType Type { get; init; } = Selfcraft.Core.Items.DamageType.Pierce;

    /// <summary>Neigung der Flugbahn (Drehung steht am Ding).</summary>
    public double Pitch { get; set; }
    public bool Stuck { get; init; }

    /// <summary>Harpune: kommt an ihrer Leine zurück zum Schützen.</summary>
    public bool Returning { get; init; }
    public Selfcraft.Core.Math.BlockPos StuckIn { get; init; }
}

/// <summary>Die Harpune steckt in einem Tier: wer es heranholt, womit, und wie lange die Winde noch zieht (Sekunden).</summary>
internal sealed class HookState
{
    public int Shooter { get; init; }
    public ItemStack Harpoon { get; init; }
    public required ShotState Shot { get; init; }
    public double Time { get; set; }
}

/// <summary>Zustand des Verhaltens einer Kreatur .</summary>
internal sealed class CreatureBrain
{
    public int? TargetPlayer { get; set; }
    public Vec3d? WanderTarget { get; set; }
    public double Timer { get; set; }
    public double AttackCooldown { get; set; }

    /// <summary>Sekunden, bis der begonnene Schlag trifft (0: keiner); <c>SwingAt</c>: gegen diesen Spieler.</summary>
    public double Swing { get; set; }
    public int SwingAt { get; set; }

    /// <summary>Sekunden, seit den Spielern gemeldet wurde, dass das Tier ausholt.</summary>
    public double SinceStrike { get; set; } = 10;

    /// <summary>Sekunden, bis es wieder droht oder die Henne auf dem Nest wieder gurrt.</summary>
    public double NoiseWait { get; set; }

    /// <summary>Abstand zum Ziel im letzten Takt: daraus folgt, ob es gleich in Reichweite ist.</summary>
    public double TargetDistance { get; set; } = double.PositiveInfinity;
    public double FleeTime { get; set; }
    public bool Provoked { get; set; }
    public double Stun { get; set; }

    /// <summary>Uhr des Servers: vorher betäubt der Elektroschlagstock es nicht noch einmal.</summary>
    public double ShockAt { get; set; }
    public Vec3d? FleeFrom { get; set; }

    // Tierhaltung
    public bool Tame { get; set; }
    public double LoveTime { get; set; }
    public double LoveCooldown { get; set; }
    public double EggTimer { get; set; }
    public double ManureTimer { get; set; }

    // Vintage-Treue 3: Hühner (Zeitpunkte in Spielstunden seit Weltbeginn)
    public int Generation { get; set; }
    public byte Variant { get; set; }
    public double GrowHours { get; set; }
    public double Portions { get; set; }
    public double EatAt { get; set; }
    public double LayAt { get; set; }
    public Selfcraft.Core.Math.BlockPos? Target { get; set; }
    public double TargetSince { get; set; }
    public double SitSeconds { get; set; }
    public double SitUntil { get; set; }

    // Vintage-Treue 7, Teil 3: Herde und Nachwuchs (Spielstunden seit Weltbeginn)
    public int HerdId { get; set; }
    public double PregnantUntil { get; set; }
    public double BreedAt { get; set; }
    public bool Fleeing { get; set; }

    // Vintage-Treue 8, Teil 2: Wehren für eine Weile (Sekunden), Wurf und Melken (Spielstunden seit Weltbeginn)
    public double FightTime { get; set; }
    public double LastBirth { get; set; } = -1e9;
    public double LastMilked { get; set; } = -1e9;

    // Winter: zuletzt gefressen, zuletzt gewogen (Spielstunden seit Weltbeginn) und der Trog, an dem es zuletzt stand (Content/Animals/Fodder)
    public double LastAte { get; set; } = -1e9;
    public double WeighedAt { get; set; }
    public Selfcraft.Core.Math.BlockPos? LastTrough { get; set; }

    // Loses Futter, zu dem das Tier gerade will (Sekunden seit Serverstart): kommt es nicht näher, gibt es auf (GameServer.LooseFood)
    public int FoodId { get; set; } = -1;
    public double FoodNear { get; set; }
    public double FoodSince { get; set; }
    public double FoodSeen { get; set; }
    public double NoLooseFoodUntil { get; set; }

    // Dasselbe für den Strauch mit reifen Beeren (GameServer.RipeBushFor)
    public Selfcraft.Core.Math.BlockPos? Bush { get; set; }
    public double BushNear { get; set; }
    public double BushSince { get; set; }
    public double BushSeen { get; set; }
    public double NoBushUntil { get; set; }

    // Und für die junge Feldfrucht (GameServer.Nibbling.cs); CropAt (Spielstunden): bis dahin geht es an kein Beet
    public Selfcraft.Core.Math.BlockPos? Crop { get; set; }
    public double CropNear { get; set; }
    public double CropSince { get; set; }
    public double CropSeen { get; set; }
    public double NoCropUntil { get; set; }
    public double CropAt { get; set; }

    // Monster und Licht (GameServer.Darkness), Zeiten in Sekunden
    public double Wary { get; set; }              // sucht so lange kein neues Ziel
    public Queue<Vec3d>? Path { get; set; }       // Weg ins Dunkle
    public double PathWait { get; set; }          // bis zur nächsten Suche danach
    public int Side { get; set; } = 1;            // auf welcher Seite es um das Licht herumgeht (1 oder −1)
    public double SideHold { get; set; }          // so lange behält es die Seite
    public double LurkTime { get; set; }          // so lange lauert es schon
    public double LurkRest { get; set; }          // bis zum nächsten Schleichen
    public double SidleTime { get; set; }         // schleicht noch so lange seitlich
    public double Pressed { get; set; }           // drückt so lange schon gegen eine Wand
    public double Bored { get; set; }             // so lange lässt es Spieler im Licht in Ruhe
    public double Fury { get; set; }              // so lange ist es noch wütend und geht trotz des Lichts auf den los, der es getroffen hat
    public int? FuryAt { get; set; }              // dieser Spieler war es
    public double Burnt { get; set; }             // so lange brennt das Licht schon (volles Licht), seit es zuletzt wehtat

    // Dornspucker, Huscher, Erzrücken (GameServer.Monsters), Zeiten in Sekunden
    public double WindUp { get; set; }            // holt noch so lange aus, bis der Dorn fliegt oder der Fuß aufschlägt
    public double Retreat { get; set; }           // springt nach dem Biss noch so lange zurück
    public double Circle { get; set; }            // umkreist sein Ziel noch so lange, bevor es vorschnellt
    public int? Quarry { get; set; }              // zu diesem Spieler kehrt es nach dem Schreck zurück, auch wenn es ihn nicht mehr sieht

    // Betäubungsgewehr (GameServer.Outfit.Hunt), Zeiten in Sekunden
    public double Doze { get; set; }              // bis es einschläft
    public double Sleep { get; set; }             // so lange schläft es noch
    public double SleepNext { get; set; }         // so lange wird es schlafen

    /// <summary>Zustand der großen Meerestiere und der Vögel am Wasser (GameServer.SeaAnimals.cs, GameServer.ShoreBirds.cs).</summary>
    public SeaMind? Sea { get; set; }

    /// <summary>Zustand der Monster der Gegenden (GameServer.NewMonsters.cs).</summary>
    public MonsterQuirk? Quirk { get; set; }

    /// <summary>Hunger, Wesen, Jagd und Mutter (GameServer.Temper.cs, GameServer.Beasts.cs).</summary>
    public BeastMind Beast { get; } = new();
}
