using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket 9 „Kleidung und Rüstung“ (docs/BEREICHE.md, items.md 3.1, 3.2, 4.1–4.4, mechaniken.md 2.4): Handschuhe und Fäustlinge, Parka und
/// Pelzmantel als Überzieher, Umhang, Poncho und Pelzüberwurf, Gesichtsschutz, Bärenpelze samt Bärenfell- und Holzrüstung im Baukasten,
/// Kleidung, die sich beim Tragen abnutzt und geflickt wird. Die Teile der Holz- und Fellrüstung melden <see cref="ArmorParts"/>-Regeln.
/// </summary>
public sealed partial class ClothingPack : ContentPack
{
    public override ContentId Id => ContentId.Clothing;

    /// <summary>Ein Kleidungsstück mit seiner Haltbarkeit (voll getragen 1296 Spielstunden); die Wärme steht in <see cref="Garments.Insulation"/>.</summary>
    private static ItemDef Garment(ushort id, string key, string name, ArmorPiece piece, int durability, int tile) =>
        new(id, key, name, F.Tile(tile), Armor: new ArmorInfo(piece, 0, durability, Garments.Insulation[id].Cold, Garments.Insulation[id].Heat));

    private static (ushort Pelt, ushort Piece, string Key, string Name, int Tile)[] Bears =>
    [
        (ItemIds.BrownBearPelt, ItemIds.BrownBearPiece, "brown_bear", "Braunbär", F.BrownPelt),
        (ItemIds.BlackBearPelt, ItemIds.BlackBearPiece, "black_bear", "Schwarzbär", F.BlackPelt),
        (ItemIds.PolarBearPelt, ItemIds.PolarBearPiece, "polar_bear", "Eisbär", F.PolarPelt),
    ];

    /// <summary>So viele Fellstücke gibt ein Pelz.</summary>
    public const int PiecesPerPelt = 4;

