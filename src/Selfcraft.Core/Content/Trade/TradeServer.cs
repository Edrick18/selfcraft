using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Der Handel am Server (Content/Trade): welche Lager es in der Nähe gibt, ihr Schutz, die Händler mit Kasse und Waren, der Handel selbst, Karteneintrag und
// Schatzskizzen. Ein Lager gilt nur, solange sein Tresen an der erwarteten Stelle steht: In alten Welten, deren Gegend schon gespeichert war, ehe es Lager gab,
// ist nichts da, und dann ist auch nichts geschützt.
public sealed partial class GameServer
{
    /// <summary>So weit sieht man Händler, so nah muss man zum Handeln an den Tresen oder den Händler, und so nah wird das Lager auf die Karte gesetzt.</summary>
    private const double TraderSight = 112, TradeReach = 6.5, CampNoticed = 48;

    private sealed class TradeWatch
    {
        public List<(int, int)> Sent = [];
        public (int, int)? Viewing;
        public HashSet<(int, int)> Known = []; // Lager, die schon auf der Karte stehen (wer den Marker löscht, bekommt ihn nicht wieder)
        public HashSet<BlockPos> Treasures = []; // Schätze, von denen schon eine Karte erzählt hat
        public long HintAt = -1000;
    }

    private readonly Dictionary<(int, int), TraderState> _traders = new();
    private readonly Dictionary<int, TradeWatch> _tradeWatch = new();

    private TradeWatch WatchOf(int player) => _tradeWatch.TryGetValue(player, out var w) ? w : _tradeWatch[player] = new TradeWatch();

    /// <summary>Steht das Lager: ist der Tresen geladen und noch da?</summary>
    private bool CampStands(TradeCamp camp)
    {
        var at = camp.Counter;
        return _world.IsLoaded(at.X, at.Y, at.Z) && _world.GetBlock(at) == TradeIds.Counter;
    }

    /// <summary>Das Lager, dessen geschützter Bereich diesen Block enthält, oder null.</summary>
    private TradeCamp? CampAt(BlockPos pos) =>
        Generator.TradeCampNear(pos.X, pos.Z, 0) is { } camp && camp.Contains(pos) && CampStands(camp) ? camp : null;

    /// <summary>Gehört dieser Block zum Lager eines Händlers? Dann darf ihn niemand verändern (auch für andere Pakete, etwa beim Sprengen).</summary>
    public bool TradeProtects(BlockPos pos) =>
        // auch wenn der Tresen gerade nicht geladen ist (Brand oder Sprengung am Rand des geladenen Gebiets)
        Generator.TradeCampNear(pos.X, pos.Z, 0) is { } camp && camp.Contains(pos)
        && (CampStands(camp) || !_world.IsLoaded(camp.Counter.X, camp.Counter.Y, camp.Counter.Z));

    /// <summary>Durchgehen ja, anrühren nein: Im Lager geht nur der Tresen.</summary>
    private bool TradeForbids(PlayerSession s, BlockPos pos)
    {
        if (CampAt(pos) is null || _world.GetBlock(pos) == TradeIds.Counter) return false;
        var watch = WatchOf(s.Id);
        if (_tickCount - watch.HintAt >= 3 * TicksPerSecond)
        {
            watch.HintAt = _tickCount;
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Das Lager eines Händlers: Hier rührt man nichts an."));
        }
        return true;
    }

    // ---------------- Wer in der Nähe ist ----------------

