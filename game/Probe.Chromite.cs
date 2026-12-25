using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Chromerz im Probelauf: zwei Lager tief unten im Fackellicht, der Block neben Magnetit und Steinkohle in drei Gesteinen, Klumpen und Brocken, das Infofeld
/// mit Eisen und mit Stahl, die Körner in der Pfanne, der Zettel des Hammers und die Karte im kleinsten Fenster.
/// </summary>
public partial class Probe
{
    private async Task ChromiteLook(GameSession s)
    {
        s.SetInventoryOpen(false);
        var home = s.Player.WorldPosition;
        string only = OS.GetEnvironment("CHROM_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Contains(name);
        var feet = await BuildingSite(s);
        if (Part("nah")) await ChromiteClose(s, feet);
        if (Part("suche")) await ChromiteSearch(s, feet);
        if (Part("lager")) await ChromiteBeds(s, feet);
        s.Server!.ClearInventoryForTest("Probe");
        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X} {home.Y} {home.Z}"));
        s.Client.SendChat("/zeit 12");
        await Seconds(0.5);
    }

    private async Task ChromiteClose(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        // drei Wände: Gneis, Basalt, Andesit; darin eine Lage Chromerz, daneben einzelne Blöcke Magnetit und Steinkohle zum Vergleich
        var b = new Dictionary<BlockPos, ushort>();
        ushort[] rocks = [Rocks.Gneiss, BlockIds.Basalt, Rocks.Andesite];
        for (int r = 0; r < rocks.Length; r++)
            for (int x = 0; x < 6; x++)
                for (int y = 0; y < 5; y++)
                    for (int z = -8; z <= -7; z++)
                        b[feet.Offset(-9 + r * 6 + x, y, z)] = (x, y) switch
                        {
                            ( >= 1 and <= 4, 2) or ( >= 2 and <= 4, 1) => Minerals.ChromiteOre,
                            (1, 4) => Minerals.Block(OreVariant.Magnetite, OreGrade.Rich),
                            (4, 4) => BlockIds.CoalOre,
                            _ => rocks[r],
                        };
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Seconds(2);
        await BuildingShot(s, "chrom_1_waende", V(-0.5, 0, 0.5), V(-0.5, 2, -7), 1.5);
        for (int r = 0; r < rocks.Length; r++)
            await BuildingShot(s, $"chrom_2_nah_{BlockRegistry.Get(rocks[r]).Key}", V(-6.5 + r * 6, 0, -4.2), V(-6.5 + r * 6, 2.2, -7), 0.8);

        // Klumpen und Brocken am Boden, links dasselbe von Magnetit
        (double X, ushort Item)[] lying = [(-0.9, OreLumps.Of(Minerals.Block(OreVariant.Magnetite, OreGrade.Medium))), (-0.45, ItemIds.MagnetiteChunk), (0.1, ItemIds.ChromiteLump), (0.6, ItemIds.Chromite)];
        foreach (var (x, item) in lying) server.DropItemForTest(V(x, 0.3, -3.4), new ItemStack(item, 1));
        await Seconds(1.2);
        await BuildingShot(s, "chrom_3_klumpen_boden", V(-0.1, 0, -1.2), V(-0.1, 0, -3.4), 0.8);
        s.Player.Teleport(V(0, 0, -3.2));
        await Until(() => lying.All(l => server.LooseItemCount(l.Item) == 0), 5, "Klumpen und Brocken aufgehoben");
        server.ClearInventoryForTest("Probe");
        LookFrom(s, V(0, 0, 1), V(0, 1.2, -7));
        foreach (var (item, name) in new[] { (Minerals.ChromiteOre, "block"), (ItemIds.ChromiteLump, "klumpen"), (ItemIds.Chromite, "brocken") })
        {
            await HandTo(s, 0, new ItemStack(item, 1));
            await Seconds(0.4);
            Shot("chrom_4_hand_" + name);
        }

        // Infofeld: mit Eisen reicht es nicht, mit Stahl schon
        s.Player.Teleport(V(0, 0, -4.6));
        await Seconds(0.3);
        foreach (var (metal, name) in new[] { (Metal.Iron, "eisen"), (Metal.Steel, "stahl") })
        {
            await HandTo(s, 0, new ItemStack(Metals.Tool(metal, MetalTool.Pickaxe), 1));
            await AimAt(s, feet.Offset(0, 2, -7), 8, 8, 8);
            await Seconds(0.4);
            if (!s.Hud.LookAtText.StartsWith("Chromerz | Mindestens Stahlspitzhacke (Stufe 5) |")) Fail($"Infofeld mit {name}: {s.Hud.LookAtText.Replace("\n", " / ")}");
            Shot("chrom_5_infofeld_" + name);
        }
        server.ClearInventoryForTest("Probe");
    }

