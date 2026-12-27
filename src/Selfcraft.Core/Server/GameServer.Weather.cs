using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Grafik-Plan, Teil 9: Wetter. Der Server rechnet das Wetter am Ort jedes Spielers aus (<see cref="Weather"/>) und schickt es, wenn es
/// sich ändert. Es wirkt auf die Welt: Regen löscht Feuerstellen und Fackeln unter freiem Himmel und gießt Äcker; Schnee bleibt als
/// Schicht auf festen Blöcken und Laub liegen und taut bei Wärme wieder.
/// </summary>
public sealed partial class GameServer
{
    private WeatherForce _weatherForce;

    /// <summary>Pflanzen unter dem Schnee (hohes Gras, Blumen): kommen beim Tauen wieder hervor. Gespeichert beim Paket Weather (GameServer.Snow.cs).</summary>
    private readonly Dictionary<BlockPos, ushort> _underSnow = new();

    /// <summary>Erzwungenes Wetter (Befehl /wetter, Tests), <see cref="WeatherForce.None"/> = natürlich.</summary>
    public WeatherForce WeatherForce { get => _weatherForce; set => RunOnTick(() => _weatherForce = value); }

    /// <summary>So viele Säulen je Spieler und Sekunde prüft der Schnee (Liegenbleiben, Tauen), im Umkreis von <see cref="SnowRadius"/>.</summary>
    public const int SnowSamples = 48, SnowRadius = 40;

    /// <summary>Regen-Klima einer Säule 0..1.</summary>
    private double RainAt(int x, int z) =>
        ColumnClimate.At(ClimateOfColumn(x >> WorldConstants.ChunkShift, z >> WorldConstants.ChunkShift), x & WorldConstants.ChunkMask, z & WorldConstants.ChunkMask).Rain;

    /// <summary>Lufttemperatur, im Probelauf und in Tests fest.</summary>
    private double AirTemperature(int x, int y, int z) => AirTemperatureForTest ?? _climate.Temperature(x, y, z, _calendar);

    /// <summary>Wetterlage zur Zeit; ohne natürliches Wetter (Tests, Probelauf) immer klar.</summary>
    private float FrontAt(double totalDays) => NaturalNow ? Weather.Front(totalDays) : 0;

    private bool? _naturalForTest;
    private bool NaturalNow => _naturalForTest ?? _options.NaturalWeather;

    /// <summary>Für Tests und den Probelauf: natürliches Wetter an oder aus, null: wie beim Start.</summary>
    public bool? NaturalWeatherForTest { set => RunOnTick(() => _naturalForTest = value); }

    /// <summary>Wetter an einer Stelle jetzt.</summary>
    public WeatherState WeatherAt(int x, int y, int z) =>
        Weather.At(FrontAt(_calendar.TotalDays), RainAt(x, z), AirTemperature(x, y, z), _weatherForce);

    /// <summary>Einmal je Sekunde: Wetter an die Spieler, Schnee liegt oder taut.</summary>
    private void TickWeather()
    {
        double spell = _info.Settings.Seasons ? _climate.SpellStrength(_calendar) : 0;
        foreach (var s in _players.Values)
        {
            var bp = s.Position.ToBlockPos();
            var msg = WeatherMsg.From(WeatherAt(bp.X, bp.Y, bp.Z), NaturalNow, _weatherForce, spell);
            if (msg != s.SentWeather)
            {
                s.SentWeather = msg;
                s.Conn.Send(msg);
            }
            if (!s.Dead) SettleSnow(bp, SnowSamples);
        }
    }

