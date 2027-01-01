using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Water (4) am Server: die Gießkanne füllen, gießen und Feuer löschen.</summary>
public sealed partial class GameServer
{
    /// <summary>Wann ein Spieler zuletzt gegossen hat, damit die gehaltene Taste die Zeit zählt, und der Rest unter einer Zehntelsekunde.</summary>
    private readonly Dictionary<int, (double Last, double Carry)> _poured = new();

    /// <summary>So schnell wird ein gegossenes Feld nass (Sekunden bis ganz), seine Nachbarn dreimal so langsam.</summary>
    internal const double CanSeconds = 2;

    /// <summary>Aus <see cref="WaterPack.UseBlock"/>.</summary>
    internal bool WaterUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        var can = s.Inventory.SelectedStack;
        if (sneak || !WaterCans.Holds(can.Id)) return false;
        if (BlockRegistry.IsStillWater(block) || BlockRegistry.IsFlowingWater(block) || Angling.InWater(block))
        {
            if (!WaterCans.HasRoom(can)) return true;
            // Vintage Story: Salzwasser ist eine andere Flüssigkeit, damit füllt man die Kanne nicht
            if (BlockRegistry.IsStillWater(block) && FishHabitat.WaterAt(_world.Generator, _world, pos.X, pos.Y, pos.Z) == FishWater.Sea) return true;
            s.Inventory.SetSlot(s.Inventory.Selected, WaterCans.Filled(can));
            SendInventory(s);
            EmitSound(Sound.Splash, pos.Center, 0.5f, 1.3f);
            return true;
        }
        bool fire = Blazes.Near(_world, pos) || block is BlockIds.CampfireLit or BlockIds.ForgeLit or BlockIds.PitKilnLit;
        if (!WaterCans.IsFull(can.Id) || !fire && WaterCans.Yields(block)) return false; // Truhe und Co. öffnen
        Pour(s, pos, block);
        return true;
    }

    private void Pour(PlayerSession s, BlockPos pos, ushort block)
    {
        double now = Now;
        var was = _poured.GetValueOrDefault(s.Id, (Last: double.MinValue, Carry: 0));
        bool fresh = now - was.Last > 0.7;
        double step = fresh ? 0.25 : System.Math.Min(0.35, now - was.Last);
        double tenths = (fresh ? 0 : was.Carry) + step * 10;
        int whole = (int)tenths;
        _poured[s.Id] = (now, tenths - whole);
        var (beside, corner) = WaterCans.Spread(s.Inventory.SelectedStack.Id);
        s.Inventory.SetSlot(s.Inventory.Selected, WaterCans.Poured(s.Inventory.SelectedStack, whole));
        SendInventory(s);
        if (fresh || (int)(now / 0.75) != (int)(was.Last / 0.75)) EmitSound(Sound.Pour, pos.Center, 0.6f, 1.4f);
        DouseByCan(pos, block);
        // Gezielt auf eine Pflanze zählt das Feld darunter
        var field = Soil.IsFarmland(block) ? pos : pos.Offset(0, -1, 0);
        if (!Soil.IsFarmland(_world.GetBlock(field))) return;
        Soak(field, step / CanSeconds);
        foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
        {
            Soak(field.Offset(x, 0, z), step / CanSeconds * beside);
            if (corner > 0) Soak(field.Offset(x - z, 0, z + x), step / CanSeconds * corner); // um eine Ecke weiter
        }
    }

    private void Soak(BlockPos field, double share)
    {
        ushort soil = _world.GetBlock(field);
        if (!Soil.IsFarmland(soil)) return;
        var st = SoilStateAt(field, soil);
        st.Moisture = System.Math.Min(1, st.Moisture + share);
        st.Sprinkled = _calendar.TotalDays;
    }

    /// <summary>Vintage Story: Die Kanne löscht Brenngrube und Esse; dazu, was an Flammen und Feuerstelle in der Nähe brennt.</summary>
    private void DouseByCan(BlockPos pos, ushort block)
    {
        bool doused = false;
        foreach (var p in _blazes.Keys.Where(p => System.Math.Abs(p.X - pos.X) <= 1 && System.Math.Abs(p.Y - pos.Y) <= 1 && System.Math.Abs(p.Z - pos.Z) <= 1).ToList())
        {
            PutOutBlaze(p);
            doused = true;
        }
        if (block is BlockIds.CampfireLit or BlockIds.ForgeLit or BlockIds.PitKilnLit && ContainerAt(pos) is { Lit: true } c)
        {
            c.Lit = false;
            c.BurnLeft = c.BurnTotal = 0;
            c.Timer = 0;
            if (block == BlockIds.PitKilnLit) c.Progress = 0; // der Brand ist abgebrochen, der Ton bleibt roh
            SetContainerBlock(c, block == BlockIds.CampfireLit ? BlockIds.Campfire : block == BlockIds.ForgeLit ? BlockIds.Forge : BlockIds.PitKiln);
            UpdateViewers(c);
            doused = true;
        }
        if (doused) EmitSound(Sound.Quench, pos.Center);
    }
}
