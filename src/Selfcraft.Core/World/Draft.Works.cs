using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Schöpfrad (vier Richtungen: wohin es ausgießt), Holzrinne ohne Wasser und mit Wasser (vier Richtungen: wohin es darin läuft). Dahinter
    /// sind sieben Kennungen frei.
    /// </summary>
    public const ushort ScoopWheel = Draft.WorksBlocks, Flume = ScoopWheel + 4, FlumeWet = Flume + 1, FlumeEnd = FlumeWet + 4;

    /// <summary>
    /// Pochwerk: die untere Hälfte mit Welle, Nocken und Trog in vier Richtungen (die erste ist der Gegenstand), dahinter die obere, in der nur
    /// die Stempel in ihrem Rahmen auf und ab gehen.
    /// </summary>
    public const ushort StampMill = Draft.WorksBlocks + 16, StampMillTop = StampMill + 4, StampMillEnd = StampMill + 8;
}

/// <summary>Warum ein Schöpfrad kein Wasser hebt.</summary>
public enum ScoopTrouble : byte
{
    None,
    Blocked, // im Weg des Rads steht etwas
    Dry,     // unter der Nabe ist kein Wasser
    NoFlume, // oben fängt keine Holzrinne das Wasser auf
}

// Schöpfrad und Pochwerk: Regeln und Zahlen (alle vorläufig, Entwurf von Claude)
public static partial class Draft
{
    private static ModernKind[] WorksKinds =>
    [
        new(BlockIds.ScoopWheel, "scoop_wheel", "Schöpfrad")
        {
            Faced = true, Hardness = 2, Material = BlockMaterial.Wood, Tile = WorksTiles + WorksWetWood, Render = RenderKind.Rotor, Interactable = false,
        },
        new(BlockIds.Flume, "flume", "Holzrinne")
        {
            Extra = BlockIds.FlumeEnd - BlockIds.Flume, Solid = false, Hardness = 0.8f, Material = BlockMaterial.Wood, Tile = WorksTiles + WorksWetWood, Render = RenderKind.Pipe,
            Interactable = false, Box = _ => ((byte)1, (byte)0, (byte)1, (byte)15, (byte)7, (byte)15),
        },
        new(BlockIds.StampMill, "stamp_mill", "Pochwerk")
        {
            Faced = true, Extra = BlockIds.StampMillEnd - BlockIds.StampMill, Hardness = 2, Material = BlockMaterial.Wood, Tile = WorksTiles + WorksWetWood,
            Container = ContainerKind.StampMill,
        },
    ];

    /// <summary>
    /// Kacheln (ab <see cref="WorksTiles"/>): gehämmerte Bronze, gebrannter Ton der Schöpftöpfe und ihr dunkles Inneres, nasses Holz, Hirnholz der
    /// Stempel, Leder, zerstoßenes Erz im Trog, fallendes Wasser, dunkle Eiche der Säulen und helle Buche der Stempel (beide hochkant gemasert).
    /// </summary>
    public const int WorksBronze = 0, WorksClay = 1, WorksClayDark = 2, WorksWetWood = 3, WorksButt = 4, WorksLeather = 5, WorksRubble = 6, WorksWater = 7,
        WorksPost = 8, WorksBeech = 9;

    // ---------------- Schöpfrad ----------------

    /// <summary>Liter je Minute bei voller Kraft (die Pumpe aus Eisen schafft <see cref="WaterNet.PumpFlow"/>).</summary>
    public const double ScoopFlow = 25;

    /// <summary>So viel Kraft braucht das Schöpfrad, während es schöpft, und so viele Schöpftöpfe sitzen am Kranz.</summary>
    public const int ScoopDemand = 2, ScoopPots = 8;

    /// <summary>So viele Blöcke hebt es das Wasser: vom Feld unter der Nabe in das Feld, in dem oben die Rinne steht.</summary>
    public const int ScoopLift = 2;

    public static bool IsScoop(ushort id) => id >= BlockIds.ScoopWheel && id < BlockIds.ScoopWheel + 4;

    /// <summary>Das Rad als Zustand eines kleinen Wasserrads: 3 × 3 groß, Achse in der Richtung, in die es ausgießt.</summary>
    public static RotorState ScoopRotor(ushort id) => new(RotorKind.WaterSmall, Rotors.AxisFromFacing(Facings.Of(id)), 0);

    /// <summary>Wo die Rinne stehen muss, in die das Rad gießt: vor dem Rad, einen Block höher als die Nabe.</summary>
    public static BlockPos ScoopOutlet(BlockPos hub, ushort id)
    {
        var (dx, dz) = Facings.Dir(Facings.Of(id));
        return hub.Offset(dx, 1, dz);
    }

