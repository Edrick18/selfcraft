using System;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Players;

namespace Selfcraft.Game.Player;

/// <summary>
/// Kopf mit Gesicht, die neun Frisuren und die sechs Bärte. In den Zahlen hier reicht der Kopf von y 1,475 bis 1,845 (vorn ist
/// z = −0,175); in der Figur sitzt alles um <see cref="HeadRise"/> höher, damit der Hals zu sehen ist.
/// </summary>
internal static partial class PlayerShapes
{
    private const float HeadRise = 0.02f, HeadTop = 1.845f;

    /// <summary>
    /// Was eine Kopfbedeckung verdeckt: Haare oberhalb von <paramref name="Front"/> (Stirn) bzw. <paramref name="Back"/> (Seiten und
    /// Hinterkopf) verschwinden darunter, dazu die Ohren oder gleich das ganze Gesicht. Der Kopf selbst endet unter runden Kuppeln bei
    /// <paramref name="Top"/>, sonst stießen seine Ecken hindurch.
    /// </summary>
    private readonly record struct HeadCover(float Front, float Back, bool Ears, bool Face, float Top = HeadTop);

    private static HeadCover CoverOf(Outfit o)
    {
        var helm = o.Armor[ArmorSpot.Helm];
        if (!helm.Any)
            return o.Hat switch
            {
                ItemIds.FurHat => new(1.76f, 1.70f, true, false, 1.785f),
                ItemIds.StrawHat or ItemIds.BeeHat or Core.Content.Forage.ForageIds.Conehat or Core.Content.Forage.ForageIds.LargeConehat => new(1.8f, 1.8f, false, false, 1.806f),
                ItemIds.LinenHood => new(1.795f, 1.0f, true, false, 1.822f),
                _ => Core.Content.Wardrobe.Info(o.Hat) is { } g ? GarbCover(g) : new(9, 9, false, false),
            };
        // Schuppen-, Lamellenhelm, Brigantinenkappe und Lederhaube sitzen tief über Ohren und Nacken, das Gesicht bleibt frei
        HeadCover cover = helm.IsLate ? helm.Form switch
        {
            ArmorForm.Welding => new(1.755f, 1.0f, true, false, 1.768f),
            ArmorForm.Splinter => new(1.75f, 1.64f, true, false, 1.768f),
            ArmorForm.Diving => new(1.4f, 1.4f, true, true, 1.72f), // Content/Late: rundum geschlossen
            ArmorForm.Titan => new(1.75f, 1.56f, true, false, 1.768f),
            _ => new(1.76f, 1.64f, true, false, 1.77f),
        } : helm.Form != ArmorForm.Plate && helm.HasOuter ? new(1.75f, 1.56f, true, false, 1.77f) : helm.Plate?.Style switch
        {
            ToolStyle.Hammered => new(1.746f, 1.746f, true, false, 1.77f),
            ToolStyle.Cast => new(1.75f, 1.58f, false, false, 1.77f),
            ToolStyle.Forged => new(1.746f, 1.7f, false, false, 1.77f),
            ToolStyle.Refined => new(1.47f, 1.47f, true, true, 1.77f),
            _ => new(9, 9, false, false),
        };
        // unter der Polster- oder Kettenhaube stecken Haar und Ohren
        return helm.Padding is null && helm.Chain is null ? cover : new(MathF.Min(cover.Front, 1.775f), 1.0f, true, cover.Face, 1.776f);
    }

