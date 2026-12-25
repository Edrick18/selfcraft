using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

// Räuchern: wie es um Gestelle und Pfannen steht (für den Text beim Anschauen)
public sealed partial class GameClient
{
    private readonly Dictionary<BlockPos, SmokeView> _smoke = new();

    public IReadOnlyDictionary<BlockPos, SmokeView> Smoke => _smoke;

    private void OnSmokeState(SmokeStateMsg m)
    {
        if (m.View is { } view) _smoke[m.Pos] = view;
        else _smoke.Remove(m.Pos);
    }
}
