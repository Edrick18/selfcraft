using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Flüssigkeiten im Lagersystem. Ein Fassanschluss an der Lagerleitung macht das Fass, den Tank oder die Regentonne vor ihm zu einem Teil des Lagers: Das Brett zählt die Liter,
/// man zapft und gießt dort, und die Fertiger nehmen daraus. Einlass und Auslass (ab dem Lagerkontor) füllen und leeren andere Gefäße und Wasserrohre.
///
/// <para>Die Flüssigkeit liegt immer in genau einem Gefäß; das Lager selbst hält keine. Jeder Griff nimmt zuerst und gibt dann dieselbe Menge, in einem Takt: Zwei Spieler können
/// sich deshalb nichts doppelt nehmen, und beim Abbauen des Anschlusses bleibt alles im Fass.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Liter laufen höchstens je Sekunde durch einen Ein- oder Auslass zwischen Gefäßen, und je Minute zwischen Lager und Wasserrohr.</summary>
    internal const int TapLiters = 10;
    internal const double TapFlow = 30;

    /// <summary>So viel Wasser will (Einlass) oder gibt (Auslass) dieser Anschluss gerade am Rohr, in Litern je Minute.</summary>
    private readonly Dictionary<BlockPos, double> _tapFlow = new();

    /// <summary>So viel davon wurde zuletzt wirklich verteilt.</summary>
    private readonly Dictionary<BlockPos, double> _tapDrawn = new();

    // ---------------- Gefäße ----------------

    private static int LiquidSlotOf(BlockContainer c) => c.Kind == ContainerKind.Barrel ? Barrels.LiquidSlot : 0;

    private static ItemStack LiquidOf(BlockContainer c) => c.Slots[LiquidSlotOf(c)];

    /// <summary>Fass, Edelstahltank oder Regentonne an dieser Stelle.</summary>
    private BlockContainer? VesselAt(BlockPos pos) => ContainerAt(pos) is { } c && (c.Kind is ContainerKind.Barrel or ContainerKind.Tank || c.Kind == GardenIds.RainBarrelKind) ? c : null;

    /// <summary>Im Fass liegt eine Zutat, Salz, Eis oder Schnee: Es ist angesetzt und geht das Lager nichts an.</summary>
    private static bool IsBrewing(BlockContainer c) => c.Kind == ContainerKind.Barrel
        && (!c.Slots[Barrels.InputSlot].IsEmpty || !c.Slots[Larder.BarrelSaltSlot].IsEmpty || IceVessels.HasIce(c.Slots, IceVessels.Barrel));

    /// <summary>So viele Liter davon passen noch hinein. Gemischt wird nie, auch nicht zwei Sorten Honig.</summary>
    private static int RoomIn(BlockContainer c, ushort liquid, int sort)
    {
        if (IsBrewing(c) || c.Kind == GardenIds.RainBarrelKind && liquid != ItemIds.WaterLiquid) return 0;
        var tank = LiquidOf(c);
        if (!tank.IsEmpty && (tank.Id != liquid || Honey.SortOf(tank) != sort)) return 0;
        int most = c.Kind == ContainerKind.Barrel ? Barrels.CapacityOf(liquid) : c.Kind == ContainerKind.Tank ? Stainless.TankLiters : GardenRules.BarrelLiters;
        return System.Math.Max(0, most - (tank.IsEmpty ? 0 : tank.Count));
    }

    /// <summary>So viele Liter aus dem (gedachten) Eimer hinein; der Beginn einer Gärung ist danach das Mittel nach Litern, wie beim Gießen von Hand.</summary>
    private void FillVessel(BlockContainer c, ItemStack bucket, int liters)
    {
        int slot = LiquidSlotOf(c), before = c.Slots[slot].IsEmpty ? 0 : c.Slots[slot].Count;
        var now = c.Slots[slot] = Barrels.Filled(c.Slots[slot], bucket, liters);
        if (c.Kind == ContainerKind.Barrel)
        {
            if (before == 0) c.Timer = c.Progress = 0;
            else if (c.Timer > 0 && (now.Id == ItemIds.MilkLiquid || Drinks.ByLiquid(now.Id) is { Ferments: not 0 }))
            {
                double begun = now.Id == ItemIds.MilkLiquid ? System.Math.Max(c.Timer, _calendar.TotalDays - Dairy.CurdHours / 24) : c.Timer;
                c.Timer = (begun * before + _calendar.TotalDays * (now.Count - before)) / now.Count;
            }
        }
        _cellsDirty = true; // Gefäß und Hand werden zusammen gespeichert (GameServer.Cells.Book.cs)
        UpdateViewers(c);
    }

    /// <summary>So viele Liter heraus, als Flüssigkeit mit ihrer Frist; höchstens, was darin ist.</summary>
    private ItemStack EmptyVessel(BlockContainer c, int liters)
    {
        int slot = LiquidSlotOf(c);
        var tank = c.Slots[slot];
        int n = tank.IsEmpty ? 0 : System.Math.Min(liters, tank.Count);
        if (n <= 0) return ItemStack.Empty;
        c.Slots[slot] = tank.Count > n ? tank.WithCount(tank.Count - n) : ItemStack.Empty;
        if (tank.Count == n && c.Kind == ContainerKind.Barrel) c.Timer = c.Progress = 0;
        _cellsDirty = true;
        UpdateViewers(c);
        return tank.WithCount(n);
    }

    /// <summary>Eine Menge Flüssigkeit als Eimer, wie ihn <see cref="Barrels.Filled"/> will; die Liter nennt man dort eigens.</summary>
    private static ItemStack AsPour(ItemStack liquid) => Honey.With(Barrels.Drawn(liquid, System.Math.Min(liquid.Count, Barrels.BucketLiters)), Honey.SortOf(liquid));

    // ---------------- Das Lager ----------------

    /// <summary>Aus <see cref="NetworkAt"/>: ein Anschluss an der Leitung.</summary>
    private void AddTap(StorageNet net, BlockPos pos, ushort id)
    {
        if (PipeIds.TapOf(id) != TapKind.Link) net.Taps.Add(pos);
        else if (VesselAt(PowerNet.Step(pos, StorageParts.Face(id))) is { } c && !net.Vessels.Contains(c)) net.Vessels.Add(c);
    }

    /// <summary>Liter im Lager je Flüssigkeit und Honigsorte.</summary>
    private static Dictionary<(ushort Id, int Sort), long> LitersIn(StorageNet net)
    {
        var all = new Dictionary<(ushort, int), long>();
        foreach (var c in net.Vessels)
            if (!IsBrewing(c) && LiquidOf(c) is { IsEmpty: false } tank)
                all[(tank.Id, Honey.SortOf(tank))] = all.GetValueOrDefault((tank.Id, Honey.SortOf(tank))) + tank.Count;
        return all;
    }

    private static long LitersOf(StorageNet net, ushort liquid) => LitersIn(net).Where(x => x.Key.Id == liquid).Sum(x => x.Value);

    private static int RoomFor(StorageNet net, ushort liquid, int sort) => net.Vessels.Sum(c => RoomIn(c, liquid, sort));

    /// <summary>Flüssigkeit ins Lager: zuerst zu ihresgleichen, dann in ein leeres Gefäß, das größte zuerst. Gibt den Rest zurück.</summary>
    private ItemStack PourInto(StorageNet net, ItemStack liquid)
    {
        if (liquid.IsEmpty) return liquid;
        int sort = Honey.SortOf(liquid), left = liquid.Count;
        var pour = AsPour(liquid);
        foreach (var c in net.Vessels.Where(c => RoomIn(c, liquid.Id, sort) > 0).OrderBy(c => LiquidOf(c).IsEmpty).ThenByDescending(c => LiquidOf(c).IsEmpty ? RoomIn(c, liquid.Id, sort) : 0).ToList())
        {
            int n = System.Math.Min(left, RoomIn(c, liquid.Id, sort));
            FillVessel(c, pour, n);
            if ((left -= n) == 0) break;
        }
        if (left < liquid.Count) _lastStored[liquid.Id] = _calendar.TotalDays;
        return left == 0 ? ItemStack.Empty : liquid.WithCount(left);
    }

    /// <summary>
    /// Bis zu so viele Liter aus dem Lager, mit gemittelter Frist; immer nur eine Honigsorte (<paramref name="sort"/>, −1: die, von der am meisten da ist). Zuerst aus dem Gefäß,
    /// in dem am wenigsten ist: So werden Fässer wieder frei.
    /// </summary>
    private ItemStack DrawFrom(StorageNet net, ushort liquid, int liters, int sort = -1)
    {
        if (sort < 0) sort = LitersIn(net).Where(x => x.Key.Id == liquid).OrderByDescending(x => x.Value).Select(x => x.Key.Sort).FirstOrDefault();
        var drawn = ItemStack.Empty;
        foreach (var c in net.Vessels.Where(c => !IsBrewing(c) && LiquidOf(c) is { IsEmpty: false } t && t.Id == liquid && Honey.SortOf(t) == sort).OrderBy(c => LiquidOf(c).Count).ToList())
        {
            var part = EmptyVessel(c, liters - (drawn.IsEmpty ? 0 : drawn.Count));
            drawn = Barrels.Filled(drawn, AsPour(part), part.Count);
            if (drawn.Count >= liters) break;
        }
        return drawn;
    }

    // ---------------- Am Lagerbrett ----------------

    /// <summary>
    /// Flüssigkeiten am Brett: Ein volles Gefäß am Mauszeiger läuft ins Lager, ein leeres füllt sich mit der angeklickten Flüssigkeit. Ist der Zeiger frei, kommt ein leeres aus dem
    /// Gepäck oder ein Eimer aus dem Lager. Tasten: 3 (oder links) alles, was geht, 4 (oder rechts) ein Liter, 2 ins Gepäck. Falsch: Der Klick gilt einem gewöhnlichen Ding.
    /// </summary>
    private bool TapAtTerminal(PlayerSession s, StorageNet net, TerminalClickMsg m)
    {
        bool liquid = Barrels.IsLiquid(m.ItemId);
        if (m.Button is not (3 or 4) && !(liquid && s.Cursor.IsEmpty)) return false;
        int most = m.Button is 1 or 4 ? 1 : int.MaxValue;
        if (!s.Cursor.IsEmpty)
        {
            if (!Scoops.Is(s.Cursor)) return true;
            bool empty = Scoops.IsEmptyOne(s.Cursor);
            if (empty && !liquid) return true;
            // Ein Stapel leerer Gefäße: Das volle braucht einen Platz im Gepäck
            bool stack = s.Cursor.Count > 1;
            if (stack && !s.Inventory.CanFit(Filled(s.Cursor, new ItemStack(m.ItemId, 1)))) return Reply(s, "Für das volle Gefäß ist kein Platz im Gepäck.");
            if (ScoopOnce(s, net, s.Cursor.WithCount(1), m.ItemId, m.Extra, most) is not { } after) return true;
            if (!stack) s.Cursor = after;
            else
            {
                s.Cursor = s.Cursor.WithCount(s.Cursor.Count - 1);
                GiveOrDrop(s, after);
            }
            return true;
        }
        if (!liquid || LitersIn(net).GetValueOrDefault((m.ItemId, m.Extra)) == 0) return true;
        // Ein leeres Gefäß suchen: erst im Gepäck (Eimer vor Krug vor Flasche), dann im Lager
        int at = Enumerable.Range(0, s.Inventory.Size).Where(i => Scoops.IsEmptyOne(s.Inventory[i])).OrderByDescending(i => Scoops.Liters(s.Inventory[i].Id)).ThenByDescending(i => i).FirstOrDefault(-1);
        bool pack = m.Button == 2;
        var kind = at >= 0 ? s.Inventory[at].WithCount(1) : new ItemStack(ItemIds.Bucket, 1);
        if (at < 0 && CountIn(net, ItemIds.Bucket) == 0) return Reply(s, "Dafür fehlt ein leeres Gefäß, im Gepäck wie im Lager.");
        if (pack && !(at >= 0 && s.Inventory[at].Count == 1) && !s.Inventory.CanFit(Filled(kind, new ItemStack(m.ItemId, 1)))) return Reply(s, "Dafür ist kein Platz im Gepäck.");
        var vessel = at >= 0 ? s.Inventory.Take(at, 1) : TakeAny(net, ItemIds.Bucket, 1);
        var full = ScoopOnce(s, net, vessel, m.ItemId, m.Extra, most) ?? vessel;
        if (pack) GiveOrDrop(s, full);
        else s.Cursor = full;
        return true;

        static ItemStack Filled(ItemStack vessel, ItemStack one) => Scoops.Back(vessel, Barrels.Bucket(one.Id, 1));
    }

    private void GiveOrDrop(PlayerSession s, ItemStack stack)
    {
        int rest = s.Inventory.AddFromStore(stack);
        if (rest > 0) DropFromBlock(s.Position.ToBlockPos(), stack.WithCount(rest));
    }

    /// <summary>Ein Gefäß einmal am Lager: ein volles gießt, ein leeres schöpft. Null: Es ging nichts, und nichts hat sich geändert.</summary>
    private ItemStack? ScoopOnce(PlayerSession s, StorageNet net, ItemStack vessel, ushort liquid, int sort, int most)
    {
        var bucket = Scoops.AsBucket(vessel);
        ushort carried = Barrels.LiquidIn(bucket.Id);
        ItemStack after;
        if (carried != 0)
        {
            int has = Barrels.LitersIn(bucket), put = System.Math.Min(most, has);
            var load = Barrels.Filled(ItemStack.Empty, bucket, put);
            int rest = PourInto(net, load) is { IsEmpty: false } r ? r.Count : 0;
            if (rest == put)
            {
                Reply(s, net.Vessels.Count == 0 ? "An dieses Lager ist kein Gefäß angeschlossen." : $"Kein Gefäß am Lager hat Platz für {Barrels.LiquidName(carried)}.");
                return null;
            }
            after = Barrels.Left(bucket, has - put + rest);
            if (Barrels.LitersIn(after) > 0) after = after with { Extra = bucket.Extra };
        }
        else
        {
            var drawn = DrawFrom(net, liquid, System.Math.Min(most, Scoops.Liters(vessel.Id)), sort);
            if (drawn.IsEmpty) return null;
            after = AsPour(drawn);
        }
        EmitSound(carried != 0 ? Sound.Pour : Sound.BucketFill, s.Position, 0.7f);
        return Scoops.Back(vessel, after);
    }

    /// <summary>So viele volle Eimer dieser Art gäben Lager und leere Eimer her.</summary>
    private static long BucketsFromTaps(StorageNet net, ushort bucket, long empties) =>
        Barrels.LiquidIn(bucket) is not 0 and var liquid ? System.Math.Min(empties + CountIn(net, ItemIds.Bucket), LitersOf(net, liquid) / Barrels.BucketLiters) : 0;

    /// <summary>Für ein Rezept am Brett: ein Eimer davon, gezapft in einen leeren aus dem Lager oder aus dem Gepäck. Leer, wenn es nicht für einen ganzen reicht.</summary>
    private ItemStack BucketFromTaps(PlayerSession s, StorageNet net, ushort bucket)
    {
        if (BucketsFromTaps(net, bucket, s.Inventory.CountOf(ItemIds.Bucket)) == 0) return ItemStack.Empty;
        ushort liquid = Barrels.LiquidIn(bucket);
        int sort = LitersIn(net).Where(x => x.Key.Id == liquid && x.Value >= Barrels.BucketLiters).OrderByDescending(x => x.Value).Select(x => x.Key.Sort).FirstOrDefault(-1);
        if (sort < 0 || TakeAny(net, ItemIds.Bucket, 1).IsEmpty && s.Inventory.Take(ItemIds.Bucket, 1).IsEmpty) return ItemStack.Empty;
        return AsPour(DrawFrom(net, liquid, Barrels.BucketLiters, sort));
    }

    // ---------------- Einlass und Auslass ----------------

    /// <summary>Jede Sekunde: Ein- und Auslässe aller Lager mit Lagerkontor.</summary>
    private void TickTaps()
    {
        var done = new HashSet<BlockPos>();
        foreach (var p in _active.Where(p => _world.GetBlock(p) is var id && PipeIds.IsTap(id) && PipeIds.TapOf(id) != TapKind.Link).ToList())
        {
            if (done.Contains(p) || !Loaded(p)) continue;
            var net = NetworkAt(p);
            foreach (var tap in net.Taps)
            {
                if (!done.Add(tap) || ContainerAt(tap) is not { } c) continue;
                ushort id = _world.GetBlock(tap);
                int face = StorageParts.Face(id);
                var front = PowerNet.Step(tap, face);
                bool pipe = Loaded(front) && WaterNet.Connects(id, face, _world.GetBlock(front)) && !Stainless.IsTank(_world.GetBlock(front));
                if (!net.HasKontor) { _tapFlow.Remove(tap); continue; }
                var seen = Only(net, q => MachineMayReach(tap, q));
                if (PipeIds.TapOf(id) == TapKind.Intake) RunIntake(seen, c, front, pipe);
                else RunOutlet(seen, c, front, pipe);
            }
        }
        foreach (var gone in _tapFlow.Keys.Where(p => !PipeIds.IsTap(_world.GetBlock(p))).ToList()) _tapFlow.Remove(gone);
    }

    private void RunIntake(StorageNet net, BlockContainer tap, BlockPos front, bool pipe)
    {
        if (pipe)
        {
            if (tap.Setting != 0 && tap.Setting != ItemIds.WaterLiquid) { _tapFlow.Remove(tap.Pos); return; }
            tap.Progress += (_wet.Contains(tap.Pos) && _water.TryGetValue(tap.Pos, out var w) ? w.Got : 0) / 60;
            if (tap.Progress >= 1)
            {
                var water = new ItemStack(ItemIds.WaterLiquid, (int)tap.Progress);
                int rest = PourInto(net, water) is { IsEmpty: false } r ? r.Count : 0;
                tap.Progress -= water.Count - rest;
            }
            _tapFlow[tap.Pos] = tap.Progress < 1 && RoomFor(net, ItemIds.WaterLiquid, 0) > 0 ? TapFlow : 0;
            return;
        }
        _tapFlow.Remove(tap.Pos);
        if (!Loaded(front) || VesselAt(front) is not { } from || net.Vessels.Contains(from) || IsBrewing(from) || !MachineMayReach(tap.Pos, from.Pos)) return;
        var tank = LiquidOf(from);
        if (tank.IsEmpty || tap.Setting != 0 && tap.Setting != tank.Id) return;
        // Was im Fass noch gären will, holt er nur, wenn er genau das soll
        if (tap.Setting == 0 && from.Kind == ContainerKind.Barrel && Drinks.ByLiquid(tank.Id) is { Ferments: not 0 }) return;
        int n = System.Math.Min(TapLiters, RoomFor(net, tank.Id, Honey.SortOf(tank)));
        if (n > 0 && PourInto(net, EmptyVessel(from, n)) is { IsEmpty: false } back) FillVessel(from, AsPour(back), back.Count);
    }

    private void RunOutlet(StorageNet net, BlockContainer tap, BlockPos front, bool pipe)
    {
        ushort liquid = (ushort)tap.Setting;
        if (pipe)
        {
            if (liquid != ItemIds.WaterLiquid) { _tapFlow.Remove(tap.Pos); return; }
            tap.Progress += _tapDrawn.GetValueOrDefault(tap.Pos) / 60;
            if (tap.Progress >= 1) tap.Progress -= DrawFrom(net, liquid, (int)tap.Progress) is { IsEmpty: false } d ? d.Count : 0; // was fehlt, bleibt er schuldig und gibt so lange nichts
            _tapFlow[tap.Pos] = tap.Progress < 1 && LitersOf(net, liquid) > 0 ? TapFlow : 0;
            return;
        }
        _tapFlow.Remove(tap.Pos);
        if (liquid == 0 || !Loaded(front) || VesselAt(front) is not { } into || net.Vessels.Contains(into) || !MachineMayReach(tap.Pos, into.Pos)) return;
        var tank = LiquidOf(into);
        int sort = !tank.IsEmpty ? Honey.SortOf(tank) : LitersIn(net).Where(x => x.Key.Id == liquid).OrderByDescending(x => x.Value).Select(x => x.Key.Sort).FirstOrDefault();
        int n = System.Math.Min(System.Math.Min(TapLiters, RoomIn(into, liquid, sort)), tap.Setting2 - (tank.IsEmpty ? 0 : tank.Count));
        if (n <= 0) return;
        var drawn = DrawFrom(net, liquid, n, sort);
        if (!drawn.IsEmpty) FillVessel(into, AsPour(drawn), drawn.Count);
    }

    /// <summary>Aus <see cref="ComputeWater"/>: Was die Abnehmer über die Kraft der Pumpen hinaus bekommen haben, kam zu gleichen Teilen aus den Auslässen.</summary>
    private void ShareTaps(List<BlockPos> sources, double used)
    {
        var taps = sources.Where(p => PipeIds.IsTap(_world.GetBlock(p))).ToList();
        if (taps.Count == 0) return;
        double pumped = sources.Except(taps).Sum(p => WaterGiven(p, _world.GetBlock(p))), given = taps.Sum(p => _tapFlow.GetValueOrDefault(p)), need = System.Math.Max(0, used - pumped);
        foreach (var p in taps) _tapDrawn[p] = given > 0 ? need * _tapFlow.GetValueOrDefault(p) / given : 0;
    }

    // ---------------- Einstellen ----------------

    /// <summary>Flüssigkeit dieses Anschlusses: aus dem Gefäß am Mauszeiger, sonst die nächste aus dem Lager (und „alles“ beim Einlass, „keine“ beim Auslass).</summary>
    private void ChooseTapLiquid(PlayerSession s, BlockContainer c, int step)
    {
        if (!s.Cursor.IsEmpty && Scoops.Is(s.Cursor) && Barrels.LiquidIn(Scoops.AsBucket(s.Cursor).Id) is not 0 and var carried) c.Setting = carried;
        else
        {
            var net = Only(NetworkAt(c.Pos), p => PlayerMayReach(s, p));
            var ids = LitersIn(net).Keys.Select(k => (int)k.Id).Append(0).Append(ItemIds.WaterLiquid).Append(c.Setting).ToHashSet();
            if (Loaded(c.Pos) && VesselAt(PowerNet.Step(c.Pos, StorageParts.Face(_world.GetBlock(c.Pos)))) is { } at && !LiquidOf(at).IsEmpty) ids.Add(LiquidOf(at).Id);
            var all = ids.Order().ToList();
            c.Setting = all[((all.IndexOf(c.Setting) + step) % all.Count + all.Count) % all.Count];
        }
        if (c.Setting2 == 0) c.Setting2 = Barrels.Liters;
    }

    /// <summary>Zeile im Fenster eines Anschlusses.</summary>
    private string TapInfo(BlockContainer c)
    {
        ushort id = _world.GetBlock(c.Pos);
        if (!PipeIds.IsTap(id)) return "";
        var net = NetworkAt(c.Pos);
        if (!net.HasKontor) return "Arbeitet erst an einem Lager mit Lagerkontor";
        if (net.Vessels.Count == 0) return "An diesem Lager fehlt ein Gefäß mit Fassanschluss";
        var front = PowerNet.Step(c.Pos, StorageParts.Face(id));
        if (Loaded(front) && VesselAt(front) is { } v)
            return net.Vessels.Contains(v) ? "Das Gefäß davor gehört selbst zum Lager"
                : IsBrewing(v) ? "Im Fass davor ist etwas angesetzt"
                : LiquidOf(v) is { IsEmpty: false } t ? $"Davor: {t.Count} l {Honey.LiquidName(t)}" : "Davor: leer";
        if (_tapFlow.ContainsKey(c.Pos)) return PipeIds.TapOf(id) == TapKind.Intake ? $"Wasserrohr: nimmt bis {TapFlow:0} l in der Minute" : $"Wasserrohr: gibt bis {TapFlow:0} l in der Minute";
        return "Davor steht kein Gefäß und kein Wasserrohr";
    }

    // ---------------- Flasche in der Hand ----------------

    /// <summary>Flasche an Fass, Tank, Regentonne, Wasserhahn oder Wasser: wie ein Eimer, aber ein Liter.</summary>
    internal bool UseBottleAt(int player, BlockPos pos, ushort block) => PlayerById(player) is { Dead: false } s && UseBottle(s, pos, block);

    private bool UseBottle(PlayerSession s, BlockPos pos, ushort block)
    {
        var held = s.Inventory.SelectedStack;
        if (!Bottles.Is(held.Id)) return false;
        if (!Scoops.Is(held)) return BlockIds.Barrel == block && Reply(s, "Die Flasche ist noch heiß.");
        ItemStack Back(ItemStack bucket) => Bottles.FromBucket(bucket, held.Hue);
        if (block != BlockIds.Barrel && VesselAt(pos) is { } c)
        {
            var bucket = Scoops.AsBucket(held);
            ushort carried = Barrels.LiquidIn(bucket.Id);
            var tank = LiquidOf(c);
            if (carried == 0)
            {
                if (tank.IsEmpty) return Reply(s, "Hier ist nichts zu holen.");
                SwapOneHeld(s, Back(AsPour(EmptyVessel(c, Bottles.Liters))));
            }
            else
            {
                if (RoomIn(c, carried, Honey.SortOf(bucket)) < Bottles.Liters) return Reply(s, "Das passt hier nicht hinein.");
                FillVessel(c, bucket, Bottles.Liters);
                SwapOneHeld(s, Back(Barrels.Bucket(0, 0)));
            }
            EmitSound(carried == 0 ? Sound.BucketFill : Sound.Pour, pos.Center, 0.7f, 1.3f);
            SendInventory(s);
            return true;
        }
        if (block != BlockIds.Barrel && BlockRegistry.Get(block).Interactable) return false;
        return UseBucket(s, pos, block, Bottles.AsBucket(held), Bottles.Liters, Back);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Liter je Flüssigkeit, die das Lager an dieser Stelle zählt.</summary>
    public Dictionary<ushort, long> LiquidsForTest(BlockPos pos)
    {
        Dictionary<ushort, long> all = [];
        RunOnTick(() => all = LitersIn(NetworkAt(pos)).GroupBy(x => x.Key.Id).ToDictionary(g => g.Key, g => g.Sum(x => x.Value)));
        return all;
    }

    /// <summary>Für Tests und den Probelauf: Flüssigkeit in ein Gefäß, wie eingegossen, oder (leer) alles heraus.</summary>
    public void FillVesselForTest(BlockPos pos, ushort liquid, int liters) => RunOnTick(() =>
    {
        if (VesselAt(pos) is not { } c) return;
        c.Slots[LiquidSlotOf(c)] = ItemStack.Empty;
        if (liters > 0) FillVessel(c, Barrels.Bucket(liquid, System.Math.Min(liters, Barrels.BucketLiters)), liters);
    });

    /// <summary>Für Tests: Liter dieser Flüssigkeit am Lager und in weiteren Gefäßen, alles im selben Takt gezählt.</summary>
    public long LitersForTest(BlockPos store, ushort liquid, params BlockPos[] more)
    {
        long n = 0;
        RunOnTick(() => n = LitersOf(NetworkAt(store), liquid) + more.Sum(p => VesselAt(p) is { } c && LiquidOf(c) is var t && !t.IsEmpty && t.Id == liquid ? t.Count : 0));
        return n;
    }

    /// <summary>Für Tests: was in diesem Gefäß ist.</summary>
    public ItemStack VesselForTest(BlockPos pos)
    {
        var tank = ItemStack.Empty;
        RunOnTick(() => { if (VesselAt(pos) is { } c) tank = LiquidOf(c); });
        return tank;
    }

    /// <summary>Für Tests: was an diesem Anschluss eingestellt ist.</summary>
    public (int Liquid, int Liters) TapForTest(BlockPos pos)
    {
        (int, int) now = default;
        RunOnTick(() => { if (ContainerAt(pos) is { } c) now = (c.Setting, c.Setting2); });
        return now;
    }

    /// <summary>Für Tests und den Probelauf: Ein- oder Auslass einstellen.</summary>
    public void SetTapForTest(BlockPos pos, ushort liquid, int liters) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { } c) (c.Setting, c.Setting2) = (liquid, liters);
    });
}
