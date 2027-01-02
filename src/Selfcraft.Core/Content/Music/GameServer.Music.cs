using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Music: wer gerade worauf spielt. Der Server kennt nur Stück, Rolle und Anfang und reicht freie Töne weiter, geprüft und begrenzt; klingen lässt es jedes Spiel
/// selbst. Plattenspieler stehen in GameServer.Music.Decks.cs, die Glocke in GameServer.Music.Bell.cs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Jemand spielt.</summary>
    private sealed class Performance
    {
        public required int Player { get; init; }
        public required InstrumentDef Def { get; init; }
        public required byte Piece { get; init; }
        public required Role Role { get; init; }
        public required int Group { get; init; }

        /// <summary>Takt, in dem das Stück begonnen hat (bei Mitspielenden der des Ersten).</summary>
        public required long Start { get; init; }
        public BlockPos? At { get; init; }
        public ushort Held { get; init; }

        /// <summary>Wer davon weiß.</summary>
        public HashSet<int> Told { get; } = [];

        /// <summary>So viele Töne darf er gerade noch anschlagen, und seit wann zählt das.</summary>
        public double Budget { get; set; } = Instruments.Burst;
        public long CountedAt { get; set; }

        public bool IsFree => Piece == PlayMsg.Free;
    }

    private readonly Dictionary<int, Performance> _performances = [];
    private int _musicGroups;

    private static BlockPos[] InFront(BlockPos main, ushort id)
    {
        var (dx, dz) = Facings.Dir(MusicRules.Facing(id));
        return [main.Offset(-dx, 0, -dz)];
    }

    /// <summary>Rechtsklick auf einen Block des Pakets (<see cref="MusicPack.UseBlock"/>).</summary>
    internal bool UseMusic(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (!MusicIds.Is(block) || PlayerById(player) is not { } s) return false;
        var part = MusicIds.Of(block).Kind.Part;
        switch (part)
        {
            case MusicPart.Stool or >= MusicPart.StoolNear: return !sneak && Sit(s, pos, block);
            case MusicPart.Gramophone or MusicPart.RecordPlayer: return UseDeck(s, pos, block, sneak);
            case MusicPart.TowerBell or MusicPart.BellRope or MusicPart.RopeEnd: return UseBell(s, pos, block, sneak);
            default: // das Fenster mit den Stücken öffnet das Spiel; hierher kommt es nur, wenn etwas fehlt
                if (sneak) return false;
                return Instruments.Of(MusicIds.StandsAs(block)!.Value).Seated && MusicRules.SeatBefore(_world, MusicIds.Main(pos, block), block) is null ? Reply(s, NoSeat) : true;
        }
    }

    private const string NoSeat = "Stell einen Hocker davor.";

    /// <summary>Jemand will spielen (<see cref="PlayMsg"/>).</summary>
    internal void StartPlaying(int player, byte piece, BlockPos? at)
    {
        if (PlayerById(player) is not { } s || s.Dead || Spectating(s) || piece != PlayMsg.Free && Scores.Of(piece) is null) return;
        Instrument kind;
        ushort held = 0;
        BlockPos? stands = null;
        if (at is { } pos)
        {
            ushort id = _world.GetBlock(pos);
            if (MusicIds.StandsAs(id) is not { } there || !InReach(s, pos)) return;
            (kind, stands) = (there, MusicIds.Main(pos, id));
            if (_performances.Values.Any(p => p.Player != player && p.At == stands)) { Reply(s, "Hier spielt schon jemand."); return; }
        }
        else
        {
            held = s.Inventory.SelectedStack.Id;
            if (MusicIds.HeldAs(held) is not { } own) return;
            kind = own;
        }
        var def = Instruments.Of(kind);
        if (Scores.Of(piece) is { } tune && !Arranger.Suits(tune, kind)) { Reply(s, $"{def.Name}: Dafür reicht der Umfang nicht."); return; }
        if (stands is { } main && !TakePlace(s, main, _world.GetBlock(main), def)) return;
        StopPlaying(player);

        // Wer neben einem Spielenden dasselbe Stück beginnt, spielt mit: gleicher Anfang, andere Stimme
        var mates = piece == PlayMsg.Free ? [] : _performances.Values.Where(p => p.Piece == piece && PlayerById(p.Player) is { } o && (o.Position - s.Position).Length <= Instruments.Together).ToList();
        int group = mates.Count > 0 ? mates.MinBy(m => m.Start)!.Group : ++_musicGroups;
        var band = mates.Where(m => m.Group == group).ToList();
        var made = new Performance
        {
            Player = player, Def = def, Piece = piece, Role = RoleOf(def, [.. band.Select(b => b.Role)]), Group = group, At = stands, Held = held,
            Start = band.Count > 0 ? band[0].Start : _tickCount + (piece == PlayMsg.Free ? 0 : (long)(Instruments.LeadIn * TicksPerSecond)), CountedAt = _tickCount,
        };
        _performances[player] = made;
        TellPerformance(made);
    }

    /// <summary>Welche Stimme ein Instrument übernimmt, wenn die anderen schon diese haben.</summary>
    internal static Role RoleOf(InstrumentDef def, IReadOnlyCollection<Role> others)
    {
        if (def.IsDrum) return Role.Beat;
        bool melody = others.Any(r => r is Role.Solo or Role.Lead);
        if (def.Chords) return melody ? Role.Accompany : Role.Solo;
        return !melody || others.Count(r => r == Role.Lead) < others.Count(r => r == Role.Second) ? Role.Lead : Role.Second;
    }

    /// <summary>An Klavier und Harfe setzt er sich auf den Hocker, vor die Basstrommel tritt er hin. Falsch: Es geht nicht, und er weiß, warum.</summary>
    private bool TakePlace(PlayerSession s, BlockPos main, ushort id, InstrumentDef def)
    {
        if (def.Seated)
        {
            if (MusicRules.SeatBefore(_world, main, id) is not { } seat) { Reply(s, NoSeat); return false; }
            if (s.Chair?.At != seat)
            {
                Sit(s, seat, _world.GetBlock(seat));
                if (s.Chair?.At != seat) return false; // dort sitzt schon jemand, oder über ihm ist kein Platz: Er hat es gelesen
            }
            return true;
        }
        var front = InFront(main, id)[0];
        var (dx, dz) = Facings.Dir(MusicRules.Facing(id));
        var feet = new Vec3d(main.X + 0.5 - dx * MusicMotion.DrumStand, main.Y, main.Z + 0.5 - dz * MusicMotion.DrumStand);
        if (s.Carried || PlayerBody.Collides(_world, feet) || !Chiseled.Supports(_world, front.Offset(0, -1, 0))) { Reply(s, "Vor der Trommel ist kein Platz."); return false; }
        if (s.Chair is not null) LeaveChair(s);
        ShiftTo(s, feet);
        s.Conn.Send(new TeleportMsg(feet));
        return true;
    }

    internal void StopPlaying(int player)
    {
        if (!_performances.Remove(player, out var p)) return;
        EndTakes(p);
        foreach (int id in p.Told) PlayerById(id)?.Conn.Send(new PerformMsg(player, false));
    }

    private Vec3d? StageOf(Performance p) => p.At?.Center ?? PlayerById(p.Player)?.Position;

    private void TellPerformance(Performance p)
    {
        if (StageOf(p) is not { } stage) return;
        foreach (var o in _players.Values)
        {
            double far = (o.Position - stage).Length;
            if (p.Told.Contains(o.Id) ? far > Instruments.Hearing + 24 : far > Instruments.Hearing + 8) { if (p.Told.Remove(o.Id)) o.Conn.Send(new PerformMsg(p.Player, false)); continue; }
            if (p.Told.Add(o.Id))
                o.Conn.Send(new PerformMsg(p.Player, true, (byte)p.Def.Kind, p.Piece, (byte)p.Role, p.Group, (int)((_tickCount - p.Start) * 1000 / TicksPerSecond), p.At));
        }
    }

    /// <summary>Frei gespielte Töne (<see cref="StrokesMsg"/>): geprüft, begrenzt und an alle anderen in Hörweite weitergereicht.</summary>
    internal void TakeStrokes(int player, KeyStroke[] strokes)
    {
        if (!_performances.TryGetValue(player, out var p) || !p.IsFree || PlayerById(player) is not { } s) return;
        p.Budget = System.Math.Min(Instruments.Burst, p.Budget + (_tickCount - p.CountedAt) * Instruments.PerSecond / TicksPerSecond);
        p.CountedAt = _tickCount;
        var good = new List<KeyStroke>(strokes.Length);
        foreach (var k in strokes)
        {
            if (!p.Def.Plays(k.Note) || k.Force > 127) continue;
            if (k.Force > 0 && (p.Budget -= 1) < 0) { p.Budget = 0; continue; } // zu viele: Der Rest verfällt, das Loslassen zählt immer
            good.Add(k);
        }
        if (good.Count == 0) return;
        var msg = new StrokesMsg(player, [.. good]);
        foreach (int id in p.Told) if (id != player) PlayerById(id)?.Conn.Send(msg);
        RecordStrokes(p, s, good);
    }

    /// <summary>Die Handglocke in der Hand.</summary>
    internal void ShakeHandBell(int player)
    {
        if (PlayerById(player) is not { } s || s.Dead || s.Inventory.SelectedStack.Id != MusicIds.HandBell || _tickCount < _handBellAt.GetValueOrDefault(player)) return;
        _handBellAt[player] = _tickCount + TicksPerSecond / 4;
        EmitSound(Sound.HandBell, s.Position + new Vec3d(0, 1.2, 0), 1, 0.985f + 0.03f * (float)Random.Shared.NextDouble());
        foreach (var o in _players.Values) if (o.Id != s.Id && (o.Position - s.Position).Length < 64) o.Conn.Send(new PerformMsg(player, true, HandBellShake));
    }

    /// <summary>In <see cref="PerformMsg.Instrument"/>: kein Spiel, nur einmal mit der Handglocke geschüttelt.</summary>
    public const byte HandBellShake = 200;

    private readonly Dictionary<int, long> _handBellAt = [];

    /// <summary>Jeden Takt (<see cref="MusicPack.Tick"/>).</summary>
    internal void MusicTick()
    {
        if (_catchingUp) return;
        foreach (var p in _performances.Values.ToList())
        {
            if (!StillPlays(p)) { StopPlaying(p.Player); continue; }
            if ((_tickCount + p.Player) % (TicksPerSecond / 2) == 0) TellPerformance(p);
        }
        TickDecks();
        TickBells();
    }

    private bool StillPlays(Performance p)
    {
        if (PlayerById(p.Player) is not { } s || s.Dead) return false;
        if (Scores.Of(p.Piece) is { } tune && (_tickCount - p.Start) / (double)TicksPerSecond >= Arranger.Seconds(tune)) return false;
        if (p.At is not { } at) return s.Inventory.SelectedStack.Id == p.Held;
        if (MusicIds.StandsAs(_world.GetBlock(at)) != p.Def.Kind) return false;
        return p.Def.Seated ? s.Chair is { } chair && (chair.At.Center - at.Center).Length < MusicRules.Leash : (s.Position - at.Center).Length < MusicRules.Leash;
    }

    internal void ForgetMusic(int player)
    {
        StopPlaying(player);
        _handBellAt.Remove(player);
        foreach (var p in _performances.Values) p.Told.Remove(player);
        foreach (var d in _decks.Values) d.Told.Remove(player);
    }

    /// <summary>Was ein Spieler gerade spielt, für Prüfungen.</summary>
    public (Instrument Kind, byte Piece, Role Role, int Group, long Start)? PlayingForTest(int player) => _performances.TryGetValue(player, out var p) ? (p.Def.Kind, p.Piece, p.Role, p.Group, p.Start) : null;

    // ---------------- Setzen und Abbauen ----------------

    private ushort? MusicPlaceFor(PlayerSession s, BlockPos pos, ushort item, out string refusal)
    {
        refusal = "";
        int look = Doors.FacingFromYaw(s.Yaw);
        var kind = MusicIds.Of(item).Kind;
        if (kind.Part == MusicPart.BellRope)
        {
            var above = _world.GetBlock(pos.Offset(0, 1, 0));
            if (HangsRope(above)) return MusicIds.Make(MusicPart.RopeEnd, MusicIds.Of(above).Facing);
            refusal = "Das Seil hängt an der Turmglocke oder an einem Stück Seil darüber.";
            return null;
        }
        if (kind.Part == MusicPart.Stool) return MusicRules.StoolAt(_world, pos, look);
        if (kind.Part != MusicPart.TowerBell && !Chiseled.Supports(_world, pos.Offset(0, -1, 0))) { refusal = $"{kind.Name}: braucht festen Boden."; return null; }
        foreach (var (at, _) in MusicIds.CellsOf(pos, kind.Part, look))
        {
            if (at == pos) continue;
            if (!FlatFree(at) || SomeoneIn(at, item)) refusal = kind.High > 1 ? $"{kind.Name}: Darüber muss ein Block frei sein." : $"{kind.Name}: Rechts daneben muss ein Block frei sein.";
            else if (at.Y == pos.Y && !Chiseled.Supports(_world, at.Offset(0, -1, 0))) refusal = $"{kind.Name}: braucht festen Boden.";
            if (refusal.Length > 0) return null;
        }
        return MusicIds.Make(kind.Part, look);
    }

    private static bool HangsRope(ushort above) => MusicIds.IsPart(above, MusicPart.TowerBell) && MusicIds.IsMain(above) || MusicIds.IsPart(above, MusicPart.BellRope) || MusicIds.IsPart(above, MusicPart.RopeEnd);

    private void MusicPlaced(BlockPos pos, ushort id)
    {
        if (!MusicIds.Is(id)) return;
        var spot = MusicIds.Of(id);
        if (spot.Kind.Part == MusicPart.RopeEnd)
        {
            var above = pos.Offset(0, 1, 0);
            if (MusicIds.IsPart(_world.GetBlock(above), MusicPart.RopeEnd)) SetSteamBlock(above, MusicIds.Make(MusicPart.BellRope, spot.Facing));
            return;
        }
        foreach (var (at, cell) in MusicIds.CellsOf(pos, spot.Kind.Part, spot.Facing)) if (at != pos) SetSteamBlock(at, cell);
        MoveStools(pos, spot);
    }

    /// <summary>Hocker vor dem Instrument rücken heran, wenn es kommt, und wieder ab, wenn es geht.</summary>
    private void MoveStools(BlockPos main, MusicSpot spot)
    {
        if (spot.Kind.Part is not (MusicPart.Harp or MusicPart.Piano)) return;
        var (dx, dz) = Facings.Dir(spot.Facing);
        foreach (var (at, _) in MusicIds.CellsOf(main, spot.Kind.Part, spot.Facing))
        {
            var p = at.Offset(-dx, 0, -dz);
            ushort there = _world.GetBlock(p);
            if (MusicIds.IsStool(there) && MusicRules.StoolAt(_world, p, MusicIds.Of(there).Facing) is var want && want != there) SetSteamBlock(p, want);
        }
    }

    /// <summary>Nach dem Abbau: die übrigen Felder gehen mit, loses Seil fällt, und was darauf lief, ist still.</summary>
    private void RemoveMusicPartner(BlockPos pos, ushort removed)
    {
        if (!MusicIds.Is(removed)) return;
        var spot = MusicIds.Of(removed);
        if (spot.Kind.Part is MusicPart.BellRope or MusicPart.RopeEnd)
        {
            var above = pos.Offset(0, 1, 0);
            if (MusicIds.IsPart(_world.GetBlock(above), MusicPart.BellRope)) SetSteamBlock(above, MusicIds.Make(MusicPart.RopeEnd, spot.Facing));
            DropRopeBelow(pos);
            return;
        }
        var main = MusicIds.Main(pos, removed);
        foreach (var (at, cell) in MusicIds.CellsOf(main, spot.Kind.Part, spot.Facing))
            if (at != pos && _world.GetBlock(at) == cell) SetSteamBlock(at, BlockIds.Air);
        MoveStools(main, spot);
        if (MusicIds.IsPlayer(removed)) ForgetDeck(main);
        if (spot.Kind.Part == MusicPart.TowerBell) { _hourBells.Remove(main); DropRopeBelow(main); }
    }

    private void DropRopeBelow(BlockPos pos)
    {
        int n = 0;
        for (var p = pos.Offset(0, -1, 0); MusicIds.IsPart(_world.GetBlock(p), MusicPart.BellRope) || MusicIds.IsPart(_world.GetBlock(p), MusicPart.RopeEnd); p = p.Offset(0, -1, 0), n++) SetSteamBlock(p, BlockIds.Air);
        if (n > 0) DropFromBlock(pos.Offset(0, -1, 0), new ItemStack(MusicIds.Block(MusicPart.BellRope), n));
    }
}
