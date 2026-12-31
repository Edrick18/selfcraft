using System.Collections.Generic;
using System.IO;
using System.Linq;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

// Teil „Trophy“ von Bauen und Deko: Geweihhalterung, Heuballen, Galionsfigur, ausgestopfte Fische.
public sealed partial class DecoPack
{
    private const int TrophyTileCount = 29;

    internal const int TrophyBoard = 0, TrophyLeather = 1, TrophyHaySide = 2, TrophyHayEnd = 3,
        TrophyWoodDark = 4, TrophyWoodMid = 5, TrophyWoodLight = 6, TrophyWoodPale = 7, TrophyFurGrey = 8, TrophyFurPale = 9, TrophyBone = 10,
        TrophyBoneShade = 11, TrophyBlack = 12, TrophyRed = 13, TrophyAmber = 14, TrophyGold = 15, TrophyGoldDark = 16, TrophySkin = 17, TrophyTeal = 18,
        TrophyTealDark = 19, TrophyIron = 20, TrophyBrass = 21, TrophyWhite = 22, TrophyTwine = 23, TrophyStraw = 24, TrophyStrawDark = 25,
        TrophyAntler = 26, TrophyAntlerTip = 27, TrophyFurDark = 28;

    /// <summary>Kachel dieses Teils im Atlas.</summary>
    internal static int TrophyTile(int k) => ContentPacks.Of(ContentId.Deco).FirstTile + StoneTileCount + GlazeTileCount + k;

    private (byte R, byte G, byte B, byte A) TrophyTexel(int index, int x, int y)
    {
        int n = TrophyNoise(x, y, index);
        return index switch
        {
            TrophyBoard => TrophyWood(x, y, (84, 54, 34), 12, index),
            // Leder: fleckig, am Rand eine helle Naht
            TrophyLeather => x is >= 3 and <= 28 && y is >= 3 and <= 28 && (x is 3 or 28 || y is 3 or 28) && (x + y) % 4 < 2
                ? TrophyShade((196, 150, 104), 0)
                : TrophyShade((134, 76, 46), TrophyNoise(x / 3, y / 3, 17) % 17 - 8 + n % 7 - 3),
            // Heuballen von der Seite: feine Halme längs y, einzelne quer, unter den Schnüren ein Schatten
            TrophyHaySide => TrophyHaySideTexel(x, y, n),
            // Heuballen vom Ende: Halme quer durchgeschnitten, helle Ringe mit dunklem Loch
            TrophyHayEnd => TrophyHayEndTexel(x, y, n),
            TrophyWoodDark => TrophyWood(x, y, (96, 62, 40), 12, index),
            TrophyWoodMid => TrophyWood(x, y, (132, 90, 54), 12, index),
            TrophyWoodLight => TrophyWood(x, y, (170, 124, 76), 11, index),
            TrophyWoodPale => TrophyWood(x, y, (202, 166, 114), 9, index),
            TrophyFurGrey => TrophyWood(x, y, (118, 112, 104), 13, index),
            TrophyFurPale => TrophyWood(x, y, (174, 166, 150), 11, index),
            TrophyBone => TrophyShade(TrophyNoise(x / 4, y / 4, 61) % 37 == 0 ? (196, 180, 148) : (228, 218, 194), TrophyNoise(x / 3, y / 5, 62) % 13 - 6 + n % 5 - 2),
            TrophyBoneShade => TrophyShade((184, 168, 138), TrophyNoise(x / 3, y / 4, 63) % 15 - 7 + n % 5 - 2),
            TrophyBlack => TrophyShade((28, 22, 20), n % 7 - 3),
            TrophyRed => TrophyShade((150, 42, 36), TrophyNoise(x / 2, y / 3, 64) % 17 - 8),
            TrophyAmber => TrophyShade((222, 148, 34), n % 13 - 6),
            TrophyGold => TrophyShade((216, 174, 66), n % 23 == 0 ? 36 : TrophyNoise(x, y / 6, 65) % 17 - 8),
            TrophyGoldDark => TrophyWood(x, y, (168, 120, 40), 14, index),
            TrophySkin => TrophyShade((214, 166, 128), TrophyNoise(x / 4, y / 6, 66) % 9 - 4 + n % 3 - 1),
            TrophyTeal => TrophyScales(x, y, (54, 132, 134), n),
            TrophyTealDark => TrophyScales(x, y, (32, 90, 98), n),
            TrophyIron => TrophyShade((96, 98, 104), TrophyNoise(x / 2, y / 2, 67) % 19 - 9),
            TrophyBrass => TrophyShade((184, 146, 68), TrophyNoise(x, y / 8, 68) % 19 - 9 + (n % 29 == 0 ? 30 : 0)),
            TrophyWhite => TrophyShade((232, 230, 224), n % 7 - 3),
            // Schnur: schräg gedrehte Fasern
            TrophyTwine => TrophyShade((x + y) % 4 < 2 ? (146, 116, 72) : (202, 174, 118), n % 9 - 4),
            TrophyStraw => TrophyShade((TrophyNoise(x, y / 7, 69) % 3) switch { 0 => (196, 170, 88), 1 => (222, 196, 108), _ => (236, 214, 132) }, n % 9 - 4),
            TrophyStrawDark => TrophyShade((TrophyNoise(x, y / 7, 70) % 3) switch { 0 => (136, 110, 52), 1 => (158, 130, 62), _ => (176, 148, 72) }, n % 9 - 4),
            TrophyAntler => TrophyWood(x, y, (146, 112, 78), 18, index),
            TrophyAntlerTip => TrophyWood(x, y, (214, 198, 164), 8, index),
            TrophyFurDark => TrophyWood(x, y, (78, 72, 68), 11, index),
            _ => default,
        };
    }