    private async Task ChromiteSearch(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        byte[] Levels(params (int Ore, int Level)[] parts)
        {
            var l = new byte[OreScan.Kinds.Length];
            foreach (var (ore, level) in parts) l[ore] = (byte)level;
            return l;
        }
        // Körner: rechts nur Chromit, links Zinnstein und Steinkohle daneben
        LookFrom(s, Spot(feet, 0, 0, 2), Spot(feet, 0, 0.4, -4));
        int chrome = Panning.Grains(Levels((OreScan.Chrome, 5))), mixed = Panning.Grains(Levels((OreScan.Chrome, 4), (OreScan.Tin, 4), (OreScan.Coal, 4)));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.WashPan, 1, 0, mixed));
        await HandTo(s, 0, new ItemStack(ItemIds.WashPan, 1, 0, chrome));
        await Until(() => s.Player.PanShows(chrome), 3, "die Körner liegen in der Pfanne");
        await Seconds(0.6);
        Shot("chrom_6_pfanne");
        server.SetOffHandForTest("Probe", ItemStack.Empty);

        // Zettel mit allen Erzen: Er muss auf den Bildschirm passen
        await HandTo(s, 0, new ItemStack(ItemIds.CopperGeoHammer, 1));
        s.OreNote.Show(new HammerStateMsg([feet, feet.Offset(8, 0, 0), feet.Offset(0, 0, 8)], false, [.. Enumerable.Range(0, OreScan.Kinds.Length).Select(k => (byte)(k == OreScan.Chrome ? 5 : 1 + k % 4))]));
        await Seconds(0.8);
        if (s.OreNote.Lines.FirstOrDefault() != "Chrom 5" || s.OreNote.Lines.Count != OreScan.Kinds.Length) Fail("Zettel: " + string.Join(", ", s.OreNote.Lines));
        var note = s.OreNote.GetGlobalRect();
        if (note.End.Y > s.OreNote.GetViewportRect().Size.Y || note.Position.Y < 0) Fail($"der Zettel ragt aus dem Bild: {note}");
        Shot("chrom_7_zettel");
        server.ClearInventoryForTest("Probe");

        // Karte: Proben um ein Chromlager, eine davon ein Bohrkern; im kleinsten Fenster stehen alle Erze in einer Reihe
        for (int gz = -2; gz <= 2; gz++)
        for (int gx = -3; gx <= 3; gx++)
        {
            int x = gx * 34 + (gz & 1) * 13, z = gz * 31;
            server.RecordSampleForTest("Probe", new OreSample(SampleSource.Hammer, feet.X + x, feet.Z + z, Levels((OreScan.Chrome, OreTraces.LevelAt(Math.Sqrt((x - 47) * (x - 47) + (z - 31) * (z - 31)) - 8)), (OreScan.Iron, gx < -1 ? 3 : 0))));
        }
        // nicht zählen: Liegen dort schon Proben anderer Schritte, werden sie zusammengefasst
        await Until(() => s.Client.Samples.Any(p => p.Levels[OreScan.Chrome] == OreTraces.MaxLevel), 5, "die Proben kommen an");
        var map = s.MapScreen;
        int window = GameSettings.MapWindow;
        await Tap(Key.M);
        await Until(() => map.IsOpen, 3, "M öffnet die Karte");
        foreach (int size in new[] { Core.Maps.MapRules.MinWindow, window })
        {
            GameSettings.MapWindow = size;
            await Seconds(0.6);
            await ClickOn(map.OreButtonForTest(-1));
            string name = size == window ? "gross" : "klein";
            Shot($"chrom_8_karte_{name}_alle");
            Button all = map.OreButtonForTest(-1), last = map.OreButtonForTest(OreScan.Chrome);
            // mit Namen dürfen es zwei Reihen sein, die kleinen Punkte stehen in einer
            if (last.GlobalPosition.Y > all.GlobalPosition.Y + (last.Text.Length > 0 ? last.Size.Y + 6 : 1)) Fail($"Karte {name}: Die Erze stehen in zu vielen Reihen");
            Note($"Karte {name}: Kartenfeld {map.MapFieldForTest.Size.X:0} breit, die Erze gehen von {all.GlobalPosition.X - map.MapFieldForTest.GlobalPosition.X:0} bis {last.GetGlobalRect().End.X - map.MapFieldForTest.GlobalPosition.X:0}, ein Knopf {last.Size.X:0} × {last.Size.Y:0}");
            await ClickOn(last);
            await MouseAt(new Vector2(5, 5));
            Shot($"chrom_8_karte_{name}_chrom");
        }
        await ClickOn(map.OreButtonForTest(-1));
        await Tap(Key.Escape);
        await Until(() => !map.IsOpen, 3, "Esc schließt die Karte");
    }

    /// <summary>Je ein Lager in Gneis und in Lavagestein, als Kammer im Berg freigelegt.</summary>
    private async Task ChromiteBeds(GameSession s, BlockPos feet)
    {
        var gen = s.Server!.Generator;
        s.Client.SendChat("/zeit 12");
        var beds = gen.DepositsNear(feet.X, feet.Z, 3000).Where(d => d.Kind == DepositKind.Chromite).OrderBy(d => Math.Pow(d.X - feet.X, 2) + Math.Pow(d.Z - feet.Z, 2)).ToList();
        Note($"{beds.Count} Chromlager im Umkreis von 3000 Blöcken, das nächste {Math.Sqrt(Math.Pow(beds[0].X - feet.X, 2) + Math.Pow(beds[0].Z - feet.Z, 2)):0} Blöcke entfernt");
        foreach (var (name, lava) in new[] { ("gneis", false), ("lava", true) })
        {
            if (beds.Where(d => gen.HostRock(d.X, d.Y, d.Z) is BlockIds.Basalt or Rocks.Andesite == lava && gen.GroundAt(d.X, d.Z) is { Flooded: false }).FirstOrDefault(d => Whole(gen, d)) is not { RadiusH: > 0 } d)
            {
                Note($"kein unversehrtes Chromlager in {name} im Umkreis von 3000 Blöcken");
                continue;
            }
            await CutOpen(s, d, false, "chrom_" + name, chamber: true);
        }
    }
}
