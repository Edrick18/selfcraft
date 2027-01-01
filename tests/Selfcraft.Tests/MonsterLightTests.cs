using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Monster meiden das Licht: Es schützt den Spieler, und sie betreten es nicht, außer jemand hat sie getroffen. Tiere und Raubtiere stört es nicht.</summary>
public static class MonsterLightTests
{
    private static readonly EntityKind[] Monsters = [.. Creatures.All.Where(c => c.Category == CreatureCategory.Monster).Select(c => c.Kind)];

    /// <summary>Wer sein Opfer sucht. Moorschlund und Urnenkriecher warten, bis man nahe kommt, der Blindkiemer hört nur Schritte: Zu jemandem, der stillsteht, kommen sie nicht.
    /// Ob das Licht auch vor ihnen schützt, prüfen die RegionalMonsterTests.</summary>
    private static readonly EntityKind[] Hunters = [.. Monsters.Where(k => k is not (EntityKind.Bogmaw or EntityKind.Palegill or EntityKind.Urnback))];

    /// <summary>Eine geschlossene dunkle Halle (innen 33 × 33, 5 hoch) um den Spieler in der Mitte, bei Nacht.</summary>
    internal sealed class Hall(GameServer server, GameClient client, BlockPos feet)
    {
        public const int Half = 16, High = 5;
        public GameServer Server => server;
        public GameClient A => client;
        public BlockPos Feet => feet;
        public int Hurts { get; private set; }
        public int Strikes { get; private set; }

        /// <summary>Treffer auf Tiere und Monster, die der Server gemeldet hat.</summary>
        public int Blows { get; private set; }

        /// <summary>Was der Server hat klingen lassen, seit <see cref="Clear"/>.</summary>
        public List<ClientEvent.SoundPlayed> Heard { get; } = [];

        public int Times(Sound sound) => Heard.Count(s => s.Sound == sound);

        public void Pump() => client.Poll(e =>
        {
            if (e is ClientEvent.Hurt { Cause: (byte)DamageCause.Creature }) Hurts++;
            if (e is ClientEvent.EntityStrike) Strikes++;
            if (e is ClientEvent.EntityHurt) Blows++;
            if (e is ClientEvent.SoundPlayed sound) Heard.Add(sound);
        });

        public Vec3d At(double dx, double dz) => new(feet.X + 0.5 + dx, feet.Y, feet.Z + 0.5 + dz);

        /// <summary>
        /// Wartet, bis die Bedingung erfüllt ist. Die Frist gilt in Spielzeit, also in Takten des Servers: Unter Last verwirft er Rückstand, und in derselben
        /// echten Zeit kämen die Monster weniger weit.
        /// </summary>
        public void Until(Func<bool> condition, string what, int timeoutMs = 15000, Action? pump = null)
        {
            bool met = false;
            Pass(timeoutMs / 1000.0, () => { (pump ?? Pump)(); return met = condition(); });
            if (!met) throw new Exception($"{what} (nach {timeoutMs} ms Spielzeit nicht erfüllt)");
        }

        /// <summary>Lässt so viel Spielzeit vergehen, höchstens bis <paramref name="step"/> wahr ist.</summary>
        private void Pass(double seconds, Func<bool> step)
        {
            long now = server.TickForTest, end = now + (long)System.Math.Ceiling(seconds * GameServer.TicksPerSecond);
            for (var still = System.Diagnostics.Stopwatch.StartNew(); !step() && now < end; Thread.Sleep(10))
            {
                if (server.TickForTest is var tick && tick != now) { now = tick; still.Restart(); }
                Assert.True(still.Elapsed < TimeSpan.FromMinutes(2), "der Server rechnet keine Takte mehr");
            }
        }

        /// <summary>Setzt einen Block in der Halle und wartet, bis die Monster das neue Licht kennen (sie sehen alle vier Takte nach).</summary>
        public void Set(int dx, int dy, int dz, ushort id)
        {
            server.SetBlocks((feet.Offset(dx, dy, dz), id));
            Watch(0.4, () => { });
        }

