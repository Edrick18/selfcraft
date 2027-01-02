using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Kachelofen (Regeln: <see cref="TileStove"/>). Im Behälter des Feuerraums ist <c>Temperature</c> die der Kacheln, <c>Timer</c> die Glut in Spielstunden, <c>Progress2</c> der Kalendertag, bis
/// zu dem gerechnet ist, und <c>MeltProgress</c>, wie viel Gemauertes er zuletzt zu heizen hatte. Er läuft nach dem Kalender, auch während man schläft oder fort ist.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Was jedes Teil eines warmen Ofens gerade abgibt, und der Feuerraum, der es ausgerechnet hat.</summary>
    private readonly Dictionary<BlockPos, (BlockPos Fire, double Watts, double Temperature)> _stoveHeat = new();

    /// <summary>Die Teile, die ein Feuerraum zuletzt geheizt hat.</summary>
    private readonly Dictionary<BlockPos, BlockPos[]> _stoveParts = new();

    /// <summary>Was das Teil eines Kachelofens an dieser Stelle abgibt (Watt).</summary>
    private double TileStoveWatts(BlockPos p) => _stoveHeat.TryGetValue(p, out var heat) && HearthIds.IsFirebox(_world.GetBlock(heat.Fire)) ? heat.Watts : 0;

    /// <summary>Sind die Kacheln hier warm genug, um daneben zu trocknen?</summary>
    private bool WarmTiles(BlockPos p) =>
        HearthIds.IsMass(_world.GetBlock(p)) && _stoveHeat.TryGetValue(p, out var heat) && heat.Temperature >= TileStove.WarmFrom && HearthIds.IsFirebox(_world.GetBlock(heat.Fire));

    private bool TileEmbersAt(BlockPos p) => _containers.TryGetValue(p, out var c) && c is { Kind: HearthIds.FireKind, Lit: false, Timer: > 0 };

    private double SecondsPerCalendarHour => 1 / (24 * _calendar.DaysPerSecond);

    /// <summary>Im Takt der Maschinen: bis jetzt nachrechnen und verteilen, was die Teile abgeben.</summary>
    private void TickTileStove(BlockContainer c)
    {
        if (TileStove.Find(_world.GetBlock, c.Pos) is not { } body) return;
        double now = _calendar.TotalDays, hours = c.Progress2 <= 0 ? 0 : System.Math.Max(0, now - c.Progress2) * 24 * _options.FireSpeed;
        c.Progress2 = now;
        TileStove.Run(c, body.CapacityPerFire, hours, SecondsPerCalendarHour);
        ushort id = _world.GetBlock(c.Pos);
        if (HearthIds.IsLit(id) != c.Lit) SetSteamBlock(c.Pos, HearthIds.Lit(id, c.Lit));
        double warm = WarmTogether(body);
        bool cold = TileStove.Watts(body.Capacity, warm) < TileStove.LeastWatts;
        if (_stoveParts.TryGetValue(c.Pos, out var before))
            foreach (var p in before)
                if (_stoveHeat.TryGetValue(p, out var heat) && heat.Fire == c.Pos) _stoveHeat.Remove(p);
        _stoveParts[c.Pos] = [.. body.Mass.Select(m => m.Pos)];
        foreach (var (p, capacity) in body.Mass) _stoveHeat[p] = (c.Pos, cold ? 0 : TileStove.Watts(capacity, warm), warm);
        ShowTileStove(c, body);
        if (c.Lit || c.Timer > 0 || !cold) return;
        // Ausgekühlt: Er ruht, bis ihn jemand anzündet
        (c.Temperature, c.Progress2) = (Heat.Ambient, 0);
        foreach (var (p, _) in body.Mass) _stoveHeat.Remove(p);
        _stoveParts.Remove(c.Pos);
        _active.Remove(c.Pos);
    }

    /// <summary>Die Temperatur der gemeinsamen Kacheln: das Mittel aller Feuerräume daran.</summary>
    private double WarmTogether(StoveBody body) =>
        body.Fires.Average(p => _containers.TryGetValue(p, out var c) && c.Kind == HearthIds.FireKind ? System.Math.Max(Heat.Ambient, c.Temperature) : Heat.Ambient);

    private ItemStack[] TileStoveDisplay(BlockContainer c, StoveBody? body = null)
    {
        if (c.IsEmpty && !c.Lit && c.Timer <= 0 && c.Temperature <= Heat.Ambient + 1) return [];
        body ??= TileStove.Find(_world.GetBlock, c.Pos);
        if (body is null) return [];
        double warm = WarmTogether(body), watts = TileStove.Watts(body.Capacity, warm);
        return TileStove.Marker(new StoveView(c.Lit, c.Timer > 0, warm, (int)System.Math.Round(watts), (int)System.Math.Round(TileStove.HoursLeft(body.Capacity, warm)), body.Mass.Count, c.Slots[0]));
    }

    private void ShowTileStove(BlockContainer c, StoveBody? body = null)
    {
        if (_catchingUp) return; // das holt TickDisplays nach
        var items = TileStoveDisplay(c, body);
        bool had = _shown.TryGetValue(c.Pos, out var old);
        if (items.Length == 0 && !had || had && SameDisplay(old!, items)) return;
        if (items.Length == 0) _shown.Remove(c.Pos);
        else _shown[c.Pos] = items;
        SendToAll(new DisplayMsg(c.Pos, items));
    }

    // ---------------- Bedienen ----------------

    /// <summary>Aus <see cref="HearthPack.UseBlock"/>: Brennstoff hinein und heraus, auf die Bank setzen oder legen.</summary>
    internal bool UseTileStove(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (!HearthIds.IsStove(block) || PlayerById(player) is not { } s) return false;
        if (HearthIds.IsBench(block)) return UseStoveBench(s, pos, block, sneak);
        if (!HearthIds.IsFirebox(block) || ContainerAt(pos) is not { } c) return false;
        ref var held = ref Gripped(s);
        if (IsIgniter(held.Id)) return !sneak; // damit heißt es halten
        if (held.IsEmpty)
        {
            if (c.Slots[0].IsEmpty) return true;
            var fuel = c.Slots[0];
            c.Slots[0] = ItemStack.Empty;
            GiveOrDrop(s, fuel, pos.Center + new Vec3d(0, 0.3, 0));
            EmitPut(fuel.Id, pos.Center, taken: true);
            ShowTileStove(c);
            return true;
        }
        if (sneak && BlockRegistry.Exists(held.Id)) return false;
        if (FireRules.FuelSeconds(held.Id) <= 0) return !BlockRegistry.Exists(held.Id);
        var at = c.Slots[0];
        if (!at.IsEmpty && !at.SameKind(held)) return Reply(s, "Darin liegt schon anderer Brennstoff.");
        int move = System.Math.Min(held.Count, ItemRegistry.MaxStack(held.Id) - at.Count);
        if (move <= 0) return Reply(s, "Mehr passt nicht hinein.");
        c.Slots[0] = held.WithCount(at.Count + move);
        if (!Creative(s)) held = held.WithCount(held.Count - move);
        SendInventory(s);
        EmitPut(c.Slots[0].Id, pos.Center);
        ShowTileStove(c);
        return true;
    }

    /// <summary>Mit Umschalt und leerer Hand legt man sich hin, sonst setzt man sich.</summary>
    private bool UseStoveBench(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        if (!sneak) return Sit(s, pos, block);
        if (!s.Inventory.SelectedStack.IsEmpty) return false;
        int way = TileStove.BankBeside(_world.GetBlock, pos);
        if (way < 0) return Reply(s, "Zum Liegen braucht es zwei Ofenbänke nebeneinander.");
        // Der Kopf liegt auf der angeklickten Bank, die Füße auf der daneben
        return UseBedroll(s, pos, block, BankSpot(pos), way + 2 & 3);
    }

    private SleepSpot BankSpot(BlockPos pos) => WarmTiles(pos) ? TileStove.WarmBank : TileStove.ColdBank;

    private void IgniteTileStove(PlayerSession s, BlockPos pos)
    {
        if (ContainerAt(pos) is not { } c || c.Lit) return;
        if (c.Slots[0].IsEmpty) { Reply(s, "Erst Brennstoff hineinlegen."); return; }
        if (c.Temperature >= TileStove.FullAt) { Reply(s, "Der Ofen ist durchgeheizt. Er wärmt noch viele Stunden."); return; }
        c.Lit = true;
        c.BurnLeft = 0;
        TileStove.Stoke(c);
        if (c.Progress2 <= 0) c.Progress2 = _calendar.TotalDays;
        _active.Add(pos);
        TickTileStove(c);
    }

    /// <summary>Für Tests und den Probelauf: Temperatur der Kacheln und was der ganze Ofen abgibt.</summary>
    public (bool Lit, double Temperature, double Watts)? TileStoveForTest(BlockPos pos) =>
        _containers.TryGetValue(pos, out var c) && c.Kind == HearthIds.FireKind && TileStove.Find(_world.GetBlock, pos) is { } body ? (c.Lit, c.Temperature, body.Mass.Sum(m => TileStoveWatts(m.Pos))) : null;

    /// <summary>Für Tests und den Probelauf: so warm sind die Kacheln.</summary>
    public void SetTileStoveForTest(BlockPos pos, double temperature, bool burning = false) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: HearthIds.FireKind } c) return;
        (c.Temperature, c.Progress2, c.MeltProgress) = (temperature, _calendar.TotalDays, 0);
        if (burning)
        {
            c.Slots[0] = new ItemStack(ItemIds.Firewood, 8);
            c.Lit = true;
            TileStove.Stoke(c);
        }
        _active.Add(pos);
        TickTileStove(c);
    });
}
