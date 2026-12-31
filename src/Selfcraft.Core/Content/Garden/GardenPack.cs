using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Garden (29): Zement und Beton samt Schalung, Asphalt mit Markierungen, Glas- und Schiebetüren, Jalousien, Hecken, Rankgitter und Pergola mit
/// Kletterpflanzen, Brunnen, Regentonne mit Dachrinne, Gartenmöbel, Sonnenschirm, Grill und Briefkasten. Kennungen in <see cref="GardenIds"/>, Formen in
/// Models.Garden.cs, Verhalten in GameServer.Garden.cs.
/// </summary>
public sealed partial class GardenPack : ContentPack
{
    public override ContentId Id => ContentId.Garden;

    public override ushort FirstItem => GardenIds.FirstItem;
    public override ushort FirstBlock => GardenIds.First;
    public override int FirstRecipe => GardenIds.FirstRecipe;
    public override int FirstProbe => GardenIds.FirstProbe;
    public override int ItemSpan => GardenIds.EndItem - GardenIds.FirstItem;
    public override int BlockSpan => GardenIds.End - GardenIds.First;
    public override int RecipeSpan => GardenIds.Recipes;

    // ---------------- Namen ----------------

    public static readonly string[] ClimberNames = ["Efeu", "Kletterrose", "Blauregen", "Klematis", "Rankender Wein", "Geißblatt"];
    private static readonly string[] ClimberKeys = ["ivy", "rose", "wisteria", "clematis", "vine", "honeysuckle"];
    private static readonly string[] SeedlingNames = ["Efeu im Topf", "Kletterrose im Topf", "Blauregen im Topf", "Klematis im Topf", "Weinstock im Topf", "Geißblatt im Topf"];

    private static readonly string[] HedgeNames = ["Eichenhecke", "Birkenhecke", "Ahornhecke", "Kiefernhecke", "Zypressenhecke", "Blutahornhecke"];
    private static readonly string[] HedgeKeys = ["oak", "birch", "maple", "pine", "cypress", "crimson"];
    private static readonly string[] HedgeForms = ["", "_trimmed", "_wild", "_low", "_low_wild", "_arch"];

    private static readonly string[] BlindNames = ["Jalousie aus hellem Holz", "Jalousie aus dunklem Holz", "Jalousie aus Stahl", "Weiße Jalousie"];
    private static readonly string[] BlindKeys = ["light", "dark", "steel", "white"];

    private static readonly string[] FinishKeys = ["", "_white", "_green"];
    private static readonly string[] MetalKeys = ["copper", "steel", "iron"];
    private static readonly string[] MetalNames = ["Kupfer", "Stahl", "Eisen"];
    private static readonly string[] MailboxKeys = ["yellow", "red", "green", "blue"];
    private static readonly string[] MailboxNames = ["Gelber Briefkasten", "Roter Briefkasten", "Grüner Briefkasten", "Blauer Briefkasten"];

    /// <summary>Name mit Anstrich: „Gartenbank“, „Weiße Gartenbank“, „Grüner Gartentisch“; <paramref name="ending"/> ist die Endung des Eigenschaftsworts.</summary>
    private static string Painted(int finish, string oiled, string white, string green) => finish switch { 0 => oiled, 1 => white, _ => green };

    /// <summary>„Beton“, „Roter Beton“.</summary>
    public static string ConcreteName(int hue) => hue == 0 ? "Beton" : $"{Dyes.Adjective((Dye)(hue - 1))}er Beton";

    // ---------------- Gegenstände ----------------

