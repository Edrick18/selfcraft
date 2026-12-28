using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Paket Kleidung: die Körper der neuen Stücke (Handschuhe, Fäustlinge, Parka, Umhang, Poncho, Pelzüberwurf, Gesichtstuch, Schneemaske,
/// Bärenpelze und Fellstücke), im selben Baukasten wie die übrige Kleidung (<c>Models.FormsArmorWear.cs</c>).
/// </summary>
public static partial class Models
{
    /// <summary>Die Gegenstände des Pakets mit eigener Form (ohne die Rüstungsteile, die führt <see cref="ArmorParts"/>).</summary>
    private static readonly ushort[] ClothingPackIds =
    [
        ItemIds.LeatherGloves, ItemIds.FurMittens, ItemIds.Parka, ItemIds.LinenCape, ItemIds.Poncho, ItemIds.FurWrap, ItemIds.FaceCloth, ItemIds.SnowMask,
        ItemIds.BrownBearPelt, ItemIds.BlackBearPelt, ItemIds.PolarBearPelt, ItemIds.BrownBearPiece, ItemIds.BlackBearPiece, ItemIds.PolarBearPiece,
        ItemIds.PandaPelt, ItemIds.SunBearPelt, ItemIds.PandaPiece, ItemIds.SunBearPiece, // Paket Wildlife
    ];

    /// <summary>Die Fell- und Holzteile: die Gestalt des Leders oder der Lamellen aus Kupfer, mit den Flächen von Fell und Holz.</summary>
    private static List<ModelBox>? ClothingPartForm(ArmorPartInfo p)
    {
        if (p.Form == ArmorForm.Makeshift)
        {
            var b = new ArmorFormBuilder();
            MakeshiftShape(b);
            return Finish(b);
        }
        if (p.Form == ArmorForm.Pelt)
        {
            int fur = p.Stuff switch
            {
                ArmorStuff.PolarBear => F.PolarPelt, ArmorStuff.BlackBear => F.BlackPelt, ArmorStuff.SunBear => F.SunPelt,
                ArmorStuff.PandaBear => p.Spot is ArmorSpot.Helm or ArmorSpot.Chest ? F.PandaPelt : F.BlackPelt, _ => F.BrownPelt, // der Panda hat schwarze Arme und Beine
            };
            // beim Sonnenbären säumt das helle Fell, beim Panda die jeweils andere Farbe (sonst sähe sein schwarzes Stück aus wie Schwarzbär)
            int edge = p.Stuff == ArmorStuff.SunBear ? F.SunPatch : p.Stuff == ArmorStuff.PandaBear ? (fur == F.BlackPelt ? F.PandaPelt : F.BlackPelt) : F.PeltSkin;
            return Resurfaced(ArmorPartForm(p with { Form = ArmorForm.Leather, Stuff = ArmorStuff.Leather }), (F.Leather, fur), (F.Burnish, edge), (F.Brass, F.Bone));
        }
        return Resurfaced(ArmorPartForm(p with { Stuff = ArmorStuff.Copper }), (F.Lamella, F.Wood), (F.Bright, F.Wood), (F.Shadow, F.WoodDark),
            (F.Plate, F.Wood), (F.Brass, F.WoodDark));
    }

    private static List<ModelBox>? Resurfaced(List<ModelBox>? boxes, params (int From, int To)[] swaps)
    {
        if (boxes is null) return null;
        int Swap(int tile)
        {
            foreach (var (from, to) in swaps)
                if (tile == F.Tile(from)) return F.Tile(to);
            return tile;
        }
        return [.. boxes.Select(b => b with { Tile = Swap(b.Tile), EndTile = b.EndTile < 0 ? -1 : Swap(b.EndTile), TopTile = b.TopTile < 0 ? -1 : Swap(b.TopTile) })];
    }

    /// <summary>Behelfspanzer: sechs Holzscheite nebeneinander, mit Zwirn gebunden, zwei Trageschnüre.</summary>
    private static void MakeshiftShape(ArmorFormBuilder b)
    {
        for (int i = 0; i < 6; i++)
        {
            int r = AfRank(i, 6); // links und rechts gleich
            float x = -4.2f + i * 1.4f, top = 4.4f - (r == 0 ? 0.9f : 0) + r * 0.25f;
            b.Box(x + 0.08f, x + 1.32f, -5.0f + r % 2 * 0.35f, top, -0.7f, 0.7f + r % 2 * 0.12f, r % 2 == 0 ? F.Wood : F.WoodDark);
        }
        foreach (float y in new[] { -2.6f, 2.0f })
        {
            b.Box(-4.35f, 4.35f, y, y + 0.55f, 0.6f, 1.1f, F.Twine);
            b.Box(-4.35f, 4.35f, y, y + 0.55f, -1.0f, -0.55f, F.Twine);
        }
        b.Pair(1.5f, 2.2f, 3.8f, 6.0f, -0.35f, 0.35f, F.Twine);
        b.Box(-2.2f, 2.2f, 5.55f, 6.05f, -0.3f, 0.3f, F.Twine);
    }

    /// <summary>Baut das Stück in <paramref name="b"/>; falsch, wenn es keines dieses Pakets ist.</summary>
    private static bool ClothingPackShape(ArmorFormBuilder b, ushort id)
    {
        if (id == ItemIds.LeatherGloves) { foreach (int side in new[] { -1, 1 }) GloveShape(b, side); }
        else if (id == ItemIds.FurMittens) { foreach (int side in new[] { -1, 1 }) MittenShape(b, side); }
        else if (id == ItemIds.Parka) ParkaShape(b);
        else if (id == ItemIds.LinenCape) LinenCapeShape(b);
        else if (id == ItemIds.Poncho) PonchoShape(b);
        else if (id == ItemIds.FurWrap) FurWrapShape(b);
        else if (id == ItemIds.FaceCloth) FaceClothShape(b);
        else if (id == ItemIds.SnowMask) SnowMaskShape(b);
        else if (id == ItemIds.BrownBearPelt) PeltShape(b, F.BrownPelt);
        else if (id == ItemIds.BlackBearPelt) PeltShape(b, F.BlackPelt);
        else if (id == ItemIds.PolarBearPelt) PeltShape(b, F.PolarPelt);
        else if (id == ItemIds.BrownBearPiece) PeltPieces(b, F.BrownPelt);
        else if (id == ItemIds.BlackBearPiece) PeltPieces(b, F.BlackPelt);
        else if (id == ItemIds.PolarBearPiece) PeltPieces(b, F.PolarPelt);
        else if (id == ItemIds.PandaPelt) PandaPeltShape(b);
        else if (id == ItemIds.SunBearPelt) SunPeltShape(b);
        else if (id == ItemIds.PandaPiece) PeltPieces(b, F.PandaPelt, F.BlackPelt);
        else if (id == ItemIds.SunBearPiece) PeltPieces(b, F.SunPelt, F.SunPatch);
        else return false;
        return true;
    }

    /// <summary>Ein Lederhandschuh, die Finger nach oben: Stulpe mit Riemen, Handfläche, vier Finger verschieden lang, der Daumen abgespreizt.</summary>
    private static void GloveShape(ArmorFormBuilder b, int side)
    {
        float c = side * 3.2f;
        b.Box(c - 1.9f, c + 1.9f, -5.0f, -2.6f, -1.2f, 1.2f, F.Glove);
        b.Box(c - 2.0f, c + 2.0f, -4.4f, -3.7f, -1.35f, 1.35f, F.Strap);
        b.Box(c - 1.7f, c + 1.7f, -2.6f, 1.2f, -0.9f, 0.9f, F.Glove);
        float[] tall = side < 0 ? [2.4f, 3.3f, 3.6f, 3.0f] : [3.0f, 3.6f, 3.3f, 2.4f];
        for (int i = 0; i < 4; i++) b.Box(c - 1.7f + i * 0.87f, c - 1.7f + i * 0.87f + 0.74f, 1.2f, 1.2f + tall[i], -0.7f, 0.7f, F.Glove);
        float t = c - side * 1.7f; // der Daumen zeigt zur Mitte
        b.Turn(t - 0.45f, t + 0.45f, -1.8f, 1.0f, -0.7f, 0.7f, F.Glove, 0, 0, side * 28, px: t, py: -1.8f, pz: 0);
    }

    /// <summary>Ein Fäustling: breite, oben runde Fellhand, ein Daumen, ein heller Pelzrand.</summary>
    private static void MittenShape(ArmorFormBuilder b, int side)
    {
        float c = side * 3.4f;
        b.Ring(c - 2.1f, c + 2.1f, -4.8f, -3.0f, -1.6f, 1.6f, 0.7f, F.FurTrim);
        b.Box(c - 1.5f, c + 1.5f, -4.4f, -3.0f, -0.9f, 0.9f, F.Dark);
        b.Box(c - 1.9f, c + 1.9f, -3.0f, 2.6f, -1.25f, 1.25f, F.PadFur);
        b.Box(c - 1.6f, c + 1.6f, 2.6f, 3.7f, -1.05f, 1.05f, F.PadFur);
        b.Box(c - 1.0f, c + 1.0f, 3.7f, 4.4f, -0.8f, 0.8f, F.PadFur);
        float t = c - side * 1.9f;
        b.Turn(t - 0.65f, t + 0.65f, -1.6f, 1.2f, -0.9f, 0.9f, F.PadFur, 0, 0, side * 30, px: t, py: -1.6f, pz: 0);
    }

    /// <summary>Parka: dickes gestepptes Leder mit Ärmeln, Knebelverschluss, Pelzsaum, hinten die Kapuze mit Pelzrand.</summary>
    private static void ParkaShape(ArmorFormBuilder b)
    {
        Torso(b, F.Parka, 4.0f, -5.4f, F.FurTrim);
        b.TurnPair(3.6f, 6.0f, -3.6f, 4.6f, -2.1f, 2.1f, F.Parka, 0, 0, 16, py: 4.6f);       // Ärmel
        b.TurnPair(3.55f, 6.05f, -4.6f, -3.5f, -2.25f, 2.25f, F.FurTrim, 0, 0, 16, py: 4.6f); // Pelzbündchen
        b.Box(-4.1f, 4.1f, -6.0f, -5.1f, -2.7f, 2.7f, F.FurTrim);                            // Saum
        b.Box(-0.4f, 0.4f, -5.0f, 4.6f, 2.6f, 3.2f, F.Strap);                                // Leiste
        foreach (float y in new[] { -3.4f, -1.0f, 1.4f, 3.4f }) b.Box(-1.2f, 1.2f, y, y + 0.55f, 2.75f, 3.35f, F.Bone); // Knebel
        b.Box(-2.9f, 2.9f, 1.6f, 4.9f, -4.3f, -2.6f, F.Parka);                               // Kapuze auf dem Rücken
        b.Box(-2.0f, 2.0f, 0.4f, 1.6f, -3.9f, -2.6f, F.Parka);
        b.Box(-3.2f, 3.2f, 4.6f, 5.7f, -4.5f, -2.4f, F.FurTrim);
    }

    /// <summary>Leinenumhang: Schulterjoch mit Messingschließe, hinten lang fallendes Tuch mit Falten, vorn offen.</summary>
    private static void LinenCapeShape(ArmorFormBuilder b)
    {
        int s = F.Hood;
        b.Box(-3.4f, 3.4f, 3.2f, 4.4f, -2.2f, 2.0f, s);
        b.Ring(-1.9f, 1.9f, 4.4f, 5.0f, -1.5f, 1.5f, 0.6f, F.HoodEdge);
        b.Box(-1.3f, 1.3f, 4.4f, 4.7f, -0.9f, 0.9f, F.Dark);
        b.Box(-3.6f, 3.6f, -1.0f, 3.2f, -2.6f, -1.7f, s);
        b.Box(-4.2f, 4.2f, -5.4f, -1.0f, -3.0f, -2.1f, s);
        foreach (float x in new[] { -2.4f, 0f, 2.4f }) b.Box(x - 0.35f, x + 0.35f, -5.4f, 2.4f, -3.4f, -2.9f, F.HoodEdge); // Falten
        b.Box(-4.3f, 4.3f, -6.0f, -5.3f, -3.1f, -2.0f, F.HoodEdge);                          // Saum
        b.Pair(2.5f, 3.6f, -1.8f, 3.2f, -1.7f, 2.0f, s);                                     // die Seiten über die Schultern
        b.Pair(2.6f, 4.2f, -5.2f, -1.8f, -2.2f, 1.6f, s);
        b.Box(-2.8f, 2.8f, 3.4f, 4.0f, 2.0f, 2.3f, F.Strap);
        b.Box(-0.6f, 0.6f, 3.1f, 4.3f, 2.2f, 2.8f, F.Brass);                                 // Schließe
    }

    /// <summary>Poncho: gewebtes Tuch mit Kopfloch, vorn und hinten schräg fallend, an den Säumen Fransen.</summary>
    private static void PonchoShape(ArmorFormBuilder b)
    {
        int s = F.Poncho;
        b.Box(-3.6f, 3.6f, 3.4f, 4.4f, -2.2f, 2.2f, s);
        b.Ring(-1.8f, 1.8f, 4.4f, 5.0f, -1.4f, 1.4f, 0.55f, F.Strap);
        b.Box(-1.2f, 1.2f, 4.4f, 4.75f, -0.8f, 0.8f, F.Dark);
        foreach (int front in new[] { -1, 1 })
        {
            float a = front * 2.0f, c = front * 2.9f;
            b.Box(-4.2f, 4.2f, 0.4f, 3.6f, MathF.Min(a, c), MathF.Max(a, c), s);
            b.Box(-5.0f, 5.0f, -3.6f, 0.4f, MathF.Min(front * 2.3f, front * 3.2f), MathF.Max(front * 2.3f, front * 3.2f), s);
            for (int i = 0; i < 7; i++) b.Box(-4.7f + i * 1.45f, -4.7f + i * 1.45f + 0.6f, -5.0f, -3.6f, front * 2.65f - 0.25f, front * 2.65f + 0.25f, F.Twine);
        }
        b.TurnPair(3.4f, 4.4f, 0.0f, 4.4f, -2.2f, 2.2f, s, 0, 0, 30, py: 4.4f);             // über die Arme
    }

    /// <summary>Pelzüberwurf: ein dicker Kragen aus Pelz über Schultern und Rücken, vorn mit einem Knochenknebel geschlossen.</summary>
    private static void FurWrapShape(ArmorFormBuilder b)
    {
        int s = F.PadFur, t = F.FurTrim;
        b.Box(-5.2f, 5.2f, 0.4f, 2.6f, -3.4f, -1.2f, s);                                     // hinten
        b.Box(-4.4f, 4.4f, -2.4f, 0.4f, -3.2f, -1.6f, s);
        b.Box(-3.4f, 3.4f, -3.6f, -2.4f, -3.0f, -1.8f, t);
        b.Pair(2.6f, 5.6f, 0.8f, 3.0f, -1.2f, 2.4f, s);                                      // Schultern
        b.Pair(1.0f, 3.8f, -0.4f, 2.0f, 2.0f, 3.2f, s);                                      // vorn
        b.Box(-3.0f, 3.0f, 2.6f, 4.2f, -2.8f, -1.0f, t);                                     // Kragen
        b.Pair(1.7f, 3.2f, 2.2f, 3.8f, -1.0f, 2.6f, t);
        b.Box(-1.3f, 1.3f, 0.6f, 1.2f, 2.8f, 3.6f, F.Bone);                                  // Knebel
        b.Box(-1.0f, 1.0f, 0.7f, 1.1f, 2.4f, 2.8f, F.Strap);
    }

    /// <summary>Gesichtstuch: ein Band um den Kopf, vorn ein Dreieck aus Leinen bis unters Kinn, hinten der Knoten.</summary>
    private static void FaceClothShape(ArmorFormBuilder b)
    {
        int s = F.Linen;
        b.Ring(-4.0f, 4.0f, 0.8f, 2.4f, -4.0f, 4.0f, 0.55f, s);
        b.Box(-3.6f, 3.6f, -0.8f, 0.8f, 3.45f, 4.2f, s);
        b.Box(-2.6f, 2.6f, -2.2f, -0.8f, 3.45f, 4.1f, s);
        b.Box(-1.5f, 1.5f, -3.4f, -2.2f, 3.45f, 4.0f, s);
        b.Box(-0.6f, 0.6f, -4.2f, -3.4f, 3.45f, 3.9f, s);
        b.Box(-3.7f, 3.7f, 2.0f, 2.45f, 4.0f, 4.35f, F.Twine);
        b.Box(-0.8f, 0.8f, 0.6f, 2.2f, -4.8f, -4.0f, s);                                     // Knoten
        b.Pair(0.5f, 1.2f, -2.0f, 0.8f, -4.6f, -4.2f, s);                                    // Enden
    }

    /// <summary>Schneemaske: ein Brettchen Birkenholz mit zwei Sehschlitzen vor den Augen, ein Riemen um den Kopf, darunter ein Tuch.</summary>
    private static void SnowMaskShape(ArmorFormBuilder b)
    {
        int w = F.MaskWood;
        b.Box(-4.0f, 4.0f, 1.4f, 2.4f, 3.4f, 4.4f, w);
        b.Box(-4.0f, 4.0f, -0.4f, 0.6f, 3.4f, 4.4f, w);
        b.Box(-4.0f, -3.0f, 0.6f, 1.4f, 3.4f, 4.4f, w);
        b.Box(3.0f, 4.0f, 0.6f, 1.4f, 3.4f, 4.4f, w);
        b.Box(-0.7f, 0.7f, 0.6f, 1.4f, 3.4f, 4.4f, w);
        b.Pair(0.7f, 3.0f, 0.6f, 1.4f, 3.45f, 3.8f, F.Dark);                                 // die Schlitze
        b.Ring(-4.2f, 4.2f, 0.7f, 1.5f, -4.2f, 3.5f, 0.45f, F.Strap);
        b.Box(-3.2f, 3.2f, -2.2f, -0.4f, 3.5f, 4.2f, F.Linen);
        b.Box(-2.0f, 2.0f, -3.6f, -2.2f, 3.5f, 4.1f, F.Linen);
    }

    /// <summary>Pandapelz: weiß, Läufe und Ohren schwarz, quer über die Schultern ein schwarzer Sattel.</summary>
    private static void PandaPeltShape(ArmorFormBuilder b)
    {
        PeltShape(b, F.PandaPelt, F.BlackPelt);
        b.Box(-4.05f, 4.05f, 0.6f, 1.0f, 1.2f, 3.4f, F.BlackPelt);
    }

    /// <summary>Sonnenbärenpelz: fast schwarz, am Hals der helle Halbmond.</summary>
    private static void SunPeltShape(ArmorFormBuilder b)
    {
        PeltShape(b, F.SunPelt);
        b.Box(-1.5f, 1.5f, 1.2f, 1.6f, 4.1f, 4.8f, F.SunPatch);
        b.Pair(1.0f, 1.8f, 1.2f, 1.6f, 4.8f, 5.3f, F.SunPatch);
    }

    /// <summary>Ein Bärenpelz, ausgebreitet: Leib, vier Läufe, Halslappen, am Rand die helle Haut. <paramref name="limbs"/>: eigenes Fell für Läufe und Ohren.</summary>
    private static void PeltShape(ArmorFormBuilder b, int fur, int limbs = -1)
    {
        if (limbs < 0) limbs = fur;
        int skin = F.PeltSkin;
        b.Box(-4.0f, 4.0f, -0.5f, 0.6f, -4.6f, 4.0f, fur);
        b.Box(-4.4f, 4.4f, -0.9f, -0.5f, -5.0f, 4.4f, skin);
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * 4.9f;
            b.Turn(x - 1.6f, x + 1.6f, -0.45f, 0.5f, 1.9f, 4.4f, limbs, 0, side * 32, 0);     // Vorderläufe
            b.Turn(x - 1.6f, x + 1.6f, -0.4f, 0.45f, -5.0f, -2.5f, limbs, 0, -side * 32, 0);  // Hinterläufe
        }
        b.Box(-2.0f, 2.0f, -0.45f, 1.2f, 4.0f, 6.4f, fur);                                   // Hals und Kopfhaut
        b.Pair(1.0f, 2.0f, 1.2f, 2.0f, 5.4f, 6.2f, limbs);                                   // Ohren
        b.Box(-0.8f, 0.8f, -0.4f, 0.4f, -6.2f, -4.6f, fur);                                  // Stummelschwanz
    }

    /// <summary>Zugeschnittene Fellstücke: drei Lappen versetzt übereinander, mit Zwirn zusammengebunden. <paramref name="middle"/>: Fell des mittleren Lappens.</summary>
    private static void PeltPieces(ArmorFormBuilder b, int fur, int middle = -1)
    {
        b.Mid(4.2f, -2.0f, -0.9f, -3.2f, 3.0f, fur);
        b.Mid(4.25f, -2.35f, -2.0f, -3.25f, 3.05f, F.PeltSkin);
        b.Mid(3.5f, -0.9f, 0.2f, -2.6f, 3.4f, middle < 0 ? fur : middle);
        b.Mid(2.8f, 0.2f, 1.3f, -3.4f, 2.4f, fur);
        b.Mid(0.5f, -2.45f, 1.6f, -3.65f, -3.3f, F.Twine);
        b.Mid(0.5f, -2.45f, 1.6f, 3.3f, 3.65f, F.Twine);
        b.Mid(0.5f, 1.3f, 1.65f, -3.3f, 3.3f, F.Twine);
    }
}
