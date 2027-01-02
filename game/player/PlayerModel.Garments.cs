using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Paket Kleidung an der Figur: Parka als Überzieher, Umhang, Poncho und Pelzüberwurf an der Schulter, Handschuhe und Fäustlinge,
/// Gesichtstuch und Schneemaske, dazu Holz- und Fellrüstung. Was außen liegt, rechnet mit allem darunter (Mantel, Rüstung), damit nichts
/// durchschaut; unter dem geschlossenen Helm, dem Panzerhandschuh und dem Umhang bleibt weg, was dort stecken würde.
/// </summary>
internal static partial class PlayerShapes
{
    private static readonly Color ParkaHide = new(0.43f, 0.35f, 0.23f);
    private static readonly Color Gloves = new(0.4f, 0.24f, 0.12f);
    private static readonly Color Wool = new(0.77f, 0.7f, 0.57f);
    private static readonly Color RustStripe = new(0.59f, 0.24f, 0.15f);
    private static readonly Color OchreStripe = new(0.73f, 0.49f, 0.26f);
    private static readonly Color BrownStripe = new(0.3f, 0.21f, 0.14f);
    private static readonly Color Birch = new(0.82f, 0.7f, 0.5f);
    private static readonly Color FaceLinen = new(0.78f, 0.73f, 0.61f);

    /// <summary>
    /// Die Holzlamellen der Holzrüstung sehen aus wie gegossene Lamellen, nur in der Farbe des Holzes; darum als eigenes „Material“ für die
    /// Formen (kein Metall der Welt).
    /// </summary>
    internal static readonly ToolMaterial WoodScales = ToolMaterials.All[0] with { Key = "wood", Color = (156, 108, 62), Style = ToolStyle.Cast };

    private static readonly Color SunGold = new(0.83f, 0.61f, 0.34f);

    private static Color BearColor(ArmorStuff hide, bool limb = false) => hide switch
    {
        ArmorStuff.PolarBear => new(0.87f, 0.85f, 0.78f),
        ArmorStuff.BlackBear => new(0.2f, 0.17f, 0.16f),
        ArmorStuff.PandaBear => limb ? new(0.15f, 0.13f, 0.13f) : new(0.91f, 0.89f, 0.84f),
        ArmorStuff.SunBear => new(0.14f, 0.11f, 0.1f),
        _ => new(0.41f, 0.28f, 0.18f),
    };

    /// <summary>Das Fell eines Stücks, das in den Formen des Leders gebaut wurde: die neue Farbe und das Muster. <paramref name="limb"/>: Arm oder Bein.</summary>
    private static (Color Color, float Grain, FigurePattern Pattern) Furred(ArmorStuff hide, Color color, float grain, FigurePattern pattern, bool limb)
    {
        var fur = BearColor(hide, limb);
        if (color == Buckle) return (Horn, grain, pattern);                          // Knochen statt Messing
        if (color == Burnish) return (hide == ArmorStuff.SunBear ? SunGold : fur.Lerp(FurTrim, 0.55f), 0.8f, FigurePattern.Fur); // heller Pelzrand
        if (pattern == FigurePattern.Stitch || color == Rawhide) return (fur.Darkened(0.3f), 0.8f, FigurePattern.Fur); // im Pelz sieht man weder Naht noch helles Garn
        if (pattern != FigurePattern.Leather) return (color, grain, pattern);
        float shade = Mathf.Clamp(color.Luminance / Tan.Luminance, 0.55f, 1.35f);
        return (new Color(Mathf.Min(1, fur.R * shade), Mathf.Min(1, fur.G * shade), Mathf.Min(1, fur.B * shade)), 0.8f, FigurePattern.Fur);
    }

    /// <summary>Alles ab <paramref name="from"/> in Fell; <paramref name="limb"/>: ein Teil an Arm oder Bein.</summary>
    private static void Furry(Builder b, int from, ArmorStuff hide, bool limb = false)
    {
        for (int i = from; i < b.List.Count; i++)
        {
            var c = b.List[i];
            var (color, grain, pattern) = Furred(hide, c.Color, c.Grain, c.Pattern, limb);
            b.List[i] = c with { Color = color, Grain = grain, Pattern = pattern };
        }
    }

    private static void Furry(List<ArmRing> rings, int from, ArmorStuff hide)
    {
        for (int i = from; i < rings.Count; i++)
        {
            var (color, grain, pattern) = Furred(hide, rings[i].Color, rings[i].Grain, rings[i].Pattern, true);
            rings[i] = rings[i] with { Color = color, Grain = grain, Pattern = pattern };
        }
    }

