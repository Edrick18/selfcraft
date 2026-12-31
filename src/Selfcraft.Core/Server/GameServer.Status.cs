using System.Net;
using System.Net.Sockets;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

/// <summary>
/// Auskunft an Unbekannte: Die Serverliste fragt über den gewöhnlichen Anschluss, die Suche im Heimnetz über UDP (<see cref="LanBeacon"/>). Beide erfahren
/// nur, was in <see cref="StatusMsg"/> steht, und nur, solange die Welt für andere offen ist. Wer da ist, erfährt erst, wer beigetreten ist.
/// </summary>
public sealed partial class GameServer
{
    private readonly QueryGate _queries = new();
    private LanBeacon? _beacon;

    /// <summary>Anschluss (UDP), auf dem die Suche im Heimnetz die Welt findet; 0: gar nicht.</summary>
    public int BeaconPort => _beacon?.Port ?? 0;

    /// <summary>Ist die Welt für andere offen? Der eigene Server immer, die Welt eines Spielers erst, wenn er sie öffnet.</summary>
    private bool IsOpen => _options.LocalPlayer is null || NetworkPort != 0;

    private StatusMsg Status() => new(Protocol.Version, Shorten(Content.ChatText.Clean(_info.Name), StatusMsg.MaxName),
        (ushort)System.Math.Min(OnlinePlayers.Length, ushort.MaxValue), (ushort)System.Math.Clamp(_options.MaxPlayers, 0, ushort.MaxValue), HasPassword);

    private static string Shorten(string text, int most) => text.Length <= most ? text : text[..most];

    /// <summary>Eine Auskunft über die gewöhnliche Verbindung; danach ist sie zu Ende. Wer zu oft fragt, bekommt nichts mehr zu hören.</summary>
    private bool AnswerStatus(Arrival a, DateTime now)
    {
        if (_options.AnswersQueries && IsOpen && _queries.Allows(a.From, now)) a.Conn.Send(Status());
        a.Conn.Drop("Auskunft");
        return true;
    }

    /// <summary>Ab jetzt im Heimnetz zu finden. Geht das nicht, läuft die Welt trotzdem.</summary>
    private void LightBeacon(IPAddress address, int gamePort)
    {
        if (_beacon is not null || !_options.AnswersQueries || _options.BeaconPort is not { } port) return;
        try
        {
            _beacon = new LanBeacon(address.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.Any : address, port, gamePort, Status);
        }
        catch (SocketException e)
        {
            Write($"Im Heimnetz nicht zu finden, beitreten geht trotzdem: {e.Message}");
        }
    }

    /// <summary>So viele Antworten gab die Suche im Heimnetz (für Tests).</summary>
    public int BeaconAnswersForTest => _beacon?.Answered ?? 0;
}
