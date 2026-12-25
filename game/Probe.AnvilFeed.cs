using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>
    /// Schmiedestraße ohne Handgriff: Truhe → Greifer → Esse → Greifer → Bronzeamboss mit Hammerwerk → Greifer → Truhe, alles an der Welle einer
    /// Dampfmaschine. Fotos: ganze Straße, Luppe unter dem Hammerkopf, Trichter über dem Amboss (kommt er dem Stiel in die Quere?).
    /// </summary>
    private async Task ForgeLine(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -11; a <= -1; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 5; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        BlockPos from = At(-9, 0), forge = At(-7, 0), anvil = At(-5, 0), to = At(-3, 0), hammer = At(-5, 1), engine = At(-10, 0, 1);
        ushort east = Facings.Make(BlockIds.Grabber, 1);
        (BlockPos, ushort)[] build =
        [
            (from, BlockIds.Chest), (At(-8, 0), east), (forge, BlockIds.Forge), (At(-6, 0), east), (anvil, BlockIds.BronzeAnvil), (At(-4, 0), east), (to, BlockIds.Chest),
            (At(-11, 0), BlockIds.Granite), (At(-10, -1), BlockIds.Granite), (At(-10, 1), BlockIds.Granite), (At(-10, 0), BlockIds.Water),
            (engine, Facings.Make(BlockIds.SteamEngine, 1)), (At(-9, 0, 1), BlockIds.Axle), (At(-8, 0, 1), BlockIds.Distributor), (At(-7, 0, 1), BlockIds.Axle),
            (At(-6, 0, 1), BlockIds.Distributor), (At(-5, 0, 1), BlockIds.Axle), (At(-4, 0, 1), BlockIds.Distributor),
            (At(-4, 1, 1), PowerNet.Gear(3, 5)), (At(-4, 1), PowerNet.Gear(1, 2)), (hammer, BlockIds.TripHammer),
        ];
        server.SetBlocks(build);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Schmiedestraße steht");
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
        server.LightForTest(engine);
        server.PutInContainerForTest(forge, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 16));
        server.LightForTest(forge);
        await Until(() => server.PowerAt(hammer) is { Supply: > 0, Ratio: > 0.99 }, 6, "Hammerwerk hat Kraft");

        s.Player.Body.Position = new Vec3d(anvil.X - 0.6, anvil.Y, anvil.Z - 3.6);
        await AimAt(s, anvil, 0, 8, 8);
        server.PutInContainerForTest(from, 0, new ItemStack(ItemIds.Bloom, 2));
        int Count(BlockPos p, ushort id) => server.ContainerSlotsForTest(p).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);
        await Until(() => Count(forge, ItemIds.Bloom) == 1, 10, "der erste Greifer legt eine Luppe in die Esse");
        await Seconds(1);
        Shot("895_schmiedestrasse_esse");

        var clock = System.Diagnostics.Stopwatch.StartNew();
        await Until(() => s.Client.PieceOn(anvil) is { SlagCount: > 0 }, 240, "der zweite Greifer legt die durchgeglühte Luppe auf den Amboss");
        Note($"Schmiedestraße: Luppe nach {clock.Elapsed.TotalSeconds:0} s auf dem Amboss, {Heat.Of(server.ContainerSlotsForTest(anvil)[ContainerRules.AnvilInputSlot]):0} °C");
        await Until(() => s.RotorView.HelveAt(hammer) > HelveMotion.MaxTilt * 0.9f, 3, "Stiel oben");
        Shot("896_schmiedestrasse_amboss");
        await Until(() => Count(to, Metals.Ingot(Metal.Iron)) == 1, 60, "der dritte Greifer legt den Eisenbarren in die Truhe");
        Note($"Schmiedestraße: erster Eisenbarren nach {clock.Elapsed.TotalSeconds:0} s in der Truhe");
        if (server.LooseItemCount(ItemIds.Bloom) + server.LooseItemCount(Metals.Ingot(Metal.Iron)) > 0) Fail("an der Schmiedestraße liegt etwas herum");

        // Trichter statt Greifer: steht direkt über dem Amboss, der Stiel schlägt darunter
        server.SetBlocks((At(-5, 0, 1), BlockIds.Hopper), (At(-6, 0), BlockIds.Air), (At(-6, 0, 1), BlockIds.Air));
        await Until(() => s.Client.World.GetBlock(At(-5, 0, 1)) == BlockIds.Hopper, 3, "Trichter über dem Amboss");
        server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, ItemStack.Empty);
        server.PutInContainerForTest(At(-5, 0, 1), 0, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1300));
        await Until(() => s.Client.PieceOn(anvil) is not null || s.Client.Anvils.ContainsKey(anvil), 5, "Luppe aus dem Trichter auf dem Amboss");
        s.Player.Body.Position = new Vec3d(anvil.X - 2.2, anvil.Y, anvil.Z - 1.2);
        await AimAt(s, anvil, 8, 12, 10);
        await Seconds(0.5);
        Shot("897_trichter_ueber_amboss");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
