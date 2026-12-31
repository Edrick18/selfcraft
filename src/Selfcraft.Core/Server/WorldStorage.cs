using System.Text.Json;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Grunddaten einer Welt, gespeichert in world.json.</summary>
public sealed class WorldInfo
{
    public int FormatVersion { get; set; } = 1;
    public string Name { get; set; } = "Neue Welt";
    public long Seed { get; set; }
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public DateTime LastPlayed { get; set; } = DateTime.UtcNow;
    public int SpawnX { get; set; }
    public int SpawnY { get; set; }
    public int SpawnZ { get; set; }

    /// <summary>Spielzeit in Spieltagen seit Jahresbeginn (0 = noch nicht gesetzt).</summary>
    public double TotalDays { get; set; }

    public WorldSettings Settings { get; set; } = new();
}

/// <summary>Ein zusammengebautes Rüstungsstück: seine Nummer und die Teile mit ihrer Abnutzung.</summary>
public sealed class SavedBuild
{
    public int Handle { get; set; }
    public List<SavedPart> Parts { get; set; } = new();

    public sealed class SavedPart
    {
        public ushort Id { get; set; }
        public int Wear { get; set; }
    }
}

/// <summary>Gespeicherter Stand eines Spielers.</summary>
public sealed class PlayerData
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public int Selected { get; set; }
    public List<SlotData> Slots { get; set; } = new();

    // Lebenswerte (fehlen in Spielständen aus Meilenstein 1)
    public float? Health { get; set; }
    public float? Satiety { get; set; }
    public float? BodyTemperature { get; set; }
    public float? Drunk { get; set; }
    public float? Refreshed { get; set; } // Speiseeis
    public float? Wetness { get; set; }
    public double? WetDay { get; set; }
    public float? RegenPool { get; set; }
    public float? RegenSeconds { get; set; }
    public float? PoisonPool { get; set; } // giftige Pilze
    public float? PoisonSeconds { get; set; }
    public float[]? Nutrients { get; set; }

    /// <summary>Das Bett, in dem der Spieler zuletzt geschlafen hat (x, y, z); dort steht er nach dem Tod wieder auf. Fehlt in älteren Spielständen.</summary>
    public int[]? Bed { get; set; }

    /// <summary>Müdigkeit 0 bis 12 (fehlt in Spielständen davor: ausgeschlafen).</summary>
    public float? Tiredness { get; set; }

    /// <summary>Angezogene Rüstung (fehlt in Spielständen vor Meilenstein 4).</summary>
    public List<SlotData>? Armor { get; set; }

    /// <summary>Nebenhand (fehlt in Spielständen vor dem Amboss-Umbau, Teil B).</summary>
    public SlotData? OffHand { get; set; }

    /// <summary>Marker und Erzproben auf der Karte (fehlen in Spielständen vor der Karte).</summary>
    public List<MapMark>? Marks { get; set; }
    public List<OreSample>? Samples { get; set; }

    /// <summary>Pilzarten, die er schon gegessen hat (<see cref="World.Mushroom.Key"/>): Von ihnen weiß er, was sie anrichten. Fehlt in Spielständen davor.</summary>
    public string[]? Tasted { get; set; }

    /// <summary>Tode, die nach der Regel „Leben“ zählen (fehlen in Spielständen davor: keine).</summary>
    public int Deaths { get; set; }

    /// <summary>Saß beim Abmelden in einem Boot (fehlt in Spielständen vor den Booten): Er sitzt danach wieder darin, wenn es noch da ist.</summary>
    public bool? Aboard { get; set; }

    public ItemStack LoadOffHand() => // auch mehr, als heute zusammenpasst
        OffHand is { } o && ItemRegistry.Known(o.Id) && o.Count > 0 && World.Stoves.UpgradeItem(o.Id) is var id
            ? new ItemStack(id, o.Count, o.Data, o.Extra) { Hue = o.Hue } : ItemStack.Empty;

    /// <summary>
    /// Zieht die gespeicherte Rüstung und Kleidung an. Spielstände vor Vintage-Treue 8, Teil 5 hatten vier gemeinsame Felder: jedes Teil
    /// kommt in sein neues Feld, Metallstiefel werden zu Blechen, was keinen Platz findet, kommt ins Inventar.
    /// </summary>
    /// <returns>Was auch dort nicht passte.</returns>
    public List<ItemStack> ApplyArmor(ItemStack[] armor, Inventory inv)
    {
        var rest = new List<ItemStack>();
        foreach (var a in Armor ?? [])
        {
            if (!ItemRegistry.Exists(a.Id)) continue;
            var stack = ItemRegistry.Upgrade(new ItemStack(a.Id, 1, a.Data, a.Extra) { Hue = a.Hue }); // Extra: Nummer eines zusammengebauten Stücks; Hue: gefärbtes Leinen
            int slot = ArmorRules.SlotOf(stack.Id);
            if (slot < 0 && stack.Id == a.Id) continue;
            if (slot >= 0 && slot < armor.Length && armor[slot].IsEmpty) armor[slot] = stack;
            else if (inv.Add(stack) is > 0 and var left) rest.Add(stack.WithCount(left));
        }
        return rest;
    }

    /// <summary>
    /// So sind <see cref="Slots"/> nummeriert: 0 ist die alte Reihe aus neun Feldern Schnellleiste und 27 Feldern Rucksack, 1 zehn Felder, vier
    /// Taschenplätze und dahinter der Inhalt der Taschen.
    /// </summary>
    public int Layout { get; set; }

    /// <summary>Was beim Speichern am Mauszeiger hing oder im Raster lag; nach einem Absturz kommt es so zurück.</summary>
    public List<SlotData>? Loose { get; set; }

    /// <summary>Stand der Inhaltspakete an diesem Spieler, je Paket unter seinem Kurznamen (ContentPack.SavePlayer).</summary>
    public Dictionary<string, JsonElement>? Content { get; set; }

    public sealed class SlotData
    {
        public int Slot { get; set; }
        public ushort Id { get; set; }
        public int Count { get; set; }
        public int Data { get; set; }
        public int Extra { get; set; }
        public byte Hue { get; set; }

        /// <summary>Gefüllte Tasche außerhalb der Taschenplätze: ihr Inhalt, je Platz ein Feld.</summary>
        public List<SavedContainer.SavedStack>? Inside { get; set; }

        public static SlotData From(int slot, ItemStack s, BagStore bags) =>
            new() { Slot = slot, Id = s.Id, Count = s.Count, Data = s.Data, Extra = s.Extra, Hue = s.Hue, Inside = SavedContainer.Pack(bags.Inside(s)) };
    }

    public static PlayerData From(Vec3d pos, float yaw, float pitch, Inventory inv, Vitals vitals)
    {
        var d = new PlayerData
        {
            Layout = 1,
            X = pos.X, Y = pos.Y, Z = pos.Z, Yaw = yaw, Pitch = pitch, Selected = inv.Selected,
            Health = vitals.Health, Satiety = vitals.Satiety, Nutrients = (float[])vitals.Nutrients.Clone(), BodyTemperature = vitals.BodyTemperature, Drunk = vitals.Drunk, Refreshed = vitals.Refreshed, RegenPool = vitals.RegenPool, RegenSeconds = vitals.RegenSeconds,
            PoisonPool = vitals.PoisonPool, PoisonSeconds = vitals.PoisonSeconds, Wetness = vitals.Wetness, WetDay = vitals.WetDay,
        };
        for (int i = 0; i < inv.Size; i++)
        {
            var s = inv[i];
            if (!s.IsEmpty) d.Slots.Add(new SlotData { Slot = i, Id = s.Id, Count = s.Count, Data = inv.IsBagSlot(i) ? 0 : s.Data, Extra = s.Extra, Hue = s.Hue }); // der Inhalt der Taschen steht dahinter
        }
        return d;
    }

    /// <returns>Was im Inventar keinen Platz mehr findet: aus einem alten Stand ohne Taschen oder aus einer Tasche, die geschrumpft ist.</returns>
    public List<ItemStack> ApplyTo(Inventory inv, Vitals vitals)
    {
        var homeless = new List<ItemStack>();
        var later = new List<ItemStack>();
        foreach (var s in Slots.Where(s => ItemRegistry.Known(s.Id) && s.Count > 0).OrderBy(s => s.Slot)) // die Taschen vor ihrem Inhalt
        {
            var stack = ItemRegistry.Upgrade(new ItemStack(s.Id, s.Count, s.Data, s.Extra) { Hue = s.Hue });
            if (Bags.Is(stack.Id)) stack = new ItemStack(stack.Id, 1);
            bool known = Layout > 0 || s.Slot < OldHotbar;
            if (known && s.Slot >= 0 && s.Slot < inv.Size && (!inv.IsBagSlot(s.Slot) || Bags.Is(stack.Id)) && inv[s.Slot].IsEmpty)
            {
                inv.SetSlot(s.Slot, stack); // auch mehr, als heute zusammenpasst: Er bleibt liegen und wächst nur nicht mehr
                stack = ItemStack.Empty;
            }
            if (!stack.IsEmpty) later.Add(stack);
        }
        foreach (var l in Loose ?? [])
            if (Bags.Of(l.Id) is { } bag) later.AddRange(SavedContainer.Unpack(bag, l.Inside, inv.Store));
            else if (ItemRegistry.Known(l.Id) && l.Count > 0) later.Add(ItemRegistry.Upgrade(new ItemStack(l.Id, l.Count, l.Data, l.Extra) { Hue = l.Hue }));
        foreach (var stack in later)
            if (!(Bags.IsFilled(stack) && inv.TryEquip(stack)) && inv.Add(stack) is > 0 and var left) homeless.Add(stack.WithCount(left));
        inv.Select(Selected);
        ApplyVitals(vitals);
        return homeless;
    }

    /// <summary>Nur Leben, Sättigung und Wirkungen, ohne das Gepäck (auch beim Zurückschalten aus dem Kreativmodus).</summary>
    public void ApplyVitals(Vitals vitals)
    {
        if (Satiety is { } sat) vitals.Satiety = System.Math.Clamp(sat, 0, Vitals.MaxSatiety);
        if (Nutrients is { } n)
            for (int i = 0; i < System.Math.Min(n.Length, vitals.Nutrients.Length); i++) vitals.Nutrients[i] = System.Math.Clamp(n[i], 0, Vitals.MaxNutrient);
        if (Health is { } h) vitals.Health = System.Math.Clamp(h, 0, vitals.MaxHealth);
        if (BodyTemperature is { } bt) vitals.BodyTemperature = System.Math.Clamp(bt, Vitals.MinBodyTemperature, Vitals.MaxBodyTemperature);
        if (Drunk is { } d) vitals.Drunk = System.Math.Clamp(d, 0, 1);
        if (Wetness is { } wet && WetDay is { } day) (vitals.Wetness, vitals.WetDay) = (System.Math.Clamp(wet, 0, 1), day);
        if (Refreshed is { } cool) vitals.Refreshed = System.Math.Clamp(cool, 0, (float)IceCream.RefreshSeconds);
        if (RegenPool is { } rp && RegenSeconds is { } rs && rp > 0 && rs > 0) { vitals.RegenPool = System.Math.Clamp(rp, 0, Healing.PoolCap); vitals.RegenSeconds = System.Math.Clamp(rs, 0, 600); }
        if (PoisonPool is { } pp && PoisonSeconds is { } ps) vitals.ApplyPoison(pp, System.Math.Min(ps, 60));
    }

    private const int OldHotbar = 9;
}

