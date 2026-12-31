using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Selfcraft.Core.Content;

namespace Selfcraft.Core.Net;

/// <summary>
/// Frage und Antwort beim Suchen im Heimnetz (UDP). Beide beginnen mit einem Kennwort und einer Zufallszahl; die Frage ist immer so groß wie die größte
/// Antwort. Eine gefälschte Absenderadresse bringt einem Angreifer so nichts: Es kommt nie mehr heraus, als er selbst hineinschickt.
/// </summary>
public static class LanWire
{
    public const int AskLength = 128, MaxName = 40, NonceLength = 8;

    private const byte Layout = 1;
    private static ReadOnlySpan<byte> Ask => "SELFCRAFT?"u8;
    private static ReadOnlySpan<byte> Answer => "SELFCRAFT!"u8;

    public static byte[] WriteAsk(ReadOnlySpan<byte> nonce)
    {
        var data = new byte[AskLength];
        Ask.CopyTo(data);
        data[Ask.Length] = Layout;
        nonce[..NonceLength].CopyTo(data.AsSpan(Ask.Length + 1));
        return data;
    }

    /// <summary>Ist das eine richtige Frage? Dann ihre Zufallszahl.</summary>
    public static bool ReadAsk(ReadOnlySpan<byte> data, out byte[] nonce)
    {
        nonce = [];
        if (data.Length != AskLength || !data.StartsWith(Ask) || data[Ask.Length] != Layout) return false;
        nonce = data.Slice(Ask.Length + 1, NonceLength).ToArray();
        return true;
    }

    public static byte[] WriteAnswer(ReadOnlySpan<byte> nonce, int gamePort, StatusMsg status)
    {
        byte[] name = Encoding.UTF8.GetBytes(status.Name);
        int used = System.Math.Min(name.Length, MaxName);
        while (used < name.Length && used > 0 && (name[used] & 0xC0) == 0x80) used--; // kein halbes Zeichen am Ende
        var data = new byte[Answer.Length + 1 + NonceLength + 2 + 4 + 2 + 2 + 1 + 1 + used];
        Answer.CopyTo(data);
        int at = Answer.Length;
        data[at++] = Layout;
        nonce[..NonceLength].CopyTo(data.AsSpan(at)); at += NonceLength;
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(at), (ushort)gamePort); at += 2;
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(at), status.Version); at += 4;
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(at), status.Players); at += 2;
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(at), status.MaxPlayers); at += 2;
        data[at++] = status.HasPassword ? (byte)1 : (byte)0;
        data[at++] = (byte)used;
        name.AsSpan(0, used).CopyTo(data.AsSpan(at));
        return data;
    }

    public static (int GamePort, StatusMsg Status)? ReadAnswer(ReadOnlySpan<byte> data, ReadOnlySpan<byte> nonce)
    {
        int head = Answer.Length + 1 + NonceLength + 2 + 4 + 2 + 2 + 1 + 1;
        if (data.Length < head || data.Length > AskLength || !data.StartsWith(Answer) || data[Answer.Length] != Layout) return null;
        int at = Answer.Length + 1;
        if (!data.Slice(at, NonceLength).SequenceEqual(nonce)) return null; // keine Antwort auf unsere Frage
        at += NonceLength;
        int port = BinaryPrimitives.ReadUInt16LittleEndian(data[at..]); at += 2;
        int version = BinaryPrimitives.ReadInt32LittleEndian(data[at..]); at += 4;
        ushort players = BinaryPrimitives.ReadUInt16LittleEndian(data[at..]); at += 2;
        ushort most = BinaryPrimitives.ReadUInt16LittleEndian(data[at..]); at += 2;
        bool password = data[at++] != 0;
        int length = data[at++];
        if (port == 0 || length > MaxName || at + length > data.Length) return null;
        return (port, new StatusMsg(version, ChatText.Clean(Encoding.UTF8.GetString(data.Slice(at, length))), players, most, password));
    }

    /// <summary>Gehört die Adresse zu diesem Rechner oder einem privaten Netz? Nur dorthin geht eine Antwort.</summary>
    public static bool IsLocal(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return true;
        if (address.AddressFamily != AddressFamily.InterNetwork) return address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal;
        var b = address.GetAddressBytes();
        return b[0] == 10 || b[0] == 172 && b[1] is >= 16 and <= 31 || b[0] == 192 && b[1] == 168 || b[0] == 169 && b[1] == 254;
    }
}

/// <summary>
/// Antwortet im Heimnetz auf die Suche nach Spielen, solange eine Welt offen ist. Verrät nur, was in <see cref="StatusMsg"/> steht, und den Anschluss.
/// Kaputtes, Fremdes und zu Häufiges bleibt ohne Antwort.
/// </summary>
public sealed class LanBeacon : IDisposable
{
    private readonly Socket _socket;
    private readonly int _gamePort;
    private readonly Func<StatusMsg> _status;
    private readonly QueryGate _gate = new(burst: 6, perSecond: 1, totalBurst: 40, totalPerSecond: 20);
    private volatile bool _closed;

    public int Port { get; }

    /// <summary>So viele Antworten gingen bisher hinaus (für Prüfungen).</summary>
    public int Answered { get; private set; }