    /// <summary>Geschnitztes Holz: Maserung längs y mit dunklen Jahresringen, dazu helle und dunkle Kerben vom Stechbeitel.</summary>
    private static (byte R, byte G, byte B, byte A) TrophyWood(int x, int y, (int R, int G, int B) tone, int grain, int seed)
    {
        int wavy = x + (TrophyNoise(0, y / 5, seed + 3) & 1);
        int d = TrophyNoise(wavy, (y + TrophyNoise(wavy, 0, seed) % 9) / 9, seed) % (2 * grain + 1) - grain;
        if (TrophyNoise(wavy, 0, seed + 1) % 6 == 0) d -= grain + 4;
        int cut = TrophyNoise(x / 3, (y + x / 3) / 2, seed + 2) % 29;
        d += cut == 0 ? 20 : cut == 1 ? -18 : 0;
        return TrophyShade(tone, d + TrophyNoise(x, y, seed + 4) % 7 - 3);
    }

    private static (byte R, byte G, byte B, byte A) TrophyHaySideTexel(int x, int y, int n)
    {
        int shift = TrophyNoise(x, 0, 5) % 11;
        var tone = (TrophyNoise(x, (y + shift) / 11, 29) % 6) switch
        {
            0 => (148, 120, 56), 1 => (176, 148, 70), 2 => (194, 166, 82), 3 => (214, 188, 100), 4 => (232, 208, 124), _ => (188, 158, 74),
        };
        // einzelne schräge Halme, die quer darüber liegen
        if (TrophyNoise((x + y * 2) / 29, (y - x + 64) / 3, 31) % 11 == 0 && (x + y * 2) % 29 < 9) tone = (228, 204, 118);
        int d = n % 11 - 5 + (TrophyNoise(x, (y + shift) / 11, 30) % 9 == 0 ? -34 : 0);
        if (y is 7 or 10 or 21 or 24) d -= 30; // Schatten an der Schnur
        if (y is 8 or 9 or 22 or 23) return TrophyShade((126, 94, 48), n % 15 - 7);
        return TrophyShade(tone, d);
    }

    private static (byte R, byte G, byte B, byte A) TrophyHayEndTexel(int x, int y, int n)
    {
        if (x is 0 or 31 || y is 0 or 31) return TrophyShade((146, 118, 54), n % 13 - 6);
        int row = y / 3, column = (x + row % 2 * 2) / 3, cx = (x + row % 2 * 2) % 3, cy = y % 3;
        var tone = (TrophyNoise(column, row, 43) % 5) switch { 0 => (156, 128, 60), 1 => (208, 184, 102), 2 => (194, 168, 88), 3 => (224, 200, 116), _ => (178, 150, 72) };
        return TrophyShade(tone, cx == 1 && cy == 1 ? -46 : n % 9 - 4);
    }

