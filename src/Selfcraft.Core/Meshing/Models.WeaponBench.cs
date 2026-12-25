using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Was man beim Laden in der rechten Hand hält; der Ladestock ist so lang wie der Lauf (<see cref="Models.RodMesh"/>).</summary>
public enum LoadProp : byte
{
    Horn,      // Pulverhorn
    Ball,      // Kugel zwischen den Fingern
    Shot,      // eine Prise Schrot
    Cartridge, // Papierpatrone
}

/// <summary>
/// Waffenbank, Rohteile, Munition und was auf der Platte liegt (<see cref="SceneOf"/>). Die Bank ist mit der Vorderseite nach Süden (+Z) gebaut und wird
/// wie die Herde gedreht.
/// </summary>
public static partial class Models
{
    // ---------------- Block ----------------

    private static IReadOnlyList<ModelBox>? WeaponBenchBlock(ushort id)
    {
        if (!WeaponBench.Is(id)) return null;
        int top = Gt(WeaponBench.TileTop), side = Gt(WeaponBench.TileSide), end = Gt(WeaponBench.TileEnd), iron = Gt(WeaponBench.TileRaw),
            bronze = Metal(1), bright = Gt(WeaponBench.TileBright), grip = Gt(WeaponBench.TileWood0 + (int)TreeKind.Birch), leather = Gt(WeaponBench.TileLeather);
        var l = new List<ModelBox>
        {
            // Platte aus zwei Bohlen, darunter die Zarge
            new(0, 12.2f, 0.2f, 16, 14, 7.6f, side, end, TopTile: top),
            new(0, 12.2f, 7.7f, 16, 14, 14.8f, side, end, TopTile: top),
            new(1.2f, 10.2f, 1.4f, 14.8f, 12.2f, 2.4f, side, end),
            new(1.2f, 10.2f, 12.6f, 14.8f, 12.2f, 13.6f, side, end),
            // Fach unten
            new(1.4f, 3, 1.8f, 14.6f, 3.9f, 13.2f, side, end, TopTile: top),
            new(2.2f, 3.9f, 3.4f, 8.6f, 6.2f, 6.4f, Gt(WeaponBench.TileWood0 + (int)TreeKind.Walnut), end), // ein Schaftrohling
            new(9.6f, 3.9f, 3.2f, 13, 7, 8.2f, side, end, TopTile: leather), // Kasten mit Leder
            // Schraubstock vorn links: feste und lose Backe, Spindel, Knebel
            new(1.6f, 10.6f, 13.4f, 5.4f, 14.7f, 14.7f, bronze),
            new(1.8f, 10.8f, 15, 5.2f, 14.7f, 15.7f, bronze),
            new(1.9f, 13.6f, 14.65f, 5.1f, 14.6f, 15.05f, leather),
            new(3, 11.4f, 14.6f, 4, 12.4f, 15.95f, bright),
            new(1.2f, 11.7f, 15.7f, 5.8f, 12.1f, 15.98f, iron),
            // Werkzeughalter hinten: Leiste mit Heften
            new(2, 14, 0.5f, 14, 14.7f, 1.9f, side, end),
        };
        foreach (float x in (float[])[1, 12]) // Böcke aus Stammholz
        {
            l.Add(new(x, 0, 1.2f, x + 3, 12.2f, 4.2f, BlockRegistry.Get(BlockIds.Log).TileSide, end));
            l.Add(new(x, 0, 10.8f, x + 3, 12.2f, 13.8f, BlockRegistry.Get(BlockIds.Log).TileSide, end));
            l.Add(new(x + 0.6f, 5.6f, 4.2f, x + 2.4f, 7.4f, 10.8f, side, end));
        }
        for (int i = 0; i < 5; i++)
        {
            float x = 3 + i * 2.3f;
            l.Add(new(x, 14.7f, 0.85f, x + 0.8f, 15.2f, 1.55f, i == 2 ? bronze : bright));
            l.Add(new(x - 0.1f, 15.2f, 0.75f, x + 0.9f, 16, 1.65f, i % 2 == 0 ? grip : leather));
        }
        return Separate(StoveTurn(Modern.FacingOf(id), l));
    }

    // ---------------- Werkzeug der Bank ----------------

