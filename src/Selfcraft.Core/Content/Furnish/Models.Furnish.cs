using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle des Pakets Furnish. Bei Blickrichtung 0 gebaut: vorn ist +Z (zum Betrachter), die Wand steht bei −Z; dann gedreht.</summary>
public static partial class Models
{
    /// <summary>Form eines Blocks; null bei Stirnrad (dreht sich), Fackelhalter (Models.Holders.cs) und allem Fremden.</summary>
    internal static IReadOnlyList<ModelBox>? FurnishBlock(ushort id)
    {
        if (FurnishIds.IsWindowDoor(id)) return WindowDoor(id);
        if (!FurnishIds.Is(id) || PowerNet.IsSpur(id) || FurnishIds.IsBrassHolder(id)) return null;
        var shape = FurnishIds.IsLargeTrough(id) ? LargeTroughHalf(FurnishIds.IsTroughRight(id))
            : FurnishIds.IsLabelChest(id) ? LabelChest(id)
            : FurnishIds.IsTreasure(id) ? TreasureChest(FurnishIds.TreasureKind(id), FurnishIds.IsAged(id))
            : FurnishIds.IsDummy(id) ? DummyShape(FurnishIds.PartOf(id))
            : FurnishIds.IsGomoku(id) ? GomokuBoard()
            : FurnishIds.IsPlaque(id) ? PlaqueShape(FurnishIds.PlaqueIndex(id))
            : FurnishIds.IsScrap(id) ? ScrapHeap(FurnishIds.ScrapKind(id))
            : Hangings.Is(id) ? HangingCell(Hangings.Of(id), Hangings.CellOf(id)) : null;
        return shape is null ? null : Hangings.Is(id) ? PictureTurn(shape, FurnishIds.Facing(id)) : WreckQuarter(shape, FurnishIds.Facing(id));
    }

    /// <summary>Form in Hand, Fach und am Boden; null nimmt die des Blocks.</summary>
    internal static IReadOnlyList<ModelBox>? FurnishItem(ushort id)
    {
        var l = new List<ModelBox>();
        if (PowerNet.IsSpur(id)) Place(l, FromMiddle([.. SpurWheel]), 1.2f, 1.2f, 1.2f, 0.85f);
        else if (FurnishIds.IsLargeTrough(id)) Place(l, LargeTroughShape(), 0, 5, 4, 0.5f);
        else if (FurnishIds.IsDummy(id) && FurnishIds.PartOf(id) is DummyPart.Whole or DummyPart.WholeTop) Place(l, WholeDummy(), 4, 0, 4, 0.5f);
        else if (FurnishIds.IsPlaque(id)) Place(l, PlaqueShape(FurnishIds.PlaqueIndex(id)), 0, 0, 7.4f, 1);
        else if (Hangings.Is(id)) return HangingItem(Hangings.Of(id));
        else if (FurnishIds.IsBrassHolder(id)) return HolderItem(id);
        else if (FurnishIds.IsStone(id)) StoneAt(l, FurnishPack.PlaqueTile(FurnishPack.StoneMetals[id - FurnishIds.Stone0]), 8, 7.2f, 8, 2.6f, 1.8f);
        else if (id == FurnishIds.MetalParts) MetalPartsForm(l);
        else if (id == FurnishIds.MetalScrap) MetalScrapForm(l);
        else return null;
        return l;
    }

    // ---------------- Stirnrad ----------------

    /// <summary>
    /// Das Rad um die Blockmitte, seine Welle zeigt nach +Z: Scheibe aus Eichenbohlen, Nabe mit Eisenscheiben, sechzehn Zähne aus Hartholz. Die Zähne reichen
    /// einen knappen Pixel über den Block hinaus, so greifen zwei Räder nebeneinander ineinander.
    /// </summary>
    private static readonly ModelBox[] SpurWheel = BuildSpurWheel();

    private static ModelBox[] BuildSpurWheel()
    {
        int oak = BlockRegistry.TileTransOak, end = BlockRegistry.TileTransOakEnd, hard = BlockRegistry.TileTransHard, iron = BlockRegistry.TileTransIron;
        var l = new List<ModelBox> { TransCore(1, 6.8f), TransCollar(6.8f, 8) };
        TransDisc(l, 6.7f, -1.7f, 1.7f, oak, end);
        TransDisc(l, 5.3f, -1.95f, 1.95f, BlockRegistry.TileTransOakUp, end); // vertieftes Feld wirkt als aufgesetzte Scheibe
        TransDisc(l, 2.9f, -2.4f, 2.9f, iron, iron);
        l.Add(new ModelBox(-1.4f, -1.4f, -2.8f, 1.4f, 1.4f, -2.4f, BlockRegistry.TileTransBrass)); // Splint am freien Ende
        for (int k = 0; k < 4; k++) // vier Eisenlaschen
            l.Add(new ModelBox(-0.7f, 2.6f, -2.15f, 0.7f, 6.4f, 2.15f, iron).Spun(k * 90 + 45));
        for (int k = 0; k < PowerNet.SpurTeeth; k++)
            l.Add(new ModelBox(-0.75f, 6.2f, -1.5f, 0.75f, 8.8f, 1.5f, hard, end).Spun(k * 360f / PowerNet.SpurTeeth));
        return [.. l];
    }