    public override IEnumerable<ItemDef> Items() =>
    [
        new(GardenIds.RawMeal, "cement_raw_meal", "Rohmehl", Tile(TileMeal)),
        new(GardenIds.Clinker, "cement_clinker", "Zementklinker", Tile(TileClinker)),
        new(GardenIds.Cement, "cement", "Zement", Tile(TileSack)),
        new(GardenIds.WhiteRoadPaint, "road_paint_white", "Weiße Straßenfarbe", Tile(TileFinish + 1)),
        new(GardenIds.YellowRoadPaint, "road_paint_yellow", "Gelbe Straßenfarbe", Tile(TileEnamel)),
        .. Enumerable.Range(0, GardenIds.Climbers).Select(c => new ItemDef((ushort)(GardenIds.Seedling + c), $"climber_{ClimberKeys[c]}", SeedlingNames[c], Tile(TileClimber + c))),
    ];

    // ---------------- Blöcke ----------------

    public override IEnumerable<BlockDef> Blocks()
    {
        for (int h = 0; h < GardenIds.Hues; h++)
            yield return Cube((ushort)(GardenIds.Smooth + h), "concrete" + GardenIds.HueKey(h), ConcreteName(h), 2.4f, Tile(TileSmooth + h));
        for (int h = 0; h < GardenIds.Hues; h++)
            yield return Cube((ushort)(GardenIds.Boarded + h), "concrete_boarded" + GardenIds.HueKey(h), h == 0 ? "Schalungsbeton" : $"{Dyes.Adjective((Dye)(h - 1))}er Schalungsbeton", 2.4f, Tile(TileBoarded + h));
        for (int h = 0; h < GardenIds.Hues; h++)
            yield return Cube((ushort)(GardenIds.Fresh + h), "concrete_fresh" + GardenIds.HueKey(h), h == 0 ? "Frischer Beton" : $"Frischer Beton, {Dyes.Adjective((Dye)(h - 1)).ToLowerInvariant()}", 0.6f, Tile(TileFresh + h))
                with { Material = BlockMaterial.Soil };
        int form = Tile(TileForm);
        yield return Form(GardenIds.Formwork, "formwork", "Schalung", form);
        for (int h = 0; h < GardenIds.Hues; h++) yield return Form((ushort)(GardenIds.Poured + h), "formwork_poured" + GardenIds.HueKey(h), "Schalung mit frischem Beton", form);
        for (int h = 0; h < GardenIds.Hues; h++) yield return Form((ushort)(GardenIds.Cured + h), "formwork_cured" + GardenIds.HueKey(h), "Schalung mit festem Beton", form);
        yield return Cube(GardenIds.Asphalt, "asphalt", "Asphalt", 1.8f, Tile(TileAsphalt));

        int glass = Glazing.Tile(Glazing.TileClear);
        foreach (var d in BlockRegistry.DoorStates(GardenIds.GlassDoor, "glass_door", "Glastür", Tile(TileFinish), glass, BlockMaterial.Wood, 1.2f)) yield return d;
        foreach (var d in BlockRegistry.DoorStates(GardenIds.SteelGlassDoor, "steel_glass_door", "Glastür mit Stahlrahmen", Tile(TileBlack), glass, BlockMaterial.Stone, 2f)) yield return d;
        for (int run = 0; run < 2; run++)
            foreach (var d in BlockRegistry.DoorStates((ushort)(GardenIds.GlassSlider + 16 * run), run == 0 ? "glass_slider" : "glass_slider_right", "Schiebetür aus Glas", Tile(TileAlu), glass, BlockMaterial.Stone, 1.6f))
                yield return d.Drop == BlockIds.Air ? d : d with { Drop = GardenIds.GlassSlider };
        for (int run = 0; run < 2; run++)
            foreach (var d in BlockRegistry.DoorStates((ushort)(GardenIds.WoodSlider + 16 * run), run == 0 ? "wood_slider" : "wood_slider_right", "Schiebetür aus Holz", Tile(TileFinish), Tile(TileFinish), BlockMaterial.Wood, 1.5f))
                yield return d.Drop == BlockIds.Air ? d : d with { Drop = GardenIds.WoodSlider };

        for (int k = 0; k < GardenIds.Blinds; k++)
        for (int state = 0; state < 3; state++)
        for (int f = 0; f < 4; f++)
            yield return Joined(GardenIds.BlindId(k, f, (BlindState)state), $"blind_{BlindKeys[k]}{(state == 0 ? "" : state == 1 ? "_half" : "_up")}{Side(f)}", BlindNames[k], GardenIds.BlindId(k), 0.4f, Tile(TileSlat + k),
                Turned(f, 0, state == 2 ? 10 : 0, 0, 16, 16, 3), k == 2 || k == 3 ? BlockMaterial.Stone : BlockMaterial.Wood) with
            { Interactable = true, LightOpacity = state == 0 ? (byte)15 : state == 1 ? (byte)5 : (byte)0 };

        for (int k = 0; k < GardenIds.Hedges; k++)
        for (int form1 = 0; form1 < GardenIds.HedgeForms; form1++)
        {
            var shape = (HedgeForm)form1;
            int leaf = HedgeLeaf(k);
            yield return Joined(GardenIds.HedgeId(k, shape), $"hedge_{HedgeKeys[k]}{HedgeForms[form1]}", HedgeNames[k], GardenIds.HedgeId(k), 0.5f, leaf,
                shape switch
                {
                    HedgeForm.Young => (2, 0, 2, 14, 10, 14),
                    HedgeForm.LowTrimmed or HedgeForm.LowWild => (0, 0, 0, 16, 9, 16),
                    HedgeForm.Arch => (0, 12, 0, 16, 16, 16),
                    _ => (0, 0, 0, 16, 16, 16),
                }, BlockMaterial.Plant) with
            { SeasonTinted = true, LightOpacity = shape is HedgeForm.Trimmed or HedgeForm.Wild ? (byte)3 : (byte)0 };
        }

        for (int fin = 0; fin < GardenIds.Finishes; fin++)
        {
            int wood = Tile(TileFinish + fin);
            ushort trellis = (ushort)(GardenIds.Trellis + fin * GardenIds.Growths * 4), post = (ushort)(GardenIds.PergolaPost + fin * GardenIds.Growths), beam = (ushort)(GardenIds.PergolaBeam + fin * 2 * GardenIds.Growths);
            for (int g = 0; g < GardenIds.Growths; g++)
            {
                string grown = g == 0 ? "" : $"_{ClimberKeys[GardenIds.ClimberOf(g)]}{GardenIds.StageOf(g)}";
                for (int f = 0; f < 4; f++)
                    yield return Joined((ushort)(trellis + g * 4 + f), $"trellis{FinishKeys[fin]}{grown}{Side(f)}", Painted(fin, "Rankgitter", "Weißes Rankgitter", "Grünes Rankgitter"), trellis, 0.6f, wood, Turned(f, 0, 0, 0, 16, 16, g > 0 && GardenIds.StageOf(g) > 1 ? (byte)5 : (byte)3), BlockMaterial.Wood);
                yield return Joined((ushort)(post + g), $"pergola_post{FinishKeys[fin]}{grown}", Painted(fin, "Pergolapfosten", "Weißer Pergolapfosten", "Grüner Pergolapfosten"), post, 1.2f, wood, (5, 0, 5, 11, 16, 11), BlockMaterial.Wood);
                for (int axis = 0; axis < 2; axis++)
                    yield return Joined((ushort)(beam + axis * GardenIds.Growths + g), $"pergola_beam{FinishKeys[fin]}{(axis == 0 ? "" : "_z")}{grown}", Painted(fin, "Pergolabalken", "Weißer Pergolabalken", "Grüner Pergolabalken"), beam, 1.2f, wood,
                        axis == 0 ? ((byte)0, (byte)9, (byte)4, (byte)16, (byte)16, (byte)12) : ((byte)4, (byte)9, (byte)0, (byte)12, (byte)16, (byte)16), BlockMaterial.Wood);
            }
            ushort bench = (ushort)(GardenIds.Bench + fin * 4), chair = (ushort)(GardenIds.Chair + fin * 4);
            for (int f = 0; f < 4; f++)
            {
                yield return Joined((ushort)(bench + f), $"garden_bench{FinishKeys[fin]}{Side(f)}", Painted(fin, "Gartenbank", "Weiße Gartenbank", "Grüne Gartenbank"), bench, 1f, wood, Turned(f, 0, 0, 2, 16, 11, 15), BlockMaterial.Wood) with { NeedsSupport = true, Interactable = true };
                yield return Fixed((ushort)(chair + f), $"garden_chair{FinishKeys[fin]}{Side(f)}", Painted(fin, "Gartenstuhl", "Weißer Gartenstuhl", "Grüner Gartenstuhl"), chair, 0.8f, wood, Turned(f, 1, 0, 1, 15, 11, 15), BlockMaterial.Wood) with { NeedsSupport = true, Interactable = true };
            }
            yield return Joined((ushort)(GardenIds.Table + fin), $"garden_table{FinishKeys[fin]}", Painted(fin, "Gartentisch", "Weißer Gartentisch", "Grüner Gartentisch"), (ushort)(GardenIds.Table + fin), 1f, wood, (0, 0, 0, 16, 16, 16), BlockMaterial.Wood) with { NeedsSupport = true };
        }

        int stone = Clutter.Tile(Clutter.TileRubble);
        for (int f = 0; f < 4; f++)
            yield return Fixed((ushort)(GardenIds.Well + f), $"well{Side(f)}", "Brunnen", GardenIds.Well, 2.2f, stone, (0, 0, 0, 16, 14, 16), BlockMaterial.Stone) with { NeedsSupport = true, Interactable = true };
        for (int f = 0; f < 4; f++)
            yield return Fixed((ushort)(GardenIds.WellTop + f), $"well_top{Side(f)}", "Brunnen", BlockIds.Air, 2.2f, Clutter.Tile(Clutter.TileOak), (0, 0, 0, 16, 16, 16), BlockMaterial.Wood) with { Interactable = true };
        yield return Fixed(GardenIds.RainBarrel, "rain_barrel", "Regentonne", GardenIds.RainBarrel, 1.2f, Icebox.Tile(Icebox.TileStave), (1, 0, 1, 15, 15, 15), BlockMaterial.Wood) with { NeedsSupport = true, Interactable = true };
        for (int m = 0; m < GardenIds.GutterMetals; m++)
        for (int f = 0; f < 4; f++)
        {
            ushort gutter = (ushort)(GardenIds.Gutter + m * 4), pipe = (ushort)(GardenIds.Downpipe + m * 4);
            yield return Joined((ushort)(gutter + f), $"gutter_{MetalKeys[m]}{Side(f)}", $"Dachrinne aus {MetalNames[m]}", gutter, 0.8f, Tile(TileSheet + m), Turned(f, 0, 11, 0, 16, 16, 6), BlockMaterial.Stone);
            yield return Joined((ushort)(pipe + f), $"downpipe_{MetalKeys[m]}{Side(f)}", $"Fallrohr aus {MetalNames[m]}", pipe, 0.8f, Tile(TileSheet + m), Turned(f, 6, 0, 0, 10, 16, 6), BlockMaterial.Stone);
        }

        for (int h = 0; h < GardenIds.Hues; h++)
        for (int state = 0; state < 4; state++)
        {
            ushort first = (ushort)(GardenIds.Parasol + h * 4);
            bool open = (state & 2) != 0, top = (state & 1) != 0;
            yield return Fixed((ushort)(first + state), $"parasol{(h == 0 ? "_linen" : GardenIds.HueKey(h))}{(open ? "_open" : "")}{(top ? "_top" : "")}", h == 0 ? "Sonnenschirm" : $"{Dyes.Adjective((Dye)(h - 1))}er Sonnenschirm", top ? BlockIds.Air : first, 0.8f,
                Tile(TileShade + h), top ? ((byte)(open ? 0 : 5), (byte)0, (byte)(open ? 0 : 5), (byte)(open ? 16 : 11), (byte)16, (byte)(open ? 16 : 11)) : ((byte)3, (byte)0, (byte)3, (byte)13, (byte)16, (byte)13), BlockMaterial.Wood) with
            { NeedsSupport = !top, Interactable = true, LightOpacity = open && top ? (byte)4 : (byte)0 };
        }
        for (int s = 0; s < 8; s++)
            yield return Fixed((ushort)(GardenIds.Grill + s), $"grill{(s >= 4 ? "_lit" : "")}{Side(s & 3)}", "Grill", GardenIds.Grill, 1.2f, Tile(TileBlack), Turned(s & 3, 2, 0, 2, 16, 11, 14), BlockMaterial.Stone) with
            { NeedsSupport = true, Interactable = true, LightEmission = s >= 4 ? (byte)9 : (byte)0 };
        for (int c = 0; c < GardenIds.MailboxColors; c++)
        for (int s = 0; s < 8; s++)
        {
            ushort first = (ushort)(GardenIds.Mailbox + c * 8);
            yield return Fixed((ushort)(first + s), $"mailbox_{MailboxKeys[c]}{(s >= 4 ? "_mail" : "")}{Side(s & 3)}", MailboxNames[c], first, 1f, Tile(TileEnamel + c), Turned(s & 3, 4, 0, 2, 13, 15, 14), BlockMaterial.Stone) with
            { NeedsSupport = true, Interactable = true };
        }
    }

