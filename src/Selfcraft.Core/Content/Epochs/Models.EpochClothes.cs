using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;
using L = Selfcraft.Core.Content.Fashion;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der modernen Kleidung (<see cref="EpochClothes"/>) in der Hand, am Boden und im Symbol, gebaut wie die der Garderobe. Maße in Pixeln um die Mitte, vorn ist +Z.
/// Nähte und Taschen sitzen an denselben Stellen wie an der Figur (PlayerModel.Fashion*.cs).
/// </summary>
public static partial class Models
{
    private static List<ModelBox> FashionForm(Garb g)
    {
        var b = new ArmorFormBuilder();
        int m = Cloth(g.Main), s = Cloth(g.Second), t = Cloth(g.Trim);
        switch (g.Look)
        {
            case L.Tee or L.Pullover or L.Hoodie or L.Checked or L.Shirt: TopShape(b, g.Look, m, s, t); break;
            case L.Raincoat or L.WorkJacket or L.Puffer or L.Biker or L.Blazer or L.LabCoat: JacketShape(b, g.Look, m, s, t); break;
            case L.Jeans or L.Cargo or L.Dungarees or L.Shorts or L.Joggers or L.SuitTrousers: PantsShape(b, g.Look, m, s, t); break;
            case L.Sneakers: SneakerShape(b, m, s, t); break;
            case L.SafetyBoots: SafetyBootShape(b, m, s, t); break;
            case L.Wellingtons: WellingtonShape(b, m, s, t); break;
            case L.BallCap: BallCapShape(b, m, s, t); break;
            case L.Beanie: BeanieShape(b, m, s, t); break;
            case L.HardHat: HardHatShape(b, m, s, t); break;
            case L.EarDefenders: EarDefenderShape(b, m, s, t); break;
            case L.Sunglasses: ShadesShape(b, m, s); break;
            case L.SafetyGlasses: SafetyGlassesShape(b, m, s, t); break;
            case L.DustMask: DustMaskShape(b, m, s, t); break;
            case L.WorkGloves: WorkGloveShape(b, m, s, t); break;
            case L.HiVis: HiVisShape(b, m, s, t); break;
            default: TieShape(b, m, s); break;
        }
        return Finish(b);
    }

    /// <summary>Ein Ärmel, an der Schulter schräg angesetzt; gibt die Hilfe zurück, mit der auch Bund und Naht daran sitzen.</summary>
    private static System.Action<float, float, float, float, float, float, int> SleeveOf(ArmorFormBuilder b, int side, float lean = 20) =>
        (x0, x1, y0, y1, z0, z1, c) => b.Turn(side > 0 ? x0 : -x1, side > 0 ? x1 : -x0, y0, y1, z0, z1, c, 0, 0, side * lean, px: side * 3.4f, py: 4.6f, pz: 0);

    private static void CollarPoints(ArmorFormBuilder b, int tile, int inside, float z)
    {
        b.Ring(-1.9f, 1.9f, 4.7f, 5.7f, -1.7f, 1.6f, 0.45f, tile);
        b.Box(-1.4f, 1.4f, 4.6f, 5.35f, -1.25f, 1.15f, inside);
        b.TurnPair(0.25f, 1.75f, 3.5f, 5.3f, z - 0.55f, z + 0.15f, tile, -14, 0, 24);
    }

    private static void TopShape(ArmorFormBuilder b, L look, int m, int s, int t)
    {
        bool tee = look == L.Tee, knit = look is L.Pullover or L.Hoodie, shirt = look is L.Checked or L.Shirt;
        float hem = knit ? -4.4f : -5.0f;
        b.Box(-3.45f, 3.45f, hem, -0.6f, -2.3f, 2.3f, m);
        b.Box(-3.75f, 3.75f, -0.7f, 3.5f, -2.6f, 2.6f, m);
        b.Box(-3.4f, 3.4f, 3.4f, 4.75f, -2.15f, 2.15f, m);
        foreach (int side in new[] { -1, 1 })
        {
            var arm = SleeveOf(b, side, tee ? 26 : 20);
            if (tee)
            {
                arm(3.2f, 5.9f, 1.3f, 4.7f, -2.0f, 2.0f, m);
                arm(3.1f, 6.0f, 1.0f, 1.55f, -2.1f, 2.1f, s);
                continue;
            }
            arm(3.3f, 5.8f, -3.4f, 4.7f, -1.85f, 1.85f, m);
            if (knit)
            {
                arm(3.2f, 5.95f, -3.7f, -2.7f, -1.98f, 1.98f, m);
                arm(3.5f, 5.6f, -4.8f, -3.6f, -1.6f, 1.6f, s);
            }
            else
            {
                arm(3.15f, 5.95f, -4.4f, -3.2f, -2.0f, 2.0f, m);
                arm(3.1f, 6.0f, -4.5f, -4.2f, -2.05f, 2.05f, s);
                arm(5.9f, 6.15f, -3.95f, -3.6f, -0.2f, 0.2f, t);
            }
        }
        switch (look)
        {
            case L.Tee:
                b.Ring(-1.75f, 1.75f, 4.5f, 5.1f, -1.55f, 1.55f, 0.45f, s);
                b.Box(-1.3f, 1.3f, 4.6f, 4.9f, -1.1f, 1.1f, F.Dark);
                b.Box(-3.52f, 3.52f, hem - 0.05f, hem + 0.35f, -2.37f, 2.37f, s);
                foreach (var (y, w) in new[] { (0.5f, 1.7f), (0.95f, 1.25f), (1.4f, 0.8f), (1.85f, 0.35f) }) b.Box(-w - 0.25f, w - 0.25f, y, y + 0.46f, 2.5f, 2.72f, s); // Berg
                b.Box(0.75f, 1.55f, 1.7f, 2.5f, 2.5f, 2.7f, Cloth(Fab.HiVisOrange)); // Sonne
                b.Box(-2.0f, 2.0f, -0.05f, 0.15f, 2.5f, 2.7f, s);
                break;
            case L.Pullover:
                b.Ring(-1.95f, 1.95f, 4.4f, 5.6f, -1.75f, 1.75f, 0.6f, s);
                b.Box(-1.4f, 1.4f, 4.5f, 5.1f, -1.2f, 1.2f, F.Dark);
                b.Box(-3.3f, 3.3f, hem - 1.0f, hem + 0.1f, -2.15f, 2.15f, s);
                b.Box(-3.82f, 3.82f, 0.45f, 0.75f, -2.67f, 2.67f, s); // Borte
                b.Box(-3.82f, 3.82f, 2.65f, 2.95f, -2.67f, 2.67f, s);
                for (int i = -3; i <= 3; i++) foreach (float z in new[] { -2.7f, 2.5f })
                {
                    b.Box(i * 1.05f - 0.2f, i * 1.05f + 0.2f, 1.2f, 2.2f, z, z + 0.2f, s);
                    b.Box(i * 1.05f - 0.42f, i * 1.05f + 0.42f, 1.5f, 1.9f, z - 0.01f, z + 0.21f, s);
                }
                break;
            case L.Hoodie:
                b.Box(-3.3f, 3.3f, hem - 1.0f, hem + 0.1f, -2.15f, 2.15f, s);
                b.Box(-2.7f, 2.7f, -4.0f, -2.0f, 2.2f, 2.65f, m); // Bauchtasche
                b.TurnPair(1.5f, 2.75f, -2.4f, -0.9f, 2.15f, 2.62f, m, 0, 0, 34);
                b.Box(-1.8f, 1.8f, -2.1f, -0.9f, 2.2f, 2.65f, m);
                b.Box(-1.8f, 1.8f, -1.05f, -0.75f, 2.2f, 2.75f, s);
                b.TurnPair(2.2f, 2.45f, -2.6f, -0.8f, 2.3f, 2.78f, s, 0, 0, 34);
                b.Box(-2.8f, 2.8f, 2.6f, 5.4f, -4.3f, -2.0f, m); // Kapuze
                b.Box(-2.1f, 2.1f, 1.2f, 2.7f, -3.9f, -2.3f, m);
                b.Box(-0.12f, 0.12f, 1.3f, 5.3f, -4.42f, -4.2f, s);
                b.Ring(-2.5f, 2.5f, 4.4f, 5.9f, -3.7f, 1.7f, 0.7f, m);
                b.Box(-1.9f, 1.9f, 4.4f, 5.0f, -3.1f, 1.1f, F.Dark);
                b.TurnPair(0.1f, 1.5f, 3.6f, 5.3f, 1.6f, 2.55f, m, -10, 0, 30);
                b.Box(0.55f, 0.8f, 0.9f, 4.0f, 2.6f, 2.85f, t); // Kordeln, eine länger
                b.Box(-0.8f, -0.55f, 0.3f, 4.0f, 2.6f, 2.85f, t);
                b.Box(0.48f, 0.87f, 0.5f, 1.0f, 2.55f, 2.9f, s);
                b.Box(-0.87f, -0.48f, -0.1f, 0.4f, 2.55f, 2.9f, s);
                break;
            default:
                CollarPoints(b, m, F.Dark, 2.5f);
                b.Box(-0.5f, 0.5f, hem, 4.5f, 2.2f, 2.78f, m);
                b.Box(-0.56f, -0.44f, hem, 4.0f, 2.2f, 2.82f, s);
                for (float y = -4.2f; y < 4; y += 1.6f) b.Box(-0.2f, 0.2f, y, y + 0.4f, 2.6f, 2.95f, t);
                b.Pair(2.0f, 3.5f, hem - 0.01f, hem + 0.3f, -2.36f, 2.36f, s);
                foreach (int side in look == L.Checked ? new[] { -1, 1 } : [-1])
                {
                    float x0 = side > 0 ? 1.1f : -3.0f, x1 = side > 0 ? 3.0f : -1.1f;
                    b.Box(x0, x1, 0.3f, 2.3f, 2.5f, 2.75f, m);
                    b.Box(x0 - 0.05f, x1 + 0.05f, 1.9f, 2.55f, 2.5f, 2.88f, s);
                    if (look == L.Checked) b.Box((x0 + x1) / 2 - 0.18f, (x0 + x1) / 2 + 0.18f, 2.0f, 2.35f, 2.7f, 3.0f, t);
                }
                break;
        }
    }