/// <summary>
/// Spielstand auf der Festplatte. Gespeichert werden nur Chunks, die Spieler verändert haben;
/// alles andere entsteht beim Laden neu aus der Startzahl.
/// Aufbau: world.json, chunks/&lt;x&gt;.&lt;y&gt;.&lt;z&gt;.chunk, players/&lt;name&gt;.json
/// </summary>
public sealed class SavedAnimal
{
    public byte Kind { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public float Yaw { get; set; }
    public float Health { get; set; }
    public double EggTimer { get; set; }
    public double LoveCooldown { get; set; }
    public double ManureTimer { get; set; }

    // Vintage-Treue 3: Hühner
    public int Generation { get; set; }
    public byte Variant { get; set; }
    public double GrowHours { get; set; }
    public double Portions { get; set; }
    public double EatAt { get; set; }
    public double LayAt { get; set; }

    // Vintage-Treue 7, Teil 3: Herde und Nachwuchs
    public int HerdId { get; set; }
    public double PregnantUntil { get; set; }
    public double BreedAt { get; set; }

    // Vintage-Treue 8, Teil 2: letzter Wurf und letztes Melken (Spielstunden)
    public double? LastBirth { get; set; }
    public double? LastMilked { get; set; }

    /// <summary>Ein wildes Tier, das hinter einem Zaun steht. Ältere Spielstände haben nur zahme.</summary>
    public bool Wild { get; set; }

    /// <summary>Bei Kadavern und Knochen: von welchem Tier.</summary>
    public byte Species { get; set; }

    /// <summary>Rasse (<see cref="Entities.Breeds"/>) und bei Raubtieren der Hunger; fehlen in älteren Spielständen. Kadaver: welcher Teil schon gefressen ist.</summary>
    public byte Breed { get; set; }
    public double? Fed { get; set; }
    public double Eaten { get; set; }

    /// <summary>Geweih, Verbände, Streicheln und Zusammenbruch (Content/Animals); null: nichts davon.</summary>
    public Content.Animals.SavedCare? Care { get; set; }

    /// <summary>Steht an Bord: Nummer des Boots (<see cref="SavedFit.Key"/>), Pfosten, und ob ein Seil es hält (0 oder 1).</summary>
    public int[]? Berth { get; set; }

    /// <summary>Bei Kadavern und Knochen: wie lange sie schon liegen (Sekunden).</summary>
    public double Age { get; set; }

    /// <summary>Ernährungszustand 0 bis 1 (fehlt in älteren Spielständen).</summary>
    public float? Nutrition { get; set; }

    /// <summary>Bei ausgenommenen Kadavern: die noch nicht genommene Ausbeute.</summary>
    public List<SavedContainer.SavedStack>? Loot { get; set; }

    /// <summary>Halfter, Arbeit und der Block, an dem das Tier arbeitet (GameServer.Draft.cs).</summary>
    public bool Harnessed { get; set; }
    public byte Work { get; set; }
    public int[]? WorksAt { get; set; }

    /// <summary>Tier: der angehängte Pflug samt Abnutzung. Karren: er hing hinter einem Tier (GameServer.Draft.Plow.cs).</summary>
    public SavedContainer.SavedStack? Plow { get; set; }
    public bool BehindAnimal { get; set; }

    /// <summary>Nur bei Booten; der Laderaum steht in <see cref="Loot"/>.</summary>
    public SavedBoat? Boat { get; set; }

    /// <summary>Lore und Grubenlok (GameServer.Wagons.Save.cs).</summary>
    public SavedWagon? Wagon { get; set; }
}

/// <summary>Was ein Boot über seine Lage hinaus ausmacht (animals.json).</summary>
public sealed class SavedBoat
{
    public byte Kind { get; set; }
    public int Step { get; set; }
    public int Added { get; set; }
    public byte Flags { get; set; }
    public double Fuel { get; set; }
    public double Pressure { get; set; }
    public List<SavedContainer.SavedStack>? Parts { get; set; }
    public List<SavedContainer.SavedStack>? Catch { get; set; }