        /// <summary>Beobachtet eine Weile, Takt für Takt; auch das in Spielzeit (<see cref="Until"/>).</summary>
        public void Watch(double seconds, Action look) => Pass(seconds, () => { look(); Pump(); return false; });

        /// <summary>Der Spieler geht dorthin; zurück kommt es erst, wenn der Server ihn dort sieht, denn erst dann läuft die Zeit der Monster.</summary>
        public void Go(double dx, double dz)
        {
            client.SendMove(At(dx, dz), 0, 0);
            Until(() => server.PositionForTest("Anna") is { } p && (p - At(dx, dz)).Length < 0.01, "der Spieler ist dort");
        }

        /// <summary>Wartet auf einen Treffer und sieht dabei zu Boden: Der Borkenwicht steht still, solange man ihn ansieht.</summary>
        public void UntilHurt(string what, int timeoutMs = 15000)
        {
            client.SendMove(server.PositionForTest("Anna")!.Value, 0, -1.5f);
            Until(() => Hurts > 0, what, timeoutMs);
        }

        /// <summary>
        /// Schlägt das Tier an dieser Stelle, jede Sekunde wieder, bis es trifft: Unter Last kommt ein Schlag erst einige Takte später beim Server an, und
        /// bis dahin kann das Tier aus der Reichweite gelaufen sein.
        /// </summary>
        public void Hit(int id, double dx, double dz)
        {
            float health = server.AnimalForTest(id)!.Value.Health;
            long next = 0;
            Until(() =>
            {
                if (server.AnimalForTest(id)!.Value.Health < health) return true;
                if (server.TickForTest < next) return false;
                server.MoveAnimalForTest(id, At(dx, dz));
                client.Attack(id);
                next = server.TickForTest + GameServer.TicksPerSecond;
                return false;
            }, "getroffen");
        }

        /// <summary>Wartet auf alles, was der Server bis jetzt gemeldet hat. Die Nachrichten kommen der Reihe nach an, zuletzt ein Zeichen in einem freien Fach.</summary>
        private void Hear()
        {
            _mark = 3 - _mark;
            server.SetSlotForTest("Anna", Mark, new ItemStack(BlockIds.Stone, _mark));
            Until(() => client.Inventory[Mark].Count == _mark, "die Meldungen sind da");
        }

        private const int Mark = Inventory.HotbarSize - 1; // das letzte Fach der Schnellleiste; in der Hand ist immer das erste
        private int _mark = 1;

        public int Spawn(EntityKind kind, double dx, double dz) => server.SpawnWildForTest(kind, At(dx, dz));

        public (Vec3d At, double Light, int? Target, bool Fleeing) Monster(int id) =>
            server.MonsterForTest(id) ?? throw new Exception("das Monster ist fort");

        public double Distance(int id)
        {
            var d = Monster(id).At - At(0, 0);
            return System.Math.Sqrt(d.X * d.X + d.Z * d.Z);
        }

        public void Hold(ushort item)
        {
            server.SetSlotForTest("Anna", 0, item == 0 ? ItemStack.Empty : new ItemStack(item, 1));
            Until(() => client.Inventory[0].Id == item, "in der Hand");
            client.SelectSlot(0);
        }

        /// <summary>Neuer Anfang: keine Wesen, gesund, nichts gezählt.</summary>
        public void Clear()
        {
            server.RemoveCreaturesNearForTest(At(0, 0), 60);
            server.SetHealthForTest("Anna", 100);
            Watch(0.3, () => { });
            Hear();
            Hurts = Strikes = Blows = 0;
            Heard.Clear();
        }

        /// <summary>Das Monster darf eine Weile nicht schaden und keinen Fuß ins Licht setzen. Gibt den kleinsten Abstand zum Spieler zurück.</summary>
        public double StaysOut(int id, double seconds, string who)
        {
            Hurts = Strikes = Blows = 0;
            double nearest = double.PositiveInfinity;
            Watch(seconds, () =>
            {
                var m = Monster(id);
                Assert.True(m.Light <= Darkness.MaxLight, $"{who} steht im Licht {m.Light:0.0}");
                Assert.True(m.Target is null, $"{who} jagt jemanden im Licht");
                nearest = System.Math.Min(nearest, Distance(id));
            });
            Hear();
            Assert.True(Hurts == 0 && Strikes == 0, $"{who}: {Hurts} Treffer und {Strikes} Schläge gegen jemanden im Licht");
            return nearest;
        }
    }

