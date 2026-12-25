using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Heilmittel als richtige Körper statt ausgestanzter Bilder, wie Werkzeuge (<c>Models.Tools.cs</c>) und Schilde: Bündel aus Stängeln mit
/// Blüten, Päckchen, Rollen aus gestuften Quadern, Tonbecher und Schüssel mit Flüssigkeitsspiegel, ein Blechkasten mit Griff. Jedes Stück besteht aus
/// seinem eigenen Stoff (Leinen gewebt, Wachs gelblich, Honig golden, Ton gebrannt, Blech grau mit rotem Kreuz), die Kacheln dafür malt
/// <c>TextureAtlas.HealingParts.cs</c>. Becher, Topf und Schüssel sind die Stücke der Feuerstelle (<see cref="Piece"/>, <see cref="Vessel"/>,
/// <see cref="Dish"/>), vergrößert, damit ein Becher in der Hand nicht kleiner ist als ein Verband.
/// <para>Gebaut wird in Pixeln von der Blockecke (Mitte 8 | 8 | 8), wie ein Würfel: so liegen die Bilder der großen Flächen (Rolle, Päckchen,
/// Umschlag, Kasten) auf den Kacheln dort, wo sie gemalt sind. Die Vorderseite zeigt nach +Z: dahin blickt der Gegenstand, wenn die Hand ihn dem Spieler
/// zeigt; flache Stücke (Umschlag, Päckchen, Rolle) liegen in der X-Y-Ebene und sind in Z dünn. <see cref="Item"/> hängt sie mit −½ Block an.</para>
/// </summary>
public static partial class Models
{
    /// <summary>Die Heilmittel, die eine eigene Form haben: Kräuter, Umschlag, Verbände, Salbe, Becher, Verbandskasten und der Topf mit Tee.</summary>
    public static readonly IReadOnlyList<ushort> HealingFormIds =
    [
        ItemIds.HerbYarrow, ItemIds.HerbLavender, ItemIds.Poultice, ItemIds.LinenBandage, ItemIds.HerbTea, ItemIds.WoundSalve, ItemIds.HoneyBandage,
        ItemIds.Tincture, ItemIds.WaxedBandage, ItemIds.HealingDraught, ItemIds.FirstAidKit, ItemIds.SterileBandage, ItemIds.HerbTeaPot,
    ];

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> HealingCache = new();

    /// <summary>Die Form eines Heilmittels in Pixeln von der Blockecke (Mitte 8 | 8 | 8), oder null, wenn es keine eigene hat.</summary>
    public static IReadOnlyList<ModelBox>? HealingForm(ushort itemId)
    {
        lock (Lock)
        {
            if (HealingCache.TryGetValue(itemId, out var cached)) return cached;
            return HealingCache[itemId] = BuildHealing(itemId) is { } raw ? Separate(raw) : null; // gegen Flimmern (Models.Flicker.cs)
        }
    }

    private static List<ModelBox>? BuildHealing(ushort id)
    {
        if (id == ItemIds.HerbYarrow) return Yarrow();
        if (id == ItemIds.HerbLavender) return Lavender();
        if (id == ItemIds.Poultice) return PoulticeBody();
        if (id == ItemIds.LinenBandage) return BandageRoll(0);
        if (id == ItemIds.HoneyBandage) return BandageRoll(1);
        if (id == ItemIds.WaxedBandage) return BandageRoll(2);
        if (id == ItemIds.SterileBandage) return SterilePacket();
        if (id == ItemIds.FirstAidKit) return KitBody();
        if (id == ItemIds.WoundSalve) return SalveDish();
        if (id is ItemIds.HerbTea or ItemIds.Tincture or ItemIds.HealingDraught) return HealCup(id);
        if (id == ItemIds.HerbTeaPot) return PotForm(id); // derselbe Topf wie beim Eintopf
        return null;
    }

    private static ModelBox HB(float x0, float y0, float z0, float x1, float y1, float z1, int part, int end = -1, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, HealingParts.Tile(part), end < 0 ? -1 : HealingParts.Tile(end), TopTile: top < 0 ? -1 : HealingParts.Tile(top));

