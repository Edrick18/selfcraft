using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Dt = Selfcraft.Core.Content.DyeingTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Was in den Geräten des Pakets Dyeing liegt, schwimmt, hängt und kriecht. Alles in Blockpixeln bei Blickrichtung 0; Hängendes um den Ursprung (das Seil).</summary>
public static partial class Models
{
    private static double Dy(int salt, int k) => Hashing.Unit(25990 + salt, k, k * 3 + 1, 5);

    // ---------------- Ware ----------------

    /// <summary>Kachel, mit der ein Stück Ware gezeichnet wird.</summary>
    public static int GoodsTile(ItemStack s)
    {
        int linen = Wardrobe.Tile(Fab.Linen);
        if (DyeGoods.IsLinen(s.Id)) return DyeingIds.LinenHue(s.Id) is { } d ? Wardrobe.Dyed(linen, d) : linen;
        if (DyeGoods.IsLeather(s.Id))
            return s.Id == GlazeIds.PinkLeather ? Wardrobe.Dyed(linen, Shades.Pink) : GlazeIds.IsDyedLeather(s.Id) ? Wardrobe.Dyed(linen, GlazeIds.LeatherDyes[s.Id - GlazeIds.LeatherFrom]) : Wardrobe.Tile(Fab.LeatherTan);
        if (s.Id is DyeingIds.RawSilk or DyeingIds.SilkThread) return Dt.Thread(s.Hue);
        if (s.Id == DyeingIds.SilkCloth) return Dt.Silk(s.Hue);
        if (WoolIds.IsColoured(s.Id))
            return WoolTiles.Of(s.Id switch { WoolIds.Yarn => WoolStuff.Yarn, WoolIds.Cloth or WoolIds.Blanket => WoolStuff.Cloth, WoolIds.Felt => WoolStuff.Felt, _ => WoolStuff.Fibre }, s.Hue);
        int main = Wardrobe.Info(s.Id) is { } g ? Wardrobe.Tile(g.Main) : linen;
        return Wardrobe.DyeOf(s) is { } hue ? Wardrobe.Dyed(main, hue) : main;
    }

    private static bool IsStrand(ushort id) => id is WoolIds.Yarn or WoolIds.Roving or WoolIds.Washed or DyeingIds.RawSilk or DyeingIds.SilkThread;

    /// <summary>
    /// Ein Stück an der Leine oder über der Küpe, um das Seil (Ursprung) gebaut, breit längs X: Tuch mit Falten, Leder mit Zipfeln, Garn und Faden als Strang, Kleider mit
    /// Ärmeln. <paramref name="tile"/> ersetzt die Farbe (die Küpe an der Luft), <paramref name="wide"/> und <paramref name="high"/> sind seine Maße.
    /// </summary>
    public static List<ModelBox> HungGoods(ItemStack s, int seed, int tile = -1, float wide = 3.5f, float high = 10.4f)
    {
        if (tile < 0) tile = GoodsTile(s);
        return IsStrand(s.Id) ? HungStrand(tile, seed, wide, high * 0.72f)
            : DyeGoods.IsLeather(s.Id) ? HungHide(tile, seed, wide, high * 0.8f)
            : ItemRegistry.Armor(s.Id) is { } worn ? HungWear(tile, wide, high, worn.Piece == ItemRegistry.Armor(ItemIds.LinenTrousers)!.Piece) // Hosen hängen am Bund, alles andere an den Schultern
            : HungCloth(tile, seed, wide, high);
    }

    /// <summary>Zwei hölzerne Klammern auf dem Seil.</summary>
    private static void Pegs(List<ModelBox> l, float half)
    {
        foreach (float x in (float[])[-half + 0.35f, half - 0.35f])
        {
            l.Add(Wb(x - 0.18f, -0.95f, 0.16f, x + 0.18f, 0.65f, 0.42f, WoPale, x));
            l.Add(Wb(x - 0.18f, -0.95f, -0.42f, x + 0.18f, 0.65f, -0.16f, WoPale, x));
            l.Add(new(x - 0.21f, 0.05f, -0.46f, x + 0.21f, 0.2f, 0.46f, WoIron));
        }
    }

