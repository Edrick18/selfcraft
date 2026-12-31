using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Der Acker wie in Vintage Story (BEFarmland): Der Server merkt sich je Ackerblock Nährstoffe, den Vorrat aus Mitteln, die Feuchte,
/// das Wachstum der Pflanze darauf und ihren Kälte- und Hitzeschaden. Gerechnet wird in Schritten von
/// <see cref="Farming.StepHours"/> Spielstunden; verpasste Schritte (Spieler weit weg, Neustart) werden beim nächsten Nachsehen
/// nachgeholt, höchstens ein Jahr. Gespeichert in farmland.json. Ein Acker ohne Eintrag hat überall sein natürliches Niveau.
/// </summary>
public sealed partial class GameServer
{
    private sealed class SoilState
    {
        public SoilNutrients Values;
        public SoilNutrients Pending;
        /// <summary>Zeitpunkt des letzten Schritts (Spieltage).</summary>
        public double Days;
        public double Moisture;
        public bool PotashUsed;
        /// <summary>Wachstum der Pflanze in der aktuellen Stufe und was die Stufe braucht (Spielstunden bei bestem Wetter).</summary>
        public double Growth, StageNeed;
        /// <summary>Gesammelte Stunden Kälte- oder Hitzeschaden; ob die Pflanze unreif geschädigt wurde oder reif im Frost stand.</summary>
        public double Damage;
        public bool Stunted, RipeCold;
        /// <summary>Wann zuletzt ein Beregner goss (Spieltage), 0 = nie.</summary>
        public double Sprinkled;
        /// <summary>Wann zuletzt ein gepflanzter Beerenstrauch hier stand (Spieltage), 0 = nie. Darum merkt sich auch Boden seine Werte, der kein Acker ist (GameServer.Berries.cs).</summary>
        public double LastBush;
    }

    private readonly Dictionary<BlockPos, SoilState> _soil = new();

    /// <summary>Kalender für die Temperatur vergangener Schritte.</summary>
    private GameCalendar? _stepCalendar;

    /// <summary>Wie weit ein Spieler Ackerwerte nachsehen darf (Blöcke).</summary>
    private const double SoilInspectReach = 10;

    private SoilState NewSoil(BlockPos pos, ushort farmlandId) => new()
    {
        Values = Nutrients.Fresh(farmlandId),
        Days = _calendar.TotalDays,
        Moisture = Farming.MoistureFromWater(Farming.WaterDistance(_world, pos)),
    };

    /// <summary>Natürliches Niveau je Nährstoff (Pottasche hebt Kalium einmalig).</summary>
    private static SoilNutrients NaturalOf(SoilState st, ushort farmlandId)
    {
        double v = Nutrients.Natural(farmlandId);
        return new SoilNutrients(v, v, st.PotashUsed ? System.Math.Min(Nutrients.MaxOf(farmlandId), v + Nutrients.PotashNaturalBonus) : v);
    }

    /// <summary>Zustand eines Ackers, verpasste Schritte sind nachgeholt.</summary>
    private SoilState SoilStateAt(BlockPos pos, ushort farmlandId)
    {
        if (!_soil.TryGetValue(pos, out var st))
        {
            st = NewSoil(pos, farmlandId);
            _soil[pos] = st;
            return st;
        }
        CatchUpSoil(pos, st, farmlandId);
        return st;
    }

    /// <summary>Aktuelle Nährstoffe eines Ackers.</summary>
    private SoilNutrients SoilAt(BlockPos pos, ushort farmlandId) => SoilStateAt(pos, farmlandId).Values;

    private void SetSoil(BlockPos pos, SoilNutrients values)
    {
        ushort id = _world.GetBlock(pos);
        if (!_soil.TryGetValue(pos, out var st)) _soil[pos] = st = NewSoil(pos, Soil.IsFarmland(id) ? id : Soil.Farmland(Soil.DefaultTier));
        st.Values = values;
        st.Days = _calendar.TotalDays;
    }

    /// <summary>Wird ein Acker zu etwas anderem, vergisst der Server seine Werte.</summary>
    private void ForgetSoil(BlockPos pos, ushort newId)
    {
        if (_soil.Count > 0 && !Soil.IsFarmland(newId) && _soil.TryGetValue(pos, out var st) && !KeepsBushSoil(pos, st, newId)) _soil.Remove(pos);
    }

    private const int MaxSoilSteps = 3000;

