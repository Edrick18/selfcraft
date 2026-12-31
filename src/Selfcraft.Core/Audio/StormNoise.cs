using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Was das Wetter am Haus und über dem Land klingen lässt: Regen an der Scheibe, Gebälk im Wind, das Grollen eines Gewitters und wie ferner Donner
/// klingt. Reine Regeln über Wetter und Blöcke; das Spiel (<c>StormVoices</c>) würfelt danach und spielt. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class StormNoise
{
    private static double Ramp(double x, double from, double to) => System.Math.Clamp((x - from) / (to - from), 0, 1);

    // ---------------- Regen an der Scheibe ----------------

    /// <summary>So weit hört man den Regen an einer Scheibe (Blöcke), so viele Scheiben klingen zugleich, und so weit liegen sie auseinander.</summary>
    public const int PaneReach = 6, MostPanes = 2;
    private const double PaneGap = 3;

    /// <summary>
    /// Scheiben in der Nähe, an die der Regen schlägt, nahe zuerst: Sie haben den Himmel über sich oder auf einer Seite; unter einem Dachüberstand von
    /// einem Block treibt der Wind ihn noch heran. Ein Fenster im Innern bleibt still, ein Fenster aus vielen Scheiben zählt einmal.
    /// </summary>
    public static List<Vec3d> Panes(IBlockAccess world, BlockPos head)
    {
        var found = new List<(double Distance, Vec3d At)>();
        for (int dy = -3; dy <= PaneReach; dy++)
        for (int dz = -PaneReach; dz <= PaneReach; dz++)
        for (int dx = -PaneReach; dx <= PaneReach; dx++)
        {
            double far = System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (far > PaneReach || !Glazing.IsGlass(world.GetBlock(head.X + dx, head.Y + dy, head.Z + dz))) continue;
            var pane = new BlockPos(head.X + dx, head.Y + dy, head.Z + dz);
            if (Wet(world, pane)) found.Add((far, pane.Center));
        }
        found.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        var panes = new List<Vec3d>();
        foreach (var (_, at) in found)
        {
            if (panes.Exists(p => (p - at).Length < PaneGap)) continue;
            panes.Add(at);
            if (panes.Count == MostPanes) break;
        }
        return panes;
    }

    private static bool Wet(IBlockAccess world, BlockPos pane)
    {
        if (Weather.UnderSky(world, pane.X, pane.Y, pane.Z)) return true;
        foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            for (int k = 1; k <= 2; k++)
            {
                if (Weather.StopsRain(world.GetBlock(pane.X + k * dx, pane.Y, pane.Z + k * dz))) break;
                if (Weather.UnderSky(world, pane.X + k * dx, pane.Y, pane.Z + k * dz)) return true;
            }
        }
        return false;
    }

    /// <summary>Wie laut Regen dieser Stärke an die Scheibe schlägt, 0 bis 1: Niesel ist kaum zu hören, der Wind treibt ihn kräftiger dagegen.</summary>
    public static float PaneLoud(double rain, double wind) =>
        rain <= 0.02 ? 0 : (float)(Loudness.FromDb(-13 * (1 - System.Math.Min(1, rain))) * (0.7 + 0.3 * Ramp(wind, 0.3, 1.4)));

    // ---------------- Gebälk im Wind ----------------

    /// <summary>Unter dieser Windstärke schweigt das Gebälk.</summary>
    public const double CreakFrom = 1;

    /// <summary>So viele Sekunden liegen im Mittel zwischen zwei Lauten im Gebälk; null: Es schweigt. Im Sturm öfter, nie dauernd.</summary>
    public static double? CreakSeconds(double wind) => wind <= CreakFrom ? null : 65 - 43 * Ramp(wind, CreakFrom, Winds.Most);

    /// <summary>
    /// Eine Stelle im Gebälk des Hauses, in dem man steht: ein verbautes Holz (kein Laub, keine Truhe) über Kopfhöhe. <paramref name="dice"/> (0 bis 1) wählt
    /// eine davon. Null: Man steht nicht unter einem Dach mit Holz, sondern im Freien, unter Bäumen, in der Höhle oder im Steinhaus.
    /// </summary>
    public static Vec3d? Beam(IBlockAccess world, BlockPos head, double dice)
    {
        if (!Roofed(world, head)) return null;
        var beams = new List<BlockPos>();
        for (int dy = 0; dy <= 5; dy++)
        for (int dz = -6; dz <= 6; dz++)
        for (int dx = -6; dx <= 6; dx++)
        {
            ushort id = world.GetBlock(head.X + dx, head.Y + dy, head.Z + dz);
            if (id == BlockIds.Air || Sounds.Ground(id) != SoundGround.Wood || !Weather.StopsRain(id) || !(BlockRegistry.IsSolid(id) || Shapes.Is(id))) continue;
            beams.Add(new BlockPos(head.X + dx, head.Y + dy, head.Z + dz));
        }
        return beams.Count < FewestBeams ? null : beams[System.Math.Min(beams.Count - 1, (int)(dice * beams.Count))].Center;
    }

    /// <summary>Weniger Holz ringsum ist kein Gebälk: ein Baumstamm, ein Tisch.</summary>
    public const int FewestBeams = 12;

    /// <summary>Ein Dach in höchstens acht Blöcken Höhe, nicht aus Laub.</summary>
    private static bool Roofed(IBlockAccess world, BlockPos head)
    {
        for (int k = 1; k <= 8; k++)
            if (world.GetBlock(head.X, head.Y + k, head.Z) is var id && Weather.StopsRain(id)) return !Trees.IsLeaves(id);
        return false;
    }

    // ---------------- Donner ----------------

    /// <summary>
    /// Wie laut es bei Gewitter in der Ferne grollt, 0 bis 1. <paramref name="deep"/> sind die Blöcke über dem Kopf: Das tiefe Grollen dringt durch jedes
    /// Dach, erst im Berg verliert es sich (<see cref="Above"/>).
    /// </summary>
    public static float Rumble(bool thunder, double rain, int deep) => !thunder ? 0 : (float)((0.45 + 0.55 * Ramp(rain, 0.4, 1)) * (1 - 0.35 * Ramp(deep, 0, 1)) * (1 - Ramp(deep, 3, 14)));

    /// <summary>Wie viele Blöcke über dem Kopf den Himmel verdecken, gezählt bis <paramref name="reach"/> Blöcke Höhe.</summary>
    public static int Above(IBlockAccess world, BlockPos head, int reach = 24)
    {
        int n = 0;
        for (int k = 1; k <= reach; k++)
            if (Weather.StopsRain(world.GetBlock(head.X, head.Y + k, head.Z))) n++;
        return n;
    }

    /// <summary>
    /// Wie laut ein Blitz in dieser Entfernung kracht und wie laut er rollt. Die Luft nimmt dem Donner auf dem Weg die Höhen, Hügel und Wolken ziehen
    /// ihn in die Länge: nahe der Knall (<see cref="Sound.Thunder"/>), weit weg nur noch das lange, dumpfe Rollen (<see cref="Sound.ThunderFar"/>),
    /// dazwischen beides.
    /// </summary>
    public static (float Clap, float Roll) Thunder(double distance)
    {
        double loud = System.Math.Clamp(1.25 - distance / 220, 0.3, 1), far = Ramp(distance, 75, 130) * System.Math.PI / 2;
        double tear = 1 - Ramp(distance, TearNear, TearFar);
        double clap = System.Math.Cos(far) * loud * System.Math.Sqrt(1 - tear * tear * System.Math.Pow(10, (TearLevel - Sounds.Level(Sound.Thunder)) / 10));
        double roll = System.Math.Sin(far) * System.Math.Min(1, loud * 1.4) * (1 - Ramp(distance, 400, ThunderReach));
        return (clap < 0.02 ? 0 : (float)clap, roll < 0.02 ? 0 : (float)roll);
    }

    /// <summary>Weiter weg (Blöcke) hört man ein Gewitter nicht mehr, man sieht es nur noch wetterleuchten.</summary>
    public const double ThunderReach = 1600;

    /// <summary>Näher als das reißt es voll, weiter weg als das gar nicht mehr (Blöcke), und so laut ist der Riss (LUFS).</summary>
    private const double TearNear = 20, TearFar = 55, TearLevel = -21;

    /// <summary>
    /// Schlägt der Blitz ganz in der Nähe ein, reißt vor dem Knall hell die Luft auf. Dafür liegen das Zischen (<see cref="Sound.PanHiss"/>) und der Sprung
    /// (<see cref="Sound.QuenchCrack"/>) übereinander, beide etwas tiefer gespielt; der Knall gibt so viel nach, dass alles zusammen nicht lauter ist als er allein.
    /// </summary>
    public static (float Hiss, float Crack) Tear(double distance)
    {
        double near = 1 - Ramp(distance, TearNear, TearFar);
        return ((float)(near * Loudness.FromDb(TearLevel - 3 - Sounds.Level(Sound.PanHiss))), (float)(near * Loudness.FromDb(TearLevel - 3 - Sounds.Level(Sound.QuenchCrack))));
    }

    /// <summary>So viel tiefer laufen Zischen und Sprung, wenn sie den Riss des Blitzes geben.</summary>
    public const float TearHissPitch = 0.8f, TearCrackPitch = 0.8f;

    /// <summary>Näher als das (Blöcke) ist ein Blitz ein Einschlag: Er donnert immer (<see cref="ThunderPace"/>).</summary>
    public const double StrikeNear = TearFar;
}

