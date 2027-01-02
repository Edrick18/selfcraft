using System;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Die Kleidung (Felder 3 bis 6): Fellmütze, Strohhut, Leinenkapuze; Pelzmantel, Fellweste, Leinenhemd, Grasumhang; Fellhose,
/// Leinenhose, Grasrock; Fellstiefel, Grassandalen, Leinenschuhe; dazu Imkerhut, Imkerjacke und Imkerhose. Jedes Stück sieht nach seinem Stoff aus
/// (Fell, Leinen, Stroh).
/// </summary>
internal static partial class PlayerShapes
{
    private static readonly Color Fur = new(0.42f, 0.29f, 0.18f);
    private static readonly Color FurTrim = new(0.77f, 0.68f, 0.52f);
    private static readonly Color VestFur = new(0.56f, 0.44f, 0.29f);
    private static readonly Color Pelt = new(0.45f, 0.34f, 0.23f);
    private static readonly Color Straw = new(0.86f, 0.72f, 0.39f);
    private static readonly Color Grass = new(0.66f, 0.64f, 0.28f);
    private static readonly Color DryGrass = new(0.52f, 0.5f, 0.21f);
    private static readonly Color TrouserLinen = new(0.63f, 0.55f, 0.4f);
    private static readonly Color ShoeLinen = new(0.72f, 0.62f, 0.44f);
    private static readonly Color HoodLinen = new(0.66f, 0.6f, 0.47f);
    private static readonly Color Canvas = new(0.93f, 0.915f, 0.85f);
    private static readonly Color GloveLeather = new(0.68f, 0.51f, 0.32f);

    // wie weit das Kleidungsstück von der Haut absteht; was darüber kommt, rechnet damit
    private static float TorsoThick(ushort id) => id switch { ItemIds.LinenShirt => 0.01f, ItemIds.BeeJacket => 0.013f, ItemIds.FurVest => 0.018f, ItemIds.FurCoat => 0.024f, ItemIds.Parka => 0.026f, _ => Core.Content.Wardrobe.Info(id) is { } g ? GarbTorso(g, false) : 0 };
    private static float SleeveThick(ushort id) => id switch { ItemIds.LinenShirt => 0.004f, ItemIds.BeeJacket => 0.007f, ItemIds.FurCoat => 0.016f, ItemIds.Parka => 0.017f, _ => Core.Content.Wardrobe.Info(id) is { } g ? GarbTorso(g, true) : 0 };
    private static float LegThick(ushort id) => id switch { ItemIds.LinenTrousers => 0.008f, ItemIds.BeeTrousers => 0.009f, ItemIds.FurLeggings => 0.015f, _ => Core.Content.Wardrobe.Info(id) is { } g ? GarbLeg(g) : 0 };
    private static float FootThick(ushort id) => id switch { ItemIds.FurBoots => 0.031f, ItemIds.LinenShoes => 0.014f, _ when Core.Content.TravelIds.IsGear(id) => 0.02f, _ => Core.Content.Wardrobe.Info(id) is { } g ? GarbFoot(g) : 0 };

    /// <summary>Wie weit Kleidung und Rüstung zusammen vor der Brust auftragen (Bart, Kapuzenkragen).</summary>
    private static float TorsoOver(Outfit o)
    {
        var chest = o.Armor[ArmorSpot.Chest];
        // Schuppen, Lamellen und Brigantine stehen mit ihren Plättchen noch etwas weiter vor
        return !chest.Any ? MathF.Max(TorsoThick(o.Shirt), TorsoThick(o.Coat))
            : TorsoUnder(o) + (chest.HasOuter ? PlateOver + (chest.Form == ArmorForm.Plate ? 0 : 0.01f) : chest.Chain is not null ? ChainOver : PadOver);
    }

    /// <summary>Wie weit Hemd oder Mantel am Arm auftragen.</summary>
    private static float ArmThick(Outfit o) => MathF.Max(SleeveThick(o.Shirt), SleeveThick(o.Coat));

    /// <summary>Lange Ärmel aus der Dicke <paramref name="g"/> über Schulter, Ober- und Unterarm (im Rahmen der Schulter).</summary>
    private static void Sleeve(Builder b, Frame f, float g, Color color, float grain = 1, FigurePattern pattern = FigurePattern.None)
    {
        float a = f.Arm;
        b.Mid(a + 0.005f + g, -0.034f - g * 0.3f, 0.062f + g * 0.5f, -(a + 0.002f + g), a + 0.002f + g, color, grain, pattern);
        b.Mid(a + g, -0.313f, g * 0.2f, -(a - 0.004f + g), a - 0.004f + g, color, grain, pattern);
        b.Mid(a - 0.005f + g, -0.462f, -0.285f, -(a - 0.002f + g), a - 0.014f + g, color.Darkened(0.04f), grain, pattern);
    }

    // ---------------- Kopf ----------------

