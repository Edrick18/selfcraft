using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;

namespace Selfcraft.Game.Player;

/// <summary>„Schleichen per Antippen“ (<see cref="ComfortOptions.SneakToggle"/>): einmal tippen schaltet um, Rennen hebt es auf.</summary>
public partial class PlayerController
{
    private bool _sneakDown;

    /// <summary>Schleicht man, ohne die Taste zu halten? null: Es gilt die gehaltene Taste.</summary>
    public bool? SneakOn => KeyMap.SneakLatch;

    /// <summary>Vor der Bewegung. Nur zu Fuß: Beim Schwimmen, Fliegen, im Sitz und im Schlaf heißt dieselbe Taste tauchen, sinken, aussteigen und aufwachen.</summary>
    private void StepSneak(bool active)
    {
        KeyMap.SneakLatch = null; // ab hier fragt Held nach der Taste selbst
        bool down = KeyMap.Held(GameAction.Sneak);
        if (!GameSettings.Options.On(ComfortOptions.SneakToggle) || _client.IsDead || _client.Spectator || _client.Sleeping is not null || _carried || _body.InWater || _client.OnFloor || _body.Fly != FlyMode.Off)
        {
            (_sneakDown, _sneaks) = (down, false);
            return;
        }
        if (active)
        {
            if (down && !_sneakDown) _sneaks = !_sneaks;
            if (_sneaks && KeyMap.Held(GameAction.Sprint) && !down && (KeyMap.Held(GameAction.Forward) || KeyMap.Held(GameAction.Left) || KeyMap.Held(GameAction.Right))) _sneaks = false;
        }
        _sneakDown = down;
        KeyMap.SneakLatch = _sneaks;
    }

    private bool _sneaks;
}