    /// <summary>Ein Quader, um (<paramref name="ox"/>, <paramref name="oy"/>, <paramref name="oz"/>) gedreht.</summary>
    private static ModelBox HR(float x0, float y0, float z0, float x1, float y1, float z1, int part, float rx, float ry, float rz, float ox, float oy, float oz) =>
        new(x0, y0, z0, x1, y1, z1, HealingParts.Tile(part), RotX: rx, RotY: ry, RotZ: rz, Ox: ox, Oy: oy, Oz: oz);

    // ---------------- Kräuter ----------------

    /// <summary>Drei Stängel, unten mit Zwirn gebunden und nach oben gefächert; (Neigung zur Seite, nach vorn, Länge der Stängel).</summary>
    private static readonly (float Tilt, float Lean, float Top)[] BundleStems = [(-17, 9, 0.9f), (0, -6, 1.2f), (15, 4, 0.8f)];

    /// <summary>Unten die Bindung aus Zwirn mit losem Ende.</summary>
    private static void Binding(List<ModelBox> list)
    {
        list.Add(HB(7.0f, 3.7f, 7.0f, 9.0f, 5.1f, 9.0f, HealingParts.Twine));
        list.Add(HB(8.5f, 2.3f, 8.8f, 9.3f, 3.7f, 9.5f, HealingParts.Twine));
    }

    /// <summary>Schafgarbe: Stängel mit flacher, cremeweißer Dolde aus Blütchen, ein paar graugrüne Blätter am Fuß.</summary>
    private static List<ModelBox> Yarrow()
    {
        var list = new List<ModelBox>();
        foreach (var (tilt, lean, top) in BundleStems)
        {
            float y = 10.4f + top; // Oberkante des Stängels
            const float ox = 8, oy = 4.4f, oz = 8;
            list.Add(HR(7.65f, 0.9f, 7.65f, 8.35f, y, 8.35f, HealingParts.Stem, lean, 0, tilt, ox, oy, oz));
            list.Add(HR(5.9f, y, 5.9f, 10.1f, y + 1.1f, 10.1f, HealingParts.YarrowHead, lean, 0, tilt, ox, oy, oz)); // die flache Dolde
            list.Add(HR(6.5f, y + 1.1f, 6.6f, 8.1f, y + 1.7f, 8.2f, HealingParts.YarrowHead, lean, 0, tilt, ox, oy, oz));
            list.Add(HR(8.2f, y + 1.1f, 8.6f, 9.8f, y + 1.7f, 10.0f, HealingParts.YarrowHead, lean, 0, tilt, ox, oy, oz));
            list.Add(HR(6.9f, y + 1.1f, 8.8f, 8.3f, y + 1.6f, 9.9f, HealingParts.YarrowHead, lean, 0, tilt, ox, oy, oz));
        }
        // gefiederte Blätter am Fuß, links, rechts und vorn
        list.Add(HR(4.4f, 5.0f, 7.5f, 7.4f, 5.45f, 8.5f, HealingParts.Leaf, 0, 0, 24, 7.4f, 5.2f, 8));
        list.Add(HR(8.6f, 5.5f, 7.5f, 11.6f, 5.95f, 8.5f, HealingParts.Leaf, 0, 0, -26, 8.6f, 5.7f, 8));
        list.Add(HR(7.5f, 4.3f, 8.9f, 8.5f, 4.75f, 11.6f, HealingParts.Leaf, -22, 0, 0, 8, 4.5f, 8.9f));
        Binding(list);
        return list;
    }

