using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Schneekugeln rollen, Schneemänner bauen, schmücken und schmelzen lassen, dazu die Eisfiguren.</summary>
public sealed partial class GameServer
{
    // ---------------- Kugeln ----------------

    /// <summary>Umschalt und Rechtsklick mit einem Schneeball auf Schnee: Daraus wird die kleinste Kugel.</summary>
    private bool StartBall(PlayerSession s, BlockPos pos, ushort block)
    {
        var at = SnowLayers.Is(block) && block != SnowLayers.SnowBlock ? pos : pos.Offset(0, 1, 0);
        if (!Standable(at)) return Reply(s, "Hier ist kein Platz für eine Schneekugel.");
        if (!ClaimAllows(s, at, ClaimRight.All)) return true;
        SetSnow(at, 0);
        PutBall(at, 0);
        if (!Creative(s)) s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        EmitSound(Sound.SnowScoop, at.Center);
        return true;
    }

    /// <summary>Frei und darunter fest: Hier kann eine Kugel liegen.</summary>
    private bool Standable(BlockPos p) =>
        WorldConstants.IsInsideHeight(p.Y) && _world.HasChunk(p.Chunk) && _world.GetBlock(p) is var id && (SnowLayers.Is(id) && id != SnowLayers.SnowBlock || BlockRegistry.Get(id).Replaceable && !BlockRegistry.IsLiquid(id))
        && Chiseled.Supports(_world, p.Offset(0, -1, 0));

    private void PutBall(BlockPos pos, int size)
    {
        ushort id = (ushort)(LeisureIds.Ball + size);
        SetSteamBlock(pos, id);
        StartBlockTimer(pos, id, LeisureRules.FirstLook);
    }

    private bool UseBall(PlayerSession s, BlockPos pos, ushort block, ushort hand, bool sneak)
    {
        int size = block - LeisureIds.Ball;
        if (LeisureIds.IsBall(hand)) // die nächste Kugel obenauf
        {
            int next = hand - LeisureIds.Ball;
            if (next > size) return Reply(s, "Die obere Kugel darf nicht größer sein als die untere.");
            if (!StackBall(s, pos, size, next)) return true;
            if (!Creative(s)) s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
            return true;
        }
        if (sneak)
        {
            if (hand == Content.Thrown.ThrownItems.Snowball)
            {
                if (size >= LeisureIds.BallSizes - 1) return Reply(s, "Größer wird sie nicht.");
                if (s.Inventory.SelectedStack.Count < size + 2 && !Creative(s)) return Reply(s, $"Dafür braucht es {size + 2} Schneebälle.");
                if (!Creative(s)) s.Inventory.Take(s.Inventory.Selected, size + 2);
                PutBall(pos, size + 1);
                SendInventory(s);
                EmitSound(Sound.SnowScoop, pos.Center, 1, 0.9f);
                return true;
            }
            if (hand != 0) return false;
            SetSteamBlock(pos, BlockIds.Air);
            GiveOrDrop(s, new ItemStack(block, 1), pos.Center);
            EmitSound(Sound.SnowScoop, pos.Center, 1, 1.1f);
            return true;
        }
        if (hand != 0 && BlockRegistry.Exists(hand)) return false;
        return RollBall(s, pos, size);
    }

