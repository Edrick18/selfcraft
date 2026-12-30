using System;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Player;

public partial class RemotePlayers
{
    /// <summary>Rückt, wer auf einer fahrenden Plattform steht, genau auf sie (<see cref="Core.Client.GameClient.OnElevator"/>).</summary>
    public Func<Vec3d, Vec3d>? DeckOf { get; set; }
}