    /// <summary>Hut oder Kopfrüstung, in den Maßen des Kopfes; unter Haube oder Helm sieht man den Hut nicht.</summary>
    private static void Headgear(Builder b, Frame f, Outfit o)
    {
        if (o.Armor[ArmorSpot.Helm].Any) HeadArmor(b, f, o);
        else if (o.Hat == ItemIds.FurHat) FurHat(b);
        else if (o.Hat == ItemIds.StrawHat) StrawHat(b);
        else if (Core.Content.Forage.ForageIds.IsConehat(o.Hat)) ConeHat(b, o.Hat == Core.Content.Forage.ForageIds.LargeConehat);
        else if (o.Hat == ItemIds.BeeHat) BeeHat(b);
        else if (o.Hat == ItemIds.LinenHood) // der Kragen liegt auf dem Umhang; ungebleicht, sonst ginge sie im Leinenhemd unter
            Hood(b, f, o.Shoulder == 0 ? TorsoOver(o) : TorsoOver(o) + 0.03f, new Cloth(Tinted(o, HatSlot, HoodLinen), 1), new Cloth(Tinted(o, HatSlot, HoodLinen).Darkened(0.22f), 1));
        else if (Core.Content.Wardrobe.Info(o.Hat) is { } garb) GarbHat(b, f, o, garb); // PlayerModel.Wardrobe.Head.cs
        else if (Core.Content.DecoJewels.Is(o.Hat)) Circlet(b, o.Hat); // Diadem, Krone (PlayerModel.Jewels.cs)
    }

    /// <summary>Dicke runde Mütze aus Fell mit hellem, wulstigem Rand, Ohrenklappen und Nackenschutz.</summary>
    private static void FurHat(Builder b)
    {
        const FigurePattern fur = FigurePattern.Fur;
        b.Round(Fur, 0.8f, fur, Dome(Hug(1.79f, 0.217f, 0.209f, 0.213f), 1.968f, 2.5f));
        var rim = Hug(0, 0.238f, 0.23f, 0.233f);
        b.Round(FurTrim, 0.8f, fur, rim.Grow(-0.014f).AtHeight(1.739f), rim.Grow(-0.002f).AtHeight(1.75f), rim.Grow(0.002f).AtHeight(1.774f),
            rim.Grow(-0.003f).AtHeight(1.798f), rim.Grow(-0.02f).AtHeight(1.812f));
        b.Flaps(0.184f, 0.228f, Fur, 0.8f, fur, (1.566f, -0.05f, 0.056f), (1.61f, -0.07f, 0.075f), (1.748f, -0.082f, 0.088f));
        b.Flaps(0.189f, 0.2235f, FurTrim, 0.8f, fur, (1.53f, -0.03f, 0.036f), (1.542f, -0.045f, 0.051f), (1.572f, -0.052f, 0.058f));
        var nape = Hug(0, 0.212f, 0.19f, 0.214f);
        b.Wrap(5.05f, 10.95f, 0, 0.05f, Fur.Darkened(0.08f), 0.8f, fur, nape.Grow(-0.006f).AtHeight(1.668f), nape.AtHeight(1.69f), nape.AtHeight(1.752f));
    }

    /// <summary>Geflochtener Strohhut: runde, zum Rand hin leicht fallende Krempe, gewölbter Kopf und dunkles Band.</summary>
    private static void StrawHat(Builder b)
    {
        const FigurePattern weave = FigurePattern.Straw;
        b.Round(Straw, 0.6f, weave, Circle(1.79f, 0.345f), Circle(1.803f, 0.346f), Circle(1.822f, 0.25f));
        var rim = Circle(0, 0.356f);
        b.Round(Straw.Darkened(0.14f), 0.6f, weave, rim.Grow(-0.006f).AtHeight(1.779f), rim.AtHeight(1.784f), rim.AtHeight(1.796f), rim.Grow(-0.012f).AtHeight(1.8045f)); // Saum
        var crown = Dome(new Ring(1.805f, 0.21f, 0.204f, 0.206f, 0.1f), 1.972f, 2.6f);
        b.Round(Straw, 0.6f, weave, Slice(crown, 1.805f, 1.944f));
        b.Round(Straw.Lightened(0.08f), 0.6f, weave, Slice(crown, 1.944f, 1.972f));
        b.Round(Leather.Lightened(0.06f), 0.4f, FigurePattern.None, Slice(crown, 1.815f).Grow(0.0045f), Slice(crown, 1.856f).Grow(0.0045f)); // Band
    }

    /// <summary>Bambushut: ein flacher Kegel aus Geflecht mit dunklem Saum, der große mit breiterem Rand.</summary>
    private static void ConeHat(Builder b, bool large)
    {
        const FigurePattern weave = FigurePattern.Straw;
        float r = large ? 0.47f : 0.36f;
        var color = new Color(0.78f, 0.71f, 0.43f);
        b.Round(color, 0.6f, weave, Circle(1.795f, r), Circle(1.86f, r * 0.66f), Circle(1.93f, r * 0.33f), Circle(1.99f, 0.02f));
        var rim = Circle(0, r);
        b.Round(color.Darkened(0.35f), 0.6f, weave, rim.Grow(-0.006f).AtHeight(1.779f), rim.AtHeight(1.784f), rim.AtHeight(1.796f), rim.Grow(-0.012f).AtHeight(1.8045f));
    }

