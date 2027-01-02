using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

// Die Spielseite von Kamera und Druck (Paket Writing): Sucher, Fenster, Karte zeichnen, die rechte Taste, Zeilen und Hinweise.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private FinderScreen _finder = null!;
        private PictureWindow _pictureWindow = null!;
        private AlbumWindow _albumWindow = null!;
        private WoodcutWindow _woodcutWindow = null!;
        private BlockPos _finderAt;
        private float _finderHealth;
        private bool _shooting, _drawingMap;

        /// <summary>Für den Probelauf.</summary>
        public FinderScreen Finder => _finder;
        public PictureWindow PictureWindow => _pictureWindow;
        public AlbumWindow AlbumWindow => _albumWindow;
        public WoodcutWindow WoodcutWindow => _woodcutWindow;
        public StudioRenderer Studio { get; private set; } = null!;

        private bool StudioOpen => _pictureWindow.IsOpen || _albumWindow.IsOpen || _woodcutWindow.IsOpen || _kilnWindow.IsOpen || _mosaicWindow.IsOpen || _musicWindow.IsOpen || _noteBar.IsOpen || _boardWindow.IsOpen || _scoreWindow.IsOpen;

        private void ConnectStudio()
        {
            var pictures = new PictureTextures(_client.Pictures);
            AddChild(Studio = new StudioRenderer(_client, _renderer, _rotors, pictures));
            Studio.Beat += (at, sound, gain, pitch) => _audio.Play(sound, at, gain, pitch);
            ArmorUi.Pictures = _client.Pictures.Heads;

            AddChild(_finder = new FinderScreen());
            _finder.CloseRequested += EndFinder;
            _finder.Turned += by => _player.TurnFinder(by);
            _finder.TurnedByPad += by => _player.TurnFinder(by, pad: true);
            _finder.Zoomed += by => _player.ZoomFinder(by);
            _finder.Shot += Shoot;
            _client.Pictures.Answered += ok =>
            {
                if (ok && _finder.IsOpen && _finder.OnTripod) EndFinder(); // die Platte ist belichtet
            };

            AddChild(_pictureWindow = new PictureWindow(_client, pictures));
            _pictureWindow.Entitled += m => _client.SendContent(m);
            AddChild(_albumWindow = new AlbumWindow(_client, pictures));
            _albumWindow.Done += m => _client.SendContent(m);
            _albumWindow.Turned += () => Touch.Play(Sound.PageTurn);
            _client.Pictures.AlbumChanged += () => _albumWindow.Show(_client.Pictures.Album);
            AddChild(_woodcutWindow = new WoodcutWindow(_client, _client.Pictures));
            _woodcutWindow.Finished += m => _client.SendContent(m);
            _woodcutWindow.Scratched += () => Touch.Play(Sound.Carve, 0.6f);
            foreach (var window in (StudioWindow[])[_pictureWindow, _albumWindow, _woodcutWindow]) window.Closed += RecaptureAfterWindows;

            _player.FinderWanted += StartFinder;
            _player.PictureWanted += (item, held) => OpenStudio(() =>
            {
                _pictureWindow.Open(item, held);
                Touch.Play(Sound.PageTurn, 0.8f, 1.1f);
            });
            _player.AlbumWanted += () => OpenStudio(() =>
            {
                _albumWindow.Open();
                _client.SendContent(new AlbumDoMsg(AlbumDeed.Open, 0));
                Touch.Play(Sound.PageTurn, 1, 0.9f);
            });
            _player.WoodcutWanted += () => OpenStudio(_woodcutWindow.Open);
            _map.DrawRequested += DrawMap;
        }

        private void OpenStudio(Action open)
        {
            if (WritingBlocked || _finder.IsOpen) return;
            open();
            MouseCapture.Release();
        }

        private void CloseStudio()
        {
            EndFinder();
            _pictureWindow.Close();
            _albumWindow.Close();
            _woodcutWindow.Close();
            _kilnWindow.Close(); // Paket Kiln
            _mosaicWindow.Close(); // Paket Hearth
            _musicWindow.Close(); // Paket Music
            _noteBar.Close();
            _boardWindow.Close(); // Paket Games
            _scoreWindow.Close();
        }

        // ---------------- Sucher ----------------

        /// <param name="tripod">Die Kamera auf dem Stativ, oder null: die in der Hand.</param>
        public void StartFinder(BlockPos? tripod)
        {
            if (_finder.IsOpen || _photo.IsOpen || WritingBlocked || !MayPhoto) return;
            (_finderAt, _finderHealth) = (tripod ?? default, _client.Stats?.Health ?? 0);
            _player.StartFinder(tripod is { } at ? (at, StudioIds.Facing(_client.World.GetBlock(at))) : null);
            _finder.Open(tripod is not null);
            MouseCapture.Capture();
        }

        public void EndFinder()
        {
            if (!_finder.IsOpen) return;
            _finder.Close();
            _player.EndFinder();
            RecaptureAfterWindows();
        }

        private async void Shoot()
        {
            if (!_finder.IsOpen || _shooting || _client.Pictures.Busy) return;
            if (!_finder.OnTripod && _client.Inventory.SelectedStack.Extra == 0)
            {
                _client.Pictures.Reload();
                return;
            }
            _shooting = true;
            try
            {
                var (use, at) = (_finder.OnTripod ? PictureUse.Plate : PictureUse.Instant, _finderAt);
                if (await _player.TakePicture() is not { } rgb || !_finder.IsOpen) return;
                if (_client.Pictures.Expose(use, at, rgb)) _finder.Wink();
            }
            finally
            {
                _shooting = false;
            }
        }

        private void StepStudio(double delta)
        {
            _client.Pictures.Update(delta);
            if (!_finder.IsOpen) return;
            float health = _client.Stats?.Health ?? 0;
            bool there = _finder.OnTripod
                ? StudioIds.IsWorks(_client.World.GetBlock(_finderAt), StudioPart.PlateCamera) && StudioWorks.View(_client.Displays.GetValueOrDefault(_finderAt)).Work.Id == StudioIds.Plate
                : _client.Inventory.SelectedStack.Id == StudioIds.InstantCamera;
            if (!there || !MayPhoto || health < _finderHealth - 0.05f)
            {
                EndFinder();
                return;
            }
            _finderHealth = health;
            _player.FinderShare = _finder.Frame.Size.Y / Math.Max(1, _finder.GetViewport().GetVisibleRect().Size.Y);
            int left = _client.Inventory.SelectedStack.Extra;
            _finder.Say(_finder.OnTripod ? Lang.Say("Eine Platte") : left > 0 ? Lang.Say($"Noch {left} Bilder") : Lang.Say("Kein Film: Auslösen legt neuen ein."));
        }

        private bool FinderMouse(InputEvent e) => _finder.TakesMouse(e);

        /// <summary>Im Sucher gehört jede Taste ihm; Escape und Benutzen gehen zurück.</summary>
        private bool FinderKey(InputEvent e)
        {
            if (!_finder.IsOpen) return false;
            if (_finder.JustOpened) return true; // der Druck, der ihn öffnete, schließt ihn nicht gleich wieder
            if (e is InputEventKey { PhysicalKeycode: Key.Escape } || KeyMap.Pressed(GameAction.Use, e)) EndFinder();
            else if (KeyMap.Pressed(GameAction.Attack, e)) Shoot();
            return true;
        }

        // ---------------- Landkarte ----------------

        /// <summary>Der Ausschnitt der großen Karte, mit Tinte auf ein leeres Pergament.</summary>
        private async void DrawMap()
        {
            if (_drawingMap || _client.Pictures.Busy || !_map.IsOpen) return;
            _drawingMap = true;
            const int fine = 2;
            var size = new Vector2I(PictureCodec.Wide, PictureCodec.High) * fine;
            var shown = _map.View;
            var view = new MapView(shown.CenterX, shown.CenterZ, shown.Scale * size.Y / Math.Max(1, shown.Size.Y), size);
            var paper = new SubViewport { Size = size, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Disable3D = true, HandleInputLocally = false };
            AddChild(paper);
            try
            {
                var surface = new MapSurface(_mapSheets);
                paper.AddChild(surface);
                for (int k = 0; k < 120; k++) // die Blätter dieses Maßstabs entstehen vielleicht erst
                {
                    _mapSheets.Need(view, false);
                    surface.Show(view, MapLook.Parchment);
                    await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
                    if (!IsInstanceValid(paper)) return;
                    if (k > 4 && _mapSheets.Complete) break;
                }
                surface.QueueRedraw();
                for (int k = 0; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
                if (!IsInstanceValid(paper)) return;
                var image = paper.GetTexture().GetImage();
                image.Resize(PictureCodec.Wide, PictureCodec.High, Image.Interpolation.Trilinear);
                image.Convert(Image.Format.Rgb8);
                _client.Pictures.Expose(PictureUse.Map, default, image.GetData().AsSpan(0, PictureCodec.Wide * PictureCodec.High * 3));
            }
            finally
            {
                _drawingMap = false;
                if (IsInstanceValid(paper)) paper.QueueFree();
            }
        }

        // ---------------- Zeilen und Hinweise ----------------

        /// <summary>Titel des Bilds in einem Rahmen oder an der Wand; leer für alles andere.</summary>
        private string StudioLine(BlockPos at, ushort block)
        {
            if (!StudioIds.Is(block) || _client.Displays.GetValueOrDefault(StudioFoot(at, block)) is not { Length: > 0 } shown || shown[0].IsEmpty) return ""; // im Gerät ist das erste Feld die Vorlage
            string title = StudioIds.HasText(shown[0].Id) || StudioWorks.IsText(shown[0].Id) ? _client.Pictures.Text(shown[0].Extra)?.Title ?? "" : _client.Pictures.Heads.GetValueOrDefault(shown[0].Extra)?.Title ?? "";
            return title.Length > 0 ? $"„{title}“" : "";
        }

        /// <summary>Was in einem Gerät oder Rahmen ist, steht beim Feld unten links.</summary>
        private BlockPos StudioFoot(BlockPos at, ushort block) =>
            StudioIds.IsWorks(block) ? StudioIds.Main(at, block) : StudioIds.IsWall(block) ? StudioIds.WallMain(_client.World.GetBlock, at, block) ?? at : at;

        /// <summary>Was ein Rechtsklick an Kamera, Tisch, Presse oder Bild tut; null: nicht unsere Sache.</summary>
        private string? StudioHint(BlockPos at, ushort block, ItemStack held)
        {
            if (!StudioIds.Is(block)) return null;
            var shown = _client.Displays.GetValueOrDefault(StudioFoot(at, block));
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (StudioIds.IsWall(block))
            {
                bool full = shown is { Length: > 0 } && !shown[0].IsEmpty;
                if (StudioIds.IsFrame(block) && StudioIds.FitsFrame(block, held.Id) && held.Extra != 0) return full ? "Bild austauschen" : "Bild einrahmen";
                return !full ? "" : sneak && held.IsEmpty ? "abnehmen" : "ansehen";
            }
            var part = StudioIds.Of(block).Kind.Part;
            if (StudioWorks.SlotFor(part, held) >= 0) return "einlegen";
            if (!held.IsEmpty) return "";
            var view = StudioWorks.View(shown);
            if (!view.Out.IsEmpty) return "herausnehmen";
            if (part == StudioPart.PlateCamera) return view.Work.Id == StudioIds.Exposed || sneak && !view.Work.IsEmpty ? "Platte herausnehmen" : view.Work.IsEmpty ? "" : "durch den Sucher sehen";
            if (sneak) return view.IsEmpty ? "" : "herausnehmen";
            if (shown is not { Length: > StudioWorks.Slots }) return "";
            if (StudioWorks.Next(part, shown, view.InkLeft, view.InkHue, out _) is null) return part == StudioPart.DarkTable && view.Work.Id == StudioIds.Negative && view.Paper.IsEmpty ? "Negativ herausnehmen" : "";
            return part switch { StudioPart.DarkTable => "entwickeln (halten)", StudioPart.ScrewPress => "drucken (halten)", _ => "" };
        }

        /// <summary>Was das Stück in der Hand mit der rechten Taste tut; null: nichts davon.</summary>
        private static string? StudioHeldHint(ItemStack held, bool wall)
        {
            if (held.IsEmpty || !StudioIds.IsItem(held.Id)) return null;
            if (held.Id == StudioIds.InstantCamera) return held.Extra > 0 ? "durch den Sucher sehen" : "Film einlegen";
            if (held.Id == StudioIds.Album) return "aufschlagen";
            if (held.Id == StudioIds.WoodBlock) return "Holzstock schneiden";
            if (held.Extra == 0 || !StudioIds.IsViewable(held.Id) && !StudioIds.HasText(held.Id)) return null;
            return wall && StudioIds.ShapeFor(held.Id) >= 0 ? "ansehen, mit Umschalt anheften" : "ansehen";
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Durch einen Sucher sehen: der Kamera auf dem Stativ an dieser Stelle, oder der in der Hand (null).</summary>
        public event Action<BlockPos?>? FinderWanted;

        /// <summary>Dieses Blatt groß ansehen; aus der Hand oder von der Wand.</summary>
        public event Action<ItemStack, bool>? PictureWanted;

        public event Action? AlbumWanted, WoodcutWanted;

        /// <summary>Arbeitet gerade mit der Hand an Dunkelkammertisch oder Spindelpresse.</summary>
        public bool StudioWorking { get; private set; }

        private double _studioAsk;

        private bool StudioClick(ItemStack held, RayHit? hit)
        {
            bool sneak = KeyMap.Held(GameAction.Sneak);
            void Use(BlockPos at)
            {
                _client.UseBlock(at, sneak: sneak);
                _placeTimer = 1e9; // einmal je Druck
            }
            if (hit is { } aimed && _client.World.GetBlock(aimed.Block) is var id && StudioIds.Is(id))
            {
                if (StudioIds.IsWall(id))
                {
                    var main = StudioIds.WallMain(_client.World.GetBlock, aimed.Block, id) ?? aimed.Block;
                    bool big = held.Id is StudioIds.Poster or StudioIds.TextPoster;
                    if (held.IsEmpty && sneak || StudioIds.IsFrame(_client.World.GetBlock(main)) && !sneak && held.Extra != 0 && (big || StudioIds.FitsFrame(_client.World.GetBlock(main), held.Id))) Use(aimed.Block);
                    else if (sneak) return false; // bauen, als wäre da nur eine Wand
                    else if (_client.Displays.GetValueOrDefault(main) is { Length: > 0 } shown && !shown[0].IsEmpty)
                    {
                        PictureWanted?.Invoke(shown[0], false);
                        _placeTimer = 1e9;
                    }
                    return true;
                }
                var part = StudioIds.Of(id).Kind.Part;
                var foot = StudioIds.Main(aimed.Block, id);
                if (!held.IsEmpty && StudioWorks.SlotFor(part, held) < 0) return false;
                if (part == StudioPart.PlateCamera && held.IsEmpty && !sneak && StudioWorks.View(_client.Displays.GetValueOrDefault(foot)).Work.Id == StudioIds.Plate)
                {
                    FinderWanted?.Invoke(foot);
                    _placeTimer = 1e9;
                }
                else Use(aimed.Block);
                return true;
            }
            if (held.IsEmpty || !StudioIds.IsItem(held.Id)) return false;
            bool interactive = hit is { } block && BlockRegistry.Get(_client.World.GetBlock(block.Block)).Interactable;
            if (sneak)
            {
                if (hit is not { NormalY: 0 } wall || held.Extra == 0 || StudioIds.ShapeFor(held.Id) < 0) return false;
                _client.SendContent(new SheetPinMsg(wall.Block, FaceOf(wall)));
            }
            else if (interactive) return false; // Truhen und dergleichen gehen vor
            else if (held.Id == StudioIds.InstantCamera)
            {
                if (held.Extra > 0) FinderWanted?.Invoke(null);
                else _client.Pictures.Reload();
            }
            else if (held.Id == StudioIds.Album) AlbumWanted?.Invoke();
            else if (held.Id == StudioIds.WoodBlock) WoodcutWanted?.Invoke();
            else if (held.Extra != 0 && (StudioIds.IsViewable(held.Id) || StudioIds.HasText(held.Id))) PictureWanted?.Invoke(held, true);
            else return false;
            _placeTimer = 1e9;
            return true;
        }

        /// <summary>Rechte Taste mit leerer Hand halten: entwickeln und drucken. Der Server rechnet, das Spiel meldet nur, dass weitergearbeitet wird.</summary>
        private void HandleStudioWork(double delta)
        {
            _studioAsk -= delta;
            StudioWorking = false;
            if (!KeyMap.Held(GameAction.Use) || KeyMap.Held(GameAction.Sneak) || !_client.Inventory.SelectedStack.IsEmpty || TargetCreature is not null || Target is not { } t) return;
            ushort id = _client.World.GetBlock(t.Block);
            if (!StudioIds.IsWorks(id) || StudioIds.Of(id).Kind is not { Demand: 0 } kind || kind.Part == StudioPart.PlateCamera) return;
            var main = StudioIds.Main(t.Block, id);
            var shown = _client.Displays.GetValueOrDefault(main);
            var view = StudioWorks.View(shown);
            if (shown is not { Length: > StudioWorks.Slots } || StudioWorks.Next(kind.Part, shown, view.InkLeft, view.InkHue, out _) is null) return;
            StudioWorking = view.Runs;
            if (_studioAsk > 0) return;
            _studioAsk = 0.25;
            _client.SendContent(new StudioWorkMsg(main));
        }

        /// <summary>Die Kamera wie ein Gerät über der Faust, der Rahmen mit dem Bild zum Auge.</summary>
        private static Transform3D StudioHold(Transform3D wristRest, ushort id, float side) => StudioIds.IsFrame(id) ? ShelvesHold(wristRest, id, side) : WorksHold(wristRest, id, side);
    }
}