    private static void JacketShape(ArmorFormBuilder b, L look, int m, int s, int t)
    {
        bool puffer = look == L.Puffer, longCoat = look == L.LabCoat;
        float low = look switch { L.Biker => -3.8f, L.Puffer => -4.8f, L.WorkJacket => -4.6f, L.LabCoat => -8.0f, _ => -5.6f };
        if (puffer)
            for (int i = 0; i < 7; i++) // Steppwülste
            {
                float y = low + i * 1.27f, w = 3.7f + (i > 3 ? 0.25f : i * 0.06f);
                b.Box(-w, w, y, y + 1.3f, -2.55f, 2.55f, s);
                b.Box(-w - 0.3f, w + 0.3f, y + 0.12f, y + 1.18f, -2.75f, 2.75f, m);
                b.Box(-w - 0.1f, w + 0.1f, y + 0.25f, y + 1.05f, -3.0f, 3.0f, m);
            }
        else
        {
            b.Box(-3.6f, 3.6f, low, -0.6f, -2.45f, 2.45f, m);
            b.Box(-3.85f, 3.85f, -0.7f, 3.5f, -2.75f, 2.75f, m);
            if (longCoat) b.Box(-3.95f, 3.95f, low, -3.4f, -2.7f, 2.7f, m);
        }
        b.Box(-3.55f, 3.55f, 3.3f, 4.8f, -2.3f, 2.3f, look is L.Raincoat ? s : look == L.WorkJacket ? t : m);
        foreach (int side in new[] { -1, 1 })
        {
            var arm = SleeveOf(b, side);
            if (puffer)
            {
                arm(3.6f, 6.0f, -4.0f, 4.6f, -1.8f, 1.8f, s);
                for (int i = 0; i < 6; i++) arm(3.3f, 6.35f, -3.5f + i * 1.38f, -2.3f + i * 1.38f, -2.15f, 2.15f, m);
                arm(3.5f, 6.1f, -4.6f, -3.8f, -1.9f, 1.9f, s);
                continue;
            }
            arm(3.4f, 6.0f, -3.9f, 4.7f, -2.0f, 2.0f, m);
            switch (look)
            {
                case L.Raincoat:
                    arm(3.3f, 6.1f, -4.6f, -3.6f, -2.12f, 2.12f, s);
                    arm(3.32f, 6.08f, 2.3f, 4.75f, -2.08f, 2.08f, s);
                    arm(3.3f, 6.1f, 1.9f, 2.3f, -2.1f, 2.1f, t);
                    arm(6.0f, 6.35f, -4.3f, -3.85f, -0.9f, 0.7f, m);
                    break;
                case L.WorkJacket:
                    arm(3.3f, 6.1f, -4.7f, -3.5f, -2.12f, 2.12f, s);
                    arm(3.32f, 6.08f, 2.7f, 4.75f, -2.08f, 2.08f, t);
                    arm(3.3f, 6.1f, 0.5f, 1.0f, -2.1f, 2.1f, Cloth(Fab.Reflex));
                    arm(5.0f, 6.12f, -2.2f, -0.1f, -2.12f, 0.4f, s);
                    break;
                case L.Biker:
                    arm(3.3f, 6.1f, -4.3f, -3.7f, -2.1f, 2.1f, s);
                    arm(6.0f, 6.15f, -3.8f, -0.9f, -0.5f, -0.1f, t);
                    arm(3.9f, 5.7f, 4.6f, 4.95f, -0.6f, 0.6f, s);
                    arm(5.0f, 5.35f, 4.9f, 5.05f, -0.2f, 0.2f, t);
                    break;
                case L.Blazer:
                    arm(3.38f, 6.02f, -4.2f, -3.7f, -2.02f, 2.02f, s);
                    arm(3.6f, 5.8f, -4.6f, -4.0f, -1.75f, 1.75f, Cloth(Fab.ClothWhite));
                    foreach (float y in new[] { -3.8f, -3.2f, -2.6f }) arm(5.95f, 6.15f, y, y + 0.35f, -1.1f, -0.7f, t);
                    break;
                default:
                    arm(3.36f, 6.04f, -4.3f, -3.6f, -2.04f, 2.04f, m);
                    break;
            }
        }
        switch (look)
        {
            case L.Raincoat:
                b.Box(-3.9f, 3.9f, 2.2f, 3.55f, -2.8f, 2.8f, s);
                b.Box(-3.92f, 3.92f, 1.75f, 2.2f, -2.82f, 2.82f, t);
                b.Box(-0.65f, 0.65f, low, 4.4f, 2.3f, 3.0f, s);
                for (float y = low + 0.7f; y < 4; y += 1.75f) b.Box(-0.22f, 0.22f, y, y + 0.45f, 2.9f, 3.12f, t);
                b.Box(-3.68f, 3.68f, low - 0.1f, low + 0.4f, -2.53f, 2.53f, s);
                b.TurnPair(1.9f, 2.7f, -4.2f, -1.5f, 2.3f, 2.65f, s, 0, 0, 20);
                b.TurnPair(2.2f, 2.4f, -4.0f, -1.7f, 2.3f, 2.72f, t, 0, 0, 20);
                b.Box(-2.8f, 2.8f, 2.4f, 5.5f, -4.5f, -2.2f, m); // Kapuze
                b.Box(-2.0f, 2.0f, 1.0f, 2.5f, -4.0f, -2.4f, m);
                b.Box(-0.12f, 0.12f, 1.1f, 5.4f, -4.62f, -4.4f, s);
                b.Ring(-2.55f, 2.55f, 4.4f, 6.1f, -3.9f, 1.9f, 0.65f, m);
                b.Box(-1.95f, 1.95f, 4.4f, 5.0f, -3.3f, 1.3f, s);
                break;
            case L.WorkJacket:
                b.Box(-3.9f, 3.9f, 2.3f, 3.55f, -2.8f, 2.8f, t);
                b.Box(-3.92f, 3.92f, 1.95f, 2.32f, -2.83f, 2.83f, Cloth(Fab.Reflex));
                b.Box(-3.72f, 3.72f, low - 0.1f, low + 0.9f, -2.55f, 2.55f, s);
                b.Box(-0.4f, 0.4f, low, 4.6f, 2.2f, 2.9f, s);
                b.Box(-0.13f, 0.13f, low, 4.6f, 2.3f, 3.0f, Cloth(Fab.Iron));
                b.Pair(0.9f, 3.1f, -0.5f, 1.6f, 2.6f, 2.98f, s);
                b.Pair(0.85f, 3.15f, 1.0f, 1.85f, 2.6f, 3.12f, m);
                b.Pair(1.7f, 2.3f, 1.1f, 1.35f, 3.0f, 3.2f, t);
                b.Pair(1.2f, 3.3f, -3.4f, -1.8f, 2.3f, 2.7f, s);
                b.Pair(1.15f, 3.35f, -2.1f, -1.6f, 2.3f, 2.85f, m);
                b.Box(-2.9f, -2.7f, 1.5f, 3.0f, 3.0f, 3.2f, Cloth(Fab.PlasticYellow)); // Bleistift
                b.Ring(-2.2f, 2.2f, 4.6f, 5.9f, -2.0f, 1.9f, 0.65f, s);
                b.Box(-1.6f, 1.6f, 4.6f, 5.0f, -1.4f, 1.3f, F.Dark);
                break;
            case L.Puffer:
                b.Box(-0.42f, 0.42f, low, 4.6f, 2.6f, 3.12f, s);
                b.Box(-0.14f, 0.14f, low, 4.6f, 2.7f, 3.22f, t);
                b.Box(-0.25f, 0.25f, 3.4f, 4.3f, 3.1f, 3.32f, t);
                b.Ring(-2.35f, 2.35f, 4.5f, 5.35f, -2.15f, 2.05f, 0.85f, m);
                b.Ring(-2.25f, 2.25f, 5.3f, 6.15f, -2.05f, 1.95f, 0.8f, m);
                b.Box(-1.6f, 1.6f, 4.6f, 5.3f, -1.4f, 1.3f, s);
                b.Pair(2.4f, 2.65f, -3.6f, -1.4f, 2.7f, 3.06f, s);
                b.Box(1.3f, 2.4f, 2.0f, 2.5f, 2.8f, 3.1f, Cloth(Fab.ClothWhite));
                break;
            case L.Biker:
                b.Turn(-0.35f, 0.35f, low + 0.4f, 1.9f, 2.55f, 2.95f, s, 0, 0, 14);
                b.Turn(-0.12f, 0.12f, low + 0.4f, 1.9f, 2.6f, 3.05f, t, 0, 0, 14);
                b.TurnPair(0.6f, 2.9f, 1.0f, 3.9f, 2.6f, 3.1f, s, 0, 0, 26); // Revers
                b.Pair(2.3f, 2.6f, 1.7f, 2.0f, 3.0f, 3.25f, t);
                b.Pair(2.5f, 2.8f, 3.0f, 3.3f, 3.0f, 3.25f, t);
                b.TurnPair(1.9f, 2.1f, -2.6f, -0.6f, 2.35f, 2.85f, t, 0, 0, -18);
                b.Ring(-2.2f, 2.2f, 4.5f, 5.8f, -2.0f, 1.9f, 0.7f, s);
                b.Box(-1.5f, 1.5f, 4.6f, 5.0f, -1.3f, 1.2f, F.Dark);
                b.Box(-3.72f, 3.72f, low - 0.2f, low + 0.9f, -2.57f, 2.57f, s);
                b.Box(0.2f, 1.6f, low - 0.3f, low + 1.0f, 2.5f, 2.85f, t);
                b.Box(0.5f, 1.3f, low, low + 0.7f, 2.6f, 2.92f, s);
                break;
            case L.Blazer:
            {
                int white = Cloth(Fab.ClothWhite), tie = Cloth(Fab.ClothRed);
                b.Box(-1.5f, 1.5f, 0.2f, 4.9f, 2.35f, 2.8f, white); // Hemd und Krawatte im Ausschnitt
                b.Box(-0.5f, 0.5f, 0.2f, 3.9f, 2.4f, 2.95f, tie);
                b.Box(-0.65f, 0.65f, 3.8f, 4.6f, 2.3f, 3.02f, tie);
                b.TurnPair(0.5f, 2.35f, -0.6f, 4.3f, 2.5f, 3.08f, s, 0, 0, -16);
                b.TurnPair(1.3f, 2.9f, 2.9f, 3.9f, 2.5f, 3.06f, s, 0, 0, -6);
                b.Ring(-1.95f, 1.95f, 4.6f, 5.6f, -1.8f, 1.5f, 0.5f, s);
                b.Box(-1.5f, 1.5f, 4.6f, 5.3f, -1.3f, 1.2f, white);
                b.Box(-0.1f, 0.1f, low, -0.4f, 2.3f, 2.55f, F.Dark);
                b.Box(-0.3f, 0.3f, -0.9f, -0.35f, 2.5f, 2.95f, t);
                b.Box(-0.3f, 0.3f, -2.6f, -2.05f, 2.4f, 2.7f, t);
                b.Pair(1.4f, 3.3f, -3.6f, -2.9f, 2.4f, 2.75f, s);
                b.Box(-3.2f, -1.9f, 1.5f, 1.8f, 2.7f, 2.95f, s); // Einstecktuch
                b.Box(-3.0f, -2.6f, 1.7f, 2.2f, 2.7f, 2.9f, white);
                b.Box(-2.6f, -2.2f, 1.7f, 2.5f, 2.7f, 2.92f, white);
                break;
            }
            default:
                b.Box(-0.5f, 0.5f, low, 2.0f, 2.4f, 2.95f, m);
                b.Box(-0.56f, -0.46f, low, 2.0f, 2.4f, 2.97f, F.Linen);
                for (float y = low + 1.0f; y < 1.8f; y += 1.8f) b.Box(-0.24f, 0.24f, y, y + 0.5f, 2.8f, 3.1f, t);
                b.TurnPair(0.4f, 2.0f, 0.9f, 4.4f, 2.5f, 3.05f, m, 0, 0, -20);
                b.Ring(-1.95f, 1.95f, 4.6f, 5.6f, -1.8f, 1.5f, 0.5f, m);
                b.Box(-1.4f, 1.4f, 4.6f, 5.0f, -1.2f, 1.1f, F.Dark);
                b.Pair(1.2f, 3.4f, -6.2f, -3.6f, 2.4f, 2.95f, m); // Taschen
                b.Pair(1.15f, 3.45f, -3.9f, -3.55f, 2.4f, 3.02f, F.Linen);
                b.Box(-3.2f, -1.5f, 0, 1.9f, 2.6f, 2.92f, m);
                b.Box(-3.25f, -1.45f, 1.65f, 1.95f, 2.6f, 2.98f, F.Linen);
                b.Box(-3.0f, -2.8f, 1.2f, 2.6f, 2.9f, 3.1f, Cloth(Fab.ClothBlue)); // Stifte
                b.Box(-2.6f, -2.4f, 1.2f, 2.5f, 2.9f, 3.1f, Cloth(Fab.ClothRed));
                b.Box(-2.4f, 2.4f, -1.6f, -0.8f, -2.9f, -2.4f, m);
                break;
        }
    }

