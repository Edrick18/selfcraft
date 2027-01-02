using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Kegelbahn: Der Server rechnet jeden Wurf im Takt mit, wertet ihn und lässt die Maschine aufstellen, wenn eine da ist.</summary>
public sealed partial class GameServer
{
    private sealed record BowlThrow(PinFall Fall, string Name, int Before, Lane Lane);

    private readonly Dictionary<BlockPos, BowlThrow> _throws = [];

    /// <summary>Kegelstände, an denen die Maschine gleich aufstellt: zu welchem Takt, und ab wann wieder geworfen werden darf.</summary>
    private readonly Dictionary<BlockPos, long> _resetAt = [], _readyAt = [];

    /// <summary>Kugeln auf dem Rückweg unter der Bahn.</summary>
    private readonly List<(long At, BlockPos Rack, BlockPos Deck)> _returning = [];

    /// <summary>Stand der Versorgung je Aufstellmaschine mit Motor.</summary>
    private readonly Dictionary<BlockPos, bool> _setterMotors = [];

    /// <summary>So lange (Sekunden) wartet die Maschine, und so lange hebt und senkt sie die Kegel.</summary>
    public const double SetterPause = 1.3, SetterSeconds = 4;

    /// <summary>Verbrauch der Maschine mit Motor: im Lauf und wartend (Watt).</summary>
    public const double SetterWatts = 180, SetterIdleWatts = 6;

    private long Later(double seconds) => _tickCount + (long)(seconds * TicksPerSecond);

    private void Bowl(PlayerSession s, float power, float yaw)
    {
        var held = s.Inventory.SelectedStack;
        if (held.Id != GameIds.Ball || !float.IsFinite(power) || !float.IsFinite(yaw)) return;
        if (Lanes.Before(_world, s.Position, yaw, out string problem) is not { } lane) { Reply(s, problem); return; }
        if (!InRange(s, lane.Start) || !MayHandle(s, lane.Start.Center, ClaimRight.Use) || ContainerAt(lane.Deck) is not { } c) return;
        if (_throws.ContainsKey(lane.Deck)) { Reply(s, "Auf der Bahn rollt noch eine Kugel."); return; }
        if (_resetAt.ContainsKey(lane.Deck) || _readyAt.TryGetValue(lane.Deck, out long ready) && ready > _tickCount) { Reply(s, "Die Kegel werden gerade aufgestellt."); return; }
        var state = PinDeckState.Unpack(c.Game);
        if (state.Standing == 0) { Reply(s, "Es steht kein Kegel mehr. Ein Rechtsklick auf den Kegelstand stellt alle auf."); return; }
        var (side, distance, sideways, forward) = Lanes.Launch(lane, s.Position, yaw, power, NoSpreadForTest ? 0 : _rng.NextDouble() + _rng.NextDouble() - 1);
        int room = Array.FindIndex(c.Slots, x => x.IsEmpty);
        if (room < 0) { Reply(s, "Im Kugelfang liegen schon vier Kugeln. Ein Rechtsklick nimmt sie heraus."); return; }
        c.Slots[room] = s.Inventory.Take(s.Inventory.Selected, 1); // dort landet sie, und dort überlebt sie auch ein Speichern mitten im Wurf
        SendInventory(s);
        var fall = new PinFall(state.Pins);
        fall.Throw(side, distance, sideways, forward);
        _throws[lane.Deck] = new BowlThrow(fall, s.Name, state.Standing, lane);
        SendToAll(new BowlThrowMsg(lane.Deck, (byte)lane.Facing, s.Id, side, distance, sideways, forward));
    }

