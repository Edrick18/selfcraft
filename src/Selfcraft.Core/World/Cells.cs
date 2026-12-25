using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Moderne, Gruppe „Denkendes Lager“: Laufwerk mit Speicherzellen, Fertiger, Handterminal. Kennungen ab <see cref="BlockIds.CellsFrom"/>.
/// Alle Zahlen vorläufig (Entwurf von Claude).
///
/// <para><b>Speicherzelle:</b> Der Gegenstand trägt nur eine Kennung (<see cref="ItemStack.Extra"/>, 0 = noch nie benutzt) und in
/// <see cref="ItemStack.Data"/>, wie voll sie ist. Der Inhalt liegt beim Server unter dieser Kennung, genau einmal: So kann er mit dem
/// Gegenstand weder verdoppelt werden noch verloren gehen.</para>
/// </summary>
public static class Cells
{
    public const ushort Drive = BlockIds.CellsFrom, Crafter = BlockIds.CellsFrom + 8;

    // ---------------- Laufwerk und Speicherzellen ----------------

    /// <summary>So viele Speicherzellen passen in ein Laufwerk.</summary>
    public const int DriveSlots = 8;

    /// <summary>Verbrauch des Laufwerks: Grundverbrauch und je Zelle (Watt).</summary>
    public const double DriveWatts = 20, WattsPerCell = 2;

    /// <summary>So viele Stück und so viele Sorten fasst eine Speicherzelle.</summary>
    public const int CellPieces = 4096, CellKinds = 64;

    // ---------------- Fertiger ----------------

    /// <summary>Verbrauch des Fertigers beim Arbeiten und in Bereitschaft (Watt).</summary>
    public const double CrafterWatts = 60, CrafterIdleWatts = 5;

    /// <summary>So lange braucht er für einmal Herstellen bei vollem Strom (Sekunden).</summary>
    public const double CraftSeconds = 1;

    /// <summary>Felder des Fertigers: neun für die geholten Zutaten, dahinter das Werkzeug.</summary>
    public const int CrafterSlots = Recipes.GridSize + 1, CrafterToolSlot = Recipes.GridSize;

    /// <summary>Höchstens so viele Stück je Auftrag oder Vorrat (fünf Stellen im Eingabefeld).</summary>
    public const int MaxAmount = 99_999;

    // ---------------- Handterminal ----------------

    /// <summary>So lange reicht eine Ladung bei offenem Fenster (Sekunden).</summary>
    public const int TerminalSeconds = 900;

    public static readonly ModernKind[] Kinds =
    [
        new(Drive, "cell_drive", "Laufwerk")
        {
            Faced = true, HasOn = true, Part = ElectricPart.Device, Container = ContainerKind.CellDrive, Tile = 1, Hardness = 2f,
        },
        new(Crafter, "crafter", "Fertiger")
        {
            Faced = true, HasOn = true, Part = ElectricPart.Device, Container = ContainerKind.Crafter, Tile = 1, Hardness = 2f,
        },
    ];

    private static int Tile(int k) => Modern.Tile(ModernGroup.Cells, k);

    public static bool IsDrive(ushort id) => id >= Drive && id < Drive + 8;

    public static bool IsCrafter(ushort id) => id >= Crafter && id < Crafter + 8;

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) =>
        (IsDrive(id) || IsCrafter(id)) && !Modern.IsOn(id) ? "Kein Strom" : "";

    // ---------------- Füllstand (steht im Gegenstand, gerechnet wird er am Inhalt) ----------------

    /// <summary>Füllstand als <see cref="ItemStack.Data"/>: Stück in den unteren 13 Bits, Sorten darüber.</summary>
    public static int PackFill(int pieces, int kinds) => pieces | kinds << 13;

    public static int PiecesOf(ItemStack cell) => cell.Data & 0x1FFF;

    public static int KindsOf(ItemStack cell) => cell.Data >> 13 & 0x7F;

    /// <summary>Lämpchen der Zelle: 0 leer, 1 bis zur Hälfte, 2 mehr, 3 voll. Es zählt, was zuerst ausgeht: Stück oder Sorten.</summary>
    public static int LevelOf(ItemStack cell)
    {
        double share = System.Math.Max(PiecesOf(cell) / (double)CellPieces, KindsOf(cell) / (double)CellKinds);
        return share <= 0 ? 0 : share <= 0.5 ? 1 : share < 1 ? 2 : 3;
    }

    public static string Describe(ItemStack cell) => cell.Data == 0 ? "leer"
        : $"{PiecesOf(cell)} von {CellPieces} Stück, {KindsOf(cell)} von {CellKinds} Sorten";

    /// <summary>
    /// In den Inhalt einer Zelle legen; gibt den Rest zurück. Anders als in einer Truhe hat jede Sorte nur ein Feld, und die Stückzahl
    /// gilt für alle zusammen, gleich ob sich die Sorte sonst stapeln lässt.
    /// </summary>
    public static ItemStack Insert(ItemStack[] slots, ItemStack stack)
    {
        if (stack.IsEmpty || stack.Id == ItemIds.StorageCell || Bags.IsFilled(stack)) return stack; // keine Zelle und keine volle Tasche in der Zelle
        int used = 0, at = -1, free = -1;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsEmpty) { if (free < 0) free = i; continue; }
            used += slots[i].Count;
            if (at < 0 && slots[i].SameKind(stack)) at = i;
        }
        int put = System.Math.Min(stack.Count, CellPieces - used);
        if (put <= 0 || at < 0 && free < 0) return stack;
        slots[at < 0 ? free : at] = at < 0 ? stack.WithCount(put)
            : slots[at].WithCount(slots[at].Count + put) with { Data = Farming.MergedData(slots[at], stack.WithCount(put)) };
        return stack.WithCount(stack.Count - put);
    }

    /// <summary>Gleiche Sorten in ein Feld zusammenlegen (nach dem Verderben und Reifen).</summary>
    public static void Tidy(ItemStack[] slots)
    {
        var all = slots.Where(s => !s.IsEmpty).ToArray();
        System.Array.Fill(slots, ItemStack.Empty);
        foreach (var s in all) Insert(slots, s);
    }
}