    /// <summary>Ein Stoß: Die Kugel rollt ein Feld vom Spieler weg, nimmt den Schnee dort auf und wächst. Sie lässt eine Spur zurück.</summary>
    private bool RollBall(PlayerSession s, BlockPos pos, int size)
    {
        var (dx, dz) = (pos.X + 0.5 - s.Position.X, pos.Z + 0.5 - s.Position.Z);
        var way = System.Math.Abs(dx) >= System.Math.Abs(dz) ? (X: System.Math.Sign(dx), Z: 0) : (X: 0, Z: System.Math.Sign(dz));
        if (way == (0, 0)) return true;
        var to = pos.Offset(way.X, 0, way.Z);
        ushort there = _world.GetBlock(to);
        if (LeisureIds.IsBall(there)) // an eine andere gerollt: aufgesetzt, wenn sie passt
        {
            if (there - LeisureIds.Ball < size) return Reply(s, "Die Kugel ist zu groß, um oben draufzupassen.");
            if (StackBall(s, to, there - LeisureIds.Ball, size)) SetSteamBlock(pos, BlockIds.Air);
            return true;
        }
        if (!Standable(to))
        {
            var up = to.Offset(0, 1, 0);
            var down = to.Offset(0, -1, 0);
            if (Standable(down) && !BlockRegistry.IsSolid(there) && BlockRegistry.Get(there).Replaceable) to = down; // hinab rollt sie von selbst
            else if (size < 3 && Standable(up) && !BlockRegistry.IsSolid(_world.GetBlock(pos.Offset(0, 1, 0)))) to = up; // kleine schafft man eine Stufe hinauf
            else return Reply(s, "Dort geht es nicht weiter.");
        }
        if (!ClaimAllows(s, to, ClaimRight.All)) return true;
        ushort ground = _world.GetBlock(to);
        bool snow = SnowLayers.Is(ground) || _world.GetBlock(to.Offset(0, -1, 0)) == SnowLayers.SnowBlock;
        if (SnowLayers.Is(ground)) SetSnow(to, 0);
        SetSteamBlock(pos, BlockIds.Air);
        PutBall(to, System.Math.Min(LeisureIds.BallSizes - 1, size + (snow ? 1 : 0)));
        SendNear(to.Center, 64, new BallRolledMsg(pos, to));
        EmitSound(Sound.BallRoll, to.Center, 1, 1.15f - size * 0.07f);
        return true;
    }

    /// <summary>Setzt eine Kugel auf die andere: Daraus wird ein Schneemann, der zum Spieler schaut.</summary>
    private bool StackBall(PlayerSession s, BlockPos pos, int low, int next)
    {
        var above = pos.Offset(0, 1, 0);
        if (!BlockRegistry.Get(_world.GetBlock(above)).Replaceable) return !Reply(s, "Darüber muss ein Block frei sein.");
        int facing = Doors.FacingFromYaw(s.Yaw);
        SetSteamBlock(pos, (ushort)(LeisureIds.Snowman + facing));
        SetSteamBlock(above, (ushort)(LeisureIds.SnowmanTop + facing));
        if (ContainerAt(pos) is { } c)
        {
            c.Setting = Snowmen.Pack(low, next, -1);
            c.Timer = GameHours;
            ShowLeisure(c);
        }
        EmitSound(Sound.SnowScoop, pos.Center, 1, 0.8f);
        return true;
    }

    // ---------------- Schneemann ----------------

    private bool UseSnowman(PlayerSession s, BlockPos pos, ushort hand, bool sneak)
    {
        if (ContainerAt(pos) is not { } c || c.Kind != LeisureIds.SnowmanKind) return false;
        var (low, middle, head) = Snowmen.Unpack(c.Setting);
        bool Done(Sound sound, float pitch = 1)
        {
            ShowLeisure(c);
            SendInventory(s);
            EmitSound(sound, pos.Offset(0, 1, 0).Center, 0.9f, pitch);
            return true;
        }
        if (LeisureIds.IsBall(hand))
        {
            if (head >= 0) return Reply(s, "Drei Kugeln genügen.");
            if (hand - LeisureIds.Ball > middle) return Reply(s, "Die obere Kugel darf nicht größer sein als die untere.");
            c.Setting = Snowmen.Pack(low, middle, hand - LeisureIds.Ball);
            if (!Creative(s)) s.Inventory.Take(s.Inventory.Selected, 1);
            return Done(Sound.SnowScoop, 0.9f);
        }
        if (hand == Content.Thrown.ThrownItems.Snowball)
        {
            if (c.Progress < 0.02) return Reply(s, "Er ist heil.");
            c.Progress = System.Math.Max(0, c.Progress - 0.12);
            if (!Creative(s)) s.Inventory.Take(s.Inventory.Selected, 1);
            return Done(Sound.SnowScoop, 1.1f);
        }
        if (hand == 0)
        {
            if (!sneak) return true;
            for (int i = Snowmen.Slots - 1; i >= 0; i--)
            {
                if (c.Slots[i].IsEmpty) continue;
                var one = c.Slots[i].WithCount(1);
                c.Slots[i] = c.Slots[i].Count > 1 ? c.Slots[i].WithCount(c.Slots[i].Count - 1) : ItemStack.Empty;
                GiveOrDrop(s, one, pos.Center + new Vec3d(0, 1, 0));
                return Done(HandlingNoise.Of(one.Id));
            }
            return true;
        }
        int slot = Snowmen.SlotFor(hand);
        if (slot < 0) return false;
        if (head < 0) return Reply(s, "Ihm fehlt noch der Kopf.");
        if (slot == Snowmen.Tool && c.Slots[Snowmen.Arms].IsEmpty) return Reply(s, "Erst braucht er Arme: zwei Stöcke.");
        var at = c.Slots[slot];
        if (!at.IsEmpty && (at.Id != hand || at.Count >= Snowmen.Most(slot))) return Reply(s, "Das hat er schon.");
        c.Slots[slot] = at.IsEmpty ? s.Inventory.SelectedStack.WithCount(1) : at.WithCount(at.Count + 1);
        if (!Creative(s)) s.Inventory.Take(s.Inventory.Selected, 1);
        return Done(HandlingNoise.Of(hand));
    }