    internal void TickGames()
    {
        foreach (var (deck, t) in _throws.ToList())
        {
            t.Fall.Run((int)System.Math.Round(Dt / PinFall.StepSeconds));
            if (!t.Fall.Done) continue;
            _throws.Remove(deck);
            if (_containers.GetValueOrDefault(deck) is { Kind: GameIds.BowlingKind } c) EndThrow(c, t);
        }
        foreach (var (deck, at) in _resetAt.ToList())
        {
            if (at > _tickCount) continue;
            _resetAt.Remove(deck);
            if (_containers.GetValueOrDefault(deck) is { Kind: GameIds.BowlingKind } c && SetterOver(deck)) SetByMachine(c);
        }
        for (int i = _returning.Count - 1; i >= 0; i--)
        {
            var r = _returning[i];
            if (r.At > _tickCount) continue;
            _returning.RemoveAt(i);
            if (_containers.GetValueOrDefault(r.Deck) is not { Kind: GameIds.BowlingKind } from) continue;
            int ball = Array.FindLastIndex(from.Slots, x => !x.IsEmpty);
            var to = GameIds.IsRack(_world.GetBlock(r.Rack)) ? ContainerAt(r.Rack) : null;
            int free = to is null ? -1 : Array.FindIndex(to.Slots, x => x.IsEmpty);
            if (ball < 0) continue;
            if (free < 0) { ShowPit(from); continue; } // der Kasten ist voll oder weg: Sie bleibt im Fang
            to!.Slots[free] = from.Slots[ball];
            from.Slots[ball] = ItemStack.Empty;
            ShowBalls(to);
            EmitSound(Sound.WoodTap, r.Rack.Center, 1, 0.7f);
        }
    }

    private void EndThrow(BlockContainer c, BowlThrow t)
    {
        var pins = t.Fall.Poses();
        var state = PinDeckState.Unpack(c.Game) with { Pins = pins, News = DeckNews.Thrown };
        int fell = System.Math.Max(0, t.Before - state.Standing);
        bool wreath = fell == 8 && t.Before == 9 && PinFall.Stands(pins[PinFall.King]);
        WriteScore(c.Pos, t.Name, false, (byte)(fell | (wreath ? ScoreLine.Wreath : 0) | (fell == 0 && t.Fall.InGutter ? ScoreLine.Gutter : 0)));
        bool machine = SetterOver(c.Pos);
        if (machine && RackBy(t.Lane) is { } rack) _returning.Add((Later(1.5 + t.Lane.Length * 0.35), rack, c.Pos));
        if (machine) _resetAt[c.Pos] = Later(SetterPause);
        StoreGame(c, (state with { Balls = BallsInPit(c) }).Pack());
    }

    /// <summary>Kugeln, die im Fang liegen, ohne die rollende und ohne die auf dem Rückweg.</summary>
    private int BallsInPit(BlockContainer c) => System.Math.Max(0, c.Slots.Count(x => !x.IsEmpty) - _returning.Count(r => r.Deck == c.Pos) - (_throws.ContainsKey(c.Pos) ? 1 : 0));

    private void ShowPit(BlockContainer c) => StoreGame(c, (PinDeckState.Unpack(c.Game) with { Balls = BallsInPit(c), News = DeckNews.Rest }).Pack());

    /// <summary>Kugelkasten am Anfang der Bahn: höchstens zwei Blöcke daneben, auf ihrer Höhe.</summary>
    private BlockPos? RackBy(Lane lane)
    {
        var (wx, wz) = lane.Way;
        for (int ahead = 0; ahead <= 3; ahead++)
            foreach (int along in (int[])[ahead, -ahead])
                foreach (int side in (int[])[1, -1, 2, -2])
                {
                    var p = lane.Start.Offset(wx * along - wz * side, 0, wz * along + wx * side);
                    if (GameIds.IsRack(_world.GetBlock(p))) return p;
                }
        return null;
    }

    // ---------------- Aufstellen ----------------

    /// <summary>Steht über dem Kegelstand eine Maschine, die gerade Kraft hat?</summary>
    private bool SetterOver(BlockPos deck) => SetterRuns(deck.Offset(0, 1, 0));

    private bool SetterRuns(BlockPos p) => _world.GetBlock(p) is var id && (GameIds.HasShaft(id) ? WorksRate(p) > 0.25 : GameIds.IsPowered(id) && _setterMotors.GetValueOrDefault(p));

    private double SetterUse(BlockPos p) => _readyAt.TryGetValue(p.Offset(0, -1, 0), out long ready) && ready > _tickCount ? SetterWatts : SetterIdleWatts;

