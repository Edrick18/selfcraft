using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Probelauf des Pakets „Tiere und Boote“: die neuen Rassen (Schritt „TierRassen“), Geweihe durch das Jahr (Schritt „TierGeweih“), Pflege, Halter und
/// Bettrolle (Schritt „TierPflege“), der Kauf beim Schatzsucher (Schritt „TierKauf“) und die Stellplätze der Boote (Schritt „TierBoote“).
/// </summary>
public partial class Probe
{
    partial void AnimalsSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
    {
        steps.Add(("TierRassen", HerdLooks));
        steps.Add(("TierGeweih", AntlerLooks));
        steps.Add(("TierPflege", CareLooks));
        steps.Add(("TierKauf", MountShopLook));
        steps.Add(("TierBoote", BoatFitLooks));
        PetSteps(steps); // Probe.Pets.cs
        PastureSteps(steps); // Probe.Pasture.cs
    }

    private async Task HerdLooks(GameSession s)
    {
        await BreedLooks(s, "zucht", EntityKind.Goat, hunts: false,
            [("angora", Breeds.Angora, 0.65), ("sirohi", Breeds.Sirohi, 0.8), ("wallis", Breeds.Valais, 0.75), ("nubisch", Breeds.NubianGoat, 0.8), ("tur", Breeds.DagestanTur, 0.85)], ground: [BlockIds.Stone]);
        await BreedLooks(s, "keiler", EntityKind.Pig, hunts: false, [("wild", Breeds.Boar, 0.6), ("alt", Breeds.ElderBoar, 0.85)], ground: []);
    }

