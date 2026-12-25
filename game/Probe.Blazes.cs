using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Übergreifendes Feuer: Ein Funke der Brenngrube steckt das Gras an, der Brand läuft zur Holzhütte, die Wand brennt. Ein Eimer Wasser löscht
/// einen Teil, der Rest brennt aus; dazu alle sieben Flammen einzeln.
/// </summary>
public partial class Probe
{
    private async Task WildFire(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/feuer an");
        var clear = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int x = -4; x <= 12; x++)
        for (int z = -9; z <= 6; z++)
        {
            for (int down = 1; down <= 3; down++) clear.Add((P(x, -down, z), down == 1 ? Soil.Grass(Soil.DefaultTier) : Soil.Dirt(Soil.DefaultTier)));
            for (int up = 0; up <= 7; up++) clear.Add((P(x, up, z), BlockIds.Air));
        }
        // Hütte 4 × 3 aus Brettern mit Stämmen an den Ecken und einem Fenster, davor Gras und eine brennende Brenngrube
        for (int x = 5; x <= 9; x++)
        for (int z = -7; z <= -4; z++)
        for (int y = 0; y <= 3; y++)
        {
            bool side = x is 5 or 9 || z is -7 or -4, corner = x is 5 or 9 && z is -7 or -4;
            if (y == 3 || side) clear.Add((P(x, y, z), y < 3 && corner ? BlockIds.Log : BlockIds.Planks));
        }
        clear.Add((P(7, 1, -4), BlockIds.Air));
        clear.Add((P(7, 0, -4), BlockIds.Air));
        server.SetBlocks([.. clear]);
        var grass = (from x in Enumerable.Range(-2, 13) from z in Enumerable.Range(-3, 6) where (x * 7 + z * 5) % 4 != 0 && (x, z) != (2, 0) select P(x, 0, z)).ToArray();
        BlockPos kiln = P(2, -1, 0);
        server.SetBlocks([.. grass.Select(p => (p, BlockIds.TallGrass)), (kiln, BlockIds.PitKilnLit)]);
        await Until(() => At(grass[^1]) == BlockIds.TallGrass && At(kiln) == BlockIds.PitKilnLit, 5, "Wiese, Hütte und Brenngrube");
        server.ClearInventoryForTest("Probe");
        LookFrom(s, new Vec3d(feet.X + 2.5, feet.Y, feet.Z + 5.6), new Vec3d(feet.X + 5.4, feet.Y + 0.6, feet.Z - 2));
        await Seconds(1.5);
        Shot("brand_01_vorher");

        for (int i = 0; i < 8 && server.BlazeCountForTest == 0; i++) server.FlyEmbersForTest(kiln);
        await Until(() => grass.Any(p => Blazes.Is(At(p))), 3, "ein Funke steckt das Gras an");
        await Seconds(1.2);
        Shot("brand_02_funke");
        for (int i = 0; i < 12 && server.BlazeCountForTest < 9; i++)
        {
            if (server.BlazeCountForTest < 4) foreach (var p in grass.Where(p => At(p) == BlockIds.TallGrass).Take(3)) server.KindleForTest(p); // ein Grasbrand stirbt manchmal gleich
            await Seconds(0.6);
        }
        Shot("brand_03_gras");

        // ---------------- Die Hütte brennt ----------------
        foreach (var p in new[] { P(5, 0, -4), P(6, 1, -4), P(8, 0, -4), P(9, 1, -4), P(8, 2, -4), P(6, 3, -5), P(8, 3, -4) }) server.KindleForTest(p);
        await Seconds(1.5);
        LookFrom(s, new Vec3d(feet.X + 4.2, feet.Y, feet.Z + 1.4), new Vec3d(feet.X + 7, feet.Y + 1.3, feet.Z - 4));
        await Seconds(1.5);
        if (server.BlazeCountForTest < 5) Fail("die Hütte brennt nicht");
        Shot("brand_04_huette");

        server.SetBlocks([.. new[] { P(5, 1, -4), P(6, 0, -4), P(6, 2, -4), P(8, 1, -4), P(9, 0, -4) }.Select(p => (p.Offset(0, 0, 1), Blazes.Beside(5)))]);
        LookFrom(s, new Vec3d(feet.X + 5.2, feet.Y, feet.Z - 0.4), new Vec3d(feet.X + 7.2, feet.Y + 1.3, feet.Z - 4));
        await Seconds(1.5);
        Shot("brand_04_wand");

