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
    private readonly ConcurrentQueue<IMessage> _incoming = new();
    private readonly Thread _sendThread;
    private readonly Thread _receiveThread;
    private int _closed;

    public Connection(TcpClient client)
    {
        _client = client;
        _client.NoDelay = true;
        _stream = client.GetStream();
        RemoteAddress = client.Client.RemoteEndPoint?.ToString() ?? "?";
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
            throw new IOException($"Verbindung zu {host}:{port} fehlgeschlagen: {e.InnerException.Message}", e.InnerException);
        }
        catch
        {
            client.Dispose();
            throw;
        }
        return new Connection(client);
    }

    public string RemoteAddress { get; }

    public bool IsClosed => Volatile.Read(ref _closed) != 0;

    /// <summary>Grund für das Ende der Verbindung, falls bekannt.</summary>
    public string? CloseReason { get; private set; }

    /// <summary>Anzahl wartender ausgehender Nachrichten (zum Drosseln großer Datenmengen).</summary>
    public int PendingSends => _outgoing.Count;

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

    public bool TryReceive(out IMessage msg) => _incoming.TryDequeue(out msg!);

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
                _stream.Write(frame);
            _stream.Flush();
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or SocketException)
        {
            Fail("Senden fehlgeschlagen: " + e.Message);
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
                if (len <= 0 || len > Protocol.MaxFrameSize) throw new InvalidDataException($"Ungültige Nachrichtenlänge {len}");
                var frame = new byte[len];
                _stream.ReadExactly(frame);
                _incoming.Enqueue(Protocol.Decode(frame));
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
