using System.Net;
using System.Net.Sockets;

namespace Selfcraft.Core.Net;

/// <summary>
/// Was die Portfreigabe vom Router braucht. Das Spiel bringt dafür UPnP mit (game/UpnpRouter.cs), Tests und Probelauf eine Attrappe: Sie dürfen nie an
/// einem echten Router etwas ändern. Alle Aufrufe blockieren und kommen nacheinander vom selben Faden (<see cref="InternetShare"/>).
/// </summary>
public interface IRouter
{
    /// <summary>Sucht den Router. False: keiner da, der Freigaben annimmt.</summary>
    bool Find();

    /// <summary>TCP-Anschluss <paramref name="port"/> von außen auf denselben dieses Rechners legen. Null: angelegt, sonst der Grund des Routers.</summary>
    string? Add(int port);

    /// <summary>Die Adresse, unter der der Router aus dem Internet zu sehen ist; leer: nennt er nicht.</summary>
    string ExternalAddress();

    /// <summary>Die Freigabe wieder wegnehmen. Null: weg, sonst der Grund des Routers.</summary>
    string? Remove(int port);
}

public enum ShareState
{
    /// <summary>Sucht den Router und legt die Freigabe an.</summary>
    Searching,
    /// <summary>Freigabe steht, die Adresse ist aus dem Internet erreichbar.</summary>
    Open,
    /// <summary>Freigabe steht, aber der Router hat selbst nur eine private Adresse.</summary>
    PrivateAddress,
    /// <summary>Freigabe steht, aber der Router nennt keine Adresse.</summary>
    NoAddress,
    /// <summary>Kein Router, der Freigaben annimmt.</summary>
    NoRouter,
    /// <summary>Der Router lehnt die Freigabe ab.</summary>
    Refused,
    /// <summary>Die Suche selbst ist gescheitert.</summary>
    Failed,
}

/// <summary>
/// Die Portfreigabe einer offenen Welt: legt sie in einem eigenen Faden an und nimmt sie beim <see cref="Dispose"/> wieder weg, auch wenn das mitten in
/// die Suche fällt. Stürzt das Spiel ab oder geht der Rechner aus, bleibt die Freigabe im Router stehen.
/// </summary>
public sealed class InternetShare : IDisposable
{
    /// <summary>Ergebnis: <paramref name="Detail"/> ist die äußere Adresse oder der Grund.</summary>
    public sealed record Outcome(ShareState State, string Detail = "");

    private readonly Func<IRouter> _router;
    private readonly Action<string>? _log;
    private readonly ManualResetEventSlim _close = new();
    private readonly Thread _worker;
    private volatile Outcome _status = new(ShareState.Searching);
    private bool _disposed;

    public InternetShare(Func<IRouter> router, int port, Action<string>? log = null)
    {
        (_router, _log, Port) = (router, log, port);
        _worker = new Thread(Work) { IsBackground = true, Name = "Selfcraft Portfreigabe" };
        _worker.Start();
    }

    public int Port { get; }

    public Outcome Status => _status;

    /// <summary>Steht im Router eine Freigabe von uns?</summary>
    public bool HoldsMapping => _status.State is ShareState.Open or ShareState.PrivateAddress or ShareState.NoAddress;

    /// <summary>Was man dem Spieler dazu sagt, in einer Zeile. Kurz: Das Pausenmenü muss damit auch in 1280 × 720 passen; mehr steht im Lexikon.</summary>
    public string Line => _status switch
    {
        (ShareState.Searching, _) => "Internet: Suche den Router …",
        (ShareState.Open, var outside) => $"Aus dem Internet: {Address(outside, Port)}",
        (ShareState.PrivateAddress, var outside) =>
            $"Internet: Freigabe steht, aber der Router hat selbst nur eine private Adresse ({outside}). Von außen kommt meist niemand herein.",
        (ShareState.NoAddress, _) => "Internet: Freigabe steht, aber der Router nennt seine äußere Adresse nicht. Sie steht in seiner Oberfläche.",
        (ShareState.NoRouter, _) => $"Internet: Kein UPnP-Gerät gefunden. Schalte UPnP im Router ein oder lege die Freigabe selbst an (TCP, Anschluss {Port}).",
        (ShareState.Refused, var why) => $"Internet: Der Router lehnt die Freigabe ab ({why}). Lege sie selbst an (TCP, Anschluss {Port}).",
        (_, var why) => $"Internet: Die Freigabe ist gescheitert ({why}).",
    };

    /// <summary>Adresse und Anschluss, wie man sie beim Beitreten eingibt.</summary>
    public static string Address(string address, int port) => address.Contains(':') ? $"[{address}]:{port}" : $"{address}:{port}";

    private void Work()
    {
        IRouter? router = null;
        bool mapped = false;
        try
        {
            router = _router();
            if (!router.Find()) { _status = new(ShareState.NoRouter); return; }
            if (_close.IsSet) return;
            if (router.Add(Port) is { } why) { _status = new(ShareState.Refused, why); return; }
            mapped = true;
            if (_close.IsSet) return;
            string outside = router.ExternalAddress();
            _status = outside.Length == 0 ? new(ShareState.NoAddress)
                : new(Reachable(outside) ? ShareState.Open : ShareState.PrivateAddress, outside);
            _close.Wait();
        }
        catch (Exception e)
        {
            _status = new(ShareState.Failed, e.Message);
        }
        finally
        {
            if (mapped)
            {
                try
                {
                    if (router!.Remove(Port) is { } why) _log?.Invoke($"Portfreigabe nicht entfernt ({why}).");
                    else _log?.Invoke("Portfreigabe entfernt.");
                }
                catch (Exception e)
                {
                    _log?.Invoke($"Portfreigabe nicht entfernt ({e.Message}).");
                }
            }
        }
    }

    /// <summary>Entfernt die Freigabe und wartet darauf, höchstens zehn Sekunden.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _close.Set();
        if (!_worker.Join(TimeSpan.FromSeconds(10))) _log?.Invoke("Portfreigabe nicht entfernt: Der Router antwortet nicht.");
    }

    /// <summary>
    /// Kann man diese Adresse aus dem Internet erreichen? Private Netze, der gemeinsame Bereich der Anbieter (CGNAT, 100.64.0.0/10) und
    /// Ähnliches nicht: Dann hängt der Router hinter einem weiteren.
    /// </summary>
    public static bool Reachable(string address)
    {
        if (!IPAddress.TryParse(address, out var ip)) return false;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        var b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            return !IPAddress.IsLoopback(ip) && !ip.IsIPv6LinkLocal && !ip.IsIPv6Multicast && !ip.Equals(IPAddress.IPv6Any) && (b[0] & 0xFE) != 0xFC;
        return b[0] switch
        {
            0 or 10 or 127 or >= 224 => false,
            100 => b[1] is < 64 or > 127,
            169 => b[1] != 254,
            172 => b[1] is < 16 or > 31,
            192 => b[1] != 168 && !(b[1] == 0 && b[2] == 0),
            _ => true,
        };
    }
}
