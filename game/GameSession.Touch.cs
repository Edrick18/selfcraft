using System;
using System.Collections.Generic;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Bedienung hörbar: Fenster auf und zu, Blättern, Gegenstände nehmen und hinlegen, Schnellleiste wechseln. Verglichen wird, was sich seit dem letzten Bild geändert hat.</summary>
public partial class GameSession
{
    private bool _bagWasOpen, _windowsWereOpen, _boardWasOpen, _paperWasOpen, _mapWasOpen, _pauseWasOpen, _hadLid;
    private string? _pageShown;
    private int _listShown, _heldSlot = -1;
    private ushort _heldItem;
    private float _cry; // so laut schreit der Spieler in diesem Bild auf
    private ItemStack _onCursor;

    private readonly BodyNoise _ownBody = new(new System.Random());

    private void StepTouch(double delta)
    {
        if (_loaded && _client.Stats is { } stats && _ownBody.Step(delta, stats, EyeUnderwater()) is var (voice, gain, pitch)) _audio.PlayOwn(voice, gain, pitch);
        // die Tasche klingt beim großen Fenster; was man anfasst, auch im Charakterfenster
        bool bag = _inventory.MainOpen, open = _inventory.IsOpen, board = _work.IsOpen || _smith.IsOpen || _workModes.IsOpen || _core.IsOpen || _signWindow.IsOpen || TradeOpen || _signpostWindow?.IsOpen == true;
        // Gehört das Fenster zu einer Truhe oder einem Ofen, klingt der Deckel (vom Server), nicht die eigene Tasche
        bool lid = _client.Container is { } c && Sounds.Opens(c.Kind, _client.World.GetBlock(c.Pos));
        if (bag != _bagWasOpen && !lid && !_hadLid) Touch.Play(bag ? Sound.BagOpen : Sound.BagClose);
        if (open != _windowsWereOpen || !open) (_onCursor, _listShown) = (open ? _client.Cursor : ItemStack.Empty, _inventory.ListPage);
        else TouchItems();
        if (board != _boardWasOpen) Touch.Play(Sound.WoodTap, 1, board ? 1 : 0.88f);
        if (_pause.Visible != _pauseWasOpen) Touch.Play(Sound.WoodTap, 1, _pause.Visible ? 0.92f : 0.82f);
        if (_map.IsOpen != _mapWasOpen) Touch.Play(Sound.PageTurn, 1, _map.IsOpen ? 0.84f : 0.76f); // Leder ist steifer als Papier
        if (_lexicon.IsOpen != _paperWasOpen) Touch.Play(Sound.PageTurn, 1, _lexicon.IsOpen ? 0.95f : 0.82f);
        else if (_lexicon.IsOpen && _lexicon.PageId != _pageShown) Touch.Play(Sound.PageTurn);
        (_bagWasOpen, _boardWasOpen, _paperWasOpen, _mapWasOpen, _pauseWasOpen, _hadLid) = (bag, board, _lexicon.IsOpen, _map.IsOpen, _pause.Visible, lid && bag);
        _windowsWereOpen = open;
        _pageShown = _lexicon.PageId;

        // Schnellleiste: Was in die Hand kommt, streift kurz die Tasche
        int slot = _client.Inventory.Selected;
        var held = _client.Inventory[slot];
        if (_heldSlot >= 0 && slot != _heldSlot && !open && _loaded && Sounds.Grabbed(_heldItem, held) is { Sound: not Sound.None } grab)
        {
            if (grab.Sound is Sound.TorchTake or Sound.TorchAway) _audio.PlayOwn(grab.Sound, grab.Gain, grab.Pitch);
            else Touch.Play(grab.Sound, grab.Gain, grab.Pitch);
        }
        (_heldSlot, _heldItem) = (slot, held.Id);
        // Die brennende Fackel in einer der beiden Hände rauscht leise neben dem Ohr
        _audio.SetBed(Sound.LoopTorch, _loaded && !_client.IsDead && (Sounds.Burns(held.Id) || Sounds.Burns(_client.OffHand.Id)) && !EyeUnderwater() ? 1 : 0);
    }

    /// <summary>Töpfe, die gerade kochen: Der Server zeigt sie mit einer Eins in <see cref="ItemStack.Extra"/>.</summary>
    private IEnumerable<(Sound, Vec3d, float)> BoilingPots()
    {
        foreach (var (pos, shown) in _client.Displays)
            if (shown.Length is 1 or Stoves.DisplayLength && Array.Exists(shown, x => Core.Content.Cookware.IsPot(x.Id) && x.Extra == 1)) yield return (Sound.LoopPot, pos.Center + new Vec3d(0, 0.5, 0), 1);
    }

    /// <summary>Was an den Mauszeiger kommt, klingt; was davon weggeht, auch. Umschalt-Klicks meldet das Fenster, sobald der Server das Feld geleert hat.</summary>
    private void TouchItems()
    {
        var now = _client.Cursor;
        if (now.Id != _onCursor.Id || now.Count != _onCursor.Count)
        {
            bool taken = !now.IsEmpty && (_onCursor.IsEmpty || now.Id == _onCursor.Id && now.Count > _onCursor.Count);
            var moved = taken ? now : _onCursor;
            Touch.Play(HandlingNoise.Of(moved.Id), taken ? 0.85f : 1, HandlingNoise.Pitch(moved, taken));
            _onCursor = now;
        }
        if (_inventory.TakeQuickMoved() is { IsEmpty: false } quick) Touch.Play(HandlingNoise.Of(quick.Id), 1, HandlingNoise.Pitch(quick, false));
        if (_inventory.ListPage != _listShown)
        {
            _listShown = _inventory.ListPage;
            Touch.Play(Sound.PageTurn, 0.7f, 1.12f);
        }
    }
}
