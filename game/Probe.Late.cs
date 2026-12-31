using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// Zweite Ausführungen für Strom und Moderne (Content/Late): <c>LateThings</c> zeigt Symbole, Ausstellungsstücke, alles am Boden und in der Hand,
/// <c>LateFigures</c> Taucheranzug, Titanrüstung und Schmuck an Figuren und die eigenen Arme, <c>LatePlaces</c> Schlafplätze, Leuchten und Farbe, <c>LateBoats</c>
/// Schlauchboot und Luftkissenboot, <c>LateTexts</c> Artikel und Uhr in mehreren Fenstergrößen.
/// </summary>
public partial class Probe
{
    private static ushort[] LateItemList => [.. ItemCatalog.Listed.Select(d => d.Id).Where(i => LateIds.IsItem(i) || LateIds.Is(i) || i == BlockIds.GlowShroom)];

    private async Task LateThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await WardrobeStage(s);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = stand;
        var things = LateItemList;
        Note($"{things.Length} Dinge");
        for (int page = 0; page * 32 < things.Length; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = things.Skip(page * 32).Take(32).ToList();
            WearPacks(s);
            await Until(() => Room(s).Length >= part.Count, 5, "Platz im Gepäck");
            var room = Room(s);
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", room[i], new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory.CountOf(part[^1]) == 1, 5, "im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"spaet_symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.2);
        }
        server.ClearInventoryForTest("Probe");

        LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 2));
        s.Hud.Visible = false;
        for (int page = 0; page * 12 < things.Length; page++)
        {
            foreach (var (id, i) in things.Skip(page * 12).Take(12).Select((id, i) => (id, i)))
                server.DropItemForTest(new Vec3d(feet.X + 0.5 + (i % 6 - 2.5) * 0.6, feet.Y + 0.3, feet.Z - 2.2 - i / 6 * 0.9), new ItemStack(id, 1));
            await Seconds(1);
            await FurnishShot(s, new Vec3d(feet.X + 0.5, feet.Y + 1.5, feet.Z - 0.6), new Vec3d(feet.X + 0.5, feet.Y + 0.15, feet.Z - 2.7), $"spaet_boden_{page}", 52, 0.4);
            server.ClearItemsForTest();
        }
        s.Hud.Visible = true;

        LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3));
        foreach (ushort id in things.Where(i => !ArmorParts.IsPart(i) || i is LateIds.DivingSuit or LateIds.TitanArmor))
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            Shot($"spaet_hand_{ItemRegistry.Get(id).Key}");
            if (id is < LateIds.StunBaton or > LateIds.TitanAxe) continue;
            s.Player.SwingAtForTest = 0.45f;
            await Seconds(0.4);
            Shot($"spaet_hand_{ItemRegistry.Get(id).Key}_hieb");
            s.Player.SwingAtForTest = null;
        }
        server.ClearInventoryForTest("Probe");

        // in der Hand eines anderen
        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            Vec3d spot = At(feet, 0, 0, -3), from = bernd.StartPosition;
            int steps = 10 + (int)(spot - from).Length;
            for (int k = 1; k <= steps; k++)
            {
                bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI * 0.75f, 0);
                await Seconds(0.05);
            }
            bernd.SelectSlot(0);
            foreach (ushort id in things.Where(i => !ArmorParts.IsPart(i)))
            {
                server.SetSlotForTest("Bernd", 0, new ItemStack(id, 1));
                await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == id, 4, "Bernd hält " + ItemRegistry.Get(id).Name);
                await Seconds(0.3);
                await Closeup(s, () => (s.Renderer.ToLocal(At(feet, 0.9, 1.5, -1.5)), s.Renderer.ToLocal(At(feet, 0, 1.0, -3))), $"spaet_bernd_{ItemRegistry.Get(id).Key}", 48, 0.3);
            }
        }
        finally { GetTree().ProcessFrame -= PollBernd; }
        bernd.Dispose();
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");
    }

    private static ItemStack[] SecondSuit(int set, bool padded = false)
    {
        var (form, stuff) = ArmorParts.SecondSets[set];
        var parts = Enumerable.Range(0, ArmorParts.BodySpots).Select(i => new ItemStack(ArmorParts.Id((ArmorSpot)i, form, stuff), 1));
        if (padded) parts = Enumerable.Range(0, ArmorParts.BodySpots).Select(i => new ItemStack(ArmorParts.Id((ArmorSpot)i, ArmorForm.Padding, ArmorStuff.Linen), 1)).Concat(parts);
        return [.. parts];
    }

    private async Task LateFigures(GameSession s)
    {
        var server = s.Server!;
        var feet = await WardrobeStage(s);
        s.Hud.Visible = false;
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 5.5);
        await Seconds(0.5);
        Vector3 Spot3(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + x, feet.Y + y, feet.Z + z));
        ItemStack[][] sets = [SecondSuit(0), SecondSuit(1, true), SecondSuit(0), SecondSuit(1)];
        string[] clothes = ["shirt trousers shoes", "shirt trousers shoes", "puffer_jacket jeans sneakers", "t_shirt:Red jeans sneakers"];
        var figures = new List<Model>();
        for (int i = 0; i < sets.Length; i++)
        {
            var figure = new Model(default(Appearance).With(Feature.Build, i % 2).With(Feature.Hair, new[] { 0, 3, 1, 5 }[i])) { Position = Spot3((i - 1.5) * 1.05, 0, -3) };
            figure.SetWorn(Dressed(clothes[i]), sets[i]);
            s.AddChild(figure);
            figures.Add(figure);
        }
        foreach (var (view, angle, step) in new[] { ("a_vorn", MathF.PI, 0f), ("b_schraeg", MathF.PI - 0.7f, 0.45f), ("c_hinten", -0.35f, 0.45f), ("d_seite", MathF.PI / 2, -0.4f) })
        {
            foreach (var f in figures) { f.Rotation = new Vector3(0, angle, 0); f.SetLegs(step); }
            await Closeup(s, () => (Spot3(0, 1.25, 0.9), Spot3(0, 0.98, -3)), $"spaet_ruestung_{view}", 40, 0.7);
            await Closeup(s, () => (Spot3(-1.0, 1.75, -1.15), Spot3(-1.0, 1.42, -3)), $"spaet_ruestung_{view}_oben", 44, 0.3);
            await Closeup(s, () => (Spot3(-1.0, 0.7, -1.15), Spot3(-1.0, 0.45, -3)), $"spaet_ruestung_{view}_unten", 44, 0.3);
        }
        foreach (var f in figures) f.Rotation = new Vector3(0, MathF.PI - 0.6f, 0);
        await Closeup(s, () =>
        {
            foreach (var f in figures) f.PoseChair(new SeatDef(0.5f, 0.1f, 1), true);
            return (Spot3(0, 1.25, 0.9), Spot3(0, 0.98, -3));
        }, "spaet_ruestung_e_sitzend", 40, 0.7);
        foreach (var f in figures) f.QueueFree();
        s.Hud.Visible = true;

        // die eigenen Arme und Hände, dazu Schmuck am Leib
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3));
        for (int set = 0; set < 2; set++)
        {
            var (form, stuff) = ArmorParts.SecondSets[set];
            for (int zone = 0; zone < 3; zone++)
                server.SetArmorBuildForTest("Probe", (ArmorPiece)zone, [.. ArmorParts.SpotsOf((ArmorPiece)zone).Where(p => ArmorParts.Exists(p, form, stuff)).Select(p => new ItemStack(ArmorParts.Id(p, form, stuff), 1))]);
            await Seconds(0.8);
            s.Client.SelectSlot(5);
            await Seconds(0.6);
            Shot($"spaet_arme_{set}_leer");
            await HandTo(s, 0, new ItemStack(set == 0 ? LateIds.StunBaton : LateIds.TitanAxe, 1));
            Shot($"spaet_arme_{set}_waffe");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"spaet_arme_{set}_inventar");
            s.SetInventoryOpen(false);
            await Seconds(0.2);
        }
        for (int slot = 0; slot < 3; slot++) server.SetArmorForTest("Probe", slot, default);
        var worn = new (int Slot, ushort Id)[] { (DecoJewels.WristSlot, LateJewels.Watch), (DecoJewels.NeckSlot, (ushort)(LateIds.Jewels + 2)) };
        foreach (var (slot, id) in worn) server.SetArmorForTest("Probe", slot, id);
        server.SetArmorForTest("Probe", DecoJewels.Slot((ushort)(LateIds.Jewels + 3))!.Value, (ushort)(LateIds.Jewels + 3));
        await Seconds(0.8);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("spaet_schmuck_inventar");
        s.SetInventoryOpen(false);
        var jewelled = new List<Model>();
        for (int i = 0; i < 2; i++)
        {
            var figure = new Model(default(Appearance).With(Feature.Build, i)) { Position = Spot3((i - 0.5) * 0.9, 0, -3), Rotation = new Vector3(0, MathF.PI + (i == 0 ? 0.3f : -0.4f), 0) };
            var keys = Dressed("t_shirt jeans");
            keys[DecoJewels.WristSlot] = Wardrobe.LookOf(new ItemStack(i == 0 ? LateJewels.Watch : (ushort)(LateIds.Jewels + 1), 1));
            keys[DecoJewels.NeckSlot] = Wardrobe.LookOf(new ItemStack((ushort)(LateIds.Jewels + 2), 1));
            keys[DecoJewels.Slot((ushort)(LateIds.Jewels + 3))!.Value] = Wardrobe.LookOf(new ItemStack((ushort)(LateIds.Jewels + 3), 1));
            figure.SetWorn(keys, []);
            s.AddChild(figure);
            jewelled.Add(figure);
        }
        await Closeup(s, () => (Spot3(0, 1.6, -1.2), Spot3(0, 1.4, -3)), "spaet_schmuck_oben", 46, 0.6);
        await Closeup(s, () => (Spot3(0, 1.1, -1.4), Spot3(0, 0.85, -3)), "spaet_schmuck_hand", 46, 0.4);
        foreach (var f in jewelled) f.QueueFree();
        for (int slot = 0; slot < ArmorRules.Slots; slot++) server.SetArmorForTest("Probe", slot, default);
        server.ClearInventoryForTest("Probe");
    }

    private async Task LatePlaces(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 4);
        BlockPos Pos(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        var put = new List<(BlockPos At, ushort Id)>();
        void Bed(int x, ushort first, int state = 0)
        {
            ushort id = (ushort)(Facings.Make(first, 0) + state);
            var head = Sleeping.Partner(Pos(x, 0, 2), id)!.Value;
            put.Add((Pos(x, 0, 2), id));
            put.Add((head.Pos, head.Id));
        }
        Bed(-7, LateIds.MassageBed);
        Bed(-4, LateIds.Capsule);
        Bed(-1, LateIds.AirMattress);
        Bed(2, LateIds.BivouacTent);
        put.Add((Pos(-7, 0, 0), BlockIds.Battery));
        put.Add((Pos(-4, 0, 0), BlockIds.Battery));
        for (int x = 4; x <= 8; x++) put.Add((Pos(x, 0, 1), BlockIds.Planks));
        ushort[] row = [LateIds.Cutlery, LateIds.Goblet, LateIds.Candlestick, LateIds.CandlestickLit, LateIds.Vase];
        for (int i = 0; i < row.Length; i++) put.Add((Pos(4 + i, 1, 1), row[i]));
        put.Add((Pos(5, 0, 3), LateIds.ShroomLantern));
        await ClutterSet(s, put, "Schlafplätze");
        server.SetBatteryForTest(Pos(-7, 0, 0), 0.9);
        server.SetBatteryForTest(Pos(-4, 0, 0), 0.9);
        await RuinsStand(s, Eye(0.5, 0.01, 7));
        await FurnishShot(s, Eye(-2.5, 3, 8), Eye(-2.5, 0.6, 1.5), "spaet_plaetze", 66, 1.5);
        await FurnishShot(s, Eye(-5.4, 1.9, 4.2), Eye(-6.5, 0.5, 1.9), "spaet_massagebett", 52, 0.5);
        await FurnishShot(s, Eye(-2.2, 1.9, 4.2), Eye(-3.5, 0.6, 1.9), "spaet_kapsel_offen", 54, 0.5);
        await FurnishShot(s, Eye(0.9, 1.7, 4), Eye(-0.5, 0.3, 1.9), "spaet_luftmatratze", 52, 0.5);
        await FurnishShot(s, Eye(4, 1.9, 4.6), Eye(2.5, 0.5, 2), "spaet_biwakzelt", 54, 0.5);
        await FurnishShot(s, Eye(6.5, 2.1, 3.6), Eye(6.5, 1.3, 1.4), "spaet_tisch", 56, 0.5);
        await FurnishShot(s, Eye(5.2, 1.7, 2.6), Eye(5.0, 1.3, 1.5), "spaet_tisch_nah_a", 50, 0.5);
        await FurnishShot(s, Eye(8.0, 1.8, 2.7), Eye(7.7, 1.4, 1.5), "spaet_tisch_nah_b", 50, 0.5);
        await FurnishShot(s, Eye(5.5, 0.9, 4.6), Eye(5.5, 0.4, 3.5), "spaet_pilzleuchte", 50, 0.5);

        // in der Kapsel und auf dem Massagebett liegen
        foreach (var (x, name) in new[] { (-4, "kapsel"), (-7, "massagebett") })
        {
            server.SetTirednessForTest("Probe", 12);
            await RuinsStand(s, Eye(x + 1.6, 0.01, 3.4));
            s.Client.UseBlock(Pos(x, 0, 2));
            await Until(() => s.Client.Sleeping is not null, 5, name + ": liegt");
            await Seconds(0.9);
            Shot($"spaet_{name}_drin");
            await FurnishShot(s, Eye(x + 2, 2.1, 4.4), Eye(x + 0.5, 0.5, 1.8), $"spaet_{name}_belegt", 54, 0.4);
            s.Client.WakeUp();
            await Until(() => s.Client.Sleeping is null, 5, name + ": aufgestanden");
            await Seconds(0.6);
        }

        // nachts: Leuchtfarbe an Wand, Boden und Decke, Pilzleuchte, Leuchter
        var night = new List<(BlockPos, ushort)>();
        for (int i = 0; i < 6; i++) night.Add((Pos(-8 + i * 2, i % 2 + 1, 0), (ushort)(LateIds.GlowPaint + 4))); // an der Nordwand
        for (int i = 0; i < 4; i++) night.Add((Pos(-6 + i * 3, 0, 5), (ushort)(LateIds.GlowPaint + 2))); // am Boden
        await ClutterSet(s, night, "Farbe");
        s.Client.SendChat("/zeit 0");
        await Seconds(2);
        await FurnishShot(s, Eye(-1, 2.4, 9), Eye(-1, 1, 0), "spaet_farbe_nacht", 70, 1.5);
        await FurnishShot(s, Eye(7, 2.2, 5), Eye(6, 0.8, 1.5), "spaet_licht_nacht", 60, 0.6);
        s.Client.SendChat("/zeit 11");
        await Seconds(1);
        await FurnishShot(s, Eye(-5, 1.8, 2.6), Eye(-5.5, 1.6, 0), "spaet_farbe_tag", 54, 0.8);
        s.Hud.Visible = true;
    }

    private async Task LateBoats(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        foreach (var old in server.BoatsForTest()) server.RemoveBoatForTest(old.Id);
        await DigLake(s, feet);
        try
        {
            LookFrom(s, Spot(feet, 0.7, 0, -2.2), Spot(feet, 0.1, -0.1, -4.4));
            var rubber = await EngineBoat(s, feet, BoatKind.Rubber, 0, -6.8);
            await Seconds(0.6);
            await Outside(s, rubber, new Vec3d(2.4, 2.2, 2.6), new Vec3d(0, 0.2, 0), "spaet_schlauchboot_aussen");
            await Outside(s, rubber, new Vec3d(-2.6, 1.2, -2.4), new Vec3d(0, 0.2, 0), "spaet_schlauchboot_bug");
            await TakeHelm(s, rubber, -0.4);
            Shot("spaet_schlauchboot_sitz");
            var ride = await Drive(s, 3, () => Oars(1));
            Note($"Schlauchboot: {ride.Way:0.0} Blöcke in 3 s");
            s.Player.ProbeInput = Oars(1);
            await Outside(s, rubber, new Vec3d(3.2, 2, 3.4), new Vec3d(0, 0.4, 0), "spaet_schlauchboot_fahrt");
            await EngineBoatGone(s, rubber);

            s.Client.SendChat(FormattableString.Invariant($"/tp {feet.X + 1.2} {feet.Y} {feet.Z - 1.8}")); // wieder ans Ufer
            await Seconds(1);
            var hover = await EngineBoat(s, feet, BoatKind.Hover, 0, -7);
            server.SetBoatFuelForTest(hover.Id, 0.9);
            await Until(() => hover.Fuel > 0.5, 4, "geladen");
            await Outside(s, hover, new Vec3d(3.4, 2.6, 3.8), new Vec3d(0, 0.5, 0), "spaet_luftkissen_ruht");
            await Outside(s, hover, new Vec3d(-3.4, 2.2, -3.8), new Vec3d(0, 0.5, 0), "spaet_luftkissen_bug");
            await TakeHelm(s, hover, -0.3);
            await Until(() => hover.Hovering, 4, "schwebt");
            await Seconds(1);
            Shot("spaet_luftkissen_steuer");
            await Outside(s, hover, new Vec3d(3.4, 2.6, 3.8), new Vec3d(0, 0.5, 0), "spaet_luftkissen_schwebt");
            ride = await Drive(s, 2.5, () => Oars(1));
            Note($"Luftkissenboot auf dem Wasser: {ride.Way:0.0} Blöcke in 2,5 s");
            s.Player.ProbeInput = Oars(1);
            await Outside(s, hover, new Vec3d(4.4, 3, 5.4), new Vec3d(0, 0.5, 0), "spaet_luftkissen_fahrt");
            // ans Westufer und hinauf aufs Land
            double goalX = feet.X + LakeWest - 9;
            await Drive(s, 9, () => hover.Position.X > goalX ? Toward(s, new Vec3d(goalX - 4, feet.Y, hover.Position.Z)) : Oars(0));
            Note($"Luftkissenboot steht bei {hover.Position.X - feet.X:0.0} (Ufer {LakeWest}), {hover.Position.Y - feet.Y:0.00} gegen den Boden am Startufer");
            if (hover.Position.X > feet.X + LakeWest - 1) Fail("das Luftkissenboot kommt nicht an Land");
            await Outside(s, hover, new Vec3d(3.6, 2.4, 4), new Vec3d(0, 0.4, 0), "spaet_luftkissen_land");
            s.Player.ProbeInput = Oars(1);
            await Outside(s, hover, new Vec3d(4.4, 2.2, 4.4), new Vec3d(0, 0.4, 0), "spaet_luftkissen_land_fahrt");
            await EngineBoatGone(s, hover);
        }
        finally { s.Player.ProbeInput = null; }
        server.ClearInventoryForTest("Probe");
    }

    private async Task LateTexts(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 14");
        // Uhr: Uhrzeit auch ohne Info-Tafel
        bool board = GameSettings.Options[GameOptions.InfoBoard] > 0;
        await HandTo(s, 0, new ItemStack(LateJewels.Watch, 1));
        GameSettings.Set(GameOptions.InfoBoard, 0);
        await Seconds(0.8);
        Shot("spaet_uhr_ohne_tafel");
        if (!s.Hud.BoardText.Contains("14")) Fail($"die Uhr zeigt nichts: „{s.Hud.BoardText}“");
        s.Client.SelectSlot(5);
        await Seconds(0.8);
        Shot("spaet_uhr_weggesteckt");
        if (s.Hud.BoardText.Contains("14")) Fail("ohne Uhr steht die Zeit noch da");
        GameSettings.Set(GameOptions.InfoBoard, board ? 1 : 0);
        var book = s.LexiconScreen;
        foreach (string page in new[] { "guide:seltene_metalle", "guide:zweite_ruestung", "guide:stromwaffen", "guide:leuchtpilze", "guide:boote", "guide:heilen" })
        {
            if (Core.Help.Lexicon.Find(page) is null) { Fail(page + " fehlt"); continue; }
            book.Open(page);
            await Until(() => book.IsOpen && book.PageId == page, 3, page);
            await InAllSizes("spaet_" + page[6..], () => null);
            if (book.Overflow() is { } problem) Fail($"{page}: {problem}");
        }
        book.Close();
        await Seconds(0.3);
    }
}