    /// <summary>Lavendel: lange, graugrüne Stängel, an der Spitze eine violette Ähre aus Quirlen, die nach oben schmaler wird.</summary>
    private static List<ModelBox> Lavender()
    {
        var list = new List<ModelBox>();
        foreach (var (tilt, lean, top) in BundleStems)
        {
            float t = top - 1;
            const float ox = 8, oy = 4.4f, oz = 8;
            list.Add(HR(7.7f, 0.9f, 7.7f, 8.3f, 9.6f + t, 8.3f, HealingParts.Leaf, lean, 0, tilt, ox, oy, oz));
            (float X, float Y0, float Y1)[] whorls = [(0.9f, 9.6f, 11.2f), (0.75f, 11.2f, 12.8f), (0.6f, 12.8f, 14.0f), (0.3f, 14.0f, 14.8f)];
            foreach (var (half, y0, y1) in whorls)
                list.Add(HR(8 - half, y0 + t, 8 - half, 8 + half, y1 + t, 8 + half, HealingParts.LavenderBud, lean, 0, tilt, ox, oy, oz));
            // einzelne Knospen seitlich zwischen den Quirlen
            list.Add(HR(6.7f, 10.2f + t, 7.6f, 7.4f, 11.0f + t, 8.4f, HealingParts.LavenderBud, lean, 0, tilt, ox, oy, oz));
            list.Add(HR(8.6f, 11.8f + t, 7.6f, 9.3f, 12.6f + t, 8.4f, HealingParts.LavenderBud, lean, 0, tilt, ox, oy, oz));
        }
        // schmale Blätter am Fuß
        list.Add(HR(3.8f, 5.0f, 7.7f, 7.4f, 5.4f, 8.3f, HealingParts.Leaf, 0, 0, 20, 7.4f, 5.2f, 8));
        list.Add(HR(8.6f, 5.4f, 7.7f, 12.2f, 5.8f, 8.3f, HealingParts.Leaf, 0, 0, -22, 8.6f, 5.6f, 8));
        Binding(list);
        return list;
    }

    // ---------------- Kräuterumschlag ----------------

    /// <summary>
    /// Flaches Leinenpäckchen wie ein Kissen (zwei überlappende Quader und eine Wölbung, vorn und hinten ein Bild mit Saum und einem Loch, durch das
    /// das Grün schaut), mit Zwirn umwickelt und mit Kräutern, die oben herausragen.
    /// </summary>
    private static List<ModelBox> PoulticeBody()
    {
        var list = new List<ModelBox>
        {
            HB(2.4f, 4.3f, 6.6f, 13.6f, 11.7f, 9.4f, HealingParts.Linen),
            HB(3.2f, 3.5f, 6.6f, 12.8f, 12.5f, 9.4f, HealingParts.Linen),
            HB(3.6f, 4.6f, 6.2f, 12.4f, 11.4f, 9.8f, HealingParts.Poultice, HealingParts.Linen, HealingParts.Linen),
            // das Band um das Päckchen, vorn ein Knoten mit zwei Enden
            HB(2.2f, 4.7f, 6.0f, 13.8f, 5.8f, 10.0f, HealingParts.Twine),
            HB(7.3f, 4.5f, 10.0f, 8.7f, 6.0f, 10.5f, HealingParts.Twine),
            HR(6.5f, 3.6f, 10.0f, 7.5f, 4.7f, 10.4f, HealingParts.Twine, 0, 0, 20, 7.5f, 4.7f, 10.2f),
            HR(8.5f, 3.6f, 10.0f, 9.5f, 4.7f, 10.4f, HealingParts.Twine, 0, 0, -20, 8.5f, 4.7f, 10.2f),
        };
        // Kräuter, die oben herausschauen: zwei Schafgarben und ein Lavendelstück
        list.Add(HR(5.6f, 11.5f, 7.7f, 6.3f, 14.6f, 8.3f, HealingParts.Stem, 0, 0, -12, 5.95f, 11.5f, 8));
        list.Add(HR(4.4f, 14.6f, 6.9f, 7.4f, 15.4f, 9.1f, HealingParts.YarrowHead, 0, 0, -12, 5.95f, 11.5f, 8));
        list.Add(HR(9.6f, 11.5f, 7.7f, 10.3f, 14.2f, 8.3f, HealingParts.Stem, 0, 0, 10, 9.95f, 11.5f, 8));
        list.Add(HR(8.7f, 14.2f, 7.0f, 11.5f, 15.0f, 9.0f, HealingParts.YarrowHead, 0, 0, 10, 9.95f, 11.5f, 8));
        list.Add(HR(7.6f, 11.5f, 7.6f, 8.6f, 14.9f, 8.6f, HealingParts.LavenderBud, 8, 0, 4, 8.1f, 11.5f, 8));
        return list;
    }

