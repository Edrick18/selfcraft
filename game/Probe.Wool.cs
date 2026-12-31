using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Wool: <c>WoolSheep</c> zeigt das Vlies in allen Stufen, <c>WoolRoom</c> die Geräte bei der Arbeit, <c>WoolThings</c> Symbole, Hand und Boden, <c>WoolWear</c> die Kleider an
/// Figuren und die Decke auf dem Bett, <c>WoolBook</c> Lexikon und Infofeld in kleinen Fenstern und mit größerer Oberfläche.
/// </summary>
public partial class Probe
{
    private static byte HueOf(Dye d) => (byte)(1 + (int)d);

    private async Task WoolSheep(GameSession s)
    {
        var (stand, floor) = await BeastMeadow(s);
        var shown = new List<int>();
        void Put(byte variant, byte breed, byte look, double away, double side, double yaw)
        {
            var e = new ClientEntity(-61000 - ++_beastDummy, EntityKind.Sheep, new Vec3d(stand.X - away, floor, stand.Z + side), (float)yaw, variant, 60,
                BeastLook.Pack(breed, Mood.Calm) | BeastMarks.Pack(BeastMarks.With(look)));
            s.Client.Entities[e.Id] = e;
            s.Entities.Add(e);
            shown.Add(e.Id);
        }
        async Task Take(string name, double height, double away)
        {
            Face(s, new Vec3d(stand.X - away, floor + height, stand.Z));
            await Seconds(0.8);
            Shot("schaf_" + name);
            foreach (int id in shown) { s.Client.Entities.Remove(id); s.Entities.Forget(id); }
            shown.Clear();
        }
        s.Player.Body.Position = stand;
        s.Hud.Visible = false;
        foreach (var (name, breed) in new[] { ("mufflon", Breeds.Mouflon), ("dickhorn", Breeds.Bighorn) })
        {
            for (byte stage = 0; stage < 5; stage++) Put(Livestock.Female, breed, (byte)(stage | Fleece.Woolly), 5.2, (stage - 2) * 1.7, Math.PI / 2 - 0.5);
            await Take(name + "_wollig_stufen", 0.5, 5.2);
            for (byte stage = 0; stage < 5; stage++) Put(Livestock.Male, breed, (byte)(stage | Fleece.Woolly), 5.2, (stage - 2) * 1.7, 0.3);
            await Take(name + "_widder_seite", 0.5, 5.2);
            Put(Livestock.Female, breed, Fleece.Full, 3.4, -1, 0.4);
            Put(Livestock.Female, breed, Fleece.Shorn, 3.4, 1, 0.4);
            await Take(name + "_wild_voll_geschoren", 0.6, 3.4);
            Put(Livestock.Female, breed, Fleece.Full | Fleece.Woolly, 2.4, 0, -0.8);
            await Take(name + "_nah", 0.6, 2.4);
            Put(Livestock.Baby, breed, Fleece.Full | Fleece.Woolly, 2.4, -0.5, 0.5);
            Put(Livestock.Female, breed, Fleece.Shorn | Fleece.Woolly, 2.6, 0.8, 0.5);
            await Take(name + "_lamm_kahl", 0.5, 2.4);
        }
        s.Hud.Visible = true;
    }

