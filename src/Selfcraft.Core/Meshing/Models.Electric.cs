using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Strom-Teile: Leitungen stehen in Models.ElectricLines.cs, Schalter, Akku und Lampen in Models.ElectricFittings.cs, Maschinen, Geräte und Elektrowerkzeuge in
/// Models.ElectricMachines.cs.
/// </summary>
public static partial class Models
{
    private static IReadOnlyList<ModelBox> Electric(ushort id) => Electrics.PartOf(id) switch
    {
        ElectricPart.Cable or ElectricPart.Duct or ElectricPart.Switch or ElectricPart.Battery or ElectricPart.Lamp => ElectricLine(id),
        ElectricPart.Pole or ElectricPart.Insulator => Overhead(id),
        _ => ElectricMachine(id),
    };

    /// <summary>
    /// Modell für das Symbol: Kabel und Lampen haben ein eigenes, sonst der Block, bei Dynamo, Dampfgenerator und Motor samt Läufer und
    /// Welle (in Ruhe).
    /// </summary>
    internal static IReadOnlyList<ModelBox> ElectricIconModel(ushort id) => ElectricLineIcon(id)
        ?? (ElectricSpin(id) is not { } spin ? Electric(id) : [.. Electric(id), .. spin.SelectMany(p => p.Boxes.Select(b => Lay(b, p.Dir)))]);

    private static IReadOnlyList<ModelBox> ElectricStub(ushort id)
    {
        var def = BlockRegistry.Get(id);
        var b = def.Box;
        return [new ModelBox(b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1, def.TileSide)];
    }
}
