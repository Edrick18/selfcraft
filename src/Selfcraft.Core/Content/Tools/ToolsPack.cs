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
/// Paket Tools (3): Schere, Schraubenschlüssel, Schleifstein und Schleifrad, Wurmgrunzstock, Lot und Winkel. Die Brechstange steht
/// in <see cref="Crowbars"/>. Baulisten: items.md 1. Kennungen in <see cref="ToolItems"/>.
/// </summary>
public sealed class ToolsPack : ContentPack
{
    public override ContentId Id => ContentId.Tools;

    public const int GrindstoneRecipe = 10600, GrindstoneClayRecipe = 10601, WheelRecipe = 10602, GrunterRecipe = 10603, PlumbRecipe = 10604;

    // ---------------- Kacheln ----------------

    public const int TileStone = 0, TileStoneFace = 1, TileGrunter = 2, TileNotch = 3, TileSquare = 4;

    /// <summary>
    /// Ab hier die Symbole der Werkzeuge mit Stiel, je eines: Als Werkzeug stehen sie im Fach mit ihrer Kachel, aus ihrem Körper gezeichnet wie
    /// bei den übrigen. Eine Fläche, die auch der Körper benutzt, dürfen sie nicht als Kachel haben.
    /// </summary>
    public const int TileShearsIcon = 5, TileWrenchIcon = 14, TileGrunterIcon = 23;

    public override int TileCount => 24;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte[]> Icons = new();

