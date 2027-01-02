using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Ein Tier der Urzeit, dessen Skelett man aus Teilen aufbaut. <see cref="Side"/>: Die Teile liegen nebeneinander statt hintereinander (Flügel).</summary>
public sealed record FossilBeast(string Name, int First, string[] Parts, bool Side = false)
{
    public int Count => Parts.Length;
}

/// <summary>
/// Fossilien: welche es gibt, was an welcher Stelle im Gestein steckt, wie man sie freilegt (erst der Meißel, dann der Pinsel) und wie Skelette auf ihren Sockeln
/// zusammenfinden. Zahlen vorläufig.
/// </summary>
public static class Fossils
{
    public static readonly FossilBeast[] Beasts =
    [
        new("Fischsaurier", 0, ["Schädel", "Brustkorb", "Rumpf", "Schwanz"]),
        new("Schlangenhalssaurier", 4, ["Schädel", "Hals", "Brustkorb", "Beckengürtel", "Schwanz"]),
        new("Raubsaurier", 9, ["Schädel", "Brustkorb", "Hinterbeine", "Schwanz"]),
        new("Mammut", 13, ["Schädel", "Vorderleib", "Hinterleib"]),
        new("Flugsaurier", 16, ["Linker Flügel", "Rumpf", "Rechter Flügel"], Side: true),
    ];

    public static readonly string[] WallNames = ["Ammonit", "Riesenammonit", "Trilobit", "Seelilie", "Farnabdruck", "Fischabdruck", "Libellenabdruck", "Blattabdruck"];

    /// <summary>So viele Wandstücke sind Schalen, die übrigen Abdrücke.</summary>
    public const int ShellKinds = 4;

    /// <summary>Schläge mit dem Meißel je Stufe und Striche mit dem Pinsel, bis das Fossil frei liegt.</summary>
    public const int ChiselStrokes = 4, BrushStrokes = 5;

    public static FossilBeast BeastOf(int part) => Beasts.Last(b => b.First <= part);

    public static string NameOf(int part)
    {
        var b = BeastOf(part);
        return $"{b.Name}: {b.Parts[part - b.First]}";
    }

    /// <summary>Das Fundstück (Skelettteil oder Wandstück) als Gegenstand.</summary>
    public static FossilFamily FamilyOf(ushort piece) => RelicIds.IsPart(piece) ? FossilFamily.Bone : RelicIds.WallKindOf(piece) < ShellKinds ? FossilFamily.Shell : FossilFamily.Print;

    /// <summary>
    /// Was in dem Fossil an dieser Stelle steckt: in einer Fundschicht das Stück, das dort liegt, sonst eins nach dem Würfel der Stelle. Nichts davon wird
    /// gespeichert, es folgt aus Startzahl und Lage.
    /// </summary>
    public static ushort PieceAt(TerrainGenerator gen, BlockPos pos, FossilFamily family)
    {
        if (gen.FossilAt(pos) is { } lies && FamilyOf(lies) == family) return lies;
        double roll = Hashing.Unit(gen.Seed + 44100, pos.X, pos.Y, pos.Z);
        return family switch
        {
            FossilFamily.Bone => RelicIds.PartId((int)(roll * RelicIds.Parts)),
            FossilFamily.Shell => RelicIds.WallOf((int)(roll * ShellKinds)),
            _ => RelicIds.WallOf(ShellKinds + (int)(roll * (RelicIds.WallKinds - ShellKinds))),
        };
    }

    // ---------------- Skelette ----------------

    /// <summary>Wohin es vom Teil i zum Teil i + 1 geht, wenn das Tier nach <paramref name="facing"/> blickt: nach hinten, beim Flugsaurier nach rechts.</summary>
    public static (int X, int Z) Step(FossilBeast beast, int facing) => Facings.Dir((facing + (beast.Side ? 1 : 2)) & 3);

    /// <summary>
    /// Richtung, in der dieses Teil hier stehen soll: Steht ein Nachbar desselben Tiers so, dass es an ihn passt, wie er, sonst mit der Seite zum Spieler (<paramref name="look"/>
    /// ist seine Blickrichtung), der Flugsaurier mit der Brust.
    /// </summary>
    public static int FacingFor(Func<BlockPos, ushort> blockAt, BlockPos pos, int part, int look)
    {
        var beast = BeastOf(part);
        for (int f = 0; f < 4; f++)
        {
            var (x, z) = Step(beast, f);
            if (Fits(pos.Offset(x, 0, z), part + 1, f) || Fits(pos.Offset(-x, 0, -z), part - 1, f)) return f;
        }
        for (int d = 0; d < 4; d++) // ein Nachbar des Tiers, der nicht anschließt: wenigstens in dieselbe Richtung
        {
            var (x, z) = Facings.Dir(d);
            ushort id = blockAt(pos.Offset(x, 0, z));
            if (RelicIds.IsPart(id) && BeastOf(RelicIds.PartOf(id)) == beast) return RelicIds.FacingOf(id);
        }
        return beast.Side ? (look + 2) & 3 : (look + 3) & 3;

        bool Fits(BlockPos at, int other, int f) => other >= beast.First && other < beast.First + beast.Count && blockAt(at) == RelicIds.PartId(other, f);
    }

    /// <summary>Welche Teile dieses Skeletts hier richtig aneinanderstehen, ein Bit je Teil.</summary>
    public static int Assembled(Func<BlockPos, ushort> blockAt, BlockPos pos, ushort id)
    {
        int part = RelicIds.PartOf(id), facing = RelicIds.FacingOf(id), found = 1 << part - BeastOf(part).First;
        var beast = BeastOf(part);
        var (x, z) = Step(beast, facing);
        for (int dir = -1; dir <= 1; dir += 2)
            for (int i = 1; part + dir * i >= beast.First && part + dir * i < beast.First + beast.Count; i++)
            {
                if (blockAt(pos.Offset(x * dir * i, 0, z * dir * i)) != RelicIds.PartId(part + dir * i, facing)) break;
                found |= 1 << part + dir * i - beast.First;
            }
        return found;
    }

    /// <summary>Infozeile an einem Fossil im Gestein: wie weit es ist.</summary>
    public static string Info(FossilStage stage) => stage switch { FossilStage.Carved => "halb freigelegt", FossilStage.Dusty => "noch voll Staub", FossilStage.Clean => "liegt frei", _ => "" };

    /// <summary>Zeile „womit abbauen“: Abbauen lässt sich ein Fossil auch mit der Hacke, aber dann ist es hin. Genannt wird, was es heil herausholt.</summary>
    public static ToolNeed Need(FossilStage stage) => stage switch
    {
        FossilStage.Dusty => new("Heil nur mit dem Pinsel", RelicIds.Brush, ToolFit.Free),
        FossilStage.Clean => new("Von Hand herausnehmen", 0, ToolFit.Free),
        _ => new("Heil nur mit Meißel und Hammer", BlockInfo.SimplestTool(ToolKind.Chisel)?.Id ?? 0, ToolFit.Free),
    };

    /// <summary>Infozeile beim Anschauen eines Skelettteils: was noch fehlt.</summary>
    public static string Info(Func<BlockPos, ushort> blockAt, BlockPos pos, ushort id)
    {
        var beast = BeastOf(RelicIds.PartOf(id));
        int found = Assembled(blockAt, pos, id), have = System.Numerics.BitOperations.PopCount((uint)found);
        if (have == beast.Count) return "Skelett vollständig";
        int missing = Enumerable.Range(0, beast.Count).First(i => (found >> i & 1) == 0);
        return $"{have} von {beast.Count} Teilen, es fehlt: {beast.Parts[missing]}";
    }
}
