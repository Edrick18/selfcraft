using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Weather (10): Wetter und Wege: Schneeschichten (<see cref="SnowLayers"/>), Schneeschaufel, Schneeblock, Steinweg und Holzwege
/// (<see cref="Paths"/>). Baulisten: mechaniken.md E, items.md 1.9. Die Nässe steht bei den Körperregeln. Bereiche in docs/BEREICHE.md.
/// </summary>
public sealed partial class WeatherPack : ContentPack
{
    public override ContentId Id => ContentId.Weather;

    public const ushort Shovel = (ushort)(ItemIds.SecondRowFrom + (int)ContentId.Weather * ContentPacks.ItemsPerPack);

    /// <summary>Eigene Werkzeugart: schiebt Schnee, gräbt aber keine Erde.</summary>
    public const ToolKind ShovelKind = (ToolKind)(ContentPacks.ToolKindsFrom + (int)ContentId.Weather * ContentPacks.ToolKindsPerPack);

    public const int ShovelDurability = 1000;

    public const int ShovelRecipe = 12000, StonePathRecipe = 12001, WoodPathRecipe = 12002;

    /// <summary>Holzarten in der Reihenfolge von <see cref="Trees.AllPlanks"/> (Kennwort, Name im Holzweg).</summary>
    private static (string Key, string Name)[] Woods =>
    [
        ("oak", "Eichenholz"), ("birch", "Birkenholz"), ("pine", "Kiefernholz"), ("maple", "Ahornholz"), ("larch", "Lärchenholz"),
        ("walnut", "Walnussholz"), ("acacia", "Akazienholz"), ("bald_cypress", "Sumpfzypressenholz"), ("redwood", "Mammutbaumholz"),
        ("kapok", "Kapokholz"), ("ebony", "Ebenholz"), ("purpleheart", "Purpurherzholz"), (WoodVariants.KeyOfWood(WoodVariants.Aged), WoodVariants.NameOfWood(WoodVariants.Aged)),
    ];

    // ---------------- Kacheln ----------------

    public const int TilePathTop = 0, TilePathSide = 1, TileShovel = 2;

    /// <summary>Oberseite des Steinwegs.</summary>
    public static int PathTile => ContentPacks.Of(ContentId.Weather).FirstTile + TilePathTop;

    public override int TileCount => TilesAll; // ab TileBroom die Gruppe „Himmel“ (WeatherPack.Himmel.cs)