    /// <summary>Alle paar Sekunden: Über null schmilzt er, im Regen schneller; Neuschnee bessert ihn aus. Zuletzt liegt nur noch da, was er trug.</summary>
    private void TickSnowmen()
    {
        foreach (var pos in _active.Where(p => _world.GetBlock(p) is var id && LeisureIds.IsSnowman(id) && !LeisureIds.IsSnowmanTop(id)).ToArray())
        {
            if (ContainerAt(pos) is not { } c) continue;
            double hours = c.Timer <= 0 ? 0 : System.Math.Clamp(GameHours - c.Timer, 0, 96);
            c.Timer = GameHours;
            var head = pos.Offset(0, 2, 0);
            double t = AirTemperature(pos.X, pos.Y, pos.Z);
            bool falls = WeatherAt(pos.X, pos.Y, pos.Z).Precipitation > 0 && Weather.UnderSky(_world, head.X, head.Y, head.Z);
            c.Progress = System.Math.Clamp(c.Progress + hours * Snowmen.MeltPerHour(t, falls && t > 0, falls && t <= 0), 0, 1);
            if (c.Progress < 1)
            {
                ShowLeisure(c);
                continue;
            }
            DropContainerContents(pos);
            SetSteamBlock(pos.Offset(0, 1, 0), BlockIds.Air);
            SetSteamBlock(pos, BlockIds.Air);
            EmitSound(Sound.Drip, pos.Center);
        }
    }

    // ---------------- Schmelzen ----------------

    /// <summary>Aus <see cref="TimerHours"/>: Kugeln und Eisfiguren.</summary>
    private static double LeisureHours(ushort id) => LeisureIds.IsBall(id) || LeisureIds.IsIce(id) ? LeisureRules.FirstLook : 0;

    /// <summary>Aus <see cref="BlockTimerDone"/>: Bei Frost wird später wieder nachgesehen, sonst verliert das Stück eine Stufe.</summary>
    private void LeisureTimerDone(BlockPos pos, ushort block)
    {
        double t = AirTemperature(pos.X, pos.Y, pos.Z);
        if (t <= 0)
        {
            StartBlockTimer(pos, block, LeisureRules.FrostLook);
            return;
        }
        bool last = LeisureIds.IsBall(block) ? block == LeisureIds.Ball : LeisureIds.IceStage(block) == LeisureIds.IceStages - 1;
        ushort next = last ? BlockIds.Air : (ushort)(LeisureIds.IsBall(block) ? block - 1 : block + 4);
        SetSteamBlock(pos, next);
        EmitSound(Sound.Drip, pos.Center, 0.8f);
        if (!last) StartBlockTimer(pos, next, LeisureRules.MeltHours(t));
    }
}