    /// <summary>Was das Rad am Schöpfen hindert, das Schlimmste zuerst; bei <see cref="ScoopTrouble.Blocked"/> dazu das Feld, das im Weg ist.</summary>
    public static ScoopTrouble ScoopCheck(IBlockAccess world, BlockPos hub, ushort id, out BlockPos at)
    {
        at = hub;
        if (Rotors.Obstruction(world, hub, ScoopRotor(id)) is { } block)
        {
            at = block;
            return ScoopTrouble.Blocked;
        }
        if (!Waters.IsWet(world, hub.X, hub.Y - 1, hub.Z)) return ScoopTrouble.Dry; // auch am Meer bei Ebbe
        var outlet = ScoopOutlet(hub, id);
        return IsFlume(world.GetBlock(outlet.X, outlet.Y, outlet.Z)) ? ScoopTrouble.None : ScoopTrouble.NoFlume;
    }

    /// <summary>
    /// Richtung beim Setzen: die Achse zu einer Welle daneben, der Ausguss über eine Rinne, die schon dasteht. Ohne beides schaut man beim Setzen
    /// an der Achse entlang auf das Rad, und es gießt zum Spieler hin aus.
    /// </summary>
    public static ushort ScoopFor(IBlockAccess world, BlockPos pos, int look)
    {
        ushort best = 0;
        int most = -1;
        foreach (int turn in (int[])[2, 0, 1, 3])
        {
            ushort id = Facings.Make(BlockIds.ScoopWheel, look + turn);
            var outlet = ScoopOutlet(pos, id);
            ushort there = world.GetBlock(outlet.X, outlet.Y, outlet.Z);
            int points = (ShaftBeside(world, pos, id) ? 4 : 0) + (IsFlume(there) ? 2 : 0) + (Rotors.IsFree(there) || IsFlume(there) ? 1 : 0);
            if (points <= most) continue;
            (best, most) = (id, points);
        }
        return best;
    }

    /// <summary>Sitzt an einem Ende der Welle dieses Blocks schon ein Teil, das greift?</summary>
    private static bool ShaftBeside(IBlockAccess world, BlockPos pos, ushort id)
    {
        for (int d = 0; d < 6; d++)
        {
            var n = PowerNet.Step(pos, d);
            if (PowerNet.Links(id, d, world.GetBlock(n.X, n.Y, n.Z))) return true;
        }
        return false;
    }

    /// <summary>
    /// Welche Schöpftöpfe zwischen den Drehungen <paramref name="from"/> und <paramref name="to"/> (Bogenmaß um den Pfeil +X oder +Z) ins Wasser tauchen
    /// oder daraus auftauchen, wie <see cref="WaterWheels.Crossings"/> bei den Schaufeln.
    /// </summary>
    public static void ScoopCrossings(IBlockAccess world, BlockPos hub, ushort id, double from, double to, Action<double, double, double, bool> hit)
    {
        int axis = ScoopRotor(id).Axis;
        var (dx, dz) = Facings.Dir(Facings.Of(id));
        const double r = Meshing.Models.ScoopPotAt / 16, front = Meshing.Models.ScoopPotOut / 16;
        for (int k = 0; k < ScoopPots; k++)
        {
            var (xa, ya, za) = Pot(k, from);
            var (xb, yb, zb) = Pot(k, to);
            bool wetA = WaterWheels.Wet(world, xa, ya, za, out double surfaceA), wetB = WaterWheels.Wet(world, xb, yb, zb, out double surfaceB);
            if (wetA != wetB) hit(xb, wetB ? surfaceB : surfaceA, zb, wetB);
        }

        (double, double, double) Pot(int k, double spin)
        {
            var (across, up) = System.Math.SinCos(System.Math.Tau * k / ScoopPots + spin);
            return (hub.X + 0.5 + dx * front - (axis == 0 ? 0 : across * r), hub.Y + 0.5 + up * r, hub.Z + 0.5 + dz * front + (axis == 0 ? across * r : 0));
        }
    }

    // ---------------- Holzrinne ----------------

    /// <summary>Liter je Minute, die in jeder Rinne versickern; dafür hält sie die Äcker im Umkreis von so vielen Blöcken feucht.</summary>
    public const double FlumeUse = 2.5;
    public const int FlumeRadius = 2;

    public static bool IsFlume(ushort id) => id >= BlockIds.Flume && id < BlockIds.FlumeEnd;

