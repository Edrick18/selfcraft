using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Pond = Selfcraft.Tests.AnglingTests.Pond;

namespace Selfcraft.Tests;

/// <summary>
/// Die Ruten späterer Epochen: der Kampf je Rute, Art und Hand (gerechnet), dann am Teich der <see cref="AnglingTests"/> Blinker, Bremse und
/// Grundangeln am laufenden Server, gemessen in seinen Takten.
/// </summary>
public static class RodTests
{
    private const double Dt = 0.05, East = -System.Math.PI / 2;

    private static RodDef Rod(ushort item) => Angling.RodOf(item)!;
    private static readonly RodDef Stick = Rod(ItemIds.StickRod), Ring = Rod(ItemIds.RingRod), Gear = Rod(ItemIds.GearRod), Ledger = Rod(ItemIds.LedgerRod);

    // ---------------- Der Kampf ----------------

    /// <summary>Eine Hand: so viele Takte reagiert sie zu spät, und diesen Anteil der Schübe verschläft sie und zieht durch.</summary>
    private sealed record Hand(int Delay, double Misses);

    private static readonly Hand Clumsy = new(18, 0.4), Fair = new(10, 0.12), Good = new(5, 0), Yank = new(0, 1);

    /// <summary>Anteil gelandeter Fische nach üblichen Würfen; Größen wie im Wasser.</summary>
    private static double Landed(RodDef rod, FishKind kind, Hand hand)
    {
        const int Fish = 300;
        int landed = 0;
        for (int n = 0; n < Fish; n++)
        {
            Random rng = new(1000 * (int)kind + n), own = new(77 + n);
            double cast = Angling.Reach(rod, 0.4 + 0.6 * rng.NextDouble(), -0.3) + 0.7, down = Angling.CastDrop + (rod.Ground ? 4 : 1);
            double distance = System.Math.Sqrt(cast * cast + down * down), size = 0.75 + (rng.NextDouble() + rng.NextDouble()) * 0.25;
            var fight = new LineFight(rod, Fishes.Get(kind), size, distance, rng);
            var past = new Queue<(double Load, bool Surging)>();
            bool asleep = false, was = false;
            FightEnd end = FightEnd.None;
            for (int i = 0; i < 20 * 300 && end == FightEnd.None; i++)
            {
                past.Enqueue((fight.Load, fight.Surging));
                var seen = past.Count > hand.Delay ? past.Dequeue() : (Load: 0.3, Surging: false);
                if (seen.Surging && !was) asleep = own.NextDouble() < hand.Misses;
                was = seen.Surging;
                bool give = (seen.Surging && seen.Load > 0.5 || seen.Load > 0.85) && !asleep && hand.Misses < 1;
                end = fight.Step(Dt, give ? ReelInput.Slack : ReelInput.Pull, distance);
                distance = System.Math.Max(0.5, distance + fight.Speed * Dt);
            }
            if (end == FightEnd.Landed) landed++;
        }
        return (double)landed / Fish;
    }

    /// <summary>Hecht und Wels: am Angelstock ein Wagnis, an der Ringrute mit Geschick, an der Rollenrute sicher, wenn man mitspielt.</summary>
    [Test]
    public static void EveryRodMakesTheBigFishEasier()
    {
        double pike = Landed(Stick, FishKind.Pike, Fair), ring = Landed(Ring, FishKind.Pike, Fair);
        Assert.True(pike is > 0.25 and < 0.75, $"Hecht am Angelstock, mittlere Hand: {pike:P0}");
        Assert.True(Landed(Stick, FishKind.Pike, Clumsy) < 0.2, "Hecht am Angelstock, ungeschickt");
        Assert.True(ring >= 0.85 && Landed(Ring, FishKind.Pike, Clumsy) < 0.85, $"Hecht an der Ringrute: mittel {ring:P0}, ungeschickt {Landed(Ring, FishKind.Pike, Clumsy):P0}");
        Assert.True(Landed(Gear, FishKind.Pike, Fair) >= 0.95 && Landed(Gear, FishKind.Pike, Clumsy) >= 0.85, "Hecht an der Rollenrute");
        double[] wels = [.. Angling.Rods.Select(r => Landed(r, FishKind.Catfish, Good))];
        Assert.True(wels[0] <= 0.08 && wels[1] is > 0.2 and < 0.7 && wels[2] >= 0.9 && wels[3] >= 0.95, $"Wels, gute Hand: {string.Join(", ", wels.Select(x => x.ToString("P0")))}");
    }

