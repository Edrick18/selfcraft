using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Fackelhalter (siehe <see cref="TorchHolders"/>), je Metall eine eigene Form: Kupfer ein schlichtes gebogenes Band auf kleinem Wandblech,
/// Zinn eine breite genietete Spiegelplatte mit flacher Schale, Bronze ein gerollter Arm mit Kelch, Eisen ein vierkantig geschmiedeter
/// Winkel mit Dorn, Stahl ein schmaler Doppelring, der alte verrostet, verbogen und zerbrochen. Gebaut mit der Wand im Norden (z = 0),
/// gedreht mit <see cref="TurnHolder"/>; die Flamme zeichnet das Spiel bewegt darüber (<see cref="HolderFlames"/>).
/// </summary>
public static partial class Models
{
    /// <summary>
    /// Wie die Fackel im Halter steht: ihr Fuß auf der Achse bei (<see cref="Y"/>, <see cref="Z"/>) Pixeln, um <see cref="Tilt"/> Grad von
    /// der Wand weg geneigt. Alles, was die Fackel umschließt, wird in ihrem Rahmen gebaut (Höhe h am Stab, Abstand w von der Achse nach vorn).
    /// </summary>
    private readonly record struct HolderPose(float Y, float Z, float Tilt)
    {
        private float Cos => System.MathF.Cos(Tilt * System.MathF.PI / 180);
        private float Sin => System.MathF.Sin(Tilt * System.MathF.PI / 180);

        /// <summary>Der Punkt der Achse in der Höhe <paramref name="h"/> am Stab (Pixel im Block).</summary>
        public (float Y, float Z) At(float h) => (Y + h * Cos, Z + h * Sin);

        /// <summary>
        /// Ein Quader im Rahmen der Fackel. Er liegt ungedreht bei z = 8 (damit die Fackelkacheln ihre Spalten 7–8 treffen) und wird um einen
        /// Drehpunkt geneigt, der ihn zugleich an seinen Platz bringt.
        /// </summary>
        public void Box(List<ModelBox> list, float x0, float h0, float w0, float x1, float h1, float w1, int tile, int top = -1)
        {
            if (Tilt == 0)
            {
                list.Add(new ModelBox(x0, Y + h0, Z + w0, x1, Y + h1, Z + w1, tile, TopTile: top));
                return;
            }
            float c = Cos, s = Sin;
            // gesucht: Drehpunkt P mit R((0, 8) − P) + P = (Y, Z), also (1 − R) P = (Y, Z) − R (0, 8)
            float u = Y + 8 * s, v = Z - 8 * c, det = 2 - 2 * c;
            float py = ((1 - c) * u - s * v) / det, pz = (s * u + (1 - c) * v) / det;
            list.Add(new ModelBox(x0, h0, 8 + w0, x1, h1, 8 + w1, tile, RotX: Tilt, Ox: 8, Oy: py, Oz: pz, TopTile: top));
        }
    }

    private static HolderPose PoseOf(HolderKind kind) => kind.Metal switch
    {
        Items.Metal.Copper => new(3.6f, 2.2f, 18),
        Items.Metal.Tin => new(4.1f, 2.4f, 17),
        Items.Metal.Bronze => new(4.1f, 2.8f, 16),
        Items.Metal.Iron => new(3.8f, 2.6f, 17),
        Items.Metal.Steel => new(3.6f, 2.1f, 17),
        Items.Metal.Brass => new(4f, 2.5f, 16),
        _ => new(3.4f, 2.3f, 21), // der alte: der Ring hängt schief, die Fackel lehnt weiter
    };

