using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Fotografieren und Drucken in den Tabellen: Gegenstände, Blöcke, Rezepte, Stapel und Lexikon. Vintage Story hat nichts davon; alle Mengen sind eigene und
/// vorläufig.
/// </summary>
public static class StudioContent
{
    public static IEnumerable<ItemDef> Items()
    {
        static ItemDef I(ushort id, string key, string name, int tile) => new(id, key, name, StudioArt.Tile(tile));
        return
        [
            I(StudioIds.SilverSalt, "studio_silver_salt", "Silbersalz", StudioArt.Powder),
            I(StudioIds.Plate, "studio_plate", "Fotoplatte", StudioArt.Plate),
            I(StudioIds.Exposed, "studio_plate_exposed", "Belichtete Platte", StudioArt.Body),
            I(StudioIds.Negative, "studio_negative", "Negativ", StudioArt.Negative),
            I(StudioIds.Developer, "studio_developer", "Entwickler", StudioArt.Powder),
            I(StudioIds.Fixer, "studio_fixer", "Fixiersalz", StudioArt.Powder),
            I(StudioIds.PhotoPaper, "studio_photo_paper", "Fotopapier", StudioArt.Paper),
            I(StudioIds.Photo, "studio_photo", "Foto", StudioArt.Photo),
            I(StudioIds.InstantCamera, "studio_instant_camera", "Sofortbildkamera", StudioArt.Body),
            I(StudioIds.InstantFilm, "studio_instant_film", "Sofortbildfilm", StudioArt.Film),
            I(StudioIds.Album, "studio_album", "Fotoalbum", StudioArt.Album),
            I(StudioIds.WoodBlock, "studio_wood_block", "Holzstock", StudioArt.Cut),
            I(StudioIds.Woodcut, "studio_woodcut", "Holzschnitt", StudioArt.Cut),
            I(StudioIds.PrintInk, "studio_print_ink", "Druckfarbe", StudioArt.Body),
            I(StudioIds.Type, "studio_type", "Bleilettern", StudioArt.Letters),
            I(StudioIds.Print, "studio_print", "Druck", StudioArt.Print),
            I(StudioIds.Leaflet, "studio_leaflet", "Flugblatt", StudioArt.Text),
            I(StudioIds.PosterPaper, "studio_poster_paper", "Plakatbogen", StudioArt.Paper),
            I(StudioIds.Poster, "studio_poster", "Plakat", StudioArt.Print),
            I(StudioIds.TextPoster, "studio_notice", "Anschlag", StudioArt.Notice),
            I(StudioIds.Map, "studio_map", "Landkarte", StudioArt.Map),
            I(StudioIds.Varnish, "studio_varnish", "Firnis", StudioArt.Powder),
        ];
    }