    /// <summary>Jede Monsterart in ihrer eigenen Halle, alle zugleich: Die Arten warten nicht aufeinander.</summary>
    private static void Each(Action<Hall, EntityKind, string> body, EntityKind[]? kinds = null)
    {
        var halls = (kinds ?? Monsters).Select(kind => Task.Factory.StartNew(() => Run(h => body(h, kind, Creatures.Get(kind).Name)), TaskCreationOptions.LongRunning)).ToArray();
        try { Task.WaitAll(halls); }
        catch (AggregateException all) { throw new Exception(string.Join(" | ", all.InnerExceptions.Select(e => e.Message)), all.InnerException); }
    }

    internal static void Run(Action<Hall> body)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 3,
                Admins = ["Anna"], SpawnCreatures = false, Settings = new WorldSettings(),
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            var hall = new Hall(server, a, feet);
            // Reichlich Zeit, bis die Welt steht: Auf einem einzigen Kern bauen sich hier fünf Welten zugleich auf, das dauerte gemessen bis zu 31 s.
            // Alle Ecken, auch Boden und Decke: Die liegen oft in einem anderen Chunk, und was fehlt, lässt das Füllen aus (dann fehlt der Boden)
            hall.Until(() => new[] { -Hall.Half - 1, 0, Hall.Half + 1 }.All(x => new[] { -Hall.Half - 1, 0, Hall.Half + 1 }.All(z => new[] { -1, Hall.High }.All(y => a.World.HasChunk(feet.Offset(x, y, z).Chunk)))), "Chunks", 60000);
            server.SetTimeOfDayForTest(23);
            server.AirTemperatureForTest = 15;
            server.FillForTest(feet.Offset(-Hall.Half - 1, -1, -Hall.Half - 1), feet.Offset(Hall.Half + 1, Hall.High, Hall.Half + 1), BlockIds.Stone);
            server.FillForTest(feet.Offset(-Hall.Half, 0, -Hall.Half), feet.Offset(Hall.Half, Hall.High - 1, Hall.Half), BlockIds.Air);
            hall.Go(0, 0);
            hall.Clear();
            body(hall);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    [Test]
    public static void ATorchKeepsThePlayerSafeAndWithoutItTheyAttack() => Each((h, kind, who) =>
    {
        h.Set(1, 0, 0, BlockIds.Torch);
        int id = h.Spawn(kind, 13, 1);
        double nearest = h.StaysOut(id, 8, who);
        if (nearest >= 11) nearest = System.Math.Min(nearest, h.StaysOut(id, 8, who)); // wer langsam geht und viel zur Seite zieht, braucht länger
        Assert.True(nearest < 11, $"{who} schleicht bis an den Rand des Lichts (kam nur auf {nearest:0.0} heran)");

        // Gegenprobe: ohne Fackel greift dasselbe Monster an und verletzt
        h.Set(1, 0, 0, BlockIds.Air);
        h.UntilHurt($"{who} greift im Dunkeln an");
        h.Clear();
    }, Hunters);

    [Test]
    public static void ATorchStopsTheChaseAndTakingItAwayResumesIt() => Each((h, kind, who) =>
    {
        int id = h.Spawn(kind, 9, 0);
        h.Until(() => h.Monster(id).Target is not null && h.Distance(id) < (kind == EntityKind.Spitter ? 9.5 : 7), $"{who} jagt im Dunkeln");
        h.Set(-1, 0, 0, BlockIds.Torch);
        // es stand schon mitten im neuen Licht: sofort ablassen, hinaus und draußen bleiben
        int before = h.Hurts;
        Assert.True(h.Monster(id).Target is null, $"{who} lässt ab");
        h.Until(() => h.Monster(id).Light <= Darkness.MaxLight, $"{who} läuft aus dem Licht", 5000);
        Assert.Equal(before, h.Hurts, $"{who}: kein Treffer nach dem Aufstellen");
        h.StaysOut(id, 4, who);
        h.Set(-1, 0, 0, BlockIds.Air);
        h.Until(() => h.Monster(id).Target is not null, $"{who} jagt wieder", 5000);
        h.UntilHurt($"{who} greift wieder an");
        h.Clear();
    }, Hunters);