    /// <summary>
    /// Ein Band um die Fackel zwischen den Höhen <paramref name="h0"/> und <paramref name="h1"/>: vier Seiten mit <paramref name="gap"/>
    /// Abstand von der Achse, <paramref name="t"/> dick, die Ecken gerundet.
    /// </summary>
    private static void Ring(List<ModelBox> list, HolderPose pose, float h0, float h1, float gap, float t, int tile)
    {
        float l = 8 - gap, r = 8 + gap;
        pose.Box(list, l, h0, gap, r, h1, gap + t, tile);
        pose.Box(list, l, h0, -gap - t, r, h1, -gap, tile);
        pose.Box(list, l - t, h0, -gap, l, h1, gap, tile);
        pose.Box(list, r, h0, -gap, r + t, h1, gap, tile);
        foreach (var (x0, x1) in new[] { (l - t * 0.65f, 7f), (9f, r + t * 0.65f) })
        {
            pose.Box(list, x0, h0 + 0.08f, 1, x1, h1 - 0.08f, gap + t * 0.65f, tile);
            pose.Box(list, x0, h0 + 0.08f, -gap - t * 0.65f, x1, h1 - 0.08f, -1, tile);
        }
    }

    /// <summary>
    /// Ein gebogener Stab in der Ebene Wand–Raum: Stücke entlang der Punkte (z, y), zwischen x0 und x1, <paramref name="thick"/> dick.
    /// Jedes zweite Stück ist einen Hauch schmaler, damit an den Knicken keine Flächen aufeinanderliegen.
    /// </summary>
    private static void Curl(List<ModelBox> list, float x0, float x1, float thick, int tile, params (float Z, float Y)[] points)
    {
        for (int i = 0; i + 1 < points.Length; i++)
        {
            var (za, ya) = points[i];
            var (zb, yb) = points[i + 1];
            float dz = zb - za, dy = yb - ya, half = System.MathF.Sqrt(dz * dz + dy * dy) / 2 + thick * 0.3f;
            float cy = (ya + yb) / 2, cz = (za + zb) / 2, inset = i % 2 * 0.09f;
            list.Add(new ModelBox(x0 + inset, cy - thick / 2, cz - half, x1 - inset, cy + thick / 2, cz + half, tile,
                RotX: System.MathF.Atan2(-dy, dz) * 180 / System.MathF.PI, Ox: 8, Oy: cy, Oz: cz));
        }
    }

    /// <summary>Kupfer: ein kleines Wandblech, darauf genietet das Ende eines Bands, das als Ring um die Fackel gebogen ist.</summary>
    private static void CopperHolder(List<ModelBox> list, HolderPose pose, int copper)
    {
        Slab(list, 5.9f, 6, 0, 10.1f, 9.8f, 0.55f, copper);
        Slab(list, 6.5f, 9.8f, 0, 9.5f, 10.5f, 0.55f, copper);
        Slab(list, 6.5f, 5.3f, 0, 9.5f, 6, 0.55f, copper);
        Slab(list, 7.55f, 9, 0.55f, 8.45f, 9.9f, 0.95f, copper); // zwei Kupfernägel
        Slab(list, 7.55f, 5.7f, 0.55f, 8.45f, 6.5f, 0.95f, copper);
        Slab(list, 6.4f, 7.05f, 0.55f, 9.6f, 7.85f, 0.95f, copper); // Lasche des Bands, mit zwei Nieten
        Slab(list, 6.65f, 7.2f, 0.95f, 7.15f, 7.7f, 1.2f, copper);
        Slab(list, 8.85f, 7.2f, 0.95f, 9.35f, 7.7f, 1.2f, copper);
        Slab(list, 7.35f, 7.1f, 0.95f, 8.65f, 7.75f, 2.2f, copper); // Hals zum Ring
        Ring(list, pose, 3.3f, 4.7f, 1.05f, 0.45f, copper);
    }

