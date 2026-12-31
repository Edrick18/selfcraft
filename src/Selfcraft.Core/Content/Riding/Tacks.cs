using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Riding;

/// <summary>
/// Sattel, Zaumzeug und Satteltaschen, dazu Medaillon, Knochenflöte und Sozius-Sitz: Kennungen, Rezepte (Leder und Nägel wie im Vorbild), Formen,
/// Kacheln und die Regeln des Sattelzeug-Fensters.
/// </summary>
public static class Tacks
{
    public static ushort Saddle => (ushort)(ItemIds.SecondRowFrom + (int)ContentId.Riding * ContentPacks.ItemsPerPack);
    public static ushort Bridle => (ushort)(Saddle + 1);
    public static ushort Saddlebags => (ushort)(Saddle + 2);

    /// <summary>Die vier Stirnmedaillons des Vorbilds, je mit eigenem Muster; nie umnummerieren.</summary>
    public static readonly string[] Medals = ["Sägezahn", "Flüsse", "Schlüssel", "Dreizack"];

    public static ushort Medal(int design) => (ushort)(Saddle + 3 + design);

    /// <summary>Welches Medaillon das ist, sonst −1.</summary>
    public static int MedalOf(ushort id) => id >= Saddle + 3 && id < Saddle + 3 + Medals.Length ? id - Saddle - 3 : -1;

    /// <summary>Knochenflöte: ruft das eigene Reittier.</summary>
    public static ushort Flute => (ushort)(Saddle + 7);

    public static ushort Pillion => (ushort)(Saddle + 8);
    public static ushort SturdyPillion => (ushort)(Saddle + 9);

    public static bool IsPillion(ushort id) => id == Pillion || id == SturdyPillion;

    /// <summary>Die Laterne, die ein Reittier am Hals trägt (Vorbild: die kleine Laterne).</summary>
    public static bool IsLantern(ushort id) => Lanterns.Is(id);

    /// <summary>Gehört in eines der Geschirr-Felder und wird mit Rechtsklick angelegt.</summary>
    public static bool Is(ushort id) => id == Saddle || Curbs.IsBridle(id) || IsBags(id) || MedalOf(id) >= 0 || IsPillion(id) || IsLantern(id) || Content.DecoBlankets.Is(id);

    /// <summary>In welches Feld dieses Geschirr gehört.</summary>
    public static int SlotFor(ushort id) => id == Saddle ? Mounts.SaddleSlot : Curbs.IsBridle(id) ? Mounts.BridleSlot : IsBags(id) ? Mounts.BagsSlot
        : Content.DecoBlankets.Is(id) ? Mounts.BlanketSlot : MedalOf(id) >= 0 ? Mounts.MedallionSlot : IsPillion(id) ? Mounts.PillionSlot : Mounts.LanternSlot;

    /// <summary>Einfache oder feste Satteltaschen (<c>Content/Chemistry</c>)?</summary>
    public static bool IsBags(ushort id) => id == Saddlebags || id == Content.Chemistry.ChemistryItems.SturdySaddlebags;

    /// <summary>So viele Stapel reisen in diesen Taschen mit; 0, wenn keine dran hängen.</summary>
    public static int Capacity(ItemStack bags) => bags.IsEmpty ? 0 : bags.Id == Content.Chemistry.ChemistryItems.SturdySaddlebags ? Mounts.SturdyLoad : Mounts.Load;

    /// <summary>Kennung des Fensters mit den drei Plätzen und der Ladung.</summary>
    public const ContainerKind Window = ContainerKind.SaddleBags;

    public static Tack Bit(ushort id) => id == Saddle ? Tack.Saddle : id == Bridle ? Tack.Bridle : id == Curbs.Bridle ? Tack.Bridle | Tack.Curb : id == Saddlebags ? Tack.Bags : id == Content.Chemistry.ChemistryItems.SturdySaddlebags ? Tack.Bags | Tack.SturdyBags
        : MedalOf(id) is >= 0 and var design ? Tack.Medallion | Mounts.WithDesign(design) : id == Pillion ? Tack.Pillion : id == SturdyPillion ? Tack.Pillion | Tack.SturdyPillion
        : IsLantern(id) ? Tack.Lantern : Tack.None;

    /// <summary>Die Plätze für das Geschirr: „Alles nehmen“ und Sortieren lassen sie in Ruhe.</summary>
    public static bool IsGearSlot(ContainerKind kind, int slot) => kind == Window && Mounts.IsGear(slot);