    /// <summary>Stellplätze, ihre Ladung und die Schilde (Content/Animals); null in älteren Spielständen.</summary>
    public SavedFit? Fit { get; set; }
}

/// <summary>Nährstoffe eines Ackers (farmland.json).</summary>
public sealed class SavedSoil
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public double N { get; set; }
    public double P { get; set; }
    public double K { get; set; }
    public double Days { get; set; }

    // Vintage-Treue 3: Vorrat aus Mitteln, Feuchte, Wachstum und Schaden der Pflanze
    public double PendingN { get; set; }
    public double PendingP { get; set; }
    public double PendingK { get; set; }
    public double? Moisture { get; set; }
    public bool PotashUsed { get; set; }
    public double Growth { get; set; }
    public double StageNeed { get; set; }
    public double Damage { get; set; }
    public bool Stunted { get; set; }
    public bool RipeCold { get; set; }
    public double Sprinkled { get; set; } // Beregner: wann zuletzt gegossen
    public double LastBush { get; set; } // wann zuletzt ein gepflanzter Beerenstrauch darauf stand
}

/// <summary>Ein Beerenstrauch, an dem jemand etwas getan hat (berrybushes.json).</summary>
public sealed class SavedBush
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public string Kind { get; set; } = "";
    public World.BushStage Stage { get; set; }
    public double Left { get; set; }
    public World.BushHealth Health { get; set; }
    public World.BushTraits Traits { get; set; }
    public int Round { get; set; }
    public int Step { get; set; }
    public bool Planted { get; set; }
    public double PlantedAt { get; set; }
    public double CutFrom { get; set; }
}