    /// <summary>Imkerhut: der Strohhut, und von der Krempe hängt rundum ein Schleier, durch den man das Gesicht sieht, unten mit einem Zugband.</summary>
    private static void BeeHat(Builder b)
    {
        StrawHat(b);
        b.Round(new Color(0.17f, 0.16f, 0.14f), 0, FigurePattern.Veil, Circle(1.462f, 0.262f), Circle(1.5f, 0.278f), Circle(1.64f, 0.31f), Circle(1.786f, 0.326f));
        b.Round(Canvas.Darkened(0.12f), 0.6f, FigurePattern.None, Circle(1.446f, 0.262f), Circle(1.45f, 0.27f), Circle(1.466f, 0.27f), Circle(1.47f, 0.262f));
    }

    /// <summary>Leinenkapuze (Gugel): rund um den Kopf, das Gesicht frei, mit Kragen über den Schultern und kurzem Zipfel.</summary>
    private static void Hood(Builder b, Frame f, float over, Cloth main, Cloth trim)
    {
        var cloth = main.Color;
        var edge = trim.Color;
        const FigurePattern plain = FigurePattern.None;
        b.Round(cloth, 1, plain, Dome(Hug(1.815f, 0.2285f, 0.203f, 0.2145f), 1.95f, 2.4f));
        var wall = Hug(0, 0.2275f, 0.198f, 0.2135f);
        float open = wall.SideAt(-0.15f);
        b.Wrap(open, 16 - open, 0, 0.04f, cloth.Darkened(0.03f), 1, plain, wall.AtHeight(1.45f), wall.AtHeight(1.82f));
        // die Kante um das Gesicht, oben in den Ecken gerundet
        var face = Hug(0, 0.2315f, 0.2075f, 0.2f);
        float side = face.SideAt(-0.145f);
        b.Wrap(-face.FrontAt(0.2f), face.FrontAt(0.2f), 0, 0.045f, edge, 1, plain, face.AtHeight(1.81f), face.AtHeight(1.85f));
        b.Wraps(face.FrontAt(0.19f), side, 0, 0.045f, edge, 1, plain, face.AtHeight(1.47f), face.AtHeight(1.835f));
        b.Wraps(face.FrontAt(0.168f), side, -0.001f, 0.045f, edge, 1, plain, face.AtHeight(1.782f), face.AtHeight(1.835f));
        b.Wraps(face.FrontAt(0.14f), side, -0.002f, 0.045f, edge, 1, plain, face.AtHeight(1.798f), face.AtHeight(1.835f));
        b.Flap(1, -0.066f, 0.066f, cloth, 1, plain, (1.655f, 0.2f, 0.236f), (1.72f, 0.2f, 0.25f), (1.83f, 0.17f, 0.243f), (1.88f, 0.13f, 0.215f)); // Ansatz des Zipfels
        if (over < 0.03f) Drape(b, f, over, cloth, edge);
        else Drape(b, f, over + 0.004f, cloth, edge);
        b.On(Bone.Body, Vector3.Zero);
        float back = f.ChestDeep + over;
        b.Flap(1, -0.05f, 0.05f, cloth.Darkened(0.08f), 1, plain, (1.24f, back + 0.014f, back + 0.026f), (1.27f, back + 0.012f, back + 0.038f), (1.5f, back + 0.012f, back + 0.038f)); // Zipfel
    }

    /// <summary>Der Kragen der Kapuze auf den Schultern, in Maßen der Figur.</summary>
    private static void Drape(Builder b, Frame f, float over, Color cloth, Color edge)
    {
        b.On(Bone.Body, Vector3.Zero);
        float half = f.Yoke + over + 0.026f, deep = f.ChestDeep + over + 0.014f;
        b.Mid(half, 1.372f, 1.478f, -deep, deep, cloth);
        b.Mid(half + 0.006f, 1.362f, 1.384f, -(deep + 0.006f), deep + 0.006f, edge);
        b.Mid(0.1f, 1.29f, 1.366f, -(deep + 0.003f), -deep + 0.03f, cloth);
        b.Mid(0.05f, 1.245f, 1.295f, -(deep + 0.001f), -deep + 0.028f, edge);
    }

    // ---------------- Oberkörper ----------------

    private static void TorsoClothing(Builder b, Frame f, Outfit o)
    {
        b.On(Bone.Body, Vector3.Zero);
        if (o.Coat == ItemIds.FurCoat) FurCoat(b, f, o);
        else if (o.Coat == ItemIds.Parka) Parka(b, f, o);
        else if (Core.Content.Wardrobe.Info(o.Coat) is { } coat) // PlayerModel.Wardrobe.cs
        {
            if ((coat.Has(Core.Content.Trimming.Open) || coat.Look == Core.Content.Fashion.Blazer) && !Encased(o)) // vorn offen: darunter sieht man das Hemd
            {
                if (o.Shirt == ItemIds.LinenShirt) LinenShirt(b, f, o);
                else if (o.Shirt == ItemIds.FurVest) FurVest(b, f, o);
                else if (Core.Content.Wardrobe.Info(o.Shirt) is { } inner) GarbTop(b, f, o, inner, under: true);
            }
            GarbCoat(b, f, o, coat);
        }
        if (o.Coat != 0) // der Mantel deckt das Hemd ganz; von der Imkerjacke bleiben die Handschuhe
        {
            if (o.Shirt == ItemIds.BeeJacket) BeeGloves(b, f, false);
            return;
        }
        switch (o.Shirt)
        {
            case ItemIds.LinenShirt: LinenShirt(b, f, o); break;
            case ItemIds.BeeJacket: BeeJacket(b, f, o); break;
            case ItemIds.FurVest: FurVest(b, f, o); break;
            default:
                if (Core.Content.Wardrobe.Info(o.Shirt) is { } garb) GarbTop(b, f, o, garb, under: false);
                break;
        }
    }

