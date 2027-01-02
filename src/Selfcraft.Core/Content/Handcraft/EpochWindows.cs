using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Arten der Fenster aus <see cref="EpochWindows"/>, vom ältesten zum jüngsten.</summary>
public enum WindowKind : byte { Linen, Parchment, Horn, Bullseye, Box, Insulated, Roof, Flat }

/// <summary>Wodurch ein Raum Wärme verliert, für die Raumauskunft (<see cref="EpochWindows.LossName"/>). Die Nummern gehen übers Netz.</summary>
public enum HeatLoss : byte { None, Walls, Roof, Floor, Window, OpenWindow, Door, OpenDoor, RoofHole, Vent, Fence, Shutter }

/// <summary>
/// Fenster je Epoche und die Regel, wie gut eine Öffnung hält: Jede Scheibe hat einen Wärmeverlust (<see cref="Heat"/>) und eine Undichtheit
/// (<see cref="Leak"/>), beide als Gewicht je Blockfläche wie in <see cref="Thermal"/>. Das Glas von früher zählt weiter wie eine einfache Wand und ist
/// die Mitte. Durch Ritzen zieht es mit dem Wind (<see cref="Draft"/>), und etwas Rauch geht mit hinaus. Alle Zahlen vorläufig (Claude).
///
/// <para>Kennungen: Richtung (0–3: wohin die Außenseite zeigt) + 4 × Stellung; das Butzenfenster hat nur seine Achse. Gegenstand ist immer der erste.</para>
/// </summary>
public static class EpochWindows
{
    // ---------------- Kennungen (63280–63475, bis 63503 frei) ----------------

    public const ushort First = 63280, End = 63476;
    public const ushort Linen = First, Parchment = First + 8, Horn = First + 16, Bullseye = First + 24, Box = First + 48, Insulated = First + 144, Roof = First + 180, Flat = First + 188;

    /// <summary>Hölzer von Butzen- und Kastenfenster (<see cref="HomeIds"/>, ohne die alten Bretter); Farben des Isolierglasfensters.</summary>
    public const int Woods = 12, Colours = 3;

    private const int BoxStates = 8, InsulatedStates = 12;

    public static readonly (string Key, string Name)[] ColourNames = [("white", "weiß"), ("anthracite", "anthrazit"), ("wood", "Holzton")];

    public static bool Is(ushort id) => id is >= First and < End;

    public static WindowKind KindOf(ushort id) => id switch
    {
        < Parchment => WindowKind.Linen,
        < Horn => WindowKind.Parchment,
        < Bullseye => WindowKind.Horn,
        < Box => WindowKind.Bullseye,
        < Insulated => WindowKind.Box,
        < Roof => WindowKind.Insulated,
        < Flat => WindowKind.Roof,
        _ => WindowKind.Flat,
    };

    private static ushort StartOf(WindowKind kind) => kind switch
    {
        WindowKind.Linen => Linen, WindowKind.Parchment => Parchment, WindowKind.Horn => Horn, WindowKind.Bullseye => Bullseye,
        WindowKind.Box => Box, WindowKind.Insulated => Insulated, WindowKind.Roof => Roof, _ => Flat,
    };

    /// <summary>So viele Kennungen hat ein Stück: Richtungen mal Stellungen.</summary>
    public static int StatesOf(WindowKind kind) => kind switch { WindowKind.Bullseye => 2, WindowKind.Insulated => InsulatedStates, _ => BoxStates };

    private static int State(ushort id) => (id - StartOf(KindOf(id))) % StatesOf(KindOf(id));

    /// <summary>Der Gegenstand dazu: zu und nach Norden.</summary>
    public static ushort ItemOf(ushort id) => (ushort)(id - State(id));

    /// <summary>Holz (Butzen- und Kastenfenster) oder Farbe (Isolierglas), sonst 0.</summary>
    public static int SortOf(ushort id) => (id - StartOf(KindOf(id))) / StatesOf(KindOf(id));

    public static ushort Make(WindowKind kind, int sort = 0, int facing = 0, int position = 0) => (ushort)(StartOf(kind) + sort * StatesOf(kind) + position * 4 + facing);

    /// <summary>Alle Stücke als Gegenstand.</summary>
    public static IEnumerable<ushort> Items => Enumerable.Range(First, End - First).Select(i => (ushort)i).Where(i => ItemOf(i) == i);

