using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Metallbruch und Einschmelzen (Items/MetalItems.Scrap.cs). Der wichtigste Test hier beweist über alle Rezepte, dass Herstellen und Einschmelzen im Kreis nie
/// mehr Metall gibt, als hineingesteckt wurde.
/// </summary>
public static class MetalScrapTests
{
    private static string N(ushort id) => ItemRegistry.Get(id).Name;

    /// <summary>Ein Schritt: was er braucht (je Zutat eine Auswahl), was herauskommt und was nebenbei abfällt.</summary>
    private sealed record Step(string Name, (ushort[] Any, double Amount)[] In, ushort Out, double Count, ushort Side = 0, double SideCount = 0);

    /// <summary>
    /// Einheiten Metall, die man aus einem Stück höchstens zurückbekommt: im Tiegel, als Bruch, im Rennofen oder Elektroofen. Barren, Luppe und Blasenstahl sind je ein
    /// Barren wert, Späne ein Zwanzigstel.
    /// </summary>
    private static double Worth(ushort id) => Casting.Units(new ItemStack(id, 1), out var metal) > 0 && metal == Metal.Glass ? 0 : System.Math.Max(Casting.Units(new ItemStack(id, 1), out _), System.Math.Max(MetalItems.ScrapUnits(id, out _),
        Metals.IngotMetal(id) is not null || id is ItemIds.Bloom or ItemIds.BlisterSteel or ItemIds.PigIron ? Casting.UnitsPerIngot : MachiningItems.IsSwarf(id) ? Casting.UnitsPerNugget : 0));

    /// <summary>Alle Wege, auf denen im Spiel aus Dingen andere werden und Metall im Spiel ist.</summary>
    private static List<Step> Steps()
    {
        var steps = new List<Step>();
        foreach (var r in Recipes.All)
            steps.Add(new($"Rezept {r.Id}", [.. r.Inputs.Select((want, i) => (Recipes.Variants(want, r.Strict(want)).ToArray(), (double)r.Amount(i)))], r.Output.Id, r.Output.Count));
        foreach (var r in Forging.All) // Luppe und Blasenstahl: ein Klumpen; sonst so viele Barren, wie die Vorlage braucht
            steps.Add(new($"Amboss {r.Id}", [([r.Input], System.Math.Max(1, r.Ingots))], ToolHeads.HeadOf(r.Output.Id), r.Output.Count));
        foreach (var m in ToolMaterials.All) // ein angefangenes Stück braucht wenigstens einen Barren
            steps.Add(new($"angefangen aus {m.Name}", [([.. new[] { Metals.Ingot(m.Metal) }, .. m.Metal == Metal.Iron ? [ItemIds.Bloom] : m.Metal == Metal.Steel ? new[] { ItemIds.BlisterSteel } : []], 1)],
                Forging.PieceItem(m.Metal), 1));
        foreach (var shape in Enum.GetValues<MoldShape>())
        foreach (var metal in Enum.GetValues<Metal>())
            if (Metals.CastResult(shape, metal) is var cast and not 0)
                steps.Add(new($"Guss {shape} {metal}", [([Melt], Casting.CastUnits(shape))], cast, Casting.ResultCount(shape)));
        foreach (var r in Rolling.Recipes) steps.Add(new($"Walzwerk {r.Program} {r.Metal}", [([r.Input], r.InputCount)], r.Output, r.OutputCount));
        foreach (var r in Mechanics.Recipes)
            steps.Add(new($"{r.Machine} {N(r.Input)}", r.Extra != 0 ? [([r.Input], r.InputCount), ([r.Extra], r.ExtraCount)] : [([r.Input], r.InputCount)], r.Output, r.OutputCount));
        foreach (var job in Machining.All)
        foreach (var tool in Machining.Tools.Where(t => Machining.Can(t.Tool, job)).Select(t => t.Tool))
        {
            double blanks = job.BlankCount - Machining.Rest(tool, job) / 100.0; // bessere Maschinen lassen vom Rohling etwas übrig
            steps.Add(new($"{tool} {job.Name}", [(Recipes.Variants(job.Blank, false).ToArray(), blanks), .. job.Parts.Skip(1).Select(p => (new[] { p.Item }, (double)p.Count))],
                job.Output, job.Count, Machining.SwarfOf(job.Blank), Machining.Swarf(tool, job)));
        }
        foreach (var p in ItemCatalog.Processes().Where(p => p.Station is ContainerKind.Bloomery or ContainerKind.BlastFurnace or ContainerKind.Cementation or ContainerKind.Finery))
            steps.Add(new($"{p.Station} {N(p.Input)}", [([p.Input], p.InputCount)], p.Output, p.OutputCount));
        return steps;
    }

    /// <summary>Steht für eine Einheit flüssiges Metall im Tiegel.</summary>
    private const ushort Melt = ushort.MaxValue;

