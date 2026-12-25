using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Werkzeug-Varianten: alle zweiten Formen im Inventar und in der Hand, die zwei Spalten der Vorlagenwahl am Amboss, die
/// Breitschaufel beim Graben und das Langschwert, das weiter reicht als das Schwert.
/// </summary>
public partial class Probe
{
    private async Task SecondForms(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var area = new List<(BlockPos, ushort)>();
        for (int a = -6; a <= 3; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            area.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) area.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        var ground = Stage(s, area);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        void Look(float pitch)
        {
            s.Player.Body.Position = stand;
            s.Player.Body.Yaw = MathF.PI / 2; // nach Westen
            s.Player.Body.Pitch = pitch;
        }
        s.Client.SendChat("/zeit 12");
        var room = Room(s);
        var before = room.Select(i => s.Client.Inventory[i]).ToArray();

        // Alle neuen Werkzeuge im Inventar, auf zwei Bildern
        var all = ItemRegistry.All.Where(d => d.Id >= ItemIds.FormTool0 && d.Id <= ItemIds.BreastDrill).Select(d => d.Id).ToArray();
        for (int page = 0; page * room.Length < all.Length; page++)
        {
            var on = all.Skip(page * room.Length).Take(room.Length).ToArray();
            for (int i = 0; i < room.Length; i++)
                server.SetSlotForTest("Probe", room[i], i < on.Length ? new ItemStack(on[i], 1) : ItemStack.Empty);
            await Until(() => s.Client.Inventory[0].Id == on[0] && s.Client.Inventory[room[on.Length - 1]].Id == on[^1], 3, "Werkzeuge im Inventar");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"260_werkzeugformen_{page + 1}");
            s.SetInventoryOpen(false);
        }
        server.ClearInventoryForTest("Probe");

        async Task Hold(ushort id)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, $"{ItemRegistry.Get(id).Name} im Fach");
            s.Client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == id, 3, $"{ItemRegistry.Get(id).Name} in der Hand");
            await Seconds(0.5);
        }

        Look(-0.15f);
        await Seconds(0.5);
        ushort[] inHand =
        [
            .. ToolForms.MetalForms.Select(f => ToolForms.Of(Metal.Iron, f)),
            ToolForms.HeavyTongs(Metal.Copper), ToolForms.HeavyChisel(Metal.Copper), ItemIds.SteelTongs, ItemIds.WoodClub, ItemIds.StoneClub,
            ItemIds.WoodMallet, ItemIds.StoneMallet, ItemIds.FlintSickle, ItemIds.BoneSickle, ItemIds.BoneTongs, ItemIds.CrankSaw, ItemIds.BreastDrill,
        ];
        foreach (var id in inHand)
        {
            await Hold(id);
            Shot($"261_hand_{ItemRegistry.Get(id).Key}");
        }

        // Kurbelsäge und Vorschlaghammer im Schlag
        foreach (var id in new[] { ItemIds.CrankSaw, ToolForms.Of(Metal.Iron, ToolForm.Sledge) })
        {
            await Hold(id);
            var (back, hit) = Motion.Beats(Motion.StyleFor(ItemRegistry.Tool(id)));
            foreach (var (at, what) in new[] { (back, "ausholen"), (hit, "treffer") })
            {
                s.Player.SwingAtForTest = at;
                await Seconds(0.15);
                Shot($"262_schlag_{ItemRegistry.Get(id).Key}_{what}");
            }
            s.Player.SwingAtForTest = null;
        }

        // Breitschaufel: ein Spatenstich nimmt drei Blöcke quer
        var soil = feet.Offset(-2, 0, 0);
        server.SetBlocks([(soil.Offset(0, 0, -1), BlockIds.Dirt), (soil, BlockIds.Dirt), (soil.Offset(0, 0, 1), BlockIds.Dirt)]);
        await Until(() => s.Client.World.GetBlock(soil.Offset(0, 0, 1)) == BlockIds.Dirt, 3, "drei Erdblöcke");
        await Hold(ToolForms.Of(Metal.Iron, ToolForm.BroadShovel));
        Look(-0.55f);
        await Seconds(0.5);
        Shot("263_breitschaufel_vorher");
        s.Client.RequestBreak(soil);
        await Until(() => Enumerable.Range(-1, 3).All(d => s.Client.World.GetBlock(soil.Offset(0, 0, d)) == BlockIds.Air), 3, "drei Blöcke gegraben");
        await Seconds(0.4);
        Shot("264_breitschaufel_nachher");

        // Vorlagenwahl am Amboss: zwei Spalten
        var anvil = feet.Offset(-2, 0, 0);
        ushort cu = Metals.Ingot(Metal.Copper);
        server.SetBlocks([(anvil, BlockIds.CopperAnvil)]);
        await Until(() => s.Client.World.GetBlock(anvil) == BlockIds.CopperAnvil, 3, "Amboss steht");
        await Hold(cu);
        Look(-0.5f);
        await Seconds(0.3);
        s.Client.UseBlock(anvil);
        await Until(() => s.AnvilPicker.IsOpen && s.Client.Smith is { } v && v.Item.Id == cu, 3, "Vorlagenwahl offen");
        await Seconds(0.6);
        Shot("265_amboss_vorlagen_zwei_spalten");
        s.AnvilPicker.RequestClose();
        await Until(() => !s.AnvilPicker.IsOpen, 3, "Wahl geschlossen");
        server.SetBlocks([(anvil, BlockIds.Air)]);
        await Until(() => s.Client.World.GetBlock(anvil) == BlockIds.Air, 3, "Amboss weg");

        // Langschwert: erreicht ein Tier, an das das Schwert nicht herankommt
        Look(-0.2f);
        int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Male, stand + new Vec3d(-4.0, 0, 0));
        await Until(() => s.Client.Entities.ContainsKey(sheep), 3, "Schaf");
        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword), longsword = ToolForms.Of(Metal.Iron, ToolForm.Longsword);
        async Task<bool> Reaches(ushort id)
        {
            await Hold(id);
            // das Schaf läuft: ein paarmal Abstand und Blick neu einstellen, sonst verfehlt ein Schritt des Schafs gelegentlich alles
            for (int attempt = 0; attempt < 5; attempt++)
            {
                var p = s.Client.Entities[sheep].Position;
                s.Player.Body.Position = new Vec3d(p.X + 4.0, feet.Y, p.Z);
                var d = p + new Vec3d(0, 0.7, 0) - (s.Player.Body.Position + new Vec3d(0, 1.62, 0));
                s.Player.Body.Yaw = Math.Atan2(-d.X, -d.Z);
                s.Player.Body.Pitch = Math.Atan2(d.Y, Math.Sqrt(d.X * d.X + d.Z * d.Z));
                await Seconds(0.1);
                if (s.Player.TargetCreature == sheep) return true;
            }
            return false;
        }
        bool shortOne = await Reaches(sword), longOne = await Reaches(longsword);
        Note($"Schaf auf 4 Blöcke: Schwert trifft {shortOne}, Langschwert {longOne}");
        if (shortOne || !longOne) Fail("das Langschwert reicht nicht weiter als das Schwert");
        Shot("266_langschwert_reichweite");
        server.RemoveCreatureForTest(sheep);

        for (int i = 0; i < room.Length; i++) server.SetSlotForTest("Probe", room[i], before[i]);
        Look(0);
        s.Player.Body.Yaw = 0;
        server.SetBlocks(ground);
        await Seconds(0.5);
    }
}