    public override IEnumerable<ItemDef> Items()
    {
        yield return Garment(ItemIds.LeatherGloves, "leather_gloves", "Lederhandschuhe", ArmorPiece.Chest, 300, F.Glove);
        yield return Garment(ItemIds.FurMittens, "fur_mittens", "Fellfäustlinge", ArmorPiece.Chest, 400, F.PadFur);
        yield return Garment(ItemIds.Parka, "parka", "Parka", ArmorPiece.Chest, 500, F.Parka);
        yield return Garment(ItemIds.LinenCape, "linen_cape", "Leinenumhang", ArmorPiece.Chest, 300, F.Hood);
        yield return Garment(ItemIds.Poncho, "poncho", "Poncho", ArmorPiece.Chest, 300, F.Poncho);
        yield return Garment(ItemIds.FurWrap, "fur_wrap", "Pelzüberwurf", ArmorPiece.Chest, 400, F.PadFur);
        yield return Garment(ItemIds.FaceCloth, "face_cloth", "Gesichtstuch", ArmorPiece.Helmet, 200, F.Linen);
        yield return Garment(ItemIds.SnowMask, "snow_mask", "Schneemaske", ArmorPiece.Helmet, 200, F.MaskWood);
        foreach (var bear in Bears)
        {
            yield return new ItemDef(bear.Pelt, bear.Key + "_pelt", bear.Name + "enpelz", F.Tile(bear.Tile));
            yield return new ItemDef(bear.Piece, bear.Key + "_piece", bear.Name + "enfellstück", F.Tile(bear.Tile));
        }
        foreach (var def in ArmorParts.PartDefs(i => ArmorParts.IdAt(i) is >= ItemIds.ClothingParts and < MetalItems.First && !ArmorParts.IsLate(ArmorParts.Info(ArmorParts.IdAt(i))!.Stuff))) yield return def;
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
        [(8, [ItemIds.BrownBearPelt, ItemIds.BlackBearPelt, ItemIds.PolarBearPelt]), (1, [.. Wardrobe.Ids.Where(id => Wardrobe.Info(id)!.Durability == 0)])]; // Gürtel und Anstecker einzeln

    public override IEnumerable<ushort> WholeStacks() => [ItemIds.BrownBearPiece, ItemIds.BlackBearPiece, ItemIds.PolarBearPiece];

    public override IEnumerable<Recipe> Recipes()
    {
        ushort cord = ItemIds.Cordage, leather = ItemIds.Leather, linen = ItemIds.Linen, anyLinen = Selfcraft.Core.Items.Recipes.AnyLinen, hide = ItemIds.Hide;
        int n = FirstRecipe;
        static Recipe Shaped(int id, ushort output, string shape, params (ushort Item, int Count)[] cells) =>
            new(id, new ItemStack(output, 1), [.. cells.Select(c => c.Item)]) { Shape = shape, Amounts = [.. cells.Select(c => c.Count)] };

        // Hände: Leder und Zwirn; Fäustlinge aus Rohfell (Vintage Story: zwei kleine Felle)
        yield return Shaped(n++, ItemIds.LeatherGloves, "#_#/#_#", (leather, 3), (leather, 3), (cord, 1), (cord, 1));
        yield return Shaped(n++, ItemIds.FurMittens, "#_#/#_#", (hide, 2), (hide, 2), (cord, 1), (cord, 1));
        // Mantel: Parka aus Fellen, Leder innen (Vintage Story: die wärmste Überschicht)
        yield return Shaped(n++, ItemIds.Parka, "###/#_#", (hide, 3), (leather, 3), (hide, 3), (cord, 2), (cord, 2));
        // Schulter
        yield return Shaped(n++, ItemIds.LinenCape, "_#_/###", (cord, 1), (anyLinen, 2), (anyLinen, 2), (anyLinen, 2));
        yield return Shaped(n++, ItemIds.Poncho, "#_#/_#_/#_#", (linen, 1), (linen, 1), (cord, 2), (linen, 1), (linen, 1));
        yield return Shaped(n++, ItemIds.FurWrap, "###/_#_", (hide, 2), (hide, 2), (hide, 2), (cord, 1));
        // Gesicht: ein Tuch mit Band (schräg übereck); die Maske aus Birkenholz mit Sehschlitzen
        yield return Shaped(n++, ItemIds.FaceCloth, "#_/_#", (cord, 1), (anyLinen, 1));
        yield return new Recipe(n++, new ItemStack(ItemIds.SnowMask, 1), [World.BlockIds.BirchLog, ItemIds.LinenOf(World.Dye.Red)]) { Shape = "##", Exact = true };

        // Bärenpelz zuschneiden
        foreach (var bear in Bears)
            yield return new Recipe(n++, new ItemStack(bear.Piece, PiecesPerPelt), [bear.Pelt], ToolKind.Knife) { Shape = "T#" };

        var spots = Spots;
        n = FirstRecipe + 30;
        // Holzlamellen kosten wie in Vintage Story Brennholz, Felle und Harz (Kopf 5/2/1, Rumpf 14/4/1, Beine 10/4/1): auf Helm, Brust, Unterarmen, Oberschenkeln
        // und Schienbeinen bindet Rohfell statt Zwirn, je ein Klumpen Harz kommt in Helm, Brust und Oberschenkel
        foreach (var s in spots)
        {
            bool pelt = s.Spot is ArmorSpot.Helm or ArmorSpot.Chest or ArmorSpot.Forearms or ArmorSpot.Thighs or ArmorSpot.Shins;
            string lay = s.Spot switch { ArmorSpot.Helm => "_M_/zrz", ArmorSpot.Chest => "zrz/_M_", ArmorSpot.Thighs => "Mz/zr", _ => s.Lay };
            int wood = s.Spot switch { ArmorSpot.Helm => 5, ArmorSpot.Shins => 4, _ => s.Wood };
            yield return Laid(n++, ArmorParts.Id(s.Spot, ArmorForm.Lamellar, ArmorStuff.Wood), lay, ('M', ItemIds.Firewood, wood), ('z', pelt ? hide : cord, 1), ('r', ItemIds.Resin, 1));
        }
        // der Behelfspanzer wie in Vintage Story: mit dem Messer zurechtgeschnitten, 9 Trockengras als Unterlage, 3 Seile, 14 Brennholz
        ushort fw = ItemIds.Firewood;
        yield return new Recipe(n++, new ItemStack(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Makeshift, ArmorStuff.Wood), 1),
            [ItemIds.DryGrass, ItemIds.Rope, fw, fw, fw, fw, fw, fw], ToolKind.Knife) { Shape = "#T#/###/###", Amounts = [9, 3, 2, 3, 2, 2, 3, 2] };
        n = FirstRecipe + 50;
        var stuffs = ArmorParts.NorthernBears; // Panda und Sonnenbär: Paket Wildlife
        for (int bear = 0; bear < stuffs.Length; bear++)
        {
            foreach (var r in PeltRecipes(n, stuffs[bear], Bears[bear].Piece)) yield return r;
            n += spots.Length;
        }
    }

