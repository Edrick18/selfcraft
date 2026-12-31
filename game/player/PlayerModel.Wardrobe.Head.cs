using System;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Garderobe am Kopf: Hauben, Mützen, Hüte, Kranz (Feld Kopf) und Brillen, Tücher, Verband, Tiermasken (Feld Gesicht). Alles in den Maßen des Kopfes, der von y 1,475 bis
/// 1,845 reicht; Kuppeln umschließen ihn rund, was er darunter an Haar verlöre, sagt <see cref="GarbCover"/>.
/// </summary>
internal static partial class PlayerShapes
{
    private static bool Hooded(Outfit o) => o.Hat == ItemIds.LinenHood || Wardrobe.Info(o.Hat) is { Cut: GarbCut.Cowl };

    private static HeadCover GarbCover(Garb g) => g.Cut switch
    {
        GarbCut.Coif or GarbCut.Jester => new(1.775f, 1.0f, true, false, 1.776f),
        GarbCut.Headscarf => new(1.768f, 1.0f, true, false, 1.776f),
        GarbCut.Cowl => new(1.795f, 1.0f, true, false, 1.822f),
        GarbCut.FurCap => new(1.76f, 1.70f, true, false, 1.785f),
        GarbCut.KnitCap => new(1.755f, 1.742f, true, false, 1.775f),
        GarbCut.Cap => new(1.765f, 1.75f, false, false, 1.775f),
        GarbCut.Beret => new(1.79f, 1.78f, false, false, 1.8f),
        GarbCut.BroadHat when g.Key == "southwester" => new(1.8f, 1.66f, false, false, 1.806f), // die Krempe fällt hinten tief
        GarbCut.BroadHat or GarbCut.PointedHat => new(1.8f, 1.8f, false, false, 1.806f),
        _ => new(9, 9, false, false),
    };

    /// <summary>Wo der Riemen der Stirnlampe über einem Stück der Garderobe sitzt.</summary>
    private static Ring? GarbStrap(ushort hat) => Wardrobe.Info(hat)?.Cut switch
    {
        GarbCut.Coif or GarbCut.Jester => Hug(1.8f, 0.2185f, 0.2085f, 0.2165f),
        GarbCut.Headscarf => Hug(1.8f, 0.2195f, 0.2125f, 0.2175f),
        GarbCut.Cowl => Hug(1.818f, 0.2365f, 0.2125f, 0.2235f),
        GarbCut.FurCap => Hug(1.778f, 0.2525f, 0.2445f, 0.2475f),
        GarbCut.KnitCap => Hug(1.777f, 0.2355f, 0.2285f, 0.2325f),
        GarbCut.Cap when hat == Wardrobe.Of("hard_hat") => Hug(1.802f, 0.2365f, 0.2305f, 0.2355f),
        GarbCut.Cap => Hug(1.795f, 0.2215f, 0.2125f, 0.2195f),
        GarbCut.Beret => Hug(1.771f, 0.2145f, 0.2065f, 0.2125f),
        GarbCut.BroadHat when hat == Wardrobe.Of("southwester") => Hug(1.845f, 0.2165f, 0.2085f, 0.2135f),
        GarbCut.BroadHat => new Ring(1.874f, 0.2105f, 0.2045f, 0.2065f, 0.1f),
        GarbCut.PointedHat => new Ring(1.874f, 0.2f, 0.197f, 0.201f, 0.12f),
        _ => null,
    };

