using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Fernland beim Spieler: Was fehlt, wird angefragt; was ankommt, holt sich der Zeichner.</summary>
public sealed partial class GameClient
{
    /// <summary>So lange (Millisekunden) fragt das Spiel eine abgelehnte Kachel nicht noch einmal an; nach jeder weiteren Ablehnung doppelt so lange, bis <see cref="FarRetryMost"/>.</summary>
    public const int FarRetry = 2000, FarRetryMost = 60_000;

    private readonly HashSet<FarKey> _farAsked = new(), _farWanted = new();
    private readonly Dictionary<FarKey, (long Until, int Wait)> _farRefused = new();

    /// <summary>Der Stand, ab dem eine geänderte Kachel wieder stimmt; steht hier, bis eine solche angekommen ist.</summary>
    private readonly Dictionary<FarKey, int> _farChanged = new();

    /// <summary>So weit (Blöcke) zeigt der Server höchstens Fernland, 0 gar keins.</summary>
    public int FarLimit { get; }

    /// <summary>Angekommene Kacheln, die noch niemand abgeholt hat. Vor <see cref="FarStale"/> leeren.</summary>
    public Queue<FarTile> FarArrived { get; } = new();

    /// <summary>
    /// Kacheln, die nicht mehr stimmen, weil jemand dort gebaut oder gefällt hat. Kam eine schon veraltet an, steht sie hier noch einmal, darum erst
    /// <see cref="FarArrived"/> leeren.
    /// </summary>
    public Queue<FarKey> FarStale { get; } = new();

    /// <summary>So viele Kacheln sind angefragt und noch nicht da.</summary>
    public int FarWaiting => _farAsked.Count;

    /// <summary>So viele Nachrichten mit Wünschen gingen schon hinaus (für Tests und zum Messen).</summary>
    public int FarWishesSent { get; private set; }

    /// <summary>Stand im Jahr für <see cref="FarSeasons.Today"/>, für den ganzen Spieltag gleich; null in einer Welt ohne Jahreszeiten.</summary>
    public SeasonFrost? FarFrost => Rules.SeasonalWeather()
        ? SeasonFrost.Of(Rules.Seasons ? Calendar.Day : (int)((Rules.HeldMonth + 0.5) * Calendar.DaysPerMonth), Calendar.DaysPerYear, Rules.HarshWinters) : null;

    /// <summary>
    /// Fragt fehlende Kacheln an. <paramref name="missing"/> nennt jedes Mal alles, was jetzt fehlt oder veraltet ist, die wichtigsten zuerst, auch was schon
    /// unterwegs ist: Das fragt niemand doppelt. Was nicht mehr dabei ist oder zu weit nach hinten gerutscht, nimmt das Spiel zurück, damit nach einem Sprung
    /// das Land am neuen Ort sofort drankommt. Je Aufruf geht höchstens eine Nachricht hinaus, also einmal je Bild rufen, bis nichts mehr fehlt.
    /// </summary>
    public void WishFarLand(IEnumerable<FarKey> missing)
    {
        if (FarLimit <= 0) return;
        long now = Environment.TickCount64;
        List<FarKey>? ask = null;
        _farWanted.Clear();
        foreach (var key in missing)
        {
            if (_farWanted.Count >= FarWishMsg.MostOpen) break;
            if (!_farAsked.Contains(key))
            {
                if (_farRefused.TryGetValue(key, out var later) && now < later.Until) continue;
                if (ask is { Count: >= FarWishMsg.Most }) continue;
                (ask ??= []).Add(key);
            }
            _farWanted.Add(key);
        }
        List<FarKey>? drop = null;
        foreach (var key in _farAsked)
            if (!_farWanted.Contains(key)) (drop ??= []).Add(key);
        if (ask is null && drop is null) return;
        foreach (var key in drop ?? []) _farAsked.Remove(key);
        foreach (var key in ask ?? []) _farAsked.Add(key);
        FarWishesSent++;
        _conn.Send(new FarWishMsg(ask ?? [], drop ?? []));
    }

    private void HandleFarLand(IMessage msg)
    {
        switch (msg)
        {
            case FarTileMsg { Tile: var tile } arrived:
                _farAsked.Remove(tile.Key);
                _farRefused.Remove(tile.Key);
                FarArrived.Enqueue(tile);
                if (!_farChanged.TryGetValue(tile.Key, out int changed)) break;
                if (arrived.Stand >= changed) _farChanged.Remove(tile.Key);
                else FarStale.Enqueue(tile.Key);
                break;
            case FarStaleMsg stale:
                foreach (var key in stale.Keys)
                {
                    _farChanged[key] = stale.Stand;
                    FarStale.Enqueue(key);
                }
                break;
            case FarRefuseMsg refused:
                foreach (var key in refused.Keys)
                {
                    int wait = _farRefused.TryGetValue(key, out var before) ? System.Math.Min(before.Wait * 2, FarRetryMost) : FarRetry;
                    // Nur was noch offen war: Ein zurückgenommener Wunsch, den der Server gleichzeitig ablehnte, darf neu gestellt werden
                    if (_farAsked.Remove(key)) _farRefused[key] = (Environment.TickCount64 + wait, wait);
                }
                break;
        }
    }
}