    /// <summary>Tuch: über das Seil geschlagen, in sechs Falten, die nach unten breiter schwingen, unten ein Saum.</summary>
    private static List<ModelBox> HungCloth(int tile, int seed, float wide = 3.5f, float high = 10.4f)
    {
        var l = new List<ModelBox>();
        float half = wide / 2;
        l.Add(new(-half, -0.5f, -0.34f, half, 0.3f, 0.34f, tile));
        const int folds = 6;
        float w = wide / folds;
        for (int k = 0; k < folds; k++)
        {
            float x = -half + k * w, z = k % 2 == 0 ? 0.14f : -0.16f, low = -high + 0.25f * (float)Dy(1 + seed, k), mid = -high * 0.5f;
            l.Add(new(x, mid, z - 0.2f, x + w + 0.02f, -0.4f, z + 0.2f, tile, Du: seed * 0.13f));
            l.Add(new(x - 0.03f, low + 0.6f, z * 1.9f - 0.2f, x + w + 0.05f, mid + 0.7f, z * 1.9f + 0.2f, tile, Du: seed * 0.13f));
            l.Add(new(x - 0.03f, low, z * 1.9f - 0.28f, x + w + 0.05f, low + 0.65f, z * 1.9f + 0.28f, tile, Du: seed * 0.13f, Dv: 0.31f)); // Saum
        }
        Pegs(l, half);
        return l;
    }

    /// <summary>Haut mit Hals, Beinen und Bauch.</summary>
    private static List<ModelBox> HungHide(int tile, int seed, float wide, float high)
    {
        float h = wide / 2;
        var l = new List<ModelBox>
        {
            new(-h * 0.72f, -high * 0.9f, -0.16f, h * 0.72f, 0.25f, 0.16f, tile, Dv: seed * 0.2f),
            new(-h * 0.95f, -high * 0.66f, -0.13f, h * 0.95f, -high * 0.28f, 0.13f, tile),
            new(-h * 0.3f, -high, -0.13f, h * 0.3f, -high * 0.88f, 0.13f, tile),
        };
        foreach (int s in (int[])[-1, 1])
        {
            l.Add(Wt(new(s * h * 0.85f - 0.35f, -1.3f, -0.12f, s * h * 0.85f + 0.35f, 0.2f, 0.12f, tile), rz: s * 24));
            l.Add(Wt(new(s * h * 0.8f - 0.35f, -high * 0.98f, -0.12f, s * h * 0.8f + 0.35f, -high * 0.78f, 0.12f, tile), rz: s * -28));
        }
        Pegs(l, h * 0.8f);
        return l;
    }

    /// <summary>Ein Strang: Fäden in Bündeln, oben über dem Seil, unten eine Schlaufe, in der Mitte einmal umwickelt.</summary>
    private static List<ModelBox> HungStrand(int tile, int seed, float wide, float high)
    {
        var l = new List<ModelBox>();
        float half = wide * 0.38f;
        for (int k = 0; k < 5; k++)
        {
            float x = -half + (k + 0.5f) * half * 2 / 5, sway = (float)Dy(4 + seed, k) * 0.5f;
            foreach (int s in (int[])[-1, 1]) l.Add(new(x - 0.3f, -high + 0.5f + sway, s * 0.34f - 0.24f, x + 0.3f, 0.1f, s * 0.34f + 0.24f, tile, Grain: 1, Du: k * 0.21f));
            l.Add(new(x - 0.3f, -0.05f, -0.52f, x + 0.3f, 0.42f, 0.52f, tile, Grain: 2, Du: k * 0.21f));
            l.Add(new(x - 0.28f, -high + sway, -0.44f, x + 0.28f, -high + 0.6f + sway, 0.44f, tile, Grain: 2, Du: k * 0.21f));
        }
        l.Add(new(-half - 0.12f, -high * 0.56f, -0.68f, half + 0.12f, -high * 0.56f + 0.6f, 0.68f, tile, Grain: 0, Dv: 0.3f));
        return l;
    }

