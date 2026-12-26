using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bronzezeit: Schöpfrad mit Holzrinnen und Pochwerk (<see cref="Draft"/>), beide an einem Wasserrad und ohne Eisen.</summary>
public static class DraftWorksTests
{
    private const int In = ContainerRules.MachineInSlot, Out = ContainerRules.MachineOutSlot;

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    /// <summary>Server mit Anna, hoch über dem Start; das Wasserrad dreht an <see cref="Wheel"/> (Achse Ost–West), die Welle geht nach Osten.</summary>
    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Wheel;
        public string LastChat = "";
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, BlockPos? wheel = null)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 10,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Wheel = wheel ?? MechanicsTests.Area(Anna, Pump);
            Wait(() => Anna.World.HasChunk(Wheel.Chunk) && Anna.World.HasChunk(Wheel.Offset(9, 3, 4).Chunk) && Anna.World.HasChunk(Wheel.Offset(9, -4, -4).Chunk), "geladen");
        }

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.Chat c) LastChat = c.Text; });

        public void Wait(Func<bool> condition, string what, double seconds = 12)
        {
            long until = Server.TickForTest + (long)(seconds * GameServer.TicksPerSecond);
            bool ok = false;
            Assert.Eventually(() => (ok = condition()) || Server.TickForTest >= until, Pump, $"{what}: der Server steht", 600_000);
            Assert.True(ok, $"{what} (nach {seconds} s im Spiel nicht erfüllt)");
        }

        public void Ticks(int n)
        {
            long until = Server.TickForTest + n;
            Assert.Eventually(() => Server.TickForTest >= until, Pump, $"{n} Takte: der Server steht", 600_000);
        }

        public void Set(params (BlockPos, ushort)[] blocks)
        {
            Server.SetBlocks(blocks);
            var (at, id) = blocks[^1];
            Wait(() => Anna.World.GetBlock(at) == id || Draft.IsFlume(id) && Draft.IsFlume(Anna.World.GetBlock(at)), "aufgebaut");
        }

        public ushort Block(BlockPos p) => Anna.World.GetBlock(p);

        public void Hand(ItemStack stack)
        {
            Server.SetSlotForTest("Anna", 0, stack);
            Anna.SelectSlot(0);
            Wait(() => Assert.Placed(Anna.Inventory[0], stack) && Anna.Inventory.Selected == 0, "in der Hand");
        }

        /// <summary>Anna steht dort und schaut in diese Richtung (0 Norden, 1 Osten, 2 Süden, 3 Westen).</summary>
        public void Stand(Vec3d at, int look)
        {
            Anna.SendChat(FormattableString.Invariant($"/tp {at.X} {at.Y} {at.Z}"));
            Wait(() => Server.PositionForTest("Anna") is { } p && (p - at).Length < 0.6, "Anna steht da");
            var yaw = Enumerable.Range(0, 4).Select(i => (float)(i * Math.PI / 2)).First(y => Doors.FacingFromYaw(y) == look);
            Anna.SendMove(at, yaw, 0);
            Ticks(4);
        }

        public int Slot(BlockPos at, int slot, ushort id) => Server.ContainerSlotsForTest(at) is { Length: > 0 } s && s[slot].Id == id ? s[slot].Count : 0;

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    /// <summary>Unter der Nabe eines Schöpfrads mit Achse Ost–West: ein Becken aus Stein, drei Felder lang.</summary>
    private static IEnumerable<(BlockPos, ushort)> Basin(BlockPos hub)
    {
        for (int z = -2; z <= 2; z++)
        {
            for (int x = -1; x <= 1; x++) yield return (hub.Offset(x, -2, z), BlockIds.Stone);
            yield return (hub.Offset(-1, -1, z), BlockIds.Stone);
            yield return (hub.Offset(1, -1, z), BlockIds.Stone);
        }
        yield return (hub.Offset(0, -1, -2), BlockIds.Stone);
        yield return (hub.Offset(0, -1, 2), BlockIds.Stone);
        for (int z = -1; z <= 1; z++) yield return (hub.Offset(0, -1, z), BlockIds.Water);
    }

    [Test]
    public static void NumbersStayAndNothingNeedsIron()
    {
        Assert.True(BlockIds.ScoopWheel == Draft.WorksBlocks && BlockIds.Flume == BlockIds.ScoopWheel + 4 && BlockIds.FlumeWet == BlockIds.Flume + 1
                    && BlockIds.StampMill == Draft.WorksBlocks + 16 && BlockIds.StampMillTop == BlockIds.StampMill + 4, "Kennungen stehen in Spielständen");
        foreach (var (id, output) in new[] { (1800, BlockIds.ScoopWheel), (1801, BlockIds.Flume), (1802, BlockIds.StampMill) })
        {
            var r = Recipes.All.Single(r => r.Id == id);
            Assert.True(r.Output.Id == output && !r.InputText.Contains("Eisen") && !r.InputText.Contains("Stahl") && r.Tool == ToolKind.None, $"Rezept {id}: {r.InputText}");
        }
        Recipes.CheckDistinct();
        for (int f = 0; f < 4; f++)
        {
            ushort scoop = Facings.Make(BlockIds.ScoopWheel, f), foot = Facings.Make(BlockIds.StampMill, f), top = (ushort)(BlockIds.StampMillTop + f);
            Assert.True(Facings.Of(scoop) == f && Facings.Of(foot) == f && Facings.Of(top) == f && Modern.ItemOf(top) == BlockIds.StampMill, "Richtung und Gegenstand");
            Assert.True(PowerNet.HasPort(scoop, PowerNet.FacingDir(f)) && PowerNet.HasPort(scoop, PowerNet.FacingDir(f + 2)) && !PowerNet.HasPort(scoop, 2)
                        && !PowerNet.HasPort(scoop, PowerNet.FacingDir(f + 1)), "die Welle des Schöpfrads geht vorn und hinten durch");
            Assert.True(PowerNet.HasPort(foot, PowerNet.FacingDir(f + 1)) && PowerNet.HasPort(foot, PowerNet.FacingDir(f + 3)) && !PowerNet.HasPort(foot, PowerNet.FacingDir(f))
                        && PowerNet.Ports(top) == 0 && !Mechanics.IsTicked(top), "die des Pochwerks quer durch die untere Hälfte");
            Assert.True(ContainerRules.KindOf(top) == ContainerKind.StampMill && Mechanics.Demand(foot) == Draft.StampDemand && Mechanics.Demand(scoop) == Draft.ScoopDemand, "Behälter und Kraft");
        }
    }

    [Test]
    public static void TheStampsTakeWhatTheHammerAndTheMillBreak()
    {
        MachineRecipe? R(ushort id) => Mechanics.RecipeFor(ContainerKind.StampMill, id);
        for (int kind = 0; kind < Ores.Kinds; kind++)
            foreach (var grade in Enum.GetValues<OreGrade>())
            {
                int hand = CrystalOres.Nuggets(kind, grade), got = R(CrystalOres.Of(kind, grade))!.OutputCount;
                Assert.True(got > hand && got <= hand * 1.25 + 1, $"{CrystalOres.Name(kind, grade)}: {got} statt {hand}");
            }
        Assert.True(R(CrystalOres.Of(0, OreGrade.Rich)) is { OutputCount: 13, Output: ItemIds.CopperNugget }, "reicher Kupferkristall: 13 statt 10");
        Assert.True(R(ItemIds.Bone) is { Output: ItemIds.BoneMeal, OutputCount: 1 } && R(BlockIds.Limestone) is { Output: ItemIds.Lime, OutputCount: Mechanics.LimePerBlock }
                    && R(ItemIds.CalcinedFlint) is { Output: ItemIds.FlintPowder } && R(ItemIds.Slag) is { Output: ItemIds.ThomasMeal }, "Knochen, Kalk, Schamotte, Schlacke");
        Assert.True(R(ItemIds.Wheat) is null && R(ItemIds.Rye) is null, "Mehl bleibt der Mühle");
        foreach (var r in Mechanics.Recipes.Where(r => r.Machine == ContainerKind.Mill && r.Output != ItemIds.Flour))
            Assert.True(R(r.Input) is { } own && own.Output == r.Output && own.OutputCount >= r.OutputCount, $"{ItemRegistry.Get(r.Input).Name} geht auch im Pochwerk");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.CopperNugget).Any(p => p.Station == ContainerKind.StampMill), "im Nachschlagewerk");
    }

    [Test]
    public static void EachStampFallsTwiceATurnAndLandsOnTheBeat()
    {
        const int steps = 7200;
        var hits = new int[StampMotion.Stamps];
        for (int s = 0; s < StampMotion.Stamps; s++)
        {
            float top = 0, last = StampMotion.Lift(0, s);
            int beat = StampMotion.Beat(0, s);
            for (int i = 1; i <= steps; i++)
            {
                float a = i * 2 * MathF.PI / steps, lift = StampMotion.Lift(a, s);
                top = MathF.Max(top, lift);
                if (StampMotion.Beat(a, s) != beat)
                {
                    hits[s]++;
                    beat = StampMotion.Beat(a, s);
                    Assert.True(lift < 0.3f && last > 0, $"Stempel {s} liegt beim Schlag auf ({lift})");
                }
                Assert.True(lift >= 0 && lift <= StampMotion.Height + 0.001f && lift - last < 0.2f, $"Stempel {s} steigt ohne Ruck ({last} → {lift})");
                last = lift;
            }
            Assert.True(MathF.Abs(top - StampMotion.Height) < 0.05f && StampMotion.Height is > 4 and < 8, $"Hub {top}");
        }
        Assert.True(hits.All(h => h == StampMotion.Cams), "zwei Schläge je Umdrehung und Stempel");
        Assert.True(Math.Abs(StampMotion.StrikesPerSecond(2 * Math.PI) - StampMotion.Strikes) < 1e-9, "sechs Schläge je Umdrehung");
    }

    /// <summary>Wie tief zwei Rechtecke (Mitte, halbe Seiten, Neigung in Grad) ineinanderstecken; negativ: so weit sind sie auseinander.</summary>
    private static float Depth((float X, float Y, float A, float B, float Deg) p, (float X, float Y, float A, float B, float Deg) q)
    {
        float least = float.MaxValue;
        foreach (float deg in (float[])[p.Deg, p.Deg + 90, q.Deg, q.Deg + 90])
        {
            float Half((float X, float Y, float A, float B, float Deg) r) =>
                r.A * MathF.Abs(MathF.Cos((deg - r.Deg) * MathF.PI / 180)) + r.B * MathF.Abs(MathF.Sin((deg - r.Deg) * MathF.PI / 180));
            var (sin, cos) = MathF.SinCos(deg * MathF.PI / 180);
            least = MathF.Min(least, Half(p) + Half(q) - MathF.Abs((q.X - p.X) * cos + (q.Y - p.Y) * sin));
        }
        return least;
    }

    [Test]
    public static void TheCamsCarryTheStampsWithoutCuttingIntoThem()
    {
        // von der Seite gesehen: +X zeigt zum Trog (lokales −Z), die Nocken drehen dort nach oben
        float worst = 0;
        int carried = 0;
        const int steps = 720;
        for (int i = 0; i < steps; i++)
        for (int s = 0; s < StampMotion.Stamps; s++)
        {
            float angle = i * 2 * MathF.PI / steps, lift = StampMotion.Lift(angle, s), from = StampMotion.TappetFrom, to = StampMotion.TappetTo;
            var tappet = ((from + to) / 2, StampMotion.Rest + lift + 0.85f, (to - from) / 2, 0.85f, 0f);
            float deepest = float.MinValue;
            for (int cam = 0; cam < StampMotion.Cams; cam++)
            {
                float deg = StampMotion.CamAngle(s, cam) + angle * 180 / MathF.PI;
                var (sin, cos) = MathF.SinCos(deg * MathF.PI / 180);
                float mid = (StampMotion.CamReach + 1.4f) / 2;
                deepest = MathF.Max(deepest, Depth(tappet, (mid * cos, mid * sin, (StampMotion.CamReach - 1.4f) / 2, StampMotion.CamHalf, deg)));
            }
            worst = MathF.Max(worst, deepest);
            // solange er steigt, liegt er auf einer Nocke auf
            float next = StampMotion.Lift(angle + 0.001f, s);
            if (lift < 0.05f || next <= lift) continue;
            carried++;
            Assert.True(deepest > -0.08f, $"Stempel {s} schwebt bei {angle * 180 / MathF.PI:0} Grad {-deepest:0.00} Pixel über seiner Nocke");
        }
        Assert.True(worst < 0.12f, $"eine Nocke steckt {worst:0.00} Pixel tief im Daumen");
        Assert.True(carried > steps, $"die Stempel steigen die meiste Zeit ({carried})");
    }

    [Test]
    public static void ThePotsPassOverTheTrayAndPourIntoIt()
    {
        // Der Topf läuft vor dem Kranz über das Schüttbrett hinweg: das Brett liegt ganz innerhalb des Kreises, den er frei lässt
        var wheel = Models.Spinning(Facings.Make(BlockIds.ScoopWheel, 1)).Single().Boxes;
        float Inner(ModelBox b) => MathF.Sqrt(MathF.Pow(MathF.Max(0, MathF.Max(b.X0, -b.X1)), 2) + MathF.Pow(MathF.Max(0, MathF.Max(b.Y0, -b.Y1)), 2));
        float Outer(ModelBox b) => MathF.Sqrt(MathF.Pow(MathF.Max(MathF.Abs(b.X0), MathF.Abs(b.X1)), 2) + MathF.Pow(MathF.Max(MathF.Abs(b.Y0), MathF.Abs(b.Y1)), 2));
        var pots = wheel.Where(b => b.Z1 > 0.7f && Inner(b) > 10).ToList();
        var tray = Models.ScoopFrame(0).Where(b => b.Y1 > 10 && b.Z0 < 9).ToList();
        Assert.True(pots.Count > Draft.ScoopPots * 8 && tray.Count > 6, $"{pots.Count} Teile Töpfe, {tray.Count} Teile Schüttbrett");
        Assert.True(tray.Max(Outer) < pots.Min(Inner), $"Schüttbrett bis {tray.Max(Outer):0.0}, Töpfe ab {pots.Min(Inner):0.0} Pixel um die Nabe");
        Assert.True(wheel.Max(Outer) <= 24.6f, $"das Rad bleibt in seinen 3 × 3 Feldern ({wheel.Max(Outer):0.0})");
        // Kranz und Speichen liegen dahinter
        Assert.True(wheel.Where(b => Inner(b) < 10 && Outer(b) > 10).All(b => b.Z1 < tray.Min(t => t.Z0)), "keine Speiche schlägt an das Schüttbrett");
    }

    [Test]
    public static void TheScoopWheelFillsFlumesPipesAndFields()
    {
        using var g = new Game();
        // Wasserrad, Achse, Schöpfrad (gießt nach Osten); Rinne oben, Fallrinne, Rohr, Rinne; hinter ihr steigt ein Rohr zu einer Rinne weiter oben
        var hub = g.Wheel.Offset(2, 0, 0);
        ushort scoop = Facings.Make(BlockIds.ScoopWheel, 1);
        MechanicsTests.Stream(g.Server, g.Wheel);
        BlockPos At(int x, int y) => hub.Offset(x, y, 0);
        BlockPos[] flumes = [At(1, 1), At(2, 1), At(2, 0), At(4, 0)];
        var high = At(5, 2);
        g.Set([.. Basin(hub), (g.Wheel.Offset(1, 0, 0), BlockIds.Axle), (hub, scoop), (At(3, 0), BlockIds.WaterPipe), (At(5, 0), BlockIds.WaterPipe),
            (At(5, 1), BlockIds.WaterPipe), (high, BlockIds.Flume), .. flumes.Select(p => (p, BlockIds.Flume))]);
        g.Wait(() => flumes.All(p => Draft.IsWetFlume(g.Block(p))), "alle Rinnen haben Wasser");
        Assert.True(flumes.All(p => Draft.FlumeFlow(g.Block(p)) == 1), $"darin läuft es nach Osten ({string.Join(", ", flumes.Select(p => Draft.FlumeFlow(g.Block(p))))})");
        // der Bach läuft erst an: warten, bis das Wasserrad seine Kraft hat
        g.Wait(() => g.Server.PowerAt(hub) is { Ratio: 1, Demand: >= Draft.ScoopDemand } && g.Server.WaterAt(hub) is { } share && Math.Abs(share.Supply - Draft.ScoopFlow) < 1e-6
                     && g.Server.WaterAt(flumes[3]) is { Got: Draft.FlumeUse }, "25 l/min bei voller Kraft");
        g.Wait(() => g.Anna.WorksRate(hub) == 1 && Draft.Info(g.Anna.World, hub, scoop) == "", "das Spiel sieht dasselbe");
        g.Ticks(30);
        Assert.True(g.Block(high) == BlockIds.Flume, "ohne Pumpe steigt das Wasser in einem Rohr nicht nach oben");
        var field = At(4, -1);
        Assert.True(Farming.IsHydrated(g.Anna.World, field.Offset(1, 0, 2)) && !Farming.IsHydrated(g.Anna.World, field.Offset(1, 0, 3)), "Acker im Umkreis von zwei Blöcken feucht, dahinter nicht");

        void Dry(string why) => g.Wait(() => flumes.All(p => g.Block(p) is BlockIds.Flume or BlockIds.Air), why);
        void Runs() => g.Wait(() => flumes.All(p => Draft.IsWetFlume(g.Block(p))), "läuft wieder");
        ScoopTrouble Trouble() => Draft.ScoopCheck(g.Anna.World, hub, scoop, out _);
        // kein Wasser unter der Nabe
        g.Set([.. Enumerable.Range(-1, 3).Select(z => (hub.Offset(0, -1, z), BlockIds.Air))]);
        Dry("ohne Wasser bleiben die Rinnen trocken");
        Assert.True(Trouble() == ScoopTrouble.Dry && g.Server.PowerAt(hub).Demand < Draft.ScoopDemand, "und das Rad braucht keine Kraft");
        Assert.True(!Farming.IsHydrated(g.Anna.World, field.Offset(1, 0, 2)), "der Acker wird nicht mehr bewässert");
        g.Set([.. Enumerable.Range(-1, 3).Select(z => (hub.Offset(0, -1, z), BlockIds.Water))]);
        Runs();
        // keine Kraft
        g.Set((g.Wheel.Offset(1, 0, 0), BlockIds.Air));
        Dry("ohne Kraft auch");
        g.Set((g.Wheel.Offset(1, 0, 0), BlockIds.Axle));
        Runs();
        // etwas im Weg
        g.Set((hub.Offset(0, 1, 1), BlockIds.Stone));
        Dry("mit einem Stein im Rad auch");
        Assert.True(Trouble() == ScoopTrouble.Blocked, "das Rad klemmt");
        g.Set((hub.Offset(0, 1, 1), BlockIds.Air));
        Runs();
        // keine Rinne oben
        g.Set((flumes[0], BlockIds.Air));
        Dry("ohne die Rinne am Rad kommt nirgends etwas an");
        Assert.True(Trouble() == ScoopTrouble.NoFlume, "die Rinne fehlt");
    }

    [Test]
    public static void TwoWheelsShareAChannelAndTheNearestDrinksFirst()
    {
        using var g = new Game();
        // Eine Rinne aus zwölf Stück quer zum Rad: eines reicht für zehn davon, zwei für alle
        var hub = g.Wheel.Offset(2, 0, 0);
        MechanicsTests.Stream(g.Server, g.Wheel);
        var line = Enumerable.Range(0, 12).Select(z => hub.Offset(1, 1, z)).ToArray();
        g.Set([.. Basin(hub), (g.Wheel.Offset(1, 0, 0), BlockIds.Axle), (hub, Facings.Make(BlockIds.ScoopWheel, 1)), .. line.Select(p => (p, BlockIds.Flume))]);
        g.Wait(() => g.Server.PowerAt(hub).Ratio == 1 && line.Take(10).All(p => Draft.IsWetFlume(g.Block(p))), "zehn Rinnen nass");
        g.Ticks(30);
        Assert.True(line.Skip(10).All(p => g.Block(p) == BlockIds.Flume) && g.Server.WaterAt(hub) is { Supply: Draft.ScoopFlow, Demand: 30 }, "die beiden letzten bleiben trocken");
        Assert.True(line.Skip(1).Take(9).All(p => Draft.FlumeFlow(g.Block(p)) == 2), "das Wasser läuft nach Süden");
        // Das zweite Rad steht gegenüber und gießt nach Westen in dasselbe Stück Rinne, an derselben Welle
        var second = hub.Offset(2, 0, 0);
        g.Set([.. Basin(second), (hub.Offset(1, 0, 0), BlockIds.Axle), (second, Facings.Make(BlockIds.ScoopWheel, 3))]);
        g.Wait(() => g.Server.PowerAt(second).Ratio == 1 && line.All(p => Draft.IsWetFlume(g.Block(p))), "zwei Räder füllen alle zwölf");
        Assert.True(g.Server.WaterAt(second) is { Supply: 2 * Draft.ScoopFlow } && g.Server.WaterAt(hub) is { Supply: 2 * Draft.ScoopFlow }, $"sie zählen zusammen ({g.Server.WaterAt(hub)})");
    }

    [Test]
    public static void TheLineShowsWhatTheServerReallyLifts()
    {
        using var g = new Game();
        // Wasserrad, zwei Pochwerke und ein Schöpfrad an einer Welle: für alle drei zugleich reicht die Kraft nicht
        BlockPos[] mills = [g.Wheel.Offset(2, 0, 0), g.Wheel.Offset(3, 0, 0)];
        var hub = g.Wheel.Offset(5, 0, 0);
        ushort scoop = Facings.Make(BlockIds.ScoopWheel, 1);
        MechanicsTests.Stream(g.Server, g.Wheel);
        g.Set([.. Basin(hub), (g.Wheel.Offset(1, 0, 0), BlockIds.Axle), .. mills.Select(p => (p, Facings.Make(BlockIds.StampMill, 0))), .. mills.Select(p => (p.Offset(0, 1, 0), BlockIds.StampMillTop)),
            (hub.Offset(-1, 0, 0), BlockIds.Axle), (hub, scoop), (hub.Offset(1, 1, 0), BlockIds.Flume)]);
        double Speed(GameClient c, BlockPos p) => PowerNet.Speeds(c.World, PowerNet.Network(c.World, p, []))[p];
        string Line(GameClient c, BlockPos p) => Draft.WorksLine(c.World, p, c.World.GetBlock(p), c.WorksRate(p), Speed(c, p), c.Displays.GetValueOrDefault(p));
        double Lifted() => g.Server.WaterAt(hub)?.Supply ?? 0;
        bool Agrees(GameClient c) => Line(c, hub) == $"Schöpft {Lifted():0.#} l/min · braucht {Draft.ScoopDemand} Kraft";

        // Die Pochwerke sind leer und brauchen nichts: volle Menge, auch wenn das Spiel nicht weiß, wer Pause macht
        g.Wait(() => Lifted() == Draft.ScoopFlow && Agrees(g.Anna), "leere Pochwerke zählen nicht mit");
        var power = g.Server.PowerAt(hub);
        Assert.True(Lifted() == Draft.ScoopFlow && power.Ratio == 1 && power.Supply < Draft.ScoopDemand + 2 * Draft.StampDemand, $"{Lifted()} l/min bei {power}");

        // Arbeiten sie mit, bekommt jeder weniger, und die Zeile sagt es
        foreach (var p in mills) g.Server.PutInContainerForTest(p, In, S(ItemIds.Bone, 60));
        g.Wait(() => g.Server.PowerAt(hub).Ratio < 1 && Lifted() < Draft.ScoopFlow - 1 && Agrees(g.Anna), "volle Pochwerke bremsen");
        g.Wait(() => mills.All(p => g.Anna.Displays.GetValueOrDefault(p) is { } trough && trough.Any(x => x.Id == ItemIds.Bone)), "Anna sieht die Knochen in beiden Trögen"); // der Inhalt kommt mit einer eigenen Nachricht
        Assert.True(Math.Abs(g.Anna.WorksRate(mills[0]) - g.Server.PowerAt(mills[0]).Ratio) < 0.001, "das Pochwerk arbeitet im selben Maß");
        // Schläge zählt die Zeile so, wie sie im Bild fallen
        Assert.True(Line(g.Anna, mills[0]) == $"{StampMotion.StrikesPerSecond(Speed(g.Anna, mills[0])):0.0} Schläge je Sekunde · braucht {Draft.StampDemand} Kraft", Line(g.Anna, mills[0]));

        // Wer später dazukommt, sieht dasselbe
        using (var ben = GameClient.Connect("127.0.0.1", g.Server.Port, "Ben", TimeSpan.FromSeconds(10)))
            Assert.Eventually(() => ben.World.HasChunk(hub.Chunk) && ben.WorksRate(hub) == g.Anna.WorksRate(hub) && Agrees(ben), () => { g.Pump(); ben.Poll(_ => { }); }, "Ben liest dieselbe Menge", 60_000);

        // Ohne Welle nichts
        g.Set((hub.Offset(-1, 0, 0), BlockIds.Air));
        g.Wait(() => g.Anna.WorksRate(hub) == 0 && Lifted() == 0 && Line(g.Anna, hub).StartsWith("Die Welle steht"), "ohne Welle steht es");
    }

    [Test]
    public static void TheStampMillWorksAloneAtAWaterWheel()
    {
        using var g = new Game();
        // Die Welle läuft Ost–West, der Trog zeigt nach Süden zu Anna
        var foot = g.Wheel.Offset(2, 0, 0);
        ushort mill = Facings.Make(BlockIds.StampMill, 0), top = (ushort)(BlockIds.StampMillTop);
        g.Set((foot, mill), (foot.Offset(0, 1, 0), top));
        g.Server.PutInContainerForTest(foot, In, S(CrystalOres.Of(0, OreGrade.Rich), 2));
        g.Ticks(60);
        Assert.True(g.Slot(foot, Out, ItemIds.CopperNugget) == 0 && g.Slot(foot, In, CrystalOres.Of(0, OreGrade.Rich)) == 2, "ohne Kraft geschieht nichts");
        MechanicsTests.Stream(g.Server, g.Wheel);
        g.Set((g.Wheel.Offset(1, 0, 0), BlockIds.Axle));
        g.Wait(() => g.Server.PowerAt(foot) is { Ratio: 1, Demand: >= Draft.StampDemand }, "es zieht seine Kraft, solange etwas im Trog liegt");
        g.Wait(() => g.Slot(foot, Out, ItemIds.CopperNugget) == 26, "zwei reiche Kristalle geben zweimal dreizehn Brocken");
        g.Wait(() => g.Server.PowerAt(foot).Demand < Draft.StampDemand, "leer braucht es keine Kraft");
        Assert.True(g.Anna.Displays.TryGetValue(foot, out var shown) && shown is [{ IsEmpty: true }, { Id: ItemIds.CopperNugget }], "alle sehen, was im Trog liegt");
        // Klumpen ohne Zuschlag: drei reiche zu je fünf
        g.Server.PutInContainerForTest(foot, In, S(OreLumps.Of(Ores.Block(0, OreGrade.Rich)), 3));
        g.Wait(() => g.Slot(foot, Out, ItemIds.CopperNugget) == 26 + 15, "drei reiche Klumpen geben dreimal fünf Brocken");
        // Was nicht hineingehört, nimmt es nicht
        Assert.True(!ContainerRules.Accepts(ContainerKind.StampMill, In, ItemIds.Wheat) && ContainerRules.Accepts(ContainerKind.StampMill, In, ItemIds.Bone)
                    && !ContainerRules.Accepts(ContainerKind.StampMill, Out, ItemIds.Bone), "kein Getreide");
    }

    [Test]
    public static void HopperChuteAndGrabberServeBothHalves()
    {
        using var g = new Game();
        var foot = g.Wheel.Offset(2, 0, 0);
        var above = foot.Offset(0, 2, 0);
        MechanicsTests.Stream(g.Server, g.Wheel);
        // Trichter auf der oberen Hälfte, Rutsche von Süden an die obere Hälfte, Greifer hinten an der unteren in eine Truhe; ihn treibt ein Windrotor
        var chest = foot.Offset(0, 0, -2);
        var grab = foot.Offset(0, 0, -1);
        var chute = foot.Offset(0, 1, 1);
        g.Set((g.Wheel.Offset(1, 0, 0), BlockIds.Axle), (foot, Facings.Make(BlockIds.StampMill, 0)), (foot.Offset(0, 1, 0), BlockIds.StampMillTop), (above, BlockIds.Hopper),
            (chute, Facings.Make(BlockIds.Chute, 0)), (grab, Facings.Make(BlockIds.Grabber, 0)), (grab.Offset(0, 1, 0), PowerNet.Gear(0, 3)),
            (grab.Offset(1, 1, 0), BlockIds.Axle), (grab.Offset(2, 1, 0), BlockIds.Axle), (grab.Offset(3, 1, 0), Rotors.Make(RotorKind.WindSmall, 0, 2)), (chest, BlockIds.Chest));
        g.Server.PutInContainerForTest(above, 0, S(ItemIds.Bone, 4));
        g.Server.DropItemForTest(new Vec3d(chute.X + 0.5, chute.Y + 1.1, chute.Z + 0.6), S(ItemIds.Bone, 2));
        int InChest() => g.Server.ContainerSlotsForTest(chest).Where(s => s.Id == ItemIds.BoneMeal).Sum(s => s.Count);
        g.Wait(() => InChest() == 6, "sechs Knochen werden zu sechs Knochenmehl in der Truhe", 25);
        Assert.True(g.Slot(foot, In, ItemIds.Bone) == 0 && g.Server.LooseItemCount(ItemIds.Bone) == 0, "nichts bleibt liegen");
        // Erzklumpen laufen denselben Weg: ergiebiger Magnetit durch den Trichter, armer Limonit über die Rutsche
        ushort magnetite = OreLumps.Of(Minerals.Block(OreVariant.Magnetite, OreGrade.Bountiful)), limonite = OreLumps.Of(Minerals.Block(OreVariant.Limonite, OreGrade.Poor));
        g.Server.PutInContainerForTest(above, 0, S(magnetite, 2));
        int Chunks(ushort id) => g.Server.ContainerSlotsForTest(chest).Where(s => s.Id == id).Sum(s => s.Count);
        g.Wait(() => Chunks(ItemIds.MagnetiteChunk) == 16, "zwei Klumpen werden zu sechzehn Magnetitbrocken in der Truhe", 25);
        g.Server.DropItemForTest(new Vec3d(chute.X + 0.5, chute.Y + 1.1, chute.Z + 0.6), S(limonite, 2));
        g.Wait(() => Chunks(ItemIds.LimoniteChunk) == 4, "und vier Limonitbrocken", 25);
        Assert.True(g.Server.ContainerSlotsForTest(foot.Offset(0, 1, 0)).Length == 2, "die obere Hälfte zeigt auf denselben Trog");
    }

    [Test]
    public static void PlacingTurnsThemToTheShaftAndBreakingGivesOneBack()
    {
        using var g = new Game();
        var foot = g.Wheel;
        for (int x = -2; x <= 2; x++)
            for (int z = -2; z <= 4; z++) g.Server.SetBlocks((foot.Offset(x, -1, z), BlockIds.Planks));
        g.Set((foot.Offset(1, 0, 0), BlockIds.Axle));
        g.Stand(new Vec3d(foot.X + 0.5, foot.Y, foot.Z + 3.5), 0);
        // Pochwerk: Trog zu Anna, die Nockenwelle zur Achse im Osten
        g.Set((foot.Offset(0, 1, 0), BlockIds.Stone));
        g.Hand(S(BlockIds.StampMill));
        g.Anna.RequestPlace(foot);
        g.Wait(() => g.LastChat.Contains("zwei freie Blöcke"), "es sagt, warum es nicht geht");
        g.Set((foot.Offset(0, 1, 0), BlockIds.Air));
        g.Anna.RequestPlace(foot);
        g.Wait(() => g.Block(foot) == BlockIds.StampMill && g.Block(foot.Offset(0, 1, 0)) == BlockIds.StampMillTop, "beide Hälften stehen");
        g.Server.PutInContainerForTest(foot, In, S(ItemIds.Bone, 5));
        g.Anna.UseBlock(foot.Offset(0, 1, 0));
        g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.Bone) == 5 && g.Server.ContainerSlotsForTest(foot)[In].IsEmpty, "die leere Hand holt über die obere Hälfte heraus, was im Trog liegt");
        g.Server.PutInContainerForTest(foot, In, S(ItemIds.Bone, 5));
        g.Anna.RequestBreak(foot.Offset(0, 1, 0));
        g.Wait(() => g.Block(foot) == BlockIds.Air && g.Block(foot.Offset(0, 1, 0)) == BlockIds.Air, "eine Hälfte nimmt die andere mit");
        int Have(ushort id) => g.Anna.Inventory.CountOf(id) + g.Server.LooseItemCount(id);
        g.Ticks(30);
        Assert.True(Have(BlockIds.StampMill) == 1 && Have(ItemIds.Bone) == 10 && g.Anna.Container is null, $"ein Pochwerk, zehn Knochen ({Have(BlockIds.StampMill)}, {Have(ItemIds.Bone)})");
        // Schöpfrad: die Achse liegt im Osten, eine Rinne steht im Westen schräg darüber
        g.Set((foot.Offset(-1, 1, 0), BlockIds.Flume));
        g.Hand(S(BlockIds.ScoopWheel));
        g.Anna.RequestPlace(foot);
        g.Wait(() => g.Block(foot) == Facings.Make(BlockIds.ScoopWheel, 3), "das Schöpfrad hängt an der Achse und gießt in die Rinne");
        // Ohne Achse und Rinne gießt es zum Spieler hin
        Assert.True(Draft.ScoopFor(g.Anna.World, foot.Offset(0, 4, 0), 0) == Facings.Make(BlockIds.ScoopWheel, 2), "sonst zum Spieler");
    }

    [Test]
    public static void BothSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos wheel, foot, hub, flume;
            using (var g = new Game(dir))
            {
                wheel = g.Wheel;
                foot = wheel.Offset(2, 0, 0);
                hub = wheel.Offset(4, 0, 0);
                flume = hub.Offset(1, 1, 0);
                MechanicsTests.Stream(g.Server, wheel);
                g.Set([.. Basin(hub), (wheel.Offset(1, 0, 0), BlockIds.Axle), (foot, Facings.Make(BlockIds.StampMill, 2)), (foot.Offset(0, 1, 0), (ushort)(BlockIds.StampMillTop + 2)),
                    (wheel.Offset(3, 0, 0), BlockIds.Axle), (hub, Facings.Make(BlockIds.ScoopWheel, 1)), (flume, BlockIds.Flume)]);
                g.Server.PutInContainerForTest(foot, In, S(ItemIds.Bone, 60));
                g.Wait(() => g.Slot(foot, Out, ItemIds.BoneMeal) >= 3 && Draft.IsWetFlume(g.Block(flume)), "beide laufen an einer Welle");
            }
            using (var g = new Game(dir, wheel))
            {
                g.Wait(() => g.Block(foot.Offset(0, 1, 0)) == BlockIds.StampMillTop + 2 && Draft.IsScoop(g.Block(hub)), "beide stehen noch da");
                int at = g.Slot(foot, Out, ItemIds.BoneMeal);
                Assert.True(at >= 3 && g.Slot(foot, In, ItemIds.Bone) > 0, "der Trog ist noch voll");
                g.Wait(() => g.Slot(foot, Out, ItemIds.BoneMeal) > at && Draft.IsWetFlume(g.Block(flume)), "und es geht weiter");
                Assert.Equal(60, g.Slot(foot, In, ItemIds.Bone) + g.Slot(foot, Out, ItemIds.BoneMeal), "nichts verdoppelt, nichts verloren");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
