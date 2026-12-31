using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.Sockets;

namespace Selfcraft.Core.Net;

/// <summary>Was über einen Server herauskam.</summary>
public enum ServerReach : byte
{
    Asking,      // die Antwort steht noch aus
    Online,
    Silent,      // jemand nimmt die Verbindung an, sagt aber nichts: ältere Fassung oder etwas anderes
    Unreachable,
    BadAddress,
}

public sealed record ServerAnswer(ServerReach Reach, StatusMsg? Status = null, int PingMs = -1)
{
    public bool SameVersion => Status?.Version == Protocol.Version;
}

/// <summary>Fragt einen Server nach seiner Auskunft, ohne beizutreten.</summary>
public static class ServerQuery
{
    private const int MaxAnswer = 1024;

    public static async Task<ServerAnswer> Ask(string address, TimeSpan timeout, CancellationToken cancel = default)
    {
        if (!ServerAddress.TryParse(address, out var to)) return new(ServerReach.BadAddress);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(timeout);
        bool connected = false;
        try
        {
            var ips = await System.Net.Dns.GetHostAddressesAsync(to.Host, limit.Token);
            using var client = new TcpClient(ips.Any(i => i.AddressFamily == AddressFamily.InterNetworkV6) && ips.All(i => i.AddressFamily != AddressFamily.InterNetwork) ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork) { NoDelay = true };
            // Der Verbindungsaufbau ist genau ein Hin und Her; die Antwort selbst wartet auf den Takt des Servers und taugt nicht zum Messen
            long start = Stopwatch.GetTimestamp();
            await client.ConnectAsync([.. ips.Where(i => i.AddressFamily == client.Client.AddressFamily)], to.Port, limit.Token);
            int ping = System.Math.Max(1, (int)System.Math.Round(Stopwatch.GetElapsedTime(start).TotalMilliseconds));
            connected = true;
            var stream = client.GetStream();
            await stream.WriteAsync(Protocol.Encode(new StatusAskMsg()), limit.Token);
            var head = new byte[4];
            await stream.ReadExactlyAsync(head, limit.Token);
            int length = BinaryPrimitives.ReadInt32LittleEndian(head);
            if (length is < 1 or > MaxAnswer) return new(ServerReach.Silent);
            var frame = new byte[length];
            await stream.ReadExactlyAsync(frame, limit.Token);
            // nur die Auskunft entschlüsseln: Der Rechner am anderen Ende ist fremd
            return frame[0] == (byte)MessageType.Status && Protocol.Decode(frame) is StatusMsg status ? new(ServerReach.Online, status, ping) : new(ServerReach.Silent);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ArgumentException or InvalidDataException or FormatException or ObjectDisposedException)
        {
            return new(connected ? ServerReach.Silent : ServerReach.Unreachable);
        }
    }
}