    /// <summary>Ein Kleid, an den Schultern oder am Bund geklammert.</summary>
    private static List<ModelBox> HungWear(int tile, float wide, float high, bool legs)
    {
        float h = wide / 2, arm = MathF.Min(1.1f, h * 0.45f);
        var l = new List<ModelBox>();
        if (legs)
        {
            l.Add(new(-h * 0.8f, -high * 0.34f, -0.42f, h * 0.8f, 0.1f, 0.42f, tile));
            foreach (int s in (int[])[-1, 1]) l.Add(Wt(new(s * h * 0.44f - h * 0.34f, -high * 0.9f, -0.36f, s * h * 0.44f + h * 0.34f, -high * 0.3f, 0.36f, tile, Du: s * 0.2f), rz: s * 2));
            Pegs(l, h * 0.8f);
            return l;
        }
        l.Add(new(-h * 0.72f, -high * 0.78f, -0.42f, h * 0.72f, 0.05f, 0.42f, tile));
        l.Add(new(-h * 0.8f, -high * 0.8f, -0.48f, h * 0.8f, -high * 0.6f, 0.48f, tile, Dv: 0.3f)); // weiter Saum
        foreach (int s in (int[])[-1, 1]) l.Add(Wt(new(s * h * 0.92f - arm / 2, -high * 0.56f, -0.34f, s * h * 0.92f + arm / 2, -0.15f, 0.34f, tile, Du: s * 0.25f), rz: s * 7));
        l.Add(new(-h * 0.26f, -0.5f, -0.46f, h * 0.26f, 0.08f, 0.46f, tile, Dv: 0.5f)); // Halsausschnitt, innen sieht man das Tuch hinten
        Pegs(l, h * 0.7f);
        return l;
    }

    // ---------------- Kessel ----------------

    /// <summary>Kachel der Brühe.</summary>
    private static int BrewTile(KettleState k) => k.Brew switch
    {
        KettleBrew.Dye => Dt.Bath(k.Plant, k.Strength),
        KettleBrew.Suds => Dt.Tile(Dt.Suds),
        KettleBrew.Lye => Dt.Tile(Dt.Lye),
        KettleBrew.Soap => Dt.Tile(Dt.SoapMass),
        _ => Ib(Icebox.TileWater),
    };

    /// <summary>Flüssigkeit im runden Gefäß: Streifen nebeneinander statt gekreuzter Quader, damit der Spiegel keine Fugen hat. Die Stufen am Rand stecken in der Wand.</summary>
    private static void Pool(List<ModelBox> l, float r, float y0, float y1, int tile)
    {
        float w = 0.4142f * r;
        const int steps = 3;
        float deep = (r - w) / steps;
        l.Add(new(8 - r, y0, 8 - w, 8 + r, y1, 8 + w, tile));
        for (int k = 0; k < steps; k++)
        {
            float half = r - (k + 0.5f) * deep, z = w + k * deep;
            l.Add(new(8 - half, y0, 8 + z, 8 + half, y1, 8 + z + deep, tile));
            l.Add(new(8 - half, y0, 8 - z - deep, 8 + half, y1, 8 - z, tile));
        }
    }

    public static float KettleLevel(int liters) => KettleFloor + 0.9f + (KettleFull - KettleFloor - 0.9f) * liters / DyeKettle.Liters;

