using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Pilzzucht: das Myzel aus Brut. Es ist eine Stelle wie jede andere (GameServer.Mushrooms.cs), nur von Hand angelegt: Hier steht, was an ihrem Wirt hängt – Feuchte, Luft im Raum, Dunkelheit, wohin
/// die Pilze kommen, was am Ende übrig bleibt – und was der Spieler darüber erfährt.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Die Stelle aus Brut in diesem Block, auch wenn ihre Säule eben erst geladen ist.</summary>
    private Mycelium? FarmAt(BlockPos pos)
    {
        if (_myceliumAt.TryGetValue(pos, out var m)) return m.Farmed ? m : null;
        return _keptMycelia.TryGetValue(ColumnOf(pos), out var kept) ? Array.Find(kept, k => k.Pos == pos && k.Farmed && !k.Dead) : null;
    }

    /// <summary>Die Brut ist an ihrem Platz: Ab jetzt lebt hier Myzel, so feucht, wie es der Boden daneben hergibt.</summary>
    private void PlantFarm(Mushroom kind, BlockPos pos, MyceliumHost host)
    {
        var rhythm = ShroomFarm.RhythmOf(host);
        double now = _calendar.TotalDays;
        var m = Mycelium.Planted(kind, pos, host, ShroomFarm.LifeOf(_info.Seed, kind, host), now, rhythm.RunUp, rhythm.Flushes);
        (m.Moisture, m.MoistTo) = (WaterBeside(m), now);
        AddMycelium(m);
    }

    // ---------------- Feuchte, Luft, Dunkelheit ----------------

    /// <summary>So feucht hält Wasser in der Nähe den Boden, wie beim Acker; Beet, Kasten und Stamm stehen darauf.</summary>
    private double WaterBeside(Mycelium m) => Farming.MoistureFromWater(Farming.WaterDistance(_world, m.Host == MyceliumHost.Ground ? m.Pos : m.Pos.Offset(0, -1, 0)));

    /// <summary>Fällt hier Regen hin (Laub lässt ihn durch), und beschattet ein Blätterdach die Stelle?</summary>
    private (bool Rain, bool Shade) SkyOver(BlockPos pos)
    {
        bool shade = false;
        for (int y = pos.Y + 1; y < WorldConstants.WorldHeight; y++)
        {
            ushort id = _world.GetBlock(pos.X, y, pos.Z);
            if (Trees.IsLeaves(id)) shade = true;
            else if (Weather.StopsRain(id)) return (false, shade);
        }
        return (true, shade);
    }

    /// <summary>
    /// Rechnet die Feuchte bis zu einer Zeit weiter, in Schritten wie beim Acker: Sie verdunstet, unter freiem Himmel ohne Blätterdach doppelt so schnell, Wasser in der Nähe hält sie, Regen
    /// macht nass. Kommt sie an einem Mittag vorbei, merkt sie sich, ob dieser Tag zählt: Ist jemand da, gilt dafür die Luft, wie sie mittags wirklich war, auch die von einem Feuer im Raum.
    /// </summary>
    private void WetFarm(Mycelium m, double time)
    {
        double from = System.Math.Max(m.MoistTo, time - Mycelium.CatchUpDays - 1);
        if (time <= from) return;
        const double step = Farming.StepHours / 24;
        double least = WaterBeside(m);
        var (rain, shade) = SkyOver(m.Pos);
        double dry = 24 * Farming.DryPerHour * (rain && !shade ? ShroomFarm.OpenDrying : 1);
        // War lange niemand da, goss auch kein Beregner; was er sonst versorgt, blieb trotzdem feucht
        if (m.Sprinkled > 0 && from - m.Sprinkled < Controls.KeptDays && _calendar.TotalDays - from >= 2 * step) least = System.Math.Max(least, Controls.KeptMoisture);
        while (from < time)
        {
            double to = System.Math.Min(time, from + step);
            m.Moisture = System.Math.Max(m.Moisture - (to - from) * dry, least);
            if (rain && Weather.At(FrontAt(to), RainAt(m.Pos.X, m.Pos.Z), ShroomAir(m.Pos, to), _weatherForce) is { Raining: true } weather)
                m.Moisture = System.Math.Max(m.Moisture, Weather.MoistureFromRain(weather.Precipitation));
            if (System.Math.Floor(to - 0.5) > System.Math.Floor(from - 0.5))
                m.GoodNoon = m.Moisture >= Farming.MinMoisture && ShroomFarm.IsWarm(m.Host, FarmAir(m, System.Math.Floor(to - 0.5) + 0.5)) && (m.Host != MyceliumHost.Box || IsDark(m.Pos));
            from = to;
        }
        m.MoistTo = time;
    }

    /// <summary>Zählt dieser Tag (<paramref name="noon"/>: sein Mittag)?</summary>
    private bool FarmNoon(Mycelium m, double noon)
    {
        WetFarm(m, noon);
        return m.GoodNoon;
    }

    private bool IsDark(BlockPos pos) => LightRegion.At(_world, pos.X, pos.Y, pos.Z) is { Sky: 0, Block: <= ShroomFarm.MostLight };

    /// <summary>Die Luft an der Stelle: draußen das Wetter, im Raum seine Luft (Keller, Ofen, Glasdach, Klimagerät).</summary>
    private double FarmAir(Mycelium m, double time)
    {
        double outside = ShroomAir(m.Pos, time);
        if (RoomWith(m.Host == MyceliumHost.Ground ? m.Pos.Offset(0, 1, 0) : m.Pos) is not { } room) return outside;
        return KeptClimate(room, outside, past: _calendar.TotalDays - time > ClimatePastDays) ?? NaturalClimate(room, outside);
    }

    // ---------------- Pilze ----------------

    /// <summary>
    /// Wohin die Pilze eines Schubs kommen. Auf Beet und Kasten an gewürfelte Plätze (<see cref="ShroomBeds.Spots"/>, als Seite gemerkt). Am liegenden Stamm an seine freien Seiten: Baumpilze
    /// ringsum an die Rinde, die übrigen obenauf oder daneben in die Erde.
    /// </summary>
    private List<ShroomFruit> FarmFruits(Mycelium m)
    {
        var rhythm = ShroomFarm.RhythmOf(m.Host);
        long roll = m.Roll(_info.Seed, next: true);
        int count = rhythm.Least + (int)(Hashing.Unit(roll, 0, 0, 2) * (rhythm.Most - rhythm.Least + 1));
        List<ShroomFruit> places = m.Host == MyceliumHost.LaidLog ? [] : [.. Enumerable.Range(0, ShroomBeds.Spots.Length).Select(i => new ShroomFruit(m.Pos, i))];
        if (m.Host == MyceliumHost.LaidLog)
        {
            bool onTrunk = Mushrooms.Of(m.Kind) is { OnTrunk: true };
            for (int away = 0; away < 4; away++)
            {
                var (dx, dz) = Facings.Dir(away);
                places.Add(new(m.Pos.Offset(dx, 0, dz), onTrunk ? away + 2 & 3 : 0)); // der Stamm steht in der Gegenrichtung
            }
            if (!onTrunk) places.Add(new(m.Pos.Offset(0, 1, 0)));
            places.RemoveAll(f => !HasRoom(m, f));
        }
        return [.. places.OrderBy(f => Hashing.Unit(roll, f.Pos.X * 5 + f.Side, f.Pos.Y, f.Pos.Z)).Take(count)];
    }

    /// <summary>Ist am Stamm hier Platz, und hat der Pilz Halt?</summary>
    private bool HasRoom(Mycelium m, ShroomFruit f) =>
        GivesWay(_world.GetBlock(f.Pos)) && (Mushrooms.Of(m.Kind) is { OnTrunk: true } || f.Pos.Y > m.Pos.Y || Mushrooms.Feeds(_world.GetBlock(f.Pos.Offset(0, -1, 0))));

    private bool ShowFarmFruit(Mycelium m, ShroomFruit f)
    {
        if (m.Host != MyceliumHost.LaidLog) return true;
        if (!HasRoom(m, f)) return false;
        SetMushroom(f.Pos, (ushort)(m.Kind + f.Side)); // von selbst gewachsen: Eine wilde Stelle, die denselben Platz meint, zählt das nicht als Eingriff
        return true;
    }

    /// <summary>Pflückt alles, was auf diesem Beet oder Kasten steht. Falsch, wenn da nichts ist.</summary>
    private bool PickFarm(PlayerSession s, BlockPos pos)
    {
        if (FarmAt(pos) is not { Fruits.Count: > 0, Host: MyceliumHost.StrawBed or MyceliumHost.Box } m) return false;
        GiveOrDrop(s, new ItemStack(m.Kind, m.Fruits.Count), pos.Center + new Vec3d(0, 0.5, 0));
        EmitSound(Audio.Sounds.Broken(m.Kind, null), pos.Center);
        foreach (var fruit in m.Fruits) FruitGone(m, fruit);
        return true;
    }

    // ---------------- Pflege und Ende ----------------

    /// <summary>Nach jedem Blick auf die Stelle: Feuchte und Aussehen nachziehen; ohne lebenden Baum stirbt, was von ihm lebt.</summary>
    private void TendFarm(Mycelium m)
    {
        if (m.Dead) return;
        if (_calendar.TotalDays - m.MoistTo >= 1 / 24.0) WetFarm(m, _calendar.TotalDays);
        if (m.Host == MyceliumHost.Ground && !HasTreeStill(m)) KillMycelium(m);
        else if (m.Host == MyceliumHost.StrawBed && ContainerAt(m.Pos) is { Kind: ContainerKind.StrawBed } c) ShowBed(c);
    }

    /// <summary>Arten der Wiese brauchen keinen Baum; die übrigen einen passenden, der noch lebt.</summary>
    private bool HasTreeStill(Mycelium m) => Mushrooms.Of(m.Kind) is not { } kind || kind.Diet.HasFlag(ShroomDiet.Meadow) || ShroomFarm.HasTree(_world, m.Pos, kind);

    /// <summary>Ein Baum ist gefällt: Was von Hand an seinem Fuß angelegt war, stirbt mit ihm, wenn kein anderer passender danebensteht. Wildes Myzel bleibt, wie in Vintage Story.</summary>
    private void TreeFelled(BlockPos start)
    {
        const int r = ShroomFarm.TreeReach;
        for (int dy = -4; dy <= 1; dy++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
            if (_myceliumAt.TryGetValue(start.Offset(dx, dy, dz), out var m) && m is { Farmed: true, Host: MyceliumHost.Ground } && !HasTreeStill(m)) KillMycelium(m);
    }

    /// <summary>
    /// Was aus Brut wuchs und tot ist, muss sich niemand merken; was auf Beet oder Kasten stand, fällt herunter. Stehen von einer Stelle im Boden oder am Stamm noch Pilze, bleibt sie wie eine
    /// wilde im Spielstand, sonst nähme sie das nächste Laden weg. Wahr, wenn sie vergessen ist.
    /// </summary>
    private bool ForgetFarm(Mycelium m)
    {
        if (!m.Farmed || m.Host is not (MyceliumHost.StrawBed or MyceliumHost.Box) && m.Fruits.Count > 0) return false;
        if (m is { Settled: true, Fruits.Count: > 0 }) DropFromBlock(m.Pos, new ItemStack(m.Kind, m.Fruits.Count));
        foreach (var fruit in m.Fruits) _shroomOf.Remove(fruit.Pos);
        (m.Fruits, m.Bearing) = ([], false);
        var column = ColumnOf(m.Pos);
        if (_keptMycelia.TryGetValue(column, out var kept)) _keptMycelia[column] = [.. kept.Where(k => k != m)];
        if (_myceliumColumns.TryGetValue(column, out var here)) _myceliumColumns[column] = [.. here.Where(k => k != m)];
        return true;
    }

    /// <summary>Der letzte Schub ist vorbei: Stamm und Strohbeet zerfallen zu Kompost, der liegen bleibt; im Kasten ist die Füllung zu Kompost geworden, den man mit leerer Hand herausnimmt.</summary>
    private void CrumbleHost(Mycelium m)
    {
        int compost = ShroomFarm.RhythmOf(m.Host).Compost;
        if (compost == 0 || ShroomFarm.HostOf(_world.GetBlock(m.Pos)) != m.Host) return;
        if (m.Host == MyceliumHost.Box)
        {
            if (ContainerAt(m.Pos) is not { Kind: ContainerKind.ShroomBox } box) return;
            Array.Clear(box.Slots);
            box.Slots[ShroomBeds.BoxCompost] = new ItemStack(ItemIds.Compost, compost);
            return;
        }
        _containers.Remove(m.Pos);
        bool lies = BlockRegistry.IsSolid(_world.GetBlock(m.Pos.Offset(0, -1, 0)));
        ushort left = lies ? BlockIds.GroundStorage : BlockIds.Air;
        _world.SetByPlayer(m.Pos, left);
        BroadcastBlock(m.Pos, left);
        if (!lies || ContainerAt(m.Pos) is not { } heap) DropFromBlock(m.Pos, new ItemStack(ItemIds.Compost, compost));
        else
        {
            for (int i = 0; i < compost; i++) heap.Slots[i] = new ItemStack(ItemIds.Compost, 1);
            SyncGoods(heap);
        }
    }

    // ---------------- Gießen ----------------

    /// <summary>Wasser aus dem Eimer: so viele Liter, bis es ganz nass ist, ein ganz trockener Boden braucht einen vollen Eimer. Falsch, wenn hier nichts aus Brut lebt.</summary>
    private bool WaterFarm(PlayerSession s, BlockPos pos)
    {
        var held = s.Inventory.SelectedStack;
        if (held.Id != ItemIds.BucketWater || FarmAt(pos) is not { } m) return false;
        if (Larder.IsSeaWater(held)) return Reply(s, "Meerwasser ist zu salzig.");
        WetFarm(m, _calendar.TotalDays);
        int liters = System.Math.Min(Barrels.LitersIn(held), (int)System.Math.Ceiling((1 - m.Moisture) * Barrels.BucketLiters - 1e-6));
        if (liters <= 0) return true;
        m.Moisture = System.Math.Min(1, m.Moisture + (double)liters / Barrels.BucketLiters);
        SwapOneHeld(s, Barrels.Bucket(ItemIds.WaterLiquid, Barrels.LitersIn(held) - liters));
        SendInventory(s);
        EmitSound(Audio.Sound.Pour, pos.Center);
        TendFarm(m);
        return true;
    }

    /// <summary>So lange lief der Beregner auf diese Stellen (<see cref="RainsOn"/>).</summary>
    private void SprinkleFarms(IReadOnlyList<BlockPos> farms, double dt)
    {
        foreach (var pos in farms)
        {
            if (FarmAt(pos) is not { } m) continue;
            m.Moisture = System.Math.Min(1, m.Moisture + dt / Controls.SprinklerSeconds);
            m.Sprinkled = _calendar.TotalDays;
        }
    }

    // ---------------- Aussetzen im Boden ----------------

    /// <summary>Lebt in der Nähe schon Myzel dieser Art, oder in diesem Block überhaupt eines?</summary>
    private bool IsCrowded(BlockPos ground, Mushroom kind)
    {
        if (_myceliumAt.ContainsKey(ground)) return true;
        const int r = ShroomFarm.Apart;
        for (int z = ground.Z - r >> 5; z <= ground.Z + r >> 5; z++)
        for (int x = ground.X - r >> 5; x <= ground.X + r >> 5; x++)
        {
            WakeMycelia((x, z));
            foreach (var m in _myceliumColumns.GetValueOrDefault((x, z)) ?? [])
                if (m is { Dead: false, Host: MyceliumHost.Ground } && m.Kind == kind.Id && System.Math.Abs(m.Pos.X - ground.X) <= r && System.Math.Abs(m.Pos.Z - ground.Z) <= r && System.Math.Abs(m.Pos.Y - ground.Y) <= r)
                    return true;
        }
        return false;
    }

    /// <summary>Brut in die Erde: neben einen lebenden Baum oder in die Wiese. Nimmt der Boden sie nicht an, sagt das Infofeld, warum.</summary>
    private bool PlantInGround(PlayerSession s, BlockPos ground)
    {
        if (Soil.GroundTier(_world.GetBlock(ground)) < 0) return false;
        if (SpawnItems.KindOf(s.Inventory.SelectedStack) is not { } kind || ShroomFarm.WhyNot(_world, ground, kind) is not null || IsCrowded(ground, kind)) return true;
        PlantFarm(kind, ground, MyceliumHost.Ground);
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        EmitSound(Audio.Sound.Strew, ground.Center + new Vec3d(0, 0.5, 0));
        return true;
    }

    // ---------------- Infofeld ----------------

    private void HandleInspectShrooms(PlayerSession s, BlockPos pos)
    {
        if (s.Dead || (pos.Center - s.Position).Length > SoilInspectReach || !_world.IsLoaded(pos.X, pos.Y, pos.Z)) return;
        var info = default(ShroomInfo);
        if (FarmAt(pos) is { } m && Mushrooms.Of(m.Kind) is { } kind) info = FarmInfo(m, kind);
        else if (s.Inventory.SelectedStack is { Id: ItemIds.Spawn } held && SpawnItems.KindOf(held) is { } sort && ShroomFarm.HostOf(_world.GetBlock(pos)) is null && IsCrowded(pos, sort))
            info = new(sort.Id, ShroomStage.None, 0, ShroomStop.Crowded, 0, 0);
        s.Conn.Send(new ShroomInfoMsg(pos, info));
    }

    private ShroomInfo FarmInfo(Mycelium m, Mushroom kind)
    {
        double now = _calendar.TotalDays;
        var life = LifeOf(m, kind);
        sbyte left = (sbyte)System.Math.Clamp(m.FlushesLeft, -1, 100);
        if (m.Bearing) return new(m.Kind, ShroomStage.Bearing, life.Lasts ? 0 : (float)System.Math.Max(0.1, m.FruitSince + life.FruitDays - now), 0, left, (byte)m.Fruits.Count);
        var stops = (ShroomFarm.IsWarm(m.Host, FarmAir(m, System.Math.Floor(now) + 0.5)) ? 0 : ShroomStop.Cold) | (m.Moisture < Farming.MinMoisture ? ShroomStop.Dry : 0)
                    | (m.Host == MyceliumHost.Box && !IsDark(m.Pos) ? ShroomStop.Bright : 0);
        return new(m.Kind, m.Flush == 0 ? ShroomStage.Spreading : ShroomStage.Resting,
            (float)System.Math.Max(0, life.RestDays - m.Rested - (stops == 0 ? now - m.CountedTo : 0)), stops, left, 0); // steht es still, zählt der angebrochene Tag nicht
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Die Stelle aus Brut in diesem Block, wie sie das Infofeld bekommt, und ihre Feuchte.</summary>
    public (ShroomInfo Info, double Moisture)? FarmForTest(BlockPos pos)
    {
        (ShroomInfo, double)? result = null;
        RunOnTick(() => { if (FarmAt(pos) is { } m) result = (FarmInfo(m, Mushrooms.Of(m.Kind)!), m.Moisture); });
        return result;
    }

    /// <summary>Beimpft diesen Wirt sofort; was sonst noch hineingehört, liegt schon darin.</summary>
    public void PlantFarmForTest(ushort kind, BlockPos pos, MyceliumHost host) => RunOnTick(() =>
    {
        if (Mushrooms.Of(kind) is { } sort) PlantFarm(sort, pos, host);
    });

    /// <summary>Lässt Spieltage vergehen und sieht jeden Tag nach allen Stellen; mit <paramref name="moisture"/> gießt dabei jemand.</summary>
    public void PassShroomDaysForTest(int days, double? moisture = null) => RunOnTick(() =>
    {
        for (int d = 0; d < days; d++)
        {
            foreach (var m in _myceliumAt.Values)
                if (m.Farmed && moisture is { } wet) m.Moisture = wet;
            PassDaysForTest(1);
            TendMyceliaForTest();
        }
    });
}
