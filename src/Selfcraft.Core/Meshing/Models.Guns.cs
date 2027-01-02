using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Was man einer Schusswaffe ansieht: ihre Bauart, ob sie schussbereit ist (Hahn gespannt, Lunte glimmt) und ob der Ladestock steckt. Dazu, was sich bei
/// Patronenwaffen bewegt, in Stufen von 0 bis <see cref="Steps"/>. Nach Inhalt vergleichbar, damit gleiche Waffen sich ein Netz teilen.
/// </summary>
public readonly record struct GunLook(GunBuild Build, bool Ready = false, bool RodOut = false)
{
    public const int Steps = 8;

    /// <summary>Wie weit Trommel, Läufe, Hebel, Kammerstängel, Vorderschaft oder Schlitten offen stehen.</summary>
    public byte Open { get; init; }

    /// <summary>Wie weit die Trommel zur nächsten Kammer gedreht ist (0 bis 3).</summary>
    public byte Turn { get; init; }

    /// <summary>Was in der offenen Trommel oder den offenen Läufen zu sehen ist: Patronen und leere Hülsen.</summary>
    public byte Filled { get; init; }
    public byte Spent { get; init; }

    /// <summary>Die Lampe brennt; das Zweibein steht auf.</summary>
    public bool Lit { get; init; }
    public bool Rested { get; init; }

    /// <summary>So sieht dieser Gegenstand aus, wenn man ihn in der Hand hält oder ablegt.</summary>
    public static GunLook Of(ItemStack gun, GunBook? book) =>
        new(GunBook.BuildOf(gun, book) ?? GunBuild.Standard(gun.Id), GunState.Loaded(gun).Count > 0) { Lit = GunState.LampOn(gun) };
}

/// <summary>
/// Schusswaffen, zusammengesetzt aus Grundkörper (Schloss, Abzug, Beschläge) und angebauten Teilen. Alle liegen im selben Rahmen (Pixel): der Lauf nach
/// +Y, das Visier nach +Z, das Schloss nach +X, die Faust umfasst (0, <see cref="ToolGrip"/>, 0). Eine neue Waffe braucht einen Eintrag in
/// <see cref="GunForms"/>, ein neues Teil einen in <see cref="PartForms"/>; Fach, Hand, Mitspieler, Bank und Umbaufenster zeichnen sie dann von selbst.
/// </summary>
public static partial class Models
{
    /// <summary>
    /// Zeichnet Quader in den Rahmen einer Waffe, verschoben an die Stelle eines Teils. Schräge drehen sich um den Ursprung und werden vorher so versetzt,
    /// dass sie an ihrem Platz bleiben: Danach kippt <see cref="ToolTurn"/> alles zusammen in die Hand.
    /// </summary>
    private sealed class GunPen
    {
        public readonly List<ModelBox> Boxes = [];

        /// <summary>Zu welchem Schritt des Bauplans jeder Quader gehört (<see cref="BenchPlan.Steps"/>).</summary>
        public readonly List<int> Steps = [];

        public float Y, Z;
        public int Step;

        /// <summary>
        /// Um so viele Grad kippt alles Folgende um das Scharnier (<see cref="HingeY"/>, <see cref="HingeZ"/>), wie die Läufe der Doppelflinte. Geht nicht mit
        /// Quadern, die schon um Y gedreht sind.
        /// </summary>
        public float Tip, HingeY, HingeZ;

        private void Add(ModelBox b)
        {
            if (Tip != 0 && b.RotY == 0)
            {
                var (sr, cr) = MathF.SinCos(Tip * MathF.PI / 180);
                float dy = HingeY - (HingeY * cr - HingeZ * sr), dz = HingeZ - (HingeY * sr + HingeZ * cr);
                var (s, c) = MathF.SinCos((b.RotX + Tip) * MathF.PI / 180);
                float y = dy * c + dz * s, z = dz * c - dy * s;
                b = b with { Y0 = b.Y0 + y, Y1 = b.Y1 + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, RotX = b.RotX + Tip };
            }
            Boxes.Add(b);
            Steps.Add(Step);
        }

        public void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1) => Add(new(x0, y0 + Y, z0 + Z, x1, y1 + Y, z1 + Z, tile, end));

        /// <summary>Links und rechts gleich.</summary>
        public void Both(float x0, float y0, float z0, float x1, float y1, float z1, int tile)
        {
            B(x0, y0, z0, x1, y1, z1, tile);
            B(-x1, y0, z0, -x0, y1, z1, tile);
        }

        /// <summary>Quer hindurch, sodass es links und rechts herausschaut.</summary>
        public void Through(float half, float y0, float z0, float y1, float z1, int tile) => B(-half, y0, z0, half, y1, z1, tile);

        /// <summary>Quader um (cx, cy, cz) mit diesen Kantenlängen, erst um X, dann um Y gedreht (Grad).</summary>
        public void Turned(float cx, float cy, float cz, float w, float h, float d, float rx, float ry, int tile)
        {
            cy += Y;
            cz += Z;
            // Rückwärts drehen: Y, dann X
            var (s, c) = MathF.SinCos(-ry * MathF.PI / 180);
            float x = cx * c + cz * s, z = -cx * s + cz * c;
            (s, c) = MathF.SinCos(-rx * MathF.PI / 180);
            float y = cy * c - z * s;
            z = cy * s + z * c;
            Add(new(x - w / 2, y - h / 2, z - d / 2, x + w / 2, y + h / 2, z + d / 2, tile, RotX: rx, RotY: ry));
        }

        /// <summary>Leiste von (y0, z0) nach (y1, z1) in der Ebene des Schlosses.</summary>
        public void Strip(float x0, float x1, float y0, float z0, float y1, float z1, float thick, int tile)
        {
            float dy = y1 - y0, dz = z1 - z0;
            Turned((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, x1 - x0, MathF.Sqrt(dy * dy + dz * dz), thick, MathF.Atan2(dz, dy) * 180 / MathF.PI, 0, tile);
        }

        /// <summary>Rundes Rohr oder Stab längs des Laufs, als Achteck; die Enden sind um ein Weniges gestuft, damit keine zwei Flächen zusammenfallen.</summary>
        public void Round(float y0, float y1, float r, int tile, float x = 0, float z = 0, int end = -1)
        {
            float c = r * 0.5f, m = r * 0.78f, d = System.Math.Min(0.08f, (y1 - y0) / 6);
            B(x - r, y0, z - c, x + r, y1, z + c, tile, end);
            B(x - c, y0 + d, z - r, x + c, y1 - d, z + r, tile, end);
            if (r > 0.5f) B(x - m, y0 + 2 * d, z - m, x + m, y1 - 2 * d, z + m, tile, end);
        }

        /// <summary>Kantiger Lauf mit acht gleichen Flächen; nur für Langes, seine Enden sind leicht gestuft.</summary>
        public void Octagon(float y0, float y1, float r, int tile)
        {
            float half = r * 0.41f;
            B(-half, y0, -r, half, y1, r, tile);
            B(-r, y0 + 0.08f, -half, r, y1 - 0.08f, half, tile);
            Turned(0, (y0 + y1) / 2, 0, 2 * r, y1 - y0 - 0.32f, 2 * half, 0, 45, tile);
            Turned(0, (y0 + y1) / 2, 0, 2 * r, y1 - y0 - 0.48f, 2 * half, 0, -45, tile);
        }

        /// <summary>Scheibe mit der Achse quer zum Lauf.</summary>
        public void Disc(float x0, float x1, float y, float z, float r, int tile)
        {
            float c = r * 0.5f;
            B(x0, y - c, z - r, x1, y + c, z + r, tile);
            B(x0, y + c, z - c, x1, y + r, z + c, tile);
            B(x0, y - r, z - c, x1, y - c, z + c, tile);
            if (r > 0.9f) B(x0 + 0.08f, y - r * 0.78f, z - r * 0.78f, x1 - 0.08f, y + r * 0.78f, z + r * 0.78f, tile);
        }
    }