    /// <summary>Langweilig wird keine: Wer nur zieht, verliert auch mit Bremse noch den Wels, und Mitspielen lohnt sich immer.</summary>
    [Test]
    public static void PullingBlindlyIsNeverBest()
    {
        foreach (var rod in Angling.Rods)
        {
            double yank = Landed(rod, FishKind.Catfish, Yank), good = Landed(rod, FishKind.Catfish, Good);
            Assert.True(yank < 0.35 && (rod == Stick || yank < good - 0.2), $"{rod.Name}: nur gezogen {yank:P0}, gut gespielt {good:P0}");
        }
        Assert.True(Landed(Gear, FishKind.Pike, Yank) < Landed(Gear, FishKind.Pike, Good), "auch am Hecht");
        foreach (var rod in Angling.Rods)
            foreach (var kind in new[] { FishKind.Perch, FishKind.Trout, FishKind.Herring })
                Assert.True(Landed(rod, kind, Fair) >= 0.97, $"{rod.Name}: {Fishes.Get(kind).Name} ist leicht");
    }

    /// <summary>Auch die Ausführungen neben der Leiter (<see cref="Angling.More"/>) verlangen Geschick, und jede kann etwas anderes besser als die Rute ihrer Zeit.</summary>
    [Test]
    public static void EveryOtherRodIsGoodAtSomethingElse()
    {
        foreach (var rod in Angling.More)
        {
            double yank = Landed(rod, FishKind.Catfish, Yank), good = Landed(rod, FishKind.Catfish, Good);
            Assert.True(yank < 0.35 && yank < good - 0.2, $"{rod.Name}: nur gezogen {yank:P0}, gut gespielt {good:P0}");
            foreach (var kind in new[] { FishKind.Perch, FishKind.Trout, FishKind.Herring })
                Assert.True(Landed(rod, kind, Fair) >= 0.97, $"{rod.Name}: {Fishes.Get(kind).Name} ist leicht");
        }
        RodDef pole = Angling.More[0], winch = Angling.More[1], power = Angling.More[2], carbon = Angling.More[3];
        Assert.True(pole.Reel > Ring.Reel && pole.Line < Ring.Line && !pole.Spins, "Stipprute: schnell, aber kurz und ohne Blinker");
        Assert.True(winch.Line > Ring.Line && winch.Strength > Ring.Strength && winch.Brake == 0, "Haspelrute: mehr Schnur, hält mehr");
        Assert.True(power.Reel > Angling.Rods.Max(r => r.Reel), "Elektrorute: holt am schnellsten ein");
        Assert.True(carbon.Line > Angling.Rods.Max(r => r.Line) && carbon.Strength > Gear.Strength && carbon.Reel > Gear.Reel, "Karbonrute: weiter, stärker und schneller als die Rollenrute");
    }

    /// <summary>Die Bremse: Hält man nur fest, läuft Schnur ab, statt zu reißen. Ist sie zu Ende, oder kurbelt man lange dagegen, reißt sie doch.</summary>
    [Test]
    public static void TheBrakeGivesLineInsteadOfSnapping()
    {
        // Ein Fisch, der gleichmäßig mit fester Hand davonzieht: Der Abstand wächst
        (FightEnd End, double Line, double Most, bool Slipped, double Seconds) Drag(RodDef rod, ReelInput input, double speed, double size)
        {
            var fight = new LineFight(rod, Fishes.Get(FishKind.Catfish), size, 6, new Random(3));
            double distance = 6, most = 0;
            bool slipped = false;
            for (int i = 0; i < 2000; i++)
            {
                var end = fight.Step(Dt, input, distance);
                most = System.Math.Max(most, fight.Load);
                slipped |= fight.Slipping;
                distance += System.Math.Max(fight.Speed, speed) * Dt;
                if (end != FightEnd.None) return (end, fight.Line, most, slipped, i * Dt);
            }
            return (FightEnd.None, fight.Line, most, slipped, 100);
        }
        var held = Drag(Gear, ReelInput.Rest, 0.5, 1);
        Assert.True(held.Slipped && held.End == FightEnd.Snapped && held.Line > Gear.Line - 0.01, $"festgehalten: erst am Ende der Schnur ({held.Line:0.0} von {Gear.Line:0}) ist Schluss");
        var stick = Drag(Stick, ReelInput.Rest, 0.5, 1);
        Assert.True(!stick.Slipped && stick.End == FightEnd.Snapped && stick.Line < 7, $"ohne Bremse reißt sie gleich: {stick.Line:0.0}");
        Assert.True(held.Seconds > stick.Seconds * 3, "mit Bremse bleibt viel Zeit");
        var cranked = Drag(Gear, ReelInput.Pull, 0.5, 1.3);
        Assert.True(cranked is { End: FightEnd.Snapped, Seconds: > 1.5 } && cranked.Line < Gear.Line - 1, $"dagegen gekurbelt: nach {cranked.Seconds:0.0} s durchgescheuert, bei {cranked.Line:0.0} Blöcken");
    }

    // ---------------- Regeln ----------------