    /// <summary>Zwei runde Bärenohren oben auf der Fellhaube (in den Maßen des Kopfes).</summary>
    private static void BearEars(Builder b, ArmorStuff hide)
    {
        var fur = BearColor(hide, true); // beim Panda schwarze Ohren
        b.Both(0.095f, 0.185f, 1.885f, 1.975f, -0.028f, 0.032f, fur.Darkened(0.06f), 0.8f, FigurePattern.Fur);
        b.Both(0.112f, 0.168f, 1.975f, 1.998f, -0.024f, 0.028f, fur.Darkened(0.06f), 0.8f, FigurePattern.Fur);
        b.Both(0.115f, 0.165f, 1.915f, 1.958f, -0.037f, -0.026f, fur.Lerp(FurTrim, 0.55f), 0.8f, FigurePattern.Fur); // Innenohr
    }

    /// <summary>Struppiger Fellkragen am Fellharnisch, rund um den Hals und vorn quer unter dem Kinn; unter Umhang oder Überwurf bleibt er weg.</summary>
    private static void BearCollar(Builder b, Frame f, Outfit o, float g, ArmorStuff hide)
    {
        if (o.Shoulder != 0) return;
        var pale = hide == ArmorStuff.SunBear ? SunGold : BearColor(hide).Lerp(FurTrim, 0.4f); // beim Sonnenbären der helle Halsfleck
        const FigurePattern fur = FigurePattern.Fur;
        float deep = f.ChestDeep + g + 0.022f, top = 1.458f + g;
        b.On(Bone.Body, Vector3.Zero);
        b.Both(f.Neck + 0.004f, f.Neck + 0.085f, 1.395f, top + 0.012f, -deep, deep, pale, 0.8f, fur);
        b.Mid(f.Neck + 0.012f, 1.398f, top + 0.008f, f.Neck, deep + 0.003f, pale.Darkened(0.06f), 0.8f, fur);
        for (int i = -2; i <= 2; i++) // Zotteln am Rücken
            b.Box(i * 0.055f - 0.022f, i * 0.055f + 0.022f, 1.33f - (i & 1) * 0.03f, 1.4f, deep - 0.014f, deep + 0.006f, pale.Darkened(0.1f), 0.8f, fur);
        for (int i = -4; i < 4; i++) // vorn ein Wulst quer von Schulter zu Schulter, unten zottig
            b.Box(i * 0.045f, (i + 1) * 0.045f, 1.386f - (i & 1) * 0.022f, 1.424f + g + (i is -1 or 0 ? 0 : 0.014f),
                -(deep + 0.004f + (i & 1) * 0.004f), -(deep - 0.022f), pale.Darkened((i & 1) * 0.08f), 0.8f, fur);
    }

    /// <summary>Behelfspanzer: senkrechte Holzscheite vor Brust und Rücken, mit Zwirn quer gebunden und über die Schultern gehängt.</summary>
    private static void MakeshiftChest(Builder b, Frame f, float g)
    {
        var wood = MetalColor(WoodScales);
        float front = f.ChestDeep + g, half = f.Chest - 0.012f, w = half * 2 / 6;
        b.On(Bone.Body, Vector3.Zero);
        for (int i = 0; i < 6; i++)
        {
            float x0 = -half + i * w + 0.003f, x1 = x0 + w - 0.006f;
            float low = 0.985f + i % 2 * 0.014f, high = 1.372f - (i is 0 or 5 ? 0.028f : 0) + i % 3 * 0.006f;
            var c = i % 2 == 0 ? wood : wood.Darkened(0.16f);
            b.Box(x0, x1, low, high, -(front + 0.024f + i % 2 * 0.003f), -(front - 0.004f), c, 0.6f);
            b.Box(x0, x1, low, high, front - 0.004f, front + 0.024f + i % 2 * 0.003f, c, 0.6f);
        }
        foreach (float y in new[] { 1.05f, 1.27f }) // die Schnüre ringsum
            b.Mid(half + 0.008f, y, y + 0.02f, -(front + 0.031f), front + 0.031f, Rawhide, 0.4f);
        float top = 1.452f + g;
        b.Both(f.Neck + 0.02f, f.Neck + 0.045f, 1.35f, top, -(front + 0.012f), front + 0.012f, Rawhide.Darkened(0.2f), 0.4f);
    }

    // ---------------- Mantel ----------------