    private static string Side(int facing) => facing == 0 ? "" : $"_{facing}";

    /// <summary>Das Laub eines Baums als Kachel, ohne im Verzeichnis nachzuschlagen: Es entsteht gerade erst.</summary>
    public static int HedgeLeaf(int kind) => kind switch
    {
        0 => BlockRegistry.TileLeaves, 1 => BlockRegistry.TileBirchLeaves, 2 => BlockRegistry.TileMapleLeaves, 3 => BlockRegistry.TilePineLeaves, 4 => BlockRegistry.TileMedCypressLeaves,
        _ => BlockRegistry.TileCrimsonKingLeaves,
    };

    private static BlockDef Cube(ushort id, string key, string name, float hardness, int tile) => new(id, key, name, RenderKind.Opaque, true, hardness, id, tile, tile, tile) { Material = BlockMaterial.Stone, NeedsTool = true };

    private static BlockDef Form(ushort id, string key, string name, int tile) => new(id, key, name, RenderKind.Model, true, 0.8f, GardenIds.Formwork, tile, tile, tile)
        { Material = BlockMaterial.Wood, Interactable = id != GardenIds.Formwork, Box = (0, 0, 0, 16, 16, 16) };

    private static BlockDef Fixed(ushort id, string key, string name, ushort drop, float hardness, int tile, (byte, byte, byte, byte, byte, byte) box, BlockMaterial material) =>
        new(id, key, name, RenderKind.Model, false, hardness, drop, tile, tile, tile) { Material = material, Box = box };

