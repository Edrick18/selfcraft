using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Gruppe „Ausrüstung“ am laufenden Server: Anna und auf Wunsch Bernd auf einem Steinboden, dazu eine Batterie als Quelle.</summary>
public static partial class OutfitTests
{
    private const double LookEast = -System.Math.PI / 2;

    private sealed class Game : IDisposable
    {
        public readonly string Dir;
        public readonly GameServer Server;
        public readonly GameClient A;
        public readonly GameClient? B;
        public readonly BlockPos Feet;
        public readonly List<ClientEvent> EventsA = [], EventsB = [];
        private readonly bool _keep;

        public Game(bool second = false, string? dir = null, bool keep = false)
        {
            (Dir, _keep) = (dir ?? MechanicsTests.TempDir(), keep);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            Server.NoShotBreakForTest = true;
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            if (second) B = GameClient.Connect("127.0.0.1", Server.Port, "Bernd", TimeSpan.FromSeconds(10));
            Feet = A.StartPosition.ToBlockPos();
            Until(() => A.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            if (dir is not null) return; // eine geladene Welt steht schon
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = -6; dx <= 15; dx++)
            {
                bool wall = dz is -6 or 6 || dx is -6 or 15; // damit kein Tier davonläuft
                blocks.Add((Feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), wall && dy < 2 ? BlockIds.Stone : BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Until(() => A.World.GetBlock(Feet.Offset(14, 0, 5)) == BlockIds.Air && A.World.GetBlock(Feet.Offset(0, -1, 0)) == BlockIds.Stone, "Boden steht");
            Server.AirTemperatureForTest = 15;
        }

        public void Pump()
        {
            A.Poll(EventsA.Add);
            B?.Poll(EventsB.Add);
        }

        public void Until(Func<bool> condition, string what, int ms = 20000) => Assert.Eventually(condition, Pump, what, ms);

        /// <summary>So viele Servertakte lang nur zusehen.</summary>
        public void Ticks(int count, Action? look = null)
        {
            long end = Server.TickForTest + count;
            Until(() => { look?.Invoke(); return Server.TickForTest >= end; }, $"{count} Takte", 60000);
        }

        public Vec3d At(double dx, double dz) => new(Feet.X + 0.5 + dx, Feet.Y, Feet.Z + 0.5 + dz);

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Until(() => blocks.All(b => A.World.GetBlock(b.Pos) == b.Id), "Blöcke stehen");
        }

        public void Hold(ItemStack stack, int slot = 0)
        {
            Server.SetSlotForTest("Anna", slot, stack);
            Until(() => Assert.Placed(A.Inventory[slot], stack), "im Feld");
            if (slot == 0) A.SelectSlot(0);
        }

        /// <summary>Ein Bett an <paramref name="foot"/>, das Kopfteil nördlich davon.</summary>
        public (BlockPos Foot, BlockPos Head) Bed(BlockPos foot, ushort first)
        {
            ushort id = Facings.Make(first, 0);
            var head = Sleeping.Partner(foot, id)!.Value;
            Set((foot, id), (head.Pos, head.Id));
            return (foot, head.Pos);
        }

        public void Battery(BlockPos at)
        {
            Set((at, BlockIds.Battery));
            Server.SetBatteryForTest(at, 0.9);
        }

        public ushort Block(BlockPos p) => A.World.GetBlock(p);

        public void Dispose()
        {
            A.Dispose();
            B?.Dispose();
            Server.Dispose();
            if (_keep) return;
            try { Directory.Delete(Dir, true); } catch (IOException) { }
        }
    }

    // ---------------- Erzscanner ----------------

    [Test]
    public static void APingCostsChargeAndOnlyTheOneWhoAsksSeesTheDots()
    {
        using var g = new Game(second: true);
        g.Server.SetBlocks((g.Feet.Offset(7, 1, 0), BlockIds.CopperOre), (g.Feet.Offset(-4, 1, 0), BlockIds.CoalOre));
        g.Until(() => g.Block(g.Feet.Offset(7, 1, 0)) == BlockIds.CopperOre, "Erz steht");
        g.A.Scan(LookEast, 0);
        g.Ticks(10);
        Assert.True(!g.EventsA.OfType<ClientEvent.OreScanned>().Any(), "ohne Scanner in der Hand kein Ping");

        g.Hold(new ItemStack(ItemIds.OreScanner, 1));
        g.EventsA.Clear();
        g.A.Scan(LookEast, 0);
        g.Until(() => g.EventsA.OfType<ClientEvent.OreScanned>().Any(), "die Punkte kommen");
        var dot = g.A.OreDots.Single(d => d.Kind == 0);
        Assert.True(dot is { Sector: 6, Ring: 3 }, $"Kupfer im Osten, sechs bis acht Blöcke weit: {dot}");
        Assert.True(g.A.OreDots.All(d => d.Kind != OreScan.Coal), "die Kohle im Rücken bleibt dunkel");
        g.Until(() => g.A.Inventory[0].Data == 1, "ein Ping Ladung verbraucht");
        g.Until(() => g.EventsB.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.ScanPing), "Bernd hört den Ping");
        Assert.True(g.B!.OreDots.Length == 0 && !g.EventsB.OfType<ClientEvent.OreScanned>().Any(), "sieht aber nichts davon");

