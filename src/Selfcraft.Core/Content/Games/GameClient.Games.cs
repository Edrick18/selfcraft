using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Client;

/// <summary>Paket Games: Stand der Bretter, Kegelstände, Tafeln und Zielscheiben, wie der Server ihn zuletzt meldete.</summary>
public sealed partial class GameClient
{
    public Dictionary<BlockPos, byte[]> GameData { get; } = [];

    /// <summary>Die Partie auf diesem Brett, ganz nachgespielt; null, wenn dort keins steht.</summary>
    public TableMatch? MatchAt(BlockPos pos) => World.GetBlock(pos) is var id && GameIds.IsBoard(id) ? TableMatch.Unpack(GameIds.BoardOf(id), GameData.GetValueOrDefault(pos)) : null;

    /// <summary>Der eigene Name, wie er an einem Brett steht.</summary>
    public string OwnName => _playerName;

    /// <summary>Ist dieser Spieler an diesem Brett dran?</summary>
    public bool MayPlay(TableMatch match) => !match.Game.Over && (match.MayMove(OwnName) || match.Game is BackgammonGame { Opening: true });
}