    private static BlockDef Joined(ushort id, string key, string name, ushort drop, float hardness, int tile, (byte, byte, byte, byte, byte, byte) box, BlockMaterial material) =>
        new(id, key, name, RenderKind.Pipe, false, hardness, drop, tile, tile, tile) { Material = material, Box = box };

    /// <summary>Kasten für Richtung Norden (vorn +Z) in die Richtung <paramref name="facing"/> gedreht.</summary>
    private static (byte, byte, byte, byte, byte, byte) Turned(int facing, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var (ax, az, bx, bz) = Anvils.TurnRect(facing, x0, z0, x1, z1);
        return ((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz);
    }

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (32, [GardenIds.WhiteRoadPaint, GardenIds.YellowRoadPaint, GardenIds.Formwork, .. Kinds(GardenIds.Blind, GardenIds.Blinds, 12), .. Kinds(GardenIds.Hedge, GardenIds.Hedges, 8),
            .. Kinds(GardenIds.Trellis, GardenIds.Finishes, GardenIds.Growths * 4), .. Kinds(GardenIds.PergolaPost, GardenIds.Finishes, GardenIds.Growths), .. Kinds(GardenIds.PergolaBeam, GardenIds.Finishes, 2 * GardenIds.Growths),
            .. Kinds(GardenIds.Gutter, GardenIds.GutterMetals, 4), .. Kinds(GardenIds.Downpipe, GardenIds.GutterMetals, 4)]),
        (16, [.. Kinds(GardenIds.Seedling, GardenIds.Climbers, 1), .. Kinds(GardenIds.Bench, GardenIds.Finishes, 4), .. Kinds(GardenIds.Chair, GardenIds.Finishes, 4), .. Kinds(GardenIds.Table, GardenIds.Finishes, 1),
            .. Kinds(GardenIds.Mailbox, GardenIds.MailboxColors, 8), .. Kinds(GardenIds.Parasol, GardenIds.Hues, 4), GardenIds.GlassDoor, GardenIds.SteelGlassDoor, GardenIds.GlassSlider, GardenIds.WoodSlider]),
        (4, [GardenIds.Well, GardenIds.RainBarrel, GardenIds.Grill]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [.. Kinds(GardenIds.Smooth, 2 * GardenIds.Hues, 1), GardenIds.Asphalt, GardenIds.RawMeal, GardenIds.Clinker, GardenIds.Cement, .. Kinds(GardenIds.Fresh, GardenIds.Hues, 1)];

    private static IEnumerable<ushort> Kinds(int first, int count, int step) => Enumerable.Range(0, count).Select(i => (ushort)(first + i * step));

    // ---------------- Rezepte ----------------

    /// <summary>So viele Blöcke gibt ein Sack Zement mit Sand, zweimal Kies und einem Liter Wasser; so viel Asphalt ein Klumpen Pech mit Kies und Sand.</summary>
    public const int ConcretePerCement = 4, AsphaltPerPitch = 8;

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort board = Grid.AnyBoard, stick = ItemIds.Stick, nails = Grid.AnyNails, cord = ItemIds.Cordage, clay = Grid.AnyClay, sand = BlockIds.Sand, gravel = BlockIds.Gravel;
        ushort Paint(Dye d) => ItemIds.DyeOf(d);
        int no = FirstRecipe;

        // Zement und Beton
        yield return new(no, new ItemStack(GardenIds.RawMeal, 4), [ItemIds.Lime, ItemIds.Lime, ItemIds.Lime, clay]);
        yield return new(no + 1, new ItemStack(GardenIds.Fresh, ConcretePerCement), [GardenIds.Cement, sand, gravel, gravel, ItemIds.BucketWater]) { Shape = "###/##" };
        foreach (var d in Dyes.All)
            yield return new(no + 2 + (int)d, new ItemStack((ushort)(GardenIds.Fresh + 1 + (int)d), 8), [GardenIds.Fresh, GardenIds.Fresh, GardenIds.Fresh, GardenIds.Fresh, Paint(d), GardenIds.Fresh, GardenIds.Fresh, GardenIds.Fresh, GardenIds.Fresh])
                { Shape = "###/###/###" };
        yield return new(no + 15, new ItemStack(GardenIds.Formwork, 2), [board, nails, board, board, nails, board, board]) { Shape = "###/###/_#_" };
        yield return new(no + 16, new ItemStack(GardenIds.Asphalt, AsphaltPerPitch), [gravel, gravel, gravel, sand, ItemIds.Pitch, sand, gravel, gravel, gravel]) { Shape = "###/###/###", Exact = true };
        yield return new(no + 17, new ItemStack(GardenIds.WhiteRoadPaint, 16), [Paint(Dye.White), ItemIds.Lime, ItemIds.Resin]);
        yield return new(no + 18, new ItemStack(GardenIds.YellowRoadPaint, 16), [Paint(Dye.Yellow), ItemIds.Lime, ItemIds.Resin]);

        // Türen und Jalousien
        no = FirstRecipe + 30;
        ushort pane = Glazing.Pane;
        yield return new(no, new ItemStack(GardenIds.GlassDoor, 1), [board, pane, board, pane, nails, board]) { Shape = "##_/##_/##_", Exact = true };
        yield return new(no + 1, new ItemStack(GardenIds.SteelGlassDoor, 1), [ItemIds.SteelPlate, pane, ItemIds.SteelPlate, pane], ToolKind.Hammer) { Shape = "##T/##_", Exact = true };
        yield return new(no + 2, new ItemStack(GardenIds.GlassSlider, 2), [ItemIds.SteelPlate, ItemIds.SteelPlate, pane, pane, pane, pane], ToolKind.Hammer) { Shape = "##T/##_/##_", Exact = true };
        yield return new(no + 3, new ItemStack(GardenIds.WoodSlider, 2), [stick, nails, stick, board, board, board, board, board, board]) { Shape = "###/###/###", Exact = true };
        yield return new(no + 5, new ItemStack(GardenIds.BlindId(0), 2), [stick, cord, stick, board, board, board]) { Shape = "###/###" };
        yield return new(no + 6, new ItemStack(GardenIds.BlindId(1), 4), [GardenIds.BlindId(0), GardenIds.BlindId(0), Paint(Dye.Brown), GardenIds.BlindId(0), GardenIds.BlindId(0)]) { Shape = "#_#/_#_/#_#" };
        yield return new(no + 7, new ItemStack(GardenIds.BlindId(2), 4), [ItemIds.SteelPlate, cord, stick], ToolKind.Hammer);
        yield return new(no + 8, new ItemStack(GardenIds.BlindId(3), 4), [GardenIds.BlindId(2), GardenIds.BlindId(2), Paint(Dye.White), GardenIds.BlindId(2), GardenIds.BlindId(2)]) { Shape = "#_#/_#_/#_#" };

        // Hecken: aus Baumsamen gezogen, oder aus dem Laub, das beim Schneiden einer Hecke abfällt
        no = FirstRecipe + 50;
        for (int k = 0; k < GardenIds.Hedges; k++)
        {
            ushort leaves = Trees.Def(GardenIds.HedgeTrees[k]).Leaves, seed = TreeSeeds.SeedOf(GardenIds.HedgeTrees[k]);
            yield return new(no + k, new ItemStack(GardenIds.HedgeId(k), 2), [leaves, leaves, leaves, stick, stick, stick]) { Shape = "###/###", Exact = true };
            yield return new(no + 10 + k, new ItemStack(GardenIds.HedgeId(k), 4), [seed, seed, stick, stick]) { Shape = "##/##", Exact = true };
        }

        // Kletterpflanzen im Topf: ein Stück wilde Ranke, veredelt mit dem, was ihr die Farbe gibt
        no = FirstRecipe + 70;
        ushort[] with = [OverlayItems.Moss, DyeItems.Poppy, WildFlowers.BlueLupine, WildFlowers.PurpleLupine, ItemIds.Grapes, DyeItems.Buttercup];
        for (int c = 0; c < GardenIds.Climbers; c++)
            yield return new(no + c, new ItemStack((ushort)(GardenIds.Seedling + c), 1), [FloraIds.WildVine, with[c], clay, stick]) { Shape = "##/##" };

        // Gartenholz: geölt, dazu mit Farbe gestrichen
        no = FirstRecipe + 80;
        (ushort First, int Step, int Made, ushort[] Inputs, string Shape)[] woodwork =
        [
            (GardenIds.Trellis, GardenIds.Growths * 4, 4, [stick, stick, stick, cord, cord, stick, stick, stick], "###/#_#/###"),
            (GardenIds.PergolaPost, GardenIds.Growths, 4, [board, board, board, board, nails, board], "##/##/##"),
            (GardenIds.PergolaBeam, 2 * GardenIds.Growths, 4, [stick, stick, stick, board, nails, board, board, board, board], "###/###/###"),
            (GardenIds.Bench, 4, 1, [board, board, board, board, board, board, stick, nails, stick], "###/###/###"),
            (GardenIds.Chair, 4, 1, [board, board, board, board, stick, nails, stick], "#__/###/###"),
            (GardenIds.Table, 1, 1, [board, board, board, stick, nails, stick, stick, stick], "###/###/#_#"),
        ];
        foreach (var (first, step, made, inputs, shape) in woodwork)
        {
            yield return new(no, new ItemStack(first, made), inputs) { Shape = shape, Exact = true };
            yield return new(no + 1, new ItemStack((ushort)(first + step), 1), [first, Paint(Dye.White)]);
            yield return new(no + 2, new ItemStack((ushort)(first + 2 * step), 1), [first, Paint(Dye.Green)]);
            no += 3;
        }

        // Wasser
        no = FirstRecipe + 110;
        ushort rubble = ItemIds.StoneChunk;
        yield return new(no, new ItemStack(GardenIds.Well, 1), [board, board, board, ItemIds.Rope, ItemIds.Bucket, stick, BlockIds.DryStoneWall, BlockIds.DryStoneWall, BlockIds.DryStoneWall]) { Shape = "###/###/###", Exact = true };
        yield return new(no + 1, new ItemStack(GardenIds.RainBarrel, 1), [BlockIds.Barrel, ItemIds.IronPlate], ToolKind.Hammer);
        ushort[] plates = [ItemIds.CopperPlate, ItemIds.SteelPlate, ItemIds.IronPlate];
        for (int m = 0; m < GardenIds.GutterMetals; m++)
        {
            yield return new(no + 2 + m, new ItemStack((ushort)(GardenIds.Gutter + m * 4), 6), [plates[m], plates[m]], ToolKind.Hammer) { Shape = "_T_/#_#", Exact = true };
            yield return new(no + 5 + m, new ItemStack((ushort)(GardenIds.Downpipe + m * 4), 6), [plates[m], plates[m]], ToolKind.Hammer) { Shape = "#_/#T", Exact = true };
        }

        // Sonnenschirm, Grill, Briefkasten
        no = FirstRecipe + 130;
        for (int h = 0; h < GardenIds.Hues; h++)
        {
            ushort cloth = h == 0 ? ItemIds.Linen : ItemIds.LinenOf((Dye)(h - 1));
            yield return new(no + h, new ItemStack((ushort)(GardenIds.Parasol + h * 4), 1), [cloth, cloth, cloth, stick, board, stick, rubble]) { Shape = "###/###/_#_", Exact = true };
        }
        yield return new(no + 15, new ItemStack(GardenIds.Grill, 1), [ItemIds.IronPlate, board, ItemIds.IronPlate, nails, stick, stick], ToolKind.Hammer) { Shape = "##T/##_/##_", Exact = true };
        Dye[] lacquer = [Dye.Yellow, Dye.Red, Dye.Green, Dye.Blue];
        for (int c = 0; c < GardenIds.MailboxColors; c++)
            yield return new(no + 20 + c, new ItemStack((ushort)(GardenIds.Mailbox + c * 8), 1), [ItemIds.IronPlate, Paint(lacquer[c]), ItemIds.IronPlate, nails, board], ToolKind.Hammer) { Shape = "##T/##_/_#_" };
    }

    /// <summary>Handmühle und Pochwerk: Klinker zu Zement.</summary>
    public static IEnumerable<MachineRecipe> MillRecipes() => [new(ContainerKind.Mill, GardenIds.Clinker, GardenIds.Cement, 1, 4)];

    /// <summary>Rohmehl in der Feuerstelle: ab dieser Hitze, so lange je Stück. Holzkohle oder Steinkohle schaffen das, Feuerholz nicht.</summary>
    public const double ClinkerHeat = 1000, ClinkerSeconds = 15;

    // ---------------- Formen ----------------

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.GardenBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.GardenItem(id);

    // ---------------- Verhalten ----------------

    public override void Tick(GameServer server) => server.GardenTick();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.GardenUse(player, pos, block, sneak);
}