    [Test]
    public static void ATorchInEitherHandProtects() => Each((h, kind, who) =>
    {
        h.Hold(BlockIds.Torch);
        h.Watch(0.2, () => { });
        // in der Haupthand; es steht erst drei Blöcke neben dem Spieler im Licht und muss hinaus
        int id = h.Spawn(kind, 3, 0);
        h.Until(() => h.Monster(id).Light <= Darkness.MaxLight, $"{who} weicht der Fackel in der Hand", 5000);
        Assert.Equal(0, h.Hurts, $"{who}: kein Treffer");
        double near = h.StaysOut(id, 3, who);
        Assert.True(near > 6, $"{who} bleibt außer Reichweite ({near:0.0})");

        // in der Nebenhand
        h.A.SwapHands();
        h.Until(() => h.A.OffHand.Id == BlockIds.Torch && h.A.Inventory[0].IsEmpty, "Fackel in der Nebenhand");
        h.StaysOut(id, 3, who);

        // auf das Monster zugehen: es weicht zurück
        h.Go(4, 0);
        h.Watch(1.5, () => { });
        Assert.True(h.Monster(id).Light <= Darkness.MaxLight && h.Hurts == 0, $"{who} weicht zurück");
        h.Go(0, 0);

        // weggesteckt: ungeschützt
        h.A.SwapHands();
        h.Until(() => h.A.Inventory[0].Id == BlockIds.Torch && h.A.OffHand.IsEmpty, "wieder in der Haupthand");
        h.A.SelectSlot(1);
        h.UntilHurt($"{who} greift an, sobald die Fackel weggesteckt ist", 20000);
        h.Clear();
    }, Hunters);

    [Test]
    public static void AHeadlampProtectsLikeATorchUntilItGoesOut() => Each((h, kind, who) =>
    {
        var lit = Outfit.SwitchLamp(new ItemStack(ItemIds.Headlamp, 1), true);
        h.Hold(0); // die Hände sind leer
        h.Server.SetHeadlampForTest("Anna", lit);
        h.Watch(0.2, () => { });
        int id = h.Spawn(kind, 3, 0);
        h.Until(() => h.Monster(id).Light <= Darkness.MaxLight, $"{who} weicht der Stirnlampe", 5000);
        Assert.Equal(0, h.Hurts, $"{who}: kein Treffer");
        double near = h.StaysOut(id, 3, who);
        Assert.True(near > 6, $"{who} bleibt außer Reichweite ({near:0.0})");

        // der Akku geht zu Ende: ungeschützt
        h.Server.SetHeadlampForTest("Anna", lit with { Data = ElectricItems.FullCharge(ItemIds.Headlamp) - 1 });
        h.Until(() => Outfit.HeadLight(h.A.Armor) == 0, "Akku leer, die Lampe ist aus", 5000);
        h.UntilHurt($"{who} greift an, sobald sie aus ist", 20000);
        h.Clear();
    }, Hunters);

