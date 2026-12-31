using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bewohner der Bauwerke (Regeln und Server) und der Artikel „Ruinen und Bauwerke“.</summary>
public static class StructureLifeTests
{
    /// <summary>Ein Bauwerk mit einer einzigen Spawn-Markierung in der Mitte (ein Block über dem Boden): nur für die Regeln, es baut nichts.</summary>
    private static StructureDef Def(string key, string name, Epoch epoch) =>
        new(key, name, epoch, 8, c =>
        {
            c.Marker(0, 1, 0, MarkerKind.Spawn);
            c.Marker(0, 0, 0, MarkerKind.Center);
        }) { Up = 8, About = $"{name}: nur zum Prüfen." };

    private static readonly StructureDef Camp = Def("test_camp", "Prüflager", Epoch.Stone);
    private static readonly StructureDef Barrow = Def("test_barrow", "Prüfhügelgrab", Epoch.Stone);
    private static readonly StructureDef Tower = Def("test_tower", "Prüfturm", Epoch.Bronze);
    private static readonly StructureDef Moat = Def("test_moat", "Burggraben", Epoch.Iron);

    // ---------------- Wer erscheint ----------------

    [Test]
    public static void KindFollowsLightAndTimeOfDay()
    {
        var plain = StructureLife.For(Tower);
        var camp = StructureLife.For(Camp);
        var grave = StructureLife.For(Barrow);
        const double Noon = 1.0, Night = 0.0;
        void Is(StructureLife.Residents who, int sky, int block, double daylight, double roll, EntityKind? expected, string what) =>
            Assert.Equal(expected, StructureLife.PickKind(who, sky, block, daylight, roll), what);

        // dunkel (höchstens 6): Klüftling, bei Tag wie bei Nacht, im Lager wie im Turm
        foreach (var who in new[] { plain, camp, grave })
            foreach (double daylight in new[] { Noon, Night })
            {
                Is(who, 0, 0, daylight, 0.1, EntityKind.Crawler, "Dunkel: Klüftling");
                Is(who, StructureLife.DarkLight, StructureLife.DarkLight, daylight, 0.9, EntityKind.Crawler, "Licht 6 ist noch dunkel");
            }
        // Dämmerlicht (7 bis 11 vom Himmel): niemand, auch nachts
        foreach (int sky in new[] { StructureLife.DarkLight + 1, StructureLife.OpenSky - 1 })
            Is(plain, sky, 0, Night, 0.1, null, "Dämmerlicht: niemand");
        // Feuerlicht über 6 hält alle fern, im Dunkeln wie im Freien
        foreach (var who in new[] { plain, camp, grave })
            foreach (int sky in new[] { 0, 15 })
                Is(who, sky, StructureLife.DarkLight + 1, Night, 0.1, null, "Feuerlicht: niemand");
        // im Freien: nachts Schlickgänger, bei Tag niemand
        Is(plain, 15, 0, Night, 0.1, EntityKind.Mudwalker, "Nachts im Freien: Schlickgänger");
        Is(plain, StructureLife.OpenSky, 0, Night, 0.1, EntityKind.Mudwalker, "Im Freien ab Himmelslicht 12");
        Is(plain, 15, 0, Noon, 0.1, null, "Bei Tag im Freien: niemand");
        Is(plain, 15, 0, StructureLife.NightDaylight + 0.05, 0.1, null, "Dämmerung ist noch nicht Nacht");
        Is(plain, 15, 0, StructureLife.NightDaylight, 0.1, EntityKind.Mudwalker, "Nacht bis zur Grenze");
        // Lager der Stein- und Kupferzeit: auch Wölfe im Freien (bei Tag nur sie, nachts jeder zweite)
        Is(camp, 15, 0, Noon, 0.9, EntityKind.Wolf, "Bei Tag im Lager: Wolf");
        Is(camp, 15, 0, Night, StructureLife.WolfShare - 0.01, EntityKind.Wolf, "Nachts im Lager: Wolf");
        Is(camp, 15, 0, Night, StructureLife.WolfShare + 0.01, EntityKind.Mudwalker, "Nachts im Lager: sonst Schlickgänger");
        Is(camp, 0, 0, Noon, 0.1, EntityKind.Crawler, "Im Dunkeln wohnt auch im Lager nur der Klüftling");
        // das Hügelgrab: nur Klüftlinge, im Freien nichts
        Is(grave, 15, 0, Night, 0.1, null, "Grab im Freien nachts: niemand");
        Is(grave, 15, 0, Noon, 0.1, null, "Grab im Freien bei Tag: niemand");
        // ein Bauwerk ohne Klüftlinge hat im Dunkeln niemanden
        Assert.Equal<EntityKind?>(null, StructureLife.PickKind(StructureLife.Residents.None, 0, 0, Night, 0.1), "keine Bewohner, keine Art");
    }

