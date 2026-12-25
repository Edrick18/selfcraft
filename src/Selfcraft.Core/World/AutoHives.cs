using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Automatikbeute: Richtung (von vorn nach hinten) + 4 × mit Strom + 8 × bewohnt.</summary>
    public const ushort AutoHive = ApiaryFrom + 1, AutoHiveEnd = AutoHive + 16;
}

/// <summary>Was alle vom Honigtank der Automatikbeute sehen.</summary>
/// <param name="Tenths">Honig im Tank in Zehntellitern.</param>
/// <param name="Bucket">0: kein Eimer am Hahn, sonst Liter + 1.</param>
/// <param name="Sort">Sorte im Tank (<see cref="Honey"/>).</param>
/// <param name="Tapped">Sorte im Eimer.</param>
public readonly record struct HoneyTankView(int Tenths, int Bucket, int Sort = 0, int Tapped = 0)
{
    public int Pack() => Tenths & 127 | (Bucket & 15) << 7 | (Sort & 7) << 11 | (Tapped & 7) << 14;

    public static HoneyTankView Unpack(int v) => new(v & 127, v >> 7 & 15, v >> 11 & 7, v >> 14 & 7);
}

/// <summary>
/// Automatikbeute, der automatische Stock der Moderne (Entscheidung des Nutzers vom 24.12.2026). Unsere Ausgestaltung (Claude), Zahlen vorläufig: Acht feste Waben
/// bleiben immer darin; ist eine voll und steht der Wintervorrat, lässt eine Pumpe ihren Honig in den Tank darunter ab, von dort läuft er in Eimer, Fass oder
/// Edelstahltank. Er braucht Strom und gibt kein Wachs. Volk, Waben und Wintervorrat folgen denselben Regeln wie bei den anderen Beuten.
/// </summary>
public static class AutoHives
{
    public static readonly ModernKind Kind = new(BlockIds.AutoHive, "auto_hive", "Automatikbeute")
    {
        Faced = true, HasOn = true, Extra = BlockIds.AutoHiveEnd - BlockIds.AutoHive, Part = ElectricPart.Device, Container = ContainerKind.AutoHive, Hardness = 2,
        Tile = Apiary.TileSteel, Box = _ => (1, 0, 1, 15, 16, 15),
    };

    /// <summary>Plätze: die acht Waben, dahinter der Honig im Tank (ganze Liter, die Sorte steht am Stapel) und der Eimer am Hahn.</summary>
    public const int Combs = Hives.FramesPerMagazine, HoneySlot = Combs, BucketSlot = Combs + 1, Slots = Combs + 2;

    /// <summary>So viele Bienen fasst sie, so viele Liter ihr Tank; so viel Strom braucht sie, solange ein Volk darin lebt.</summary>
    public const int Cap = 30_000, TankLiters = 10;
    public const double Watts = 15;

    /// <summary>So viele Rohre weit sucht der Honig nach einem Tank.</summary>
    public const int MaxPipes = 64;

    public static bool Is(ushort id) => id is >= BlockIds.AutoHive and < BlockIds.AutoHiveEnd;
    public static bool IsInhabited(ushort id) => Is(id) && (Modern.StateOf(id) >> 3 & 1) != 0;

    public static ushort Make(int facing, bool on = false, bool inhabited = false) => (ushort)(BlockIds.AutoHive + (facing & 3) + (on ? 4 : 0) + (inhabited ? 8 : 0));

    /// <summary>Seite, an der hinten das Rohr ansetzt (<see cref="PowerNet.Dirs"/>).</summary>
    public static int PipeDir(ushort id) => PowerNet.FacingDir(Modern.FacingOf(id));

    /// <summary>Die festen Waben einsetzen, wo noch keine hängt.</summary>
    public static void Fit(ItemStack[] slots)
    {
        for (int i = 0; i < Combs; i++) if (slots[i].IsEmpty) slots[i] = Frames.Drawn;
    }