    public static bool IsWetFlume(ushort id) => id >= BlockIds.FlumeWet && id < BlockIds.FlumeEnd;

    /// <summary>Wohin das Wasser in dieser Rinne läuft (Blickrichtung 0–3).</summary>
    public static int FlumeFlow(ushort id) => id - BlockIds.FlumeWet & 3;

    /// <summary>
    /// Wohin Wasser von diesem Feld aus noch läuft, obwohl das Ziel nicht direkt daneben liegt: vom Schöpfrad in die Rinne schräg darüber und
    /// von einer Rinne zurück zu den Rädern, die in sie gießen (damit alle Räder einer Leitung zusammen zählen).
    /// </summary>
    public static IEnumerable<BlockPos> WaterJumps(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (IsScoop(id))
        {
            var outlet = ScoopOutlet(pos, id);
            if (IsFlume(world.GetBlock(outlet.X, outlet.Y, outlet.Z))) yield return outlet;
        }
        else if (IsFlume(id))
            for (int f = 0; f < 4; f++)
                if (ScoopBeside(world.GetBlock, pos, f) is { } hub) yield return hub;
    }

    /// <summary>Die Nabe des Schöpfrads, das von der Seite <paramref name="side"/> (Blickrichtung 0–3) in die Rinne an dieser Stelle gießt, oder null.</summary>
    private static BlockPos? ScoopBeside(Func<int, int, int, ushort> at, BlockPos flume, int side)
    {
        var (dx, dz) = Facings.Dir(side);
        var hub = flume.Offset(dx, -1, dz);
        ushort id = at(hub.X, hub.Y, hub.Z);
        return IsScoop(id) && Facings.Of(id) == ((side + 2) & 3) ? hub : null;
    }

    /// <summary>
    /// Was man der Rinne außer ihren Verbindungen (Bits 0–5) noch ansieht: an Bit 6 + Seite ein Kupferrohr, an Bit 12 + Seite ein Schöpfrad, das
    /// hineingießt. <paramref name="neighbor"/> gibt den Block neben der Rinne, Seiten wie <see cref="PowerNet.Dirs"/>.
    /// </summary>
    public static int FlumeLook(Func<int, int, int, ushort> neighbor)
    {
        int mask = 0;
        for (int d = 0; d < 6; d++)
        {
            var (dx, dy, dz) = PowerNet.Dirs[d];
            if (!IsFlume(neighbor(dx, dy, dz)) && WaterNet.Connects(BlockIds.Flume, d, neighbor(dx, dy, dz))) mask |= 1 << (d + 6);
        }
        for (int f = 0; f < 4; f++)
            if (ScoopBeside(neighbor, default, f) is not null) mask |= 1 << (PowerNet.FacingDir(f) + 12);
        return mask;
    }

    /// <summary>Hält eine Rinne mit Wasser den Acker an dieser Stelle feucht (auf gleicher Höhe oder einen Block höher)?</summary>
    public static bool FlumeWaters(IBlockAccess world, BlockPos farmland)
    {
        for (int dy = 0; dy <= 1; dy++)
        for (int dz = -FlumeRadius; dz <= FlumeRadius; dz++)
        for (int dx = -FlumeRadius; dx <= FlumeRadius; dx++)
            if (IsWetFlume(world.GetBlock(farmland.X + dx, farmland.Y + dy, farmland.Z + dz))) return true;
        return false;
    }

    // ---------------- Pochwerk ----------------

    /// <summary>So viel Kraft braucht das Pochwerk, während es etwas zu stoßen hat.</summary>
    public const int StampDemand = 3;

    /// <summary>
    /// Sekunden bei voller Kraft: ein Erzkristall, alles andere (auch Erzklumpen). So viel mehr Brocken als der Handhammer holt es aus einem Kristall, weil auch
    /// der Grus im Trog bleibt (aufgerundet).
    /// </summary>
    public const double CrystalSeconds = 6, StampSeconds = 4, CrystalGain = 1.25;

    public static bool IsStampMill(ushort id) => id >= BlockIds.StampMill && id < BlockIds.StampMillEnd;

    public static bool IsStampTop(ushort id) => id >= BlockIds.StampMillTop && id < BlockIds.StampMillEnd;

    /// <summary>Wo die untere Hälfte steht, zu der dieser Block gehört; nur sie hat Welle und Inhalt.</summary>
    public static BlockPos StampFoot(BlockPos pos, ushort id) => IsStampTop(id) ? pos.Offset(0, -1, 0) : pos;

