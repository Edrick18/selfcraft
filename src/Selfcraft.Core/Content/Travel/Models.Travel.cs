using Selfcraft.Core.Content;

namespace Selfcraft.Core.Meshing;

// Paket Travel: Korb, Brenner, Sandsack und Anker des Ballons, Schlittschuhe, Ski, Stöcke. Was am Ballon oder am Fuß sitzt, ist in Pixeln von seinem eigenen Ursprung aus
// gebaut: der Korb von der Mitte seines Bodens, Kufen und Ski von der Sohle aus, vorn ist −Z.
public static partial class Models
{
    private static int Tv(int k) => TravelPack.Tile(k);

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> TvItems = new();

    public static IReadOnlyList<ModelBox>? TravelItem(ushort id)
    {
        lock (TvItems)
        {
            if (TvItems.TryGetValue(id, out var known)) return known;
            List<ModelBox> l = [];
            float size = 15;
            switch (id)
            {
                case TravelIds.Basket: l.AddRange(BalloonBasket()); size = 14; break;
                case TravelIds.Burner: l.AddRange(BalloonBurner()); size = 13; break;
                case TravelIds.LinenEnvelope: TvRoll(l, TravelPack.Linen, TravelPack.Leather); break;
                case TravelIds.SilkEnvelope: TvRoll(l, TravelPack.Silk, TravelPack.Leather); break;
                case TravelIds.Sandbag: l.AddRange(BalloonBag()); size = 11; break;
                case TravelIds.Anchor: l.AddRange(BalloonAnchor()); SpCoil(l, 0, 0, 0.5f, 5, 4.6f, 0.95f, Tv(TravelPack.Rope), Tv(TravelPack.Rope)); size = 14; break;
                case TravelIds.BoneSkates or TravelIds.IronSkates:
                    for (int s = -1; s <= 1; s += 2) l.AddRange(Skate(id == TravelIds.IronSkates, loose: true).Select(b => SpMove(b, s * 2.6f, 0, s * 0.9f)));
                    size = 13;
                    break;
                case TravelIds.WoodSkis or TravelIds.WoodSkisSkins or TravelIds.SteelSkis or TravelIds.SteelSkisSkins:
                    for (int s = -1; s <= 1; s += 2) l.AddRange(Ski(TravelIds.IsSteel(id), TravelIds.HasSkins(id), upright: true).Select(b => SpMove(TravelIds.HasSkins(id) && s > 0 ? b with { Z0 = -b.Z1, Z1 = -b.Z0, RotX = -b.RotX, Oz = -b.Oz } : b, s * 1.9f, 0, 0))); // mit Fellen zeigt einer die Unterseite
                    size = 16;
                    break;
                case TravelIds.Poles:
                    for (int s = -1; s <= 1; s += 2) l.AddRange(SkiPole().Select(b => SpMove(b, s * 2.1f, 0, 0)));
                    size = 16;
                    break;
                case TravelIds.Skins:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        SteamRound(l, 0, s * 3.2f - 2.3f, s * 3.2f + 2.3f, 3, 0, 2.9f, Tv(TravelPack.Fell));
                        SteamRound(l, 0, s * 3.2f - 0.5f, s * 3.2f + 0.5f, 3, 0, 3.1f, Tv(TravelPack.Leather));
                        l.Add(new(s * 3.2f - 1.9f, 0.1f, 1, s * 3.2f + 1.9f, 0.8f, 6.4f, Tv(TravelPack.Fell)));
                    }
                    size = 12;
                    break;
                default: return null;
            }
            return TvItems[id] = Separate(MfFit(l, size));
        }
    }

    // ---------------- Ballon ----------------

    /// <summary>Halbe Breite des Korbs, Höhe seines Rands und des Brennerrahmens, in Pixeln.</summary>
    private const float KorbHalf = 12, KorbRim = 17, KorbFrame = 36;

    /// <summary>Der leere Korb: Weidengeflecht mit runden Ecken, lederbezogener Rand, Bretterboden auf Kufen, ein Tritt auf jeder Längsseite.</summary>
    public static List<ModelBox> BalloonBasket()
    {
        int wicker = Tv(TravelPack.Wicker), rim = Tv(TravelPack.Rim), ash = Tv(TravelPack.Ash), leather = Tv(TravelPack.Leather), dark = Tv(TravelPack.Shade);
        const float h = KorbHalf, corner = 2.6f, flat = h - corner;
        List<ModelBox> l = [];
        foreach (float x in (float[])[-7, 0, 7]) l.Add(new(x - 1, 0, -h - 0.6f, x + 1, 1.1f, h + 0.6f, ash, Grain: 2)); // Kufen
        for (int i = 0; i < 6; i++) l.Add(new(-h + 0.5f, 1.1f, -11.4f + i * 3.83f, h - 0.5f, 1.9f, -11.4f + i * 3.83f + 3.6f, ash, Grain: 0)); // Bretter
        l.Add(new(-h + 0.6f, 1.12f, -11.3f, h - 0.6f, 1.6f, 11.3f, dark)); // darunter Dunkles, sonst schiene das Land durch die Fugen
        // Geflecht in Lagen: jede zweite steht ein wenig vor, so wirft es Schatten
        for (int k = 0; k < 7; k++)
        {
            float y0 = 1.2f + k * 2.18f, y1 = y0 + 2.18f, o = k % 2 * 0.28f;
            for (int s = -1; s <= 1; s += 2)
            {
                l.Add(new(-flat, y0, s > 0 ? h - 1.1f : -h - o, flat, y1, s > 0 ? h + o : -h + 1.1f, wicker, Dv: k * 0.13f));
                l.Add(new(s > 0 ? h - 1.1f : -h - o, y0, -flat, s > 0 ? h + o : -h + 1.1f, y1, flat, wicker, Dv: k * 0.13f));
                for (int t = -1; t <= 1; t += 2) SteamRound(l, 1, y0, y1, s * flat, t * flat, corner + o, wicker);
            }
        }
        // Staken im Geflecht
        for (int i = -2; i <= 2; i++)
            for (int s = -1; s <= 1; s += 2)
            {
                float a = i * 3.8f;
                l.Add(new(a - 0.35f, 1.2f, s * (h + 0.22f) - 0.3f, a + 0.35f, 16.4f, s * (h + 0.22f) + 0.3f, rim));
                l.Add(new(s * (h + 0.22f) - 0.3f, 1.2f, a - 0.35f, s * (h + 0.22f) + 0.3f, 16.4f, a + 0.35f, rim));
            }
        // Rand: ein dicker, mit Leder umnähter Wulst, in Abständen gebunden
        for (int s = -1; s <= 1; s += 2)
        {
            SteamRound(l, 0, -flat, flat, KorbRim, s * (h - 0.5f), 1.25f, leather);
            SteamRound(l, 2, -flat, flat, s * (h - 0.5f), KorbRim, 1.25f, leather);
            for (int t = -1; t <= 1; t += 2) SteamRound(l, 1, KorbRim - 1.2f, KorbRim + 1.2f, s * (flat + 0.3f), t * (flat + 0.3f), 2.5f, leather);
            foreach (float a in (float[])[-7.4f, -2.5f, 2.5f, 7.4f])
            {
                SteamRound(l, 0, a - 0.45f, a + 0.45f, KorbRim, s * (h - 0.5f), 1.45f, rim);
                SteamRound(l, 2, a - 0.45f, a + 0.45f, s * (h - 0.5f), KorbRim, 1.45f, rim);
            }
            // Tritt: ein Loch im Geflecht, mit Leder eingefasst
            l.Add(new(-2.2f, 5.4f, s * (h + 0.25f) - 0.3f, 2.2f, 8.6f, s * (h + 0.25f) + 0.3f, dark));
            l.Add(new(-2.9f, 8.5f, s * (h + 0.35f) - 0.4f, 2.9f, 9.2f, s * (h + 0.35f) + 0.4f, leather));
            l.Add(new(-2.9f, 4.8f, s * (h + 0.35f) - 0.4f, 2.9f, 5.5f, s * (h + 0.35f) + 0.4f, leather));
            foreach (float x in (float[])[-2.9f, 2.2f]) l.Add(new(x, 5.4f, s * (h + 0.35f) - 0.4f, x + 0.7f, 8.6f, s * (h + 0.35f) + 0.4f, leather));
            // Griffe aus Seil
            SpGrip(l, s, -7.6f);
            SpGrip(l, s, 7.6f);
        }
        return l;

        void SpGrip(List<ModelBox> to, int s, float x)
        {
            int rope = Tv(TravelPack.Rope);
            float z = s * (h + 0.9f);
            to.Add(SpRod(x - 1.5f, 13.6f, z, x - 0.8f, 11.8f, z + s * 0.3f, 0.6f, rope));
            to.Add(SpRod(x - 0.8f, 11.8f, z + s * 0.3f, x + 0.8f, 11.8f, z + s * 0.3f, 0.6f, rope));
            to.Add(SpRod(x + 0.8f, 11.8f, z + s * 0.3f, x + 1.5f, 13.6f, z, 0.6f, rope));
        }
    }

    /// <summary>Die vier Stangen vom Korb zum Brennerrahmen, unten mit Leder umwickelt, und der Rahmen selbst; gezeichnet, sobald der Brenner sitzt.</summary>
    public static List<ModelBox> BalloonFrame()
    {
        int ash = Tv(TravelPack.Ash), leather = Tv(TravelPack.Leather), iron = Tv(TravelPack.Iron);
        List<ModelBox> l = [];
        for (int s = -1; s <= 1; s += 2)
            for (int t = -1; t <= 1; t += 2)
            {
                float x0 = s * 10.6f, z0 = t * 10.6f, x1 = s * 7.4f, z1 = t * 7.4f;
                l.Add(SpRod(x0, KorbRim, z0, x1, KorbFrame, z1, 1.25f, ash));
                l.Add(SpRod(x0, KorbRim - 0.2f, z0, x0 + (x1 - x0) * 0.24f, KorbRim + (KorbFrame - KorbRim) * 0.24f, z0 + (z1 - z0) * 0.24f, 1.65f, leather));
                l.Add(new(x1 - 1, KorbFrame - 0.6f, z1 - 1, x1 + 1, KorbFrame + 1.2f, z1 + 1, iron));
            }
        for (int s = -1; s <= 1; s += 2)
        {
            l.Add(new(-7.4f, KorbFrame - 0.1f, s * 7.4f - 0.5f, 7.4f, KorbFrame + 0.9f, s * 7.4f + 0.5f, iron));
            l.Add(new(s * 7.4f - 0.5f, KorbFrame - 0.1f, -7.4f, s * 7.4f + 0.5f, KorbFrame + 0.9f, 7.4f, iron));
        }
        l.Add(new(-7.4f, KorbFrame, -0.45f, 7.4f, KorbFrame + 0.8f, 0.45f, iron)); // der Träger für die Feuerschale
        return l;
    }

    /// <summary>Feuerschale mit Rost und Glut, darunter der Blasebalg mit dem Zuggriff. Der Ursprung liegt in der Mitte des Rahmens.</summary>
    public static List<ModelBox> BalloonBurner()
    {
        int iron = Tv(TravelPack.Iron), leather = Tv(TravelPack.Leather), ash = Tv(TravelPack.Ash), ember = Tv(TravelPack.Ember), rope = Tv(TravelPack.Rope);
        List<ModelBox> l = [];
        SteamRound(l, 1, 0.6f, 1.5f, 0, 0, 2.6f, iron);
        SteamRound(l, 1, 1.5f, 2.8f, 0, 0, 3.6f, iron);
        SteamRound(l, 1, 2.8f, 4.2f, 0, 0, 4.3f, iron);
        SteamRound(l, 1, 4, 4.5f, 0, 0, 3.7f, ember);
        for (int k = 0; k < 8; k++) l.Add(new(-0.35f, 4.1f, 3.8f, 0.35f, 6.6f, 4.5f, iron, RotY: k * 45)); // Kranz, der die Kohlen hält
        foreach (float y in (float[])[4.9f, 6.3f])
            for (int k = 0; k < 8; k++) l.Add(new(-1.8f, y, 3.9f, 1.8f, y + 0.5f, 4.4f, iron, RotY: k * 45));
        foreach (var (x, z, t) in ((float, float, float)[])[(-1.6f, 0.8f, 20), (1.3f, -1.4f, 65), (0.9f, 1.6f, 130), (-0.8f, -1.9f, 95)]) l.Add(new(x - 1, 4.3f, z - 0.8f, x + 1, 5.5f, z + 0.8f, Tv(TravelPack.Shade), RotY: t, Ox: x, Oz: z));
        // Blasebalg: zwei Bretter, dazwischen gefaltetes Leder, die Düse in der Schale
        l.Add(new(-2.2f, -0.6f, -2.6f, 2.2f, 0.1f, 3, ash));
        for (int k = 0; k < 4; k++) l.Add(new(-2 + k % 2 * 0.35f, -1.3f - k * 0.7f, -2.4f + k * 0.3f, 2 - k % 2 * 0.35f, -0.6f - k * 0.7f, 2.8f - k * 0.12f, leather));
        l.Add(new(-2.2f, -4.1f, -1.6f, 2.2f, -3.4f, 2.7f, ash));
        l.Add(new(-0.6f, -0.2f, -0.6f, 0.6f, 0.9f, 0.6f, iron));
        l.Add(SpRod(0, -4.1f, 1.8f, 0, -7.4f, 1.8f, 0.45f, rope)); // Zug mit Holzgriff
        l.Add(new(-1.7f, -8.1f, 1.35f, 1.7f, -7.2f, 2.25f, ash, Grain: 0));
        return l;
    }

    /// <summary>Ein Sandsack an seinem Haken; der Ursprung ist der Haken am Rand.</summary>
    public static List<ModelBox> BalloonBag()
    {
        int jute = Tv(TravelPack.Jute), rope = Tv(TravelPack.Rope);
        List<ModelBox> l = [];
        SteamRound(l, 1, -7.6f, -6.9f, 0, 0, 1.5f, jute);
        SteamRound(l, 1, -6.9f, -4, 0, 0, 2.05f, jute);
        SteamRound(l, 1, -4, -2.9f, 0, 0, 1.7f, jute);
        SteamRound(l, 1, -2.9f, -2.3f, 0, 0, 0.9f, rope);
        SteamRound(l, 1, -2.3f, -1.5f, 0, 0, 1.3f, jute);
        l.Add(SpRod(-0.7f, -2.4f, 0, 0, 0.2f, 0, 0.35f, rope));
        l.Add(SpRod(0.7f, -2.4f, 0, 0, 0.2f, 0, 0.35f, rope));
        return l;
    }

    /// <summary>Der Draggen: ein Schaft mit Ring und vier Zinken. Der Ursprung ist der Ring, der Anker hängt darunter.</summary>
    public static List<ModelBox> BalloonAnchor()
    {
        int iron = Tv(TravelPack.Iron);
        List<ModelBox> l = [];
        for (int k = 0; k < 2; k++) l.Add(new(-0.9f, -1.5f, -0.25f, 0.9f, 0.2f, 0.25f, iron, RotY: k * 90));
        SteamRound(l, 1, -9, -1.2f, 0, 0, 0.6f, iron);
        SteamRound(l, 1, -3.4f, -2.7f, 0, 0, 0.95f, iron);
        for (int k = 0; k < 4; k++)
        {
            l.Add(new(-0.45f, -9.3f, 0, 0.45f, -8.4f, 2.7f, iron, RotY: k * 90));
            l.Add(new(-0.4f, -9, 2.3f, 0.4f, -6.6f, 3.1f, iron, RotY: k * 90));
            l.Add(new(-0.75f, -6.8f, 2.1f, 0.75f, -5.4f, 2.8f, iron, RotY: k * 90));
        }
        return l;
    }

    /// <summary>Die zusammengerollte Hülle, zweimal verschnürt, mit dem Seilring für den Mund.</summary>
    private static void TvRoll(List<ModelBox> l, int cloth, int strap)
    {
        SteamRound(l, 0, -7.5f, 7.5f, 4, 0, 3.9f, Tv(cloth));
        SteamRound(l, 0, -8, 8, 4, 0, 2.5f, Tv(cloth));
        SteamRound(l, 0, -8.3f, 8.3f, 4, 0, 1.1f, Tv(TravelPack.Shade));
        l.Add(new(-7.3f, 2.1f, 3.1f, 7.3f, 6.4f, 4.2f, Tv(cloth))); // die letzte Lage
        foreach (float x in (float[])[-4.4f, 4.4f])
        {
            SteamRound(l, 0, x - 0.7f, x + 0.7f, 4, 0, 4.3f, Tv(strap));
            l.Add(new(x - 1, 7.7f, -0.9f, x + 1, 8.6f, 0.9f, Tv(TravelPack.Iron)));
        }
        SpCoil(l, 0, 0, 8, 2, 2.6f, 0.7f, Tv(TravelPack.Rope), Tv(TravelPack.Rope));
    }

    // ---------------- Schlittschuhe ----------------

    /// <summary>Unter dem Schuh: die Standfläche liegt bei 0, die Kufe darunter bis −<see cref="SkateHigh"/>.</summary>
    public const float SkateHigh = 2.3f;

    public static List<ModelBox> Skate(bool iron, bool loose = false)
    {
        int ash = Tv(TravelPack.Ash), leather = Tv(TravelPack.Leather), steel = Tv(TravelPack.Steel), forged = Tv(TravelPack.Iron), bone = Tv(TravelPack.Bone);
        List<ModelBox> l = [];
        if (iron)
        {
            l.Add(new(-1.5f, -0.7f, -3.9f, 1.5f, 0, 2.5f, ash, Grain: 2)); // Fußbrett
            l.Add(new(-1.1f, -0.9f, -4.5f, 1.1f, -0.1f, -3.9f, ash, Grain: 2));
            foreach (float at in (float[])[-3, 1.4f]) l.Add(new(-0.55f, -1.4f, at - 0.45f, 0.55f, -0.7f, at + 0.45f, forged));
            l.Add(new(-0.22f, -SkateHigh, -4.6f, 0.22f, -1.3f, 2.9f, steel));
            float y = -SkateHigh, z = -4.6f; // die aufgebogene Spitze: vier Stücke, jedes steiler und schmaler
            for (int k = 0; k < 4; k++)
            {
                float a = 14 + k * 25, len = 1.05f - k * 0.1f;
                l.Add(new(-0.22f, y, z - len, 0.22f, y + 0.95f - k * 0.16f, z + 0.12f, steel, RotX: a, Oy: y, Oz: z));
                y += MathF.Sin(a * MathF.PI / 180) * len;
                z -= MathF.Cos(a * MathF.PI / 180) * len;
            }
        }
        else
        {
            SteamRound(l, 2, -4.6f, 2.8f, 0, -1.35f, 0.95f, bone);
            SteamRound(l, 2, -5.3f, -4.4f, 0, -1.05f, 1.15f, bone); // die Gelenkköpfe
            SteamRound(l, 2, 2.4f, 3.3f, 0, -1.1f, 1.2f, bone);
            l.Add(new(-1, -0.6f, -4, 1, 0, 2.3f, bone)); // oben flach geschabt
            l.Add(new(-0.7f, -SkateHigh, -4.2f, 0.7f, -2, 2.2f, bone));
        }
        foreach (float z in (float[])[-2.9f, 1.2f]) // Riemen unter der Sohle hindurch und über den Schuh
        {
            l.Add(new(-1.9f, -0.62f, z - 0.45f, 1.9f, -0.12f, z + 0.45f, leather));
            for (int s = -1; s <= 1; s += 2) l.Add(new(s * 1.75f - 0.2f, -0.6f, z - 0.45f, s * 1.75f + 0.2f, 1.5f, z + 0.45f, leather));
            if (loose) // ohne Schuh: der Riemen liegt zugeschnallt darüber
            {
                l.Add(new(-1.95f, 1.4f, z - 0.45f, 1.95f, 1.8f, z + 0.45f, leather));
                l.Add(new(-0.5f, 1.7f, z - 0.55f, 0.5f, 2, z + 0.55f, forged));
            }
        }
        return l;
    }

    // ---------------- Ski ----------------

    /// <summary>Dicke des Skis unter der Sohle in Pixeln und wie weit er nach vorn und hinten reicht.</summary>
    public const float SkiHigh = 1.05f, SkiFore = 17.5f, SkiBack = 12.5f;

    /// <summary>Ein Ski; die Sohle steht bei 0 darauf. <paramref name="upright"/>: aufgestellt, die Spitze oben.</summary>
    public static List<ModelBox> Ski(bool steel, bool skins, bool upright = false)
    {
        int ash = Tv(steel ? TravelPack.Lacquer : TravelPack.Ash), edge = Tv(TravelPack.Steel), leather = Tv(TravelPack.Leather), iron = Tv(TravelPack.Iron), fell = Tv(TravelPack.Fell);
        List<ModelBox> flat = [];
        const float top = -0.05f, low = -SkiHigh;
        // Taille unter dem Schuh, zu den Enden breiter und dünner
        foreach (var (z0, z1, half, thick) in ((float, float, float, float)[])[(8, SkiBack, 1.5f, 0.55f), (3, 8, 1.38f, 0.8f), (-5, 3, 1.28f, 1), (-9.5f, -5, 1.38f, 0.8f), (-12.6f, -9.5f, 1.55f, 0.6f)])
        {
            flat.Add(new(-half, low, z0, half, low + thick, z1, ash, Grain: 2));
            if (steel) for (int s = -1; s <= 1; s += 2) flat.Add(new(s * half - 0.16f, low - 0.08f, z0, s * half + 0.16f, low + 0.3f, z1, edge));
            if (skins) flat.Add(new(-half + 0.12f, low - 0.32f, z0, half - 0.12f, low + 0.05f, z1, fell));
        }
        if (skins) foreach (float at in (float[])[-10.6f, 10.8f]) // Haken und Laschen, die das Fell halten
        {
            flat.Add(new(-1.8f, low - 0.36f, at - 0.55f, 1.8f, low + 0.95f, at + 0.55f, leather));
            flat.Add(new(-0.45f, low + 0.9f, at - 0.35f, 0.45f, low + 1.15f, at + 0.35f, iron));
        }
        // die Schaufel: drei Stücke, jedes steiler und schmaler
        float y = low, z = -12.6f, half2 = 1.5f;
        foreach (float a in (float[])[11, 24, 38])
        {
            const float len = 1.95f;
            flat.Add(new(-half2, y, z - len, half2, y + 0.5f, z + 0.1f, ash, RotX: a, Ox: 0, Oy: y, Oz: z, Grain: 2));
            if (skins && a < 20) flat.Add(new(-half2 + 0.12f, y - 0.3f, z - len, half2 - 0.12f, y + 0.05f, z + 0.1f, fell, RotX: a, Oy: y, Oz: z));
            y += MathF.Sin(a * MathF.PI / 180) * len;
            z -= MathF.Cos(a * MathF.PI / 180) * len;
            half2 *= 0.8f;
        }
        flat.Add(new(-0.35f, y - 0.1f, z - 0.5f, 0.35f, y + 0.6f, z + 0.5f, skins ? leather : ash, RotX: 44, Oy: y, Oz: z));
        // Bindung: Trittplatte, Backen, Zehenriemen und Fersenzug
        flat.Add(new(-1.1f, top - 0.05f, -4, 1.1f, top + 0.2f, 2.6f, leather));
        for (int s = -1; s <= 1; s += 2)
        {
            flat.Add(new(s * 1.55f - 0.18f, top - 0.2f, -3.6f, s * 1.55f + 0.18f, 1.3f, -1.9f, iron));
            flat.Add(new(s * 1.7f - 0.14f, 0.5f, -2, s * 1.7f + 0.14f, 1, 2.6f, leather));
        }
        flat.Add(new(-1.7f, 1.2f, -3.3f, 1.7f, 1.55f, -2.2f, leather));
        flat.Add(new(-1.7f, 0.5f, 2.4f, 1.7f, 1, 2.8f, leather));
        if (steel) foreach (float at in (float[])[-8, 5.5f]) flat.Add(new(-1.34f, low + 0.2f, at - 0.25f, 1.34f, low + 0.87f, at + 0.25f, Tv(TravelPack.Linen))); // zwei helle Zierstreifen im Lack
        return !upright ? flat : [.. flat.Select(b => b with { Y0 = -b.Z1, Y1 = -b.Z0, Z0 = b.Y0, Z1 = b.Y1, Oy = -b.Oz, Oz = b.Oy, Grain = b.Grain == 2 ? 1 : b.Grain })];
    }

    /// <summary>Ein Skistock, der Griff bei 0, die Spitze unten.</summary>
    public static List<ModelBox> SkiPole()
    {
        int ash = Tv(TravelPack.Ash), leather = Tv(TravelPack.Leather), iron = Tv(TravelPack.Iron), rim = Tv(TravelPack.Rim);
        List<ModelBox> l = [];
        SteamRound(l, 1, -17, 0.5f, 0, 0, 0.36f, ash);
        SteamRound(l, 1, -2.2f, 0.9f, 0, 0, 0.55f, leather);
        SteamRound(l, 1, 0.9f, 1.3f, 0, 0, 0.66f, leather);
        SteamRound(l, 1, -18.4f, -17, 0, 0, 0.28f, iron);
        for (int k = 0; k < 8; k++) l.Add(new(-0.8f, -16.1f, 1.55f, 0.8f, -15.6f, 1.95f, rim, RotY: k * 45)); // Teller aus gebogener Weide
        for (int k = 0; k < 2; k++) l.Add(new(-1.7f, -16, -0.16f, 1.7f, -15.7f, 0.16f, leather, RotY: k * 90 + 20));
        SteamRound(l, 1, -2.5f, -2.1f, 0, 0, 0.68f, leather); // Wulst unter der Hand
        return l;
    }
}