public sealed class SavedContainer
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public byte Kind { get; set; }
    public List<SavedStack> Slots { get; set; } = new();
    public bool Lit { get; set; }
    public double BurnLeft { get; set; }
    public double BurnTotal { get; set; }
    public double Progress { get; set; }
    public double Progress2 { get; set; }
    public int MeltCopper { get; set; }
    public int MeltTin { get; set; }
    public int MeltBronze { get; set; }
    public int Phase { get; set; }
    public int Setting { get; set; }
    public int Setting2 { get; set; }
    public double Temperature { get; set; }
    public double ChargeTemperature { get; set; }
    public double MeltProgress { get; set; }
    public ushort BurningFuel { get; set; }
    public double Timer { get; set; }

    /// <summary>Herd mit Automatik: das gemerkte Bratgut je Topf (0 = keines).</summary>
    public ushort RoastA { get; set; }
    public ushort RoastB { get; set; }
    /// <summary>Herd mit Automatik: die gemerkten Zutaten je Topf (vier Felder), null = keine.</summary>
    public List<SavedStack>? RecipeA { get; set; }
    public List<SavedStack>? RecipeB { get; set; }
    /// <summary>Herd: Inhalt aus Feldern, die es nicht mehr gibt, noch nicht herausgefallen.</summary>
    public List<SavedStack>? Spill { get; set; }
    /// <summary>Lötplatz: gelötete Stellen und Kleckse (<see cref="SolderJob.Pack"/>), null = nichts.</summary>
    public List<int>? Solder { get; set; }
    /// <summary>Räuchergestell: Stunden je Haken und die Pfanne darunter (<see cref="SmokeState.Pack"/>).</summary>
    public List<double>? Smoke { get; set; }
    /// <summary>Schild: sein Text, null = keiner.</summary>
    public string? Text { get; set; }

    public sealed class SavedStack
    {
        public ushort Id { get; set; }
        public int Count { get; set; }
        public int Data { get; set; }
        public int Extra { get; set; }
        public byte Hue { get; set; }
    }

    private static SavedStack Save(ItemStack s) => new() { Id = s.IsEmpty ? (ushort)0 : s.Id, Count = s.Count, Data = s.Data, Extra = s.Extra, Hue = s.Hue };

    /// <summary>Der Inhalt einer losen Tasche zum Speichern, null ohne.</summary>
    internal static List<SavedStack>? Pack(ItemStack[]? inside) => inside is null ? null : [.. inside.Select(Save)];

    /// <summary>Eine gespeicherte Tasche mit ihrem Inhalt, dahinter einzeln, was heute nicht mehr hineinpasst.</summary>
    internal static List<ItemStack> Unpack(BagDef bag, List<SavedStack>? inside, BagStore store)
    {
        var all = (inside ?? []).Select(Load).ToList();
        var slots = new ItemStack[bag.Slots];
        for (int i = 0; i < slots.Length && i < all.Count; i++) slots[i] = all[i];
        return [store.Pack(bag.Id, slots), .. all.Skip(slots.Length).Where(x => !x.IsEmpty)];
    }

    private static ItemStack Load(SavedStack s) => s.Id != 0 && s.Count > 0 && ItemRegistry.Known(s.Id)
        ? ItemRegistry.Upgrade(new ItemStack(s.Id, s.Count, s.Data, s.Extra) { Hue = s.Hue }) : ItemStack.Empty;

    private static StoveMemory? LoadMemory(ushort roast, List<SavedStack>? recipe) =>
        roast != 0 ? (ItemRegistry.Exists(roast) ? new StoveMemory(roast, []) : null)
        : recipe is { Count: Stoves.ContentSlots } ? new StoveMemory(0, recipe.Select(Load).ToArray()) : null;

    public static SavedContainer From(BlockContainer c) => new()
    {
        X = c.Pos.X, Y = c.Pos.Y, Z = c.Pos.Z, Kind = (byte)c.Kind,
        Slots = c.Slots.Select(Save).ToList(),
        RoastA = c.Memory[0]?.Roast ?? 0, RecipeA = c.Memory[0] is { Roast: 0 } a ? a.Recipe.Select(Save).ToList() : null,
        RoastB = c.Memory[1]?.Roast ?? 0, RecipeB = c.Memory[1] is { Roast: 0 } b ? b.Recipe.Select(Save).ToList() : null,
        Spill = c.Spill?.Select(Save).ToList(),
        Solder = c.Solder is { IsNew: false } job ? [.. job.Pack()] : null,
        Smoke = c.Smoke?.Pack(),
        Text = c.Text.Length > 0 ? c.Text : null,
        Lit = c.Lit, BurnLeft = c.BurnLeft, BurnTotal = c.BurnTotal, Progress = c.Progress, Progress2 = c.Progress2,
        MeltCopper = c.MeltCopper, MeltTin = c.MeltTin, MeltBronze = c.MeltBronze, Phase = c.Phase, Setting = c.Setting, Setting2 = c.Setting2,
        Temperature = c.Temperature, ChargeTemperature = c.ChargeTemperature, MeltProgress = c.MeltProgress, BurningFuel = c.BurningFuel, Timer = c.Timer,
    };

    public BlockContainer? ToContainer()
    {
        var kind = (ContainerKind)Kind;
        if (ContainerRules.SlotCount(kind) == 0) return null;
        var bag = Bags.Is(kind) ? Bags.Of((ushort)Setting) ?? Bags.All.First(b => b.Container == kind) : null;
        var c = new BlockContainer(new BlockPos(X, Y, Z), kind, bag is null ? null : new ItemStack[bag.Slots])
        {
            Lit = Lit, BurnLeft = BurnLeft, BurnTotal = BurnTotal, Progress = Progress, Progress2 = Progress2,
            MeltCopper = MeltCopper, MeltTin = MeltTin, MeltBronze = MeltBronze, Phase = Phase, Setting = Setting, Setting2 = Setting2,
            Temperature = Temperature, ChargeTemperature = ChargeTemperature, MeltProgress = MeltProgress, BurningFuel = BurningFuel, Timer = Timer,
        };
        for (int i = 0; i < c.Slots.Length && i < Slots.Count; i++) c.Slots[i] = Load(Slots[i]);
        // Eistruhe und Eisschrank hatten weniger Felder: Das Eisfach ist immer das letzte
        if (Icebox.IceSlot(kind) is > 0 and var ice && Slots.Count is > 0 and var had && had <= ice) (c.Slots[ice], c.Slots[had - 1]) = (c.Slots[had - 1], ItemStack.Empty);
        if (kind == ContainerKind.Shelf && Slots.Count == 6) // alte Regale hatten je Boden drei Plätze, unten begann es bei 3
            (c.Slots[3], c.Slots[4], c.Slots[5], c.Slots[6]) = (ItemStack.Empty, c.Slots[3], c.Slots[4], c.Slots[5]);
        if (ContainerRules.KeepsSurplus(kind)) c.Overfill(Slots.Skip(c.Slots.Length).Concat(Spill ?? []).Select(Load));
        if (Solder is not null) c.Solder = SolderJob.Unpack(Solder);
        if (Smoke is not null) c.Smoke = SmokeState.Unpack(Smoke);
        c.Text = Signs.Clean(Text);
        if (bag is not null && Slots.Skip(c.Slots.Length).Concat(Spill ?? []).Select(Load).Where(s => !s.IsEmpty).ToList() is { Count: > 0 } more) c.Spill = more; // passt heute nicht mehr hinein
        if (kind == ContainerKind.Stove)
        {
            c.Memory[0] = LoadMemory(RoastA, RecipeA);
            c.Memory[1] = LoadMemory(RoastB, RecipeB);
            // Herde hatten früher mehr Felder (Backplätze): Was darin lag, fällt beim nächsten Takt heraus
            var spill = Slots.Skip(c.Slots.Length).Concat(Spill ?? []).Select(Load).Where(s => !s.IsEmpty).ToList();
            if (spill.Count > 0) c.Spill = spill;
        }
        // Vor Vintage-Treue 1 stand der Tiegel der Feuerstelle im Feld 3; jetzt steht er im Feld „Garen“
        if (kind == ContainerKind.Campfire && !c.Slots[ContainerRules.OldCrucibleSlot].IsEmpty)
        {
            var old = c.Slots[ContainerRules.OldCrucibleSlot];
            c.Slots[ContainerRules.OldCrucibleSlot] = ItemStack.Empty;
            if (c.Slots[ContainerRules.InputSlot].IsEmpty) c.Slots[ContainerRules.InputSlot] = old;
            else if (c.Slots[ContainerRules.OutputSlot].IsEmpty) c.Slots[ContainerRules.OutputSlot] = old;
        }
        return c;
    }
}