    private static void Head(Builder b, Appearance look, Frame f, Outfit o)
    {
        var skin = ColorOf(look, Feature.Skin);
        var hair = ColorOf(look, Feature.HairColor);
        var iris = ColorOf(look, Feature.Eyes);
        b.On(Bone.Body, Vector3.Zero);
        b.Mid(f.Neck, 1.43f, 1.52f, -0.075f, 0.075f, skin.Darkened(0.1f), 0.4f);
        b.On(Bone.Body, new Vector3(0, -HeadRise, 0));
        var cover = CoverOf(o);
        b.Mid(0.185f, 1.475f, cover.Top, -0.175f, 0.175f, skin, 0.4f);

        if (!cover.Ears)
        {
            b.Both(0.18f, 0.215f, 1.6f, 1.7f, -0.022f, 0.045f, skin, 0.4f);
            b.Both(0.205f, 0.2185f, 1.622f, 1.678f, -0.006f, 0.028f, skin.Darkened(0.18f), 0.4f);
        }
        if (!cover.Face) Face(b, skin, hair, iris);

        int from = b.List.Count;
        Hair(b, look.Hair, hair, skin, Leather);
        b.Clip(from, cover.Front + HeadRise, cover.Back + HeadRise);
        from = b.List.Count;
        Beard(b, look.Beard, hair, skin, f, o.Shoulder == 0 ? TorsoOver(o) : TorsoOver(o) + 0.026f); // vor dem Umhang
        // unter dem geschlossenen Helm bleibt nur, was auf der Brust liegt
        if (cover.Face) b.Clip(from, cover.Front + HeadRise, cover.Back + HeadRise);
        Headgear(b, f, o);
        if (!cover.Face) FaceWear(b, o); // PlayerModel.Garments.cs
        Headlamp(b, o);
    }

    private static void Face(Builder b, Color skin, Color hair, Color iris)
    {
        // Augen (Weiß, Iris, Pupille, Glanzlicht), Brauen in der Haarfarbe, Nase und Mund
        b.Both(0.044f, 0.136f, 1.64f, 1.687f, -0.181f, -0.165f, new Color(0.95f, 0.94f, 0.91f), 0);
        b.Both(0.056f, 0.104f, 1.6415f, 1.6855f, -0.184f, -0.17f, iris, 0);
        b.Both(0.068f, 0.092f, 1.652f, 1.676f, -0.1865f, -0.175f, new Color(0.08f, 0.06f, 0.06f), 0);
        foreach (int side in new[] { -1, 1 }) // das Licht fällt für beide Augen von derselben Seite
        {
            float x = side * 0.08f;
            b.Box(x - 0.014f, x - 0.002f, 1.666f, 1.678f, -0.189f, -0.18f, new Color(1, 1, 1), 0);
        }
        b.Both(0.038f, 0.146f, 1.702f, 1.727f, -0.189f, -0.168f, hair.Darkened(0.22f));
        b.Mid(0.026f, 1.592f, 1.668f, -0.2f, -0.17f, skin.Darkened(0.05f), 0.3f);
        b.Mid(0.034f, 1.584f, 1.614f, -0.21f, -0.172f, skin.Darkened(0.09f), 0.3f);
        var lips = skin.Lerp(new Color(0.55f, 0.16f, 0.15f), 0.55f);
        b.Mid(0.055f, 1.536f, 1.558f, -0.182f, -0.165f, lips, 0.2f);
    }