    // ---------------- Fragen ----------------

    /// <summary>Leinen, Pergament oder Horn: lässt Licht durch, aber keinen Blick, und ist kein Glas.</summary>
    public static bool IsMembrane(ushort id) => id is >= Linen and < Bullseye;

    public static bool IsRoof(ushort id) => id is >= Roof and < Flat;
    public static bool IsFlat(ushort id) => id is >= Flat and < End;
    public static bool IsBullseye(ushort id) => id is >= Bullseye and < Box;
    public static bool IsBox(ushort id) => id is >= Box and < Insulated;
    public static bool IsInsulated(ushort id) => id is >= Insulated and < Roof;

    /// <summary>Lässt es sich öffnen? Alle außer dem Butzenfenster.</summary>
    public static bool Opens(ushort id) => Is(id) && !IsBullseye(id);

    /// <summary>Stellung: 0 zu, 1 offen; beim Isolierglas 1 gekippt und 2 offen.</summary>
    public static int Position(ushort id) => Opens(id) ? State(id) / 4 : 0;

    /// <summary>Offen oder gekippt: Es zieht, und der Rauch geht hinaus.</summary>
    public static bool IsOpen(ushort id) => Position(id) > 0;

    public static bool IsTilted(ushort id) => IsInsulated(id) && Position(id) == 1;

    /// <summary>Wohin die Außenseite zeigt (0 Norden, 1 Osten …); Dachfenster: wohin es ansteigt; Oberlicht: wo seine Angeln sitzen. Butzenfenster: seine Achse.</summary>
    public static int Facing(ushort id) => State(id) & 3;

    /// <summary>In welcher Ebene es steht: 0 längs X, 1 längs Z, −1 im Dach.</summary>
    public static int AxisOf(ushort id) => id >= Roof ? -1 : Facing(id) & 1;

    /// <summary>Die Stellung nach einem Klick.</summary>
    public static ushort Next(ushort id) => (ushort)(ItemOf(id) + Facing(id) + 4 * ((Position(id) + 1) % (StatesOf(KindOf(id)) / 4)));

    /// <summary>Gehören beide zur selben Fensterfläche (gleiches Stück, gleiche Richtung), gleich in welcher Stellung?</summary>
    public static bool Joins(ushort id, ushort other) => Is(other) && ItemOf(other) == ItemOf(id) && Facing(other) == Facing(id);

    // ---------------- Die Regel ----------------

    /// <summary>So viel lässt ein geschlossener Fensterladen vor einem offenen Loch durch: zusammen etwa wie eine geschlossene Tür.</summary>
    public const double ShutterHeat = 5, ShutterLeak = 9;

    /// <summary>Offen wie ein Flügelfenster, gekippt etwa ein Drittel davon.</summary>
    public const double TiltedWeight = 45;

    /// <summary>So viele Blöcke Rauch je Sekunde und Undichtheit ziehen durch die Ritzen: durch ein Leinenfenster so viel wie aus jedem Raum ohnehin.</summary>
    public const double LeakSmoke = 0.01;

    /// <summary>Zählt für die Regel als Scheibe: ein geschlossenes Fenster oder Glas in irgendeiner Form.</summary>
    public static bool IsSheet(ushort id) => Is(id) ? !IsOpen(id) : Glazing.IsGlass(id);

    /// <summary>Wärmeverlust der geschlossenen Scheibe je Blockfläche in der Wand. Glas von früher hält wie eine einfache Wand.</summary>
    public static double Heat(ushort id) => !Is(id) ? Thermal.Wall : KindOf(id) switch
    {
        WindowKind.Linen => 4, WindowKind.Parchment => 3.5, WindowKind.Horn => 2.5, WindowKind.Bullseye => 1.5,
        WindowKind.Box => 0.6, WindowKind.Insulated => 0.35, _ => 0.7,
    };

    /// <summary>Undichtheit der geschlossenen Scheibe: so viel kommt bei mittlerem Wind dazu.</summary>
    public static double Leak(ushort id) => !Is(id) ? 0 : KindOf(id) switch
    {
        WindowKind.Linen => 4, WindowKind.Parchment => 3, WindowKind.Horn => 1.5, WindowKind.Bullseye => 0.5, _ => 0,
    };

