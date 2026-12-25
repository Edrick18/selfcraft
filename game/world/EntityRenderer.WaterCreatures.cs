using System;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Wasserwelt: Schwimmt oder fliegt das Tier, und spritzt es gerade, weil es hineinspringt oder auftaucht?</summary>
public partial class EntityRenderer
{
    /// <summary>Ein Frosch ist gerade ins Wasser gesprungen.</summary>
    public event Action<Vec3d>? FrogPlopped;

    /// <summary>Ein großes Tier oder eine Möwe ist gerade ins Wasser gestoßen: wo, und wie kräftig es spritzt.</summary>
    public event Action<Vec3d, float>? BigSplashed;

    /// <summary>1: Es schwimmt; 0: Es steht am Boden; −1: Es ist in der Luft (Vögel, der springende Delfin).</summary>
    private float WetOf(Visual v, ClientEntity e, float distance)
    {
        if (e.Kind is EntityKind.Crayfish or EntityKind.ShoreCrab or EntityKind.Jellyfish or >= EntityKind.SeaTurtle and <= EntityKind.Whale) return 1;
        if (distance > 64) return v.Wet ? 1 : WaterCreatures.Flies(e.Kind) && !Grounded(v.Current) ? -1 : 0;
        var p = v.Current;
        double? top = Waters.SurfaceAt(_client.World, p.X, p.Y + 0.02, p.Z, 0, 0);
        bool wet = top is { } level && p.Y < level - 0.04;
        if (e.Kind == EntityKind.Dolphin)
        {
            // Er ist im Wasser, bis auch der Bauch heraus ist; hinaus und hinein spritzt es
            if (wet != v.Wet && distance < 48) Splashes(v, wet, 0.7f, 1);
            v.Wet = wet;
            return 1;
        }
        if (wet != v.Wet && wet)
        {
            var at = p with { Y = top!.Value };
            if (e.Kind == EntityKind.Frog)
            {
                FishSplashed?.Invoke(at, 0.35f);
                FrogPlopped?.Invoke(at);
            }
            else if (e.Kind == EntityKind.Gull) Splashes(v, true, 0.3f, 0.4f);
            else if (e.Kind == EntityKind.Seal) Splashes(v, true, 0.5f, 0.6f);
        }
        v.Wet = wet;
        return wet ? 1 : WaterCreatures.Flies(e.Kind) && !Grounded(p) ? -1 : 0;
    }

    private void Splashes(Visual v, bool into, float force, float loud)
    {
        // Wer hinausspringt, ist schon über der Fläche: Sie liegt ein Stück darunter
        if (Waters.SurfaceAt(_client.World, v.Current.X, v.Current.Y + 0.02, v.Current.Z, into ? 0 : 1, 1) is not { } top) return;
        var at = v.Current with { Y = top };
        FishSplashed?.Invoke(at, into ? force : force * 0.6f);
        if (into) BigSplashed?.Invoke(at, loud);
    }

    /// <summary>Ist dicht unter den Füßen fester Boden?</summary>
    private bool Grounded(Vec3d feet) => BlockRegistry.IsSolid(_client.World.GetBlock((feet - new Vec3d(0, 0.3, 0)).ToBlockPos()));
}