    private static void Hair(Builder b, HairStyle style, Color hair, Color skin, Color band)
    {
        var dark = hair.Darkened(0.14f);
        var light = hair.Lightened(0.09f);
        var tie = band.Darkened(0.1f); // Haarband aus Leder
        switch (style)
        {
            case HairStyle.Short:
                b.Mid(0.198f, 1.806f, 1.878f, -0.19f, 0.19f, hair);
                b.Mid(0.194f, 1.6f, 1.81f, 0.15f, 0.194f, hair);
                b.Both(0.17f, 0.196f, 1.7f, 1.812f, -0.092f, 0.153f, hair);
                b.Both(0.172f, 0.1935f, 1.642f, 1.705f, -0.089f, -0.036f, dark);
                b.Both(0.168f, 0.1925f, 1.628f, 1.704f, 0.058f, 0.155f, dark);
                b.Mid(0.187f, 1.776f, 1.809f, -0.186f, -0.16f, dark);
                b.Box(-0.13f, 0.16f, 1.87f, 1.89f, -0.15f, 0.12f, light);
                break;

            case HairStyle.SideParted:
                b.Box(-0.199f, -0.082f, 1.806f, 1.87f, -0.189f, 0.192f, dark);
                b.Box(-0.064f, 0.202f, 1.804f, 1.896f, -0.194f, 0.194f, hair);
                b.Box(-0.083f, -0.063f, 1.808f, 1.85f, -0.1875f, 0.19f, skin.Lerp(hair, 0.45f), 0.4f); // der Scheitel
                b.Box(-0.03f, 0.19f, 1.89f, 1.912f, -0.17f, 0.11f, light);
                // die Tolle fällt schräg über die Stirn
                b.Box(-0.06f, 0.07f, 1.773f, 1.81f, -0.198f, -0.16f, hair);
                b.Box(0.06f, 0.1965f, 1.744f, 1.812f, -0.196f, -0.158f, hair);
                b.Box(0.13f, 0.2005f, 1.7f, 1.748f, -0.1925f, -0.12f, dark);
                b.Box(-0.196f, -0.078f, 1.784f, 1.81f, -0.1855f, -0.16f, dark);
                b.Mid(0.195f, 1.61f, 1.81f, 0.15f, 0.196f, hair);
                b.Side(1, 0.17f, 0.2f, 1.7f, 1.81f, -0.1f, 0.154f, hair);
                b.Side(-1, 0.17f, 0.194f, 1.705f, 1.81f, -0.09f, 0.154f, dark);
                break;

            case HairStyle.Tousled:
                b.Mid(0.199f, 1.8f, 1.868f, -0.188f, 0.194f, hair);
                // Büschel, kreuz und quer
                b.Box(-0.205f, -0.08f, 1.85f, 1.915f, -0.17f, -0.03f, light);
                b.Box(-0.1f, 0.03f, 1.86f, 1.94f, -0.205f, -0.09f, hair);
                b.Box(0.04f, 0.17f, 1.855f, 1.922f, -0.15f, -0.02f, dark);
                b.Box(0.1f, 0.214f, 1.84f, 1.9f, -0.04f, 0.11f, light);
                b.Box(-0.06f, 0.085f, 1.862f, 1.928f, -0.05f, 0.09f, hair);
                b.Box(-0.212f, -0.07f, 1.845f, 1.896f, 0.02f, 0.16f, dark);
                b.Box(-0.02f, 0.12f, 1.85f, 1.91f, 0.11f, 0.215f, light);
                b.Box(-0.15f, -0.03f, 1.84f, 1.904f, 0.13f, 0.21f, hair);
                // Fransen verschieden lang
                b.Box(-0.192f, -0.1f, 1.752f, 1.81f, -0.196f, -0.155f, hair);
                b.Box(-0.104f, -0.02f, 1.778f, 1.804f, -0.192f, -0.155f, dark);
                b.Box(-0.024f, 0.072f, 1.742f, 1.808f, -0.199f, -0.156f, light);
                b.Box(0.07f, 0.194f, 1.77f, 1.806f, -0.194f, -0.154f, hair);
                b.Both(0.172f, 0.212f, 1.705f, 1.815f, -0.09f, 0.14f, hair);
                b.Side(1, 0.17f, 0.2f, 1.62f, 1.71f, 0.06f, 0.17f, dark);
                b.Side(-1, 0.17f, 0.204f, 1.65f, 1.71f, 0.05f, 0.165f, light);
                b.Mid(0.196f, 1.66f, 1.81f, 0.15f, 0.204f, hair);
                b.Box(-0.19f, -0.06f, 1.58f, 1.665f, 0.155f, 0.2f, dark);
                b.Box(-0.03f, 0.07f, 1.61f, 1.667f, 0.157f, 0.21f, light);
                b.Box(0.09f, 0.188f, 1.57f, 1.662f, 0.153f, 0.196f, dark);
                break;

            case HairStyle.Shoulder:
                b.Mid(0.203f, 1.806f, 1.882f, -0.19f, 0.198f, hair);
                b.Mid(0.007f, 1.86f, 1.8845f, -0.188f, 0.17f, dark, 0.3f); // Mittelscheitel
                b.Mid(0.2f, 1.4f, 1.81f, 0.154f, 0.216f, hair);
                b.Both(0.09f, 0.194f, 1.34f, 1.404f, 0.158f, 0.212f, hair);
                b.Mid(0.094f, 1.366f, 1.402f, 0.16f, 0.209f, dark);
                b.Both(0.168f, 0.2215f, 1.46f, 1.81f, -0.06f, 0.168f, hair); // verdeckt die Ohren
                b.Both(0.146f, 0.198f, 1.52f, 1.812f, -0.186f, -0.055f, dark); // Strähnen rahmen das Gesicht
                b.Both(0.03f, 0.147f, 1.772f, 1.809f, -0.1945f, -0.16f, hair);
                b.Both(0.09f, 0.192f, 1.745f, 1.774f, -0.1925f, -0.162f, hair);
                b.Box(-0.1f, -0.05f, 1.405f, 1.75f, 0.2f, 0.2235f, light);
                b.Box(0.07f, 0.11f, 1.45f, 1.7f, 0.2f, 0.222f, dark);
                break;

            case HairStyle.Ponytail:
                Tied(b, hair, dark, 1.62f);
                b.Mid(0.05f, 1.728f, 1.802f, 0.18f, 0.236f, tie);
                b.Mid(0.055f, 1.69f, 1.8f, 0.228f, 0.302f, hair);
                b.Mid(0.068f, 1.53f, 1.7f, 0.234f, 0.314f, hair);
                b.Mid(0.052f, 1.41f, 1.536f, 0.222f, 0.292f, dark);
                b.Mid(0.03f, 1.34f, 1.414f, 0.216f, 0.262f, hair);
                b.Box(-0.02f, 0.015f, 1.48f, 1.72f, 0.29f, 0.318f, light);
                break;

            case HairStyle.Braid:
                Tied(b, hair, dark, 1.6f);
                b.Mid(0.085f, 1.603f, 1.7f, 0.17f, 0.226f, hair);
                for (int i = 0; i < 6; i++) // geflochten: versetzt und abwechselnd hell und dunkel
                {
                    float y = 1.53f - i * 0.072f, x = i % 2 == 0 ? 0.016f : -0.016f, half = 0.056f - i * 0.004f;
                    b.Box(x - half, x + half, y, y + 0.08f, 0.162f + i % 2 * 0.006f, 0.232f - i * 0.003f, i % 2 == 0 ? hair : dark);
                }
                b.Mid(0.032f, 1.128f, 1.172f, 0.16f, 0.222f, tie);
                b.Mid(0.042f, 1.05f, 1.13f, 0.163f, 0.214f, hair);
                break;

            case HairStyle.Bun:
                Tied(b, hair, dark, 1.64f);
                b.Mid(0.076f, 1.756f, 1.918f, 0.182f, 0.296f, hair);
                b.Mid(0.1f, 1.782f, 1.892f, 0.188f, 0.286f, hair);
                b.Mid(0.052f, 1.8f, 1.874f, 0.29f, 0.318f, dark);
                b.Mid(0.108f, 1.774f, 1.9f, 0.187f, 0.203f, tie);
                b.Box(-0.04f, 0.03f, 1.91f, 1.93f, 0.2f, 0.27f, light);
                break;

            case HairStyle.Mohawk:
                var shaved = skin.Lerp(hair, 0.4f).Darkened(0.08f); // rasiert: nur ein Schatten auf Schädeldach und Hinterkopf
                b.Mid(0.1875f, 1.826f, 1.849f, -0.178f, 0.178f, shaved);
                b.Mid(0.1862f, 1.72f, 1.83f, 0.15f, 0.1795f, shaved);
                b.Mid(0.04f, 1.79f, 1.918f, -0.192f, -0.12f, hair);
                b.Mid(0.038f, 1.845f, 1.962f, -0.122f, -0.04f, light);
                b.Mid(0.042f, 1.845f, 1.978f, -0.042f, 0.05f, hair);
                b.Mid(0.039f, 1.845f, 1.958f, 0.048f, 0.13f, dark);
                b.Mid(0.041f, 1.8f, 1.928f, 0.128f, 0.226f, hair);
                b.Mid(0.036f, 1.68f, 1.802f, 0.17f, 0.222f, light);
                b.Mid(0.03f, 1.61f, 1.682f, 0.168f, 0.205f, dark);
                break;

            case HairStyle.Bald:
                break;
        }
    }

