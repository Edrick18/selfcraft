using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Ein zusammenhängender Kachelofen: seine Feuerräume und alles Gemauerte daran, von einem Teil aus gesucht.</summary>
public sealed record StoveBody(IReadOnlyList<BlockPos> Fires, IReadOnlyList<(BlockPos Pos, double Capacity)> Mass)
{
    /// <summary>Was alles zusammen an Wärme fasst (Wattstunden je Grad).</summary>
    public double Capacity { get; } = Mass.Sum(m => m.Capacity);

    /// <summary>Was ein Feuerraum allein und von den gemeinsamen Teilen aufheizt (Wattstunden je Grad).</summary>
    public double CapacityPerFire { get; } = Fires.Count == 0 ? 0 : TileStove.FireboxCapacity + Mass.Where(m => !Fires.Contains(m.Pos)).Sum(m => m.Capacity) / Fires.Count;
}

/// <summary>Was das Spiel vom Ofen zeigt: Feuer, Glut, Temperatur, was er abgibt, wie lange noch, wie groß er ist.</summary>
public readonly record struct StoveView(bool Lit, bool Embers, double Temperature, int Watts, int HoursLeft, int Parts, ItemStack Fuel);

/// <summary>
/// Kachelofen: Ein kurzes, kräftiges Feuer heizt die Kacheln auf, und die geben ihre Wärme über viele Stunden ab. Gerechnet wird mit einer Temperatur je Feuerraum und
/// der Wärme, die das Gemauerte daran fasst; was es abgibt, geht als Wärmequelle in dasselbe Raumklima wie bei jedem anderen Feuer (<see cref="RoomHeat"/>, <see cref="Thermal"/>).
/// Rauch und Zug laufen über <see cref="Flues"/> und <see cref="RoomSmoke"/>. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class TileStove
{
    /// <summary>So viel Wärme fasst ein Teil (Wattstunden je Grad).</summary>
    public const double FireboxCapacity = 8, TopCapacity = 5.5, BenchCapacity = 3.5;

    /// <summary>Spielstunden, in denen ein Ofen ohne Feuer auf ein Drittel seines Übergewichts abkühlt.</summary>
    public const double CoolHours = 11;

    /// <summary>Was das Feuer in die Kacheln bringt (Watt). Ein Kamin gibt 200 in den Raum.</summary>
    public const double FireWatts = 600;

    /// <summary>So viel länger als in der Feuerstelle hält der Brennstoff.</summary>
    public const double FuelLasts = 2;

    /// <summary>Durchgeheizt: Dann legt er nicht mehr nach. Wer weiterheizt, heizt den Schornstein.</summary>
    public const double FullAt = 95;

    /// <summary>Heißer wird keine Kachel: Was darüber ginge, zieht durch den Schornstein ab.</summary>
    public const double Hottest = 110;

    /// <summary>Glut nach dem Feuer (Spielstunden).</summary>
    public const double EmberHours = 3;

    /// <summary>Ab hier ist er warm: Man trocknet daneben schneller, und die Bank wärmt beim Schlafen.</summary>
    public const double WarmFrom = 32;

    /// <summary>Gibt er weniger ab, zählt er als ausgekühlt (Watt).</summary>
    public const double LeastWatts = 12;

    /// <summary>Höchstens so viele Teile hängen an einem Ofen, und höchstens so weit sucht man sie.</summary>
    public const int MostParts = 48;

    public static double CapacityOf(ushort id) => HearthIds.IsFirebox(id) ? FireboxCapacity : HearthIds.IsTop(id) ? TopCapacity : HearthIds.IsBench(id) ? BenchCapacity : 0;

    /// <summary>Alles Gemauerte, das mit dem Teil an dieser Stelle Seite an Seite verbunden ist; null, wenn dort keines steht.</summary>
    public static StoveBody? Find(Func<BlockPos, ushort> world, BlockPos from)
    {
        if (!HearthIds.IsMass(world(from))) return null;
        var seen = new HashSet<BlockPos> { from };
        var queue = new Queue<BlockPos>();
        queue.Enqueue(from);
        var fires = new List<BlockPos>();
        var mass = new List<(BlockPos, double)>();
        while (queue.TryDequeue(out var p))
        {
            ushort id = world(p);
            mass.Add((p, CapacityOf(id)));
            if (HearthIds.IsFirebox(id)) fires.Add(p);
            for (int d = 0; d < 6; d++)
                if (PowerNet.Step(p, d) is var n && seen.Count < MostParts && !seen.Contains(n) && HearthIds.IsMass(world(n)))
                {
                    seen.Add(n);
                    queue.Enqueue(n);
                }
        }
        return new StoveBody(fires, mass);
    }

    /// <summary>Was eine Masse bei dieser Temperatur abgibt (Watt).</summary>
    public static double Watts(double capacity, double temperature) => System.Math.Max(0, capacity * (temperature - Heat.Ambient) / CoolHours);

    /// <summary>Die Temperatur nach so vielen Spielstunden mit oder ohne Feuer. Genau gerechnet, auch über eine ganze Nacht in einem Schritt.</summary>
    public static double After(double temperature, double capacity, double hours, bool fire)
    {
        double over = System.Math.Max(0, temperature - Heat.Ambient);
        double reach = fire && capacity > 0 ? FireWatts * CoolHours / capacity : 0; // dorthin triebe ihn ein Feuer, das nie ausginge
        return Heat.Ambient + System.Math.Min(reach + (over - reach) * System.Math.Exp(-hours / CoolHours), Hottest - Heat.Ambient);
    }

    /// <summary>
    /// Lässt den Ofen so viele Spielstunden weiterlaufen: Feuer, Nachlegen, Glut, Abkühlen. Ist er durchgeheizt, legt er nicht mehr nach und das Feuer geht aus.
    /// <paramref name="hourSeconds"/>: Sekunden je Spielstunde, in denen der Brennstoff zählt.
    /// </summary>
    public static void Run(BlockContainer c, double capacity, double hours, double hourSeconds)
    {
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        c.Temperature = Spread(c.Temperature, c.MeltProgress, capacity);
        c.MeltProgress = capacity;
        while (c.Lit && hours > 0)
        {
            if (c.BurnLeft <= 1e-6 && !Stoke(c))
            {
                (c.Lit, c.BurnLeft, c.BurnTotal, c.Timer) = (false, 0, 0, EmberHours);
                break;
            }
            double step = System.Math.Min(hours, c.BurnLeft / hourSeconds);
            c.Temperature = After(c.Temperature, capacity, step, fire: true);
            c.BurnLeft -= step * hourSeconds;
            hours -= step;
        }
        if (c.Lit) return;
        c.Temperature = After(c.Temperature, capacity, hours, fire: false);
        c.Timer = System.Math.Max(0, c.Timer - hours);
    }

    /// <summary>Legt das nächste Stück nach; nicht mehr, wenn die Kacheln heiß genug sind.</summary>
    public static bool Stoke(BlockContainer c)
    {
        var fuel = c.Slots[0];
        if (fuel.IsEmpty || c.Temperature >= FullAt) return false;
        c.Slots[0] = fuel.WithCount(fuel.Count - 1);
        c.BurnTotal = c.BurnLeft = FireRules.FuelSeconds(fuel.Id) * FuelLasts;
        c.BurningFuel = fuel.Id;
        return true;
    }

    /// <summary>Spielstunden, bis er ohne Feuer als ausgekühlt gilt.</summary>
    public static double HoursLeft(double capacity, double temperature) =>
        Watts(capacity, temperature) is var w && w <= LeastWatts ? 0 : CoolHours * System.Math.Log(w / LeastWatts);

    /// <summary>Kommt Gemauertes dazu, verteilt sich die Wärme; fällt etwas weg, bleibt der Rest so warm, wie er ist.</summary>
    public static double Spread(double temperature, double before, double now) =>
        before <= 0 || now <= before ? temperature : Heat.Ambient + (temperature - Heat.Ambient) * before / now;

    // ---------------- Auf der Bank ----------------

    /// <summary>Die Ofenbank als Nachtlager, kalt und warm. Man liegt auf zwei Bänken nebeneinander.</summary>
    public static readonly SleepSpot ColdBank = new(HearthIds.Bench, "stove_bench_cold", "Ofenbank", 2, 0.45, true, false, 0, 8) { Recovery = 1.2, Into = "auf die" },
        WarmBank = new(HearthIds.Bench, "stove_bench_warm", "Ofenbank", 20, 0.24, true, false, 0, 8) { Epoch = 3, Recovery = 1.9, Into = "auf die" };

    /// <summary>Wohin die Füße zeigen: die Richtung (0–3) zur zweiten Bank, −1, wenn keine danebensteht.</summary>
    public static int BankBeside(Func<BlockPos, ushort> world, BlockPos pos)
    {
        int along = HearthIds.FacingOf(world(pos)) + 1;
        foreach (int f in (ReadOnlySpan<int>)[along & 3, along + 2 & 3, along + 3 & 3, along + 1 & 3])
        {
            var (dx, dz) = Facings.Dir(f);
            if (HearthIds.IsBench(world(pos.Offset(dx, 0, dz)))) return f;
        }
        return -1;
    }

    // ---------------- Anzeige ----------------

    private const int LitBit = 1, EmberBit = 2;

    /// <summary>Was im Feuerraum liegt und wie warm der Ofen ist, für <c>DisplayMsg</c>: erst der Brennstoff, dann ein Merkzettel.</summary>
    public static ItemStack[] Marker(StoveView v) =>
        [v.Fuel.IsEmpty ? ItemStack.Empty : new ItemStack(v.Fuel.Id, v.Fuel.Count),
            new ItemStack(HearthIds.RawTile, System.Math.Clamp(v.Parts, 1, 64), (v.Lit ? LitBit : 0) | (v.Embers ? EmberBit : 0) | (int)System.Math.Round(v.Temperature) << 2, v.Watts | v.HoursLeft << 12)];

    public static StoveView? View(ItemStack[]? shown) => shown is not { Length: 2 } || shown[1].Id != HearthIds.RawTile ? null
        : new StoveView((shown[1].Data & LitBit) != 0, (shown[1].Data & EmberBit) != 0, shown[1].Data >> 2, shown[1].Extra & 4095, shown[1].Extra >> 12, shown[1].Count, shown[0]);

    /// <summary>Zeile beim Anschauen: Feuer, Wärme, Restzeit.</summary>
    public static string Line(ItemStack[]? shown)
    {
        if (View(shown) is not { } v) return "Kalt";
        string fire = v.Lit ? "Feuer brennt" : v.Embers ? "Glut" : v.Watts < LeastWatts ? "Kalt" : "Feuer aus";
        string heat = v.Watts < LeastWatts ? "" : $" · Kacheln {v.Temperature:0} °C · gibt {v.Watts} W ab";
        string left = v.HoursLeft < 1 || v.Watts < LeastWatts ? "" : v.Lit ? $" · danach noch {v.HoursLeft} Stunden warm" : $" · noch {v.HoursLeft} Stunden warm";
        string fuel = v.Fuel.IsEmpty ? v.Lit ? " · nichts nachgelegt" : "" : $" · {v.Fuel.Count} × {ItemRegistry.Get(v.Fuel.Id).Name}";
        return fire + heat + left + fuel;
    }
}
