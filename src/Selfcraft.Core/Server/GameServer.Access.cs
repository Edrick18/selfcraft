using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

/// <summary>
/// Wer hereinkommt: annehmen, anmelden, Passwort. Der Server kann im Internet stehen, deshalb ist alles vor der Anmeldung knapp bemessen: eine kleine
/// Nachricht nach der anderen (<see cref="Connection.Expect"/>), eine Frist für das Ganze, nur wenige Unangemeldete zugleich
/// (<see cref="PendingSlots"/>) und eine Bremse gegen Durchprobieren (<see cref="LoginGuard"/>).
/// </summary>
public sealed partial class GameServer
{
    public const int PendingTotal = 16, PendingPerAddress = 4;

    private const int RefusalsLogged = 20;

    /// <summary>Angenommen, aber noch nicht in der Welt.</summary>
    private sealed class Arrival(Connection conn, IPAddress from)
    {
        public Connection Conn { get; } = conn;
        public IPAddress From { get; } = from;
        public DateTime Since { get; } = DateTime.UtcNow;

        public HelloMsg? Hello; // gesetzt, sobald die Passwortfrage oder die Frage nach dem Ausweis gestellt ist
        public bool Proving;    // wartet auf den Ausweis (Content/Protection)
        public PasswordLock? Asked;
        public byte[] Nonce = [];
        public string? Refusal; // Absage, die noch wartet
        public DateTime RefuseAt;
    }

    /// <summary>Vom Passwort bleibt nur der abgeleitete Schlüssel.</summary>
    private sealed record PasswordLock(byte[] Salt, byte[] Key)
    {
        public static PasswordLock? For(string? password)
        {
            if (JoinPassword.Clean(password).Length == 0) return null;
            var salt = RandomNumberGenerator.GetBytes(JoinPassword.SaltLength);
            return new(salt, JoinPassword.Key(password!, salt));
        }

        public bool Matches(byte[] proof, byte[] nonce, string name) => CryptographicOperations.FixedTimeEquals(proof, JoinPassword.Proof(Key, nonce, name));
    }

    private readonly ConcurrentQueue<Arrival> _newArrivals = new();
    private readonly List<Arrival> _arrivals = new();
    private readonly PendingSlots _pending = new(PendingTotal, PendingPerAddress);
    private readonly LoginGuard _guard = new();
    private volatile PasswordLock? _password;
    private DateTime _refusalMinute;
    private int _refusals;

    /// <summary>Anschluss, auf dem die Welt für andere Rechner offen ist; 0 = nicht offen.</summary>
    public int NetworkPort { get; private set; }

    /// <summary>Wird beim Beitreten ein Passwort verlangt?</summary>
    public bool HasPassword => _password is not null;

    /// <summary>Ab jetzt verlangt jede neue Anmeldung dieses Passwort; leer = keins. Wer schon da ist, bleibt.</summary>
    public void SetPassword(string? password) => _password = PasswordLock.For(password);

    /// <summary>
    /// Öffnet die Welt zusätzlich für andere Rechner (Heimnetz oder Internet). <paramref name="password"/>: null lässt es, wie es ist, leer nimmt es weg.
    /// Ist sie schon offen, ändert sich nur das Passwort.
    /// </summary>
    public int OpenToNetwork(int port = Protocol.DefaultPort, string? password = null)
    {
        if (password is not null) SetPassword(password); // vor dem Zugang: sonst käme kurz jeder herein
        if (NetworkPort != 0) return NetworkPort;
        NetworkPort = AddListener(_options.NetworkAddress, port);
        LightBeacon(_options.NetworkAddress, NetworkPort); // ab jetzt im Heimnetz zu finden (GameServer.Status.cs)
        Write($"Welt für andere geöffnet auf Anschluss {NetworkPort}.");
        return NetworkPort;
    }

    // ---------------- Annehmen (eigener Faden je Zugang) ----------------

