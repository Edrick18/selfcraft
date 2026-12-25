using Selfcraft.Game.Audio;

namespace Selfcraft.Game;

/// <summary>Die Landschaft klingt: Wetter, Vögel und Grillen, Wind in den Bäumen, Bäche und Brandung.</summary>
public partial class GameSession
{
    private Weathering _weathering = null!;
    private NatureVoices _nature = null!;
    private WaterVoices _waters = null!;

    public NatureVoices Nature => _nature;
    public WaterVoices Waters => _waters;
    public Weathering Weathering => _weathering;

    private void ConnectNature()
    {
        AddChild(_weathering = new Weathering(_audio, _client, _weather) { Listener = () => _player.WorldPosition, Underwater = () => _sky.Underwater });
        AddChild(_nature = new NatureVoices(_audio, _client) { Listener = () => _player.WorldPosition, Outside = () => _weathering.Outside, Cover = () => _forestCover });
        AddChild(_waters = new WaterVoices(_client) { Listener = () => _player.WorldPosition, Outside = () => _weathering.Outside });
        _ambient.Sources.Add(() => _nature.Chirping);
        _ambient.Sources.Add(() => _waters.Sounding);
    }
}