    [Test]
    public static void ResidentsFollowEpochAndGraves()
    {
        foreach (var epoch in RuinChests.Epochs)
        {
            var who = StructureLife.For(Def("e_" + epoch, "Bau " + epoch, epoch));
            Assert.True(who.Crawlers && who.Mudwalkers, $"{epoch}: Klüftlinge und Schlickgänger");
            Assert.Equal(epoch is Epoch.Stone or Epoch.Copper, who.Wolves, $"{epoch}: Wölfe nur in Stein- und Kupferzeit");
        }
        foreach (var grave in new[] { Barrow, Def("hill_grave", "Grabkammer", Epoch.Copper), Def("tomb_1", "Gruft", Epoch.Bronze) })
        {
            var who = StructureLife.For(grave);
            Assert.True(StructureLife.IsGrave(grave) && who.Crawlers && !who.Mudwalkers && !who.Wolves, $"{grave.Name}: nur Klüftlinge");
        }
        Assert.True(!StructureLife.IsGrave(Moat) && !StructureLife.IsGrave(Camp) && !StructureLife.IsGrave(Tower), "ein Graben ist kein Grab");
        Assert.True(StructureLife.For(Moat).Mudwalkers, "die Burg mit Graben hat Schlickgänger");
    }

    // ---------------- Wo und wann ----------------

    [Test]
    public static void WorldOptionsSwitchResidentsOff()
    {
        Assert.True(!StructureLife.Enabled(CreatureHostility.Off, 100, 0), "„Monster aus“: es erscheint nichts");
        Assert.True(StructureLife.Enabled(CreatureHostility.Aggressive, 0, 0) && StructureLife.Enabled(CreatureHostility.Passive, 0, 0), "sonst schon");
        Assert.True(!StructureLife.Enabled(CreatureHostility.Aggressive, 1.9, 2) && StructureLife.Enabled(CreatureHostility.Aggressive, 2, 2), "Gnadentage am Anfang");
    }

    [Test]
    public static void RangeAndViewConeKeepResidentsOutOfSight()
    {
        Assert.True(!StructureLife.InRange(StructureLife.MinDistance - 0.1) && StructureLife.InRange(StructureLife.MinDistance)
                    && StructureLife.InRange(StructureLife.MaxDistance) && !StructureLife.InRange(StructureLife.MaxDistance + 0.1), "16 bis 48 Blöcke");
        var player = new Vec3d(100, 70, 100);
        // Blickrichtung wie im Spiel: Gier 0 schaut nach −z, Gier π/2 nach −x
        Assert.True(StructureLife.InFront(player, 0, 100, 70), "gerade voraus");
        Assert.True(!StructureLife.InFront(player, 0, 100, 130), "hinter dem Spieler");
        Assert.True(!StructureLife.InFront(player, 0, 130, 100) && !StructureLife.InFront(player, 0, 70, 100), "neben dem Spieler");
        Assert.True(StructureLife.InFront(player, System.Math.PI / 2, 70, 100) && !StructureLife.InFront(player, System.Math.PI / 2, 100, 70), "gedreht");
        double edge = StructureLife.FrontHalfAngle * System.Math.PI / 180;
        Assert.True(StructureLife.InFront(player, 0, 100 + 30 * System.Math.Sin(edge - 0.03), 100 - 30 * System.Math.Cos(edge - 0.03)), "knapp im Sichtfeld");
        Assert.True(!StructureLife.InFront(player, 0, 100 + 30 * System.Math.Sin(edge + 0.03), 100 - 30 * System.Math.Cos(edge + 0.03)), "knapp daneben");
    }

