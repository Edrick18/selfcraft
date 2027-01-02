using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Audio;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

// Paket Music (46): die Spielseite von Instrumenten, Plattenspieler und Glocke. Klang: game/audio/MusicStage.cs und DeckPlayer.cs; was sich bewegt: game/world/MusicRenderer.cs;
// Liste der Stücke: Music.Window.cs; die Klaviatur beim freien Spielen: game/ui/NoteBar.cs.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private MusicWindow _musicWindow = null!;
        private NoteBar _noteBar = null!;
        private bool _barsAway;

        /// <summary>Auch für den Probelauf.</summary>
        public MusicWindow MusicWindow => _musicWindow;
        public NoteBar NoteBar => _noteBar;
        public MusicStage Stage { get; private set; } = null!;
        public DeckPlayer Decks { get; private set; } = null!;
        public MusicRenderer MusicThings { get; private set; } = null!;

        private void ConnectMusicPack()
        {
            AddChild(Stage = new MusicStage(_client, _renderer, _audio)
            {
                PlaceOf = id => id == _client.PlayerId ? (_player.WorldPosition, (float)_player.Body.Yaw) : _others.PlaceOf(id),
            });
            AddChild(Decks = new DeckPlayer(_client, _renderer, _audio));
            AddChild(MusicThings = new MusicRenderer(_client, _renderer, Decks, _audio));
            _watch.Add(MusicRenderer.Wants, MusicThings.Refresh);
            AddChild(_musicWindow = new MusicWindow(_client, Stage) { Standing = () => _player.WorldPosition });
            _musicWindow.Closed += RecaptureAfterWindows;
            _musicWindow.Chosen += (piece, at) => _client.SendContent(new PlayMsg(piece, at));
            AddChild(_noteBar = new NoteBar());
            _noteBar.Struck += (note, force) => Stage.StrikeOwn(note, force);
            _noteBar.Sent += strokes => _client.SendContent(new StrokesMsg(0, strokes));
            _noteBar.Closed += () =>
            {
                _client.SendContent(new StopPlayMsg());
                RecaptureAfterWindows();
            };
            _player.Playing = () => Stage.Playing(_client.PlayerId) is not null;
            _player.MusicWanted += (kind, at) =>
            {
                Stage.Warm(kind);
                OpenStudio(() => _musicWindow.Open(kind, at));
            };
            _others.PlayingOf = _mirror.PlayingOf = _player.PlayingOf = PlayingOf;
            _others.SwingOf = Stage.ShakeOf;
        }

        private (Instrument Kind, Fingers Hands, float? Ahead)? PlayingOf(int id)
        {
            if (Stage.Playing(id) is not { } kind) return null;
            float? ahead = null;
            if (Stage.Performance(id)?.At is { } at && _client.World.GetBlock(at) is var block && MusicIds.Is(block)) ahead = -MusicRules.Facing(block) * Mathf.Pi / 2;
            return (kind, Stage.FingersOf(id), ahead);
        }

        private void MusicNews(ContentMsg msg)
        {
            switch (msg)
            {
                case PerformMsg perform:
                    Stage.Hear(perform);
                    if (perform.Player != _client.PlayerId || perform.Instrument == Core.Server.GameServer.HandBellShake) break;
                    if (Stage.OwnFree && Stage.Playing(perform.Player) is { } kind) OpenStudio(() => _noteBar.Open(kind));
                    else if (_noteBar.IsOpen)
                    {
                        _noteBar.Close();
                        RecaptureAfterWindows();
                    }
                    break;
                case StrokesMsg strokes: Stage.Hear(strokes); break;
                case DeckMsg deck: Decks.Hear(deck); break;
                case DiscMsg disc: Decks.Hear(disc); break;
                case BellMsg bell: MusicThings.Ring(bell); break;
            }
        }

        /// <summary>Beim freien Spielen gehört der untere Rand der Klaviatur: Leiste und Balken weichen so lange.</summary>
        private void StepMusicPack()
        {
            if (_noteBar.IsOpen == _barsAway) return;
            _barsAway = _noteBar.IsOpen;
            _hud.SetSpectator(_barsAway || _client.Spectator);
        }

        private static string Clock(double seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        /// <summary>Was auf dem Plattenspieler liegt und wie weit es ist.</summary>
        private string MusicLine(BlockPos at, ushort block)
        {
            if (!MusicIds.IsPlayer(block)) return "";
            ushort disc = _client.Displays.TryGetValue(at, out var shown) && shown.Length > 0 ? shown[0].Id : (ushort)0;
            if (disc == 0) return Lang.Say("Keine Platte");
            string name = Lang.Say(ItemRegistry.Get(disc).Name);
            return Decks.At(at) is not { } deck ? name : deck.Msg.State == DeckState.Records ? Lang.Say($"Nimmt auf: {Clock(deck.Seconds)}") : $"{name}, {Clock(deck.Seconds)}";
        }

        /// <summary>Tastenhinweis an den Dingen des Pakets und mit einem Instrument in der Hand; null: nichts davon.</summary>
        private string? MusicHint()
        {
            if (Stage.Playing(_client.PlayerId) is not null) return "aufhören zu spielen";
            if (_player.TargetCreature is not null) return null;
            var held = _client.Inventory.SelectedStack;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            ushort block = _player.Target is { } t ? _client.World.GetBlock(t.Block) : BlockIds.Air;
            if (MusicIds.Is(block))
            {
                if (sneak && !held.IsEmpty) return null;
                var part = MusicIds.Of(block).Kind.Part;
                if (MusicIds.IsPlayer(block))
                {
                    if (MusicIds.IsDisc(held.Id)) return "Platte auflegen";
                    bool runs = Decks.At(_player.Target!.Value.Block) is not null;
                    return sneak ? "Platte herunternehmen" : MusicIds.IsPowered(block) ? runs ? "anhalten" : "abspielen" : "aufziehen und abspielen";
                }
                if (part is MusicPart.TowerBell or MusicPart.BellRope or MusicPart.RopeEnd) return held.Id == MusicIds.Block(MusicPart.BellRope) ? "Seil verlängern" : sneak ? "Stundenschlag ein und aus" : "läuten";
                return MusicIds.IsStool(block) ? "hinsetzen" : sneak ? null : "spielen";
            }
            if (BlockRegistry.Get(block).Interactable) return null;
            return held.Id == MusicIds.HandBell ? "läuten" : MusicIds.HeldAs(held.Id) is not null ? "spielen" : null;
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Auf diesem Instrument spielen wollen: dem, das dort steht, oder dem in der Hand (null).</summary>
        public event Action<Instrument, BlockPos?>? MusicWanted;

        /// <summary>Spielt man gerade selbst?</summary>
        public Func<bool> Playing { get; set; } = () => false;

        /// <summary>Wie <see cref="RemotePlayers.PlayingOf"/>, für den eigenen Körper in der Ich-Sicht.</summary>
        public Func<int, (Instrument Kind, Fingers Hands, float? Ahead)?>? PlayingOf { get; set; }

        private bool MusicClick(ItemStack held, int? creature, RayHit? hit)
        {
            if (Playing())
            {
                _client.SendContent(new StopPlayMsg());
                _placeTimer = 1e9;
                return true;
            }
            if (creature is not null) return false;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            ushort block = hit is { } aimed ? _client.World.GetBlock(aimed.Block) : BlockIds.Air;
            if (MusicIds.Is(block))
            {
                if (MusicIds.IsStool(block) || sneak && !held.IsEmpty) return false; // hinsetzen wie auf jedes Möbel, oder daran bauen
                var at = hit!.Value.Block;
                if (MusicIds.StandsAs(block) is { } stands)
                {
                    if (sneak) return false;
                    var main = MusicIds.Main(at, block);
                    if (Instruments.Of(stands).Seated && MusicRules.SeatBefore(_client.World, main, block) is null) _client.UseBlock(at, sneak: false); // der Server sagt, was fehlt
                    else MusicWanted?.Invoke(stands, main);
                }
                else _client.UseBlock(at, sneak: sneak);
                _placeTimer = 1e9; // einmal je Druck
                return true;
            }
            if (BlockRegistry.Get(block).Interactable) return false; // Truhen und dergleichen gehen vor
            if (held.Id == MusicIds.HandBell)
            {
                _client.SendContent(new HandBellMsg());
                SwingHand();
            }
            else if (MusicIds.HeldAs(held.Id) is { } own) MusicWanted?.Invoke(own, null);
            else return false;
            _placeTimer = 1e9;
            return true;
        }

        private bool _ownPlays;

        /// <summary>Der eigene Körper beim Spielen in der Ich-Sicht: dieselbe Haltung wie von außen, das Instrument etwas weiter im Bild.</summary>
        private bool ShowPlaying()
        {
            if (InBoat || PlayingOf?.Invoke(_client.PlayerId) is not { } play)
            {
                if (_ownPlays) _own?.EndMusic();
                _ownPlays = false;
                return false;
            }
            _ownPlays = true;
            var own = OwnFigure();
            own.Visible = true;
            float yaw = play.Ahead ?? (float)_body.Yaw;
            if (_chair is { } on && _chairDef is { } def)
            {
                own.Transform = new Transform3D(new Basis(Vector3.Up, play.Ahead ?? (def.Turns ? (float)_body.Yaw : -on.Facing * MathF.PI / 2)), _renderer.ToLocal(_body.Position));
                own.Sunk = OwnTrunk;
                own.PoseChair(def, handsFree: false);
            }
            else
            {
                own.Transform = new Transform3D(new Basis(Vector3.Up, yaw), _renderer.ToLocal(_body.Position));
                own.Sunk = OwnTrunk;
                if (_client.OnFloor) own.PoseFloor(handsFree: false);
                else own.SetLegs(0);
            }
            own.PoseMusic(MusicMotion.Pose(play.Kind, play.Hands, own: true), play.Kind, _heldBright);
            own.SetBrightness(_heldBright);
            own.ShoulderRight.Visible = own.ShoulderLeft.Visible = true;
            _shoulder.Visible = _offShoulder.Visible = false;
            return true;
        }
    }
}