    /// <summary>
    /// Zerstoßen die Stempel gerade etwas, solange die Welle sich dreht? Nach dem, was der Server vom Trog zeigt (Eingang, Ergebnis): es liegt
    /// etwas darin, das sich zerstoßen lässt, und das Ergebnis hat noch Platz.
    /// </summary>
    public static bool StampWorks(IReadOnlyList<ItemStack>? trough) =>
        trough is { Count: > 1 } && !trough[0].IsEmpty && Mechanics.RecipeFor(ContainerKind.StampMill, trough[0].Id) is { } r && trough[0].Count >= r.InputCount
        && (trough[1].IsEmpty || trough[1].Id == r.Output && trough[1].Count + r.OutputCount <= ItemRegistry.Get(r.Output).MaxStack);

    /// <summary>Richtung beim Setzen: der Trog zum Spieler; liegt quer schon eine Welle, dreht sich die Nockenwelle zu ihr.</summary>
    public static ushort StampFor(IBlockAccess world, BlockPos pos, int look)
    {
        for (int turn = 0; turn < 4; turn++)
        {
            ushort id = Facings.Make(BlockIds.StampMill, look + turn);
            if (ShaftBeside(world, pos, id)) return id;
        }
        return Facings.Make(BlockIds.StampMill, look);
    }

    // ---------------- Beide am Kraftnetz ----------------

    /// <summary>Hängt der Block an der Welle (Schöpfrad, untere Hälfte des Pochwerks)?</summary>
    public static bool HasWorksShaft(ushort id) => IsScoop(id) || IsStampMill(id) && !IsStampTop(id);

    /// <summary>
    /// Anschlüsse der Welle: beim Schöpfrad vorn und hinten, beim Pochwerk quer (rechts und links), immer an beiden Enden, damit mehrere
    /// hintereinander an einer Achse stehen können. 0 für alles andere.
    /// </summary>
    public static int WorksPorts(ushort id) =>
        IsScoop(id) ? 0b11 << (PowerNet.FacingDir(Facings.Of(id)) & ~1)
        : HasWorksShaft(id) ? 0b11 << PowerNet.HammerShaftDir(id) : 0;

    public static int WorksDemand(ushort id) => IsScoop(id) ? ScoopDemand : HasWorksShaft(id) ? StampDemand : 0;

    /// <summary>
    /// Die Zeile beim Anschauen: was die Maschine gerade leistet und wie viel Kraft sie braucht. <paramref name="rate"/>: ihre Leistung, wie der
    /// Server sie meldet (1 bei voller Kraft), davon hängt die Wassermenge ab. <paramref name="speed"/>: wie schnell sich ihre Welle im Bild dreht
    /// (Bogenmaß je Sekunde), so viele Schläge sieht und hört man. <paramref name="trough"/>: was im Trog des Pochwerks liegt.
    /// </summary>
    public static string WorksLine(IBlockAccess world, BlockPos pos, ushort id, double rate, double speed, IReadOnlyList<ItemStack>? trough)
    {
        if (!HasWorksShaft(id)) return "";
        string needs = $"braucht {WorksDemand(id)} Kraft";
        if (IsScoop(id))
        {
            if (ScoopCheck(world, pos, id, out _) != ScoopTrouble.None) return char.ToUpper(needs[0]) + needs[1..]; // was fehlt, sagt WorksInfo
            return speed <= 0 ? $"Die Welle steht · {needs}" : $"Schöpft {ScoopFlow * rate:0.#} l/min · {needs}";
        }
        if (speed <= 0) return $"Die Welle steht · {needs}";
        string beat = $"{StampMotion.StrikesPerSecond(speed):0.0} Schläge je Sekunde · {needs}";
        return StampWorks(trough) ? beat : (trough is { Count: > 1 } && !trough[0].IsEmpty ? "Der Trog ist voll" : "Der Trog ist leer") + " · " + beat;
    }

    private static string? WorksInfo(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (IsScoop(id))
            return ScoopCheck(world, pos, id, out var at) switch
            {
                ScoopTrouble.Blocked => $"Steht still: bei {at.X} {at.Y} {at.Z} ist etwas im Weg",
                ScoopTrouble.Dry => "Schöpft nicht: unter der Nabe ist kein Wasser",
                ScoopTrouble.NoFlume => $"Oben fehlt eine Holzrinne: im {Facings.Name(Facings.Of(id))} neben dem Rad, einen Block höher als die Nabe",
                _ => null, // was es fördert, steht in WorksLine
            };
        return IsWetFlume(id) ? $"Führt Wasser · hält Äcker im Umkreis von {FlumeRadius} Blöcken feucht" : id == BlockIds.Flume ? "Trocken" : null;
    }
}

