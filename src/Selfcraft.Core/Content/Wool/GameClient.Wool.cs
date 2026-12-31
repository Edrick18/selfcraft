using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

public sealed partial class GameClient
{
    private readonly Dictionary<BlockPos, byte> _bedBlankets = new();

    /// <summary>Wolldecken auf Betten: Fußteil und Farbe.</summary>
    public IReadOnlyDictionary<BlockPos, byte> BedBlankets => _bedBlankets;

    internal void ApplyWool(ContentMsg msg)
    {
        if (msg is not BedBlanketMsg b) return;
        if (b.Lies) _bedBlankets[b.Bed] = b.Hue;
        else _bedBlankets.Remove(b.Bed);
    }
}
