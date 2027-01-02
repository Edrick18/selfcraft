using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Dt = Selfcraft.Core.Content.DyeingTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Die Gegenstände des Pakets Dyeing in Hand, Fach und am Boden, um die Blockmitte gebaut.</summary>
public static partial class Models
{
    internal static IReadOnlyList<ModelBox>? DyeingThing(ushort id)
    {
        if (DyeingIds.IsShadeLinen(id)) // derselbe Ballen wie beim gefärbten Leinen
        {
            var d = DyeingIds.ShadeIn(id)!.Value;
            return Separate(MfFit(MfLinenRoll(Wardrobe.Dyed(Wardrobe.Tile(Fab.Linen), d), Wardrobe.Dyed(Wardrobe.Tile(Fab.Hem), d)), 10));
        }
        var form = id switch
        {
            DyeingIds.MadderSeeds => SeedPinch(Dt.Tile(Dt.MadderRoot), 0.62f, 0.5f, 22),
            DyeingIds.WoadSeeds => SeedPinch(Dt.Tile(Dt.WoadBall), 1.05f, 0.24f, 16),
            DyeingIds.WeldSeeds => SeedPinch(Dt.Tile(Dt.Husk), 0.36f, 0.34f, 40),
            DyeingIds.Madder => MadderForm(),
            DyeingIds.WoadLeaves => WoadForm(),
            DyeingIds.Weld => WeldForm(),
            DyeingIds.WalnutHusk => HuskForm(),
            DyeingIds.OnionSkin => OnionForm(),
            DyeingIds.WoadBall => WoadBallForm(),
            DyeingIds.MulberryLeaves => MulberrySprig(),
            DyeingIds.SilkEggs => EggsForm(),
            DyeingIds.Cocoon => CocoonForm(),
            DyeingIds.RawSilk => HankForm(),
            DyeingIds.SilkThread => BobbinForm(),
            DyeingIds.SilkCloth => SilkFold(),
            DyeingIds.Soda => SodaForm(),
            DyeingIds.Parachute => ParachuteForm(),
            _ when DyeingIds.IsSoap(id) => SoapForm(id),
            _ => null,
        };
        return form is not null ? Separate(form) : OrchardModels.Item(id, ContentPacks.Of(ContentId.Orchard).FirstTile);
    }

