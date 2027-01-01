using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Paket Weather, Gruppe „Himmel“: Besen, angewehter Sand, Funde im Watt, Fernrohr und Sternkarte
public static partial class Models
{
    /// <summary>Besen: Stiel, gebundenes Reisig, das sich nach unten auffächert; in den Maßen der Werkzeuge.</summary>
    private static List<ModelBox> BroomShape()
    {
        const int wood = BlockRegistry.TileToolWood, straw = BlockRegistry.TileStrawMat;
        int cord = BlockRegistry.TileToolLeather;
        var l = new List<ModelBox>
        {
            new(-0.6f, -11.25f, -0.6f, 0.6f, 2.6f, 0.6f, wood),
            new(-0.75f, -11.5f, -0.75f, 0.75f, -10.6f, 0.75f, cord),
            new(-1.9f, 2, -1.15f, 1.9f, 4.4f, 1.15f, straw),
            new(-2.05f, 2.5f, -1.3f, 2.05f, 3.1f, 1.3f, cord),
            new(-2.15f, 3.6f, -1.35f, 2.15f, 4.1f, 1.35f, cord),
        };
        for (int i = 0; i < 9; i++)
        {
            float k = (i - 4) / 4f, deep = i % 2 == 0 ? 0.35f : -0.35f;
            l.Add(new ModelBox(k * 1.5f - 0.42f, 4, deep - 0.5f, k * 1.5f + 0.42f, 7.6f + 0.5f * (i * 7 % 3), deep + 0.5f, straw, RotZ: -k * 20, RotX: deep * 14, Ox: k * 1.5f, Oy: 4, Oz: deep));
        }
        return l;
    }

    /// <summary>Angewehter Sand: eine dünne Lage mit ausgefranstem Rand und geschwungenen Rippeln; das Muster geht im Nachbarblock weiter.</summary>
    private static List<ModelBox> DriftShape(bool deep)
    {
        const int sand = BlockRegistry.TileSand, rows = 8;
        var l = new List<ModelBox>();
        static float Wave(float at, int times, float shift) => MathF.Sin(at / 16 * times * MathF.Tau + shift);
        float top = 0;
        void Patch(float inset, float ragged, float thick, float shift)
        {
            for (int i = 0; i < rows; i++)
            {
                float z = (i + 0.5f) * 16 / rows, corner = inset <= 0 ? 0 : 3 * MathF.Max(0, 1 - MathF.Min(z, 16 - z) / 3);
                float from = MathF.Max(0, inset + corner + ragged * (0.6f * Wave(z, 1, shift) + 0.5f * Wave(z, 3, shift * 2.3f)));
                float to = MathF.Min(16, 16 - inset - corner + ragged * (0.6f * Wave(z, 1, shift + 2) + 0.5f * Wave(z, 2, shift * 1.7f)));
                l.Add(new ModelBox(from, top, z - 8f / rows, to, top + thick, z + 8f / rows, sand, Hide: 2));
            }
            top += thick;
        }
        if (deep)
        {
            l.Add(new ModelBox(0, 0, 0, 16, 1.1f, 16, sand, Hide: 2));
            top = 1.1f;
            Patch(1.3f, 0.9f, 0.4f, 0.7f);
            Patch(3.6f, 1.3f, 0.35f, 2.9f);
        }
        else Patch(0.9f, 0.8f, 0.35f, 0.4f);
        for (int band = 0; band < 3; band++)
        for (int i = 0; i < 4; i++)
        {
            float x0 = 2.5f + i * 2.9f, z = 3.4f + band * 4.6f + 0.9f * Wave(x0, 1, band * 1.9f);
            l.Add(new ModelBox(x0, top, z - 0.55f, x0 + 2.9f, top + 0.18f, z + 0.55f, sand, Hide: 2));
        }
        return l;
    }

