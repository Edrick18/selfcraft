using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Maßstab für das Aussehen der Bauten: ein Fachwerkhaus mit Bruchsteinsockel, Strohdach und Ziegelkamin samt eingerichteter Stube, daneben eine
/// Werkstatt aus Brettern unter Schindeln. <c>BuildHouse</c> zeigt Haus und Stube bei Tag, Abend, Nacht und Regen (<c>bau_*.png</c>),
/// <c>BuildPanels</c> Mauern und Bretter in großen Tafeln, <c>BuildHand</c> die eigene Hand leer, mit Ärmeln und mit Baustoffen.
/// </summary>
public sealed partial class Probe
{
    private async Task BuildHouse(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var b = new Dictionary<BlockPos, ushort>();
        void Box(int x0, int x1, int y0, int y1, int z0, int z1, ushort id)
        {
            for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++) b[P(x, y, z)] = id;
        }
        void Ring(int x0, int x1, int y, int z0, int z1, Func<int, int, ushort> id)
        {
            for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                if (x == x0 || x == x1 || z == z0 || z == z1) b[P(x, y, z)] = id(x, z);
        }
        void Saddle(RoofKind k, int x0, int x1, int y, int z0, int z1, int gableWest, int gableEast, Func<int, int, ushort> gable)
        {
            for (; z0 <= z1; z0++, z1--, y++)
            {
                for (int x = x0; x <= x1; x++)
                    if (z0 == z1) b[P(x, y, z0)] = Roofs.Ridge(k, 0);
                    else (b[P(x, y, z0)], b[P(x, y, z1)]) = (Roofs.Slope(k, 2), Roofs.Slope(k, 0));
                for (int z = z0 + 1; z < z1; z++) b[P(gableWest, y, z)] = b[P(gableEast, y, z)] = gable(y, z);
            }
        }

        // ---------------- Fachwerkhaus: Bruchsteinsockel, zwei Lagen Fachwerk, Balkenkranz, Strohdach mit Überstand ----------------
        const int w0 = -8, w1 = 3, n0 = -13, n1 = -5;
        ushort stone = StoneWalls.Cobble(1), white = Masonry.Timber(Dye.White), left = Masonry.Timber(Dye.White, TimberPattern.BraceLeft), right = Masonry.Timber(Dye.White, TimberPattern.BraceRight);
        Box(w0, w1, -1, -1, n0, n1, BlockIds.Planks);
        Ring(w0, w1, 0, n0, n1, (_, _) => stone);
        for (int y = 1; y <= 2; y++) Ring(w0, w1, y, n0, n1, (x, z) => x == w0 + 1 || z == n0 + 1 ? right : x == w1 - 1 || z == n1 - 1 ? left : white);
        Ring(w0, w1, 3, n0, n1, (x, z) => TimberworkPack.TimberId(0, 1, z == n0 || z == n1 ? 1 : 2));
        Saddle(RoofKind.Thatch, w0 - 1, w1 + 1, 3, n0 - 1, n1 + 1, w0, w1, (y, z) => y == 5 && z == -9 ? (ushort)(Glazing.Lattice + 1) : white);
        // Tür und Fenster
        b[P(1, 0, n1)] = Doors.Make(BlockIds.WoodDoor, 2, false, false);
        b[P(1, 1, n1)] = Doors.Make(BlockIds.WoodDoor, 2, false, true);
        foreach (int x in (int[])[-6, -5, -2, -1]) b[P(x, 1, n1)] = b[P(x, 2, n1)] = Glazing.Lattice;
        foreach (int z in (int[])[-10, -9]) b[P(w1, 1, z)] = b[P(w1, 2, z)] = Glazing.Lattice + 1;
        foreach (int z in (int[])[-9, -8]) b[P(w0, 1, z)] = b[P(w0, 2, z)] = Glazing.Lattice + 1;
        // Kamin an der Nordwand, der Schornstein geht durchs Dach
        Box(-4, -2, 0, 3, n0 + 1, n0 + 1, BlockIds.BrickWall);
        Box(-4, -4, 0, 1, n0 + 1, n0 + 1, stone);
        Box(-2, -2, 0, 1, n0 + 1, n0 + 1, stone);
        b[P(-3, 0, n0 + 1)] = HouseId(HousePart.Fireplace, 0, 0);
        ushort flue = Shapes.Of(Shapes.Chimney(Shapes.ChimneyMaterials[0]), BlockIds.BrickWall);
        for (int y = 1; y <= 9; y++) b[P(-3, y, n0 + 1)] = flue;
        // Gebälk: Deckenbalken über die Tiefe, einer längs darunter mit Pfosten und Streben
        foreach (int x in (int[])[-6, 0]) for (int z = n0 + 1; z < n1; z++) b[P(x, 3, z)] = TimberworkPack.BeamId(0, TimberworkPack.BeamZ);
        for (int x = w0 + 1; x < w1; x++) b[P(x, 4, -9)] = TimberworkPack.BeamId(0, TimberworkPack.BeamX);
        for (int y = 0; y <= 3; y++) b[P(0, y, -9)] = TimberworkPack.BeamId(0, TimberworkPack.Post);
        // Einrichtung
        foreach (int x in (int[])[-5, -4]) b[P(x, 0, -8)] = Furniture.WoodTable;
        b[P(-4, 1, -8)] = BlockIds.Torch;
        b[P(-6, 0, -8)] = (ushort)(Furniture.Chair + 3);
        b[P(-3, 0, -8)] = (ushort)(Furniture.Chair + 1);
        for (int z = -12; z <= -10; z++) for (int y = 1; y <= 2; y++) b[P(w0 + 1, y, z)] = (ushort)(Shelves.Board + 3);
        b[P(w0 + 1, 0, -12)] = 324;
        b[P(w0 + 1, 0, -11)] = BlockIds.Chest;
        b[P(2, 0, -12)] = 324;
        b[P(1, 0, -12)] = (ushort)(Shelves.Cupboard);
        var rug = Carpets.All.First(c => c.Key == "carpet_large_red");
        foreach (var c in Carpets.Group(P(-3, 0, -11), Carpets.Make(rug, 0, 0, 0))) b[c.Pos] = c.Id;