    private static void PantsShape(ArmorFormBuilder b, L look, int m, int s, int t)
    {
        bool denim = look is L.Jeans or L.Dungarees, soft = look is L.Shorts or L.Joggers, bib = look == L.Dungarees;
        int steel = Cloth(Fab.Silver), copper = Cloth(Fab.Copper);
        b.Ring(-3.7f, 3.7f, 3.5f, 4.6f, -2.25f, 2.25f, 0.6f, soft ? s : m);
        if (!soft) b.Ring(-3.76f, 3.76f, 3.45f, 3.62f, -2.31f, 2.31f, 0.6f, s);
        b.Box(-3.0f, 3.0f, 3.4f, 3.75f, -1.6f, 1.6f, F.Dark);
        foreach (int side in new[] { -1, 1 })
        {
            void Leg(float x0, float x1, float y0, float y1, float z0, float z1, int c) => b.Box(side > 0 ? x0 : -x1, side > 0 ? x1 : -x0, y0, y1, z0, z1, c);
            Leg(0.05f, 3.95f, 0.9f, 3.55f, -2.2f, 2.2f, m);
            if (look == L.Shorts)
            {
                Leg(0.3f, 4.3f, -2.2f, 1.2f, -2.2f, 2.2f, m);
                Leg(0.25f, 4.36f, -2.5f, -2.0f, -2.26f, 2.26f, s);
                Leg(4.2f, 4.42f, -2.0f, 3.4f, -0.4f, 0.4f, t);
                Leg(0.6f, 3.9f, -2.55f, -2.35f, -1.8f, 1.8f, F.Dark);
                continue;
            }
            Leg(0.5f, 4.05f, -2.8f, 1.1f, -2.05f, 2.05f, m);
            Leg(0.65f, 3.95f, -6.6f, -2.7f, -1.85f, 1.85f, m);
            Leg(1.0f, 3.6f, -7.05f, -6.6f, -1.4f, 1.4f, F.Dark);
            switch (look)
            {
                case L.Jeans or L.Dungarees:
                    Leg(3.95f, 4.12f, -2.7f, 3.4f, 0.1f, 0.25f, t);
                    Leg(3.85f, 4.02f, -5.9f, -2.7f, 0.1f, 0.25f, t);
                    Leg(0.45f, 4.12f, -7.0f, -5.9f, -2.12f, 2.12f, Cloth(Fab.ClothBlue)); // umgekrempelt
                    Leg(0.43f, 4.14f, -6.15f, -6.0f, -2.14f, 2.14f, t);
                    Leg(0.7f, 3.0f, 0.8f, 2.7f, -2.45f, -2.1f, s);
                    Leg(0.65f, 3.05f, 2.55f, 2.75f, -2.5f, -2.1f, t);
                    Leg(1.3f, 1.55f, 3.2f, 3.45f, 2.1f, 2.4f, copper);
                    b.Turn(side * 2.6f - 1.25f, side * 2.6f + 1.25f, 2.55f, 2.72f, 2.1f, 2.36f, t, 0, 0, -side * 34);
                    break;
                case L.Cargo:
                    Leg(3.9f, 4.85f, -1.9f, 0.6f, -1.3f, 1.3f, m);
                    Leg(4.6f, 4.95f, -1.8f, 0.2f, -0.15f, 0.15f, s);
                    Leg(3.9f, 5.0f, 0.1f, 1.0f, -1.4f, 1.4f, s);
                    foreach (float z in new[] { -1.0f, 0.7f }) Leg(4.9f, 5.12f, 0.25f, 0.55f, z, z + 0.3f, t);
                    Leg(0.8f, 3.8f, -3.9f, -1.6f, 1.8f, 2.3f, s);
                    Leg(0.7f, 3.0f, 0.9f, 2.6f, -2.45f, -2.1f, m);
                    Leg(0.65f, 3.05f, 2.0f, 2.75f, -2.55f, -2.1f, s);
                    Leg(0.6f, 4.0f, -6.9f, -6.3f, -1.92f, 1.92f, s);
                    break;
                case L.Joggers:
                    foreach (float z in new[] { -0.6f, 0.2f })
                    {
                        Leg(3.9f, 4.14f, -2.7f, 3.4f, z, z + 0.4f, t);
                        Leg(3.8f, 4.04f, -5.9f, -2.7f, z, z + 0.4f, t);
                    }
                    Leg(0.55f, 4.05f, -6.1f, -5.6f, -1.95f, 1.95f, m);
                    Leg(0.95f, 3.65f, -7.0f, -6.0f, -1.6f, 1.6f, s);
                    b.Turn(side * 2.7f - 1.2f, side * 2.7f + 1.2f, 2.3f, 2.5f, 2.1f, 2.34f, s, 0, 0, -side * 40);
                    break;
                default:
                    Leg(2.2f, 2.4f, -6.8f, 2.6f, 1.75f, 2.28f, s); // Bügelfalte
                    Leg(2.2f, 2.4f, -6.8f, 1.6f, -2.28f, -1.75f, s);
                    Leg(0.6f, 4.0f, -7.0f, -6.5f, -1.92f, 1.95f, m);
                    b.Turn(side * 2.7f - 1.2f, side * 2.7f + 1.2f, 2.3f, 2.45f, 2.1f, 2.32f, F.Dark, 0, 0, -side * 40);
                    Leg(0.8f, 2.9f, 2.3f, 2.5f, -2.35f, -2.1f, F.Dark);
                    break;
            }
        }
        if (soft)
        {
            b.Box(0.2f, 0.45f, 1.2f, 4.1f, 2.2f, 2.55f, t);
            b.Box(-0.45f, -0.2f, 0.7f, 4.1f, 2.2f, 2.55f, t);
            b.Box(-0.6f, 0.6f, 3.9f, 4.25f, 2.2f, 2.6f, t);
            return;
        }
        foreach (float x in new[] { 1.4f, 2.7f }) b.Pair(x, x + 0.3f, 3.4f, 4.75f, 2.1f, 2.45f, s); // Schlaufen
        foreach (float x in new[] { -2.4f, -0.15f, 2.1f }) b.Box(x, x + 0.3f, 3.4f, 4.75f, -2.45f, -2.1f, s);
        b.Box(-0.09f, 0.09f, 0.9f, 3.5f, 2.15f, 2.32f, F.Dark);
        b.Box(0.65f, 0.78f, 1.4f, 3.5f, 2.15f, 2.33f, denim ? t : s);
        b.Box(-0.3f, 0.3f, 3.85f, 4.4f, 2.2f, 2.5f, denim ? copper : steel);
        if (look is L.Cargo or L.SuitTrousers)
        {
            b.Box(-3.82f, 3.82f, 3.75f, 4.35f, -2.36f, 2.36f, t);
            b.Box(-0.7f, 0.7f, 3.6f, 4.5f, 2.3f, 2.62f, steel);
            b.Box(-0.4f, 0.4f, 3.85f, 4.25f, 2.4f, 2.68f, t);
        }
        if (look == L.Jeans) b.Box(1.6f, 2.9f, 3.65f, 4.45f, -2.55f, -2.2f, Cloth(Fab.LeatherTan));
        if (!bib) return;
        b.Box(-2.0f, 2.0f, 4.4f, 9.0f, 1.8f, 2.35f, m); // Latz, Tasche, Träger
        b.Box(-2.05f, 2.05f, 8.5f, 9.1f, 1.75f, 2.42f, s);
        b.Box(-1.3f, 1.3f, 5.7f, 7.6f, 2.3f, 2.55f, s);
        b.Box(-1.3f, 1.3f, 7.3f, 7.45f, 2.3f, 2.62f, t);
        b.Box(0.5f, 0.62f, 5.7f, 7.5f, 2.3f, 2.62f, t);
        b.Pair(1.95f, 2.08f, 4.5f, 8.6f, 1.75f, 2.42f, t);
        b.Box(-1.8f, 1.8f, 4.4f, 6.4f, -2.25f, -1.8f, m);
        b.TurnPair(1.05f, 1.75f, 8.4f, 11.2f, 1.5f, 1.95f, m, 12, 0, 0);
        b.TurnPair(1.05f, 1.75f, 10.4f, 11.2f, -1.6f, 1.5f, m, 0, 0, 0);
        b.TurnPair(0.55f, 1.25f, 6.0f, 11.0f, -2.0f, -1.55f, m, 6, 0, 9);
        b.Pair(0.95f, 1.85f, 8.2f, 9.2f, 2.1f, 2.65f, steel);
        b.Pair(1.15f, 1.65f, 8.5f, 8.95f, 2.4f, 2.72f, s);
        b.Box(3.9f, 4.3f, -1.4f, 2.2f, 0.7f, 1.7f, s); // Zollstocktasche
        b.Box(3.95f, 4.2f, 0.6f, 3.0f, 0.95f, 1.45f, Cloth(Fab.PlasticYellow));
    }

