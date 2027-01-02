using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using DipStop = Selfcraft.Core.Content.DyeKettle.DipStop;
using VatStep = Selfcraft.Core.Content.WoadVat.VatStep;

namespace Selfcraft.Core.Server;

/// <summary>Paket Dyeing am Server: Färbekessel, Waidküpe und Wäscheleine (docs/BEREICHE.md, Paket 38). Seide und Seifenform stehen in <c>GameServer.Silk.cs</c>.</summary>
public sealed partial class GameServer
{
    /// <summary>In so vielen Takten laufen Kessel, Küpe und Haspel einmal; die langsamen (Leine, Raupen, Form) nach so vielen Sekunden.</summary>
    private const int DyeInterval = 5, DyeSlowSeconds = 2;

    /// <summary>Höchstens so viele Spielstunden in einem Schritt, wenn nachgeholt wird.</summary>
    private const double DyeStepHours = 1;

    /// <summary>Aus <see cref="DyeingPack.Tick"/>.</summary>
    internal void DyeingTick()
    {
        if (_active.Count == 0) return;
        bool quick = _tickCount % DyeInterval == 0, slow = _tickCount % (DyeSlowSeconds * TicksPerSecond) == 0;
        if (!quick && !slow) return;
        double dt = _options.FireSpeed * DyeInterval / TicksPerSecond;
        foreach (var pos in _active.Where(p => DyeingIds.IsWork(_world.GetBlock(p))).ToList())
        {
            if (!Loaded(pos) || ContainerAt(pos) is not { } c) continue;
            if (quick) TickDyeWork(c, dt);
            if (slow) TickDyeDays(c);
            ShowNow(c, DyeingDisplay(c));
        }
    }

    private void TickDyeWork(BlockContainer c, double dt)
    {
        switch (c.Kind)
        {
            case DyeingIds.KettleKind: TickKettle(c, dt); break;
            case DyeingIds.VatKind: TickVat(c, dt); break;
            case DyeingIds.ReelKind: TickReel(c, dt); break;
        }
    }

    /// <summary>Was nach dem Kalender geht: Es holt nach, was geschah, während niemand da war.</summary>
    private void TickDyeDays(BlockContainer c)
    {
        double now = _calendar.TotalDays, from = c.Timer == 0 || c.Timer > now ? now : c.Timer;
        c.Timer = now;
        if (now <= from || !DyeDaysMatter(c)) return;
        if (DrySpaceAt(c.Pos) is not { } space)
        {
            c.Timer = from; // die Umgebung ist noch nicht ganz geladen
            return;
        }
        for (double end; from < now; from = end)
        {
            end = System.Math.Min(now, from + DyeStepHours / 24);
            double hours = (end - from) * 24;
            var (temperature, precipitation) = DryAirAt(c.Pos, space, (from + end) / 2);
            switch (c.Kind)
            {
                case DyeingIds.VatKind: FermentVat(c, hours * (temperature >= WoadVat.Warm ? 1 : 0.25)); break;
                case DyeingIds.LineKind: DryLine(c, hours * Larder.DryRate(space, temperature, precipitation)); break;
                case DyeingIds.TrayKind: GrowWorms(c, hours, temperature); break;
                case DyeingIds.MouldKind: RipenSoap(c, hours); break;
            }
            if (!DyeDaysMatter(c)) return;
        }
    }

    private static bool DyeDaysMatter(BlockContainer c) => c.Kind switch
    {
        DyeingIds.VatKind => WoadVat.State.Unpack(c.Setting).IsSet && c.Progress2 < 1,
        DyeingIds.LineKind => c.Slots.Any(s => DyeGoods.WetOf(s) > 0),
        DyeingIds.TrayKind => c.Setting != (int)Silkworms.Stage.Empty,
        DyeingIds.MouldKind => (SoapWorks.Stage)c.Setting is SoapWorks.Stage.Poured or SoapWorks.Stage.Cut,
        _ => false,
    };

