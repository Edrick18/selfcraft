using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

// Die Inhaltspakete am Server (ContentPack): Takt, Rechtsklick, Nachrichten, Kommen, Gehen, Tod und Spielstand. Was ein Paket hier selbst braucht, baut es als
// partial class GameServer in seinem Ordner Content/<Name>/; diese Datei bleibt, wie sie ist.
public sealed partial class GameServer
{
    /// <summary>Der letzte gute Stand jedes Pakets zur Welt, nach Kurzname: Wer beim Speichern wirft, behält ihn.</summary>
    private Dictionary<string, JsonElement> _packWorld = new(StringComparer.Ordinal);

    private void TickContent()
    {
        foreach (var pack in ContentPacks.All) pack.Tick(this);
    }

    private bool UseContent(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        foreach (var pack in ContentPacks.All)
            if (pack.UseBlock(this, s.Id, pos, block, sneak)) return true;
        return false;
    }

    private void HandleContent(PlayerSession s, ContentMsg msg) => ContentPacks.Of(msg.Pack).Receive(this, s.Id, msg);

    /// <summary>
    /// Ruft jedes Paket einzeln: Wirft eines, wird das gemeldet, und die anderen und alles Weitere (Speichern, Ablegen, Fallenlassen) laufen trotzdem.
    /// </summary>
    private void EachPack(string hook, Action<ContentPack> act)
    {
        foreach (var pack in ContentPacks.All)
        {
            try { act(pack); }
            catch (Exception e) { Write($"Paket {pack.Key}: {hook} ist gescheitert: {e.Message}"); }
        }
    }

    /// <summary>Nichts (null) nimmt den alten Stand des Pakets heraus.</summary>
    private static void Keep(Dictionary<string, JsonElement> into, ContentPack pack, JsonNode? node)
    {
        if (node is null) into.Remove(pack.Key);
        else into[pack.Key] = JsonSerializer.SerializeToElement(node);
    }

    private Dictionary<string, JsonElement> SaveContentWorld()
    {
        EachPack(nameof(ContentPack.SaveWorld), p => Keep(_packWorld, p, p.SaveWorld(this)));
        return _packWorld;
    }

    private Dictionary<string, JsonElement>? SaveContentPlayer(PlayerSession s)
    {
        _saving = s;
        try { EachPack(nameof(ContentPack.SavePlayer), p => Keep(s.PackData, p, p.SavePlayer(this, s.Id))); }
        finally { _saving = null; }
        return s.PackData.Count > 0 ? s.PackData : null;
    }

    /// <summary>Wessen Stand gerade gespeichert wird: Beim Abmelden steht er dann nicht mehr in der Spielerliste.</summary>
    private PlayerSession? _saving;

    /// <summary>Der Spieler hinter der Nummer, die ein Haken bekommt; auch während sein Stand gespeichert wird. Null, wenn er nicht (mehr) da ist.</summary>
    private PlayerSession? PlayerById(int player) => _players.GetValueOrDefault(player) ?? (_saving?.Id == player ? _saving : null);

    /// <summary>Eine Nachricht eines Pakets an diesen Spieler. Nur aus den Haken heraus (auf dem Takt des Servers).</summary>
    public void SendContent(int player, ContentMsg msg) => PlayerById(player)?.Conn.Send(msg);

    private void LoadContentWorld(Dictionary<string, JsonElement> data)
    {
        _packWorld = data;
        foreach (var pack in ContentPacks.All)
            if (data.TryGetValue(pack.Key, out var own)) pack.LoadWorld(this, own);
    }

    /// <summary>Ein Spieler ist da: erst sein Stand, wenn er einen hat, dann erfährt jedes Paket, dass er gekommen ist.</summary>
    private void JoinContent(PlayerSession s, Dictionary<string, JsonElement>? data)
    {
        if (data is not null)
        {
            s.PackData = new(data, StringComparer.Ordinal);
            foreach (var pack in ContentPacks.All)
                if (data.TryGetValue(pack.Key, out var own)) pack.LoadPlayer(this, s.Id, own);
        }
        EachPack(nameof(ContentPack.PlayerJoined), p => p.PlayerJoined(this, s.Id));
    }

    /// <summary>Er geht: noch steht er in der Liste, mit Raster und Mauszeiger, und gespeichert wird erst danach.</summary>
    private void LeaveContent(PlayerSession s) => EachPack(nameof(ContentPack.PlayerLeaves), p => p.PlayerLeaves(this, s.Id));

    /// <summary>Er ist eben gestorben, und noch hat er alles bei sich.</summary>
    private void DieContent(PlayerSession s) => EachPack(nameof(ContentPack.PlayerDied), p => p.PlayerDied(this, s.Id));
}