    /// <summary>Was im Watt liegt (<see cref="SkyIds.IsFlotsam"/>).</summary>
    private static void FlotsamShape(List<ModelBox> l, ushort id, int variant, Func<int, int, float> u)
    {
        const int sand = BlockRegistry.TileSand;
        if (id == SkyIds.LugCast)
        {
            // gekringelte Sandwürste, daneben der kleine Trichter
            for (int k = 0; k < 2 + variant % 2; k++)
            {
                float x = 4 + 8 * u(k, 0), z = 4 + 8 * u(k, 1);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 1.15f + 6 * u(k, 2), r = 1.7f - i * 0.2f, y = i * 0.34f;
                    float px = x + MathF.Cos(a) * r, pz = z + MathF.Sin(a) * r;
                    l.Add(new ModelBox(px - 0.95f, y, pz - 0.38f, px + 0.95f, y + 0.7f, pz + 0.38f, sand, RotY: 90 - a * 57.3f, Ox: px, Oy: y, Oz: pz));
                }
                l.Add(new ModelBox(x + 3, 0.02f, z + 1.6f, x + 4.1f, 0.12f, z + 2.7f, BlockRegistry.TileGravel));
            }
            return;
        }
        if (id == SkyIds.Cockles)
        {
            int shell = Waterlife.Tile(Waterlife.TileMusselMeat), rib = BlockRegistry.TileSand;
            for (int k = 0; k < 4 + variant % 3; k++)
            {
                float x = 3 + 10 * u(k, 0), z = 3 + 10 * u(k, 1), turn = u(k, 2) * 360, tilt = 20 * u(k, 3) - 10, s = 0.8f + 0.5f * u(k, 4);
                l.Add(new ModelBox(x - 1.3f * s, 0, z - 1.1f * s, x + 1.3f * s, 0.95f * s, z + 1.1f * s, shell, RotY: turn, RotX: tilt, Ox: x, Oy: 0, Oz: z));
                l.Add(new ModelBox(x - 0.9f * s, 0.9f * s, z - 0.75f * s, x + 0.9f * s, 1.45f * s, z + 0.75f * s, shell, RotY: turn, RotX: tilt, Ox: x, Oy: 0, Oz: z));
                for (int i = -1; i <= 1; i++)
                    l.Add(new ModelBox(x - 0.1f + i * 0.7f * s, 0.2f, z - 1.2f * s, x + 0.1f + i * 0.7f * s, 1.15f * s, z + 1.2f * s, rib, RotY: turn, RotX: tilt, Ox: x, Oy: 0, Oz: z));
            }
            return;
        }
        // Spülsaum: ein Streifen Tang, darin Stöcke und ein Stück Brett
        for (int k = 0; k < 7; k++)
        {
            float x = 1.5f + 13 * k / 6f, z = 8 + 4 * (u(k, 0) - 0.5f), turn = u(k, 1) * 180;
            l.Add(new ModelBox(x - 2.3f, 0, z - 0.5f, x + 2.3f, 0.35f + 0.5f * u(k, 2), z + 0.5f, Waterlife.Tile(Waterlife.TileKelpStem), RotY: turn, Ox: x, Oy: 0, Oz: z));
            l.Add(Weed(Waterlife.TileWrack, x, z, -0.2f, 2.6f + 1.4f * u(k, 3), 2.6f, 60 * u(k, 4) - 30, turn));
        }
        l.Add(new ModelBox(2, 0.5f, 8.2f, 12.5f, 1.5f, 9.2f, Waterlife.Tile(Waterlife.TileSunkenWood), RotY: 20 * u(8, 0) - 10, RotZ: 3, Ox: 8, Oy: 0, Oz: 8));
        if (variant % 2 == 0) l.Add(new ModelBox(7, 0.2f, 4, 13.5f, 0.9f, 6.2f, BlockRegistry.TilePlanks1, RotY: 35, RotX: 5, Ox: 10, Oy: 0, Oz: 5));
    }

    /// <summary>Das Fernrohr auf drei Beinen, der Tubus zeigt schräg hinauf nach −Z; er ragt über den Block hinaus, damit man im Stehen hindurchschaut.</summary>
    private static List<ModelBox> TelescopeShape()
    {
        const int wood = BlockRegistry.TileToolWood;
        int brass = BlockRegistry.TileTransBrass, leather = BlockRegistry.TileToolLeather, lens = ContentPacks.Of(ContentId.Weather).FirstTile + WeatherPack.TileLens;
        var l = new List<ModelBox>();
        for (int i = 0; i < 3; i++)
        {
            float turn = 60 + i * 120;
            l.Add(new ModelBox(7.4f, 0.2f, 7.4f, 8.6f, 13.8f, 8.6f, wood, RotX: -25, RotY: turn, Ox: 8, Oy: 13.5f, Oz: 8));
            l.Add(new ModelBox(7.25f, 0, 7.25f, 8.75f, 1.2f, 8.75f, brass, RotX: -25, RotY: turn, Ox: 8, Oy: 13.5f, Oz: 8));
            l.Add(new ModelBox(7.2f, 8.2f, 7.2f, 8.8f, 9.2f, 8.8f, brass, RotX: -25, RotY: turn, Ox: 8, Oy: 13.5f, Oz: 8));
        }
        l.Add(new ModelBox(6.5f, 12.8f, 6.5f, 9.5f, 14, 9.5f, brass));
        l.Add(new ModelBox(7.3f, 14, 7.3f, 8.7f, 16.5f, 8.7f, brass));
        void Tube(float r, float z0, float z1, int tile, int end = -1)
        {
            for (int i = 0; i < 3; i++) // breit und flach, mittel, schmal und hoch: zusammen rund; ein Hauch Länge trennt ihre Enden
            {
                float w = r * (i == 0 ? 1 : i == 1 ? 0.74f : 0.4f), h = r * (i == 0 ? 0.4f : i == 1 ? 0.74f : 1);
                l.Add(new ModelBox(8 - w, 18 - h, z0 - 0.015f * i, 8 + w, 18 + h, z1 + 0.015f * i, tile, end < 0 ? tile : end, RotX: 28, Ox: 8, Oy: 18, Oz: 8));
            }
        }
        Tube(1.5f, -3.5f, 6, leather);
        Tube(1.75f, -4.6f, -3.3f, brass, lens);
        Tube(1.65f, 0.8f, 1.6f, brass);
        Tube(1.7f, 5.6f, 6.5f, brass);
        Tube(1.15f, 6, 13, brass);
        Tube(1.3f, 12.6f, 13.4f, brass);
        Tube(0.8f, 13, 15.8f, brass, lens);
        l.Add(new ModelBox(9.4f, 17.4f, 7.2f, 10.8f, 18.6f, 8.4f, brass)); // Stellschraube
        return l;
    }

    /// <summary>Die Sternkarte an der Wand vor −Z: das Blatt zwischen zwei Holzstäben, oben eine Schnur.</summary>
    private static List<ModelBox> StarMapShape()
    {
        int map = ContentPacks.Of(ContentId.Weather).FirstTile + WeatherPack.TileMap;
        const int wood = BlockRegistry.TileToolWood;
        int cord = BlockRegistry.TileToolLeather;
        return
        [
            new(1, 1.5f, 0.1f, 15, 14, 0.35f, map),
            new(0.3f, 13.6f, 0.05f, 15.7f, 14.6f, 0.95f, wood),
            new(0.3f, 0.9f, 0.05f, 15.7f, 1.9f, 0.95f, wood),
            new(2.4f, 14.4f, 0.3f, 8.4f, 14.7f, 0.6f, cord, RotZ: 13, Ox: 2.4f, Oy: 14.4f, Oz: 0.4f),
            new(7.6f, 14.4f, 0.3f, 13.6f, 14.7f, 0.6f, cord, RotZ: -13, Ox: 13.6f, Oy: 14.4f, Oz: 0.4f),
        ];
    }

    private static List<ModelBox> LugwormShape()
    {
        int skin = Waterlife.Tile(Waterlife.TileMusselMeat), dark = BlockRegistry.TileToolLeather;
        var l = new List<ModelBox>();
        for (int i = 0; i < 9; i++)
        {
            float x = 2.4f + i * 1.3f, z = 8 + MathF.Sin(i * 0.95f) * 2.1f, r = i is 0 or 8 ? 0.55f : i < 6 ? 0.95f : 0.7f;
            l.Add(new ModelBox(x - 0.85f, 0, z - r, x + 0.85f, r * 1.8f, z + r, i is 3 or 5 ? dark : skin, RotY: -MathF.Cos(i * 0.95f) * 50, Ox: x, Oy: 0, Oz: z));
        }
        return l;
    }

    private static List<ModelBox> BlankChartShape()
    {
        int sheet = ContentPacks.Of(ContentId.Weather).FirstTile + WeatherPack.TileChart;
        const int wood = BlockRegistry.TileToolWood;
        return [new(2, 1.8f, 7.8f, 14, 14, 8.1f, sheet), new(1.3f, 13.7f, 7.4f, 14.7f, 14.7f, 8.5f, wood), new(1.3f, 1.1f, 7.4f, 14.7f, 2.1f, 8.5f, wood)];
    }

    /// <summary>Körper der Blöcke der Gruppe; null für alles andere und für die Funde im Watt, die zur Wasserwelt gehören.</summary>
    internal static IReadOnlyList<ModelBox>? SkyBlock(ushort id) =>
        SkyIds.IsDrift(id) ? DriftShape(id == SkyIds.DeepDrift)
        : SkyIds.IsTelescope(id) ? FurnitureTurn(id - SkyIds.Telescope, TelescopeShape())
        : SkyIds.IsStarMap(id) ? FurnitureTurn(id - SkyIds.StarMap, StarMapShape()) : null;

    /// <summary>Form in Hand, Fach und am Boden; null nimmt die des Blocks.</summary>
    internal static IReadOnlyList<ModelBox>? SkyItem(ushort id)
    {
        if (Wardrobe.Is(id)) return WardrobeForm(id);
        var l = new List<ModelBox>();
        switch (id)
        {
            case SkyIds.Lugworm: return LugwormShape();
            case SkyIds.BlankChart: return BlankChartShape();
            case SkyIds.StarMap: Place(l, StarMapShape(), 0, 0, 7.5f, 1); return l;
            case SkyIds.Telescope: Place(l, TelescopeShape(), 3.4f, 2.1f, 3.6f, 0.58f); return l;
            default: return null;
        }
    }
}
