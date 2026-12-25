using Selfcraft.Core.Audio;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Wie lange ein Stoff dem Werkzeug standhält. Die Härte eines Blocks ordnet ihn unter seinesgleichen ein (Kreide unter Granit), die Zähigkeit
/// macht daraus Sekunden von Hand und trennt die Stoffe: Sand rieselt, Ton klebt, Fels kostet am meisten. Vorbild ist das Tempo von Vintage
/// Story (Wunsch des Nutzers: Eine Steinschaufel soll nicht alles sein, was man braucht); alle Werte vorläufig.
/// </summary>
public static class Digging
{
    /// <summary>Fels und Erz: bis hier wächst die Zeit mit der Härte voll, darüber langsamer, sonst wären Erze eine Strafe.</summary>
    private const double Rock = 3.2, RockBend = 2.6, OreSlope = 1.6;

    /// <summary>Geräte aus Stein und Metall nimmt man auch von Hand ab; länger als das dauert keines.</summary>
    private const double Device = 1.5, DeviceMost = 9;

    /// <summary>Sekunden von Hand (und mit Tempo 1), ohne danach zu fragen, ob die Hand überhaupt durchkommt.</summary>
    public static double Seconds(BlockDef block)
    {
        double h = block.Hardness;
        return block.Material switch
        {
            BlockMaterial.Soil => h * Soil(block),
            BlockMaterial.Wood => h * (block.NeedsTool ? 2.4 : 2),
            BlockMaterial.Stone when block.NeedsTool => h <= RockBend ? h * Rock : RockBend * Rock + (h - RockBend) * OreSlope,
            BlockMaterial.Stone => System.Math.Max(h, System.Math.Min(h * Device, DeviceMost)),
            BlockMaterial.Leaves => h * 1.6,
            BlockMaterial.Plant => h * 2,
            _ => h,
        };
    }

    private static double Soil(BlockDef block)
    {
        if (IsClay(block.Id)) return 4.5;
        // schon festgedrückt: die Härte steht dort je Stufe, Treppe, Halbblock und Schornstein folgen ihrem Baustoff
        if (Earthen.Is(Shapes.Is(block.Id) ? Shapes.MaterialOf(block.Id) : block.Id)) return 2.2;
        return Sounds.Ground(block.Id) switch { SoundGround.Gravel => 3.4, SoundGround.Sand => 3.2, _ => 3 };
    }

    private static bool IsClay(ushort id) => id is BlockIds.Clay or BlockIds.RedClay;

    /// <summary>
    /// Wie gut das passende Werkzeug hier greift. In Kies, Schnee und Ton hilft auch die beste Schaufel weniger als in lockerer Erde.
    /// </summary>
    public static double Bite(BlockDef block, ToolInfo tool) =>
        block.Material == BlockMaterial.Soil && (IsClay(block.Id) || Sounds.Ground(block.Id) is SoundGround.Gravel or SoundGround.Snow)
            ? System.Math.Pow(tool.Speed, 0.8) : tool.Speed;
}