    private static (byte R, byte G, byte B, byte A) TrophyScales(int x, int y, (int R, int G, int B) tone, int n)
    {
        int row = y / 5, sx = (x + row % 2 * 3) % 6, sy = y % 5;
        bool edge = sy == 4 && sx is >= 1 and <= 4 || sy == 3 && sx is 0 or 5;
        return TrophyShade(tone, (edge ? -34 : sy == 0 ? 16 : 0) + n % 9 - 4);
    }

    /// <summary>Feste Streuung je Pixel (ohne Zufall, jeder Start gleich).</summary>
    private static int TrophyNoise(int x, int y, int seed)
    {
        uint h = unchecked((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)((seed + 1) * 83492791));
        h ^= h >> 13;
        h *= 0x5bd1e995;
        h ^= h >> 15;
        return (int)(h & 0x7fffffff);
    }

    private static (byte R, byte G, byte B, byte A) TrophyShade((int R, int G, int B) c, int d) =>
        ((byte)System.Math.Clamp(c.R + d, 0, 255), (byte)System.Math.Clamp(c.G + d, 0, 255), (byte)System.Math.Clamp(c.B + d, 0, 255), 255);

    private IEnumerable<ItemDef> TrophyItems() => Fishes.All.Select(f =>
        new ItemDef(TrophyIds.StuffedOf(f.Kind), "stuffed_" + f.Kind.ToString().ToLowerInvariant(), TrophyIds.StuffedName(f), FishItems.IconOf(f)));

    private IEnumerable<BlockDef> TrophyBlocks()
    {
        int board = TrophyTile(TrophyBoard);
        string[] names = ["Eckige Geweihhalterung", "Rautenförmige Geweihhalterung", "Schildförmige Geweihhalterung"];
        string[] keys = ["antler_mount_square", "antler_mount_diamond", "antler_mount_shield"];
        for (int shape = 0; shape < TrophyIds.Shapes; shape++)
            for (int f = 0; f < 4; f++)
            {
                // Trefferkasten aus Vintage Story: 0,15 bis 0,85 breit und hoch, ein Sechzehntel tief (auf ganze Pixel: 2 bis 14, 2 tief; vorläufig)
                var (x0, z0, x1, z1) = Anvils.TurnRect(f, 2, 0, 14, 2);
                string turn = f == 0 ? "" : "_" + f;
                yield return new BlockDef((ushort)(TrophyIds.MountOf(shape) + f), keys[shape] + turn, names[shape], RenderKind.Model, true, 1.5f,
                    TrophyIds.MountOf(shape), board, board, board)
                {
                    Interactable = true,
                    Material = BlockMaterial.Wood,
                    Box = ((byte)x0, 2, (byte)z0, (byte)x1, 14, (byte)z1),
                    ItemTile = board,
                };
            }
    }

    private IEnumerable<BlockDef> TrophyFigureBlocks()
    {
        int board = TrophyTile(TrophyBoard);
        string[] keys = ["figurehead_bear", "figurehead_gear", "figurehead_siren", "figurehead_skull", "figurehead_wolf"];
        string[] names = ["Bären-Galionsfigur", "Zahnrad-Galionsfigur", "Sirenen-Galionsfigur", "Schädel-Galionsfigur", "Wolfs-Galionsfigur"];
        for (int k = 0; k < keys.Length; k++)
            // zu sehen ist der Sockel, die Figur zeichnet der Behälter in ihrer Richtung darauf
            yield return new BlockDef((ushort)(TrophyIds.Figurehead + k), keys[k], names[k], RenderKind.Model, true, 1.5f, (ushort)(TrophyIds.Figurehead + k), board, board, board)
                { NeedsSupport = true, Material = BlockMaterial.Wood, Box = (3, 0, 4, 13, 15, 14), ItemTile = board };
    }

    private IEnumerable<BlockDef> TrophyHayBlocks()
    {
        int side = TrophyTile(TrophyHaySide), end = TrophyTile(TrophyHayEnd);
        foreach (var (id, key) in ((ushort, string)[])[(TrophyIds.Hay, "hay_bale"), (TrophyIds.HayNs, "hay_bale_1"), (TrophyIds.HayWe, "hay_bale_2")])
            yield return new BlockDef(id, key, "Heuballen", RenderKind.Opaque, true, 0.5f, TrophyIds.Hay, end, side, end) { Material = BlockMaterial.Plant };
    }