    private static (byte R, byte G, byte B, byte A) IconTexel(int index, int x, int y)
    {
        var rgba = Icons.GetOrAdd(index, i => TextureAtlas.ToolIconRgba(i >= TileGrunterIcon ? ToolItems.WormGrunter
            : i >= TileWrenchIcon ? ToolItems.WrenchOf(ToolItems.ToolMetals[i - TileWrenchIcon]) : ToolItems.ShearsOf(ToolItems.ToolMetals[i - TileShearsIcon]), 0));
        int at = (y * 32 + x) * 4;
        return (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]);
    }

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index >= TileShearsIcon) return IconTexel(index, x, y);
        int n = Noise(x, y, index);
        (int r, int g, int b) c;
        switch (index)
        {
            case TileStone: // Sandstein, körnig, mit feinen Schichten
                c = Tone(176, 148, 108, n * 2 + (y % 9 < 2 ? -14 : 0));
                break;
            case TileStoneFace: // die Stirn: Ringe um die Mitte
            {
                double d = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5));
                c = Tone(184, 158, 118, n + ((int)d % 5 == 0 ? -20 : 0) + (d > 14 ? -12 : 0));
                break;
            }
            case TileGrunter: // helles, grob geschnitztes Holz
                c = Tone(150, 108, 66, (x % 7 < 2 ? -18 : 0) + n * 2);
                break;
            case TileNotch: // dunkel: Kerben, Achsloch, Wasser im Trog
                c = Tone(58, 50, 44, n);
                break;
            default: // Winkelholz mit Teilstrichen
                c = Tone(196, 158, 100, n + (y % 16 == 0 ? -30 : 0));
                if (x % 6 == 0 && y % 16 is >= 1 and <= 4) c = (80, 56, 32);
                break;
        }
        return ((byte)c.r, (byte)c.g, (byte)c.b, 255);
    }

    private static int Noise(int x, int y, int seed) => (int)((uint)(x * 73856093 ^ y * 19349663 ^ (seed + 5) * 83492791) >> 7) % 15 - 7;

    private static (int, int, int) Tone(int r, int g, int b, int add) =>
        (System.Math.Clamp(r + add, 0, 255), System.Math.Clamp(g + add, 0, 255), System.Math.Clamp(b + add, 0, 255));

    // ---------------- Gegenstände und Blöcke ----------------

    /// <summary>Haltbarkeit und Schaden je Metall wie in Vintage Story (Bronze: Zinnbronze).</summary>
    private static readonly (int Shears, float ShearsDamage, int Wrench, float WrenchDamage)[] Numbers =
        [(1000, 1, 500, 1.25f), (1750, 1.5f, 750, 1.75f), (3800, 3, 1800, 2.25f), (9500, 3.5f, 4500, 2.5f), (2000, 1, 900, 1.5f),
            (2250, 2.5f, 1100, 2), (4500, 3.25f, 2100, 2.35f), (750, 1, 250, 1.5f), (750, 1, 250, 1.5f)];

    public override IEnumerable<ItemDef> Items()
    {
        for (int i = 0; i < ToolItems.ToolMetals.Length; i++)
        {
            var m = ToolMaterials.Get(ToolItems.ToolMetals[i]);
            yield return new ItemDef(ToolItems.ShearsOf(m.Metal), m.Key + "_shears", m.Name + "schere", FirstTile + TileShearsIcon + i,
                Tool: new ToolInfo(ToolItems.ShearsKind, m.Speed, Numbers[i].Shears, Numbers[i].ShearsDamage, Tier: m.Tier));
            yield return new ItemDef(ToolItems.WrenchOf(m.Metal), m.Key + "_wrench", m.Name + "schraubenschlüssel", FirstTile + TileWrenchIcon + i,
                Tool: new ToolInfo(ToolItems.WrenchKind, 1, Numbers[i].Wrench, Numbers[i].WrenchDamage, Tier: m.Tier));
        }
        yield return new ItemDef(ToolItems.Grindstone, "grindstone", "Schleifstein", FirstTile + TileStoneFace);
        yield return new ItemDef(ToolItems.WormGrunter, "worm_grunter", "Grunzstock", FirstTile + TileGrunterIcon,
            Tool: new ToolInfo(ToolItems.GrunterKind, 1, 20, ItemRegistry.FistDamage));
        yield return new ItemDef(ToolItems.PlumbAndSquare, "plumb_and_square", "Lot und Winkel", FirstTile + TileSquare);
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        for (int a = 0; a < 2; a++)
            yield return new BlockDef((ushort)(ToolItems.Wheel + a), a == 0 ? "grinding_wheel" : "grinding_wheel_z", "Schleifrad", RenderKind.Model, true, 2f,
                ToolItems.Wheel, BlockRegistry.TilePlanks, BlockRegistry.TilePlanks, BlockRegistry.TilePlanks)
            {
                Material = BlockMaterial.Wood, ItemTile = FirstTile + TileStoneFace,
                Box = a == 0 ? ((byte)1, (byte)0, (byte)2, (byte)15, (byte)14, (byte)14) : ((byte)2, (byte)0, (byte)1, (byte)14, (byte)14, (byte)15),
            };
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => ToolItems.IsWheel(id) ? Models.WheelFrame(ToolItems.WheelAxis(id)) : null;

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.ToolsItemForm(id);

    // ---------------- Rezepte und Stapel ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        ushort board = global::Selfcraft.Core.Items.Recipes.AnyBoard, stick = ItemIds.Stick, nails = global::Selfcraft.Core.Items.Recipes.AnyNails;
        // Vintage Story (grindstone.json): Schleifstein mit Hammer und Meißel, Schleifrad mit Hammer und Säge
        yield return new Recipe(GrindstoneRecipe, new ItemStack(ToolItems.Grindstone, 1), [BlockIds.Sandstone], ToolKind.Hammer) { More = [ToolKind.Chisel], Shape = "TT/_#" };
        yield return new Recipe(GrindstoneClayRecipe, new ItemStack(ToolItems.Grindstone, 1), [Rocks.Claystone], ToolKind.Hammer) { More = [ToolKind.Chisel], Shape = "TT/_#" };
        yield return new Recipe(WheelRecipe, new ItemStack(ToolItems.Wheel, 1), [ToolItems.Grindstone, board, BlockIds.Axle, board, board, nails, board],
            ToolKind.Hammer) { More = [ToolKind.Saw], Shape = "T#T/###/###", Amounts = [1, 4, 1, 4, 4, 2, 4] };
        yield return new Recipe(GrunterRecipe, new ItemStack(ToolItems.WormGrunter, 1), [stick], ToolKind.Knife) { Shape = "T#" };
        yield return new Recipe(PlumbRecipe, new ItemStack(ToolItems.PlumbAndSquare, 1), [stick, ItemIds.Cordage, stick, ItemIds.StoneChunk])
            { Shape = "_#_/_##/#__" };
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(4, [ToolItems.Grindstone]), (1, [ToolItems.Wheel, ToolItems.PlumbAndSquare])]; // Lot und Winkel: Vintage Story

    // ---------------- Erklärungen ----------------

    public override string? Source(ushort id) => id switch
    {
        _ when ToolItems.IsShears(id) => "Am Amboss aus einem Barren. Schneidet Laub: Mit jedem Schnitt gehen bis zu fünf weitere Laubblöcke mit. Am Schaf die rechte Taste halten: gibt Rohwolle.",
        _ when ToolItems.IsWrench(id) => "Am Amboss aus einem Barren. Rechtsklick dreht Schütten, Treppen, Platten, gemeißelte Blöcke und die Maserung von Brettern, mit Umschalt andersherum.",
        ToolItems.Grindstone => "Aus Sandstein oder Tonstein mit dem Meißel. Der Stein des Schleifrads.",
        ToolItems.Wheel => "Braucht Kraft von einer Welle. Ein hauendes oder stechendes Werkzeug aus Metall davor gehalten wird geschliffen.",
        ToolItems.WormGrunter => "Ein gekerbter Stock. Mit einem Stock in der Nebenhand, geduckt auf bloßem Boden, holt er Regenwürmer herauf.",
        ToolItems.PlumbAndSquare => "Lot und Winkel zum Verstärken von Blöcken: Rechtsklick verstärkt mit Nägeln oder Steinen aus dem Gepäck, linke Taste nimmt die Verstärkung ab.",
        _ => null,
    };

    public override bool Explains(ushort id) => ToolItems.IsShears(id) || ToolItems.IsWrench(id)
        || id is ToolItems.Grindstone or ToolItems.Wheel or ToolItems.WormGrunter or ToolItems.PlumbAndSquare;

    public override string? Uses(ushort id) => id switch
    {
        _ when Sharpening.Can(id) => "Am Schleifrad geschliffen trifft es eine Weile etwas härter.",
        ItemIds.Stick => "In der Nebenhand: damit und mit dem Grunzstock holt man Regenwürmer herauf.",
        _ => null,
    };

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:schleifen", Lexicon.Craft, "Schere, Schlüssel, Schleifrad und Grunzstock",
            LexiconPart.Heading("Schere"),
            LexiconPart.Text("Sie schneidet Laub. Mit dem abgebauten Block gehen bis zu fünf weitere Laubblöcke ringsum mit, die nächsten zuerst, mit den gewöhnlichen Funden. "
                + "Jeder Block nutzt sie einmal ab."),
            LexiconPart.Recipes(ToolItems.ShearsOf(Metal.Copper)),
            LexiconPart.Heading("Schraubenschlüssel"),
            LexiconPart.Text("Rechtsklick dreht einen Block ein Stück weiter, mit Umschalt zurück. Es geht bei Schütten, Treppen, Platten und gemeißelten Blöcken. "
                + "Bei Brettern dreht er die Maserung: erst längs, dann quer, dann stehend."),
            LexiconPart.Recipes(ToolItems.WrenchOf(Metal.Copper)),
            LexiconPart.Heading("Schleifrad"),
            LexiconPart.Text("Es sitzt auf einer Welle und braucht Kraft. Hält man ein hauendes oder stechendes Stück aus Metall daran und hält die rechte Taste gedrückt, "
                + "wird es Schliff um Schliff schärfer: je Schliff 1 % mehr Schaden, höchstens 10 %. Je schneller das Rad dreht, desto rascher geht es. Wie lange die "
                + "Schärfe hält, steht mit dem ersten Schliff fest: ein Viertel der Haltbarkeit. Schwertern nimmt jeder Schliff ein wenig Haltbarkeit, anderem nichts."),
            LexiconPart.Recipes(ToolItems.Grindstone, ToolItems.Wheel),
            LexiconPart.Heading("Grunzstock"),
            LexiconPart.Text("In die Haupthand, einen Stock in die Nebenhand, ducken und auf Acker oder guter Erde die rechte Taste halten, nicht auf kargem Boden "
                + "oder Torf. Fruchtbarer Boden hat mehr Würmer, unter 10 °C sind es weniger, bei Frost keine. Jeder Fleck von 3 × 3 Blöcken hat nur einen Vorrat; "
                + "was geholt ist, ist erst sieben Tage nach dem letzten Fang wieder da."),
            LexiconPart.Recipes(ToolItems.WormGrunter),
            LexiconPart.Heading("Lot und Winkel"),
            LexiconPart.Text("Rechtsklick auf einen Block verstärkt ihn mit Material aus dem Gepäck, die linke Taste nimmt die Verstärkung wieder ab. Alles Weitere steht "
                + "auf der Seite „Verstärken, Schloss und Land“."),
            LexiconPart.Recipes(ToolItems.PlumbAndSquare),
            LexiconPart.See("guide:schutz", "guide:werkzeuge", "guide:amboss", "guide:giesskanne"));
    }

    // ---------------- Server ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.ToolsUse(player, pos, block, sneak);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveGrunting();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadGrunting(data);
}
