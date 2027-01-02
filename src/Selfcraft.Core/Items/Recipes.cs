using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Ein Rezept zum Herstellen im 3×3-Raster. Jede Zutat liegt in einem eigenen Feld, und jedes Herstellen verbraucht ein Stück
/// aus jedem belegten Feld. Braucht es ein Werkzeug (<paramref name="Tool"/>, wie in Vintage Story das Beil zum Feuerholz),
/// liegt es in einem weiteren Feld und nutzt sich je Herstellen einmal ab; braucht es mehrere (<see cref="More"/>), jedes in seinem Feld.
/// Ohne <see cref="Shape"/> ist die Anordnung egal; mit Form (wie die Rezepte in Vintage Story) muss sie stimmen, darf aber
/// im Raster verschoben liegen.
/// </summary>
public sealed record Recipe(int Id, ItemStack Output, ushort[] Inputs, ToolKind Tool = ToolKind.None)
{
    /// <summary>
    /// Form: Zeilen mit „/“ getrennt, „#“ ist eine Zutat (der Reihe nach aus <see cref="Inputs"/>), „T“ das Werkzeug, „_“ leer.
    /// Etwa „#/#“ für Kopf über Stock. Null: Anordnung egal.
    /// </summary>
    public string? Shape { get; init; }

    /// <summary>
    /// Weitere Werkzeuge neben <see cref="Tool"/> (Vintage Story: Hammer und Meißel, bei Mechanikteilen auch die Säge). In der Form steht für jedes
    /// ein „T“, der Reihe nach: erst <see cref="Tool"/>, dann diese.
    /// </summary>
    public ToolKind[] More { get; init; } = [];

    /// <summary>Alle Werkzeuge, die mit im Raster liegen; jedes nutzt sich je Herstellen einmal ab.</summary>
    public ToolKind[] Tools => _tools ??= Tool == ToolKind.None ? [] : [Tool, .. More];
    private ToolKind[]? _tools;

    /// <summary>Stückzahl je Zutat (Vintage Story „quantity“, etwa 2 Trockengras in einem Feld). Null: je eines.</summary>
    public int[]? Amounts { get; init; }

    /// <summary>Ist jede Zutat genau so gemeint? Sonst stehen etwa Eichenbretter für jedes Holz (<see cref="Recipes.IsGroup"/>).</summary>
    public bool Exact { get; init; }

    /// <summary>Zählt bei „Ton“ nur der blaue Ton? Beim Lehmputz gibt der rote eine andere Farbe (Vintage Story).</summary>
    public bool BlueClayOnly { get; init; }

    /// <summary>Ist mit dem Eichenbrett nur das eichene gemeint? Für Stücke, die es je Holz gibt, die aber jeden Nagel nehmen.</summary>
    public bool OneWood { get; init; }

    /// <summary>Ist diese Zutat genau so gemeint, ohne Auswahl?</summary>
    public bool Strict(ushort want) => Exact || BlueClayOnly && want == Recipes.AnyClay || OneWood && want == Recipes.AnyBoard;

    /// <summary>
    /// Unterscheidet sich dieses Rezept von anderen nur in den Mengen (ein Fett reicht für bis zu vier Häute)? Dann steht das mit der größten Menge
    /// vorn, sie gewinnt, wenn genug da ist.
    /// </summary>
    public bool ByAmount { get; init; }

    /// <summary>Gilt die Form nur so, nicht auch gespiegelt (etwa wo erst die Lage der Werkzeuge das Ergebnis bestimmt)?</summary>
    public bool Unmirrored { get; init; }

    /// <summary>Passt der Gegenstand als Zutat <paramref name="i"/>?</summary>
    public bool Takes(int i, ushort have) => Strict(Inputs[i]) ? Inputs[i] == have : Recipes.Accepts(Inputs[i], have);

    /// <summary>Wie viele Stück der Zutat <paramref name="i"/> in ihrem Feld liegen müssen.</summary>
    public int Amount(int i) => Amounts is { } a ? a[i] : 1;

    /// <summary>Feld im Raster (oben links angeordnet) für jede Zutat, danach die Werkzeuge.</summary>
    public int[] Cells => _cells ??= MakeCells();
    private int[]? _cells;

    /// <summary>Rasterfeld der Zutat <paramref name="i"/> (zum Anzeigen und Einlegen).</summary>
    public int SlotOf(int i) => Cells[i];

    /// <summary>Rasterfeld des ersten Werkzeugs, −1 ohne Werkzeug.</summary>
    public int ToolCell => Tool == ToolKind.None ? -1 : Cells[Inputs.Length];

    /// <summary>Rasterfeld des Werkzeugs <paramref name="k"/> aus <see cref="Tools"/>.</summary>
    public int ToolCellOf(int k) => Cells[Inputs.Length + k];

    private int[] MakeCells()
    {
        int n = Inputs.Length + Tools.Length;
        if (Shape is null)
        {
            if (Amounts is not null || Inputs.Any(i => Recipes.IsGroup(i) && i is not (ItemIds.Antler or BlockIds.OilLamp or Recipes.AnyLog or Recipes.AnyGear or Recipes.AnyPlanks or Recipes.AnyBoard or Recipes.AnyClay or Recipes.AnyNails or Recipes.AnyBerry or MeadowItems.AnyWoundHerb or MeadowItems.AnySeasoning) && !Ores.IsSharedChunk(i)))
                throw new InvalidOperationException($"Rezept {Id}: Mengen und Erdsorten nur mit Form");
            return Enumerable.Range(0, n).ToArray();
        }
        var ingredients = new List<int>();
        var tools = new List<int>();
        var rows = Shape.Split('/');
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
            {
                if (rows[r][c] == '#') ingredients.Add(r * 3 + c);
                else if (rows[r][c] == 'T') tools.Add(r * 3 + c);
            }
        if (ingredients.Count != Inputs.Length || tools.Count != Tools.Length || rows.Length > 3 || rows.Any(x => x.Length > 3)
            || Amounts is { } a && a.Length != Inputs.Length)
            throw new InvalidOperationException($"Rezept {Id}: Form „{Shape}“ passt nicht zu den Zutaten");
        ingredients.AddRange(tools);
        return ingredients.ToArray();
    }

    /// <summary>Zutaten zusammengefasst, etwa „2 × Feuerstein, Stock, Schnur“.</summary>
    public string InputText => string.Join(", ", Inputs.Select((id, i) => (id, n: Amount(i))).GroupBy(x => x.id)
        .Select(g => (g.Sum(x => x.n) is var n && n > 1 ? $"{n} × " : "") + (Strict(g.Key) ? ItemRegistry.Get(g.Key).Name : Recipes.IngredientName(g.Key))))
        + (Tools.Length == 0 ? "" : Tools.Length == 1 ? $", {Recipes.ToolName(Tool)} (nutzt sich ab)" : $", {string.Join(", ", Tools.Select(Recipes.ToolName))} (nutzen sich ab)");
}

public static class Recipes
{
    public const int GridSize = 9;

    private static readonly Recipe[] All_ = WoodRecipes.With(
    [
        .. StoneAge(),
        // 16 (Knochenmehl) mahlt nur noch die Mühle (Mechanics)
        new(17, new ItemStack(ItemIds.Fertilizer, 2), [ItemIds.Manure, ItemIds.BoneMeal, ItemIds.WoodAsh, ItemIds.Rot]),
        .. MetalAge(),
        .. Industry(),
        new(68, new ItemStack(BlockIds.DryStoneWall, 1), [ItemIds.StoneChunk, ItemIds.StoneChunk, ItemIds.StoneChunk, ItemIds.StoneChunk]) { Shape = "##/##", Amounts = [2, 2, 2, 2] }, // Vintage Story: 8 Steine
        .. Plates(),
        .. Furnaces(),
        .. ShieldRecipes(),
        .. LadderRecipes(),
        .. SleepRecipes(),
        .. BigGateRecipes.All(), // große Holztore (Recipes.BigGates.cs)
        .. LampRecipes(),
        .. LanternItems.Recipes(), // Laternen aus allen Metallen: Rezeptnummern 43024–43125, kleine 43130–43233
        .. Gratings.Recipes(), // Schamotteroste: Rezeptnummern 43126–43128
        .. HolderRecipes(),
        .. StoveRecipes(),
        .. ArmorRecipes(),
        .. ElectricItems.Recipes(), // Strom: Rezeptnummern 1200–1229
        .. GateItems.Recipes(), // Falltüren und Tore: Rezeptnummern 1230–1239
        .. FenceItems.Recipes(), // Zäune und Zauntore: Rezeptnummern 3930–3999
        .. GlazingItems.Recipes(), // Glas und Gold: Rezeptnummern 1300–1339
        .. ChipsItems.Recipes(), // Chips und Sonne: Rezeptnummern 1340–1379
        .. ControlsItems.Recipes(), // Steuerungen: Rezeptnummern 1380–1419
        .. EstateItems.Recipes(), // Hof von allein: Rezeptnummern 1420–1459
        .. CellsItems.Recipes(), // Denkendes Lager: Rezeptnummern 1460–1499
        .. OutfitItems.Recipes(), // Ausrüstung: Rezeptnummern 1500–1539
        .. BoatItems.Recipes(), // Boote: Rezeptnummern 1540–1579
        .. AnglingItems.Recipes(), // Angeln: Rezeptnummern 1580–1619
        .. FishItems.Recipes(), // Fische: Rezeptnummern 1620–1659
        .. HarborItems.Recipes(), // Hafen: Rezeptnummern 1660–1699
        .. WorksItems.Recipes(), // Fabrikbau: Rezeptnummern 1700–1739
        .. ProspectItems.Recipes(), // Erzsuche: Rezeptnummern 1740–1779
        .. DraftItems.Recipes(), // Zugtier: Rezeptnummern 1780–1819
        .. LarderItems.Recipes(), // Vorrat: Rezeptnummern 1820–1859
        .. ShapeItems.Recipes(), // Treppen und Halbblöcke: Rezeptnummern 2000–2199, Schornsteine 2900–3027
        .. RoofingItems.Recipes(), // Dächer: Rezeptnummern 2200–2249
        .. BuildItems.Recipes(), // Baublöcke: Rezeptnummern 36300–36999
        .. MoreBlocks.Recipes(), // Weitere Baustoffe aus Stein, Erde und Holz: Rezeptnummern 40000–40999
        .. NatureItems.Recipes(), // Natur: Rezeptnummern 42000–42999
        .. Content.Wardrobe.Recipes(), // Garderobe: Rezeptnummern 44000–44999
        .. OverlayItems.Recipes(), // Auflagen auf Blockflächen: Rezeptnummern 45000–45499
        .. MeadowItems.Recipes(), // Wiese: Rezeptnummern 47000–47499
        .. MetalItems.Recipes(), // Metall: Rezeptnummern 51000–51999
        .. Content.MasonryPack.GraveRecipes(), // Grabsteine und Friedhofszaun: Rezeptnummern 53700–53799
        .. Content.LateItems.Recipes(), // Zweite Ausführungen: Rezeptnummern 54600–54799
        .. Content.VariantItems.Recipes(), // Ausführungen: Rezeptnummern 55500–55699
        .. MasonryItems.Recipes(), // Baustoffe: Rezeptnummern 2250–2299
        .. DyeItems.Recipes(), // Farben: Rezeptnummern 2300–2349
        .. DecorItems.Recipes(), // Schmuck: Rezeptnummern 2350–2399
        .. FurnitureItems.Recipes(), // Möbel: Rezeptnummern 2400–2449
        .. ShelfItems.Recipes(), // Ablagen: Rezeptnummern 2450–2499
        .. RollingItems.Recipes(), // Walzwerk: Rezeptnummern 2500–2549
        .. SteamItems.Recipes(), // Dampf: Rezeptnummern 2550–2599
        .. RailItems.Recipes(), // Lorenbahn: Rezeptnummern 2600–2649
        .. Rocks.Recipes(), // Gestein: Rezeptnummern 2650–2699
        // Erze: Rezeptnummern 2700–2749, vergeben an die Klumpen (GroundWork)
        .. StainlessItems.Recipes(), // Edelstahl: Rezeptnummern 2750–2799
        .. IceItems.Recipes(), // Kühlen ohne Strom: Rezeptnummern 2800–2849
        .. EarthItems.Recipes(), // Bauen mit Erde: Rezeptnummern 3360–3399
        .. GunItems.Recipes(), // Fernwaffen: Rezeptnummern 3100–3199
        .. MachiningItems.Recipes(), // Werkzeugmaschinen: Rezeptnummern 3200–3249
        .. HiveItems.Recipes(), // Bienenstöcke: Rezeptnummern 3280–3319
        .. ApiaryItems.Recipes(), // Imkerei: Rezeptnummern 3320–3359
        .. BagItems.Recipes(), // Taschen und Rucksäcke: Rezeptnummern 3400–3449
        .. Boards.Recipes(), // Bretter und Handsägen: Rezeptnummern 3600–3651
        .. ReedBaskets.Recipes(), // Standkorb: 3652 und 3653
        .. StuffItems.Recipes(), // Stoffe aus der Natur: Rezeptnummern 3750–3799
        .. SpawnItems.Recipes(), // Pilzzucht: Rezeptnummern 3900–3929
        .. Healing.Recipes(), // Heilmittel: Rezeptnummern 1100–1199 (Kräuter 1100–1119, Verbände 1120–1149, Tinkturen 1150–1169)
        .. ContentPacks.Recipes(), // Inhaltspakete: 10000–13799, je Paket 200 (docs/BEREICHE.md)
        .. Content.Riding.Curbs.Recipes(), // Kandare: Rezeptnummern 54000–54099
        .. FieldItems.Recipes(), // Feldmaschinen: Rezeptnummern 54300–54399
        .. MonsterLoot.Recipes(), // Beute der Monster: Rezeptnummern 54500–54599
    ]);