/// <summary>
/// Es donnert nie zweimal zugleich: Ein Donner rollt 11 bis 20 Sekunden, geblitzt wird viel öfter. Vom Ende des einen bis zum nächsten bleibt es mindestens
/// <see cref="LeastPause"/> still, ein Blitz dazwischen ist nur Wetterleuchten. Ein naher Einschlag donnert immer und löst den ab, der noch rollt.
/// Alle Zahlen vorläufig (Claude).
/// </summary>
public sealed class ThunderPace
{
    /// <summary>
    /// So viele Sekunden schweigt es mindestens, und bis zu so viele kommen gewürfelt dazu. Der nächste Blitz danach lässt im Mittel noch 5 bis 6 auf sich
    /// warten, zusammen sind es rund 20.
    /// </summary>
    public const double LeastPause = 10, MorePause = 9;

    /// <summary>In dieser Zeit (Sekunden) blendet ein naher Einschlag den Donner aus, der noch rollt.</summary>
    public const double Cut = 0.5;

    private double _ends = double.NegativeInfinity, _next = double.NegativeInfinity;

    /// <summary>
    /// Der Schall eines Blitzes aus <paramref name="distance"/> Blöcken kommt zur Zeit <paramref name="now"/> (Sekunden) an: ob er donnert und ob der Donner
    /// davor dafür weichen muss.
    /// </summary>
    public (bool Sounds, bool Cuts) Arrives(double now, double distance) => distance < StormNoise.StrikeNear ? (true, now < _ends) : (now >= _next, false);

    /// <summary>Jetzt donnert es, <paramref name="lasts"/> Sekunden lang; <paramref name="dice"/> (0 bis 1) würfelt die Pause danach.</summary>
    public void Rolls(double now, double lasts, double dice)
    {
        _ends = now + lasts;
        _next = _ends + LeastPause + MorePause * dice;
    }
}
