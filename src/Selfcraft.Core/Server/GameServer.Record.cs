using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Statistik: Der Server zählt für jeden Spieler mit (<see cref="PlayerRecord"/>). Nur auf Nachfrage erfährt der Spieler sie, und nur die eigene.</summary>
public sealed partial class GameServer
{
    private double _recordedDay = double.NaN;

    /// <summary>Für Tests: die laufende Statistik eines Spielers.</summary>
    public PlayerRecord? RecordOf(string name) => _players.Values.FirstOrDefault(p => p.Name == name)?.Record;

    /// <summary>Beim Beitreten. Ein Stand von früher hat noch keine: Dann beginnt sie heute.</summary>
    private void BeginRecord(PlayerSession s, PlayerRecord? saved) => s.Record = saved ?? PlayerRecord.Begin(_calendar.TotalDays);

    private void SendRecord(PlayerSession s) => s.Conn.Send(new RecordMsg(s.Record));

    /// <summary>Jeden Takt, bevor <see cref="TickSurvival"/> die Lage des letzten Takts überschreibt.</summary>
    private void TickRecords()
    {
        double day = _calendar.TotalDays, passed = day - _recordedDay;
        _recordedDay = day;
        if (passed is not (> 0 and < 0.1)) passed = 0; // beim Start und wenn ein Admin die Uhr stellt
        foreach (var s in _players.Values)
        {
            s.Record.Seconds += Dt;
            s.Record.Days += passed;
            if (s.Dead || s.SleepPos is not null || Spectating(s)) continue;
            var d = s.Position - s.LastTickPosition;
            var way = WayOf(s);
            s.Record.Travel(way, way is TravelWay.Swim or TravelWay.Fly ? d.Length : System.Math.Sqrt(d.X * d.X + d.Z * d.Z));
        }
    }

    private TravelWay WayOf(PlayerSession s)
    {
        if (s.Boat is not null || s.Aboard) return TravelWay.Boat;
        if (s.Wagon is not null) return TravelWay.Rail;
        if (s.Mounted != 0) return TravelWay.Ride;
        if (s.Mode.Fly != Content.Modes.FlyMode.Off || IsGliding(s.Id)) return TravelWay.Fly;
        if (BlockRegistry.IsLiquid(_world.GetBlock((s.Position + new Vec3d(0, 0.9, 0)).ToBlockPos()))) return TravelWay.Swim; // bis zur Brust; wer watet, geht
        if (s.Sneaking) return TravelWay.Sneak;
        return Aiming.Runs(s.Speed, WorldRules.WalkPace(_info.Settings)) ? TravelWay.Run : TravelWay.Walk;
    }

    /// <summary>
    /// Abbauen, und zählen, ob an der Stelle wirklich etwas wegkam. Es zählt der Block, den man selbst getroffen hat, nicht was mit ihm fällt. Eine reife Pflanze ist
    /// geerntet und nicht abgebaut.
    /// </summary>
    private void BreakAndCount(PlayerSession s, BlockPos pos)
    {
        ushort before = _world.GetBlock(pos);
        HandleBreak(s, pos);
        if (before == BlockIds.Air || _world.GetBlock(pos) == before) return;
        if (Farming.CropOf(before) is { } crop) { if (before == crop.RipeStage) s.Record.Harvested++; }
        else s.Record.Broken++;
    }

    /// <summary>Setzen, und zählen, ob es dabei blieb: Der Block steht, oder das Stück ist aus der Hand.</summary>
    private void PlaceAndCount(PlayerSession s, PlaceBlockMsg p)
    {
        ItemStack Held() => p.Slot < Inventory.FirstContent ? s.Inventory[p.Slot] : ItemStack.Empty;
        ushort before = _world.GetBlock(p.Pos);
        var held = Held();
        HandlePlace(s, p.Pos, p.Slot, p.Face, p.Spot);
        if (held.IsEmpty) return;
        ushort after = _world.GetBlock(p.Pos);
        if ((after == before || after == BlockIds.Air) && Held().Id == held.Id && Held().Count >= held.Count) return;
        s.Record.Placed++;
        ReachEpoch(s, held.Id);
    }

    /// <summary>Selbst hergestellt, gleich ob im Raster, geklopft, geformt, geschmiedet oder an der Waffenbank.</summary>
    private void CountMade(PlayerSession s, ItemStack made)
    {
        if (made.IsEmpty) return;
        s.Record.Made += made.Count;
        ReachEpoch(s, made.Id);
    }

    private void ReachEpoch(PlayerSession s, ushort item)
    {
        if (!Creative(s) && PlayerRecord.EpochOf(item) is { } epoch) s.Record.Reach(epoch, _calendar.TotalDays);
    }

    private static ItemStack CountFish(PlayerSession? s, ItemStack fish)
    {
        if (s is not null && !fish.IsEmpty) s.Record.Fish++;
        return fish;
    }
}