    /// <summary>Ein Rohfell ist eine kleine Haut: Fürs Polster braucht es so viel mal so viele wie Leinen.</summary>
    public const int PeltsPerLinen = 2;

    /// <summary>
    /// Rüstungs-Baukasten: die Teile, das Nähzeug und der Rüstungsständer. Ein Teil hat die Rezeptnummer 800 + sein Platz ab
    /// <see cref="ItemIds.ArmorPart0"/> (800–879), dahinter 880–882; die Teile ab <see cref="ItemIds.ArmorPart1"/> haben 900 + ihren
    /// Platz (900–1002). Die Lederteile haben 1010 + ihre Stelle (1010–1017).
    /// Ein ganzer Satz kostet so viel wie in Vintage Story (<c>recipes/grid/armor</c>, Entscheidung des Nutzers vom 25.12.2026): Polster
    /// 19 Leinen, Kette 20 Bund Ringe und 22 Leder, Platte 16 Bleche und 2 Leder, Schuppen 12 Barren und 2 Leder, Lamellen 19 Barren und
    /// 9 Felle, Brigantine 13 Bleche und 30 Leder, Leder 40. Dort sind es drei Teile, hier acht: Der Körper ist auf Brust, Schultern und
    /// Arme verteilt, die Beine auf Schenkel, Knie und Waden. Die Kette unter Platte und Schuppen steckt dort im Rezept, hier trägt man
    /// sie als eigene Schicht. Lage im Raster: Polster, Platte und Leder im einen Feld, zwei Felder Flachszwirn für Bänder und Riemen;
    /// die anderen Bauarten in derselben Lage mit eigenem Inhalt; Kettenteile je Feld ein Bund, ein Feld Leder. Visier: ein Blech über
    /// Zwirn. Helmzier: zwei Leinen, Rohfell oder Knochen über zwei Feldern Zwirn.
    /// </summary>
    private static IEnumerable<Recipe> ArmorRecipes()
    {
        var spots = ArmorSpots();

        // die anderen äußeren Bauarten aus Metall
        foreach (var s in spots)
        foreach (var m in ArmorParts.Metals_)
            foreach (var r in OuterRecipes(s, m, part => 900 + part - ItemIds.ArmorPart1)) yield return r;

        // Visier: ein Blech über Zwirn
        foreach (var m in ArmorParts.Metals_) yield return VisorRecipe(m, part => 900 + part - ItemIds.ArmorPart1);
        // Helmzier: zwei Stück des Werkstoffs oben, darunter zweimal Zwirn (die Kleidung aus Leinen und Fell ist ohne Form, darum diese Lage)
        foreach (var (stuff, material) in new[] { (ArmorStuff.Linen, ItemIds.Linen), (ArmorStuff.Fur, ItemIds.Hide), (ArmorStuff.Bone, ItemIds.Bone) })
        {
            ushort crest = ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, stuff);
            yield return new(900 + crest - ItemIds.ArmorPart1, new ItemStack(crest, 1), [material, ItemIds.Cordage, ItemIds.Cordage]) { Shape = "_#/##", Amounts = [2, 1, 1] };
        }

        foreach (var s in spots)
        foreach (var form in new[] { ArmorForm.Padding, ArmorForm.Chain, ArmorForm.Plate })
        foreach (var stuff in Enum.GetValues<ArmorStuff>())
        {
            if (stuff == ArmorStuff.BismuthBronze || stuff >= ArmorStuff.BlackBronze || !ArmorParts.Exists(s.Spot, form, stuff)) continue; // Wismutbronze nummeriert das Paket Erze, die späteren ihre Gruppe
            ushort part = ArmorParts.Id(s.Spot, form, stuff);
            int no = 800 + part - ItemIds.ArmorPart0;
            yield return form switch
            {
                ArmorForm.Chain => ChainRecipe(no, s, ArmorParts.MetalOf(stuff)!.Value),
                ArmorForm.Plate => PlateRecipe(no, s, ArmorParts.MetalOf(stuff)!.Value),
                _ => Laid(no, part, s.Tied, ('M', stuff == ArmorStuff.Fur ? ItemIds.Hide : ItemIds.Linen, stuff == ArmorStuff.Fur ? PeltsPerLinen * s.Cloth : s.Cloth), ('z', ItemIds.Cordage, 1)),
            };
        }

        // Lederteile (Rezeptnummer 1010 + Stelle)
        foreach (var s in spots)
            yield return Laid(1010 + (int)s.Spot, ArmorParts.Id(s.Spot, ArmorForm.Leather, ArmorStuff.Leather), s.Tied,
                ('M', ItemIds.Leather, Tanning.LeatherFor(s.Spot)), ('z', ItemIds.Cordage, 1));