    /// <summary>Gewicht eines offenen Fensters, einer Klappe oder Tür.</summary>
    public static double OpenWeight(ushort id) => Glazing.IsOpenVent(id) ? Thermal.Vent : IsTilted(id) ? TiltedWeight : Is(id) || Glazing.IsCasement(id) ? Thermal.OpenWindow : Thermal.OpenDoor;

    /// <summary>Zwei Lagen hintereinander: Jede hält für sich. Zwei einfache Wände geben so <see cref="Thermal.DoubleWall"/>.</summary>
    public static double Behind(double a, double b) => 1 / (1 / a + 1 / b);

    /// <summary>Wie viel mehr oder weniger es bei dieser Windkraft (0 bis 1) durch Ritzen zieht, 1 bei mittlerem Wind.</summary>
    public static double Draft(double wind) => System.Math.Clamp(wind / Winds.MeanForce, 0.2, 2.5);

    // ---------------- Läden und Vorhänge ----------------

    /// <summary>Richtung (<see cref="Facings"/>) in die Zählung von <see cref="PowerNet.Dirs"/>.</summary>
    private static readonly int[] Toward = [5, 0, 4, 1];

    /// <summary>Hängt hier ein Fensterladen vor der Seite <paramref name="dir"/> dieser Stelle? 0 nein, 1 offen, 2 zu.</summary>
    private static int ShutterAt(ushort id, int dir) => HomeIds.IsShutter(id) && Toward[HomeIds.Facing(id)] == dir ? HomeIds.IsShutterOpen(id) ? 1 : 2 : 0;

    /// <summary>
    /// Trennt ein Fensterladen zwei Stellen, in denen sonst nichts steht: <paramref name="own"/> und seinen Nachbarn nach <paramref name="dir"/>? 0 nein, 1 ein
    /// offener, 2 ein geschlossener. Ein geschlossener Laden macht so auch ein Loch ohne Scheibe zu.
    /// </summary>
    public static int ShutterBetween(ushort own, ushort next, int dir) => dir is 2 or 3 ? 0 : System.Math.Max(ShutterAt(own, dir), ShutterAt(next, dir ^ 1));

    /// <summary>Steht das Fenster an der Stelle <paramref name="p"/> offen, aber der Laden dahinter (von innen nach <paramref name="dir"/> gesehen) ist zu?</summary>
    public static bool Shuttered(IBlockAccess world, BlockPos p, ushort id, int dir)
    {
        if (!Glazing.IsOpen(id)) return false;
        var n = PowerNet.Step(p, dir);
        return ShutterAt(world.GetBlock(n.X, n.Y, n.Z), dir ^ 1) == 2;
    }

    /// <summary>Was vor der Seite <paramref name="dir"/> hängt und wie viel Wärme und Zug es durch eine Scheibe dahinter noch lässt.</summary>
    public static (double Heat, double Leak, string Name) CoverAt(ushort id, int dir)
    {
        if (ShutterAt(id, dir) == 2) return (0.6, 0.5, "Laden");
        if (HomeIds.IsCurtain(id) && !HomeIds.IsDrawn(id) && Toward[HomeIds.Facing(id)] == dir) return (0.8, 0.8, "Vorhang");
        if (GardenIds.IsBlind(id) && GardenIds.BlindStateOf(id) == BlindState.Shut && Toward[GardenIds.Facing(id)] == dir) return (0.85, 0.9, "Jalousie");
        return (1, 1, "");
    }

    /// <summary>Etwas, das vor einem Fenster hängen kann.</summary>
    public static bool IsCover(ushort id) => HomeIds.IsShutter(id) || HomeIds.IsCurtain(id) || GardenIds.IsBlind(id);

    // ---------------- Auskunft ----------------

    public static string HeatWord(double heat) => heat < 0.5 ? "sehr gut" : heat < 0.9 ? "gut" : heat < 1.3 ? "ordentlich" : heat < 2.2 ? "mäßig" : "schlecht";

    public static string LeakWord(double leak) => leak <= 0 ? "dicht" : leak <= 1 ? "fast dicht" : leak <= 3 ? "zieht etwas" : "zieht";

    public static string LossName(HeatLoss loss) => loss switch
    {
        HeatLoss.Walls => "Wände", HeatLoss.Roof => "Dach", HeatLoss.Floor => "Boden", HeatLoss.Window => "Fenster", HeatLoss.OpenWindow => "offenes Fenster",
        HeatLoss.Door => "Tür", HeatLoss.OpenDoor => "offene Tür", HeatLoss.RoofHole => "Loch im Dach", HeatLoss.Vent => "Lüftungsklappe", HeatLoss.Fence => "Zaun",
        HeatLoss.Shutter => "Fensterladen", _ => "",
    };

