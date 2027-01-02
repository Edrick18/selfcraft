using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Handcraft (27): Bauen und Handwerk wie in Vintage Story. Weitere Baustoffe zum Meißeln (<see cref="MoreCuts"/>), Ziegelverbände, Handmühlen, Türen und
/// Falltüren mit Fenster, der Schrank als Baukasten und freie Stützbalken. Kennungen in <see cref="HandIds"/>.
/// </summary>
public sealed partial class HandcraftPack : ContentPack
{
    public override ContentId Id => ContentId.Handcraft;

    // eigene Bereiche hinter denen der anderen Pakete
    public override ushort FirstItem => HandIds.FirstItem;
    public override ushort FirstBlock => HandIds.First;
    public override int FirstRecipe => HandIds.FirstRecipe;
    public override int FirstProbe => HandIds.FirstProbe;
    public override int ItemSpan => HandIds.EndItem - HandIds.FirstItem;
    public override int BlockSpan => HandIds.End - HandIds.First;
    public override int RecipeSpan => HandIds.Recipes;

    // ---------------- Kacheln (TextureAtlas.Handcraft.cs) ----------------

    public const int TileCourse = 0, TileHewn = TileCourse + BrickPatterns.Bonds * BrickPatterns.Colours, TileQuern = TileHewn + 1, TileEarth = TileQuern + 6, TileLeather = TileEarth + 18,
        TileRoot = TileLeather + 1, TileRootCut = TileRoot + 1, TileFish = TileRootCut + 1, TileFishFin = TileFish + 1, TileBrew = TileFishFin + 1,
        // Fenster: Leinen, Pergament, Horn, Butzenglas, Isolierglas, Blei, Kitt, Dichtung, Profile in drei Farben (TextureAtlas.Windows.cs)
        TileLinen = TileBrew + GrainBrews.Surfaces, TileParchment = TileLinen + 1, TileHorn = TileLinen + 2, TileBullseye = TileLinen + 3, TileInsulated = TileLinen + 4,
        TileLead = TileLinen + 5, TilePutty = TileLinen + 6, TileSeal = TileLinen + 7, TileProfile = TileLinen + 8, AllTiles = TileProfile + EpochWindows.Colours;

    /// <summary>Butzen- und Isolierglas gehen in den durchsichtigen Durchgang (<see cref="Glazing.IsClearTile"/>).</summary>
    public static bool IsGlassTile(int tile) => tile - BlockRegistry.TileWork0 is TileBullseye or TileInsulated;

    /// <summary>Leinen, Pergament und Horn: von der anderen Seite durchleuchtet (ChunkMesher.Windows.cs).</summary>
    public static bool IsMembraneTile(int tile) => tile - BlockRegistry.TileWork0 is >= TileLinen and <= TileHorn;

    public static int Tile(int k) => BlockRegistry.TileWork0 + k;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileWork0 && tile < BlockRegistry.TileWork0 + AllTiles;

    public static bool KeepsColor(int tile) => tile >= BlockRegistry.TileWork0 + TileLeather && tile < BlockRegistry.TileWork0 + AllTiles;

    // ---------------- Gegenstände ----------------

    public override IEnumerable<ItemDef> Items()
    {
        yield return new ItemDef(HandIds.LeatherCover, "leather_cover", "Lederbezug", Tile(TileLeather));
        yield return new ItemDef(HandIds.PapyrusRoot, "papyrus_root", "Papyruswurzel", Tile(TileRoot));
        yield return new ItemDef(HandIds.HornPane, "horn_pane", "Hornscheibe", Tile(TileHorn));
        yield return new ItemDef(HandIds.BullseyePane, "bullseye_pane", "Butzenscheibe", Tile(TileBullseye));
        yield return new ItemDef(HandIds.InsulatedPane, "insulated_pane", "Isolierglasscheibe", Tile(TileInsulated));
        foreach (var fish in RoastFishes.Defs()) yield return fish;
        foreach (var brew in GrainBrews.Defs()) yield return brew;
        for (int w = 0; w < HandIds.Woods; w++)
        {
            int planks = HomeIds.WoodTile(w);
            yield return new ItemDef((ushort)(HandIds.BeamItem + w), $"support_beam_{HomeIds.WoodKey(w)}", $"Freier Stützbalken aus {HomeIds.WoodName(w)}", Beam.Tile(w));
            yield return new ItemDef((ushort)(HandIds.SolidDoor + w), $"cabinet_door_{HomeIds.WoodKey(w)}", $"Schranktüren aus {HomeIds.WoodName(w)}", planks);
            yield return new ItemDef((ushort)(HandIds.GlassDoor + w), $"cabinet_door_glass_{HomeIds.WoodKey(w)}", $"Schranktüren mit Glas aus {HomeIds.WoodName(w)}", planks);
        }
    }

