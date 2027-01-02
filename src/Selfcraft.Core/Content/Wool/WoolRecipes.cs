using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content.Wool;

/// <summary>Was im Raster und im Fass mit Wolle geschieht, und wie die Farbe des Garns ins fertige Stück kommt.</summary>
public static class WoolRecipes
{
    /// <summary>Waschen: ein Liter Wasser auf zwei Stück, über Nacht. Walken im Fass, ohne Walkmühle: kardierte Wolle in Wasser, langsam.</summary>
    public const int WashPerLiter = 2, FeltWool = 3, FeltLiters = 2;
    public const double WashHours = 6, FeltHours = 16;

    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.WaterLiquid, WoolIds.RawWool, WashPerLiter, 0, WoolIds.Washed, WashPerLiter, Hours: WashHours),
        new(ItemIds.WaterLiquid, WoolIds.Roving, FeltWool, 0, WoolIds.Felt, 1, FeltLiters, FeltHours),
    ];

    /// <summary>Nimmt im Färbebad Farbe an, ohne Beize: alles außer der ungewaschenen Wolle.</summary>
    public static bool TakesDye(ushort id) => WoolIds.IsColoured(id) && id != WoolIds.RawWool;

    /// <summary>So viele Stück färben zwei Liter Bad: von Wolle und Garn so viele, wie ein Tuch braucht.</summary>
    public static int PerBath(ushort id) => id is WoolIds.Washed or WoolIds.Roving or WoolIds.Yarn or DyeingIds.RawSilk or DyeingIds.SilkThread ? 4 : 1;

    // ---------------- Farbe im Raster ----------------

    /// <summary>Farbe, die dieses Garn, Tuch oder dieser Filz einem genähten Stück gibt; null: ungefärbt oder keines davon.</summary>
    public static Dye? HueIn(ItemStack s) => !s.IsEmpty && s.Id is WoolIds.Yarn or WoolIds.Cloth or WoolIds.Felt or DyeingIds.SilkThread or DyeingIds.SilkCloth && s.Hue is > 0 and <= Shades.Count and var hue ? (Dye)(hue - 1) : null;

    /// <summary>Teppiche, Behänge und Polster haben je Farbe eine eigene Kennung: aus Wolle genäht bekommen sie die, die am häufigsten im Raster liegt, aus ungefärbter die weiße.</summary>
    public static ItemStack Coloured(ItemStack output, ReadOnlySpan<ItemStack> grid)
    {
        if (DyeingPack.Tinted(output, grid) is { } silk) return silk; // Vorhang und Kissen aus Seide
        if (output.IsEmpty || Recoloured(output.Id, Dye.White) is null) return output;
        Span<int> count = stackalloc int[Dyes.Count];
        bool wool = false;
        var best = Dye.White;
        foreach (var s in grid)
        {
            wool |= !s.IsEmpty && s.Id is WoolIds.Yarn or WoolIds.Cloth;
            if (HueIn(s) is { } shade && Shades.Base(shade) is var d && ++count[(int)d] > count[(int)best]) best = d; // Teppiche gibt es nur in den Grundfarben
        }
        return wool ? output with { Id = Recoloured(output.Id, best)!.Value } : output;
    }

    private static ushort? Recoloured(ushort id, Dye d) =>
        Array.IndexOf(Rugs, id) >= 0 ? Decor.RugOf(d)
        : Array.IndexOf(Hung, id) >= 0 ? Decor.HangingOf(d)
        : id >= HomeIds.Diamond && id < HomeIds.Diamond + Dyes.Count ? (ushort)(HomeIds.Diamond + (int)d)
        : id >= HomeIds.Runner && id < HomeIds.Runner + 2 * Dyes.Count ? (ushort)(HomeIds.Runner + 2 * (int)d)
        : HomeIds.IsCushion(id) ? (ushort)(HomeIds.Cushion + (int)d)
        : HouseIds.Is(id) && HouseIds.PartOf(id) == HousePart.Sofa && HouseIds.Of(id).Style < Dyes.Count ? HouseIds.Make(HousePart.Sofa, (int)d)
        : null;

    private static readonly ushort[] Rugs = [.. Dyes.All.Select(Decor.RugOf)], Hung = [.. Dyes.All.Select(Decor.HangingOf)];

    // ---------------- Rezepte ----------------

    /// <summary>Ein Rezept aus einer Anordnung: Zeilen mit „/“, „_“ leer, „T“ das Werkzeug, sonst je Zutat ein Buchstabe, dahinter die Menge, wenn sie über eins liegt.</summary>
    public static Recipe Laid(int id, ItemStack output, string lay, Func<char, ushort> good, ToolKind tool = ToolKind.None, params ToolKind[] more)
    {
        lay = lay.TrimEnd('/'); // kennzeichnet einzeilige Muster, sonst hielte der Textsucher sie für ein Wort
        var shape = new System.Text.StringBuilder();
        var inputs = new List<ushort>();
        var amounts = new List<int>();
        for (int i = 0; i < lay.Length; i++)
        {
            char c = lay[i];
            if (char.IsDigit(c)) { amounts[^1] = amounts[^1] == 1 && !char.IsDigit(lay[i - 1]) ? c - '0' : amounts[^1] * 10 + c - '0'; continue; }
            if (!char.IsLetter(c) || c == 'T') { shape.Append(c); continue; }
            shape.Append('#');
            inputs.Add(good(c));
            amounts.Add(1);
        }
        return new Recipe(id, output, [.. inputs], tool) { More = more, Shape = shape.ToString(), Amounts = amounts.All(n => n == 1) ? null : [.. amounts] };
    }

    public static IEnumerable<Recipe> All()
    {
        const int r = WoolIds.FirstRecipe;
        static ushort Good(char c) => c switch
        {
            'A' => WoolIds.Cloth, 'F' => WoolIds.Felt, 'Y' => WoolIds.Yarn, 'W' => WoolIds.Washed,
            'b' => Grid.AnyBoard, 'p' => Grid.AnyPlanks, 'l' => Grid.AnyLog, 's' => ItemIds.Stick, 'N' => Grid.AnyNails, 'E' => ItemIds.Leather, 'Z' => ItemIds.Cordage, 'S' => ItemIds.StoneChunk,
            'k' => ItemIds.Bone, 'x' => BlockIds.Axle, 'g' => Grid.AnyGear, 'I' => ItemIds.IronPlate, 'P' => WoolIds.Spindle, 'C' => WoolIds.Cards, 'M' => ItemIds.Rope,
            _ => throw new InvalidOperationException($"Wolle: Zutat {c}"),
        };
        foreach (var own in WoolClothes.Recipes(r)) yield return own; // 54100 bis 54139
        Recipe R(int n, ushort item, int count, string lay, ToolKind tool = ToolKind.None, params ToolKind[] more) => Laid(r + n, new ItemStack(item, count), lay, Good, tool, more);

        // Werkzeug
        yield return R(40, WoolIds.Cards, 1, "bEb/_N_");
        yield return R(41, WoolIds.Spindle, 1, "Ts/_b", ToolKind.Knife);
        yield return R(42, WoolIds.Needles, 1, "kTk", ToolKind.Knife);

        // Geräte: die von Hand aus Holz, die an der Welle mit Eisen
        yield return R(45, WoolIds.Item(WoolPart.Wheel), 1, "_xZ/bPb/s_s");
        yield return R(46, WoolIds.Item(WoolPart.WeightLoom), 1, "sbs/bZb/S2_S2");
        yield return R(47, WoolIds.Item(WoolPart.TreadleLoom), 1, "pxp/sZ4s/pNp");
        yield return R(48, WoolIds.Item(WoolPart.Carder), 1, "ICI/gxg/lNl");
        yield return R(49, WoolIds.Item(WoolPart.SpinFrame), 1, "PIP/gxg/lNl");
        yield return R(50, WoolIds.Item(WoolPart.PowerLoom), 1, "IZ4I/gxg/lN2l");
        yield return R(51, WoolIds.Item(WoolPart.FullingMill), 1, "l_l/gxg/pNp");

        // fürs Haus
        yield return R(60, WoolIds.Blanket, 1, "AAA/AAA/YTY", ToolKind.Needle);
        yield return R(61, Decor.RugOf(Dye.White), 6, "AA/");
        yield return R(62, Decor.HangingOf(Dye.White), 2, "s/A");
        yield return R(63, HomeIds.Diamond, 6, "AY2A/");
        yield return R(64, HomeIds.Runner, 6, "A/Y2/A");
        yield return R(65, HomeIds.Cushion, 2, "A/W3/A");
        yield return R(66, HouseIds.Make(HousePart.Sofa), 1, "A2W6A2/b2Nb2");
        yield return R(67, DecoBlankets.Of(9), 1, "AAA/_Y_");
    }
}