    [Test]
    public static void InTheLightTheyRunIntoTheDarkOrCower() => Each((h, kind, who) =>
    {
        // Eine Kammer (innen 7 × 7) um den Spieler, hell erleuchtet, mit einem Ausgang, dahinter ein Gang um die Ecke ins Dunkle
        void Wall(int x0, int z0, int x1, int z1, ushort id) => h.Server.FillForTest(h.Feet.Offset(x0, 0, z0), h.Feet.Offset(x1, Hall.High - 1, z1), id);
        Wall(-4, -4, 4, -4, BlockIds.Stone);
        Wall(-4, 4, 4, 4, BlockIds.Stone);
        Wall(-4, -4, -4, 4, BlockIds.Stone);
        Wall(4, -4, 4, 4, BlockIds.Stone);
        h.Server.SetBlocks((h.Feet.Offset(-3, 0, -3), BlockIds.Torch), (h.Feet.Offset(3, 0, 3), BlockIds.Torch));
        h.Until(() => new[] { (0, 0), (1, 0), (2, 0), (1, 1), (-3, 3), (3, -3) }.All(p => h.Server.BodyLightForTest(h.At(p.Item1, p.Item2)) > Darkness.MaxLight), "die ganze Kammer ist hell");
        // zu: nirgends dunkel, also kauert es, direkt neben dem Spieler, und tut nichts
        int id = h.Spawn(kind, 1.2, 0);
        h.Watch(0.5, () => { });
        var start = h.Monster(id);
        Assert.True(start.Light > Darkness.MaxLight, $"{who}: hell in der Kammer");
        h.Watch(4, () => Assert.True((h.Monster(id).At - start.At).Length < 0.6 && h.Monster(id).Target is null, $"{who} kauert auf der Stelle"));
        Assert.True(h.Hurts == 0 && h.Strikes == 0, $"{who} schadet im Licht nicht");

        // auf: hinaus und um die Ecke
        int gate = Creatures.Get(kind).HalfWidth > 0.5 ? 1 : 0; // der Erzrücken braucht drei Blöcke Breite
        Wall(-gate, 4, gate, 4, BlockIds.Air);
        h.Until(() => h.Monster(id).Light <= Darkness.MaxLight, $"{who} findet hinaus ins Dunkle", 8000);
        Assert.Equal(0, h.Hurts, $"{who}: auch unterwegs kein Treffer");
    });

    /// <summary>Wer aus dem Licht heraus zuschlägt, ist vor diesem einen Monster nicht mehr sicher: Es kommt zu ihm, bis die Wut vergeht.</summary>
    [Test]
    public static void HitFromTheLightTheyComeAnyway() => Each((h, kind, who) =>
    {
        // Fackel hinter dem Spieler: er steht im Licht (8), das Monster vor ihm im Dunkeln (höchstens 6). So weit reicht ein Speer, die Faust nicht
        h.Set(-6, 0, 0, BlockIds.Torch);
        h.Hold(ItemIds.FlintSpear);
        int id = h.Spawn(kind, 2.2, 0);
        h.Until(() => h.A.Entities.ContainsKey(id), "zu sehen");
        h.Hit(id, 2.2, 0);
        var m = h.Monster(id);
        Assert.True(!m.Fleeing && m.Target == h.A.PlayerId, $"{who} geht auf den los, der es getroffen hat");
        int hurts = h.Hurts;
        h.Until(() => h.Hurts > hurts, $"{who} trifft ihn im Licht");

        // Ohne neuen Treffer vergeht die Wut: Es lässt ab, geht ins Dunkle und bleibt dort
        h.Server.SetHealthForTest("Anna", 100);
        h.Server.MonsterMoodForTest(id, fury: 0.1);
        h.Until(() => h.Monster(id) is { Target: null } calm && calm.Light <= Darkness.MaxLight, $"{who} zieht sich zurück");
        h.Watch(1, () => { }); // was schon flog oder ausholte
        h.StaysOut(id, 3, who);
    });

    [Test]
    public static void ShotFromFarAwayInTheLightTheyFlee() => Each((h, kind, who) =>
    {
        h.Go(-13, -13);
        h.Set(-13, 0, -12, BlockIds.Torch);
        int id = h.Spawn(kind, 10, 10); // 32 Blöcke weit weg, dorthin folgt es niemandem
        h.Watch(0.3, () => { });
        h.Server.HitFromAfarForTest("Anna", id, 0.5f);
        var m = h.Monster(id);
        Assert.True(m.Fleeing && m.Target is null, $"{who} flieht vor einem Schützen, den es nicht erreicht");
        Assert.True(h.Server.MonsterMoodForTest(id)!.Value.Fury <= 0, $"{who} ist nicht wütend");
        h.Go(0, 0);
    });