    /// <summary>
    /// Womit ein Teil gezeichnet wird: seine Holzart, der Lauf der Waffe (Länge in Pixeln), wie weit der Schaft daran entlangläuft (0 bis 1) und an welchem
    /// Grundkörper es sitzt (null: lose).
    /// </summary>
    private readonly record struct PartPose(int Wood, float Barrel, float Forend, GunLook Look, GunForm? Form = null)
    {
        public GunStyle Style => Form?.Style ?? GunStyle.Stocked;

        /// <summary>Wie weit die Waffe offen steht (0 bis 1).</summary>
        public float Open => Look.Open / (float)GunLook.Steps;
    }

    /// <summary>Wie eine Waffe in der Hand liegt: am Hals des Schafts, an einem eigenen Griff unter dem Gehäuse, in einer Hand.</summary>
    private enum GunStyle : byte { Stocked, Gripped, Pistol }

    /// <summary>
    /// Ein Grundkörper: wo der Lauf hinten anfängt und wie hoch seine Achse liegt, wie weit der Schaft am Lauf entlangläuft, und was außer den Teilen zu
    /// sehen ist. <paramref name="Pan"/>: Pfanne, dort zischt das Zündpulver; <paramref name="Support"/>: wo die linke Hand den Schaft stützt (ab dem Lauf).
    /// </summary>
    private sealed record GunForm(float Breech, float Axis, float Forend, (float X, float Y, float Z) Pan, float Support, Action<GunPen, PartPose> Body)
    {
        /// <summary>Wo die Teile außer Lauf, Schaft und Mündung sitzen, ab dem hinteren Ende des Laufs.</summary>
        public (float Y, float Z) Sight { get; init; } = (1, 1);
        public (float Y, float Z) Magazine { get; init; } = (-1, -1.5f);
        public (float Y, float Z) ForendAt { get; init; } = (5, -1);
        public GunStyle Style { get; init; }

        /// <summary>Wohin das Magazin herausrutscht (Pixel, bis es frei ist), und wie schräg es steckt (Grad).</summary>
        public (float Y, float Z) MagazineWay { get; init; } = (0, -5);
        public float MagazineLean { get; init; }

        /// <summary>Scharnier und Winkel (Grad) der Läufe, die zum Laden abkippen.</summary>
        public (float Y, float Z, float Angle) Tips { get; init; }

        /// <summary>Wo die leeren Hülsen herauskommen.</summary>
        public (float X, float Y, float Z) Port { get; init; }

        /// <summary>So hoch über der Laufachse geht der Blick über Kimme und Korn; 0: ein Stück über dem Platz des Visiers.</summary>
        public float Line { get; init; }

        /// <summary>Wo einzelne Patronen hineinkommen, und aus welcher Richtung die Hand sie bringt.</summary>
        public (float X, float Y, float Z) Feed { get; init; }
        public (float X, float Y, float Z) FeedFrom { get; init; } = (0.4f, 0, 1);
    }

    private static int Gt(int k) => WeaponBench.Tile(k);

    // ---------------- Grundkörper ----------------

    private static readonly Dictionary<ushort, GunForm> GunForms = new()
    {
        [ItemIds.HandCannon] = new(0.5f, 0, 0, (0.6f, 0.9f, 1.1f), 0.5f, HandCannonBody),
        [ItemIds.Matchlock] = new(-3, 0.9f, 0.62f, (1.3f, 0.2f, 0.5f), 6.5f, MatchlockBody),
        [ItemIds.Musket] = new(-3, 0.9f, 0.86f, (1.3f, 0.2f, 0.6f), 6.5f, MusketBody),
        [ItemIds.FlintRifle] = new(-3, 0.9f, 0.56f, (1.3f, 0.2f, 0.6f), 6, FlintRifleBody),
        [ItemIds.FlintPistol] = new(-3.2f, 2.2f, 0.7f, (1.2f, 0.2f, 0.6f), 2, FlintPistolBody) { Style = GunStyle.Pistol },
        [ItemIds.Blunderbuss] = new(-3, 0.9f, 0.62f, (1.3f, 0.2f, 0.6f), 4.5f, BlunderbussBody),
        // ab der Industrie (Models.Guns.Later.cs)
        [ItemIds.Revolver] = new(-2.1f, 2.3f, 0, default, 1, RevolverBody) { Style = GunStyle.Pistol, Line = 1.25f, Port = (-2.3f, -3, -1.4f), Feed = (-2.3f, -2.9f, -0.75f), FeedFrom = (-0.3f, -1, 0.25f) },
        [ItemIds.HeavyRevolver] = new(-1.9f, 2.5f, 0, default, 1, HeavyRevolverBody) { Style = GunStyle.Pistol, Sight = (-3.1f, 1.02f), Line = 1.2f, Port = (-2.7f, -3.4f, -1.6f), Feed = (-2.67f, -3.35f, -0.9f), FeedFrom = (-0.3f, -1, 0.25f) },
        [ItemIds.DoubleShotgun] = new(-3, 0.9f, 0.46f, default, 5, DoubleShotgunBody) { Tips = (0.7f, -1.1f, -34), Line = 1, Port = (0, 0.3f, 0.5f), Feed = (0.58f, 0.55f, 0.4f), FeedFrom = (0.1f, -0.83f, 0.56f) },
        [ItemIds.LeverRifle] = new(-3, 0.95f, 0.52f, default, 5, LeverRifleBody) { Sight = (-2.7f, 0.8f), Line = 1.15f, Port = (0.2f, -1.8f, 1), Feed = (1.1f, -1.45f, -0.8f), FeedFrom = (0.8f, -0.6f, 0) },
        [ItemIds.BoltRifle] = new(-2.6f, 0.9f, 0.52f, default, 5.5f, BoltRifleBody) { Sight = (-1.6f, 0.82f), ForendAt = (6.6f, -1.25f), Line = 1.05f, Port = (0.7f, -1.4f, 0.5f), Feed = (0.3f, -1.4f, 0.6f) },
        [ItemIds.AutoPistol] = new(-3.1f, 2.2f, 0, default, 1, AutoPistolBody)
            { Style = GunStyle.Pistol, Line = 1.12f, Sight = (-3.2f, 0.78f), Magazine = (-3.15f, -1.1f), MagazineWay = (-1.7f, -4.9f), MagazineLean = 19, Port = (0.6f, -0.6f, 0.4f) },
        [ItemIds.PumpShotgun] = new(-2.6f, 0.9f, 0.02f, default, 5.6f, PumpShotgunBody) { Sight = (-2.4f, 0.72f), ForendAt = (5.6f, -2.1f), Line = 1.05f, Port = (0.95f, -1.6f, 0), Feed = (0, -1.4f, -1.9f), FeedFrom = (0, -0.3f, -1) },
        [ItemIds.SelfLoadingRifle] = new(-2.4f, 0.9f, 0.42f, default, 5, SelfLoadingRifleBody)
            { Sight = (-2.2f, 0.98f), Line = 1.62f, Magazine = (-1.5f, -1.3f), ForendAt = (6.4f, -1.25f), Port = (0.85f, -1.6f, 0.35f) },
        [ItemIds.Smg] = new(1.1f, 1.7f, 0, default, 2.8f, SmgBody)
            { Style = GunStyle.Gripped, Line = 1.3f, Sight = (-3, 0.86f), Magazine = (-1.7f, -0.7f), ForendAt = (2.6f, -0.75f), Port = (0.8f, -1.8f, 0.2f) },
        [ItemIds.ModernPistol] = new(-3, 2.2f, 0, default, 1, ModernPistolBody)
            { Style = GunStyle.Pistol, Line = 1.12f, Sight = (-3.4f, 0.8f), Magazine = (-3.15f, -1.1f), MagazineWay = (-1.6f, -4.9f), MagazineLean = 18, ForendAt = (1.8f, -1.05f), Port = (0.66f, -0.7f, 0.45f) },
        [ItemIds.AssaultRifle] = new(0.6f, 2, 0, default, 4.4f, AssaultRifleBody)
            { Style = GunStyle.Gripped, Line = 1.55f, Sight = (-3.6f, 1.05f), Magazine = (-2.7f, -1.4f), ForendAt = (4.2f, -0.85f), Port = (0.62f, -2.7f, 0.2f) },
        [ItemIds.AutoShotgun] = new(0.5f, 1.9f, 0, default, 4.2f, AutoShotgunBody)
            { Style = GunStyle.Gripped, Line = 1.6f, Sight = (-3.4f, 1.12f), Magazine = (-2.6f, -1.4f), ForendAt = (4.2f, -1.0f), Port = (0.85f, -2.4f, 0.2f) },
        [ItemIds.PrecisionRifle] = new(0, 1.8f, 0, default, 5, PrecisionRifleBody)
            { Style = GunStyle.Gripped, Line = 1.45f, Sight = (-2.8f, 1.02f), Magazine = (-1.9f, -1.3f), ForendAt = (6.6f, -1.05f), Port = (0.7f, -1.8f, 0.3f) },
    };

