using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Formen der übrigen Gegenstände (<c>Models.Forms*.cs</c>): je Gruppe ein Probeschritt (<c>FormsFood</c>, <c>FormsVessel</c>, <c>FormsMaterial</c>,
/// <c>FormsArmor</c>, <c>FormsPlant</c>), der alle Gegenstände der Gruppe, die eine Form haben (<c>Models.&lt;Gruppe&gt;FormIds</c>), zu je vierzehn in zwei Reihen
/// vor die Kamera auf den Boden legt und fotografiert (<c>formen_&lt;gruppe&gt;_1</c>, <c>_2</c> …); keiner darf noch ein ausgestanztes Bild sein, nichts darf im Boden stecken
/// oder schweben. Danach wird alles wieder eingesammelt.
/// </summary>
public partial class Probe
{
    private Task FormsFood(GameSession s) => FormsGround(s, "formen_nahrung", Models.FoodFormIds);
    private Task FormsVessel(GameSession s) => FormsGround(s, "formen_gefaesse", Models.VesselFormIds);
    private Task FormsMaterial(GameSession s) => FormsGround(s, "formen_stoffe", Models.MaterialFormIds);
    private Task FormsArmor(GameSession s) => FormsGround(s, "formen_ruestung", Models.ArmorFormIds);
    private Task FormsPlant(GameSession s) => FormsGround(s, "formen_pflanzen", Models.PlantFormIds);

    private async Task FormsGround(GameSession s, string prefix, IReadOnlyList<ushort> all)
    {
        var server = s.Server!;
        var client = s.Client;
        var ids = all.Where(ItemRegistry.Exists).Distinct().ToList();
        if (ids.Count == 0)
        {
            Note($"{prefix}: keine Formen angemeldet, nichts zu fotografieren");
            return;
        }
        foreach (var id in ids)
            if (Models.IsExtruded(id)) Fail($"{prefix}: {ItemRegistry.Get(id).Name} ist angemeldet, hat aber keine Form");

        // heller Tag, nichts in den Händen, Blick auf den Boden vor dem Spieler
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        client.SendChat("/heilen");
        client.SendChat("/wetter klar");
        client.SendChat("/zeit 12");
        await Seconds(0.3);
        // in der Hand, ohne Anwendung: bis zu sechzehn Gegenstände, gleichmäßig aus der Gruppe gewählt (das Inventar meldet erst, dann wird das Fach gewählt, sonst
        // überschreibt das gemerkte Fach des Servers die Wahl)
        s.Player.Body.Pitch = -0.2;
        int handCount = Math.Min(16, ids.Count);
        for (int k = 0; k < handCount; k++)
        {
            ushort id = ids[k * ids.Count / handCount];
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => client.Inventory[0].Id == id, 3, $"{ItemRegistry.Get(id).Name} im Fach");
            client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == id, 3, $"{ItemRegistry.Get(id).Name} in der Hand");
            await Seconds(0.7);
            Shot($"{prefix}_hand_{k + 1}");
        }
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);

        var homeAt = s.Player.Body.Position;
        double homeYaw = s.Player.Body.Yaw;
        var feet = homeAt.ToBlockPos();
        const int perShot = 14;
        int shots = (ids.Count + perShot - 1) / perShot;
        for (int shot = 0; shot < shots; shot++)
        {
            var batch = ids.Skip(shot * perShot).Take(perShot).ToList();
            // das Inventar leeren, sonst ist es nach zwei, drei Gruppen voll, der Rest bleibt am Boden liegen und stört die nächsten Bilder
            server.ClearInventoryForTest("Probe");
            await Seconds(0.2);
            var clear = new List<(BlockPos, ushort)>();
            for (int a = -6; a <= 1; a++)
            for (int sd = -4; sd <= 4; sd++)
            {
                clear.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
                for (int up = 0; up <= 3; up++) clear.Add((feet.Offset(a, up, sd), BlockIds.Air));
            }
            server.SetBlocks([.. clear]);
            await Seconds(0.3);
            var spots = new List<(ushort Id, Vec3d At)>();
            for (int i = 0; i < batch.Count; i++)
            {
                int row = i < 7 ? 0 : 1, col = row == 0 ? i : i - 7;
                // zwei Reihen hintereinander, die hintere um eine halbe Teilung versetzt; so überdeckt keiner den anderen
                var at = new Vec3d(feet.X - 2.2 - row * 0.8, feet.Y + 0.2, feet.Z + 0.5 - 1.8 + col * 0.6 + row * 0.3);
                spots.Add((batch[i], at));
                server.DropItemForTest(at, new ItemStack(batch[i], 1));
            }
            await Until(() => batch.All(id => client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == id)), 3, $"{prefix}: Gegenstände liegen am Boden");
            s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
            s.Player.Body.Pitch = -0.6;
            await Seconds(1.4);
            Shot($"{prefix}_{shot + 1}");
            Note($"{prefix} {shot + 1}: {string.Join(", ", batch.Select(id => ItemRegistry.Get(id).Name))}");

            // einsammeln, damit nichts später im Weg liegt oder ins Inventar der nächsten Schritte gerät
            foreach (var (_, at) in spots)
            {
                s.Player.Body.Position = new Vec3d(at.X, feet.Y, at.Z);
                await Seconds(0.15);
            }
            for (double waited = 0; waited < 3 && batch.Any(id => client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == id)); waited += 0.2) await Seconds(0.2);
            var left = batch.Where(id => client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == id)).ToList();
            if (left.Count > 0) Note($"{prefix} {shot + 1}: nicht eingesammelt: {string.Join(", ", left.Select(id => ItemRegistry.Get(id).Name))}");
            s.Player.Body.Position = homeAt;
        }
        s.Player.Body.Yaw = homeYaw;
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Pitch = 0;
        await Seconds(0.4);
        Note($"{prefix}: {ids.Count} Gegenstände als Formen am Boden fotografiert");
    }
}