    [Test]
    public static void CapsLimitTheNumberOfResidents()
    {
        // an der Markierung höchstens zwei im Umkreis
        Assert.Equal(2, StructureLife.MaxResidents, "zwei Bewohner");
        Assert.True(StructureLife.HasRoom(EntityKind.Crawler, 0, 0, 0) && StructureLife.HasRoom(EntityKind.Crawler, 1, 0, 0), "noch Platz");
        Assert.True(!StructureLife.HasRoom(EntityKind.Crawler, 2, 0, 0) && !StructureLife.HasRoom(EntityKind.Wolf, 3, 0, 0), "voll");
        // und die gewöhnlichen Grenzen: Monster 8 je Spieler, Raubtiere (auch Wölfe) 4
        Assert.True(StructureLife.HasRoom(EntityKind.Mudwalker, 0, GameServer.MonstersPerPlayer - 1, 99), "ein Monster darf noch dazu");
        Assert.True(!StructureLife.HasRoom(EntityKind.Mudwalker, 0, GameServer.MonstersPerPlayer, 0), "Monster-Grenze");
        Assert.True(StructureLife.HasRoom(EntityKind.Wolf, 0, 99, Hunger.MostHunters - 1), "ein Wolf darf noch dazu");
        Assert.True(!StructureLife.HasRoom(EntityKind.Wolf, 0, 0, Hunger.MostHunters), "Grenze der Raubtiere");
        Assert.True(StructureLife.CheckTicks >= 2 * GameServer.TicksPerSecond && StructureLife.Chance > 0 && StructureLife.Chance < 0.5, "alle paar Sekunden, mit kleiner Wahrscheinlichkeit");
    }

    // ---------------- Am Server ----------------

    private sealed class Rig(GameServer server, GameClient client, BlockPos feet, Action pump)
    {
        public GameServer Server => server;
        public Vec3d Start => client.StartPosition;

        /// <summary>Die Markierung: 24 Blöcke hinter dem Spieler (nicht in seinem Blickfeld), im selben Gelände.</summary>
        public BlockPos Site { get; } = BehindThePlayer(client, feet);

        public void Until(Func<bool> condition, string what, int timeoutMs = 15000) => Assert.Eventually(condition, pump, what, timeoutMs);

        private static BlockPos BehindThePlayer(GameClient client, BlockPos feet)
        {
            double yaw = client.StartYaw;
            return new BlockPos(feet.X + (int)System.Math.Round(24 * System.Math.Sin(yaw)), feet.Y, feet.Z + (int)System.Math.Round(24 * System.Math.Cos(yaw)));
        }

        public void Hour(double hour)
        {
            client.SendChat(FormattableString.Invariant($"/zeit {hour}"));
            Assert.Eventually(() => System.Math.Abs(client.Calendar.HourOfDay - hour) < 0.2, pump, $"Uhr auf {hour}");
        }

        /// <summary>Baut um die Markierung eine Stelle: „open“ unter freiem Himmel, „dark“ ein geschlossener Raum, „lit“ derselbe Raum mit einer Fackel.</summary>
        public BlockPos Stage(StructureDef def, string kind)
        {
            var plan = StructurePlan.Create(server.Generator, def, Site.X, Site.Z);
            var marker = plan.Build().Markers.First(m => m.Kind == MarkerKind.Spawn).Pos;
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -7; dz <= 7; dz++)
            for (int dx = -7; dx <= 7; dx++)
            {
                blocks.Add((marker.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 20; dy++) blocks.Add((marker.Offset(dx, dy, dz), BlockIds.Air));
                if (kind == "open") continue;
                bool wall = System.Math.Abs(dx) == 7 || System.Math.Abs(dz) == 7;
                for (int dy = 0; dy <= 4; dy++)
                    if (wall || dy == 4) blocks.Add((marker.Offset(dx, dy, dz), BlockIds.Stone));
            }
            if (kind == "lit") blocks.Add((marker.Offset(1, 0, 0), BlockIds.Torch));
            Assert.Eventually(() => client.World.HasChunk(marker.Chunk), pump, "Chunk an der Markierung");
            server.SetBlocks([.. blocks]);
            Assert.Eventually(() => client.World.GetBlock(marker) == BlockIds.Air && client.World.GetBlock(marker.Offset(0, -1, 0)) == BlockIds.Stone,
                pump, "die Stelle steht");
            server.RemoveCreaturesNearForTest(marker.Center, 80);
            var plans = new List<StructurePlan> { plan };
            server.StructurePlansForTest = (_, _, _) => plans;
            Assert.True(!StructureLife.InFront(client.StartPosition, client.StartYaw, marker.X + 0.5, marker.Z + 0.5), "die Markierung liegt hinter dem Spieler");
            Assert.True(StructureLife.InRange((marker.Center - client.StartPosition).Length), "und im Abstand");
            return marker;
        }