        g.A.Scan(LookEast, 0);
        g.Ticks(5);
        Assert.Equal(1, g.A.Inventory[0].Data, "zwischen zwei Pings liegt eine Pause");
        g.Hold(new ItemStack(ItemIds.OreScanner, 1, Outfit.ScannerCharge - 1));
        g.EventsA.Clear();
        g.Ticks((int)(Outfit.ScanPause * GameServer.TicksPerSecond) + 5);
        g.A.Scan(LookEast, 0);
        g.Ticks(10);
        Assert.True(!g.EventsA.OfType<ClientEvent.OreScanned>().Any() && g.A.Inventory[0] is { Id: ItemIds.OreScanner, Data: Outfit.ScannerCharge - 1 }, "leer: kein Ping, und er geht nicht kaputt");
    }

    [Test]
    public static void TheChargerFillsEveryDeviceOfTheGroup()
    {
        using var g = new Game();
        var charger = g.Feet.Offset(2, 0, 0);
        g.Set((charger, BlockIds.Charger));
        g.Battery(g.Feet.Offset(3, 0, 0));
        foreach (ushort id in OutfitItems.Ids.Where(OutfitItems.IsPowered))
        {
            Assert.True(ElectricItems.IsPowered(id) && ElectricItems.FullCharge(id) > 0 && ItemRegistry.Get(id).MaxStack == 1, $"{ItemRegistry.Get(id).Name}: hat einen Akku");
            int used = System.Math.Min(20, ElectricItems.FullCharge(id));
            g.Server.PutInContainerForTest(charger, 0, new ItemStack(id, 1, used));
            g.Until(() => g.Server.ContainerSlotsForTest(charger)[0] is { Data: 0 } s && s.Id == id, $"{ItemRegistry.Get(id).Name}: lädt voll");
        }
        Assert.Equal(4, OutfitItems.Ids.Count(OutfitItems.IsPowered), "Scanner, Stirnlampe, Harpune, Gewehr");
    }

    // ---------------- Stirnlampe ----------------

    [Test]
    public static void TheHeadlampHasItsOwnPlaceAndTwoWaysToSwitch()
    {
        string dir;
        using (var g = new Game(second: true, keep: true)) dir = Wear(g);
        // nach dem Laden sitzt sie noch auf, brennt noch und hat dieselbe Ladung
        using var again = new Game(dir: dir);
        again.Until(() => Outfit.LampOn(again.A.Armor[Outfit.HeadlampSlot]) && again.A.Armor[Outfit.HeadlampSlot].Data >= 300, "geladen: sie leuchtet weiter");
        Assert.Equal(ItemIds.FurHat, again.A.Armor[ArmorRules.ClothingFirst].Id, "und die Mütze ist auch da");

        static string Wear(Game g)
        {
            g.Server.ClearInventoryForTest("Anna");
            g.Hold(new ItemStack(ItemIds.Headlamp, 1, 300));
            g.Hold(new ItemStack(ItemIds.FurHat, 1), 1);
            g.A.ClickSlot(SlotArea.Inventory, 0, 2);
            g.A.ClickSlot(SlotArea.Inventory, 1, 2);
            g.Until(() => g.A.Armor[Outfit.HeadlampSlot].Id == ItemIds.Headlamp && g.A.Armor[ArmorRules.ClothingFirst].Id == ItemIds.FurHat, "Lampe und Mütze zugleich");
            Assert.Equal(0, Outfit.HeadLight(g.A.Armor), "aufgesetzt ist sie noch aus");
            Assert.True(g.A.Armor.Count(s => !s.IsEmpty) == 2, "jedes in seinem Feld");

            g.A.ToggleHeadlamp();
            g.Until(() => Outfit.HeadLight(g.A.Armor) == Outfit.HeadlampLight, "F: sie brennt");
            Assert.True(Outfit.HeadlampLight >= Lamps.Kinds.Max(k => k.Light), "mindestens so hell wie jede Laterne in der Hand");
            // Bernd sieht, dass sie leuchtet
            bool BerndSees(ushort id) => g.EventsB.OfType<ClientEvent.PlayerWorn>().LastOrDefault(e => e.Id == g.A.PlayerId) is { } w && w.Worn.Length > Outfit.HeadlampSlot && w.Worn[Outfit.HeadlampSlot] == id;
            g.Until(() => BerndSees(ItemIds.HeadlampLit), "Bernd sieht sie leuchten");
            g.A.ToggleHeadlamp();
            g.Until(() => Outfit.HeadLight(g.A.Armor) == 0 && BerndSees(ItemIds.Headlamp), "noch einmal F: aus, auch für Bernd");

            g.A.ClickSlot(SlotArea.Armor, Outfit.HeadlampSlot, 1);
            g.Until(() => Outfit.HeadLight(g.A.Armor) > 0, "Rechtsklick auf das Feld schaltet sie auch");
            Assert.True(g.A.Armor[Outfit.HeadlampSlot].Id == ItemIds.Headlamp, "und nimmt sie nicht heraus");
            g.Ticks(30);
            return g.Dir;
        }
    }

