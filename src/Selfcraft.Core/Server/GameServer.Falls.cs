using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Stürze der Tiere und Monster (<see cref="Falls"/>) und die Vorsicht der Tiere vor Kanten.</summary>
public sealed partial class GameServer
{
    /// <summary>Stirbt ein Monster im Sturz, gibt es nur Beute, wenn ein Spieler es höchstens so lange vorher getroffen hat (Sekunden).</summary>
    private const double FallCredit = 10;

    /// <summary>Fliehende weichen vor einer zu tiefen Kante aus: erst schräg, dann an ihr entlang (Bogenmaß).</summary>
    private static readonly double[] EdgeTurns = [0.8, -0.8, 1.6, -1.6];

    /// <summary>So viel langsamer versuchen sie es am steilen Hang vorher (Anteil vom Tempo).</summary>
    private static readonly double[] Brakes = [0.55, 0.3, 0.15];

    private void TickFall(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        var m = b.Beast;
        // Wasser fängt den Sturz ab; an Leine und Seil bestimmt der Mensch, wo es ist
        if (WaterCreatures.Is(def.Kind) || e.Body.InWater || e.Hook is not null || e.PulledBy is not null) { m.FallTop = null; return; }
        double y = e.Body.Position.Y;
        if (!e.Body.OnGround) { m.FallTop = System.Math.Max(m.FallTop ?? y, y); return; }
        if (m.FallTop is not { } top) return;
        m.FallTop = null;
        float hurt = Falls.Damage(def.Kind, top - y, e.Breed);
        if (hurt <= 0) return;
        e.Health -= hurt;
        TellHurt(e);
        if (e.Health > 0) return;
        if (def.Category != CreatureCategory.Monster) _toll.Fallen++;
        CreatureDies(e, def, drops: def.Category != CreatureCategory.Monster || Clock - m.HitAt < FallCredit);
    }

    /// <summary>
    /// Kein Tier läuft blind über eine Klippe: Ruhige bleiben an der Kante stehen. <paramref name="hurried"/> bremsen am steilen Hang, springen notfalls ein
    /// Stück oder laufen an der Kante entlang, und geht auch das nicht, bleiben sie stehen.
    /// </summary>
    private void MindEdges(ServerEntity e, CreatureBrain b, bool hurried, ref double wishX, ref double wishZ, ref double speed)
    {
        if (!e.Body.OnGround && !e.Body.InWater) speed = System.Math.Min(speed, b.Beast.EdgeSpeed);
        else b.Beast.EdgeSpeed = double.PositiveInfinity;
        if (speed <= 0 || !e.Body.OnGround || e.Body.InWater) return;
        if (!hurried && RushingWater(e, wishX, wishZ)) { speed = 0; Balk(b); return; }
        int lands = LandsAt(e, wishX, wishZ, speed);
        if (lands <= (hurried || e.Body.OverFence(_world) ? Falls.Painless : CalmDrop(e, b))) return; // oben auf einem Zaun bleibt keines
        if (hurried)
        {
            foreach (double slower in Brakes)
                if (LandsAt(e, wishX, wishZ, speed * slower) <= Falls.Painless) { b.Beast.EdgeSpeed = speed *= slower; return; }
            // Nur der Schwung trägt es zu weit: Dann bremst es, so stark es geht
            if (LandsAt(e, wishX, wishZ, speed * Brakes[^1], swing: false) <= Falls.Painless) { b.Beast.EdgeSpeed = speed *= Brakes[^1]; return; }
            int drop = Pressed(e) ? Falls.MaxDrop(e.Kind, e.Health, e.Breed) : Falls.Painless;
            if (lands <= drop) return;
            foreach (double turn in EdgeTurns)
            {
                double cos = System.Math.Cos(turn), sin = System.Math.Sin(turn), x = wishX * cos - wishZ * sin, z = wishX * sin + wishZ * cos;
                if (LandsAt(e, x, z, speed) > drop) continue;
                (wishX, wishZ) = (x, z);
                Face(e, x, z);
                return;
            }
        }
        speed = 0;
        Balk(b);
    }

