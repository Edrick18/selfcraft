using System;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Splitter und Spritzer, wenn ein Eisbrecher das Eis bricht (<see cref="BoatRig"/>). Das Licht bringt das Boot mit.</summary>
public partial class ParticleRenderer
{
    private static readonly (byte R, byte G, byte B)[] IceColors = [(196, 224, 236), (164, 206, 222), (222, 238, 244), (134, 184, 204)];

    /// <summary>So viele Splitter und Tropfen fliegen je Seite, wenn es kräftig bricht.</summary>
    private const int IceChips = 26, IceDrops = 14;

    /// <summary>
    /// Bricht hier eine Scholle oder der Schnee darauf? Dann kommen die Splitter vom Bug, nicht aus jedem Block: Deren Licht einzeln zu suchen
    /// wäre in jeder Sekunde Fahrt mehrmals zu teuer.
    /// </summary>
    private bool IceGivesWay(BlockPos pos, ushort oldBlock, ushort newBlock) =>
        IceFloes.Is(newBlock) || oldBlock == BlockIds.SnowLayer && IceFloes.Is(_client.World.GetBlock(pos.Offset(0, -1, 0)));

    /// <summary>
    /// Rings um den Bug bricht es. <paramref name="boat"/>: Lage des Boots in der Szene, <paramref name="sail"/>: seine Fahrt, sie steckt auch in den
    /// Splittern (<see cref="BowIce.Splinter"/>).
    /// </summary>
    public void IceBreaks(BoatDef def, Transform3D boat, Vector3 sail, int way, float hard, bool snowy, Random rng, (byte Sky, byte Block) light)
    {
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < (IceChips + IceDrops) * (0.5f + 0.5f * hard); i++)
            {
                var f = BowIce.Splinter(def, side, way, hard, rng);
                Vector3 at = boat * new Vector3(f.At.X, f.At.Y, f.At.Z), v = boat.Basis * new Vector3(f.Speed.X, f.Speed.Y, f.Speed.Z) + sail;
                if (i % (IceChips + IceDrops) >= IceChips)
                {
                    WaterDrop(at, v, f.Size * 0.4f, f.Life, light);
                    continue;
                }
                var (r, g, b) = snowy && i % 3 != 0 ? ((byte)236, (byte)242, (byte)248) : IceColors[_rng.Next(IceColors.Length)];
                var p = FromScene(at);
                _sim.Add(new Particle
                {
                    Kind = ParticleKind.Chip, R = r, G = g, B = b, SkyLight = light.Sky, BlockLight = light.Block,
                    X = p.X, Y = p.Y, Z = p.Z, Vx = v.X, Vy = v.Y, Vz = v.Z,
                    Life = f.Life, Size = f.Size, Angle = R(0, MathF.Tau), Spin = R(-9, 9), Phase = R(0, MathF.Tau),
                });
            }
    }
}