    /// <summary>Die Rüstungsteile: je Stelle dieselbe Lage wie bei Polster und Leder, mit Zwirn; dazu Brennholz und Fellstücke je Stelle.</summary>
    private static readonly (ArmorSpot Spot, string Lay, int Wood, int Pieces)[] Spots =
    [
        (ArmorSpot.Helm, "_M_/z_z", 4, 4),
        (ArmorSpot.Chest, "z_z/_M_", 8, 4),
        (ArmorSpot.Shoulders, "zMz", 2, 1),
        (ArmorSpot.UpperArms, "M/z/z", 2, 1),
        (ArmorSpot.Forearms, "z__/_M_/__z", 2, 1),
        (ArmorSpot.Thighs, "Mz/z_", 4, 2),
        (ArmorSpot.Knees, "z_/_M/z_", 2, 1),
        (ArmorSpot.Shins, "M_/z_/_z", 3, 1),
    ];

    private static Recipe Laid(int id, ushort part, string lay, params (char Mark, ushort Item, int Count)[] goods)
    {
        var cells = lay.Where(char.IsLetter).Select(c => goods.Single(g => g.Mark == c)).ToArray();
        return new(id, new ItemStack(part, 1), [.. cells.Select(c => c.Item)])
        {
            Shape = string.Concat(lay.Select(c => char.IsLetter(c) ? '#' : c)),
            Amounts = cells.All(c => c.Count == 1) ? null : [.. cells.Select(c => c.Count)],
        };
    }

    /// <summary>Fellrüstung aus den Fellstücken eines Bären, acht Rezepte ab <paramref name="first"/>. Haube und Harnisch brauchen Knochen als Halt (Vintage Story).</summary>
    internal static IEnumerable<Recipe> PeltRecipes(int first, ArmorStuff stuff, ushort piece)
    {
        foreach (var s in Spots)
        {
            string lay = s.Spot == ArmorSpot.Helm ? "_M_/b_z" : s.Spot == ArmorSpot.Chest ? "bMb/z_z" : s.Lay;
            yield return Laid(first++, ArmorParts.Id(s.Spot, ArmorForm.Pelt, stuff), lay, ('M', piece, s.Pieces), ('z', ItemIds.Cordage, 1), ('b', ItemIds.Bone, 1));
        }
    }

