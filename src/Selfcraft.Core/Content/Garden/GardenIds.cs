using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Garden (docs/BEREICHE.md: Blöcke 59000–60699, Gegenstände 28200–28399, Rezepte 49000–49999, Behälter 205–210) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class GardenIds
{
    public const ushort First = 59000, End = 60700, FirstItem = 28200, EndItem = 28400;
    public const int FirstRecipe = 49000, Recipes = 1000, FirstProbe = 9700;

    // ---------------- Baustoffe ----------------

    /// <summary>Dritter Bereich der Treppen und Halbblöcke (<see cref="Shapes.Third"/>).</summary>
    public const ushort ShapesFrom = First, ShapesEnd = First + 512;

    /// <summary>Farben des Betons: grau wie gegossen, dahinter die zehn Farbstoffe.</summary>
    public const int Hues = 11;

    /// <summary>Beton glatt, mit den Fugen der Schalung, frisch gegossen; je Farbe.</summary>
    public const ushort Smooth = First + 512, Boarded = First + 523, Fresh = First + 534;

    /// <summary>Schalung leer, voll mit frischem Beton (je Farbe) und mit ausgehärtetem (je Farbe).</summary>
    public const ushort Formwork = First + 545, Poured = First + 546, Cured = First + 557;

    public const ushort Asphalt = First + 568;

    // ---------------- Türen und Jalousien ----------------

    /// <summary>Türen zu je 16 Zuständen (<see cref="World.Doors"/>): Glastür in Holz und in Stahl, dann die Schiebetüren, jede links und rechts laufend.</summary>
    public const ushort Doors = First + 600;
    public const int DoorKinds = 6;
    public const ushort GlassDoor = Doors, SteelGlassDoor = Doors + 16, GlassSlider = Doors + 32, WoodSlider = Doors + 64;

    /// <summary>Jalousie: Art × 12, Stellung × 4 (<see cref="BlindState"/>), + Richtung, in der die Wand liegt.</summary>
    public const ushort Blind = First + 700;
    public const int Blinds = 4;

    // ---------------- Grün ----------------

    /// <summary>Hecke: Art × 8 + Form (<see cref="HedgeForm"/>).</summary>
    public const ushort Hedge = First + 760;
    public const int Hedges = 6;

    /// <summary>Drei Anstriche des Gartenholzes: geölt, weiß, grün.</summary>
    public const int Finishes = 3;

    /// <summary>Kletterpflanzen; je Pflanze drei Stufen, davor Stufe 0 für leer: 19 Bewüchse.</summary>
    public const int Climbers = 6, Stages = 3, Growths = 1 + Climbers * Stages;

    /// <summary>Rankgitter: Anstrich × 76, Bewuchs × 4, + Richtung der Wand.</summary>
    public const ushort Trellis = First + 820;

    /// <summary>Pfosten einer Pergola: Anstrich × 19 + Bewuchs. Balken: Anstrich × 38, Achse × 19 (0 längs X, 1 längs Z) + Bewuchs.</summary>
    public const ushort PergolaPost = First + 1060, PergolaBeam = First + 1120;

    // ---------------- Wasser ----------------

    /// <summary>Brunnen unten und oben, je vier Richtungen.</summary>
    public const ushort Well = First + 1240, WellTop = First + 1244;

    public const ushort RainBarrel = First + 1250;

    /// <summary>Dachrinne und Fallrohr: Metall × 4 + Richtung der Wand.</summary>
    public const ushort Gutter = First + 1260, Downpipe = First + 1275;
    public const int GutterMetals = 3;

    // ---------------- Möbel ----------------

    public const ushort Bench = First + 1290, Chair = First + 1305, Table = First + 1320;

    /// <summary>Sonnenschirm: Farbe × 4, offen +2, oben +1.</summary>
    public const ushort Parasol = First + 1330;

    /// <summary>Grill, vier Richtungen; brennend +4.</summary>
    public const ushort Grill = First + 1380;

    /// <summary>Briefkasten: Farbe × 8, Fähnchen oben +4, + Richtung.</summary>
    public const ushort Mailbox = First + 1390;
    public const int MailboxColors = 4;

    // ---------------- Gegenstände ----------------

    public const ushort RawMeal = FirstItem, Clinker = FirstItem + 1, Cement = FirstItem + 2;

    /// <summary>Straßenfarbe, weiß und gelb.</summary>
    public const ushort WhiteRoadPaint = FirstItem + 10, YellowRoadPaint = FirstItem + 11;

    /// <summary>Jungpflanzen der Kletterpflanzen.</summary>
    public const ushort Seedling = FirstItem + 20;

    // ---------------- Behälter ----------------

    public const ContainerKind GrillKind = (ContainerKind)205, MailboxKind = (ContainerKind)206, RainBarrelKind = (ContainerKind)207, WellKind = (ContainerKind)208;

    // ---------------- Farben ----------------

    public static string HueKey(int hue) => hue == 0 ? "" : "_" + Dyes.Key((Dye)(hue - 1));

    /// <summary>Farbe des Betons: der Farbstoff, von Zement und Sand vergraut.</summary>
    public static (double R, double G, double B) HueRgb(int hue)
    {
        (double R, double G, double B) plain = (150, 148, 142);
        if (hue == 0) return plain;
        var c = Dyes.Rgb((Dye)(hue - 1));
        double k = (Dye)(hue - 1) is Dye.White ? 0.16 : 0.34;
        return (c.R + (plain.R - c.R) * k, c.G + (plain.G - c.G) * k, c.B + (plain.B - c.B) * k);
    }

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;

    public static bool IsItem(ushort id) => id is >= FirstItem and < MusicIds.FirstItem; // dahinter stehen die Gegenstände des Pakets Music

    public static bool IsSmooth(ushort id) => id is >= Smooth and < Smooth + Hues;
    public static bool IsBoarded(ushort id) => id is >= Boarded and < Boarded + Hues;
    public static bool IsFresh(ushort id) => id is >= Fresh and < Fresh + Hues;
    public static bool IsPoured(ushort id) => id is >= Poured and < Poured + Hues;
    public static bool IsCured(ushort id) => id is >= Cured and < Cured + Hues;

    /// <summary>Ausgehärteter Beton als voller Block.</summary>
    public static bool IsConcrete(ushort id) => id is >= Smooth and < Smooth + 2 * Hues;

    public static bool IsDoor(ushort id) => id is >= Doors and < Doors + DoorKinds * World.Doors.States;

    /// <summary>Erste Kennung der Tür; links und rechts laufende Schiebetüren zählen als zwei.</summary>
    public static ushort DoorBase(ushort id) => (ushort)(id - (id - Doors) % World.Doors.States);

    public static bool IsSlider(ushort id) => id is >= GlassSlider and < Doors + DoorKinds * World.Doors.States;

    /// <summary>Läuft diese Schiebetür (von außen gesehen, so wie man sie gesetzt hat) nach rechts auf?</summary>
    public static bool SlidesRight(ushort id) => IsSlider(id) && (id - GlassSlider) % 32 >= 16;

    /// <summary>Dieselbe Schiebetür mit der anderen Laufrichtung.</summary>
    public static ushort Running(ushort id, bool right) => (ushort)(id - (id - GlassSlider) % 32 + (id - GlassSlider) % 16 + (right ? 16 : 0));

    /// <summary>Der Gegenstand zur Tür: Die rechts laufende ist dieselbe wie die links laufende.</summary>
    public static ushort DoorItem(ushort id) => IsSlider(id) ? Running(DoorBase(id), false) : DoorBase(id);

    public static bool IsBlind(ushort id) => id is >= Blind and < Blind + Blinds * 12;
    public static int BlindKind(ushort id) => (id - Blind) / 12;
    public static BlindState BlindStateOf(ushort id) => (BlindState)((id - Blind) % 12 / 4);
    public static ushort BlindId(int kind, int facing = 0, BlindState state = BlindState.Shut) => (ushort)(Blind + kind * 12 + (int)state * 4 + (facing & 3));

    public static bool IsHedge(ushort id) => id is >= Hedge and < Hedge + Hedges * 8 && (id - Hedge) % 8 < HedgeForms;
    public const int HedgeForms = 6;
    public static int HedgeKind(ushort id) => (id - Hedge) / 8;
    public static HedgeForm FormOf(ushort id) => (HedgeForm)((id - Hedge) % 8);
    public static ushort HedgeId(int kind, HedgeForm form = HedgeForm.Young) => (ushort)(Hedge + kind * 8 + (int)form);

    /// <summary>Woraus die Hecke gezogen ist.</summary>
    public static readonly TreeKind[] HedgeTrees = [TreeKind.Oak, TreeKind.Birch, TreeKind.Maple, TreeKind.Pine, TreeKind.MedCypress, TreeKind.CrimsonKing];

    public static bool IsTrellis(ushort id) => id is >= Trellis and < Trellis + Finishes * Growths * 4;
    public static bool IsPergolaPost(ushort id) => id is >= PergolaPost and < PergolaPost + Finishes * Growths;
    public static bool IsPergolaBeam(ushort id) => id is >= PergolaBeam and < PergolaBeam + Finishes * 2 * Growths;
    public static bool IsPergola(ushort id) => IsPergolaPost(id) || IsPergolaBeam(id);

    /// <summary>Woran Kletterpflanzen wachsen.</summary>
    public static bool IsFrame(ushort id) => IsTrellis(id) || IsPergola(id);

    /// <summary>Bewuchs 0 (leer) bis 18.</summary>
    public static int GrowthOf(ushort id) => IsTrellis(id) ? (id - Trellis) / 4 % Growths : IsPergolaPost(id) ? (id - PergolaPost) % Growths : (id - PergolaBeam) % Growths;

    /// <summary>Dasselbe Gerüst mit anderem Bewuchs.</summary>
    public static ushort WithGrowth(ushort id, int growth) => (ushort)(id + (growth - GrowthOf(id)) * (IsTrellis(id) ? 4 : 1));

    /// <summary>Welche Kletterpflanze, −1 für keine.</summary>
    public static int ClimberOf(int growth) => growth == 0 ? -1 : (growth - 1) / Stages;
    public static int StageOf(int growth) => growth == 0 ? 0 : (growth - 1) % Stages + 1;
    public static int Growth(int climber, int stage) => 1 + climber * Stages + stage - 1;

    public static bool AlongZ(ushort beam) => (beam - PergolaBeam) / Growths % 2 == 1;

    public static bool IsWell(ushort id) => id is >= Well and < Well + 8;
    public static bool IsGutter(ushort id) => id is >= Gutter and < Gutter + GutterMetals * 4;
    public static bool IsDownpipe(ushort id) => id is >= Downpipe and < Downpipe + GutterMetals * 4;

    public static bool IsBench(ushort id) => id is >= Bench and < Bench + Finishes * 4;
    public static bool IsChair(ushort id) => id is >= Chair and < Chair + Finishes * 4;
    public static bool IsSeat(ushort id) => IsBench(id) || IsChair(id);
    public static bool IsTable(ushort id) => id is >= Table and < Table + Finishes;

    public static bool IsParasol(ushort id) => id is >= Parasol and < Parasol + Hues * 4;
    public static bool IsParasolOpen(ushort id) => (id - Parasol & 2) != 0;
    public static bool IsParasolTop(ushort id) => IsParasol(id) && (id - Parasol & 1) != 0;

    public static bool IsGrill(ushort id) => id is >= Grill and < Grill + 8;
    public static bool IsGrillLit(ushort id) => id is >= Grill + 4 and < Grill + 8;

    public static bool IsMailbox(ushort id) => id is >= Mailbox and < Mailbox + MailboxColors * 8;
    public static bool HasMail(ushort id) => IsMailbox(id) && (id - Mailbox & 4) != 0;

    public static bool IsSeedling(ushort id) => id is >= Seedling and < Seedling + Climbers;
    public static bool IsRoadPaint(ushort id) => id is WhiteRoadPaint or YellowRoadPaint;

    /// <summary>Anstrich des Gartenholzes, 0 bis 2.</summary>
    public static int FinishOf(ushort id) => IsTrellis(id) ? (id - Trellis) / (Growths * 4) : IsPergolaPost(id) ? (id - PergolaPost) / Growths : IsPergolaBeam(id) ? (id - PergolaBeam) / (2 * Growths)
        : IsBench(id) ? (id - Bench) / 4 : IsChair(id) ? (id - Chair) / 4 : IsTable(id) ? id - Table : 0;

    // ---------------- Richtungen ----------------

    private static ushort FacedFrom(ushort id) => IsBlind(id) ? Blind : IsTrellis(id) ? Trellis : id is >= Well and < Well + 8 ? Well : IsGutter(id) ? Gutter : IsDownpipe(id) ? Downpipe
        : IsBench(id) ? Bench : IsChair(id) ? Chair : IsGrill(id) ? Grill : IsMailbox(id) ? Mailbox : (ushort)0;

    /// <summary>Erste Kennung der Vierergruppe (Richtungen); 0, wenn der Block keine vier Richtungen hat.</summary>
    public static ushort FacingBase(ushort id) => FacedFrom(id) is var from and not 0 ? (ushort)(id - (id - from & 3)) : (ushort)0;

    public static int Facing(ushort id) => FacedFrom(id) is var from and not 0 ? id - from & 3 : 0;

    /// <summary>Sucht sich beim Setzen selbst Platz und Richtung (GameServer.Garden.cs).</summary>
    public static bool PlacesItself(ushort id) => IsBlind(id) || IsHedge(id) || IsFrame(id) || IsWell(id) || IsGutter(id) || IsDownpipe(id) || IsParasol(id) || IsMailbox(id);

    /// <summary>Hängt vor einer Wand oder in einer Öffnung und hält niemanden auf.</summary>
    public static bool OnWall(ushort id) => IsBlind(id) || IsTrellis(id) || IsGutter(id) || IsDownpipe(id);

    /// <summary>Steht in der Hand über der Faust, die Vorderseite zum Auge.</summary>
    public static bool IsHeldHigh(ushort id) => OnWall(id) || IsMailbox(id);

    /// <summary>Liegt oder steht in der Hand wie Möbel und Zierat. Türen, Beton und Asphalt trägt man wie jeden Block.</summary>
    public static bool IsHeldLow(ushort id) => Is(id) && !IsHeldHigh(id) && !IsDoor(id) && !IsPergolaPost(id) && id >= Hedge;

    /// <summary>Obere Hälfte von Brunnen und Sonnenschirm.</summary>
    public static bool IsUpperHalf(ushort id) => id is >= WellTop and < WellTop + 4 || IsParasolTop(id);

    /// <summary>Hält auf, füllt aber keinen Block (<see cref="GardenRules.Body"/>).</summary>
    public static bool HasBody(ushort id) => IsHedge(id) || IsFrame(id) || IsWell(id) || id == RainBarrel || IsSeat(id) || IsTable(id) || IsParasol(id) || IsGrill(id) || IsMailbox(id);

    /// <summary>Wonach es klingt, wo der Stoff des Blocks es nicht schon sagt.</summary>
    public static Audio.SoundGround GroundOf(ushort id) =>
        IsFresh(id) || IsPoured(id) ? Audio.SoundGround.Gravel
        : IsHedge(id) ? Audio.SoundGround.Leaves
        : IsGutter(id) || IsDownpipe(id) || IsGrill(id) || IsMailbox(id) || id is >= SteelGlassDoor and < WoodSlider || IsBlind(id) && BlindKind(id) >= 2 ? Audio.SoundGround.Metal
        : Audio.SoundGround.None;

    /// <summary>Form nach den Nachbarn (<see cref="GardenShapes.Mask"/>).</summary>
    public static bool Joins(ushort id) => IsBlind(id) || IsHedge(id) || IsFrame(id) || IsGutter(id) || IsDownpipe(id) || IsBench(id) || IsTable(id);

    // ---------------- Gegenstand ----------------

    /// <summary>Der Gegenstand zu einem Block; 0, wenn es keiner von hier ist.</summary>
    public static ushort ItemOf(ushort id) =>
        IsDoor(id) ? DoorItem(id)
        : IsPoured(id) || IsCured(id) ? Formwork
        : IsBlind(id) ? BlindId(BlindKind(id))
        : IsHedge(id) ? HedgeId(HedgeKind(id))
        : IsTrellis(id) ? (ushort)(Trellis + FinishOf(id) * Growths * 4)
        : IsPergolaPost(id) ? (ushort)(PergolaPost + FinishOf(id) * Growths)
        : IsPergolaBeam(id) ? (ushort)(PergolaBeam + FinishOf(id) * 2 * Growths)
        : IsWell(id) ? Well
        : IsParasol(id) ? (ushort)(id - (id - Parasol) % 4)
        : IsGrill(id) ? Grill
        : IsMailbox(id) ? (ushort)(id - (id - Mailbox) % 8)
        : FacingBase(id) is var from and not 0 ? from
        : IsConcrete(id) || IsFresh(id) || IsTable(id) || id is Formwork or Asphalt or RainBarrel ? id : (ushort)0;

    public static ContainerKind KindOf(ushort id) => IsGrill(id) ? GrillKind : IsMailbox(id) ? MailboxKind : id == RainBarrel ? RainBarrelKind : id is >= Well and < WellTop ? WellKind : ContainerKind.None;
}

/// <summary>Jalousie: geschlossen, Lamellen waagerecht, hochgezogen.</summary>
public enum BlindState : byte { Shut, Half, Up }

/// <summary>
/// Hecke: jung gepflanzt, geschnitten, ausgetrieben (braucht wieder einen Schnitt), niedrig geschnitten, niedrig ausgetrieben, mit einem Bogen darin
/// (geschnitten, man geht hindurch).
/// </summary>
public enum HedgeForm : byte { Young, Trimmed, Wild, LowTrimmed, LowWild, Arch }