    /// <summary>Zieht das Wasser gleich vor ihm so stark, dass es sich nicht halten könnte? Ruhige Tiere gehen da nicht hinein.</summary>
    private bool RushingWater(ServerEntity e, double dirX, double dirZ)
    {
        double ahead = e.Body.HalfWidth + 0.4;
        var at = (e.Body.Position + new Vec3d(dirX * ahead, -0.1, dirZ * ahead)).ToBlockPos();
        return Waters.IsWet(_world, at.X, at.Y, at.Z) && Waters.CurrentIn(_world, at).Length > Waters.Foothold;
    }

    /// <summary>Geht es so weit ohne Abhang weiter? Nur dann springt ein fliehendes Reh ab, denn in der Luft kann es vor keiner Kante bremsen.</summary>
    private bool LevelAhead(ServerEntity e, double dirX, double dirZ, double far)
    {
        var pos = e.Body.Position;
        int y = (int)System.Math.Floor(pos.Y + 0.01) - 1;
        for (double d = 0.5; d <= far; d += 0.5)
        {
            int x = (int)System.Math.Floor(pos.X + dirX * d), z = (int)System.Math.Floor(pos.Z + dirZ * d);
            if (!BlockRegistry.IsSolid(_world.GetBlock(x, y, z)) && !BlockRegistry.IsSolid(_world.GetBlock(x, y + 1, z))) return false;
        }
        return true;
    }

    /// <summary>
    /// So viele Blöcke tiefer kommt es auf, wenn es in dieser Richtung weiterläuft: 0 auf ebenem Boden. Wer rennt, fliegt über die Kante hinaus und
    /// landet am Hang erst weiter unten, darum folgt der Blick der Flugbahn. Wasser fängt auf. <paramref name="swing"/>: Der Schwung, den es noch hat, zählt mit.
    /// </summary>
    private int LandsAt(ServerEntity e, double dirX, double dirZ, double speed, bool swing = true)
    {
        const int Deep = 10;
        const double Braking = 10; // auf festem Boden verliert es so viel Tempo je Block
        var pos = e.Body.Position;
        double now = e.Body.Velocity.X * dirX + e.Body.Velocity.Z * dirZ, near = e.Body.HalfWidth + 0.4, far = near + System.Math.Max(now, speed) / Braking, ahead = near;
        int y = (int)System.Math.Floor(pos.Y + 0.01) - 1, from = -1;
        if (y - Deep < 1) return 0;
        while (Holds(ahead)) if ((ahead += 0.5) > far) return 0; // so weit braucht es zum Anhalten, weiter muss es nicht sehen
        // Der Sturz beginnt, wenn auch die Hinterbeine über die Kante sind
        double edge = ahead;
        while (edge > -e.Body.HalfWidth && !Holds(edge - 0.1)) edge -= 0.1;
        if (swing) speed = System.Math.Max(speed, now - Braking * (edge + e.Body.HalfWidth)); // so viel Schwung hat es dort noch
        for (double t = 0; ; t += Dt)
        {
            int x = (int)System.Math.Floor(pos.X + dirX * (edge + speed * t)), z = (int)System.Math.Floor(pos.Z + dirZ * (edge + speed * t));
            int fallen = (int)(EntityBody.Gravity / 2 * t * t);
            if (fallen >= Deep) return Deep;
            if (!_world.IsLoaded(x, y, z)) return 0;
            for (int d = from; d <= fallen; d++)
            {
                ushort id = _world.GetBlock(x, y - d, z);
                if (BlockRegistry.IsLiquid(id)) return 0;
                if (BlockRegistry.IsSolid(id) || _world.Spans.Carries(x, y - d, z)) return System.Math.Max(0, d);
            }
            from = fallen;
        }

        bool Holds(double at)
        {
            int x = (int)System.Math.Floor(pos.X + dirX * at), z = (int)System.Math.Floor(pos.Z + dirZ * at);
            return !_world.IsLoaded(x, y, z) || BlockRegistry.IsSolid(_world.GetBlock(x, y, z)) || BlockRegistry.IsSolid(_world.GetBlock(x, y + 1, z))
                || _world.Spans.Carries(x, y, z) || _world.Spans.Carries(x, y + 1, z); // Hängebrücke, Zugbrücke
        }
    }
}
