using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Bedienung hörbar: Fenster auf und zu, Blättern, Gegenstände nehmen und hinlegen, Schnellleiste wechseln. Verglichen wird, was sich seit dem letzten Bild geändert hat.</summary>
public partial class GameSession
{
    private bool _bagWasOpen, _boardWasOpen, _paperWasOpen, _mapWasOpen, _pauseWasOpen, _hadLid;
    private string? _pageShown;
    private int _listShown, _heldSlot = -1;
    private ItemStack _onCursor;

    private readonly BodyNoise _ownBody = new(new System.Random());

    private void StepTouch(double delta)
    {
        if (_loaded && _client.Stats is { } stats && _ownBody.Step(delta, stats, EyeUnderwater()) is var (voice, gain, pitch)) _audio.PlayOwn(voice, gain, pitch);
        bool bag = _inventory.IsOpen, board = _work.IsOpen || _smith.IsOpen || _smithMenu.IsOpen || _core.IsOpen || _signWindow.IsOpen;
        // Gehört das Fenster zu einer Truhe oder einem Ofen, klingt der Deckel (vom Server), nicht die eigene Tasche
        bool lid = _client.Container is { } c && Sounds.Opens(c.Kind, _client.World.GetBlock(c.Pos));
        if (bag != _bagWasOpen && !lid && !_hadLid) Touch.Play(bag ? Sound.BagOpen : Sound.BagClose);
        if (bag != _bagWasOpen || !bag) (_onCursor, _listShown) = (bag ? _client.Cursor : ItemStack.Empty, _inventory.ListPage);
        else TouchItems();
        if (board != _boardWasOpen) Touch.Play(Sound.WoodTap, 1, board ? 1 : 0.88f);
        if (_pause.Visible != _pauseWasOpen) Touch.Play(Sound.WoodTap, 1, _pause.Visible ? 0.92f : 0.82f);
        if (_map.IsOpen != _mapWasOpen) Touch.Play(Sound.PageTurn, 1, _map.IsOpen ? 0.84f : 0.76f); // Leder ist steifer als Papier
        if (_lexicon.IsOpen != _paperWasOpen) Touch.Play(Sound.PageTurn, 1, _lexicon.IsOpen ? 0.95f : 0.82f);
        else if (_lexicon.IsOpen && _lexicon.PageId != _pageShown) Touch.Play(Sound.PageTurn);
        (_bagWasOpen, _boardWasOpen, _paperWasOpen, _mapWasOpen, _pauseWasOpen, _hadLid) = (bag, board, _lexicon.IsOpen, _map.IsOpen, _pause.Visible, lid && bag);
        _pageShown = _lexicon.PageId;

        // Schnellleiste: Was in die Hand kommt, streift kurz die Tasche
        int slot = _client.Inventory.Selected;
        if (_heldSlot >= 0 && slot != _heldSlot && !bag && _loaded && _client.Inventory[slot] is { IsEmpty: false } held)
            Touch.Play(HandlingNoise.Of(held.Id), 0.5f, HandlingNoise.Pitch(held, true));
        _heldSlot = slot;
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