    /// <summary>Jede Rute kann etwas, das die vorige nicht kann; Blinker nur mit Ringen, und in die Reuse gehört er nicht.</summary>
    [Test]
    public static void EachRodAddsSomething()
    {
        Assert.True(!Stick.Rings && Stick.Brake == 0 && !Stick.Ground && Stick.Stray == 0, "der Angelstock ist geblieben, wie er war");
        Assert.True(Ring.Spins && Ring.Brake == 0, "Ringrute: Blinker");
        Assert.True(Gear.Spins && Gear.Brake > 0 && !Gear.Ground, "Rollenrute: Bremse");
        Assert.True(Ledger is { Ground: true, Spins: false, Brake: > 0, Stray: > 0 }, "Grundrute: Grund");
        foreach (var (a, b) in Angling.Rods.Zip(Angling.Rods.Skip(1)))
            Assert.True(b.Epoch > a.Epoch && b.Line > a.Line && b.Strength > a.Strength && b.Uses > a.Uses && b.Look != a.Look, $"{b.Name} ist mehr als {a.Name}");
        Assert.True(Gear.Reel > Ring.Reel && Ring.Reel > Stick.Reel && Ledger.Reel < Gear.Reel, "Einholen");

        foreach (ushort item in new[] { ItemIds.CopperSpinner, ItemIds.BronzeSpinner })
        {
            var bait = Angling.BaitOf(item);
            Assert.True(Angling.IsSpinner(bait) && !Angling.FitsTrap(item), $"{ItemRegistry.Get(item).Name}: Kunstköder, nichts für die Reuse");
            Assert.True(Angling.BaitFor(Stick, item) == BaitKind.None && Angling.BaitFor(Ledger, item) == BaitKind.None, "nicht am Angelstock, nicht am Grund");
            Assert.True(Angling.BaitFor(Ring, item) == bait && Angling.BaitFor(Gear, item) == bait, "an Ringen");
            Assert.True(Angling.RigOf(Ring, bait) == AnglingRig.Spinner && Angling.BaitIn(Angling.LookOf(bait, FishKind.Pike, 1.2)) == bait, "geht übers Netz");
            foreach (var f in Fishes.All)
            {
                double chases = Angling.Chases(f.Kind, bait);
                bool hunts = f.Kind is FishKind.Perch or FishKind.Pike or FishKind.Trout or FishKind.Salmon or FishKind.Cod or FishKind.Mackerel or FishKind.Tuna
                    or FishKind.BlackCrappie or FishKind.YellowPerch or FishKind.BlackPiranha or FishKind.RedPiranha or FishKind.RainbowTrout
                    or FishKind.LargemouthBass or FishKind.SmallmouthBass or FishKind.ChainPickerel or FishKind.CohoSalmon or FishKind.Walleye
                    or FishKind.Arapaima or FishKind.GiantArapaima or FishKind.Hake or FishKind.Pollock or FishKind.Barracuda or FishKind.Grouper
                    or FishKind.PinkSalmon or FishKind.Amberjack or FishKind.MahiMahi;
                bool barely = f.Kind is FishKind.Catfish or FishKind.ChannelCatfish or FishKind.WhiteSheatfish;
                Assert.True(hunts ? chases >= 0.4 : barely ? chases is > 0 and < 0.2 : chases == 0, $"{f.Name}: {chases}");
            }
            Assert.True(ItemCatalog.RecipesFor(item).Any() && Modern.Help(item).Length > 40 && Models.ModernItem(item).Count >= 8, $"{ItemRegistry.Get(item).Name}: Rezept, Hilfe, Form");
        }
        Assert.True(Angling.FitsTrap(ItemIds.Worm) && !Angling.FitsTrap(ItemIds.Stick) && Angling.Chases(FishKind.Pike, BaitKind.Worm) == 0, "Würmer bleiben Würmer");
        Assert.True(Angling.RigOf(Stick, BaitKind.Worm) == AnglingRig.Float && Angling.RigOf(Ledger, BaitKind.Worm) == AnglingRig.Ground, "Schwimmer und Senkblei");
    }

    /// <summary>Jede Rute hat eigene Glieder und Teile: Ringe, Rolle mit Kurbel, und nur die Grundrute ein Glöckchen.</summary>
    [Test]
    public static void EveryRodHasItsOwnForm()
    {
        var forms = Angling.Rods.Select(r => (r, f: Models.RodFormOf(r.Look))).ToArray();
        foreach (var (rod, form) in forms)
        {
            Assert.True(Enumerable.Range(0, form.Joints).All(j => form.Joint(j).Count > 2), $"{rod.Name}: Glieder");
            Assert.True(form.Parts.All(p => p.Joint < form.Joints && p.Boxes.Count > 3), $"{rod.Name}: Teile");
            Assert.Equal(rod.Ground, form.Parts.Any(p => p.Piece == RodPiece.Bell), $"{rod.Name}: Glöckchen");
            Assert.Equal(rod.Brake > 0, form.Parts.Any(p => p.Piece == RodPiece.Crank), $"{rod.Name}: Kurbel");
            float reach = form.Joints * form.JointLength;
            Assert.True(reach is > 24 and < 45, $"{rod.Name}: {reach:0} Pixel lang");
        }
        Assert.Equal(forms.Length, forms.Select(x => Models.ModernItem(x.r.Item).Count).Distinct().Count(), "vier verschiedene Gegenstände");
    }

