using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Programme 112–199: Patronen, Bauteile, Läufe und Anbauteile ab der Industrie. Drehbank und Hülsenpresse machen, was genau sein muss, die Fräsmaschine das
/// Feine, das Fertigungszentrum das Haarfeine. Mengen und Zeiten sind Spielwerte, vorläufig (Claude). Neue Programme nur mit neuer Nummer; der Bereich ist voll.
/// </summary>
public static partial class GunMachining
{
    private static readonly ushort Steel = Metals.Ingot(Metal.Steel);

    /// <summary>So viele Patronen lädt die Hülsenpresse in einem Gang; genauso viele sind es auf der Waffenbank.</summary>
    public const int RoundsPerRun = 8;

    /// <summary>So lange braucht die Presse für einen Gang Patronen.</summary>
    public const double LoadSeconds = 6;

    /// <summary>Was in eine Patrone kommt, für einen Gang: leere Hülsen, Zündhütchen, Pulver, Geschosse. Dasselbe gilt auf der Waffenbank.</summary>
    public static (ushort Case, (ushort Item, int Count)[] Parts) Recipe(Ammo a)
    {
        // Industrie treibt mit Schwarzpulver, ab dem Strom das Feinpulver; die langen Patronen brauchen mehr davon
        ushort powder = a.Epoch >= Epoch.Electric ? ItemIds.Propellant : ItemIds.Gunpowder;
        int much = a.Caliber is Caliber.Revolver or Caliber.Pistol ? 3 : a.Caliber is Caliber.Rifle or Caliber.Shell ? 6 : 4;
        ushort shot = a.Pellets > 1 ? ItemIds.LeadShot : a.Caliber == Caliber.Shell ? ItemIds.LeadBall : a.Hard ? ItemIds.HardBullet : ItemIds.LeadBullet;
        return (a.Case, [(ItemIds.PrimerCap, RoundsPerRun), (powder, much), (shot, RoundsPerRun)]);
    }

