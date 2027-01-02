using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

// Paket Games (45): die Spielseite von Brettern, Kegelbahn, Tafel und Zielscheiben. Gezeichnet wird in game/world/GamesRenderer*.cs, die Fenster stehen in Games.Window.cs.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private BoardWindow _boardWindow = null!;
        private ScoreWindow _scoreWindow = null!;

        public GamesRenderer Games { get; private set; } = null!;

        /// <summary>Für den Probelauf.</summary>
        public BoardWindow BoardWindow => _boardWindow;
        public ScoreWindow ScoreWindow => _scoreWindow;

        private void ConnectGames()
        {
            AddChild(Games = new GamesRenderer(_client, _renderer) { Viewer = () => _player.WorldPosition });
            _watch.Add(GameIds.Is, Games.Refresh);
            Games.Beat += (at, sound, gain, pitch) => _audio.Play(sound, at, gain, pitch);
            _ambient.Sources.Add(() => Games.Rolling);
            AddChild(_boardWindow = new BoardWindow(_client, Games.MatchAt));
            AddChild(_scoreWindow = new ScoreWindow(_client));
            foreach (var window in (StudioWindow[])[_boardWindow, _scoreWindow]) window.Closed += RecaptureAfterWindows;
            _player.Boards = Games.MatchAt;
            _player.BoardHand += (at, picked, hover) => Games.Hand(at, picked, hover);
            _player.BoardWanted += OpenBoard;
            _player.ScoreWanted += at => OpenStudio(() => _scoreWindow.Open(at));
        }

        /// <summary>Das Brett groß zeigen.</summary>
        public void OpenBoard(BlockPos at, params GameMove[] choice) => OpenStudio(() => _boardWindow.Open(at, choice));

        partial void GamesNews(ContentMsg msg)
        {
            switch (msg)
            {
                case GameDataMsg data: Games.Refresh(data.Pos); break;
                case BowlThrowMsg thrown: Games.Throw(thrown); break;
            }
        }

        /// <summary>Was an Brett, Kegelstand, Kugelfang oder Scheibe gerade los ist.</summary>
        private string GamesLine(BlockPos at, ushort block)
        {
            if (GameIds.IsBoard(block)) return Games.MatchAt(at) is { } match ? GameLines.Status(match.Game) + (GameLines.Seats(match) is { Length: > 0 } seats ? "\n" + seats : "") : "";
            return GameLines.Line(block, _client.GameData.GetValueOrDefault(GameIds.IsCatcher(block) ? Lanes.DeckOf(at, block) : at));
        }

        /// <summary>Tastenhinweis am Gerät und mit der Kugel in der Hand; null: nichts davon.</summary>
        private string? GamesHint()
        {
            if (_player.TargetCreature is not null) return null;
            ushort held = _client.Inventory.SelectedStack.Id;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (_player.AimedBoard() is { } board && !(sneak && held != 0))
            {
                if (sneak || Games.MatchAt(board.At) is not { } match || match.Game.Over) return "groß ansehen";
                if (!_client.MayPlay(match)) return "mit Umschalt groß ansehen";
                return match.Game.NeedsRoll ? "würfeln" : _player.BoardPicked < 0 ? "Stein nehmen, mit Umschalt groß ansehen" : TableHand.Forced(match.Game) == MorrisGame.Take ? "Stein wegnehmen" : "hierher setzen";
            }
            if (_player.Target is { } hit && _client.World.GetBlock(hit.Block) is var block && GameIds.Is(block)
                && GameLines.Job(block, held, _client.GameData.GetValueOrDefault(hit.Block), sneak) is { } job) return job;
            return held == GameIds.Ball && _player.LaneAhead() ? "werfen (halten)" : null;
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        // ---------------- Am Brett ----------------

        /// <summary>Liest die Partie auf einem Brett.</summary>
        public Func<BlockPos, TableMatch?>? Boards { get; set; }

        /// <summary>Was an welchem Brett gewählt ist und worauf das Fadenkreuz zeigt.</summary>
        public event Action<BlockPos?, int, int>? BoardHand;

        /// <summary>Das Brett groß zeigen; mit Zügen: aus ihnen wählen.</summary>
        public event Action<BlockPos, GameMove[]>? BoardWanted;
        public event Action<BlockPos>? ScoreWanted;

        private (BlockPos At, int Picked) _boardHand = (default, TableHand.Nothing);
        private ((BlockPos At, int Point)? Seen, ulong Frame) _boardSeen;

        /// <summary>Der Stein, der am Brett im Blick gewählt ist.</summary>
        public int BoardPicked => AimedBoard() is { } b && Boards?.Invoke(b.At) is { } m && _client.MayPlay(m) ? TableHand.Held(m.Game, _boardHand.At == b.At ? _boardHand.Picked : TableHand.Nothing) : TableHand.Nothing;

        /// <summary>Das Brett im Blick und das Feld unter dem Fadenkreuz (−1: daneben). Figuren ragen über seinen Rahmen, darum zählt der ganze Blick durch den Block.</summary>
        public (BlockPos At, int Point)? AimedBoard()
        {
            ulong frame = Engine.GetProcessFrames();
            if (_boardSeen.Frame == frame) return _boardSeen.Seen;
            _boardSeen = (FindBoard(), frame);
            return _boardSeen.Seen;
        }

        private (BlockPos At, int Point)? FindBoard()
        {
            if (TargetCreature is not null || Boards is null) return null;
            double far = Math.Min(Reach, (Target?.Distance ?? Reach) + 0.05);
            BlockPos? seen = null;
            for (double d = 0.1; d <= far; d += 0.08)
            {
                var cell = (AimEye + AimLook * d).ToBlockPos();
                if (cell == seen) continue;
                seen = cell;
                ushort id = _client.World.GetBlock(cell);
                if (!GameIds.IsBoard(id)) continue;
                if (Boards(cell) is not { } match) return null;
                int facing = GameIds.Facing(id), picked = _boardHand.At == cell ? TableHand.Held(match.Game, _boardHand.Picked) : TableHand.Forced(match.Game);
                var (ex, ez) = TableLayout.FromFront(facing, (AimEye.X - cell.X) * 16, (AimEye.Z - cell.Z) * 16);
                var (wx, wz) = TableLayout.FromFront(facing, AimLook.X + 8, AimLook.Z + 8); // eine Richtung dreht sich um die Mitte
                int point = TableLayout.Aim(match.Game, picked, (ex, (AimEye.Y - cell.Y) * 16, ez), (wx - 8, AimLook.Y, wz - 8));
                if (point >= 0 || Target is { } t && t.Block == cell) return (cell, point);
            }
            return null;
        }

        private void ClickBoard(BlockPos at, int point)
        {
            if (Boards?.Invoke(at) is not { } match) return;
            var game = match.Game;
            if (game.Over) { BoardWanted?.Invoke(at, []); return; }
            if (!_client.MayPlay(match)) return;
            if (game.NeedsRoll) { _client.SendContent(new TableActMsg(at, TableAct.Roll)); return; }
            var (picked, moves) = TableHand.Click(game, _boardHand.At == at ? _boardHand.Picked : TableHand.Nothing, point);
            _boardHand = (at, picked);
            if (moves.Length == 1) _client.SendContent(new TableActMsg(at, TableAct.Move, moves[0]));
            else if (moves.Length > 1) BoardWanted?.Invoke(at, moves);
        }

        /// <summary>Rechtsklick auf Brett oder Tafel, oder mit der Kugel vor der Bahn: einmal je Druck.</summary>
        private bool GamesClick(ItemStack held, int? creature, RayHit? hit)
        {
            if (creature is not null) return false;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (sneak && !held.IsEmpty) return false; // daran bauen
            ushort block = hit is { } aimed ? _client.World.GetBlock(aimed.Block) : BlockIds.Air;
            if (AimedBoard() is { } board)
            {
                if (sneak) BoardWanted?.Invoke(board.At, []);
                else ClickBoard(board.At, board.Point);
            }
            else if (GameIds.IsScore(block)) ScoreWanted?.Invoke(hit!.Value.Block);
            else if (held.Id == GameIds.Ball && !BlockRegistry.Get(block).Interactable) StartBowl();
            else return false;
            _placeTimer = 1e9;
            return true;
        }

        // ---------------- Kegeln ----------------

        private double _bowlTime = -1, _bowlPose;

        /// <summary>Wie weit ausgeholt ist (0 bis 1).</summary>
        public double BowlProgress => _bowlTime < 0 ? 0 : Math.Min(1, _bowlTime / Lanes.PowerSeconds);

        private (bool Yes, ulong At) _laneAhead;

        /// <summary>Steht der Spieler vor einer Bahn, auf die er blickt? Für den Hinweis, fünfmal je Sekunde.</summary>
        public bool LaneAhead()
        {
            ulong now = Time.GetTicksMsec();
            if (now - _laneAhead.At > 200) _laneAhead = (Lanes.Before(_client.World, _body.Position, _body.Yaw, out _) is not null, now);
            return _laneAhead.Yes;
        }

        private void StartBowl()
        {
            if (Lanes.Before(_client.World, _body.Position, _body.Yaw, out _) is null) _client.SendContent(new BowlMsg(0, (float)_body.Yaw)); // der Server sagt, woran es liegt
            else _bowlTime = 0;
        }

        /// <summary>Jedes Bild: das Brett im Blick melden, den Wurf laden und loslassen.</summary>
        private void HandleGames(double delta)
        {
            if (AimedBoard() is { } b) BoardHand?.Invoke(b.At, BoardPicked, Boards?.Invoke(b.At) is { } m && _client.MayPlay(m) ? b.Point : TableHand.Nothing);
            else BoardHand?.Invoke(null, TableHand.Nothing, TableHand.Nothing);
            if (_bowlTime < 0) return;
            if (_client.Inventory.SelectedStack.Id != GameIds.Ball) { _bowlTime = -1; return; }
            if (KeyMap.Held(GameAction.Use)) { _bowlTime += delta; return; }
            _client.SendContent(new BowlMsg((float)BowlProgress, (float)_body.Yaw));
            _bowlTime = -1;
        }

        /// <summary>Ausholen: Die Kugel schwingt am Arm nach unten und hinten.</summary>
        private (Vector3 Move, Vector3 Turn, float Wrist) BowlPose(double delta)
        {
            _bowlPose = Mathf.MoveToward((float)_bowlPose, _bowlTime < 0 ? 0 : 0.3f + 0.7f * (float)BowlProgress, (float)delta * (_bowlTime < 0 ? 7 : 3));
            float k = (float)_bowlPose;
            return (new Vector3(0, -0.03f, 0.1f) * k, new Vector3(-0.16f, 0, 0) * k, 0);
        }
    }
}
