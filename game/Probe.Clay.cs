using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 8, Teil 5 im Probelauf: blauer und roter Ton nebeneinander, roten Ton abbauen und formen, die neuen Funde
/// (Quarz, Goldnugget, kristallisiertes Erz) in der Schnellleiste, dann Rüstung auf drei Plätzen und Kleidung darunter.
/// </summary>
public partial class Probe
{
    private async Task ClayArmorAndPan(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        server.ClearInventoryForTest("Probe");
        await Until(() => Enumerable.Range(0, Inventory.HotbarSize).All(i => s.Client.Inventory[i].IsEmpty), 3, "Schnellleiste leer");

        // Bühne: Granitboden, davor ein Block blauer und ein Block roter Ton
        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = 1; a <= 4; a++)
        for (int sd = -2; sd <= 2; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        BlockPos blue = At(3, 1), red = At(3, -1), work = At(2, 0);
        stage.Add((blue, BlockIds.Clay));
        stage.Add((red, BlockIds.RedClay));
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(red) == BlockIds.RedClay && s.Client.World.GetBlock(blue) == BlockIds.Clay, 3, "Ton steht");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        await AimAt(s, At(3, 0), 8, 8, 8);
        s.Player.Body.Pitch = -0.35;
        await Seconds(0.8);
        Note("Blickziel: " + s.Hud.LookAtText);
        Shot("212_ton_blau_und_rot");

        // Roten Ton abbauen: 4,5 ± 1 Klumpen
        s.Client.RequestBreak(red);
        await Until(() => s.Client.World.GetBlock(red) == BlockIds.Air, 3, "roter Ton abgebaut");
        s.Player.Body.Position = new Vec3d(red.X + 0.5, red.Y, red.Z + 0.5); // die Klumpen fallen zu Boden: hingehen und aufsammeln
        await Until(() => s.Client.Inventory.CountOf(ItemIds.RedClayBall) >= 3, 5, "Klumpen aufgesammelt");
        await Seconds(0.5);
        int balls = s.Client.Inventory.CountOf(ItemIds.RedClayBall);
        Note($"Roter Ton gab {balls} Klumpen");
        if (balls > 6) Fail("zu viele Klumpen");

        // Roten Ton am Boden formen: dieselbe Vorlage wie beim blauen, die erste Schicht
        s.Player.Body.Position = new Vec3d(work.X - 1 + 0.5, work.Y, work.Z + 0.5);
        await AimAt(s, work.Offset(0, -1, 0), 8, 15, 8);
        s.Client.SelectSlot(Slot(ItemIds.RedClayBall));
        await Until(() => s.Client.Inventory.SelectedStack.Id == ItemIds.RedClayBall, 3, "roter Ton in der Hand");
        s.Client.UseBlock(work.Offset(0, -1, 0));
        await Until(() => s.WorkScreen.IsOpen && s.Client.Workpieces.TryGetValue(work, out var w) && w.Kind == WorkKind.RedClay, 3, "roter Ton liegt am Boden, Vorlagen offen");
        var lampForm = Workpieces.Making(ItemIds.RawOilLamp).Single();
        s.WorkScreen.Choose(lampForm.Id);
        await Until(() => s.Client.Workpieces[work].Recipe == lampForm.Id, 3, "Vorlage Öllampe");
        for (int y = 0; y < Workpieces.Size; y++)
        for (int x = 0; x < Workpieces.Size; x++)
            if (lampForm.At(x, y, 0)) s.Client.WorkAction(work, WorkActionKind.Add, x, y, 0, 1);
        await Until(() => s.Client.Workpieces.TryGetValue(work, out var w) && w.CurrentLayer() >= 1, 3, "erste Schicht aus rotem Ton");
        s.WorkScreen.Close();
        await Seconds(0.6);
        Shot("213_roter_ton_geformt");

        // Funde in der Schnellleiste
        await ClearHotbar(s);
        ushort[] finds = [ItemIds.Quartz, ItemIds.GoldNugget, CrystalOres.Of(0, OreGrade.Medium), CrystalOres.Of(1, OreGrade.Rich), CrystalOres.Of(2, OreGrade.Bountiful), ItemIds.ClayBall, ItemIds.RedClayBall];
        for (int i = 0; i < finds.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(finds[i], 1));
        await Until(() => Enumerable.Range(0, finds.Length).All(i => s.Client.Inventory[i].Id == finds[i]), 3, "Funde in der Schnellleiste");
        s.Client.SelectSlot(2);
        await Until(() => s.Client.Inventory.Selected == 2, 3, "Kupferkristall gewählt");
        Note("Funde: " + string.Join(", ", finds.Select(f => ItemRegistry.Get(f).Name)));
        Note($"Kristallisiertes Kupfererz (mittel) im Tiegel: {Casting.Units(new ItemStack(finds[2], 1), out _)} Einheiten");
        s.Player.Body.Pitch = -0.2;
        await Seconds(0.6);
        Shot("214_funde_schnellleiste");

        // Rüstung und Kleidung: drei Bronzeteile, vier Fellteile, alles mit Umschalt+Klick
        server.ClearInventoryForTest("Probe");
        ushort[] wear = [Metals.Armor(Metal.Bronze, ArmorPiece.Helmet), Metals.Armor(Metal.Bronze, ArmorPiece.Chest), Metals.Armor(Metal.Bronze, ArmorPiece.Legs),
            ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots];
        for (int i = 0; i < wear.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(wear[i], 1));
        await Until(() => Enumerable.Range(0, wear.Length).All(i => s.Client.Inventory[i].Id == wear[i]), 3, "Rüstung und Kleidung bekommen");
        s.SetInventoryOpen(true);
        s.SetCharacterOpen(true);
        foreach (var id in wear)
        {
            s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2);
            await Until(() => s.Client.Inventory.CountOf(id) == 0, 3, ItemRegistry.Get(id).Name + " anlegen");
        }
        await Until(() => s.Client.Armor.Count(x => !x.IsEmpty) == 7, 3, "alles angelegt");
        for (int i = 0; i < wear.Length; i++)
            if (s.Client.Armor[ArmorRules.SlotOf(wear[i])].Id != wear[i]) Fail($"{ItemRegistry.Get(wear[i]).Name} im falschen Feld");
        Note($"Schutz {ArmorRules.Protection(s.Client.Armor):P0}, Wärme +{ArmorRules.Warmth(s.Client.Armor)} °C");
        await Seconds(0.5);
        Shot("215_ruestung_und_kleidung");
        s.SetInventoryOpen(false);

        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