    /// <summary>Löffelbohrer mit Quergriff und Feile mit Heft, aufrecht wie jedes Werkzeug; null für alles andere.</summary>
    private static List<ModelBox>? BenchToolBody(ushort item)
    {
        int iron = Gt(WeaponBench.TileRaw), bright = Gt(WeaponBench.TileBright), wood = Gt(WeaponBench.TileWood0 + (int)TreeKind.Larch), edge = BlockRegistry.TileToolEdge0 + 4;
        switch (item)
        {
            case ItemIds.SpoonBit:
                return
                [
                    Block(-3.6f, -7.9f, -0.75f, 3.6f, -6.3f, 0.75f, wood),
                    Block(-4.2f, -8.05f, -0.9f, -3.2f, -6.15f, 0.9f, wood),
                    Block(3.2f, -8.05f, -0.9f, 4.2f, -6.15f, 0.9f, wood),
                    Block(-0.8f, -8.5f, -0.95f, 0.8f, -5.5f, 0.95f, iron),
                    Block(-0.45f, -5.5f, -0.45f, 0.45f, 5.6f, 0.45f, iron),
                    Block(-0.65f, 4.6f, -0.6f, 0.65f, 5.8f, 0.6f, iron),
                    // Löffel: Rücken und zwei Wangen, vorn die Schneide
                    Block(-0.8f, 5.6f, -0.6f, 0.8f, 10, -0.25f, bright),
                    Block(-0.95f, 5.8f, -0.4f, -0.65f, 9.6f, 0.5f, bright),
                    Block(0.65f, 5.8f, -0.4f, 0.95f, 9.6f, 0.5f, bright),
                    Block(-0.6f, 10, -0.55f, 0.6f, 10.7f, 0, edge),
                    Block(0.55f, 9.3f, -0.35f, 0.92f, 10.3f, 0.45f, edge),
                ];
            case ItemIds.GunFile:
                return
                [
                    Block(-0.95f, -10.6f, -0.85f, 0.95f, -9.6f, 0.85f, wood),
                    Block(-0.75f, -9.7f, -0.7f, 0.75f, -5, 0.7f, wood),
                    Block(-0.9f, -5.2f, -0.8f, 0.9f, -4.2f, 0.8f, Gt(WeaponBench.TileBrass)),
                    Block(-0.4f, -4.2f, -0.3f, 0.4f, -2.8f, 0.3f, iron),
                    Block(-0.95f, -2.9f, -0.42f, 0.95f, 6.6f, 0.42f, Gt(WeaponBench.TileTeeth)),
                    Block(-0.75f, 6.6f, -0.36f, 0.75f, 7.6f, 0.36f, Gt(WeaponBench.TileTeeth)),
                    Block(-1.05f, -2.6f, -0.24f, 1.05f, 6.4f, 0.24f, edge),
                ];
            default:
                return null;
        }
    }

    // ---------------- Munition ----------------

    /// <summary>Kugel oder Schrot im Flug; sie sind so schnell, dass man vor allem ihre Spur sieht (BulletRenderer).</summary>
    private static List<ModelBox> FlyingBall(Ammo ammo)
    {
        var l = new List<ModelBox>();
        if (ammo.Pellets == 1) Ball(l, 0, 0, 0, ammo.Caliber == Caliber.SmallBall ? 0.75f : 1);
        else
            for (int i = 0; i < 5; i++) Ball(l, (MfRand(3, i, 0) - 0.5f) * 4, (MfRand(3, i, 1) - 0.5f) * 4, (MfRand(3, i, 2) - 0.5f) * 4, 0.45f);
        return l;
    }

    /// <summary>Eine Kugel aus drei Quadern.</summary>
    private static void Ball(List<ModelBox> l, float x, float y, float z, float r)
    {
        float c = r * 0.6f;
        int lead = Gt(WeaponBench.TileLead);
        l.Add(Block(x - r, y - c, z - c, x + r, y + c, z + c, lead));
        l.Add(Block(x - c, y - r, z - c, x + c, y + r, z + c, lead));
        l.Add(Block(x - c, y - c, z - r, x + c, y + c, z + r, lead));
    }

    /// <summary>Kugeln in einem Häufchen, darunter ein Lederlappen.</summary>
    private static List<ModelBox> BallPile(float r, int count)
    {
        var l = new List<ModelBox> { Block(-3.4f, -0.4f, -3, 3.4f, 0, 3, Gt(WeaponBench.TileLeather)), Block(-2.8f, -0.42f, -3.6f, 2.8f, -0.1f, 3.6f, Gt(WeaponBench.TileLeather)) };
        (float X, float Z)[] ring = [(-1, -0.7f), (1, -0.7f), (0, 1), (-2, 1), (2, 1)];
        for (int i = 0; i < count; i++)
        {
            var (x, z) = i < ring.Length ? ring[i] : (0, 0);
            Ball(l, x * r * 1.05f, i < ring.Length ? r : 2.4f * r, z * r * 1.05f, r);
        }
        return l;
    }

