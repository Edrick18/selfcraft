using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Chests (11): Lager: große Truhe, Kiste, Krug, Formenständer. Baulisten: items.md 9.1–9.4. Bereiche in docs/BEREICHE.md, Kennungen in
/// <see cref="Stowage"/>.
/// </summary>
public sealed class ChestsPack : ContentPack
{
    public override ContentId Id => ContentId.Chests;

    public const int LargeChestRecipe = 12200, CrateRecipe = 12201, OpenCrateRecipe = 12202, CloseCrateRecipe = 12203, LabelRecipe = 12204,
        LabelOpenRecipe = 12205, RackRecipe = 12206;

    // ---------------- Kacheln ----------------

    public const int TileCrateSide = 0, TileCrateLid = 1, TileCrateInside = 2, TileLabel = 3;

    public override int TileCount => 4;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        int n = Noise(x, y, index);
        (int r, int g, int b) c;
        switch (index)
        {
            case TileCrateSide: // vier waagerechte Bretter, an den Enden vernagelt
            {
                int board = y / 8;
                c = y % 8 == 0 ? (86, 62, 38) : Tone(176, 133, 80, (board & 1) * -12 + Streak(x, board) + n);
                if (y % 8 is 3 or 4 && x % 32 is 2 or 3 or 28 or 29) c = (70, 66, 62);
                break;
            }
            case TileCrateLid: // senkrechte, dunklere Leisten
            {
                int board = x / 8;
                c = x % 8 == 0 ? (68, 48, 28) : Tone(143, 104, 60, (board & 1) * 10 + Streak(y, board + 7) + n);
                break;
            }
            case TileCrateInside: // dunkel, mit Halmen
            {
                c = Tone(96, 70, 44, n * 2);
                if (Noise(x / 3, y, 9) > 6 && (x + y * 3) % 7 < 3) c = (164, 138, 82);
                break;
            }
            default: // helles Papier mit dunklerem Rand
            {
                c = x < 2 || y < 2 || x > 29 || y > 29 ? (150, 126, 88) : Tone(214, 196, 156, n);
                break;
            }
        }
        return ((byte)c.r, (byte)c.g, (byte)c.b, 255);
    }

    private static int Noise(int x, int y, int seed) => (int)((uint)(x * 73856093 ^ y * 19349663 ^ (seed + 3) * 83492791) >> 7) % 15 - 7;

    private static int Streak(int along, int board) => Noise(along / 5, board, 4) * 2;

    private static (int, int, int) Tone(int r, int g, int b, int add) =>
        (System.Math.Clamp(r + add, 0, 255), System.Math.Clamp(g + add, 0, 255), System.Math.Clamp(b + add, 0, 255));

    // ---------------- Gegenstände und Blöcke ----------------

    public override IEnumerable<ItemDef> Items() =>
    [
        new(Stowage.RawJug, "raw_jug", "Ungebrannter Krug", BlockRegistry.TileClay),
        new(Stowage.Jug, "jug", "Krug", BlockRegistry.TileFiredClay),
        new(Stowage.JugFull, "jug_full", "Gefüllter Krug", BlockRegistry.TileFiredClay),
        new(Stowage.JugMilk, "jug_milk", "Krug mit Milch", BlockRegistry.TileFiredClay),
    ];

    public override IEnumerable<BlockDef> Blocks()
    {
        for (int f = 0; f < 4; f++)
        {
            string turn = f == 0 ? "" : "_" + f;
            yield return Wooden((ushort)(Stowage.LargeChest + f), "large_chest" + turn, "Große Truhe", Stowage.LargeChest, 1.2f,
                BlockRegistry.TileChestTop, BlockRegistry.TileChestSide, BlockRegistry.TileChestIcon, Turned(f, 1, 0, 2, 16, 14, 14));
            yield return Wooden((ushort)(Stowage.LargeChestRight + f), "large_chest_right" + turn, "Große Truhe", Stowage.LargeChest, 1.2f,
                BlockRegistry.TileChestTop, BlockRegistry.TileChestSide, BlockRegistry.TileChestIcon, Turned(f, 0, 0, 2, 15, 14, 14));
            yield return Wooden((ushort)(Stowage.Crate + f), "crate" + turn, "Kiste", Stowage.Crate, 1.2f,
                FirstTile + TileCrateLid, FirstTile + TileCrateSide, FirstTile + TileCrateSide, Turned(f, 0, 0, 0, 16, 16, 16));
            yield return Wooden((ushort)(Stowage.CrateOpen + f), "crate_open" + turn, "Offene Kiste", Stowage.CrateOpen, 1.2f,
                FirstTile + TileCrateInside, FirstTile + TileCrateSide, FirstTile + TileCrateInside, Turned(f, 0, 0, 0, 16, 16, 16));
            yield return Wooden((ushort)(Stowage.MoldRack + f), "mold_rack" + turn, "Formenständer", Stowage.MoldRack, 0.6f,
                BlockRegistry.TilePlanks, BlockRegistry.TilePlanks, BlockRegistry.TilePlanks, Turned(f, 0, 0, 0, 16, 12, 9));
        }
    }

    private static BlockDef Wooden(ushort id, string key, string name, ushort drop, float hardness, int top, int side, int icon,
        (byte, byte, byte, byte, byte, byte) box) =>
        new(id, key, name, RenderKind.Model, true, hardness, drop, top, side, top) { Interactable = true, Material = BlockMaterial.Wood, Box = box, ItemTile = icon };

    /// <summary>Kasten für Richtung Norden (vorn +Z) in die Richtung <paramref name="facing"/> gedreht.</summary>
    private static (byte, byte, byte, byte, byte, byte) Turned(int facing, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var (ax, az, bx, bz) = facing switch
        {
            0 => (x0, z0, x1, z1),
            1 => (16 - z1, x0, 16 - z0, x1),
            2 => (16 - x1, 16 - z1, 16 - x0, 16 - z0),
            _ => (z0, 16 - x1, z1, 16 - x0),
        };
        return ((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz);
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.StowageBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => id == Stowage.LargeChest ? Models.LargeChestItem : null;

    // ---------------- Rezepte und Stapel ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        ushort board = global::Selfcraft.Core.Items.Recipes.AnyBoard, stick = ItemIds.Stick;
        yield return new Recipe(LargeChestRecipe, new ItemStack(Stowage.LargeChest, 1), [BlockIds.Chest, BlockIds.Chest]) { Shape = "##" };
        yield return new Recipe(CrateRecipe, new ItemStack(Stowage.Crate, 1), [board, board, board, board, board, board, board, board], ToolKind.Saw)
            { Shape = "###/#T#/###", Amounts = [2, 2, 2, 2, 2, 2, 2, 2] };
        yield return new Recipe(OpenCrateRecipe, new ItemStack(Stowage.CrateOpen, 1), [Stowage.Crate]);
        yield return new Recipe(CloseCrateRecipe, new ItemStack(Stowage.Crate, 1), [Stowage.CrateOpen]);
        yield return new Recipe(LabelRecipe, new ItemStack(Stowage.Crate, 1, Stowage.BlankLabel), [Stowage.Crate, WritingIds.Parchment]);
        yield return new Recipe(LabelOpenRecipe, new ItemStack(Stowage.CrateOpen, 1, Stowage.BlankLabel), [Stowage.CrateOpen, WritingIds.Parchment]);
        yield return new Recipe(RackRecipe, new ItemStack(Stowage.MoldRack, 1), [stick, stick, stick, stick, board, board, board]) { Shape = "#_#/#_#/###" };
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(8, [Stowage.RawJug, Stowage.Jug]), (1, [Stowage.JugFull, Stowage.JugMilk])];

    public override IEnumerable<ushort> WholeStacks() => [Stowage.LargeChest, Stowage.Crate, Stowage.CrateOpen, Stowage.MoldRack];

    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id == Stowage.JugMilk ? (96, 96, 0) : null;

    // ---------------- Erklärungen ----------------

    public override string? Source(ushort id) => id switch
    {
        Stowage.RawJug => "Aus Ton geformt; in der Brenngrube wird er dicht.",
        Stowage.Jug => "Fasst 3 Liter. Am Wasser oder am Fass Rechtsklick füllt ihn (mit Strg 1 Liter), am leeren oder passenden Fass gießt er aus. "
            + "Mit Umschalt stellt man ihn hin.",
        Stowage.JugFull or Stowage.JugMilk => "Ein Krug mit Inhalt. Rechtsklick auf ein Fass gießt ihn hinein.",
        Stowage.LargeChest => "Eine Truhe mit 36 Plätzen, zwei Blöcke breit. Beim Abbauen fällt heraus, was darin lag, und es bleibt eine große Truhe.",
        Stowage.Crate or Stowage.CrateOpen => "Fasst 20 Stapel einer einzigen Sorte. Rechtsklick öffnet sie; mit Umschalt legt man ein Stück hinein "
            + "(mit Strg den ganzen Stapel), mit leerer Hand nimmt man eines.",
        Stowage.MoldRack => "Hängt an der Wand und hält fünf Gussformen oder Schilde. Rechtsklick legt hinein, mit leerer Hand nimmt man.",
        _ => null,
    };

    public override bool Explains(ushort id) => id is Stowage.RawJug or Stowage.Jug or Stowage.JugFull or Stowage.JugMilk or Stowage.LargeChest or Stowage.Crate or Stowage.CrateOpen or Stowage.MoldRack;

    public override string? Uses(ushort id) => id switch
    {
        WritingIds.Parchment => "Mit einer Kiste im Herstellraster: ein Schild für ihre Vorderseite.",
        ItemIds.Charcoal => "Zeichnet auf das Schild einer Kiste, was in ihr liegt (mit Umschalt von vorn auf das Schild klicken).",
        _ when Metals.MoldOf(id) is not null || Metals.IsRawMold(id) => "Lässt sich in den Formenständer stellen.",
        _ => null,
    };

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:lagern", Lexicon.Craft, "Große Truhe, Kiste und Krug",
            LexiconPart.Text("Vier Dinge halten mehr Ordnung als die einfache Truhe."),
            LexiconPart.Heading("Große Truhe"),
            LexiconPart.Text("Aus zwei Truhen nebeneinander. Sie braucht zwei freie Blöcke und fasst 36 Stapel. Mit denselben Knöpfen wie die Truhe sortiert man und "
                + "stellt eine Regel ein."),
            LexiconPart.Recipes(Stowage.LargeChest),
            LexiconPart.Heading("Kiste"),
            LexiconPart.Text("Für eine einzige Sorte in großen Mengen. Im Herstellraster wird aus der geschlossenen Kiste eine offene, in die man hineinsieht, und "
                + "zurück."),
            LexiconPart.List("Ein Pergament dazu gibt ihr vorn ein Schild.", "Dann zeichnet Holzkohle die Sorte darauf: mit Umschalt von vorn klicken.",
                "Das Schild bleibt, wenn man die Kiste abbaut und wieder aufstellt."),
            LexiconPart.Recipes(Stowage.Crate),
            LexiconPart.Heading("Formenständer"),
            LexiconPart.Text("Er hängt an der Wand, und die Formen stehen aufrecht darin."),
            LexiconPart.Recipes(Stowage.MoldRack),
            LexiconPart.Heading("Krug"),
            LexiconPart.Text("Aus Ton geformt und gebrannt. Er fasst 3 Liter Wasser, Milch oder was sonst in ein Fass gehört, und lässt sich auf den Boden stellen."),
            LexiconPart.Show(Stowage.RawJug, Stowage.Jug));
    }

    // ---------------- Server ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.StowageUse(player, pos, block, sneak);
}