    /// <summary>Handrohr: Schellen um Rohr und Stange, die Lunte in einem Haken, ihr Ende um die Stange gewickelt.</summary>
    private static void HandCannonBody(GunPen g, PartPose p)
    {
        int raw = Gt(WeaponBench.TileRaw), cord = Gt(WeaponBench.TileMatch);
        g.Step = 1;
        g.Round(-2.6f, -1.9f, 1.02f, raw);
        g.Round(-0.4f, 0.3f, 1.3f, raw);
        // Haken mit der Lunte, sie glimmt über dem Zündloch
        g.B(0.85f, -1.6f, -0.2f, 1.15f, -1.2f, 1.4f, raw);
        g.B(0.45f, -1.6f, 1.4f, 1.15f, -1.2f, 1.7f, raw);
        g.Strip(0.4f, 0.75f, -1.5f, 1.75f, p.Look.Ready ? 0.7f : -0.2f, p.Look.Ready ? 1.5f : 2.7f, 0.36f, cord);
        if (p.Look.Ready) g.B(0.36f, 0.6f, 1.2f, 0.8f, 1.05f, 1.6f, Gt(WeaponBench.TileEmber));
        foreach (float y in (float[])[-9.6f, -9, -8.4f]) g.Round(y, y + 0.45f, 0.98f, cord);
        g.B(0.7f, -8.4f, -0.2f, 1.05f, -1.4f, 0.15f, cord);
    }

    private static void TriggerGuard(GunPen g, int tile, float y = -3.4f)
    {
        g.B(-0.14f, y - 0.1f, -2.3f, 0.14f, y + 0.2f, -1.3f, Gt(WeaponBench.TileBright));
        g.B(-0.28f, y - 1.3f, -2.75f, 0.28f, y + 1.1f, -2.5f, tile);
        g.B(-0.26f, y + 0.9f, -2.6f, 0.26f, y + 1.2f, -1.3f, tile);
        g.B(-0.26f, y - 1.5f, -2.6f, 0.26f, y - 1.2f, -1.5f, tile);
    }

    /// <summary>Kolbenplatte und ihre Kante oben.</summary>
    private static void ButtPlate(GunPen g, int tile)
    {
        g.B(-0.86f, -11.35f, -3.62f, 0.86f, -11, -0.62f, tile);
        g.B(-0.4f, -11.3f, -0.68f, 0.4f, -10, -0.52f, tile);
    }

    /// <summary>Ladestock unter dem Lauf, in Hülsen; beim Laden hält ihn die Hand.</summary>
    private static void Ramrod(GunPen g, PartPose p, int pipe, float z = -1.42f)
    {
        float end = p.Barrel * p.Forend;
        foreach (float at in (float[])[0.3f, 0.85f]) g.B(-0.42f, end * at, z - 0.38f, 0.42f, end * at + 0.9f, z + 0.3f, pipe);
        if (p.Look.RodOut) return;
        g.Round(1.2f, p.Barrel - 0.3f, 0.24f, Gt(WeaponBench.TileHorn), z: z);
        g.Round(p.Barrel - 0.3f, p.Barrel + 0.15f, 0.34f, pipe, z: z);
    }

    /// <summary>Schelle um Schaft und Lauf.</summary>
    private static void Band(GunPen g, float y, float width, int tile, float r = 1.04f)
    {
        g.B(-r, y, -1.2f, r, y + width, 0.3f, tile);
        g.B(-r * 0.8f, y + 0.02f, -1.45f, r * 0.8f, y + width - 0.02f, 0.86f, tile);
    }

    /// <summary>
    /// Steinschloss auf der rechten Seite: Platte, Pfanne, davor die Batterie, dahinter der Hahn mit dem Feuerstein. Gespannt steht der Hahn hinten und die
    /// Batterie deckt die Pfanne; nach dem Schuss liegt er vorn, und sie ist aufgeklappt.
    /// </summary>
    private static void FlintlockParts(GunPen g, bool cocked, int pan, float side = 0.9f)
    {
        int bright = Gt(WeaponBench.TileBright), raw = Gt(WeaponBench.TileSpring);
        float x = side;
        g.B(x - 0.1f, -2.9f, -0.85f, x + 0.2f, 1.3f, 0.2f, bright);
        g.B(x - 0.1f, -3.5f, -0.65f, x + 0.17f, -2.9f, 0, bright);
        g.B(x + 0.05f, 0, 0.15f, x + 0.85f, 0.9f, 0.45f, pan);
        // Batterie und ihre Feder
        if (cocked)
        {
            g.B(x + 0.1f, 0.05f, 0.45f, x + 0.75f, 1.1f, 0.62f, bright);
            g.Strip(x + 0.12f, x + 0.73f, 0.1f, 0.55f, -0.1f, 1.75f, 0.24f, bright);
        }
        else g.Strip(x + 0.12f, x + 0.73f, 1, 0.5f, 1.9f, 1.55f, 0.24f, bright);
        g.Strip(x + 0.2f, x + 0.42f, 0.9f, 0, 2.1f, -0.3f, 0.2f, raw);
        // Hahn: Achse, geschwungener Arm, Lippen mit dem Stein
        const float py = -1.5f, pz = -0.2f;
        g.Disc(x + 0.18f, x + 0.5f, py, pz, 0.5f, bright);
        float ey = cocked ? -2.5f : -1.2f, ez = cocked ? 1.3f : 1.5f;
        g.Strip(x + 0.2f, x + 0.56f, py, pz, ey - 0.15f, (pz + ez) / 2, 0.46f, bright);
        g.Strip(x + 0.2f, x + 0.56f, ey - 0.15f, (pz + ez) / 2 - 0.1f, ey, ez, 0.4f, bright);
        float jaw = cocked ? 0.35f : -0.35f; // die Lippen kippen mit
        g.Strip(x + 0.1f, x + 0.7f, ey - 0.35f, ez - jaw * 0.3f, ey + 0.75f, ez + jaw * 0.4f, 0.2f, bright);
        g.Strip(x + 0.1f, x + 0.7f, ey - 0.35f, ez + 0.42f - jaw * 0.3f, ey + 0.65f, ez + 0.42f + jaw * 0.4f, 0.18f, bright);
        g.Strip(x + 0.16f, x + 0.64f, ey + 0.1f, ez + 0.21f, ey + 1.1f, ez + 0.21f + jaw * 0.5f, 0.24f, Gt(WeaponBench.TileFlint));
        g.B(x + 0.3f, ey - 0.12f, ez + 0.4f, x + 0.5f, ey + 0.12f, ez + 0.85f, bright);
    }

