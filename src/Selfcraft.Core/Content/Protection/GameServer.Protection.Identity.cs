using System.Net;
using System.Security.Cryptography;
using Selfcraft.Core.Content;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

// Paket Protection: Spielernamen an Schlüssel binden. Ohne das zählte auf einem eigenen Server als Verwalter, wer den Verwalternamen trägt.
// Beim ersten Beitritt eines Namens merkt sich der Server den öffentlichen Schlüssel des Spiels (auch bei alten Spielständen: niemand wird
// ausgesperrt). Wer danach unter dem Namen kommt, muss eine Zufallszahl unterschreiben. Schlüssel stehen nie im Chat oder Protokoll.
public sealed partial class GameServer
{
    private const int NonceLength = 32;

    /// <summary>Wer gleich nach dem Beitritt seinen Schlüssel zeigen soll, mit der Zufallszahl dazu.</summary>
    private readonly Dictionary<int, byte[]> _identityAsked = new();

    /// <summary>Der gezeigte Schlüssel der Spieler, die gerade da sind (für Sperren).</summary>
    private readonly Dictionary<int, string> _playerKeys = new();

    /// <summary>Der Spieler, der die Welt selbst führt, kommt über diesen Rechner herein: Er ist, wer er sagt, und darf seinen Namen neu binden.</summary>
    private bool TrustedLocal(string name, IPAddress from) =>
        _options.LocalPlayer is { } local && local.Equals(name, StringComparison.OrdinalIgnoreCase) && IPAddress.IsLoopback(from);

    private bool TrustedLocal(PlayerSession s) => IPEndPoint.TryParse(s.Conn.RemoteAddress, out var at) && TrustedLocal(s.Name, at.Address);

    /// <summary>
    /// Nach Name und Passwort: Ist der Name schon gebunden, muss er sich erst ausweisen. Gibt es eine Sperre mit Schlüssel, auch jeder andere, damit ein
    /// Gesperrter nicht kurz unter neuem Namen hereinschaut. True: erledigt.
    /// </summary>
    private bool Welcome(Arrival a, HelloMsg hello)
    {
        if (a.Conn.IsClosed) return true;
        var now = DateTime.UtcNow;
        bool ask = _protection.Keys.ContainsKey(Low(hello.PlayerName)) || _protection.Bans.Any(b => b.Key.Length > 0 && b.Active(now));
        if (ask && !TrustedLocal(hello.PlayerName, a.From))
        {
            (a.Hello, a.Nonce, a.Proving) = (hello, RandomNumberGenerator.GetBytes(NonceLength), true);
            a.Conn.Expect(MessageType.Content);
            a.Conn.Send(new IdentityAskMsg(a.Nonce));
            return false;
        }
        Join(a.Conn, hello);
        return true;
    }

    private bool CheckIdentity(Arrival a, IMessage msg)
    {
        if (msg is not IdentityAnswerMsg answer)
        {
            a.Conn.Drop("Erwartet Ausweis");
            return true;
        }
        string name = a.Hello!.PlayerName;
        var key = ClientIdentity.Verify(answer.PublicKey, a.Nonce, name, answer.Signature);
        if (key is null || _protection.Keys.TryGetValue(Low(name), out var bound) && bound != key)
            return Refuse(a.Conn, "Dieser Name gehört auf diesem Server einem anderen Spieler. Nimm einen anderen Namen; wer den Server verwaltet, kann ihn mit /name frei freigeben.");
        if (!a.Conn.IsClosed) Join(a.Conn, a.Hello, key);
        return true;
    }

    /// <summary>Gleich nach dem Beitritt, wenn der Name noch niemandem gehört (oder dem Spieler dieses Rechners).</summary>
    private void AskIdentity(PlayerSession s)
    {
        if (_playerKeys.ContainsKey(s.Id)) return; // schon gezeigt
        var nonce = RandomNumberGenerator.GetBytes(NonceLength);
        _identityAsked[s.Id] = nonce;
        s.Conn.Send(new IdentityAskMsg(nonce));
    }

    private void IdentityAnswered(PlayerSession s, IdentityAnswerMsg answer)
    {
        if (!_identityAsked.Remove(s.Id, out var nonce)) return;
        if (ClientIdentity.Verify(answer.PublicKey, nonce, s.Name, answer.Signature) is not { } key) return;
        if (ActiveBan(s.Name, key) is { } ban)
        {
            Kick(s, BanText(ban));
            return;
        }
        BindIdentity(s, key);
    }

    /// <summary>Merkt den gezeigten Schlüssel; gehört der Name noch niemandem (oder dem Spieler dieses Rechners), gilt er ab jetzt.</summary>
    private void BindIdentity(PlayerSession s, string key)
    {
        _playerKeys[s.Id] = key;
        if (!_protection.Keys.ContainsKey(Low(s.Name)) || TrustedLocal(s)) _protection.Keys[Low(s.Name)] = key;
    }
}
