using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Löst Klänge des Handelns wirklich aus (Schlag, Schild, Fackel, Topf, Rüstung, Aufheben, Ton, Steinschlagen, Tod) und nimmt dabei den Ausgang auf:
/// Kam er, wie laut, und von der richtigen Seite?
/// </summary>
public partial class Probe
{
    /// <summary>
    /// Eine Tat und ihr Klang. <paramref name="from"/> ist, wo er herkommen muss (auf zwei Blöcke genau); null: ohne Ort, neben dem eigenen Ohr.
    /// </summary>
    private async Task Deed(GameSession s, string what, Sound sound, Vec3d? from, Func<Task> act, double seconds = 1.8)
    {
        int before = Heard(s, sound);
        var record = Record(seconds);
        await act();
        var (x, rate) = await record;
        int times = Heard(s, sound) - before;
        double left = 0, right = 0;
        for (int i = 0; i + 1 < x.Length; i += 2) (left, right) = (left + (double)x[i] * x[i], right + (double)x[i + 1] * x[i + 1]);
        double lufs = Loudness.Of(x, rate, 2), tilt = 10 * Math.Log10(Math.Max(right, 1e-9) / Math.Max(left, 1e-9));
        string place = "ohne Ort";
        bool placed = true;
        if (Sounds.Info(sound).Loop) place = "Dauerklang";
        else if (s.Audio.PlayedAt.GetValueOrDefault(sound) is { } at)
        {
            var way = at - s.Hearing.Ear;
            double yaw = s.Player.Body.Yaw, side = (way.X * Math.Cos(yaw) - way.Z * Math.Sin(yaw)) / Math.Max(way.Length, 0.01); // 1: genau rechts
            place = $"{way.Length:0.0} Blöcke, {(side > 0.4 ? "rechts" : side < -0.4 ? "links" : "mittig")}";
            placed = from is { } want && (at - want).Length < 2 && (Math.Abs(side) < 0.4 || way.Length < 1.2 || Math.Sign(tilt) == Math.Sign(side));
        }
        else placed = from is null;
        Note($"{what,-26} {sound,-12} {times}-mal, {lufs:0.0} LUFS (Tabelle {Sounds.Level(sound):0}), {place}, rechts gegen links {tilt:+0.0;-0.0} dB");
        if (times == 0) Fail($"{what}: {sound} kam nicht");
        else if (lufs < -55) Fail($"{what}: nichts zu hören ({lufs:0.0} LUFS)");
        else if (!placed) Fail($"{what}: {sound} kommt von der falschen Stelle");
        await Seconds(0.3);
    }