        // Nähzeug: eine Nadel aus Knochen, dazu vier Zwirn. 881 bleibt frei: Mit einem Splitter Feuerstein näht man nicht
        yield return new(880, new ItemStack(ItemIds.SewingKit, 1), [ItemIds.Cordage, ItemIds.Cordage, ItemIds.Stick, ItemIds.Cordage, ItemIds.Cordage]) { Shape = "###/##_" };
        // Rüstungsständer wie in Vintage Story: zwei Bündel Trockengras (Kopf und Leib) und fünf Bretter
        ushort straw = ItemIds.DryGrass;
        yield return new(882, new ItemStack(BlockIds.ArmorStand, 1), [straw, AnyBoard, straw, AnyBoard, AnyBoard, AnyBoard, AnyBoard])
            { Shape = "_#_/###/###", Amounts = [8, 1, 8, 1, 1, 1, 1] };
    }

    /// <summary>
    /// Die Lage je Stelle: M und z wie die drei Felder der Stelle; Mail: r ein Bund Ringe, L das Leder. Mengen: Stoff fürs Polster, Bleche der Platte,
    /// Leder der Kette, Plättchen der Schuppen und der Lamellen, Felle der Lamellen, Bleche und Leder der Brigantine.
    /// </summary>
    private static (ArmorSpot Spot, string Tied, string Mail, int Cloth, int Plates, int MailLeather, int Scales, int Lamellae, int Pelts, int Sheets, int Lining)[] ArmorSpots() =>
        [
            (ArmorSpot.Helm, "_M_/z_z", "_r_/r_r", 3, 3, 0, 8, 12, 1, 2, 8),
            (ArmorSpot.Chest, "z_z/_M_", "rLr/rrr", 8, 5, 8, 12, 20, 1, 4, 8),
            (ArmorSpot.Shoulders, "zMz", "rLr", 1, 1, 2, 4, 8, 1, 1, 2),
            (ArmorSpot.UpperArms, "M/z/z", "r/L/r", 1, 1, 2, 4, 8, 1, 1, 2),
            (ArmorSpot.Forearms, "z__/_M_/__z", "Lr/r_", 1, 1, 2, 4, 8, 1, 1, 2),
            (ArmorSpot.Thighs, "Mz/z_", "rLr/_r_", 3, 2, 4, 8, 12, 2, 2, 4),
            (ArmorSpot.Knees, "z_/_M/z_", "L/r", 1, 1, 2, 4, 4, 1, 1, 2),
            (ArmorSpot.Shins, "M_/z_/_z", "r_/Lr", 1, 2, 2, 4, 4, 1, 1, 2),
        ];

    /// <summary>
    /// Geschneidertes Polster (Vintage Story: tailoredgambeson): das Polster aus Leinen in beliebiger Farbe, statt des einen Zwirns liegt Nähzeug darin. Rosa Leinen gehört
    /// nicht zu „Leinen (jede Farbe)“ und hat darum eigene Rezepte.
    /// </summary>
    internal static IEnumerable<Recipe> TailoredRecipes(int first)
    {
        foreach (var s in ArmorSpots())
        {
            ushort part = ArmorParts.Id(s.Spot, ArmorForm.Padding, ArmorStuff.Tailored);
            int kit = s.Tied.IndexOf('z');
            string lay = s.Tied[..kit] + 'k' + s.Tied[(kit + 1)..];
            Recipe From(int no, ushort linen) => Laid(no, part, lay, ('M', linen, s.Cloth), ('k', ItemIds.SewingKit, 1), ('z', ItemIds.Cordage, 1));
            yield return From(first + (int)s.Spot, AnyLinen);
            var pink = From(first + 10 + (int)s.Spot, Content.GlazeIds.PinkLinen);
            yield return pink with { Output = pink.Output with { Hue = 1 + (int)Content.Wardrobe.Pink } };
        }
    }

    // jeder Buchstabe der Lage ist ein Feld mit seiner Zutat
    private static Recipe Laid(int no, ushort part, string lay, params (char Mark, ushort Item, int Count)[] goods)
    {
        var cells = lay.Where(char.IsLetter).Select(c => goods.Single(g => g.Mark == c)).ToArray();
        return new(no, new ItemStack(part, 1), [.. cells.Select(c => c.Item)])
        {
            Shape = string.Concat(lay.Select(c => char.IsLetter(c) ? '#' : c)),
            Amounts = cells.All(c => c.Count == 1) ? null : [.. cells.Select(c => c.Count)],
        };
    }

    /// <summary>Schuppen, Lamellen und Brigantine einer Stelle aus einem Metall; <paramref name="no"/> gibt je Teil die Rezeptnummer.</summary>
    private static IEnumerable<Recipe> OuterRecipes(
        (ArmorSpot Spot, string Tied, string Mail, int Cloth, int Plates, int MailLeather, int Scales, int Lamellae, int Pelts, int Sheets, int Lining) s, Metal m, Func<ushort, int> no)
    {
        ushort platelets = ArmorParts.Platelets(m);
        Recipe Outer(ArmorForm form, (ushort Item, int Count) one, (ushort Item, int Count) two, string? lay = null)
        {
            ushort part = ArmorParts.Id(s.Spot, form, ArmorParts.StuffOf(m));
            return Laid(no(part), part, lay ?? s.Tied, ('M', one.Item, one.Count), ('z', two.Item, two.Count));
        }
        bool Made(ArmorForm form) => ArmorParts.Exists(s.Spot, form, ArmorParts.StuffOf(m)); // Lamellen gibt es nicht aus Meteoreisen
        // Schuppen: am Helm auf Leder genietet, sonst auf Leinen genäht
        yield return Outer(ArmorForm.Scale, s.Spot == ArmorSpot.Helm ? (ItemIds.Leather, 2) : (ItemIds.Linen, 1), (platelets, s.Scales / 2));
        // mit Riemen aus Rohhaut geschnürt; die Plättchen des Brustpanzers brauchen vier Felder, in zweien wären es mehr als ein Stapel
        string laced = s.Spot == ArmorSpot.Chest ? "z_z/zMz" : s.Tied;
        if (Made(ArmorForm.Lamellar)) yield return Outer(ArmorForm.Lamellar, (ItemIds.Hide, s.Pelts), (platelets, s.Lamellae / laced.Count(c => c == 'z')), laced);
        yield return Outer(ArmorForm.Brigandine, (Forging.Plate(m), s.Sheets), (ItemIds.Leather, s.Lining / 2)); // Bleche zwischen zwei Lagen Leder
    }

    private static Recipe VisorRecipe(Metal m, Func<ushort, int> no)
    {
        ushort visor = ArmorParts.Id(ArmorSpot.Visor, ArmorForm.Visor, ArmorParts.StuffOf(m));
        return new(no(visor), new ItemStack(visor, 1), [Forging.Plate(m), ItemIds.Cordage]) { Shape = "#/#" };
    }

    private static Recipe ChainRecipe(int no, (ArmorSpot Spot, string Tied, string Mail, int Cloth, int Plates, int MailLeather, int Scales, int Lamellae, int Pelts, int Sheets, int Lining) s, Metal m) =>
        Laid(no, ArmorParts.Id(s.Spot, ArmorForm.Chain, ArmorParts.StuffOf(m)), s.Mail, ('r', ArmorParts.ChainRings(m), 1), ('L', ItemIds.Leather, s.MailLeather));

    // der Plattenhelm hat innen ein Lederfutter und nur einen Kinnriemen
    private static Recipe PlateRecipe(int no, (ArmorSpot Spot, string Tied, string Mail, int Cloth, int Plates, int MailLeather, int Scales, int Lamellae, int Pelts, int Sheets, int Lining) s, Metal m) =>
        Laid(no, ArmorParts.Id(s.Spot, ArmorForm.Plate, ArmorParts.StuffOf(m)), s.Spot == ArmorSpot.Helm ? "_M_/L_z" : s.Tied, ('M', Forging.Plate(m), s.Plates),
            ('z', ItemIds.Cordage, 1), ('L', ItemIds.Leather, 2));

    /// <summary>Die Rezepte der Rüstung aus Wismutbronze, fortlaufend ab <paramref name="first"/> (das Paket Erze meldet sie an).</summary>
    internal static IEnumerable<Recipe> BismuthArmorRecipes(int first)
    {
        const Metal m = Metal.BismuthBronze;
        foreach (var s in ArmorSpots())
        {
            yield return ChainRecipe(first++, s, m);
            yield return PlateRecipe(first++, s, m);
            foreach (var r in OuterRecipes(s, m, _ => first++)) yield return r;
        }
        yield return VisorRecipe(m, _ => first++);
    }

    /// <summary>
    /// Die Rezepte aller Rüstungsteile aus einem Metall der Gruppe Metall (<see cref="MetalItems"/>), Nummer = <paramref name="first"/> + Platz des Teils in seinem
    /// Block. Mengen wie bei den übrigen Metallen.
    /// </summary>
    internal static IEnumerable<Recipe> MetalArmorRecipes(int first, Metal m)
    {
        int No(ushort part) => first + part - MetalItems.ArmorOf(m);
        var stuff = ArmorParts.StuffOf(m);
        foreach (var s in ArmorSpots())
        {
            yield return ChainRecipe(No(ArmorParts.Id(s.Spot, ArmorForm.Chain, stuff)), s, m);
            yield return PlateRecipe(No(ArmorParts.Id(s.Spot, ArmorForm.Plate, stuff)), s, m);
            if (!ArmorParts.PlateletMetals.Contains(m)) continue;
            foreach (var r in OuterRecipes(s, m, No)) yield return r;
        }
        yield return VisorRecipe(m, No);
    }

    /// <summary>
    /// Kochherde: je Zeitalter einer, aus den Werkstoffen der Zeit. Mengen vorläufig.
    /// </summary>
    private static IEnumerable<Recipe> StoveRecipes()
    {
        static ItemStack Stove(string key) => new(Stoves.ByKey(key).First, 1);
        static Recipe R(int id, string key, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, Stove(key), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort cu = ItemIds.CopperPlate, br = ItemIds.BronzePlate, fe = ItemIds.IronPlate, st = ItemIds.SteelPlate, wire = ItemIds.CopperWire,
            stone = ItemIds.StoneChunk, daub = ItemIds.Daub, brick = ItemIds.Brick, mortar = ItemIds.Mortar, fire = ItemIds.FireBrick,
            pipe = ItemIds.CastIronPipe;
        yield return R(771, "clay_hearth", "###", (stone, 8), (daub, 8), (cu, 3));
        yield return R(773, "twin_hearth", "##/##", (brick, 8), (mortar, 3), (stone, 8), (br, 4));
        yield return R(775, "brick_stove", "##/##", (brick, 16), (mortar, 6), (fe, 4), (fire, 4));
        yield return R(777, "jack_range", "###/###", (brick, 12), (fe, 6), (br, 3), (AnyGear, 4), (wire, 2), (fire, 6));
        yield return R(779, "kitchen_range", "###/###", (st, 6), (pipe, 3), (fe, 6), (fire, 8), (wire, 2), (ItemIds.CastIronGear, 2));
    }

    /// <summary>
    /// Lampen je Epoche: die Kerze aus Fett oder Bienenwachs ist der Docht aller besseren Lampen; die Werkstoffe folgen der Epoche
    /// (Kupfer-, Bronze-, Eisenblech, Zahnrad und Draht, Stahlblech), die besten brauchen Quarz. Mengen vorläufig.
    /// </summary>
    private static IEnumerable<Recipe> LampRecipes()
    {
        static ushort Lamp(string key) => Lamps.ByKey(key).First;
        static Recipe L(int id, string key, int count, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(Lamp(key), count), [.. parts.SelectMany(p => Enumerable.Repeat(p.Item, p.Count))]);

        ushort candle = Lamp("candle"), cu = ItemIds.CopperPlate, br = ItemIds.BronzePlate, fe = ItemIds.IronPlate, st = ItemIds.SteelPlate,
            wire = ItemIds.CopperWire, gear = ItemIds.Gear, cord = ItemIds.Cordage, quartz = ItemIds.Quartz;
        // 750 und 751 (Kerzen) kocht man im Topf (Cooking.Candles.cs)
        yield return L(752, "candlestick", 1, (cu, 1), (candle, 1));
        yield return L(753, "copper_lamp", 1, (cu, 3), (candle, 2));
        yield return L(754, "sconce", 1, (br, 1), (candle, 1));
        yield return L(755, "candelabrum", 1, (br, 3), (candle, 3));
        // wie in Vintage Story: ein Blech, 8 Nägel und Bänder, vier Glasscheiben (oder vier klarer Quarz) und eine Kerze
        ushort nails = Nails.Of(Metal.Iron);
        foreach (var (id, clear) in new[] { (756, Glazing.Pane), (4115, quartz) })
            yield return new(id, new ItemStack(Lamp("iron_lantern"), 1), [clear, candle, clear, nails, fe, nails]) { Shape = "###/###", Amounts = [2, 1, 2, 4, 1, 4] };
        yield return L(757, "chandelier", 1, (fe, 3), (cord, 2)); // die Kerzen steckt man nach dem Aufhängen ein (GameServer.Lamps.cs)
        yield return L(758, "reflector_lamp", 1, (br, 2), (fe, 1), (gear, 1), (candle, 2));
        yield return L(759, "clockwork_lamp", 1, (br, 2), (gear, 2), (wire, 2), (quartz, 1), (candle, 2));
        yield return L(760, "miner_lamp", 1, (st, 1), (wire, 2), (quartz, 1), (candle, 2));
        yield return L(761, "street_lamp", 1, (st, 4), (wire, 1), (quartz, 1), (candle, 3));
    }

    /// <summary>
    /// Fackelhalter: zwei Bleche schräg zueinander geben zwei (wie in Vintage Story), Zinn ohne Blech aus vier Barren. Der alte aus Ruinen hat kein Rezept.
    /// </summary>
    private static IEnumerable<Recipe> HolderRecipes() => TorchHolders.Kinds
        .Where(k => k.Metal is not null)
        .Select((k, i) =>
        {
            ushort plate = k.Metal!.Value switch { Metal.Copper => ItemIds.CopperPlate, Metal.Bronze => ItemIds.BronzePlate, Metal.Iron => ItemIds.IronPlate, Metal.Steel => ItemIds.SteelPlate, _ => 0 };
            ushort part = plate != 0 ? plate : Metals.Ingot(k.Metal.Value);
            int amount = plate != 0 ? 1 : 2;
            // schräg: nebeneinander liegen schon Wasserrohr und Koksofentür, übereinander das Rolltor
            return new Recipe(762 + i, new ItemStack(k.First, 2), [part, part]) { Shape = "#_/_#", Amounts = [amount, amount] };
        });

    /// <summary>
    /// Betten je Epoche: je Zeitalter zwei Säcke und zwei Betten aus den Werkstoffen der Zeit (Kupfer, Bronze, Eisenblech, Zahnrad,
    /// Stahlblech). Das bessere kostet mehr. Mengen vorläufig.
    /// </summary>
    private static IEnumerable<Recipe> SleepRecipes()
    {
        ushort linen = ItemIds.Linen, cord = ItemIds.Cordage, hide = ItemIds.Hide, stick = ItemIds.Stick, grass = ItemIds.DryGrass,
            feather = ItemIds.Feather, tallow = ItemIds.Tallow, cu = ItemIds.CopperPlate, br = ItemIds.BronzePlate, fe = ItemIds.IronPlate,
            st = ItemIds.SteelPlate, wire = ItemIds.CopperWire, bronzeNails = Nails.Of(Metal.Bronze), ironNails = Nails.Of(Metal.Iron);
        static Recipe R(int id, string key, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(Sleeping.ByKey(key).First, 1), [.. parts.Select(p => p.Item)])
                { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        yield return R(720, "linen_bag", "#/#", (linen, 4), (cord, 2));
        yield return R(721, "hide_bag", "#/#/#", (ItemIds.Leather, 10), (linen, 2), (cu, 1));
        yield return R(722, "strap_bed", "###", (AnyBoard, 4), (cord, 6), (AnyNails, 1));
        yield return R(723, "box_bed", "##/##", (AnyBoard, 8), (grass, 6), (linen, 2), (AnyNails, 2));
        yield return R(724, "travel_roll", "##/##", (linen, 4), (hide, 4), (cord, 2), (br, 1));
        yield return R(725, "pelt_bag", "#/#/#", (linen, 3), (hide, 12), (br, 1));
        yield return R(726, "bronze_couch", "###", (AnyBoard, 4), (linen, 3), (bronzeNails, 2));
        yield return R(727, "alcove_bed", "##/##", (AnyBoard, 8), (linen, 6), (feather, 4), (bronzeNails, 2));
        yield return R(728, "soldier_bag", "###", (linen, 4), (hide, 8), (fe, 1));
        yield return R(729, "bivouac_bag", "##/##", (linen, 5), (hide, 10), (tallow, 3), (fe, 1));
        yield return R(730, "chest_bed", "###/##", (AnyBoard, 10), (linen, 3), (grass, 6), (fe, 1), (ironNails, 1));
        yield return R(731, "canopy_bed", "###/##", (AnyBoard, 8), (linen, 10), (feather, 8), (fe, 1), (ironNails, 1));
        yield return R(732, "rope_hammock", "#/#", (cord, 10), (stick, 2));
        yield return R(733, "linen_hammock", "#/#/#", (linen, 4), (cord, 4), (stick, 2));
        yield return R(734, "folding_bed", "###", (stick, 6), (linen, 4), (AnyGear, 2));
        yield return R(735, "bunk_bed", "##/##", (AnyBoard, 10), (linen, 6), (grass, 8), (AnyGear, 2));
        yield return R(736, "wax_bag", "###/###/##", (ItemIds.WaxCloth, 1), (ItemIds.WaxCloth, 1), (ItemIds.WaxCloth, 1), (ItemIds.WaxCloth, 1), (ItemIds.WaxCloth, 1), (ItemIds.WaxCloth, 1),
            (cord, 2), (st, 1)); // Wachstuch stapelt nicht
        yield return R(737, "padded_bag", "#/#/#", (linen, 6), (ItemIds.FlaxFibers, 12), (st, 1));
        yield return R(738, "iron_bunk", "##/##", (fe, 6), (linen, 6), (feather, 8), (st, 2));
        yield return R(739, "spring_bed", "##/##", (st, 4), (wire, 4), (linen, 4), (feather, 10));
    }

    /// <summary>
    /// Leitern, immer drei Stück (Vorbild Vintage Story: Holzleiter aus 6 Brettern und 1 Stock oder aus 7 Stöcken, Seilleiter aus Seilen und 3 Stöcken).
    /// Seil und Eisen sind teurer als in Stock und Brett, dafür kann die Leiter mehr. Mengen vorläufig.
    /// </summary>
    private static IEnumerable<Recipe> LadderRecipes()
    {
        ushort stick = ItemIds.Stick, fe = Metals.Ingot(Metal.Iron);
        yield return new(710, new ItemStack(BlockIds.StickLadder, 3), [.. Enumerable.Repeat(stick, 7)]) { Shape = "#_#/###/#_#" };
        yield return new(711, new ItemStack(BlockIds.WoodLadder, 3), [AnyBoard, AnyBoard, AnyBoard, stick, AnyBoard, AnyBoard, AnyBoard])
            { Shape = "#_#/###/#_#" };
        yield return new(712, new ItemStack(BlockIds.RopeLadder, 3), [stick, ItemIds.Rope, stick, ItemIds.Rope, stick]) { Shape = "_#_/###/_#_" }; // Zwirn trägt niemanden
        yield return new(713, new ItemStack(BlockIds.IronLadder, 3), [fe, fe, fe]) { Shape = "#/#/#" };
    }

    /// <summary>
    /// Steinzeit wie in Vintage Story (Vintage-Treue 2, Rezepte aus assets/survival/recipes/grid): alle mit Form.
    /// Werkzeuge: Kopf über Stock (Messer und Beil auch über Knochen). Stöcke gibt es nicht aus Stämmen (1 entfällt),
    /// Zwirn nur aus Flachsfasern, Fackeln kommen unangezündet heraus. 8 (Fackel aus Fasern) und 14 (Lehmflechtwerk) entfallen.
    /// </summary>
    private static IEnumerable<Recipe> StoneAge()
    {
        ushort stick = ItemIds.Stick, bone = ItemIds.Bone, grass = ItemIds.DryGrass, clay = ItemIds.ClayBall;
        Recipe Tool(int id, ushort output, ushort head, ushort handle) => new(id, new ItemStack(output, 1), [head, handle]) { Shape = "#/#" };

        yield return new(2, new ItemStack(ItemIds.Cordage, 1), [ItemIds.FlaxFibers, ItemIds.FlaxFibers, ItemIds.FlaxFibers, ItemIds.FlaxFibers]) { Shape = "##/##" };
        yield return Tool(3, ItemIds.FlintKnife, ItemRegistry.Head(FlintHead.Blade), stick);
        yield return Tool(4, ItemIds.FlintAxe, ItemRegistry.Head(FlintHead.Axe), stick);
        yield return Tool(6, ItemIds.FlintShovel, ItemRegistry.Head(FlintHead.Shovel), stick);
        yield return Tool(7, ItemIds.FlintSpear, ItemRegistry.Head(FlintHead.Spear), stick);
        yield return Tool(15, ItemIds.FlintHoe, ItemRegistry.Head(FlintHead.Hoe), stick);
        yield return Tool(92, ItemIds.FlintKnifeBone, ItemRegistry.Head(FlintHead.Blade), bone);
        yield return Tool(93, ItemIds.FlintAxeBone, ItemRegistry.Head(FlintHead.Axe), bone);
        yield return Tool(94, ItemIds.StoneKnife, ItemRegistry.StoneHead(FlintHead.Blade), stick);
        yield return Tool(95, ItemIds.StoneAxe, ItemRegistry.StoneHead(FlintHead.Axe), stick);
        yield return Tool(96, ItemIds.StoneShovel, ItemRegistry.StoneHead(FlintHead.Shovel), stick);
        yield return Tool(97, ItemIds.StoneSpear, ItemRegistry.StoneHead(FlintHead.Spear), stick);
        yield return Tool(98, ItemIds.StoneHoe, ItemRegistry.StoneHead(FlintHead.Hoe), stick);
        yield return Tool(99, ItemIds.StoneKnifeBone, ItemRegistry.StoneHead(FlintHead.Blade), bone);
        yield return Tool(100, ItemIds.StoneAxeBone, ItemRegistry.StoneHead(FlintHead.Axe), bone);
        // Fackel: 2 Trockengras über einem Stock, unangezündet
        yield return new(90, new ItemStack(BlockIds.TorchUnlit, 1), [grass, stick]) { Shape = "#/#", Amounts = [2, 1] };
        // wie in Vintage Story (Rohrkolben): ein Schilfhalm über dem Stock
        yield return new(4116, new ItemStack(BlockIds.TorchUnlit, 1), [ItemIds.ReedStalk, stick]) { Shape = "#/#" };
        // Feuerbohrer (firestarter.json): „GS / S_“
        yield return new(9, new ItemStack(ItemIds.FireDrill, 1), [grass, stick, stick]) { Shape = "##/#_" };
        // 91 war Feuerholz im Raster: Das Beil spaltet den Stamm jetzt dort, wo er liegt (LogWork)
        // Lehmziegel hell „G_G / CSC / GLG“ (je 2 Gras, je 4 Ton) und dunkel „G_G / CLC / G_G“ (je 2 Gras, je 2 Ton), je 4 Stück
        yield return new(13, new ItemStack(BlockIds.MudBrick, 4), [grass, grass, clay, BlockIds.Sand, clay, grass, PoorSoil, grass])
            { Shape = "#_#/###/###", Amounts = [2, 2, 4, 1, 4, 2, 1, 2] };
        yield return new(101, new ItemStack(BlockIds.MudBrickDark, 4), [grass, grass, clay, PoorSoil, clay, grass, grass])
            { Shape = "#_#/###/#_#", Amounts = [2, 2, 2, 1, 2, 2, 2] };
        // Flechtzaun „G K G / G G G“: 5 Stöcke und das Messer geben 5
        yield return new(102, new ItemStack(BlockIds.WattleFence, 5), [stick, stick, stick, stick, stick], ToolKind.Knife) { Shape = "#T#/###" };
        // Vintage-Treue 7, Teil 2: Waschpfanne aus Holz wie in Vintage Story, ein Stamm und das Messer
        yield return new(123, new ItemStack(ItemIds.WashPan, 1), [AnyLog], ToolKind.Knife) { Shape = "T/#" };
        // Vintage-Treue 7, Teil 4: einfache Tür wie in Vintage Story, 3 Stöcke, 2 Stämme und das Beil (ohne Säge und Bretter)
        yield return new(124, new ItemStack(BlockIds.CrudeDoor, 1), [stick, stick, AnyLog, stick, AnyLog], ToolKind.Axe) { Shape = "#T/##/##" };
        // Vintage-Treue 8, Teil 1 (Wiki „Planks“): gestapelter Bambus aus vier Bündeln Bambusstangen (Menge im Wiki nicht genannt, vorläufig 1)
        ushort stakes = ItemIds.BambooStakes;
        yield return new(135, new ItemStack(BlockIds.StackedBamboo, 1), [stakes, stakes, stakes, stakes]) { Shape = "##/##" };
        // Vintage-Treue 8, Teil 3 (Spieldaten 1.22, recipes/grid): Messer über der Ananas gibt 12 Scheiben, über dem Kürbis 4 Stücke,
        // über eingeweichtem Maniok einen geschälten; ein Kürbis allein gibt Kürbiskerne
        yield return new(136, new ItemStack(ItemIds.PineappleSlice, 12), [ItemIds.Pineapple], ToolKind.Knife) { Shape = "T/#" };
        yield return new(137, new ItemStack(ItemIds.PumpkinSlice, 4), [ItemIds.Pumpkin], ToolKind.Knife) { Shape = "T/#" };
        yield return new(138, new ItemStack(ItemIds.PumpkinSeeds, 1), [ItemIds.Pumpkin]) { Shape = "#" };
        yield return new(139, new ItemStack(ItemIds.Cassava, 1), [ItemIds.CassavaSoaked], ToolKind.Knife) { Shape = "T/#" };
        // Koch-Plan, Schritt 2: Lehmbackofen als Ring aus Feuerton (Vintage Story formt ihn wie Ton), Brotlaib in Scheiben
        // 153 (Lehmbackofen) formt man am Boden aus Feuerton (Workpieces)
        // Koch-Plan, Schritt 3: Brotbrett aus zwei Brettern nebeneinander
        yield return new(155, new ItemStack(BlockIds.BreadBoard, 1), [AnyBoard, AnyBoard]) { Shape = "##" };
        // Getränke: Obstpresse (Vintage Story, fruitpress.json): Spindel aus einer Metallstange (hier ein Barren), 12 Bretter, 2 Harz, Fett,
        // Hammer und Meißel
        foreach (var (id, m) in new[] { (156, Metal.Copper), (4107, Metal.Bronze), (4108, Metal.Iron), (4109, Metal.Steel), (4110, Metal.BlackBronze), (4111, Metal.MeteoricIron) })
            yield return Carpentry(id, BlockIds.FruitPress, 1, "T##/T##/###", false,
                (Metals.Ingot(m), 1), (ItemIds.Tallow, 1), (AnyBoard, 3), (ItemIds.Resin, 2), (AnyBoard, 3), (AnyBoard, 3), (AnyBoard, 3));
        // 140–151 (Kristallerz), 154 (Brotscheiben): macht man am Boden (GroundWork), die Nummern bleiben vergeben
        // Lehmputz „D G / W C“: Erde, 2 Gras, Sand, Ton geben 8
        yield return new(103, new ItemStack(ItemIds.Daub, 8), [AnySoil, grass, BlockIds.Sand, clay]) { Shape = "##/##", Amounts = [1, 2, 1, 1] };
        // Stampflehm „G D G / D G D / G D G“: 5 Gras, 4 Erde geben 10
        yield return new(104, new ItemStack(BlockIds.Cob, 10), [grass, AnySoil, grass, AnySoil, grass, AnySoil, grass, AnySoil, grass]) { Shape = "###/###/###" };

        // Vintage-Treue 3 (Vintage Story henbox.json, trough-small.json): Legenest aus Brettern mit Trockengras, Futtertrog aus Brettern
        ushort pl = AnyBoard;
        yield return new(105, new ItemStack(BlockIds.Henbox, 1), [pl, ItemIds.DryGrass, pl, pl, pl, pl]) { Shape = "###/###" };
        yield return new(106, new ItemStack(BlockIds.Trough, 1), [pl, pl, pl]) { Shape = "#_#/_#_" };
    }

    /// <summary>
    /// Umbau Schritt 3: die Eisentür entsteht aus Blechen (am Amboss oder im Hammerwerk geschmiedet), alte Metallstiefel zerlegt man in
    /// Bleche. Metallrüstung aus einem Stück (Helm, Brustpanzer, Beinschienen) stellt man seit dem Rüstungs-Baukasten nicht mehr her
    /// (<see cref="ArmorRecipes"/>). Mengen vorläufig.
    /// </summary>
    /// <remarks>Belegt 72, 76, 80, 84 (Stiefel) und 85 (Eisentür).</remarks>
    private static IEnumerable<Recipe> Plates()
    {
        int id = 72;
        foreach (var m in ToolMaterials.Classic)
        {
            yield return R(id, Forging.Plate(m), 2, N(Metals.Armor(m, ArmorPiece.Boots), 1)); // Vintage-Treue 8, Teil 5: alte Metallstiefel zerlegen (Nummer bleibt)
            id += 4;
        }
        yield return R(85, BlockIds.IronDoor, 1, N(ItemIds.IronPlate, 6)) with { Shape = "##/##/##" }; // Vintage Story: 6 Eisenplatten, zwei breit und drei hoch
        // Der Amboss aus 6 Kupferbarren ist seit Amboss-Umbau, Teil D weg: Kupfer- und Bronzeamboss gießt man in der Ambossform
    }

    /// <summary>Umbau Schritt 4: Teile der Öfen aus mehreren Blöcken. Mengen vorläufig.</summary>
    private static IEnumerable<Recipe> Furnaces()
    {
        yield return R(87, BlockIds.BloomeryChimney, 1, N(ItemIds.FireBrick, 4)); // Vintage Story: 4 Feuerziegel
        // Der Zementationsofen sind wie in Vintage Story Steinsärge auf einem Rost in einer Kammer aus Feuerziegeln (Paket Erze,
        // CoffinFurnace); die alte Zementierkiste und ihre Klappe (88, 89) baut man nicht mehr, stehende arbeiten weiter
        // Hochofen-Weg B, Teil 1: Feuerziegelmauer für Koksofen und Hochofen. Die Koksofentür (früher Rezept 130) schmiedet man am Amboss (Forging)
        yield return R(129, BlockIds.FireBrickWall, 4, N(ItemIds.FireBrick, 8), N(ItemIds.Mortar, 1));
        // Teil 2: Hochofen-Herd und Abstich (Loch mit Tonpfropfen), vorläufig
        yield return R(131, BlockIds.BlastHearth, 1, N(ItemIds.FireBrick, 6), N(ItemIds.Mortar, 2));
        yield return R(132, BlockIds.TapHole, 1, N(ItemIds.FireBrick, 4), N(ItemIds.ClayBall, 1));
        // Teil 3: ein gegossenes Rohr aus Gusseisen wird in zwei Stücke Wasserrohr geteilt
        yield return R(133, BlockIds.WaterPipe, 2, N(ItemIds.CastIronPipe, 1));
        // Frischherd: Feuerziegel und ein eiserner Rand (vorläufig)
        yield return R(134, BlockIds.FineryForge, 1, N(ItemIds.FireBrick, 6), N(ItemIds.IronPlate, 2));
    }

    /// <summary>
    /// Schilde (240–254, je Werkstoff Buckler, Rundschild, Turmschild). Wie in Vintage Story: der Behelfsschild aus Stöcken und Rohrkolben, der kleine Metallschild
    /// aus drei Brettern mit Buckel und Reif (zwei Barren), der runde aus zwei Blechen mit Buckel und Reif. Holz-Rund- und Turmschild gibt es dort nicht.
    /// </summary>
    private static IEnumerable<Recipe> ShieldRecipes()
    {
        ushort boards = AnyBoard, stick = ItemIds.Stick, hide = ItemIds.Hide, reed = ItemIds.ReedStalk;
        int id = 240;
        // der kleine schon in der Steinzeit: geflochten, ohne Werkzeug
        yield return new(id++, new ItemStack(Shields.Of(null, ShieldSize.Buckler), 1), [stick, stick, stick, reed, reed, reed, stick, stick, stick]) { Shape = "###/###/###" };
        yield return R(id++, Shields.Of(null, ShieldSize.Round), 1, N(boards, 5), N(stick, 1), N(hide, 2));
        yield return R(id++, Shields.Of(null, ShieldSize.Tower), 1, N(boards, 6), N(stick, 1), N(hide, 2));
        foreach (var m in ToolMaterials.Classic)
        {
            ushort plate = Forging.Plate(m), bar = Metals.Ingot(m);
            yield return R(id++, Shields.Of(m, ShieldSize.Buckler), 1, N(boards, 3), N(bar, 2));
            yield return R(id++, Shields.Of(m, ShieldSize.Round), 1, N(plate, 2), N(bar, 2));
            yield return R(id++, Shields.Of(m, ShieldSize.Tower), 1, N(plate, 4), N(bar, 2)); // eigene Größe
        }
    }

    /// <summary>Ein Stück Zutaten-Liste: <paramref name="n"/> Felder mit derselben Zutat.</summary>
    private static IEnumerable<ushort> N(ushort id, int n) => Enumerable.Repeat(id, n);

    /// <summary>Jagd, Teil 2: Pfeile, Bolzen und Wurfspieße je Metall. Mengen vorläufig.</summary>
    private static IEnumerable<Recipe> HuntRecipes()
    {
        ushort stick = ItemIds.Stick, hide = ItemIds.Hide;
        // 168–178 waren Bögen und Armbrüste: Sie entstehen jetzt am Schnitzbock und auf der Waffenbank (Bowyer.Plans)
        int id = 179;
        foreach (var m in ToolMaterials.Classic) // Pfeil: Spitze, Schaft, Feder (179–182)
            yield return new(id++, new ItemStack(Hunting.ArrowOf(m), 1), [Hunting.Arrowhead(m), stick, ItemIds.Feather]) { Shape = "#/#/#" };
        foreach (var m in ToolMaterials.Classic) // Jagdpfeil: zwei Spitzen zu einer mit Widerhaken (183–186)
            yield return R(id++, Hunting.BroadheadOf(m), 1, N(Hunting.Arrowhead(m), 2), N(stick, 1), N(ItemIds.Feather, 1));
        yield return R(187, ItemIds.IronBolt, 2, N(Hunting.Arrowhead(Metal.Iron), 1), N(stick, 1), N(hide, 1));
        yield return R(188, ItemIds.SteelBolt, 2, N(Hunting.Arrowhead(Metal.Steel), 1), N(stick, 1), N(hide, 1));
        id = 189;
        foreach (var m in ToolMaterials.Classic) // Wurfspieß: Spitze auf zwei Stöcken (189–192)
            yield return new(id++, new ItemStack(Hunting.JavelinOf(m), 1), [Hunting.Arrowhead(m), stick, stick]) { Shape = "#/#/#" };
    }

    /// <summary>
    /// Was bei neuen Materialien aus Spitzen im Raster entsteht: Pfeile, Bolzen, Wurfspieß. Jedes Rezept hat die feste Nummer
    /// „erste Kennung des Materials + Teil“.
    /// </summary>
    private static IEnumerable<Recipe> AddedMaterialRecipes()
    {
        ushort stick = ItemIds.Stick, hide = ItemIds.Hide, feather = ItemIds.Feather;
        foreach (var m in ToolMaterials.Added)
        {
            ushort head = Hunting.Arrowhead(m.Metal);
            int No(MaterialPart p) => (m.FirstRecipe > 0 ? m.FirstRecipe : m.FirstId) + (int)p;
            ushort Out(MaterialPart p) => ToolMaterials.Id(m.Metal, p);
            yield return new(No(MaterialPart.Arrow), new ItemStack(Out(MaterialPart.Arrow), 1), [head, stick, feather]) { Shape = "#/#/#" };
            yield return R(No(MaterialPart.Broadhead), Out(MaterialPart.Broadhead), 1, N(head, 2), N(stick, 1), N(feather, 1));
            if (Out(MaterialPart.Bolt) != 0) // Bolzen gibt es nicht aus jedem Metall (ToolMaterials.Lacks)
                yield return R(No(MaterialPart.Bolt), Out(MaterialPart.Bolt), 2, N(head, 1), N(stick, 1), N(hide, 1));
            yield return new(No(MaterialPart.Javelin), new ItemStack(Out(MaterialPart.Javelin), 1), [head, stick, stick]) { Shape = "#/#/#" };
        }
    }

    /// <summary>Werkzeug-Varianten ohne Amboss: die der Steinzeit und die beiden der Mechanik. Mengen vorläufig.</summary>
    private static IEnumerable<Recipe> ToolFormRecipes()
    {
        ushort stick = ItemIds.Stick, cord = ItemIds.Cordage, bone = ItemIds.Bone, stone = ItemIds.StoneChunk, flint = ItemIds.Flint;
        yield return new(200, new ItemStack(ItemIds.WoodClub, 1), [AnyLog], ToolKind.Knife) { Shape = "#T" }; // aus dem Stamm geschnitzt; T/# ist die Waschpfanne
        yield return new(201, new ItemStack(ItemIds.StoneClub, 1), [stone, cord, stick]) { Shape = "#/#/#" };
        yield return new(202, new ItemStack(ItemIds.WoodMallet, 1), [AnyLog, stick]) { Shape = "#/#" };
        yield return new(203, new ItemStack(ItemIds.StoneMallet, 1), [stone, stone, stick]) { Shape = "##/_#" };
        yield return new(204, new ItemStack(ItemIds.FlintSickle, 1), [flint, flint, cord, stick]) { Shape = "##/_#/_#" };
        yield return new(205, new ItemStack(ItemIds.BoneSickle, 1), [bone, flint, cord]) { Shape = "##/_#" };
        yield return new(206, new ItemStack(ItemIds.BoneTongs, 1), [bone, bone, cord]) { Shape = "#_#/_#_" };
        yield return R(207, ItemIds.CrankSaw, 1, N(ItemIds.IronPlate, 2), N(ItemIds.Gear, 2), N(stick, 1));
        yield return R(208, ItemIds.BreastDrill, 1, N(ItemIds.Gear, 2), N(Metals.Ingot(Metal.Iron), 2), N(AnyBoard, 1));
    }

    private static Recipe R(int id, ushort output, int count, params IEnumerable<ushort>[] parts) =>
        new(id, new ItemStack(output, count), parts.SelectMany(x => x).ToArray());

    /// <summary>Mit Form und mehreren Stück je Feld: alles, was mehr als neun Teile braucht.</summary>
    private static Recipe Wide(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] cells) =>
        new(id, new ItemStack(output, count), [.. cells.Select(c => c.Item)]) { Shape = shape, Amounts = [.. cells.Select(c => c.Count)] };

    /// <summary>Zimmermannsarbeit: Hammer und Meißel, mit <paramref name="saw"/> auch die Säge; die Werkzeuge stehen an den „T“ der Form.</summary>
    private static Recipe Carpentry(int id, ushort output, int count, string shape, bool saw, params (ushort Item, int Count)[] cells) =>
        Wide(id, output, count, shape, cells) with { Tool = ToolKind.Hammer, More = saw ? [ToolKind.Saw, ToolKind.Chisel] : [ToolKind.Chisel] };

    /// <summary>Kleidung aus Rohfell: mit dem Messer zugeschnitten, mit Zwirn genäht.</summary>
    private static Recipe Fur(int id, ushort output, int hides, int cords) =>
        new(id, new ItemStack(output, 1), [.. Enumerable.Repeat(ItemIds.Hide, hides), .. Enumerable.Repeat(ItemIds.Cordage, cords)], ToolKind.Knife);

    /// <summary>Geflochtenes aus Trockengras: in jedes „#“ der Form kommen zwei.</summary>
    private static Recipe Woven(int id, ushort output, string shape)
    {
        int cells = shape.Count(c => c == '#');
        return new(id, new ItemStack(output, 1), Enumerable.Repeat(ItemIds.DryGrass, cells).ToArray())
            { Shape = shape, Amounts = Enumerable.Repeat(2, cells).ToArray() };
    }

    /// <summary>Rezepte aus Meilenstein 4 (Kupfer-, Bronze- und Eisenzeit). Mengen vorläufig.</summary>
    private static IEnumerable<Recipe> MetalAge()
    {
        ushort stick = ItemIds.Stick, boards = AnyBoard;
        ushort cu = Metals.Ingot(Metal.Copper), bz = Metals.Ingot(Metal.Bronze), fe = Metals.Ingot(Metal.Iron);
        // 18 (Bretter aus Stämmen) sägt man seit dem Umbau „in der Welt herstellen“ am Stamm (LogWork), die Nummer bleibt vergeben
        // 19 (Schmelzofen) seit Umbau Schritt 2 entfallen: Metall schmilzt im Tiegel auf Feuerstelle oder Esse
        // 20–27 (Gussformen) und 36 (Ziegel) werden seit dem Umbau aus Ton geformt, siehe Workpieces.
        yield return Wide(28, BlockIds.Chest, 1, "###/###/###", (boards, 1), (boards, 1), (boards, 1), (boards, 1), (AnyNails, 1), (boards, 1), (boards, 1), (boards, 1), (boards, 1)); // Vintage Story ebenso
        yield return R(29, BlockIds.StoragePipe, 4, N(boards, 4), N(stick, 2)); // je Rohr ein Brett
        yield return R(30, BlockIds.Terminal1, 1, N(boards, 4), N(cu, 2), N(BlockIds.StoragePipe, 1));
        yield return R(31, BlockIds.Terminal2, 1, N(BlockIds.Terminal1, 1), N(bz, 2), N(ItemIds.Hide, 2));
        yield return R(32, BlockIds.Terminal3, 1, N(BlockIds.Terminal2, 1), N(fe, 3), N(BlockIds.Chest, 1));
        yield return R(33, BlockIds.InputChest, 1, N(BlockIds.Chest, 1), N(fe, 1), N(BlockIds.StoragePipe, 1));
        yield return R(34, BlockIds.OutputChest, 1, N(BlockIds.Chest, 1), N(fe, 2), N(BlockIds.StoragePipe, 1));
        // Der einfache Blasebalg (Vintage Story: 8 Stöcke, 2 Seile, 1 großes Fell, das sind drei von unseren) kommt ohne Bretter aus: Für die
        // erste Säge braucht es schon eine Esse
        yield return new(35, new ItemStack(BlockIds.Bellows, 1), [stick, ItemIds.Rope, stick, ItemIds.Hide, stick, ItemIds.Rope, stick])
            { Shape = "###/_#_/###", Amounts = [2, 1, 2, 3, 2, 1, 2] };
        // Mörtel (Rezept 37) seit Vintage-Treue 7, Teil 4b nur noch im Fass aus Löschkalk und Sand
        // nur blauer Ton: roter gibt eigene Rohlinge (Paket Erze), die im Bienenkorbofen anders brennen
        yield return new(4112, new ItemStack(ItemIds.RawBrick, 1), [AnyClay, AnyClay, AnyClay, AnyClay]) { Shape = "##/##", Exact = true };
        yield return new(4113, new ItemStack(ItemIds.RawFireBrick, 1), [ItemIds.FireClay, ItemIds.FireClay, ItemIds.FireClay, ItemIds.FireClay]) { Shape = "##/##" };
        yield return R(38, BlockIds.BrickWall, 4, N(ItemIds.Brick, 8), N(ItemIds.Mortar, 1));
        yield return R(39, ItemIds.Cart, 1, N(boards, 4), N(bz, 2), N(BlockIds.Chest, 1));
        yield return R(40, BlockIds.Bloomery, 1, N(ItemIds.FireBrick, 8)); // Vintage Story: 8 Feuerziegel
        // Esse (Vintage Story: 28 Steine und 4 Ton): ohne Mörtel, denn der braucht Fass und Eimer und die brauchen die Säge aus der Esse
        ushort stone = ItemIds.StoneChunk;
        yield return new(41, new ItemStack(BlockIds.Forge, 1), [stone, AnyClay, stone, stone, stone, stone, stone, stone])
            { Shape = "###/#_#/###", Amounts = [4, 4, 4, 4, 4, 4, 4, 4] };
        // Vintage Story (forge.json): 7 Bruchsteine in U-Form, jede Gesteinsart; hier Trockenmauer, Bruchstein oder Felsblock
        ushort wall = AnyRockWall;
        yield return new(9001, new ItemStack(BlockIds.Forge, 1), [wall, wall, wall, wall, wall, wall, wall]) { Shape = "#_#/#_#/###" };
        // Vintage Story (cobblestone.json): 8 Steine um einen Ton geben 2; hier die gewöhnliche Trockenmauer (Bruchstein je Gestein: Paket Masonry)
        yield return new(9002, new ItemStack(BlockIds.DryStoneWall, 2), [stone, stone, stone, stone, AnyClay, stone, stone, stone, stone]) { Shape = "###/###/###" };
        // Rezept 42 (Amboss aus Bronze) ist seit Teil D weg (Gießen). Wie in Vintage Story: Unter- und Oberteil am Bronzeamboss schmieden (je fünf
        // Barren) und mit Flussmittel verschweißen, hier mit Pottasche und dem Hammer
        yield return new(43, new ItemStack(BlockIds.Anvil, 1), [Content.OreIds.IronAnvilBase, ItemIds.Potash, Content.OreIds.IronAnvilTop], ToolKind.Hammer);
        // Pottasche gibt es wie in Vintage Story nur noch aus Sylvin; damit der Eisenamboss nicht an diesem Erz hängt, taugt auch Holzasche als Flussmittel
        yield return new(9003, new ItemStack(BlockIds.Anvil, 1), [Content.OreIds.IronAnvilBase, ItemIds.WoodAsh, ItemIds.WoodAsh, Content.OreIds.IronAnvilTop], ToolKind.Hammer);
        yield return R(44, BlockIds.WoodDoor, 1, N(boards, 6));
        // Vintage-Treue 7, Teil 4: die gebrannte Tonlampe mit einem Stück Talg füllen (Vintage Story: Fett oder Olivenöl)
        yield return R(45, BlockIds.OilLamp, 1, N(ItemIds.OilLampEmpty, 1), N(ItemIds.Tallow, 1));
        // Vintage-Treue 7, Teil 4b: Fass aus 4 Stöcken und 3 Brettern, Holzeimer aus 5 Brettern und Zwirn (Vintage Story)
        yield return R(125, BlockIds.Barrel, 1, N(stick, 4), N(boards, 3));
        yield return R(126, ItemIds.Bucket, 1, N(boards, 5), N(ItemIds.Cordage, 1));
        // Holzzange aus 6 Stöcken und einem Seil (Vintage Story ebenso)
        yield return R(127, ItemIds.WoodTongs, 1, N(stick, 6), N(ItemIds.Rope, 1));
    }

    /// <summary>Rezepte aus Meilenstein 5 (Mechanik, Industrie, Lager Stufe 4). Mengen vorläufig.</summary>
    private static IEnumerable<Recipe> Industry()
    {
        ushort boards = AnyBoard, stick = ItemIds.Stick, gear = ItemIds.Gear, axle = BlockIds.Axle;
        ushort cu = Metals.Ingot(Metal.Copper), fe = Metals.Ingot(Metal.Iron);
        ushort cuPlate = ItemIds.CopperPlate, fePlate = ItemIds.IronPlate, wire = ItemIds.CopperWire;
        yield return R(46, gear, 2, N(boards, 2), N(stick, 1));
        // Vintage Story (mechpowerblocks.json): Holzachse aus Stamm und Fett, mit Hammer und Meißel
        ushort resin = ItemIds.Resin, fat = ItemIds.Tallow;
        yield return Carpentry(47, axle, 2, "T_/T_/##", false, (BlockIds.Log, 1), (fat, 1));
        // Wasserradnabe (Vintage Story: Hammer, zwei Eisennaben und eine Achse; die Naben hier als je 3 Eisenbarren). Das Rad selbst
        // wird in Stufen darauf gebaut (Rotors.SmallStages).
        yield return new Recipe(48, new ItemStack(BlockIds.WaterWheel, 1), [fe, axle, fe], ToolKind.Hammer) { Shape = "_T_/###", Amounts = [3, 1, 3] };
        // Vintage Story: Windrotor aus zwei Stämmen mit Harz und Fett; Segel kommen einzeln dazu (je 4 ein Satz)
        yield return Carpentry(49, BlockIds.Windmill, 1, "_T_/_T_/###", false, (resin, 1), (BlockIds.Log, 2), (fat, 1));
        // Handmühle (Vintage Story, quern.json): vier Blöcke hartes Gestein einer Art, zwei Stöcke, Hammer und Meißel
        foreach (var (id, rock, mill) in new[] { (50, BlockIds.Granite, BlockIds.Millstone), (4103, BlockIds.Basalt, Content.Querns.Block(0)), (4104, Rocks.Andesite, Content.Querns.Block(1)) })
            yield return new Recipe(id, new ItemStack(mill, 1), [stick, rock, stick, rock, rock, rock], ToolKind.Hammer)
                { More = [ToolKind.Chisel], Shape = "###/###/T_T" };
        yield return R(51, BlockIds.Sawmill, 1, N(boards, 3), N(fePlate, 2), N(gear, 1), N(axle, 1));
        // Hammerwerk (Vintage Story: Gestell aus 3 Brettern, Nockenklotz aus 8 Brettern, Achse und Fett, Hammer mit 8 Brettern und einem
        // geschmiedeten Kopf aus zwei Barren; zusammen 5 Harz). Ein Amboss gehört nicht hinein, er steht davor.
        foreach (var (id, m) in new[] { (52, Metal.Bronze), (4100, Metal.Iron), (4101, Metal.Steel), (4102, Metal.BlackBronze), (4106, Metal.MeteoricIron), (14370, Metal.BismuthBronze) })
            yield return Carpentry(id, BlockIds.TripHammer, 1, "TT_/###/##_", false, (boards, 19), (Content.OreIds.HelveHead(m), 1), (resin, 5), (axle, 1), (fat, 1));
        // Hochofen-Weg B, Teil 2: die alte Kennung ist jetzt das Gebläse (Kasten aus Brettern und Blech mit Düse), vorläufig
        yield return R(53, BlockIds.BlastFurnace, 1, N(boards, 4), N(fePlate, 3), N(axle, 1));
        yield return new Recipe(54, new ItemStack(BlockIds.Hopper, 1), [cuPlate, cuPlate, cuPlate]) { Shape = "#_#/_#_" }; // Vintage Story: 3 Kupferbleche
        yield return R(55, BlockIds.Chute, 2, N(boards, 3)); // Schritt 6: nur noch eine schräge Rinne aus Brettern
        yield return R(56, BlockIds.Lever, 1, N(stick, 1), N(ItemIds.StoneChunk, 1));
        yield return R(57, BlockIds.SteamEngine, 1, N(fePlate, 4), N(cuPlate, 2), N(ItemIds.Brick, 2), N(axle, 1));
        yield return R(58, BlockIds.Pump, 1, N(fePlate, 2), N(BlockIds.WaterPipe, 2), N(gear, 1), N(axle, 1));
        yield return R(59, BlockIds.WaterPipe, 4, N(cuPlate, 2));
        yield return R(60, BlockIds.Irrigator, 1, N(BlockIds.WaterPipe, 2), N(fePlate, 1));
        yield return R(61, BlockIds.WireDrawer, 1, N(fe, 3), N(boards, 2), N(gear, 1), N(axle, 1));
        // Förderband als Bahn: das Band ist nur noch Riemen auf Schienen (ohne Zahnrad), die Rolle am Ende bekommt Welle und Zahnrad
        yield return R(62, BlockIds.Conveyor, 6, N(boards, 6), N(ItemIds.Cordage, 3));
        yield return R(700, BlockIds.BeltRoller, 1, N(boards, 2), N(axle, 1), N(gear, 1));
        yield return R(705, ItemIds.BandLink, 1, N(ItemIds.Cordage, 2), N(boards, 1), N(ItemIds.Stick, 1)); // der Bandverbinder zieht das Band zwischen zwei Rollen (BandLink)
        yield return R(63, BlockIds.Grabber, 1, N(fe, 2), N(wire, 2), N(gear, 1), N(boards, 1));
        yield return R(64, BlockIds.Terminal4, 1, N(BlockIds.Terminal3, 1), N(fePlate, 2), N(wire, 2));
        yield return R(65, BlockIds.StoragePort, 1, N(BlockIds.Chest, 1), N(fePlate, 1), N(BlockIds.StoragePipe, 1));
        yield return R(66, BlockIds.StorageAlarm, 1, N(BlockIds.OilLamp, 1), N(wire, 1), N(BlockIds.StoragePipe, 1));
        yield return R(67, ItemIds.Dough, 1, N(ItemIds.Flour, 1), N(ItemIds.BucketWater, 1)); // ein Liter aus dem Eimer (IceCream.Remainder)
        for (int k = Breads.Rye; k < Breads.Kinds; k++) // die Teige der anderen Getreide, 4160–4165
            yield return R(4160 + k - Breads.Rye, Breads.Doughs[k], 1, N(Breads.Flours[k], 1), N(ItemIds.BucketWater, 1));
        // 152 (frischer Käse) wringt man am Boden aus (GroundWork)
        // Getränke, Teil 4: Destille aus Kupferblech (Kessel und Rohr), Zinn als Lot und einem Fass zum Kühlen
        yield return R(157, BlockIds.Still, 1, N(ItemIds.CopperPlate, 7), N(Metals.Ingot(Metal.Tin), 1), N(BlockIds.Barrel, 1)); // Kessel und Kühler: sieben Bleche
        // Getränke, Teil 5: Bienenkorb aus 16 Schilfhalmen und 2 Ton (Vintage Story: 16 Rohrkolben und 2 Ton); Bienenwachs füllt die
        // Tonlampe wie Talg (Vintage Story macht daraus Kerzen)
        yield return new(158, new ItemStack(BlockIds.Skep, 1),
            [ItemIds.ReedStalk, ItemIds.ReedStalk, ItemIds.ReedStalk, ItemIds.ReedStalk, AnyClay, ItemIds.ReedStalk, ItemIds.ReedStalk, ItemIds.ReedStalk, ItemIds.ReedStalk])
            { Shape = "###/###/###", Amounts = [2, 2, 2, 2, 2, 2, 2, 2, 2] };
        yield return R(159, BlockIds.OilLamp, 1, N(ItemIds.OilLampEmpty, 1), N(ItemIds.Beeswax, 1));
        // Schlafen, Teil 1: drei Schlafsäcke (Mengen vorläufig): Stroh und Fasern, Felle und Leinen, Federn dick gesteppt
        yield return new(160, new ItemStack(BlockIds.StrawBag, 1), [ItemIds.DryGrass, ItemIds.FlaxFibers]) { Shape = "#/#", Amounts = [6, 2] };
        yield return new(161, new ItemStack(BlockIds.FurBag, 1), [ItemIds.Hide, ItemIds.Linen]) { Shape = "#/#", Amounts = [6, 2] };
        yield return new(162, new ItemStack(BlockIds.DownBag, 1), [ItemIds.Feather, ItemIds.Linen, ItemIds.Hide]) { Shape = "#/#/#", Amounts = [8, 3, 2] };
        // Schlafen, Teil 2: feste Betten, eines mit Stroh auf Ästen, schon in der Steinzeit (Vintage Story: 24 Trockengras als drei Ballen), und eines
        // mit Federn auf Brettern; wer darin schläft, steht nach dem Tod wieder dort auf
        yield return Wide(163, BlockIds.StrawBed, 1, "###", (ItemIds.DryGrass, 8), (ItemIds.DryGrass, 8), (ItemIds.DryGrass, 8));
        yield return new(164, new ItemStack(BlockIds.FeatherBed, 1), [AnyBoard, ItemIds.Feather, ItemIds.Linen]) { Shape = "#/#/#", Amounts = [6, 8, 3] };
        // Jagd: die Pfeile (Spitze, Schaft, Feder); Rezept 165 (einfacher Bogen aus Stöcken) entfällt, er hat jetzt einen Weg (Bowyer)
        yield return new(166, new ItemStack(ItemIds.FlintArrow, 1), [ItemIds.FlintArrowhead, ItemIds.Stick, ItemIds.Feather]) { Shape = "#/#/#" };
        yield return new(167, new ItemStack(ItemIds.StoneArrow, 1), [ItemIds.StoneArrowhead, ItemIds.Stick, ItemIds.Feather]) { Shape = "#/#/#" };
        foreach (var r in HuntRecipes()) yield return r;
        foreach (var r in ToolFormRecipes()) yield return r;
        foreach (var r in AddedMaterialRecipes()) yield return r;
        foreach (var r in Content.ToolHeads.CoreRecipes()) yield return r;
        foreach (var r in StoneAgeMaterials.AddedRecipes()) yield return r;
        // Vintage-Treue 4: Leinen aus Zwirn (Vintage Story am Webstuhl), Segel wie in Vintage Story (Balken = Bretter)
        yield return R(107, ItemIds.Linen, 1, N(ItemIds.Cordage, 4)); // 107–111 waren 68–72, doppelt mit Trockenmauer und Rüstung
        // (Vintage Story je Satz aus 4 Segeln: 4 Balken, 6 Stöcke, 4 Leinen; große: 8 Balken, 12 Bretter, 8 Leinen; ein Balken zählt wie 4 Bretter)
        yield return Wide(108, ItemIds.Sail, 2, "#_#/###/#_#", (boards, 2), (ItemIds.Linen, 1), (stick, 1), (stick, 1), (stick, 1), (boards, 6), (ItemIds.Linen, 1));
        yield return Wide(109, ItemIds.LargeSail, 1, "##/##", (boards, 5), (ItemIds.Linen, 1), (boards, 6), (ItemIds.Linen, 1));
        // großer Rotor aus Metall (Vintage Story: 4 Stangen, 4 Bänder, 4 Balken)
        yield return Wide(110, BlockIds.WindmillLarge, 1, "###/###/###", (fePlate, 1), (boards, 4), (fePlate, 1), (boards, 4), (fe, 1), (boards, 4), (fePlate, 1), (boards, 4), (fePlate, 1));
        // Mechanikteile wie in Vintage Story (mechpowerblocks.json): Harz und Fett, dazu Hammer und Meißel, bei Getrieben auch die Säge.
        // Das große Zahnrad fasst die vier Teilstücke zusammen (44 Bretter, 48 Stöcke, 8 Harz, eine Achse).
        yield return Carpentry(111, BlockIds.AngledGear, 1, "TT_/#T#/###", true, (stick, 1), (stick, 1), (resin, 1), (BlockIds.Log, 1), (fat, 1));
        yield return Carpentry(112, BlockIds.LargeGear, 1, "TTT/###/##_", true, (boards, 22), (axle, 1), (boards, 22), (stick, 48), (resin, 8));
        yield return Carpentry(113, BlockIds.Brake, 1, "T__/T__/###", false, (BlockIds.Log, 1), (axle, 1), (resin, 2));
        yield return Carpentry(114, BlockIds.Transmission, 1, "TTT/###/##_", true, (BlockIds.AngledGear, 1), (boards, 8), (BlockIds.AngledGear, 1), (resin, 2), (fat, 1));
        yield return Carpentry(115, BlockIds.Clutch, 1, "TTT/###/##_", true, (boards, 8), (AnyLog, 1), (stick, 8), (resin, 2), (fat, 2));
        // Alles bewegt sich, Teil 3 (eigene Erfindung): Verteilergetriebe aus drei Winkelgetrieben im Bretterrahmen
        yield return Wide(128, BlockIds.Distributor, 1, "###/###/###", (boards, 2), (BlockIds.AngledGear, 1), (boards, 2), (ItemIds.Tallow, 1), (BlockIds.AngledGear, 1), (ItemIds.Tallow, 1), (boards, 2), (BlockIds.AngledGear, 1), (boards, 2));
        // Rezept 116 (Mörtel aus Kalk) seit Vintage-Treue 7, Teil 4b entfallen: Mörtel kommt aus dem Fass
        // Vintage-Treue 6, Teil 3: Feuerton wie in Vintage Story (8 Ton und 1 gemahlener gebrannter Feuerstein geben 8)
        yield return R(117, ItemIds.FireClay, 8, N(ItemIds.ClayBall, 8), N(ItemIds.FlintPowder, 1));
        // Vintage-Treue 6, Teil 4: Kleidung aus Rohfell und Leinen, mit Zwirn genäht (gegerbtes Leder gibt es nur für die Lederteile der Rüstung)
        // Fell schneidet man mit dem Messer zu (Vintage Story ebenso); Leinen reißt man. Mengen wie dort bei kleinen Fellen: Mantel und Hose 8, Stiefel 4
        yield return Fur(118, ItemIds.FurHat, 1, 2);
        yield return new(119, new ItemStack(ItemIds.FurCoat, 1), [ItemIds.Hide, ItemIds.Hide, ItemIds.Hide, ItemIds.Cordage, ItemIds.Hide], ToolKind.Knife)
            { Shape = "##T/###", Amounts = [2, 2, 2, 2, 2] };
        yield return new(120, new ItemStack(ItemIds.FurLeggings, 1), [ItemIds.Hide, ItemIds.Hide, ItemIds.Hide, ItemIds.Hide, ItemIds.Cordage, ItemIds.Cordage], ToolKind.Knife)
            { Shape = "#T#/#_#/#_#", Amounts = [2, 2, 2, 2, 1, 1] };
        yield return Fur(121, ItemIds.FurBoots, 4, 1);
        yield return Wide(122, ItemIds.LinenShirt, 1, "##/##/_#", (AnyLinen, 1), (AnyLinen, 1), (AnyLinen, 1), (AnyLinen, 1), (ItemIds.Cordage, 1));
        // Graskleidung nur aus Trockengras (Messer), also lange vor dem Flachs: je Feld zwei, die Form ist der Schnitt
        yield return Woven(780, ItemIds.StrawHat, "_#_/#_#");
        yield return Woven(781, ItemIds.GrassCape, "###/_#_");
        yield return Woven(782, ItemIds.GrassSkirt, "_#_/###");
        yield return Woven(783, ItemIds.GrassSandals, "#_#");
        yield return Wide(784, ItemIds.LinenHood, 1, "##/_#", (AnyLinen, 1), (AnyLinen, 1), (ItemIds.Cordage, 1));
        yield return Fur(785, ItemIds.FurVest, 5, 2); // Vintage Story: 2 kleine Felle und 3 Leder
        yield return Wide(786, ItemIds.LinenTrousers, 1, "###", (AnyLinen, 2), (ItemIds.Cordage, 1), (AnyLinen, 2)); // zwei Beine, dazwischen die Schnur; das Hemd kostet dasselbe
        yield return Wide(787, ItemIds.LinenShoes, 1, "#_#/#_#", (ItemIds.Cordage, 1), (ItemIds.Cordage, 1), (AnyLinen, 1), (AnyLinen, 1));
    }

    public static IReadOnlyList<Recipe> All => All_;

    /// <summary>
    /// Zuerst die Rezepte, die selbst Wismutbronze nennen (sonst nähme ihnen ein Rezept mit Bronze die Zutaten weg), dann die mit Form, dann die mit der größeren Menge: Drei Bretter
    /// als Winkel sind eine Treppe, in jeder anderen Lage eine Rutsche.
    /// </summary>
    private static readonly Recipe[] ShapedFirst = [.. All_.OrderBy(r => WoodRecipes.Is(r.Id) ? 0 : 1) // nur Bretter eines Holzes: vor dem Eichenrezept, das jedes nimmt
        .ThenBy(r => r.Inputs.Any(i => AsBronze(i) != i) ? 0 : 1).ThenBy(r => r.Shape is null).ThenByDescending(r => r.ByAmount ? r.Amounts!.Sum() : 0)]; // größere Menge zuerst, auch über Pakete hinweg

    /// <summary>Wismutbronze taugt, wo ein Rezept Bronze will: Barren, Blech, Nägel und Bänder. Alles andere bleibt, was es ist.</summary>
    private static ushort AsBronze(ushort id) =>
        ToolMaterials.Of(id) is (Metal.BismuthBronze, var part) && part is MaterialPart.Ingot or MaterialPart.Plate ? ToolMaterials.Id(Metal.Bronze, part)
        : Nails.MetalOf(id) == Metal.BismuthBronze ? Nails.Of(Metal.Bronze) : id;

    /// <summary>Das Gegenstück aus Wismutbronze zu einer Zutat aus Bronze, oder 0.</summary>
    private static ushort BismuthFor(ushort want) =>
        ToolMaterials.Of(want) is (Metal.Bronze, var part) && part is MaterialPart.Ingot or MaterialPart.Plate ? ToolMaterials.Id(Metal.BismuthBronze, part)
        : want == Nails.Of(Metal.Bronze) ? Content.ProtectionItems.NailsOf(Metal.BismuthBronze) : (ushort)0;

    public static Recipe? Get(int id) => All_.FirstOrDefault(r => r.Id == id);

    /// <summary>
    /// Woran man ein Rezept im Raster erkennt. Ohne Form zählen nur die Zutaten; mit Form auch, wo sie liegen, auch seitenverkehrt: Silber über Gold ist
    /// die Silberlaterne mit Goldfutter, umgekehrt die Goldlaterne mit Silberfutter.
    /// </summary>
    public static string KeyOf(Recipe r)
    {
        string Laid(bool mirror) => string.Join(",", r.Inputs.Select((input, i) => (Cell: r.SlotOf(i), input))
            .Select(x => (Cell: mirror ? x.Cell / 3 * 3 + 2 - x.Cell % 3 : x.Cell, x.input)).OrderBy(x => x.Cell).Select(x => x.input));
        string inputs = r.Shape is null ? string.Join(",", r.Inputs.OrderBy(i => i)) : Laid(false);
        if (r.Shape is not null && Laid(true) is var turned && string.CompareOrdinal(turned, inputs) < 0) inputs = turned;
        return inputs + "|" + string.Join(",", r.Tools) + "|" + r.Shape + (r.ByAmount ? "|" + string.Join(",", r.Amounts!) : "");
    }

    /// <summary>Prüft beim Start, dass keine zwei Rezepte im Raster gleich aussehen (sonst wäre unklar, was herauskommt).</summary>
    public static void CheckDistinct()
    {
        var seen = new Dictionary<string, int>();
        var ids = new HashSet<int>();
        foreach (var r in All_)
        {
            if (!ids.Add(r.Id)) throw new InvalidOperationException($"Rezeptnummer {r.Id} doppelt");
            if (r.Inputs.Length is 0 || r.Inputs.Length + r.Tools.Length > GridSize)
                throw new InvalidOperationException($"Rezept {r.Id}: {r.Inputs.Length} Zutaten");
            _ = r.Cells; // prüft die Form
            string key = KeyOf(r);
            if (!seen.TryAdd(key, r.Id)) throw new InvalidOperationException($"Rezepte {seen[key]} und {r.Id} haben dieselben Zutaten");
        }
    }

    /// <summary>Welches Rezept passt zum Inhalt des Rasters? Null, wenn keines.</summary>
    public static Recipe? Match(ReadOnlySpan<ItemStack> grid) => Match(grid, out _);

    /// <summary>Wie <see cref="Match(ReadOnlySpan{ItemStack})"/>; <paramref name="toolSlot"/> ist das Feld mit dem Werkzeug (−1: keines).</summary>
    public static Recipe? Match(ReadOnlySpan<ItemStack> grid, out int toolSlot) => Match(grid, out toolSlot, out _);

    /// <summary>Wie oben; <paramref name="take"/> sagt je Rasterfeld, wie viele Stück das Herstellen verbraucht (beim Werkzeug 0).</summary>
    public static Recipe? Match(ReadOnlySpan<ItemStack> grid, out int toolSlot, out int[] take)
    {
        toolSlot = -1;
        take = new int[grid.Length];
        var filled = new List<(int Slot, ushort Id)>();
        for (int i = 0; i < grid.Length; i++)
        {
            if (!grid[i].IsEmpty) filled.Add((i, grid[i].Id));
        }
        if (filled.Count == 0) return null;
        if (Wrapping.Match(grid, take) is { } wrap) return wrap; // Wachstuch: das Ergebnis hängt vom Inhalt ab
        if (ArmorParts.GridRepair(grid, take) is { } mend) return mend; // abgenutztes Rüstungsteil und sein Material
        if (Hardening.GridCoat(grid, take) is { } coat) return coat; // Feuerton auf Kopf oder Klinge vor dem Abschrecken
        foreach (var s in grid)
            if (Larder.IsSeaWater(s)) return null; // Meerwasser ist für den Teig zu salzig
        foreach (var r in ShapedFirst)
        {
            if (r.Inputs.Length + r.Tools.Length != filled.Count) continue;
            if (r.Shape is not null)
            {
                if (MatchShape(r, grid, out toolSlot, take)) return OfWood(r, grid);
                continue;
            }
            var rest = filled;
            var used = new List<int>();
            if (r.Tools.Length > 0)
            {
                foreach (var kind in r.Tools)
                    foreach (var f in filled)
                        if (!used.Contains(f.Slot) && Serves(grid[f.Slot], kind) && !r.Inputs.Contains(f.Id)) { used.Add(f.Slot); break; }
                if (used.Count != r.Tools.Length) continue;
                rest = filled.Where(f => !used.Contains(f.Slot)).ToList();
            }
            if (rest.Select(f => r.Exact || (MeadowItems.InHerbBag(f.Id) || HerbBundles.Binds(f.Id)) && r.Inputs.Contains(f.Id) ? f.Id : Canonical(r.Inputs.Contains(f.Id) ? f.Id : AsBronze(f.Id))).OrderBy(i => i).SequenceEqual(r.Inputs.OrderBy(i => i)))
            {
                toolSlot = used.Count > 0 ? used[0] : -1;
                foreach (var f in rest) take[f.Slot] = 1;
                return OfWood(r, grid);
            }
        }
        return null;
    }

    /// <summary>Bogenholz, der einfache Bogen und Beuten behalten die Holzart dessen, was im Raster liegt.</summary>
    private static Recipe? OfWood(Recipe r, ReadOnlySpan<ItemStack> grid) =>
        Content.ToolHeads.OfHead(r, grid) ?? Bowyer.OfParts(r, grid) ?? HiveItems.OfHive(r, grid);

    /// <summary>
    /// Passt das Raster zur Form des Rezepts? Die Form darf verschoben liegen und (wie in Vintage Story) gespiegelt sein.
    /// </summary>
    private static bool MatchShape(Recipe r, ReadOnlySpan<ItemStack> grid, out int toolSlot, int[] take)
    {
        toolSlot = -1;
        var cells = r.Cells;
        foreach (bool mirror in r.Unmirrored ? new[] { false } : new[] { false, true })
        {
            int[] shaped = cells.Select(c => mirror ? c / 3 * 3 + (2 - c % 3) : c).ToArray();
            int minR = shaped.Min(c => c / 3), minC = shaped.Min(c => c % 3);
            int maxR = shaped.Max(c => c / 3), maxC = shaped.Max(c => c % 3);
            for (int dr = -minR; dr + maxR < 3; dr++)
            for (int dc = -minC; dc + maxC < 3; dc++)
            {
                bool ok = true;
                var used = new bool[grid.Length];
                for (int i = 0; i < shaped.Length && ok; i++)
                {
                    int slot = (shaped[i] / 3 + dr) * 3 + shaped[i] % 3 + dc;
                    used[slot] = true;
                    var s = grid[slot];
                    if (i < r.Inputs.Length) take[slot] = r.Amount(i);
                    if (s.IsEmpty) ok = false;
                    else if (i < r.Inputs.Length) ok = r.Takes(i, s.Id) && s.Count >= r.Amount(i);
                    else ok = Serves(s, r.Tools[i - r.Inputs.Length]);
                }
                for (int g = 0; g < grid.Length && ok; g++)
                    if (!used[g] && !grid[g].IsEmpty) ok = false;
                if (!ok)
                {
                    System.Array.Clear(take);
                    continue;
                }
                if (r.Tool != ToolKind.None)
                {
                    int t = shaped[r.Inputs.Length];
                    toolSlot = (t / 3 + dr) * 3 + t % 3 + dc;
                }
                return true;
            }
        }
        return false;
    }

    // ---------------- Zutaten mit Auswahl (Vintage Story: „soil-*“) ----------------

    /// <summary>Platzhalter „beliebige Erde“ (die mittlere Erde steht für alle Stufen).</summary>
    public static ushort AnySoil => Soil.Dirt(Soil.DefaultTier); // Eigenschaft: die Rezepte oben werden vor den Feldern hier gebaut

    /// <summary>Platzhalter „karge oder mittlere Erde“ (Vintage Story: Güte low oder medium), etwa für helle Lehmziegel.</summary>
    public static ushort PoorSoil => Soil.Dirt(1);

    /// <summary>Platzhalter „beliebiger Stamm“: der Eichenstamm steht für alle Arten (Vintage-Treue 6, Teil 4; Vintage Story: „log-*“).</summary>
    public const ushort AnyLog = BlockIds.Log;

    private static ushort[] Logs => [.. Trees.All.Select(t => t.Log), .. LaidLogs.PeeledItems];

    /// <summary>Ohne Form zählt jeder Stamm als <see cref="AnyLog"/> (Erdsorten brauchen eine Form).</summary>
    private static ushort Canonical(ushort id) => Clays.Of(id) > 0 ? Clays.Base(id) : MoreSands.IsSand(id) ? BlockIds.Sand : MoreSands.IsCleanGravel(id) ? BlockIds.Gravel : Trees.IsLog(id) || LaidLogs.IsPeeled(id) ? AnyLog : Trees.IsPlanks(id) ? AnyPlanks : Boards.Is(id) ? AnyBoard : Nails.Is(id) ? AnyNails : id == ItemIds.CastIronGear ? AnyGear
        : id == ItemIds.RedClayBall ? AnyClay : BerryItems.IsBerry(id) ? AnyBerry : MeadowItems.IsWoundHerb(id) ? MeadowItems.AnyWoundHerb : MeadowItems.Seasons(id) ? MeadowItems.AnySeasoning : id == Content.Chemistry.ChemistryItems.Pelt ? ItemIds.Hide : Ores.MainChunk(id);

    /// <summary>Vintage-Treue 8, Teil 5: Platzhalter „Ton“, der blaue Tonklumpen steht auch für den roten.</summary>
    public const ushort AnyClay = ItemIds.ClayBall;

    /// <summary>Trockenmauer oder Bruchstein (auch je Gestein) oder ein Felsblock beliebiger Art.</summary>
    public const ushort AnyRockWall = BlockIds.DryStoneWall;

    /// <summary>Vintage-Treue 8, Teil 1: Platzhalter „beliebige Bretter“, die Eichenbretter stehen für alle Holzarten.</summary>
    public const ushort AnyPlanks = BlockIds.Planks;

    /// <summary>Platzhalter „beliebiges Brett“: das Eichenbrett steht für alle Holzarten (<see cref="Boards"/>).</summary>
    public const ushort AnyBoard = ItemIds.Board0;

    /// <summary>Platzhalter „Nägel und Bänder“: der Satz aus Kupfer steht für jedes Metall (<see cref="Nails"/>).</summary>
    public const ushort AnyNails = ItemIds.Nails0;

    /// <summary>Platzhalter „Beeren“: die Heidelbeere, die Nummer der alten Beere, steht für jede (<see cref="BerryItems"/>).</summary>
    public const ushort AnyBerry = ItemIds.Berries;

    /// <summary>Platzhalter „Leinen“ für Kleider: gebeiztes Leinen steht für ungefärbtes und gefärbtes; das Kleid bekommt die Farbe (<see cref="Content.Wardrobe.Crafted"/>).</summary>
    public const ushort AnyLinen = ItemIds.MordantLinen;

    /// <summary>Hochofen-Weg B, Teil 3: Das hölzerne Zahnrad steht für jedes Zahnrad, auch das gegossene aus Gusseisen.</summary>
    public const ushort AnyGear = ItemIds.Gear;

    /// <summary>Die Zutaten des ersten Rezepts als Text, für Hilfetexte: Mengen stehen so nur an einer Stelle.</summary>
    public static string CostOf(ushort output) => All_.First(r => r.Output.Id == output).InputText;

    /// <summary>Steht die Zutat für eine Auswahl?</summary>
    public static bool IsGroup(ushort want) => want is ItemIds.Antler or MeadowItems.AnyWoundHerb or MeadowItems.AnySeasoning or BlockIds.Sand or BlockIds.Gravel or BlockIds.OilLamp || want == AnySoil || want == AnyLinen || want == PoorSoil || want == AnyLog || want == AnyGear || want == AnyPlanks || want == AnyBoard || want == AnyClay || want == AnyNails || want == AnyBerry || want == NatureItems.AnyPiece || Ores.IsSharedChunk(want) || Bowyer.IsGroup(want);

    /// <summary>Passt der Gegenstand zur Zutat?</summary>
    public static bool Accepts(ushort want, ushort have) =>
        want == have
        || Clays.Of(have) > 0 && Clays.Base(have) == want // die Öllampe in jeder Tonfarbe
        || want == AnySoil && Soil.IsDirt(have) && Soil.Tier(have) != Soil.MadeTier // Pflanzerde ist zu schade dafür
        || want == PoorSoil && Soil.IsDirt(have) && Soil.Tier(have) is 1 or 2
        || want == AnyLog && Logs.Contains(have)
        || want == AnyGear && have == ItemIds.CastIronGear
        || want == AnyLinen && (have == ItemIds.Linen || DyeItems.KindOf(have) == DyeItemKind.Linen || Content.DyeingIds.IsShadeLinen(have))
        || want == AnyPlanks && Trees.IsPlanks(have)
        || want == AnyBoard && Boards.Is(have)
        || want == AnyNails && Nails.Is(have)
        || want == AnyClay && have == ItemIds.RedClayBall
        || want == AnyRockWall && (BlockRegistry.IsRock(have) || Content.StoneWalls.IsWall(have))
        || want == BlockIds.Sand && MoreSands.IsSand(have) // Sand und Kies jedes Gesteins
        || want == BlockIds.Gravel && MoreSands.IsCleanGravel(have)
        || want == AnyBerry && BerryItems.IsBerry(have)
        || want == NatureItems.AnyPiece && NatureItems.IsPiece(have)
        || want == MeadowItems.AnyWoundHerb && MeadowItems.IsWoundHerb(have)
        || want == MeadowItems.AnySeasoning && MeadowItems.Seasons(have)
        || want == ItemIds.Hide && have == Content.Chemistry.ChemistryItems.Pelt // Paket Chemistry: ein Pelz taugt wie ein Rohfell und verdirbt nicht
        || want == ItemIds.Antler && Content.Animals.AntlerGrowth.Is(have) // jedes Geweih
        || Bowyer.Accepts(want, have)
        || AsBronze(have) == want
        || Ores.IsSharedChunk(want) && Ores.MainChunk(want) == Ores.MainChunk(have); // jedes Erz desselben Metalls

    /// <summary>Alle Gegenstände, die als diese Zutat gelten; <paramref name="exact"/>: nur sie selbst (<see cref="Recipe.Exact"/>).</summary>
    public static IEnumerable<ushort> Variants(ushort want, bool exact = false) =>
        exact ? [want]
        : want == BlockIds.OilLamp ? Clays.Kin(want)
        : want == AnyLog ? Logs
        : want == AnyGear ? [ItemIds.Gear, ItemIds.CastIronGear]
        : want == AnyLinen ? [ItemIds.Linen, .. Dyes.All.Select(ItemIds.LinenOf), ItemIds.MordantLinen, .. Content.Shades.Extra.Skip(1).Select(Content.DyeingIds.LinenOf)]
        : want == AnyPlanks ? Trees.AllPlanks
        : want == AnyBoard ? Boards.All
        : want == AnyNails ? [.. Nails.All, .. Content.ProtectionItems.ExtraNails]
        : want == AnyClay ? [ItemIds.ClayBall, ItemIds.RedClayBall]
        : want == AnyRockWall ? [BlockIds.DryStoneWall, .. Rocks.All, .. MoreRocks.All, Content.OreIds.ObsidianRock, .. Content.StoneWalls.Walls]
        : want == BlockIds.Sand ? MoreSands.Sands
        : want == BlockIds.Gravel ? MoreSands.Gravels
        : want == AnyBerry ? BerryItems.Berries
        : want == NatureItems.AnyPiece ? NatureItems.Pieces
        : want == MeadowItems.AnyWoundHerb ? MeadowItems.AllWoundHerbs
        : want == MeadowItems.AnySeasoning ? MeadowItems.Seasonings
        : want == ItemIds.Hide ? [ItemIds.Hide, Content.Chemistry.ChemistryItems.Pelt]
        : want == ItemIds.Antler ? Content.Animals.AntlerGrowth.Items
        : Ores.IsSharedChunk(want) ? Ores.ChunksLike(want)
        : Bowyer.IsGroup(want) ? [want, Bowyer.Other(want)]
        : BismuthFor(want) is var bismuth and not 0 ? [want, bismuth]
        : IsGroup(want) ? Enumerable.Range(0, Soil.Tiers).Select(Soil.Dirt).Where(d => Accepts(want, d)) : [want];

    public static string IngredientName(ushort want) =>
        want == ItemIds.Antler ? "Geweih (beliebig)" : want == MeadowItems.AnyWoundHerb ? "Wundkraut (beliebig)" : want == MeadowItems.AnySeasoning ? "Würzkraut (beliebig)" :
        want == AnyLinen ? "Leinen (jede Farbe)" : want == AnySoil ? "Erde (beliebig)" : want == BlockIds.Sand ? "Sand (beliebig)" : want == BlockIds.Gravel ? "Kies (beliebig)" : want == AnyRockWall ? "Trockenmauer, Bruchstein oder Fels" : want == PoorSoil ? "Erde (karg oder mittel)" : want == AnyLog ? "Stamm (beliebig)" : want == AnyGear ? "Zahnrad (Holz oder Gusseisen)" : want == AnyPlanks ? "Bretterblock (beliebig)" : want == AnyBoard ? "Brett (beliebig)" : want == AnyNails ? "Nägel und Bänder (beliebig)" : want == AnyClay ? "Ton (blau oder rot)" : want == AnyBerry ? "Beeren (beliebig)" : want == NatureItems.AnyPiece ? "Korallenstück (beliebig)" : want == ItemIds.Hide ? "Rohfell oder Pelz" : Ores.IsSharedChunk(want) ? $"{Ores.ChunkWord(want)} (beliebig)" : Bowyer.IsGroup(want) ? Bowyer.GroupName(want) : ItemRegistry.Get(want).Name;

    /// <summary>Wie viel von der Zutat im Inventar liegt (alle passenden Sorten).</summary>
    public static int CountFor(Inventory inv, ushort want, bool exact = false) => Variants(want, exact).Sum(inv.CountOf);

    /// <summary>Nimmt <paramref name="count"/> Stück einer passenden Sorte (alles dieselbe Sorte); leer, wenn es nicht reicht.</summary>
    public static ItemStack TakeFor(Inventory inv, ushort want, int count, bool exact = false)
    {
        foreach (ushort v in Variants(want, exact))
        {
            if (inv.CountOf(v) < count) continue;
            var got = ItemStack.Empty;
            for (int k = 0; k < count && inv.TakeOneOf(v, out var one); k++)
                got = got.IsEmpty ? one : got.WithCount(got.Count + 1);
            return got;
        }
        return ItemStack.Empty;
    }

    /// <summary>Ein Werkzeug dieser Art zum Zeigen im Rezept (das erste gewohnte in der Gegenstandsliste).</summary>
    public static ushort ExampleTool(ToolKind k) =>
        (ItemRegistry.All.FirstOrDefault(d => d.Tool?.Kind == k && d.Tool.Form == ToolForm.Standard)
         ?? ItemRegistry.All.FirstOrDefault(d => d.Tool?.Kind == k))?.Id ?? 0;

    /// <summary>Name des Werkzeugs in Rezepten.</summary>
    public static string ToolName(ToolKind k) => k switch
    {
        ToolKind.Axe => "Beil",
        ToolKind.Knife => "Messer",
        ToolKind.Hammer => "Hammer",
        ToolKind.GeoHammer => "Geologenhammer",
        Content.OreIds.ProspectingPick => "Prospektierhacke",
        ToolKind.Rammer => "Holzstampfer",
        ToolKind.BenchTool => "Bankwerkzeug",
        ToolKind.Saw => "Säge",
        ToolItems.ShearsKind => "Schere",
        ToolItems.WrenchKind => "Schraubenschlüssel",
        ToolItems.GrunterKind => "Grunzstock",
        Crowbars.Kind => "Brechstange",
        Content.WritingIds.SieveKind => "Sieb",
        ToolKind.Shovel => "Schaufel",
        ToolKind.Chisel => "Meißel",
        ToolKind.Needle => "Nähzeug",
        Content.Wool.WoolTools.Knitting => "Stricknadeln",
        _ => k.ToString(),
    };

    /// <summary>Taugt dieses Stück als das Werkzeug des Rezepts? Sägen können auch Kurbelsäge und Kettensäge (<see cref="Boards.IsSaw(ToolInfo)"/>).</summary>
    public static bool Serves(ItemStack s, ToolKind kind) => Serves(ItemRegistry.Tool(s), kind);

    public static bool Serves(ToolInfo? tool, ToolKind kind) => tool is not null && (tool.Kind == kind && tool.Form is not (ToolForm.HedgeTrimmer or ToolForm.Brushcutter or ToolForm.PowerSpade) || kind == ToolKind.Saw && Boards.IsSaw(tool));

    /// <summary>Hat das Inventar alle Zutaten (und das Werkzeug)?</summary>
    public static bool CanMake(Recipe r, Inventory inv) =>
        r.Inputs.Select((id, i) => (id, n: r.Amount(i))).GroupBy(x => x.id).All(g => CountFor(inv, g.Key, r.Strict(g.Key)) >= g.Sum(x => x.n))
        && r.Tools.All(t => inv.Snapshot().Any(s => Serves(s, t)));

    /// <summary>
    /// Je Werkzeug des Rezepts ein eigenes Feld des Inventars, in der Reihenfolge von <see cref="Recipe.Tools"/>; null, wenn eines fehlt.
    /// </summary>
    public static int[]? ToolsIn(Recipe r, Inventory inv)
    {
        if (r.Tools.Length == 0) return [];
        var all = inv.Snapshot().ToArray();
        var found = new int[r.Tools.Length];
        for (int k = 0; k < found.Length; k++)
        {
            int slot = -1;
            for (int i = 0; i < all.Length && slot < 0; i++)
                if (Serves(all[i], r.Tools[k]) && System.Array.IndexOf(found, i, 0, k) < 0) slot = i;
            if (slot < 0) return null;
            found[k] = slot;
        }
        return found;
    }
}
