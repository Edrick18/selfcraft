using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Edelstahl im Spiel: die Gefriertruhen mit Deckel, Dunst und ihrem Brummen.</summary>
public partial class GameSession
{
    private StainlessRenderer _stainless = null!;

    /// <summary>Für den Probelauf: der Zeichner der Gefriertruhen.</summary>
    public StainlessRenderer StainlessView => _stainless;

    private void ConnectStainless()
    {
        AddChild(_stainless = new StainlessRenderer(_client, _renderer));
        _ambient.Sources.Add(() => _stainless.Sounding);
    }
}
