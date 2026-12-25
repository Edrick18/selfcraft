using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Bienenschwarm: eine Traube aus Bienen, die unter Laub hängt.</summary>
    public const ushort BeeSwarm = ApiaryFrom;
}

/// <summary>
/// Schwärme (Entscheidung des Nutzers): Ein starkes Volk, dessen Rähmchen alle voll sind, teilt sich bei warmem Wetter. Der Schwarm sucht einen leeren Stock
/// oder Korb; findet er keinen, hängt er ein paar Tage unter dem Laub eines Baums. Reine Regeln, Zahlen vorläufig (Claude).
/// </summary>
public static class Swarms
{
    /// <summary>Ab diesem Anteil der Obergrenze ist ein Volk so stark, dass es sich teilen will, und so viele Bienen gehen dann mit.</summary>
    public const double Strong = 0.95, Share = 0.5;

    /// <summary>So warm muss es sein, und so viele Tage lang muss es im Stock eng bleiben.</summary>
    public const double WarmTemperature = 15, UrgeDays = 3;

    /// <summary>Ist wieder Platz, vergeht die Lust binnen eines Tages. Ab diesem Anteil sagt es das Infofeld.</summary>
    private const double CalmsInDays = 1;
    public const double ShowsAt = 0.3;

    /// <summary>So viele Tage bleibt ein Schwarm hängen; ein leeres Zuhause, das in dieser Zeit frei wird, bezieht er nach so vielen Tagen.</summary>
    public const double HangDays = 4, SettleDays = 0.5;

    /// <summary>So weit (waagerecht und senkrecht) sucht der Schwarm ein Zuhause und so weit einen Ast; tiefer als <see cref="LowestAbove"/> über dem Stock hängt er nicht.</summary>
    public const int HomeH = 16, HomeV = 8, BranchH = 10, BranchV = 9, LowestAbove = 2;

    /// <summary>Höchstens so viele hängen in diesem Umkreis; ein weiterer zieht fort.</summary>
    public const int Limit = 2, LimitRadius = 32;

    /// <summary>Ist es im Stock so eng, dass ein Teil gehen will? Jeder Platz muss besetzt und voll sein: Ein neues Magazin oder ein entnommenes Rähmchen hilft.</summary>
    public static bool Crowded(ItemStack[] slots, int magazines, bool log, double bees, int cap = 0)
    {
        if (bees < Strong * (cap > 0 ? cap : log ? Colony.LogCap : Colony.MagazineCap(magazines))) return false;
        for (int i = 0; i < (log ? Hives.LogCombs : magazines * Hives.FramesPerMagazine); i++)
            if (!Frames.IsFull(slots[i])) return false;
        return true;
    }

    /// <summary>Wie weit die Lust zu schwärmen nach <paramref name="hours"/> Spielstunden ist; bei 1 ziehen sie aus.</summary>
    public static double Urge(double urge, bool crowded, double temperature, double hours) => !crowded ? System.Math.Max(0, urge - hours / 24 / CalmsInDays)
        : temperature >= WarmTemperature ? urge + hours / 24 / UrgeDays : urge;

    /// <summary>Kann in diesen Block ein Volk einziehen? Beim Stock kommt es dazu auf die Rähmchen an.</summary>
    public static bool IsEmptyHome(ushort id) => Facings.Base(id) == BlockIds.Skep || (AutoHives.Is(id) || Hives.Is(id) && !Hives.IsTop(id)) && !Hives.IsInhabited(id);

    /// <summary>
    /// Wo sich ein Schwarm von diesem Stock hinhängt: unter Laub, mit Luft darunter, möglichst tief und nah; null, wenn kein Baum in der Nähe steht.
    /// </summary>
    public static BlockPos? Branch(Func<int, int, int, ushort> block, BlockPos hive)
    {
        BlockPos? best = null;
        int least = int.MaxValue;
        for (int dy = LowestAbove; dy <= BranchV; dy++)
        for (int dz = -BranchH; dz <= BranchH; dz++)
        for (int dx = -BranchH; dx <= BranchH; dx++)
        {
            int far = dy * dy * 4 + dx * dx + dz * dz; // tief hängende zuerst: Man soll hinkommen
            if (far >= least) continue;
            var p = hive.Offset(dx, dy, dz);
            if (!WorldConstants.IsInsideHeight(p.Y + 1) || !Trees.IsLeaves(block(p.X, p.Y + 1, p.Z))
                || block(p.X, p.Y, p.Z) != BlockIds.Air || block(p.X, p.Y - 1, p.Z) != BlockIds.Air) continue;
            (best, least) = (p, far);
        }
        return best;
    }
}
