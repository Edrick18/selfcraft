using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Sandsturm beim Server (Paket Weather): Husten und Schaden ohne Tuch, angewehte Sandlagen, der Besen
public sealed partial class GameServer
{
    /// <summary>So viele Säulen je Spieler und Sekunde, und so wahrscheinlich bleibt je Besuch eine Lage liegen oder weht wieder fort.</summary>
    public const int DriftSamples = 48;
    public const double DriftSettles = 0.6, DriftBlowsOff = 0.07, DriftWashesOff = 0.5;

    /// <summary>Von so vielen Säulen im Freien bekommt eine Sand; an Wänden sammelt er sich überall.</summary>
    private const int DriftPatch = 5;

    /// <summary>Einmal je Sekunde und Spieler.</summary>
    private void TickSand(PlayerSession s, BlockPos at, WeatherState here)
    {
        BreatheSand(s, here);
        for (int i = 0; i < DriftSamples; i++)
            DriftColumn(at.X + _rng.Next(-SnowRadius, SnowRadius + 1), at.Z + _rng.Next(-SnowRadius, SnowRadius + 1), 1);
    }

    private Wind WindHere(Vec3d p) => Winds.At(_calendar, Weather.Blow(WeatherField, p.X, p.Z, _calendar.TotalDays, _weatherForce, NaturalNow), WeatherField.WindShift(p.X, p.Z));

    private void BreatheSand(PlayerSession s, WeatherState here)
    {
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        if (!here.Sandstorm || s.SleepPos is not null || Untouchable(s) || Sandstorms.CoversMouth([.. s.Armor]) || !Sandstorms.Exposed(_world, eye.ToBlockPos(), WindHere(eye)))
        {
            s.SandBreath = System.Math.Max(0, s.SandBreath - 2);
            return;
        }
        s.SandBreath++;
        if (s.SandBreath > 4 && s.SandBreath % 5 == 0) EmitSound(Sound.Cough, eye, 0.7f, 0.94f + (float)_rng.NextDouble() * 0.12f);
        if (s.SandBreath > Sandstorms.Grace && s.SandBreath % Sandstorms.HurtEvery == 0 && s.Vitals.Health > Sandstorms.Spares)
            HurtPlayer(s, Sandstorms.Damage, DamageCause.Sand);
    }

    // ---------------- Sandlagen ----------------

    /// <summary>Bleibt Sand hier liegen? Auf festem Boden und Wegen ja; nicht auf Sand, Laub, Dächern, Acker, Eis und allem, worauf etwas läuft.</summary>
    private static bool HoldsDrift(ushort ground) =>
        BlockRegistry.Get(ground).Render == RenderKind.Opaque && Weather.HoldsSnow(ground) && !Trees.IsLeaves(ground) && !Roofs.Is(ground) && !Soil.IsFarmland(ground)
        && !BlockIds.IsIce(ground) && !BlockRegistry.Get(ground).Interactable && !Falling.IsLoose(ground);

    /// <summary>
    /// Eine Säule: Im Sturm legt sich eine dünne Lage auf freien Boden, hinter einer Wand bis zu zwei, danach weht oder wäscht es sie wieder fort. Sie ersetzt nie
    /// etwas, was dort steht oder wächst.
    /// </summary>
    private void DriftColumn(int x, int z, double chance)
    {
        if (!_world.IsLoaded(x, WorldConstants.SeaLevel, z)) return;
        int y = Weather.CoverY(_world, x, z);
        if (y < 0 || y >= WorldConstants.WorldHeight - 1 || !_world.IsLoaded(x, y + 1, z)) return;
        var top = new BlockPos(x, y + 1, z);
        ushort above = _world.GetBlock(top);
        bool lies = SkyIds.IsDrift(above);
        if (!lies && (above != BlockIds.Air || !_info.Settings.Sandstorms)) return;
        var w = SkyAt(x, z, _calendar.TotalDays, AirTemperature(x, y + 1, z));
        if (w.Dust < Weather.DustFrom)
        {
            if (lies && _rng.NextDouble() < chance * (w.Raining ? DriftWashesOff : DriftBlowsOff)) SetPlant(top, above == SkyIds.DeepDrift ? SkyIds.Drift : BlockIds.Air);
            return;
        }
        if (!w.Sandstorm || above == SkyIds.DeepDrift || _rng.NextDouble() >= w.Dust * DriftSettles * chance || !HoldsDrift(_world.GetBlock(x, y, z))) return;
        bool wall = false;
        for (int f = 0; f < 4 && !wall; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            wall = BlockRegistry.IsOpaque(_world.GetBlock(x + dx, y + 1, z + dz));
        }
        if (lies ? !wall : !wall && Gen.Hashing.Hash(0xd7, x, 0, z) % DriftPatch != 0) return;
        SetPlant(top, lies ? SkyIds.DeepDrift : SkyIds.Drift);
    }

    // ---------------- Besen ----------------

    /// <summary>Rechtsklick mit dem Besen: fegt angewehten Sand und dünnen Schnee im Umkreis eines Blocks weg.</summary>
    internal bool UseBroom(int player, BlockPos pos, bool sneak)
    {
        if (sneak || PlayerById(player) is not { } s || ItemRegistry.Tool(s.Inventory.SelectedStack)?.Kind != WeatherPack.BroomKind) return false;
        int swept = 0;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = 1; dy >= -1; dy--)
        {
            var at = pos.Offset(dx, dy, dz);
            ushort id = _world.GetBlock(at);
            if (!SkyIds.IsDrift(id) && SnowLayers.Of(id) != 1 || !ClaimAllows(s, at, ClaimRight.All)) continue;
            if (SkyIds.IsDrift(id)) SetPlant(at, BlockIds.Air);
            else SetSnow(at, 0);
            swept++;
        }
        if (swept == 0) return false;
        if (!Creative(s)) WearSelected(s);
        EmitSound(Sound.Sweep, pos.Center);
        return true;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Im Umkreis jede Säule so oft besuchen, wie es in einem langen Sturm oder danach geschähe.</summary>
    public void DriftForTest(BlockPos center, int radius, int visits = 30) => RunOnTick(() =>
    {
        for (int i = 0; i < visits; i++)
        for (int dz = -radius; dz <= radius; dz++)
        for (int dx = -radius; dx <= radius; dx++)
            DriftColumn(center.X + dx, center.Z + dz, 1);
    });

    /// <summary>Festes Regen-Klima (0 bis 1) überall, für Tests und den Probelauf.</summary>
    public double? RainClimateOverrideForTest { get; set; }

    public double SandBreathForTest(string name) => _players.Values.FirstOrDefault(p => p.Name == name)?.SandBreath ?? -1;
    public void SetSandBreathForTest(string name, double seconds) => RunOnTick(() => _players.Values.First(p => p.Name == name).SandBreath = seconds);

    public WeatherState WeatherForTest(BlockPos p) { WeatherState w = default; RunOnTick(() => w = WeatherAt(p.X, p.Y, p.Z)); return w; }

    /// <summary>Für Tests: das Wetter an einer Säule zu irgendeiner Zeit.</summary>
    public Time.WeatherState SkyForTest(int x, int z, double totalDays, double air) => SkyAt(x, z, totalDays, air);
}