public sealed class SavedStorage
{
    public List<SavedPins> Pins { get; set; } = new();
    public Dictionary<ushort, double> LastStored { get; set; } = new();

    public sealed class SavedPins
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public ushort[] Items { get; set; } = [];
    }
}

/// <summary>Umbau Schritt 3: angefangene Schmiedestücke (Vorlage und Höhen), die Gegenstände tragen nur ihre Kennung.</summary>
public sealed class SavedSmithing
{
    public int Next { get; set; } = 1;
    public List<Piece> Pieces { get; set; } = new();

    public sealed class Piece
    {
        public int Id { get; set; }
        public int Recipe { get; set; }
        public byte[] Heights { get; set; } = [];

        /// <summary>Amboss-Umbau, Teil C: die Würfel gepackt (<see cref="AnvilWork.Pack"/>); fehlt in älteren Spielständen.</summary>
        public byte[]? Voxels { get; set; }

        /// <summary>Vierteldrehungen, um die Stück und Vorlage gedreht sind.</summary>
        public int Turns { get; set; }
    }
}

/// <summary>Werkstücke am Boden (Feuerstein klopfen, Ton formen): Ort, Art, Vorlage und Würfel als Bits.</summary>
public sealed class SavedWorkpieces
{
    public List<Piece> Pieces { get; set; } = new();