    /// <summary>Ein wütendes Monster verbrennt im Licht langsam und lässt dabei seine Beute fallen; ein ruhiges kauert dort und nimmt keinen Schaden.</summary>
    [Test]
    public static void TheLightBurnsThemOnlyWhileTheyAreFurious() => Each((h, kind, who) =>
    {
        // Die ganze Halle ist hell: Fackeln alle sechs Blöcke
        var torches = new List<(BlockPos, ushort)>();
        for (int x = -15; x <= 15; x += 6)
        for (int z = -15; z <= 15; z += 6) torches.Add((h.Feet.Offset(x, 0, z), BlockIds.Torch));
        h.Server.SetBlocks([.. torches]);
        h.Watch(0.5, () => { });
        float full = Creatures.Get(kind).Health;
        int id = h.Spawn(kind, 3, 1);
        h.Watch(3, () => { });
        Assert.Equal(full, h.Server.MonsterMoodForTest(id)!.Value.Health, $"{who} nimmt im Licht von selbst keinen Schaden");

        h.Server.HitFromAfarForTest("Anna", id, 0.01f);
        h.Server.MonsterMoodForTest(id, health: full);
        double seconds = 10, step = Darkness.BurnPerSecond * 2;
        long start = h.Server.TickForTest;
        h.Watch(seconds, () => h.Server.SetHealthForTest("Anna", 100));
        double passed = (h.Server.TickForTest - start) / (double)GameServer.TicksPerSecond, lost = 1 - h.Server.MonsterMoodForTest(id)!.Value.Health / full;
        Assert.True(lost >= step * 0.99, $"{who} verbrennt im Licht ({lost:P0} in {passed:0.0} s)");
        Assert.True(lost <= Darkness.BurnPerSecond * passed + step, $"{who} verbrennt nur langsam ({lost:P0} in {passed:0.0} s)");

        h.Server.MonsterMoodForTest(id, health: 0.001f, fury: Darkness.FurySeconds);
        h.Until(() => !h.A.Entities.ContainsKey(id), $"{who} stirbt zuletzt am Licht");
        if (Creatures.Get(kind).Drops.Any(d => d.Avg - d.Var >= 1))
            h.Until(() => h.A.Entities.Values.Any(e => e.Kind == EntityKind.Item), $"{who} lässt seine Beute fallen");
    });

    /// <summary>Wütend ist nur, wer getroffen wurde, und nur auf den, der es war.</summary>
    [Test]
    public static void OnlyTheOneThatWasHitIgnoresTheLight() => Run(h =>
    {
        using var ben = GameClient.Connect("127.0.0.1", h.Server.Port, "Ben", TimeSpan.FromSeconds(10));
        int benHurt = 0;
        void Both() { h.Pump(); ben.Poll(e => { if (e is ClientEvent.Hurt { Cause: (byte)DamageCause.Creature }) benHurt++; }); }
        h.Set(-3, 0, 0, BlockIds.Torch); // beide im Licht, Ben neben Anna
        ben.SendMove(h.At(0, 2), 0, 0);
        h.Until(() => h.Server.PositionForTest("Ben") is { } p && (p - h.At(0, 2)).Length < 0.01, "Ben steht neben Anna", pump: Both);
        int calm = h.Spawn(EntityKind.Crawler, 7, 3), hit = h.Spawn(EntityKind.Crawler, 7, -1);
        h.Until(() => h.A.Entities.ContainsKey(hit) && h.A.Entities.ContainsKey(calm), "beide zu sehen", pump: Both);
        h.Server.HitFromAfarForTest("Anna", hit, 0.1f);
        h.Until(() => h.Hurts > 1, "das getroffene beißt Anna im Licht", pump: () =>
        {
            Both();
            h.Server.SetHealthForTest("Anna", 100);
            var m = h.Monster(calm);
            Assert.True(m.Target is null && m.Light <= Darkness.MaxLight, "das andere bleibt im Dunkeln");
        });
        Assert.Equal(0, benHurt, "Ben hat es nicht getroffen, ihm tut es nichts");
    });