    /// <summary>Einmal je Sekunde Arbeitszeit: Feuerstellen, offene Herde und Fackeln (auch im Halter) unter freiem Himmel gehen im Regen nach und nach aus.</summary>
    private void DouseFires()
    {
        foreach (var c in _containers.Values.ToList())
        {
            if (c.Kind is not (ContainerKind.Campfire or ContainerKind.Stove or ContainerKind.SmokePan) || !c.Lit || !_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)) continue;
            // Geschlossene Herde löscht der Regen nicht
            var stove = c.Kind == ContainerKind.Stove ? Stoves.Of(_world.GetBlock(c.Pos)) : null;
            if (c.Kind == ContainerKind.Stove && stove is not { Closed: false }) continue;
            var w = WeatherAt(c.Pos.X, c.Pos.Y, c.Pos.Z);
            if (!w.Raining || _rng.NextDouble() >= Weather.DouseChancePerSecond(w.Precipitation) * _options.FireSpeed) continue;
            if (!Weather.UnderSky(_world, c.Pos.X, c.Pos.Y, c.Pos.Z)) continue;
            if (c.Kind == ContainerKind.SmokePan)
            {
                TickPan(c);
                if (!c.Lit) continue;
                PutOutPan(c);
                EmitSound(Sound.Quench, c.Pos.Center, 0.6f, 1.15f);
                continue;
            }
            // Gelöscht: keine Glut, der Brennstoff im Fach bleibt
            c.Lit = false;
            c.BurnLeft = 0;
            c.BurnTotal = 0;
            c.Timer = 0;
            EmitSound(Sound.Quench, c.Pos.Center);
            SetContainerBlock(c, stove is null ? BlockIds.Campfire : Stoves.Cold(_world.GetBlock(c.Pos))); // die Richtung bleibt
            UpdateViewers(c);
        }
        List<BlockPos>? torches = null;
        foreach (var (pos, t) in _blockTimers)
            if (Lamps.TorchState(t.Block) == BlockIds.Torch && _world.HasChunk(pos.Chunk)) (torches ??= new()).Add(pos);
        if (torches is null) return;
        foreach (var pos in torches)
        {
            var w = WeatherAt(pos.X, pos.Y, pos.Z);
            if (!w.Raining || _rng.NextDouble() >= Weather.DouseChancePerSecond(w.Precipitation) * _options.FireSpeed) continue;
            ushort torch = _world.GetBlock(pos);
            if (Lamps.TorchState(torch) != BlockIds.Torch || !Weather.UnderSky(_world, pos.X, pos.Y, pos.Z)) continue;
            _blockTimers.Remove(pos);
            SetPlant(pos, Lamps.TorchAs(torch, BlockIds.TorchUnlit));
            EmitSound(Sound.HissShort, pos.Center, 0.7f);
        }
    }

    /// <summary>
    /// Zufällige Säulen um <paramref name="center"/>: Fällt dort Schnee, legt sich eine Schicht auf den obersten festen Block oder das Laub
    /// (hohes Gras wird zugedeckt), auf eine liegende bis zu drei (<see cref="SnowLayers.Cap"/>); ist es wärmer als
    /// <see cref="Weather.MeltAbove"/>, taut liegender Schnee Schicht für Schicht.
    /// </summary>
    private void SettleSnow(BlockPos center, int samples)
    {
        for (int i = 0; i < samples; i++)
        {
            int x = center.X + _rng.Next(-SnowRadius, SnowRadius + 1), z = center.Z + _rng.Next(-SnowRadius, SnowRadius + 1);
            SnowColumn(x, z, chance: 0.5);
        }
    }

    /// <summary>
    /// Eine Säule: eine Schicht Schnee legen (mit Wahrscheinlichkeit nach Stärke × <paramref name="chance"/>) oder eine tauen lassen,
    /// mit <paramref name="all"/> alle. Je wärmer, desto schneller taut es.
    /// </summary>
    private void SnowColumn(int x, int z, double chance, bool all = false)
    {
        if (!_world.IsLoaded(x, WorldConstants.SeaLevel, z)) return;
        int y = Weather.CoverY(_world, x, z);
        if (y < 0 || y >= WorldConstants.WorldHeight - 1 || !_world.IsLoaded(x, y + 1, z)) return;
        var top = new BlockPos(x, y + 1, z);
        ushort above = _world.GetBlock(top);
        double temp = AirTemperature(x, y + 1, z);
        int layers = SnowLayers.Of(above);
        ushort ground = _world.GetBlock(x, y, z);
        if (layers > 0 && temp > Weather.MeltAbove)
        {
            // knapp über der Grenze so schnell wie bei einer Schicht bisher, je wärmer desto schneller (höchstens dreimal), damit auch hoher Schnee weggeht
            if (_rng.NextDouble() < 0.5 * chance * System.Math.Clamp(1 + (temp - Weather.MeltAbove) / 6, 1, 3) && !SeasonHoldsSnow(top))
                SetSnow(top, all ? 0 : layers - 1);
            return;
        }
        if (!_info.Settings.SnowAccumulation) return; // Welteinstellung „Schnee bleibt liegen“
        if (layers > 0 ? layers >= SnowLayers.Cap(ground) : above != BlockIds.Air && !Weather.Buries(above, ground)) return;
        if (!Weather.HoldsSnow(ground)) return;
        var w = Weather.At(FrontAt(_calendar.TotalDays), RainAt(x, z), temp, _weatherForce);
        if (!w.Snowing || _rng.NextDouble() >= w.Precipitation * chance) return;
        if (layers == 0) Bury(top, above);
        SetPlant(top, SnowLayers.Block(layers + 1));
    }

    /// <summary>Für den Probelauf und Tests: im Umkreis jede Säule einmal um eine Schicht zuschneien oder ganz abtauen lassen (wie nach langer Zeit).</summary>
    public void SettleSnowForTest(BlockPos center, int radius) => RunOnTick(() =>
    {
        for (int dz = -radius; dz <= radius; dz++)
        for (int dx = -radius; dx <= radius; dx++)
            SnowColumn(center.X + dx, center.Z + dz, chance: 100, all: true);
    });

    /// <summary>Für Tests: eine brennende Feuerstelle mit Feuerholz hinstellen.</summary>
    public void LightCampfireForTest(BlockPos pos) => RunOnTick(() =>
    {
        var c = new BlockContainer(pos, ContainerKind.Campfire);
        c.Slots[ContainerRules.FuelSlot] = new Items.ItemStack(Items.ItemIds.Firewood, 32);
        c.Lit = true;
        c.BurnLeft = c.BurnTotal = 24;
        c.BurningFuel = Items.ItemIds.Firewood;
        _containers[pos] = c;
        SetContainerBlock(c, BlockIds.CampfireLit);
    });

    /// <summary>Für Tests: brennt die Feuerstelle?</summary>
    public bool CampfireLitForTest(BlockPos pos) => _containers.TryGetValue(pos, out var c) && c.Lit;

    /// <summary>Befehl /wetter: klar, regen, gewitter oder natur.</summary>
    private string WeatherCommand(string[] parts)
    {
        WeatherForce? force = parts.Length < 2 ? null : parts[1].ToLowerInvariant() switch
        {
            "klar" or "clear" or "sonne" => WeatherForce.Clear,
            "regen" or "rain" or "schnee" or "snow" => WeatherForce.Rain,
            "gewitter" or "storm" or "thunder" => WeatherForce.Storm,
            "natur" or "aus" or "off" or "auto" => WeatherForce.None,
            _ => null,
        };
        if (force is not { } f) return "So geht es: /wetter klar, regen, gewitter oder natur (unter 1 °C fällt statt Regen Schnee)";
        _weatherForce = f;
        return f switch
        {
            WeatherForce.Clear => "Das Wetter ist jetzt klar.",
            WeatherForce.Rain => "Es regnet jetzt (bei Frost schneit es).",
            WeatherForce.Storm => "Es gewittert jetzt.",
            _ => "Das Wetter folgt wieder dem Klima.",
        };
    }
}