    // ---------------- Verbandsrollen ----------------

    /// <summary>
    /// Eine liegende Rolle, Stirnseite nach +Z: der Mantel aus drei gestuften Quadern (ein Achteck), vorn und hinten ein Bild mit der Spirale, unten
    /// ein loses Ende, das erst am Rand anliegt und dann abknickt. Art 0 Leinen, 1 mit Honig (Guss oben, Bahnen und Tropfen vorn), 2 gewachst
    /// (cremegelb, mit Zwirn umwickelt, vorn unten ein Knoten).
    /// </summary>
    private static List<ModelBox> BandageRoll(int kind)
    {
        int cloth = kind switch { 1 => HealingParts.HoneyLinen, 2 => HealingParts.Wax, _ => HealingParts.Linen };
        int face = kind switch { 1 => HealingParts.RollHoney, 2 => HealingParts.RollWax, _ => HealingParts.RollLinen };
        const float zb = 4.4f, zf = 10.4f; // hinten und vorn
        var list = new List<ModelBox>
        {
            HB(2.8f, 5.8f, zb, 13.2f, 10.2f, zf, cloth),
            HB(3.8f, 3.8f, zb, 12.2f, 12.2f, zf, cloth),
            HB(5.8f, 2.8f, zb, 10.2f, 13.2f, zf, cloth),
            // die Bilder von vorn und hinten (die Ecken sind durchsichtig)
            HB(2.8f, 2.8f, zf, 13.2f, 13.2f, zf + 0.1f, face),
            HB(2.8f, 2.8f, zb - 0.1f, 13.2f, 13.2f, zb, face),
            // das lose Ende mit gesäumten Rändern: liegt vorn am Rand an und knickt nach vorn unten ab
            HB(9.9f, 3.0f, zf + 0.1f, 12.5f, 8.0f, zf + 0.6f, HealingParts.LinenHem),
            HR(9.9f, 0.2f, zf + 0.1f, 12.5f, 3.0f, zf + 0.6f, HealingParts.LinenHem, -40, 0, 0, 11.2f, 3.0f, zf + 0.35f),
        };
        if (kind == 1)
        {
            list.Add(HB(5.6f, 13.2f, zb + 0.6f, 10.0f, 13.8f, zf + 0.9f, HealingParts.Honey)); // Guss oben, läuft vorn über den Rand
            list.Add(HB(8.5f, 6.8f, zf + 0.1f, 9.6f, 13.4f, zf + 0.6f, HealingParts.Honey));  // lange Bahn
            list.Add(HB(8.3f, 5.6f, zf, 9.8f, 7.0f, zf + 0.9f, HealingParts.Honey));           // dicker Tropfen am Ende
            list.Add(HB(6.2f, 10.6f, zf + 0.1f, 7.0f, 13.4f, zf + 0.5f, HealingParts.Honey));  // kurze Bahn
            list.Add(HB(6.0f, 9.8f, zf, 7.2f, 10.8f, zf + 0.7f, HealingParts.Honey));
        }
        if (kind == 2)
        {
            // Zwirn rund um die Rolle in der Mitte: ein Ring aus den drei Stufen, jede 0,2 größer
            const float ZW0 = 7.0f, ZW1 = 8.0f;
            list.Add(HB(2.6f, 5.6f, ZW0, 13.4f, 10.4f, ZW1, HealingParts.Twine));
            list.Add(HB(3.6f, 3.6f, ZW0, 12.4f, 12.4f, ZW1, HealingParts.Twine));
            list.Add(HB(5.6f, 2.6f, ZW0, 10.4f, 13.4f, ZW1, HealingParts.Twine));
            // der Knoten unten mit zwei Enden
            list.Add(HB(7.3f, 1.9f, ZW0, 8.7f, 2.9f, ZW1, HealingParts.Twine));
            list.Add(HR(6.4f, 1.2f, ZW0, 7.4f, 2.2f, ZW1, HealingParts.Twine, 0, 0, 25, 7.4f, 2.2f, 7.5f));
            list.Add(HR(8.6f, 1.2f, ZW0, 9.6f, 2.2f, ZW1, HealingParts.Twine, 0, 0, -25, 8.6f, 2.2f, 7.5f));
        }
        return list;
    }

