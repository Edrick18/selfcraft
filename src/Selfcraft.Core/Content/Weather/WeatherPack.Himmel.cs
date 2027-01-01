using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Vom Spieler: Er hat die leere Sternkarte in der Hand lange genug gezeichnet.</summary>
public sealed record DrawStarMapMsg : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Weather;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { }
}

// Gruppe „Himmel“ im Paket Weather: Sandsturm (Besen, Staubbrille, Sandlagen), Ebbe und Flut (Funde im Watt), Sterne (Fernrohr, Sternkarte). Kennungen in SkyIds
public sealed partial class WeatherPack
{
    /// <summary>Eigene Werkzeugart: fegt Sand und dünnen Schnee.</summary>
    public const ToolKind BroomKind = ShovelKind + 1;

    public const int BroomDurability = 250;

    public const int TileBroom = 3, TileWorm = 4, TileChart = 5, TileMap = 6, TileLens = 7, TilesAll = 8;

    private static readonly System.Lazy<byte[]> BroomPicture = new(() => TextureAtlas.ToolIconRgba(SkyIds.Broom, 0));
    private static readonly System.Lazy<byte[]> MapPicture = new(DrawMap);

    private static (byte, byte, byte, byte) SkyTexel(int index, int x, int y)
    {
        int n = Noise(x, y, index);
        (int r, int g, int b) c;
        switch (index)
        {
            case TileBroom or TileMap:
            {
                var picture = (index == TileBroom ? BroomPicture : MapPicture).Value;
                int at = (y * TextureAtlas.TileSize + x) * 4;
                return (picture[at], picture[at + 1], picture[at + 2], picture[at + 3]);
            }
            case TileWorm: // der Wurm im Fach, von oben
            {
                double along = (x - 4) / 24.0, mid = 16 + System.Math.Sin(along * 7.5) * 6, wide = along is < 0 or > 1 ? 0 : 1.6 + 1.6 * System.Math.Sin(along * System.Math.PI);
                double off = System.Math.Abs(y - mid);
                if (off > wide) return (0, 0, 0, 0);
                c = Tone(176 - (x % 4 == 0 ? 34 : 0), 96 - (x % 4 == 0 ? 22 : 0), 82, (int)(18 - off * 14) + n);
                break;
            }
            case TileChart: // Pergament mit Gradkreis, noch ohne Sterne
            {
                c = Sheet(x, y, n);
                double d = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5));
                if (System.Math.Abs(d - 13) < 0.55 || System.Math.Abs(d - 7) < 0.45 && (x + y) % 3 != 0) c = (112, 86, 56);
                break;
            }
            default: // Linse: dunkles Glas mit hellem Schein
            {
                double d = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5)), glint = System.Math.Max(0, 1 - System.Math.Sqrt((x - 10) * (x - 10) + (y - 9) * (y - 9)) / 7);
                c = d > 14.5 ? Tone(150, 116, 52, n) : Tone(34 + (int)(150 * glint), 58 + (int)(150 * glint), 96 + (int)(130 * glint), n / 2);
                break;
            }
        }
        return ((byte)c.r, (byte)c.g, (byte)c.b, 255);
    }

    private static (int, int, int) Sheet(int x, int y, int n) => Tone(214, 192, 148, n - (x is 0 or 31 || y is 0 or 31 ? 26 : 0) + Noise(x / 5, y / 5, 21));

    /// <summary>Die gemalte Sternkarte: die Bilder rund um den Nagel, mit ihren Linien; aus denselben Sternen wie am Himmel (<see cref="Stars"/>).</summary>
    private static byte[] DrawMap()
    {
        const int size = TextureAtlas.TileSize;
        var c = new double[size * size * 3];
        void Mix(int x, int y, double r, double g, double b, double a)
        {
            if (x < 0 || y < 0 || x >= size || y >= size) return;
            int at = (y * size + x) * 3;
            (c[at], c[at + 1], c[at + 2]) = (c[at] + (r - c[at]) * a, c[at + 1] + (g - c[at + 1]) * a, c[at + 2] + (b - c[at + 2]) * a);
        }
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var (r, g, b) = Sheet(x, y, Noise(x, y, TileMap));
            double d = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5));
            Mix(x, y, r, g, b, 1);
            if (d < 14) Mix(x, y, 24 + Noise(x / 4, y / 4, 3), 34, 74, 1);
            if (System.Math.Abs(d - 14) < 0.6) Mix(x, y, 150, 112, 52, 1);
        }
        (double X, double Y) On((double X, double Y, double Z) s)
        {
            double far = System.Math.Acos(System.Math.Clamp(s.Z, -1, 1)) / (System.Math.PI / 180 * 66) * 14, a = System.Math.Atan2(s.Y, s.X);
            return (15.5 + far * System.Math.Cos(a), 15.5 + far * System.Math.Sin(a));
        }
        bool In((double X, double Y) p) => (p.X - 15.5) * (p.X - 15.5) + (p.Y - 15.5) * (p.Y - 15.5) < 13 * 13;
        foreach (var f in Stars.Figures.Where(f => f.Middle.Z > 0.65)) // mehr wird auf so wenigen Bildpunkten nur ein Gewimmel
        {
            foreach (var (a, b) in f.Lines)
            {
                var (p, q) = (On((Stars.All[a].X, Stars.All[a].Y, Stars.All[a].Z)), On((Stars.All[b].X, Stars.All[b].Y, Stars.All[b].Z)));
                if (!In(p) || !In(q)) continue;
                for (int k = 0; k <= 12; k++) Mix((int)System.Math.Round(p.X + (q.X - p.X) * k / 12), (int)System.Math.Round(p.Y + (q.Y - p.Y) * k / 12), 74, 98, 156, 0.55);
            }
            foreach (int m in f.Members)
                if (On((Stars.All[m].X, Stars.All[m].Y, Stars.All[m].Z)) is var p && In(p)) Mix((int)System.Math.Round(p.X), (int)System.Math.Round(p.Y), 250, 240, 205, 0.45 + 0.5 * Stars.All[m].Light);
        }
        var rgba = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++)
            (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = ((byte)System.Math.Clamp(c[i * 3], 0, 255), (byte)System.Math.Clamp(c[i * 3 + 1], 0, 255), (byte)System.Math.Clamp(c[i * 3 + 2], 0, 255), 255);
        return rgba;
    }

    // ---------------- Gegenstände, Blöcke, Rezepte ----------------

    private IEnumerable<ItemDef> SkyItems() =>
    [
        new(SkyIds.Broom, "besom", "Besen", FirstTile + TileBroom, Tool: new ToolInfo(BroomKind, 1f, BroomDurability, 0.5f)),
        .. Wardrobe.Defs(DustClothes.Ids),
        new(SkyIds.Lugworm, "lugworm", "Wattwurm", FirstTile + TileWorm),
        new(SkyIds.BlankChart, "blank_star_chart", "Leere Sternkarte", FirstTile + TileChart),
    ];

    private IEnumerable<BlockDef> SkyBlocks()
    {
        const int sand = BlockRegistry.TileSand;
        foreach (bool deep in new[] { false, true })
            yield return new BlockDef(deep ? SkyIds.DeepDrift : SkyIds.Drift, deep ? "sand_drift_deep" : "sand_drift", "Angewehter Sand", RenderKind.Model, false, 0.15f, BlockIds.Air, sand, sand, sand)
            {
                Material = BlockMaterial.Soil, Box = (0, 0, 0, 16, (byte)(deep ? 3 : 1), 16), Replaceable = true, NeedsSupport = true,
            };
        (ushort Id, string Key, string Name, int Tile, byte High)[] finds =
        [
            (SkyIds.LugCast, "lugworm_casts", "Wattwurmhäufchen", sand, 3), (SkyIds.Cockles, "cockles", "Herzmuscheln", sand, 3), (SkyIds.Wrack, "wrack_line", "Spülsaum", sand, 4),
        ];
        foreach (var f in finds)
            yield return new BlockDef(f.Id, f.Key, f.Name, RenderKind.Model, false, 0.3f, BlockIds.Air, f.Tile, f.Tile, f.Tile)
            {
                Material = f.Id == SkyIds.Wrack ? BlockMaterial.Plant : BlockMaterial.Soil, LightOpacity = BlockDef.WaterOpacity, NeedsSupport = true, Box = (1, 0, 1, 15, f.High, 15),
            };
        int brass = BlockRegistry.TileTransBrass, map = FirstTile + TileMap;
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(SkyIds.Telescope + f), $"telescope_{f}", "Fernrohr auf Stativ", RenderKind.Model, true, 1.2f, SkyIds.Telescope, brass, brass, brass)
                { Material = BlockMaterial.Wood, NeedsSupport = true, Interactable = true, Box = (3, 0, 3, 13, 16, 13) };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(SkyIds.StarMap + f), $"star_map_{f}", "Sternkarte", RenderKind.Model, false, 0.3f, SkyIds.StarMap, map, map, map)
                { Material = BlockMaterial.None, Interactable = true, Box = f switch { 0 => (0, 1, 0, 16, 15, 1), 1 => (15, 1, 0, 16, 15, 16), 2 => (0, 1, 15, 16, 15, 16), _ => (0, 1, 0, 1, 15, 16) } };
    }

    private static IEnumerable<Recipe> SkyRecipes()
    {
        const int r = SkyIds.FirstRecipe;
        yield return new(r, new ItemStack(SkyIds.Broom, 1), [ItemIds.Stick, ItemIds.Cordage, ItemIds.DryGrass]) { Shape = "#/#/#", Amounts = [1, 1, 4] };
        yield return new(r + 1, new ItemStack(SkyIds.SandGoggles, 1), [ItemIds.Glass, ItemIds.Leather, ItemIds.Glass, ItemIds.Cordage], ToolKind.Knife) { Shape = "###/T#_" };
        yield return new(r + 2, new ItemStack(SkyIds.BlankChart, 1), [ItemIds.Stick, WritingIds.Parchment, ItemIds.Charcoal, ItemIds.Stick]) { Shape = "#_/##/#_" };
        yield return new(r + 3, new ItemStack(SkyIds.Telescope, 1), [ItemIds.GunLens, ItemIds.BronzePlate, ItemIds.Leather, ItemIds.Stick, ItemIds.Stick, ItemIds.Stick])
            { Shape = "###/###", Amounts = [2, 2, 1, 2, 2, 2] };
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(16, [SkyIds.BlankChart, SkyIds.StarMap]), (4, [SkyIds.Telescope])];

    // ---------------- Texte ----------------

    private static string? SkySource(ushort id) => SkyIds.ItemOf(id) switch
    {
        SkyIds.Broom => "Rechtsklick auf angewehten Sand oder eine dünne Schneedecke fegt beides im Umkreis eines Blocks weg.",
        SkyIds.SandGoggles => "Im Gesicht getragen siehst du im Sandsturm weiter und kommst gegen den Wind besser voran.",
        SkyIds.Lugworm => "Aus den gekringelten Häufchen, die die Ebbe im Watt freilegt. Ein Köder wie der Regenwurm.",
        SkyIds.BlankChart => "In einer klaren Nacht unter freiem Himmel die rechte Maustaste halten: Dann zeichnest du die Sternbilder ein.",
        SkyIds.StarMap => "Zeigt den Himmel, wie er gerade steht, mit Namen und Himmelsrichtungen. Kommt an eine Wand oder bleibt in der Hand, Rechtsklick in die Luft öffnet sie.",
        SkyIds.Telescope => "Rechtsklick schaut hindurch: Mit dem Mausrad holst du Mond, Wandelsterne und ferne Küsten heran.",
        SkyIds.Drift => "Bleibt nach einem Sandsturm auf Wegen und an Wänden liegen. Ein Besen fegt ihn weg, sonst trägt ihn der Wind in ein, zwei Tagen wieder fort.",
        SkyIds.LugCast or SkyIds.Cockles or SkyIds.Wrack => "Liegt bei Ebbe im Watt. Was niemand aufhebt, nimmt die Flut wieder mit.",
        _ => null,
    };

    private static IEnumerable<LexiconPage> SkyPages()
    {
        yield return new LexiconPage("guide:sandsturm", Lexicon.World, "Sandsturm",
            LexiconPart.Text("In der Wüste und der trockenen Steppe bringt eine Wetterfront meist Sand statt Regen. Du siehst ihn kommen: Am Horizont steht eine gelbe Wand, und der Wind frischt auf."),
            LexiconPart.Heading("Im Sturm"),
            LexiconPart.List("Die Sicht reicht nur wenige Blöcke weit.", "Gegen den Wind kommst du langsamer voran, mit ihm nicht.",
                "Ohne Tuch vor dem Mund hustest du, und nach einer Weile schadet dir der Staub."),
            LexiconPart.Heading("Was hilft"),
            LexiconPart.List("Ein Gesichtstuch, eine Maske, ein Schal oder ein Halstuch hält den Staub ab.", "Eine Brille schützt die Augen: Du siehst weiter.",
                $"Unter einem Dach oder bis zu {Sandstorms.Lee} Blöcke hinter einer Wand ist es ruhig."),
            LexiconPart.Recipes(SkyIds.SandGoggles),
            LexiconPart.Heading("Danach"),
            LexiconPart.Text("Auf Wegen, Plätzen und an Mauern liegt dünner Sand. Er verschüttet nichts und verweht in ein, zwei Tagen wieder. Wer nicht warten will, nimmt den Besen."),
            LexiconPart.Recipes(SkyIds.Broom),
            LexiconPart.See("guide:wetter", "guide:schnee"));
        yield return new LexiconPage("guide:gezeiten", Lexicon.World, "Ebbe und Flut",
            LexiconPart.Text("Das Meer steigt und fällt zweimal am Tag, mit dem Mond jeden Tag etwas später. Bei Flut steht es am höchsten, bei Ebbe bis zu 2 Blöcke tiefer. Höher als die Küste, die du kennst, steigt es nie."),
            LexiconPart.List("Bei Vollmond und Neumond ist der Unterschied am größten, bei Halbmond am kleinsten.", "Flüsse und Seen bleiben, wie sie sind, und ein Kanal vom Meer her wird zum Land hin ruhiger.",
                "Wo das Meer zufriert, hält auch die Ebbe still.", "Boote sinken und steigen mit. Was im Flachen ankert, liegt bei Ebbe trocken."),
            LexiconPart.Heading("Im Watt"),
            LexiconPart.Text("Die Ebbe legt an flachen Küsten einen Streifen Meeresgrund frei. Dort sitzen Seesterne und Miesmuscheln, Krebse laufen umher, und hier und da liegt etwas im Schlick."),
            LexiconPart.List("Gekringelte Häufchen: Darunter sitzen Wattwürmer, ein guter Köder.", "Herzmuscheln: Muschelfleisch, manchmal Kalk.", "Spülsaum: Tang, Stöcke und hin und wieder ein Brett, eine Schnur oder eine Feder."),
            LexiconPart.Show(SkyIds.Lugworm, ItemIds.RawMussel),
            LexiconPart.See("guide:gewaesser", "guide:angeln", "guide:boote"));
        yield return new LexiconPage("guide:sterne", Lexicon.World, "Sternhimmel",
            LexiconPart.Text("In klaren Nächten stehen feste Sternbilder am Himmel. Sie ziehen in jeder Nacht von Osten nach Westen, und mit den Jahreszeiten kommen andere herauf."),
            LexiconPart.Heading("Den Weg finden"),
            LexiconPart.Text("Ein heller Stern wandert nie: der Nagel, die Nabe des Mühlrads. Unter ihm liegt Norden. Je weiter du nach Norden reist, desto höher steht er, am Äquator liegt er auf dem Horizont."),
            LexiconPart.Heading("Was es zu sehen gibt"),
            LexiconPart.Table(["Sternbild|Woran du es erkennst", .. Stars.Figures.Select(f => f.Name + "|" + f.Shows)]),
            LexiconPart.List("Vier Wandelsterne: die Botin, das Rostauge, der Alte und der Ringträger", "Die Milchstraße, am dichtesten über der Laterne",
                "Sternschnuppen, im Hochsommer und gegen Jahresende besonders viele"),
            LexiconPart.Heading("Sternkarte und Fernrohr"),
            LexiconPart.Recipes(SkyIds.BlankChart, SkyIds.Telescope),
            LexiconPart.Show(SkyIds.StarMap),
            LexiconPart.See("guide:wetter", "guide:karte"));
    }

    // ---------------- Nachrichten ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind == DrawStarMapMsg.Number ? new DrawStarMapMsg() : null;

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is DrawStarMapMsg) server.DrawStarMap(player);
    }

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.SkyItem(id);

    /// <summary>Was ein Fund im Watt hergibt (<see cref="BlockDrops"/>).</summary>
    public static List<ItemStack>? Roll(ushort block, System.Random rng)
    {
        var list = new List<ItemStack>();
        void Add(ushort item, int n) { if (n > 0) list.Add(new ItemStack(item, n)); }
        switch (block)
        {
            case SkyIds.LugCast: Add(SkyIds.Lugworm, 1 + rng.Next(2)); return list;
            case SkyIds.Cockles: Add(ItemIds.RawMussel, 1 + rng.Next(2)); Add(ItemIds.Lime, rng.Next(3) == 0 ? 1 : 0); return list;
            case SkyIds.Wrack:
                Add(ItemIds.Stick, 1 + rng.Next(2));
                Add(BlockIds.Kelp, rng.Next(2));
                int luck = rng.Next(8);
                if (luck == 0) Add(ItemIds.Cordage, 1);
                else if (luck == 1) Add(ItemIds.Board0, 1);
                else if (luck == 2) Add(ItemIds.Feather, 1);
                return list;
            default: return null;
        }
    }
}
