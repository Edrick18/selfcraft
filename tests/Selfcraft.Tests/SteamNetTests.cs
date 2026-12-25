using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Industrie, Dampf: Kessel, Leitung, Dampfhammer, Heizkörper und die alten Abnehmer am Netz (<see cref="Steam"/>).</summary>
public static partial class SteamNetTests
{
    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
        public Blocks Set(params (BlockPos Pos, ushort Id)[] parts)
        {
            foreach (var (p, id) in parts) Map[p] = id;
            return this;
        }
    }

    private static readonly BlockPos At = new(10, 40, -3);
    private const ushort Main = BlockIds.SteamMain;
    private static readonly ushort Iron = Metals.Ingot(Metal.Iron), Steel = Metals.Ingot(Metal.Steel);

    private static ushort Engine(int facing, bool lit = false) => Facings.Make(lit ? BlockIds.SteamEngineLit : BlockIds.SteamEngine, facing);

    /// <summary>Ein Kessel mit der Feuertür an <paramref name="front"/>.</summary>
    private static (BlockPos, ushort)[] Boiler(BlockPos front, int facing, bool lit = false) =>
        [(front, Steam.Boiler(facing, false, lit)), (PowerNet.Step(front, PowerNet.FacingDir(facing)), Steam.Boiler(facing, true, lit))];

    // ---------------- Kennungen und Form ----------------

    [Test]
    public static void NumbersStayTheSame()
    {
        Assert.Equal(BlockIds.SteamFrom, BlockIds.SteamBoiler, "Kessel");
        Assert.Equal(BlockIds.SteamFrom + 8, BlockIds.SteamBoilerRear, "hintere Hälfte");
        Assert.Equal(BlockIds.SteamFrom + 16, BlockIds.SteamMain, "Leitung");
        Assert.Equal(BlockIds.SteamFrom + 24, BlockIds.SteamHammer, "Hammer");
        Assert.Equal(BlockIds.SteamFrom + 28, BlockIds.SteamHammerTop, "Zylinder des Hammers");
        Assert.Equal(BlockIds.SteamFrom + 32, BlockIds.Radiator, "Heizkörper");
        Assert.True((int)ContainerKind.SteamBoiler == 155 && (int)ContainerKind.SteamHammer == 156 && (int)ContainerKind.Radiator == 157, "Behälter");
        Assert.Equal("2550 2551 2552 2553", string.Join(' ', SteamItems.Recipes().Select(r => r.Id)), "Rezepte");
        // Fester Teil der Protokollfassung: So meldet der Server den Druck
        Assert.True(Steam.GaugeCode(0.5, false) == 500 && Steam.GaugeCode(1, true) == 3000 && Steam.ReadGauge(0.5) == (0.5, false), "Meldung des Drucks");
        Assert.True(Steam.ReadGauge(3.0) is { Pressure: 1, Blowing: true } && Steam.ReadGauge(2.97) is { Pressure: > 0.96 and < 0.98, Blowing: true }, "Meldung mit offenem Ventil");
    }

    [Test]
    public static void HalvesBelongTogether()
    {
        for (int f = 0; f < 4; f++)
            foreach (bool lit in (bool[])[false, true])
            {
                ushort front = Steam.Boiler(f, false, lit), rear = Steam.Boiler(f, true, lit);
                Assert.True(Steam.IsBoilerFront(front) && !Steam.IsBoilerRear(front) && Steam.IsBoilerRear(rear) && Modern.FacingOf(front) == f && Modern.FacingOf(rear) == f
                            && Modern.IsOn(front) == lit && Modern.IsOn(rear) == lit, $"Zustände in Richtung {f}");
                var back = Steam.BoilerOther(At, front);
                Assert.Equal(PowerNet.Step(At, PowerNet.FacingDir(f)), back, "der Kessel liegt hinter der Feuerung");
                Assert.True(Steam.BoilerOther(back, rear) == At && Steam.BoilerFront(back, rear) == At && Steam.BoilerFront(At, front) == At, "und zurück");
                Assert.True(Modern.ItemOf(front) == BlockIds.SteamBoiler && Modern.ItemOf(rear) == BlockIds.SteamBoiler, "ein Gegenstand");
                Assert.Equal(lit, Modern.IsOn(Modern.With(front, lit)), "Feuer");
            }
        Assert.True(BlockRegistry.Get(Steam.Boiler(1, false, true)).LightEmission > 0 && BlockRegistry.Get(Steam.Boiler(1, true, true)).LightEmission == 0
                    && BlockRegistry.Get(Steam.Boiler(1, false, false)).LightEmission == 0, "nur die brennende Feuerung leuchtet");
        // Die Feuertür zeigt zum Spieler; ist dahinter kein Platz, dreht sich der Kessel, und in einem Loch steht er gar nicht
        Assert.Equal(2, Steam.BoilerFacing(At, 2, _ => true)!.Value, "in Blickrichtung");
        var wall = PowerNet.Step(At, PowerNet.FacingDir(2));
        Assert.True(Steam.BoilerFacing(At, 2, p => p != wall) is { } turned && turned != 2 && Steam.BoilerFacing(At, 2, _ => false) is null, "weicht aus");
        // Der Hammer steht quer zum Amboss: die Ständer an seinen schmalen Seiten, die Enden bleiben für Greifer frei
        for (int anvil = 0; anvil < 4; anvil++)
            for (int look = 0; look < 4; look++)
                Assert.Equal(1, (Steam.HammerFacing(anvil, look) ^ anvil) & 1, $"Amboss {anvil}, Blick {look}");
    }

    // ---------------- Leitungen ----------------

    [Test]
    public static void PipesJoinWhatTakesSteam()
    {
        bool Joins(ushort a, int dir, ushort b)
        {
            bool one = Steam.Connects(a, dir, b), other = Steam.Connects(b, PowerNet.Opposite(dir), a);
            Assert.Equal(one, other, $"beidseitig gleich: {a} nach {dir} zu {b}");
            return one;
        }
        for (int d = 0; d < 6; d++)
        {
            Assert.True(Joins(Main, d, Main), "Leitung an Leitung, überall");
            Assert.True(!Joins(Main, d, BlockIds.WaterPipe) && !WaterNet.Connects(BlockIds.WaterPipe, d, Main), "Wasserrohr und Dampfleitung bleiben getrennt");
            Assert.True(!Joins(Main, d, BlockIds.Stone) && !Joins(Main, d, BlockIds.Pump), "sonst nichts");
            Assert.Equal(Joins(Main, d, Main), BlockRegistry.PipeConnects(Main, Main, d), "die Zeichnung zeigt dieselben Anschlüsse");
        }
        int Open(ushort id) => Enumerable.Range(0, 6).Where(d => Joins(Main, d, id)).Sum(d => 1 << PowerNet.Opposite(d));
        for (int f = 0; f < 4; f++)
        {
            int back = PowerNet.FacingDir(f), left = PowerNet.FacingDir(f + 3), right = PowerNet.FacingDir(f + 1);
            Assert.Equal(1 << 2, Open(Steam.Boiler(f, false, true)), "vorn nur oben am Dom");
            Assert.Equal(1 << left | 1 << right, Open(Steam.Boiler(f, true, false)), "hinten an beiden Seiten");
            Assert.True(WaterNet.Connects(BlockIds.WaterPipe, PowerNet.Opposite(back), Steam.Boiler(f, true, true)), "Speisewasser am Ende");
            Assert.True(!WaterNet.Connects(BlockIds.WaterPipe, PowerNet.Opposite(left), Steam.Boiler(f, true, true)), "nicht an der Seite");
            Assert.Equal(1 << 2 | 1 << back, Open((ushort)(BlockIds.SteamHammerTop + f)), "Hammer: oben und hinten am Zylinder");
            Assert.Equal(0, Open((ushort)(BlockIds.SteamHammer + f)), "unten nicht");
            foreach (ushort radiator in (ushort[])[Steam.RadiatorBlock(f, false, false), Steam.RadiatorBlock(f, true, true)])
                Assert.Equal(0b1100 | 1 << left | 1 << right, Open(radiator), "Heizkörper: alles außer vorn und hinten");
            foreach (bool lit in (bool[])[false, true])
                Assert.Equal(1 << WaterNet.FeedDir(Engine(f, lit)), Open(Engine(f, lit)), "Dampfmaschine: am Stutzen");
        }
        var range = Stoves.Kinds.Single(k => k.Steam);
        Assert.True(Open(range.First) == 1 << PowerNet.FacingDir(Facings.Of(range.First)), "Dampfherd: hinten");
        Assert.True(Rooms.IsWall(Main), "die Leitung hält das Loch dicht, durch das sie geht");
    }

    [Test]
    public static void TheNetKnowsItsWay()
    {
        // Kessel nach Osten, am Dom eine Leitung hoch und nach Osten; daran eine Maschine, dahinter ein Hammer
        var w = new Blocks().Set(Boiler(At, 1));
        for (int i = 0; i <= 6; i++) w.Set((At.Offset(i, 1, 0), Main));
        var engine = At.Offset(4, 1, 1);
        ushort id = Enumerable.Range(0, 4).Select(f => Engine(f)).First(e => WaterNet.FeedDir(e) == 5); // Stutzen nach Norden zur Leitung
        var hammer = At.Offset(7, 0, 0);
        w.Set((engine, id), (hammer, (ushort)(BlockIds.SteamHammer + 3)), (hammer.Offset(0, 1, 0), (ushort)(BlockIds.SteamHammerTop + 3)));
        var net = Steam.Trace(w, At);
        Assert.True(net.Boilers.SequenceEqual([At]) && net.Pipes == 7, $"ein Kessel, sieben Stück Leitung: {net.Pipes}");
        Assert.True(net.Users.Count == 2 && net.Users[0].Pos == engine && net.Users[1].Pos == hammer && net.Users[0].Distance < net.Users[1].Distance, "die Maschine liegt näher; der Hammer zählt mit seinem Fuß");
        foreach (var from in (BlockPos[])[At.Offset(1, 0, 0), At.Offset(6, 1, 0), engine, hammer, hammer.Offset(0, 1, 0)])
        {
            var same = Steam.Trace(w, from);
            Assert.True(same.Boilers.SequenceEqual(net.Boilers) && same.Pipes == net.Pipes && same.Users.SequenceEqual(net.Users), $"dasselbe Netz von {from} aus");
        }
        // Abnehmer sind das Ende: Hinter der Maschine geht es nicht weiter. Zwei Kessel nebeneinander sind ein Netz
        var two = new Blocks().Set(Boiler(At, 0)).Set(Boiler(At.Offset(1, 0, 0), 0));
        Assert.Equal(2, Steam.Trace(two, At).Boilers.Count, "Kessel Seite an Seite");
        Assert.Equal(1, Steam.Trace(new Blocks().Set(Boiler(At, 0)).Set(Boiler(At.Offset(2, 0, 0), 0)), At).Boilers.Count, "mit Lücke nicht");
        // Heizkörper geben den Dampf weiter
        var row = new Blocks().Set(Boiler(At, 1)).Set((At.Offset(0, 1, 0), Main), (At.Offset(1, 1, 0), Steam.RadiatorBlock(0, false, false)), (At.Offset(2, 1, 0), Steam.RadiatorBlock(0, false, false)));
        Assert.Equal(2, Steam.Trace(row, At).Users.Count, "zwei Heizkörper hintereinander");
        Assert.True(Steam.Trace(row, At.Offset(40, 0, 0)) is { Boilers.Count: 0, Pipes: 0, Users.Count: 0 }, "wo nichts ist, ist kein Netz");
        // Anzeige
        Assert.Equal("Kein Dampf", Steam.Line(w, At.Offset(3, 1, 0), Main, _ => 0.1), "kein Druck");
        Assert.Equal("Druck 80 %", Steam.Line(w, At.Offset(3, 1, 0), Main, p => p == At ? 0.8 : 0), "Druck an der Leitung");
        Assert.Equal("Druck 100 % · Ventil offen", Steam.Line(w, At.Offset(1, 0, 0), Steam.Boiler(1, true, false), p => p == At ? 3 : 0), "am Kessel");
    }

    [Test]
    public static void NearestFirstAndNothingByHalves()
    {
        static SteamLoad L(int x, double want, int distance) => new(new BlockPos(x, 0, 0), want, distance);
        static string Who(SteamBalance b) => string.Join(' ', b.Served.Select(p => p.X).Order());

        var full = Steam.Serve(100, 10, [L(1, 40, 5), L(2, 40, 9), L(3, 10, 12)]);
        Assert.True(Who(full) == "1 2 3" && full.Loss == 10 * Steam.PipeLoss && full.Wanted == 90 && full.Drawn == 95, $"es reicht für alle: {full}");
        var far = Steam.Serve(100, 40, [L(1, 40, 5), L(2, 40, 9), L(3, 10, 12)]);
        Assert.True(Who(far) == "1 2" && far.Drawn == 100, $"die lange Leitung kostet den Letzten: {far}");
        var gap = Steam.Serve(60, 0, [L(1, 40, 5), L(2, 40, 9), L(3, 10, 12)]);
        Assert.True(Who(gap) == "1 3" && gap.Drawn == 50, "wer nicht mehr satt wird, bekommt nichts, der Kleine dahinter schon");
        Assert.Equal("2 3", Who(Steam.Serve(35, 0, [L(1, 40, 4), L(2, 4, 4), L(3, 30, 4)])), "bei gleichem Abstand zuerst die Kleinen");
        Assert.True(Steam.Serve(10, 60, [L(1, 4, 1)]) is { Drawn: 10, Served.Count: 0 }, "alles geht in der Leitung verloren, aber nie mehr, als da ist");
        Assert.True(Steam.Serve(0, 5, [L(1, 4, 1)]) is { Drawn: 0, Served.Count: 0 }, "ohne Kessel nichts");
        Assert.Equal("2", Who(Steam.Serve(100, 0, [L(1, 0, 1), L(2, 4, 2)])), "wer nichts will, bekommt nichts");
        // Ab der zweiten Maschine lohnt sich das Kesselhaus: ein Kessel trägt zwei und braucht weniger Kohle als sie
        Assert.Equal(2, Steam.Serve(Steam.BoilerSteam, 20, [L(1, Steam.EngineSteam, 5), L(2, Steam.EngineSteam, 9), L(3, Steam.EngineSteam, 12)]).Served.Count, "zwei Maschinen");
        Assert.True(Steam.BoilerFuel > 1 && Steam.BoilerFuel < 2 && Steam.BoilerSteam / Steam.EngineSteam > 2, "mehr als eine Maschine, weniger als zwei");
    }

    // ---------------- Druck ----------------

    [Test]
    public static void PressureRisesAndFades()
    {
        (double Pressure, bool Blowing) Run(double from, bool lit, bool water, double drawn, double seconds, Action<double, bool>? each = null)
        {
            (double p, bool open) = (from, false);
            for (double t = 0; t < seconds; t += 0.5)
            {
                (p, open) = Steam.Step(p, open, Steam.Made(p, lit, water), drawn, 0.5);
                Assert.True(p is >= 0 and <= 1, $"Druck {p}");
                each?.Invoke(p, open);
            }
            return (p, open);
        }

        Assert.True(Run(0, true, true, 0, 30).Pressure is > 0.45 and < 0.55, "halber Druck nach einer halben Minute");
        Assert.Equal(0.0, Run(0, true, false, 0, 600).Pressure, "ohne Wasser nie");
        Assert.Equal(0.0, Run(0, false, true, 0, 600).Pressure, "ohne Feuer nie");
        Assert.True(Run(1, false, true, 0, 600).Pressure is > 0.45 and < 0.55, "ein voller Kessel hält ohne Feuer 20 Minuten");
        Assert.Equal(0.0, Run(1, false, true, 0, 1300).Pressure, "und ist danach leer");
        Assert.True(Run(0.8, true, false, 0, 60).Pressure < 0.8, "ohne Wasser sinkt er auch unter Feuer");
        Assert.True(Run(0.6, true, true, Steam.BoilerSteam, 1200).Pressure is > 0.55 and < 0.65, "unter Volllast hält er den Druck");

        // ohne Abnehmer: Das Ventil bläst immer wieder kurz ab, und das Feuer glimmt nur noch
        int bursts = 0;
        double open = 0, stoke = 0, last = 0;
        bool was = false;
        Run(1, true, true, 0, 600, (p, blowing) =>
        {
            if (blowing && !was) bursts++;
            if (blowing) open += 0.5;
            was = blowing;
            stoke += Steam.Stoke(p, true) * 0.5 / 600;
            last = p;
        });
        Assert.True(bursts >= 5 && open < 120 && last > 0.95, $"{bursts} Mal abgeblasen, {open:0} s offen, zuletzt {last:0.00}");
        Assert.True(stoke < 0.3, $"der Zugregler spart: {stoke:0.00} der Volllast");
        Assert.True(Steam.Step(0.99, false, 105, 0, 60).Pressure == 1 && Steam.Step(1, true, 105, 0, 60) is { Pressure: >= Steam.ValveCloses and <= 1 }, "auch in großen Schritten nie über voll, und das Ventil lässt nicht alles ab");

        Assert.True(Steam.Supply(Steam.FlowsFrom) == 0 && Steam.Supply(Steam.FlowsFullyFrom) == Steam.BoilerSteam && Steam.Supply(1) == Steam.BoilerSteam
                    && Steam.Supply((Steam.FlowsFrom + Steam.FlowsFullyFrom) / 2) is > 49 and < 51, "unter wenig Druck strömt weniger");
        Assert.True(Steam.Stoke(0.5, true) == 1 && System.Math.Abs(Steam.Stoke(1, true) - Steam.LowFire) < 1e-9 && Steam.Stoke(0.5, false) == Steam.LowFire, "Feuer nach Bedarf");
        Assert.True(FireRules.FuelSeconds(ItemIds.Coal) > 0 && ContainerRules.HasFire(ContainerKind.SteamBoiler) && ContainerRules.Accepts(ContainerKind.SteamBoiler, 0, ItemIds.Coal)
                    && !ContainerRules.Accepts(ContainerKind.SteamBoiler, 0, ItemIds.Bread), "nimmt, was brennt");
    }

    // ---------------- Hammer und Heizkörper als Regeln ----------------

    [Test]
    public static void TheSteamHammerStrikesEveryTemplate()
    {
        Assert.True(Forging.All.All(r => TripHammers.Forges(r, steam: true)), "jede Vorlage");
        // Das Hammerwerk bleibt, wie es war: Bleche, Luppen, Kettenringe, aber keine Werkzeuge
        foreach (var r in Forging.All)
            Assert.Equal(r.FromBloom || r.Output.Id == Metals.Ingot(r.Metal) || r.Output.Id == Forging.Plate(r.Metal) || ArmorParts.IsChainRings(r.Output.Id) || ArmorParts.IsPlatelets(r.Output.Id), TripHammers.Forges(r), $"Hammerwerk: {r.Name}");
        var pick = Forging.For(Iron).First(r => r.Output.Id == Metals.Tool(Metal.Iron, MetalTool.Pickaxe) || r.Name.Contains("Spitzhack"));
        Assert.True(TripHammers.Remembers(pick, steam: true) && !TripHammers.Remembers(pick), "die Spitzhacke merkt sich der Amboss für den Dampfhammer");
        var hot = Heat.With(new ItemStack(Iron, 1), 1200);
        Assert.Equal(AnvilFeed.Lay, TripHammers.Feed(Anvils.Iron, default, null, hot, null, pick, steam: true), "ein glühender Barren für die Spitzhacke");
        Assert.Equal(AnvilFeed.Refuse, TripHammers.Feed(Anvils.Iron, default, null, hot, null, pick), "nicht vor dem Hammerwerk");
        Assert.Equal(AnvilFeed.Refuse, TripHammers.Feed(Anvils.Copper, default, null, hot, null, pick, steam: true), "der Amboss muss das Metall tragen");
        var piece = SmithPiece.Start(pick, 1);
        for (int i = 1; i < pick.Ingots; i++) Assert.True(piece.AddIngot(), "genug Metall");
        var lying = Heat.With(new ItemStack(Forging.PieceItem(Metal.Iron), 1), 1200);
        Assert.True(TripHammers.State(true, lying, piece, steam: true) == TripState.Works && TripHammers.State(true, lying, piece) == TripState.NotForHammer, "auch ein angefangenes Stück");
        Assert.Equal(TripState.TooCold, TripHammers.State(true, Heat.With(lying, 20), piece, steam: true), "kalt schlägt auch er nicht");
        // Rund dreimal so schnell wie das Hammerwerk an einer Dampfmaschine
        double moves = Steam.HammerStrikes * Steam.HammerMovesPerStrike;
        Assert.True(moves is > 15 and < 23, $"{moves} Züge je Sekunde");
    }

    [Test]
    public static void TheRamFallsHard()
    {
        Assert.True(SteamHammerMotion.Lift(0) == 0 && SteamHammerMotion.Lift(0.6f) == SteamHammerMotion.Travel && SteamHammerMotion.Lift(0.9f) == 0, "unten, oben, unten");
        float before = 0;
        for (float p = 0; p < 1; p += 0.01f)
        {
            float lift = SteamHammerMotion.Lift(p);
            Assert.True(lift is >= 0 and <= SteamHammerMotion.Travel, $"Weg {lift}");
            if (p < SteamHammerMotion.RisesUntil) Assert.True(lift >= before - 1e-4f, "steigt");
            before = lift;
        }
        Assert.True(SteamHammerMotion.FallsUntil - SteamHammerMotion.WaitsUntil < SteamHammerMotion.RisesUntil / 3, "er fällt viel schneller, als er steigt");
        Assert.Equal(1, SteamHammerMotion.Beat(1.9) - SteamHammerMotion.Beat(1.8), "ein Aufschlag am Ende des Falls");
        Assert.Equal(0, SteamHammerMotion.Beat(2.8) - SteamHammerMotion.Beat(1.85), "und keiner dazwischen");
    }

    /// <summary>Gerade durch eine Wand: Zwei Platten schließen das Loch. In einer Ecke oder am Boden entlang bleibt die Leitung frei.</summary>
    [Test]
    public static void PlatesCloseTheWallAroundThePipe()
    {
        static ushort Wall(int x, int y, int z) => x != 0 ? Main : BlockIds.Planks;
        static ushort Ground(int x, int y, int z) => x != 0 ? Main : y < 0 ? BlockIds.Planks : BlockIds.Air;
        static ushort Corner(int x, int y, int z) => x > 0 || y > 0 ? Main : BlockIds.Planks;
        int through = Models.ConnectMask(Main, Wall), along = Models.ConnectMask(Main, Ground), corner = Models.ConnectMask(Main, Corner);
        Assert.Equal(0b11, along, "am Boden entlang");
        Assert.Equal(0b101, corner, "um die Ecke");
        Assert.True((through & 0b111111) == 0b11 && through != along, $"durch die Wand: {through}");
        static int Plates(int mask) => Models.Connected(Main, mask).Count(b => b.X1 - b.X0 < 2 && b.Y1 - b.Y0 > 15.9f && b.Z1 - b.Z0 > 15.9f);
        Assert.True(Plates(through) == 2 && Plates(along) == 0, "zwei Platten über die ganze Öffnung");
    }

    /// <summary>Was die Prüfung aller Modelle nicht sieht: die Platten in der Wand, der Bär, der Zeiger und die Dinge in der Hand.</summary>
    [Test]
    public static void NothingFlickersOnTheMovingParts()
    {
        void Check(IReadOnlyList<ModelBox> boxes, string what)
        {
            var m = new MeshData();
            Models.Emit(m, boxes, 0, 0, 0, 1, 0);
            var hits = FlickerTests.Pairs(m, [.. Enumerable.Range(0, boxes.Count * 6).Select(q => $"#{q / 6}")]).ToList();
            Assert.True(hits.Count == 0, $"{what}: {hits.Count} Paare, {hits.FirstOrDefault()}");
        }
        static ushort Along(int axis, int x, int y, int z) => (axis == 0 ? x : axis == 1 ? y : z) != 0 ? Main : BlockIds.Planks;
        for (int axis = 0; axis < 3; axis++)
        {
            int a = axis;
            Check(Models.Connected(Main, Models.ConnectMask(Main, (x, y, z) => Along(a, x, y, z))), $"Leitung in der Wand, Achse {axis}");
        }
        Check(Models.HammerRam, "Bär");
        Check(Models.BoilerNeedle, "Zeiger");
    }

    /// <summary>Der Zeiger des Manometers dreht von links unten nach rechts unten und bleibt in der Skala.</summary>
    [Test]
    public static void TheNeedleTurnsClockwise()
    {
        Assert.True(Models.GaugeAngle(0) == -Models.GaugeAngle(1) && Models.GaugeAngle(0.5) == 0, "halber Druck zeigt nach oben");
        Assert.True(Models.GaugeAngle(0.7) > Models.GaugeAngle(0.6) && Models.GaugeAngle(3) == Models.GaugeAngle(1), "mehr Druck, weiter rechts, nie darüber hinaus");
    }

    [Test]
    public static void RadiatorsOnlyHeat()
    {
        Assert.Equal(Steam.RadiatorTarget, Steam.RadiatorGoal(-10, Steam.RadiatorCells, 1), "ein Raum, für den einer reicht");
        Assert.True(Steam.RadiatorGoal(0, Steam.RadiatorCells * 2, 1) is > 9.9 and < 10.1, "doppelt so groß: halb so warm");
        Assert.Equal(Steam.RadiatorTarget, Steam.RadiatorGoal(0, Steam.RadiatorCells * 2, 2), "zwei zählen zusammen");
        Assert.Equal(Steam.RadiatorTarget, Steam.RadiatorGoal(0, 5, 9), "nie über das Ziel");
        Assert.Equal(27.0, Steam.RadiatorGoal(27, 5, 9), "im Sommer kühlt er nicht");
        Assert.Equal(-10.0, Steam.RadiatorGoal(-10, 5, 0), "ohne Dampf nichts");
        Assert.True(Steam.RadiatorsFor(Steam.RadiatorCells) == 1 && Steam.RadiatorsFor(Steam.RadiatorCells + 1) == 2, "Bedarf");
        Assert.True(Estate.MaxTarget > Steam.RadiatorTarget && Estate.MinTarget < 0, "das Klimagerät kann mehr");
    }
}
