using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Der Dampfhammer (<see cref="Steam"/>) schlägt das Stück auf dem Amboss unter ihm mit Dampf aus der Leitung, nach denselben Regeln wie das
/// Hammerwerk (<see cref="TripHammers"/>), aber jede Vorlage und rund dreimal so schnell. Greifer, Band und Trichter beschicken und leeren den
/// Amboss wie vor einem Hammerwerk (GameServer.TripHammer.cs).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Steht über diesem Amboss ein Dampfhammer?</summary>
    private bool UnderSteamHammer(BlockPos anvil) => _world.GetBlock(anvil.Offset(0, 1, 0)) is var id && Steam.IsHammer(id) && !Steam.IsHammerTop(id);

    /// <summary>Was der Dampfhammer (untere Hälfte) über seinem Amboss gerade tun kann, wenn er Dampf hat.</summary>
    private TripState SteamHammerState(BlockPos hammer)
    {
        var at = Steam.HammerAnvil(hammer);
        if (!Anvils.Is(_world.GetBlock(at)) || ContainerAt(at) is not { } c) return TripState.NoAnvil;
        return TripHammers.State(true, c.Slots[ContainerRules.AnvilInputSlot], PieceOn(c), steam: true);
    }

    /// <summary>Ein Takt der Mechanik; ohne Dampf steht der Bär oben.</summary>
    private void TickSteamHammer(BlockContainer hammer, double dt)
    {
        bool works = _steamed.Contains(hammer.Pos) && SteamHammerState(hammer.Pos) == TripState.Works;
        double strikes = works ? dt * Steam.HammerStrikes : 0;
        if (works && ContainerAt(Steam.HammerAnvil(hammer.Pos)) is { } anvil)
        {
            ref var item = ref anvil.Slots[ContainerRules.AnvilInputSlot];
            if (Heat.Of(item) is var t && t < Steam.HammerKeeps) item = Heat.With(item, System.Math.Min(Steam.HammerKeeps, t + strikes * Steam.HammerWarms));
        }
        HammerPiece(hammer, Steam.HammerAnvil(hammer.Pos), strikes, Steam.HammerMovesPerStrike);
    }

    private string SteamHammerInfo(BlockContainer c)
    {
        var state = SteamHammerState(c.Pos);
        string steam = _steamed.Contains(c.Pos) ? $"Braucht {Steam.HammerSteam:0} Dampf" : state == TripState.Works ? "Kein Dampf" : "";
        string wish = ContainerAt(Steam.HammerAnvil(c.Pos)) is { Kind: ContainerKind.Anvil } anvil && RememberedRecipe(anvil, steam: true) is { } r
            ? $"\nGebrachte Barren werden: {r.Name}" : "";
        return JoinInfo(TripHammers.Short(state, steam: true), steam) + wish;
    }
}
