using System;
using Godot;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Luftkissen (Paket Epochs, Content/Late): Unter der Schürze bläst es Wasser oder Staub hervor, die Schraube läuft nur mit laufendem Gebläse.</summary>
public sealed partial class BoatRig
{
    /// <summary>Schwebt es gerade auf seinem Luftkissen?</summary>
    public bool Hovering { get; set; }

    /// <summary>Der Block unter dem schwebenden Rumpf: Wasser spritzt, alles andere staubt.</summary>
    public ushort Beneath { get; set; }

    private float _blowCarry, _fan;

    private bool SkimsWater => Hovering && BlockRegistry.IsLiquid(Beneath);

    /// <summary>So hoch liegt die Wasserfläche im Rahmen des Boots: schwebend unter ihm, sonst beim Tiefgang.</summary>
    private float WaterLine => Hovering ? -(float)BoatBody.CushionRise : (float)Def.Draft;

    /// <summary>Drehung der Luftschraube in diesem Bild; sie läuft langsam an und aus.</summary>
    private float FanTurn(float power, float dt)
    {
        _fan = Mathf.MoveToward(_fan, Hovering ? 9 + power * 13 + MathF.Abs(_speed) * 0.5f : 0, dt * 14);
        return _fan * dt;
    }

    private void Blow(float dt, float pace)
    {
        if (!Hovering || ParticleRenderer.Boats is not { } air || !Node.IsInsideTree()) return;
        var g = Node.GlobalTransform;
        var light = ((byte)_sky, (byte)_block);
        _blowCarry += dt * (14 + pace * 3.5f);
        for (; _blowCarry >= 1; _blowCarry--)
        {
            // irgendwo am Rand der Schürze, meistens an den langen Seiten
            float half = (float)Def.HalfLength * 0.93f, wide = (float)Def.HalfWidth * 0.98f, t = GD.Randf() * 2 - 1;
            bool side = GD.Randf() < 0.72f;
            int way = air.Coin() ? 1 : -1;
            Vector3 at = side ? new(way * wide * (1 - 0.35f * MathF.Max(0, MathF.Abs(t) - 0.6f) / 0.4f), 0, t * half) : new(t * wide * 0.5f, 0, way * half), outward = side ? new(way, 0, 0) : new(0, 0, way);
            at.Y = WaterLine + 0.03f;
            air.SkirtBlow(g * at, g.Basis * outward, -g.Basis.Z * _speed, Beneath, light);
        }
    }
}
