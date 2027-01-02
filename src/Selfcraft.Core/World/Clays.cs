using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.World;

/// <summary>
/// Farbe gebrannter Töpferware (Vintage Story). <see cref="Plain"/> ist blauer Ton aus der Brenngrube, das bisherige Aussehen; Rohes trägt schon die Farbe
/// seines Tons (rot: <see cref="Earth"/>, Feuerton: <see cref="Fire"/>). Hinter den Farben stehen die Töpfe aus Metall (<see cref="Content.Cookware"/>).
/// Wird als Zahl gespeichert: nur hinten anfügen.
/// </summary>
public enum ClayHue : byte { Plain, Earth, Fire, Black, Brown, Cream, Gray, Orange, Red, Tan, CopperPot, IronPot, PressurePot, TinCup }

/// <summary>
/// Farbige Keramik. Dinge ohne eigenen Block (Schüssel, Topf, Steintopf, Krug, Tiegel, Gießkanne, Gussformen, leere Öllampe, alles Rohe) tragen ihre Farbe in
/// <see cref="ItemStack.Hue"/>. Blöcke (Vorratsgefäß, Blumentopf, Blumenschale, Öllampe) haben je Farbe eine eigene Kennung ab <see cref="First"/>, dazu
/// Töpfe und Schalen mit Glasur und bemalte Vorratsgefäße. Wie bei den Hölzern (<see cref="WoodVariants"/>) fragen Regeln mit <see cref="Base"/>, und was
/// sie als Kennung zurückgeben, geht durch <see cref="Like(ushort, ushort)"/>.
/// </summary>
public static class Clays
{
    /// <summary>So viele Farben hat der Ton, mit <see cref="ClayHue.Plain"/>.</summary>
    public const int Hues = 10;

    public const ushort First = BlockIds.Roofs2End, End = First + 208;

    /// <summary>Schlüssel und Name je Farbe (<see cref="ClayHue"/>), dazu ihr Ton.</summary>
    public static readonly (string Key, string Name, (double R, double G, double B) Rgb)[] Colors =
    [
        ("plain", "", (172, 116, 78)), ("earthy_orange", "erdorange", (190, 92, 50)), ("fire", "Feuerton", (206, 180, 128)), ("black", "schwarz", (66, 62, 64)),
        ("brown", "braun", (104, 66, 46)), ("cream", "cremefarben", (228, 218, 192)), ("gray", "grau", (134, 133, 130)), ("orange", "orange", (220, 132, 56)),
        ("red", "rot", (152, 54, 42)), ("tan", "hellbraun", (190, 148, 108)),
    ];

    /// <summary>Glasuren der Blumentöpfe.</summary>
    public static readonly (string Key, string Name)[] PotGlazes =
    [
        ("amber", "Bernstein"), ("bone_ash", "Knochenasche"), ("celadon", "Seladon"), ("copper", "Kupfer"), ("earthen", "Irden"), ("moss", "Moos"), ("ochre", "Ocker"),
        ("rutile", "Rutil"), ("sea_salt", "Meersalz"), ("tenmoku", "Temmoku"),
    ];

    /// <summary>Glasuren der Blumenschalen.</summary>
    public static readonly (string Key, string Name)[] BowlGlazes =
    [
        ("amber", "Bernstein"), ("ash_forest", "Aschewald"), ("copper", "Kupfer"), ("chthonic", "Unterwelt"), ("earthen", "Irden"), ("loam", "Lehm"), ("ochre", "Ocker"),
        ("rime", "Raureif"), ("sea_salt", "Meersalz"), ("tenmoku", "Temmoku"), ("undergrowth", "Unterholz"),
    ];