    /// <summary>Luntenbüchse: Luntenhahn vor der Pfanne, Hebel statt Abzug, die Lunte um den Schaft gewickelt, unter dem Lauf die angeklappte Stützgabel.</summary>
    private static void MatchlockBody(GunPen g, PartPose p)
    {
        int raw = Gt(WeaponBench.TileRaw), cord = Gt(WeaponBench.TileMatch), wood = p.Wood;
        g.Step = 1;
        g.B(0.8f, -3.2f, -0.85f, 1.08f, 1.5f, 0.15f, raw);
        g.B(0.85f, -0.2f, 0.1f, 1.75f, 0.8f, 0.4f, raw);
        g.B(0.85f, 0.75f, 0.3f, 1.65f, 0.95f, 0.95f, raw); // Schirm vor der Pfanne
        // Luntenhahn: S-förmig, kippt zum Schützen, gesenkt liegt die Glut in der Pfanne
        bool up = p.Look.Ready;
        g.Disc(1.02f, 1.3f, -2.3f, -0.2f, 0.42f, raw);
        float my = up ? -2.1f : -1.5f, mz = 1.0f, ey = up ? -1.1f : -0.2f, ez = up ? 1.9f : 1.05f;
        g.Strip(1.1f, 1.4f, -2.3f, -0.2f, my, mz, 0.34f, raw);
        g.Strip(1.1f, 1.4f, my, mz - 0.1f, ey, ez, 0.32f, raw);
        g.Both(1.0f, ey - 0.3f, ez - 0.3f, 1.0f, ey, ez, raw);
        g.Strip(1.06f, 1.44f, ey - 0.9f, ez + 0.5f, ey + 0.55f, ez - 0.25f, 0.36f, cord);
        if (up) g.B(1.04f, ey + 0.4f, ez - 0.5f, 1.46f, ey + 0.85f, ez - 0.08f, Gt(WeaponBench.TileEmber));
        // Lunte: hängt vom Hahn herunter und ist um den Schaft gewickelt
        g.Strip(1.1f, 1.4f, ey - 0.9f, ez + 0.5f, -4.6f, 0.1f, 0.3f, cord);
        foreach (float y in (float[])[-5.4f, -4.95f, -4.5f]) g.B(-0.82f, y, -1.75f, 0.82f, y + 0.34f, -0.2f, cord);
        // Hebel unten
        g.B(-0.16f, -4.8f, -2.5f, 0.16f, -1.6f, -2.25f, raw);
        g.B(-0.16f, -1.9f, -2.4f, 0.16f, -1.6f, -1.3f, raw);
        // Stützgabel, angeklappt
        g.Step = 2;
        float fork = p.Barrel * 0.93f;
        g.Round(1.6f, fork - 1.6f, 0.34f, wood, z: -1.75f);
        g.B(-0.75f, fork - 1.7f, -2.0f, 0.75f, fork - 1.3f, -1.5f, raw);
        g.Both(0.5f, fork - 1.4f, -1.95f, 0.75f, fork + 0.3f, -1.55f, raw);
        g.Step = 3;
        Band(g, 2.2f, 0.7f, raw);
        Band(g, p.Barrel * p.Forend - 1.1f, 0.7f, raw);
        ButtPlate(g, raw);
    }

    /// <summary>Steinschlossmuskete: lang, der Schaft fast bis zur Mündung, drei eiserne Schellen, Ladestock.</summary>
    private static void MusketBody(GunPen g, PartPose p)
    {
        int iron = Gt(WeaponBench.TileBright);
        g.Step = 1;
        FlintlockParts(g, p.Look.Ready, iron);
        g.Step = 2;
        TriggerGuard(g, iron);
        ButtPlate(g, iron);
        Ramrod(g, p, iron);
        float end = p.Barrel * p.Forend;
        Band(g, 3, 0.6f, iron);
        Band(g, end * 0.6f, 0.6f, iron);
        Band(g, end - 0.9f, 1, iron, 1.08f);
    }

    /// <summary>Steinschlossbüchse: kantiger Lauf, halber Schaft mit Backe, alles Beschlagene aus Messing, im Kolben ein Fach.</summary>
    private static void FlintRifleBody(GunPen g, PartPose p)
    {
        int brass = Gt(WeaponBench.TileBrass);
        g.Step = 1;
        FlintlockParts(g, p.Look.Ready, brass);
        g.Step = 2;
        TriggerGuard(g, brass);
        g.B(-0.3f, -5.6f, -2.8f, 0.3f, -4.5f, -2.35f, brass); // Fingerauflage
        ButtPlate(g, brass);
        Ramrod(g, p, brass);
        // Fach im Kolben, außen mit Rand
        g.B(0.7f, -10.4f, -2.6f, 0.9f, -7.2f, -1.4f, brass);
        g.Disc(0.7f, 0.92f, -7.1f, -2, 0.72f, brass);
        g.B(0.86f, -8.4f, -2.12f, 1.0f, -7.8f, -1.88f, Gt(WeaponBench.TileBright));
        g.B(-1.12f, -10.2f, -2, -0.68f, -6.6f, -0.95f, p.Wood); // Backe
        float end = p.Barrel * p.Forend;
        g.B(-1.0f, end - 0.2f, -1.3f, 1.0f, end + 0.7f, 0.2f, brass);
        g.B(-0.3f, end + 0.7f, -1.15f, 0.3f, p.Barrel - 1, -0.75f, Gt(WeaponBench.TileBarrel)); // Schiene, an der der Ladestock liegt
        g.B(-1.0f, end * 0.55f, -0.75f, 1.0f, end * 0.55f + 0.5f, -0.4f, brass); // Keil
    }

    /// <summary>Steinschlosspistole: kurz, runder Knauf aus Messing.</summary>
    private static void FlintPistolBody(GunPen g, PartPose p)
    {
        int brass = Gt(WeaponBench.TileBrass);
        g.Step = 1;
        FlintlockParts(g, p.Look.Ready, brass, 0.78f);
        g.Step = 2;
        g.B(-0.12f, -2.9f, -2.1f, 0.12f, -2.65f, -1.2f, Gt(WeaponBench.TileBright));
        g.B(-0.24f, -3.3f, -2.5f, 0.24f, -1.4f, -2.3f, brass);
        g.B(-0.22f, -1.6f, -2.4f, 0.22f, -1.3f, -1.15f, brass);
        g.Turned(0, -5.5f, -4.5f, 1.7f, 1.0f, 1.9f, -32, 0, brass);
        g.Turned(0, -5.9f, -4.8f, 1.2f, 0.6f, 1.3f, -32, 0, brass);
        Ramrod(g, p, brass, -1.25f);
        g.B(-0.86f, p.Barrel * p.Forend - 0.6f, -1.1f, 0.86f, p.Barrel * p.Forend + 0.1f, 0.15f, brass);
    }

    /// <summary>Donnerbüchse: kurz und dick, Beschläge aus Messing passend zum Trichter.</summary>
    private static void BlunderbussBody(GunPen g, PartPose p)
    {
        int brass = Gt(WeaponBench.TileBrass);
        g.Step = 1;
        FlintlockParts(g, p.Look.Ready, brass);
        g.Step = 2;
        TriggerGuard(g, brass);
        ButtPlate(g, brass);
        Ramrod(g, p, brass);
        Band(g, 1.9f, 0.9f, brass, 1.1f);
        g.B(-1.02f, p.Barrel * p.Forend - 0.5f, -1.3f, 1.02f, p.Barrel * p.Forend + 0.2f, 0.22f, brass);
        g.Disc(-0.92f, -0.8f, -1.6f, -0.35f, 0.55f, brass); // Gegenplatte links
    }

    // ---------------- Teile ----------------

