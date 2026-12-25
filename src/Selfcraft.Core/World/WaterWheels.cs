using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Was ein Wasserrad im Bild braucht und was man ihm ansieht: wo die Schaufeln gerade sind, wann sie ins Wasser tauchen, wohin
/// die Strömung läuft, wie weit die Lagerböcke bis zum Grund reichen und die Zeile beim Anschauen. Die Kraft bleibt bei
/// <see cref="Rotors.Power"/>.
/// </summary>
public static class WaterWheels
{
    public static int PaddleCount(RotorState s) => s.Kind == RotorKind.WaterLarge ? 16 : 12;

    /// <summary>Halbmesser der Schaufelspitzen in Blöcken (knapp innerhalb der äußersten Kante).</summary>
    public static double TipRadius(RotorState s) => s.Kind == RotorKind.WaterLarge ? 2.45 : 1.45;

    /// <summary>
    /// Spitze der Schaufel <paramref name="k"/> relativ zur Nabenmitte, wenn das Rad um <paramref name="spin"/> (Bogenmaß) um den
    /// Pfeil seiner Achse (+X oder +Z) gedreht ist.
    /// </summary>
    public static (double X, double Y, double Z) Tip(RotorState s, int k, double spin)
    {
        double a = System.Math.Tau * (k + 0.5) / PaddleCount(s) + spin, r = TipRadius(s);
        double across = r * System.Math.Sin(a), up = r * System.Math.Cos(a);
        return s.Axis == 0 ? (0, up, across) : (-across, up, 0);
    }

    /// <summary>Liegt dieser Punkt unter Wasser (nach der Höhe des Wassers in seinem Feld)?</summary>
    public static bool Wet(IBlockAccess world, double x, double y, double z, out double surface)
    {
        int bx = (int)System.Math.Floor(x), by = (int)System.Math.Floor(y), bz = (int)System.Math.Floor(z);
        ushort id = world.GetBlock(bx, by, bz);
        surface = by;
        if (!BlockRegistry.IsLiquid(id)) return false;
        surface = by + (BlockRegistry.IsLiquid(world.GetBlock(bx, by + 1, bz)) ? 1.0 : BlockRegistry.LiquidHeight(id));
        return y <= surface;
    }

    /// <summary>
    /// Welche Schaufeln zwischen den Drehungen <paramref name="from"/> und <paramref name="to"/> ein- oder auftauchen. Gemeldet
    /// wird die Stelle an der Wasserfläche und ob die Schaufel eintaucht.
    /// </summary>
    public static void Crossings(IBlockAccess world, BlockPos hub, RotorState s, double from, double to, Action<double, double, double, bool> hit)
    {
        for (int k = 0; k < PaddleCount(s); k++)
        {
            var a = Tip(s, k, from);
            var b = Tip(s, k, to);
            double cx = hub.X + 0.5, cy = hub.Y + 0.5, cz = hub.Z + 0.5;
            bool wetA = Wet(world, cx + a.X, cy + a.Y, cz + a.Z, out double surfaceA);
            bool wetB = Wet(world, cx + b.X, cy + b.Y, cz + b.Z, out double surfaceB);
            if (wetA == wetB) continue;
            hit(cx + b.X, wetB ? surfaceB : surfaceA, cz + b.Z, wetB);
        }
    }

    /// <summary>
    /// Dreht ein ganzes Netz um, wenn seine Wasserräder sonst gegen den Strom liefen. <paramref name="turning"/> kommt aus
    /// <see cref="PowerNet.Turning"/>. Bei mehreren Rädern entscheidet die größere Kraft.
    /// </summary>
    public static void FollowStream(IBlockAccess world, IReadOnlyList<BlockPos> net, Dictionary<BlockPos, int> turning)
    {
        int vote = 0;
        foreach (var p in net)
        {
            ushort id = world.GetBlock(p.X, p.Y, p.Z);
            var s = Rotors.State(id);
            if (!s.IsWater || !turning.TryGetValue(p, out int turn)) continue;
            vote += turn * Sense(world, p, s) * Rotors.Power(world, p, id);
        }
        if (vote >= 0) return;
        foreach (var p in turning.Keys.ToList()) turning[p] = -turning[p];
    }

    /// <summary>
    /// Drehsinn, mit dem die Unterseite des Rads mit der Strömung läuft (±1 um den Pfeil +X oder +Z), im fließenden Wasser wie im Fluss
    /// (<see cref="Waters.CurrentIn"/>). Ohne erkennbare Richtung 0.
    /// </summary>
    public static int Sense(IBlockAccess world, BlockPos hub, RotorState s)
    {
        int r = Rotors.Radius(s);
        double sum = 0;
        for (int b = -r; b < 0; b++)
        for (int a = -r - 1; a <= r + 1; a++)
        {
            var flow = Waters.CurrentIn(world, Rotors.Cell(hub, s.Axis, a, b));
            sum += s.Axis == 0 ? flow.Z : flow.X;
        }
        if (System.Math.Abs(sum) < 0.1) return 0;
        // Strömung nach +a: um +X läuft die Unterseite bei +1 nach −Z, um +Z nach +X
        return s.Axis == 0 ? -System.Math.Sign(sum) : System.Math.Sign(sum);
    }

    /// <summary>Wie weit die Lagerböcke von der Nabenmitte bis auf den Grund reichen (Pixel), 0 ohne Grund in Reichweite.</summary>
    public static int LegLength(IBlockAccess world, BlockPos hub, RotorState s)
    {
        for (int d = 1; d <= Rotors.Radius(s) + 3; d++)
            if (BlockRegistry.IsSolid(world.GetBlock(hub.X, hub.Y - d, hub.Z)))
                return d * 16 - 8;
        return 0;
    }

    /// <summary>Die Zeile beim Anschauen: dreht das Rad, wie viel Kraft gibt es, und wenn nicht, warum.</summary>
    public static string Line(IBlockAccess world, BlockPos hub, ushort id)
    {
        var s = Rotors.State(id);
        if (!s.IsWater) return "";
        if (s.Kind == RotorKind.WaterLarge && s.Level < Rotors.LargeWheelStages)
            return $"Im Bau: als Nächstes {Rotors.StageNames[s.Level]} mit {Rotors.StagePlanks[s.Level]} Brettern";
        if (Rotors.Obstruction(world, hub, s) is { } block)
            return $"Steht still: bei {block.X} {block.Y} {block.Z} ist etwas im Weg";
        int flowing = Rotors.FlowingPaddles(world, hub, s);
        if (flowing == 0)
            return Rotors.Ring(Rotors.Radius(s)).Select(c => Rotors.Cell(hub, s.Axis, c.A, c.B))
                    .Any(p => BlockRegistry.IsStillWater(world.GetBlock(p.X, p.Y, p.Z)))
                ? "Steht still: das Wasser fließt nicht"
                : "Steht still: keine Schaufel in fließendem Wasser";
        int power = Rotors.Power(world, hub, id), max = Rotors.MaxPower(s);
        string fields = flowing == 1 ? "1 Feld" : $"{flowing} Felder";
        return $"Gibt {power} von {max} Kraft · {fields} mit fließendem Wasser{(Rotors.PaddlePush(world, hub, s) < flowing ? ", der Fluss zieht hier ruhig" : "")}";
    }
}
