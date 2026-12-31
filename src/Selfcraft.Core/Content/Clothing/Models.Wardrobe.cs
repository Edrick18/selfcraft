using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Garderobe (<see cref="Wardrobe"/>) in der Hand, am Boden und im Symbol: ein Bauplan je Schnitt (<see cref="GarbCut"/>), Stoffe und Einzelheiten kommen aus der Tabelle.
/// Bekannte Stücke (Kapuze, Fellmütze, Stiefel, Handschuhe, Umhang) nehmen die Form der alten Kleidung in neuen Stoffen. Maße in Pixeln um die Mitte, vorn ist +Z.
/// </summary>
public static partial class Models
{
    /// <summary>Die Kachel eines Stoffs in der Zählung von <see cref="ArmorFormBuilder"/>.</summary>
    private static int Cloth(Fab f) => Wardrobe.Tile(f) - F.Tile(0);

    public static IReadOnlyList<ModelBox> WardrobeForm(ushort id)
    {
        if (Wardrobe.PinSpecies(id) is { } species) return ButterflyPin(species);
        var g = Wardrobe.Info(id)!;
        if (g.Look != Fashion.None) return FashionForm(g); // moderne Kleidung: Models.EpochClothes.cs
        var b = new ArmorFormBuilder();
        int m = Cloth(g.Main), s = Cloth(g.Second), t = Cloth(g.Trim);
        List<ModelBox> In(System.Action<ArmorFormBuilder> build, params (int From, int To)[] swaps)
        {
            var old = new ArmorFormBuilder();
            build(old);
            return Resurfaced(old.List, swaps)!;
        }
        switch (g.Cut)
        {
            case GarbCut.Coif: CoifShape(b, m, s); break;
            case GarbCut.Headscarf: HeadscarfShape(b, m, s); break;
            case GarbCut.Cowl: b.List.AddRange(In(LinenHood, (F.Hood, m), (F.HoodEdge, s), (F.HoodInner, s), (F.Brass, t))); break;
            case GarbCut.FurCap: b.List.AddRange(In(FurHat, (F.PadFur, m), (F.FurTrim, s), (F.Strap, t))); break;
            case GarbCut.Beret: BeretShape(b, g, m, s, t); break;
            case GarbCut.Cap: CapShape(b, m, s, t); break;
            case GarbCut.KnitCap: KnitShape(b, m, s); break;
            case GarbCut.BroadHat: HatShape(b, g, m, s, t); break;
            case GarbCut.PointedHat: PointedShape(b, m, s, t); break;
            case GarbCut.Jester: JesterShape(b, m, s, t); break;
            case GarbCut.Wreath: WreathShape(b, m, s, t); break;
            case GarbCut.Goggles: GogglesShape(b, g, m, s, t); break;
            case GarbCut.ScarfMask: WarmerShape(b, m, s); break;
            case GarbCut.EyePatch: PatchShape(b, m, s); break;
            case GarbCut.Bandage: BandageShape(b, m, s, t); break;
            case GarbCut.Beast: BeastShape(b, g.Key, m, s, t); break;
            case GarbCut.Domino: DominoShape(b, m, s, t); break;
            case GarbCut.Shirt: ShirtShape(b, g, m, s, t); break;
            case GarbCut.Vest: VestShape(b, g, m, t); break;
            case GarbCut.Dress: DressShape(b, g, m, s, t); break;
            case GarbCut.Coat: CoatShape(b, g, m, s, t); break;
            case GarbCut.Trousers: LegsShape(b, g, m, s, t); break;
            case GarbCut.Skirt: SkirtShape(b, m, s); break;
            case GarbCut.Shoe: ShoeShape(b, g, m, s, t); break;
            case GarbCut.Boot: BootShape(b, g, m, s, t); break;
            case GarbCut.Sandals: b.List.AddRange(In(Sandals, (F.Bast, m), (F.Sole, s), (F.Twine, t))); break;
            case GarbCut.Clogs: ClogShape(b, m, s, t); break;
            case GarbCut.Socks: SockShape(b, m, s); break; // Content/Wool
            case GarbCut.Gloves:
                b.List.AddRange(In(o => { GloveShape(o, -1); GloveShape(o, 1); }, (F.Glove, m), (F.Strap, s)));
                if (g.Has(Trimming.Long)) foreach (int side in new[] { -1, 1 })
                {
                    b.Ring(side * 3.2f - 2.3f, side * 3.2f + 2.3f, -7.6f, -4.9f, -1.7f, 1.7f, 0.6f, s); // die weite Stulpe
                    b.Box(side * 3.2f - 1.75f, side * 3.2f + 1.75f, -7.2f, -5.0f, -1.1f, 1.1f, F.Dark);
                    foreach (float x in new[] { -1.4f, 0, 1.4f }) b.Box(side * 3.2f + x - 0.25f, side * 3.2f + x + 0.25f, -7.0f, -6.5f, 1.7f, 1.95f, t);
                }
                break;
            case GarbCut.Mittens:
                b.List.AddRange(In(o => { MittenShape(o, -1); MittenShape(o, 1); }, (F.PadFur, m), (F.FurTrim, s)));
                if (g.Main is < Fab.SilkPurple or >= Fab.Knit) foreach (int side in new[] { -1, 1 }) b.Box(side * 3.4f - 1.95f, side * 3.4f + 1.95f, -1.0f, 0.2f, -1.32f, 1.32f, s); // gestrickter Streifen
                break;
            case GarbCut.Cuffs: CuffsShape(b, m, s); break;
            case GarbCut.Cloak: CloakShape(b, g, m, s, t); break;
            case GarbCut.Sash: SashShape(b, m, s, t); break;
            case GarbCut.Ruff: RuffShape(b, m, s); break;
            case GarbCut.BibApron: BibShape(b, m, s, t); break;
            case GarbCut.Scarf: ScarfShape(b, m, s); break;
            case GarbCut.Neckerchief: KerchiefShape(b, m, s); break;
            case GarbCut.Points: PointsShape(b, m, s, t); break;
            case GarbCut.Shawl: ShawlShape(b, m, s); break;
            case GarbCut.Belt: BeltShape(b, g, m, s, t); break;
            case GarbCut.ClothBelt: ClothBeltShape(b, m, s); break;
            case GarbCut.Rope: RopeShape(b, m, t); break;
            case GarbCut.Apron: ApronShape(b, m, s); break;
            case GarbCut.Chain: ChainShape(b, m, s); break;
            case GarbCut.CoinScarf: CoinShape(b, m, t); break;
            default: EmblemShape(b, g.Cut, m, s, t); break;
        }
        return Finish(b);
    }

    // ---------------- Kopf ----------------

    private static void CoifShape(ArmorFormBuilder b, int m, int s)
    {
        b.Vault(m, 1.0f, 3.6f, 3.8f);
        foreach (float a in new[] { 90f, -90, 135, -135, 180 }) b.Facet(m, a, 3.7f, -2.4f, 3.8f, 1.2f, 1.6f, 0.7f); // eng um Ohren und Nacken
        foreach (float a in new[] { 90f, -90, 135, -135, 180 }) b.Facet(s, a, 3.8f, -2.9f, 3.85f, -2.2f, 1.65f, 0.6f);
        foreach (float a in new[] { 0f, 45, -45 }) b.Facet(s, a, 3.9f, 0.7f, 3.95f, 1.5f, 1.65f, 0.6f);
        b.TurnPair(2.9f, 3.4f, -5.6f, -2.4f, 1.6f, 2.1f, s, 0, 0, -24, py: -2.4f);                  // die Bänder unterm Kinn
        b.Box(-2.6f, 2.6f, 0.6f, 1.0f, -2.6f, 2.6f, F.Dark);
    }