    /// <summary>Zinn: breite, genietete Platte mit gewölbtem Spiegel, darunter eine flache Schale mit ausgestelltem Rand.</summary>
    private static void TinHolder(List<ModelBox> list, int tin)
    {
        Slab(list, 5, 4.6f, 0, 11, 11.4f, 0.5f, tin);        // Rückplatte, oben und unten abgestuft
        Slab(list, 5.8f, 11.4f, 0, 10.2f, 12.4f, 0.5f, tin);
        Slab(list, 7, 12.4f, 0, 9, 13.3f, 0.5f, tin);
        Slab(list, 5.8f, 3.6f, 0, 10.2f, 4.6f, 0.5f, tin);
        Slab(list, 6.4f, 6.4f, 0.5f, 9.6f, 10.8f, 0.7f, tin); // Spiegel in zwei Stufen
        Slab(list, 7.1f, 7.1f, 0.7f, 8.9f, 10.1f, 0.9f, tin);
        int rivet = ToolMaterials.SurfaceTile(Items.Metal.Steel); // dunkler, damit die Köpfe auf der hellen Platte zu sehen sind
        foreach (float x in new[] { 5.2f, 10.05f })
        foreach (float y in new[] { 4.85f, 10.4f })
            Slab(list, x, y, 0.5f, x + 0.75f, y + 0.75f, 0.95f, rivet);
        Slab(list, 7.65f, 12.2f, 0.5f, 8.35f, 12.9f, 0.9f, rivet);

        Slab(list, 7.2f, 3.1f, 1.1f, 8.8f, 3.55f, 3.6f, tin);   // flache Schale: schmaler Boden, breiter Teller
        Slab(list, 6.5f, 3.55f, 0.5f, 9.5f, 4.05f, 4.25f, tin);
        Slab(list, 6.9f, 4.05f, 4.05f, 9.1f, 4.75f, 4.5f, tin); // niedrige Wand ringsum
        Slab(list, 6.15f, 4.05f, 1.2f, 6.6f, 4.75f, 3.5f, tin);
        Slab(list, 9.4f, 4.05f, 1.2f, 9.85f, 4.75f, 3.5f, tin);
        Slab(list, 6.4f, 4.15f, 3.4f, 6.95f, 4.7f, 4.2f, tin);
        Slab(list, 9.05f, 4.15f, 3.4f, 9.6f, 4.7f, 4.2f, tin);
        Slab(list, 6.6f, 4.75f, 4.3f, 9.4f, 5.1f, 4.9f, tin);   // ausgestellter Rand
        Slab(list, 5.7f, 4.75f, 1, 6.4f, 5.1f, 3.6f, tin);
        Slab(list, 9.6f, 4.75f, 1, 10.3f, 5.1f, 3.6f, tin);
        Slab(list, 6.05f, 4.77f, 3.5f, 6.85f, 5.08f, 4.45f, tin);
        Slab(list, 9.15f, 4.77f, 3.5f, 9.95f, 5.08f, 4.45f, tin);
        Slab(list, 7.5f, 2.5f, 0.5f, 8.5f, 3.3f, 2.2f, tin);    // Stütze unter der Schale
        Slab(list, 7.6f, 2, 0.5f, 8.4f, 2.6f, 1.2f, tin);
    }

    /// <summary>Bronze: eine Wandrosette, ein Arm, der unten in einem Bogen nach vorn schwingt und sich einrollt, darauf ein glatter Kelch.</summary>
    private static void BronzeHolder(List<ModelBox> list, int bronze)
    {
        Slab(list, 6.6f, 6.2f, 0, 9.4f, 11.2f, 0.5f, bronze);      // Rosette, oben rund auslaufend
        Slab(list, 7.2f, 11.2f, 0, 8.8f, 12, 0.45f, bronze);
        Slab(list, 7.2f, 7.9f, 0.5f, 8.8f, 9.5f, 0.95f, bronze);   // Buckel in der Mitte
        Curl(list, 7.35f, 8.65f, 0.9f, bronze, (0.5f, 7), (1.2f, 4.2f), (3, 2.7f), (4.9f, 3.1f), (5.6f, 4.5f));
        Slab(list, 7.55f, 2.9f, 2.5f, 8.45f, 3.7f, 3.4f, bronze);   // Stiel
        Slab(list, 6.9f, 3.7f, 1.7f, 9.1f, 4.6f, 4.2f, bronze);     // Boden des Kelchs
        Slab(list, 6.6f, 4.6f, 4.15f, 9.4f, 6, 4.6f, bronze);       // Wand
        Slab(list, 6.6f, 4.6f, 1.3f, 9.4f, 6, 1.75f, bronze);
        Slab(list, 6.15f, 4.6f, 1.75f, 6.6f, 6, 4.15f, bronze);
        Slab(list, 9.4f, 4.6f, 1.75f, 9.85f, 6, 4.15f, bronze);
        Slab(list, 6.3f, 6, 4.3f, 9.7f, 6.5f, 5, bronze);           // ausladende Lippe
        Slab(list, 6.3f, 6, 0.9f, 9.7f, 6.5f, 1.6f, bronze);
        Slab(list, 5.8f, 6, 1.6f, 6.5f, 6.45f, 4.3f, bronze);
        Slab(list, 9.5f, 6, 1.6f, 10.2f, 6.45f, 4.3f, bronze);
    }