    // ---------------- Blöcke ----------------

    public override IEnumerable<BlockDef> Blocks() => [.. BrickPatterns.Blocks(), .. Querns.Blocks(), .. EpochWindows.Blocks(), .. PaneDoors(), .. PaneHatches(), .. Cabinets.Blocks()];

    private static IEnumerable<BlockDef> PaneDoors() => Enumerable.Range(0, HandIds.Woods).SelectMany(w =>
        BlockRegistry.DoorStates((ushort)(HandIds.PaneDoor + w * Doors.States), $"pane_door_{HomeIds.WoodKey(w)}", $"Fenstertür aus {HomeIds.WoodName(w)}", HomeIds.WoodTile(w), HomeIds.WoodTile(w),
            BlockMaterial.Wood, 1.5f));

    private static IEnumerable<BlockDef> PaneHatches() => Enumerable.Range(0, HandIds.Woods * Gates.HatchStates).Select(i =>
    {
        int w = i / Gates.HatchStates, state = i % Gates.HatchStates, planks = HomeIds.WoodTile(w);
        ushort id = (ushort)(HandIds.PaneHatch + i);
        return new BlockDef(id, $"pane_hatch_{HomeIds.WoodKey(w)}{(state == 0 ? "" : $"_{state}")}", $"Fensterfalltür aus {HomeIds.WoodName(w)}", RenderKind.Model, Gates.SolidBoxes(id).Count > 0, 1.5f,
            (ushort)(id - state), planks, planks, planks) { Interactable = true, Material = BlockMaterial.Wood };
    });

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [.. Kinds(HandIds.SolidDoor, HandIds.Woods, 1), .. Kinds(HandIds.GlassDoor, HandIds.Woods, 1), .. Kinds(HandIds.Quern, Querns.Count, 1)]),
        (16, [.. Enumerable.Range(0, Cabinets.Parts).SelectMany(p => Kinds(HandIds.Cabinet + p * Cabinets.PerPart, HandIds.Woods, Cabinets.PerWood))]),
        (32, [.. Kinds(HandIds.BeamItem, HandIds.Woods, 1), HandIds.InsulatedPane, .. EpochWindows.Items]),
        .. RoastFishes.All.Select((s, i) => (s.Stack, (ushort[])[RoastFishes.Id(i)])).Where(r => r.Stack < 64),
    ];

    public override IEnumerable<ushort> WholeStacks() => [HandIds.LeatherCover, HandIds.PapyrusRoot, HandIds.HornPane, HandIds.BullseyePane, RoastFishes.Id(0), .. BrickPatterns.All, .. Kinds(HandIds.PaneDoor, HandIds.Woods, Doors.States), .. Kinds(HandIds.PaneHatch, HandIds.Woods, Gates.HatchStates)];

    /// <summary>Die Gegenstände einer Reihe: jede <paramref name="step"/>-te Kennung.</summary>
    private static IEnumerable<ushort> Kinds(int first, int count, int step) => Enumerable.Range(0, count).Select(i => (ushort)(first + i * step));

    /// <summary>Bratfisch hält wie gebratenes Filet, die Wurzel wie die des Rohrkolbens.</summary>
    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) =>
        RoastFishes.Is(id) ? Farming.Perish(ItemIds.FriedFillet) : id == HandIds.PapyrusRoot ? Farming.Perish(ItemIds.CattailRoot) : null;

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        foreach (var r in BrickPatterns.Recipes(FirstRecipe)) yield return r; // 52500–52749

        // Handmühle aus Peridotit (quern.json); Granit, Basalt und Andesit stehen bei den alten Rezepten
        ushort rock = Querns.RockOf(2);
        yield return new(FirstRecipe + 250, new ItemStack(Querns.Block(2), 1), [ItemIds.Stick, rock, ItemIds.Stick, rock, rock, rock], ToolKind.Hammer) { More = [ToolKind.Chisel], Shape = "###/###/T_T" };

        // Kleinkram: Lederbezug eins zu eins (leather-overlay.json), die Wurzel aus der ausgegrabenen Pflanze
        yield return new(FirstRecipe + 400, new ItemStack(HandIds.LeatherCover, 1), [ItemIds.Leather], ToolKind.Knife);
        yield return new(FirstRecipe + 402, new ItemStack(HandIds.PapyrusRoot, 1), [FloraIds.Papyrus], ToolKind.Knife);

        foreach (var r in WindowRecipes(FirstRecipe + 900)) yield return r; // 53400–53499

        const ushort nails = Grid.AnyNails, stick = ItemIds.Stick;
        for (int w = 0; w < HandIds.Woods; w++)
        {
            // Schrank wie in Vintage Story: je Feld zwei Bretter, dazu Nägel, Hammer und Säge
            int no = FirstRecipe + 260 + w * 8;
            ushort p = Boards.Of(w);
            Recipe Part(int k, CabinetPart part, ushort[] put, string shape) =>
                new(no + k, new ItemStack(Cabinets.Make(w, part), 1), put, ToolKind.Hammer) { OneWood = true, More = [ToolKind.Saw], Shape = shape, Amounts = [.. put.Select(i => i == nails ? 1 : 2)] };
            yield return Part(0, CabinetPart.Bottom, [p, p, p, p, p, p, nails], "###/###/T#T");
            yield return Part(1, CabinetPart.Middle, [p, p, p, nails, p, p, p], "###/T#T/###");
            yield return Part(2, CabinetPart.Top, [nails, p, p, p, p, p, p], "T#T/###/###");
            yield return Part(3, CabinetPart.Whole, [p, p, p, p, nails, p, p], "##T/###/##T");
            yield return new(no + 4, new ItemStack((ushort)(HandIds.SolidDoor + w), 1), [nails, p, p, p, p], ToolKind.Hammer) { OneWood = true, More = [ToolKind.Saw], Shape = "T#T/#_#/#_#" };
            ushort glass = Shapes.Slab(System.Array.FindIndex(Shapes.Materials, m => m.Block == Glazing.Block));
            ushort pane = (ushort)(HandIds.PaneDoor + w * Doors.States), hatch = (ushort)(HandIds.PaneHatch + w * Gates.HatchStates);
            yield return new(no + 6, new ItemStack(pane, 1), [p, ItemIds.Glass, p, p, p, p], ToolKind.Saw) { OneWood = true, Shape = "##_/##T/##_" }; // in Vintage Story ohne Rezept
            yield return new(no + 7, new ItemStack(hatch, 2), [p, ItemIds.Glass, p, stick, stick, stick, p, p, p]) { OneWood = true, Shape = "###/###/###", Amounts = [2, 1, 2, 1, 1, 1, 2, 2, 2] };
            yield return new(no + 5, new ItemStack((ushort)(HandIds.GlassDoor + w), 1), [nails, p, glass, p, p, glass, p], ToolKind.Hammer) { OneWood = true, More = [ToolKind.Saw], Shape = "T#T/###/###" };

            // freie Stützbalken und die im Raster sind dasselbe Holz
            int beams = FirstRecipe + 370 + w * 2;
            var free = new ItemStack((ushort)(HandIds.BeamItem + w), 1);
            if (w == HomeIds.OldWood) yield return new(beams, free, [p, p], ToolKind.Saw) { Shape = "#T/#_" };
            else
            {
                yield return new(beams, free, [TimberworkPack.BeamId(w, TimberworkPack.Post)]) { Shape = "#", Exact = true };
                yield return new(beams + 1, new ItemStack(TimberworkPack.BeamId(w, TimberworkPack.Post), 1), [free.Id]) { Shape = "#", Exact = true };
            }
        }
    }

    // ---------------- Formen ----------------

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.HandBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.HandItem(id);

    // ---------------- Rechtsklick ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.HandcraftUse(player, pos, block, sneak);
}
