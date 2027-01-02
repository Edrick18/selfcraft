using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using MouldStage = Selfcraft.Core.Content.SoapWorks.Stage;
using TrayStage = Selfcraft.Core.Content.Silkworms.Stage;

namespace Selfcraft.Core.Server;

/// <summary>Paket Dyeing am Server: Laub pflücken, Raupengestell, Haspel, Seifenform und Waschen mit Seife.</summary>
public sealed partial class GameServer
{
    // ---------------- Maulbeerlaub ----------------

    /// <summary>Rechtsklick auf das Laub eines Maulbeerbaums ohne reife Früchte: eine Handvoll Blätter, manchmal mit einem Gelege darunter. Der Ast ist dann eine Weile kahl.</summary>
    private bool PluckMulberry(PlayerSession s, BlockPos pos, ushort block)
    {
        if (s.Dead || !InReach(s, pos)) return true;
        if (!_fruitCells.TryGetValue(pos, out var cell) || cell.Wood || !_fruitTrees.TryGetValue(cell.Root, out var tree)) return false;
        AdvanceTree(tree, Bushes.StepAt(_calendar.TotalDays));
        if (!_fruitCells.TryGetValue(pos, out cell) || cell.Wood || !Stands(tree)) return true;
        var limb = tree.Limbs[cell.Limb];
        var spot = (pos.X - tree.Root.X, pos.Y - tree.Root.Y, pos.Z - tree.Root.Z);
        if (FruitTrees.FormOf(_world.GetBlock(pos)) == FruitForm.Bare || limb.Plucked.TryGetValue(spot, out double day) && _calendar.TotalDays - day < Silkworms.RegrowDays)
        {
            ShowTree(tree);
            return Reply(s, "Dieser Ast ist kahl.");
        }
        limb.Plucked[spot] = _calendar.TotalDays;
        tree.Touched = true;
        ShowTree(tree);
        EmitSound(Sound.Pluck, pos.Center);
        GiveOrDrop(s, DyeingIds.MulberryLeaves, _rng.Next(Silkworms.PickLeast, Silkworms.PickMost + 1), pos.Center);
        if (_rng.NextDouble() < Silkworms.FindChance) GiveOrDrop(s, DyeingIds.SilkEggs, 1, pos.Center);
        return true;
    }

    // ---------------- Raupengestell ----------------

    /// <summary>In Setting die Stufe, in Progress ihr Anteil, in Setting2 die Blätter, die in dieser Stufe schon gefressen sind.</summary>
    private ItemStack[] TrayDisplay(BlockContainer c)
    {
        var stage = (TrayStage)c.Setting;
        int leaves = c.Slots[Silkworms.LeafSlot].Count, clutches = c.Slots[Silkworms.WormSlot].Count;
        if (stage == TrayStage.Empty && leaves == 0) return [];
        bool cold = stage is not (TrayStage.Empty or TrayStage.Cocoons) && StoreClimate(c.Pos).Temperature is var t && (AirTemperatureForTest ?? t) < Silkworms.Warm;
        bool hungry = Silkworms.IsWorm(stage) && leaves == 0 && Hungers(c, stage, clutches);
        return DyeWorks.Show(new TrayView(stage, clutches, leaves, c.Slots[Silkworms.CocoonSlot].Count, (int)(c.Progress * 100), cold, hungry));
    }

    private static bool Hungers(BlockContainer c, TrayStage stage, int clutches) =>
        Silkworms.Leaves(stage) * clutches is var need && c.Setting2 < need && c.Progress * need >= c.Setting2 - 1e-9;

