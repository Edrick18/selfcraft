using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using VatStep = Selfcraft.Core.Content.WoadVat.VatStep;
using TrayStage = Selfcraft.Core.Content.Silkworms.Stage;
using MouldStage = Selfcraft.Core.Content.SoapWorks.Stage;

namespace Selfcraft.Game;

/// <summary>
/// Paket Dyeing: <c>DyeWork</c> Färbekessel in jedem Zustand, Waidküpe und Wäscheleine, <c>DyeSilk</c> Maulbeerbaum, Raupen in jeder Stufe und die Haspel, <c>DyeSoap</c> Seifenform,
/// Waschen, Vorhänge und Kissen, <c>DyeFields</c> die Färbepflanzen, <c>DyeChute</c> der Fallschirm, <c>DyeThings</c> Symbole, Hand, Boden und das Anschauen bei 1280 × 720.
/// </summary>
public partial class Probe
{
    private static ItemStack Ware(int id, int count = 1, int hue = 0) => new((ushort)id, count) { Hue = (byte)hue };

    private async Task DyeSet(GameSession s, List<(BlockPos At, ushort Id)> put, string what)
    {
        s.Server!.SetBlocks([.. put]);
        await Until(() => put.All(p => s.Client.World.GetBlock(p.At) == p.Id), 15, $"{what} im Spiel");
        await RuinsSettle(s);
    }

    private static KettleState Brew(KettleBrew brew, DyePlant plant = DyePlant.None, int strength = 0, int scent = 0, int liters = 10) =>
        new() { Brew = brew, Liters = liters, Plant = plant, Charge = brew == KettleBrew.Suds ? 4 : strength * DyeKettle.ChargePerStrength, Scent = scent };

