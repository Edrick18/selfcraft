using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Fernwaffen an den Werkzeugmaschinen (<see cref="Machining"/>): ihre Programme 100–199 (ab 112 die Waffen ab der Industrie, GunMachining.Later.cs). Güte, Rohling und Dauer kommen aus den Tabellen der Waffen
/// (<see cref="GunParts"/>, <see cref="WeaponBench"/>), hier steht nur, was davon auf eine Maschine geht und wie es dabei aussieht. Teile ab
/// <see cref="PartGrade.Exact"/> gibt es nur hier: Die Waffenbank schafft höchstens <see cref="WeaponBench.BestGrade"/>.
/// </summary>
public static partial class GunMachining
{
    /// <summary>
    /// Läufe aus einem einzigen Rohling. Die langen glatten und gezogenen entstehen aus zweien, die der Hammer verbindet, der Trichterlauf wird getrieben und der
    /// grobe ist Handarbeit: Die bleiben an der Bank. Neue Programme nur mit neuer Nummer, sie steht im Spielstand.
    /// </summary>
    public static IEnumerable<MachiningJob> Jobs()
    {
        yield return Barrel(103, ItemIds.SmoothBarrel0, 0.9f, 0.9f, 0.7f, 0.62f, 0.62f, 0.7f);
        yield return Barrel(104, ItemIds.SmoothBarrel0 + 1, 0.95f, 0.95f, 0.8f, 0.72f, 0.65f, 0.6f, 0.6f, 0.68f);
        yield return Barrel(106, ItemIds.RifledBarrel0, 0.95f, 0.95f, 0.85f, 0.85f, 0.85f, 0.75f);
        yield return Barrel(107, ItemIds.RifledBarrel0 + 1, 1, 1, 0.88f, 0.88f, 0.88f, 0.88f, 0.88f, 0.78f);
        yield return Barrel(109, ItemIds.PistolBarrel0, 0.85f, 0.7f, 0.55f, 0.65f);
        yield return Barrel(110, ItemIds.PistolBarrel0 + 1, 0.85f, 0.85f, 0.65f, 0.55f, 0.55f, 0.65f);
        yield return Barrel(111, ItemIds.PistolBarrel0 + 2, 0.85f, 0.85f, 0.7f, 0.62f, 0.55f, 0.5f, 0.5f, 0.6f);
        foreach (var job in Later()) yield return job;
    }

    private static MachiningJob Barrel(int id, int barrel, params float[] profile)
    {
        var part = GunParts.Of((ushort)barrel)!;
        var plan = WeaponBench.For(part.Item)!;
        return new(id, part.Name, MachiningOp.Turn, (MachiningGrade)part.Grade, plan.Seconds, plan.Parts.Single().Item, part.Item) { Swarf = 4, Profile = profile };
    }
}
