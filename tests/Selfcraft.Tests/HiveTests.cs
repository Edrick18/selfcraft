using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bienenstöcke ohne Zerstören: das Volk als Zahl, Rähmchen, Klotzbeute, Magazinbeute und Honigschleuder (Regeln und Bilder).</summary>
public static class HiveTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);
    private static ItemStack F(int honey, int comb = 100, bool foundation = false) => Frames.Make(new(honey, comb, foundation));

    private static int T(int k) => Modern.Tile(ModernGroup.Hives, k);

    private static BlockContainer Hive(bool log, double bees, params ItemStack[] slots)
    {
        var c = new BlockContainer(default, log ? ContainerKind.LogHive : ContainerKind.MagazineHive) { Progress = bees };
        for (int i = 0; i < slots.Length; i++) c.Slots[i] = slots[i];
        return c;
    }

    private static int Honey(BlockContainer c) => c.Slots.Sum(s => Frames.Of(s).Honey);

    // ---------------- Volk ----------------

    [Test]
    public static void ColonyGrowsRestsAndShrinks()
    {
        double cap = Colony.MagazineCap(1), start = Colony.SkepBrings;
        double day = Colony.After(start, cap, 20, 24);
        Assert.True(day > start * 1.1 && day < start * 1.5, $"wächst an einem Tag um ein Stück ({day:0})");
        double bees = start;
        for (int i = 0; i < 40 * 12; i++) bees = Colony.After(bees, cap, 20, 2);
        Assert.True(bees > cap * 0.98 && bees <= cap, $"nach vierzig Tagen ist der Stock voll, nie darüber ({bees:0})");
        Assert.True(Colony.After(start, cap, 5, 24) is var cool && cool > start && cool < day, "bei 5 °C wächst es langsamer");
        Assert.Equal(start, Colony.After(start, cap, Bees.SleepTemperature, 24 * 30), "bei Kälte ruht es");
        Assert.True(Colony.After(start, cap, Bees.ResetTemperature, 24 * 10) is var frost && frost < start && frost > start * 0.6, "strenger Frost kostet Bienen, aber nicht alle");
        Assert.True(Colony.After(cap, cap / 2, 20, 24) < cap && Colony.After(cap, cap / 2, 20, 24 * 100) > cap / 2 - 1, "zu wenige Blumen: Es schrumpft auf das, was sie ernähren");
        Assert.Equal((double)Colony.Least, Colony.After(cap, 0, 20, 24 * 500), "ganz stirbt es nicht");
        // der Schritt ist egal: ein Tag am Stück oder in zwölf Teilen
        double parts = start;
        for (int i = 0; i < 12; i++) parts = Colony.After(parts, cap, 20, 2);
        Assert.True(System.Math.Abs(parts - day) / day < 0.02, $"in kleinen Schritten dasselbe ({parts:0} statt {day:0})");
        Assert.True(Enumerable.Range(1, 3).All(n => Colony.MagazineCap(n) > (n == 1 ? Colony.LogCap : Colony.MagazineCap(n - 1))), "mehr Magazine, mehr Bienen");
        Assert.True(Colony.StrengthOf(0) == 0 && Colony.StrengthOf(Colony.MovedIn - 1) == 1 && Colony.StrengthOf(Colony.SkepBrings) == 2 && Colony.StrengthOf(Colony.LogCap) == 3
                    && Colony.StrengthOf(Colony.MagazineCap(3)) == 4, "Stufen: der Korb bringt ein mittleres Volk");
    }

    [Test]
    public static void ColoniesShareTheFlowers()
    {
        int cap = Colony.MagazineCap(1);
        Assert.Equal(20.0, Colony.ShareOf(20, 0, cap, 0), "allein alle Blumen");
        Assert.Equal(20.0 - 2 * Bees.FlowersPerColony, Colony.ShareOf(20, 2, cap, 0), "jeder Korb nimmt seine drei");
        Assert.Equal(10.0, Colony.ShareOf(20, 0, cap, cap), "zwei gleiche Beuten teilen halb und halb");
        Assert.Equal(0.0, Colony.RoomFor(cap, Bees.MinFlowers - 1), "unter fünf Blumen lebt keins");
        Assert.Equal((double)cap, Colony.RoomFor(cap, 500), "viele Blumen: so viele, wie hineinpassen");
        Assert.True(Colony.RoomFor(cap, Colony.FlowersFor(cap)) == cap && Colony.RoomFor(cap, Colony.FlowersFor(cap) - 1) < cap, "die Zahl im Lexikon stimmt");
        var at = new BlockPos(0, 10, 0);
        var (flowers, skeps, capacity, hives) = Colony.Around((x, y, z) => (x, y, z) switch
        {
            (1, 10, 0) => BlockIds.Flower0, (2, 10, 0) => BlockIds.Heather, (3, 10, 0) => (ushort)(BlockIds.SkepBees + 1), (4, 10, 0) => Hives.LogHive(2, inhabited: true),
            (5, 10, 0) => Hives.LogHive(2), (0, 10, 1) => Hives.MagazineHive(1, 2, inhabited: true), (0, 11, 1) => Hives.TopFor(Hives.MagazineHive(1, 2, inhabited: true)),
            (Bees.RangeH + 1, 10, 0) => BlockIds.Flower0, _ => BlockIds.Air,
        }, at);
        Assert.True(flowers == 2 && skeps == 1 && hives == 2 && capacity == Colony.LogCap + Colony.MagazineCap(2), $"gezählt: {flowers} {skeps} {hives} {capacity}");
        // Korb und wilder Stock sehen eine bewohnte Beute als Volk, die obere Hälfte zählt nicht noch einmal
        Assert.True(Bees.IsColony(Hives.LogHive(0, inhabited: true)) && !Bees.IsColony(Hives.LogHive(0)) && !Bees.IsColony(Hives.TopFor(Hives.MagazineHive(0, 3, inhabited: true))), "Volk oder nicht");
    }

    [Test]
    public static void BeesBuildThenFill()
    {
        var c = Hive(false, 0, [.. Enumerable.Repeat(Frames.Empty, 8)]);
        double bank = 100 * Colony.CombWork;
        Assert.True(Colony.Store(c.Slots, 1, false, ref bank) && bank < 1, "alle Arbeit verteilt");
        Assert.True(Honey(c) < 100 && c.Slots.Sum(s => Frames.Of(s).Comb) > 60 && Frames.Of(c.Slots[3]).Comb >= Frames.Of(c.Slots[7]).Comb, "erst Waben, in der Mitte zuerst");

        double Until(params ItemStack[] slots)
        {
            var one = Hive(false, 0, slots);
            double work = 0;
            for (; !one.Slots.Any(Frames.IsFull); work += 1) { double b = one.MeltProgress + 1; Colony.Store(one.Slots, 1, false, ref b); one.MeltProgress = b; }
            return work;
        }
        double empty = Until(Frames.Empty), founded = Until(Frames.Founded), drawn = Until(Frames.Drawn);
        Assert.True(empty > founded + 20 && founded > drawn + 20, $"mit Wachsplatte schneller, ausgebaut am schnellsten ({empty} {founded} {drawn})");
        Assert.True(System.Math.Abs(100 * (1 + Colony.CombWork) - empty) < 2, $"so viel Arbeit wie berechnet ({empty})");

        var full = Hive(false, 0, [Frames.Full, Frames.Full]);
        bank = 50;
        Assert.True(!Colony.Store(full.Slots, 1, false, ref bank) && bank == 0, "alles voll: Es wird nichts aufgespart");
        Assert.True(!Colony.HasRoom(full.Slots, 1, false) && Colony.HasRoom(Hive(true, 0).Slots, 1, true) && !Colony.HasRoom(Hive(false, 0).Slots, 1, false),
            "ohne Rähmchen kein Platz, in der Klotzbeute bauen sie frei");
        var mixed = Hive(false, 0, [Frames.Empty, Frames.Empty, Frames.Empty, Frames.Empty, Frames.Empty, Frames.Empty, Frames.Empty, Frames.Drawn]);
        bank = 10;
        Colony.Store(mixed.Slots, 1, false, ref bank);
        Assert.Equal(10, Frames.Of(mixed.Slots[7]).Honey, "ausgebaute Waben zuerst");
    }

    [Test]
    public static void ColdAndOpenHivesDoNotGather()
    {
        foreach (var (what, open, room, temperature, works) in new[] { ("zu und warm", false, 20_000.0, 20.0, true), ("offen", true, 20_000, 20, false), ("kalt", false, 20_000, 0, false), ("ohne Blumen", false, 0, 20, false) })
        {
            var c = Hive(false, 15_000, Frames.Drawn, Frames.Drawn);
            for (int i = 0; i < 12; i++) Colony.Live(c, 1, false, open, room, temperature, 2);
            Assert.Equal(works, Honey(c) > 0, what);
        }
        int After(double bees)
        {
            var c = Hive(false, bees, [.. Enumerable.Repeat(Frames.Drawn, 8)]);
            for (int i = 0; i < 36; i++) Colony.Live(c, 1, false, false, bees, 20, 2);
            return Honey(c);
        }
        Assert.True(After(20_000) > After(9_000) * 2 && After(9_000) > After(4_000) * 2, "ein starkes Volk füllt schneller");
    }

    [Test]
    public static void ColonyLivesOnItsStoresInTheCold()
    {
        static void Cold(BlockContainer c, bool log, double days) { for (int i = 0; i < days * 12; i++) Colony.Live(c, 1, log, false, 50_000, -2, 2); }
        var c = Hive(false, 20_000, [.. Enumerable.Repeat(Frames.Full, 4), F(30)]);
        Cold(c, false, 10);
        Assert.True(c.Progress == 20_000 && System.Math.Abs(Honey(c) - (430 - Wintering.Need(20_000, 10))) <= 1, $"mit Vorrat bleibt es gleich stark ({c.Progress:0}, {Honey(c)})");
        Assert.True(Frames.Of(c.Slots[4]).Honey == 0 && c.Slots.Count(Frames.IsFull) == 3, "angebrochene Waben zuerst");
        var log = Hive(true, 10_000, Frames.Full, Frames.Full);
        Cold(log, true, 10);
        Assert.True(System.Math.Abs(Honey(log) - (200 - 2 * Wintering.Need(10_000, 10))) <= 2, $"in der Klotzbeute sind die Waben halb so groß ({Honey(log)})");

        var bare = Hive(false, 20_000, Frames.Drawn);
        Cold(bare, false, 12);
        Assert.True(bare.Progress is > 3_000 and < 6_000 && Colony.StrengthOf(bare.Progress) == 1, $"ohne Vorrat ist es im Frühling schwach ({bare.Progress:0})");
        double weak = bare.Progress;
        for (int i = 0; i < 12 * 9; i++) Colony.Live(bare, 1, false, false, 20_000, 15, 2);
        Assert.True(bare.Progress > weak * 2, $"und erholt sich ({bare.Progress:0})");
        Cold(bare, false, 60);
        Assert.True(bare.Progress < Wintering.Dies, "ein zu langer Winter ohne Honig ist das Ende");
        // ein Tag am Stück oder in kleinen Teilen
        var once = Hive(false, 20_000, F(12));
        var often = Hive(false, 20_000, F(12));
        Colony.Live(once, 1, false, false, 0, -2, 48);
        for (int i = 0; i < 96; i++) Colony.Live(often, 1, false, false, 0, -2, 0.5);
        Assert.True(System.Math.Abs(once.Progress - often.Progress) < 40 && once.Progress < 20_000, $"der Schritt ist egal ({once.Progress:0} / {often.Progress:0})");
    }

    /// <summary>Drei Arten, weniger zu werden: strenger Frost und Blumenmangel enden beim Minimum, nur Hunger im Winter kostet das Volk.</summary>
    [Test]
    public static void OnlyHungerInWinterKillsAColony()
    {
        double After(double temperature, double room, bool honey, int days)
        {
            var c = Hive(false, 20_000, [.. Enumerable.Repeat(honey ? Frames.Full : Frames.Drawn, 8)]);
            for (int i = 0; i < days * 12; i++)
            {
                Colony.Live(c, 1, false, false, room, temperature, 2);
                if (honey && i % 12 == 0) c.Slots[0] = Frames.Full; // es bleibt immer genug da
            }
            return c.Progress;
        }
        Assert.Equal(20_000.0, After(-9, 20_000, true, 30), "satt und nicht strenger als −10 °C: Es ruht nur");
        double frost = After(Bees.ResetTemperature, 20_000, true, 10);
        Assert.True(frost < 20_000 * 0.8 && frost > 20_000 * 0.7, $"strenger Frost kostet auch ein sattes Volk Bienen ({frost:0})");
        Assert.Equal((double)Colony.Least, After(-20, 20_000, true, 400), "aber nie das ganze");
        Assert.Equal((double)Colony.Least, After(20, 0, true, 400), "zu wenige Blumen auch nicht");
        Assert.True(After(-5, 20_000, false, 30) < Wintering.Dies, "ohne Honig stirbt es");
    }

    [Test]
    public static void TheWinterIsForeseen()
    {
        // ein Jahr mit 108 Tagen: kalt von Tag 90 bis Tag 110
        double Year(double day) => day % 108 is >= 90 or < 2 ? -3 : 12;
        double At(double today) => Wintering.ColdAhead(d => Year(today + d), 108);
        Assert.Equal(0.0, At(40), "im Sommer kein Gedanke daran");
        Assert.Equal(0.0, At(80.9), "mehr als neun Tage davor auch nicht");
        Assert.True(At(82) is > 19.9 and < 20.1 && At(100) is > 9.9 and < 10.1, "danach zählt der ganze Rest des Winters");
        Assert.Equal(0.0, At(110.1), "vorbei");
        Assert.Equal(108.0, Wintering.ColdAhead(_ => -20, 108), "im ewigen Eis hört es nicht auf");
        // gemäßigtes Klima, wie es wirklich gerechnet wird
        var climate = new Climate(4711, new Core.Server.WorldSettings(), 0);
        var calendar = new Core.Time.GameCalendar(48, 9);
        double Real(double d) { calendar.TotalDays = 8 * 9 + d; return climate.Temperature(0, WorldConstants.SeaLevel, 0, calendar); }
        double most = Enumerable.Range(0, 40).Max(shift => Wintering.ColdAhead(d => Real(shift + d), 108));
        double frames = Wintering.Need(Colony.MagazineCap(1), most) / 100;
        Console.WriteLine($"  gemäßigter Winter: {most:0.0} kalte Tage, {frames:0.0} Rähmchen für ein volles Volk mit einem Magazin");
        Assert.True(most is > 2 and < 40 && frames < 4, $"der Vorrat ist zu schaffen ({frames:0.0} Rähmchen)");
    }

    [Test]
    public static void FeedingPutsHoneyBackIntoTheCombs()
    {
        var slots = Hive(false, 0, [Frames.Full, Frames.Empty, F(50), F(80)]).Slots;
        Assert.True(Wintering.Hang(slots, 1, false, 0, Core.Items.Honey.Heath) == 1 && Frames.Of(slots[1]) == new Frame(50, 100, false, Core.Items.Honey.Heath), "eine Wabe füllt das leere Rähmchen halb");
        Assert.Equal(new ItemStack(ItemIds.Honeycomb, 1, 0, Core.Items.Honey.Heath), Frames.Cut(slots[1]), "und lässt sich genauso wieder herausschneiden");
        Assert.True(Wintering.Hang(slots, 1, false, 2, 0) == 2 && Frames.IsFull(slots[2]), "zuerst dort, wohin man zeigt");
        Assert.True(Wintering.Hang(slots, 1, false, 3, 0) == 1 && Frames.Of(slots[1]).Sort == Core.Items.Honey.Meadow && Wintering.Hang(slots, 1, false, 3, 0) == -1, "dann ist kein Platz mehr");
        var log = Hive(true, 0, Frames.Full, ItemStack.Empty).Slots;
        Assert.True(Wintering.Hang(log, 1, true, 0, 0) == 1 && Frames.IsFull(log[1]), "in der Klotzbeute hängt sie frei");

        var drawn = Hive(false, 0, [Frames.Drawn, Frames.Drawn, F(50), Frames.Empty]).Slots;
        Assert.Equal(1, Wintering.LitersFit(drawn, false), "zweieinhalb Rähmchen fassen einen ganzen Liter und etwas");
        Wintering.Pour(drawn, false, 1, 0);
        Assert.True(Frames.IsFull(drawn[2]) && Frames.Of(drawn[0]).Honey == 83 && Frames.Of(drawn[3]).Honey == 0, "die vollste zuerst, leere Rähmchen nehmen nichts");
        Assert.Equal(1, Wintering.LitersFit(Hive(true, 0, [.. Enumerable.Repeat(Frames.Drawn, 4)]).Slots, true), "vier halbe Waben");
    }

    [Test]
    public static void TheYieldIsWorthTheWork()
    {
        var skep = Colony.SkepYield(100);
        var log = Colony.MonthlyYield(true, 1, false);
        Assert.True(log.Honey > skep.Honey * 1.3 && log.Honey < skep.Honey * 3, $"Klotzbeute {log.Honey:0.0} l gegen Korb {skep.Honey:0.0} l");
        double last = log.Honey;
        for (int n = 1; n <= Hives.MaxMagazines; n++)
        {
            var (knife, wax) = Colony.MonthlyYield(false, n, false);
            var (spun, none) = Colony.MonthlyYield(false, n, true);
            Assert.True(knife > last && spun > knife * 1.4 && wax > 0 && none == 0, $"{n} Magazine: {knife:0.0} l mit dem Messer, {spun:0.0} l geschleudert");
            last = knife;
        }
        var (best, _) = Colony.MonthlyYield(false, Hives.MaxMagazines, true);
        Assert.True(best > skep.Honey * 6 && best < skep.Honey * 15, $"ein voller Stock lohnt sich gegenüber Körben, aber nicht grenzenlos ({best / skep.Honey:0.0} Körbe)");
        Console.WriteLine($"  Korb {skep}, Klotz {log}, " + string.Join(", ", Enumerable.Range(1, 3).Select(n => $"{n}: {Colony.MonthlyYield(false, n, false)} / {Colony.MonthlyYield(false, n, true).Honey:0.00}")));
    }

    // ---------------- Rähmchen ----------------

    [Test]
    public static void FramesRememberWhatIsInThem()
    {
        foreach (var f in new Frame[] { new(0, 0, false), new(0, 0, true), new(0, 40, true), new(0, 100, false), new(60, 100, false), new(100, 100, false) })
            Assert.Equal(f, Frames.Of(Frames.Make(f)), "gepackt und wieder gelesen");
        Assert.True(Frames.Empty.Data == 0 && Frames.Settled(F(0, 100, true)) == Frames.Drawn, "leer ist null, ausgebaut ist ausgebaut, egal womit es anfing");
        var looks = new[] { ItemStack.Empty, Frames.Empty, Frames.Founded, F(0, 30), Frames.Drawn, F(50), Frames.Full }.Select(Frames.LookOf).ToArray();
        Assert.True(looks.SequenceEqual(Enum.GetValues<FrameLook>()), string.Join(" ", looks));
        Assert.True(Frames.Cut(Frames.Full) == S(ItemIds.Honeycomb, Frames.CombsPerFrame) && Frames.Cut(F(50)) == S(ItemIds.Honeycomb) && Frames.Cut(F(49)).IsEmpty
                    && Frames.Cut(Frames.Drawn) == S(ItemIds.Beeswax, Frames.WaxPerDrawn) && Frames.Cut(Frames.Empty).IsEmpty && Frames.Cut(Frames.Founded).IsEmpty, "was das Messer herausschneidet");
        Assert.Equal("Rähmchen (60 % Honig)", ItemRegistry.Describe(F(60)), "der Name sagt, was darin ist");
        Assert.Equal("Rähmchen (voll, verdeckelt)", ItemRegistry.Describe(Frames.Full), "voll");
        Assert.True(HiveItems.FrameStack == ItemRegistry.Get(ItemIds.HiveFrame).Stack, "gleiche stapeln sich");
    }

    [Test]
    public static void FramesGoInAndOutFromTheTop()
    {
        var slots = Hive(false, 0).Slots;
        Assert.Equal(-1, Hives.Topmost(slots, 3, 2), "leer");
        Assert.Equal(2, Hives.FreeFrom(slots, 3, 2), "das erste kommt ganz nach unten");
        slots[2] = Frames.Full;
        Assert.Equal(8 + 2, Hives.FreeFrom(slots, 2, 2), "das nächste darüber");
        Assert.Equal(1, Hives.FreeFrom(slots, 1, 2), "bei einem Magazin daneben");
        slots[8 + 2] = Frames.Empty;
        Assert.True(Hives.Topmost(slots, 2, 2) == 10 && Hives.TopmostNear(slots, 2, 3) == 10 && Hives.TopmostNear(slots, 2, 5) == -1, "das obere zuerst, daneben greift man auch");
        for (int i = 0; i < 8; i++) slots[i] = Frames.Empty;
        Assert.Equal(-1, Hives.FreeFrom(slots, 1, 4), "voll");
    }

    // ---------------- Kennungen, Anzeige, Zielen ----------------

    [Test]
    public static void HiveBlocksKnowTheirState()
    {
        for (ushort id = BlockIds.LogHive; id < BlockIds.MagazineHiveEnd; id++)
        {
            int top = Hives.TopOf(id);
            var def = BlockRegistry.Get(id);
            Assert.True(def.Box.Y1 == top && top is > 0 and <= 16 && def.Drop == BlockIds.Air, $"{id}: Höhe {top}");
            if (Hives.IsTop(id)) continue;
            ushort other = Hives.With(id, inhabited: !Hives.IsInhabited(id), open: !Hives.IsOpen(id));
            Assert.True(other != id && Modern.FacingOf(other) == Modern.FacingOf(id) && Hives.With(other, Hives.IsInhabited(id), Hives.IsOpen(id)) == id, "hin und zurück");
            ushort above = Hives.TopFor(id);
            Assert.Equal(Hives.Magazines(id) > 1, above != BlockIds.Air, "ab zwei Magazinen steht etwas darüber");
            if (above != 0) Assert.True(Hives.IsTop(above) && Hives.Magazines(above) == Hives.Magazines(id) && Hives.IsOpen(above) == Hives.IsOpen(id) && Modern.FacingOf(above) == Modern.FacingOf(id), "sie passen zusammen");
        }
        var at = new BlockPos(3, 9, 4);
        Assert.True(Hives.Foot(at, Hives.TopFor(Hives.MagazineHive(1, 3))) == at.Offset(0, -1, 0) && Hives.Foot(at, Hives.MagazineHive(1, 3)) == at, "alles gehört zum unteren Block");
        Assert.Equal(3 + 24 + 2 - 16, Hives.TopOf(Hives.TopFor(Hives.MagazineHive(0, 3))), "drei Magazine mit Deckel");
    }

    [Test]
    public static void EveryoneSeesTheFrames()
    {
        ushort hive = Hives.MagazineHive(0, 2, inhabited: true);
        var c = Hive(false, 0, Frames.Full, F(50), Frames.Drawn, F(0, 20), Frames.Founded, Frames.Empty);
        c.Slots[8 + 7] = Frames.Full;
        int woods = Hives.WithWood(Hives.WithWood(0, 0, 3), 1, 5);
        var shown = Hives.Display(hive, new(3, HiveNote.TooCold, woods), c.Slots);
        Assert.True(HiveView.Unpack(new HiveView(4, HiveNote.LowStores, 0xABC, 4, true).Pack()) == new HiveView(4, HiveNote.LowStores, 0xABC, 4, true), "alles passt in eine Zahl");
        Assert.True(Hives.View(shown) == new HiveView(3, HiveNote.TooCold, woods) && Hives.WoodAt(woods, 0) == 3 && Hives.WoodAt(woods, 1) == 5, "Stärke, Zustand und Holz");
        Assert.True(Enumerable.Range(0, 6).Select(i => Hives.LookAt(shown, 0, i)).SequenceEqual([FrameLook.Full, FrameLook.Half, FrameLook.Drawn, FrameLook.Building, FrameLook.Foundation, FrameLook.Empty])
                    && Hives.LookAt(shown, 0, 6) == FrameLook.None && Hives.LookAt(shown, 1, 7) == FrameLook.Full, "jedes Rähmchen");
        Assert.Equal("Volk: stark · 2 von 7 Rähmchen voll · zu kalt", Hives.Line(hive, shown), "Infofeld");
        Assert.Equal("Kein Volk · 0 von 4 Waben voll", Hives.Line(Hives.LogHive(0), Hives.Display(Hives.LogHive(0), default, Hive(true, 0).Slots)), "leere Klotzbeute");
        Assert.True(Hives.ContentText(Hives.TopFor(hive), shown) == Hives.Line(hive, shown) && Hives.ContentText(BlockIds.Skep, shown) is null, "auch über die obere Hälfte");
    }

    [Test]
    public static void AimFindsTheFrameOnEverySide()
    {
        var p = new BlockPos(10, 60, -7);
        for (int facing = 0; facing < 4; facing++)
        {
            ushort open = Hives.MagazineHive(facing, 1, open: true);
            for (int c = 0; c < Hives.FramesPerMagazine; c++)
            {
                float mid = Hives.FramesFrom + (c + 0.5f) * Hives.FramePitch;
                var (x, z, _, _) = Anvils.TurnRect(facing, mid, 6, mid, 6); // dieselbe Drehung wie im Bild
                var eye = new Vec3d(p.X + x / 16, p.Y + 2.5, p.Z + z / 16);
                double distance = 2.5 - Hives.TopOf(open) / 16.0;
                Assert.Equal(new PlaceSpot((byte)c, 1, 0), Hives.Aim(p, open, eye, new(0, -1, 0), distance), $"Richtung {facing}, Rähmchen {c}");
            }
            Assert.Equal(0, (int)Hives.Aim(p, Hives.MagazineHive(facing), new(p.X + 0.5, p.Y + 2, p.Z + 0.5), new(0, -1, 0), 1.2).Y, "zu");
            var (dx, dz) = Facings.Dir(facing);
            var front = new Vec3d(p.X + 0.5 - dx * 2, p.Y + 0.5, p.Z + 0.5 - dz * 2);
            var spot = Hives.Aim(p, Hives.LogHive(facing, open: true), front, new(dx, 0, dz), 1.5625);
            Assert.True(spot.Y == 1 && spot.X is 1 or 2, $"von vorn in die Klotzbeute: {spot}");
            Assert.Equal(0, (int)Hives.Aim(p, Hives.LogHive(facing, open: true), new(p.X + 0.5 + dx * 2, p.Y + 0.5, p.Z + 0.5 + dz * 2), new(-dx, 0, -dz), 1.5625).Y, "von hinten nicht");
            Assert.Equal(1, (int)Hives.Aim(p, (ushort)(BlockIds.Extractor + facing), front + new Vec3d(0, -0.3, 0), new(dx, 0, dz), 1.5625).Y, "unten vorn hängt der Eimer");
        }
    }

    // ---------------- Bilder ----------------

    private static IReadOnlyList<ModelBox> Seen(ushort block, params ItemStack[] slots) =>
        Models.Shown(block, Hives.Display(block, new(0, HiveNote.None, 0), Hive(Hives.IsLog(block), 0, slots).Slots));

    [Test]
    public static void HivesShowTheirCombs()
    {
        foreach (ushort open in new[] { Hives.LogHive(0, open: true), Hives.MagazineHive(0, open: true) })
        {
            ItemStack[] states = [Frames.Empty, Frames.Founded, F(0, 30), Frames.Drawn, F(50), Frames.Full];
            var seen = states.Select(s => string.Join(";", Seen(open, s).Select(b => (b.X0, b.Y0, b.X1, b.Tile, b.TopTile)))).ToList();
            int same = Hives.IsLog(open) ? 1 : 0; // eine leere Wabe gibt es in der Klotzbeute nicht
            Assert.True(seen.Skip(same + 1).Distinct().Count() >= states.Length - 1 - same, $"{BlockRegistry.Get(open).Name}: jeder Zustand sieht anders aus");
            Assert.True(Seen(Hives.With(open, open: false), Frames.Full).Count != Seen(open, Frames.Full).Count, "zu sieht man sie nicht");
        }
        // jedes Rähmchen hat seinen Platz, keines steckt im nächsten
        var all = Seen(Hives.MagazineHive(0, open: true), [.. Enumerable.Repeat(Frames.Full, 8)]).Where(b => b.Tile == T(Hives.TileCapped)).OrderBy(b => b.X0).ToList();
        Assert.True(all.Count == 8 && all.Zip(all.Skip(1)).All(x => x.First.X1 < x.Second.X0) && all[0].X0 > 2.5f && all[^1].X1 < 13.5f, "acht nebeneinander, mit Luft dazwischen");
        // Holzarten
        string Wood(ushort block, int wood) => string.Join(",", Models.Shown(block, Hives.Display(block, new(0, HiveNote.None, wood), Hive(Hives.IsLog(block), 0).Slots)).Select(b => b.Tile).Distinct().Order());
        foreach (ushort block in new[] { Hives.LogHive(0), Hives.MagazineHive(0) })
            Assert.Equal(Hives.WoodCount, Enumerable.Range(0, Hives.WoodCount).Select(w => Wood(block, w)).Distinct().Count(), "jede Holzart sieht anders aus");
        Assert.True(Models.Block(Hives.TopFor(Hives.MagazineHive(0, 3))) is { Count: 0 }, "die obere Hälfte zeichnet die untere mit");
        // höher mit jedem Magazin, und nie außerhalb des Kastens
        for (int n = 1; n <= 3; n++)
        {
            ushort block = Hives.MagazineHive(0, n);
            float top = Models.Shown(block, Hives.Display(block, default, Hive(false, 0).Slots)).Max(b => b.Y1);
            Assert.True(System.Math.Abs(Hives.FloorHeight + n * Hives.MagazineHeight + Hives.LidHeight - top) < 0.2f, $"{n} Magazine: {top}");
        }
    }

    [Test]
    public static void ItemsLookLikeTheirState()
    {
        var frames = new[] { Frames.Empty, Frames.Founded, F(0, 30), Frames.Drawn, F(50), Frames.Full }.Select(HiveLooks.IdOf).ToList();
        Assert.True(frames[0] == ItemIds.HiveFrame && frames.Distinct().Count() == 6 && frames.Skip(1).All(HiveLooks.Is) && frames.All(f => HiveLooks.ItemOf(f) == ItemIds.HiveFrame), "sechs Bilder für das Rähmchen");
        Assert.True(HiveLooks.IdOf(S(ItemIds.HiveMagazine, 1, 0, 4)) is var birch && HiveLooks.Is(birch) && HiveLooks.IdOf(S(ItemIds.HiveMagazine)) == ItemIds.HiveMagazine, "Holzart des Magazins");
        Assert.True(HiveLooks.IdOf(S(ItemIds.Beeswax, 1, 3)) == ItemIds.Beeswax && HiveLooks.IdOf(ItemStack.Empty) == 0 && !HiveLooks.Is(BlockIds.LogHive), "alles andere bleibt");
        // Mitspieler und Dinge am Boden erfahren nur, was man sieht: Es reicht für dasselbe Bild
        var seen = new[] { Frames.Empty, Frames.Founded, F(0, 30), Frames.Drawn, F(50), Frames.Full, S(ItemIds.HiveMagazine, 1, 0, 4), S(BlockIds.LogHive, 1, 0, 2), S(ItemIds.Honeycomb, 3, 0, 1),
            S(ItemIds.BucketHoney, 1, 7, 2), Wrapping.Wrap(S(ItemIds.Bread, 4, 900), S(ItemIds.WaxCloth, 1, 5)), Wrapping.Wrap(S(ItemIds.Soybean, 2), S(ItemIds.WaxCloth)) };
        foreach (var s in seen) Assert.Equal(HiveLooks.IdOf(s), HiveLooks.IdOf(HeldLook.Of(s)), $"{ItemRegistry.Describe(s)} sieht beim Mitspieler gleich aus");
        foreach (var food in ItemRegistry.All.Where(d => Wrapping.Fits(S(d.Id))))
            Assert.True(Wrapping.Wrap(S(food.Id), S(ItemIds.WaxCloth)) is var bundle && HiveLooks.IdOf(HeldLook.Of(bundle)) == HiveLooks.IdOf(bundle), $"{food.Name} im Wachstuch sieht beim Mitspieler gleich aus");
        Assert.True(HeldLook.Of(Wrapping.Wrap(S(ItemIds.Bread, 4, 900), S(ItemIds.WaxCloth, 1, 5))) == HeldLook.Of(Wrapping.Wrap(S(ItemIds.Bread), S(ItemIds.WaxCloth))), "Frische und Abnutzung meldet es nicht");
        var pictures = frames.Append(birch).Select(id => Convert.ToHexString(System.Security.Cryptography.MD5.HashData(BodyIcons.Image(id)))).ToList();
        Assert.Equal(pictures.Count, pictures.Distinct().Count(), "jedes hat sein eigenes Bild");
        foreach (ushort id in new ushort[] { BlockIds.LogHive, BlockIds.MagazineHive, BlockIds.Extractor, ItemIds.HiveMagazine, ItemIds.HiveFrame, ItemIds.WaxSheet })
            Assert.True(BodyIcons.Is(id) && BodyIcons.Image(id).Where((_, i) => i % 4 == 3).Count(a => a > 0) > 400, $"{ItemRegistry.Get(id).Name} hat ein Bild");
    }

    // ---------------- Rezepte ----------------

    [Test]
    public static void RecipesKeepTheWoodAndEmptyTheFrame()
    {
        static ItemStack[] Grid(params ItemStack[] cells) => [.. cells, .. Enumerable.Repeat(ItemStack.Empty, 9 - cells.Length)];
        var birch = Trees.All.First(t => t.Name.Contains("Birke"));
        ItemStack p = S(Boards.OfPlanks(birch.Planks), 4), cord = S(ItemIds.Cordage, 4), knife = S(ItemRegistry.All.First(i => i.Tool?.Kind == ToolKind.Knife).Id);
        var magazine = Recipes.Match(Grid(p, ItemStack.Empty, p, p, cord, p));
        Assert.True(magazine?.Output is { Id: ItemIds.HiveMagazine } m && Hives.TreeOf(m.Extra) == birch, "Magazin aus Birke");
        Assert.Equal($"Magazin ({birch.Name})", ItemRegistry.Describe(magazine!.Output), "steht im Namen");
        var frames = Recipes.Match(Grid(S(ItemIds.Stick), ItemStack.Empty, ItemStack.Empty, cord, ItemStack.Empty, ItemStack.Empty, p));
        Assert.True(frames?.Output == Frames.Empty.WithCount(HiveItems.FramesPerCraft), "Rähmchen aus Brettchen und Schnur");
        var cut = Recipes.Match(Grid(knife, ItemStack.Empty, ItemStack.Empty, Frames.Full));
        Assert.True(cut?.Output == S(ItemIds.Honeycomb, Frames.CombsPerFrame) && HiveItems.Leftover(cut, Frames.Full) == Frames.Empty && HiveItems.Leftover(cut, knife).IsEmpty, "Messer im Raster");
        Assert.True(Recipes.Match(Grid(knife, ItemStack.Empty, ItemStack.Empty, Frames.Empty)) is null, "aus einem leeren kommt nichts");
        Assert.True(Recipes.Match(Grid(knife, ItemStack.Empty, ItemStack.Empty, Frames.Drawn))?.Output.Id == ItemIds.Beeswax, "aus der leeren Wabe Wachs");
        Assert.True(Recipes.Match(Grid(Frames.Empty, S(ItemIds.WaxSheet)))?.Output == Frames.Founded && Recipes.Match(Grid(Frames.Full, S(ItemIds.WaxSheet))) is null, "Wachsplatte nur in ein leeres");
        Assert.True(!CraftBook.CanMake(ItemIds.Honeycomb) && CraftBook.For(ItemIds.HiveFrame).All(r => r.Recipe.Output == Frames.Empty.WithCount(HiveItems.FramesPerCraft)), "Fertiger lassen volle Rähmchen in Ruhe");
        foreach (ushort made in new ushort[] { BlockIds.LogHive, BlockIds.MagazineHive, BlockIds.Extractor, ItemIds.WaxSheet })
            Assert.True(Recipes.All.Any(r => r.Output.Id == made) && ItemCatalog.Listed.Any(i => i.Id == made), $"{ItemRegistry.Get(made).Name}: Rezept und Eintrag");
        Assert.True(Recipes.All.Where(r => r.Id is >= 3280 and < 3320).All(r => !r.Inputs.Contains(ItemIds.HiveFrame) || r.Id is 3285 or 3286), "Nummern");
    }

    // ---------------- Honigschleuder ----------------

    [Test]
    public static void SpinningEmptiesTheFrames()
    {
        ItemStack[] slots = [Frames.Full, F(50), Frames.Drawn, ItemStack.Empty, ItemStack.Empty, ItemStack.Empty];
        Assert.True(Extracting.HasWork(slots) && Extracting.Takes(Frames.Full) && !Extracting.Takes(Frames.Drawn) && !Extracting.Takes(Frames.Empty), "nur Rähmchen mit Honig");
        double liters = 0;
        for (int i = 0; i < 10; i++) liters += Extracting.Spin(slots, 10);
        Assert.True(System.Math.Abs(1.5 * Extracting.LitersPerFrame - liters) < 1e-9, $"anderthalb Rähmchen Honig ({liters})");
        Assert.True(!Extracting.HasWork(slots) && slots[0] == Frames.Drawn && slots[1] == Frames.Drawn && slots[3].IsEmpty, "die ausgebauten Waben bleiben");
        slots[0] = Frames.Full;
        slots[Extracting.HoneySlot] = S(ItemIds.HoneyLiquid, Extracting.KettleLiters);
        Assert.True(!Extracting.HasWork(slots), "der Kessel ist voll");
        foreach (var v in new ExtractorView[] { default, new(Hives.PackLooks(slots, 0, 4), 60, 11, true), new(0xFFF, 7, 0, false) })
            Assert.Equal(v, ExtractorView.Unpack(v.Pack()), "gepackt");
        Assert.Equal("1 von 4 Rähmchen · 1,5 l im Kessel · 3 l im Eimer", Extracting.Line(new(Hives.PackLooks([Frames.Full, default, default, default], 0, 4), 15, 4, true)), "Infofeld");
        // der Korb zeigt, was darin hängt, und bleibt im Kessel
        var cage = Models.ExtractorCage(new((int)FrameLook.Full | (int)FrameLook.Drawn << 3, 0, 0, true));
        Assert.True(cage.Any(b => b.Tile == T(Hives.TileCapped)) && cage.Any(b => b.Tile == T(Hives.TileDrawn)) && cage.Count > Models.ExtractorCage(default).Count, "Rähmchen im Korb");
        double reach = cage.Max(b => new[] { (b.X0, b.Z0), (b.X1, b.Z0), (b.X0, b.Z1), (b.X1, b.Z1) }.Max(c => System.Math.Sqrt(c.Item1 * c.Item1 + c.Item2 * c.Item2)));
        Assert.True(reach < 5.62, $"nichts stößt an die Kesselwand ({reach:0.00} Pixel von der Achse)");
        Assert.True(Models.Shown(BlockIds.Extractor, [Extracting.Marker(new(0, 30, 6, false))]).Any(b => b.Tile == T(Hives.TileHoneyTop)), "Honig im Kessel und im Eimer");
        Assert.True(PowerNet.Spins(BlockIds.Extractor) && Models.Spinning(BlockIds.Extractor).Count > 0, "hängt an der Welle");
    }

    [Test]
    public static void StingsDependOnMood()
    {
        Assert.True(Bees.TakeSting(4, false, false) > Bees.TakeSting(2, false, false) && Bees.TakeSting(2, true, false) > Bees.TakeSting(2, false, false)
                    && Bees.TakeSting(2, true, true) > Bees.TakeSting(2, false, true) && Bees.TakeSting(0, true, true) == 0, "stark, Regen, Nacht: gereizter");
        Assert.True(Bees.TakeSting(4, true, true) < Bees.StingChance, "aber nie so wie beim Zerschlagen");
    }

    [Test]
    public static void TheLexiconExplainsTheOrder()
    {
        var page = Lexicon.Pages.First(p => p.Id == "guide:beuten");
        string text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        Assert.True(text.IndexOf("Klotzbeute", StringComparison.Ordinal) < text.IndexOf("Honigschleuder", StringComparison.Ordinal), "erst die Klotzbeute, dann die Schleuder");
        Assert.True(text.Contains($"{Colony.MonthlyYield(false, 3, true).Honey:0.#} l") && text.Contains($"{Colony.SkepBrings:N0}"), "Zahlen aus den Regeln");
        Assert.True(Lexicon.ItemFor(Hives.MagazineHive(2, 3, inhabited: true)) == BlockIds.MagazineHive && Lexicon.Find(Lexicon.ItemPageId(ItemIds.HiveFrame)) is not null, "von Block und Gegenstand aus zu finden");
    }
}
