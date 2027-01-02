using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Geräte von Töpferei und Glasbläserei. Die Reihenfolge ist die von <see cref="KilnIds.Kinds"/>.</summary>
public enum KilnPart : byte { BronzeWheel, IronWheel, BeltWheel, MotorWheel, GlassFurnace, GlassFurnaceLit, Marver, Lehr, LehrLit }

/// <summary>Ein Gerät mit seinen Kennungen ab <see cref="First"/>: je Feld (von unten nach oben) vier Richtungen. Die erste ist der Gegenstand.</summary>
/// <param name="Demand">Kraft, die es an der Welle braucht; 0: ohne Welle.</param>
public sealed record KilnKind(KilnPart Part, string Key, string Name, int High = 1, int Demand = 0)
{
    public ushort First { get; init; }
}

/// <summary>Was eine Kennung sagt: Gerät, Reihe des Felds, Richtung (0 bis 3, dorthin zeigt die Rückseite).</summary>
public readonly record struct KilnSpot(KilnKind Kind, int Row, int Facing);

/// <summary>Was es nur von der Töpferscheibe gibt. Steckt in Kennungen: nur hinten anfügen.</summary>
public enum WareForm : byte { BellyVase, SlimVase, SmallAmphora, WineJug, Plate }

/// <summary>Was die Glasmacherpfeife hergibt. Steckt im Gegenstand auf der Pfeife: nur hinten anfügen.</summary>
public enum BlownForm : byte { Bottle, Tumbler, Jug, Vase, Chimney, Ball, Jar }

/// <summary>
/// Kennungen des Pakets Kiln (docs/BEREICHE.md: Blöcke 54500–54999, Gegenstände 25700–25899, Rezepte 55700–55899, Probe 12100–12149) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren, neue Stücke nur in freie Stellen.
/// </summary>
public static class KilnIds
{
    public const ushort First = 54500, End = 55000, FirstItem = 25700, EndItem = 25900;
    public const int FirstRecipe = 55700, Recipes = 200, FirstProbe = 12100;

    // ---------------- Geräte ----------------

    public static readonly KilnKind[] Kinds = Number(
    [
        new(KilnPart.BronzeWheel, "bronze_potters_wheel", "Bronzene Töpferscheibe"),
        new(KilnPart.IronWheel, "iron_potters_wheel", "Eiserne Töpferscheibe"),
        new(KilnPart.BeltWheel, "belt_potters_wheel", "Töpferscheibe mit Riemen", Demand: 2),
        new(KilnPart.MotorWheel, "motor_potters_wheel", "Töpferscheibe mit Motor"),
        new(KilnPart.GlassFurnace, "glass_furnace", "Glasmacherofen", 2),
        new(KilnPart.GlassFurnaceLit, "glass_furnace_lit", "Glasmacherofen", 2),
        new(KilnPart.Marver, "marver", "Marmorplatte"),
        new(KilnPart.Lehr, "annealing_oven", "Kühlofen"),
        new(KilnPart.LehrLit, "annealing_oven_lit", "Kühlofen"),
    ]);

    private static KilnKind[] Number(KilnKind[] all)
    {
        int at = First;
        for (int i = 0; i < all.Length; i++)
        {
            if ((int)all[i].Part != i) throw new InvalidOperationException($"{all[i].Part} steht an Stelle {i}");
            all[i] = all[i] with { First = (ushort)at };
            at += all[i].High * 4;
        }
        if (at > MoldFirst) throw new InvalidOperationException($"Geräte des Pakets Kiln reichen bis {at}, Platz ist bis {MoldFirst}");
        return all;
    }

    private static readonly int EndKinds = Kinds[^1].First + Kinds[^1].High * 4;

    private static readonly byte[] Table = [.. Kinds.SelectMany((k, i) => Enumerable.Repeat((byte)i, k.High * 4))];

    /// <summary>Ein Gerät (jedes seiner Felder), keine Form und kein Gefäß.</summary>
    public static bool IsWorks(ushort id) => id >= First && id < EndKinds;

    public static KilnSpot Of(ushort id)
    {
        var k = Kinds[Table[id - First]];
        int n = id - k.First;
        return new(k, n / 4, n & 3);
    }

    public static ushort Make(KilnPart part, int row, int facing) => (ushort)(Kinds[(int)part].First + row * 4 + (facing & 3));

    public static ushort Item(KilnPart part) => Kinds[(int)part].First;

    public static bool IsPart(ushort id, KilnPart part) => IsWorks(id) && Table[id - First] == (int)part;

    public static bool IsWheel(ushort id) => id >= First && id < Kinds[(int)KilnPart.GlassFurnace].First;

    public static bool IsFurnace(ushort id) => IsPart(id, KilnPart.GlassFurnace) || IsPart(id, KilnPart.GlassFurnaceLit);