    /// <summary>Zeile beim Anschauen, für jede Art Fenster: Stellung, wie gut es Wärme hält und ob es zieht, mit dem, was davor hängt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id)
    {
        bool away = Glazing.IsOpen(id) && Glazing.AxisOf(id) is >= 0 and var plane && (plane == 0 ? (int[])[4, 5] : [0, 1]).Any(dir => Shuttered(world, pos, id, dir));
        if (away) return "Offen · der Laden davor ist zu, es zieht durch die Ritzen";
        if (IsTilted(id)) return "Gekippt · lüftet, es zieht etwas";
        if (Glazing.IsOpen(id)) return "Offen · Wärme und Rauch ziehen hinaus";
        double heat = Heat(id), leak = Leak(id);
        string with = "";
        if (Glazing.AxisOf(id) is >= 0 and var axis)
            foreach (int dir in axis == 0 ? (int[])[4, 5] : [0, 1])
            {
                var n = PowerNet.Step(pos, dir);
                var (h, l, name) = CoverAt(world.GetBlock(n.X, n.Y, n.Z), dir ^ 1);
                if (name.Length == 0) continue;
                (heat, leak) = (heat * h, leak * l);
                with += with.Length == 0 ? $" (mit {name})" : "";
            }
        string state = Opens(id) || Glazing.IsCasement(id) ? "Zu · hält" : "Hält";
        return $"{state} Wärme {HeatWord(heat)}{with} · {LeakWord(leak)}";
    }

    // ---------------- Nachbarn ----------------

    /// <summary>Isolierglas: so viele gleiche Fenster stehen darunter (0 bis 2), denn der Flügel kippt als Ganzes um seine Unterkante.</summary>
    public const int BelowMask = 3;