    private async Task WoolRoom(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 11, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        (WoolPart Part, int X, Dye Dye)[] by = [(WoolPart.Wheel, -10, Dye.White), (WoolPart.WeightLoom, -8, Dye.Red), (WoolPart.TreadleLoom, -6, Dye.Blue), (WoolPart.Carder, -2, Dye.White), (WoolPart.SpinFrame, 0, Dye.Yellow), (WoolPart.PowerLoom, 2, Dye.Green), (WoolPart.FullingMill, 4, Dye.Red)];
        // die vier Maschinen stehen an einer Welle, am Ende ein Elektromotor mit Akku
        foreach (var (part, x, _) in by) server.BuildWoolForTest(At(x), part, 0);
        await ClutterSet(s, [(At(6), BlockIds.Axle), (At(7), Facings.Make(BlockIds.ElectricMotor, 3))], "Welle");
        await HousePower(s, [At(8)]);
        await FurnishShot(s, Eye(-4, 2.6, 8.4), Eye(-3.5, 1, 0), "geraete_leer", 78, 1);
        foreach (var (part, x, dye) in by)
        {
            var step = WoolWorks.Steps.First(k => k.Part == part);
            server.SetWoolForTest(At(x), new ItemStack(step.In, 24) { Hue = HueOf(dye) }, new ItemStack(step.Out, step.Gives * 2) { Hue = HueOf(dye) }, 0.55);
        }
        await HouseWaits(() => server.PowerAt(At(-2)) is { Supply: > 0 }, "Die Welle treibt die Maschinen nicht an", 15);
        await Seconds(1);
        await FurnishShot(s, Eye(-4, 2.6, 8.4), Eye(-3.5, 1, 0), "geraete_voll", 78, 1);
        foreach (var (part, x, _) in by)
        {
            double wide = WoolIds.Kind(part).Wide, high = WoolIds.Kind(part).High, mid = x + wide / 2;
            await FurnishShot(s, Eye(mid + 0.9, 0.6 + high * 0.75, 1.9 + wide * 0.75), Eye(mid, high * 0.42, 0.4), $"nah_{part}", 52);
        }
        foreach (var part in new[] { WoolPart.SpinFrame, WoolPart.PowerLoom, WoolPart.FullingMill, WoolPart.Carder })
        {
            var at = At(by.First(b => b.Part == part).X);
            double before = s.Wools.BeatsAt(at) ?? -1;
            for (int i = 0; i < 3; i++) await FurnishShot(s, Eye(at.X - cx + 1.8, 1.9, 2.9), Eye(at.X - cx + 1, 0.9, 0.4), $"lauf_{part}_{i}", 50, 0.35);
            if (s.Wools.BeatsAt(at) is not { } after || after <= before) Fail($"{part}: läuft im Bild nicht");
        }
        // von hinten und von der Seite
        await FurnishShot(s, Eye(-4.2, 2.2, 3.4), Eye(-5, 0.9, 0.3), "seite_Trittwebstuhl", 55);
        await FurnishShot(s, Eye(-8.6, 1.4, 2.6), Eye(-10, 0.6, 0.4), "seite_Spinnrad", 50);

        // von Hand: Spinnrad und Trittwebstuhl drehen, solange die Taste gehalten wird
        server.ClearInventoryForTest("Probe");
        foreach (var part in new[] { WoolPart.Wheel, WoolPart.WeightLoom, WoolPart.TreadleLoom })
        {
            var at = At(by.First(b => b.Part == part).X);
            await RuinsStand(s, new Vec3d(at.X + 0.5, y + 0.01, cz + 2.6));
            double before = s.Wools.BeatsAt(at) ?? 0, progress = server.WoolForTest(at)!.Value.Progress;
            Face(s, new Vec3d(at.X + 0.5, y + 0.6, cz + 0.5));
            await Seconds(0.4);
            GunMouse(MouseButton.Right, true);
            await Seconds(1.6);
            Shot($"hand_{part}");
            GunMouse(MouseButton.Right, false);
            await Seconds(0.3);
            if ((s.Wools.BeatsAt(at) ?? 0) <= before) Fail($"{part}: dreht sich nicht von Hand");
            if (server.WoolForTest(at)!.Value is var now && now.Progress == progress) Fail($"{part}: kommt nicht voran");
        }
        s.Hud.Visible = true;
        await Seconds(0.6);
        Shot("infofeld");
    }

    private static List<ItemStack> WoolAll() => [.. ItemCatalog.Listed.Select(d => d.Id).Where(i => WoolIds.Is(i) || WoolIds.IsItem(i) || WoolClothes.Info(i) is not null).Select(i => new ItemStack(i, 1)),
        .. new[] { WoolIds.Washed, WoolIds.Roving, WoolIds.Yarn, WoolIds.Cloth, WoolIds.Felt, WoolIds.Blanket }.Concat(WoolClothes.Ids).SelectMany((i, n) => new[] { new ItemStack(i, 1) { Hue = (byte)(1 + n % Dyes.Count) } }),
        new ItemStack(WoolIds.RawWool, 1) { Hue = Fleece.Brown }, new ItemStack(WoolIds.RawWool, 1) { Hue = Fleece.Gray }];

