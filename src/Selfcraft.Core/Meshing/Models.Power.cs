using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Vintage-Treue 6, Teil 2: großes Zahnrad (dreht waagerecht, 3 × 3), Bremse, Übertragung, Kupplung und Verteilergetriebe. Die Modelle
/// stehen in Models.Trans.cs; hier hängt nur, welcher Block welches Gestell (kommt ins Chunk-Netz) und welche Drehteile (zeichnet das
/// Spiel um die Welle) bekommt.
/// </summary>
public static partial class Models
{
    private static IReadOnlyList<SpinPart>? PowerSpin(ushort id)
    {
        if (id == BlockIds.LargeGear) return [new SpinPart(TransGearDisc, 2)];
        if (PowerNet.IsSpur(id)) return [new SpinPart(SpurWheel, PowerNet.SpurDir(id))]; // Paket Furnish: Stirnrad
        if (Content.ToolItems.IsWheel(id)) return GrindSpin(Content.ToolItems.WheelAxis(id)); // Paket Tools: Schleifrad
        if (Content.Thrown.ScrewLift.Is(id)) return ScrewLiftShaft(BlockRegistry.Get(id).TileSide, BlockRegistry.Get(id).TileSide + 1); // Content/Thrown
        if (id == BlockIds.Distributor)
            return [new SpinPart(TransCrown, 2), new SpinPart(TransPinion, 0), new SpinPart(TransPinion, 1), new SpinPart(TransPinion, 4), new SpinPart(TransPinion, 5)];
        if (PowerNet.IsBrake(id)) return [new SpinPart(TransBrakeRod, PowerNet.BrakeAxis(id) * 2)];
        if (PowerNet.IsTransmission(id))
            return [new SpinPart(PowerNet.TransmissionLinked(id) ? TransJoinedShaft : TransSplitShaft, PowerNet.TransmissionAxis(id) * 2)];
        return null;
    }

    private static IReadOnlyList<ModelBox>? PowerBlock(ushort id)
    {
        if (PowerNet.IsBrake(id)) return TransTurned(TransBrakeFrame(PowerNet.BrakeEngaged(id)), PowerNet.BrakeAxis(id) == 2);
        if (PowerNet.IsTransmission(id)) return TransTurned(TransCase(PowerNet.TransmissionLinked(id)), PowerNet.TransmissionAxis(id) == 2);
        if (PowerNet.IsClutch(id)) return [.. TransClutchFrame(id == BlockIds.ClutchEngaged)];
        if (id == BlockIds.Distributor) return TransDistributorFrame;
        return null;
    }
}
