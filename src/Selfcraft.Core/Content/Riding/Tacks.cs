using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Riding;

/// <summary>Sattel, Zaumzeug und Satteltaschen: Kennungen, Rezepte (Leder und Nägel wie im Vorbild), Formen, Kacheln und die Regeln des Sattelzeug-Fensters.</summary>
public static class Tacks
{
    public static ushort Saddle => (ushort)(ItemIds.SecondRowFrom + (int)ContentId.Riding * ContentPacks.ItemsPerPack);
    public static ushort Bridle => (ushort)(Saddle + 1);
    public static ushort Saddlebags => (ushort)(Saddle + 2);

    public static bool Is(ushort id) => id == Saddle || id == Bridle || IsBags(id);

    /// <summary>Einfache oder feste Satteltaschen (<c>Content/Chemistry</c>)?</summary>
    public static bool IsBags(ushort id) => id == Saddlebags || id == Content.Chemistry.ChemistryItems.SturdySaddlebags;

    /// <summary>So viele Stapel reisen in diesen Taschen mit; 0, wenn keine dran hängen.</summary>
    public static int Capacity(ItemStack bags) => bags.IsEmpty ? 0 : bags.Id == Content.Chemistry.ChemistryItems.SturdySaddlebags ? Mounts.SturdyLoad : Mounts.Load;

    /// <summary>Kennung des Fensters mit den drei Plätzen und der Ladung.</summary>
    public const ContainerKind Window = ContainerKind.SaddleBags;

    public static Tack Bit(ushort id) => id == Saddle ? Tack.Saddle : id == Bridle ? Tack.Bridle : id == Saddlebags ? Tack.Bags : id == Content.Chemistry.ChemistryItems.SturdySaddlebags ? Tack.Bags | Tack.SturdyBags : Tack.None;

    /// <summary>Die drei Plätze für das Sattelzeug: „Alles nehmen“ und Sortieren lassen sie in Ruhe.</summary>
    public static bool IsGearSlot(ContainerKind kind, int slot) => kind == Window && slot < Mounts.FirstLoad;

    /// <summary>Welche Plätze des Fensters was nehmen; in die Ladung kommt nur etwas, wenn Taschen am Sattel hängen (das prüft <see cref="Locked"/>).</summary>
    public static bool Fits(int slot, ushort id) => slot switch
    {
        Mounts.SaddleSlot => id == Saddle,
        Mounts.BridleSlot => id == Bridle,
        Mounts.BagsSlot => IsBags(id),
        _ => true,
    };

    /// <summary>Gesperrt: die Ladung ohne Taschen, die Taschen ohne Sattel oder mit Inhalt, der Sattel mit Taschen.</summary>
    public static bool Locked(BlockContainer c, int slot)
    {
        var s = c.Slots;
        bool loaded = s.Skip(Mounts.FirstLoad).Any(x => !x.IsEmpty);
        return slot switch
        {
            Mounts.SaddleSlot => !s[Mounts.BagsSlot].IsEmpty,
            Mounts.BagsSlot => loaded || s[Mounts.BagsSlot].IsEmpty && s[Mounts.SaddleSlot].IsEmpty,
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
    }

    // ---------------- Kacheln (32 × 32) ----------------

    public const int Leather = 0, Dark = 1, Blanket = 2, Iron = 3, Icon = 4, TileCount = 7;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        double n = Noise(x, y, index), soft = Noise(x / 5, y / 5, index + 9);
        var c = index switch
        {
            Leather => Shade(0x9A6235, 0.86 + 0.16 * soft + 0.1 * n),
            Dark => Shade(0x5A3820, 0.85 + 0.2 * soft + 0.1 * n),
            Blanket => Shade((y / 4) % 3 == 0 ? 0xC9A35A : 0x8A3A2C, 0.85 + 0.25 * n),
            Iron => Shade(0x8C8B86, x % 16 is 3 or 4 && y % 16 is 3 or 4 ? 1.35 : 0.8 + 0.3 * n),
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
        return null;
    }
}