    private async Task SoundDeeds(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        var floor = new List<(BlockPos, ushort)>();
        for (int a = -12; a <= 6; a++)
        for (int b = -6; b <= 6; b++) floor.Add((feet.Offset(a, -1, b), BlockIds.Granite));
        server.SetBlocks([.. floor]);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        BlockPos rightOf = feet.Offset(0, 0, -2), leftOf = feet.Offset(0, 0, 2), ahead = feet.Offset(-2, 0, 0); // Blick nach −X
        void Stand(double pitch = -0.3)
        {
            s.Player.Teleport(stand);
            s.Player.Body.Yaw = Math.PI / 2;
            s.Player.Body.Pitch = pitch;
        }
        async Task Click(double seconds = 0.08)
        {
            LeftButton(true);
            await Seconds(seconds);
            LeftButton(false);
        }
        async Task Block(BlockPos at, ushort id)
        {
            server.SetBlocks((at, id));
            await Until(() => s.Client.World.GetBlock(at) == id, 4, BlockRegistry.Get(id).Name + " steht");
            await Seconds(0.3);
        }
        // Wetter, Tiere und Wasser schweigen; das Ohr und die Dauerklänge am Ort bleiben
        var quiet = s.Listening.Where(n => n is not (Audio.Hearing or Audio.Ambient)).ToArray();
        foreach (var node in quiet) node.ProcessMode = ProcessModeEnum.Disabled;
        foreach (var bed in Enum.GetValues<Sound>().Where(b => s.Audio.BedLevel(b) > 0)) s.Audio.SetBed(bed, 0);
        try
        {
            Stand();
            FullVolume();
            await Seconds(3);
            var (still, rate) = await Record(1);
            Note($"Stille vor den Taten: {Loudness.Of(still, rate, 2):0.0} LUFS");

            // Schlag und Treffer
            ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword), hammer = Metals.Tool(Metal.Iron, MetalTool.Hammer);
            Stand(0.9);
            s.Client.SelectSlot(8);
            await Seconds(0.4);
            await Deed(s, "Faust in die Luft", Sound.Swing, null, () => Click());
            await HandTo(s, 0, new ItemStack(sword, 1));
            await Deed(s, "Schwert in die Luft", Sound.Swing, null, () => Click());
            foreach (var (item, sound, what) in new[] { (sword, Sound.HitBlade, "Schwert trifft Schaf"), (hammer, Sound.HitBlunt, "Hammer trifft Schaf"), ((ushort)0, Sound.Hit, "Faust trifft Schaf") })
            {
                if (item != 0) await HandTo(s, 0, new ItemStack(item, 1));
                else s.Client.SelectSlot(8);
                int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, ahead.Center);
                await Seconds(0.8);
                Stand(-0.45);
                await Deed(s, what, sound, ahead.Center, async () =>
                {
                    int had = Heard(s, sound);
                    for (int k = 0; k < 6 && Heard(s, sound) == had; k++)
                    {
                        server.MoveAnimalForTest(sheep, stand + new Vec3d(-1.7, 0, 0));
                        await Seconds(0.15);
                        await Click();
                        await Seconds(0.6);
                    }
                }, 2.2);
                server.RemoveCreaturesNearForTest(stand, 30);
            }

            // Schild
            await HandTo(s, 0, new ItemStack(sword, 1));
            server.LuckForTest = 0; // sonst entgeht dem erhobenen Schild jeder zehnte Angriff
            foreach (var (metal, sound, what) in new (Metal?, Sound, string)[] { (null, Sound.ShieldWood, "Holzschild fängt ab"), (Metal.Bronze, Sound.ShieldMetal, "Bronzeschild fängt ab") })
            {
                ushort shield = Shields.Of(metal, ShieldSize.Round);
                server.SetOffHandForTest("Probe", new ItemStack(shield, 1));
                await Until(() => s.Client.OffHand.Id == shield, 4, "Schild in der Nebenhand");
                Stand();
                s.Player.ProbeInput = new MoveInput(0, 0, false, false, true);
                await Seconds(0.6);
                await Deed(s, what, sound, stand + new Vec3d(0, 1, 0), async () =>
                {
                    server.AttackPlayerForTest("Probe", 0.2f, stand + new Vec3d(-3, 0, 0));
                    await Seconds(0.5);
                });
                s.Player.ProbeInput = null;
            }
            server.LuckForTest = null;
            server.SetOffHandForTest("Probe", ItemStack.Empty);

