using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Göpel in der Sitzung: was sich dreht, wie es klingt und was man am angespannten Tier abliest.</summary>
public partial class GameSession
{
    private GinRenderer _gins = null!;

    /// <summary>Für den Probelauf.</summary>
    public GinRenderer GinView => _gins;

    private void ConnectGin()
    {
        AddChild(_gins = new GinRenderer(_client, _renderer, _rotors, _entities));
        _gins.Stepped += (at, gain, pitch) => _audio.Play(Sound.Hoof, at, gain, pitch);
        _gins.Creaked += at => _audio.Play(Sound.GinCreak, at);
    }

    /// <summary>Zeile am Blickziel eines Tiers am Göpel: dasselbe wie am Göpel selbst, also auch, warum es steht; leer bei jedem anderen Tier.</summary>
    private string GinStateOf(ClientEntity e) => e.Harness is { Work: DraftWork.Gin } && _gins.GinOf(e.Id) is { } foot
        ? Draft.Info(_client.World, foot, _client.World.GetBlock(foot)) : "";
}
