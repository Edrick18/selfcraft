using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Net;
using Selfcraft.Game.Pad;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Gamepad in einer laufenden Welt: das Fenster „Aktionen“ und wann es rüttelt. Alles andere macht <see cref="PadDriver"/>.</summary>
public partial class GameSession
{
    private PadActionMenu _padActions = null!;

    public PadActionMenu PadActions => _padActions;

    private void ConnectPad()
    {
        AddChild(_padActions = new PadActionMenu());
        _padActions.Closed += () => { if (!WindowOpen) MouseCapture.Capture(); };
        _padActions.Chosen += PadDriver.Do;
        _padActions.MacroChosen += RunMacro;
    }

    /// <summary>„View“ lange gehalten.</summary>
    public void OpenPadActions()
    {
        if (!_loaded || WindowOpen || _hud.ChatOpen) return;
        _padActions.Open(_player.InBoat ? BindWhere.Boat : _client.Riding is not null ? BindWhere.Wagon : BindWhere.Foot);
        MouseCapture.Release();
    }

    private void ShakePad(ClientEvent e)
    {
        switch (e)
        {
            case ClientEvent.Hurt h:
                float hard = System.Math.Clamp(h.Amount / 6, 0.25f, 1);
                PadRumble.Shake(0.5f * hard, hard, 0.12f + 0.2f * hard);
                break;
            case ClientEvent.Died:
                PadRumble.Shake(0.8f, 1, 0.7f);
                break;
            case ClientEvent.Knockback:
                PadRumble.Shake(0.4f, 0.7f, 0.2f);
                break;
            case ClientEvent.GunFired shot when shot.Shot.Player == _client.PlayerId:
                PadRumble.Shake(0.5f, 0.8f, 0.12f);
                break;
            case ClientEvent.FishingChanged fishing when fishing.Now.PlayerId == _client.PlayerId && fishing.Now.Phase != fishing.Before:
                if (fishing.Now.Phase == FishingPhase.Nibble) PadRumble.Shake(0.25f, 0, 0.1f);
                else if (fishing.Now.Phase == FishingPhase.Bite) PadRumble.Shake(0.7f, 0.6f, 0.35f);
                break;
            case ClientEvent.SoundPlayed { Sound: Sound.HulkQuake } quake when (quake.Position - _player.WorldPosition).Length < 24:
                PadRumble.Shake(0.3f, 0.6f, 0.3f);
                break;
        }
    }
}