    /// <summary>Was die Spieler sehen (<see cref="DyeWorks"/>).</summary>
    private ItemStack[] DyeingDisplay(BlockContainer c)
    {
        switch (c.Kind)
        {
            case DyeingIds.KettleKind: return c.Setting == 0 && c.IsEmpty ? [] : DyeWorks.Show(KettleOf(c));
            case DyeingIds.VatKind:
                var v = WoadVat.State.Unpack(c.Setting);
                return c.Setting == 0 && c.IsEmpty ? [] : DyeWorks.Show(new VatView(v, c.Slots[0], c.Progress2 >= 1, (int)(100 * (c.Progress2 < 1 ? c.Progress2 : c.Progress))));
            case DyeingIds.LineKind: return c.IsEmpty ? [] : [.. c.Slots];
            case DyeingIds.TrayKind: return TrayDisplay(c);
            case DyeingIds.ReelKind: return DyeWorks.Show(new ReelView(c.Slots[0], (int)(c.Progress * 100), ReelStopOf(c, out _)));
            case DyeingIds.MouldKind: return c.Setting == 0 ? [] : DyeWorks.Show(new MouldView((SoapWorks.Stage)c.Setting, c.Setting2, c.Slots[0].Count, (int)(c.Progress * 100)));
            default: return [];
        }
    }

    // ---------------- Setzen ----------------

    /// <summary>Die Leine spannt sich quer zum Blick oder führt eine Reihe fort, die Haspel dreht sich zu einem Kessel nebenan.</summary>
    private ushort? DyeingPlaceFor(PlayerSession s, BlockPos pos, ushort item, out string refusal)
    {
        refusal = DyeingIds.IsLine(item) ? "Die Pfosten der Wäscheleine brauchen festen Boden." : "Die Haspel braucht festen Boden.";
        if (!Chiseled.Supports(_world, pos.Offset(0, -1, 0))) return null;
        int facing = Doors.FacingFromYaw(s.Yaw);
        if (DyeingIds.IsReel(item))
        {
            for (int k = 0; k < 4; k++)
                if (_world.GetBlock(Ahead(pos, facing + k)) is var near && DyeingIds.IsKettle(near)) return (ushort)(DyeingIds.Reel + (facing + k & 3));
            return (ushort)(DyeingIds.Reel + facing);
        }
        int axis = facing & 1; // Blick nach Norden oder Süden: längs X
        bool Beside(int a) => new[] { -1, 1 }.Any(step => LineAt(pos, a, step) is not null);
        if (!Beside(axis) && Beside(axis ^ 1)) axis ^= 1;
        return LineFor(pos, axis);
    }

    private static BlockPos Ahead(BlockPos pos, int facing) => Facings.Dir(facing & 3) is var (x, z) ? pos.Offset(x, 0, z) : pos;

    private static BlockPos Along(BlockPos pos, int axis, int step) => axis == 0 ? pos.Offset(step, 0, 0) : pos.Offset(0, 0, step);

    /// <summary>Die Leine nebenan, wenn sie in derselben Richtung gespannt ist.</summary>
    private ushort? LineAt(BlockPos pos, int axis, int step) => _world.GetBlock(Along(pos, axis, step)) is var id && DyeingIds.IsLine(id) && DyeingIds.LineAxis(id) == axis ? id : null;

    private ushort LineFor(BlockPos pos, int axis) => DyeingIds.LineOf(axis, LineAt(pos, axis, -1) is not null, LineAt(pos, axis, 1) is not null);

    private void DyeingPlaced(BlockPos pos, ushort id)
    {
        if (!DyeingIds.IsWork(id)) return;
        _active.Add(pos);
        if (ContainerAt(pos) is { } c) c.Timer = _calendar.TotalDays;
        if (DyeingIds.IsLine(id)) JoinLines(pos);
    }

    /// <summary>Kommt ein Feld Leine dazu oder weg, verlieren oder bekommen die Nachbarn ihren Pfosten.</summary>
    private void JoinLines(BlockPos pos)
    {
        for (int axis = 0; axis < 2; axis++)
            foreach (int step in (int[])[-1, 1])
                if (LineAt(pos, axis, step) is { } id && Along(pos, axis, step) is var at && LineFor(at, axis) is var want && want != id) SetSteamBlock(at, want);
    }

    /// <summary>Aus der Stelle, an der alle Gruppen aufräumen: Ein Block ist weg.</summary>
    private void DyeingRemoved(BlockPos pos, ushort removed)
    {
        if (DyeingIds.IsLine(removed)) JoinLines(pos);
    }

    // ---------------- Bedienen ----------------

