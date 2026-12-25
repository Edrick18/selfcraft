using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Räume heizen und kühlen, bevor es Dampf und Strom gibt (Wunsch des Nutzers): Jedes Feuer wärmt die Luft eines geschlossenen Raums, Eis
/// kühlt sie. Gerechnet wird mit der Raumgröße des Klimageräts (<see cref="Estate.RoomSize"/>): Je größer der Raum, desto weniger Grad schafft
/// dieselbe Feuerstelle. Heizkörper (<see cref="Steam"/>) und Klimagerät (<see cref="Estate"/>) setzen darauf auf. Dazu, wie die Sonne einen
/// Vorrat erwärmt. Werte vorläufig.
/// </summary>
public static class RoomHeat
{
    /// <summary>So warm macht ein Feuer einen Raum höchstens (dann lässt man es kleiner brennen), und so kalt wird er mit Eis.</summary>
    public const double FireTarget = 22, IceTarget = 1;

    /// <summary>Leistung je Feuer, in derselben Einheit wie beim Klimagerät (Watt).</summary>
    public const double CampfireWatts = 60, OvenWatts = 80, KilnWatts = 120, BoilerWatts = 200;

    /// <summary>Kühlleistung eines Fasses und eines Eimers (<see cref="IceVessels"/>) mit Eis oder Schnee darin, gleich wie voll. Wasser allein kühlt nicht.</summary>
    public const double IceWatts = 60, BucketWatts = 25;

    /// <summary>So viele Spielstunden hält ein Eisklumpen im Fass, das mit voller Leistung kühlt; muss es weniger leisten, entsprechend länger.</summary>
    public const double IceHours = 1;

    /// <summary>Glut wärmt nur noch mit diesem Anteil.</summary>
    public const double EmberShare = 0.4;

    /// <summary>So viele Grad je Sekunde ändert sich die Luft, während ein Feuer oder Eis wirkt; danach geht sie mit <see cref="Estate.DriftRate"/> zurück.</summary>
    public const double Rate = 0.15;

    /// <summary>Kann dieser Block überhaupt je einen Raum wärmen (Herde auch kalt: ihrer Glut sieht man nichts an)?</summary>
    public static bool IsHeater(ushort id) => Watts(id) > 0 || Stoves.Is(id);

    /// <summary>Was der Block gerade abgibt, ohne die Glut in Herden. Fackeln, Kerzen und Lampen wärmen keinen Raum.</summary>
    public static double Watts(ushort id)
    {
        if (Stoves.Is(id)) return Stoves.IsLit(id) ? StoveWatts(Stoves.Of(id)!) : 0;
        if (Steam.IsBoiler(id)) return Steam.IsBoilerFront(id) && Modern.IsOn(id) ? BoilerWatts : 0;
        return Facings.Base(id) switch
        {
            BlockIds.CampfireLit or BlockIds.PitKilnLit or BlockIds.PitFire => CampfireWatts,
            BlockIds.CampfireEmbers => CampfireWatts * EmberShare,
            BlockIds.ClayOvenLit => OvenWatts,
            BlockIds.ClayOvenHot => OvenWatts * EmberShare,
            BlockIds.SmelterLit or BlockIds.BloomeryLit or BlockIds.ForgeLit or BlockIds.FineryForgeLit or BlockIds.CementationFurnaceLit or BlockIds.CokeOvenDoorLit
                or BlockIds.CharcoalPitLit => KilnWatts,
            BlockIds.BlastHearthLit or BlockIds.SteamEngineLit => BoilerWatts,
            _ => 0,
        };
    }

    /// <summary>Herde: jede Epoche etwas mehr. Ab der Eisenzeit heizen sie das ganze Haus, egal wie groß (<see cref="StoveKind.HeatsHouse"/>).</summary>
    public static double StoveWatts(StoveKind stove) => stove.HeatsHouse ? 200 : 60 + 15 * stove.Epoch;

    /// <summary>Um so viele Grad ändert diese Leistung die Luft eines Raums mit so vielen freien Blöcken.</summary>
    public static double Degrees(double watts, int cells) => watts / (Estate.WattsPerDegree * Estate.RoomSize(cells));