    /// <summary>Die Lederhandschuhe der Imkerjacke, <paramref name="cuff"/>: mit der langen Stulpe über dem Ärmel.</summary>
    private static void BeeGloves(Builder b, Frame f, bool cuff)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            Fist(b, f, side, GloveLeather, 0.005f, 0.5f);
            b.Mid(f.Arm - 0.004f, -0.62f, -0.44f, -(f.Arm + 0.006f), f.Arm - 0.016f, GloveLeather, 0.5f); // Handgelenk
            if (!cuff) continue;
            b.Mid(f.Arm + 0.014f, -0.5f, -0.36f, -(f.Arm + 0.017f), f.Arm + 0.002f, GloveLeather, 0.5f);
            b.Mid(f.Arm + 0.018f, -0.376f, -0.352f, -(f.Arm + 0.021f), f.Arm + 0.006f, GloveLeather.Darkened(0.25f), 0.5f);
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Rüstung, die den ganzen Rumpf umschließt (alles außer der bloßen Brustscheibe): darunter darf nichts vorstehen.</summary>
    private static bool Encased(Outfit o) => o.Armor[ArmorSpot.Chest] is var chest
        && (chest.Padding is not null || chest.Chain is not null || chest.HasOuter && chest.Plate is not { Style: ToolStyle.Hammered });

    /// <summary>Wo Rüstung am Unterarm liegt, sähen die Bündchen der Kleidung heraus.</summary>
    private static bool ArmoredSleeves(Outfit o) => o.Armor[ArmorSpot.Forearms].Any;

    /// <summary>Leinenhemd: lange Ärmel, Kragen, verschnürter Ausschnitt und eine Kordel um die Mitte.</summary>
    private static void LinenShirt(Builder b, Frame f, Outfit o)
    {
        const float g = 0.01f;
        var linen = Tinted(o, ShirtSlot, Linen);
        b.Mid(f.Hip + 0.012f, 0.836f, 0.921f, -(f.HipDeep + 0.012f), f.HipDeep + 0.012f, linen);
        Shell(b, f, g, 0.9f, linen);
        if (o.Waist == 0) b.Mid(f.Hip + 0.016f, 0.874f, 0.906f, -(f.HipDeep + 0.016f), f.HipDeep + 0.016f, TrouserLinen.Darkened(0.25f), 0.6f);
        Front(b, f, g, -0.022f, 0.022f, 1.2f, 1.384f, 0.004f, linen.Darkened(0.16f));
        foreach (float y in new[] { 1.232f, 1.29f, 1.348f }) Front(b, f, g, -0.034f, 0.034f, y, y + 0.01f, 0.009f, Leather, 0);
        float deep = f.ChestDeep + g;
        if (!Encased(o)) b.Both(0.022f, 0.104f, 1.398f, 1.46f, -(deep + 0.004f), -f.ChestDeep + 0.04f, linen.Lightened(0.1f));
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            Sleeve(b, f, SleeveThick(ItemIds.LinenShirt), linen.Darkened(0.05f));
            if (ArmoredSleeves(o)) continue;
            b.Mid(f.Arm + 0.012f, -0.503f, -0.452f, -(f.Arm + 0.016f), f.Arm - 0.004f, linen.Darkened(0.2f));
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Imkerjacke: helles Leinen bis über die Hüfte, vorn eine Leiste mit Lederknöpfen, zwei Taschen, dazu Handschuhe aus Leder mit langer Stulpe.</summary>
    private static void BeeJacket(Builder b, Frame f, Outfit o)
    {
        const float g = 0.013f;
        bool bare = !Encased(o);
        b.Mid(f.Hip + 0.016f, 0.79f, 0.921f, -(f.HipDeep + 0.016f), f.HipDeep + 0.016f, Canvas);
        Shell(b, f, g, 0.9f, Canvas);
        b.Mid(f.Hip + 0.02f, 0.784f, 0.806f, -(f.HipDeep + 0.02f), f.HipDeep + 0.02f, Canvas.Darkened(0.16f), 0.6f); // Saum mit Zugband
        if (bare)
        {
            Front(b, f, g, -0.02f, 0.02f, 0.93f, 1.4f, 0.004f, Canvas.Darkened(0.1f));
            foreach (float y in new[] { 1.0f, 1.12f, 1.24f, 1.355f }) Front(b, f, g, -0.011f, 0.011f, y, y + 0.02f, 0.009f, Leather, 0.4f);
            float deep = f.HipDeep + 0.016f;
            b.Both(0.045f, 0.13f, 0.815f, 0.9f, -(deep + 0.008f), -deep + 0.004f, Canvas.Darkened(0.07f)); // Taschen mit Klappe
            b.Both(0.042f, 0.133f, 0.885f, 0.908f, -(deep + 0.012f), -deep + 0.004f, Canvas.Darkened(0.14f));
            b.Mid(f.Neck + 0.03f, 1.452f, 1.488f, -(f.Neck + 0.024f), f.Neck + 0.034f, Canvas.Darkened(0.06f)); // Stehkragen
        }
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            Sleeve(b, f, SleeveThick(ItemIds.BeeJacket), Canvas.Darkened(0.03f));
        }
        BeeGloves(b, f, !ArmoredSleeves(o));
    }

