using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Heilmittel an anderen Spielern, zwei Nachbesserungen: der Server meldet das Leben der Mitspieler (Nachricht, Bruchteil, Zeitpunkt, Beitritt), das
/// Fadenkreuz nimmt nur verletzte Mitspieler als Ziel, und der Server prüft die Sicht zwischen Heiler und Verletztem (Wand dazwischen: nichts wird verbraucht).
/// </summary>
public static class HealingOthersHealthTests
{
    private const float Max = 15;

    // ---------------- Regel und Nachricht ----------------

    [Test]
    public static void FractionByteSeparatesTheDeadFromTheFullAndTheHurt()
    {
        Assert.Equal((byte)0, HealingOthers.FractionByte(0, Max), "tot");
        Assert.Equal((byte)0, HealingOthers.FractionByte(-3, Max), "unter null ist tot");
        Assert.Equal((byte)0, HealingOthers.FractionByte(float.NaN, Max), "keine Zahl ist wie tot");
        Assert.Equal((byte)0, HealingOthers.FractionByte(5, 0), "ohne höchstes Leben gibt es keinen Bruchteil");
        Assert.Equal(HealingOthers.FullFraction, HealingOthers.FractionByte(Max, Max), "voll");
        Assert.Equal(HealingOthers.FullFraction, HealingOthers.FractionByte(Max + 4, Max), "mehr als voll ist voll");
        Assert.Equal((byte)1, HealingOthers.FractionByte(0.01f, Max), "wer lebt, ist nie 0");
        Assert.Equal((byte)254, HealingOthers.FractionByte(Max - 0.05f, Max), "wer nicht voll ist, ist nie 255");
        Assert.True(System.Math.Abs(HealingOthers.FractionByte(7.5f, Max) - 127.5) <= 1, "die Hälfte ist etwa die Hälfte");
        Assert.True(HealingOthers.FractionByte(4, Max) == 68 && HealingOthers.FractionByte(10, Max) == 170, "anteilig");

        // steigt mit dem Leben, nie rückwärts
        byte last = 0;
        for (float h = 0.05f; h <= Max; h += 0.05f)
        {
            byte b = HealingOthers.FractionByte(h, Max);
            Assert.True(b >= last, $"bei {h} Leben nicht kleiner als davor ({b} < {last})");
            last = b;
        }
    }

    [Test]
    public static void NeedsHealingAgreesWithTheServersIdeaOfHurt()
    {
        Assert.True(!HealingOthers.NeedsHealing(0f) && !HealingOthers.NeedsHealing((byte)0), "tot: kein Ziel");
        Assert.True(!HealingOthers.NeedsHealing(1f) && !HealingOthers.NeedsHealing(HealingOthers.FullFraction), "voll: kein Ziel");
        Assert.True(HealingOthers.NeedsHealing(0.5f) && HealingOthers.NeedsHealing((byte)1) && HealingOthers.NeedsHealing((byte)254), "verletzt: Ziel");
        for (int b = 0; b <= 255; b++)
            Assert.Equal(b is > 0 and < 255, HealingOthers.NeedsHealing((byte)b), $"Byte {b}");

        // Was das Spiel für verletzt hält, ist es auch für den Server (Vitals.CanHeal): in jedem Schritt des Lebens dasselbe Urteil
        var vitals = new Vitals(new WorldSettings());
        for (float h = 0.02f; h <= Max + 0.1f; h += 0.01f)
        {
            vitals.Health = System.Math.Min(h, vitals.MaxHealth);
            bool server = vitals.CanHeal;
            bool client = HealingOthers.NeedsHealing(HealingOthers.FractionByte(vitals.Health, vitals.MaxHealth));
            Assert.Equal(server, client, $"bei {vitals.Health} Leben von {vitals.MaxHealth}");
        }
    }

