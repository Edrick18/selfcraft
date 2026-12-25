using Selfcraft.Core.Gen;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Fernland: Der Client nennt die Kacheln, die ihm fehlen, der Server rechnet sie im Hintergrund und schickt sie (<see cref="FarDesk"/>). Die Startzahl
/// verlässt den Server nicht, sonst ließen sich daraus Erze ausrechnen.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Kacheln entstehen zugleich.</summary>
    private static readonly int FarJobs = System.Math.Clamp(Environment.ProcessorCount / 4, 1, 6);

    private FarDesk? _far;

    /// <summary>Für Tests: erzeugt die Kacheln an Stelle des Erzeugers. Vor dem ersten Wunsch setzen.</summary>
    public Func<FarKey, FarTile>? FarTileForTest { get; set; }

    /// <summary>So viele Kacheln hat dieser Server schon erzeugt (für Tests und zum Messen).</summary>
    public int FarTilesMade => _far?.Made ?? 0;

    private void HandleFarWish(PlayerSession s, FarWishMsg wish)
    {
        if (_options.FarDistance <= 0)
        {
            if (wish.Keys.Count > 0) s.Conn.Send(new FarRefuseMsg(wish.Keys));
            return;
        }
        _far ??= new FarDesk(FarTileForTest ?? (key => FarGenerator.FarTileAt(key, _farBuilt)), _options.FarDistance, FarJobs, Write);
        MoveFarSeat(s, s.Far ??= _far.Enter(s.Conn.Send, () => s.Conn.PendingSends)); // auch hier: /tp und der Wunsch danach kommen im selben Takt an
        _far.Wish(s.Far, wish.Keys, wish.Drop);
    }

    private void TickFarLand()
    {
        if (_far is null) return;
        foreach (var s in _players.Values)
            if (s.Far is { } seat) MoveFarSeat(s, seat);
    }

    private void MoveFarSeat(PlayerSession s, FarDesk.Seat seat)
    {
        var feet = s.Position.ToBlockPos();
        _far!.Move(seat, feet.X, feet.Z);
    }

    /// <summary>In diesen Kacheln hat sich das Land geändert: Der Server rechnet sie neu, wenn sie wieder jemand braucht, und sagt es allen, die Fernland zeigen.</summary>
    private void FarChanged(IReadOnlyCollection<FarKey> keys)
    {
        if (_far is null || keys.Count == 0) return;
        int stand = _far.Stale(keys);
        foreach (var s in _players.Values)
            if (s.Far is not null) s.Conn.Send(new FarStaleMsg([.. keys], stand));
    }

    /// <summary>Für Tests: als hätte dort jemand gebaut.</summary>
    public void FarChangedForTest(IReadOnlyCollection<FarKey> keys) => RunOnTick(() => FarChanged(keys));

    private TerrainGenerator? _farGenerator;

    /// <summary>
    /// Eigener Erzeuger mit eigenen Zwischenspeichern: Weit verstreute Fragen würfen sonst aus dem Speicher, was die Chunks um die Spieler brauchen. Ihn anzulegen
    /// dauert zehn Millisekunden, darum erst auf dem Thread, der ihn braucht, nicht im Takt.
    /// </summary>
    private TerrainGenerator FarGenerator => LazyInitializer.EnsureInitialized(ref _farGenerator, () =>
        new(_info.Seed) { MeanTemperature = _climate.MeanTemperature, Options = WorldGenOptions.From(_info.Settings), Start = (_info.SpawnX, _info.SpawnZ), Distant = true });
}