    /// <summary>
    /// Das Bild der Schaufel, aus ihrem Körper gezeichnet. Ein Werkzeug braucht dafür eine eigene Kachel: Was auf seiner Kachel steht, wird mit
    /// seinem Bild übermalt (TextureAtlas.Hunt.cs, ToolIcons), auch auf Blöcken, die dieselbe benutzen.
    /// </summary>
    private static readonly System.Lazy<byte[]> ShovelPicture = new(() => TextureAtlas.ToolIconRgba(Shovel, 0));

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index >= TileBroom) return SkyTexel(index, x, y);
        if (index == TileShovel)
        {
            var picture = ShovelPicture.Value;
            int at = (y * TextureAtlas.TileSize + x) * 4;
            return (picture[at], picture[at + 1], picture[at + 2], picture[at + 3]);
        }
        int n = Noise(x, y, index);
        (int r, int g, int b) c;
        // Oben Steine in Erde, an der Seite eine Lage davon über der Erde
        if (index == TilePathSide && y >= 7) c = Tone(112, 80, 52, n * 2 + (Noise(x / 3, y / 3, 5) > 5 ? 18 : 0));
        else
        {
            var (stone, gap, lit) = Cobble(x, y);
            c = gap ? Tone(96, 72, 50, n * 2) : Tone(138, 132, 122, Noise(stone, 1, 7) + n / 2 + (lit ? 9 : -5));
        }
        return ((byte)c.r, (byte)c.g, (byte)c.b, 255);
    }

    /// <summary>Stein an der Stelle: je Feld von 8 × 8 einer, versetzt; dazwischen die Fuge. Die Kachel schließt an sich selbst an.</summary>
    private static (int Stone, bool Gap, bool Lit) Cobble(int x, int y)
    {
        double first = double.MaxValue, second = double.MaxValue, cx = 0, cy = 0;
        int stone = 0;
        for (int gy = y / 8 - 1; gy <= y / 8 + 1; gy++)
        for (int gx = x / 8 - 1; gx <= x / 8 + 1; gx++)
        {
            int wide = Meshing.TextureAtlas.DrawnWide / 8, high = Meshing.TextureAtlas.DrawnHigh / 8; // im großen Bild schließt es erst dort wieder an
            int key = (gy + high) % high * wide + (gx + wide) % wide;
            double px = gx * 8 + 4 + Noise(key, 3, 11) * 0.35, py = gy * 8 + 4 + Noise(key, 5, 13) * 0.35;
            double d = System.Math.Sqrt((x + 0.5 - px) * (x + 0.5 - px) + (y + 0.5 - py) * (y + 0.5 - py));
            if (d < first) (second, first, stone, cx, cy) = (first, d, key, px, py);
            else if (d < second) second = d;
        }
        return (stone, second - first < 1.4, x + y < cx + cy);
    }

    private static int Noise(int x, int y, int seed) => (int)((uint)(x * 73856093 ^ y * 19349663 ^ (seed + 3) * 83492791) >> 7) % 15 - 7;

    private static (int, int, int) Tone(int r, int g, int b, int add) =>
        (System.Math.Clamp(r + add, 0, 255), System.Math.Clamp(g + add, 0, 255), System.Math.Clamp(b + add, 0, 255));

    // ---------------- Gegenstände, Blöcke, Rezepte ----------------

    public override IEnumerable<ItemDef> Items() =>
    [
        new(Shovel, "snow_shovel", "Schneeschaufel", FirstTile + TileShovel, Tool: new ToolInfo(ShovelKind, 1f, ShovelDurability, 0.5f)),
        .. SkyItems(),
    ];

    public override IEnumerable<BlockDef> Blocks()
    {
        const int snow = BlockRegistry.TileSnow;
        for (int layers = 2; layers <= SnowLayers.Max; layers++)
            yield return new BlockDef(SnowLayers.Block(layers), $"snow_layer_{layers}", "Schneedecke", RenderKind.Model, false, 0.1f * layers, BlockIds.Air, snow, snow, snow)
            {
                Material = BlockMaterial.Soil, Box = (0, 0, 0, 16, (byte)(layers * 2), 16), Replaceable = true, NeedsSupport = true,
            };
        yield return new BlockDef(SnowLayers.SnowBlock, "snow_block", "Schneeblock", RenderKind.Opaque, true, 3.5f / 3, SnowLayers.SnowBlock, snow, snow, snow)
            { Material = BlockMaterial.Soil };
        int top = FirstTile + TilePathTop, side = FirstTile + TilePathSide;
        yield return new BlockDef(Paths.Stone, "stone_path", "Steinweg", RenderKind.Opaque, true, 1.2f, Paths.Stone, top, side, side)
            { Material = BlockMaterial.Stone, ItemTile = top };
        for (int wood = 0; wood < Paths.Woods; wood++)
            foreach (var path in PathsOf(wood)) yield return path;
        foreach (var sky in SkyBlocks()) yield return sky;
    }

    private static IEnumerable<BlockDef> PathsOf(int wood)
    {
        var (key, name) = Woods[wood];
        int tile = BuildBlocks.PlanksTile(wood);
        foreach (bool turned in new[] { false, true })
            yield return new BlockDef(Paths.Wood(wood, turned), turned ? $"{key}_path_turned" : $"{key}_path", $"Holzweg aus {name}", RenderKind.Model, false, 0.5f,
                Paths.Wood(wood), tile, tile, tile)
            {
                Material = BlockMaterial.Wood, Box = (0, 0, 0, 16, 1, 16), NeedsSupport = true, ItemTile = tile,
            };
    }

    /// <summary>Der Holzweg aus alten Brettern; er steht außerhalb des Pakets hinter den übrigen Stücken daraus (<see cref="WoodVariants.OldEnd"/>).</summary>
    internal static IEnumerable<BlockDef> AgedPaths() => PathsOf(WoodVariants.Aged);

    /// <summary>Holzwege stapeln wie in Vintage Story zu 64.</summary>
    public override IEnumerable<ushort> WholeStacks() => Enumerable.Range(0, Paths.Woods).Append(WoodVariants.Aged).Select(wood => Paths.Wood(wood)).Append(SkyIds.Lugworm);

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort board = global::Selfcraft.Core.Items.Recipes.AnyBoard;
        // Vintage Story: fünf Bretter, Stiel über dem Blatt
        yield return new(ShovelRecipe, new ItemStack(Shovel, 1), [board, board, board, board, board]) { Shape = "_#_/_#_/###" };
        // Vintage Story: vier Steine und eine Erde geben einen Steinweg
        yield return new(StonePathRecipe, new ItemStack(Paths.Stone, 1), [ItemIds.StoneChunk, global::Selfcraft.Core.Items.Recipes.AnySoil]) { Shape = "#/#", Amounts = [4, 1] };
        // Vintage Story: Säge und zwei Bretter geben einen Holzweg
        for (int wood = 0; wood < Paths.Woods; wood++)
            yield return new(WoodPathRecipe + wood, new ItemStack(Paths.Wood(wood), 1), [(ushort)(ItemIds.Board0 + wood)], ToolKind.Saw)
                { Shape = "T#", Amounts = [2], Exact = true };
        foreach (var sky in SkyRecipes()) yield return sky;
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id)
    {
        if (SnowLayers.Deep(id)) return [new ModelBox(0, 0, 0, 16, SnowLayers.Of(id) * 2, 16, BlockRegistry.TileSnow)];
        return Paths.IsWood(id) ? PathModel(id) : Models.SkyBlock(id);
    }

    internal static IReadOnlyList<ModelBox> PathModel(ushort id)
    {
        var plank = new ModelBox(0, 0, 0, 16, 1, 16, BuildBlocks.PlanksTile(Paths.WoodOf(id)));
        return [Paths.IsTurned(id) ? plank with { RotY = 90, Ox = 8, Oz = 8 } : plank];
    }

    // ---------------- Texte ----------------

    internal const string WoodPathText = "Auf ihm läufst du 12 % schneller. Die Bohlen liegen quer zu der Richtung, in die du beim Setzen schaust.";

    public override string? Source(ushort id) =>
        id == Shovel ? "Linksklick oder Rechtsklick auf Schnee schiebt ihn einen Block weit vor dir her, statt ihn zu zerstören. Wo sich acht Schichten häufen, wird ein Schneeblock daraus."
        : id == SnowLayers.SnowBlock ? $"Entsteht, wo die Schneeschaufel acht Schichten zusammenschiebt. Von Hand abgebaut bleibt er ein Block, eine Schaufel holt {SnowLayers.Full * IceItems.SnowPerLayer} Schnee heraus."
        : id == Paths.Stone ? "Auf ihm läufst du 30 % schneller, auch auf Treppen und Halbblöcken daraus."
        : Paths.IsWood(id) ? WoodPathText
        : SkySource(id);

    public override bool Explains(ushort id) => id == Shovel || id == SnowLayers.SnowBlock || id == Paths.Stone || Paths.IsWood(id) || id is SkyIds.Broom or SkyIds.SandGoggles or SkyIds.BlankChart or SkyIds.StarMap or SkyIds.Telescope;

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:schnee", Lexicon.World, "Schnee und Wege",
            LexiconPart.Text("Wo es schneit, wächst der Schnee auf bis zu drei Schichten, auf Laub und Dächern bleibt es bei einer. Er deckt Gras und Blumen zu und taut bei Wärme Schicht für Schicht wieder ab."),
            LexiconPart.Heading("Durch den Schnee"),
            LexiconPart.List("Jede Schicht bremst dich um 5 %, die Tiere ebenso.", "Ab der zweiten Schicht stehst du ein wenig über dem Boden.", "Auf einem Schneeblock läufst du wie auf festem Grund."),
            LexiconPart.Heading("Schneeschaufel"),
            LexiconPart.Text("Sie schiebt den Schnee einen Block weit vor dir her, statt ihn zu zerstören. Ist dort kein Platz, weicht er zur Seite aus. Aus acht Schichten wird ein Schneeblock. Was unter dem Schnee wuchs, kommt wieder hervor."),
            LexiconPart.Recipes(Shovel),
            LexiconPart.Heading("Schneeblock"),
            LexiconPart.Text("Von Hand abgebaut bleibt er ein Block, mit einer Schaufel gibt er seinen Schnee her. Er taut nicht."),
            LexiconPart.Show(SnowLayers.SnowBlock),
            LexiconPart.Heading("Wege"),
            LexiconPart.List("Steinweg: 30 % schneller, auch als Treppe und Halbblock.",
                "Holzweg aus jedem Holz: 12 % schneller. Schnee bleibt auf ihm nicht liegen.",
                "Schneller auf Wegen macht nicht hungriger."),
            LexiconPart.Recipes(Paths.Stone, Paths.Wood(0)),
            LexiconPart.See("guide:wetter", "guide:eis"));
        foreach (var sky in SkyPages()) yield return sky;
    }

    // ---------------- Server ----------------

    public override void Tick(GameServer server)
    {
        server.TickSnowCleanup();
        server.TickShore();
    }

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) =>
        server.UseSnowShovel(player, pos, block, sneak) || server.UseBroom(player, pos, sneak);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveSnow();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadSnow(data);
}