        // ---------------- Werkstatt: Bretterwände zwischen Stämmen auf Trockenmauer, Schindeldach ----------------
        Box(7, 14, -1, -1, -13, -6, StoneWalls.Cobble(4));
        for (int y = 0; y <= 3; y++)
        {
            int up = y;
            Ring(7, 14, y, -13, -7, (x, z) => x is 7 or 14 && z is -13 or -7 ? BlockIds.LogPlaced : up == 0 ? StoneWalls.Dry(4) : BlockIds.PinePlanks);
        }
        Saddle(RoofKind.Shingle, 6, 15, 3, -14, -6, 7, 14, (_, _) => BlockIds.PinePlanks);
        for (int x = 10; x <= 11; x++) for (int y = 0; y <= 2; y++) b[P(x, y, -7)] = BlockIds.Air;
        b[P(8, 1, -7)] = b[P(13, 1, -7)] = Glazing.Lattice;
        // Weg, Ziegelmauer mit Quaderpfosten und alte Mauer davor
        for (int z = -4; z <= 8; z++) for (int x = 0; x <= 2; x++) b[P(x, -1, z)] = StoneWalls.Fan(StoneWalls.Mixed);
        Box(-15, -11, 0, 2, -6, -6, BlockIds.BrickWall);
        Box(-15, -11, 3, 3, -6, -6, StoneWalls.Cobble(1));
        Box(-16, -16, 0, 3, -6, -6, Masonry.Ashlar(1));

        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => b.All(p => s.Client.World.GetBlock(p.Key) == p.Value || p.Value == BlockIds.Torch), 15, "Haus steht");
        server.PutInContainerForTest(P(-3, 0, n0 + 1), ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 16));
        await Seconds(1);
        server.LightForTest(P(-3, 0, n0 + 1));
        s.Hud.Visible = false;
        await HandTo(s, 0, ItemStack.Empty);

        async Task Outside(string when)
        {
            await HighShot(s, $"bau_haus_{when}", V(7, 2, 7), V(-1.5, 3, -8), 1.5);
            await BuildingShot(s, $"bau_wand_{when}", V(-3.5, 0, 0.6), V(-4.5, 1.9, -5), 1);
        }
        async Task Inside(string when)
        {
            await BuildingShot(s, $"bau_stube_{when}", V(1.6, 0, -6.4), V(-5.2, 1.5, -11.4), 1.5);
            await BuildingShot(s, $"bau_kamin_{when}", V(-1.4, 0, -8), V(-3.4, 1.7, -12), 1);
        }
        await Outside("tag");
        await HighShot(s, "bau_werkstatt_tag", V(10, 1, 3), V(10.5, 2, -8), 1);
        await BuildingShot(s, "bau_bretter_tag", V(12.3, 0, -3.6), V(12.6, 1.8, -7), 1);
        await BuildingShot(s, "bau_mauer_tag", V(-12.4, 0, -2.4), V(-13, 1.7, -6), 1);
        await BuildingShot(s, "bau_traufe_tag", V(-7, 0, -2.6), V(-5.6, 2.9, -5), 1);
        await Inside("tag");
        await BuildingShot(s, "bau_gebaelk_tag", V(-7, 0, -6), V(-1, 4.6, -10), 1);
        await BuildingShot(s, "bau_regal_tag", V(-4.4, 0, -10.4), V(-7.2, 1.2, -11), 1);
        await CornersCost(s, "stube");
        LookFrom(s, V(7, 0, 7), V(-1.5, 3, -8));
        await Seconds(1);
        await CornersCost(s, "haus");
        s.Client.SendChat("/zeit 19");
        await Seconds(2);
        await Outside("abend");
        await Inside("abend");
        s.Client.SendChat("/zeit 23");
        await Seconds(2);
        await Outside("nacht");
        await Inside("nacht");
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter regen");
        await Seconds(8);
        await Outside("regen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/monat 1");
        await Seconds(12);
        await Outside("winter");
        s.Client.SendChat("/monat 5");
        s.Hud.Visible = true;
    }

    /// <summary>Was der Raumschatten an dieser Stelle kostet und wie er aussieht, jede Stufe im selben Lauf.</summary>
    private async Task CornersCost(GameSession s, string place)
    {
        double before = GameSettings.Options[GameOptions.CornerShade];
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        try
        {
            for (int turn = 0; turn < 2; turn++)
                for (int level = 0; level <= 2; level++)
                {
                    GameSettings.Set(GameOptions.CornerShade, level);
                    await MeasureLoad(viewport, 0.6);
                    Note($"Raumschatten {level}: {await MeasureLoad(viewport, 1.5)}");
                    if (turn == 0) Shot($"bau_winkel_{place}_{level}");
                }
        }
        finally
        {
            GameSettings.Set(GameOptions.CornerShade, before);
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
    }

    /// <summary>Große Tafeln (4 × 3 Blöcke) von Brettern und Mauern, dazu dieselben im Gepäck.</summary>
    private async Task BuildPanels(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort[][] pages =
        [
            [BlockIds.Planks, BlockIds.BirchPlanks, BlockIds.PinePlanks, .. Enumerable.Range(456, 9).Select(i => (ushort)i)],
            [BlockIds.BrickWall, 16390, 16391, 16393, 361, 22, 181, 37616, 37617, 37624, 63155, 182],
            [StoneWalls.Cobble(1), StoneWalls.Cobble(5), StoneWalls.Cobble(4), StoneWalls.Cobble(3), BlockIds.DryStoneWall, StoneWalls.Dry(4), StoneWalls.Dry(3), StoneWalls.Dry(1),
                Masonry.Ashlar(1), Masonry.Ashlar(3), StoneWalls.Cracked(0), StoneWalls.Aged(5)],
        ];
        s.Hud.Visible = false;
        for (int page = 0; page < pages.Length; page++)
        {
            var b = new Dictionary<BlockPos, ushort>();
            for (int i = 0; i < pages[page].Length; i++)
                for (int x = 0; x < 4; x++) for (int y = 0; y < 3; y++) b[feet.Offset(-10 + i % 4 * 5 + x, 8 - i / 4 * 4 + y, -11)] = pages[page][i];
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => b.All(p => s.Client.World.GetBlock(p.Key) == p.Value), 12, "Tafeln stehen");
            await HighShot(s, $"bau_tafeln_{page}", V(-0.5, 4, 2), V(-0.5, 5.4, -11), 1.5);
            await BuildingShot(s, $"bau_tafeln_{page}_nah", V(-0.5, 0, -6.6), V(-0.5, 1.7, -11), 1);
        }
        s.Hud.Visible = true;
        for (int i = 0; i < 12; i++) server.SetSlotForTest("Probe", i, i < 9 ? new ItemStack(pages[i % 3][i], 5) : ItemStack.Empty);
        await Seconds(1);
        Shot("bau_symbole");
        var window = s.GetWindow();
        var (size, scale) = (window.Size, GameSettings.Options[GameOptions.UiScale]);
        foreach (var (small, ui) in new (Vector2I, double)[] { (new(1280, 720), 1), (new(1920, 1080), 1.5) })
        {
            window.Size = small;
            GameSettings.Set(GameOptions.UiScale, ui);
            await Seconds(1);
            Shot($"bau_symbole_{small.X}x{small.Y}");
        }
        window.Size = size;
        GameSettings.Set(GameOptions.UiScale, scale);
        await Seconds(0.5);
    }

    private async Task BuildHand(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        s.Hud.Visible = false;
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X + 0.5, feet.Y + 1, feet.Z - 8));
        async Task Hand(string name, ushort id)
        {
            await HandTo(s, 0, id == 0 ? ItemStack.Empty : new ItemStack(id, 4));
            await Seconds(0.4);
            Shot("hand_" + name);
        }
        await Hand("leer", 0);
        await Hand("bretter", BlockIds.Planks);
        await Hand("ziegel", BlockIds.BrickWall);
        await Hand("bruchstein", StoneWalls.Cobble(1));
        await Hand("beil", ItemIds.FlintAxe);
        foreach (var (name, id) in new[] { ("leinen", ItemIds.LinenShirt), ("fell", ItemIds.FurCoat) })
        {
            server.SetArmorForTest("Probe", ArmorRules.SlotOf(id), id);
            await Seconds(0.6);
            await Hand(name, 0);
            server.SetArmorForTest("Probe", ArmorRules.SlotOf(id), 0);
        }
        s.Client.SendChat("/zeit 23");
        await Seconds(2);
        await Hand("nacht", 0);
        await Hand("fackel", BlockIds.Torch);
        s.Client.SendChat("/zeit 11");
        s.Hud.Visible = true;
    }
}