    // ---------------- Blinker ----------------

    /// <summary>Den Blinker in Zügen führen, bis <paramref name="done"/> gilt oder er eingeholt ist.</summary>
    private static bool Work(Pond g, Func<bool> done, int pull = 12, int pause = 9)
    {
        bool ok = false;
        long from = g.Server.TickForTest;
        var last = ReelInput.Rest;
        g.Until(() =>
        {
            if (ok = done()) return true;
            if (g.Line().Phase is FishingPhase.None or FishingPhase.Flying) return true;
            var want = (g.Server.TickForTest - from) % (pull + pause) < pull ? ReelInput.Pull : ReelInput.Rest;
            if (want != last) g.A.Reel(last = want);
            return false;
        }, "Blinker geführt", 120000);
        g.A.Reel(ReelInput.Rest);
        return ok;
    }

    private static void Spin(Pond g, ushort rod, ushort spinner = ItemIds.CopperSpinner)
    {
        g.Slot("Anna", 0, new ItemStack(rod, 1));
        g.Bait(spinner);
    }

    private static void HaulIn(Pond g)
    {
        g.A.Reel(ReelInput.Stop);
        g.Until(() => g.Line().Phase == FishingPhase.None, "eingeholt");
        g.A.Reel(ReelInput.Rest);
    }

    /// <summary>Er sinkt, steigt beim Einholen, lockt nur in Bewegung und nur Räuber; danach liegt er wieder in der Nebenhand.</summary>
    [Test]
    public static void SpinnerLuresOnlyHuntersAndOnlyWhenMoving()
    {
        using var g = new Pond();
        Spin(g, ItemIds.RingRod);
        g.Cast(1);
        double top = g.Line().Bobber.Y;
        Assert.True(g.Line().Bait == BaitKind.Spinner && g.OffHand() == (0, 0), "er hängt an der Schnur");
        var at = g.Line().Bobber;
        var tame = Enumerable.Range(0, 3).Select(i => g.Fish(i == 0 ? FishKind.Carp : FishKind.Herring, at - new Vec3d(2 + i, 1.5, i - 1))).ToArray();
        var hunters = Enumerable.Range(0, 3).Select(i => g.Fish(FishKind.Perch, at - new Vec3d(1 + i, 1.5, 1.5 - i))).ToArray();
        g.Ticks(100, () => Assert.Equal(0, g.Line().Fish, "still lockt er niemanden"));
        Assert.True(g.Line().Bobber.Y < top - 1.5, $"er ist gesunken: {top - g.Line().Bobber.Y:0.0}");
        double deep = g.Line().Bobber.Y;
        int came = 0;
        for (int cast = 0; cast < 6 && came == 0; cast++)
        {
            if (cast > 0) g.Cast(1);
            Work(g, () => (came = g.Line().Fish) != 0);
            if (cast == 0) Assert.True(came != 0 || g.Line().Bobber.Y > deep, "beim Einholen steigt er");
        }
        Assert.True(hunters.Contains(came) && !tame.Contains(came), "ein Barsch zieht ihm nach");
        HaulIn(g);
        g.Until(() => g.OffHand() == (ItemIds.CopperSpinner, 1), "er wird nicht verbraucht");

        g.Server.RemoveFishesForTest();
        g.Cast(1);
        at = g.Line().Bobber;
        for (int i = 0; i < 6; i++) g.Fish(i % 2 == 0 ? FishKind.Carp : FishKind.Herring, at - new Vec3d(1 + i * 0.7, 1.5, i % 3 - 1));
        Assert.True(!Work(g, () => g.Line().Fish != 0), "Karpfen und Hering lässt er kalt");
    }

