using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Farbe und Licht im Vergleich: feste Stellen der Probewelt ohne Bauten anderer Schritte und ohne Anzeigen, damit sich zwei Läufe Bildpunkt für Bildpunkt messen
/// lassen. <c>DayLook</c>: Landschaften am Tag, morgens, abends, nachts, im Herbst und im Winter. <c>FireLook</c>: Höhle, Haus und Wiese im Feuerschein.
/// <c>LookCost</c>: Zeit je Bild an diesen Stellen. <c>RainLook</c>: trübes Wetter, Regen, Schnee, nasser Boden. <c>WaterLook</c>: Flüsse, Seen, Meer, fließendes und fallendes Wasser.
/// </summary>
public partial class Probe
{
    private readonly record struct LookSpot(string Name, Vec3d At, double Yaw, double Pitch);

    private static readonly LookSpot[] DaySpots =
    [
        new("wiese", new(511927.5, 128.2, 512030.5), 2.4 + Math.PI, -0.1),
        new("berge", new(512125.5, 131.2, 512002.5), 0.79, 0.08),
        new("blumen", new(512101.5, 141.2, 512072.5), 0.79, -0.2),
        new("lichtung", new(512400.5, 131.2, 513180.5), 1.1781, -0.05),
        new("waldboden", new(511799.5, 128.2, 512053.5), 0.3927, -0.02),
        new("waldtal", new(511103.5, 156.2, 512434.5), 4.7124, -0.32),
        new("waldrand", new(511238.5, 135.2, 512339.5), 0.3927, -0.02),
        new("steppe", new(511447.5, 128.2, 515053.5), 0.6, -0.12),
        new("regenwald", new(510167.5, 134.2, 527053.5), 0.6, -0.12),
        new("tundra", new(514135.5, 131.2, 495053.5), 0.6, -0.12),
    ];

    private static readonly LookSpot Lake = new("see", new(514374.5, 130.2, 511834.5), 0.5236, -0.12), Cave = new("hoehle", new(512121.5, 78.1, 512052.5), 0, -0.15);

    private async Task Look(GameSession s, LookSpot spot, string name)
    {
        await ReachFar(s, spot.At);
        await Seconds(0.5);
        await FarShot(s, name, spot.Yaw, spot.Pitch);
    }

    private async Task DayLook(GameSession s)
    {
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.Client.SendChat("/zeit 11");
        foreach (var spot in DaySpots) await Look(s, spot, "tag_" + spot.Name);
        LookSpot meadow = DaySpots[0], valley = DaySpots[5], hill = DaySpots[2];
        // gegen die Sonne und mit ihr: morgens im Osten, mittags im Süden, abends im Westen
        foreach (var (hour, yaw, pitch, name) in new[] { (8.5, -Math.PI / 2, 0.15, "vormittag_sonne"), (8.5, Math.PI / 2, -0.05, "vormittag_ruecken"), (12.0, Math.PI, 0.35, "mittag_sonne"),
            (17.0, Math.PI / 2, 0.1, "nachmittag_sonne"), (17.9, Math.PI / 2, 0.05, "abendrot"), (18.6, Math.PI / 2, 0.1, "blaue_stunde"), (23.0, 2.4 + Math.PI, -0.05, "nacht"), (5.9, -Math.PI / 2, 0.05, "morgenrot") })
        {
            s.Client.SendChat($"/zeit {hour}".Replace(',', '.'));
            await Seconds(1.5);
            await Look(s, hill with { Yaw = yaw, Pitch = pitch }, "zeit_" + name);
            if (name is "nachmittag_sonne" or "nacht" or "morgenrot") await Look(s, valley, "zeit_" + name + "_waldtal");
        }
        s.Client.SendChat("/zeit 11");
        foreach (var (month, name) in new[] { (10, "herbst"), (1, "winter") })
        {
            s.Client.SendChat($"/monat {month}");
            await Seconds(12);
            foreach (var spot in new[] { valley, meadow }) await Look(s, spot, $"{name}_{spot.Name}");
        }
        s.Client.SendChat("/monat 5");
        s.Client.SendChat("/zeit 11");
        await Seconds(1);
        await ReachPlace(s, home);
    }

