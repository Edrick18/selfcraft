using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Lorenbahn: Lore und Grubenlok als reine Rechnung (<see cref="Railway"/>), ohne Server.</summary>
public static class WagonTests
{
    internal const ushort Z = Rails.Rail, X = Rails.Rail + 1, UpN = Rails.Rail + 2, UpE = Rails.Rail + 3, UpS = Rails.Rail + 4, UpW = Rails.Rail + 5, Curve = Rails.Rail + 6;
    private const double Dt = 0.05;

    /// <summary>Gleise auf einem Dach aus nichts; außerhalb von <see cref="Edge"/> ist die Welt nicht geladen.</summary>
    internal sealed class Yard : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Blocks = new();
        public int Edge = int.MaxValue;
        public ushort GetBlock(int x, int y, int z) => Blocks.GetValueOrDefault(new BlockPos(x, y, z), BlockIds.Air);
        public bool IsLoaded(int x, int y, int z) => x < Edge;
        public ushort this[int x, int y, int z] { get => GetBlock(x, y, z); set => Blocks[new BlockPos(x, y, z)] = value; }

        /// <summary>Gerades Gleis nach Osten, beide Enden mit Prellbock.</summary>
        public static Yard Line(int length, bool buffers = true)
        {
            var w = new Yard();
            for (int x = 0; x < length; x++) w[x, 5, 0] = X;
            if (buffers) (w[0, 5, 0], w[length - 1, 5, 0]) = (Rails.Buffer + 1, Rails.Buffer + 3); // hineingefahren wird aus der anderen Richtung
            return w;
        }