    // ---------------- Steriler Verband ----------------

    /// <summary>Weiß versiegeltes Päckchen, Vorderseite nach +Z: Folie mit Fenster und blaugrünem Kreuz, oben und unten geriffelte Nähte, ein blaugrüner Streifen rundum.</summary>
    private static List<ModelBox> SterilePacket() =>
    [
        HB(3.2f, 2.6f, 7.0f, 12.8f, 13.4f, 9.0f, HealingParts.Packet, HealingParts.Foil, HealingParts.Foil),
        HB(3.2f, 13.4f, 7.4f, 12.8f, 14.5f, 8.6f, HealingParts.FoilSeal),
        HB(3.2f, 1.5f, 7.4f, 12.8f, 2.6f, 8.6f, HealingParts.FoilSeal),
        HB(3.0f, 4.8f, 6.85f, 13.0f, 6.0f, 9.15f, HealingParts.Teal),
    ];

    // ---------------- Verbandskasten ----------------

    /// <summary>
    /// Blechkasten mit Deckel, Griff, Schließen und Scharnieren; vorn (+Z) auf dem Schild das rote Kreuz. Das Bild der Vorderseite, des Deckels und der
    /// Stirnseiten liegt auf den Kacheln so, wie es gemalt ist (Körper x 1 bis 15, y 2 bis 9,5; Deckel y 9,5 bis 12).
    /// </summary>
    private static List<ModelBox> KitBody() =>
    [
        HB(1.0f, 2.0f, 5.2f, 15.0f, 9.5f, 10.8f, HealingParts.KitFront, HealingParts.KitEnd, HealingParts.KitTop),
        HB(0.8f, 9.5f, 5.0f, 15.2f, 12.0f, 11.0f, HealingParts.KitFront, HealingParts.KitEnd, HealingParts.KitTop),
        // Griff: zwei Pfosten auf Lagern und ein Bügel
        HB(4.2f, 12.0f, 7.0f, 5.8f, 12.6f, 9.0f, HealingParts.IronDark),
        HB(10.2f, 12.0f, 7.0f, 11.8f, 12.6f, 9.0f, HealingParts.IronDark),
        HB(4.6f, 12.6f, 7.4f, 5.4f, 14.6f, 8.6f, HealingParts.IronDark),
        HB(10.6f, 12.6f, 7.4f, 11.4f, 14.6f, 8.6f, HealingParts.IronDark),
        HB(4.6f, 14.0f, 7.4f, 11.4f, 14.8f, 8.6f, HealingParts.IronDark),
        // Schließen aus Messing über der Fuge, darunter der Haken am Kasten
        HB(3.0f, 8.3f, 10.8f, 4.6f, 10.5f, 11.5f, HealingParts.Brass),
        HB(11.4f, 8.3f, 10.8f, 13.0f, 10.5f, 11.5f, HealingParts.Brass),
        HB(3.3f, 7.4f, 10.8f, 4.3f, 8.3f, 11.2f, HealingParts.IronDark),
        HB(11.7f, 7.4f, 10.8f, 12.7f, 8.3f, 11.2f, HealingParts.IronDark),
        // Scharniere hinten
        HB(3.0f, 8.6f, 4.6f, 5.0f, 10.4f, 5.2f, HealingParts.IronDark),
        HB(11.0f, 8.6f, 4.6f, 13.0f, 10.4f, 5.2f, HealingParts.IronDark),
    ];

    // ---------------- Becher, Topf, Schüssel ----------------