    /// <summary>Holt nach, was seit dem letzten Schritt geschah, bis jetzt oder bis <paramref name="until"/> (Spieltage).</summary>
    private void CatchUpSoil(BlockPos pos, SoilState st, ushort farmlandId, double? until = null)
    {
        double step = Farming.StepHours / 24;
        bool field = Soil.IsFarmland(farmlandId);
        int n = 0;
        if (_calendar.TotalDays - st.Days > step * MaxSoilSteps) st.Days = _calendar.TotalDays - step * MaxSoilSteps;
        // War lange niemand da, goss auch kein Beregner; ein Feld, das er sonst versorgt, blieb trotzdem feucht
        bool kept = st.Sprinkled > 0 && st.Days - st.Sprinkled < Controls.KeptDays && _calendar.TotalDays - st.Days >= 2 * step;
        // Steht der Acker vielleicht in einem Raum, der noch nicht ganz geladen ist, wartet das Nachholen: Sonst erfröre das Gewächshaus beim Laden
        if (_calendar.TotalDays - st.Days >= step && ClimateRoomAt(pos.Offset(0, 1, 0)).Unsure) return;
        while ((until ?? _calendar.TotalDays) - st.Days >= step && n++ < MaxSoilSteps)
        {
            st.Days += step;
            SoilStep(pos, st, farmlandId, st.Days);
            if (kept) st.Moisture = System.Math.Max(st.Moisture, Controls.KeptMoisture);
            if (field && !Soil.IsFarmland(_world.GetBlock(pos))) return;
        }
    }

    /// <summary>Jede Sekunde: Äcker in geladenen Chunks, deren nächster Schritt fällig ist.</summary>
    private void TickFarmland()
    {
        if (_soil.Count == 0) return;
        double step = Farming.StepHours / 24;
        List<BlockPos>? due = null;
        foreach (var (pos, st) in _soil)
            if (_calendar.TotalDays - st.Days >= step && _world.IsLoaded(pos.X, pos.Y, pos.Z)) (due ??= new()).Add(pos);
        if (due is null) return;
        foreach (var pos in due)
        {
            ushort id = _world.GetBlock(pos);
            if (!_soil.TryGetValue(pos, out var st)) continue;
            if (!Soil.IsFarmland(id) && !KeepsBushSoil(pos, st, id)) _soil.Remove(pos);
            else CatchUpSoil(pos, st, id);
        }
    }