    private void ServeSetter(BlockPos p, GridShare share) => _setterMotors[p] = share.Enough;

    /// <summary>In die Vollen kommen alle neun wieder hin; beim Abräumen gehen nur die gefallenen weg, bis keiner mehr steht.</summary>
    private void SetByMachine(BlockContainer c)
    {
        var state = PinDeckState.Unpack(c.Game);
        bool clear = BoardNear(c.Pos) is { } board && ScoreSheet.Unpack(board.Game).Mode == BowlMode.Clear && state.Standing > 0;
        StoreGame(c, (state with { Pins = clear ? Cleared(state.Pins) : PinFall.AllUpright(), News = DeckNews.ByMachine }).Pack());
        _readyAt[c.Pos] = Later(SetterSeconds);
        EmitSound(Sound.HullKnock, c.Pos.Center + new Vec3d(0, 1, 0), 0.6f, 1.2f);
    }

    /// <summary>Gefallene weg, stehende genau auf ihren Platz.</summary>
    private static PinPose[] Cleared(PinPose[] pins) => [.. pins.Select((p, i) => PinFall.Stands(p) ? PinFall.Upright(i) : p with { Away = true })];

    /// <summary>Von Hand: erst räumt man die gefallenen weg, dann (oder mit Umschalt gleich) stellt man alle neun auf.</summary>
    private bool UseDeck(PlayerSession s, BlockPos pos, bool sneak)
    {
        if (ContainerAt(pos) is not { } c) return true;
        if (_throws.ContainsKey(pos)) return Reply(s, "Auf der Bahn rollt noch eine Kugel.");
        if (_resetAt.ContainsKey(pos) || _readyAt.TryGetValue(pos, out long ready) && ready > _tickCount) return Reply(s, "Die Kegel werden gerade aufgestellt.");
        var state = PinDeckState.Unpack(c.Game);
        if (state.Standing == PinFall.Pins && state.Pins.Select((p, i) => p == PinFall.Upright(i)).All(x => x)) return true;
        bool clear = !sneak && state is { Lying: > 0, Standing: > 0 };
        StoreGame(c, (state with { Pins = clear ? Cleared(state.Pins) : PinFall.AllUpright(), News = DeckNews.ByHand }).Pack());
        EmitSound(Sound.ItemWood, pos.Center, 1, clear ? 0.9f : 1.05f);
        return true;
    }

    private bool TakeFromPit(PlayerSession s, BlockPos pos, ushort block)
    {
        var deck = Lanes.DeckOf(pos, block);
        if (!GameIds.IsDeck(_world.GetBlock(deck)) || ContainerAt(deck) is not { } c) return true;
        int at = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
        if (at < 0 || BallsInPit(c) == 0) return true;
        GiveOrDrop(s, c.Slots[at], pos.Center + new Vec3d(0, 0.6, 0));
        EmitPut(c.Slots[at].Id, pos.Center, taken: true);
        c.Slots[at] = ItemStack.Empty;
        ShowPit(c);
        return true;
    }

    // ---------------- Kugelkasten ----------------

    private void ShowBalls(BlockContainer c) => StoreGame(c, [(byte)c.Slots.Count(x => !x.IsEmpty)]);

    private bool UseRack(PlayerSession s, BlockPos pos)
    {
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        if (held.Id == GameIds.Ball)
        {
            int free = Array.FindIndex(c.Slots, x => x.IsEmpty);
            if (free < 0) return Reply(s, "Der Kugelkasten ist voll.");
            c.Slots[free] = s.Inventory.Take(s.Inventory.Selected, 1);
        }
        else
        {
            int last = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
            if (last < 0) return Reply(s, "Der Kugelkasten ist leer.");
            GiveOrDrop(s, c.Slots[last], pos.Center + new Vec3d(0, 0.6, 0), send: false);
            c.Slots[last] = ItemStack.Empty;
        }
        SendInventory(s);
        EmitPut(GameIds.Ball, pos.Center, taken: held.Id != GameIds.Ball);
        ShowBalls(c);
        return true;
    }
}