    /// <summary>
    /// Eisen: ein Fackelkorb. Breites Wandkreuz mit hochgebogenen Spitzen, ein kräftiger Arm mit Strebe und um die Fackel ein Käfig
    /// aus zwei Ringen und vier Vierkantstäben, die oben auseinanderlaufen.
    /// </summary>
    private static void IronHolder(List<ModelBox> list, HolderPose pose, int iron)
    {
        Slab(list, 6.9f, 2.6f, 0, 9.1f, 11.6f, 0.7f, iron);          // senkrechtes Band
        Slab(list, 7.4f, 11.6f, 0.05f, 8.6f, 12.6f, 0.65f, iron);    // ausgeschmiedete Spitze
        Slab(list, 7.7f, 12.6f, 0.1f, 8.3f, 13.6f, 0.6f, iron);
        Slab(list, 5.1f, 9.6f, 0.02f, 10.9f, 10.6f, 0.62f, iron);    // Querbalken mit hochgezogenen Enden
        Slab(list, 5.15f, 10.6f, 0.08f, 6.05f, 12, 0.58f, iron);
        Slab(list, 9.95f, 10.6f, 0.08f, 10.85f, 12, 0.58f, iron);
        Slab(list, 7.35f, 9.45f, 0.7f, 8.65f, 10.75f, 1.2f, iron);   // großer Nagelkopf in der Kreuzung
        Slab(list, 7.45f, 6.5f, 0.7f, 8.55f, 7.6f, 2.4f, iron);      // Arm
        Curl(list, 7.6f, 8.4f, 0.8f, iron, (0.6f, 2.9f), (2.2f, 4.2f)); // Strebe

        Ring(list, pose, 0.3f, 1.2f, 1.2f, 0.45f, iron);             // der Korb: unten und oben ein Ring
        Ring(list, pose, 4.6f, 5.5f, 1.2f, 0.45f, iron);
        foreach (float x in new[] { 6.1f, 9.3f })
        foreach (float w in new[] { -1.85f, 1.3f })
        {
            pose.Box(list, x, 0.15f, w, x + 0.6f, 6, w + 0.55f, iron);
            float ox = x < 8 ? -0.35f : 0.35f, ow = w < 0 ? -0.3f : 0.3f;
            pose.Box(list, x + ox, 6, w + ow, x + ox + 0.6f, 7, w + ow + 0.55f, iron); // oben auseinander
        }
        pose.Box(list, 6.7f, -0.45f, -1.3f, 9.3f, 0.3f, 1.3f, iron);  // Boden unter dem Fackelfuß
    }

