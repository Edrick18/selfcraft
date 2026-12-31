using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Eis und Firn frieren und tauen mit den Jahreszeiten. Der Stand einer Stelle hängt nur von Ort und Tag ab (<see cref="SeasonFrost"/>): Er
/// wird beim Laden eines Chunks eingestellt und danach einmal je Spieltag, für alle geladenen Chunks gleich, ob ein Spieler in der Nähe ist
/// oder nicht. Deshalb gilt ein Chunk dadurch auch nicht als verändert und wird nicht gespeichert. Getauscht wird nur, was die Erzeugung oder
/// die Jahreszeit selbst hingesetzt hat, und nur unter freiem Himmel; Bauten der Spieler bleiben, wie sie sind.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So nahe (Blöcke) an Wasserrad und Pumpe friert nichts: Die Strömung hält das Wasser offen, Mühlen und Leitungen laufen auch im Winter.</summary>
    public const int CurrentKeepsOpen = 8;

    /// <summary>In diesem Teil eines Spieltags kommen alle geladenen Chunks einmal an die Reihe.</summary>
    private const double SeasonShare = 0.25;

    /// <summary>Höchstens so viele Chunks je Takt, auch nach einem Zeitsprung: dann ist die ganze Umgebung nach wenigen Sekunden nachgeholt.</summary>
    private const int SeasonChunksPerTick = 8;

    /// <summary>Ab so vielen Änderungen auf einmal geht der ganze Chunk neu an die Spieler statt jeder Block einzeln.</summary>
    private const int SeasonResend = 48;

    private readonly Queue<Chunk> _seasonQueue = new();
    private int _seasonDay = -1, _seasonTotal;
    private bool _seasonJump;

    /// <summary>Für Tests und den Probelauf: Chunks, die noch auf den Stand des heutigen Tages warten.</summary>
    public int PendingSeasonChunks
    {
        get
        {
            int waiting = 0;
            RunOnTick(() => waiting = !_world.Seasons ? 0 : _calendar.Day == _seasonDay ? _seasonQueue.Count : int.MaxValue);
            return waiting;
        }
    }

    /// <summary>Ein neuer Chunk ist da: laufende Blöcke merken und Eis und Firn auf den heutigen Tag stellen, bevor ihn jemand sieht.</summary>
    private void ChunkArrived(Chunk chunk)
    {
        ScanChunk(chunk);
        FarChunkArrived(chunk);
        MyceliumArrived(chunk);
        SnowArrived(chunk);
        if (!_world.Seasons) return;
        // Ob eine Stelle freien Himmel hat, steht erst fest, wenn alle Chunks darüber da sind
        for (int cy = WorldConstants.ChunkColumnHeight - 1; cy >= 0; cy--)
        {
            if (_world.GetChunk(new ChunkPos(chunk.Pos.X, cy, chunk.Pos.Z)) is not { } c) break;
            if (c.Season is { Settled: false }) SettleSeason(c);
        }
        if (!chunk.Modified || chunk.IsUniform || !HasCurrent(chunk)) return;
        var o = chunk.Pos.Origin;
        const int s = WorldConstants.ChunkSize;
        SettleSeasonsIn(o.Offset(-CurrentKeepsOpen, -CurrentKeepsOpen, -CurrentKeepsOpen), o.Offset(s + CurrentKeepsOpen, s + CurrentKeepsOpen, s + CurrentKeepsOpen));
    }

    /// <summary>Steht ein Wasserrad oder eine Pumpe im Chunk oder fließt dort Wasser?</summary>
    private static bool HasCurrent(Chunk chunk)
    {
        const int n = WorldConstants.ChunkSize;
        for (int y = 0; y < n; y++)
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
            if (chunk.Get(x, y, z) is var id && (BlockRegistry.IsFlowingWater(id) || KeepsWaterMoving(id) || Chiseled.Is(id))) return true;
        return false;
    }

    /// <summary>Wasserrad, Schöpfrad oder Pumpe.</summary>
    private static bool KeepsWaterMoving(ushort id) => Rotors.Is(id) && Rotors.State(id).IsWater || Facings.Base(id) == BlockIds.Pump || Draft.IsScoop(id);

    /// <summary>Alle schon eingestellten Chunks in diesem Bereich gleich noch einmal prüfen, etwa um ein neues Wasserrad oder eine Pumpe.</summary>
    private void SettleSeasonsIn(BlockPos from, BlockPos to)
    {
        ChunkPos a = from.Chunk, b = to.Chunk;
        for (int cy = a.Y; cy <= b.Y; cy++)
        for (int cz = a.Z; cz <= b.Z; cz++)
        for (int cx = a.X; cx <= b.X; cx++)
            if (_world.GetChunk(new ChunkPos(cx, cy, cz)) is { Season.Settled: true } chunk) SettleSeason(chunk);
    }

    /// <summary>Je Takt: an einem neuen Tag alle geladenen Chunks vormerken und gleichmäßig abarbeiten, nach einem Zeitsprung so schnell es geht.</summary>
    private void TickSeasons()
    {
        if (!_world.Seasons) return;
        int day = _calendar.Day;
        if (day != _seasonDay) QueueSeasons(day);
        if (_seasonQueue.Count == 0) return;
        double passed = _seasonJump ? 1 : (_calendar.TotalDays - day) / SeasonShare;
        int left = passed >= 1 ? 0 : (int)(_seasonTotal * (1 - passed));
        for (int i = 0; i < SeasonChunksPerTick && _seasonQueue.Count > left; i++)
        {
            var chunk = _seasonQueue.Dequeue();
            if (_world.GetChunk(chunk.Pos) == chunk && chunk.Season!.Day != day) SettleSeason(chunk);
        }
    }

    private void QueueSeasons(int day)
    {
        _seasonJump = _seasonDay >= 0 && day != _seasonDay + 1;
        _seasonDay = day;
        _seasonQueue.Clear();
        var waiting = _world.All.Where(c => c.Season is { Settled: true } s && s.Day != day);
        // Nach einem Zeitsprung zuerst, was die Spieler sehen; sonst verstreut, damit keine Kante durch die Landschaft wandert
        foreach (var c in waiting.OrderBy(c => _seasonJump ? PlayerDistance(c.Pos) : Hashing.Unit(_info.Seed, c.Pos.X, c.Pos.Y, c.Pos.Z))) _seasonQueue.Enqueue(c);
        _seasonTotal = _seasonQueue.Count;
    }

    private double PlayerDistance(ChunkPos p)
    {
        double nearest = double.MaxValue;
        foreach (var s in _players.Values)
            nearest = System.Math.Min(nearest, System.Math.Pow(p.X - s.ChunkX, 2) + System.Math.Pow(p.Z - s.ChunkZ, 2));
        return nearest;
    }

    /// <summary>Was beim Einstellen eines Chunks für alle Stellen gleich ist, dazu die Änderungen.</summary>
    private sealed class SeasonPass
    {
        public required Chunk Chunk { get; init; }
        public required SeasonFrost Frost { get; init; }

        /// <summary>Über dem Chunk hat jemand gebaut, er selbst ist aber unverändert.</summary>
        public required bool RoofAbove { get; init; }

        /// <summary>Hier oder in einem Nachbarchunk hat jemand etwas verändert: Es kann Wasser fließen, etwas an einem Block hängen oder eine Grube warten.</summary>
        public required bool Touched { get; init; }
        public required List<BlockPos> Currents { get; init; }

        /// <summary>Spieltage, seit der Chunk zuletzt eingestellt wurde; 0 gleich nach dem Laden.</summary>
        public required int Days { get; init; }
        public List<(BlockPos Pos, ushort Id)> Changes { get; } = new();
    }

    /// <summary>Alle wechselnden Stellen eines Chunks auf den heutigen Tag stellen und die Änderungen an die Spieler schicken.</summary>
    private void SettleSeason(Chunk chunk)
    {
        var season = chunk.Season!;
        int days = season.Settled ? _calendar.Day - season.Day : 0;
        season.Day = _calendar.Day;
        bool roof = false;
        for (int cy = chunk.Pos.Y + 1; cy < WorldConstants.ChunkColumnHeight && !chunk.Modified; cy++)
            roof |= _world.GetChunk(new ChunkPos(chunk.Pos.X, cy, chunk.Pos.Z)) is { Modified: true };
        bool touched = chunk.Modified || _world.GetChunk(chunk.Pos with { Y = chunk.Pos.Y - 1 }) is { Modified: true };
        foreach (var (dx, _, dz) in Sides) touched |= _world.GetChunk(new ChunkPos(chunk.Pos.X + dx, chunk.Pos.Y, chunk.Pos.Z + dz)) is { Modified: true };
        var pass = new SeasonPass
        {
            Chunk = chunk, Frost = _climate.FrostOn(_calendar.Day, _calendar), RoofAbove = roof, Touched = touched, Currents = CurrentsNear(chunk.Pos), Days = days,
        };
        foreach (ref readonly var spot in season.Spots.AsSpan())
        {
            if (spot.Kind == SeasonKind.Ice) SettleIce(pass, spot);
            else if (spot.Kind == SeasonKind.Firn) SettleFirn(pass, spot);
            else SettlePatch(pass, spot);
        }
        SendSeason(pass);
    }

    private List<BlockPos> CurrentsNear(ChunkPos chunk)
    {
        var o = chunk.Origin;
        bool Near(int at, int from) => at >= from - CurrentKeepsOpen && at < from + WorldConstants.ChunkSize + CurrentKeepsOpen;
        var currents = new List<BlockPos>();
        foreach (var p in _active)
            if (Near(p.X, o.X) && Near(p.Z, o.Z) && Near(p.Y, o.Y) && KeepsWaterMoving(_world.GetBlock(p))) currents.Add(p);
        return currents;
    }

    private static BlockPos PosOf(Chunk chunk, in SeasonSpot spot) => new(chunk.Pos.Origin.X + spot.X, spot.Y, chunk.Pos.Origin.Z + spot.Z);

    /// <summary>
    /// Wasser oder Eis. Neben fließendem Wasser, an Wasserrädern und Pumpen bleibt es offen, auch im Radhaus unter Dach. Es friert nicht zu, wo gerade
    /// ein Spieler schwimmt, und taut nicht, solange etwas darauf steht (Fackel, Setzling), das sonst in der Luft hinge.
    /// </summary>
    private void SettleIce(SeasonPass pass, in SeasonSpot spot)
    {
        var pos = PosOf(pass.Chunk, spot);
        ushort now = _world.GetBlock(pos);
        bool ice = BlockIds.IsIce(now);
        if (!ice && !BlockRegistry.IsStillWater(now) && !IceFloes.Is(now)) return;
        bool freeze = pass.Frost.Ice(spot.Mean, spot.Y) < spot.Cold;
        if (IceFloes.Is(now)) { SettleFloe(pass, spot, pos, now, freeze); return; }
        bool current = (freeze || ice) && KeptOpen(pass, pos);
        freeze &= !current && !BoatAt(pos, ice ? 0 : IceGap); // um ein Boot bleibt offen, und in einem Rumpf steckt kein Eis
        if (freeze == ice && !pass.RoofAbove) return;
        ushort above = _world.GetBlock(pos.Offset(0, 1, 0));
        bool stands = BlockRegistry.Get(above).NeedsSupport && !SnowLayers.Is(above) && !IsWaterPlant(above) && !IsWildGrowth(above);
        if (stands || !current && !OpenSky(pos.Offset(0, 1, 0))) { KeepSeason(pass, ice != spot.Mean < spot.Cold); return; }
        if (freeze == ice || freeze && _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, pos))) return;
        if (SnowLayers.Is(above) && !freeze) ClearSnow(pass, pos.Offset(0, 1, 0));
        SetSeason(pass, pos, freeze ? spot.Frozen : spot.Thawed);
        if (freeze || !pass.Touched) return;
        // Wo jemand am Eis gegraben hat, läuft das Wasser jetzt hinein; in unberührtem Land bleibt es, wie die Erzeugung es hingestellt hat
        foreach (var n in BesideAndBelow(pos))
            if (_world.GetChunk(n.Chunk) is { Modified: true } && _world.GetBlock(n) is var id && (CanWaterEnter(id) || Chiseled.Is(id))) _waterQueue.Add(n);
        QueueLadderChecks(pos);
    }

    private static bool IsWaterPlant(ushort id) => BlockIds.IsReed(id) || id is BlockIds.WaterLily or BlockIds.WaterLilyBloom or BlockIds.Pondweed || Waterlife.IsAfloat(id);

    /// <summary>Hält Strömung das Wasser hier offen: ein Wasserrad oder eine Pumpe in der Nähe oder fließendes Wasser daneben?</summary>
    private bool KeptOpen(SeasonPass pass, BlockPos pos)
    {
        foreach (var w in pass.Currents)
        {
            int dx = w.X - pos.X, dy = w.Y - pos.Y, dz = w.Z - pos.Z;
            if (dx * dx + dy * dy + dz * dz <= CurrentKeepsOpen * CurrentKeepsOpen) return true;
        }
        if (!pass.Touched) return false;
        foreach (var n in BesideAndBelow(pos))
            if (BlockRegistry.IsFlowingWater(_world.GetBlock(n)) || _world.ShapeWaterAt(n) >= 0) return true;
        return false;
    }

    private static IEnumerable<BlockPos> BesideAndBelow(BlockPos pos)
    {
        foreach (var (dx, dy, dz) in Sides) yield return pos.Offset(dx, dy, dz);
        yield return pos.Offset(0, -1, 0);
    }

    /// <summary>
    /// Firn oder der Boden darunter, in derselben Höhe. Im Sommer liegt auf dem ausgetauten Boden erst noch ein Schneefleck. Wo jemand etwas
    /// gepflanzt hat, kommt der Firn nicht zurück.
    /// </summary>
    private void SettleFirn(SeasonPass pass, in SeasonSpot spot)
    {
        var pos = PosOf(pass.Chunk, spot);
        ushort now = _world.GetBlock(pos);
        bool firn = now == spot.Frozen, freeze = pass.Frost.Firn(spot.Mean) < spot.Cold;
        if (!firn && now != spot.Thawed) return;
        var top = pos.Offset(0, spot.Depth + 1, 0);
        if (freeze != firn || pass.RoofAbove && !firn)
        {
            if (!OpenGround(pos, spot) || !OpenSky(top) || freeze && Planted(top)) { KeepSeason(pass, !firn); return; }
            if (freeze != firn) SetSeason(pass, pos, freeze ? spot.Frozen : spot.Thawed);
        }
        if (spot.Depth == 0) SettleSnow(pass, top, !freeze && SnowPatch(pass.Frost, spot.Mean, spot.Snow, top.Y));
    }

    /// <summary>Liegt über einem tieferen Block nur der eigene Boden der Säule, gefroren oder getaut?</summary>
    private bool OpenGround(BlockPos pos, in SeasonSpot spot)
    {
        for (int up = 1; up <= spot.Depth; up++)
        {
            ushort id = _world.GetBlock(pos.Offset(0, up, 0));
            ushort own = spot.Depth - up == 0 ? spot.Over0 : spot.Over1;
            if (id != spot.Frozen && id != own && Weather.StopsRain(id)) return false;
        }
        return true;
    }

    private bool Planted(BlockPos pos) =>
        _underSnow.ContainsKey(pos) || _world.GetBlock(pos) is var id && !IsWildGrowth(id) && BlockRegistry.Get(id) is { Material: BlockMaterial.Plant, NeedsSupport: true };

    /// <summary>
    /// Liegt an einer Stelle unter der Schneegrenze heute ein Schneefleck? In der Nähe der Grenze immer, sonst an Tagen, an denen Schnee
    /// ohnehin nicht taut (<see cref="Weather.MeltAbove"/>).
    /// </summary>
    private static bool SnowPatch(SeasonFrost frost, double mean, double cold, int y) =>
        frost.Firn(mean) < cold || frost.Air(mean) - Climate.HeightCooling(y) <= Weather.MeltAbove;

    private void SettlePatch(SeasonPass pass, in SeasonSpot spot)
    {
        var pos = PosOf(pass.Chunk, spot);
        if (pass.RoofAbove && _world.GetBlock(pos) == BlockIds.Air && !OpenSky(pos)) KeepSeason(pass, true);
        SettleSnow(pass, pos, SnowPatch(pass.Frost, spot.Mean, spot.Cold, spot.Y));
    }

    /// <summary>Eine Schneeschicht auf festen Boden legen oder wegnehmen; Pflanzen darunter kommen wieder hervor.</summary>
    private void SettleSnow(SeasonPass pass, BlockPos pos, bool snow)
    {
        snow &= _info.Settings.SnowAccumulation;
        ushort now = _world.GetBlock(pos);
        if (snow ? now != BlockIds.Air : !SnowLayers.Is(now)) return; // liegt schon Schnee (auch höher), bleibt er
        if (snow && !Weather.HoldsSnow(_world.GetBlock(pos.Offset(0, -1, 0))) || !OpenSky(pos)) return;
        if (snow)
        {
            _underSnow.Remove(pos); // dort liegt Luft: ein alter Eintrag (Schnee überbaut) käme sonst als Pflanze wieder
            SetSeason(pass, pos, BlockIds.SnowLayer);
        }
        else ClearSnow(pass, pos);
    }

    private void ClearSnow(SeasonPass pass, BlockPos pos)
    {
        ushort plant = _underSnow.Remove(pos, out var under) ? under : BlockIds.Air;
        SetSeason(pass, pos, plant);
        if (plant != BlockIds.Air) EnsureBlockTimer(pos, plant);
    }

    /// <summary>Baum oder Kleinform der Wildnis (Findling, Geröll, liegender Stamm); nichts davon kann ein Spieler hingestellt haben.</summary>
    private static bool IsWildGrowth(ushort id) => Trees.IsLeaves(id) || Trees.IsLog(id) || id >= BlockIds.DetailFrom && id < BlockIds.WildsEnd
        || Content.Orchard.FruitTrees.Is(id) || DeadWood.IsFallen(id) || DeadWood.IsStump(id);

    /// <summary>Verdeckt von hier an aufwärts nichts den Himmel? Bäume und Findlinge zählen nicht: unter ihnen friert und taut es wie ringsum.</summary>
    private bool OpenSky(BlockPos from)
    {
        const int s = WorldConstants.ChunkSize, m = WorldConstants.ChunkMask;
        for (int y = from.Y; y < WorldConstants.WorldHeight;)
        {
            int next = y - (y & m) + s;
            if (_world.GetChunk(new BlockPos(from.X, y, from.Z).Chunk) is { } chunk && !(chunk.IsUniform && chunk.UniformBlock == BlockIds.Air))
                for (; y < next; y++)
                    if (chunk.Get(from.X & m, y & m, from.Z & m) is var id && Weather.StopsRain(id) && !IsWildGrowth(id)) return false;
            y = next;
        }
        return true;
    }

    /// <summary>
    /// Eine verdeckte Stelle bleibt, wie sie ist. Weicht sie dabei von der Erzeugung ab (<paramref name="differs"/>), muss der Chunk
    /// gespeichert werden: Aus dem Datum allein käme sie beim nächsten Laden anders heraus.
    /// </summary>
    private static void KeepSeason(SeasonPass pass, bool differs)
    {
        if (!differs || pass.Chunk.Modified) return;
        pass.Chunk.Modified = true;
        pass.Chunk.Dirty = true;
    }

    private void SetSeason(SeasonPass pass, BlockPos pos, ushort id)
    {
        // Ein Schneefleck kann schon im Chunk darüber liegen
        if (_world.GetChunk(pos.Chunk) is not { } chunk) return;
        _world.SetBySeason(chunk, pos.X, pos.Y, pos.Z, id);
        pass.Changes.Add((pos, id));
    }

    /// <summary>Änderungen an alle Spieler, die den Chunk schon haben: einzeln oder, wenn es viele sind, der ganze Chunk.</summary>
    private void SendSeason(SeasonPass pass)
    {
        foreach (var group in pass.Changes.GroupBy(c => c.Pos.Chunk))
        {
            var viewers = _players.Values.Where(p => p.Sent.Contains(group.Key)).ToList();
            if (viewers.Count == 0) continue;
            IEnumerable<IMessage> messages = group.Count() >= SeasonResend && _world.GetChunk(group.Key) is { } chunk
                ? [new ChunkDataMsg(chunk) { Packed = _world.Packed(chunk) }]
                : group.Select(c => new BlockChangedMsg(c.Pos, c.Id)).ToList();
            foreach (var p in viewers)
            foreach (var m in messages) p.Conn.Send(m);
        }
    }

    /// <summary>Hält die Jahreszeit an dieser Stelle heute einen Schneefleck? Den taut die Mittagswärme um die Spieler nicht weg.</summary>
    private bool SeasonHoldsSnow(BlockPos pos)
    {
        var frost = _climate.FrostOn(_calendar.Day, _calendar);
        foreach (var chunk in new[] { _world.GetChunk(pos.Chunk), _world.GetChunk(pos.Offset(0, -1, 0).Chunk) })
        foreach (var spot in chunk?.Season?.Spots ?? [])
        {
            if (PosOf(chunk!, spot) is var at && (at.X != pos.X || at.Z != pos.Z)) continue;
            if (spot.Kind == SeasonKind.Patch && spot.Y == pos.Y) return SnowPatch(frost, spot.Mean, spot.Cold, pos.Y);
            if (spot is { Kind: SeasonKind.Firn, Depth: 0 } && spot.Y + 1 == pos.Y) return SnowPatch(frost, spot.Mean, spot.Snow, pos.Y);
        }
        return false;
    }

    /// <summary>Gehört dieser Block zur Oberfläche eines Gewässers aus der Welterzeugung?</summary>
    private bool IsLakeSurface(BlockPos pos)
    {
        if (_world.GetChunk(pos.Chunk) is not { Season: { } season } chunk) return false;
        foreach (var spot in season.Spots)
            if (spot.Kind == SeasonKind.Ice && PosOf(chunk, spot) == pos) return true;
        return false;
    }

    /// <summary>Für Tests: lädt die ganze Säule, auch weit weg von allen Spielern, und gibt eine Kopie des Chunks samt seinen wechselnden Stellen, und ob er gespeichert würde.</summary>
    public (Chunk Chunk, bool Saved) ChunkForTest(ChunkPos pos)
    {
        (Chunk, bool) result = default;
        RunOnTick(() =>
        {
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) _world.LoadNow(new ChunkPos(pos.X, cy, pos.Z));
            var chunk = _world.GetChunk(pos)!;
            var copy = chunk.Clone();
            copy.Season = chunk.Season;
            result = (copy, chunk.Modified);
        });
        return result;
    }
}