        /// <summary>Ein Durchgang ohne Warten und ohne Zufall; was erschienen ist (Art und Ort), und danach, was im Umkreis steht.</summary>
        public EntityKind[] Spawn(BlockPos marker)
        {
            int[] ids = server.StructureLifeForTest();
            var around = server.CreaturesNearForTest(marker.Center, 30);
            Assert.True(ids.Length <= 1, "je Spieler und Durchgang höchstens einer");
            return [.. around.Select(c => c.Kind)];
        }

        public void Clear(BlockPos marker) => server.RemoveCreaturesNearForTest(marker.Center, 80);
    }

    private static void Run(Action<Rig> body, WorldSettings? settings = null, bool creatures = false)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 3,
                Admins = ["Anna"], SpawnCreatures = creatures, Settings = settings ?? new WorldSettings(),
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk am Start");
            body(new Rig(server, a, feet, Pump));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    [Test]
    public static void ServerLetsResidentsAppearWhereTheRulesSayAndNoMoreThanTwo() => Run(r =>
    {
        // ein dunkler Raum: Klüftlinge, bei Nacht wie bei Tag, aber nie mehr als zwei
        foreach (double hour in new[] { 23.0, 12.0 })
        {
            r.Hour(hour);
            var marker = r.Stage(Tower, "dark");
            Assert.Equal(1, r.Spawn(marker).Length, $"{hour} Uhr: der erste Bewohner");
            Assert.Equal(2, r.Spawn(marker).Length, $"{hour} Uhr: der zweite");
            Assert.Equal(2, r.Spawn(marker).Length, $"{hour} Uhr: nicht mehr als zwei");
            Assert.Equal(2, r.Spawn(marker).Length, $"{hour} Uhr: auch beim vierten Mal");
            var near = r.Server.CreaturesNearForTest(marker.Center, 30);
            Assert.True(near.All(c => c.Kind == EntityKind.Crawler), $"{hour} Uhr: im Dunkeln nur Klüftlinge");
            Assert.True(near.All(c => System.Math.Abs(c.At.X - (marker.X + 0.5)) < 4 && System.Math.Abs(c.At.Z - (marker.Z + 0.5)) < 4), "sie erscheinen an der Markierung");
            r.Clear(marker);
            Assert.Equal(1, r.Spawn(marker).Length, "nach dem Verschwinden wieder Platz");
        }
    });

    [Test]
    public static void ServerFollowsLightAndTimeInTheOpenAndNearFire() => Run(r =>
    {
        // im Freien bei Tag: nichts (Bronzezeit), im Lager der Steinzeit ein Wolf, aber noch nicht am ersten halben Tag der Welt
        r.Hour(12);
        var marker = r.Stage(Tower, "open");
        Assert.Equal(0, r.Spawn(marker).Length, "bei Tag im Freien erscheint nichts");
        marker = r.Stage(Camp, "open");
        Assert.Equal(0, r.Spawn(marker).Length, "in einer neuen Welt noch kein Wolf");
        r.Server.PassDaysForTest(1);
        marker = r.Stage(Camp, "open");
        // so weit weg vom Spieler wie jedes neue Raubtier; für die übrigen Bewohner gilt der kürzere Abstand
        var away = r.Start - marker.Center;
        away = new Vec3d(away.X, 0, away.Z) * (1 / System.Math.Sqrt(away.X * away.X + away.Z * away.Z));
        double least = Packs.LeastDistance(EntityKind.Wolf, 0, 0);
        EntityKind[] From(double far)
        {
            r.Server.WalkForTest("Anna", marker.Center + away * far);
            r.Server.RemoveCreaturesNearForTest(marker.Center, 80);
            return r.Spawn(marker);
        }
        Assert.True(least > StructureLife.MinDistance + 2 && From(least - 1).Length == 0, $"kein Wolf unter {least:0} Blöcken");
        Assert.True(From(least + 1) is [EntityKind.Wolf], "bei Tag im Freien eines Steinzeitlagers: ein Wolf");
        r.Server.WalkForTest("Anna", r.Start);

        // nachts im Freien: Schlickgänger
        r.Hour(23);
        marker = r.Stage(Tower, "open");
        var night = r.Spawn(marker);
        Assert.True(night.Length == 1 && night[0] == EntityKind.Mudwalker, "nachts im Freien: ein Schlickgänger");

        // eine Fackel im Raum hält alle fern, auch bei Nacht
        marker = r.Stage(Tower, "lit");
        Assert.Equal(0, r.Spawn(marker).Length, "bei Fackellicht erscheint nichts");
        // dasselbe Hügelgrab: im Dunkeln ein Klüftling, im Freien niemand
        marker = r.Stage(Barrow, "open");
        Assert.Equal(0, r.Spawn(marker).Length, "das Hügelgrab hat im Freien niemanden");
        marker = r.Stage(Barrow, "dark");
        Assert.True(r.Spawn(marker) is [EntityKind.Crawler], "im dunklen Hügelgrab ein Klüftling");
    });

