using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Paket Weather: Schneeschichten legen und tauen, die Schneeschaufel, Tauwetter in gespeicherten Gegenden und was unter dem Schnee liegt
public sealed partial class GameServer
{
    /// <summary>So viele Grad über <see cref="Weather.MeltAbove"/> im Tagesmittel, dann taut auch, was niemand sieht.</summary>
    private const double ClearlyWarm = 3;

    /// <summary>Höchstens so viele Chunks je Takt auf Tauwetter prüfen; liegt in einem Schnee, ist für den Takt Schluss.</summary>
    private const int SnowChunksPerTick = 2;

    private readonly Queue<Chunk> _snowQueue = new();
    private int _snowDay = -1;

    // ---------------- Schichten ----------------

    /// <summary>So viele Schichten an die Stelle; bei keiner kommt wieder hervor, was darunter wuchs.</summary>
    private void SetSnow(BlockPos pos, int layers)
    {
        if (layers > 0)
        {
            SetPlant(pos, SnowLayers.Block(layers));
            return;
        }
        ushort plant = _underSnow.Remove(pos, out var under) ? under : BlockIds.Air;
        SetPlant(pos, plant);
        if (plant != BlockIds.Air) EnsureBlockTimer(pos, plant); // Setzlinge und geschnittenes Gras wachsen weiter
    }

    /// <summary>Schnee kommt an eine Stelle ohne Schnee: was dort wuchs, merken.</summary>
    private void Bury(BlockPos pos, ushort what)
    {
        _blockTimers.Remove(pos);
        if (what != BlockIds.Air) _underSnow[pos] = what;
        else _underSnow.Remove(pos);
    }

    /// <summary>Steht dort jetzt etwas anderes als Schnee oder Luft (verbaut, vom Wasser überspült), ist fort, was darunter wuchs: Sonst käme es später wieder.</summary>
    private void ForgetUnderSnow(BlockPos pos, ushort id)
    {
        if (_underSnow.Count > 0 && id != BlockIds.Air && !SnowLayers.Is(id) && id != SnowLayers.SnowBlock) _underSnow.Remove(pos);
    }

    // ---------------- Schneeschaufel ----------------

    /// <summary>Rechtsklick mit der Schneeschaufel auf Schnee.</summary>
    internal bool UseSnowShovel(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (sneak || !SnowLayers.Is(block) || PlayerById(player) is not { } s || !HoldsSnowShovel(s)) return false;
        PushSnow(s, pos);
        return true;
    }

    private static bool HoldsSnowShovel(PlayerSession s) => ItemRegistry.Tool(s.Inventory.SelectedStack)?.Kind == WeatherPack.ShovelKind;

    /// <summary>Abbauen mit der Schneeschaufel: Sie zerstört den Schnee nicht, sondern schiebt ihn.</summary>
    private bool ShovelInsteadOfBreaking(PlayerSession s, BlockPos pos, ushort current)
    {
        if (!SnowLayers.Is(current) || !HoldsSnowShovel(s)) return false;
        if (!PushSnow(s, pos)) s.Conn.Send(new BlockChangedMsg(pos, current));
        return true;
    }

    /// <summary>
    /// Den Schnee einen Block weit in Blickrichtung schieben. Was dort keinen Platz hat, weicht zur Seite aus, der Rest bleibt liegen.
    /// False, wenn sich nichts bewegt.
    /// </summary>
    private bool PushSnow(PlayerSession s, BlockPos pos)
    {
        int layers = SnowLayers.Of(_world.GetBlock(pos));
        if (layers == 0 || !MayTouch(s, pos, Content.ClaimRight.All, locks: false)) return false; // Schaufeln ist Abbauen (Content/Protection)
        var (dx, dz) = Facings.Dir(Doors.FacingFromYaw(s.Yaw));
        int side = _rng.Next(2) * 2 - 1;
        var ahead = pos.Offset(dx, 0, dz);
        int left = Pile(s, ahead, layers);
        var around = left < layers ? ahead : pos; // der Rest weicht neben dem Ziel aus; geht dorthin nichts, neben die Quelle
        if (left > 0) left = Pile(s, around.Offset(-dz * side, 0, dx * side), left);
        if (left > 0) left = Pile(s, around.Offset(dz * side, 0, -dx * side), left);
        if (left == layers) return false;
        SetSnow(pos, left);
        if (!Creative(s)) WearSelected(s);
        EmitSound(Sound.SnowScoop, pos.Center);
        return true;
    }

