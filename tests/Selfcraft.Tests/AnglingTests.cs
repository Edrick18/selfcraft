using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Angeln am laufenden Server: Anna und auf Wunsch Bernd an einem Teich östlich von ihnen. Gemessen wird in Takten des Servers, nicht mit der
/// Uhr; wie schwer welcher Fisch ist, prüfen die <see cref="LineFightTests"/>.
/// </summary>
public static class AnglingTests
{
    private const double East = -System.Math.PI / 2;

    /// <summary>Weiter vom Angler weg kann der Schwimmer nie sein: die Schnur und die Rute bis zur Spitze.</summary>
    private static readonly double Farthest = Angling.Rods[0].Line + Angling.TipAhead + 0.1;

    /// <summary>Der Teich: 2 bis 14 Blöcke östlich, vier tief, seine Fläche einen Block unter den Füßen.</summary>
    private const int PondFrom = 2, PondTo = 14, PondSide = 6, PondDepth = 4;

    internal sealed class Pond : IDisposable
    {
        public readonly string Dir;
        public readonly GameServer Server;
        public readonly GameClient A;
        public readonly GameClient? B;
        public readonly BlockPos Feet;
        public readonly List<ClientEvent> Events = [];
        private readonly bool _keep;

        public Pond(bool second = false, string? dir = null, bool keep = false)
        {
            (Dir, _keep) = (dir ?? MechanicsTests.TempDir(), keep);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            Server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            Server.AirTemperatureForTest = 15;
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            if (second) B = GameClient.Connect("127.0.0.1", Server.Port, "Bernd", TimeSpan.FromSeconds(10));
            Feet = A.StartPosition.ToBlockPos();
            Until(() => A.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            if (dir is not null) return; // eine geladene Welt steht schon
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -PondSide - 1; dz <= PondSide + 1; dz++)
            for (int dx = -14; dx <= PondTo + 1; dx++)
            {
                bool wet = dx is >= PondFrom and <= PondTo && dz is >= -PondSide and <= PondSide;
                for (int dy = 1; dy <= PondDepth + 1; dy++) blocks.Add((Feet.Offset(dx, -dy, dz), wet && dy <= PondDepth ? BlockIds.Water : BlockIds.Stone));
                for (int dy = 0; dy <= 5; dy++) blocks.Add((Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Until(() => A.World.GetBlock(Feet.Offset(PondTo, -PondDepth, PondSide)) == BlockIds.Water, "Teich steht");
            Go(A, "Anna", At(0, 0));
            if (B is not null) Go(B, "Bernd", At(0, 3));
        }

        /// <summary>Wohin Anna ihr Boot fährt, wenn sie in einem sitzt.</summary>
        public HelmWish Wish;
        private long _tick;

        public void Pump()
        {
            A.Poll(Events.Add);
            B?.Poll(_ => { });
            long now = Server.TickForTest;
            A.Drive(Wish, System.Math.Clamp((now - _tick) / (double)GameServer.TicksPerSecond, 0, 1));
            _tick = now;
        }

        /// <summary>Anna sitzt in einem Boot, das nach Osten zeigt.</summary>
        public BoatView Aboard(BoatKind kind, double dx, int seat = 0)
        {
            Go(A, "Anna", At(0, 0));
            int id = Server.SpawnBoatForTest(kind, At(dx, 0) - new Vec3d(0, 0.5, 0), East);
            Until(() => A.Boats.TryGetValue(id, out var b) && b.Finished, "das Boot ist bekannt");
            A.UseEntity(id);
            Until(() => A.Aboard is { Seat: 0 }, "sitzt im Boot");
            for (int k = 1; k <= seat; k++)
            {
                A.BoatAction(BoatAct.NextSeat);
                Until(() => A.Aboard?.Seat == k, $"auf Platz {k}");
            }
            return A.Boats[id];
        }

        /// <summary>Wie weit der Schwimmer von der Bordwand weg ist (waagerecht, 0 im Boot).</summary>
        public double OffHull() => OffHull(Line().Bobber);

        /// <summary>Dasselbe für eine Stelle aus einer schon gelesenen Schnur: So gehören Ort und Phase zum selben Takt.</summary>
        public double OffHull(Vec3d bobber)
        {
            var b = Server.BoatsForTest().Single();
            var (def, p) = (Boats.Get(b.Kind), Boats.ToBoat(b.Position, b.Yaw, bobber));
            double x = System.Math.Max(0, System.Math.Abs(p.X) - def.HalfWidth), z = System.Math.Max(0, System.Math.Abs(p.Z) - def.HalfLength);
            return System.Math.Sqrt(x * x + z * z);
        }

        public void Until(Func<bool> condition, string what, int ms = 30000) => Assert.Eventually(condition, Pump, what, ms);

        public void Ticks(int count, Action? look = null)
        {
            long end = Server.TickForTest + count;
            Until(() => { look?.Invoke(); return Server.TickForTest >= end; }, $"{count} Takte", 120000);
        }

        public Vec3d At(double dx, double dz) => new(Feet.X + 0.5 + dx, Feet.Y, Feet.Z + 0.5 + dz);
        public Vec3d Deep(double dx, double dz, double down = 1.6) => At(dx, dz) - new Vec3d(0, down, 0);

        public void Go(GameClient c, string name, Vec3d to)
        {
            c.SendMove(to, (float)East, -0.35f);
            Until(() => (Server.PositionForTest(name) ?? default) is var p && (p - to).Length < 0.1, $"{name} steht da");
        }

        public void Rod(string name = "Anna", int slot = 0) => Slot(name, slot, new ItemStack(ItemIds.StickRod, 1));

        public void Slot(string name, int slot, ItemStack stack)
        {
            var c = name == "Anna" ? A : B!;
            Server.SetSlotForTest(name, slot, stack);
            Until(() => Assert.Placed(c.Inventory[slot], stack), "im Feld");
            c.SelectSlot(0);
        }

        public void Bait(ushort item, int count = 1, string name = "Anna")
        {
            Server.SetOffHandForTest(name, new ItemStack(item, count));
            Until(() => OffHand(name) == (item, count), "Köder in der Nebenhand");
        }

        /// <summary>Was in der Nebenhand liegt (die Frische zählt hier nicht).</summary>
        public (ushort, int) OffHand(string name = "Anna") => (name == "Anna" ? A : B!).OffHand is { IsEmpty: false } o ? (o.Id, o.Count) : ((ushort)0, 0);

        public (FishingPhase Phase, float Tension, Vec3d Bobber, int Fish, BaitKind Bait, double Stamina, bool Surging, bool Returning) Line(string name = "Anna") =>
            Server.LineForTest(name) ?? (FishingPhase.None, 0, default, 0, BaitKind.None, 1, false, false);

        /// <summary>Auswerfen und warten, bis der Schwimmer liegt.</summary>
        public void Cast(double power = 0.7, string name = "Anna", double yaw = East, double pitch = -0.35)
        {
            Ticks(20); // so lange muss die Schnur drin gewesen sein, sonst wirft sie kürzer
            (name == "Anna" ? A : B!).Cast(yaw, pitch, power);
            Until(() => Line(name).Phase != FishingPhase.None, "Schnur ist draußen");
            Until(() => Line(name).Phase == FishingPhase.Waiting, "Schwimmer liegt auf dem Wasser");
        }

        public int Fish(FishKind kind, Vec3d at, double size = 1) => Server.SpawnFishForTest(kind, at, size);

        public bool Lives(int fish) => A.Entities.ContainsKey(fish);

        /// <summary>Anna wirft aus, dieser Fisch sieht den Köder und beißt.</summary>
        public int Bite(FishKind kind, double size = 1)
        {
            Cast();
            var p = Line().Bobber;
            int fish = Fish(kind, p - new Vec3d(-1.5, 1.2, 0), size);
            Until(() => Lives(fish), "der Fisch ist zu sehen");
            Assert.True(Server.LureForTest("Anna", fish), "er sieht den Köder");
            Until(() => Line().Phase == FishingPhase.Bite, "er beißt");
            return fish;
        }

        /// <summary>Den Fisch so spielen, wie es sein soll: bei jedem Schub nachgeben, sonst einholen. Endet, sobald der Kampf vorbei ist.</summary>
        public void Play(Action? look = null, int ticks = 20 * 90)
        {
            long end = Server.TickForTest + ticks;
            var last = ReelInput.Pull;
            Until(() =>
            {
                var l = Line();
                look?.Invoke();
                if (l.Phase != FishingPhase.Fight) return true;
                var want = l.Surging || l.Tension > 0.9f ? ReelInput.Slack : ReelInput.Pull;
                if (want != last) A.Reel(last = want);
                Assert.True(Server.TickForTest < end, "der Kampf nimmt kein Ende");
                return false;
            }, "Kampf zu Ende", 200000);
        }

        public void Dispose()
        {
            A.Dispose();
            B?.Dispose();
            Server.Dispose();
            if (_keep) return;
            try { Directory.Delete(Dir, true); } catch (IOException) { }
        }
    }

    // ---------------- Regeln ----------------

    /// <summary>Haltezeit ist die Weite, wer vor seine Füße schaut, wirft kurz, und kein Wurf ist weiter als die Schnur.</summary>
    [Test]
    public static void CastRules()
    {
        var rod = Angling.RodOf(ItemIds.StickRod)!;
        Assert.True(Angling.Reach(rod, 1, -0.3) > 2.5 * Angling.Reach(rod, 0.1, -0.3), "Halten wirft weiter");
        Assert.True(Angling.Reach(rod, 1, 0.5) < rod.Line, "nicht weiter als die Schnur");
        Assert.True(Angling.Reach(rod, 1, -1.4) < 0.4 * Angling.Reach(rod, 1, -0.3), "steil nach unten ist kurz");
        Assert.True(Angling.Rods.All(r => ItemRegistry.Tool(r.Item)?.Durability == r.Uses && r.Line is > 4 and < 40 && r.Strength > 1), "Ruten");
        Assert.True(Angling.BaitOf(ItemIds.Worm) == BaitKind.Worm && Angling.BaitOf(ItemIds.Dough) == BaitKind.Dough && Angling.BaitOf(ItemIds.RawMeat) == BaitKind.Meat, "Köder");
        Assert.True(Angling.BaitOf(Fishes.ItemOf(FishKind.Herring)) == BaitKind.SmallFish && Angling.BaitOf(Fishes.ItemOf(FishKind.Pike)) == BaitKind.None, "nur kleine Fische sind Köder");
        Assert.True(Angling.BaitOf(ItemIds.Stick) == BaitKind.None && Angling.BaitOf(0) == BaitKind.None, "ein Stock ist kein Köder");
    }

    /// <summary>Würmer: dunkler und feuchter Boden hat mehr, Frost keine, und zugemüllt wird man nirgends.</summary>
    [Test]
    public static void WormsAreRareAndLikeDarkDampSoil()
    {
        for (int tier = 1; tier < Soil.Tiers; tier++)
            Assert.True(Angling.WormChance(tier, 0.5, false, 12) > Angling.WormChance(tier - 1, 0.5, false, 12), $"Stufe {tier} hat mehr als {tier - 1}");
        Assert.True(Angling.WormChance(2, 0.5, true, 12) > 1.5 * Angling.WormChance(2, 0.5, false, 12), "am Wasser mehr");
        Assert.True(Angling.WormChance(2, 0.9, false, 12) > 1.5 * Angling.WormChance(2, 0.1, false, 12), "in feuchter Gegend mehr");
        Assert.True(Angling.WormChance(4, 1, true, -1) == 0 && Angling.WormChance(-1, 1, true, 12) == 0, "nicht im Frost, nicht im Sand");
        Assert.True(Angling.WormChance(4, 1, true, 12) < 0.3 && Angling.WormChance(2, 0.5, false, 12) is > 0.02 and < 0.08, "selten genug");
    }

    /// <summary>Rezept oder Fundort für alles, eigene Formen, und jede Füllung der Reuse sieht anders aus.</summary>
    [Test]
    public static void ItemsAreExplainedAndHaveForms()
    {
        ushort[] mine = [.. Angling.Rods.Select(r => r.Item), ItemIds.Worm, BlockIds.FishTrap];
        foreach (ushort id in mine)
        {
            var d = ItemRegistry.Get(id);
            Assert.True(ItemCatalog.Listed.Any(x => x.Id == id), $"{d.Name} steht in der Liste");
            Assert.True(ItemCatalog.RecipesFor(id).Any() || ItemCatalog.Source(id).Length > 0, $"{d.Name}: Rezept oder Fundort");
            Assert.True(Modern.Help(id).Length > 40, $"{d.Name}: Hilfe");
            Assert.True(Models.ModernItem(id).Count >= 8, $"{d.Name}: Form mit Einzelheiten");
        }
        Assert.Equal(1, ItemCatalog.Listed.Count(x => Angling.IsTrap(x.Id)), "die Zustände der Reuse sind keine eigenen Gegenstände");
        var fills = Enum.GetValues<TrapFill>().Where(f => f != TrapFill.Dry).Select(f => Models.Block(Angling.WithFill(BlockIds.FishTrap, f))!.Count).ToArray();
        Assert.True(fills.Zip(fills.Skip(1)).All(p => p.Second > p.First), "leer, Köder, Fang, voll: jedes Mal ist mehr zu sehen");
    }

    // ---------------- Auswerfen ----------------

    /// <summary>Der Schwimmer fliegt, liegt auf der Fläche, nimmt den Köder aus der Nebenhand mit und bringt ihn beim Einholen zurück.</summary>
    [Test]
    public static void CastFloatAndReelIn()
    {
        using var g = new Pond();
        g.Rod();
        g.Bait(ItemIds.Worm, 3);
        g.Cast(1);
        var l = g.Line();
        double far = l.Bobber.X - g.At(0, 0).X;
        Assert.True(far > 6 && far < Farthest, $"voll ausgeholt: {far:0.0} Blöcke");
        double line = (g.Line().Bobber - g.At(Angling.TipAhead, 0) - new Vec3d(0, Selfcraft.Core.Physics.PlayerBody.EyeHeight + Angling.TipUp, 0)).Length;
        Assert.True(line < Angling.Rods[0].Line * 0.8, $"auch nach dem weitesten Wurf bleibt Schnur zum Nachgeben: {line:0.0} Blöcke sind draußen");
        Assert.True(System.Math.Abs(l.Bobber.Y - (g.Feet.Y - 1 + 0.88)) < 0.02, $"liegt auf der Fläche ({l.Bobber.Y - g.Feet.Y:0.00})");
        Assert.Equal(BaitKind.Worm, l.Bait, "Wurm am Haken");
        g.Until(() => g.OffHand() == (ItemIds.Worm, 2), "ein Wurm weniger in der Nebenhand");
        g.Until(() => g.A.Fishing.TryGetValue(g.A.PlayerId, out var s) && s.Phase == FishingPhase.Waiting && g.A.Entities.ContainsKey(s.BobberId), "das Spiel sieht Schwimmer und Stand");
        Assert.True(g.Events.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.BobberPlop), "es platscht");

        // Halten holt den Schwimmer heran; ein kurzer Wurf danach landet näher
        g.A.Reel(ReelInput.Pull);
        g.Ticks(20);
        Assert.True(g.Line().Bobber.X < l.Bobber.X - 1, "er kommt näher");
        g.Until(() => g.Line().Phase == FishingPhase.None, "eingeholt");
        g.Until(() => g.OffHand() == (ItemIds.Worm, 3), "der Wurm ist wieder da");
        g.Until(() => g.A.Fishing.Count == 0, "das Spiel weiß es");
        g.A.Reel(ReelInput.Rest);
        g.Cast(0.1);
        Assert.True(g.Line().Bobber.X - g.At(0, 0).X < far - 2, "ein kurzer Wurf ist kürzer");
        Assert.True(g.A.Inventory[0] == new ItemStack(ItemIds.StickRod, 1), "vom Werfen allein nutzt sich die Rute nicht ab");
    }

    /// <summary>An Land bleibt er kurz liegen und kommt zurück, am Ende der Schnur fliegt er nicht weiter, und durch Wände geht er nicht.</summary>
    [Test]
    public static void OnLandAndAtTheEndOfTheLine()
    {
        using var g = new Pond();
        g.Rod();
        g.Bait(ItemIds.Dough);
        g.Ticks(20);
        g.A.Cast(East + System.Math.PI, -0.3, 1); // nach Westen, da ist Land
        g.Until(() => g.Line().Phase == FishingPhase.Flying, "er fliegt");
        bool back = false;
        double most = 0, taut = 0;
        var tip = g.At(0, 0) + new Vec3d(-Angling.TipAhead, Selfcraft.Core.Physics.PlayerBody.EyeHeight + Angling.TipUp, 0);
        g.Until(() =>
        {
            var l = g.Line();
            if (l.Phase == FishingPhase.None) return true;
            taut = System.Math.Max(taut, (l.Bobber - tip).Length);
            Assert.True(l.Phase == FishingPhase.Flying, "an Land wartet keiner auf einen Biss");
            back |= l.Returning;
            most = System.Math.Max(most, (l.Bobber - g.At(0, 0)).Length);
            return false;
        }, "wieder eingeholt");
        Assert.True(back && most > 4 && taut < Angling.Rods[0].Line + 0.05, $"kam zurück, höchstens {most:0.0} weit, {taut:0.00} von der Spitze");
        g.Until(() => g.OffHand() == (ItemIds.Dough, 1), "der Teig ist wieder da");

        // Von einem Turm herab: Die Schnur reicht nicht bis hinunter
        var tower = new List<(BlockPos, ushort)>();
        for (int y = 0; y < 14; y++) tower.Add((g.Feet.Offset(0, y, 0), BlockIds.Stone));
        g.Server.SetBlocks([.. tower]);
        g.Go(g.A, "Anna", g.At(0, 0) + new Vec3d(0, 14, 0));
        g.Ticks(20);
        g.A.Cast(East, -0.3, 1);
        g.Until(() => g.Line().Phase == FishingPhase.Flying, "er fliegt vom Turm");
        most = 0;
        tip = g.At(0, 0) + new Vec3d(0, 14 + Selfcraft.Core.Physics.PlayerBody.EyeHeight + Angling.TipUp, 0);
        g.Until(() =>
        {
            var l = g.Line();
            if (l.Phase == FishingPhase.None) return true;
            Assert.True(l.Phase == FishingPhase.Flying, "er erreicht das Wasser nicht");
            // hängt er unter der Rute, steht sie steiler und ihre Spitze näher
            var ahead = new Vec3d(System.Math.Clamp(l.Bobber.X - tip.X, 0, Angling.TipAhead), 0, 0);
            most = System.Math.Max(most, (l.Bobber - tip - ahead).Length);
            return false;
        }, "wieder eingeholt");
        Assert.True(most < Angling.Rods[0].Line + 0.05, $"nie weiter als die Schnur: {most:0.00}");
        g.Go(g.A, "Anna", g.At(0, 0));

        // Eine Wand vor der Nase
        g.Server.SetBlocks([.. Enumerable.Range(0, 4).SelectMany(y => Enumerable.Range(-2, 5).Select(z => (g.Feet.Offset(1, y, z), BlockIds.Stone)))]);
        g.Ticks(20);
        g.A.Cast(East, -0.3, 1);
        g.Until(() => g.Line().Phase == FishingPhase.Flying, "er fliegt gegen die Wand");
        g.Until(() =>
        {
            var l = g.Line();
            Assert.True(l.Phase == FishingPhase.None || l.Bobber.X < g.Feet.X + 1.01, "nicht durch die Wand");
            return l.Phase == FishingPhase.None;
        }, "wieder eingeholt");
    }

    /// <summary>Wegstecken, weit weggehen, Tod: Die Schnur ist drin, der Köder geht nicht verloren.</summary>
    [Test]
    public static void PuttingAwayWalkingAwayAndDeathEndIt()
    {
        using var g = new Pond();
        g.Rod();
        g.Bait(ItemIds.Worm);
        g.Cast();
        g.A.SelectSlot(3);
        g.Until(() => g.Line().Phase == FishingPhase.None, "weggesteckt");
        g.Until(() => g.OffHand() == (ItemIds.Worm, 1), "Wurm zurück");
        g.A.SelectSlot(0);
        g.Cast();
        int bobber = g.A.Fishing[g.A.PlayerId].BobberId;
        g.Go(g.A, "Anna", g.At(-13, 0));
        g.Until(() => g.Line().Phase == FishingPhase.None, "davongelaufen: eingeholt");
        g.Until(() => g.OffHand() == (ItemIds.Worm, 1) && !g.A.Entities.ContainsKey(bobber), "Wurm zurück, Schwimmer weg");
        g.Go(g.A, "Anna", g.At(0, 0));
        g.Cast();
        g.Server.HurtPlayerForTest("Anna", 1000);
        g.Until(() => g.Line().Phase == FishingPhase.None && g.A.Fishing.Count == 0, "tot: Schnur drin");
        g.A.Cast(East, -0.3, 1);
        g.Ticks(4);
        Assert.Equal(FishingPhase.None, g.Line().Phase, "Tote angeln nicht");
    }

    /// <summary>Wer geht, während die Schnur draußen ist, hat seinen Köder beim Wiederkommen noch; ein Fisch am Haken ist frei.</summary>
    [Test]
    public static void LeavingKeepsTheBait()
    {
        string dir = MechanicsTests.TempDir();
        using (var g = new Pond(dir: null, keep: false))
        {
            g.Rod();
            g.Bait(ItemIds.Worm, 2);
            g.Cast();
            g.A.Dispose();
            g.Until(() => g.Server.PositionForTest("Anna") is null, "Anna ist weg");
            using var again = GameClient.Connect("127.0.0.1", g.Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Assert.Eventually(() => again.OffHand.Id == ItemIds.Worm && again.OffHand.Count == 2, () => again.Poll(_ => { }), "beide Würmer sind noch da");
            Assert.True(!again.Entities.Values.Any(e => e.Kind == EntityKind.Bobber), "kein Schwimmer bleibt zurück");
        }
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    // ---------------- Biss ----------------

    /// <summary>Zupfen, beißen, zu spät: Der Köder ist weg, der Fisch auch, und der blanke Haken bleibt im Wasser.</summary>
    [Test]
    public static void TooLateLosesTheBait()
    {
        using var g = new Pond();
        g.Rod();
        g.Bait(ItemIds.Worm);
        int fish = g.Bite(FishKind.Perch);
        var phases = g.Events.OfType<ClientEvent.FishingChanged>().Select(e => e.Now.Phase).ToList();
        int nibbles = phases.Count(p => p == FishingPhase.Nibble);
        Assert.True(nibbles is >= 1 and <= 4, $"er zupfte {nibbles}-mal");
        long down = g.Server.TickForTest;
        g.Until(() => g.Line().Phase == FishingPhase.Waiting, "nicht angeschlagen");
        Assert.True(g.Server.TickForTest - down is > 10 and < 50, $"der Biss dauert {g.Server.TickForTest - down} Takte");
        Assert.True(g.Line() is { Bait: BaitKind.None, Fish: 0 }, "Köder und Fisch sind weg");
        g.A.Reel(ReelInput.Stop);
        g.Until(() => g.Line().Phase == FishingPhase.None, "eingeholt");
        Assert.Equal(((ushort)0, 0), g.OffHand(), "kein Wurm mehr");
        Assert.True(g.Lives(fish), "der Fisch schwimmt noch");
    }

    /// <summary>Zu früh angeschlagen verscheucht den Fisch, der Köder bleibt dran.</summary>
    [Test]
    public static void TooEarlyScaresTheFish()
    {
        using var g = new Pond();
        g.Rod();
        g.Bait(ItemIds.Worm);
        g.Cast();
        int fish = g.Fish(FishKind.Perch, g.Line().Bobber - new Vec3d(-1.5, 1.2, 0));
        Assert.True(g.Server.LureForTest("Anna", fish), "er sieht den Köder");
        g.Until(() => g.Line().Phase == FishingPhase.Nibble, "er zupft");
        g.A.Reel(ReelInput.Pull);
        g.Until(() => g.Line().Fish == 0, "verscheucht");
        g.A.Reel(ReelInput.Rest);
        g.Ticks(5);
        var at = g.Line().Bobber;
        Assert.Equal(BaitKind.Worm, g.Line().Bait, "der Wurm hängt noch dran");
        g.Until(() => g.A.Entities.TryGetValue(fish, out var e) && (e.Position - at).Length > 2.5, "er schwimmt davon");
        Assert.True(!g.Events.OfType<ClientEvent.FishingChanged>().Any(e => e.Now.Phase == FishingPhase.Fight), "kein Kampf");
    }

    /// <summary>Ein Fisch, der schon von allein gekommen ist, gilt als gelockt; für einen zweiten ist dann kein Platz.</summary>
    [Test]
    public static void AFishThatCameByItselfCountsAsLured()
    {
        using var g = new Pond();
        g.Rod();
        g.Bait(ItemIds.Worm);
        g.Cast();
        var at = g.Line().Bobber;
        int first = g.Fish(FishKind.Perch, at - new Vec3d(-1.5, 1.2, 0));
        g.Until(() => g.Line().Fish == first, "er kommt von allein");
        int second = g.Fish(FishKind.Perch, at - new Vec3d(-1.5, 1.2, 1));
        Assert.True(g.Server.LureForTest("Anna", first), "der am Köder ist gelockt");
        Assert.True(!g.Server.LureForTest("Anna", second), "ein zweiter hat keinen Platz");
        Assert.Equal(first, g.Line().Fish, "der erste bleibt");
    }

    /// <summary>Ein ganzer Fang: anschlagen, kämpfen, an Land ziehen. Der Fisch kommt ins Gepäck, der Köder ist verbraucht, die Rute etwas mehr abgenutzt.</summary>
    [Test]
    public static void AWholeCatch()
    {
        using var g = new Pond(second: true);
        g.Rod();
        g.Bait(ItemIds.Worm, 2);
        int fish = g.Bite(FishKind.Perch);
        int bobber = g.A.Fishing[g.A.PlayerId].BobberId;
        g.A.Reel(ReelInput.Pull);
        g.Until(() => g.Line().Phase == FishingPhase.Fight, "er hängt");
        float most = 0;
        g.Play(() => most = System.Math.Max(most, g.B!.Fishing.TryGetValue(g.A.PlayerId, out var l) ? l.Tension : 0));
        Assert.Equal(FishingPhase.Landed, g.Line().Phase, "an Land");
        Assert.True(most > 0.3f, $"Bernd sieht den Zug an Annas Rute ({most:0.00})");
        g.Until(() => g.A.Entities.TryGetValue(bobber, out var e) && Angling.CatchIn(e.Count) is { } caught && caught == (FishKind.Perch, 1), "der Fisch zappelt an der Schnur");
        g.Until(() => !g.Lives(fish), "im Wasser ist er nicht mehr");
        g.Until(() => g.A.Inventory.CountOf(Fishes.ItemOf(FishKind.Perch)) == 1, "Barsch im Gepäck");
        g.Until(() => g.Line().Phase == FishingPhase.None && g.A.Fishing.Count == 0 && g.B!.Fishing.Count == 0, "die Schnur ist drin");
        Assert.Equal((ItemIds.Worm, 1), g.OffHand(), "ein Wurm ist verbraucht");
        Assert.Equal(1, g.A.Inventory[0].Data, "die Rute ist einmal benutzt");
    }

    // ---------------- Vom Boot aus ----------------

    /// <summary>Wer im Boot sitzt, vorn am Riemen oder als Fahrgast, wirft aus, der Fisch kommt trotz des ruhenden Boots, und der Fang ist im Gepäck.</summary>
    [Test]
    public static void ACatchFromASeatInTheBoat()
    {
        foreach (var (kind, seat) in new[] { (BoatKind.Raft, 0), (BoatKind.RowBoat, 0), (BoatKind.RowBoat, 1) })
        {
            using var g = new Pond();
            string who = $"{Boats.Get(kind).Name}, Platz {seat}";
            g.Rod();
            g.Bait(ItemIds.Worm, 2);
            var boat = g.Aboard(kind, 5, seat);
            g.Ticks(20);
            g.Cast();
            var eye = boat.SeatAt(seat) + new Vec3d(0, Selfcraft.Core.Physics.PlayerBody.EyeHeight - Selfcraft.Core.Figures.BoatMotion.SeatDrop, 0);
            Assert.True((g.Line().Bobber - eye).X > 3 && g.OffHull() > 0.5, $"{who}: der Schwimmer liegt vor dem Boot");
            int fish = g.Fish(FishKind.Perch, g.Line().Bobber - new Vec3d(-1.2, 1.2, 0));
            g.Until(() => g.Line().Fish == fish, $"{who}: der Fisch kommt von allein");
            g.Until(() => g.Line().Phase == FishingPhase.Bite, $"{who}: er beißt");
            g.A.Reel(ReelInput.Pull);
            g.Until(() => g.Line().Phase == FishingPhase.Fight, $"{who}: er hängt");
            double near = 99;
            g.Play(() => { if (g.Line() is { Phase: FishingPhase.Fight } l) near = System.Math.Min(near, g.OffHull(l.Bobber)); });
            Assert.Equal(FishingPhase.Landed, g.Line().Phase, $"{who}: an Bord");
            Assert.True(near > 0.1, $"{who}: die Schnur zieht nicht durch den Rumpf ({near:0.00})");
            g.Until(() => g.A.Inventory.CountOf(Fishes.ItemOf(FishKind.Perch)) == 1 && g.Line().Phase == FishingPhase.None, $"{who}: im Gepäck");
            Assert.True(g.A.Aboard?.Seat == seat, $"{who}: sitzt noch da");
            var at = g.Server.BoatsForTest().Single();
            Assert.True(at.Speed == 0 && (at.Position - g.At(5, 0) with { Y = at.Position.Y }).Length < 0.1, $"{who}: das Boot liegt still");
        }
    }

    /// <summary>Kein Schwimmer liegt im Boot: Fällt er hinein, wird eingeholt, beim Einholen nimmt man ihn an der Bordwand heraus.</summary>
    [Test]
    public static void NoFloatLiesInsideAHull()
    {
        using var g = new Pond();
        g.Rod();
        g.Bait(ItemIds.Worm);
        g.Aboard(BoatKind.Barge, 6); // hinten: vor einem liegen mehr als vier Blöcke Boot
        g.Ticks(20);
        g.A.Cast(East, -1.3, 0); // vor die eigenen Füße
        g.Until(() => g.Line().Phase == FishingPhase.Flying, "er fliegt");
        g.Until(() =>
        {
            var l = g.Line();
            Assert.True(l.Phase != FishingPhase.Waiting, $"er schwimmt nicht im Laderaum ({l.Bobber.X - g.At(0, 0).X:0.00}, {l.Bobber.Y - g.Feet.Y:0.00}, {l.Bobber.Z - g.At(0, 0).Z:0.00}; {g.OffHull(l.Bobber):0.00} neben dem Rumpf)");
            return g.Line().Phase == FishingPhase.None;
        }, "wieder eingeholt");
        g.Until(() => g.OffHand() == (ItemIds.Worm, 1), "der Wurm ist wieder da");
        g.Cast(1, pitch: -0.1);
        Assert.True(g.OffHull() > 0.4, "über den Bug hinaus");
        g.A.Reel(ReelInput.Pull);
        double near = 99;
        g.Until(() =>
        {
            var l = g.Line();
            if (l.Phase == FishingPhase.Waiting) near = System.Math.Min(near, g.OffHull(l.Bobber));
            return l.Phase != FishingPhase.Waiting;
        }, "am Bug");
        Assert.True(near is > 0.1 and < 0.6, $"bis an die Bordwand und nicht weiter ({near:0.00})");
        g.Until(() => g.Line().Phase == FishingPhase.None && g.OffHand() == (ItemIds.Worm, 1), "eingeholt, der Wurm ist wieder da");
    }

    /// <summary>Fährt das Boot weg, bleibt der Schwimmer erst zurück, wird ein Stück geschleift und ist dann eingeholt; der Köder geht nicht verloren.</summary>
    [Test]
    public static void RowingAwayEndsTheLine()
    {
        using var g = new Pond();
        var more = new List<(BlockPos, ushort)>();
        for (int dx = PondTo + 1; dx <= 40; dx++)
        for (int dz = -4; dz <= 4; dz++)
        for (int dy = -4; dy <= 4; dy++) more.Add((g.Feet.Offset(dx, dy, dz), dy >= 0 ? BlockIds.Air : dy > -4 && dx < 40 && System.Math.Abs(dz) < 4 ? BlockIds.Water : BlockIds.Stone));
        g.Server.SetBlocks([.. more]);
        g.Until(() => g.A.World.GetBlock(g.Feet.Offset(39, -1, 0)) == BlockIds.Water, "ein langer Arm nach Osten");
        g.Rod();
        g.Bait(ItemIds.Worm);
        var boat = g.Aboard(BoatKind.RowBoat, 5);
        g.Wish = new HelmWish(1, 0);
        g.Until(() => boat.Position.X > g.At(12, 0).X, "ein Stück gerudert");
        g.Wish = default;
        g.Until(() => boat.Speed == 0, "ausgelaufen");
        g.Cast(0.5, yaw: East + System.Math.PI);
        var at = g.Line().Bobber;
        g.Wish = new HelmWish(1, 0);
        double towed = 0;
        g.Until(() =>
        {
            var l = g.Line();
            if (l.Phase == FishingPhase.Waiting) towed = System.Math.Max(towed, (l.Bobber - at).Length);
            return l.Phase == FishingPhase.None;
        }, "eingeholt");
        Assert.True(towed is > 0.5 and < 5, $"er wurde {towed:0.0} Blöcke geschleift");
        Assert.True(boat.Position.X < g.At(38, 0).X, "noch in Fahrt, nicht erst am Ufer");
        g.Until(() => g.OffHand() == (ItemIds.Worm, 1) && g.A.Fishing.Count == 0, "der Wurm ist wieder da");
    }

    /// <summary>Ist das Gepäck voll, liegt der Fisch neben dem Angler.</summary>
    [Test]
    public static void FullPackDropsTheFish()
    {
        using var g = new Pond();
        g.Rod();
        foreach (int i in Luggage.Slots(g.A.Inventory).Skip(1)) g.Server.SetSlotForTest("Anna", i, new ItemStack(ItemIds.StoneChunk, 64));
        g.Bait(ItemIds.Worm);
        g.Bite(FishKind.Herring);
        g.A.Reel(ReelInput.Pull);
        g.Until(() => g.Line().Phase == FishingPhase.Fight, "er hängt");
        g.Server.TireFishForTest("Anna", 0);
        g.Play();
        g.Until(() => g.A.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == Fishes.ItemOf(FishKind.Herring) && (e.Position - g.At(0, 0)).Length < 3.5), "der Hering liegt am Boden");
    }

    /// <summary>Nur ziehen, was auch kommt: Am Hecht reißt die Schnur, Haken und Köder sind weg, die Rute leidet.</summary>
    [Test]
    public static void PullingAgainstAPikeSnapsTheLine()
    {
        using var g = new Pond();
        g.Rod();
        g.Bait(ItemIds.RawMeat);
        int fish = g.Bite(FishKind.Pike, 1.4);
        g.A.Reel(ReelInput.Pull);
        g.Until(() => g.Line().Phase == FishingPhase.Fight, "er hängt");
        float most = 0;
        g.Until(() => { var l = g.Line(); most = System.Math.Max(most, l.Tension); return l.Phase != FishingPhase.Fight; }, "gerissen", 90000);
        Assert.True(most > 0.9f, $"vorher bog sich die Rute ganz durch ({most:0.00})");
        g.Until(() => g.Events.OfType<ClientEvent.FishingChanged>().Any(e => e.Now.Phase == FishingPhase.Lost), "das Spiel hört vom Riss");
        Assert.True(g.Events.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.LineSnap), "es knallt");
        Assert.True(g.Lives(fish) && g.OffHand() == (0, 0), "der Hecht ist frei, das Fleisch ist weg");
        g.Until(() => g.A.Inventory[0].Data > 1, "die Rute leidet mehr als bei einem Fang");
    }

    /// <summary>Lässt man die Schnur nur hängen, schüttelt er den Haken ab; der Schwimmer liegt danach wieder ruhig da.</summary>
    [Test]
    public static void SlackLineLosesTheFish()
    {
        using var g = new Pond();
        g.Rod();
        g.Bait(ItemIds.Worm);
        int fish = g.Bite(FishKind.Perch);
        g.A.Reel(ReelInput.Pull);
        g.Until(() => g.Line().Phase == FishingPhase.Fight, "er hängt");
        g.A.Reel(ReelInput.Slack);
        g.Until(() => g.Line().Phase == FishingPhase.Waiting, "abgeschüttelt", 60000);
        Assert.True(g.Lives(fish) && g.Line() is { Fish: 0, Bait: BaitKind.None }, "frei, der Haken ist blank");
    }

    /// <summary>Zwei Angler an einem Schwarm: Jeder bekommt seinen eigenen Fisch, denselben beißt nie an zwei Haken.</summary>
    [Test]
    public static void TwoAnglersShareAShoal()
    {
        using var g = new Pond(second: true);
        g.Rod();
        g.Rod("Bernd");
        g.Bait(ItemIds.Worm, 5);
        g.Bait(ItemIds.Worm, 5, "Bernd");
        g.Cast();
        g.Cast(name: "Bernd");
        var between = (g.Line().Bobber + g.Line("Bernd").Bobber) * 0.5;
        var shoal = Enumerable.Range(0, 6).Select(i => g.Fish(FishKind.Perch, between - new Vec3d(-1 + i * 0.4, 1.2, 0))).ToHashSet();
        var seen = new HashSet<int>[] { [], [] };
        g.Until(() =>
        {
            int a = g.Line().Fish, b = g.Line("Bernd").Fish;
            Assert.True(a == 0 || a != b, "derselbe Fisch an zwei Ködern");
            if (a != 0) { seen[0].Add(a); Assert.True(!g.Server.LureForTest("Bernd", a), "ein vergebener Fisch lässt sich nicht noch einmal locken"); }
            if (b != 0) seen[1].Add(b);
            return a != 0 && b != 0;
        }, "beide haben einen", 120000);
        Assert.True(seen.All(s => s.All(shoal.Contains)), "aus dem Schwarm");
    }

    // ---------------- Betrug ----------------

    /// <summary>Was das Spiel behauptet, prüft der Server: ohne Rute, zu oft, zu weit, Einholen ohne Schnur, unbekannte Eingaben.</summary>
    [Test]
    public static void CheatsAreIgnored()
    {
        using var g = new Pond();
        g.A.Cast(East, -0.3, 1);
        g.A.Reel(ReelInput.Pull);
        g.Ticks(6);
        Assert.Equal(FishingPhase.None, g.Line().Phase, "ohne Rute kein Wurf");
        g.Rod();
        g.Bait(ItemIds.Worm, 4);
        g.Ticks(20);
        g.A.Cast(East, -0.3, 1e6);
        g.A.Cast(East, -0.3, 1);
        g.A.Cast(East, -0.3, 1);
        g.Until(() => g.Line().Phase == FishingPhase.Waiting, "ein Wurf");
        g.Until(() => g.OffHand() == (ItemIds.Worm, 3), "nur ein Wurm ist weg");
        Assert.True(g.Line().Bobber.X - g.At(0, 0).X < Farthest, "nicht weiter als erlaubt");
        g.A.Reel((ReelInput)77);
        g.A.Reel(ReelInput.Stop);
        g.Until(() => g.Line().Phase == FishingPhase.None, "eingeholt");
        // sofort wieder mit voller Kraft: So schnell kann niemand ausholen. Zählt nur, wenn der Rechner dazwischen nicht trödelt
        g.Ticks(20);
        g.A.Cast(East, -0.3, 1);
        g.Until(() => g.Line().Phase == FishingPhase.Waiting, "ein voller Wurf");
        double full = g.Line().Bobber.X - g.At(0, 0).X;
        bool judged = false;
        for (int i = 0; i < 12 && !judged; i++)
        {
            g.A.Reel(ReelInput.Stop);
            long last = 0;
            g.Until(() => { if (g.Line().Phase == FishingPhase.None) return true; last = g.Server.TickForTest; return false; }, "eingeholt");
            g.A.Cast(East, -0.3, 1);
            g.Until(() => g.Line().Phase != FishingPhase.None, "der nächste Wurf");
            judged = g.Server.TickForTest - last <= 5;
            g.Until(() => g.Line().Phase == FishingPhase.Waiting, "er liegt");
            double now = g.Line().Bobber.X - g.At(0, 0).X;
            if (judged) Assert.True(now < full - 1.5, $"kürzer: {now:0.0} statt {full:0.0}");
        }
        Assert.True(judged, "wenigstens ein Wurf kam schnell genug");
        g.A.Cast(double.NaN, -0.3, 1);
        g.Ticks(4);
        Assert.True(g.Server.PositionForTest("Anna") is null || g.Line().Phase == FishingPhase.Waiting, "keine unendlichen Winkel");
    }

    // ---------------- Reuse ----------------

    /// <summary>Die Reuse steht im Wasser auf dem Grund, nimmt Köder, fängt über Stunden kleine Fische und zeigt es; herausnehmen und abbauen geben alles her.</summary>
    [Test]
    public static void TrapCatchesOverHours()
    {
        using var g = new Pond();
        var spot = g.Feet.Offset(PondFrom, -PondDepth, 0);
        // An einer flachen Stelle erreicht man den Grund: eine Stufe bis zwei unter die Fläche
        g.Server.SetBlocks((spot, BlockIds.Stone), (spot.Offset(0, 1, 0), BlockIds.Stone));
        spot = spot.Offset(0, 2, 0);
        g.Slot("Anna", 0, new ItemStack(BlockIds.FishTrap, 2));
        g.A.RequestPlace(g.Feet.Offset(-1, 0, 0));
        g.Ticks(6);
        Assert.True(!Angling.IsTrap(g.A.World.GetBlock(g.Feet.Offset(-1, 0, 0))), "nicht an Land");
        g.A.RequestPlace(spot);
        g.Until(() => Angling.InWater(g.A.World.GetBlock(spot)), "sie steht");
        Assert.True(BlockRegistry.IsLiquid(g.A.World.GetBlock(spot)) && Angling.FillOf(g.A.World.GetBlock(spot)) == TrapFill.Empty, "leer, und um sie ist Wasser");
        g.Server.AgeTrapForTest(spot, 200);
        Assert.True(g.Server.TrapForTest(spot) is { Length: Angling.TrapSlots } empty && empty.All(x => x.IsEmpty), "ohne Köder fängt sie nichts");

        g.Slot("Anna", 0, new ItemStack(ItemIds.Worm, 9));
        g.A.UseBlock(spot);
        g.Until(() => Angling.FillOf(g.A.World.GetBlock(spot)) == TrapFill.Baited && g.A.Inventory[0].Count == 8, "ein Wurm hinein, man sieht ihn");
        g.A.UseBlock(spot, true);
        g.Until(() => g.A.Inventory[0].Count == 3, "mit Umschalt, so viele wie passen");
        g.Server.AgeTrapForTest(spot, 1);
        Assert.True(g.Server.TrapForTest(spot)[1].IsEmpty, "nicht schon nach einer Stunde");
        g.Server.AgeTrapForTest(spot, 14);
        g.Until(() => Angling.FillOf(g.A.World.GetBlock(spot)) == TrapFill.Some, "nach einem halben Tag ist einer drin");
        g.Server.AgeTrapForTest(spot, 300);
        g.Until(() => Angling.FillOf(g.A.World.GetBlock(spot)) == TrapFill.Full, "nach Tagen ist sie voll");
        var slots = g.Server.TrapForTest(spot);
        Assert.True(slots.Skip(1).All(x => x.Id == ItemIds.RawCrab || Fishes.OfItem(x.Id) is { Length: <= Angling.TrapFishLength }), "nur kleine Fische und Krebse");
        Assert.Equal(2, slots[0].Count, "vier Würmer sind gefressen");

        g.Slot("Anna", 0, ItemStack.Empty);
        g.A.UseBlock(spot);
        g.Until(() => Fishes.All.Sum(f => g.A.Inventory.CountOf(f.Item)) + g.A.Inventory.CountOf(ItemIds.RawCrab) == Angling.TrapCatch, "alle vier Tiere");
        g.Until(() => Angling.FillOf(g.A.World.GetBlock(spot)) == TrapFill.Baited, "der Köder ist noch drin");
        g.A.RequestBreak(spot);
        g.Until(() => g.A.World.GetBlock(spot) == BlockIds.Water, "abgebaut: da ist wieder Wasser");
        g.Until(() => g.A.Entities.Values.Any(e => e.ItemId == ItemIds.Worm) && g.A.Entities.Values.Any(e => e.ItemId == BlockIds.FishTrap), "Köder und Reuse fallen heraus");
    }

    /// <summary>Wo Flusskrebse leben, sitzt manchmal einer in der Reuse: mit Fleisch etwa jeder dritte Fang, mit Würmern jeder siebte.</summary>
    [Test]
    public static void TrapCatchesCrayfishToo()
    {
        using var g = new Pond();
        var spot = g.Feet.Offset(PondFrom + 1, -PondDepth, 0);
        g.Server.SetBlocks((spot, (ushort)(BlockIds.FishTrapWet + 1)));
        double Share(ushort bait)
        {
            int crabs = 0, all = 0;
            for (int round = 0; round < 60; round++)
            {
                for (int i = 1; i < Angling.TrapSlots; i++) g.Server.PutInContainerForTest(spot, i, ItemStack.Empty);
                g.Server.PutInContainerForTest(spot, Angling.TrapBaitSlot, new ItemStack(bait, 6));
                g.Server.AgeTrapForTest(spot, 400);
                var slots = g.Server.TrapForTest(spot);
                crabs += slots.Skip(1).Count(x => x.Id == ItemIds.RawCrab);
                all += slots.Skip(1).Count(x => !x.IsEmpty);
            }
            Assert.True(all > 150, $"sie fängt: {all}");
            return crabs / (double)all;
        }
        double meat = Share(ItemIds.RawMeat), worm = Share(ItemIds.Worm);
        Console.WriteLine($"      Krebse: mit Fleisch {meat:P0}, mit Würmern {worm:P0}");
        Assert.True(System.Math.Abs(meat - Angling.TrapCrab) < 0.12 && worm > 0.04 && worm < meat, $"Krebse: mit Fleisch {meat:P0}, mit Würmern {worm:P0}");
    }

    /// <summary>In Pfützen, unter Eis und in warmem Wasser ohne passende Art bleibt sie leer.</summary>
    [Test]
    public static void TrapNeedsLivingWater()
    {
        using var g = new Pond();
        var spot = g.Feet.Offset(PondFrom + 1, -PondDepth, 0);
        g.Server.SetBlocks((spot, (ushort)(BlockIds.FishTrapWet + 1)));
        g.Server.PutInContainerForTest(spot, Angling.TrapBaitSlot, new ItemStack(ItemIds.Worm, 6));
        g.Server.AirTemperatureForTest = -35; // Alse, Döbel und Silberlachs halten noch -25 Grad aus
        g.Server.AgeTrapForTest(spot, 1);
        g.Server.AgeTrapForTest(spot, 200);
        Assert.True(g.Server.TrapForTest(spot)[1].IsEmpty, "zu kalt für alle");
        g.Server.AirTemperatureForTest = 15;
        // zuschütten bis auf eine Pfütze
        var fill = new List<(BlockPos, ushort)>();
        for (int dx = PondFrom; dx <= PondTo; dx++)
        for (int dz = -PondSide; dz <= PondSide; dz++)
        for (int dy = 1; dy <= PondDepth; dy++)
            if (System.Math.Abs(dx - PondFrom - 1) > 1 || System.Math.Abs(dz) > 1) fill.Add((g.Feet.Offset(dx, -dy, dz), BlockIds.Stone));
        g.Server.SetBlocks([.. fill]);
        g.Server.AgeTrapForTest(spot, 200);
        Assert.True(g.Server.TrapForTest(spot)[1].IsEmpty, "in einer Pfütze lebt nichts");
    }

    /// <summary>Speichern, laden, und die Zeit dazwischen zählt mit.</summary>
    [Test]
    public static void TrapSurvivesSavingAndCatchesUp()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos spot;
        using (var g = new Pond(keep: true))
        {
            dir = g.Dir;
            spot = g.Feet.Offset(PondFrom + 1, -PondDepth, 0);
            g.Server.SetBlocks((spot, (ushort)(BlockIds.FishTrapWet + 1)));
            g.Server.PutInContainerForTest(spot, Angling.TrapBaitSlot, new ItemStack(ItemIds.Worm, 6));
            g.Server.AgeTrapForTest(spot, 0.01);
            g.Ticks(3);
        }
        using (var g = new Pond(dir: dir))
        {
            g.Until(() => g.A.World.GetBlock(spot) is var id && Angling.InWater(id), "sie steht noch");
            Assert.Equal(6, g.Server.TrapForTest(spot)[0].Count, "der Köder ist noch drin");
            g.Server.PassDaysForTest(12);
            g.Until(() => Angling.FillOf(g.A.World.GetBlock(spot)) == TrapFill.Full, "in den Tagen dazwischen hat sie gefangen");
        }
    }

