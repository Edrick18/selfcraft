using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Getränke, Teil 5: Bienen. Ein Bienenkorb ist ein Behälter ohne Fenster: <see cref="BlockContainer.Timer"/> ist der Spieltag der letzten
/// Prüfung, <see cref="BlockContainer.Progress"/> der Weg zum Einzug (leerer Korb) oder zum vollen Korb. Gezählt wird nach dem Kalender,
/// also auch, wenn niemand in der Nähe war. Ein voller Korb wird durch Abbauen geerntet; wilde Stöcke fallen mit ihrem Stamm.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So oft (in Sekunden) sieht ein Korb nach, wie es um das Volk steht.</summary>
    private const int SkepCheckSeconds = 2;

    private bool TickSkep(BlockContainer c)
    {
        double now = _calendar.TotalDays;
        if (c.Timer <= 0) { c.Timer = now; return false; }
        double hours = System.Math.Max(0, (now - c.Timer) * 24);
        c.Timer = now;
        ushort block = Facings.Base(_world.GetBlock(c.Pos));
        if (block == BlockIds.SkepFull) return false;
        double temperature = AirTemperature(c.Pos.X, c.Pos.Y, c.Pos.Z);
        if (temperature <= Bees.ResetTemperature) { c.Progress = 0; return false; }
        if (temperature <= Bees.SleepTemperature) return false;
        var (flowers, colonies, others) = BeeSurroundings(c.Pos, block);
        if (block == BlockIds.Skep && colonies == 0 || flowers < Bees.FlowersNeeded(others)) return false;
        double need = block == BlockIds.Skep ? Bees.SwarmDays(flowers, others) * 24 : Bees.FillHours;
        c.Progress = System.Math.Min(1, c.Progress + hours / need);
        if (c.Progress < 1) return false;
        c.Progress = 0;
        SetContainerBlock(c, block == BlockIds.Skep ? BlockIds.SkepBees : BlockIds.SkepFull);
        return true;
    }

    /// <summary>Blumen, Völker und weitere Völker rings um einen Korb (beim leeren zählt eines als das, das einzieht).</summary>
    private (int Flowers, int Colonies, int Others) BeeSurroundings(BlockPos pos, ushort block)
    {
        var (flowers, colonies) = Bees.Around((x, y, z) => _world.GetBlock(x, y, z), pos);
        return (flowers, colonies, block == BlockIds.Skep ? System.Math.Max(0, colonies - 1) : colonies);
    }

    private bool UseBees(PlayerSession s, BlockPos pos, ushort block)
    {
        if (UseSmoker(s, pos, block)) return true; // auch am wilden Stock (GameServer.Apiary.cs)
        if (!Bees.IsSkep(block)) return false;
        if (ContainerAt(pos) is not { } c) return true;
        TickSkep(c);
        return Reply(s, SkepText(c));
    }

    private string SkepText(BlockContainer c)
    {
        ushort block = Facings.Base(_world.GetBlock(c.Pos));
        if (block == BlockIds.SkepFull) return "Der Korb ist voll.";
        string what = block == BlockIds.Skep ? "Leerer Korb" : "Korb mit Volk";
        double temperature = AirTemperature(c.Pos.X, c.Pos.Y, c.Pos.Z);
        if (temperature <= Bees.SleepTemperature) return $"{what}: den Bienen ist es zu kalt.";
        var (flowers, colonies, others) = BeeSurroundings(c.Pos, block);
        if (block == BlockIds.Skep && colonies == 0)
            return "Leerer Korb: kein Bienenvolk in der Nähe.";
        int need = Bees.FlowersNeeded(others);
        if (flowers < need) return $"{what}: zu wenige Blumen ({flowers} von {need}).";
        if (block == BlockIds.SkepBees) return $"Das Volk sammelt Honig: der Korb ist zu {c.Progress * 100:0} % voll.";
        double days = (1 - c.Progress) * Bees.SwarmDays(flowers, others);
        return $"Leerer Korb: Bienen haben ihn entdeckt ({flowers} Blumen), in etwa {System.Math.Max(1, System.Math.Ceiling(days)):0} Tagen ziehen sie ein.";
    }

    /// <summary>Wer ein Volk ausraubt, wird vielleicht gestochen.</summary>
    private void DisturbBees(PlayerSession s, BlockPos home) => MaybeSting(s, home, Bees.StingChance);

    private void StungBy(PlayerSession s)
    {
        Reply(s, "Die aufgebrachten Bienen stechen dich.");
        EmitSound(Sound.BeeSting, s.Position + new Vec3d(0, 1.3, 0));
        HurtPlayer(s, Bees.StingDamage, DamageCause.Sting);
    }

    /// <summary>Fällt ein Stamm, fallen auch die wilden Stöcke, die an ihm hängen.</summary>
    private void DropHives(BlockPos log)
    {
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            var p = log.Offset(-dx, 0, -dz);
            ushort id = _world.GetBlock(p);
            if (id != BlockIds.WildHive + f) continue;
            RemoveBlock(p);
            foreach (var drop in RollHarvest(p, id, null)) DropFromBlock(p, drop);
        }
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: wie weit ein Korb ist und was er beim Anklicken sagt.</summary>
    public (double Progress, string Text)? SkepForTest(BlockPos pos)
    {
        (double, string)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { Kind: ContainerKind.Skep } c)
            {
                TickSkep(c);
                result = (c.Progress, SkepText(c));
            }
        });
        return result;
    }
}
