using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Kreativmodus wie in Vintage Story: zweimal Springen schaltet das Fliegen an und aus, F3 wechselt die Flugart, F1 und F2 machen langsamer
/// und schneller (mit Umschalt in kleinen Schritten), und gehaltener Linksklick baut Block um Block sofort ab. Wer zuschaut, fliegt immer, F3
/// wechselt zwischen durch Blöcke und gegen Blöcke, und er fasst nichts an.
/// </summary>
public sealed partial class PlayerController
{
    /// <summary>Zweimal Springen so schnell hintereinander schaltet das Fliegen um (Sekunden).</summary>
    private const double DoubleTap = 0.3;

    /// <summary>Abbauen mit gehaltener Taste im Kreativmodus: so oft (Sekunden).</summary>
    private const double CreativeDigRepeat = 0.2;

    private double _jumpTapped = double.NegativeInfinity;
    private double _creativeDig;

    /// <summary>Eine kurze Zeile für den Chat (Flugart).</summary>
    public event Action<string>? Noted;

    /// <summary>Rechtsklick auf einen Spiegel (Paket House).</summary>
    public event Action? LookedInMirror;

    /// <summary>Für Probelauf und Tests: wie man gerade fliegt.</summary>
    public FlyMode Flight => _body.Fly;

    /// <summary>Was der Körper vor den Schritten braucht: im Boot, im Sattel und auf dem Stuhl fliegt man nicht.</summary>
    private void PrepareFlight(bool carried)
    {
        _body.Boost = _client.Mode == GameMode.Survival ? 1 : _client.FlySpeed;
        var fly = carried || _client.Sleeping is not null ? FlyMode.Off : _client.Fly;
        if (_body.Fly == FlyMode.NoClip && fly != FlyMode.NoClip) _body.Unstick(_client.World); // nicht im Stein stecken bleiben
        _body.Fly = fly;
    }

    /// <summary>Die Tasten des Kreativmodus. Wahr: erledigt.</summary>
    private bool ModeKey(InputEvent e)
    {
        if (_client.Mode == GameMode.Survival) return false;
        if (KeyMap.Pressed(GameAction.FlyMode, e)) CycleFlight();
        else if (KeyMap.Pressed(GameAction.FlySlower, e)) Faster(-1);
        else if (KeyMap.Pressed(GameAction.FlyFaster, e)) Faster(1);
        else if (KeyMap.Pressed(GameAction.FlySlowerFine, e)) Faster(-0.1f);
        else if (KeyMap.Pressed(GameAction.FlyFasterFine, e)) Faster(0.1f);
        else if (_client.Creative && KeyMap.Pressed(GameAction.Jump, e))
        {
            double now = Time.GetTicksMsec() / 1000.0;
            if (now - _jumpTapped > DoubleTap) _jumpTapped = now;
            else
            {
                _jumpTapped = double.NegativeInfinity;
                _client.SetFly(_client.Fly == FlyMode.Off ? FlyMode.Fly : FlyMode.Off, _client.FlySpeed);
            }
            return false; // gesprungen wird trotzdem
        }
        else return false;
        return true;
    }

    /// <summary>Die Tasten eines Zuschauers: umsehen, Abstand der Außenansicht und eine Marke auf der Karte.</summary>
    private void LookOnly(InputEvent e)
    {
        if (KeyMap.Pressed(GameAction.Mark, e)) _client.QuickMark(AimEye, AimLook);
        else if (KeyMap.Pressed(GameAction.Camera, e)) CycleView();
        else if (KeyMap.Pressed(GameAction.ZoomIn, e)) ZoomView(1);
        else if (KeyMap.Pressed(GameAction.ZoomOut, e)) ZoomView(-1);
    }

    private void CycleFlight()
    {
        var next = _client.Spectator ? (_client.Fly == FlyMode.NoClip ? FlyMode.Fly : FlyMode.NoClip) : Flying.Next(_client.Fly);
        _client.SetFly(next, _client.FlySpeed);
        Noted?.Invoke(next switch { FlyMode.Fly => "Flugmodus an.", FlyMode.NoClip => "Flugmodus an, durch Blöcke.", _ => "Flugmodus aus." });
    }

    /// <summary>Ein Schritt schneller oder langsamer. Aus 0,1 wird mit ganzen Schritten zuerst 1, nicht 1,1.</summary>
    private void Faster(float step)
    {
        float speed = _client.FlySpeed + step;
        if (MathF.Abs(step) >= 1 && _client.FlySpeed < 1 && step > 0) speed = 1;
        _client.SetFly(_client.Fly, speed);
    }

    /// <summary>Im Kreativmodus ist ein Block mit einem Schlag weg; gehalten geht es in ruhigem Takt weiter.</summary>
    private void DigAtOnce(BlockPos at, BlockDef def, double delta)
    {
        _breaking = null;
        if (TargetCreature is not null || !def.Breakable) return;
        _creativeDig -= delta;
        if (_creativeDig > 0) return;
        _creativeDig = CreativeDigRepeat;
        _client.RequestBreak(at);
    }
}
