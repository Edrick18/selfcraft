using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Was die Elektrowerkzeuge Neues können (vorläufig, Entwurf von Claude): Der Bohrhammer treibt sich mehrere Blöcke tief durch Fels und
/// Erz, die Kettensäge fällt die Nachbarbäume gleich mit. Jeder Block kostet einen Schlag Ladung, Schleichen schaltet es ab. Von selbst
/// nehmen sie nur, was gewachsen ist: Was ein Spieler gebaut hat, fällt nur, wenn er darauf zielt.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Bohrhammer ----------------

    /// <summary>Wohin sich der Bohrhammer weiterbohrt: weg von der getroffenen Seite. Null, wenn er es hier nicht tut.</summary>
    private (int X, int Y, int Z)? DrillDirection(PlayerSession s, BlockPos pos, ushort block)
    {
        var held = s.Inventory.SelectedStack;
        if (s.Sneaking || held.Id != ItemIds.PowerDrill || ElectricItems.IsEmpty(held) || !ElectricItems.Drills(block)) return null;
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        // Der Blick kann hier ein wenig älter sein als der Abbau; trifft er den Block nicht (mehr), gilt die Linie zu seiner Mitte
        foreach (var look in (Vec3d[])[Hunting.Direction(s.Yaw, s.Pitch), pos.Center - eye])
            if (VoxelRaycast.Cast(_world, eye, look, ReachDistance + 1, VoxelRaycast.IsSelectable, fit: true) is { } hit && hit.Block == pos
                && (hit.NormalX, hit.NormalY, hit.NormalZ) != (0, 0, 0))
                return (-hit.NormalX, -hit.NormalY, -hit.NormalZ);
        return null;
    }

    /// <summary>Die Blöcke derselben Art dahinter, solange sie gewachsen sind und die Ladung reicht.</summary>
    private void DrillOn(PlayerSession s, BlockPos hit, ushort block, (int X, int Y, int Z) ahead)
    {
        for (int i = 1; i <= ElectricItems.DrillDepth; i++)
        {
            var p = hit.Offset(ahead.X * i, ahead.Y * i, ahead.Z * i);
            if (ItemRegistry.Tool(s.Inventory.SelectedStack) is not { } tool || !WorldConstants.IsInsideHeight(p.Y)
                || _world.GetBlock(p) != block || !HasGrown(p, block) || !ClaimAllows(s, p, Content.ClaimRight.All) || Reinforced(p)) return;
            RemoveBlock(p);
            foreach (var drop in BlockDrops.Roll(block, tool, _rng)) DropFromBlock(p, drop);
            WearSelected(s);
        }
    }

    /// <summary>Chunks, wie die Welt sie erzeugt hat, für <see cref="HasGrown"/>; wer bohrt, bleibt meist in denselben.</summary>
    private readonly Dictionary<ChunkPos, Chunk> _asGrown = new();

    /// <summary>
    /// Steht der Block noch so da, wie die Welt ihn erzeugt hat? Gebrochener Fels ist auch Baustoff, am Block selbst sieht man es nicht;
    /// verglichen wird deshalb mit der Welterzeugung. Eine Mauer aus Granit in Kalkstein oder über der Erde bleibt so stehen.
    /// </summary>
    private bool HasGrown(BlockPos p, ushort block)
    {
        if (!_asGrown.TryGetValue(p.Chunk, out var chunk))
        {
            if (_asGrown.Count >= 8) _asGrown.Clear();
            _asGrown[p.Chunk] = chunk = _world.Generator.Generate(p.Chunk);
        }
        const int m = WorldConstants.ChunkMask;
        return chunk.Get(p.X & m, p.Y & m, p.Z & m) == block;
    }

    // ---------------- Kettensäge ----------------

    /// <summary>
    /// Nach dem gefällten Baum die nächsten daneben. Angefangen wird nur, wofür die Ladung reicht, sonst hinge eine halbe Krone in der
    /// Luft. Gesetzte Stämme gehören zu keinem Baum (<see cref="Trees.IsPlacedLog"/>) und bleiben stehen.
    /// </summary>
    private void SawNeighbors(PlayerSession s, BlockPos felled)
    {
        if (s.Sneaking || s.Inventory.SelectedStack.Id != ItemIds.Chainsaw) return;
        int more = ElectricItems.SawTrees;
        foreach (var foot in Trees.FeetNear(_world, felled, ElectricItems.SawReach))
        {
            if (more == 0) break;
            int logs = Trees.Find(_world, foot).Count(p => Trees.IsLog(_world.GetBlock(p)));
            if (logs == 0 || ElectricItems.ChargeOf(s.Inventory.SelectedStack) < logs) continue; // schon mitgefallen (zweiter Fuß eines dicken Stamms) oder zu groß
            FellTree(s, foot);
            more--;
        }
    }
}
