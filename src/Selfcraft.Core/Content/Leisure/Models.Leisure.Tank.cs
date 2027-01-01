using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using S = Selfcraft.Core.Content.LeisureShapes;
using T = Selfcraft.Core.Content.LeisureTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Was das Spiel zu den Blöcken des Pakets Leisure dazuzeichnet: Boden, Zierat und Deckel der Glasbecken, der Vogel am Vogelbad.</summary>
public static partial class Models
{
    /// <summary>Oberkante des Bodengrunds im Glasbecken (Pixel), ohne und mit.</summary>
    public const float TankBed = 3.1f;

    /// <summary>Plätze der vier Zierstücke (Pixel).</summary>
    private static readonly (float X, float Z)[] TankSpots = [(4.5f, 4.7f), (11.3f, 11.2f), (11.7f, 4.5f), (4.7f, 11.7f)];

    /// <summary>Bodengrund und Zierat eines Blocks Becken. <paramref name="mask"/>: verbundene Seiten; dort geht der Grund bis an den Rand.</summary>
    public static IReadOnlyList<ModelBox> TankInside(TankView view, int mask, int seed)
    {
        var l = new List<ModelBox>();
        bool floor = (mask & S.Down) == 0;
        float y = floor ? TankBase : 0;
        if (view.Ground != 0 && floor)
        {
            var def = BlockRegistry.Get(view.Ground);
            int tile = def.TileTop;
            float x0 = (mask & S.West) != 0 ? 0 : 0.7f, x1 = (mask & S.East) != 0 ? 16 : 15.3f, z0 = (mask & S.North) != 0 ? 0 : 0.7f, z1 = (mask & S.South) != 0 ? 16 : 15.3f;
            l.Add(new(x0, TankBase, z0, x1, TankBed, z1, tile));
            for (int i = 0; i < 5; i++) // flache Hügel, damit er nicht wie ein Brett liegt
            {
                float cx = 3 + (float)Hashing.Unit(41, seed, i, 0) * 10, cz = 3 + (float)Hashing.Unit(42, seed, i, 0) * 10, r = 1.6f + (float)Hashing.Unit(43, seed, i, 0) * 1.5f, h = 0.25f + i % 3 * 0.18f;
                SteamRound(l, 1, TankBed - 0.2f, TankBed + h * 0.45f, cx, cz, r, tile);
                SteamRound(l, 1, TankBed + h * 0.45f, TankBed + h * 0.8f, cx + 0.15f, cz, r * 0.72f, tile);
                SteamRound(l, 1, TankBed + h * 0.8f, TankBed + h, cx + 0.2f, cz + 0.1f, r * 0.4f, tile);
            }
            y = TankBed;
            if (!BlockIds.IsTurf(view.Ground) && !Soil.IsDirt(view.Ground)) // ein paar runde Steinchen
                for (int i = 0; i < 6; i++)
                {
                    float cx = 1.8f + (float)Hashing.Unit(44, seed, i, 0) * 12.4f, cz = 1.8f + (float)Hashing.Unit(45, seed, i, 0) * 12.4f, r = 0.3f + (float)Hashing.Unit(46, seed, i, 0) * 0.45f;
                    l.Add(LsTurned(cx, TankBed + r * 0.5f, cz, r, r * 0.7f, r * 0.9f, i % 3 == 0 ? BlockRegistry.TileLimestone : BlockRegistry.TileStone, ry: i * 57));
                }
        }
        for (int i = 0; i < LeisureRules.DecorPlaces; i++)
        {
            if (view.Decor[i] == 0) continue;
            bool low = view.Decor[i] is >= LeisureIds.TankChest and <= LeisureIds.TankJar;
            var (x, z) = TankSpots[i];
            l.AddRange(TankDecorAt(view.Decor[i], x, y - 0.1f, z, low ? 6.6f : 6, low ? 8.5f : 12.4f - i % 2 * 1.6f));
        }
        return SeparateThin(l);
    }