    public override string? Source(ushort id) => id switch
    {
        ItemIds.BrownBearPelt => "Beim Zerlegen eines erlegten Braunbären (mit dem Messer am Kadaver)",
        ItemIds.BlackBearPelt => "Beim Zerlegen eines erlegten Schwarzbären (mit dem Messer am Kadaver)",
        ItemIds.PolarBearPelt => "Beim Zerlegen eines erlegten Eisbären (mit dem Messer am Kadaver)",
        ItemIds.LeatherGloves => "Aus gegerbtem Leder und Zwirn. Wärmt wenig, aber die Hände bleiben frei von Kälte",
        ItemIds.FurMittens => "Aus Rohfell und Zwirn: die warmen Fäustlinge für den Winter",
        ItemIds.Parka => "Die wärmste Überschicht, über Hemd und unter der Rüstung",
        ItemIds.LinenCape => "Ein Umhang für die Schulter, über Kleidung und Rüstung",
        ItemIds.Poncho => "Ein gewebtes Tuch mit Kopfloch für die Schulter",
        ItemIds.FurWrap => "Ein dicker Pelz um die Schultern: wärmt stark",
        ItemIds.FaceCloth => "Ein Tuch vor Mund und Nase gegen Kälte",
        ItemIds.SnowMask => "Eine Maske aus Birkenholz mit Sehschlitzen, darunter ein Tuch",
        ItemIds.BrownBearPiece or ItemIds.BlackBearPiece or ItemIds.PolarBearPiece => "Aus einem Bärenpelz mit dem Messer zugeschnitten; daraus werden Rüstungsteile",
        _ => Wardrobe.Source(id),
    };

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return WardrobePage();
        ushort[] garments =
        [
            ItemIds.LeatherGloves, ItemIds.FurMittens, ItemIds.Parka, ItemIds.FurCoat, ItemIds.LinenCape, ItemIds.GrassCape, ItemIds.Poncho,
            ItemIds.FurWrap, ItemIds.FaceCloth, ItemIds.SnowMask,
        ];
        var rows = garments.Select(id => (Id: id, A: ItemRegistry.Armor(id)!))
            .Select(g => string.Join("|", ItemRegistry.Get(g.Id).Name, ArmorRules.SlotName(ArmorRules.SlotOf(g.Id)), $"{g.A.Warmth:0.##} °C", WearRules.Lasts(g.A.Durability)))
            .Prepend("Stück|Feld|wärmt|Haltbarkeit").ToArray();
        ArmorSpot[] spots = [.. System.Enum.GetValues<ArmorSpot>().Where(s => !ArmorParts.OnHelm(s))];
        ushort makeshift = ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Makeshift, ArmorStuff.Wood);
        ushort[] wood = [makeshift, .. spots.Select(s => ArmorParts.Id(s, ArmorForm.Lamellar, ArmorStuff.Wood))];
        ushort[] pelt = [.. spots.Select(s => ArmorParts.Id(s, ArmorForm.Pelt, ArmorStuff.BrownBear))];
        var armorRows = new[] { (ArmorForm.Makeshift, ArmorStuff.Wood), (ArmorForm.Lamellar, ArmorStuff.Wood) }
            .Concat(ArmorParts.Bears.Select(b => (ArmorForm.Pelt, b)))
            .Select(a => (Form: a.Item1, Stuff: a.Item2, Guard: ArmorParts.GuardOf(a.Item1, a.Item2)))
            .Select(a => $"{ArmorParts.StuffName(a.Stuff)}, {ArmorParts.FormName(a.Form)}|{ArmorParts.Protection(a.Form, a.Stuff) * 100:0} %|{a.Guard.Level}|"
                + $"{WearRules.Lasts(ArmorParts.Durability(a.Form, a.Stuff))}")
            .Prepend("Rüstung|Schutz|Schutzstufe|Treffer je Teil").ToArray();

        yield return new LexiconPage("guide:kleidung", Lexicon.Craft, "Kleidung, Flicken und Fellrüstung",
        [
            LexiconPart.Text("Kleidung hat neun Felder im Charakterfenster (~character~): Kopf, Oberkörper, Gürtel, Beine, Füße, Hände, Mantel, Schulter und Gesicht; dazu kommt Schmuck an Hals, Handgelenk und Brust. "
                + "Der Mantel kommt über das Hemd, der Umhang oder Überwurf über Kleidung und Rüstung."),
            LexiconPart.Table(rows),
            LexiconPart.Recipes(garments),
            LexiconPart.Heading("Abnutzung"),
            LexiconPart.List(
                $"Getragene Kleidung wird mit der Zeit fadenscheinig: nach {Garments.WearHours:0} Spielstunden ist sie ganz abgetragen. Treffer nutzen sie zusätzlich ab.",
                "Bis sie halb abgenutzt ist, wärmt sie voll, danach immer weniger; Imkerkleidung hält dann auch weniger Stiche ab.",
                "Kleidung zerfällt nie: Auch ein Fetzen lässt sich noch flicken."),
            LexiconPart.Heading("Flicken"),
            LexiconPart.Text($"Mit dem Flickzeug am Mauszeiger auf das Kleidungsstück klicken, im Inventar oder am Körper; es wird dabei verbraucht. Nähzeug bessert den Zustand um "
                + $"{Garments.MendShare * 100:0} % aus, Leinen um {Garments.MendStrength(ItemIds.Linen) * 100:0} %, Flachszwirn um {Garments.MendStrength(ItemIds.Cordage) * 100:0} %. "
                + "Rüstung flickt man weiter am Rüstungsständer."),
            LexiconPart.Recipes(ItemIds.SewingKit),
            LexiconPart.Heading("Holz und Bärenfell"),
            LexiconPart.Text("Der Behelfspanzer aus Holzscheiten, Trockengras und Zwirn ist die erste Rüstung, Holzlamellen decken alle Stellen. Beim Zerlegen eines "
                + $"erwachsenen Bären fällt ein Pelz an; mit dem Messer wird er zu {PiecesPerPelt} Fellstücken, daraus näht man die Teile der Fellrüstung. Fellteile "
                + "und Behelfspanzer brauchen kein Polster darunter, Holzlamellen schon. Fellrüstung wärmt."),
            LexiconPart.Table(armorRows),
            LexiconPart.Recipes([.. wood, ItemIds.BrownBearPiece, .. pelt]),
            LexiconPart.See("guide:garderobe", "guide:ruestung", "guide:wetter"),
        ],
            [.. garments, ItemIds.BrownBearPelt, ItemIds.BlackBearPelt, ItemIds.PolarBearPelt, ItemIds.PandaPelt, ItemIds.SunBearPelt,
                ItemIds.BrownBearPiece, ItemIds.BlackBearPiece, ItemIds.PolarBearPiece, ItemIds.PandaPiece, ItemIds.SunBearPiece]);
    }

    public override bool Explains(ushort id) => Garments.NewSlot(id) is not null || id is >= ItemIds.BrownBearPiece and <= ItemIds.PolarBearPiece;

    public override void Tick(GameServer server) => server.ClothingTick();

}
