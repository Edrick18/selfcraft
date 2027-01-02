using Selfcraft.Core.Client;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game;

/// <summary>Musik: selten, leise und passend zur Lage (<see cref="Selfcraft.Core.Audio.Music"/>).</summary>
public partial class GameSession
{
    private MusicPlayer _tunes = null!;

    public MusicPlayer Tunes => _tunes;

    /// <summary>Für den Probelauf: Anteil der Säulen ringsum, über denen Laub steht.</summary>
    public float ForestShare => _forestCover;

    private void ConnectMusic() => AddChild(_tunes = new MusicPlayer(_client)
    {
        Arrived = () => _loaded, Listener = () => _player.WorldPosition, Underwater = () => _sky.Underwater, Cover = () => _forestCover, Outside = () => _hearing.Outside,
        Quiet = () => _radio.Audible || Decks.Audible(_player.WorldPosition) || Stage.Audible(_player.WorldPosition), // GameSession.House.cs, content/Music.cs
    });
}