    [Test]
    public static void TheHeadlampRunsDownAndGoesOut()
    {
        using var g = new Game();
        g.Server.SetHeadlampForTest("Anna", new ItemStack(ItemIds.Headlamp, 1, 100));
        g.Ticks(50);
        Assert.Equal(100, g.Server.HeadlampForTest("Anna").Data, "ausgeschaltet verbraucht sie nichts");
        g.Server.SetHeadlampForTest("Anna", Outfit.SwitchLamp(new ItemStack(ItemIds.Headlamp, 1, 100), true));
        g.Ticks(5 * GameServer.TicksPerSecond);
        int used = g.Server.HeadlampForTest("Anna").Data - 100;
        Assert.True(used is >= 4 and <= 7, $"fünf Sekunden Licht kosten fünf Ladung ({used})");
        g.Server.SetHeadlampForTest("Anna", Outfit.SwitchLamp(new ItemStack(ItemIds.Headlamp, 1, Outfit.HeadlampCharge - 3), true));
        g.Until(() => g.A.Armor[Outfit.HeadlampSlot] is { Id: ItemIds.Headlamp } lamp && ElectricItems.IsEmpty(lamp) && !Outfit.LampOn(lamp), "leer: aus");
        g.A.ToggleHeadlamp();
        g.Ticks(10);
        Assert.Equal(0, Outfit.HeadLight(g.A.Armor), "leer lässt sie sich nicht einschalten");
        Assert.True(Outfit.SwitchLamp(new ItemStack(BlockIds.Torch, 1), true) == new ItemStack(BlockIds.Torch, 1), "andere Dinge haben keinen Schalter");
    }

    // ---------------- Betten ----------------

    [Test]
    public static void TheHeatedBedLetsAFrozenSleeperRest()
    {
        using var g = new Game();
        var (foot, head) = g.Bed(g.Feet.Offset(2, 0, 0), BlockIds.HeatBed);
        g.Server.AirTemperatureForTest = -25;
        g.Server.SetTimeOfDayForTest(23);
        g.Until(() => g.A.Calendar.HourOfDay is > 22 or < 1, "Nacht");
        g.Server.SetBodyTemperatureForTest("Anna", (float)Vitals.FreezingBodyTemperature);
        g.A.UseBlock(foot);
        g.Ticks(10);
        Assert.True(!g.Server.IsSleepingForTest("Anna"), "ohne Strom ist es zu kalt zum Einschlafen");
        Assert.True(!Modern.IsOn(g.Block(foot)), "die Decke ist kalt");

        g.Battery(head.Offset(1, 0, 0)); // der Strom kommt am Kopfteil an und heizt das ganze Bett
        g.Until(() => Outfit.Heats(g.Block(foot)) && Outfit.Heats(g.Block(head)), "beide Teile heizen");
        g.Ticks(80, () => Assert.True(Outfit.Heats(g.Block(foot)) && Outfit.Heats(g.Block(head)), "und zwar ohne Unterbrechung"));
        g.Server.SetBodyTemperatureForTest("Anna", (float)Vitals.FreezingBodyTemperature);
        g.A.UseBlock(foot);
        g.Until(() => g.Server.IsSleepingForTest("Anna"), "geheizt schläft sie ein");
        g.Until(() => g.A.Stats is { } st && st.BodyTemperature > Vitals.FreezingBodyTemperature + 1 || !g.Server.IsSleepingForTest("Anna"), "sie wird warm");
        Assert.True(g.Server.IsSleepingForTest("Anna"), "und schläft dabei weiter");

        g.A.WakeUp();
        g.Until(() => !g.Server.IsSleepingForTest("Anna"), "steht auf");
        g.Server.SetTimeOfDayForTest(12);
        g.Until(() => !Outfit.Heats(g.Block(foot)) && !Outfit.Heats(g.Block(head)), "am Tag ist die Decke aus");
    }

