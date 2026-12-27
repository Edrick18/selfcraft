using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Content.Forage;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

public sealed partial class GameServer
{
    /// <summary>Ausgeräumte Termitenhügel und wie viele Stunden sie schon nachwachsen.</summary>
    private readonly Dictionary<BlockPos, double> _mounds = new();

    private double _lastForageMinutes = -1, _forageCarry;

    /// <summary>Alle zwei Sekunden: gewachster Käse reift im Keller, frischer in der dunklen Höhle, ausgeräumte Hügel wachsen nach.</summary>
    internal void TickForage()
    {
        double now = _calendar.TotalDays * Farming.MinutesPerDay;
        if (_lastForageMinutes < 0) _lastForageMinutes = now; // schon beim ersten Takt, sonst ginge ein Zeitsprung davor verloren
        if (_tickCount % (2 * TicksPerSecond) != 0) return;
        double elapsed = System.Math.Max(0, now - _lastForageMinutes);
        _lastForageMinutes = now;
        _forageCarry += elapsed;
        int minutes = (int)_forageCarry;
        _forageCarry -= minutes;
        if (minutes > 0) RipenForageCheese(minutes);
        RegrowMounds(elapsed / 60);
    }

    private void RipenForageCheese(int minutes)
    {
        foreach (var c in _containers.Values.Concat(PluggedCells()))
        {
            bool young = c.Slots.Any(s => s.Id == ItemIds.CheeseYoung), waxed = c.Slots.Any(s => s.Id == ForageIds.WaxedRawCheese);
            if (!young && !waxed || c is { Kind: ContainerKind.Freezer, Temperature: <= 0 }) continue; // gefroren reift nichts
            var (temperature, room) = StoreClimate(c.Pos);
            bool cellar = waxed && room.IsCellar;
            bool cave = young && !room.IsRoom && temperature <= ForageRules.CaveWarmest && Loaded(c.Pos) && InTheDark(c.Pos);
            if (!cellar && !cave) continue;
            for (int i = 0; i < c.Slots.Length; i++)
            {
                var s = c.Slots[i];
                if (s.IsEmpty) continue;
                if (cellar && s.Id == ForageIds.WaxedRawCheese)
                {
                    int ripe = s.Data + minutes;
                    c.Slots[i] = ripe >= Dairy.RipenMinutes ? new ItemStack(ForageIds.WaxedCheese, s.Count) : s with { Data = ripe };
                }
                else if (cave && s.Id == ItemIds.CheeseYoung)
                {
                    int mold = s.Extra + minutes;
                    c.Slots[i] = mold >= Dairy.RipenMinutes ? new ItemStack(ForageIds.BlueCheese, s.Count) : s with { Extra = mold };
                }
            }
            UpdateViewers(c);
        }
    }

    /// <summary>Kaum Tageslicht, am Behälter selbst und an allem rundum (<see cref="ForageRules.CaveDaylight"/>).</summary>
    private bool InTheDark(BlockPos at)
    {
        (int X, int Y, int Z)[] around = [(0, 0, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0)];
        foreach (var (dx, dy, dz) in around)
        {
            var p = at.Offset(dx, dy, dz);
            WorldLight(p); // hält den Ausschnitt frisch
            if (!_lightPatches.TryGetValue((p.X >> LightCoreShift, p.Y >> LightCoreShift, p.Z >> LightCoreShift), out var patch)) continue;
            if (patch.Region.SkyAt(p.X, p.Y, p.Z) >= ForageRules.CaveDaylight) return false;
        }
        return true;
    }

    // ---------------- Aufschneiden ----------------

    /// <summary>
    /// Der gewachste Laib unter dem Messer, im Raster wie beim Fertiger: Der Käse ist nicht frisch, sondern so alt wie der Laib
    /// (<see cref="ForageRules.CarriedStamp"/>). Alles andere bleibt, wie es ist.
    /// </summary>
    private ItemStack ForageCrafted(ItemStack output, IReadOnlyList<ItemStack> used)
    {
        if (output.Id != ItemIds.Cheese) return output;
        foreach (var s in used)
            if (s.Id == ForageIds.WaxedCheese)
                return output with { Data = ForageRules.CarriedStamp(s, output.Id, _calendar.TotalDays * Farming.MinutesPerDay, _info.Settings.FoodSpoilSpeed) };
        return output;
    }

    // ---------------- Termitenhügel ----------------

    /// <summary>Beim Abbauen: ein Termitenhügel bleibt ausgeräumt stehen und wächst nach, ein ausgeräumter verschwindet.</summary>
    private ushort ForageLeft(BlockPos pos, ushort broken, ushort left)
    {
        _mounds.Remove(pos);
        if (!ForageIds.IsMound(broken) || ForageIds.IsHarvested(broken)) return left;
        _mounds[pos] = 0;
        return (ushort)(broken + 2);
    }

    private void RegrowMounds(double hours)
    {
        if (_mounds.Count == 0 || hours <= 0) return;
        foreach (var (pos, done) in _mounds.ToList())
        {
            if (Loaded(pos) && !ForageIds.IsHarvested(_world.GetBlock(pos)))
            {
                _mounds.Remove(pos); // weggegraben, gesprengt oder überbaut
                continue;
            }
            double temperature = AirTemperatureForTest ?? _climate.Temperature(pos.X, pos.Y, pos.Z, _calendar);
            if (temperature < ForageRules.MoundResets) _mounds[pos] = 0;
            if (temperature < ForageRules.MoundRests) continue;
            double total = done + hours;
            if (total < ForageRules.MoundRegrowHours || !Loaded(pos))
            {
                _mounds[pos] = total;
                continue;
            }
            _mounds.Remove(pos);
            ushort whole = (ushort)(_world.GetBlock(pos) - 2);
            _world.SetByPlayer(pos, whole);
            BroadcastBlock(pos, whole);
        }
    }

    internal JsonNode? SaveForage() => _mounds.Count == 0 ? null : new JsonObject
    {
        ["mounds"] = new JsonArray(_mounds.Select(m => (JsonNode?)new JsonObject { ["x"] = m.Key.X, ["y"] = m.Key.Y, ["z"] = m.Key.Z, ["h"] = m.Value }).ToArray()),
    };

    internal void LoadForage(JsonElement data)
    {
        if (!data.TryGetProperty("mounds", out var list)) return;
        foreach (var m in list.EnumerateArray())
            _mounds[new BlockPos(m.GetProperty("x").GetInt32(), m.GetProperty("y").GetInt32(), m.GetProperty("z").GetInt32())] = m.GetProperty("h").GetDouble();
    }
}
