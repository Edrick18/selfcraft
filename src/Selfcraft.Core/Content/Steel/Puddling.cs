using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was am Puddelofen gerade geschieht.</summary>
public enum PuddleStep : byte { Empty, Melting, Boiling, Done }

/// <summary>Was dem Puddelofen fehlt.</summary>
public enum PuddleFault : byte { None, Firebox, Flue, Chimney }

/// <summary>Was alle vom Puddelofen sehen (<see cref="Puddling.Marker"/>).</summary>
public readonly record struct PuddleView(PuddleFault Fault, PuddleStep Step, bool Lit, bool Stirred, double Temperature, int Charge, double Progress, double Waste,
    ItemStack Fuel, ItemStack Pig, ItemStack Blooms, ItemStack Slag);

/// <summary>
/// Der Puddelofen (Eisenzeit und Mechanik auf dem Weg zur Industrie): Feuerung, Herd und Fuchs nebeneinander, auf dem Fuchs ein Schornstein. Die Flamme streicht über
/// das Eisen, ohne dass Kohle hineinfällt; darum genügt rohe Steinkohle, und ein Gebläse braucht er nicht, den Zug macht der Schornstein. Ist das Roheisen
/// geschmolzen, kocht es, und jemand muss mit dem Rührhaken rühren, bis es zu Luppen gerinnt. Neben dem Frischherd: viel mehr auf einmal, dafür Handarbeit.
/// </summary>
public static class Puddling
{
    public const int FuelSlot = 0, PigSlot = 1, BloomSlot = 2, SlagSlot = 3, Slots = 4;

    /// <summary>So viel Roheisen kommt in eine Hitze, so viel darf daneben warten.</summary>
    public const int Charge = 8, PigLimit = 16;

    /// <summary>Ab hier arbeitet er; so viel bringt jeder Block Schornstein, so viele zählen, so viele braucht er mindestens.</summary>
    public const double WorkTemperature = 1250, DraftPerBlock = 40;
    public const int ChimneyLeast = 3, ChimneyMost = 6;

    /// <summary>Sekunden Schmelzen; Sekunden Rühren für eine volle Hitze, weniger Eisen ist schneller fertig (<see cref="StirTime"/>).</summary>
    public const double MeltSeconds = 20, StirSeconds = 30;

    public static double StirTime(int pigs) => StirSeconds * (0.3 + 0.7 * pigs / Charge);

    /// <summary>So lange darf der Haken ruhen, bevor das Eisen verbrennt; danach geht in <see cref="BurnSeconds"/> so viel verloren, mehr nicht.</summary>
    public const double RestSeconds = 6, BurnSeconds = 40, MostWaste = 0.25;

    /// <summary>Ein großes Feuer frisst viel: So viel schneller brennt der Brennstoff als in anderen Öfen.</summary>
    public const double FuelRate = 3;

    public const double HeatTau = 40, CoolTau = 120;

    /// <summary>Verlust (Anteil), wenn das kochende Eisen über jede Pause von <see cref="RestSeconds"/> hinaus zusammen so viele Sekunden verbrannte.</summary>
    public static double Waste(double burning) => System.Math.Clamp(burning / BurnSeconds, 0, 1) * MostWaste;

    /// <summary>Luppen aus so viel Roheisen; eine gibt es immer.</summary>
    public static int Blooms(int pigs, double waste) => pigs <= 0 ? 0 : System.Math.Max(1, (int)System.Math.Round(pigs * (1 - waste), MidpointRounding.AwayFromZero));

    /// <summary>Schlacke: je zwei Roheisen eine, dazu das Verbrannte.</summary>
    public static int Slag(int pigs, double waste) => pigs <= 0 ? 0 : (pigs + 1) / 2 + pigs - Blooms(pigs, waste);

    /// <summary>So heiß wird er mit diesem Brennstoff und so hohem Schornstein.</summary>
    public static double Target(ushort fuel, int chimney) => Heat.FuelTemperature(fuel) + DraftPerBlock * System.Math.Min(chimney, ChimneyMost);

    /// <summary>Brennstoffe wie im Hochofen reichen, aber auch rohe Kohle und Holzkohle: Sie berühren das Eisen nicht.</summary>
    public static bool IsFuel(ushort item) => item is ItemIds.Charcoal or ItemIds.Coal or ItemIds.Coke or ItemIds.Lignite or ItemIds.Anthracite;

    public static bool Fits(int slot, ushort item) => slot switch { FuelSlot => IsFuel(item), PigSlot => item == ItemIds.PigIron, _ => false };

    // ---------------- Bau ----------------