    private async Task WoolThings(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 208, 6);
        s.Hud.Visible = true;
        static int Place(int i) => i < 10 ? i : i + 4; // dazwischen die Taschenfelder
        var items = WoolAll();
        for (int page = 0; page * 24 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 24).Take(24).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", Place(i), part[i]);
            await Until(() => s.Client.Inventory[Place(part.Count - 1)].Id == part[^1].Id, 5, "im Rucksack");
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        foreach (var stack in items.Take(ItemCatalog.Listed.Count(d => WoolIds.Is(d.Id) || WoolIds.IsItem(d.Id) || WoolClothes.Info(d.Id) is not null)))
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, stack);
            await Until(() => s.Client.Inventory[0].Id == stack.Id, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.6);
            Shot($"hand_{ItemRegistry.Get(stack.Id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Count; i++) server.DropItemForTest(new Vec3d(cx - 4 + i % 9 * 1.1, g + 1.4, cz - 2 + i / 9 * 1.2), items[i]);
        await Seconds(1.5);
        await FurnishShot(s, new Vec3d(cx, g + 4.2, cz + 5.5), new Vec3d(cx, g + 1, cz), "am_boden", 60);
        await FurnishShot(s, new Vec3d(cx - 2, g + 2.4, cz + 2), new Vec3d(cx - 2, g + 1, cz - 1), "am_boden_nah", 60);
    }

    private async Task WoolWear(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 80, 8, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort W(string key, Dye? d) => Wardrobe.LookOf(new ItemStack(Wardrobe.Of(key), 1) { Hue = d is { } c ? HueOf(c) : (byte)0 });
        ushort[] Dress(params ushort[] ids)
        {
            var worn = new ushort[ArmorRules.Slots];
            foreach (ushort id in ids) worn[Wardrobe.Info(Wardrobe.FromLook(id).Id)!.Slot] = id;
            return worn;
        }
        ushort[][] looks =
        [
            Dress(W("knit_pullover", null), W("bobble_hat", null), W("wool_trousers", null)),
            Dress(W("knit_pullover", Dye.Red), W("bobble_hat", Dye.Red), W("knit_gloves", Dye.Red), W("wool_socks", Dye.Red)),
            Dress(W("knit_pullover", Dye.Blue), W("knit_scarf", Dye.Yellow), W("bobble_hat", Dye.Yellow), W("merchant_hose", null), W("wool_socks", Dye.Gray)),
            Dress(W("wool_cloak", Dye.Green), W("wool_socks", Dye.White)),
            Dress(W("knit_pullover", Dye.Black), W("wool_cloak", Dye.Brown), W("knit_gloves", Dye.White)),
        ];
        var figures = new List<PlayerModel>();
        for (int i = 0; i < looks.Length; i++)
        {
            var figure = new PlayerModel(default(Appearance).With(Feature.Build, i % 2).With(Feature.Hair, i)) { Position = s.Renderer.ToLocal(Eye(-2 + i * 1.1, 0, 2)) };
            figure.SetWorn(looks[i]);
            s.AddChild(figure);
            figures.Add(figure);
        }
        foreach (var (side, turn) in new[] { ("vorn", MathF.PI + 0.35f), ("hinten", 0.35f), ("seite", MathF.PI / 2) })
        {
            foreach (var figure in figures) figure.Rotation = new Vector3(0, turn, 0);
            await FurnishShot(s, Eye(0.2, 1.5, 6.4), Eye(0.2, 0.95, 2), "kleider_" + side, 48);
        }
        foreach (var figure in figures) figure.QueueFree();

        // Betten mit Decken in drei Farben
        server.ClearInventoryForTest("Probe");
        var beds = Sleeping.Spots.Where(b => b is { SetsSpawn: true, HeadFirst: not 0 }).Take(3).ToArray();
        for (int i = 0; i < beds.Length; i++)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(beds[i].First, 1));
            await Until(() => s.Client.Inventory[0].Id == beds[i].First, 3, "Bett im Fach");
            s.Client.SelectSlot(0);
            await RuinsStand(s, Eye(-5.5 + i * 4, 0.01, 4.6));
            Face(s, Eye(-5.5 + i * 4, 0, 2.5));
            await Seconds(0.4);
            s.Client.RequestPlace(At(-6 + i * 4, 0, 2), 2);
            await HouseWaits(() => Sleeping.Is(s.Client.World.GetBlock(At(-6 + i * 4, 0, 2))), $"{beds[i].Name} steht nicht");
            var at = At(-6 + i * 4, 0, 2);
            if (Sleeping.IsHead(s.Client.World.GetBlock(at)) && Sleeping.Partner(at, s.Client.World.GetBlock(at)) is { } foot) at = foot.Pos;
            server.LayBlanketForTest(at, (byte)(i == 0 ? 0 : i == 1 ? HueOf(Dye.Red) : HueOf(Dye.Blue)));
        }
        await RuinsStand(s, Eye(0.5, 0.01, 7.5));
        await Seconds(0.6);
        if (s.Wools.Blankets != beds.Length) Fail($"{s.Wools.Blankets} Decken gezeichnet statt {beds.Length}");
        await FurnishShot(s, Eye(-1.5, 3, 6.4), Eye(-1.5, 0.4, 1.5), "betten", 70);
        await FurnishShot(s, Eye(-3.8, 1.7, 3.6), Eye(-5.5, 0.4, 1.6), "bett_nah", 55);
        s.Hud.Visible = true;
    }

    private async Task WoolBook(GameSession s)
    {
        foreach (string page in (string[])["guide:wolle", "guide:spinnerei", "guide:wollkleider"])
        {
            s.OpenLexicon(page);
            await Seconds(0.8);
            await InAllSizes("lexikon_" + page[6..], () => null);
        }
        s.CloseLexicon();
        await Seconds(0.3);
    }
}
