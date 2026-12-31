using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Der Winter für Vieh und Wild (Fodder, WildWinter)
public sealed partial class GameServer
{
    // ---------------- Vieh ----------------

    /// <summary>
    /// Wiegt ein Tier und rechnet nach, was seit dem letzten Mal war, auch über Wochen, in denen niemand da war: Es zehrte am Frost und fraß aus dem Trog,
    /// an dem es zuletzt stand, solange darin noch etwas lag.
    /// </summary>
    private void Weigh(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (!IsLandAnimal(def)) return;
        double now = GameHours;
        if (b.WeighedAt <= 0 || b.WeighedAt > now) // zum ersten Mal, aus einem älteren Spielstand, oder die Uhr ging zurück
        {
            if (b.Tame && b.LastAte < 0 || b.LastAte > now) b.LastAte = now;
            b.WeighedAt = now;
            return;
        }
        if (now - b.WeighedAt < Fodder.WeighEvery) return;

        var pos = e.Body.Position.ToBlockPos();
        BlockContainer? trough = null;
        if (now - b.WeighedAt > Fodder.StepHours && b.LastTrough is { } at && HorizontalDistance(at.Center, e.Body.Position) <= Chickens.TroughRange)
        {
            if (!_world.IsLoaded(at.X, at.Y, at.Z)) return; // sein Trog kommt gleich: erst dann abrechnen
            if (_containers.GetValueOrDefault(at) is { Kind: ContainerKind.Trough or ContainerKind.LargeTrough } there) trough = there;
        }
        int helpings = trough is null ? 0 : ShareOfTrough(e, trough, now);

        bool harsh = _info.Settings.HarshWinters, kept = b.Tame || b.Beast.Penned == true;
        var room = kept ? RoomWith(pos) : null;
        double frost = FrostSense(e), from = System.Math.Max(b.WeighedAt, now - _calendar.DaysPerYear * 24), weight = e.Nutrition;
        while (from < now)
        {
            double to = System.Math.Min(now, from + Fodder.StepHours), middle = (from + to) / 2;
            double air = StallAir(pos, room, middle / 24, past: now - middle > Fodder.StepHours) + frost;
            if (helpings > 0 && middle - b.LastAte >= Fodder.HungryHours && (air < Fodder.Mild || weight < 1))
            {
                EatFromTrough(trough!, def.Kind);
                b.LastAte = middle;
                helpings--;
            }
            weight = System.Math.Clamp(weight + Fodder.PerHour(air, middle - b.LastAte < Fodder.FedHours, kept, harsh, _calendar.DaysPerMonth) * (to - from), 0, 1);
            from = to;
        }
        b.WeighedAt = now;
        if (weight != e.Nutrition) SetNutrition(e, weight);
    }

    /// <summary>So viele Portionen stehen dem Tier aus diesem Trog zu: Alle, die dort zuletzt fraßen und noch nicht abgerechnet sind, teilen ihn sich.</summary>
    private int ShareOfTrough(ServerEntity e, BlockContainer trough, double now)
    {
        if (trough.Slots[0] is not { IsEmpty: false } feed || !EatsFromTrough(e.Kind, feed.Id)) return 0;
        int herd = _entities.CountWhere(o => !o.Removed && o.Brain is { } ob && ob.LastTrough == trough.Pos && now - ob.WeighedAt > Fodder.StepHours && EatsFromTrough(o.Kind, feed.Id));
        int portions = feed.Count / Chickens.TroughTake(e.Kind, feed.Id);
        return (portions + herd - 1) / System.Math.Max(1, herd);
    }

    private static bool EatsFromTrough(EntityKind kind, ushort food) => kind == EntityKind.Chicken ? Farming.IsFeedFor(kind, food) : Livestock.EatsFromTrough(kind, food);

    /// <summary>Die Luft bei einem Tier zu dieser Zeit (Spieltage): draußen das Wetter, in einem Raum dessen Luft. Ein geheizter Stall hält den Frost ab.</summary>
    private double StallAir(BlockPos pos, ClimateRoom? room, double time, bool past)
    {
        _stepCalendar ??= new GameCalendar(_calendar.DayLengthMinutes, _calendar.DaysPerMonth);
        _stepCalendar.TotalDays = time;
        double outside = AirTemperatureForTest ?? _climate.Temperature(pos.X, pos.Y, pos.Z, _stepCalendar);
        return KeptClimate(room, outside, past) ?? outside;
    }

    /// <summary>So viel wärmer (oder kälter) kommt diesem Tier die Luft vor: Das Brahma steht dick befiedert im Schnee, das Leghorn friert (<see cref="HenHabits.Frost"/>).</summary>
    private static double FrostSense(ServerEntity e) => e.Kind == EntityKind.Chicken ? HenHabits.Of(e.Breed).Frost : 0;

