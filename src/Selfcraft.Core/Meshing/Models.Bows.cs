using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bögen, Armbrüste, Pfeile, Bolzen und Wurfspieße als Körper. Bögen stehen aufrecht (Griff im Ursprung, Sehne zur +X-Seite),
/// Armbrüste zeigen mit dem Schaft nach +Y und tragen den Bolzen auf der +Z-Seite. Die Arme sind aus vielen gedrehten Stücken
/// gebogen und biegen sich beim Spannen weiter; die Sehne läuft dann als V zum Pfeil. Alle Teile drehen sich um den Ursprung,
/// so passt die Drehung in die Hand (<see cref="ToolTurn"/>) dazu.
/// </summary>
public static partial class Models
{
    /// <summary>
    /// Form eines Bogens (Pixel): halbe Länge, Biegung zum Schützen, Rückbiegung an den Enden, Breite und Tiefe der Arme am Griff
    /// und an der Spitze, Kacheln für Holz, Spitzen, Griff und Bänder, und wo die Bänder sitzen (0 = Mitte, 1 = Spitze).
    /// </summary>
    private sealed record BowForm(float Half, float Curve, float Recurve, float Width, float TipWidth, float Depth, float TipDepth,
        int Wood, int Tip, int Grip, int Band, float[] Bands);

    /// <summary>So weit (Pixel) biegen sich die Spitzen beim vollen Spannen zum Schützen.</summary>
    private const float DrawBend = 3.2f;

    /// <summary>Ab hier (0 = Mitte, 1 = Spitze) beginnt der Arm über dem Griff.</summary>
    private const float GripEnd = 0.2f;

    private const int LimbParts = 8;

    private static int Planks(int species) => BlockRegistry.TilePlanks1 + species; // 0 Birke, 2 Ahorn, 4 Walnuss, 7 Mammutbaum, 9 Ebenholz, 11 Bambus

    private static int Metal(int i) => BlockRegistry.TileToolMetal0 + i; // Kupfer, Bronze, Eisen, Stahl

    /// <summary>Form dieses Bogens in dieser Holzart (<see cref="GunWood.Of"/>), 0 = wie in der Tabelle.</summary>
    private static BowForm Form(BowKind kind, int species) => Form(kind) is var f && species == 0 ? f
        : f with { Wood = WoodTile(species, f.Wood), Tip = kind == BowKind.Simple ? WoodTile(species, f.Tip) : f.Tip };

    private static BowForm Form(BowKind kind)
    {
        int wood = BlockRegistry.TileToolWood, bone = BlockRegistry.TileToolBone, cord = BlockRegistry.TileToolCord, leather = BlockRegistry.TileToolLeather;
        return kind switch
        {
            BowKind.Flat => new(10f, 2.4f, 0, 1.15f, 0.6f, 2.4f, 0.9f, Planks(2), bone, leather, cord, [0.62f]),
            BowKind.Copper => new(10f, 3f, 0, 1.45f, 0.65f, 1.45f, 0.75f, wood, Metal(0), leather, Metal(0), [0.45f, 0.72f]),
            BowKind.Bone => new(10.4f, 3.1f, 0.5f, 1.55f, 0.75f, 1.55f, 0.8f, Planks(2), bone, leather, leather, [0.38f, 0.62f, 0.84f]),
            BowKind.Composite => new(9.2f, 4.4f, 3f, 1.5f, 0.7f, 1.6f, 0.75f, Planks(4), bone, leather, Metal(1), [0.62f]),
            BowKind.Rider => new(7.8f, 3.6f, 3f, 1.45f, 0.7f, 1.55f, 0.75f, Planks(9), Metal(1), leather, Metal(1), [0.45f, 0.68f]),
            BowKind.Long => new(10.8f, 2.5f, 0, 1.4f, 0.55f, 1.35f, 0.6f, Planks(7), bone, leather, cord, [0.9f]),
            _ => new(9.4f, 3f, 0, 1.45f, 0.65f, 1.4f, 0.75f, wood, wood, leather, cord, [0.93f]),
        };
    }