    /// <summary>Wie <see cref="Glazing.Mask"/>: ab <see cref="Glazing.JoinShift"/>, auf welchen Seiten dieselbe Fensterfläche weitergeht.</summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        int mask = 0, axis = AxisOf(id);
        for (int s = 0; s < 6; s++)
        {
            if (axis < 0 ? s is 2 or 3 : s is not (2 or 3) && s / 2 != (axis == 0 ? 0 : 2)) continue;
            var d = PowerNet.Dirs[s];
            if (Joins(id, near(d.X, d.Y, d.Z))) mask |= 1 << s + Glazing.JoinShift;
        }
        if (IsInsulated(id) && Joins(id, near(0, -1, 0))) mask |= Joins(id, near(0, -2, 0)) ? 2 : 1;
        return mask;
    }

    // ---------------- Körper ----------------

    private static readonly GateBox[][] Slim = Turned([new(0, 0, 6, 16, 16, 10)]), Deep = Turned([new(0, 0, 3, 16, 16, 13)]),
        Cheeks = Turned([new(0, 0, 3, 3, 16, 16), new(13, 0, 3, 16, 16, 16)]),
        Plate = Turned([new(0, 7, 0, 16, 15, 16)]);

    /// <summary>Woran ein Körper anstößt und was der Blick trifft. Nur das offene Kastenfenster gibt den Weg frei.</summary>
    public static IReadOnlyList<GateBox> SolidBoxes(ushort id) => (IsFlat(id) ? Plate : IsBox(id) ? IsOpen(id) ? Cheeks : Deep : Slim)[Facing(id)];

    private static GateBox[][] Turned(GateBox[] boxes) => [.. Enumerable.Range(0, 4).Select(f => boxes.Select(b => Gates.Turn(f, b)).ToArray())];

    // ---------------- Setzen ----------------

    /// <summary>
    /// Kennung beim Setzen: wie das gleiche Fenster daneben, darüber und darunter, sonst passt es in die Maueröffnung und zeigt vom Spieler weg nach draußen.
    /// Ein Dachfenster nimmt die Neigung des Dachs daneben.
    /// </summary>
    public static ushort Place(IBlockAccess world, BlockPos pos, ushort item, int look, Vec3d eye)
    {
        ushort At(int dir) => world.GetBlock(pos.X + PowerNet.Dirs[dir].X, pos.Y + PowerNet.Dirs[dir].Y, pos.Z + PowerNet.Dirs[dir].Z);
        item = ItemOf(item);
        foreach (int s in (int[])[3, 2, 0, 1, 4, 5])
        {
            ushort n = At(s);
            if (!Is(n) || ItemOf(n) != item) continue;
            bool above = s is 2 or 3;
            if (AxisOf(item) < 0 ? above : !above && s / 2 != (AxisOf(n) == 0 ? 0 : 2)) continue;
            return above && (IsBox(n) || IsInsulated(n)) ? n : (ushort)(item + Facing(n)); // übereinander ist es ein Flügel, also in derselben Stellung
        }
        if (IsFlat(item)) return (ushort)(item + (look & 3));
        if (IsRoof(item))
        {
            foreach (int s in (int[])[0, 1, 4, 5])
                if (At(s) is var n && (Roofs.Is(n) && Roofs.IsSlope(n) ? Roofs.Facing(n) : Glazing.IsSlope(n) ? Glazing.Facing(n) : -1) is >= 0 and var rise && Toward[rise] / 2 != s / 2) return (ushort)(item + rise);
            return (ushort)(item + (look & 3));
        }
        int axis = Glazing.WindowAxis(At, look);
        if (IsBullseye(item)) return (ushort)(item + axis);
        if (axis == (look & 1)) return (ushort)(item + (look & 3));
        return (ushort)(item + ((look & 1) == 0 ? eye.X < pos.X + 0.5 ? 1 : 3 : eye.Z < pos.Z + 0.5 ? 2 : 0));
    }

    // ---------------- Tabelle ----------------

    private static (string Key, string Name) NameOf(ushort item) => KindOf(item) switch
    {
        WindowKind.Linen => ("linen_window", "Leinenfenster"),
        WindowKind.Parchment => ("parchment_window", "Pergamentfenster"),
        WindowKind.Horn => ("horn_window", "Hornfenster"),
        WindowKind.Bullseye => ($"bullseye_window_{HomeIds.WoodKey(SortOf(item))}", $"Butzenfenster aus {HomeIds.WoodName(SortOf(item))}"),
        WindowKind.Box => ($"box_window_{HomeIds.WoodKey(SortOf(item))}", $"Kastenfenster aus {HomeIds.WoodName(SortOf(item))}"),
        WindowKind.Insulated => ($"insulated_window_{ColourNames[SortOf(item)].Key}", $"Isolierglasfenster ({ColourNames[SortOf(item)].Name})"),
        WindowKind.Roof => ("roof_window", "Dachfenster"),
        _ => ("roof_light", "Oberlicht"),
    };

    /// <summary>So viel Licht schluckt die geschlossene Scheibe (Stufen von 15).</summary>
    public static byte Opacity(WindowKind kind) => kind switch { WindowKind.Linen or WindowKind.Parchment => 3, WindowKind.Horn => 2, WindowKind.Bullseye => 1, _ => 0 };

    public static int TileOf(ushort id) => KindOf(id) switch
    {
        WindowKind.Linen => HandcraftPack.Tile(HandcraftPack.TileLinen),
        WindowKind.Parchment => HandcraftPack.Tile(HandcraftPack.TileParchment),
        WindowKind.Horn => HandcraftPack.Tile(HandcraftPack.TileHorn),
        WindowKind.Bullseye or WindowKind.Box => HomeIds.WoodTile(SortOf(id)),
        WindowKind.Insulated => HandcraftPack.Tile(HandcraftPack.TileProfile + SortOf(id)),
        _ => HandcraftPack.Tile(HandcraftPack.TileProfile + 1),
    };

    public static IEnumerable<BlockDef> Blocks() => Enumerable.Range(First, End - First).Select(i =>
    {
        ushort id = (ushort)i, item = ItemOf(id);
        var (key, name) = NameOf(item);
        var kind = KindOf(id);
        int tile = TileOf(id);
        return new BlockDef(id, id == item ? key : $"{key}_{id - item}", name, RenderKind.Pipe, true, kind is WindowKind.Linen or WindowKind.Parchment ? 0.5f : 0.8f, item, tile, tile, tile)
        {
            Material = kind == WindowKind.Insulated ? BlockMaterial.None : BlockMaterial.Wood, Interactable = Opens(id), LightOpacity = IsOpen(id) ? (byte)0 : Opacity(kind), ItemTile = tile,
        };
    });
}
