using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Die Info-Tafel (Schritt „InfoBoardLook“): draußen, im Keller, in der geheizten Stube, unter Glas und in der Kälte, in allen vier Ecken, neben kleiner Karte,
/// Chat, Leisten und Erznotiz, in kleinem und großem Fenster. Bei jedem Bild wird geprüft, dass die Tafel nichts davon verdeckt.
/// </summary>
public partial class Probe
{
    private async Task InfoBoardLook(GameSession s)
    {
        var server = s.Server!;
        var window = GetWindow();
        var whole = window.Size;
        Vector2I[] sizes = [new(1024, 600), new(1920, 1080)];
        s.SetInventoryOpen(false);
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        var feet = s.Player.WorldPosition.ToBlockPos();
        var o = feet.Offset(-2, 0, -2); // Ecke des Raums, der Spieler steht in seiner Mitte

        (BlockPos, ushort)[] Box(ushort wall, ushort roof, params (BlockPos Pos, ushort Id)[] inside)
        {
            var list = new System.Collections.Generic.Dictionary<BlockPos, ushort>();
            for (int y = -1; y <= 3; y++)
            for (int z = -1; z <= 5; z++)
            for (int x = -1; x <= 5; x++)
                list[o.Offset(x, y, z)] = y == 3 ? roof : x is < 0 or 5 || z is < 0 or 5 || y < 0 ? wall : BlockIds.Air;
            foreach (var (pos, id) in inside) list[pos] = id;
            return [.. list.Select(p => (p.Key, p.Value))];
        }

        void Free(string what)
        {
            var (board, _) = s.Hud.PlacesForTest();
            var screen = s.GetViewport().GetVisibleRect();
            if (!board.HasArea()) { Fail($"{what}: keine Tafel"); return; }
            if (!screen.Encloses(board)) Fail($"{what}: Die Tafel ({board}) ragt aus dem Bild ({screen.Size})");
            foreach (var (name, place) in s.Hud.CrowdForTest())
                if (place.Intersects(board)) Fail($"{what}: Die Tafel ({board}) verdeckt: {name} ({place})");
            if (s.MiniMap.Place.HasArea() && s.MiniMap.Place.Intersects(board)) Fail($"{what}: Die Tafel ({board}) verdeckt die kleine Karte ({s.MiniMap.Place})");
            Note($"{what}: {board} auf {screen.Size}: {s.Hud.BoardText.Replace('\n', ';')}");
        }

        void Talk()
        {
            s.Hud.AddChat(ChatKind.System, "Birk ist der Welt beigetreten.");
            s.Hud.AddChat(ChatKind.Player, "Birk: Am Fluss liegt Feuerstein, ich nehme den Karren mit.");
            s.Hud.AddChat(ChatKind.Player, "Probe: Gut.");
        }

        async Task Both(string name)
        {
            foreach (var size in sizes)
            {
                window.Size = size;
                Talk();
                await Seconds(0.8);
                Free($"{name} {size.X}");
                Shot($"tafel_{name}_{size.X}");
            }
        }

        async Task Stand()
        {
            s.Client.SendChat(FormattableString.Invariant($"/tp {feet.X + 0.5} {feet.Y} {feet.Z + 0.5}"));
            await Seconds(0.5);
        }

        async Task Says(string what, string need)
        {
            await Until(() => s.Hud.BoardText.Contains(need), 60, what);
            await Seconds(0.6);
        }

        // ---------------- draußen ----------------
        await Stand();
        s.Player.Body.Pitch = -0.55;
        await Says("draußen", "Draußen");
        await Both("draussen");

        // ---------------- Keller: ringsum Stein ----------------
        server.AirTemperatureForTest = 22;
        server.SetBlocks(Box(BlockIds.Granite, BlockIds.Granite, (o, BlockIds.Torch), (o.Offset(4, 0, 0), BlockIds.Torch)));
        await Stand();
        await Says("Keller", "Keller");
        await Both("keller");

        // ---------------- Stube aus Holz mit Feuer ----------------
        server.AirTemperatureForTest = 4;
        server.SetBlocks(Box(BlockIds.Planks, BlockIds.Planks, (o, BlockIds.Campfire), (o.Offset(4, 0, 0), BlockIds.Torch), (o.Offset(0, 0, 4), BlockIds.Torch)));
        await Stand();
        server.LightCampfireForTest(o);
        await Until(() => s.Client.Stats is { Place: RoomKind.Room, Outside: 4 } st && st.Inside == st.Temperature && st.Inside > 6.5f, 90, "die Stube wird warm");
        s.Player.Body.Yaw = System.Math.PI / 4; // zum Feuer
        await Seconds(0.6);
        await Both("stube");

        // ---------------- unter Glas ----------------
        server.AirTemperatureForTest = 8;
        server.SetBlocks(Box(BlockIds.Planks, Glazing.Block));
        await Stand();
        await Says("Gewächshaus", "Gewächshaus");
        await Seconds(2);
        await Both("gewaechshaus");

        // ---------------- Frost und Niederschlag ----------------
        server.SetBlocks([.. Box(BlockIds.Air, BlockIds.Air).Where(b => b.Item1.Y >= feet.Y)]);
        server.AirTemperatureForTest = -14;
        s.Client.SendChat("/wetter regen");
        await Stand();
        s.Player.Body.Pitch = -0.2;
        await Says("Kälte", "Körper");
        await Both("kalt");

        // ---------------- die anderen Ecken ----------------
        server.AirTemperatureForTest = null;
        s.Client.SendChat("/wetter klar");
        s.Player.Body.Pitch = -0.55;
        await Seconds(1.5);
        (int Corner, string Name)[] corners = [(GameOptions.TopLeft, "oben_links"), (GameOptions.BottomRight, "unten_rechts"), (GameOptions.BottomLeft, "unten_links")];
        foreach (var (corner, name) in corners)
        {
            GameSettings.Set(GameOptions.InfoCorner, corner);
            await Both(name);
            window.Size = sizes[0];
            s.Hud.DebugVisible = true;
            s.Hud.OpenChat("");
            Talk();
            await Seconds(0.8);
            Free($"{name} mit F3 und Chat");
            Shot($"tafel_{name}_chat_1024");
            s.Hud.CloseChat();
            s.Hud.DebugVisible = false;
        }

        // Zettel zum Geologenhammer unter der Tafel oben links
        GameSettings.Set(GameOptions.InfoCorner, GameOptions.TopLeft);
        await Seconds(0.8);
        s.SetProcess(false);
        s.OreNote.Show(new HammerStateMsg([feet, feet.Offset(9, 0, 0), feet.Offset(0, 0, 9)], false, [3, 0, 2, 0, 1]));
        s.OreNote.Visible = true; // sonst blendet ihn erst der Hammer in der Hand ein
        await Seconds(0.6);
        Free("oben links mit Erznotiz");
        Shot("tafel_erznotiz_1024");
        s.OreNote.Visible = false;
        s.SetProcess(true);
        GameSettings.Set(GameOptions.InfoCorner, GameOptions.TopRight);

        // ---------------- kleine Karte, Fenster, Taste, Einstellungen ----------------
        MapKeyPress(Key.F6);
        await Until(() => s.MiniMap.Place.HasArea(), 5, "F6 zeigt die kleine Karte");
        await Both("karte");
        // Die größte Karte im kleinen Fenster, dazu die längste Tafel: Darunter ist kein Platz mehr
        GameSettings.MiniMapSize = Selfcraft.Core.Maps.MapRules.MaxMiniSize;
        server.AirTemperatureForTest = -14;
        window.Size = sizes[0];
        await Says("Kälte neben der großen Karte", "Körper");
        Talk();
        await Seconds(0.8);
        Free("große Karte und Kälte");
        Shot("tafel_karte_gross_1024");
        server.AirTemperatureForTest = null;
        GameSettings.MiniMapSize = Selfcraft.Core.Maps.MapRules.StartMiniSize;
        MapKeyPress(Key.F6);
        window.Size = sizes[0];
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("tafel_inventar_1024");
        s.SetInventoryOpen(false);
        await Seconds(0.5);

        MapKeyPress(Key.I);
        await Until(() => s.Hud.BoardText.Length == 0, 3, "I blendet die Tafel aus");
        Shot("tafel_aus_1024");
        MapKeyPress(Key.I);
        await Until(() => s.Hud.BoardText.Length > 0, 3, "I blendet sie wieder ein");

        s.SetPaused(true);
        var screen = s.Pause.OpenSettings();
        await Seconds(0.8);
        screen.ShowTab(OptionTab.Display);
        await Frame();
        screen.Scroll.EnsureControlVisible(screen.Row(GameOptions.InfoCorner));
        await Seconds(0.6);
        Shot("tafel_einstellungen_1024");
        MapKeyPress(Key.Escape);
        await Seconds(0.3);
        s.SetPaused(false);
        window.Size = whole;
        await Seconds(0.5);
    }
}