    private IEnumerable<Recipe> TrophyRecipes()
    {
        // Vintage Story „antlermount“: vier Bretter und ein Leder, je Form eine eigene Lage
        const ushort b = Grid.AnyBoard, l = ItemIds.Leather;
        yield return new Recipe(14100, new ItemStack(TrophyIds.MountOf(0), 1), [b, b, l, b, b]) { Shape = "#_#/_#_/#_#" };
        yield return new Recipe(14101, new ItemStack(TrophyIds.MountOf(1), 1), [b, b, l, b, b]) { Shape = "_#_/###/_#_" };
        yield return new Recipe(14102, new ItemStack(TrophyIds.MountOf(2), 1), [b, b, b, l, b]) { Shape = "#_#/###" };
        // Heuballen: vier mal zwei Trockengras (ein Gras je Feld gibt die Schilfmatte), und zurück in acht
        const ushort g = ItemIds.DryGrass;
        yield return new Recipe(14103, new ItemStack(TrophyIds.Hay, 1), [g, g, g, g]) { Shape = "##/##", Amounts = [2, 2, 2, 2], ByAmount = true };
        yield return new Recipe(14104, new ItemStack(g, 8), [TrophyIds.Hay]);
        // Vintage Story „figurehead“: vier Stämme (Schädel sechs) zwischen Axt, Säge, Hammer und Meißel. Die Lage unterscheidet die Figur,
        // deshalb nicht gespiegelt (gespiegelt wäre der Bär der Wolf und die Sirene das Zahnrad)
        yield return Figure(14105, 0, 2, ToolKind.Saw, ToolKind.Hammer, ToolKind.Axe, ToolKind.Chisel);
        yield return Figure(14106, 1, 2, ToolKind.Axe, ToolKind.Hammer, ToolKind.Saw, ToolKind.Chisel);
        yield return Figure(14107, 2, 2, ToolKind.Hammer, ToolKind.Axe, ToolKind.Chisel, ToolKind.Saw);
        yield return Figure(14108, 3, 3, ToolKind.Axe, ToolKind.Hammer, ToolKind.Chisel, ToolKind.Saw);
        yield return Figure(14109, 4, 2, ToolKind.Hammer, ToolKind.Saw, ToolKind.Chisel, ToolKind.Axe);

        static Recipe Figure(int id, int kind, int logs, ToolKind first, params ToolKind[] more) =>
            new(id, new ItemStack((ushort)(TrophyIds.Figurehead + kind), 1), [Grid.AnyLog, Grid.AnyLog], first)
                { Shape = "T#T/T#T", More = more, Amounts = [logs, logs], Unmirrored = true };
    }

    /// <summary>Stapel wie in Vintage Story: je größer der Fisch, desto weniger.</summary>
    private IEnumerable<(int Size, ushort[] Items)> TrophyStackRows()
    {
        ushort[] Of(params FishKind[] kinds) => [.. kinds.Select(TrophyIds.StuffedOf)];
        var eight = Of(FishKind.Pike);
        var sixteen = Of(FishKind.Carp, FishKind.Salmon, FishKind.Catfish, FishKind.Tuna);
        yield return (8, eight);
        yield return (16, sixteen);
        yield return (32, [.. Fishes.All.Select(f => TrophyIds.StuffedOf(f.Kind)).Where(id => !eight.Contains(id) && !sixteen.Contains(id))]);
    }

    /// <summary>Stapeln wie in Vintage Story bis 64.</summary>
    private IEnumerable<ushort> TrophyWholeStacks() => [TrophyIds.MountOf(0), TrophyIds.MountOf(1), TrophyIds.MountOf(2),
        .. Enumerable.Range(TrophyIds.Figurehead, TrophyIds.FigureheadEnd - TrophyIds.Figurehead).Select(i => (ushort)i)];