    public static bool IsLehr(ushort id) => IsPart(id, KilnPart.Lehr) || IsPart(id, KilnPart.LehrLit);

    public static bool IsMarver(ushort id) => IsPart(id, KilnPart.Marver);

    /// <summary>Was Feuer hat, brennend oder kalt.</summary>
    public static bool Burns(ushort id) => IsFurnace(id) || IsLehr(id);

    public static bool IsLit(ushort id) => IsPart(id, KilnPart.GlassFurnaceLit) || IsPart(id, KilnPart.LehrLit);

    public static ushort Lit(ushort id, bool lit)
    {
        if (!Burns(id)) return id;
        var s = Of(id);
        return Make(IsFurnace(id) ? lit ? KilnPart.GlassFurnaceLit : KilnPart.GlassFurnace : lit ? KilnPart.LehrLit : KilnPart.Lehr, s.Row, s.Facing);
    }

    /// <summary>Die obere Hälfte des Glasmacherofens.</summary>
    public static bool IsTop(ushort id) => IsFurnace(id) && Of(id).Row == 1;

    public static bool IsMain(ushort id) => IsWorks(id) && Of(id).Row == 0;

    public static BlockPos Main(BlockPos pos, ushort id) => IsTop(id) ? pos.Offset(0, -1, 0) : pos;

    // ---------------- Blasformen ----------------

    /// <summary>In diese Stücke gibt es eine Form, zuerst alle aus Holz, dann dieselben aus Eisen.</summary>
    public static readonly BlownForm[] Molded = [BlownForm.Bottle, BlownForm.Jar, BlownForm.Tumbler, BlownForm.Chimney, BlownForm.Jug];

    public const ushort MoldFirst = First + 60, MoldEnd = MoldFirst + 10;

    public static bool IsMold(ushort id) => id is >= MoldFirst and < MoldEnd;

    public static bool IsIronMold(ushort id) => id is >= MoldFirst + 5 and < MoldEnd;

    public static BlownForm MoldForm(ushort id) => Molded[(id - MoldFirst) % Molded.Length];

    public static ushort Mold(BlownForm form, bool iron) => (ushort)(MoldFirst + Array.IndexOf(Molded, form) + (iron ? Molded.Length : 0));

    // ---------------- Töpferware von der Scheibe ----------------

    public const ushort WareFirst = First + 100;
    public const int WareForms = 5;
    public const ushort WareEnd = WareFirst + WareForms * Clays.Hues;

    /// <summary>Gebrannt ein Block je Form und Tonfarbe; <see cref="Clays"/> fragt hier nach.</summary>
    public static bool IsWare(ushort id) => id is >= WareFirst and < WareEnd;

    public static ushort Ware(WareForm form, int hue = 0) => (ushort)(WareFirst + (int)form * Clays.Hues + hue);

    public static WareForm WareOf(ushort id) => (WareForm)((id - WareFirst) / Clays.Hues);

    public static int WareHue(ushort id) => (id - WareFirst) % Clays.Hues;

    /// <summary>Ungebrannt ein Gegenstand je Form; die Farbe steht wie bei allem Rohen in <see cref="ItemStack.Hue"/>.</summary>
    public const ushort RawWareFirst = FirstItem + 20, RawWareEnd = RawWareFirst + WareForms;

    public static bool IsRawWare(ushort id) => id is >= RawWareFirst and < RawWareEnd;

    public static ushort RawWare(WareForm form) => (ushort)(RawWareFirst + (int)form);

    /// <summary>Was im Feuer daraus wird, 0: nichts von hier.</summary>
    public static ushort Fired(ushort raw) => IsRawWare(raw) ? Ware((WareForm)(raw - RawWareFirst)) : (ushort)0;

    // ---------------- Glas ----------------

    /// <summary>Farben des Glases: 0 klar, dann die zehn Farben von <see cref="Dyes"/>.</summary>
    public const int Colors = 11;

    public const ushort VaseFirst = First + 160, VaseEnd = VaseFirst + Colors;

    /// <summary>Glasvase, als einziges geblasenes Stück ein Block: Darin stehen Blumen.</summary>
    public static bool IsGlassVase(ushort id) => id is >= VaseFirst and < VaseEnd;

    /// <summary>Steht eine Blume darin? Alle hohen Gefäße aus Ton und Glas; Teller und Weinkrug nicht.</summary>
    public static bool HoldsFlowers(ushort id) => IsGlassVase(id) || IsWare(id) && WareOf(id) is WareForm.BellyVase or WareForm.SlimVase;

    public const ushort Pipe = FirstItem, LoadedPipe = FirstItem + 1, Cullet = FirstItem + 2, Bottle = FirstItem + 3, Tumbler = FirstItem + 4, Jug = FirstItem + 5,
        Chimney = FirstItem + 6, Ball = FirstItem + 7;

