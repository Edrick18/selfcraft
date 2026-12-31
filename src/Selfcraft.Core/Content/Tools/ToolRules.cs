using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was Server und Spiel beide fragen: was der Schraubenschlüssel dreht und wie ein Block danach dasteht.</summary>
public static class ToolRules
{
    /// <summary>So lange hält man die Taste zum Grunzen und, bei voller Drehzahl, je Schliff am Schleifrad (Sekunden).</summary>
    public const double GrindSeconds = 2, GruntSeconds = 4;

    /// <summary>Vintage Story: Langsamer als so dreht das Rad vergebens.</summary>
    public const double GrindSpeed = 0.1;

    /// <summary>Vintage Story: So viele Laubblöcke nimmt die Schere je Schnitt über den abgebauten hinaus höchstens mit.</summary>
    public const int ShearExtra = 5;

    /// <summary>So viele Laubblöcke nimmt dieses Stück mit: die Schere fünf, die Heckenschere mit Akku den ganzen Würfel, alles andere keinen.</summary>
    public static int ShearsTake(ItemStack held) =>
        ToolItems.IsShears(held.Id) ? ShearExtra : held.Id == EpochIds.HedgeTrimmer && !ElectricItems.IsEmpty(held) ? EpochTools.HedgeExtra : 0;

    /// <summary>Vintage Story: Würmer holt man nur aus Acker und aus Boden, der mehr als karg ist (kein Torf).</summary>
    public static bool CanGrunt(ushort block) => Soil.IsFarmland(block) || Soil.GroundTier(block) > 0 && !BlockIds.IsPeat(block);

    /// <summary>
    /// Vintage Story: Schütten, Treppen, Platten, gemeißelte Blöcke und der Ruinen-Zierat. Putz hat bei uns keine Richtung; liegende Stämme, an denen gearbeitet
    /// wird, Pilzstämme und der Konstruktionsblock bleiben, wie sie sind.
    /// </summary>
    public static bool CanTurn(ushort block) => Facings.Base(block) == BlockIds.Chute || Shapes.IsStair(block) || Shapes.IsSlab(block) || Clutter.Is(block) || MoreWoods.HasGrain(block)
        || Chiseled.Is(block) && !LaidLogs.IsWorked(block) && !ShroomLogs.Is(block) && block != BlockIds.Construct;

    /// <summary>
    /// Ein Schritt weiter (<paramref name="step"/> −1: zurück): Schütte und Platte drehen reihum, die Treppe auch über Kopf. Für gemeißelte Blöcke
    /// bleibt die Kennung, gedreht wird ihre Form (<see cref="TurnShape"/>).
    /// </summary>
    public static ushort Turned(ushort block, int step)
    {
        if (Facings.Base(block) == BlockIds.Chute) return Facings.Make(BlockIds.Chute, (Facings.Of(block) + step) & 3);
        if (Clutter.Is(block)) return Clutter.Turned(block, step);
        if (MoreWoods.HasGrain(block)) return MoreWoods.WithGrain(block, (MoreWoods.GrainOf(block) + step + 3) % 3); // Bretter: längs, quer, stehend
        if (Shapes.IsStair(block) || Shapes.IsSlab(block))
        {
            int states = Shapes.IsStair(block) ? 8 : 6;
            ushort item = Shapes.ItemOf(block);
            return (ushort)(item + (block - item + step + states) % states);
        }
        return block;
    }

    /// <summary>Die Form um 90° um die Senkrechte gedreht (<paramref name="step"/> −1: andersherum). Ändert nichts am Feld, das hereinkommt.</summary>
    public static byte[] TurnShape(byte[] bits, int step)
    {
        const int n = Chiseled.Size;
        var turned = new byte[bits.Length];
        for (int y = 0; y < n; y++)
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            if (!Chiseled.Get(bits, x, y, z)) continue;
            int to = step > 0 ? Chiseled.Index(n - 1 - z, y, x) : Chiseled.Index(z, y, n - 1 - x);
            turned[to >> 3] |= (byte)(1 << (to & 7));
        }
        return turned;
    }
}