    /// <summary>Ärmellose Fellweste, vorn offen, mit hellem Pelzrand und einer Lederschnur.</summary>
    private static void FurVest(Builder b, Frame f, Outfit o)
    {
        const float g = 0.018f;
        Span<(float Low, float High, float Half, float Deep, float Gap)> parts =
        [
            // unter der Rüstung nicht so weit ausgestellt: bei schlanker Statur stünde sie an der Taille hervor
            (0.862f, 1.108f, Encased(o) ? f.Waist + g : MathF.Max(f.Hip + 0.01f, f.Waist + g),
                Encased(o) ? f.WaistDeep + g : MathF.Max(f.HipDeep + 0.01f, f.WaistDeep + g), 0.034f),
            (1.108f, 1.392f, f.Chest + g, f.ChestDeep + g, 0.058f),
        ];
        foreach (var (low, high, half, deep, gap) in parts)
        {
            b.Both(gap, half, low, high, -deep, 0, VestFur, 0.8f, FigurePattern.Fur);
            b.Mid(half, low, high, 0, deep, VestFur, 0.8f, FigurePattern.Fur); // der Rücken ist geschlossen
            b.Both(gap - 0.006f, gap + 0.02f, low + 0.003f, high - 0.003f, -(deep + 0.008f), -deep + 0.006f, FurTrim, 0.8f, FigurePattern.Fur);
        }
        float yoke = f.ChestDeep - 0.012f + g;
        b.Both(0.084f, f.Yoke + 0.008f, 1.386f, Encased(o) ? 1.43f : 1.468f, -yoke, yoke, VestFur, 0.8f, FigurePattern.Fur);
        b.Mid(0.09f, 1.384f, Encased(o) ? 1.428f : 1.457f, 0.04f, yoke - 0.002f, VestFur, 0.8f, FigurePattern.Fur); // hinten hoch bis in den Nacken
        float low0 = MathF.Max(f.Hip + 0.014f, f.Waist + g + 0.004f), deep0 = MathF.Max(f.HipDeep + 0.014f, f.WaistDeep + g + 0.004f);
        b.Mid(low0, 0.852f, 0.884f, -0.01f, deep0, FurTrim, 0.8f, FigurePattern.Fur);
        b.Both(0.028f, low0, 0.852f, 0.884f, -deep0, -0.01f, FurTrim, 0.8f, FigurePattern.Fur);
        if (Encased(o)) return;
        Front(b, f, g, -0.066f, 0.066f, 1.13f, 1.152f, 0.012f, Leather, 0.4f);
        b.Box(0.008f, 0.024f, 1.06f, 1.134f, -(f.ChestDeep + g + 0.018f), -(f.ChestDeep + g + 0.004f), Leather, 0.4f);
    }