    [Test]
    public static void TheAdjustableBedLiesFlatAtNightAndRingsAtDawn()
    {
        using var g = new Game(second: true);
        var (foot, head) = g.Bed(g.Feet.Offset(2, 0, 0), BlockIds.ComfortBed);
        var other = g.Bed(g.Feet.Offset(6, 0, 0), Sleeping.ByKey("spring_bed").First);
        g.Server.SetTimeOfDayForTest(12);
        g.Ticks(20);
        Assert.True(!Outfit.IsRaised(g.Block(foot)), "ohne Strom rührt sich nichts");
        g.Battery(foot.Offset(0, 0, 1));
        g.Until(() => Outfit.IsRaised(g.Block(foot)) && Outfit.IsRaised(g.Block(head)) && !Modern.IsOn(g.Block(foot)), "am Tag steht die Lehne, das Licht ist aus");
        Assert.True(!g.EventsA.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.AlarmBell), "der Wecker klingelt nicht, wenn niemand schläft");
        g.Server.SetTimeOfDayForTest(23);
        g.Until(() => Modern.IsOn(g.Block(head)) && !Outfit.IsRaised(g.Block(head)) && !Outfit.IsRaised(g.Block(foot)), "nachts liegt es flach, die Leselampe brennt");
        Assert.Equal(Outfit.BedLight, BlockRegistry.Get(g.Block(head)).LightEmission, "Licht am Kopfende");
        Assert.Equal((byte)0, BlockRegistry.Get(g.Block(foot)).LightEmission, "nicht am Fußende");

