using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Metalle und Legierungen des Pakets: Barren ohne eigenes Werkzeug (Nickel, Elektrum, Kupfernickel, Molybdochalkos und die Lote), was sie
/// schmilzt, wie sie sich im Tiegel mischen (Anteile wie in Vintage Story) und die Prospektierhacken, die man schmiedet. Silber, Gold,
/// Schwarzbronze und Meteoreisen sind Werkzeugmaterial (<see cref="ToolMaterials"/>).
/// </summary>
public static class OreMetals
{
    public static bool IsIngotOnly(Metal m) =>
        m is Metal.Nickel or Metal.Electrum or Metal.Cupronickel or Metal.Molybdochalkos or Metal.SilverSolder or Metal.LeadSolder or Metal.Zinc or Metal.Bismuth;

    public static readonly (Metal Metal, ushort Item, string Key, string Name, double MeltPoint)[] Plain =
    [
        (Metal.Nickel, OreIds.NickelIngot, "nickel", "Nickel", 1325),
        (Metal.Electrum, OreIds.ElectrumIngot, "electrum", "Elektrum", 1010),
        (Metal.Cupronickel, OreIds.CupronickelIngot, "cupronickel", "Kupfernickel", 1171),
        (Metal.Molybdochalkos, OreIds.MolybdochalkosIngot, "molybdochalkos", "Molybdochalkos", 902),
        (Metal.SilverSolder, OreIds.SilverSolder, "silversolder", "Silberlot", 758),
        (Metal.LeadSolder, OreIds.LeadSolder, "leadsolder", "Weichlot", 327),
        (Metal.Zinc, OreIds.ZincIngot, "zinc", "Zink", 420),
        (Metal.Bismuth, OreIds.BismuthIngot, "bismuth", "Wismut", 271),
    ];

    private static (Metal Metal, ushort Item, string Key, string Name, double MeltPoint) Of(Metal m)
    {
        foreach (var p in Plain)
            if (p.Metal == m) return p;
        throw new ArgumentException($"kein Metall ohne Werkzeug: {m}");
    }

    public static string Name(Metal m) => Of(m).Name;

    public static string Key(Metal m) => Of(m).Key;

    public static ushort Ingot(Metal m) => Of(m).Item;

    public static double MeltPoint(Metal m) => Of(m).MeltPoint;

    public static Metal? MetalOfIngot(ushort id)
    {
        foreach (var p in Plain)
            if (p.Item == id) return p.Metal;
        return null;
    }

    /// <summary>
    /// So viele Brocken Meteoreisen gibt der Rennofen je Barren (Vintage Story: zwei). Anders als die anderen Erze gehen sie nicht in den Tiegel,
    /// wie dort, wo kein Tiegelfeuer heiß genug dafür ist.
    /// </summary>
    public const int MeteorPerIngot = 2;

    /// <summary>Was ein Stück aus diesem Paket im Tiegel hergibt, 0 = nichts davon.</summary>
    public static int MeltUnits(ushort id, out Metal metal)
    {
        switch (id)
        {
            case OreIds.SilverNugget: metal = Metal.Silver; return Casting.UnitsPerNugget;
            case OreIds.NickelNugget: metal = Metal.Nickel; return Casting.UnitsPerNugget;
        }
        if (MetalOfIngot(id) is { } m)
        {
            metal = m;
            return Casting.UnitsPerIngot;
        }
        metal = Metal.Copper;
        return 0;
    }

    // ---------------- Legierungen ----------------

    /// <summary>Eine Legierung: was daraus wird und wie viel von jedem Metall darin sein muss.</summary>
    public readonly record struct Blend(Metal Result, (Metal Metal, double Min, double Max)[] Parts);

    public static readonly Blend[] Blends =
    [
        new(Metal.BlackBronze, [(Metal.Copper, 0.68, 0.84), (Metal.Silver, 0.08, 0.16), (Metal.Gold, 0.08, 0.16)]),
        new(Metal.Electrum, [(Metal.Silver, 0.40, 0.60), (Metal.Gold, 0.40, 0.60)]),
        new(Metal.Cupronickel, [(Metal.Copper, 0.65, 0.75), (Metal.Nickel, 0.25, 0.35)]),
        new(Metal.Molybdochalkos, [(Metal.Copper, 0.08, 0.12), (Metal.Lead, 0.88, 0.92)]),
        new(Metal.SilverSolder, [(Metal.Silver, 0.40, 0.50), (Metal.Tin, 0.50, 0.60)]),
        new(Metal.LeadSolder, [(Metal.Lead, 0.45, 0.55), (Metal.Tin, 0.45, 0.55)]),
    ];

