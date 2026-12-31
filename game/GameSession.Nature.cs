using Godot;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game;

/// <summary>Die Landschaft klingt: Wetter, Vögel und Grillen, Wind in den Bäumen, Bäche und Brandung.</summary>
public partial class GameSession
{
    private Hearing _hearing = null!;
    private Weathering _weathering = null!;
    private NatureVoices _nature = null!;
    private WaterVoices _waters = null!;
    private StormVoices _storm = null!;

    public NatureVoices Nature => _nature;
    public WaterVoices Waters => _waters;
    public Weathering Weathering => _weathering;
    public Hearing Hearing => _hearing;
    public Creatures Beasts => _creatures;

    /// <summary>Für den Probelauf: alles, was Klänge auswählt, ohne den Abspieler selbst.</summary>
    public Node[] Listening => [_weathering, _nature, _waters, _storm, _hearing, _creatures, _ambient];

    private void ConnectNature()
    {
        AddChild(_hearing = new Hearing(_client, _audio) { Listener = () => _player.WorldPosition, Underwater = () => _sky.Underwater });
        _audio.Hearing = _hearing;
        AddChild(_weathering = new Weathering(_audio, _client, _weather) { Listener = () => _player.WorldPosition, Underwater = () => _sky.Underwater });
        _farRain.Flared += _weathering.Strike; // ferne Gewitter grollen leise herüber
        AddChild(_nature = new NatureVoices(_audio, _client) { Listener = () => _player.WorldPosition, Outside = () => _hearing.Outside, Cover = () => _forestCover });
        AddChild(_waters = new WaterVoices(_client) { Listener = () => _player.WorldPosition });
        AddChild(_storm = new StormVoices(_audio, _client, _weather) { Listener = () => _player.WorldPosition, Underwater = () => _sky.Underwater });
        _ambient.Sources.Add(() => _storm.Pattering);
        _ambient.Sources.Add(() => _nature.Chirping);
        _ambient.Sources.Add(() => _waters.Sounding);
    }
}
