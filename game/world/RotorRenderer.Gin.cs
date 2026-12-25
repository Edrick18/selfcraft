using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

public partial class RotorRenderer
{
    /// <summary>Wo gerade ein Göpel zu sehen ist (sein Gestell). Die Welle dreht hier wie jede Achse, den Zugbaum zeichnet <see cref="GinRenderer"/>.</summary>
    public IEnumerable<BlockPos> Gins => _spinners.Where(s => Draft.IsGinFoot(s.Value.Id)).Select(s => s.Key);
}
