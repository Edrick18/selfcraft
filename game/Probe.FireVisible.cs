using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 6, Teil 1 im Probelauf: hinter dem Spieler eine ebene Fläche mit vier Reihen. Töpferware am Boden, die Brenngrube in
/// ihren vier Schichten mit Ware darin, Feuerstellen mit Topf, Tiegel und Fleisch am Spieß, Holzstapel in vier Stufen.
/// </summary>
public partial class Probe
{
    private async Task FireVisible(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        // Fläche: Granit, darüber Luft
        var clear = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -8; a <= -2; a++)
        for (int sd = -4; sd <= 6; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        ItemStack One(ushort id) => new(id, 1);
        var raw = new[] { One(ItemIds.RawBowl), One(ItemIds.RawCookingPot), One(ItemIds.RawCrucible), One(ItemIds.RawBowl) };

        // Reihe 1: am Boden abgestellt
        BlockPos[] ground = [At(-3, -2), At(-4, -2), At(-5, -2), At(-6, -2)];
        // Reihe 2: Brenngrube, Schicht für Schicht
        BlockPos[] kiln = [At(-3, 0), At(-4, 0), At(-5, 0), At(-6, 0)];
        // Reihe 3: Feuerstellen
        BlockPos[] fires = [At(-3, 2), At(-4, 2), At(-5, 2)];
        // Reihe 4: Holzstapel
        BlockPos[] piles = [At(-3, 4), At(-4, 4), At(-5, 4), At(-6, 4)];
        int[] wood = [4, 12, 20, 32];

        server.SetBlocks(
            (ground[0], BlockIds.GroundStorage), (ground[1], BlockIds.GroundStorage), (ground[2], BlockIds.GroundStorage), (ground[3], BlockIds.GroundStorage),
            (kiln[0], BlockIds.KilnGrass), (kiln[1], BlockIds.KilnSticks), (kiln[2], BlockIds.PitKiln), (kiln[3], BlockIds.PitKilnLit),
            (fires[0], BlockIds.CampfireLit), (fires[1], BlockIds.CampfireLit), (fires[2], BlockIds.Campfire),
            (piles[0], BlockIds.FirewoodPile), (piles[1], BlockIds.FirewoodPile), (piles[2], BlockIds.FirewoodPile), (piles[3], BlockIds.FirewoodPile));
        await Until(() => s.Client.World.GetBlock(piles[3]) == BlockIds.FirewoodPile && s.Client.World.GetBlock(kiln[3]) == BlockIds.PitKilnLit, 3, "Fläche steht");

        ItemStack[][] onGround =
        [
            [One(ItemIds.Bowl), One(ItemIds.CookingPot), One(ItemIds.Crucible), One(ItemIds.BowlMeal0)],
            [new ItemStack(ItemIds.Brick, 12)],
            [One(ItemIds.RawVessel)],
            [One(Metals.RawMold(MoldShape.Ingot)), One(ItemIds.WashPan), One(ItemIds.RawCookingPot), One(ItemIds.PotMeal0)],
        ];
        for (int i = 0; i < ground.Length; i++)
            for (int k = 0; k < onGround[i].Length; k++) server.PutInContainerForTest(ground[i], k, onGround[i][k]);
        foreach (var p in kiln)
            for (int k = 0; k < raw.Length; k++) server.PutInContainerForTest(p, k, raw[k]);
        server.PutInContainerForTest(fires[0], ContainerRules.InputSlot, One(ItemIds.PotMeal0));
        server.PutInContainerForTest(fires[1], ContainerRules.InputSlot, One(ItemIds.CrucibleMolten));
        server.PutInContainerForTest(fires[2], ContainerRules.InputSlot, One(ItemIds.RawMeat));
        for (int i = 0; i < piles.Length; i++) server.PutInContainerForTest(piles[i], 0, new ItemStack(ItemIds.Firewood, wood[i]));

        await Until(() => ground.Concat(kiln).Concat(fires).All(p => s.DisplayView.PartsAt(p) > 0), 4, "Ware, Grube und Feuer zeigen ihre Stücke");
        await Until(() => Enumerable.Range(0, piles.Length).All(i => s.Client.World.GetBlock(piles[i]) == Piles.Block(wood[i])), 3, "Stapel nach Menge");
        Note("Gezeigt: " + string.Join(", ", ground.Concat(kiln).Concat(fires).Select(p => s.DisplayView.PartsAt(p))) + " Quader; Stapel " +
             string.Join(", ", piles.Select(p => Piles.Stage(s.Client.World.GetBlock(p)))) + " Lagen");

        async Task Look(double ahead, double side, double up, float yaw, double pitch, string shot)
        {
            s.Player.Body.Position = new Vec3d(feet.X + ahead, feet.Y + up, feet.Z + side);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
            await Seconds(0.8);
            Shot(shot);
        }
        // Blick nach Westen (−X) die Reihen entlang, jeweils von schräg oben
        float west = MathF.PI / 2;
        await Look(-1.2, -2.6, 0.2, west + 0.25f, -0.75, "81_ware_am_boden");
        await Look(-1.2, -0.6, 0.2, west + 0.25f, -0.7, "82_brenngrube_schichten");
        await Look(-1.6, 1.4, 0.2, west + 0.3f, -0.6, "83_topf_tiegel_feuer");
        await Look(-1.2, 3.0, 0.0, west + 0.35f, -0.3, "84_holzstapel");
        await Look(-0.5, 1.0, 2.5, west, -0.75, "85_feuer_sichtbar_ueberblick");

        // Wegnehmen: der Topf verschwindet von der Feuerstelle
        server.PutInContainerForTest(fires[0], ContainerRules.InputSlot, ItemStack.Empty);
        await Until(() => s.DisplayView.PartsAt(fires[0]) == 0, 3, "Topf vom Feuer genommen");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
