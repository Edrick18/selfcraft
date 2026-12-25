using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Was ein Eisbrecher gerade vor dem Bug hat. Das Spiel sieht selbst nach, für das eigene Boot wie für fremde; gesucht wird nur in Fahrt.</summary>
public partial class EntityRenderer
{
    /// <summary>Stellen vor dem Bug: zu den Seiten als Anteil der halben Breite, voraus in Blöcken ab der Spitze.</summary>
    private static readonly double[] IceAcross = [-0.7, 0, 0.7], IceAhead = [0.1, 0.6, 1.1];

    private readonly List<HullShape> _hulls = new();

    /// <summary>Liegt dieses Boot zwischen Schollen, bleibt sein Inneres frei davon (<see cref="BlockMaterials.SetHulls"/>).</summary>
    private void KeepFloesOut(BoatView b, BoatRig rig)
    {
        if (!rig.Afloat || _hulls.Count >= BlockMaterials.MaxHulls) return;
        int y = (int)System.Math.Floor(b.Position.Y + b.Def.Draft - 0.4);
        for (int k = -1; k <= 1; k++)
        {
            var p = Boats.ToWorld(b.Position, b.Yaw, new Vec3d(0, 0, k * (b.Def.HalfLength - 0.3)));
            if (!IceFloes.Is(_client.World.GetBlock((int)System.Math.Floor(p.X), y, (int)System.Math.Floor(p.Z)))) continue;
            _hulls.Add(rig.Hull);
            return;
        }
    }

    private void ShowIce(BoatView b, BoatRig rig)
    {
        (b.IceCrack, b.IceCrush) = (rig.TakeCrack(), rig.TakeCrush());
        float share = 0;
        bool snowy = false;
        if (System.Math.Abs(b.Speed) > 0.15 && b.Finished)
        {
            double way = b.Speed < 0 ? -1 : 1;
            int y = (int)System.Math.Floor(b.Position.Y + b.Def.Draft - 0.4);
            foreach (double across in IceAcross)
            foreach (double ahead in IceAhead)
            {
                var p = Boats.ToWorld(b.Position, b.Yaw, new Vec3d(across * b.Def.HalfWidth, 0, -way * (b.Def.HalfLength + ahead)));
                int x = (int)System.Math.Floor(p.X), z = (int)System.Math.Floor(p.Z);
                if (!IceFloes.Breaks(_client.World, x, y, z)) continue;
                share += 1f / IceAcross.Length;
                snowy |= _client.World.GetBlock(x, y, z) == BlockIds.SnowyIce || _client.World.GetBlock(x, y + 1, z) == BlockIds.SnowLayer;
                break;
            }
        }
        rig.IceAtBow = share;
        if (share > 0) rig.IceIsSnowy = snowy;
    }
}
