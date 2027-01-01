using Selfcraft.Core.Items;
using Selfcraft.Core.Audio;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Teile eines Springbrunnens.</summary>
public enum FountainPart : byte { Basin, Column, Bowl, Spout, Nozzle }

/// <summary>Wie es um das Wasser steht. Nur hinten anfügen: steckt in den Kennungen.</summary>
public enum FountainState : byte { Dry, Filled, Running, Frozen }

/// <summary>Was eine Düse in die Luft malt.</summary>
public enum JetShape : byte { Spear, Crown, Bell }

/// <summary>Bilder der Raketen. Nur hinten anfügen.</summary>
public enum BurstShape : byte { Ball, Ring, Palm, Willow, Double, Crackle }

/// <summary>Eisfiguren. Nur hinten anfügen.</summary>
public enum IceShape : byte { Swan, Bear, Fish, Spire }

/// <summary>Arten der Windspiele.</summary>
public enum ChimeKind : byte { Bamboo, Copper, Shell }

/// <summary>
/// Kennungen des Pakets Leisure (docs/BEREICHE.md: Blöcke 56000–56999, Gegenstände 27800–27899, Rezepte 55200–55399, Behälterarten 250/251) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class LeisureIds
{
    public const ushort First = 56000, End = 57000, FirstItem = 27800, EndItem = 27900;
    public const int FirstRecipe = 55200, RecipeCount = 200, FirstProbe = 11500;

    // ---------------- Springbrunnen ----------------

    /// <summary>Granit, Marmor, Sandstein, Kalkstein, Basalt; Kupfer, Bronze, Gusseisen. Nur hinten anfügen, dann aber in einem neuen Bereich.</summary>
    public const int Stuffs = 8, StoneStuffs = 5, NozzleMetals = 3, States = 4, Jets = 3;

    public const ushort Basin = First, Column = Basin + Stuffs * States, Bowl = Column + Stuffs * States, Spout = Bowl + Stuffs * States,
        Nozzle = Spout + Stuffs * States * 4, FountainEnd = Nozzle + NozzleMetals * Jets * States;

    // ---------------- Glasbecken ----------------

    /// <summary>Glasbecken mit Rahmen aus Eisen, Messing oder Holz.</summary>
    public const int TankFrames = 3;
    public const ushort Tank = First + 260, TankEnd = Tank + TankFrames;

    // ---------------- Schnee und Eis ----------------

    /// <summary>Gerollte Kugeln, von der kleinen bis zur großen.</summary>
    public const int BallSizes = 6;
    public const ushort Ball = First + 270, BallEnd = Ball + BallSizes;

    /// <summary>Schneemann: unten (dort liegt alles), oben.</summary>
    public const ushort Snowman = First + 276, SnowmanTop = Snowman + 4, SnowmanEnd = Snowman + 8;

    /// <summary>Eisfiguren: Gestalt × Schmelzstufe × Richtung.</summary>
    public const int IceShapes = 4, IceStages = 3;
    public const ushort Ice = First + 290, IceEnd = Ice + IceShapes * IceStages * 4;

    // ---------------- Feuerwerk ----------------

    /// <summary>Farben der Sternsätze; die Metallsalze dazu stehen in <see cref="Fireworks"/>.</summary>
    public const int Colors = 8, BurstShapes = 6;
    public const ushort Rocket = First + 340, RocketEnd = Rocket + BurstShapes * Colors, Fount = RocketEnd, FountEnd = Fount + Colors, Candle = FountEnd, CandleEnd = Candle + Colors,
        Wheel = CandleEnd, WheelLit = Wheel + 4, WheelEnd = Wheel + 8, Banger = WheelEnd, Battery = Banger + 1, Cord = Battery + 1, CordLit = Cord + 1, FireworkEnd = CordLit + 1;

    // ---------------- Garten ----------------

    public const ushort Sundial = First + 420, SundialEnd = Sundial + StoneStuffs, Chime = First + 430, ChimeEnd = Chime + 3, Birdbath = First + 440, BirdbathEnd = Birdbath + StoneStuffs * 3;

    // ---------------- Gegenstände ----------------

    /// <summary>Acht Sternsätze; Papier, Papierhülse; lebender Frosch, Flusskrebs, Strandkrabbe; vier Zierstücke fürs Becken.</summary>
    public const ushort Star = FirstItem, Paper = FirstItem + 8, Tube = Paper + 1, LiveFrog = Paper + 2, LiveCrayfish = Paper + 3, LiveCrab = Paper + 4,
        TankChest = Paper + 5, TankTower = Paper + 6, TankRoot = Paper + 7, TankJar = Paper + 8, LastItem = TankJar;

    // ---------------- Behälter ----------------

    public const ContainerKind TankKind = (ContainerKind)250, SnowmanKind = (ContainerKind)251;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;
    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsFountain(ushort id) => id is >= First and < FountainEnd;
    public static bool IsBasin(ushort id) => id is >= Basin and < Column;
    public static bool IsColumn(ushort id) => id is >= Column and < Bowl;
    public static bool IsBowl(ushort id) => id is >= Bowl and < Spout;
    public static bool IsSpout(ushort id) => id is >= Spout and < Nozzle;
    public static bool IsNozzle(ushort id) => id is >= Nozzle and < FountainEnd;

    public static FountainPart PartOf(ushort id) => IsBasin(id) ? FountainPart.Basin : IsColumn(id) ? FountainPart.Column : IsBowl(id) ? FountainPart.Bowl : IsSpout(id) ? FountainPart.Spout : FountainPart.Nozzle;

    public static ushort Make(FountainPart part, int stuff, FountainState state = FountainState.Dry) => part switch
    {
        FountainPart.Spout => (ushort)(Spout + stuff * 16 + (int)state * 4),
        FountainPart.Nozzle => (ushort)(Nozzle + stuff * 12 + (int)state),
        _ => (ushort)(Basin + (int)part * Stuffs * States + stuff * States + (int)state),
    };

    /// <summary>Werkstoff 0–7; bei der Düse 5–7, denn sie ist immer aus Metall.</summary>
    public static int StuffOf(ushort id) => IsNozzle(id) ? StoneStuffs + (id - Nozzle) / 12 : IsSpout(id) ? (id - Spout) / 16 : (id - Basin) / States % Stuffs;

    public static FountainState StateOf(ushort id) => (FountainState)(IsSpout(id) ? (id - Spout) / 4 & 3 : IsNozzle(id) ? id - Nozzle & 3 : id - Basin & 3);

    public static ushort With(ushort id, FountainState state) => (ushort)(id + ((int)state - (int)StateOf(id)) * (IsSpout(id) ? 4 : 1));

    public static JetShape JetOf(ushort id) => (JetShape)((id - Nozzle) / States % Jets);

    public static ushort With(ushort nozzle, JetShape jet) => (ushort)(nozzle + ((int)jet - (int)JetOf(nozzle)) * States);

    public static bool IsTank(ushort id) => id is >= Tank and < TankEnd;
    public static bool IsBall(ushort id) => id is >= Ball and < BallEnd;
    public static bool IsSnowman(ushort id) => id is >= Snowman and < SnowmanEnd;
    public static bool IsSnowmanTop(ushort id) => id is >= SnowmanTop and < SnowmanEnd;
    public static bool IsIce(ushort id) => id is >= Ice and < IceEnd;
    public static IceShape IceOf(ushort id) => (IceShape)((id - Ice) / 12);
    public static int IceStage(ushort id) => (id - Ice) / 4 % IceStages;

    public static bool IsRocket(ushort id) => id is >= Rocket and < RocketEnd;
    public static bool IsFount(ushort id) => id is >= Fount and < FountEnd;
    public static bool IsCandle(ushort id) => id is >= Candle and < CandleEnd;
    public static bool IsWheel(ushort id) => id is >= Wheel and < WheelEnd;
    public static bool IsCord(ushort id) => id is Cord or CordLit;
    public static bool IsFirework(ushort id) => id is >= Rocket and < FireworkEnd;
    public static ushort RocketOf(BurstShape shape, int color) => (ushort)(Rocket + (int)shape * Colors + color);
    public static BurstShape ShapeOf(ushort rocket) => (BurstShape)((rocket - Rocket) / Colors);
    public static int ColorOf(ushort id) => IsRocket(id) ? (id - Rocket) % Colors : IsFount(id) ? id - Fount : IsCandle(id) ? id - Candle : 0;

    public static bool IsSundial(ushort id) => id is >= Sundial and < SundialEnd;
    public static bool IsChime(ushort id) => id is >= Chime and < ChimeEnd;
    public static bool IsBirdbath(ushort id) => id is >= Birdbath and < BirdbathEnd;
    /// <summary>0 trocken, 1 Wasser, 2 gefroren.</summary>
    public static int BathState(ushort id) => (id - Birdbath) % 3;

    public static bool IsStar(ushort id) => id is >= Star and < Star + Colors;

    /// <summary>Lebender Frosch, Flusskrebs, Strandkrabbe.</summary>
    public static bool IsLive(ushort id) => id is >= LiveFrog and <= LiveCrab;

    /// <summary>Richtet sich nach den Nachbarn (<see cref="LeisureShapes"/>).</summary>
    public static bool Joins(ushort id) => id is >= Basin and < Spout || IsSpout(id) || IsNozzle(id) || IsTank(id) || IsCord(id);

    public static int Facing(ushort id) => FacingBase(id) is var b and not 0 ? id - b : 0;

    /// <summary>Grundkennung eines gerichteten Blocks, 0 für alles andere.</summary>
    public static ushort FacingBase(ushort id) =>
        IsSpout(id) ? (ushort)(id - (id - Spout & 3)) : IsSnowman(id) ? (ushort)(id - (id - Snowman & 3)) : IsIce(id) ? (ushort)(id - (id - Ice & 3))
        : IsWheel(id) ? (ushort)(id - (id - Wheel & 3)) : (ushort)0;

    /// <summary>Der Gegenstand zu einem Block. Der Schneemann hat keinen: Abgebaut zerfällt er in Schneebälle.</summary>
    public static ushort ItemOf(ushort id) =>
        IsNozzle(id) ? (ushort)(Nozzle + (id - Nozzle) / 12 * 12) : IsSpout(id) ? (ushort)(Spout + (id - Spout) / 16 * 16) : IsFountain(id) ? (ushort)(id - (id - Basin & 3))
        : IsSnowman(id) ? Snowman : IsIce(id) ? (ushort)(Ice + (int)IceOf(id) * 12) : IsWheel(id) ? Wheel : IsCord(id) ? Cord
        : IsBirdbath(id) ? (ushort)(id - BathState(id)) : id;

    /// <summary>Sucht sich seinen Platz: an der Wand, unter der Decke, zwei Blöcke hoch.</summary>
    public static bool PlacesItself(ushort id) => IsSpout(id) || IsWheel(id) || IsChime(id);

    public static bool IsKind(ContainerKind kind) => kind is TankKind or SnowmanKind;

    public static ContainerKind KindOf(ushort id) => IsTank(id) ? TankKind : IsSnowman(id) ? SnowmanKind : ContainerKind.None;

    /// <summary>Vom Server laufend angesehen: alles mit Wasser, der Schneemann, offene Becken nicht.</summary>
    public static bool IsTicked(ushort id) => IsFountain(id) || IsBirdbath(id) || IsSnowman(id) && !IsSnowmanTop(id) || IsTank(id);

    // ---------------- Namen ----------------

    public static readonly (string Key, string Name, string Of)[] StuffNames =
    [
        ("granite", "Granit", "Granit"), ("marble", "Marmor", "Marmor"), ("sandstone", "Sandstein", "Sandstein"), ("limestone", "Kalkstein", "Kalkstein"), ("basalt", "Basalt", "Basalt"),
        ("copper", "Kupfer", "Kupfer"), ("bronze", "Bronze", "Bronze"), ("iron", "Gusseisen", "Gusseisen"),
    ];

    /// <summary>Stelle des Gesteins in <see cref="StoneWalls.Kinds"/>.</summary>
    public static readonly int[] RockKinds = [1, 7, 3, 2, 5];

    public static SoundGround GroundOf(ushort id) =>
        IsFountain(id) && StuffOf(id) >= StoneStuffs ? SoundGround.Metal : IsTank(id) ? SoundGround.Glass : IsBall(id) || IsSnowman(id) ? SoundGround.Snow : IsIce(id) ? SoundGround.Ice
        : id == Chime + (int)ChimeKind.Copper ? SoundGround.Metal : IsFirework(id) ? SoundGround.Leaves : SoundGround.None;
}