    /// <summary>Parka: gestepptes Leder bis auf die Hüften, Pelzkragen und Pelzbündchen, Knebel; die Kapuze liegt auf dem Rücken.</summary>
    private static void Parka(Builder b, Frame f, Outfit o)
    {
        const float g = 0.026f;
        const FigurePattern fur = FigurePattern.Fur;
        var seam = ParkaHide.Darkened(0.25f);
        Shell(b, f, g, 0.9f, ParkaHide, 0.7f);
        b.Mid(f.Hip + g, 0.718f, 0.925f, -(f.HipDeep + g), f.HipDeep + g, ParkaHide, 0.7f);
        b.Mid(f.Hip + g + 0.007f, 0.708f, 0.752f, -(f.HipDeep + g + 0.007f), f.HipDeep + g + 0.007f, FurTrim, 0.8f, fur); // Pelzsaum
        b.Mid(f.Hip + g + 0.003f, 0.83f, 0.839f, -(f.HipDeep + g + 0.003f), f.HipDeep + g + 0.003f, seam, 0.3f);
        if (!Encased(o))
        {
            foreach (float y in new[] { 1.02f, 1.2f }) // Steppnähte
                b.Mid((y < 1.11f ? f.Waist : f.Chest) + g + 0.003f, y, y + 0.009f, -((y < 1.11f ? f.WaistDeep : f.ChestDeep) + g + 0.003f),
                    (y < 1.11f ? f.WaistDeep : f.ChestDeep) + g + 0.003f, seam, 0.3f);
            Front(b, f, g, -0.018f, 0.018f, 0.86f, 1.4f, 0.006f, seam);
            foreach (float y in new[] { 0.99f, 1.11f, 1.23f, 1.34f }) Front(b, f, g, -0.045f, 0.045f, y, y + 0.018f, 0.012f, Horn, 0);
        }
        float collar = o.Armor[ArmorSpot.Chest].Any ? 0.034f : 0.07f;
        b.Mid(f.Neck + collar, 1.44f, 1.502f, -(f.Neck + collar - 0.012f), f.Neck + collar, FurTrim, 0.8f, fur);
        if (o.Shoulder == 0) // unter Umhang oder Überwurf steckt die Kapuze darunter
        {
            float back = f.ChestDeep + MathF.Max(g, TorsoOver(o)) - 0.004f;
            b.Mid(0.13f, 1.3f, 1.44f, back, back + 0.052f, ParkaHide.Darkened(0.06f), 0.7f);
            b.Mid(0.085f, 1.245f, 1.304f, back, back + 0.04f, ParkaHide.Darkened(0.12f), 0.7f);
            b.Mid(0.146f, 1.425f, 1.475f, back - 0.002f, back + 0.064f, FurTrim, 0.8f, fur);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            Sleeve(b, f, SleeveThick(ItemIds.Parka), ParkaHide, 0.7f);
            if (ArmoredSleeves(o)) continue;
            b.Mid(f.Arm + 0.028f, -0.51f, -0.442f, -(f.Arm + 0.033f), f.Arm + 0.009f, FurTrim, 0.8f, fur);
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Schulter ----------------

    /// <summary>So tief vor und hinter der Körpermitte liegt, was über Kleidung und Rüstung an der Schulter hängt.</summary>
    private static float ShoulderDeep(Frame f, Outfit o) => f.ChestDeep + MathF.Max(0.02f, TorsoOver(o) + 0.009f);

    /// <summary>Umhang, Poncho oder Überwurf: nach Mantel und Rüstung gebaut, er liegt außen.</summary>
    private static void ShoulderWear(Builder b, Frame f, Outfit o)
    {
        b.On(Bone.Body, Vector3.Zero);
        switch (o.Shoulder)
        {
            case ItemIds.GrassCape: GrassCape(b, f, o); break;
            case ItemIds.LinenCape: LinenCape(b, f, o); break;
            case ItemIds.Poncho: Poncho(b, f, o); break;
            case ItemIds.FurWrap: FurWrapCloth(b, f, o); break;
            case Selfcraft.Core.Content.Explore.ExploreIds.Glider: PackedGlider(b, f, o); break;
            case Selfcraft.Core.Content.DyeingIds.Parachute: PackedParachute(b, f, o); break; // content/Dyeing.cs
            default:
                if (Core.Content.Wardrobe.Info(o.Shoulder) is { } garb) GarbShoulder(b, f, o, garb); // PlayerModel.Wardrobe.Over.cs
                break;
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Der zusammengelegte Gleitschirm auf dem Rücken: eine Tuchrolle zwischen zwei Stangen, mit zwei Riemen über die Brust.</summary>
    private static void PackedGlider(Builder b, Frame f, Outfit o)
    {
        float back = ShoulderDeep(f, o) - 0.008f, front = f.ChestDeep + TorsoOver(o);
        b.Mid(0.15f, 0.98f, 1.4f, back, back + 0.11f, HoodLinen);
        b.Mid(0.155f, 1.11f, 1.15f, back - 0.004f, back + 0.116f, Leather);
        b.Mid(0.155f, 1.27f, 1.31f, back - 0.004f, back + 0.116f, Leather);
        b.Both(0.165f, 0.195f, 0.9f, 1.5f, back + 0.02f, back + 0.05f, Birch.Darkened(0.35f));
        b.Both(0.09f, 0.125f, 1.14f, 1.45f, -(front + 0.014f), -(front - 0.012f), Leather);
    }

    /// <summary>Leinenumhang: über die Schultern, hinten in Falten bis an die Schenkel, vorn mit Messingschließe.</summary>
    private static void LinenCape(Builder b, Frame f, Outfit o)
    {
        var cloth = Tinted(o, Garments.ShoulderSlot, HoodLinen);
        var fold = cloth.Darkened(0.17f);
        float deep = ShoulderDeep(f, o);
        bool pauldrons = o.Armor[ArmorSpot.Shoulders].Any;
        float half = pauldrons ? f.Yoke : f.ShoulderX + f.Arm * 0.35f;
        float top = 1.45f + MathF.Max(0.02f, TorsoOver(o)) * 0.6f;
        b.Both(f.Neck + 0.012f, half, 1.428f, top, -(deep - 0.008f), deep, cloth, 0.9f);
        b.Mid(f.Neck + 0.02f, 1.43f, top, f.Neck, deep, cloth, 0.9f); // hinten bis in den Nacken
        b.Both(f.Chest - 0.085f, f.Chest + 0.026f, 1.35f, 1.432f, -(deep + 0.002f), -(deep - 0.02f), cloth, 0.9f);
        b.Mid(f.Chest - 0.02f, 1.39f, 1.405f, -(deep + 0.01f), -(deep - 0.004f), Leather, 0.5f);
        b.Mid(0.028f, 1.38f, 1.418f, -(deep + 0.018f), -(deep - 0.004f), Brass, 0.3f);
        // der Rücken in drei Bahnen, jede ein wenig weiter hinten und breiter
        float low = MathF.Max(f.HipDeep + LegThick(o.Trousers) + CoatLift(o) + 0.026f, new Tape(b, f).Rear(-f.Hip, f.Hip, 0.7f, 0.95f) + 0.022f); // auch über Gürtel und Rock
        (float From, float To, float Half, float Z)[] rows =
        [
            (1.19f, 1.446f, f.Chest + 0.05f, deep),
            (0.95f, 1.192f, f.Chest + 0.062f, MathF.Max(deep + 0.004f, low - 0.006f)),
            (0.7f, 0.952f, f.Chest + 0.072f, MathF.Max(deep + 0.009f, low + 0.004f)),
        ];
        foreach (var (from, to, wide, z) in rows)
        {
            b.Mid(wide, from, to, z - 0.02f, z + 0.006f, cloth, 0.9f);
            foreach (float x in new[] { -0.55f, 0f, 0.55f }) b.Box(x * wide - 0.012f, x * wide + 0.012f, from + 0.003f, to - 0.003f, z, z + 0.012f, fold, 0.9f);
        }
        var (_, _, hem, end) = rows[2];
        b.Mid(hem + 0.005f, 0.695f, 0.72f, end - 0.024f, end + 0.014f, fold.Darkened(0.12f), 0.6f);
    }

    /// <summary>Poncho: Tuch vorn und hinten bis zum Gürtel, über die Schultern, an den Seiten offen; Streifen und Fransen.</summary>
    private static void Poncho(Builder b, Frame f, Outfit o)
    {
        float deep = ShoulderDeep(f, o) + 0.004f, half = f.Chest + 0.05f;
        bool pauldrons = o.Armor[ArmorSpot.Shoulders].Any;
        float over = pauldrons ? f.Yoke + 0.01f : f.ShoulderX + f.Arm * 0.55f;
        float top = 1.452f + MathF.Max(0.02f, TorsoOver(o)) * 0.6f;
        b.Both(f.Neck + 0.008f, over, 1.43f, top, -deep, deep, Wool, 0.9f);
        foreach (int front in new[] { -1, 1 })
        {
            float z0 = MathF.Min(front * deep, front * (deep - 0.018f)), z1 = MathF.Max(front * deep, front * (deep - 0.018f));
            float neck = front < 0 ? 1.4f : 1.432f;
            b.Mid(half - 0.02f, 1.2f, neck, z0, z1, Wool, 0.9f);
            b.Mid(half, 0.99f, 1.202f, z0 + front * 0.004f, z1 + front * 0.004f, Wool, 0.9f);
            void Stripe(float y, float high, Color color, float wide) =>
                b.Mid(wide + 0.002f, y, y + high, z0 + front * 0.007f, z1 + front * 0.007f, color, 0.8f);
            Stripe(1.012f, 0.022f, BrownStripe, half);
            Stripe(1.05f, 0.036f, OchreStripe, half);
            Stripe(1.098f, 0.022f, BrownStripe, half);
            Stripe(1.24f, 0.05f, RustStripe, half - 0.02f);
            for (float x = -half + 0.008f; x + 0.014f <= half; x += 0.034f) // Fransen
                b.Box(x, x + 0.014f, 0.93f, 0.992f, z0 + front * 0.006f, z1 + front * 0.002f, Wool.Darkened(0.18f), 0.8f, FigurePattern.Straw);
        }
        if (!pauldrons) b.Both(over - 0.05f, over - 0.028f, 1.428f, top + 0.004f, -(deep + 0.003f), deep + 0.003f, RustStripe, 0.8f);
    }

    /// <summary>Pelzüberwurf: dicker Pelz um Schultern und Rücken, heller Kragen, vorn mit Knochenknebel.</summary>
    private static void FurWrapCloth(Builder b, Frame f, Outfit o)
    {
        const FigurePattern fur = FigurePattern.Fur;
        float deep = ShoulderDeep(f, o) + 0.012f;
        float half = o.Armor[ArmorSpot.Shoulders].Any ? f.Yoke + 0.012f : f.ShoulderX + f.Arm * 0.7f;
        float top = 1.458f + MathF.Max(0.02f, TorsoOver(o)) * 0.6f;
        b.Both(f.Neck + 0.02f, half, 1.392f, top, -deep, deep, Fur, 0.8f, fur);
        b.Mid(f.Neck + 0.03f, 1.39f, top, f.Neck, deep, Fur, 0.8f, fur);
        b.Both(0.022f, f.Chest + 0.034f, 1.3f, 1.396f, -(deep + 0.004f), -(deep - 0.035f), Fur, 0.8f, fur);
        b.Mid(f.Chest + 0.066f, 1.21f, 1.396f, deep - 0.035f, deep + 0.012f, Fur, 0.8f, fur);
        b.Mid(f.Chest + 0.03f, 1.13f, 1.214f, deep - 0.032f, deep + 0.004f, Fur.Darkened(0.08f), 0.8f, fur);
        var pale = Fur.Lerp(FurTrim, 0.4f);
        b.Both(f.Neck - 0.002f, f.Neck + 0.07f, 1.425f, top + 0.024f, -(deep + 0.012f), 0.03f, pale, 0.8f, fur);
        b.Mid(f.Neck + 0.08f, 1.43f, top + 0.018f, 0.028f, deep + 0.014f, pale.Darkened(0.05f), 0.8f, fur);
        b.Mid(0.052f, 1.33f, 1.352f, -(deep + 0.018f), -(deep - 0.004f), Horn, 0);
        if (!o.Armor[ArmorSpot.Shoulders].HasOuter) return;
        // Schulterstücke reichen höher als der Überwurf: Er liegt obenauf und geht mit dem Arm, sonst verschwände er zwischen ihnen
        float r = f.Arm + ArmThick(o) + 0.07f;
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            b.Mid(r, 0.1f, 0.14f, -r, r, Fur, 0.8f, fur);
            b.Side(side, r - 0.024f, r + 0.008f, 0.03f, 0.106f, -(r - 0.008f), r - 0.008f, Fur.Darkened(0.08f), 0.8f, fur);
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Hände ----------------

    /// <summary>Handschuhe oder Fäustlinge; im Panzerhandschuh sieht man sie nicht, unter Armzeug und Mantel fehlt die Stulpe.</summary>
    private static void HandWear(Builder b, Frame f, Outfit o)
    {
        if (o.Hands == 0 || o.Armor[ArmorSpot.Forearms].Plate is { Style: ToolStyle.Refined }) return;
        if (Core.Content.Wardrobe.Info(o.Hands) is { } garb)
        {
            GarbHands(b, f, o, garb);
            return;
        }
        bool mittens = o.Hands == ItemIds.FurMittens;
        bool cuff = !ArmoredSleeves(o) && o.Coat == 0;
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            var wrist = mittens ? Fur : Gloves;
            b.Mid(f.Arm - 0.004f, -0.62f, -0.5f, -(f.Arm + 0.006f), f.Arm - 0.016f, wrist, 0.6f, mittens ? FigurePattern.Fur : FigurePattern.None);
            if (mittens)
            {
                const FigurePattern fur = FigurePattern.Fur;
                float h = f.Hand + 0.019f;
                b.Mid(h, -0.76f, -0.6f, -0.114f, 0.062f, Fur, 0.8f, fur);
                b.Side(-side, h - 0.016f, h + 0.028f, -0.708f, -0.628f, -0.124f, -0.05f, Fur.Darkened(0.06f), 0.8f, fur); // Daumen
                b.Mid(h + 0.007f, -0.622f, -0.59f, -0.121f, 0.069f, FurTrim, 0.8f, fur);
                continue;
            }
            Fist(b, f, side, Gloves, 0.008f, 0.5f);
            b.Mid(f.Hand + 0.012f, -0.632f, -0.616f, -0.099f, 0.057f, Gloves.Darkened(0.3f), 0.4f);
            if (cuff) b.Mid(f.Arm + 0.012f, -0.53f, -0.462f, -(f.Arm + 0.016f), f.Arm - 0.002f, Gloves.Darkened(0.12f), 0.5f);
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Gesicht ----------------

    /// <summary>Gesichtstuch oder Schneemaske, in den Maßen des Kopfes (Blick nach −Z); ein eigenes Visier deckt die Augen schon.</summary>
    private static void FaceWear(Builder b, Outfit o)
    {
        if (o.Face == 0) return;
        if (Core.Content.Wardrobe.Info(o.Face) is { } garb)
        {
            GarbFace(b, o, garb);
            return;
        }
        b.On(Bone.Body, new Vector3(0, -HeadRise, 0));
        bool mask = o.Face == ItemIds.SnowMask;
        var linen = Tinted(o, Garments.FaceSlot, FaceLinen);
        var cloth = mask ? FaceLinen.Darkened(0.14f) : linen;
        float upper = mask ? 1.632f : 1.628f;
        b.Mid(0.17f, 1.525f, upper, -0.216f, -0.172f, cloth, 0.9f);
        b.Mid(0.128f, 1.492f, 1.527f, -0.214f, -0.172f, cloth.Darkened(0.04f), 0.9f);
        b.Mid(0.07f, 1.462f, 1.494f, -0.212f, -0.172f, cloth, 0.9f);
        b.Mid(0.028f, 1.57f, 1.624f, -0.222f, -0.21f, cloth.Darkened(0.06f), 0.9f); // über der Nase
        b.Both(0.17f, 0.196f, 1.596f, upper, -0.19f, 0.02f, cloth.Darkened(0.1f), 0.9f); // Band zum Nacken
        if (!mask)
        {
            b.Mid(0.174f, 1.606f, upper + 0.004f, -0.218f, -0.18f, cloth.Darkened(0.16f), 0.6f);
            return;
        }
        if (o.Armor[ArmorSpot.Visor].HasOuter) return;
        var dark = Birch.Darkened(0.3f);
        b.Mid(0.188f, 1.676f, 1.702f, -0.212f, -0.176f, Birch, 0.5f);
        b.Mid(0.188f, 1.632f, 1.654f, -0.212f, -0.176f, Birch, 0.5f);
        b.Both(0.148f, 0.188f, 1.652f, 1.678f, -0.212f, -0.176f, Birch.Darkened(0.06f), 0.5f);
        b.Mid(0.028f, 1.652f, 1.678f, -0.214f, -0.176f, Birch, 0.5f);
        b.Both(0.026f, 0.15f, 1.652f, 1.678f, -0.196f, -0.176f, Slit, 0); // die Sehschlitze
        b.Mid(0.19f, 1.696f, 1.704f, -0.215f, -0.2f, dark, 0.4f);
        b.Both(0.184f, 0.199f, 1.654f, 1.678f, -0.196f, 0.02f, Leather, 0.5f); // Riemen um den Kopf
    }
}
