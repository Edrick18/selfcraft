using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Stand einer Pflanze: Stufe, wie viele Wachstumsstunden sie noch braucht, beim Kakao die schon leer gepflückten Stammstücke (Bits von unten).</summary>
public record struct PlantState(int Stage, double Left, int Picked = 0);

/// <summary>
/// Wie Kaffee, Zuckerrohr und Kakao wachsen. Sie wollen es warm: Unter <see cref="GrowsFrom"/> steht alles still, unter <see cref="HurtsBelow"/> fallen Blüten und
/// Früchte ab. Im Gewächshaus zählt dessen Luft. Was niemand angerührt hat, folgt aus Stelle und Zeit und braucht keinen Speicher (<see cref="Wild"/>).
/// Alle Zahlen vorläufig (Claude).
/// </summary>
public static class PantryPlants
{
    /// <summary>Stufen: Kaffee und Rohr wie ihre Blöcke; Kakao Keimling, Setzling, kahl, Blüte, grüne, reife Schoten.</summary>
    public const int Empty = 2, Blossom = 3, Green = 4, Ripe = 5, CaneRipe = 4, CaneStubble = 5;

    /// <summary>So hoch steht das Rohr je Stufe (Blöcke), und so hoch ist der Stamm des Kakaobaums; Schoten sitzen an den untersten <see cref="PodTrunks"/>.</summary>
    public static int CaneHeight(int stage) => stage switch { 2 => 2, 3 or CaneRipe => 3, _ => 1 };
    public const int CocoaTrunks = 4, PodTrunks = 3;

    public const double CherriesPerBush = 5, StalksRipe = 4, StalksGreen = 2, PodsPerTrunk = 1.6;

    /// <summary>Ab so viel Grad wächst es, und darunter wird es ihm zu kalt.</summary>
    public static double GrowsFrom(PantryPlant p) => p switch { PantryPlant.Coffee => 12, PantryPlant.Cane => 15, _ => 18 };
    public static double HurtsBelow(PantryPlant p) => p switch { PantryPlant.Coffee => 0, PantryPlant.Cane => -2, _ => 6 };

    /// <summary>Was die Pflanze am liebsten hat, für Lexikon und Anzeige.</summary>
    public static string NameOf(PantryPlant p) => p switch { PantryPlant.Coffee => "Kaffeestrauch", PantryPlant.Cane => "Zuckerrohr", _ => "Kakaobaum" };

    /// <summary>Monate in dieser Stufe; 0: sie bleibt so, bis jemand erntet.</summary>
    public static double Months(PantryPlant p, int stage) => p switch
    {
        PantryPlant.Coffee => stage switch { 0 => 0.4, 1 => 0.6, Empty => 0.4, Blossom => 0.25, Green => 0.6, _ => 1.2 },
        PantryPlant.Cane => stage switch { 0 => 0.35, 1 => 0.35, 2 => 0.4, 3 => 0.5, CaneStubble => 0.3, _ => 0 },
        _ => stage switch { 0 => 0.4, 1 => 0.8, Empty => 0.4, Blossom => 0.25, Green => 0.6, _ => 1.2 },
    };

    /// <summary>Was nach dieser Stufe kommt: Überreife Früchte fallen ab, Stoppeln treiben neu aus.</summary>
    public static int After(PantryPlant p, int stage) => p == PantryPlant.Cane ? stage == CaneStubble ? 1 : System.Math.Min(stage + 1, CaneRipe) : stage >= Ripe ? Empty : stage + 1;

    public static PlantState Enter(PantryPlant p, int stage, double monthHours) => new(stage, Months(p, stage) * monthHours);

    /// <summary>Ein Zeitschritt bei dieser Temperatur.</summary>
    public static PlantState Step(PantryPlant p, PlantState s, double temperature, double hours, double monthHours)
    {
        if (temperature < HurtsBelow(p))
        {
            if (p == PantryPlant.Cane ? s.Stage is > 0 and < CaneStubble : s.Stage > Empty) return Enter(p, p == PantryPlant.Cane ? CaneStubble : Empty, monthHours); // erfroren: von unten oder vom kahlen Holz neu
            return s;
        }
        if (temperature < GrowsFrom(p) || Months(p, s.Stage) <= 0) return s;
        double left = s.Left - hours;
        return left > 0 ? s with { Left = left } : Enter(p, After(p, s.Stage), monthHours);
    }

