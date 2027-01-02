using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Furnish (docs/BEREICHE.md: Blöcke 42000–43999, Gegenstände 25300–25599, Rezepte 41000–41999) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren. Die Blöcke liegen über 32768 und zählen deshalb nicht auf der Karte und im Fernland.
/// </summary>
public static class FurnishIds
{
    public const ushort First = 42000, End = 44000, FirstItem = 25300, EndItem = 25450;
    public const int FirstRecipe = 41000, Recipes = 1000;

    // ---------------- Blöcke ----------------

    /// <summary>Stirnrad: + Richtung, in der seine Welle sitzt (<see cref="PowerNet.Dirs"/>).</summary>
    public const ushort SpurGear = First;

    /// <summary>Großer Futtertrog: + Richtung, die rechte Hälfte +4. Die linke trägt das Futter.</summary>
    public const ushort LargeTrough = First + 10;

    /// <summary>Beschriftete Truhe: + Richtung.</summary>
    public const ushort LabelChest = First + 20;

    /// <summary>Gold- und Eulentruhe: Art × 8, gealtert +4, + Richtung.</summary>
    public const ushort Treasure = First + 30;
    public const int TreasureKinds = 2;

    /// <summary>Schneiderpuppe: Teil × 4 + Richtung (<see cref="DummyPart"/>).</summary>
    public const ushort Dummy = First + 50;

    /// <summary>Gomoku-Brett: + Richtung.</summary>
    public const ushort Gomoku = First + 70;

    /// <summary>Metalltafel: Metall × 4 + Richtung (<see cref="PlaqueMetals"/>).</summary>
    public const ushort Plaque = First + 80;

    /// <summary>Eisentür mit Fenster: 16 Zustände wie jede Tür.</summary>
    public const ushort WindowDoor = First + 140;

    /// <summary>Messing-Fackelhalter: 12 Zustände wie jeder Fackelhalter (<see cref="TorchHolders"/>).</summary>
    public const ushort BrassHolder = First + 160;

    /// <summary>Schrotthaufen: winzig, klein, mittel, groß, dann groß an der Wand (+ Richtung).</summary>
    public const ushort Scrap = First + 200;
    public const int ScrapKinds = 5, ScrapStates = 8;

    /// <summary>Gemälde und Wandteppiche (<see cref="Hangings"/>).</summary>
    public const ushort Hanging = First + 300;

    // ---------------- Gegenstände ----------------

    /// <summary>Gomoku-Figuren: Kupfer, Blei, Gold.</summary>
    public const ushort Stone0 = FirstItem;
    public const int Stones = 3;

    public const ushort MetalParts = FirstItem + 10, MetalScrap = FirstItem + 11;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;

    public static bool IsLargeTrough(ushort id) => id is >= LargeTrough and < LargeTrough + 8;

    public static bool IsTroughRight(ushort id) => id is >= LargeTrough + 4 and < LargeTrough + 8;

    public static bool IsLabelChest(ushort id) => id is >= LabelChest and < LabelChest + 4;

    public static bool IsTreasure(ushort id) => id is >= Treasure and < Treasure + TreasureKinds * 8;

    /// <summary>0 die Goldtruhe, 1 die Eulentruhe.</summary>
    public static int TreasureKind(ushort id) => (id - Treasure) / 8;

    public static bool IsAged(ushort id) => IsTreasure(id) && ((id - Treasure) & 4) != 0;

    public static ushort TreasureId(int kind, bool aged, int facing = 0) => (ushort)(Treasure + kind * 8 + (aged ? 4 : 0) + (facing & 3));

    public static bool IsDummy(ushort id) => id is >= Dummy and < Dummy + 5 * 4;

    public static DummyPart PartOf(ushort id) => (DummyPart)((id - Dummy) / 4);

    public static ushort DummyId(DummyPart part, int facing = 0) => (ushort)(Dummy + (int)part * 4 + (facing & 3));

    public static bool IsDummyTop(ushort id) => IsDummy(id) && PartOf(id) == DummyPart.WholeTop;

    public static bool IsGomoku(ushort id) => id is >= Gomoku and < Gomoku + 4;

    public static bool IsPlaque(ushort id) => id >= Plaque && id < Plaque + PlaqueMetals.Length * 4;

    /// <summary>In der Reihenfolge der Kennungen (neue nur hinten): die dreizehn Metalle der Vorlage.</summary>
    public static readonly Metal[] PlaqueMetals = [Metal.Copper, Metal.Bronze, Metal.BismuthBronze, Metal.BlackBronze, Metal.Brass, Metal.Iron, Metal.MeteoricIron, Metal.Steel,
        Metal.Lead, Metal.Bismuth, Metal.Molybdochalkos, Metal.Silver, Metal.Gold];

    public static int PlaqueIndex(ushort id) => (id - Plaque) / 4;

    public static ushort PlaqueId(int metal, int facing = 0) => (ushort)(Plaque + metal * 4 + (facing & 3));

    public static bool IsWindowDoor(ushort id) => id is >= WindowDoor and < WindowDoor + 16;

    public static bool IsBrassHolder(ushort id) => id is >= BrassHolder and < BrassHolder + 12;

    public static bool IsScrap(ushort id) => id is >= Scrap and < Scrap + ScrapStates;