    /// <summary>Stur durchgekurbelt holt der Fisch ihn nie ein, stehen gelassen verliert er die Lust, in Zügen geführt packt er hart zu.</summary>
    [Test]
    public static void SpinnerWantsPullsAndPauses()
    {
        using var g = new Pond();
        int fish;
        foreach (var (rod, kind) in new[] { (ItemIds.GearRod, FishKind.Pike), (ItemIds.RingRod, FishKind.Perch) })
        {
            Spin(g, rod);
            g.Cast(rod == ItemIds.GearRod ? 0.7 : 1);
            fish = g.Fish(kind, g.Line().Bobber + new Vec3d(2.2, -1.0, 0.5));
            Assert.True(g.Server.LureForTest("Anna", fish), "er sieht ihn");
            g.A.Reel(ReelInput.Pull);
            double nearest = 99, half = Fishes.Get(kind).Length / 2;
            long from = g.Server.TickForTest;
            g.Until(() =>
            {
                var l = g.Line();
                Assert.True(l.Phase is not (FishingPhase.Bite or FishingPhase.Fight), "stur gekurbelt beißt keiner");
                if (l.Fish == fish && g.Server.FishesForTest().FirstOrDefault(f => f.Id == fish) is { } f) nearest = System.Math.Min(nearest, (f.At - l.Bobber).Length - half);
                return l.Phase is FishingPhase.None or FishingPhase.Flying;
            }, "am Ufer dreht er ab");
            Assert.True(nearest is > 0.5 and < 1.4, $"{Rod(rod).Name}: das Maul blieb {nearest:0.00} hinter der Öse, {g.Server.TickForTest - from} Takte lang");
            g.A.Reel(ReelInput.Rest);
            g.Until(() => g.OffHand() == (ItemIds.CopperSpinner, 1), "wieder da");
        }

        g.Cast(1);
        fish = g.Fish(FishKind.Perch, g.Line().Bobber + new Vec3d(2.8, -1.2, 0));
        Assert.True(g.Server.LureForTest("Anna", fish), "er sieht ihn");
        g.Ticks(50);
        Assert.Equal(0, g.Line().Fish, "nach zweieinhalb Sekunden Stillstand ist er weg");
        HaulIn(g);

        bool bit = false;
        for (int cast = 0; cast < 4 && !bit; cast++)
        {
            g.Until(() => g.OffHand() == (ItemIds.CopperSpinner, 1), "wieder da");
            g.Cast(1);
            fish = g.Fish(FishKind.Perch, g.Line().Bobber + new Vec3d(1, -0.8, 0));
            Assert.True(g.Server.LureForTest("Anna", fish), "er sieht ihn");
            bit = Work(g, () => g.Line().Phase is FishingPhase.Bite or FishingPhase.Fight);
        }
        Assert.True(bit, "in Zügen geführt beißt er");
        Assert.True(!g.Events.OfType<ClientEvent.FishingChanged>().Any(e => e.Now.Phase == FishingPhase.Nibble), "ohne Zupfen");
        g.A.Reel(ReelInput.Pull);
        g.Until(() => g.Line().Phase == FishingPhase.Fight, "er hängt");
        Assert.Equal(BaitKind.Spinner, g.Line().Bait, "den Blinker hat er im Maul");
        g.Play();
        Assert.Equal(FishingPhase.Landed, g.Line().Phase, "an Land");
        g.Until(() => g.A.Inventory.CountOf(Fishes.ItemOf(FishKind.Perch)) == 1 && g.OffHand() == (ItemIds.CopperSpinner, 1), "Fisch im Gepäck, Blinker zurück");
        Assert.Equal(1, g.A.Inventory[0].Data, "die Rute ist einmal benutzt");
    }

    /// <summary>Reißt die Schnur, ist der Blinker mit weg. Zu spät angeschlagen, spuckt der Fisch ihn aus.</summary>
    [Test]
    public static void SpinnerIsLostOnlyWhenTheLineSnaps()
    {
        using var g = new Pond();
        Spin(g, ItemIds.RingRod, ItemIds.BronzeSpinner);
        bool bit = false;
        int fish = 0;
        for (int cast = 0; cast < 6 && !bit; cast++)
        {
            g.Until(() => g.OffHand() == (ItemIds.BronzeSpinner, 1), "wieder da");
            g.Server.RemoveFishesForTest();
            g.Cast(1);
            fish = g.Fish(FishKind.Catfish, g.Line().Bobber + new Vec3d(1.6, -1.4, 0), 1.2);
            Assert.True(g.Server.LureForTest("Anna", fish), "er sieht ihn");
            bit = Work(g, () => g.Line().Phase is FishingPhase.Bite or FishingPhase.Fight);
        }
        Assert.True(bit, "der Wels packt zu");
        if (g.Line().Phase == FishingPhase.Bite)
        {
            g.Until(() => g.Line().Phase != FishingPhase.Bite, "nicht angeschlagen");
            Assert.True(g.Line() is { Phase: FishingPhase.Waiting, Fish: 0, Bait: BaitKind.BronzeSpinner }, "er lässt los, der Blinker bleibt");
            g.Until(() => g.A.Entities.TryGetValue(fish, out var e) && (e.Position - g.Line().Bobber).Length > 2, "und flieht");
            HaulIn(g);
            bit = false;
            for (int cast = 0; cast < 6 && !bit; cast++)
            {
                g.Until(() => g.OffHand() == (ItemIds.BronzeSpinner, 1), "wieder da");
                g.Server.RemoveFishesForTest();
                g.Cast(1);
                fish = g.Fish(FishKind.Catfish, g.Line().Bobber + new Vec3d(1.6, -1.4, 0), 1.2);
                Assert.True(g.Server.LureForTest("Anna", fish), "er sieht ihn");
                bit = Work(g, () => g.Line().Phase is FishingPhase.Bite or FishingPhase.Fight);
            }
        }
        g.A.Reel(ReelInput.Pull);
        g.Until(() => g.Line().Phase == FishingPhase.Fight, "er hängt");
        g.Until(() => g.Line().Phase != FishingPhase.Fight, "nur gezogen: gerissen", 90000);
        g.Until(() => g.Events.OfType<ClientEvent.FishingChanged>().Any(e => e.Now.Phase == FishingPhase.Lost), "das Spiel hört vom Riss");
        g.Ticks(10);
        Assert.True(g.OffHand() == (0, 0) && g.A.Inventory.CountOf(ItemIds.BronzeSpinner) == 0, "der Blinker ist weg");
    }