    private static void GarbHat(Builder b, Frame f, Outfit o, Garb g)
    {
        var main = Paint(o, HatSlot, g.Main);
        var second = Paint(o, HatSlot, g.Second);
        var trim = Paint(o, HatSlot, g.Trim);
        b.On(Bone.Body, new Vector3(0, -HeadRise, 0));
        if (g.Look != Fashion.None) FashionHat(b, g, main, second, trim);
        else switch (g.Cut)
        {
            case GarbCut.Coif: Coif(b, main, second); break;
            case GarbCut.Headscarf: Headscarf(b, main, second); break;
            case GarbCut.Cowl:
                Hood(b, f, o.Shoulder == 0 ? TorsoOver(o) : TorsoOver(o) + 0.03f, main, second);
                Dagged(b, f, o.Shoulder == 0 ? TorsoOver(o) : TorsoOver(o) + 0.03f, main, trim);
                break;
            case GarbCut.FurCap: TrapperCap(b, main, second, trim); break;
            case GarbCut.KnitCap: KnitCap(b, main, second); break;
            case GarbCut.Cap: LeatherCrown(b, main, second, trim); break;
            case GarbCut.Beret: Beret(b, main, second, trim); break;
            case GarbCut.BroadHat when g.Main == Fab.Oilskin: Southwester(b, main, trim); break;
            case GarbCut.BroadHat: FeltHat(b, main, second, trim, g.Has(Trimming.Feather)); break;
            case GarbCut.PointedHat: ForesterHat(b, main, second, trim); break;
            case GarbCut.Jester: JesterCap(b, main, second, trim); break;
            case GarbCut.Wreath: Wreath(b, main, second, trim); break;
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Wand um Ohren und Nacken, so eckig, dass die Ecken des Kopfes darin bleiben.</summary>
    private static Ring Nape(float half, float front, float back) => Hug(0, half, front, back) with { Cut = 0.04f };

    /// <summary>Bundhaube: eng am Kopf, über den Ohren, unter dem Kinn gebunden.</summary>
    private static void Coif(Builder b, Cloth main, Cloth second)
    {
        var dome = Dome(Hug(1.772f, 0.2f, 0.191f, 0.196f), 1.9f);
        b.Round(main, dome);
        var wall = Nape(0.199f, 0.1865f, 0.197f);
        float ear = wall.SideAt(-0.085f);
        b.Wrap(ear, 16 - ear, 0, 0.03f, main, wall.AtHeight(1.545f), wall.AtHeight(1.778f));
        b.Wraps(ear - 0.02f, ear + 0.35f, 0.003f, 0.03f, second, wall.AtHeight(1.54f), wall.AtHeight(1.77f)); // Kante am Gesicht
        b.Wrap(-3.4f, 3.4f, 0.003f, 0.02f, second, Hug(1.765f, 0.2f, 0.1915f, 0.196f), Hug(1.785f, 0.2f, 0.1915f, 0.196f));
        b.Wrap(4.5f, 11.5f, 0.003f, 0.03f, second, wall.AtHeight(1.536f), wall.AtHeight(1.552f));
        Ridge(b, dome, 0.005f, 0.003f, second.Color, 1);
        // Bänder unter das Kinn, dort eine Schleife
        b.Flaps(0.183f, 0.196f, second.Color, 1, FigurePattern.None, (1.476f, -0.1f, -0.074f), (1.55f, -0.082f, -0.05f));
        b.Mid(0.192f, 1.462f, 1.477f, -0.108f, -0.08f, second);
        b.Both(0.004f, 0.045f, 1.446f, 1.472f, -0.196f, -0.176f, second.Light(0.08f));
        b.Mid(0.012f, 1.448f, 1.474f, -0.202f, -0.1f, second);
    }

    /// <summary>Kopftuch: über Stirn und Ohren gelegt, im Nacken geknotet, das Dreieck fällt auf den Rücken.</summary>
    private static void Headscarf(Builder b, Cloth main, Cloth second)
    {
        b.Round(main, Dome(Hug(1.766f, 0.206f, 0.199f, 0.203f), 1.915f, 2.4f));
        var wall = Nape(0.205f, 0.19f, 0.203f);
        float ear = wall.SideAt(-0.06f);
        b.Wrap(ear, 16 - ear, 0, 0.035f, main, wall.AtHeight(1.61f), wall.AtHeight(1.772f));
        b.Wrap(5.2f, 10.8f, 0.003f, 0.035f, main.Dark(0.06f), wall.AtHeight(1.57f), wall.AtHeight(1.66f));
        b.Round(second, Hug(1.758f, 0.2085f, 0.2015f, 0.2055f), Hug(1.778f, 0.2085f, 0.2015f, 0.2055f)); // Webkante über der Stirn
        // Knoten und Zipfel
        b.Mid(0.034f, 1.6f, 1.65f, 0.198f, 0.236f, main.Light(0.08f));
        b.Drop(main.Dark(0.1f), (1.47f, -0.016f, 0.012f, 0.216f, 0.226f), (1.6f, -0.05f, 0.05f, 0.204f, 0.222f), (1.69f, -0.12f, 0.12f, 0.19f, 0.214f));
        b.Drop(main, (1.5f, -0.09f, -0.055f, 0.222f, 0.232f), (1.62f, -0.034f, 0, 0.21f, 0.232f));
        b.Drop(main, (1.5f, 0.055f, 0.09f, 0.222f, 0.232f), (1.62f, 0, 0.034f, 0.21f, 0.232f));
        foreach (var (x, y, z) in new (float, float, float)[] { (-0.1f, 1.8f, -0.186f), (0.02f, 1.808f, -0.19f), (0.12f, 1.8f, -0.18f) }) // eingewebte Tupfen
            b.Box(x - 0.012f, x + 0.012f, y - 0.012f, y + 0.012f, z - 0.012f, z + 0.02f, second);
    }

    /// <summary>Kragen der Hirtenkapuze: unten in Zacken geschnitten, vorn mit Knebeln geschlossen.</summary>
    private static void Dagged(Builder b, Frame f, float over, Cloth main, Cloth trim)
    {
        b.On(Bone.Body, Vector3.Zero);
        float half = f.Yoke + over + 0.026f, deep = f.ChestDeep + over + 0.014f;
        int n = 7;
        float w = half * 2 / n;
        for (int i = 0; i < n; i++)
        {
            float x = -half + (i + 0.5f) * w;
            if (i != n / 2) b.Drop(main, (1.31f, x - 0.008f, x + 0.008f, -(deep + 0.002f), -deep + 0.018f), (1.372f, x - w / 2 + 0.002f, x + w / 2 - 0.002f, -(deep + 0.002f), -deep + 0.018f));
            b.Drop(main, (1.31f, x - 0.008f, x + 0.008f, deep - 0.018f, deep + 0.002f), (1.372f, x - w / 2 + 0.002f, x + w / 2 - 0.002f, deep - 0.018f, deep + 0.002f));
        }
        foreach (float y in (float[])[1.4f, 1.438f]) b.Mid(0.03f, y, y + 0.013f, -(deep + 0.012f), -deep, trim);
        b.On(Bone.Body, new Vector3(0, -HeadRise, 0));
    }

    /// <summary>Frostjägermütze: hohe Pelzmütze mit breitem hellem Rand, langen Ohrenklappen an Riemen und einem Schweif im Nacken.</summary>
    private static void TrapperCap(Builder b, Cloth main, Cloth second, Cloth trim)
    {
        b.Round(main, Dome(Hug(1.79f, 0.224f, 0.216f, 0.22f), 2.015f, 2.8f));
        var rim = Hug(0, 0.246f, 0.238f, 0.241f);
        b.Round(second, rim.Grow(-0.014f).AtHeight(1.744f), rim.Grow(-0.001f).AtHeight(1.754f), rim.Grow(0.003f).AtHeight(1.79f), rim.Grow(-0.003f).AtHeight(1.826f), rim.Grow(-0.02f).AtHeight(1.84f));
        b.Flaps(0.184f, 0.23f, main.Color, main.Grain, main.Pattern, (1.52f, -0.05f, 0.05f), (1.58f, -0.078f, 0.078f), (1.752f, -0.09f, 0.092f));
        b.Flaps(0.18f, 0.2335f, second.Color, second.Grain, second.Pattern, (1.497f, -0.034f, 0.034f), (1.512f, -0.054f, 0.054f), (1.545f, -0.062f, 0.062f));
        b.Flaps(0.2f, 0.212f, trim.Color, trim.Grain, trim.Pattern, (1.36f, -0.014f, 0), (1.5f, -0.008f, 0.006f));
        var nape = Hug(0, 0.216f, 0.19f, 0.218f);
        b.Wrap(5.05f, 10.95f, 0, 0.05f, main.Dark(0.08f), nape.Grow(-0.006f).AtHeight(1.63f), nape.AtHeight(1.66f), nape.AtHeight(1.758f));
        // der Schweif
        b.Stalk(main.Dark(0.05f), (new(0.06f, 1.79f, 0.24f), 0.03f), (new(0.085f, 1.7f, 0.268f), 0.038f), (new(0.095f, 1.55f, 0.262f), 0.036f), (new(0.09f, 1.44f, 0.252f), 0.026f));
        b.Stalk(second, (new(0.091f, 1.455f, 0.253f), 0.029f), (new(0.088f, 1.4f, 0.25f), 0.012f));
    }

    /// <summary>Strickmütze: gerippter Umschlag, runder Kopf, Bommel.</summary>
    private static void KnitCap(Builder b, Cloth main, Cloth second)
    {
        var dome = Dome(Hug(1.77f, 0.219f, 0.211f, 0.216f), 1.965f, 2.3f);
        b.Round(main, dome);
        for (int i = 1; i < 4; i++) // eingestrickte Streifen
        {
            float y = 1.82f + i * 0.026f;
            if (i != 2) b.Round(second.Dark(0.05f), Slice(dome, y).Grow(0.002f), Slice(dome, y + 0.011f).Grow(0.002f));
        }
        var band = Hug(0, 0.23f, 0.223f, 0.227f);
        b.Round(main.Dark(0.12f), band.Grow(-0.006f).AtHeight(1.735f), band.AtHeight(1.742f), band.AtHeight(1.806f), band.Grow(-0.008f).AtHeight(1.815f));
        foreach (float u in Spread(band, 26)) b.Rib(u, 0.007f, 0.003f, 0.006f, main.Color.Lightened(0.05f), 1, FigurePattern.None, band.AtHeight(1.745f), band.AtHeight(1.803f));
        b.Round(second, Circle(1.95f, 0.02f), Circle(1.962f, 0.042f), Circle(1.99f, 0.05f), Circle(2.018f, 0.042f), Circle(2.03f, 0.02f));
    }

    /// <summary>Lederkappe des Schmieds: aus Bahnen genäht, mit genietetem Band und kurzem Schirm.</summary>
    private static void LeatherCrown(Builder b, Cloth main, Cloth second, Cloth trim)
    {
        var dome = Dome(Hug(1.765f, 0.2085f, 0.1995f, 0.2065f), 1.925f, 2.6f);
        b.Round(main, dome);
        Ridge(b, dome, 0.007f, 0.004f, second.Color, second.Grain);
        Ridge(b, dome, 0.0065f, 0.0035f, second.Color, second.Grain, across: true);
        var band = Hug(0, 0.2135f, 0.2045f, 0.2115f);
        b.Round(second, band.AtHeight(1.752f), band.AtHeight(1.788f));
        foreach (float u in Spread(band, 14)) b.Knob(band.AtHeight(1.77f), u, 0.007f, 0.014f, 0.005f, trim.Color, trim.Grain);
        b.Drop(second.Dark(0.12f), (1.742f, -0.12f, 0.12f, -0.27f, -0.16f), (1.756f, -0.15f, 0.15f, -0.262f, -0.16f), (1.768f, -0.165f, 0.165f, -0.215f, -0.16f));
        b.Round(trim, Circle(1.922f, 0.02f), Circle(1.934f, 0.014f)); // Knopf obenauf
    }

    /// <summary>Barett: schmaler Bund, der weiche Teller sitzt schief zur rechten Seite; Brosche und Feder.</summary>
    private static void Beret(Builder b, Cloth main, Cloth second, Cloth trim)
    {
        var band = Hug(0, 0.211f, 0.203f, 0.209f);
        b.Round(second, band.AtHeight(1.776f), band.AtHeight(1.812f));
        // schief: jeder Umriss rückt mit der Höhe nach rechts
        (float Y, float R, float Shift)[] rows = [(1.806f, 0.21f, 0), (1.822f, 0.262f, 0.012f), (1.848f, 0.282f, 0.024f), (1.876f, 0.26f, 0.03f), (1.896f, 0.18f, 0.034f), (1.903f, 0.06f, 0.036f)];
        b.Loft(Array.ConvertAll(rows, r =>
        {
            var ring = Circle(r.Y, r.R);
            var outline = new Vector3[16];
            for (int i = 0; i < 16; i++)
            {
                var p = ring.At(i);
                outline[i] = new Vector3(p.X + r.Shift, r.Y - p.X * 0.11f, p.Y);
            }
            return outline;
        }), main);
        b.Box(-0.13f, -0.098f, 1.784f, 1.82f, -0.216f, -0.19f, trim); // Brosche an der Stirnseite
        b.Box(-0.122f, -0.106f, 1.793f, 1.811f, -0.2205f, -0.2f, trim.Light(0.35f));
        Plume3(b, new Vector3(-0.15f, 1.81f, -0.2f), new Vector3(-0.3f, 2.02f, 0.06f), new Vector3(-0.33f, 1.93f, 0.26f), new Cloth(new Color(0.93f, 0.91f, 0.85f), 0.8f, FigurePattern.Fur));
    }

    /// <summary>Eine Feder in zwei Bögen von der Wurzel über den Scheitel bis zur Spitze.</summary>
    private static void Plume3(Builder b, Vector3 root, Vector3 mid, Vector3 tip, Cloth c)
    {
        Vector3 At(float t) => root * ((1 - t) * (1 - t)) + mid * (2 * t * (1 - t)) + tip * (t * t);
        b.Stalk(c, (At(0), 0.007f), (At(0.18f), 0.018f), (At(0.4f), 0.027f), (At(0.62f), 0.028f), (At(0.82f), 0.022f), (At(1), 0.007f));
        b.Stalk(c.Dark(0.35f), (At(-0.03f), 0.004f), (At(0.2f), 0.0045f), (At(0.3f), 0.004f));
    }

    /// <summary>Filzhut: breite, vorn und hinten leicht fallende Krempe, eingedrückter Kopf, Lederband und Feder.</summary>
    private static void FeltHat(Builder b, Cloth main, Cloth second, Cloth trim, bool feather)
    {
        var rim = Circle(0, 0.335f);
        // die Seiten sind aufgebogen
        void Brim(Cloth c, float grow, float y0, float y1) => b.Loft(Array.ConvertAll(new (float Y, float R)[] { (y0, 0.335f + grow), (y1, 0.334f + grow), (y1 + 0.014f, 0.225f) }, r =>
        {
            var ring = Circle(r.Y, r.R);
            var outline = new Vector3[16];
            for (int i = 0; i < 16; i++)
            {
                var p = ring.At(i);
                float up = MathF.Max(0, MathF.Abs(p.X) - 0.2f) * 0.42f - MathF.Max(0, MathF.Abs(p.Y) - 0.2f) * 0.1f;
                outline[i] = new Vector3(p.X, r.Y + up, p.Y);
            }
            return outline;
        }), c);
        Brim(main, 0, 1.788f, 1.8f);
        Brim(main.Dark(0.18f), 0.005f, 1.785f, 1.793f);
        var crown = Dome(new Ring(1.803f, 0.207f, 0.202f, 0.204f, 0.1f), 1.985f, 3.2f);
        b.Round(main.Light(0.03f), crown);
        b.Drop(main.Dark(0.28f), (1.975f, -0.022f, 0.022f, -0.12f, 0.12f), (1.9875f, -0.03f, 0.03f, -0.13f, 0.13f)); // Kniff
        b.Round(second, Slice(crown, 1.812f).Grow(0.0045f), Slice(crown, 1.85f).Grow(0.0045f));
        b.Side(1, 0.2f, 0.219f, 1.814f, 1.848f, -0.03f, 0.004f, trim);
        if (feather) Plume3(b, new Vector3(0.212f, 1.82f, -0.02f), new Vector3(0.27f, 2.0f, 0.06f), new Vector3(0.24f, 2.06f, 0.26f), new Cloth(new Color(0.55f, 0.32f, 0.2f), 0.8f, FigurePattern.Fur));
    }

    /// <summary>Försterhut: vorn spitz wie ein Schnabel, hinten hochgeschlagen, spitzer Kopf, rote Feder.</summary>
    private static void ForesterHat(Builder b, Cloth main, Cloth second, Cloth trim)
    {
        b.Round(main, new Ring(1.79f, 0.24f, 0.33f, 0.215f, 0.15f, 0.225f), new Ring(1.803f, 0.242f, 0.335f, 0.217f, 0.15f, 0.227f), new Ring(1.822f, 0.212f, 0.215f, 0.21f, 0.12f, 0.12f));
        // die aufgeschlagene Krempe an Seiten und Hinterkopf
        var turn = new Ring(0, 0.234f, 0.222f, 0.226f, 0.13f, 0.13f);
        b.Wrap(3.2f, 12.8f, 0, 0.012f, main.Dark(0.16f), turn.AtHeight(1.797f), turn.Grow(0.014f).AtHeight(1.838f));
        b.Wrap(5.2f, 10.8f, 0.001f, 0.012f, main.Dark(0.16f), turn.Grow(0.013f).AtHeight(1.83f), turn.Grow(0.026f).AtHeight(1.888f));
        b.Round(main.Light(0.04f), new Ring(1.815f, 0.208f, 0.204f, 0.206f, 0.1f), new Ring(1.87f, 0.195f, 0.192f, 0.196f, 0.12f), new Ring(1.95f, 0.13f, 0.12f, 0.15f, 0.09f), new Ring(2.01f, 0.05f, 0.03f, 0.082f, 0.03f),
            new Ring(2.028f, 0.015f, -0.01f, 0.06f, 0.008f));
        b.Round(second, new Ring(1.824f, 0.2105f, 0.2065f, 0.2085f, 0.102f), new Ring(1.852f, 0.2045f, 0.201f, 0.204f, 0.114f));
        Plume3(b, new Vector3(-0.205f, 1.84f, -0.06f), new Vector3(-0.27f, 2.03f, 0.03f), new Vector3(-0.23f, 2.13f, 0.22f), trim with { Grain = 0.8f, Pattern = FigurePattern.Fur });
    }

    /// <summary>Südwester: glatt gelackt, vorn eine schmale, hinten eine lange Krempe über den Nacken.</summary>
    private static void Southwester(Builder b, Cloth main, Cloth trim)
    {
        var dome = Dome(Hug(1.79f, 0.216f, 0.208f, 0.213f), 1.96f, 2.5f);
        b.Round(main, dome);
        foreach (bool across in (bool[])[false, true]) Ridge(b, dome, 0.005f, 0.003f, main.Color.Darkened(0.2f), 0.4f, across);
        void Brim(Cloth c, float lift, float thick) => b.Loft(Array.ConvertAll(new (float Y, float X, float F, float B, float Fall)[]
            { (1.772f - thick, 0.295f, 0.285f, 0.36f, 1), (1.772f, 0.297f, 0.287f, 0.362f, 1), (1.812f, 0.212f, 0.205f, 0.21f, 0) }, r =>
        {
            var ring = new Ring(r.Y, r.X + lift * r.Fall, r.F + lift * r.Fall, r.B + lift * r.Fall, r.Fall > 0 ? r.X * 0.7f : 0.07f);
            var outline = new Vector3[16];
            for (int i = 0; i < 16; i++)
            {
                var p = ring.At(i);
                outline[i] = new Vector3(p.X, r.Y - r.Fall * MathF.Max(0, p.Y - 0.05f) * 0.42f, p.Y);
            }
            return outline;
        }), c);
        Brim(main, 0, 0.01f);
        Brim(main.Dark(0.25f), 0.004f, 0.012f);
        b.Round(main.Dark(0.12f), Slice(dome, 1.803f).Grow(0.004f), Slice(dome, 1.822f).Grow(0.004f));
        b.Flaps(0.189f, 0.199f, trim.Color, trim.Grain, trim.Pattern, (1.476f, -0.1f, -0.084f), (1.78f, -0.05f, -0.034f)); // Kinnband
        b.Mid(0.196f, 1.463f, 1.477f, -0.108f, -0.09f, trim);
    }

    /// <summary>Narrenkappe: zwei Farben, drei Zipfel mit Schellen.</summary>
    private static void JesterCap(Builder b, Cloth main, Cloth second, Cloth trim)
    {
        var dome = Dome(Hug(1.772f, 0.205f, 0.196f, 0.202f), 1.92f, 2.5f);
        b.Wrap(0, 8, 0, 0.2f, main, dome[..^1]);
        b.Wrap(8, 16, 0, 0.2f, second, dome[..^1]);
        b.Round(main, Slice(dome, 1.88f, 1.919f));
        var wall = Nape(0.203f, 0.1885f, 0.201f);
        float ear = wall.SideAt(-0.09f);
        b.Wrap(ear, 8, 0, 0.034f, main, wall.AtHeight(1.5f), wall.AtHeight(1.778f));
        b.Wrap(8, 16 - ear, 0, 0.034f, second, wall.AtHeight(1.5f), wall.AtHeight(1.778f));
        // gezackter Rand über der Stirn, abwechselnd
        for (int i = -3; i < 3; i++)
        {
            float x = (i + 0.5f) * 0.058f;
            b.Drop(i % 2 == 0 ? main : second, (1.738f, x - 0.006f, x + 0.006f, -0.2015f, -0.18f), (1.772f, x - 0.028f, x + 0.028f, -0.2015f, -0.18f), (1.785f, x - 0.028f, x + 0.028f, -0.1995f, -0.18f));
        }
        void Point(Cloth c, float sx, params (float X, float Y, float Z, float Half)[] path)
        {
            b.Stalk(c, Array.ConvertAll(path, p => (new Vector3(sx * p.X, p.Y, p.Z), p.Half)));
            var end = path[^1];
            Bell(b, new Vector3(sx * end.X, end.Y - 0.02f, end.Z), 0.026f, trim);
        }
        Point(main, 1, (0.1f, 1.85f, 0, 0.1f), (0.19f, 1.965f, 0, 0.075f), (0.3f, 1.99f, 0.005f, 0.05f), (0.36f, 1.92f, 0.01f, 0.03f), (0.375f, 1.85f, 0.01f, 0.014f));
        Point(second, -1, (0.1f, 1.85f, 0, 0.1f), (0.19f, 1.965f, 0, 0.075f), (0.3f, 1.99f, 0.005f, 0.05f), (0.36f, 1.92f, 0.01f, 0.03f), (0.375f, 1.85f, 0.01f, 0.014f));
        Point(second, 1, (0, 1.86f, 0.08f, 0.09f), (0, 1.97f, 0.17f, 0.065f), (0, 1.97f, 0.27f, 0.045f), (0, 1.89f, 0.33f, 0.028f), (0, 1.82f, 0.34f, 0.013f));
    }

    private static void Bell(Builder b, Vector3 at, float r, Cloth metal)
    {
        b.Loft(Array.ConvertAll(new (float Y, float R)[] { (-1, 0.5f), (-0.45f, 1), (0.45f, 1), (1, 0.45f) }, p =>
        {
            float w = p.R * r;
            float y = at.Y + p.Y * r;
            return new Vector3[] { new(at.X - w, y, at.Z - w), new(at.X + w, y, at.Z - w), new(at.X + w, y, at.Z + w), new(at.X - w, y, at.Z + w) };
        }), metal);
        b.Box(at.X - r * 1.04f, at.X + r * 1.04f, at.Y - 0.12f * r, at.Y + 0.14f * r, at.Z - r * 1.04f, at.Z + r * 1.04f, metal.Dark(0.4f)); // Schlitz
    }

    /// <summary>Blütenkranz: ein Reif aus Blättern, außen Blüten in drei Farben; liegt auf dem Haar.</summary>
    private static void Wreath(Builder b, Cloth main, Cloth second, Cloth trim)
    {
        var ring = Hug(0, 0.224f, 0.212f, 0.222f);
        b.Wrap(0, 16, 0, 0.03f, main, ring.Grow(-0.004f).AtHeight(1.79f), ring.AtHeight(1.8f), ring.AtHeight(1.822f), ring.Grow(-0.006f).AtHeight(1.832f));
        int i = 0;
        var white = new Cloth(new Color(0.94f, 0.93f, 0.89f), 0.4f);
        foreach (float u in Spread(ring, 22))
        {
            var petal = (i / 2 % 3) switch { 0 => trim, 1 => second, _ => white };
            float y = 1.812f + (i / 2 % 2 == 0 ? 0.006f : -0.005f);
            if (i / 2 % 2 == 1) b.Rib(u, 0.011f, 0.012f, 0.004f, main.Color.Lightened(0.14f), 0.5f, FigurePattern.None, ring.AtHeight(y - 0.026f), ring.AtHeight(y + 0.024f)); // ein Blatt steht ab
            b.Rib(u, 0.0195f, 0.014f, 0.004f, petal.Color, 0.4f, FigurePattern.None, ring.AtHeight(y - 0.0105f), ring.AtHeight(y + 0.0105f));
            b.Rib(u, 0.0105f, 0.0135f, 0.004f, petal.Color, 0.4f, FigurePattern.None, ring.AtHeight(y - 0.0195f), ring.AtHeight(y + 0.0195f));
            b.Rib(u, 0.007f, 0.018f, 0.004f, (i / 2 % 3 == 1 ? trim.Dark(0.2f) : second).Color, 0.3f, FigurePattern.None, ring.AtHeight(y - 0.007f), ring.AtHeight(y + 0.007f));
            i++;
        }
    }

    // ---------------- Gesicht ----------------

    private static void GarbFace(Builder b, Outfit o, Garb g)
    {
        const int slot = Garments.FaceSlot;
        var main = Paint(o, slot, g.Main);
        var second = Paint(o, slot, g.Second);
        var trim = Paint(o, slot, g.Trim);
        bool visor = o.Armor[ArmorSpot.Visor].HasOuter, helm = o.Armor[ArmorSpot.Helm].Any;
        b.On(Bone.Body, new Vector3(0, -HeadRise, 0));
        if (visor && g.Cut is not (GarbCut.ScarfMask or GarbCut.Bandage)) return; // das Visier deckt es schon
        // ein Band vom Rand der Brille oder Maske über die Schläfe nach hinten
        void Strap(float y0, float y1, Cloth c)
        {
            b.Both(0.178f, 0.2225f, y0, y1, -0.186f, -0.17f, c);
            b.Both(0.2155f, 0.2245f, y0, y1, -0.18f, 0.195f, c);
            b.Mid(0.2245f, y0, y1, 0.193f, 0.202f, c);
        }
        if (g.Look != Fashion.None) FashionFace(b, g, main, second, trim);
        else switch (g.Cut)
        {
            case GarbCut.Goggles when g.Has(Trimming.Tight): // Brille: Drahtgestell, das Glas nur als Schimmer
                foreach (int s in (int[])[-1, 1])
                {
                    void Bar(float x0, float x1, float y0, float y1) => b.Side(s, x0, x1, y0, y1, -0.2125f, -0.2045f, main);
                    Bar(0.04f, 0.128f, 1.689f, 1.696f);
                    Bar(0.04f, 0.128f, 1.626f, 1.633f);
                    Bar(0.0335f, 0.041f, 1.632f, 1.69f);
                    Bar(0.127f, 0.1345f, 1.632f, 1.69f);
                    b.Side(s, 0.108f, 0.114f, 1.656f, 1.684f, -0.2095f, -0.2065f, second.Light(0.4f));
                    b.Side(s, 0.098f, 0.103f, 1.668f, 1.685f, -0.2095f, -0.2065f, second.Light(0.4f));
                    b.Side(s, 0.134f, 0.2245f, 1.672f, 1.681f, -0.2115f, -0.2035f, main);
                    b.Side(s, 0.2185f, 0.2255f, 1.672f, 1.681f, -0.206f, 0.05f, main);
                }
                b.Mid(0.036f, 1.672f, 1.68f, -0.2165f, -0.2075f, main);
                break;
            case GarbCut.Goggles when g.Has(Trimming.Wide): // Schmiedebrille: zwei runde Gläser in Messing auf Leder
                b.Mid(0.158f, 1.628f, 1.7f, -0.2f, -0.17f, main);
                Strap(1.65f, 1.68f, main.Light(0.06f));
                foreach (int s in (int[])[-1, 1])
                {
                    Lens(b, new Vector3(s * 0.082f, 1.664f, 0), 0.052f, -0.226f, -0.19f, trim);
                    Lens(b, new Vector3(s * 0.082f, 1.664f, 0), 0.038f, -0.2285f, -0.2f, second);
                    b.Box(s * 0.082f + 0.006f, s * 0.082f + 0.02f, 1.672f, 1.684f, -0.2295f, -0.21f, second.Light(0.45f));
                }
                b.Mid(0.032f, 1.655f, 1.673f, -0.215f, -0.19f, trim.Dark(0.2f));
                break;
            case GarbCut.Goggles: // Schneebrille: ein Stück Knochen mit schmalen Schlitzen
                b.Drop(main, (1.622f, -0.15f, 0.15f, -0.206f, -0.172f), (1.64f, -0.17f, 0.17f, -0.212f, -0.172f), (1.69f, -0.17f, 0.17f, -0.212f, -0.172f), (1.704f, -0.155f, 0.155f, -0.206f, -0.172f));
                b.Both(0.036f, 0.142f, 1.658f, 1.671f, -0.2135f, -0.19f, second);
                b.Mid(0.02f, 1.62f, 1.645f, -0.2165f, -0.18f, main.Dark(0.12f)); // Nasenkerbe
                foreach (float x in (float[])[0.05f, 0.08f, 0.11f]) b.Both(x - 0.002f, x + 0.002f, 1.682f, 1.695f, -0.2135f, -0.2f, main.Dark(0.4f)); // geritzt
                Strap(1.654f, 1.678f, trim);
                break;
            case GarbCut.ScarfMask: // dick um Kinn und Hals gewickelt
                b.Mid(0.172f, 1.515f, 1.626f, -0.22f, -0.172f, main);
                b.Both(0.17f, 0.212f, 1.5f, 1.615f, -0.2f, 0.09f, main.Dark(0.06f));
                b.Mid(0.212f, 1.49f, 1.6f, 0.06f, 0.215f, main.Dark(0.08f));
                b.Mid(0.176f, 1.55f, 1.572f, -0.2235f, -0.18f, second);
                b.Mid(0.176f, 1.588f, 1.598f, -0.2235f, -0.18f, second);
                b.Mid(0.028f, 1.592f, 1.622f, -0.229f, -0.2f, main);
                b.Round(main.Dark(0.12f), new Ring(1.452f, 0.15f, 0.17f, 0.16f, 0.07f), new Ring(1.478f, 0.182f, 0.21f, 0.19f, 0.08f), new Ring(1.52f, 0.176f, 0.206f, 0.186f, 0.08f));
                break;
            case GarbCut.EyePatch:
                b.Drop(main, (1.626f, -0.1f, -0.06f, -0.197f, -0.17f), (1.65f, -0.122f, -0.04f, -0.199f, -0.17f), (1.698f, -0.126f, -0.034f, -0.199f, -0.17f), (1.71f, -0.11f, -0.05f, -0.197f, -0.17f));
                b.Loft([[new(-0.226f, 1.655f, -0.192f), new(-0.1f, 1.692f, -0.1935f), new(-0.1f, 1.692f, -0.17f), new(-0.226f, 1.655f, -0.17f)], [new(-0.226f, 1.668f, -0.192f), new(-0.1f, 1.705f, -0.1935f), new(-0.1f, 1.705f, -0.17f), new(-0.226f, 1.668f, -0.17f)]], second);
                b.Loft([[new(-0.06f, 1.7f, -0.1935f), new(0.226f, 1.757f, -0.192f), new(0.226f, 1.757f, -0.17f), new(-0.06f, 1.7f, -0.17f)], [new(-0.06f, 1.713f, -0.1935f), new(0.226f, 1.77f, -0.192f), new(0.226f, 1.77f, -0.17f), new(-0.06f, 1.713f, -0.17f)]], second);
                b.Side(-1, 0.2175f, 0.2255f, 1.655f, 1.668f, -0.19f, 0.2f, second);
                b.Side(1, 0.2175f, 0.2255f, 1.757f, 1.77f, -0.19f, 0.2f, second);
                break;
            case GarbCut.Bandage: // zwei Lagen um die Stirn, eine schräg über das Auge
            {
                var ring = Hug(0, 0.2165f, 0.1985f, 0.2125f);
                b.Wrap(0, 16, 0, 0.03f, main, ring.AtHeight(1.716f), ring.AtHeight(1.76f));
                b.Wrap(0, 16, 0.0025f, 0.03f, main.Dark(0.1f), ring.AtHeight(1.742f), ring.AtHeight(1.778f));
                b.Loft([[new(0.03f, 1.71f, -0.1985f), new(0.219f, 1.6f, -0.1955f), new(0.219f, 1.6f, -0.165f), new(0.03f, 1.71f, -0.165f)], [new(0.03f, 1.765f, -0.1985f), new(0.219f, 1.66f, -0.1955f), new(0.219f, 1.66f, -0.165f), new(0.03f, 1.765f, -0.165f)]], main.Dark(0.04f));
                b.Side(1, 0.2f, 0.2215f, 1.6f, 1.66f, -0.19f, 0.2f, main.Dark(0.08f));
                b.Box(0.086f, 0.128f, 1.668f, 1.7f, -0.2005f, -0.18f, trim);
                b.Box(0.1f, 0.118f, 1.656f, 1.71f, -0.2f, -0.18f, trim.Dark(0.1f));
                b.Box(-0.2f, -0.17f, 1.7f, 1.76f, 0.2f, 0.226f, second); // Knoten hinten
                break;
            }
            case GarbCut.Beast: Beast(b, g.Key, main, second, trim, tall: o.Hat == 0 && !helm); Strap(1.7f, 1.72f, Paint(o, slot, Fab.LeatherDark)); break;
            case GarbCut.Domino: // Halbmaske mit hochgezogenen Ecken, Strahlen und Stein
                b.Both(0.03f, 0.15f, 1.69f, 1.722f, -0.207f, -0.172f, main);
                b.Both(0.03f, 0.158f, 1.61f, 1.64f, -0.207f, -0.172f, main);
                b.Both(0.128f, 0.176f, 1.63f, 1.712f, -0.2065f, -0.172f, main);
                b.Mid(0.042f, 1.6f, 1.73f, -0.2085f, -0.172f, main);
                b.Mid(0.02f, 1.585f, 1.68f, -0.2175f, -0.172f, main.Light(0.12f));
                foreach (int s in (int[])[-1, 1])
                {
                    b.Drop(main, s > 0 ? (1.69f, 0.1f, 0.182f, -0.2068f, -0.172f) : (1.69f, -0.182f, -0.1f, -0.2068f, -0.172f), s > 0 ? (1.8f, 0.196f, 0.214f, -0.2068f, -0.19f) : (1.8f, -0.214f, -0.196f, -0.2068f, -0.19f));
                    b.Side(s, 0.046f, 0.126f, 1.692f, 1.698f, -0.2105f, -0.19f, second); // Lidstrich
                    b.Side(s, 0.046f, 0.126f, 1.632f, 1.638f, -0.2105f, -0.19f, second);
                }
                b.Drop(main, (1.725f, -0.05f, 0.05f, -0.2085f, -0.18f), (1.8f, -0.006f, 0.006f, -0.2085f, -0.19f));
                b.Mid(0.013f, 1.728f, 1.757f, -0.2145f, -0.19f, trim);
                Strap(1.668f, 1.686f, second);
                break;
        }
        b.On(Bone.Body, new Vector3(0, -HeadRise, 0));
    }

    /// <summary>Eine runde Scheibe nach vorn (Linse, Medaillon) von <paramref name="z0"/> bis <paramref name="z1"/>.</summary>
    private static void Lens(Builder b, Vector3 at, float r, float z0, float z1, Cloth c)
    {
        const int n = 6;
        var rows = new (float, float, float, float, float)[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float angle = MathF.PI * i / n, w = MathF.Max(0.16f, MathF.Sin(angle)) * r;
            rows[i] = (at.Y - MathF.Cos(angle) * r, at.X - w, at.X + w, z0, z1);
        }
        b.Drop(c, rows);
    }

    /// <summary>Tiermasken aus Fell oder Rinde: Fuchs, Wolf, Hase, Eule, Hirsch. Mund und Kinn bleiben frei; Ohren und Geweih nur ohne Hut (<paramref name="tall"/>).</summary>
    private static void Beast(Builder b, string key, Cloth main, Cloth second, Cloth trim, bool tall)
    {
        var eye = new Cloth(new Color(0.07f, 0.06f, 0.05f), 0);
        bool owl = key == "owl_mask";
        void Pair(Cloth c, params (float Y, float X0, float X1, float Z0, float Z1)[] rows)
        {
            b.Drop(c, rows);
            b.Drop(c, Array.ConvertAll(rows, r => (r.Y, -r.X1, -r.X0, r.Z0, r.Z1)));
        }
        // die Platte vor Stirn und Wangen
        b.Drop(main, (1.592f, -0.13f, 0.13f, -0.206f, -0.172f), (1.63f, -0.182f, 0.182f, -0.206f, -0.172f), (1.74f, -0.19f, 0.19f, -0.206f, -0.172f), (1.79f, -0.165f, 0.165f, -0.203f, -0.172f));
        if (!owl) b.Both(0.048f, 0.112f, 1.655f, 1.683f, -0.2085f, -0.19f, eye);
        switch (key)
        {
            case "fox_mask": // spitze Schnauze, weiße Wangen, große spitze Ohren mit dunklen Spitzen
                Pair(second, (1.575f, 0.05f, 0.11f, -0.2095f, -0.172f), (1.62f, 0.045f, 0.165f, -0.2095f, -0.172f), (1.648f, 0.1f, 0.182f, -0.2095f, -0.172f));
                b.Drop(main, (1.588f, -0.03f, 0.03f, -0.3f, -0.19f), (1.63f, -0.038f, 0.038f, -0.292f, -0.19f), (1.69f, -0.024f, 0.024f, -0.215f, -0.19f));
                b.Drop(second, (1.574f, -0.024f, 0.024f, -0.29f, -0.19f), (1.6f, -0.032f, 0.032f, -0.294f, -0.19f));
                b.Mid(0.017f, 1.604f, 1.63f, -0.313f, -0.285f, trim);
                if (tall)
                {
                    Pair(main, (1.77f, 0.065f, 0.185f, -0.2f, -0.165f), (1.86f, 0.1f, 0.182f, -0.198f, -0.17f), (1.93f, 0.14f, 0.168f, -0.194f, -0.176f));
                    Pair(trim, (1.89f, 0.118f, 0.178f, -0.2005f, -0.17f), (1.955f, 0.149f, 0.166f, -0.194f, -0.176f));
                    Pair(second, (1.785f, 0.092f, 0.158f, -0.2035f, -0.18f), (1.875f, 0.128f, 0.158f, -0.2015f, -0.18f));
                }
                break;
            case "wolf_mask": // breite Schnauze, Fänge, struppige Backen
                b.Drop(main.Dark(0.12f), (1.585f, -0.045f, 0.045f, -0.29f, -0.19f), (1.645f, -0.048f, 0.048f, -0.282f, -0.19f), (1.7f, -0.032f, 0.032f, -0.213f, -0.19f));
                b.Mid(0.03f, 1.632f, 1.658f, -0.3f, -0.26f, trim);
                b.Both(0.026f, 0.038f, 1.558f, 1.588f, -0.284f, -0.27f, second);
                Pair(second, (1.565f, 0.075f, 0.1f, -0.2095f, -0.172f), (1.64f, 0.062f, 0.178f, -0.2095f, -0.172f));
                Pair(main.Dark(0.1f), (1.57f, 0.15f, 0.17f, -0.2f, -0.17f), (1.66f, 0.17f, 0.212f, -0.2f, -0.16f), (1.72f, 0.17f, 0.2f, -0.2f, -0.16f));
                Pair(trim, (1.69f, 0.04f, 0.12f, -0.2095f, -0.19f), (1.706f, 0.06f, 0.135f, -0.2095f, -0.19f)); // finstere Brauen
                if (tall)
                {
                    Pair(main, (1.775f, 0.085f, 0.18f, -0.2f, -0.16f), (1.845f, 0.11f, 0.176f, -0.198f, -0.166f), (1.89f, 0.142f, 0.16f, -0.194f, -0.174f));
                    Pair(trim, (1.79f, 0.108f, 0.16f, -0.2025f, -0.18f), (1.85f, 0.132f, 0.156f, -0.2f, -0.18f));
                }
                break;
            case "hare_mask": // stumpfe Nase, Schnurrhaare, lange Löffel
                b.Drop(second, (1.582f, -0.05f, 0.05f, -0.24f, -0.19f), (1.62f, -0.056f, 0.056f, -0.244f, -0.19f), (1.65f, -0.03f, 0.03f, -0.216f, -0.19f));
                b.Mid(0.016f, 1.62f, 1.642f, -0.25f, -0.22f, trim);
                b.Mid(0.0035f, 1.584f, 1.622f, -0.2465f, -0.23f, eye);
                b.Mid(0.02f, 1.556f, 1.584f, -0.226f, -0.2f, second.Light(0.3f)); // Zähne
                foreach (float y in (float[])[1.598f, 1.614f]) b.Both(0.05f, 0.15f, y, y + 0.004f, -0.236f, -0.231f, second);
                Pair(second, (1.64f, 0.038f, 0.122f, -0.2075f, -0.19f), (1.7f, 0.038f, 0.122f, -0.2075f, -0.19f));
                if (tall)
                {
                    Pair(main, (1.78f, 0.045f, 0.115f, -0.2f, -0.16f), (1.9f, 0.05f, 0.14f, -0.198f, -0.16f), (2.06f, 0.075f, 0.155f, -0.19f, -0.155f), (2.12f, 0.108f, 0.135f, -0.182f, -0.16f));
                    Pair(new Cloth(new Color(0.83f, 0.6f, 0.55f), 0.5f), (1.8f, 0.065f, 0.098f, -0.2035f, -0.18f), (1.9f, 0.072f, 0.12f, -0.2015f, -0.18f), (2.05f, 0.096f, 0.136f, -0.193f, -0.17f));
                }
                break;
            case "owl_mask": // große runde Augenkränze, Schnabel, Federohren
                foreach (int s in (int[])[-1, 1])
                {
                    Lens(b, new Vector3(s * 0.083f, 1.672f, 0), 0.078f, -0.2145f, -0.19f, second);
                    Lens(b, new Vector3(s * 0.083f, 1.672f, 0), 0.05f, -0.2185f, -0.19f, trim);
                    Lens(b, new Vector3(s * 0.083f, 1.672f, 0), 0.03f, -0.2205f, -0.19f, eye);
                }
                b.Drop(trim.Dark(0.25f), (1.572f, -0.006f, 0.006f, -0.23f, -0.2f), (1.62f, -0.022f, 0.022f, -0.245f, -0.19f), (1.66f, -0.018f, 0.018f, -0.222f, -0.19f));
                for (int i = -3; i <= 3; i++) b.Box(i * 0.048f - 0.017f, i * 0.048f + 0.017f, 1.75f + (i & 1) * 0.012f, 1.774f + (i & 1) * 0.012f, -0.2085f, -0.19f, second.Dark(0.25f)); // Federreihe
                if (tall) Pair(main.Dark(0.1f), (1.76f, 0.08f, 0.182f, -0.206f, -0.165f), (1.83f, 0.13f, 0.198f, -0.202f, -0.168f), (1.905f, 0.186f, 0.206f, -0.196f, -0.176f));
                break;
            default: // Hirsch: lange Nase, seitliche Ohren, Geweih
                b.Drop(main.Dark(0.1f), (1.578f, -0.036f, 0.036f, -0.262f, -0.19f), (1.62f, -0.04f, 0.04f, -0.262f, -0.19f), (1.72f, -0.032f, 0.032f, -0.215f, -0.19f));
                b.Mid(0.028f, 1.592f, 1.618f, -0.27f, -0.24f, eye);
                b.Drop(second, (1.7f, -0.014f, 0.014f, -0.2175f, -0.19f), (1.785f, -0.03f, 0.03f, -0.2085f, -0.19f)); // Blesse
                Pair(second, (1.63f, 0.05f, 0.11f, -0.2075f, -0.19f), (1.645f, 0.05f, 0.11f, -0.2075f, -0.19f));
                if (tall)
                {
                    foreach (int s in (int[])[-1, 1])
                    {
                        Vector3 P(float x, float y, float z) => new(s * x, y, z);
                        b.Stalk(main, (P(0.165f, 1.765f, -0.18f), 0.02f), (P(0.23f, 1.785f, -0.175f), 0.026f), (P(0.29f, 1.78f, -0.165f), 0.008f)); // Ohr
                        b.Stalk(trim, (P(0.08f, 1.77f, -0.185f), 0.019f), (P(0.12f, 1.87f, -0.18f), 0.016f), (P(0.2f, 1.96f, -0.165f), 0.014f), (P(0.215f, 2.08f, -0.15f), 0.011f), (P(0.19f, 2.17f, -0.15f), 0.004f));
                        b.Stalk(trim, (P(0.115f, 1.86f, -0.18f), 0.012f), (P(0.125f, 1.92f, -0.225f), 0.01f), (P(0.115f, 1.97f, -0.25f), 0.003f));
                        b.Stalk(trim, (P(0.195f, 1.955f, -0.165f), 0.012f), (P(0.265f, 1.995f, -0.17f), 0.01f), (P(0.29f, 2.06f, -0.17f), 0.003f));
                        b.Stalk(trim, (P(0.213f, 2.05f, -0.152f), 0.01f), (P(0.262f, 2.1f, -0.15f), 0.007f), (P(0.27f, 2.14f, -0.148f), 0.003f));
                    }
                }
                break;
        }
    }
}
