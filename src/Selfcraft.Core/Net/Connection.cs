using System.Collections.Concurrent;
using System.Net.Sockets;

namespace Selfcraft.Core.Net;

/// <summary>
/// Eine TCP-Verbindung mit je einem Thread zum Senden und Empfangen.
/// Empfangene Nachrichten landen in einer Warteschlange und werden vom Spiel- oder Server-Thread abgeholt.
/// </summary>
public sealed class Connection : IDisposable
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly BlockingCollection<byte[]> _outgoing = new(new ConcurrentQueue<byte[]>());
    private readonly ConcurrentQueue<(IMessage Msg, long At)> _incoming = new();
    private readonly Thread _sendThread;
    private readonly Thread _receiveThread;
    private int _closed;

    // Was der Empfang annimmt. Nur der Server engt es ein (Expect, Trust); er steht vielleicht im Internet.
    private const int Anything = -1, Nothing = -2;
    private volatile int _expected = Anything, _alsoExpected = Nothing, _maxFrame = Protocol.MaxFrameSize, _maxQueued = int.MaxValue;
    private readonly bool _serverSide;

    /// <param name="stranger">Vom Server angenommen, noch nicht angemeldet: Er nimmt nur die eine Anmeldung an, und die klein.</param>
    public Connection(TcpClient client, bool stranger = false)
    {
        _client = client;
        _client.NoDelay = true;
        _stream = client.GetStream();
        RemoteAddress = client.Client.RemoteEndPoint?.ToString() ?? "?";
        if (stranger)
        {
            _serverSide = true;
            _client.SendBufferSize = 128 * 1024; // sonst lägt Windows Megabytes davon auf Vorrat, und auf schmaler Leitung wartet jede Antwort dahinter
            _client.SendTimeout = 60_000; // wer so lange nichts abnimmt, ist weg; sonst wüchse die Warteschlange ohne Ende
            Expect(MessageType.Hello, MessageType.StatusAsk); // anmelden oder nur nach der Auskunft fragen
        }
        _sendThread = new Thread(SendLoop) { IsBackground = true, Name = "Selfcraft Senden" };
        _receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "Selfcraft Empfangen" };
        _sendThread.Start();
        _receiveThread.Start();
    }

    public static Connection ConnectTo(string host, int port, TimeSpan timeout)
    {
        var client = new TcpClient();
        try
        {
            if (!client.ConnectAsync(host, port).Wait(timeout))
                throw new IOException($"Keine Antwort von {host}:{port}");
        }
        catch (AggregateException e) when (e.InnerException is not null)
        {
            client.Dispose();
            throw new IOException($"Verbindung zu {host}:{port} fehlgeschlagen: {Why(e.InnerException)}", e.InnerException);
        }
        catch
        {
            client.Dispose();
            throw;
        }
        return new Connection(client);
    }

    /// <summary>Was schiefging, in Worten des Spiels: Die Meldung von Windows käme in der Sprache des Rechners, nicht in der des Spiels.</summary>
    private static string Why(Exception e) => (e as SocketException ?? e.InnerException as SocketException)?.SocketErrorCode switch
    {
        SocketError.ConnectionRefused => "dort läuft kein Server",
        SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain => "die Adresse gibt es nicht",
        SocketError.TimedOut => "es kommt keine Antwort",
        SocketError.HostUnreachable or SocketError.NetworkUnreachable or SocketError.NetworkDown => "kein Weg durchs Netz dorthin",
        SocketError.ConnectionReset or SocketError.ConnectionAborted or SocketError.Shutdown => "die Gegenseite hat aufgelegt",
        _ => e.Message,
    };

    public string RemoteAddress { get; }

    /// <summary>Als Nächstes kommt genau eine Nachricht dieser Art (oder der anderen, wenn eine genannt ist), höchstens <see cref="Protocol.MaxHandshakeFrame"/> groß; alles andere beendet die Verbindung.</summary>
    public void Expect(MessageType type, MessageType? orElse = null)
    {
        _maxFrame = Protocol.MaxHandshakeFrame;
        _alsoExpected = orElse is { } other ? (int)other : Nothing;
        _expected = (int)type;
    }

    /// <summary>Angemeldet: jede Nachricht eines Spiels, aber keine riesige, und nicht unbegrenzt viele, die noch niemand gelesen hat.</summary>
    public void Trust(int maxQueued = 20_000)
    {
        _maxFrame = Protocol.MaxClientFrame;
        _maxQueued = maxQueued;
        _expected = Anything;
    }

    /// <summary>Schließt wie <see cref="Close"/>, wartet aber nicht darauf: Ein Fremder, der nichts abnimmt, hält so den Server-Takt nicht an.</summary>
    public void Drop(string reason)
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        CloseReason ??= reason;
        _outgoing.CompleteAdding(); // der Sende-Thread schickt den Rest und schließt den Socket
    }

    public bool IsClosed => Volatile.Read(ref _closed) != 0;

    /// <summary>Grund für das Ende der Verbindung, falls bekannt.</summary>
    public string? CloseReason { get; private set; }

    /// <summary>Anzahl wartender ausgehender Nachrichten (zum Drosseln großer Datenmengen).</summary>
    public int PendingSends => _outgoing.Count;

    private long _written, _paceWritten, _paceAt;
    private long _room = FirstRoom;

    /// <summary>So viel darf anfangs und immer warten (Bytes).</summary>
    private const int FirstRoom = 512 * 1024, LeastRoom = 48 * 1024;

    /// <summary>Takt, in dem nachgesehen wird, wie viel die Leitung schafft (Sekunden).</summary>
    private const double PaceEvery = 0.25;

    private readonly Lock _pace = new(); // das Fernland fragt aus seinen eigenen Threads

    /// <summary>
    /// Wartet schon mehr, als die Leitung in einer knappen halben Sekunde wegträgt? Dann kein Land, keine Bilder mehr hinterher: Alles geht in einer Reihe hinaus,
    /// und hinter Megabytes an Chunks käme auf einer schmalen Leitung jede Antwort erst nach vielen Sekunden an. Trägt sie gut, wächst der Platz mit
    /// jeder Messung.
    /// </summary>
    public bool Clogged
    {
        get
        {
            using var _ = _pace.EnterScope();
            long now = System.Diagnostics.Stopwatch.GetTimestamp(), written = Interlocked.Read(ref _written);
            double since = System.Diagnostics.Stopwatch.GetElapsedTime(_paceAt, now).TotalSeconds;
            if (_paceAt == 0) (_paceAt, _paceWritten) = (now, written);
            else if (since >= PaceEvery)
            {
                long carried = (long)((written - _paceWritten) * (1.5 * PaceEvery / since));
                // Was nicht gebraucht wurde, sagt nichts über die Leitung: kleiner wird der Platz nur, wenn wirklich etwas warten musste
                if (SentBytes - written > _room / 2 || carried > _room) _room = System.Math.Clamp(carried, LeastRoom, 64L * 1024 * 1024);
                (_paceAt, _paceWritten) = (now, written);
            }
            return SentBytes - written > _room;
        }
    }

    public void Send(IMessage msg)
    {
        if (IsClosed) return;
        try
        {
            var frame = Protocol.Encode(msg);
            _outgoing.Add(frame);
            SentMessages++;
            SentBytes += frame.Length;
        }
        catch (InvalidOperationException) { /* bereits geschlossen */ }
    }

    /// <summary>So viele Nachrichten und Bytes gingen bisher hinaus (zum Messen).</summary>
    public long SentMessages { get; private set; }
    public long SentBytes { get; private set; }

    public bool TryReceive(out IMessage msg)
    {
        bool any = _incoming.TryDequeue(out var next);
        (msg, _arrived) = (next.Msg, next.At);
        return any;
    }

    private long _arrived;

    /// <summary>So lange lag die zuletzt abgeholte Nachricht schon da (Sekunden): In einem langen Bild kommt manches früh und wird erst danach gelesen.</summary>
    public double Waited => System.Diagnostics.Stopwatch.GetElapsedTime(_arrived).TotalSeconds;

    /// <summary>Schließt nach dem Senden aller wartenden Nachrichten.</summary>
    public void Close(string reason)
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        CloseReason ??= reason;
        _outgoing.CompleteAdding();
        // Der Sende-Thread schließt den Socket, sobald die Warteschlange leer ist.
        if (!_sendThread.Join(TimeSpan.FromSeconds(2))) _client.Close();
    }

    private void SendLoop()
    {
        try
        {
            foreach (var frame in _outgoing.GetConsumingEnumerable())
            {
                _stream.Write(frame);
                Interlocked.Add(ref _written, frame.Length);
            }
            _stream.Flush();
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or SocketException)
        {
            Fail("Senden fehlgeschlagen: " + Why(e));
        }
        finally
        {
            try { _client.Client.Shutdown(SocketShutdown.Both); } catch { /* egal */ }
            _client.Close();
        }
    }

    private void ReceiveLoop()
    {
        var header = new byte[4];
        try
        {
            while (true)
            {
                _stream.ReadExactly(header);
                int len = BitConverter.ToInt32(header);
                // erst jetzt nachsehen: Was erwartet wird, kann sich ändern, während wir auf den Kopf warten
                int expected = _expected;
                if (expected == Nothing) throw new InvalidDataException("Nachricht vor der Antwort des Servers");
                if (len <= 0 || len > _maxFrame) throw new InvalidDataException($"Ungültige Nachrichtenlänge {len}");
                var frame = new byte[len];
                _stream.ReadExactly(frame);
                if (expected != Anything)
                {
                    // vor dem Entschlüsseln: Ein Unbekannter darf nichts anderes auspacken lassen
                    if (frame[0] != expected && frame[0] != _alsoExpected) throw new InvalidDataException("Unerwartete Nachricht vor der Anmeldung");
                    Interlocked.CompareExchange(ref _expected, Nothing, expected);
                }
                // Chunks schickt nur der Server, und sie werden beim Lesen ausgepackt: Von einem Spiel nimmt er keine an
                if (_serverSide && frame[0] == (byte)MessageType.ChunkData) throw new InvalidDataException("Unerwartete Nachricht vom Spiel");
                if (_incoming.Count >= _maxQueued) throw new InvalidDataException("Zu viele Nachrichten auf einmal");
                _incoming.Enqueue((Protocol.Decode(frame), System.Diagnostics.Stopwatch.GetTimestamp()));
            }
        }
        catch (EndOfStreamException)
        {
            Fail("Verbindung beendet");
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or SocketException)
        {
            Fail("Verbindung getrennt");
        }
        catch (InvalidDataException e)
        {
            Fail("Fehlerhafte Daten: " + e.Message);
        }
        catch (Exception e)
        {
            Fail("Unerwarteter Fehler beim Empfangen: " + e.Message);
        }
    }

    private void Fail(string reason)
    {
        CloseReason ??= reason;
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        _outgoing.CompleteAdding();
        _client.Close();
    }

    public void Dispose() => Close("Beendet");
}