    private IEnumerable<LexiconPage> TrophyPages()
    {
        yield return new LexiconPage("guide:trophy", Lexicon.Craft, "Trophäen und Schmuck",
            LexiconPart.Text("Jagdbeute und Waffen, die man nicht mehr braucht, schmücken die Wand."),
            LexiconPart.Heading("Geweihhalterung"),
            LexiconPart.Text("Ein Brett an der Wand mit Leder darauf, eckig, als Raute oder als Schild. Daran hängt man ein Geweih, eine Axt, ein Schwert, eine Keule, "
                + "einen Speer, einen Bogen, einen Schild, einen ausgestopften Fisch, die Trophäe eines Tiers oder den Kopf eines Monsters."),
            LexiconPart.List("Mit dem Stück in der Hand anklicken: Es hängt.", "Mit leerer Hand anklicken: Man nimmt es wieder herunter.",
                "Fällt die Wand, fällt alles herunter."),
            LexiconPart.Recipes(TrophyIds.MountOf(0), TrophyIds.MountOf(1), TrophyIds.MountOf(2)),
            LexiconPart.Heading("Heuballen"),
            LexiconPart.Text("Trockengras fest zusammengeschnürt, für Scheune, Stall und Lager. An eine Seitenfläche gesetzt, liegt der Ballen. Er brennt leicht, "
                + "und im Raster wird wieder Trockengras daraus."),
            LexiconPart.Recipes(TrophyIds.Hay),
            LexiconPart.Heading("Galionsfigur"),
            LexiconPart.Text("Bär, Zahnrad, Sirene, Schädel oder Wolf, aus Stämmen geschnitzt. Man stellt sie als Schmuck auf den Boden oder bringt sie am Bug "
                + "eines Segelboots an."),
            LexiconPart.List("Am Boden zeigt ihr Gesicht zu dem, der sie aufstellt.", "Am fertigen Segelboot mit der Figur in der Hand anklicken.",
                "Eine andere Figur tauscht man genauso, die alte kommt zurück.", "Beim Zerlegen des Boots gibt es sie wieder."),
            LexiconPart.Recipes(TrophyIds.Figurehead, TrophyIds.Figurehead + 1, TrophyIds.Figurehead + 2, TrophyIds.Figurehead + 3, TrophyIds.Figurehead + 4),
            LexiconPart.Heading("Ausgestopfte Fische"),
            LexiconPart.Text("Ein roher Fisch zieht 18 Stunden mit einem Liter Boraxlösung im Fass. Danach hält er für immer und behält seine Größe."),
            LexiconPart.List("Er kommt an die Geweihhalterung oder liegt am Boden.", "Ein großer Fang füllt mehr vom Brett als ein kleiner."),
            LexiconPart.Show([.. Fishes.All.Select(f => TrophyIds.StuffedOf(f.Kind))]),
            LexiconPart.See("guide:rassen"));
    }

    private string? TrophySource(ushort id) => TrophyIds.IsStuffed(id) ? "Ein roher Fisch mit einem Liter Boraxlösung im Fass." : null;

    private string? TrophyUses(ushort id) => TrophyIds.IsStuffed(id) ? "Schmuck: an die Geweihhalterung oder auf den Boden." : null;

    private IReadOnlyList<ModelBox>? TrophyItemForm(ushort id) => TrophyIds.FishOf(id) is { } fish ? Models.StuffedFishForm(fish.Kind) : null;

    private IReadOnlyList<ModelBox>? TrophyBlockModel(ushort id) =>
        TrophyIds.IsMount(id) ? Models.TrophyMountModel(id) : TrophyIds.IsFigurehead(id) ? Models.FigureheadStand() : null;

    private ContentMsg? TrophyReadMessage(byte kind, BinaryReader r) => kind switch
    {
        FigureheadMsg.Number => FigureheadMsg.Read(r),
        BoatLanternMsg.Number => BoatLanternMsg.Read(r),
        _ => null,
    };

    private void TrophyApply(GameClient client, ContentMsg msg)
    {
        if (msg is FigureheadMsg figure) client.Figureheads[figure.Entity] = figure.Item;
        else if (msg is BoatLanternMsg lamp && Selfcraft.Core.World.Lanterns.Is(lamp.Item)) client.BoatLanterns[lamp.Entity] = lamp.Item;
    }

    private bool TrophyUseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) =>
        TrophyIds.IsMount(block) && !sneak && server.TrophyUseMount(player, pos);
}