    /// <summary>Gitterdeckel: liegt oben auf, sobald ein Frosch oder Falter darin lebt.</summary>
    public static IReadOnlyList<ModelBox> TankLid(int frame)
    {
        int bar = TankFrame(frame), wire = Ck(Clutter.TileIron);
        var l = new List<ModelBox>
        {
            LsBox(0.9f, 15, 0.9f, 15.1f, 15.7f, 1.7f, bar), LsBox(0.9f, 15, 14.3f, 15.1f, 15.7f, 15.1f, bar), LsBox(0.9f, 15, 1.7f, 1.7f, 15.7f, 14.3f, bar), LsBox(14.3f, 15, 1.7f, 15.1f, 15.7f, 14.3f, bar),
            LsBox(7, 15.6f, 7.5f, 9, 16.3f, 8.5f, bar),
        };
        for (int i = 0; i < 8; i++)
        {
            float p = 3 + i * 1.43f;
            l.Add(LsBox(p - 0.1f, 15.25f, 1.7f, p + 0.1f, 15.45f, 14.3f, wire));
            l.Add(LsBox(1.7f, 15.2f, p - 0.1f, 14.3f, 15.4f, p + 0.1f, wire));
        }
        return SeparateThin(l);
    }

    // ---------------- Badegast ----------------

    /// <summary>
    /// Ein Singvogel zum Baden, etwa eine Meise groß, schaut nach +Z, Füße auf y = 0, Mitte bei x = z = 0 (Pixel). Teile: Rumpf, Kopf (dreht sich um
    /// <see cref="BirdNeck"/>), linker und rechter Flügel (um <see cref="BirdWing"/>). <paramref name="kind"/>: 0 Blaumeise, 1 Rotkehlchen, 2 Spatz.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<ModelBox>> BathBird(int kind)
    {
        var (back, belly, cap) = kind switch
        {
            0 => (Ls(T.Wrap + 4), Ls(T.Wrap + 2), Ck(Clutter.TileBlue)),
            1 => (Ck(Clutter.TilePale), Ls(T.Wrap + 1), Ls(T.Wrap + 1)),
            _ => (Ck(Clutter.TileDark), Ck(Clutter.TileBone), Ck(Clutter.TileDark)),
        };
        int dark = MaterialFormParts.Tile(MaterialFormParts.Coal), pale = Ck(Clutter.TileBone);
        var body = new List<ModelBox>
        {
            LsTurned(0, 1.7f, 0, 0.78f, 0.75f, 1.15f, belly, rx: -18), LsTurned(0, 2, -0.15f, 0.72f, 0.62f, 1.1f, back, rx: -18),
            LsTurned(0, 1.55f, -1.75f, 0.32f, 0.14f, 1, back, rx: -12), LsTurned(0, 1.4f, -1.3f, 0.45f, 0.25f, 0.5f, back, rx: -14),
        };
        foreach (int s in (int[])[-1, 1])
        {
            body.Add(LsTurned(s * 0.35f, 0.5f, 0.1f, 0.08f, 0.55f, 0.08f, dark));
            body.Add(LsTurned(s * 0.35f, 0.05f, 0.3f, 0.2f, 0.06f, 0.35f, dark));
        }
        var head = new List<ModelBox>
        {
            LsTurned(0, 0.45f, 0.25f, 0.62f, 0.58f, 0.62f, kind == 1 ? belly : pale), LsTurned(0, 0.9f, 0.12f, 0.58f, 0.25f, 0.56f, cap), LsTurned(0, 0.6f, -0.2f, 0.6f, 0.45f, 0.35f, kind == 1 ? back : cap),
            LsTurned(0, 0.36f, 1.05f, 0.14f, 0.12f, 0.32f, dark),
        };
        foreach (int s in (int[])[-1, 1]) head.Add(LsTurned(s * 0.6f, 0.55f, 0.5f, 0.07f, 0.13f, 0.13f, dark));
        List<ModelBox> Wing(int s) => [LsTurned(s * 0.12f, -0.35f, -0.35f, 0.1f, 0.5f, 1.05f, back, rx: -14), LsTurned(s * 0.14f, -0.5f, -1.15f, 0.08f, 0.28f, 0.7f, dark, rx: -14), LsTurned(s * 0.2f, -0.25f, 0.1f, 0.07f, 0.1f, 0.5f, pale, rx: -14)];
        return [SeparateThin(body), SeparateThin(head), SeparateThin(Wing(-1)), SeparateThin(Wing(1))];
    }

    public static readonly (float X, float Y, float Z) BirdNeck = (0, 2.35f, 0.75f), BirdWing = (0.72f, 2.35f, 0.25f);
}
