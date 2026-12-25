using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Bauen mit Erde (<see cref="Earthen"/>): mit dem Holzstampfer verdichten, das Muster gestampfter Erde wechseln. Aufgerufen wird alles aus GameServer.Modern.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah.</summary>
    private bool UseEarthen(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        ushort held = s.Inventory.SelectedStack.Id;
        if (Earthen.IsRammer(held)) return Ram(s, pos);
        if (sneak || !Earthen.Reacts(id, held)) return false;
        SetPlant(pos, Earthen.Next(id));
        EmitSound(Sound.StepDirt, pos.Center, Sounds.PlaceGain, Sounds.PlacePitch);
        return true;
    }

    /// <summary>Ein Schlag mit dem Stampfer. Nach <see cref="Earthen.BlowsPerStep"/> Schlägen auf denselben Block ist er eine Stufe fester.</summary>
    private bool Ram(PlayerSession s, BlockPos pos)
    {
        if (Earthen.Rammed(_world, pos) is not { } next) return false;
        if (_tickCount < s.Ramming.ReadyAt) return true;
        int blows = s.Ramming.Pos == pos ? s.Ramming.Blows + 1 : 1;
        long ready = _tickCount + (long)(Earthen.BlowPause * TicksPerSecond) - 2; // zwei Takte Luft für die Leitung
        bool done = blows >= Earthen.BlowsPerStep;
        s.Ramming = (pos, done ? 0 : blows, ready);
        EmitSound(done ? Sound.EarthSet : Sound.EarthRam, StruckAt(s, pos));
        if (done)
        {
            var above = pos.Offset(0, 1, 0);
            if (next == Earthen.Packed && _world.GetBlock(above) is not BlockIds.Air and var grass && BlockRegistry.Get(grass) is { Replaceable: true, Render: not RenderKind.Liquid })
                SetPlant(above, BlockIds.Air); // hohes Gras ist mit eingestampft
            SetPlant(pos, next);
            _soil.Remove(pos);
        }
        WearSelected(s);
        return true;
    }

    /// <summary>Wo der Klotz auftrifft: auf der freien Seite, die dem Spieler am meisten zugewandt ist.</summary>
    private Vec3d StruckAt(PlayerSession s, BlockPos pos)
    {
        var to = s.Position + new Vec3d(0, Physics.PlayerBody.EyeHeight, 0) - pos.Center;
        int best = 0;
        double most = double.NegativeInfinity;
        for (int f = 0; f < 6; f++)
        {
            var (nx, ny, nz) = PowerNet.Dirs[f];
            double toward = to.X * nx + to.Y * ny + to.Z * nz;
            if (toward > most && !BlockRegistry.IsOpaque(_world.GetBlock(pos.Offset(nx, ny, nz)))) (best, most) = (f, toward);
        }
        return Prospecting.HitPoint(pos, best);
    }

    /// <summary>Setzen: Gestampfte Erde übernimmt das Muster der Wand, an die man sie setzt.</summary>
    private bool PlaceEarthen(BlockPos pos, ushort item, byte face, ref ushort? id)
    {
        if (Earthen.IsRammed(item) && face < 6 && _world.GetBlock(PowerNet.Step(pos, face ^ 1)) is var against && Earthen.IsRammed(against))
            id = Earthen.With(item, Earthen.LayersOf(against));
        return true;
    }
}
