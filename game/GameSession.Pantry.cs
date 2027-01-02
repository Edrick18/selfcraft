using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Paket Pantry im Spiel: Rösttrommel, Rührspatel und die Klänge von Kessel und Kaffeemaschine.</summary>
public partial class GameSession
{
    /// <summary>Auch für den Probelauf.</summary>
    public PantryRenderer Kitchen { get; private set; } = null!;

    private void ConnectPantry()
    {
        AddChild(Kitchen = new PantryRenderer(_client, _renderer, _rotors) { Viewer = () => _player.WorldPosition });
        _watch.Add(PantryRenderer.Wants, Kitchen.Refresh);
        Kitchen.Tumbled += at => _audio.Play(Sound.SeedRun, at, 0.35f, 0.9f);
        _ambient.Sources.Add(() => Kitchen.Sounding);
    }
}