    /// <summary>Ein Schritt eines Ackers zur Zeit <paramref name="time"/> (Spieltage).</summary>
    private void SoilStep(BlockPos pos, SoilState st, ushort farmlandId, double time)
    {
        double h = Farming.StepHours;
        var plantPos = pos.Offset(0, 1, 0);
        ushort plant = _world.GetBlock(plantPos);
        bool bush = BerryBushes.Is(plant); // unter einem Strauch erholt sich nichts von selbst, das tun nur Mittel
        if (!Soil.IsFarmland(farmlandId))
        {
            var level = NaturalOf(st, farmlandId);
            if (!bush) st.Values = Nutrients.RecoverStep(st.Values, level, null, ripe: false);
            (st.Values, st.Pending) = Nutrients.ReleaseStep(st.Values, st.Pending, level, Nutrients.MaxOf(farmlandId));
            return;
        }
        var crop = Farming.CropOf(plant);
        bool ripe = crop is not null && plant == crop.RipeStage;
        _stepCalendar ??= new GameCalendar(_calendar.DayLengthMinutes, _calendar.DaysPerMonth);
        _stepCalendar.TotalDays = time;
        double air = _testTemperature ?? _climate.Temperature(plantPos.X, plantPos.Y, plantPos.Z, _stepCalendar);
        double temp = PlantTemperature(plantPos, air, past: _calendar.TotalDays - time > ClimatePastDays); // Moderne: im Gewächshaus und beim Klimagerät die Luft des Raums
        bool frozen = !Farming.CanGrow(crop ?? Farming.Wheat, temp) && _info.Settings.SeasonalWeather();

        // Feuchte: verdunstet, Wasser in der Nähe hält sie oben
        st.Moisture = System.Math.Max(st.Moisture - h * Farming.DryPerHour, Farming.MoistureFromWater(Farming.WaterDistance(_world, pos)));
        // Grafik-Plan, Teil 9: Regen gießt den Acker unter freiem Himmel
        var weather = SkyAt(pos.X, pos.Z, time, air);
        double hail = crop is null ? 0 : HailDuring(plantPos, time - h / 24, time, air); // Paket Weather
        bool open = (weather.Raining || hail > 0.05) && Weather.UnderSky(_world, plantPos.X, plantPos.Y, plantPos.Z);
        if (weather.Raining && open) st.Moisture = System.Math.Max(st.Moisture, Weather.MoistureFromRain(weather.Precipitation));
        if (hail > 0.05 && open)
        {
            st.Stunted = true; // zerschlagene Blätter: weniger Ernte, auch wenn die Frucht schon reif ist
            if (!ripe) st.Damage = System.Math.Max(st.Damage, System.Math.Min(HailCropMost, st.Damage + HailCropDamage * hail));
        }

        var natural = NaturalOf(st, farmlandId);
        if (!frozen && !bush) st.Values = Nutrients.RecoverStep(st.Values, natural, ripe ? null : crop?.Main, ripe);
        (st.Values, st.Pending) = Nutrients.ReleaseStep(st.Values, st.Pending, natural, Nutrients.MaxOf(farmlandId));

        if (crop is null)
        {
            st.Growth = st.StageNeed = st.Damage = 0;
            st.Stunted = st.RipeCold = false;
            if (plant == BlockIds.Air && _rng.NextDouble() < Farming.WeedChance) SetPlant(plantPos, BlockIds.TallGrass);
            return;
        }

        // Kälte und Hitze: reif nur vermerkt, unreif gesammelt; über 48 Stunden stirbt die Pflanze ab
        bool seasons = _info.Settings.SeasonalWeather();
        if (ripe)
        {
            if (seasons && temp < Farming.ColdLimit(crop)) st.RipeCold = true;
            return;
        }
        if (seasons && Farming.Damaging(crop, temp))
        {
            st.Damage += h;
            st.Stunted = true;
            if (st.Damage > Farming.DeadAfterDamageHours)
            {
                SetPlant(plantPos, BlockIds.DeadCrop);
                st.Growth = st.StageNeed = st.Damage = 0;
                return;
            }
        }
        else st.Damage = System.Math.Max(0, st.Damage - h / 10);

        if (frozen || _rng.NextDouble() >= Farming.TemperatureChance(temp)) return;
        if (st.Moisture < Farming.MinMoisture) return;
        if (!_info.Settings.UndergroundFarming && LightRegion.At(_world, plantPos.X, plantPos.Y, plantPos.Z).Sky < 9) return;
        if (st.StageNeed <= 0) st.StageNeed = crop.StageHours(_calendar.DaysPerMonth) * (0.9 + 0.2 * _rng.NextDouble());
        st.Growth += h * Farming.MoistureFactor(st.Moisture) * Farming.NutrientFactor(st.Values[crop.Main]);
        if (st.Growth < st.StageNeed) return;
        st.Growth = st.StageNeed = 0;
        // Vintage-Treue 8, Teil 3: der Kürbis treibt Ranken und wird erst reif, wenn sie verwelkt sind
        if (crop == Farming.Pumpkin && !PumpkinStageReached(plantPos, (ushort)(plant + 1), time * 24)) return;
        SetPlant(plantPos, (ushort)(plant + 1));
        st.Values = Nutrients.Consume(st.Values, crop.Main, crop.ConsumptionPerStage);
    }

    /// <summary>Gesät: Wachstum und Schaden der vorigen Pflanze vergessen.</summary>
    private void SoilSown(BlockPos pos)
    {
        var st = SoilStateAt(pos, _world.GetBlock(pos));
        st.Growth = st.StageNeed = st.Damage = 0;
        st.Stunted = st.RipeCold = false;
    }

    /// <summary>
    /// Was eine abgeerntete Feldfrucht hergibt: auf dem Acker mit Ernteeinbußen durch Kälte oder Hitze (nur mit harten Wintern,
    /// wie in Vintage Story), wild (nicht auf dem Acker) nur ein Viertel außer den Samen.
    /// </summary>
    private List<ItemStack> RollCropDrops(BlockPos pos, ushort id, bool? onFarmland = null, double extra = 1)
    {
        var crop = Farming.CropOf(id)!;
        var soil = pos.Offset(0, -1, 0);
        double mul = 1;
        if (!(onFarmland ?? Soil.IsFarmland(_world.GetBlock(soil)))) mul = Farming.WildYield;
        else if (_soil.TryGetValue(soil, out var st))
        {
            if (_info.Settings.HarshWinters)
            {
                if (st.RipeCold && id == crop.RipeStage) mul *= crop.ColdRipeMul;
                if (st.Stunted) mul *= crop.StuntMul;
            }
            st.Growth = st.StageNeed = st.Damage = 0;
            st.Stunted = st.RipeCold = false;
        }
        if (id >= crop.RipeStage - 1) mul *= PollinatedYield(pos); // GameServer.Pollination.cs
        return BlockDrops.Roll(id, null, _rng, cropYield: mul * extra);
    }