    /// <summary>Papierpatrone: ein gewickeltes Röllchen, vorn drückt sich die Kugel durch, hinten zusammengedreht. Liegt längs Y.</summary>
    private static void CartridgeRoll(GunPen g, float r, float length, float x, float z)
    {
        int paper = Gt(WeaponBench.TilePaper), cord = Gt(WeaponBench.TileMatch);
        g.Round(0, length, r, paper, x, z);
        g.Round(length - 0.1f, length + r * 0.7f, r * 0.72f, paper, x, z);
        g.Round(length - r * 1.7f, length - r * 1.7f + 0.3f, r * 1.12f, cord, x, z);
        g.Round(-0.9f, 0.1f, r * 0.55f, paper, x, z);
        g.B(x - r * 0.9f, -1.7f, z - 0.16f, x + r * 0.9f, -0.8f, z + 0.16f, paper);
    }

    private static List<ModelBox> Cartridges(float r, float length)
    {
        var g = new GunPen();
        CartridgeRoll(g, r, length, -r * 1.15f, 0);
        CartridgeRoll(g, r, length, r * 1.15f, 0);
        CartridgeRoll(g, r, length, 0, r * 1.9f);
        return g.Boxes;
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Form in der Hand, am Boden und im Fach für alles aus den vier Gruppen der Fernwaffen, das kein Werkzeug ist (0 bis 16 Pixel).</summary>
    private static IReadOnlyList<ModelBox>? GunGroupItem(ushort id) => GunGroupForm(id) is { } form ? SeparateThin(form) : null;

    private static List<ModelBox>? GunGroupForm(ushort id)
    {
        if (PartShape(new ItemStack(id, 1)) is { } part) return LooseGunPart(id, part);
        if (Tool(id) is { } tool) return GunFit([.. tool], 14); // Symbolbild und Vitrinen
        if (LaterGunItem(id) is { } later) return later;
        var l = new List<ModelBox>();
        var g = new GunPen();
        switch (id)
        {
            case ItemIds.Sulfur:
            {
                int t = Gt(WeaponBench.TileSulfur);
                l.Add(new(3.4f, 4, 4.4f, 11.4f, 9, 11.6f, t, RotY: 22, Ox: 8, Oy: 6, Oz: 8));
                l.Add(new(6.2f, 5, 5.4f, 11.4f, 11.6f, 10.4f, t, RotX: 12, RotZ: -16, Ox: 8, Oy: 8, Oz: 8));
                l.Add(new(4, 4, 7.6f, 8.4f, 10, 12.4f, t, RotX: -14, RotY: -28, RotZ: 12, Ox: 6, Oy: 6, Oz: 9.6f));
                l.Add(new(10.4f, 4, 8.6f, 13, 6.4f, 11.4f, t, RotY: 35, Ox: 11.6f, Oy: 5, Oz: 10));
                return MfFit(l, 9.5f);
            }
            case ItemIds.LeadIngot:
                return MfFit(MfIngot(Gt(WeaponBench.TileLead), Gt(WeaponBench.TileLead)), 11);
            case ItemIds.PowderMix or ItemIds.Gunpowder:
            {
                int t = Gt(id == ItemIds.PowderMix ? WeaponBench.TileMix : WeaponBench.TilePowder);
                MfHeap(l, id, 8, 8, 4, 5, 5, t);
                return MfFit(l, 11);
            }
            case ItemIds.DampPowder or ItemIds.DryPowder: // flacher Kuchen, der trockene in Stücke gebrochen
            {
                int t = Gt(id == ItemIds.DampPowder ? WeaponBench.TileDamp : WeaponBench.TileCake);
                if (id == ItemIds.DampPowder)
                {
                    MfDiscFlat(l, 8, 8, 5, 7, 5, t, t);
                    MfDiscFlat(l, 8, 8, 7, 7.7f, 4.4f, t, t, 12);
                    return MfFit(l, 11);
                }
                l.Add(new(3, 5, 3, 7.7f, 7.4f, 8.6f, t, RotY: 4, Ox: 5, Oy: 6, Oz: 6));
                l.Add(new(8.2f, 5, 3.2f, 13, 7.2f, 7.4f, t, RotY: -6, Ox: 11, Oy: 6, Oz: 5));
                l.Add(new(7.6f, 5, 8, 12.8f, 7.5f, 12.8f, t, RotY: 9, Ox: 10, Oy: 6, Oz: 10));
                l.Add(new(3.6f, 5, 9.2f, 7, 7, 12.4f, t, RotY: -14, Ox: 5, Oy: 6, Oz: 11));
                return MfFit(l, 11);
            }
            case ItemIds.RawBallMold or ItemIds.BallMold:
                return MoldForm(id);
            case ItemIds.LeadBall:
                return GunFit(BallPile(1.5f, 4), 8.5f);
            case ItemIds.SmallBall:
                return GunFit(BallPile(1.05f, 6), 7.5f);
            case ItemIds.LeadShot:
            {
                l.Add(Block(-3.2f, -0.4f, -2.8f, 3.2f, 0, 2.8f, Gt(WeaponBench.TileLeather)));
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 2.4f, d = 0.62f * MathF.Sqrt(i);
                    Ball(l, MathF.Cos(a) * d, i < 5 ? 1.05f : 0.45f, MathF.Sin(a) * d, 0.46f);
                }
                return GunFit(l, 8.5f);
            }
            case ItemIds.PaperCartridge:
                return GunFit([.. Cartridges(1.05f, 5.4f).Select(b => b.Spun(-60))], 11);
            case ItemIds.SmallCartridge:
                return GunFit([.. Cartridges(0.75f, 3.8f).Select(b => b.Spun(-60))], 9);
            case ItemIds.MatchCord: // aufgeschossen, ein Ende glimmt
            {
                int cord = Gt(WeaponBench.TileMatch);
                for (int ring = 0; ring < 3; ring++)
                    for (int i = 0; i < 12; i++)
                    {
                        float a = (i * 30 + ring * 9) * MathF.PI / 180, r = 4.2f - ring * 0.25f;
                        l.Add(new(8 + MathF.Cos(a) * r - 0.5f, 5 + ring * 0.95f, 8 + MathF.Sin(a) * r - 1.25f, 8 + MathF.Cos(a) * r + 0.5f, 6 + ring * 0.95f, 8 + MathF.Sin(a) * r + 1.25f, cord,
                            RotY: -i * 30 - ring * 9, Ox: 8 + MathF.Cos(a) * r, Oy: 5, Oz: 8 + MathF.Sin(a) * r));
                    }
                l.Add(new(11.6f, 7.8f, 5.6f, 12.6f, 8.8f, 10.4f, cord, RotY: 24, Ox: 12, Oy: 8, Oz: 8));
                l.Add(new(11.7f, 7.9f, 10.2f, 12.5f, 8.7f, 11, Gt(WeaponBench.TileEmber), RotY: 24, Ox: 12, Oy: 8, Oz: 8));
                return MfFit(l, 11);
            }
            case ItemIds.BarrelBlank or ItemIds.ShortBarrelBlank:
            {
                float length = id == ItemIds.BarrelBlank ? 15 : 9;
                int raw = Gt(WeaponBench.TileRaw);
                g.Octagon(0, length, 1.0f, raw);
                g.Octagon(0, 2.4f, 1.3f, raw);
                return GunFit([.. g.Boxes.Select(b => b.Spun(-70))], id == ItemIds.BarrelBlank ? 14 : 9.5f);
            }
            case ItemIds.LockParts: // Platte, Hahn und Batterie lose nebeneinander
            {
                int raw = Gt(WeaponBench.TileRaw);
                g.B(-3.4f, -1, -0.25f, 3, 0.8f, 0.25f, raw);
                g.B(-4.6f, -0.7f, -0.22f, -3.3f, 0.5f, 0.22f, raw);
                g.B(-3, 1.8f, -0.3f, -2.2f, 4.4f, 0.3f, raw);
                g.B(-3.3f, 4.1f, -0.35f, -1.4f, 4.7f, 0.35f, raw);
                g.B(1.2f, 1.8f, -0.5f, 1.7f, 4.4f, 0.5f, raw);
                g.B(1.2f, 1.6f, -0.5f, 2.8f, 2.1f, 0.5f, raw);
                return GunFit(g.Boxes, 10);
            }
            case ItemIds.LockSpring: // blau angelassene Blattfedern
            {
                int blue = Gt(WeaponBench.TileSpring);
                foreach (float x in (float[])[-1.4f, 1.4f])
                {
                    g.Strip(x - 0.6f, x + 0.6f, -3.4f, 0, 3.4f, 0.9f, 0.34f, blue);
                    g.Strip(x - 0.6f, x + 0.6f, 3.3f, 0.9f, -2, 2.4f, 0.34f, blue);
                    g.B(x - 0.62f, 3.1f, 0.7f, x + 0.62f, 3.6f, 1.2f, blue);
                }
                return GunFit([.. g.Boxes.Select(b => b.Spun(-40))], 9);
            }
            case ItemIds.Flintlock:
                FlintlockParts(g, true, Gt(WeaponBench.TileBrass), 0);
                return GunFit(LyingLock(g.Boxes), 11.5f);
            case ItemIds.MatchMechanism:
            {
                int raw = Gt(WeaponBench.TileRaw), cord = Gt(WeaponBench.TileMatch);
                g.B(-0.1f, -3.4f, -0.8f, 0.2f, 2.4f, 0.8f, raw);
                g.Disc(0.2f, 0.5f, -1.8f, 0, 0.5f, raw);
                g.Strip(0.2f, 0.56f, -1.8f, 0, -1.2f, 1.6f, 0.4f, raw);
                g.Strip(0.2f, 0.56f, -1.2f, 1.5f, 0.2f, 2.4f, 0.38f, raw);
                g.Strip(0.14f, 0.62f, -1, 3.1f, 0.9f, 1.9f, 0.42f, cord);
                g.B(0.2f, 0.9f, 0.1f, 0.9f, 1.9f, 0.4f, raw);
                return GunFit(LyingLock(g.Boxes), 11);
            }
            default:
                return null;
        }
    }

