using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>Wo unter der Erde man steht: gar nicht, in einer Höhle oder einem Stollen, zwischen Mauern (Anlage, Gewölbe, tiefer Keller), tief im Berg.</summary>
public enum Below : byte { None, Cave, Halls, Deep }

/// <summary>
/// Erkennt am umgebenden Fels, ob man unter Tage ist. Ein Haus zählt nie: Es braucht mehrere Blöcke gewachsenen Boden über dem Kopf, und das nicht nur an
/// einer Stelle. Reine Regeln über Blöcke, ohne das Gelände der Welt zu kennen; das Spiel fragt einmal in der Sekunde.
/// </summary>
public static class Underground
{
    /// <summary>So viel Boden (Blöcke) liegt mindestens darüber, an so vielen der fünf geprüften Säulen; so weit hinauf wird gezählt.</summary>
    public const int Cover = 6, Columns = 3, Reach = 24;

    /// <summary>Wer noch so viel von draußen hört (<see cref="Surroundings.Outside"/>), steht erst im Eingang.</summary>
    public const double Outside = 0.3;

    /// <summary>Unter dieser Höhe ist es tief im Berg.</summary>
    public const int DeepBelow = WorldConstants.SeaLevel - 45;

    private const int Sight = 10;

    public static Below Of(IBlockAccess world, BlockPos head, double outside)
    {
        if (outside > Outside) return Below.None;
        int covered = 0;
        foreach (var (dx, dz) in new[] { (0, 0), (3, 0), (-3, 0), (0, 3), (0, -3) })
        {
            int ground = 0;
            for (int up = 1; up <= Reach && ground < Cover; up++)
                if (IsGround(world.GetBlock(head.X + dx, head.Y + up, head.Z + dz))) ground++;
            if (ground >= Cover) covered++;
        }
        if (covered < Columns) return Below.None;
        // Was ringsum zuerst im Weg steht: Mauern oder Fels?
        int walls = 0, seen = 0;
        foreach (var (dx, dy, dz) in Ways)
            for (int k = 1; k <= Sight; k++)
            {
                ushort id = world.GetBlock(head.X + dx * k, head.Y + dy * k, head.Z + dz * k);
                if (id == BlockIds.Air || !BlockRegistry.IsSolid(id)) continue;
                seen++;
                if (IsMasonry(id)) walls++;
                break;
            }
        if (walls >= 3 && walls * 2 > seen) return Below.Halls;
        return head.Y < DeepBelow ? Below.Deep : Below.Cave;
    }

    private static readonly (int, int, int)[] Ways = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (1, 0, 1), (-1, 0, 1), (1, 0, -1), (-1, 0, -1), (0, 1, 0), (0, -1, 0)];

    /// <summary>Gewachsener Boden, Fels und alles Dichte aus Stein und Erde; Bretter, Stroh und Dachziegel zählen nicht.</summary>
    private static bool IsGround(ushort id) => id != BlockIds.Air && BlockRegistry.IsOpaque(id)
        && Sounds.Ground(id) is SoundGround.Stone or SoundGround.Dirt or SoundGround.Grass or SoundGround.Gravel or SoundGround.Sand;

    /// <summary>Von Menschen gesetzt: behauen, gemauert oder gezimmert.</summary>
    private static bool IsMasonry(ushort id) => Sounds.Ground(id) is SoundGround.Stone or SoundGround.Wood
        && !BlockRegistry.IsRock(id) && !Minerals.IsOre(id) && !BlockIds.IsDripstone(id) && !BlockIds.IsCrystal(id);
}
