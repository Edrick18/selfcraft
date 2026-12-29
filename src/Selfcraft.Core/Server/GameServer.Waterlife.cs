using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Pflanzen und Tiere in und auf den Gewässern (<see cref="Waterlife"/>): setzen, und was geschieht, wenn ihnen der Halt fehlt.</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Setzen: nur in stehendes oder Flusswasser und auf festen Grund. Was im Fluss wächst, bekommt dessen Strömung mit; was nur in ruhigem Wasser
    /// lebt, hält sich dort nicht. Schwimmendes kommt auf die Fläche, Korallenfels ist ein Block wie jeder andere.
    /// </summary>
    private bool PlaceWaterlife(BlockPos pos, ushort item, int look, ref ushort? id, ref string refusal)
    {
        if (Waterlife.IsReefRock(item) || item == BlockIds.VentStone) return false;
        ushort water = _world.GetBlock(pos);
        string name = BlockRegistry.Get(item).Name;
        id = null;
        if (Waterlife.IsAfloat(item))
        {
            refusal = Waterlife.Floats(item) ? $"{name}: schwimmt nur auf ruhigem Wasser." : $"{name}: braucht festen Grund, höchstens einen Block unter Wasser.";
            if (Waterlife.Holds(_world, pos, item) && Streams.IndexOf(_world.GetBlock(pos.Offset(0, -1, 0))) < 0) id = item;
            return true;
        }
        refusal = $"{name}: gehört ins Wasser.";
        if (!BlockRegistry.IsStillWater(water)) return true;
        refusal = $"{name}: braucht festen Grund.";
        if (!Waterlife.Holds(_world, pos, item)) return true;
        refusal = $"{name}: hier zieht die Strömung zu stark.";
        id = Waterlife.In(item, water);
        if (id == BlockIds.SunkenLog && Facings.Dir(look).Z != 0) id++; // liegt in Blickrichtung
        return true;
    }

    /// <summary>
    /// Wer eine Schwimmpflanze ins Wasser hält, setzt sie auf die Fläche: die Luft über dem Wasser an dieser Stelle; null, wenn es nicht darum geht.
    /// </summary>
    private BlockPos? SurfaceOver(BlockPos pos, ushort item)
    {
        if (!Waterlife.IsAfloat(item) && !Nature.Swims(item) || !BlockRegistry.IsStillWater(_world.GetBlock(pos))) return null;
        for (int k = 0; k < MostWaterOver; k++, pos = pos.Offset(0, 1, 0))
            if (_world.GetBlock(pos) == BlockIds.Air) return pos;
        return null;
    }

    private const int MostWaterOver = 6;

    /// <summary>Was seitlich oder unten an <paramref name="pos"/> haftete (<see cref="Waterlife.Clings"/>) und nun nichts Festes mehr neben sich hat, treibt ab.</summary>
    private void DropClinging(BlockPos pos)
    {
        ReadOnlySpan<(int X, int Y, int Z)> beside = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0)];
        foreach (var (dx, dy, dz) in beside)
            if (pos.Offset(dx, dy, dz) is var p && _world.GetBlock(p) is var id && Waterlife.Clings(id) && !Waterlife.Holds(_world, p, id)) WashAway(p, id);
    }

    private void WashAway(BlockPos p, ushort id)
    {
        ushort water = _world.Generator.WaterAt(p);
        _world.SetByPlayer(p, water);
        BroadcastBlock(p, water);
        foreach (var drop in BlockDrops.Roll(id, null, _rng)) DropFromBlock(p, drop);
    }

    /// <summary>
    /// Was über <paramref name="pos"/> im Wasser stand und nun keinen Halt mehr hat, treibt ab: bei Tang und hohem Laichkraut die ganze Pflanze
    /// darüber. Zurück bleibt das Wasser. Was auf dem Wasser schwimmt, bleibt liegen, solange es das noch tut. Falsch, wenn dort nichts von der Wasserwelt steht.
    /// </summary>
    private bool DropWaterlifeAbove(BlockPos pos)
    {
        var p = pos.Offset(0, 1, 0);
        DropClinging(pos);
        if (IsWaterPlant(_world.GetBlock(p)) && BlockRegistry.IsStillWater(_world.GetBlock(pos))) return true;
        if (!Waterlife.Is(_world.GetBlock(p))) return false;
        for (; _world.GetBlock(p) is var id && Waterlife.Is(id) && !Waterlife.Holds(_world, p, id); p = p.Offset(0, 1, 0))
            WashAway(p, id);
        return true;
    }
}