    /// <summary>Stahl: ein schmales, blau angelassenes Wandschild mit blanker Mittelrippe, zwei dünne polierte Ringe an geschwungenen Stegen.</summary>
    private static void SteelHolder(List<ModelBox> list, HolderPose pose, int blued, int steel)
    {
        Slab(list, 7.2f, 4, 0, 8.8f, 11.6f, 0.4f, blued);
        Slab(list, 7.75f, 4.3f, 0.4f, 8.25f, 11.3f, 0.6f, steel);
        Slab(list, 7.65f, 11.6f, 0, 8.35f, 12.6f, 0.35f, blued);
        Slab(list, 7.65f, 3, 0, 8.35f, 4, 0.35f, blued);
        Slab(list, 7.45f, 12.6f, 0, 8.55f, 13.5f, 0.75f, steel); // polierte Knöpfe oben und unten
        Slab(list, 7.55f, 2.2f, 0, 8.45f, 3, 0.7f, steel);
        Curl(list, 7.75f, 8.25f, 0.45f, steel, (0.3f, 4.4f), (0.8f, 5.1f), (1.55f, 5.45f));
        Curl(list, 7.75f, 8.25f, 0.45f, steel, (0.3f, 8.2f), (0.9f, 9.2f), (2.9f, 9.85f));
        Ring(list, pose, 1.6f, 2.2f, 1.05f, 0.3f, steel);
        Ring(list, pose, 6.2f, 6.8f, 1.05f, 0.3f, steel);
    }

    /// <summary>Der alte: schief hängende, ausgebrochene Platte, ein loser Nagel, der Arm durchgebogen, der Ring gerissen.</summary>
    private static void OldHolder(List<ModelBox> list, HolderPose pose, int rust)
    {
        void Crooked(float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
            list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile, RotZ: 8, Ox: 8, Oy: 7.5f, Oz: 0));
        Crooked(6.6f, 4.6f, 0, 9.4f, 8.8f, 0.6f, rust);
        Crooked(6.6f, 8.8f, 0, 8.1f, 10.5f, 0.55f, rust);  // oben rechts ist eine Ecke weggebrochen
        Crooked(8.1f, 8.8f, 0, 8.8f, 9.5f, 0.5f, rust);
        Crooked(6.95f, 9.1f, 0.55f, 7.85f, 10, 1, rust);   // der letzte Nagel
        Crooked(7.6f, 5, 0.6f, 8.5f, 5.9f, 0.68f, BlockRegistry.TileCharred); // leeres Nagelloch

        Curl(list, 7.45f, 8.55f, 0.75f, rust, (0.5f, 8.1f), (1.5f, 7.4f), (2.2f, 6.1f)); // durchgebogener Arm
        Curl(list, 7.6f, 8.4f, 0.6f, rust, (0.5f, 5), (1.3f, 5.5f));                     // Stumpf der abgebrochenen Strebe

