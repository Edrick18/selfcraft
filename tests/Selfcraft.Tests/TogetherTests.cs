using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Zusammen spielen: Auskunft für die Serverliste, Suche im Heimnetz, Spielerliste mit Ping, Privatnachrichten, Gesten und geteilte Marker. Alles läuft über
/// 127.0.0.1; kein Test ruft ins Heimnetz.
/// </summary>
public static class TogetherTests
{
    private static readonly TimeSpan Short = TimeSpan.FromSeconds(5);

    /// <summary>Ein Server und seine Gäste; räumt hinter sich auf.</summary>
    private sealed class Party : IDisposable
    {
        private readonly string _dir;
        private readonly bool _keep;
        private readonly List<Guest> _guests = [];
        public GameServer Server { get; }

        public Party(string? localPlayer = null, string? password = null, int? beacon = null, string[]? admins = null, int most = 16, string? dir = null, bool answers = true)
        {
            (_dir, _keep) = (dir ?? NewFolder(), dir is not null);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Bergdorf", Port = 0, BindAddress = IPAddress.Loopback, NetworkAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                SpawnCreatures = false, LocalPlayer = localPlayer, Password = password, BeaconPort = beacon, Admins = admins ?? [], MaxPlayers = most, AnswersQueries = answers,
            });
            Server.Start();
        }

        public static string NewFolder() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

        public Guest Join(string name, string? password = null)
        {
            var guest = new Guest(this, name, GameClient.Connect("127.0.0.1", Server.Port, name, TimeSpan.FromSeconds(10), default, password));
            _guests.Add(guest);
            return guest;
        }

        public void Pump()
        {
            foreach (var g in _guests.ToList()) g.Client.Poll(g.Events.Add);
        }

        public void Until(Func<bool> done, string what) => Assert.Eventually(done, Pump, what);

        /// <summary>So lange, dass alles, was jetzt noch unterwegs ist, angekommen wäre.</summary>
        public void Settle(double seconds = 0.5)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < until) { Pump(); Thread.Sleep(10); }
        }

        public void Leave(Guest g)
        {
            _guests.Remove(g);
            g.Client.Dispose();
            Until(() => !Server.OnlinePlayers.Contains(g.Name), $"{g.Name} ist weg");
        }

        public void Dispose()
        {
            foreach (var g in _guests) g.Client.Dispose();
            Server.Dispose();
            if (!_keep) Remove(_dir);
        }

        public static void Remove(string dir) { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    private sealed class Guest(Party party, string name, GameClient client)
    {
        public string Name => name;
        public GameClient Client => client;
        public List<ClientEvent> Events { get; } = [];
        public IEnumerable<string> Replies => Events.OfType<ClientEvent.Chat>().Where(c => c.Kind is ChatKind.Reply or ChatKind.System).Select(c => c.Text);
        public IEnumerable<ClientEvent.PrivateChat> Whispers => Events.OfType<ClientEvent.PrivateChat>();
        public IEnumerable<ClientEvent.PlayerGesture> Shown => Events.OfType<ClientEvent.PlayerGesture>();

        /// <summary>Schickt eine Zeile und gibt die nächste Antwort des Servers zurück.</summary>
        public string Say(string line)
        {
            int before = Events.Count;
            client.SendChat(line);
            string? answer = null;
            party.Until(() => (answer = Events.Skip(before).OfType<ClientEvent.Chat>().FirstOrDefault(c => c.Kind == ChatKind.Reply)?.Text) is not null, "Antwort auf " + line);
            return answer!;
        }
    }

    private static T Result<T>(Task<T> task)
    {
        Assert.True(task.Wait(TimeSpan.FromSeconds(30)), "die Abfrage wird fertig");
        return task.Result;
    }

    private static ServerAnswer Ask(int port) => Result(ServerQuery.Ask($"127.0.0.1:{port}", Short));

    private static IReadOnlyList<LanGame> Search(int port, double seconds = 0.6) => Result(LanSearch.Find([new IPEndPoint(IPAddress.Loopback, port)], TimeSpan.FromSeconds(seconds)));

    // ---------------- Adressen und gespeicherte Server ----------------

    [Test]
    public static void AddressesAreReadLikePeopleTypeThem()
    {
        foreach (var (text, host, port) in new[]
                 {
                     ("spiel.example", "spiel.example", 42424), (" 192.168.1.5:5000 ", "192.168.1.5", 5000), ("[fe80::1]:77", "fe80::1", 77), ("::1", "::1", 42424), ("[::1]", "::1", 42424),
                 })
        {
            Assert.True(ServerAddress.TryParse(text, out var a) && a.Host == host && a.Port == port, $"„{text}“ wurde {a}");
            Assert.True(ServerAddress.TryParse(a.ToString(), out var again) && again == a, $"„{text}“ kommt aus {a} zurück");
        }
        foreach (string bad in new[] { "", " ", ":5000", "a:", "a:0", "a:70000", "a:-1", "a:1x", "a b", "http://a", "[::1", "[a]:5", "[::1]5", "a:b:c", new string('a', 300) })
            Assert.True(!ServerAddress.TryParse(bad, out _), $"„{bad}“ ist keine Adresse");
    }

    [Test]
    public static void TheServerListKeepsWhatIsSoundAndForgetsNonsense()
    {
        var list = new List<SavedServer> { SavedServers.Clean("Bei Anna", "anna.example:5000")!, SavedServers.Clean("", "192.168.1.5")! };
        Assert.Equal("192.168.1.5", list[1].Name, "ohne Namen heißt er wie die Adresse");
        Assert.True(SavedServers.Read(SavedServers.Write(list)).SequenceEqual(list), "gespeichert und gelesen");
        Assert.True(SavedServers.Clean("x", "kein Server") is null, "keine Adresse");
        foreach (string bad in new[] { "", "kaputt", "{}", "[1,2]", "[null]", "[{\"Name\":null,\"Address\":null}]" }) Assert.Equal(0, SavedServers.Read(bad).Count, $"„{bad}“");
        Assert.Equal(1, SavedServers.Read("[{\"Name\":\"a\\u0007b\\nc\",\"Address\":\"a\"},{\"Name\":\"b\",\"Address\":\"a:999999\"}]").Count, "nur der gute bleibt");
        Assert.Equal("ab c", SavedServers.Read("[{\"Name\":\"a\\u0007b\\nc\",\"Address\":\"a\"}]")[0].Name, "ohne Steuerzeichen");
        Assert.Equal(SavedServers.Most, SavedServers.Read(SavedServers.Write(Enumerable.Range(0, 300).Select(i => new SavedServer("s" + i, "h" + i)))).Count, "nicht beliebig viele");
    }

    // ---------------- Auskunft ----------------

    [Test]
    public static void TheListLearnsNameCountVersionAndPasswordWithoutJoining()
    {
        using var p = new Party(password: "Kürbis 7", most: 5);
        p.Join("Anna", "Kürbis 7");
        p.Until(() => p.Server.OnlinePlayers.Length == 1, "Anna ist da");
        var a = Ask(p.Server.Port);
        Assert.Equal(ServerReach.Online, a.Reach, "erreichbar");
        Assert.Equal(new StatusMsg(Protocol.Version, "Bergdorf", 1, 5, true), a.Status!, "mehr steht nicht darin");
        Assert.True(a.SameVersion && a.PingMs is >= 1 and < 5000, $"Ping {a.PingMs}");
        Assert.Equal(1, p.Server.OnlinePlayers.Length, "niemand ist beigetreten");
        p.Settle(0.2);
        Assert.True(!p.Join("Bert", "Kürbis 7").Client.PlayerId.Equals(0), "beitreten geht danach wie immer");
    }

    [Test]
    public static void AClosedWorldTellsNothing()
    {
        using var p = new Party(localPlayer: "Anna", beacon: 0);
        Assert.Equal(ServerReach.Silent, Ask(p.Server.Port).Reach, "die Welt ist nicht geöffnet");
        Assert.Equal(0, p.Server.BeaconPort, "und im Heimnetz nicht zu finden");
        int port = p.Server.OpenToNetwork(0);
        Assert.Equal(ServerReach.Online, Ask(port).Reach, "geöffnet gibt sie Auskunft");
        Assert.True(p.Server.BeaconPort != 0 && Search(p.Server.BeaconPort).Count == 1, "und ist zu finden");
        using var quiet = new Party(answers: false, beacon: 0);
        Assert.Equal(ServerReach.Silent, Ask(quiet.Server.Port).Reach, "abgeschaltet");
        Assert.Equal(0, quiet.Server.BeaconPort, "abgeschaltet auch im Heimnetz");
    }

    [Test]
    public static void WhoIsNotThereOrNotUsIsNamedAsSuch()
    {
        var closed = new TcpListener(IPAddress.Loopback, 0);
        closed.Start();
        int free = ((IPEndPoint)closed.LocalEndpoint).Port;
        closed.Stop();
        Assert.Equal(ServerReach.Unreachable, Ask(free).Reach, "niemand da");
        Assert.Equal(ServerReach.BadAddress, Result(ServerQuery.Ask("a b", Short)).Reach, "keine Adresse");

        // etwas Fremdes nimmt ab: Unsinn, eine riesige Länge, eine andere Nachricht, gar nichts
        byte[][] answers = [[1, 2, 3], [255, 255, 255, 127, 0], [1, 0, 0, 0, 250], Protocol.Encode(new RejectMsg("nein")), []];
        foreach (var answer in answers)
        {
            var odd = new TcpListener(IPAddress.Loopback, 0);
            odd.Start();
            var serve = Task.Run(() =>
            {
                using var c = odd.AcceptTcpClient();
                _ = c.GetStream().ReadAtLeast(new byte[64], 1);
                c.GetStream().Write(answer);
            });
            Assert.Equal(ServerReach.Silent, Ask(((IPEndPoint)odd.LocalEndpoint).Port).Reach, $"Antwort mit {answer.Length} Bytes");
            serve.Wait(5000);
            odd.Stop();
        }
        // eine spätere Fassung darf hinten etwas anhängen
        byte[] frame = Protocol.Encode(new StatusMsg(999, "Später", 1, 2, false));
        Assert.Equal(new StatusMsg(999, "Später", 1, 2, false), (StatusMsg)Protocol.Decode([.. frame[4..], 1, 2, 3]), "Angehängtes wird überlesen");
        Assert.Equal("böse Zeile", ((StatusMsg)Protocol.Decode(Protocol.Encode(new StatusMsg(1, "böse\nZeile\u0007", 1, 2, false)).AsSpan(4))).Name, "der Name ist eine Zeile");
    }

    [Test]
    public static void AskingTooOftenGetsNoAnswerButPlayersStillGetIn()
    {
        using var p = new Party();
        var answers = Enumerable.Range(0, 40).Select(_ => Ask(p.Server.Port).Reach).ToList();
        int told = answers.Count(r => r == ServerReach.Online);
        Assert.True(told is >= 8 and <= 25, $"{told} von 40 Fragen beantwortet");
        Assert.True(answers.TakeLast(5).Any(r => r != ServerReach.Online), "am Ende ist Schluss");
        p.Join("Anna");
        p.Until(() => p.Server.OnlinePlayers.Contains("Anna"), "beitreten geht trotzdem");
    }

    [Test]
    public static void TheGateRefillsAndForgets()
    {
        var gate = new QueryGate(burst: 3, perSecond: 1, totalBurst: 6, totalPerSecond: 1);
        var now = DateTime.UtcNow;
        IPAddress a = IPAddress.Parse("10.0.0.1"), b = IPAddress.Parse("10.0.0.2"), c = IPAddress.Parse("10.0.0.3");
        Assert.Equal(3, Enumerable.Range(0, 9).Count(_ => gate.Allows(a, now)), "drei sind frei");
        Assert.True(gate.Allows(b, now), "eine andere Adresse merkt davon nichts");
        Assert.True(gate.Allows(b, now) && gate.Allows(b, now) && !gate.Allows(c, now), "alle zusammen: sechs");
        Assert.True(gate.Allows(a, now.AddSeconds(1.1)) && !gate.Allows(a, now.AddSeconds(1.1)), "nach einer Sekunde wieder eine");
        var wide = new QueryGate(totalBurst: 1e9, totalPerSecond: 1e9);
        for (int i = 0; i < 6000; i++) wide.Allows(new IPAddress(i + 1), now.AddMilliseconds(i));
        Assert.True(wide.Known <= 2048, $"{wide.Known} Adressen im Gedächtnis");
    }

    /// <summary>Kaputte und fremde Anfragen, auch mitten im Spiel, bringen den Server nicht aus dem Takt.</summary>
    [Test]
    public static void BrokenRequestsDoNotHurt()
    {
        using var p = new Party(beacon: 0);
        var anna = p.Join("Anna");
        var random = new Random(7);
        for (int i = 0; i < 40; i++)
        {
            using var tcp = new TcpClient();
            tcp.Connect(IPAddress.Loopback, p.Server.Port);
            var junk = new byte[random.Next(1, 200)];
            random.NextBytes(junk);
            if (i % 3 == 0) junk = [1, 0, 0, 0, (byte)(60 + i % 7)]; // eine der neuen Nachrichten, bevor jemand angemeldet ist
            try { tcp.GetStream().Write(junk); } catch (IOException) { }
        }
        using (var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            for (int i = 0; i < 200; i++)
            {
                var junk = new byte[random.Next(0, 1200)];
                random.NextBytes(junk);
                udp.Send(junk, junk.Length, new IPEndPoint(IPAddress.Loopback, p.Server.BeaconPort));
            }
        Assert.Equal(0, p.Server.BeaconAnswersForTest, "auf Unsinn kommt keine Antwort");

        // ein angemeldetes Spiel schickt Unsinn in richtigen Nachrichten; von einer Adresse warten höchstens vier auf Einlass, der Server räumt sie im nächsten Takt weg
        p.Settle();
        using var raw = Connection.ConnectTo("127.0.0.1", p.Server.Port, Short);
        raw.Send(new HelloMsg(Protocol.Version, "Bert", 0));
        p.Until(() => p.Server.OnlinePlayers.Contains("Bert"), "Bert ist da");
        IMessage[] nonsense =
        [
            new PongMsg(12345), new GestureMsg((Gesture)200), new ShareMarkMsg(99, (MarkShare)77, "\n"), new ShareMarkMsg(-1, MarkShare.Group, new string('x', 200)), new AnswerMarkMsg(5, true),
            new EditGroupMarkMsg((GroupMarkEdit)9, "", new MapMark(1, int.MaxValue, 2, int.MinValue, "x", -1, (MarkIcon)250, true)), new StatusAskMsg(), new PlayerListAskMsg(),
        ];
        foreach (var msg in nonsense) raw.Send(msg);
        p.Settle();
        Assert.True(!raw.IsClosed, "die Verbindung steht noch");
        Assert.True(p.Server.OnlinePlayers.Length == 2 && anna.Say("/wer").Contains("Bert"), "alle spielen weiter");
        Assert.Eventually(() => Search(p.Server.BeaconPort).Count == 1, () => { }, "und wer richtig fragt, bekommt Antwort");
    }

    // ---------------- Heimnetz ----------------

    [Test]
    public static void OpenWorldsAreFoundInTheHomeNetwork()
    {
        using var p = new Party(beacon: 0, password: "x", most: 9);
        var found = Search(p.Server.BeaconPort);
        Assert.Equal(1, found.Count, "gefunden");
        Assert.Equal(new StatusMsg(Protocol.Version, "Bergdorf", 0, 9, true), found[0].Status, "dieselbe Auskunft");
        Assert.Equal(p.Server.Port, found[0].Address.Port, "mit dem Anschluss zum Beitreten");
        int beacon = p.Server.BeaconPort;
        p.Server.Stop();
        Assert.Equal(0, Search(beacon, 0.3).Count, "geschlossen: nichts mehr");
    }

    [Test]
    public static void TheBeaconNeverSendsMoreThanItGets()
    {
        var full = new StatusMsg(Protocol.Version, new string('ä', 64), ushort.MaxValue, ushort.MaxValue, true);
        byte[] nonce = RandomNumberGenerator.GetBytes(LanWire.NonceLength), ask = LanWire.WriteAsk(nonce), answer = LanWire.WriteAnswer(nonce, 65535, full);
        Assert.True(answer.Length <= ask.Length, $"Frage {ask.Length}, Antwort {answer.Length} Bytes");
        Assert.True(LanWire.ReadAnswer(answer, nonce) is { GamePort: 65535 } a && a.Status.Name == new string('ä', 20), "der Name endet an einem ganzen Zeichen");
        Assert.True(LanWire.ReadAnswer(answer, new byte[LanWire.NonceLength]) is null, "eine Antwort auf eine andere Frage zählt nicht");
        for (int n = 0; n < answer.Length; n++) Assert.True(LanWire.ReadAnswer(answer.AsSpan(0, n), nonce) is null, $"abgeschnitten nach {n}");
        Assert.True(!LanWire.ReadAsk(ask.AsSpan(0, 40), out _), "eine kurze Frage bekommt keine Antwort");
        foreach (string home in new[] { "127.0.0.1", "10.1.2.3", "172.16.0.9", "172.31.255.1", "192.168.0.7", "169.254.3.3", "::1", "fe80::5", "fd00::1" }) Assert.True(LanWire.IsLocal(IPAddress.Parse(home)), home);
        foreach (string far in new[] { "8.8.8.8", "172.32.0.1", "172.15.0.1", "192.169.0.1", "100.64.0.1", "2001:db8::1" }) Assert.True(!LanWire.IsLocal(IPAddress.Parse(far)), far);
    }

    [Test]
    public static void FloodingTheBeaconRunsDry()
    {
        using var p = new Party(beacon: 0);
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        byte[] ask = LanWire.WriteAsk(RandomNumberGenerator.GetBytes(LanWire.NonceLength));
        for (int i = 0; i < 500; i++) udp.Send(ask, ask.Length, new IPEndPoint(IPAddress.Loopback, p.Server.BeaconPort));
        Thread.Sleep(400);
        Assert.True(p.Server.BeaconAnswersForTest is >= 1 and <= 10, $"{p.Server.BeaconAnswersForTest} Antworten auf 500 Fragen");
    }

    // ---------------- Spielerliste ----------------

    [Test]
    public static void ThePlayerListShowsPingRoleAndSharedGroups()
    {
        using var p = new Party(admins: ["Anna"]);
        Guest anna = p.Join("Anna"), bert = p.Join("Bert"), cora = p.Join("Cora");
        anna.Say("/gruppe create Dorf");
        anna.Say("/gruppe create Rat");
        anna.Say("/gruppe invite Dorf Bert");
        bert.Client.SendChat("/gruppe annehmen Dorf");
        p.Until(() => anna.Replies.Any(r => r.Contains("Bert ist jetzt")), "Bert ist im Dorf");
        p.Until(() => new[] { "Anna", "Bert", "Cora" }.All(n => p.Server.PingForTest(n) >= 0), "alle haben einen Ping");
        foreach (var g in new[] { anna, bert, cora }) g.Client.AskPlayerList();
        p.Until(() => anna.Client.PlayerList is not null && bert.Client.PlayerList is not null && cora.Client.PlayerList is not null, "die Liste kommt");
        var rows = bert.Client.PlayerList!.Rows;
        Assert.Equal("Anna, Bert, Cora", string.Join(", ", rows.Select(r => r.Name)), "alle, nach Namen");
        Assert.Equal(PlayerRole.Admin, rows[0].Role, "Annas Rolle");
        Assert.Equal(PlayerRole.Player, rows[2].Role, "Coras Rolle");
        Assert.True(rows.All(r => r.Ping is >= 0 and < 5000), $"Pings {string.Join(", ", rows.Select(r => r.Ping))}");
        Assert.Equal("Dorf", string.Join(", ", rows[0].Groups), "Bert sieht die gemeinsame Gruppe, nicht den Rat");
        Assert.True(cora.Client.PlayerList!.Rows.All(r => r.Groups.Length == 0), "Cora erfährt von keiner Gruppe");
        Assert.Equal("Dorf, Rat", string.Join(", ", anna.Client.PlayerList!.Rows[0].Groups), "Anna sieht ihre eigenen");
    }

    // ---------------- Privatnachrichten ----------------

    [Test]
    public static void WhispersReachOnlyTheOther()
    {
        using var p = new Party(admins: ["Cora"]);
        var log = new List<string>();
        p.Server.Log += line => { lock (log) log.Add(line); };
        Guest anna = p.Join("Anna"), bert = p.Join("Bert"), cora = p.Join("Cora");
        Assert.Equal("Dir hat noch niemand geschrieben.", bert.Say("/r hallo"), "niemand, dem er antworten könnte");
        anna.Client.SendChat("/pm bert Der Schatz  liegt am See");
        p.Until(() => bert.Whispers.Any() && anna.Whispers.Any(), "Bert liest sie");
        Assert.Equal(new ClientEvent.PrivateChat("Anna", false, "Der Schatz  liegt am See"), bert.Whispers.Single(), "wie getippt");
        Assert.Equal(new ClientEvent.PrivateChat("Bert", true, "Der Schatz  liegt am See"), anna.Whispers.Single(), "Anna sieht ihre eigene");
        bert.Client.SendChat("/r Ich komme");
        p.Until(() => anna.Whispers.Count() == 2, "die Antwort kommt an");
        Assert.Equal(new ClientEvent.PrivateChat("Bert", false, "Ich komme"), anna.Whispers.Last(), "von Bert");
        anna.Client.SendChat("/r Bis gleich");
        p.Until(() => bert.Whispers.Count() == 3, "auch wer angefangen hat, antwortet mit /r");
        p.Settle();
        Assert.True(!cora.Events.Any(e => e is ClientEvent.PrivateChat || e is ClientEvent.Chat c && (c.Text.Contains("Schatz") || c.Text.Contains("komme"))), "Cora erfährt nichts, auch nicht als Verwalterin");
        lock (log) Assert.True(!log.Any(l => l.Contains("Schatz") || l.Contains("komme")), "im Protokoll steht sie nicht");
        Assert.True(anna.Say("/pm Dora hallo").Contains("gibt es hier gerade nicht"), "wer nicht da ist");
        Assert.True(anna.Say("/pm Anna hallo").Contains("selbst"), "an sich selbst");
        Assert.True(anna.Say("/pm Bert").Contains("So geht es"), "ohne Text");
        int before = bert.Whispers.Count();
        for (int i = 0; i < 40; i++) anna.Client.SendChat($"/pm Bert {i}");
        p.Settle();
        Assert.True(bert.Whispers.Count() - before is >= 3 and <= 12, $"{bert.Whispers.Count() - before} von 40 auf einmal");
    }

    // ---------------- Gesten ----------------

    [Test]
    public static void GesturesHaveNamesAndMotions()
    {
        Assert.Equal(Enum.GetValues<Gesture>().Length - 1, Gestures.All.Length, "jede steht in der Auswahl");
        foreach (var (wish, gesture) in new[] { ("winken", Gesture.Wave), ("WAVE", Gesture.Wave), ("jub", Gesture.Cheer), ("nicken", Gesture.Nod), ("nein", Gesture.Shake), ("bow", Gesture.Bow), ("kopf", Gesture.Shake), ("achsel", Gesture.Shrug) })
            Assert.Equal(gesture, Gestures.Find(wish)?.Gesture ?? Gesture.None, wish);
        foreach (string bad in new[] { "", "xyz", "k", "n" }) Assert.True(Gestures.Find(bad) is null, $"„{bad}“ ist keine oder nicht eindeutig");
        foreach (var info in Gestures.All)
        {
            Assert.Equal(0d, GestureMotion.Weight(info.Gesture, 0), "fängt aus der Ruhe an");
            Assert.Equal(0d, GestureMotion.Weight(info.Gesture, info.Seconds), "und hört in Ruhe auf");
            Assert.True(GestureMotion.Weight(info.Gesture, info.Seconds / 2) > 0.99, "dazwischen ganz");
            GesturePose last = default;
            double moved = 0;
            for (double t = 0; t <= info.Seconds; t += 1 / 60.0)
            {
                var now = GestureMotion.At(info.Gesture, t, 0.3f);
                foreach (var hand in new[] { now.Right, now.Left })
                    if (hand is { } h) Assert.True(h.Y is > -0.7f and < 0.72f && System.Math.Abs(h.Z) < 0.72f && h.X < 0.75f, $"{info.Name}: Hand bei {h}");
                Assert.True(System.Math.Abs(now.HeadPitch) < 0.6f && System.Math.Abs(now.HeadYaw) < 0.8f && now.Lean is > -0.3f and < 0.9f, $"{info.Name}: Kopf und Rumpf bleiben im Rahmen");
                if (t > 0)
                {
                    float jump = System.Math.Max(Gap(now.Right, last.Right), Gap(now.Left, last.Left));
                    Assert.True(jump < 0.06f, $"{info.Name}: Die Hand springt um {jump:0.00}");
                    moved += jump + System.Math.Abs(now.HeadPitch - last.HeadPitch) + System.Math.Abs(now.HeadYaw - last.HeadYaw);
                }
                last = now;
            }
            if (info.Gesture is not (Gesture.Point or Gesture.Bow or Gesture.Shrug)) Assert.True(moved > 0.3, $"{info.Name} bewegt sich ({moved:0.00})");
        }
        static float Gap(System.Numerics.Vector3? a, System.Numerics.Vector3? b) => a is { } x && b is { } y ? (x - y).Length() : 0;
    }

    [Test]
    public static void GesturesAreSeenNearbyAndEndOnTheMove()
    {
        using var p = new Party(admins: ["Anna"]);
        Guest anna = p.Join("Anna"), bert = p.Join("Bert"), cora = p.Join("Cora");
        var feet = p.Server.PositionForTest("Anna")!.Value;
        void At(Guest g, Vec3d to, bool sneak = false) => g.Client.SendMove(to, 0, 0.4f, sneak);
        At(bert, feet + new Vec3d(3, 0, 0));
        for (int i = 1; i <= 5; i++) At(cora, feet + new Vec3d(35 * i, 0, 0)); // jeder Schritt darf höchstens 40 Blöcke weit sein
        p.Until(() => (p.Server.PositionForTest("Cora")!.Value - feet).Length > Gestures.Range, "Cora ist weit weg");
        anna.Client.DoGesture(Gesture.Wave);
        p.Until(() => bert.Shown.Any() && anna.Shown.Any(), "Bert und Anna sehen es");
        Assert.Equal((anna.Client.PlayerId, Gesture.Wave), (bert.Shown.Single().PlayerId, bert.Shown.Single().Gesture), "Anna winkt");
        p.Settle(0.3);
        Assert.True(!cora.Shown.Any(), "zu weit weg");

        At(anna, feet + new Vec3d(0.05, 0, 0));
        p.Settle(0.2);
        Assert.Equal(Gesture.Wave, p.Server.GestureForTest("Anna"), "ein Zittern beendet nichts");
        At(anna, feet + new Vec3d(0.6, 0, 0));
        p.Until(() => bert.Shown.LastOrDefault()?.Gesture == Gesture.None, "wer losläuft, hört auf");

        anna.Client.SendChat("/geste jubeln");
        p.Until(() => bert.Shown.Last().Gesture == Gesture.Cheer, "/geste geht genauso");
        anna.Client.Attack(0);
        p.Until(() => bert.Shown.Last().Gesture == Gesture.None, "wer zuschlägt, hört auf");
        Assert.True(anna.Say("/geste tanzen").Contains("Winken"), "unbekannt: die Auswahl steht da");

        int before = bert.Shown.Count();
        for (int i = 0; i < 40; i++) anna.Client.DoGesture(Gesture.Nod);
        p.Settle();
        Assert.True(bert.Shown.Count() - before <= 6, $"{bert.Shown.Count() - before} von 40 auf einmal");
        p.Until(() => p.Server.GestureForTest("Anna") == Gesture.None, "sie geht von selbst zu Ende");
        anna.Say("/gamemode zuschauen Anna");
        Assert.True(anna.Say("/geste winken").Contains("gerade nicht"), "wer nur zuschaut, winkt nicht");
    }

    // ---------------- Marker ----------------

    private static MapMark MarkOf(Party p, Guest g, string name)
    {
        var at = p.Server.PositionForTest(g.Name)!.Value.ToBlockPos();
        g.Client.AddMark(at.X + 5, at.Y, at.Z, name, 0x57B038, MarkIcon.Ore, pinned: true);
        p.Until(() => g.Client.Marks.Any(m => m.Name == name), $"Marker {name}");
        return g.Client.Marks.First(m => m.Name == name);
    }

    [Test]
    public static void AMarkCanBeSentKeptAndRefused()
    {
        using var p = new Party();
        Guest anna = p.Join("Anna"), bert = p.Join("Bert"), cora = p.Join("Cora");
        var copper = MarkOf(p, anna, "Kupfer am Hang");
        anna.Client.ShareMark(copper, MarkShare.Player, "bert");
        p.Until(() => bert.Client.MarkOffers.Count == 1, "Bert bekommt ihn angeboten");
        var offer = bert.Client.MarkOffers[0];
        Assert.True(offer is { From: "Anna", Group: "" } && (offer.Mark.X, offer.Mark.Name, offer.Mark.Rgb, offer.Mark.Pinned) == (copper.X, copper.Name, copper.Rgb, false), "mit allem, was darauf steht");
        Assert.Equal(0, bert.Client.Marks.Count, "auf der Karte liegt er noch nicht");
        p.Settle(0.3);
        Assert.True(cora.Client.MarkOffers.Count == 0 && !cora.Replies.Any(r => r.Contains("Marker")), "Cora erfährt nichts");
        cora.Client.AnswerMark(offer, keep: true); // fremde Angebote gehen sie nichts an
        bert.Client.AnswerMark(offer, keep: true);
        p.Until(() => bert.Client.Marks.Count == 1 && bert.Client.MarkOffers.Count == 0, "behalten: jetzt ist es seiner");
        p.Settle(0.2);
        Assert.Equal(0, cora.Client.Marks.Count, "Cora hat keinen");
        bert.Client.RemoveMark(bert.Client.Marks[0]);
        p.Until(() => bert.Client.Marks.Count == 0, "und er kann ihn löschen");
        Assert.Equal(1, anna.Client.Marks.Count, "Annas bleibt");

        anna.Client.ShareMark(copper, MarkShare.Player, "Bert");
        p.Until(() => bert.Client.MarkOffers.Count == 1, "noch einmal");
        Assert.Equal("Marker von Anna abgelehnt.", bert.Say("/marker ablehnen"), "abgelehnt mit dem Befehl");
        p.Until(() => bert.Client.MarkOffers.Count == 0 && bert.Client.Marks.Count == 0, "weg");
        anna.Client.ShareMark(copper with { Id = 77 }, MarkShare.Player, "Bert"); // einen Marker, den sie nicht hat
        for (int i = 0; i < 30; i++) { anna.Client.ShareMark(copper, MarkShare.Player, "Bert"); p.Settle(0.12); }
        Assert.Equal(GameServer.MaxOffersFrom, bert.Client.MarkOffers.Count, "von einem Absender nur ein paar");
        Assert.True(anna.Replies.Any(r => r.Contains("noch zu viele Marker offen")), "Anna erfährt, warum");
    }

    [Test]
    public static void AGroupSharesMarksForGood()
    {
        string dir = Party.NewFolder();
        try
        {
            using (var p = new Party(dir: dir))
            {
                Guest anna = p.Join("Anna"), bert = p.Join("Bert"), cora = p.Join("Cora");
                anna.Say("/gruppe create Dorf");
                foreach (var g in new[] { bert }) { anna.Say($"/gruppe invite Dorf {g.Name}"); g.Client.SendChat("/gruppe annehmen Dorf"); }
                p.Until(() => anna.Replies.Any(r => r.Contains("Bert ist jetzt")), "Bert ist im Dorf");
                var iron = MarkOf(p, anna, "Eisen");
                var wood = MarkOf(p, bert, "Holz");
                cora.Client.ShareMark(MarkOf(p, cora, "Falle"), MarkShare.GroupForGood, "Dorf");
                p.Until(() => cora.Replies.Any(r => r.Contains("nicht in dieser Gruppe")), "Fremde teilen dort nichts");

                anna.Client.ShareMark(iron, MarkShare.Group, "Dorf");
                p.Until(() => bert.Client.MarkOffers is [{ Group: "Dorf" }], "einmalig an die Gruppe: Bert wird gefragt");
                Assert.Equal(0, anna.Client.MarkOffers.Count, "sie selbst nicht");
                bert.Client.AnswerMark(bert.Client.MarkOffers[0], keep: false);

                anna.Client.ShareMark(iron, MarkShare.GroupForGood, "dorf");
                bert.Client.ShareMark(wood, MarkShare.GroupForGood, "Dorf");
                p.Until(() => anna.Client.GroupMarks.Count == 2 && bert.Client.GroupMarks.Count == 2, "beide sehen beide");
                Assert.Equal(0, cora.Client.GroupMarks.Count, "Cora sieht keinen");
                GroupMark Of(Guest g, string name) => g.Client.GroupMarks.First(m => m.Mark.Name == name);
                Assert.True(Of(anna, "Eisen").MayEdit && Of(anna, "Holz").MayEdit, "wer die Gruppe leitet, darf an alle");
                Assert.True(!Of(bert, "Eisen").MayEdit && Of(bert, "Holz") is { MayEdit: true, By: "Bert" }, "Bert nur an seinen");
                Assert.True(bert.Client.Marks.All(m => m.Name != "Eisen"), "er liegt nicht unter Berts eigenen");

                bert.Client.EditGroupMark(Of(bert, "Eisen"), GroupMarkEdit.Remove); // darf er nicht
                bert.Client.EditGroupMark(Of(bert, "Holz"), GroupMarkEdit.Change, Of(bert, "Holz").Mark with { Name = "Eichen", Icon = MarkIcon.Tree, X = 1 });
                cora.Client.EditGroupMark(Of(anna, "Eisen"), GroupMarkEdit.Remove);
                p.Until(() => anna.Client.GroupMarks.Any(m => m.Mark.Name == "Eichen"), "geändert");
                p.Settle(0.3);
                Assert.True(anna.Client.GroupMarks.Count == 2 && Of(anna, "Eichen").Mark is { Icon: MarkIcon.Tree } m2 && m2.X == wood.X, "der Ort bleibt, und löschen konnte ihn keiner von beiden");

                bert.Client.EditGroupMark(Of(bert, "Eisen"), GroupMarkEdit.Hide);
                p.Until(() => bert.Client.GroupMarks.Count == 1, "abgelehnt: nur bei ihm weg");
                Assert.Equal(2, anna.Client.GroupMarks.Count, "Anna hat noch beide");
                Assert.True(bert.Say("/marker einblenden Dorf").Contains("wieder zu sehen"), "zurückholen");
                p.Until(() => bert.Client.GroupMarks.Count == 2, "wieder da");
                bert.Client.EditGroupMark(Of(bert, "Eisen"), GroupMarkEdit.Keep);
                p.Until(() => bert.Client.GroupMarks.Count == 1 && bert.Client.Marks.Any(m => m.Name == "Eisen"), "behalten: ein eigener statt des gemeinsamen");

                p.Server.AllowMapForTest(false);
                p.Until(() => anna.Client.GroupMarks.Count == 0, "ohne Karte keine Marker");
                p.Server.AllowMapForTest(true);
                p.Until(() => anna.Client.GroupMarks.Count == 2, "mit Karte wieder");
                p.Server.Save();
            }
            using (var p = new Party(dir: dir))
            {
                Guest anna = p.Join("Anna"), bert = p.Join("Bert");
                p.Until(() => anna.Client.GroupMarks.Count == 2 && bert.Client.GroupMarks.Count == 1, "steht im Spielstand, auch was Bert ausgeblendet hat");
                anna.Say("/gruppe kick Dorf Bert");
                p.Until(() => bert.Client.GroupMarks.Count == 0, "wer nicht mehr dabei ist, sieht keinen mehr");
                anna.Client.SendChat("/gruppe disband Dorf");
                p.Until(() => anna.Client.GroupMarks.Count == 0, "mit der Gruppe sind sie weg");
            }
        }
        finally { Party.Remove(dir); }
    }

    /// <summary>Gruppen aus einer Welt, die noch keine gemeinsamen Marker kannte, und solche mit Unsinn darin.</summary>
    [Test]
    public static void OldAndDamagedGroupsLoad()
    {
        var old = System.Text.Json.JsonDocument.Parse("""{"Groups":[{"Name":"Dorf","Owner":"anna"}]}""").RootElement;
        Assert.Equal(0, ProtectionData.Load(old).Groups[0].Marks.Count, "ohne Marker");
        var odd = System.Text.Json.JsonDocument.Parse("""
            {"Groups":[{"Name":"Dorf","Owner":"anna","Marks":[null,{"By":"anna"},{"By":"anna","Mark":{"Id":0,"X":1,"Y":1,"Z":1,"Name":"a","Rgb":1,"Icon":0,"Pinned":false}},
            {"By":"anna","Hidden":null,"Mark":{"Id":3,"X":1,"Y":99999,"Z":1,"Name":"gut","Rgb":-1,"Icon":77,"Pinned":false}},{"By":"b","Mark":{"Id":3,"X":1,"Y":1,"Z":1,"Name":"doppelt","Rgb":1,"Icon":0,"Pinned":false}}]},
            {"Name":"Rat","Owner":"anna","Marks":null}]}
            """).RootElement;
        var groups = ProtectionData.Load(odd).Groups;
        Assert.True(groups[0].Marks is [{ Mark: { Name: "gut", Icon: MarkIcon.Pin, Rgb: 0xFFFFFF } }] && groups[0].Marks[0].Hidden.Count == 0, "nur der brauchbare bleibt");
        Assert.Equal(0, groups[1].Marks.Count, "null ist leer");
    }

    [Test]
    public static void TheNewMessagesSurviveTheWire()
    {
        var mark = new MapMark(3, 10, 20, 30, "Käse", 0xABCDEF, MarkIcon.Home, true);
        IMessage[] all =
        [
            new StatusAskMsg(), new StatusMsg(124, "Dorf", 3, 16, true), new PingMsg(-5), new PongMsg(7), new PlayerListAskMsg(),
            new PlayerListMsg([new(1, "Anna", 12, PlayerRole.Admin, ["Dorf", "Rat"]), new(2, "Bert", -1, PlayerRole.Visitor, [])], 16), new PrivateChatMsg("Anna", true, "hallo"), new GestureMsg(Gesture.Bow),
            new PlayerGestureMsg(4, Gesture.Clap, 0.5f), new ShareMarkMsg(3, MarkShare.GroupForGood, "Dorf"), new AnswerMarkMsg(9, true), new EditGroupMarkMsg(GroupMarkEdit.Hide, "Dorf", mark),
            new MarkOffersMsg([new(1, "Anna", "", mark)]), new GroupMarksMsg([new("Dorf", "Anna", true, mark)]),
        ];
        foreach (var msg in all) Assert.Equal(msg, Protocol.Decode(Protocol.Encode(msg).AsSpan(4)), msg.Type.ToString());
        Assert.Equal(all.Length, all.Select(m => m.Type).Distinct().Count(), "jede Nummer einmal");
        Assert.True(all.All(m => (int)m.Type is >= 60 and <= 69 or >= 180 and <= 189), "in den vergebenen Bereichen");
    }
}