    // ---------------- Großer Futtertrog ----------------

    /// <summary>Der ganze Trog, x von 0 bis 32, neun Pixel hoch: Bohlenwanne auf drei Böcken, Eisenbänder, Stirnbretter.</summary>
    private static List<ModelBox> LargeTroughShape()
    {
        var def = BlockRegistry.Get(BlockIds.Trough);
        int board = def.TileSide, inside = def.TileTop, wood = BlockRegistry.TileStoreFrame, iron = BlockRegistry.TileStoreIron;
        var l = new List<ModelBox>();
        foreach (float x in (float[])[2.4f, 14.8f, 27.2f])
        {
            l.Add(new(x, 0, 2.4f, x + 2.4f, 4.2f, 4.8f, wood)); // Bock: zwei Beine und das Querholz
            l.Add(new(x, 0, 11.2f, x + 2.4f, 4.2f, 13.6f, wood));
            l.Add(new(x + 0.2f, 1.4f, 4.8f, x + 2.2f, 3.4f, 11.2f, wood));
        }
        l.Add(new(3, 1.7f, 7.1f, 29, 2.9f, 8.9f, wood));                       // Steg
        l.Add(new(1.4f, 3.2f, 3.6f, 30.6f, 4.4f, 12.4f, board, TopTile: inside)); // Boden
        l.Add(new(0.8f, 3.2f, 11.7f, 31.2f, 8.8f, 13, board, TopTile: inside, RotX: 14, Ox: 16, Oy: 3.2f, Oz: 11.7f));
        l.Add(new(0.8f, 3.2f, 3, 31.2f, 8.8f, 4.3f, board, TopTile: inside, RotX: -14, Ox: 16, Oy: 3.2f, Oz: 4.3f));
        foreach (float x in (float[])[5.6f, 15.3f, 25])
        {
            l.Add(new(x, 3.1f, 12.4f, x + 1.4f, 8.5f, 13.25f, iron, RotX: 14, Ox: 16, Oy: 3.2f, Oz: 11.7f));
            l.Add(new(x, 3.1f, 2.75f, x + 1.4f, 8.5f, 3.6f, iron, RotX: -14, Ox: 16, Oy: 3.2f, Oz: 4.3f));
        }
        foreach (float x in (float[])[1, 29.6f])
        {
            l.Add(new(x, 2.8f, 3.1f, x + 1.4f, 5.6f, 12.9f, board));
            l.Add(new(x, 5.6f, 2.2f, x + 1.4f, 9, 13.8f, board));
        }
        return l;
    }

    private static List<ModelBox> LargeTroughHalf(bool right)
    {
        float from = right ? 16 : 0, to = from + 16;
        return [.. LargeTroughShape().Where(b => b.X1 > from && b.X0 < to).Select(b => b with { X0 = MathF.Max(b.X0, from) - from, X1 = MathF.Min(b.X1, to) - from,
            Hide = b.Hide | (b.X1 > to ? 1 << 5 : 0) | (b.X0 < from ? 1 << 4 : 0) })]; // Schnittflächen: ungezeichnet, sonst rückte Separate sie ein, und durch die Fuge schiene das Futter
    }