    /// <summary>So viele Spielstunden auf dem Gestell. Fehlt Laub, bleibt die Stufe stehen; zu kalt ruht alles.</summary>
    private static void GrowWorms(BlockContainer c, double hours, double temperature)
    {
        while (hours > 1e-9 && c.Setting != (int)TrayStage.Empty)
        {
            var stage = (TrayStage)c.Setting;
            if (stage != TrayStage.Cocoons && temperature < Silkworms.Warm) return;
            int clutches = c.Slots[Silkworms.WormSlot].Count, need = Silkworms.Leaves(stage) * clutches;
            double full = Silkworms.Hours(stage), most = 1;
            if (need > 0)
            {
                while (Hungers(c, stage, clutches) && !c.Slots[Silkworms.LeafSlot].IsEmpty)
                {
                    c.Slots[Silkworms.LeafSlot] = c.Slots[Silkworms.LeafSlot].WithCount(c.Slots[Silkworms.LeafSlot].Count - 1);
                    c.Setting2++;
                }
                if (Hungers(c, stage, clutches)) return; // wartet auf Laub
                most = System.Math.Min(1, (double)c.Setting2 / need); // so weit reicht, was gefressen ist
            }
            double step = System.Math.Min(hours, (most - c.Progress) * full);
            c.Progress += step / full;
            hours -= System.Math.Max(step, 1e-6);
            if (c.Progress < 1 - 1e-9) continue;
            (c.Progress, c.Setting2) = (0, 0);
            switch (stage)
            {
                case TrayStage.Spinning:
                    c.Slots[Silkworms.CocoonSlot] = new ItemStack(DyeingIds.Cocoon, clutches * Silkworms.PerClutch);
                    c.Slots[Silkworms.WormSlot] = ItemStack.Empty;
                    c.Setting = (int)TrayStage.Cocoons;
                    break;
                case TrayStage.Cocoons: // die Falter sind geschlüpft und haben gelegt
                    c.Slots[Silkworms.WormSlot] = new ItemStack(DyeingIds.SilkEggs, Silkworms.Clutches(c.Slots[Silkworms.CocoonSlot].Count));
                    c.Slots[Silkworms.CocoonSlot] = ItemStack.Empty;
                    c.Setting = (int)TrayStage.Eggs;
                    return; // neue Eier ruhen bis zum nächsten Blick: So findet man sie vor
                default: c.Setting++; break;
            }
        }
    }

    private bool UseTray(PlayerSession s, BlockContainer c, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        var stage = (TrayStage)c.Setting;
        ref var worms = ref c.Slots[Silkworms.WormSlot];
        ref var leaves = ref c.Slots[Silkworms.LeafSlot];
        ref var cocoons = ref c.Slots[Silkworms.CocoonSlot];
        if (held.Id == DyeingIds.SilkEggs && !held.IsEmpty)
        {
            if (stage is not (TrayStage.Empty or TrayStage.Eggs)) return Told(s, "Erst wenn die Kokons abgenommen sind, ist wieder Platz für Eier.");
            int put = System.Math.Min(sneak ? 1 : held.Count, Silkworms.MostClutches - worms.Count);
            if (put <= 0) return Told(s, "Mehr Gelege trägt das Gestell nicht.");
            worms = new ItemStack(DyeingIds.SilkEggs, worms.Count + put);
            c.Setting = (int)TrayStage.Eggs;
            c.Progress = 0;
            c.Timer = _calendar.TotalDays;
            TakeHeld(s, put);
            EmitPut(held.Id, c.Pos.Center);
            return true;
        }
        if (held.Id == DyeingIds.MulberryLeaves && !held.IsEmpty)
        {
            int put = System.Math.Min(sneak ? 1 : held.Count, Silkworms.MostLeaves - leaves.Count);
            if (put <= 0) return Told(s, "Es liegt genug Laub darauf.");
            leaves = new ItemStack(DyeingIds.MulberryLeaves, leaves.Count + put);
            TakeHeld(s, put);
            EmitPut(held.Id, c.Pos.Center);
            return true;
        }
        if (!held.IsEmpty) return false;
        ref var take = ref cocoons;
        if (stage == TrayStage.Cocoons && !sneak) c.Setting = (int)TrayStage.Empty;
        else if (sneak && !leaves.IsEmpty) take = ref leaves;
        else if (stage == TrayStage.Eggs)
        {
            take = ref worms;
            c.Setting = (int)TrayStage.Empty;
        }
        else return stage != TrayStage.Empty && Told(s, $"{Silkworms.StageName(stage)}: Lass sie in Ruhe.");
        if (take.IsEmpty) return false;
        EmitPut(take.Id, c.Pos.Center, taken: true);
        GiveOrDrop(s, take, c.Pos.Center, send: false);
        take = ItemStack.Empty;
        if (c.Setting == (int)TrayStage.Empty) (c.Progress, c.Setting2) = (0, 0);
        return true;
    }

    // ---------------- Haspel ----------------