    /// <summary>Brühe, Pflanzen oder Kokons darin und die Ware, die halb untergetaucht darin liegt.</summary>
    public static List<ModelBox> KettleContents(KettleState k, ItemStack goods, ItemStack matter)
    {
        var l = new List<ModelBox>();
        float y = KettleLevel(k.Liters);
        if (k.Liters > 0) Pool(l, KettleReach, KettleFloor, y, BrewTile(k));
        else y = KettleFloor;
        if (k.Brew == KettleBrew.Suds) // Schaumberge am Rand
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f + 0.3f, r = 3.6f + (float)Dy(8, i), size = 0.7f + 0.7f * (float)Dy(9, i);
                l.Add(new(8 + MathF.Cos(a) * r - size, y - 0.1f, 8 + MathF.Sin(a) * r - size, 8 + MathF.Cos(a) * r + size, y + size * 0.55f, 8 + MathF.Sin(a) * r + size, Dt.Tile(Dt.Suds), RotY: i * 31,
                    Ox: 8 + MathF.Cos(a) * r, Oz: 8 + MathF.Sin(a) * r));
            }
        if (!matter.IsEmpty)
        {
            int show = System.Math.Clamp(matter.Count, 1, 14);
            for (int i = 0; i < show; i++)
            {
                float a = i * 2.4f, r = 0.9f + 3.7f * MathF.Sqrt((i + 0.5f) / show);
                Piece(l, matter.Id, 8 + MathF.Cos(a) * r, y + 0.05f + (k.Liters == 0 ? i % 3 * 0.35f : 0), 8 + MathF.Sin(a) * r, i);
            }
        }
        if (!goods.IsEmpty)
        {
            int tile = GoodsTile(goods), lumps = System.Math.Clamp(2 + goods.Count / 3, 2, 5);
            for (int i = 0; i < lumps; i++)
            {
                float a = i * MathF.Tau / lumps + 0.4f, r = lumps < 3 ? 1.6f : 2.5f, x = 8 + MathF.Cos(a) * r, z = 8 + MathF.Sin(a) * r, turn = a * 57.3f + 20;
                l.Add(new(x - 2.1f, y - 1, z - 1.35f, x + 2.1f, y + 0.35f, z + 1.35f, tile, RotY: turn, RotZ: 5, Ox: x, Oy: y, Oz: z, Du: i * 0.2f));
                l.Add(new(x - 1.6f, y, z - 0.85f, x + 1.5f, y + 0.85f, z + 0.5f, tile, RotY: turn + 12, RotZ: -6, Ox: x, Oy: y, Oz: z, Du: i * 0.3f));
                l.Add(new(x - 0.9f, y + 0.1f, z - 1.2f, x + 1.1f, y + 0.6f, z + 1.2f, tile, RotY: turn + 48, Ox: x, Oy: y, Oz: z, Dv: i * 0.3f));
            }
        }
        return l;
    }

    /// <summary>Ein einzelnes Stück Pflanze, Fett oder Kokon an dieser Stelle.</summary>
    private static void Piece(List<ModelBox> l, ushort id, float x, float y, float z, int seed)
    {
        float turn = seed * 67 % 360, t = (float)Dy(12, seed);
        ModelBox At(float hx, float y0, float y1, float hz, int tile, float more = 0, float tilt = 0) => new(x - hx, y + y0, z - hz, x + hx, y + y1, z + hz, tile, RotY: turn + more, RotZ: tilt, Ox: x, Oy: y, Oz: z, Du: t);
        if (id == DyeingIds.Cocoon)
        {
            l.Add(At(0.95f, -0.45f, 0.45f, 0.45f, Dt.Tile(Dt.Cocoon)));
            l.Add(At(0.7f, -0.55f, 0.55f, 0.56f, Dt.Tile(Dt.Cocoon)));
        }
        else if (id == DyeingIds.Madder) l.Add(At(1.5f, -0.25f, 0.3f, 0.3f, Dt.Tile(Dt.MadderRoot), 0, 6 * (t - 0.5f)));
        else if (id == DyeingIds.Weld) l.Add(At(1.6f, -0.3f, 0.35f, 0.45f, Dt.Tile(Dt.WeldSpike)));
        else if (id == DyeingIds.WalnutHusk) l.Add(At(0.75f, -0.3f, 0.35f, 0.6f, Dt.Tile(Dt.Husk), 0, 14));
        else if (id == DyeingIds.OnionSkin) l.Add(At(1, -0.1f, 0.15f, 0.7f, Dt.Tile(Dt.OnionSkin), 0, 9));
        else if (DyeKettle.IsFat(id)) l.Add(At(0.9f, -0.4f, 0.5f, 0.75f, Dt.Tile(Dt.SoapMass)));
        else if (id == ItemIds.OakBark) l.Add(At(1.3f, -0.2f, 0.25f, 0.6f, BlockRegistry.TileLogSide));
        else l.Add(At(0.5f, -0.4f, 0.5f, 0.5f, Dt.Bath(DyePlant.Berries, 3))); // Beeren
    }

    /// <summary>Der Rührstock im Kessel, um seine Spitze (Ursprung) gebaut.</summary>
    public static IReadOnlyList<ModelBox> KettlePaddle => field ??= Separate(
    [
        new(-0.35f, 2.4f, -0.35f, 0.35f, 14.5f, 0.35f, WoPale, Grain: 1), new(-0.85f, 0, -0.25f, 0.85f, 3, 0.25f, WoPale, Grain: 1, Du: 0.3f), new(-0.55f, 2.9f, -0.3f, 0.55f, 3.9f, 0.3f, WoPale, Grain: 1, Du: 0.5f),
    ]);

    // ---------------- Küpe ----------------

    /// <summary>Was in der Küpe steht: Wasser, darin Waidkugeln, angesetzt gelbgrün mit blauer Haut und Blume obenauf.</summary>
    public static List<ModelBox> VatContents(WoadVat.State v, bool ready, bool spent)
    {
        var l = new List<ModelBox>();
        if (v.Liters <= 0) return l;
        float y = VatFloor + 1 + (VatFull - VatFloor - 1) * v.Liters / WoadVat.Liters;
        int tile = ready && !spent ? Dt.Bath(DyePlant.Woad, 3) : v.Balls > 0 ? Dt.Bath(DyePlant.Woad, 1) : v.Lye ? Dt.Tile(Dt.Lye) : Ib(Icebox.TileWater);
        Pool(l, VatReach, VatFloor, y, tile);
        if (!ready)
            for (int i = 0; i < v.Balls; i++)
            {
                float a = i * 1.6f + 0.5f, x = 8 + MathF.Cos(a) * 3, z = 8 + MathF.Sin(a) * 3;
                l.Add(new(x - 1, y - 0.8f, z - 0.75f, x + 1, y + 0.45f, z + 0.75f, Dt.Tile(Dt.WoadBall), RotY: i * 50, Ox: x, Oz: z));
                l.Add(new(x - 0.75f, y - 0.8f, z - 1, x + 0.75f, y + 0.4f, z + 1, Dt.Tile(Dt.WoadBall), RotY: i * 50, Ox: x, Oz: z));
            }
        else if (!spent)
            for (int i = 0; i < 6; i++) // die „Blume“: blauer Schaum
            {
                float a = i * 1.1f, r = i == 0 ? 0 : 2.2f + 2 * (float)Dy(20, i), size = 0.7f + (float)Dy(21, i) * 0.8f, x = 8 + MathF.Cos(a) * r, z = 8 + MathF.Sin(a) * r;
                l.Add(new(x - size, y - 0.1f, z - size * 0.8f, x + size, y + 0.28f, z + size * 0.8f, Wardrobe.Dyed(Wardrobe.Tile(Fab.Linen), Dye.Blue), RotY: i * 40, Ox: x, Oz: z));
            }
        return l;
    }

    // ---------------- Raupengestell ----------------

    /// <summary>Maulbeerblätter auf den drei Böden, je nach Vorrat; angefressene sind kleiner.</summary>
    public static List<ModelBox> TrayLeaves(int count)
    {
        var l = new List<ModelBox>();
        int show = System.Math.Min(27, (count * 27 + Silkworms.MostLeaves - 1) / Silkworms.MostLeaves);
        for (int i = 0; i < show; i++)
        {
            int shelf = i % 3, n = i / 3;
            float x = 3.9f + n % 3 * 3.9f + (float)Dy(30, i), z = 4.6f + n / 3 * 3 + (float)Dy(31, i), y = TrayShelves[shelf] + 0.05f + n % 2 * 0.12f, turn = (float)Dy(32, i) * 360;
            l.Add(new(x - 1.5f, y, z - 1.15f, x + 1.5f, y + 0.16f, z + 1.15f, Dt.Tile(Dt.CutLeaf), RotY: turn, RotZ: 4, Ox: x, Oy: y, Oz: z));
            l.Add(new(x - 0.9f, y + 0.02f, z - 1.5f, x + 0.9f, y + 0.19f, z + 1.5f, Dt.Tile(Dt.CutLeaf), RotY: turn, RotZ: 4, Ox: x, Oy: y, Oz: z, Du: 0.3f));
        }
        return l;
    }

    /// <summary>Eier auf Papierblättchen, eines je Gelege.</summary>
    public static List<ModelBox> TrayEggs(int clutches)
    {
        var l = new List<ModelBox>();
        for (int i = 0; i < clutches; i++)
        {
            float x = 4.6f + i % 2 * 5.6f, y = TrayShelves[2 - i / 2 % 3] + 0.05f, z = 6.6f + i % 3 * 1.3f;
            l.Add(new(x - 1.7f, y, z - 1.9f, x + 1.7f, y + 0.12f, z + 1.9f, Ck(Clutter.TileCanvas), RotY: i * 23 - 10, Ox: x, Oz: z));
            l.Add(new(x - 1.3f, y + 0.1f, z - 1.4f, x + 1.3f, y + 0.32f, z + 1.4f, Dt.Tile(Dt.Eggs), RotY: i * 23 - 10, Ox: x, Oz: z));
        }
        return l;
    }

    /// <summary>Länge einer Raupe je Stufe.</summary>
    private static float WormLength(Silkworms.Stage s) => s switch { Silkworms.Stage.Worm1 => 0.9f, Silkworms.Stage.Worm2 => 1.5f, Silkworms.Stage.Worm3 => 2.2f, _ => 2.9f };

    /// <summary>Die Raupen auf einem Boden (<paramref name="shelf"/>), jede dritte gehört zur Gruppe <paramref name="group"/>: Die Gruppen kriechen gegeneinander.</summary>
    public static List<ModelBox> TrayWorms(Silkworms.Stage stage, int clutches, int shelf, int group)
    {
        var l = new List<ModelBox>();
        int count = clutches * Silkworms.PerClutch, tile = Dt.Tile(Dt.Worm);
        float len = WormLength(stage), fat = len * 0.15f;
        for (int i = 0; i < count; i++)
        {
            if (i % 3 != shelf || i / 3 % 3 != group) continue;
            int n = i / 3;
            float x = 3.9f + n % 4 * 2.7f + (float)Dy(40, i) * 1.1f, z = 4.7f + n / 4 * 2.5f + (float)Dy(41, i) * 1.4f, y = TrayShelves[shelf] + 0.3f, turn = (float)Dy(42, i) * 360;
            const int rings = 6;
            for (int k = 0; k < rings; k++) // sechs runde Glieder, in der Mitte ein Buckel, zum Ende hin dünner
            {
                float a = -len / 2 + k * len / rings, b = a + len / rings + 0.03f, up = fat * 0.9f * MathF.Sin(MathF.PI * (k + 0.5f) / rings), r = fat * (k == 0 ? 0.7f : k % 2 == 0 ? 1 : 0.9f);
                l.Add(new(x + a, y + up + r * 0.35f, z - r, x + b, y + up + r * 1.55f, z + r, tile, RotY: turn, Ox: x, Oy: y, Oz: z, Du: k * 0.2f));
                l.Add(new(x + a + 0.01f, y + up, z - r * 0.65f, x + b - 0.01f, y + up + r * 1.9f, z + r * 0.65f, tile, RotY: turn, Ox: x, Oy: y, Oz: z, Du: k * 0.2f, Dv: 0.3f));
            }
            l.Add(new(x + len / 2, y + 0.02f, z - fat * 0.8f, x + len / 2 + fat * 1.3f, y + fat * 1.6f, z + fat * 0.8f, Dt.Tile(Dt.Husk), RotY: turn, Ox: x, Oy: y, Oz: z)); // der Kopf
        }
        return l;
    }

    /// <summary>Reisig, darin Kokons; <paramref name="share"/> sagt, wie weit sie gesponnen sind.</summary>
    public static List<ModelBox> TrayCocoons(int count, float share)
    {
        var l = new List<ModelBox>();
        int twig = WoDark, silk = Dt.Tile(Dt.Cocoon);
        for (int s = 0; s < 3; s++)
            for (int k = 0; k < 5; k++)
            {
                float x = 3.2f + k * 2.2f, y = TrayShelves[s];
                WRod(l, new(x, y + 0.1f, 11.8f), new(x + 0.7f, y + 2.9f, 6.2f + (float)Dy(50, s * 5 + k) * 2), 0.28f, twig);
                WRod(l, new(x + 0.35f, y + 1.4f, 9), new(x + 1.6f, y + 2.8f, 7.6f), 0.2f, twig);
            }
        for (int i = 0; i < count; i++)
        {
            int shelf = i % 3, n = i / 3;
            float x = 3.5f + n % 5 * 2.15f + (float)Dy(51, i) * 0.6f, z = 5.4f + n / 5 * 2.9f + (float)Dy(52, i), y = TrayShelves[shelf] + 1.1f + n % 2 * 0.9f, turn = (float)Dy(53, i) * 180;
            float r = 0.3f + 0.28f * share, h = 0.55f + 0.5f * share;
            var one = new List<ModelBox>(); // eiförmig: in der Mitte dick, an den Enden schmal
            foreach (var (share1, hy, hz) in ((float, float, float)[])[(0.5f, 1.2f, 0.8f), (0.5f, 0.8f, 1.2f), (0.68f, 1, 0.98f), (0.86f, 0.9f, 0.6f), (0.86f, 0.6f, 0.9f)])
                one.Add(new(x - h * share1, y - r * hy, z - r * hz, x + h * share1, y + r * hy, z + r * hz, silk, Du: i * 0.1f));
            one.Add(new(x - h * 1.05f, y - r * 0.5f, z - r * 0.5f, x + h * 1.05f, y + r * 0.5f, z + r * 0.5f, silk));
            l.AddRange(Tipped(one, 0, turn, 12, x, y, z));
        }
        return l;
    }

    // ---------------- Haspel ----------------

    /// <summary>Die Fäden vom Kessel (vorn, −Z) durch die Ösen zum Rad.</summary>
    public static List<ModelBox> ReelThreads()
    {
        var l = new List<ModelBox>();
        int silk = Dt.Thread(0);
        foreach (float x in (float[])[6.4f, 9.6f])
        {
            for (int k = 0; k < 3; k++) WRod(l, new(8 + (k - 1) * 1.6f + (x - 8) * 0.4f, KettleFull - 0.4f, -7.5f + k % 2), new(x, 13.5f, 2.1f), 0.1f, silk);
            WRod(l, new(x, 13.5f, 2.1f), new(x < 8 ? 6.1f : 9.9f, ReelY + 5.4f, ReelZ - 1.4f), 0.14f, silk);
        }
        return l;
    }

    // ---------------- Seifenform ----------------

    /// <summary>Die Masse in der Form: flüssig, fest oder in acht Stücke geschnitten, die beim Reifen etwas schrumpfen.</summary>
    public static List<ModelBox> MouldContents(SoapWorks.Stage stage, int scent, int bars, float ripe)
    {
        var l = new List<ModelBox>();
        int tile = Dt.Tile(stage == SoapWorks.Stage.Poured ? Dt.SoapMass : Dt.Soap + scent);
        if (stage is SoapWorks.Stage.Poured or SoapWorks.Stage.Firm)
        {
            l.Add(new(2.15f, 1, 3.75f, 13.85f, stage == SoapWorks.Stage.Poured ? 3.5f : 3.35f, 12.25f, tile));
            return l;
        }
        for (int i = 0; i < bars; i++)
        {
            float gap = 0.12f + 0.16f * ripe, x = 2.2f + i % 4 * 2.9f, z = 3.8f + i / 4 * 4.2f, h = 3.3f - 0.2f * ripe - (float)Dy(60, i) * 0.12f;
            l.Add(new(x + gap, 1.05f, z + gap, x + 2.9f - gap, h, z + 4.2f - gap, tile, Du: i * 0.23f, Dv: i * 0.17f));
            l.Add(new(x + gap + 0.15f, h - 0.02f, z + gap + 0.15f, x + 2.75f - gap, h + 0.12f, z + 4.05f - gap, tile, Du: i * 0.31f)); // gebrochene Kante
        }
        return l;
    }
}
