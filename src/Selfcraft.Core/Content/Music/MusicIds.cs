using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was das Paket Music als Blöcke bringt. Die Reihenfolge ist die von <see cref="MusicIds.Kinds"/>.</summary>
public enum MusicPart : byte { Harp, BassDrum, Piano, Stool, Gramophone, RecordPlayer, TowerBell, BellRope, RopeEnd, StoolNear, StoolToRight, StoolToLeft }

/// <summary>Ein Stück mit seinen Kennungen ab <see cref="First"/>: je Feld vier Richtungen, zuerst alle Felder der unteren Reihe von links nach rechts.</summary>
public sealed record MusicKind(MusicPart Part, string Key, string Name, int Wide = 1, int High = 1)
{
    public ushort First { get; init; }
    public int Cells => Wide * High;
}

/// <summary>Was eine Kennung sagt: Stück, Feld (Spalte von links, Reihe von unten) und Richtung (0 bis 3, dorthin zeigt die Rückseite).</summary>
public readonly record struct MusicSpot(MusicKind Kind, int Column, int Row, int Facing);

/// <summary>
/// Kennungen des Pakets Music (docs/BEREICHE.md: Blöcke 61350–61499, Gegenstände 28226–28399, Rezepte 57500–57699, Probe 12550–12599) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren, neue Stücke nur in freie Stellen.
/// </summary>
public static class MusicIds
{
    public const ushort First = 61350, End = 61500, FirstItem = 28226, EndItem = 28400;
    public const int FirstRecipe = 57500, Recipes = 200, FirstProbe = 12550;

    // ---------------- Blöcke ----------------

    public static readonly MusicKind[] Kinds = Number(
    [
        new(MusicPart.Harp, "harp", "Harfe", High: 2),
        new(MusicPart.BassDrum, "bass_drum", "Basstrommel"),
        new(MusicPart.Piano, "piano", "Klavier", Wide: 2),
        new(MusicPart.Stool, "piano_stool", "Klavierhocker"),
        new(MusicPart.Gramophone, "gramophone", "Grammophon"),
        new(MusicPart.RecordPlayer, "record_player", "Elektrischer Plattenspieler"),
        new(MusicPart.TowerBell, "tower_bell", "Turmglocke", High: 2),
        new(MusicPart.BellRope, "bell_rope", "Glockenseil"),
        new(MusicPart.RopeEnd, "bell_rope_end", "Glockenseil"),
        // derselbe Hocker, an das Instrument vor ihm gerückt, am Klavier auch zur Mitte der Tasten
        new(MusicPart.StoolNear, "piano_stool_near", "Klavierhocker"),
        new(MusicPart.StoolToRight, "piano_stool_right", "Klavierhocker"),
        new(MusicPart.StoolToLeft, "piano_stool_left", "Klavierhocker"),
    ]);

    private static MusicKind[] Number(MusicKind[] all)
    {
        int at = First;
        for (int i = 0; i < all.Length; i++)
        {
            if ((int)all[i].Part != i) throw new InvalidOperationException($"{all[i].Part} steht an Stelle {i}");
            all[i] = all[i] with { First = (ushort)at };
            at += all[i].Cells * 4;
        }
        return all;
    }

    private static readonly int EndKinds = Kinds[^1].First + Kinds[^1].Cells * 4;

    private static readonly byte[] Table = [.. Kinds.SelectMany((k, i) => Enumerable.Repeat((byte)i, k.Cells * 4))];

    public static bool Is(ushort id) => id >= First && id < EndKinds;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static MusicSpot Of(ushort id)
    {
        var k = Kinds[Table[id - First]];
        int n = id - k.First, cell = n / 4;
        return new(k, cell % k.Wide, cell / k.Wide, n & 3);
    }

    public static ushort Make(MusicPart part, int facing, int column = 0, int row = 0) =>
        (ushort)(Kinds[(int)part].First + (row * Kinds[(int)part].Wide + column) * 4 + (facing & 3));

    /// <summary>Der Gegenstand zum Stück.</summary>
    public static ushort Block(MusicPart part) => Kinds[(int)part].First;

    public static bool IsPart(ushort id, MusicPart part) => Is(id) && Table[id - First] == (int)part;

    /// <summary>Das erste Feld (links unten): Dort liegt, was das Stück kann.</summary>
    public static bool IsMain(ushort id) => Is(id) && Of(id) is { Column: 0, Row: 0 };