    public static IEnumerable<BlockDef> Blocks()
    {
        int oak = BlockRegistry.TilePlanks, iron = BlockRegistry.TileIronPlate, paper = StudioArt.Tile(StudioArt.Paper);
        foreach (var k in StudioIds.Kinds)
            for (int n = 0; n < k.Cells * 4; n++)
            {
                var id = (ushort)(k.First + n);
                bool metal = k.Part == StudioPart.RapidPress;
                int tile = metal ? iron : oak;
                yield return new BlockDef(id, n == 0 ? "studio_" + k.Key : $"studio_{k.Key}_{n}", k.Name, RenderKind.Model, k.Part != StudioPart.PlateCamera, metal ? 3 : 1.5f, k.First, tile, tile, tile)
                {
                    Material = metal ? BlockMaterial.Stone : BlockMaterial.Wood, Interactable = true, Box = BoxOf(StudioIds.Of(id)),
                };
            }
        for (int style = 0; style < StudioIds.FrameStyles; style++)
            for (int size = 0; size < StudioIds.FrameSizes; size++)
                for (int f = 0; f < 4; f++)
                {
                    ushort id = StudioIds.Frame(style, size, f), item = StudioIds.Frame(style, size);
                    string key = $"studio_frame_{StudioIds.FrameKeys[style]}_{StudioIds.SizeKeys[size]}";
                    int tile = style == 2 ? iron : oak;
                    yield return new BlockDef(id, f == 0 ? key : $"{key}_{f}", $"{StudioIds.FrameNames[style]} ({StudioIds.SizeNames[size]})", RenderKind.Model, false, 0.4f, item, tile, tile, tile)
                        { Material = BlockMaterial.Wood, Interactable = true, Box = Flat(StudioIds.ShapeOf(id), f) };
                }
        for (int n = 0; n < StudioIds.SheetShapes * 4; n++)
        {
            var id = (ushort)(StudioIds.Sheets + n);
            yield return new BlockDef(id, $"studio_sheet_{n}", n < 8 ? "Angeheftetes Blatt" : "Angeheftetes Plakat", RenderKind.Model, false, 0.2f, BlockIds.Air, paper, paper, paper)
                { Material = BlockMaterial.Plant, Interactable = true, Box = Flat(StudioIds.ShapeOf(id), n & 3) };
        }
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(StudioIds.Filler + f), $"studio_wall_{f}", "Bild an der Wand", RenderKind.Model, false, 0.4f, BlockIds.Air, paper, paper, paper)
                { Material = BlockMaterial.Wood, Interactable = true, Box = Turn((0, 0, 0, 16, 16, 2), f) };
    }

    private static (byte, byte, byte, byte, byte, byte) Turn((int X0, int Y0, int Z0, int X1, int Y1, int Z1) b, int facing)
    {
        for (int f = 0; f < facing; f++) (b.X0, b.Z0, b.X1, b.Z1) = (16 - b.Z1, b.X0, 16 - b.Z0, b.X1);
        return ((byte)b.X0, (byte)b.Y0, (byte)b.Z0, (byte)b.X1, (byte)b.Y1, (byte)b.Z1);
    }

    /// <summary>Anstoßkasten eines Felds; oben sind Kamera und Spindel schmaler.</summary>
    private static (byte, byte, byte, byte, byte, byte) BoxOf(StudioSpot s) => Turn(s.Kind.Part switch
    {
        StudioPart.PlateCamera => s.Row == 0 ? (3, 0, 2, 13, 16, 14) : (3, 0, 0, 13, 15, 14),
        StudioPart.DarkTable => (0, 0, 1, 16, 16, 15),
        StudioPart.ScrewPress => s.Row == 0 ? (0, 0, 0, 16, 16, 16) : (0, 0, 3, 16, 15, 13),
        _ => s.Row == 0 ? (0, 0, 0, 16, 16, 16) : (s.Col == 0 ? 0 : 0, 0, 1, 16, 14, 15),
    }, s.Facing);

    private static (byte, byte, byte, byte, byte, byte) Flat(WallShape s, int facing) =>
        Turn(s is { Wide: 1, High: 1 } ? ((int)s.X0, (int)s.Y0, 0, (int)MathF.Ceiling(s.X1), (int)MathF.Ceiling(s.Y1), 2) : (0, 0, 0, 16, 16, 2), facing);

    // ---------------- Rezepte ----------------

    private const int InkRecipes = StudioIds.FirstRecipe + 40;

    public static IEnumerable<Recipe> Recipes()
    {
        static ushort Good(char c) => c switch
        {
            'b' => Grid.AnyBoard, 'p' => Grid.AnyPlanks, 's' => ItemIds.Stick, 'N' => Grid.AnyNails, 'g' => Grid.AnyGear, 'x' => BlockIds.Axle, 'E' => ItemIds.Leather, 'Z' => ItemIds.Cordage,
            'G' => ItemIds.HideGlue, 'P' => Glazing.Pane, 'S' => StudioIds.SilverSalt, 'q' => WritingIds.Parchment, 'e' => ItemIds.Egg, 'L' => ItemIds.GunLens, 'M' => ItemIds.BrassSheet,
            'C' => ItemIds.CastIronGear, 'I' => ItemIds.IronPlate, 'W' => ItemIds.Screws, 'K' => ItemIds.CircuitBoard, 'R' => ItemIds.DyeOf(Dye.Red), 'O' => ItemIds.LeadIngot, 'B' => ItemIds.OakBark,
            'a' => ItemIds.Potash, 'f' => ChemistryItems.SulfurPowder, 'n' => ItemIds.Salt, 'u' => ItemIds.GoldNugget, 'D' => StudioIds.Developer, 'F' => StudioIds.Fixer, 'H' => StudioIds.PhotoPaper,
            'Y' => EpochIds.Rubber, 'l' => ItemIds.SteelPlate,
            _ => throw new InvalidOperationException($"Studio: Zutat {c}"),
        };
        static Recipe R(int n, ushort item, int count, string lay, ToolKind tool = ToolKind.None) => WoolRecipes.Laid(StudioIds.FirstRecipe + n, new ItemStack(item, count), lay, Good, tool);
        yield return R(0, StudioIds.Plate, 4, "S/G/P4");
        yield return R(1, StudioIds.Developer, 4, "B4/a");
        yield return R(2, StudioIds.Fixer, 4, "fa/n2_");
        yield return R(3, StudioIds.PhotoPaper, 8, "S/e/q8");
        yield return R(4, StudioIds.InstantCamera, 1, "lLl/YKY/WMW");
        yield return R(5, StudioIds.InstantFilm, 1, "DF/H10_");
        yield return R(6, StudioIds.Album, 1, "EZE/_q8_");
        yield return R(7, StudioIds.WoodBlock, 2, "bGb/");
        yield return R(8, StudioIds.Type, 1, "TO2/_b", ToolKind.Chisel);
        yield return R(9, StudioIds.PosterPaper, 2, "q4/G/q4");
        yield return R(10, StudioIds.Item(StudioPart.PlateCamera), 1, "bEb/LMP/sss");
        yield return R(11, StudioIds.Item(StudioPart.DarkTable), 1, "MLR/PMP/pNp");
        yield return R(12, StudioIds.Item(StudioPart.ScrewPress), 1, "pxp/pIp/pNp");
        yield return R(13, StudioIds.Item(StudioPart.RapidPress), 1, "I4xI4/C2W4C2/I4gI4");
        for (int size = 0; size < StudioIds.FrameSizes; size++)
        {
            // Die Größen unterscheiden sich in der Form, nicht nur in der Menge: 4, 12 und 24 Bretter
            static string Lay(int size, char c, char middle) => size switch { 0 => $"_{c}_/{c}{middle}{c}/_{c}_", 1 => $"{c}2_{c}2/{c}2{middle}{c}2/{c}2_{c}2", _ => $"{c}6_{c}6/_{middle}_/{c}6_{c}6" };
            int n = size == 0 ? 1 : size * 3;
            yield return R(20 + size, StudioIds.Frame(0, size), 1, Lay(size, 'b', 'N'));
            yield return WoolRecipes.Laid(StudioIds.FirstRecipe + 23 + size, new ItemStack(StudioIds.Frame(1, size), 1), $"u{n}/b", c => c == 'b' ? StudioIds.Frame(0, size) : Good(c));
            yield return R(26 + size, StudioIds.Frame(2, size), 1, Lay(size, 'I', 'W'));
        }
        foreach (var dye in Dyes.All) // ein Topf je Farbe; Schwarz ist die gewöhnliche und trägt keine
            yield return new Recipe(InkRecipes + (int)dye, new ItemStack(StudioIds.PrintInk, 1) { Hue = dye == Dye.Black ? (byte)0 : (byte)((int)dye + 1) }, [StudioIds.Varnish, ItemIds.DyeOf(dye)]);
    }

    /// <summary>Silbersalz aus Silber und Schwefelsäure, Firnis aus Leinöl und Harz.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ChemistryItems.AcidLiquid, OreIds.SilverNugget, 2, 0, StudioIds.SilverSalt, 2, Hours: 6),
        new(ItemIds.LinseedOil, ItemIds.Resin, 1, 0, StudioIds.Varnish, 2, Hours: 12),
    ];

    public static IEnumerable<ProcessRecipe> Processes()
    {
        const ContainerKind works = StudioIds.WorksKind;
        string camera = StudioIds.Kind(StudioPart.PlateCamera).Name, table = StudioIds.Kind(StudioPart.DarkTable).Name, press = StudioIds.Kind(StudioPart.ScrewPress).Name;
        ProcessRecipe At(string place, string deed, ushort from, ushort to, ushort needs, string note, int give = 1) => new(works, from, to, 1, give, needs, note, Place: place, Deed: deed);
        yield return At(camera, "fotografieren", StudioIds.Plate, StudioIds.Exposed, 0, "Durch den Sucher sehen und auslösen");
        yield return At(table, "entwickeln", StudioIds.Exposed, StudioIds.Negative, StudioIds.Developer, $"Im Dunkeln, dazu Fixiersalz; {StudioWorks.DevelopSeconds:0} Sekunden");
        yield return At(table, "vergrößern", StudioIds.PhotoPaper, StudioIds.Photo, StudioIds.Negative, $"Im Dunkeln, dazu Entwickler und Fixiersalz; {StudioWorks.EnlargeSeconds:0} Sekunden");
        yield return new ProcessRecipe(works, StudioIds.InstantFilm, StudioIds.Photo, 1, StudioIds.FilmShots, StudioIds.InstantCamera, "Ein Film reicht für zehn Bilder", Place: "In der Hand", Deed: "fotografieren");
        yield return new ProcessRecipe(works, StudioIds.WoodBlock, StudioIds.Woodcut, Needs: ItemIds.FlintKnife, Note: "Mit Messer oder Meißel im Gepäck", Place: "In der Hand", Deed: "schneiden");
        yield return new ProcessRecipe(works, WritingIds.Parchment, StudioIds.Map, Needs: WritingIds.InkAndQuill, Note: "Im Fenster der Karte; die Tinte in der Nebenhand", Place: "In der Hand", Deed: "zeichnen");
        yield return At(press, "drucken", WritingIds.Parchment, StudioIds.Print, StudioIds.Woodcut, "Dazu Druckfarbe; auch von einer Landkarte, in der Schnellpresse auch von einem Foto");
        yield return At(press, "drucken", StudioIds.PosterPaper, StudioIds.Poster, StudioIds.Woodcut, "Dazu Druckfarbe; auch von einer Landkarte, in der Schnellpresse auch von einem Foto");
        yield return At(press, "drucken", WritingIds.Parchment, StudioIds.Leaflet, StudioIds.Type, "Dazu ein signierter Text und Druckfarbe");
        yield return At(press, "drucken", StudioIds.PosterPaper, StudioIds.TextPoster, StudioIds.Type, "Dazu ein signierter Text und Druckfarbe");
    }

    // ---------------- Stapel ----------------

    public static IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [StudioIds.InstantCamera, StudioIds.Album, .. StudioIds.Kinds.Select(k => k.First)]),
        (4, [StudioIds.Type]),
        (8, [StudioIds.InstantFilm, StudioIds.PrintInk, StudioIds.WoodBlock, StudioIds.Woodcut]),
        (16, [StudioIds.Plate, StudioIds.Exposed, StudioIds.Negative, StudioIds.Varnish, .. Enumerable.Range(0, StudioIds.FrameStyles * StudioIds.FrameSizes).Select(n => (ushort)(StudioIds.Frames + n * 4))]),
        (32, [StudioIds.PhotoPaper, StudioIds.Photo, StudioIds.Print, StudioIds.Leaflet, StudioIds.PosterPaper, StudioIds.Poster, StudioIds.TextPoster, StudioIds.Map, StudioIds.Developer, StudioIds.Fixer]),
    ];

    public static IEnumerable<ushort> WholeStacks() => [StudioIds.SilverSalt];

    // ---------------- Lexikon ----------------

    public static string? Source(ushort id) => id switch
    {
        StudioIds.SilverSalt => "Silberbrocken im Fass in Schwefelsäure lösen, sechs Stunden. Es macht Platten und Papier lichtempfindlich",
        StudioIds.Plate => "Vier Glasscheiben mit Silbersalz in Leim begossen; kommt in die Plattenkamera",
        StudioIds.Exposed => "Aus der Plattenkamera. Am Tisch in der Dunkelkammer wird daraus ein Negativ",
        StudioIds.Negative => "Entwickelte Platte, hell und dunkel vertauscht. Davon macht der Vergrößerer beliebig viele Abzüge",
        StudioIds.Developer => "Eichenrinde und Pottasche; holt das Bild aus Platte und Papier",
        StudioIds.Fixer => "Schwefelpulver, Pottasche und Salz; danach schadet dem Bild kein Licht mehr",
        StudioIds.PhotoPaper => "Acht Pergament mit Ei und Silbersalz bestrichen",
        StudioIds.Photo => "Abzug eines Negativs oder aus der Sofortbildkamera; zum Ansehen, Rahmen, Anheften und Einkleben",
        StudioIds.InstantCamera => "Stahlblech, Linse, Platine, Gummi, Messingblech und Schrauben; nimmt auf, was im Sucher steht, und gibt das Bild gleich heraus",
        StudioIds.InstantFilm => "Zehn Blatt Fotopapier mit Entwickler und Fixiersalz in einer Packung: zehn Bilder",
        StudioIds.Album => $"Leder, Zwirn und acht Pergament; fasst {PictureStore.AlbumPages} Bilder",
        StudioIds.WoodBlock => "Zwei Bretter zu einer glatten Platte verleimt. Mit Messer oder Meißel schneidet man ein Bild hinein",
        StudioIds.Woodcut => "Geschnittener Holzstock; was stehen blieb, druckt",
        StudioIds.PrintInk => $"Firnis und Farbpulver. Ein Topf reicht für {StudioWorks.SheetsPerInk} Blatt",
        StudioIds.Type => "Mit dem Meißel aus zwei Bleibarren geschnitten, dazu ein Brett als Kasten; nutzt sich nicht ab",
        StudioIds.Print => "Auf Pergament gedruckt, von Holzschnitt, Landkarte oder Foto",
        StudioIds.Leaflet => "Die erste Seite eines signierten Textes, auf Pergament gedruckt",
        StudioIds.PosterPaper => "Acht Pergament zu zwei großen Bogen verleimt",
        StudioIds.Poster => "Ein Bild, groß auf einen Plakatbogen gedruckt; drei Blöcke breit, zwei hoch",
        StudioIds.TextPoster => "Ein Text, groß auf einen Plakatbogen gedruckt; zwei Blöcke breit, drei hoch",
        StudioIds.Map => "Im Kartenfenster auf ein leeres Pergament gezeichnet, mit Tinte und Feder in der Nebenhand",
        StudioIds.Varnish => "Harz in Leinöl, einen halben Tag im Fass; mit Farbpulver wird daraus Druckfarbe",
        _ when StudioIds.ItemOf(id) is var item and not 0 => StudioIds.IsFrame(item) ? FrameSource(item) : StudioIds.Of(item).Kind.Part switch
        {
            StudioPart.PlateCamera => "Kamera aus Holz und Messing mit Balgen, auf drei Beinen. Nimmt eine Platte auf, das Bild wird braun",
            StudioPart.DarkTable => "Tisch mit zwei Bädern, roter Lampe und Vergrößerer. Gearbeitet wird nur, wo es dunkel ist",
            StudioPart.ScrewPress => "Druckt von Hand: Vorlage, Papier und Farbe einlegen, dann mit leerer Hand gedrückt halten",
            _ => $"Druckt an der Welle, bis zu {StudioWorks.RapidPace:0}-mal so schnell wie von Hand. Trichter und Greifer legen Papier und Farbe nach",
        },
        _ => null,
    };

    private static string FrameSource(ushort id)
    {
        string size = StudioIds.FrameSize(id) switch { 0 => "einen Block groß", 1 => "zwei mal zwei Blöcke", _ => "drei Blöcke breit und zwei hoch, auch für Plakate" };
        return StudioIds.FrameStyle(id) switch { 0 => $"Aus Brettern; {size}", 1 => $"Holzrahmen, mit Gold belegt; {size}", _ => $"Aus Eisenblech; {size}" };
    }

    public static bool Explains(ushort id) => StudioIds.ItemOf(id) == id && StudioIds.IsWorks(id) || id is StudioIds.InstantCamera or StudioIds.Album or StudioIds.WoodBlock;

    public static IEnumerable<LexiconPage> Pages()
    {
        ushort camera = StudioIds.Item(StudioPart.PlateCamera), table = StudioIds.Item(StudioPart.DarkTable), press = StudioIds.Item(StudioPart.ScrewPress), rapid = StudioIds.Item(StudioPart.RapidPress);
        ushort[] frames = [.. Enumerable.Range(0, StudioIds.FrameStyles * StudioIds.FrameSizes).Select(n => (ushort)(StudioIds.Frames + n * 4))];
        yield return new LexiconPage("guide:fotografie", Lexicon.Craft, "Fotografieren",
            LexiconPart.Text("Ein Foto zeigt, was beim Auslösen wirklich im Sucher stand: die Landschaft, das Haus, wer davor steht. Jedes Bild gehört zur Welt, alle Mitspieler sehen es."),
            LexiconPart.Heading("Die Plattenkamera"),
            LexiconPart.List(
                "Die Kamera steht auf drei Beinen und braucht zwei Blöcke Höhe. Ihr Objektiv zeigt von dir weg.",
                "Fotoplatte in die Hand und Rechtsklick legt sie ein. Mit leerer Hand siehst du durch den Sucher.",
                "Die Maus schwenkt die Kamera ein Stück, das Mausrad holt heran. Linksklick löst aus, Rechtsklick geht zurück.",
                "Danach die belichtete Platte mit leerer Hand herausnehmen."),
            LexiconPart.Heading("In der Dunkelkammer"),
            LexiconPart.Text("Am Dunkelkammertisch muss es dunkel sein: kein Tageslicht, keine Fackel. Die rote Lampe des Tischs schadet nicht. Jeder Gang braucht einen Teil Entwickler und einen Teil Fixiersalz."),
            LexiconPart.List(
                "Belichtete Platte, Entwickler und Fixiersalz auflegen, dann mit leerer Hand gedrückt halten: Im Bad erscheint das Negativ.",
                "Fotopapier dazu und weiter gedrückt halten: Jedes Blatt wird ein Foto und trocknet an der Leine.",
                "Rechtsklick mit leerer Hand nimmt Fertiges ab, mit Umschalt auch alles andere."),
            LexiconPart.Heading("Die Sofortbildkamera"),
            LexiconPart.Text($"Sie passt in die Hand: Ein Film reicht für {StudioIds.FilmShots} farbige Bilder, sie kommen gleich ins Gepäck. Ist er leer, nimmt Rechtsklick den nächsten aus dem Gepäck."),
            LexiconPart.Heading("Was man mit Bildern macht"),
            LexiconPart.List(
                "Rechtsklick hält ein Bild groß vor Augen. Mit Tinte und Feder in der Nebenhand bekommt es einen Titel.",
                "Rechtsklick auf einen Rahmen setzt es ein, mit Umschalt und leerer Hand kommt es wieder heraus.",
                "Umschalt und Rechtsklick auf eine Wand heftet es dort mit Nägeln an.",
                "Im Fotoalbum ist Platz für " + PictureStore.AlbumPages + " Bilder."),
            LexiconPart.Show([camera, table, StudioIds.InstantCamera, StudioIds.Photo, StudioIds.Album, .. frames]),
            LexiconPart.Recipes(camera, table, StudioIds.Plate, StudioIds.PhotoPaper, StudioIds.Developer, StudioIds.Fixer, StudioIds.SilverSalt, StudioIds.InstantCamera, StudioIds.InstantFilm, StudioIds.Album),
            LexiconPart.See("guide:drucken"))
        {
            About = [camera, table, StudioIds.SilverSalt, StudioIds.Plate, StudioIds.Exposed, StudioIds.Negative, StudioIds.Developer, StudioIds.Fixer, StudioIds.PhotoPaper, StudioIds.Photo,
                StudioIds.InstantCamera, StudioIds.InstantFilm, StudioIds.Album, .. frames],
        };
        yield return new LexiconPage("guide:drucken", Lexicon.Craft, "Drucken",
            LexiconPart.Text("Eine Presse macht aus einer Vorlage viele gleiche Blätter. Sie braucht Druckfarbe, für Texte auch Bleilettern; beides legt man mit Rechtsklick ein."),
            LexiconPart.Table(
                "Vorlage|Auf Pergament|Auf Plakatbogen",
                "Signierter Text|Flugblatt (erste Seite)|Anschlag",
                "Signiertes Buch|in leere Bücher: ein Exemplar|nicht möglich",
                "Holzschnitt, Landkarte|Druck|Plakat",
                "Foto (nur Schnellpresse)|Druck|Plakat"),
            LexiconPart.Heading("Von Hand und mit Kraft"),
            LexiconPart.List(
                "An der Spindelpresse mit leerer Hand gedrückt halten: Farbe auftragen, Karren einfahren, zudrehen, Blatt abheben.",
                $"Die Schnellpresse läuft an einer Welle durch ihren Fuß. Sie druckt, solange Papier und Farbe da sind, und ist bei voller Kraft {StudioWorks.RapidPace:0}-mal so schnell.",
                $"Ein Topf Farbe reicht für {StudioWorks.SheetsPerInk} Blatt; ein Plakat zählt doppelt, ein Buch vierfach. Jeder Druck hat eine Farbe.",
                "Mit Umschalt und leerer Hand nimmt man Vorlage, Papier und Farbe wieder heraus."),
            LexiconPart.Heading("Holzschnitt"),
            LexiconPart.Text("Mit einem Holzstock in der Hand und Messer oder Meißel im Gepäck öffnet Rechtsklick das Schnittbild. Was stehen bleibt, druckt; das Spiel zeigt es gleich richtig herum. Ein Foto im Gepäck lässt sich als Vorlage übertragen."),
            LexiconPart.Heading("Landkarte"),
            LexiconPart.Text("Mit leerem Pergament in der Hand und dem Schreibzeug in der Nebenhand zeichnet ein Knopf im Kartenfenster den sichtbaren Ausschnitt ab."),
            LexiconPart.Heading("Aufhängen"),
            LexiconPart.Text("Umschalt und Rechtsklick heftet Blätter und Plakate an eine feste Wand. Ein Plakat braucht drei Blöcke Breite und zwei Höhe, ein Anschlag zwei Breite und drei Höhe."),
            LexiconPart.Show(press, rapid, StudioIds.WoodBlock, StudioIds.Woodcut, StudioIds.Type, StudioIds.PrintInk, StudioIds.Print, StudioIds.Leaflet, StudioIds.Poster, StudioIds.TextPoster, StudioIds.Map),
            LexiconPart.Recipes(press, rapid, StudioIds.Varnish, StudioIds.PrintInk, StudioIds.Type, StudioIds.WoodBlock, StudioIds.PosterPaper),
            LexiconPart.See("guide:schreiben", "guide:fotografie"))
        {
            About = [press, rapid, StudioIds.WoodBlock, StudioIds.Woodcut, StudioIds.PrintInk, StudioIds.Varnish, StudioIds.Type, StudioIds.Print, StudioIds.Leaflet, StudioIds.PosterPaper, StudioIds.Poster,
                StudioIds.TextPoster, StudioIds.Map],
        };
    }
}