    /// <summary>Länge der Läufe in Pixeln: kurz, normal, lang.</summary>
    private static readonly Dictionary<ushort, float> BarrelLengths = Lengths(
        (ItemIds.RoughBarrel0, 9, 12.5f, 16), (ItemIds.SmoothBarrel0, 12, 16, 19.5f), (ItemIds.RifledBarrel0, 11, 14.5f, 18), (ItemIds.PistolBarrel0, 5.4f, 7.8f, 10.5f),
        (ItemIds.FunnelBarrel0, 7.5f, 10, 13),
        (ItemIds.RevolverBarrel0, 4, 5.8f, 8.4f), (ItemIds.HeavyBarrel0, 5, 7.2f, 9.6f), (ItemIds.DoubleBarrel0, 9, 13, 16.5f), (ItemIds.LeverBarrel0, 10.5f, 13.5f, 17),
        (ItemIds.RifleBarrel0, 12, 15.5f, 19), (ItemIds.ShotgunBarrel0, 10, 13, 16.5f), (ItemIds.SteelPistolBarrel0, 4.4f, 5.8f, 7.8f), (ItemIds.AssaultBarrel0, 8.5f, 11, 14),
        (ItemIds.PrecisionBarrel0, 13, 16, 19.5f));

    private static Dictionary<ushort, float> Lengths(params (ushort First, float Short, float Normal, float Long)[] kinds)
    {
        var map = new Dictionary<ushort, float>();
        foreach (var k in kinds) (map[k.First], map[(ushort)(k.First + 1)], map[(ushort)(k.First + 2)]) = (k.Short, k.Normal, k.Long);
        return map;
    }

    /// <summary>
    /// Die Form jedes Teils, im Rahmen seines Platzes: Lauf und Schaft ab dem hinteren Ende des Laufs, die Mündung ab dessen vorderem Ende.
    /// </summary>
    private static readonly Dictionary<ushort, Action<GunPen, PartPose>> PartForms = Forms();

    private static Dictionary<ushort, Action<GunPen, PartPose>> Forms()
    {
        var map = new Dictionary<ushort, Action<GunPen, PartPose>>
        {
            [ItemIds.PoleStock] = PoleStockForm, [ItemIds.RifleStock] = RifleStockForm, [ItemIds.PistolStock] = PistolStockForm, [ItemIds.Bayonet] = BayonetForm,
        };
        for (int k = 0; k < 3; k++)
        {
            map[(ushort)(ItemIds.RoughBarrel0 + k)] = RoughBarrelForm;
            map[(ushort)(ItemIds.SmoothBarrel0 + k)] = SmoothBarrelForm;
            map[(ushort)(ItemIds.RifledBarrel0 + k)] = RifledBarrelForm;
            map[(ushort)(ItemIds.PistolBarrel0 + k)] = PistolBarrelForm;
            map[(ushort)(ItemIds.FunnelBarrel0 + k)] = FunnelBarrelForm;
        }
        LaterForms(map);
        return map;
    }

    /// <summary>Die dunkle Mündung.</summary>
    private static void Bore(GunPen g, float y, float r) => g.Round(y - 0.2f, y + 0.1f, r, Gt(WeaponBench.TileBore));

    private static void RoughBarrelForm(GunPen g, PartPose p)
    {
        int raw = Gt(WeaponBench.TileRaw);
        // das kurze Rohr ist das dickste
        float r = p.Barrel > 10 ? 0.84f : 1.0f;
        g.Round(0, p.Barrel, r, raw);
        g.Round(0, 1.7f, r + 0.2f, raw);
        g.Round(p.Barrel - 1.3f, p.Barrel - 0.1f, r + 0.2f, raw);
        if (p.Barrel > 10) g.Round(p.Barrel * 0.75f, p.Barrel * 0.75f + 0.5f, r + 0.12f, raw);
        g.B(0.1f, 0.6f, r + 0.1f, 0.5f, 1, r + 0.28f, Gt(WeaponBench.TileBore)); // Zündloch
        g.B(-0.14f, p.Barrel - 0.9f, r + 0.1f, 0.14f, p.Barrel - 0.5f, r + 0.5f, raw);
        Bore(g, p.Barrel, r * 0.62f);
    }

    private static void SmoothBarrelForm(GunPen g, PartPose p)
    {
        int iron = Gt(WeaponBench.TileBarrel);
        g.Round(0, p.Barrel, 0.72f, iron);
        g.Round(0, 3, 0.85f, iron);
        g.B(-0.3f, -2.2f, 0.3f, 0.3f, 0, 0.55f, iron); // Schwanzschraube
        g.B(-0.13f, p.Barrel - 1.2f, 0.65f, 0.13f, p.Barrel - 0.7f, 1.05f, Gt(WeaponBench.TileBright));
        Bore(g, p.Barrel, 0.45f);
    }

    private static void RifledBarrelForm(GunPen g, PartPose p)
    {
        int iron = Gt(WeaponBench.TileBarrel), brass = Gt(WeaponBench.TileBrass);
        g.Octagon(0, p.Barrel, 0.86f, iron);
        g.B(-0.32f, -2.2f, 0.4f, 0.32f, 0, 0.66f, iron);
        // Kimme mit Kerbe und ein Korn aus Messing
        g.B(-0.45f, 3.4f, 0.8f, 0.45f, 3.75f, 1.05f, iron);
        g.Both(0.14f, 3.4f, 1.0f, 0.45f, 3.7f, 1.38f, iron);
        g.B(-0.12f, p.Barrel - 1.3f, 0.8f, 0.12f, p.Barrel - 0.6f, 1.3f, brass);
        Bore(g, p.Barrel, 0.42f);
    }

    private static void PistolBarrelForm(GunPen g, PartPose p)
    {
        int iron = Gt(WeaponBench.TileBarrel);
        g.Round(0, p.Barrel, 0.62f, iron);
        g.Octagon(0, p.Barrel * 0.4f, 0.74f, iron);
        g.Round(p.Barrel * 0.4f, p.Barrel * 0.4f + 0.3f, 0.74f, Gt(WeaponBench.TileBrass));
        g.B(-0.26f, -1.8f, 0.25f, 0.26f, 0, 0.5f, iron);
        g.B(-0.11f, p.Barrel - 0.8f, 0.55f, 0.11f, p.Barrel - 0.4f, 0.9f, Gt(WeaponBench.TileBright));
        Bore(g, p.Barrel, 0.4f);
    }

    private static void FunnelBarrelForm(GunPen g, PartPose p)
    {
        int iron = Gt(WeaponBench.TileBarrel), brass = Gt(WeaponBench.TileBrass);
        float cone = p.Barrel - 3.8f;
        g.Round(0, cone, 0.88f, iron);
        g.Round(0, 2.4f, 1.0f, iron);
        g.B(-0.32f, -2.2f, 0.4f, 0.32f, 0, 0.66f, iron);
        float[] r = [1.0f, 1.08f, 1.2f, 1.36f, 1.56f, 1.8f, 2.08f]; // geschwungen: erst flach, zur Mündung hin weit auf
        for (int i = 0; i < r.Length; i++) g.Round(cone + i * 0.5f, cone + (i + 1) * 0.5f, r[i], brass);
        g.Round(cone - 0.5f, cone, 1.14f, brass);
        g.Round(p.Barrel - 0.3f, p.Barrel, 2.3f, brass);
        Bore(g, p.Barrel, 1.75f);
    }

    /// <summary>Stange mit einem Bett für das Rohr.</summary>
    private static void PoleStockForm(GunPen g, PartPose p)
    {
        int wood = p.Wood;
        g.Round(-14, -0.2f, 0.74f, wood);
        g.Round(-14.4f, -13.4f, 0.86f, wood);
        g.Round(-3.4f, 0, 0.92f, wood);
        g.B(-0.9f, -0.2f, -1.55f, 0.9f, 4.2f, -0.55f, wood);
        g.B(-0.7f, 4.2f, -1.45f, 0.7f, 4.8f, -0.75f, wood);
    }

