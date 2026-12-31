using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Hagel und Polarlicht (Paket Weather). Hagel fällt selten, in einem Kern eines warmen Gewitters: Er tut Leuten ohne Kopfbedeckung ein wenig weh, setzt den
// Feldfrüchten zu und bleibt eine Weile in Körnern liegen. Die Körner zeichnet das Spiel; wie viele es sind, rechnet der Server aus Zeit und Ort nach, so
// sieht sie jeder gleich, auch wer eben erst kommt, und nichts muss gespeichert werden.
public sealed partial class GameServer
{
    /// <summary>So viele Spielstunden dauert es, bis die letzten Körner getaut sind.</summary>
    public const double HailMeltHours = 2.5;

    /// <summary>So oft im Mittel je Sekunde trifft ein Korn bei vollem Hagel, und so viel tut es weh. Unter das letzte Leben geht es nie.</summary>
    public const double HailHitsPerSecond = 0.2;
    public const float HailDamage = 0.25f, HailSpares = 3;

    /// <summary>So viele Stunden Schaden (wie bei Kälte) nimmt eine Feldfrucht je Schritt im vollen Hagel; allein bringt er keine um.</summary>
    public const double HailCropDamage = 9, HailCropMost = 30;

    private double _forcedSince = double.NegativeInfinity;
    private WeatherForce _forcedBefore;

    private void ForceWeather(WeatherForce force)
    {
        if (force == _weatherForce) return;
        (_forcedBefore, _forcedSince, _weatherForce) = (_weatherForce, _calendar.TotalDays, force);
    }

    /// <summary>Wie dicht die Hagelkörner an dieser Stelle noch liegen, 0 bis 1: vom stärksten Hagel der letzten Stunden, was davon nicht getaut ist.</summary>
    private double HailLying(BlockPos pos)
    {
        bool forced = _weatherForce == WeatherForce.Hail || _forcedBefore == WeatherForce.Hail && (_calendar.TotalDays - _forcedSince) * 24 < HailMeltHours;
        double air = AirTemperature(pos.X, pos.Y, pos.Z);
        if (!forced && (!NaturalNow || air < Weather.HailAbove - 8)) return 0;
        const double step = 0.25;
        double most = 0;
        for (double age = 0; age < HailMeltHours; age += step)
        {
            double then = _calendar.TotalDays - age / 24, left = 1 - age / HailMeltHours;
            if (left <= most) break;
            var force = then >= _forcedSince ? _weatherForce : _forcedBefore;
            most = System.Math.Max(most, left * HailAt(pos, then, force));
        }
        return most;
    }

    /// <summary>Wie stark es an einer Stelle zu einer Zeit hagelte.</summary>
    private double HailAt(BlockPos pos, double totalDays, WeatherForce force)
    {
        if (force is not (WeatherForce.None or WeatherForce.Hail) || force == WeatherForce.None && !NaturalNow) return 0;
        _stepCalendar ??= new Time.GameCalendar(_calendar.DayLengthMinutes, _calendar.DaysPerMonth);
        _stepCalendar.TotalDays = totalDays;
        double air = AirTemperatureForTest ?? _climate.Temperature(pos.X, pos.Y, pos.Z, _stepCalendar);
        return Weather.At(WeatherField, pos.X, pos.Z, totalDays, RainAt(pos.X, pos.Z), air, force, NaturalNow).Hail;
    }

    /// <summary>
    /// Der stärkste Hagel in einem Schritt des Ackers: Ein Kern zieht in weniger als einer Stunde vorbei, der Acker rechnet alle paar Stunden, also schaut er
    /// mehrmals nach.
    /// </summary>
    private double HailDuring(BlockPos pos, double from, double to, double air)
    {
        if (_weatherForce != WeatherForce.Hail && (!NaturalNow || _weatherForce != WeatherForce.None || air < Weather.HailAbove - 4)) return 0;
        const int looks = 6;
        double most = 0;
        for (int i = 0; i < looks; i++) most = System.Math.Max(most, HailAt(pos, from + (to - from) * (i + 0.5) / looks, _weatherForce));
        return most;
    }

    /// <summary>Einmal je Sekunde: Wer im Hagel unter freiem Himmel steht und nichts auf dem Kopf hat, bekommt Körner ab.</summary>
    private void PeltPlayer(PlayerSession s, WeatherState weather)
    {
        if (!weather.Hailing || Untouchable(s) || s.Vitals.Health <= HailSpares || (HailRollForTest ?? _rng.NextDouble()) >= HailHitsPerSecond * weather.Hail) return;
        if (s.Armor.Any(a => !a.IsEmpty && ArmorRules.SlotOf(a.Id) is var slot && slot >= 0 && slot != Outfit.HeadlampSlot && ArmorRules.SlotName(slot) == "Kopf")) return;
        var head = (s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0)).ToBlockPos();
        if (BlockRegistry.IsLiquid(_world.GetBlock(head)) || !Weather.UnderSky(_world, head.X, head.Y, head.Z) || Content.GardenRules.UnderParasol(_world, head.Offset(0, -1, 0))) return;
        HurtPlayer(s, HailDamage, DamageCause.Hail);
    }

    /// <summary>Für Tests: die Windlage für Windräder und das Regen-Klima (0 bis 1) an einer Säule.</summary>
    public double MillWindForTest(int x, int z) { double v = 0; RunOnTick(() => v = WindForceAt(x, z)); return v; }
    public double RainClimateForTest(int x, int z) { double v = 0; RunOnTick(() => v = RainAt(x, z)); return v; }

    /// <summary>Für Tests: fester Wurf (0 bis 1) statt Zufall, ob ein Korn trifft.</summary>
    public double? HailRollForTest { get; set; }

    /// <summary>Wie hell das Polarlicht an dieser Stelle heute Nacht steht (<see cref="WeatherField.Aurora"/>).</summary>
    private double AuroraAt(BlockPos pos) => _weatherForce == WeatherForce.Aurora ? 1
        : NaturalNow ? WeatherField.Aurora(_climate.MeanTemperature(pos.X, pos.Z), _calendar.TotalDays) : 0;
}
