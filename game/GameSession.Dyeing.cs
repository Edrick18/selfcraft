using System.Linq;
using Selfcraft.Core.Audio;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Paket Dyeing im Spiel: der Zeichner von Färbekessel, Küpe, Leine, Raupengestell, Haspel und Seifenform.</summary>
public partial class GameSession
{
    /// <summary>Auch für den Probelauf.</summary>
    public DyeingRenderer DyeWorksView { get; private set; } = null!;

    private void ConnectDyeing()
    {
        AddChild(DyeWorksView = new DyeingRenderer(_client, _renderer, _rotors) { Viewer = () => _player.WorldPosition });
        _watch.Add(DyeingRenderer.Wants, DyeWorksView.Refresh);
        DyeWorksView.Heard += (sound, at, volume, pitch) => _audio.Play(sound, at, volume, pitch);
        _ambient.Sources.Add(() => DyeWorksView.Simmering.Select(p => (Sound.LoopSimmer, p.Center, 0.8f)));
    }
}