    /// <summary>
    /// Was aus dem Tiegel wird, wenn darin mehrere Metalle liegen, von denen eines Silber, Gold, Nickel oder Blei ist. Null: Das ist Sache der alten
    /// Regeln (Kupfer, Zinn, Bronze, nur ein Metall …).
    /// </summary>
    public static Casting.Charge? Alloy(IEnumerable<ItemStack> content)
    {
        var units = new Dictionary<Metal, int>();
        foreach (var s in content)
        {
            if (!s.IsEmpty && (Casting.AlloyUnits(s.Id) > 0 || s.Id == ItemIds.Pyrite)) return null;
            int u = Casting.Units(s, out var m) * s.Count;
            if (u > 0) units[m] = units.GetValueOrDefault(m) + u;
        }
        if (units.Count < 2 || !units.Keys.Any(m => m is Metal.Silver or Metal.Gold or Metal.Nickel or Metal.Lead)) return null;

        int total = units.Values.Sum();
        Casting.Charge No(string why) => new(null, total, 0, why);
        foreach (var blend in Blends)
        {
            if (blend.Parts.Length != units.Count || !blend.Parts.All(p => units.ContainsKey(p.Metal))) continue;
            if (total > Casting.CrucibleCapacity) return No($"Zu viel für einen Tiegel: {total} Einheiten, er fasst {Casting.CrucibleCapacity}.");
            foreach (var (metal, min, max) in blend.Parts)
            {
                double share = units[metal] / (double)total;
                if (!Metals.Within(share, min, max))
                    return No($"Zu {(share < min ? "wenig" : "viel")} {Metals.Name(metal)} für {Metals.Name(blend.Result)} "
                        + $"({share * 100:0.#} %, gebraucht {min * 100:0} bis {max * 100:0} %).");
            }
            return new Casting.Charge(blend.Result, total, blend.Parts.Max(p => Heat.MeltPoint(p.Metal)), "");
        }
        // Teile einer Legierung sind beisammen, aber nicht alle
        foreach (var blend in Blends)
            if (units.Keys.All(m => blend.Parts.Any(p => p.Metal == m)))
                return No($"Für {Metals.Name(blend.Result)} fehlt noch {Metals.Name(blend.Parts.First(p => !units.ContainsKey(p.Metal)).Metal)}.");
        return null;
    }

    // ---------------- Prospektierhacken ----------------

    /// <summary>Haltbarkeit je Metall (Vintage Story).</summary>
    public static int PickDurability(Metal m) => m switch
    {
        Metal.Copper => 150, Metal.Bronze => 250, Metal.Iron => 650, Metal.Steel => 1625, Metal.Gold => 60, Metal.Silver => 80,
        Metal.BlackBronze => 350, Metal.MeteoricIron => 900, Metal.BismuthBronze => 300, _ => 100,
    };

    /// <summary>Schaden der Prospektierhacke (Vintage Story, prospectingpick.json).</summary>
    public static float PickDamage(Metal m) => m switch
    {
        Metal.Copper => 1.25f, Metal.Bronze => 1.75f, Metal.Iron => 2.25f, Metal.Steel => 2.5f, Metal.Gold or Metal.Silver => 1.75f,
        Metal.BlackBronze => 2f, Metal.MeteoricIron => 2.35f, Metal.BismuthBronze => 1.5f, _ => 1.25f,
    };

    public static Metal? PickMetalOfItem(ushort id) => OreIds.PickMetal(id);

    // links die Haue, mittig das Auge für den Stiel, rechts die lange Spitze
    private static readonly string[] PickShape = ["11.............", "1111.....1.....", "111111111111111", "1111.....1.....", "11............."];

    // ein Klotz mit gebrochenen Ecken auf der Stielseite
    private static readonly string[] HelveShape = [".333333", "3333333", "3333333", ".333333"];

    /// <summary>Ein Block, zwei Würfel hoch.</summary>
    private static string[] Slab(int wide, int deep) => [.. Enumerable.Repeat(new string('2', wide), deep)];

    /// <summary>Am Amboss aus einem Barren; die Nummer der Vorlage ist die Nummer der Hacke.</summary>
    public static IEnumerable<SmithRecipe> Forgings(Func<string[], byte[]> parse)
    {
        foreach (var m in OreIds.PickMetals)
            yield return new SmithRecipe { Id = OreIds.Pick(m), Metal = m, Output = new ItemStack(OreIds.Pick(m), 1), Heights = parse(PickShape) };
        // Eisenamboss wie in Vintage Story: Unter- und Oberteil aus je fünf Barren (196 und 210 Würfel)
        yield return new SmithRecipe { Id = OreIds.IronAnvilBase, Metal = Metal.Iron, Output = new ItemStack(OreIds.IronAnvilBase, 1), Heights = parse(Slab(14, 7)) };
        yield return new SmithRecipe { Id = OreIds.IronAnvilTop, Metal = Metal.Iron, Output = new ItemStack(OreIds.IronAnvilTop, 1), Heights = parse(Slab(15, 7)) };
        // Stielhammerkopf aus zwei Barren (78 Würfel, drei hoch); die Bronzen gießt man auch
        foreach (var metal in OreIds.HelveMetals)
            yield return new SmithRecipe { Id = OreIds.HelveHead(metal), Metal = metal, Output = new ItemStack(OreIds.HelveHead(metal), 1), Heights = parse(HelveShape) };
        // ebenso die aus Meteoreisen und Stahl (beide schmiedet erst ein Eisenamboss)
        foreach (var (lower, upper, metal) in new[]
                 {
                     (OreIds.MeteorAnvilBase, OreIds.MeteorAnvilTop, Metal.MeteoricIron), (OreIds.SteelAnvilBase, OreIds.SteelAnvilTop, Metal.Steel),
                 })
        {
            yield return new SmithRecipe { Id = lower, Metal = metal, Output = new ItemStack(lower, 1), Heights = parse(Slab(14, 7)) };
            yield return new SmithRecipe { Id = upper, Metal = metal, Output = new ItemStack(upper, 1), Heights = parse(Slab(15, 7)) };
        }
    }
}