    private static void HeadscarfShape(ArmorFormBuilder b, int m, int s)
    {
        b.Vault(m, 0.4f, 3.4f, 3.9f);
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 4.05f, 0.2f, 4.05f, 1.3f, 1.7f, 0.6f);
        b.Turn(-2.8f, 2.8f, -2.6f, 1.0f, -4.5f, -3.9f, m, -12, 0, 0);                               // der Zipfel im Nacken
        b.Turn(-1.6f, 1.6f, -4.4f, -2.2f, -5.0f, -4.4f, m, -12, 0, 0);
        b.Box(-0.8f, 0.8f, 0.0f, 1.4f, -5.1f, -4.1f, s);                                            // Knoten
        b.TurnPair(0.4f, 1.3f, -2.4f, 0.4f, -5.2f, -4.8f, s, 0, 0, 22, py: 0.4f);
        b.Box(-2.7f, 2.7f, 0.1f, 0.5f, -2.7f, 2.7f, F.Dark);
    }

    /// <summary>Eine Feder, schräg nach hinten: Kiel und drei gestufte Fahnen.</summary>
    private static void Plume(ArmorFormBuilder b, float x, float y, float z, int vane, int quill, float lean = 24)
    {
        b.Turn(x - 0.15f, x + 0.15f, y, y + 5.8f, z - 0.15f, z + 0.15f, quill, -lean, 0, -14, px: x, py: y, pz: z);
        b.Turn(x - 0.2f, x + 0.2f, y + 1.0f, y + 5.6f, z - 0.8f, z + 0.6f, vane, -lean, 0, -14, px: x, py: y, pz: z);
        b.Turn(x - 0.18f, x + 0.18f, y + 2.0f, y + 5.0f, z - 1.3f, z + 0.9f, vane, -lean, 0, -14, px: x, py: y, pz: z);
    }

    private static void BeretShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 3.7f, -0.6f, 3.8f, 0.8f, 1.6f, 0.8f);  // das Band
        b.Octagon(m, 0.6f, 1.6f, 4.6f);
        b.Octagon(m, 1.6f, 2.9f, 5.4f);
        b.Octagon(m, 2.9f, 3.7f, 4.3f);
        b.Box(-0.4f, 0.4f, 3.7f, 4.2f, -0.4f, 0.4f, s);                                             // Knopf obenauf
        b.Octagon(F.Dark, -0.5f, -0.1f, 2.9f);
        Plume(b, 3.6f, 1.6f, 2.2f, Cloth(g.Main == Fab.SilkPurple ? Fab.PetalWhite : Fab.PetalRed), Cloth(Fab.Bone), 30);
        b.Box(2.8f, 4.0f, 0.2f, 1.4f, 3.0f, 3.8f, t);                                               // Schließe
    }

    private static void CapShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Vault(m, 0, 4.0f, 4.0f);
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 4.2f, -0.6f, 4.2f, 0.8f, 1.75f, 0.7f);
        b.Box(-0.4f, 0.4f, 0.6f, 4.25f, -4.0f, 4.0f, s);                                            // Nähte über Kreuz
        b.Box(-4.0f, 4.0f, 0.6f, 4.15f, -0.4f, 0.4f, s);
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.PI / 4;
            float x = MathF.Sin(a) * 4.2f, z = MathF.Cos(a) * 4.2f;
            b.Box(x - 0.3f, x + 0.3f, -0.2f, 0.4f, z - 0.3f, z + 0.3f, t);
        }
        b.Box(-2.7f, 2.7f, -0.5f, -0.1f, -2.7f, 2.7f, F.Dark);
    }

    private static void KnitShape(ArmorFormBuilder b, int m, int s)
    {
        b.Vault(m, 0.4f, 4.8f, 3.9f);
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 4.4f, -1.0f, 4.45f, 1.3f, 1.85f, 1.1f); // der dicke Umschlag
        for (int i = 0; i < 16; i++) b.Facet(m, i * 22.5f, 4.5f, -0.8f, 4.55f, 1.1f, 0.25f, 0.3f);   // Rippen
        b.Box(-1.1f, 1.1f, 4.9f, 6.7f, -1.1f, 1.1f, s);                                             // Bommel
        b.Turn(-1.1f, 1.1f, 5.0f, 6.6f, -1.1f, 1.1f, s, 0, 45, 0);
        b.Box(-2.7f, 2.7f, -0.9f, -0.5f, -2.7f, 2.7f, F.Dark);
    }

    private static void HatShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        if (g.Has(Trimming.Short)) // Südwester: runde Kappe, die Krempe fällt schräg, hinten weit in den Nacken
        {
            b.Vault(m, 0.6f, 3.8f, 3.9f);
            for (int i = 0; i < 8; i++)
            {
                float a = ArmorFormBuilder.Eighth(i);
                bool back = MathF.Abs(a) >= 135;
                b.Facet(m, a, back ? 6.6f : 5.2f, back ? -2.6f : -0.6f, 3.7f, 1.0f, back ? 2.5f : 2.0f, 0.5f);
            }
            for (int i = 0; i < 8; i++) b.Facet(t, ArmorFormBuilder.Eighth(i), 3.98f, 0.7f, 3.98f, 1.3f, 1.65f, 0.3f);
            b.TurnPair(3.2f, 3.6f, -4.6f, 0, 0, 0.4f, t, 0, 0, -20, py: 0);                          // Kinnband
            return;
        }
        b.Octagon(m, 0, 0.7f, 6.4f);
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 6.55f, 0.1f, 6.55f, 0.75f, 2.7f, 0.35f);
        b.Shell(m, 0.6f, 3.9f, (3.4f, 3.6f), (2.4f, 4.5f));
        b.Box(-0.5f, 0.5f, 4.35f, 4.7f, -1.9f, 1.9f, s);                                            // Kniff
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 4.0f, 0.7f, 3.9f, 1.8f, 1.7f, 0.4f);
        b.Box(3.7f, 4.3f, 0.8f, 1.8f, -0.6f, 0.6f, t);
        Plume(b, 4.2f, 1.2f, 0, Cloth(Fab.PetalWhite), Cloth(Fab.Bone), 40);
    }

    private static void PointedShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Octagon(m, 0, 0.6f, 5.2f);
        b.Box(-4.2f, 4.2f, 0.4f, 2.2f, -5.4f, -4.7f, m);                                            // hinten hochgeschlagen
        b.Pair(4.2f, 5.2f, 0.3f, 1.3f, -4.6f, 1.4f, m);
        b.Box(-1.6f, 1.6f, 0.1f, 0.5f, 5.0f, 6.6f, m);                                              // vorn spitz
        b.Shell(m, 0.5f, 3.8f, (2.9f, 3.4f), (1.3f, 6.2f));
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 3.9f, 0.6f, 3.75f, 1.6f, 1.65f, 0.4f);
        Plume(b, 3.9f, 1.2f, 0.4f, t, Cloth(Fab.Bone), 34);
    }

    private static void Bell(ArmorFormBuilder b, float x, float y, float z, int t, float r = 0.65f)
    {
        b.Box(x - r, x + r, y - r, y + r, z - r, z + r, t);
        b.Box(x - r * 0.3f, x + r * 0.3f, y - r - 0.12f, y + r * 0.2f, z - r - 0.1f, z + r + 0.1f, F.Dark);
    }

    private static void JesterShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Vault(m, 0, 3.4f, 3.7f, true);
        b.Box(0.05f, 3.3f, 0.2f, 2.9f, -3.3f, 3.3f, s);                                             // die andere Hälfte
        b.Turn(0.05f, 3.6f, 0.1f, 2.0f, -1.6f, 1.6f, s, 0, 0, 0);
        for (int i = 0; i < 8; i++)
        {
            float a = ArmorFormBuilder.Eighth(i);
            b.Facet(a is > 0 and < 180 ? m : s, a, 4.0f, -0.7f, 4.0f, 0.7f, 1.65f, 0.6f);
        }
        foreach (var (side, tile) in new[] { (-1, m), (1, s) })                                     // zwei Hörner, die nach außen kippen
        {
            b.Turn(side * 2.4f - 1.5f, side * 2.4f + 1.5f, 1.6f, 5.2f, -1.5f, 1.5f, tile, 0, 0, -side * 34, px: side * 1.8f, py: 1.6f, pz: 0);
            b.Turn(side * 5.0f - 1.1f, side * 5.0f + 1.1f, 2.9f, 5.7f, -1.05f, 1.05f, tile, 0, 0, -side * 82, px: side * 5.0f, py: 4.3f, pz: 0);
            b.Turn(side * 6.7f - 0.7f, side * 6.7f + 0.7f, 1.0f, 4.2f, -0.7f, 0.7f, tile, 0, 0, side * 8);
            Bell(b, side * 6.5f, 0.6f, 0, t, 0.8f);
        }
        b.Turn(-1.3f, 1.3f, 2.4f, 5.4f, -3.0f, -0.6f, m, 38, 0, 0);                                 // das dritte nach hinten
        b.Turn(-0.8f, 0.8f, 1.4f, 4.6f, -5.4f, -4.0f, s, -14, 0, 0);
        Bell(b, 0, 0.9f, -4.6f, t, 0.8f);
        b.Box(-2.5f, 2.5f, -0.6f, -0.2f, -2.5f, 2.5f, F.Dark);
    }

    private static void WreathShape(ArmorFormBuilder b, int m, int s, int t)
    {
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30 * MathF.PI / 180, x = MathF.Sin(a) * 4.4f, z = MathF.Cos(a) * 4.4f, up = i % 2 * 0.25f;
            b.Turn(x - 1.4f, x + 1.4f, -0.5f + up, 0.5f + up, z - 0.5f, z + 0.5f, m, 0, i * 30, 0);
            b.Turn(x - 0.35f, x + 0.35f, -0.9f, 1.3f, z - 0.9f, z + 0.9f, m, 18, i * 30 + 20, 14);     // Blätter
            if (i % 2 != 0) continue;
            int petal = i % 4 == 0 ? s : t, heart = i % 4 == 0 ? t : s;
            float fx = MathF.Sin(a) * 4.9f, fz = MathF.Cos(a) * 4.9f;
            b.Turn(fx - 1.0f, fx + 1.0f, 0.2f, 1.1f, fz - 0.45f, fz + 0.45f, petal, 0, i * 30, 0);
            b.Turn(fx - 0.45f, fx + 0.45f, -0.35f, 1.65f, fz - 0.4f, fz + 0.4f, petal, 0, i * 30, 0);
            b.Turn(fx - 0.35f, fx + 0.35f, 0.3f, 1.0f, fz - 0.65f, fz + 0.65f, heart, 0, i * 30, 0);
        }
    }

    // ---------------- Gesicht ----------------

    private static void GogglesShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        if (g.Main == Fab.Bone) // zwei Knochenplättchen mit Sehschlitz
        {
            foreach (int side in new[] { -1, 1 })
            {
                float c = side * 2.2f;
                b.Box(c - 2.0f, c + 2.0f, 0.25f, 1.5f, 3.4f, 4.4f, m);
                b.Box(c - 2.0f, c + 2.0f, -1.5f, -0.25f, 3.4f, 4.4f, m);
                b.Box(c - 1.6f, c + 1.6f, -0.35f, 0.35f, 3.45f, 3.8f, s);
                b.Pair(3.7f, 4.4f, -1.2f, 1.2f, 2.6f, 4.1f, m);
            }
            b.Box(-0.4f, 0.4f, -0.6f, 0.6f, 3.6f, 4.3f, m);
            b.Ring(-4.3f, 4.3f, -0.5f, 0.5f, -4.2f, 3.2f, 0.4f, t);
            return;
        }
        if (g.Has(Trimming.Tight)) // Brille: dünner Draht, Bügel nach hinten
        {
            foreach (int side in new[] { -1, 1 })
            {
                float c = side * 2.3f;
                b.Ring(c - 1.7f, c + 1.7f, 1.2f, 1.6f, 3.6f, 4.0f, 0.2f, m);
                b.Ring(c - 1.7f, c + 1.7f, -1.7f, -1.3f, 3.6f, 4.0f, 0.2f, m);
                b.Box(c - 2.0f, c - 1.6f, -1.4f, 1.4f, 3.6f, 4.0f, m);
                b.Box(c + 1.6f, c + 2.0f, -1.4f, 1.4f, 3.6f, 4.0f, m);
                b.Box(c - 1.6f, c + 1.6f, -1.35f, 1.3f, 3.7f, 3.9f, s);
            }
            b.Box(-0.7f, 0.7f, 0.2f, 0.6f, 3.6f, 4.1f, m);
            b.Pair(4.1f, 4.5f, 0.2f, 0.6f, -2.6f, 3.9f, m);
            b.Pair(4.1f, 4.5f, -1.2f, 0.3f, -3.0f, -2.5f, m);
            return;
        }
        foreach (int side in new[] { -1, 1 }) // Schmiedebrille: tiefe Lederbecher, Messingringe, dunkles Glas
        {
            float c = side * 2.2f;
            Octagon(b, c, 0, 2.0f, 2.4f, 4.0f, m);
            Octagon(b, c, 0, 1.75f, 3.8f, 4.6f, t);
            Octagon(b, c, 0, 1.3f, 4.2f, 4.8f, s);
        }
        b.Box(-0.7f, 0.7f, -0.4f, 0.6f, 3.0f, 4.2f, m);
        b.Ring(-4.2f, 4.2f, -0.8f, 0.8f, -4.2f, 3.2f, 0.5f, m);
        b.Box(-1.0f, 1.0f, -1.0f, 1.0f, -4.5f, -4.1f, t);
    }

    private static void WarmerShape(ArmorFormBuilder b, int m, int s)
    {
        for (int k = 0; k < 3; k++) // drei Lagen, unten weiter
            for (int i = 0; i < 8; i++)
                b.Facet(k == 1 ? s : m, ArmorFormBuilder.Eighth(i), 4.4f + 0.15f * (2 - k), -3.2f + k * 1.9f, 4.2f + 0.1f * (2 - k), -1.2f + k * 1.9f, 1.8f, 0.8f);
        b.Turn(1.4f, 3.4f, -7.0f, -1.6f, 3.9f, 4.6f, m, 0, 14, 5);                                   // das lose Ende
        for (int i = 0; i < 3; i++) b.Turn(1.5f + i * 0.7f, 1.9f + i * 0.7f, -8.0f, -6.9f, 4.0f, 4.4f, s, 0, 14, 5, py: -4.3f, px: 2.4f, pz: 4.2f);
    }

    private static void PatchShape(ArmorFormBuilder b, int m, int s)
    {
        b.Box(-0.4f, 3.6f, -0.8f, 1.4f, 3.7f, 4.5f, m);
        b.Box(0.1f, 3.1f, -1.9f, -0.8f, 3.7f, 4.45f, m);
        b.Box(0.7f, 2.5f, -2.5f, -1.9f, 3.7f, 4.4f, m);
        b.Box(-0.1f, 3.3f, 1.0f, 1.25f, 4.4f, 4.65f, s);
        b.TurnPair(4.0f, 4.4f, 0.8f, 1.6f, -4.0f, 3.9f, s, 8, 0, 0);
        b.Box(-4.2f, 4.2f, 1.6f, 2.4f, -4.5f, -4.1f, s);
        b.Turn(-4.2f, 0.2f, 0.9f, 1.6f, 3.8f, 4.2f, s, 0, 0, -10);
    }

    private static void BandageShape(ArmorFormBuilder b, int m, int s, int t)
    {
        for (int k = 0; k < 2; k++)
            for (int i = 0; i < 8; i++)
                b.Facet(k == 0 ? m : m, ArmorFormBuilder.Eighth(i), 4.1f + 0.15f * k, -0.8f + 1.2f * k, 4.0f + 0.15f * k, 0.6f + 1.2f * k, 1.75f, 0.5f);
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 4.2f, 0.35f, 4.2f, 0.6f, 1.76f, 0.3f);
        b.Turn(-4.4f, 4.4f, -0.4f, 0.9f, 4.15f, 4.55f, m, 0, 0, 22);                                  // eine Bahn schräg über die Stirn
        b.Box(1.2f, 2.6f, 0.6f, 1.6f, 4.45f, 4.65f, t);
        b.Box(-0.7f, 0.7f, -0.5f, 0.9f, -4.9f, -4.0f, m);                                              // Knoten
        b.TurnPair(0.3f, 1.1f, -2.8f, 0, -4.8f, -4.5f, m, 0, 0, 20, py: 0);
    }

    private static void BeastShape(ArmorFormBuilder b, string key, int m, int s, int t)
    {
        // gewölbtes Gesicht mit zwei Augenlöchern: Stirn, Wangen, Nasenrücken
        b.Box(-3.6f, 3.6f, 1.2f, 3.6f, 2.0f, 3.8f, m);
        b.Pair(3.2f, 4.4f, -1.8f, 3.0f, 1.2f, 3.0f, m);
        b.Box(-0.9f, 0.9f, -1.6f, 1.6f, 2.6f, 4.4f, m);
        b.Pair(0.9f, 3.3f, 0.2f, 1.3f, 2.6f, 2.9f, F.Dark);
        b.Pair(0.8f, 3.6f, -2.4f, 0.2f, 1.9f, 3.7f, key == "owl_mask" ? m : s);
        b.TurnPair(4.0f, 4.4f, 0.2f, 1.0f, -3.4f, 1.6f, F.Strap, 0, 0, 0);
        b.Box(-4.2f, 4.2f, 0.2f, 1.0f, -3.8f, -3.4f, F.Strap);
        switch (key)
        {
            case "owl_mask": // Federkranz um die Augen, Schnabel, Ohrbüschel
                foreach (int side in new[] { -1, 1 })
                {
                    float c = side * 2.2f;
                    b.Ring(c - 1.9f, c + 1.9f, -1.2f, -0.5f, 3.4f, 4.1f, 0.35f, s);
                    b.Box(c - 1.9f, c + 1.9f, 1.8f, 2.5f, 3.4f, 4.1f, s);
                    b.Box(c - 2.1f, c - 1.4f, -0.6f, 1.9f, 3.4f, 4.05f, s);
                    b.Box(c + 1.4f, c + 2.1f, -0.6f, 1.9f, 3.4f, 4.05f, s);
                    b.Turn(c - 0.8f, c + 0.8f, 3.2f, 6.2f, 2.2f, 3.4f, m, 0, 0, -side * 24);
                }
                b.Box(-0.6f, 0.6f, -1.4f, 0.8f, 4.2f, 5.4f, t);
                b.Box(-0.4f, 0.4f, -2.4f, -1.0f, 4.4f, 5.0f, t);
                break;
            case "hare_mask":
                b.TurnPair(0.9f, 2.7f, 3.2f, 9.6f, 2.0f, 3.0f, m, 0, 0, -8, py: 3.2f);                // Löffel
                b.TurnPair(1.3f, 2.3f, 3.8f, 8.9f, 2.9f, 3.2f, t, 0, 0, -8, py: 3.2f);
                b.Box(-1.3f, 1.3f, -2.2f, -0.6f, 3.4f, 5.0f, s);
                b.Box(-0.5f, 0.5f, -1.0f, -0.4f, 4.8f, 5.3f, t);
                b.Box(-0.5f, 0.5f, -3.0f, -2.2f, 4.2f, 4.7f, Cloth(Fab.Bone));
                break;
            case "stag_mask":
                b.Box(-1.3f, 1.3f, -3.0f, 0.2f, 3.6f, 5.8f, m);
                b.Box(-1.1f, 1.1f, -3.1f, -1.6f, 5.4f, 6.1f, Cloth(Fab.FurDark));
                b.TurnPair(3.0f, 5.6f, 2.0f, 3.2f, 1.6f, 2.8f, m, 0, 0, 16);                          // Lauscher
                b.TurnPair(1.6f, 2.3f, 3.2f, 8.2f, 2.0f, 2.8f, t, 0, 0, -22, py: 3.2f);               // Stangen mit Sprossen
                b.TurnPair(3.6f, 4.2f, 6.8f, 10.4f, 2.0f, 2.7f, t, 0, 0, -4);
                b.TurnPair(2.3f, 2.9f, 4.6f, 7.4f, 3.0f, 3.6f, t, 34, 0, -10);
                b.TurnPair(4.0f, 6.2f, 7.8f, 8.4f, 2.1f, 2.7f, t, 0, 0, 28);
                break;
            default: // Fuchs und Wolf: spitze Ohren, lange Schnauze
            {
                bool fox = key == "fox_mask";
                b.TurnPair(1.8f, 4.0f, 3.0f, 5.4f, 1.8f, 3.0f, m, 0, 0, -10);
                b.TurnPair(2.4f, 3.7f, 5.2f, 6.9f, 1.9f, 2.8f, fox ? t : m, 0, 0, -10);
                b.TurnPair(2.3f, 3.5f, 3.4f, 5.4f, 2.9f, 3.15f, s, 0, 0, -10);
                float wide = fox ? 1.1f : 1.5f;
                b.Box(-wide, wide, -2.0f, 0.4f, 3.6f, fox ? 6.4f : 6.0f, m);
                b.Box(-wide * 0.9f, wide * 0.9f, -2.5f, -1.4f, 3.4f, fox ? 6.1f : 5.7f, s);
                b.Box(-0.6f, 0.6f, -0.5f, 0.6f, fox ? 6.0f : 5.6f, fox ? 6.9f : 6.5f, t);
                b.TurnPair(3.2f, 5.0f, -2.6f, 0.4f, 1.0f, 2.4f, s, 0, 0, 20);                         // Backenfell
                break;
            }
        }
    }

    private static void DominoShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Box(-4.2f, 4.2f, 0.9f, 2.2f, 3.0f, 3.9f, m);
        b.Pair(3.4f, 4.8f, -0.6f, 1.8f, 2.6f, 3.6f, m);
        b.Pair(0.8f, 3.6f, -1.6f, -0.5f, 3.0f, 3.8f, m);
        b.Box(-0.8f, 0.8f, -1.0f, 1.2f, 3.0f, 4.4f, m);
        b.Pair(0.8f, 3.4f, -0.5f, 0.9f, 2.9f, 3.1f, F.Dark);
        b.TurnPair(3.6f, 5.6f, 1.6f, 3.0f, 2.9f, 3.6f, m, 0, 0, 30);                                  // geschwungene Spitzen
        b.Box(-4.0f, 4.0f, 2.1f, 2.5f, 3.1f, 4.0f, s);
        b.Pair(0.9f, 3.4f, -2.0f, -1.6f, 3.1f, 3.9f, s);
        b.Turn(-0.6f, 0.6f, 1.6f, 2.8f, 3.7f, 4.4f, t, 0, 0, 45);
        b.TurnPair(0.5f, 1.2f, 2.4f, 6.4f, 3.2f, 3.6f, s, 0, 0, -16, py: 2.4f);                         // kleiner Federbusch
        b.Box(-0.4f, 0.4f, 2.4f, 7.0f, 3.2f, 3.6f, s);
        b.TurnPair(4.4f, 4.8f, -3.6f, 0.4f, 1.9f, 2.6f, s, -20, 0, 6);                                 // Bänder
    }

    // ---------------- Oberkörper ----------------

    /// <summary>Knöpfe, Schnürung oder Gurt an der Vorderseite eines Rumpfs.</summary>
    private static void Fronts(ArmorFormBuilder b, Garb g, int s, int t, float low, float depth)
    {
        if (g.Has(Trimming.Buttons))
        {
            b.Box(-0.45f, 0.45f, low, 4.6f, depth - 0.2f, depth + 0.25f, s);
            for (float y = low + 0.8f; y < 4; y += 1.7f) b.Box(-0.4f, 0.4f, y, y + 0.7f, depth + 0.15f, depth + 0.6f, t);
        }
        if (g.Has(Trimming.Laced))
        {
            b.Box(-0.5f, 0.5f, 0.4f, 4.8f, depth - 0.3f, depth + 0.1f, F.Dark);
            for (int i = 0; i < 3; i++) b.Turn(-1.1f, 1.1f, 1.2f + i * 1.2f, 1.6f + i * 1.2f, depth, depth + 0.4f, t, 0, 0, i % 2 == 0 ? 18 : -18);
        }
        if (g.Has(Trimming.Belted))
        {
            b.Box(-3.95f, 3.95f, -1.5f, -0.5f, -depth - 0.25f, depth + 0.25f, t);
            b.Box(-0.8f, 0.8f, -1.7f, -0.3f, depth + 0.1f, depth + 0.6f, Cloth(Fab.Bronze));
            b.Box(1.0f, 1.8f, -3.4f, -0.8f, depth + 0.1f, depth + 0.5f, t);
        }
    }

    private static void ShirtShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        bool parti = g.Has(Trimming.Parti), fur = g.Has(Trimming.FurTrim), wide = g.Has(Trimming.Wide), shortSleeve = g.Has(Trimming.Short);
        float half = wide ? 4.0f : 3.7f, hem = g.Has(Trimming.Long) ? -6.2f : -4.8f;
        Torso(b, m, half, hem, g.Has(Trimming.Collar) ? s : -1);
        if (parti)
        {
            b.Box(0, half + 0.08f, -0.7f, 3.5f, -2.88f, 2.88f, s);
            b.Box(0, half - 0.2f, hem - 0.05f, -0.7f, -2.5f, 2.5f, s);
            b.Box(1.5f, half - 0.2f, 3.4f, 4.88f, -2.4f, 2.4f, s);
        }
        foreach (int side in new[] { -1, 1 })
        {
            int tile = parti && side < 0 ? s : m; // rechts und links vertauscht
            void Sleeve(float x0, float x1, float y0, float y1, float d, int c)
            {
                float turn = side * 22;
                b.Turn(side > 0 ? x0 : -x1, side > 0 ? x1 : -x0, y0, y1, -d, d, c, 0, 0, turn, px: side * 3.4f, py: 4.6f, pz: 0);
            }
            if (shortSleeve) Sleeve(3.3f, 5.9f, 1.0f, 4.6f, 2.1f, tile);
            else if (g.Has(Trimming.Puffed))
            {
                Sleeve(3.2f, 6.6f, 1.4f, 4.7f, 2.6f, tile);
                Sleeve(3.5f, 6.0f, -3.4f, 1.6f, 2.0f, tile);
                foreach (float x in new[] { 3.9f, 5.0f }) Sleeve(x, x + 0.5f, 1.6f, 4.8f, 2.68f, s);
            }
            else Sleeve(3.3f, 5.9f, -3.4f, 4.6f, wide ? 2.2f : 1.95f, tile);
            if (g.Has(Trimming.Cuff) || shortSleeve || wide)
            {
                float y = shortSleeve ? 0.6f : -4.0f;
                Sleeve(3.15f, 6.05f, y, y + (fur ? 1.5f : 0.9f), 2.3f, parti ? (tile == s ? m : s) : s);
            }
        }
        b.Box(-half + 0.1f, half - 0.1f, hem - (fur ? 0.9f : 0.5f), hem + 0.3f, -2.65f, 2.65f, s);
        if (g.Key == "frost_shirt") // gestickte Borte quer über die Brust
        {
            b.Box(-half - 0.1f, half + 0.1f, 1.0f, 1.8f, -2.95f, 2.95f, t);
            b.Ring(-2.1f, 2.1f, 4.7f, 6.0f, -1.8f, 1.8f, 0.7f, s);
        }
        if (g.Has(Trimming.Collar))
        {
            b.TurnPair(0.4f, 2.4f, 3.6f, 5.4f, 2.0f, 2.9f, s, 0, 0, 24);
            if (g.Key == "noble_shirt") foreach (float y in new[] { 0.8f, 1.8f, 2.8f }) b.Box(-1.2f, 1.2f, y, y + 0.6f, 2.8f, 3.4f, s); // Rüschen
        }
        if (g.Has(Trimming.Striped)) b.Ring(-1.9f, 1.9f, 4.7f, 5.2f, -1.6f, 1.6f, 0.5f, s);
        var inner = g.Has(Trimming.Buttons) && g.Key == "wool_shirt" ? m : s;
        Fronts(b, g, inner, g.Key == "frost_shirt" ? Cloth(Fab.LeatherDark) : t, hem + 0.6f, 2.75f);
    }

    private static void VestShape(ArmorFormBuilder b, Garb g, int m, int t)
    {
        b.Box(-3.7f, 3.7f, -4.6f, 3.8f, -2.6f, -1.6f, m);
        b.Pair(0.5f, 3.7f, -4.0f, 2.4f, 1.6f, 2.6f, m);
        b.TurnPair(1.6f, 3.7f, 2.0f, 4.4f, 1.7f, 2.5f, m, 0, 0, 0);                                   // V-Ausschnitt
        b.TurnPair(0.6f, 2.4f, -5.4f, -3.6f, 1.65f, 2.55f, m, 0, 0, 45);                             // die Spitzen vorn
        b.Pair(2.9f, 3.75f, -4.6f, 1.4f, -1.7f, 1.7f, m);
        b.Pair(1.4f, 3.1f, 3.8f, 4.7f, -2.6f, 2.5f, m);
        b.Pair(3.0f, 3.9f, 1.3f, 1.8f, -1.8f, 1.8f, t);                                              // gefasste Armlöcher
        b.Box(-3.8f, 3.8f, -5.0f, -4.4f, -2.7f, -1.5f, t);
        if (g.Has(Trimming.Buttons)) for (int i = 0; i < 4; i++) b.Box(0.7f, 1.4f, -3.2f + i * 1.5f, -2.5f + i * 1.5f, 2.5f, 3.0f, t);
        else for (int i = 0; i < 3; i++) b.Turn(-1.0f, 1.0f, -2.6f + i * 1.7f, -2.2f + i * 1.7f, 2.3f, 2.8f, t, 0, 0, i % 2 == 0 ? 16 : -16);
        b.Pair(1.7f, 3.2f, -2.0f, -1.6f, 2.5f, 2.8f, t);                                             // Taschen
    }

    /// <summary>Ein weiter Rock aus acht gestellten Bahnen; <paramref name="gap"/>: vorn offen.</summary>
    private static void Flared(ArmorFormBuilder b, int tile, int hemTile, float top, float low, float r0, float r1, bool gap = false, int front = -1)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = ArmorFormBuilder.Eighth(i);
            if (gap && a == 0) continue;
            int c = a == 0 && front >= 0 ? front : tile;
            b.Facet(c, a, r1, low, r0, top, r1 * 0.43f, 0.7f);
            b.Facet(hemTile, a, r1 + 0.12f, low - 0.2f, r1 + 0.02f, low + 0.7f, r1 * 0.44f, 0.8f);
        }
    }

    private static void DressShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        bool gown = g.Has(Trimming.Puffed);
        b.Box(-2.9f, 2.9f, 0.4f, 5.0f, -2.0f, 2.0f, m);
        b.Box(-3.2f, 3.2f, 2.2f, 5.0f, -2.2f, 2.2f, m);
        b.Pair(1.3f, 3.0f, 5.0f, 6.2f, -1.9f, 1.9f, m);
        b.Box(-1.4f, 1.4f, 5.0f, 5.25f, -1.4f, 1.4f, F.Dark);
        b.Box(-1.4f, 1.4f, 4.4f, 5.2f, 1.9f, 2.45f, s);
        Flared(b, m, s, 0.8f, -7.0f, 2.6f, gown ? 5.4f : 4.6f, false, gown ? s : -1);
        b.Box(-2.4f, 2.4f, -5.5f, 0.6f, -2.2f, 2.2f, m);
        foreach (int side in new[] { -1, 1 })
        {
            void Sleeve(float x0, float x1, float y0, float y1, float d, int c) =>
                b.Turn(side > 0 ? x0 : -x1, side > 0 ? x1 : -x0, y0, y1, -d, d, c, 0, 0, side * 20, px: side * 3f, py: 5.8f, pz: 0);
            if (gown) Sleeve(2.9f, 5.4f, 3.0f, 6.2f, 2.1f, m);
            Sleeve(3.0f, 4.8f, -0.8f, 6.0f, 1.5f, gown ? s : m);
            Sleeve(2.9f, 5.0f, -1.4f, -0.6f, 1.65f, t);
        }
        if (g.Has(Trimming.Laced)) for (int i = 0; i < 3; i++) b.Turn(-1.0f, 1.0f, 1.4f + i * 1.0f, 1.75f + i * 1.0f, 2.1f, 2.5f, t, 0, 0, i % 2 == 0 ? 18 : -18);
        if (g.Has(Trimming.Belted))
        {
            b.Box(-3.1f, 3.1f, 0.2f, 1.0f, -2.35f, 2.35f, t);
            b.Box(-0.5f, 0.5f, -3.6f, 0.6f, 2.5f, 3.3f, t);
        }
        else b.Box(-3.0f, 3.0f, 0.3f, 0.8f, -2.2f, 2.2f, s);
    }

    private static void CoatShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        bool fur = g.Has(Trimming.FurTrim), open = g.Has(Trimming.Open), shortCoat = g.Has(Trimming.Short);
        Torso(b, m, 3.9f, shortCoat ? -4.4f : -2.2f);
        if (!shortCoat)
        {
            b.Box(-4.1f, 4.1f, -5.0f, -2.0f, -2.7f, 2.6f, m);
            b.Box(-4.5f, 4.5f, -7.4f, -4.8f, -3.0f, 2.9f, m);
            b.Box(-4.6f, 4.6f, -8.0f, -7.2f, -3.15f, 3.05f, fur || open ? s : m);
        }
        else b.Box(-4.0f, 4.0f, -5.0f, -4.2f, -2.8f, 2.8f, s);
        float low = shortCoat ? -4.4f : -7.8f, front = shortCoat ? 2.8f : 3.1f;
        foreach (int side in new[] { -1, 1 })
        {
            void Sleeve(float x0, float x1, float y0, float y1, float d, int c) =>
                b.Turn(side > 0 ? x0 : -x1, side > 0 ? x1 : -x0, y0, y1, -d, d, c, 0, 0, side * 20, px: side * 3.4f, py: 4.6f, pz: 0);
            Sleeve(3.4f, 6.2f, -3.6f, 4.6f, 2.2f, m);
            if (open) Sleeve(3.2f, 6.8f, -4.2f, -0.4f, 2.6f, m);                                     // weite Ärmel der Schaube
            Sleeve(3.2f, open ? 6.95f : 6.4f, -4.8f, -3.5f, open ? 2.75f : 2.4f, fur || open || g.Has(Trimming.Hooded) ? s : m);
        }
        if (open)
        {
            b.Box(-0.8f, 0.8f, low, 4.6f, front - 0.5f, front + 0.05f, F.Dark);
            b.Pair(0.8f, fur ? 2.2f : 1.6f, low, 4.8f, front - 0.4f, front + 0.35f, s);                // der Besatz vorn herunter
        }
        else b.Box(-0.3f, 0.3f, low, 4.4f, front - 0.4f, front + 0.12f, F.Dark);
        if (g.Has(Trimming.Buttons)) for (float y = shortCoat ? -3.4f : -5.6f; y < 4; y += 1.9f) b.Box(0.5f, 1.3f, y, y + 0.8f, front - 0.2f, front + 0.45f, t);
        if (g.Has(Trimming.Belted))
        {
            b.Box(-4.15f, 4.15f, -1.7f, -0.6f, -3.0f, 3.05f, t);
            b.Box(-0.8f, 0.8f, -1.9f, -0.4f, 2.95f, 3.5f, Cloth(fur ? Fab.Bone : Fab.Bronze));
        }
        if (g.Has(Trimming.Collar) || open)
        {
            b.Ring(-2.4f, 2.4f, 4.6f, 5.9f, -2.1f, 1.9f, 0.7f, s);
            b.TurnPair(0.6f, 3.0f, 3.4f, 5.4f, 2.2f, 3.1f, s, 0, 0, 26);
        }
        if (g.Has(Trimming.Hooded))
        {
            b.Box(-2.9f, 2.9f, 1.4f, 5.2f, -4.6f, -2.6f, m);                                            // Kapuze auf dem Rücken
            b.Box(-1.9f, 1.9f, 0.2f, 1.6f, -4.1f, -2.6f, m);
            b.Ring(-3.1f, 3.1f, 4.4f, 5.8f, -4.8f, 1.6f, 0.9f, s);
        }
        if (g.Key == "wool_jacket") b.Pair(1.4f, 3.4f, -2.6f, -2.1f, 2.7f, 3.1f, s);
        if (g.Key == "scholar_robe") b.Pair(3.0f, 3.5f, low, -1.0f, 2.8f, 3.2f, t);
    }

    // ---------------- Beine und Füße ----------------

    private static void LegsShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        bool tight = g.Has(Trimming.Tight), breeches = g.Has(Trimming.Short), flare = g.Has(Trimming.Pointed), parti = g.Has(Trimming.Parti);
        b.Ring(-3.8f, 3.8f, 3.4f, 4.6f, -2.4f, 2.4f, 0.8f, g.Key is "peasant_trousers" ? t : s);
        b.Box(-3.0f, 3.0f, 3.4f, 3.7f, -1.7f, 1.7f, F.Dark);
        foreach (int side in new[] { -1, 1 })
        {
            int c = parti && side > 0 ? s : m;
            void Leg(float x0, float x1, float y0, float y1, float d, int tile) => b.Box(side > 0 ? x0 : -x1, side > 0 ? x1 : -x0, y0, y1, -d, d, tile);
            float hip = tight ? 3.9f : 4.4f, puff = breeches ? 0.5f : 0;
            Leg(0.1f, hip, 1.0f, 3.4f, 2.3f, c);
            if (breeches)
            {
                Leg(0.3f, hip + puff, -2.6f, 1.4f, 2.9f, c);                                         // bauschig bis übers Knie
                foreach (float x in new[] { 1.0f, 2.3f, 3.6f }) Leg(x, x + 0.5f, -2.5f, 1.3f, 2.98f, s);
                Leg(0.6f, 4.2f, -3.6f, -2.6f, 2.2f, t);
                Leg(1.6f, 3.2f, -4.6f, -3.2f, 2.4f, t);
                continue;
            }
            float knee = tight ? 1.7f : 2.1f, shin = tight ? 1.5f : flare ? 2.7f : 1.95f;
            float inner = tight ? 0.7f : 0.7f, outer = tight ? 3.4f : 4.2f;
            Leg(inner, outer, -2.6f, 1.2f, knee, c);
            Leg(flare ? 0.3f : inner + 0.15f, flare ? 4.9f : outer - 0.15f, -6.0f, -2.6f, shin, c);
            if (tight) // mit angestricktem Fuß
            {
                b.Box(side * 2.05f - 1.2f, side * 2.05f + 1.2f, -7.0f, -5.9f, -1.5f, 3.0f, c);
                if (!parti) Leg(inner - 0.05f, outer + 0.05f, -1.4f, -1.0f, knee + 0.05f, s);
            }
            else Leg(flare ? 0.2f : inner, flare ? 5.0f : outer, -6.4f, -5.7f, shin + 0.12f, s);
            if (g.Has(Trimming.Laced)) for (int i = 0; i < 3; i++) Leg(outer - 0.1f, outer + 0.35f, -4.8f + i * 1.6f, -4.3f + i * 1.6f, 1.2f, t);
            if (g.Has(Trimming.Patched)) b.Box(side * 2.4f - 1.2f, side * 2.4f + 1.2f, -2.6f, 0, knee - 0.2f, knee + 0.25f, s);
        }
        if (g.Has(Trimming.Buttons)) b.Pair(1.0f, 1.7f, 2.0f, 2.7f, 2.3f, 2.75f, t);
        else
        {
            b.Box(-0.35f, 0.35f, 3.7f, 4.5f, 2.4f, 2.8f, t);
            b.Pair(0.3f, 0.75f, 2.2f, 3.8f, 2.4f, 2.8f, t);
        }
    }

    private static void SkirtShape(ArmorFormBuilder b, int m, int s)
    {
        b.Ring(-2.9f, 2.9f, 3.4f, 4.6f, -2.5f, 2.5f, 0.7f, s);
        b.Box(-2.2f, 2.2f, 3.4f, 3.8f, -1.8f, 1.8f, F.Dark);
        Flared(b, m, s, 3.8f, -4.6f, 2.8f, 5.0f);
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i) + 22.5f, 5.25f, -4.4f, 3.05f, 3.4f, 0.3f, 0.4f);   // Falten
        b.Box(-2.4f, 2.4f, -3.4f, 3.4f, -2.2f, 2.2f, m);
        b.Pair(0.3f, 0.9f, 0.6f, 3.8f, 2.6f, 3.1f, s);
    }

    private static void ShoeShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        bool curl = g.Has(Trimming.Pointed);
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 2.7f;
            int body = curl && side > 0 ? s : m, other = curl && side > 0 ? m : s;
            b.Box(c - 1.8f, c + 1.8f, -2.0f, -1.3f, -3.4f, 4.0f, curl ? Cloth(Fab.LeatherDark) : s);
            b.Box(c - 1.6f, c + 1.6f, -2.7f, -2.0f, -3.3f, -1.6f, s);                                 // Absatz
            b.Box(c - 1.7f, c + 1.7f, -1.3f, 0.9f, -3.2f, 2.6f, body);
            b.Box(c - 1.4f, c + 1.4f, -1.3f, 0.2f, 2.6f, 4.2f, body);
            b.Box(c - 1.7f, c + 1.7f, 0.9f, 2.0f, -3.2f, -0.6f, body, top: F.Dark);
            b.Box(c - 1.3f, c + 1.3f, 0.8f, 1.1f, -0.6f, 0.8f, F.Dark);
            if (curl)
            {
                b.Turn(c - 0.9f, c + 0.9f, -1.2f, 0, 4.0f, 6.4f, body, -22, 0, 0, px: c, py: -0.6f, pz: 4f); // die Spitze biegt sich hoch
                b.Turn(c - 0.55f, c + 0.55f, 0.4f, 2.8f, 5.8f, 6.6f, body, 10, 0, 0);
                Bell(b, c, 3.2f, 6.0f, t, 0.65f);
                b.Box(c - 1.85f, c + 1.85f, 1.3f, 2.1f, -3.4f, -0.4f, other, top: F.Dark);
            }
            else if (g.Has(Trimming.Buckle))
            {
                b.Box(c - 1.2f, c + 1.2f, 0.9f, 2.3f, 0.6f, 1.2f, body);                                // hohe Lasche
                b.Box(c - 1.8f, c + 1.8f, 0.7f, 1.2f, 1.0f, 2.2f, s);
                b.Box(c - 0.9f, c + 0.9f, 1.0f, 1.6f, 0.9f, 2.3f, t);
                b.Box(c - 0.4f, c + 0.4f, 1.2f, 1.7f, 1.3f, 1.9f, F.Dark);
            }
            else if (g.Has(Trimming.Laced)) for (int i = 0; i < 3; i++) b.Box(c - 1.0f, c + 1.0f, 0.8f, 1.2f, 0.9f + i * 0.7f, 1.3f + i * 0.7f, t);
            else b.Box(c - 1.8f, c + 1.8f, 0.7f, 1.25f, 0.8f, 1.8f, s);
        }
    }

    private static void BootShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        bool tall = g.Has(Trimming.Long), fur = g.Has(Trimming.FurTrim);
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 2.7f, top = tall ? 6.0f : 2.8f;
            b.Box(c - 1.9f, c + 1.9f, -4.6f, -3.8f, -2.4f, 4.4f, t == m ? s : fur ? t : Cloth(Fab.LeatherDark));
            b.Box(c - 1.9f, c + 1.9f, -5.2f, -4.6f, -2.4f, -0.8f, Cloth(Fab.LeatherBlack));
            b.Box(c - 1.8f, c + 1.8f, -3.8f, -1.8f, -2.2f, 3.0f, fur ? Cloth(Fab.LeatherTan) : m);
            b.Box(c - 1.5f, c + 1.5f, -3.8f, -2.4f, 3.0f, 4.6f, g.Key == "work_boots" ? t : fur ? Cloth(Fab.LeatherTan) : m);
            b.Box(c - 1.75f, c + 1.75f, -1.8f, top, -2.1f, 1.7f, m);
            if (g.Has(Trimming.Cuff)) b.Ring(c - 2.3f, c + 2.3f, top - 1.8f, top + 0.4f, -2.7f, 2.3f, 0.7f, s);
            else b.Ring(c - 2.0f, c + 2.0f, top - (fur ? 0.8f : 0.2f), top + 0.7f, -2.4f, 2.0f, 0.65f, s);
            b.Box(c - 1.3f, c + 1.3f, top, top + 0.25f, -1.7f, 1.3f, F.Dark);
            if (g.Has(Trimming.Laced)) for (int i = 0; i < (tall ? 4 : 3); i++) b.Turn(c - 1.3f, c + 1.3f, -1.4f + i * 1.5f, -1.0f + i * 1.5f, 1.6f, 2.05f, fur ? t : s, 0, 0, i % 2 == 0 ? 14 : -14);
            if (g.Has(Trimming.Buckle))
            {
                b.Box(c - 1.9f, c + 1.9f, -1.6f, -0.8f, -2.25f, 1.85f, s);
                b.Box(c - 0.7f, c + 0.7f, -1.8f, -0.6f, 1.8f, 2.25f, t);
            }
        }
    }

    /// <summary>Socken: gestrickter Schaft mit Rippenbund, Ferse und Spitze im Ton des Bunds.</summary>
    private static void SockShape(ArmorFormBuilder b, int m, int s)
    {
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 2.7f;
            b.Box(c - 1.5f, c + 1.5f, -4.4f, -1.9f, -1.8f, 2.6f, m);
            b.Box(c - 1.25f, c + 1.25f, -4.3f, -2.4f, 2.6f, 4.2f, s);                                // Spitze
            b.Box(c - 1.3f, c + 1.3f, -4.3f, -2.3f, -2.4f, -1.8f, s);                                // Ferse
            b.Box(c - 1.4f, c + 1.4f, -1.9f, 2.6f, -1.8f, 1.2f, m);
            b.Ring(c - 1.65f, c + 1.65f, 2.6f, 4.6f, -2.05f, 1.45f, 0.55f, s);
            b.Box(c - 1.1f, c + 1.1f, 2.6f, 3.0f, -1.5f, 0.9f, F.Dark);
        }
    }

    private static void ClogShape(ArmorFormBuilder b, int m, int s, int t)
    {
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 2.8f;
            b.Box(c - 1.9f, c + 1.9f, -2.2f, 0.4f, -3.6f, 3.4f, m);
            b.Box(c - 1.7f, c + 1.7f, 0.4f, 1.5f, -0.2f, 3.0f, m);                                    // die gewölbte Kappe
            b.Box(c - 1.9f, c + 1.9f, 0.4f, 1.3f, -3.6f, -2.8f, m);
            b.Box(c - 1.9f, c - 1.3f, 0.4f, 1.0f, -2.9f, -0.1f, m);
            b.Box(c + 1.3f, c + 1.9f, 0.4f, 1.0f, -2.9f, -0.1f, m);
            b.Turn(c - 1.2f, c + 1.2f, -1.2f, 1.2f, 3.0f, 5.2f, m, -24, 0, 0);                           // aufgebogene Spitze
            b.Box(c - 1.3f, c + 1.3f, 0.3f, 0.7f, -2.8f, -0.2f, t);                                      // Stroh im Schuh
            b.Box(c - 1.8f, c + 1.8f, -2.9f, -2.2f, -3.4f, -1.6f, s);
            b.Box(c - 1.7f, c + 1.7f, -2.9f, -2.2f, 0.4f, 2.6f, s);
            b.Box(c - 1.0f, c + 1.0f, 1.45f, 1.75f, 1.0f, 1.5f, s);                                      // eingebrannter Streifen
        }
    }

    private static void CuffsShape(ArmorFormBuilder b, int m, int s)
    {
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 3.2f;
            b.Ring(c - 2.2f, c + 2.2f, -2.0f, 1.8f, -2.0f, 2.0f, 0.5f, m);
            b.Box(c - 1.7f, c + 1.7f, -1.7f, -1.3f, -1.5f, 1.5f, F.Dark);
            b.Ring(c - 2.45f, c + 2.45f, 1.4f, 2.4f, -2.25f, 2.25f, 0.6f, s);
            b.Ring(c - 2.35f, c + 2.35f, -2.4f, -1.7f, -2.15f, 2.15f, 0.5f, s);
            for (int i = 0; i < 2; i++) b.Turn(c - 0.9f, c + 0.9f, -0.9f + i * 1.2f, -0.55f + i * 1.2f, 1.95f, 2.3f, s, 0, 0, i == 0 ? 20 : -20);
        }
    }

    // ---------------- Schulter ----------------

    private static void CloakShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        bool fur = g.Has(Trimming.FurTrim);
        float low = g.Has(Trimming.Short) ? -4.2f : -7.4f;
        b.Box(-3.4f, 3.4f, 3.2f, 4.4f, -2.2f, 2.0f, m);
        b.Box(-1.3f, 1.3f, 4.4f, 4.7f, -0.9f, 0.9f, F.Dark);
        b.Box(-3.8f, 3.8f, -1.0f, 3.2f, -2.7f, -1.8f, m);
        b.Box(-4.6f, 4.6f, low, -1.0f, -3.2f, -2.2f, m);
        foreach (float x in new[] { -3.0f, -1.0f, 1.0f, 3.0f }) b.Box(x - 0.4f, x + 0.4f, low + 0.1f, 2.4f, -3.55f, -3.1f, m);   // Falten
        b.Box(-4.7f, 4.7f, low - 0.6f, low + (fur ? 0.8f : 0.2f), -3.75f, -2.1f, s);
        b.Pair(2.5f, 3.9f, -1.8f, 3.2f, -1.8f, 1.9f, m);
        b.Pair(2.8f, 4.7f, low, -1.8f, -2.3f, 1.5f, m);
        b.Pair(2.7f, 4.8f, low - 0.6f, low + (fur ? 0.8f : 0.2f), -2.4f, 1.65f, s);
        b.Pair(2.1f, 3.0f, low, 3.4f, 1.5f, 2.15f, fur ? s : m);
        if (fur)
        {
            b.Box(-4.6f, 4.6f, 2.0f, 4.6f, -3.6f, -1.8f, s);                                             // breiter Pelzkragen mit dunklen Schwänzchen
            b.Pair(2.0f, 4.7f, 2.2f, 4.7f, -1.8f, 2.5f, s);
            foreach (var (x, y) in new[] { (-3.2f, 2.6f), (-1.1f, 3.4f), (1.1f, 2.6f), (3.2f, 3.4f) }) b.Box(x - 0.25f, x + 0.25f, y, y + 0.8f, -3.75f, -3.5f, F.Dark);
            foreach (float y in new[] { 2.8f, 3.6f }) b.Pair(2.6f + (y - 2.8f), 3.0f + (y - 2.8f), y, y + 0.7f, 2.45f, 2.7f, F.Dark);
        }
        else b.Ring(-1.9f, 1.9f, 4.4f, 5.1f, -1.5f, 1.5f, 0.6f, s);
        if (g.Has(Trimming.Hooded))
        {
            b.Box(-2.8f, 2.8f, 1.4f, 4.8f, -4.6f, -2.6f, m);
            b.Box(-1.6f, 1.6f, -0.2f, 1.6f, -4.2f, -2.7f, m);
            b.Box(-3.0f, 3.0f, 4.4f, 5.6f, -4.8f, -1.6f, s);
        }
        b.Box(-2.4f, 2.4f, 3.3f, 3.8f, 2.0f, 2.3f, s);
        b.Turn(-0.8f, 0.8f, 2.8f, 4.4f, 2.2f, 2.8f, t, 0, 0, 45);
    }

    private static void SashShape(ArmorFormBuilder b, int m, int s, int t)
    {
        foreach (var (z0, z1) in new[] { (2.0f, 2.7f), (-2.7f, -2.0f) })
        {
            b.Turn(-1.4f, 1.4f, -6.2f, 6.2f, z0, z1, m, 0, 0, 34);
            b.Turn(-1.55f, -1.15f, -6.2f, 6.2f, z0 - 0.05f, z1 + 0.05f, s, 0, 0, 34, px: 0, py: 0, pz: 0);
            b.Turn(1.15f, 1.55f, -6.2f, 6.2f, z0 - 0.05f, z1 + 0.05f, s, 0, 0, 34, px: 0, py: 0, pz: 0);
        }
        b.Turn(-4.8f, -2.1f, 4.6f, 5.4f, -2.6f, 2.6f, m, 0, 0, 34);
        b.Box(2.4f, 4.6f, -5.6f, -4.0f, -2.6f, 2.8f, m);
        b.Box(2.6f, 4.4f, -5.8f, -3.8f, 2.6f, 3.4f, t);                                                    // Rosette
        b.Box(2.2f, 3.4f, -9.2f, -5.4f, 2.2f, 2.8f, m);
        b.Box(3.6f, 4.8f, -8.4f, -5.4f, 1.9f, 2.5f, m);
        b.Box(2.1f, 3.5f, -9.8f, -9.0f, 2.1f, 2.9f, s);
        b.Box(3.5f, 4.9f, -9.0f, -8.2f, 1.8f, 2.6f, s);
    }

    private static void RuffShape(ArmorFormBuilder b, int m, int s)
    {
        for (int i = 0; i < 24; i++) // stehende Falten rundum
        {
            float a = i * 15 * MathF.PI / 180, x = MathF.Sin(a) * 3.6f, z = MathF.Cos(a) * 3.6f;
            b.Turn(x - 0.32f, x + 0.32f, -1.1f, 1.1f, z - 1.6f, z + 1.6f, i % 2 == 0 ? m : s, 0, i * 15, i % 2 == 0 ? 20 : -20);
        }
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 2.4f, -1.3f, 2.4f, 1.3f, 1.05f, 0.5f);
    }

    private static void BibShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Box(-2.4f, 2.4f, 0.4f, 4.4f, -0.4f, 0.5f, m);
        b.Box(-3.9f, 3.9f, -6.0f, 0.6f, -0.5f, 0.6f, m);
        b.Box(-3.6f, 3.6f, -6.6f, -5.8f, -0.45f, 0.55f, m);
        b.Box(-2.6f, 2.6f, 4.0f, 4.7f, -0.5f, 0.65f, s);
        b.Box(-4.1f, 4.1f, 0, 0.8f, -0.65f, 0.75f, s);                                                    // Bund
        b.TurnPair(1.7f, 2.3f, 4.2f, 7.4f, -0.3f, 0.3f, s, 0, 0, 12, py: 4.2f);                             // Halsriemen
        b.Box(-1.6f, 1.6f, 7.0f, 7.6f, -0.3f, 0.3f, s);
        b.Box(-1.8f, 1.8f, -3.8f, -1.2f, 0.5f, 1.0f, s);                                                  // Tasche
        b.Box(-1.8f, 1.8f, -1.5f, -1.1f, 0.6f, 1.15f, m);
        b.Pair(1.4f, 2.0f, 3.4f, 4.0f, 0.4f, 0.9f, t);
        b.Pair(1.3f, 1.7f, -1.9f, -1.5f, 0.9f, 1.2f, t);
        b.Pair(3.9f, 5.6f, 0.1f, 0.6f, -0.3f, 0.2f, s);
    }

    private static void ScarfShape(ArmorFormBuilder b, int m, int s)
    {
        for (int k = 0; k < 2; k++)
            for (int i = 0; i < 8; i++)
                b.Facet(m, ArmorFormBuilder.Eighth(i), 4.0f - k * 0.3f, 0.6f + k * 1.5f, 3.7f - k * 0.3f, 2.3f + k * 1.5f, 1.65f, 1.1f);
        foreach (var (x, z, low) in new[] { (-1.9f, 3.5f, -7.0f), (0.9f, 3.9f, -5.2f) })
        {
            b.Box(x - 1.2f, x + 1.2f, low, 1.6f, z - 0.4f, z + 0.4f, m);
            foreach (float y in new[] { low + 0.8f, low + 2.2f }) b.Box(x - 1.25f, x + 1.25f, y, y + 0.7f, z - 0.45f, z + 0.45f, s);
            for (int i = 0; i < 4; i++) b.Box(x - 1.1f + i * 0.62f, x - 0.8f + i * 0.62f, low - 1.0f, low + 0.1f, z - 0.2f, z + 0.2f, s);
        }
    }

    private static void KerchiefShape(ArmorFormBuilder b, int m, int s)
    {
        for (int i = 0; i < 8; i++) b.Facet(m, ArmorFormBuilder.Eighth(i), 3.5f, 0.4f, 3.0f, 1.9f, 1.35f, 0.8f);
        b.Box(-3.8f, 3.8f, -0.8f, 0.8f, -4.0f, -3.3f, m);                                                  // das Dreieck im Nacken
        b.Box(-2.6f, 2.6f, -2.2f, -0.8f, -4.1f, -3.4f, m);
        b.Box(-1.3f, 1.3f, -3.4f, -2.2f, -4.2f, -3.5f, m);
        b.TurnPair(1.4f, 4.2f, -1.6f, -1.1f, -4.35f, -3.6f, s, 0, 0, 44);
        b.Box(-0.8f, 0.8f, 0.2f, 1.6f, 3.0f, 4.2f, s);
        b.TurnPair(0.3f, 1.5f, -3.0f, 0.6f, 3.3f, 3.9f, m, 0, 0, 18, py: 0.6f);
    }

    private static void PointsShape(ArmorFormBuilder b, int m, int s, int t)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = ArmorFormBuilder.Eighth(i);
            int c = i % 2 == 0 ? m : s;
            b.Facet(s, a, 2.6f, 1.6f, 2.4f, 2.7f, 1.1f, 0.6f);
            b.Facet(c, a, 4.4f, 0.2f, 2.5f, 1.9f, 1.75f, 0.5f);
            b.Facet(c, a, 5.6f, -1.2f, 4.3f, 0.35f, 1.1f, 0.45f);
            b.Facet(c, a, 6.2f, -2.4f, 5.5f, -1.0f, 0.55f, 0.4f);
            Bell(b, MathF.Sin(a * MathF.PI / 180) * 6.2f, -2.8f, MathF.Cos(a * MathF.PI / 180) * 6.2f, t, 0.6f);
        }
    }

    private static void ShawlShape(ArmorFormBuilder b, int m, int s)
    {
        b.Box(-5.0f, 5.0f, 1.0f, 3.6f, -2.8f, -1.9f, m);
        b.Box(-3.8f, 3.8f, -1.2f, 1.0f, -3.0f, -2.1f, m);
        b.Box(-2.4f, 2.4f, -3.2f, -1.2f, -3.2f, -2.3f, m);
        b.Box(-1.0f, 1.0f, -4.8f, -3.2f, -3.3f, -2.4f, m);
        b.Pair(2.2f, 5.0f, 1.2f, 3.8f, -1.9f, 1.8f, m);
        b.TurnPair(0.5f, 3.4f, 0, 3.6f, 1.7f, 2.4f, m, 0, 0, 34);
        b.TurnPair(0.2f, 1.7f, -4.0f, 0.4f, 2.0f, 2.6f, m, 0, 0, 10, py: 0.4f);
        b.Box(-0.8f, 0.8f, -0.3f, 1.1f, 2.1f, 3.0f, s);                                                      // vorn geknotet
        b.TurnPair(0.6f, 5.4f, -1.7f, -1.2f, -3.35f, -2.2f, s, 0, 0, 42);                                    // Saum am Dreieck
        for (int i = 0; i < 5; i++) b.Pair(0.6f + i * 0.9f, 0.9f + i * 0.9f, -4.8f + i * 1.05f, -3.8f + i * 1.05f, -3.0f, -2.6f, s); // Fransen
    }

    // ---------------- Gürtel ----------------

    /// <summary>Ein Band, zum Oval gelegt: acht Platten, vorn und hinten breiter.</summary>
    private static void Loop(ArmorFormBuilder b, int tile, float y0, float y1, float rx, float rz, float thick)
    {
        b.Box(-rx * 0.62f, rx * 0.62f, y0, y1, rz - thick, rz, tile);
        b.Box(-rx * 0.62f, rx * 0.62f, y0, y1, -rz, -rz + thick, tile);
        b.Pair(rx - thick, rx, y0, y1, -rz * 0.48f, rz * 0.48f, tile);
        float dx = rx * 0.38f, dz = rz * 0.52f, len = MathF.Sqrt(dx * dx + dz * dz) + thick * 0.5f, a = MathF.Atan2(dz, dx) * 180 / MathF.PI;
        float cx = rx * 0.81f - thick * 0.35f, cz = rz * 0.74f - thick * 0.35f;
        b.TurnPair(cx - len / 2, cx + len / 2, y0 + 0.03f, y1 - 0.03f, cz - thick / 2, cz + thick / 2, tile, 0, a, 0);
        b.TurnPair(cx - len / 2, cx + len / 2, y0 + 0.03f, y1 - 0.03f, -cz - thick / 2, -cz + thick / 2, tile, 0, -a, 0);
    }

    private static void BuckleOn(ArmorFormBuilder b, float x, float half, float high, float z, int metal)
    {
        b.Box(x - half, x + half, high - 0.4f, high, z, z + 0.6f, metal);
        b.Box(x - half, x + half, -high, -high + 0.4f, z, z + 0.6f, metal);
        b.Box(x - half, x - half + 0.45f, -high + 0.4f, high - 0.4f, z, z + 0.6f, metal);
        b.Box(x + half - 0.45f, x + half, -high + 0.4f, high - 0.4f, z, z + 0.6f, metal);
        b.Box(x - half + 0.2f, x + half, -0.18f, 0.18f, z + 0.2f, z + 0.8f, metal);
    }

    private static void BeltShape(ArmorFormBuilder b, Garb g, int m, int s, int t)
    {
        float high = g.Has(Trimming.Wide) ? 1.7f : 1.0f;
        Loop(b, m, -high, high, 5.6f, 4.2f, 0.7f);
        if (g.Has(Trimming.Wide))
        {
            foreach (float y in new[] { -1.4f, 1.0f }) Loop(b, s, y, y + 0.4f, 5.75f, 4.35f, 0.5f);
            foreach (float x in new[] { -1.2f, 1.2f }) BuckleOn(b, x, 0.95f, 1.5f, 4.2f, t);
            foreach (float x in new[] { 2.8f }) b.Pair(x - 0.3f, x + 0.3f, -0.4f, 0.4f, 4.15f, 4.55f, t);
            return;
        }
        BuckleOn(b, 0, 1.4f, 1.4f, 4.2f, t);
        b.Turn(1.6f, 2.9f, -4.6f, 0.4f, 4.1f, 4.7f, m, 0, 0, 8, py: 0.4f, px: 2.2f);                          // das Ende hängt herab
        b.Turn(1.75f, 2.75f, -5.2f, -4.4f, 4.15f, 4.75f, t, 0, 0, 8, py: 0.4f, px: 2.2f);
        if (!g.Has(Trimming.Pouches)) return;
        foreach (int side in new[] { -1, 1 })                                                               // Geldkatzen mit Klappe und Knopf
        {
            float c = side * 3.9f;
            b.Box(c - 1.4f, c + 1.4f, -3.4f, -0.4f, 2.8f, 5.0f, s);
            b.Box(c - 1.5f, c + 1.5f, -1.6f, 0.2f, 2.7f, 5.2f, m);
            b.Box(c - 0.35f, c + 0.35f, -1.9f, -1.2f, 5.1f, 5.6f, t);
        }
    }

    private static void ClothBeltShape(ArmorFormBuilder b, int m, int s)
    {
        Loop(b, m, -1.7f, 1.7f, 5.4f, 4.2f, 0.8f);
        foreach (float y in new[] { -0.8f, 0.5f }) Loop(b, s, y, y + 0.25f, 5.5f, 4.3f, 0.5f);
        b.Box(2.2f, 4.0f, -1.2f, 1.2f, 3.8f, 5.0f, m);
        b.Turn(1.8f, 3.2f, -6.6f, -0.6f, 4.2f, 4.8f, m, 0, 0, -8, py: -0.6f);
        b.Turn(3.2f, 4.6f, -5.4f, -0.6f, 3.9f, 4.5f, m, 0, 0, 10, py: -0.6f);
        b.Turn(1.7f, 3.3f, -7.2f, -6.4f, 4.1f, 4.9f, s, 0, 0, -8, py: -0.6f, px: 2.5f);
        b.Turn(3.1f, 4.7f, -6.0f, -5.2f, 3.8f, 4.6f, s, 0, 0, 10, py: -0.6f, px: 3.9f);
    }

    private static void RopeShape(ArmorFormBuilder b, int m, int t)
    {
        Loop(b, m, -0.6f, 0.6f, 5.0f, 4.0f, 1.0f);
        for (int i = 0; i < 9; i++) b.Turn(-3.4f + i * 0.8f, -3.15f + i * 0.8f, -0.7f, 0.7f, 3.5f, 4.15f, t, 0, 0, 24); // der Schlag des Seils
        b.Box(0.2f, 1.9f, -0.9f, 0.9f, 3.4f, 4.9f, m);
        foreach (var (x, low) in new[] { (0.5f, -6.4f), (1.7f, -5.2f) })
        {
            b.Box(x - 0.4f, x + 0.4f, low, -0.6f, 4.0f, 4.8f, m);
            b.Box(x - 0.65f, x + 0.65f, low + 0.4f, low + 1.4f, 3.75f, 5.05f, m);
            b.Box(x - 0.55f, x + 0.55f, low - 1.0f, low, 3.85f, 4.95f, t);                                     // aufgedröselt
        }
    }

    private static void ApronShape(ArmorFormBuilder b, int m, int s)
    {
        Loop(b, s, 3.0f, 4.0f, 4.8f, 2.8f, 0.6f);
        b.Box(-3.6f, 3.6f, -5.4f, 3.6f, 2.5f, 3.1f, m);
        foreach (float x in new[] { -2.6f, -0.9f, 0.9f, 2.6f }) b.Box(x - 0.35f, x + 0.35f, -5.2f, 3.0f, 3.0f, 3.4f, m);  // Falten
        b.Box(-3.7f, 3.7f, -6.0f, -5.2f, 2.45f, 3.5f, s);
        b.Box(-3.65f, 3.65f, -4.4f, -4.0f, 2.45f, 3.45f, s);
        b.Box(-0.8f, 0.8f, 2.8f, 4.2f, -3.6f, -2.6f, s);                                                      // Schleife hinten
        b.TurnPair(0.6f, 2.6f, 3.0f, 4.2f, -3.5f, -2.9f, s, 0, 0, 16);
        b.TurnPair(0.3f, 0.9f, -0.6f, 3.0f, -3.4f, -3.0f, s, 0, 0, 10, py: 3.0f);
    }

    private static void ChainShape(ArmorFormBuilder b, int m, int s)
    {
        for (int i = 0; i < 14; i++)
        {
            float a = i * MathF.PI * 2 / 14, x = MathF.Sin(a) * 5.4f, z = MathF.Cos(a) * 4.2f, turn = MathF.Atan2(x / (5.4f * 5.4f), z / (4.2f * 4.2f)) * 180 / MathF.PI;
            bool plate = i % 2 == 0;
            b.Turn(x - (plate ? 1.0f : 0.9f), x + (plate ? 1.0f : 0.9f), plate ? -1.0f : -0.4f, plate ? 1.0f : 0.4f, z - 0.3f, z + 0.3f, m, 0, turn, 0);
            if (plate) b.Turn(x - 0.42f, x + 0.42f, -0.42f, 0.42f, z - 0.5f, z + 0.5f, s, 0, turn, 45);
        }
        for (int i = 0; i < 4; i++) b.Box(-0.35f, 0.35f, -2.2f - i * 1.0f, -1.4f - i * 1.0f, 4.0f + i % 2 * 0.1f, 4.5f + i % 2 * 0.1f, m);
        b.Turn(-0.7f, 0.7f, -6.2f, -4.8f, 3.95f, 4.65f, s, 0, 0, 45);
    }

    private static void CoinShape(ArmorFormBuilder b, int m, int t)
    {
        Loop(b, m, 0.8f, 2.6f, 5.4f, 4.0f, 0.7f);
        b.Box(-4.6f, 4.6f, -0.6f, 1.0f, 3.5f, 4.2f, m);
        b.Box(-3.3f, 3.3f, -2.0f, -0.6f, 3.6f, 4.3f, m);
        b.Box(-1.8f, 1.8f, -3.4f, -2.0f, 3.7f, 4.4f, m);
        b.Box(-0.7f, 0.7f, -4.4f, -3.4f, 3.7f, 4.4f, m);
        for (int i = 0; i < 6; i++) b.Pair(0.15f + i * 0.8f, 0.8f + i * 0.8f, -4.9f + i * 0.85f, -4.2f + i * 0.85f, 4.25f, 4.7f, t);
        for (int i = 0; i < 5; i++) b.Pair(0.3f + i * 0.9f, 0.9f + i * 0.9f, 1.0f, 1.7f, 4.0f, 4.5f, t);
        b.Box(4.4f, 6.2f, 0.6f, 2.6f, -0.9f, 0.9f, m);
        b.Turn(4.8f, 5.8f, -3.8f, 0.8f, -0.6f, 0.6f, m, 0, 0, 10);
    }

    // ---------------- Anstecker ----------------

    private static void EmblemShape(ArmorFormBuilder b, GarbCut cut, int m, int s, int t)
    {
        b.Turn(-3.4f, 3.4f, -0.2f, 0.2f, -0.9f, -0.5f, Cloth(Fab.Iron), 0, 0, 0);                              // die Nadel dahinter
        switch (cut)
        {
            case GarbCut.Fibula: // gebogener Bügel mit Spirale und Nadel
                b.Turn(-3.6f, -1.2f, 0.2f, 1.2f, -0.4f, 0.5f, m, 0, 0, 36);
                b.Box(-1.7f, 1.7f, 1.2f, 2.3f, -0.5f, 0.6f, m);
                b.Turn(1.2f, 3.6f, 0.2f, 1.2f, -0.4f, 0.5f, m, 0, 0, -36);
                for (int i = 0; i < 4; i++) b.Box(-4.4f + i * 0.45f, -4.1f + i * 0.45f, -0.9f, 0.7f, -0.8f, 0.8f, m);
                b.Box(3.2f, 4.2f, -0.8f, 0.8f, -0.8f, 0.6f, m);
                b.Box(-4.0f, 3.6f, -0.55f, -0.2f, -0.2f, 0.2f, m);
                b.Turn(-0.6f, 0.6f, 1.2f, 2.4f, 0.4f, 0.95f, s, 0, 0, 45);
                break;
            case GarbCut.Brooch:
                Octagon(b, 0, 0, 3.4f, -0.5f, 0.4f, m);
                Octagon(b, 0, 0, 1.9f, 0.2f, 1.2f, s);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * MathF.PI / 4;
                    b.Box(MathF.Sin(a) * 2.7f - 0.35f, MathF.Sin(a) * 2.7f + 0.35f, MathF.Cos(a) * 2.7f - 0.35f, MathF.Cos(a) * 2.7f + 0.35f, 0.2f, 0.85f, t);
                }
                break;
            case GarbCut.Star:
                for (int i = 0; i < 4; i++) b.Turn(-0.75f, 0.75f, -3.8f + i % 2 * 1.1f, 3.8f - i % 2 * 1.1f, -0.4f + i * 0.06f, 0.4f + i * 0.06f, m, 0, 0, i * 45);
                b.Turn(-1.4f, 1.4f, -1.4f, 1.4f, -0.3f, 0.75f, m, 0, 0, 22);
                b.Box(-0.6f, 0.6f, -0.6f, 0.6f, 0.5f, 1.1f, t);
                break;
            case GarbCut.Sun:
                for (int i = 0; i < 8; i++) b.Turn(-0.4f, 0.4f, 2.0f, 3.9f - i % 2 * 0.8f, -0.3f, 0.3f, m, 0, 0, i * 45, px: 0, py: 0, pz: 0);
                Octagon(b, 0, 0, 2.1f, -0.4f, 0.6f, m);
                Octagon(b, 0, 0, 1.3f, 0.4f, 0.95f, s);
                break;
            case GarbCut.Bird: // Falke mit ausgebreiteten Schwingen
                b.Box(-0.9f, 0.9f, -1.8f, 1.8f, -0.5f, 0.6f, m);
                b.Box(-0.7f, 0.7f, 1.8f, 3.0f, -0.4f, 0.6f, m);
                b.Box(0.5f, 1.3f, 2.0f, 2.5f, -0.2f, 0.4f, s);
                b.Box(0.05f, 0.45f, 2.4f, 2.75f, 0.5f, 0.75f, t);
                b.TurnPair(0.7f, 4.4f, 0.6f, 1.8f, -0.35f, 0.45f, m, 0, 0, 14);
                b.TurnPair(0.8f, 3.6f, -0.4f, 0.8f, -0.3f, 0.4f, s, 0, 0, 14);
                b.TurnPair(0.8f, 2.5f, -1.3f, -0.2f, -0.25f, 0.35f, m, 0, 0, 14);
                b.Turn(-1.1f, 1.1f, -3.4f, -1.6f, -0.35f, 0.4f, m, 0, 0, 0);
                b.Pair(0.35f, 0.65f, -3.45f, -1.8f, 0.35f, 0.55f, s);
                break;
            case GarbCut.Lily:
                b.Box(-0.65f, 0.65f, -0.4f, 3.8f, -0.4f, 0.55f, m);
                b.Box(-0.35f, 0.35f, 3.6f, 4.3f, -0.3f, 0.45f, m);
                b.TurnPair(0.8f, 1.7f, -0.2f, 2.8f, -0.35f, 0.45f, m, 0, 0, -24);
                b.TurnPair(2.2f, 3.4f, 1.4f, 2.3f, -0.3f, 0.4f, m, 0, 0, -20);
                b.Box(-1.9f, 1.9f, -0.9f, -0.1f, -0.5f, 0.75f, s);
                b.TurnPair(0.3f, 1.0f, -2.6f, -0.7f, -0.35f, 0.45f, m, 0, 0, 24);
                b.Box(-0.45f, 0.45f, -3.2f, -0.7f, -0.4f, 0.5f, m);
                break;
            case GarbCut.Feather:
                b.Turn(-0.15f, 0.15f, -4.2f, 4.0f, -0.25f, 0.3f, s, 0, 0, -20);
                b.Turn(-1.1f, 0.9f, -1.8f, 3.4f, -0.15f, 0.15f, m, 0, 0, -20, px: 0, py: 0, pz: 0);
                b.Turn(-0.8f, 0.6f, 3.2f, 4.2f, -0.12f, 0.12f, m, 0, 0, -20, px: 0, py: 0, pz: 0);
                b.Turn(-0.7f, 0.6f, -2.6f, -1.7f, -0.12f, 0.12f, m, 0, 0, -20, px: 0, py: 0, pz: 0);
                b.Turn(-0.7f, 0.7f, -3.3f, -2.5f, -0.5f, 0.6f, t, 0, 0, -20, px: 0, py: 0, pz: 0);
                break;
            case GarbCut.Flower:
                for (int i = 0; i < 6; i++) b.Turn(-0.8f, 0.8f, 0.8f, 3.0f, -0.25f, 0.3f + i % 2 * 0.1f, m, 0, 0, i * 60, px: 0, py: 0, pz: 0);
                Octagon(b, 0, 0, 1.1f, -0.2f, 0.95f, s);
                b.Turn(-0.2f, 0.2f, -4.4f, -0.6f, -0.45f, -0.1f, t, 0, 0, 12, py: 0);
                b.Turn(0.4f, 1.9f, -3.4f, -2.6f, -0.4f, -0.1f, t, 0, 0, 30);
                break;
            case GarbCut.Anchor:
                b.Ring(-0.9f, 0.9f, 2.7f, 3.1f, -0.3f, 0.3f, 0.2f, m);
                b.Box(-1.0f, -0.5f, 3.0f, 4.1f, -0.3f, 0.3f, m);
                b.Box(0.5f, 1.0f, 3.0f, 4.1f, -0.3f, 0.3f, m);
                b.Box(-1.0f, 1.0f, 4.0f, 4.5f, -0.3f, 0.3f, m);
                b.Box(-0.5f, 0.5f, -3.6f, 2.9f, -0.4f, 0.45f, m);
                b.Box(-2.1f, 2.1f, 1.5f, 2.2f, -0.35f, 0.4f, s);
                b.TurnPair(0.3f, 3.0f, -3.4f, -2.5f, -0.35f, 0.4f, m, 0, 0, 28);
                b.TurnPair(2.5f, 3.2f, -2.6f, -0.6f, -0.3f, 0.35f, m, 0, 0, 0);
                b.TurnPair(2.0f, 3.7f, -1.5f, -0.9f, -0.35f, 0.42f, m, 0, 0, -24);
                break;
            default: // Siegel aus Wachs an zwei Bändern
                b.TurnPair(0.2f, 1.6f, -4.6f, 0, -0.35f, 0, s, 0, 0, 10, py: 0);
                Octagon(b, 0, 0.8f, 2.9f, -0.3f, 0.7f, m);
                b.Turn(-2.9f, 2.9f, -0.3f, 1.9f, -0.25f, 0.6f, m, 0, 0, 40);
                b.Turn(-1.2f, 1.2f, 0.35f, 1.25f, 0.5f, 1.0f, s, 0, 0, 45);                                     // Prägung
                b.Turn(-1.2f, 1.2f, 0.35f, 1.25f, 0.5f, 1.05f, s, 0, 0, -45);
                break;
        }
    }

    /// <summary>Der Falter als Anstecker: das Präparat, kleiner, auf einer kupfernen Nadel, die oben und unten herausschaut.</summary>
    private static List<ModelBox> ButterflyPin(int species)
    {
        int first = ContentPacks.Of(ContentId.Wildlife).FirstTile, copper = Wardrobe.Tile(Fab.Copper);
        var list = ButterflySpecimen(species, first).Select(b => ShrunkToMiddle(b, 0.86f)).ToList();
        list.Add(new ModelBox(2.6f, 7.7f, 6.3f, 13.4f, 8.1f, 6.7f, copper));
        list.Add(new ModelBox(13.0f, 7.4f, 6.0f, 13.9f, 8.4f, 7.0f, copper));
        list.Add(new ModelBox(2.0f, 7.75f, 6.35f, 2.7f, 8.05f, 6.65f, copper));
        list.Add(new ModelBox(7.55f, 7.4f, 6.6f, 8.45f, 8.5f, 7.6f, copper));
        return list;
    }
}