    /// <summary>
    /// Ein Stab von (x0, y0) nach (x1, y1) in der XY-Ebene. Er wird aufrecht gebaut und um den Ursprung gedreht; so bleibt er
    /// auch nach der Drehung in die Hand an seinem Platz.
    /// </summary>
    private static ModelBox Bar(float x0, float y0, float x1, float y1, float width, float depth, int tile, float z = 0, float overlap = 0.15f)
    {
        float dx = x1 - x0, dy = y1 - y0, length = MathF.Sqrt(dx * dx + dy * dy);
        float degrees = MathF.Atan2(-dx, dy) * 180 / MathF.PI;
        float rad = degrees * MathF.PI / 180;
        float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
        float ux = cx * MathF.Cos(rad) + cy * MathF.Sin(rad), uy = -cx * MathF.Sin(rad) + cy * MathF.Cos(rad);
        float h = length / 2 + overlap, w = width / 2, d = depth / 2;
        return new ModelBox(ux - w, uy - h, z - d, ux + w, uy + h, z + d, tile, RotZ: degrees);
    }

    private static ModelBox Block(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => new(x0, y0, z0, x1, y1, z1, tile);

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    /// <summary>Punkt des Bogenarms: <paramref name="t"/> von 0 (Mitte) bis 1 (Spitze), <paramref name="side"/> +1 oben, −1 unten.</summary>
    private static (float X, float Y) LimbPoint(BowForm f, float t, float side, float draw)
    {
        float back = MathF.Max(0, t - 0.65f) / 0.35f;
        float x = -1 + f.Curve * t * t - f.Recurve * back * back + draw * DrawBend * t * t;
        return (x, side * f.Half * t * (1 - draw * 0.09f * t));
    }

    /// <summary>
    /// Die beiden Stellen, an denen die Sehne eines Bogens hängt (Pixel, oben und unten); für das Spannen im Bild, wo die Sehne
    /// von dort zur Hand läuft.
    /// </summary>
    public static ((float X, float Y) Top, (float X, float Y) Bottom) StringEnds(ushort item, float draw)
    {
        var kind = Hunting.LauncherOf(item)?.Kind ?? BowKind.Simple;
        if (kind == BowKind.Compound)
        {
            var cam = CompoundCam(draw);
            return ((cam.X + CamString, cam.Y), (cam.X + CamString, -cam.Y));
        }
        var f = Form(kind);
        return (LimbPoint(f, 1, 1, draw), LimbPoint(f, 1, -1, draw));
    }

    /// <summary>
    /// Wo beim Laden die arbeitende Hand ist (Pixel): an der Sehne, an der Kurbel der Winde oder am Hebel der Repetierarmbrust.
    /// </summary>
    public static (float X, float Y, float Z) LoadHandPoint(ushort item, float draw)
    {
        switch (Hunting.LauncherOf(item)?.Kind)
        {
            case BowKind.Winch:
                float turn = draw * MathF.PI * 6;
                return (MathF.Cos(turn) * 2.6f, -8.8f + MathF.Sin(turn) * 2.6f, 2.8f);
            case BowKind.Repeating:
                return (0, Lerp(-8.5f, -5, draw), 4.4f);
            case BowKind.AirHarpoon: // schiebt die Harpune von vorn in den Lauf
                return (0, HarpoonOut(draw) + 12.5f, 0.75f);
            case BowKind.DartRifle: // zieht den Kammergriff
                return (2.1f, DartBolt(draw), 0.9f);
            default:
                return (0, CrossbowStringY(draw), 1.6f);
        }
    }

    private static List<ModelBox> HandBow(BowForm f, float draw, bool withString)
    {
        int cord = BlockRegistry.TileToolCord;
        var list = new List<ModelBox>
        {
            // Griff: Leder, oben und unten mit Schnur abgebunden
            Block(-1.9f, -f.Half * GripEnd - 0.2f, -0.85f, 0.2f, f.Half * GripEnd + 0.2f, 0.85f, f.Grip),
            Block(-2.05f, f.Half * GripEnd - 0.35f, -0.98f, 0.35f, f.Half * GripEnd + 0.15f, 0.98f, cord),
            Block(-2.05f, -f.Half * GripEnd - 0.15f, -0.98f, 0.35f, -f.Half * GripEnd + 0.35f, 0.98f, cord),
        };
        var nock = (X: LimbPoint(f, 1, 1, 0).X + draw * f.Half * 0.95f, Y: 0f);
        foreach (float side in new[] { 1f, -1f })
        {
            for (int i = 0; i < LimbParts; i++)
            {
                float t0 = Lerp(GripEnd, 1, i / (float)LimbParts), t1 = Lerp(GripEnd, 1, (i + 1) / (float)LimbParts), tm = (t0 + t1) / 2;
                float k = (tm - GripEnd) / (1 - GripEnd);
                var (ax, ay) = LimbPoint(f, t0, side, draw);
                var (bx, by) = LimbPoint(f, t1, side, draw);
                list.Add(Bar(ax, ay, bx, by, Lerp(f.Width, f.TipWidth, k), Lerp(f.Depth, f.TipDepth, k), f.Wood));
            }
            foreach (float t in f.Bands)
            {
                float k = (t - GripEnd) / (1 - GripEnd);
                var (ax, ay) = LimbPoint(f, t - 0.035f, side, draw);
                var (bx, by) = LimbPoint(f, t + 0.035f, side, draw);
                list.Add(Bar(ax, ay, bx, by, Lerp(f.Width, f.TipWidth, k) + 0.35f, Lerp(f.Depth, f.TipDepth, k) + 0.35f, f.Band, overlap: 0));
            }
            var (tx, ty) = LimbPoint(f, 1, side, draw);
            var (ux, uy) = LimbPoint(f, 0.93f, side, draw);
            // Nocke an der Spitze, ein Stück über die Sehne hinaus
            list.Add(Bar(ux, uy, tx + (tx - ux) * 0.5f, ty + (ty - uy) * 0.5f, f.TipWidth + 0.35f, f.TipDepth + 0.3f, f.Tip, overlap: 0));
            if (withString) list.Add(Bar(tx, ty, nock.X, nock.Y, 0.24f, 0.24f, cord, overlap: 0));
        }
        return list;
    }

    /// <summary>Mitte der Rolle eines Flaschenzugbogens (oben) bei dieser Spannung.</summary>
    /// <summary>So weit (Pixel) hinter der Mitte der Rolle läuft die Sehne ab, ein Stück innerhalb ihres Rands: In derselben Ebene würde der Flimmerschutz sie verformen.</summary>
    private const float CamString = 0.9f;

    private static (float X, float Y) CompoundCam(float draw) => (0.4f + draw * 1.7f, 9 - draw * 0.9f);

    private static List<ModelBox> CompoundBow(float draw, bool withString, int wood)
    {
        int steel = Metal(3), copper = Metal(0), limb = WoodTile(wood, Planks(9)), leather = BlockRegistry.TileToolLeather, cord = BlockRegistry.TileToolCord;
        var list = new List<ModelBox>
        {
            // Mittelstück aus Stahl mit Aussparungen, Griff aus Leder, Pfeilauflage
            Block(-2.6f, -4.4f, -0.55f, -1.9f, 4.4f, 0.55f, steel),
            Block(-1.9f, -2.3f, -0.8f, 0.2f, 2.3f, 0.8f, leather),
            Block(-1.9f, 2.3f, -0.45f, -0.4f, 2.9f, 0.45f, steel),
            Block(-0.9f, 2.9f, -0.45f, -0.4f, 4.4f, 0.45f, steel),
            Block(-1.9f, -2.9f, -0.45f, -0.4f, -2.3f, 0.45f, steel),
            Block(-0.9f, -4.4f, -0.45f, -0.4f, -2.9f, 0.45f, steel),
            Block(-2.2f, 3.7f, -0.65f, -0.3f, 4.6f, 0.65f, steel),
            Block(-2.2f, -4.6f, -0.65f, -0.3f, -3.7f, 0.65f, steel),
            Block(-0.3f, 0.55f, 0.8f, 0.7f, 0.95f, 1.35f, copper),
        };
        var cam = CompoundCam(draw);
        var nock = (X: CompoundCam(0).X + CamString + draw * 9, Y: 0f);
        foreach (float s in new[] { 1f, -1f })
        {
            // geteilte, kurze Arme und am Ende die Rolle (zwei Quadrate über Kreuz wirken rund)
            foreach (float z in new[] { -0.55f, 0.55f })
                list.Add(Bar(-1.5f, s * 4.2f, cam.X, s * cam.Y, 0.75f, 0.35f, limb, z));
            float turn = draw * 2.2f * s;
            foreach (float a in new[] { turn, turn + MathF.PI / 4 })
            {
                float ox = MathF.Cos(a) * 1.15f, oy = MathF.Sin(a) * 1.15f;
                list.Add(Bar(cam.X - ox, s * cam.Y - oy, cam.X + ox, s * cam.Y + oy, 1.8f, a == turn ? 0.5f : 0.08f, steel, overlap: 0));
            }
            list.Add(Block(cam.X - 0.3f, s * cam.Y - 0.3f, -0.95f, cam.X + 0.3f, s * cam.Y + 0.3f, 0.95f, copper));
            if (withString) list.Add(Bar(cam.X + CamString, s * cam.Y, nock.X, nock.Y, 0.24f, 0.24f, cord, overlap: 0));
        }
        // Zugseile über Kreuz
        list.Add(Bar(cam.X - 0.6f, cam.Y, -0.6f, -4.8f, 0.18f, 0.18f, copper, 0.3f, 0));
        list.Add(Bar(cam.X - 0.6f, -cam.Y, -0.6f, 4.8f, 0.18f, 0.18f, copper, -0.3f, 0));
        return list;
    }

    /// <summary>Höhe der Sehnenmitte einer Armbrust: entspannt bei den Armenden, gespannt an der Nuss.</summary>
    private static float CrossbowStringY(float draw) => Lerp(5.2f, -1.2f, draw);

    private static List<ModelBox> CrossbowParts(BowKind kind, float draw, bool loaded, int wood)
    {
        int cord = BlockRegistry.TileToolCord, bone = BlockRegistry.TileToolBone, iron = Metal(2), steel = Metal(3), leather = BlockRegistry.TileToolLeather;
        int stock = WoodTile(wood, kind switch { BowKind.Repeating => Planks(11), BowKind.SteelCrossbow => Planks(9), _ => Planks(4) });
        int prod = kind switch { BowKind.Winch => iron, BowKind.SteelCrossbow => steel, _ => WoodTile(wood, BlockRegistry.TileToolWood) };
        float thick = kind is BowKind.Winch or BowKind.SteelCrossbow ? 1.25f : kind == BowKind.Repeating ? 0.85f : 1.05f;
        var list = new List<ModelBox>
        {
            Block(-1.05f, -11, -1.15f, 1.05f, -5.5f, 0.85f, stock),                 // Kolben
            Block(-0.75f, -5.5f, -0.85f, 0.75f, 7.6f, 0.8f, stock),                 // Säule
            Block(-0.85f, -11.4f, -1.25f, 0.85f, -11, 0.95f, iron),                 // Kappe
            Block(-0.22f, -7.6f, -2.3f, 0.22f, -6.8f, -1.15f, iron),                // Abzug
            Block(-0.22f, -6.8f, -2.35f, 0.22f, -4.6f, -1.95f, iron),
            Block(-0.55f, -1.9f, 0.8f, 0.55f, -1.1f, 1.45f, bone),                  // Nuss
            Block(-0.95f, 6.3f, -1.05f, 0.95f, 7.5f, 1f, cord),                     // Bindung der Arme
        };
        // Arme: nach außen und zurück gebogen, beim Spannen weiter zurück
        (float X, float Y) Prod(float s, float t) => (s * 6.1f * t * (1 - draw * 0.06f * t), 7.1f - 1.7f * t * t - draw * 1.3f * t * t);
        foreach (float s in new[] { 1f, -1f })
        {
            for (int i = 0; i < 4; i++)
            {
                var a = Prod(s, i / 4f);
                var b = Prod(s, (i + 1) / 4f);
                list.Add(Bar(a.X, a.Y, b.X, b.Y, thick * (1 - i * 0.14f), thick * (1.2f - i * 0.16f), prod));
            }
            var tip = Prod(s, 1);
            list.Add(Block(tip.X - 0.4f, tip.Y - 0.4f, -0.5f, tip.X + 0.4f, tip.Y + 0.4f, 0.5f, kind == BowKind.Crossbow ? bone : iron));
            list.Add(Bar(tip.X, tip.Y, 0, CrossbowStringY(draw), 0.24f, 0.24f, cord, 0.95f, 0));
        }
        if (kind is not BowKind.Repeating) // Steigbügel vorn zum Spannen
        {
            list.Add(Block(-1.5f, 7.6f, -0.3f, -1, 9.1f, 0.3f, iron));
            list.Add(Block(1, 7.6f, -0.3f, 1.5f, 9.1f, 0.3f, iron));
            list.Add(Block(-1.5f, 9.1f, -0.35f, 1.5f, 9.6f, 0.35f, iron));
        }
        if (kind == BowKind.Winch)
        {
            // Zahnrad und Kurbel oben auf dem Kolben; beim Laden dreht sie sich dreimal
            float turn = draw * MathF.PI * 6;
            list.Add(Bar(0, -9.9f, 0, -7.7f, 2.2f, 0.5f, iron, 1.15f, 0));
            list.Add(Bar(-0.78f, -9.58f, 0.78f, -8.02f, 2.2f, 0.44f, steel, 1.2f, 0));
            float hx = MathF.Cos(turn) * 2.6f, hy = -8.8f + MathF.Sin(turn) * 2.6f;
            list.Add(Bar(0, -8.8f, hx, hy, 0.55f, 0.45f, steel, 1.75f));
            list.Add(Block(hx - 0.45f, hy - 0.45f, 1.6f, hx + 0.45f, hy + 0.45f, 3f, BlockRegistry.TileToolWood));
            list.Add(Block(-0.45f, -9.25f, 0.85f, 0.45f, -8.35f, 2.1f, iron));
        }
        if (kind == BowKind.Repeating)
        {
            // Magazin auf der Säule und der Hebel, mit dem gespannt wird
            list.Add(Block(-1.05f, -0.6f, 1.5f, -0.75f, 6, 3.6f, stock));
            list.Add(Block(0.75f, -0.6f, 1.5f, 1.05f, 6, 3.6f, stock));
            list.Add(Block(-0.75f, -0.6f, 1.5f, 0.75f, -0.2f, 3.4f, stock));
            list.Add(Block(-0.95f, 1.4f, 3.6f, 0.95f, 2.2f, 3.95f, leather));
            list.Add(Block(-0.95f, 3.8f, 3.6f, 0.95f, 4.6f, 3.95f, leather));
            float lever = Lerp(-8.5f, -5, draw);
            list.Add(Bar(0, 0.5f, 0, lever, 0.5f, 0.5f, iron, 4.1f));
            list.Add(Block(-0.9f, lever - 0.5f, 3.75f, 0.9f, lever + 0.2f, 4.45f, BlockRegistry.TileToolWood));
        }
        if (kind == BowKind.SteelCrossbow) // Kimme und Korn
        {
            list.Add(Block(-0.45f, -4.2f, 0.8f, -0.2f, -3.6f, 2, steel));
            list.Add(Block(0.2f, -4.2f, 0.8f, 0.45f, -3.6f, 2, steel));
            list.Add(Block(-0.12f, 6.6f, 1, 0.12f, 7.2f, 2.1f, steel));
        }
        if (loaded)
        {
            int count = kind == BowKind.Repeating ? 3 : 1;
            for (int i = 0; i < count; i++)
            {
                float z = 0.95f + (kind == BowKind.Repeating ? 0.8f + i * 0.65f : 0);
                list.Add(Block(-0.24f, -1.1f, z, 0.24f, 7, z + 0.45f, BlockRegistry.TileToolWood));
                list.Add(Block(-0.45f, 7, z - 0.02f, 0.45f, 8, z + 0.47f, steel));
                list.Add(Block(-0.2f, 8, z + 0.05f, 0.2f, 9, z + 0.4f, BlockRegistry.TileToolEdge0 + 5));
                if (i == 0) list.Add(Block(-0.75f, -1, z + 0.17f, 0.75f, 0.9f, z + 0.27f, leather));
            }
        }
        return list;
    }

    private static List<ModelBox> LauncherShape(Hunting.Launcher launcher, float draw, bool loaded, bool withString = true, int wood = 0) =>
        GunState.Has(launcher.Item) ? DrawGun(new GunLook(GunBuild.Standard(launcher.Item), loaded)).Boxes // Schusswaffen (Models.Guns.cs)
        : launcher.Kind == BowKind.AirHarpoon ? AirHarpoonShape(draw, loaded)
        : launcher.Kind == BowKind.DartRifle ? DartRifleShape(draw, loaded)
        : launcher.Crossbow ? CrossbowParts(launcher.Kind, draw, loaded, wood)
        : launcher.Kind == BowKind.Compound ? CompoundBow(draw, withString, wood)
        : HandBow(Form(launcher.Kind, wood), draw, withString);

    private static readonly Dictionary<(ushort, int, bool, bool, int), MeshData> LauncherCache = new();

    /// <summary>So viele Stufen hat das Spannen im Bild.</summary>
    public const int DrawSteps = 16;

    /// <summary>
    /// Form fürs Symbol: die Armbrust gespannt, sonst verschwindet die Sehne hinter dem Bügel und sie sieht aus wie eine Hacke. Mit
    /// <paramref name="wood"/> in dieser Holzart (<see cref="GunWood.Of"/>).
    /// </summary>
    internal static IReadOnlyList<ModelBox>? IconShape(ushort item, int wood = 0) =>
        Hunting.LauncherOf(item) is { } l && (l.Crossbow || wood > 0) ? Separate(LauncherShape(l, l.Crossbow ? 1 : 0, false, true, wood)).Select(b => b.Spun(ToolTurn)).ToList()
        : Tool(item) ?? Shield(item);

    /// <summary>
    /// Bogen oder Armbrust aufrecht (nicht gedreht) für das Spannen im Bild: <paramref name="draw"/> 0 bis 1 (bei der Armbrust der
    /// Ladefortschritt), <paramref name="loaded"/> mit Bolzen, <paramref name="wood"/> die Holzart (<see cref="WoodOf"/>).
    /// </summary>
    public static MeshData LauncherMesh(ushort item, float draw, bool loaded, bool withString = true, int wood = 0)
    {
        int step = System.Math.Clamp((int)MathF.Round(draw * DrawSteps), 0, DrawSteps);
        lock (Lock)
        {
            if (LauncherCache.TryGetValue((item, step, loaded, withString, wood), out var cached)) return cached;
            var m = new MeshData();
            if (Hunting.LauncherOf(item) is { } l) Emit(m, Separate(LauncherShape(l, step / (float)DrawSteps, loaded, withString, wood)), 0, 0, 0, 1, 0);
            return LauncherCache[(item, step, loaded, withString, wood)] = m;
        }
    }

    // ---------------- Pfeile, Bolzen, Wurfspieße ----------------

    /// <summary>Kachel der Spitze nach dem Werkstoff: Feuerstein, Stein oder Metall.</summary>
    private static int HeadTile(Hunting.Projectile p) =>
        p.Metal is { } m ? ToolMaterials.SurfaceTile(m) : StoneAgeMaterials.SurfaceTile(HeadStuff(p.Item));

    private static int EdgeTile(Hunting.Projectile p) =>
        p.Metal is { } m ? ToolMaterials.EdgeTile(m) : StoneAgeMaterials.EdgeTile(HeadStuff(p.Item));

    /// <summary>Woraus die Spitze eines Pfeils ohne Metall ist; der primitive Pfeil hat die aus Feuerstein.</summary>
    private static StoneAgeStuff HeadStuff(ushort item) => StoneAgeMaterials.StuffOf(item)
        ?? (item == Content.Thrown.ThrownItems.BoneArrow ? StoneAgeStuff.Bone : StoneAgeStuff.Flint);

    /// <summary>Stil der Metallspitze, oder null bei Stein.</summary>
    private static ToolStyle? StyleOf(Hunting.Projectile p) => p.Metal is { } m ? ToolMaterials.Get(m).Style : null;

    /// <summary>Ein Pfeil (Spitze bei +8): Schaft, gekreuzte Federn, Kerbe; der Jagdpfeil hat eine breite Spitze mit Widerhaken.</summary>
    private static List<ModelBox> Arrow(Hunting.Projectile p)
    {
        int head = HeadTile(p), edge = EdgeTile(p);
        int cord = BlockRegistry.TileToolCord, wood = BlockRegistry.TileToolWood, feather = BlockRegistry.TileToolBone;
        var list = new List<ModelBox>
        {
            Block(-0.32f, -7, -0.32f, 0.32f, 4.5f, 0.32f, wood),
            Block(-0.5f, 4.5f, -0.5f, 0.5f, 5.3f, 0.5f, cord),
            Block(-1.35f, -6.5f, -0.08f, 1.35f, -3.4f, 0.08f, feather),
            Block(-0.09f, -6.6f, -1.35f, 0.09f, -3.5f, 1.35f, feather),
            Block(-0.45f, -7.6f, -0.45f, 0.45f, -7, 0.45f, cord), // Kerbe für die Sehne
        };
        void Head(float left, float y0, float right, float y1, float half, int tile) => list.Add(Block(left, y0, -half, right, y1, half, tile));
        void Barbs(float inner, float outer, float y0, float y1)
        {
            Head(-outer, y0, -inner, y1, 0.16f, edge);
            Head(inner, y0, outer, y1, 0.16f, edge);
        }
        if (p.Item == Content.Thrown.ThrownItems.CrudeArrow) list.RemoveAll(b => b.Tile == feather); // ohne Federn
        if (p.Item == Content.Thrown.ThrownItems.BoneArrow) // eine glatte, lange Knochenspitze
        {
            Head(-0.5f, 5.3f, 0.5f, 6.4f, 0.4f, head);
            Head(-0.34f, 6.4f, 0.34f, 7.3f, 0.3f, head);
            Head(-0.18f, 7.3f, 0.18f, 8, 0.18f, edge);
            return list;
        }
        var style = StyleOf(p);
        if (p.Kind == Hunting.AmmoKind.Broadhead)
        {
            switch (style)
            {
                case ToolStyle.Forged: // lange Widerhaken
                    Barbs(1.2f, 1.9f, 4, 5.4f);
                    Head(-1.9f, 5.4f, 1.9f, 6.2f, 0.22f, edge);
                    Head(-1, 6.2f, 1, 7.1f, 0.24f, head);
                    Head(-0.4f, 7.1f, 0.4f, 8, 0.2f, edge);
                    break;
                case ToolStyle.Refined: // Mondsichel: zwei Hörner nach vorn
                    Head(-0.5f, 5.3f, 0.5f, 6, 0.3f, head);
                    Head(-1.5f, 6, 1.5f, 6.8f, 0.22f, edge);
                    Barbs(1.15f, 1.9f, 6.8f, 8);
                    break;
                default: // Bronze hat einen dritten und vierten Flügel
                    Barbs(1.05f, 1.7f, 4.4f, 5.3f);
                    Head(-1.7f, 5.3f, 1.7f, 6.2f, 0.22f, edge);
                    Head(-1.05f, 6.2f, 1.05f, 7.1f, 0.24f, head);
                    Head(-0.4f, 7.1f, 0.4f, 8, 0.2f, edge);
                    if (style == ToolStyle.Cast)
                        foreach (float z in new[] { -1.4f, 0.5f })
                            list.Add(Block(-0.16f, 4.6f, z, 0.16f, 6, z + 0.9f, edge));
                    break;
            }
        }
        else if (style is null) // geklopft: Kerben und Zacken
        {
            Barbs(0.45f, 1.25f, 5, 6);
            Head(-1, 6, 1.1f, 6.75f, 0.25f, head);
            Head(-0.65f, 6.75f, 0.65f, 7.5f, 0.22f, head);
            Head(-0.25f, 7.5f, 0.35f, 8, 0.2f, edge);
        }
        else
        {
            switch (style)
            {
                case ToolStyle.Cast: // Flügelspitze
                    Barbs(0.6f, 1.35f, 4.9f, 6.2f);
                    Head(-0.85f, 6, 0.85f, 6.9f, 0.25f, head);
                    Head(-0.35f, 6.9f, 0.35f, 8, 0.2f, edge);
                    break;
                case ToolStyle.Forged: // vierkantiger Dorn
                    Head(-0.4f, 5.3f, 0.4f, 6.3f, 0.4f, head);
                    Head(-0.55f, 6.3f, 0.55f, 6.8f, 0.55f, head);
                    Head(-0.25f, 6.8f, 0.25f, 8, 0.25f, edge);
                    break;
                case ToolStyle.Refined: // schmales Blatt mit Widerhaken
                    Barbs(0.5f, 1.15f, 4.8f, 6);
                    Head(-0.65f, 5.7f, 0.65f, 6.9f, 0.22f, head);
                    Head(-0.45f, 6.9f, 0.45f, 7.4f, 0.2f, edge);
                    Head(-0.2f, 7.4f, 0.2f, 8, 0.18f, edge);
                    break;
                default: // Kupfer: schlichtes Dreieck
                    Head(-1.05f, 5.3f, 1.05f, 6.2f, 0.25f, edge);
                    Head(-0.7f, 6.2f, 0.7f, 7.1f, 0.22f, head);
                    Head(-0.35f, 7.1f, 0.35f, 8, 0.2f, edge);
                    break;
            }
        }
        return list;
    }

    /// <summary>Ein Armbrustbolzen (Spitze bei +6): kurz und dick, vierkantige Spitze, Flügel aus Leder.</summary>
    private static List<ModelBox> Bolt(Hunting.Projectile p)
    {
        int head = HeadTile(p), edge = EdgeTile(p);
        bool winged = StyleOf(p) == ToolStyle.Refined;
        return
        [
            Block(-0.45f, -6.5f, -0.45f, 0.45f, 2.8f, 0.45f, BlockRegistry.TileToolWood),
            Block(-0.75f, 2.8f, -0.75f, 0.75f, winged ? 3.8f : 4.2f, 0.75f, head),
            winged ? Block(-1.3f, 3.8f, -0.2f, 1.3f, 4.6f, 0.2f, edge) : Block(-0.5f, 4.2f, -0.5f, 0.5f, 5.2f, 0.5f, edge),
            winged ? Block(-0.55f, 4.6f, -0.35f, 0.55f, 5.2f, 0.35f, edge) : Block(-0.3f, 5.2f, -0.3f, 0.3f, 5.6f, 0.3f, edge),
            Block(-0.22f, 5.2f, -0.22f, 0.22f, 6, 0.22f, edge),
            Block(-1.15f, -6.2f, -0.1f, 1.15f, -3.8f, 0.1f, BlockRegistry.TileToolLeather),
            Block(-0.55f, -7.2f, -0.55f, 0.55f, -6.5f, 0.55f, BlockRegistry.TileToolCord),
        ];
    }

    /// <summary>Ein Wurfspieß (Spitze bei +11,5): dünner langer Schaft, schmale Spitze, Lederschlaufe am Schwerpunkt.</summary>
    private static List<ModelBox> Javelin(Hunting.Projectile p, bool tempered = false)
    {
        int head = HeadTile(p), edge = EdgeTile(p);
        var (keen, seam) = tempered && p.Metal is { } metal ? (HardTile(metal, 2), HardTile(metal, 3)) : (edge, -1); // Spitze und Klingen angelassen (Models.Quench.cs)
        var list = new List<ModelBox>
        {
            Block(-0.42f, -11.25f, -0.42f, 0.42f, 7, 0.42f, Planks(0)),
            Block(-0.6f, -11.25f, -0.6f, 0.6f, -10, 0.6f, head),        // Schuh am Ende
            Block(-0.6f, -8.2f, -0.6f, 0.6f, -5.4f, 0.6f, BlockRegistry.TileToolLeather),
        };
        void Part(float half, float y0, float y1, float deep, int tile) => list.Add(Block(-half, y0, -deep, half, y1, deep, tile));
        void Tip(float half, float y0, float y1, float deep) => list.AddRange(Keen(Block(-half, y0, -deep, half, y1, deep, keen), edge, seam, 3));
        switch (StyleOf(p))
        {
            case ToolStyle.Cast: // Ring und Blatt mit Mittelrippe
                Part(0.8f, 6.4f, 7.2f, 0.8f, edge);
                Part(0.6f, 7.2f, 8.2f, 0.3f, head);
                Part(1.6f, 8.2f, 9.6f, 0.22f, edge);
                Part(1, 9.6f, 10.6f, 0.22f, edge);
                Part(0.3f, 10.6f, 11.5f, 0.2f, edge);
                Part(0.25f, 7.8f, 10.6f, 0.45f, head);
                break;
            case ToolStyle.Forged: // langer Hals mit Widerhaken
                Part(0.68f, 6.4f, 7.6f, 0.68f, head);
                Part(0.28f, 7.6f, 10, 0.28f, head);
                list.AddRange(Keen(Block(-1.45f, 8.4f, -0.22f, -0.7f, 9.6f, 0.22f, keen), edge, seam, 2));
                list.AddRange(Keen(Block(0.7f, 8.4f, -0.22f, 1.45f, 9.6f, 0.22f, keen), edge, seam, 2));
                Part(1.45f, 9.6f, 10.2f, 0.24f, keen);
                Part(0.6f, 10.2f, 10.8f, 0.26f, head);
                Tip(0.25f, 10.8f, 11.5f, 0.2f);
                break;
            case ToolStyle.Refined: // lange Nadel zwischen zwei Bunden
                Part(0.85f, 6.4f, 7, 0.85f, edge);
                Part(0.55f, 7, 8.6f, 0.55f, head);
                Part(0.75f, 7.6f, 8, 0.75f, edge);
                Part(0.4f, 8.6f, 10.2f, 0.4f, head);
                Tip(0.22f, 10.2f, 11.5f, 0.22f);
                break;
            default: // Kupfer: verschnürtes Dreieck
                Part(0.68f, 6.4f, 7.6f, 0.68f, BlockRegistry.TileToolCord);
                Part(1.25f, 7.6f, 9, 0.25f, edge);
                Part(0.8f, 9, 10.3f, 0.23f, edge);
                Part(0.3f, 10.3f, 11.5f, 0.2f, edge);
                break;
        }
        return list;
    }
}