    /// <summary>Schaft mit Kolben: Bett für den Lauf, Hals, geschwungener Kolben. Der Vorderschaft wächst mit dem Lauf.</summary>
    private static void RifleStockForm(GunPen g, PartPose p)
    {
        int wood = p.Wood;
        float end = p.Barrel * p.Forend, from = -0.1f;
        if (p.Style == GunStyle.Gripped)
        {
            WoodenButt(g, p);
            return;
        }
        if (p.Form is { Tips.Angle: not 0 }) // der Vorderschaft kippt mit den Läufen
        {
            from = 1.1f;
            Tipped(g, p);
        }
        if (end > 1)
        {
            g.B(-0.94f, from, -0.95f, 0.94f, end, 0.12f, wood);
            g.B(-0.62f, from, -1.25f, 0.62f, end - 0.2f, -0.6f, wood);
        }
        g.Tip = 0;
        // Schlosskasten
        g.B(-0.9f, -3.3f, -1.5f, 0.9f, 0, 0.3f, wood);
        g.B(-0.7f, -3.1f, -1.72f, 0.7f, 0.6f, -1.2f, wood);
        // Hals, nach hinten unten
        g.Turned(0, -4.5f, -0.88f, 1.3f, 3.4f, 1.35f, 11, 0, wood);
        g.Turned(0, -4.5f, -0.88f, 0.9f, 3.4f, 1.62f, 11, 0, wood);
        // Kolben: Rücken und schräge Unterseite
        g.B(-0.68f, -11, -2.15f, 0.68f, -6, -0.86f, wood);
        g.B(-0.5f, -11, -2, 0.5f, -6.3f, -0.68f, wood);
        g.Strip(-0.7f, 0.7f, -5.6f, -1.75f, -10.85f, -3.0f, 1.15f, wood);
        g.B(-0.7f, -11, -3.3f, 0.7f, -9.4f, -2, wood);
        g.B(-0.68f, -9.4f, -2.75f, 0.68f, -7.8f, -2, wood);
    }

    private static void PistolStockForm(GunPen g, PartPose p)
    {
        int wood = p.Wood;
        float end = p.Barrel * p.Forend;
        g.B(-0.74f, -0.1f, -0.85f, 0.74f, end, 0.05f, wood);
        g.B(-0.54f, -0.1f, -1.1f, 0.54f, end - 0.2f, -0.6f, wood);
        g.B(-0.78f, -2.7f, -1.3f, 0.78f, 0, 0.25f, wood);
        // Griff in drei Stücken nach unten gebogen
        g.Turned(0, -3, -1.05f, 1.36f, 2.2f, 1.6f, 38, 0, wood);
        g.Turned(0, -4.05f, -2.3f, 1.26f, 2.4f, 1.45f, 56, 0, wood);
        g.Turned(0, -4.85f, -3.6f, 1.3f, 2.0f, 1.45f, 62, 0, wood);
        g.B(-0.4f, -4.4f, -2.5f, 0.4f, -3.4f, -2.0f, wood); // Kern, hier liegt die Faust
    }

    /// <summary>
    /// Bajonett: Hülse um die Mündung, ein Arm, die dreikantige Klinge nach vorn. An der Waffe sitzt sie links neben dem Lauf: Unter dem Lauf
    /// verdeckte die Hülse sie vor den Augen dessen, der die Waffe trägt. Für sich gezeigt weist der Arm nach unten, so sieht man den Winkel im Fach.
    /// </summary>
    private static void BayonetForm(GunPen g, PartPose p)
    {
        int bright = Gt(WeaponBench.TileBright), blade = BlockRegistry.TileToolEdge0 + 4;
        bool mounted = p.Look != default;
        var (x, z) = mounted ? (-1.85f, -0.5f) : (0f, -1.72f); // Mitte der Klinge
        g.Round(-2.0f, -0.35f, 0.94f, bright);
        g.Round(-2.2f, -1.8f, 1.06f, bright);
        if (mounted) g.B(x, -0.9f, z - 0.24f, -0.8f, -0.4f, z + 0.24f, bright);
        else g.B(-0.24f, -0.9f, z, 0.24f, -0.4f, -0.8f, bright);
        g.B(x - 0.3f, -0.8f, z - 0.23f, x + 0.3f, 0.6f, z + 0.27f, bright);
        g.B(x - 0.34f, 0.5f, z - 0.12f, x + 0.34f, 5.4f, z + 0.12f, blade);
        g.B(x - 0.12f, 0.6f, z - 0.33f, x + 0.12f, 6.2f, z + 0.17f, blade);
        g.B(x - 0.22f, 5.4f, z - 0.1f, x + 0.22f, 6.8f, z + 0.1f, blade);
        g.B(x - 0.1f, 6.8f, z - 0.08f, x + 0.1f, 7.6f, z + 0.08f, blade);
    }

    // ---------------- Zusammensetzen ----------------

    private static float BarrelLength(GunBuild build) => BarrelLengths.GetValueOrDefault(build[PartSlot.Barrel].Item, 12);

    private static int PartWood(FittedPart part) => WeaponBench.WoodTile(GunWood.Of(part.Stack));

    /// <summary>Wo ein Teil an dieser Waffe sitzt (Pixel im Rahmen der Waffe).</summary>
    private static (float Y, float Z) SlotMount(GunForm form, GunBuild build, PartSlot slot)
    {
        var (y, z) = slot switch
        {
            PartSlot.Barrel or PartSlot.Stock => (0f, 0f),
            PartSlot.Muzzle => (BarrelLength(build), 0f),
            PartSlot.Sight => form.Sight,
            PartSlot.Magazine => form.Magazine,
            _ => form.ForendAt,
        };
        return (y + form.Breech, z + form.Axis);
    }

    /// <summary>Alle Quader einer Waffe und zu welchem Bauschritt sie gehören; <paramref name="without"/> lässt ein Teil weg.</summary>
    private static GunPen DrawGun(GunLook look, PartSlot? without = null)
    {
        var g = new GunPen();
        if (!GunForms.TryGetValue(look.Build.Gun, out var form)) return g;
        foreach (var slot in GunParts.Slots)
            if (slot != without) DrawPart(g, form, look, slot);
        (g.Y, g.Z) = (form.Breech, form.Axis);
        g.Step = 0;
        form.Body(g, PoseOf(form, look, PartSlot.Stock));
        return g;
    }

    /// <summary>Ein hölzernes Teil hat seine eigene Holzart, alles andere am Grundkörper die des Schafts.</summary>
    private static PartPose PoseOf(GunForm form, GunLook look, PartSlot slot)
    {
        var part = look.Build[slot];
        return new PartPose(PartWood(GunParts.Of(part.Item) is { Wooden: true } ? part : look.Build[PartSlot.Stock]), BarrelLength(look.Build), form.Forend, look, form);
    }

    private static void DrawPart(GunPen g, GunForm form, GunLook look, PartSlot slot)
    {
        var part = look.Build[slot];
        if (part.IsEmpty || !PartForms.TryGetValue(part.Item, out var draw)) return;
        (g.Y, g.Z) = SlotMount(form, look.Build, slot);
        g.Step = 0;
        var pose = PoseOf(form, look, slot);
        if (slot is PartSlot.Barrel or PartSlot.Muzzle or PartSlot.Forend) Tipped(g, pose);
        MoveWithAction(g, pose, slot);
        draw(g, pose);
        g.Tip = 0;
    }

    /// <summary>Die Quader einer Waffe, aufrecht (der Lauf nach +Y).</summary>
    public static IReadOnlyList<ModelBox> GunShape(GunLook look) => SeparateThin(DrawGun(look).Boxes);

