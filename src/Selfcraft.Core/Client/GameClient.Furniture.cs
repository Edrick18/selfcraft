using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

/// <summary>Wer auf einem Möbel sitzt.</summary>
public sealed partial class GameClient
{
    /// <summary>Alle Sitzenden nach Spieler: auf welchem Block und wohin sie schauen (0–3).</summary>
    public Dictionary<int, (BlockPos At, int Facing)> Seated { get; } = new();

    /// <summary>Das Möbel, auf dem dieser Spieler sitzt, sonst null.</summary>
    public (BlockPos At, int Facing)? OwnSeat => Seated.TryGetValue(PlayerId, out var s) ? s : null;

    /// <summary>Aufstehen, am liebsten in diese Richtung (0–3, <see cref="SitMsg.Anywhere"/>: egal). Wo man dann steht, sagt der Server.</summary>
    public void StandUp(int wish) => _conn.Send(new SitMsg(PlayerId, false, default, (byte)wish));

    private void Handle(SitMsg m)
    {
        if (m.Sitting) Seated[m.PlayerId] = (m.Seat, m.Facing & 3);
        else Seated.Remove(m.PlayerId);
    }
}