    /// <summary>0 winzig, 1 klein, 2 mittel, 3 groß, 4 groß an der Wand.</summary>
    public static int ScrapKind(ushort id) => System.Math.Min(id - Scrap, 4);

    public static bool IsStone(ushort item) => item is >= Stone0 and < Stone0 + Stones;

    /// <summary>Kann man auf diesen Block schreiben (Schild, beschriftete Truhe, Metalltafel)?</summary>
    public static bool IsWritten(ushort id) => IsLabelChest(id) || IsPlaque(id);

    // ---------------- Richtungen ----------------

    /// <summary>Erste Kennung der Vierergruppe (Richtungen); 0, wenn der Block keine vier Richtungen hat.</summary>
    public static ushort FacingBase(ushort id) => Faced(id) ? (ushort)(id - Facing(id)) : (ushort)0;

    private static bool Faced(ushort id) => IsLargeTrough(id) || IsLabelChest(id) || IsTreasure(id) || IsDummy(id) || IsGomoku(id) || IsPlaque(id)
        || id is >= Scrap + 4 and < Scrap + ScrapStates || Hangings.Is(id);

    /// <summary>Richtung, in die der Betrachter schaut, wenn er davorsteht (bei Wandstücken: wo die Wand ist).</summary>
    public static int Facing(ushort id) =>
        IsLargeTrough(id) ? (id - LargeTrough) & 3 : IsLabelChest(id) ? (id - LabelChest) & 3 : IsTreasure(id) ? (id - Treasure) & 3 : IsDummy(id) ? (id - Dummy) & 3
        : IsGomoku(id) ? (id - Gomoku) & 3 : IsPlaque(id) ? (id - Plaque) & 3 : id is >= Scrap + 4 and < Scrap + ScrapStates ? id - Scrap - 4
        : Hangings.Is(id) ? Hangings.FacingOf(id) : 0;

    /// <summary>Hängt oder lehnt an einer Wand: Tafeln, der große Haufen an der Wand, Gemälde und Teppiche.</summary>
    public static bool OnWall(ushort id) => IsPlaque(id) || id is >= Scrap + 4 and < Scrap + ScrapStates || Hangings.Is(id);

    /// <summary>Sucht sich beim Setzen selbst Platz und Richtung (GameServer.Furnish.cs).</summary>
    public static bool PlacesItself(ushort id) => PowerNet.IsSpur(id) || IsLargeTrough(id) || IsDummy(id) || IsPlaque(id) || IsScrap(id) || Hangings.Is(id);

    /// <summary>Steht in der Hand über der Faust, die Vorderseite zum Auge; Tür, Fackelhalter, Stirnrad und Schrott hält man wie ihresgleichen.</summary>
    public static bool IsHeldHigh(ushort id) => IsLargeTrough(id) || IsLabelChest(id) || IsTreasure(id) || IsDummy(id) || IsGomoku(id) || IsPlaque(id) || Hangings.Is(id);

    /// <summary>Wo die andere Hälfte des großen Trogs steht: rechts daneben, wenn man davorsteht, von der rechten aus links.</summary>
    public static BlockPos TroughOther(BlockPos pos, ushort id)
    {
        var (x, z) = Facings.Dir(Facing(id) + (IsTroughRight(id) ? 3 : 1));
        return pos.Offset(x, 0, z);
    }

    public static bool IsTroughPair(ushort id, ushort other) =>
        IsLargeTrough(id) && IsLargeTrough(other) && IsTroughRight(id) != IsTroughRight(other) && Facing(id) == Facing(other);

    public static ushort TroughId(int facing, bool right) => (ushort)(LargeTrough + (right ? 4 : 0) + (facing & 3));

    // ---------------- Gegenstand und Behälter ----------------

    /// <summary>Der Gegenstand zu einem Block; 0, wenn es keiner von hier ist.</summary>
    public static ushort ItemOf(ushort id) =>
        PowerNet.IsSpur(id) ? SpurGear : IsLargeTrough(id) ? LargeTrough : IsLabelChest(id) ? LabelChest : IsTreasure(id) ? TreasureId(TreasureKind(id), IsAged(id))
        : IsDummy(id) ? DummyId(PartOf(id) == DummyPart.WholeTop ? DummyPart.Whole : PartOf(id)) : IsGomoku(id) ? Gomoku : IsPlaque(id) ? PlaqueId(PlaqueIndex(id))
        : IsWindowDoor(id) ? WindowDoor : IsBrassHolder(id) ? BrassHolder : IsScrap(id) ? (ushort)(Scrap + System.Math.Min(ScrapKind(id), 3))
        : Hangings.Is(id) ? Hangings.ItemOf(id) : (ushort)0;

    public static ContainerKind KindOf(ushort id) =>
        IsLargeTrough(id) ? ContainerKind.LargeTrough : IsLabelChest(id) ? ContainerKind.Chest : IsTreasure(id) ? ContainerKind.TreasureChest
        : IsDummy(id) && !IsDummyTop(id) ? ContainerKind.Dummy : IsGomoku(id) ? ContainerKind.Gomoku
        : IsPlaque(id) ? ContainerKind.Sign : ContainerKind.None;
}

/// <summary>Teile der Schneiderpuppe: Büste, Rumpf, Beine und die ganze Puppe (zwei Blöcke hoch).</summary>
public enum DummyPart : byte { Head, Torso, Legs, Whole, WholeTop }
