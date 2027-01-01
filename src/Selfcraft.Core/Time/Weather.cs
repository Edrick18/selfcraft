using Selfcraft.Core.World;

namespace Selfcraft.Core.Time;

/// <summary>
/// Wetter an einem Ort: Niederschlag 0..1, ob er als Schnee fällt, ob es gewittert, und wie dicht die Wolkendecke ist (0..1). Dazu, wie stark es hagelt
/// (0..1, nur im Gewitter), wie trüb die Luft ist (0..1: Dunst, ab <see cref="Weather.FogFrom"/> Nebel) und wie dicht Sand weht (0..1, Weather.Dust.cs).
/// </summary>
public readonly record struct WeatherState(float Precipitation, bool Snow, bool Thunder, float Overcast, float Hail = 0, float Haze = 0, float Dust = 0)
{
    public static readonly WeatherState Clear = new(0, false, false, 0);
    public bool Raining => Precipitation > 0 && !Snow;
    public bool Snowing => Precipitation > 0 && Snow;
    public bool Hailing => Hail > 0.05f;
    public bool Foggy => Haze >= Weather.FogFrom;
    public bool Sandstorm => Dust >= Weather.SandstormFrom;
}

/// <summary>Vom Server erzwungenes Wetter (Befehl /wetter), sonst das natürliche.</summary>
public enum WeatherForce : byte { None, Clear, Rain, Storm, Hail, Fog, Aurora, Sandstorm }

/// <summary>
/// Grafik-Plan, Teil 9: Wetter wie in Vintage Story als Spielmechanik. Wetterlagen ziehen als Felder über die Welt
/// (<see cref="WeatherField"/>); ob es unter einer Lage regnet, hängt vom Klima der Säule ab: in feuchten Gegenden
/// beginnt der Niederschlag früher, in der Steppe selten. Unter 1 °C fällt Schnee, bei starkem Regen über 12 °C gewittert es.
/// Die Wolken ziehen sich schon vor dem Regen zu. Alles hängt nur von Zeit und Ort ab, damit Server, Spiel und Nachholen (Acker) übereinstimmen.
/// </summary>
public static partial class Weather
{
    /// <summary>Unter dieser Lufttemperatur (°C) fällt Schnee statt Regen.</summary>
    public const double SnowBelow = 1;

    /// <summary>Ab dieser Temperatur (°C) und diesem Niederschlag gewittert es.</summary>
    public const double ThunderAbove = 12, ThunderFrom = 0.75;

    /// <summary>Hagel gibt es nur im Gewitter über dieser Temperatur (Vintage Story, largehail: 18 °C) und erst bei so starkem Regen.</summary>
    public const double HailAbove = 18, HailFrom = 0.8;

    /// <summary>Ab so viel Trübung ist Dunst zu sehen, ab so viel ist es Nebel.</summary>
    public const float HazeFrom = 0.12f, FogFrom = 0.55f;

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
            case WeatherForce.Clear or WeatherForce.Fog or WeatherForce.Aurora or WeatherForce.Sandstorm: p = 0; overcast = 0; break;
            case WeatherForce.Rain: p = 0.7f; overcast = 1; break;
            case WeatherForce.Storm or WeatherForce.Hail: p = 1; overcast = 1; storm = true; break;
        }
        bool snow = temperature < SnowBelow;
        bool thunder = p > 0 && !snow && (storm || (p >= ThunderFrom && temperature > ThunderAbove));
        return new WeatherState(p, snow, thunder, overcast, force == WeatherForce.Hail && thunder ? 1 : 0, force == WeatherForce.Fog ? 1 : 0,
            force == WeatherForce.Sandstorm ? (float)DustyAir(rain01, temperature) : 0);
    }

    /// <summary>
    /// Wetter an einem Ort zu einer Zeit aus dem Feld, das über die Welt zieht. Ohne <paramref name="natural"/> (Tests, Probelauf) ist es klar, bis
    /// /wetter etwas erzwingt. Alles, was live rechnet oder nachholt, geht hier durch.
    /// </summary>
    public static WeatherState At(WeatherField field, double x, double z, double days, double rain01, double temperature, WeatherForce force = WeatherForce.None, bool natural = true)
    {
        if (force != WeatherForce.None || !natural) return At(0, rain01, temperature, force);
        float front = field.Front(x, z, days);
        var w = At(front, rain01, temperature);
        return w with
        {
            Hail = HailIn(w, field, x, z, days, temperature), Haze = HazeIn(w, field, x, z, days, rain01, temperature),
            Dust = field.Dusty ? DustIn(front, rain01, temperature) : 0,
        };
    }

    /// <summary>Wie stark es bei diesem Wetter hier hagelt.</summary>
    private static float HailIn(WeatherState w, WeatherField field, double x, double z, double days, double temperature) =>
        !w.Thunder || temperature <= HailAbove || w.Precipitation <= HailFrom ? 0
        : (float)System.Math.Min(1, (w.Precipitation - HailFrom) / 0.12) * field.HailCore(x, z, days);

    /// <summary>
    /// Wie trüb die Luft hier ist. Regen wäscht sie aus, in der Hitze hält sich nichts, und am Nachmittag lichtet es sich etwas. Dunsttage sind häufiger als
    /// Nebeltage.
    /// </summary>
    private static float HazeIn(WeatherState w, WeatherField field, double x, double z, double days, double rain01, double temperature)
    {
        if (w.Precipitation >= 0.35f || temperature >= 28) return 0;
        double murk = field.MurkAt(x, z, days, rain01);
        if (murk <= 0) return 0;
        double hour = (days - System.Math.Floor(days)) * 24;
        double noon = System.Math.Clamp(1 - System.Math.Abs(hour - 14.5) / 5, 0, 1);
        return (float)(murk * (1 - 0.35 * noon) * (1 - w.Precipitation / 0.35) * System.Math.Clamp((28 - temperature) / 6, 0, 1));
    }

    /// <summary>
    /// Der Sturm, der den Wind hier auffrischt (0 bis 1, wie der Niederschlag für <see cref="Winds.Force"/>): der Wind vor einer Front, auch dort, wo es
    /// für Regen zu trocken ist. Erzwungenes Wetter bringt seinen eigenen mit.
    /// </summary>
    public static double Blow(WeatherField field, double x, double z, double days, WeatherForce force, bool natural) => force switch
    {
        WeatherForce.Rain => 0.7,
        WeatherForce.Storm or WeatherForce.Hail => 1,
        WeatherForce.Sandstorm => 0.9,
        WeatherForce.None when natural => field.Gust(x, z, days),
        _ => 0,
    };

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
