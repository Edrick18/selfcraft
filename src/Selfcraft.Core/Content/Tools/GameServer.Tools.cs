using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Tools (3) am Server: Schraubenschlüssel, Schleifrad, Wurmgrunzstock und das Laub mit der Schere.</summary>
public sealed partial class GameServer
{
    /// <summary>Wer gerade schleift oder grunzt: wo, mit welchem Fach, wie lange schon und wann zuletzt.</summary>
    private readonly Dictionary<int, (BlockPos Pos, int Slot, double Seconds, double Last)> _holding = new();

    /// <summary>
    /// Vintage Story: Jeder Fleck von 3 × 3 Blöcken hat nur einen Vorrat an Würmern. Was geholt ist, fehlt, bis sieben Tage seit dem letzten
    /// Fang um sind. Steht im Spielstand, sonst füllte Verlassen und Wiederkommen den Boden.
    /// </summary>
    private readonly Dictionary<(int X, int Z), (int Taken, double Day)> _grunted = new();

    internal const int GruntCell = 3;
    internal const double GruntRegrowDays = 7;

    /// <summary>Aus <see cref="ToolsPack.UseBlock"/>.</summary>
    internal bool ToolsUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        ushort held = s.Inventory.SelectedStack.Id;
        if (ToolItems.IsWrench(held)) return UseWrench(s, pos, block, sneak);
        if (held == EpochIds.Driver) return UseDriver(s, pos, block, sneak); // Akkuschrauber (Content/Epochs)
        if (held == ToolItems.WormGrunter) return sneak && UseGrunter(s, pos, block);
        return ToolItems.IsWheel(block) && Sharpening.Can(held) && UseWheel(s, pos);
    }

    private bool UseWrench(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        if (!ToolRules.CanTurn(block)) return false;
        int step = sneak ? -1 : 1;
        if (Chiseled.Is(block))
        {
            var bits = ToolRules.TurnShape(_world.ShapeAt(pos) ?? Chiseled.Full(), step);
            _world.SetShapeByPlayer(pos, bits);
            BroadcastShape(pos, bits);
        }
        else
        {
            ushort next = ToolRules.Turned(block, step);
            if (SomeoneIn(pos, next)) return Reply(s, "Da steht jemand im Weg.");
            if (!ClutterFits(pos, next)) return Reply(s, "So herum ist nicht genug Platz."); // große Zierstücke ragen über ihren Block hinaus
            _world.SetByPlayer(pos, next);
            BroadcastBlock(pos, next);
        }
        DropUnsupportedAbove(pos);
        WearSelected(s);
        EmitSound(Sound.Chisel, pos.Center, 0.8f, 0.8f);
        return true;
    }

    /// <summary>Zählt die gehaltene Taste zusammen; true, wenn die Zeit voll ist. <paramref name="fresh"/>: eben erst angesetzt.</summary>
    private bool Held(PlayerSession s, BlockPos pos, double needed, out double done, out bool fresh)
    {
        double now = Now;
        int slot = s.Inventory.Selected;
        var was = _holding.GetValueOrDefault(s.Id);
        fresh = was.Pos != pos || was.Slot != slot || now - was.Last > 0.7;
        done = fresh ? 0.25 : was.Seconds + System.Math.Min(0.5, now - was.Last);
        bool full = done >= needed;
        _holding[s.Id] = (pos, slot, full ? 0 : done, now);
        return full;
    }

    private bool UseWheel(PlayerSession s, BlockPos pos)
    {
        var held = s.Inventory.SelectedStack;
        double speed = RatioAt(pos) * GearingAt(pos);
        if (speed < ToolRules.GrindSpeed)
        {
            Held(s, pos, double.MaxValue, out _, out bool first);
            return !first || Reply(s, "Das Schleifrad steht. Es braucht Kraft über eine Welle.");
        }
        if (Sharpening.Level(held) >= Sharpening.MaxLevel) return true;
        // Vintage Story: je schneller das Rad dreht, desto öfter greift ein Schliff
        bool full = Held(s, pos, ToolRules.GrindSeconds / speed, out double done, out _);
        if ((int)(done / 0.75) != (int)((done - 0.25) / 0.75) || done <= 0.25) EmitSound(Sound.Grind, pos.Center, 0.7f, 1.5f);
        if (!full) return true;
        // Vintage Story: Nur Klingen (Schwerter) kostet ein Schliff etwas Haltbarkeit, 0,3 %
        if (ItemRegistry.Tool(held) is { Kind: ToolKind.Sword } blade)
        {
            var worn = WornBy(s, held, System.Math.Max(1, (int)(0.003f * blade.Durability)));
            held = worn.IsEmpty ? worn : worn with { Extra = held.Extra }; // die Schärfe selbst leidet darunter nicht
        }
        var ground = Sharpening.Step(held);
        s.Inventory.SetSlot(s.Inventory.Selected, ground);
        SendInventory(s);
        if (Sharpening.Level(ground) == Sharpening.MaxLevel) EmitSound(Sound.Chisel, pos.Center, 0.9f, 1.6f);
        return true;
    }

    private bool UseGrunter(PlayerSession s, BlockPos pos, ushort block)
    {
        if (!ToolRules.CanGrunt(block) || _world.GetBlock(pos.Offset(0, 1, 0)) != BlockIds.Air) return false;
        if (s.OffHand.Id != ItemIds.Stick)
        {
            Held(s, pos, double.MaxValue, out _, out bool first);
            return !first || Reply(s, "Zum Grunzen braucht es einen Stock in der Nebenhand.");
        }
        if (WormsLeft(pos, block) <= 0)
        {
            Held(s, pos, double.MaxValue, out _, out bool first);
            return !first || Reply(s, "Hier kommt gerade nichts mehr hoch.");
        }
        bool full = Held(s, pos, ToolRules.GruntSeconds, out double done, out _);
        if ((int)(done / 0.6) != (int)((done - 0.25) / 0.6) || done <= 0.25) EmitSound(Sound.Knap, pos.Center, 0.6f, 0.45f);
        if (!full) return true;
        WearSelected(s);
        // Vintage Story: je Grunzen höchstens die Hälfte dessen, was noch da ist, der Bruchteil wird ausgewürfelt
        double share = System.Math.Min(0.5, _rng.NextDouble()) * WormsLeft(pos, block);
        int count = (int)share + (_rng.NextDouble() < share - (int)share ? 1 : 0);
        if (count == 0) return true;
        var cell = GruntCellOf(pos);
        _grunted[cell] = (TakenFrom(cell) + count, _calendar.TotalDays);
        DropFromBlock(pos.Offset(0, 1, 0), new ItemStack(ItemIds.Worm, count));
        return true;
    }

    private static (int X, int Z) GruntCellOf(BlockPos pos) =>
        ((int)System.Math.Floor(pos.X / (double)GruntCell), (int)System.Math.Floor(pos.Z / (double)GruntCell));

    /// <summary>Was aus diesem Fleck geholt ist und noch fehlt.</summary>
    private int TakenFrom((int X, int Z) cell)
    {
        if (!_grunted.TryGetValue(cell, out var was)) return 0;
        if (_calendar.TotalDays - was.Day <= GruntRegrowDays) return was.Taken;
        _grunted.Remove(cell);
        return 0;
    }

    /// <summary>So viele Würmer sind hier noch zu holen: je fruchtbarer der Boden, desto mehr; unter 10 °C weniger, bei Frost keiner.</summary>
    private int WormsLeft(BlockPos pos, ushort block)
    {
        double warmth = System.Math.Clamp(AirTemperature(pos.X, pos.Y + 1, pos.Z) / 10, 0, 1);
        int there = (int)System.Math.Ceiling(Soil.Percent(Soil.GroundTier(block)) / 10.0 * warmth);
        return System.Math.Max(0, there - TakenFrom(GruntCellOf(pos)));
    }

    internal JsonNode? SaveGrunting()
    {
        foreach (var cell in _grunted.Keys.ToList()) TakenFrom(cell); // Nachgewachsenes fällt heraus
        return _grunted.Count == 0 ? null
            : new JsonArray([.. _grunted.Select(g => (JsonNode)new JsonArray(g.Key.X, g.Key.Z, g.Value.Taken, g.Value.Day))]);
    }

    internal void LoadGrunting(JsonElement data)
    {
        _grunted.Clear();
        if (data.ValueKind != JsonValueKind.Array) return;
        foreach (var e in data.EnumerateArray())
            if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() == 4 && e[0].TryGetInt32(out int x) && e[1].TryGetInt32(out int z)
                && e[2].TryGetInt32(out int taken) && e[3].TryGetDouble(out double day))
                _grunted[(x, z)] = (taken, day);
    }

    // ---------------- Für Tests ----------------

    public int WormsLeftForTest(BlockPos pos)
    {
        int left = 0;
        RunOnTick(() => left = WormsLeft(pos, _world.GetBlock(pos)));
        return left;
    }

    public void GruntedForTest(BlockPos pos, int taken) => RunOnTick(() => _grunted[GruntCellOf(pos)] = (taken, _calendar.TotalDays));

    /// <summary>
    /// Vintage Story (ItemShears): Mit abgebautem Laub gehen bis zu fünf weitere Laubblöcke aus dem Würfel 3 × 3 × 3 mit, die dem Treffpunkt nächsten zuerst,
    /// mit den gewöhnlichen Funden. Jeder nutzt die Schere einmal ab.
    /// </summary>
    private void ShearLeaves(PlayerSession s, BlockPos hit, ushort broken)
    {
        if (BlockRegistry.Get(broken).Material != BlockMaterial.Leaves || s.Sneaking && s.Inventory.SelectedStack.Id == EpochIds.HedgeTrimmer) return;
        // Treffpunkt: wo der Blick den Block trifft (daneben: das Auge)
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        var dir = Hunting.Direction(s.Yaw, s.Pitch);
        var low = new Vec3d(hit.X, hit.Y, hit.Z);
        var aim = GameClient.RayBox(eye, dir, low, low + new Vec3d(1, 1, 1)) is { } reach ? eye + dir * reach : eye;
        int[] around = [-1, 0, 1];
        var near = (from dy in around
                    from dz in around
                    from dx in around
                    where dx != 0 || dy != 0 || dz != 0
                    let p = hit.Offset(dx, dy, dz)
                    orderby (p.Center - aim).Length
                    select p).ToList();
        int taken = 0;
        foreach (var p in near)
        {
            if (taken >= ToolRules.ShearsTake(s.Inventory.SelectedStack)) return; // genug, oder zerbrochen
            ushort id = _world.GetBlock(p);
            var def = BlockRegistry.Get(id);
            if (def.Material != BlockMaterial.Leaves || !def.Breakable || TradeForbids(s, p) || !ClaimAllows(s, p, ClaimRight.All)) continue;
            var tool = ItemRegistry.Tool(s.Inventory.SelectedStack);
            ushort left = LeftBehind(p, id);
            _world.SetByPlayer(p, left);
            BroadcastBlock(p, left);
            foreach (var drop in RollHarvest(p, id, tool)) DropFromBlock(p, drop);
            WearSelected(s);
            DropStanding(p, id);
            taken++;
        }
    }
}
