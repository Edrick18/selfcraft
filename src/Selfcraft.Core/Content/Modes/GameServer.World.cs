using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Der Takt und der gemerkte Zustand des Pakets Modes: Lava, Blitze und die Orte der Blitzableiter.
public sealed partial class GameServer
{
    /// <summary>So tief unter der Welt ist verloren, wer hinter dem Weltrand ins Leere fällt (Vintage Story).</summary>
    private const double VoidDepth = -30;

    internal void TickModes()
    {
        _entities.Swim.Value = _info.Settings.CreatureSwimSpeed;
        TickLava();
        BurnInLava();
        TickBolts();
        TickBuild(); // BuildTools/
        TickBuildState();
    }

    /// <summary>Für Tests: mit welchem Faktor Tiere schwimmen.</summary>
    public double SwimPaceForTest => _entities.Swim.Value;

    /// <summary>Gesperrter Weltrand: Dorthin darf niemand.</summary>
    private bool BeyondEdge(Vec3d at) =>
        _info.Settings.WorldEdgeBlocked && !WorldEdge.Inside(_info.Settings.WorldWidth, _info.Settings.WorldLength, at.X, at.Z);

    internal JsonNode? SaveModesWorld() =>
        _rods.Count == 0 ? null : new JsonObject { ["rods"] = new JsonArray([.. _rods.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]) };

    internal void LoadModesWorld(JsonElement data)
    {
        _rods.Clear();
        if (!data.TryGetProperty("rods", out var rods) || rods.ValueKind != JsonValueKind.Array) return;
        foreach (var p in rods.EnumerateArray())
            if (p.ValueKind == JsonValueKind.Array && p.GetArrayLength() == 3)
                _rods.Add(new BlockPos(p[0].GetInt32(), p[1].GetInt32(), p[2].GetInt32()));
    }
}
