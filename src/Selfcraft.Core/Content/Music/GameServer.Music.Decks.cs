using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Plattenspieler. Die Platte liegt im Behälter des Blocks; ob sie läuft, wie weit sie ist und wie viel Feder noch da ist, steht hier. Das Grammophon zieht man mit der
/// Kurbel auf, der elektrische hängt am Strom. Eine leere Platte nimmt auf, was in der Nähe gespielt wird.
/// </summary>
public sealed partial class GameServer
{
    private sealed class Deck(BlockPos at)
    {
        public BlockPos At { get; } = at;
        public DeckState State { get; set; }
        public double Elapsed { get; set; }
        public double Spring { get; set; }
        public bool Powered { get; set; }
        public HashSet<int> Told { get; } = [];
        public List<DiscTake> Takes { get; } = [];
        public int Notes { get; set; }
    }

    /// <summary>Was ein Spielender gerade auf eine Platte bringt.</summary>
    private sealed class DiscTake(Performance by)
    {
        public Performance By { get; } = by;
        public double From { get; init; }
        public double To { get; set; } = -1;

        /// <summary>Uhr des Spielers bei null Sekunden auf der Platte (Millisekunden); aus dem ersten Ton.</summary>
        public double? Zero { get; set; }
        public List<PlayedNote> Notes { get; } = [];
        public Dictionary<byte, (double At, byte Force)> Down { get; } = [];

        public void Release(byte note, double at)
        {
            if (Down.Remove(note, out var d)) Notes.Add(new((float)d.At, (float)System.Math.Max(0.05, at - d.At), note, d.Force));
        }
    }

    private readonly Dictionary<BlockPos, Deck> _decks = [];
    private readonly SortedDictionary<int, byte[]> _records = [];
    private readonly Dictionary<int, Recording> _openRecords = [];

    private Deck DeckAt(BlockPos pos) => _decks.TryGetValue(pos, out var d) ? d : _decks[pos] = new Deck(pos);

    private ItemStack DiscOn(BlockPos pos) => ContainerAt(pos) is { Kind: MusicIds.PlayerKind } c ? c.Slots[0] : ItemStack.Empty;

    /// <summary>Wie lange diese Platte läuft; 0: nichts darauf.</summary>
    internal double DiscSeconds(ItemStack disc) => MusicIds.IsTuneDisc(disc.Id) ? MusicRules.Seconds((Tune)(disc.Id - MusicIds.DiscFirst))
        : disc.Id == MusicIds.BlankDisc ? Recording.MostSeconds : disc.Id == MusicIds.OwnDisc && RecordOf(disc.Extra) is { } r ? r.Seconds : 0;

    private Recording? RecordOf(int number)
    {
        if (_openRecords.TryGetValue(number, out var open)) return open;
        return _records.TryGetValue(number, out var data) && Recording.Unpack(data) is { } read ? _openRecords[number] = read : null;
    }