    /// <summary>Welche Plätze des Fensters was nehmen; in die Ladung kommt nur etwas, wenn Taschen am Sattel hängen (das prüft <see cref="Locked"/>).</summary>
    public static bool Fits(int slot, ushort id) => slot switch
    {
        Mounts.SaddleSlot => id == Saddle,
        Mounts.BridleSlot => Curbs.IsBridle(id),
        Mounts.BagsSlot => IsBags(id),
        Mounts.BlanketSlot => Content.DecoBlankets.Is(id),
        Mounts.MedallionSlot => MedalOf(id) >= 0,
        Mounts.PillionSlot => IsPillion(id) || Animals.Holders.IsBedroll(id),
        Mounts.LanternSlot => IsLantern(id),
        Mounts.RightHolder or Mounts.LeftHolder => Animals.Holders.Takes(id),
        _ => true,
    };

    /// <summary>
    /// Gesperrt: die Ladung ohne Taschen, die Taschen ohne Sattel oder mit Inhalt, der Sattel mit Taschen oder Sozius-Sitz, der Sitz ohne
    /// Sattel oder besetzt (dann steht die Nummer des Sozius in <see cref="BlockContainer.Setting"/>). Das Medaillon legt man nur mit Rechtsklick
    /// an, denn dabei wird man Besitzer; abnehmen geht im Fenster.
    /// </summary>
    public static bool Locked(BlockContainer c, int slot)
    {
        var s = c.Slots;
        bool loaded = false;
        for (int i = Mounts.FirstLoad; i < Mounts.BlanketSlot && i < s.Length; i++) loaded |= !s[i].IsEmpty;
        return slot switch
        {
            Mounts.SaddleSlot => !s[Mounts.BagsSlot].IsEmpty || !s[Mounts.PillionSlot].IsEmpty,
            Mounts.BagsSlot => loaded || s[Mounts.BagsSlot].IsEmpty && s[Mounts.SaddleSlot].IsEmpty,
            Mounts.BlanketSlot => false,
            Mounts.MedallionSlot => s[slot].IsEmpty,
            Mounts.PillionSlot => c.Setting != 0 || s[slot].IsEmpty && s[Mounts.SaddleSlot].IsEmpty,
            Mounts.LanternSlot or Mounts.RightHolder or Mounts.LeftHolder => false,
            >= Mounts.FirstLoad => slot - Mounts.FirstLoad >= Capacity(s[Mounts.BagsSlot]) && s[slot].IsEmpty,
            _ => false,
        };
    }

    // ---------------- Rezepte ----------------

    /// <summary>Sattel 19 Leder und zwei Sätze Nägel, Zaumzeug 7 und zwei, Satteltaschen 23 und vier (Vintage Story); Nägel aus jedem Metall.</summary>
    public static IEnumerable<Recipe> Recipes(int first)
    {
        // ein Rezept mit „Nägel (beliebig)“ je Teil: Eines je Metall fände sich nicht selbst, das Kupfer-Rezept nimmt ohnehin jeden Satz
        ushort l = ItemIds.Leather, n = Items.Recipes.AnyNails;
        yield return new Recipe(first, new ItemStack(Saddle, 1), [l, l, l, l, n, l]) { Shape = "###/###", Amounts = [5, 5, 5, 2, 2, 2] };
        yield return new Recipe(first + 1, new ItemStack(Bridle, 1), [l, l, l, l, l, l, n, l]) { Shape = "###/#_#/###", Amounts = [1, 1, 1, 1, 1, 1, 2, 1] };
        yield return new Recipe(first + 2, new ItemStack(Saddlebags, 1), [l, n, l, l, l, l, l, n, l]) { Shape = "###/###/###", Amounts = [2, 2, 2, 5, 5, 5, 2, 2, 2] };
        // Medaillons wie im Vorbild: je Muster Leder und Nägel aus Zinnbronze in anderer Anordnung
        ushort b = Nails.Of(Metal.Bronze);
        yield return new Recipe(first + 4, new ItemStack(Medal(0), 1), [l, b]) { Shape = "#/#" };
        yield return new Recipe(first + 5, new ItemStack(Medal(1), 1), [l, b, l]) { Shape = "###" };
        yield return new Recipe(first + 6, new ItemStack(Medal(2), 1), [l, l, b, b]) { Shape = "##/##" };
        yield return new Recipe(first + 7, new ItemStack(Medal(3), 1), [l, b, b]) { Shape = "#/#/#" };
        // Flöte: ein Knochen und ein Messer, das sich dabei abnutzt
        yield return new Recipe(first + 8, new ItemStack(Flute, 1), [ItemIds.Bone], ToolKind.Knife);
        // Sozius-Sitz wie im Vorbild: oben rechts ein Leder, darunter drei Mal zwei; der feste aus robustem Leder
        ushort sl = Content.Chemistry.ChemistryItems.SturdyLeather;
        yield return new Recipe(first + 9, new ItemStack(Pillion, 1), [l, l, l, l]) { Shape = "__#/###", Amounts = [1, 2, 2, 2] };
        yield return new Recipe(first + 10, new ItemStack(SturdyPillion, 1), [sl, sl, sl, sl]) { Shape = "__#/###", Amounts = [1, 2, 2, 2] };
    }

