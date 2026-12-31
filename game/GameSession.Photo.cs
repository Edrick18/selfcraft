using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Time;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Fotomodus: Die Kamera löst sich vom Körper, der so lange stehen bleibt; die Welt läuft weiter. Wer dabei verletzt wird oder stirbt, ist sofort wieder bei sich.
/// </summary>
public partial class GameSession
{
    private PhotoScreen _photo = null!;
    private float _photoHealth;

    public PhotoScreen PhotoScreen => _photo;

    /// <summary>Allein: die eigene Welt, und niemand sonst ist da.</summary>
    private bool AloneHere => _server is not null && _others.Count == 0;

    private void ConnectPhoto()
    {
        AddChild(_photo = new PhotoScreen());
        _photo.CloseRequested += EndPhoto;
        _photo.Turned += by => _player.TurnPhoto(by);
        _photo.TurnedByPad += by => _player.TurnPhotoByPad(by);
        _pause.PhotoRequested += () =>
        {
            SetPaused(false);
            StartPhoto();
        };
    }

    private bool MayPhoto => _loaded && !_client.IsDead && _client.Sleeping is null && !_hud.DeathVisible;

    public void StartPhoto()
    {
        if (_photo.IsOpen || !MayPhoto) return;
        _photoHealth = _client.Stats?.Health ?? 0;
        _player.StartPhoto(AloneHere);
        _photo.Open(_player.PhotoFov, AloneHere);
        MouseCapture.Release();
    }

    public void EndPhoto()
    {
        if (!_photo.IsOpen) return;
        _photo.Close();
        _player.EndPhoto();
        _sky.Photo = null;
        RecaptureAfterWindows();
    }

    /// <summary>Die Zeit, zu der Himmel und Licht gemalt werden; nur im Fotomodus eine andere als die der Welt.</summary>
    private GameCalendar ShownCalendar
    {
        get
        {
            var real = _client.Calendar;
            if (!_photo.IsOpen || _photo.Hour is not { } hour) return real;
            return new GameCalendar(real.DayLengthMinutes, real.DaysPerMonth) { TotalDays = real.Day + hour / 24, Seasons = real.Seasons, HeldMonth = real.HeldMonth };
        }
    }

    /// <summary>Vor dem Himmel im Bild.</summary>
    private void StepPhoto(double delta)
    {
        if (!_photo.IsOpen) return;
        float health = _client.Stats?.Health ?? 0;
        if (!MayPhoto || health < _photoHealth - 0.05f)
        {
            EndPhoto();
            return;
        }
        _photoHealth = health;
        bool alone = AloneHere;
        _photo.SetAlone(alone);
        var (push, lift) = _photo.PadPush;
        _player.MovePhoto(KeyMap.Axis(GameAction.Forward, GameAction.Back) + push.Y, KeyMap.Axis(GameAction.Right, GameAction.Left) + push.X, KeyMap.Axis(GameAction.Jump, GameAction.Sneak) + lift, delta, alone);
        _player.SetPhotoLens(_photo.Fov, _photo.Blur, _photo.SharpAt);
        _sky.Photo = _photo.Look;
    }

    private bool PhotoMouse(InputEvent e) => _photo.IsOpen && _photo.TakesMouse(e);

    /// <summary>Ein Druck im Fotomodus; außerhalb davon die Taste, die ihn öffnet.</summary>
    private bool PhotoKey(InputEvent e)
    {
        if (!_photo.IsOpen) return false;
        if (e is InputEventKey { PhysicalKeycode: Key.Escape } || KeyMap.Pressed(GameAction.PhotoMode, e)) EndPhoto();
        else if (KeyMap.Pressed(GameAction.HideUi, e)) _photo.Hidden = !_photo.Hidden;
        return true;
    }
}
