using Selfcraft.Core.World;

namespace Selfcraft.Core.Time;

/// <summary>Wetter an einem Ort: Niederschlag 0..1, ob er als Schnee fällt, ob es gewittert, und wie dicht die Wolkendecke ist (0..1).</summary>
public readonly record struct WeatherState(float Precipitation, bool Snow, bool Thunder, float Overcast)
{
    public static readonly WeatherState Clear = new(0, false, false, 0);
    public bool Raining => Precipitation > 0 && !Snow;
    public bool Snowing => Precipitation > 0 && Snow;
}

/// <summary>Vom Server erzwungenes Wetter (Befehl /wetter), sonst das natürliche.</summary>
public enum WeatherForce : byte { None, Clear, Rain, Storm }

/// <summary>
/// Grafik-Plan, Teil 9: Wetter wie in Vintage Story als Spielmechanik. Eine Wetterlage zieht langsam über die ganze Welt
/// (<see cref="Front"/>, wechselt in einem halben bis zwei Tagen); wo es regnet, hängt vom Klima der Säule ab: in feuchten Gegenden
/// beginnt der Niederschlag früher, in der Steppe selten. Unter 1 °C fällt Schnee, bei starkem Regen über 12 °C gewittert es.
/// Die Wolken ziehen sich schon vor dem Regen zu. Alles hängt nur von der Zeit ab, damit Server und Nachholen (Acker) übereinstimmen.
/// </summary>
public static class Weather
{
    /// <summary>Unter dieser Lufttemperatur (°C) fällt Schnee statt Regen.</summary>
    public const double SnowBelow = 1;

    /// <summary>Ab dieser Temperatur (°C) und diesem Niederschlag gewittert es.</summary>
    public const double ThunderAbove = 12, ThunderFrom = 0.75;

    /// <summary>Wetterlage 0..1 zur Zeit (Spieltage): Summe dreier langsamer Wellen.</summary>
    public static float Front(double totalDays)
    {
        double f = 0.5 + 0.3 * System.Math.Sin(totalDays * 2.1 + 0.7) + 0.2 * System.Math.Sin(totalDays * 0.83 + 2.9)
            + 0.12 * System.Math.Sin(totalDays * 5.3 + 1.3);
        return (float)System.Math.Clamp(f, 0, 1);
    }

    /// <summary>Ab welcher Wetterlage es bei diesem Regen-Klima (0 trocken .. 1 nass) zu regnen beginnt.</summary>
    public static double Threshold(double rain01) => 0.84 - 0.24 * System.Math.Clamp(rain01, 0, 1);

    /// <summary>Wetter aus Wetterlage, Regen-Klima der Säule (0..1) und Lufttemperatur (°C).</summary>
    public static WeatherState At(float front, double rain01, double temperature, WeatherForce force = WeatherForce.None)
    {
        double thr = Threshold(rain01);
        float p = (float)System.Math.Clamp((front - thr) / 0.2, 0, 1);
        float overcast = (float)System.Math.Clamp((front - thr + 0.14) / 0.2, 0, 1);
        bool storm = false;
        switch (force)
        {
            case WeatherForce.Clear: p = 0; overcast = 0; break;
            case WeatherForce.Rain: p = 0.7f; overcast = 1; break;
            case WeatherForce.Storm: p = 1; overcast = 1; storm = true; break;
        }
        bool snow = temperature < SnowBelow;
        bool thunder = p > 0 && !snow && (storm || (p >= ThunderFrom && temperature > ThunderAbove));
        return new WeatherState(p, snow, thunder, overcast);
    }

