using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Games am Server: die Bretter und die Tafel. Kegelbahn und Zielscheibe stehen in GameServer.Bowling.cs und GameServer.Targets.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Nachgespielte Partien, damit nicht jeder Zug die ganze Liste noch einmal durchgeht.</summary>
    private readonly Dictionary<BlockPos, TableMatch> _matches = [];

    /// <summary>Wie weit weg ein Mitspieler sein muss, damit andere sein Spiel wegräumen dürfen.</summary>
    private const double SeatLeft = 16;

    /// <summary>Merkt den neuen Stand und meldet ihn allen.</summary>
    private void StoreGame(BlockContainer c, byte[]? data)
    {
        c.Game = data;
        SendToAll(new GameDataMsg(c.Pos, data ?? []));
    }

    internal void GamesJoined(int player)
    {
        foreach (var c in _containers.Values)
            if (c.Game is { } data) SendContent(player, new GameDataMsg(c.Pos, data));
    }

    /// <summary>Ein Gerät wird abgebaut: seine Partie ist vorbei.</summary>
    private void DropGames(BlockContainer c)
    {
        _matches.Remove(c.Pos);
        _throws.Remove(c.Pos);
        _resetAt.Remove(c.Pos);
        _boardOf.Clear();
        if (c.Game is not null) StoreGame(c, null);
    }

    internal bool UseGames(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (!GameIds.Is(block) || PlayerById(player) is not { } s) return false;
        if (sneak && !s.Inventory.SelectedStack.IsEmpty) return false; // daran bauen
        if (GameIds.IsDeck(block)) return UseDeck(s, pos, sneak);
        if (GameIds.IsCatcher(block)) return TakeFromPit(s, pos, block);
        if (GameIds.IsRack(block)) return UseRack(s, pos);
        if (GameIds.IsTarget(block)) return UseTarget(s, pos, sneak);
        if (GameIds.IsSetter(block)) return Reply(s, SetterRuns(pos) ? "Die Aufstellmaschine ist bereit." : "Die Aufstellmaschine steht: Ihr fehlt die Kraft.");
        return GameIds.IsBoard(block) || GameIds.IsScore(block); // dort schickt das Spiel eigene Nachrichten
    }

    internal void ReceiveGames(int player, ContentMsg msg)
    {
        if (PlayerById(player) is not { Dead: false } s) return;
        switch (msg)
        {
            case TableActMsg m: ActAtTable(s, m); break;
            case ScoreActMsg m: ActAtScore(s, m); break;
            case BowlMsg m: Bowl(s, m.Power, m.Yaw); break;
        }
    }

    // ---------------- Bretter ----------------

    private TableMatch MatchAt(BlockContainer c)
    {
        var kind = GameIds.BoardOf(_world.GetBlock(c.Pos));
        if (_matches.TryGetValue(c.Pos, out var match) && match.Game.Kind == kind) return match;
        return _matches[c.Pos] = TableMatch.Unpack(kind, c.Game);
    }

    private void ActAtTable(PlayerSession s, TableActMsg m)
    {
        if (!Enum.IsDefined(m.Act) || !InReachUse(s, m.Pos) || !GameIds.IsBoard(_world.GetBlock(m.Pos)) || ContainerAt(m.Pos) is not { Kind: GameIds.BoardKind } c) return;
        var match = MatchAt(c);
        var game = match.Game;
        int side = match.SideOf(s.Name);
        bool alone = match.IsAlone(s.Name);
        var at = m.Pos.Center + new Vec3d(0, -0.35, 0);
        switch (m.Act)
        {
            case TableAct.Move:
            {
                if (!match.MayMove(s.Name) || m.Move.From >= TableGame.Agree) return;
                int turn = game.Turn, before = game.Pieces().Count(p => p.Point < TableGame.Taken && p.Point != BackgammonGame.Bar);
                if (!game.Play(m.Move)) return;
                match.Claim(turn, s.Name);
                if (match.DrawBy == 1 - turn) match.DrawBy = -1; // gezogen statt angenommen
                bool struck = game.Pieces().Count(p => p.Point < TableGame.Taken && p.Point != BackgammonGame.Bar) < before;
                EmitSound(Sound.WoodTap, at, struck ? 1 : 0.7f, struck ? 1.15f : 1.45f);
                break;
            }
            case TableAct.Roll:
                if (!game.NeedsRoll || !match.MayMove(s.Name) && game is not BackgammonGame { Opening: true }) return;
                int a = _rng.Next(1, 7), b = _rng.Next(1, 7);
                while (game is BackgammonGame { Opening: true } && a == b) b = _rng.Next(1, 7); // gleich viel: noch einmal
                int thrower = game.Turn;
                bool opening = game is BackgammonGame { Opening: true };
                if (!game.Throw(a, b)) return;
                if (!opening) match.Claim(thrower, s.Name);
                EmitSound(Sound.BenchTap, at, 0.8f, 1.5f);
                break;
            case TableAct.New:
                if (match.IsFresh || !MayClear(s, match, m.Pos)) return;
                match = _matches[m.Pos] = new TableMatch(game.Kind);
                EmitSound(Sound.ItemWood, at, 1, 1.1f);
                break;
            case TableAct.Resign:
                if (side < 0 || game.Over || !game.Enter(new GameMove(TableGame.Resign, (byte)(alone ? game.Turn : side)))) return;
                break;
            case TableAct.Draw:
                if (side < 0 || alone || game.Over) return;
                if (match.DrawBy == 1 - side) game.Enter(new GameMove(TableGame.Agree, 0));
                else match.DrawBy = match.DrawBy == side ? -1 : side; // noch einmal: zurückgezogen
                break;
            case TableAct.Undo:
                if (!alone || game.History.Count == 0 || game.History[^1].From == TableGame.Roll) return; // Würfe bleiben liegen
                match.Game = TableGame.Replay(game.Kind, game.History.Take(game.History.Count - 1));
                EmitSound(Sound.WoodTap, at, 0.6f, 1.3f);
                break;
            case TableAct.Leave:
                if (side < 0) return;
                for (int i = 0; i < 2; i++) if (match.Seats[i] == s.Name) match.Seats[i] = "";
                match.DrawBy = -1;
                break;
        }
        StoreGame(c, match is { IsFresh: true } && match.Seats.All(x => x.Length == 0) ? null : match.Pack());
    }

    /// <summary>Darf er die Partie wegräumen? Wer mitspielt immer, sonst nur, wenn sie vorbei ist, niemand sitzt oder die Spieler fort sind.</summary>
    private bool MayClear(PlayerSession s, TableMatch match, BlockPos pos) =>
        match.Game.Over || match.SideOf(s.Name) >= 0 || match.Seats.Where(n => n.Length > 0).All(n => _players.Values.FirstOrDefault(p => p.Name == n) is not { } there || (there.Position - pos.Center).Length > SeatLeft);

    // ---------------- Tafel ----------------

    /// <summary>So weit sieht eine Tafel Kegelbahn und Scheiben (Blöcke), und so weit nach oben und unten.</summary>
    public const int ScoreRange = 32, ScoreHeight = 8;

    /// <summary>Die Tafel zu einer Bahn oder Scheibe, damit nicht jeder Schuss neu sucht; gilt zehn Sekunden oder bis eine aufgehängt oder abgenommen wird.</summary>
    private readonly Dictionary<BlockPos, (BlockPos? Board, long Until)> _boardOf = [];

    private BlockContainer? BoardNear(BlockPos pos)
    {
        if (_boardOf.TryGetValue(pos, out var known) && known.Until > _tickCount && (known.Board is not { } had || GameIds.IsScore(_world.GetBlock(had))))
            return known.Board is { } still ? ContainerAt(still) : null;
        BlockPos? best = null;
        int near = ScoreRange * ScoreRange + 1;
        for (int dx = -ScoreRange; dx <= ScoreRange; dx++)
            for (int dz = -ScoreRange; dz <= ScoreRange; dz++)
            {
                if (dx * dx + dz * dz >= near) continue;
                for (int dy = -ScoreHeight; dy <= ScoreHeight; dy++)
                    if (dx * dx + dy * dy + dz * dz is var far && far < near && GameIds.IsScore(_world.GetBlock(pos.Offset(dx, dy, dz)))) (best, near) = (pos.Offset(dx, dy, dz), far);
            }
        _boardOf[pos] = (best, Later(10));
        return best is { } at ? ContainerAt(at) : null;
    }

    private void WriteScore(BlockPos from, string name, bool shots, byte value)
    {
        if (BoardNear(from) is not { } c) return;
        var sheet = ScoreSheet.Unpack(c.Game);
        if (sheet.Add(name, shots, value)) StoreGame(c, sheet.Pack());
    }

    private void ActAtScore(PlayerSession s, ScoreActMsg m)
    {
        if (!InReachUse(s, m.Pos) || !GameIds.IsScore(_world.GetBlock(m.Pos)) || ContainerAt(m.Pos) is not { Kind: GameIds.ScoreKind } c) return;
        var sheet = ScoreSheet.Unpack(c.Game);
        switch (m.Act)
        {
            case ScoreAct.New: sheet.Lines.Clear(); break;
            case ScoreAct.Rounds: sheet.PerGame = ScoreSheet.Rounds[(Array.IndexOf(ScoreSheet.Rounds, sheet.PerGame) + 1) % ScoreSheet.Rounds.Length]; break;
            case ScoreAct.Mode: sheet.Mode = sheet.Mode == BowlMode.Full ? BowlMode.Clear : BowlMode.Full; break;
            default: return;
        }
        StoreGame(c, sheet.Pack());
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Stand eines Geräts, oder null.</summary>
    public byte[]? GameDataForTest(BlockPos pos)
    {
        byte[]? data = null;
        RunOnTick(() => data = ContainerAt(pos)?.Game);
        return data;
    }

    /// <summary>Stellt eine Partie auf, eine Tafel hin oder Kegel um, als wäre gespielt worden.</summary>
    public void SetGameForTest(BlockPos pos, byte[] data) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { } c) return;
        _matches.Remove(pos);
        StoreGame(c, data);
    });
}
