using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Wildnis, Gruppe Klimazonen: Eis über Wasser, stehende Säulenkakteen, stechende Kakteen
public sealed partial class GameServer
{
    /// <summary>Schaden je Sekunde, solange man einen Kaktus berührt: man merkt es, stirbt aber nicht beim Vorbeistreifen.</summary>
    public const float ThornDamage = 0.5f;

    /// <summary>So nahe (Blöcke) am Kaktus stechen die Dornen; der Körper selbst kommt nicht näher als bis an seine Kante.</summary>
    private const double ThornReach = 0.08;

    /// <summary>
    /// Was an der Stelle eines abgebauten Blocks bleibt: aufgehacktes Eis über Wasser oder auf einem See (am Ufer reicht er nur einen Block
    /// tief) wird wieder Wasser, ebenso Schollen; unter der Schneedecke kommt die Pflanze hervor, hinter einer Verkleidung steht der
    /// Konstruktionsblock, sonst Luft.
    /// </summary>
    private ushort LeftBehind(BlockPos pos, ushort broken)
    {
        if ((SnowLayers.Is(broken) || broken == SnowLayers.SnowBlock) && _underSnow.Remove(pos, out var plant))
        {
            EnsureBlockTimer(pos, plant); // Setzlinge und geschnittenes Gras wachsen weiter
            return plant;
        }
        return IceFloes.Is(broken) || Angling.InWater(broken) || Waterlife.Is(broken) || BlockIds.IsIce(broken) && (BlockRegistry.IsLiquid(_world.GetBlock(pos.Offset(0, -1, 0))) || IsLakeSurface(pos)) ? _world.Generator.WaterAt(pos) : BehindCover(pos, broken);
    }

    /// <summary>Alle Glieder eines Säulenkaktus über <paramref name="pos"/> fallen, sobald ihnen der Halt fehlt.</summary>
    private void DropCactusAbove(BlockPos pos)
    {
        for (var p = pos.Offset(0, 1, 0); _world.GetBlock(p) is var part && BlockIds.IsColumnCactus(part); p = p.Offset(0, 1, 0))
        {
            _world.SetByPlayer(p, BlockIds.Air);
            BroadcastBlock(p, BlockIds.Air);
            foreach (var drop in BlockDrops.Roll(part, null, _rng)) DropFromBlock(p, drop);
        }
    }

    /// <summary>Einmal je Sekunde: Wer an einem Kaktus lehnt oder darauf steht, wird gestochen.</summary>
    private void PrickPlayer(PlayerSession s)
    {
        if (TouchesCactus(s.Position)) HurtPlayer(s, ThornDamage, DamageCause.Thorns);
    }

    private bool TouchesCactus(Vec3d feet)
    {
        const double half = PlayerBody.HalfWidth + ThornReach;
        double x0 = feet.X - half, x1 = feet.X + half, y0 = feet.Y - ThornReach, y1 = feet.Y + PlayerBody.Height, z0 = feet.Z - half, z1 = feet.Z + half;
        for (int y = (int)System.Math.Floor(y0); y <= (int)System.Math.Floor(y1); y++)
        for (int z = (int)System.Math.Floor(z0); z <= (int)System.Math.Floor(z1); z++)
        for (int x = (int)System.Math.Floor(x0); x <= (int)System.Math.Floor(x1); x++)
        {
            ushort id = _world.GetBlock(x, y, z);
            if (!BlockIds.IsCactus(id) && !Content.FloraIds.Stings(id)) continue;
            var (bx0, by0, bz0, bx1, by1, bz1) = BlockRegistry.Get(id).Box;
            if (x1 > x + bx0 / 16.0 && x0 < x + bx1 / 16.0 && z1 > z + bz0 / 16.0 && z0 < z + bz1 / 16.0
                && y1 > y + by0 / 16.0 && y0 < y + by1 / 16.0) return true;
        }
        return false;
    }
}
