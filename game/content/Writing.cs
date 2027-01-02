using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

// Die Spielseite des Schreibens (Paket Writing): das Buchfenster, die Beschriftung des Wegweisers, seine Schrift in der Welt und die rechte Taste.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private BookWindow? _bookWindow;
        private SignpostWindow? _signpostWindow;
        private SignpostLabels? _signpostLabels;

        /// <summary>Für den Probelauf.</summary>
        public BookWindow? BookWindow => _bookWindow;
        public SignpostWindow? SignpostWindow => _signpostWindow;
        public SignpostLabels? SignpostView => _signpostLabels;

        private bool WritingOpen => _bookWindow?.IsOpen == true || _signpostWindow?.IsOpen == true || StudioOpen || _petName?.IsOpen == true; // Writing.Studio.cs

        private bool WritingCovered
        {
            set
            {
                if (_bookWindow is not null) _bookWindow.Covered = value;
                if (_signpostWindow is not null) _signpostWindow.Covered = value;
                _pictureWindow.Covered = _albumWindow.Covered = _woodcutWindow.Covered = _finder.Covered = _kilnWindow.Covered = _mosaicWindow.Covered = _musicWindow.Covered = _boardWindow.Covered = _scoreWindow.Covered = value;
                if (_petName is not null) _petName.Covered = value; // Animals.Pets.cs
            }
        }

        private void CloseWriting()
        {
            _bookWindow?.Close();
            _signpostWindow?.Close();
            CloseStudio();
            _petName?.Close();
        }

        /// <summary>Darf jetzt ein Schreibfenster aufgehen (nichts anderes ist offen)?</summary>
        private bool WritingBlocked => _hud.DeathVisible || _pause.Visible || _inventory.IsOpen || _lexicon.IsOpen || _map.IsOpen || _core.IsOpen || _signWindow.IsOpen || TradeOpen;

        partial void WritingNews(ContentMsg msg)
        {
            switch (msg)
            {
                case SignpostMsg sign:
                    if (_signpostLabels is null) AddChild(_signpostLabels = new SignpostLabels(_client, _renderer, () => _sky.Daylight));
                    else _signpostLabels.Refresh(sign.Pos);
                    break;
                case BookViewMsg view:
                    if (WritingBlocked) return;
                    if (_bookWindow is null)
                    {
                        AddChild(_bookWindow = new BookWindow(_client));
                        _bookWindow.Saved += m => _client.SendContent(m);
                        _bookWindow.Copied += m => _client.SendContent(m);
                        _bookWindow.Turned += () => Touch.Play(Sound.PageTurn);
                        _bookWindow.Closed += () => MouseCapture.Capture();
                    }
                    _bookWindow.Open(view);
                    Touch.Play(Sound.PageTurn, 1, 0.9f);
                    MouseCapture.Release();
                    break;
                case SignpostEditMsg edit:
                    if (WritingBlocked) return;
                    if (_signpostWindow is null)
                    {
                        AddChild(_signpostWindow = new SignpostWindow(_client));
                        _signpostWindow.Written += m => _client.SendContent(m);
                        _signpostWindow.Closed += () => MouseCapture.Capture();
                    }
                    _signpostWindow.Open(edit.Pos, edit.Texts);
                    MouseCapture.Release();
                    break;
            }
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        partial void WritingClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (done || creature is not null) return;
            if (StudioClick(held, hit)) // Kamera, Druck, Bilder (Writing.Studio.cs)
            {
                done = true;
                return;
            }
            if (held.IsEmpty) return;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (hit is { } aimed && sneak && WritingIds.IsSignpost(_client.World.GetBlock(aimed.Block)) && WritingIds.IsPigment(held.Id))
            {
                _client.UseBlock(aimed.Block, sneak: true);
                _placeTimer = 1e9; // einmal je Druck
                done = true;
                return;
            }
            if (sneak || !WritingIds.IsWritable(held.Id)) return;
            // Truhen, Regale und dergleichen kommen vor dem Lesen, wie in Vintage Story
            if (hit is { } block && BlockRegistry.Get(_client.World.GetBlock(block.Block)).Interactable) return;
            if (held.Extra == 0 && _client.OffHand.Id != WritingIds.InkAndQuill) return; // leer und nichts zum Schreiben: nichts zu öffnen
            _client.SendContent(new BookOpenMsg(held.Id));
            _placeTimer = 1e9;
            done = true;
        }
    }
}