    private async Task DyeWork(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 11);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        server.AirTemperatureForTest = 18;
        await RuinsStand(s, Eye(0.5, 0.01, 9.5));
        var l = new List<(BlockPos, ushort)>();
        for (int x = -8; x <= 8; x++) for (int z = -4; z <= 6; z++) l.Add((At(x, -1, z), BlockIds.PinePlanks));
        // vier Kessel in einer Reihe über Feuerstellen, zwei davon brennen
        for (int k = 0; k < 5; k++)
        {
            l.Add((At(k * 2 - 6, 0, 0), k is 1 or 2 ? BlockIds.CampfireLit : BlockIds.Campfire));
            l.Add((At(k * 2 - 6, 1, 0), (ushort)(DyeingIds.Kettle + k % 4)));
        }
        for (int k = 0; k < 4; k++) l.Add((At(4 + k % 2 * 2, 0, k / 2 * 2), DyeingIds.Vat));
        for (int k = 0; k < 4; k++) l.Add((At(k - 5, 0, 4), DyeingIds.LineOf(0, k > 0, k < 3)));
        l.Add((At(1, 0, 4), DyeingIds.LineOf(1, false, false)));
        await DyeSet(s, l, "Färberei");
        foreach (int k in (int[])[1, 2]) server.LightCampfireForTest(At(k * 2 - 6, 0, 0));
        void Kettle(int k, KettleState st, ItemStack goods = default, ItemStack matter = default, double heat = 96) =>
            server.DyeingForTest(At(k * 2 - 6, 1, 0), c => (c.Setting, c.Slots[0], c.Slots[1], c.Temperature) = (st.Pack(), goods, matter, heat));
        Kettle(0, Brew(KettleBrew.Water), heat: 15);
        Kettle(1, Brew(KettleBrew.Water), matter: Ware(DyeingIds.Madder, 12));
        Kettle(2, Brew(KettleBrew.Dye, DyePlant.Madder, 3), Ware(ItemIds.LinenOf(Dye.Red), 6));
        Kettle(3, Brew(KettleBrew.Suds), Ware(WoolIds.Cloth, 4), heat: 60);
        void Vat(int k, WoadVat.State v, double ferment, ItemStack goods = default, double share = 0) =>
            server.DyeingForTest(At(4 + k % 2 * 2, 0, k / 2 * 2), c => (c.Setting, c.Progress2, c.Progress, c.Slots[0], c.Timer) = (v.Pack(), ferment, share, goods, 0));
        var full = new WoadVat.State { Liters = WoadVat.Liters, Balls = WoadVat.BallsNeeded, Lye = true, Left = WoadVat.Charge };
        Vat(0, full with { Left = 0 }, 0.3);
        Vat(1, full, 1);
        Vat(2, full with { Step = VatStep.Airing }, 1, Ware(DyeingIds.LinenOf(Shades.LightBlue), 4), 0.05);
        Vat(3, full with { Step = VatStep.Done }, 1, Ware(WoolIds.Yarn, 8, 1 + (int)Dye.Blue));
        ItemStack[][] washing =
        [
            [Ware(ItemIds.LinenOf(Dye.Red), 2), Ware(DyeingIds.LinenOf(Shades.Pink), 2), Ware(DyeingIds.LinenOf(Shades.DarkRed), 2), Ware(ItemIds.LinenOf(Dye.Yellow), 2)],
            [Ware(WoolIds.Yarn, 8, 1 + (int)Dye.Blue), Ware(DyeingIds.SilkThread, 8, 1 + (int)Dye.Green), Ware(DyeingIds.SilkCloth, 2, 1 + (int)Shades.DarkBlue), Ware(DyeingIds.SilkCloth, 2)],
            [Ware(ItemIds.LinenShirt), Ware(ItemIds.LinenTrousers), Ware(Wardrobe.Of("noble_shirt"), 1, 1 + (int)Dye.Purple), Ware(ItemIds.Leather, 2)],
            [DyeGoods.Wet(Ware(ItemIds.Linen, 2)), DyeGoods.Wet(Ware(DyeingIds.LinenOf(Shades.LightBlue), 2)), DyeGoods.Wet(Ware(DyeingIds.LinenOf(Shades.DarkBlue), 2)), DyeGoods.Wet(Ware(WoolIds.Cloth, 2, 1 + (int)Dye.Orange))],
        ];
        for (int k = 0; k < 4; k++)
        {
            int here = k;
            server.DyeingForTest(At(k - 5, 0, 4), c => { for (int i = 0; i < 4; i++) c.Slots[i] = washing[here][i]; });
        }
        server.DyeingForTest(At(1, 0, 4), c => c.Slots[1] = Ware(ItemIds.LinenOf(Dye.Green), 1));
        var view = s.DyeWorksView;
        await Until(() => view.Count >= 14, 5, "alle Geräte haben ihre Inhalte");
        await Until(() => view.Steam > 10 && view.Simmering.Count() >= 2, 8, $"es dampft ({view.Steam}) und brodelt ({view.Simmering.Count()})");
        await Seconds(1.5);
        Note($"Färberei: {view.Count} Geräte, {view.Steam} Dampfwolken, {view.Drops} Tropfen und Blasen");
        await FurnishShot(s, Eye(-2, 4.2, 7.8), Eye(-0.5, 0.8, 1), "faerberei", 66, 1);
        for (int k = 0; k < 5; k++) await FurnishShot(s, Eye(k * 2 - 5.5 + 0.7, 2.9, 1.9), Eye(k * 2 - 5.5, 1.45, 0.5), $"kessel_{k}", 46, 0.4);
        await FurnishShot(s, Eye(-3.5, 0.9, 2.6), Eye(-3.5, 0.8, 0.5), "kessel_seite", 46, 0.4);
        // die Küpe: im Auftauchen gelbgrün, dann blau
        await FurnishShot(s, Eye(5.2, 2.2, 5), Eye(4.5, 0.9, 2.5), "kuepe_frisch", 46, 0.1);
        await Until(() => DyeWorks.Vat(s.Client.Displays.GetValueOrDefault(At(4, 0, 2))) is { Percent: >= 55, Percent: < 75 }, 20, "halb blau");
        await FurnishShot(s, Eye(5.2, 2.2, 5), Eye(4.5, 0.9, 2.5), "kuepe_halb", 46, 0.05);
        await Until(() => DyeWorks.Vat(s.Client.Displays.GetValueOrDefault(At(4, 0, 2))).State.Step == VatStep.Done, 25, "blau");
        await FurnishShot(s, Eye(5.2, 2.2, 5), Eye(4.5, 0.9, 2.5), "kuepe_blau", 46, 0.3);
        await FurnishShot(s, Eye(5.4, 3, 1.6), Eye(5.6, 0.6, -0.1), "kuepe_gaert", 50, 0.3);
        await RuinsStand(s, Eye(4.5, 0.01, 4.5));
        await GardenUse(s, At(4, 0, 2), ItemStack.Empty, () => DyeWorks.Vat(s.Client.Displays.GetValueOrDefault(At(4, 0, 2))).State.Step == VatStep.Dipping, "noch einmal eintauchen", sneak: true);
        await Until(() => view.LiftOf(At(4, 0, 2)) < 0.05f, 5, "es taucht ein");
        await FurnishShot(s, Eye(5.2, 2.2, 5), Eye(4.5, 0.9, 2.5), "kuepe_taucht", 46, 0.1);
        // Wäsche
        for (int k = 0; k < 4; k++) await FurnishShot(s, Eye(k - 4.5, 1.1, 6.1), Eye(k - 4.5, 0.55, 4.5), $"leine_{k}", 44, 0.4);
        await FurnishShot(s, Eye(-6.6, 1.5, 7), Eye(-3, 0.5, 4.5), "leine_reihe", 54, 0.3);
        await FurnishShot(s, Eye(3, 1.3, 6), Eye(1.5, 0.5, 4.5), "leine_quer", 50, 0.3);
        if (view.Drops == 0) Fail("nasse Wäsche tropft nicht");
        server.AirTemperatureForTest = null;
    }

    private async Task DyeSilk(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 12);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        server.AirTemperatureForTest = 20;
        await RuinsStand(s, Eye(0.5, 0.01, 10.5));
        var l = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 9; x++) for (int z = -5; z <= 8; z++) l.Add((At(x, -1, z), z < -1 ? BlockIds.Grass : BlockIds.PinePlanks));
        for (int k = 0; k < 8; k++) l.Add((At(k * 2 - 8, 0, 2), (ushort)(DyeingIds.Tray + 2)));
        l.Add((At(-2, 0, 6), BlockIds.Campfire)); l.Add((At(-2, 1, 6), DyeingIds.Kettle)); l.Add((At(-3, 0, 6), BlockIds.PinePlanks)); l.Add((At(-3, 1, 6), (ushort)(DyeingIds.Reel + 1)));
        l.Add((At(3, 0, 6), (ushort)(DyeingIds.Reel + 2)));
        await DyeSet(s, l, "Seidenzucht");
        TrayStage[] stages = [TrayStage.Empty, TrayStage.Eggs, TrayStage.Worm1, TrayStage.Worm2, TrayStage.Worm3, TrayStage.Worm4, TrayStage.Spinning, TrayStage.Cocoons];
        for (int k = 0; k < 8; k++)
        {
            var stage = stages[k];
            server.DyeingForTest(At(k * 2 - 8, 0, 2), c =>
            {
                (c.Setting, c.Progress, c.Setting2, c.Timer) = ((int)stage, 0.5, Silkworms.Leaves(stage) * 3, 0);
                c.Slots[Silkworms.WormSlot] = stage is TrayStage.Empty or TrayStage.Cocoons ? ItemStack.Empty : Ware(DyeingIds.SilkEggs, 3);
                c.Slots[Silkworms.LeafSlot] = stage is TrayStage.Empty or TrayStage.Cocoons ? ItemStack.Empty : Ware(DyeingIds.MulberryLeaves, 30);
                c.Slots[Silkworms.CocoonSlot] = stage == TrayStage.Cocoons ? Ware(DyeingIds.Cocoon, 24) : ItemStack.Empty;
            });
        }
        await Seconds(2);
        await FurnishShot(s, Eye(0, 3, 8), Eye(0, 0.4, 2.5), "gestelle", 74, 1);
        for (int k = 0; k < 8; k++) await FurnishShot(s, Eye(k * 2 - 7.5, 1.15, 4.1), Eye(k * 2 - 7.5, 0.5, 2.5), $"gestell_{stages[k]}", 42, 0.3);
        await FurnishShot(s, Eye(2.5, 0.75, 3.35), Eye(2.5, 0.45, 2.5), "raupen_nah", 40, 0.3);
        await FurnishShot(s, Eye(2.5, 0.75, 3.35), Eye(2.5, 0.45, 2.5), "raupen_nah_spaeter", 40, 2);
        // Haspel: wirklich kurbeln
        BlockPos kettle = At(-2, 1, 6), reel = At(-3, 1, 6);
        server.DyeingForTest(kettle, c => (c.Setting, c.Slots[1], c.Temperature) = (Brew(KettleBrew.Water).Pack(), Ware(DyeingIds.Cocoon, 20), 99));
        server.DyeingForTest(reel, c => c.Slots[0] = Ware(DyeingIds.RawSilk, 5));
        ReelView Reel() => DyeWorks.Reel(s.Client.Displays.GetValueOrDefault(reel));
        await Until(() => Reel().Stop == ReelStop.None, 5, "Haspel bereit");
        await FurnishShot(s, Eye(-1.6, 2.6, 8.9), Eye(-2.1, 1.4, 6.5), "haspel", 46, 0.5);
        float before = s.DyeWorksView.AngleOf(reel);
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < 60 && Reel().Silk.Count < 6; i++)
        {
            s.Client.Grind(reel);
            if (i % 10 == 0) server.DyeingForTest(kettle, c => c.Temperature = 99);
            await Seconds(0.2);
        }
        if (Reel().Silk.Count < 6) Fail($"die Haspel wickelt nicht: {Reel()}");
        if (Math.Abs(s.DyeWorksView.AngleOf(reel) - before) < 1) Fail("das Rad dreht sich nicht");
        await FurnishShot(s, Eye(-4.4, 2.3, 8.4), Eye(-2.3, 1.4, 6.5), "haspel_2", 46, 0.1);
        await FurnishShot(s, Eye(4.9, 1.5, 8), Eye(3.5, 0.5, 6.5), "haspel_leer", 46, 0.2);
        // Maulbeerbaum
        foreach (var (x, stage) in ((int, FruitStage)[])[(-6, FruitStage.Ripe), (0, FruitStage.Dormant), (6, FruitStage.Blossom)]) server.StandFruitTreeForTest(At(x, 0, -4), FruitKind.Mulberry, stage);
        await Until(() => FruitTrees.IsTrunk(s.Client.World.GetBlock(At(-6, 0, -4))), 8, "der Baum steht");
        await RuinsSettle(s);
        await FurnishShot(s, Eye(0, 3.6, 7), Eye(0, 2, -4), "maulbeerbaeume", 70, 1);
        await FurnishShot(s, Eye(-3.6, 2.6, -0.6), Eye(-5.5, 2.2, -3.5), "maulbeerbaum_reif", 50, 0.4);
        server.AirTemperatureForTest = null;
    }

    private async Task DyeSoap(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 10);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        await RuinsStand(s, Eye(0.5, 0.01, 8.5));
        var l = new List<(BlockPos, ushort)>();
        for (int x = -8; x <= 8; x++) for (int z = -4; z <= 6; z++) l.Add((At(x, -1, z), BlockIds.PinePlanks));
        for (int k = 0; k < 6; k++) l.Add((At(k * 2 - 6, 0, 3), DyeingIds.Mould));
        for (int x = -7; x <= 7; x++) for (int up = 0; up < 3; up++) l.Add((At(x, up, -2), BlockIds.PinePlanks));
        for (int k = 0; k < 7; k++) l.Add((At(k * 2 - 6, 1, -1), (ushort)(DyeingIds.Curtain + k * 2 * 8 + 2 + (k % 2 == 0 ? 0 : 4))));
        for (int k = 0; k < 8; k++) l.Add((At(k * 2 - 7, 0, 0), (ushort)(DyeingIds.Cushion + k * 2)));
        l.Add((At(6, 0, 5), BlockIds.Campfire)); l.Add((At(6, 1, 5), DyeingIds.Kettle));
        await DyeSet(s, l, "Seife und Seide im Haus");
        for (int k = 0; k < 6; k++)
        {
            var (stage, scent) = ((MouldStage, int)[])[(MouldStage.Empty, 0), (MouldStage.Poured, 0), (MouldStage.Firm, 1), (MouldStage.Cut, 1), (MouldStage.Ripe, 2), (MouldStage.Ripe, 3)] is var all ? all[k] : default;
            server.DyeingForTest(At(k * 2 - 6, 0, 3), c =>
            {
                (c.Setting, c.Setting2, c.Progress, c.Timer) = ((int)stage, scent, 0.5, 0);
                c.Slots[0] = stage >= MouldStage.Cut ? Ware(DyeingIds.FreshSoap + scent, SoapWorks.Bars) : ItemStack.Empty;
            });
        }
        server.DyeingForTest(At(6, 1, 5), c => (c.Setting, c.Temperature) = (Brew(KettleBrew.Soap).Pack(), 80));
        await Seconds(1);
        await FurnishShot(s, Eye(0, 2.2, 6), Eye(0, 0.3, 3), "seifenformen", 72, 0.8);
        for (int k = 0; k < 6; k++) await FurnishShot(s, Eye(k * 2 - 5.3, 1, 4.6), Eye(k * 2 - 5.5, 0.15, 3.5), $"form_{k}", 42, 0.3);
        await FurnishShot(s, Eye(7.2, 2.9, 6.9), Eye(6.5, 1.45, 5.5), "seifenmasse", 46, 0.3);
        await FurnishShot(s, Eye(0.5, 1.8, 6.5), Eye(0.5, 1, -1), "vorhaenge", 78, 0.5);
        await FurnishShot(s, Eye(-2.4, 1.5, 2), Eye(-2.5, 1.2, -1), "vorhang_nah", 56, 0.3);
        await FurnishShot(s, Eye(-2, 1.3, 1.8), Eye(-2, 0.2, 0.4), "kissen_nah", 50, 0.3);
        // Waschen am Wasser
        server.SetBlocks((At(0, -1, 5), BlockIds.Water));
        await RuinsStand(s, Eye(0.5, 0.01, 6.6));
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, Ware(DyeingIds.Soap + 1));
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        s.Client.SendContent(new SoapMsg(At(0, -1, 5)));
        await Until(() => s.Client.Stats is { Washed: > 10 }, 4, "frisch gewaschen");
        s.Hud.Visible = true;
        await Seconds(1);
        Shot("frisch_gewaschen");
    }

    private async Task DyeFields(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 9);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        await RuinsStand(s, Eye(0.5, 0.01, 8.5));
        var l = new List<(BlockPos, ushort)>();
        for (int k = 0; k < 15; k++)
        {
            int x = k % 5 * 2 - 4, z = k / 5 * 2 - 2;
            l.Add((At(x, -1, z), BlockIds.Farmland));
            l.Add((At(x, 0, z), (ushort)(DyeingIds.Madder0 + k / 5 * 10 + k % 5)));
        }
        await DyeSet(s, l, "Färbepflanzen");
        await FurnishShot(s, Eye(0.5, 3.4, 5), Eye(0.5, 0.2, 0), "feld", 62, 0.6);
        for (int k = 0; k < 3; k++)
        {
            await FurnishShot(s, Eye(3.2, 0.9, k * 2 - 0.3), Eye(3.6, 0.35, k * 2 - 1.5), $"pflanze_{k}_fast_reif", 50, 0.3);
            await FurnishShot(s, Eye(4.5, 0.8, k * 2 + 0.1), Eye(4.5, 0.4, k * 2 - 1.5), $"pflanze_{k}_reif", 44, 0.3);
        }
    }

    private async Task DyeChute(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 9);
        s.Hud.Visible = false;
        server.SetArmorForTest("Probe", Garments.ShoulderSlot, DyeingIds.Parachute);
        await Until(() => s.Client.Armor[Garments.ShoulderSlot].Id == DyeingIds.Parachute, 5, "Fallschirm angelegt");
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 0.5));
        if (s.Player.View == CameraView.First) s.Player.CycleView();
        await Seconds(0.8);
        Shot("gepackt");
        server.SetHealthForTest("Probe", 15);
        s.Client.SendChat(FormattableString.Invariant($"/tp {cx + 0.5} {g + 55} {cz + 0.5}"));
        await Until(() => s.Player.Body.Position.Y > g + 35, 10, "hoch oben");
        await Until(() => s.Player.Body.Velocity.Y < -8, 5, "fällt");
        s.Player.ProbeInput = new Selfcraft.Core.Physics.MoveInput(0, 0, true, false, false);
        await Until(() => s.Player.Body is { Gliding: true, Parachute: true }, 3, "der Schirm öffnet sich");
        s.Player.ProbeInput = new Selfcraft.Core.Physics.MoveInput(0, 0, false, false, false);
        await Seconds(1.5);
        double down = s.Player.Body.Velocity.Y;
        Note($"Fallschirm: sinkt mit {-down:0.0} Blöcken je Sekunde");
        if (Math.Abs(down + ParachuteFlight.Sink) > 0.5) Fail($"sinkt mit {down}");
        Shot("schirm_hinten");
        await Seconds(1);
        s.Player.CycleView();
        await Seconds(0.6);
        Shot("schirm_vorn");
        s.Player.CycleView();
        s.Player.Body.Pitch = 1.1;
        await Seconds(0.5);
        Shot("schirm_von_unten");
        await Until(() => !s.Player.Body.Gliding, 40, "gelandet");
        await Seconds(0.8);
        if (server.HealthForTest("Probe") < 14.5f) Fail($"die Landung tat weh: {server.HealthForTest("Probe")}");
        s.Player.ProbeInput = null;
        server.SetArmorForTest("Probe", Garments.ShoulderSlot, 0);
    }

    private async Task DyeThings(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 8);
        var size = s.GetWindow().Size;
        s.Hud.Visible = true;
        var items = ItemCatalog.Listed.Select(d => d.Id).Where(i => DyeingIds.Is(i) || DyeingIds.IsItem(i)).ToList();
        for (int page = 0; page * 22 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 22).Take(22).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i < 10 ? i : i + 4, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Count + (part.Count > 10 ? 3 : -1)].Id == part[^1], 5, $"{ItemRegistry.Get(part[^1]).Key} im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        ushort[] hands = [DyeingIds.Kettle, DyeingIds.Vat, DyeingIds.Line, DyeingIds.Tray, DyeingIds.Reel, DyeingIds.Mould, DyeingIds.Madder, DyeingIds.WoadLeaves, DyeingIds.Weld, DyeingIds.WalnutHusk,
            DyeingIds.OnionSkin, DyeingIds.WoadBall, DyeingIds.MulberryLeaves, DyeingIds.SilkEggs, DyeingIds.Cocoon, DyeingIds.RawSilk, DyeingIds.SilkThread, DyeingIds.SilkCloth, DyeingIds.MulberryFruit,
            DyeingIds.BucketLye, DyeingIds.BucketSoap, DyeingIds.Soda, DyeingIds.Soap + 1, DyeingIds.LinenOf(Shades.DarkRed), DyeingIds.Parachute, DyeingIds.Curtain, DyeingIds.Cushion, DyeingIds.MadderSeeds];
        foreach (ushort id in hands)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.6);
            Shot($"hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < hands.Length; i++) server.DropItemForTest(new Vec3d(cx - 3.4 + i % 8, g + 1.4, cz + i / 8 * 1.1), new ItemStack(hands[i], 1));
        await Seconds(1.5);
        s.Hud.Visible = false;
        await FurnishShot(s, new Vec3d(cx + 0.3, g + 3.6, cz + 5.2), new Vec3d(cx + 0.3, g + 1, cz + 1.5), "am_boden", 58);

        // Anschauen bei 1280 × 720: Name, Zustand, Tasten
        s.Hud.Visible = true;
        var at = new BlockPos(cx, g + 1, cz + 5);
        await DyeSet(s, [(at, BlockIds.Campfire), (at.Offset(0, 1, 0), DyeingIds.Kettle), (at.Offset(2, 0, 0), DyeingIds.Vat), (at.Offset(4, 0, 0), DyeingIds.Tray), (at.Offset(-2, 0, 0), DyeingIds.Mould)], "zum Anschauen");
        server.LightCampfireForTest(at);
        server.DyeingForTest(at.Offset(0, 1, 0), c => (c.Setting, c.Slots[0], c.Temperature) = (Brew(KettleBrew.Dye, DyePlant.Madder, 1).Pack(), DyeGoods.Colored(Ware(ItemIds.Linen, 4), Shades.Pink), 90));
        server.DyeingForTest(at.Offset(2, 0, 0), c => c.Setting = new WoadVat.State { Liters = WoadVat.Liters, Balls = 1 }.Pack());
        s.GetWindow().Size = new Vector2I(1280, 720);
        foreach (var (dx, up, name, held) in ((int, double, string, ItemStack)[])[(0, 1.4, "kessel", Ware(ChemistryAlum)), (2, 0.5, "kuepe", Ware(DyeingIds.WoadBall, 2)), (4, 0.6, "gestell", Ware(DyeingIds.SilkEggs, 2)), (-2, 0.2, "form", ItemStack.Empty)])
        {
            server.ClearInventoryForTest("Probe");
            if (!held.IsEmpty) server.SetSlotForTest("Probe", 0, held);
            var feet = new Vec3d(cx + dx + 0.5, g + 1.01, cz + 7.6);
            await RuinsStand(s, feet);
            LookFrom(s, feet, new Vec3d(cx + dx + 0.5, g + 1 + up, cz + 5.5));
            await Seconds(1.2);
            Shot($"ansehen_{name}_1280");
        }
        foreach (string page in (string[])["guide:pflanzenfarben", "guide:seide", "guide:seife"])
        {
            s.OpenLexicon(page);
            await Seconds(1.5);
            Shot($"lexikon_{page[6..]}");
        }
        s.CloseLexicon(); // sonst liegt es vor allen Bildern der folgenden Schritte
        s.SetInventoryOpen(false);
        s.GetWindow().Size = size;
    }

    private const ushort ChemistryAlum = Selfcraft.Core.Content.Chemistry.ChemistryItems.Alum;
}
