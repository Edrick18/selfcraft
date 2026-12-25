using System.Diagnostics;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Heilmittel an anderen Spielern (Mehrspieler): die Regel, welche Heilmittel taugen, die Nachricht, die Anwendung am Server mit zwei Spielern (Erfolg,
/// zu weit, volles Leben, falsche Art, Verbandskasten, Wundsalbe, Pause, toter Spieler, gefälschte Meldungen) und der Abschnitt im Lexikon.
/// </summary>
public static class HealingOthersTests
{
    private static IEnumerable<ItemDef> Real => ItemRegistry.All.Where(d => d.Heal is not null);

    // ---------------- Regel und Nachricht ----------------

    [Test]
    public static void OnlyBandagesPoulticesAndSalvesCanTreatOthers()
    {
        foreach (ushort id in new[] { ItemIds.LinenBandage, ItemIds.HoneyBandage, ItemIds.WaxedBandage, ItemIds.SterileBandage, ItemIds.FirstAidKit, ItemIds.WoundSalve, ItemIds.Poultice, ItemIds.CoolPad, ItemIds.SprayBandage })
            Assert.True(HealingOthers.CanTreat(id) && HealingOthers.CanTreat(ItemRegistry.Get(id)), $"{ItemRegistry.Get(id).Name}: lässt sich anderen anlegen oder auftragen");
        foreach (ushort id in new[] { ItemIds.HerbTea, ItemIds.Tincture, ItemIds.HealingDraught, ItemIds.HerbYarrow, ItemIds.HerbLavender })
            Assert.True(!HealingOthers.CanTreat(id), $"{ItemRegistry.Get(id).Name}: wirkt nur bei einem selbst");
        Assert.True(!HealingOthers.CanTreat(ItemIds.Flint) && !HealingOthers.CanTreat(0) && !HealingOthers.CanTreat(ushort.MaxValue), "was kein Heilmittel ist, taugt nicht");

        // die Regel ist die der Handbewegung: wer wickelt, streicht oder aufsprüht, kann es anderen anlegen
        foreach (var d in Real)
        {
            bool applied = Healing.SoundOf(d) is Sound.Bandage or Sound.Salve or Sound.Spray;
            Assert.Equal(applied, HealingOthers.CanTreat(d), $"{d.Name}: nur, was angelegt oder aufgetragen wird");
        }
        var all = HealingOthers.All().ToList();
        Assert.True(all.Count >= 5 && all.All(d => d.Heal is not null) && all.Count < Real.Count(), "es gibt solche Heilmittel, und nicht alle sind es");
        Assert.True(HealingOthers.Reach > 0 && HealingOthers.Reach < HealingOthers.ServerReach, "der Server lässt etwas mehr zu, als das Fadenkreuz schafft");
    }

    [Test]
    public static void HealOtherMessageRoundTripsAndHasItsOwnKind()
    {
        foreach (var m in new[] { new HealOtherMsg(7, 3), new HealOtherMsg(0, 0), new HealOtherMsg(int.MaxValue, 255), new HealOtherMsg(-5, 8) })
        {
            var frame = Protocol.Encode(m);
            var back = Protocol.Decode(frame.AsSpan(4));
            Assert.Equal<IMessage>(m, back, "Nachricht hin und zurück");
            Assert.True(back is HealOtherMsg { } b && b.PlayerId == m.PlayerId && b.Slot == m.Slot, "Kennung und Feld bleiben");
            Assert.True(back.Type == MessageType.HealOther && (byte)back.Type == 34, "eigene Nachrichtenart");
            Assert.Equal(4 + 1 + 4 + 1, frame.Length, "Länge: Rahmen, Art, Kennung, Feld");
        }
        Assert.True(Protocol.Version >= 49, "Protokollversion erhöht");
        bool cut = false;
        try { Protocol.Decode(new byte[] { (byte)MessageType.HealOther, 1, 0 }); } catch (EndOfStreamException) { cut = true; }
        Assert.True(cut, "eine abgeschnittene Nachricht wird nicht gelesen");
    }

    // ---------------- zwei Spieler am Server ----------------

    /// <summary>
    /// Anna (Heilerin) und Bernd (Verletzter) am Testserver; beide stehen am Anfang der Welt, also dicht beieinander. Vor Anna ist ein Gang frei geräumt
    /// (Luft), damit kein Gelände zwischen den beiden steht, wenn Bernd ein paar Blöcke weiter weg tritt (der Server prüft die Sicht).
    /// </summary>
    internal sealed class Pair : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "selfcraft-heal-others-" + Guid.NewGuid().ToString("N"));
        public readonly GameServer Server;
        public readonly GameClient A, B;
        public readonly List<ClientEvent> EventsA = [], EventsB = [];

        public Pair()
        {
            Server = new GameServer(MechanicsTests.Options(_dir));
            Server.Start();
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            B = GameClient.Connect("127.0.0.1", Server.Port, "Bernd", TimeSpan.FromSeconds(10));
            Assert.Eventually(() => A.World.HasChunk(A.StartPosition.ToBlockPos().Chunk) && A.Stats is not null && B.Stats is not null, Pump, "Chunk und Werte");
            Server.ClearInventoryForTest("Anna");
            Server.ClearInventoryForTest("Bernd");
            Assert.Eventually(() => Server.PositionForTest("Anna") is not null && Server.PositionForTest("Bernd") is not null, Pump, "beide sind da");
            Server.FillForTest(Feet.Offset(-2, 0, -2), Feet.Offset(9, 3, 2), BlockIds.Air);
        }

        /// <summary>Der Block, in dem Annas Füße stehen (der Boden ist eine Schicht darunter).</summary>
        public BlockPos Feet => (Server.PositionForTest("Anna")!.Value + new Vec3d(0, 0.01, 0)).ToBlockPos();

        private bool _bernd = true;

        public void Pump()
        {
            A.Poll(EventsA.Add);
            if (_bernd) B.Poll(EventsB.Add);
        }

        /// <summary>Bernd verlässt die Welt.</summary>
        public void BerndLeaves()
        {
            _bernd = false;
            B.Dispose();
        }

        /// <summary>Wartet, ohne etwas zu tun, und holt dabei ein, was ankommt (für „es geschieht nichts“).</summary>
        public void Wait(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                Pump();
                Thread.Sleep(10);
            }
        }

        /// <summary>Anna hält dieses Heilmittel in Feld 0.</summary>
        public void Hold(ItemStack stack)
        {
            Server.SetSlotForTest("Anna", 0, stack);
            A.SelectSlot(0);
            Assert.Eventually(() => A.Inventory[0].Id == stack.Id && A.Inventory[0].Count == stack.Count && A.Inventory.Selected == 0, Pump, "Heilmittel in Annas Hand");
        }

        public void Hurt(float health)
        {
            Server.SetHealthForTest("Bernd", health);
            Assert.Eventually(() => B.Stats is { } st && st.Health < health + 0.6f, Pump, "Bernd ist verletzt");
        }

        /// <summary>Bernd steht so weit (Blöcke) in +X von Anna weg.</summary>
        public void StandApart(double blocks)
        {
            var anna = Server.PositionForTest("Anna")!.Value;
            B.SendMove(anna + new Vec3d(blocks, 0, 0), 0, 0);
            Assert.Eventually(() => System.Math.Abs((Server.PositionForTest("Bernd")!.Value - anna).Length - blocks) < 0.01, Pump, $"Bernd steht {blocks} Blöcke weg");
        }

        public void Dispose()
        {
            if (_bernd) B.Dispose();
            A.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }

    internal static void Run(Action<Pair> body)
    {
        using var pair = new Pair();
        body(pair);
    }

    [Test]
    public static void BandageHealsTheOtherPlayerAndTheHelperPaysForIt() => Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.LinenBandage, 3));
        p.Server.SetSlotForTest("Bernd", 0, new ItemStack(ItemIds.LinenBandage, 2)); // Bernds eigene Verbände bleiben unberührt
        Assert.Eventually(() => p.B.Inventory.CountOf(ItemIds.LinenBandage) == 2, p.Pump, "Bernd hat zwei Verbände");
        p.Hurt(4);
        float annaBefore = p.A.Stats!.Health;
        p.EventsB.Clear();
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => p.A.Inventory[0].Count == 2 && p.B.Stats is { Health: > 6.9f, Regen: > 1.5f }, p.Pump, "drei sofort bei Bernd, dreieinhalb warten, der Verband gehört Anna");
        Assert.True(System.Math.Abs(p.B.Stats!.Health - 7) < 0.8f && System.Math.Abs(p.B.Stats.Regen - 3.5f) < 0.8f, $"Bernd: Leben {p.B.Stats.Health}, ausstehend {p.B.Stats.Regen}");
        p.Wait(300);
        Assert.True(p.A.Stats!.Health >= annaBefore - 0.01f && p.A.Stats.Regen < 0.05f, "Anna selbst bekommt nichts");
        Assert.Equal(2, p.A.Inventory.CountOf(ItemIds.LinenBandage), "ein Verband weniger bei Anna");
        Assert.Equal(2, p.B.Inventory.CountOf(ItemIds.LinenBandage), "Bernd hat seine zwei Verbände noch");
        Assert.True(p.EventsB.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.Bandage), "Bernd hört den Verband rascheln");
    });

    [Test]
    public static void TargetTooFarAwayIsNotTreatedButCloseEnoughIs() => Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.LinenBandage, 4));
        p.Hurt(4);
        p.StandApart(6);
        p.A.HealOther(p.B.PlayerId);
        p.Wait(400);
        Assert.True(p.A.Inventory[0].Count == 4 && p.B.Stats!.Health < 4.6f && p.B.Stats.Regen < 0.05f, "sechs Blöcke weg: nichts geschieht");

        p.StandApart(HealingOthers.ServerReach + 0.2);
        p.A.HealOther(p.B.PlayerId);
        p.Wait(400);
        Assert.True(p.A.Inventory[0].Count == 4 && p.B.Stats!.Health < 4.6f, "knapp außerhalb der Reichweite: nichts geschieht");

        p.StandApart(HealingOthers.ServerReach - 0.1);
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => p.A.Inventory[0].Count == 3 && p.B.Stats is { Health: > 6.9f }, p.Pump, "knapp innerhalb: es wirkt");
    });

    [Test]
    public static void TargetWithFullHealthKeepsTheItemWithTheHelper() => Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.WoundSalve, 2));
        Assert.True(p.B.Stats is { } st && st.Health >= st.MaxHealth - 0.01f, "Bernd ist unverletzt");
        p.A.HealOther(p.B.PlayerId);
        p.Wait(400);
        Assert.True(p.A.Inventory[0].Count == 2 && p.A.Inventory.CountOf(ItemIds.Bowl) == 0, "nichts verbraucht, keine Schüssel");
        Assert.True(p.B.Stats!.Regen < 0.05f, "nichts wirkt bei Bernd");

        // und die Pause ist nicht angebrochen: gleich danach klappt es, sobald Bernd verletzt ist
        p.Hurt(5);
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => p.A.Inventory[0].Count == 1 && p.B.Stats is { Regen: > 5f }, p.Pump, "Salbe wirkt bei Bernd");
    });

    [Test]
    public static void ThingsOnlyForYourselfStayWithTheHelper() => Run(p =>
    {
        var onlyYou = Real.Where(d => !HealingOthers.CanTreat(d)).ToList();
        Assert.True(onlyYou.Count >= 3, "Tee, Tinktur und Trank gibt es: " + string.Join(", ", onlyYou.Select(d => d.Name)));
        p.Hurt(4);
        foreach (var d in onlyYou)
        {
            p.Hold(new ItemStack(d.Id, 2));
            p.A.HealOther(p.B.PlayerId);
        }
        p.Wait(500);
        Assert.True(p.B.Stats!.Health < 4.6f && p.B.Stats.Regen < 0.05f, "bei Bernd wirkt nichts davon");
        Assert.True(p.A.Inventory[0].Count == 2 && p.A.Inventory[0].Id == onlyYou[^1].Id, "und nichts wurde verbraucht");

        // ein leeres Feld und etwas, das gar kein Heilmittel ist
        p.A.SelectSlot(5);
        p.A.HealOther(p.B.PlayerId);
        p.Hold(new ItemStack(ItemIds.Flint, 3));
        p.A.HealOther(p.B.PlayerId);
        p.Wait(300);
        Assert.True(p.A.Inventory[0].Count == 3 && p.B.Stats.Health < 4.6f, "Feuerstein und leere Hand heilen nicht");

        // zur Probe, dass die Meldungen ankommen: ein Verband wirkt gleich danach (die Pause wurde nicht angebrochen)
        p.Hold(new ItemStack(ItemIds.HoneyBandage, 2));
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => p.A.Inventory[0].Count == 1 && p.B.Stats is { Health: > 7.9f }, p.Pump, "der Honigverband wirkt (dreieinhalb sofort)");
    });

    [Test]
    public static void FirstAidKitWearsOutWithTheHelperNotTheTarget() => Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.FirstAidKit, 1));
        for (int use = 1; use <= 2; use++)
        {
            p.Hurt(3);
            int expected = use;
            p.A.HealOther(p.B.PlayerId);
            Assert.Eventually(() => p.A.Inventory[0].Id == ItemIds.FirstAidKit && p.A.Inventory[0].Data == expected && p.B.Stats is { Health: > 8.5f }, p.Pump,
                $"{use}. Anwendung: sechs sofort bei Bernd, der Kasten nutzt sich bei Anna ab");
            Assert.Equal(1, p.A.Inventory[0].Count, "es bleibt ein Kasten");
            Thread.Sleep(900); // Pause
        }
        Assert.Equal(0, p.B.Inventory.CountOf(ItemIds.FirstAidKit), "Bernd bekommt keinen Kasten");

        // die letzte Anwendung räumt den leeren Kasten weg
        p.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.FirstAidKit, 1, Data: HealingBandages.KitUses - 1));
        Assert.Eventually(() => p.A.Inventory[0].Data == HealingBandages.KitUses - 1, p.Pump, "letzte Anwendung");
        p.Hurt(3);
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => p.A.Inventory[0].IsEmpty && p.B.Stats is { Health: > 8.5f }, p.Pump, "der leere Kasten ist weg");
    });

    [Test]
    public static void WoundSalveLeavesTheBowlWithTheHelper() => Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.WoundSalve, 1));
        p.Hurt(4);
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => p.A.Inventory.CountOf(ItemIds.WoundSalve) == 0 && p.A.Inventory.CountOf(ItemIds.Bowl) == 1 && p.B.Stats is { Health: > 5.9f, Regen: > 5f },
            p.Pump, "zwei sofort, sechs warten bei Bernd; die Schüssel bleibt bei Anna");
        p.Wait(300);
        Assert.Equal(0, p.B.Inventory.CountOf(ItemIds.Bowl), "nicht bei Bernd");
    });

    [Test]
    public static void HelperNeedsHisPauseBetweenTwoApplications() => Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.LinenBandage, 4));
        p.Hurt(2);
        p.A.HealOther(p.B.PlayerId);
        p.A.HealOther(p.B.PlayerId); // gleich noch einmal: die Pause ist nicht um
        Assert.Eventually(() => p.A.Inventory[0].Count == 3, p.Pump, "die erste wirkt");
        p.Wait(300);
        Assert.Equal(3, p.A.Inventory[0].Count, "die zweite fällt in die Pause");
        Assert.True(p.B.Stats!.Regen < 4.2f, $"bei Bernd steht nur eine Anwendung aus ({p.B.Stats.Regen})");
        // auch das Verarzten Bernds und das eigene Verarzten Annas teilen sich eine Pause (wie Essen und Verarzten bei sich selbst)
        p.Server.SetHealthForTest("Anna", 4);
        Assert.Eventually(() => p.A.Stats is { Health: < 4.6f }, p.Pump, "Anna ist verletzt");
        Thread.Sleep((int)(Healing.Pause * 1000) + 300); // die Pause der ersten Anwendung ist längst um
        p.A.HealOther(p.B.PlayerId);
        p.A.Eat(); // gleich danach: wird abgewiesen, in Reihenfolge nach der ersten Meldung
        Assert.Eventually(() => p.A.Inventory[0].Count == 2 && p.B.Stats is { Regen: > 4.5f }, p.Pump, "nach der Pause geht es wieder, die Heilung häuft sich");
        p.Wait(300);
        Assert.True(p.A.Inventory[0].Count == 2 && p.A.Stats!.Health < 4.8f, "gleich nach dem Verarzten eines anderen geht auch sie selbst nicht");
    });

    [Test]
    public static void DeadTargetCannotBeTreatedUntilItIsBackOnItsFeet() => Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.LinenBandage, 3));
        p.Server.HurtPlayerForTest("Bernd", 1000);
        Assert.Eventually(() => p.B.IsDead, p.Pump, "Bernd ist tot");
        p.A.HealOther(p.B.PlayerId);
        p.Wait(400);
        Assert.Equal(3, p.A.Inventory[0].Count, "an einem Toten wird nichts verbraucht");

        p.B.Respawn();
        Assert.Eventually(() => !p.B.IsDead, p.Pump, "Bernd steht wieder auf");
        p.Hurt(4);
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => p.A.Inventory[0].Count == 2 && p.B.Stats is { Health: > 6.9f }, p.Pump, "wieder auf den Beinen: der Verband wirkt");
    });

    [Test]
    public static void ThemselvesAndDepartedPlayersAreNoTargets() => Run(p =>
    {
        p.Hold(new ItemStack(ItemIds.LinenBandage, 3));
        p.Hurt(4);
        p.Server.SetHealthForTest("Anna", 4);
        Assert.Eventually(() => p.A.Stats is { Health: < 4.6f }, p.Pump, "Anna ist auch verletzt");

        // sich selbst als Ziel: das gilt nicht (dafür gibt es die Meldung zum Essen)
        p.A.HealOther(p.A.PlayerId);
        p.Wait(400);
        Assert.True(p.A.Inventory[0].Count == 3 && p.A.Stats!.Health < 4.6f, "die eigene Kennung heilt nicht");

        // Bernd geht weg, während Anna noch zielt: die Kennung ist gleich ungültig, nichts geht schief
        int gone = p.B.PlayerId;
        p.BerndLeaves();
        Assert.Eventually(() => p.Server.PositionForTest("Bernd") is null, p.Pump, "Bernd hat die Welt verlassen");
        p.A.HealOther(gone);
        p.Wait(400);
        Assert.True(p.A.Inventory[0].Count == 3, "wer weg ist, wird nicht verarztet");
    });

    /// <summary>Ein Spieler, der Meldungen schickt, wie sie das Spiel nie schickt (falsche Kennung, falsches Feld).</summary>
    private sealed class Forger : IDisposable
    {
        private readonly Connection _conn;
        public int Id { get; }

        public Forger(GameServer server, string name)
        {
            _conn = Connection.ConnectTo("127.0.0.1", server.Port, TimeSpan.FromSeconds(10));
            _conn.Send(new HelloMsg(Protocol.Version, name));
            var sw = Stopwatch.StartNew();
            while (true)
            {
                if (_conn.TryReceive(out var msg))
                {
                    if (msg is WelcomeMsg welcome) { Id = welcome.PlayerId; return; }
                    if (msg is RejectMsg reject) throw new Exception("abgelehnt: " + reject.Reason);
                }
                else Thread.Sleep(5);
                if (sw.ElapsedMilliseconds > 10000) throw new Exception("keine Antwort");
            }
        }

        public void Send(IMessage msg) => _conn.Send(msg);

        /// <summary>Wie viele Stück liegen im Feld 0 laut der letzten Bestandsmeldung (−1: keine bekommen)?</summary>
        public int CountInFirstSlot()
        {
            int count = -1;
            while (_conn.TryReceive(out var msg))
                if (msg is InventoryUpdateMsg inv) count = inv.Slots[0].IsEmpty ? 0 : inv.Slots[0].Count;
            return count;
        }

        public bool Alive => !_conn.IsClosed;

        public void Dispose() => _conn.Dispose();
    }

    [Test]
    public static void ForgedMessagesChangeNothingAndTheServerStaysUp() => Run(p =>
    {
        using var mallory = new Forger(p.Server, "Mallory");
        p.Server.ClearInventoryForTest("Mallory");
        p.Server.SetSlotForTest("Mallory", 0, new ItemStack(ItemIds.LinenBandage, 3));
        p.Hurt(4);
        Thread.Sleep(300);
        mallory.CountInFirstSlot(); // alles bisher Gesendete verwerfen

        // falsche Kennungen: die eigene, unbekannte, negative, riesige
        foreach (int target in new[] { mallory.Id, 9999, -1, int.MinValue, int.MaxValue, 0 })
            if (target != p.B.PlayerId && target != p.A.PlayerId) mallory.Send(new HealOtherMsg(target, 0));
        // falsche Felder: hinter dem Ende, ein leeres Feld, ein Feld, das kein Heilmittel hält
        foreach (byte slot in new byte[] { 255, 200, 100, 36, 20 })
            mallory.Send(new HealOtherMsg(p.B.PlayerId, slot));
        p.Server.SetSlotForTest("Mallory", 1, new ItemStack(ItemIds.Flint, 5));
        mallory.Send(new HealOtherMsg(p.B.PlayerId, 1));
        p.Wait(500);
        Assert.True(p.B.Stats!.Health < 4.6f && p.B.Stats.Regen < 0.05f, "bei Bernd kommt nichts an");
        Assert.True(mallory.Alive, "der Server hat Mallory nicht hinausgeworfen oder ist abgestürzt");

        // zur Probe, dass der Server noch lebt und Mallory wirklich einen Verband hat: Feld 0 wirkt bei Bernd
        mallory.Send(new HealOtherMsg(p.B.PlayerId, 0));
        Assert.Eventually(() => p.B.Stats is { Health: > 6.9f }, p.Pump, "das richtige Feld wirkt");
        Thread.Sleep(200);
        Assert.Equal(2, mallory.CountInFirstSlot(), "genau ein Verband wurde verbraucht");

        // Anna kann danach ganz normal weiter verarzten
        p.Hold(new ItemStack(ItemIds.LinenBandage, 2));
        Thread.Sleep(900);
        p.A.HealOther(p.B.PlayerId);
        Assert.Eventually(() => p.A.Inventory[0].Count == 1, p.Pump, "Anna verarztet Bernd");
    });

    // ---------------- Lexikon ----------------

    private static IEnumerable<LexiconPart> OthersSection(LexiconPage page)
    {
        int at = page.Parts.ToList().FindIndex(x => x.Kind == PartKind.Heading && x.Lines[0] == "Andere verarzten");
        if (at < 0) yield break;
        for (int i = at; i < page.Parts.Count && (i == at || page.Parts[i].Kind != PartKind.Heading); i++) yield return page.Parts[i];
    }

    [Test]
    public static void GuideExplainsTreatingOthersWithTheNamesFromTheRegistry()
    {
        var page = Lexicon.Find("guide:heilen")!;
        var section = OthersSection(page).ToList();
        Assert.True(section.Count >= 3, "ein Abschnitt „Andere verarzten“ mit Text und Regeln");
        string text = string.Join("\n", section.Where(x => x.Kind is PartKind.Text or PartKind.List).SelectMany(x => x.Lines));
        foreach (var d in HealingOthers.All()) Assert.True(text.Contains(d.Name), $"der Abschnitt nennt {d.Name}");
        string intro = section[1].Lines[0];
        foreach (var d in Real.Where(d => !HealingOthers.CanTreat(d)))
        {
            Assert.True(!intro.Contains(d.Name), $"{d.Name}: gehört nicht zu denen, die man anderen anlegt");
            Assert.True(text.Contains(d.Name), $"{d.Name}: steht als nur für einen selbst da");
        }
        foreach (string word in new[] { "Fadenkreuz", "rechte Maustaste", "Umschalt", "verletzt", "Wand", $"{HealingOthers.Reach:0.#} Blöcke", $"{Healing.Pause:0.#} Sekunden", $"{Healing.PoolCap:0} Lebenspunkte" })
            Assert.True(text.Contains(word), $"der Abschnitt sagt „{word}“");
        Assert.True(text.Contains(ItemRegistry.Get(ItemIds.Bowl).Name), "die Schüssel der Wundsalbe bleibt beim Helfer");
        var all = page.Parts.ToList();
        Assert.True(all.FindIndex(x => x.Kind == PartKind.Heading && x.Lines[0] == "Andere verarzten")
            < all.FindIndex(x => x.Kind == PartKind.Heading && x.Lines[0] == "Die Heilmittel nach Zeit"), "der Abschnitt steht vor den Tabellen");
    }

    [Test]
    public static void GuideSectionOnlyAppearsWhenThereAreHealingItemsToTreatOthers()
    {
        Assert.True(!OthersSection(Lexicon.HealPage([])).Any(), "ohne Heilmittel kein Abschnitt");
        var onlyYou = Real.Where(d => !HealingOthers.CanTreat(d)).ToList();
        Assert.True(!OthersSection(Lexicon.HealPage(onlyYou)).Any(), "nur Tee, Tinktur und Trank: kein Abschnitt");
        var one = OthersSection(Lexicon.HealPage([ItemRegistry.Get(ItemIds.LinenBandage)])).ToList();
        Assert.True(one.Count >= 3 && one.Any(x => x.Lines.Any(l => l.Contains("Leinenverband"))), "mit einem Verband gibt es ihn");
        string oneText = string.Join("\n", one.SelectMany(x => x.Lines));
        Assert.True(!oneText.Contains("nur bei dir selbst"), "ohne Tee und Tinkturen kein Satz darüber");
        // gemischt: der Satz „nur bei dir selbst“ nennt genau die, die es betrifft
        var mixed = OthersSection(Lexicon.HealPage([ItemRegistry.Get(ItemIds.LinenBandage), ItemRegistry.Get(ItemIds.HerbTea)])).SelectMany(x => x.Lines).ToList();
        Assert.True(mixed.Any(l => l.Contains("nur bei dir selbst") && l.Contains(ItemRegistry.Get(ItemIds.HerbTea).Name) && !l.Contains("Leinenverband")), "der Tee ist nur für einen selbst");
        foreach (var part in OthersSection(Lexicon.Find("guide:heilen")!))
            Assert.True(part.Lines.Count > 0 && part.Lines.All(l => l.Trim().Length > 0), $"leerer Baustein {part.Kind}");
    }
}