    /// <summary>Muster der bemalten Vorratsgefäße.</summary>
    public static readonly (string Key, string Name)[] Paintings =
    [
        ("abyss", "Abgrund"), ("ash_forest", "Aschewald"), ("chains", "Ketten"), ("chthonic", "Unterwelt"), ("copper", "Kupfer"), ("earthen", "Irden"),
        ("entrenched", "Gräben"), ("golden", "Gold"), ("rain", "Regen"), ("cowrie", "Kaurischnecke"), ("rime", "Raureif"), ("oxblood", "Ochsenblut"), ("loam", "Lehm"),
        ("moth_eaten", "Mottenfraß"), ("undergrowth", "Unterholz"), ("beehive", "Bienenwabe"), ("harvest", "Ernte"), ("honeydew", "Honigtau"), ("patina", "Patina"),
        ("pine", "Kiefernzweig"), ("rutile", "Rutil"), ("sea_salt", "Meersalz"), ("serpents", "Schlangen"), ("spring_flowers", "Frühlingsblumen"), ("volcanic", "Vulkan"),
        ("cloisonne", "Zellenschmelz"), ("cornflower", "Kornblume"), ("talik", "Eisgrund"), ("cave_aurora", "Höhlenlicht"), ("colonnade", "Säulengang"),
        ("rattlesnake", "Klapperschlange"), ("void", "Leere"), ("waves", "Wellen"), ("winter_sea", "Wintermeer"),
    ];

    /// <summary>Grundkennung, Zahl ihrer Zustände, Anfang ihrer Sorten und was es außer den neun Farben noch gibt.</summary>
    private readonly record struct Family(ushort Base, int States, ushort Start, (string Key, string Name)[] More)
    {
        public int Styles => Hues - 1 + More.Length;
    }

    /// <summary>Die Anfänge sind vergeben und ändern sich nie.</summary>
    private static readonly Family[] Families =
    [
        new(BlockIds.Vessel, 1, First, Paintings),
        new(Decor.FlowerPot, 1, First + 64, PotGlazes),
        new(Decor.FlowerBowl, 1, First + 96, BowlGlazes),
        new(BlockIds.OilLamp, 1, First + 128, []),
        new(Lamps.OilWall, Lamps.OilHung - Lamps.OilWall + 1, First + 144, []),
    ];

    private static readonly (ushort Base, byte Style)[] Table = BuildTable();

    private static (ushort Base, byte Style)[] BuildTable()
    {
        var table = new (ushort, byte)[End - First];
        foreach (var f in Families)
            for (int style = 1; style <= f.Styles; style++)
                for (int s = 0; s < f.States; s++)
                {
                    ref var cell = ref table[f.Start - First + (style - 1) * f.States + s];
                    if (cell != default) throw new InvalidOperationException($"Keramiksorten ab {f.Start} überschneiden sich");
                    cell = ((ushort)(f.Base + s), (byte)style);
                }
        return table;
    }

    // ---------------- Fragen an eine Kennung ----------------

    /// <summary>Sorte einer Blockkennung: 0 wie bisher (und alles andere), 1–9 eine Farbe (<see cref="ClayHue"/>), ab <see cref="Hues"/> Glasur oder Muster.</summary>
    public static int Of(ushort id) => Content.KilnIds.IsWare(id) ? Content.KilnIds.WareHue(id) : (id = Content.SnuffedLamps.Lit(id)) >= First && id < End ? Table[id - First].Style : 0;

    /// <summary>Derselbe Block in der bisherigen Farbe; andere Kennungen bleiben.</summary>
    public static ushort Base(ushort id) => Content.KilnIds.IsWare(id) ? Content.KilnIds.Ware(Content.KilnIds.WareOf(id)) : Of(id) > 0 ? Table[Content.SnuffedLamps.Lit(id) - First].Base : Content.SnuffedLamps.Lit(id);

    /// <summary>Der Block in dieser Sorte; was zu keiner Familie gehört (und Sorte 0), bleibt.</summary>
    public static ushort In(ushort id, int style)
    {
        id = Base(id);
        if (Content.KilnIds.IsWare(id)) return style is > 0 and < Hues ? Content.KilnIds.Ware(Content.KilnIds.WareOf(id), style) : id; // Paket Kiln: eigener Bereich
        if (style > 0)
            foreach (var f in Families)
                if (id >= f.Base && id < f.Base + f.States && style <= f.Styles) return (ushort)(f.Start + (style - 1) * f.States + id - f.Base);
        return id;
    }

    /// <summary>Das Ergebnis einer Regel in der Sorte von <paramref name="source"/>.</summary>
    public static ushort Like(ushort source, ushort result) => Of(source) is var style and > 0 ? In(result, style) : result;

