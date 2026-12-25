using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

// Schöpfrad und Pochwerk: was der Server über ihre Leistung meldet
public sealed partial class GameClient
{
    private readonly Dictionary<BlockPos, double> _worksRates = new();

    /// <summary>Wie schnell das Schöpfrad oder Pochwerk hier arbeitet: 1 bei voller Kraft, 0 ohne.</summary>
    public double WorksRate(BlockPos pos) => _worksRates.GetValueOrDefault(pos);

    private void OnWorksRate(WorksRateMsg m)
    {
        if (m.Rate == 0) _worksRates.Remove(m.Pos);
        else _worksRates[m.Pos] = m.Rate / 1000.0;
    }
}
