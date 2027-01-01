using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Führt das Myzel (<see cref="Mycelium"/>): lässt Pilze wachsen und vergehen, merkt sich gepflückte und zerstörte Stellen. Wilde Stellen kommen aus der Weltzahl
/// (<see cref="TerrainGenerator.MyceliaIn"/>). Solange niemand sie anrührt, hängt auch ihr Zustand nur an der Zeit (<see cref="Mycelium.Unfold"/>): Er wird ausgerechnet, wo man ihn braucht,
/// und nie gespeichert. Gespeichert werden die Stellen, an denen jemand gepflückt, den Wirt zerstört oder selbst etwas angelegt hat.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So oft wird jede Stelle angesehen (Sekunden), wie in Vintage Story; jede Chunk-Säule in ihrem eigenen Takt.</summary>
    public const int MyceliumSeconds = 10;

    private const int MyceliumSlots = MyceliumSeconds * TicksPerSecond, MyceliumWakesPerTick = 8;

    /// <summary>Stellen, die gespeichert werden, je Chunk-Säule (<see cref="Mycelium.Touched"/>). Das Erzeugen und Laden der Chunks liest mit.</summary>
    private readonly ConcurrentDictionary<(int X, int Z), Mycelium[]> _keptMycelia = new();

    /// <summary>
    /// Die unberührten Stellen in einem Viertel einer Säule (<see cref="TerrainGenerator.ShroomQuarter"/>), gerechnet bis zu einem Morgen; niemand ändert sie, wer weiterrechnet, nimmt
    /// Abschriften. Mehr als so viele Viertel lohnen das Merken nicht.
    /// </summary>
    private readonly ConcurrentDictionary<(int X, int Z, int Quarter), (int Morning, Mycelium[] Spots)> _untouched = new();
    private const int MostUntouched = 80_000;
    private readonly object[] _untouchedTurn = [.. Enumerable.Range(0, 64).Select(_ => new object())];

    /// <summary>Die lebenden Stellen der geladenen Chunk-Säulen, nach ihrem Takt verteilt.</summary>
    private readonly Dictionary<(int X, int Z), Mycelium[]> _myceliumColumns = [];
    private readonly List<(int X, int Z)>[] _myceliumTurns = [.. Enumerable.Range(0, MyceliumSlots).Select(_ => new List<(int, int)>())];

    /// <summary>Block mit dem Myzel → Stelle, und stehender Pilz → seine Stelle, für die geladenen Säulen.</summary>
    private readonly Dictionary<BlockPos, Mycelium> _myceliumAt = [], _shroomOf = [];

    private readonly Queue<(int X, int Z)> _myceliumWakes = new();

    private static (int X, int Z) ColumnOf(BlockPos pos) => (pos.X >> 5, pos.Z >> 5);

    // ---------------- wie es ohne Zutun aussieht (auch im Hintergrund) ----------------

    /// <summary>Luft an einer Stelle zu einer Zeit, auch in der Vergangenheit; für jede Aufgabe ein eigener Kalender.</summary>
    private double ShroomAir(BlockPos pos, double time)
    {
        var calendar = _shroomCalendars.Value!;
        calendar.TotalDays = time;
        return AirTemperatureForTest ?? _climate.Temperature(pos.X, pos.Y + 1, pos.Z, calendar);
    }

    private ThreadLocal<GameCalendar> _shroomCalendars = null!;
    private bool _shroomsMove;

    /// <summary>Alle wilden Stellen einer Säule, wie sie jetzt wären, wenn nie jemand etwas getan hätte.</summary>
    private Mycelium[] UntouchedIn((int X, int Z) column) => [.. UntouchedIn(column, 0), .. UntouchedIn(column, 1), .. UntouchedIn(column, 2), .. UntouchedIn(column, 3)];

    /// <summary>Dasselbe für ein Viertel der Säule: Mehr braucht ein Chunk von seinen Nachbarn nicht.</summary>
    private Mycelium[] UntouchedIn((int X, int Z) column, int quarter)
    {
        double now = TotalDays;
        int morning = Mycelium.MorningAt(now);
        if (_untouched.TryGetValue((column.X, column.Z, quarter), out var last) && last.Morning >= morning) return last.Spots;
        lock (_untouchedTurn[(column.X & 3) * 16 + (column.Z & 3) * 4 + quarter]) return UnfoldQuarter(column, quarter, now, morning); // die Fäden, die Chunks erzeugen, fragen alle zugleich
    }

    private Mycelium[] UnfoldQuarter((int X, int Z) column, int quarter, double now, int morning)
    {
        bool known = _untouched.TryGetValue((column.X, column.Z, quarter), out var last);
        if (known && last.Morning >= morning) return last.Spots;
        var wild = _world.Generator.MyceliaIn(column.X, column.Z, quarter);
        var spots = new Mycelium[wild.Count];
        for (int i = 0; i < spots.Length; i++)
        {
            var (kind, pos, first, places) = wild[i];
            var m = known ? last.Spots[i].Copy() : Mycelium.Wild(_info.Seed, kind, pos, _calendar.StartTime);
            if (!known) m.Fruits = first;
            Unfold(m, kind, places, now);
            spots[i] = m;
        }
        _untouched[(column.X, column.Z, quarter)] = (morning, spots);
        return spots;
    }

    private void Unfold(Mycelium m, Mushroom kind, Func<long, IReadOnlyList<ShroomFruit>> places, double now)
    {
        int flush = m.Flush;
        m.Unfold(_info.Seed, MyceliumLife.Of(_info.Seed, kind), now, time => ShroomAir(m.Pos, time));
        if (m.Bearing && m.Flush != flush) m.Fruits = places(m.Roll(_info.Seed));
    }

    /// <summary>Welche Pilze im Viertel einer Säule gerade stehen: die der gespeicherten Stellen und die der unberührten (<see cref="TerrainGenerator.MushroomsNow"/>).</summary>
    private IEnumerable<(ushort Kind, IReadOnlyList<ShroomFruit> Fruits)> MushroomsNow(int cx, int cz, int quarter)
    {
        var kept = _keptMycelia.GetValueOrDefault((cx, cz)) ?? [];
        foreach (var m in kept)
            if (m.Host is MyceliumHost.Ground or MyceliumHost.Trunk or MyceliumHost.LaidLog && TerrainGenerator.ShroomQuarter(m.Pos) == quarter) yield return (m.Kind, m.Fruits);
        foreach (var m in UntouchedIn((cx, cz), quarter))
            if (!Array.Exists(kept, k => k.Pos == m.Pos)) yield return (m.Kind, m.Fruits);
    }

    /// <summary>In einem gespeicherten Chunk stehen noch die Pilze von damals: Die von heute kommen hinein, wo Platz ist, die übrigen heraus.</summary>
    private void RefreshMushrooms(Chunk chunk)
    {
        const int size = WorldConstants.ChunkSize;
        var origin = chunk.Pos.Origin;
        var now = new Dictionary<int, ushort>();
        foreach (var (cx, cz, quarter) in TerrainGenerator.ShroomQuarters(chunk.Pos.X, chunk.Pos.Z))
            foreach (var (kind, fruits) in MushroomsNow(cx, cz, quarter))
            foreach (var (pos, side) in fruits)
                if (pos.X - origin.X is >= 0 and < size and var x && pos.Y - origin.Y is >= 0 and < size and var y && pos.Z - origin.Z is >= 0 and < size and var z)
                    now.TryAdd(Chunk.Index(x, y, z), (ushort)(kind + side)); // meinen zwei Stellen denselben Platz, gilt wie bei der Erzeugung die erste
        if (chunk.IsUniform && now.Count == 0) return;
        for (int y = 0, i = 0; y < size; y++)
        for (int z = 0; z < size; z++)
        for (int x = 0; x < size; x++, i++)
            if (Mushrooms.Is(chunk.Get(x, y, z)) && !now.ContainsKey(i) && (y == 0 || Mushrooms.Of(chunk.Get(x, y, z))!.OnTrunk || Mushrooms.Feeds(chunk.Get(x, y - 1, z))))
                chunk.Set(x, y, z, BlockIds.Air); // die in den Ruinen stehen auf Stein und gehören zu keiner Stelle
        foreach (var (i, id) in now)
        {
            int x = i % size, z = i / size % size, y = i / (size * size);
            // am Rand des Chunks sieht erst der Server nach, ob der Halt noch da ist (SettleMycelium)
            if (GivesWay(chunk.Get(x, y, z)) && y > 0 && !Mushrooms.Of(id)!.OnTrunk && Mushrooms.Feeds(chunk.Get(x, y - 1, z))) chunk.Set(x, y, z, id);
        }
    }

    /// <summary>Hier kann ein Pilz hinkommen: nur Luft. Dem hohen Gras ist er allein zu Beginn der Welt überlegen, das regelt die Erzeugung.</summary>
    private static bool GivesWay(ushort id) => id == BlockIds.Air;

    // ---------------- Säulen kommen und gehen ----------------

    private void MyceliumArrived(Chunk chunk)
    {
        if (!_myceliumColumns.ContainsKey((chunk.Pos.X, chunk.Pos.Z))) _myceliumWakes.Enqueue((chunk.Pos.X, chunk.Pos.Z));
    }

    private void WakeMycelia((int X, int Z) column)
    {
        if (_myceliumColumns.ContainsKey(column) || !MyceliumStays(column)) return;
        var kept = _keptMycelia.GetValueOrDefault(column) ?? [];
        Mycelium[] here = [.. kept.Where(m => !m.Dead || m.Fruits.Count > 0), .. UntouchedIn(column).Where(m => !Array.Exists(kept, k => k.Pos == m.Pos)).Select(m => m.Copy())];
        foreach (var m in here)
        {
            if (!m.Dead) _myceliumAt[m.Pos] = m;
            m.Settled = false;
        }
        _myceliumColumns[column] = here;
        _myceliumTurns[MyceliumTurnOf(column)].Add(column);
    }

    private static int MyceliumTurnOf((int X, int Z) column) => (int)(Hashing.Hash(0x5a40, column.X, 0, column.Z) % MyceliumSlots);

    /// <summary>Ist von dieser Säule noch etwas geladen?</summary>
    private bool MyceliumStays((int X, int Z) column)
    {
        for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
            if (_world.HasChunk(new ChunkPos(column.X, y, column.Z))) return true;
        return false;
    }

    // ---------------- der Takt ----------------

    private void TickMycelia()
    {
        for (int i = 0; i < MyceliumWakesPerTick && _myceliumWakes.TryDequeue(out var column); i++) WakeMycelia(column);
        if (_tickCount % (TicksPerSecond * 600) == 0 && _untouched.Count > MostUntouched) _untouched.Clear();
        var turn = _myceliumTurns[_tickCount % MyceliumSlots];
        for (int i = turn.Count - 1; i >= 0; i--)
        {
            var column = turn[i];
            var here = _myceliumColumns[column];
            if (!MyceliumStays(column))
            {
                turn.RemoveAt(i);
                _myceliumColumns.Remove(column);
                foreach (var m in here)
                {
                    _myceliumAt.Remove(m.Pos);
                    foreach (var f in m.Fruits) _shroomOf.Remove(f.Pos);
                }
                continue;
            }
            foreach (var m in here) TendMycelium(m);
        }
    }

    /// <summary>Ist alles geladen, wo Pilze dieser Stelle stehen können? Sonst ruht sie und holt später nach.</summary>
    private bool MyceliumReachable(Mycelium m)
    {
        var (wide, high) = m.Host switch
        {
            MyceliumHost.Ground => (Mycelium.GroundReach, Mycelium.GroundReach + 1),
            MyceliumHost.Trunk => (1, Mycelium.TrunkReach),
            _ => (1, 1),
        };
        for (int y = System.Math.Max(0, m.Pos.Y - high) >> 5; y <= System.Math.Min(WorldConstants.WorldHeight - 1, m.Pos.Y + high) >> 5; y++)
        for (int z = m.Pos.Z - wide >> 5; z <= m.Pos.Z + wide >> 5; z++)
        for (int x = m.Pos.X - wide >> 5; x <= m.Pos.X + wide >> 5; x++)
            if (!_world.HasChunk(new ChunkPos(x, y, z))) return false;
        return true;
    }

    private void TendMycelium(Mycelium m)
    {
        if (Mushrooms.Of(m.Kind) is not { } kind || !MyceliumReachable(m)) return;
        if (!m.Dead && !MyceliumLives(m, _world.GetBlock(m.Pos)))
        {
            // Zerstört, ohne dass es jemand bemerkt hat: Dann sind auch die Pilze, die gerade hineinkamen, keine
            if (!m.Settled)
                foreach (var fruit in m.Fruits) TakeAway(m, fruit);
            KillMycelium(m, keep: m.Touched || _world.GetChunk(m.Pos.Chunk) is { Modified: true });
        }
        if (!m.Settled) SettleMycelium(m);
        double now = _calendar.TotalDays;
        if (!m.Touched)
        {
            var (flush, bore, was) = (m.Flush, m.Bearing, m.Fruits);
            var wild = _world.Generator.MyceliaIn(m.Pos.X >> 5, m.Pos.Z >> 5);
            Unfold(m, kind, wild.First(w => w.Pos == m.Pos).Places, now);
            if (m.Flush == flush && m.Bearing == bore) return;
            foreach (var fruit in was) TakeAway(m, fruit);
            ShowAll(m, m.Fruits);
            foreach (var fruit in was) NextOnPlace(m, fruit.Pos);
            return;
        }
        foreach (var fruit in m.Fruits)
            if (!Stands(m, fruit)) FruitGone(m, fruit);
        var life = LifeOf(m, kind);
        switch (m.Next(life, now, AirOf(m, now), day => GoodDay(m, day)))
        {
            case MyceliumTurn.Wither:
                foreach (var fruit in m.Fruits) TakeAway(m, fruit);
                m.Wither(life, now);
                break;
            case MyceliumTurn.Bear:
                var fruits = FruitsFor(m);
                m.Bear(life, fruits, now, m.ByHand ? 0 : Mycelium.Ahead(m.Roll(_info.Seed, next: true)));
                ShowAll(m, m.Fruits);
                break;
            case MyceliumTurn.Spent:
                SpentMycelium(m);
                break;
        }
        if (m.Farmed) TendFarm(m); // GameServer.ShroomFarm.Growth.cs
    }

    /// <summary>
    /// Der erste Blick auf eine Stelle, seit sie geladen ist. Von einer gespeicherten zählt nur, was noch steht. Bei einer unberührten fehlt vielleicht ein Pilz, der hineingehört; wo etwas
    /// im Weg ist, kommt keiner hin.
    /// </summary>
    private void SettleMycelium(Mycelium m)
    {
        m.Settled = true;
        if (!m.Touched) ShowAll(m, m.Fruits);
        else
            foreach (var fruit in m.Fruits)
                if (Stands(m, fruit)) _shroomOf[fruit.Pos] = m;
    }

    /// <summary>Setzt die Pilze eines Schubs, soweit Platz ist; die Stelle führt danach nur die, die wirklich stehen.</summary>
    private void ShowAll(Mycelium m, IReadOnlyList<ShroomFruit> fruits)
    {
        var standing = new List<ShroomFruit>();
        foreach (var fruit in fruits)
        {
            if (!Stands(m, fruit))
            {
                MakeRoom(m, fruit);
                if (!ShowFruit(m, fruit)) continue;
            }
            standing.Add(fruit);
            _shroomOf[fruit.Pos] = m;
        }
        if (standing.Count != fruits.Count) m.Fruits = standing;
    }

    private void TakeAway(Mycelium m, ShroomFruit fruit)
    {
        _shroomOf.Remove(fruit.Pos);
        if (Stands(m, fruit)) HideFruit(m, fruit);
    }

    /// <summary>Jemand hat einen Pilz genommen, oder er ist sonst weg: Von nun an geht die Stelle ihren eigenen Weg.</summary>
    private void FruitGone(Mycelium m, ShroomFruit fruit)
    {
        _shroomOf.Remove(fruit.Pos);
        if (m.Picked(fruit.Pos, _calendar.TotalDays, m.Host is MyceliumHost.Ground or MyceliumHost.Trunk ? -1 : fruit.Side)) KeepMycelium(m);
    }

    // ---------------- was am Wirt hängt ----------------

    /// <summary>Der Rhythmus einer Stelle.</summary>
    private MyceliumLife LifeOf(Mycelium m, Mushroom kind) => ShroomFarm.LifeOf(_info.Seed, kind, m.Host);

    /// <summary>Die Luft an einer Stelle zu dieser Zeit (Spieltage).</summary>
    private double AirOf(Mycelium m, double time) => m.Farmed ? FarmAir(m, time) : ShroomAir(m.Pos, time);

    /// <summary>Zählt dieser Tag für die Ruhe (<paramref name="day"/>: sein Mittag)?</summary>
    private bool GoodDay(Mycelium m, double day) => m.Farmed ? FarmNoon(m, day) : ShroomAir(m.Pos, day) > Mycelium.WarmDay;

    /// <summary>Wohin die Pilze des nächsten Schubs kommen, in der Welt, wie sie jetzt ist.</summary>
    private List<ShroomFruit> FruitsFor(Mycelium m) => m.Host switch
    {
        MyceliumHost.Ground => Mycelium.FromGround(m.Roll(_info.Seed, next: true), m.Pos, (x, z) => ShroomPlaceAt(x, m.Pos.Y, z)),
        MyceliumHost.Trunk => Mycelium.FromTrunk(m.Roll(_info.Seed, next: true), m.Pos, IsShroomTrunk, p => _world.GetBlock(p) == BlockIds.Air),
        _ => FarmFruits(m),
    };

    /// <summary>Steht der Pilz noch da (oder liegt nur Schnee auf ihm)?</summary>
    private bool Stands(Mycelium m, ShroomFruit fruit) =>
        m.Host is MyceliumHost.StrawBed or MyceliumHost.Box ? MyceliumLives(m, _world.GetBlock(m.Pos)) : // sie stehen nur in der Anzeige des Beets
        _world.GetBlock(fruit.Pos) is var id && (id == m.Kind + fruit.Side || SnowLayers.Is(id) && _underSnow.GetValueOrDefault(fruit.Pos) == m.Kind + fruit.Side);

    /// <summary>Ein Pilz kommt; falsch, wenn dort etwas im Weg ist oder der Halt fehlt.</summary>
    private bool ShowFruit(Mycelium m, ShroomFruit fruit)
    {
        if (m.Host is MyceliumHost.LaidLog or MyceliumHost.StrawBed or MyceliumHost.Box) return ShowFarmFruit(m, fruit);
        if (!GivesWay(_world.GetBlock(fruit.Pos)) || !FindsHold(m, fruit)) return false;
        SetMushroom(fruit.Pos, (ushort)(m.Kind + fruit.Side));
        return true;
    }

    /// <summary>Hat ein wilder Pilz hier seinen Stamm oder seinen Boden?</summary>
    private bool FindsHold(Mycelium m, ShroomFruit fruit)
    {
        var (dx, dz) = Facings.Dir(fruit.Side);
        return m.Host == MyceliumHost.Trunk ? IsShroomTrunk(fruit.Pos.Offset(dx, 0, dz)) : Mushrooms.Feeds(_world.GetBlock(fruit.Pos.Offset(0, -1, 0)));
    }

    /// <summary>
    /// Meinen zwei unberührte Stellen denselben Platz, bekommt ihn die, die auch bei der Erzeugung zuerst kommt (<see cref="TerrainGenerator.ShroomQuarters"/>), gleich welche der Server
    /// zuerst ansieht: Ihr weicht der Pilz der anderen. Sonst stünde dort nach dem Laden plötzlich eine andere Art.
    /// </summary>
    private void MakeRoom(Mycelium m, ShroomFruit fruit)
    {
        if (m.Touched || !_shroomOf.TryGetValue(fruit.Pos, out var other) || other == m || other.Touched || other.Dead || !ComesBefore(m, other) || !FindsHold(m, fruit)) return;
        foreach (var theirs in other.Fruits.Where(f => f.Pos == fruit.Pos && _world.GetBlock(f.Pos) == other.Kind + f.Side).ToArray()) TakeAway(other, theirs);
        if (!_shroomOf.ContainsKey(fruit.Pos)) other.Fruits = [.. other.Fruits.Where(f => f.Pos != fruit.Pos)];
    }

    private bool ComesBefore(Mycelium m, Mycelium other)
    {
        static (int, int, int) Turn(Mycelium m) => (m.Pos.Z >> 5, m.Pos.X >> 5, TerrainGenerator.ShroomQuarter(m.Pos));
        int order = Turn(m).CompareTo(Turn(other));
        return order != 0 ? order < 0 : _world.Generator.MyceliaIn(m.Pos.X >> 5, m.Pos.Z >> 5, TerrainGenerator.ShroomQuarter(m.Pos)).First(w => w.Pos == m.Pos || w.Pos == other.Pos).Pos == m.Pos;
    }

    /// <summary>Ein Pilz vergeht.</summary>
    private void HideFruit(Mycelium m, ShroomFruit fruit)
    {
        if (m.Host is MyceliumHost.StrawBed or MyceliumHost.Box) return;
        if (!_underSnow.Remove(fruit.Pos)) SetMushroom(fruit.Pos, BlockIds.Air);
    }

    /// <summary>Der letzte Schub ist vorbei, der Wirt verbraucht.</summary>
    private void SpentMycelium(Mycelium m)
    {
        KillMycelium(m);
        CrumbleHost(m);
    }

    /// <summary>Lebt eine Stelle weiter, wenn an ihrem Platz dieser Block ist? In der Erde, solange dort gewachsener Boden ist (auch ohne Grasnarbe), am Baum, solange der Stamm steht.</summary>
    private static bool MyceliumLives(Mycelium m, ushort id) => m.Host switch
    {
        MyceliumHost.Ground => Mushrooms.Feeds(id),
        MyceliumHost.Trunk => Trees.IsLog(id),
        _ => ShroomFarm.HostOf(id) == m.Host,
    };

    private bool IsShroomTrunk(BlockPos pos) => _world.GetBlock(pos) is var id && Trees.IsLog(id) && !WildStuffs.IsResinLog(id);

    /// <summary>Der freie Platz auf dem Boden dieser Säule, nahe der Höhe <paramref name="y"/>: über ihm dürfen nur Luft, Pflanzen und Bäume sein, sonst wächst dort keiner.</summary>
    private BlockPos? ShroomPlaceAt(int x, int y, int z)
    {
        for (int at = System.Math.Min(WorldConstants.WorldHeight - 2, y + Mycelium.GroundReach); at >= System.Math.Max(1, y - Mycelium.GroundReach); at--)
        {
            ushort id = _world.GetBlock(x, at, z);
            if (Mushrooms.Feeds(id)) return GivesWay(_world.GetBlock(x, at + 1, z)) ? new BlockPos(x, at + 1, z) : null;
            if (id != BlockIds.Air && !Trees.IsLeaves(id) && !Trees.IsLog(id) && BlockRegistry.Get(id).Render != RenderKind.Plant) return null;
        }
        return null;
    }

    /// <summary>Ein Pilz kommt oder geht von selbst: Ein unberührter Chunk bleibt damit unberührt.</summary>
    private void SetMushroom(BlockPos pos, ushort id)
    {
        if (_world.GetChunk(pos.Chunk) is not { } chunk) return;
        _shroomsMove = true;
        if (chunk.Modified) _world.SetByPlayer(pos, id);
        else _world.SetBySeason(chunk, pos.X, pos.Y, pos.Z, id);
        BroadcastBlock(pos, id);
        _shroomsMove = false;
    }

    /// <summary>
    /// Zwei Stellen dicht beieinander können denselben Platz meinen. Vergehen die Pilze der einen, während die andere noch trägt, steht dort gleich deren Pilz, so wie nach einem neuen Laden.
    /// </summary>
    private void NextOnPlace(Mycelium gone, BlockPos place)
    {
        var (cx, cz) = ColumnOf(place);
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            foreach (var today in UntouchedIn((cx + dx, cz + dz)))
                foreach (var fruit in today.Fruits)
                    if (fruit.Pos == place && today.Pos != gone.Pos && _myceliumAt.GetValueOrDefault(today.Pos) is { Touched: false, Settled: true } live && live.Flush == today.Flush && ShowFruit(live, fruit))
                    {
                        if (!live.Fruits.Contains(fruit)) live.Fruits = [.. live.Fruits, fruit];
                        _shroomOf[place] = live;
                        return;
                    }
    }

    // ---------------- was gemerkt wird ----------------

    /// <summary>Ab jetzt wird die Stelle gespeichert.</summary>
    private void KeepMycelium(Mycelium m)
    {
        m.Touched = true;
        if (m.Fruits.Count == 0 && m.Bearing) (m.Bearing, m.CountedTo) = (false, _calendar.TotalDays); // sie trug nur auf dem Papier, überall war etwas im Weg
        _keptMycelia.AddOrUpdate(ColumnOf(m.Pos), [m], (_, kept) => Array.IndexOf(kept, m) >= 0 ? kept : [.. kept.Where(k => k.Pos != m.Pos), m]);
    }

    /// <summary>
    /// Das Myzel ist zerstört und kommt nicht wieder. Was von ihm noch steht, bleibt wie in Vintage Story stehen, bis es jemand pflückt. Hat nie jemand den Chunk angerührt, muss sich
    /// das niemand merken (<paramref name="keep"/>).
    /// </summary>
    private void KillMycelium(Mycelium m, bool keep = true)
    {
        m.Dead = true;
        _myceliumAt.Remove(m.Pos);
        if (ForgetFarm(m)) return;
        if (keep) KeepMycelium(m);
    }

    /// <summary>Ein Block hat sich geändert: War es der Block mit dem Myzel, ist die Stelle für immer weg; war es ein Pilz, hat ihn jemand genommen.</summary>
    private void MyceliumBlockChanged(BlockPos pos, ushort id)
    {
        if (_shroomsMove) return; // ein Pilz kam oder ging von selbst, das hat niemand getan
        var (cx, cz) = ColumnOf(pos);
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            // eben erst geladen und noch nicht angesehen: Dann jetzt, sonst wüchse gleich nach, was jemand gerade gepflückt hat
            WakeMycelia((cx + dx, cz + dz));
            foreach (var fresh in _myceliumColumns.GetValueOrDefault((cx + dx, cz + dz)) ?? [])
                if (!fresh.Settled && fresh.Fruits.Any(f => f.Pos == pos))
                {
                    fresh.Fruits = [.. fresh.Fruits.Where(f => f.Pos == pos || Stands(fresh, f))];
                    foreach (var f in fresh.Fruits) _shroomOf[f.Pos] = fresh;
                    fresh.Settled = true;
                }
        }
        if (_myceliumAt.TryGetValue(pos, out var m) && !MyceliumLives(m, id)) KillMycelium(m);
        if (!_shroomOf.TryGetValue(pos, out var bearer)) return;
        foreach (var fruit in bearer.Fruits)
            if (fruit.Pos == pos && !Stands(bearer, fruit)) FruitGone(bearer, fruit);
    }

    /// <summary>Der Baumpilz an dieser Stelle, auch wenn Schnee auf ihm liegt; 0: keiner.</summary>
    private ushort TrunkShroomAt(BlockPos pos, ushort id)
    {
        if (SnowLayers.Is(id)) id = _underSnow.GetValueOrDefault(pos);
        return Mushrooms.Of(id) is { OnTrunk: true } ? id : (ushort)0;
    }

    /// <summary>Ein Baumpilz ohne Halt fällt als Gegenstand herunter, gleich wie sein Stamm verschwand. Geprüft wird er wie Leiter und Wandfackel, sobald sich neben ihm etwas ändert.</summary>
    private void CheckTrunkShroom(BlockPos pos, ushort id, ushort shroom)
    {
        if (Mushrooms.Holds(_world, pos, shroom)) return;
        if (id == shroom) SetPlant(pos, BlockIds.Air);
        else
        {
            _underSnow.Remove(pos); // der Schnee bleibt liegen
            MyceliumBlockChanged(pos, id);
        }
        foreach (var drop in BlockDrops.Roll(shroom, null, _rng)) DropFromBlock(pos, drop);
    }

    // ---------------- Speichern ----------------

    private List<SavedMycelium> SaveMycelia() => [.. _keptMycelia.Values.SelectMany(kept => kept).Select(m => new SavedMycelium
    {
        Kind = m.Kind, At = [m.Pos.X, m.Pos.Y, m.Pos.Z], Host = m.Host, ByHand = m.ByHand, Dead = m.Dead, Left = m.FlushesLeft, Since = m.FruitSince, Rested = m.Rested, Counted = m.CountedTo, Flush = m.Flush,
        Moisture = m.Moisture, MoistTo = m.MoistTo, GoodNoon = m.GoodNoon, Sprinkled = m.Sprinkled,
        Fruits = m.Fruits.Count == 0 ? null : [.. m.Fruits.SelectMany(f => new[] { f.Pos.X - m.Pos.X, f.Pos.Y - m.Pos.Y, f.Pos.Z - m.Pos.Z, f.Side })],
    })];

    private void LoadMycelia(WorldStorage storage)
    {
        foreach (var column in storage.LoadMycelia().Where(s => s.At.Length == 3 && Mushrooms.Is(s.Kind)).GroupBy(s => ColumnOf(new BlockPos(s.At[0], s.At[1], s.At[2]))))
            _keptMycelia[column.Key] = [.. column.Select(s =>
            {
                var pos = new BlockPos(s.At[0], s.At[1], s.At[2]);
                return new Mycelium
                {
                    Kind = s.Kind, Pos = pos, Host = s.Host, Touched = true, Bearing = s.Fruits is { Length: > 0 }, ByHand = s.ByHand, Dead = s.Dead, FlushesLeft = s.Left, FruitSince = s.Since, Rested = s.Rested, CountedTo = s.Counted, Flush = s.Flush,
                    Moisture = s.Moisture, MoistTo = s.MoistTo, GoodNoon = s.GoodNoon, Sprinkled = s.Sprinkled,
                    Fruits = [.. (s.Fruits ?? []).Chunk(4).Where(f => f.Length == 4).Select(f => new ShroomFruit(pos.Offset(f[0], f[1], f[2]), f[3]))],
                };
            })];
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests und den Probelauf: die lebenden Stellen ringsum, so wie der Server sie führt.</summary>
    public List<(ushort Kind, BlockPos Pos, ShroomFruit[] Fruits, double Rested)> MyceliaForTest(BlockPos around, int radius)
    {
        List<(ushort, BlockPos, ShroomFruit[], double)> found = [];
        RunOnTick(() =>
        {
            foreach (var m in _myceliumAt.Values)
                if (System.Math.Abs(m.Pos.X - around.X) <= radius && System.Math.Abs(m.Pos.Z - around.Z) <= radius) found.Add((m.Kind, m.Pos, [.. m.Fruits], m.Rested));
        });
        return found;
    }

    /// <summary>Für Tests und den Probelauf: alle Stellen sofort ansehen, statt auf ihren Takt zu warten; <paramref name="backwards"/>: in der umgekehrten Reihenfolge.</summary>
    public void TendMyceliaForTest(bool backwards = false) => RunOnTick(() =>
    {
        while (_myceliumWakes.TryDequeue(out var column)) WakeMycelia(column);
        var all = _myceliumAt.Values.OrderBy(m => (m.Pos.Z, m.Pos.X, m.Pos.Y)).ToList();
        if (backwards) all.Reverse();
        foreach (var m in all) TendMycelium(m);
    });

    /// <summary>Für Tests: so viele Stellen stehen im Spielstand.</summary>
    public int KeptMyceliaForTest() => _keptMycelia.Values.Sum(kept => kept.Length);

    /// <summary>Für Tests und den Probelauf: eine Stelle von Hand, die beim nächsten Ansehen trägt.</summary>
    public void PlantMyceliumForTest(ushort kind, BlockPos pos, MyceliumHost host) => RunOnTick(() =>
    {
        if (Mushrooms.Of(kind) is { } sort) AddMycelium(Mycelium.Planted(sort, pos, host, MyceliumLife.Of(_info.Seed, sort), _calendar.TotalDays, 0));
    });

    /// <summary>Nimmt eine von Hand angelegte Stelle auf. Saß an dem Block schon Myzel, macht es Platz.</summary>
    private void AddMycelium(Mycelium m)
    {
        var column = ColumnOf(m.Pos);
        WakeMycelia(column);
        KeepMycelium(m);
        if (!_myceliumColumns.TryGetValue(column, out var here)) return;
        _myceliumColumns[column] = [.. here.Where(o => o.Pos != m.Pos), m];
        _myceliumAt[m.Pos] = m;
    }
}