    /// <summary>
    /// Um so viele Grad wärmen diese Feuer den Raum am Ende, wenn er von selbst <paramref name="natural"/> hätte: höchstens auf
    /// <see cref="FireTarget"/>. Ein Herd, der das Haus heizt (<paramref name="house"/>), bringt ihn auf jeden Fall auf <see cref="Server.Vitals.HeatedHouseMinimum"/>.
    /// </summary>
    public static double HeatGoal(double natural, double watts, int cells, bool house)
    {
        double goal = System.Math.Min(FireTarget, natural + Degrees(watts, cells));
        if (house) goal = System.Math.Max(goal, Server.Vitals.HeatedHouseMinimum);
        return System.Math.Max(0, goal - natural);
    }

    /// <summary>Um so viele Grad kühlt Eis mit dieser Leistung den Raum: höchstens auf <see cref="IceTarget"/>.</summary>
    public static double ChillGoal(double natural, double watts, int cells) =>
        System.Math.Clamp(natural - IceTarget, 0, Degrees(watts, cells));

    /// <summary>
    /// So viele Spielstunden hält ein Eisklumpen in einem Gefäß, das von dieser Kühlung (Grad) den Anteil <paramref name="share"/> trägt: seine Leistung geteilt
    /// durch die aller Gefäße mit Eis im Raum.
    /// </summary>
    public static double MeltHours(double degrees, int cells, double share = 1) =>
        degrees <= 0 ? double.PositiveInfinity : IceHours * IceWatts / (degrees * Estate.WattsPerDegree * Estate.RoomSize(cells) * share);

    /// <summary>Die Luft im Raum: von selbst <paramref name="natural"/>, dazu Wärme der Feuer und Kälte des Eises (beide ab null).</summary>
    public static double Air(double natural, double heat, double chill)
    {
        double t = natural < FireTarget ? System.Math.Min(FireTarget, natural + heat) : natural;
        return t > IceTarget ? System.Math.Max(IceTarget, t - chill) : t;
    }

    // ---------------- Sonne auf dem Vorrat ----------------

    /// <summary>Tageslicht (0–15) an einem Vorrat: 15 unter freiem Himmel, für jeden Block Weg dorthin eins weniger. Weiter als acht Blöcke wird nicht gesucht.</summary>
    public static int SunAt(IBlockAccess world, BlockPos pos)
    {
        const int most = 8;
        if (Rooms.SeesSky(world, pos)) return 15;
        var seen = new HashSet<BlockPos> { pos };
        var edge = new List<BlockPos> { pos };
        for (int far = 1; far <= most && edge.Count > 0; far++)
        {
            var next = new List<BlockPos>();
            foreach (var p in edge)
                for (int d = 0; d < 6; d++)
                {
                    var n = PowerNet.Step(p, d);
                    if (!WorldConstants.IsInsideHeight(n.Y) || !seen.Add(n)) continue;
                    ushort id = world.GetBlock(n.X, n.Y, n.Z);
                    if (BlockRegistry.IsOpaque(id) || Doors.IsDoor(id) && Rooms.IsWall(id)) continue;
                    if (Rooms.SeesSky(world, n)) return 15 - far;
                    next.Add(n);
                }
            edge = next;
        }
        return 0;
    }

    /// <summary>
    /// Um so viele Grad wärmt die Sonne einen Vorrat (Vintage Story): Erst helles Licht zählt (über der Hälfte), im offenen Keller und unter Glas am
    /// meisten, im dunklen Keller gar nicht. <paramref name="sun"/> ist das Tageslicht dort (<see cref="SunAt"/>).
    /// </summary>
    public static double SunWarmth(int sun, RoomInfo room)
    {
        double bright = System.Math.Clamp(sun * 22 / 15.0 - 11, 0, 10); // dort hat der freie Himmel 22 Stufen
        double weight = 0.1 + (room.IsCellar ? 0.3 * room.SoilWeight + 1.75 * room.SkylightShare
            : room.IsRoom ? 1.25 * room.SkylightShare
            : sun >= 15 ? 0.5 : 0);
        return bright * System.Math.Min(1.5, weight);
    }
}