    [Test]
    public static void NearestTakesTheClosestHurtPlayerAndIgnoresTheHealthy()
    {
        const byte full = HealingOthers.FullFraction;
        Assert.True(HealingOthers.Nearest([]) is null, "niemand auf dem Strahl");
        Assert.True(HealingOthers.Nearest([(1, 2.0, full)]) is null, "ein Gesunder ist kein Ziel");
        Assert.True(HealingOthers.Nearest([(1, 2.0, (byte)0)]) is null, "ein Toter ist kein Ziel");
        Assert.True(HealingOthers.Nearest([(1, 2.0, (byte)100)]) is { Id: 1 }, "ein Verletzter ist es");
        // der Gesunde davor verdeckt den Verletzten dahinter nicht
        Assert.True(HealingOthers.Nearest([(1, 1.0, full), (2, 3.0, (byte)40)]) is { Id: 2, Distance: 3.0 }, "der Verletzte hinter dem Gesunden");
        // zwei Verletzte: der nähere, in jeder Reihenfolge
        Assert.True(HealingOthers.Nearest([(1, 3.0, (byte)40), (2, 2.0, (byte)200)]) is { Id: 2 }, "der nähere Verletzte");
        Assert.True(HealingOthers.Nearest([(2, 2.0, (byte)200), (1, 3.0, (byte)40)]) is { Id: 2 }, "der nähere Verletzte, andere Reihenfolge");
        Assert.True(HealingOthers.Nearest([(1, 0.5, full), (2, 1.0, (byte)0), (3, 2.0, (byte)9), (4, 2.5, full)]) is { Id: 3 }, "unter Gesunden und Toten der Verletzte");
    }

    [Test]
    public static void PlayerHealthMessageRoundTripsAndHasItsOwnKind()
    {
        foreach (var m in new[] { new PlayerHealthMsg(7, 68), new PlayerHealthMsg(0, 0), new PlayerHealthMsg(int.MaxValue, 255), new PlayerHealthMsg(-5, 1) })
        {
            var frame = Protocol.Encode(m);
            var back = Protocol.Decode(frame.AsSpan(4));
            Assert.Equal<IMessage>(m, back, "Nachricht hin und zurück");
            Assert.True(back is PlayerHealthMsg b && b.PlayerId == m.PlayerId && b.Fraction == m.Fraction, "Kennung und Bruchteil bleiben");
            Assert.True(back.Type == MessageType.PlayerHealth && (byte)back.Type == 138, "eigene Nachrichtenart");
            Assert.Equal(4 + 1 + 4 + 1, frame.Length, "dünn: Rahmen, Art, Kennung, ein Byte");
        }
        Assert.True(Protocol.Version >= 50, "Protokollversion erhöht");
        bool cut = false;
        try { Protocol.Decode(new byte[] { (byte)MessageType.PlayerHealth, 1, 0 }); } catch (EndOfStreamException) { cut = true; }
        Assert.True(cut, "eine abgeschnittene Nachricht wird nicht gelesen");
    }

    // ---------------- Leben der Mitspieler am Server ----------------

    private static byte Seen(GameClient who, int id) => who.OthersHealth.TryGetValue(id, out byte f) ? f : (byte)255;

    /// <summary>
    /// Meldet der Server <paramref name="who"/> für den Spieler <paramref name="id"/> etwa dieses Leben? Das Leben kriecht von selbst weiter (natürliche Heilung),
    /// deshalb zählen ein paar Byte-Schritte Spiel; voll heißt genau 255, alles andere nie 255 oder 0.
    /// </summary>
    private static bool Shows(GameClient who, int id, float health) =>
        who.OthersHealth.TryGetValue(id, out byte f) && (health >= Max ? f == 255 : f is > 0 and < 255 && System.Math.Abs(f - HealingOthers.FractionByte(health, Max)) <= 3);

