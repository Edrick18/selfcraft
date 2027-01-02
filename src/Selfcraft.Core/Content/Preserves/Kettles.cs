using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was ein Kessel gerade tut; steckt in der Anzeige, nicht im Spielstand.</summary>
public enum KettleMood : byte { NoWater, NoFire, Heating, Boiling }

/// <summary>
/// Einkochkessel und Druckkessel, was Server und Spiel gemeinsam brauchen: Die Anzeige besteht aus den vier Plätzen und einem fünften Stapel, der Wasserstand, Stand des
/// Kochens je Platz und <see cref="KettleMood"/> trägt.
/// </summary>
public static class Kettles
{
    /// <summary>So lange braucht das Wasser, bis es kocht, und bis es wieder kalt ist (Sekunden, vorläufig).</summary>
    public const double HeatSeconds = 15, CoolSeconds = 60;

    private const int Bits = 5, Most = (1 << Bits) - 1, MoodShift = Bits * Canning.Places;

    public static ItemStack Info(int liters, IReadOnlyList<double> done, KettleMood mood)
    {
        int extra = (int)mood << MoodShift;
        for (int i = 0; i < Canning.Places; i++) extra |= (int)(System.Math.Clamp(done[i], 0, 1) * Most) << Bits * i;
        return new ItemStack(ItemIds.WaterLiquid, 1 + liters, 0, extra);
    }

    public static int Liters(IReadOnlyList<ItemStack>? shown) => shown is not null && shown.Count > Canning.Places ? shown[Canning.Places].Count - 1 : 0;

    private static double Done(IReadOnlyList<ItemStack> shown, int place) => (shown[Canning.Places].Extra >> Bits * place & Most) / (double)Most;

    public static KettleMood Mood(IReadOnlyList<ItemStack>? shown) => shown is not null && shown.Count > Canning.Places ? (KettleMood)(shown[Canning.Places].Extra >> MoodShift & 3) : KettleMood.NoWater;

    /// <summary>Was beim Anschauen dasteht: Wasser, jedes Gefäß mit Restzeit, und was fehlt.</summary>
    public static string Line(ushort block, IReadOnlyList<ItemStack>? shown)
    {
        int liters = Liters(shown);
        if (shown is null || shown.Count <= Canning.Places) return "Leer";
        bool pressure = PreserveIds.IsCooker(block), wants = false;
        var lines = new List<string>();
        for (int i = 0; i < Canning.Places; i++)
        {
            var s = shown[i];
            if (s.IsEmpty) continue;
            string name = (s.Count > 1 ? $"{s.Count} × " : "") + Canning.ContentName(s);
            if (!Canning.WantsHeat(s) || Done(shown, i) >= 1)
            {
                lines.Add($"{name}: fertig");
                continue;
            }
            wants = true;
            double left = Canning.BoilSeconds(s, pressure) * (1 - Done(shown, i));
            lines.Add($"{name}: noch {System.Math.Max(5, System.Math.Ceiling(left / 5) * 5):0} Sekunden");
        }
        string state = Mood(shown) switch
        {
            KettleMood.NoWater => $"{liters} von {Canning.KettleLiters} l Wasser",
            KettleMood.NoFire when wants => "Darunter brennt nichts.",
            KettleMood.Heating when wants => "Das Wasser wird heiß.",
            KettleMood.Boiling when wants => pressure ? "Unter Druck" : "Es kocht.",
            _ => $"{liters} l Wasser",
        };
        return string.Join("\n", [state, .. lines]);
    }
}
