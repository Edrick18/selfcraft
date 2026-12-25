using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Kühlen ohne Strom im Spiel: Eistruhen und Eisschränke mit Deckel und Türen.</summary>
public partial class GameSession
{
    private IceboxRenderer _iceboxes = null!;

    /// <summary>Für den Probelauf: der Zeichner der Eistruhen und Eisschränke.</summary>
    public IceboxRenderer IceboxView => _iceboxes;

    private void ConnectIcebox() => AddChild(_iceboxes = new IceboxRenderer(_client, _renderer));
}