    [Test]
    public static void ServerChecksTheStructuresOnItsOwnEveryFewSeconds() => Run(r =>
    {
        // ohne Aufruf von außen: der Takt des Servers prüft alle vier Sekunden (bei Tag, damit nicht gleich acht gewöhnliche Monster die Grenze füllen)
        r.Hour(12);
        var marker = r.Stage(Tower, "dark");
        r.Server.StructureLifeChance = 1;
        r.Until(() => r.Server.CreaturesNearForTest(marker.Center, 4).Any(c => c.Kind == EntityKind.Crawler), "ein Bewohner erscheint von selbst", 25000);
        r.Until(() => r.Server.CreaturesNearForTest(marker.Center, 24).Count(c => c.Kind == EntityKind.Crawler) >= 2, "und ein zweiter", 25000);
        Assert.True(r.Server.CreaturesNearForTest(marker.Center, 24).Count(c => c.Kind == EntityKind.Crawler) <= StructureLife.MaxResidents, "nicht mehr als zwei");
        r.Server.StructureLifeChance = StructureLife.Chance;
    }, creatures: true);

    [Test]
    public static void ServerSpawnsNothingWithMonstersOffOrInTheGraceDays()
    {
        Run(r =>
        {
            r.Hour(23);
            var marker = r.Stage(Tower, "dark");
            Assert.Equal(0, r.Spawn(marker).Length, "„Monster aus“: auch in der dunkelsten Kammer erscheint nichts");
            Assert.Equal(0, r.Spawn(marker).Length, "und auch beim zweiten Mal nicht");
            marker = r.Stage(Camp, "open");
            Assert.Equal(0, r.Spawn(marker).Length, "„Monster aus“: auch keine Wölfe");
        }, new WorldSettings { CreatureHostility = CreatureHostility.Off });

        // „Monster friedlich“ lässt sie erscheinen (sie greifen nur an, wenn man sie reizt), wie alle anderen Monster auch
        Run(r =>
        {
            r.Hour(23);
            var marker = r.Stage(Tower, "dark");
            Assert.Equal(1, r.Spawn(marker).Length, "friedliche Monster erscheinen");
        }, new WorldSettings { CreatureHostility = CreatureHostility.Passive });

        Run(r =>
        {
            r.Hour(23);
            var marker = r.Stage(Tower, "dark");
            Assert.Equal(0, r.Spawn(marker).Length, "in den Gnadentagen erscheint nichts");
        }, new WorldSettings { GraceDays = 5 });

        // die Stärke der Kreaturen ändert nichts am Erscheinen, nur am Schaden
        Run(r =>
        {
            r.Hour(23);
            var marker = r.Stage(Tower, "dark");
            Assert.Equal(1, r.Spawn(marker).Length, "bei doppelter Stärke erscheint wie sonst einer");
        }, new WorldSettings { CreatureStrength = 2 });
    }

    // ---------------- Der Artikel ----------------

    private static IReadOnlyList<string> TableOf(LexiconPage page, string headerStart) =>
        page.Parts.First(p => p.Kind == PartKind.Table && p.Lines[0].StartsWith(headerStart, StringComparison.Ordinal)).Lines;