    /// <summary>Herd, Feuerung und Fuchs zu einem Teil des Ofens; null, wo einer fehlt. Die Reihe darf auch gespiegelt stehen.</summary>
    public static (BlockPos? Hearth, BlockPos? Firebox, BlockPos? Flue) Parts(Func<BlockPos, ushort> world, BlockPos pos)
    {
        ushort id = world(pos);
        if (!SteelIds.IsFurnace(id)) return default;
        int facing = Facings.Of(id);
        var (dx, dz) = Facings.Dir(facing + 1 & 3);
        bool Same(BlockPos p, Func<ushort, bool> part) => world(p) is var there && part(there) && Facings.Of(there) == facing;
        BlockPos? hearth = SteelIds.IsHearth(id) ? pos : null;
        if (hearth is null) // zu dem Herd, der auch zu diesem Teil gehört: Zwischen zwei Öfen in einer Reihe darf keiner den falschen nehmen
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                var h = pos.Offset(dx * side, 0, dz * side);
                if (!Same(h, SteelIds.IsHearth)) continue;
                var own = Parts(world, h);
                if (own.Firebox != pos && own.Flue != pos) continue;
                hearth = h;
                break;
            }
        if (hearth is not { } at) return default;
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            BlockPos a = at.Offset(dx * side, 0, dz * side), b = at.Offset(-dx * side, 0, -dz * side);
            bool fire = Same(a, SteelIds.IsFirebox), flue = Same(b, SteelIds.IsFlue);
            if (fire && flue) return (at, a, b);
        }
        // unfertig: was da ist, auf welcher Seite auch immer
        BlockPos? someFire = null, someFlue = null;
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            var p = at.Offset(dx * side, 0, dz * side);
            if (Same(p, SteelIds.IsFirebox)) someFire ??= p;
            if (Same(p, SteelIds.IsFlue)) someFlue ??= p;
        }
        return (at, someFire, someFlue);
    }

    // ---------------- Anzeige ----------------

    private const int TempStep = 10;

    public static ItemStack[] Marker(PuddleView v) =>
    [
        new ItemStack(SteelIds.Hearth, 1, 0, (int)v.Fault | (int)v.Step << 2 | (v.Lit ? 1 << 4 : 0) | (v.Stirred ? 1 << 5 : 0) | System.Math.Clamp((int)(v.Temperature / TempStep), 0, 255) << 6
            | System.Math.Clamp(v.Charge, 0, 15) << 14 | System.Math.Clamp((int)(v.Progress * 50), 0, 63) << 18 | System.Math.Clamp((int)(v.Waste * 100), 0, 31) << 24),
        v.Fuel, v.Pig, v.Blooms, v.Slag,
    ];

    public static PuddleView? View(ItemStack[]? shown)
    {
        if (shown is not { Length: 1 + Slots } || shown[0].Id != SteelIds.Hearth) return null;
        int x = shown[0].Extra;
        return new((PuddleFault)(x & 3), (PuddleStep)(x >> 2 & 3), (x & 1 << 4) != 0, (x & 1 << 5) != 0, (x >> 6 & 255) * TempStep, x >> 14 & 15, (x >> 18 & 63) / 50.0, (x >> 24 & 31) / 100.0,
            shown[1 + FuelSlot], shown[1 + PigSlot], shown[1 + BloomSlot], shown[1 + SlagSlot]);
    }

    /// <summary>Will das Eisen jetzt gerührt werden?</summary>
    public static bool WantsStirring(PuddleView v) => v.Step == PuddleStep.Boiling && v.Temperature >= WorkTemperature - TempStep;

    public static string FaultText(PuddleFault fault) => fault switch
    {
        PuddleFault.Firebox => "neben dem Herd fehlt die Feuerung",
        PuddleFault.Flue => "neben dem Herd fehlt der Fuchs",
        PuddleFault.Chimney => $"auf dem Fuchs fehlt ein freier Schornstein, mindestens {ChimneyLeast} Blöcke hoch",
        _ => "",
    };

    /// <summary>Die Zeilen beim Anschauen.</summary>
    public static string Line(PuddleView? shown)
    {
        if (shown is not { } v) return "";
        if (v.Fault != PuddleFault.None) return $"Der Puddelofen ist nicht fertig: {FaultText(v.Fault)}";
        var lines = new List<string>
        {
            v.Lit || v.Temperature > 100 ? $"{(v.Lit ? "Brennt" : "Aus")}, {v.Temperature:0} °C" + (v.Lit && v.Temperature < WorkTemperature ? $" (arbeitet ab {WorkTemperature:0} °C)" : "") : "Kalt",
        };
        switch (v.Step)
        {
            case PuddleStep.Melting: lines.Add($"{v.Charge} Roheisen schmelzen: {v.Progress * 100:0} %"); break;
            case PuddleStep.Boiling:
                lines.Add($"{v.Charge} Roheisen kochen: {v.Progress * 100:0} %" + (v.Stirred ? "" : ", rühren!"));
                if (v.Waste >= 0.01) lines.Add($"Ungerührt verbrannt: {v.Waste * 100:0} %");
                break;
            case PuddleStep.Done: lines.Add("Fertig, aber es ist kein Platz: Luppen und Schlacke herausholen"); break;
            default:
                if (v.Pig.IsEmpty) lines.Add("Wartet auf Roheisen");
                break;
        }
        var inside = new List<string>();
        foreach (var s in (ItemStack[])[v.Fuel, v.Pig, v.Blooms, v.Slag])
            if (!s.IsEmpty) inside.Add($"{s.Count} {ItemRegistry.Get(s.Id).Name}");
        if (inside.Count > 0) lines.Add(string.Join(", ", inside));
        return string.Join("\n", lines);
    }
}
