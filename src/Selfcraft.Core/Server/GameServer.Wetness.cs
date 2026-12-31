using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;

namespace Selfcraft.Core.Server;

/// <summary>Nass werden und trocknen (Regeln: <see cref="WetRules"/>). Die Kälte davon rechnet <see cref="UpdateFelt"/> ein.</summary>
public sealed partial class GameServer
{
    /// <summary>Schwimmt er? Dann ist er sofort ganz nass, beim Waten nicht. Im Boot und in der Lore bleibt er draußen.</summary>
    private void Soak(PlayerSession s)
    {
        if (s.Boat is null && s.Wagon is null && PlayerBody.InLiquid(_world, s.Position, PlayerBody.SwimDepth) && !ArmorParts.KeepsDry(s.Armor, _armorBook)) s.Vitals.Wetness = 1;
    }

    /// <summary>
    /// Einmal je Sekunde: Niederschlag von oben macht nass, und zugleich trocknet man nach dem Kalender, auch im Schlaf und während man fort war. Was weniger
    /// nässt, als man trocknet (Schnee, Niesel), macht darum nie nass (Vintage Story).
    /// </summary>
    private void UpdateWet(PlayerSession s)
    {
        double now = _calendar.TotalDays, hours = System.Math.Max(0, now - s.Vitals.WetDay) * 24;
        s.Vitals.WetDay = now;
        var head = (s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0)).ToBlockPos();
        var weather = WeatherAt(head.X, head.Y, head.Z);
        double gain = 0;
        if (weather.Precipitation > 0 && !RoofedBed(s) && !ArmorParts.KeepsDry(s.Armor, _armorBook) && Weather.UnderSky(_world, head.X, head.Y, head.Z) && !Content.GardenRules.UnderParasol(_world, head.Offset(0, -1, 0)))
            gain = weather.Precipitation * WetRules.RainPerSecond * (weather.Snow ? WetRules.SnowFactor : 1)
                   * (1 - s.Armor.Max(a => WetRules.RainProtection(a.Id))); // das beste Stück zählt
        double next = s.Vitals.Wetness + gain - hours / (WetRules.DryHours * Content.Wool.WoolClothes.DryFactor(s.Armor.ToArray())) * (s.NearHeat ? 2 : 1); // Wolle hält das Wasser
        s.Vitals.Wetness = (float)System.Math.Clamp(next, 0, 1);
    }

    /// <summary>Für Tests und den Probelauf: wie nass der Spieler ist.</summary>
    public float WetnessForTest(string name) => _players.Values.FirstOrDefault(p => p.Name == name)?.Vitals.Wetness ?? -1;

    public void SetWetnessForTest(string name, float value) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) (s.Vitals.Wetness, s.Vitals.WetDay) = (value, _calendar.TotalDays);
    });
}