    public LanBeacon(IPAddress address, int port, int gamePort, Func<StatusMsg> status)
    {
        (_gamePort, _status) = (gamePort, status);
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            // Zwei Welten auf einem Rechner: Ein Rundruf erreicht dann beide
            if (port != 0) _socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            LanSearch.IgnoreResets(_socket);
            _socket.Bind(new IPEndPoint(address, port));
        }
        catch
        {
            _socket.Dispose();
            throw;
        }
        Port = ((IPEndPoint)_socket.LocalEndPoint!).Port;
        new Thread(Listen) { IsBackground = true, Name = "Selfcraft Heimnetz" }.Start();
    }

    private void Listen()
    {
        var data = new byte[LanWire.AskLength + 1];
        while (!_closed)
        {
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                int n = _socket.ReceiveFrom(data, ref from);
                if (from is not IPEndPoint asker || !LanWire.IsLocal(asker.Address) || !LanWire.ReadAsk(data.AsSpan(0, n), out var nonce)) continue;
                if (!_gate.Allows(asker.Address, DateTime.UtcNow)) continue;
                _socket.SendTo(LanWire.WriteAnswer(nonce, _gamePort, _status()), asker);
                Answered++;
            }
            catch (ObjectDisposedException) { return; }
            catch (SocketException)
            {
                if (_closed) return;
                Thread.Sleep(20); // zu großes Paket oder ein Netz, das gerade weg ist: weiterhören
            }
        }
    }

    public void Dispose()
    {
        if (_closed) return;
        _closed = true;
        _socket.Dispose();
    }
}

/// <summary>Ein im Heimnetz gefundenes Spiel.</summary>
public sealed record LanGame(ServerAddress Address, StatusMsg Status, int PingMs);

/// <summary>Sucht Spiele im Heimnetz: ein Rundruf, dann kurz auf Antworten hören.</summary>
public static class LanSearch
{
    /// <summary>Auf diesem Anschluss (UDP) hören offene Welten.</summary>
    public const int Port = Protocol.DefaultPort;

    private const int MostFound = 50;

    /// <summary>Alle Rundrufadressen dieses Rechners, dazu er selbst.</summary>
    public static IReadOnlyList<IPEndPoint> Everywhere(int port = Port)
    {
        var to = new HashSet<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
        try
        {
            foreach (var net in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (net.OperationalStatus != OperationalStatus.Up || net.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var a in net.GetIPProperties().UnicastAddresses)
                {
                    if (a.Address.AddressFamily != AddressFamily.InterNetwork || !LanWire.IsLocal(a.Address)) continue; // nie in ein öffentliches Netz rufen
                    byte[] ip = a.Address.GetAddressBytes(), mask = a.IPv4Mask.GetAddressBytes();
                    if (mask.All(b => b == 0)) continue;
                    to.Add(new IPAddress(ip.Zip(mask, (i, m) => (byte)(i | ~m)).ToArray()));
                }
            }
        }
        catch (NetworkInformationException) { /* dann eben nur der allgemeine Rundruf */ }
        return [.. to.Select(a => new IPEndPoint(a, port))];
    }

    public static async Task<IReadOnlyList<LanGame>> Find(IReadOnlyList<IPEndPoint> to, TimeSpan wait, CancellationToken cancel = default)
    {
        var found = new Dictionary<ServerAddress, LanGame>();
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { EnableBroadcast = true };
        IgnoreResets(socket);
        // Wer nur diesen Rechner fragt, bleibt auch mit dem eigenen Anschluss auf ihm
        socket.Bind(new IPEndPoint(to.All(t => IPAddress.IsLoopback(t.Address)) ? IPAddress.Loopback : IPAddress.Any, 0));
        byte[] nonce = RandomNumberGenerator.GetBytes(LanWire.NonceLength), ask = LanWire.WriteAsk(nonce);
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        foreach (var target in to)
        {
            try { await socket.SendToAsync(ask, target, cancel); }
            catch (SocketException) { /* dieses Netz nimmt keinen Rundruf */ }
        }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(wait);
        var data = new byte[LanWire.AskLength + 1];
        try
        {
            while (found.Count < MostFound)
            {
                SocketReceiveFromResult got;
                try { got = await socket.ReceiveFromAsync(data, new IPEndPoint(IPAddress.Any, 0), limit.Token); }
                catch (SocketException) { continue; }
                if (got.RemoteEndPoint is not IPEndPoint from || !LanWire.IsLocal(from.Address)) continue;
                if (LanWire.ReadAnswer(data.AsSpan(0, got.ReceivedBytes), nonce) is not { } answer) continue;
                var address = new ServerAddress(from.Address.ToString(), answer.GamePort);
                int ping = (int)System.Math.Round(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                found.TryAdd(address, new LanGame(address, answer.Status, ping));
            }
        }
        catch (OperationCanceledException) { cancel.ThrowIfCancellationRequested(); }
        return Distinct(found.Values);
    }

    /// <summary>Eine Welt auf diesem Rechner antwortet über jede seiner Adressen: Einmal genügt, möglichst unter der, die auch andere erreichen.</summary>
    private static IReadOnlyList<LanGame> Distinct(IEnumerable<LanGame> games)
    {
        HashSet<string> own = ["127.0.0.1"];
        try
        {
            foreach (var net in NetworkInterface.GetAllNetworkInterfaces())
                foreach (var a in net.GetIPProperties().UnicastAddresses) own.Add(a.Address.ToString());
        }
        catch (NetworkInformationException) { }
        return [.. games.GroupBy(g => (own.Contains(g.Address.Host) ? "" : g.Address.Host, g.Address.Port))
            .Select(same => same.OrderBy(g => g.Address.Host == "127.0.0.1").ThenBy(g => g.Address.Host, StringComparer.Ordinal).First())
            .OrderBy(g => g.Status.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(g => g.Address.ToString(), StringComparer.Ordinal)];
    }

    /// <summary>Windows meldet beim nächsten Empfang, wenn eine Antwort nirgends ankam. Das ist hier kein Fehler.</summary>
    internal static void IgnoreResets(Socket socket)
    {
        const int sioUdpConnReset = unchecked((int)0x9800000C);
        if (OperatingSystem.IsWindows()) socket.IOControl(sioUdpConnReset, [0], null);
    }
}
