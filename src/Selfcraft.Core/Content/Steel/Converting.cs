using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was alle von der Birne sehen (<see cref="Converting.Marker"/>).</summary>
public readonly record struct BlowView(bool Upright, bool Blowing, bool Pouring, bool Melting, double Blown, int Pig, int Steel, double Temperature, ItemStack Coke, ItemStack Solid, ItemStack Slag);

/// <summary>Was in einer Kokille steht: flüssige Stücke, Temperatur, erstarrte Barren.</summary>
public readonly record struct MoldView(int Liquid, double Temperature, ItemStack Ingots);

/// <summary>
/// Der Konverter der Industrie, die Bessemerbirne: ein kippbares Gefäß zwischen zwei Lagerböcken. Liegt sie, wird flüssiges Roheisen hineingegossen; aufgerichtet drückt
/// das Gebläse Luft durch den Boden, und der Kohlenstoff verbrennt ohne jede Kohle. Erst sprühen Funken, dann steht eine lange weiße Flamme über der Mündung. Fällt
/// sie zusammen, ist es Stahl: Jetzt kippen und in die Kokillen gießen. Wer zu früh kippt, behält Roheisen übrig, wer zu spät kippt, verbrennt Eisen.
/// </summary>
public static class Converting
{
    public const int CokeSlot = 0, PigSlot = 1, SlagSlot = 2, Slots = 3;

    /// <summary>So viele Barren flüssiges Metall fasst sie; so viel festes Roheisen und Koks dürfen daneben warten.</summary>
    public const int Capacity = 48;

    /// <summary>Festes Roheisen einschmelzen: Sekunden je Stück bei vollem Wind, Stücke je Koks.</summary>
    public const double MeltSeconds = 1.5;
    public const int PigsPerCoke = 4;

    /// <summary>Sekunden Blasen: ein fester Teil und einer je Stück.</summary>
    public const double BlowBase = 40, BlowPerUnit = 2;

    public static double BlowSeconds(int units) => BlowBase + BlowPerUnit * units;

    /// <summary>Die Flamme fällt zusammen, dann ist es richtig. Davor bleibt Roheisen übrig, danach verbrennt Eisen, höchstens bis <see cref="Over"/>.</summary>
    public const double Early = 0.5, Ready = 0.96, Late = 1.06, Over = 1.6;

    /// <summary>Guter Stahl aus dem Roheisen, und was beim Überblasen höchstens noch verbrennt.</summary>
    public const double Yield = 0.92, MostBurnt = 0.4;

    /// <summary>Unter diesen Graden erstarrt Roheisen, unter diesen Stahl in Birne und Kokille.</summary>
    public const double PigFreezes = 1150, SteelFreezes = 1400;

    public const double PigTemperature = 1400, SteelTemperature = 1650, CoolTau = 900, MoldTau = 60;

    /// <summary>Über dieser Wärme zündet Koks in ihr von selbst.</summary>
    public const double Relights = 600;

    /// <summary>Barren je Sekunde beim Ausgießen; Barren je Kokille; so viele Kokillen speist ein Guss.</summary>
    public const double PourRate = 2;
    public const int MoldCapacity = 12, MoldReach = 8;

    /// <summary>So viel Dampf braucht der Wind, wenn keine Welle ein Gebläse treibt.</summary>
    public const double WindSteam = 35;

    /// <summary>Was herauskommt, wenn man bei <paramref name="blown"/> kippt: Stahl, übriges Roheisen, Schlacke.</summary>
    public static (int Steel, int Pig, int Slag) Outcome(int units, double blown)
    {
        if (units <= 0 || blown < Early) return (0, System.Math.Max(0, units), 0);
        int done = blown >= Ready ? units : System.Math.Clamp((int)(units * (blown - Early) / (Ready - Early)), 0, units);
        double burnt = MostBurnt * System.Math.Clamp((blown - Late) / (Over - Late), 0, 1);
        int steel = done == 0 ? 0 : System.Math.Max(1, (int)System.Math.Round(done * Yield * (1 - burnt), MidpointRounding.AwayFromZero));
        // zu früh gekippt: Was schon Stahl wäre, ist mit dem übrigen Roheisen verunreinigt, ein Teil davon geht als Schlacke ab
        if (blown < Ready && done > 0) steel = System.Math.Max(1, steel - (units - done) / 6);
        return (steel, units - done, System.Math.Max(1, done / 10 + (int)System.Math.Round(done * burnt / 2)));
    }

    /// <summary>Höhe der Flamme über der Mündung (0 bis 1): klein und rot, dann lang und weiß, dann fällt sie zusammen.</summary>
    public static double Flame(double blown) => blown switch
    {
        <= 0 => 0.15,
        < 0.2 => 0.15 + blown / 0.2 * 0.2,
        < 0.4 => 0.35 + (blown - 0.2) / 0.2 * 0.65,
        < 0.9 => 1,
        < Ready => 1 - (blown - 0.9) / (Ready - 0.9) * 0.75,
        < Late => 0.25,
        _ => System.Math.Max(0.12, 0.25 - (blown - Late) * 0.3),
    };