    [Test]
    public static void NoRoundOfMakingAndMeltingGainsMetal()
    {
        // Jedes Ding bekommt einen Preis in Einheiten Metall: der kleinste, für den es sich über irgendeinen Weg herstellen lässt. Rohstoffe kosten, was in ihnen steckt.
        // Stimmt der Preis für jeden Schritt und ist kein Ding beim Einschmelzen mehr wert als sein Preis, kann keine Folge von Schritten Metall vermehren.
        var steps = Steps();
        Assert.True(steps.Count > 3000, $"nur {steps.Count} Schritte");
        var price = new Dictionary<ushort, double> { [Melt] = 1 };
        double Of(ushort id) => price.TryGetValue(id, out double p) ? p : double.PositiveInfinity;
        var made = steps.Select(s => s.Out).ToHashSet();
        var ore = OreWorth(steps);
        foreach (ushort id in steps.SelectMany(s => s.In).SelectMany(i => i.Any).Where(i => i != Melt && !made.Contains(i))) price[id] = System.Math.Max(Worth(id), ore.GetValueOrDefault(id));
        var by = new Dictionary<ushort, Step>();
        int rounds = 0;
        var first = new List<string>(); // die ersten Schritte, die etwas zu billig machen: dort sitzt der Fehler, alles Weitere folgt daraus
        for (bool more = true; more; rounds++)
        {
            more = false;
            Assert.True(rounds < 200, "ein Kreis macht etwas immer billiger: " + string.Join("; ", first.Take(20)));
            foreach (var s in steps)
            {
                double cost = (s.In.Sum(i => i.Amount * i.Any.Min(Of)) - s.SideCount * (s.Side == 0 ? 0 : Worth(s.Side))) / s.Count;
                if (cost >= Of(s.Out) - 1e-9) continue;
                if (cost < Worth(s.Out) - 1e-6 && Of(s.Out) >= Worth(s.Out) - 1e-6)
                    first.Add($"{N(s.Out)} für {cost:0.##} statt {Worth(s.Out)} ({s.Name}: {string.Join(", ", s.In.Select(i => $"{i.Amount:0.##} {(i.Any.MinBy(Of) is var c && c == Melt ? "Schmelze" : N(c))} zu {i.Any.Min(Of):0.#}"))})");
                price[s.Out] = cost;
                by[s.Out] = s;
                more = true;
            }
        }
        var gains = steps.Select(s => s.Out).Distinct().Where(id => Worth(id) > Of(id) + 1e-6)
            .Select(id => $"{N(id)}: wert {Worth(id)}, herstellbar für {Of(id):0.#} ({by[id].Name})").ToList();
        Assert.True(gains.Count == 0, "Gewinn: " + string.Join("; ", first.Take(20)) + " | " + string.Join("; ", gains.Take(20)));
        // auch Brocken und Klumpen dürfen nicht billiger zu haben sein, als sie im besten Ofen hergeben
        foreach (var (id, value) in ore) Assert.True(value <= Of(id) + 1e-6, $"{N(id)}: gibt {value:0.#} her, kostet {Of(id):0.#} ({(by.TryGetValue(id, out var how) ? how.Name : "roh")})");
    }

    /// <summary>Was aus dem Berg kommt (und die alten Metallstiefel aus Spielständen, die man nur noch in Blech zurückverwandeln kann).</summary>
    private static bool IsRaw(ushort id) => Ores.IsCopperChunk(id) || Ores.IsIronChunk(id) || Ores.IsLeadChunk(id) || OreLumps.Is(id) || CrystalOres.Is(id)
        || id is ItemIds.Cassiterite or ItemIds.Sphalerite or ItemIds.Bismuthinite or ItemIds.GoldOre or ItemIds.GoldNugget || id is >= OreIds.SilverNugget and <= OreIds.MeteorChunk
        || Enumerable.Range(0, DecoJewels.Count).Any(k => DecoJewels.Of(k) == id) // Metallschmuck gibt es nur als Fund
        || ToolMaterials.Classic.Any(m => Metals.Armor(m, ArmorPiece.Boots) == id);

    /// <summary>
    /// Wie viel Metall höchstens in einem rohen Stück steckt: das meiste, was ein Schritt allein aus ihm holt. Der Hochofen holt aus Eisenerz doppelt so viel wie der
    /// Rennofen, das ist kein Gewinn aus Metall.
    /// </summary>
    private static Dictionary<ushort, double> OreWorth(List<Step> steps)
    {
        var alone = steps.Where(s => s.In.Length == 1).SelectMany(s => s.In[0].Any.Where(IsRaw).Select(raw => (Raw: raw, Step: s))).ToList();
        var worth = alone.Select(a => a.Raw).Distinct().ToDictionary(r => r, Worth);
        for (int round = 0; round < 6; round++)
            foreach (var (raw, s) in alone)
                worth[raw] = System.Math.Max(worth[raw], s.Count * System.Math.Max(Worth(s.Out), worth.GetValueOrDefault(s.Out)) / s.In[0].Amount);
        return worth;
    }
}