    /// <summary>Ein Schloss von seiner Seite gesehen: +X zeigt nach vorn (+Z), der Hahn nach oben.</summary>
    private static List<ModelBox> LyingLock(List<ModelBox> boxes) => [.. boxes.Select(b => b with
    {
        // erst die eigene Drehung um X, dann um die Achsen kippen: X nach Z, Z nach Y, Y nach X
        X0 = b.Y0, X1 = b.Y1, Y0 = b.Z0, Y1 = b.Z1, Z0 = b.X0, Z1 = b.X1, RotX = 0, RotY = 0, RotZ = b.RotX,
    })];

    // ---------------- Laden ----------------

    /// <summary>Was die Hand beim Laden hält, um den Ursprung, die Spitze nach −Y.</summary>
    public static MeshData LoadPropMesh(LoadProp prop, bool small = false)
    {
        var g = new GunPen();
        List<ModelBox> l = g.Boxes;
        switch (prop)
        {
            case LoadProp.Horn: // geschwungen: vom Messingmund zur breiten Seite mit Holzdeckel
            {
                int horn = Gt(WeaponBench.TileHorn), brass = Gt(WeaponBench.TileBrass);
                g.Round(0, 1.2f, 0.3f, brass);
                g.Round(1, 2, 0.55f, brass);
                (float Y, float Z, float R, float Turn)[] arc = [(2.8f, 0.05f, 0.72f, 6), (4.4f, 0.35f, 0.98f, 14), (6, 0.95f, 1.25f, 24), (7.4f, 1.8f, 1.5f, 34), (8.5f, 2.9f, 1.72f, 44)];
                foreach (var (y, z, r, turn) in arc)
                {
                    g.Turned(0, y, z, 2 * r, 2, 1.1f * r, turn, 0, horn);
                    g.Turned(0, y, z, 1.1f * r, 1.96f, 2 * r, turn, 0, horn);
                    g.Turned(0, y, z, 1.6f * r, 1.92f, 1.6f * r, turn, 0, horn);
                }
                g.Turned(0, 9.2f, 3.6f, 3.1f, 0.6f, 3.1f, 44, 0, Gt(WeaponBench.TileWood0 + (int)TreeKind.Walnut));
                g.Turned(0, 2.2f, 0, 1.5f, 0.3f, 1.5f, 0, 0, Gt(WeaponBench.TileLeather));
                break;
            }
            case LoadProp.Ball:
                Ball(l, 0, 0, 0, small ? 0.5f : 0.68f);
                break;
            case LoadProp.Shot:
                for (int i = 0; i < 6; i++) Ball(l, MathF.Cos(i * 1.05f) * 0.45f, (i % 3 - 1) * 0.4f, MathF.Sin(i * 1.05f) * 0.45f, 0.26f);
                break;
            default:
                CartridgeRoll(g, small ? 0.42f : 0.58f, small ? 2.4f : 3.2f, 0, 0);
                l = [.. l.Select(b => b.Spun(180))]; // die Kugel voran in den Lauf
                break;
        }
        var m = new MeshData();
        Emit(m, SeparateThin(l), 0, 0, 0, 1, 0);
        return m;
    }