        // ---------------- Löschen, wie es ein Spieler tut: Eimer Wasser in die Hand, Rechtsklick ----------------
        await HandTo(s, 0, new ItemStack(ItemIds.BucketWater, 1));
        var wall = P(6, 1, -4);
        server.KindleForTest(wall);
        LookFrom(s, new Vec3d(feet.X + 6.5, feet.Y, feet.Z - 0.6), new Vec3d(feet.X + 6.5, feet.Y + 1.5, feet.Z - 3.6));
        await Seconds(0.6);
        int before = server.BlazeCountForTest;
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.Inventory[0].Id == ItemIds.Bucket, 3, "der Eimer ist leer");
        Note($"Flammen vor dem Eimer: {before}, danach: {server.BlazeCountForTest}");
        await Seconds(0.8);
        Shot("brand_05_geloescht");
        LookFrom(s, new Vec3d(feet.X + 2.5, feet.Y, feet.Z + 5.6), new Vec3d(feet.X + 6, feet.Y + 1, feet.Z - 3));
        await Seconds(25);
        Shot("brand_06_spaeter");

        // ---------------- Alle Flammen einzeln: am Boden, dann an vier Seiten, oben und unten ----------------
        s.Client.SendChat("/feuer aus");
        await Until(() => server.BlazeCountForTest == 0, 3, "aus löscht alles");
        await Seconds(0.5);
        var still = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int x = -4; x <= 12; x++)
        for (int z = -9; z <= 6; z++)
        for (int up = 0; up <= 7; up++) still.Add((P(x, up, z), BlockIds.Air));
        still.Add((kiln, Soil.Dirt(Soil.DefaultTier)));
        for (int i = 0; i < Blazes.States; i++)
        {
            var at = P(i * 2 - 2, 1, -3);
            still.Add((at.Offset(0, -1, 0), BlockIds.Stone));
            if (Blazes.FuelOf(at, (ushort)(BlockIds.Blaze + i)) is { } fuel) still.Add((fuel, BlockIds.Log));
            still.Add((at, (ushort)(BlockIds.Blaze + i)));
        }
        server.SetBlocks([.. still]);
        await Until(() => At(P(10, 1, -3)) == BlockIds.Blaze + 6, 4, "sieben Flammen");
        LookFrom(s, new Vec3d(feet.X + 4.5, feet.Y + 0.4, feet.Z + 3), new Vec3d(feet.X + 4.5, feet.Y + 1.4, feet.Z - 3));
        await Seconds(1.2);
        Shot("brand_07_flammen");

        // ---------------- Dieselben Flammen an Feuerstelle, Brenngrube, Fackel und Öllampe, bei Tag und bei Nacht ----------------
        server.SetBlocks([.. still.Where(b => b.Item1.Y >= feet.Y).Select(b => (b.Item1, BlockIds.Air)), (P(2, -1, 1), BlockIds.PitKilnLit), (P(4, 0, 0), BlockIds.CampfireLit),
            (P(6, 0, 0), BlockIds.CampfireEmbers), (P(7, 0, 1), BlockIds.Torch), (P(1, 0, 1), BlockIds.OilLamp), (P(8, 0, -1), BlockIds.Log), (P(8, 1, -1), Blazes.Beside(3))]);
        await Until(() => At(P(8, 1, -1)) == Blazes.Beside(3), 4, "die anderen Feuer");
        LookFrom(s, new Vec3d(feet.X + 4.5, feet.Y, feet.Z + 4), new Vec3d(feet.X + 4.6, feet.Y + 0.5, feet.Z));
        await Seconds(3);
        Shot("brand_09_feuer_tag");
        LookFrom(s, new Vec3d(feet.X + 4.5, feet.Y, feet.Z + 2.4), new Vec3d(feet.X + 4.5, feet.Y + 0.6, feet.Z + 0.5));
        await Seconds(0.8);
        Shot("brand_10_feuer_nah");
        s.Client.SendChat("/zeit nacht");
        LookFrom(s, new Vec3d(feet.X + 4.5, feet.Y, feet.Z + 4), new Vec3d(feet.X + 4.6, feet.Y + 0.5, feet.Z));
        await Seconds(3);
        Shot("brand_11_feuer_nacht");
        s.Client.SendChat("/zeit mittag");
        server.SetBlocks((P(2, -1, 1), Soil.Dirt(Soil.DefaultTier)), (P(4, 0, 0), BlockIds.Air), (P(6, 0, 0), BlockIds.Air), (P(7, 0, 1), BlockIds.Air), (P(1, 0, 1), BlockIds.Air),
            (P(8, 0, -1), BlockIds.Air), (P(8, 1, -1), BlockIds.Air));
        s.OpenLexicon("guide:brenngrube");
        await Seconds(0.9);
        for (int page = 1; page <= 6 && s.LexiconScreen.ScrollForProbe(620); page++)
        {
            await Seconds(0.3);
            Shot($"brand_08_lexikon_{page}");
        }
        s.CloseLexicon();
        MouseCapture.Capture();
        s.Client.SendChat("/feuer an");
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. still.Where(b => b.Item1.Y >= feet.Y).Select(b => (b.Item1, BlockIds.Air))]);
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X + 0.5, feet.Y + 1.6, feet.Z - 5));
        await Seconds(0.3);
    }
}
