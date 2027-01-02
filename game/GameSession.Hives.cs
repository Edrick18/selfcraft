using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Bienenhaltung im Spiel: Bienen vor den Stöcken, drehende Honigschleuder, ihr Summen.</summary>
public partial class GameSession
{
    private HiveRenderer _hives = null!;

    /// <summary>Stößel der Butterfässer.</summary>
    public ChurnRenderer Churns { get; private set; } = null!;

    /// <summary>Seil und Mähmaschine der Feldwinden.</summary>
    public FieldWinchRenderer Winches { get; private set; } = null!;

    /// <summary>Plattformen der Aufzüge.</summary>
    public ElevatorRenderer Elevators { get; private set; } = null!;

    /// <summary>Für den Probelauf.</summary>
    public HiveRenderer Hives => _hives;

    private void ConnectHives()
    {
        AddChild(_hives = new HiveRenderer(_client, _renderer, _rotors));
        AddChild(Churns = new ChurnRenderer(_client, _renderer, _rotors));
        AddChild(Winches = new FieldWinchRenderer(_client, _renderer, _rotors));
        _rotors.Cranked = (pos, _) => FieldMachines.Thresher(_client.Displays.GetValueOrDefault(pos)).Cranked;
        AddChild(Elevators = new ElevatorRenderer(_client, _renderer));
        _ambient.Sources.Add(() => Elevators.Running);
        ConnectSpans(); // content/Spans.cs
        ConnectTravel(); // content/Travel.cs
        Churns.Struck += pos => _audio.Play(Selfcraft.Core.Audio.Sound.ChurnStroke, pos.Center);
        _ambient.Sources.Add(() => _hives.Humming);
        _ambient.Sources.Add(() => _entities.BeeHum); // Bienenvolk aus der Bienengranate (Content/Thrown)
    }

    private (BlockPos At, ushort Id, ulong Until, bool Visited) _pollinated;

    /// <summary>Kommen Bienen zu dieser Pflanze? Gezählt wird nur einmal je Sekunde, solange man sie ansieht.</summary>
    private bool IsPollinated(BlockPos at, ushort id)
    {
        if (!Pollination.Takes(id)) return false;
        ulong now = Time.GetTicksMsec();
        if (_pollinated.At != at || _pollinated.Id != id || now >= _pollinated.Until)
            _pollinated = (at, id, now + 1000, Pollination.Visited((x, y, z) => _client.World.GetBlock(x, y, z), at));
        return _pollinated.Visited;
    }

    private void StepHives()
    {
        _hives.Daylight = _sky.Daylight;
        _hives.Wet = _weather.Precipitation > 0.05f;
    }
}