    /// <summary>Alle Sorten zu einer Kennung, die bisherige zuerst; leer, wenn sie zu keiner Familie gehört.</summary>
    public static IEnumerable<ushort> Kin(ushort id)
    {
        id = Base(id);
        if (Content.KilnIds.IsWare(id)) return Enumerable.Range(0, Hues).Select(s => In(id, s));
        foreach (var f in Families)
            if (id >= f.Base && id < f.Base + f.States) return Enumerable.Range(0, f.Styles + 1).Select(s => In(id, s));
        return [];
    }

    /// <summary>Trägt der Block eine Glasur oder ein Muster? Die macht niemand selbst, sie kommen vom Händler und aus Ruinen.</summary>
    public static bool IsGlazed(ushort id) => Of(id) >= Hues;

    /// <summary>Alle Glasuren oder Muster zu einer Grundkennung.</summary>
    public static IEnumerable<ushort> Glazed(ushort id) => Kin(id).Skip(Hues);

    /// <summary>Was in einer Ruine oder einem Händlerlager statt der gewöhnlichen Töpferware steht: manchmal eine andere Farbe, manchmal ein bemaltes oder glasiertes Stück.</summary>
    public static ushort Found(ushort id, double pick)
    {
        if (id is not (BlockIds.Vessel or Decor.FlowerPot or Decor.FlowerBowl)) return id;
        const double Usual = 0.4, Colored = 0.7;
        ushort[] all = [.. Kin(id)];
        return pick < Usual ? id : pick < Colored ? all[1 + (int)((pick - Usual) / (Colored - Usual) * (Hues - 1))] : all[Hues + (int)((pick - Colored) / (1 - Colored) * (all.Length - Hues))];
    }

    // ---------------- Farbe eines Stapels ----------------

    private static readonly Lazy<bool[]> Carrying = new(() =>
        [.. Enumerable.Range(0, ushort.MaxValue + 1).Select(i => (ushort)i).Select(id => !BlockRegistry.Exists(id) && ItemRegistry.Exists(id) && Models.ShowsClay(id))]);

    /// <summary>Trägt dieser Gegenstand seine Tonfarbe in <see cref="ItemStack.Hue"/>?</summary>
    public static bool Carries(ushort id) => Carrying.Value[id];

    /// <summary>Die Tonfarbe, die man sieht; Glasiertes und alles ohne Ton hat keine.</summary>
    public static ClayHue HueOf(ItemStack s) => Content.Cookware.Of(s) is { } pot ? pot.Mark : Carries(s.Id) ? s.Hue < Hues ? (ClayHue)s.Hue : ClayHue.Plain : Of(s.Id) is var style && style < Hues ? (ClayHue)style : ClayHue.Plain;

    /// <summary>Derselbe Stapel in dieser Farbe; was keine Farbe hat, bleibt.</summary>
    public static ItemStack With(ItemStack s, ClayHue hue) => s.IsEmpty ? s : Content.Cookware.IsMark(hue) ? Content.Cookware.In(s, hue) : Carries(s.Id) ? s with { Hue = (byte)hue } : In(s.Id, (int)hue) is var id && id != s.Id ? s with { Id = id, Hue = 0 } : s;

    /// <summary>Was aus einem Gefäß wird (gefüllt, geleert, umgefüllt), behält dessen Farbe.</summary>
    public static ItemStack Like(ItemStack source, ItemStack result) => HueOf(source) is var hue and not ClayHue.Plain ? With(result, hue) : result;

    /// <summary>Was im Raster entsteht: Aus einem farbigen Gefäß bleibt es ein farbiges, aus rotem Ton oder Feuerton wird rohe Ware dieses Tons.</summary>
    public static ItemStack Crafted(ItemStack output, ReadOnlySpan<ItemStack> grid)
    {
        if (output.IsEmpty || !Carries(output.Id) && !Kin(output.Id).Any()) return output;
        foreach (var part in grid)
        {
            if (part.IsEmpty) continue;
            if (HueOf(part) is var hue and not ClayHue.Plain) return With(output, hue);
            if (Models.IsRawClay(output.Id) && part.Id is ItemIds.RedClayBall or ItemIds.FireClay) return With(output, part.Id == ItemIds.FireClay ? ClayHue.Fire : ClayHue.Earth);
        }
        return output;
    }