    internal void TradeTick()
    {
        if (_tickCount % (TicksPerSecond / 2) != 0) return;
        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            var at = s.Position.ToBlockPos();
            var spots = new List<TraderSpot>();
            foreach (var camp in Generator.TradeCampsWithin(at.X, at.Z, (int)TraderSight))
            {
                if (!CampStands(camp)) continue;
                spots.Add(new TraderSpot(camp.CellX, camp.CellZ, camp.Kind, camp.Stand, (byte)camp.Facing, TraderLook(camp)));
                if ((camp.Stand - s.Position).Length <= CampNoticed) NoticeCamp(s, camp);
            }
            var watch = WatchOf(s.Id);
            var keys = spots.Select(t => (t.CellX, t.CellZ)).ToList();
            if (keys.SequenceEqual(watch.Sent)) continue;
            watch.Sent = keys;
            s.Conn.Send(new TradersMsg(spots));
        }
    }

    /// <summary>Jeder Händler sieht anders aus, immer gleich für sein Lager.</summary>
    private ulong TraderLook(TradeCamp camp)
    {
        var dice = new Random(Hashing.Hash(Generator.Seed ^ 0x1007, camp.CellX, 0, camp.CellZ).GetHashCode());
        var look = new Appearance(0);
        foreach (var feature in Enum.GetValues<Feature>())
            look = look.With(feature, dice.Next(Appearance.ChoicesOf(feature).Count));
        return look.Code;
    }

    /// <summary>Das erste Mal in der Nähe: auf die Karte, mit dem Namen der Händlerart.</summary>
    private void NoticeCamp(PlayerSession s, TradeCamp camp)
    {
        if (!_info.Settings.AllowMap || !WatchOf(s.Id).Known.Add(camp.Cell)) return;
        var at = camp.Counter;
        string name = TraderLists.MarkName(camp.Kind);
        if (s.Marks.Marks.Any(m => m.Name == name && System.Math.Abs(m.X - at.X) <= 8 && System.Math.Abs(m.Z - at.Z) <= 8)) return;
        if (s.Marks.Add(at, name, MarkRules.ColorOf(MarkIcon.Chest), MarkIcon.Chest, pinned: false) is { } mark) s.Conn.Send(new MarkChangedMsg(mark, false));
    }

    // ---------------- Handeln ----------------

    private TraderState TraderOf(TradeCamp camp)
    {
        int day = (int)System.Math.Floor(_calendar.TotalDays);
        if (!_traders.TryGetValue(camp.Cell, out var state) || state.Kind != camp.Kind)
            return _traders[camp.Cell] = TradeRules.Fresh(camp.Kind, Generator.Seed, camp.CellX, camp.CellZ, day);
        TradeRules.Restock(state, Generator.Seed, camp.CellX, camp.CellZ, day);
        return state;
    }

    private TradeViewMsg ViewOf(TradeCamp camp, TraderState t, bool open, byte result)
    {
        static OfferView[] Show(List<Offer> offers) => [.. offers.Select(o => new OfferView(o.Item, o.Lot, System.Math.Min(o.Price, ushort.MaxValue), o.Stock))];
        int days = System.Math.Max(0, t.RestockDay + TradeRules.RestockDays - (int)System.Math.Floor(_calendar.TotalDays));
        return new TradeViewMsg(camp.CellX, camp.CellZ, t.Kind, t.Money, t.Revision, days, Show(t.Selling), Show(t.Buying), open, result);
    }

    /// <summary>Das Lager, wenn der Spieler nah genug am Händler oder Tresen ist, um zu handeln.</summary>
    private TradeCamp? TradingCamp(PlayerSession s, int cellX, int cellZ)
    {
        if (s.Dead || Generator.TradeCampOfCell(cellX, cellZ) is not { } camp || !CampStands(camp)) return null;
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        bool near = (camp.Counter.Center - eye).Length <= TradeReach || (camp.Stand + new Vec3d(0, 1, 0) - eye).Length <= TradeReach;
        return near ? camp : null;
    }

    private void OpenTrade(PlayerSession s, int cellX, int cellZ)
    {
        if (TradingCamp(s, cellX, cellZ) is not { } camp) return;
        WatchOf(s.Id).Viewing = camp.Cell;
        s.Conn.Send(ViewOf(camp, TraderOf(camp), open: true, TradeViewMsg.None));
        s.Conn.Send(AuctionsFor(s, AuctionResult.None)); // TradeAuctionServer.cs
    }

    /// <summary>Rechtsklick auf den Tresen.</summary>
    internal bool TradeUse(int player, BlockPos pos, ushort block)
    {
        if (block != TradeIds.Counter || PlayerById(player) is not { } s) return false;
        if (Generator.TradeCampNear(pos.X, pos.Z, 0) is { } camp && camp.Counter == pos) OpenTrade(s, camp.CellX, camp.CellZ);
        return true;
    }

    internal void TradeReceive(int player, ContentMsg msg)
    {
        if (PlayerById(player) is not { } s) return;
        switch (msg)
        {
            case TradeRequestMsg m: OpenTrade(s, m.CellX, m.CellZ); break;
            case TradeDealMsg m: MakeDeal(s, m); break;
            case TreasureSketchMsg: ReadTreasureSketch(s); break;
            case AuctionActionMsg m: HandleAuction(s, m); break;
        }
    }

    private void MakeDeal(PlayerSession s, TradeDealMsg m)
    {
        var watch = WatchOf(s.Id);
        if (watch.Viewing != (m.CellX, m.CellZ)) return;
        if (TradingCamp(s, m.CellX, m.CellZ) is not { } camp)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Zu weit vom Händler entfernt."));
            return;
        }
        var t = TraderOf(camp);
        var result = m.Revision == t.Revision
            ? TradeRules.Deal(t, s.Inventory, m.Buys, m.Sells, _calendar.TotalDays * Farming.MinutesPerDay,
                stack => GiveOrDrop(s, stack, s.Position + new Vec3d(0, 1, 0), send: false)).Result
            : TradeResult.Stale;
        if (result == TradeResult.Done)
        {
            SendInventory(s);
            EmitSound(Sound.Pickup, camp.Counter.Center, 0.5f);
        }
        s.Conn.Send(ViewOf(camp, t, open: false, (byte)result));
        if (result != TradeResult.Done) return;
        foreach (var other in _players.Values) // wer mit demselben Händler am Tresen steht, sieht den neuen Stand
            if (other.Id != s.Id && _tradeWatch.TryGetValue(other.Id, out var w) && w.Viewing == camp.Cell && TradingCamp(other, camp.CellX, camp.CellZ) is not null)
                other.Conn.Send(ViewOf(camp, t, open: false, TradeViewMsg.None));
    }

    // ---------------- Schatzskizzen ----------------

    /// <summary>
    /// Eine Schatzskizze lesen: Sie verzeichnet die nächste alte Truhe guter Beute (ab 150 Blöcken), die noch keine Karte dieses Spielers genannt hat,
    /// und ist danach verbraucht. Findet sich keine, bleibt sie.
    /// </summary>
    private void ReadTreasureSketch(PlayerSession s)
    {
        if (s.Dead || s.Inventory.SelectedStack.Id != TradeIds.TreasureSketch) return;
        var from = s.Position.ToBlockPos();
        var watch = WatchOf(s.Id);
        if (Generator.TreasureNear(from.X, from.Z, watch.Treasures) is not { } at)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Die Skizze zeigt nichts, das du nicht schon kennst."));
            return;
        }
        watch.Treasures.Add(at);
        s.Inventory.SetSlot(s.Inventory.Selected, s.Inventory.SelectedStack.Count > 1 ? s.Inventory.SelectedStack.WithCount(s.Inventory.SelectedStack.Count - 1) : ItemStack.Empty);
        SendInventory(s);
        if (_info.Settings.AllowMap && s.Marks.Add(at, TraderLists.TreasureMark, MarkRules.ColorOf(MarkIcon.Chest), MarkIcon.Ruin, pinned: true) is { } mark)
            s.Conn.Send(new MarkChangedMsg(mark, false));
        int away = (int)System.Math.Round(System.Math.Sqrt((double)(at.X - from.X) * (at.X - from.X) + (double)(at.Z - from.Z) * (at.Z - from.Z)));
        string direction = Compass(at.X - from.X, at.Z - from.Z);
        s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Die Schatzskizze weist nach {direction}, etwa {away} Blöcke weit."));
    }

    private static string Compass(int dx, int dz)
    {
        double angle = System.Math.Atan2(dx, -dz); // 0 = Norden, im Uhrzeigersinn
        int eighth = (int)System.Math.Round(angle / (System.Math.PI / 4)) & 7;
        return new[] { "Norden", "Nordosten", "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten" }[eighth];
    }

    // ---------------- Speichern ----------------

    private sealed record SavedTrader(int X, int Z, TraderState State);

    private sealed record SavedTradeWorld(List<SavedTrader> Traders, AuctionHouse Auctions);

    private sealed record SavedTradePlayer(List<int[]> Camps, List<int[]> Treasures);

    internal JsonNode? SaveTraders() =>
        _traders.Count == 0 && _auctions.Untouched ? null
        : JsonSerializer.SerializeToNode(new SavedTradeWorld([.. _traders.Select(t => new SavedTrader(t.Key.Item1, t.Key.Item2, t.Value))], _auctions));

    internal void LoadTraders(JsonElement data)
    {
        _traders.Clear();
        // Vor dem Auktionshaus stand hier nur die Liste der Händler
        var world = data.ValueKind == JsonValueKind.Array ? new SavedTradeWorld(data.Deserialize<List<SavedTrader>>() ?? [], new AuctionHouse())
            : data.Deserialize<SavedTradeWorld>();
        _auctions = world?.Auctions ?? new AuctionHouse();
        _auctions.DropUnknown();
        foreach (var t in world?.Traders ?? [])
            if (t.State is { } state && Enum.IsDefined(state.Kind)) _traders[(t.X, t.Z)] = state;
    }

    internal JsonNode? SaveTradePlayer(int player) =>
        !_tradeWatch.TryGetValue(player, out var w) || w.Known.Count == 0 && w.Treasures.Count == 0 ? null
        : JsonSerializer.SerializeToNode(new SavedTradePlayer([.. w.Known.Select(c => new[] { c.Item1, c.Item2 })], [.. w.Treasures.Select(p => new[] { p.X, p.Y, p.Z })]));

    internal void LoadTradePlayer(int player, JsonElement data)
    {
        var w = WatchOf(player);
        var saved = data.Deserialize<SavedTradePlayer>();
        foreach (var c in saved?.Camps ?? [])
            if (c is [var x, var z]) w.Known.Add((x, z));
        foreach (var p in saved?.Treasures ?? [])
            if (p is [var x, var y, var z]) w.Treasures.Add(new BlockPos(x, y, z));
    }

    // ---------------- Für Tests und Probelauf ----------------

    /// <summary>Stand des Händlers einer Zelle, als Abbild; null, wenn dort keiner ist.</summary>
    public TraderState? TraderForTest(int cellX, int cellZ)
    {
        TraderState? copy = null;
        RunOnTick(() =>
        {
            if (Generator.TradeCampOfCell(cellX, cellZ) is { } camp)
                copy = JsonSerializer.Deserialize<TraderState>(JsonSerializer.Serialize(TraderOf(camp)));
        });
        return copy;
    }

    /// <summary>Kasse, Preise und Vorrat eines Händlers setzen (Tests, Probelauf).</summary>
    public void SetTraderForTest(int cellX, int cellZ, Action<TraderState> change) => RunOnTick(() =>
    {
        if (Generator.TradeCampOfCell(cellX, cellZ) is { } camp) change(TraderOf(camp));
    });
}
