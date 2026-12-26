using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>Fische mit der Waffe erlegen: anzielen, zustechen, werfen; der Fang treibt oben. Dazu: Mit der Angel in der Hand stören Fische nicht.</summary>
    private async Task FishSpear(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.RemoveFishesForTest();
        server.ClearInventoryForTest("Probe");
        await HandTo(s, 0, new ItemStack(ItemIds.FlintSpear, 1));
        await HandTo(s, 1, new ItemStack(ItemIds.StickRod, 1));
        s.Client.SelectSlot(0);
        var stand = Spot(feet, 0, 0, -1.3);
        int Set(FishKind kind, Vec3d at, double size)
        {
            int id = server.SpawnFishForTest(kind, at, size, 0, -MathF.PI / 2);
            server.LureFishForTest(id, s.Client.PlayerId, at, 0.2, hooked: false); // er hält still wie vor einem Köder
            return id;
        }
        Vec3d At(int id) => s.Client.Entities.TryGetValue(id, out var e) ? e.Position : default;
        int Loose(FishKind kind) => server.LooseItemCount(Fishes.ItemOf(kind)) + s.Client.Inventory.CountOf(Fishes.ItemOf(kind));

        // Ein Hecht dicht am Ufer: Er ist im Blick, ein Stich genügt nicht
        var near = Spot(feet, 0, -1.7, -4);
        int pike = Set(FishKind.Pike, near, 1);
        await Until(() => s.Client.Entities.ContainsKey(pike), 5, "Hecht");
        await Still(s, stand, near, 1);
        for (int i = 0; i < 60 && s.Player.TargetCreature != pike; i++) await Still(s, stand, At(pike), 0.05);
        if (s.Player.TargetCreature != pike) Fail("der Hecht ist nicht im Fadenkreuz");
        Shot("speer_1_im_blick");
        s.Client.SelectSlot(1);
        await Still(s, stand, At(pike), 0.4);
        if (s.Player.TargetCreature == pike) Fail("mit der Angel in der Hand steht der Hecht im Weg");
        s.Client.SelectSlot(0);
        await Still(s, stand, At(pike), 0.4);
        GunMouse(MouseButton.Left, true);
        await Frame();
        GunMouse(MouseButton.Left, false);
        for (double t = 0; t < 1.5 && server.FishHealthForTest(pike) == Fishes.Get(FishKind.Pike).Health; t += 0.03) await Still(s, stand, At(pike), 0.03);
        await Still(s, stand, At(pike), 0.05);
        Shot("speer_2_getroffen");
        Note($"Hecht nach dem ersten Stich: {server.FishHealthForTest(pike)?.ToString() ?? "tot"} von {Fishes.Get(FishKind.Pike).Health} Leben, Laune {server.FishesForTest().FirstOrDefault(f => f.Id == pike)?.Mood}");
        if (server.FishHealthForTest(pike) == Fishes.Get(FishKind.Pike).Health) Fail("der Stich traf nicht");
        server.RemoveFishesForTest();

        // Ein Rotauge stirbt am Stich und treibt nach oben
        int lying = Loose(FishKind.Roach); // vom vorigen Lauf in dieser Welt kann noch eines treiben
        int roach = Set(FishKind.Roach, near, 1);
        await Until(() => s.Client.Entities.ContainsKey(roach), 5, "Rotauge");
        for (int i = 0; i < 60 && s.Player.TargetCreature != roach; i++) await Still(s, stand, At(roach), 0.05);
        await Still(s, stand, At(roach), 0.8);
        GunMouse(MouseButton.Left, true);
        await Frame();
        GunMouse(MouseButton.Left, false);
        for (double t = 0; t < 2 && Loose(FishKind.Roach) == lying; t += 0.05) await Still(s, stand, near, 0.05);
        if (Loose(FishKind.Roach) != lying + 1) Fail($"nach dem Stich liegen {Loose(FishKind.Roach) - lying} Rotaugen mehr da");
        await Still(s, Spot(feet, 0, 0, -0.9), near + new Vec3d(0, 0.8, 0), 1.6);
        Shot("speer_3_treibt_oben");
        double top = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        if (s.Client.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Item && e.ItemId == Fishes.ItemOf(FishKind.Roach)) is { } floating)
        {
            Note($"Das Rotauge treibt {top - floating.Position.Y:0.00} unter der Fläche");
            if (top - floating.Position.Y > 0.5) Fail("der tote Fisch treibt nicht oben");
        }
        else Note("Das Rotauge ist schon eingesammelt");

        // Der Wurf ins Wasser: ein Barsch fünf Blöcke weit
        var away = Spot(feet, 0.5, -1.5, -6);
        int perch = Set(FishKind.Perch, away, 1.2);
        await Until(() => s.Client.Entities.ContainsKey(perch), 5, "Barsch");
        await Still(s, stand, away, 0.6);
        // Der Speer fällt auf dem Weg, und das Wasser bremst ihn: Man hält über den Fisch, wie beim Wurf auf ein Tier
        foreach (double above in new[] { 0.55, 0.75, 0.4 })
        {
            if (server.FishHealthForTest(perch) is null) break;
            await HandTo(s, 0, new ItemStack(ItemIds.FlintSpear, 1));
            s.Client.SelectSlot(0);
            RightMouse(true);
            await Still(s, stand, away + new Vec3d(0, above, 0), 1.3);
            Shot("speer_4_ausgeholt");
            RightMouse(false);
            for (double t = 0; t < 2 && server.FishHealthForTest(perch) is not null; t += 0.05) await Still(s, stand, away + new Vec3d(0, above, 0), 0.05);
            Note($"Wurf {above:0.00} über den Barsch gezielt: {(server.FishHealthForTest(perch) is null ? "getroffen" : "vorbei")}");
        }
        if (server.FishHealthForTest(perch) is { } left) Fail($"der Wurf hat den Barsch nicht getötet ({left} Leben)");
        await Still(s, stand, away + new Vec3d(0, 0.8, 0), 1.2);
        Shot("speer_5_nach_dem_wurf");
        server.RemoveFishesForTest();
    }
}
