using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Handbohrer: Rechte Maustaste halten dreht den Griff, ein kurzer Klick zeigt den Kern; mit Bohrkopf oder Verlängerungsstange in der Hand
/// wird eingesetzt. Ist noch kein Kern da, dreht es sich sofort. Ob es weitergeht, entscheidet der Server.
/// </summary>
public partial class PlayerController
{
    /// <summary>So kurz (Sekunden) ist ein Klick, der den Kern zeigt.</summary>
    private const double DrillClick = 0.22;

    private BlockPos? _drillPressed;
    private double _drillHeld, _drillTimer;

    /// <summary>Handbohrer (unterer Block), an dem der Spieler gerade dreht.</summary>
    public BlockPos? DrillingAt { get; private set; }

    /// <summary>Kurz angeklickt: den Kern in der Kiste zeigen.</summary>
    public event Action<BlockPos>? CoreWanted;

    private bool AimingAtDrill(out BlockPos foot)
    {
        foot = default;
        if (TargetCreature is not null || Target is not { } hit || _client.World.GetBlock(hit.Block) is var id && !Prospecting.IsDrill(id)) return false;
        foot = Prospecting.DrillFoot(hit.Block, id);
        return true;
    }

    /// <summary>Rechte Taste gedrückt; false, wenn der Blick auf keinem Bohrer liegt oder mit Umschalt daran gebaut wird.</summary>
    private bool PressDrill(ushort held)
    {
        if (KeyMap.Held(GameAction.Sneak) || !AimingAtDrill(out var foot)) return false;
        if (Prospecting.BitOf(held) is not null || held == ItemIds.DrillRod) _client.UseBlock(Target!.Value.Block);
        else (_drillPressed, _drillHeld) = (foot, 0);
        return true;
    }

    private void HandleDrill(double delta)
    {
        if (_drillPressed is not { } foot) return;
        bool down = KeyMap.Held(GameAction.Use), core = _client.CoreAt(foot) is not null;
        if (!down)
        {
            bool click = _drillHeld < DrillClick && DrillingAt is null && core;
            StopDrill();
            _drillPressed = null;
            if (click) CoreWanted?.Invoke(foot);
            return;
        }
        if (!AimingAtDrill(out var aim) || aim != foot)
        {
            StopDrill(); // schaut er wieder hin, geht es weiter
            _drillHeld = DrillClick;
            return;
        }
        _drillHeld += delta;
        bool start = DrillingAt is null;
        if (start)
        {
            if (_drillHeld < DrillClick && core) return;
            DrillingAt = foot;
            _drillTimer = 0;
        }
        _drillTimer -= delta;
        if (_drillTimer > 0) return;
        _drillTimer = PowerNet.HandPingSeconds;
        _client.TurnDrill(foot, true, start);
    }

    /// <summary>Loslassen; auch wenn ein Fenster aufgeht oder der Spieler stirbt.</summary>
    public void StopDrill()
    {
        if (DrillingAt is { } foot) _client.TurnDrill(foot, false, false);
        DrillingAt = null;
    }
}
