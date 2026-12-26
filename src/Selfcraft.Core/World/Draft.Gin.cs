using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Göpel, zwei Blöcke hoch: unten das Gestell mit der Welle (die erste Kennung ist der Gegenstand), dahinter dasselbe Gestell, während das
    /// Tier mit 1 bis <see cref="Draft.GinMaxForce"/> Kraft zieht, und zuletzt der Kopf mit Zahnkranz und Zugbaum.
    /// </summary>
    public const ushort Gin = Draft.GinBlocks, GinPulling = Gin + 4, GinTop = GinPulling + Draft.GinMaxForce, GinEnd = GinTop + 1;
}

/// <summary>Was am Göpel gerade ist. Es steht in der Blockkennung, damit Server und Spiel aus denselben Blöcken dasselbe Tempo rechnen.</summary>
public enum GinState : byte
{
    Empty,  // kein Tier angespannt
    Rests,  // das Tier steht: Niemand braucht Kraft, oder es ist noch unterwegs zum Zugbaum
    Hungry, // es hat nichts mehr im Bauch und kommt an kein Futter
    Braked, // im Netz ist eine Bremse angezogen
    Pulls,
}

/// <summary>
/// Göpel: Ein Tier im Halfter geht im Kreis und dreht mit dem Zugbaum einen Zahnkranz; zwei Räder darin treiben die Welle in der Mitte. Die Welle geht
/// senkrecht durch und nimmt oben und unten Anschlüsse auf: So bleibt der Weg des Tiers frei, die Achse läuft über seinem Rücken oder unter seinen
/// Füßen davon. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static partial class Draft
{
    private static ModernKind[] GinKinds =>
    [
        new(BlockIds.Gin, "horse_gin", "Göpel")
        {
            Extra = BlockIds.GinEnd - BlockIds.Gin, Hardness = 2f, Material = BlockMaterial.Wood, Tile = GinTiles + GinWood,
            Box = n => n < BlockIds.GinTop - BlockIds.Gin ? ((byte)1, (byte)0, (byte)1, (byte)15, (byte)16, (byte)15) : ((byte)1, (byte)0, (byte)1, (byte)15, (byte)15, (byte)15),
        },
    ];

    /// <summary>
    /// Kacheln (ab <see cref="GinTiles"/>): Balken und ihre Stirn, helles Holz der Zähne, Bronze, Leder mit Naht, Feldstein des Sockels und Seil.
    /// </summary>
    public const int GinWood = 0, GinWoodEnd = 1, GinPeg = 2, GinBronze = 3, GinLeather = 4, GinStone = 5, GinRope = 6;

    // ---------------- Kennungen ----------------

    /// <summary>So viel Kraft passt in die Kennung; das stärkste Tier gibt weniger (<see cref="Strength"/>).</summary>
    public const int GinMaxForce = 8;

    public static bool IsGin(ushort id) => id >= BlockIds.Gin && id < BlockIds.GinEnd;

    public static bool IsGinTop(ushort id) => id == BlockIds.GinTop;

    /// <summary>Das Gestell unten: die Quelle im Kraftnetz.</summary>
    public static bool IsGinFoot(ushort id) => IsGin(id) && !IsGinTop(id);

    /// <summary>Wo das Gestell steht, zu dem dieser Block gehört.</summary>
    public static BlockPos GinFoot(BlockPos pos, ushort id) => IsGinTop(id) ? pos.Offset(0, -1, 0) : pos;

    public static GinState GinStateOf(ushort id) => !IsGinFoot(id) ? GinState.Empty : id >= BlockIds.GinPulling ? GinState.Pulls : (GinState)(id - BlockIds.Gin);

    public static ushort GinBlock(GinState state, int force = 0) => state == GinState.Pulls
        ? (ushort)(BlockIds.GinPulling + System.Math.Clamp(force, 1, GinMaxForce) - 1) : (ushort)(BlockIds.Gin + (int)state);

    /// <summary>So viel Kraft gibt der Göpel gerade: Steht das Tier, gibt er keine.</summary>
    public static int GinForce(ushort id) => GinStateOf(id) == GinState.Pulls ? id - BlockIds.GinPulling + 1 : 0;

    // ---------------- Laufkreis ----------------

    /// <summary>
    /// Halbmesser des Laufkreises in Blöcken, von der Mitte der Säule bis zur Mitte des Tiers. Mit 2,9 bleibt auch ein Rind (1,1 breit) auf einem Platz
    /// von 7 × 7 Blöcken; bei 3 stieße es schon an den Block dahinter.
    /// </summary>
    public const double GinRadius = 2.9;

    /// <summary>So viele Blöcke reicht der Platz von der Säule nach jeder Seite; nur die acht Felder rings um die Säule betritt das Tier nicht.</summary>
    public const int GinReach = 3, GinSize = 2 * GinReach + 1;

    /// <summary>
    /// Das erste Feld, das den Laufkreis stört, oder null: Der Boden muss ringsum eben und fest sein, in Tierhöhe darf nichts stehen, und in Höhe des
    /// Zugbaums auch über der Mitte nichts.
    /// </summary>
    public static (BlockPos At, bool Hole)? GinObstruction(IBlockAccess world, BlockPos foot)
    {
        for (int ring = 1; ring <= GinReach; ring++)
        for (int dz = -ring; dz <= ring; dz++)
        for (int dx = -ring; dx <= ring; dx++)
        {
            if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != ring) continue;
            var p = foot.Offset(dx, 0, dz);
            if (InWay(world, p.Offset(0, 1, 0))) return (p.Offset(0, 1, 0), false);
            if (ring == 1) continue; // neben der Säule darf ein Trog stehen
            if (InWay(world, p)) return (p, false);
            if (!Holds(world, p.Offset(0, -1, 0))) return (p.Offset(0, -1, 0), true);
        }
        return null;
    }

    /// <summary>Achsen, Rohre und Lampen stören nicht: Über sie steigt das Tier hinweg (<see cref="Entities.EntityBody.Tethered"/>), sonst stünden alte Göpel still.</summary>
    private static bool InWay(IBlockAccess w, BlockPos p) => w.GetBlock(p.X, p.Y, p.Z) is var id && (BlockRegistry.IsLiquid(id)
        || BlockRegistry.IsSolid(id) && Chiseled.SolidIn(w, p.X, p.Y, p.Z, p.X, p.Y, p.Z, p.X + 1, p.Y + 1, p.Z + 1));

    private static bool Holds(IBlockAccess w, BlockPos p) => Chiseled.SolidIn(w, p.X, p.Y, p.Z, p.X + 0.1, p.Y + 0.9, p.Z + 0.1, p.X + 0.9, p.Y + 1, p.Z + 0.9);

    /// <summary>Steht so nah ein anderer Göpel, dass sich die Tiere ins Gehege kämen?</summary>
    public static bool GinTooClose(IBlockAccess world, BlockPos foot)
    {
        for (int y = -2; y <= 2; y++)
        for (int z = 1 - GinSize; z < GinSize; z++)
        for (int x = 1 - GinSize; x < GinSize; x++)
            if ((x, y, z) != (0, 0, 0) && IsGinFoot(world.GetBlock(foot.X + x, foot.Y + y, foot.Z + z))) return true;
        return false;
    }

    /// <summary>Die Stelle auf dem Laufkreis bei diesem Winkel (Bogenmaß, 0 ist Osten, es geht über Süden herum).</summary>
    public static Vec3d GinSpot(BlockPos foot, double angle) =>
        new(foot.X + 0.5 + GinRadius * System.Math.Cos(angle), foot.Y, foot.Z + 0.5 + GinRadius * System.Math.Sin(angle));

    /// <summary>In welchem Winkel und wie weit weg von der Mitte der Säule etwas steht.</summary>
    public static (double Angle, double Radius) GinPolar(BlockPos foot, Vec3d at)
    {
        double x = at.X - foot.X - 0.5, z = at.Z - foot.Z - 0.5;
        return (System.Math.Atan2(z, x), System.Math.Sqrt(x * x + z * z));
    }

    // ---------------- Tempo ----------------

    /// <summary>
    /// Der Zahnkranz greift innen in zwei Räder und die in das Rad auf der Welle: Die dreht dadurch dreimal so schnell wie der Zugbaum und
    /// andersherum. Zähne von Kranz, Zwischenrädern und Wellenrad.
    /// </summary>
    public const int GinRingTeeth = 24, GinPlanetTeeth = 8, GinSunTeeth = 8, GinGear = GinRingTeeth / GinSunTeeth;

    /// <summary>So schnell geht das Tier höchstens (Blöcke je Sekunde), etwas langsamer als beim Umherziehen.</summary>
    public const double GinPace = 1.2;

    /// <summary>Drehzahl der Welle, wenn das Tier nicht überlastet ist (Bogenmaß je Sekunde): gut 1,2, wie ein kleines Wasserrad.</summary>
    public const float GinSpin = (float)(GinPace / GinRadius * GinGear);

    /// <summary>
    /// Wie schnell der Zugbaum zu einer Welle mit dieser Drehzahl herumgeht (Bogenmaß je Sekunde). Treibt etwas anderes die Welle schneller, läuft sie
    /// ihm in ihrem Freilauf davon, und das Tier geht sein Tempo weiter.
    /// </summary>
    public static double GinTurn(float shaft) => System.Math.Min(System.Math.Abs(shaft), GinSpin) / GinGear;

    /// <summary>
    /// Drehsinn eines Netzes mit Göpel: Ohne Wasserrad, das den Sinn vorgibt (<see cref="WaterWheels.FollowStream"/>), bestimmt ihn der Göpel mit
    /// der kleinsten Lage, und zwar so, dass sein Tier von oben gesehen rechtsherum geht. Sonst hinge er davon ab, von wo aus ein Netz gezählt wird,
    /// und Server und Spiel könnten sich widersprechen. +1 heißt: Die Welle dreht um den Pfeil nach oben, das Tier geht mit wachsendem Winkel.
    /// </summary>
    public static void FollowGins(IBlockAccess world, IReadOnlyList<BlockPos> net, Dictionary<BlockPos, int> turning)
    {
        BlockPos? first = null;
        foreach (var p in net)
        {
            ushort id = world.GetBlock(p.X, p.Y, p.Z);
            if (Rotors.State(id).IsWater && Rotors.Power(world, p, id) > 0) return;
            if (IsGinFoot(id) && (first is not { } f || (p.X, p.Z, p.Y).CompareTo((f.X, f.Z, f.Y)) < 0)) first = p;
        }
        if (first is not { } lead || turning.GetValueOrDefault(lead, 1) > 0) return;
        foreach (var p in turning.Keys.ToList()) turning[p] = -turning[p];
    }

    // ---------------- Futter ----------------

    /// <summary>
    /// So viele Portionen verbraucht ein Tier in einer Spielstunde am Zugbaum. Mit 0,5 reicht ein Trog mit 64 Getreide gut fünf Tage, wenn es Tag und
    /// Nacht zieht; steht es, verbraucht es nichts.
    /// </summary>
    public const double GinAppetite = 0.5;

    /// <summary>So weit reckt es im Vorbeigehen den Hals nach dem Futter: bis zu einem Trog neben der Säule oder gleich außen am Platz (Blöcke).</summary>
    public const double GinFeedReach = 2;

    /// <summary>Kommt ein Tier auf dem Laufkreis an diesem Futter vorbei?</summary>
    public static bool GinPasses(BlockPos foot, Vec3d food) =>
        System.Math.Abs(food.Y - foot.Y) < 1.5 && System.Math.Abs(GinPolar(foot, food).Radius - GinRadius) < GinFeedReach - 0.05;

    // ---------------- Anschauen ----------------

    /// <summary>
    /// So steht es am Göpel und am Tier, wenn es nichts mehr im Bauch hat. Daneben kann „gut genährt“ stehen: Das ist, wie viel Fleisch und Fett es
    /// angesetzt hat, nicht, ob es gerade satt ist.
    /// </summary>
    public const string GinHungry = "Steht still: braucht Futter";

    /// <summary>Kurz für eine Antwort im Chat und die Zeile am Blickziel, was den Laufkreis stört.</summary>
    public static string GinTrouble((BlockPos At, bool Hole) t) => t.Hole
        ? $"bei {t.At.X} {t.At.Y} {t.At.Z} fehlt der Boden" : $"bei {t.At.X} {t.At.Y} {t.At.Z} ist etwas im Weg";

    private static string? GinInfo(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (!IsGin(id)) return null;
        var foot = GinFoot(pos, id);
        ushort at = world.GetBlock(foot.X, foot.Y, foot.Z);
        var state = GinStateOf(at);
        if (GinObstruction(world, foot) is { } trouble)
            return (state == GinState.Empty ? "Kein Platz für das Tier: " : "Steht still: ") + GinTrouble(trouble);
        return state switch
        {
            GinState.Empty => "Kein Tier angespannt",
            GinState.Rests => "Ruht: Es gibt nichts zu tun",
            GinState.Hungry => GinHungry,
            GinState.Braked => "Steht still: Die Bremse ist angezogen",
            _ => $"Gibt {GinForce(at)} Kraft",
        };
    }
}
