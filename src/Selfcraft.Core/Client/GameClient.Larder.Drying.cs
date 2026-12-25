using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

// Trocknen: wie es um die Gestelle steht (für den Text beim Anschauen)
public sealed partial class GameClient
{
    private readonly Dictionary<BlockPos, DryView> _drying = new();

    public IReadOnlyDictionary<BlockPos, DryView> Drying => _drying;

    private void OnDryState(DryStateMsg m)
    {
        if (m.View is { } view) _drying[m.Pos] = view;
        else _drying.Remove(m.Pos);
    }
}