    /// <summary>Der Ladestock dieser Waffe, von seinem unteren Ende im Ursprung nach +Y; das dicke Ende zeigt in den Lauf (−Y).</summary>
    public static MeshData RodMesh(GunBuild build)
    {
        float length = BarrelLength(build) - 1;
        var g = new GunPen();
        g.Round(0, 0.6f, 0.36f, Gt(GunItems.Of(build.Gun)?.Epoch == Epoch.Iron ? WeaponBench.TileRaw : WeaponBench.TileBright));
        g.Round(0.5f, length, 0.24f, Gt(WeaponBench.TileHorn));
        g.Round(length, length + 0.5f, 0.34f, Gt(WeaponBench.TileHorn));
        var m = new MeshData();
        Emit(m, SeparateThin(g.Boxes), 0, 0, 0, 1, 0);
        return m;
    }

    /// <summary>Länge des Ladestocks in Pixeln.</summary>
    public static float RodLength(GunBuild build) => BarrelLength(build) - 0.5f;

    // ---------------- Auf der Bank ----------------

    /// <summary>
    /// Was auf der Platte liegt: das Werkstück im Rahmen der Waffen (+Y zeigt nach rechts, das Schloss nach oben), wie groß es liegt, wo gerade gearbeitet wird
    /// (Pixel entlang Y) und die losen Teile, die noch daneben warten. <paramref name="Flat"/>: Das Stück liegt flach, mit +Z nach oben und +X nach vorn;
    /// seine Mitte in dieser Richtung ist <paramref name="Across"/> (Pixel).
    /// </summary>
    public sealed record BenchScene(IReadOnlyList<ModelBox> Work, float Scale, float Middle, float WorkAt, IReadOnlyList<ItemStack> Loose, bool Flat, float Across)
    {
        /// <summary>Das Stück steht auf der Platte und wird von oben bearbeitet (Patronen im Ladebrett), statt erhöht zu liegen.</summary>
        public bool Stands { get; init; }
    }