    /// <summary>Was ihr fehlt; <paramref name="kettle"/> ist der Kessel vor ihr.</summary>
    private ReelStop ReelStopOf(BlockContainer c, out BlockContainer? kettle)
    {
        var ahead = Ahead(c.Pos, DyeingIds.Facing(_world.GetBlock(c.Pos)));
        kettle = Loaded(ahead) && DyeingIds.IsKettle(_world.GetBlock(ahead)) ? ContainerAt(ahead) : null;
        if (kettle is null) return ReelStop.NoKettle;
        if (KettleState.Unpack(kettle.Setting).Brew != KettleBrew.Water) return ReelStop.NoWater;
        var inside = kettle.Slots[DyeKettle.MatterSlot];
        if (inside.Id != DyeingIds.Cocoon || inside.Count < Silkworms.PerSkein) return ReelStop.NoCocoons;
        if (kettle.Temperature < Silkworms.HotEnough) return ReelStop.Cold;
        return c.Slots[0].Count >= Silkworms.MostSkeins ? ReelStop.Full : ReelStop.None;
    }

    private void TickReel(BlockContainer c, double dt)
    {
        if (!HandTurned(c.Pos) || ReelStopOf(c, out var kettle) != ReelStop.None) return;
        if (!Steeped(c, dt / Silkworms.ReelSeconds)) return;
        var inside = kettle!.Slots[DyeKettle.MatterSlot];
        kettle.Slots[DyeKettle.MatterSlot] = inside.WithCount(inside.Count - Silkworms.PerSkein);
        c.Slots[0] = new ItemStack(DyeingIds.RawSilk, c.Slots[0].Count + 1);
        ShowNow(kettle, DyeingDisplay(kettle));
        EmitSound(Sound.Splash, kettle.Pos.Center, 0.3f, 1.6f);
    }

    private bool UseReel(PlayerSession s, BlockContainer c)
    {
        if (!s.Inventory.SelectedStack.IsEmpty) return false;
        if (c.Slots[0].IsEmpty) return ReelStopOf(c, out _) is var stop && stop != ReelStop.None && Told(s, DyeWorks.Why(stop)); // gedreht wird mit gehaltener Taste (HandleGrind)
        GiveOrDrop(s, c.Slots[0], c.Pos.Center, send: false);
        c.Slots[0] = ItemStack.Empty;
        EmitPut(DyeingIds.RawSilk, c.Pos.Center, taken: true);
        return true;
    }

    // ---------------- Seifenform ----------------

    /// <summary>In Setting die Stufe, in Setting2 der Duft, in Progress der Anteil; die geschnittenen Stücke liegen im Feld.</summary>
    private static void RipenSoap(BlockContainer c, double hours)
    {
        bool poured = (MouldStage)c.Setting == MouldStage.Poured;
        c.Progress += hours / (poured ? SoapWorks.SetHours : SoapWorks.RipeHours);
        if (c.Progress < 1 - 1e-9) return;
        c.Progress = 0;
        c.Setting = (int)(poured ? MouldStage.Firm : MouldStage.Ripe);
        if (!poured) c.Slots[0] = new ItemStack((ushort)(DyeingIds.Soap + c.Setting2), c.Slots[0].Count);
    }

