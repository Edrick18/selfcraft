using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Brechstange (<see cref="Crowbars"/>): Stützbalken heil abnehmen, den zuletzt gesetzten zuerst.</summary>
public sealed partial class GameServer
{
    /// <summary>In welcher Reihenfolge Balken gesetzt wurden. Steht im Spielstand.</summary>
    private readonly Dictionary<BlockPos, long> _beamOrder = new();

    /// <summary>Von so vielen Balken ist die Reihenfolge höchstens bekannt; dann fällt die ältere Hälfte weg.</summary>
    internal const int BeamsRemembered = 8000;

    private long _beamCount;

    /// <summary>Oben, die Seiten, unten: In dieser Folge sucht die Brechstange Balken an einem Block, wenn sie die Reihenfolge nicht kennt.</summary>
    private static readonly (int X, int Y, int Z)[] BeamSides = [(0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0)];

    private void RememberBeam(BlockPos pos, ushort id)
    {
        if (!TimberworkPack.IsBeam(id)) return;
        if (_beamOrder.Count >= BeamsRemembered)
            foreach (var old in _beamOrder.OrderBy(b => b.Value).Take(BeamsRemembered / 2).Select(b => b.Key).ToList()) _beamOrder.Remove(old);
        _beamOrder[pos] = ++_beamCount;
    }

    /// <summary>Die Balken vom ältesten zum jüngsten, je x, y, z hintereinander.</summary>
    internal JsonNode? SaveBeams()
    {
        if (_beamOrder.Count == 0) return null;
        var list = new JsonArray();
        foreach (var (pos, _) in _beamOrder.OrderBy(b => b.Value))
        {
            if (Loaded(pos) && !TimberworkPack.IsBeam(_world.GetBlock(pos))) continue; // längst abgebaut
            list.Add(pos.X);
            list.Add(pos.Y);
            list.Add(pos.Z);
        }
        return list.Count == 0 ? null : new JsonObject { ["beams"] = list };
    }

    internal void LoadBeams(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("beams", out var list) || list.ValueKind != JsonValueKind.Array) return;
        var at = list.EnumerateArray().Select(v => v.GetInt32()).ToArray();
        for (int i = 0; i + 2 < at.Length; i += 3) _beamOrder[new BlockPos(at[i], at[i + 1], at[i + 2])] = ++_beamCount;
    }

    private bool UseCrowbar(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Crowbars.Is(s.Inventory.SelectedStack.Id) || BeamAt(pos, id) is not { } at) return false;
        ushort beam = _world.GetBlock(at);
        if (at != pos && (!InReachUse(s, at) || KeptOffClaims(s, at, () => UseCrowbar(s, pos, _world.GetBlock(pos))))) return true;
        if (ProtectionBreak(s, at, beam)) return true; // verstärkt: ein Punkt weg, der Balken bleibt
        TakeBlock(at, beam, null, gives: false);
        _beamOrder.Remove(at);
        DropStanding(at, beam);
        EmitSound(Sound.BreakWood, at.Center, 0.8f, 1.15f);
        if (!Creative(s)) GiveOrDrop(s, new ItemStack(TimberworkPack.ItemOf(beam), 1), at.Center, send: false);
        WearSelected(s);
        SendInventory(s);
        return true;
    }

    /// <summary>Der Balken, um den es an dieser Stelle geht: er selbst, sonst unter denen, die an dem Block sitzen, der zuletzt gesetzte.</summary>
    private BlockPos? BeamAt(BlockPos pos, ushort id)
    {
        if (TimberworkPack.IsBeam(id)) return pos;
        BlockPos? last = null;
        long order = -1;
        foreach (var (x, y, z) in BeamSides)
        {
            var p = pos.Offset(x, y, z);
            if (TimberworkPack.IsBeam(_world.GetBlock(p)) && _beamOrder.GetValueOrDefault(p) is var set && set > order) (last, order) = (p, set);
        }
        return last;
    }
}