    /// <summary>Ein Teil für sich, im Rahmen seines Platzes.</summary>
    private static List<ModelBox>? PartShape(ItemStack part)
    {
        if (!PartForms.TryGetValue(part.Id, out var draw)) return null;
        var g = new GunPen();
        draw(g, new PartPose(WeaponBench.WoodTile(GunWood.Of(part)), BarrelLengths.GetValueOrDefault(part.Id, part.Id == ItemIds.PistolStock ? 7.8f : 13), 0.7f, default, LooseForm(part.Id)));
        return g.Boxes;
    }

    /// <summary>Wo die Mündung ist (Pixel, aufrecht): dort blitzt und raucht es.</summary>
    public static (float X, float Y, float Z) MuzzleOf(GunBuild build) =>
        GunForms.TryGetValue(build.Gun, out var f) ? (0, f.Breech + BarrelLength(build) + MuzzleLength(build[PartSlot.Muzzle].Item), f.Axis) : (0, 10, 0);

    /// <summary>Wo das Zündpulver zischt; bei Waffen mit Patronen, wo die leeren Hülsen herausfliegen.</summary>
    public static (float X, float Y, float Z) PanOf(ushort gun) =>
        !GunForms.TryGetValue(gun, out var f) ? (0, 0, 0) : f.Port != default ? (f.Port.X, f.Port.Y + f.Breech, f.Port.Z + f.Axis) : (f.Pan.X, f.Pan.Y + f.Breech, f.Pan.Z + f.Axis);

    /// <summary>
    /// Wo die linke Hand stützt (am Griff unter dem Lauf, wenn einer daran ist) und wo die rechte am Abzug liegt. Mit <paramref name="open"/> (0 bis 1) gehen
    /// sie mit: am Unterhebel, am Kammerstängel, am Vorderschaft.
    /// </summary>
    public static ((float X, float Y, float Z) Left, (float X, float Y, float Z) Right) GunHands(GunBuild build, float open = 0)
    {
        if (!GunForms.TryGetValue(build.Gun, out var f)) return ((0, 0, 0), (0, ToolGrip, 0));
        var left = build[PartSlot.Forend].Item == ItemIds.Foregrip ? (X: 0f, Y: f.Breech + f.ForendAt.Y, Z: f.Axis + f.ForendAt.Z - 1.7f) : (X: 0f, Y: f.Breech + f.Support, Z: f.Axis - 1.5f);
        (float X, float Y, float Z) right = (0, ToolGrip, -0.4f);
        if (f.Style == GunStyle.Pistol && f.Port != default) right = f.MagazineLean > 0 ? (0, f.Breech - 4.6f, f.Axis - 3.2f) : (0, f.Breech - 5.1f, f.Axis - 4.1f); // mitten am Griff, sonst schaute er hinten aus der Faust
        switch (GunItems.Of(build.Gun)?.Action)
        {
            case GunAction.Pump:
                left.Y -= PumpWay * open;
                if (build[PartSlot.Forend].Item != ItemIds.Foregrip) left.Z -= 0.5f;
                break;
            case GunAction.Lever:
                var (y, z) = LeverAt(-4.9f, -2.9f, open);
                right = (0, right.Y + y + 4.9f, right.Z + z + 2.9f);
                break;
            case GunAction.Bolt:
                var knob = BoltKnob(open);
                float near = System.Math.Clamp(open * 5, 0, 1);
                float at = f.Breech + BoltAt(build.Gun);
                right = (knob.X * near, right.Y + (at + knob.Y - right.Y) * near, right.Z + (f.Axis + knob.Z - right.Z) * near);
                break;
        }
        return (left, right);
    }

    /// <summary>
    /// Wo einzelne Patronen hineinkommen, die Richtung, aus der die Hand sie bringt (Rahmen der Waffe), und um so viele Grad gekippt sie dabei liegen.
    /// </summary>
    public static ((float X, float Y, float Z) At, (float X, float Y, float Z) From, float Tip) FeedOf(ushort gun)
    {
        if (!GunForms.TryGetValue(gun, out var f)) return ((0, 0, 0), (0, 0, 1), 0);
        var at = f.Feed != default ? f.Feed : f.Port;
        return ((at.X, at.Y + f.Breech, at.Z + f.Axis), f.FeedFrom, f.Tips.Angle);
    }

    /// <summary>Wo das Magazin steckt, und der Weg, auf dem es herausrutscht, bis es frei ist.</summary>
    public static ((float X, float Y, float Z) At, (float X, float Y, float Z) Way) MagazineOf(ushort gun) =>
        GunForms.TryGetValue(gun, out var f) ? ((0, f.Magazine.Y + f.Breech, f.Magazine.Z + f.Axis), (0, f.MagazineWay.Y, f.MagazineWay.Z)) : default;

    /// <summary>Ein Magazin für sich, so schräg wie in dieser Waffe, sein oberes Ende im Ursprung: Beim Wechseln hält es die Hand.</summary>
    public static MeshData MagazineMesh(ushort gun, ushort magazine)
    {
        var g = new GunPen();
        if (GunForms.TryGetValue(gun, out var form) && PartForms.TryGetValue(magazine, out var draw)) draw(g, new PartPose(0, 0, 0, default, form));
        var m = new MeshData();
        Emit(m, SeparateThin(g.Boxes), 0, 0, 0, 1, 0);
        return m;
    }

    /// <summary>Höhe (Pixel im Rahmen der Waffe), in der das Auge beim Zielen liegt: über Kimme und Korn oder durch das Visier, das daran sitzt.</summary>
    public static float SightLine(GunBuild build)
    {
        if (!GunForms.TryGetValue(build.Gun, out var f)) return 0;
        ushort sight = build[PartSlot.Sight].Item;
        return f.Axis + (sight != 0 ? f.Sight.Z + SightHeight(sight) : f.Line != 0 ? f.Line : f.Sight.Z + 1.1f);
    }

    /// <summary>So weit hinter der Faust liegt das Auge beim Zielen (Pixel). Patronenwaffen haben ein Gehäuse, das sonst das halbe Bild füllte.</summary>
    public static float EyeDistance(Gun gun) => gun.Pistol ? 19.8f : gun.Case != 0 ? 16.6f : 12.8f;

    /// <summary>Höhe der Laufachse und der Ansatz des Laufs (Pixel), für die Lage über Kimme und Korn.</summary>
    public static (float Breech, float Axis) GunAxis(ushort gun) => GunForms.TryGetValue(gun, out var f) ? (f.Breech, f.Axis) : (0, 0);

    /// <summary>Mitte des Platzes an der Waffe, wohin im Umbaufenster die Linie zeigt.</summary>
    public static (float Y, float Z) SlotPoint(GunBuild build, PartSlot slot)
    {
        if (!GunForms.TryGetValue(build.Gun, out var form)) return (0, 0);
        var (y, z) = SlotMount(form, build, slot);
        return slot switch
        {
            PartSlot.Barrel => (y + BarrelLength(build) * 0.72f, z),
            PartSlot.Stock => build.Gun == ItemIds.HandCannon ? (y - 10, z) : GunItems.Of(build.Gun) is { Pistol: true } ? (y - 4.6f, z - 3.2f) : (y - 8.4f, z - 1.8f),
            PartSlot.Muzzle => (y - 0.2f, z),
            PartSlot.Magazine => (y, z - 1.5f),
            _ => (y, z),
        };
    }

    private static readonly Dictionary<GunLook, MeshData> GunCache = [];

    /// <summary>Netz einer Waffe, aufrecht oder (<paramref name="inHand"/>) gekippt wie jedes Werkzeug in der Hand (<see cref="ToolTurn"/>).</summary>
    public static MeshData GunMesh(GunLook look, bool inHand)
    {
        MeshData upright;
        lock (Lock)
        {
            if (!GunCache.TryGetValue(look, out upright!))
            {
                upright = new MeshData();
                Emit(upright, GunShape(look), 0, 0, 0, 1, 0);
                GunCache[look] = upright;
            }
        }
        if (!inHand) return upright;
        var m = new MeshData();
        Emit(m, [.. GunShape(look).Select(b => b.Spun(ToolTurn))], 0, 0, 0, 1, 0);
        return m;
    }