    /// <summary>
    /// So viele volle Waben bleiben unangetastet: genug für ein volles Volk und alle kalten Tage eines Jahres an dieser Stelle, mindestens eine. Eine gibt sie
    /// immer her.
    /// </summary>
    public static int Reserve(double coldDaysInYear) =>
        System.Math.Clamp((int)System.Math.Ceiling(Wintering.Need(Cap, coldDaysInYear) / 100 - 1e-9), 1, Combs - 1);

    /// <summary>
    /// Volle Waben über den Vorrat hinaus ablassen, solange der Tank sie fasst. <paramref name="thousandths"/> ist der angefangene Liter. Gibt zurück, ob etwas
    /// floss.
    /// </summary>
    public static bool Tap(ItemStack[] slots, int reserve, ref int thousandths)
    {
        const int each = (int)(Extracting.LitersPerFrame * 1000);
        bool ran = false;
        while (true)
        {
            int full = 0, last = -1;
            for (int i = 0; i < Combs; i++) if (Frames.IsFull(slots[i])) (full, last) = (full + 1, i);
            var tank = slots[HoneySlot];
            if (full <= reserve || tank.Count * 1000 + thousandths + each > TankLiters * 1000) return ran;
            int sort = Honey.SortOf(slots[last]);
            slots[last] = Frames.Drawn;
            thousandths += each;
            if (thousandths >= 1000)
            {
                slots[HoneySlot] = new ItemStack(ItemIds.HoneyLiquid, tank.Count + thousandths / 1000, 0, tank.IsEmpty ? sort : Honey.Mixed(Honey.SortOf(tank), sort));
                thousandths %= 1000;
            }
            ran = true;
        }
    }

    /// <summary>So viele Liter gibt sie im Monat, wenn das Volk voll ist und es warm bleibt.</summary>
    public static double MonthlyLiters => Colony.Work(Cap, Colony.WarmTemperature, 24 * 9) * Extracting.LitersPerFrame / 100;

    // ---------------- Anzeige ----------------

    public static ItemStack Marker(HoneyTankView view) => new(BlockIds.AutoHive, 1, 0, view.Pack());

    /// <summary>Der Tank aus dem, was der Server zeigt: hinter dem Stock und den Bildern der Waben.</summary>
    public static HoneyTankView TankOf(IReadOnlyList<ItemStack>? shown) =>
        shown is { Count: > 2 } && shown[2].Id == BlockIds.AutoHive ? HoneyTankView.Unpack(shown[2].Extra) : default;

    /// <summary>„3,5 l im Tank · 4 l im Eimer“.</summary>
    public static string TankLine(HoneyTankView v) =>
        $"{v.Tenths / 10}{(v.Tenths % 10 > 0 ? $",{v.Tenths % 10}" : "")} l im Tank{(v.Bucket > 0 ? $" · {v.Bucket - 1} l im Eimer" : "")}";

    // ---------------- Fühler im Steuerkasten ----------------

    /// <summary>
    /// Was das Zählwerk eines Steuerkastens daneben von diesem Gegenstand zählt: beim Honigeimer die Liter in Tank und Eimer, bei der Honigwabe die vollen Waben,
    /// beim Bienenkorb die Bienen in Tausend.
    /// </summary>
    public static int Count(BlockContainer c, ushort item) => item switch
    {
        ItemIds.BucketHoney or ItemIds.HoneyLiquid => c.Slots[HoneySlot].Count + (Barrels.LiquidIn(c.Slots[BucketSlot].Id) != 0 ? Barrels.LitersIn(c.Slots[BucketSlot]) : 0),
        ItemIds.Honeycomb => c.Slots.Count(Frames.IsFull),
        BlockIds.Skep or BlockIds.SkepBees => (int)(c.Progress / 1000),
        _ => 0,
    };

    /// <summary>Worin <see cref="Count"/> zählt; null, wenn die Beute davon nichts hat.</summary>
    public static string? Unit(ushort item) => item switch
    {
        ItemIds.BucketHoney or ItemIds.HoneyLiquid => "l Honig",
        ItemIds.Honeycomb => "volle Waben",
        BlockIds.Skep or BlockIds.SkepBees => "Tausend Bienen",
        _ => null,
    };
}