    /// <summary>Am Angelstock und an der Grundrute bleibt der Blinker in der Hand, am Haken hängt nichts; die Reuse nimmt ihn auch nicht.</summary>
    [Test]
    public static void SpinnerNeedsRings()
    {
        using var g = new Pond();
        foreach (ushort rod in new[] { ItemIds.StickRod, ItemIds.LedgerRod })
        {
            Spin(g, rod);
            g.Cast(0.3);
            Assert.True(g.Line().Bait == BaitKind.None && g.OffHand() == (ItemIds.CopperSpinner, 1), $"{ItemRegistry.Get(rod).Name}: blanker Haken");
            HaulIn(g);
        }
        var spot = g.Feet.Offset(2, -2, 0);
        g.Server.SetBlocks((spot.Offset(0, -1, 0), BlockIds.Stone), (spot, Angling.WithFill(BlockIds.FishTrap, TrapFill.Empty)));
        g.Until(() => Angling.InWater(g.A.World.GetBlock(spot)), "die Reuse steht");
        g.Slot("Anna", 0, new ItemStack(ItemIds.CopperSpinner, 3));
        g.A.UseBlock(spot);
        g.Ticks(8);
        Assert.True(g.A.Inventory[0].Count == 3 && Angling.FillOf(g.A.World.GetBlock(spot)) == TrapFill.Empty, "nichts für die Reuse");
    }

    // ---------------- Bremse am Server ----------------

    /// <summary>An der Rollenrute gewinnt der Wels Strecke, und die Schnur hält; ohne Bremse wäre sie gerissen.</summary>
    [Test]
    public static void TheReelLetsLineRunInTheGame()
    {
        using var g = new Pond();
        g.Slot("Anna", 0, new ItemStack(ItemIds.GearRod, 1));
        g.Bait(ItemIds.RawMeat);
        g.Bite(FishKind.Catfish, 1.1);
        g.A.Reel(ReelInput.Pull);
        g.Until(() => g.Line().Phase == FishingPhase.Fight, "er hängt");
        g.A.Reel(ReelInput.Rest); // nur festhalten
        double first = g.Server.FightForTest("Anna")!.Value.Line, longest = first, most = 0;
        bool slipped = false;
        g.Ticks(100, () =>
        {
            if (g.Server.FightForTest("Anna") is not { } f) return;
            (longest, most) = (System.Math.Max(longest, f.Line), System.Math.Max(most, f.Load));
            slipped |= f.Slipping;
        });
        Assert.True(slipped && longest > first + 1, $"die Schnur lief ab: {first:0.0} auf {longest:0.0}");
        Assert.True(most < 1 && g.Line().Phase == FishingPhase.Fight, $"sie hält ({most:0.00})");
    }

    // ---------------- Grundangeln ----------------

