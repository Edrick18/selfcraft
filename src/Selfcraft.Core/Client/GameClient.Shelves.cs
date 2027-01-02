using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Regal und Schrank aus Teilen: wo jedes Stück steht.</summary>
public sealed partial class GameClient
{
    private readonly Dictionary<BlockPos, int[]> _shelfSpots = new();

    /// <summary>Je Ablage die Lagen ihrer Stücke (<see cref="ShelfSpot"/>, gepackt), Feld für Feld wie in <see cref="Displays"/>.</summary>
    public IReadOnlyDictionary<BlockPos, int[]> ShelfSpots => _shelfSpots;

    private void HearShelf(DisplayMsg d)
    {
        if (d.Spots is null) _shelfSpots.Remove(d.Pos);
        else _shelfSpots[d.Pos] = d.Spots;
    }
}