    public sealed class Piece
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Kind { get; set; }
        public int Recipe { get; set; }
        public byte[] Cells { get; set; } = [];
        public int? ClayVoxels { get; set; } // null: Stand von vor Vintage-Treue 1
    }
}

/// <summary>Ernte-Portale: Stellung und was auf ihren Feldern wuchs (gantries.json).</summary>
public sealed class SavedGantries
{
    public List<Gantry> Gantries { get; set; } = new();

    public sealed class Gantry
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public double Along { get; set; }
        public double Across { get; set; }
        public double Arm { get; set; }
        public int Dir { get; set; } = 1;
        public int Width { get; set; }
        /// <summary>Je Feld X, Y, Z der Pflanze und ihr Saatgut.</summary>
        public List<int[]> Crops { get; set; } = new();
    }
}

/// <summary>Zeitgeber je Block (Fackel brennt ab, Samen keimt, Setzling wächst, Gras wächst nach), fällig in Spielstunden.</summary>
/// <summary>Vintage-Treue 8, Teil 3: Kürbisranken und wachsende Kürbisse (pumpkins.json).</summary>
public sealed class SavedPumpkins
{
    public List<Vine> Vines { get; set; } = new();
    public List<Fruit> Fruits { get; set; } = new();

    public sealed class Vine
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int ParentX { get; set; }
        public int ParentY { get; set; }
        public int ParentZ { get; set; }
        public int Dir { get; set; }
        public int Steps { get; set; }
        public bool CanBloom { get; set; }
        public int Tries { get; set; }
        public double Next { get; set; }
    }

    public sealed class Fruit
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public double Next { get; set; }
    }
}

/// <summary>Freileitungen der Welt: je Draht acht Zahlen (Stelle und Kennung beider Enden).</summary>
public sealed class SavedWires
{
    public List<int[]> Wires { get; set; } = new();
}

public sealed class SavedBlockTimers
{
    public List<Timer> Timers { get; set; } = new();

    /// <summary>Flammen, die gerade brennen (GameServer.Blazes.cs).</summary>
    public List<Blaze> Blazes { get; set; } = new();

    public sealed class Timer
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public ushort Block { get; set; }
        public double Due { get; set; }
    }

    public sealed class Blaze
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public ushort Block { get; set; }
        public double Left { get; set; }
        public int Reach { get; set; }
    }
}