    [Test]
    public static void ServerReportsTheLifeOfOthersWhenItChanges() => HealingOthersTests.Run(p =>
    {
        // beim Beitritt: Bernd (der Neue) weiß gleich von Anna, Anna hat von Bernd nichts Besonderes zu hören
        Assert.Eventually(() => p.B.OthersHealth.TryGetValue(p.A.PlayerId, out byte f) && f == 255, p.Pump, "Bernd weiß beim Beitritt, wie es um Anna steht");
        Assert.True(!p.A.OthersHealth.ContainsKey(p.A.PlayerId) && !p.B.OthersHealth.ContainsKey(p.B.PlayerId), "keine Meldung über sich selbst");

        // verletzt: Anna sieht es, Bernd selbst bekommt keine Meldung über sich
        p.Hurt(4);
        Assert.Eventually(() => Shows(p.A, p.B.PlayerId, 4), p.Pump, "Anna sieht Bernd bei 4 von 15 Leben");
        Assert.True(HealingOthers.NeedsHealing(Seen(p.A, p.B.PlayerId)), "und zählt ihn als verletzt");
        Assert.True(!p.B.OthersHealth.ContainsKey(p.B.PlayerId), "Bernd bekommt nichts über sich");

        // ein Verband hebt es an
        p.Hold(new ItemStack(ItemIds.FirstAidKit, 1));
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => Seen(p.A, p.B.PlayerId) >= HealingOthers.FractionByte(9, Max) - 3 && HealingOthers.NeedsHealing(Seen(p.A, p.B.PlayerId)), p.Pump, "Anna sieht, wie es bei Bernd steigt");

        // wieder ganz gesund: kein Ziel mehr
        p.Server.SetHealthForTest("Bernd", Max);
        Assert.Eventually(() => Shows(p.A, p.B.PlayerId, Max), p.Pump, "Anna sieht Bernd wieder voll");
        Assert.True(!HealingOthers.NeedsHealing(Seen(p.A, p.B.PlayerId)), "und zielt nicht mehr auf ihn");
        // und das andere Ende: Anna wird verletzt, Bernd sieht es
        p.Server.SetHealthForTest("Anna", 6);
        Assert.Eventually(() => Shows(p.B, p.A.PlayerId, 6), p.Pump, "Bernd sieht Anna bei 6 von 15");
    });

    [Test]
    public static void JoiningPlayersLearnTheLifeOfThosePresentAndTheyOfThem() => HealingOthersTests.Run(p =>
    {
        p.Server.SetHealthForTest("Anna", 6);
        Assert.Eventually(() => Shows(p.B, p.A.PlayerId, 6), p.Pump, "Anna ist verletzt, Bernd weiß es");
        using var carl = GameClient.Connect("127.0.0.1", p.Server.Port, "Carl", TimeSpan.FromSeconds(10));
        Assert.Eventually(() => Shows(carl, p.A.PlayerId, 6) && Shows(carl, p.B.PlayerId, Max), () => { p.Pump(); carl.Poll(_ => { }); },
            "Carl weiß beim Beitritt von beiden, wie voll ihr Leben ist");
    });

    [Test]
    public static void ReturningPlayerIsReportedHurtAsSoonAsHeIsThereAgain() => HealingOthersTests.Run(p =>
    {
        p.Hurt(4);
        p.BerndLeaves();
        Assert.Eventually(() => p.Server.PositionForTest("Bernd") is null, p.Pump, "Bernd hat die Welt verlassen");
        using var back = GameClient.Connect("127.0.0.1", p.Server.Port, "Bernd", TimeSpan.FromSeconds(10));
        Assert.Eventually(() => Shows(p.A, back.PlayerId, 4), () => { p.Pump(); back.Poll(_ => { }); },
            "Anna erfährt, dass der Heimkehrer verletzt ist, ohne dass sich sein Leben ändert");
    });

    [Test]
    public static void DeadPlayersAreReportedDeadAndNoTargetUntilTheyStandAgain() => HealingOthersTests.Run(p =>
    {
        p.Hurt(5);
        Assert.Eventually(() => Shows(p.A, p.B.PlayerId, 5), p.Pump, "verletzt");
        p.Server.HurtPlayerForTest("Bernd", 1000);
        Assert.Eventually(() => p.B.IsDead && p.A.OthersHealth.TryGetValue(p.B.PlayerId, out byte f) && f == 0, p.Pump, "Bernd ist tot, Anna sieht 0");
        Assert.True(!HealingOthers.NeedsHealing(Seen(p.A, p.B.PlayerId)), "ein Toter ist kein Ziel");
        p.B.Respawn();
        Assert.Eventually(() => !p.B.IsDead && Seen(p.A, p.B.PlayerId) == 255, p.Pump, "Bernd steht wieder auf, voll");
    });

    [Test]
    public static void LifeReportsStayThinWhileItCreepsButTheLastValueArrives() => HealingOthersTests.Run(p =>
    {
        p.EventsA.Clear();
        float[] steps = [14, 13, 12, 11, 10, 9];
        foreach (float h in steps) p.Server.SetHealthForTest("Bernd", h);
        Assert.Eventually(() => Shows(p.A, p.B.PlayerId, 9), p.Pump, "der letzte Wert kommt an");
        int reports = p.EventsA.OfType<ClientEvent.PlayerHealth>().Count();
        Assert.True(reports >= 2 && reports <= 4, $"sechs Änderungen in etwa einer halben Sekunde, aber nur {reports} Meldungen (nicht eine je Änderung)");
    });

    // ---------------- Zielwahl im Spiel ----------------

    [Test]
    public static void AimTakesHurtPlayersOnlyAsLongAsTheServerReportsThemHurt() => HealingOthersTests.Run(p =>
    {
        // So wählt das Spiel (RemotePlayers.PickWounded): aus dem, was der Server meldet; wer noch nichts gemeldet hat, gilt als gesund
        (int, double, byte) Hit() => (p.B.PlayerId, 2.0, Seen(p.A, p.B.PlayerId));
        Assert.True(HealingOthers.Nearest([Hit()]) is null, "Bernd ist unverletzt: kein Ziel, die Hand bleibt, wo sie ist");
        p.Hurt(4);
        Assert.Eventually(() => HealingOthers.Nearest([Hit()]) is { Id: var id } && id == p.B.PlayerId, p.Pump, "verletzt: Ziel");
        p.Server.SetHealthForTest("Bernd", Max);
        Assert.Eventually(() => HealingOthers.Nearest([Hit()]) is null, p.Pump, "wieder voll: kein Ziel mehr");
    });

    // ---------------- Sicht zwischen Heiler und Verletztem ----------------

    /// <summary>Block, in dem die Mitte zwischen Anna und Bernd liegt, in der Höhe der Füße; Bernd steht drei Blöcke weg.</summary>
    private static (BlockPos Wall, int Z) Between(HealingOthersTests.Pair p)
    {
        p.StandApart(3);
        var anna = p.Server.PositionForTest("Anna")!.Value;
        return (new BlockPos((int)System.Math.Floor(anna.X) + 1, p.Feet.Y, p.Feet.Z), p.Feet.Z);
    }

    /// <summary>Eine Wand über die ganze Breite des Gangs zwischen den beiden, von den Füßen bis über den Kopf, aus <paramref name="id"/>.</summary>
    private static void Wall(HealingOthersTests.Pair p, BlockPos at, ushort id) => p.Server.FillForTest(at.Offset(0, 0, -2), at.Offset(0, 2, 2), id);

    /// <summary>
    /// Anna verarztet Bernd (verletzt; mit <paramref name="rest"/> wartet sie vorher die Pause der letzten Anwendung ab): wird ein Verband verbraucht? Der Verbrauch ist der Beweis, dass der Server es angewendet hat; wird
    /// nichts verbraucht, wächst auch Bernds ausstehende Heilung (<c>Regen</c>) nicht (sie kann von früher noch da sein und nur kleiner werden).
    /// </summary>
    private static bool Treat(HealingOthersTests.Pair p, string what, bool rest = true)
    {
        p.Hurt(4);
        p.Wait(rest ? (int)(Healing.Pause * 1000) + 200 : 100);
        int before = p.A.Inventory[0].Count;
        float regenBefore = p.B.Stats!.Regen;
        p.A.HealOther(p.B.PlayerId);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 800)
        {
            p.Pump();
            if (p.A.Inventory[0].Count < before) return true;
            Thread.Sleep(10);
        }
        Assert.Equal(before, p.A.Inventory[0].Count, $"{what}: Verbände");
        Assert.True(p.B.Stats!.Regen <= regenBefore + 0.05f, $"{what}: bei Bernd wirkt nichts (ausstehend vorher {regenBefore}, jetzt {p.B.Stats.Regen})");
        return false;
    }

    [Test]
    public static void WallBetweenHealerAndTargetRefusesAndSpendsNothing() => HealingOthersTests.Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.LinenBandage, 5));
        var (at, _) = Between(p);
        Assert.True(Treat(p, "freie Sicht vorab"), "ohne Wand wirkt es");

        Wall(p, at, BlockIds.Stone);
        Assert.True(!Treat(p, "Steinwand"), "eine Steinwand dazwischen: abgewiesen");
        Assert.Equal(4, p.A.Inventory[0].Count, "ein Verband weniger als am Anfang, nicht mehr");

        // abgewiesen wie bei zu großem Abstand: die Pause ist nicht angebrochen, gleich nach dem Abbau geht es
        Wall(p, at, BlockIds.Air);
        p.Hurt(4);
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => p.A.Inventory[0].Count == 3 && p.B.Stats is { Health: > 6.9f }, p.Pump, "die Wand ist weg: es wirkt gleich");
    });

    [Test]
    public static void TheRuleForSeeingThroughIsTheOneForShotsSolidBlocksBlock() => HealingOthersTests.Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.LinenBandage, 12));
        var (at, _) = Between(p);
        // feste Blöcke versperren, alles andere (Luft, Gras, Farn, Wasser) lässt durch: so, wie BlockRegistry.IsSolid es für Schüsse und das Zielen sagt
        ushort[] blocks = [BlockIds.Stone, BlockIds.Planks, BlockIds.Air, BlockIds.TallGrass, BlockIds.Fern, BlockIds.Water, BlockIds.Leaves, BlockIds.WattleFence];
        Assert.True(blocks.Any(BlockRegistry.IsSolid) && blocks.Any(b => !BlockRegistry.IsSolid(b)), "beides kommt vor");
        Assert.True(!BlockRegistry.IsSolid(BlockIds.Air) && !BlockRegistry.IsSolid(BlockIds.TallGrass) && !BlockRegistry.IsSolid(BlockIds.Water), "Luft, Gras und Wasser sind nicht fest");
        Assert.True(BlockRegistry.IsSolid(BlockIds.Stone) && BlockRegistry.IsSolid(BlockIds.Planks), "Stein und Bretter sind fest");
        bool rest = false;
        foreach (ushort id in blocks)
        {
            Wall(p, at, id);
            string name = BlockRegistry.Get(id).Name;
            bool through = !BlockRegistry.IsSolid(id);
            rest = Treat(p, name, rest); // nur nach einer Anwendung ist die Pause abzuwarten
            Assert.Equal(through, rest, $"{name} dazwischen: {(through ? "lässt durch" : "versperrt")}");
        }
    });

    [Test]
    public static void WallsBesideBehindOrBelowTheLineDoNotGetInTheWay() => HealingOthersTests.Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.LinenBandage, 8));
        var (at, _) = Between(p);
        var anna = p.Server.PositionForTest("Anna")!.Value;
        int fy = p.Feet.Y;

        // eine Wand neben dem Weg, hinter Anna und hinter Bernd
        p.Server.FillForTest(new BlockPos(at.X, fy, p.Feet.Z + 2), new BlockPos(at.X + 1, fy + 2, p.Feet.Z + 3), BlockIds.Stone);
        p.Server.FillForTest(new BlockPos((int)System.Math.Floor(anna.X) - 1, fy, p.Feet.Z - 2), new BlockPos((int)System.Math.Floor(anna.X) - 1, fy + 2, p.Feet.Z + 2), BlockIds.Stone);
        p.Server.FillForTest(new BlockPos((int)System.Math.Floor(anna.X) + 4, fy, p.Feet.Z - 2), new BlockPos((int)System.Math.Floor(anna.X) + 4, fy + 2, p.Feet.Z + 2), BlockIds.Stone);
        Assert.True(Treat(p, "Wände daneben und dahinter"), "Wände, die nicht zwischen ihnen stehen, stören nicht");

        // die Sicht geht von den Augen zur Brust: ein Block am Boden (Höhe der Füße) ist niedriger als beide, ein Block auf Augenhöhe nicht
        p.Server.FillForTest(new BlockPos(at.X, fy, p.Feet.Z - 2), new BlockPos(at.X, fy, p.Feet.Z + 2), BlockIds.Stone);
        Assert.True(Treat(p, "knöchelhoher Block"), "ein Block in Höhe der Füße lässt die Sicht von Auge zu Brust frei");
        p.Server.FillForTest(new BlockPos(at.X, fy, p.Feet.Z - 2), new BlockPos(at.X, fy, p.Feet.Z + 2), BlockIds.Air);
        int eyeCell = (int)System.Math.Floor(anna.Y + Selfcraft.Core.Physics.PlayerBody.EyeHeight), chestCell = (int)System.Math.Floor(anna.Y + HealingOthers.ChestHeight);
        Assert.True(eyeCell > fy && chestCell > fy, "Auge und Brust liegen über dem Block der Füße");
        p.Server.FillForTest(new BlockPos(at.X, chestCell, p.Feet.Z - 2), new BlockPos(at.X, eyeCell, p.Feet.Z + 2), BlockIds.Stone);
        Assert.True(!Treat(p, "Block auf Augenhöhe"), "ein Block auf Augenhöhe versperrt");
    });

    // ---------------- Lexikon ----------------

    [Test]
    public static void GuideSaysHealthyPlayersAreNoTargetAndWallsStopTheTreatment()
    {
        var page = Lexicon.Find("guide:heilen")!;
        int at = page.Parts.ToList().FindIndex(x => x.Kind == PartKind.Heading && x.Lines[0] == "Andere verarzten");
        Assert.True(at >= 0, "der Abschnitt ist da");
        string text = string.Join("\n", page.Parts.Skip(at).TakeWhile((x, i) => i == 0 || x.Kind != PartKind.Heading).SelectMany(x => x.Lines));
        Assert.True(text.Contains("vollem Leben") && text.Contains("nicht erst als Ziel"), "ein Mitspieler mit vollem Leben ist kein Ziel");
        Assert.True(text.Contains("streckt sich nicht"), "die Hand streckt sich nicht zu ihm");
        Assert.True(text.Contains("Durch eine Wand wirkt kein Heilmittel"), "durch Wände wirkt nichts");
    }
}