        /// <summary>Großer Kreis im Uhrzeigersinn, auf der Nordseite ein Hügel von einem Block Höhe.</summary>
        public static Yard Ring(int wide = 14, int deep = 8)
        {
            var w = new Yard();
            for (int x = 1; x < wide - 1; x++) (w[x, 5, 0], w[x, 5, deep - 1]) = (X, X);
            for (int z = 1; z < deep - 1; z++) (w[0, 5, z], w[wide - 1, 5, z]) = (Z, Z);
            (w[0, 5, 0], w[wide - 1, 5, 0], w[wide - 1, 5, deep - 1], w[0, 5, deep - 1]) = (Curve + 1, Curve + 2, Curve + 3, Curve);
            w[3, 5, 0] = UpE;
            for (int x = 4; x < 9; x++) (w[x, 5, 0], w[x, 6, 0]) = (BlockIds.Stone, X);
            w[9, 5, 0] = UpW;
            return w;
        }
    }

    private static int _ids;

    internal static RailCar Put(Railway r, Yard w, WagonDef def, int x, int z = 0, int facing = 1, int y = 5)
    {
        var car = new RailCar(++_ids, def) { Steam = def.Kind == WagonKind.Loco ? 1 : 0 };
        Assert.True(r.Place(car, Track.Middle(w, new BlockPos(x, y, z), facing)!.Value), $"{def.Name} steht bei {x}");
        return car;
    }

    /// <summary>Einen Zug nach Osten stellen: vorn die Lok, dahinter gekuppelte Loren.</summary>
    internal static List<RailCar> PutTrain(Railway r, Yard w, int x, int carts, int z = 0, bool loco = true)
    {
        var cars = new List<RailCar>();
        double at = x + 0.5;
        for (int i = 0; i < carts + (loco ? 1 : 0); i++)
        {
            var def = loco && i == 0 ? Wagons.Loco : Wagons.Cart;
            if (i > 0) at -= cars[^1].Def.Reach + def.Reach;
            int cell = (int)System.Math.Floor(at);
            var car = new RailCar(++_ids, def) { Steam = i == 0 ? 1 : 0 };
            Assert.True(r.Place(car, new TrackSpot(new BlockPos(cell, 5, z), 3, 1, at - cell)), $"Fahrzeug {i} steht bei {at:0.00}");
            if (i > 0) Assert.Equal(CoupleResult.Coupled, r.Couple(car, 1), $"Fahrzeug {i} hängt");
            cars.Add(car);
        }
        return cars;
    }

    internal static void Run(Railway r, double seconds, Action? look = null)
    {
        for (int i = 0; i < seconds / Dt; i++)
        {
            r.Step(Dt);
            look?.Invoke();
        }
    }

    internal static Vec3d At(RailCar c) => c.Pose().At;

    /// <summary>Abstand zweier Fahrzeuge entlang des Gleises, gemessen mit <see cref="Track.Move"/> auf der Welt.</summary>
    internal static double Apart(IBlockAccess w, RailCar behind, RailCar ahead)
    {
        var s = behind.Spot;
        double best = 99;
        foreach (int way in (int[])[1, -1])
            for (double d = 0; d < 3; d += 0.01)
            {
                var (to, left) = Track.Move(w, s, way * d);
                if (left != 0) break;
                if ((Track.Place(w.GetBlock(to.Pos.X, to.Pos.Y, to.Pos.Z), to).At - ahead.Train!.Path.Place(ahead.At).At).Length < 0.011) { best = System.Math.Min(best, d); break; }
            }
        return best;
    }

    // ---------------- Rollen ----------------

    [Test]
    public static void ACartRollsOutAndStops()
    {
        var w = Yard.Line(40);
        var r = new Railway(w);
        var car = Put(r, w, Wagons.Cart, 5);
        Run(r, 2);
        Assert.Equal(5.5, At(car).X, "ohne Anstoß bleibt sie stehen");
        Run(r, 1, () => r.Push(car, new Vec3d(1, 0, 0)));
        double speed = car.Speed;
        Assert.True(speed is > 1.5 and <= Wagons.PushSpeed + 1e-9, $"angeschoben, höchstens im Gehtempo ({speed:0.00})");
        double from = At(car).X;
        Run(r, 20);
        double way = At(car).X - from, want = speed * speed / (2 * Wagons.Rolling);
        Assert.True(car.Speed == 0 && System.Math.Abs(way - want) < 0.15, $"rollt {way:0.00} statt {want:0.00} Blöcke aus");
        // voll beladen kommt sie langsamer in Gang
        var full = Put(r, w, Wagons.Cart, 30);
        full.Load = 1;
        Run(r, 0.5, () => r.Push(full, new Vec3d(1, 0, 0)));
        Assert.True(full.Speed < speed * 0.4 && full.Speed > 0.2, $"voll ist sie träge ({full.Speed:0.00})");
        // quer schieben hilft nichts
        var third = Put(r, w, Wagons.Cart, 20);
        Run(r, 1, () => r.Push(third, new Vec3d(0, 0, 1)));
        Assert.Equal(20.5, At(third).X, "quer zum Gleis bewegt sich nichts");
    }

    [Test]
    public static void SlopesPullAndTheTrackEndHolds()
    {
        var w = new Yard();
        for (int x = 0; x < 12; x++) w[x, 5, 0] = X;
        w[0, 5, 0] = Rails.Buffer + 1;
        w[12, 5, 0] = UpE;
        w[13, 6, 0] = UpE;
        w[14, 7, 0] = X;
        w[15, 7, 0] = X;
        var r = new Railway(w);
        var car = Put(r, w, Wagons.Cart, 13, y: 6);
        double top = 0, last = At(car).Y;
        Run(r, 0.3, () => { Assert.True(At(car).Y <= last + 1e-9, "es geht nur bergab"); last = At(car).Y; });
        Assert.True(car.Speed < -0.5, "am Hang rollt sie von selbst los, rückwärts aus ihrer Sicht");
        Run(r, 12, () => top = System.Math.Max(top, -car.Speed));
        Assert.True(top is > 2.5 and < Wagons.MaxSpeed, $"unten war sie {top:0.0} schnell");
        Assert.True(car.Speed == 0 && At(car).Y == 5, "in der Ebene rollt sie aus");
        Assert.True(At(car).X >= 0.5 + Wagons.Cart.Reach - 1e-6, "und nicht durch den Prellbock");
        // zum Prellbock hin angeschoben: die Kupplung liegt genau an
        Run(r, 20, () => r.Push(car, new Vec3d(-1, 0, 0)));
        Assert.True(System.Math.Abs(At(car).X - 0.5 - Wagons.Cart.Reach) < 1e-6, $"am Prellbock ist Schluss ({At(car).X:0.000})");
        // voll schiebt man sie nicht bergauf, leer schon; das offene Gleisende oben hält wie ein Prellbock
        car.Load = 1;
        Run(r, 30, () => r.Push(car, new Vec3d(1, 0, 0)));
        Assert.True(At(car).Y < 5.5, "voll ist sie am Hang zu schwer");
        car.Load = 0;
        Run(r, 40, () => r.Push(car, new Vec3d(1, 0, 0)));
        Assert.True(System.Math.Abs(At(car).X - 16 + Wagons.Cart.Reach) < 1e-6 && At(car).Y == 7, $"leer kommt sie hinauf, am Ende des Gleises ist Schluss ({At(car).X:0.00})");
        Assert.True(!r.Place(new RailCar(1, Wagons.Cart), Track.Middle(new Yard { [0, 5, 0] = X }, new BlockPos(0, 5, 0), 1)!.Value), "kein Gleis, kein Platz");
    }

    [Test]
    public static void ALooseCartIsPushedAlong()
    {
        var w = Yard.Line(40);
        var r = new Railway(w);
        Railway Fresh() => new(w);
        var a = Put(r, w, Wagons.Cart, 5);
        var b = Put(r, w, Wagons.Cart, 9);
        Run(r, 1.2, () => r.Push(a, new Vec3d(1, 0, 0)));
        double alone = a.Speed, least = 99;
        Run(r, 12, () => least = System.Math.Min(least, At(b).X - At(a).X));
        Assert.True(At(b).X > 9.7, "die stehende rollt mit");
        Assert.True(least > 2 * Wagons.Cart.Reach - 1e-6, $"und nie stecken sie ineinander ({least:0.000})");
        Assert.True(r.Events.Any(e => e.Kind == RailEventKind.Bump), "der Stoß ist zu hören");
        Assert.True(alone > 0 && r.Trains.Count == 2, "gekuppelt sind sie davon nicht");
        // drei hintereinander bis an den Prellbock
        r = Fresh();
        RailCar[] row = [Put(r, w, Wagons.Cart, 32), Put(r, w, Wagons.Cart, 34), Put(r, w, Wagons.Cart, 36)];
        Run(r, 30, () => r.Push(row[0], new Vec3d(1, 0, 0)));
        Assert.True(System.Math.Abs(At(row[2]).X - (39.5 - 0.7)) < 1e-6 && System.Math.Abs(At(row[0]).X - (39.5 - 0.7 - 2.8)) < 1e-6, $"dicht an dicht am Prellbock ({At(row[0]).X:0.00})");
    }

    // ---------------- Zug ----------------

    [Test]
    public static void ATrainKeepsItsDistancesAllAroundTheRing()
    {
        var w = Yard.Ring();
        var r = new Railway(w);
        var cars = PutTrain(r, w, 9, 4, z: 7);
        cars[0].Lever = 1;
        double way = 0, y = 0;
        var before = At(cars[0]);
        int steps = 0;
        Run(r, 40, () =>
        {
            Assert.True(r.Trains.Count == 1, "der Zug bleibt ein Zug");
            var at = At(cars[0]);
            Assert.True((at - before).Length < Wagons.TopSpeed * Dt * 1.05, "kein Sprung");
            way += (at - before).Length;
            before = at;
            y = System.Math.Max(y, at.Y);
            for (int i = 1; i < cars.Count; i++)
                Assert.True(System.Math.Abs(cars[i - 1].At - cars[i].At) - cars[i].Def.Reach - cars[i - 1].Def.Reach is > -1e-9 and < 1e-9, "feste Abstände auf dem Weg");
            if (++steps % 23 != 0) return;
            for (int i = 1; i < cars.Count; i++)
            {
                double apart = Apart(w, cars[i], cars[i - 1]), want = cars[i].Def.Reach + cars[i - 1].Def.Reach;
                Assert.True(System.Math.Abs(apart - want) < 0.03, $"Abstand {i} am Gleis gemessen: {apart:0.00} statt {want:0.00}");
            }
        });
        Assert.True(way > 100 && y == 6, $"mehrere Runden und über den Hügel ({way:0} Blöcke, höchste Stelle {y})");
    }

    [Test]
    public static void PassingASwitchSplitsNothing()
    {
        // Gleis nach Osten; bei 20 zweigt es nach rechts (Süden) ab
        var w = Yard.Line(40);
        w[20, 5, 0] = Rails.Switch + 3 + 4 * 0 + 8 * 0; // Spitze im Westen
        var (tip, branch, _) = Track.SwitchOf(w[20, 5, 0]);
        Assert.Equal(3, tip, "die Spitze zeigt nach Westen");
        var (_, dz) = Facings.Dir(branch);
        for (int k = 1; k < 16; k++) w[20, 5, dz * k] = Z;
        var r = new Railway(w);
        var cars = PutTrain(r, w, 14, 3);
        cars[0].Lever = 1;
        bool thrown = false;
        Run(r, 7, () =>
        {
            if (!thrown && At(cars[0]).X > 21.5)
            {
                w[20, 5, 0] += 8; // mitten unter dem Zug umgestellt
                thrown = true;
            }
        });
        Assert.True(thrown && r.Trains.Count == 1 && cars.All(c => At(c).Z == 0.5 && At(c).X > 20), "alle bleiben auf dem geraden Ast");
        for (int i = 1; i < cars.Count; i++) Assert.True(System.Math.Abs(At(cars[i - 1]).X - At(cars[i]).X - cars[i].Def.Reach - cars[i - 1].Def.Reach) < 1e-6, "Abstände wie vorher");
        // Zurück gegen die Spitze: Das Rad drückt die Zunge wieder gerade
        BlockPos? seen = null;
        r.SwitchThrown = (p, id) => { seen = p; w.Blocks[p] = id; };
        cars[0].Lever = -1;
        Run(r, 8);
        Assert.True(seen == new BlockPos(20, 5, 0) && !Track.SwitchOf(w[20, 5, 0]).Set, "die Weiche folgt dem Zug");
        // und auf Abzweig gestellt biegt er ab
        w[20, 5, 0] += 8;
        cars[0].Lever = 1;
        Run(r, 8);
        Assert.True(cars.All(c => System.Math.Abs(At(c).X - 20.5) < 1e-6 && At(c).Z != 0.5), "auf Abzweig fahren alle in den Bogen");
    }

    [Test]
    public static void CouplingAndUncoupling()
    {
        var w = Yard.Line(60);
        var r = new Railway(w);
        var a = Put(r, w, Wagons.Cart, 10);
        var b = Put(r, w, Wagons.Cart, 12, facing: 3); // andersherum aufgesetzt
        Assert.Equal(CoupleResult.Nothing, r.Couple(a, 1), "zu weit auseinander");
        Run(r, 2, () => r.Push(a, new Vec3d(1, 0, 0)));
        Run(r, 10);
        Assert.Equal(CoupleResult.Nothing, r.Couple(a, -1), "hinten steht nichts");
        if (At(b).X - At(a).X > 1.4 + Wagons.CoupleGap) Run(r, 1, () => r.Push(a, new Vec3d(1, 0, 0)));
        Assert.Equal(CoupleResult.Coupled, r.Couple(b, 1), "auch über das Ende des anderen"); // seine Vorderseite zeigt nach Westen
        Assert.True(r.Trains.Count == 1 && Railway.Coupled(a, 1) && Railway.Coupled(b, 1) && !Railway.Coupled(a, -1), "ein Zug");
        Assert.True(System.Math.Abs(At(b).X - At(a).X - 1.4) < 1e-9, "dicht an dicht");
        Run(r, 1, () => r.Push(b, new Vec3d(1, 0, 0)));
        Assert.True(a.Speed > 0.3 && b.Speed < -0.3 && System.Math.Abs(At(b).X - At(a).X - 1.4) < 1e-9, "sie rollen gemeinsam");
        Run(r, 10);
        Assert.Equal(CoupleResult.Uncoupled, r.Couple(a, 1), "wieder los");
        Assert.Equal(2, r.Trains.Count, "zwei Züge");
        // höchstens fünf Loren und eine Lok
        r = new Railway(w);
        var six = PutTrain(r, w, 30, Wagons.MaxCarts);
        var more = new RailCar(99, Wagons.Cart);
        double at = At(six[^1]).X - 1.4;
        Assert.True(r.Place(more, new TrackSpot(new BlockPos((int)at, 5, 0), 3, 1, at - (int)at)), "noch eine dahinter");
        Assert.Equal(CoupleResult.TooLong, r.Couple(more, 1), "die sechste Lore ist zu viel");
        var second = new RailCar(98, Wagons.Loco);
        at = At(six[0]).X + 1.9;
        Assert.True(r.Place(second, new TrackSpot(new BlockPos((int)at, 5, 0), 3, 1, at - (int)at)), "eine zweite Lok davor");
        Assert.Equal(CoupleResult.TwoLocos, r.Couple(second, -1), "zwei Loks nicht");
        // aus der Mitte herausnehmen
        r.Remove(six[3]);
        Assert.True(six[2].Train == six[0].Train && six[4].Train == six[5].Train && six[2].Train != six[4].Train && six[3].Train is null, "davor und dahinter bleibt es gekuppelt");
    }

    /// <summary>Wer Lok und Lore auf das jeweils nächste freie Gleis setzt, kann sie gleich kuppeln, in jeder Richtung.</summary>
    [Test]
    public static void WagonsPutDownNextToTheLocoCanBeCoupled()
    {
        var w = Yard.Line(40);
        foreach (int facing in (int[])[1, 3])
            foreach (int side in (int[])[-2, 2])
            {
                var r = new Railway(w);
                var loco = Put(r, w, Wagons.Loco, 20, facing: facing);
                var cart = Put(r, w, Wagons.Cart, 20 + side, facing: 1);
                Assert.Equal(CoupleResult.Coupled, r.Couple(loco, side > 0 == (facing == 1) ? 1 : -1), $"Lok nach {facing}, Lore bei {side}");
                Assert.True(System.Math.Abs(System.Math.Abs(At(cart).X - At(loco).X) - Wagons.Loco.Reach - Wagons.Cart.Reach) < 1e-9, "dicht an dicht");
            }
    }

    // ---------------- Lok ----------------

    [Test]
    public static void LoadAndSlopesSlowTheLoco()
    {
        double Cruise(int carts, double load, bool hill, bool steam = true)
        {
            var w = new Yard();
            for (int x = 0; x < 30; x++) w[x, 5, 0] = X;
            for (int x = 30; x < 60; x++) w[x, 5 + (hill ? x - 30 : 0), 0] = hill ? UpE : X;
            var r = new Railway(w);
            var cars = PutTrain(r, w, 12, carts);
            foreach (var c in cars.Skip(1)) c.Load = load;
            (cars[0].Lever, cars[0].Steam) = (1, steam ? 1 : 0);
            for (int i = 0; i < 4000 && At(cars[0]).X < 48; i++) r.Step(Dt);
            return cars[0].Speed;
        }
        double light = Cruise(0, 0, false), full = Cruise(5, 1, false), hill = Cruise(0, 0, true), fullHill = Cruise(5, 1, true);
        Assert.True(System.Math.Abs(light - Wagons.TopSpeed) < 0.01, $"allein {light:0.0} Blöcke je Sekunde");
        Assert.True(full is > 4.2 and < 5.2, $"voller Zug in der Ebene {full:0.0}");
        Assert.True(hill is > 3 and < 6, $"allein bergauf {hill:0.0}");
        Assert.True(fullHill is > 0.6 and < 1.2, $"voller Zug bergauf {fullHill:0.0}");
        Assert.Equal(0.0, Cruise(1, 0, false, steam: false), "ohne Dampf rührt sie sich nicht");
    }

    [Test]
    public static void TheBrakeHoldsOnASlopeAndTheDriverSteers()
    {
        var w = new Yard();
        for (int x = 0; x < 20; x++) w[x, 5, 0] = X;
        for (int x = 20; x < 30; x++) w[x, x - 15, 0] = UpE;
        w[30, 15, 0] = X;
        w[31, 15, 0] = X;
        var r = new Railway(w);
        var loco = Put(r, w, Wagons.Loco, 24, y: 9);
        var at = At(loco);
        Run(r, 3);
        Assert.True((At(loco) - at).Length < 1e-9, "der Hebel auf Halt: die Bremse hält am Hang");
        loco.Manned = true;
        loco.Wish = 1;
        Run(r, 1);
        Assert.True(loco.Speed > 1 && At(loco).Y > at.Y, "vor: bergauf");
        loco.Wish = -1;
        Run(r, 3);
        Assert.True(loco.Speed < -1, "zurück: erst bremsen, dann rückwärts");
        loco.Wish = 0;
        Run(r, 12);
        Assert.True(loco.Speed == 0 && At(loco).Y == 5, "losgelassen rollt sie aus");
        loco.Steam = 0;
        loco.Wish = 1;
        Run(r, 2);
        Assert.True(loco.Speed == 0, "ohne Dampf geht nichts");
    }

    // ---------------- Selbst fahren ----------------

    [Test]
    public static void ATrainStopsEveryWagonAtTheHaltAndTurnsAtTheBuffer()
    {
        var w = Yard.Line(50);
        w[25, 5, 0] = Rails.Halt + 1;
        var r = new Railway(w);
        var cars = PutTrain(r, w, 12, 2);
        cars[0].Lever = 1;
        var stops = new List<(double Time, int Car)>();
        bool stood = false;
        void Watch()
        {
            bool stands = cars[0].Train!.Mood == TrainMood.AtHalt;
            if (stands && !stood) stops.Add((r.Now, cars.FindIndex(c => System.Math.Abs(At(c).X - 25.5) < 0.01)));
            stood = stands;
        }
        Run(r, 26, Watch);
        Assert.True(stops.Select(s => s.Car).SequenceEqual([0, 1, 2]), $"jedes Fahrzeug hält einmal genau darüber: {string.Join(", ", stops.Select(s => s.Car))}");
        for (int i = 1; i < 3; i++) Assert.True(stops[i].Time - stops[i - 1].Time is >= Wagons.HaltSeconds and < Wagons.HaltSeconds + 3, "mindestens fünf Sekunden");
        Run(r, 14, Watch);
        Assert.Equal(-1, cars[0].Lever, "am Prellbock hat sie umgekehrt");
        double east = 0;
        Run(r, 12, () => { Watch(); east = System.Math.Max(east, At(cars[0]).X); });
        // der Prellbock ist 24 Blöcke weiter: Auf dem Rückweg liegt der Halt mehr als SameStop zurück und zählt wieder
        Assert.True(stops.Count > 3, "auf dem Rückweg hält sie wieder");
        Run(r, 60, Watch);
        Assert.True(r.Events.Count(e => e.Kind == RailEventKind.Depart) >= 6, "sie pfeift bei jedem Anfahren");
    }

    [Test]
    public static void TurningSoonAfterTheHaltDoesNotStopTwice()
    {
        // Pendeln zwischen zwei Halten nahe an den Enden, je acht Blöcke bis zum Prellbock
        var w = Yard.Line(40);
        w[11, 5, 0] = w[28, 5, 0] = Rails.Halt + 1;
        var r = new Railway(w);
        var cars = PutTrain(r, w, 18, 1);
        cars[0].Lever = 1;
        var stops = new List<string>();
        bool stood = false;
        Run(r, 150, () =>
        {
            bool stands = cars[0].Train!.Mood == TrainMood.AtHalt;
            if (stands && !stood) stops.Add($"{(cars.Exists(c => System.Math.Abs(At(c).X - 28.5) < 0.01) ? "O" : "W")}{cars.FindIndex(c => System.Math.Abs(At(c).X - 28.5) < 0.01 || System.Math.Abs(At(c).X - 11.5) < 0.01)}");
            stood = stands;
        });
        string got = string.Join(" ", stops);
        // nach Osten kommt die Lok zuerst, zurück schiebt sie und die Lore ist vorn
        Assert.True(got.StartsWith("O0 O1 W1 W0 O0 O1 W1 W0"), $"immer abwechselnd, jedes Fahrzeug einmal: {got}");
        // Wird geladen, wartet er länger
        r = new Railway(w);
        cars = PutTrain(r, w, 24, 1);
        cars[0].Lever = 1;
        while (cars[0].Train!.Mood != TrainMood.AtHalt) r.Step(Dt);
        Run(r, 12, () => r.Touch(cars[1]));
        Assert.True(cars[0].Train!.Mood == TrainMood.AtHalt, "solange etwas hineinkommt, bleibt er");
        Run(r, Wagons.HaltSeconds - 0.2);
        Assert.True(cars[0].Speed == 0, "und noch fünf Sekunden");
        Run(r, 1);
        Assert.True(cars[0].Speed > 0, "dann fährt er");
    }

    [Test]
    public static void ALocoPushesLooseCartsButWaitsForAnotherLoco()
    {
        var w = Yard.Line(60);
        var r = new Railway(w);
        var loco = Put(r, w, Wagons.Loco, 5);
        var cart = Put(r, w, Wagons.Cart, 14);
        loco.Lever = 1;
        double hard = 0;
        Run(r, 6, () => { foreach (var e in r.Events) hard = System.Math.Max(hard, e.Hard); });
        Assert.True(At(cart).X > 15.5 && hard <= Wagons.NudgeSpeed + 0.3, $"sie schiebt die lose Lore sanft vor sich her ({At(cart).X:0.0}, Stoß {hard:0.0})");
        var other = Put(r, w, Wagons.Loco, 50);
        int lever = 1;
        Run(r, 50, () => lever = System.Math.Min(lever, loco.Lever)); // die Lore schiebt sie nur im Schritttempo
        Assert.True(At(other).X == 50.5, "die andere Lok hat die Bremse an");
        Assert.True(lever == -1, $"sie gibt es auf und kehrt um ({At(loco).X:0.0}, {At(cart).X:0.0}, {loco.Train!.Mood}, {loco.Speed:0.00})");
    }

    // ---------------- Sicher ----------------

    [Test]
    public static void LostTrackDropsOnlyTheWagonOnIt()
    {
        var w = Yard.Line(40);
        var r = new Railway(w);
        var cars = PutTrain(r, w, 20, 3);
        double x = At(cars[2]).X;
        w.Blocks.Remove(new BlockPos((int)System.Math.Floor(x), 5, 0));
        r.Step(Dt);
        Assert.True(cars[2].Train is null && r.Events.Any(e => e.Kind == RailEventKind.Derail && e.Car == cars[2]), "das Fahrzeug darüber entgleist");
        Assert.True(cars[0].Train == cars[1].Train && cars[0].Train is not null && cars[3].Train is { } t && t != cars[0].Train, "die anderen bleiben auf ihrem Gleis");
        Run(r, 3, () => { r.Push(cars[1], new Vec3d(-1, 0, 0)); r.Push(cars[3], new Vec3d(1, 0, 0)); });
        Assert.True(At(cars[3]).X <= (int)System.Math.Floor(x), "über die Lücke rollt nichts");
    }

    [Test]
    public static void TheEdgeOfTheLoadedWorldHolds()
    {
        var w = Yard.Line(60);
        w.Edge = 30;
        var r = new Railway(w);
        var cars = PutTrain(r, w, 12, 2);
        cars[0].Lever = 1;
        Run(r, 20);
        double x = At(cars[0]).X;
        Assert.True(cars[0].Speed == 0 && cars[0].Lever == 1 && x + Wagons.Loco.Reach <= 30 + 1e-9 && x > 28, $"er wartet am Rand ({x:0.0})");
        w.Edge = 100;
        Run(r, 4);
        Assert.True(At(cars[0]).X > 34, "und fährt weiter, sobald es weitergeht");
        w.Edge = 34; // jetzt ist die Welt unter ihm weg
        x = At(cars[0]).X;
        Run(r, 2);
        Assert.True(At(cars[0]).X == x && r.Trains.Count == 1, "nichts bewegt sich, nichts geht verloren");
    }
}