public sealed class WorldStorage
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _lock = new();

    public WorldStorage(string directory)
    {
        Directory = Path.GetFullPath(directory);
        System.IO.Directory.CreateDirectory(ChunkDir);
        System.IO.Directory.CreateDirectory(PlayerDir);
    }

    public string Directory { get; }
    private string ChunkDir => Path.Combine(Directory, "chunks");
    private string PlayerDir => Path.Combine(Directory, "players");
    private string InfoPath => Path.Combine(Directory, "world.json");
    private string ItemsPath => Path.Combine(Directory, "items.json");
    private string ContainersPath => Path.Combine(Directory, "containers.json");
    private string AnimalsPath => Path.Combine(Directory, "animals.json");
    private string SoilPath => Path.Combine(Directory, "farmland.json");
    private string BushPath => Path.Combine(Directory, "berrybushes.json");
    private string StoragePath => Path.Combine(Directory, "storage.json");
    private string SmithingPath => Path.Combine(Directory, "smithing.json");
    private string WorkpiecesPath => Path.Combine(Directory, "workpieces.json");
    private string BlockTimersPath => Path.Combine(Directory, "blocktimers.json");

    public static bool Exists(string directory) => File.Exists(Path.Combine(directory, "world.json"));

    public WorldInfo? LoadInfo()
    {
        if (!File.Exists(InfoPath)) return null;
        string text = File.ReadAllText(InfoPath);
        var info = JsonSerializer.Deserialize<WorldInfo>(text);
        // Welten von vor der Erdwärme bekommen keine: Unveränderte Chunks entstehen neu, und die sollen bleiben, wie sie waren
        using var doc = JsonDocument.Parse(text);
        if (info is not null && !(doc.RootElement.TryGetProperty(nameof(WorldInfo.Settings), out var settings) && settings.TryGetProperty(nameof(WorldSettings.GeologicActivity), out _)))
            info.Settings.GeologicActivity = 0;
        return info;
    }

    public void SaveInfo(WorldInfo info) => WriteAtomic(InfoPath, JsonSerializer.SerializeToUtf8Bytes(info, Json));

    public Chunk? LoadChunk(ChunkPos pos)
    {
        string path = ChunkPath(pos);
        byte[] data;
        lock (_lock)
        {
            if (!File.Exists(path)) return null;
            data = File.ReadAllBytes(path);
        }
        var c = Chunk.Deserialize(pos, data);
        c.Modified = true;
        return c;
    }

    public void SaveChunk(Chunk chunk)
    {
        var data = chunk.Serialize();
        lock (_lock) WriteAtomic(ChunkPath(chunk.Pos), data);
    }

    public PlayerData? LoadPlayer(string name)
    {
        string path = PlayerPath(name);
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize<PlayerData>(File.ReadAllText(path)); }
        catch (JsonException) { return null; }
    }

    public void SavePlayer(string name, PlayerData data) =>
        WriteAtomic(PlayerPath(name), JsonSerializer.SerializeToUtf8Bytes(data, Json));

    /// <summary>Liegende Gegenstände (Tiere und Monster werden nicht gespeichert, sie erscheinen neu).</summary>
    public List<SavedItem> LoadItems()
    {
        if (!File.Exists(ItemsPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedItem>>(File.ReadAllText(ItemsPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveItems(List<SavedItem> items) => WriteAtomic(ItemsPath, JsonSerializer.SerializeToUtf8Bytes(items));

    /// <summary>Inhalt von Feuerstellen, Brenngruben und Gefäßen.</summary>
    public List<SavedContainer> LoadContainers()
    {
        if (!File.Exists(ContainersPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedContainer>>(File.ReadAllText(ContainersPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveContainers(List<SavedContainer> list) => WriteAtomic(ContainersPath, JsonSerializer.SerializeToUtf8Bytes(list));

    private string ArmorPath => Path.Combine(Directory, "armor.json");

    /// <summary>Rüstungs-Baukasten: die zusammengebauten Stücke.</summary>
    public List<SavedBuild> LoadArmorBook()
    {
        if (!File.Exists(ArmorPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedBuild>>(File.ReadAllText(ArmorPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveArmorBook(List<SavedBuild> list) => WriteAtomic(ArmorPath, JsonSerializer.SerializeToUtf8Bytes(list));

    private string GunsPath => Path.Combine(Directory, "guns.json");

    /// <summary>Umbausystem: die Bauarten der Schusswaffen.</summary>
    public List<SavedGunBuild> LoadGuns()
    {
        if (!File.Exists(GunsPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedGunBuild>>(File.ReadAllText(GunsPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveGuns(List<SavedGunBuild> list) => WriteAtomic(GunsPath, JsonSerializer.SerializeToUtf8Bytes(list));

    /// <summary>Angefangene Schmiedestücke.</summary>
    public SavedSmithing LoadSmithing()
    {
        if (!File.Exists(SmithingPath)) return new();
        try { return JsonSerializer.Deserialize<SavedSmithing>(File.ReadAllText(SmithingPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveSmithing(SavedSmithing data) => WriteAtomic(SmithingPath, JsonSerializer.SerializeToUtf8Bytes(data));

    /// <summary>Werkstücke am Boden.</summary>
    public SavedWorkpieces LoadWorkpieces()
    {
        if (!File.Exists(WorkpiecesPath)) return new();
        try { return JsonSerializer.Deserialize<SavedWorkpieces>(File.ReadAllText(WorkpiecesPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveWorkpieces(SavedWorkpieces data) => WriteAtomic(WorkpiecesPath, JsonSerializer.SerializeToUtf8Bytes(data));

    public SavedBlockTimers LoadBlockTimers()
    {
        if (!File.Exists(BlockTimersPath)) return new();
        try { return JsonSerializer.Deserialize<SavedBlockTimers>(File.ReadAllText(BlockTimersPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveBlockTimers(SavedBlockTimers data) => WriteAtomic(BlockTimersPath, JsonSerializer.SerializeToUtf8Bytes(data));

    private string WiresPath => Path.Combine(Directory, "wires.json");

    public SavedWires LoadWires()
    {
        if (!File.Exists(WiresPath)) return new();
        try { return JsonSerializer.Deserialize<SavedWires>(File.ReadAllText(WiresPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveWires(SavedWires data) => WriteAtomic(WiresPath, JsonSerializer.SerializeToUtf8Bytes(data));

    private string ContentPath => Path.Combine(Directory, "content.json");

    /// <summary>Zustand der Inhaltspakete in der Welt, je Paket unter seinem Kurznamen (ContentPack.SaveWorld).</summary>
    public Dictionary<string, JsonElement> LoadContent()
    {
        if (!File.Exists(ContentPath)) return new();
        try { return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(ContentPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    /// <summary>Ohne Inhalt und ohne alte Datei schreibt es nichts.</summary>
    public void SaveContent(Dictionary<string, JsonElement> data)
    {
        if (data.Count > 0 || File.Exists(ContentPath)) WriteAtomic(ContentPath, JsonSerializer.SerializeToUtf8Bytes(data));
    }

    private string OrdersPath => Path.Combine(Directory, "orders.json");

    /// <summary>Denkendes Lager: Aufträge und Vorräte der Fertiger.</summary>
    public List<SavedOrder> LoadOrders()
    {
        if (!File.Exists(OrdersPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedOrder>>(File.ReadAllText(OrdersPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveOrders(List<SavedOrder> data) => WriteAtomic(OrdersPath, JsonSerializer.SerializeToUtf8Bytes(data));

    private string PumpkinsPath => Path.Combine(Directory, "pumpkins.json");

    public SavedPumpkins LoadPumpkins()
    {
        if (!File.Exists(PumpkinsPath)) return new();
        try { return JsonSerializer.Deserialize<SavedPumpkins>(File.ReadAllText(PumpkinsPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SavePumpkins(SavedPumpkins data) => WriteAtomic(PumpkinsPath, JsonSerializer.SerializeToUtf8Bytes(data));

    private string RoomsPath => Path.Combine(Directory, "rooms.json");

    /// <summary>Temperaturen der Räume: je Raum x, y, z, Grad und Spieltag.</summary>
    public List<double[]> LoadRooms()
    {
        if (!File.Exists(RoomsPath)) return [];
        try { return JsonSerializer.Deserialize<List<double[]>>(File.ReadAllText(RoomsPath)) ?? []; }
        catch (JsonException) { return []; }
    }

    public void SaveRooms(List<double[]> data) => WriteAtomic(RoomsPath, JsonSerializer.SerializeToUtf8Bytes(data));

    private string GantriesPath => Path.Combine(Directory, "gantries.json");

    public SavedGantries LoadGantries()
    {
        if (!File.Exists(GantriesPath)) return new();
        try { return JsonSerializer.Deserialize<SavedGantries>(File.ReadAllText(GantriesPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveGantries(SavedGantries data) => WriteAtomic(GantriesPath, JsonSerializer.SerializeToUtf8Bytes(data));

    private string DrillsPath => Path.Combine(Directory, "drills.json");

    /// <summary>Handbohrer und mitgenommene Bohrkerne.</summary>
    public SavedDrills LoadDrills()
    {
        if (!File.Exists(DrillsPath)) return new();
        try { return JsonSerializer.Deserialize<SavedDrills>(File.ReadAllText(DrillsPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveDrills(SavedDrills data) => WriteAtomic(DrillsPath, JsonSerializer.SerializeToUtf8Bytes(data));

    private string FishStockPath => Path.Combine(Directory, "fish_stock.json");

    /// <summary>Fischbestand der Gegenden, in denen gefischt wurde.</summary>
    public List<SavedFishStock> LoadFishStock()
    {
        if (!File.Exists(FishStockPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedFishStock>>(File.ReadAllText(FishStockPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveFishStock(List<SavedFishStock> list) => WriteAtomic(FishStockPath, JsonSerializer.SerializeToUtf8Bytes(list));

    private string MyceliaPath => Path.Combine(Directory, "mycelia.json");

    /// <summary>Stellen mit Myzel, die nicht mehr sind wie zu Beginn der Welt (<c>GameServer.Mushrooms.cs</c>).</summary>
    public List<SavedMycelium> LoadMycelia()
    {
        if (!File.Exists(MyceliaPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedMycelium>>(File.ReadAllText(MyceliaPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveMycelia(List<SavedMycelium> list) => WriteAtomic(MyceliaPath, JsonSerializer.SerializeToUtf8Bytes(list));

    private string FarDir => Path.Combine(Directory, "far");

    /// <summary>
    /// Was von Bauten in der Ferne zu sehen ist (<see cref="FarBuilt"/>), je Gegend eine Datei. Fehlt der Ordner (Spielstände vor dem Fernland) oder eine Datei
    /// darin, füllt sie sich wieder, wo Spieler vorbeikommen.
    /// </summary>
    public List<(int X, int Z)> FarRegions()
    {
        var found = new List<(int, int)>();
        if (!System.IO.Directory.Exists(FarDir)) return found;
        foreach (string file in System.IO.Directory.GetFiles(FarDir, "*.far"))
            if (Path.GetFileNameWithoutExtension(file).Split('.') is [var a, var b] && int.TryParse(a, out int x) && int.TryParse(b, out int z)) found.Add((x, z));
        return found;
    }

    public byte[] LoadFar(int x, int z) => File.ReadAllBytes(FarPath(x, z));

    public void SaveFar(int x, int z, byte[] data)
    {
        System.IO.Directory.CreateDirectory(FarDir);
        WriteAtomic(FarPath(x, z), data);
    }

    private string FarPath(int x, int z) => Path.Combine(FarDir, $"{x}.{z}.far");

    /// <summary>Zahme Tiere (wilde erscheinen immer neu).</summary>
    public List<SavedAnimal> LoadAnimals()
    {
        if (!File.Exists(AnimalsPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedAnimal>>(File.ReadAllText(AnimalsPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveAnimals(List<SavedAnimal> list) => WriteAtomic(AnimalsPath, JsonSerializer.SerializeToUtf8Bytes(list));

    /// <summary>Nährstoffe der Äcker.</summary>
    public List<SavedSoil> LoadSoil()
    {
        if (!File.Exists(SoilPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedSoil>>(File.ReadAllText(SoilPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveSoil(List<SavedSoil> list) => WriteAtomic(SoilPath, JsonSerializer.SerializeToUtf8Bytes(list));

    /// <summary>Beerensträucher, an denen jemand etwas getan hat.</summary>
    public List<SavedBush> LoadBushes()
    {
        if (!File.Exists(BushPath)) return new();
        try { return JsonSerializer.Deserialize<List<SavedBush>>(File.ReadAllText(BushPath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveBushes(List<SavedBush> list) => WriteAtomic(BushPath, JsonSerializer.SerializeToUtf8Bytes(list));

    /// <summary>Lager: angeheftete Sorten je Lagerbrett und wann jede Sorte zuletzt eingelagert wurde.</summary>
    public SavedStorage LoadStorage()
    {
        if (!File.Exists(StoragePath)) return new();
        try { return JsonSerializer.Deserialize<SavedStorage>(File.ReadAllText(StoragePath)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void SaveStorage(SavedStorage s) => WriteAtomic(StoragePath, JsonSerializer.SerializeToUtf8Bytes(s));

    public int SavedChunkCount => System.IO.Directory.GetFiles(ChunkDir, "*.chunk").Length;

    private string ChunkPath(ChunkPos p) => Path.Combine(ChunkDir, $"{p.X}.{p.Y}.{p.Z}.chunk");

    private string PlayerPath(string name) => Path.Combine(PlayerDir, name.ToLowerInvariant() + ".json");

    /// <summary>Erst in eine Hilfsdatei schreiben, dann umbenennen: Ein Absturz hinterlässt nie eine halbe Datei.</summary>
    private static void WriteAtomic(string path, byte[] data)
    {
        string tmp = path + ".tmp";
        File.WriteAllBytes(tmp, data);
        File.Move(tmp, path, overwrite: true);
    }
}