    /// <summary>Eine Stelle, an der noch niemand war: Sträucher und Bäume stehen irgendwo in ihrem Jahreslauf, Rohr ist meist reif.</summary>
    public static PlantState Wild(PantryPlant p, long seed, BlockPos root, double temperature, double totalDays, double daysPerMonth)
    {
        uint h = Hash(seed, root);
        if (p == PantryPlant.Cane) return new(temperature < HurtsBelow(p) ? CaneStubble : (h % 10) switch { 0 => 2, 1 or 2 => 3, _ => CaneRipe }, 0);
        if (temperature < HurtsBelow(p)) return Enter(p, Empty, daysPerMonth * 24);
        double round = Months(p, Empty) + Months(p, Blossom) + Months(p, Green) + Months(p, Ripe);
        double at = (h / (double)uint.MaxValue + totalDays / daysPerMonth / round) % 1 * round;
        for (int stage = Empty; ; stage++)
        {
            double long_ = Months(p, stage);
            if (at < long_ || stage == Ripe) return new(stage, System.Math.Max(0, long_ - at) * daysPerMonth * 24);
            at -= long_;
        }
    }

    public static uint Hash(long seed, BlockPos p)
    {
        unchecked
        {
            uint h = (uint)(seed ^ seed >> 32) * 2654435761u ^ (uint)p.X * 73856093u ^ (uint)p.Y * 19349663u ^ (uint)p.Z * 83492791u;
            h ^= h >> 15;
            h *= 2246822519u;
            return h ^ h >> 13;
        }
    }

    /// <summary>Die Blöcke der Pflanze über ihrer Wurzel, von unten; 0: hier steht in dieser Stufe nichts.</summary>
    public static ushort BlockAt(PantryPlant p, PlantState s, int up)
    {
        switch (p)
        {
            case PantryPlant.Coffee: return up == 0 ? (ushort)(PantryIds.Coffee + s.Stage) : (ushort)0;
            case PantryPlant.Cane:
                int high = CaneHeight(s.Stage);
                if (up >= high) return 0;
                if (s.Stage is 0 or 1 or CaneStubble) return (ushort)(PantryIds.Cane + s.Stage);
                return up < high - 1 ? PantryIds.CaneStem : s.Stage == CaneRipe ? PantryIds.CanePlume : PantryIds.CaneTop;
            default:
                if (s.Stage < Empty) return up == 0 ? (ushort)(PantryIds.Cocoa + s.Stage) : (ushort)0;
                if (up >= CocoaTrunks) return 0;
                return up >= PodTrunks || (s.Picked >> up & 1) != 0 ? PantryIds.CocoaTrunk : (ushort)(PantryIds.CocoaTrunk + s.Stage - Empty);
        }
    }

    /// <summary>So viele Blöcke kann die Pflanze hoch sein.</summary>
    public static int Tallest(PantryPlant p) => p switch { PantryPlant.Coffee => 1, PantryPlant.Cane => 3, _ => CocoaTrunks };

    /// <summary>In welcher Stufe steht die Pflanze, zu der dieser Block unten gehört (beim Setzen und nach altem Stand)?</summary>
    public static int StageOf(ushort root) => PantryIds.PlantOf(root) switch
    {
        PantryPlant.Coffee => root - PantryIds.Coffee,
        PantryPlant.Cane => root - PantryIds.Cane is var n && n is 2 or 3 or 4 ? CaneRipe : root - PantryIds.Cane,
        _ => System.Math.Min(Ripe, root - PantryIds.Cocoa),
    };

    /// <summary>Die Krone des Kakaobaums um den obersten Stammblock: eine flache Laubkuppel, je Stelle etwas anders.</summary>
    public static IEnumerable<BlockPos> Crown(BlockPos root, long seed)
    {
        uint h = Hash(seed, root);
        int top = CocoaTrunks - 1;
        for (int y = top; y <= top + 2; y++)
        {
            int r = y == top + 2 ? 1 : 2;
            for (int x = -r; x <= r; x++)
            for (int z = -r; z <= r; z++)
            {
                if (y == top && x == 0 && z == 0) continue; // der Stamm
                int far = System.Math.Abs(x) + System.Math.Abs(z);
                bool corner = System.Math.Abs(x) == r && System.Math.Abs(z) == r;
                if (corner && (r == 2 || (h >> (x + 1 + (z + 1) * 2) & 1) != 0)) continue;
                if (far == 3 && (h >> (x + 2 + (z + 2) * 5 & 31) & 3) == 0) continue; // Lücken am Rand
                yield return root.Offset(x, y, z);
            }
        }
    }

    public static string StageName(PantryPlant p, int stage) => p switch
    {
        PantryPlant.Coffee => stage switch { 0 => "Keimling", 1 => "jung", Empty => "ohne Früchte", Blossom => "blüht", Green => "grüne Kirschen", _ => "reife Kirschen" },
        PantryPlant.Cane => stage switch { 0 => "Schoss", 1 => "jung", 2 or 3 => "noch grün", CaneRipe => "reif", _ => "Stoppel, treibt neu aus" },
        _ => stage switch { 0 => "Keimling", 1 => "Setzling", Empty => "ohne Früchte", Blossom => "blüht", Green => "grüne Schoten", _ => "reife Schoten" },
    };
}