    public static BlockPos Main(BlockPos pos, ushort id)
    {
        if (!Is(id)) return pos;
        var s = Of(id);
        var (rx, rz) = Right(s.Facing);
        return pos.Offset(-rx * s.Column, -s.Row, -rz * s.Column);
    }

    /// <summary>Alle Felder des Stücks, dessen erstes Feld bei <paramref name="main"/> steht, mit ihren Kennungen.</summary>
    public static IEnumerable<(BlockPos At, ushort Id)> CellsOf(BlockPos main, MusicPart part, int facing)
    {
        var k = Kinds[(int)part];
        var (rx, rz) = Right(facing);
        for (int row = 0; row < k.High; row++)
            for (int c = 0; c < k.Wide; c++)
                yield return (main.Offset(rx * c, row, rz * c), Make(part, facing, c, row));
    }

    /// <summary>Nach rechts, von vorn gesehen (wer davorsteht, schaut in Richtung <paramref name="facing"/>).</summary>
    public static (int X, int Z) Right(int facing) => Facings.Dir(facing + 1 & 3);

    public static ushort ItemOf(ushort id) => !Is(id) ? id : Of(id).Kind.Part switch { MusicPart.RopeEnd => Block(MusicPart.BellRope), >= MusicPart.StoolNear => Block(MusicPart.Stool), _ => Of(id).Kind.First };

    public static bool IsStool(ushort id) => Is(id) && Of(id).Kind.Part is MusicPart.Stool or >= MusicPart.StoolNear && Is(id);

    /// <summary>Für <see cref="Facings.Base"/>: dasselbe Feld in Richtung 0; 0, wenn es keines von hier ist.</summary>
    public static ushort FacingBase(ushort id) => Is(id) ? (ushort)(First + (id - First) / 4 * 4) : (ushort)0;

    public static bool IsPlayer(ushort id) => IsPart(id, MusicPart.Gramophone) || IsPart(id, MusicPart.RecordPlayer);

    public static bool IsPowered(ushort id) => IsPart(id, MusicPart.RecordPlayer);

    /// <summary>Steht in der Welt und wird dort gespielt.</summary>
    public static Instrument? StandsAs(ushort id) => !Is(id) ? null : Of(id).Kind.Part switch
    {
        MusicPart.Harp => Instrument.Harp, MusicPart.BassDrum => Instrument.BassDrum, MusicPart.Piano => Instrument.Piano, _ => null,
    };

    /// <summary>Behälterart des Plattenspielers: ein Fach, darin die Platte.</summary>
    public const ContainerKind PlayerKind = (ContainerKind)151;

    public static ContainerKind KindOf(ushort id) => IsPlayer(id) ? PlayerKind : ContainerKind.None;

    public static bool IsRope(ushort id) => Is(id) && Of(id).Kind.Part is MusicPart.BellRope or MusicPart.RopeEnd;

    public static SoundGround GroundOf(ushort id) => Of(id).Kind.Part switch { MusicPart.BellRope or MusicPart.RopeEnd => SoundGround.Cloth, _ => SoundGround.Wood };

    // ---------------- Gegenstände ----------------

    public const ushort Ocarina = FirstItem, RawOcarina = FirstItem + 1, Recorder = FirstItem + 2, FrameDrum = FirstItem + 3, Lute = FirstItem + 4, HandBell = FirstItem + 5,
        GutStrings = FirstItem + 6, WireStrings = FirstItem + 7, Keyboard = FirstItem + 8, Horn = FirstItem + 9, SpringDrive = FirstItem + 10,
        RawBellMold = FirstItem + 11, BellMold = FirstItem + 12, BellBody = FirstItem + 13;

    /// <summary>Platten mit den Stücken der Hintergrundmusik, je <see cref="Tune"/> eine, dann die leere und die selbst bespielte.</summary>
    public const ushort DiscFirst = FirstItem + 20, BlankDisc = FirstItem + 40, OwnDisc = FirstItem + 41;
    public const int Tunes = 9;

    public static bool IsTuneDisc(ushort id) => id is >= DiscFirst and < DiscFirst + Tunes;
    public static ushort Disc(Tune tune) => (ushort)(DiscFirst + (int)tune);
    public static bool IsDisc(ushort id) => IsTuneDisc(id) || id is BlankDisc or OwnDisc;

    /// <summary>Was man in der Hand hält und so spielt.</summary>
    public static Instrument? HeldAs(ushort id) => id switch
    {
        Ocarina => Instrument.Ocarina, Recorder => Instrument.Recorder, FrameDrum => Instrument.FrameDrum, Lute => Instrument.Lute, _ => null,
    };
}