    /// <summary>Futter im großen Trog: füllt beide Hälften, je voller, desto höher; gezeichnet vom linken Block aus.</summary>
    private static void LargeTroughFeed(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count == 0 || items[0].IsEmpty) return;
        float full = System.Math.Clamp((float)items[0].Count / System.Math.Max(1, Entities.Chickens.TroughRoom(items[0].Id)), 0.05f, 1);
        float top = 4.6f + 3.6f * full, wide = 0.2f + 0.9f * full;
        int tile = CargoTile(items[0].Id);
        var l = new List<ModelBox> { new(2.4f, 4.4f, 4 - wide, 29.6f, top, 12 + wide, tile) };
        for (int i = 0; i < 9; i++) // kleine Hügel, damit die Oberfläche nicht glatt ist
        {
            float x = 3 + (float)Gen.Hashing.Unit(9601, i, 0, 1) * 21, z = 4.4f + (float)Gen.Hashing.Unit(9601, i, 0, 2) * 4;
            l.Add(new(x, top - 0.3f, z, x + 3 + i % 3, top + 0.25f + i % 4 * 0.16f, z + 2.4f + i % 2, tile));
        }
        list.AddRange(WreckQuarter(l, FurnishIds.Facing(block)));
    }

    // ---------------- Truhen ----------------

    /// <summary>Die Truhe mit einer Tafel vor dem Kasten; die Überfalle hängt darüber.</summary>
    private static List<ModelBox> LabelChest(ushort id)
    {
        var l = ChestModel(id);
        l.RemoveAll(b => b is { X0: 6.3f, Y0: 5.8f } or { X0: 7.6f, Y0: 6.4f }); // Schlossblech und Schlüsselloch machen der Tafel Platz
        l.Add(new(2.2f, 1.9f, 13.95f, 13.8f, 8.3f, 14.75f, BlockRegistry.TileStoreFrame));
        l.Add(new(2.8f, 2.5f, 14.3f, 13.2f, 7.7f, LabelFront, FurnishPack.Tile(FurnishPack.TileBoard)));
        foreach (float x in (float[])[2.35f, 13.05f])
        foreach (float y in (float[])[2.05f, 7.55f])
            l.Add(new(x, y, 14.4f, x + 0.6f, y + 0.6f, 15, BlockRegistry.TileBrass));
        return l;
    }

    /// <summary>Vorderkante der beschreibbaren Fläche (Pixel) an Truhe und Tafel; davor steht die Schrift.</summary>
    public const float LabelFront = 14.9f, PlaqueFront = 0.9f;

    private static List<ModelBox> TreasureChest(int kind, bool aged)
    {
        int skin = FurnishPack.Tile(FurnishPack.TileTreasure + kind * 2 + (aged ? 1 : 0)), gold = aged ? FurnishPack.Tile(FurnishPack.TileTreasure + 1) : FurnishPack.PlaqueTile(Items.Metal.Gold),
            dark = Ck(Clutter.TileDark);
        var l = new List<ModelBox>();
        if (kind == 0)
        {
            foreach (float x in (float[])[2.2f, 11.8f])
            foreach (float z in (float[])[3.2f, 10.8f])
                l.Add(new(x, 0, z, x + 2, 1.2f, z + 2, gold)); // Füße
            l.Add(new(2.6f, 1, 3.6f, 13.4f, 5.6f, 12.4f, skin));
            l.Add(new(2.2f, 0.9f, 3.2f, 13.8f, 1.9f, 12.8f, gold));
            l.Add(new(2.1f, 5.3f, 3.1f, 13.9f, 6.3f, 12.9f, gold));
            l.Add(new(2.5f, 6.3f, 3.5f, 13.5f, 7.6f, 12.5f, skin));
            l.Add(new(2.5f, 7.6f, 4.6f, 13.5f, 8.7f, 11.4f, skin));
            foreach (float x in (float[])[2.2f, 7.2f, 12.2f]) // Zierbänder über den Deckel
            {
                l.Add(new(x, 6.3f, 3.2f, x + 1.6f, 7.9f, 12.8f, gold));
                l.Add(new(x, 7.9f, 4.3f, x + 1.6f, 9, 11.7f, gold));
            }
            l.Add(new(6.7f, 3.4f, 12.3f, 9.3f, 6.7f, 13.3f, gold));
            l.Add(new(7.5f, 4, 13.1f, 8.5f, 5.4f, 13.5f, Ck(Clutter.TileRed))); // Stein im Schloss
            return l;
        }
        l.Add(new(2.8f, 0, 3.8f, 13.2f, 6.6f, 12.2f, skin));
        l.Add(new(2.4f, 0.2f, 3.4f, 13.6f, 1.2f, 12.6f, dark));
        l.Add(new(2.4f, 6.2f, 3.4f, 13.6f, 7.1f, 12.6f, dark));
        l.Add(new(2.8f, 7.1f, 3.8f, 13.2f, 8.3f, 12.2f, skin));
        l.Add(new(2.8f, 8.3f, 5, 13.2f, 9.2f, 11, skin));
        foreach (float x in (float[])[2.6f, 11.8f]) l.Add(new(x, 1.2f, 11.8f, x + 1.6f, 6.2f, 12.7f, skin)); // Schwingen an den Ecken
        foreach (float x in (float[])[5.6f, 10.4f]) // Augen in goldenen Ringen, darüber die Federohren
        {
            SteamRound(l, 2, 11.6f, 12.8f, x, 5.2f, 1.75f, gold);
            SteamRound(l, 2, 12.4f, 13.05f, x, 5.2f, 1, Ck(Clutter.TileDark));
            l.Add(new(x - 0.3f, 5.4f, 12.9f, x + 0.3f, 6, 13.2f, FurnishPack.PlaqueTile(Items.Metal.Silver)));
            float lean = x < 8 ? 14 : -14;
            l.Add(new(x - 0.9f, 8, 11, x + 0.9f, 10.4f, 12.5f, skin, RotZ: lean, Ox: x, Oy: 8, Oz: 11.7f));
        }
        l.Add(new(7.3f, 3.2f, 12, 8.7f, 4.9f, 13.4f, gold)); // Schnabel, zugleich der Riegel
        l.Add(new(7.6f, 2.5f, 12.2f, 8.4f, 3.2f, 13.1f, gold));
        return l;
    }

    // ---------------- Schneiderpuppe ----------------

    /// <summary>
    /// So viel höher (Pixel) als eine stehende Figur sitzen Büste, Rumpf, Beine und ganze Puppe; danach richtet sich auch die Kleidung daran
    /// (game/world/DisplayRenderer.Dummy.cs).
    /// </summary>
    public static float DummyLift(DummyPart part) => part switch { DummyPart.Head => -18.4f, DummyPart.Torso => -7, _ => 1 };

    /// <summary>Körper der Puppe aus Leinen über Stroh, in den Maßen der Spielerfigur (halbe Breiten knapp darunter, damit die Kleidung außen liegt).</summary>
    private static void DummyBody(List<ModelBox> l, bool head, bool torso, bool legs, float lift)
    {
        int linen = Ck(Clutter.TileCanvas), wood = Ck(Clutter.TilePale), seam = Ck(Clutter.TileRope);
        void Mid(float half, float y0, float y1, float deep, int tile, int top = -1) => l.Add(new(8 - half, y0 + lift, 8 - deep, 8 + half, y1 + lift, 8 + deep, tile, TopTile: top));
        if (head)
        {
            Mid(1.3f, 22.6f, 24.2f, 1.2f, linen);
            Mid(2.75f, 23.8f, 29.4f, 2.6f, linen);
            Mid(2.3f, 29.4f, 29.85f, 2.2f, linen);
            Mid(0.14f, 23.9f, 29.5f, 2.68f, seam); // Naht über Gesicht und Hinterkopf
        }
        if (torso)
        {
            Mid(4.2f, 21.2f, 22.7f, 1.95f, linen);
            Mid(4, 17.6f, 21.4f, 2.1f, linen);
            Mid(3.5f, 14.4f, 17.8f, 1.8f, linen);
            Mid(0.14f, 14.6f, 21.6f, 2.18f, seam);
            foreach (int s in (int[])[-1, 1])
            {
                float x = 8 + s * 5.68f;
                l.Add(new(x - 1.05f, 14 + lift, 7, x + 1.05f, 22.7f + lift, 9, linen)); // Arm, unten ein Holzknauf
                l.Add(new(x - 0.75f, 11.4f + lift, 7.3f, x + 0.75f, 14 + lift, 8.8f, wood));
            }
        }
        if (torso || legs) Mid(3.7f, 11.8f, 14.5f, 1.95f, linen);
        if (legs)
            foreach (int s in (int[])[-1, 1])
            {
                float x = 8 + s * 2.05f;
                l.Add(new(x - 1.5f, 6 + lift, 6.3f, x + 1.5f, 12 + lift, 9.7f, linen));
                l.Add(new(x - 1.3f, 1.4f + lift, 6.5f, x + 1.3f, 6.2f + lift, 9.5f, linen));
                l.Add(new(x - 1.25f, lift, 6.6f, x + 1.25f, 1.4f + lift, 11.2f, wood)); // Holzfuß, Spitze nach vorn
            }
    }

    private static List<ModelBox> WholeDummy()
    {
        var l = new List<ModelBox>();
        DummyStand(l, 1, 0.9f);
        DummyBody(l, true, true, true, DummyLift(DummyPart.Whole));
        return l;
    }

    /// <summary>Fußbrett, unter Büste und Rumpf dazu eine Stange bis <paramref name="top"/>.</summary>
    private static void DummyStand(List<ModelBox> l, float top, float plate)
    {
        l.Add(new(3.6f, 0, 4.4f, 12.4f, plate, 11.6f, Ck(Clutter.TileOak), Grain: 0));
        l.Add(new(4.4f, 0, 3.8f, 11.6f, plate - 0.12f, 12.2f, Ck(Clutter.TileOak), Grain: 0));
        if (top <= plate + 0.2f) return;
        Disk(l, 8, 8, plate, plate + 0.7f, 1.7f, Clutter.TilePale);
        Disk(l, 8, 8, plate + 0.7f, top, 0.85f, Clutter.TilePale);
    }

    private static List<ModelBox> DummyShape(DummyPart part)
    {
        if (part is DummyPart.Whole or DummyPart.WholeTop)
        {
            float from = part == DummyPart.Whole ? 0 : 16, to = from + 16;
            return [.. WholeDummy().Where(b => b.Y1 > from && b.Y0 < to).Select(b => b with { Y0 = MathF.Max(b.Y0, from) - from, Y1 = MathF.Min(b.Y1, to) - from,
                Hide = b.Hide | (b.Y1 > to ? 1 : 0) | (b.Y0 < from ? 2 : 0) })];
        }
        var l = new List<ModelBox>();
        float lift = DummyLift(part);
        switch (part)
        {
            case DummyPart.Head:
                DummyStand(l, 3, 0.8f);
                l.Add(new(4.6f, 21.2f + lift, 6.4f, 11.4f, 22.7f + lift, 9.6f, Ck(Clutter.TileCanvas))); // Schulterstück der Büste
                DummyBody(l, true, false, false, lift);
                break;
            case DummyPart.Torso:
                DummyStand(l, 5, 0.9f);
                DummyBody(l, false, true, false, lift);
                Disk(l, 8, 8, 22.7f + lift, 23.5f + lift, 1.1f, Clutter.TilePale); // Holzknauf statt des Kopfs
                break;
            default:
                DummyStand(l, 1, 0.9f);
                DummyBody(l, false, false, true, lift);
                Disk(l, 8, 8, 14.4f + lift, 14.95f + lift, 1.2f, Clutter.TilePale);
                break;
        }
        return l;
    }

    // ---------------- Gomoku ----------------

    /// <summary>Höhe der Spielfläche in Pixeln.</summary>
    private const float GomokuTop = 1.7f;

    private static List<ModelBox> GomokuBoard()
    {
        int dark = Ck(Clutter.TileDark), oak = Ck(Clutter.TileOak);
        var l = new List<ModelBox> { new(0.5f, 0.6f, 0.5f, 15.5f, GomokuTop, 15.5f, FurnishPack.Tile(FurnishPack.TileBoard)), new(0.2f, 0.4f, 0.2f, 15.8f, 1.2f, 15.8f, oak, Grain: 0) };
        foreach (float x in (float[])[1, 13.4f])
        foreach (float z in (float[])[1, 13.4f])
            l.Add(new(x, 0, z, x + 1.6f, 0.4f, z + 1.6f, dark));
        const float a = (float)Gomoku.Start, b = 16 - a, w = 0.055f; // die Linien liegen um mehr als die Grenze in Separate übereinander, sonst versänke die eine Hälfte im Brett
        for (int i = 0; i < Gomoku.Size; i++)
        {
            float at = a + i * (float)Gomoku.Step;
            l.Add(new(at - w, GomokuTop - 0.2f, a - w, at + w, GomokuTop + 0.08f, b + w, dark));
            l.Add(new(a - w, GomokuTop - 0.2f, at - w, b + w, GomokuTop + 0.17f, at + w, dark));
        }
        foreach (int i in (int[])[3, 7, 11])
        foreach (int j in (int[])[3, 7, 11])
        {
            if ((i == 7) != (j == 7)) continue; // Punkte wie auf dem Brett üblich: vier und die Mitte
            float x = a + i * (float)Gomoku.Step, z = a + j * (float)Gomoku.Step;
            l.Add(new(x - 0.19f, GomokuTop - 0.2f, z - 0.19f, x + 0.19f, GomokuTop + 0.26f, z + 0.19f, dark));
        }
        return l;
    }

    /// <summary>Ein runder, oben gewölbter Spielstein.</summary>
    private static void StoneAt(List<ModelBox> l, int tile, float x, float y, float z, float r, float high)
    {
        float s = r * 0.62f;
        l.Add(new(x - r, y, z - s, x + r, y + high * 0.8f, z + s, tile));
        l.Add(new(x - s, y, z - r, x + s, y + high * 0.8f - 0.01f, z + r, tile));
        l.Add(new(x - s, y, z - s, x + s, y + high, z + s, tile));
    }

    private static void GomokuStones(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var l = new List<ModelBox>();
        for (int i = 0; i < items.Count && i < Gomoku.Points; i++)
        {
            if (!FurnishIds.IsStone(items[i].Id)) continue;
            float x = (float)(Gomoku.Start + i % Gomoku.Size * Gomoku.Step), z = (float)(Gomoku.Start + i / Gomoku.Size * Gomoku.Step);
            StoneAt(l, FurnishPack.PlaqueTile(FurnishPack.StoneMetals[items[i].Id - FurnishIds.Stone0]), x, GomokuTop, z, 0.41f, 0.42f);
        }
        list.AddRange(WreckQuarter(l, FurnishIds.Facing(block)));
    }

    // ---------------- Metalltafel ----------------

    private static List<ModelBox> PlaqueShape(int metal)
    {
        int sheet = FurnishPack.Tile(FurnishPack.TilePlaque + metal), nail = BlockRegistry.TileStoreIron;
        var l = new List<ModelBox> { new(0.5f, 3.4f, 0, 15.5f, 12.6f, PlaqueFront, sheet) };
        l.Add(new(0.5f, 11.9f, PlaqueFront - 0.2f, 15.5f, 12.6f, 1.25f, sheet)); // aufgebogener Rand
        l.Add(new(0.5f, 3.4f, PlaqueFront - 0.2f, 15.5f, 4.1f, 1.25f, sheet));
        l.Add(new(0.5f, 4.1f, PlaqueFront - 0.2f, 1.2f, 11.9f, 1.25f, sheet));
        l.Add(new(14.8f, 4.1f, PlaqueFront - 0.2f, 15.5f, 11.9f, 1.25f, sheet));
        foreach (float x in (float[])[1.5f, 13.7f])
        foreach (float y in (float[])[4.4f, 10.8f])
            l.Add(new(x, y, 0.6f, x + 0.8f, y + 0.8f, 1.35f, nail));
        return l;
    }

    // ---------------- Eisentür mit Fenster ----------------

    /// <summary>Blech im Eisenrahmen, oben ein vergittertes Fenster, dazu Nietreihen, Angelbänder und das Schloss.</summary>
    private static List<ModelBox> WindowDoor(ushort id)
    {
        int facing = Doors.Facing(id);
        bool open = Doors.IsOpen(id), upper = Doors.IsUpper(id);
        var (x0, _, z0, x1, _, z1) = Doors.Box(facing, open);
        var (hx, hz) = Doors.Hinge(facing);
        bool alongX = x1 - x0 > z1 - z0;
        float t0 = alongX ? z0 : x0, hinge = alongX ? hx : hz;
        int iron = BlockRegistry.TileGateIron, plate = BlockRegistry.TileGatePlate;
        var l = new List<ModelBox>();
        void Part(float a, float b, float ya, float yb, float d0, float d1, int tile)
        {
            float l0 = hinge == 0 ? a : 16 - b, l1 = hinge == 0 ? b : 16 - a;
            l.Add(alongX ? new(l0, ya, t0 + d0, l1, yb, t0 + d1, tile) : new(t0 + d0, ya, l0, t0 + d1, yb, l1, tile));
        }
        void Rivets(float y)
        {
            for (float a = 2.6f; a < 14; a += 2.7f)
            {
                Part(a, a + 0.6f, y, y + 0.6f, 0.2f, 0.45f, iron);
                Part(a, a + 0.6f, y, y + 0.6f, 1.55f, 1.8f, iron);
            }
        }
        float low = upper ? 0 : 0.1f, high = upper ? 15.9f : 16;
        Part(0.1f, 1.7f, low, high, 0.15f, 1.85f, iron);
        Part(14.3f, 15.9f, low, high, 0.15f, 1.85f, iron);
        if (upper)
        {
            Part(1.7f, 14.3f, 14.4f, 15.9f, 0.2f, 1.8f, iron);
            Part(1.7f, 14.3f, 0, 4.6f, 0.45f, 1.55f, plate); // Blech bis zur Brüstung
            Part(1.7f, 4, 4.6f, 14.4f, 0.45f, 1.55f, plate);
            Part(12, 14.3f, 4.6f, 14.4f, 0.45f, 1.55f, plate);
            Part(3.4f, 12.6f, 4.2f, 5.2f, 0.25f, 1.75f, iron); // Fensterrahmen
            Part(3.4f, 12.6f, 13, 14.6f, 0.25f, 1.75f, iron);
            Part(3.4f, 4.4f, 5.2f, 13, 0.25f, 1.75f, iron);
            Part(11.6f, 12.6f, 5.2f, 13, 0.25f, 1.75f, iron);
            foreach (float a in (float[])[6, 9.2f]) Part(a, a + 0.8f, 5.2f, 13, 0.65f, 1.35f, iron); // Gitter
            Part(4.4f, 11.6f, 8.7f, 9.5f, 0.72f, 1.28f, iron);
            Rivets(1.6f);
        }
        else
        {
            Part(1.7f, 14.3f, 0.1f, 1.7f, 0.2f, 1.8f, iron);
            Part(1.7f, 14.3f, 1.7f, 16, 0.45f, 1.55f, plate);
            Part(1.7f, 14.3f, 7, 8.2f, 0.3f, 1.7f, iron); // Querband
            Rivets(2.6f);
            Rivets(13.8f);
        }
        foreach (float y in upper ? (float[])[11] : [2.6f])
        {
            Part(0.1f, 4.4f, y, y + 1.3f, 0.04f, 0.2f, plate);
            Part(0.1f, 4.4f, y, y + 1.3f, 1.8f, 1.96f, plate);
        }
        if (!upper)
        {
            Part(11.8f, 15, DoorHandleY - 2, DoorHandleY + 1.3f, 0.1f, 1.9f, iron);
            Part(12.4f, 13.2f, DoorHandleY - 1.2f, DoorHandleY + 0.4f, 0, 0.1f, plate);
            Part(12.4f, 13.2f, DoorHandleY - 1.2f, DoorHandleY + 0.4f, 1.9f, 2, plate);
        }
        return l;
    }

    // ---------------- Messing-Fackelhalter ----------------

    /// <summary>Messing: ein geschweiftes Schild mit Buckel, davor zwei Arme, die sich zur Fackel hin einrollen, und ein doppelter Ring mit Tropfschale.</summary>
    private static void BrassHolder(List<ModelBox> list, HolderPose pose, int brass)
    {
        Slab(list, 6.3f, 5, 0, 9.7f, 11, 0.5f, brass);
        Slab(list, 5.7f, 6.6f, 0.02f, 10.3f, 9.4f, 0.46f, brass);
        Slab(list, 7, 11, 0.02f, 9, 12.2f, 0.46f, brass);
        Slab(list, 7.5f, 12.2f, 0.04f, 8.5f, 13, 0.6f, brass);
        Slab(list, 7, 4, 0.02f, 9, 5, 0.46f, brass);
        Slab(list, 7.2f, 9.2f, 0.5f, 8.8f, 10.6f, 0.95f, brass);
        foreach (float x in (float[])[6.5f, 8.9f])
            Curl(list, x, x + 0.6f, 0.6f, brass, (0.4f, 8.6f), (1.6f, 8.2f), (2.6f, 6.9f), (2.4f, 5.6f), (1.5f, 5.6f));
        Curl(list, 7.5f, 8.5f, 0.7f, brass, (0.4f, 4.8f), (1.4f, 3.6f), (2.6f, 3.4f));
        Slab(list, 6.6f, 3.4f, 1.3f, 9.4f, 3.9f, 4, brass); // Tropfschale
        Slab(list, 6.2f, 3.8f, 1.7f, 9.8f, 4.3f, 3.7f, brass);
        Ring(list, pose, 1.4f, 2.3f, 1.08f, 0.4f, brass);
        Ring(list, pose, 4.4f, 5.3f, 1.08f, 0.4f, brass);
    }

    // ---------------- Schrott ----------------

    /// <summary>Altes, dunkel verrostetes Eisen, gezählt wie die Kacheln des Zierats.</summary>
    private static readonly int OldRust = FurnishPack.Tile(FurnishPack.TileScrap) - Clutter.Tile(0);

    private static List<ModelBox> ScrapHeap(int kind)
    {
        int[] mix = [OldRust, Clutter.TileIron, OldRust, Clutter.TileCopper, OldRust, Clutter.TileRust, OldRust];
        var l = new List<ModelBox>();
        switch (kind)
        {
            case 0:
                Scatter(l, 9610, 4, 5.4f, 5.4f, 10.6f, 10.6f, 1.2f, 2.4f, 0.8f, mix);
                Rod3(l, 5.6f, 0.4f, 9.6f, 10.4f, 1.3f, 7, 0.6f, OldRust);
                break;
            case 1:
                Scatter(l, 9611, 8, 3.6f, 3.6f, 12.4f, 12.4f, 1.5f, 3.2f, 1.3f, mix);
                Rod3(l, 4, 0.5f, 11, 12, 2.4f, 6, 0.7f, OldRust);
                RimXZ(l, 6.6f, 6.4f, 0.8f, 1.5f, 2, 0.6f, OldRust);
                break;
            case 2:
                Scatter(l, 9612, 14, 2.8f, 2.8f, 13.2f, 13.2f, 1.8f, 4, 2.6f, mix);
                Rod3(l, 2.6f, 0.6f, 12, 13, 4.2f, 5.4f, 0.8f, OldRust);
                Rod3(l, 11.4f, 0.6f, 12.6f, 6, 4.6f, 5, 0.7f, Clutter.TileIron);
                RimXZ(l, 6.4f, 7, 2, 2.8f, 2.8f, 0.7f, OldRust);
                Ct(l, 8.6f, 2.8f, 8, 12.4f, 3.3f, 12, Clutter.TileIron, rx: 16, ry: 24);
                break;
            case 3:
                Scatter(l, 9613, 22, 1.8f, 1.8f, 14.2f, 14.2f, 2, 5, 4.6f, mix);
                Rod3(l, 1.6f, 0.7f, 12.6f, 13.6f, 6.6f, 5, 0.9f, OldRust);
                Rod3(l, 13, 0.7f, 13, 5, 7.2f, 5.6f, 0.8f, Clutter.TileIron);
                Rod3(l, 8, 1, 14.4f, 9.4f, 6.8f, 3, 0.7f, Clutter.TileCopper);
                RimXZ(l, 6.6f, 7, 3.6f, 4.6f, 3.4f, 0.9f, OldRust);
                Ct(l, 7.6f, 4.6f, 7, 12.6f, 5.2f, 12, Clutter.TileIron, rx: 20, ry: 24);
                break;
            default: // an der Wand: der Haufen steigt nach hinten an, lange Stücke lehnen
                Scatter(l, 9614, 12, 1.8f, 5, 14.2f, 11, 2, 4.4f, 2.2f, mix);
                Scatter(l, 9615, 12, 1.8f, 1.4f, 14.2f, 5.4f, 2.4f, 5, 5.4f, mix);
                Rod3(l, 3.4f, 0.6f, 9, 4.6f, 12, 0.7f, 0.9f, OldRust);
                Rod3(l, 6, 0.6f, 8.4f, 5.4f, 9.6f, 0.8f, 0.7f, Clutter.TileCopper);
                Rod3(l, 11.6f, 0.6f, 9.4f, 10.2f, 11, 0.8f, 1, Clutter.TileIron);
                RimXY(l, 11.6f, 6.4f, 0.6f, 1.5f, 3.4f, 0.8f, OldRust); // ein Radreifen an der Mauer
                Ct(l, 5.6f, 3, 1.6f, 9.6f, 9, 2.1f, OldRust, rx: 14, rz: 6);
                break;
        }
        return l;
    }

    /// <summary>Metallteile: ein Zahnrad, ein Bolzen und ein Winkel.</summary>
    private static void MetalPartsForm(List<ModelBox> l)
    {
        int iron = Ck(Clutter.TileIron);
        for (int k = 0; k < 4; k++) l.Add(new(6.4f - 3.1f, 6, 7.6f - 0.8f, 6.4f + 3.1f, 7, 7.6f + 0.8f, iron, RotY: k * 45, Ox: 6.4f, Oy: 6, Oz: 7.6f));
        SteamRound(l, 1, 5.95f, 7.1f, 6.4f, 7.6f, 2.3f, iron);
        SteamRound(l, 1, 7, 7.6f, 6.4f, 7.6f, 0.9f, Ck(Clutter.TileBrass));
        Rod3(l, 9.6f, 6.6f, 11.6f, 11.6f, 6.8f, 6.4f, 0.9f, Clutter.TileBrass);
        Ct(l, 8.8f, 6, 11, 10.6f, 7.2f, 12.6f, Clutter.TileBrass, ry: 21);
        Ct(l, 10.6f, 6, 4, 13, 6.6f, 5.4f, OldRust, ry: -16);
        Ct(l, 10.4f, 6, 4, 11, 8, 5.5f, OldRust, ry: -16);
    }

    /// <summary>Metallschrott: verbogene Blechstücke und ein krummer Nagel.</summary>
    private static void MetalScrapForm(List<ModelBox> l)
    {
        Ct(l, 3.6f, 6, 5, 8.6f, 6.5f, 10, OldRust, rz: 8, ry: 14);
        Ct(l, 7.6f, 6.6f, 6.4f, 12, 7.1f, 11.4f, Clutter.TileIron, rz: -14, ry: -20);
        Ct(l, 6, 7, 4.4f, 9.6f, 7.4f, 8, OldRust, rx: 18, ry: 36);
        Rod3(l, 4.6f, 7.2f, 11, 9.4f, 8, 9.2f, 0.7f, OldRust);
        Rod3(l, 9.4f, 8, 9.2f, 11.6f, 7.4f, 6, 0.6f, OldRust);
    }

    // ---------------- Gemälde und Wandteppiche ----------------

    private static List<ModelBox> HangingCell(HangingDef h, (int Col, int Row) at)
    {
        var l = new List<ModelBox>();
        HangingParts(l, h, at.Col, at.Row, 0, 0, 0, 16);
        // zur Nachbarzelle hin sind die Schnittflächen ungezeichnet, sonst rückte Separate sie ein, und man sähe die Fuge
        int inner = (at.Row > 0 ? 1 : 0) | (at.Row < h.High - 1 ? 2 : 0) | (at.Col > 0 ? 16 : 0) | (at.Col < h.Wide - 1 ? 32 : 0);
        return [.. l.Select(b => b with { Hide = b.Hide | inner & ((b.Y1 >= 16 ? 1 : 0) | (b.Y0 <= 0 ? 2 : 0) | (b.X0 <= 0 ? 16 : 0) | (b.X1 >= 16 ? 32 : 0)) })];
    }

    /// <summary>Das ganze Bild auf Blockgröße verkleinert.</summary>
    private static List<ModelBox> HangingItem(HangingDef h)
    {
        float cell = 15f / System.Math.Max(h.Wide, h.High), x = 8 - cell * h.Wide / 2, y = 8 - cell * h.High / 2;
        var l = new List<ModelBox>();
        for (int row = 0; row < h.High; row++)
        for (int col = 0; col < h.Wide; col++)
            HangingParts(l, h, col, row, x + col * cell, y + (h.High - 1 - row) * cell, 7.4f, cell);
        return l;
    }

    /// <summary>Eine Zelle an der Stelle (x, y, z), <paramref name="size"/> Pixel breit; Rahmen und Stange nur an den Außenkanten.</summary>
    private static void HangingParts(List<ModelBox> l, HangingDef h, int col, int row, float x, float y, float z, float size)
    {
        int tile = Hangings.TileOf(h, row * h.Wide + col);
        float k = size / 16, zoom = 16 / size;
        bool left = col == 0, right = col == h.Wide - 1, top = row == 0, bottom = row == h.High - 1;
        ModelBox Sheet(float x0, float y0, float x1, float y1, float back, float front) => new(x + x0 * k, y + y0 * k, z + back * k, x + x1 * k, y + y1 * k, z + front * k, tile,
            Zoom: zoom, Du: -x / 16 * zoom, Dv: -(1 - (y + size) / 16) * zoom);
        void Bar(float x0, float y0, float x1, float y1, float back, float front, int stuff, int grain) =>
            l.Add(new(x + x0 * k, y + y0 * k, z + back * k, x + x1 * k, y + y1 * k, z + front * k, stuff, Grain: grain));
        if (h.Cloth)
        {
            int rod = Ck(Clutter.TileOak), knob = Ck(Clutter.TileBrass);
            l.Add(Sheet(left ? 0.5f : 0, 0, right ? 15.5f : 16, top ? 15.2f : 16, 0.35f, 0.65f));
            if (!top) return;
            Bar(left ? 0.2f : 0, 14.7f, right ? 15.8f : 16, 15.7f, 0.1f, 1.15f, rod, 0);
            if (left) Bar(0, 14.5f, 0.5f, 15.9f, 0.05f, 1.35f, knob, 1);
            if (right) Bar(15.5f, 14.5f, 16, 15.9f, 0.05f, 1.35f, knob, 1);
            for (float a = left ? 1.4f : 0.7f; a < 15; a += 2.6f) Bar(a, 14.55f, a + 0.7f, 15.85f, 0.3f, 1.3f, Ck(Clutter.TileRope), 1); // Schlaufen
            return;
        }
        const float w = 1.2f;
        int wood = Ck(Clutter.TileDark), gilt = Ck(Clutter.TileGold);
        l.Add(Sheet(left ? 0.4f : 0, bottom ? 0.4f : 0, right ? 15.6f : 16, top ? 15.6f : 16, 0, 0.6f));
        if (top) { Bar(0, 16 - w, 16, 16, 0, 1.2f, wood, 0); Bar(left ? w : 0, 16 - w - 0.35f, right ? 16 - w : 16, 16 - w, 0, 0.9f, gilt, 0); }
        if (bottom) { Bar(0, 0, 16, w, 0, 1.2f, wood, 0); Bar(left ? w : 0, w, right ? 16 - w : 16, w + 0.35f, 0, 0.9f, gilt, 0); }
        if (left) { Bar(0, bottom ? w : 0, w, top ? 16 - w : 16, 0, 1.15f, wood, 1); Bar(w, bottom ? w : 0, w + 0.35f, top ? 16 - w : 16, 0, 0.88f, gilt, 1); }
        if (right) { Bar(16 - w, bottom ? w : 0, 16, top ? 16 - w : 16, 0, 1.15f, wood, 1); Bar(16 - w - 0.35f, bottom ? w : 0, 16 - w, top ? 16 - w : 16, 0, 0.88f, gilt, 1); }
    }
}