    private async Task HoldTorch(GameSession s, bool on)
    {
        int Slot() => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == BlockIds.Torch);
        if (on && Slot() < 0) s.Client.SendChat("/gib torch 1");
        if (on) await Until(() => Slot() >= 0, 3, "Fackel im Inventar");
        s.Client.SelectSlot(on ? Slot() : Slot() == 0 ? 1 : 0);
        await Until(() => s.Player.HeldShown == BlockIds.Torch == on, 3, on ? "Fackel in der Hand" : "Fackel weggesteckt");
    }

    private async Task FireLook(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        var feet = home.ToBlockPos();
        ClearDay(s);
        // Ein Haus aus vier Stoffen: Dielen, Lehmziegel, Bruchstein und Balken, darin eine Fackel an der Seite, eine Tür nach Süden
        BlockPos At(int x, int y, int z) => feet.Offset(x + 6, y, z - 4);
        var house = new List<(BlockPos, ushort)>();
        for (int x = 0; x <= 9; x++)
        for (int z = 0; z <= 9; z++)
        for (int y = -1; y <= 5; y++)
        {
            bool corner = x is 0 or 9 && z is 0 or 9, wall = x is 0 or 9 || z is 0 or 9;
            ushort id = y is -1 or 5 ? BlockIds.Planks : corner ? BlockIds.Log : x == 0 ? BlockIds.Planks : x == 9 ? BlockIds.Limestone : z == 0 ? BlockIds.BrickWall : wall ? BlockIds.Granite : BlockIds.Air;
            if (x == 0 && z == 5 && y is 0 or 1 && x == 0 && z == 5) id = BlockIds.Air;
            house.Add((At(x, y, z), id));
        }
        house.Add((At(7, 0, 2), BlockIds.Torch));
        house.Add((At(2, 0, 7), BlockIds.Torch));
        server.SetBlocks([.. house]);
        await Until(() => s.Client.World.GetBlock(At(2, 0, 7)) == BlockIds.Torch, 5, "Haus steht");
        LookSpot room = new("haus", new Vec3d(At(2, 0, 8).X + 0.3, feet.Y + 0.1, At(2, 0, 8).Z + 0.3), -Math.PI / 4, -0.05), outside = new("vor_haus", new Vec3d(feet.X - 1.5, feet.Y, feet.Z + 1.5), -Math.PI / 2, -0.02);
        foreach (var (hour, name) in new[] { (12, "mittag"), (23, "nacht") })
        {
            s.Client.SendChat($"/zeit {hour}");
            await Seconds(1.5);
            await Look(s, room, $"feuer_haus_{name}");
        }
        server.SetBlocks([(At(-3, 0, 3), BlockIds.Torch), (At(-3, 0, 7), BlockIds.Torch)]);
        await Look(s, outside, "feuer_vor_haus_nacht");
        await HoldTorch(s, true);
        await Look(s, DaySpots[2], "feuer_hand_wiese_nacht");
        await HoldTorch(s, false);
        s.Client.SendChat("/zeit 12");
        double yaw = -Math.PI / 4;
        await ReachPlace(s, Cave.At);
        // den längsten Gang entlang
        int longest = 0;
        var w = s.Client.World;
        for (int d = 0; d < 8; d++)
        {
            double ux = Math.Cos(d * Math.PI / 4), uz = Math.Sin(d * Math.PI / 4);
            int len = 0;
            while (len < 20 && w.GetBlock(new Vec3d(Cave.At.X + ux * (len + 1), Cave.At.Y + 1, Cave.At.Z + uz * (len + 1)).ToBlockPos()) == BlockIds.Air) len++;
            if (len > longest) (longest, yaw) = (len, Math.Atan2(-ux, -uz));
        }
        await Look(s, Cave with { Yaw = yaw }, "feuer_hoehle_dunkel");
        await HoldTorch(s, true);
        await Look(s, Cave with { Yaw = yaw }, "feuer_hoehle_hand");
        await Look(s, Cave with { Yaw = yaw + 0.9, Pitch = 0.3 }, "feuer_hoehle_hand_decke");
        await HoldTorch(s, false);
        var here = Cave.At.ToBlockPos();
        var set = new List<(BlockPos, ushort)>();
        foreach (double ahead in new[] { 3.0, Math.Max(5, longest * 0.7) })
            for (int dy = 2; dy >= -3; dy--)
            {
                var p = new Vec3d(Cave.At.X - Math.Sin(yaw) * ahead, here.Y + dy, Cave.At.Z - Math.Cos(yaw) * ahead).ToBlockPos();
                if (w.GetBlock(p) != BlockIds.Air || !BlockRegistry.IsOpaque(w.GetBlock(p.Offset(0, -1, 0)))) continue;
                set.Add((p, BlockIds.Torch));
                break;
            }
        server.SetBlocks([.. set]);
        await Seconds(2);
        await Look(s, Cave with { Yaw = yaw }, "feuer_hoehle_gesetzt");
        await ReachPlace(s, home);
    }

    private async Task RainLook(GameSession s)
    {
        var home = s.Player.WorldPosition;
        ClearDay(s);
        LookSpot meadow = DaySpots[0], valley = DaySpots[5], edge = DaySpots[6];
        foreach (var (order, seconds, name) in new[] { ("/wetter regen", 40, "regen"), ("/wetter gewitter", 12, "gewitter") })
        {
            s.Client.SendChat(order);
            await Seconds(seconds);
            Note($"{name}: Niederschlag {s.Weather.Precipitation:0.00}, Decke {s.Weather.Overcast:0.00}, Nässe {s.Weather.Wetness:0.00}");
            foreach (var spot in new[] { Lake, meadow, valley, edge, DaySpots[2] with { Name = "boden", Pitch = -0.7 } }) await Look(s, spot, $"{name}_{spot.Name}");
        }
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await Look(s, Lake, "regen_nacht_see");
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        await Seconds(16);
        await Look(s, edge, "nach_regen_waldrand");
        await ReachPlace(s, home);
    }

    /// <summary>Was ein Bild an denselben Stellen kostet, bei klarem Wetter und im Regen, und was die dunklen Bildecken davon nehmen.</summary>
    private async Task LookCost(GameSession s)
    {
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.Client.SendChat("/zeit 11");
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var corners = AllBelow(s).OfType<World.Vignette>().FirstOrDefault();
        try
        {
            foreach (string weather in new[] { "klar", "regen" })
            {
                s.Client.SendChat("/wetter " + weather);
                await Seconds(weather == "klar" ? 2 : 35);
                foreach (var spot in new[] { DaySpots[0], DaySpots[2], DaySpots[3], DaySpots[5], DaySpots[6], Lake })
                {
                    await ReachFar(s, spot.At);
                    (s.Player.Body.Yaw, s.Player.Body.Pitch) = (spot.Yaw, spot.Pitch);
                    await MeasureLoad(viewport, 1);
                    double with = 0, without = 0;
                    for (int round = 0; round < 3; round++)
                    {
                        if (corners is not null) corners.Visible = true;
                        await MeasureLoad(viewport, 0.2);
                        with += (await MeasureLoad(viewport, 1)).Gpu / 3;
                        if (corners is not null) corners.Visible = false;
                        await MeasureLoad(viewport, 0.2);
                        without += (await MeasureLoad(viewport, 1)).Gpu / 3;
                    }
                    if (corners is not null) corners.Visible = true;
                    Note($"Kosten {weather} {spot.Name}: GPU {with:0.00} ms, ohne Bildecken {without:0.00} ms; {await MeasureLoad(viewport, 1)}");
                }
            }
        }
        finally
        {
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        s.Client.SendChat("/wetter klar");
        await ReachPlace(s, home);
    }

    private async Task WaterLook(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        var feet = home.ToBlockPos();
        ClearDay(s);
        // Becken mit eins bis fünf Blöcken Tiefe, daneben ein Sockel, von dem Wasser fällt und ausläuft, und eine Wand mit breitem Fall
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        var water = new List<(BlockPos, ushort)>();
        for (int a = 3; a <= 12; a++)
        for (int sd = 4; sd <= 10; sd++)
        {
            int depth = 1 + (a - 3) / 2;
            for (int up = 0; up <= 3; up++) water.Add((At(a, sd, up), BlockIds.Air));
            for (int up = -1; up >= -depth; up--) water.Add((At(a, sd, up), BlockIds.Water));
            water.Add((At(a, sd, -depth - 1), a % 3 == 0 ? BlockIds.Gravel : BlockIds.Sand));
        }
        for (int up = 0; up <= 4; up++)
        for (int sd = -8; sd <= -4; sd++) water.Add((At(8, sd, up), BlockIds.Granite));
        for (int sd = -7; sd <= -5; sd++) water.Add((At(7, sd, 4), BlockIds.Water));
        server.SetBlocks([.. water]);
        await Seconds(8);
        foreach (var (hour, name) in new[] { (11.0, "tag"), (17.9, "abend") })
        {
            s.Client.SendChat($"/zeit {hour}".Replace(',', '.'));
            await Seconds(1.5);
            await Look(s, new("becken", new Vec3d(At(0, 7).X + 0.5, feet.Y, At(0, 7).Z + 0.5), -Math.PI / 2, -0.35), $"wasser_becken_{name}");
            await Look(s, new("fall", new Vec3d(At(1, -6).X + 0.5, feet.Y, At(1, -6).Z + 0.5), -Math.PI / 2, 0.05), $"wasser_fall_{name}");
            if (hour < 12) await Look(s, new("fall", new Vec3d(At(4, -4).X + 0.5, feet.Y, At(4, -4).Z + 0.5), -Math.PI / 2 + 0.5, 0.05), "wasser_fall_nah");
            await Look(s, Lake, $"wasser_see_{name}");
            await Look(s, Lake with { Pitch = -0.6 }, $"wasser_ufer_{name}");
            await Look(s, DaySpots[9], $"wasser_tundra_{name}");
        }
        s.Client.SendChat("/zeit 11");
        foreach (var (place, at, yaw, pitch) in MeasuredPlaces(server.Generator, home))
            if (place == "Küste") await Look(s, new("meer", at, yaw, pitch), "wasser_meer_tag");
        await Look(s, DaySpots[7], "wasser_steppe_tag");
        await ReachPlace(s, home);
    }
}
