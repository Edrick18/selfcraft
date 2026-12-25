using System;
using System.Collections.Generic;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>Stein schlagen und Holz schnitzen: Jeder Würfel, der abspringt, fliegt als Splitter in seiner Farbe davon.</summary>
public partial class ParticleRenderer
{
    private const int MostFlakes = 40;

    public void OnFlaked(BlockPos pos, Workpiece before, IReadOnlyList<(int X, int Y)> gone)
    {
        _sim.SpawnLight = LightAt(pos);
        int each = Math.Max(1, (gone.Count + MostFlakes - 1) / MostFlakes);
        for (int i = 0; i < gone.Count; i += each)
        {
            var (x, y) = gone[i];
            var (r, g, b, _) = TextureAtlas.PixelHi(Models.WorkTile(before, x, y), x * 2 + 1, y * 2 + 1);
            float dx = (x - 7.5f) / 7.5f, dz = (y - 7.5f) / 7.5f;
            _sim.Flake(pos.X + (x + 0.5) / 16, pos.Y + 0.12, pos.Z + (y + 0.5) / 16, dx, dz, (r, g, b));
        }
    }
}