    private bool UseDeck(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        if (ContainerAt(pos) is not { } c) return true;
        var deck = DeckAt(pos);
        var held = s.Inventory.SelectedStack;
        if (MusicIds.IsDisc(held.Id))
        {
            StopDeck(deck);
            var old = c.Slots[0];
            c.Slots[0] = held.WithCount(1);
            s.Inventory.Take(s.Inventory.Selected, 1);
            // die alte kommt nicht wieder in die Hand, sonst legte der nächste Griff sie gleich zurück
            if (!old.IsEmpty && s.Inventory.Add(old, 0, s.Inventory.Size, skip: s.Inventory.Selected) > 0) GiveOrDrop(s, old, pos.Center, send: false);
            SendInventory(s);
            EmitPut(held.Id, pos.Center);
            if (MusicIds.IsPowered(block) && deck.Powered && held.Id != MusicIds.BlankDisc) StartDeck(s, deck, block);
            return true;
        }
        if (sneak)
        {
            if (!held.IsEmpty) return false;
            StopDeck(deck);
            if (c.Slots[0].IsEmpty) return true;
            GiveOrDrop(s, c.Slots[0], pos.Center);
            c.Slots[0] = ItemStack.Empty;
            EmitPut(MusicIds.BlankDisc, pos.Center, taken: true);
            return true;
        }
        if (MusicIds.IsPowered(block))
        {
            if (deck.State != DeckState.Still) StopDeck(deck, s);
            else if (!deck.Powered) return Reply(s, $"{MusicIds.Of(block).Kind.Name}: kein Strom.");
            else StartDeck(s, deck, block);
            return true;
        }
        // Grammophon: jeder Zug an der Kurbel bringt eine Minute; ist die Feder voll, hebt der nächste Griff die Nadel ab oder setzt sie auf
        bool full = deck.Spring > MusicRules.SpringFull - MusicRules.SpringPull / 2;
        if (!full)
        {
            deck.Spring = System.Math.Min(MusicRules.SpringFull, deck.Spring + MusicRules.SpringPull);
            EmitSound(Sound.RollCrank, pos.Center, 0.7f, 1.25f);
        }
        if (deck.State == DeckState.Still) StartDeck(s, deck, block);
        else if (full) StopDeck(deck, s);
        else TellDeck(deck, again: true);
        return true;
    }

    private void StartDeck(PlayerSession? s, Deck deck, ushort block)
    {
        var disc = DiscOn(deck.At);
        if (disc.IsEmpty) { if (s is not null) Reply(s, "Es liegt keine Platte auf."); return; }
        if (DiscSeconds(disc) <= 0) { if (s is not null) Reply(s, "Die Platte ist zerkratzt, es ist nichts mehr zu hören."); return; }
        deck.State = disc.Id == MusicIds.BlankDisc ? DeckState.Records : DeckState.Plays;
        deck.Elapsed = 0;
        deck.Takes.Clear();
        deck.Notes = 0;
        EmitSound(Sound.SwitchClick, deck.At.Center, 0.5f, 0.8f);
        TellDeck(deck, again: true);
        if (deck.State != DeckState.Records) return;
        if (s is not null) Reply(s, $"Die Platte nimmt auf, was in der Nähe gespielt wird, höchstens {Recording.MostSeconds / 60:0} Minuten. Noch ein Griff beendet die Aufnahme.");
    }

    private void StopDeck(Deck deck, PlayerSession? by = null)
    {
        if (deck.State == DeckState.Still) return;
        bool recorded = deck.State == DeckState.Records;
        deck.State = DeckState.Still;
        if (recorded) FinishRecord(deck, by);
        TellDeck(deck, again: true);
    }

    private void ForgetDeck(BlockPos pos)
    {
        if (!_decks.Remove(pos, out var deck)) return;
        deck.State = DeckState.Still;
        TellDeck(deck, again: true);
    }

    private void TellDeck(Deck deck, bool again = false)
    {
        foreach (var o in _players.Values)
        {
            double far = (o.Position - deck.At.Center).Length;
            bool knows = deck.Told.Contains(o.Id);
            if (far > MusicRules.DeckHearing + (knows ? 32 : 16)) { if (deck.Told.Remove(o.Id)) o.Conn.Send(new DeckMsg(deck.At, DeckState.Still)); continue; }
            if (!knows && deck.State == DeckState.Still) continue;
            if (knows && !again) continue;
            var disc = deck.State == DeckState.Still ? ItemStack.Empty : DiscOn(deck.At);
            deck.Told.Add(o.Id);
            o.Conn.Send(new DeckMsg(deck.At, deck.State, disc.Id, disc.Id == MusicIds.OwnDisc ? disc.Extra : 0, (uint)(deck.Elapsed * 1000),
                MusicIds.IsPowered(_world.GetBlock(deck.At)) ? ushort.MaxValue : (ushort)System.Math.Ceiling(deck.Spring)));
        }
        if (deck.State == DeckState.Still) deck.Told.Clear();
    }