    [Test]
    public static void RuinsGuideExistsAndIsListed()
    {
        var page = Lexicon.Find("guide:ruinen");
        Assert.True(page is not null, "es gibt den Artikel guide:ruinen");
        Assert.True(Lexicon.Guides.Any(g => g.Id == "guide:ruinen") && page!.Category == Lexicon.Craft && page.Title == "Ruinen und Bauwerke", "im Index, bei Handwerk und Bauen");
        Assert.True(Lexicon.Search("Ruinen").Any(p => p.Id == "guide:ruinen") && Lexicon.Search("Bauwerke").Any(p => p.Id == "guide:ruinen"), "die Suche findet ihn");
        Assert.True(Lexicon.Pages.Count(p => p.Id == "guide:ruinen") == 1, "einmal");
    }

    [Test]
    public static void RuinsGuideTableHasARowPerStructure()
    {
        // die echte Liste (leer oder voll): eine Zeile je Bauwerk, dazu der Kopf
        var all = Lexicon.Find("guide:ruinen")!;
        if (StructureRegistry.All.Count > 0)
        {
            var rows = TableOf(all, "Bauwerk|Epoche");
            Assert.Equal(StructureRegistry.All.Count + 1, rows.Count, "eine Zeile je Bauwerk der Welt");
            foreach (var def in StructureRegistry.All)
                Assert.True(rows.Any(l => l.StartsWith(def.Name + "|", StringComparison.Ordinal) && l.EndsWith("|" + def.About, StringComparison.Ordinal)), $"{def.Name}: Zeile mit dem Satz aus About");
        }
        else Assert.True(!all.Parts.Any(p => p.Kind == PartKind.Table && p.Lines[0].StartsWith("Bauwerk|Epoche", StringComparison.Ordinal)), "ohne Bauwerke keine Tabelle");

        // mit Test-Bauwerken: Name, Epoche und Satz, die älteren zuerst
        var page = Lexicon.RuinsPage([Tower, Camp, Barrow, Moat]);
        var table = TableOf(page, "Bauwerk|Epoche|Was man dort findet");
        Assert.Equal(5, table.Count, "Kopf und vier Zeilen");
        Assert.Equal("Prüflager|Stein|Prüflager: nur zum Prüfen.", table[1], "älteste zuerst, mit Epoche und Satz");
        Assert.Equal("Prüfhügelgrab|Stein|Prüfhügelgrab: nur zum Prüfen.", table[2], "in der Reihenfolge der Liste");
        Assert.Equal("Prüfturm|Bronze|Prüfturm: nur zum Prüfen.", table[3], "Bronze");
        Assert.Equal("Burggraben|Eisen|Burggraben: nur zum Prüfen.", table[4], "Eisen");
        Assert.True(page.Parts.Any(p => p.Kind == PartKind.Text && p.Lines[0].StartsWith("Prüfhügelgrab: Hier wohnen nur Klüftlinge", StringComparison.Ordinal)), "das Grab hat nur Klüftlinge");
        // ohne Bauwerke steht ein Satz statt der Tabelle
        var empty = Lexicon.RuinsPage([]);
        Assert.True(!empty.Parts.Any(p => p.Kind == PartKind.Table && p.Lines[0].StartsWith("Bauwerk|Epoche", StringComparison.Ordinal))
                    && empty.Parts.Any(p => p.Kind == PartKind.Text && p.Lines[0].Contains("noch keine Bauwerke")), "leere Liste");
        Assert.True(Lexicon.RuinRows([]).Count == 1, "nur der Kopf");
    }