    /// <summary>
    /// Becher Tee, Tinktur oder Trank: der Tonbecher der Gefäße (<see cref="OpenCup"/>, achteckig mit Henkel, 7,2 Pixel breit und 8 hoch); dazu was den Inhalt verrät (Tee dampft,
    /// die Tinktur trägt ein Blatt, der Trank Goldfunken). Der Spiegel steht fast am Rand und hat eine eigene, leuchtende Kachel.
    /// </summary>
    private static List<ModelBox> HealCup(ushort id)
    {
        // der Spiegel hat eine eigene, leuchtende Kachel (Tee grünbraun, Tinktur bernstein, Trank golden): die des Symbols ist zu dunkel, um in der Hand zu leuchten
        int surfaceTile = HealingParts.Tile(id == ItemIds.HerbTea ? HealingParts.TeaSurface : id == ItemIds.Tincture ? HealingParts.TinctureSurface : HealingParts.DraughtSurface);
        var list = new List<ModelBox>();
        OpenCup(list, surfaceTile, BlockRegistry.TileFiredClay, CupFull);
        float surface = CupFull; // Oberkante des Spiegels
        if (id == ItemIds.HerbTea) // zwei Fäden Dampf, im Zickzack nach oben
        {
            foreach (float x in new[] { 6.5f, 8.9f })
                for (int i = 0; i < 3; i++)
                    list.Add(HB(x + (i % 2) * 0.6f, CupTop + 0.3f + i * 0.7f, 5.3f, x + 0.8f + (i % 2) * 0.6f, CupTop + 0.9f + i * 0.7f, 6.1f, HealingParts.Foil)); // über dem hinteren Rand, nicht vor dem Spiegel
        }
        if (id == ItemIds.Tincture) // ein Kräuterblatt schwimmt darin
            list.Add(HR(7.1f, surface - 0.05f, 7.4f, 8.9f, surface + 0.25f, 8.4f, HealingParts.Leaf, 0, 30, 0, 8, surface, 7.9f));
        if (id == ItemIds.HealingDraught) // Goldfunken über dem Trank
        {
            list.Add(HR(6.7f, surface + 0.7f, 7.3f, 7.6f, surface + 1.5f, 8.1f, HealingParts.Honey, 0, 45, 0, 7.15f, surface + 1.1f, 7.7f));
            list.Add(HR(8.7f, surface + 1.4f, 8.3f, 9.4f, surface + 2.0f, 8.9f, HealingParts.Honey, 0, 45, 0, 9.05f, surface + 1.7f, 8.6f));
            list.Add(HR(7.7f, surface + 2.0f, 7.0f, 8.3f, surface + 2.5f, 7.6f, HealingParts.Honey, 0, 45, 0, 8.0f, surface + 2.25f, 7.3f));
        }
        return list;
    }

    /// <summary>Wundsalbe: die flache Tonschüssel (<see cref="Dish"/>), doppelt so groß, bis zum Rand voll Salbe mit einem Häufchen in der Mitte und einem Kräuterblatt.</summary>
    private static List<ModelBox> SalveDish()
    {
        const float s = 1.8f, y0 = 5.66f; // Höhe 2,6 mal s; nicht breiter, als die Hand es zeigen darf (HealingUiTests: ein Fünftel des Bildes)
        var list = new List<ModelBox>();
        Place(list, Dish(3.4f, 2.6f, BlockRegistry.TileFiredClay, HealingParts.Tile(HealingParts.Salve)), 8, y0, 8, s);
        float surface = y0 + (2.6f - 0.4f) * s;
        list.Add(HB(6.1f, surface, 6.2f, 9.9f, surface + 1.1f, 9.8f, HealingParts.Salve));
        list.Add(HB(6.9f, surface + 1.1f, 7.0f, 9.1f, surface + 1.7f, 9.0f, HealingParts.Salve));
        list.Add(HR(9.9f, surface - 0.05f, 5.6f, 12.4f, surface + 0.3f, 6.8f, HealingParts.Leaf, 0, 25, 0, 11, surface, 6.2f));
        return list;
    }
}