    private void TickDecks()
    {
        foreach (var deck in _decks.Values.ToList())
        {
            if (deck.State == DeckState.Still) continue;
            ushort block = _world.GetBlock(deck.At);
            if (!MusicIds.IsPlayer(block)) { if (_world.IsLoaded(deck.At.X, deck.At.Y, deck.At.Z)) ForgetDeck(deck.At); continue; }
            double dt = 1.0 / TicksPerSecond;
            if (MusicIds.IsPowered(block))
            {
                if (!deck.Powered) { StopDeck(deck); continue; }
                deck.Elapsed += dt;
            }
            else
            {
                deck.Elapsed += dt * MusicRules.Pace(deck.Spring);
                deck.Spring = System.Math.Max(0, deck.Spring - dt);
                if (deck.Spring <= 0) { StopDeck(deck); continue; }
            }
            if (deck.State == DeckState.Records) Listen(deck);
            if (deck.Elapsed >= DiscSeconds(DiscOn(deck.At))) StopDeck(deck);
            else if (_tickCount % (TicksPerSecond / 2) == 3) TellDeck(deck);
        }
    }

    private double DeckDraw(BlockPos p) => _decks.TryGetValue(p, out var d) && d.State != DeckState.Still ? MusicRules.DeckWatts : MusicRules.DeckIdleWatts;

    private void ServeDeck(BlockPos p, GridShare share) => DeckAt(p).Powered = share.Enough;

    // ---------------- Aufnehmen ----------------

    /// <summary>Wer in der Nähe spielt, kommt auf die Platte; wer weggeht oder aufhört, ist bis dahin darauf.</summary>
    private void Listen(Deck deck)
    {
        foreach (var p in _performances.Values)
        {
            bool near = StageOf(p) is { } stage && (stage - deck.At.Center).Length <= MusicRules.RecordReach;
            var take = deck.Takes.LastOrDefault(t => t.By == p && t.To < 0);
            if (near && take is null && deck.Takes.Count < Recording.MostTracks) deck.Takes.Add(new DiscTake(p) { From = deck.Elapsed });
            else if (!near && take is not null) EndTake(take, deck);
        }
    }

    private static void EndTake(DiscTake take, Deck deck)
    {
        take.To = deck.Elapsed;
        foreach (byte note in take.Down.Keys.ToList()) take.Release(note, deck.Elapsed);
    }

    private void EndTakes(Performance p)
    {
        foreach (var deck in _decks.Values)
            foreach (var t in deck.Takes) if (t.By == p && t.To < 0) EndTake(t, deck);
    }

    private void RecordStrokes(Performance p, PlayerSession s, List<KeyStroke> strokes)
    {
        foreach (var deck in _decks.Values)
        {
            if (deck.State != DeckState.Records || deck.Takes.LastOrDefault(t => t.By == p && t.To < 0) is not { } take) continue;
            take.Zero ??= strokes[0].At - deck.Elapsed * 1000;
            foreach (var k in strokes)
            {
                double at = System.Math.Clamp((k.At - take.Zero.Value) / 1000, take.From, deck.Elapsed + 1); // die Uhr des Spielers, aber nie weit neben der Platte
                take.Release(k.Note, at);
                if (k.Force == 0 || deck.Notes >= Recording.MostNotes) continue;
                deck.Notes++;
                take.Down[k.Note] = (at, k.Force);
            }
        }
    }