    /// <summary>Welche Farbe frisch geformter Ton hat: Der Ton steht schon in der Rohware.</summary>
    public static ItemStack Formed(ItemStack made, WorkKind kind) => !Carries(made.Id) ? made : kind switch
    {
        WorkKind.RedClay => With(made, ClayHue.Earth),
        WorkKind.FireClay => With(made, ClayHue.Fire),
        _ => made,
    };

    /// <summary>Farbe im Bienenkorbofen bei 0 bis 3 offenen Klappen, je nach Ton der Rohware (wie die Dachziegel).</summary>
    private static readonly ClayHue[] FromRed = [ClayHue.Tan, ClayHue.Orange, ClayHue.Red, ClayHue.Brown], FromBlue = [ClayHue.Cream, ClayHue.Gray, ClayHue.Black, ClayHue.Black];

    public static ClayHue InBeehive(bool red, int openHatches) => (red ? FromRed : FromBlue)[System.Math.Clamp(openHatches, 0, 3)];

    /// <summary>Name der Farbe für Texte.</summary>
    public static string NameOf(ClayHue hue) => Colors[(int)hue].Name;

    /// <summary>
    /// Was aus dem rohen Stapel im Feuer wird, leer = nichts. In der Brenngrube (<paramref name="openHatches"/> −1) behält die Ware die Farbe ihres Tons, im
    /// Bienenkorbofen entscheiden Ton und offene Klappen; Feuerton bleibt immer hell.
    /// </summary>
    public static ItemStack Fired(ItemStack raw, int openHatches = -1)
    {
        ushort fired = raw.IsEmpty ? (ushort)0 : openHatches < 0 ? FireRules.Fired(raw.Id) : BeehiveKiln.Fired(raw.Id, openHatches);
        if (fired == 0) return ItemStack.Empty;
        var made = new ItemStack(fired, raw.Count);
        if (!Carries(raw.Id)) return made;
        var hue = HueOf(raw);
        if (openHatches >= 0) hue = hue is ClayHue.Plain or ClayHue.Earth ? InBeehive(hue == ClayHue.Earth, openHatches) : hue;
        return With(made, hue);
    }

    /// <summary>Name mit Farbe, etwa „Kochtopf (schwarz)“ oder „Ungebrannte Schüssel (roter Ton)“; steht schon etwas in Klammern, kommt die Farbe dahinter.</summary>
    public static string Named(ItemStack s, string name)
    {
        if (!Carries(s.Id) || HueOf(s) is var hue && (hue == ClayHue.Plain || Content.Cookware.IsMark(hue))) return name; // Metalltöpfe nennt schon Cooking.DescribeMeal
        string color = Models.IsRawClay(s.Id) ? hue == ClayHue.Fire ? "Feuerton" : "roter Ton" : Colors[(int)hue].Name;
        return name.EndsWith(')') ? $"{name[..^1]}, {color})" : $"{name} ({color})";
    }

    // ---------------- Blöcke ----------------

    /// <summary>Hängt an <paramref name="all"/> die Sorten an (mit Lücken).</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        if (all.Length != First) throw new InvalidOperationException($"Farbige Keramik soll bei {First} beginnen, nicht bei {all.Length}");
        var more = Enumerable.Repeat(gap, End - First).ToArray();
        foreach (var f in Families)
            for (int style = 1; style <= f.Styles; style++)
                for (int s = 0; s < f.States; s++)
                {
                    var plain = all[f.Base + s];
                    ushort id = (ushort)(f.Start + (style - 1) * f.States + s);
                    var (key, name) = style < Hues ? (Colors[style].Key, $"{plain.Name} ({Colors[style].Name})") : (f.More[style - Hues].Key, $"{plain.Name} „{f.More[style - Hues].Name}“");
                    more[id - First] = plain with
                    {
                        Id = id,
                        Key = $"{plain.Key}_{key}",
                        Name = name,
                        Drop = In(plain.Drop, style),
                        TileTop = WareTiles.Clay(plain.TileTop, style),
                        TileSide = WareTiles.Clay(plain.TileSide, style),
                        TileBottom = WareTiles.Clay(plain.TileBottom, style),
                    };
                }
        return [.. all, .. more];
    }
}
