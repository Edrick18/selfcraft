using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Fallender Sand und Kies in der Sitzung: Bild, Staub und was man sieht, wenn man darin steckt. Die Klänge schickt der Server.</summary>
public partial class GameSession
{
    private FallingRenderer _falling = null!;

    /// <summary>Für den Probelauf.</summary>
    public FallingRenderer FallingView => _falling;

    private void ConnectFalling()
    {
        AddChild(_falling = new FallingRenderer(_client, _renderer));
        _falling.Loosened += (at, id, light) => _particles.OnSandLoosened(at, id, light, _player.WorldPosition);
        _falling.Landed += (at, id, light) => _particles.OnSandLanded(at, id, light, _player.WorldPosition);
    }

    /// <summary>Gleich nach den neuen Netzen: Beides muss im selben Bild wechseln.</summary>
    private void StepFalling(double delta)
    {
        _falling.Step();
        var eye = _player.Body.Eye;
        ushort around = _client.World.GetBlock(eye.ToBlockPos());
        if (!Falling.IsLoose(around)) around = _falling.Covering(eye);
        Color? color = null;
        if (_loaded && around != BlockIds.Air && ParticleSim.BlockColors(around) is { Count: > 0 } colors)
            color = new Color(colors.Sum(c => c.R) / 255f / colors.Count, colors.Sum(c => c.G) / 255f / colors.Count, colors.Sum(c => c.B) / 255f / colors.Count);
        _hud.SetBuried(color, delta);
    }
}
