using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 6, Teil 3 im Probelauf: links hinter dem Spieler eine ebene Fläche. Feuerton am Boden halb zu Feuerziegeln geformt,
/// daneben ungebrannte und gebrannte Feuerziegel abgestellt, dahinter ein Rennofen mit einem Kamin, der drei Luppen brennt.
/// </summary>
public partial class Probe
{
    private async Task FireClayAndBloomery(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -9; a <= -1; a++)
        for (int sd = -12; sd <= -6; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        var work = At(-3, -8);
        BlockPos raw = At(-3, -10), fired = At(-4, -10);
        var bloomery = At(-6, -9);
        stage.Add((raw, BlockIds.GroundStorage));
        stage.Add((fired, BlockIds.GroundStorage));
        stage.Add((bloomery, BlockIds.Bloomery));
        stage.Add((bloomery.Offset(0, 1, 0), BlockIds.BloomeryChimney));
        server.SetBlocks([.. stage]);
        s.Client.SendChat("/gib fire_clay 8");
        await Until(() => s.Client.World.GetBlock(bloomery.Offset(0, 1, 0)) == BlockIds.BloomeryChimney && s.Client.Inventory.CountOf(ItemIds.FireClay) >= 8,
            3, "Fläche, Rennofen und Feuerton");

        // Feuerton am Boden: Vorlage Feuerziegel, die untere Schicht setzen (in Reichweite daneben stehen)
        s.Player.Body.Position = new Vec3d(work.X + 1.5, work.Y, work.Z + 0.5);
        s.Player.Body.Pitch = -0.8;
        await Seconds(0.3);
        s.Client.SelectSlot(Slot(ItemIds.FireClay));
        await Seconds(0.1);
        s.Client.UseBlock(work.Offset(0, -1, 0));
        await Until(() => s.WorkScreen.IsOpen && s.Client.Workpieces.TryGetValue(work, out var w) && w.Kind == WorkKind.FireClay, 3, "Feuerton liegt am Boden, Vorlagen offen");
        var brick = Workpieces.For(WorkKind.FireClay).Single(r => r.Output.Id == ItemIds.RawFireBrick); // daneben gibt es den Lehmbackofen
        s.WorkScreen.Choose(brick.Id);
        await Until(() => s.Client.Workpieces[work].Recipe == brick.Id, 3, "Vorlage Feuerziegel");
        for (int y = 0; y < Workpieces.Size; y++)
        for (int x = 0; x < Workpieces.Size; x++)
            if (brick.At(x, y, 0)) s.Client.WorkAction(work, WorkActionKind.Add, x, y, 0, 1);
        await Until(() => s.Client.Workpieces[work].CurrentLayer() == 1, 3, "untere Schicht geformt");

        server.PutInContainerForTest(raw, 0, new ItemStack(ItemIds.RawFireBrick, 12));
        server.PutInContainerForTest(fired, 0, new ItemStack(ItemIds.FireBrick, 12));
        await Until(() => s.DisplayView.PartsAt(raw) > 0 && s.DisplayView.PartsAt(fired) > 0, 3, "Feuerziegel stehen am Boden");

        // Rennofen: 64 Brocken und drei Holzkohle, das reicht für drei Luppen
        server.PutInContainerForTest(bloomery, ContainerRules.InputSlot, new ItemStack(ItemIds.IronOreChunk, 64));
        server.PutInContainerForTest(bloomery, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 3));
        server.LightForTest(bloomery);
        await Until(() => s.Client.World.GetBlock(bloomery) == BlockIds.BloomeryLit, 3, "Rennofen brennt");
        await Seconds(0.5);
        string info = HearthView.BloomeryText(s.Client.Displays.GetValueOrDefault(bloomery));
        Note("Rennofen: " + info);
        if (!info.Contains("Brennt: 3 Luppen")) Fail("Rennofen brennt nicht drei Luppen");

        async Task Look(double ahead, double side, double up, float yaw, double pitch, string shot)
        {
            s.Player.Body.Position = new Vec3d(feet.X + ahead, feet.Y + up, feet.Z + side);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
            await Seconds(0.8);
            Shot(shot);
        }
        float west = MathF.PI / 2;
        await Look(-1.3, -8.0, 0.6, west - 0.35f, -0.8, "90_feuerton_formen");
        await Look(-1.0, -7.0, 1.2, west - 0.5f, -0.45, "91_feuerziegel_rennofen");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