    /// <summary>Das Einmachglas des Pakets Preserves. Es gelingt nur aus klarem Glas: Man muss sehen, was darin ist.</summary>
    public const ushort Jar = PreserveIds.Jar;

    public static bool IsPipe(ushort id) => id is Pipe or LoadedPipe;

    /// <summary>Fertige Stücke, die lose sind (die Vase ist ein Block).</summary>
    public static bool IsPiece(ushort id) => id is >= Bottle and <= Ball or Jar;

    /// <summary>Trägt seine Glasfarbe in <see cref="ItemStack.Hue"/>.</summary>
    public static bool IsTinted(ushort id) => id is LoadedPipe or Cullet || IsPiece(id) && id != Jar;

    public static ItemStack Piece(BlownForm form, int color) => form switch
    {
        BlownForm.Vase => new ItemStack((ushort)(VaseFirst + color), 1),
        BlownForm.Bottle => new ItemStack(Bottle, 1) { Hue = (byte)color },
        BlownForm.Tumbler => new ItemStack(Tumbler, 1) { Hue = (byte)color },
        BlownForm.Jug => new ItemStack(Jug, 1) { Hue = (byte)color },
        BlownForm.Chimney => new ItemStack(Chimney, 1) { Hue = (byte)color },
        BlownForm.Ball => new ItemStack(Ball, 1) { Hue = (byte)color },
        _ => new ItemStack(Jar, 1),
    };

    /// <summary>Form eines geblasenen Stücks, auch der Vase; null für alles andere.</summary>
    public static BlownForm? FormOf(ushort id) => id switch
    {
        _ when IsGlassVase(id) => BlownForm.Vase,
        Bottle => BlownForm.Bottle, Tumbler => BlownForm.Tumbler, Jug => BlownForm.Jug, Chimney => BlownForm.Chimney, Ball => BlownForm.Ball, Jar => BlownForm.Jar,
        _ => null,
    };

    public static int ColorOf(ItemStack s) => IsGlassVase(s.Id) ? s.Id - VaseFirst : IsTinted(s.Id) && s.Hue < Colors ? s.Hue : 0;

    // ---------------- Fragen, die an vielen Stellen gestellt werden ----------------

    public static bool Is(ushort id) => IsWorks(id) || IsMold(id) || IsWare(id) || IsGlassVase(id);

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    /// <summary>Der Gegenstand zu einem Block: Richtung, obere Hälfte und Feuer gibt es nur in der Welt.</summary>
    public static ushort ItemOf(ushort id) => !IsWorks(id) ? id : Item(Of(id).Kind.Part switch { KilnPart.GlassFurnaceLit => KilnPart.GlassFurnace, KilnPart.LehrLit => KilnPart.Lehr, var p => p });

    /// <summary>Für <see cref="Facings.Base"/>: dasselbe Feld in Richtung 0; 0, wenn es keines von hier ist.</summary>
    public static ushort FacingBase(ushort id) => IsWorks(id) ? (ushort)(First + (id - First) / 4 * 4) : (ushort)0;

    /// <summary>Behälterarten: Töpferscheibe 248, Glasmacherofen 249, Kühlofen 215, Marmorplatte 216; Vasen nehmen die des Blumentopfs.</summary>
    public const ContainerKind WheelKind = (ContainerKind)248, FurnaceKind = (ContainerKind)249, LehrKind = (ContainerKind)215, MarverKind = (ContainerKind)216;

    public static ContainerKind KindOf(ushort id) => IsWheel(id) ? WheelKind : IsFurnace(id) ? FurnaceKind : IsLehr(id) ? LehrKind : IsMarver(id) ? MarverKind
        : HoldsFlowers(id) ? ContainerKind.FlowerPot : ContainerKind.None;

    public static bool IsKind(ContainerKind kind) => kind is WheelKind or FurnaceKind or LehrKind or MarverKind;

    public static int SlotsOf(ContainerKind kind) => kind switch { WheelKind => PotteryWheel.Slots, FurnaceKind => Glassworks.FurnaceSlots, LehrKind => Glassworks.LehrSlots, _ => 1 };

    // ---------------- Kraft ----------------

    public static bool HasShaft(ushort id) => IsPart(id, KilnPart.BeltWheel);

    /// <summary>Anschluss (<see cref="PowerNet.PortMask"/>): links, von vorn gesehen; dort sitzt die Riemenscheibe.</summary>
    public static int Ports(ushort id) => HasShaft(id) ? 1 << PowerNet.FacingDir(Of(id).Facing + 3 & 3) : 0;

    public static int Demand(ushort id) => HasShaft(id) ? Of(id).Kind.Demand : 0;

    /// <summary>Hängt am Strom.</summary>
    public static bool IsPowered(ushort id) => IsPart(id, KilnPart.MotorWheel);
}