    /// <summary>
    /// Wie das fertige Stück eines Plans aufrecht aussieht und zu welchem Schritt jeder Quader gehört. Schusswaffen und ihre Teile kennen das selbst; für
    /// alles andere gilt: Ein Quader gehört zum letzten Schritt, dessen Teile seine Kachel zeigen (die Sehne zum Schritt mit der Sehne), sonst zum ersten. Wer
    /// es anders braucht, trägt sein Stück hier ein.
    /// </summary>
    public static readonly Dictionary<ushort, Func<ItemStack, (List<ModelBox> Boxes, List<int> Steps)>> BenchForms = [];

    private static (List<ModelBox> Boxes, List<int> Steps) BenchForm(BenchPlan plan, ItemStack output, GunBook? book)
    {
        if (BenchForms.TryGetValue(output.Id, out var own)) return own(output);
        if (BowyerBench(plan, output) is { } bow) return bow; // Bogenbau (Models.Bowyer.cs)
        if (GunState.Has(output.Id))
        {
            var pen = DrawGun(GunLook.Of(output, book));
            return (pen.Boxes, pen.Steps);
        }
        if (PartShape(output) is { } part) return (part, [.. part.Select(_ => 0)]);
        var boxes = BuildTool(output.Id) ?? Lengthwise(ModernItem(output.Id));
        var tiles = plan.Steps.Select(s => s.Parts.SelectMany(p => p.Item == Recipes.AnyLog ? [] : ItemTiles(p.Item)).ToHashSet()).ToList();
        return (boxes, [.. boxes.Select(b => System.Math.Max(0, tiles.FindLastIndex(t => t.Contains(b.Tile))))]);
    }

    private static IEnumerable<int> ItemTiles(ushort item) => (Tool(item) ?? ModernItem(item)).Select(b => b.Tile);

    /// <summary>Eine Form aus dem Fach (0 bis 16 Pixel), so gelegt, dass ihre längste Kante entlang Y läuft.</summary>
    private static List<ModelBox> Lengthwise(IReadOnlyList<ModelBox> boxes)
    {
        var (x0, y0, _, x1, y1, _) = Bounds(boxes);
        var centered = boxes.Select(b => Moved(b, -8, -8, -8));
        return x1 - x0 <= y1 - y0 ? [.. centered] : [.. centered.Select(b => b.RotX == 0 && b.RotY == 0 && b.Ox == 0 && b.Oy == 0 ? b.Spun(90) : b)];
    }