    /// <summary>Langer Pelzmantel bis über die Knie, mit dickem Fellkragen, Knebelknöpfen und Gürtel.</summary>
    private static void FurCoat(Builder b, Frame f, Outfit o)
    {
        const float g = 0.024f;
        Shell(b, f, g, 0.9f, Fur, 0.8f, FigurePattern.Fur);
        b.Mid(f.Hip + g, 0.728f, 0.925f, -(f.HipDeep + g), f.HipDeep + g, Fur, 0.8f, FigurePattern.Fur);
        for (int side = -1; side <= 1; side += 2)
        {
            OnSkirt(b, f, side);
            float step = side > 0 ? 0.002f : 0, deep = f.HipDeep + g + 0.006f + step;
            b.Side(side, -0.006f, f.Hip + g + 0.008f, 0.5f - step, 0.8f - step, -deep, deep, Fur.Darkened(0.05f), 0.8f, FigurePattern.Fur);
            b.Side(side, -0.008f, f.Hip + g + 0.016f, 0.486f - step, 0.536f - step, -(deep + 0.008f), deep + 0.008f, FurTrim.Darkened(0.12f), 0.8f, FigurePattern.Fur);
        }
        b.On(Bone.Body, Vector3.Zero);
        if (!Encased(o)) // Knöpfe und Gürtel stießen durch die Rüstung
        {
            Front(b, f, g, -0.016f, 0.016f, 0.925f, 1.38f, 0.004f, Fur.Darkened(0.4f));
            foreach (float y in new[] { 1.0f, 1.11f, 1.22f }) Front(b, f, g, -0.042f, 0.042f, y, y + 0.02f, 0.011f, Horn, 0);
            float belt = f.HipDeep + g + 0.008f;
            if (o.Waist == 0) // sonst sitzt dort der eigene Gürtel
            {
                b.Mid(f.Hip + g + 0.006f, 0.866f, 0.93f, -belt, belt, Leather, 0.6f);
                b.Mid(0.04f, 0.86f, 0.936f, -(belt + 0.01f), -belt + 0.008f, Brass, 0.3f);
            }
        }

        var collar = FurTrim;
        if (o.Armor[ArmorSpot.Chest].Any) b.Mid(f.Neck + 0.036f, 1.452f, 1.5f, -(f.Neck + 0.028f), f.Neck + 0.04f, collar, 0.8f, FigurePattern.Fur);
        else
        {
            float deep = f.ChestDeep + g;
            b.Mid(f.Neck + 0.11f, 1.405f, 1.508f, 0.03f, deep + 0.022f, collar, 0.8f, FigurePattern.Fur);
            b.Both(f.Neck - 0.004f, f.Neck + 0.12f, 1.39f, 1.497f, -(deep + 0.012f), 0.042f, collar.Lightened(0.05f), 0.8f, FigurePattern.Fur);
            b.Both(0.018f, f.Neck + 0.07f, 1.3f, 1.4f, -(deep + 0.018f), -f.ChestDeep, collar.Darkened(0.08f), 0.8f, FigurePattern.Fur);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            Sleeve(b, f, SleeveThick(ItemIds.FurCoat), Fur, 0.8f, FigurePattern.Fur);
            if (ArmoredSleeves(o)) continue;
            b.Mid(f.Arm + 0.03f, -0.512f, -0.43f, -(f.Arm + 0.036f), f.Arm + 0.01f, FurTrim, 0.8f, FigurePattern.Fur);
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Umhang aus geflochtenem Gras über den Schultern, unten mit losen Halmen. Unter einer Rüstung sieht man nur seinen Rücken.</summary>
    private static void GrassCape(Builder b, Frame f, Outfit o)
    {
        bool armored = o.Armor[ArmorSpot.Chest].Any || o.Armor[ArmorSpot.Shoulders].Any;
        float half = f.ShoulderX + f.Arm + 0.018f;
        float deep = f.ChestDeep + MathF.Max(armored ? 0.046f : 0.018f, TorsoOver(o) + 0.006f); // über Mantel und Rüstung
        if (!armored)
        {
            b.Mid(half, 1.338f, 1.466f, -deep, deep, Grass, 0.7f, FigurePattern.Straw);
            b.Mid(f.Yoke - 0.02f, 1.458f, 1.488f, -(deep - 0.028f), deep - 0.028f, DryGrass, 0.7f, FigurePattern.Straw);
            b.Both(0.026f, f.Chest + 0.042f, 1.21f, 1.342f, -(deep + 0.006f), -f.ChestDeep + 0.008f, Grass.Darkened(0.06f), 0.7f, FigurePattern.Straw);
            Front(b, f, 0.034f, -0.04f, 0.04f, 1.352f, 1.372f, 0.002f, Leather, 0.4f);
            int n = 0;
            for (float x = 0.03f; x + 0.022f <= f.Chest + 0.042f; x += 0.03f, n++)
            {
                float length = 0.055f + n * 7 % 4 * 0.018f, z = deep + 0.004f - n % 2 * 0.004f;
                b.Both(x, x + 0.022f, 1.21f - length, 1.214f, -z, -(deep - 0.012f), n % 2 == 0 ? DryGrass : Grass, 0.7f, FigurePattern.Straw);
            }
        }
        else b.Mid(half, 1.33f, 1.47f, f.ChestDeep - 0.03f, deep + 0.008f, Grass, 0.7f, FigurePattern.Straw);
        // Halme seitlich an den Schultern
        for (int i = 0; i < 5; i++)
        {
            float z = -deep + 0.012f + i * (deep * 2 - 0.05f) / 4, length = 0.05f + i * 3 % 4 * 0.016f;
            if (armored && z < 0.05f) continue;
            b.Both(half - 0.014f, half + 0.006f + i % 2 * 0.003f, 1.338f - length, 1.342f, z, z + 0.026f, i % 2 == 0 ? DryGrass : Grass, 0.7f, FigurePattern.Straw);
        }
        float back = f.Chest + 0.046f;
        b.Mid(back, 1.0f, 1.345f, deep - 0.032f, deep + 0.012f, Grass.Darkened(0.03f), 0.7f, FigurePattern.Straw);
        int k = 0;
        for (float x = -back + 0.004f; x + 0.022f <= back; x += 0.029f, k++)
        {
            float length = 0.07f + k * 5 % 4 * 0.028f;
            b.Box(x, x + 0.022f, 1.0f - length, 1.004f, deep - 0.018f, deep + 0.006f + k % 2 * 0.004f, k % 2 == 0 ? DryGrass : Grass, 0.7f,
                FigurePattern.Straw);
        }
    }

    // ---------------- Beine ----------------

    private static void LegClothing(Builder b, Frame f, Outfit o)
    {
        switch (o.Trousers)
        {
            case ItemIds.LinenTrousers: Trousers(b, f, LegThick(o.Trousers), Tinted(o, LegsSlot, TrouserLinen), FigurePattern.None, Encased(o)); break;
            case ItemIds.BeeTrousers: Trousers(b, f, LegThick(o.Trousers), Canvas.Darkened(0.05f), FigurePattern.None, Encased(o)); break;
            case ItemIds.FurLeggings: Trousers(b, f, LegThick(o.Trousers), Pelt, FigurePattern.Fur, Encased(o)); break;
            case ItemIds.GrassSkirt:
                var thighs = o.Armor[ArmorSpot.Thighs]; // ganz umschlossene Schenkel: vom Rock bleibt nur das Band
                GrassSkirt(b, f, Encased(o), thighs.Chain is not null || thighs.HasOuter && thighs.Plate is null or { Style: ToolStyle.Refined });
                break;
            default:
                if (Core.Content.Wardrobe.Info(o.Trousers) is { } garb) GarbLegs(b, f, o, garb);
                break;
        }
        Skirts(b, f, o); // alle Säume der Garderobe, von innen nach außen (PlayerModel.Wardrobe.cs)
    }

    /// <summary>Hose bis zum Knöchel: aus Leinen mit Kordelzug, aus Fell mit Lederriemen um die Waden.</summary>
    private static void Trousers(Builder b, Frame f, float g, Color cloth, FigurePattern pattern, bool encased)
    {
        float grain = pattern == FigurePattern.None ? 1 : 0.8f;
        b.On(Bone.Body, Vector3.Zero);
        b.Mid(f.Hip + g, 0.724f, 0.921f, -(f.HipDeep + g), f.HipDeep + g, cloth, grain, pattern);
        float band = f.HipDeep + g + 0.004f;
        b.Mid(f.Hip + g + 0.004f, 0.89f, encased ? 0.912f : 0.932f, -band, band, cloth.Darkened(0.24f), grain, pattern);
        if (pattern == FigurePattern.None && !encased)
        {
            b.Box(-0.03f, -0.014f, 0.82f, 0.9f, -(band + 0.008f), -band + 0.006f, Linen, 0.3f);
            b.Box(0.008f, 0.024f, 0.842f, 0.904f, -(band + 0.01f), -band + 0.006f, Linen, 0.3f);
        }
        float w = f.Thigh, d = f.ThighDeep, sw = w - 0.011f, sd = d - 0.012f;
        for (int side = -1; side <= 1; side += 2)
        {
            OnThigh(b, f, side);
            Limb(b, f, side, w + g, 0.372f, 0.778f, -(d + g), d + g, cloth, grain, pattern);
            OnShin(b, f, side);
            Limb(b, f, side, sw + g, 0.094f, 0.432f, -(sd + g), sd + g, cloth.Darkened(0.04f), grain, pattern);
            if (pattern == FigurePattern.Fur)
                foreach (float y in new[] { 0.175f, 0.285f })
                    Limb(b, f, side, sw + g + 0.006f, y, y + 0.022f, -(sd + g + 0.006f), sd + g + 0.006f, Leather, 0.6f);
            else Limb(b, f, side, sw + g + 0.004f, 0.098f, 0.132f, -(sd + g + 0.004f), sd + g + 0.004f, cloth.Darkened(0.2f));
        }
    }

    /// <summary>
    /// Rock aus Grashalmen an einem geflochtenen Band; die Halme gehen mit den Beinen. Unter einem Panzer (<paramref name="pressed"/>)
    /// liegen sie eng an und schauen nur unter seinem Saum hervor; unter ganzen Beinlingen (<paramref name="covered"/>) sieht man
    /// nur das Band.
    /// </summary>
    private static void GrassSkirt(Builder b, Frame f, bool pressed, bool covered)
    {
        b.On(Bone.Body, Vector3.Zero);
        float puff = pressed ? -0.018f : 0; // um so viel rücken die Halme an den Leib
        float wide = f.Hip + 0.028f + puff, deep = f.HipDeep + 0.028f + puff;
        b.Mid(wide, 0.866f, pressed ? 0.914f : 0.93f, -deep, deep, DryGrass, 0.7f, FigurePattern.Straw); // unter Rüstung nicht über den Bund
        if (covered) return;
        for (int side = -1; side <= 1; side += 2)
        {
            OnSkirt(b, f, side);
            float top = side > 0 ? 0.889f : 0.891f, step = side > 0 ? 0.002f : 0;
            int i = 0;
            for (float o = -0.004f; o < f.Hip; o += 0.027f, i++)
            {
                float length = 0.31f + i * 7 % 5 * 0.026f, lift = i % 2 * 0.007f + step;
                var color = i % 2 == 0 ? Grass : DryGrass;
                float near = f.HipDeep + 0.008f + puff, far = f.HipDeep + 0.026f + lift + puff;
                b.Side(side, o, o + 0.023f, top - length, top, -far, -near, color, 0.7f, FigurePattern.Straw);
                b.Side(side, o, o + 0.023f, top - length - 0.014f, top - 0.001f, near, far, color, 0.7f, FigurePattern.Straw);
            }
            i = 0;
            for (float z = -f.HipDeep - 0.01f; z + 0.023f <= f.HipDeep + 0.022f; z += 0.028f, i++)
            {
                float length = 0.33f + i * 3 % 5 * 0.024f;
                b.Side(side, f.Hip + 0.008f + puff, f.Hip + 0.026f + i % 2 * 0.007f + puff, top - length, top - 0.002f, z, z + 0.023f,
                    i % 2 == 0 ? DryGrass : Grass, 0.7f, FigurePattern.Straw);
            }
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Füße ----------------

    private static void FootClothing(Builder b, Frame f, Outfit o)
    {
        if (Core.Content.Wardrobe.Info(o.Shoes) is { } garb)
        {
            GarbFeet(b, f, o, garb);
            return;
        }
        float sw = f.Thigh - 0.011f, sd = f.ThighDeep - 0.012f;
        var (half, front, back) = FootOf(f);
        var shoe = Tinted(o, FeetSlot, ShoeLinen);
        for (int side = -1; side <= 1; side += 2)
        {
            OnShin(b, f, side);
            switch (o.Shoes)
            {
                case ItemIds.FurBoots:
                    Limb(b, f, side, sw + 0.02f, 0.084f, 0.246f, -(sd + 0.02f), sd + 0.02f, Fur.Darkened(0.06f), 0.8f, FigurePattern.Fur);
                    Limb(b, f, side, sw + 0.031f, 0.222f, 0.27f, -(sd + 0.031f), sd + 0.031f, FurTrim, 0.8f, FigurePattern.Fur);
                    Limb(b, f, side, half + 0.016f, 0.006f, 0.118f, -(front + 0.05f), sd + 0.023f, Fur.Darkened(0.06f), 0.8f, FigurePattern.Fur);
                    Limb(b, f, side, half + 0.022f, -0.004f, 0.022f, -(front + 0.058f), sd + 0.029f, Leather.Darkened(0.2f), 0.5f);
                    Limb(b, f, side, sw + 0.026f, 0.128f, 0.152f, -(sd + 0.026f), sd + 0.026f, Leather, 0.6f);
                    break;

                case var gear when Core.Content.TravelIds.IsGear(gear): // geschnürte Lederstiefel, darunter sitzen Ski oder Kufen (PlayerModel.Travel.cs)
                    Limb(b, f, side, sw + 0.013f, 0.098f, 0.222f, -(sd + 0.014f), sd + 0.013f, Leather, 0.55f);
                    Limb(b, f, side, sw + 0.02f, 0.198f, 0.228f, -(sd + 0.021f), sd + 0.02f, ShoeLinen.Darkened(0.1f), 0.9f);
                    Limb(b, f, side, half + 0.012f, 0.012f, 0.102f, -(front + 0.03f), sd + 0.016f, Leather.Darkened(0.05f), 0.55f);
                    Limb(b, f, side, half + 0.018f, 0, 0.02f, -(front + 0.036f), sd + 0.021f, Leather.Darkened(0.35f), 0.5f);
                    for (int lace = 0; lace < 3; lace++) Limb(b, f, side, half - 0.03f, 0.108f + lace * 0.032f, 0.116f + lace * 0.032f, -(sd + 0.019f), -(sd + 0.004f), ShoeLinen, 0.6f);
                    break;

                case ItemIds.LinenShoes:
                    Limb(b, f, side, half + 0.008f, 0.001f, 0.084f, -(front + 0.036f), back + 0.012f, shoe);
                    Limb(b, f, side, sw + 0.004f, 0.07f, 0.155f, -(sd + 0.004f), sd + 0.004f, shoe.Lightened(0.08f));
                    Limb(b, f, side, half + 0.011f, -0.004f, 0.014f, -(front + 0.039f), back + 0.015f, shoe.Darkened(0.32f), 0.6f);
                    Limb(b, f, side, sw + 0.014f, 0.104f, 0.12f, -(sd + 0.014f), sd + 0.014f, Leather, 0.6f);
                    Limb(b, f, side, half - 0.022f, 0.074f, 0.092f, -(front - 0.03f), -(sd + 0.004f), Leather, 0.6f);
                    break;

                case ItemIds.GrassSandals: // Sohle und Riemen, die Zehen bleiben frei
                    Limb(b, f, side, half + 0.012f, -0.004f, 0.02f, -(front + 0.04f), back + 0.012f, Straw, 0.7f, FigurePattern.Straw);
                    Limb(b, f, side, half + 0.006f, 0.012f, 0.077f, -(front - 0.01f), -(front - 0.036f), DryGrass, 0.7f, FigurePattern.Straw);
                    Limb(b, f, side, half + 0.005f, 0.013f, 0.075f, -0.046f, -0.022f, DryGrass, 0.7f, FigurePattern.Straw);
                    Limb(b, f, side, sw - 0.009f, 0.095f, 0.117f, -(sd - 0.015f), sd - 0.015f, DryGrass, 0.7f, FigurePattern.Straw);
                    // der Riemen zwischen den Zehen
                    float toe = f.HipX - half + half * 0.67f;
                    b.Side(side, toe, toe + 0.016f, 0.014f, 0.072f, -(front + 0.012f), -(front - 0.014f), Grass, 0.7f, FigurePattern.Straw);
                    break;
            }
        }
        b.On(Bone.Body, Vector3.Zero);
    }
}