/// <summary>
/// Bewegung des Pochwerks. Auf der Nockenwelle sitzen für jeden der <see cref="Stamps"/> Stempel <see cref="Cams"/> Nocken einander gegenüber, von
/// Stempel zu Stempel um 60 Grad versetzt: so fällt immer nur einer, sechs Schläge je Umdrehung. Eine Nocke greift von vorn unter den Daumen
/// des Stempels und hebt ihn, bis sie nach hinten abgleitet; dann fällt er. Server, Zeichner und Klang rechnen hiermit.
/// </summary>
public static class StampMotion
{
    public const int Stamps = 3, Cams = 2, Strikes = Stamps * Cams;

    /// <summary>
    /// Maße in Pixeln ab der Wellenmitte: Länge und halbe Dicke der Nocken, und von wo bis wo der Daumen des Stempels über ihnen hängt.
    /// </summary>
    public const float CamReach = 5.2f, CamHalf = 0.8f, TappetFrom = 2.7f, TappetTo = 4.5f;

    /// <summary>
    /// Neigung der Nocke (Grad über der Waagerechten), bei der sie den Daumen fasst, bei der er am höchsten steht und bei der sie abgleitet.
    /// Dazwischen trägt ihn die Stirn der Nocke, bis auch ihre untere Kante an ihm vorbei ist.
    /// </summary>
    public const float GrabsAt = -58.7f, TopAt = 50.5f, SlipsAt = 67.7f;

    /// <summary>Winkel zwischen zwei Nocken eines Stempels, und der Anteil daran, in dem er fällt.</summary>
    public const float Pitch = 360f / Cams, FallShare = 0.08f;

    private const float RiseShare = (SlipsAt - GrabsAt) / Pitch;

    /// <summary>Höhe des Daumens über der Wellenmitte (Pixel), wenn die Nocke unter diesem Winkel steht.</summary>
    private static float Contact(float degrees)
    {
        var (sin, cos) = System.MathF.SinCos(degrees * System.MathF.PI / 180);
        float under = degrees <= 0 ? TappetFrom : System.Math.Min(TappetTo, CamReach * cos - CamHalf * sin);
        return under * sin / cos + CamHalf / cos;
    }

    /// <summary>Unterkante des Daumens über der Wellenmitte in Ruhe, und wie hoch ein Stempel gehoben wird (Pixel).</summary>
    public static readonly float Rest = Contact(GrabsAt), Height = Contact(TopAt) - Rest;

    /// <summary>Winkel (Grad), um den die Nocken dieses Stempels auf der Welle versetzt sind; bei Wellenwinkel 0 stehen sie so.</summary>
    public static float CamAngle(int stamp, int cam) => GrabsAt + stamp * (Pitch / Stamps) + cam * Pitch;

    /// <summary>Wie weit die Welle für diesen Stempel in ihrer Nocken-Periode ist (0 bis 1).</summary>
    private static float Phase(float shaftAngle, int stamp)
    {
        float p = shaftAngle * Cams / (2 * System.MathF.PI) + (float)stamp / Stamps;
        return p - System.MathF.Floor(p);
    }

    /// <summary>Wie hoch der Stempel bei diesem Wellenwinkel (Bogenmaß) gehoben ist (Pixel, 0 steht im Trog).</summary>
    public static float Lift(float shaftAngle, int stamp)
    {
        float p = Phase(shaftAngle, stamp);
        if (p < RiseShare) return Contact(System.Math.Min(GrabsAt + p * Pitch, TopAt)) - Rest;
        float t = (p - RiseShare) / FallShare;
        return t < 1 ? Height * (1 - t * t) : 0; // fällt beschleunigt
    }

    /// <summary>Schläge je Sekunde bei dieser Wellendrehzahl (Bogenmaß je Sekunde).</summary>
    public static double StrikesPerSecond(double speed) => System.Math.Max(0, speed) * Strikes / (2 * System.Math.PI);

    /// <summary>
    /// Der wievielte Aufschlag dieses Stempels liegt hinter diesem Wellenwinkel (nach zwei Umdrehungen von vorn): die Zahl springt genau dann, wenn
    /// er im Trog aufschlägt.
    /// </summary>
    public static int Beat(float shaftAngle, int stamp)
    {
        int n = (int)System.MathF.Floor(shaftAngle * Cams / (2 * System.MathF.PI) + (float)stamp / Stamps - (RiseShare + FallShare));
        return (n % (2 * Cams) + 2 * Cams) % (2 * Cams);
    }
}