    /// <summary>Jeder Hirsch mit Geweih in allen fünf Stufen nebeneinander, dann die Geweihe am Boden, in der Hand, im Gepäck und an der Wand.</summary>
    private async Task AntlerLooks(GameSession s)
    {
        var server = s.Server!;
        var (stand, floor) = await BeastMeadow(s);
        s.Player.Body.Position = stand;
        var shown = new List<int>();
        foreach (var (kind, breed, _, key, _, _) in AntlerGrowth.All)
        {
            double tall = kind == EntityKind.Wapiti ? 1.4 : Creatures.Get(kind).Height * 0.9, wide = Math.Max(1.0, tall * 1.25), away = Math.Max(3.2, wide * 3.1);
            for (byte stage = 0; stage <= AntlerGrowth.Full; stage++)
            {
                var e = new ClientEntity(-60000 - ++_beastDummy, kind, new Vec3d(stand.X - away, floor, stand.Z + (stage - 2) * wide), (float)(-Math.PI / 2 + 0.6), Livestock.Male, 60,
                    BeastLook.Pack(breed, Mood.Calm) | BeastMarks.Pack(BeastMarks.With(stage)));
                s.Client.Entities[e.Id] = e;
                s.Entities.Add(e);
                shown.Add(e.Id);
            }
            Face(s, new Vec3d(stand.X - away, floor + tall, stand.Z));
            await Seconds(0.8);
            Shot($"geweih_{key}");
            foreach (int id in shown)
            {
                s.Client.Entities.Remove(id);
                s.Entities.Forget(id);
            }
            shown.Clear();
        }

        await FormsGround(s, "geweih_dinge", [.. AntlerGrowth.Items]);
        await Icons(s, "geweih_symbole", [.. AntlerGrowth.Items, AnimalIds.BoatSeat, AnimalIds.TiePost]);

        // an der Wand
        var feet = stand.ToBlockPos();
        var wall = new List<(BlockPos, ushort)>();
        for (int z = -9; z <= 9; z++)
        for (int y = 0; y <= 5; y++) wall.Add((feet.Offset(-6, y, z), BlockIds.BrickWall));
        var hooks = new List<BlockPos>();
        for (int i = 0; i < AntlerGrowth.Items.Length; i++)
        {
            var at = feet.Offset(-5, i < 7 ? 1 : 3, -6 + i % 7 * 2);
            hooks.Add(at);
        }
        server.SetBlocks([.. wall]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(-6, 5, 9)) == BlockIds.BrickWall, 8, "die Wand steht");
        // die Richtung suchen, in der die Halterung an dieser Wand hängt
        server.SetBlocks([.. hooks.Select((at, i) => (at, (ushort)(TrophyIds.MountOf(i % TrophyIds.Shapes) + WallSide)))]);
        await Until(() => s.Client.World.GetBlock(hooks[^1]) != BlockIds.Air, 5, "die Halterungen hängen");
        for (int i = 0; i < hooks.Count; i++) server.PutInContainerForTest(hooks[i], 0, new ItemStack(AntlerGrowth.Items[i], 1));
        await Until(() => s.Client.Displays.ContainsKey(hooks[^1]), 5, "Geweihe an der Wand");
        await Seconds(1);
        foreach (var (name, z) in new[] { ("geweih_wand_1", -3.0), ("geweih_wand_2", 3.0) })
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(feet.X + 0.6, feet.Y + 2.6, feet.Z + 0.5 + z)), s.Renderer.ToLocal(new Vec3d(feet.X - 5, feet.Y + 2.4, feet.Z + 0.5 + z))), name, 65, 0.6);
    }

    /// <summary>So steht eine Halterung an einer Wand im Westen.</summary>
    private const int WallSide = 3;

    private async Task Icons(GameSession s, string name, ushort[] ids)
    {
        s.Server!.ClearInventoryForTest("Probe");
        for (int i = 0; i < ids.Length; i++) s.Server.SetSlotForTest("Probe", i, new ItemStack(ids[i], 1));
        await Until(() => s.Client.Inventory[ids.Length - 1].Id == ids[^1], 5, name);
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot(name);
        s.SetInventoryOpen(false);
        s.Server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
    }

    // ---------------- Pflege und Reittier ----------------

    private async Task CareLooks(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 9, 9, 12);
        Vec3d Place(double side, double ahead, double up = 0) => new(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);
        void Stand(double side, double ahead) => s.Player.Body.Position = Place(side, ahead);
        async Task Hand(ItemStack stack)
        {
            server.SetSlotForTest("Probe", 0, stack);
            await Until(() => stack.IsEmpty ? s.Client.Inventory[0].IsEmpty : s.Client.Inventory[0].Id == stack.Id, 4, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.4);
        }
        void Hold(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down, ShiftPressed = down && key == Key.Shift });

        // Streicheln mit echtem Klick
        int goat = server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Female, Place(0, 2.2), 2, 0, Breeds.Angora);
        await Until(() => s.Client.Entities.ContainsKey(goat), 5, "die Ziege");
        await Hand(ItemStack.Empty);
        for (int go = 0; go < 6 && server.CareForTest(goat) is { Petted: false }; go++)
        {
            Stand(0, 0);
            server.MoveAnimalForTest(goat, Place(0, 1.9));
            await Seconds(0.3);
            LookAt(s, server.AnimalPositionForTest(goat)!.Value + new Vec3d(0, 0.5, 0));
            await Seconds(0.2);
            await Click();
            await Seconds(0.5);
            Shot("pflege_1_streicheln");
        }
        if (server.CareForTest(goat) is not { Petted: true }) Fail("die Ziege ließ sich nicht streicheln"); else Note("Streicheln: gelungen");

        // Verbinden: gehaltener Rechtsklick
        server.SetBeastHealthForTest(goat, 3);
        ushort bandage = ItemRegistry.All.First(d => Healing.Of(d.Id) is not null).Id;
        await Hand(new ItemStack(bandage, 3));
        bool healed = false;
        for (int go = 0; go < 4 && !healed; go++)
        {
            Stand(0, 0);
            server.MoveAnimalForTest(goat, Place(0, 1.9));
            await Seconds(0.3);
            LookAt(s, server.AnimalPositionForTest(goat)!.Value + new Vec3d(0, 0.5, 0));
            RightMouse(true);
            await Seconds(1.2);
            if (go == 0) Shot("pflege_2_verbinden");
            for (double t = 0; t < 8 && !healed; t += 0.2)
            {
                LookAt(s, server.AnimalPositionForTest(goat)!.Value + new Vec3d(0, 0.5, 0));
                await Seconds(0.2);
                healed = s.Client.Inventory[0].Count < 3;
            }
            RightMouse(false);
        }
        if (!healed) Fail("der Verband wurde nicht verbraucht"); else Note($"Verbinden mit {ItemRegistry.Get(bandage).Name}: gelungen");
        server.RemoveCreaturesNearForTest(feet.Center, 40);

        // Reittier mit Haltern, Topf und Bettrolle; angelegt mit echten Klicks
        int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Male, Place(0, 3), 1);
        await Until(() => s.Client.Entities.ContainsKey(deer), 5, "das Wapiti");
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Bags | Tack.Tamed);
        await Seconds(0.5);
        ushort sword = ItemRegistry.All.Last(d => d.Tool is { Kind: ToolKind.Sword } && Holders.Takes(d.Id)).Id, axe = ItemRegistry.All.Last(d => d.Tool is { Kind: ToolKind.Axe } && Holders.Takes(d.Id)).Id;
        ushort pot = BlockRegistry.All.Select(b => b.Id).Concat(ItemRegistry.All.Select(d => d.Id)).First(Holders.IsPot);
        ushort[] rolls = [.. ItemRegistry.All.Select(d => d.Id).Concat(BlockRegistry.All.Select(b => b.Id)).Where(Holders.IsBedroll).Distinct()];
        async Task PutOn(ushort item, bool sneak, Func<bool> done, string what)
        {
            await Hand(new ItemStack(item, 1));
            for (int go = 0; go < 5 && !done(); go++)
            {
                server.MoveAnimalForTest(deer, Place(0, 2.6));
                Stand(0, 0);
                await Seconds(0.3);
                LookAt(s, server.AnimalPositionForTest(deer)!.Value + new Vec3d(0, 1.1, 0));
                if (sneak) Hold(Key.Shift, true);
                await Seconds(0.2);
                await Click();
                if (sneak) Hold(Key.Shift, false);
                await Seconds(0.5);
            }
            if (!done()) Fail($"{what} ließ sich nicht anlegen");
        }
        (ItemStack Right, ItemStack Left, ushort Bedroll) Gear() => s.Client.MountGear.GetValueOrDefault(deer);
        await PutOn(sword, true, () => Gear().Right.Id == sword || Gear().Left.Id == sword, "das Schwert");
        await PutOn(pot, true, () => Gear().Right.Id == pot || Gear().Left.Id == pot, "der Topf");
        await PutOn(rolls[0], false, () => Gear().Bedroll == rolls[0], "die Bettrolle");
        await Hand(ItemStack.Empty);
        async Task Around(string name)
        {
            foreach (var (view, x, y, z) in new[] { ("rechts", 2.6, 1.7, 0.6), ("links", -2.6, 1.7, 0.6), ("hinten", 1.5, 2.3, 2.7), ("vorn", 1.4, 1.8, -2.5) })
                await Closeup(s, () =>
                {
                    var e = s.Client.Entities[deer];
                    var off = Boats.ToWorld(default, e.Yaw, new Vec3d(x, y, z));
                    return (s.Renderer.ToLocal(e.Position + off), s.Renderer.ToLocal(e.Position + new Vec3d(0, 1.15, 0)));
                }, $"{name}_{view}", 55, 0.6);
        }
        Stand(6, 8);
        await Seconds(0.4);
        await Around("reitzeug_1");
        server.SetMountGearForTest(deer, new ItemStack(axe, 1), new ItemStack(ItemRegistry.All.Last(d => d.Tool is { Kind: ToolKind.Spear } && Holders.Takes(d.Id)).Id, 1), rolls[^1]);
        await Seconds(0.6);
        await Around("reitzeug_2");

        // zusammengebrochen und gerettet
        server.SetBeastHealthForTest(deer, 0, deadly: true);
        await Until(() => server.CareForTest(deer) is { Down: true }, 4, "es liegt");
        await Seconds(2.5);
        await Around("sturz");
        Stand(0, 0);
        server.MoveAnimalForTest(deer, Place(0, 2.6));
        await Seconds(0.3);
        LookAt(s, server.AnimalPositionForTest(deer)!.Value + new Vec3d(0, 0.5, 0));
        await Seconds(0.6);
        Shot("sturz_spieler");
        server.SetBeastHealthForTest(deer, 20);
        await Until(() => server.CareForTest(deer) is { Down: false }, 10, "es steht wieder");
        await Seconds(1.5);
        Shot("sturz_gerettet");
        server.RemoveCreaturesNearForTest(feet.Center, 40);
    }

    private async Task MountShopLook(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        var camp = server.Generator.TradeCampsWithin((int)home.X, (int)home.Z, 6000).Where(c => c.Type != CampType.Water && MountTrade.Sells(c.Kind))
            .MinBy(c => Math.Abs(c.X - home.X) + Math.Abs(c.Z - home.Z));
        if (camp is null) { Fail("kein Schatzsucher im Umkreis"); return; }
        await VisitCamp(s, camp);
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(TradeIds.Coin, 64));
        server.SetSlotForTest("Probe", 1, new ItemStack(TradeIds.Coin, 64));
        s.Client.UseBlock(camp.Counter);
        await Until(() => s.TradeWindow is { IsOpen: true }, 5, "Handelsfenster");
        await Seconds(0.6);
        Shot("kauf_1_ohne_sattel");
        s.TradeWindow!.RequestClose();
        server.SetSlotForTest("Probe", 2, new ItemStack(Tacks.Saddle, 1));
        server.SetSlotForTest("Probe", 3, new ItemStack(Tacks.Bridle, 1));
        await Seconds(0.5);
        s.Client.UseBlock(camp.Counter);
        await Until(() => s.TradeWindow is { IsOpen: true }, 5, "Handelsfenster");
        await Seconds(0.6);
        Shot("kauf_2_bereit");
        s.TradeWindow!.BuyMount();
        await Until(() => server.AnimalsOfKindForTest(EntityKind.Wapiti).Any(id => server.MountForTest(id) is not null), 6, "gekauft");
        int deer = server.AnimalsOfKindForTest(EntityKind.Wapiti).Last(id => server.MountForTest(id) is not null);
        s.TradeWindow!.RequestClose();
        await Seconds(1);
        var at = server.AnimalPositionForTest(deer)!.Value;
        await Closeup(s, () => (s.Renderer.ToLocal(at + (at - camp.Stand) * 0.55 + new Vec3d(0, 3.2, 0)), s.Renderer.ToLocal(at + new Vec3d(0, 0.9, 0))), "kauf_3_vor_dem_lager", 60, 1);
        s.Client.SendChat(At(home));
        await Until(() => s.Renderer.IsMeshed(home.ToBlockPos().Chunk), 30, "zurück am Start");
        await Seconds(1);
    }

    // ---------------- Boote ----------------

    private async Task BoatFitLooks(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        await FormsGround(s, "ausbau_dinge", [AnimalIds.BoatSeat, AnimalIds.TiePost]);
        await Pool(s, feet);
        double water = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        Vec3d On(double x, double z) => new(feet.X + 0.5 + x, water, feet.Z + 0.5 + z);
        s.Player.Teleport(Spot(feet, 0, 0, PoolSouth + 6));
        int boat = server.SpawnBoatForTest(BoatKind.SailBoat, On(0, -4), 0);
        await Until(() => s.Client.BoatFits.ContainsKey(boat) && s.Client.Boats.GetValueOrDefault(boat) is { Finished: true }, 8, "das Segelboot");
        async Task Look(string name, double x, double y, double z, double tx, double ty, double tz, float fov = 50, int id = 0)
        {
            await Closeup(s, () =>
            {
                var b = s.Client.Boats[id == 0 ? boat : id];
                return (s.Renderer.ToLocal(Boats.ToWorld(b.Position, b.Yaw, new Vec3d(x, y, z))), s.Renderer.ToLocal(Boats.ToWorld(b.Position, b.Yaw, new Vec3d(tx, ty, tz))));
            }, name, fov, 0.7);
        }
        async Task Views(string name)
        {
            await Look(name + "_schraeg", 3.4, 2.7, -2.8, 0, 0.5, -0.1);
            await Look(name + "_achtern", -2.4, 2.8, 3.6, 0, 0.5, -0.2);
            await Look(name + "_oben", 0.02, 5.2, 0.6, 0, 0.3, 0);
            await Look(name + "_seite", -4.2, 1.1, 0.1, 0, 0.7, 0);
        }
        void Put(int slot, ushort item) => server.SetFitForTest(boat, slot, item == 0 ? ItemStack.Empty : new ItemStack(item, 1));

        await Seconds(1);
        await Views("ausbau_1_werft");
        ushort[] full = [BlockIds.Chest, Stowage.Crate, BlockIds.ReedBasket, AnimalIds.BoatSeat, AnimalIds.BoatSeat, AnimalIds.TiePost, WoodChest(), Stowage.Crate];
        for (int i = 0; i < full.Length; i++) Put(i, full[i]);
        ushort[] shields = [.. ItemRegistry.All.Where(d => ItemRegistry.Shield(d.Id) is not null).Select(d => d.Id)];
        for (int i = 0; i < BoatFittings.Shields; i++) server.SetShieldForTest(boat, i, new ItemStack(shields[i * 5 % shields.Length], 1));
        await Seconds(1);
        await Views("ausbau_2_beladen");
        await Look("ausbau_2_nah_heck", 0, 1.9, 2.3, -0.5, 0.45, 0.7, 45);
        await Look("ausbau_2_nah_mitte", 0.1, 1.9, -1.2, 0.5, 0.45, 0.3, 45);
        await Look("ausbau_2_nah_bug", 0, 1.9, 0.1, 0, 0.45, -1.3, 45);
        await Look("ausbau_2_nah_schild", 2.3, 0.95, 0.2, 0.9, 0.65, 0, 45);

        // Tiere an Bord
        for (int i = 0; i < 8; i++) Put(i, i is 2 or 5 or 7 ? AnimalIds.TiePost : (ushort)0);
        int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Male, On(0, PoolSouth + 4) with { Y = feet.Y }, 1);
        int goat = server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Female, On(2, PoolSouth + 4) with { Y = feet.Y }, 2, 0, Breeds.Valais);
        int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, On(-2, PoolSouth + 4) with { Y = feet.Y }, 2);
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Bags | Tack.Tamed);
        await Until(() => s.Client.Entities.ContainsKey(deer) && s.Client.Entities.ContainsKey(goat) && s.Client.Entities.ContainsKey(sheep), 6, "die Tiere");
        server.MoorForTest(boat, 2, deer);
        server.MoorForTest(boat, 5, sheep);
        server.MoorForTest(boat, 7, goat);
        await Seconds(1.5);
        if (!s.Entities.IsAboard(deer) || !s.Entities.IsAboard(goat)) Fail("die Tiere stehen im Bild nicht an Bord");
        await Views("ausbau_3_tiere");
        await Look("ausbau_3_nah", 1.6, 2.4, -2.2, -0.1, 0.9, -0.3, 50);

        // mitfahren: vom Steuer aus, und wie ruhig die Tiere stehen
        s.Player.Teleport(Boats.ToWorld(s.Client.Boats[boat].Position, 0, new Vec3d(0, 1.2, 4.2)));
        await Seconds(0.3);
        s.Client.SelectSlot(8);
        s.Client.UseEntity(boat);
        await Until(() => s.Client.Aboard is not null, 6, "am Steuer");
        s.Client.BoatAction(BoatAct.Sail);
        double worst = 0;
        var rest = Vec3d.Zero;
        await Drive(s, 4, () => Oars(1), () =>
        {
            var b = s.Client.Aboard!.Value.Boat;
            var rel = Boats.ToBoat(b.Position, b.Yaw, s.Client.Entities[goat].Position);
            if (rest != Vec3d.Zero) worst = Math.Max(worst, (rel - rest).Length);
            rest = rel;
        });
        Note($"Tier an Bord: größter Sprung je Bild {worst:0.000} Blöcke");
        if (worst > 0.06) Fail($"das Tier an Bord zittert ({worst:0.000} Blöcke je Bild)");
        s.Player.Body.Pitch = -0.35;
        await Seconds(0.3);
        Shot("ausbau_4_vom_steuer");
        s.Player.ProbeInput = null;

        // eine Truhe mit echtem Klick vom Sitz aus stellen und öffnen
        Put(0, 0);
        Put(1, 0);
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Chest, 1));
        await Until(() => s.Client.Inventory[0].Id == BlockIds.Chest, 4, "Truhe im Fach");
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        async Task AimSlot(int slot, double up)
        {
            var b = s.Client.Aboard!.Value.Boat;
            LookAt(s, Boats.ToWorld(b.Position, b.Yaw, BoatFittings.SlotAt(BoatKind.SailBoat, slot) + new Vec3d(0, up, 0)));
            await Seconds(0.3);
        }
        // das Reittier geht, seine beiden Plätze an Backbord werden frei; an Steuerbord steht das Schaf
        server.RemoveCreaturesNearForTest(server.AnimalPositionForTest(deer)!.Value, 0.2);
        await Seconds(0.4);
        await AimSlot(0, 0.05);
        await Click();
        await Until(() => server.FitForTest(boat)!.Value.Items[0] == BlockIds.Chest, 4, "die Truhe steht nach dem Klick");
        await AimSlot(0, 0.3);
        await Click();
        await Until(() => s.Client.Container is { Kind: ContainerKind.Chest }, 4, "die Truhe geht auf");
        await Seconds(0.6);
        Shot("ausbau_5_truhe_offen");
        s.Client.BoatAction(BoatAct.Leave);
        await Seconds(0.5);
        s.SetInventoryOpen(false);

        // das Floß
        s.Player.Teleport(Spot(feet, 0, 0, PoolSouth + 6));
        int raft = server.SpawnBoatForTest(BoatKind.Raft, On(-7, 3), 0);
        await Until(() => s.Client.BoatFits.ContainsKey(raft), 6, "das Floß");
        server.SetFitForTest(raft, 0, new ItemStack(BlockIds.ReedBasket, 1));
        server.SetFitForTest(raft, 1, new ItemStack(BlockIds.ReedBasket, 1));
        await Seconds(1);
        await Look("ausbau_6_floss", 2.2, 1.7, -2.0, 0, 0.3, 0.1, 50, raft);
        await Look("ausbau_6_floss_oben", 0.02, 3.6, 0.8, 0, 0.3, 0.2, 50, raft);
        server.RemoveBoatForTest(raft);
        server.RemoveBoatForTest(boat);
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        s.Client.SendChat("/zeit 11");
    }

    /// <summary>Eine Truhe aus einem anderen Holz, damit man die Sorten an Bord sieht.</summary>
    private static ushort WoodChest() => BlockRegistry.All.Where(d => d.Id != BlockIds.Chest && WoodVariants.Oak(d.Id) == BlockIds.Chest).Select(d => d.Id).FirstOrDefault(BlockIds.Chest);
}
