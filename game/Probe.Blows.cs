using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>Ein Schaf hinter hohem Gras: Der Speer trifft es durch das Gras hindurch, das Gras bleibt stehen; die leere Hand meint das Gras.</summary>
    private async Task StrikeThroughGrass(GameSession s)
    {
        var server = s.Server!;
        void Check(bool ok, string what) { if (ok) Note("  " + what); else Fail(what); }
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var area = new List<(BlockPos, ushort)>();
        for (int x = -8; x <= 8; x++)
        for (int z = -8; z <= 8; z++)
        {
            area.Add((feet.Offset(x, -1, z), Soil.Grass(2)));
            for (int y = 0; y <= 4; y++) area.Add((feet.Offset(x, y, z), y == 0 && z is <= -1 and >= -3 ? BlockIds.TallGrass : BlockIds.Air));
        }
        Stage(s, area);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, 0, -2)) == BlockIds.TallGrass, 8, "das Gras steht");
        await HandTo(s, 0, new ItemStack(ItemIds.FlintSpear, 1));
        await HandTo(s, 1, new ItemStack(BlockIds.Planks, 4));
        s.Client.SelectSlot(0);

        var stand = Spot(feet, 0, 0, 0.3);
        var place = Spot(feet, 0, 0, -3.1);
        var mark = place + new Vec3d(0, 0.5, 0);
        int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, place);
        await Until(() => s.Client.Entities.ContainsKey(sheep), 5, "das Schaf ist da");
        async Task Hold(double seconds) { for (double t = 0; t < seconds; t += 0.05) { server.MoveAnimalForTest(sheep, place); await Still(s, stand, mark, 0.05); } }
        int Blades() { int n = 0; for (int x = -8; x <= 8; x++) for (int z = -3; z <= -1; z++) if (s.Client.World.GetBlock(feet.Offset(x, 0, z)) == BlockIds.TallGrass) n++; return n; }
        int before = Blades();

        s.Client.SelectSlot(2);
        await Hold(0.5);
        Check(s.Player.TargetCreature is null && s.Player.Target is { } t0 && s.Client.World.GetBlock(t0.Block) == BlockIds.TallGrass, "mit leerer Hand ist das Gras gemeint");
        s.Client.SelectSlot(1);
        await Hold(0.5);
        Check(s.Player.TargetCreature is null, "mit einem Block in der Hand ist das Gras gemeint");
        s.Client.SelectSlot(0);
        await Hold(0.6);
        Check(s.Player.TargetCreature == sheep, "mit dem Speer steht das Schaf hinter dem Gras im Fadenkreuz");
        Shot("schlag_1_im_blick");
        await Hold(0.4); // das Foto dauert: das Schaf erst zurückstellen
        float whole = server.AnimalForTest(sheep)?.Health ?? 0;
        GunMouse(MouseButton.Left, true);
        await Frame();
        GunMouse(MouseButton.Left, false);
        for (double t = 0; t < 1.5 && server.AnimalForTest(sheep) is { } a && a.Health == whole; t += 0.03) await Hold(0.03);
        Shot("schlag_2_getroffen");
        Check((server.AnimalForTest(sheep)?.Health ?? 0) < whole, $"der Stich traf: {server.AnimalForTest(sheep)?.Health:0.#} von {whole:0.#} Leben");
        Check(Blades() == before, $"das Gras steht noch ({Blades()} von {before})");
        server.RemoveCreatureForTest(sheep);
        await Hold2(0.3);

        // Ohne Tier dahinter mäht der Speer wie vorher das Gras
        await Hold2(0.3);
        Check(s.Player.TargetCreature is null && s.Player.Target is { } t1 && s.Client.World.GetBlock(t1.Block) == BlockIds.TallGrass, "ohne Tier dahinter ist wieder das Gras gemeint");
        async Task Hold2(double seconds) => await Still(s, stand, mark, seconds);
    }
}