    /// <summary>Im Boot steht die Rute des Fahrgasts steil über dem Vordermann, der Fang hängt neben ihm; wer zur Seite schaut oder frei steht, merkt nichts davon.</summary>
    [Test]
    public static void TheRodPassesWhoSitsInFront()
    {
        var seats = Boats.Get(BoatKind.RowBoat).Seats;
        for (double yaw = -System.Math.PI; yaw < System.Math.PI; yaw += 0.05)
        {
            double past = RodMotion.Past(seats[1], yaw, seats[0]), off = System.Math.Abs(System.Math.IEEERemainder(yaw + past, 2 * System.Math.PI)); // der Vordermann sitzt bei 0
            Assert.True(off > 0.7 && System.Math.Abs(past) < 1, $"Blick {yaw:0.00}: {past:0.00} daneben, {off:0.00} am Vordermann vorbei");
            double way = RodMotion.InTheWay(seats[1], yaw, seats[0]);
            if (System.Math.Abs(yaw) > 1.3) Assert.True(past == 0 && way == 0, $"Blick {yaw:0.00}: niemand im Weg");
            if (System.Math.Abs(yaw) < 0.4) Assert.Equal(1.0, way, $"Blick {yaw:0.00}: genau im Weg");
        }
        Assert.Equal(0.0, RodMotion.InTheWay(default, 0, new Vec3d(0, 0, -3)), "wer weiter weg ist, stört nicht");
        foreach (var phase in new[] { FishingPhase.None, FishingPhase.Waiting, FishingPhase.Fight, FishingPhase.Landed })
        {
            var rod = new RodMotion { Over = 1 };
            for (int i = 0; i < 100; i++) rod.Step(0.03, phase, 0, false, 0, (0, 0));
            Assert.True(System.Math.Abs(rod.Lean) < 0.25f, $"{phase}: steil ({rod.Lean:0.00})");
        }
    }