        g.A.UseBlock(foot);
        g.B!.SendMove(g.At(6, 1), 0, 0);
        g.Server.SetTirednessForTest("Anna", 12); // so müde schliefen sie von selbst bis weit in den Morgen
        g.Server.SetTirednessForTest("Bernd", 12);
        g.B.UseBlock(other.Foot);
        g.Until(() => g.Server.IsSleepingForTest("Anna") && g.Server.IsSleepingForTest("Bernd"), "beide schlafen");
        double daylight = 0;
        g.Until(() =>
        {
            if (g.Server.IsSleepingForTest("Anna") || g.Server.IsSleepingForTest("Bernd")) return false;
            daylight = g.A.Calendar.Daylight;
            return true;
        }, "der Wecker weckt beide", 90000);
        // die Meldung an Bernd kann eine Abfrage später da sein als das Aufwachen
        g.Until(() => g.EventsA.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.AlarmBell) && g.EventsB.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.AlarmBell), "beide hören ihn");
        Assert.True(daylight < 0.8 && g.Server.TirednessForTest("Anna") > 0 && g.Server.TirednessForTest("Bernd") > 0,
            $"es ist erst Dämmerung ({daylight:0.00}), ausgeschlafen ist noch keiner");
        g.Until(() => Outfit.IsRaised(g.Block(head)), "die Lehne fährt hoch");

        // dasselbe Kabel am Kopfende statt am Fußende: Das Bett bleibt an, bis der Strom weg ist
        g.Set((foot.Offset(0, 0, 1), BlockIds.Air), (head.Offset(0, 0, -2), BlockIds.Battery), (head.Offset(0, 0, -1), Cables.Make(Cables.Kinds[0], 3)));
        g.Server.SetBatteryForTest(head.Offset(0, 0, -2), 0.9);
        g.Ticks(50);
        g.Ticks(80, () => Assert.True(Outfit.IsRaised(g.Block(foot)) && Outfit.IsRaised(g.Block(head)), "Strom am Kopfende hält die Lehne oben"));
        g.Set((head.Offset(0, 0, -1), BlockIds.Air));
        g.Until(() => !Outfit.IsRaised(g.Block(foot)) && !Outfit.IsRaised(g.Block(head)), "ohne Strom liegt es wieder flach");
    }

    // ---------------- Jagd ----------------

    /// <summary>Laden: Taste halten, bis es ganz gespannt ist, dann loslassen.</summary>
    private static void Load(Game g)
    {
        var gun = Hunting.LauncherOf(g.A.Inventory[0].Id)!;
        g.A.Shoot(false, LookEast, 0);
        g.Ticks((int)(gun.Draw * GameServer.TicksPerSecond) + 6);
        g.A.Shoot(true, LookEast, 0);
        g.Until(() => Hunting.Loaded(g.A.Inventory[0]).Count > 0, "geladen");
        g.Ticks(20);
    }

    private static void Click(Game g, double yaw, double pitch)
    {
        g.A.Shoot(false, yaw, pitch);
        g.A.Shoot(true, yaw, pitch);
    }

    /// <summary>Senkt den Schuss so, dass er in dieser Entfernung in Bauchhöhe ankommt.</summary>
    private static double Aim(double distance, double height) => System.Math.Atan2(height - 1.5, distance);

    [Test]
    public static void TheHarpoonBringsThePreyAndAlwaysComesBack()
    {
        using var g = new Game();
        g.Server.ClearInventoryForTest("Anna");
        g.Hold(new ItemStack(ItemIds.AirHarpoon, 1));
        g.Hold(new ItemStack(ItemIds.Harpoon, 1), 5);
        // daneben: Sie kommt an der Leine zurück
        Load(g);
        Click(g, LookEast, 0.25);
        g.Until(() => g.A.Inventory.CountOf(ItemIds.Harpoon) == 0 || g.A.Entities.Values.Any(e => e.Kind == EntityKind.Projectile), "sie fliegt");
        g.Until(() => g.A.Entities.Values.Any(e => e.Kind == EntityKind.Projectile && e.Mark == EntityMark.Line && e.MarkPlayer == g.A.PlayerId), "an der Leine");
        g.Until(() => g.A.Inventory.CountOf(ItemIds.Harpoon) == 1, "Fehlschuss: sie kommt zurück");
        Assert.Equal(Outfit.HarpoonShotCharge, g.A.Inventory[0].Data, "ein Schuss kostet Ladung");

        int sheep = g.Server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Male, g.At(9, 0), generation: 5); // zahm: Ein wildes liefe weg, ehe die Harpune da ist
        g.Until(() => g.A.Entities.ContainsKey(sheep), "Schaf");
        Load(g);
        g.Server.MoveAnimalForTest(sheep, g.At(9, 0));
        Click(g, LookEast, Aim(9, 0.7));
        g.Until(() => g.Server.HookedForTest().Length == 1, "getroffen, es hängt an der Leine");
        g.Until(() => g.EventsA.OfType<ClientEvent.SoundPlayed>().Any(s => s.Sound == Sound.SnareSnap && (s.Position - g.At(9, 0)).Length < 6), "die Leine schnappt zu");
        g.Until(() => g.Server.HookedForTest() is [{ } hooked] && (hooked.Position - g.At(0, 0)).Length < 5 || g.Server.HookedForTest().Length == 0, "die Winde zieht");
        g.Until(() => g.Server.HookedForTest().Length == 0 && g.A.Inventory.CountOf(ItemIds.Harpoon) == 1, "die Beute ist da, die Harpune zurück");
        Assert.True(g.Server.CreaturesNearForTest(g.At(0, 0), Outfit.ReelUntil + 1.5).Any(c => c.Kind is EntityKind.Sheep or EntityKind.Carcass), "das Schaf liegt oder steht vor ihr");

        // leerer Akku: kein Schuss, ein kurzer Satz
        g.Hold(new ItemStack(ItemIds.AirHarpoon, 1, Outfit.HarpoonCharge - 2));
        g.EventsA.Clear();
        g.A.Shoot(false, LookEast, 0);
        g.Until(() => g.EventsA.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains("Akku leer")), "sie sagt, dass sie leer ist");
        Assert.True(g.Server.HookedForTest().Length == 0 && g.A.Inventory.CountOf(ItemIds.Harpoon) == 1, "und schießt nicht");
    }

    [Test]
    public static void ADartPutsAnAnimalToSleepAndTheRopeLeadsIt()
    {
        using var g = new Game();
        g.Server.ClearInventoryForTest("Anna");
        g.Hold(new ItemStack(ItemIds.DartRifle, 1));
        g.Hold(new ItemStack(ItemIds.SleepDart, 6), 5);
        // Ein wildes Schaf liefe aus der Schusslinie: Es steht zwischen drei Wänden, offen ist nur die Seite zu Anna
        g.Set([.. from side in new[] { (X: 6, Z: 1), (X: 6, Z: -1), (X: 7, Z: 0) } from y in new[] { 0, 1 } select (g.Feet.Offset(side.X, y, side.Z), BlockIds.Stone)]);
        int sheep = g.Server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Male, g.At(6, 0));
        g.Until(() => g.A.Entities.ContainsKey(sheep), "Schaf");
        float full = g.Server.CreatureStateForTest(sheep)!.Value.Health;
        Load(g);
        Assert.Equal(3, Hunting.Loaded(g.A.Inventory[0]).Count, "drei Pfeile im Magazin");
        g.Server.MoveAnimalForTest(sheep, g.At(6, 0));
        Click(g, LookEast, Aim(6, 0.7));
        g.Until(() => g.Server.CreatureStateForTest(sheep) is { Sleep: > 0 }, "es schläft ein");
        var state = g.Server.CreatureStateForTest(sheep)!.Value;
        Assert.True(state.Health > full - 1 && state.Sleep > Outfit.SleepSeconds * 0.4, $"lebt noch ({state.Health} von {full}) und schläft lange ({state.Sleep:0} s)");
        g.Until(() => g.A.Entities[sheep].Mark == EntityMark.Asleep, "das Spiel weiß es");
        g.Ticks(20); // es rutscht aus dem Lauf noch ein Stück
        state = g.Server.CreatureStateForTest(sheep)!.Value;
        g.Ticks(20);
        Assert.True((g.Server.CreatureStateForTest(sheep)!.Value.Position - state.Position).Length < 0.05, "es läuft nicht mehr herum");

        // ans Seil und mit
        g.A.SendMove(state.Position + new Vec3d(-1.5, 0, 0), (float)LookEast, 0);
        g.Ticks(4);
        g.A.UseEntity(sheep);
        g.Until(() => g.Server.CreatureStateForTest(sheep) is { Rope: { } by, Tame: true } && by == g.A.PlayerId, "am Seil");
        g.Until(() => g.A.Entities[sheep] is { Mark: EntityMark.Rope } e && e.MarkPlayer == g.A.PlayerId, "auch im Spiel");
        for (double x = state.Position.X - g.At(0, 0).X - 1.5; x > -3; x -= 0.25)
        {
            g.A.SendMove(new Vec3d(g.At(x, 0).X, g.Feet.Y, state.Position.Z), (float)LookEast, 0);
            g.Ticks(2);
        }
        g.Until(() => (g.Server.CreatureStateForTest(sheep)!.Value.Position - g.Server.PositionForTest("Anna")!.Value).Length < Outfit.DragRope + 0.6, "es folgt am Seil");
        g.A.UseEntity(sheep);
        g.Until(() => g.Server.CreatureStateForTest(sheep) is { Rope: null, Sleep: > 0 }, "wieder los, schläft weiter");
        g.Server.PutToSleepForTest(sheep, 0.2);
        g.Until(() => g.Server.CreatureStateForTest(sheep) is { Sleep: <= 0 } && g.A.Entities[sheep].Mark == EntityMark.None, "es wacht auf");
    }

    [Test]
    public static void MonstersDoNotFallAsleep()
    {
        using var g = new Game();
        g.Server.ClearInventoryForTest("Anna");
        g.Server.SetTimeOfDayForTest(12);
        g.Hold(new ItemStack(ItemIds.DartRifle, 1));
        g.Hold(new ItemStack(ItemIds.SleepDart, 6), 5);
        int crawler = g.Server.SpawnWildForTest(EntityKind.Mudwalker, g.At(5, 0));
        g.Until(() => g.A.Entities.ContainsKey(crawler), "Monster");
        Load(g);
        float before = g.Server.CreatureStateForTest(crawler)!.Value.Health;
        for (int i = 0; i < 3 && g.Server.CreatureStateForTest(crawler) is { } m && m.Health >= before; i++)
        {
            var way = m.Position + new Vec3d(0, 1, 0) - (g.Server.PositionForTest("Anna")!.Value + new Vec3d(0, 1.5, 0));
            double yaw = System.Math.Atan2(-way.X, -way.Z), pitch = System.Math.Atan2(way.Y, System.Math.Sqrt(way.X * way.X + way.Z * way.Z));
            g.Ticks(18);
            Click(g, yaw, pitch);
            g.Ticks(10);
        }
        g.Ticks((int)(Outfit.DrowsySeconds * 2 * GameServer.TicksPerSecond));
        Assert.True(g.Server.CreatureStateForTest(crawler) is not { Sleep: > 0 }, "es schläft nicht");
    }

    // ---------------- Heilmittel ----------------

    [Test]
    public static void TheGelPadCoolsInTheFridgeAndSpoilsOutside()
    {
        using var g = new Game();
        var warm = g.Feet.Offset(2, 0, 2);
        var cold = g.Feet.Offset(5, 0, 2);
        g.Set((warm, BlockIds.Fridge), (cold, BlockIds.Fridge));
        g.Battery(cold.Offset(1, 0, 0));
        g.Server.SetTimeOfDayForTest(8);
        g.Server.PutInContainerForTest(warm, 0, new ItemStack(ItemIds.GelPad, 2));
        g.Server.PutInContainerForTest(cold, 0, new ItemStack(ItemIds.GelPad, 2));
        g.Ticks(70); // Kühlschrank läuft an, die Uhr des Verderbens hat gestellt
        Assert.Equal(ItemIds.GelPad, g.Server.ContainerSlotsForTest(cold)[0].Id, "so schnell geht es nicht");
        g.Server.SetTimeOfDayForTest(8 + Outfit.GelHours + 1);
        g.Until(() => g.Server.ContainerSlotsForTest(cold)[0] is { Id: ItemIds.CoolPad, Count: 2 }, "durchgekühlt");
        Assert.Equal(ItemIds.GelPad, g.Server.ContainerSlotsForTest(warm)[0].Id, "ohne Strom nicht");
        Assert.True(Farming.IsPerishable(ItemIds.CoolPad) && !Farming.IsPerishable(ItemIds.SprayBandage), "die Kompresse verdirbt, die Dose nie");
        Assert.True(ItemRegistry.Get(ItemIds.GelPad).Heal is null && HealingOthers.CanTreat(ItemIds.CoolPad), "warm heilt sie nicht; kalt auch andere");
    }

    [Test]
    public static void TheSprayHelpsEveryoneNearby()
    {
        using var g = new Game(second: true);
        g.Server.ClearInventoryForTest("Anna");
        g.B!.SendMove(g.At(2, 0), 0, 0);
        g.Until(() => g.Server.PositionForTest("Bernd") is { } p && (p - g.At(2, 0)).Length < 0.1, "Bernd steht zwei Blöcke weg");
        g.Hold(new ItemStack(ItemIds.SprayBandage, 1));
        g.Server.SetHealthForTest("Anna", 4);
        g.Server.SetHealthForTest("Bernd", 4);
        g.Until(() => g.A.Stats is { Health: < 5 } && g.B.Stats is { Health: < 5 }, "beide verletzt");
        g.A.Eat();
        g.Until(() => g.A.Stats is { Health: > 10 } && g.B.Stats is { Health: > 10 }, "der Nebel hilft beiden");
        g.Until(() => g.A.Inventory[0] is { Id: ItemIds.SprayBandage, Data: 1 }, "eine von sechs Anwendungen");

        // zu weit weg
        g.B.SendMove(g.At(8, 0), 0, 0);
        g.Until(() => g.Server.PositionForTest("Bernd") is { } p && (p - g.At(8, 0)).Length < 0.1, "Bernd steht weit weg");
        g.Ticks(8 * GameServer.TicksPerSecond / 2);
        g.Server.SetHealthForTest("Bernd", 3);
        g.Until(() => g.B.Stats is { Health: < 4 }, "Bernd verletzt sich wieder");
        g.Server.SetHealthForTest("Anna", 3);
        g.Until(() => g.A.Stats is { Health: < 4 }, "Anna auch");
        g.A.Eat();
        g.Until(() => g.A.Inventory[0].Data == 2 && g.A.Stats is { Health: > 9 }, "sie sprüht noch einmal");
        g.Ticks(5);
        Assert.True(g.B.Stats!.Health < 9, $"Bernd steht zu weit weg ({g.B.Stats.Health:0.0})");
    }

    // ---------------- Nachrichten, Formen, Lexikon ----------------

    [Test]
    public static void MessagesGoThereAndBack()
    {
        foreach (IMessage m in new IMessage[]
                 {
                     new ScanMsg(1.25f, -0.5f), new HeadlampMsg(), new OreScanMsg([]), new OreScanMsg([new OreDot(6, 23, 7, 4), new OreDot(0, 0, 0, 1)]),
                     new EntityMarkMsg(77, EntityMark.Rope, 3),
                 })
            Assert.Equal(m, Protocol.Decode(Protocol.Encode(m).AsSpan(4)), m.GetType().Name);
        Assert.True((byte)MessageType.Scan == 45 && (byte)MessageType.Headlamp == 46 && (byte)MessageType.OreScan == 154 && (byte)MessageType.EntityMark == 155, "die zugeteilten Nummern");
    }

    [Test]
    public static void EveryPieceHasItsOwnBodyAndEveryUsedTileIsPainted()
    {
        var used = new HashSet<int>();
        foreach (var kind in Outfit.Kinds)
            for (int n = 0; n < kind.States; n++)
                Assert.True(Models.Block((ushort)(kind.First + n)) is { Count: >= 8 }, $"{kind.Name} {n}: eigene Form");
        foreach (ushort id in OutfitItems.Ids) Assert.True(Models.Item(id).VertexCount >= 24 * 6, $"{ItemRegistry.Get(id).Name}: eigene Form ({Models.Item(id).VertexCount / 24} Quader)");
        // jede Kachel der Gruppe, die ein Modell benutzt, ist gemalt, und keine gleicht einer anderen
        int first = Modern.Tile(ModernGroup.Outfit, 0);
        foreach (var kind in Outfit.Kinds)
            for (int n = 0; n < kind.States; n++)
                foreach (var b in Models.Block((ushort)(kind.First + n))!) used.UnionWith(new[] { b.Tile, b.EndTile, b.TopTile }.Where(t => t >= first && t < first + 40));
        var seen = new Dictionary<string, int>();
        foreach (int tile in Enumerable.Range(first, 39).Where(t => t - first != 8))
        {
            var px = TextureAtlas.BuildGridRgba(tile);
            string key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(px));
            Assert.True(!seen.TryGetValue(key, out int twin), $"Kachel {tile - first} gleicht Kachel {twin - first}");
            seen[key] = tile;
            Assert.True(px.Chunk(4).Select(c => (c[0], c[1], c[2])).Distinct().Count() > 3, $"Kachel {tile - first} ist gemalt, nicht einfarbig");
        }
        Assert.True(used.Count > 10, $"die Betten nutzen ihre eigenen Kacheln ({used.Count})");
        // an und aus, flach und aufgestellt sieht man
        static int Look(ushort id) => Models.Block(id)!.Aggregate(17, (h, b) => HashCode.Combine(h, b));
        foreach (ushort bed in new[] { BlockIds.HeatBed, BlockIds.ComfortBed })
            Assert.True(Look(bed) != Look(Outfit.BedState(bed, true)) || Look((ushort)(bed + Outfit.HeadStep)) != Look(Outfit.BedState((ushort)(bed + Outfit.HeadStep), true)), "an sieht anders aus als aus");
        Assert.True(Look((ushort)(BlockIds.ComfortBed + Outfit.HeadStep)) != Look((ushort)(BlockIds.ComfortBed + Outfit.HeadStep + Outfit.RaisedStep)), "die Lehne sieht man stehen");
    }

    [Test]
    public static void TheLexiconExplainsEverythingOfTheGroup()
    {
        string Text(string key) => string.Join("\n", Lexicon.Find(key)!.Parts.SelectMany(p => p.Lines));
        string scanner = Text("guide:erzscanner");
        Assert.True(OreScan.Kinds.All(k => scanner.Contains(k.Name)) && scanner.Contains($"{OreScan.Range} Blöcke") && !scanner.Contains("|–"), "jedes Erz mit seiner Farbe, die Reichweite");
        Assert.True(Text("guide:stirnlampe").Contains("Stirn") && Text("guide:stirnlampe").Contains("Monster"), "Stirnlampe");
        string sleep = Text("guide:schlafen"), hunt = Text("guide:jagd"), heal = Text("guide:heilen");
        Assert.True(sleep.Contains("Heizdeckenbett") && sleep.Contains("Verstellbett") && sleep.Contains("Wecker"), "Betten");
        Assert.True(hunt.Contains("Druckluftharpune") && hunt.Contains("Betäubungsgewehr") && hunt.Contains("Seil"), "Jagd");
        Assert.True(heal.Contains("Kühlkompresse") && heal.Contains("Sprühverband") && heal.Contains("Kühlschrank"), "Heilmittel");
        foreach (ushort id in (ushort[])[.. OutfitItems.Ids, BlockIds.HeatBed, BlockIds.ComfortBed])
        {
            string source = ItemCatalog.Source(id);
            Assert.True(source.Length > 20 && !source.Contains("Säge für Bäume"), $"{ItemRegistry.Get(id).Name}: erklärt ({source})");
        }
    }
}