    [Test]
    public static void TheyPreferWhoeverStandsInTheDark() => Run(h =>
    {
        using var ben = GameClient.Connect("127.0.0.1", h.Server.Port, "Ben", TimeSpan.FromSeconds(10));
        int benHurt = 0;
        void Both() { h.Pump(); ben.Poll(e => { if (e is ClientEvent.Hurt { Cause: (byte)DamageCause.Creature }) benHurt++; }); }
        h.Set(-3, 0, 0, BlockIds.Torch); // Anna in der Mitte im Licht 11, Ben weiter weg im Dunkeln
        ben.SendMove(h.At(14, 0), 0, 0);
        h.Until(() => h.Server.PositionForTest("Ben") is { } p && (p - h.At(14, 0)).Length < 0.01, "Ben im Dunkeln", pump: Both);
        int id = h.Spawn(EntityKind.Crawler, 6.5, 0);
        h.Until(() => benHurt > 0, "es geht auf den Spieler im Dunkeln los, obwohl der andere näher ist", pump: Both);
        Assert.True(h.Hurts == 0, "nicht auf den im Licht");
        Assert.True(h.Monster(id).Light <= Darkness.MaxLight, "und bleibt dabei im Dunkeln");
    });

    [Test]
    public static void TheyLoseInterestAfterAWhile() => Each((h, kind, who) =>
    {
        h.Set(1, 0, 0, BlockIds.Torch);
        int id = h.Spawn(kind, 10, 0);
        h.Watch(2, () => { });
        h.Server.LurkForTest(id, 24.5);
        double far = 0;
        h.Watch(5, () => far = System.Math.Max(far, h.Distance(id)));
        Assert.True(far > 12, $"{who} zieht ab ({far:0.0})");
        h.Clear();
    }, Hunters);

    [Test]
    public static void WolvesDoNotCareAboutLight() => Run(h =>
    {
        h.Set(1, 0, 0, BlockIds.Torch);
        h.Spawn(EntityKind.Wolf, 5, 0);
        h.Until(() => h.Hurts > 0, "ein Wolf greift auch neben der Fackel an");
    });

    [Test]
    public static void TheyAppearUpToTheSameLight() => Run(h =>
    {
        h.Set(0, 0, 0, BlockIds.Torch); // Licht 14, je Block eine Stufe weniger
        int light = BlockRegistry.Emission(BlockIds.Torch);
        for (int d = 1; d <= 12; d++)
            Assert.Equal(light - d <= Darkness.MaxLight, h.Server.DarkEnoughForTest(h.Feet.Offset(d, 0, 0)), $"Erscheinen bei Licht {light - d}");
    });

    [Test]
    public static void TheirLightIsTheRealLightAboveTheLimit() => Run(h =>
    {
        // über der Grenze genau das vollständig gerechnete Licht, darunter nie heller; in der Halle mit Fackeln und draußen, Tag und Nacht
        h.Server.SetBlocks((h.Feet.Offset(5, 0, 3), BlockIds.Torch), (h.Feet.Offset(-9, 2, -9), BlockIds.Torch), (h.Feet.Offset(0, 1, 12), BlockIds.Stone));
        var rng = new Random(5);
        int bright = 0;
        foreach (double hour in new[] { 23.0, 12.0 })
        {
            h.Server.SetTimeOfDayForTest(hour);
            h.Watch(0.3, () => { });
            for (int i = 0; i < 60; i++)
            {
                int r = i % 2 == 0 ? Hall.Half : 40;
                var p = h.Feet.Offset(rng.Next(-r, r + 1), rng.Next(-3, i % 2 == 0 ? Hall.High : 14), rng.Next(-r, r + 1));
                var (seen, full) = h.Server.MonsterLightForTest(p);
                if (full > Darkness.MaxLight) bright++;
                Assert.True(full > Darkness.MaxLight ? System.Math.Abs(seen - full) < 1e-9 : seen <= full + 1e-9, $"{hour} Uhr an {p}: {seen} statt {full}");
            }
        }
        Assert.True(bright > 20, $"genug helle Stellen geprüft ({bright})");
    });
}