    /// <summary>Frisst auch ein sattes Tier wieder? Im Frost, oder solange es nicht fett ist, etwa zweimal die Woche.</summary>
    private bool WantsFodder(ServerEntity e, CreatureBrain b)
    {
        if (!_info.Settings.HarshWinters || GameHours - b.LastAte < Fodder.HungryHours || !b.Tame && b.Beast.Penned != true) return false;
        var pos = e.Body.Position.ToBlockPos();
        return e.Nutrition < 1 || AirTemperature(pos.X, pos.Y, pos.Z) < Fodder.Mild;
    }

    /// <summary>Verliert es gerade Gewicht? Steht beim Anschauen dabei.</summary>
    private bool WastesAway(ServerEntity e, CreatureBrain b)
    {
        if (e.Nutrition <= 0) return false;
        var pos = e.Body.Position.ToBlockPos();
        double air = StallAir(pos, RoomWith(pos), _calendar.TotalDays, past: false) + FrostSense(e);
        return Fodder.PerHour(air, GameHours - b.LastAte < Fodder.FedHours, b.Tame || b.Beast.Penned == true, _info.Settings.HarshWinters, _calendar.DaysPerMonth) < 0;
    }

    /// <summary>Aus dem Spielstand oder der Falle. Ohne die Angaben (ältere Welten) beginnt die Rechnung mit dem ersten Wiegen.</summary>
    private static void LoadFodder(CreatureBrain b, SavedAnimal a)
    {
        if (a.LastAte is { } ate) b.LastAte = ate;
        b.WeighedAt = a.WeighedAt ?? 0;
        if (a.LastTrough is [var x, var y, var z]) b.LastTrough = new BlockPos(x, y, z);
    }

    /// <summary>So nah muss das Futter sein: Wer gesattelt wartet oder angebunden steht, reckt den Hals danach.</summary>
    private double FodderReach(ServerEntity e, double usual) => e.Harnessed || MountOf(e) is { } m && !m.Slots[Mounts.SaddleSlot].IsEmpty ? 3 : usual;

    // ---------------- Wild ----------------

    /// <summary>Mittlere Lufttemperatur dieser Tage an einer Stelle, ohne Tageszeit, Höhe und Wetterlage.</summary>
    private double DayMean(int x, int z)
    {
        double mean = _climate.MeanTemperature(x, z);
        var rules = _info.Settings;
        double year = rules.Seasons ? _calendar.YearFraction : (rules.HeldMonth + 0.5) / GameCalendar.MonthsPerYear;
        return !rules.Seasons && rules.HeldMonth == GameCalendar.StartMonth ? mean : mean + SeasonFrost.Offset(mean, SeasonFrost.WaveAt(year), rules.HarshWinters);
    }

    /// <summary>Welcher Teil des Wilds ist zu dieser Jahreszeit hier unterwegs (<see cref="WildWinter.Share"/>)?</summary>
    private double WildShare(double x, double z) =>
        WildWinter.Share(_calendar.ShownMonth, DayMean((int)System.Math.Floor(x), (int)System.Math.Floor(z)), _info.Settings.HarshWinters);

    /// <summary>Ernährungszustand eines wilden Tiers, das hier erscheint, nach der Jahreszeit (<see cref="WildWinter.Weight"/>).</summary>
    private float WildNutrition(Vec3d at)
    {
        var (min, max) = WildWinter.Weight(_calendar.ShownMonth, DayMean((int)System.Math.Floor(at.X), (int)System.Math.Floor(at.Z)), _info.Settings.HarshWinters);
        return (float)Remains.NutritionForWeight(min + _rng.NextDouble() * (max - min));
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: der Ernährungszustand aller freien Weidetiere an Land.</summary>
    public float[] GrazerNutritionForTest()
    {
        float[] found = [];
        RunOnTick(() => found = [.. _entities.All.Where(e => e is { Removed: false, Def.Category: CreatureCategory.Passive, Brain.Tame: false } && !WaterCreatures.Is(e.Kind)).Select(e => e.Nutrition)]);
        return found;
    }

    /// <summary>Für Tests: Ernährungszustand setzen, und wann es zuletzt fraß.</summary>
    public void SetFodderForTest(int entityId, double? nutrition = null, double? ateHoursAgo = null, bool? tame = null) => RunOnTick(() =>
    {
        if (_entities.Get(entityId) is not { Brain: { } b } e) return;
        if (nutrition is { } n) SetNutrition(e, n);
        if (tame is { } t) b.Tame = t;
        (b.LastAte, b.WeighedAt) = (ateHoursAgo is { } ago ? GameHours - ago : b.LastAte, GameHours);
    });

    /// <summary>Für Tests: vor wie vielen Spielstunden es zuletzt fraß, aus welchem Trog, und ob es gerade abmagert.</summary>
    public (double AteAgo, BlockPos? Trough, bool Wastes)? FodderForTest(int entityId)
    {
        (double, BlockPos?, bool)? result = null;
        RunOnTick(() => result = _entities.Get(entityId) is { Removed: false, Brain: { } b } e ? (GameHours - b.LastAte, b.LastTrough, WastesAway(e, b)) : null);
        return result;
    }
}