/// <summary>Eine Stelle im Spielstand; <see cref="Fruits"/>: je Pilz Abstand x, y, z und die Seite.</summary>
public sealed class SavedMycelium
{
    [JsonPropertyName("k")] public ushort Kind { get; set; }
    [JsonPropertyName("p")] public int[] At { get; set; } = [];
    [JsonPropertyName("h"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public MyceliumHost Host { get; set; }
    [JsonPropertyName("own"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool ByHand { get; set; }
    [JsonPropertyName("x"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Dead { get; set; }
    [JsonPropertyName("left")] public int Left { get; set; } = -1;
    [JsonPropertyName("s")] public double Since { get; set; }
    [JsonPropertyName("r"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Rested { get; set; }
    [JsonPropertyName("c")] public double Counted { get; set; }
    [JsonPropertyName("n"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Flush { get; set; }
    [JsonPropertyName("f"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int[]? Fruits { get; set; }
    // Pilzzucht: Feuchte einer Stelle aus Brut, und ob ihr letzter Mittag gut war
    [JsonPropertyName("w"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Moisture { get; set; }
    [JsonPropertyName("wt"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double MoistTo { get; set; }
    [JsonPropertyName("wn"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool GoodNoon { get; set; }
    [JsonPropertyName("ws"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Sprinkled { get; set; }
}