    // ---------------- Kacheln (32 × 32) ----------------

    public const int Leather = 0, Dark = 1, Blanket = 2, Iron = 3, Icon = 4, Bronze = 7, Bone = 8, TileCount = 9;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        double n = Noise(x, y, index), soft = Noise(x / 5, y / 5, index + 9);
        var c = index switch
        {
            Leather => Shade(0x9A6235, 0.86 + 0.16 * soft + 0.1 * n),
            Dark => Shade(0x5A3820, 0.85 + 0.2 * soft + 0.1 * n),
            Blanket => Shade((y / 4) % 3 == 0 ? 0xC9A35A : 0x8A3A2C, 0.85 + 0.25 * n),
            Iron => Shade(0x8C8B86, x % 16 is 3 or 4 && y % 16 is 3 or 4 ? 1.35 : 0.8 + 0.3 * n),
            Bronze => Shade(0xC48C3E, (x + y) % 16 is 4 or 5 ? 1.15 : 0.9 + 0.18 * n),
            Bone => Shade(0xDCD0B0, 0.86 + 0.1 * soft + 0.08 * n),
            _ => Shade(index == Icon ? 0x9A6235 : index == Icon + 1 ? 0x6F4627 : 0x84532E, 0.85 + 0.3 * n),
        };
        return (c.R, c.G, c.B, 255);
    }

    private static (byte R, byte G, byte B) Shade(int rgb, double f) =>
        ((byte)System.Math.Clamp((rgb >> 16 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb >> 8 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb & 255) * f, 0, 255));

    private static double Noise(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) % 1024 / 1023.0;
        }
    }

    // ---------------- Formen ----------------

    /// <summary>Das Muster auf der Scheibe (Rechtecke x0, y0, x1, y1 im Maß der Form): Sägezahn, Flüsse, Schlüssel, Dreizack.</summary>
    public static IReadOnlyList<(float X0, float Y0, float X1, float Y1)> MedalPattern(int design) => design switch
    {
        0 => [(5, 3, 6, 4), (6, 4, 7, 5), (7, 3, 8, 4), (8, 4, 9, 5), (9, 3, 10, 4), (10, 4, 11, 5), (6, 6, 10, 7)],
        1 => [(5, 6, 7, 6.8f), (7, 6.6f, 9, 7.4f), (9, 6, 11, 6.8f), (5, 3.4f, 7, 4.2f), (7, 4, 9, 4.8f), (9, 3.4f, 11, 4.2f)],
        2 => [(6, 6, 8, 7.6f), (6.6f, 2.6f, 7.4f, 6), (7.4f, 3, 8.6f, 3.8f), (9, 6, 11, 7.6f), (9.6f, 2.6f, 10.4f, 6), (8.4f, 4.2f, 9.6f, 5)],
        _ => [(7.6f, 2, 8.4f, 8), (5.6f, 5, 6.4f, 8), (9.6f, 5, 10.4f, 8), (5.6f, 4.4f, 10.4f, 5.2f)],
    };

    public static IReadOnlyList<ModelBox>? Form(ushort id, int tiles)
    {
        int leather = tiles + Leather, dark = tiles + Dark, blanket = tiles + Blanket, iron = tiles + Iron;
        ModelBox B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => new(x0, y0, z0, x1, y1, z1, tile);
        if (id == Saddle)
            return
            [
                B(3, 6, 1.5f, 13, 6.8f, 14.5f, blanket),                       // Decke
                B(3, 3, 3, 3.8f, 6, 13, blanket), B(12.2f, 3, 3, 13, 6, 13, blanket),
                B(4.5f, 6.8f, 3, 11.5f, 8.2f, 13, leather),                    // Sitz
                B(5.5f, 8.2f, 2.6f, 10.5f, 10.4f, 4.6f, dark),                 // Vorderzwiesel
                B(7, 10.4f, 3, 9, 11.6f, 4.2f, leather),
                B(4.5f, 8.2f, 11, 11.5f, 10.8f, 13.4f, dark),                  // Hinterzwiesel
                B(3, 2.4f, 5.5f, 3.6f, 6.8f, 10.5f, leather), B(12.4f, 2.4f, 5.5f, 13, 6.8f, 10.5f, leather), // Blätter
                B(2.6f, 0.6f, 7.2f, 3.2f, 3, 8, dark), B(12.8f, 0.6f, 7.2f, 13.4f, 3, 8, dark),               // Riemen
                B(2.4f, 0, 6.4f, 3.4f, 0.8f, 8.8f, iron), B(12.6f, 0, 6.4f, 13.6f, 0.8f, 8.8f, iron),           // Steigbügel
            ];
        if (id == Bridle)
            return
            [
                B(3, 9.5f, 7, 13, 10.7f, 8.4f, leather),   // Stirnriemen
                B(3, 3.5f, 7, 4.2f, 10.7f, 8.4f, leather), B(11.8f, 3.5f, 7, 13, 10.7f, 8.4f, leather), // Backenstücke
                B(4.2f, 3.5f, 7, 11.8f, 4.7f, 8.4f, dark),  // Nasenriemen
                B(2, 2.6f, 6.6f, 4.4f, 5, 7, iron), B(11.6f, 2.6f, 6.6f, 14, 5, 7, iron),             // Ringe
                B(6.5f, 10.7f, 7.2f, 9.5f, 12.6f, 8.2f, leather),
                B(2.6f, 0.4f, 7.4f, 3.4f, 2.8f, 8, dark), B(12.6f, 0.4f, 7.4f, 13.4f, 2.8f, 8, dark),  // Zügel
                B(3.4f, 0.4f, 7.4f, 12.6f, 1.2f, 8, dark),
            ];
        if (id == Saddlebags)
            return
            [
                B(1, 1, 5, 6.6f, 9, 11, leather), B(9.4f, 1, 5, 15, 9, 11, leather),                   // Taschen
                B(0.8f, 6, 4.6f, 6.8f, 9.4f, 11.4f, dark), B(9.2f, 6, 4.6f, 15.2f, 9.4f, 11.4f, dark), // Klappen
                B(3, 3.4f, 4.3f, 4.6f, 6.6f, 4.8f, iron), B(11.4f, 3.4f, 4.3f, 13, 6.6f, 4.8f, iron),  // Schnallen
                B(3, 9.4f, 6.5f, 13, 10.6f, 9.5f, leather),                                            // Steg über den Rücken
                B(6.8f, 8, 6.5f, 9.2f, 9.4f, 9.5f, blanket),
            ];
        if (id == Curbs.Bridle) return Curbs.Form(tiles);
        int bronze = tiles + Bronze, bone = tiles + Bone;
        if (MedalOf(id) is >= 0 and var design)
        {
            // Lederband quer, daran die Scheibe mit ihrem Muster in dunklem Leder
            List<ModelBox> medal =
            [
                B(2, 9.4f, 7.4f, 14, 10.6f, 8.6f, leather),
                B(7.2f, 8.4f, 7.2f, 8.8f, 9.6f, 8.8f, dark),
                B(4, 0.4f, 7.4f, 12, 9.4f, 8.6f, bronze),
                B(2.8f, 1.8f, 7.5f, 13.2f, 8, 8.5f, bronze),
            ];
            // das Muster groß auf beiden Seiten, damit man die vier auch als Sinnbild unterscheidet
            foreach (var (x0, y0, x1, y1) in MedalPattern(design))
            {
                float left = 8 + (x0 - 8) * 1.45f, right = 8 + (x1 - 8) * 1.45f, low = 4.9f + (y0 - 5) * 1.4f, high = 4.9f + (y1 - 5) * 1.4f;
                medal.Add(B(left, low, 7, right, high, 7.4f, dark));
                medal.Add(B(left, low, 8.6f, right, high, 9, dark));
            }
            return medal;
        }
        if (id == Flute)
            return
            [
                B(1, 7, 7, 15, 9, 9, bone),
                B(0.4f, 6.7f, 6.7f, 2, 9.3f, 9.3f, bone), B(14, 6.7f, 6.7f, 15.6f, 9.3f, 9.3f, bone),  // Gelenkenden
                B(4, 9, 7.6f, 5, 9.2f, 8.4f, dark), B(6.6f, 9, 7.6f, 7.6f, 9.2f, 8.4f, dark),           // Grifflöcher
                B(9.2f, 9, 7.6f, 10.2f, 9.2f, 8.4f, dark), B(11.8f, 9, 7.6f, 12.8f, 9.2f, 8.4f, dark),
                B(2.6f, 6.8f, 6.8f, 3.2f, 9.2f, 9.2f, leather),                                          // Schnur
            ];
        if (IsPillion(id))
        {
            int seat = id == SturdyPillion ? dark : leather, rim = id == SturdyPillion ? iron : dark;
            return
            [
                B(3, 5, 3, 13, 6, 13, blanket),
                B(3, 2, 4, 3.8f, 5, 12, blanket), B(12.2f, 2, 4, 13, 5, 12, blanket),
                B(4, 6, 4, 12, 8.4f, 12, seat),                                   // Polster
                B(4, 8.4f, 11, 12, 10.6f, 12.4f, seat),                           // Lehne
                B(3.4f, 6, 3.4f, 4, 8, 12.6f, rim), B(12, 6, 3.4f, 12.6f, 8, 12.6f, rim),
            ];
        }
        return null;
    }
}