    private static IEnumerable<MachiningJob> Later()
    {
        // ---------------- Hülsen, Zündhütchen, Geschosse ----------------
        MachiningJob Case(int id, ushort item, int count, float width, params (ushort, int)[] more) =>
            Job(id, item, MachiningOp.Press, MachiningGrade.Shaft, 6, ItemIds.BrassSheet, 1, count, [width], more) with { Swarf = 1 };
        yield return Case(112, ItemIds.RevolverCase, 8, 0.34f);
        yield return Case(113, ItemIds.HeavyCase, 6, 0.42f);
        yield return Case(114, ItemIds.LeverCase, 6, 0.38f);
        yield return Case(115, ItemIds.ShellCase, 6, 0.55f, (ItemIds.Linen, 1));
        yield return Case(116, ItemIds.PistolCase, 10, 0.3f);
        yield return Case(117, ItemIds.RifleCase, 5, 0.36f);
        yield return Case(118, ItemIds.ShortCase, 8, 0.32f);
        yield return Job(119, ItemIds.PrimerCap, MachiningOp.Press, MachiningGrade.Shaft, 5, ItemIds.CopperPlate, 1, 16, [0.2f], (ItemIds.Gunpowder, 1)) with { Swarf = 1 };
        yield return Job(120, ItemIds.LeadBullet, MachiningOp.Press, MachiningGrade.Shaft, 5, ItemIds.LeadIngot, 1, 10, [0.25f]) with { Swarf = 0 };
        yield return Job(121, ItemIds.HardBullet, MachiningOp.Turn, MachiningGrade.Shaft, 9, ItemIds.SteelRod, 1, 8, [0.5f, 0.3f, 0.5f, 0.3f, 0.5f, 0.3f, 0.5f, 0.3f]);

        // ---------------- Patronen laden ----------------
        int id = 122;
        foreach (var a in Calibers.All.Where(a => a.Case != 0))
        {
            var (empty, parts) = Recipe(a);
            yield return Job(id++, a.Item, MachiningOp.Press, MachiningGrade.Shaft, LoadSeconds, empty, RoundsPerRun, RoundsPerRun, [0.3f], parts) with { Swarf = 0 };
        }

        // ---------------- Bauteile ----------------
        yield return Job(136, ItemIds.SteelFrame, MachiningOp.Press, MachiningGrade.Shaft, 12, ItemIds.SteelPlate, 2, 1, [0.7f]) with { Swarf = 4 };
        yield return Job(137, ItemIds.GunCylinder, MachiningOp.Turn, MachiningGrade.Shaft, 14, ItemIds.SteelRod, 2, 1, [1, 0.85f, 1, 1, 1, 1, 0.6f]) with { Swarf = 5 };
        yield return Job(138, ItemIds.BreakBreech, MachiningOp.Press, MachiningGrade.Shaft, 12, ItemIds.SteelPlate, 2, 1, [0.75f], (ItemIds.LockSpring, 1)) with { Swarf = 4 };
        yield return Job(139, ItemIds.LeverWorks, MachiningOp.Press, MachiningGrade.Shaft, 12, ItemIds.SteelPlate, 2, 1, [0.6f], (ItemIds.Screws, 4)) with { Swarf = 4 };
        yield return Job(140, ItemIds.TriggerGroup, MachiningOp.Press, MachiningGrade.Shaft, 10, ItemIds.SteelPlate, 1, 1, [0.5f], (ItemIds.LockSpring, 1), (ItemIds.Screws, 2));
        yield return Job(141, ItemIds.BoltWorks, MachiningOp.Mill, MachiningGrade.Mill, 14, ItemIds.SteelRod, 2, 1, [0.55f, 0.8f, 0.55f, 0.55f, 0.35f, 0.9f], (ItemIds.LockSpring, 1)) with { Swarf = 4 };
        yield return Job(142, ItemIds.PumpWorks, MachiningOp.Mill, MachiningGrade.Mill, 14, Steel, 1, 1, [0.9f, 0.9f, 0.3f, 0.3f, 0.3f, 0.6f], (ItemIds.SteelRod, 2)) with { Swarf = 4 };
        yield return Job(143, ItemIds.GunReceiver, MachiningOp.Mill, MachiningGrade.Mill, 18, Steel, 2, 1, [0.7f, 1, 1, 0.55f, 0.55f, 1, 0.8f]) with { Swarf = 6 };
        yield return Job(144, ItemIds.SelfBreech, MachiningOp.Mill, MachiningGrade.Mill, 16, Steel, 1, 1, [0.9f, 0.6f, 0.9f, 0.9f, 0.45f], (ItemIds.LockSpring, 2)) with { Swarf = 4 };
        yield return Job(145, ItemIds.PistolSlide, MachiningOp.Mill, MachiningGrade.Mill, 14, Steel, 1, 1, [0.8f, 0.8f, 0.5f, 0.8f, 0.8f, 0.8f, 0.65f], (ItemIds.LockSpring, 1)) with { Swarf = 4 };
        yield return Job(146, ItemIds.RotaryBolt, MachiningOp.Turn | MachiningOp.Mill, MachiningGrade.Center, 18, ItemIds.StainlessIngot, 1, 1, [0.9f, 0.5f, 0.7f, 0.7f, 0.95f, 0.4f], (ItemIds.LockSpring, 1)) with { Swarf = 4 };
        yield return Job(147, ItemIds.ModernReceiver, MachiningOp.Mill, MachiningGrade.Center, 24, ItemIds.StainlessIngot, 2, 1, [0.8f, 1, 0.7f, 0.7f, 1, 1, 0.6f], (ItemIds.PrecisionPart, 1)) with { Swarf = 6 };
        yield return Job(148, ItemIds.GunLens, MachiningOp.Turn, MachiningGrade.Shaft, 10, ItemIds.Quartz, 1, 2, [0.45f, 0.9f, 0.45f]) with { Swarf = 0 };

        // ---------------- Läufe: kurz, normal, lang ----------------
        foreach (var job in Barrels(149, ItemIds.RevolverBarrel0, MachiningGrade.Shaft, 12, ItemIds.SteelRod, 1, 1, 2)) yield return job;
        foreach (var job in Barrels(152, ItemIds.HeavyBarrel0, MachiningGrade.Shaft, 14, ItemIds.SteelRod, 1, 2, 2)) yield return job;
        foreach (var job in Barrels(155, ItemIds.DoubleBarrel0, MachiningGrade.Shaft, 24, ItemIds.SteelRod, 3, 4, 5)) yield return job;
        foreach (var job in Barrels(158, ItemIds.LeverBarrel0, MachiningGrade.Shaft, 18, ItemIds.SteelRod, 2, 2, 3)) yield return job;
        foreach (var job in Barrels(161, ItemIds.RifleBarrel0, MachiningGrade.Shaft, 20, ItemIds.SteelRod, 2, 3, 3)) yield return job;
        foreach (var job in Barrels(164, ItemIds.ShotgunBarrel0, MachiningGrade.Shaft, 18, ItemIds.SteelRod, 2, 3, 3)) yield return job;
        foreach (var job in Barrels(167, ItemIds.SteelPistolBarrel0, MachiningGrade.Shaft, 12, ItemIds.SteelRod, 1, 1, 2)) yield return job;
        foreach (var job in Barrels(170, ItemIds.AssaultBarrel0, MachiningGrade.Center, 22, ItemIds.SteelRod, 2, 3, 3)) yield return job;
        foreach (var job in Barrels(173, ItemIds.PrecisionBarrel0, MachiningGrade.Center, 28, ItemIds.StainlessIngot, 1, 1, 2)) yield return job;

        // ---------------- Schäfte, Visiere, Mündung ----------------
        const MachiningOp both = MachiningOp.Turn | MachiningOp.Mill;
        yield return Job(176, ItemIds.FoldingStock, MachiningOp.Press, MachiningGrade.Shaft, 12, ItemIds.SteelPlate, 1, 1, [0.5f], (ItemIds.SteelRod, 1), (ItemIds.Screws, 4));
        yield return Job(177, ItemIds.FrameStock, both, MachiningGrade.Center, 18, ItemIds.StainlessIngot, 1, 1, [0.5f, 0.35f, 0.35f, 0.35f, 1, 1], (ItemIds.Leather, 1), (ItemIds.Screws, 4)) with { Swarf = 4 };
        yield return Job(178, ItemIds.Scope4, MachiningOp.Turn, MachiningGrade.Shaft, 16, ItemIds.SteelTube, 1, 1, [0.9f, 0.9f, 0.6f, 0.6f, 0.6f, 1, 1], (ItemIds.GunLens, 2), (ItemIds.Screws, 2));
        yield return Job(179, ItemIds.RedDot, both, MachiningGrade.Center, 16, ItemIds.SteelRod, 1, 1, [1, 0.5f, 0.5f, 0.8f], (ItemIds.GunLens, 1), (ItemIds.Chip, 1), (ItemIds.Screws, 2));
        yield return Job(180, ItemIds.Scope8, both, MachiningGrade.Center, 24, ItemIds.SteelTube, 1, 1, [0.85f, 0.85f, 0.55f, 0.7f, 0.55f, 1, 1, 1], (ItemIds.GunLens, 3), (ItemIds.PrecisionPart, 1), (ItemIds.Screws, 4));
        yield return Job(181, ItemIds.Choke, MachiningOp.Turn, MachiningGrade.Shaft, 8, ItemIds.SteelRod, 1, 1, [1, 0.9f, 0.8f, 0.7f]);
        yield return Job(182, ItemIds.MuzzleBrake, MachiningOp.Turn, MachiningGrade.Shaft, 10, ItemIds.SteelRod, 1, 1, [0.7f, 1, 0.7f, 1, 0.7f, 1]);
        yield return Job(183, ItemIds.Silencer, MachiningOp.Turn, MachiningGrade.Shaft, 16, ItemIds.SteelTube, 1, 1, [0.95f, 0.95f, 0.95f, 0.95f, 0.6f], (ItemIds.SteelPlate, 1), (ItemIds.Screws, 2));
        yield return Job(184, ItemIds.FineSilencer, both, MachiningGrade.Center, 22, ItemIds.StainlessIngot, 1, 1, [1, 1, 0.9f, 1, 1, 0.55f], (ItemIds.PrecisionPart, 1), (ItemIds.SteelTube, 1)) with { Swarf = 4 };

        // ---------------- Magazine ----------------
        MachiningJob Mag(int id, ushort item, int plates, int springs, params (ushort, int)[] more) =>
            Job(id, item, MachiningOp.Mill, (MachiningGrade)GunParts.Of(item)!.Grade, 6 + 5 * plates, ItemIds.SteelPlate, plates, 1, [0.8f, 0.8f, 0.8f, 0.6f], [(ItemIds.LockSpring, springs), .. more]);
        yield return Mag(185, ItemIds.PistolMag, 1, 1);
        yield return Mag(186, ItemIds.PistolMagLong, 2, 1);
        yield return Mag(187, ItemIds.SmgMagShort, 1, 1);
        yield return Mag(188, ItemIds.SmgMag, 2, 1);
        yield return Mag(189, ItemIds.RifleMag, 1, 1);
        yield return Mag(190, ItemIds.RifleMagLong, 2, 1);
        yield return Mag(191, ItemIds.ModernPistolMag, 1, 1);
        yield return Mag(192, ItemIds.ModernPistolMagLong, 2, 1);
        yield return Mag(193, ItemIds.AssaultMagShort, 1, 1);
        yield return Mag(194, ItemIds.AssaultMag, 2, 1);
        yield return Mag(195, ItemIds.AssaultDrum, 4, 2, (ItemIds.PrecisionPart, 1));
        yield return Mag(196, ItemIds.ShellMag, 2, 1);
        yield return Mag(197, ItemIds.ShellDrum, 4, 2, (ItemIds.PrecisionPart, 1));
        yield return Mag(198, ItemIds.PrecisionMag, 1, 1);
        yield return Mag(199, ItemIds.PrecisionMagLong, 2, 1);
    }