    /// <summary>Das Senkblei liegt am Grund, der Biss läutet das Glöckchen statt zu plumpsen, und ein großer Wels kommt an Land.</summary>
    [Test]
    public static void GroundBaitLiesOnTheBottomAndRings()
    {
        using var g = new Pond(second: true);
        g.Slot("Anna", 0, new ItemStack(ItemIds.LedgerRod, 1));
        g.Bait(ItemIds.RawMeat);
        g.Cast(0.2);
        double bottom = g.Feet.Y - 4;
        g.Until(() => g.Line().Bobber.Y < bottom + 0.15, "es liegt am Grund");
        var at = g.Line().Bobber;
        g.Ticks(40);
        Assert.True((g.Line().Bobber - at).Length < 0.02, "und bleibt da liegen");
        g.Until(() => g.B!.Fishing.TryGetValue(g.A.PlayerId, out var s) && g.B.Entities.TryGetValue(s.BobberId, out var e) && e.ItemId == ItemIds.LedgerRod
            && Angling.BaitIn(e.Count) == BaitKind.Meat && (e.Position - at).Length < 0.1, "Bernd sieht dasselbe: Rute, Köder, Ort");
        g.Events.Clear();
        int fish = g.Fish(FishKind.Catfish, at + new Vec3d(-2, 1, 0.5), 1.3);
        Assert.True(g.Server.LureForTest("Anna", fish), "der Wels riecht ihn");
        g.Until(() => g.Line().Phase == FishingPhase.Bite, "er beißt", 60000);
        Assert.True((g.Line().Bobber - at).Length < 0.02, "das Blei liegt noch am Grund");
        List<Sound> Heard() => [.. g.Events.OfType<ClientEvent.SoundPlayed>().Select(e => e.Sound)];
        g.Until(() => Heard().Contains(Sound.BellSoft) && Heard().Contains(Sound.BellLoud), "erst leise, dann laut geläutet");
        Assert.True(!Heard().Contains(Sound.BobberNibble) && !Heard().Contains(Sound.BobberDive), "kein Schwimmer zu hören");
        g.A.Reel(ReelInput.Pull);
        g.Until(() => g.Line().Phase == FishingPhase.Fight, "er hängt");
        g.Play();
        Assert.Equal(FishingPhase.Landed, g.Line().Phase, "an Land");
        g.Until(() => g.A.Inventory.CountOf(Fishes.ItemOf(FishKind.Catfish)) == 1, "Wels im Gepäck");
    }