    /// <summary>
    /// Mittel (Knochenmehl, Salpeter, Pottasche, Dünger …) auf den Acker oder auf die Pflanze darauf. Sie kommen in den Vorrat und
    /// wirken langsam (Vintage Story); Pottasche hebt dazu einmal das natürliche Kalium.
    /// </summary>
    private bool UseNutrientItem(PlayerSession s, BlockPos pos, ushort id)
    {
        var held = s.Inventory.SelectedStack;
        if (!Nutrients.IsFertilizer(held.Id)) return false;
        BlockPos field;
        if (Soil.IsFarmland(id)) field = pos;
        else if (Farming.CropOf(id) is not null && Soil.IsFarmland(_world.GetBlock(pos.Offset(0, -1, 0)))) field = pos.Offset(0, -1, 0);
        else if (BushField(pos, id) is { } bed) field = bed; // auf den Beerenstrauch oder den Boden unter ihm
        else if (BerryBushes.Is(id))
        {
            Reply(s, "Ein wilder Strauch lebt nicht vom Dünger, nur ein gepflanzter.");
            return true;
        }
        else return false;

        var st = SoilStateAt(field, _world.GetBlock(field));
        bool potash = held.Id == ItemIds.Potash && !st.PotashUsed;
        var next = Nutrients.Apply(st.Pending, held.Id);
        if (next is null && !potash)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, Soil.IsFarmland(_world.GetBlock(field)) ? "Davon hat der Acker schon genug." : "Davon hat der Boden schon genug."));
            return true;
        }
        if (next is { } p) st.Pending = p;
        if (potash) st.PotashUsed = true;
        s.Inventory.TakeOne(s.Inventory.Selected);
        EmitSound(Sound.Strew, field.Center + new Vec3d(0, 0.5, 0), 1, 0.86f);
        SendInventory(s);
        SendSoilInfo(s, field);
        return true;
    }

    private void HandleInspectSoil(PlayerSession s, BlockPos pos)
    {
        if (s.Dead || (pos.Center - s.Position).Length > SoilInspectReach || !_world.IsLoaded(pos.X, pos.Y, pos.Z)) return;
        if (BushAt(pos) is { } bush)
        {
            SendBushInfo(s, pos, bush);
            if (BushField(pos, _world.GetBlock(pos)) is { } bed) SendSoilInfo(s, bed);
            return;
        }
        SendSoilInfo(s, pos);
    }

    private void SendSoilInfo(PlayerSession s, BlockPos pos)
    {
        ushort id = _world.GetBlock(pos);
        if (!Soil.IsFarmland(id) && BushField(pos, id) is null) return;
        var st = SoilStateAt(pos, id);
        RefreshMoisture(pos, st);
        var v = st.Values;
        static byte B(double x) => (byte)System.Math.Clamp(System.Math.Round(x), 0, 255);
        s.Conn.Send(new SoilInfoMsg(pos, B(v.N), B(v.P), B(v.K), B(Nutrients.Natural(id)), B(st.Moisture * 100)));
    }

    /// <summary>
    /// Wasser, das gerade erst dazugekommen ist, macht den Acker sofort feucht (Vintage Story sucht alle paar Sekunden nach Wasser);
    /// das Austrocknen rechnet weiter nur <see cref="SoilStep"/>.
    /// </summary>
    private void RefreshMoisture(BlockPos pos, SoilState st) =>
        st.Moisture = System.Math.Max(st.Moisture, Farming.MoistureFromWater(Farming.WaterDistance(_world, pos)));

    /// <summary>Für Tests: die Werte eines Ackers (auf dem Server-Thread gelesen).</summary>
    public SoilNutrients? SoilNutrientsAt(BlockPos pos)
    {
        SoilNutrients? result = null;
        RunOnTick(() =>
        {
            ushort id = _world.GetBlock(pos);
            if (Soil.IsFarmland(id) || _soil.ContainsKey(pos)) result = SoilAt(pos, id);
        });
        return result;
    }

    /// <summary>Für Tests: Vorrat aus Mitteln und Feuchte eines Ackers.</summary>
    public (SoilNutrients Pending, double Moisture, double Damage)? SoilDetailsAt(BlockPos pos)
    {
        (SoilNutrients, double, double)? result = null;
        RunOnTick(() =>
        {
            ushort id = _world.GetBlock(pos);
            if (Soil.IsFarmland(id)) { var st = SoilStateAt(pos, id); RefreshMoisture(pos, st); result = (st.Pending, st.Moisture, st.Damage); }
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: lässt so viele Spielstunden auf dem Acker vergehen (bei der Temperatur von jetzt).</summary>
    public void AdvanceFarmlandForTest(BlockPos pos, double hours, double? temperature = null) => RunOnTick(() =>
    {
        ushort id = _world.GetBlock(pos);
        if (!Soil.IsFarmland(id)) return;
        var st = SoilStateAt(pos, id);
        for (double done = 0; done + Farming.StepHours <= hours + 1e-9; done += Farming.StepHours)
        {
            _testTemperature = temperature;
            try { SoilStep(pos, st, id, _calendar.TotalDays); }
            finally { _testTemperature = null; }
            if (!Soil.IsFarmland(_world.GetBlock(pos))) return;
        }
        st.Days = _calendar.TotalDays;
    });

    /// <summary>Für Tests: feste Temperatur in <see cref="SoilStep"/>.</summary>
    private double? _testTemperature;

    /// <summary>Für Tests: Kadaver oder Knochen eines Tiers an eine Stelle legen.</summary>
    public void SpawnRemainsForTest(Entities.EntityKind kind, Entities.EntityKind species, Vec3d pos, byte variant = 0, bool butchered = false, byte breed = 0) => RunOnTick(() =>
    {
        var e = _entities.SpawnRemains(kind, species, pos, 0, variant: variant, breed: breed);
        if (butchered) e.Loot = new BlockContainer(default, ContainerKind.Carcass);
    });

    /// <summary>Für Tests: Werte eines Ackers setzen.</summary>
    public void SetSoilNutrients(BlockPos pos, SoilNutrients values) => RunOnTick(() => SetSoil(pos, values));

    /// <summary>Führt etwas auf dem Server-Thread aus und wartet darauf (für Tests).</summary>
    private void RunOnTick(Action action)
    {
        if (!_running) return;
        if (Thread.CurrentThread == _tickThread) { action(); return; } // aus einem Test, der den Takt anhält (HoldForTest)
        using var done = new ManualResetEventSlim();
        _commands.Enqueue((action, done));
        // Auf einem vollen Rechner steht der Takt auch einmal länger als zehn Sekunden: weiter warten, sonst liest der Test leere Werte
        for (int i = 0; i < 1200 && _running; i++)
            if (done.Wait(100)) return;
        if (_running) throw new TimeoutException("Der Server hat zwei Minuten lang keinen Takt gerechnet.");
    }

    private List<SavedSoil> SaveSoil() => _soil
        .Where(kv => _world.IsLoaded(kv.Key.X, kv.Key.Y, kv.Key.Z) ? Soil.IsFarmland(_world.GetBlock(kv.Key)) || KeepsBushSoil(kv.Key, kv.Value, _world.GetBlock(kv.Key)) : true)
        .Select(kv => new SavedSoil
        {
            X = kv.Key.X, Y = kv.Key.Y, Z = kv.Key.Z,
            N = kv.Value.Values.N, P = kv.Value.Values.P, K = kv.Value.Values.K, Days = kv.Value.Days,
            PendingN = kv.Value.Pending.N, PendingP = kv.Value.Pending.P, PendingK = kv.Value.Pending.K,
            Moisture = kv.Value.Moisture, PotashUsed = kv.Value.PotashUsed, Growth = kv.Value.Growth, StageNeed = kv.Value.StageNeed,
            Damage = kv.Value.Damage, Stunted = kv.Value.Stunted, RipeCold = kv.Value.RipeCold,
            Sprinkled = kv.Value.Sprinkled, LastBush = kv.Value.LastBush,
        })
        .ToList();

    private void LoadSoil(WorldStorage storage)
    {
        foreach (var f in storage.LoadSoil())
            _soil[new BlockPos(f.X, f.Y, f.Z)] = new SoilState
            {
                Values = new SoilNutrients(f.N, f.P, f.K), Days = f.Days,
                Pending = new SoilNutrients(f.PendingN, f.PendingP, f.PendingK), Moisture = f.Moisture ?? 1,
                PotashUsed = f.PotashUsed, Growth = f.Growth, StageNeed = f.StageNeed, Damage = f.Damage,
                Stunted = f.Stunted, RipeCold = f.RipeCold, Sprinkled = f.Sprinkled, LastBush = f.LastBush,
            };
    }
}