    private static MachiningJob Job(int id, ushort item, MachiningOp ops, MachiningGrade grade, double seconds, ushort blank, int blanks, int count, float[] profile, params (ushort Item, int Count)[] parts) =>
        new(id, NameOf(item), ops, grade, seconds, blank, item) { BlankCount = blanks, Count = count, Parts = parts, Profile = profile };

    /// <summary>Wie das Programm heißt: der Gegenstand. Die Tabelle der Gegenstände entsteht vielleicht gerade erst, darum aus den eigenen Tabellen.</summary>
    private static string NameOf(ushort item) => GunParts.Of(item)?.Name ?? Calibers.Of(item)?.Name
        ?? (Array.Find(Calibers.Cases, c => c.Item == item).Name ?? GunItems.Components.First(c => c.Item == item).Name);

    /// <summary>Ein Lauf in seinen drei Längen aus Stangen (oder Edelstahl): Der lange kostet mehr und dauert länger.</summary>
    private static IEnumerable<MachiningJob> Barrels(int id, int first, MachiningGrade grade, double seconds, ushort blank, int brief, int normal, int far)
    {
        float[][] shape = [[1, 1, 0.8f, 0.7f, 0.7f], [1, 1, 0.82f, 0.72f, 0.66f, 0.62f, 0.62f], [1, 1, 0.85f, 0.75f, 0.68f, 0.62f, 0.58f, 0.58f, 0.62f]];
        int[] blanks = [brief, normal, far];
        for (int k = 0; k < 3; k++)
            yield return Job(id + k, (ushort)(first + k), MachiningOp.Turn, grade, seconds * (0.8 + 0.2 * k), blank, blanks[k], 1, shape[k]) with { Swarf = 3 + blanks[k] };
    }
}