    /// <summary>
    /// Eine Waffe oder ein Teil (samt Holzart) für das Bild im Fach: von der Schlossseite gesehen, der Lauf schräg nach rechts oben, ein wenig zum Auge
    /// gekippt. X liegt im Bild nach rechts, Y nach oben, Z zum Auge. Null für alles andere.
    /// </summary>
    public static MeshData? GunIcon(ItemStack s, GunBook? book)
    {
        if (GunState.Has(s.Id)) return FromTheSide(GunMesh(GunLook.Of(s, book), inHand: false));
        if (PartShape(s) is not { } shape) return null;
        var m = new MeshData();
        Emit(m, SeparateThin(shape), 0, 0, 0, 1, 0);
        m = FromTheSide(m);
        if (GunParts.Of(s.Id) is { Slot: not PartSlot.Barrel }) Enlarge(m);
        return m;
    }

    /// <summary>So groß (in Blöcken) muss etwas sein, damit es sein Fach füllt (<see cref="BodyIcons"/>).</summary>
    private const float FullSlot = 0.6f;

    /// <summary>Kleines größer ins Bild: Visiere und Mündungsteile sähe man im Maßstab der Waffe kaum. Was länger ist, bleibt länger, nur weniger deutlich.</summary>
    private static void Enlarge(MeshData m)
    {
        float Span(int axis)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = axis; i < m.Positions.Count; i += 3) (low, high) = (MathF.Min(low, m.Positions[i]), MathF.Max(high, m.Positions[i]));
            return high - low;
        }
        float k = MathF.Sqrt(FullSlot / MathF.Max(Span(0), Span(1)));
        if (k <= 1) return;
        for (int i = 0; i < m.Positions.Count; i++) m.Positions[i] *= k;
    }

    private static MeshData FromTheSide(MeshData upright) => Turned(upright, (x, y, z) =>
    {
        const float tip = 0.33f; // erst um den Lauf kippen: Man sieht etwas von oben auf Schloss und Visier
        (x, z) = (x * MathF.Cos(tip) + z * MathF.Sin(tip), z * MathF.Cos(tip) - x * MathF.Sin(tip));
        const float rise = 0.7f;
        return (y * MathF.Cos(rise) - z * MathF.Sin(rise), y * MathF.Sin(rise) + z * MathF.Cos(rise), x);
    });

    private static MeshData Turned(MeshData from, Func<float, float, float, (float X, float Y, float Z)> turn)
    {
        var m = new MeshData();
        for (int i = 0; i < from.Positions.Count; i += 3)
        {
            var p = turn(from.Positions[i], from.Positions[i + 1], from.Positions[i + 2]);
            var n = turn(from.Normals[i], from.Normals[i + 1], from.Normals[i + 2]);
            m.Positions.AddRange([p.X, p.Y, p.Z]);
            m.Normals.AddRange([n.X, n.Y, n.Z]);
        }
        m.Uvs.AddRange(from.Uvs);
        m.Layers.AddRange(from.Layers);
        m.Indices.AddRange(from.Indices);
        return m;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(ushort Id, Dye Dye), MeshData> ClothCache = new();

    /// <summary>Netz eines Gegenstands mit allem, was man ihm ansieht: Bauart einer Waffe, Holzart eines Schafts oder Bogens. Alles andere wie <see cref="Item(ushort)"/>.</summary>
    public static MeshData Item(ItemStack s, GunBook? book)
    {
        if (HiveLooks.IdOf(s) is var hive && HiveLooks.Is(hive)) return Item(hive); // Imkerei
        if (PreserveMesh(s) is { } jar) return jar; // Einmachglas und Dose mit ihrem Inhalt (Content/Preserves)
        if (Content.TinCups.IsFull(s)) return TinCupMesh(s.Id);
        if (Content.Cookware.Of(s) is { } pot) return CookwareInHand(s, pot); // Topf aus Metall, leer oder mit Mahlzeit (Content/Variants)
        if (Clays.Carries(s.Id) && s.Hue != 0) // farbige Keramik (World/Clays.cs)
        {
            var hue = Clays.HueOf(s);
            return Hardening.Look(s) == 0 ? ToneCache.GetOrAdd((s.Id, hue), _ => Relayered(Item(s.Id), l => WareTiles.Clay(l, (int)hue))) : Relayered(Item(s with { Hue = 0 }, book), l => WareTiles.Clay(l, (int)hue));
        }
        if (HerdbookItem(s) is { } marked) return marked; // Ei, Fell und Trophäe einer Rasse (Content/Herdbook)
        if (KilnMesh(s) is { } glass) return glass; // Glasmacherpfeife und gefärbtes Glas (Content/Kiln)
        if (BottleMesh(s) is { } bottle) return bottle; // volle Flasche (Content/Pipeline)
        if (Content.Wardrobe.DyeOf(s) is { } dye) return ClothCache.GetOrAdd((s.Id, dye), _ => Relayered(Item(s.Id), l => Content.Wardrobe.Dyed(l, dye))); // gefärbtes Leinen
        if (GrowBags.IsLive(s.Id)) return GrowBagMesh(s); // Zuchtsack (Models.ShroomFarm.cs)
        if (GunState.Has(s.Id)) return GunMesh(GunLook.Of(s, book), inHand: true);
        if (Hardening.Look(s) is not 0 and var metal) return Item(s.Id, metal); // glühend oder gehärtet (Models.Quench.cs)
        if (WoodOf(s) is > 0 and var wood) return WoodenItem(s.Id, wood); // Bogenbau (Models.Bowyer.cs)
        if (!GunWood.Carries(s.Id) || GunWood.Of(s) == 0 || PartShape(s) is not { } shape) return Item(s.Id);
        var m = new MeshData();
        Emit(m, SeparateThin(LooseGunPart(s.Id, shape)), -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    }

    /// <summary>Ein loses Teil, in die Blockmitte gelegt: quer, damit man seine Länge sieht.</summary>
    private static List<ModelBox> LooseGunPart(ushort item, List<ModelBox> shape) =>
        GunFit([.. shape.Select(b => b.Spun(-48))], GunParts.Of(item)?.Slot == PartSlot.Barrel ? 15 * BarrelLengths.GetValueOrDefault(item, 12) / BarrelLengths[LongestLike(item)] : 13);

    /// <summary>Der lange Lauf derselben Art: An ihm misst sich, wie groß die kürzeren im Fach liegen.</summary>
    private static ushort LongestLike(ushort barrel) => (ushort)(barrel - (barrel - (barrel >= ItemIds.RevolverBarrel0 ? ItemIds.RevolverBarrel0 : ItemIds.RoughBarrel0)) % 3 + 2);

    /// <summary>Wie <see cref="MfFit"/>, aber ohne Quader zu verdicken: Sie drehen sich alle um denselben Punkt.</summary>
    private static List<ModelBox> GunFit(List<ModelBox> boxes, float longest)
    {
        var (x0, y0, z0, x1, y1, z1) = Bounds(boxes);
        float k = longest / (16 * MathF.Max(x1 - x0, MathF.Max(y1 - y0, z1 - z0)));
        float cx = 8 - (x0 + x1) * 8 * k, cy = 8 - (y0 + y1) * 8 * k, cz = 8 - (z0 + z1) * 8 * k;
        return [.. boxes.Select(b => b with
        {
            X0 = b.X0 * k + cx, X1 = b.X1 * k + cx, Y0 = b.Y0 * k + cy, Y1 = b.Y1 * k + cy, Z0 = b.Z0 * k + cz, Z1 = b.Z1 * k + cz,
            Ox = b.Ox * k + cx, Oy = b.Oy * k + cy, Oz = b.Oz * k + cz,
        })];
    }
}