    /// <summary>Wie stark sie Funken sprüht: am Anfang, wenn das Silizium verbrennt, am meisten.</summary>
    public static double Sparks(double blown) => blown < 0.35 ? 1 : blown < 0.9 ? 0.35 : blown < Late ? 0.15 : 0.6;

    public static string Stage(double blown) => blown switch
    {
        < 0.35 => "Funken sprühen, das Bad wird heiß",
        < 0.9 => "Lange weiße Flamme, der Kohlenstoff verbrennt",
        < Ready => "Die Flamme fällt zusammen",
        < Late => "Die Flamme ist klein: jetzt kippen!",
        _ => "Brauner Rauch: das Eisen verbrennt",
    };

    public static bool Fits(int slot, ushort item) => slot switch { CokeSlot => FireRules.IsBlastFuel(item), PigSlot => item == ItemIds.PigIron, _ => false };

    // ---------------- Bau ----------------

    /// <summary>Die Achse läuft quer: Schritt vom einen Lagerbock zum anderen.</summary>
    public static (int Dx, int Dz) Axis(int facing) => Facings.Dir(facing + 1 & 3);

    /// <summary>Die Birne (untere Hälfte) zu einem Teil des Konverters; null, wo keine hängt.</summary>
    public static BlockPos? VesselOf(Func<BlockPos, ushort> world, BlockPos pos)
    {
        ushort id = world(pos);
        if (SteelIds.IsVessel(id))
        {
            var foot = SteelIds.IsTop(id) ? pos.Offset(0, -1, 0) : pos;
            return SteelIds.IsVessel(world(foot)) && !SteelIds.IsTop(world(foot)) ? foot : null;
        }
        if (!SteelIds.IsStand(id)) return null;
        var low = SteelIds.IsTop(id) ? pos.Offset(0, -1, 0) : pos;
        var (dx, dz) = Axis(Facings.Of(id));
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            var p = low.Offset(dx * side, 0, dz * side);
            if (world(p) is var there && SteelIds.IsVessel(there) && !SteelIds.IsTop(there) && (Facings.Of(there) - Facings.Of(id) & 1) == 0) return p;
        }
        return null;
    }

    /// <summary>Stehen links und rechts dieses Felds zwei Lagerböcke für eine Birne in dieser Richtung?</summary>
    public static bool Hangs(Func<BlockPos, ushort> world, BlockPos foot, int facing)
    {
        var (dx, dz) = Axis(facing);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
            for (int y = 0; y < 2; y++)
            {
                ushort id = world(foot.Offset(dx * side, y, dz * side));
                if (!SteelIds.IsStand(id) || SteelIds.IsTop(id) != (y == 1) || (Facings.Of(id) - facing & 1) != 0) return false;
            }
        return true;
    }

    /// <summary>Alle Kokillen, die der Guss erreicht: die vor der Mündung und jede, die daran anschließt.</summary>
    public static List<BlockPos> Molds(Func<BlockPos, ushort> world, BlockPos foot, int facing)
    {
        var (dx, dz) = SteelIds.Front(facing);
        var list = new List<BlockPos>();
        foreach (int dy in (ReadOnlySpan<int>)[0, -1]) // davor, oder eine Stufe tiefer in der Gießgrube
            if (foot.Offset(dx, dy, dz) is var first && SteelIds.IsMold(world(first)))
            {
                list.Add(first);
                break;
            }
        for (int i = 0; i < list.Count && list.Count < MoldReach; i++)
            foreach (var (x, z) in (ReadOnlySpan<(int, int)>)[(dx, dz), (dz, dx), (-dz, -dx), (-dx, -dz)])
                if (list[i].Offset(x, 0, z) is var next && !list.Contains(next) && list.Count < MoldReach && SteelIds.IsMold(world(next))) list.Add(next);
        return list;
    }

    // ---------------- Anzeige ----------------

    private const int TempStep = 30, BlownStep = 50;

    public static ItemStack[] Marker(BlowView v) =>
    [
        new ItemStack(SteelIds.Vessel, 1, 0, (v.Upright ? 1 : 0) | (v.Blowing ? 2 : 0) | (v.Pouring ? 4 : 0) | (v.Melting ? 8 : 0) | System.Math.Clamp((int)(v.Blown * BlownStep + 1e-9), 0, 127) << 4
            | System.Math.Clamp(v.Pig, 0, 63) << 11 | System.Math.Clamp(v.Steel, 0, 63) << 17 | System.Math.Clamp((int)(v.Temperature / TempStep), 0, 63) << 23),
        v.Coke, v.Solid, v.Slag,
    ];

    public static BlowView? View(ItemStack[]? shown)
    {
        if (shown is not { Length: 1 + Slots } || shown[0].Id != SteelIds.Vessel) return null;
        int x = shown[0].Extra;
        return new((x & 1) != 0, (x & 2) != 0, (x & 4) != 0, (x & 8) != 0, (x >> 4 & 127) / (double)BlownStep, x >> 11 & 63, x >> 17 & 63, (x >> 23 & 63) * TempStep, shown[1], shown[2], shown[3]);
    }

    public static ItemStack[] Marker(MoldView v) => [new ItemStack(SteelIds.Mold, 1, 0, v.Liquid | System.Math.Clamp((int)(v.Temperature / TempStep), 0, 63) << 5), v.Ingots];

    public static MoldView? ViewMold(ItemStack[]? shown) =>
        shown is { Length: 2 } && shown[0].Id == SteelIds.Mold ? new(shown[0].Extra & 31, (shown[0].Extra >> 5 & 63) * TempStep, shown[1]) : null;

    /// <summary>Die Zeilen beim Anschauen der Birne oder eines Lagerbocks.</summary>
    public static string Line(BlowView? shown)
    {
        if (shown is not { } v) return "Hier fehlt die Birne: zwischen zwei Lagerböcke hängen, ein Block Abstand";
        var lines = new List<string>();
        if (v.Upright)
        {
            lines.Add(v.Pig == 0 ? "Aufgerichtet, aber leer" : v.Temperature < PigFreezes - TempStep ? $"{v.Pig} Barren Roheisen, erstarrt: umlegen und mit Koks einschmelzen" : v.Blowing ? $"Bläst, {v.Pig} von {Capacity} Barren" : $"Aufgerichtet, {v.Pig} Barren: kein Wind");
            if (v.Pig > 0 && v.Blown > 0) lines.Add(Stage(v.Blown));
        }
        else
        {
            lines.Add(v.Steel > 0 ? $"{v.Steel} Barren flüssiger Stahl" + (v.Temperature < SteelFreezes ? ", erstarrt" : v.Pouring ? ", fließt in die Kokillen" : ": Kokille davorstellen")
                : v.Pig > 0 ? $"{v.Pig} von {Capacity} Barren {(v.Temperature < PigFreezes - TempStep ? "erstarrtes" : "flüssiges")} Roheisen" : "Liegt und ist leer");
            if (v.Melting) lines.Add("Schmilzt Roheisen ein");
        }
        if (v.Temperature > 100) lines.Add($"{v.Temperature:0} °C");
        var inside = new List<string>();
        foreach (var s in (ItemStack[])[v.Coke, v.Solid, v.Slag])
            if (!s.IsEmpty) inside.Add($"{s.Count} {ItemRegistry.Get(s.Id).Name}");
        if (inside.Count > 0) lines.Add(string.Join(", ", inside));
        return string.Join("\n", lines);
    }

    public static string Line(MoldView? shown)
    {
        if (shown is not { } v) return $"Leer, fasst {MoldCapacity} Barren";
        var lines = new List<string>();
        if (v.Liquid > 0) lines.Add($"{v.Liquid} Barren flüssiger Stahl, {v.Temperature:0} °C");
        if (!v.Ingots.IsEmpty) lines.Add($"{v.Ingots.Count} {ItemRegistry.Describe(v.Ingots)}");
        return lines.Count == 0 ? $"Leer, fasst {MoldCapacity} Barren" : string.Join("\n", lines);
    }
}

/// <summary>Die Gießpfanne trägt flüssiges Roheisen vom Abstich des Hochofens zur Birne. In <see cref="ItemStack.Data"/> stehen Barren und Temperatur.</summary>
public static class Ladle
{
    public const int Capacity = 16;

    /// <summary>Mit Lehm ausgekleidet hält sie die Wärme lange.</summary>
    public const double CoolTau = 240;

    public static ItemStack Full(int units, double temperature) => new(SteelIds.FullLadle, 1, units | (int)System.Math.Round(System.Math.Clamp(temperature, 0, 4000)) << 8);

    public static int Units(ItemStack s) => s.Id == SteelIds.FullLadle ? s.Data & 255 : 0;

    public static double Temperature(ItemStack s) => s.Id == SteelIds.FullLadle && s.Data >> 8 > 0 ? s.Data >> 8 : Heat.Ambient;

    public static ItemStack With(ItemStack s, double temperature) => s with { Data = Units(s) | (temperature < Heat.ColdBelow ? 0 : (int)System.Math.Round(temperature)) << 8 };

    public static bool Frozen(ItemStack s) => Temperature(s) < Converting.PigFreezes;
}