    /// <summary>Woraus es wird: ein Stamm als Balken, alles andere als Stange aus seinem Stoff, so lang wie das fertige Stück.</summary>
    private static List<ModelBox> RawBar(ItemStack raw, float from, float to, float thick)
    {
        if (Trees.IsAnyLog(raw.Id))
        {
            var log = BlockRegistry.Get(raw.Id);
            return [new(-1.7f, from, -1.7f, 1.7f, to, 1.7f, log.TileSide, log.TileTop)];
        }
        var shape = Tool(raw.Id) ?? ModernItemForm(raw.Id) ?? ItemForm(raw.Id);
        int tile = shape?.GroupBy(b => b.Tile).OrderByDescending(g => g.Count()).First().Key ?? ItemRegistry.Get(raw.Id).Tile;
        var g = new GunPen();
        g.Octagon(from, to, System.Math.Clamp(thick, 0.5f, 1.15f), tile);
        return g.Boxes;
    }

    private static List<ModelBox> Clipped(IEnumerable<ModelBox> boxes, float from, float to)
    {
        var l = new List<ModelBox>();
        foreach (var b in boxes)
        {
            if (b.RotX != 0 || b.RotZ != 0 || b.Oy != 0) // schräg: ganz oder gar nicht
            {
                float middle = RotatePoint(b, (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, (b.Z0 + b.Z1) / 2).Y;
                if (middle >= from && middle <= to) l.Add(b);
                continue;
            }
            float y0 = MathF.Max(b.Y0, from), y1 = MathF.Min(b.Y1, to);
            if (y1 - y0 > 0.02f) l.Add(b with { Y0 = y0, Y1 = y1 });
        }
        return l;
    }

    private static (float From, float To) Extent(IReadOnlyList<ModelBox> boxes)
    {
        var (_, y0, _, _, y1, _) = Bounds(boxes);
        return (y0 * 16, y1 * 16);
    }

    /// <summary>Mitte einer Form entlang X (Pixel).</summary>
    private static float Across(IReadOnlyList<ModelBox> boxes)
    {
        var (x0, _, _, x1, _, _) = Bounds(boxes);
        return (x0 + x1) * 8;
    }

    /// <summary>Mittlere Dicke einer Form quer zu Y: so dick ist ungefähr das Rohstück.</summary>
    private static float Thickness(IReadOnlyList<ModelBox> boxes) => boxes.Average(b => MathF.Max(b.X1 - b.X0, b.Z1 - b.Z0)) * 1.1f;

    /// <summary>Was die Bank gerade zeigt; null, wenn kein Plan gewählt ist oder noch nichts liegt.</summary>
    public static BenchScene? SceneOf(BenchView view, GunBook? book)
    {
        if (WeaponBench.Plan(view.Plan) is not { } plan || view.Laid.All(s => s.IsEmpty)) return null;
        if (Calibers.Of(plan.Output) is { Case: not 0 } ammo) return RoundsOnTheBench(view, plan, ammo);
        ItemStack Laid(int i) => i < view.Laid.Length ? view.Laid[i] : ItemStack.Empty;
        int now = System.Math.Min(view.Step, plan.Steps.Length - 1);
        float share = view.Step >= plan.Steps.Length ? 1 : view.Progress / (float)BenchView.Full;

        // Lose liegt, was noch nicht verarbeitet ist
        var loose = new List<ItemStack>();
        void Wait(Func<int, bool> skip)
        {
            for (int i = 0; i < plan.Parts.Length; i++)
                if (UsedIn(plan, i) >= view.Step && !Laid(i).IsEmpty && !skip(i)) loose.Add(Laid(i));
        }

        var work = new List<ModelBox>();
        float at, across = 0;
        (float From, float To) span;
        if (plan.IsRepair)
        {
            var (boxes, _) = BenchForm(WeaponBench.For(plan.Output) ?? plan, Laid(0), book); // den einfachen Bogen baut man nicht hier, bespannt ihn aber neu
            bool bare = Bowyer.IsStrung(plan.Output) && share < 0.5f; // die alte Sehne ist ab, die neue noch nicht drauf
            work.AddRange(boxes.Where(b => !bare || !IsBowString(b)));
            span = Extent(boxes);
            across = Across(boxes);
            at = Lerp(span.From, span.To, 0.3f + 0.4f * share);
            Wait(i => i == 0);
        }
        else if (plan.Build(view.Laid.Where(s => !s.IsEmpty)) is { } build)
        {
            // Waffe: Lauf und Schaft liegen, der Lauf rückt in sein Bett; danach kommen Schloss und Beschläge dazu
            var look = new GunLook(build);
            var whole = DrawGun(look);
            span = Extent(whole.Boxes);
            bool Has(PartSlot slot) => view.Laid.Any(s => GunParts.Of(s.Id)?.Slot == slot);
            float apart = view.Step > 0 ? 0 : 1 - share;
            at = view.Step == 0 ? Lerp(span.From, span.To, 0.55f) : GunForms[build.Gun].Breech + (now == 1 ? 0 : Lerp(-6, 6, share));
            if (Has(PartSlot.Stock)) work.AddRange(PartOnly(look, PartSlot.Stock));
            if (Has(PartSlot.Barrel)) work.AddRange(PartOnly(look, PartSlot.Barrel).Select(b => Shifted(b, apart * 2.6f)));
            for (int s = 1; s < plan.Steps.Length && s <= view.Step; s++)
            {
                var own = whole.Boxes.Where((_, i) => whole.Steps[i] == s).ToList();
                work.AddRange(s < view.Step ? own : own.Take((int)MathF.Ceiling(own.Count * share)));
            }
            Wait(i => GunParts.Of(Laid(i).Id)?.Slot is PartSlot.Stock or PartSlot.Barrel);
        }
        else
        {
            // Alles andere wächst der Länge nach aus seinem Rohstück; was zu einem späteren Schritt gehört (die Sehne), kommt mit ihm
            var output = plan.Result([.. Enumerable.Range(0, plan.Parts.Length).Select(Laid)]);
            var (boxes, steps) = BenchForm(plan, output, book);
            span = Extent(boxes);
            across = Across(boxes);
            int owner = 0, raw = plan.Parts.ToList().FindIndex(p => p.Item == ItemIds.CrossbowTiller);
            if (raw < 0) raw = plan.Parts.ToList().FindIndex(p => BowyerRaw(new ItemStack(p.Item, 1)) is not null);
            if (raw < 0 || steps.Any(s => s < plan.Parts[raw].Step)) raw = 0; // das Rohstück: der Stab oder die Säule, sonst das erste Teil
            for (int s = 0; s <= now; s++) if (steps.Contains(s)) owner = s;
            int next = owner + 1;
            while (next < plan.Steps.Length && !steps.Contains(next)) next++;
            double before = plan.Steps.Skip(owner).Take(now - owner).Sum(s => s.Seconds), all = plan.Steps.Skip(owner).Take(next - owner).Sum(s => s.Seconds);
            float grown = view.Step >= plan.Steps.Length ? 1 : (float)((before + plan.Steps[now].Seconds * share) / all);
            var mine = boxes.Where((_, i) => steps[i] == owner).ToList(); // gearbeitet wird nur, wo dieser Schritt etwas ändert
            var (from, to) = mine.Count > 0 ? Extent(mine) : span;
            at = Lerp(from, to, grown);
            work.AddRange(boxes.Where((_, i) => steps[i] < owner));
            work.AddRange(Clipped(mine, float.MinValue, grown >= 1 ? float.MaxValue : at));
            int rawStep = plan.Parts[raw].Step;
            if (owner <= rawStep && !Laid(raw).IsEmpty)
                work.AddRange(Clipped(BowyerRaw(Laid(raw)) ?? RawBar(Laid(raw), from, to, Thickness(mine.Count > 0 ? mine : boxes) / 2), mine.Count > 0 && owner == rawStep ? at : float.MinValue, float.MaxValue));
            Wait(i => i == raw);
        }
        float scale = MathF.Min(0.85f, 14.6f / (span.To - span.From));
        return new BenchScene(SeparateThin(work), scale, (span.From + span.To) / 2, at, loose, LiesFlat(plan.Output), across);
    }

    /// <summary>Nur dieses Teil an seinem Platz.</summary>
    private static List<ModelBox> PartOnly(GunLook look, PartSlot slot)
    {
        var g = new GunPen();
        DrawPart(g, GunForms[look.Build.Gun], look, slot);
        return g.Boxes;
    }

    /// <summary>Um so viele Pixel zum Visier hin versetzt; Schräges dreht sich um den Ursprung und braucht dafür die Gegenrechnung.</summary>
    private static ModelBox Shifted(ModelBox b, float z)
    {
        var (sy, cy) = MathF.SinCos(-b.RotY * MathF.PI / 180);
        float x = z * sy, back = z * cy;
        var (sx, cx) = MathF.SinCos(-b.RotX * MathF.PI / 180);
        float y = -back * sx, d = back * cx;
        return b with { X0 = b.X0 + x, X1 = b.X1 + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Z0 = b.Z0 + d, Z1 = b.Z1 + d };
    }
}