    /// <summary>Aus <see cref="DyeingPack.UseBlock"/>: Kommt für jeden angeklickten Block dran.</summary>
    internal bool DyeingUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        if (!DyeingIds.IsWork(block)) return false;
        if (s.Dead || ContainerAt(pos) is not { } c) return true;
        TickDyeDays(c); // erst nachrechnen, dann anfassen
        bool changed = c.Kind switch
        {
            DyeingIds.KettleKind => UseKettle(s, c, sneak),
            DyeingIds.VatKind => UseVat(s, c, sneak),
            DyeingIds.LineKind => UseLine(s, c),
            DyeingIds.TrayKind => UseTray(s, c, sneak),
            DyeingIds.ReelKind => UseReel(s, c),
            _ => UseMould(s, c),
        };
        if (!changed) return true;
        _active.Add(pos);
        SendInventory(s);
        ShowNow(c, DyeingDisplay(c));
        return true;
    }

    /// <summary>Antwort an den Spieler, ohne dass sich etwas geändert hat.</summary>
    private static bool Told(PlayerSession s, string text) => !Reply(s, text);

    /// <summary>Nimmt so viel vom gehaltenen Stapel.</summary>
    private static void TakeHeld(PlayerSession s, int count)
    {
        if (Creative(s)) return;
        var held = s.Inventory.SelectedStack;
        s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - count));
    }

    /// <summary>Gießt aus dem gehaltenen Eimer, höchstens <paramref name="room"/> Liter; so viele waren es.</summary>
    private int PourHeld(PlayerSession s, BlockPos pos, int room)
    {
        var held = s.Inventory.SelectedStack;
        int pour = System.Math.Min(System.Math.Min(LitersPerClick(s), Barrels.LitersIn(held)), room);
        if (pour <= 0) return 0;
        if (!Creative(s)) s.Inventory.SetSlot(s.Inventory.Selected, Barrels.Left(held, Barrels.LitersIn(held) - pour) with { Extra = Barrels.LitersIn(held) > pour ? held.Extra : 0 });
        EmitSound(Sound.Pour, pos.Center);
        return pour;
    }

    // ---------------- Färbekessel ----------------

    /// <summary>In Setting2: die Stufen dieses Gangs, und ob die Ware gebeizt hineinkam.</summary>
    private const int MordantBit = 16, WashesPerSuds = 4;

    private static (int Steps, bool Mordanted) BathOf(BlockContainer c) => (c.Setting2 & 15, (c.Setting2 & MordantBit) != 0);

    private KettleView KettleOf(BlockContainer c)
    {
        var k = KettleState.Unpack(c.Setting);
        var goods = c.Slots[DyeKettle.GoodsSlot];
        var stop = DipStop.None;
        if (!goods.IsEmpty && k.Brew == KettleBrew.Dye && KettleWork(c, k) == 0)
        {
            var (steps, mordanted) = BathOf(c);
            stop = DyeKettle.Dip(k, goods, steps, mordanted).Stop;
            if (stop == DipStop.None && c.Temperature < DyeKettle.Works) stop = DipStop.Cold;
        }
        bool cooks = KettleWork(c, k) > 0;
        return new(k, goods, c.Slots[DyeKettle.MatterSlot], (int)c.Temperature, (int)(100 * (cooks ? c.Progress2 : c.Progress)), FireUnder(c.Pos), stop);
    }

    /// <summary>So lange (Sekunden) kocht, was gerade im Kessel liegt: Pflanzen zum Sud, Lauge mit Fett zu Seife. 0: nichts zu kochen.</summary>
    private static double KettleWork(BlockContainer c, KettleState k)
    {
        var matter = c.Slots[DyeKettle.MatterSlot];
        if (matter.IsEmpty) return 0;
        if (k.Brew is KettleBrew.Water or KettleBrew.Dye && DyeKettle.Of(matter.Id) is not null) return DyeKettle.BoilSeconds;
        return k.Brew == KettleBrew.Lye && DyeKettle.IsFat(matter.Id) && matter.Count >= FatFor(k.Liters) ? DyeKettle.SoapSeconds : 0;
    }

    private static int FatFor(int liters) => (DyeKettle.FatPerKettle * liters + DyeKettle.Liters - 1) / DyeKettle.Liters;

    private void TickKettle(BlockContainer c, double dt)
    {
        var k = KettleState.Unpack(c.Setting);
        bool fire = FireUnder(c.Pos);
        if (c.Temperature <= 0) c.Temperature = 15;
        if (k.Liters == 0)
        {
            c.Temperature = DyeKettle.Warmed((float)c.Temperature, false, 15, 1, dt);
            return;
        }
        float air = (float)System.Math.Clamp(AirTemperature(c.Pos.X, c.Pos.Y, c.Pos.Z), 2, 40);
        c.Temperature = DyeKettle.Warmed((float)c.Temperature, fire, air, k.Liters, dt);
        if (KettleWork(c, k) is var need and > 0)
        {
            if (c.Temperature < DyeKettle.Boils) return;
            c.Progress2 += dt / need;
            if (c.Progress2 < 1) return;
            c.Progress2 = 0;
            var matter = c.Slots[DyeKettle.MatterSlot];
            if (k.Brew == KettleBrew.Lye)
            {
                k = k with { Brew = KettleBrew.Soap };
                c.Slots[DyeKettle.MatterSlot] = matter.WithCount(matter.Count - FatFor(k.Liters));
            }
            else
            {
                int charge = k.Charge + matter.Count * DyeKettle.ChargePerStrength / DyeKettle.PerStrength;
                k = k with { Brew = KettleBrew.Dye, Plant = DyeKettle.Of(matter.Id)!.Plant, Charge = System.Math.Min(charge, DyeKettle.ChargePerStrength * DyeKettle.MostStrength) };
                c.Slots[DyeKettle.MatterSlot] = ItemStack.Empty; // ausgekocht
            }
            c.Setting = k.Pack();
            return;
        }
        c.Progress2 = 0;
        var goods = c.Slots[DyeKettle.GoodsSlot];
        if (goods.IsEmpty || c.Temperature < DyeKettle.Works)
        {
            if (goods.IsEmpty) c.Progress = 0;
            return;
        }
        var (steps, mordanted) = BathOf(c);
        switch (k.Brew)
        {
            case KettleBrew.Dye:
                if (DyeKettle.Dip(k, goods, steps, mordanted).Dye is not { } next) { c.Progress = 0; return; }
                if (!Steeped(c, dt / DyeKettle.DipSeconds)) return;
                c.Slots[DyeKettle.GoodsSlot] = DyeGoods.Colored(goods, next);
                c.Setting = (k with { Charge = k.Charge - DyeGoods.Load(goods) }).Pack();
                c.Setting2 = steps + 1 | (mordanted ? MordantBit : 0);
                EmitSound(Sound.PuddleStir, c.Pos.Center, 0.5f, 1.3f);
                break;
            case KettleBrew.Suds when k.Charge > 0 && !DyeGoods.IsClean(goods):
                if (!Steeped(c, dt / DyeKettle.WashSeconds)) return;
                c.Slots[DyeKettle.GoodsSlot] = DyeGoods.Clean(goods);
                c.Setting = (k with { Charge = k.Charge - 1 }).Pack();
                break;
            case KettleBrew.Water when k.Alum && goods.Id == ItemIds.Linen: // vorbeizen
                if (!Steeped(c, dt / DyeKettle.WashSeconds)) return;
                c.Slots[DyeKettle.GoodsSlot] = goods with { Id = ItemIds.MordantLinen };
                c.Setting = (k with { Alum = false }).Pack();
                break;
            default: c.Progress = 0; break;
        }
    }

    /// <summary>Ein Stück des Gangs; true, wenn er fertig ist.</summary>
    private static bool Steeped(BlockContainer c, double share)
    {
        c.Progress += share;
        if (c.Progress < 1) return false;
        c.Progress = 0;
        return true;
    }

    private bool UseKettle(PlayerSession s, BlockContainer c, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        var k = KettleState.Unpack(c.Setting);
        var goods = c.Slots[DyeKettle.GoodsSlot];
        var matter = c.Slots[DyeKettle.MatterSlot];
        if (held.IsEmpty)
        {
            if (!goods.IsEmpty)
            {
                bool dyed = BathOf(c).Steps > 0; // der Gang hat die Seife verbraucht
                GiveOrDrop(s, k.Liters > 0 ? DyeGoods.Wet(DyeGoods.Clean(goods, DyeGoods.IsClean(goods) && !dyed)) : goods, c.Pos.Center, send: false);
                c.Slots[DyeKettle.GoodsSlot] = ItemStack.Empty;
                (c.Setting2, c.Progress) = (0, 0);
                EmitSound(Sound.Splash, c.Pos.Center, 0.5f, 1.3f);
                return true;
            }
            if (!matter.IsEmpty)
            {
                GiveOrDrop(s, matter, c.Pos.Center, send: false);
                c.Slots[DyeKettle.MatterSlot] = ItemStack.Empty;
                c.Progress2 = 0;
                EmitPut(matter.Id, c.Pos.Center, taken: true);
                return true;
            }
            if (!sneak || k.Brew == KettleBrew.Empty) return false;
            (c.Setting, c.Setting2, c.Progress, c.Progress2) = (0, 0, 0, 0);
            EmitSound(Sound.Pour, c.Pos.Center, 1, 0.85f);
            return true;
        }
        if (held.Id == ItemIds.Bucket) return LadleKettle(s, c, k);
        if (Barrels.LiquidIn(held.Id) is var liquid and not 0)
        {
            if (liquid is not (ItemIds.WaterLiquid or DyeingIds.Lye)) return Told(s, "In den Färbekessel kommen Wasser oder Lauge.");
            bool lye = liquid == DyeingIds.Lye;
            if (k.Brew != KettleBrew.Empty && (lye ? k.Brew != KettleBrew.Lye : k.Brew is not (KettleBrew.Water or KettleBrew.Dye or KettleBrew.Suds)))
                return Told(s, $"Im Kessel ist noch {DyeKettle.BrewName(k)}. Mit leerer Hand und Umschalt ausleeren.");
            int had = k.Liters, pour = PourHeld(s, c.Pos, DyeKettle.Liters - had);
            if (pour == 0) return Told(s, "Der Kessel ist voll.");
            c.Temperature = (System.Math.Max(c.Temperature, 2) * had + 15 * pour) / (had + pour); // Kaltes dazu kühlt
            c.Setting = (k with { Brew = k.Brew == KettleBrew.Empty ? lye ? KettleBrew.Lye : KettleBrew.Water : k.Brew, Liters = had + pour }).Pack();
            return true;
        }
        if (DyeKettle.IsAlum(held.Id))
        {
            if (k.Brew is not (KettleBrew.Water or KettleBrew.Dye)) return Told(s, "Alaun gehört in Wasser oder in einen Farbsud.");
            if (k.Alum) return Told(s, "Darin ist schon Alaun.");
            TakeHeld(s, 1);
            c.Setting = (k with { Alum = true }).Pack();
            EmitSound(Sound.Strew, c.Pos.Center);
            return true;
        }
        if (DyeingIds.IsSoap(held.Id))
        {
            if (!DyeingIds.IsRipeSoap(held.Id)) return Told(s, "Die Seife muss erst reifen.");
            if (k.Brew is not (KettleBrew.Water or KettleBrew.Suds) || k.Alum) return Told(s, "Seife gehört in klares Wasser.");
            if (!matter.IsEmpty) return Told(s, $"Im Kessel liegt noch {ItemRegistry.Describe(matter)}.");
            if (k.Brew == KettleBrew.Suds && k.Charge >= WashesPerSuds) return Told(s, "Die Seifenlauge ist noch frisch.");
            WearSelected(s);
            c.Setting = (k with { Brew = KettleBrew.Suds, Charge = WashesPerSuds }).Pack();
            EmitSound(Sound.Splash, c.Pos.Center, 0.4f, 1.5f);
            return true;
        }
        if (SoapWorks.ScentFrom(held.Id) is var scent and > 0 && k.Brew is KettleBrew.Lye or KettleBrew.Soap)
        {
            if (k.Scent > 0) return Told(s, $"Darin ist schon {SoapWorks.Scents[k.Scent].With}.");
            if (held.Count < SoapWorks.HerbsPerKettle) return Told(s, $"Für den Duft kommen {SoapWorks.HerbsPerKettle} {ItemRegistry.Describe(held)} hinein.");
            TakeHeld(s, SoapWorks.HerbsPerKettle);
            c.Setting = (k with { Scent = scent }).Pack();
            EmitPut(held.Id, c.Pos.Center);
            return true;
        }
        if (DyeKettle.Of(held.Id) is not null || DyeKettle.IsFat(held.Id) || held.Id is DyeingIds.Cocoon or DyeingIds.WoadLeaves or DyeingIds.WoadBall) return FeedKettle(s, c, k, held, matter, sneak);
        return DyeGoods.Takes(held.Id) && SteepGoods(s, c, k, held, goods);
    }

    /// <summary>Pflanzen und Kokons ins Wasser, Fett in die Lauge.</summary>
    private bool FeedKettle(PlayerSession s, BlockContainer c, KettleState k, ItemStack held, ItemStack matter, bool sneak)
    {
        if (held.Id is DyeingIds.WoadLeaves or DyeingIds.WoadBall) return Told(s, "Waid gibt im Kochen kein Blau. Er muss in der Waidküpe gären.");
        if (DyeKettle.IsFat(held.Id))
        {
            if (k.Brew != KettleBrew.Lye) return Told(s, "Fett gehört in Lauge, daraus wird Seife.");
        }
        else if (k.Brew == KettleBrew.Empty) return Told(s, "Erst Wasser in den Kessel gießen.");
        else if (DyeKettle.Of(held.Id) is { } p ? k.Brew is not (KettleBrew.Water or KettleBrew.Dye) || k.Brew == KettleBrew.Dye && k.Plant != p.Plant : k.Brew != KettleBrew.Water || k.Alum)
            return Told(s, $"Im Kessel ist noch {DyeKettle.BrewName(k)}. Mit leerer Hand und Umschalt ausleeren.");
        if (!matter.IsEmpty && matter.Id != held.Id) return Told(s, $"Im Kessel liegt noch {ItemRegistry.Describe(matter)}.");
        int put = System.Math.Min(sneak ? 1 : held.Count, DyeKettle.Room(k, held.Id, matter));
        if (put <= 0) return Told(s, "Mehr passt nicht hinein.");
        c.Slots[DyeKettle.MatterSlot] = held with { Count = matter.Count + put, Data = 0 };
        TakeHeld(s, put);
        EmitPut(held.Id, c.Pos.Center);
        return true;
    }

    private bool SteepGoods(PlayerSession s, BlockContainer c, KettleState k, ItemStack held, ItemStack goods)
    {
        if (k.Brew is KettleBrew.Empty or KettleBrew.Lye or KettleBrew.Soap)
            return Told(s, k.Brew == KettleBrew.Empty ? "Erst Wasser in den Kessel gießen und einen Sud kochen." : $"{DyeKettle.BrewName(k)} ist nichts für Stoff.");
        if (k.Brew == KettleBrew.Dye && DyeGoods.WetOf(held) > 0 && !DyeGoods.IsClean(held) && DyeGoods.ColorOf(held) is not null)
            return Told(s, "Es ist noch nass vom letzten Gang. Erst an der Wäscheleine trocknen.");
        if (!goods.IsEmpty && !goods.SameKind(held)) return Told(s, $"Im Kessel liegt noch {ItemRegistry.Describe(goods)}.");
        if (!goods.IsEmpty && (BathOf(c).Steps > 0 || c.Progress > 0)) return Told(s, "Der Gang läuft schon. Erst herausnehmen.");
        int put = System.Math.Min(held.Count, DyeGoods.Most(held.Id) - goods.Count);
        if (put <= 0) return Told(s, "Mehr passt nicht hinein.");
        c.Slots[DyeKettle.GoodsSlot] = held.WithCount(goods.Count + put);
        c.Setting2 = DyeGoods.IsMordanted(held.Id) ? MordantBit : 0;
        TakeHeld(s, put);
        EmitSound(Sound.Splash, c.Pos.Center, 0.4f, 1.1f);
        return true;
    }

    /// <summary>Mit dem leeren Eimer schöpfen: Wasser, Lauge, Seifenmasse oder einen kräftigen Sud als fertiges Färbebad für Fass, Putz und Farbe.</summary>
    private bool LadleKettle(PlayerSession s, BlockContainer c, KettleState k)
    {
        if (k.Liters == 0) return Told(s, "Der Kessel ist leer.");
        int take = System.Math.Min(LitersPerClick(s), k.Liters);
        ushort liquid;
        switch (k.Brew)
        {
            case KettleBrew.Water when !k.Alum: liquid = ItemIds.WaterLiquid; break;
            case KettleBrew.Lye: liquid = DyeingIds.Lye; break;
            case KettleBrew.Soap: liquid = DyeingIds.SoapMass; break;
            case KettleBrew.Dye:
                var p = DyeKettle.Of(k.Plant)!;
                if (k.Strength < 2 || k.Charge < take) return Told(s, "Der Sud ist zu schwach für ein Färbebad. Er braucht mehr Pflanzen.");
                if (p.NeedsAlum && !k.Alum) return Told(s, "Als Färbebad hält der Sud nur mit Alaun.");
                liquid = ItemIds.DyeBathOf(Shades.Base(p.Steps[1]));
                break;
            default: return Told(s, "Das gehört nicht in den Eimer. Mit leerer Hand und Umschalt ausleeren.");
        }
        if (k.Liters == take && !c.IsEmpty) return Told(s, "Erst herausnehmen, was noch darin liegt.");
        SwapOneHeld(s, Barrels.Bucket(liquid, take) with { Extra = k.Brew == KettleBrew.Soap ? k.Scent : 0 });
        int charge = k.Brew == KettleBrew.Dye ? k.Charge - (k.Charge * take + k.Liters - 1) / k.Liters : k.Charge;
        c.Setting = k.Liters == take ? 0 : (k with { Liters = k.Liters - take, Charge = charge }).Pack();
        c.Progress2 = 0;
        EmitSound(Sound.Pour, c.Pos.Center);
        return true;
    }

    // ---------------- Waidküpe ----------------

    /// <summary>Die Küpe gärt (Progress2), die Ware taucht ein und kommt an die Luft (Progress).</summary>
    private void FermentVat(BlockContainer c, double hours)
    {
        c.Progress2 = System.Math.Min(1, c.Progress2 + hours / WoadVat.FermentHours);
        if (c.Progress2 > 1 - 1e-9) (c.Progress2, c.Setting) = (1, (WoadVat.State.Unpack(c.Setting) with { Left = WoadVat.Charge }).Pack());
    }

    private void TickVat(BlockContainer c, double dt)
    {
        var v = WoadVat.State.Unpack(c.Setting);
        if (v.Step is not (VatStep.Dipping or VatStep.Airing)) return;
        if (!Steeped(c, dt / (v.Step == VatStep.Dipping ? WoadVat.DipSeconds : WoadVat.AirSeconds))) return;
        if (v.Step == VatStep.Airing)
        {
            c.Setting = (v with { Step = VatStep.Done }).Pack();
            return;
        }
        var goods = c.Slots[0];
        if (DyeKettle.Next(DyeGoods.ColorOf(goods), DyeKettle.WoadSteps) is { } blue) c.Slots[0] = DyeGoods.Wet(DyeGoods.Clean(DyeGoods.Colored(goods, blue), false));
        c.Setting = (v with { Step = VatStep.Airing, Left = System.Math.Max(0, v.Left - DyeGoods.Load(goods)) }).Pack();
        EmitSound(Sound.Splash, c.Pos.Center, 0.5f, 1.2f);
    }

    private bool UseVat(PlayerSession s, BlockContainer c, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        var v = WoadVat.State.Unpack(c.Setting);
        var goods = c.Slots[0];
        bool ready = c.Progress2 >= 1;
        if (held.IsEmpty)
        {
            if (!goods.IsEmpty)
            {
                if (v.Step != VatStep.Done) return Told(s, v.Step == VatStep.Dipping ? "Es liegt noch in der Küpe." : "Es wird gerade erst blau. Lass es noch an der Luft.");
                if (sneak) return DipVat(s, c, v, goods);
                GiveOrDrop(s, goods, c.Pos.Center, send: false);
                c.Slots[0] = ItemStack.Empty;
                c.Setting = (v with { Step = VatStep.None }).Pack();
                EmitPut(goods.Id, c.Pos.Center, taken: true);
                return true;
            }
            if (!sneak || v.Liters == 0) return false;
            (c.Setting, c.Progress, c.Progress2) = (0, 0, 0);
            EmitSound(Sound.Pour, c.Pos.Center, 1, 0.8f);
            return true;
        }
        if (Barrels.LiquidIn(held.Id) is var liquid and not 0)
        {
            if (liquid is not (ItemIds.WaterLiquid or DyeingIds.Lye)) return Told(s, "In die Waidküpe kommen Wasser oder Lauge.");
            if (PourHeld(s, c.Pos, WoadVat.Liters - v.Liters) is var pour && pour == 0) return Told(s, "Die Küpe ist voll.");
            c.Setting = (v with { Liters = v.Liters + pour, Lye = v.Lye || liquid == DyeingIds.Lye }).Pack();
            return true;
        }
        if (WoadVat.IsAlkali(held.Id))
        {
            if (v.Liters == 0) return Told(s, "Erst Wasser in die Küpe gießen.");
            if (v.Lye) return Told(s, "Die Lauge ist stark genug.");
            if (held.Count < WoadVat.AshNeeded) return Told(s, $"Es braucht {WoadVat.AshNeeded} {ItemRegistry.Describe(held)}.");
            TakeHeld(s, WoadVat.AshNeeded);
            c.Setting = (v with { Lye = true }).Pack();
            EmitSound(Sound.Strew, c.Pos.Center);
            return true;
        }
        if (held.Id == DyeingIds.WoadBall)
        {
            if (v.Liters == 0) return Told(s, "Erst Wasser in die Küpe gießen.");
            int put = System.Math.Min(held.Count, WoadVat.BallsNeeded - v.Balls);
            if (put <= 0) return Told(s, ready && v.Left <= 0 ? "Diese Küpe ist verbraucht. Mit leerer Hand und Umschalt ausleeren." : "Es sind genug Waidkugeln darin.");
            TakeHeld(s, put);
            c.Setting = (v with { Balls = v.Balls + put }).Pack();
            EmitSound(Sound.Splash, c.Pos.Center, 0.4f, 1.1f);
            return true;
        }
        if (!DyeGoods.Takes(held.Id)) return false;
        if (!ready) return Told(s, v.IsSet ? "Die Küpe gärt noch." : "Die Küpe ist noch nicht angesetzt.");
        if (!goods.IsEmpty) return Told(s, "Erst das herausnehmen, was über der Küpe hängt.");
        var batch = held.WithCount(System.Math.Min(held.Count, DyeGoods.Most(held.Id)));
        if (!DipVat(s, c, v, batch)) return false;
        TakeHeld(s, batch.Count);
        return true;
    }

    private bool DipVat(PlayerSession s, BlockContainer c, WoadVat.State v, ItemStack goods)
    {
        if (DyeKettle.Next(DyeGoods.ColorOf(goods), DyeKettle.WoadSteps) is not { } blue || DyeGoods.Colored(goods, blue) is var after && after.Id == goods.Id && after.Hue == goods.Hue)
            return Told(s, "Tiefer wird die Farbe in der Küpe nicht.");
        if (v.Left < DyeGoods.Load(goods)) return Told(s, "Dafür reicht der Farbstoff nicht mehr.");
        c.Slots[0] = goods;
        c.Progress = 0;
        c.Setting = (v with { Step = VatStep.Dipping }).Pack();
        EmitSound(Sound.Splash, c.Pos.Center, 0.5f);
        return true;
    }

    // ---------------- Wäscheleine ----------------

    /// <summary>Trocknet so viele Stunden bei gutem Wetter. Alle Plätze teilen sich eine Uhr (Progress), jeder verliert seine Nässe in eigenen Schritten.</summary>
    private static void DryLine(BlockContainer c, double hours)
    {
        if (hours <= 0) return;
        double from = c.Progress, to = from + hours;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            int wet = DyeGoods.WetOf(c.Slots[i]);
            if (wet == 0) continue;
            double step = WashLine.HoursFor(c.Slots[i].Id) / DyeGoods.Soaked;
            int drops = (int)(System.Math.Floor(to / step + 1e-9) - System.Math.Floor(from / step + 1e-9));
            if (drops > 0) c.Slots[i] = DyeGoods.Wet(c.Slots[i], wet - drops);
        }
        c.Progress = to % (WashLine.Hours * WashLine.WoolHours);
    }

    private bool UseLine(PlayerSession s, BlockContainer c)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty)
        {
            int at = Array.FindIndex(c.Slots, x => !x.IsEmpty && DyeGoods.WetOf(x) == 0); // das Trockene zuerst
            if (at < 0) at = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
            if (at < 0) return false;
            EmitPut(c.Slots[at].Id, c.Pos.Center, taken: true);
            GiveOrDrop(s, c.Slots[at], c.Pos.Center, send: false);
            c.Slots[at] = ItemStack.Empty;
            return true;
        }
        if (!DyeGoods.Takes(held.Id)) return false;
        int free = Array.FindIndex(c.Slots, x => x.IsEmpty);
        if (free < 0) return Told(s, "Auf diesem Stück Leine ist kein Platz mehr.");
        int put = System.Math.Min(held.Count, WashLine.Most(held.Id));
        c.Slots[free] = held.WithCount(put);
        TakeHeld(s, put);
        EmitPut(held.Id, c.Pos.Center);
        return true;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests und den Probelauf: das Gerät an dieser Stelle ändern und gleich zeigen.</summary>
    public void DyeingForTest(BlockPos pos, Action<BlockContainer> change) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { } c || !DyeingIds.IsKind(c.Kind)) return;
        change(c);
        _active.Add(pos);
        ShowNow(c, DyeingDisplay(c));
    });

    /// <summary>Für Tests: das Gerät so viele Sekunden arbeiten lassen und so viele Spielstunden altern lassen.</summary>
    public void AdvanceDyeingForTest(BlockPos pos, double seconds, double hours = 0) => DyeingForTest(pos, c =>
    {
        for (double left = seconds; left > 1e-9; left -= 0.25) TickDyeWork(c, System.Math.Min(0.25, left));
        if (hours <= 0) return;
        c.Timer = _calendar.TotalDays - hours / 24;
        TickDyeDays(c);
    });
}
