using System.Diagnostics;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Boote im Bildtakt: erst fahren, dann stellen; Kamera, eigener Körper und Mitspieler folgen danach im selben Bild.</summary>
public partial class GameSession
{
    private BoatSounds? _boatSounds;
    private WagonSounds? _wagonSounds;

    /// <summary>So lange haben Fahren, Stellen und Klang aller Boote bisher gedauert (Sekunden); für den Probelauf.</summary>
    public double BoatSeconds { get; private set; }

    private void ConnectBoats()
    {
        _others.SeatOf = _mirror.SeatOf = _entities.SeatOf;
        _player.SeatOf = _entities.SeatOf;
        _player.RideOf = _others.RideOf = _mirror.RideOf = _entities.RideOf; // Lore und Grubenlok
        _others.ChairOf = _mirror.ChairOf = id => _client.Seated.TryGetValue(id, out var chair) ? chair : null;
        _others.FloorOf = _mirror.FloorOf = _client.FloorSitters.Contains;
        _player.GripOf = _others.GripOf = _mirror.GripOf = _entities.GripOf; // die Hände am Pflug
        _player.PlowOnRay = _entities.PlowOnRay;
        _others.DeckOf = _client.OnElevator; // Aufzug
    }

    private void MoveBoats(double delta)
    {
        long begin = Stopwatch.GetTimestamp();
        _client.GlideElevators(delta); // Aufzug: erst fährt die Plattform, dann bewegt sich, wer darauf steht
        _player.BoardElevators();
        GlideSpans(delta); // Brücken und Seilbahn (content/Spans.cs)
        GlideTravel(delta); // Ballone (content/Travel.cs)
        _player.SteerBoat(delta);
        _player.SteerWagon(delta);
        _entities.ShowBoats(delta);
        (_boatSounds ??= new BoatSounds(_audio, _client)).Show(_player.WorldPosition, delta);
        (_wagonSounds ??= new WagonSounds(_audio, _client)).Show(_player.WorldPosition, delta);
        BoatSeconds += Stopwatch.GetElapsedTime(begin).TotalSeconds;
    }
}