    /// <summary>Am Schwimmer läutet nichts; eingeholt kommt das Blei schräg herauf, über eine Kante hinweg und ans Ufer.</summary>
    [Test]
    public static void SinkerComesUpAndFloatsNeverRing()
    {
        using var g = new Pond();
        g.Slot("Anna", 0, new ItemStack(ItemIds.LedgerRod, 1));
        g.Bait(ItemIds.Worm);
        // eine Stufe quer durch den Teich, zwei hoch
        g.Server.SetBlocks([.. Enumerable.Range(-6, 13).SelectMany(z => Enumerable.Range(0, 2).Select(y => (g.Feet.Offset(6, -4 + y, z), BlockIds.Stone)))]);
        g.Cast(0.25);
        g.Until(() => g.Line().Bobber.Y < g.Feet.Y - 3.8, "hinter der Stufe am Grund");
        Assert.True(g.Line().Bobber.X > g.Feet.X + 7, "hinter der Stufe");
        g.A.Reel(ReelInput.Pull);
        g.Until(() =>
        {
            var l = g.Line();
            var cell = l.Bobber.ToBlockPos();
            Assert.True(l.Phase != FishingPhase.Waiting || BlockRegistry.IsLiquid(g.A.World.GetBlock(cell)), $"nie im Stein ({cell})");
            return l.Phase == FishingPhase.None;
        }, "eingeholt");
        g.A.Reel(ReelInput.Rest);
        g.Until(() => g.OffHand() == (ItemIds.Worm, 1), "der Wurm ist wieder da");

        g.Events.Clear();
        foreach (ushort rod in new[] { ItemIds.RingRod, ItemIds.GearRod })
        {
            g.Slot("Anna", 0, new ItemStack(rod, 1));
            g.Bait(ItemIds.Worm);
            g.Server.RemoveFishesForTest();
            g.Bite(FishKind.Perch);
            HaulIn(g);
        }
        Assert.True(!g.Events.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound is Sound.BellSoft or Sound.BellLoud), "am Schwimmer läutet nichts");
    }

    /// <summary>Am Grund beißen Bodenfische und große lieber, kleine selten: Im Mittel sind die Fische größer.</summary>
    [Test]
    public static void BottomFishAreBigger()
    {
        var rng = new Random(5);
        foreach (var kind in new[] { FishKind.Catfish, FishKind.Cod, FishKind.Carp })
        {
            var def = Fishes.Get(kind);
            double all = 0, bites = 0, weight = 0;
            const int N = 4000;
            for (int i = 0; i < N; i++)
            {
                double size = 0.75 + (rng.NextDouble() + rng.NextDouble()) * 0.25 + (rng.NextDouble() < 0.08 ? 0.25 : 0), taste = Angling.GroundTaste(def, size);
                all += size / N;
                (bites, weight) = (bites + size * taste, weight + taste);
            }
            Assert.True(weight / N > 1.4, $"{def.Name}: beißt am Grund öfter ({weight / N:0.0}-fach)");
            Assert.True(bites / weight > all + 0.05, $"{def.Name}: im Mittel {bites / weight:0.00} statt {all:0.00}");
        }
        Assert.True(Angling.GroundTaste(Fishes.Get(FishKind.Perch), 0.8) < 0.1, "ein kleiner Barsch traut sich kaum");

        using var g = new Pond();
        g.Slot("Anna", 0, new ItemStack(ItemIds.LedgerRod, 1));
        g.Bait(ItemIds.RawMeat, 5);
        g.Cast(0.2);
        g.Until(() => g.Line().Bobber.Y < g.Feet.Y - 3.8, "am Grund");
        var at = g.Line().Bobber;
        for (int i = 0; i < 5; i++) g.Fish(FishKind.Perch, at + new Vec3d(-1.5 - i * 0.4, 1.2, i - 2), 0.75);
        int wels = g.Fish(FishKind.Catfish, at + new Vec3d(-3, 0.8, 1), 1.2);
        g.Until(() => g.Line().Fish == wels, "der Wels nimmt ihn von allein", 120000);
    }

    /// <summary>Vom Boot aus: Das Blei sinkt neben und unter dem Rumpf bis auf den Grund und kommt an der Bordwand wieder heraus.</summary>
    [Test]
    public static void GroundRodFromTheBoat()
    {
        using var g = new Pond();
        g.Slot("Anna", 0, new ItemStack(ItemIds.LedgerRod, 1));
        g.Bait(ItemIds.Worm);
        foreach (var kind in new[] { BoatKind.RowBoat, BoatKind.Barge })
        {
            var boat = g.Aboard(kind, 6);
            g.Ticks(20);
            foreach (var (power, pitch) in new[] { (0.0, -1.3), (0.08, -0.35) }) // vor die Füße, und ein kurzer Wurf (weiter reicht der Teich vor dem Bug nicht)
            {
                g.Cast(power, pitch: pitch);
                Assert.True(g.OffHull() > 0.02, $"{Boats.Get(kind).Name}: neben dem Rumpf ins Wasser ({g.OffHull():0.00})");
                g.Until(() => g.Line().Bobber.Y < g.Feet.Y - 3.8, "am Grund");
                g.Ticks(30);
                Assert.Equal(FishingPhase.Waiting, g.Line().Phase, "der Rumpf hält die Schnur nicht auf");
                g.A.Reel(ReelInput.Pull);
                g.Until(() => g.Line().Phase == FishingPhase.None, "eingeholt");
                g.A.Reel(ReelInput.Rest);
                g.Until(() => g.OffHand() == (ItemIds.Worm, 1), "der Wurm ist wieder da");
            }
            int id = g.Server.BoatsForTest().Single().Id;
            g.A.BoatAction(BoatAct.Leave);
            g.Until(() => g.A.Aboard is null, "ausgestiegen");
            g.Server.RemoveBoatForTest(id);
            g.Until(() => g.A.Boats.Count == 0, "das Boot ist weg");
        }
    }

    /// <summary>Im Boot hebt die Hand die Rute mit dem Fang daran höher; in den anderen Phasen ändert das nichts.</summary>
    [Test]
    public static void LiftRaisesOnlyTheLandedRod()
    {
        float Lean(FishingPhase phase, double lift)
        {
            var rod = new RodMotion { Lift = lift };
            for (int i = 0; i < 100; i++) rod.Step(0.03, phase, 0, false, 0, (0, 0));
            return rod.Lean;
        }
        Assert.True(System.Math.Abs(Lean(FishingPhase.Landed, 0) - Lean(FishingPhase.Landed, 0.2) - 0.2f) < 0.01f, "um so viel steiler");
        foreach (var phase in new[] { FishingPhase.None, FishingPhase.Waiting, FishingPhase.Fight }) Assert.Equal(Lean(phase, 0), Lean(phase, 0.2), $"{phase}: wie immer");
    }

    // ---------------- Speichern ----------------

    /// <summary>Wer geht, während der Blinker im Wasser ist, hat ihn beim Wiederkommen noch, auch nach einem Neustart; die Rute behält ihre Abnutzung.</summary>
    [Test]
    public static void SpinnerSurvivesLeavingAndSaving()
    {
        string dir = MechanicsTests.TempDir();
        using (var g = new Pond(dir: null, keep: true))
        {
            dir = g.Dir;
            g.Slot("Anna", 0, new ItemStack(ItemIds.GearRod, 1, 7));
            g.Bait(ItemIds.CopperSpinner, 2);
            g.Cast();
            Assert.Equal((ItemIds.CopperSpinner, 1), g.OffHand(), "einer hängt an der Schnur");
        }
        using (var g = new Pond(dir: dir))
        {
            g.Until(() => g.OffHand() == (ItemIds.CopperSpinner, 2), "beide sind noch da");
            Assert.True(g.A.Inventory[0] == new ItemStack(ItemIds.GearRod, 1, 7), "die Rute behält ihre Abnutzung");
            Assert.True(!g.A.Entities.Values.Any(e => e.Kind == EntityKind.Bobber), "kein Blinker bleibt zurück");
        }
    }
}
