using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

// Pflug und Karren hinter dem Tier: Regeln und Zahlen für Server, Bild und Lexikon (vorläufig, Entwurf von Claude)
public static partial class Draft
{
    /// <summary>So viele Felder hält die Schar des Hakenpflugs (die Bronzehacke 280).</summary>
    public const int PlowUses = 700;

    /// <summary>Wie breit die Bahn ist: Das Rind reißt zwei Felder nebeneinander auf, die Kleinen eines.</summary>
    public static int PlowRows(EntityKind kind) => kind == EntityKind.Cattle ? 2 : 1;

    /// <summary>
    /// So schnell zieht das Tier den Pflug durch den Boden (Blöcke je Sekunde). Das Rind geht langsamer als ein Mensch und schafft doch das
    /// Anderthalbfache der Hacke (bei gedrückter Taste gut vier Felder je Sekunde); die Kleinen gehen so schnell wie der, der sie führt.
    /// </summary>
    public static double PlowSpeed(EntityKind kind, byte variant) => kind != EntityKind.Cattle ? 4.3 : variant == Livestock.Male ? 4.0 : 3.6;

    /// <summary>Tempo mit angehobener Schar, auf dem Weg zum Feld.</summary>
    public const double RaisedSpeed = 4.3;

    /// <summary>So weit hinter der Mitte des Tiers endet sein Rumpf, geht die Schar im Boden, und so weit dahinter geht der Pflüger.</summary>
    public static double RumpBehind(double halfWidth) => halfWidth * 1.6;
    public static double ShareBehind(double halfWidth) => RumpBehind(halfWidth) + 1.25;
    public static double PlowmanBehind(double halfWidth) => ShareBehind(halfWidth) + 1.7;

    /// <summary>So weit hinter der Mitte des Tiers rollt der Karren: Seine Deichsel reicht 1,2 Blöcke vor seine Mitte.</summary>
    public static double CartBehind(double halfWidth) => RumpBehind(halfWidth) + 0.3 + 1.2;

    /// <summary>Weiter als so viel Grad schräg zum Tier zieht der Pflug keine Furche; das Gespann dreht höchstens so schnell (Grad je Sekunde).</summary>
    public const double PlowAskew = 35, TurnRate = 140;

    /// <summary>So nah (Grad) am Blick nach Norden, Osten, Süden oder Westen geht das Gespann schnurgerade an den Blöcken entlang.</summary>
    public const double StraightWithin = 10;

    /// <summary>
    /// Der Pflug läuft dem Tier nach: Seine Richtung holt die des Tiers ein, während es geht (auf jedem Block gut die Hälfte des Rests), und
    /// steht nie quer davor. Server und Bild rechnen damit gleich.
    /// </summary>
    public static double Trail(double heading, double animalYaw, double moved)
    {
        double off = WrapAngle(animalYaw - heading) * System.Math.Exp(-System.Math.Max(0, moved) * 0.9);
        return animalYaw - System.Math.Clamp(off, -1.25, 1.25);
    }

    /// <summary>
    /// So schnell kommt der Pflüger höchstens voran (Blöcke je Sekunde): im Takt des Tiers, das ihm am Sterz den Schritt vorgibt. Ist es nach dem
    /// Wenden noch nicht wieder vor ihm (<paramref name="animal"/> von ihm aus gesehen), wartet er fast, bis es herum ist. Mit angehobener Schar
    /// (<paramref name="raised"/>) geht es zügig wie zu Fuß.
    /// </summary>
    public static double PlowmanSpeed(EntityKind kind, byte variant, Vec3d animal, double yaw, bool raised = false)
    {
        const double Waiting = 0.9;
        var look = Ahead(yaw);
        double ahead = animal.X * look.X + animal.Z * look.Z, lead = PlowmanBehind(Creatures.Get(kind).HalfWidth);
        return Waiting + ((raised ? RaisedSpeed : PlowSpeed(kind, variant)) - Waiting) * System.Math.Clamp((ahead / lead - 0.55) / 0.4, 0, 1);
    }

    /// <summary>Winkel auf −π bis π gebracht.</summary>
    public static double WrapAngle(double a) => a - 2 * System.Math.PI * System.Math.Round(a / (2 * System.Math.PI));

    /// <summary>Was in dieser Richtung vorn ist (0 = −Z), waagerecht.</summary>
    public static Vec3d Ahead(double yaw) => new(-System.Math.Sin(yaw), 0, -System.Math.Cos(yaw));

    /// <summary>
    /// Was der Pflug mit unterpflügt, geht nach und nach in den Boden wie Dünger: die Grasnarbe und was darauf stand. Nackte Erde bringt nichts,
    /// und die Hacke kratzt den Bewuchs nur weg.
    /// </summary>
    public static SoilNutrients PlowedUnder(ushort ground, ushort above)
    {
        var n = new SoilNutrients(0, 0, 0);
        if (Soil.IsGrass(ground) || BlockIds.ClimateTier(ground) >= 0) n = Turf;
        return BlockRegistry.Get(above).Render == RenderKind.Plant ? new(n.N + Weeds.N, n.P + Weeds.P, n.K + Weeds.K) : n;
    }

    /// <summary>Vorrat aus der Grasnarbe und aus hohem Gras, Blumen oder Kraut darauf (Mist gibt 20 Stickstoff).</summary>
    public static readonly SoilNutrients Turf = new(8, 3, 3), Weeds = new(4, 2, 2);
}
