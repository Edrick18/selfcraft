using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Nachrichten von Boot und Angel kommen heil über die Leitung, Unsinn kommt nicht durch.</summary>
public static class WaterMessagesTests
{
    private static IMessage Again(IMessage m)
    {
        var bytes = Protocol.Encode(m); // Länge (4), Art (1), Inhalt
        using var r = new BinaryReader(new MemoryStream(bytes, 5, bytes.Length - 5));
        var back = Protocol.Read((MessageType)bytes[4], r);
        Assert.Equal(r.BaseStream.Length, r.BaseStream.Position, $"{m.Type}: ganz gelesen");
        return back;
    }

    [Test]
    public static void MessagesSurviveTheWire()
    {
        IMessage[] all =
        [
            new BoatMoveMsg(7, new Vec3d(1.5, 60.2, -9), 0.4f, 3.2f, -0.1f, 0.3f, 0.6f, -1), new BoatActMsg(BoatAct.Sail),
            new BoatStateMsg(7, BoatFlags.Sail | BoatFlags.Lamp, 2, 5, 1.2f, 0.4f, 0.7f, [3, 0, 9]),
            new BoatStateMsg(8, BoatFlags.Lit, 7, 0, 1, 0.5f, 0, [0]) { Cable = new BlockPos(-5, 63, 1200) }, new BoatActMsg(BoatAct.Use), new BoatSeatMsg(7, 1), new BoatPushMsg(7, new Vec3d(1, 2, 3), 1, 0),
            new CastMsg(0.1f, -0.2f, 0.9f), new ReelMsg(ReelInput.Pull), new FishingStateMsg(3, FishingPhase.Bite, 12, 0.5f),
        ];
        foreach (var m in all) Assert.Equal(m, Again(m), $"{m.Type}");
    }

    [Test]
    public static void BrokenNumbersAreRefused()
    {
        foreach (IMessage bad in (IMessage[])[new BoatMoveMsg(1, default, float.NaN, 0, 0, 0, 0, 0), new BoatMoveMsg(1, new Vec3d(double.NaN, 0, 0), 0, 0, 0, 0, 0, 0),
                     new CastMsg(0, 0, float.PositiveInfinity)])
        {
            bool refused = false;
            try { Again(bad); } catch (InvalidDataException) { refused = true; }
            Assert.True(refused, $"{bad.Type}: keine unendlichen oder ungültigen Zahlen");
        }
    }
}