    /// <summary>Straff zurückgebundenes Haar (Pferdeschwanz, Zopf, Dutt): die Ohren bleiben frei, hinten bis <paramref name="nape"/>.</summary>
    private static void Tied(Builder b, Color hair, Color dark, float nape)
    {
        b.Mid(0.196f, 1.806f, 1.866f, -0.188f, 0.19f, hair);
        b.Mid(0.193f, nape, 1.81f, 0.15f, 0.1935f, hair);
        b.Both(0.17f, 0.1945f, 1.712f, 1.812f, -0.1f, 0.152f, hair);
        b.Both(0.172f, 0.192f, 1.66f, 1.716f, 0.06f, 0.154f, dark);
        b.Mid(0.187f, 1.794f, 1.809f, -0.1845f, -0.16f, dark);
        b.Box(-0.11f, -0.09f, 1.858f, 1.8695f, -0.16f, 0.16f, dark);
        b.Box(0.08f, 0.105f, 1.858f, 1.8695f, -0.16f, 0.16f, dark);
    }

    private static void Beard(Builder b, BeardStyle style, Color hair, Color skin, Frame f, float over)
    {
        var dark = hair.Darkened(0.12f);
        switch (style)
        {
            case BeardStyle.None:
                break;

            case BeardStyle.Stubble: // ein Schatten auf Kinn, Wangen und Oberlippe; die Körnung macht die Stoppeln
                var shadow = skin.Lerp(hair, 0.45f);
                b.Mid(0.187f, 1.4725f, 1.534f, -0.1775f, -0.12f, shadow);
                b.Both(0.058f, 0.183f, 1.532f, 1.578f, -0.176f, -0.15f, shadow);
                b.Mid(0.06f, 1.56f, 1.58f, -0.1782f, -0.16f, shadow);
                b.Both(0.17f, 0.1886f, 1.474f, 1.6f, -0.122f, 0.01f, shadow);
                break;

            case BeardStyle.Moustache:
                b.Mid(0.078f, 1.559f, 1.588f, -0.207f, -0.17f, hair);
                b.Both(0.056f, 0.108f, 1.542f, 1.566f, -0.2f, -0.17f, hair);
                b.Both(0.082f, 0.114f, 1.508f, 1.546f, -0.195f, -0.17f, dark);
                break;

            case BeardStyle.Goatee:
                b.Mid(0.08f, 1.468f, 1.518f, -0.196f, -0.14f, hair);
                b.Mid(0.022f, 1.514f, 1.533f, -0.1885f, -0.16f, hair); // Steg unter der Lippe
                b.Mid(0.056f, 1.434f, 1.472f, -0.192f, -0.14f, dark);
                b.Mid(0.059f, 1.459f, 1.478f, -0.142f, -0.05f, dark);
                break;

            case BeardStyle.Full:
                FullBeard(b, hair, dark);
                break;

            case BeardStyle.Long:
                FullBeard(b, hair, dark);
                // liegt auf der Brust auf, über Kleidung und Rüstung
                float back = -f.ChestDeep + 0.008f - over;
                b.Mid(0.122f, 1.362f, 1.448f, back - 0.07f, back, hair);
                b.Mid(0.096f, 1.284f, 1.366f, back - 0.066f, back - 0.002f, dark);
                b.Mid(0.068f, 1.214f, 1.288f, back - 0.059f, back - 0.004f, hair);
                b.Mid(0.038f, 1.166f, 1.218f, back - 0.052f, back - 0.006f, dark);
                break;
        }
    }

    private static void FullBeard(Builder b, Color hair, Color dark)
    {
        b.Mid(0.152f, 1.445f, 1.532f, -0.199f, -0.13f, hair);
        b.Mid(0.119f, 1.428f, 1.4505f, -0.175f, -0.05f, dark);
        b.Both(0.132f, 0.1965f, 1.464f, 1.6f, -0.19f, 0.012f, hair);
        b.Both(0.17f, 0.1915f, 1.596f, 1.706f, -0.084f, -0.03f, dark); // Koteletten
        b.Both(0.074f, 0.1945f, 1.524f, 1.584f, -0.1865f, -0.16f, dark);
        b.Mid(0.082f, 1.557f, 1.587f, -0.206f, -0.175f, hair); // Schnurrbart, darunter bleibt der Mund frei
        b.Both(0.058f, 0.1f, 1.528f, 1.562f, -0.2025f, -0.175f, hair);
    }
}