    /// <summary>Eine Prise Samen auf einem Läppchen.</summary>
    private static List<ModelBox> SeedPinch(int tile, float size, float high, int count)
    {
        int cloth = Ck(Clutter.TileCanvas);
        var l = new List<ModelBox> { new(3.6f, 5, 3.9f, 12.4f, 5.35f, 12.1f, cloth, RotY: 8, Ox: 8, Oz: 8) };
        foreach (var (x, z, turn) in ((float, float, float)[])[(3.9f, 8, 90), (12.1f, 8, 90), (8, 4.1f, 0), (8, 11.9f, 0)]) // aufgestellter Rand
            l.Add(new(x - 3.6f, 5.1f, z - 0.3f, x + 3.6f, 6.2f, z + 0.3f, cloth, RotY: turn + 8, RotX: turn == 0 ? z < 8 ? -28 : 28 : 0, RotZ: 0, Ox: x, Oy: 5.1f, Oz: z));
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.4f, r = 2.9f * MathF.Sqrt((i + 0.5f) / count), y = 5.35f + (1 - r / 2.9f) * 1.5f, x = 8 + MathF.Cos(a) * r, z = 8 + MathF.Sin(a) * r;
            l.Add(new(x - size, y, z - size * 0.6f, x + size, y + high * 2, z + size * 0.6f, tile, RotY: i * 73, RotZ: i * 17 % 30 - 15, Ox: x, Oy: y, Oz: z, Du: i * 0.13f));
        }
        return l;
    }

    /// <summary>Drei verzweigte Krappwurzeln, oben zusammengebunden.</summary>
    private static List<ModelBox> MadderForm()
    {
        int root = Dt.Tile(Dt.MadderRoot), cord = Ck(Clutter.TileRope);
        var l = new List<ModelBox>();
        foreach (var (dx, z, s) in ((float, float, int)[])[(-1, 7.4f, 0), (0.2f, 8.6f, 1), (1.3f, 7.9f, 2)])
        {
            WRod(l, new(8 + dx * 0.5f, 13.6f, z), new(8 + dx * 1.4f, 9, z + 0.3f), 1.15f, root);
            WRod(l, new(8 + dx * 1.4f, 9.2f, z + 0.3f), new(8 + dx * 2.6f + 0.4f, 5, z - 0.2f), 0.9f, root);
            WRod(l, new(8 + dx * 2.6f + 0.4f, 5.2f, z - 0.2f), new(8 + dx * 3 - 0.3f, 2, z + 0.4f), 0.55f, root);
            WRod(l, new(8 + dx * 1.4f, 8.6f, z), new(8 + dx * 1.4f + 2.2f - s * 1.7f, 5.4f, z + 1.4f), 0.5f, root);
            WRod(l, new(8 + dx * 2, 6.6f, z), new(8 + dx * 2 - 1.5f + s * 0.8f, 4, z - 1.3f), 0.38f, root);
        }
        l.Add(new(6.5f, 11.6f, 6.6f, 9.6f, 12.4f, 9.6f, cord, Grain: 0));
        return l;
    }

    /// <summary>Lange Waidblätter, am Grund gebündelt, jedes in drei Stücken nach außen gebogen.</summary>
    private static List<ModelBox> WoadForm()
    {
        int leaf = Dt.Tile(Dt.WoadLeaf);
        var l = new List<ModelBox>();
        for (int k = 0; k < 6; k++)
        {
            float turn = k * 60 + 15, lean = 10 + k % 3 * 7;
            var one = new List<ModelBox>
            {
                new(7.5f, 2, 7.8f, 8.5f, 5.4f, 8.1f, leaf, Zoom: 0.5f), new(6.9f, 5, 7.85f, 9.1f, 9.6f, 8.1f, leaf, Zoom: 0.8f), new(7.1f, 9.3f, 7.85f, 8.9f, 12.8f, 8.1f, leaf, RotX: 16, Ox: 8, Oy: 9.4f, Oz: 8, Zoom: 0.8f),
                new(7.6f, 12.3f, 8.7f, 8.4f, 14.1f, 8.95f, leaf, RotX: 26, Ox: 8, Oy: 12.4f, Oz: 8.8f),
            };
            l.AddRange(Tipped(one, lean, turn, 0, 8, 2, 8));
        }
        l.Add(new(7, 2.9f, 7, 9, 3.6f, 9, Ck(Clutter.TileRope), Grain: 0));
        return l;
    }

    /// <summary>Ein Bund Wau: lange dünne Stängel mit dichten Blütenähren.</summary>
    private static List<ModelBox> WeldForm()
    {
        int stalk = Ck(Clutter.TileStraw), spike = Dt.Tile(Dt.WeldSpike);
        var l = new List<ModelBox>();
        for (int k = 0; k < 5; k++)
        {
            float lean = (k - 2) * 7, x = 8 + (k - 2) * 0.55f, z = 8 + (k % 2 - 0.5f) * 1.2f, high = 14.4f - k % 3 * 0.9f;
            var one = new List<ModelBox>
            {
                new(x - 0.22f, 1.6f, z - 0.22f, x + 0.22f, 8, z + 0.22f, stalk, Grain: 1),
                new(x - 0.55f, 7.4f, z - 0.55f, x + 0.55f, high - 1.8f, z + 0.55f, spike, Du: k * 0.2f), new(x - 0.4f, high - 2, z - 0.4f, x + 0.4f, high, z + 0.4f, spike, Du: k * 0.3f),
                new(x + 0.1f, 5.6f, z - 0.5f, x + 1.7f, 5.8f, z + 0.1f, Dt.Tile(Dt.WoadLeaf), RotZ: 24, Ox: x, Oy: 5.6f, Oz: z),
            };
            l.AddRange(Tipped(one, 0, 0, -lean, x, 3, z));
        }
        l.Add(new(6.6f, 3.6f, 6.9f, 9.4f, 4.4f, 9.1f, Ck(Clutter.TileRope), Grain: 0));
        return l;
    }

    /// <summary>Drei Viertel einer grünbraunen Walnussschale, innen dunkler.</summary>
    private static List<ModelBox> HuskForm()
    {
        int husk = Dt.Tile(Dt.Husk), inner = WoDark;
        var l = new List<ModelBox>();
        foreach (var (x, z, turn, tip) in ((float, float, float, float)[])[(5.3f, 6.4f, 20, 0), (10.9f, 7, 130, 14), (7.9f, 11, 250, -10)])
        {
            var one = new List<ModelBox>
            {
                new(x - 1.6f, 5, z - 1.6f, x + 1.6f, 5.6f, z + 1.6f, husk), new(x - 2.2f, 5.5f, z - 2.1f, x - 1.5f, 7.6f, z + 2.1f, husk, Du: 0.2f), new(x - 1.7f, 5.5f, z + 1.4f, x + 1.7f, 7.4f, z + 2.1f, husk, Du: 0.4f),
                new(x - 1.7f, 5.5f, z - 2.1f, x + 0.9f, 7, z - 1.4f, husk, Du: 0.6f), new(x - 1.5f, 5.55f, z - 1.4f, x + 1.5f, 5.75f, z + 1.4f, inner),
                new(x - 2.5f, 5.9f, z - 1.2f, x - 2.1f, 7.1f, z + 1.2f, husk),
            };
            l.AddRange(Tipped(one, tip, turn, 0, x, 5, z));
        }
        return l;
    }

    /// <summary>Dünne, gerollte Zwiebelschalen übereinander.</summary>
    private static List<ModelBox> OnionForm()
    {
        int skin = Dt.Tile(Dt.OnionSkin);
        var l = new List<ModelBox>();
        for (int k = 0; k < 6; k++)
        {
            float a = k * 1.15f, x = 8 + MathF.Cos(a) * (k == 0 ? 0 : 2.5f), z = 8 + MathF.Sin(a) * (k == 0 ? 0 : 2.3f), y = 5 + (k == 0 ? 1.1f : k % 2 * 0.5f);
            var one = new List<ModelBox>
            {
                new(x - 1.2f, y, z - 2.1f, x + 1.2f, y + 0.22f, z + 2.1f, skin, Du: k * 0.2f), new(x + 1.1f, y, z - 1.8f, x + 2.3f, y + 0.22f, z + 1.8f, skin, RotZ: 42, Ox: x + 1.1f, Oy: y, Oz: z, Du: k * 0.2f + 0.3f),
                new(x - 2.3f, y, z - 1.7f, x - 1.1f, y + 0.22f, z + 1.7f, skin, RotZ: -50, Ox: x - 1.1f, Oy: y, Oz: z, Du: k * 0.2f + 0.6f),
            };
            l.AddRange(Tipped(one, k * 13 % 24 - 12, k * 66, 0, x, y, z));
        }
        return l;
    }

    /// <summary>Getrocknete Kugel aus gestampftem Waid, mit den Druckstellen der Hände.</summary>
    private static List<ModelBox> WoadBallForm()
    {
        int tile = Dt.Tile(Dt.WoadBall);
        var l = new List<ModelBox>();
        for (int t = 0; t < 6; t++)
            l.Add(new(8 - 3.9f, 8 - 3.2f, 8 - 3.2f, 8 + 3.9f, 8 + 3.2f, 8 + 3.2f, tile, RotX: t * 47, RotY: t * 61, RotZ: t * 29, Ox: 8, Oy: 8, Oz: 8, Du: t * 0.19f));
        foreach (var (x, y, z) in ((float, float, float)[])[(5.6f, 11.4f, 8.6f), (9.6f, 11.6f, 7), (8, 9, 12.2f)]) l.Add(new(x - 0.7f, y - 0.4f, z - 0.5f, x + 0.7f, y + 0.4f, z + 0.5f, Ck(Clutter.TileStraw), RotY: x * 30, Ox: x, Oy: y, Oz: z));
        return l;
    }

    /// <summary>Ein Zweig mit fünf Maulbeerblättern.</summary>
    private static List<ModelBox> MulberrySprig()
    {
        int leaf = Dt.Tile(Dt.CutLeaf), twig = WoDark;
        var l = new List<ModelBox>();
        WRod(l, new(7.2f, 1.6f, 8), new(8.3f, 8, 8), 0.55f, twig);
        WRod(l, new(8.3f, 7.8f, 8), new(7.8f, 13, 8.2f), 0.4f, twig);
        foreach (var (y, turn, size, lean) in ((float, float, float, float)[])[(5, 70, 1.15f, 58), (7, 250, 1.25f, 52), (9, 110, 1.1f, 44), (10.6f, 290, 1, 40), (12.4f, 180, 0.85f, 18)])
        {
            var one = new List<ModelBox>
            {
                new(7.85f, y, 7.85f, 8.15f, y + 1.3f, 8.15f, twig), new(8 - 1.9f * size, y + 1, 7.87f, 8 + 1.9f * size, y + 4 * size, 8.13f, leaf), new(8 - 1.3f * size, y + 0.8f, 7.89f, 8 + 1.3f * size, y + 4.9f * size, 8.11f, leaf, Du: 0.2f),
                new(7.9f, y + 1, 7.8f, 8.1f, y + 4.5f * size, 8.2f, Dt.Tile(Dt.WoadLeaf)), // die Rippe
            };
            l.AddRange(Tipped(one, lean, turn, 0, 8, y, 8));
        }
        return l;
    }

    /// <summary>Ein Gelege auf einem Maulbeerblatt.</summary>
    private static List<ModelBox> EggsForm()
    {
        int leaf = Dt.Tile(Dt.CutLeaf), egg = Dt.Tile(Dt.Cocoon);
        var l = new List<ModelBox>
        {
            new(3.4f, 6, 4.6f, 11.6f, 6.35f, 11.4f, leaf), new(4.6f, 6.02f, 3.6f, 10.4f, 6.37f, 12.4f, leaf, Du: 0.2f), new(11.4f, 6.05f, 6, 13, 6.33f, 10, leaf, Du: 0.4f), new(1.4f, 6.05f, 7.75f, 12.4f, 6.5f, 8.25f, Dt.Tile(Dt.WoadLeaf)),
        };
        for (int i = 0; i < 23; i++) // dicht an dicht in Bögen gelegt
        {
            int row = i / 6, n = i % 6;
            float x = 5.4f + n * 0.95f + row % 2 * 0.45f, z = 6 + row * 0.95f + MathF.Abs(n - 2.5f) * 0.16f;
            l.Add(new(x - 0.38f, 6.35f, z - 0.38f, x + 0.38f, 6.95f, z + 0.38f, egg, RotY: i * 19, Ox: x, Oz: z));
        }
        return l;
    }

    /// <summary>Zwei Kokons in loser Flockseide.</summary>
    private static List<ModelBox> CocoonForm()
    {
        int silk = Dt.Tile(Dt.Cocoon);
        var l = new List<ModelBox>();
        foreach (var (x, y, z, turn, k) in ((float, float, float, float, float)[])[(6.2f, 7, 6.9f, 24, 1), (10.2f, 7.2f, 10, -35, 0.92f)])
        {
            var one = new List<ModelBox>();
            SteamRound(one, 0, x - 1.9f * k, x + 1.9f * k, y, z, 2.35f * k, silk);
            SteamRound(one, 0, x - 3.1f * k, x + 3.1f * k, y, z, 1.95f * k, silk);
            SteamRound(one, 0, x - 3.7f * k, x + 3.7f * k, y, z, 1.25f * k, silk);
            l.AddRange(Tipped(one, 0, turn, 6, x, y, z));
        }
        foreach (var (ax, ay, az, bx, by, bz) in ((float, float, float, float, float, float)[])[(3, 5.4f, 9.6f, 7.4f, 5, 11), (12.6f, 5.6f, 6.4f, 9.4f, 5, 5.2f), (6.8f, 9.4f, 8.6f, 9.6f, 9.6f, 9.4f)])
            WRod(l, new(ax, ay, az), new(bx, by, bz), 0.16f, Dt.Thread(0));
        return l;
    }

    /// <summary>Rohseide: ein Strang, zur Docke gedreht, mit Schlaufe an jedem Ende.</summary>
    private static List<ModelBox> HankForm()
    {
        int silk = Dt.Thread(0);
        var l = new List<ModelBox>();
        for (int k = 0; k < 8; k++) // zwei umeinander gewundene Bündel
            foreach (int s in (int[])[0, 1])
            {
                float y = 3.1f + k * 1.4f, a = (k * 42 + s * 180) * MathF.PI / 180, x = 8 + MathF.Cos(a) * 1.15f, z = 8 + MathF.Sin(a) * 1.15f;
                l.Add(new(x - 1.15f, y - 0.25f, z - 1.15f, x + 1.15f, y + 1.65f, z + 1.15f, silk, RotY: -k * 42, RotZ: 0, Ox: x, Oy: y, Oz: z, Grain: 1, Du: k * 0.17f + s * 0.4f));
            }
        foreach (var (y, h) in ((float, float)[])[(13.9f, 1.3f), (1.3f, 1.3f)])
        {
            l.Add(new(6.3f, y, 7.5f, 7.1f, y + h, 8.5f, silk, Grain: 1));
            l.Add(new(8.9f, y, 7.5f, 9.7f, y + h, 8.5f, silk, Grain: 1));
            l.Add(new(6.3f, y > 8 ? y + h - 0.1f : y - 0.6f, 7.45f, 9.7f, y > 8 ? y + h + 0.6f : y + 0.1f, 8.55f, silk, Grain: 0));
        }
        l.Add(new(6.2f, 12.9f, 6.2f, 9.8f, 13.5f, 9.8f, silk, Grain: 0, Dv: 0.4f));
        return l;
    }

    /// <summary>Seidenfaden auf einer gedrechselten Spule.</summary>
    private static List<ModelBox> BobbinForm()
    {
        int wood = WoOak, dark = WoDark, silk = Dt.Thread(0);
        var l = new List<ModelBox>();
        SteamRound(l, 1, 2.6f, 3.6f, 8, 8, 3.1f, wood);
        SteamRound(l, 1, 3.5f, 4.1f, 8, 8, 2.5f, dark);
        SteamRound(l, 1, 4, 12, 8, 8, 1.1f, wood);
        SteamRound(l, 1, 4.2f, 11.8f, 8, 8, 2.45f, silk);
        SteamRound(l, 1, 5, 11, 8, 8, 2.8f, silk);
        SteamRound(l, 1, 11.9f, 12.5f, 8, 8, 2.5f, dark);
        SteamRound(l, 1, 12.4f, 13.4f, 8, 8, 3.1f, wood);
        SteamRound(l, 1, 13.3f, 14, 8, 8, 0.9f, dark);
        WRod(l, new(10.6f, 6.6f, 9.2f), new(12.9f, 3.4f, 10.4f), 0.22f, silk);
        WRod(l, new(12.9f, 3.5f, 10.4f), new(12, 2.5f, 12.6f), 0.22f, silk);
        return l;
    }

    /// <summary>Gefaltete Seide: dünne Lagen, eine Bahn fließt vorn herunter.</summary>
    private static List<ModelBox> SilkFold()
    {
        int silk = Dt.Silk(0);
        var l = new List<ModelBox>();
        float y = 4.6f;
        for (int k = 0; k < 7; k++)
        {
            float inset = k * 0.14f + k % 2 * 0.12f, off = k % 2 * 0.3f;
            l.Add(new(2.2f + inset, y, 3.6f + off, 13.8f - inset, y + 0.72f, 12 + off, silk, Du: k * 0.17f));
            l.Add(new(2.5f + inset, y + 0.1f, 11.9f + off, 13.5f - inset, y + 0.62f, 12.5f + off, silk, Du: k * 0.27f));
            y += 0.8f;
        }
        // die oberste Bahn liegt quer, schlägt Wellen und hängt vorn über
        l.Add(new(4.4f, y - 0.02f, 3.4f, 10.2f, y + 0.4f, 13, silk, Dv: 0.3f));
        l.Add(new(4.6f, y + 0.36f, 4.6f, 7, y + 0.72f, 12.6f, silk, Dv: 0.5f, RotZ: 5, Ox: 5.8f, Oy: y, Oz: 8));
        l.Add(new(4.4f, y - 3.4f, 12.9f, 10.2f, y + 0.36f, 13.35f, silk, Dv: 0.1f));
        l.Add(new(4.7f, y - 5.2f, 13.1f, 6.9f, y - 3.1f, 13.5f, silk, Dv: 0.2f, RotX: -8, Ox: 5.8f, Oy: y - 3.2f, Oz: 13.2f));
        l.Add(new(7.2f, y - 4.7f, 13, 10, y - 3.1f, 13.4f, silk, Dv: 0.4f, RotX: 6, Ox: 8.6f, Oy: y - 3.2f, Oz: 13.2f));
        return l;
    }

    /// <summary>Ein Häufchen weißer, kantiger Soda.</summary>
    private static List<ModelBox> SodaForm()
    {
        int soda = Dt.Tile(Dt.Soda);
        var l = new List<ModelBox>();
        foreach (var (r, y0, y1) in ((float, float, float)[])[(4.6f, 5, 5.9f), (3.5f, 5.8f, 6.9f), (2.2f, 6.8f, 7.8f), (1.1f, 7.7f, 8.4f)]) Octa(l, r, y0, y1, soda);
        for (int i = 0; i < 12; i++)
        {
            float a = i * 2.4f, r = 2 + (float)Dy(70, i) * 3.4f, s = 0.45f + (float)Dy(71, i) * 0.4f, x = 8 + MathF.Cos(a) * r, z = 8 + MathF.Sin(a) * r, y = 5 + MathF.Max(0, 3.1f - r * 0.66f);
            l.Add(new(x - s, y - 0.1f, z - s, x + s, y + s * 1.3f, z + s, soda, RotY: i * 37, RotZ: i * 23 % 40 - 20, Ox: x, Oy: y, Oz: z, Du: i * 0.2f));
        }
        return l;
    }

    /// <summary>Ein Stück Seife: frisch mit scharfen Schnittkanten, reif mit gebrochenen und dem Stempel; duftende tragen ihr Kraut.</summary>
    private static List<ModelBox> SoapForm(ushort id)
    {
        int scent = SoapWorks.ScentOf(id), tile = Dt.Tile(Dt.Soap + scent);
        bool ripe = DyeingIds.IsRipeSoap(id);
        var l = new List<ModelBox>();
        if (!ripe)
        {
            l.Add(new(3, 5.6f, 4.9f, 13, 9.8f, 11.1f, tile));
            l.Add(new(3.1f, 9.75f, 5, 12.9f, 10, 9.4f, tile, Dv: 0.4f)); // die Oberseite, wie sie gegossen war
            l.Add(new(12.95f, 5.8f, 5.3f, 13.2f, 8.6f, 10.6f, tile, Du: 0.5f));
        }
        else
        {
            l.Add(new(3.6f, 5.6f, 5, 12.4f, 9.4f, 11, tile));
            l.Add(new(3.1f, 6.1f, 5.4f, 12.9f, 8.9f, 10.6f, tile, Du: 0.1f));
            l.Add(new(4, 6, 4.6f, 12, 9, 11.4f, tile, Du: 0.2f));
            l.Add(new(4.9f, 9.35f, 6, 11.1f, 9.75f, 10, tile, Du: 0.3f)); // Kissen für den Stempel
            foreach (var (x0, z0, x1, z1) in ((float, float, float, float)[])[(5.5f, 6.6f, 10.5f, 7), (5.5f, 9, 10.5f, 9.4f), (5.5f, 7, 5.9f, 9), (10.1f, 7, 10.5f, 9), (7.8f, 7.3f, 8.2f, 8.7f)])
                l.Add(new(x0, 9.7f, z0, x1, 9.95f, z1, tile, Du: 0.5f));
        }
        if (scent == 1) // Lavendelblüten
            for (int i = 0; i < 7; i++) l.Add(Wt(new(4.6f + i * 1.05f, 9.6f, 5.4f + i * 37 % 10 * 0.5f, 5 + i * 1.05f, 10.15f, 6.3f + i * 37 % 10 * 0.5f, Wardrobe.Dyed(Wardrobe.Tile(Fab.Linen), Dye.Purple)), ry: i * 41));
        if (scent == 2)
            for (int i = 0; i < 7; i++) l.Add(Wt(new(4.6f + i * 1.05f, 9.6f, 5.5f + i * 29 % 10 * 0.48f, 5.1f + i * 1.05f, 10.1f, 6 + i * 29 % 10 * 0.48f, Dt.Tile(Dt.WeldSpike)), ry: i * 27));
        return l;
    }

    /// <summary>Der gepackte Fallschirm: ein Ballen Seide, mit Leinen verschnürt, an ledernen Trägern.</summary>
    private static List<ModelBox> ParachuteForm()
    {
        int silk = Dt.Silk(0), strap = WoBelt, cord = Ck(Clutter.TileRope), brass = WoBrass;
        var l = new List<ModelBox>
        {
            new(3.4f, 2.4f, 5.6f, 12.6f, 13, 10.2f, silk), new(3.9f, 3, 9.9f, 12.1f, 12.4f, 11.3f, silk, Du: 0.3f), new(4.6f, 4, 11.1f, 11.4f, 11.2f, 11.9f, silk, Du: 0.5f), new(3.9f, 12.8f, 6, 12.1f, 13.7f, 10, silk, Dv: 0.3f),
            new(2.9f, 3.2f, 6.1f, 3.6f, 12.2f, 9.7f, silk, Dv: 0.4f), new(12.4f, 3.2f, 6.1f, 13.1f, 12.2f, 9.7f, silk, Dv: 0.5f),
        };
        for (int k = 0; k < 4; k++) l.Add(new(3.7f + k * 2.3f, 3.2f, 11.2f, 4.4f + k * 2.3f, 12, 11.6f, silk, Dv: k * 0.2f)); // Faltenkanten
        foreach (float y in (float[])[4.6f, 10.2f])
        {
            l.Add(new(2.7f, y, 5.4f, 13.3f, y + 0.55f, 12.1f, cord, Grain: 0));
            l.Add(new(7.5f, y - 0.2f, 11.9f, 8.5f, y + 0.75f, 12.5f, cord));
        }
        foreach (float x in (float[])[4.3f, 10.5f]) // Träger
        {
            l.Add(new(x, 11.9f, 3.9f, x + 1.2f, 12.5f, 5.8f, strap));
            l.Add(new(x, 4.2f, 3.6f, x + 1.2f, 12.3f, 4.1f, strap, Grain: 1));
            l.Add(new(x, 3.7f, 3.9f, x + 1.2f, 4.3f, 5.8f, strap));
            l.Add(new(x - 0.15f, 6.4f, 3.35f, x + 1.35f, 7.5f, 3.65f, brass));
        }
        l.Add(new(12.9f, 7.2f, 9, 13.9f, 8.6f, 9.5f, brass)); // der Griff zum Öffnen
        WRod(l, new(13.3f, 8.4f, 9.2f), new(12.4f, 11.4f, 9.6f), 0.22f, cord);
        return l;
    }
}