    /// <summary>
    /// Schnee an diese Stelle häufen; in der Luft fällt er bis auf den Grund, im Wasser ist er weg. Gibt zurück, wie viele Schichten
    /// keinen Platz hatten.
    /// </summary>
    private int Pile(PlayerSession by, BlockPos cell, int amount)
    {
        for (int drop = 0; drop < 16; drop++, cell = cell.Offset(0, -1, 0))
        {
            if (cell.Y <= 0 || !_world.IsLoaded(cell.X, cell.Y, cell.Z)) return amount;
            ushort id = _world.GetBlock(cell);
            if (BlockRegistry.IsLiquid(id)) return 0;
            ushort below = _world.GetBlock(cell.Offset(0, -1, 0));
            int have = SnowLayers.Of(id);
            if (have == 0)
            {
                if (id != BlockIds.Air && !Weather.Buries(id, below)) return amount;
                if (!Weather.HoldsSnow(below))
                {
                    if (below == BlockIds.Air || SnowLayers.Is(below) || BlockRegistry.IsLiquid(below)) continue;
                    return amount; // Zaun, Truhe, Fackel: darauf bleibt nichts liegen
                }
            }
            int room = SnowLayers.Full - have;
            if (Roofs.Is(below)) room = 1 - have; // Dächer tragen nur eine Schicht
            else if (SomeoneIn(cell, SnowLayers.SnowBlock)) room--; // niemanden einmauern
            int take = System.Math.Min(room, amount);
            if (take <= 0 || !ClaimAllows(by, cell, Content.ClaimRight.All)) return amount; // nicht auf fremdes Land
            if (have == 0) Bury(cell, id);
            SetPlant(cell, SnowLayers.Block(have + take));
            return amount - take;
        }
        return amount;
    }

    // ---------------- Tauwetter in gespeicherten Gegenden ----------------

    /// <summary>
    /// Ein Chunk ist da. War er verändert, kann Schnee von früher darin liegen, auch weit weg von jedem Spieler, wo das Wetter nicht rechnet.
    /// </summary>
    private void SnowArrived(Chunk chunk)
    {
        if (chunk.Modified) _snowQueue.Enqueue(chunk);
    }

    /// <summary>Je Takt ein paar Chunks; an jedem neuen Tag kommen alle veränderten wieder an die Reihe.</summary>
    internal void TickSnowCleanup()
    {
        if (_calendar.Day != _snowDay)
        {
            _snowDay = _calendar.Day;
            _snowQueue.Clear(); // nach Zeitsprüngen stünde sonst jeder Chunk mehrfach an
            foreach (var c in _world.All)
                if (c.Modified) _snowQueue.Enqueue(c);
        }
        for (int i = 0; i < SnowChunksPerTick && _snowQueue.Count > 0; i++)
        {
            var chunk = _snowQueue.Dequeue();
            // Jede Schicht geht einzeln an die Spieler: Ein verschneiter Chunk je Takt reicht
            if (_world.GetChunk(chunk.Pos) == chunk && ThawChunk(chunk)) break;
        }
    }

    /// <summary>Ist es am Tag deutlich zu warm für Schnee, taut aller Schnee im Chunk, den die Jahreszeit nicht hält. True, wenn welcher getaut ist.</summary>
    private bool ThawChunk(Chunk chunk)
    {
        if (chunk.IsUniform) return false;
        const int n = WorldConstants.ChunkSize;
        var o = chunk.Pos.Origin;
        // Das Tagesmittel einmal für den ganzen Chunk: Ist es nicht warm, wird nicht erst gesucht
        double day = AirTemperatureForTest ?? _climate.Temperature(o.X + n / 2, o.Y + n / 2, o.Z + n / 2, _calendar) - Climate.DayWave(_calendar.HourOfDay);
        if (day <= Weather.MeltAbove + ClearlyWarm) return false;
        bool thawed = false;
        for (int y = 0; y < n; y++)
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            if (!SnowLayers.Is(chunk.Get(x, y, z))) continue;
            var pos = new BlockPos(o.X + x, o.Y + y, o.Z + z);
            if (SeasonHoldsSnow(pos)) continue;
            SetSnow(pos, 0);
            thawed = true;
        }
        return thawed;
    }

    // ---------------- Speichern ----------------

    /// <summary>Was unter dem Schnee liegt, je Stelle vier Zahlen (x, y, z, Block), als ein Text: In verschneiten Welten sind es Zehntausende.</summary>
    internal JsonNode? SaveSnow()
    {
        if (_underSnow.Count == 0) return null;
        var under = new int[_underSnow.Count * 4];
        int i = 0;
        foreach (var (pos, id) in _underSnow)
        {
            under[i++] = pos.X;
            under[i++] = pos.Y;
            under[i++] = pos.Z;
            under[i++] = id;
        }
        // Ein eigener JSON-Knoten je Zahl kostete bei jedem Speichern über 100 ms
        return new JsonObject { ["under"] = JsonSerializer.SerializeToNode(MemoryMarshal.AsBytes(under.AsSpan()).ToArray()) };
    }

    internal void LoadSnow(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("under", out var under) || under.ValueKind != JsonValueKind.String
            || !under.TryGetBytesFromBase64(out var bytes)) return;
        var v = MemoryMarshal.Cast<byte, int>(bytes);
        for (int i = 0; i + 3 < v.Length; i += 4) _underSnow[new BlockPos(v[i], v[i + 1], v[i + 2])] = (ushort)v[i + 3];
    }
}