    [Test]
    public static void RuinsGuideStatesTheRulesOfTheWorld()
    {
        var page = Lexicon.RuinsPage([Camp]);
        string text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        Assert.True(text.Contains($"{StructureGrid.CellSize} × {StructureGrid.CellSize}") && text.Contains($"{StructureGrid.SpawnClear} Blöcke"), "Feld und freier Bereich um den Start");
        Assert.True(text.Contains($"je {(int)StructureGrid.EpochBand} Blöcke eine Epoche"), "Zonen von 450 Blöcken");
        var zones = TableOf(page, "Epoche|Abstand vom Start");
        Assert.Equal(RuinChests.EpochCount + 1, zones.Count, "eine Zeile je Epoche");
        Assert.Equal("Stein|0 bis 450 Blöcke|225 Blöcke", zones[1], "Steinzeit");
        Assert.Equal("Industrie|ab 2250 Blöcke|2475 Blöcke", zones[^1], "Industrie");
        var chance = TableOf(page, "Abstand vom Start|Wahrscheinlichkeit");
        Assert.Equal("70 Blöcke|0 %", chance[1], "nahe am Start nichts");
        Assert.True(chance[^1].EndsWith($"|{StructureGrid.MaxChance * 100:0} %", StringComparison.Ordinal), "ganz außen die größte Wahrscheinlichkeit");
        foreach (string needle in new[] { "Alte Truhen", "Alte Fackelhalter", "Wer dort wohnt", "Licht mitbringen", "Weit draußen liegt nichts, was dir eine Epoche erspart" })
            Assert.True(text.Contains(needle), $"„{needle}“ steht im Artikel");
        // die Bewohner mit ihren Werten aus den Tieren
        var residents = TableOf(page, "Bewohner|Er erscheint");
        Assert.Equal(5, residents.Count, "Kopf und vier Bewohner");
        Assert.True(residents[1].StartsWith("Klüftling|") && residents[2].StartsWith("Schlickgänger|") && residents[3].StartsWith("Urnenkriecher|") && residents[4].StartsWith("Wolf|"), "Klüftling, Schlickgänger, Urnenkriecher, Wolf");
        Assert.True(residents[1].EndsWith("|Hieb|wuchten") && residents[2].EndsWith("|Wucht|stechen") && residents[3].EndsWith("|Hieb|wuchten") && residents[4].EndsWith("|Stich|stechen"), "Angriff und schwache Stelle aus den Werten der Tiere");
    }

    [Test]
    public static void RuinsGuideTablesAreRectangular()
    {
        // jede Zeile jeder Tabelle hat gleich viele Spalten wie der Kopf (ein „|“ im Satz eines Bauwerks würde sie verschieben)
        foreach (var page in new[] { Lexicon.RuinsPage(StructureRegistry.All), Lexicon.RuinsPage([Camp, Barrow, Tower, Moat]) })
            foreach (var table in page.Parts.Where(p => p.Kind == PartKind.Table))
            {
                int columns = table.Lines[0].Split('|').Length;
                foreach (string line in table.Lines)
                    Assert.Equal(columns, line.Split('|').Length, $"Spalten in „{line}“ (Kopf „{table.Lines[0]}“)");
            }
    }

    [Test]
    public static void RuinsGuideLinksAreAliveAndOtherGuidesLinkHere()
    {
        // jeder Verweis und jedes Bild des Artikels (mit leerer, mit Test- und mit der echten Liste) gibt es
        foreach (var page in new[] { Lexicon.RuinsPage([]), Lexicon.RuinsPage([Camp, Barrow, Tower]), Lexicon.RuinsPage(StructureRegistry.All), Lexicon.Find("guide:ruinen")! })
            foreach (var part in page.Parts)
            {
                if (part.Kind == PartKind.See)
                    foreach (string link in part.Lines) Assert.True(Lexicon.Find(link) is not null, $"Verweis auf {link} ins Leere");
                foreach (ushort id in part.Ids)
                    Assert.True(ItemRegistry.Exists(id) && Lexicon.ItemFor(id) is var item and not 0 && Lexicon.Find(Lexicon.ItemPageId(item)) is not null, $"Bild {id} ohne Seite");
            }
        // von den Artikeln über Rüstung, Schaden, Kampf, Jagd und Licht führt ein Verweis hierher
        foreach (string id in new[] { "guide:ruestung", "guide:schaden", "guide:kampf", "guide:jagd", "guide:licht" })
            Assert.True(Lexicon.Find(id)!.Parts.Any(p => p.Kind == PartKind.See && p.Lines.Contains("guide:ruinen")), $"{id} verweist auf guide:ruinen");
        // und der Artikel verweist zurück
        var back = Lexicon.Find("guide:ruinen")!.Parts.Where(p => p.Kind == PartKind.See).SelectMany(p => p.Lines).ToList();
        foreach (string id in new[] { "guide:ruestung", "guide:schaden", "guide:kampf", "guide:licht" })
            Assert.True(back.Contains(id), $"guide:ruinen verweist auf {id}");
    }
}