    /// <summary>Die Rute im Bild: Je stärker der Zug, desto krummer; losgelassen steht sie wieder gerade, auch nach einem langen Ruckler.</summary>
    [Test]
    public static void RodBendsWithTheLine()
    {
        float Bent(double tension, double delta)
        {
            var rod = new RodMotion();
            for (double t = 0; t < 3; t += delta) rod.Step(delta, FishingPhase.Fight, 0, true, tension, (0, -0.9));
            return rod.BendAmount;
        }
        var bends = new[] { 0, 0.25, 0.5, 0.75, 1 }.Select(x => Bent(x, 1 / 60.0)).ToArray();
        for (int i = 1; i < bends.Length; i++) Assert.True(bends[i] > bends[i - 1] + 0.1f, $"mehr Zug, mehr Biegung: {string.Join(" ", bends)}");
        Assert.True(System.Math.Abs(Bent(0.75, 1 / 240.0) - Bent(0.75, 0.2)) < 0.05f, "gleich bei jeder Bildrate");

        var hand = new RodMotion();
        for (int i = 0; i < 60; i++) hand.Step(1 / 60.0, FishingPhase.None, i / 60.0, false, 0, (0, 0));
        Assert.True(hand.Lean < -0.3f, $"ausgeholt zeigt sie nach hinten: {hand.Lean}");
        hand.Throw();
        hand.Step(0.15, FishingPhase.None, 0, false, 0, (0, 0));
        Assert.True(hand.Lean > 0.9f && hand.BendAmount > 0.1f, $"der Wurf geht nach vorn, die Spitze hinkt nach: {hand.Lean} {hand.BendAmount}");
        hand.Step(5, FishingPhase.None, 0, false, 0, (0, 0));
        for (int i = 0; i < 180; i++) hand.Step(1 / 60.0, FishingPhase.None, 0, false, 0, (0, 0));
        Assert.True(System.Math.Abs(hand.Lean - RodMotion.Rest) < 0.02f && hand.BendAmount < 0.02f, $"danach ruht sie gerade: {hand.Lean} {hand.BendAmount}");
    }
}