    private void FinishRecord(Deck deck, PlayerSession? by)
    {
        if (ContainerAt(deck.At) is not { } c || c.Slots[0].Id != MusicIds.BlankDisc) return;
        foreach (var t in deck.Takes) if (t.To < 0) EndTake(t, deck);
        var tracks = deck.Takes.Where(t => t.By.IsFree ? t.Notes.Count > 0 : t.To - t.From > 1).Select(t => new RecordTrack(t.By.Def.Kind, t.By.Piece, t.By.Role,
            t.By.IsFree ? 0 : (float)(t.From - StartedBefore(t, deck)), (float)t.From, (float)t.To, [.. t.Notes.OrderBy(n => n.Start)])).ToArray();
        deck.Takes.Clear();
        if (tracks.Length == 0) { if (by is not null) Reply(by, "Niemand hat gespielt, die Platte ist leer geblieben."); return; }
        if (_records.Count >= Recording.MostRecords) { if (by is not null) Reply(by, "Mehr bespielte Platten merkt sich diese Welt nicht."); return; }
        int number = _records.Count == 0 ? 1 : _records.Keys.Max() + 1;
        var made = new Recording { By = by?.Name ?? "", Seconds = (float)System.Math.Clamp(deck.Elapsed + 0.8, 1, Recording.MostSeconds), Tracks = tracks };
        (_records[number], _openRecords[number]) = (made.Pack(), made);
        c.Slots[0] = new ItemStack(MusicIds.OwnDisc, 1, Extra: number);
        if (by is not null) Reply(by, $"Die Platte ist bespielt: {(int)made.Seconds / 60}:{(int)made.Seconds % 60:00} Minuten.");
    }

    /// <summary>Wie lange das Stück schon lief, als die Aufnahme ihn zu hören begann.</summary>
    private double StartedBefore(DiscTake t, Deck deck) => (_tickCount - t.By.Start) / (double)TicksPerSecond - (deck.Elapsed - t.From);

    internal void SendRecord(int player, int number)
    {
        if (PlayerById(player) is { } s && _records.TryGetValue(number, out var data) && _decks.Values.Any(d => d.Told.Contains(player) && DiscOn(d.At) is { Id: MusicIds.OwnDisc } disc && disc.Extra == number))
            s.Conn.Send(new DiscMsg(number, data));
    }

    public (DeckState State, double Elapsed, double Spring, ItemStack Disc)? DeckForTest(BlockPos pos) => _decks.TryGetValue(pos, out var d) ? (d.State, d.Elapsed, d.Spring, DiscOn(pos)) : null;
    public Recording? RecordForTest(int number) => RecordOf(number);

    // ---------------- Spielstand ----------------

    internal JsonNode? SaveMusic()
    {
        var records = new JsonArray([.. _records.Select(r => (JsonNode)new JsonObject { ["n"] = r.Key, ["data"] = Convert.ToBase64String(r.Value) })]);
        var springs = new JsonArray([.. _decks.Values.Where(d => d.Spring > 0).Select(d => (JsonNode)new JsonArray(d.At.X, d.At.Y, d.At.Z, System.Math.Round(d.Spring, 1)))]);
        var bells = new JsonArray([.. _hourBells.Select(b => (JsonNode)new JsonArray(b.Key.X, b.Key.Y, b.Key.Z, b.Value.X, b.Value.Y, b.Value.Z))]);
        return records.Count + springs.Count + bells.Count == 0 ? null : new JsonObject { ["records"] = records, ["springs"] = springs, ["bells"] = bells };
    }

    internal void LoadMusic(JsonElement data)
    {
        if (data.TryGetProperty("records", out var records))
            foreach (var r in records.EnumerateArray()) _records[r.GetProperty("n").GetInt32()] = r.GetProperty("data").GetBytesFromBase64();
        if (data.TryGetProperty("springs", out var springs))
            foreach (var d in springs.EnumerateArray()) DeckAt(new BlockPos(d[0].GetInt32(), d[1].GetInt32(), d[2].GetInt32())).Spring = d[3].GetDouble();
        if (data.TryGetProperty("bells", out var bells))
            foreach (var b in bells.EnumerateArray()) _hourBells[new BlockPos(b[0].GetInt32(), b[1].GetInt32(), b[2].GetInt32())] = new BlockPos(b[3].GetInt32(), b[4].GetInt32(), b[5].GetInt32());
    }
}
