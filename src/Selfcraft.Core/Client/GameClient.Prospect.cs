using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Erzsuche: was das Spiel dem Server meldet.</summary>
public sealed partial class GameClient
{
    /// <summary>Geologenhammer: eine Probe von diesem Block schlagen oder ihn mit <paramref name="tap"/> nur abklopfen.</summary>
    public void HammerStrike(BlockPos pos, int face, bool tap) => _conn.Send(new HammerStrikeMsg(pos, (byte)face, tap));
}
