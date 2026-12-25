using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Regeln der Welt im laufenden Spiel: schneller laufen und graben, der Todesbildschirm mit gezählten Leben und nach dem letzten.</summary>
public partial class Probe
{
    private async Task RulesLive(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var blocks = new List<(BlockPos, ushort)>();
        for (int dz = -34; dz <= 3; dz++)
        for (int dx = -2; dx <= 2; dx++)
        {
            blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
            for (int dy = 0; dy <= 3; dy++) blocks.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        server.SetBlocks([.. blocks]);
        s.Client.SendChat("/zeit 12");
        s.Client.SendChat("/wetter klar");
        await Seconds(1);

        async Task Rule(string text, Func<bool> done)
        {
            s.Client.SendChat("/regel " + text);
            await Until(done, 5, "/regel " + text);
        }

        // ---------------- Lauftempo: gemessen an der Strecke in zwei Sekunden, mit gedrückter Taste W ----------------
        void Forward(bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.W, Keycode = Key.W, Pressed = down });
        async Task<double> Pace()
        {
            s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 2.5);
            s.Player.Body.Yaw = 0;
            s.Player.Body.Pitch = -0.1;
            await Seconds(0.5);
            Forward(true);
            await Seconds(0.7);
            double from = s.Player.WorldPosition.Z;
            ulong start = Time.GetTicksUsec();
            await Seconds(2);
            double pace = (from - s.Player.WorldPosition.Z) / ((Time.GetTicksUsec() - start) / 1e6);
            Forward(false);
            await Seconds(0.4);
            return pace;
        }
        double usual = await Pace();
        await Rule("lauftempo sehr flink", () => s.Client.Rules.MoveSpeed == 2);
        double fast = await Pace();
        await Rule("lauftempo langsam", () => s.Client.Rules.MoveSpeed == 1.25f);
        double slow = await Pace();
        await Rule("lauftempo gewöhnlich", () => s.Client.Rules.MoveSpeed == 1.5f);
        Note($"Lauftempo: langsam {slow:0.00}, gewöhnlich {usual:0.00}, sehr flink {fast:0.00} Blöcke je Sekunde");
        if (Math.Abs(fast / usual - 4 / 3.0) > 0.05 || Math.Abs(slow / usual - 5 / 6.0) > 0.05) Fail("Das Lauftempo folgt der Regel nicht");

        // ---------------- Abbautempo: Granit mit der Kupferspitzhacke, Taste gehalten ----------------
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        await HandTo(s, 0, new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Pickaxe), 1));
        async Task<double> Dig()
        {
            var at = feet.Offset(0, 1, -2);
            server.SetBlocks([(at, BlockIds.Granite)]);
            s.Player.Body.Pitch = 0;
            await Until(() => s.Player.Target is { } t && t.Block == at, 4, "Granit im Blick");
            ulong start = Time.GetTicksUsec();
            LeftButton(true);
            await Until(() => s.Client.World.GetBlock(at) == BlockIds.Air, 30, "Granit abgebaut");
            LeftButton(false);
            double took = (Time.GetTicksUsec() - start) / 1e6;
            await Seconds(0.4);
            return took;
        }
        double digUsual = await Dig();
        await Rule("abbautempo 2", () => s.Client.Rules.ToolMiningSpeed == 2);
        double digFast = await Dig();
        await Rule("abbautempo 1", () => s.Client.Rules.ToolMiningSpeed == 1);
        Note($"Granit abbauen: gewöhnlich {digUsual:0.00} s, bei × 2 {digFast:0.00} s");
        if (digFast > digUsual * 0.7) Fail("Das Abbautempo folgt der Regel nicht");

        // ---------------- Haltbarkeit: Die Anzeige rechnet mit ----------------
        await Rule("haltbarkeit 2", () => s.Client.Rules.ToolDurability == 2);
        await Seconds(0.2);
        string shown = ItemRegistry.Describe(new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Pickaxe), 1));
        Note($"Anzeige bei doppelter Haltbarkeit: {shown}");
        if (!shown.Contains("600/600")) Fail("Die Anzeige der Haltbarkeit folgt der Regel nicht");
        await Rule("haltbarkeit 1", () => s.Client.Rules.ToolDurability == 1);

        // ---------------- Leben ----------------
        async Task Die()
        {
            server.HurtPlayerForTest("Probe", 500);
            await Until(() => s.Hud.DeathVisible, 5, "Todesbildschirm");
            await Seconds(0.6);
        }
        async Task StandUp()
        {
            s.Client.Respawn();
            await Until(() => !s.Hud.DeathVisible, 5, "wieder auf");
            await Seconds(0.4);
        }
        await Die();
        Shot("1120_tod_unbegrenzt");
        await StandUp();
        await Rule("leben 2", () => s.Client.Rules.PlayerLives == 2);
        await Die();
        Shot("1121_tod_noch_ein_leben");
        if (s.Hud.LivesOver) Fail("Nach dem ersten von zwei Leben ist schon Schluss");
        await StandUp();
        await Rule("tod nichts geht verloren", () => s.Client.Rules.DeathPenalty == Selfcraft.Core.Server.DeathPenalty.KeepAll);
        await Die();
        Shot("1122_tod_letztes_leben");
        if (!s.Hud.LivesOver) Fail("Das letzte Leben ist weg, der Todesbildschirm sagt es nicht");
        s.Client.Respawn();
        await Seconds(1);
        if (!s.Client.IsDead || !s.Hud.DeathVisible) Fail("Nach dem letzten Leben steht man wieder auf");

        // Pausenmenü und Chat gehen noch: Dort gibt sich der Admin wieder Leben
        await Tap(Key.T);
        await Seconds(0.3);
        if (!s.Hud.ChatOpen) Fail("Der Chat geht nach dem letzten Leben nicht auf");
        Shot("1123_chat_nach_dem_letzten");
        s.Hud.CloseChat();
        await Tap(Key.Escape);
        await Seconds(0.5);
        Shot("1124_pausenmenue_nach_dem_letzten");
        s.Pause.ShowWorldPage();
        s.Pause.RuleList.ShowGroup(Selfcraft.Core.Server.RuleGroup.Player);
        await Seconds(0.3);
        await Click(ArrowOf(Row(s.Pause.RuleList, "leben"), "▶"));
        await Until(() => !s.Hud.LivesOver && Row(s.Pause.RuleList, "leben").Shown.Value == 3, 5, "auf der Seite „Welt“ gibt es wieder ein Leben");
        await Tap(Key.Escape);
        await Seconds(0.2);
        await Tap(Key.Escape);
        await Seconds(0.4);
        if (s.Pause.Visible || !s.Hud.DeathVisible) Fail("Nach dem Pausenmenü steht der Todesbildschirm nicht mehr da");
        Shot("1125_wieder_ein_leben");
        await StandUp();
        await Rule("leben unbegrenzt", () => s.Client.Rules.PlayerLives == -1);
        await Rule("tod alles fällt", () => s.Client.Rules.DeathPenalty == Selfcraft.Core.Server.DeathPenalty.DropAll);

        // ---------------- Lexikon ----------------
        s.OpenLexicon("guide:regeln");
        await Seconds(0.6);
        Shot("1126_lexikon_regeln");
        s.CloseLexicon();
        await Seconds(0.3);
    }
}