    private void AcceptLoop(TcpListener listener)
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = listener.AcceptTcpClient();
            }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionAborted
                or SocketError.TooManyOpenSockets or SocketError.NoBufferSpaceAvailable)
            {
                Thread.Sleep(50); // ein Fremder, der gleich wieder auflegt, darf den Zugang nicht schließen
                continue;
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException)
            {
                return; // Zugang geschlossen
            }
            try
            {
                Admit(client);
            }
            catch (Exception e) when (e is SocketException or IOException or ObjectDisposedException or InvalidOperationException)
            {
                client.Dispose(); // schon wieder weg
            }
        }
    }

    private void Admit(TcpClient client)
    {
        var from = ((IPEndPoint)client.Client.RemoteEndPoint!).Address;
        if (!_pending.TryEnter(from)) { client.Dispose(); return; }
        try
        {
            _newArrivals.Enqueue(new Arrival(new Connection(client, stranger: true), from));
        }
        catch
        {
            _pending.Leave(from);
            throw;
        }
    }

    // ---------------- Anmelden (Server-Takt) ----------------

    private void AcceptNewConnections()
    {
        while (_newArrivals.TryDequeue(out var arrival)) _arrivals.Add(arrival);
    }

    private void HandleHandshakes()
    {
        var now = DateTime.UtcNow;
        for (int i = _arrivals.Count - 1; i >= 0; i--)
        {
            var a = _arrivals[i];
            if (!Settled(a, now)) continue;
            _arrivals.RemoveAt(i);
            _pending.Leave(a.From);
        }
    }

    /// <summary>Einen Schritt weiter; true: erledigt, so oder so.</summary>
    private bool Settled(Arrival a, DateTime now)
    {
        // Die Absage nach einem falschen Passwort wartet; so lange bleibt der Platz belegt, auch wenn der andere schon aufgelegt hat
        if (a.Refusal is { } reason) return now >= a.RefuseAt && Refuse(a.Conn, reason);
        if (a.Conn.TryReceive(out var msg)) return a.Hello is null ? Greet(a, msg, now) : a.Proving ? CheckIdentity(a, msg) : CheckAnswer(a, msg, now);
        if (a.Conn.IsClosed) return true;
        if (now - a.Since <= _options.HandshakeTimeout) return false;
        a.Conn.Drop("Anmeldung dauerte zu lange");
        return true;
    }

    private bool Greet(Arrival a, IMessage msg, DateTime now)
    {
        if (msg is StatusAskMsg) return AnswerStatus(a, now); // GameServer.Status.cs
        if (msg is not HelloMsg hello)
        {
            a.Conn.Drop("Erwartet Anmeldung");
            return true;
        }
        if (hello.ProtocolVersion != Protocol.Version)
            return Refuse(a.Conn, $"Unterschiedliche Spielversion (Server {Protocol.Version}, Spiel {hello.ProtocolVersion})");
        if (!NamePattern.IsMatch(hello.PlayerName)) return Refuse(a.Conn, "Name ungültig: 1 bis 16 Zeichen, nur Buchstaben, Ziffern, _ und -");
        // Wer ohne Passwort fragt, erfährt nichts über die Welt, auch nicht, wer da ist: das kommt erst in Join
        if (_password is not { } password) return Welcome(a, hello);
        if (_guard.LockedFor(a.From, now) is var wait && wait > TimeSpan.Zero) return Refuse(a.Conn, TooManyTries(wait));
        (a.Hello, a.Asked, a.Nonce) = (hello, password, RandomNumberGenerator.GetBytes(JoinPassword.NonceLength));
        a.Conn.Expect(MessageType.PasswordAnswer);
        a.Conn.Send(new PasswordChallengeMsg(password.Salt, a.Nonce));
        return false;
    }

    private bool CheckAnswer(Arrival a, IMessage msg, DateTime now)
    {
        if (msg is not PasswordAnswerMsg answer)
        {
            a.Conn.Drop("Erwartet Passwort");
            return true;
        }
        // von derselben Adresse laufen vielleicht mehrere Anmeldungen zugleich
        if (_guard.LockedFor(a.From, now) is var wait && wait > TimeSpan.Zero) return Refuse(a.Conn, TooManyTries(wait));
        if (!a.Asked!.Matches(answer.Proof, a.Nonce, a.Hello!.PlayerName))
        {
            a.RefuseAt = now + _options.FailDelay * _guard.Slowdown(now);
            a.Refusal = "Falsches Passwort";
            _guard.Failed(a.From, now);
            return false;
        }
        _guard.Succeeded(a.From);
        return Welcome(a, a.Hello); // Content/Protection: ein vergebener Name weist sich erst aus
    }

    private static string TooManyTries(TimeSpan wait) => $"Zu viele Fehlversuche. Bitte in {System.Math.Ceiling(wait.TotalSeconds):0} Sekunden noch einmal.";

    private bool Refuse(Connection conn, string reason)
    {
        conn.Send(new RejectMsg(reason));
        conn.Drop(reason);
        // Wer in Schleife anklopft, soll das Protokoll nicht volllaufen lassen
        var now = DateTime.UtcNow;
        if (now - _refusalMinute > TimeSpan.FromMinutes(1)) (_refusalMinute, _refusals) = (now, 0);
        if (++_refusals <= RefusalsLogged) Write($"Anmeldung von {conn.RemoteAddress} abgelehnt: {reason}");
        else if (_refusals == RefusalsLogged + 1) Write("Noch mehr Anmeldungen abgelehnt; in dieser Minute steht keine weitere hier.");
        return true;
    }

    private void DropArrivals()
    {
        AcceptNewConnections();
        foreach (var a in _arrivals) a.Conn.Drop("Server beendet");
        _arrivals.Clear();
    }
}