    /// <summary>Hält dieser Block Regen und Schnee ab? Luft, Pflanzen, Fackeln, Fackelhalter, Lampen und Kiesel nicht; Wasser fängt ihn auf.</summary>
    public static bool StopsRain(ushort id)
    {
        if (id is BlockIds.Air or BlockIds.Torch or BlockIds.TorchUnlit or BlockIds.TorchBurnedOut || Lamps.Is(id) || Lamps.IsOil(id) || TorchHolders.Is(id) || Larder.IsRack(id) || Larder.IsDryRack(id)
            || Content.HouseIds.Is(id) && !Content.HouseIds.HasBody(id)) return false; // Lichterketten, Laternenmasten, Wannen
        var def = BlockRegistry.Get(id);
        if (def.Render is RenderKind.Invisible or RenderKind.Plant or RenderKind.Torch or RenderKind.Pebble) return false;
        if (BlockRegistry.IsLiquid(def.Id)) return true;
        return !def.Replaceable;
    }

    /// <summary>Oberster Block der Säule, der Regen abhält, gesucht von <paramref name="fromY"/> abwärts; −1 wenn keiner.</summary>
    public static int CoverY(IBlockAccess world, int x, int z, int fromY = WorldConstants.WorldHeight - 1)
    {
        for (int y = System.Math.Min(fromY, WorldConstants.WorldHeight - 1); y >= 0; y--)
            if (StopsRain(world.GetBlock(x, y, z))) return y;
        return -1;
    }

    /// <summary>Steht der Block unter freiem Himmel (nichts darüber hält Regen ab)?</summary>
    public static bool UnderSky(IBlockAccess world, int x, int y, int z)
    {
        for (int yy = y + 1; yy < WorldConstants.WorldHeight; yy++)
            if (StopsRain(world.GetBlock(x, yy, z))) return false;
        return true;
    }

    /// <summary>Kann auf diesem Block eine Schneeschicht liegen (fester, voller Block, Bauteil mit ganzer Oberseite oder Laub)?</summary>
    public static bool HoldsSnow(ushort id)
    {
        if (SnowLayers.Is(id) || id is BlockIds.Firn or BlockIds.SnowyIce) return false; // dort liegt schon Schnee
        var def = BlockRegistry.Get(id);
        return def.Render == RenderKind.Opaque || Trees.IsLeaves(id) || Shapes.FaceFull(id, 2) || Roofs.Is(id);
    }

    /// <summary>
    /// Deckt der Schnee diesen Block zu? Hohes Gras, Blumen und wilde Pflanzen ja (sie kommen beim Tauen wieder), Feldfrüchte auf dem Acker,
    /// Beerensträucher und Wasser nicht. <paramref name="below"/> ist der Block darunter.
    /// </summary>
    public static bool Buries(ushort id, ushort below = BlockIds.Air)
    {
        if (SnowLayers.Is(id) || id is BlockIds.Air or BlockIds.BerryBush or BlockIds.BerryBushRipe or BlockIds.GrapeVine or BlockIds.GrapeVineRipe or BlockIds.Shrub || BerryBushes.Is(id) || BlockRegistry.IsLiquid(id)) return false;
        if (BlockIds.IsIce(below)) return false; // Schilf ragt aus dem Eis
        if (Decor.IsRug(id) || Content.HomeIds.IsRug(id)) return false; // ein Teppich käme beim Tauen nicht wieder
        if (Blazes.Is(id)) return false; // auf Feuer bleibt nichts liegen, auch nicht von der Schaufel
        if (Items.Farming.CropOf(id) is not null && Soil.IsFarmland(below)) return false;
        var def = BlockRegistry.Get(id);
        return def.Render == RenderKind.Plant || def.Replaceable && def.Render != RenderKind.Invisible;
    }

    /// <summary>Wie wahrscheinlich ein Feuer unter freiem Himmel je Sekunde im Regen ausgeht (bei vollem Regen etwa nach einer Minute).</summary>
    public static double DouseChancePerSecond(float precipitation) => precipitation <= 0.15f ? 0 : precipitation / 60.0;

    /// <summary>Ab diesem Niederschlag gießt der Regen einen Acker unter freiem Himmel (Feuchte bis 1).</summary>
    public static double MoistureFromRain(float precipitation) => precipitation <= 0.1f ? 0 : System.Math.Min(1, 0.5 + precipitation);

    /// <summary>Über dieser Temperatur (°C) taut liegender Schnee.</summary>
    public const double MeltAbove = 2;
}