        pose.Box(list, 6.95f, 2.6f, -1.55f, 9.05f, 3.7f, -1.05f, rust);                  // was vom Ring übrig ist
        pose.Box(list, 6.45f, 2.62f, -1.3f, 6.95f, 3.68f, 1.05f, rust);
        pose.Box(list, 6.7f, 2.66f, 1.05f, 8.1f, 3.5f, 1.45f, rust);
        pose.Box(list, 9.05f, 2.62f, -1.3f, 9.55f, 3.68f, -0.1f, rust);
    }

    private static ModelBox[] Holder(ushort id)
    {
        var kind = TorchHolders.Of(id)!;
        var state = TorchHolders.StateOf(id);
        var pose = PoseOf(kind);
        var list = new List<ModelBox>();
        switch (kind.Metal)
        {
            case Items.Metal.Copper: CopperHolder(list, pose, TorchHolders.TileOf(kind)); break;
            case Items.Metal.Tin: TinHolder(list, TorchHolders.TileOf(kind)); break;
            case Items.Metal.Bronze: BronzeHolder(list, TorchHolders.TileOf(kind)); break;
            case Items.Metal.Iron: IronHolder(list, pose, TorchHolders.TileOf(kind)); break;
            case Items.Metal.Steel: SteelHolder(list, pose, StSteel, TorchHolders.TileOf(kind)); break;
            case Items.Metal.Brass: BrassHolder(list, pose, TorchHolders.TileOf(kind)); break;
            default: OldHolder(list, pose, TorchHolders.TileOf(kind)); break;
        }
        if (state != HolderState.Empty) TorchParts(list, pose, TorchHolders.TorchIn(id));
        return TurnHolder(TorchHolders.FacingOf(id), list);
    }

    /// <summary>
    /// Wie <see cref="TurnBoxes"/>, dreht aber auch die Neigungen mit: aus einer Drehung um X wird eine um Z und umgekehrt (gilt, solange
    /// ein Quader nur um eine der beiden Achsen geneigt ist).
    /// </summary>
    private static ModelBox[] TurnHolder(int facing, IReadOnlyList<ModelBox> parts) => [.. parts.Select(p =>
    {
        var (x0, z0, x1, z1) = Anvils.TurnRect(facing, p.X0, p.Z0, p.X1, p.Z1);
        var (ox, oz) = Anvils.Turn(facing, p.Ox, p.Oz);
        var (rx, rz) = (facing & 3) switch { 0 => (p.RotX, p.RotZ), 1 => (-p.RotZ, p.RotX), 2 => (-p.RotX, -p.RotZ), _ => (p.RotZ, -p.RotX) };
        return p with { X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Ox = ox, Oz = oz, RotX = rx, RotZ = rz };
    })];

    /// <summary>Die Flamme einer brennenden Fackel im Halter: an der Spitze des Stabs, wie bei der Wandfackel.</summary>
    public static IReadOnlyList<FireSpot> HolderFlames(ushort id)
    {
        if (!TorchHolders.IsLit(id)) return [];
        var (y, z) = PoseOf(TorchHolders.Of(id)!).At(TorchFlameAt);
        var (x, turned) = Anvils.Turn(TorchHolders.FacingOf(id), 8, z);
        return [new FireSpot(FireLook.Flame, x, y, turned, 2.8f, 5, false)];
    }

    /// <summary>Form des Gegenstands in der Hand und am Boden: der Halter in die Mitte gerückt und vergrößert, er ist flach und klein.</summary>
    private static IReadOnlyList<ModelBox> HolderItem(ushort id)
    {
        IReadOnlyList<ModelBox> boxes = [.. Block(id)!, .. IconFlames(id)]; // so liegt der Halter nie in der Hand, aber angeschaut brennt seine Fackel
        float x0 = 16, y0 = 16, z0 = 16, x1 = 0, y1 = 0, z1 = 0;
        foreach (var b in boxes)
            for (int c = 0; c < 8; c++)
            {
                var p = RotatePoint(b, (c & 1) == 0 ? b.X0 : b.X1, (c & 2) == 0 ? b.Y0 : b.Y1, (c & 4) == 0 ? b.Z0 : b.Z1);
                (x0, y0, z0) = (System.MathF.Min(x0, p.X), System.MathF.Min(y0, p.Y), System.MathF.Min(z0, p.Z));
                (x1, y1, z1) = (System.MathF.Max(x1, p.X), System.MathF.Max(y1, p.Y), System.MathF.Max(z1, p.Z));
            }
        float scale = System.MathF.Min(1.5f, 15 / System.MathF.Max(x1 - x0, System.MathF.Max(y1 - y0, z1 - z0)));
        float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, cz = (z0 + z1) / 2;
        // Drehpunkte wandern mit, so bleibt Geneigtes an seinem Platz
        return [.. boxes.Select(b => b with
        {
            X0 = 8 + (b.X0 - cx) * scale, X1 = 8 + (b.X1 - cx) * scale, Y0 = 8 + (b.Y0 - cy) * scale, Y1 = 8 + (b.Y1 - cy) * scale,
            Z0 = 8 + (b.Z0 - cz) * scale, Z1 = 8 + (b.Z1 - cz) * scale,
            Ox = 8 + (b.Ox - cx) * scale, Oy = 8 + (b.Oy - cy) * scale, Oz = 8 + (b.Oz - cz) * scale,
        })];
    }
}
