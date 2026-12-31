using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Server;

namespace Selfcraft.Game;

/// <summary>
/// Spielsitzung, Teil Pause: Wer allein in seiner eigenen Welt Esc drückt, hält sie an. Der Server entscheidet (<see cref="GameServer.Paused"/>); steht er,
/// steht auch das Bild: Tiere, Teilchen, Wasser und Klänge der Welt. Menüs, Karte und Musik gehen weiter, und umgestellte Einstellungen sieht man sofort.
/// </summary>
public partial class GameSession
{
    private const int LastFrames = 3; // so viele Bilder lang sagt die Steuerung dem Server noch, dass alles losgelassen ist

    private readonly List<Node> _held = [];
    private RealDelta _pauseClock;
    private int _calm;
    private bool _frozen, _leaveAnyway;

    /// <summary>Steht die Welt? (für den Probelauf)</summary>
    public bool Frozen => _frozen;

    /// <summary>Hält an oder lässt weiterlaufen und erledigt in der stehenden Welt, was trotzdem sein muss. Wahr: Der Rest dieses Bilds entfällt.</summary>
    private bool StandsStill(double delta)
    {
        double real = _pauseClock.Of(delta);
        if (_server is null) return false;
        bool wish = _pause.Visible && _loaded;
        _calm = wish ? _calm + 1 : 0;
        _server.WishPause(_calm > LastFrames);
        Freeze(wish && _server.Paused);
        if (!_frozen) return false;

        _client.Poll(HandleEvent); // Regeln, Land und wer die Verbindung verliert
        if (_disconnectReason is not null) return false;
        _renderer.Update(_player.WorldPosition);
        _far.Update(_player.WorldPosition, 0);
        StepMap(real);
        FollowOptions();
        _player.ShowOptions();
        WarmWindows();
        _sky.UpdateSky(_client.Calendar);
        _boardTimer -= real;
        if (_boardTimer <= 0)
        {
            _boardTimer = 0.5;
            UpdateBoard();
        }
        return true;
    }

    /// <summary>
    /// Der Baum steht, und mit <see cref="Engine.TimeScale"/> 0 auch die Zeit der Schattierer (Wasser, Regen, Laub, Feuer) und der Teilchen auf der Grafikkarte.
    /// </summary>
    private void Freeze(bool on)
    {
        if (_frozen == on) return;
        _frozen = on;
        if (on)
        {
            Node[] awake = [_pause, _lexicon, _mini, _map, _hud, _tunes];
            foreach (var child in GetChildren())
                if (child.ProcessMode == ProcessModeEnum.Inherit && !awake.Contains(child))
                {
                    child.ProcessMode = ProcessModeEnum.Pausable;
                    _held.Add(child);
                }
        }
        ProcessMode = on ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
        GetTree().Paused = on;
        Engine.TimeScale = on ? 0 : 1;
        if (on) return;
        foreach (var child in _held)
            if (IsInstanceValid(child) && child.ProcessMode == ProcessModeEnum.Pausable) child.ProcessMode = ProcessModeEnum.Inherit;
        _held.Clear();
    }

    // ---------------- Verlassen ----------------

    /// <summary>Speichert zuerst. Geht das nicht ganz, bleibt die Welt offen und das Menü sagt, warum; beim zweiten Mal geht es trotzdem hinaus.</summary>
    private void TryLeave()
    {
        if (MayLeave()) LeaveWorld(null);
    }

    /// <summary>Auch beim Schließen des Fensters: Falsch, solange etwas ungespeichert ist und der Spieler das noch nicht weiß.</summary>
    public bool MayLeave()
    {
        if (_leaveAnyway || _shutDown || _server?.SaveOrSayWhy(leaving: true) is not { } why) return true;
        _leaveAnyway = true;
        SetPaused(true);
        _pause.TellUnsaved(why);
        return false;
    }

    /// <summary>Was das Pausenmenü über den Spielstand zu melden hat; leer: nichts.</summary>
    private string SafetyWarning()
    {
        return _server is null ? "" : SafetyTexts.Of(_server.StorageNotes);
    }

    private string? NotesAfter() => _server is { StorageNotes: { Length: > 0 } notes } ? SafetyTexts.Of(notes) : null;
}
