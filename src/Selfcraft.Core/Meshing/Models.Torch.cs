using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Fackel, wie sie gebaut wird: ein Ast als Stiel, oben ein Bündel Trockengras, zweimal mit Schnur umwickelt. Brennend glüht das
/// Bündel, abgebrannt ist es ein verkohlter Rest. Dieselbe Form steht auf dem Boden, steckt an der Wand oder im Halter und liegt in der
/// Hand. Die Flamme zeichnet das Spiel bewegt darüber (nur in der Hand und als Gegenstand gehört sie zum Modell).
/// </summary>
public static partial class Models
{
    /// <summary>Höhe am Stab, in der die Flamme sitzt (Pixel).</summary>
    public const float TorchFlameAt = 10.1f;

    /// <summary>Wandfackel (Wand im Norden): Fuß an der Wand, Kopf nach vorn geneigt.</summary>
    private static readonly HolderPose WallTorchPose = new(3, 2, 20);

    /// <summary>Stehend in der Blockmitte.</summary>
    private static readonly HolderPose StandingTorchPose = new(0, 8, 0);

    /// <summary>Die Fackel im Zustand <paramref name="state"/> (brennend, unangezündet, abgebrannt) im Rahmen <paramref name="pose"/>.</summary>
    private static void TorchParts(List<ModelBox> list, HolderPose pose, ushort state)
    {
        const int stick = BlockRegistry.TileTorchStick, straw = BlockRegistry.TileTorchStraw, cord = BlockRegistry.TileTorchCord,
            ember = BlockRegistry.TileTorchEmber, ash = BlockRegistry.TileTorchAsh;
        bool burned = state == BlockIds.TorchBurnedOut, lit = state == BlockIds.Torch;

        // Stiel: ein Ast mit dem Stumpf eines abgebrochenen Zweigs, unten die Schnittfläche
        pose.Box(list, 7.2f, 0, -0.8f, 8.8f, 6.9f, 0.8f, stick, BlockRegistry.TileLogTop);
        pose.Box(list, 8.8f, 3.1f, -0.35f, 9.35f, 3.9f, 0.35f, stick, BlockRegistry.TileLogTop);

        if (burned)
        {
            // verkohlter Rest: geschrumpftes Bündel, ein paar schwarze Halme, keine Schnur mehr
            pose.Box(list, 7.05f, 6.9f, -0.95f, 8.95f, 8.9f, 0.95f, ash);
            pose.Box(list, 7.35f, 8.9f, -0.6f, 8.4f, 9.6f, 0.5f, ash);
            pose.Box(list, 8.55f, 8.9f, 0.15f, 8.85f, 9.9f, 0.45f, ash);
            pose.Box(list, 7.1f, 8.9f, -0.75f, 7.4f, 9.3f, -0.45f, ash);
            pose.Box(list, 6.85f, 7.6f, -0.2f, 7.05f, 8.4f, 0.4f, ash);
            return;
        }

        int bundle = lit ? ember : straw, tip = bundle, band = cord;
        pose.Box(list, 6.55f, 6.9f, -1.45f, 9.45f, 10, 1.45f, bundle);
        // die Schnur, zwei Wicklungen
        pose.Box(list, 6.35f, 7.35f, -1.65f, 9.65f, 7.9f, 1.65f, band);
        pose.Box(list, 6.35f, 8.85f, -1.65f, 9.65f, 9.4f, 1.65f, band);
        // abstehende Halme oben und unten
        foreach (var (x, w, h) in new[] { (6.75f, -1.2f, 11f), (7.75f, 0.55f, 10.75f), (8.7f, -0.7f, 10.55f), (7.2f, 0.85f, 10.4f), (8.55f, 0.95f, 10.9f) })
            pose.Box(list, x, 10, w, x + 0.45f, h, w + 0.45f, tip);
        foreach (var (x, w, h) in new[] { (6.65f, -1.35f, 6.2f), (8.8f, 0.7f, 6.35f), (7.3f, 1.0f, 6.5f), (8.6f, -1.3f, 6.1f) })
            pose.Box(list, x, h, w, x + 0.45f, 6.9f, w + 0.45f, straw);
    }

    /// <summary>Die gesetzte Fackel (stehend oder an der Wand, mit der Wandrichtung gedreht).</summary>
    public static IReadOnlyList<ModelBox> Torch(ushort id)
    {
        var list = new List<ModelBox>();
        bool wall = Lamps.IsWallTorch(id);
        TorchParts(list, wall ? WallTorchPose : StandingTorchPose, Lamps.TorchState(id));
        return wall ? TurnHolder(Lamps.TorchFacing(id), list) : list;
    }

    /// <summary>Wo die Flamme einer brennenden Wandfackel sitzt.</summary>
    public static (float X, float Y, float Z) WallTorchFlameSpot(int facing)
    {
        var (y, z) = WallTorchPose.At(TorchFlameAt);
        var (x, turned) = Anvils.Turn(facing, 8, z);
        return (x, y, turned);
    }

    /// <summary>Das Symbol: die Fackel schräg wie in der Hand gehalten.</summary>
    public static IReadOnlyList<ModelBox> TorchIconParts(ushort state)
    {
        var parts = TorchItem(state);
        return [.. parts.Select(p => p with { RotZ = -38, Ox = 8, Oy = 8, Oz = 8 })];
    }

    /// <summary>
    /// Die Fackel als Gegenstand in der Hand und am Boden: um die Mitte gebaut und größer. Die brennende bringt eine kleine Flamme mit,
    /// dort bewegt sich keine.
    /// </summary>
    private static IReadOnlyList<ModelBox> TorchItem(ushort id)
    {
        var list = new List<ModelBox>();
        TorchParts(list, new HolderPose(0, 8, 0), id);
        if (id == BlockIds.Torch)
        {
            const int flame = BlockRegistry.TileTorchFlame;
            list.Add(new ModelBox(6.9f, 10, 6.9f, 9.1f, 11.6f, 9.1f, flame));
            list.Add(new ModelBox(7.3f, 11.6f, 7.3f, 8.7f, 12.8f, 8.7f, flame));
            list.Add(new ModelBox(7.7f, 12.8f, 7.6f, 8.4f, 13.9f, 8.3f, flame));
        }
        const float scale = 1.15f, middle = 6.9f;
        return [.. list.Select(b => b with
        {
            X0 = 8 + (b.X0 - 8) * scale, X1 = 8 + (b.X1 - 8) * scale, Y0 = 8 + (b.Y0 - middle) * scale, Y1 = 8 + (b.Y1 - middle) * scale,
            Z0 = 8 + (b.Z0 - 8) * scale, Z1 = 8 + (b.Z1 - 8) * scale,
        })];
    }
}
