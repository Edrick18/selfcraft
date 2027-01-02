using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Spielen, Plattenspieler und Glocke am laufenden Server (Paket Music).</summary>
public static class InstrumentServerTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static IEnumerable<T> Heard<T>(BagServerTests.Game g) where T : ContentMsg => g.Events.OfType<ClientEvent.ContentNews>().Select(e => e.Msg).OfType<T>();

    /// <summary>Ein zweiter Spieler, der mithört.</summary>
    private sealed class Ben : IDisposable
    {
        private readonly BagServerTests.Game _g;
        public readonly GameClient Client;
        public readonly List<ContentMsg> News = [];

        public Ben(BagServerTests.Game g)
        {
            _g = g;
            Client = g.Join("Ben");
            Wait(() => g.Server.PositionForTest("Ben") is not null, "Ben ist da");
        }

        public void Wait(Func<bool> condition, string what) => Assert.Eventually(condition, Pump, what);

        public void Pump()
        {
            _g.Pump();
            Client.Poll(e => { if (e is ClientEvent.ContentNews n) News.Add(n.Msg); });
        }

        public void Hold(ushort item)
        {
            _g.Server.SetSlotForTest("Ben", 0, S(item));
            Client.SelectSlot(0);
            Wait(() => Client.Inventory.SelectedStack.Id == item, "in der Hand");
        }

        public void Dispose() => Client.Dispose();
    }

    private static void Hold(BagServerTests.Game g, ushort item)
    {
        g.Set(0, S(item));
        g.A.SelectSlot(0);
        g.Wait(() => g.A.Inventory.SelectedStack.Id == item, "in der Hand");
    }

    private static void Put(BagServerTests.Game g, params (BlockPos At, ushort Id)[] blocks)
    {
        g.Server.SetBlocks(blocks);
        g.Wait(() => blocks.All(b => g.Block(b.At) == b.Id), "Blöcke stehen");
    }

    [Test]
    public static void FreeNotesAreCheckedAndLimited()
    {
        using var g = new BagServerTests.Game();
        using var ben = new Ben(g);
        Hold(g, MusicIds.Ocarina);
        g.A.SendContent(new PlayMsg(PlayMsg.Free, null));
        ben.Wait(() => ben.News.OfType<PerformMsg>().Any(p => p.Player == g.A.PlayerId && p.On && p.Instrument == (byte)Instrument.Ocarina && p.Piece == PlayMsg.Free), "Ben hört den Anfang");
        g.A.SendContent(new StrokesMsg(0, [new(0, 72, 90), new(300, 72, 0), new(310, 20, 90), new(320, 74, 200)]));
        ben.Wait(() => ben.News.OfType<StrokesMsg>().Any(), "Ben hört die Töne");
        var got = ben.News.OfType<StrokesMsg>().Single();
        Assert.True(got.Player == g.A.PlayerId && got.Strokes.Length == 2 && got.Strokes.All(k => k.Note == 72), "nur, was das Instrument spielt");
        Assert.True(!Heard<StrokesMsg>(g).Any(), "die eigenen Töne kommen nicht zurück");
        // zu viele auf einmal: der Rest verfällt
        ben.News.Clear();
        g.Server.HoldForTest(() => { for (int i = 0; i < 6; i++) g.A.SendContent(new StrokesMsg(0, [.. Enumerable.Range(0, 40).Select(k => new KeyStroke((uint)(400 + k), 76, 90))])); Thread.Sleep(200); });
        ben.Wait(() => ben.News.OfType<StrokesMsg>().Any(), "es kommt etwas an");
        for (int i = 0; i < 30; i++) { ben.Pump(); Thread.Sleep(10); }
        int notes = ben.News.OfType<StrokesMsg>().Sum(s => s.Strokes.Length);
        Assert.True(notes > 5 && notes < Instruments.Burst + 2 * Instruments.PerSecond, $"{notes} von 240 Tönen");
        // weglegen beendet es
        g.A.SelectSlot(3);
        ben.Wait(() => ben.News.OfType<PerformMsg>().Any(p => p.Player == g.A.PlayerId && !p.On), "aufgehört");
        g.A.SendContent(new StrokesMsg(0, [new(5000, 72, 90)]));
        ben.News.Clear();
        for (int i = 0; i < 20; i++) { ben.Pump(); Thread.Sleep(10); }
        Assert.True(!ben.News.OfType<StrokesMsg>().Any(), "wer nicht spielt, schickt nichts");
    }

    [Test]
    public static void WhoJoinsInKeepsTheBeat()
    {
        using var g = new BagServerTests.Game();
        using var ben = new Ben(g);
        byte piece = (byte)Array.FindIndex(Scores.All, p => p.Key == "minuet_g");
        Hold(g, MusicIds.Recorder);
        ben.Hold(MusicIds.Lute);
        g.A.SendContent(new PlayMsg(piece, null));
        g.Wait(() => g.Server.PlayingForTest(g.A.PlayerId) is not null, "Anna spielt");
        g.Idle(500);
        ben.Client.SendContent(new PlayMsg(piece, null));
        ben.Wait(() => g.Server.PlayingForTest(ben.Client.PlayerId) is not null, "Ben spielt mit");
        var (anna, mate) = (g.Server.PlayingForTest(g.A.PlayerId)!.Value, g.Server.PlayingForTest(ben.Client.PlayerId)!.Value);
        Assert.True(anna.Group == mate.Group && anna.Start == mate.Start, "gleiche Gruppe, gleicher Anfang");
        Assert.True(anna.Role == Role.Lead && mate.Role == Role.Accompany, $"{anna.Role} und {mate.Role}");
        ben.Wait(() => ben.News.OfType<PerformMsg>().Count(p => p.On && p.Group == anna.Group) == 2, "Ben weiß von beiden");
        var told = ben.News.OfType<PerformMsg>().Where(p => p.On).ToList();
        Assert.True(told[0].Elapsed < 0 && told[1].Elapsed > told[0].Elapsed, "erst heben, dann spielen");
        // ein anderes Stück ist eine andere Gruppe, und das Loslassen des einen beendet nicht den anderen
        ben.Client.SendContent(new PlayMsg(0, null));
        ben.Wait(() => g.Server.PlayingForTest(ben.Client.PlayerId) is { Piece: 0 }, "anderes Stück");
        Assert.True(g.Server.PlayingForTest(ben.Client.PlayerId)!.Value.Group != anna.Group, "eigene Gruppe");
        g.A.SendContent(new StopPlayMsg());
        ben.Wait(() => g.Server.PlayingForTest(g.A.PlayerId) is null, "Anna hört auf");
        Assert.True(g.Server.PlayingForTest(ben.Client.PlayerId) is not null, "Ben spielt weiter");
    }

    [Test]
    public static void ThePianoNeedsItsStool()
    {
        using var g = new BagServerTests.Game();
        // Blickrichtung 0 schaut nach −Z: Das Klavier steht mit dem Rücken dorthin, der Hocker davor (+Z)
        var piano = g.Feet.Offset(-1, 0, -2);
        Put(g, [.. MusicIds.CellsOf(piano, MusicPart.Piano, 0)]);
        g.A.SendContent(new PlayMsg(3, piano));
        g.Idle();
        Assert.True(g.Server.PlayingForTest(g.A.PlayerId) is null, "ohne Hocker geht es nicht");
        var seat = piano.Offset(0, 0, 1);
        ushort stool = MusicRules.StoolAt(g.A.World, seat, 1);
        Assert.True(MusicIds.IsStool(stool) && MusicIds.Of(stool).Facing == 0, "der Hocker rückt ans Klavier");
        Put(g, (seat, stool));
        g.A.SendContent(new PlayMsg(3, piano));
        g.Wait(() => g.Server.PlayingForTest(g.A.PlayerId) is { Kind: Instrument.Piano, Role: Role.Solo }, "spielt");
        g.Wait(() => g.A.OwnSeat is { } on && on.At == seat && on.Facing == 0, "sitzt davor");
        g.A.StandUp(0);
        g.Wait(() => g.Server.PlayingForTest(g.A.PlayerId) is null, "wer aufsteht, hört auf");
        // ein zweiter Spieler kann nicht dazwischen
        g.A.SendContent(new PlayMsg(3, piano));
        g.Wait(() => g.Server.PlayingForTest(g.A.PlayerId) is not null, "spielt wieder");
        using var ben = new Ben(g);
        ben.Client.SendContent(new PlayMsg(1, piano));
        for (int i = 0; i < 30; i++) { ben.Pump(); Thread.Sleep(10); }
        Assert.True(g.Server.PlayingForTest(ben.Client.PlayerId) is null, "besetzt");
        Put(g, (piano, BlockIds.Air));
        g.Wait(() => g.Server.PlayingForTest(g.A.PlayerId) is null, "das Klavier ist weg");
    }

    [Test]
    public static void TheGramophonePlaysAndRecords()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos deck;
            int record;
            using (var g = new BagServerTests.Game(dir))
            {
                deck = g.Feet.Offset(1, 0, 0);
                Put(g, (deck, MusicIds.Make(MusicPart.Gramophone, 0)));
                Hold(g, MusicIds.Disc(Tune.Morning));
                g.A.UseBlock(deck);
                g.Wait(() => g.Server.DeckForTest(deck) is { Disc: { } d } && d.Id == MusicIds.Disc(Tune.Morning) && g.A.Inventory[0].IsEmpty, "die Platte liegt auf");
                g.Wait(() => g.A.Displays.TryGetValue(deck, out var shown) && shown.Length > 0 && shown[0].Id == MusicIds.Disc(Tune.Morning), "und man sieht sie");
                Assert.Equal(DeckState.Still, g.Server.DeckForTest(deck)!.Value.State, "erst aufziehen");
                g.A.UseBlock(deck);
                g.Wait(() => Heard<DeckMsg>(g).Any(m => m.At == deck && m.State == DeckState.Plays && m.Disc == MusicIds.Disc(Tune.Morning) && m.Spring is > 50 and <= 60), "ein Zug, und sie läuft");
                for (int i = 0; i < 3; i++) { g.A.UseBlock(deck); g.Idle(150); }
                Assert.True(g.Server.DeckForTest(deck) is { State: DeckState.Plays, Spring: > 230 }, "voll aufgezogen");
                g.A.UseBlock(deck);
                g.Wait(() => g.Server.DeckForTest(deck) is { State: DeckState.Still }, "der nächste Griff hebt die Nadel ab");

                // die Feder läuft ab, und mit ihr die Musik
                g.A.UseBlock(deck);
                g.Wait(() => g.Server.DeckForTest(deck) is { State: DeckState.Plays }, "läuft wieder");
                g.Server.HoldForTest(() => { for (int i = 0; i < 20 * 260 && g.Server.DeckForTest(deck) is { State: DeckState.Plays }; i++) g.Server.StepForTest(); });
                Assert.Equal(DeckState.Still, g.Server.DeckForTest(deck)!.Value.State, "aus, das Stück ist zu Ende oder die Feder leer");

                // eine leere Platte nimmt auf, was man spielt
                Hold(g, MusicIds.BlankDisc);
                g.A.UseBlock(deck);
                g.Wait(() => g.Server.DeckForTest(deck) is { Disc.Id: MusicIds.BlankDisc }, "leere Platte liegt auf");
                g.Wait(() => g.A.Inventory.Snapshot().Any(s => s.Id == MusicIds.Disc(Tune.Morning)), "die alte kommt zurück");
                Assert.True(g.A.Inventory.SelectedStack.IsEmpty, "aber nicht in die Hand");
                g.A.UseBlock(deck);
                g.Wait(() => g.Server.DeckForTest(deck) is { State: DeckState.Records }, "nimmt auf");
                Hold(g, MusicIds.Ocarina);
                g.A.SendContent(new PlayMsg(PlayMsg.Free, null));
                g.Wait(() => g.Server.PlayingForTest(g.A.PlayerId) is not null, "spielt");
                g.Idle(200);
                g.A.SendContent(new StrokesMsg(0, [new(1000, 72, 90), new(1300, 72, 0), new(1310, 74, 80)]));
                g.Idle(600);
                g.A.SendContent(new StrokesMsg(0, [new(1700, 74, 0)]));
                g.Idle(300);
                g.A.SendContent(new StopPlayMsg());
                g.Wait(() => g.Server.PlayingForTest(g.A.PlayerId) is null, "fertig");
                while (g.Server.DeckForTest(deck) is { State: DeckState.Records }) { g.A.UseBlock(deck); g.Idle(150); } // erst ist die Feder wieder voll, dann hebt er ab
                record = g.Server.DeckForTest(deck)!.Value.Disc is { Id: MusicIds.OwnDisc } own ? own.Extra : 0;
                Assert.True(record > 0, "bespielt");
                var made = g.Server.RecordForTest(record)!;
                Assert.True(made.By == "Anna" && made.Tracks is [{ Kind: Instrument.Ocarina, Notes: [{ Note: 72 }, { Note: 74 }] }], "die beiden Töne sind darauf");
                var notes = made.Tracks[0].Notes;
                Assert.True(Math.Abs(notes[1].Start - notes[0].Start - 0.31) < 0.02 && Math.Abs(notes[0].Length - 0.3) < 0.02, $"im gespielten Abstand: {notes[0]}, {notes[1]}");
                g.A.UseBlock(deck);
                g.Wait(() => Heard<DeckMsg>(g).Any(m => m.State == DeckState.Plays && m.Record == record), "spielt sie ab");
                g.A.SendContent(new DiscAskMsg(record));
                g.Wait(() => Heard<DiscMsg>(g).Any(m => m.Record == record && Recording.Unpack(m.Data) is { Tracks.Length: 1 }), "das Spiel bekommt die Noten");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                Assert.True(g.Server.RecordForTest(record) is { By: "Anna" }, "die Aufnahme übersteht einen Neustart");
                Assert.True(g.Server.DeckForTest(deck) is { Spring: > 30 } again && again.Disc.Id == MusicIds.OwnDisc && again.Disc.Extra == record, "Platte und Feder auch");
                Put(g, (deck, BlockIds.Air));
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void TheElectricOneNeedsPower()
    {
        using var g = new BagServerTests.Game();
        var deck = g.Feet.Offset(1, 0, 0);
        Put(g, (deck, MusicIds.Make(MusicPart.RecordPlayer, 0)));
        Hold(g, MusicIds.Disc(Tune.Rain));
        g.A.UseBlock(deck);
        g.Wait(() => g.Server.DeckForTest(deck) is { Disc: { } d } && d.Id == MusicIds.Disc(Tune.Rain), "aufgelegt");
        g.A.UseBlock(deck);
        g.Idle();
        Assert.Equal(DeckState.Still, g.Server.DeckForTest(deck)!.Value.State, "ohne Strom läuft nichts");
    }

    [Test]
    public static void TheBellRingsByRopeAndByTheClock()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var g = new BagServerTests.Game(dir, new WorldSettings { DayLengthMinutes = 2 });
            var bell = g.Feet.Offset(1, 3, 0);
            Put(g, [.. MusicIds.CellsOf(bell, MusicPart.TowerBell, 0)]);
            g.Set(0, S(MusicIds.Block(MusicPart.BellRope), 4));
            g.A.SelectSlot(0);
            g.Wait(() => g.A.Inventory.SelectedStack.Count == 4, "Seil in der Hand");
            for (int i = 1; i <= 3; i++)
            {
                int n = i;
                g.A.UseBlock(bell);
                g.Wait(() => MusicIds.IsPart(g.Block(bell.Offset(0, -n, 0)), MusicPart.RopeEnd), $"{n}. Stück Seil");
            }
            Assert.True(MusicIds.IsPart(g.Block(bell.Offset(0, -1, 0)), MusicPart.BellRope) && g.A.Inventory[0].Count == 1, "drei verbraucht, oben durchgehend");
            g.A.SelectSlot(4);
            g.Wait(() => g.A.Inventory.SelectedStack.IsEmpty, "leere Hand");
            g.A.UseBlock(bell.Offset(0, -3, 0));
            g.Wait(() => Heard<BellMsg>(g).Any(m => m.At == bell && m.Strokes == 1), "ein Zug, ein Schlag");

            // Stundenschlag: erst mit einer Uhr
            g.A.UseBlock(bell.Offset(0, -2, 0), sneak: true);
            g.Idle();
            Assert.True(!g.Server.StrikesHoursForTest(bell), "ohne Uhr nicht");
            Put(g, (g.Feet.Offset(-3, 0, 0), HouseIds.Make(HousePart.WallClock)));
            g.A.UseBlock(bell.Offset(0, -2, 0), sneak: true);
            g.Wait(() => g.Server.StrikesHoursForTest(bell), "mit Uhr schon");
            g.Events.Clear();
            g.Server.SetTimeOfDayForTest(13.9);
            g.Wait(() => Heard<BellMsg>(g).Any(), "es schlägt");
            Assert.Equal(2, (int)Heard<BellMsg>(g).First().Strokes, "zwei Uhr");

            // das Seil fällt mit der Glocke
            g.A.RequestBreak(bell);
            g.Wait(() => g.Block(bell.Offset(0, -1, 0)) == BlockIds.Air && g.Block(bell.Offset(0, -3, 0)) == BlockIds.Air && g.Block(bell.Offset(0, 1, 0)) == BlockIds.Air, "alles fort");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
