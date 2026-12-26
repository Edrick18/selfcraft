using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.Tests;

/// <summary>
/// Zusammen spielen: Passwort, Schutz vor der Anmeldung und die Portfreigabe mit einer Attrappe statt eines Routers. Alles läuft nur über 127.0.0.1;
/// kein Test fasst einen echten Router an.
/// </summary>
public static class AccessTests
{
    private const string Secret = "Kürbiskern 7 im Heu";

    private static GameServer StartServer(TestWorld world, string? password = null, Action<ServerOptionsBuilder>? change = null)
    {
        var options = new ServerOptionsBuilder { Password = password };
        change?.Invoke(options);
        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = world.Folder,
            WorldName = "Testwelt",
            Seed = 4711,
            Port = 0,
            BindAddress = IPAddress.Loopback,
            NetworkAddress = IPAddress.Loopback,
            ViewDistance = 2,
            SpawnCreatures = false,
            Password = options.Password,
            FailDelay = options.FailDelay,
            HandshakeTimeout = options.HandshakeTimeout,
        });
        server.Start();
        return server;
    }

    /// <summary>Ordner einer Testwelt; er geht nach dem Server wieder weg.</summary>
    private sealed class TestWorld : IDisposable
    {
        public string Folder { get; } = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

        public void Dispose()
        {
            try { Directory.Delete(Folder, recursive: true); } catch (IOException) { }
        }
    }

    private sealed class ServerOptionsBuilder
    {
        public string? Password;
        public TimeSpan FailDelay = TimeSpan.FromMilliseconds(50), HandshakeTimeout = TimeSpan.FromSeconds(10);
    }

    private static GameClient Join(int port, string name, string? password) =>
        GameClient.Connect("127.0.0.1", port, name, TimeSpan.FromSeconds(10), default, password);

    private static Exception Refused(int port, string name, string? password)
    {
        try
        {
            Join(port, name, password).Dispose();
        }
        catch (IOException e)
        {
            return e;
        }
        throw new Exception($"{name} kam herein");
    }

    // ---------------- Passwort ----------------

    [Test]
    public static void RightPasswordGetsIn()
    {
        using var world = new TestWorld();
        using var server = StartServer(world, Secret);
        using var anna = Join(server.Port, "Anna", Secret);
        Assert.True(anna.IsConnected, "Anna ist da");
        Assert.Eventually(() => server.OnlinePlayers.Contains("Anna"), () => { }, "der Server führt Anna");
        using var bernd = Join(server.Port, "Bernd", "  " + Secret + "  "); // Leerzeichen am Rand zählen nicht
        Assert.True(bernd.IsConnected, "Bernd ist da");
    }

    [Test]
    public static void WrongPasswordIsRefusedInBothLanguages()
    {
        using var world = new TestWorld();
        using var server = StartServer(world, Secret);
        var e = (JoinPasswordException)Refused(server.Port, "Anna", "kuerbiskern");
        Assert.True(!e.Missing, "es wurde eines genannt");
        Assert.Equal("Abgelehnt: Falsches Passwort", e.Message, "Meldung");
        Assert.Equal("Rejected: Wrong password", Phrasebook.English.Say(e.Message), "Meldung auf Englisch");
        Assert.Equal(0, server.OnlinePlayers.Length, "niemand kam herein");
    }

    [Test]
    public static void MissingPasswordAsksForOne()
    {
        using var world = new TestWorld();
        using var server = StartServer(world, Secret);
        foreach (string? nothing in new[] { null, "", "   " })
        {
            var e = (JoinPasswordException)Refused(server.Port, "Anna", nothing);
            Assert.True(e.Missing, "das Passwort fehlt");
            Assert.Equal("Der Server verlangt ein Passwort.", e.Message, "Meldung");
        }
        Assert.Equal("The server asks for a password.", Phrasebook.English.Say("Der Server verlangt ein Passwort."), "Meldung auf Englisch");
        // Fragen ohne Antwort ist kein Fehlversuch: Danach geht es mit dem richtigen
        using var anna = Join(server.Port, "Anna", Secret);
        Assert.True(anna.IsConnected, "Anna ist da");
    }

    [Test]
    public static void ServerWithoutPasswordIgnoresOne()
    {
        using var world = new TestWorld();
        using var server = StartServer(world);
        using var anna = Join(server.Port, "Anna", "irgendetwas");
        using var bernd = Join(server.Port, "Bernd", null);
        Assert.True(anna.IsConnected && bernd.IsConnected, "beide sind da");
    }

    [Test]
    public static void OpeningSetsThePasswordForTheNetwork()
    {
        using var world = new TestWorld();
        using var server = StartServer(world);
        Assert.True(!server.HasPassword && server.NetworkPort == 0, "erst zu");
        int port = server.OpenToNetwork(0, Secret);
        Assert.True(server.HasPassword && server.NetworkPort == port && port != 0 && port != server.Port, "offen mit Passwort");
        Assert.True(((JoinPasswordException)Refused(port, "Anna", null)).Missing, "ohne Passwort nicht");
        using var anna = Join(port, "Anna", Secret);
        // Noch einmal öffnen (vom Heimnetz ins Internet): derselbe Zugang, ohne Angabe bleibt das Passwort, mit neuem gilt das neue
        Assert.Equal(port, server.OpenToNetwork(0), "derselbe Anschluss");
        Assert.True(server.HasPassword, "Passwort bleibt");
        server.OpenToNetwork(0, "neu");
        Assert.Equal("Abgelehnt: Falsches Passwort", Refused(port, "Bernd", Secret).Message, "das alte gilt nicht mehr");
        using var bernd = Join(port, "Bernd", "neu");
        Assert.True(anna.IsConnected, "wer schon da ist, bleibt");
        server.OpenToNetwork(0, "");
        Assert.True(!server.HasPassword, "leer nimmt es weg");
    }

    [Test]
    public static void PasswordNeverTravelsOrGetsLogged()
    {
        using var world = new TestWorld();
        using var server = StartServer(world);
        var lines = new ConcurrentQueue<string>();
        server.Log += lines.Enqueue;
        server.SetPassword(Secret);
        using var proxy = new Eavesdropper(server.Port);
        using (var anna = Join(proxy.Port, "Anna", Secret))
            Assert.True(anna.IsConnected, "Anna ist da");
        Refused(proxy.Port, "Bernd", Secret + "!");
        Thread.Sleep(300);
        server.Save();
        byte[] heard = proxy.Heard();
        Assert.True(heard.Length > 200, "mitgehört");
        foreach (var form in new[] { Encoding.UTF8.GetBytes(Secret), Encoding.Unicode.GetBytes(Secret), Encoding.UTF8.GetBytes("Kürbiskern"), Encoding.UTF8.GetBytes("im Heu") })
            Assert.True(heard.AsSpan().IndexOf(form) < 0, "das Passwort ging im Klartext über das Netz");
        Assert.True(lines.Count > 0, "der Server hat geschrieben");
        Assert.True(!lines.Any(l => l.Contains("Heu", StringComparison.Ordinal) || l.Contains("Kürbis", StringComparison.Ordinal)), "das Passwort steht im Protokoll: " + string.Join("\n", lines));
    }

    [Test]
    public static void AnswerIsWorthNothingASecondTime()
    {
        byte[] salt = new byte[JoinPassword.SaltLength], first = new byte[JoinPassword.NonceLength], second = new byte[JoinPassword.NonceLength];
        second[0] = 1;
        byte[] key = JoinPassword.Key(Secret, salt);
        byte[] proof = JoinPassword.Proof(key, first, "Anna");
        Assert.True(!proof.AsSpan().SequenceEqual(JoinPassword.Proof(key, second, "Anna")), "andere Zufallszahl, andere Antwort");
        Assert.True(!proof.AsSpan().SequenceEqual(JoinPassword.Proof(key, first, "Bernd")), "anderer Name, andere Antwort");
        Assert.True(!key.AsSpan().SequenceEqual(JoinPassword.Key(Secret, second[..JoinPassword.SaltLength])), "anderes Salz, anderer Schlüssel");
        Assert.True(key.AsSpan().SequenceEqual(JoinPassword.Key("Ku\u0308rbiskern 7 im Heu", salt)), "Umlaute zählen gleich, wie sie auch eingegeben sind");
    }

    // ---------------- Bremse ----------------

    [Test]
    public static void GuardMakesAnAddressWaitLongerEachTime()
    {
        var guard = new LoginGuard();
        var (a, b) = (IPAddress.Parse("192.0.2.1"), IPAddress.Parse("192.0.2.2"));
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        for (int i = 1; i < LoginGuard.FreeTries; i++) guard.Failed(a, now);
        Assert.Equal(TimeSpan.Zero, guard.LockedFor(a, now), "Vertipper sind frei");
        guard.Failed(a, now);
        Assert.Equal(LoginGuard.FirstLock, guard.LockedFor(a, now), "dann warten");
        Assert.Equal(TimeSpan.Zero, guard.LockedFor(b, now), "die andere Adresse nicht");
        now += LoginGuard.FirstLock;
        Assert.Equal(TimeSpan.Zero, guard.LockedFor(a, now), "abgewartet");
        guard.Failed(a, now);
        Assert.Equal(LoginGuard.FirstLock * 2, guard.LockedFor(a, now), "doppelt so lange");
        for (int i = 0; i < 40; i++) guard.Failed(a, now);
        Assert.Equal(LoginGuard.LongestLock, guard.LockedFor(a, now), "aber nicht endlos");
        Assert.True(guard.Slowdown(now) > 1, "bei Andrang dauern Absagen länger");
        Assert.Equal(1, guard.Slowdown(now + TimeSpan.FromMinutes(2)), "danach nicht mehr");
        guard.Failed(a, now + LoginGuard.Forget + TimeSpan.FromMinutes(20));
        Assert.Equal(TimeSpan.Zero, guard.LockedFor(a, now + LoginGuard.Forget + TimeSpan.FromMinutes(20)), "nach langer Ruhe von vorn");
        guard.Succeeded(a);
        for (int i = 0; i < 10_000; i++) guard.Failed(new IPAddress(0x0A000000L + i), now);
        Assert.True(guard.LockedFor(a, now) == TimeSpan.Zero, "viele Adressen werfen nichts um");
    }

    [Test]
    public static void TooManyWrongPasswordsShutTheDoorForAWhile()
    {
        using var world = new TestWorld();
        using var server = StartServer(world, Secret);
        for (int i = 0; i < LoginGuard.FreeTries; i++)
            Assert.Equal("Abgelehnt: Falsches Passwort", Refused(server.Port, "Anna", "falsch" + i).Message, "Versuch " + i);
        var locked = Refused(server.Port, "Anna", Secret);
        Assert.True(locked.Message.StartsWith("Abgelehnt: Zu viele Fehlversuche. Bitte in ", StringComparison.Ordinal), "gesperrt, auch mit dem richtigen: " + locked.Message);
        string english = Phrasebook.English.Say(locked.Message);
        Assert.True(english.StartsWith("Rejected: Too many wrong passwords. Try again in ", StringComparison.Ordinal) && english.EndsWith(" seconds.", StringComparison.Ordinal), english);
    }

    [Test]
    public static void WrongPasswordAnswerTakesItsTime()
    {
        using var world = new TestWorld();
        using var server = StartServer(world, Secret, o => o.FailDelay = TimeSpan.FromSeconds(1));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Refused(server.Port, "Anna", "falsch");
        Assert.True(clock.Elapsed >= TimeSpan.FromSeconds(0.95), $"die Absage kam nach {clock.Elapsed.TotalSeconds:0.00} s");
    }

    // ---------------- Vor der Anmeldung ----------------

    /// <summary>Ein roher Zugang, der schickt, was das Spiel nie schickt.</summary>
    private sealed class Stranger : IDisposable
    {
        private readonly TcpClient _tcp = new();
        private readonly NetworkStream _stream;

        public Stranger(int port)
        {
            _tcp.Connect(IPAddress.Loopback, port);
            _stream = _tcp.GetStream();
            _stream.ReadTimeout = 10_000;
        }

        public void Send(byte[] bytes) => _stream.Write(bytes);
        public void Send(IMessage msg) => Send(Protocol.Encode(msg));

        /// <summary>Wartet, bis der Server auflegt (alles davor wird weggelesen); false: Er hält die Verbindung.</summary>
        public bool Dropped(int ms = 5000)
        {
            var buffer = new byte[4096];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < ms)
            {
                try
                {
                    _stream.ReadTimeout = System.Math.Max(1, ms - (int)clock.ElapsedMilliseconds);
                    if (_stream.Read(buffer) == 0) return true;
                }
                catch (IOException e)
                {
                    return e.InnerException is not SocketException { SocketErrorCode: SocketError.TimedOut };
                }
            }
            return false;
        }

        public void Dispose() => _tcp.Dispose();
    }

    private static byte[] Header(int length) => BitConverter.GetBytes(length);

    private static void StillOpen(GameServer server, string name = "Zeuge")
    {
        using var client = Join(server.Port, name, server.HasPassword ? Secret : null);
        Assert.True(client.IsConnected, "der Server nimmt weiter an");
    }

    [Test]
    public static void BigFirstMessageIsDropped()
    {
        using var world = new TestWorld();
        using var server = StartServer(world);
        foreach (int length in new[] { Protocol.MaxHandshakeFrame + 1, Protocol.MaxFrameSize, int.MaxValue, -1, 0 })
        {
            Thread.Sleep(150); // die Plätze je Adresse werden erst im nächsten Takt frei
            using var s = new Stranger(server.Port);
            s.Send(Header(length));
            Assert.True(s.Dropped(), $"Länge {length}: aufgelegt, ohne auf den Rest zu warten");
        }
        Thread.Sleep(150);
        StillOpen(server);
    }

    [Test]
    public static void OnlyTheHelloIsAcceptedFirst()
    {
        using var world = new TestWorld();
        using var server = StartServer(world, Secret);
        // alles andere, ein zweites Hello, ein Chunk (wird nicht ausgepackt), Müll
        foreach (var message in new IMessage[] { new ChatSendMsg("/gib stein"), new PasswordAnswerMsg(new byte[32]), new RespawnMsg() })
        {
            using var s = new Stranger(server.Port);
            s.Send(message);
            Assert.True(s.Dropped(), $"{message.Type} als Erstes: aufgelegt");
        }
        using (var s = new Stranger(server.Port))
        {
            s.Send(new HelloMsg(Protocol.Version, "Eve"));
            s.Send(new HelloMsg(Protocol.Version, "Eve"));
            Assert.True(s.Dropped(), "zweimal angeklopft");
        }
        Thread.Sleep(150); // die Plätze je Adresse werden erst im nächsten Takt frei
        using (var s = new Stranger(server.Port))
        {
            s.Send(new HelloMsg(Protocol.Version, "Eve"));
            Thread.Sleep(200);
            s.Send(new ChatSendMsg("hallo"));
            Assert.True(s.Dropped(), "statt des Passworts etwas anderes");
        }
        using (var s = new Stranger(server.Port))
        {
            s.Send([.. Header(5), 1, 2, 3, 4, 5]);
            Assert.True(s.Dropped(), "unlesbar");
        }
        Assert.Equal(0, server.OnlinePlayers.Length, "niemand kam herein");
        Thread.Sleep(150);
        StillOpen(server);
    }

    [Test]
    public static void SilentStrangersAreSentAwayAfterAWhile()
    {
        using var world = new TestWorld();
        using var server = StartServer(world, change: o => o.HandshakeTimeout = TimeSpan.FromSeconds(1));
        using var mute = new Stranger(server.Port);
        using var slow = new Stranger(server.Port);
        slow.Send(Header(40)); // der Kopf, der Rest kommt nie
        Assert.True(!mute.Dropped(400), "nicht sofort");
        Assert.True(mute.Dropped() && slow.Dropped(), "nach der Frist weg");
        StillOpen(server);
    }

    [Test]
    public static void OnlyAFewMayWaitAtOnce()
    {
        using var world = new TestWorld();
        using var server = StartServer(world, change: o => o.HandshakeTimeout = TimeSpan.FromSeconds(2));
        var waiting = Enumerable.Range(0, GameServer.PendingPerAddress).Select(_ => new Stranger(server.Port)).ToList();
        Thread.Sleep(200);
        using (var more = new Stranger(server.Port))
            Assert.True(more.Dropped(1000), "einer zu viel: gleich weg");
        Assert.True(!waiting[0].Dropped(200), "die ersten warten weiter");
        Assert.True(waiting.All(s => s.Dropped()), "und gehen nach der Frist");
        foreach (var s in waiting) s.Dispose();
        Thread.Sleep(200);
        StillOpen(server); // die Plätze sind wieder frei
    }

    [Test]
    public static void SlotsAreCountedPerAddressAndTogether()
    {
        var slots = new PendingSlots(3, 2);
        var (a, b) = (IPAddress.Parse("192.0.2.1"), IPAddress.Parse("192.0.2.2"));
        Assert.True(slots.TryEnter(a) && slots.TryEnter(a) && !slots.TryEnter(a), "je Adresse zwei");
        Assert.True(slots.TryEnter(b) && !slots.TryEnter(b), "zusammen drei");
        slots.Leave(a);
        Assert.True(slots.TryEnter(b), "frei geworden");
        slots.Leave(IPAddress.Loopback); // nie gekommen: nichts passiert
        Assert.True(!slots.TryEnter(a), "noch voll");
    }

    [Test]
    public static void AfterTheLoginHugeAndForeignMessagesEndTheConnection()
    {
        using var world = new TestWorld();
        using var server = StartServer(world);
        foreach (var bytes in new[] { Header(Protocol.MaxClientFrame + 1), [.. Header(5), (byte)MessageType.ChunkData, 0, 0, 0, 0] })
        {
            using var s = new Stranger(server.Port);
            s.Send(new HelloMsg(Protocol.Version, "Mallory"));
            Assert.Eventually(() => server.OnlinePlayers.Contains("Mallory"), () => { }, "Mallory ist da");
            s.Send(bytes);
            Assert.Eventually(() => !server.OnlinePlayers.Contains("Mallory"), () => s.Dropped(50), "Mallory ist wieder weg");
        }
        StillOpen(server);
    }

    [Test]
    public static void UnreadMessagesDoNotPileUpForever()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            using var game = Connection.ConnectTo("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port, TimeSpan.FromSeconds(5));
            using var server = new Connection(listener.AcceptTcpClient(), stranger: true);
            server.Trust(maxQueued: 10);
            for (int i = 0; i < 50; i++) game.Send(new ChatSendMsg("hallo"));
            Assert.Eventually(() => server.IsClosed, () => { }, "zu viel Ungelesenes beendet die Verbindung");
            Assert.True(server.CloseReason!.Contains("Zu viele Nachrichten", StringComparison.Ordinal), server.CloseReason);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Test]
    public static void OldGameGetsAReadableRefusal()
    {
        using var world = new TestWorld();
        using var server = StartServer(world, Secret);
        var conn = Connection.ConnectTo("127.0.0.1", server.Port, TimeSpan.FromSeconds(5));
        conn.Send(new HelloMsg(96, "Alt"));
        IMessage? answer = null;
        Assert.Eventually(() => conn.TryReceive(out answer!), () => { }, "Antwort");
        var reject = (RejectMsg)answer!;
        Assert.Equal($"Unterschiedliche Spielversion (Server {Protocol.Version}, Spiel 96)", reject.Reason, "Grund");
        Assert.True(Phrasebook.English.Knows(reject.Reason), "auch auf Englisch");
        conn.Dispose();
    }

    [Test]
    public static void EveryNewTextSpeaksEnglish()
    {
        foreach (string text in new[]
        {
            "Falsches Passwort", "Der Server verlangt ein Passwort.", "Zu viele Fehlversuche. Bitte in 30 Sekunden noch einmal.",
            "Noch mehr Anmeldungen abgelehnt; in dieser Minute steht keine weitere hier.", "Anmeldung von 127.0.0.1:5000 abgelehnt: Falsches Passwort",
            "Portfreigabe entfernt.", "Portfreigabe nicht entfernt (ActionFailed).", "Portfreigabe nicht entfernt: Der Router antwortet nicht.",
            "Zum Beitreten braucht es das Passwort aus serverconfig.json.",
            "Ohne Passwort kann jeder beitreten, der den Server erreicht. „Password“ in serverconfig.json setzt eins.",
        })
            Assert.True(Phrasebook.English.Knows(text), $"nicht übersetzt: {text} -> {Phrasebook.English.Say(text)}");
    }

    // ---------------- Portfreigabe mit Attrappe ----------------

    private sealed class PretendRouter : IRouter
    {
        public bool Present = true;
        public string? Refusal;
        public string Outside = "203.0.113.7";
        public int SearchMs;
        public readonly HashSet<int> Mapped = new();
        public readonly ConcurrentQueue<string> Calls = new();

        public bool Find() { Calls.Enqueue("find"); Thread.Sleep(SearchMs); return Present; }
        public string? Add(int port) { Calls.Enqueue("add " + port); if (Refusal is null) Mapped.Add(port); return Refusal; }
        public string ExternalAddress() => Outside;
        public string? Remove(int port) { Calls.Enqueue("remove " + port); Mapped.Remove(port); return null; }
    }

    private static InternetShare.Outcome Result(InternetShare share)
    {
        Assert.Eventually(() => share.Status.State != ShareState.Searching, () => { }, "die Suche endet");
        // Was dazu im Pausenmenü steht, gibt es auch auf Englisch
        Assert.True(Phrasebook.English.Knows(share.Line), $"nicht übersetzt: {share.Line} -> {Phrasebook.English.Say(share.Line)}");
        return share.Status;
    }

    [Test]
    public static void ShareMapsThePortAndTakesItAwayAgain()
    {
        var router = new PretendRouter();
        var log = new List<string>();
        using (var share = new InternetShare(() => router, 42424, log.Add))
        {
            var outcome = Result(share);
            Assert.Equal(ShareState.Open, outcome.State, "offen");
            Assert.Equal("203.0.113.7", outcome.Detail, "äußere Adresse");
            Assert.True(share.HoldsMapping && router.Mapped.Contains(42424), "die Freigabe steht");
        }
        Assert.Equal(0, router.Mapped.Count, "beim Schließen entfernt");
        Assert.Equal("find|add 42424|remove 42424", string.Join("|", router.Calls), "Aufrufe");
        Assert.Equal("Portfreigabe entfernt.", log.Single(), "Protokoll");
    }

    [Test]
    public static void ShareSaysClearlyWhatDidNotWork()
    {
        var none = new PretendRouter { Present = false };
        using (var share = new InternetShare(() => none, 42424))
        {
            Assert.Equal(ShareState.NoRouter, Result(share).State, "kein UPnP-Gerät");
            Assert.True(!share.HoldsMapping, "nichts angelegt");
        }
        Assert.Equal("find", string.Join("|", none.Calls), "ohne Router nichts weiter");

        var refusing = new PretendRouter { Refusal = "NotAuthorized" };
        using (var share = new InternetShare(() => refusing, 42424))
            Assert.Equal(new InternetShare.Outcome(ShareState.Refused, "NotAuthorized"), Result(share), "abgelehnt");
        Assert.True(!refusing.Calls.Any(c => c.StartsWith("remove", StringComparison.Ordinal)), "was nicht angelegt wurde, wird nicht entfernt");

        var inner = new PretendRouter { Outside = "100.72.3.4" };
        using (var share = new InternetShare(() => inner, 42424))
        {
            Assert.Equal(new InternetShare.Outcome(ShareState.PrivateAddress, "100.72.3.4"), Result(share), "private Adresse");
            Assert.True(share.HoldsMapping, "die Freigabe steht trotzdem");
        }
        Assert.Equal(0, inner.Mapped.Count, "und wird entfernt");

        var mute = new PretendRouter { Outside = "" };
        using (var share = new InternetShare(() => mute, 42424))
            Assert.Equal(ShareState.NoAddress, Result(share).State, "keine Adresse");
        Assert.Equal(0, mute.Mapped.Count, "entfernt");

        using (var share = new InternetShare(() => throw new InvalidOperationException("kaputt"), 42424))
            Assert.Equal(new InternetShare.Outcome(ShareState.Failed, "kaputt"), Result(share), "gescheitert");
    }

    [Test]
    public static void TheMenuTextSpeaksEnglishToo()
    {
        foreach (string text in new[]
        {
            "Internet: Suche den Router …", "Offen: 192.168.1.20:42424", "Offen: 192.168.1.20:42424 oder 10.0.0.2:42424",
            "Beitreten nur mit Passwort.", "Beitreten ohne Passwort.", "Beitreten fehlgeschlagen: Abgelehnt: Falsches Passwort",
        })
            Assert.True(Phrasebook.English.Knows(text), $"nicht übersetzt: {text} -> {Phrasebook.English.Say(text)}");
        Assert.Equal("Open: 192.168.1.20:42424 or 10.0.0.2:42424", Phrasebook.English.Say("Offen: 192.168.1.20:42424 oder 10.0.0.2:42424"), "zwei Adressen");
        Assert.Equal("Could not join: Rejected: Wrong password", Phrasebook.English.Say("Beitreten fehlgeschlagen: Abgelehnt: Falsches Passwort"), "verschachtelt");
    }

    [Test]
    public static void ClosingDuringTheSearchLeavesNothingBehind()
    {
        var router = new PretendRouter { SearchMs = 300 };
        var share = new InternetShare(() => router, 42424);
        share.Dispose();
        share.Dispose(); // zweimal schadet nicht
        Assert.Equal(0, router.Mapped.Count, "nichts stehen geblieben");
        Assert.True(!router.Calls.Any(c => c.StartsWith("add", StringComparison.Ordinal)), "gar nicht erst angelegt");
    }

    [Test]
    public static void PrivateNetworksAreNotReachable()
    {
        foreach (string inside in new[] { "10.0.0.1", "172.16.5.4", "172.31.255.1", "192.168.178.1", "100.64.0.1", "100.127.255.1", "169.254.3.3", "127.0.0.1", "0.0.0.0", "::1", "fe80::1", "fd00::5", "::ffff:192.168.0.1", "kein", "" })
            Assert.True(!InternetShare.Reachable(inside), inside + " ist von außen nicht erreichbar");
        foreach (string outside in new[] { "203.0.113.7", "1.1.1.1", "172.32.0.1", "100.128.0.1", "100.63.255.255", "192.169.0.1", "2001:db8::1" })
            Assert.True(InternetShare.Reachable(outside), outside + " ist erreichbar");
    }

    /// <summary>Sitzt zwischen Spiel und Server und merkt sich jedes Byte in beide Richtungen.</summary>
    private sealed class Eavesdropper : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly MemoryStream _heard = new();
        private readonly List<TcpClient> _open = new();

        public int Port { get; }

        public Eavesdropper(int server)
        {
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            new Thread(() =>
            {
                try
                {
                    while (true)
                    {
                        var game = _listener.AcceptTcpClient();
                        var real = new TcpClient();
                        real.Connect(IPAddress.Loopback, server);
                        lock (_open) _open.AddRange([game, real]);
                        Pipe(game, real);
                        Pipe(real, game);
                    }
                }
                catch (Exception e) when (e is SocketException or InvalidOperationException or ObjectDisposedException)
                {
                }
            }) { IsBackground = true }.Start();
        }

        private void Pipe(TcpClient from, TcpClient to) => new Thread(() =>
        {
            var buffer = new byte[8192];
            try
            {
                int n;
                while ((n = from.GetStream().Read(buffer)) > 0)
                {
                    lock (_heard) _heard.Write(buffer, 0, n);
                    to.GetStream().Write(buffer, 0, n);
                }
                to.Client.Shutdown(SocketShutdown.Send);
            }
            catch (Exception e) when (e is IOException or SocketException or InvalidOperationException or ObjectDisposedException)
            {
            }
        }) { IsBackground = true }.Start();

        public byte[] Heard()
        {
            lock (_heard) return _heard.ToArray();
        }

        public void Dispose()
        {
            _listener.Stop();
            lock (_open)
                foreach (var c in _open) c.Dispose();
        }
    }
}