            // Fackel in der Hand
            server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Stick, 1));
            await HandTo(s, 0, new ItemStack(ItemIds.Stick, 1));
            server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.Torch, 1));
            await Until(() => s.Client.Inventory[1].Id == BlockIds.Torch, 4, "Fackel im Gepäck");
            await Deed(s, "Fackel gezogen", Sound.TorchTake, null, () => { s.Client.SelectSlot(1); return Task.CompletedTask; }, 1.2);
            await Seconds(2);
            var (burning, _) = await Record(4);
            Note($"Fackel in der Hand: {Loudness.Lasting(burning, rate, 2):0.0} LUFS (Tabelle {Sounds.Level(Sound.LoopTorch):0}), Pegel {s.Audio.BedLevel(Sound.LoopTorch):0.00}");
            if (s.Audio.BedLevel(Sound.LoopTorch) < 0.9f) Fail("die Fackel in der Hand brennt lautlos");
            await Deed(s, "Fackel weggesteckt", Sound.TorchAway, null, () => { s.Client.SelectSlot(0); return Task.CompletedTask; }, 1.2);
            await Seconds(2);
            if (s.Audio.BedLevel(Sound.LoopTorch) > 0) Fail("die weggesteckte Fackel brennt weiter");

            // Topf auf dem Feuer
            await Block(rightOf, BlockIds.Campfire);
            server.PutInContainerForTest(rightOf, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
            server.PutInContainerForTest(rightOf, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 20));
            server.LightForTest(rightOf);
            await Until(() => s.Client.World.GetBlock(rightOf) == BlockIds.CampfireLit, 4, "Feuer brennt");
            await Seconds(3);
            if (s.Audio.Looping.Contains(Sound.LoopPot)) Fail("ein leerer Topf blubbert");
            server.PutInContainerForTest(rightOf, Casting.ContentFirst, new ItemStack(ItemIds.Hide, 2));
            server.PutInContainerForTest(rightOf, Casting.ContentFirst + 1, Barrels.Bucket(BlockIds.Water, 5));
            server.SetFireTemperatureForTest(rightOf, 300);
            Stand();
            await Deed(s, "Topf kocht", Sound.LoopPot, null, () => Seconds(3), 6);
            await Block(rightOf, BlockIds.Air);

            // Aufheben, Ton, Steinschlagen
            foreach (var (block, take, what) in new[] { (BlockIds.LooseStones, Sound.StoneTake, "Stein aufgehoben"), (BlockIds.LooseSticks, Sound.StickTake, "Stock aufgehoben") })
            {
                await Block(leftOf, block);
                Stand();
                await Deed(s, what, take, leftOf.Center, () => { s.Client.RequestBreak(leftOf); return Task.CompletedTask; }, 1.2);
            }
            await HandTo(s, 0, new ItemStack(BlockIds.Vessel, 1));
            await Deed(s, "Gefäß gesetzt", Sound.PlaceClay, rightOf.Center, () => { s.Client.RequestPlace(rightOf); return Task.CompletedTask; }, 1.2);
            await Deed(s, "Gefäß zerbrochen", Sound.BreakClay, rightOf.Center, () => { s.Client.RequestBreak(rightOf); return Task.CompletedTask; }, 1.4);
            await HandTo(s, 0, new ItemStack(ItemIds.Flint, 2));
            await Deed(s, "Feuerstein hingelegt", Sound.KnapPlace, ahead.Center, () => { s.Client.UseBlock(ahead.Offset(0, -1, 0)); return Task.CompletedTask; }, 1.2);
            await Until(() => s.WorkScreen.IsOpen, 3, "Vorlagen offen");
            s.WorkScreen.Choose(Workpieces.Making(ItemRegistry.Head(FlintHead.Axe)).Single().Id);
            await Until(() => !s.WorkScreen.IsOpen, 3, "Vorlage gewählt");
            s.Player.KnapAuto = true;
            LookFrom(s, stand, ahead.Center + new Vec3d(0, -0.4, 0));
            await Seconds(0.3);
            int done = Heard(s, Sound.KnapDone);
            LeftButton(true);
            try { await Until(() => !s.Client.Workpieces.ContainsKey(ahead), 40, "Beilkopf fertig"); }
            finally { LeftButton(false); }
            await Seconds(0.3);
            Note($"Beilkopf fertig: KnapDone {Heard(s, Sound.KnapDone) - done}-mal");
            if (Heard(s, Sound.KnapDone) != done + 1) Fail("das fertige Stück klingt nicht");
            s.Player.KnapAuto = false;

            // Rüstung: zwölf Schritte in Leder, Ketten, Platten
            s.Client.SelectSlot(8);
            foreach (var (form, stuff, sound) in new[] { (ArmorForm.Leather, ArmorStuff.Leather, Sound.ArmorLeather), (ArmorForm.Chain, ArmorStuff.Iron, Sound.ArmorMail), (ArmorForm.Plate, ArmorStuff.Iron, Sound.ArmorPlate) })
            {
                foreach (var zone in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
                    server.SetArmorBuildForTest("Probe", zone, [.. ArmorParts.SpotsOf(zone).Where(p => ArmorParts.Exists(p, form, stuff)).Select(p => new ItemStack(ArmorParts.Id(p, form, stuff), 1))]);
                Stand();
                await Seconds(1.2);
                int steps = Heard(s, Sound.StepStone), clinks = Heard(s, sound);
                s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
                await Deed(s, "Gehen in " + ArmorParts.FormName(form), sound, null, () => Seconds(2.2), 2.2);
                s.Player.ProbeInput = null;
                if (Heard(s, Sound.StepStone) - steps != Heard(s, sound) - clinks) Fail($"{sound}: {Heard(s, sound) - clinks}-mal bei {Heard(s, Sound.StepStone) - steps} Schritten");
            }
            foreach (var zone in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs }) server.SetArmorForTest("Probe", (int)zone, 0);

            // Verletzt und tot: Am Ende schreit er nur einmal
            Stand();
            await Seconds(1);
            await Deed(s, "Verletzt", Sound.PlayerHurt, null, async () => { server.HurtPlayerForTest("Probe", 0.5f); await Seconds(0.4); });
            int cries = Heard(s, Sound.PlayerHurt);
            await Deed(s, "Gestorben", Sound.PlayerDeath, stand + new Vec3d(0, 1, 0), async () => { server.HurtPlayerForTest("Probe", 1000); await Seconds(0.6); });
            if (Heard(s, Sound.PlayerHurt) != cries) Fail("im Sterben schreit er doppelt");
            s.Client.Respawn();
            await Until(() => !s.Client.IsDead, 5, "wieder auf den Beinen");

            // Ein Blitz gleich nebenan: erst reißt es hell, dann kracht es
            var weathering = quiet.OfType<Audio.Weathering>().First();
            weathering.ProcessMode = ProcessModeEnum.Inherit;
            await Seconds(1);
            int hisses = Heard(s, Sound.PanHiss), cracks = Heard(s, Sound.QuenchCrack);
            await Deed(s, "Blitz daneben", Sound.Thunder, null, () => { weathering.Strike(8); return Task.CompletedTask; }, 4);
            if (Heard(s, Sound.PanHiss) != hisses + 1 || Heard(s, Sound.QuenchCrack) != cracks + 1) Fail("der nahe Blitz reißt nicht");
            // Solange er rollt, bleibt ein ferner Blitz stumm; ein zweiter Einschlag löst ihn ab
            int claps = Heard(s, Sound.Thunder), rolls = Heard(s, Sound.ThunderFar);
            weathering.Strike(140);
            await Seconds(1.2);
            if (Heard(s, Sound.Thunder) != claps || Heard(s, Sound.ThunderFar) != rolls) Fail("zwei Donner zugleich");
            weathering.Strike(8);
            await Seconds(1);
            int running = s.Audio.OwnRunning(Sound.Thunder) + s.Audio.OwnRunning(Sound.ThunderFar);
            Note($"Zweiter Einschlag: {Heard(s, Sound.Thunder) - claps}-mal Knall, {running} Donner im Raum");
            if (Heard(s, Sound.Thunder) != claps + 1 || running != 1) Fail("der nahe Einschlag löst den laufenden Donner nicht ab");
            await Seconds(19); // ausrollen lassen
        }
        finally
        {
            LeftButton(false);
            s.Player.ProbeInput = null;
            foreach (var node in quiet) node.ProcessMode = ProcessModeEnum.Inherit;
            server.ClearInventoryForTest("Probe");
            Home(s, stand);
        }
        await Seconds(3);
    }
}