    private bool UseMould(PlayerSession s, BlockContainer c)
    {
        var held = s.Inventory.SelectedStack;
        var stage = (MouldStage)c.Setting;
        if (held.Id == DyeingIds.BucketSoap && !held.IsEmpty)
        {
            if (stage != MouldStage.Empty) return Told(s, "In der Form ist noch Seife.");
            if (Barrels.LitersIn(held) < SoapWorks.Liters) return Told(s, $"Die Form braucht einen vollen Eimer, {SoapWorks.Liters} l.");
            (c.Setting, c.Setting2, c.Progress, c.Timer) = ((int)MouldStage.Poured, System.Math.Clamp(held.Extra, 0, DyeingIds.Scents - 1), 0, _calendar.TotalDays);
            if (!Creative(s)) s.Inventory.SetSlot(s.Inventory.Selected, new ItemStack(ItemIds.Bucket, 1));
            EmitSound(Sound.Pour, c.Pos.Center, 1, 0.8f);
            return true;
        }
        if (ItemRegistry.Tool(held)?.Kind == ToolKind.Knife)
        {
            if (stage != MouldStage.Firm) return stage == MouldStage.Poured && Told(s, "Die Masse ist noch weich.");
            c.Slots[0] = new ItemStack((ushort)(DyeingIds.FreshSoap + c.Setting2), SoapWorks.Bars);
            (c.Setting, c.Progress, c.Timer) = ((int)MouldStage.Cut, 0, _calendar.TotalDays);
            WearSelected(s);
            EmitSound(Sound.Carve, c.Pos.Center, 0.8f, 1.3f);
            return true;
        }
        if (!held.IsEmpty || c.Slots[0].IsEmpty) return held.IsEmpty && stage == MouldStage.Firm && Told(s, "Fest. Mit dem Messer schneiden.");
        var bars = c.Slots[0];
        EmitPut(bars.Id, c.Pos.Center, taken: true);
        if (ItemRegistry.MaxStack(bars.Id) >= bars.Count) GiveOrDrop(s, bars, c.Pos.Center, send: false);
        else for (int i = 0; i < bars.Count; i++) GiveOrDrop(s, bars.WithCount(1), c.Pos.Center, send: false);
        c.Slots[0] = ItemStack.Empty;
        (c.Setting, c.Setting2, c.Progress) = (0, 0, 0);
        return true;
    }

    // ---------------- Waschen ----------------

    /// <summary>Rechtsklick mit Seife am Waschbecken, an Wanne, Dusche, Brunnen, Regentonne oder am Wasser (<see cref="SoapMsg"/>).</summary>
    internal void WashWithSoap(int player, BlockPos at)
    {
        if (PlayerById(player) is not { Dead: false } s || !DyeingIds.IsSoap(s.Inventory.SelectedStack.Id)) return;
        if (!DyeingIds.IsRipeSoap(s.Inventory.SelectedStack.Id))
        {
            Reply(s, "Die Seife muss erst reifen.");
            return;
        }
        if (!WashesAt(s, at))
        {
            Reply(s, "Zum Waschen braucht es Wasser: Becken, Wanne, Dusche oder ein Ufer.");
            return;
        }
        if (s.Vitals.Washed > SoapWorks.FreshHours * 0.9)
        {
            Reply(s, "Du bist schon sauber.");
            return;
        }
        WearSelected(s);
        s.Vitals.Washed = (float)SoapWorks.FreshHours;
        EmitSound(Sound.Splash, s.Position + new Vec3d(0, 1, 0), 0.5f, 1.4f);
        SendStats(s);
        Reply(s, "Frisch gewaschen.");
    }

    private bool WashesAt(PlayerSession s, BlockPos at)
    {
        if (Bathing(s) > 0) return true;
        var feet = s.Position.ToBlockPos();
        if (BlockRegistry.IsLiquid(_world.GetBlock(feet))) return true;
        if (!InReachUse(s, at)) return false;
        ushort id = _world.GetBlock(at);
        if (BlockRegistry.IsLiquid(id)) return true;
        if (HouseIds.Is(id) && HouseIds.PartOf(id) is HousePart.Basin or HousePart.Sink or HousePart.Tub or HousePart.Shower)
            return HasTapWater(HouseIds.Group(at, id).First().Pos) || HouseIds.Is(id, HousePart.Tub) && HouseIds.TubLevel(id) > 0;
        if (LeisureIds.IsBasin(id) || LeisureIds.IsBowl(id) || LeisureIds.IsBirdbath(id)) return true;
        return ContainerAt(at) is { } c && (c.Kind is ContainerKind.Barrel or GardenIds.RainBarrelKind && c.Slots.Any(x => x.Id == ItemIds.WaterLiquid && !x.IsEmpty)
            || c.Kind == DyeingIds.KettleKind && KettleState.Unpack(c.Setting).Brew is KettleBrew.Water or KettleBrew.Suds && c.Temperature < 50);
    }

    /// <summary>Für Tests: wie lange ein Spieler noch frisch gewaschen ist (Spielstunden).</summary>
    public float WashedForTest(string name)
    {
        float left = 0;
        RunOnTick(() => left = _players.Values.FirstOrDefault(p => p.Name == name)?.Vitals.Washed ?? 0);
        return left;
    }
}