    private static void SneakerShape(ArmorFormBuilder b, int m, int s, int t)
    {
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 2.5f;
            b.Box(c - 1.65f, c + 1.65f, -2.7f, -2.35f, -3.5f, 4.1f, F.Dark);                              // Laufsohle
            b.Box(c - 1.75f, c + 1.75f, -2.4f, -1.55f, -3.6f, 4.0f, s);
            b.Box(c - 1.35f, c + 1.35f, -2.4f, -1.5f, 3.9f, 4.55f, s);
            b.Box(c - 1.79f, c + 1.79f, -2.05f, -1.9f, -3.64f, 3.4f, m);
            b.Box(c - 1.55f, c + 1.55f, -1.6f, 0.1f, -3.3f, 2.6f, m);
            b.Box(c - 1.4f, c + 1.4f, -1.6f, -0.45f, 2.4f, 3.7f, m);
            b.Turn(c - 1.45f, c + 1.45f, -1.55f, -0.55f, 2.8f, 4.2f, s, 14, 0, 0);                          // Zehenkappe
            b.Box(c - 1.5f, c + 1.5f, 0, 1.5f, -3.25f, -0.2f, m, top: F.Dark);
            b.Ring(c - 1.62f, c + 1.62f, 1.1f, 1.8f, -3.35f, 0, 0.5f, m);                                  // Polster am Rand
            b.Turn(c - 0.85f, c + 0.85f, 0.1f, 2.3f, -0.2f, 0.25f, t, -24, 0, 0);                            // Zunge
            for (int i = 0; i < 4; i++) b.Turn(c - 1.15f, c + 1.15f, 0.12f + i * 0.42f, 0.4f + i * 0.42f, 1.9f - i * 0.62f, 2.2f - i * 0.62f, t, -30, 0, i % 2 == 0 ? 5 : -5);
            b.Turn(c - 1.0f, c - 0.1f, 1.7f, 2.0f, 0.1f, 0.4f, t, 0, 0, 20);                                // Schleife
            b.Turn(c + 0.1f, c + 1.0f, 1.7f, 2.0f, 0.1f, 0.4f, t, 0, 0, -20);
            foreach (float z in new[] { -1.4f, -0.4f }) foreach (int e in new[] { -1, 1 })
                b.Turn(c + e * 1.6f - 0.1f, c + e * 1.6f + 0.1f, -1.5f, 0.2f, z, z + 0.5f, t, -24, 0, 0);
            b.Box(c - 0.55f, c + 0.55f, -0.6f, 2.1f, -3.6f, -3.2f, t);                                      // Fersenlasche
        }
    }

    private static void SafetyBootShape(ArmorFormBuilder b, int m, int s, int t)
    {
        int laces = Cloth(Fab.HiVisOrange), steel = Cloth(Fab.Iron);
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 2.7f;
            for (int i = 0; i < 6; i++) b.Box(c - 1.85f, c + 1.85f, -5.1f, -4.6f, -2.6f + i * 1.25f, -1.85f + i * 1.25f, t); // Stollen
            b.Box(c - 1.85f, c + 1.85f, -4.7f, -3.8f, -2.7f, 4.5f, t);
            b.Box(c - 1.45f, c + 1.45f, -4.7f, -3.7f, 4.4f, 5.0f, t);
            b.Box(c - 1.65f, c + 1.65f, -3.9f, -1.9f, -2.4f, 2.7f, m);
            b.Turn(c - 1.6f, c + 1.6f, -3.9f, -2.3f, 2.2f, 4.6f, t, 9, 0, 0);                               // Zehenkappe
            b.Box(c - 1.72f, c + 1.72f, -3.8f, -1.6f, -2.55f, -1.0f, s);
            b.Box(c - 1.6f, c + 1.6f, -2.0f, 2.2f, -2.3f, 1.5f, m);
            b.Ring(c - 1.85f, c + 1.85f, 1.9f, 3.2f, -2.5f, 1.7f, 0.65f, s);
            b.Box(c - 1.25f, c + 1.25f, 2.4f, 2.7f, -1.9f, 1.1f, F.Dark);
            b.Box(c - 0.9f, c + 0.9f, -1.6f, 3.6f, 1.3f, 1.75f, s);                                       // Zunge
            for (int i = 0; i < 5; i++)
            {
                float y = -1.4f + i * 0.85f;
                b.Turn(c - 1.15f, c + 1.15f, y, y + 0.28f, 1.6f, 1.98f, laces, 0, 0, i % 2 == 0 ? 7 : -7);
                foreach (int e in new[] { -1, 1 }) b.Box(c + e * 1.25f - 0.18f, c + e * 1.25f + 0.18f, y - 0.05f, y + 0.33f, 1.4f, 1.8f, steel);
            }
            b.Box(c - 0.4f, c + 0.4f, 2.4f, 4.1f, -2.75f, -2.4f, t);                                       // Zuglasche
            b.Box(c + side * 1.62f - 0.12f, c + side * 1.62f + 0.12f, -0.4f, 0.6f, -1.2f, 0, laces);
        }
    }

    private static void WellingtonShape(ArmorFormBuilder b, int m, int s, int t)
    {
        int steel = Cloth(Fab.Silver);
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 2.6f;
            b.Box(c - 1.8f, c + 1.8f, -6.4f, -5.7f, -2.7f, 4.3f, t);
            b.Box(c - 1.4f, c + 1.4f, -6.4f, -5.7f, 4.2f, 4.8f, t);
            b.Box(c - 1.7f, c + 1.7f, -7.0f, -6.4f, -2.7f, -1.0f, t);
            b.Box(c - 1.72f, c + 1.72f, -5.8f, -5.4f, -2.62f, 4.15f, m);
            b.Box(c - 1.6f, c + 1.6f, -5.5f, -3.3f, -2.4f, 2.8f, m);
            b.Box(c - 1.4f, c + 1.4f, -5.5f, -3.9f, 2.7f, 4.4f, m);
            b.Box(c - 1.55f, c + 1.55f, -3.4f, 4.6f, -2.2f, 1.4f, m);
            b.Box(c - 1.65f, c + 1.65f, 0.6f, 4.6f, -2.35f, 1.5f, m);
            b.Ring(c - 1.68f, c + 1.68f, -3.3f, -2.9f, -2.35f, 1.55f, 0.5f, m);
            b.Ring(c - 1.85f, c + 1.85f, 4.1f, 5.0f, -2.5f, 1.7f, 0.55f, s);
            b.Box(c - 1.3f, c + 1.3f, 4.4f, 4.7f, -1.95f, 1.15f, F.Dark);
            b.Box(c - 0.35f, c + 0.35f, -2.6f, 3.6f, 1.4f, 1.66f, m);
            b.Box(c + side * 1.7f - 0.2f, c + side * 1.7f + 0.2f, 2.6f, 3.5f, -1.5f, 1.0f, s);
            b.Box(c + side * 1.8f - 0.2f, c + side * 1.8f + 0.2f, 2.7f, 3.4f, -0.6f, 0.2f, steel);
        }
    }

    private static void BallCapShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Vault(m, -0.6f, 4.6f, 4.0f);
        for (int i = 0; i < 8; i++) b.Facet(m, ArmorFormBuilder.Eighth(i), 4.06f, -0.9f - i % 2 * 0.15f, 4.05f, 0.1f + i % 2 * 0.15f, 1.68f, 0.5f);
        b.Box(-0.09f, 0.09f, 0.4f, 4.0f, -3.7f, 3.7f, s);                                                  // Nähte
        b.Box(-3.7f, 3.7f, 0.4f, 3.95f, -0.09f, 0.09f, s);
        b.Octagon(s, 3.8f, 4.25f, 0.5f);
        b.Turn(-3.0f, 3.0f, -1.0f, -0.6f, 3.2f, 6.2f, m, 9, 0, 0, py: -0.8f, pz: 3.4f);                       // Schirm, vorn rund
        b.Turn(-2.2f, 2.2f, -1.0f, -0.6f, 6.0f, 7.0f, m, 9, 0, 0, py: -0.8f, pz: 3.4f);
        b.TurnPair(2.7f, 3.7f, -1.15f, -0.75f, 3.0f, 5.4f, m, 9, 0, -20, py: -0.8f, pz: 3.4f);
        b.Turn(-3.05f, 3.05f, -0.95f, -0.72f, 5.5f, 5.65f, s, 9, 0, 0, py: -0.8f, pz: 3.4f);
        b.Turn(-1.2f, 1.2f, 0.4f, 2.4f, 3.45f, 3.95f, t, -16, 0, 0);                                         // Aufnäher
        b.Turn(-0.7f, 0.7f, 0.8f, 1.1f, 3.6f, 4.05f, s, -16, 0, 0, py: 1.4f);
        b.Turn(-0.7f, 0.7f, 1.7f, 2.0f, 3.6f, 4.05f, s, -16, 0, 0, py: 1.4f);
        b.Box(-1.0f, 1.0f, -0.5f, 0.7f, -4.75f, -3.25f, F.Dark);
        b.Box(-1.3f, 1.3f, -1.25f, -0.6f, -4.9f, -3.7f, s);
        b.Box(-2.7f, 2.7f, -0.7f, -0.35f, -2.7f, 2.7f, F.Dark);
    }

    private static void BeanieShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Vault(m, 0.4f, 5.2f, 3.85f);
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 4.2f, -1.4f, 4.25f, 1.1f, 1.78f, 0.9f);
        for (int i = 0; i < 24; i++) b.Facet(m, i * 15, 4.32f, -1.25f, 4.36f, 0.95f, 0.2f, 0.3f);
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i) + 22.5f, 3.95f, 1.0f, 3.2f, 3.4f, 0.09f, 0.4f);
        b.Box(0.9f, 2.1f, -0.7f, 0.3f, 4.2f, 4.6f, t);                                                    // Webetikett
        b.Box(1.1f, 1.9f, -0.35f, -0.1f, 4.4f, 4.66f, s);
        b.Box(-2.7f, 2.7f, -1.3f, -0.9f, -2.7f, 2.7f, F.Dark);
    }

    private static void HardHatShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Vault(m, -0.4f, 4.6f, 4.1f);
        b.Box(-0.8f, 0.8f, 1.6f, 4.35f, -3.2f, 3.2f, m);                                                   // Rippen
        b.Box(-0.35f, 0.35f, 1.4f, 4.6f, -3.4f, 3.4f, m);
        b.Pair(1.5f, 1.95f, 1.4f, 3.95f, -2.7f, 2.7f, m);
        b.Octagon(m, -0.75f, -0.25f, 4.6f);
        b.Turn(-3.0f, 3.0f, -0.95f, -0.45f, 3.6f, 6.0f, m, 8, 0, 0);
        b.Turn(-2.1f, 2.1f, -0.98f, -0.5f, 5.8f, 6.7f, m, 8, 0, 0, py: -0.7f, pz: 4.8f);
        for (int i = 0; i < 8; i++) b.Facet(s, ArmorFormBuilder.Eighth(i), 3.6f, -1.7f, 3.6f, -0.6f, 1.5f, 0.4f); // Kopfband
        b.Box(-1.0f, 1.0f, -2.2f, -0.8f, -4.2f, -3.5f, s);
        b.Box(-0.5f, 0.5f, -1.9f, -1.1f, -4.6f, -4.1f, s);
        b.Turn(-0.8f, 0.8f, 0.3f, 1.5f, 3.75f, 4.15f, t, -10, 0, 0);
        b.TurnPair(3.75f, 4.15f, 0.3f, 1.2f, -1.2f, 1.2f, t, 0, 0, 10);
    }

    private static void EarDefenderShape(ArmorFormBuilder b, int m, int s, int t)
    {
        for (int i = -4; i <= 4; i++) // Bügel als Bogen
        {
            float a = i * 20 * MathF.PI / 180, x = MathF.Sin(a) * 4.3f, y = 0.4f + MathF.Cos(a) * 4.3f;
            b.Turn(x - 0.85f, x + 0.85f, y - 0.22f, y + 0.22f, -0.55f, 0.55f, s, 0, 0, -i * 20);
            if (System.Math.Abs(i) <= 2) b.Turn(x - 0.85f, x + 0.85f, y - 0.5f, y + 0.36f, -0.8f, 0.8f, m, 0, 0, -i * 20);
        }
        foreach (int side in new[] { -1, 1 })
        {
            void Cup(float x0, float x1, float r, int c)
            {
                foreach (float turn in new[] { 0f, 45 })
                {
                    b.Turn(side > 0 ? x0 : -x1, side > 0 ? x1 : -x0, -2.4f - r * 0.5f, -2.4f + r * 0.5f, -r, r, c, turn, 0, 0, py: -2.4f, pz: 0);
                    b.Turn(side > 0 ? x0 : -x1, side > 0 ? x1 : -x0, -2.4f - r, -2.4f + r, -r * 0.5f, r * 0.5f, c, turn, 0, 0, py: -2.4f, pz: 0);
                }
            }
            b.Box(side * 4.35f - 0.15f, side * 4.35f + 0.15f, -2.0f, 1.2f, -0.35f, 0.35f, t);
            Cup(2.9f, 3.7f, 2.0f, s);
            Cup(3.6f, 4.8f, 1.9f, m);
            Cup(4.7f, 5.15f, 1.35f, m);
            b.Box(side * 5.15f - 0.12f, side * 5.15f + 0.12f, -2.6f, -2.2f, -0.8f, 0.8f, s);
        }
    }

    private static void ShadesShape(ArmorFormBuilder b, int m, int s)
    {
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 2.3f;
            b.Box(c - 2.0f, c + 2.0f, -0.6f, 1.5f, 3.5f, 4.0f, m);
            b.Box(c - 1.7f, c + 1.7f, -1.5f, -0.5f, 3.5f, 4.0f, m);
            b.Box(c - 1.2f, c + 1.2f, -1.8f, -1.4f, 3.5f, 4.0f, m);
            b.Box(c - 1.65f, c + 1.65f, -0.6f, 1.15f, 3.6f, 4.15f, s);
            b.Box(c - 1.35f, c + 1.35f, -1.4f, -0.5f, 3.6f, 4.14f, s);
            b.Turn(c - 0.75f, c - 0.35f, -0.9f, 0.9f, 3.9f, 4.24f, Cloth(Fab.Glass), 0, 0, -28);                 // Spiegelung
            b.Box(side * 4.3f - 0.25f, side * 4.3f + 0.25f, 0.6f, 1.4f, -2.4f, 3.9f, m);
            b.Turn(side * 4.3f - 0.22f, side * 4.3f + 0.22f, -1.0f, 1.0f, -3.1f, -2.3f, m, 18, 0, 0);
        }
        b.Box(-0.5f, 0.5f, 0.5f, 1.3f, 3.5f, 4.1f, m);
    }

    private static void SafetyGlassesShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Box(-4.2f, 4.2f, 1.2f, 1.7f, 3.4f, 4.3f, m);
        b.Pair(0.5f, 4.1f, -1.2f, 1.3f, 3.7f, 3.95f, s);
        b.Pair(0.9f, 3.7f, -1.6f, -1.1f, 3.7f, 3.95f, s);
        b.Box(-0.5f, 0.5f, 0.2f, 1.3f, 3.7f, 3.95f, s);
        b.TurnPair(1.3f, 1.8f, -1.0f, 1.0f, 3.85f, 4.05f, Cloth(Fab.ClothWhite), 0, 0, 0);
        foreach (int side in new[] { -1, 1 })
        {
            b.Turn(side * 1.6f - 0.16f, side * 1.6f + 0.16f, -1.1f, 1.1f, 3.85f, 4.06f, Cloth(Fab.ClothWhite), 0, 0, -24);
            b.Box(side * 4.3f - 0.25f, side * 4.3f + 0.25f, -0.9f, 1.7f, 1.6f, 4.0f, m);                          // Seitenschutz
            b.Box(side * 4.45f - 0.2f, side * 4.45f + 0.2f, -0.5f, 1.2f, 2.0f, 3.6f, s);
            b.Box(side * 4.3f - 0.2f, side * 4.3f + 0.2f, 0.7f, 1.4f, -2.2f, 1.7f, t);
            b.Turn(side * 4.3f - 0.18f, side * 4.3f + 0.18f, -0.9f, 1.1f, -3.0f, -2.1f, t, 18, 0, 0);
        }
    }

    private static void DustMaskShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Box(-3.3f, 3.3f, -2.2f, 1.2f, 0.2f, 1.6f, m);
        b.Box(-2.7f, 2.7f, -2.9f, 1.9f, 0.4f, 2.3f, m);
        b.Box(-2.0f, 2.0f, -2.4f, 1.6f, 1.8f, 3.1f, m);
        b.Box(-1.3f, 1.3f, 1.6f, 2.8f, 0.6f, 2.1f, m);
        foreach (float y in new[] { -1.8f, 1.0f }) b.Box(-2.75f, 2.75f, y, y + 0.18f, 1.0f, 2.38f, Cloth(Fab.Hem));
        b.Turn(-1.4f, 1.4f, 2.0f, 2.4f, 1.6f, 2.35f, t, -10, 0, 0);                                         // Nasenbügel
        b.Box(-1.0f, 1.0f, -1.2f, 0.6f, 3.0f, 3.7f, s);                                                   // Ventil
        b.Turn(-0.95f, 0.95f, -1.25f, 0.65f, 3.0f, 3.65f, s, 0, 0, 45);
        foreach (float y in new[] { -0.75f, -0.3f, 0.15f }) b.Box(-0.7f, 0.7f, y - 0.09f, y + 0.09f, 3.6f, 3.82f, F.Dark);
        foreach (var (y, lean) in new[] { (0.6f, 7f), (-1.5f, -7f) })                                         // Gummis
        {
            b.TurnPair(3.1f, 3.35f, y - 0.2f, y + 0.2f, -4.0f, 1.0f, s, lean, 0, 0, py: y, pz: 1);
            float back = y + MathF.Tan(lean * MathF.PI / 180) * 5;
            b.Box(-3.3f, 3.3f, back - 0.2f, back + 0.2f, -4.2f, -3.95f, s);
        }
    }

    private static void WorkGloveShape(ArmorFormBuilder b, int m, int s, int t)
    {
        foreach (int side in new[] { -1, 1 })
        {
            float c = side * 3.0f;
            b.Ring(c - 1.5f, c + 1.5f, -5.6f, -3.4f, -1.25f, 1.25f, 0.45f, t);                                 // Strickbund
            b.Box(c - 1.1f, c + 1.1f, -5.2f, -4.9f, -0.85f, 0.85f, F.Dark);
            for (int i = 0; i < 4; i++) b.Box(c - 1.2f + i * 0.7f, c - 0.9f + i * 0.7f, -5.5f, -3.5f, 1.2f, 1.36f, m);
            b.Ring(c - 1.55f, c + 1.55f, -5.8f, -5.45f, -1.3f, 1.3f, 0.45f, s);
            b.Box(c - 1.6f, c + 1.6f, -3.5f, 0.6f, -0.6f, 1.05f, m);
            b.Box(c - 1.65f, c + 1.65f, -3.4f, 0.7f, -1.1f, -0.4f, s);                                       // getauchte Handfläche
            for (int i = 0; i < 4; i++)
            {
                float x = c - 1.24f + i * 0.83f, tall = i is 1 or 2 ? 3.9f : i == (side > 0 ? 3 : 0) ? 2.9f : 3.5f;
                b.Box(x - 0.38f, x + 0.38f, 0.4f, 1.8f, -0.75f, 0.85f, m);
                b.Box(x - 0.41f, x + 0.41f, 1.6f, tall, -0.85f, 0.9f, s);
                b.Box(x - 0.3f, x + 0.3f, -0.4f, 0.5f, 0.95f, 1.35f, t);                                     // Knöchelschutz
            }
            b.Turn(-side * 1.75f + c - 0.5f, -side * 1.75f + c + 0.5f, -2.4f, 0.4f, -0.8f, 0.7f, s, 0, 0, side * 28);
            b.Box(c - 0.9f, c + 0.9f, -2.6f, -1.5f, 1.0f, 1.2f, s);
        }
    }

    private static void HiVisShape(ArmorFormBuilder b, int m, int s, int t)
    {
        b.Box(-3.8f, 3.8f, -5.0f, 3.6f, -2.5f, -1.9f, m);                                                   // Rücken
        b.Pair(3.2f, 3.8f, -5.0f, 1.6f, -2.0f, 2.0f, m);
        b.Pair(0.08f, 3.8f, -5.0f, 0.4f, 1.9f, 2.5f, m);                                                   // Vorderteile, oben im V offen
        b.Pair(0.7f, 3.8f, 0.3f, 1.6f, 1.9f, 2.5f, m);
        b.Pair(1.2f, 3.8f, 1.5f, 2.7f, 1.9f, 2.5f, m);
        b.Pair(1.7f, 3.8f, 2.6f, 3.7f, 1.9f, 2.5f, m);
        b.Pair(1.75f, 3.7f, 3.5f, 4.4f, -2.2f, 2.2f, m);
        b.TurnPair(0.85f, 1.15f, 0, 3.9f, 1.95f, 2.6f, t, 0, 0, -20);                                        // Einfassung
        b.Pair(0.0f, 0.28f, -5.0f, 0.4f, 1.95f, 2.58f, t);
        b.Pair(2.2f, 3.1f, -0.9f, 4.0f, 2.4f, 2.62f, s);                                                   // Leuchtstreifen
        b.Pair(2.2f, 3.1f, -0.9f, 4.0f, -2.62f, -2.4f, s);
        b.Pair(2.2f, 3.1f, 4.2f, 4.52f, -2.3f, 2.3f, s);
        foreach (float y in new[] { -3.8f, -1.6f })
        {
            b.Pair(0.3f, 3.9f, y, y + 1.0f, 2.4f, 2.66f, s);
            b.Box(-3.9f, 3.9f, y, y + 1.0f, -2.66f, -2.4f, s);
            b.Pair(3.7f, 3.92f, y, y + 1.0f, -2.5f, 2.5f, s);
        }
        foreach (float y in new[] { -3.6f, -2.3f, -1.4f, -0.2f }) b.Box(-0.4f, 0.4f, y, y + 0.55f, 2.45f, 2.78f, t);
        b.Box(-3.86f, 3.86f, -5.2f, -4.85f, -2.56f, 2.56f, t);
        b.Box(-3.0f, 3.0f, -4.8f, 3.3f, -1.95f, -1.75f, m);
    }

    private static void TieShape(ArmorFormBuilder b, int m, int s)
    {
        for (int i = 0; i < 8; i++) b.Facet(m, ArmorFormBuilder.Eighth(i), 2.7f, 4.3f, 2.4f, 5.2f, 1.1f, 0.3f);    // Schlinge
        b.Box(-0.75f, 0.75f, 3.1f, 4.7f, 2.2f, 3.2f, m);
        b.Box(-0.95f, 0.95f, 3.9f, 4.6f, 2.15f, 3.25f, m);
        b.Box(-0.55f, 0.55f, 0.5f, 3.3f, 2.5f, 2.9f, m);
        b.Box(-0.8f, 0.8f, -2.2f, 0.7f, 2.45f, 2.9f, m);
        b.Box(-1.05f, 1.05f, -5.2f, -2.0f, 2.4f, 2.9f, m);
        b.Turn(-0.74f, 0.74f, -5.94f, -4.46f, 2.42f, 2.88f, m, 0, 0, 45);                                      // Spitze
        b.Box(-0.6f, 0.6f, -4.4f, 2.6f, 2.0f, 2.3f, s);                                                   // das schmale Ende dahinter
        for (int i = 0; i < 5; i++)
        {
            float y = -4.6f + i * 1.65f, w = y > 0.5f ? 0.62f : y > -2.1f ? 0.88f : 1.15f;
            b.Turn(-w, w, y, y + 0.4f, 2.7f, 2.98f, s, 0, 0, 28);
        }
    }
}
