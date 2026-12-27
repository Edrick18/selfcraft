using Selfcraft.Core.Content;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

// Paket Protection am Spiel: Ausweis, Verstärkung beim Ansehen und warum man hinausflog.
public sealed partial class GameClient
{
    /// <summary>Der Schlüssel, mit dem sich dieses Spiel ausweist.</summary>
    private ClientIdentity _identity = ClientIdentity.Throwaway;

    private string _playerName = "";

    /// <summary>Die zuletzt erfragte Verstärkung (<see cref="ProtectAskMsg"/>).</summary>
    public ProtectInfoMsg? Reinforcement { get; private set; }

    private string? _kickedFor;

    internal void ApplyProtection(ContentMsg msg)
    {
        switch (msg)
        {
            case IdentityAskMsg ask:
                _conn.Send(new IdentityAnswerMsg(_identity.PublicKey, _identity.Sign(ask.Nonce, _playerName)));
                break;
            case ProtectInfoMsg info:
                Reinforcement = info;
                break;
            case KickedMsg kicked:
                _kickedFor = kicked.Reason;
                break;
        }
    }
}
